using System;
using System.Globalization;
using System.Linq;
using mbiXaddin.Core;
using mbiXaddin.Core.Setup;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// The decisions the setup coordinator used to make inline (merge gate on #79, should fix: its header said
    /// it decided nothing, while "arrived", "finished", the bar, the tick's outcome, the retry plan, the
    /// automatic retry and "progress" all lived in a file no test compiles). Each is here now, proven without
    /// Office, and the coordinator only gathers the facts and applies these (FirstRunSetupWiringGuardTests
    /// holds that wiring).
    /// </summary>
    public class SetupSessionTests
    {
        private static readonly SetupRecord Fresh = SetupRecord.Missing.Begin();

        private static DataRunFacts DataDone() => new DataRunFacts(false, true, false, false, 0);

        private static SetupProgress Seen(
            SetupRecord record = null, ConnectivityStatus connectivity = ConnectivityStatus.Online,
            IconSyncStatus icons = IconSyncStatus.Syncing, int iconsDone = 0, int iconsTotal = 0, int iconRetryable = 0,
            int tables = 0, DataRunFacts data = default(DataRunFacts), int dataDone = 0, int dataTotal = 0)
            => SetupProgress.Of(new SetupObservation(record ?? Fresh, connectivity, icons, iconsDone, iconsTotal,
                iconRetryable, tables, data, dataDone, dataTotal, dataState: "Running"));

        private static SetupProgress Everything() => Seen(icons: IconSyncStatus.Succeeded, tables: 6, data: DataDone());

        // ── What arrived: the live rule, or the record from an earlier start ──

        [Fact]
        public void Each_step_arrives_by_its_own_rule()
        {
            var progress = Seen(icons: IconSyncStatus.UpToDate, tables: 1, data: DataDone());

            Assert.True(progress.Arrived(SetupStep.Icons));
            Assert.True(progress.Arrived(SetupStep.Metadata));
            Assert.True(progress.Arrived(SetupStep.Data));
        }

        [Fact]
        public void Nothing_has_arrived_while_every_lane_is_still_running()
        {
            var progress = Seen(icons: IconSyncStatus.Syncing, tables: 0,
                data: new DataRunFacts(true, false, false, false, 0));

            Assert.DoesNotContain(SetupRequirements.Required, progress.Arrived);
        }

        [Fact]
        public void A_step_the_record_already_holds_has_arrived_whatever_its_lane_says_now()
        {
            // A resumed setup: the icons came down on an earlier start, and this start's icon lane is idle.
            var record = Fresh.WithStep(SetupStep.Icons).WithStep(SetupStep.Metadata).WithStep(SetupStep.Data);
            var progress = Seen(record, icons: IconSyncStatus.Idle, tables: 0, data: default(DataRunFacts));

            Assert.True(progress.AllArrived);
        }

        [Fact]
        public void Icons_cut_off_by_the_network_have_not_arrived()
            => Assert.False(Seen(icons: IconSyncStatus.Succeeded, iconRetryable: 3).Arrived(SetupStep.Icons));

        [Fact]
        public void A_withheld_data_run_has_not_arrived_and_says_why()
        {
            var progress = Seen(data: new DataRunFacts(false, true, false, true, 0));

            Assert.False(progress.Arrived(SetupStep.Data));
            Assert.True(progress.DataWithheld);
        }

        // ── Finished is the list, and nothing else (ruling 2) ──

        [Fact]
        public void Finished_only_when_every_listed_step_arrived()
        {
            Assert.True(Everything().AllArrived);
            Assert.False(Seen(icons: IconSyncStatus.Succeeded, tables: 6).AllArrived);
            Assert.False(Seen(tables: 6, data: DataDone()).AllArrived);
            Assert.False(Seen(icons: IconSyncStatus.Succeeded, data: DataDone()).AllArrived);
        }

        [Fact]
        public void The_missing_steps_are_named_in_the_lists_order()
            => Assert.Equal(new[] { SetupStep.Icons, SetupStep.Data }, Seen(tables: 6).Missing.ToArray());

        [Fact]
        public void Every_step_has_an_arrival_rule_a_share_of_the_bar_and_a_lane()
        {
            // The wedge the merge gate on #79 named: a step added to the list with no rule here would throw on
            // every tick - the watchdog swallows the throw, so setup would neither finish nor fail. A new step
            // fails THIS test instead, before it ships.
            var progress = Everything();
            foreach (SetupStep step in Enum.GetValues(typeof(SetupStep)))
            {
                progress.Arrived(step);
                double share = progress.Fraction(step);
                Assert.InRange(share, 0.0, 1.0);
                SetupSession.LaneOf(step);
            }
        }

        // ── The bar ──

        [Fact]
        public void The_bar_averages_each_steps_share_across_the_list()
        {
            // Icons half done, metadata in, data not started: (0.5 + 1 + 0) / 3 = 50 %.
            Assert.Equal(50, Seen(iconsDone: 10, iconsTotal: 20, tables: 4).Percent);
        }

        [Fact]
        public void Metadata_adds_to_the_bar_only_once_it_arrived()
        {
            // No table registered yet: (0.5 + 0 + 0) / 3 = 16 %, not the 50 % a full metadata share would show.
            Assert.Equal(0.0, Seen(tables: 0).Fraction(SetupStep.Metadata));
            Assert.Equal(16, Seen(iconsDone: 10, iconsTotal: 20, tables: 0).Percent);
        }

        [Fact]
        public void The_data_download_moves_the_bar_while_it_runs()
        {
            // Icons and metadata in, the data lane part way: (1 + 1 + done/total) / 3. A bar that held at two thirds
            // for the whole download, the longest step on a weak link, gave no sign that setup was still working
            // (merge gate on #108, T5).
            Assert.Equal(83, Seen(icons: IconSyncStatus.Succeeded, tables: 6, dataDone: 5, dataTotal: 10).Percent);
            Assert.Equal(96, Seen(icons: IconSyncStatus.Succeeded, tables: 6, dataDone: 9, dataTotal: 10).Percent);
        }

        [Fact]
        public void The_bar_reads_100_only_once_everything_arrived()
        {
            Assert.Equal(100, Everything().Percent);
            // Every counter full, nothing ARRIVED yet: the icon lane is still writing its manifest.
            // (0.99 + 1 + 0.99) / 3: a counter that is full but not arrived holds at 99 %.
            Assert.Equal(99, Seen(iconsDone: 20, iconsTotal: 20, tables: 6, dataDone: 9, dataTotal: 9).Percent);
        }

        [Fact]
        public void An_attempt_opens_at_the_steps_the_record_already_holds()
        {
            // Each held step counts whole, and nothing from the live counters, which still describe the attempt
            // before. The coordinator seeded this inline, where a slip pinned every attempt's bar at 100 % for the
            // whole attempt (merge gate on #79).
            Assert.Equal(0, SetupSession.OpeningPercent(Fresh));
            Assert.Equal(0, SetupSession.OpeningPercent(null));
            Assert.Equal(33, SetupSession.OpeningPercent(Fresh.WithStep(SetupStep.Icons)));
            Assert.Equal(66, SetupSession.OpeningPercent(Fresh.WithStep(SetupStep.Icons).WithStep(SetupStep.Metadata)));
        }

        // ── Offline is only what the probe concluded ──

        [Theory]
        [InlineData(ConnectivityStatus.Offline, true)]
        [InlineData(ConnectivityStatus.Unknown, false)]
        [InlineData(ConnectivityStatus.Checking, false)]
        [InlineData(ConnectivityStatus.Online, false)]
        public void Offline_is_a_concluded_probe_never_an_unfinished_one(ConnectivityStatus status, bool offline)
            => Assert.Equal(offline, Seen(connectivity: status).Offline);

        // ── One tick of the watchdog ──

        [Fact]
        public void Everything_arrived_succeeds_even_on_the_tick_the_ceiling_is_crossed()
            => Assert.Equal(SetupTickAction.Succeed, SetupSession.OnTick(Everything(), SetupWatchdogVerdict.TookTooLong, 90).Action);

        [Theory]
        [InlineData(SetupWatchdogVerdict.NoProgress, SetupFailureCause.NoProgress)]
        [InlineData(SetupWatchdogVerdict.TookTooLong, SetupFailureCause.TookTooLong)]
        public void A_stopped_watchdog_fails_with_its_cause(SetupWatchdogVerdict verdict, SetupFailureCause cause)
        {
            var tick = SetupSession.OnTick(Seen(tables: 6), verdict, 33);

            Assert.Equal(SetupTickAction.Fail, tick.Action);
            Assert.Equal(cause, tick.Cause);
        }

        [Fact]
        public void A_machine_proven_offline_fails_as_offline_whatever_stopped_it()
            => Assert.Equal(SetupFailureCause.Offline,
                SetupSession.OnTick(Seen(connectivity: ConnectivityStatus.Offline), SetupWatchdogVerdict.NoProgress, 0).Cause);

        [Fact]
        public void While_the_watchdog_waits_the_attempt_keeps_running_and_the_bar_never_moves_back()
        {
            var tick = SetupSession.OnTick(Seen(iconsDone: 1, iconsTotal: 10), SetupWatchdogVerdict.KeepWaiting, shownPercent: 60);

            Assert.Equal(SetupTickAction.KeepRunning, tick.Action);
            Assert.Equal(60, tick.Percent);   // the facts read 3 %: a lane reset its counter, the bar keeps 60

            // ...and it does move forward.
            Assert.Equal(50, SetupSession.OnTick(Seen(iconsDone: 10, iconsTotal: 20, tables: 4),
                SetupWatchdogVerdict.KeepWaiting, shownPercent: 10).Percent);
        }

        [Fact]
        public void A_withheld_licence_does_not_end_an_attempt_the_watchdog_still_waits_on()
            => Assert.Equal(SetupTickAction.KeepRunning,
                SetupSession.OnTick(Seen(data: new DataRunFacts(false, true, false, true, 0)), SetupWatchdogVerdict.KeepWaiting, 0).Action);

        // ── The lanes finished: what did not arrive, will not ──

        [Fact]
        public void Lanes_that_finished_with_everything_in_succeed()
            => Assert.Equal(SetupTickAction.Succeed, SetupSession.OnLanesFinished(Everything()).Action);

        [Fact]
        public void Lanes_that_finished_short_fail_with_the_most_actionable_cause()
        {
            Assert.Equal(SetupFailureCause.Offline,
                SetupSession.OnLanesFinished(Seen(connectivity: ConnectivityStatus.Offline)).Cause);
            Assert.Equal(SetupFailureCause.LicenceUnverified,
                SetupSession.OnLanesFinished(Seen(data: new DataRunFacts(false, true, false, true, 0))).Cause);
            Assert.Equal(SetupFailureCause.DownloadFailed, SetupSession.OnLanesFinished(Seen(tables: 6)).Cause);
            Assert.Equal(SetupTickAction.Fail, SetupSession.OnLanesFinished(Seen(tables: 6)).Action);
        }

        // ── The boot reaching its lanes ──

        [Theory]
        [InlineData(SetupPhase.Succeeded, SetupBeginAction.Ignore)]
        [InlineData(SetupPhase.Failed, SetupBeginAction.StartFreshAttempt)]
        [InlineData(SetupPhase.Running, SetupBeginAction.StartNoProgressLimit)]
        public void Begin_watches_the_lanes_unless_setup_already_finished(SetupPhase phase, SetupBeginAction action)
        {
            // Failed: the ceiling ended the wait before the boot reached its lanes. They start anyway, so they
            // are watched as a fresh attempt instead of being ignored.
            Assert.Equal(action, SetupSession.OnBegin(phase));
        }

        // ── The attempt stopped: what the boot's lanes get (merge gate on #79: SuperviseAsync decided it inline) ──

        [Theory]
        [InlineData(SetupPhase.Succeeded, SetupStoppedLanes.FinishWithinTheOrdinaryBound)]
        [InlineData(SetupPhase.Failed, SetupStoppedLanes.Cancel)]
        [InlineData(SetupPhase.Running, SetupStoppedLanes.Cancel)]
        [InlineData(SetupPhase.NotNeeded, SetupStoppedLanes.Cancel)]
        public void Only_a_success_leaves_the_boots_lanes_to_finish(SetupPhase phase, SetupStoppedLanes lanes)
            => Assert.Equal(lanes, SetupSession.LanesAfterStop(phase));

        [Fact]
        public void Every_phase_has_an_answer_for_the_boots_lanes()
        {
            foreach (SetupPhase phase in Enum.GetValues(typeof(SetupPhase)))
                SetupSession.LanesAfterStop(phase);
        }

        // ── Retry ──

        [Theory]
        [InlineData(SetupPhase.Failed, true)]
        [InlineData(SetupPhase.Running, false)]
        [InlineData(SetupPhase.Succeeded, false)]
        [InlineData(SetupPhase.NotNeeded, false)]
        public void Only_a_failed_setup_can_be_retried(SetupPhase phase, bool can)
            => Assert.Equal(can, SetupSession.CanRetry(phase));

        [Fact]
        public void A_retry_runs_the_lane_of_each_missing_step_once()
        {
            Assert.Equal(new[] { SetupLane.Icons }, SetupSession.RetryLanes(Seen(tables: 6, data: DataDone())).ToArray());
            Assert.Equal(new[] { SetupLane.Data }, SetupSession.RetryLanes(Seen(icons: IconSyncStatus.Succeeded)).ToArray());
            Assert.Equal(new[] { SetupLane.Data }, SetupSession.RetryLanes(Seen(icons: IconSyncStatus.Succeeded, tables: 6)).ToArray());
            Assert.Equal(new[] { SetupLane.Icons, SetupLane.Data }, SetupSession.RetryLanes(Seen()).ToArray());
            Assert.Empty(SetupSession.RetryLanes(Everything()));
        }

        [Theory]
        [InlineData(ConnectivityStatus.Unknown, ConnectivityStatus.Online, SetupPhase.Failed, true)]
        [InlineData(ConnectivityStatus.Checking, ConnectivityStatus.Online, SetupPhase.Failed, true)]
        [InlineData(ConnectivityStatus.Offline, ConnectivityStatus.Online, SetupPhase.Failed, true)]
        [InlineData(ConnectivityStatus.Online, ConnectivityStatus.Online, SetupPhase.Failed, false)]
        [InlineData(ConnectivityStatus.Offline, ConnectivityStatus.Online, SetupPhase.Running, false)]
        [InlineData(ConnectivityStatus.Offline, ConnectivityStatus.Online, SetupPhase.Succeeded, false)]
        [InlineData(ConnectivityStatus.Online, ConnectivityStatus.Offline, SetupPhase.Failed, false)]
        [InlineData(ConnectivityStatus.Unknown, ConnectivityStatus.Checking, SetupPhase.Failed, false)]
        public void A_failed_setup_retries_by_itself_when_the_connection_comes_back(
            ConnectivityStatus before, ConnectivityStatus now, SetupPhase phase, bool retry)
            => Assert.Equal(retry, SetupSession.ShouldAutoRetry(before, now, phase));

        // ── The record and "progress" (ruling 3: file progress beside the byte meter) ──

        [Fact]
        public void Newly_arrived_steps_are_added_to_the_record()
        {
            var after = SetupSession.WithArrivals(Fresh, Seen(icons: IconSyncStatus.Succeeded, tables: 2));

            Assert.Equal(new[] { SetupStep.Icons, SetupStep.Metadata }, after.CompletedSteps.ToArray());
            Assert.True(SetupSession.ShouldPersist(Fresh, after));
        }

        [Fact]
        public void Nothing_new_leaves_the_same_record_so_nothing_is_written()
        {
            var record = Fresh.WithStep(SetupStep.Icons);

            var after = SetupSession.WithArrivals(record, Seen(record, icons: IconSyncStatus.Succeeded));

            Assert.Same(record, after);
            Assert.False(SetupSession.ShouldPersist(record, after));
        }

        [Fact]
        public void A_complete_record_is_never_rewritten_by_an_arrival()
        {
            var complete = Fresh.Complete();
            Assert.False(SetupSession.ShouldPersist(Fresh, complete));
        }

        // Merge gate on #80, second pass, should fix: a first run whose boot found no connection never reached Begin, so
        // its record was still missing when Retry downloaded. Icons cut off by the network leave a manifest on disk and no
        // step arrived, so nothing was written, and the next start took the manifest for an install that predates the
        // record. The coordinator now writes the record as begun before a retry downloads (FirstRunSetupWiringGuardTests);
        // this is why it has to.
        [Fact]
        public void A_partial_icon_set_with_nothing_arrived_is_resumed_only_from_a_record_written_as_begun()
        {
            var partial = Seen(SetupRecord.Missing, icons: IconSyncStatus.Succeeded, iconsDone: 7, iconsTotal: 10, iconRetryable: 3);

            var neverBegun = SetupSession.WithArrivals(SetupRecord.Missing, partial);
            Assert.False(SetupSession.ShouldPersist(SetupRecord.Missing, neverBegun));
            Assert.True(SetupRecordPolicy.IsLegacyInstall(neverBegun, hasLocalIconSet: true));

            var begun = SetupSession.WithArrivals(SetupRecord.Missing.Begin(), partial);
            Assert.False(SetupRecordPolicy.IsLegacyInstall(begun, hasLocalIconSet: true));
            Assert.True(SetupRecordPolicy.NeedsSetup(begun, hasLocalIconSet: true));
        }

        [Fact]
        public void Progress_is_any_counter_past_its_high_water_or_a_step_recorded()
        {
            var high = new SetupCounters(iconsDone: 5, dataDone: 2, registeredTables: 3);

            Assert.True(SetupSession.Moved(high, new SetupCounters(6, 2, 3), recordChanged: false));
            Assert.True(SetupSession.Moved(high, new SetupCounters(5, 3, 3), recordChanged: false));
            Assert.True(SetupSession.Moved(high, new SetupCounters(5, 2, 4), recordChanged: false));
            Assert.True(SetupSession.Moved(high, new SetupCounters(5, 2, 3), recordChanged: true));
            Assert.False(SetupSession.Moved(high, new SetupCounters(5, 2, 3), recordChanged: false));
        }

        [Fact]
        public void A_lane_that_resets_its_counter_is_not_progress_and_does_not_lower_the_high_water()
        {
            var high = new SetupCounters(iconsDone: 5, dataDone: 2, registeredTables: 3);
            var reset = new SetupCounters(0, 0, 0);

            Assert.False(SetupSession.Moved(high, reset, recordChanged: false));
            Assert.Equal(high, high.HighWater(reset));
            Assert.Equal(new SetupCounters(7, 2, 3), high.HighWater(new SetupCounters(7, 1, 0)));
        }

        // ── The connection rule Retry and the first-run boot share (#66) ──

        [Theory]
        [InlineData(ConnectivityStatus.Online, true)]
        [InlineData(ConnectivityStatus.Unknown, false)]
        [InlineData(ConnectivityStatus.Checking, false)]
        [InlineData(ConnectivityStatus.Offline, false)]
        public void Downloads_need_a_confirmed_connection(ConnectivityStatus status, bool can)
        {
            // IconService and SyncManager each skip their download unless the state is Online, so starting them
            // on an unfinished probe downloads nothing and fails setup with the wrong words.
            Assert.Equal(can, SetupConnectivity.CanDownload(status));
            Assert.Equal(!can, SetupConnectivity.ShouldProbeFirst(status));
        }

        [Fact]
        public void The_wait_for_a_verdict_outlasts_the_probe_and_matches_the_no_progress_limit()
        {
            // #66: the boot stopped waiting at 10 s for a probe whose decisive request may take 12 s
            // (NetworkMonitor.ProbeTimeout), so a slow but working connection read as offline. 30 s is the
            // limit setup already uses for "the connection has given out".
            Assert.Equal(SetupWatchdog.NoProgressLimit, SetupConnectivity.VerdictWait);
            Assert.True(SetupConnectivity.VerdictWait > TimeSpan.FromSeconds(12));
        }

        [Fact]
        public void No_confirmed_connection_stops_setup_as_offline()
        {
            // The boot and a Retry both stop this way after waiting for the probe's verdict; the coordinator named the
            // cause inline at both, where swapping it told the user "download failed" (merge gate on #108, A3).
            var tick = SetupSession.OnNoConfirmedConnection();

            Assert.Equal(SetupTickAction.Fail, tick.Action);
            Assert.Equal(SetupFailureCause.Offline, tick.Cause);
        }

        [Fact]
        public void The_grace_for_the_boots_lanes_leaves_a_retry_most_of_the_ceiling()
        {
            // A Retry spends the grace and the wait for the probe's verdict before its downloads start, under the
            // ceiling alone; together they must leave most of the ceiling for the downloads themselves.
            Assert.True(SetupSession.PreviousLanesGrace > TimeSpan.Zero);
            Assert.True(SetupSession.PreviousLanesGrace + SetupConnectivity.VerdictWait <= TimeSpan.FromTicks(SetupWatchdog.Ceiling.Ticks / 2));
        }

        // ── The log line ──

        [Fact]
        public void The_log_line_names_what_is_missing_and_why()
        {
            string line = Seen(connectivity: ConnectivityStatus.Offline, iconsDone: 3, iconsTotal: 9, iconRetryable: 2,
                data: new DataRunFacts(false, true, false, true, 1), dataDone: 1, dataTotal: 4).ToString();

            Assert.Contains("icons 3/9", line);
            Assert.Contains("retryable 2", line);
            Assert.Contains("metadata missing", line);
            Assert.Contains("data 1/4", line);
            Assert.Contains("offline", line);
            Assert.Contains("licence not verified", line);
            Assert.Contains("icons arrived", Everything().ToString());
        }

        // ── The first-run boot waits for the probe's verdict (#66, part 5) ──

        [Fact]
        public void A_first_run_boot_waits_for_the_verdict_and_an_ordinary_boot_keeps_its_gate()
        {
            var gate = TimeSpan.FromSeconds(10);

            Assert.Equal(SetupConnectivity.VerdictWait, SetupConnectivity.BootProbeWait(firstRun: true, ordinaryBootWait: gate));
            Assert.Equal(gate, SetupConnectivity.BootProbeWait(firstRun: false, ordinaryBootWait: gate));

            // #66's own test: a primary that answers at about 11 s still starts a first run's lanes.
            Assert.True(SetupConnectivity.BootProbeWait(firstRun: true, ordinaryBootWait: gate) > TimeSpan.FromSeconds(11));
        }

        // ── The boot's first-run line names the time it waited (#194, item 4) ──

        [Fact]
        public void The_first_run_line_names_the_time_the_boot_waited_not_the_configured_wait()
        {
            // The boot's wait ends as soon as the probe does. The line said "within 30s" after a probe that ended in
            // 3 s: the number was VerdictWait, whatever the boot had actually waited.
            Assert.Equal("No connection confirmed after 3.2s on a first run — setup cannot download anything until one is.",
                SetupConnectivity.FirstRunNoConnectionLine(ConnectivityStatus.Unknown, TimeSpan.FromMilliseconds(3240)));
        }

        [Fact]
        public void The_first_run_line_reads_the_same_in_any_culture()
        {
            var was = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("de-DE");   // writes 3,2
                Assert.Contains(" after 3.2s ", SetupConnectivity.FirstRunNoConnectionLine(ConnectivityStatus.Checking, TimeSpan.FromMilliseconds(3240)));
            }
            finally
            {
                CultureInfo.CurrentCulture = was;
            }
        }

        [Fact]
        public void The_first_run_line_names_no_time_when_no_probe_ran()
        {
            Assert.Equal("No connection confirmed on a first run — setup cannot download anything until one is.",
                SetupConnectivity.FirstRunNoConnectionLine(ConnectivityStatus.Unknown, null));
        }

        [Fact]
        public void A_proven_offline_first_run_says_so_whatever_the_wait()
        {
            Assert.Equal("System is Offline on a first run — setup cannot download anything until the network returns.",
                SetupConnectivity.FirstRunNoConnectionLine(ConnectivityStatus.Offline, TimeSpan.FromSeconds(2)));
        }

        // ── One outcome for the whole boot (#68, part 5) ──

        [Theory]
        //          pipelineOk  setupFinished  outcome
        [InlineData(true,       true,          StartupOutcome.Ready)]
        [InlineData(true,       false,         StartupOutcome.SetupPending)]
        [InlineData(false,      false,         StartupOutcome.SetupPending)]
        [InlineData(false,      true,          StartupOutcome.Degraded)]
        public void A_boot_is_ready_only_when_its_pipeline_ran_and_no_setup_holds_the_ribbon(
            bool pipelineOk, bool setupFinished, StartupOutcome outcome)
            => Assert.Equal(outcome, StartupOutcomes.Of(pipelineOk, setupFinished));

        [Fact]
        public void The_startup_event_says_success_only_for_a_ready_add_in()
        {
            Assert.Equal("Success", StartupOutcomes.TelemetryDetail(StartupOutcome.Ready));
            Assert.Equal("SetupPending", StartupOutcomes.TelemetryDetail(StartupOutcome.SetupPending));
            Assert.NotEqual("Success", StartupOutcomes.TelemetryDetail(StartupOutcome.Degraded));
        }
    }
}
