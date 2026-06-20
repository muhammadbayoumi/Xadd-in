using mbiXaddin.Core;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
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

    public sealed class LoggerService : ILoggerService
    {
        private const string DefaultSource = "App";
        private const int MaxQueueSize = 5000;
        private const int LogRetentionDays = 7;
        private static readonly Encoding Utf8Encoding = new UTF8Encoding(false);
        private static readonly int _minimumLevel;
        private static readonly Dictionary<string, int> _levelOrder = new Dictionary<string, int>
        {
            { "TRACE", 0 },
            { "DEBUG", 1 },
            { "INFO",  2 },
            { "WARN",  3 },
            { "ERROR", 4 },
            { "FATAL", 5 }
        };

        static LoggerService()
        {
#if DEBUG
            _minimumLevel = 1; // DEBUG and above in development
#else
    _minimumLevel = 2; // INFO and above only in Release/Publish
#endif
        }

        // Event declaration.
        public event EventHandler<SignificantLogArgs> OnSignificantLog;

        private readonly BlockingCollection<LogEntry> _logQueue;
        private readonly CancellationTokenSource _cts;
        private readonly Task _workerTask;

        private string _activeFilePath;
        private DateTime _activeFileDate;
        private int _droppedLogsCount;
        private readonly BlockingCollection<LogEntry> _significantQueue;
        private readonly Task _notifyWorkerTask;

        // Breadcrumb ring — the last few entries, attached to error reports for context (step 3).
        private const int BreadcrumbCount = 25;
        private readonly ConcurrentQueue<string> _breadcrumbs = new ConcurrentQueue<string>();

        public LoggerService()
        {
            _logQueue = new BlockingCollection<LogEntry>(MaxQueueSize);
            _significantQueue = new BlockingCollection<LogEntry>(500);
            _cts = new CancellationTokenSource();

            _workerTask = Task.Factory.StartNew(
                ProcessLogQueue,
                _cts.Token,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default);

            // One dedicated thread for notifications instead of a Task per event.
            _notifyWorkerTask = Task.Factory.StartNew(
                ProcessNotifyQueue,
                _cts.Token,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default);

            Task.Run(new Action(PurgeExpiredLogs));
        }
        public void LogTrace(string msg, string src = null)
        {
#if DEBUG || TRACE
            // Show TRACE in both DEBUG and TRACE builds
            // This makes ValidateContext field details visible during development
            TryEnqueue("TRACE", msg, src ?? DefaultSource);
#endif
        }
        public void LogDebug(string msg, string src = null)
        {
#if DEBUG
            TryEnqueue("DEBUG", msg, src ?? DefaultSource);
#endif
        }
        public void LogInfo(string msg, string src = null) => TryEnqueue("INFO", msg, src ?? DefaultSource);
        public void LogWarning(string msg, string src = null) => TryEnqueue("WARN", msg, src ?? DefaultSource);
        public void LogError(string msg, Exception ex = null, string src = null) => TryEnqueue("ERROR", msg, src ?? DefaultSource, ex);
        public void LogCritical(string msg, Exception ex = null, string src = null) => TryEnqueue("FATAL", msg, src ?? DefaultSource, ex, true);

        private void TryEnqueue(string level, string msg, string src, Exception ex = null, bool priority = false)
        {
            if (_logQueue.IsAddingCompleted) return;

            // Level filter — keeps DEBUG/TRACE out of the file in Release.
            if (_levelOrder.TryGetValue(level, out int lvl) && lvl < _minimumLevel)
                return;

            AddBreadcrumb(level, msg, src);

            // 1. Account for logs dropped because the queue was full.
            int dropped = Interlocked.Exchange(ref _droppedLogsCount, 0);
            if (dropped > 0)
            {
                _logQueue.TryAdd(new LogEntry("WARN", $"Dropped {dropped} logs due to full queue.", "Logger", null));
            }

            var entry = new LogEntry(level, msg, src, ex);

            // 2. Raise the event for significant logs (WARN, ERROR, FATAL).
            // Gate on level first so subscribers aren't bothered with unimportant data.
            if (level == "WARN" || level == "ERROR" || level == "FATAL")
            {
                NotifySignificantLog(entry);
            }

            // 3. Enqueue for writing to the local file.
            if (!_logQueue.TryAdd(entry))
            {
                Interlocked.Increment(ref _droppedLogsCount);
                if (priority)
                {
                    _logQueue.TryTake(out _);
                    _logQueue.TryAdd(entry);
                }
            }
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
        private void ProcessLogQueue()
        {
            StringBuilder sb = new StringBuilder();
            try
            {
                foreach (var entry in _logQueue.GetConsumingEnumerable(_cts.Token))
                {
                    FormatLog(sb, entry);

                    int batchSize = 0;
                    while (batchSize < 30 && _logQueue.TryTake(out LogEntry next))
                    {
                        FormatLog(sb, next);
                        batchSize++;
                    }

                    WriteToFile(sb.ToString());
                    sb.Clear();
                    if (sb.Capacity > 1024 * 1024)
                    {
                        sb.Capacity = 1024 * 1024;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                DrainRemainingLogs(sb);
            }
        }

        private void DrainRemainingLogs(StringBuilder sb)
        {
            sb.Clear();
            while (_logQueue.TryTake(out LogEntry entry))
            {
                FormatLog(sb, entry);
            }
            if (sb.Length > 0) WriteToFile(sb.ToString());
        }

        private void FormatLog(StringBuilder sb, LogEntry entry)
        {
            // Alignment happens here only — one place instead of padding the level constants.
            // PII scrub (L1-A) runs through the shared PiiScrubber so logs never leak the account name.
            sb.Append("[" + entry.Timestamp.ToString("HH:mm:ss.fff") + "] ");
            sb.Append("[" + entry.Level.PadRight(5) + "] ");
            sb.Append("[" + entry.Source + "] ");
            sb.Append(PiiScrubber.Scrub(entry.Message));

            if (entry.Exception != null)
            {
                sb.Append(" | EX: " + entry.Exception.GetType().Name + ": " + PiiScrubber.Scrub(entry.Exception.Message));
                if (entry.Level == "ERROR" || entry.Level == "FATAL")
                {
                    sb.AppendLine().Append("\t[Stack]: ").Append(PiiScrubber.Scrub(entry.Exception.StackTrace));
                }
            }
            sb.AppendLine();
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
                if (!Directory.Exists(Paths.LogsDir)) Directory.CreateDirectory(Paths.LogsDir);

                DateTime today = DateTime.Today;
                if (_activeFilePath == null || today != _activeFileDate)
                {
                    _activeFileDate = today;
                    string fileName = $"{Identity.ProductCode}_{today:yyyyMMdd}.log";
                    _activeFilePath = Path.Combine(Paths.LogsDir, fileName);
                }
                return _activeFilePath;
            }
            catch { /* [CLEANUP] Path resolution failed; caller skips writing this entry. Cannot log (would recurse). */ return null; }
        }

        private void PurgeExpiredLogs()
        {
            try
            {
                if (!Directory.Exists(Paths.LogsDir)) return;
                DateTime limit = DateTime.Now.AddDays(-LogRetentionDays);
                string searchPattern = Identity.ProductCode + "_*.log";

                string[] files = Directory.GetFiles(Paths.LogsDir, searchPattern);
                foreach (string file in files)
                {
                    if (File.GetLastWriteTime(file) < limit)
                    {
                        try { File.Delete(file); } catch { /* [CLEANUP] Log file may be locked or missing — skip and continue. */ }
                    }
                }
            }
            catch
            {
                // [CLEANUP] Directory enumeration failure is non-fatal — logger continues working.
                // Cannot use LogDebug here (would recurse into the logger itself).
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
            try
            {
                // 1. Stop accepting new logs in both queues.
                _logQueue.CompleteAdding();
                _significantQueue.CompleteAdding();

                // 2. Wait (briefly) for both workers to drain the queues before cancelling the token.
                // 2-A: bounded tightly so Excel shutdown is never blocked for long on the UI thread —
                // a slow log file (e.g. antivirus lock) must not delay closing the host. Any entries
                // still queued past these windows are flushed by DrainRemainingLogs on cancellation.
                _workerTask.Wait(TimeSpan.FromMilliseconds(500));
                _notifyWorkerTask.Wait(TimeSpan.FromMilliseconds(250));
            }
            catch
            {
                // [CLEANUP] Dispose must never throw. Worker task errors at shutdown are unavoidable.
            }
            finally
            {
                // 3. Only now cancel the token and release resources.
                _cts.Cancel();
                _cts.Dispose();
                _logQueue.Dispose();
                _significantQueue.Dispose();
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