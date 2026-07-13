using System;
using System.Collections.Generic;
using mbiXaddin.Infrastructure.Database;
using Xunit;

namespace mbiXaddin.SyncDb.Tests
{
    /// <summary>
    /// Phase-0 characterization only. These assertions intentionally pin today's write semantics,
    /// including unsafe behavior, so a later atomic-write change must update the baseline explicitly.
    /// </summary>
    public sealed class LocalDbManagerCharacterizationTests
    {
        private const string ItemTableDdl =
            "CREATE TABLE [ITEMS] (" +
            "[ID] INTEGER NOT NULL PRIMARY KEY, " +
            "[NAME] TEXT NOT NULL);";

        [Fact]
        public void BulkInsert_ValidRows_ReturnsCountAndPersistsRows()
        {
            using (var db = new TemporaryLocalDb())
            {
                Assert.True(db.Manager.CreateTable(ItemTableDdl));

                var rows = new[]
                {
                    Item(1, "Alpha"),
                    Item(2, "Beta"),
                    Item(3, "Gamma")
                };

                int inserted = db.Manager.BulkInsert("ITEMS", rows);

                Assert.Equal(3, inserted);
                Assert.Equal(3L, ScalarInt64(db.Manager, "SELECT COUNT(*) FROM [ITEMS];"));
                Assert.Equal("Beta", db.Manager.ExecuteScalar("SELECT [NAME] FROM [ITEMS] WHERE [ID]=2;"));
            }
        }

        [Fact]
        public void BulkInsert_WhenSecondRowFails_ReturnsZeroWithoutThrowing_AndRollsBackRows()
        {
            using (var db = new TemporaryLocalDb())
            {
                Assert.True(db.Manager.CreateTable(ItemTableDdl));

                var rows = new List<Dictionary<string, object>>
                {
                    Item(1, "Counted before failure"),
                    new Dictionary<string, object>
                    {
                        ["ID"] = 2
                        // NAME is omitted. OR REPLACE cannot satisfy the NOT NULL column and throws.
                    }
                };

                int reported = -1;
                Exception escaped = Record.Exception(
                    () => reported = db.Manager.BulkInsert("ITEMS", rows, replaceOnConflict: true));

                // Fixed (#7): the legacy int BulkInsert still swallows for best-effort callers (logging),
                // but now returns 0 on failure — never a misleading partial count. Callers needing
                // all-or-nothing use ApplySourceWrite (see LocalDbManagerAtomicWriteTests) for an
                // explicit WriteOutcome. Rows are still fully rolled back.
                Assert.Null(escaped);
                Assert.Equal(0, reported);
                Assert.Equal(0L, ScalarInt64(db.Manager, "SELECT COUNT(*) FROM [ITEMS];"));
            }
        }

        [Fact]
        public void BulkInsert_AllDuplicates_ReturnsZero_WithoutPoisoningSuccessfulTransaction()
        {
            using (var db = new TemporaryLocalDb())
            {
                Assert.True(db.Manager.CreateTable(ItemTableDdl));
                Assert.True(db.Manager.CreateTable(
                    "CREATE TABLE [TX_PROOF] ([ID] INTEGER NOT NULL PRIMARY KEY);"));
                Assert.Equal(1, db.Manager.ExecuteNonQuery(
                    "INSERT INTO [ITEMS] ([ID], [NAME]) VALUES (1, 'Original');"));

                Assert.True(db.Manager.BeginTransaction());
                int duplicateCount = db.Manager.BulkInsert(
                    "ITEMS",
                    new[] { Item(1, "Ignored replacement") },
                    replaceOnConflict: false);
                Assert.Equal(1, db.Manager.ExecuteNonQuery(
                    "INSERT INTO [TX_PROOF] ([ID]) VALUES (1);"));
                Assert.True(db.Manager.Commit());

                // Zero is valid here: OR IGNORE skipped the duplicate and the surrounding transaction committed.
                Assert.Equal(0, duplicateCount);
                Assert.Equal(1L, ScalarInt64(db.Manager, "SELECT COUNT(*) FROM [TX_PROOF];"));
                Assert.Equal(1L, ScalarInt64(db.Manager, "SELECT COUNT(*) FROM [ITEMS];"));
                Assert.Equal("Original", db.Manager.ExecuteScalar(
                    "SELECT [NAME] FROM [ITEMS] WHERE [ID]=1;"));
            }
        }

