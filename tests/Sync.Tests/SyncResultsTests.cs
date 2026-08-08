using System.Linq;
using Xunit;
using mbiXaddin.Infrastructure.Services;

namespace Sync.Tests
{
    /// <summary>
    /// Verifies the pure aggregation + formatting in the SyncManager result types extracted by #10. These
    /// computed rollups (Passed/Failed/Sources*, AllDone, ToStatusBarString) previously had no coverage.
    /// </summary>
    public class SyncResultsTests
    {
        private static EntitySyncResult Ent(string key, bool success = true, bool skipped = false,
            bool teaser = false, int synced = 0, int failed = 0, int unchanged = 0, int blocked = 0,
            int notDue = 0, int deferred = 0, int total = 0)
            => new EntitySyncResult
            {
                EntityKey = key, Success = success, Skipped = skipped, IsTeaser = teaser,
                SourcesSynced = synced, SourcesFailed = failed, SourcesUnchanged = unchanged,
                SourcesBlocked = blocked, SourcesNotDue = notDue, SourcesDeferred = deferred,
                SourcesTotal = total
            };

        [Fact]
        public void SyncReport_AggregatesEntityAndSourceCounts()
        {
            var rep = new SyncReport();
            rep.Add(Ent("A", success: true, synced: 2, total: 2));
            rep.Add(Ent("B", success: false, failed: 1, total: 1));
            rep.Add(Ent("C", skipped: true, unchanged: 1, total: 1));
            rep.Add(Ent("D", teaser: true, blocked: 1, total: 1));

            Assert.Equal(4, rep.TotalEntities);
            Assert.Equal(1, rep.Passed);     // A
            Assert.Equal(1, rep.Failed);     // B
            Assert.Equal(1, rep.Skipped);    // C
            Assert.Equal(1, rep.Teasers);    // D
            Assert.Equal(5, rep.TotalSources);
            Assert.Equal(2, rep.SourcesSynced);
            Assert.Equal(1, rep.SourcesFailed);
            Assert.Equal(1, rep.SourcesUnchanged);
            Assert.Equal(1, rep.SourcesBlocked);
        }

        [Fact]
        public void SyncReport_AllDone_TrueOnlyWhenNoFailures()
        {
            var ok = new SyncReport();
            ok.Add(Ent("A", success: true, synced: 1, total: 1));
            Assert.True(ok.AllDone);

            var bad = new SyncReport();
            bad.Add(Ent("B", success: false, failed: 1, total: 1));
            Assert.False(bad.AllDone);          // entity failed
            Assert.False(bad.IsAborted);        // no FailReason set
        }

        [Fact]
        public void SyncReport_IsAborted_WhenFailReasonSet()
        {
            var rep = new SyncReport { FailReason = "Another sync in progress." };
            Assert.True(rep.IsAborted);
        }

        [Fact]
        public void SyncReport_StatusBar_ListsCountsAndDegradedMode()
        {
            var rep = new SyncReport { LicenseUnverified = true };
            rep.Add(Ent("A", success: true, synced: 3, total: 3));
            rep.Add(Ent("B", skipped: true, unchanged: 2, total: 2));

            var s = rep.ToStatusBarString();
            Assert.Contains("license unverified", s);
            Assert.Contains("3 synced", s);
            Assert.Contains("2 unchanged", s);
            Assert.DoesNotContain(" | " + " | ", s);        // no doubled separators
            Assert.False(s.TrimEnd().EndsWith("|"));         // trailing separator trimmed
        }

        [Fact]
        public void SyncReport_StatusBar_NothingToSync_WhenEmpty()
            => Assert.Equal("Nothing to sync", new SyncReport().ToStatusBarString());

        // ── Withheld run: the licence tier was unknown, so nothing was ingested ──

        [Fact]
        public void SyncReport_StatusBar_WithheldLeads_AndDoesNotAlsoSayUnverified()
        {
            // A withheld run is unverified BY DEFINITION, so both flags are set together. If the chain
            // were two appends instead of an else-if, the bar would read
            // "held — licence not confirmed | cached — license unverified | ..." — two explanations for
            // one fact, the weaker one contradicting the stronger.
            var rep = new SyncReport { SyncWithheld = true, LicenseUnverified = true };

            var s = rep.ToStatusBarString();
            Assert.StartsWith("held", s);
            Assert.DoesNotContain("license unverified", s);
        }

        [Fact]
        public void SyncReport_StatusBar_WithheldOutranksGrace()
        {
            // Defensive: these two should never co-occur (grace IS a known tier and therefore ingests),
            // but if they ever did, "we synced nothing" outranks "we synced on a cached entitlement".
            var rep = new SyncReport { SyncWithheld = true, LicenseCachedGrace = true };

            var s = rep.ToStatusBarString();
            Assert.StartsWith("held", s);
            Assert.DoesNotContain("grace", s);
        }

        [Fact]
        public void SyncReport_StatusBar_GraceRunIsNotReportedAsWithheld()
        {
            // The owner's ruling, guarded from the other side: a signed offline proof DOES ingest, so it
            // must never print the withheld prefix.
            var rep = new SyncReport { LicenseCachedGrace = true, LicenseUnverified = true };
            rep.Add(Ent("A", success: true, synced: 1, total: 1));

            var s = rep.ToStatusBarString();
            Assert.DoesNotContain("held", s);
            Assert.Contains("grace", s);
            Assert.Contains("1 synced", s);
        }

        [Fact]
        public void SyncReport_WithheldFlag_DefaultsToFalse()
            => Assert.False(new SyncReport().SyncWithheld);

        [Theory]
        [InlineData(false, false, false, "[FAIL]")]
        [InlineData(true, false, true, "[TEASER]")]
        [InlineData(true, true, false, "[SKIP]")]
        [InlineData(true, false, false, "[OK]")]
        public void EntitySyncResult_ToString_BranchesByState(bool success, bool skipped, bool teaser, string tag)
        {
            var e = Ent("X", success: success, skipped: skipped, teaser: teaser);
            Assert.StartsWith(tag, e.ToString());
        }
    }
}
