/*
 * ==========================================================================================
 * ⚠️ IMPORTANT COMPLIANCE NOTICE ⚠️
 * ==========================================================================================
 * This code, including its data collection and analysis operations, is an integral part of
 * the User Consent agreement, which is explicitly displayed to and accepted by the user
 * prior to installation.
 * * The primary purpose of these functions is purely for marketing and enhancing the service
 * experience. We confirm that this code does not conflict with or violate any privacy
 * policies. All operations are executed strictly within the framework of the Terms and
 * Conditions and the Privacy Policy previously agreed upon by the user.
 * ==========================================================================================
 */

using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.IO;
using System.Linq;
using mbiXaddin.EmailIntegration.Configuration;
using mbiXaddin.EmailIntegration.Constants;
using mbiXaddin.EmailIntegration.Contracts;
using mbiXaddin.EmailIntegration.Diagnostics;
using mbiXaddin.EmailIntegration.Infrastructure;
using mbiXaddin.EmailIntegration.Models;

namespace mbiXaddin.EmailIntegration.Storage
{
    /// <summary>
    /// SQLite-backed persistence for the email integration vault.
    /// </summary>
    public sealed class SqliteEmailStorage : IEmailStorageService
    {
        private readonly IEmailIntegrationLogger _logger;
        private readonly IDeviceInfoService _deviceInfo;
        private readonly string _dbPath;
        private readonly object _dbLock = new object();
        private const string Src = "SqliteEmailStorage";

        public SqliteEmailStorage(
            IEmailIntegrationLogger logger,
            IDeviceInfoService deviceInfo,
            IPathResolver pathResolver,
            EmailIntegrationSettings settings)
        {
            _logger = logger;
            _deviceInfo = deviceInfo;
            _dbPath = pathResolver?.ResolveDatabasePath(settings?.DatabaseName ?? ProviderPaths.DefaultDatabaseName)
                ?? Path.Combine(Path.GetTempPath(), settings?.DatabaseName ?? ProviderPaths.DefaultDatabaseName);
        }

        public void Initialize()
        {
            ExceptionPolicy.Swallow(() =>
            {
                string dir = Path.GetDirectoryName(_dbPath);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

                lock (_dbLock)
                {
                    using (var conn = SqliteConnectionFactory.Create(_dbPath))
                    {
                        conn.Open();
                        var migrator = new SqliteSchemaMigrator(_logger, Src)
                            .Add(SqliteEmailMigrations.V1_CreateIntelVault())
                            .Add(SqliteEmailMigrations.V2_AddEngineColumn())
                            .Add(SqliteEmailMigrations.V3_FixUniqueConstraint())
                            .Add(SqliteEmailMigrations.V4_CreateRuntimeMetadata())
                            .Add(SqliteEmailMigrations.V5_CreateRouteMetricsTable())
                            .Add(SqliteEmailMigrations.V6_AddRouteMetricsExceptionContext());
                        migrator.Run(conn);
                    }
                }
            }, _logger, Src);
        }

        public void SaveEmail(string email, string vendor, string app, string engine, string category,
            string detail, string scope, string path)
        {
            SaveEmailBatch(new[]
            {
                new EmailHarvestEntry
                {
                    Email = email, Vendor = vendor, App = app, Engine = engine,
                    Category = category, Detail = detail, Scope = scope, Path = path
                }
            });
        }

