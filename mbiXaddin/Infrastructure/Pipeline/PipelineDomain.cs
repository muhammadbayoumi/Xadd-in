// PipelineDomain.cs — the pipeline vocabulary in one file, on two separate axes:
//   • EVENT axis — PipelineEventType + PipelineEventTypes: the typed taxonomy of what happened
//     during a run, stored in _SYS_PIPELINE_LOG.EVENT_TYPE.
//   • ALERT axis — AlertCategory + AlertDescriptor + AlertCatalog: the registry of persistent
//     alert types, stored in _SYS_PERSISTENT_ALERTS.ALERT_TYPE.
// Everything here is dependency-free, so the whole file links into the net8 test projects.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace mbiXaddin.Infrastructure.Pipeline
{
    // ════════════════════════════════════════════════════════════
    // EVENT AXIS — typed taxonomy of pipeline events
    // ════════════════════════════════════════════════════════════

    /// <summary>
    /// Typed taxonomy of pipeline EVENT types (pipeline-observability roadmap P2) — the canonical
    /// replacement for the stringly-typed <c>PipelineEvent</c> constants stored in
    /// <c>_SYS_PIPELINE_LOG.EVENT_TYPE</c>. The legacy constants (in PipelineLogger.cs) are still
    /// used by the producers — that vocabulary consolidation was deliberately deferred (G5) —
    /// but <see cref="PipelineEventTypes.ToToken"/> emits the EXACT legacy token, so both
    /// vocabularies write the same DB format.
    ///
    /// NOTE: persistent-ALERT types (PK_MISSING, MANDATORY_UNMAPPED, …) are a SEPARATE axis owned by
    /// <see cref="AlertCatalog"/> below and are intentionally NOT included here.
    /// </summary>
    public enum PipelineEventType
    {
        Unknown = 0,

        // Sync lifecycle
        SyncStart, SyncEnd, SyncSkip,

        // Validation
        Validate, ValidateWarn, ValidateFail,

        // Schema
        SchemaDrift, SchemaCreate, SchemaDrop,

        // Column mapping
        MapResolve, MapFail, MapConstant, MapContext, MapFormula,

        // Data transforms
        Transform, TransformFail, TransformStep,

        // Data ingestion
        Ingest, RowDrop, RowSkip,

        // Default values
        DefaultUsed, NullStored,

        // Type conversion
        TypeConvert, TypeConvertFail,

        // Preset resolution
        PresetOk, PresetFail, PresetMissing,

        // General
        Warning, Error, Info,

        // Cross-reference integrity
        OrphanColumn, OrphanSource, NoMapping, DuplicateKey,

        // License / access
        AccessBlocked, AccessTeaser, RegionBlocked
    }

    /// <summary>
    /// String-token bridge for <see cref="PipelineEventType"/>. The tokens mirror the legacy
    /// <c>PipelineEvent</c> constants EXACTLY, so it round-trips with data already in
    /// <c>_SYS_PIPELINE_LOG</c>. Pure, culture-invariant, never throws.
    /// </summary>
    public static class PipelineEventTypes
    {
        // Single source of truth: enum -> the exact EVENT_TYPE token written to the DB.
        private static readonly Dictionary<PipelineEventType, string> _toToken =
            new Dictionary<PipelineEventType, string>
            {
                { PipelineEventType.SyncStart, "SYNC_START" },
                { PipelineEventType.SyncEnd, "SYNC_END" },
                { PipelineEventType.SyncSkip, "SYNC_SKIP" },
                { PipelineEventType.Validate, "VALIDATE" },
                { PipelineEventType.ValidateWarn, "VALIDATE_WARN" },
                { PipelineEventType.ValidateFail, "VALIDATE_FAIL" },
                { PipelineEventType.SchemaDrift, "SCHEMA_DRIFT" },
                { PipelineEventType.SchemaCreate, "SCHEMA_CREATE" },
                { PipelineEventType.SchemaDrop, "SCHEMA_DROP" },
                { PipelineEventType.MapResolve, "MAP_RESOLVE" },
                { PipelineEventType.MapFail, "MAP_FAIL" },
                { PipelineEventType.MapConstant, "MAP_CONSTANT" },
                { PipelineEventType.MapContext, "MAP_CONTEXT" },
                { PipelineEventType.MapFormula, "MAP_FORMULA" },
                { PipelineEventType.Transform, "TRANSFORM" },
                { PipelineEventType.TransformFail, "TRANSFORM_FAIL" },
                { PipelineEventType.TransformStep, "TRANSFORM_STEP" },
                { PipelineEventType.Ingest, "INGEST" },
                { PipelineEventType.RowDrop, "ROW_DROP" },
                { PipelineEventType.RowSkip, "ROW_SKIP" },
                { PipelineEventType.DefaultUsed, "DEFAULT_USED" },
                { PipelineEventType.NullStored, "NULL_STORED" },
                { PipelineEventType.TypeConvert, "TYPE_CONVERT" },
                { PipelineEventType.TypeConvertFail, "TYPE_CONVERT_FAIL" },
                { PipelineEventType.PresetOk, "PRESET_OK" },
                { PipelineEventType.PresetFail, "PRESET_FAIL" },
                { PipelineEventType.PresetMissing, "PRESET_MISSING" },
                { PipelineEventType.Warning, "WARNING" },
                { PipelineEventType.Error, "ERROR" },
                { PipelineEventType.Info, "INFO" },
                { PipelineEventType.OrphanColumn, "ORPHAN_COLUMN" },
                { PipelineEventType.OrphanSource, "ORPHAN_SOURCE" },
                { PipelineEventType.NoMapping, "NO_MAPPING" },
                { PipelineEventType.DuplicateKey, "DUPLICATE_KEY" },
                { PipelineEventType.AccessBlocked, "ACCESS_BLOCKED" },
                { PipelineEventType.AccessTeaser, "ACCESS_TEASER" },
                { PipelineEventType.RegionBlocked, "REGION_BLOCKED" },
            };

        private static readonly Dictionary<string, PipelineEventType> _fromToken = BuildReverse();

        private static Dictionary<string, PipelineEventType> BuildReverse()
        {
            var d = new Dictionary<string, PipelineEventType>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in _toToken) d[kv.Value] = kv.Key;
            return d;
        }

        /// <summary>The exact EVENT_TYPE token to store. <see cref="PipelineEventType.Unknown"/> (or any
        /// unmapped value) falls back to "INFO" — a valid, neutral token.</summary>
        public static string ToToken(PipelineEventType type) =>
            _toToken.TryGetValue(type, out var token) ? token : "INFO";

        /// <summary>Parses a stored EVENT_TYPE token (case- and whitespace-insensitive); unrecognised
        /// or empty input returns <see cref="PipelineEventType.Unknown"/>.</summary>
        public static PipelineEventType FromToken(string token)
        {
            if (string.IsNullOrWhiteSpace(token)) return PipelineEventType.Unknown;
            return _fromToken.TryGetValue(token.Trim(), out var t) ? t : PipelineEventType.Unknown;
        }

        /// <summary>True if the token maps to a known pipeline event type.</summary>
        public static bool IsKnown(string token) => FromToken(token) != PipelineEventType.Unknown;
    }

    // ════════════════════════════════════════════════════════════
    // ALERT AXIS — registry of persistent alert types
    // ════════════════════════════════════════════════════════════
    //
    // Central registry of all persistent alert types used across the add-in.
    // Single source of truth for: alert type strings, badge styling, default
    // severity, category (user/system/config), and human-readable descriptions.
    //
    // DESIGN GOAL: eliminate the previous 4-way duplication where each alert
    // type was defined in 4 places (PipelineLogger constants, producer call
    // sites, EtlLogBuilder switch case, and any UI category filter). With this
    // catalog, adding a new alert requires touching ONE place.
    //
    // USAGE:
    //      // Producer side (in DataIngestionService, MetadataOrchestrator, etc.):
    //      _pipeLog.RaiseAlert(entityKey, AlertCatalog.InvalidJson,
    //                          $"EXPORT_CONFIG malformed: {ex.Message}");
    //
    //      // Consumer side (in EtlLogBuilder):
    //      var descriptor = AlertCatalog.GetByType(alertType) ?? AlertCatalog.Unknown;
    //      var badge = EtlStyles.Badge(descriptor.BadgeStyle, descriptor.BadgeText);

    /// <summary>
    /// Classifies alerts so the UI can group/filter them appropriately.
    /// User-actionable alerts go in a "Fix in Sheet" section, system alerts
    /// go in a "Technical Issues" section, etc.
    /// </summary>
    public enum AlertCategory
    {
        /// <summary>
        /// User-actionable. Caused by data the user entered in Google Sheets
        /// (typos, malformed JSON, missing required fields, etc.).
        /// The user can fix these by editing the Sheet.
        /// </summary>
        UserData = 0,

        /// <summary>
        /// Configuration mismatch between sheets. Examples: orphan mappings,
        /// PK not in DataMap, schema drift.
        /// User can fix by adjusting cross-sheet references.
        /// </summary>
        Configuration = 1,

        /// <summary>
        /// System-level issue. Examples: DB locked, network failure,
        /// internal exception.
        /// User cannot fix directly — usually needs restart or admin help.
        /// </summary>
        System = 2
    }

    /// <summary>
    /// Immutable descriptor for one alert type. Contains everything any
    /// component needs to know about the alert: storage key, display badge,
    /// severity, category, and human description.
    /// </summary>
    public sealed class AlertDescriptor
    {
        /// <summary>
        /// Storage key — exactly the string written to
        /// _SYS_PERSISTENT_ALERTS.ALERT_TYPE column.
        /// MUST be uppercase snake_case and stable forever (changing it
        /// breaks deduplication of existing alerts in the DB).
        /// </summary>
        public string Type { get; }

        /// <summary>
        /// Badge style class for ETL HTML rendering.
        /// One of: "err", "warn", "info", "skip".
        /// Maps to CSS classes defined in EtlStyles.
        /// </summary>
        public string BadgeStyle { get; }

        /// <summary>
        /// Short text shown inside the badge (3-7 chars typical).
        /// Examples: "PK", "REQ", "JSON", "ORPHAN".
        /// </summary>
        public string BadgeText { get; }

        /// <summary>
        /// Default severity used when LogPersistentAlert is called without
        /// an explicit override. Must be one of PipelineSeverity constants.
        /// </summary>
        public string DefaultSeverity { get; }

        /// <summary>
        /// Category for UI grouping and filtering.
        /// </summary>
        public AlertCategory Category { get; }

        /// <summary>
        /// Human-readable description of what this alert means and how to
        /// fix it. Shown in tooltips or detail panes.
        /// </summary>
        public string Description { get; }

        public AlertDescriptor(
            string type,
            string badgeStyle,
            string badgeText,
            string defaultSeverity,
            AlertCategory category,
            string description)
        {
            if (string.IsNullOrWhiteSpace(type))
                throw new ArgumentException("AlertDescriptor.Type cannot be null/empty.", nameof(type));
            if (string.IsNullOrWhiteSpace(badgeStyle))
                throw new ArgumentException("AlertDescriptor.BadgeStyle cannot be null/empty.", nameof(badgeStyle));
            if (string.IsNullOrWhiteSpace(badgeText))
                throw new ArgumentException("AlertDescriptor.BadgeText cannot be null/empty.", nameof(badgeText));
            if (string.IsNullOrWhiteSpace(defaultSeverity))
                throw new ArgumentException("AlertDescriptor.DefaultSeverity cannot be null/empty.", nameof(defaultSeverity));

            Type = type;
            BadgeStyle = badgeStyle;
            BadgeText = badgeText;
            DefaultSeverity = defaultSeverity;
            Category = category;
            Description = description ?? string.Empty;
        }

        public override string ToString() =>
            $"[{Type}] {Category} / {DefaultSeverity} — {Description}";
    }

    /// <summary>
    /// Central registry of every alert type the add-in knows about.
    /// Adding a new alert: declare it as a public static readonly field below,
    /// then add it to <see cref="_all"/>. The lookup table is built lazily
    /// once on first access. Static class — no DI needed; all members immutable.
    /// </summary>
    public static class AlertCatalog
    {
        // ─────────────────────────────────────────────────────────────────
        // EXISTING ALERT TYPES — preserved verbatim from previous code so
        // alerts already stored in DB continue to deduplicate correctly.
        // (Type strings are storage keys — never change them.)
        // ─────────────────────────────────────────────────────────────────

        /// <summary>
        /// Primary key column declared in SYS_SCHEMA_RULES has no mapping
        /// in SYS_DATA_MAP. Without this, rows cannot be uniquely identified
        /// and Sync fails. User must add a row to SYS_DATA_MAP for the PK.
        /// </summary>
        public static readonly AlertDescriptor PkMissing = new AlertDescriptor(
            type: "PK_MISSING",
            badgeStyle: "err",
            badgeText: "PK",
            defaultSeverity: "ERROR",
            category: AlertCategory.Configuration,
            description: "Primary key column has no mapping in SYS_DATA_MAP. Sync cannot proceed.");

        /// <summary>
        /// A column marked mandatory (IS_MANDATORY=true) in SYS_SCHEMA_RULES
        /// has no corresponding mapping in SYS_DATA_MAP. Resulting rows would
        /// have NULL in a mandatory field.
        /// </summary>
        public static readonly AlertDescriptor MandatoryUnmapped = new AlertDescriptor(
            type: "MANDATORY_UNMAPPED",
            badgeStyle: "err",
            badgeText: "REQ",
            defaultSeverity: "ERROR",
            category: AlertCategory.Configuration,
            description: "Mandatory column has no mapping. Add a row to SYS_DATA_MAP for this field.");

        /// <summary>
        /// A row in SYS_DATA_MAP references a TARGET_ATTRIBUTE_KEY that does
        /// not exist in SYS_SCHEMA_RULES. The mapping is silently ignored at
        /// runtime to prevent SQL errors.
        /// </summary>
        public static readonly AlertDescriptor OrphanMapping = new AlertDescriptor(
            type: "ORPHAN_MAPPING",
            badgeStyle: "warn",
            badgeText: "ORPHAN",
            defaultSeverity: "WARN",
            category: AlertCategory.Configuration,
            description: "Mapping references a column that does not exist in SYS_SCHEMA_RULES.");

        /// <summary>
        /// An ATTRIBUTE_KEY contains whitespace characters. SQLite supports
        /// it via brackets but it complicates queries and is bad practice.
        /// </summary>
        public static readonly AlertDescriptor KeySpaces = new AlertDescriptor(
            type: "KEY_SPACES",
            badgeStyle: "warn",
            badgeText: "SPACES",
            defaultSeverity: "WARN",
            category: AlertCategory.UserData,
            description: "ATTRIBUTE_KEY contains whitespace. Use snake_case or camelCase instead.");

        /// <summary>
        /// The schema for an entity has changed since the last sync (column
        /// added/removed/renamed). The local DB has been updated to match,
        /// but downstream views/exports may need attention.
        /// </summary>
        public static readonly AlertDescriptor SchemaChanged = new AlertDescriptor(
            type: "SCHEMA_CHANGED",
            badgeStyle: "warn",
            badgeText: "SCHEMA",
            defaultSeverity: "WARN",
            category: AlertCategory.Configuration,
            description: "Schema drift detected. Local DB has been adjusted to match SYS_SCHEMA_RULES.");

        // ─────────────────────────────────────────────────────────────────
        // NEW ALERT TYPES — added by the error-tracking review
        // ─────────────────────────────────────────────────────────────────

        /// <summary>
        /// A JSON-bag column (UX_CONFIG, SYS_CONFIG, RIBBON_CONFIG,
        /// EXPORT_CONFIG) failed to parse. Caused by malformed JSON in
        /// the user's Google Sheet — typically wrong shape (array instead
        /// of object) or syntax errors (missing quotes, trailing comma).
        /// </summary>
        public static readonly AlertDescriptor InvalidJson = new AlertDescriptor(
            type: "INVALID_JSON",
            badgeStyle: "warn",
            badgeText: "JSON",
            defaultSeverity: "WARN",
            category: AlertCategory.UserData,
            description: "JSON property failed to parse. Check the cell value for syntax errors or wrong shape.");

        /// <summary>
        /// An entity-level Validate() rule reported a Critical or Error
        /// severity result. The entity was rejected from the registry.
        /// </summary>
        public static readonly AlertDescriptor ValidationFail = new AlertDescriptor(
            type: "VALIDATION_FAIL",
            badgeStyle: "err",
            badgeText: "VALID",
            defaultSeverity: "ERROR",
            category: AlertCategory.UserData,
            description: "Entity validation failed. Fix the field listed in the message and re-sync.");

        /// <summary>
        /// An entity-level Validate() rule reported a Warning severity
        /// result. The entity was accepted but the issue should be reviewed.
        /// </summary>
        public static readonly AlertDescriptor ValidationWarn = new AlertDescriptor(
            type: "VALIDATION_WARN",
            badgeStyle: "warn",
            badgeText: "VALID",
            defaultSeverity: "WARN",
            category: AlertCategory.UserData,
            description: "Entity validation produced a warning. Review the field listed in the message.");

        /// <summary>
        /// Sentinel descriptor returned by GetByType when an unknown alert
        /// type string is encountered. Should never appear in production
        /// data — its presence indicates a producer that bypassed the catalog.
        /// </summary>
        public static readonly AlertDescriptor Unknown = new AlertDescriptor(
            type: "UNKNOWN",
            badgeStyle: "skip",
            badgeText: "?",
            defaultSeverity: "WARN",
            category: AlertCategory.System,
            description: "Unknown alert type — producer is bypassing AlertCatalog.");

        // ─────────────────────────────────────────────────────────────────
        // INTERNAL: master list + lookup table (built lazily, thread-safe)
        // ─────────────────────────────────────────────────────────────────

        private static readonly AlertDescriptor[] _all =
        {
            PkMissing,
            MandatoryUnmapped,
            OrphanMapping,
            KeySpaces,
            SchemaChanged,
            InvalidJson,
            ValidationFail,
            ValidationWarn
            // NOTE: Unknown is intentionally excluded from _all — it's a
            // sentinel for lookup misses, not a real catalog entry.
        };

        // Lazy<T> ensures the dictionary is built exactly once even under
        // concurrent first-access from multiple threads (DI containers,
        // ETL builders, etc. all access this concurrently).
        private static readonly Lazy<Dictionary<string, AlertDescriptor>> _byType =
            new Lazy<Dictionary<string, AlertDescriptor>>(() =>
            {
                var dict = new Dictionary<string, AlertDescriptor>(
                    StringComparer.OrdinalIgnoreCase);

                foreach (var d in _all)
                {
                    if (dict.ContainsKey(d.Type))
                    {
                        // Programmer error — duplicate Type in catalog.
                        // Log via Debug rather than throwing to avoid
                        // killing the add-in at boot time.
                        System.Diagnostics.Debug.WriteLine(
                            $"[AlertCatalog] Duplicate Type '{d.Type}' — keeping first.");
                        continue;
                    }

                    dict[d.Type] = d;
                }

                return dict;
            });

        // ─────────────────────────────────────────────────────────────────
        // PUBLIC LOOKUP API
        // ─────────────────────────────────────────────────────────────────

        /// <summary>
        /// All registered descriptors, in the order they were declared.
        /// Useful for UI filters that list available alert types.
        /// </summary>
        public static IReadOnlyList<AlertDescriptor> All =>
            new ReadOnlyCollection<AlertDescriptor>(_all);

        /// <summary>
        /// Looks up a descriptor by its storage type string.
        /// Returns null if not found. Comparison is case-insensitive to be
        /// resilient against legacy data with mixed-case types.
        /// </summary>
        /// <remarks>
        /// Callers that render UI should fall back to <see cref="Unknown"/>
        /// when this returns null, to avoid NullReferenceException.
        /// </remarks>
        public static AlertDescriptor GetByType(string alertType)
        {
            if (string.IsNullOrWhiteSpace(alertType)) return null;

            AlertDescriptor descriptor;
            return _byType.Value.TryGetValue(alertType, out descriptor)
                ? descriptor
                : null;
        }

        /// <summary>
        /// Same as <see cref="GetByType"/> but never returns null — falls
        /// back to <see cref="Unknown"/>. Use this in rendering code that
        /// must always produce a badge.
        /// </summary>
        public static AlertDescriptor GetByTypeOrUnknown(string alertType) =>
            GetByType(alertType) ?? Unknown;

        /// <summary>
        /// Returns all descriptors in the given category. Useful for UI
        /// sections like "Data Issues" (UserData) vs "System Issues" (System).
        /// </summary>
        public static IEnumerable<AlertDescriptor> GetByCategory(AlertCategory category) =>
            _all.Where(d => d.Category == category);
    }
}
