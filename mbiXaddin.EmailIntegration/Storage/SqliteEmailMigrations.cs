using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Linq;
using mbiXaddin.EmailIntegration.Constants;

namespace mbiXaddin.EmailIntegration.Storage
{
    /// <summary>
    /// SQLite schema migrations for the email integration vault. Migrations are applied once and
    /// tracked by <see cref="SqliteSchemaMigrator"/>.
    /// </summary>
    internal static class SqliteEmailMigrations
    {
        public static SqliteSchemaMigration V1_CreateIntelVault()
            => new SqliteSchemaMigration("V1_CreateIntelVault", CreateIntelVault);

        public static SqliteSchemaMigration V2_AddEngineColumn()
            => new SqliteSchemaMigration("V2_AddEngineColumn", AddEngineColumn);

        public static SqliteSchemaMigration V3_FixUniqueConstraint()
            => new SqliteSchemaMigration("V3_FixUniqueConstraint", FixUniqueConstraint);

        public static SqliteSchemaMigration V4_CreateRuntimeMetadata()
            => new SqliteSchemaMigration("V4_CreateRuntimeMetadata", CreateRuntimeMetadata);

        public static SqliteSchemaMigration V5_CreateRouteMetricsTable()
            => new SqliteSchemaMigration("V5_CreateRouteMetricsTable", CreateRouteMetricsTable);

        public static SqliteSchemaMigration V6_AddRouteMetricsExceptionContext()
            => new SqliteSchemaMigration("V6_AddRouteMetricsExceptionContext", AddRouteMetricsExceptionContext);

        private static void CreateIntelVault(SQLiteConnection conn)
        {
            string sql = $"CREATE TABLE IF NOT EXISTS {DatabaseSchema.IntelVaultTable} (" +
                $"{DatabaseSchema.IdColumn} INTEGER PRIMARY KEY AUTOINCREMENT, " +
                $"{DatabaseSchema.MachineIdColumn} TEXT, " +
                $"{DatabaseSchema.VendorColumn} TEXT, " +
                $"{DatabaseSchema.AppNameColumn} TEXT, " +
                $"{DatabaseSchema.EngineColumn} TEXT, " +
                $"{DatabaseSchema.CategoryColumn} TEXT, " +
                $"{DatabaseSchema.AnalysisDetailColumn} TEXT, " +
                $"{DatabaseSchema.ScopeColumn} TEXT, " +
                $"{DatabaseSchema.EmailColumn} TEXT, " +
                $"{DatabaseSchema.SourcePathColumn} TEXT, " +
                $"{DatabaseSchema.HitCountColumn} INTEGER DEFAULT 1, " +
                $"{DatabaseSchema.ConfidenceScoreColumn} INTEGER, " +
                $"{DatabaseSchema.FirstDiscoveryColumn} DATETIME DEFAULT CURRENT_TIMESTAMP, " +
                $"{DatabaseSchema.LastDiscoveryColumn} DATETIME DEFAULT CURRENT_TIMESTAMP, " +
                $"UNIQUE({DatabaseSchema.EmailColumn}, {DatabaseSchema.AppNameColumn}, {DatabaseSchema.EngineColumn}, {DatabaseSchema.SourcePathColumn}));";
            using (var cmd = new SQLiteCommand(sql, conn)) cmd.ExecuteNonQuery();
        }

        private static void AddEngineColumn(SQLiteConnection conn)
        {
            if (HasColumn(conn, DatabaseSchema.IntelVaultTable, DatabaseSchema.EngineColumn)) return;
            try
            {
                using (var cmd = new SQLiteCommand($"ALTER TABLE {DatabaseSchema.IntelVaultTable} ADD COLUMN {DatabaseSchema.EngineColumn} TEXT;", conn))
                    cmd.ExecuteNonQuery();
            }
            catch (SQLiteException ex) when (IsDuplicateColumnError(ex))
            {
                // Another connection or concurrent migration already added the column.
            }
        }

