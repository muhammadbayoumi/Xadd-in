// ILogSink.cs — contract for a structured log destination (file, telemetry, ...).
// The logging core fans each LogRecord out to its registered sinks; Emit must never throw.

using System;

namespace mbiXaddin.Core.Diagnostics
{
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
    ///
    /// NOTE (C.2): nothing implements or calls this yet — it is introduced first, on its own, as a
    /// safe zero-behavior-change foundation. The file sink (C.3), telemetry sink (C.4) and the
    /// dispatcher (C.5) follow.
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
