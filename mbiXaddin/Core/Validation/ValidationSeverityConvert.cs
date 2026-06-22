using mbiXaddin.Core.Diagnostics;

namespace mbiXaddin.Core.Validation
{
    /// <summary>
    /// Bridges <see cref="ValidationSeverity"/> (the detection-layer scale: Info/Warning/Error/
    /// Critical) to and from the one canonical <see cref="Severity"/> (pipeline-observability roadmap
    /// P1.1b). Lives in the Validation layer — which may depend on the lower-level Core.Diagnostics —
    /// so the canonical <see cref="Severity"/> type itself stays free of any upward dependency.
    ///
    /// Introduced UNUSED (strangler): the bridge that lets ValidationSeverity be retired in P1.3 once
    /// consumers move to <see cref="Severity"/>. Pure, total, never throws.
    /// </summary>
    public static class ValidationSeverityConvert
    {
        /// <summary>
        /// ValidationSeverity → canonical Severity (exact: Info→Info, Warning→Warn, Error→Error,
        /// Critical→Critical).
        /// </summary>
        public static Severity ToCanonical(ValidationSeverity severity)
        {
            switch (severity)
            {
                case ValidationSeverity.Critical: return Severity.Critical;
                case ValidationSeverity.Error: return Severity.Error;
                case ValidationSeverity.Warning: return Severity.Warn;
                default: return Severity.Info;   // ValidationSeverity.Info
            }
        }

        /// <summary>
        /// Canonical Severity → ValidationSeverity. Lossy by design: validation has no Trace/Debug
        /// level, so both fold to Info (validation never produces sub-Info findings). Round-tripping
        /// a ValidationSeverity through <see cref="ToCanonical"/> then back is lossless.
        /// </summary>
        public static ValidationSeverity FromCanonical(Severity severity)
        {
            switch (severity)
            {
                case Severity.Critical: return ValidationSeverity.Critical;
                case Severity.Error: return ValidationSeverity.Error;
                case Severity.Warn: return ValidationSeverity.Warning;
                default: return ValidationSeverity.Info;   // Trace / Debug / Info
            }
        }
    }
}
