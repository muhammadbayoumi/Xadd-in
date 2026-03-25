/* ========================================================================================================
 * FILE: ConfigPresetEntity.cs
 * NAMESPACE: mbiXaddin.Core.Entities
 * --------------------------------------------------------------------------------------------------------
 * Represents a single record from SYS_CONFIG_PRESETS.
 * Stores reusable configuration snippets that can be referenced via {"$preset": "KEY"}.
 *
 * ENUMS (defined here):
 *   PresetValueType
 *
 * COLUMNS (7 total):
 *   Identity   : PRESET_KEY, PROP_KEY          ← Composite PK
 *   Value      : PROP_VALUE, VAL_TYPE
 *   Target     : TARGET_BAG
 *   Meta       : CATEGORY, DESCRIPTION
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using mbiXaddin.Core.Constants;
using mbiXaddin.Core.Validation;

namespace mbiXaddin.Core.Entities
{
    // ============================================================
    // ENUMS
    // ============================================================

    /// <summary>
    /// The data type of PROP_VALUE — tells PresetResolver how to cast the value.
    /// Used in: SYS_CONFIG_PRESETS.VAL_TYPE
    /// </summary>
    public enum PresetValueType
    {
        /// <summary>Plain text string.</summary>
        TEXT,

        /// <summary>Decimal number. Example: "3.75" → 3.75m</summary>
        DECIMAL,

        /// <summary>Integer. Example: "90" → 90</summary>
        INT,

        /// <summary>Boolean. Accepts: true/false/1/0</summary>
        BOOL,

        /// <summary>JSON object or array — embedded as-is into the config bag.</summary>
        JSON
    }

    // ============================================================
    // ENTITY CLASS
    // ============================================================

    /// <summary>
    /// A single record from SYS_CONFIG_PRESETS.
    /// One preset (PRESET_KEY) is made of multiple properties (PROP_KEY).
    /// Together they form a reusable config block applied via {"$preset": "PRESET_KEY"}.
    /// </summary>
    public class ConfigPresetEntity : IValidatableEntity
    {
        // ============================================================
        // SECTION 1: IDENTITY COLUMNS (Composite PK)
        // ============================================================

        /// <summary>
        /// Preset group name — shared by all properties in this preset.
        /// Referenced from JSON bags as: {"$preset": "PRESET_KEY"}
        /// Convention: UPPER_SNAKE_CASE with meaningful prefix.
        /// Examples:
        ///   "COL_PRICE"      → preset for price column UX
        ///   "SHEET_COST"     → preset for cost table UX
        ///   "MAP_DECIMAL"    → preset for decimal mapping process config
        ///   "LOGIC_POSITIVE" → preset for positive-value-only logic config
        /// </summary>
        [JsonProperty("PRESET_KEY")]
        public string PRESET_KEY { get; set; } = string.Empty;

        /// <summary>
        /// Property name within the preset — one row per property.
        /// Must match the exact property name in the target config class.
        /// Examples: "TabColor" / "Width" / "Format" / "NullStrategy" / "SyncFreq"
        /// </summary>
        [JsonProperty("PROP_KEY")]
        public string PROP_KEY { get; set; } = string.Empty;

        // ============================================================
        // SECTION 2: VALUE COLUMNS
        // ============================================================

        /// <summary>
        /// The value of this property — always stored as text in DB.
        /// PresetResolver casts it to the correct type using VAL_TYPE.
        /// Examples: "#4472C4" / "90" / "true" / "SAR" / "0" / "#,##0.00"
        /// </summary>
        [JsonProperty("PROP_VALUE")]
        public string PROP_VALUE { get; set; } = string.Empty;

        /// <summary>
        /// Data type of PROP_VALUE — tells PresetResolver how to cast it.
        /// Allowed: TEXT | DECIMAL | INT | BOOL | JSON
        /// Default: TEXT
        /// </summary>
        [JsonProperty("VAL_TYPE")]
        [JsonConverter(typeof(StringEnumConverter))]
        public PresetValueType VAL_TYPE { get; set; } = PresetValueType.TEXT;

        // ============================================================
        // SECTION 3: TARGET COLUMN
        // ============================================================

        /// <summary>
        /// Which JSON bag this property belongs to.
        /// Tells PresetResolver where to inject this value.
        /// Allowed: UX_CONFIG | SYS_CONFIG | LOGIC_CONFIG | CONTEXT_PROPS | PROCESS_CONFIG
        /// </summary>
        [JsonProperty("TARGET_BAG")]
        public string TARGET_BAG { get; set; } = string.Empty;

        // ============================================================
        // SECTION 4: META COLUMNS
        // ============================================================

        /// <summary>
        /// Logical grouping for browsing presets in the Google Sheet.
        /// Examples: "TABLE_UX" / "COLUMN_UX" / "MAPPING" / "LOGIC" / "SOURCE"
        /// </summary>
        [JsonProperty("CATEGORY")]
        public string CATEGORY { get; set; }

        /// <summary>
        /// Human-readable explanation of what this property does.
        /// Shown in the Google Sheet as documentation for the data entry team.
        /// Example: "Excel tab color in hex format (#RRGGBB)"
        /// </summary>
        [JsonProperty("DESCRIPTION")]
        public string DESCRIPTION { get; set; }

        // ============================================================
        // SECTION 5: COMPUTED PROPERTIES
        // ============================================================

        /// <summary>Composite primary key: PRESET_KEY + "." + PROP_KEY</summary>
        [JsonIgnore]
        public string FullKey => $"{PRESET_KEY}.{PROP_KEY}";

        /// <summary>
        /// Returns PROP_VALUE cast to its correct type based on VAL_TYPE.
        /// Returns null if cast fails.
        /// </summary>
        [JsonIgnore]
        public object TypedValue
        {
            get
            {
                if (string.IsNullOrWhiteSpace(PROP_VALUE)) return null;

                switch (VAL_TYPE)
                {
                    case PresetValueType.INT:
                        return int.TryParse(PROP_VALUE, out int i) ? (object)i : null;

                    case PresetValueType.DECIMAL:
                        return decimal.TryParse(PROP_VALUE,
                            System.Globalization.NumberStyles.Any,
                            System.Globalization.CultureInfo.InvariantCulture,
                            out decimal d) ? (object)d : null;

                    case PresetValueType.BOOL:
                        if (PROP_VALUE == "1" || string.Equals(PROP_VALUE, "true",
                            StringComparison.OrdinalIgnoreCase)) return true;
                        if (PROP_VALUE == "0" || string.Equals(PROP_VALUE, "false",
                            StringComparison.OrdinalIgnoreCase)) return false;
                        return null;

                    case PresetValueType.JSON:
                    case PresetValueType.TEXT:
                    default:
                        return PROP_VALUE;
                }
            }
        }

        // ============================================================
        // SECTION 6: VALIDATION
        // ============================================================

        public IEnumerable<ValidationResult> Validate()
        {
            // 1. PRESET_KEY — mandatory
            if (string.IsNullOrWhiteSpace(PRESET_KEY))
            {
                yield return ValidationResult.Critical(
                    nameof(PRESET_KEY),
                    "PRESET_KEY is mandatory and cannot be empty.",
                    SystemConstants.ErrorCodes.MissingRequired);
                yield break;
            }

            // 2. PROP_KEY — mandatory
            if (string.IsNullOrWhiteSpace(PROP_KEY))
            {
                yield return ValidationResult.Critical(
                    nameof(PROP_KEY),
                    $"PROP_KEY is mandatory for preset '{PRESET_KEY}'.",
                    SystemConstants.ErrorCodes.MissingRequired);
                yield break;
            }

            // 3. PROP_VALUE — mandatory
            if (string.IsNullOrWhiteSpace(PROP_VALUE))
                yield return ValidationResult.Fail(
                    nameof(PROP_VALUE),
                    $"Preset '{FullKey}' has no PROP_VALUE.",
                    SystemConstants.ErrorCodes.MissingRequired);

            // 4. TARGET_BAG — must be a known bag
            if (!string.IsNullOrWhiteSpace(TARGET_BAG))
            {
                var validBags = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    SystemConstants.TargetBags.UxConfig,
                    SystemConstants.TargetBags.SysConfig,
                    SystemConstants.TargetBags.LogicConfig,
                    SystemConstants.TargetBags.ContextProps,
                    SystemConstants.TargetBags.ProcessConfig
                };

                if (!validBags.Contains(TARGET_BAG))
                    yield return ValidationResult.Warn(
                        nameof(TARGET_BAG),
                        $"Preset '{FullKey}' has unknown TARGET_BAG '{TARGET_BAG}'. " +
                        $"Expected one of: {string.Join(", ", validBags)}",
                        SystemConstants.ErrorCodes.InvalidFormat);
            }
            else
            {
                yield return ValidationResult.Warn(
                    nameof(TARGET_BAG),
                    $"Preset '{FullKey}' has no TARGET_BAG. " +
                    $"PresetResolver may not know where to inject this value.",
                    SystemConstants.ErrorCodes.MissingRequired);
            }

            // 5. VAL_TYPE vs PROP_VALUE consistency check
            if (!string.IsNullOrWhiteSpace(PROP_VALUE) && TypedValue == null &&
                VAL_TYPE != PresetValueType.TEXT && VAL_TYPE != PresetValueType.JSON)
            {
                yield return ValidationResult.Warn(
                    nameof(PROP_VALUE),
                    $"Preset '{FullKey}' has VAL_TYPE='{VAL_TYPE}' but " +
                    $"PROP_VALUE='{PROP_VALUE}' cannot be cast to that type.",
                    SystemConstants.ErrorCodes.InvalidFormat);
            }
        }

        public override string ToString() =>
            $"[{PRESET_KEY}] {PROP_KEY} = \"{PROP_VALUE}\" ({VAL_TYPE}) → {TARGET_BAG}";
    }

    // ============================================================
    // HELPER: PresetGroup
    // ============================================================

    /// <summary>
    /// An in-memory group of all ConfigPresetEntity records sharing the same PRESET_KEY.
    /// Built by MetadataRegistry for fast O(1) lookup during PresetResolver work.
    /// </summary>
    public sealed class PresetGroup
    {
        /// <summary>The PRESET_KEY this group represents.</summary>
        public string PresetKey { get; }

        /// <summary>All properties in this preset, keyed by PROP_KEY.</summary>
        public IReadOnlyDictionary<string, ConfigPresetEntity> Properties => _props;

        private readonly Dictionary<string, ConfigPresetEntity> _props;

        public PresetGroup(string presetKey, IEnumerable<ConfigPresetEntity> records)
        {
            PresetKey = presetKey;
            _props = new Dictionary<string, ConfigPresetEntity>(
                StringComparer.OrdinalIgnoreCase);

            if (records == null) return;
            foreach (var r in records)
                if (!string.IsNullOrWhiteSpace(r.PROP_KEY))
                    _props[r.PROP_KEY] = r;
        }

        /// <summary>Get a typed value by PROP_KEY. Returns null if not found.</summary>
        public object GetValue(string propKey)
        {
            if (_props.TryGetValue(propKey, out var entity))
                return entity.TypedValue;
            return null;
        }

        /// <summary>Get a string value by PROP_KEY. Returns null if not found.</summary>
        public string GetString(string propKey)
        {
            if (_props.TryGetValue(propKey, out var entity))
                return entity.PROP_VALUE;
            return null;
        }

        public override string ToString() =>
            $"Preset '{PresetKey}' ({_props.Count} properties)";
    }
}

/*
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * USER GUIDE — SYS_CONFIG_PRESETS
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
 * WHAT IS A PRESET?
 * ─────────────────
 * A preset is a named, reusable block of configuration.
 * Instead of repeating the same JSON in every table or column definition,
 * you write it ONCE in SYS_CONFIG_PRESETS and reference it with:
 *   {"$preset": "COL_PRICE"}
 *
 * You can override individual keys at the point of use:
 *   {"$preset": "COL_PRICE", "Width": 200}
 *   → Uses all values from COL_PRICE, but overrides Width to 200.
 *
 * HOW IT WORKS IN DATA:
 * ─────────────────────
 * Preset "COL_PRICE" stored in SYS_CONFIG_PRESETS:
 *
 *   PRESET_KEY   PROP_KEY     PROP_VALUE   VAL_TYPE   TARGET_BAG
 *   ─────────────────────────────────────────────────────────────
 *   COL_PRICE    Width        15           INT        UX_CONFIG
 *   COL_PRICE    Format       #,##0.00     TEXT       UX_CONFIG
 *   COL_PRICE    Align        Right        TEXT       UX_CONFIG
 *   COL_PRICE    HeaderColor  #4472C4      TEXT       UX_CONFIG
 *
 * Column in SYS_SCHEMA_RULES:
 *   ATTRIBUTE_KEY=UNIT_PRICE, UX_CONFIG={"$preset":"COL_PRICE"}
 *
 * After PresetResolver runs:
 *   column.UX_CONFIG.Width       = 15
 *   column.UX_CONFIG.Format      = "#,##0.00"
 *   column.UX_CONFIG.Align       = "Right"
 *   column.UX_CONFIG.HeaderColor = "#4472C4"
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * SECTION A — IDENTITY COLUMNS (Composite PK)
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * ┌────────────┬──────────────────────────────────────────────────────────────────────────────────┐
 * │ PRESET_KEY │ 🔴 CRITICAL                                                                      │
 * ├────────────┼──────────────────────────────────────────────────────────────────────────────────┤
 * │ Role       │ The name of the preset group. Referenced in JSON bags as "$preset" value.        │
 * │ Convention │ PREFIX_NAME where PREFIX = target area:                                           │
 * │            │   COL_   → column UX presets      (ColumnUxConfig)                              │
 * │            │   SHEET_ → table UX presets        (TableUxConfig)                              │
 * │            │   SYS_   → table system presets    (TableSysConfig)                             │
 * │            │   MAP_   → mapping process presets (MapProcessConfig)                           │
 * │            │   LOGIC_ → column logic presets    (ColumnLogicConfig)                          │
 * │            │   SRC_   → source context presets  (SourceContextProps)                         │
 * ├────────────┼──────────────────────────────────────────────────────────────────────────────────┤
 * │ Examples   │ COL_PRICE / COL_CODE / COL_DATE / COL_BOOL                                      │
 * │            │ SHEET_COST / SHEET_REF / SHEET_AUDIT                                             │
 * │            │ MAP_DECIMAL / MAP_TEXT / MAP_DATE                                                │
 * │            │ LOGIC_POSITIVE / LOGIC_PERCENTAGE / LOGIC_FK                                    │
 * │            │ SRC_GOOGLE_TSV / SRC_LOCAL_CSV                                                   │
 * └────────────┴──────────────────────────────────────────────────────────────────────────────────┘
 *
 * ┌──────────┬────────────────────────────────────────────────────────────────────────────────────┐
 * │ PROP_KEY │ 🔴 CRITICAL                                                                        │
 * ├──────────┼────────────────────────────────────────────────────────────────────────────────────┤
 * │ Role     │ The property name — must EXACTLY match the C# class property name.                 │
 * │ Rules    │ Case-insensitive matching at runtime, but exact case in Sheet is best practice.    │
 * │ Source   │ Look at the nested config classes in each Entity file:                              │
 * │          │   TableUxConfig    → TabColor, Direction, FreezePanes, ZoomLevel, ShowGridlines    │
 * │          │   TableSysConfig   → AllowEdit, ExportMode                                         │
 * │          │   ColumnUxConfig   → Width, Format, Align, HeaderColor, WrapText                  │
 * │          │   ColumnLogicConfig→ Min, Max, Formula, LookupRef, DefaultVal                     │
 * │          │   SourceContextProps→ SourceType, SyncFreq, SkipRows, Encoding, Delimiter         │
 * │          │   MapProcessConfig → NullStrategy, DefaultValue, ErrorStrategy, AutoTrim           │
 * └──────────┴────────────────────────────────────────────────────────────────────────────────────┘
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * SECTION B — VALUE COLUMNS
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * ┌────────────┬──────────────────────────────────────────────────────────────────────────────────┐
 * │ PROP_VALUE │ 🔴 CRITICAL                                                                      │
 * ├────────────┼──────────────────────────────────────────────────────────────────────────────────┤
 * │ Role       │ The value of this property — stored as text, cast at runtime by VAL_TYPE.        │
 * │ Examples   │ "#4472C4"  (TEXT  — color hex)                                                   │
 * │            │ "90"       (INT   — zoom level)                                                   │
 * │            │ "true"     (BOOL  — show gridlines)                                              │
 * │            │ "1234.5"   (DECIMAL — default price)                                             │
 * │            │ "RTL"      (TEXT  — text direction)                                              │
 * └────────────┴──────────────────────────────────────────────────────────────────────────────────┘
 *
 * ┌──────────┬────────────────────────────────────────────────────────────────────────────────────┐
 * │ VAL_TYPE │ 🟠 IMPORTANT                                                                       │
 * ├──────────┼────────────────────────────────────────────────────────────────────────────────────┤
 * │ Role     │ Tells PresetResolver how to cast PROP_VALUE to the correct C# type.               │
 * ├──────────┼────────────────────────────────────────────────────────────────────────────────────┤
 * │ TEXT     │ String — no cast needed. Default. Use for colors, labels, codes.                  │
 * │ INT      │ Cast to int. Use for: Width, ZoomLevel, UI_ORDER, SkipRows.                       │
 * │ DECIMAL  │ Cast to decimal. Use for: Min, Max, DefaultValue on price columns.                │
 * │ BOOL     │ Cast to bool. Accepts: "true"/"false"/"1"/"0".                                    │
 * │          │ Use for: AllowEdit, ExportMode, ShowGridlines, WrapText, AutoTrim.                │
 * │ JSON     │ Embedded as-is. Use for nested JSON values (rare).                                │
 * └──────────┴────────────────────────────────────────────────────────────────────────────────────┘
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * SECTION C — TARGET & META COLUMNS
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * ┌────────────┬──────────────────────────────────────────────────────────────────────────────────┐
 * │ TARGET_BAG │ 🔴 CRITICAL                                                                      │
 * ├────────────┼──────────────────────────────────────────────────────────────────────────────────┤
 * │ Role       │ Tells PresetResolver WHICH config bag this property belongs to.                  │
 * │ Values     │ UX_CONFIG     → TableUxConfig or ColumnUxConfig                                 │
 * │            │ SYS_CONFIG    → TableSysConfig                                                   │
 * │            │ LOGIC_CONFIG  → ColumnLogicConfig                                               │
 * │            │ CONTEXT_PROPS → SourceContextProps                                               │
 * │            │ PROCESS_CONFIG→ MapProcessConfig                                                 │
 * │ Note       │ The system knows WHICH entity class to use from context.                        │
 * │            │ A preset can only target ONE bag — split into two presets if needed.            │
 * └────────────┴──────────────────────────────────────────────────────────────────────────────────┘
 *
 * ┌─────────────┬───────────────────────────────────────────────────────────────────────────────┐
 * │ CATEGORY    │ 🟢 OPTIONAL                                                                    │
 * ├─────────────┼───────────────────────────────────────────────────────────────────────────────┤
 * │ Role        │ Grouping label for browsing in the Google Sheet.                               │
 * │ Suggested   │ TABLE_UX / COLUMN_UX / MAPPING / LOGIC / SOURCE                               │
 * └─────────────┴───────────────────────────────────────────────────────────────────────────────┘
 *
 * ┌─────────────┬───────────────────────────────────────────────────────────────────────────────┐
 * │ DESCRIPTION │ 🟡 USEFUL                                                                      │
 * ├─────────────┼───────────────────────────────────────────────────────────────────────────────┤
 * │ Role        │ Inline documentation for the data entry team in the Google Sheet.              │
 * │ Best        │ One sentence: what the property controls + valid range or format.              │
 * │ Example     │ "Excel tab color in hex format. Example: #4472C4 (blue), #FF0000 (red)"       │
 * └─────────────┴───────────────────────────────────────────────────────────────────────────────┘
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * SECTION D — BUILT-IN PRESET CATALOG  (starter set for the Google Sheet)
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * PRESET: COL_PRICE  (ColumnUxConfig)
 *   Width=15 | Format="#,##0.00" | Align=Right | HeaderColor=#4472C4
 *
 * PRESET: COL_CODE  (ColumnUxConfig)
 *   Width=12 | Format=@ | Align=Left | HeaderColor=#70AD47
 *
 * PRESET: COL_DATE  (ColumnUxConfig)
 *   Width=12 | Format=dd/MM/yyyy | Align=Center | HeaderColor=#ED7D31
 *
 * PRESET: COL_BOOL  (ColumnUxConfig)
 *   Width=8 | Format=@ | Align=Center | HeaderColor=#FFC000
 *
 * PRESET: SHEET_COST  (TableUxConfig)
 *   TabColor=#4472C4 | Direction=RTL | FreezePanes=B2 | ZoomLevel=85 | ShowGridlines=true
 *
 * PRESET: SHEET_REF  (TableUxConfig)
 *   TabColor=#70AD47 | Direction=LTR | ZoomLevel=100 | ShowGridlines=true
 *
 * PRESET: SRC_GOOGLE_TSV  (SourceContextProps)
 *   SourceType=GoogleSheetTsv | SyncFreq=Daily | SkipRows=0 | Encoding=UTF-8 | TimeoutSeconds=30
 *
 * PRESET: MAP_DECIMAL  (MapProcessConfig)
 *   NullStrategy=UseDefault | DefaultValue=0 | ErrorStrategy=Skip | AutoTrim=true
 *
 * PRESET: MAP_TEXT  (MapProcessConfig)
 *   NullStrategy=Skip | ErrorStrategy=Skip | AutoTrim=true
 *
 * PRESET: LOGIC_POSITIVE  (ColumnLogicConfig)
 *   Min=0 | Max=999999999
 *
 * PRESET: LOGIC_PERCENTAGE  (ColumnLogicConfig)
 *   Min=0 | Max=100
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * SECTION E — QUICK REFERENCE TABLE
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 *  Column        Priority  Default  Allowed Values
 *  ──────────────────────────────────────────────────────────────────────────────────────────────
 *  PRESET_KEY    🔴        (req)    UPPER_SNAKE_CASE — prefix convention: COL_/SHEET_/MAP_/LOGIC_/SRC_
 *  PROP_KEY      🔴        (req)    Exact C# property name from target config class
 *  PROP_VALUE    🔴        (req)    Any string — cast at runtime by VAL_TYPE
 *  VAL_TYPE      🟠        TEXT     TEXT | INT | DECIMAL | BOOL | JSON
 *  TARGET_BAG    🔴        (req)    UX_CONFIG|SYS_CONFIG|LOGIC_CONFIG|CONTEXT_PROPS|PROCESS_CONFIG
 *  CATEGORY      🟢        null     TABLE_UX | COLUMN_UX | MAPPING | LOGIC | SOURCE
 *  DESCRIPTION   🟡        null     Free text — shown as inline docs in Google Sheet
 *  ──────────────────────────────────────────────────────────────────────────────────────────────
 *
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * FUTURE ROADMAP — ConfigPresetEntity
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * ── PresetValueType enum — future values ─────────────────────────────────────────────────────────
 *   COLOR       — validate hex color format "#RRGGBB". Auto-converts named colors to hex.
 *   ENUM        — validate against a specific enum type. PROP_VALUE checked at resolve time.
 *   EXPRESSION  — arithmetic expression evaluated at runtime: "UNIT_PRICE * 1.15"
 *
 * ── Preset Inheritance / Composition ─────────────────────────────────────────────────────────────
 *   Future: allow presets to inherit from other presets:
 *     {"$preset": "COL_PRICE", "$extends": "COL_BASE"}
 *   Effect: COL_PRICE inherits all properties from COL_BASE, then overrides its own.
 *   Implementation: PresetResolver resolves $extends first, then applies $preset on top.
 *
 * ── Preset Validation ────────────────────────────────────────────────────────────────────────────
 *   Future: validate that PROP_KEY matches an actual C# property in the target config class.
 *   Currently: a typo in PROP_KEY (e.g. "Wdith" instead of "Width") silently does nothing.
 *   Implementation: PresetResolver checks typeof(ColumnUxConfig).GetProperty(PROP_KEY)
 *   and logs a warning if null.
 *
 * ── Preset Usage Tracking ────────────────────────────────────────────────────────────────────────
 *   Future: track which presets are actually used vs defined but never referenced.
 *   DiagnosticsPanel could show: "Preset 'COL_OLD' is defined but never used — safe to delete."
 *   Implementation: CollectPresets() in MetadataOrchestrator already knows which presets are needed.
 *   Compare with all defined presets → log orphans.
 *
 * ── Built-in Preset Catalog (starter set for Google Sheet) ───────────────────────────────────────
 *   These presets should be pre-populated in the Google Sheet for new installations:
 *
 *   COL_PRICE     → Width=15, Format="#,##0.00", Align=Right, HeaderColor=#4472C4
 *   COL_CODE      → Width=12, Format=@, Align=Left, HeaderColor=#70AD47
 *   COL_DATE      → Width=12, Format=dd/MM/yyyy, Align=Center, HeaderColor=#ED7D31
 *   COL_BOOL      → Width=8, Format=@, Align=Center, HeaderColor=#FFC000
 *   COL_NAME      → Width=25, Format=@, Align=Left, WrapText=true
 *   COL_QTY       → Width=10, Format=#,##0, Align=Right
 *   COL_PERCENTAGE→ Width=10, Format=0.00%, Align=Right
 *   SHEET_COST    → TabColor=#4472C4, Direction=RTL, FreezePanes=B2, ZoomLevel=85
 *   SHEET_REF     → TabColor=#70AD47, Direction=LTR, ZoomLevel=100
 *   SHEET_SYSTEM  → TabColor=#808080, Direction=LTR, ZoomLevel=100
 *   SRC_GOOGLE_TSV→ SourceType=GoogleSheetTsv, SyncFreq=Daily, SkipRows=0, Encoding=UTF-8
 *   MAP_DECIMAL   → NullStrategy=UseDefault, DefaultValue=0, ErrorStrategy=Skip, AutoTrim=true
 *   MAP_TEXT      → NullStrategy=Skip, ErrorStrategy=Skip, AutoTrim=true
 *   LOGIC_POSITIVE→ Min=0, Max=999999999
 *   LOGIC_PERCENTAGE → Min=0, Max=100
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 */