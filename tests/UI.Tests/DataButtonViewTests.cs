using mbiXaddin.Core.UI;
using Xunit;

namespace UI.Tests
{
    // Regression guards for the Data button label state machine (DataButtonView). Every state has its
    // OWN label, and the online report outcome drives a distinct label per outcome.
    public class DataButtonViewTests
    {
        private static RibbonButtonView D(
            bool blocked = false, bool dataReady = true, bool running = false, bool online = true,
            bool failed = false, bool hasLocalData = false, DataReportSummary report = default)
            => DataButtonView.From(blocked, dataReady, running, online, failed, hasLocalData, report);

        private static DataReportSummary Report(
            int synced = 0, int unchanged = 0, int teasers = 0, int blocked = 0,
            int failed = 0, int passed = 0, bool aborted = false, int notDue = 0, int deferred = 0,
            bool withheld = false)
            => new DataReportSummary(true, aborted, passed, failed, teasers, synced, unchanged, blocked, notDue, deferred, withheld);

        // ── Busy / disabled ──
        [Fact]
        public void Blocked_shows_locked_and_disabled()
        {
            var v = D(blocked: true);
            Assert.Equal(DataLabels.Locked, v.Label);
            Assert.False(v.Enabled);
        }

        [Fact]
        public void Not_ready_shows_loading_and_disabled()
        {
            var v = D(dataReady: false);
            Assert.Equal(DataLabels.Loading, v.Label);
            Assert.False(v.Enabled);
        }

        [Fact]
        public void Running_shows_syncing_and_disabled()
        {
            var v = D(running: true);
            Assert.Equal(DataLabels.Syncing, v.Label);
            Assert.False(v.Enabled);
        }

        // ── Withheld: the licence tier was unknown, so nothing was ingested ──
        //
        // The owner's rule made visible. These guard the two ways the truth could be lost: rendering a
        // deliberate withhold as a FAILURE, or letting the offline branch below claim the cache is
        // merely stale when the real reason the data did not arrive is the licence.

        [Fact]
        public void Withheld_run_says_the_cached_data_is_still_here()
        {
            var v = D(hasLocalData: true, report: Report(withheld: true));
            Assert.Equal(DataLabels.AwaitingLicense, v.Label);
            Assert.Contains("cached data", v.ScreenTip);
            Assert.True(v.Enabled, "The click IS the retry — the manual path re-checks the licence first.");
        }

        [Fact]
        public void Withheld_run_with_no_cache_says_the_sync_is_waiting()
        {
            var v = D(hasLocalData: false, report: Report(withheld: true));
            Assert.Equal(DataLabels.AwaitingLicense, v.Label);
            Assert.Contains("waits for the licence", v.ScreenTip);
            Assert.True(v.Enabled);
        }

        [Fact]
        public void Withheld_is_never_reported_as_a_failure()
        {
            // Nothing failed. Labelling a correct, data-preserving withhold "Sync Failed" would send
            // the user hunting for a problem that does not exist.
            var v = D(hasLocalData: true, report: Report(withheld: true));
            Assert.NotEqual(DataLabels.SyncFailed, v.Label);
        }

        [Fact]
        public void Withheld_outranks_the_offline_story()
        {
            // A withheld report can only come from a run that WAS online (the offline path returns
            // before the trust gate). If the connection dropped afterwards, "Connection Lost" would
            // blame the wrong thing and hide the one fact that explains the missing data.
            var v = D(online: false, hasLocalData: true, report: Report(withheld: true));
            Assert.Equal(DataLabels.AwaitingLicense, v.Label);
        }

        [Fact]
        public void Withheld_does_not_outrank_a_running_sync_or_the_update_lock()
        {
            // The retry is already in flight, or the ribbon is locked — both are more urgent facts.
            Assert.Equal(DataLabels.Syncing, D(running: true, report: Report(withheld: true)).Label);
            Assert.Equal(DataLabels.Locked, D(blocked: true, report: Report(withheld: true)).Label);
        }

