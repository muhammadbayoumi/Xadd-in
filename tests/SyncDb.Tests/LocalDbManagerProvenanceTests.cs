using System;
using System.Data.SQLite;
using mbiXaddin.Infrastructure.Database;
using Xunit;

namespace mbiXaddin.SyncDb.Tests
{
    /// <summary>
    /// Characterizes the row-provenance primitives (defect #8): the additive _SRC column migration and
    /// the targeted delete of a removed source's rows. The invariant under test — deletion removes ONLY
    /// rows a given source wrote; rows from OTHER sources, and NULL/legacy un-attributed rows, are always
    /// preserved. This is the fault-injection net for a DESTRUCTIVE delete path (data-safety rule).
    /// </summary>
    public sealed class LocalDbManagerProvenanceTests
    {
        private const string Ddl =
            "CREATE TABLE [PRICES] ([ID] INTEGER NOT NULL PRIMARY KEY, [VAL] TEXT NOT NULL);";

        [Fact]
        public void EnsureProvenanceColumn_AddsColumn_AndIsIdempotent()
        {
            using (var db = new TemporaryLocalDb())
            {
                Assert.True(db.Manager.CreateTable(Ddl));
                Assert.DoesNotContain(LocalDbManager.ProvenanceColumn, db.Manager.GetTableColumnNames("PRICES"));

                db.Manager.EnsureProvenanceColumn("PRICES");
                Assert.Contains(LocalDbManager.ProvenanceColumn, db.Manager.GetTableColumnNames("PRICES"));

                // Second call must not throw or duplicate the column.
                db.Manager.EnsureProvenanceColumn("PRICES");
                Assert.Contains(LocalDbManager.ProvenanceColumn, db.Manager.GetTableColumnNames("PRICES"));
            }
        }

        [Fact]
        public void EnsureProvenanceColumn_AbsentTable_NoOp()
        {
            using (var db = new TemporaryLocalDb())
            {
                db.Manager.EnsureProvenanceColumn("NO_SUCH_TABLE");   // must not throw
                Assert.Empty(db.Manager.GetTableColumnNames("NO_SUCH_TABLE"));
            }
        }

        [Fact]
        public void DeleteRowsForSource_DeletesOnlyThatSource_PreservesOthersAndNull()
        {
            using (var db = new TemporaryLocalDb())
            {
                Assert.True(db.Manager.CreateTable(Ddl));
                db.Manager.EnsureProvenanceColumn("PRICES");

                Insert(db, 1, "A-1", "SRC_A");
                Insert(db, 2, "A-2", "SRC_A");
                Insert(db, 3, "B-1", "SRC_B");
                Insert(db, 4, "legacy", null);   // pre-migration, un-attributed

                int deleted = db.Manager.DeleteRowsForSource("PRICES", "SRC_A");

                Assert.Equal(2, deleted);
                Assert.Equal(2L, Count(db, "PRICES"));
                Assert.Equal(0L, CountWhere(db, "[_SRC] = 'SRC_A'"));
                Assert.Equal(1L, CountWhere(db, "[_SRC] = 'SRC_B'"));   // other source untouched
                Assert.Equal(1L, CountWhere(db, "[_SRC] IS NULL"));      // legacy row never touched
            }
        }

        [Fact]
        public void DeleteRowsForSource_NoProvenanceColumn_ReturnsZero_NoThrow()
        {
            using (var db = new TemporaryLocalDb())
            {
                Assert.True(db.Manager.CreateTable(Ddl));   // table has no _SRC column
                db.Manager.ExecuteNonQuery("INSERT INTO [PRICES] ([ID],[VAL]) VALUES (1,'x');");

                Assert.Equal(0, db.Manager.DeleteRowsForSource("PRICES", "SRC_A"));
                Assert.Equal(1L, Count(db, "PRICES"));   // untouched
            }
        }

        [Fact]
        public void DeleteRowsForSource_AbsentTableOrBlankKey_ReturnsZero()
        {
            using (var db = new TemporaryLocalDb())
            {
                Assert.Equal(0, db.Manager.DeleteRowsForSource("NO_SUCH_TABLE", "SRC_A"));

                Assert.True(db.Manager.CreateTable(Ddl));
                db.Manager.EnsureProvenanceColumn("PRICES");
                Assert.Equal(0, db.Manager.DeleteRowsForSource("PRICES", ""));
                Assert.Equal(0, db.Manager.DeleteRowsForSource("PRICES", null));
            }
        }

        // ── helpers ──
        private static void Insert(TemporaryLocalDb db, long id, string val, string src)
        {
            // Parameterized so a NULL provenance is stored as SQL NULL, not the empty string.
            db.Manager.ExecuteNonQuery(
                "INSERT INTO [PRICES] ([ID],[VAL],[_SRC]) VALUES (@id,@val,@src);",
                new SQLiteParameter("@id", id),
                new SQLiteParameter("@val", val),
                new SQLiteParameter("@src", (object)src ?? DBNull.Value));
        }

        private static long Count(TemporaryLocalDb db, string table)
            => Convert.ToInt64(db.Manager.ExecuteScalar($"SELECT COUNT(*) FROM [{table}];"));

        private static long CountWhere(TemporaryLocalDb db, string where)
            => Convert.ToInt64(db.Manager.ExecuteScalar($"SELECT COUNT(*) FROM [PRICES] WHERE {where};"));
    }
}
