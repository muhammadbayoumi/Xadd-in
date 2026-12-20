using System;
using System.Collections.Generic;
using System.Linq;
using mbiXaddin.Infrastructure.Database;
using Xunit;

namespace mbiXaddin.SyncDb.Tests
{
    /// <summary>
    /// #1100 (the bug in #1085): a TIER-1 schema rebuild drops the system tables and recreates them
    /// empty. On a run where an OPTIONAL sheet's fetch failed, nothing refilled that sheet's table, so
    /// the empty table was committed. <see cref="Tier1RowCarryOver"/> takes the rows the table held
    /// before the rebuild and puts them back into the rebuilt table, inside the caller's transaction.
    ///
    /// MetadataOrchestrator cannot run here (it needs Excel and Office), so these tests drive the row
    /// logic directly on the production System.Data.SQLite provider, with table T standing in for
    /// _SYS_EXPORT_VIEWS / _SYS_RIBBON_CONTROLS / _SYS_REGIONS. "The rebuild" is the DROP + CREATE that
    /// RebuildTier1Tables performs inside PersistTier1ToSqlite's transaction.
    /// </summary>
    public sealed class Tier1RowCarryOverTests
    {
        private const string Table = "T";
        private const string OldDdl =
            "CREATE TABLE [T] (KEY TEXT PRIMARY KEY, OLD_COL TEXT, KEEP TEXT);";
        private const string RebuiltDdl =
            "CREATE TABLE [T] (KEY TEXT PRIMARY KEY, KEEP TEXT, NEW_COL TEXT DEFAULT 'd');";

        [Fact]
        public void Capture_of_a_missing_table_is_empty()
        {
            using (var db = new TemporaryLocalDb())
            {
                var rows = Tier1RowCarryOver.Capture(db.Manager, "NOPE");

                Assert.NotNull(rows);
                Assert.Empty(rows);
            }
        }

        [Fact]
        public void Capture_of_an_empty_table_is_empty()
        {
            using (var db = new TemporaryLocalDb())
            {
                CreateTable(db, OldDdl);

                Assert.Empty(Tier1RowCarryOver.Capture(db.Manager, Table));
            }
        }

        [Fact]
        public void Capture_leaves_null_cells_out()
        {
            using (var db = new TemporaryLocalDb())
            {
                Seed(db);   // ('a','o1','k1'), ('b','o2','k2'), ('c',NULL,'k3')

                var rows = Tier1RowCarryOver.Capture(db.Manager, Table);

                Assert.Equal(3, rows.Count);
                Assert.Equal(new[] { "a", "b", "c" }, rows.Select(r => (string)r["KEY"]).ToArray());

                // Row c's OLD_COL is NULL: its key is left out, not stored as DBNull or null.
                Assert.Equal("k3", (string)rows[2]["KEEP"]);
                Assert.False(rows[2].ContainsKey("OLD_COL"));

                Assert.Equal("o1", (string)rows[0]["OLD_COL"]);

                // The keys match case-insensitively.
                Assert.Equal("a", (string)rows[0]["key"]);
            }
        }

        [Fact]
        public void Capture_refuses_rows_the_read_connection_cannot_see()
        {
            using (var db = new TemporaryLocalDb())
            {
                Seed(db);

                // Make the two connections disagree. Capture reads the rows through the read connection,
                // which answers a failed read with an empty table, never a throw: read as "these are all
                // the rows", a table of 4 would be carried over as 3. The write connection's count is the
                // witness the read has to match.
                Assert.True(db.Manager.BeginTransaction());
                Assert.Equal(1, db.Manager.ExecuteNonQuery("INSERT INTO [T] (KEY, KEEP) VALUES ('d','k4');"));
                Assert.Equal(3L, Count(db));                                   // the read connection: last committed
                Assert.Equal(4L, db.Manager.CountRowsInTransaction(Table));   // the write connection: uncommitted

                var ex = Assert.Throws<InvalidOperationException>(
                    () => Tier1RowCarryOver.Capture(db.Manager, Table));

                Assert.Contains("could not read 'T'", ex.Message);
                Assert.True(db.Manager.Rollback());
            }
        }

        [Fact]
        public void Capture_refuses_a_table_the_read_connection_cannot_see()
        {
            using (var db = new TemporaryLocalDb())
            {
                // Created and not committed: the read connection answers "no such table", which on its
                // own is also what a table that does not exist answers.
                Assert.True(db.Manager.BeginTransaction());
                db.Manager.ExecuteNonQuery("CREATE TABLE [U] (KEY TEXT);");
                Assert.False(db.Manager.TableExists("U"));
                Assert.Equal(0L, db.Manager.CountRowsInTransaction("U"));

                var ex = Assert.Throws<InvalidOperationException>(
                    () => Tier1RowCarryOver.Capture(db.Manager, "U"));

                Assert.Contains("could not read 'U'", ex.Message);
                Assert.True(db.Manager.Rollback());
            }
        }

