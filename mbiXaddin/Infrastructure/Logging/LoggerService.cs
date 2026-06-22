using mbiXaddin.Core;
using mbiXaddin.Core.Diagnostics;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;


namespace mbiXaddin.Infrastructure.Logging
{
    /// <summary>
    /// Carries significant-log data to subscribers via events.
    /// </summary>
    public class SignificantLogArgs : EventArgs
    {
        public string Level { get; set; }
        public string Message { get; set; }
        public string Source { get; set; }
        public Exception Exception { get; set; }
        public DateTime Timestamp { get; set; }
    }

    public interface ILoggerService : IDisposable
    {
        // Subscribed to by the telemetry service (or any other service).
        event EventHandler<SignificantLogArgs> OnSignificantLog;

        void LogTrace(string message, string source = null); // new level
        void LogDebug(string message, string source = null);
        void LogInfo(string message, string source = null);
        void LogWarning(string message, string source = null);
        void LogError(string message, Exception ex = null, string source = null);
        void LogCritical(string message, Exception ex = null, string source = null);

        /// <summary>Recent log lines (oldest→newest) to attach as breadcrumbs to an error report.</summary>
        string GetBreadcrumbs();
    }

    /// <summary>
    /// Central logger. As of logging roadmap C.5a it is a thin front end: it applies the PROCESSING
    /// gate, keeps the breadcrumb trail, and fans each entry out to its destinations —
    ///   • the local file, via <see cref="FileLogSink"/> (the file machinery extracted in C.3); and
    ///   • the telemetry funnel, still via the <see cref="OnSignificantLog"/> event (moving that onto
    ///     <c>TelemetryLogSink</c> is the next piece, C.5b).
    /// The per-destination "file gate" now lives INSIDE the file sink (mode-based, from LogMode), so
    /// this class only owns the processing gate. Behavior — file location, name, format, retention and
    /// the always-on error telemetry — is preserved exactly.
    /// </summary>
    public sealed class LoggerService : ILoggerService
    {
        private const string DefaultSource = "App";

        // PROCESSING gate (roadmap B.3): entries below this severity are dropped entirely. Kept at
        // Debug+ in BOTH modes so breadcrumbs and the telemetry funnel keep their lead-up context even
        // when the FILE is errors-only (the file gate lives in FileLogSink, set from LogMode).
        private static readonly int _processingMinLevel = (int)Severity.Debug;

        private static readonly Dictionary<string, int> _levelOrder = new Dictionary<string, int>
        {
            { "TRACE", 0 },
            { "DEBUG", 1 },
            { "INFO",  2 },
            { "WARN",  3 },
            { "ERROR", 4 },
            { "FATAL", 5 }
        };

        // Event declaration.
        public event EventHandler<SignificantLogArgs> OnSignificantLog;

        // C.5a: the local-file destination. Owns its own queue, worker, batching, IOException retry and
        // retention purge — and applies the mode-based FILE gate. Disposed with the logger.
        private readonly FileLogSink _fileSink;

        private readonly CancellationTokenSource _cts;
        private readonly BlockingCollection<LogEntry> _significantQueue;
        private readonly Task _notifyWorkerTask;

        // Breadcrumb ring — the last few entries, attached to error reports for context (step 3).
        private const int BreadcrumbCount = 25;
        private readonly ConcurrentQueue<string> _breadcrumbs = new ConcurrentQueue<string>();

        public LoggerService()
        {
            _significantQueue = new BlockingCollection<LogEntry>(500);
            _cts = new CancellationTokenSource();

            // The file gate is mode-based: Developer → Debug+, User ("people" build) → Error+ only.
            // Directory / filename prefix / PII scrubber are injected, exactly matching the previous
            // inline behavior ({Paths.LogsDir}\{Identity.ProductCode}_yyyyMMdd.log, 7-day retention).
            _fileSink = new FileLogSink(
                LogMode.FileMinSeverity(LogMode.Current),
                Paths.LogsDir,
                Identity.ProductCode,
                PiiScrubber.Scrub);

            // One dedicated thread drains significant logs to the telemetry subscribers, in order.
            _notifyWorkerTask = Task.Factory.StartNew(
                ProcessNotifyQueue,
                _cts.Token,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default);
        }