        [Fact]
        public void BulkInsert_AllDuplicates_ReturnsZero_ButCommitsOwnTransaction()
        {
            using (var db = new TemporaryLocalDb())
            {
                Assert.True(db.Manager.CreateTable(ItemTableDdl));
                Assert.True(db.Manager.CreateTable(
                    "CREATE TABLE [INSERT_ATTEMPTS] ([ID] INTEGER NOT NULL);"));
                Assert.Equal(1, db.Manager.ExecuteNonQuery(
                    "INSERT INTO [ITEMS] ([ID], [NAME]) VALUES (1, 'Original');"));
                Assert.True(db.Manager.CreateTable(
                    "CREATE TRIGGER [ITEMS_INSERT_ATTEMPT] " +
                    "BEFORE INSERT ON [ITEMS] " +
                    "BEGIN INSERT INTO [INSERT_ATTEMPTS] ([ID]) VALUES (NEW.[ID]); END;"));

                int duplicateCount = db.Manager.BulkInsert(
                    "ITEMS",
                    new[] { Item(1, "Ignored replacement") },
                    replaceOnConflict: false);

                // The target row is ignored, but the BEFORE INSERT trigger side effect is durable.
                // That observable side effect proves BulkInsert committed its own transaction.
                Assert.Equal(0, duplicateCount);
                Assert.Equal(1L, ScalarInt64(db.Manager,
                    "SELECT COUNT(*) FROM [INSERT_ATTEMPTS];"));
                Assert.Equal("Original", db.Manager.ExecuteScalar(
                    "SELECT [NAME] FROM [ITEMS] WHERE [ID]=1;"));
            }
        }

        [Fact]
        public void SeparateWrites_CanStampNewSyncStateAfterTruncateAndFailedBulkInsert()
        {
            using (var db = new TemporaryLocalDb())
            {
                Assert.True(db.Manager.CreateTable(ItemTableDdl));
                Assert.Equal(1, db.Manager.BulkInsert("ITEMS", new[] { Item(1, "Version 10") }));
                db.Manager.SetSyncState(State("10", "hash-10", rowCount: 1));
                Assert.Equal("10", db.Manager.GetSyncState("ITEMS", "SOURCE-1").SourceVersion);

                Assert.True(db.Manager.TruncateTable("ITEMS"));

                var badRows = new[]
                {
                    new Dictionary<string, object>
                    {
                        ["ID"] = 2,
                        ["NAME"] = "Version 11",
                        ["NO_SUCH_COLUMN"] = "forces SQL preparation failure"
                    }
                };

                int reported = -1;
                Exception escaped = Record.Exception(
                    () => reported = db.Manager.BulkInsert("ITEMS", badRows));

                Assert.Null(escaped);
                Assert.Equal(0, reported);
                Assert.Equal(0L, ScalarInt64(db.Manager, "SELECT COUNT(*) FROM [ITEMS];"));

                // Current defect #6 at the primitive boundary: a caller can continue and stamp a new
                // version/hash in a separate successful transaction even though no data was written.
                db.Manager.SetSyncState(State("11", "hash-11", rowCount: 1));
                SyncStateRecord stamped = db.Manager.GetSyncState("ITEMS", "SOURCE-1");

                Assert.NotNull(stamped);
                Assert.Equal("11", stamped.SourceVersion);
                Assert.Equal("hash-11", stamped.DecisionHash);
                Assert.Equal("SYNCED", stamped.SyncStatus);
                Assert.Equal(1, stamped.RowCount);
                Assert.Equal(0L, ScalarInt64(db.Manager, "SELECT COUNT(*) FROM [ITEMS];"));
            }
        }