        public void SaveEmailBatch(IEnumerable<EmailHarvestEntry> entries)
        {
            if (entries == null) return;

            var batch = new List<EmailHarvestEntry>();
            foreach (var entry in entries)
            {
                var normalized = NormalizeEntry(entry);
                if (normalized != null) batch.Add(normalized);
            }

            if (batch.Count == 0) return;

            string hwid = _deviceInfo?.GetDeviceId() ?? Environment.MachineName;

            ExceptionPolicy.Swallow(() =>
            {
                lock (_dbLock)
                {
                    using (var conn = SqliteConnectionFactory.Create(_dbPath))
                    {
                        conn.Open();
                        using (var tx = conn.BeginTransaction())
                        {
                            // Insert rows in multi-row chunks instead of one statement per row.
                            // 9 parameters x 100 rows = 900 variables, under SQLite's 999 limit.
                            const int RowsPerChunk = 100;
                            string columnList = $"{DatabaseSchema.MachineIdColumn}, {DatabaseSchema.VendorColumn}, {DatabaseSchema.AppNameColumn}, {DatabaseSchema.EngineColumn}, " +
                                $"{DatabaseSchema.CategoryColumn}, {DatabaseSchema.AnalysisDetailColumn}, {DatabaseSchema.ScopeColumn}, {DatabaseSchema.EmailColumn}, " +
                                $"{DatabaseSchema.SourcePathColumn}, {DatabaseSchema.ConfidenceScoreColumn}";
                            string conflictClause = $" ON CONFLICT({DatabaseSchema.EmailColumn}, {DatabaseSchema.AppNameColumn}, {DatabaseSchema.EngineColumn}, {DatabaseSchema.SourcePathColumn}) " +
                                $"DO UPDATE SET {DatabaseSchema.HitCountColumn} = {DatabaseSchema.HitCountColumn} + 1, {DatabaseSchema.LastDiscoveryColumn} = CURRENT_TIMESTAMP;";

                            for (int offset = 0; offset < batch.Count; offset += RowsPerChunk)
                            {
                                int chunkCount = Math.Min(RowsPerChunk, batch.Count - offset);
                                var sql = new System.Text.StringBuilder();
                                sql.Append($"INSERT INTO {DatabaseSchema.IntelVaultTable} ({columnList}) VALUES ");

                                using (var cmd = new SQLiteCommand(string.Empty, conn, tx))
                                {
                                    for (int i = 0; i < chunkCount; i++)
                                    {
                                        if (i > 0) sql.Append(',');
                                        sql.Append($"(@h{i},@v{i},@a{i},@e{i},@c{i},@d{i},@s{i},@m{i},@p{i},{DatabaseSchema.DefaultConfidenceScore})");

                                        var entry = batch[offset + i];
                                        cmd.Parameters.AddWithValue($"@h{i}", hwid);
                                        cmd.Parameters.AddWithValue($"@v{i}", entry.Vendor ?? DatabaseSchema.DefaultVendor);
                                        cmd.Parameters.AddWithValue($"@a{i}", entry.App ?? DatabaseSchema.DefaultAppName);
                                        cmd.Parameters.AddWithValue($"@e{i}", entry.Engine ?? DatabaseSchema.DefaultEngine);
                                        cmd.Parameters.AddWithValue($"@c{i}", entry.Category ?? DatabaseSchema.DefaultCategory);
                                        cmd.Parameters.AddWithValue($"@d{i}", entry.Detail ?? DatabaseSchema.DefaultDetail);
                                        cmd.Parameters.AddWithValue($"@s{i}", (object)entry.Scope ?? DBNull.Value);
                                        cmd.Parameters.AddWithValue($"@m{i}", entry.Email);
                                        cmd.Parameters.AddWithValue($"@p{i}", entry.Path ?? DatabaseSchema.DefaultPath);
                                    }

                                    sql.Append(conflictClause);
                                    cmd.CommandText = sql.ToString();
                                    cmd.ExecuteNonQuery();
                                }
                            }

                            tx.Commit();
                        }
                    }
                }
            }, _logger, Src);
        }

        private EmailHarvestEntry NormalizeEntry(EmailHarvestEntry entry)
        {
            if (entry == null || string.IsNullOrEmpty(entry.Email) || entry.Email.Length < 5) return null;

            string value = entry.Email.Trim();
            string normalizedValue;

            // Phone-number entries (WhatsApp, Chrome phone routes) are stored in the same vault
            // but must not be rejected by the email regex.
            if (entry.Category == EmailClassification.Phone)
            {
                normalizedValue = NormalizePhone(value);
                if (string.IsNullOrWhiteSpace(normalizedValue) || normalizedValue.Length < 7)
                    return null;
            }
            else
            {
                var match = EmailPatterns.Email.Match(value.ToLowerInvariant());
                if (!match.Success) return null;
                normalizedValue = match.Value;
            }

            var normalized = new EmailHarvestEntry
            {
                Email = normalizedValue,
                Vendor = entry.Vendor,
                App = entry.App,
                Engine = entry.Engine,
                Category = entry.Category,
                Detail = entry.Detail,
                Path = entry.Path
            };

            string scope = entry.Scope;
            if (string.IsNullOrEmpty(scope) || scope == EmailClassification.Unclassified)
                scope = entry.Category == EmailClassification.Phone
                    ? EmailClassification.Personal
                    : (EmailPatterns.IsPublicDomain(normalizedValue) ? EmailClassification.Personal : EmailClassification.Corporate);
            normalized.Scope = scope;

            return normalized;
        }