        public void LogTrace(string msg, string src = null)
        {
#if DEBUG || TRACE
            // Show TRACE in both DEBUG and TRACE builds
            // This makes ValidateContext field details visible during development
            TryEnqueue("TRACE", msg, src ?? DefaultSource);
#endif
        }
        // Roadmap B.3: no longer compiled out in Release — DEBUG is gated at RUNTIME by the mode, so a
        // diagnostic build (LogMode switch on) shows DEBUG while the people build drops it from the file.
        public void LogDebug(string msg, string src = null) => TryEnqueue("DEBUG", msg, src ?? DefaultSource);
        public void LogInfo(string msg, string src = null) => TryEnqueue("INFO", msg, src ?? DefaultSource);
        public void LogWarning(string msg, string src = null) => TryEnqueue("WARN", msg, src ?? DefaultSource);
        public void LogError(string msg, Exception ex = null, string src = null) => TryEnqueue("ERROR", msg, src ?? DefaultSource, ex);
        public void LogCritical(string msg, Exception ex = null, string src = null) => TryEnqueue("FATAL", msg, src ?? DefaultSource, ex);

        private void TryEnqueue(string level, string msg, string src, Exception ex = null)
        {
            int lvl = _levelOrder.TryGetValue(level, out int v) ? v : (int)Severity.Info; // unknown → INFO

            // ── PROCESSING gate ──
            // Below this the entry is ignored entirely. Kept low (Debug+) so breadcrumbs and the
            // telemetry funnel keep context even in User mode, where the FILE records errors only.
            if (lvl < _processingMinLevel) return;

            AddBreadcrumb(level, msg, src);

            // Significant logs (WARN/ERROR/FATAL) always reach the telemetry funnel, regardless of
            // mode — this is how errors are reported from every user's machine.
            if (level == "WARN" || level == "ERROR" || level == "FATAL")
            {
                NotifySignificantLog(new LogEntry(level, msg, src, ex));
            }

            // Local file. The Severity ordinals line up 1:1 with _levelOrder, so the cast IS the level.
            // The FileLogSink applies its own (mode-based) file gate, batching, retry and retention.
            _fileSink.Emit(new LogRecord(DateTime.Now, (Severity)lvl, src, msg, ex));
        }

        /// <summary>
        /// Helper that raises the event safely (enqueue only).
        /// </summary>
        private void NotifySignificantLog(LogEntry entry)
        {
            // Enqueue only — one dedicated thread processes all entries in order.
            _significantQueue.TryAdd(entry);
        }

        private void ProcessNotifyQueue()
        {
            try
            {
                foreach (var entry in _significantQueue.GetConsumingEnumerable(_cts.Token))
                {
                    try
                    {
                        OnSignificantLog?.Invoke(this, new SignificantLogArgs
                        {
                            Level = entry.Level,
                            Message = entry.Message,
                            Source = entry.Source,
                            Exception = entry.Exception,
                            Timestamp = entry.Timestamp
                        });
                    }
                    catch { /* [CLEANUP] Subscribers are external code; their failures must not break the log pump. */ }
                }
            }
            catch (OperationCanceledException) { /* intentional: expected when the log pump is cancelled on shutdown */ }
        }

        // ── Breadcrumbs (step 3) ──
        // Keep a compact rolling trail of recent entries. Attached to error telemetry so a report
        // arrives with the activity that led up to the failure. Thread-safe and allocation-light.
        private void AddBreadcrumb(string level, string msg, string src)
        {
            string line = DateTime.Now.ToString("HH:mm:ss") + " [" + level + "] [" + src + "] " +
                          (msg != null && msg.Length > 150 ? msg.Substring(0, 150) : msg);
            _breadcrumbs.Enqueue(line);
            while (_breadcrumbs.Count > BreadcrumbCount && _breadcrumbs.TryDequeue(out _)) { }
        }

        public string GetBreadcrumbs() => string.Join("\n", _breadcrumbs.ToArray());

        public void Dispose()
        {
            try
            {
                // 1. Stop accepting new significant logs, then drain (briefly) to the subscribers.
                //    2-A: bounded tightly so Excel shutdown is never blocked for long on the UI thread.
                _significantQueue.CompleteAdding();
                _notifyWorkerTask.Wait(TimeSpan.FromMilliseconds(250));
            }
            catch
            {
                // [CLEANUP] Dispose must never throw. Worker task errors at shutdown are unavoidable.
            }
            finally
            {
                // 2. Cancel the notify pump and release its queue, then flush + dispose the file sink
                //    (it drains on its own bounded 500 ms budget). The file sink owns an independent
                //    token, so cancelling _cts here does not cut its drain short.
                _cts.Cancel();
                _cts.Dispose();
                _significantQueue.Dispose();
                _fileSink.Dispose();
            }
        }

        private readonly struct LogEntry
        {
            public readonly DateTime Timestamp;
            public readonly string Level;
            public readonly string Message;
            public readonly string Source;
            public readonly Exception Exception;

            public LogEntry(string level, string msg, string src, Exception ex)
            {
                Timestamp = DateTime.Now;
                Level = level;
                Message = msg;
                Source = src;
                Exception = ex;
            }
        }
    }
}
