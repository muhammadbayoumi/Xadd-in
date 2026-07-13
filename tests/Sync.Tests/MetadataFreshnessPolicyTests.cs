using Xunit;
using mbiXaddin.Infrastructure.Services;

namespace Sync.Tests
{
    /// <summary>
    /// Exhaustive verification of the cache-vs-live provenance rule (defect #1). The invariant under
    /// test: the 24h SQLite TTL cache may be SERVED for reads (Origin=Cache) ONLY when it was fresh,
    /// loaded, and non-empty AND no refresh was forced. Every other combination must resolve to
    /// Origin=Live so a stale/cache registry can never be mistaken for an authoritative live fetch
    /// and drive destructive orphan cleanup (SyncManager maps Cache → MetadataOutcome.Cached, which
    /// keeps ReconciliationGate.AllowOrphanCleanup shut).
    /// </summary>
    public class MetadataFreshnessPolicyTests
    {
        // Full 2^4 truth table over (forceRefresh, cacheFresh, cacheLoaded, cacheHasUsableSources).
        // Only the single "no force + fresh + loaded + usable" row is authoritative for serving cache.
        [Theory]
        // forceRefresh = false
        [InlineData(false, false, false, false, MetadataOrigin.Live)]
        [InlineData(false, false, false, true,  MetadataOrigin.Live)]
        [InlineData(false, false, true,  false, MetadataOrigin.Live)]
        [InlineData(false, false, true,  true,  MetadataOrigin.Live)]  // TTL expired → must go live
        [InlineData(false, true,  false, false, MetadataOrigin.Live)]  // fresh marker but SQLite load failed
        [InlineData(false, true,  false, true,  MetadataOrigin.Live)]  // (unreachable: usable implies loaded) still Live
        [InlineData(false, true,  true,  false, MetadataOrigin.Live)]  // fresh + loaded but empty → heal live
        [InlineData(false, true,  true,  true,  MetadataOrigin.Cache)] // the ONLY cache-serve case
        // forceRefresh = true → always live, regardless of cache health
        [InlineData(true,  false, false, false, MetadataOrigin.Live)]
        [InlineData(true,  false, false, true,  MetadataOrigin.Live)]
        [InlineData(true,  false, true,  false, MetadataOrigin.Live)]
        [InlineData(true,  false, true,  true,  MetadataOrigin.Live)]
        [InlineData(true,  true,  false, false, MetadataOrigin.Live)]
        [InlineData(true,  true,  false, true,  MetadataOrigin.Live)]
        [InlineData(true,  true,  true,  false, MetadataOrigin.Live)]
        [InlineData(true,  true,  true,  true,  MetadataOrigin.Live)]  // force overrides a perfect cache
        public void DetermineOrigin_MatchesTruthTable(
            bool forceRefresh, bool cacheFresh, bool cacheLoaded, bool cacheHasUsableSources,
            MetadataOrigin expected)
        {
            var origin = MetadataFreshnessPolicy.DetermineOrigin(
                forceRefresh, cacheFresh, cacheLoaded, cacheHasUsableSources);

            Assert.Equal(expected, origin);
        }

        [Fact]
        public void FreshLoadedNonEmptyCache_WithoutForce_ServesCache()
        {
            // The whole point of the TTL cache: a healthy within-24h load is served without a network hit.
            var origin = MetadataFreshnessPolicy.DetermineOrigin(
                forceRefresh: false, cacheFresh: true, cacheLoaded: true, cacheHasUsableSources: true);

            Assert.Equal(MetadataOrigin.Cache, origin);
        }

        [Fact]
        public void ForceRefresh_NeverServesCache_EvenWhenCacheIsPerfect()
        {
            // A manual "Update Table" / user sync forces a live fetch; the cache must not short-circuit it.
            var origin = MetadataFreshnessPolicy.DetermineOrigin(
                forceRefresh: true, cacheFresh: true, cacheLoaded: true, cacheHasUsableSources: true);

            Assert.Equal(MetadataOrigin.Live, origin);
        }

        [Fact]
        public void ExpiredTtl_GoesLive()
        {
            // TTL marker stale (>24h): even a loaded, non-empty cache must be re-verified online.
            var origin = MetadataFreshnessPolicy.DetermineOrigin(
                forceRefresh: false, cacheFresh: false, cacheLoaded: true, cacheHasUsableSources: true);

            Assert.Equal(MetadataOrigin.Live, origin);
        }

        [Fact]
        public void FreshButEmptyCache_HealsLive()
        {
            // Loaded from SQLite but every entity had zero sources (schema drift / exclusion regression /
            // corrupt TIER-1) → don't trust "fresh", heal via a live fetch.
            var origin = MetadataFreshnessPolicy.DetermineOrigin(
                forceRefresh: false, cacheFresh: true, cacheLoaded: true, cacheHasUsableSources: false);

            Assert.Equal(MetadataOrigin.Live, origin);
        }

        [Fact]
        public void FreshButLoadFailed_GoesLive()
        {
            // TTL marker fresh, but the SQLite read itself failed → fall through to the network.
            var origin = MetadataFreshnessPolicy.DetermineOrigin(
                forceRefresh: false, cacheFresh: true, cacheLoaded: false, cacheHasUsableSources: false);

            Assert.Equal(MetadataOrigin.Live, origin);
        }
    }
}
