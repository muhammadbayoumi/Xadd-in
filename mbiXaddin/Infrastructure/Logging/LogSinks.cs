// LogSinks.cs — the logging machinery in one file: the LogMode policy (Developer vs User via a
// build-time switch) and the two ILogSink implementations it feeds — FileLogSink (daily local file,
// async batched writes) and TelemetryLogSink (forwards significant records to telemetry off-thread).
// Everything here is dependency-free (deps injected) so the whole file links into Logging.Tests.

using System;
using System.Collections.Concurrent;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using mbiXaddin.Core.Logging;

namespace mbiXaddin.Infrastructure.Logging
{
    /// <summary>
    /// Runtime logging mode (logging roadmap B.1).
    ///   • <see cref="Developer"/> — full verbose LOCAL file (Debug and above), for building and
    ///     diagnosing the tool on a test machine.
    ///   • <see cref="User"/>      — the local file records errors only; the telemetry channel STILL
    ///     forwards errors (with breadcrumbs) to the developer, so problems are reported from every
    ///     machine regardless of mode.
    /// </summary>
    public enum RuntimeMode
    {
        User = 0,
        Developer = 1
    }

    /// <summary>
    /// Decides the <see cref="RuntimeMode"/> via a simple build-time switch, which is how the project
    /// ships two outputs: a normal "people" build (verbose logging OFF) and a "diagnostic" build for
    /// testers (verbose logging ON).
    ///
    /// IMPORTANT: error capture + telemetry stay ON in BOTH builds — the switch ONLY controls the
    /// verbose LOCAL file log. So you always receive errors from every user; the diagnostic build
    /// just additionally keeps a full local file on the test machines.
    /// </summary>
    public static class LogMode
    {
        // ═══════════════════════════════════════════════════════════════════════════════════════
        //  THE SWITCH
        //  Flip to TRUE only for a diagnostic build handed to test machines, then build & ship THAT
        //  dll to the testers. Leave it FALSE for the public build everyone receives.
        //  (A DEBUG build is always Developer regardless of this flag — for your own dev machine.)
        // ═══════════════════════════════════════════════════════════════════════════════════════
        public const bool EnableDiagnosticLogging = false;

        /// <summary>The effective mode for this build/run.</summary>
        public static RuntimeMode Current => Resolve(EnableDiagnosticLogging, IsDebugBuild);

        /// <summary>
        /// Pure decision (no I/O, no build symbols) so it is fully unit-testable: Developer when the
        /// diagnostic switch is on OR this is a DEBUG build; otherwise User. Callers supply the inputs.
        /// </summary>
        public static RuntimeMode Resolve(bool diagnosticSwitch, bool isDebugBuild)
            => diagnosticSwitch || isDebugBuild ? RuntimeMode.Developer : RuntimeMode.User;

        /// <summary>
        /// Minimum severity WRITTEN TO THE LOCAL FILE for a mode (roadmap B.3):
        ///   • Developer → <see cref="Severity.Debug"/> (verbose — everything Debug and above).
        ///   • User      → <see cref="Severity.Error"/> (the "people" build records errors only).
        /// Pure and unit-testable. NOTE: breadcrumbs and the telemetry funnel keep richer context
        /// (Debug+) in BOTH modes — that lower gate lives in LoggerService, not here.
        /// </summary>
        public static Severity FileMinSeverity(RuntimeMode mode)
            => mode == RuntimeMode.Developer ? Severity.Debug : Severity.Error;

        private static bool IsDebugBuild
        {
            get
            {
#if DEBUG
                return true;
#else
                return false;
#endif
            }
        }
    }

    /// <summary>
    /// <see cref="ILogSink"/> that writes records to a daily local file (logging roadmap C.3). This is
    /// the file-writing machinery extracted verbatim from LoggerService — async batched writes on a
    /// dedicated background thread, IOException retry (antivirus/locking), one file per day, and a
    /// retention purge — behind the ILogSink contract and FREE of static dependencies: the logs
    /// directory, file-name prefix and PII scrubber are injected, so the sink is unit-testable.
    /// </summary>
    public sealed class FileLogSink : ILogSink
    {
        private const int MaxQueueSize = 5000;
        private static readonly Encoding Utf8Encoding = new UTF8Encoding(false);

        private readonly int _minLevel;
        private readonly int _retentionDays;
        private readonly string _logsDir;
        private readonly string _filePrefix;
        private readonly Func<string, string> _scrub;

        private readonly BlockingCollection<LogRecord> _queue;
        private readonly CancellationTokenSource _cts;
        private readonly Task _worker;

        private string _activeFilePath;
        private DateTime _activeFileDate;
        private int _droppedLogsCount;