        // ── Offline ──
        [Fact]
        public void Offline_no_data_shows_no_data()
            => Assert.Equal(DataLabels.NoData, D(online: false, hasLocalData: false).Label);

        [Fact]
        public void Offline_with_session_report_shows_offline()
            => Assert.Equal(DataLabels.Offline, D(online: false, hasLocalData: true, report: Report(synced: 1)).Label);

        [Fact]
        public void Offline_cached_previous_session_shows_frozen()
            => Assert.Equal(DataLabels.Frozen, D(online: false, hasLocalData: true).Label);

        // ── Online ──
        [Fact]
        public void Online_failed_shows_sync_failed()
            => Assert.Equal(DataLabels.SyncFailed, D(failed: true).Label);

        [Fact]
        public void Online_synced_shows_data_updated()
            => Assert.Equal(DataLabels.Updated, D(report: Report(synced: 2)).Label);

        [Fact]
        public void Online_unchanged_shows_no_changes()
            => Assert.Equal(DataLabels.NoChanges, D(report: Report(unchanged: 3)).Label);

        [Fact]
        public void Online_not_due_shows_up_to_date()
            => Assert.Equal(DataLabels.NotDue, D(report: Report(notDue: 2)).Label);

        [Fact]
        public void Online_deferred_shows_deferred()
            => Assert.Equal(DataLabels.Deferred, D(report: Report(deferred: 2)).Label);

        [Fact]
        public void Deferred_takes_priority_over_unchanged_and_not_due()
            // A source we couldn't reach is not "No Changes" — the deferred state must win so the user
            // isn't told everything is current when a source silently failed to fetch.
            => Assert.Equal(DataLabels.Deferred, D(report: Report(unchanged: 1, notDue: 1, deferred: 1)).Label);

        [Fact]
        public void Online_fully_blocked_shows_limited_access()
        {
            // D-2: every source blocked by license/region and NOTHING synced → Limited Access, not
            // a misleading "Synchronized".
            Assert.Equal(DataLabels.LimitedAccess, D(report: Report(blocked: 2)).Label);
        }

        [Fact]
        public void Online_teaser_only_shows_limited_access()
            => Assert.Equal(DataLabels.LimitedAccess, D(report: Report(teasers: 1)).Label);

        [Fact]
        public void Online_empty_report_shows_synchronized()
            => Assert.Equal(DataLabels.Synchronized, D(report: Report()).Label);

        [Fact]
        public void Online_cached_no_report_shows_ready()
            => Assert.Equal(DataLabels.Ready, D(hasLocalData: true).Label);

        [Fact]
        public void Online_no_data_no_report_shows_awaiting_sync()
            => Assert.Equal(DataLabels.AwaitingSync, D().Label);

        // ── ReportView directly ──
        [Fact]
        public void ReportView_aborted_is_sync_failed()
            => Assert.Equal(DataLabels.SyncFailed, DataButtonView.ReportView(Report(aborted: true)).Label);

        [Fact]
        public void ReportView_entity_failure_is_sync_failed()
            => Assert.Equal(DataLabels.SyncFailed, DataButtonView.ReportView(Report(failed: 1, passed: 1)).Label);

        [Fact]
        public void All_data_states_have_distinct_labels()
        {
            var labels = new[]
            {
                D(blocked: true).Label, D(dataReady: false).Label, D(running: true).Label,
                D(online: false, hasLocalData: false).Label,
                D(online: false, hasLocalData: true, report: Report(synced: 1)).Label,
                D(online: false, hasLocalData: true).Label,
                D(failed: true).Label,
                D(report: Report(synced: 2)).Label, D(report: Report(unchanged: 3)).Label,
                D(report: Report(notDue: 2)).Label, D(report: Report(deferred: 2)).Label,
                D(report: Report(blocked: 2)).Label, D(report: Report()).Label,
                D(hasLocalData: true).Label, D().Label,
                D(report: Report(withheld: true)).Label
            };
            Assert.Equal(labels.Length, new System.Collections.Generic.HashSet<string>(labels).Count);
        }
    }
}