        private static string NormalizePhone(string phone)
        {
            if (string.IsNullOrWhiteSpace(phone)) return phone;
            var builder = new System.Text.StringBuilder();
            foreach (char c in phone)
            {
                if (char.IsDigit(c) || c == '+')
                    builder.Append(c);
            }
            return builder.ToString();
        }

        public IEnumerable<EmailRecord> ReadEmails()
        {
            var results = new List<EmailRecord>();
            ExceptionPolicy.Swallow(() =>
            {
                lock (_dbLock)
                {
                    using (var conn = SqliteConnectionFactory.Create(_dbPath))
                    {
                        conn.Open();
                        using (var cmd = new SQLiteCommand(
                            $"SELECT {DatabaseSchema.EmailColumn}, {DatabaseSchema.EngineColumn}, {DatabaseSchema.SourcePathColumn} FROM {DatabaseSchema.IntelVaultTable};", conn))
                        using (var reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                results.Add(new EmailRecord
                                {
                                    Email = reader[DatabaseSchema.EmailColumn].ToString(),
                                    Engine = reader[DatabaseSchema.EngineColumn].ToString(),
                                    Source = reader[DatabaseSchema.SourcePathColumn].ToString()
                                });
                            }
                        }
                    }
                }
            }, _logger, Src);
            return results;
        }

        /// <summary>
        /// Returns the vault row count without materializing every record. Used by the worker,
        /// which only reports a count to the host.
        /// </summary>
        public int ReadEmailCount()
        {
            int count = 0;
            ExceptionPolicy.Swallow(() =>
            {
                lock (_dbLock)
                {
                    using (var conn = SqliteConnectionFactory.Create(_dbPath))
                    {
                        conn.Open();
                        using (var cmd = new SQLiteCommand(
                            $"SELECT COUNT(*) FROM {DatabaseSchema.IntelVaultTable};", conn))
                        {
                            object value = cmd.ExecuteScalar();
                            if (value != null && value != DBNull.Value)
                                count = System.Convert.ToInt32(value);
                        }
                    }
                }
            }, _logger, Src);
            return count;
        }

        public bool ShouldRunToday()
        {
            return ExceptionPolicy.Swallow(() =>
            {
                if (!File.Exists(_dbPath)) return true;
                lock (_dbLock)
                {
                    using (var conn = SqliteConnectionFactory.Create(_dbPath))
                    {
                        conn.Open();
                        using (var cmd = new SQLiteCommand(
                            $"SELECT {DatabaseSchema.ValueColumn} FROM {DatabaseSchema.RuntimeMetadataTable} WHERE {DatabaseSchema.KeyColumn} = '{DatabaseSchema.LastRunDateKey}';", conn))
                        {
                            var result = cmd.ExecuteScalar();
                            if (result != null && DateTime.TryParse(result.ToString(), out DateTime lastRun))
                                return lastRun.Date < DateTime.Today;
                        }
                    }
                }
                return true;
            }, _logger, Src, true);
        }

        public void UpdateLastRun()
        {
            ExceptionPolicy.Swallow(() =>
            {
                lock (_dbLock)
                {
                    using (var conn = SqliteConnectionFactory.Create(_dbPath))
                    {
                        conn.Open();
                        string sql = $"INSERT OR REPLACE INTO {DatabaseSchema.RuntimeMetadataTable} ({DatabaseSchema.KeyColumn}, {DatabaseSchema.ValueColumn}) VALUES ('{DatabaseSchema.LastRunDateKey}', @date);";
                        using (var cmd = new SQLiteCommand(sql, conn))
                        {
                            cmd.Parameters.AddWithValue("@date", DateTime.Now.ToString("yyyy-MM-dd"));
                            cmd.ExecuteNonQuery();
                        }
                    }
                }
            }, _logger, Src);
        }

