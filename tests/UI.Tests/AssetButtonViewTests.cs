using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using mbiXaddin.Core.Assets;
using mbiXaddin.Core.UI;
using Xunit;

namespace UI.Tests
{
    // Regression guards for the Assets button captions (AssetButtonView). The button reports on files
    // fetched at runtime rather than shipped, so its states have to stay distinguishable: "nothing
    // downloaded yet" is not "up to date", and "the server said no" is not "you are offline".
    public class AssetButtonViewTests
    {
        // ── Count agreement ─────────────────────────────────────────────────────────────────────────

        [Theory]
        [InlineData(1, "1 Asset")]
        [InlineData(2, "2 Assets")]
        [InlineData(0, "0 Assets")]
        public void Count_agrees_with_its_noun(int n, string expected)
            => Assert.Equal(expected, AssetButtonView.Count(n, "Asset"));

        // ── Resting states ──────────────────────────────────────────────────────────────────────────

        [Fact]
        public void Unprovisioned_asks_for_the_download()
        {
            var s = AssetButtonView.Idle(null);
            Assert.Equal("Get Assets", s.View.Label);
            Assert.Equal(AssetStates.Unprovisioned, s.IconState);
            Assert.True(s.View.Enabled);
        }

        [Fact]
        public void Provisioned_reports_ready_and_names_the_version()
        {
            var s = AssetButtonView.Idle("9Aug2026");
            Assert.Equal("Assets Ready", s.View.Label);
            Assert.Equal(AssetStates.Ready, s.IconState);
            Assert.Contains("9Aug2026", s.SuperTip);
        }

        // An empty string is what a manifest with no Version deserializes to, and it means the same
        // thing as null: nothing has been fetched. Treating it as a version would show "Assets Ready"
        // for an install that has no files.
        [Fact]
        public void Empty_version_counts_as_unprovisioned()
            => Assert.Equal(AssetStates.Unprovisioned, AssetButtonView.Idle("").IconState);

        // ── Enabled discipline ──────────────────────────────────────────────────────────────────────

        [Fact]
        public void Checking_is_the_only_busy_state_and_it_disables()
        {
            var s = AssetButtonView.Checking();
            Assert.False(s.View.Enabled);
            Assert.Equal(AssetStates.Checking, s.IconState);
        }

        [Fact]
        public void Locked_disables_because_a_required_update_outranks_everything()
        {
            var s = AssetButtonView.Locked();
            Assert.False(s.View.Enabled);
            Assert.Equal(AssetStates.Locked, s.IconState);
        }

        // Offline is NOT a failure: the downloaded copies are still the answer, and the user must be
        // able to retry the moment the connection returns without restarting Excel.
        [Fact]
        public void Offline_stays_clickable()
        {
            var s = AssetButtonView.Offline();
            Assert.True(s.View.Enabled);
            Assert.Equal(AssetStates.Offline, s.IconState);
        }

        // ── Before the lane's turn ──
        //
        // The status at that moment is Idle, which genuinely means "no check has run yet" — and Idle
        // renders as Ready/Get, enabled. So the button sat there inviting a click in the first seconds
        // of a boot, before its own lane had even started.

        [Fact]
        public void Before_its_lane_runs_the_button_is_disabled()
        {
            var s = AssetButtonView.From(AssetSyncStatus.Idle, blocked: false, version: null, ready: false);
            Assert.False(s.View.Enabled);
            Assert.Equal(AssetStates.Initializing, s.IconState);
        }

        [Fact]
        public void Before_its_lane_runs_a_provisioned_machine_still_waits()
        {
            // Having files already does not make a check safe to start — the boot check may be about to
            // run, and Idle would otherwise read "Assets Ready" and enable the button.
            var s = AssetButtonView.From(AssetSyncStatus.Idle, blocked: false, version: "9Aug2026", ready: false);
            Assert.False(s.View.Enabled);
            Assert.NotEqual("Assets Ready", s.View.Label);
        }

        [Fact]
        public void The_update_lock_still_outranks_the_boot_wait()
        {
            var s = AssetButtonView.From(AssetSyncStatus.Idle, blocked: true, version: null, ready: false);
            Assert.Equal(AssetStates.Locked, s.IconState);
        }

        [Fact]
        public void Once_the_lane_is_ready_the_button_behaves_as_before()
        {
            // The latch must gate the boot window only — it is a per-lane wait, not a permanent one.
            var s = AssetButtonView.From(AssetSyncStatus.Idle, blocked: false, version: "9Aug2026", ready: true);
            Assert.True(s.View.Enabled);
            Assert.Equal(AssetStates.Ready, s.IconState);
        }

        [Fact]
        public void Initializing_is_a_different_state_from_checking()
        {
            // "Not started" and "running" are different facts and must not share a caption, or the log
            // and the icon can no longer tell them apart.
            Assert.NotEqual(AssetButtonView.Checking().View.Label, AssetButtonView.Initializing().View.Label);
            Assert.NotEqual(AssetButtonView.Checking().IconState, AssetButtonView.Initializing().IconState);
        }

