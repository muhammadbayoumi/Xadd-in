using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Icon;
using Xunit;

namespace Icon.Tests
{
    // Decisions 11-A + 7-A — the "Sync Icons" button enabled/terminal-state logic.
    public class IconButtonPolicyTests
    {
        // Signature: ComputeEnabled(isBusy, isIconBusy, isBlockedByRequiredUpdate)

        [Fact]
        public void Enabled_when_online_idle_and_not_busy()
        {
            Assert.True(IconButtonPolicy.ComputeEnabled(isBusy: false, isIconBusy: false, isBlockedByRequiredUpdate: false));
        }

        [Fact]
        public void Disabled_while_icon_busy()
        {
            Assert.False(IconButtonPolicy.ComputeEnabled(isBusy: false, isIconBusy: true, isBlockedByRequiredUpdate: false));
        }

        [Fact]
        public void Disabled_while_globally_busy()
        {
            Assert.False(IconButtonPolicy.ComputeEnabled(isBusy: true, isIconBusy: false, isBlockedByRequiredUpdate: false));
        }

        [Fact]
        public void Offline_and_not_busy_stays_enabled_so_user_can_retry_connectivity()
        {
            // Idle offline: the button stays clickable so the user can retry connectivity.
            Assert.True(IconButtonPolicy.ComputeEnabled(isBusy: false, isIconBusy: false, isBlockedByRequiredUpdate: false));
        }

        [Fact]
        public void Icon_busy_disables_even_when_offline_to_prevent_repeat_clicks()
        {
            // Regression: pressing "Sync Icons" while OFFLINE enters the Checking state (isIconBusy).
            // The button must disable during that in-flight check exactly like online — otherwise the
            // user can spam-click. The old `!isOnline` fast-path returned true here (ignored isIconBusy).
            Assert.False(IconButtonPolicy.ComputeEnabled(isBusy: false, isIconBusy: true, isBlockedByRequiredUpdate: false));
        }

        [Fact]
        public void Offline_but_busy_is_disabled()
        {
            Assert.False(IconButtonPolicy.ComputeEnabled(isBusy: true, isIconBusy: false, isBlockedByRequiredUpdate: false));
        }

        // 7-A: the required-update block wins over every other consideration, INCLUDING the
        // offline-retry exemption. This is the exact case the old split ownership got wrong
        // (mbiXRibbon respected `blocked`; IconCommand.ComputeEnabled ignored it).
        [Fact]
        public void Blocked_by_required_update_disables_even_when_idle()
        {
            Assert.False(IconButtonPolicy.ComputeEnabled(isBusy: false, isIconBusy: false, isBlockedByRequiredUpdate: true));
        }

        [Fact]
        public void Blocked_by_required_update_disables_while_icon_busy()
        {
            Assert.False(IconButtonPolicy.ComputeEnabled(isBusy: false, isIconBusy: true, isBlockedByRequiredUpdate: true));
        }

        [Theory]
        [InlineData(IconSyncStatus.Succeeded, true)]
        [InlineData(IconSyncStatus.UpToDate, true)]
        [InlineData(IconSyncStatus.Cached, true)]
        [InlineData(IconSyncStatus.Error, true)]
        [InlineData(IconSyncStatus.Idle, true)]
        [InlineData(IconSyncStatus.Checking, false)]
        [InlineData(IconSyncStatus.Syncing, false)]
        public void IsTerminalState_true_only_when_sync_not_in_flight(IconSyncStatus state, bool expected)
        {
            Assert.Equal(expected, IconButtonPolicy.IsTerminalState(state));
        }
    }
}
