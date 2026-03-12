/* ========================================================================================================
 * FILE: DataSourceEntity.cs
 * NAMESPACE: mbiXaddin.Core.Entities
 * --------------------------------------------------------------------------------------------------------
 * Represents a single record from SYS_DATA_SOURCES.
 * Defines WHERE the data for a table comes from and HOW to fetch it.
 *
 * ENUMS (defined here):
 *   SourceType, SyncFrequency
 *
 * COLUMNS (10 total):
 *   Identity   : SOURCE_KEY, TARGET_ENTITY_KEY, PROFILE_KEY
 *   Source     : SOURCE_URI, VERSION_TAG, DISPLAY_LABEL
 *   Access     : MIN_LICENSE_REQ, IS_ACTIVE
 *   JSON Bags  : CONTEXT_PROPS
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using mbiXaddin.Core.Constants;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Validation;

namespace mbiXaddin.Core.Entities
{
    // ============================================================
    // ENUMS
    // ============================================================

    /// <summary>
    /// The type of data source.
    /// Tells SyncManager and DataIngestionService how to fetch and parse the data.
    /// Used in: SYS_DATA_SOURCES.CONTEXT_PROPS → SourceType key
    /// </summary>
    public enum SourceType
    {
        /// <summary>Google Sheets published as TSV. The primary source type.</summary>
        GoogleSheetTsv,

        /// <summary>Local CSV file on disk.</summary>
        LocalCsv,

        /// <summary>REST API endpoint returning JSON.</summary>
        RestApi,

        /// <summary>Another local SQLite table (internal cross-reference).</summary>
        LocalSqlite
    }

    /// <summary>
    /// How often this source should be synced.
    /// Used in: SYS_DATA_SOURCES.CONTEXT_PROPS → SyncFreq key
    /// </summary>
    public enum SyncFrequency
    {
        /// <summary>Sync only when the user explicitly requests it.</summary>
        Manual,

        /// <summary>Sync once per application session (on startup).</summary>
        OnStartup,

        /// <summary>Sync once per day (if not synced in the last 24 hours).</summary>
        Daily,

        /// <summary>Sync once per week.</summary>
        Weekly
    }

    // ============================================================
    // ENTITY CLASS
    // ============================================================

    /// <summary>
    /// A single record from SYS_DATA_SOURCES.
    /// Defines where the data for a table comes from and how to fetch it.
    /// One table (ENTITY_KEY) can have multiple sources — each with its own PROFILE_KEY.
    /// </summary>
    public class DataSourceEntity : IValidatableEntity
    {
        // ============================================================
        // SECTION 1: IDENTITY COLUMNS
        // ============================================================

        /// <summary>
        /// Primary key — unique identifier for this data source record.
        /// Convention: "{TARGET_ENTITY_KEY}_{PROFILE_KEY}"
        /// Example: "T_MATERIAL_PRICES_KSA_2025"
        /// </summary>
        [JsonProperty("SOURCE_KEY")]
        public string SOURCE_KEY { get; set; } = string.Empty;

        /// <summary>
        /// Foreign key → SYS_DEFINITIONS.ENTITY_KEY.
        /// Identifies which table this source feeds data into.
        /// Example: "T_MATERIAL_PRICES"
        /// </summary>
        [JsonProperty("TARGET_ENTITY_KEY")]
        public string TARGET_ENTITY_KEY { get; set; } = string.Empty;

        /// <summary>
        /// Profile identifier — groups related sources for the same table.
        /// When one table has multiple sources (regions, vendors, years),
        /// PROFILE_KEY tells DataIngestionService which mapping to apply.
        /// Example: "KSA_2025" / "UAE_2024" / "DEFAULT"
        /// </summary>
        [JsonProperty("PROFILE_KEY")]
        public string PROFILE_KEY { get; set; } = string.Empty;

        /// <summary>
        /// Geographic region this source covers.
        /// Used by SecurityContext.CanSyncSource to restrict access by user region.
        /// Examples: "EG", "SA", "GLOBAL"
        /// Leave empty or set to "GLOBAL" to allow all regions.
        /// </summary>
        [JsonProperty("SOURCE_REGION")]
        public string SOURCE_REGION { get; set; } = string.Empty;

        // ============================================================
        // SECTION 2: SOURCE COLUMNS
        // ============================================================

        /// <summary>
        /// The full URI of the data source.
        /// For GoogleSheetTsv: the published TSV URL from Google Sheets.
        /// For LocalCsv: the file path on disk.
        /// For RestApi: the full endpoint URL.
        /// Example: "https://docs.google.com/spreadsheets/d/.../export?format=tsv&gid=..."
        /// </summary>
        [JsonProperty("SOURCE_URI")]
        public string SOURCE_URI { get; set; } = string.Empty;

        /// <summary>
        /// Version tag for this source — used to detect remote changes.
        /// Can be a date, a sheet version number, or a hash.
        /// SyncManager compares the stored tag with the remote tag before syncing.
        /// Example: "2025-03" / "v4.2" / "20250311"
        /// </summary>
        [JsonProperty("VERSION_TAG")]
        public string VERSION_TAG { get; set; }

        /// <summary>
        /// Human-readable label for this source — shown in sync logs and UI.
        /// Example: "KSA Material Prices Q1 2025"
        /// </summary>
        [JsonProperty("DISPLAY_LABEL")]
        public string DISPLAY_LABEL { get; set; } = string.Empty;

        // ============================================================
        // SECTION 3: ACCESS COLUMNS
        // ============================================================

        /// <summary>
        /// Minimum license tier required to sync this source.
        /// Allowed: Free | Standard | Premium | Admin
        /// </summary>
        [JsonProperty("MIN_LICENSE_REQ")]
        [JsonConverter(typeof(StringEnumConverter))]
        public LicenseTier MIN_LICENSE_REQ { get; set; } = LicenseTier.Free;

        /// <summary>
        /// Is this source active?
        /// false = SyncManager skips it completely.
        /// Default: true
        /// </summary>
        [JsonProperty("IS_ACTIVE")]
        public bool IS_ACTIVE { get; set; } = true;

        // ============================================================
        // SECTION 4: JSON BAG — HYBRID PATTERN
        // ============================================================

        /// <summary>
        /// Raw JSON stored in DB.
        /// Accepts: {"$preset": "GOOGLE_TSV"} or direct JSON or mixed.
        /// Example: {"SourceType": "GoogleSheetTsv", "SyncFreq": "Daily", "SkipRows": 1}
        /// </summary>
        [JsonProperty("CONTEXT_PROPS")]
        public string CONTEXT_PROPS_RAW { get; set; }

        /// <summary>
        /// Resolved source context settings.
        /// Built once by PresetResolver — zero parse cost on every read.
        /// </summary>
        [JsonIgnore]
        public SourceContextProps CONTEXT_PROPS
        {
            get => _contextProps ?? (_contextProps = new SourceContextProps());
            set => _contextProps = value;
        }
        private SourceContextProps _contextProps;

        [JsonIgnore]
        public bool IsContextResolved => _contextProps != null;

        // ============================================================
        // SECTION 5: COMPUTED PROPERTIES
        // ============================================================

        /// <summary>Composite display key: TARGET_ENTITY_KEY + "/" + PROFILE_KEY</summary>
        [JsonIgnore]
        public string ProfileFullKey => $"{TARGET_ENTITY_KEY}/{PROFILE_KEY}";

        /// <summary>Is this a Google Sheets TSV source?</summary>
        [JsonIgnore]
        public bool IsGoogleSheetSource =>
            CONTEXT_PROPS.SourceType == SourceType.GoogleSheetTsv;

        /// <summary>Does this source reference a preset?</summary>
        [JsonIgnore]
        public bool HasPresetReference =>
            CONTEXT_PROPS_RAW != null &&
            CONTEXT_PROPS_RAW.Contains(SystemConstants.ConfigKeys.PresetRef);

        // ============================================================
        // SECTION 6: VALIDATION
        // ============================================================

        public IEnumerable<ValidationResult> Validate()
        {
            // 1. SOURCE_KEY — mandatory
            if (string.IsNullOrWhiteSpace(SOURCE_KEY))
            {
                yield return ValidationResult.Critical(
                    nameof(SOURCE_KEY),
                    "SOURCE_KEY is mandatory and cannot be empty.",
                    SystemConstants.ErrorCodes.MissingRequired);
                yield break;
            }

            // 2. TARGET_ENTITY_KEY — mandatory
            if (string.IsNullOrWhiteSpace(TARGET_ENTITY_KEY))
                yield return ValidationResult.Critical(
                    nameof(TARGET_ENTITY_KEY),
                    $"Source '{SOURCE_KEY}' is missing TARGET_ENTITY_KEY.",
                    SystemConstants.ErrorCodes.MissingRequired);

            // 3. PROFILE_KEY — mandatory
            if (string.IsNullOrWhiteSpace(PROFILE_KEY))
                yield return ValidationResult.Fail(
                    nameof(PROFILE_KEY),
                    $"Source '{SOURCE_KEY}' is missing PROFILE_KEY.",
                    SystemConstants.ErrorCodes.MissingRequired);

            // 4. SOURCE_URI — mandatory and must look like a URI or path
            if (string.IsNullOrWhiteSpace(SOURCE_URI))
            {
                yield return ValidationResult.Critical(
                    nameof(SOURCE_URI),
                    $"Source '{SOURCE_KEY}' is missing SOURCE_URI.",
                    SystemConstants.ErrorCodes.MissingRequired);
            }
            else if (!SOURCE_URI.StartsWith("http", StringComparison.OrdinalIgnoreCase) &&
                     !SOURCE_URI.StartsWith("/", StringComparison.Ordinal) &&
                     !SOURCE_URI.Contains("\\") &&
                     SOURCE_URI.Length < 10)
            {
                yield return ValidationResult.Warn(
                    nameof(SOURCE_URI),
                    $"Source '{SOURCE_KEY}' has an unusual SOURCE_URI: '{SOURCE_URI}'.",
                    SystemConstants.ErrorCodes.InvalidFormat);
            }

            // 5. DISPLAY_LABEL — recommended
            if (string.IsNullOrWhiteSpace(DISPLAY_LABEL))
                yield return ValidationResult.Warn(
                    nameof(DISPLAY_LABEL),
                    $"Source '{SOURCE_KEY}' has no DISPLAY_LABEL. It will not appear in sync logs.",
                    SystemConstants.ErrorCodes.MissingRequired);
        }

        public override string ToString() =>
            $"[{TARGET_ENTITY_KEY}/{PROFILE_KEY}] {DISPLAY_LABEL ?? SOURCE_KEY}";
    }

    // ============================================================
    // NESTED: SourceContextProps
    // ============================================================

    /// <summary>
    /// Resolved source context settings from CONTEXT_PROPS_RAW.
    /// Built once by PresetResolver — zero parse cost on every read.
    /// </summary>
    public sealed class SourceContextProps
    {
        /// <summary>
        /// The type of this data source.
        /// Allowed: GoogleSheetTsv | LocalCsv | RestApi | LocalSqlite
        /// Default: GoogleSheetTsv
        /// </summary>
        public SourceType SourceType { get; set; } = SourceType.GoogleSheetTsv;

        /// <summary>
        /// How often this source should be synced automatically.
        /// Allowed: Manual | OnStartup | Daily | Weekly
        /// Default: Manual
        /// </summary>
        public SyncFrequency SyncFreq { get; set; } = SyncFrequency.Manual;

        /// <summary>
        /// Number of header rows to skip at the top of the source file.
        /// Use when the first row(s) are metadata, not column headers.
        /// Default: 0
        /// </summary>
        public int SkipRows { get; set; } = 0;

        /// <summary>
        /// Expected encoding of the source file.
        /// Default: "UTF-8"
        /// Example: "UTF-8" / "windows-1256" (Arabic) / "ISO-8859-1"
        /// </summary>
        public string Encoding { get; set; } = "UTF-8";

        /// <summary>
        /// Column delimiter for CSV sources.
        /// Ignored for GoogleSheetTsv (always tab-delimited).
        /// Default: ","
        /// </summary>
        public string Delimiter { get; set; } = ",";

        /// <summary>
        /// Request timeout in seconds for HTTP sources.
        /// Default: 30
        /// </summary>
        public int TimeoutSeconds { get; set; } = 30;

        /// <summary>Fills null/default values from parent/preset config.</summary>
        public void Merge(SourceContextProps parent)
        {
            if (parent == null) return;
            if (SourceType == SourceType.GoogleSheetTsv) SourceType = parent.SourceType;
            if (SyncFreq == SyncFrequency.Manual) SyncFreq = parent.SyncFreq;
            if (SkipRows == 0) SkipRows = parent.SkipRows;
            if (Encoding == "UTF-8") Encoding = parent.Encoding;
            if (Delimiter == ",") Delimiter = parent.Delimiter;
            if (TimeoutSeconds == 30) TimeoutSeconds = parent.TimeoutSeconds;
        }
    }
}

/*
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * USER GUIDE — SYS_DATA_SOURCES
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
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * SECTION A — IDENTITY COLUMNS
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * ┌──────────────────┬────────────────────────────────────────────────────────────────────────────┐
 * │ SOURCE_KEY       │ 🔴 CRITICAL                                                                │
 * ├──────────────────┼────────────────────────────────────────────────────────────────────────────┤
 * │ Role             │ Unique primary key for this data source record.                             │
 * │ Convention       │ "{TARGET_ENTITY_KEY}_{PROFILE_KEY}" — keep consistent.                    │
 * │ Examples         │ "T_MATERIAL_PRICES_KSA_2025"                                               │
 * │                  │ "SYS_EXCHANGE_RATES_DEFAULT"                                               │
 * │ Future           │ Frozen — no change planned.                                                │
 * └──────────────────┴────────────────────────────────────────────────────────────────────────────┘
 *
 * ┌──────────────────────┬────────────────────────────────────────────────────────────────────────┐
 * │ TARGET_ENTITY_KEY    │ 🔴 CRITICAL                                                            │
 * ├──────────────────────┼────────────────────────────────────────────────────────────────────────┤
 * │ Role                 │ Links this source to its destination table in SYS_DEFINITIONS.         │
 * │ Rules                │ Must match an existing ENTITY_KEY exactly.                             │
 * │ Example              │ "T_MATERIAL_PRICES"                                                    │
 * └──────────────────────┴────────────────────────────────────────────────────────────────────────┘
 *
 * ┌─────────────┬─────────────────────────────────────────────────────────────────────────────────┐
 * │ PROFILE_KEY │ 🔴 CRITICAL                                                                     │
 * ├─────────────┼─────────────────────────────────────────────────────────────────────────────────┤
 * │ Role        │ Identifies which mapping profile (SYS_DATA_MAP) to apply for this source.       │
 * │             │ One table can have multiple sources — each with a different profile.             │
 * │ Examples    │ "DEFAULT"   → single source, standard mapping                                   │
 * │             │ "KSA_2025"  → Saudi Arabia prices, 2025 sheet                                   │
 * │             │ "UAE_2024"  → UAE prices, 2024 sheet                                            │
 * │ Future      │ AUTO profile: system auto-detects the best mapping from headers.                │
 * └─────────────┴─────────────────────────────────────────────────────────────────────────────────┘
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * SECTION B — SOURCE COLUMNS
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * ┌────────────┬────────────────────────────────────────────────────────────────────────────────────┐
 * │ SOURCE_URI │ 🔴 CRITICAL                                                                        │
 * ├────────────┼────────────────────────────────────────────────────────────────────────────────────┤
 * │ Role       │ The full address of the data. SyncManager fetches from this URI.                   │
 * ├────────────┼────────────────────────────────────────────────────────────────────────────────────┤
 * │ Google TSV │ Publish sheet → File → Share → Publish to web → TSV format → copy URL            │
 * │            │ "https://docs.google.com/spreadsheets/d/SHEET_ID/export?format=tsv&gid=GID"       │
 * │ Local CSV  │ Absolute path: "C:\Data\material_prices.csv"                                      │
 * │ REST API   │ Full URL: "https://api.example.com/v1/prices"                                     │
 * ├────────────┼────────────────────────────────────────────────────────────────────────────────────┤
 * │ Future     │ Parameterized URI: "...&year={YEAR}&region={REGION}"                              │
 * │            │ Effect: SyncManager substitutes values from AddinState before fetching.           │
 * └────────────┴────────────────────────────────────────────────────────────────────────────────────┘
 *
 * ┌─────────────┬───────────────────────────────────────────────────────────────────────────────────┐
 * │ VERSION_TAG │ 🟡 USEFUL                                                                         │
 * ├─────────────┼───────────────────────────────────────────────────────────────────────────────────┤
 * │ Role        │ SyncManager compares this stored tag with the remote source tag.                  │
 * │             │ If they match → skip sync (data unchanged). Saves bandwidth and time.             │
 * │ Examples    │ "2025-03" / "v4.2" / "20250311" / "Q1-2025"                                      │
 * │ Future      │ Auto-hash: SyncManager computes content hash and stores it automatically.        │
 * └─────────────┴───────────────────────────────────────────────────────────────────────────────────┘
 *
 * ┌───────────────┬─────────────────────────────────────────────────────────────────────────────────┐
 * │ DISPLAY_LABEL │ 🟠 IMPORTANT                                                                    │
 * ├───────────────┼─────────────────────────────────────────────────────────────────────────────────┤
 * │ Role          │ Shown in sync logs, progress bars, and error messages.                          │
 * │               │ Without it, logs show raw SOURCE_KEY — harder to read.                         │
 * │ Examples      │ "KSA Material Prices Q1 2025"                                                  │
 * │               │ "USD/SAR Exchange Rates"                                                        │
 * └───────────────┴─────────────────────────────────────────────────────────────────────────────────┘
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * SECTION C — ACCESS COLUMNS
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * ┌─────────────────┬───────────────────────────────────────────────────────────────────────────────┐
 * │ MIN_LICENSE_REQ │ 🔴 CRITICAL                                                                   │
 * ├─────────────────┼───────────────────────────────────────────────────────────────────────────────┤
 * │ Role            │ SyncManager checks this before fetching. Lower-tier users are blocked.        │
 * │ Values          │ Free | Standard | Premium | Admin                                             │
 * │ Note            │ Should be ≥ the parent table's LICENSE_TIER.                                  │
 * │                 │ A Free table cannot have a Premium-only source — that would break the UX.    │
 * └─────────────────┴───────────────────────────────────────────────────────────────────────────────┘
 *
 * ┌───────────┬─────────────────────────────────────────────────────────────────────────────────────┐
 * │ IS_ACTIVE │ 🔴 CRITICAL                                                                         │
 * ├───────────┼─────────────────────────────────────────────────────────────────────────────────────┤
 * │ Role      │ Master switch for this source.                                                       │
 * │           │ false = SyncManager skips it. Table may appear empty if all sources are inactive.   │
 * │ Use cases │ - Temporarily disable a source during data preparation                              │
 * │           │ - Deactivate old year sources without deleting them                                 │
 * │           │ - A/B test between two sources for the same table                                   │
 * └───────────┴─────────────────────────────────────────────────────────────────────────────────────┘
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * SECTION D — CONTEXT_PROPS (JSON Bag)
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * ┌──────────────────┬────────────────────────────────────────────────────────────────────────────┐
 * │ CONTEXT_PROPS    │ 🟠 IMPORTANT                                                               │
 * ├──────────────────┼────────────────────────────────────────────────────────────────────────────┤
 * │ Role             │ Controls HOW SyncManager fetches and parses the source.                    │
 * │ Input            │ Option 1: {"$preset": "GOOGLE_TSV"}                                        │
 * │                  │ Option 2: {"SourceType": "GoogleSheetTsv", "SyncFreq": "Daily"}            │
 * │                  │ Option 3: {"$preset": "GOOGLE_TSV", "SyncFreq": "Weekly"}                  │
 * ├──────────────────┼────────────────────────────────────────────────────────────────────────────┤
 * │ SourceType       │ GoogleSheetTsv (default) | LocalCsv | RestApi | LocalSqlite                │
 * │ SyncFreq         │ Manual (default) | OnStartup | Daily | Weekly                              │
 * │ SkipRows         │ Integer ≥ 0. Rows to skip at the top of the file. Default: 0               │
 * │ Encoding         │ "UTF-8" (default) | "windows-1256" | "ISO-8859-1"                          │
 * │ Delimiter        │ "," (default for CSV) | ";" | "\t" — ignored for GoogleSheetTsv            │
 * │ TimeoutSeconds   │ Integer. HTTP request timeout. Default: 30                                  │
 * ├──────────────────┼────────────────────────────────────────────────────────────────────────────┤
 * │ Future keys      │ RetryCount: int — number of retry attempts on failure                       │
 * │                  │ AuthHeader: string — Bearer token for authenticated APIs                    │
 * │                  │ ProxyUri: string — HTTP proxy for restricted networks                       │
 * │                  │ PostBody: JSON — request body for POST-based APIs                           │
 * │                  │ Effect: add property to SourceContextProps, zero impact on existing sources │
 * └──────────────────┴────────────────────────────────────────────────────────────────────────────┘
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * SECTION E — MULTI-SOURCE PATTERN
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * One table can have multiple active sources. DataIngestionService merges them all.
 *
 * Example: T_MATERIAL_PRICES fed from 3 regions simultaneously:
 *
 *  SOURCE_KEY                     TARGET_ENTITY_KEY      PROFILE_KEY   IS_ACTIVE
 *  ─────────────────────────────────────────────────────────────────────────────
 *  T_MATERIAL_PRICES_KSA_2025     T_MATERIAL_PRICES      KSA_2025      true
 *  T_MATERIAL_PRICES_UAE_2025     T_MATERIAL_PRICES      UAE_2025      true
 *  T_MATERIAL_PRICES_EGY_2025     T_MATERIAL_PRICES      EGY_2025      true
 *
 * Each PROFILE_KEY maps to a different set of column mappings in SYS_DATA_MAP.
 * STORAGE_STRATEGY on the table (MergeUpsert) handles deduplication automatically.
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * SECTION F — QUICK REFERENCE TABLE
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 *  Column            Priority   Default          Allowed Values
 *  ──────────────────────────────────────────────────────────────────────────────────────────────
 *  SOURCE_KEY        🔴         (required)       UPPER_SNAKE_CASE, unique, convention: ENTITY_PROFILE
 *  TARGET_ENTITY_KEY 🔴         (required)       Must match SYS_DEFINITIONS.ENTITY_KEY
 *  PROFILE_KEY       🔴         (required)       Free text — matched with SYS_DATA_MAP.PROFILE_KEY
 *  SOURCE_URI        🔴         (required)       Full URL / file path
 *  VERSION_TAG       🟡         null             Any string — date, version, hash
 *  DISPLAY_LABEL     🟠         (required)       Any text — shown in logs and UI
 *  MIN_LICENSE_REQ   🔴         Free             Free | Standard | Premium | Admin
 *  IS_ACTIVE         🔴         true             true | false
 *  CONTEXT_PROPS     🟠         null             JSON direct | {"$preset":"KEY"} | mixed
 *  ──────────────────────────────────────────────────────────────────────────────────────────────
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 */