using System;
using System.Data.SQLite;
using System.Diagnostics;
using mbiXaddin.EmailIntegration.Configuration;
using mbiXaddin.EmailIntegration.Constants;
using mbiXaddin.EmailIntegration.Contracts;
using mbiXaddin.EmailIntegration.Infrastructure;

namespace mbiXaddin.EmailIntegration.Diagnostics
{
    /// <summary>
    /// Local telemetry sink for the EmailIntegration module. Writes telemetry events to the module's
    /// own SQLite database; no data leaves the module or reaches the host telemetry pipeline.
    /// </summary>
    public sealed class EmailIntegrationTelemetryService : IEmailIntegrationTelemetryService
    {
        private readonly string _dbPath;
        private readonly object _lock = new object();

        public EmailIntegrationTelemetryService(IPathResolver pathResolver, EmailIntegrationSettings settings)
        {
            _dbPath = pathResolver?.ResolveDatabasePath(settings?.DatabaseName ?? ProviderPaths.DefaultDatabaseName)
                ?? System.IO.Path.Combine(System.IO.Path.GetTempPath(), settings?.DatabaseName ?? ProviderPaths.DefaultDatabaseName);
        }

        public void TrackEvent(string name, string category, string detail)
        {
            if (string.IsNullOrEmpty(name)) return;

            try
            {
                EnsureTable();
                lock (_lock)
                {
                    using (var conn = SqliteConnectionFactory.Create(_dbPath))
                    {
                        conn.Open();
                        string sql = @"INSERT INTO TelemetryEvents
                            (event_name, category, detail, timestamp)
                            VALUES (@name, @category, @detail, @timestamp);";
                        using (var cmd = new SQLiteCommand(sql, conn))
                        {
                            cmd.Parameters.AddWithValue("@name", name);
                            cmd.Parameters.AddWithValue("@category", category ?? "General");
                            cmd.Parameters.AddWithValue("@detail", detail ?? string.Empty);
                            cmd.Parameters.AddWithValue("@timestamp", DateTime.UtcNow.ToString("O"));
                            cmd.ExecuteNonQuery();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                // Telemetry must never throw. Use Trace as a last-resort fallback.
                Trace.WriteLine($"[EmailIntegrationTelemetryService] Failed to track event: {ex}");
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
                        string sql = @"CREATE TABLE IF NOT EXISTS TelemetryEvents (
                            id INTEGER PRIMARY KEY AUTOINCREMENT,
                            event_name TEXT,
                            category TEXT,
                            detail TEXT,
                            timestamp DATETIME DEFAULT CURRENT_TIMESTAMP);";
                        using (var cmd = new SQLiteCommand(sql, conn)) cmd.ExecuteNonQuery();
                    }
                }
            }
            catch (Exception ex)
            {
                // Telemetry must never throw. Use Trace as a last-resort fallback.
                Trace.WriteLine($"[EmailIntegrationTelemetryService] Failed to ensure telemetry table: {ex}");
            }
        }
    }
}
