using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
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

            // البدء في خلفية التطبيق لضمان عدم تعطيل الـ UI
            _workerTask = Task.Factory.StartNew(
                ProcessLogQueue,
                _cts.Token,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default);

            // تنظيف الملفات القديمة في خلفية منفصلة
            Task.Run(new Action(PurgeExpiredLogs));
        }

        public void LogDebug(string msg, string src = null) { TryEnqueue("DEBUG", msg, src ?? DefaultSource); }
        public void LogInfo(string msg, string src = null) => TryEnqueue("INFO ", msg, src ?? DefaultSource);
        public void LogWarning(string msg, string src = null) => TryEnqueue("WARN ", msg, src ?? DefaultSource);
        public void LogError(string msg, Exception ex = null, string src = null) => TryEnqueue("ERROR", msg, src ?? DefaultSource, ex);
        public void LogCritical(string msg, Exception ex = null, string src = null) => TryEnqueue("FATAL", msg, src ?? DefaultSource, ex, true);

        private void TryEnqueue(string level, string msg, string src, Exception ex = null, bool priority = false)
        {
            if (_logQueue.IsAddingCompleted) return;

            // إذا سقطت سجلات سابقاً، نقوم بتسجيل تنبيه
            int dropped = Interlocked.Exchange(ref _droppedLogsCount, 0);
            if (dropped > 0)
            {
                _logQueue.TryAdd(new LogEntry("WARN ", "Dropped " + dropped + " logs due to full queue.", "Logger", null));
            }

            var entry = new LogEntry(level, msg, src, ex);

            if (!_logQueue.TryAdd(entry))
            {
                Interlocked.Increment(ref _droppedLogsCount);
                if (priority)
                {
                    // في حالة السجلات الحرجة، نحذف أقدم سجل ونضع الجديد لضمان بقائه
                    _logQueue.TryTake(out _);
                    _logQueue.TryAdd(entry);
                }
            }
        }

        private void ProcessLogQueue()
        {
            StringBuilder sb = new StringBuilder();
            try
            {
                // استهلاك السجلات من الطابور بشكل مستمر
                foreach (var entry in _logQueue.GetConsumingEnumerable(_cts.Token))
                {
                    FormatLog(sb, entry);

                    // Micro-batching: تجميع سجلات إضافية موجودة حالياً لتقليل عمليات الـ I/O
                    int batchSize = 0;
                    while (batchSize < 30 && _logQueue.TryTake(out LogEntry next))
                    {
                        FormatLog(sb, next);
                        batchSize++;
                    }

                    WriteToFile(sb.ToString());
                    sb.Clear();
                }
            }
            catch (OperationCanceledException)
            {
                // معالجة السجلات المتبقية عند الإغلاق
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
            sb.Append("[" + entry.Timestamp.ToString("HH:mm:ss.fff") + "] ");
            sb.Append("[" + entry.Level + "] ");
            sb.Append("[" + entry.Source + "] ");
            sb.Append(entry.Message);

            if (entry.Exception != null)
            {
                sb.Append(" | EX: " + entry.Exception.GetType().Name + ": " + entry.Exception.Message);
                if (entry.Level.Trim() == "ERROR" || entry.Level.Trim() == "FATAL")
                {
                    sb.AppendLine().Append("\t[Stack]: ").Append(entry.Exception.StackTrace);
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
                catch { break; }
            }
        }

        private string GetOrCreateLogPath()
        {
            try
            {
                if (!Directory.Exists(Paths.LogsDir))
                {
                    Directory.CreateDirectory(Paths.LogsDir);
                }

                DateTime today = DateTime.Today;
                if (_activeFilePath == null || today != _activeFileDate)
                {
                    _activeFileDate = today;
                    string fileName = Identity.ProductCode + "_" + today.ToString("yyyyMMdd") + ".log";
                    _activeFilePath = Path.Combine(Paths.LogsDir, fileName);
                }

                return _activeFilePath;
            }
            catch
            {
                return null;
            }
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
                        try { File.Delete(file); } catch { }
                    }
                }
            }
            catch { }
        }

        public void Dispose()
        {
            try
            {
                _logQueue.CompleteAdding();
                _cts.Cancel();
                // انتظار انتهاء العامل من كتابة السجلات الأخيرة لمدة ثانية ونصف كحد أقصى
                _workerTask.Wait(1500);
            }
            catch { }
            finally
            {
                _logQueue.Dispose();
                _cts.Dispose();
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