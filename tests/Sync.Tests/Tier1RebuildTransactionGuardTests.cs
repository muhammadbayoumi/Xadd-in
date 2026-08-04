using System;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// Guards the TIER-1 destructive-rebuild transaction contract, which no test can reach at runtime
    /// (MetadataOrchestrator carries DB/Office dependencies and is not file-linked into net8).
    ///
    /// The defect being pinned: LocalDbManager holds ONE non-reentrant transaction, and the only caller
    /// that enables the destructive rebuild — PersistTier1ToSqlite — opens a transaction before calling
    /// EnsureTier1Tables. RebuildTier1Tables then demanded a transaction of its own, so BeginTransaction
    /// returned false and the rebuild threw EVERY time. The offline path defers by design and the online
    /// path threw, which means the schema migration could never run at all: the fingerprint was never
    /// advanced and the same drift warning reappeared on every startup. The whole 1041-test suite was
    /// green throughout; the bug surfaced only as a user-reported exception.
    /// </summary>
    public class Tier1RebuildTransactionGuardTests
    {
        private static string Source() => SourceTextGuard.ReadScrubbed(
            "mbiXaddin", "Infrastructure", "Services", "Sync", "Metadata", "MetadataOrchestrator.Tier1Schema.cs");

        [Fact]
        public void DestructiveRebuild_IsOnlyRequestedFromInsideTheCallerTransaction()
        {
            var calls = SourceTextGuard.CallArguments(Source(), "EnsureTier1Tables(");

            int destructive = 0;
            foreach (string args in calls)
            {
                string dense = SourceTextGuard.Dense(args);
                if (dense.IndexOf("allowDestructiveRebuild:true", StringComparison.Ordinal) < 0) continue;

                destructive++;
                Assert.True(dense.IndexOf("insideCallerTransaction:true", StringComparison.Ordinal) >= 0,
                    "A destructive TIER-1 rebuild is requested without declaring that the caller already " +
                    "owns the transaction. LocalDbManager's transaction is not reentrant, so the rebuild " +
                    $"would fail and the schema migration would silently never run. Args: <<{args.Trim()}>>");
            }

            // Not vacuous: if the destructive path is renamed or removed, this guard must fail loudly
            // rather than quietly assert nothing.
            Assert.True(destructive > 0,
                "No EnsureTier1Tables call requests a destructive rebuild any more — the migration path " +
                "this guard protects has moved or been removed. Re-point the guard deliberately.");
        }

        [Fact]
        public void Rebuild_OnlyOpensAndCommitsATransactionItOwns()
        {
            string dense = SourceTextGuard.Dense(Source());

            Assert.True(dense.IndexOf("ownTransaction&&!_db.BeginTransaction()", StringComparison.Ordinal) >= 0,
                "RebuildTier1Tables must not open a transaction unconditionally — the caller may already " +
                "own one, in which case BeginTransaction returns false and the rebuild aborts every time.");

            Assert.True(dense.IndexOf("ownTransaction&&!_db.Commit()", StringComparison.Ordinal) >= 0,
                "RebuildTier1Tables must not commit a transaction it does not own — the caller still has " +
                "rows to write after the rebuild and commits once, at the end.");

            Assert.True(dense.IndexOf("if(ownTransaction)_db.Rollback()", StringComparison.Ordinal) >= 0,
                "RebuildTier1Tables must not roll back the caller's transaction; the caller's own catch " +
                "owns that decision.");
        }

        [Fact]
        public void RebuildFailure_PropagatesWhenTheCallerOwnsTheTransaction()
        {
            string dense = SourceTextGuard.Dense(Source());

            // EnsureTier1Tables logs and swallows so a schema problem cannot block startup. That is right
            // for the standalone path and WRONG inside the caller's transaction: swallowing there let
            // PersistTier1ToSqlite carry on and COMMIT a half-migrated schema.
            Assert.True(dense.IndexOf("if(insideCallerTransaction)throw;", StringComparison.Ordinal) >= 0,
                "A TIER-1 rebuild failure must escape EnsureTier1Tables when the caller owns the " +
                "transaction, otherwise the caller commits a partially migrated schema.");
        }
    }
}
