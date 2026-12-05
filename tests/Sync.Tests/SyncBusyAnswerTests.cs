using System;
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
        public void SyncManager_turns_a_second_run_away_with_the_busy_answer()
        {
            // The producer of the answer above (merge gate on #79, second pass, should fix): the tests here built the
            // value themselves, so SyncManager answering a refused run any other way - an ordinary outcome around the
            // same aborted report - left the setup retry's wait dead again with every test green. SyncManager.cs is not
            // linkable here, so its single-flight branch is held as text, whole.
            string code = SourceTextGuard.Dense(SourceTextGuard.ReadScrubbed("mbiXaddin", "Infrastructure", "Services", "Sync", "SyncManager.cs"));
            int at = code.IndexOf("publicasyncTask<SyncOutcome>ExecuteAsync(SyncRequestrequest,", StringComparison.Ordinal);
            Assert.True(at >= 0, "SyncManager.ExecuteAsync is gone - re-anchor this guard.");

            int branch = code.IndexOf("if(Interlocked.CompareExchange(ref_isRunning,1,0)!=0){", at, StringComparison.Ordinal);
            Assert.True(branch >= 0, "ExecuteAsync no longer opens with its single-flight check.");
            Assert.True(
                code.IndexOf("if(Interlocked.CompareExchange(ref_isRunning,1,0)!=0){_log.LogWarning($,SourceName);returnSyncOutcome.Busy(request);}",
                    at, StringComparison.Ordinal) == branch,
                "SyncManager no longer answers a run it turns away with SyncOutcome.Busy, so WasBusy is false and the " +
                "setup retry gives up at once instead of waiting for the previous run.");
        }
    }
}
