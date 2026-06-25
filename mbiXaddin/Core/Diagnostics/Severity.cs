// Severity.cs — the single canonical severity scale (Trace..Critical) for the whole add-in.
// Logging, pipeline, and validation severities converge here; SeverityConvert bridges legacy strings.

namespace mbiXaddin.Core.Diagnostics
{
    /// <summary>
    /// The ONE canonical severity scale for the whole add-in (logging roadmap, phase A.1).
    ///
    /// Today the codebase carries FOUR parallel severity representations that only
    /// <c>SeverityMapper</c> keeps in sync:
    ///   • LoggerService levels   : "TRACE" / "DEBUG" / "INFO" / "WARN" / "ERROR" / "FATAL"
    ///   • PipelineSeverity       : "INFO" / "WARN" / "ERROR" / "CRITICAL"
    ///   • ValidationSeverity     : Info / Warning / Error / Critical
    ///   • DB SEVERITY column     : legacy "WARNING" vs current "WARN", etc.
    ///
    /// This enum is the single source of truth those scales will be migrated onto (roadmap phase E),
    /// after which <c>SeverityMapper</c> and the WARN/WARNING normalization debt are deleted. The
    /// ordinal values are ordered by increasing severity, so numeric comparison (e.g. a minimum-level
    /// gate) is meaningful: <c>severity &gt;= Severity.Warn</c>.
    ///
    /// Naming follows the .NET ecosystem standard (Microsoft.Extensions.Logging.LogLevel:
    /// Trace/Debug/Information/Warning/Error/Critical), using the short Info/Warn forms already used
    /// across this codebase. The logger's legacy "FATAL" maps to <see cref="Critical"/>.
    ///
    /// NOTE (A.1): nothing consumes this type yet — it is introduced first, on its own, as a safe
    /// zero-behavior-change foundation. Converters and call-site migrations come in later phases.
    /// </summary>
    public enum Severity
    {
        /// <summary>Most detailed diagnostic tracing. Lowest severity.</summary>
        Trace = 0,

        /// <summary>Developer debugging detail.</summary>
        Debug = 1,

        /// <summary>Informational progress/lifecycle events.</summary>
        Info = 2,

        /// <summary>Something unexpected but non-blocking; the operation continued.</summary>
        Warn = 3,

        /// <summary>An operation failed but the application/pipeline can carry on.</summary>
        Error = 4,

        /// <summary>A failure severe enough to stop the operation. Highest severity. (Legacy "FATAL".)</summary>
        Critical = 5
    }
}