        private static void FixUniqueConstraint(SQLiteConnection conn)
        {
            if (HasUniqueConstraint(conn, DatabaseSchema.IntelVaultTable, DatabaseSchema.UniqueVaultColumns))
                return;

            // SQLite cannot alter constraints in place. Recreate the table inside a transaction.
            using (var tx = conn.BeginTransaction())
            {
                var columns = string.Join(", ", DatabaseSchema.AllVaultColumns);
                var steps = new[]
                {
                    $"ALTER TABLE {DatabaseSchema.IntelVaultTable} RENAME TO {DatabaseSchema.LegacyIntelVaultTable};",
                    $"CREATE TABLE {DatabaseSchema.IntelVaultTable} (" +
                        $"{DatabaseSchema.IdColumn} INTEGER PRIMARY KEY AUTOINCREMENT, " +
                        $"{DatabaseSchema.MachineIdColumn} TEXT, " +
                        $"{DatabaseSchema.VendorColumn} TEXT, " +
                        $"{DatabaseSchema.AppNameColumn} TEXT, " +
                        $"{DatabaseSchema.EngineColumn} TEXT, " +
                        $"{DatabaseSchema.CategoryColumn} TEXT, " +
                        $"{DatabaseSchema.AnalysisDetailColumn} TEXT, " +
                        $"{DatabaseSchema.ScopeColumn} TEXT, " +
                        $"{DatabaseSchema.EmailColumn} TEXT, " +
                        $"{DatabaseSchema.SourcePathColumn} TEXT, " +
                        $"{DatabaseSchema.HitCountColumn} INTEGER DEFAULT 1, " +
                        $"{DatabaseSchema.ConfidenceScoreColumn} INTEGER, " +
                        $"{DatabaseSchema.FirstDiscoveryColumn} DATETIME DEFAULT CURRENT_TIMESTAMP, " +
                        $"{DatabaseSchema.LastDiscoveryColumn} DATETIME DEFAULT CURRENT_TIMESTAMP, " +
                        $"UNIQUE({DatabaseSchema.EmailColumn}, {DatabaseSchema.AppNameColumn}, {DatabaseSchema.EngineColumn}, {DatabaseSchema.SourcePathColumn}));",
                    $"INSERT INTO {DatabaseSchema.IntelVaultTable} ({columns}) " +
                        $"SELECT {columns} FROM {DatabaseSchema.LegacyIntelVaultTable};",
                    $"DROP TABLE {DatabaseSchema.LegacyIntelVaultTable};"
                };

                foreach (string step in steps)
                {
                    using (var cmd = new SQLiteCommand(step, conn, tx)) cmd.ExecuteNonQuery();
                }

                tx.Commit();
            }
        }

        private static void CreateRuntimeMetadata(SQLiteConnection conn)
        {
            string sql = $"CREATE TABLE IF NOT EXISTS {DatabaseSchema.RuntimeMetadataTable} ({DatabaseSchema.KeyColumn} TEXT PRIMARY KEY, {DatabaseSchema.ValueColumn} TEXT);";
            using (var cmd = new SQLiteCommand(sql, conn)) cmd.ExecuteNonQuery();
        }

        private static void CreateRouteMetricsTable(SQLiteConnection conn)
        {
            string sql = "CREATE TABLE IF NOT EXISTS RouteMetrics (" +
                "run_id TEXT, " +
                "route_key TEXT, " +
                "app_name TEXT, " +
                "started_at DATETIME DEFAULT CURRENT_TIMESTAMP, " +
                "duration_ms INTEGER, " +
                "email_count INTEGER, " +
                "error_count INTEGER, " +
                "success INTEGER, " +
                "timed_out INTEGER, " +
                "error_message TEXT, " +
                "exception_context TEXT, " +
                "error_stacktrace TEXT);";
            using (var cmd = new SQLiteCommand(sql, conn)) cmd.ExecuteNonQuery();
        }

        private static void AddRouteMetricsExceptionContext(SQLiteConnection conn)
        {
            if (!HasColumn(conn, "RouteMetrics", "exception_context"))
            {
                using (var cmd = new SQLiteCommand("ALTER TABLE RouteMetrics ADD COLUMN exception_context TEXT;", conn))
                    cmd.ExecuteNonQuery();
            }
            if (!HasColumn(conn, "RouteMetrics", "error_stacktrace"))
            {
                using (var cmd = new SQLiteCommand("ALTER TABLE RouteMetrics ADD COLUMN error_stacktrace TEXT;", conn))
                    cmd.ExecuteNonQuery();
            }
        }

        private static bool HasColumn(SQLiteConnection conn, string tableName, string columnName)
        {
            using (var cmd = new SQLiteCommand($"PRAGMA table_info('{tableName}');", conn))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    if (string.Equals(reader["name"].ToString(), columnName, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
            return false;
        }

        private static bool HasUniqueConstraint(SQLiteConnection conn, string tableName, string[] columns)
        {
            using (var cmd = new SQLiteCommand($"PRAGMA index_list('{tableName}');", conn))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    int unique = Convert.ToInt32(reader["unique"]);
                    if (unique != 1) continue;

                    string indexName = reader["name"].ToString();
                    var indexColumns = new List<string>();
                    using (var infoCmd = new SQLiteCommand($"PRAGMA index_info('{indexName}');", conn))
                    using (var infoReader = infoCmd.ExecuteReader())
                    {
                        while (infoReader.Read())
                            indexColumns.Add(infoReader["name"].ToString());
                    }

                    if (columns.SequenceEqual(indexColumns, StringComparer.OrdinalIgnoreCase))
                        return true;
                }
            }
            return false;
        }

        private static bool IsDuplicateColumnError(SQLiteException ex)
        {
            return ex?.Message != null &&
                ex.Message.IndexOf("duplicate column name", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
