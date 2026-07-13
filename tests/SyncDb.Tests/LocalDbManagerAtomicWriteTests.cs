using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using mbiXaddin.Infrastructure.Database;
using Xunit;

namespace mbiXaddin.SyncDb.Tests
{
    /// <summary>
    /// Verifies the atomic ApplySourceWrite primitive — the fix for defects #6/#7 (sync state must
    /// never advance unless the data commits) plus the empty-snapshot guard, the "0 affected is not a
    /// failure" distinction, serialization under concurrency, and durability after a mid-write close.
    /// </summary>
    public sealed class LocalDbManagerAtomicWriteTests
    {
        private const string ItemsDdl =
            "CREATE TABLE [ITEMS] ([ID] INTEGER NOT NULL PRIMARY KEY, [NAME] TEXT NOT NULL);";

        [Fact]
        public void ApplySourceWrite_HappyPath_CommitsDataAndStateTogether()
        {
            using (var db = new TemporaryLocalDb())
            {
                Assert.True(db.Manager.CreateTable(ItemsDdl));

                WriteOutcome outcome = db.Manager.ApplySourceWrite(
                    "ITEMS", truncateFirst: false,
                    rows: new[] { Item(1, "Alpha"), Item(2, "Beta") },
                    replaceOnConflict: false,
                    state: State("11", "hash-11", rowCount: 2),
                    allowEmptySnapshot: false);

                Assert.True(outcome.Committed);
                Assert.Equal(2, outcome.Attempted);
                Assert.Equal(2, outcome.Affected);
                Assert.Equal(2L, Count(db, "ITEMS"));
                Assert.Equal("11", db.Manager.GetSyncState("ITEMS", "SOURCE-1").SourceVersion);
            }
        }

        [Fact]
        public void ApplySourceWrite_WhenWriteFails_RollsBackEverything_AndDoesNotStampState()
        {
            using (var db = new TemporaryLocalDb())
            {
                Assert.True(db.Manager.CreateTable(ItemsDdl));

                // Seed a committed generation: version 10, one row.
                Assert.True(db.Manager.ApplySourceWrite("ITEMS", truncateFirst: true,
                    new[] { Item(1, "Version 10") }, false, State("10", "hash-10", 1), false).Committed);

                // Attempt version 11 with a truncate first, but the write throws (unknown column).
                var badRows = new[]
                {
                    new Dictionary<string, object>
                    {
                        ["ID"] = 2,
                        ["NAME"] = "Version 11",
                        ["NO_SUCH_COLUMN"] = "forces a SQL preparation failure"
                    }
                };

                WriteOutcome outcome = db.Manager.ApplySourceWrite("ITEMS", truncateFirst: true,
                    badRows, replaceOnConflict: false, State("11", "hash-11", 1), allowEmptySnapshot: false);

                // THE FIX (#6/#7): failure is reported explicitly; the truncate + write are rolled back
                // as one unit, and the sync state is NOT advanced — the old generation survives intact.
                Assert.False(outcome.Committed);
                Assert.Equal(WriteFailureCode.WriteFailed, outcome.FailureCode);
                Assert.Equal(1L, Count(db, "ITEMS"));
                Assert.Equal("Version 10", db.Manager.ExecuteScalar("SELECT [NAME] FROM [ITEMS] WHERE [ID]=1;"));

                SyncStateRecord state = db.Manager.GetSyncState("ITEMS", "SOURCE-1");
                Assert.Equal("10", state.SourceVersion);
                Assert.Equal("hash-10", state.DecisionHash);
            }
        }

        [Fact]
        public void ApplySourceWrite_EmptySnapshot_RefusesToWipePopulatedTable()
        {
            using (var db = new TemporaryLocalDb())
            {
                Assert.True(db.Manager.CreateTable(ItemsDdl));
                Assert.True(db.Manager.ApplySourceWrite("ITEMS", true,
                    new[] { Item(1, "Keep me") }, false, State("10", "h10", 1), false).Committed);

                // A transient fetch returned zero rows with truncate=ReplaceAll → must be refused.
                WriteOutcome outcome = db.Manager.ApplySourceWrite("ITEMS", truncateFirst: true,
                    rows: new Dictionary<string, object>[0], replaceOnConflict: false,
                    state: State("11", "h11", 0), allowEmptySnapshot: false);

                Assert.False(outcome.Committed);
                Assert.Equal(WriteFailureCode.EmptySnapshotRejected, outcome.FailureCode);
                Assert.Equal(1L, Count(db, "ITEMS"));
                Assert.Equal("10", db.Manager.GetSyncState("ITEMS", "SOURCE-1").SourceVersion);
            }
        }

