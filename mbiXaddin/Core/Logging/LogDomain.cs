// LogDomain.cs — the shared logging vocabulary in one file: the canonical Severity scale,
// the SeverityConvert string bridge, the structured LogRecord event, and the ILogSink contract.
// These types are consumed feature-wide (Validation, Pipeline, UI, Telemetry), not just by the
// logging machinery in Infrastructure\Logging — which is why they live here in Core.

using System;

namespace mbiXaddin.Core.Logging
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

    /// <summary>
    /// Converts the legacy STRING severity scales — <c>PipelineSeverity</c>, the DB
    /// <c>SEVERITY</c> column, and the LoggerService level words — to and from the one canonical
    /// <see cref="Severity"/> enum (pipeline-observability roadmap P1.1).
    ///
    /// It is the safe bridge that later lets <c>SeverityMapper</c> and the parallel severity scales
    /// be deleted (P1.3). It folds the old <c>SeverityMapper.Normalize</c> string-variation handling
    /// (WARN/WARNING, ERR, FATAL, …) into the canonical enum, but RICHER — it preserves TRACE/DEBUG
    /// (which the 4-value pipeline scale could not represent) instead of collapsing them to INFO.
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

    /// <summary>
    /// One structured log event (logging roadmap C.1). This is the typed record the logging core
    /// produces and hands to its sinks (file, telemetry, ...), replacing the old ad-hoc string
    /// "level" + pre-formatted message. Formatting (timestamp, level padding, etc.) is a SINK
    /// concern; producers and the core deal only with this typed record.
    ///
    /// It carries the canonical <see cref="Severity"/> (roadmap A.1) instead of a level string,
    /// so no sink has to parse severities. Immutable.
    /// </summary>
    public sealed class LogRecord
    {
        /// <summary>When the event occurred (local time, matching the current file format).</summary>
        public DateTime Timestamp { get; }

        /// <summary>Canonical severity of the event.</summary>
        public Severity Severity { get; }

        /// <summary>Originating component tag (e.g. "Bootstrapper", "IconService"). Never null.</summary>
        public string Source { get; }

        /// <summary>The human-readable message. Never null.</summary>
        public string Message { get; }

        /// <summary>Associated exception, or null.</summary>
        public Exception Exception { get; }

        /// <summary>
        /// Optional correlation id linking related events (e.g. one sync run / operation). Populated
        /// by logging scopes in a later phase; null when not inside a scope.
        /// </summary>
        public string CorrelationId { get; }

        public LogRecord(
            DateTime timestamp,
            Severity severity,
            string source,
            string message,
            Exception exception = null,
            string correlationId = null)
        {
            Timestamp = timestamp;
            Severity = severity;
            Source = source ?? string.Empty;
            Message = message ?? string.Empty;
            Exception = exception;
            CorrelationId = correlationId;
        }
    }

    /// <summary>
    /// A destination for structured log records (logging roadmap C.2). An in-house, dependency-free
    /// equivalent of Serilog's sink / the MEL provider model: the logging core fans each
    /// <see cref="LogRecord"/> out to its registered sinks (file, telemetry, ...) instead of
    /// hard-coding both paths inside LoggerService.
    ///
    /// Contract:
    ///   • Thread-safe — records arrive from many threads.
    ///   • <see cref="Emit"/> must NEVER throw out — a failing sink must not break logging or the app.
    ///   • Disposed by the core on shutdown (sinks may own files / background workers).
    /// </summary>
    public interface ILogSink : IDisposable
    {
        /// <summary>
        /// Writes one record to this sink. Must not throw. A sink decides for itself whether a given
        /// record is relevant to it (e.g. its own min-severity gate); the core passes everything it
        /// has already processed.
        /// </summary>
        void Emit(LogRecord record);
    }
}
