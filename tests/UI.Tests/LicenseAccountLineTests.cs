using System.Threading;
using mbiXaddin.Core;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.UI;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// Who the window's account button (B2, #807) shows as signed in, against the real AddinState.cs: the licence's
    /// registered name, and as the plan the very label the ribbon's licence button shows, so the window and the ribbon never
    /// word a plan differently; nobody while the licence holds no registration.
    /// </summary>
    public class LicenseAccountLineTests
    {
        private static AddinStateService NewState()
        {
            SynchronizationContext previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            try { return new AddinStateService(null); }
            finally { SynchronizationContext.SetSynchronizationContext(previous); }
        }

        private static AddinStateService Licensed(LicenseSyncStatus check, LicenseStatus status, LicenseTier tier)
        {
            AddinStateService state = NewState();
            state.SetConnectivity(ConnectivityStatus.Online);
            state.SetLaneReady(BootLane.License);
            state.SetLicense(check, new UserProfile { RegisteredName = "Fixture User", Status = status, Tier = tier });
            return state;
        }

        [Fact]
        public void A_verified_licence_shows_its_name_and_its_tier()
        {
            AddinSnapshot snap = Licensed(LicenseSyncStatus.Succeeded, LicenseStatus.Active, LicenseTier.Premium).Snapshot;

            Assert.True(LicenseAccountLine.TryRead(snap, out string name, out string plan));

            Assert.Equal("Fixture User", name);
            Assert.Equal("Premium", plan);
        }

        [Theory]
        [InlineData(LicenseSyncStatus.Succeeded, LicenseStatus.Active, LicenseTier.Standard)]
        [InlineData(LicenseSyncStatus.CachedGrace, LicenseStatus.Active, LicenseTier.Premium)]
        [InlineData(LicenseSyncStatus.Failed, LicenseStatus.Active, LicenseTier.Premium)]
        [InlineData(LicenseSyncStatus.Succeeded, LicenseStatus.Expired, LicenseTier.Premium)]
        [InlineData(LicenseSyncStatus.Succeeded, LicenseStatus.Suspended, LicenseTier.Free)]
        public void The_plan_is_the_ribbon_licence_button_s_label(LicenseSyncStatus check, LicenseStatus status, LicenseTier tier)
        {
            AddinSnapshot snap = Licensed(check, status, tier).Snapshot;

            Assert.True(LicenseAccountLine.TryRead(snap, out _, out string plan));

            Assert.Equal(LicenseButtonView.Of(snap).Label, plan);
        }

        [Fact]
        public void Grace_and_expiry_keep_the_ribbon_s_own_words()
        {
            Assert.True(LicenseAccountLine.TryRead(
                Licensed(LicenseSyncStatus.CachedGrace, LicenseStatus.Active, LicenseTier.Premium).Snapshot, out _, out string grace));
            Assert.True(LicenseAccountLine.TryRead(
                Licensed(LicenseSyncStatus.Succeeded, LicenseStatus.Expired, LicenseTier.Premium).Snapshot, out _, out string expired));

            Assert.Equal("Premium" + LicenseLabels.GraceSuffix, grace);
            Assert.Equal(LicenseLabels.Expired, expired);
        }

        [Fact]
        public void An_unregistered_licence_shows_nobody()
        {
            AddinSnapshot snap = Licensed(LicenseSyncStatus.Succeeded, LicenseStatus.None, LicenseTier.Free).Snapshot;

            Assert.False(LicenseAccountLine.TryRead(snap, out string name, out string plan));

            Assert.Null(name);
            Assert.Null(plan);
        }

        [Fact]
        public void No_state_and_no_profile_show_nobody()
        {
            Assert.False(LicenseAccountLine.TryRead(null, out _, out _));
            Assert.False(LicenseAccountLine.TryRead(NewState().Snapshot, out _, out _));
        }
    }
}
