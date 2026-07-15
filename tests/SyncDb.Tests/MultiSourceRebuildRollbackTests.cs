using System;
using System.Collections.Generic;
using mbiXaddin.Infrastructure.Database;
using Xunit;

namespace mbiXaddin.SyncDb.Tests
{
    /// <summary>
    /// T2 — the multi-source atomic ReplaceAll rebuild (defect #9-full). DataIngestionService.
    /// RebuildEntityReplaceAll truncates an entity ONCE and streams EVERY eligible source's rows +
    /// sync-state stamp inside ONE <see cref="LocalDbManager.SourceWriteSession"/>: all-or-nothing, so a
    /// single source's failure keeps the previous generation completely intact (no partial union, no
    /// version advance). The orchestrator drives the session with exactly this shape —
    /// BeginSourceWrite(truncateFirst:true) → WriteBatch + StampState per source → Commit — so these
    /// tests exercise that same production session object at the atomic boundary where the guarantee
    /// actually lives, without constructing the ingestion service's 12-collaborator graph.
    ///
    /// Existing coverage (LocalDbManagerAtomicWriteTests) pins the SINGLE-source ApplySourceWrite. The
    /// gap closed here is the MULTI-source case: that source-2's mid-rebuild failure rolls back
    /// source-1's already-streamed rows AND its state stamp together.
    ///
    /// Abort paths of RebuildEntityReplaceAll and where each is pinned:
    ///   (a) a source failed to PREPARE (download/parse) → the rebuild returns before opening a session,
    ///       so no DB mutation ever happens. That branch is pure orchestration (not DB-observable) and is
    ///       covered by construction, not here.
    ///   (b) no eligible writers → returns before opening a session (also orchestration-only).
    ///   (c) a streamed WriteBatch fails         → covered by RollsBackSource1RowsAndState_WhenLaterSourceFails.
    ///   (d) Commit refused (empty snapshot etc.) → covered by EmptySnapshotAtCommit_PreservesPreviousGeneration.
    ///       transaction already active (Started=false) → covered by SecondSession_WhileOneIsActive_IsRefused.
    /// </summary>
    public sealed class MultiSourceRebuildRollbackTests
    {
        private const string Entity = "PRICES";
        private const string Ddl =
            "CREATE TABLE [PRICES] ([ID] INTEGER NOT NULL PRIMARY KEY, [VAL] TEXT NOT NULL);";

        private const string SrcA = "SRC_A";
        private const string SrcB = "SRC_B";

        [Fact]
        public void MultiSourceRebuild_HappyPath_ReplacesAllRowsAndStampsEveryStateInOneGeneration()
        {
            using (var db = new TemporaryLocalDb())
            {
                SeedGeneration0(db);   // rows {1,2 (A0), 10 (B0)}, states A=v0 / B=v0

                // Rebuild: truncate once, both sources rewrite, both states stamped, then commit.
                using (var session = db.Manager.BeginSourceWrite(Entity, truncateFirst: true, replaceOnConflict: false))
                {
                    Assert.True(session.Started);

                    Assert.True(session.WriteBatch(new[] { Row(1, "A1") }));
                    session.StampState(State(SrcA, "v1", rowCount: 1));

                    Assert.True(session.WriteBatch(new[] { Row(10, "B1"), Row(11, "B1") }));
                    session.StampState(State(SrcB, "v1", rowCount: 2));

                    Assert.True(session.Commit(allowEmptySnapshot: false).Committed);
                }

                // Old generation is gone (row 2 = A0 was truncated); only the new union remains.
                Assert.Equal(3L, Count(db));
                Assert.Equal("A1", Val(db, 1));
                Assert.Equal("B1", Val(db, 10));
                Assert.Equal(0L, CountWhere(db, "[ID] = 2"));

                Assert.Equal("v1", db.Manager.GetSyncState(Entity, SrcA).SourceVersion);
                Assert.Equal("v1", db.Manager.GetSyncState(Entity, SrcB).SourceVersion);
            }
        }

        [Fact]
        public void RollsBackSource1RowsAndState_WhenLaterSourceFails()
        {
            using (var db = new TemporaryLocalDb())
            {
                SeedGeneration0(db);   // rows {1,2 (A0), 10 (B0)}, states A=v0 / B=v0

                // The rebuild truncates, streams source A (rows + state stamp) successfully, then source B's
                // batch throws. RebuildEntityReplaceAll does NOT commit and lets the session Dispose roll back.
                using (var session = db.Manager.BeginSourceWrite(Entity, truncateFirst: true, replaceOnConflict: false))
                {
                    Assert.True(session.Started);

                    // Source A: rows + state stamped INSIDE the transaction (would advance to v1 on commit).
                    Assert.True(session.WriteBatch(new[] { Row(1, "A1"), Row(2, "A1") }));
                    session.StampState(State(SrcA, "v1", rowCount: 2));

                    // Source B: a bad column forces the prepared write to fail → WriteBatch returns false.
                    Assert.False(session.WriteBatch(new[] { BadRow(10) }));

                    // Production aborts here (FinishAbortedRebuild): no Commit — Dispose rolls the whole
                    // transaction back.
                }

                // The ENTIRE previous generation survives — including source A's rows, which had already
                // been streamed and state-stamped in the same transaction. No partial union is left behind.
                Assert.Equal(3L, Count(db));
                Assert.Equal("A0", Val(db, 1));
                Assert.Equal("A0", Val(db, 2));
                Assert.Equal("B0", Val(db, 10));

                // Critically, NEITHER source's version advanced — source A's stamp rolled back with the rows.
                Assert.Equal("v0", db.Manager.GetSyncState(Entity, SrcA).SourceVersion);
                Assert.Equal("v0", db.Manager.GetSyncState(Entity, SrcB).SourceVersion);
            }
        }

