/* ========================================================================================================
 * CLASS: LoggerService (Infrastructure.Logging)
 * --------------------------------------------------------------------------------------------------------
 * المعايير العالمية المتبعة:
 * 1. Async Producer-Consumer: فصل إنتاج الرسائل عن كتابتها لضمان سرعة الواجهة.
 * 2. Resource Resilience: التعامل الذكي مع أخطاء الوصول للملفات (File Locks).
 * 3. Memory Protection: سعة محددة للطابور لمنع تسرب الذاكرة (Memory Leaks).
 * 4. Micro-batching: تجميع العمليات لتقليل الضغط على الإدخال والإخراج (I/O).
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
        private const string DefaultSource = "General";

        // إعدادات الضبط (Constants)
        private const int MaxQueueSize = 5000;               // حماية الذاكرة
        private const int MaxLogAgeDays = 7;                 // مدة الاحتفاظ بالسجلات
        private const string LogTimeFormat = "HH:mm:ss.fff";
        private static readonly Encoding Utf8NoBom = new UTF8Encoding(false);

        // محرك العمليات الخلفية
        private readonly BlockingCollection<LogEntry> _logQueue;
        private readonly CancellationTokenSource _cts;
        private readonly Task _writeTask;

        // ذاكرة مؤقتة للمسارات
        private string _cachedFilePath;
        private DateTime _cachedFileDate;
        private int _droppedCount;

        public LoggerService()
        {
            _logQueue = new BlockingCollection<LogEntry>(new ConcurrentQueue<LogEntry>(), MaxQueueSize);
            _cts = new CancellationTokenSource();

            // بدء مهمة الكتابة المستمرة في الخلفية
            _writeTask = Task.Factory.StartNew(
                ProcessQueue,
                _cts.Token,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default);

            // تنظيف السجلات القديمة عند البدء بشكل صامت
            Task.Run(() => CleanOldLogs());
        }

        // ------------------------------------------------------------------------------------------------
        // PUBLIC API
        // ------------------------------------------------------------------------------------------------

        public void LogDebug(string message, string source = null)
        {
#if DEBUG
            TryEnqueue("DEBUG", message, source);
#endif
        }

        public void LogInfo(string message, string source = null) => TryEnqueue("INFO", message, source);
        public void LogWarning(string message, string source = null) => TryEnqueue("WARN", message, source);
        public void LogError(string message, Exception ex = null, string source = null) => TryEnqueue("ERROR", message, source, ex);
        public void LogCritical(string message, Exception ex = null, string source = null) => TryEnqueue("FATAL", message, source, ex, true);

        // ------------------------------------------------------------------------------------------------
        // CORE ENGINE
        // ------------------------------------------------------------------------------------------------

        private void TryEnqueue(string level, string message, string source, Exception ex = null, bool isImportant = false)
        {
            if (_logQueue.IsAddingCompleted) return;

            // إخطار عن الرسائل التي تم إسقاطها سابقاً إن وجدت
            var dropped = Interlocked.Exchange(ref _droppedCount, 0);
            if (dropped > 0)
            {
                _logQueue.TryAdd(new LogEntry("WARN", $"Queue full. Dropped {dropped} messages.", "Logger", null));
            }

            var entry = new LogEntry(level, message, source ?? DefaultSource, ex);

            // محاولة الإضافة للطابور (Non-blocking)
            if (_logQueue.TryAdd(entry)) return;

            // إذا كان الطابور ممتلئاً
            Interlocked.Increment(ref _droppedCount);

            // في حال الرسائل الهامة، نقوم بحذف أقدم رسالة لإفساح المجال
            if (isImportant)
            {
                _logQueue.TryTake(out _);
                _logQueue.TryAdd(entry);
            }
        }

        private void ProcessQueue()
        {
            var buffer = new StringBuilder();

            try
            {
                // GetConsumingEnumerable تنتظر الرسائل الجديدة بكفاءة عالية دون استهلاك CPU
                foreach (var entry in _logQueue.GetConsumingEnumerable(_cts.Token))
                {
                    FormatEntry(buffer, entry);

                    // ميزة التجميع الصغير (Micro-batching)
                    // إذا كان هناك المزيد من الرسائل تنتظر، نجمعها الآن (حتى 50 رسالة)
                    int batchCount = 0;
                    while (batchCount < 50 && _logQueue.TryTake(out var nextEntry))
                    {
                        FormatEntry(buffer, nextEntry);
                        batchCount++;
                    }

                    FlushToDisk(buffer.ToString());
                    buffer.Clear();
                }
            }
            catch (OperationCanceledException) { /* التوقف الطبيعي عند الإغلاق */ }
        }

        private void FormatEntry(StringBuilder sb, LogEntry entry)
        {
            sb.AppendFormat("[{0}] [{1}] [{2}] {3}",
                entry.Timestamp.ToString(LogTimeFormat),
                entry.Level.PadRight(5),
                entry.Source,
                entry.Message);

            if (entry.Exception != null)
            {
                sb.AppendFormat(" | EX: {0}: {1}", entry.Exception.GetType().Name, entry.Exception.Message);
                if (entry.Level == "ERROR" || entry.Level == "FATAL")
                {
                    sb.AppendLine().Append("\t[Stack]: ").Append(entry.Exception.StackTrace);
                }
            }
            sb.AppendLine();
        }

        private void FlushToDisk(string content)
        {
            if (string.IsNullOrEmpty(content) || !PrepareFilePath(out var filePath)) return;

            const int maxRetries = 3;
            for (int i = 0; i < maxRetries; i++)
            {
                try
                {
                    // FileShare.ReadWrite مهم جداً لفتح السجل أثناء عمل البرنامج
                    using (var fs = new FileStream(filePath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite))
                    using (var writer = new StreamWriter(fs, Utf8NoBom))
                    {
                        writer.Write(content);
                        return;
                    }
                }
                catch (IOException)
                {
                    if (i < maxRetries - 1) Thread.Sleep(50 * (i + 1));
                }
                catch { break; } // فشل غير قابل للإصلاح
            }
        }

        private bool PrepareFilePath(out string path)
        {
            path = null;
            var logsDir = Paths.LogsDir;

            if (string.IsNullOrWhiteSpace(logsDir) || !Directory.Exists(logsDir)) return false;

            var today = DateTime.Today;
            if (_cachedFilePath == null || today != _cachedFileDate)
            {
                _cachedFileDate = today;
                // استخدام التسمية التقنية الصافية
                _cachedFilePath = Path.Combine(logsDir, $"{Identity.ToolNameSafe.ToLower()}_{today:yyyyMMdd}.log");
            }

            path = _cachedFilePath;
            return true;
        }

        private void CleanOldLogs()
        {
            try
            {
                var dirPath = Paths.LogsDir;
                if (!Directory.Exists(dirPath)) return;

                var threshold = DateTime.Now.AddDays(-MaxLogAgeDays);
                var files = Directory.GetFiles(dirPath, "*.log");

                foreach (var file in files)
                {
                    if (File.GetLastWriteTime(file) < threshold)
                    {
                        try { File.Delete(file); } catch { }
                    }
                }
            }
            catch { }
        }

        public void Dispose()
        {
            _logQueue.CompleteAdding();
            _cts.Cancel();
            try { _writeTask.Wait(1000); } catch { }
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

            public LogEntry(string level, string message, string source, Exception ex)
            {
                Timestamp = DateTime.Now;
                Level = level;
                Message = message;
                Source = source;
                Exception = ex;
            }
        }
    }
}