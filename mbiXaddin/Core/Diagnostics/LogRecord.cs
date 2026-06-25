// LogRecord.cs — one immutable, structured log event (timestamp, severity, source, message, exception).
// The typed record the logging core produces and hands to its sinks; formatting is a sink concern.

using System;

namespace mbiXaddin.Core.Diagnostics
{
    /// <summary>
    /// One structured log event (logging roadmap C.1). This is the typed record the logging core will
    /// produce and hand to its sinks (file, telemetry, ...), replacing today's ad-hoc string "level" +
    /// pre-formatted message. Formatting (timestamp, level padding, etc.) becomes a SINK concern;
    /// producers and the core deal only with this typed record.
    ///
    /// It carries the canonical <see cref="Diagnostics.Severity"/> (roadmap A.1) instead of a level
    /// string, so no sink has to parse severities. Immutable.
    ///
    /// NOTE (C.1): nothing produces or consumes this type yet — it is introduced first, on its own, as
    /// a safe zero-behavior-change foundation. The sinks and the dispatcher follow in C.2–C.5.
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
}
