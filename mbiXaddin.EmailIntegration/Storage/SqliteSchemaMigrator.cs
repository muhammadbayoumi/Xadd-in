using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Linq;
using mbiXaddin.EmailIntegration.Diagnostics;

namespace mbiXaddin.EmailIntegration.Storage
{
    /// <summary>
    /// Runs SQLite schema migrations in order and records which migrations have already been
    /// applied. All migrations are idempotent so re-running them is safe.
    /// </summary>
    internal sealed class SqliteSchemaMigrator
    {
        private readonly IEmailIntegrationLogger _logger;
        private readonly string _source;
        private readonly List<SqliteSchemaMigration> _migrations;

        public SqliteSchemaMigrator(IEmailIntegrationLogger logger, string source)
        {
            _logger = logger;
            _source = source;
            _migrations = new List<SqliteSchemaMigration>();
        }

        public SqliteSchemaMigrator Add(SqliteSchemaMigration migration)
        {
            if (migration == null) throw new ArgumentNullException(nameof(migration));
            _migrations.Add(migration);
            return this;
        }

        public void Run(SQLiteConnection conn)
        {
            EnsureSchemaVersionTable(conn);
            HashSet<string> applied = GetAppliedMigrations(conn);

            foreach (SqliteSchemaMigration migration in _migrations)
            {
                if (applied.Contains(migration.Name)) continue;

                migration.Apply(conn);
                MarkApplied(conn, migration.Name);
                _logger?.LogInfo($"Applied schema migration '{migration.Name}'.", _source);
            }
        }

        private void EnsureSchemaVersionTable(SQLiteConnection conn)
        {
            string sql = @"CREATE TABLE IF NOT EXISTS SchemaVersion (
                name TEXT PRIMARY KEY,
                applied_at DATETIME DEFAULT CURRENT_TIMESTAMP);";
            using (var cmd = new SQLiteCommand(sql, conn)) cmd.ExecuteNonQuery();
        }

        private HashSet<string> GetAppliedMigrations(SQLiteConnection conn)
        {
            var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var cmd = new SQLiteCommand("SELECT name FROM SchemaVersion;", conn))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                    result.Add(reader["name"].ToString());
            }
            return result;
        }

        private void MarkApplied(SQLiteConnection conn, string name)
        {
            using (var cmd = new SQLiteCommand(
                "INSERT OR REPLACE INTO SchemaVersion (name) VALUES (@name);", conn))
            {
                cmd.Parameters.AddWithValue("@name", name);
                cmd.ExecuteNonQuery();
            }
        }
    }
}