        [Fact]
        public void TruncateThenBulkInsert_OneSource_RemovesRowsFromOtherSource()
        {
            const string ddl =
                "CREATE TABLE [MULTI_SOURCE] (" +
                "[SOURCE_KEY] TEXT NOT NULL, " +
                "[ID] INTEGER NOT NULL, " +
                "[VALUE] TEXT NOT NULL, " +
                "PRIMARY KEY ([SOURCE_KEY], [ID]));";

            using (var db = new TemporaryLocalDb())
            {
                Assert.True(db.Manager.CreateTable(ddl));
                Assert.Equal(4, db.Manager.BulkInsert("MULTI_SOURCE", new[]
                {
                    SourceItem("A", 1, "A-1"),
                    SourceItem("A", 2, "A-2"),
                    SourceItem("B", 1, "B-1"),
                    SourceItem("B", 2, "B-2")
                }));

                Assert.True(db.Manager.TruncateTable("MULTI_SOURCE"));
                Assert.Equal(2, db.Manager.BulkInsert("MULTI_SOURCE", new[]
                {
                    SourceItem("B", 1, "B-1 changed"),
                    SourceItem("B", 3, "B-3")
                }));

                // The high-level guard prevents this sequence for multi-source ReplaceAll today;
                // this pins the low-level truncate + one-source write behavior behind defect #9.
                Assert.Equal(2L, ScalarInt64(db.Manager, "SELECT COUNT(*) FROM [MULTI_SOURCE];"));
                Assert.Equal(0L, ScalarInt64(db.Manager,
                    "SELECT COUNT(*) FROM [MULTI_SOURCE] WHERE [SOURCE_KEY]='A';"));
                Assert.Equal(2L, ScalarInt64(db.Manager,
                    "SELECT COUNT(*) FROM [MULTI_SOURCE] WHERE [SOURCE_KEY]='B';"));

                Assert.True(db.Manager.TruncateTable("MULTI_SOURCE"));
                Assert.Equal(2, db.Manager.BulkInsert("MULTI_SOURCE", new[]
                {
                    SourceItem("A", 1, "A-1 next round"),
                    SourceItem("A", 3, "A-3")
                }));

                Assert.Equal(2L, ScalarInt64(db.Manager, "SELECT COUNT(*) FROM [MULTI_SOURCE];"));
                Assert.Equal(2L, ScalarInt64(db.Manager,
                    "SELECT COUNT(*) FROM [MULTI_SOURCE] WHERE [SOURCE_KEY]='A';"));
                Assert.Equal(0L, ScalarInt64(db.Manager,
                    "SELECT COUNT(*) FROM [MULTI_SOURCE] WHERE [SOURCE_KEY]='B';"));
            }
        }

        private static Dictionary<string, object> Item(long id, string name)
        {
            return new Dictionary<string, object>
            {
                ["ID"] = id,
                ["NAME"] = name
            };
        }

        private static Dictionary<string, object> SourceItem(string sourceKey, long id, string value)
        {
            return new Dictionary<string, object>
            {
                ["SOURCE_KEY"] = sourceKey,
                ["ID"] = id,
                ["VALUE"] = value
            };
        }

        private static SyncStateRecord State(string version, string hash, int rowCount)
        {
            return new SyncStateRecord
            {
                EntityKey = "ITEMS",
                SourceKey = "SOURCE-1",
                SourceVersion = version,
                SourceActive = true,
                SyncStatus = "SYNCED",
                RowCount = rowCount,
                SyncedAt = new DateTime(2026, 7, 13, 12, 0, 0, DateTimeKind.Utc),
                DecisionHash = hash
            };
        }

        private static long ScalarInt64(LocalDbManager manager, string sql)
        {
            return Convert.ToInt64(manager.ExecuteScalar(sql));
        }
    }
}
