using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Icon;
using Xunit;

namespace Icon.Tests
{
    // Full decision-matrix coverage for IconApplicationPolicy.Decide — the pure state machine that
    // drives whether mbiXRibbon re-applies icons. The class header documents two post-ship hotfixes
    // (HOTFIX 2: NoChange must not clobber the guards; HOTFIX 3: UpToDate→intermediate→UpToDate at the
    // same version must be a no-op). Each hotfix has an explicit regression test below so those bugs
    // cannot silently return.
    public class IconApplicationPolicyTests
    {
        // ── IsReady ────────────────────────────────────────────────
        [Theory]
        [InlineData(IconSyncStatus.Succeeded, true)]
        [InlineData(IconSyncStatus.UpToDate, true)]
        [InlineData(IconSyncStatus.Cached, true)]
        [InlineData(IconSyncStatus.Idle, false)]
        [InlineData(IconSyncStatus.Checking, false)]
        [InlineData(IconSyncStatus.Syncing, false)]
        [InlineData(IconSyncStatus.Error, false)]
        public void IsReady_true_only_for_terminal_ready_states(IconSyncStatus status, bool expected)
        {
            Assert.Equal(expected, IconApplicationPolicy.IsReady(status));
        }

        // ── Succeeded ──────────────────────────────────────────────
        [Fact]
        public void Succeeded_first_time_applies_and_tracks_new_version()
        {
            var d = IconApplicationPolicy.Decide(
                previousTrackedStatus: IconSyncStatus.Idle,
                lastAppliedVersion: null,
                currentStatus: IconSyncStatus.Succeeded,
                currentVersion: "1.2");

            Assert.True(d.ShouldApply);
            Assert.True(d.UpdateTrackedState);
            Assert.Equal(IconSyncStatus.Succeeded, d.NewTrackedStatus);
            Assert.Equal("1.2", d.NewTrackedVersion);
            Assert.Equal("New version downloaded", d.Reason);
        }

        [Fact]
        public void Succeeded_when_already_ready_and_same_version_is_noop_idempotency_guard()
        {
            var d = IconApplicationPolicy.Decide(
                previousTrackedStatus: IconSyncStatus.Succeeded,
                lastAppliedVersion: "3.0",
                currentStatus: IconSyncStatus.Succeeded,
                currentVersion: "3.0");

            Assert.False(d.ShouldApply);
            // HOTFIX 2: a NoChange decision must NOT overwrite the tracked guards.
            Assert.False(d.UpdateTrackedState);
        }

        [Fact]
        public void Succeeded_when_ready_but_different_version_reapplies()
        {
            var d = IconApplicationPolicy.Decide(
                previousTrackedStatus: IconSyncStatus.UpToDate,
                lastAppliedVersion: "3.0",
                currentStatus: IconSyncStatus.Succeeded,
                currentVersion: "3.1");

            Assert.True(d.ShouldApply);
            Assert.True(d.UpdateTrackedState);
            Assert.Equal("3.1", d.NewTrackedVersion);
            Assert.Equal("New version downloaded", d.Reason);
        }

        [Fact]
        public void Succeeded_after_intermediate_state_same_version_reapplies_with_transition_reason()
        {
            // previous state is NOT ready (we passed through Syncing), but the version matches what
            // was last applied — the ribbon still needs a fresh apply after the intermediate churn.
            var d = IconApplicationPolicy.Decide(
                previousTrackedStatus: IconSyncStatus.Syncing,
                lastAppliedVersion: "2.0",
                currentStatus: IconSyncStatus.Succeeded,
                currentVersion: "2.0");

            Assert.True(d.ShouldApply);
            Assert.Equal("Re-apply after transition through intermediate state", d.Reason);
        }

        // ── UpToDate ───────────────────────────────────────────────
        [Fact]
        public void UpToDate_when_already_ready_is_noop()
        {
            var d = IconApplicationPolicy.Decide(
                previousTrackedStatus: IconSyncStatus.Succeeded,
                lastAppliedVersion: "1.0",
                currentStatus: IconSyncStatus.UpToDate,
                currentVersion: "1.0");

            Assert.False(d.ShouldApply);
            Assert.False(d.UpdateTrackedState);
        }

        [Fact]
        public void UpToDate_not_ready_but_same_version_is_noop_hotfix3()
        {
            // HOTFIX 3: coming back from an intermediate state at the SAME already-applied version
            // means nothing changed on disk — must not trigger a redundant audit.
            var d = IconApplicationPolicy.Decide(
                previousTrackedStatus: IconSyncStatus.Checking,
                lastAppliedVersion: "1.0",
                currentStatus: IconSyncStatus.UpToDate,
                currentVersion: "1.0");

            Assert.False(d.ShouldApply);
            Assert.False(d.UpdateTrackedState);
        }

        [Fact]
        public void UpToDate_not_ready_new_version_applies_from_cached_manifest()
        {
            var d = IconApplicationPolicy.Decide(
                previousTrackedStatus: IconSyncStatus.Idle,
                lastAppliedVersion: null,
                currentStatus: IconSyncStatus.UpToDate,
                currentVersion: "5.0");

            Assert.True(d.ShouldApply);
            Assert.True(d.UpdateTrackedState);
            Assert.Equal(IconSyncStatus.UpToDate, d.NewTrackedStatus);
            Assert.Equal("5.0", d.NewTrackedVersion);
            Assert.Equal("Initial apply from cached manifest", d.Reason);
        }

