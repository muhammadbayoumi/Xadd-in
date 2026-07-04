using Xunit;
using mbiXaddin.Infrastructure.Services;

namespace Sync.Tests
{
    /// <summary>
    /// Exhaustive verification of the destructive-op safety policy for SyncManager.Reconcile.
    /// The invariant under test: NEVER destroy user data unless the driving state was positively
    /// verified online this session (verified license tier) / freshly fetched from the server
    /// (authoritative metadata). Every historical data-loss path collapses to a wrong "true" here,
    /// so this table is the regression net that keeps them shut.
    /// </summary>
    public class ReconciliationGateTests
    {
        // Full 2x2 truth table over the two trust axes.
        // Columns: licenseVerified, metadataFresh -> allowLicense, allowRegion, allowOrphan, allowWatermark, allowAll
        [Theory]
        [InlineData(true,  true,  true,  true,  true,  true,  true)]   // fully trusted run
        [InlineData(true,  false, true,  true,  false, true,  false)]  // verified tier, but metadata is a stale fallback
        [InlineData(false, true,  false, false, true,  false, false)]  // fresh metadata, but license could not be verified
        [InlineData(false, false, false, false, false, false, false)]  // fully untrusted run
        public void Gate_DerivesExpectedPermissions(
            bool licenseVerified, bool metadataFresh,
            bool allowLicense, bool allowRegion, bool allowOrphan, bool allowWatermark, bool allowAll)
        {
            var gate = new ReconciliationGate(licenseVerified, metadataFresh);

            Assert.Equal(licenseVerified, gate.LicenseVerified);
            Assert.Equal(metadataFresh, gate.MetadataFresh);

            Assert.Equal(allowLicense, gate.AllowLicenseEnforcement);
            Assert.Equal(allowRegion, gate.AllowRegionEnforcement);
            Assert.Equal(allowOrphan, gate.AllowOrphanCleanup);
            Assert.Equal(allowWatermark, gate.AllowContextWatermarkSave);
            Assert.Equal(allowAll, gate.AllowsAllDestructive);
        }

        [Fact]
        public void UnverifiedLicense_NeverEnforcesTier_EvenWithFreshMetadata()
        {
            // The headline bug: a failed/absent license check leaves the tier at the Free safe-default.
            // With fresh metadata, orphan cleanup is legitimate, but tier/region enforcement and the
            // watermark save must stay OFF so no paid-for data is wiped and no false baseline is stored.
            var gate = new ReconciliationGate(licenseVerified: false, metadataFresh: true);

            Assert.False(gate.AllowLicenseEnforcement);
            Assert.False(gate.AllowRegionEnforcement);
            Assert.False(gate.AllowContextWatermarkSave);
            Assert.True(gate.AllowOrphanCleanup); // orphan cleanup depends only on metadata freshness
        }

        [Fact]
        public void StaleMetadata_NeverDropsOrphans_EvenWithVerifiedLicense()
        {
            // A stale SQLite fallback could be missing server-valid tables; treating it as authoritative
            // would delete them as "orphans". The license axis stays independent of metadata freshness.
            var gate = new ReconciliationGate(licenseVerified: true, metadataFresh: false);

            Assert.False(gate.AllowOrphanCleanup);
            Assert.True(gate.AllowLicenseEnforcement);
            Assert.True(gate.AllowRegionEnforcement);
            Assert.True(gate.AllowContextWatermarkSave);
        }

        [Fact]
        public void FullyTrustedRun_AllowsEveryDestructiveStep()
        {
            // A real downgrade confirmed by a signed server response + a live metadata fetch is the ONLY
            // situation in which every destructive step is permitted.
            var gate = new ReconciliationGate(licenseVerified: true, metadataFresh: true);

            Assert.True(gate.AllowLicenseEnforcement);
            Assert.True(gate.AllowRegionEnforcement);
            Assert.True(gate.AllowOrphanCleanup);
            Assert.True(gate.AllowContextWatermarkSave);
            Assert.True(gate.AllowsAllDestructive);
        }

        [Fact]
        public void FullyUntrustedRun_BlocksEveryDestructiveStep()
        {
            // Offline / server error / bad signature / clock skew / timeout all land here: preserve
            // everything, delete nothing.
            var gate = new ReconciliationGate(licenseVerified: false, metadataFresh: false);

            Assert.False(gate.AllowLicenseEnforcement);
            Assert.False(gate.AllowRegionEnforcement);
            Assert.False(gate.AllowOrphanCleanup);
            Assert.False(gate.AllowContextWatermarkSave);
            Assert.False(gate.AllowsAllDestructive);
        }
    }
}