        [Fact]
        public void ApplySourceWrite_EmptySnapshot_WhenExplicitlyAllowed_WipesTable()
        {
            using (var db = new TemporaryLocalDb())
            {
                Assert.True(db.Manager.CreateTable(ItemsDdl));
                Assert.True(db.Manager.ApplySourceWrite("ITEMS", true,
                    new[] { Item(1, "Old") }, false, State("10", "h10", 1), false).Committed);

                WriteOutcome outcome = db.Manager.ApplySourceWrite("ITEMS", truncateFirst: true,
                    rows: new Dictionary<string, object>[0], replaceOnConflict: false,
                    state: State("11", "h11", 0), allowEmptySnapshot: true);

                Assert.True(outcome.Committed);
                Assert.Equal(0L, Count(db, "ITEMS"));
                Assert.Equal("11", db.Manager.GetSyncState("ITEMS", "SOURCE-1").SourceVersion);
            }
        }

        [Fact]
        public void ApplySourceWrite_AllDuplicates_CommitsWithZeroAffected_NotTreatedAsFailure()
        {
            using (var db = new TemporaryLocalDb())
            {
                Assert.True(db.Manager.CreateTable(ItemsDdl));
                Assert.Equal(1, db.Manager.ExecuteNonQuery("INSERT INTO [ITEMS] (ID, NAME) VALUES (1, 'Original');"));

                // OR IGNORE where the only row duplicates the PK → 0 affected but a clean commit.
                WriteOutcome outcome = db.Manager.ApplySourceWrite("ITEMS", truncateFirst: false,
                    new[] { Item(1, "Ignored replacement") }, replaceOnConflict: false,
                    State("11", "h11", 0), allowEmptySnapshot: false);

                Assert.True(outcome.Committed);
                Assert.Equal(1, outcome.Attempted);
                Assert.Equal(0, outcome.Affected);
                Assert.Equal(1, outcome.DuplicatesIgnored);
                Assert.Equal("Original", db.Manager.ExecuteScalar("SELECT [NAME] FROM [ITEMS] WHERE [ID]=1;"));
                Assert.Equal("11", db.Manager.GetSyncState("ITEMS", "SOURCE-1").SourceVersion);
            }
        }

        [Fact]
        public void ApplySourceWrite_ConcurrentWriters_AreSerialized_WithNoLostWrites()
        {
            using (var db = new TemporaryLocalDb())
            {
                Assert.True(db.Manager.CreateTable(
                    "CREATE TABLE [ACC] ([ID] INTEGER NOT NULL PRIMARY KEY, [V] TEXT NOT NULL);"));

                // Two threads write disjoint rows via the atomic primitive. The single write lock must
                // serialize them so every commit lands — no interleaving, no lost writes, no exception.
                Task a = Task.Run(() =>
                {
                    for (int i = 0; i < 50; i++)
                        db.Manager.ApplySourceWrite("ACC", false, new[] { Row(i * 2, "A") }, false, null, false);
                });
                Task b = Task.Run(() =>
                {
                    for (int i = 0; i < 50; i++)
                        db.Manager.ApplySourceWrite("ACC", false, new[] { Row(i * 2 + 1, "B") }, false, null, false);
                });
                Task.WaitAll(a, b);

                Assert.Equal(100L, Count(db, "ACC"));
            }
        }

        [Fact]
        public void Reopen_AfterConnectionClosedMidTransaction_KeepsLastCommittedGeneration()
        {
            string dbPath;
            using (var tmp = new TemporaryLocalDb())
            {
                dbPath = tmp.DatabasePath;

                // Generation 1: committed atomically.
                Assert.True(tmp.Manager.CreateTable(ItemsDdl));
                Assert.True(tmp.Manager.ApplySourceWrite("ITEMS", true,
                    new[] { Item(1, "Gen1") }, false, State("1", "h1", 1), false).Committed);

                // Simulate a crash mid-write: open a manual transaction, do an uncommitted insert, then
                // hard-close the connection. SQLite must roll the open transaction back on close.
                Assert.True(tmp.Manager.BeginTransaction());
                tmp.Manager.ExecuteNonQuery("INSERT INTO [ITEMS] (ID, NAME) VALUES (2, 'Gen2-uncommitted');");
                tmp.Manager.Dispose();

                // Reopen the SAME database file with a fresh manager: only generation 1 survives.
                using (var reopened = new LocalDbManager(new NullLogger(), dbPath))
                {
                    Assert.Equal(1L, Convert.ToInt64(reopened.ExecuteScalar("SELECT COUNT(*) FROM [ITEMS];")));
                    Assert.Equal("Gen1", reopened.ExecuteScalar("SELECT [NAME] FROM [ITEMS] WHERE [ID]=1;"));
                    Assert.Equal("1", reopened.GetSyncState("ITEMS", "SOURCE-1").SourceVersion);
                }
            }
        }

        // ── helpers ──
        private static Dictionary<string, object> Item(long id, string name)
            => new Dictionary<string, object> { ["ID"] = id, ["NAME"] = name };

        private static Dictionary<string, object> Row(long id, string v)
            => new Dictionary<string, object> { ["ID"] = id, ["V"] = v };

        private static SyncStateRecord State(string version, string hash, int rowCount)
            => new SyncStateRecord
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

        private static long Count(TemporaryLocalDb db, string table)
            => Convert.ToInt64(db.Manager.ExecuteScalar($"SELECT COUNT(*) FROM [{table}];"));
    }
}
