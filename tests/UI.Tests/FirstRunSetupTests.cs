using System;
using System.Linq;
using mbiXaddin.Core;
using mbiXaddin.Core.Setup;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// The decisions behind the first-run setup group (issue #30), proven without a ribbon.
    ///
    /// <para>
    /// The owner's rulings these tests hold in place (issue #30 and the review of 2026-12-01):
    /// setup is finished only when everything the add-in must download has arrived (decision 2), and
    /// assets are not part of that yet (2B); a failure is progress that stopped (decision 3) and it keeps
    /// the full ribbon hidden behind a Retry (decision 1); a defect on the server that no retry can fix
    /// does not hold setup, a network failure does (3A); and a setup record, not the icon folder, says
    /// whether setup ever finished (1A).
    /// </para>
    /// </summary>
    public class FirstRunSetupTests
    {
        // ── The explicit list (decision 2, with 2B) ──

        [Fact]
        public void Setup_waits_for_icons_metadata_and_data_and_nothing_else()
        {
            Assert.Equal(
                new[] { SetupStep.Icons, SetupStep.Metadata, SetupStep.Data },
                SetupRequirements.Required.ToArray());
        }

        [Fact]
        public void Assets_are_not_a_setup_step_until_a_feature_reads_them()
        {
            // 2B: the asset manifest has no required/optional flag and nothing reads an asset yet, so the
            // largest single download on a weak link must not hold a new user's ribbon hostage.
            Assert.DoesNotContain("Asset", string.Join(",", Enum.GetNames(typeof(SetupStep))));
        }

        // ── Whether a start is a first run (1A) ──

        [Fact]
        public void A_fresh_install_needs_setup()
            => Assert.True(SetupRecordPolicy.NeedsSetup(SetupRecord.Missing, hasLocalIconSet: false));

        [Fact]
        public void An_install_from_before_the_record_existed_does_not_see_setup_again()
        {
            // Every install that ever finished an icon download predates the record. Showing them the
            // setup group on the first start after the update would lock existing users out on a weak link.
            Assert.False(SetupRecordPolicy.NeedsSetup(SetupRecord.Missing, hasLocalIconSet: true));
            Assert.True(SetupRecordPolicy.IsLegacyInstall(SetupRecord.Missing, hasLocalIconSet: true));
        }

        [Fact]
        public void Closing_Excel_mid_setup_resumes_setup_even_though_the_icons_already_arrived()
        {
            // The case the old icon-folder rule got wrong: icons in, data not, Excel closed. The next start
            // opened the full ribbon with no data.
            var interrupted = SetupRecord.Missing.Begin().WithStep(SetupStep.Icons);

            Assert.True(SetupRecordPolicy.NeedsSetup(interrupted, hasLocalIconSet: true));
            Assert.False(SetupRecordPolicy.IsLegacyInstall(interrupted, hasLocalIconSet: true));
        }

        [Fact]
        public void A_finished_setup_is_never_shown_again_even_if_the_icon_folder_is_gone()
            => Assert.False(SetupRecordPolicy.NeedsSetup(SetupRecord.Missing.Complete(), hasLocalIconSet: false));

        [Fact]
        public void The_legacy_rule_keys_on_HAVING_an_icon_set()
        {
            // Possession, not readiness: rendering finishes after the ribbon loads, and keying on it once
            // hid the whole ribbon on every launch (BootPresentation's history, kept as a test).
            var parameter = typeof(SetupRecordPolicy).GetMethod(nameof(SetupRecordPolicy.NeedsSetup))
                .GetParameters()[1];
            Assert.Equal("hasLocalIconSet", parameter.Name);
        }

        [Fact]
        public void The_record_round_trips_with_its_completed_steps()
        {
            var record = SetupRecord.Missing.Begin().WithStep(SetupStep.Icons).WithStep(SetupStep.Metadata);

            var back = SetupRecord.Parse(record.Serialize());

            Assert.Equal(SetupRecordState.InProgress, back.State);
            Assert.Equal(new[] { SetupStep.Icons, SetupStep.Metadata }, back.CompletedSteps.OrderBy(s => s).ToArray());
            Assert.Equal(SetupRecordState.Complete, SetupRecord.Parse(record.Complete().Serialize()).State);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("not json")]
        [InlineData("{\"State\":\"Exploded\"}")]
        [InlineData("<html>captive portal</html>")]
        public void A_missing_or_unreadable_record_reads_as_missing(string text)
        {
            // Missing hands the decision to the legacy rule, which is the safe answer both ways: an old
            // install keeps its ribbon, a fresh one still gets set up.
            Assert.Equal(SetupRecordState.Missing, SetupRecord.Parse(text).State);
        }

        [Fact]
        public void Adding_a_step_twice_records_it_once()
        {
            var record = SetupRecord.Missing.Begin().WithStep(SetupStep.Data).WithStep(SetupStep.Data);
            Assert.Single(record.CompletedSteps);
        }

        // ── Failure means progress stopped (decision 3) ──

        [Fact]
        public void The_starting_thresholds_are_the_ones_the_owner_proposed()
        {
            Assert.Equal(TimeSpan.FromSeconds(30), SetupWatchdog.NoProgressLimit);
            Assert.Equal(TimeSpan.FromMinutes(3), SetupWatchdog.Ceiling);
        }

        [Fact]
        public void A_slow_download_that_keeps_moving_is_not_a_failure()
        {
            // 2.5 minutes in, last byte 2 seconds ago: slow, not stuck. The old fixed 30 s backstop and the
            // 50 s pipeline timeout both called this a failure.
            Assert.Equal(SetupWatchdogVerdict.KeepWaiting,
                SetupWatchdog.Evaluate(sinceStart: TimeSpan.FromSeconds(150), sinceProgress: TimeSpan.FromSeconds(2)));
        }

        [Fact]
        public void Thirty_seconds_without_a_byte_or_a_file_is_a_failure()
        {
            Assert.Equal(SetupWatchdogVerdict.KeepWaiting,
                SetupWatchdog.Evaluate(TimeSpan.FromSeconds(40), TimeSpan.FromSeconds(29.9)));
            Assert.Equal(SetupWatchdogVerdict.NoProgress,
                SetupWatchdog.Evaluate(TimeSpan.FromSeconds(40), TimeSpan.FromSeconds(30)));
        }

        [Fact]
        public void The_ceiling_ends_setup_even_while_bytes_still_trickle_in()
            => Assert.Equal(SetupWatchdogVerdict.TookTooLong,
                SetupWatchdog.Evaluate(TimeSpan.FromMinutes(3), TimeSpan.FromSeconds(1)));

        [Fact]
        public void When_both_limits_are_crossed_the_ceiling_is_the_reason_given()
            => Assert.Equal(SetupWatchdogVerdict.TookTooLong,
                SetupWatchdog.Evaluate(TimeSpan.FromMinutes(4), TimeSpan.FromMinutes(1)));

        // ── A defect on the server does not hold setup; a network failure does (3A) ──

        [Theory]
        [InlineData(404)]
        [InlineData(410)]
        public void Not_found_on_the_server_is_permanent(int status)
            => Assert.True(DownloadFailure.IsPermanent(status));

        [Theory]
        [InlineData(0)]     // no response at all
        [InlineData(403)]   // GitHub answers rate limits and blocks with 403: not proof the file is gone
        [InlineData(408)]
        [InlineData(429)]
        [InlineData(500)]
        [InlineData(502)]
        [InlineData(503)]
        public void Everything_else_is_worth_a_retry(int status)
            => Assert.False(DownloadFailure.IsPermanent(status));

        // ── What "arrived" means for each step ──

        [Theory]
        [InlineData(IconSyncStatus.Succeeded)]
        [InlineData(IconSyncStatus.UpToDate)]
        public void Icons_arrived_when_the_lane_finished_with_nothing_left_to_retry(IconSyncStatus state)
            => Assert.True(SetupStepRules.IconsArrived(state, retryableFailures: 0));

        [Fact]
        public void A_partial_icon_download_cut_by_the_network_has_not_arrived()
        {
            // The icon lane ends Succeeded on a partial download by design (it applies what it got). On a
            // first run the files that timed out are exactly what setup is waiting for.
            Assert.False(SetupStepRules.IconsArrived(IconSyncStatus.Succeeded, retryableFailures: 3));
        }

        [Theory]
        [InlineData(IconSyncStatus.Idle)]      // skipped: offline
        [InlineData(IconSyncStatus.Checking)]
        [InlineData(IconSyncStatus.Syncing)]
        [InlineData(IconSyncStatus.Cached)]    // the server was not reached this session
        [InlineData(IconSyncStatus.Error)]
        public void Icons_in_any_other_state_have_not_arrived(IconSyncStatus state)
            => Assert.False(SetupStepRules.IconsArrived(state, retryableFailures: 0));

        [Fact]
        public void Metadata_arrived_once_the_registry_holds_a_table()
        {
            Assert.False(SetupStepRules.MetadataArrived(registeredEntities: 0));
            Assert.True(SetupStepRules.MetadataArrived(registeredEntities: 17));
        }

        private static DataRunFacts Data(
            bool running = false, bool hasReport = true, bool aborted = false,
            bool withheld = false, int retryable = 0)
            => new DataRunFacts(running, hasReport, aborted, withheld, retryable);

        [Fact]
        public void Data_arrived_when_a_finished_run_left_nothing_worth_retrying()
            => Assert.True(SetupStepRules.DataArrived(Data()));

        [Fact]
        public void A_source_broken_on_the_server_does_not_hold_setup()
        {
            // 3A: the producer counts a 404 or an empty link as permanent, so it is not retryable here.
            // Retry cannot repair a publishing mistake, and holding on it locks every new install out.
            Assert.True(SetupStepRules.DataArrived(Data(retryable: 0)));
        }

        [Theory]
        [InlineData(true, true, false, false, 0)]    // still running
        [InlineData(false, false, false, false, 0)]  // no report from this attempt
        [InlineData(false, true, true, false, 0)]    // aborted (metadata failed)
        [InlineData(false, true, false, true, 0)]    // withheld: licence unknown
        [InlineData(false, true, false, false, 2)]   // two sources cut by the network
        public void Data_has_not_arrived(bool running, bool hasReport, bool aborted, bool withheld, int retryable)
            => Assert.False(SetupStepRules.DataArrived(Data(running, hasReport, aborted, withheld, retryable)));

        // ── Why setup did not finish ──

        [Fact]
        public void An_offline_machine_is_told_so_first()
        {
            // The most actionable cause outranks "no progress": the fix is the cable, not patience.
            Assert.Equal(SetupFailureCause.Offline,
                SetupStepRules.CauseOf(offline: true, watchdog: SetupWatchdogVerdict.NoProgress, dataWithheld: true));
        }

        [Fact]
        public void Progress_that_stopped_is_named_before_what_it_stopped_on()
        {
            Assert.Equal(SetupFailureCause.NoProgress,
                SetupStepRules.CauseOf(false, SetupWatchdogVerdict.NoProgress, dataWithheld: true));
            Assert.Equal(SetupFailureCause.TookTooLong,
                SetupStepRules.CauseOf(false, SetupWatchdogVerdict.TookTooLong, dataWithheld: false));
        }

        [Fact]
        public void A_licence_that_never_answered_is_its_own_cause()
            => Assert.Equal(SetupFailureCause.LicenceUnverified,
                SetupStepRules.CauseOf(false, SetupWatchdogVerdict.KeepWaiting, dataWithheld: true));

        [Fact]
        public void Anything_else_is_a_failed_download()
            => Assert.Equal(SetupFailureCause.DownloadFailed,
                SetupStepRules.CauseOf(false, SetupWatchdogVerdict.KeepWaiting, dataWithheld: false));

        // ── One bar across every required step ──

        [Fact]
        public void The_bar_is_full_only_when_every_step_arrived()
        {
            Assert.Equal(100, SetupProgressMath.Percent(new[] { 1.0, 1.0, 1.0 }));
            Assert.Equal(99, SetupProgressMath.Percent(new[] { 1.0, 1.0, 0.999 }));
        }

        [Fact]
        public void Each_step_carries_an_equal_share()
        {
            Assert.Equal(0, SetupProgressMath.Percent(new[] { 0.0, 0.0, 0.0 }));
            Assert.Equal(33, SetupProgressMath.Percent(new[] { 1.0, 0.0, 0.0 }));
            Assert.Equal(50, SetupProgressMath.Percent(new[] { 1.0, 0.5, 0.0 }));
        }

        [Fact]
        public void A_step_that_has_not_arrived_never_counts_as_complete()
        {
            // 45 of 45 files counted but the lane has not finished yet: the step stays short of full, so
            // the bar can never read 100% while the ribbon is still hidden.
            Assert.True(SetupProgressMath.Fraction(arrived: false, done: 45, total: 45) < 1.0);
            Assert.Equal(1.0, SetupProgressMath.Fraction(arrived: true, done: 0, total: 0));
            Assert.Equal(0.0, SetupProgressMath.Fraction(arrived: false, done: 0, total: 0));
            Assert.Equal(0.5, SetupProgressMath.Fraction(arrived: false, done: 7, total: 14));
        }

        [Fact]
        public void A_stale_total_cannot_push_a_step_past_full_or_below_empty()
        {
            Assert.True(SetupProgressMath.Fraction(false, done: 60, total: 45) < 1.0);
            Assert.Equal(0.0, SetupProgressMath.Fraction(false, done: -3, total: 45));
        }

        [Fact]
        public void The_bar_never_moves_backwards_within_an_attempt()
        {
            Assert.Equal(40, SetupProgressMath.Monotonic(previous: 40, next: 33));
            Assert.Equal(41, SetupProgressMath.Monotonic(previous: 40, next: 41));
        }
    }
}
