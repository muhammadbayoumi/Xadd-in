using mbiXaddin.Core;
using mbiXaddin.Core.UI;
using mbiXaddin.Core.Updates;
using Xunit;

namespace UI.Tests
{
    // The required update lock disables every ribbon control except the one that installs the update.
    // Mirroring IsBlockedByRequiredUpdate released it on any state transition, which produced three
    // separate ways to end up with a fully live ribbon on a build the server declared mandatory. These
    // tests are that regression, written as the three scenarios that actually occurred.
    public class RequiredUpdateLockTests
    {
        [Fact]
        public void A_required_failure_or_pending_restart_keeps_the_lock_until_activation_is_confirmed()
        {
            using var state = new AddinStateService(null);
            var release = new UpdateAvailability("1.0.1.91", "url", "notes", "hash", true);
            state.SetUpdateResult(release, UpdateStatus.RestartRequired);
            Assert.True(state.Snapshot.IsBlockedByRequiredUpdate);
            state.SetUpdateError("offline");
            Assert.True(state.Snapshot.IsBlockedByRequiredUpdate);
            state.SetUpdateStatus(UpdateStatus.UpToDate);
            Assert.False(state.Snapshot.IsBlockedByRequiredUpdate);
            Assert.False(state.Snapshot.IsUpdateRequired);
            Assert.Null(state.Snapshot.NewVersion);
        }

        [Fact]
        public void A_cached_withdrawal_clears_the_snapshot_and_ribbon_without_claiming_a_live_check()
        {
            using var state = new AddinStateService(null);
            var gate = new RequiredUpdateLock();
            state.SetUpdateResult(new UpdateAvailability("1.0.1.91", "url", null, "hash", true),
                UpdateStatus.RestartRequired);
            Assert.True(gate.Observe(state.Snapshot.IsBlockedByRequiredUpdate, state.Snapshot.UpdateState));
            var previous = state.Snapshot.LastUpdateCheck;
            state.SetUpdateStatus(UpdateStatus.RequirementWithdrawn);
            var snap = state.Snapshot;
            Assert.False(snap.IsUpdateRequired);
            Assert.Null(snap.NewVersion);
            Assert.Equal(previous, snap.LastUpdateCheck);
            Assert.False(gate.Observe(snap.IsBlockedByRequiredUpdate, snap.UpdateState));
            Assert.Equal(UpdateButtonPhase.NotChecked, UpdatePhaseResolver.Resolve(snap.UpdateState, true, true, false));
            Assert.Equal(UpdateButtonPhase.Offline, UpdatePhaseResolver.Resolve(snap.UpdateState, true, false, false));
            Assert.Equal(UpdateLabels.CheckForUpdates, RequiredUpdateCopy.OptionalTitle(snap.UpdateState));
        }

        private static RequiredUpdateLock Locked()
        {
            var gate = new RequiredUpdateLock();
            Assert.True(gate.Observe(blockedNow: true, UpdateStatus.UpdateAvailable));
            return gate;
        }

        [Fact]
        public void It_starts_unlocked()
            => Assert.False(new RequiredUpdateLock().IsLocked);

        [Fact]
        public void Seeing_the_block_locks_it()
            => Assert.True(Locked().IsLocked);

        // 1. Clicking the install button sets Checking BEFORE awaiting the network probe. Mirroring the
        //    flag left the whole ribbon clickable for the length of that round trip.
        [Fact]
        public void Checking_for_the_update_does_not_unlock_the_ribbon()
        {
            var gate = Locked();
            Assert.True(gate.Observe(blockedNow: false, UpdateStatus.Checking));
        }

        [Fact]
        public void Installing_does_not_unlock_the_ribbon()
        {
            var gate = Locked();
            Assert.True(gate.Observe(blockedNow: false, UpdateStatus.Installing));
        }

        [Fact]
        public void Waiting_for_the_restart_does_not_unlock_the_ribbon()
        {
            var gate = Locked();
            using var state = new AddinStateService(null);
            state.SetUpdateResult(new UpdateAvailability("1.0.1.91", "url", null, "hash", true),
                UpdateStatus.RestartRequired);
            Assert.True(gate.Observe(state.Snapshot.IsBlockedByRequiredUpdate, state.Snapshot.UpdateState));
        }

        [Theory]
        [InlineData(UpdateStatus.UpdateAvailable)]
        [InlineData(UpdateStatus.RestartRequired)]
        public void Server_withdrawal_releases_the_ribbon_for_an_optional_manual_update(UpdateStatus status)
        {
            var gate = Locked();
            using var state = new AddinStateService(null);
            state.SetUpdateResult(new UpdateAvailability("1.0.1.91", "url", null, "hash", false), status);
            Assert.False(gate.Observe(state.Snapshot.IsBlockedByRequiredUpdate, state.Snapshot.UpdateState));
        }

        // 2. A failed install lands on Error. The lock used to never come back for the session.
        [Fact]
        public void A_failed_install_leaves_the_ribbon_locked()
        {
            var gate = Locked();
            Assert.True(gate.Observe(blockedNow: false, UpdateStatus.Error));
        }

        // 3. A reconnect check against an unreachable server lands on Idle, with NO user action at all.
        //    Idle means the check did not complete - it is deliberately distinct from UpToDate.
        [Fact]
        public void An_incomplete_check_leaves_the_ribbon_locked()
        {
            var gate = Locked();
            Assert.True(gate.Observe(blockedNow: false, UpdateStatus.Idle));
        }

        [Fact]
        public void A_verified_optional_background_release_does_not_leave_a_disabled_ribbon_locked()
        {
            var gate = Locked();
            Assert.True(gate.Observe(true, UpdateStatus.RestartRequired));
            Assert.False(gate.Observe(false, UpdateStatus.BackgroundReady));
        }

        // A check reached the server and found nothing newer.
        [Fact]
        public void A_verified_no_update_releases_the_lock()
        {
            var gate = Locked();
            Assert.False(gate.Observe(blockedNow: false, UpdateStatus.UpToDate));
        }

        [Fact]
        public void The_lock_survives_a_whole_failed_install_attempt()
        {
            var gate = Locked();

            gate.Observe(false, UpdateStatus.Checking);
            gate.Observe(false, UpdateStatus.Installing);
            gate.Observe(false, UpdateStatus.Error);
            gate.Observe(false, UpdateStatus.Idle);

            Assert.True(gate.IsLocked);   // still mandatory, still locked
        }

        [Fact]
        public void Re_observing_the_block_keeps_it_locked()
        {
            var gate = Locked();
            Assert.True(gate.Observe(blockedNow: true, UpdateStatus.UpdateAvailable));
        }

        // A block seen again after a release must lock again - the latch is not one-shot.
        [Fact]
        public void A_new_required_update_locks_again_after_a_release()
        {
            var gate = Locked();
            Assert.False(gate.Observe(false, UpdateStatus.UpToDate));
            Assert.True(gate.Observe(true, UpdateStatus.UpdateAvailable));
        }

        [Fact]
        public void An_unblocked_session_never_locks_whatever_the_state()
        {
            var gate = new RequiredUpdateLock();

            foreach (UpdateStatus s in System.Enum.GetValues(typeof(UpdateStatus)))
                Assert.False(gate.Observe(blockedNow: false, s));
        }

        [Fact]
        public void Reset_clears_the_latch()
        {
            var gate = Locked();
            gate.Reset();
            Assert.False(gate.IsLocked);
        }
    }
}