        [Fact]
        public void Restore_after_a_rebuild_puts_the_rows_back()
        {
            using (var db = new TemporaryLocalDb())
            {
                Seed(db);

                // The failed-fetch case: this run has no rows for the optional list, so the cached rows
                // are all the table will get.
                var cached = Tier1RowCarryOver.Capture(db.Manager, Table);

                Assert.True(db.Manager.BeginTransaction());
                Rebuild(db);
                Assert.Equal(3, Tier1RowCarryOver.Restore(db.Manager, Table, cached));
                Assert.True(db.Manager.Commit());

                // The rows are back. The column the rebuild removed is gone; the one it added is at its default.
                Assert.Equal(3L, Count(db));
                Assert.Equal("k1", Keep(db, "a"));
                Assert.Equal("k2", Keep(db, "b"));
                Assert.Equal("k3", Keep(db, "c"));
                Assert.Equal(3L, CountWhere(db, "[NEW_COL] = 'd'"));
                Assert.DoesNotContain("OLD_COL", db.Manager.GetTableColumnNames(Table));
            }
        }

        [Fact]
        public void Restore_into_a_missing_table_throws()
        {
            using (var db = new TemporaryLocalDb())
            {
                var one = new List<Dictionary<string, object>>
                {
                    new Dictionary<string, object> { ["KEY"] = "a" },
                };

                var ex = Assert.Throws<InvalidOperationException>(
                    () => Tier1RowCarryOver.Restore(db.Manager, "NOPE", one));

                Assert.Contains("could not read 'NOPE'", ex.Message);
            }
        }

        [Fact]
        public void In_a_transaction_the_write_connection_sees_the_rebuild()
        {
            using (var db = new TemporaryLocalDb())
            {
                Seed(db);

                Assert.True(db.Manager.BeginTransaction());
                Rebuild(db);

                Assert.Equal(0L, db.Manager.CountRowsInTransaction(Table));
                AssertColumns(new[] { "KEY", "KEEP", "NEW_COL" }, db.Manager.GetTableColumnNamesInTransaction(Table));

                // The ordinary methods read the other connection, so they still see the table as it was
                // committed: Restore could not learn from them whether the rebuild emptied it.
                Assert.Equal(3L, Count(db));
                AssertColumns(new[] { "KEY", "OLD_COL", "KEEP" }, db.Manager.GetTableColumnNames(Table));

                Assert.True(db.Manager.Rollback());
            }
        }

        [Fact]
        public void Outside_a_transaction_the_write_connection_reads_the_committed_table()
        {
            using (var db = new TemporaryLocalDb())
            {
                Seed(db);

                Assert.Equal(3L, db.Manager.CountRowsInTransaction(Table));
                AssertColumns(new[] { "KEY", "OLD_COL", "KEEP" }, db.Manager.GetTableColumnNamesInTransaction(Table));
            }
        }

        [Fact]
        public void A_missing_table_reads_as_minus_one_and_no_columns()
        {
            using (var db = new TemporaryLocalDb())
            {
                Assert.Equal(-1L, db.Manager.CountRowsInTransaction("NOPE"));
                Assert.Empty(db.Manager.GetTableColumnNamesInTransaction("NOPE"));
            }
        }

        [Fact]
        public void Restore_without_a_rebuild_writes_nothing()
        {
            using (var db = new TemporaryLocalDb())
            {
                Seed(db);
                var cached = Tier1RowCarryOver.Capture(db.Manager, Table);

                // The no-rebuild case: this run the table was never dropped, so it is the last good copy
                // and may be newer than the capture.
                Assert.Equal(1, db.Manager.ExecuteNonQuery("UPDATE [T] SET KEEP='changed' WHERE KEY='a';"));

                Assert.Equal(0, Tier1RowCarryOver.Restore(db.Manager, Table, cached));

                Assert.Equal(3L, Count(db));
                Assert.Equal("changed", Keep(db, "a"));
            }
        }

        [Fact]
        public void Restore_of_nothing_writes_nothing()
        {
            using (var db = new TemporaryLocalDb())
            {
                Seed(db);
                db.Manager.ExecuteNonQuery("DELETE FROM [T];");
                Assert.Equal(0L, Count(db));

                Assert.Equal(0, Tier1RowCarryOver.Restore(db.Manager, Table, null));
                Assert.Equal(0, Tier1RowCarryOver.Restore(
                    db.Manager, Table, new List<Dictionary<string, object>>()));

                Assert.Equal(0L, Count(db));

                // Nothing to write, so the table is not even read: one that cannot be read throws for
                // real rows (Restore_into_a_missing_table_throws) and is left alone here.
                Assert.Equal(0, Tier1RowCarryOver.Restore(db.Manager, "NOPE", null));
            }
        }

        [Fact]
        public void Restore_skips_a_row_with_no_live_column()
        {
            using (var db = new TemporaryLocalDb())
            {
                CreateTable(db, OldDdl);
                Assert.True(db.Manager.BeginTransaction());
                Rebuild(db);

                var rows = new List<Dictionary<string, object>>
                {
                    new Dictionary<string, object> { ["OLD_COL"] = "x" },                       // only a removed column
                    new Dictionary<string, object> { ["KEY"] = "z", ["KEEP"] = "kz" },
                };

                Assert.Equal(1, Tier1RowCarryOver.Restore(db.Manager, Table, rows));
                Assert.True(db.Manager.Commit());

                Assert.Equal(1L, Count(db));
                Assert.Equal("kz", Keep(db, "z"));
            }
        }