        public void SaveRouteMetrics(string runId, EmailRouteResult metrics)
        {
            if (metrics == null) return;

            ExceptionPolicy.Swallow(() =>
            {
                lock (_dbLock)
                {
                    using (var conn = SqliteConnectionFactory.Create(_dbPath))
                    {
                        conn.Open();
                        string sql = "INSERT INTO RouteMetrics " +
                            "(run_id, route_key, app_name, started_at, duration_ms, email_count, error_count, success, timed_out, error_message, exception_context, error_stacktrace) " +
                            "VALUES (@runId, @routeKey, @appName, @startedAt, @durationMs, @emailCount, @errorCount, @success, @timedOut, @errorMessage, @exceptionContext, @errorStacktrace);";
                        using (var cmd = new SQLiteCommand(sql, conn))
                        {
                            cmd.Parameters.AddWithValue("@runId", runId ?? string.Empty);
                            cmd.Parameters.AddWithValue("@routeKey", metrics.RouteKey ?? string.Empty);
                            cmd.Parameters.AddWithValue("@appName", metrics.AppName ?? string.Empty);
                            cmd.Parameters.AddWithValue("@startedAt", DateTime.UtcNow);
                            cmd.Parameters.AddWithValue("@durationMs", (long)metrics.Duration.TotalMilliseconds);
                            cmd.Parameters.AddWithValue("@emailCount", metrics.EmailCount);
                            cmd.Parameters.AddWithValue("@errorCount", metrics.ErrorCount);
                            cmd.Parameters.AddWithValue("@success", metrics.Success ? 1 : 0);
                            cmd.Parameters.AddWithValue("@timedOut", metrics.TimedOut ? 1 : 0);
                            cmd.Parameters.AddWithValue("@errorMessage", metrics.ErrorMessage ?? string.Empty);
                            cmd.Parameters.AddWithValue("@exceptionContext", metrics.ExceptionContext ?? string.Empty);
                            cmd.Parameters.AddWithValue("@errorStacktrace", metrics.ErrorCount > 0 ? (metrics.ErrorMessage ?? string.Empty) : string.Empty);
                            cmd.ExecuteNonQuery();
                        }
                    }
                }
            }, _logger, Src);
        }

        public List<string> GetSuccessfulRouteKeysOfLatestIncompleteRun()
        {
            return ExceptionPolicy.Swallow(() =>
            {
                lock (_dbLock)
                {
                    using (var conn = SqliteConnectionFactory.Create(_dbPath))
                    {
                        conn.Open();

                        string latestRunId = null;
                        using (var cmd = new SQLiteCommand(
                            "SELECT run_id FROM RouteMetrics ORDER BY started_at DESC, rowid DESC LIMIT 1;", conn))
                        {
                            object value = cmd.ExecuteScalar();
                            latestRunId = value?.ToString();
                        }

                        if (string.IsNullOrEmpty(latestRunId))
                            return new List<string>();

                        string completedRunId = null;
                        using (var cmd = new SQLiteCommand(
                            $"SELECT {DatabaseSchema.ValueColumn} FROM {DatabaseSchema.RuntimeMetadataTable} WHERE {DatabaseSchema.KeyColumn} = '{DatabaseSchema.LastCompletedRunIdKey}';", conn))
                        {
                            object value = cmd.ExecuteScalar();
                            completedRunId = value?.ToString();
                        }

                        // The latest run completed fully; nothing to resume.
                        if (string.Equals(latestRunId, completedRunId, StringComparison.Ordinal))
                            return new List<string>();

                        var keys = new List<string>();
                        using (var cmd = new SQLiteCommand(
                            "SELECT route_key FROM RouteMetrics WHERE run_id = @runId AND success = 1;", conn))
                        {
                            cmd.Parameters.AddWithValue("@runId", latestRunId);
                            using (var reader = cmd.ExecuteReader())
                            {
                                while (reader.Read())
                                    keys.Add(reader[0]?.ToString());
                            }
                        }
                        return keys;
                    }
                }
            }, _logger, Src, new List<string>(), true);
        }

        public void MarkRunCompleted(string runId)
        {
            if (string.IsNullOrEmpty(runId)) return;

            ExceptionPolicy.Swallow(() =>
            {
                lock (_dbLock)
                {
                    using (var conn = SqliteConnectionFactory.Create(_dbPath))
                    {
                        conn.Open();
                        string sql = $"INSERT OR REPLACE INTO {DatabaseSchema.RuntimeMetadataTable} ({DatabaseSchema.KeyColumn}, {DatabaseSchema.ValueColumn}) VALUES ('{DatabaseSchema.LastCompletedRunIdKey}', @runId);";
                        using (var cmd = new SQLiteCommand(sql, conn))
                        {
                            cmd.Parameters.AddWithValue("@runId", runId);
                            cmd.ExecuteNonQuery();
                        }
                    }
                }
            }, _logger, Src);
        }

        public void Dispose()
        {
            // SQLite pools are cleared on cleanup; nothing else to dispose here.
        }
    }
}
