using System;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// RequiredUpdateLockTests proves the latch DECIDES correctly. This proves the two co-owners of a
    /// locked ribbon actually ASK it.
    ///
    /// The latch exists because <c>IsBlockedByRequiredUpdate</c> is
    /// <c>UpdateState == UpdateAvailable &amp;&amp; IsUpdateRequired</c>, so it drops the moment the update lane
    /// moves to Checking, Installing, Error or Idle — none of which means the required update went away.
    /// Two readers were still on the raw flag, and both failed in the same window:
    ///   • the notification menu re-enabled itself the instant the user clicked Install, and stayed
    ///     clickable for the rest of the session if the install failed;
    ///   • RefreshDynamicRibbon skipped its re-assert, so a registry rebuild handed btnDiesel and
    ///     btnLiquidBitumen back inside a lock that was still engaged.
    /// Neither is reachable by a behavioural test — mbiXRibbon and NotificationUi carry VSTO and cannot
    /// be file-linked into net8 — so the wiring is asserted against the source text.
    /// </summary>
    public class RequiredUpdateLockWiringGuardTests
    {
        private static string Ribbon()
            => SourceTextGuard.Dense(SourceTextGuard.ReadScrubbed("mbiXaddin", "mbiXRibbon.cs"));

        private static string Notifications()
            => SourceTextGuard.Dense(
                SourceTextGuard.ReadScrubbed("mbiXaddin", "UI", "Notifications", "NotificationUi.cs"));

        [Fact]
        public void TheNotificationMenuReadsTheLatch_NotTheRawFlag()
        {
            string code = Notifications();

            Assert.True(code.IndexOf("_ribbonLock?.IsLocked", StringComparison.Ordinal) >= 0,
                "The notification menu no longer gates its Enabled on the ribbon latch.");

            Assert.True(code.IndexOf("IsBlockedByRequiredUpdate", StringComparison.Ordinal) < 0,
                "NotificationUi is reading IsBlockedByRequiredUpdate again. That flag drops on " +
                "Checking / Installing / Error / Idle, so the menu would come back to life inside an " +
                "engaged lock — during the install round trip, and permanently after a failed install.");
        }

        [Fact]
        public void TheNotificationPresenterListensToTheState()
        {
            // Reading the latch is not enough on its own: the lock engages and releases on update-lane
            // transitions, which change nothing in the notification centre. Subscribed only to
            // _centre.Changed, this menu had no reason to re-render when the lock lifted, so it stayed
            // disabled until an unrelated notice happened to arrive.
            Assert.True(
                Notifications().IndexOf("_state.Changed+=", StringComparison.Ordinal) >= 0,
                "NotificationPresenter no longer subscribes to IAddinState.Changed, so it cannot notice " +
                "the ribbon lock releasing.");
        }

        [Fact]
        public void TheDynamicRefreshReassertsOnTheLatch()
        {
            // RebindAllButtons writes Enabled = true with no knowledge of the lock, which is why the
            // re-assert exists at all. Gating that re-assert on the raw flag put it to sleep in exactly
            // the window the rebind is most likely to run: a registry rebuild from Lane A's data sync
            // while the user is installing the required update.
            Assert.True(
                Ribbon().IndexOf("_requiredUpdateLock.IsLocked", StringComparison.Ordinal) >= 0,
                "RefreshDynamicRibbon no longer re-asserts the sweep on the latch, so a rebind can hand " +
                "data-driven buttons back inside an engaged required-update lock.");
        }

        [Fact]
        public void TheLockReleaseDoesNotOverwriteOwnedControls()
        {
            // The release used to write Enabled = true for everything the sweep recorded. Because the
            // commands subscribe to _state.Changed BEFORE the ribbon does, the owner had already
            // rendered the correct value earlier in the same notification — and this loop overwrote it.
            // Releasing mid-sync re-enabled splitbtnData while it was labelled "Syncing Data...".
            Assert.True(
                Ribbon().IndexOf("HasOwner(item)", StringComparison.Ordinal) >= 0,
                "The required-update release no longer skips owner-managed controls, so it force-enables " +
                "buttons on a state their owner never chose.");
        }

        [Fact]
        public void TheSweepStillEngagesOnTheLatch()
        {
            // Presence, not just absence — narrowing the readers is the fix; removing the lock is not.
            Assert.True(
                Ribbon().IndexOf("_requiredUpdateLock.Observe(blocked,snap.UpdateState)", StringComparison.Ordinal) >= 0,
                "The ribbon sweep no longer feeds the latch. Every state observation must go through " +
                "Observe, or the latch cannot engage.");
        }
    }
}