        [Fact]
        public void Restore_with_only_removed_columns_writes_nothing()
        {
            using (var db = new TemporaryLocalDb())
            {
                Seed(db);

                // Not one row has a column the rebuilt table kept, so there is nothing to carry. The
                // rows left must be dropped, not handed on: BulkInsert skips a row with no column and
                // answers 0, which Restore reads as a table that refused the carry-over, and throws.
                Assert.True(db.Manager.BeginTransaction());
                Rebuild(db);

                var rows = new List<Dictionary<string, object>>
                {
                    new Dictionary<string, object> { ["OLD_COL"] = "x" },   // only a removed column
                    new Dictionary<string, object> { ["OLD_COL"] = "y" },   // only a removed column
                };

                Assert.Equal(0, Tier1RowCarryOver.Restore(db.Manager, Table, rows));
                Assert.True(db.Manager.Commit());

                Assert.Equal(0L, Count(db));
            }
        }

        [Fact]
        public void A_failed_restore_throws_and_the_rollback_keeps_the_old_table_and_fingerprint()
        {
            using (var db = new TemporaryLocalDb())
            {
                db.Manager.StampSchemaFingerprint("_TIER1_SCHEMA", "old", "SCHEMA_CREATED");
                Seed(db);
                var cached = Tier1RowCarryOver.Capture(db.Manager, Table);

                // The "a later sync still rebuilds" case. The rebuilt table cannot take the cached rows:
                // REQ is NOT NULL with no default, and no cached row has a value for it, so the insert
                // writes none. RebuildTier1Tables has already stamped the new fingerprint.
                Assert.True(db.Manager.BeginTransaction());
                Rebuild(db, "CREATE TABLE [T] (KEY TEXT PRIMARY KEY, KEEP TEXT, REQ TEXT NOT NULL);");
                db.Manager.StampSchemaFingerprint("_TIER1_SCHEMA", "new", "SCHEMA_REBUILT");

                var ex = Assert.Throws<InvalidOperationException>(
                    () => Tier1RowCarryOver.Restore(db.Manager, Table, cached));
                Assert.Contains("0/3", ex.Message);

                // PersistTier1ToSqlite's catch owns the rollback.
                Assert.True(db.Manager.Rollback());

                // Everything the rebuild touched is as it was. With the old fingerprint back too, the
                // next sync rebuilds again instead of believing the new schema is in place.
                AssertColumns(new[] { "KEY", "OLD_COL", "KEEP" }, db.Manager.GetTableColumnNames(Table));
                Assert.Equal(3L, Count(db));
                Assert.Equal("o2", db.Manager.ExecuteScalar("SELECT [OLD_COL] FROM [T] WHERE [KEY]='b';"));
                Assert.Equal("old", db.Manager.GetSyncState("_TIER1_SCHEMA").SchemaHash);
            }
        }

        // ── setup ──

        private static void CreateTable(TemporaryLocalDb db, string ddl)
        {
            Assert.True(db.Manager.CreateTable(ddl), $"Could not create {Table}.");
        }

        // T with ('a','o1','k1'), ('b','o2','k2'), ('c',NULL,'k3').
        private static void Seed(TemporaryLocalDb db)
        {
            CreateTable(db, OldDdl);
            db.Manager.ExecuteNonQuery(
                "INSERT INTO [T] ([KEY],[OLD_COL],[KEEP]) VALUES ('a','o1','k1');" +
                "INSERT INTO [T] ([KEY],[OLD_COL],[KEEP]) VALUES ('b','o2','k2');" +
                "INSERT INTO [T] ([KEY],[OLD_COL],[KEEP]) VALUES ('c',NULL,'k3');");
            Assert.Equal(3L, Count(db));
        }

        // What RebuildTier1Tables does to a guarded table, on the write connection inside the caller's
        // open transaction.
        private static void Rebuild(TemporaryLocalDb db, string ddl = RebuiltDdl)
        {
            db.Manager.ExecuteNonQuery("DROP TABLE IF EXISTS [T];");
            CreateTable(db, ddl);
        }

        // ── helpers ──

        private static void AssertColumns(string[] expected, HashSet<string> actual)
        {
            Assert.True(actual.SetEquals(expected),
                $"Expected exactly [{string.Join(", ", expected)}], got [{string.Join(", ", actual)}].");
        }

        private static long Count(TemporaryLocalDb db)
            => CountWhere(db, "1=1");

        private static long CountWhere(TemporaryLocalDb db, string where)
            => Convert.ToInt64(db.Manager.ExecuteScalar($"SELECT COUNT(*) FROM [{Table}] WHERE {where};"));

        private static string Keep(TemporaryLocalDb db, string key)
            => (string)db.Manager.ExecuteScalar($"SELECT [KEEP] FROM [{Table}] WHERE [KEY]='{key}';");
    }
}
