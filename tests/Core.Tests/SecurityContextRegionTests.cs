using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Security;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// Regression net for the region-authorization table in SecurityContext (IsRegionMatch /
    /// CanSyncSource). This is the trust boundary consumed at a DESTRUCTIVE site — SyncManager.
    /// EnforceRegion truncates every entity whose SourceRegion fails IsRegionMatch — and it already
    /// shipped a silent bug once (FIX LOG v1.1: mixed-case "Global" never matched "GLOBAL", failing
    /// every region check). Before A1 the state was a process-global static and could not be
    /// exercised in isolation; now SecurityContextService owns it as an instance, so the whole table
    /// is assertable. Test #1 of the review (T1).
    /// </summary>
    public class SecurityContextRegionTests
    {
        // An ACTIVE user with the given region + tier. Inactive/expired profiles reset to the Free
        // GLOBAL safe-default (see SetUserContext), so Active is required to pin a non-global region.
        private static SecurityContextService WithUser(string region, LicenseTier tier)
        {
            var svc = new SecurityContextService();
            svc.SetUserContext(new UserProfile
            {
                Status = LicenseStatus.Active,
                Tier = tier,
                RegionCode = region
            });
            return svc;
        }

        [Theory]
        // Source has no region constraint -> available to everyone.
        [InlineData("EG", LicenseTier.Standard, "", true)]
        [InlineData("EG", LicenseTier.Standard, null, true)]
        [InlineData("EG", LicenseTier.Standard, "   ", true)]
        // Source region is GLOBAL (case-insensitive) -> available to everyone.
        [InlineData("EG", LicenseTier.Standard, "GLOBAL", true)]
        [InlineData("EG", LicenseTier.Standard, "global", true)]
        [InlineData("EG", LicenseTier.Standard, "Global", true)]   // the exact shipped-bug casing
        // Exact region match (case-insensitive on the source side).
        [InlineData("EG", LicenseTier.Standard, "EG", true)]
        [InlineData("EG", LicenseTier.Standard, "eg", true)]
        [InlineData("EG", LicenseTier.Standard, " EG ", true)]     // trimmed
        // Cross-region denial.
        [InlineData("SA", LicenseTier.Standard, "EG", false)]
        [InlineData("EG", LicenseTier.Standard, "SA", false)]
        // Admin bypasses the region constraint entirely.
        [InlineData("EG", LicenseTier.Admin, "SA", true)]
        // A GLOBAL user bypasses the region constraint entirely.
        [InlineData("GLOBAL", LicenseTier.Standard, "SA", true)]
        [InlineData("", LicenseTier.Standard, "SA", true)]         // empty region normalises to GLOBAL
        public void IsRegionMatch_FollowsDocumentedTable(
            string userRegion, LicenseTier tier, string sourceRegion, bool expected)
        {
            var svc = WithUser(userRegion, tier);
            Assert.Equal(expected, svc.IsRegionMatch(sourceRegion));
        }

        [Fact]
        public void IsRegionMatch_MixedCaseGlobalSource_MatchesEveryone_RegressionGuard()
        {
            // FIX LOG v1.1: "Global" (mixed case) once failed to match "GLOBAL", silently denying every
            // region check and driving EnforceRegion to truncate a legitimate user's own-region tables.
            var eg = WithUser("EG", LicenseTier.Standard);
            Assert.True(eg.IsRegionMatch("Global"));
            Assert.True(eg.IsRegionMatch("GLOBAL"));
            Assert.True(eg.IsRegionMatch("global"));
        }

        [Fact]
        public void CanSyncSource_DeniesWrongRegion_EvenWhenTierAndActiveAllow()
        {
            var eg = WithUser("EG", LicenseTier.Premium);

            // Tier is sufficient (Premium >= Free) and the source is active, but the region mismatches.
            Assert.False(eg.CanSyncSource(LicenseTier.Free, "SA", isSourceActive: true));
            // Same region as the user -> allowed.
            Assert.True(eg.CanSyncSource(LicenseTier.Free, "EG", isSourceActive: true));
            // GLOBAL source -> allowed regardless of the user's region.
            Assert.True(eg.CanSyncSource(LicenseTier.Free, "GLOBAL", isSourceActive: true));
            // An inactive source is never synced, even with a matching region.
            Assert.False(eg.CanSyncSource(LicenseTier.Free, "EG", isSourceActive: false));
        }

        [Fact]
        public void FreshContext_IsFreeGlobalInactive_AndStatusLocked()
        {
            var svc = new SecurityContextService();

            Assert.Equal(LicenseTier.Free, svc.GetCurrentTier());
            Assert.Equal("GLOBAL", svc.GetCurrentRegion());
            Assert.False(svc.IsUserActive);
            Assert.False(svc.IsTierVerified);
            // Status-Locked: an inactive default cannot open even a Free, feature-enabled table.
            Assert.False(svc.CanOpenTable(LicenseTier.Free, isFeatureEnabled: true));
        }

        [Fact]
        public void SetUserContext_ExpiredProfile_ResetsToFreeSafeDefault_ButStaysVerified()
        {
            var svc = WithUser("EG", LicenseTier.Premium);   // active premium first

            // A verified "expired" answer is verified truth (D5): it must reset access to the Free
            // safe-default yet stay Verified so enforcement (purge/watermark) keeps working and a
            // stale offline proof cannot revive it.
            svc.SetUserContext(new UserProfile
            {
                Status = LicenseStatus.Expired,
                Tier = LicenseTier.Premium,
                RegionCode = "EG"
            });

            Assert.Equal(LicenseTier.Free, svc.GetCurrentTier());
            Assert.False(svc.IsUserActive);
            Assert.True(svc.IsTierVerified);
            // Status-Locked: no premium access after the reset, even though the profile claimed Premium.
            Assert.False(svc.CanOpenTable(LicenseTier.Premium, isFeatureEnabled: true));
        }

        [Fact]
        public void SetOfflineContext_GrantsReadTier_ButNeverVerified()
        {
            var svc = new SecurityContextService();
            svc.SetOfflineContext(new UserProfile
            {
                Status = LicenseStatus.Active,
                Tier = LicenseTier.Premium,
                RegionCode = "EG"
            });

            // CachedGrace grants READ access at the cached tier...
            Assert.Equal(LicenseTier.Premium, svc.GetCurrentTier());
            Assert.True(svc.CanOpenTable(LicenseTier.Premium, isFeatureEnabled: true));
            // ...but is NEVER Verified, so it can never satisfy the destructive reconciliation gate.
            Assert.Equal(TierVerification.CachedGrace, svc.Verification);
            Assert.False(svc.IsTierVerified);
        }

        [Fact]
        public void SetOfflineContext_NeverOverwritesAVerifiedContext()
        {
            var svc = WithUser("EG", LicenseTier.Standard);   // Verified Standard

            // A stale offline proof must not downgrade/override a live verified context.
            svc.SetOfflineContext(new UserProfile
            {
                Status = LicenseStatus.Active,
                Tier = LicenseTier.Admin,
                RegionCode = "SA"
            });

            Assert.Equal(LicenseTier.Standard, svc.GetCurrentTier());
            Assert.True(svc.IsTierVerified);
        }
    }
}
