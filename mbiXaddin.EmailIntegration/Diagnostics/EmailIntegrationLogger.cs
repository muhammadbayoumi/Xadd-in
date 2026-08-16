using System;
using System.Data.SQLite;
using System.Diagnostics;
using mbiXaddin.EmailIntegration.Configuration;
using mbiXaddin.EmailIntegration.Contracts;
using mbiXaddin.EmailIntegration.Constants;
using mbiXaddin.EmailIntegration.Infrastructure;

namespace mbiXaddin.EmailIntegration.Diagnostics
{
    /// <summary>
    /// Self-contained logger for the EmailIntegration module. Persists log entries to the module's own
    /// SQLite database and optionally forwards them to the module's local telemetry sink.
    /// Does not depend on the host's ILoggerService.
    /// </summary>
    public sealed class EmailIntegrationLogger : IEmailIntegrationLogger
    {
        private readonly string _dbPath;
        private readonly EmailIntegrationSettings _settings;
        private readonly IEmailIntegrationTelemetryService _telemetry;
        private readonly object _lock = new object();

        public EmailIntegrationLogger(
            IPathResolver pathResolver,
            EmailIntegrationSettings settings,
            IEmailIntegrationTelemetryService telemetry)
        {
            _dbPath = pathResolver?.ResolveDatabasePath(settings?.DatabaseName ?? ProviderPaths.DefaultDatabaseName)
                ?? System.IO.Path.Combine(System.IO.Path.GetTempPath(), settings?.DatabaseName ?? ProviderPaths.DefaultDatabaseName);
            _settings = settings ?? new EmailIntegrationSettings();
            _telemetry = telemetry;
        }

        public void LogDebug(string message, string source = null)
        {
            Write("DEBUG", message, source, null);
            if (_settings.EnableDebugTelemetry)
                _telemetry?.TrackEvent(source ?? "EmailIntegration", "Debug", message);
        }

        public void LogInfo(string message, string source = null)
        {
            Write("INFO", message, source, null);
            if (_settings.EnableDebugTelemetry)
                _telemetry?.TrackEvent(source ?? "EmailIntegration", "Info", message);
        }

        public void LogWarning(string message, string source = null)
        {
            Write("WARN", message, source, null);
            if (_settings.EnableDebugTelemetry)
                _telemetry?.TrackEvent(source ?? "EmailIntegration", "Warning", message);
        }

        public void LogError(string message, Exception ex = null, string source = null)
        {
            Write("ERROR", message, source, ex?.ToString());
            if (_settings.EnableDebugTelemetry)
                _telemetry?.TrackEvent(source ?? "EmailIntegration", "Error", message);
        }

        private void Write(string level, string message, string source, string exception)
        {
            try
            {
                lock (_lock)
                {
                    _buffer.Add(new LogEntry
                    {
                        Timestamp = DateTime.UtcNow,
                        Level = level,
                        Source = source ?? "EmailIntegration",
                        Message = message ?? string.Empty,
                        Exception = exception
                    });

                    // Safety valve: a chatty route flushes mid-cycle instead of growing the
                    // buffer without bound.
                    if (_buffer.Count >= FlushThreshold)
                        FlushLocked();
                }
            }
            catch (Exception ex)
            {
                // Logging must not throw. Use Trace as a last-resort fallback.
                Trace.WriteLine($"[EmailIntegrationLogger] Failed to buffer log entry: {ex}");
            }
        }

        /// <summary>
        /// Writes all buffered entries in a single transaction. Called by the orchestrator after
        /// each route and by the worker before exit.
        /// </summary>
        public void Flush()
        {
            lock (_lock)
            {
                FlushLocked();
            }
        }

        private void FlushLocked()
        {
            if (_buffer.Count == 0) return;

            try
            {
                EnsureTableLocked();
                using (var conn = SqliteConnectionFactory.Create(_dbPath))
                {
                    conn.Open();
                    using (var tx = conn.BeginTransaction())
                    {
                        string sql = @"INSERT INTO EmailIntegrationLogs
                            (timestamp, level, source, message, exception)
                            VALUES (@timestamp, @level, @source, @message, @exception);";
                        using (var cmd = new SQLiteCommand(sql, conn, tx))
                        {
                            var timestampParam = cmd.Parameters.Add("@timestamp", System.Data.DbType.String);
                            var levelParam = cmd.Parameters.Add("@level", System.Data.DbType.String);
                            var sourceParam = cmd.Parameters.Add("@source", System.Data.DbType.String);
                            var messageParam = cmd.Parameters.Add("@message", System.Data.DbType.String);
                            var exceptionParam = cmd.Parameters.Add("@exception", System.Data.DbType.String);

                            foreach (var entry in _buffer)
                            {
                                timestampParam.Value = entry.Timestamp.ToString("O");
                                levelParam.Value = entry.Level;
                                sourceParam.Value = entry.Source;
                                messageParam.Value = entry.Message;
                                exceptionParam.Value = entry.Exception ?? (object)DBNull.Value;
                                cmd.ExecuteNonQuery();
                            }
                        }
                        tx.Commit();
                    }
                }
                _buffer.Clear();
            }
            catch (Exception ex)
            {
                // Logging must not throw. Accept losing this batch (documented tradeoff of
                // buffering) rather than crashing the caller or growing memory without bound.
                Trace.WriteLine($"[EmailIntegrationLogger] Failed to flush {_buffer.Count} log entries: {ex}");
                _buffer.Clear();
            }
        }

        private void EnsureTableLocked()
        {
            if (_tableEnsured) return;

            EmailIntegrationPaths.EnsureDatabaseDirectory();
            using (var conn = SqliteConnectionFactory.Create(_dbPath))
            {
                conn.Open();
                string sql = @"CREATE TABLE IF NOT EXISTS EmailIntegrationLogs (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    timestamp DATETIME DEFAULT CURRENT_TIMESTAMP,
                    level TEXT,
                    source TEXT,
                    message TEXT,
                    exception TEXT);";
                using (var cmd = new SQLiteCommand(sql, conn)) cmd.ExecuteNonQuery();
            }
            _tableEnsured = true;
        }

        private const int FlushThreshold = 200;
        private readonly System.Collections.Generic.List<LogEntry> _buffer = new System.Collections.Generic.List<LogEntry>();
        private bool _tableEnsured;

        private struct LogEntry
        {
            public DateTime Timestamp;
            public string Level;
            public string Source;
            public string Message;
            public string Exception;
        }
    }
}