        /// <param name="minLevel">Records below this severity are not written (the file gate).</param>
        /// <param name="logsDir">Directory the daily files live in.</param>
        /// <param name="filePrefix">File-name prefix; the file is "{prefix}_yyyyMMdd.log".</param>
        /// <param name="scrub">Optional PII scrubber applied to message/exception text (default: none).</param>
        /// <param name="retentionDays">Files older than this are purged on startup (default 7).</param>
        public FileLogSink(Severity minLevel, string logsDir, string filePrefix,
            Func<string, string> scrub = null, int retentionDays = 7)
        {
            _minLevel = (int)minLevel;
            _logsDir = logsDir;
            _filePrefix = string.IsNullOrEmpty(filePrefix) ? "log" : filePrefix;
            _scrub = scrub ?? (s => s);
            _retentionDays = retentionDays;

            _queue = new BlockingCollection<LogRecord>(MaxQueueSize);
            _cts = new CancellationTokenSource();
            _worker = Task.Factory.StartNew(
                ProcessQueue, _cts.Token, TaskCreationOptions.LongRunning, TaskScheduler.Default);

            Task.Run(new Action(PurgeExpiredLogs));
        }

        public void Emit(LogRecord record)
        {
            if (record == null || _queue.IsAddingCompleted) return;

            // File gate — below this the record is not written here.
            if ((int)record.Severity < _minLevel) return;

            // Account for records dropped because the queue was full.
            int dropped = Interlocked.Exchange(ref _droppedLogsCount, 0);
            if (dropped > 0)
                _queue.TryAdd(new LogRecord(DateTime.Now, Severity.Warn, "Logger",
                    $"Dropped {dropped} logs due to full queue."));

            if (!_queue.TryAdd(record))
            {
                Interlocked.Increment(ref _droppedLogsCount);
                // Priority entries (FATAL/Critical) evict an older one rather than being lost.
                if (record.Severity >= Severity.Critical)
                {
                    _queue.TryTake(out _);
                    _queue.TryAdd(record);
                }
            }
        }

        private void ProcessQueue()
        {
            var sb = new StringBuilder();
            try
            {
                foreach (var record in _queue.GetConsumingEnumerable(_cts.Token))
                {
                    FormatLog(sb, record);

                    int batchSize = 0;
                    while (batchSize < 30 && _queue.TryTake(out LogRecord next))
                    {
                        FormatLog(sb, next);
                        batchSize++;
                    }

                    WriteToFile(sb.ToString());
                    sb.Clear();
                    if (sb.Capacity > 1024 * 1024) sb.Capacity = 1024 * 1024;
                }
            }
            catch (OperationCanceledException)
            {
                DrainRemaining(sb);
            }
        }

        private void DrainRemaining(StringBuilder sb)
        {
            sb.Clear();
            while (_queue.TryTake(out LogRecord record))
                FormatLog(sb, record);
            if (sb.Length > 0) WriteToFile(sb.ToString());
        }

        private void FormatLog(StringBuilder sb, LogRecord r)
        {
            sb.Append("[" + r.Timestamp.ToString("HH:mm:ss.fff", System.Globalization.CultureInfo.InvariantCulture) + "] ");
            sb.Append("[" + LevelText(r.Severity).PadRight(5) + "] ");
            sb.Append("[" + r.Source + "] ");
            sb.Append(_scrub(r.Message));

            if (r.Exception != null)
            {
                sb.Append(" | EX: " + r.Exception.GetType().Name + ": " + _scrub(r.Exception.Message));
                if (r.Severity >= Severity.Error)
                    sb.AppendLine().Append("\t[Stack]: ").Append(_scrub(r.Exception.StackTrace));
            }
            sb.AppendLine();
        }

        /// <summary>Severity → the level word written to the file (preserves the legacy "FATAL").</summary>
        private static string LevelText(Severity s)
        {
            switch (s)
            {
                case Severity.Trace: return "TRACE";
                case Severity.Debug: return "DEBUG";
                case Severity.Info: return "INFO";
                case Severity.Warn: return "WARN";
                case Severity.Error: return "ERROR";
                case Severity.Critical: return "FATAL";
                default: return "INFO";
            }
        }

        private void WriteToFile(string content)
        {
            if (string.IsNullOrEmpty(content)) return;

            string path = GetOrCreateLogPath();
            if (path == null) return;

            for (int i = 0; i < 3; i++)
            {
                try
                {
                    using (FileStream fs = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite))
                    using (StreamWriter sw = new StreamWriter(fs, Utf8Encoding))
                    {
                        sw.Write(content);
                        return;
                    }
                }
                catch (IOException) { Thread.Sleep(50 * (i + 1)); }
                catch (Exception fileEx)
                {
                    System.Diagnostics.Debug.WriteLine($"Logger I/O Error: {fileEx.Message}");
                    break;
                }
            }
        }

