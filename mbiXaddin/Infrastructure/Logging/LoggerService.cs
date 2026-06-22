using mbiXaddin.Core;
using mbiXaddin.Core.Diagnostics;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;


namespace mbiXaddin.Infrastructure.Logging
{
    public interface ILoggerService : IDisposable
    {
        /// <summary>Register an additional destination (e.g. the telemetry funnel). The logger fans
        /// every captured record out to each registered sink. The CALLER owns the sink's lifetime —
        /// pair with <see cref="RemoveSink"/> + Dispose on teardown.</summary>
        void AddSink(ILogSink sink);

        /// <summary>Detach a sink previously added with <see cref="AddSink"/>; no further records
        /// reach it. Does NOT dispose it — the caller does.</summary>
        void RemoveSink(ILogSink sink);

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
    /// Central logger. As of logging roadmap C.5 it is a thin dispatcher: it applies the PROCESSING
    /// gate, keeps the breadcrumb trail, and fans each captured entry out — as a structured
    /// <see cref="LogRecord"/> — to every registered <see cref="ILogSink"/>:
    ///   • <see cref="FileLogSink"/> — the local daily file (machinery extracted in C.3); and
    ///   • <c>TelemetryLogSink</c> — the error/telemetry funnel, registered by TelemetryService via
    ///     <see cref="AddSink"/> (replaced the old OnSignificantLog event in C.5b).
    /// Each sink owns its OWN destination gate (the file sink: mode-based, from LogMode; the telemetry
    /// sink: significant-only), so this class only owns the processing gate. Behavior — file location,
    /// name, format, retention and the always-on error telemetry — is preserved exactly.
    /// </summary>
    public sealed class LoggerService : ILoggerService
    {
        private const string DefaultSource = "App";

        // PROCESSING gate (roadmap B.3): entries below this severity are dropped entirely. Kept at
        // Debug+ in BOTH modes so breadcrumbs and the telemetry funnel keep their lead-up context even
        // when the FILE is errors-only (each sink applies its own destination gate downstream).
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

        // C.5a: the local-file destination. Owns its own queue, worker, batching, IOException retry and
        // retention purge — and applies the mode-based FILE gate. Created and disposed by the logger.
        private readonly FileLogSink _fileSink;

        // C.5b: all destinations. Copy-on-write so the hot Emit path reads a snapshot without locking;
        // AddSink/RemoveSink rebuild the array under _sinkLock (rare). The file sink is always present;
        // external sinks (e.g. telemetry) are added by their owners and are NOT disposed here.
        private volatile ILogSink[] _sinks;
        private readonly object _sinkLock = new object();
        private volatile bool _disposed;

        // Breadcrumb ring — the last few entries, attached to error reports for context (step 3).
        private const int BreadcrumbCount = 25;
        private readonly ConcurrentQueue<string> _breadcrumbs = new ConcurrentQueue<string>();

        public LoggerService()
        {
            // The file gate is mode-based: Developer → Debug+, User ("people" build) → Error+ only.
            // Directory / filename prefix / PII scrubber are injected, exactly matching the previous
            // inline behavior ({Paths.LogsDir}\{Identity.ProductCode}_yyyyMMdd.log, 7-day retention).
            _fileSink = new FileLogSink(
                LogMode.FileMinSeverity(LogMode.Current),
                Paths.LogsDir,
                Identity.ProductCode,
                PiiScrubber.Scrub);

            // The file sink is always present; external sinks (e.g. the telemetry funnel) join later
            // via AddSink.
            _sinks = new ILogSink[] { _fileSink };
        }

        public void AddSink(ILogSink sink)
        {
            if (sink == null) return;
            lock (_sinkLock)
            {
                var current = _sinks ?? Array.Empty<ILogSink>();
                var next = new ILogSink[current.Length + 1];
                Array.Copy(current, next, current.Length);
                next[current.Length] = sink;
                _sinks = next;   // volatile publish — readers see the complete new array
            }
        }

        public void RemoveSink(ILogSink sink)
        {
            if (sink == null) return;
            lock (_sinkLock)
            {
                var current = _sinks ?? Array.Empty<ILogSink>();
                int idx = Array.IndexOf(current, sink);
                if (idx < 0) return;

                var next = new ILogSink[current.Length - 1];
                Array.Copy(current, 0, next, 0, idx);
                Array.Copy(current, idx + 1, next, idx, current.Length - idx - 1);
                _sinks = next;
            }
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
            if (_disposed) return;

            int lvl = _levelOrder.TryGetValue(level, out int v) ? v : (int)Severity.Info; // unknown → INFO

            // ── PROCESSING gate ──
            // Below this the entry is ignored entirely. Kept low (Debug+) so breadcrumbs and the
            // telemetry funnel keep context even in User mode, where the FILE records errors only.
            if (lvl < _processingMinLevel) return;

            AddBreadcrumb(level, msg, src);

            // Fan the structured record out to every destination. The Severity ordinals line up 1:1
            // with _levelOrder, so the cast IS the level. Each sink applies its OWN gate (file:
            // mode-based; telemetry: significant-only) and pumps off-thread, so logging never blocks.
            var record = new LogRecord(DateTime.Now, (Severity)lvl, src, msg, ex);
            var sinks = _sinks;   // volatile snapshot
            for (int i = 0; i < sinks.Length; i++)
            {
                try { sinks[i].Emit(record); }
                catch { /* a misbehaving sink must never break logging; isolate its failure */ }
            }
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
            // Stop fanning out, then flush + dispose ONLY the sink we own (the file sink). External
            // sinks (e.g. telemetry) are detached + disposed by their owners. FileLogSink.Dispose
            // drains on its own bounded budget, so Excel shutdown is never blocked for long.
            _disposed = true;
            try { _fileSink.Dispose(); }
            catch { /* [CLEANUP] Dispose must never throw. */ }
        }
    }
}
