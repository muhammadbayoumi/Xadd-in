/* ========================================================================================================
 * FILE: DataMapEntity.cs
 * NAMESPACE: mbiXaddin.Core.Entities
 * --------------------------------------------------------------------------------------------------------
 * Represents a single record from SYS_DATA_MAP.
 * Defines HOW one source column maps to one destination column.
 * The "translation layer" between raw TSV headers and the system's ATTRIBUTE_KEYs.
 *
 * ENUMS (defined here):
 *   MapSourceType, MapMatchMode
 *
 * COLUMNS (7 total):
 *   Identity   : PROFILE_KEY, TARGET_ATTRIBUTE_KEY
 *   Mapping    : SOURCE_TYPE, MATCH_MODE, SOURCE_EXPRESSION
 *   Transform  : TRANSFORM_CHAIN
 *   JSON Bags  : PROCESS_CONFIG
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using mbiXaddin.Core.Configuration;
using mbiXaddin.Core.Constants;
using mbiXaddin.Core.Utils;
using mbiXaddin.Core.Validation;

namespace mbiXaddin.Core.Entities
{
    // ============================================================
    // ENUMS
    // ============================================================

    /// <summary>
    /// Where the value comes from in the source file.
    /// Used in: SYS_DATA_MAP.SOURCE_TYPE
    /// </summary>
    public enum MapSourceType
    {
        /// <summary>
        /// Value comes from a column in the TSV body.
        /// SOURCE_EXPRESSION = the column header name to match.
        /// Example: SOURCE_EXPRESSION = "Unit Price"
        /// </summary>
        Header,

        /// <summary>
        /// Value comes from a specific row index in the TSV (metadata rows).
        /// SOURCE_EXPRESSION = row number (0-based).
        /// Example: SOURCE_EXPRESSION = "2" reads the value from row 2.
        /// </summary>
        Index,

        /// <summary>
        /// Value comes from the AddinState or runtime context (not the file).
        /// SOURCE_EXPRESSION = the context property name.
        /// Example: SOURCE_EXPRESSION = "CurrentCountry" / "SyncTimestamp"
        /// </summary>
        Context,

        /// <summary>
        /// Value is a hardcoded constant — same for every row.
        /// SOURCE_EXPRESSION = the literal value.
        /// Example: SOURCE_EXPRESSION = "SAR" (always set currency to SAR)
        /// </summary>
        Constant,

        /// <summary>
        /// Value is computed from an expression referencing other columns.
        /// SOURCE_EXPRESSION = the formula.
        /// Example: SOURCE_EXPRESSION = "UNIT_PRICE * 1.15" (add 15% VAT)
        /// </summary>
        Formula
    }

    /// <summary>
    /// How SOURCE_EXPRESSION is matched against TSV column headers.
    /// Only relevant when SOURCE_TYPE = Header.
    /// Used in: SYS_DATA_MAP.MATCH_MODE
    /// </summary>
    public enum MapMatchMode
    {
        /// <summary>Header must match SOURCE_EXPRESSION exactly (case-insensitive).</summary>
        Exact,

        /// <summary>Header must contain SOURCE_EXPRESSION as a substring.</summary>
        Contains,

        /// <summary>Header must start with SOURCE_EXPRESSION.</summary>
        StartsWith,

        /// <summary>Header is matched using a Regular Expression pattern.</summary>
        Regex,

        /// <summary>
        /// Fuzzy matching — tolerates minor spelling differences.
        /// Uses Levenshtein distance internally.
        /// Best for human-written headers with typos.
        /// </summary>
        Fuzzy
    }

    // ============================================================
    // ENTITY CLASS
    // ============================================================

    /// <summary>
    /// A single record from SYS_DATA_MAP.
    /// Maps one source expression to one destination column (ATTRIBUTE_KEY).
    /// One PROFILE_KEY groups all mappings for a specific source profile.
    /// </summary>
    public class DataMapEntity : IValidatableEntity
    {
        // ============================================================
        // SECTION 1: IDENTITY COLUMNS
        // ============================================================

        /// <summary>
        /// Profile identifier — links this mapping to a source in SYS_DATA_SOURCES.
        /// All mappings with the same PROFILE_KEY are applied together as a set.
        /// Example: "KSA_2025" / "DEFAULT" / "UAE_2024"
        /// </summary>
        [JsonProperty("PROFILE_KEY")]
        public string PROFILE_KEY { get; set; } = string.Empty;

        /// <summary>
        /// Destination column — the ATTRIBUTE_KEY in SYS_SCHEMA_RULES.
        /// This is where the mapped value will be stored.
        /// Example: "UNIT_PRICE" / "ITEM_CODE" / "CURRENCY"
        /// </summary>
        [JsonProperty("TARGET_ATTRIBUTE_KEY")]
        public string TARGET_ATTRIBUTE_KEY { get; set; } = string.Empty;

        // ============================================================
        // SECTION 2: MAPPING COLUMNS
        // ============================================================

        /// <summary>
        /// Where the value comes from in the source file.
        /// Allowed: Header | Index | Context | Constant | Formula
        /// Default: Header
        /// </summary>
        [JsonProperty("SOURCE_TYPE")]
        [JsonConverter(typeof(StringEnumConverter))]
        public MapSourceType SOURCE_TYPE { get; set; } = MapSourceType.Header;

        /// <summary>
        /// How SOURCE_EXPRESSION matches against TSV headers.
        /// Only used when SOURCE_TYPE = Header.
        /// Allowed: Exact | Contains | StartsWith | Regex | Fuzzy
        /// Default: Exact
        /// </summary>
        [JsonProperty("MATCH_MODE")]
        [JsonConverter(typeof(StringEnumConverter))]
        public MapMatchMode MATCH_MODE { get; set; } = MapMatchMode.Exact;

        /// <summary>
        /// The expression used to locate or define the source value.
        /// Meaning depends on SOURCE_TYPE:
        ///   Header   → TSV column header to match. Example: "Unit Price"
        ///   Index    → Row number (0-based). Example: "2"
        ///   Context  → AddinState property name. Example: "CurrentCountry"
        ///   Constant → Literal value. Example: "SAR"
        ///   Formula  → Arithmetic expression. Example: "UNIT_PRICE * 1.15"
        /// </summary>
        [JsonProperty("SOURCE_EXPRESSION")]
        public string SOURCE_EXPRESSION { get; set; } = string.Empty;

        // ============================================================
        // SECTION 3: TRANSFORM
        // ============================================================

        /// <summary>
        /// Ordered pipe-separated chain of transforms applied to the raw value.
        /// Executed by DataSanitizer.ApplyTransformChain().
        /// Example: "TRIM|TO_DECIMAL" / "TRIM|UPPER" / "TRIM|TO_DATE"
        /// Example: "TRIM|SUBSTRING:0:5|UPPER"
        /// Leave empty for no transformation.
        /// </summary>
        [JsonProperty("TRANSFORM_CHAIN")]
        public string TRANSFORM_CHAIN { get; set; }

        // ============================================================
        // SECTION 4: JSON BAG — HYBRID PATTERN
        // ============================================================

        /// <summary>
        /// Raw JSON stored in DB. Direct JSON only ($preset was retired).
        /// Example: {"NullStrategy": "UseDefault", "DefaultValue": "0"}
        /// </summary>
        [JsonProperty("PROCESS_CONFIG")]
        public string PROCESS_CONFIG_RAW { get; set; }

        /// <summary>
        /// Resolved processing rules.
        /// Built once by ConfigResolver — zero parse cost on every read.
        /// </summary>
        [JsonIgnore]
        public MapProcessConfig PROCESS_CONFIG
        {
            get => _processConfig ?? (_processConfig = new MapProcessConfig());
            set => _processConfig = value;
        }
        private MapProcessConfig _processConfig;

        [JsonIgnore]
        public bool IsProcessResolved => _processConfig != null;

        // ============================================================
        // SECTION 5: COMPUTED PROPERTIES
        // ============================================================

        /// <summary>Composite primary key: PROFILE_KEY + "." + TARGET_ATTRIBUTE_KEY</summary>
        [JsonIgnore]
        public string FullKey => $"{PROFILE_KEY}.{TARGET_ATTRIBUTE_KEY}";

        /// <summary>Does this mapping use a transform chain?</summary>
        [JsonIgnore]
        public bool HasTransform => !string.IsNullOrWhiteSpace(TRANSFORM_CHAIN);

        /// <summary>Is this a header-based mapping (most common)?</summary>
        [JsonIgnore]
        public bool IsHeaderMapping => SOURCE_TYPE == MapSourceType.Header;

        /// <summary>Is this a constant value (same for every row)?</summary>
        [JsonIgnore]
        public bool IsConstant => SOURCE_TYPE == MapSourceType.Constant;

        // ============================================================
        // SECTION 6: VALIDATION
        // ============================================================

        public IEnumerable<ValidationResult> Validate()
        {
            // 1. PROFILE_KEY — mandatory
            if (string.IsNullOrWhiteSpace(PROFILE_KEY))
            {
                yield return ValidationResult.Critical(
                    nameof(PROFILE_KEY),
                    "PROFILE_KEY is mandatory — every mapping must belong to a profile.",
                    SystemConstants.ErrorCodes.MissingRequired);
                yield break;
            }

            // 2. TARGET_ATTRIBUTE_KEY — mandatory
            if (string.IsNullOrWhiteSpace(TARGET_ATTRIBUTE_KEY))
            {
                yield return ValidationResult.Critical(
                    nameof(TARGET_ATTRIBUTE_KEY),
                    $"TARGET_ATTRIBUTE_KEY is mandatory for profile '{PROFILE_KEY}'.",
                    SystemConstants.ErrorCodes.MissingRequired);
                yield break;
            }

            // 3. SOURCE_EXPRESSION — mandatory for all types except Formula
            if (string.IsNullOrWhiteSpace(SOURCE_EXPRESSION))
            {
                yield return ValidationResult.Fail(
                    nameof(SOURCE_EXPRESSION),
                    $"Mapping '{FullKey}' is missing SOURCE_EXPRESSION.",
                    SystemConstants.ErrorCodes.MissingRequired);
            }

            // 4. MATCH_MODE is only meaningful for Header source type
            if (SOURCE_TYPE != MapSourceType.Header &&
                MATCH_MODE != MapMatchMode.Exact)
            {
                yield return ValidationResult.Warn(
                    nameof(MATCH_MODE),
                    $"Mapping '{FullKey}' has SOURCE_TYPE='{SOURCE_TYPE}' but MATCH_MODE='{MATCH_MODE}'. " +
                    $"MATCH_MODE is only used when SOURCE_TYPE=Header.",
                    SystemConstants.ErrorCodes.InvalidFormat);
            }

            // 5. Index type — SOURCE_EXPRESSION must be a valid integer
            if (SOURCE_TYPE == MapSourceType.Index &&
                !string.IsNullOrWhiteSpace(SOURCE_EXPRESSION))
            {
                if (!int.TryParse(SOURCE_EXPRESSION.Trim(), out int rowIdx) || rowIdx < 0)
                    yield return ValidationResult.Fail(
                        nameof(SOURCE_EXPRESSION),
                        $"Mapping '{FullKey}' has SOURCE_TYPE=Index but SOURCE_EXPRESSION " +
                        $"'{SOURCE_EXPRESSION}' is not a valid non-negative integer.",
                        SystemConstants.ErrorCodes.InvalidFormat);
            }

            // 6. TRANSFORM_CHAIN — validate known commands
            if (!string.IsNullOrWhiteSpace(TRANSFORM_CHAIN))
            {
                var knownCommands = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    SystemConstants.Transforms.Trim,
                    SystemConstants.Transforms.Upper,
                    SystemConstants.Transforms.Lower,
                    SystemConstants.Transforms.ToDecimal,
                    SystemConstants.Transforms.ToInt,
                    SystemConstants.Transforms.ToDate,
                    SystemConstants.Transforms.ToBool,
                    SystemConstants.Transforms.Abs,
                    SystemConstants.Transforms.Substring,
                    SystemConstants.Transforms.JsonExtract
                };

                var parts = TRANSFORM_CHAIN.Split(
                    new[] { SystemConstants.Transforms.ChainSeparator },
                    StringSplitOptions.RemoveEmptyEntries);

                foreach (var part in parts)
                {
                    string cmdName = part.Trim().Contains(":")
                        ? part.Trim().Substring(0, part.Trim().IndexOf(':'))
                        : part.Trim();

                    if (!knownCommands.Contains(cmdName))
                        yield return ValidationResult.Warn(
                            nameof(TRANSFORM_CHAIN),
                            $"Mapping '{FullKey}' uses unknown transform command '{cmdName}'.",
                            SystemConstants.ErrorCodes.UnknownTransform);
                }
            }

            // 7. PROCESS_CONFIG bag — JSON syntax + unknown keys (silent-typo guard).
            foreach (var r in ConfigValidator.ValidateBag<MapProcessConfig>("PROCESS_CONFIG", PROCESS_CONFIG_RAW)) yield return r;

            // 8. PROCESS_CONFIG values — strategies + row-filter operator. Parsed from the raw here so
            //    the checks work at fetch time, before ConfigResolver populates PROCESS_CONFIG.
            var cfg = JsonSafeParser.TryParse<MapProcessConfig>(PROCESS_CONFIG_RAW, FullKey, "PROCESS_CONFIG");
            foreach (var r in ConfigValidator.ValidateAllowed("PROCESS_CONFIG", "NullStrategy", cfg?.NullStrategy, ConfigVocabulary.MapStrategies)) yield return r;
            foreach (var r in ConfigValidator.ValidateAllowed("PROCESS_CONFIG", "ErrorStrategy", cfg?.ErrorStrategy, ConfigVocabulary.MapStrategies)) yield return r;
            foreach (var r in ConfigValidator.ValidateRowFilter("PROCESS_CONFIG", "RowFilter", cfg?.RowFilter)) yield return r;

            if (cfg != null && cfg.DefaultValue == null &&
                (string.Equals(cfg.NullStrategy, "UseDefault", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(cfg.ErrorStrategy, "UseDefault", StringComparison.OrdinalIgnoreCase)))
                yield return ValidationResult.Warn(
                    "PROCESS_CONFIG.DefaultValue",
                    $"Mapping '{FullKey}' uses a UseDefault strategy but DefaultValue is not set — affected values fall back to an empty default.",
                    SystemConstants.ErrorCodes.MissingRequired);
        }

        public override string ToString() =>
            $"[{SOURCE_TYPE}/{MATCH_MODE}] {FullKey} ← \"{SOURCE_EXPRESSION}\"" +
            (HasTransform ? $" | {TRANSFORM_CHAIN}" : string.Empty);
    }

    // ============================================================
    // NESTED: MapProcessConfig
    // ============================================================

    /// <summary>
    /// Resolved processing rules from PROCESS_CONFIG_RAW.
    /// Controls how DataIngestionService handles edge cases for this mapping.
    /// </summary>
    public sealed class MapProcessConfig
    {
        /// <summary>
        /// What to do when the source value is null or missing.
        /// Allowed: "Skip" | "UseDefault" | "Fail"
        /// Default: "Skip" — row is still inserted, column gets null.
        /// </summary>
        public string NullStrategy { get; set; } = "Skip";

        /// <summary>
        /// Default value used when NullStrategy = "UseDefault".
        /// Example: "0" for price columns / "USD" for currency / "N/A"
        /// </summary>
        public string DefaultValue { get; set; }

        /// <summary>
        /// What to do when the transform chain fails (e.g. cannot parse "N/A" as decimal).
        /// Allowed: "Skip" | "UseDefault" | "Fail"
        /// Default: "Skip"
        /// </summary>
        public string ErrorStrategy { get; set; } = "Skip";

        /// <summary>
        /// Trim whitespace from the raw value before any transform.
        /// Redundant if TRANSFORM_CHAIN starts with TRIM, but safe to set as backup.
        /// Default: true
        /// </summary>
        public bool AutoTrim { get; set; } = true;

        /// <summary>
        /// Row-level filter. If set, the row is DROPPED when the mapped value
        /// does not match the condition. Format: "OPERATOR" or "OPERATOR:value".
        /// Allowed operators: ConfigVocabulary.RowFilterOperators
        /// (EQ, NEQ, GT, LT, GTE, LTE, CONTAINS, NOT_CONTAINS, NOT_EMPTY, EMPTY, IN, NOT_IN).
        /// Examples:
        ///   "EQ:true"         → keep only rows where this column = true
        ///   "NEQ:DELETED"     → drop rows where this column = "DELETED"
        ///   "GT:0"            → keep only rows where value > 0
        ///   "NOT_EMPTY"       → drop rows where this column is empty
        ///   "IN:EG,SA,AE"     → keep rows whose value is one of the list
        /// </summary>
        [JsonProperty("RowFilter")]
        public string RowFilter { get; set; }


        /// <summary>Fills null/default values from parent/preset config.</summary>
        public void Merge(MapProcessConfig parent)
        {
            if (parent == null) return;
            if (NullStrategy == "Skip") NullStrategy = parent.NullStrategy;
            if (DefaultValue == null) DefaultValue = parent.DefaultValue;
            if (ErrorStrategy == "Skip") ErrorStrategy = parent.ErrorStrategy;
        }
    }
}

/*
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * USER GUIDE — SYS_DATA_MAP
 * Complete reference for every column: role, importance, allowed values, and future extensions.
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * ┌─────────────────────────────────────────────────────────────────────────────────────────────────┐
 * │  🔴 CRITICAL  — Must be set. System breaks without it.                                          │
 * │  🟠 IMPORTANT — Strongly recommended. Wrong value causes incorrect behavior.                    │
 * │  🟡 USEFUL    — Optional but adds real value.                                                   │
 * │  🟢 OPTIONAL  — Safe to leave empty.                                                            │
 * └─────────────────────────────────────────────────────────────────────────────────────────────────┘
 *
 * HOW SYS_DATA_MAP WORKS
 * ──────────────────────
 * Raw TSV from Google Sheet:
 *   | Item Code | Unit Price (SAR) | UOM  | Supplier |
 *   | MAT-001   | 1,234.50         | m²   | ACME     |
 *
 * SYS_DATA_MAP tells DataIngestionService:
 *   PROFILE_KEY=KSA_2025, TARGET=ITEM_CODE,   SOURCE_TYPE=Header, EXPRESSION="Item Code",          CHAIN=""
 *   PROFILE_KEY=KSA_2025, TARGET=UNIT_PRICE,  SOURCE_TYPE=Header, EXPRESSION="Unit Price",         CHAIN="TRIM|TO_DECIMAL"
 *   PROFILE_KEY=KSA_2025, TARGET=UNIT,        SOURCE_TYPE=Header, EXPRESSION="UOM",                CHAIN="TRIM|UPPER"
 *   PROFILE_KEY=KSA_2025, TARGET=CURRENCY,    SOURCE_TYPE=Constant, EXPRESSION="SAR",              CHAIN=""
 *   PROFILE_KEY=KSA_2025, TARGET=SYNC_DATE,   SOURCE_TYPE=Context, EXPRESSION="SyncTimestamp",     CHAIN="TO_DATE"
 *
 * Result stored in SQLite:
 *   ITEM_CODE="MAT-001" | UNIT_PRICE=1234.50 | UNIT="M²" | CURRENCY="SAR" | SYNC_DATE="2025-03-11"
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * SECTION A — IDENTITY COLUMNS
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * ┌─────────────────────────┬───────────────────────────────────────────────────────────────────────┐
 * │ PROFILE_KEY             │ 🔴 CRITICAL                                                           │
 * ├─────────────────────────┼───────────────────────────────────────────────────────────────────────┤
 * │ Role                    │ Groups all mappings for one source profile.                            │
 * │                         │ Must match PROFILE_KEY in SYS_DATA_SOURCES exactly.                  │
 * │ Examples                │ "DEFAULT" / "KSA_2025" / "UAE_2024"                                  │
 * └─────────────────────────┴───────────────────────────────────────────────────────────────────────┘
 *
 * ┌──────────────────────────┬──────────────────────────────────────────────────────────────────────┐
 * │ TARGET_ATTRIBUTE_KEY     │ 🔴 CRITICAL                                                          │
 * ├──────────────────────────┼──────────────────────────────────────────────────────────────────────┤
 * │ Role                     │ The destination column in SQLite.                                    │
 * │                          │ Must match ATTRIBUTE_KEY in SYS_SCHEMA_RULES exactly.               │
 * │ Examples                 │ "UNIT_PRICE" / "ITEM_CODE" / "CURRENCY" / "DATE_FROM"               │
 * └──────────────────────────┴──────────────────────────────────────────────────────────────────────┘
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * SECTION B — MAPPING COLUMNS
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * ┌─────────────┬─────────────────────────────────────────────────────────────────────────────────┐
 * │ SOURCE_TYPE │ 🔴 CRITICAL                                                                     │
 * ├─────────────┼─────────────────────────────────────────────────────────────────────────────────┤
 * │ Header      │ Read from a TSV column. SOURCE_EXPRESSION = column header.                      │
 * │ (default)   │ Most common type — used for ~90% of mappings.                                   │
 * │ Index       │ Read from a specific row number (metadata). SOURCE_EXPRESSION = row integer.    │
 * │             │ Use for: version row, date row at the top of the sheet.                         │
 * │ Context     │ Read from AddinState at runtime. SOURCE_EXPRESSION = property name.             │
 * │             │ Use for: sync timestamp, current user, current country.                         │
 * │ Constant    │ Hardcode the same value for every row. SOURCE_EXPRESSION = the value.           │
 * │             │ Use for: currency (all rows from KSA sheet = SAR).                              │
 * │ Formula     │ Calculate from other columns. SOURCE_EXPRESSION = expression.                   │
 * │             │ Use for: VAT-inclusive price = UNIT_PRICE * 1.15                               │
 * ├─────────────┼─────────────────────────────────────────────────────────────────────────────────┤
 * │ Future      │ JsonPath: extract nested value from a JSON column.                              │
 * │             │ Example: SOURCE_EXPRESSION = "$.price.vat_inclusive"                           │
 * └─────────────┴─────────────────────────────────────────────────────────────────────────────────┘
 *
 * ┌────────────┬──────────────────────────────────────────────────────────────────────────────────┐
 * │ MATCH_MODE │ 🟠 IMPORTANT (when SOURCE_TYPE = Header)                                         │
 * ├────────────┼──────────────────────────────────────────────────────────────────────────────────┤
 * │ Exact      │ Header == SOURCE_EXPRESSION (case-insensitive). Safest. Default.                 │
 * │ Contains   │ Header contains SOURCE_EXPRESSION anywhere.                                      │
 * │            │ Use when header has extra info: "Unit Price (SAR)" matches "Unit Price".         │
 * │ StartsWith │ Header starts with SOURCE_EXPRESSION.                                            │
 * │            │ Use when suffix varies: "Price 2025", "Price 2024" both match "Price".          │
 * │ Regex      │ Header matches a Regular Expression pattern.                                     │
 * │            │ Example: SOURCE_EXPRESSION = "^Price.*SAR$"                                     │
 * │ Fuzzy      │ Tolerates typos (Levenshtein distance). Good for human-written sheets.           │
 * │            │ Use with caution — may match unintended columns.                                 │
 * └────────────┴──────────────────────────────────────────────────────────────────────────────────┘
 *
 * ┌───────────────────┬─────────────────────────────────────────────────────────────────────────┐
 * │ SOURCE_EXPRESSION │ 🔴 CRITICAL                                                             │
 * ├───────────────────┼─────────────────────────────────────────────────────────────────────────┤
 * │ Role              │ The lookup key — meaning changes based on SOURCE_TYPE.                   │
 * │ Header            │ "Unit Price" / "سعر الوحدة" / "Price (USD)"                            │
 * │ Index             │ "0" / "1" / "2"  (row number, 0-based)                                  │
 * │ Context           │ "CurrentCountry" / "SyncTimestamp" / "CurrentUser"                      │
 * │ Constant          │ "SAR" / "0" / "N/A" / "ACTIVE"                                         │
 * │ Formula           │ "UNIT_PRICE * 1.15" / "QTY * WEIGHT"                                   │
 * └───────────────────┴─────────────────────────────────────────────────────────────────────────┘
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * SECTION C — TRANSFORM_CHAIN
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * ┌──────────────────┬────────────────────────────────────────────────────────────────────────────┐
 * │ TRANSFORM_CHAIN  │ 🟠 IMPORTANT                                                               │
 * ├──────────────────┼────────────────────────────────────────────────────────────────────────────┤
 * │ Role             │ Pipe-separated list of transforms applied IN ORDER to the raw value.        │
 * │                  │ Executed by DataSanitizer.ApplyTransformChain().                            │
 * │ Syntax           │ "CMD1|CMD2|CMD3"  or  "CMD1|CMD:param1:param2"                             │
 * ├──────────────────┼────────────────────────────────────────────────────────────────────────────┤
 * │ TRIM             │ Remove leading and trailing whitespace. Almost always first.                │
 * │ UPPER            │ Convert text to uppercase.                                                  │
 * │ LOWER            │ Convert text to lowercase.                                                  │
 * │ TO_DECIMAL       │ Parse text to decimal. Handles "1,234.56" and "1.234,56".                  │
 * │ TO_INT           │ Parse text to integer. Truncates decimal part.                              │
 * │ TO_DATE          │ Parse text to date. Tries 8 common date formats automatically.             │
 * │ TO_BOOL          │ Parse text to 0/1. Accepts: true/false/yes/no/1/0/نعم/لا                  │
 * │ ABS              │ Return absolute value (removes negative sign).                              │
 * │ SUBSTRING:s:l    │ Extract substring from position s with length l.                           │
 * │                  │ Example: SUBSTRING:0:3 → first 3 characters                               │
 * │ JSON_EXTRACT:key │ Extract a key value from a JSON string.                                    │
 * │                  │ Example: JSON_EXTRACT:Currency                                             │
 * ├──────────────────┼────────────────────────────────────────────────────────────────────────────┤
 * │ Common Chains    │ Price columns  : "TRIM|TO_DECIMAL"                                         │
 * │                  │ Code columns   : "TRIM|UPPER"                                               │
 * │                  │ Date columns   : "TRIM|TO_DATE"                                             │
 * │                  │ Flag columns   : "TRIM|TO_BOOL"                                             │
 * │                  │ Quantity       : "TRIM|TO_DECIMAL|ABS"  (no negative quantities)           │
 * ├──────────────────┼────────────────────────────────────────────────────────────────────────────┤
 * │ Future           │ ROUND:2 — round to N decimal places                                        │
 * │                  │ REPLACE:old:new — string replacement                                       │
 * │                  │ MULTIPLY:1.15 — multiply by a constant (e.g. add VAT)                     │
 * │                  │ Effect: add command to DataSanitizer.ApplySingle() switch.                 │
 * └──────────────────┴────────────────────────────────────────────────────────────────────────────┘
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * SECTION D — PROCESS_CONFIG (JSON Bag)
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * ┌─────────────────┬───────────────────────────────────────────────────────────────────────────┐
 * │ PROCESS_CONFIG  │ 🟡 USEFUL                                                                  │
 * ├─────────────────┼───────────────────────────────────────────────────────────────────────────┤
 * │ Role            │ Controls how DataIngestionService handles null values and parse errors.    │
 * │ Input           │ {"NullStrategy": "UseDefault", ...}   ($preset retired — ignored)         │
 * ├─────────────────┼───────────────────────────────────────────────────────────────────────────┤
 * │ NullStrategy    │ "Skip" (default) — insert null, continue                                  │
 * │                 │ "UseDefault"     — insert DefaultValue instead                             │
 * │                 │ "Fail"           — reject the entire row                                   │
 * │ DefaultValue    │ String value used when NullStrategy = "UseDefault"                         │
 * │                 │ Example: "0" / "USD" / "ACTIVE" / "1900-01-01"                            │
 * │ ErrorStrategy   │ Same options as NullStrategy — applied when transform fails               │
 * │ AutoTrim        │ true (default) — trim whitespace before any transform                     │
 * ├─────────────────┼───────────────────────────────────────────────────────────────────────────┤
 * │ Future          │ LogOnNull: true/false — write warning to log when value is null           │
 * │                 │ StrictType: true/false — reject value if type conversion is approximate   │
 * └─────────────────┴───────────────────────────────────────────────────────────────────────────┘
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * SECTION E — QUICK REFERENCE TABLE
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 *  Column                Priority  Default   Allowed Values
 *  ──────────────────────────────────────────────────────────────────────────────────────────────
 *  PROFILE_KEY           🔴        (req)     Must match SYS_DATA_SOURCES.PROFILE_KEY
 *  TARGET_ATTRIBUTE_KEY  🔴        (req)     Must match SYS_SCHEMA_RULES.ATTRIBUTE_KEY
 *  SOURCE_TYPE           🔴        Header    Header|Index|Context|Constant|Formula
 *  MATCH_MODE            🟠        Exact     Exact|Contains|StartsWith|Regex|Fuzzy
 *  SOURCE_EXPRESSION     🔴        (req)     Header name / row index / context key / value / formula
 *  TRANSFORM_CHAIN       🟠        null      Pipe-separated: "TRIM|TO_DECIMAL|ABS"
 *  PROCESS_CONFIG        🟡        null      JSON direct only ($preset retired)
 *  ──────────────────────────────────────────────────────────────────────────────────────────────
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * FUTURE ROADMAP — DataMapEntity
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * ── MapSourceType enum — future values ───────────────────────────────────────────────────────────
 *   JsonPath    — extract nested value from a JSON column using JSONPath syntax.
 *                 SOURCE_EXPRESSION = "$.price.vat_inclusive"
 *                 Effect: DataIngestionService uses Newtonsoft JsonPath to extract value.
 *   Lookup      — cross-reference another table to get the value.
 *                 SOURCE_EXPRESSION = "REF_CURRENCIES.RATE WHERE CODE={CURRENCY}"
 *                 Effect: DataIngestionService runs a sub-query during mapping.
 *   Composite   — concatenate multiple source columns.
 *                 SOURCE_EXPRESSION = "{FIRST_NAME} {LAST_NAME}"
 *                 Effect: DataIngestionService substitutes column references.
 *
 * ── MapMatchMode enum — future values ────────────────────────────────────────────────────────────
 *   Levenshtein — explicit Levenshtein distance matching (currently part of Fuzzy).
 *                 Allows configuring max edit distance in PROCESS_CONFIG.
 *   Soundex     — phonetic matching for misspelled column names.
 *
 * ── TRANSFORM_CHAIN — future commands ────────────────────────────────────────────────────────────
 *   ROUND:N         — round to N decimal places. Example: "TRIM|TO_DECIMAL|ROUND:2"
 *   REPLACE:old:new — string replacement. Example: "REPLACE:,:" (remove commas)
 *   MULTIPLY:N      — multiply by constant. Example: "MULTIPLY:1.15" (add 15% VAT)
 *   DIVIDE:N        — divide by constant. Example: "DIVIDE:1000" (convert g to kg)
 *   SPLIT:delim:idx — split string and take Nth part. Example: "SPLIT:-:0" → "MAT" from "MAT-001"
 *   COALESCE:val    — if null, use fallback value. Example: "COALESCE:0"
 *   LOOKUP:tbl:col  — lookup value from another table. Example: "LOOKUP:REF_UNITS:FACTOR"
 *   MAP:json        — value mapping. Example: "MAP:{\"Y\":\"Yes\",\"N\":\"No\"}"
 *   To add: add case in DataSanitizer.ApplySingle() switch statement.
 *   No changes in: TsvParser, MetadataOrchestrator, SYS_DATA_MAP schema.
 *
 * ── MapProcessConfig — future properties ─────────────────────────────────────────────────────────
 *   LogOnNull       (bool)    — write a LogWarning when the value is null.
 *   StrictType      (bool)    — reject value if type conversion is approximate (e.g. "12.5" → 12 for INT).
 *   TrimWhitespace  (bool)    — trim internal whitespace (not just leading/trailing).
 *   MaxLength       (int)     — truncate text values exceeding N characters.
 *   To add: property in MapProcessConfig + handle in DataIngestionService.
 *
 * ── "Where did ingestion break?" — read the ordinary log ─────────────────────────────────────────
 *   That question is what PipelineLogger existed to answer, and this section used to describe how:
 *   DataIngestionService would write every mapping event — MAP_RESOLVE, TRANSFORM, DEFAULT_USED,
 *   TYPE_CONVERT — to _SYS_PIPELINE_LOG, for review in the ETL Inspector.
 *
 *   It is answered by the ORDINARY DEVELOPER LOG now, and there is no pipeline database. Two logs for
 *   one question was the whole reason to drop it: 1ff07e3 (2026-07-15) removed PipelineLogger and its
 *   two SQLite tables outright and redirected the diagnostics — LogDebug for the what-happened trace,
 *   LogWarning for a problem. Both sit below Error, so they reach the local FILE only in a
 *   Developer/Debug build, while the breadcrumb ring and the telemetry funnel keep them in every
 *   build and attach the last 25 to any error report.
 *
 *   So to find where a fetch went wrong: run a Developer build and read the log. The events this
 *   section listed are all still recorded — a resolved or unmatched source column, each transform
 *   step, an applied default, a changed value type — just in one place instead of two. That same
 *   change also made ExecuteMapping's silent NULL type-conversion data loss an explicit warning,
 *   which the pipeline table had been swallowing.
 *
 *   The ETL Inspector no longer tails a table either: it recomputes its alerts live from
 *   TableMetadataContext.ValidateCompleteness each time it opens.
 *
 *   _SYS_PIPELINE_LOG and _SYS_PERSISTENT_ALERTS are still CREATED, deliberately and unwritten, for
 *   the test projects and the schema-guard maintenance. Nothing writes a row to either and nothing
 *   reads one — so an empty table is the expected state, not a symptom.
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 */