        [Fact]
        public void EmptySnapshotAtCommit_PreservesPreviousGeneration()
        {
            using (var db = new TemporaryLocalDb())
            {
                SeedGeneration0(db);   // 3 rows, states A=v0 / B=v0

                // Every writer mapped zero rows this run (e.g. a transient empty fetch). The truncate already
                // wiped the table inside the transaction, but the empty-snapshot guard refuses the commit.
                using (var session = db.Manager.BeginSourceWrite(Entity, truncateFirst: true, replaceOnConflict: false))
                {
                    Assert.True(session.Started);
                    session.StampState(State(SrcA, "v1", rowCount: 0));

                    WriteOutcome outcome = session.Commit(allowEmptySnapshot: false);

                    Assert.False(outcome.Committed);
                    Assert.Equal(WriteFailureCode.EmptySnapshotRejected, outcome.FailureCode);
                }

                // Rolled back: the populated previous generation and its states are untouched.
                Assert.Equal(3L, Count(db));
                Assert.Equal("A0", Val(db, 1));
                Assert.Equal("v0", db.Manager.GetSyncState(Entity, SrcA).SourceVersion);
                Assert.Equal("v0", db.Manager.GetSyncState(Entity, SrcB).SourceVersion);
            }
        }

        [Fact]
        public void SecondSession_WhileOneIsActive_IsRefused_AndFirstSessionIsUnaffected()
        {
            using (var db = new TemporaryLocalDb())
            {
                Assert.True(db.Manager.CreateTable(Ddl));

                // A write session holds the manager's single transaction for its whole lifetime. A second
                // BeginSourceWrite while the first is open must refuse (Started=false) rather than corrupt
                // the in-flight transaction — this is the "transaction conflict" abort path the rebuild
                // guards with `if (!session.Started)`.
                using (var first = db.Manager.BeginSourceWrite(Entity, truncateFirst: false, replaceOnConflict: false))
                {
                    Assert.True(first.Started);

                    using (var second = db.Manager.BeginSourceWrite(Entity, truncateFirst: false, replaceOnConflict: false))
                    {
                        Assert.False(second.Started);
                    }

                    // The first session is still fully usable after the refused second one.
                    Assert.True(first.WriteBatch(new[] { Row(99, "live") }));
                    Assert.True(first.Commit(allowEmptySnapshot: false).Committed);
                }

                Assert.Equal(1L, Count(db));
                Assert.Equal("live", Val(db, 99));
            }
        }

        // ── seed ──

        // Establishes a committed "generation 0": the entity table with rows from two sources and a SYNCED
        // state for each, all landed atomically through the same session shape the rebuild uses.
        private static void SeedGeneration0(TemporaryLocalDb db)
        {
            Assert.True(db.Manager.CreateTable(Ddl));

            using (var session = db.Manager.BeginSourceWrite(Entity, truncateFirst: false, replaceOnConflict: false))
            {
                Assert.True(session.Started);
                Assert.True(session.WriteBatch(new[] { Row(1, "A0"), Row(2, "A0") }));
                session.StampState(State(SrcA, "v0", rowCount: 2));
                Assert.True(session.WriteBatch(new[] { Row(10, "B0") }));
                session.StampState(State(SrcB, "v0", rowCount: 1));
                Assert.True(session.Commit(allowEmptySnapshot: false).Committed);
            }

            Assert.Equal(3L, Count(db));
        }

        // ── helpers ──

        private static Dictionary<string, object> Row(long id, string val)
            => new Dictionary<string, object> { ["ID"] = id, ["VAL"] = val };

        // An unknown column makes the prepared INSERT fail, so WriteBatch returns false — the same
        // observable outcome as a real streamed-write failure mid-rebuild.
        private static Dictionary<string, object> BadRow(long id)
            => new Dictionary<string, object> { ["ID"] = id, ["VAL"] = "x", ["NO_SUCH_COLUMN"] = "boom" };

        private static SyncStateRecord State(string source, string version, int rowCount)
            => new SyncStateRecord
            {
                EntityKey = Entity,
                SourceKey = source,
                SourceVersion = version,
                SourceActive = true,
                SyncStatus = "SYNCED",
                RowCount = rowCount,
                SyncedAt = new DateTime(2026, 7, 15, 12, 0, 0, DateTimeKind.Utc),
                DecisionHash = "hash-" + source + "-" + version
            };

        private static long Count(TemporaryLocalDb db)
            => Convert.ToInt64(db.Manager.ExecuteScalar($"SELECT COUNT(*) FROM [{Entity}];"));

        private static long CountWhere(TemporaryLocalDb db, string where)
            => Convert.ToInt64(db.Manager.ExecuteScalar($"SELECT COUNT(*) FROM [{Entity}] WHERE {where};"));

        private static string Val(TemporaryLocalDb db, long id)
            => (string)db.Manager.ExecuteScalar($"SELECT [VAL] FROM [{Entity}] WHERE [ID]={id};");
    }
}
