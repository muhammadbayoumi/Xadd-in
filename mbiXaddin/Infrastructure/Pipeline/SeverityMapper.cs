// ============================================================================
// FILE:        SeverityMapper.cs
// NAMESPACE:   mbiXaddin.Infrastructure.Pipeline
// PURPOSE:     Single source of truth for translating between the four
//              severity scales used across the add-in:
//
//                1. ValidationSeverity   (enum: Info / Warning / Error / Critical)
//                2. PipelineSeverity     (string: "INFO" / "WARN" / "ERROR" / "CRITICAL")
//                3. LoggerService levels (string: "INFO " / "WARN " / "ERROR" — note padding)
//                4. DB SEVERITY column   (string: "WARNING" / "ERROR" — different again)
//
// DESIGN GOAL: Eliminate the silent inconsistencies caused by ad-hoc string
//              comparisons throughout the codebase. Any code that converts
//              between severity scales MUST go through this class.
//
// THREAD-SAFE: Pure static functions over immutable enums/strings.
// NO DI:       Static class — call directly.
// ============================================================================

using mbiXaddin.Core.Validation;

namespace mbiXaddin.Infrastructure.Pipeline
{
    /// <summary>
    /// Pure static converters between the four severity scales used in the
    /// add-in. Keep this class small — it should ONLY contain mapping logic,
    /// not business decisions about what severity to use in any context.
    /// </summary>
    public static class SeverityMapper
    {
        // ─────────────────────────────────────────────────────────────────
        // SECTION 1: ValidationSeverity → PipelineSeverity
        //
        // Used when bridging Validation results into persistent alerts.
        // Critical and Error both map to PipelineSeverity.Error because the
        // _SYS_PERSISTENT_ALERTS table only distinguishes WARN vs ERROR
        // visually in the ETL Inspector. CRITICAL alerts are still tagged
        // for future use but treated as Error for badge styling.
        // ─────────────────────────────────────────────────────────────────

        /// <summary>
        /// Maps a Validation severity (in-memory enum) to a PipelineSeverity
        /// string suitable for the SEVERITY column of _SYS_PERSISTENT_ALERTS.
        /// </summary>
        /// <remarks>
        /// Mapping table:
        ///   Critical  → "CRITICAL"
        ///   Error     → "ERROR"
        ///   Warning   → "WARN"
        ///   Info      → "INFO"
        /// </remarks>
        public static string FromValidation(ValidationSeverity severity)
        {
            switch (severity)
            {
                case ValidationSeverity.Critical: return PipelineSeverity.Critical;
                case ValidationSeverity.Error: return PipelineSeverity.Error;
                case ValidationSeverity.Warning: return PipelineSeverity.Warn;
                case ValidationSeverity.Info: return PipelineSeverity.Info;
                default: return PipelineSeverity.Warn;
            }
        }

        /// <summary>
        /// True if a Validation severity should be treated as a blocking
        /// error (i.e., the entity should not be accepted into the registry).
        /// Centralizes the rule "Critical and Error are blocking; Warning
        /// and Info are non-blocking" so different callers cannot disagree.
        /// </summary>
        public static bool IsBlocking(ValidationSeverity severity) =>
            severity == ValidationSeverity.Critical ||
            severity == ValidationSeverity.Error;

        // ─────────────────────────────────────────────────────────────────
        // SECTION 2: Severity → ETL CSS class
        //
        // EtlLogBuilder/EtlSummaryBuilder/EtlDashboardBuilder all need to
        // pick a CSS class based on the SEVERITY string read from the DB.
        // Previously each builder had its own inline if/else — now they
        // share this single mapping.
        // ─────────────────────────────────────────────────────────────────

        /// <summary>
        /// Maps a severity string (as stored in DB or PipelineSeverity) to
        /// a CSS class name used by ETL HTML rendering.
        /// </summary>
        /// <remarks>
        /// Returns one of: "error", "warning", "info".
        /// Defaults to "warning" for any unknown value to surface the alert
        /// rather than hide it.
        /// Built on top of <see cref="Normalize"/> so input variations
        /// (WARN/WARNING/wArN/etc.) are handled in exactly one place.
        /// </remarks>
        public static string ToCssClass(string severity)
        {
            // Delegate variation handling to Normalize (single source of truth).
            string canonical = Normalize(severity);

            // Critical and Error both render as "error" — CSS doesn't need
            // the distinction (UX shows just one error color).
            if (canonical == PipelineSeverity.Error ||
                canonical == PipelineSeverity.Critical)
                return "error";

            if (canonical == PipelineSeverity.Info)
                return "info";

            // Warn and any unknown value (Normalize defaults to Warn).
            return "warning";
        }

        // ─────────────────────────────────────────────────────────────────
        // SECTION 3: Severity normalization (legacy data resilience)
        //
        // Old DB rows may have "WARNING" while new code writes "WARN".
        // Both refer to the same severity. This helper normalizes any
        // input to the canonical PipelineSeverity constant.
        // ─────────────────────────────────────────────────────────────────

        /// <summary>
        /// Normalizes any severity string variation to a canonical
        /// PipelineSeverity constant. Use this when reading SEVERITY from
        /// the DB and comparing to known values.
        /// </summary>
        /// <example>
        /// Normalize("WARNING") → "WARN"
        /// Normalize("error")   → "ERROR"
        /// Normalize("INFO ")   → "INFO"
        /// Normalize(null)      → "WARN" (safe default)
        /// </example>
        public static string Normalize(string severity)
        {
            if (string.IsNullOrEmpty(severity)) return PipelineSeverity.Warn;

            string upper = severity.Trim().ToUpperInvariant();

            switch (upper)
            {
                case "CRITICAL":
                case "FATAL":
                    return PipelineSeverity.Critical;

                case "ERROR":
                case "ERR":
                    return PipelineSeverity.Error;

                case "WARN":
                case "WARNING":
                    return PipelineSeverity.Warn;

                case "INFO":
                case "DEBUG":
                case "TRACE":
                    return PipelineSeverity.Info;

                default:
                    return PipelineSeverity.Warn;
            }
        }

        /// <summary>
        /// True if a normalized severity string represents an error-level
        /// alert (ERROR or CRITICAL). Used by ETL builders to count
        /// errors vs warnings without duplicating the comparison logic.
        /// </summary>
        public static bool IsErrorLevel(string severity)
        {
            string normalized = Normalize(severity);
            return normalized == PipelineSeverity.Error ||
                   normalized == PipelineSeverity.Critical;
        }
    }
}