        private string GetOrCreateLogPath()
        {
            try
            {
                if (!Directory.Exists(_logsDir)) Directory.CreateDirectory(_logsDir);

                DateTime today = DateTime.Today;
                if (_activeFilePath == null || today != _activeFileDate)
                {
                    _activeFileDate = today;
                    _activeFilePath = Path.Combine(_logsDir, _filePrefix + "_" + today.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture) + ".log");
                }
                return _activeFilePath;
            }
            catch { return null; } // path resolution failed; skip writing (cannot log — would recurse)
        }

        private void PurgeExpiredLogs()
        {
            try
            {
                if (!Directory.Exists(_logsDir)) return;
                DateTime limit = DateTime.Now.AddDays(-_retentionDays);

                foreach (string file in Directory.GetFiles(_logsDir, _filePrefix + "_*.log"))
                {
                    if (File.GetLastWriteTime(file) < limit)
                    {
                        try { File.Delete(file); } catch { /* locked/missing — skip */ }
                    }
                }
            }
            catch { /* enumeration failure is non-fatal */ }
        }

        public void Dispose()
        {
            try
            {
                _queue.CompleteAdding();
                // Bounded (matches the 2-A shutdown budget): a slow/locked file must never block the
                // host's shutdown for long. Anything still queued is flushed by DrainRemaining on cancel.
                _worker.Wait(TimeSpan.FromMilliseconds(500));
            }
            catch { /* Dispose must never throw */ }
            finally
            {
                _cts.Cancel();
                _cts.Dispose();
                _queue.Dispose();
            }
        }
    }

    /// <summary>
    /// <see cref="ILogSink"/> that forwards SIGNIFICANT records (Warn and above by default) to the
    /// telemetry channel (logging roadmap C.4). This replaces LoggerService's
    /// <c>OnSignificantLog</c> event + dedicated notify thread: the forwarding still happens on its
    /// OWN background thread, so a caller that logs an error (even on the UI thread) is never blocked
    /// by telemetry bookkeeping.
    ///
    /// The actual telemetry work (dedup / debounce / send) is injected as a delegate, keeping this
    /// sink dependency-free and unit-testable. The handler decides the final policy (e.g. it forwards
    /// only ERROR/FATAL); this sink just gates out noise (Info/Debug) and pumps the rest off-thread.
    /// Wired onto LoggerService by TelemetryService via <c>AddSink</c>.
    /// </summary>
    public sealed class TelemetryLogSink : ILogSink
    {
        private const int QueueCapacity = 500;

        private readonly Action<LogRecord> _forward;
        private readonly int _minLevel;
        private readonly BlockingCollection<LogRecord> _queue;
        private readonly CancellationTokenSource _cts;
        private readonly Task _worker;

        /// <param name="forward">Does the actual telemetry work for a significant record. Runs on this
        /// sink's background thread; may throw — failures are swallowed so the pump survives.</param>
        /// <param name="minLevel">Records below this are ignored (default Warn, matching the old
        /// "significant log" gate). The handler may filter further (e.g. to Error/Critical).</param>
        public TelemetryLogSink(Action<LogRecord> forward, Severity minLevel = Severity.Warn)
        {
            _forward = forward;
            _minLevel = (int)minLevel;
            _queue = new BlockingCollection<LogRecord>(QueueCapacity);
            _cts = new CancellationTokenSource();
            _worker = Task.Factory.StartNew(
                ProcessQueue, _cts.Token, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }

        public void Emit(LogRecord record)
        {
            if (record == null || _forward == null || _queue.IsAddingCompleted) return;
            if ((int)record.Severity < _minLevel) return;   // gate out non-significant noise

            _queue.TryAdd(record);   // bounded; drop silently if full (telemetry must never block logging)
        }

        private void ProcessQueue()
        {
            try
            {
                foreach (var record in _queue.GetConsumingEnumerable(_cts.Token))
                {
                    try { _forward(record); }
                    catch { /* handler is external; its failure must not break the pump */ }
                }
            }
            catch (OperationCanceledException) { /* expected when cancelled on shutdown */ }
        }

        public void Dispose()
        {
            try
            {
                _queue.CompleteAdding();
                _worker.Wait(TimeSpan.FromMilliseconds(250));   // matches the 2-A notify-drain budget
            }
            catch { /* Dispose must never throw */ }
            finally
            {
                _cts.Cancel();
                _cts.Dispose();
                _queue.Dispose();
            }
        }
    }
}
