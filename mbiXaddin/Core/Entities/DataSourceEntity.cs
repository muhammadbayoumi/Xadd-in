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
 *   Identity   : SOURCE_KEY, TARGET_ENTITY_KEY, PROFILE_KEY, SOURCE_REGION
 *   Source     : SOURCE_URI, VERSION_TAG, DISPLAY_LABEL
 *   Access     : MIN_LICENSE_REQ, IS_ACTIVE
 *   JSON Bags  : CONTEXT_PROPS
 *
 * VALIDATION RULES (enforced in Validate()):
 *   SOURCE_KEY        — mandatory, cannot be empty (Critical → stops all further checks)
 *   TARGET_ENTITY_KEY — mandatory, must reference a valid SYS_DEFINITIONS.ENTITY_KEY
 *   PROFILE_KEY       — mandatory, must match a SYS_DATA_MAP.PROFILE_KEY
 *   SOURCE_URI        — mandatory, must be https:// or http:// or a local path
 *                       Google Sheets URIs must contain 'output=tsv' or 'format=tsv'
 *   DISPLAY_LABEL     — recommended (warning if missing — logs show raw SOURCE_KEY instead)
 *   SOURCE_REGION     — optional, validated against known region format if present
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using mbiXaddin.Core.Configuration;
using mbiXaddin.Core.Constants;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Utils;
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

        Hourly,
        /// <summary>Sync once per day (if not synced in the last 24 hours).</summary>
        Daily,
        /// <summary>Sync once per week.</summary>
        Weekly,
        Monthly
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
        /// Built once by ConfigResolver — zero parse cost on every read.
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


        // --- RIBBON_CONFIG ---

        /// <summary>
        /// Raw JSON for Ribbon button display settings when this source appears in menus.
        /// Used by RibbonContentBuilder.FillSources() to customize button appearance.
        /// Example: {"Label":"Egypt BOQ 2024","ScreenTip":"Official format","Icon":"file.svg"}
        /// </summary>
        [JsonProperty("RIBBON_CONFIG")]
        public string RIBBON_CONFIG_RAW { get; set; }

        /// <summary>
        /// Resolved Ribbon display settings.
        /// Parsed on first access — zero cost on subsequent reads.
        /// </summary>
        [JsonIgnore]
        public RibbonDisplayConfig RIBBON_CONFIG
        {
            get
            {
                // Use centralized JsonSafeParser. Failures are logged once
                // and surfaced via INVALID_JSON / VALIDATION_FAIL alerts in
                // ETL Inspector. Source key (SOURCE_KEY) is used as the
                // entity identifier here since DataSourceEntity is keyed
                // by SOURCE_KEY rather than ENTITY_KEY.
                if (_ribbonConfig == null)
                {
                    _ribbonConfig = JsonSafeParser.TryParse<RibbonDisplayConfig>(
                        RIBBON_CONFIG_RAW, SOURCE_KEY, "RIBBON_CONFIG");
                }
                return _ribbonConfig;
            }
            set => _ribbonConfig = value;
        }
        private RibbonDisplayConfig _ribbonConfig;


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
            (CONTEXT_PROPS_RAW != null && CONTEXT_PROPS_RAW.Contains(SystemConstants.ConfigKeys.PresetRef)) ||
            (RIBBON_CONFIG_RAW != null && RIBBON_CONFIG_RAW.Contains(SystemConstants.ConfigKeys.PresetRef));

        // ============================================================
        // SECTION 6: VALIDATION
        // ============================================================

        /// <summary>
        /// Validates all fields of this data source record.
        /// Called by ValidationOrchestrator.ValidateEntity() which handles the BEGIN/END log markers.
        /// Each yield return produces one log line — ✓ for pass, ✗ for warn/error/critical.
        /// </summary>
        public IEnumerable<ValidationResult> Validate()
        {
            // ── 1. SOURCE_KEY — Primary Key, mandatory ────────────────────────────────
            // Stop immediately if empty: every other message needs SOURCE_KEY to identify the row.
            if (string.IsNullOrWhiteSpace(SOURCE_KEY))
            {
                yield return ValidationResult.Critical(
                    nameof(SOURCE_KEY),
                    "[ERR_NULL] SOURCE_KEY is mandatory and cannot be empty. " +
                    "Convention: '{TARGET_ENTITY_KEY}_{PROFILE_KEY}' " +
                    "(e.g. 'T_MATERIAL_PRICES_KSA_2025'). " +
                    "All further validation for this row is skipped.",
                    SystemConstants.ErrorCodes.MissingRequired);
                yield break;
            }

            // ── 2. TARGET_ENTITY_KEY — FK → SYS_DEFINITIONS.ENTITY_KEY ──────────────
            if (string.IsNullOrWhiteSpace(TARGET_ENTITY_KEY))
            {
                yield return ValidationResult.Critical(
                    nameof(TARGET_ENTITY_KEY),
                    $"[ERR_NULL] Source '{SOURCE_KEY}' is missing TARGET_ENTITY_KEY. " +
                    "This field links the source to its destination table in SYS_DEFINITIONS. " +
                    "DataIngestionService cannot write any data without a valid target table. " +
                    "Fix: enter the exact ENTITY_KEY from SYS_DEFINITIONS (e.g. 'T_MATERIAL_PRICES').",
                    SystemConstants.ErrorCodes.MissingRequired);
            }

            // ── 3. PROFILE_KEY — FK → SYS_DATA_MAP.PROFILE_KEY ───────────────────────
            if (string.IsNullOrWhiteSpace(PROFILE_KEY))
            {
                yield return ValidationResult.Fail(
                    nameof(PROFILE_KEY),
                    $"[ERR_NULL] Source '{SOURCE_KEY}' is missing PROFILE_KEY. " +
                    "PROFILE_KEY tells DataIngestionService which column mappings to use " +
                    "from SYS_DATA_MAP. Without it, no column can be mapped and the table " +
                    "will be empty after sync. " +
                    "Fix: enter the PROFILE_KEY that matches a group of rows in SYS_DATA_MAP " +
                    "(e.g. 'KSA_2025' / 'DEFAULT').",
                    SystemConstants.ErrorCodes.MissingRequired);
            }

            // ── 4. SOURCE_URI — the actual data address ────────────────────────────────
            if (string.IsNullOrWhiteSpace(SOURCE_URI))
            {
                yield return ValidationResult.Critical(
                    nameof(SOURCE_URI),
                    $"[ERR_NULL] Source '{SOURCE_KEY}' is missing SOURCE_URI. " +
                    "SyncManager cannot fetch any data without a URI. " +
                    "Fix for Google Sheets: File → Share → Publish to web → " +
                    "select sheet → TSV format → copy the URL into this field.",
                    SystemConstants.ErrorCodes.MissingRequired);
            }
            else
            {
                // ── 4a. URI format check ─────────────────────────────────────────────
                bool isHttp = SOURCE_URI.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                           || SOURCE_URI.StartsWith("http://", StringComparison.OrdinalIgnoreCase);

                bool isLocalPath = SOURCE_URI.StartsWith("/", StringComparison.Ordinal)
                                || SOURCE_URI.Contains("\\")
                                || (SOURCE_URI.Length >= 3 && SOURCE_URI[1] == ':'); // C:\...

                if (!isHttp && !isLocalPath)
                {
                    yield return ValidationResult.Fail(
                        nameof(SOURCE_URI),
                        $"[ERR_FORMAT] Source '{SOURCE_KEY}' has an invalid SOURCE_URI: '{SOURCE_URI}'. " +
                        "Expected: a URL starting with https:// or http://, " +
                        "or a local file path (C:\\... or /path/to/file). " +
                        "FTP, relative paths, and bare filenames are not supported.",
                        SystemConstants.ErrorCodes.InvalidFormat);
                }
                else if (isHttp)
                {
                    // ── 4b. HTTP URI sanity — must contain a domain dot ──────────────
                    string uriBody = SOURCE_URI.Substring(SOURCE_URI.IndexOf("//") + 2);
                    if (!uriBody.Contains("."))
                    {
                        yield return ValidationResult.Warn(
                            nameof(SOURCE_URI),
                            $"[ERR_FORMAT] Source '{SOURCE_KEY}': SOURCE_URI starts with http " +
                            $"but does not contain a valid domain (no '.' found): '{SOURCE_URI}'. " +
                            "Check for typos in the URL.",
                            SystemConstants.ErrorCodes.InvalidFormat);
                    }

                    // ── 4c. Google Sheets — must be published as TSV ─────────────────
                    // The most common mistake: user copies the Sheet edit URL instead of
                    // the published TSV URL. The edit URL opens a login page, not data.
                    bool isGoogleSheets = SOURCE_URI.IndexOf("docs.google.com",
                        StringComparison.OrdinalIgnoreCase) >= 0;

                    if (isGoogleSheets)
                    {
                        bool hasTsvParam =
                            SOURCE_URI.IndexOf("output=tsv", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            SOURCE_URI.IndexOf("format=tsv", StringComparison.OrdinalIgnoreCase) >= 0;

                        bool hasGid =
                            SOURCE_URI.IndexOf("gid=", StringComparison.OrdinalIgnoreCase) >= 0;

                        if (!hasTsvParam)
                        {
                            yield return ValidationResult.Fail(
                                nameof(SOURCE_URI),
                                $"[ERR_FORMAT] Source '{SOURCE_KEY}': Google Sheets URI is missing " +
                                "the TSV output parameter. " +
                                "The URL must contain '?output=tsv' or '&output=tsv'. " +
                                "Fix: in Google Sheets go to File → Share → Publish to web → " +
                                "select the exact sheet tab → choose 'Tab-separated values (.tsv)' → " +
                                "click Publish → copy the generated URL. " +
                                "Do NOT copy the browser URL from the sheet edit view.",
                                SystemConstants.ErrorCodes.InvalidFormat);
                        }

                        if (!hasGid)
                        {
                            yield return ValidationResult.Warn(
                                nameof(SOURCE_URI),
                                $"[ERR_FORMAT] Source '{SOURCE_KEY}': Google Sheets URI is missing " +
                                "the 'gid=' sheet tab parameter. " +
                                "Without it, the URL always reads the first tab regardless of " +
                                "which tab you intended. " +
                                "Fix: the published TSV URL should include '&gid=NNNNNNNN'. " +
                                "Check that you published the correct tab.",
                                SystemConstants.ErrorCodes.InvalidFormat);
                        }
                    }

                }

                // ── 4d. Local CSV — file must have a known extension ─────────────
                else if (isLocalPath)
                {
                    // ── 4d. Local file — must have a known data file extension ───────
                    bool isLocalCsvUri =
                        SOURCE_URI.IndexOf(".csv", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        SOURCE_URI.IndexOf(".tsv", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        SOURCE_URI.IndexOf(".txt", StringComparison.OrdinalIgnoreCase) >= 0;

                    if (!isLocalCsvUri)
                    {
                        yield return ValidationResult.Warn(
                            nameof(SOURCE_URI),
                            $"[ERR_FORMAT] Source '{SOURCE_KEY}': local path '{SOURCE_URI}' " +
                            "does not have a recognised data file extension (.csv / .tsv / .txt). " +
                            "Ensure the file exists and is readable by the application.",
                            SystemConstants.ErrorCodes.InvalidFormat);
                    }
                }

            }

            // ── 5. SOURCE_REGION — optional but validated if present ──────────────────
            // Accepted: 2-letter ISO country codes, "GLOBAL", or empty.
            if (!string.IsNullOrWhiteSpace(SOURCE_REGION))
            {
                string regionUpper = SOURCE_REGION.Trim().ToUpperInvariant();
                bool isGlobal = regionUpper == "GLOBAL";
                bool isIsoCode = regionUpper.Length == 2 &&
                                   regionUpper[0] >= 'A' && regionUpper[0] <= 'Z' &&
                                   regionUpper[1] >= 'A' && regionUpper[1] <= 'Z';

                if (!isGlobal && !isIsoCode)
                {
                    yield return ValidationResult.Warn(
                        nameof(SOURCE_REGION),
                        $"[ERR_FORMAT] Source '{SOURCE_KEY}': SOURCE_REGION='{SOURCE_REGION}' " +
                        "is not a recognised value. " +
                        "Accepted values: a 2-letter ISO country code (e.g. 'SA', 'EG', 'AE') " +
                        "or 'GLOBAL' (accessible to all users). " +
                        "An unrecognised region code will cause SecurityContext.CanSyncSource() " +
                        "to block all users from syncing this source.",
                        SystemConstants.ErrorCodes.InvalidFormat);
                }
            }

            // ── 6. DISPLAY_LABEL — recommended ────────────────────────────────────────
            // Not critical, but without it the sync log shows raw SOURCE_KEY which is
            // harder to read, especially when multiple sources feed the same table.
            if (string.IsNullOrWhiteSpace(DISPLAY_LABEL))
            {
                yield return ValidationResult.Warn(
                    nameof(DISPLAY_LABEL),
                    $"[ERR_NULL] Source '{SOURCE_KEY}' has no DISPLAY_LABEL. " +
                    "Sync logs and progress bars will show the raw SOURCE_KEY instead, " +
                    "which is harder to read. " +
                    "Fix: add a short human-readable label " +
                    "(e.g. 'KSA Material Prices Q1 2025').",
                    SystemConstants.ErrorCodes.MissingRequired);
            }

            // ── 7. IS_ACTIVE — log informational note when source is disabled ─────────
            // Not an error, but worth noting in the log so the user knows why
            // a table appears empty after sync.
            if (!IS_ACTIVE)
            {
                yield return ValidationResult.Warn(
                    nameof(IS_ACTIVE),
                    $"[INFO] Source '{SOURCE_KEY}' has IS_ACTIVE=false. " +
                    "SyncManager will skip this source entirely. " +
                    $"If the table '{TARGET_ENTITY_KEY}' has no other active sources, " +
                    "it will appear EMPTY in Excel after sync. " +
                    "This is expected behaviour if the source is intentionally disabled.",
                    SystemConstants.ErrorCodes.InvalidFormat);
            }

            // ── 8. Config bags — JSON syntax + unknown keys (silent-typo guard) ───────
            foreach (var r in ConfigValidator.ValidateBag<SourceContextProps>("CONTEXT_PROPS", CONTEXT_PROPS_RAW)) yield return r;
            foreach (var r in ConfigValidator.ValidateBag<RibbonDisplayConfig>("RIBBON_CONFIG", RIBBON_CONFIG_RAW)) yield return r;
            foreach (var r in ConfigValidator.ValidateAllowed("RIBBON_CONFIG", "ControlSize", RIBBON_CONFIG?.ControlSize, ConfigVocabulary.ControlSizes)) yield return r;
        }
        public override string ToString() =>
            $"[{TARGET_ENTITY_KEY}/{PROFILE_KEY}] {DISPLAY_LABEL ?? SOURCE_KEY}";
    }

    // ============================================================
    // NESTED: SourceContextProps
    // ============================================================

    /// <summary>
    /// Resolved source context settings from CONTEXT_PROPS_RAW.
    /// Built once by ConfigResolver — zero parse cost on every read.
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

        /// <summary>
        /// Direct download URL for DownloadEngine.
        /// Used when ActionClass="DownloadService" in RIBBON_CONFIG.
        /// Separate from SOURCE_URI (which is for data sync, not file download).
        /// Example: "https://docs.google.com/spreadsheets/d/.../export?format=xlsx"
        /// </summary>
        public string ActionUrl { get; set; }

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
 *  RIBBON_CONFIG     🟢         null             JSON — Label, ScreenTip, Icon, Group, ActionClass...
 *  SOURCE_REGION     🟡         "GLOBAL"         2-letter ISO code or "GLOBAL"
 *  ──────────────────────────────────────────────────────────────────────────────────────────────
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * FUTURE ROADMAP — DataSourceEntity
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * ── SourceType enum — future values ──────────────────────────────────────────────────────────────
 *   JsonApi     — REST API returning JSON (vs current RestApi which is generic).
 *                 Effect: DataIngestionService uses JSON parser instead of TSV parser.
 *   GraphQL     — GraphQL endpoint.
 *   FtpFile     — FTP/SFTP file source.
 *   AzureBlob   — Azure Blob Storage.
 *   Effect: add enum value + add fetch handler in SyncManager.
 *
 * ── SourceContextProps — future properties ───────────────────────────────────────────────────────
 *   AuthHeader      (string)  — "Bearer xxx" for authenticated REST APIs.
 *   RetryCount      (int)     — number of retry attempts on fetch failure. Default: 3.
 *   ProxyUri        (string)  — HTTP proxy for restricted networks.
 *   PostBody        (string)  — JSON request body for POST-based APIs.
 *   CertThumbprint  (string)  — client certificate for mutual TLS authentication.
 *   RateLimitMs     (int)     — delay between requests for rate-limited APIs.
 *   To add: property in SourceContextProps + handle in SyncManager/HttpClientService.
 *   No changes in: ConfigResolver, TsvParser, MetadataOrchestrator, DB schema.
 *
 * ── SyncFreq — currently defined but NOT used in code ────────────────────────────────────────────
 *   SyncManager ignores SyncFreq — all syncs happen on boot or manual trigger.
 *   To activate: SyncManager should read source.CONTEXT_PROPS.SyncFreq and compare
 *   with _SYS_SYNC_STATE.SyncedAt to decide if a sync is due.
 *   Implementation: ~15 lines in SyncManager.ShouldSyncSource().
 *
 * ── Credentials / Authentication ─────────────────────────────────────────────────────────────────
 *   Currently all sources are public (Google Sheets published URLs — no auth needed).
 *   When REST API with auth is needed, add AuthHeader to SourceContextProps (not a new column).
 *   SOURCE_URI is already excluded from SQLite storage (security) — same pattern for AuthHeader.
 *
 * ── Source Health Monitoring ─────────────────────────────────────────────────────────────────────
 *   Future: track consecutive failures per source in _SYS_SYNC_STATE.
 *   After N failures → auto-disable source (IS_ACTIVE=false) and alert admin.
 *   Requires: FailCount column in _SYS_SYNC_STATE + logic in SyncManager.
 *
 * ── Parameterized URI ────────────────────────────────────────────────────────────────────────────
 *   Future: support variables in SOURCE_URI:
 *     "https://api.example.com/prices?year={YEAR}&region={REGION}"
 *   SyncManager substitutes values from AddinState before fetching.
 *   Requires: simple string.Replace in SyncManager before HTTP call.
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 */