        // ── Cached (D-2/I-1: same apply behavior as UpToDate; only the honest label differs) ──
        [Fact]
        public void Cached_not_ready_new_version_applies_from_cached_manifest_and_tracks_cached()
        {
            // A boot from local cache sets Cached — it MUST still apply the icons (like UpToDate),
            // otherwise the ribbon would render with no icons at startup.
            var d = IconApplicationPolicy.Decide(
                previousTrackedStatus: IconSyncStatus.Idle,
                lastAppliedVersion: null,
                currentStatus: IconSyncStatus.Cached,
                currentVersion: "5.0");

            Assert.True(d.ShouldApply);
            Assert.True(d.UpdateTrackedState);
            Assert.Equal(IconSyncStatus.Cached, d.NewTrackedStatus);
            Assert.Equal("5.0", d.NewTrackedVersion);
        }

        [Fact]
        public void Cached_when_already_ready_is_noop()
        {
            var d = IconApplicationPolicy.Decide(
                previousTrackedStatus: IconSyncStatus.UpToDate,
                lastAppliedVersion: "1.0",
                currentStatus: IconSyncStatus.Cached,
                currentVersion: "1.0");

            Assert.False(d.ShouldApply);
            Assert.False(d.UpdateTrackedState);
        }

        // ── Intermediate / non-ready states ────────────────────────
        [Theory]
        [InlineData(IconSyncStatus.Checking)]
        [InlineData(IconSyncStatus.Syncing)]
        [InlineData(IconSyncStatus.Error)]
        [InlineData(IconSyncStatus.Idle)]
        public void Intermediate_states_never_apply_but_track_status_and_preserve_version(IconSyncStatus status)
        {
            var d = IconApplicationPolicy.Decide(
                previousTrackedStatus: IconSyncStatus.UpToDate,
                lastAppliedVersion: "4.2",
                currentStatus: status,
                currentVersion: "4.2");

            Assert.False(d.ShouldApply);
            Assert.True(d.UpdateTrackedState);
            Assert.Equal(status, d.NewTrackedStatus);
            // The applied version must be preserved so the next Ready transition compares correctly.
            Assert.Equal("4.2", d.NewTrackedVersion);
        }

        // ── Version-comparison edge cases ──────────────────────────
        [Fact]
        public void Succeeded_ready_but_null_version_is_not_same_version_so_applies()
        {
            // sameVersion requires a non-empty currentVersion; null vs null must NOT count as "same".
            var d = IconApplicationPolicy.Decide(
                previousTrackedStatus: IconSyncStatus.Succeeded,
                lastAppliedVersion: null,
                currentStatus: IconSyncStatus.Succeeded,
                currentVersion: null);

            Assert.True(d.ShouldApply);
        }

        [Fact]
        public void Version_comparison_is_ordinal_case_and_whitespace_sensitive()
        {
            // "1.0" vs "1.0 " differ → not same version → a Succeeded event re-applies.
            var d = IconApplicationPolicy.Decide(
                previousTrackedStatus: IconSyncStatus.Succeeded,
                lastAppliedVersion: "1.0",
                currentStatus: IconSyncStatus.Succeeded,
                currentVersion: "1.0 ");

            Assert.True(d.ShouldApply);
        }

        // ── NoChange factory ───────────────────────────────────────
        [Fact]
        public void NoChange_preserves_guards_and_carries_reason()
        {
            var d = IconApplyDecision.NoChange("because");

            Assert.False(d.ShouldApply);
            Assert.False(d.UpdateTrackedState);
            Assert.Null(d.NewTrackedVersion);
            Assert.Equal("because", d.Reason);
        }

        // ── Stateful walks (regression scenarios described in the file header) ──
        [Fact]
        public void Manual_sync_that_finds_nothing_new_does_not_double_apply()
        {
            // Sequence: applied v1 (ready) → Checking → UpToDate(v1). Only the very first apply counts;
            // the round-trip through Checking must not cause a second audit. This is the exact
            // "3 redundant audits per manual-sync-that-finds-nothing" bug HOTFIX 3 fixed.
            var status = IconSyncStatus.UpToDate;
            var version = "1.0";
            int applyCount = 0;

            void Step(IconSyncStatus newStatus, string newVersion)
            {
                var d = IconApplicationPolicy.Decide(status, version, newStatus, newVersion);
                if (d.ShouldApply) applyCount++;
                if (d.UpdateTrackedState)
                {
                    status = d.NewTrackedStatus;
                    version = d.NewTrackedVersion;
                }
            }

            Step(IconSyncStatus.Checking, "1.0");   // background check begins
            Step(IconSyncStatus.UpToDate, "1.0");    // nothing new

            Assert.Equal(0, applyCount);
            // Guards must still reflect the real applied version, not be clobbered to null.
            Assert.Equal("1.0", version);
        }

        [Fact]
        public void New_version_arriving_through_full_sync_cycle_applies_exactly_once()
        {
            // Idle → Checking → Syncing → Succeeded(v2): a single apply on Succeeded.
            var status = IconSyncStatus.Idle;
            string version = null;
            int applyCount = 0;

            void Step(IconSyncStatus newStatus, string newVersion)
            {
                var d = IconApplicationPolicy.Decide(status, version, newStatus, newVersion);
                if (d.ShouldApply) applyCount++;
                if (d.UpdateTrackedState)
                {
                    status = d.NewTrackedStatus;
                    version = d.NewTrackedVersion;
                }
            }

            Step(IconSyncStatus.Checking, "1.0");
            Step(IconSyncStatus.Syncing, "1.0");
            Step(IconSyncStatus.Succeeded, "2.0");

            Assert.Equal(1, applyCount);
            Assert.Equal(IconSyncStatus.Succeeded, status);
            Assert.Equal("2.0", version);
        }
    }
}
