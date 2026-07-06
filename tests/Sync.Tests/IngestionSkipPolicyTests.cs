using Xunit;
using mbiXaddin.Infrastructure.Services;

namespace Sync.Tests
{
    /// <summary>
    /// Verification of the tier-aware unchanged decision (defect-② root fix). The invariant under
    /// test is the ASYMMETRY that mirrors ReconciliationGate's golden rule:
    ///   • an UPGRADE always forces a re-ingest (heals "Upgrade Required"-masked rows — writing
    ///     MORE-entitled data is never destructive, and grace-tier reads are RSA-backed);
    ///   • a DOWNGRADE forces one only on a VERIFIED session (an unverified Free default must
    ///     never rewrite premium rows with masked ones);
    ///   • legacy/NULL stored tiers count as Free so historical poisoned caches self-heal.
    /// Tier weights are ints: Free=0, Standard=1, Premium=2, Admin=99 (matches LicenseTier).
    /// </summary>
    public class IngestionSkipPolicyTests
    {
        private const int Free = 0;
        private const int Standard = 1;
        private const int Premium = 2;
        private const int Admin = 99;

        // ── The deadlock scenario that forced a manual SQLite delete ──

        [Fact]
        public void FreeStampedRows_VerifiedPremiumSession_ForcesResync()
            => Assert.True(IngestionSkipPolicy.ShouldForceResync(Free, Premium, licenseVerified: true));

        [Fact]
        public void FreeStampedRows_GracePremiumSession_AlsoForcesResync()
            // Upgrade direction does NOT require verification — CachedGrace heals too.
            => Assert.True(IngestionSkipPolicy.ShouldForceResync(Free, Premium, licenseVerified: false));

        // ── Downgrade: the golden-rule asymmetry ──

        [Fact]
        public void PremiumStampedRows_VerifiedFreeSession_ForcesResync()
            // Server-confirmed downgrade → masked re-ingest is the CORRECT enforcement.
            => Assert.True(IngestionSkipPolicy.ShouldForceResync(Premium, Free, licenseVerified: true));

        [Fact]
        public void PremiumStampedRows_UnverifiedFreeSession_NeverResyncs()
            // Weak-internet Free default must not destroy premium rows — the historical bug.
            => Assert.False(IngestionSkipPolicy.ShouldForceResync(Premium, Free, licenseVerified: false));

        // ── Equal tier: hash/frequency stay in charge ──

        [Theory]
        [InlineData(Free)]
        [InlineData(Standard)]
        [InlineData(Premium)]
        [InlineData(Admin)]
        public void SameTier_NeverForces_RegardlessOfVerification(int tier)
        {
            Assert.False(IngestionSkipPolicy.ShouldForceResync(tier, tier, licenseVerified: true));
            Assert.False(IngestionSkipPolicy.ShouldForceResync(tier, tier, licenseVerified: false));
        }

        // ── Legacy/NULL stored tier ──

        [Fact]
        public void NullStoredTier_TreatedAsFree_PremiumSessionHeals()
            => Assert.True(IngestionSkipPolicy.ShouldForceResync(null, Premium, licenseVerified: false));

        [Fact]
        public void NullStoredTier_FreeSession_NoPointlessResync()
            => Assert.False(IngestionSkipPolicy.ShouldForceResync(null, Free, licenseVerified: true));

        // ── Intermediate and admin transitions ──

        [Fact]
        public void StandardToPremium_Upgrades()
            => Assert.True(IngestionSkipPolicy.ShouldForceResync(Standard, Premium, licenseVerified: false));

        [Fact]
        public void AdminToPremium_IsADowngrade_VerifiedOnly()
        {
            Assert.True(IngestionSkipPolicy.ShouldForceResync(Admin, Premium, licenseVerified: true));
            Assert.False(IngestionSkipPolicy.ShouldForceResync(Admin, Premium, licenseVerified: false));
        }
    }
}