        // The tooltip used to say "the installed files are still in use" whatever the machine held. On
        // a machine that never downloaded them that describes files which do not exist — it tells a user
        // the feature is working when they have never received it, and there is nothing on screen that
        // would contradict it.
        [Fact]
        public void Offline_does_not_claim_files_are_in_use_when_none_were_downloaded()
        {
            var tip = AssetButtonView.Offline(localVersion: null).SuperTip;
            Assert.DoesNotContain("still in use", tip);
            Assert.Contains("not been downloaded", tip);
        }

        [Fact]
        public void Offline_names_the_installed_version_when_there_is_one()
        {
            var tip = AssetButtonView.Offline("9Aug2026").SuperTip;
            Assert.Contains("still in use", tip);
            Assert.Contains("9Aug2026", tip);
        }

        [Fact]
        public void CheckFailed_does_not_reassure_about_files_that_do_not_exist()
        {
            // "The installed files are untouched" is only reassuring if there is something to leave
            // untouched.
            var tip = AssetButtonView.CheckFailed("HTTP 500", localVersion: null).SuperTip;
            Assert.DoesNotContain("installed files are untouched", tip);
            Assert.Contains("Nothing has been downloaded", tip);
        }

        [Fact]
        public void The_offline_state_flows_the_version_through_From()
        {
            // Guards the wiring, not just the factory: From() must hand the version down, or the
            // honest branch above is unreachable in production.
            var provisioned = AssetButtonView.From(
                AssetSyncStatus.Offline, blocked: false, version: "9Aug2026");
            var bare = AssetButtonView.From(
                AssetSyncStatus.Offline, blocked: false, version: null);

            Assert.Contains("9Aug2026", provisioned.SuperTip);
            Assert.Contains("not been downloaded", bare.SuperTip);
        }

        [Fact]
        public void Every_outcome_except_checking_and_locked_stays_clickable()
        {
            foreach (var s in Outcomes().Where(x => x.IconState != AssetStates.Checking
                                                 && x.IconState != AssetStates.Locked))
                Assert.True(s.View.Enabled, $"state '{s.IconState}' must stay clickable so a retry is possible");
        }

        // ── Outcomes ────────────────────────────────────────────────────────────────────────────────

        [Fact]
        public void Updated_reports_the_count_and_the_new_version()
        {
            var s = AssetButtonView.Updated(3, "9Aug2026");
            Assert.Equal("3 Assets Updated", s.View.Label);
            Assert.Equal(AssetStates.Updated, s.IconState);
            Assert.Contains("9Aug2026", s.SuperTip);
        }

        [Fact]
        public void Updated_uses_the_singular_for_one_file()
            => Assert.Equal("1 Asset Updated", AssetButtonView.Updated(1, "v").View.Label);

