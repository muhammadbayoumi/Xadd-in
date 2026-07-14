using System;
using System.Collections.Generic;
using mbiXaddin.Infrastructure.Database;
using Xunit;

namespace mbiXaddin.SyncDb.Tests
{
    /// <summary>
    /// Verifies the streaming write session (defect #13): a source is inserted in bounded batches within
    /// ONE transaction, and the all-or-nothing #6/#7 guarantee spans EVERY batch — a failed batch or an
    /// un-committed session rolls the whole thing back, and the empty-snapshot guard is enforced at commit.
    /// This is the fault-injection net for the batched write path (data-safety rule).
    /// </summary>
    public sealed class LocalDbManagerStreamingWriteTests
    {
        private const string Ddl =
            "CREATE TABLE [ITEMS] ([ID] INTEGER NOT NULL PRIMARY KEY, [NAME] TEXT NOT NULL);";

        [Fact]
        public void MultipleBatches_CommitAllRowsAndStampStateOnce()
        {
            using (var db = new TemporaryLocalDb())
            {
                Assert.True(db.Manager.CreateTable(Ddl));

                WriteOutcome outcome;
                using (var s = db.Manager.BeginSourceWrite("ITEMS", truncateFirst: false, replaceOnConflict: false))
                {
                    Assert.True(s.Started);
                    Assert.True(s.WriteBatch(new[] { Item(1, "a"), Item(2, "b") }));
                    Assert.True(s.WriteBatch(new[] { Item(3, "c") }));
                    Assert.True(s.WriteBatch(new[] { Item(4, "d"), Item(5, "e") }));
                    outcome = s.Commit(State("11", "h11", 5), allowEmptySnapshot: false);
                }

                Assert.True(outcome.Committed);
                Assert.Equal(5, outcome.Attempted);
                Assert.Equal(5L, Count(db, "ITEMS"));
                Assert.Equal("11", db.Manager.GetSyncState("ITEMS", "SOURCE-1").SourceVersion);
            }
        }

        [Fact]
        public void BatchFailureMidStream_RollsBackEverything_StateUnchanged()
        {
            using (var db = new TemporaryLocalDb())
            {
                Assert.True(db.Manager.CreateTable(Ddl));
                Assert.True(db.Manager.ApplySourceWrite("ITEMS", true,
                    new[] { Item(1, "gen10") }, false, State("10", "h10", 1), false).Committed);

                using (var s = db.Manager.BeginSourceWrite("ITEMS", truncateFirst: true, replaceOnConflict: false))
                {
                    Assert.True(s.Started);
                    Assert.True(s.WriteBatch(new[] { Item(2, "new-a") }));

                    // Second batch references an unknown column → BulkInsertCore throws → WriteBatch false.
                    bool ok = s.WriteBatch(new[]
                    {
                        new Dictionary<string, object> { ["ID"] = 3, ["NAME"] = "new-b", ["NOPE"] = "boom" }
                    });
                    Assert.False(ok);
                    // A failed batch means the caller must NOT commit; Dispose rolls the whole tx back.
                }

                Assert.Equal(1L, Count(db, "ITEMS"));
                Assert.Equal("gen10", db.Manager.ExecuteScalar("SELECT [NAME] FROM [ITEMS] WHERE [ID]=1;"));
                Assert.Equal("10", db.Manager.GetSyncState("ITEMS", "SOURCE-1").SourceVersion);
            }
        }

        [Fact]
        public void EmptySnapshotAtCommit_TruncateWithZeroRows_RollsBack()
        {
            using (var db = new TemporaryLocalDb())
            {
                Assert.True(db.Manager.CreateTable(Ddl));
                Assert.True(db.Manager.ApplySourceWrite("ITEMS", true,
                    new[] { Item(1, "keep") }, false, State("10", "h10", 1), false).Committed);

                WriteOutcome outcome;
                using (var s = db.Manager.BeginSourceWrite("ITEMS", truncateFirst: true, replaceOnConflict: false))
                {
                    Assert.True(s.Started);
                    // No batches (a transient 0-row fetch) → must not wipe the populated table.
                    outcome = s.Commit(State("11", "h11", 0), allowEmptySnapshot: false);
                }

                Assert.False(outcome.Committed);
                Assert.Equal(WriteFailureCode.EmptySnapshotRejected, outcome.FailureCode);
                Assert.Equal(1L, Count(db, "ITEMS"));
                Assert.Equal("10", db.Manager.GetSyncState("ITEMS", "SOURCE-1").SourceVersion);
            }
        }

        [Fact]
        public void TruncateThenBatches_ReplacesData()
        {
            using (var db = new TemporaryLocalDb())
            {
                Assert.True(db.Manager.CreateTable(Ddl));
                Assert.True(db.Manager.ApplySourceWrite("ITEMS", true,
                    new[] { Item(1, "old") }, false, State("10", "h10", 1), false).Committed);

                using (var s = db.Manager.BeginSourceWrite("ITEMS", truncateFirst: true, replaceOnConflict: false))
                {
                    Assert.True(s.WriteBatch(new[] { Item(2, "new1"), Item(3, "new2") }));
                    Assert.True(s.Commit(State("11", "h11", 2), false).Committed);
                }

                Assert.Equal(2L, Count(db, "ITEMS"));
                Assert.Null(db.Manager.ExecuteScalar("SELECT [NAME] FROM [ITEMS] WHERE [ID]=1;"));
            }
        }

