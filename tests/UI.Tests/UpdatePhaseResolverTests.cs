using mbiXaddin.Core;
using mbiXaddin.Core.UI;
using Xunit;

namespace UI.Tests
{
    // Review decision 13A — the snapshot->phase priority ladder that UpdateCommand.RefreshUi used to
    // inline behind a live RibbonButton. These lock the ORDER of the ladder (e.g. an in-progress
    // install must outrank an offline connection) which UpdateButtonViewTests could not reach.
    public class UpdatePhaseResolverTests
    {
        // Convenience: a "ready + online, idle" baseline that each test varies.
        private static UpdateButtonPhase Resolve(
            UpdateStatus state = UpdateStatus.Idle,
            bool isUpdateReady = true,
            bool isOnline = true,
            bool isUpdateRequired = false)
            => UpdatePhaseResolver.Resolve(state, isUpdateReady, isOnline, isUpdateRequired);

        // ── One rung per state (baseline: ready + online) ──
        [Fact] public void Installing_maps_to_Installing()
            => Assert.Equal(UpdateButtonPhase.Installing, Resolve(state: UpdateStatus.Installing));

        [Fact] public void Checking_maps_to_Synchronizing()
            => Assert.Equal(UpdateButtonPhase.Synchronizing, Resolve(state: UpdateStatus.Checking));

        [Fact] public void Not_ready_maps_to_Synchronizing()
            => Assert.Equal(UpdateButtonPhase.Synchronizing, Resolve(isUpdateReady: false));

        [Fact] public void RestartRequired_maps_to_RestartRequired()
            => Assert.Equal(UpdateButtonPhase.RestartRequired, Resolve(state: UpdateStatus.RestartRequired));

        [Theory]
        [InlineData(true, true, UpdateButtonPhase.BackgroundReady)]
        [InlineData(true, false, UpdateButtonPhase.BackgroundReady)]
        [InlineData(false, true, UpdateButtonPhase.Synchronizing)]
        public void BackgroundReady_is_visible_once_ready_even_offline(bool ready, bool online, UpdateButtonPhase expected)
            => Assert.Equal(expected, Resolve(state: UpdateStatus.BackgroundReady, isUpdateReady: ready, isOnline: online));

        [Fact] public void Offline_maps_to_Offline()
            => Assert.Equal(UpdateButtonPhase.Offline, Resolve(isOnline: false));

        [Fact] public void Error_maps_to_Error()
            => Assert.Equal(UpdateButtonPhase.Error, Resolve(state: UpdateStatus.Error));

        [Fact] public void UpdateAvailable_optional_maps_to_UpdateAvailable()
            => Assert.Equal(UpdateButtonPhase.UpdateAvailable, Resolve(state: UpdateStatus.UpdateAvailable, isUpdateRequired: false));

        [Fact] public void UpdateAvailable_required_maps_to_CriticalUpdate()
            => Assert.Equal(UpdateButtonPhase.CriticalUpdate, Resolve(state: UpdateStatus.UpdateAvailable, isUpdateRequired: true));

        [Fact] public void UpToDate_maps_to_UpToDate()
            => Assert.Equal(UpdateButtonPhase.UpToDate, Resolve(state: UpdateStatus.UpToDate));

        [Fact] public void Idle_ready_and_online_maps_to_NotChecked()
            => Assert.Equal(UpdateButtonPhase.NotChecked, Resolve());

        // ── Ordering guarantees (the part inlined logic could silently break) ──
        [Fact] public void Installing_outranks_offline_and_not_ready_and_required()
            => Assert.Equal(UpdateButtonPhase.Installing,
                Resolve(state: UpdateStatus.Installing, isUpdateReady: false, isOnline: false, isUpdateRequired: true));

        [Fact] public void Not_ready_outranks_RestartRequired()
            => Assert.Equal(UpdateButtonPhase.Synchronizing,
                Resolve(state: UpdateStatus.RestartRequired, isUpdateReady: false));

        [Fact] public void RestartRequired_outranks_offline()
            => Assert.Equal(UpdateButtonPhase.RestartRequired,
                Resolve(state: UpdateStatus.RestartRequired, isOnline: false));

        [Fact] public void Offline_outranks_Error()
            => Assert.Equal(UpdateButtonPhase.Offline,
                Resolve(state: UpdateStatus.Error, isOnline: false));

        [Fact] public void Offline_outranks_an_available_update()
            => Assert.Equal(UpdateButtonPhase.Offline,
                Resolve(state: UpdateStatus.UpdateAvailable, isOnline: false, isUpdateRequired: true));
    }
}
