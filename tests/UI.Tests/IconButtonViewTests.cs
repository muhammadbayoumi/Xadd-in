using mbiXaddin.Core;
using mbiXaddin.Core.UI;
using Xunit;

namespace UI.Tests
{
    // Regression guards for the Icon button label state machine (IconButtonView). Every state has its
    // OWN label — in particular offline ("Offline Icons") is distinct from the online-but-unreachable
    // Cached state ("Cached Icons"), and blocked ("Icons Locked") is distinct from idle.
    public class IconButtonViewTests
    {
        // `online: false` now means CONFIRMED offline. The parameter used to be a bool derived from
        // Connectivity == Online, which folded "not probed yet" in with "unreachable"; these tests keep
        // reading as before because the two states they exercise are the two unambiguous ones.
        private static RibbonButtonView I(
            IconSyncStatus state, bool blocked = false, bool online = true,
            bool enabled = true, int percent = 0, string ver = "1.0", bool firstRun = false)
            => IconButtonView.From(
                state, blocked, firstRun,
                online ? ConnectivityStatus.Online : ConnectivityStatus.Offline,
                enabled, percent, ver);

        [Fact]
        public void Blocked_shows_locked()
            => Assert.Equal(IconLabels.Locked, I(IconSyncStatus.Idle, blocked: true).Label);

        [Fact]
        public void Checking_shows_checking()
            => Assert.Equal(IconLabels.Checking, I(IconSyncStatus.Checking).Label);

        [Fact]
        public void Syncing_shows_downloading_with_percent_in_screentip()
        {
            var v = I(IconSyncStatus.Syncing, percent: 42);
            Assert.Equal(IconLabels.Syncing, v.Label);
            Assert.Contains("42", v.ScreenTip);
        }

        [Fact]
        public void Offline_shows_offline_icons()
            => Assert.Equal(IconLabels.Offline, I(IconSyncStatus.UpToDate, online: false).Label);

        [Fact]
        public void Cached_online_shows_cached_icons()
            => Assert.Equal(IconLabels.Cached, I(IconSyncStatus.Cached, online: true).Label);

        [Fact]
        public void Offline_and_cached_are_distinct()
        {
            // No-network (Offline Icons) must NOT read the same as online-but-unreachable (Cached Icons).
            Assert.NotEqual(I(IconSyncStatus.Cached, online: false).Label, I(IconSyncStatus.Cached, online: true).Label);
        }

        [Fact]
        public void Error_shows_icon_sync_failed()
            => Assert.Equal(IconLabels.Error, I(IconSyncStatus.Error).Label);

        [Fact]
        public void Succeeded_shows_icons_updated()
            => Assert.Equal(IconLabels.Succeeded, I(IconSyncStatus.Succeeded).Label);

        [Fact]
        public void UpToDate_shows_latest_icon_set()
            => Assert.Equal(IconLabels.UpToDate, I(IconSyncStatus.UpToDate).Label);

        [Fact]
        public void Idle_shows_synchronize_icons()
            => Assert.Equal(IconLabels.Idle, I(IconSyncStatus.Idle).Label);

        [Fact]
        public void Blocked_and_idle_are_distinct()
            => Assert.NotEqual(I(IconSyncStatus.Idle, blocked: true).Label, I(IconSyncStatus.Idle).Label);

        [Fact]
        public void Enabled_flag_passes_through()
        {
            Assert.False(I(IconSyncStatus.UpToDate, enabled: false).Enabled);
            Assert.True(I(IconSyncStatus.UpToDate, enabled: true).Enabled);
        }

        [Fact]
        public void Label_values_are_the_agreed_strings()
        {
            Assert.Equal("Synchronize Icons", IconLabels.Idle);
            Assert.Equal("Icons Locked", IconLabels.Locked);
            Assert.Equal("Checking Icons...", IconLabels.Checking);
            Assert.Equal("Downloading Icons...", IconLabels.Syncing);
            Assert.Equal("Offline Icons", IconLabels.Offline);
            Assert.Equal("Cached Icons", IconLabels.Cached);
            Assert.Equal("Icon Sync Failed", IconLabels.Error);
            Assert.Equal("Icons Updated", IconLabels.Succeeded);
            Assert.Equal("Latest Icon Set", IconLabels.UpToDate);
        }
    }
}
