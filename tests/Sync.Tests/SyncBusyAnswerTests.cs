using Xunit;
using mbiXaddin.Infrastructure.Services;

namespace Sync.Tests
{
    /// <summary>
    /// How SyncManager says "busy" — the fact the setup retry waits on (merge gate on #79, must fix).
    ///
    /// <para>
    /// The retry used to read busy as "RunAsync returned null". It never does: a refused run comes back as
    /// SyncOutcome.Busy, whose Report is a completed, aborted report, so the shims still return a non-null
    /// value. The wait for a data run still unwinding therefore never ran. The one source of truth is
    /// <see cref="SyncOutcome.WasBusy"/>, which the coordinator now reads through ExecuteAsync
    /// (FirstRunSetupWiringGuardTests holds that wiring).
    /// </para>
    /// </summary>
    public class SyncBusyAnswerTests
    {
        // The exact request the setup retry sends: a background full sync with live metadata.
        private static SyncRequest RetryRequest()
            => SyncRequest.FullSync(isUserAction: false, forceMetaRefresh: true, includePreflight: false);

        [Fact]
        public void A_refused_run_says_so_through_WasBusy()
            => Assert.True(SyncOutcome.Busy(RetryRequest()).WasBusy);

        [Fact]
        public void A_refused_run_still_carries_a_report_so_a_null_check_can_never_mean_busy()
        {
            var outcome = SyncOutcome.Busy(RetryRequest());

            Assert.NotNull(outcome.Report);
            Assert.True(outcome.Report.IsAborted);
        }

        [Fact]
        public void A_run_that_was_accepted_is_not_busy()
            => Assert.False(SyncOutcome.ForFull(new SyncReport(), wasOffline: false).WasBusy);

        [Fact]
        public void The_retry_asks_for_live_metadata_and_no_user_preflight()
        {
            // Live metadata: a cache-built registry holds no source links (7A). No preflight: the retry probes
            // the network itself, and a licence re-check here would repeat the one it ran just before.
            var request = RetryRequest();

            Assert.True(request.ForceMetaRefresh);
            Assert.False(request.IsUserAction);
            Assert.False(request.ProbeNetwork);
            Assert.False(request.RecheckLicense);
        }
    }
}
