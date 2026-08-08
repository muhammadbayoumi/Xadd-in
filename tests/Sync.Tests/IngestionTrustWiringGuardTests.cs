using System;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// Guards the WIRING of the ingestion trust gate — the half no unit test can reach.
    ///
    /// IngestionTrustPolicyTests proves the DECISION is right; this proves it is actually consulted, at
    /// both entry points, before the tier is used to select tables. SyncManager.cs carries SQLite and
    /// Office dependencies and cannot be file-linked into net8 like the pure policy classes, so the call
    /// sites are asserted against the source text. Without this, deleting either guard would leave the
    /// whole suite green while the add-in silently resumed writing the wrong table subset — which is the
    /// exact failure mode the owner's rule exists to prevent.
    ///
    /// See <see cref="SourceTextGuard"/> for the shared scanning machinery; the rejection of a hard-wired
    /// argument mirrors SkipRowsWiringGuardTests, where passing the parameter by name but pinning its
    /// value reproduced the defect while satisfying a presence check.
    /// </summary>
    public class IngestionTrustWiringGuardTests
    {
        private const string Marker = "IngestionTrustPolicy.ShouldWithholdIngestion(";

        private static string SyncManagerSource()
            => SourceTextGuard.ReadScrubbed(
                "mbiXaddin", "Infrastructure", "Services", "Sync", "SyncManager.cs");

        [Fact]
        public void TheGuardRunsBeforeTheTierSelectsWhichTablesToIngest()
        {
            string code = SyncManagerSource();

            int guard = code.IndexOf(Marker, StringComparison.Ordinal);
            int select = code.IndexOf("_registry.GetVisible(tierNow)", StringComparison.Ordinal);

            Assert.True(guard >= 0,
                "SyncManager no longer consults IngestionTrustPolicy. An unknown licence tier would " +
                "ingest at the Free safe default and stamp every row with a tier nobody confirmed.");
            Assert.True(select >= 0,
                "The GetVisible(tierNow) call this guard protects has moved or been renamed — re-point " +
                "the assertion at wherever the tier now selects the entity set.");
            Assert.True(guard < select,
                "The trust check must run BEFORE GetVisible(tierNow). Running it after would select the " +
                "wrong table subset first and only then decide it was not allowed to.");
        }

        [Fact]
        public void BothIngestionEntryPointsAreGuarded()
        {
            string code = SyncManagerSource();

            int count = 0;
            for (int i = code.IndexOf(Marker, StringComparison.Ordinal); i >= 0;
                     i = code.IndexOf(Marker, i + Marker.Length, StringComparison.Ordinal))
                count++;

            // Two: the full sync (RunFullSyncCoreAsync) and the per-entity "Update Table"
            // (RunEntitySyncCoreAsync). Guarding only the full sync leaves one click able to write the
            // very subset the rule forbids — the entity path never consulted the security kernel at all.
            Assert.True(count == 2,
                $"Expected the trust gate at BOTH ingestion entry points but found {count}. If a third " +
                "ingestion path was legitimately added, guard it too and bump this count.");
        }

        [Fact]
        public void TheGuardsArgumentComesFromTheSecurityKernel()
        {
            string dense = SourceTextGuard.Dense(SyncManagerSource());

            // Reading the live kernel is the whole point: a literal, or a value copied off
            // AddinState.LicenseCheck.Status (which several UI commands also write), would satisfy a
            // presence check while deciding on something other than the signed verdict.
            Assert.True(
                dense.IndexOf("ShouldWithholdIngestion((int)_security.Verification)", StringComparison.Ordinal) >= 0,
                "The trust gate's argument is not read from _security.Verification. The verdict must come " +
                "from the security kernel, which has exactly one writer per state.");

            foreach (string hardWired in new[] { "ShouldWithholdIngestion(0)", "ShouldWithholdIngestion(1)", "ShouldWithholdIngestion(2)" })
                Assert.True(dense.IndexOf(hardWired, StringComparison.Ordinal) < 0,
                    $"The trust gate is hard-wired ({hardWired}), which disables it while keeping the token " +
                    "a presence check would look for.");
        }

        [Fact]
        public void AWithheldRunPublishesATerminalStatus()
        {
            string dense = SourceTextGuard.Dense(SyncManagerSource());

            // SetDataSync(Running) is published at the top of the full sync. Any early return that skips
            // a terminal status leaves the Data button frozen on "Syncing Data..." AND disabled — which
            // would turn a rule meant to keep cached data usable into one that locks the user out of it.
            Assert.True(
                dense.IndexOf("SetDataSync(DataSyncStatus.Idle,null,report.ToSnapshot())", StringComparison.Ordinal) >= 0,
                "The withheld path does not publish a terminal DataSync status, so the Data button would " +
                "stay frozen on 'Syncing Data...' and disabled for the rest of the session.");

            // Succeeded would drive NotificationUi's stale-entity notice, draining the record of what the
            // user has touched on behalf of a run that ingested nothing.
            Assert.True(
                dense.IndexOf("SetDataSync(DataSyncStatus.Succeeded,null,report.ToSnapshot())", StringComparison.Ordinal) < 0,
                "A withheld run must not report Succeeded — nothing was ingested, and Succeeded fires the " +
                "stale-entity notifier for a run that changed nothing.");
        }
    }
}
