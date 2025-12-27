using System;
using System.Collections.Concurrent;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using mbiXaddin.Core;

namespace mbiXaddin.Infrastructure.Logging
{
    public interface ILoggerService : IDisposable
    {
        void LogDebug(string message, string source = null);
        void LogInfo(string message, string source = null);
        void LogWarning(string message, string source = null);
        void LogError(string message, Exception ex = null, string source = null);
        void LogCritical(string message, Exception ex = null, string source = null);
    }

    public sealed class LoggerService : ILoggerService
    {
        private const string DefaultSource = "App";
        private const int MaxQueueSize = 5000;
        private const int LogRetentionDays = 7;
        private static readonly Encoding Utf8Encoding = new UTF8Encoding(false);

        private readonly BlockingCollection<LogEntry> _logQueue;
        private readonly CancellationTokenSource _cts;
        private readonly Task _workerTask;

        private string _activeFilePath;
        private DateTime _activeFileDate;
        private int _droppedLogsCount;

        public LoggerService()
        {
            _logQueue = new BlockingCollection<LogEntry>(MaxQueueSize);
            _cts = new CancellationTokenSource();

            // Background worker for non-blocking I/O
            _workerTask = Task.Factory.StartNew(
                ProcessLogQueue,
                _cts.Token,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default);

            // Silent cleanup of old logs
            Task.Run(() => PurgeExpiredLogs());
        }

        public void LogDebug(string msg, string src = null) { if (src == null) src = DefaultSource; TryEnqueue("DEBUG", msg, src); }
        public void LogInfo(string msg, string src = null) => TryEnqueue("INFO ", msg, src ?? DefaultSource);
        public void LogWarning(string msg, string src = null) => TryEnqueue("WARN ", msg, src ?? DefaultSource);
        public void LogError(string msg, Exception ex = null, string src = null) => TryEnqueue("ERROR", msg, src ?? DefaultSource, ex);
        public void LogCritical(string msg, Exception ex = null, string src = null) => TryEnqueue("FATAL", msg, src ?? DefaultSource, ex, true);

        private void TryEnqueue(string level, string msg, string src, Exception ex = null, bool priority = false)
        {
            if (_logQueue.IsAddingCompleted) return;

            // Report dropped logs if any
            var dropped = Interlocked.Exchange(ref _droppedLogsCount, 0);
            if (dropped > 0)
                _logQueue.TryAdd(new LogEntry("WARN ", $"Dropped {dropped} logs due to full queue.", "Logger", null));

            var entry = new LogEntry(level, msg, src, ex);

            if (!_logQueue.TryAdd(entry))
            {
                Interlocked.Increment(ref _droppedLogsCount);
                if (priority) // Ensure critical logs are kept by removing oldest
                {
                    _logQueue.TryTake(out _);
                    _logQueue.TryAdd(entry);
                }
            }
        }

        private void ProcessLogQueue()
        {
            var sb = new StringBuilder();
            try
            {
                foreach (var entry in _logQueue.GetConsumingEnumerable(_cts.Token))
                {
                    FormatLog(sb, entry);

                    // Micro-batching: process up to 30 pending logs at once
                    int batchSize = 0;
                    while (batchSize < 30 && _logQueue.TryTake(out var next))
                    {
                        FormatLog(sb, next);
                        batchSize++;
                    }

                    WriteToFile(sb.ToString());
                    sb.Clear();
                }
            }
            catch (OperationCanceledException) { /* Normal shutdown */ }
        }

        private void FormatLog(StringBuilder sb, LogEntry entry)
        {
            sb.AppendFormat("[{0}] [{1}] [{2}] {3}",
                entry.Timestamp.ToString("HH:mm:ss.fff"),
                entry.Level,
                entry.Source,
                entry.Message);

            if (entry.Exception != null)
            {
                sb.AppendFormat(" | EX: {0}: {1}", entry.Exception.GetType().Name, entry.Exception.Message);
                if (entry.Level.Trim() == "ERROR" || entry.Level.Trim() == "FATAL")
                {
                    sb.AppendLine().Append("\t[Stack]: ").Append(entry.Exception.StackTrace);
                }
            }
            sb.AppendLine();
        }

        private void WriteToFile(string content)
        {
            if (string.IsNullOrEmpty(content) || !EnsureLogPath(out var path)) return;

            for (int i = 0; i < 3; i++) // Retry on file locks
            {
                try
                {
                    using (var fs = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite))
                    using (var sw = new StreamWriter(fs, Utf8Encoding))
                    {
                        sw.Write(content);
                        return;
                    }
                }
                catch (IOException) { Thread.Sleep(50 * (i + 1)); }
                catch { break; }
            }
        }

        private bool EnsureLogPath(out string path)
        {
            path = null;
            if (!Directory.Exists(Paths.LogsDir)) return false;

            var today = DateTime.Today;
            if (_activeFilePath == null || today != _activeFileDate)
            {
                _activeFileDate = today;
                // Standard Naming: PRODUCT_YYYYMMDD.log
                _activeFilePath = Path.Combine(Paths.LogsDir, $"{Identity.ProductCode}_{today:yyyyMMdd}.log");
            }

            path = _activeFilePath;
            return true;
        }

        private void PurgeExpiredLogs()
        {
            try
            {
                if (!Directory.Exists(Paths.LogsDir)) return;
                var limit = DateTime.Now.AddDays(-LogRetentionDays);
                foreach (var file in Directory.GetFiles(Paths.LogsDir, $"{Identity.ProductCode}_*.log"))
                {
                    if (File.GetLastWriteTime(file) < limit) try { File.Delete(file); } catch { }
                }
            }
            catch { }
        }

        public void Dispose()
        {
            _logQueue.CompleteAdding();
            _cts.Cancel();
            try { _workerTask.Wait(1500); } catch { }
            _logQueue.Dispose();
            _cts.Dispose();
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