using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Icon;
using Xunit;

namespace Icon.Tests
{
    /// <summary>
    /// The startup seed, and the reason a whole session's icons could vanish without one line of
    /// warning in the log.
    ///
    /// <para>
    /// The ribbon used to record its idempotency guard straight from the state snapshot, on the
    /// assumption that a ready state meant <c>ApplyInitialIcons</c> had painted. Those are two different
    /// facts read at two different instants: the icon lane publishes readiness from a background thread
    /// and <c>AddinState</c> writes the snapshot synchronously, so a prewarm that finishes in the few
    /// milliseconds between the apply attempt and the seed leaves the ribbon claiming to have applied a
    /// version it never touched. Every route afterwards answers NoChange, <c>ApplyAndAuditIcons</c> is
    /// never called again, and it is the ONLY painter of designer-declared controls — so every large
    /// button stays blank until Excel restarts.
    /// </para>
    /// <para>
    /// Measured, not theorised: in the one exposed session of 2026-08-11 the window closed at 18.743 and
    /// the publish landed at 18.748. Five milliseconds. Today's disk render cache is what made it
    /// reachable, collapsing the prewarm from 335-1054 ms to a handful.
    /// </para>
    /// </summary>
    public class StartupSeedTests
    {
        [Fact]
        public void Nothing_painted_means_nothing_is_tracked()
        {
            // THE DEFECT, stated once. The state says Cached and the version is known — and neither may
            // be recorded, because no control was touched.
            var seed = IconApplicationPolicy.SeedAfterStartup(
                applied: false, stateNow: IconSyncStatus.Cached, versionNow: "7Aug2026-b");

            Assert.Equal(IconSyncStatus.Idle, seed.Tracked);
            Assert.Null(seed.AppliedVersion);
        }

        [Fact]
        public void An_unpainted_seed_leaves_the_next_apply_free_to_run()
        {
            // The seed matters only through what Decide does with it, so assert that, not just the
            // struct. This is the exact call the very next state event makes.
            var seed = IconApplicationPolicy.SeedAfterStartup(false, IconSyncStatus.Cached, "7Aug2026-b");

            var decision = IconApplicationPolicy.Decide(
                previousTrackedStatus: seed.Tracked,
                lastAppliedVersion: seed.AppliedVersion,
                currentStatus: IconSyncStatus.Cached,
                currentVersion: "7Aug2026-b");

            Assert.True(decision.ShouldApply, "The ribbon painted nothing and then declined to paint.");
        }

        [Fact]
        public void The_status_is_what_poisons_it_not_the_version()
        {
            // Why the seed clears BOTH fields. Keeping the honest-looking "Cached" while nulling the
            // version is not enough: the Cached/UpToDate branch returns NoChange on the tracked status
            // ALONE. A half-fix here would look right and change nothing.
            var decision = IconApplicationPolicy.Decide(
                previousTrackedStatus: IconSyncStatus.Cached,
                lastAppliedVersion: null,
                currentStatus: IconSyncStatus.Cached,
                currentVersion: "7Aug2026-b");

            Assert.False(decision.ShouldApply);
        }

        [Fact]
        public void A_real_apply_is_recorded_so_it_is_not_repeated()
        {
            // The other half: the guard has to keep working. An apply that just happened must not be
            // repeated by the state event that follows it.
            var seed = IconApplicationPolicy.SeedAfterStartup(
                applied: true, stateNow: IconSyncStatus.Cached, versionNow: "7Aug2026-b");

            Assert.Equal(IconSyncStatus.Cached, seed.Tracked);
            Assert.Equal("7Aug2026-b", seed.AppliedVersion);

            var decision = IconApplicationPolicy.Decide(
                seed.Tracked, seed.AppliedVersion, IconSyncStatus.Cached, "7Aug2026-b");

            Assert.False(decision.ShouldApply, "The ribbon repainted icons it had just painted.");
        }

        [Theory]
        [InlineData(IconSyncStatus.Idle)]
        [InlineData(IconSyncStatus.Checking)]
        [InlineData(IconSyncStatus.Syncing)]
        [InlineData(IconSyncStatus.Error)]
        [InlineData(IconSyncStatus.Cached)]
        [InlineData(IconSyncStatus.UpToDate)]
        [InlineData(IconSyncStatus.Succeeded)]
        public void An_unpainted_startup_never_tracks_a_ready_state(IconSyncStatus stateNow)
        {
            // Whatever the lane reports at that instant. IsReady is what closes the door, so the seed
            // must never hand it a ready status when nothing was painted.
            var seed = IconApplicationPolicy.SeedAfterStartup(false, stateNow, "v1");

            Assert.False(IconApplicationPolicy.IsReady(seed.Tracked));
        }

        [Fact]
        public void A_new_version_still_applies_over_a_painted_seed()
        {
            // The guard must be idempotency, not paralysis: a genuinely new manifest still repaints.
            var seed = IconApplicationPolicy.SeedAfterStartup(true, IconSyncStatus.Cached, "7Aug2026-b");

            var decision = IconApplicationPolicy.Decide(
                seed.Tracked, seed.AppliedVersion, IconSyncStatus.Succeeded, "9Aug2026-a");

            Assert.True(decision.ShouldApply);
        }
    }
}
