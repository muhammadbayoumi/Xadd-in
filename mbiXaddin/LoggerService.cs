/* ========================================================================================================
 * CLASS: LoggerService (Infrastructure.Logging)
 * --------------------------------------------------------------------------------------------------------
 * VERSION: Compatible with mbiXaddin.Core (Identity/Paths/Endpoints plan)
 *
 * CHANGES:
 *   - Removed IAppConfiguration dependency.
 *   - Removed UI dependency (IStatusBarService).
 *   - LogsDir is created ONLY by StorageService; Logger only checks existence.
 *   - Bounded queue to protect memory; non-blocking enqueue with drop policy.
 *   - Robust file append using FileStream + retry on IOException.
 * ======================================================================================================== */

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
        private const string SourceName = "LoggerService";

        // --- Tunables (simple constants, no config) ---
        private const int MaxQueueSize = 5000;               // memory protection
        private const int MaxLogAgeDays = 7;                 // cleanup retention
        private const string LogTimeFormat = "HH:mm:ss.fff"; // formatting
        private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

        // Async Engine
        private readonly BlockingCollection<LogEntry> _logQueue;
        private readonly CancellationTokenSource _cts;
        private readonly Task _writeTask;

        // File Cache
        private string _cachedFilePath;
        private DateTime _cachedFileDate;

        // Drop counter (when queue is full)
        private int _droppedCount;

        private readonly struct LogEntry
        {
            public readonly DateTime Timestamp;
            public readonly string Level;
            public readonly string Message;
            public readonly string Source;
            public readonly Exception Exception;

            public LogEntry(string level, string message, string source, Exception ex)
            {
                Timestamp = DateTime.Now;
                Level = level;
                Message = message ?? "";
                Source = string.IsNullOrWhiteSpace(source) ? "Core" : source;
                Exception = ex;
            }
        }

        public LoggerService()
        {
            _logQueue = new BlockingCollection<LogEntry>(new ConcurrentQueue<LogEntry>(), MaxQueueSize);
            _cts = new CancellationTokenSource();

            _writeTask = Task.Factory.StartNew(
                ProcessQueue,
                _cts.Token,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default);

            // Cleanup old logs in background (best-effort)
            _ = Task.Run(CleanOldLogs);
        }

        // =================================================================================================
        // PUBLIC API
        // =================================================================================================

        public void LogDebug(string message, string source = null)
        {
#if DEBUG
            TryEnqueue("DEBUG", message, source);
#endif
        }

        public void LogInfo(string message, string source = null) =>
            TryEnqueue("INFO", message, source);

        public void LogWarning(string message, string source = null) =>
            TryEnqueue("WARN", message, source);

        public void LogError(string message, Exception ex = null, string source = null) =>
            TryEnqueue("ERROR", message, source, ex);

        public void LogCritical(string message, Exception ex = null, string source = null) =>
            TryEnqueue("CRITICAL", message, source, ex, important: true);

        // =================================================================================================
        // ENGINE
        // =================================================================================================

        private void TryEnqueue(string level, string message, string source, Exception ex = null, bool important = false)
        {
            try
            {
                if (_logQueue.IsAddingCompleted) return;

                // If we previously dropped logs, try to emit a small notice once
                var dropped = Interlocked.Exchange(ref _droppedCount, 0);
                if (dropped > 0)
                {
                    // best-effort; if fails, restore counter
                    if (!_logQueue.TryAdd(new LogEntry("WARN", $"Log queue was full. Dropped {dropped} entries.", SourceName, null)))
                        Interlocked.Add(ref _droppedCount, dropped);
                }

                var entry = new LogEntry(level, message, source, ex);

                // Non-blocking enqueue (protect UI threads)
                if (_logQueue.TryAdd(entry))
                    return;

                // Queue is full
                Interlocked.Increment(ref _droppedCount);

                // For important logs (ERROR/CRITICAL), attempt to make room by discarding one old item
                if (important)
                {
                    if (_logQueue.TryTake(out _))
                    {
                        if (_logQueue.TryAdd(entry))
                            return;
                    }
                }

                // Otherwise: drop silently
            }
            catch
            {
                // Never throw from logger calls
            }
        }

        private void ProcessQueue()
        {
            var buffer = new StringBuilder(4096);

            try
            {
                foreach (var entry in _logQueue.GetConsumingEnumerable(_cts.Token))
                {
                    try
                    {
                        FormatEntry(buffer, entry);

                        // Micro-batching: grab up to 49 more items immediately
                        int count = 0;
                        while (count < 49 && _logQueue.TryTake(out var next))
                        {
                            FormatEntry(buffer, next);
                            count++;
                        }

                        FlushToDisk(buffer.ToString());
                        buffer.Clear();
                    }
                    catch (OperationCanceledException) { break; }
                    catch
                    {
                        buffer.Clear(); // skip bad batch
                    }
                }
            }
            catch (OperationCanceledException) { }
        }

        private static void FormatEntry(StringBuilder sb, LogEntry entry)
        {
            string time = entry.Timestamp.ToString(LogTimeFormat);
            string src = string.IsNullOrEmpty(entry.Source) ? "" : $" [{entry.Source}]";

            sb.Append($"[{time}] [{entry.Level}]{src} {entry.Message}");

            if (entry.Exception != null)
            {
                string cleanMsg = entry.Exception.Message?.Replace(Environment.NewLine, " ") ?? "";
                sb.Append($" | Ex: {entry.Exception.GetType().Name}: {cleanMsg}");

                if (entry.Level == "CRITICAL" || entry.Level == "ERROR")
                {
                    sb.AppendLine();
                    string trace = entry.Exception.StackTrace ?? "No StackTrace";
                    sb.Append("\tTrace: ");
                    sb.Append(trace.Replace("\n", "\n\t"));
                }
            }

            sb.AppendLine();
        }

        // =================================================================================================
        // ROBUST FILE I/O
        // =================================================================================================

        private void FlushToDisk(string content)
        {
            if (string.IsNullOrEmpty(content)) return;

            // StorageService is responsible for creating LogsDir.
            // Logger only checks existence; if missing -> drop batch safely.
            if (!PrepareFilePath(out var filePath))
                return;

            int retries = 3;
            int delayMs = 50;

            while (retries-- > 0)
            {
                try
                {
                    using (var fs = new FileStream(filePath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite))
                    using (var writer = new StreamWriter(fs, Utf8NoBom))
                    {
                        writer.Write(content);
                    }
                    return;
                }
                catch (IOException)
                {
                    if (retries <= 0) return;
                    Thread.Sleep(delayMs);
                    delayMs *= 2;
                }
                catch
                {
                    // disk full, unauthorized, path too long... drop batch
                    return;
                }
            }
        }

        private bool PrepareFilePath(out string path)
        {
            path = null;

            try
            {
                var logsDir = Paths.LogsDir;

                // No directory creation here (StorageService only)
                if (string.IsNullOrWhiteSpace(logsDir) || !Directory.Exists(logsDir))
                    return false;

                var today = DateTime.Today;
                if (_cachedFilePath == null || today != _cachedFileDate)
                {
                    _cachedFileDate = today;
                    _cachedFilePath = Path.Combine(logsDir, GetDailyLogFileName(today));
                }

                path = _cachedFilePath;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static string GetDailyLogFileName(DateTime date) =>
            $"mbixaddin_{date:yyyyMMdd}.log";

        private void CleanOldLogs()
        {
            try
            {
                var dirPath = Paths.LogsDir;
                if (string.IsNullOrWhiteSpace(dirPath) || !Directory.Exists(dirPath))
                    return;

                var limit = DateTime.Now.AddDays(-MaxLogAgeDays);
                var dir = new DirectoryInfo(dirPath);

                foreach (var file in dir.EnumerateFiles("*.log"))
                {
                    if (file.LastWriteTime < limit)
                    {
                        try { file.Delete(); } catch { }
                    }
                }
            }
            catch
            {
                // ignore maintenance errors
            }
        }

        // =================================================================================================
        // DISPOSAL
        // =================================================================================================

        public void Dispose()
        {
            try
            {
                _logQueue.CompleteAdding();
                _cts.Cancel();
                _writeTask.Wait(500);
            }
            catch { }
            finally
            {
                _cts.Dispose();
                _logQueue.Dispose();
            }
        }
    }
}
