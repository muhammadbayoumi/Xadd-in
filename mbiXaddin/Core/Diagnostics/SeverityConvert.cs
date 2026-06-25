// SeverityConvert.cs — pure, culture-invariant conversion between legacy severity strings and the canonical Severity enum.
// Bridges PipelineSeverity, the DB SEVERITY column, and logger level words onto one scale.

namespace mbiXaddin.Core.Diagnostics
{
    /// <summary>
    /// Converts the legacy STRING severity scales — <c>PipelineSeverity</c>, the DB
    /// <c>SEVERITY</c> column, and the LoggerService level words — to and from the one canonical
    /// <see cref="Severity"/> enum (pipeline-observability roadmap P1.1).
    ///
    /// Introduced on its own and UNUSED at first: it is the safe bridge that later lets
    /// <c>SeverityMapper</c> and the parallel severity scales be deleted (P1.3). It folds the old
    /// <c>SeverityMapper.Normalize</c> string-variation handling (WARN/WARNING, ERR, FATAL, …) into
    /// the canonical enum, but RICHER — it preserves TRACE/DEBUG (which the 4-value pipeline scale
    /// could not represent) instead of collapsing them to INFO.
    ///
    /// Pure, culture-invariant, never throws. The ValidationSeverity↔Severity bridge lives separately
    /// in the Validation layer (P1.1b) to keep this low-level type free of an upward dependency.
    /// </summary>
    public static class SeverityConvert
    {
        /// <summary>
        /// Parses any severity word — "TRACE"/"DEBUG"/"INFO"/"INFORMATION"/"WARN"/"WARNING"/
        /// "ERROR"/"ERR"/"CRITICAL"/"FATAL" (case- and whitespace-insensitive) — to the canonical
        /// <see cref="Severity"/>. Unrecognised, null or empty input returns <paramref name="fallback"/>.
        /// </summary>
        /// <param name="fallback">Returned for unknown/empty input. Defaults to <see cref="Severity.Info"/>
        /// (a neutral parse default). Display code that wants unknown values surfaced may pass
        /// <see cref="Severity.Warn"/> — matching the old SeverityMapper.Normalize default.</param>
        public static Severity FromText(string severity, Severity fallback = Severity.Info)
        {
            if (string.IsNullOrWhiteSpace(severity)) return fallback;

            switch (severity.Trim().ToUpperInvariant())
            {
                case "TRACE": return Severity.Trace;
                case "DEBUG": return Severity.Debug;
                case "INFO":
                case "INFORMATION": return Severity.Info;
                case "WARN":
                case "WARNING": return Severity.Warn;
                case "ERROR":
                case "ERR": return Severity.Error;
                case "CRITICAL":
                case "FATAL": return Severity.Critical;
                default: return fallback;
            }
        }

        /// <summary>
        /// The canonical UPPERCASE word for a <see cref="Severity"/>, matching the pipeline/DB
        /// vocabulary ("INFO"/"WARN"/"ERROR"/"CRITICAL"). The logger file's legacy "FATAL" spelling is
        /// produced by the file sink itself; on the way IN, <see cref="FromText"/> accepts "FATAL".
        /// </summary>
        public static string ToText(Severity severity)
        {
            switch (severity)
            {
                case Severity.Trace: return "TRACE";
                case Severity.Debug: return "DEBUG";
                case Severity.Info: return "INFO";
                case Severity.Warn: return "WARN";
                case Severity.Error: return "ERROR";
                case Severity.Critical: return "CRITICAL";
                default: return "INFO";
            }
        }

        /// <summary>
        /// True for <see cref="Severity.Error"/> and above — the canonical replacement for
        /// <c>SeverityMapper.IsErrorLevel</c>.
        /// </summary>
        public static bool IsErrorLevel(Severity severity) => severity >= Severity.Error;
    }
}
