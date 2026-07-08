using mbiXaddin.Core.UI;
using Xunit;

namespace UI.Tests
{
    // Regression guards for the License/Subscription button label state machine (LicenseButtonView).
    // The label is honest about HOW we know the tier (verified / grace / last-known) and each state
    // has its OWN label.
    public class LicenseButtonViewTests
    {
        private static RibbonButtonView L(
            bool blocked = false, bool pending = false, bool online = true,
            bool licenseActive = false, bool verified = false, bool grace = false,
            bool failed = false, bool suspended = false, bool expired = false,
            string tier = "Premium", string name = "Acme", bool enabled = true)
            => LicenseButtonView.From(blocked, pending, online, licenseActive, verified, grace,
                                      failed, suspended, expired, tier, name, enabled);

        [Fact]
        public void Blocked_shows_locked()
            => Assert.Equal(LicenseLabels.Locked, L(blocked: true).Label);

        [Fact]
        public void Pending_shows_checking()
            => Assert.Equal(LicenseLabels.Checking, L(pending: true).Label);

        [Fact]
        public void Active_verified_shows_tier_alone()
        {
            var v = L(licenseActive: true, verified: true, tier: "Premium");
            Assert.Equal("Premium", v.Label);
            Assert.Equal("Licensed: Acme", v.ScreenTip);
        }

        [Fact]
        public void Active_grace_appends_grace_suffix()
            => Assert.Equal("Premium (Grace)", L(licenseActive: true, grace: true, tier: "Premium").Label);

        [Fact]
        public void Active_last_known_appends_unverified_suffix()
        {
            // Failed re-check but a cached entitlement is still active → last known, never a false "Licensed".
            Assert.Equal("Premium (Unverified)", L(licenseActive: true, failed: true, tier: "Premium").Label);
        }

        [Fact]
        public void Active_grace_shows_tier_even_when_offline()
        {
            // Active is checked BEFORE offline, so a grace entitlement still shows the tier offline.
            Assert.Equal("Standard (Grace)", L(licenseActive: true, grace: true, online: false, tier: "Standard").Label);
        }

        [Fact]
        public void Verified_suspended_shows_suspended()
            => Assert.Equal(LicenseLabels.Suspended, L(verified: true, suspended: true).Label);

        [Fact]
        public void Verified_expired_shows_expired()
            => Assert.Equal(LicenseLabels.Expired, L(verified: true, expired: true).Label);

        [Fact]
        public void Online_failed_no_entitlement_shows_retry_not_subscribe()
        {
            // L-2: a failed online check with no entitlement is "could not verify", NOT "not registered".
            Assert.Equal(LicenseLabels.RetryVerification, L(failed: true, online: true, licenseActive: false).Label);
        }

        [Fact]
        public void Offline_no_entitlement_shows_offline()
            => Assert.Equal(LicenseLabels.Offline, L(online: false, licenseActive: false).Label);

        [Fact]
        public void None_online_shows_subscribe()
            => Assert.Equal(LicenseLabels.Subscribe, L(online: true, licenseActive: false).Label);

        [Fact]
        public void Suspended_is_only_trusted_when_verified()
        {
            // A Suspended status from a NON-verified (failed) check is stale — must not be trusted.
            var v = L(verified: false, failed: true, suspended: true, online: true, licenseActive: false);
            Assert.NotEqual(LicenseLabels.Suspended, v.Label);
            Assert.Equal(LicenseLabels.RetryVerification, v.Label);
        }

        [Fact]
        public void Enabled_flag_passes_through()
        {
            Assert.False(L(licenseActive: true, verified: true, enabled: false).Enabled);
            Assert.True(L(licenseActive: true, verified: true, enabled: true).Enabled);
        }

        [Fact]
        public void Label_values_are_the_agreed_strings()
        {
            Assert.Equal("License Locked", LicenseLabels.Locked);
            Assert.Equal("Checking License...", LicenseLabels.Checking);
            Assert.Equal("Retry Verification", LicenseLabels.RetryVerification);
            Assert.Equal(" (Grace)", LicenseLabels.GraceSuffix);
            Assert.Equal(" (Unverified)", LicenseLabels.UnverifiedSuffix);
        }
    }
}
