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
            int failed = 0, int passed = 0, bool aborted = false)
            => new DataReportSummary(true, aborted, passed, failed, teasers, synced, unchanged, blocked);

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
                D(report: Report(blocked: 2)).Label, D(report: Report()).Label,
                D(hasLocalData: true).Label, D().Label
            };
            Assert.Equal(labels.Length, new System.Collections.Generic.HashSet<string>(labels).Count);
        }
    }
}
