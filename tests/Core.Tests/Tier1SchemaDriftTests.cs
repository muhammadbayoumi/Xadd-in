using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Data.Sqlite;
using Xunit;
using mbiXaddin.Core.Configuration;
using mbiXaddin.Core.Entities;
using mbiXaddin.Infrastructure.Database;

namespace Core.Tests
{
    /// <summary>
    /// SHIP-BLOCKING drift tests: executes the REAL TIER-1 DDL (SqlBuilderService.BuildTier1Setup)
    /// against in-memory SQLite and runs the schema-integrity guard over the REAL six entities.
    /// If an entity property and the DDL ever drift apart (the "no column named HEADER_TEXT" crash
    /// class), this build fails — the drift can no longer reach a user.
    /// Also proves the transactional-DDL property the atomic Tier-1 rebuild relies on.
    /// </summary>
    public class Tier1SchemaDriftTests
    {
        private static SqliteConnection OpenWithTier1Schema()
        {
            var conn = new SqliteConnection("Data Source=:memory:");
            conn.Open();
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = SqlBuilderService.BuildTier1Setup();
                cmd.ExecuteNonQuery();
            }
            return conn;
        }

        private static ISet<string> TableColumns(SqliteConnection conn, string table)
        {
            var cols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = $"PRAGMA table_info([{table}]);";
                using (var reader = cmd.ExecuteReader())
                    while (reader.Read())
                        cols.Add(reader.GetString(1));
            }
            return cols;
        }

        // ─────────────────────────────────────────────────────────────
        // THE ship-blocking check: entities <-> DDL, both directions
        // ─────────────────────────────────────────────────────────────

        [Fact]
        public void Every_guarded_entity_matches_the_Tier1_DDL()
        {
            using (var conn = OpenWithTier1Schema())
            {
                var violations = new List<string>();

                foreach (var entry in SchemaGuardMap.Entries)
                {
                    var entityCols = SchemaIntegrityCheck.GetEntityColumns(entry.EntityType, entry.ExcludedColumns);
                    var tableCols = TableColumns(conn, entry.TableName);

                    Assert.True(tableCols.Count > 0,
                        $"DDL did not create {entry.TableName} — SchemaGuardMap and BuildTier1Setup disagree.");

                    violations.AddRange(
                        SchemaIntegrityCheck.Compare(entry.TableName, entityCols, tableCols)
                            .Select(f => f.ToString()));
                }

                Assert.True(violations.Count == 0,
                    "SCHEMA DRIFT between entity models and the TIER-1 DDL:\n" + string.Join("\n", violations));
            }
        }

        [Fact]
        public void GuardMap_covers_exactly_the_seven_entity_backed_tables()
        {
            Assert.Equal(7, SchemaGuardMap.Entries.Count);
            Assert.Equal(7, SchemaGuardMap.Entries.Select(e => e.TableName).Distinct().Count());
            Assert.All(SchemaGuardMap.Entries, e => Assert.StartsWith("_SYS_", e.TableName));
            // The operational tables must never be in the drop list.
            var dropList = SchemaGuardMap.Entries.Select(e => e.TableName).ToList();
            Assert.DoesNotContain("_SYS_SYNC_STATE", dropList);
            // The Regions tab (#854) is cached like the ribbon controls, so a schema change rebuilds it too.
            Assert.Contains(SchemaGuardMap.Entries,
                e => e.EntityType == typeof(RegionEntity) && e.TableName == "_SYS_REGIONS");
        }

        // ─────────────────────────────────────────────────────────────
        // The SQLite property the atomic rebuild (P0.3) relies on:
        // DROP + CREATE + state update inside a transaction fully revert on rollback.
        // ─────────────────────────────────────────────────────────────

        [Fact]
        public void Transactional_DDL_rollback_restores_previous_schema_and_state()
        {
            using (var conn = new SqliteConnection("Data Source=:memory:"))
            {
                conn.Open();
                Exec(conn, "CREATE TABLE T (OLD_COL TEXT); CREATE TABLE STATE (HASH TEXT);" +
                           "INSERT INTO STATE (HASH) VALUES ('old-hash');");

                using (var tx = conn.BeginTransaction())
                {
                    Exec(conn, "DROP TABLE T; CREATE TABLE T (NEW_COL TEXT);" +
                               "UPDATE STATE SET HASH = 'new-hash';", tx);
                    tx.Rollback();   // simulated crash mid-rebuild
                }

                Assert.Contains("OLD_COL", TableColumns(conn, "T"));       // old schema restored
                Assert.DoesNotContain("NEW_COL", TableColumns(conn, "T"));
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = "SELECT HASH FROM STATE;";
                    Assert.Equal("old-hash", (string)cmd.ExecuteScalar()); // old fingerprint restored
                }
            }
        }

        [Fact]
        public void Transactional_DDL_commit_applies_new_schema_and_state()
        {
            using (var conn = new SqliteConnection("Data Source=:memory:"))
            {
                conn.Open();
                Exec(conn, "CREATE TABLE T (OLD_COL TEXT); CREATE TABLE STATE (HASH TEXT);" +
                           "INSERT INTO STATE (HASH) VALUES ('old-hash');");

                using (var tx = conn.BeginTransaction())
                {
                    Exec(conn, "DROP TABLE T; CREATE TABLE T (NEW_COL TEXT);" +
                               "UPDATE STATE SET HASH = 'new-hash';", tx);
                    tx.Commit();
                }

                Assert.Contains("NEW_COL", TableColumns(conn, "T"));
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = "SELECT HASH FROM STATE;";
                    Assert.Equal("new-hash", (string)cmd.ExecuteScalar());
                }
            }
        }

        private static void Exec(SqliteConnection conn, string sql, SqliteTransaction tx = null)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = sql;
                if (tx != null) cmd.Transaction = tx;
                cmd.ExecuteNonQuery();
            }
        }
    }
}