        [Fact]
        public void AbandonedWithoutCommit_RollsBack()
        {
            using (var db = new TemporaryLocalDb())
            {
                Assert.True(db.Manager.CreateTable(Ddl));

                using (var s = db.Manager.BeginSourceWrite("ITEMS", truncateFirst: false, replaceOnConflict: false))
                {
                    Assert.True(s.WriteBatch(new[] { Item(1, "uncommitted") }));
                    // Leaves scope WITHOUT Commit → Dispose rolls back.
                }

                Assert.Equal(0L, Count(db, "ITEMS"));
                Assert.Null(db.Manager.GetSyncState("ITEMS", "SOURCE-1"));
            }
        }

        [Fact]
        public void SecondSessionWhileOneIsOpen_DoesNotStart()
        {
            using (var db = new TemporaryLocalDb())
            {
                Assert.True(db.Manager.CreateTable(Ddl));

                using (var s1 = db.Manager.BeginSourceWrite("ITEMS", false, false))
                {
                    Assert.True(s1.Started);
                    using (var s2 = db.Manager.BeginSourceWrite("ITEMS", false, false))
                        Assert.False(s2.Started);   // a transaction is already active

                    Assert.True(s1.WriteBatch(new[] { Item(1, "a") }));
                    Assert.True(s1.Commit(State("11", "h11", 1), false).Committed);
                }

                Assert.Equal(1L, Count(db, "ITEMS"));
            }
        }

        // ── Multi-source atomic entity rebuild (defect #9-full) ──

        [Fact]
        public void EntityRebuild_TwoSources_OneTransaction_AllRowsAndStates()
        {
            using (var db = new TemporaryLocalDb())
            {
                Assert.True(db.Manager.CreateTable(Ddl));

                WriteOutcome outcome;
                using (var s = db.Manager.BeginSourceWrite("ITEMS", truncateFirst: true, replaceOnConflict: false))
                {
                    Assert.True(s.Started);
                    Assert.True(s.WriteBatch(new[] { Item(1, "A1"), Item(2, "A2") }));
                    s.StampState(StateFor("SRC_A", "a1", 2));
                    Assert.True(s.WriteBatch(new[] { Item(3, "B1") }));
                    s.StampState(StateFor("SRC_B", "b1", 1));
                    outcome = s.Commit(allowEmptySnapshot: false);
                }

                Assert.True(outcome.Committed);
                Assert.Equal(3L, Count(db, "ITEMS"));
                Assert.Equal("a1", db.Manager.GetSyncState("ITEMS", "SRC_A").SourceVersion);
                Assert.Equal("b1", db.Manager.GetSyncState("ITEMS", "SRC_B").SourceVersion);
            }
        }

        [Fact]
        public void EntityRebuild_SecondSourceFails_RollsBackWholeRebuild()
        {
            using (var db = new TemporaryLocalDb())
            {
                Assert.True(db.Manager.CreateTable(Ddl));
                // Seed a prior generation with both sources' states.
                using (var seed = db.Manager.BeginSourceWrite("ITEMS", true, false))
                {
                    Assert.True(seed.WriteBatch(new[] { Item(1, "old-A"), Item(2, "old-B") }));
                    seed.StampState(StateFor("SRC_A", "a0", 1));
                    seed.StampState(StateFor("SRC_B", "b0", 1));
                    Assert.True(seed.Commit(false).Committed);
                }

                using (var s = db.Manager.BeginSourceWrite("ITEMS", truncateFirst: true, replaceOnConflict: false))
                {
                    Assert.True(s.WriteBatch(new[] { Item(3, "new-A") }));
                    s.StampState(StateFor("SRC_A", "a1", 1));
                    // Source B's batch references an unknown column → fails.
                    Assert.False(s.WriteBatch(new[]
                    {
                        new Dictionary<string, object> { ["ID"] = 4, ["NAME"] = "new-B", ["NOPE"] = "boom" }
                    }));
                    // A failed batch → the caller must not commit; Dispose rolls the WHOLE rebuild back.
                }

                // The entire previous generation survives — no partial union.
                Assert.Equal(2L, Count(db, "ITEMS"));
                Assert.Equal("old-A", db.Manager.ExecuteScalar("SELECT [NAME] FROM [ITEMS] WHERE [ID]=1;"));
                Assert.Equal("a0", db.Manager.GetSyncState("ITEMS", "SRC_A").SourceVersion);
                Assert.Equal("b0", db.Manager.GetSyncState("ITEMS", "SRC_B").SourceVersion);
            }
        }

        // ── helpers ──
        private static Dictionary<string, object> Item(long id, string name)
            => new Dictionary<string, object> { ["ID"] = id, ["NAME"] = name };

        private static SyncStateRecord StateFor(string sourceKey, string version, int rowCount)
            => new SyncStateRecord
            {
                EntityKey = "ITEMS",
                SourceKey = sourceKey,
                SourceVersion = version,
                SourceActive = true,
                SyncStatus = "SYNCED",
                RowCount = rowCount,
                SyncedAt = new DateTime(2026, 7, 14, 12, 0, 0, DateTimeKind.Utc),
                DecisionHash = version
            };

        private static SyncStateRecord State(string version, string hash, int rowCount)
            => new SyncStateRecord
            {
                EntityKey = "ITEMS",
                SourceKey = "SOURCE-1",
                SourceVersion = version,
                SourceActive = true,
                SyncStatus = "SYNCED",
                RowCount = rowCount,
                SyncedAt = new DateTime(2026, 7, 14, 12, 0, 0, DateTimeKind.Utc),
                DecisionHash = hash
            };

        private static long Count(TemporaryLocalDb db, string table)
            => Convert.ToInt64(db.Manager.ExecuteScalar($"SELECT COUNT(*) FROM [{table}];"));
    }
}