        [Fact]
        public void Failed_says_the_previous_copies_survived()
        {
            var s = AssetButtonView.Failed(2);
            Assert.Equal("2 Assets Failed", s.View.Label);
            Assert.Equal(AssetStates.Failed, s.IconState);
            Assert.Contains("untouched", s.SuperTip, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void CheckFailed_surfaces_the_reason_when_there_is_one()
            => Assert.Contains("HTTP 404", AssetButtonView.CheckFailed("HTTP 404").SuperTip);

        // A null/blank reason must still produce a usable sentence rather than a dangling fragment —
        // exceptions do sometimes arrive with an empty Message.
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void CheckFailed_without_a_reason_still_reads_as_a_sentence(string reason)
        {
            var tip = AssetButtonView.CheckFailed(reason).SuperTip;
            Assert.False(string.IsNullOrWhiteSpace(tip));
            Assert.DoesNotContain("  ", tip);
        }

        [Fact]
        public void UpToDate_is_distinct_from_updated()
        {
            var up = AssetButtonView.UpToDate("v1");
            Assert.Equal(AssetStates.UpToDate, up.IconState);
            Assert.NotEqual(AssetButtonView.Updated(1, "v1").View.Label, up.View.Label);
        }

        // ── Cross-cutting invariants ────────────────────────────────────────────────────────────────

        // The Data split-button sits in the same ribbon group and already owns the word "data" for the
        // sync pipeline ("Syncing Data...", "Data Updated"). Two neighbouring buttons both reporting on
        // "data" read as one feature misbehaving rather than two features working.
        [Fact]
        public void No_caption_says_data()
        {
            foreach (var s in Outcomes())
            {
                Assert.DoesNotContain("data", s.View.Label, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("data", s.View.ScreenTip, StringComparison.OrdinalIgnoreCase);
            }
        }

        [Fact]
        public void Every_state_produced_is_declared_in_AssetStates()
        {
            var declared = typeof(AssetStates)
                .GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(f => f.IsLiteral && f.FieldType == typeof(string))
                .Select(f => (string)f.GetRawConstantValue())
                .ToHashSet(StringComparer.Ordinal);

            foreach (var s in Outcomes())
                Assert.True(declared.Contains(s.IconState),
                    $"'{s.IconState}' is produced but not declared in AssetStates, so icons_map.json is never checked for it");
        }

        [Fact]
        public void Every_state_has_a_label_a_screentip_and_a_supertip()
        {
            foreach (var s in Outcomes())
            {
                Assert.False(string.IsNullOrWhiteSpace(s.View.Label));
                Assert.False(string.IsNullOrWhiteSpace(s.View.ScreenTip));
                Assert.False(string.IsNullOrWhiteSpace(s.SuperTip));
            }
        }

        // ── From(): the ladder the command actually calls ────────────────────────────────────────────

        // Branch ORDER is the specification. These pin it, because a reordering compiles fine and fails
        // only in a way a user notices: a locked button that still looks clickable, or an outcome
        // caption painted over a check that is still running.
        [Fact]
        public void From_blocked_outranks_every_status()
        {
            foreach (AssetSyncStatus s in Enum.GetValues(typeof(AssetSyncStatus)))
            {
                var v = AssetButtonView.From(s, blocked: true, version: "v1", downloaded: 5, failed: 2);
                Assert.Equal(AssetStates.Locked, v.IconState);
                Assert.False(v.View.Enabled, $"blocked must disable, but status '{s}' came back clickable");
            }
        }

        [Theory]
        [InlineData(AssetSyncStatus.Checking, AssetStates.Checking)]
        [InlineData(AssetSyncStatus.Offline, AssetStates.Offline)]
        [InlineData(AssetSyncStatus.Error, AssetStates.Failed)]
        [InlineData(AssetSyncStatus.UpToDate, AssetStates.UpToDate)]
        [InlineData(AssetSyncStatus.Idle, AssetStates.Ready)]
        public void From_maps_each_status_to_its_state(AssetSyncStatus status, string expected)
            => Assert.Equal(expected, AssetButtonView.From(status, blocked: false, version: "v1").IconState);

        [Fact]
        public void From_idle_without_a_version_is_unprovisioned()
            => Assert.Equal(AssetStates.Unprovisioned,
                AssetButtonView.From(AssetSyncStatus.Idle, blocked: false, version: null).IconState);

        [Fact]
        public void From_succeeded_reports_the_download_when_nothing_failed()
        {
            var v = AssetButtonView.From(AssetSyncStatus.Succeeded, blocked: false, version: "v2", downloaded: 3);
            Assert.Equal(AssetStates.Updated, v.IconState);
            Assert.Equal("3 Assets Updated", v.View.Label);
        }

        // A partial failure is still a Succeeded pass. The failure is the half the user must act on,
        // so it wins the caption even though files did move.
        [Fact]
        public void From_succeeded_with_failures_reports_the_failure()
        {
            var v = AssetButtonView.From(AssetSyncStatus.Succeeded, blocked: false, version: "v2", downloaded: 3, failed: 1);
            Assert.Equal(AssetStates.Failed, v.IconState);
            Assert.Equal("1 Asset Failed", v.View.Label);
        }

        [Fact]
        public void From_error_carries_the_reason_into_the_supertip()
            => Assert.Contains("HTTP 404",
                AssetButtonView.From(AssetSyncStatus.Error, blocked: false, version: "v1", error: "HTTP 404").SuperTip);

        // Checking is the only unblocked status that may disable. If a new status ever disables without
        // the caller expecting it, the button goes dead with no way back.
        [Fact]
        public void From_disables_only_while_checking()
        {
            foreach (AssetSyncStatus s in Enum.GetValues(typeof(AssetSyncStatus)))
            {
                var v = AssetButtonView.From(s, blocked: false, version: "v1");
                Assert.Equal(s != AssetSyncStatus.Checking, v.View.Enabled);
            }
        }

        [Fact]
        public void From_covers_every_declared_status()
        {
            foreach (AssetSyncStatus s in Enum.GetValues(typeof(AssetSyncStatus)))
            {
                var v = AssetButtonView.From(s, blocked: false, version: "v1");
                Assert.False(string.IsNullOrWhiteSpace(v.View.Label), $"status '{s}' produced no label");
                Assert.False(string.IsNullOrWhiteSpace(v.IconState), $"status '{s}' produced no icon state");
            }
        }

        /// <summary>Every state the button can reach, so the invariants above cannot miss one.</summary>
        private static IEnumerable<AssetButtonState> Outcomes() => new[]
        {
            AssetButtonView.Locked(),
            AssetButtonView.Idle(null),
            AssetButtonView.Idle("9Aug2026"),
            AssetButtonView.Checking(),
            AssetButtonView.Offline(),
            AssetButtonView.CheckFailed("boom"),
            AssetButtonView.Failed(2),
            AssetButtonView.Updated(3, "9Aug2026"),
            AssetButtonView.UpToDate("9Aug2026"),
        };
    }
}
