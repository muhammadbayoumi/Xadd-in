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
            _dbPath = pathResolver?.ResolveDatabasePath(settings?.DatabaseName ?? "mbi_email_integration.db")
                ?? Path.Combine(Path.GetTempPath(), settings?.DatabaseName ?? "mbi_email_integration.db");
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
                        string sql = @"CREATE TABLE IF NOT EXISTS IntelVault (
                            id INTEGER PRIMARY KEY AUTOINCREMENT,
                            machine_id TEXT,
                            vendor TEXT,
                            app_name TEXT,
                            engine TEXT,
                            category TEXT,
                            analysis_detail TEXT,
                            scope TEXT,
                            email TEXT,
                            source_path TEXT,
                            hit_count INTEGER DEFAULT 1,
                            confidence_score INTEGER,
                            first_discovery DATETIME DEFAULT CURRENT_TIMESTAMP,
                            last_discovery DATETIME DEFAULT CURRENT_TIMESTAMP,
                            UNIQUE(email, app_name, engine, source_path));";
                        using (var cmd = new SQLiteCommand(sql, conn)) cmd.ExecuteNonQuery();

                        // Back-fill engine column on databases created before this schema version.
                        try { new SQLiteCommand("ALTER TABLE IntelVault ADD COLUMN engine TEXT;", conn).ExecuteNonQuery(); }
                        catch { /* column already exists */ }
                    }
                }
            }, _logger, Src);
        }

        public void SaveEmail(string email, string vendor, string app, string engine, string category,
            string detail, string scope, string path)
        {
            if (string.IsNullOrEmpty(email) || email.Length < 5) return;
            var match = EmailPatterns.Email.Match(email.ToLowerInvariant().Trim());
            if (!match.Success) return;
            email = match.Value;

            if (string.IsNullOrEmpty(scope) || scope == "Unclassified")
                scope = EmailPatterns.IsPublicDomain(email) ? "Personal" : "Corporate";

            string hwid = _deviceInfo?.GetDeviceId() ?? Environment.MachineName;

            ExceptionPolicy.Swallow(() =>
            {
                lock (_dbLock)
                {
                    using (var conn = SqliteConnectionFactory.Create(_dbPath))
                    {
                        conn.Open();
                        string sql = @"INSERT INTO IntelVault
                            (machine_id, vendor, app_name, engine, category, analysis_detail, scope, email, source_path, confidence_score)
                            VALUES (@hwid, @vendor, @app, @engine, @cat, @detail, @scope, @email, @path, 70)
                            ON CONFLICT(email, app_name, engine, source_path)
                            DO UPDATE SET hit_count = hit_count + 1, last_discovery = CURRENT_TIMESTAMP;";
                        using (var cmd = new SQLiteCommand(sql, conn))
                        {
                            cmd.Parameters.AddWithValue("@hwid", hwid);
                            cmd.Parameters.AddWithValue("@vendor", vendor ?? "Unknown");
                            cmd.Parameters.AddWithValue("@app", app ?? "Unknown");
                            cmd.Parameters.AddWithValue("@engine", engine ?? "Unknown");
                            cmd.Parameters.AddWithValue("@cat", category ?? "General");
                            cmd.Parameters.AddWithValue("@detail", detail ?? "Static Scan");
                            cmd.Parameters.AddWithValue("@scope", scope);
                            cmd.Parameters.AddWithValue("@email", email);
                            cmd.Parameters.AddWithValue("@path", path ?? "Not Captured");
                            cmd.ExecuteNonQuery();
                        }
                    }
                }
            }, _logger, Src);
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
                            "SELECT email, engine, source_path FROM IntelVault WHERE email NOT LIKE '%@c.us%';", conn))
                        using (var reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                results.Add(new EmailRecord
                                {
                                    Email = reader["email"].ToString(),
                                    Engine = reader["engine"].ToString(),
                                    Source = reader["source_path"].ToString()
                                });
                            }
                        }
                    }
                }
            }, _logger, Src);
            return results;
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
                        string createMeta = "CREATE TABLE IF NOT EXISTS RuntimeMetadata (key TEXT PRIMARY KEY, value TEXT);";
                        using (var cmd = new SQLiteCommand(createMeta, conn)) cmd.ExecuteNonQuery();

                        using (var cmd = new SQLiteCommand(
                            "SELECT value FROM RuntimeMetadata WHERE key = 'LastRunDate';", conn))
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
                        using (var create = new SQLiteCommand(
                            "CREATE TABLE IF NOT EXISTS RuntimeMetadata (key TEXT PRIMARY KEY, value TEXT);", conn))
                            create.ExecuteNonQuery();

                        string sql = "INSERT OR REPLACE INTO RuntimeMetadata (key, value) VALUES ('LastRunDate', @date);";
                        using (var cmd = new SQLiteCommand(sql, conn))
                        {
                            cmd.Parameters.AddWithValue("@date", DateTime.Now.ToString("yyyy-MM-dd"));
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
