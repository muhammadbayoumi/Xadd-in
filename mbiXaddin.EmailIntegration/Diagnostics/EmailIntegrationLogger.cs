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
                EnsureTable();
                lock (_lock)
                {
                    using (var conn = SqliteConnectionFactory.Create(_dbPath))
                    {
                        conn.Open();
                        string sql = @"INSERT INTO EmailIntegrationLogs
                            (timestamp, level, source, message, exception)
                            VALUES (@timestamp, @level, @source, @message, @exception);";
                        using (var cmd = new SQLiteCommand(sql, conn))
                        {
                            cmd.Parameters.AddWithValue("@timestamp", DateTime.UtcNow.ToString("O"));
                            cmd.Parameters.AddWithValue("@level", level);
                            cmd.Parameters.AddWithValue("@source", source ?? "EmailIntegration");
                            cmd.Parameters.AddWithValue("@message", message ?? string.Empty);
                            cmd.Parameters.AddWithValue("@exception", exception ?? (object)DBNull.Value);
                            cmd.ExecuteNonQuery();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                // Logging must not throw. Use Trace as a last-resort fallback.
                Trace.WriteLine($"[EmailIntegrationLogger] Failed to write log entry: {ex}");
            }
        }

        private void EnsureTable()
        {
            try
            {
                EmailIntegrationPaths.EnsureDatabaseDirectory();
                lock (_lock)
                {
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
                }
            }
            catch (Exception ex)
            {
                // Logging must not throw. Use Trace as a last-resort fallback.
                Trace.WriteLine($"[EmailIntegrationLogger] Failed to ensure log table: {ex}");
            }
        }
    }
}
