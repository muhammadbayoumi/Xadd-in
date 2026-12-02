using System;
using System.Text.RegularExpressions;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// The first-run setup group (issue #30) is decided by pure classes that UI.Tests proves. This proves
    /// the decisions are WIRED: that the ribbon, the boot pipeline and the HTTP layer actually consult
    /// them. Every file asserted here carries VSTO, COM or HTTP and cannot be compiled into a net8 test,
    /// and every break below is silent in the field — the ribbon simply comes back too early again, or a
    /// stalled download simply never counts as stalled.
    /// </summary>
    public class FirstRunSetupWiringGuardTests
    {
        private static string Code(params string[] parts)
            => SourceTextGuard.Dense(SourceTextGuard.ReadScrubbed(parts));

        private static string Boot() => Code("mbiXaddin", "Bootstrap", "Bootstrapper.cs");

        private static void Has(string code, string shape, string why)
            => Assert.True(code.IndexOf(shape, StringComparison.Ordinal) >= 0, why);

        private static void Lacks(string code, string shape, string why)
            => Assert.True(code.IndexOf(shape, StringComparison.Ordinal) < 0, why);

        // ── The boot pipeline ──

        [Fact]
        public void TheLateLicenceRerunFetchesMetadataLive()
        {
            // 7A: a cache-built registry has no source links, so the re-run downloaded nothing and still
            // reported Succeeded.
            string code = Boot();
            Lacks(code, "forceMetaRefresh:false", "A boot sync runs on the URL-less cached registry again.");
            Assert.True(Regex.Matches(code, "forceMetaRefresh:true").Count >= 2,
                "The late-licence re-run no longer fetches metadata live.");
        }

        // ── Progress the watchdog can see ──

        [Fact]
        public void TheSharedClientCountsEveryResponseByte()
        {
            Has(Code("mbiXaddin", "Infrastructure", "Network", "HttpClientService.cs"),
                "newHttpClient(newTransferCountingHandler(TransferMeter.Shared,inner))",
                "The shared HttpClient no longer runs through the byte meter, so 'no byte progress' is blind.");
        }

        [Fact]
        public void DataProgressIsPublishedPerEntity()
        {
            Has(Code("mbiXaddin", "Infrastructure", "Services", "Sync", "SyncManager.cs"),
                "_addinState.SetDataSyncProgress(total,done)",
                "The data lane no longer reports its progress, so the setup bar stalls on data.");
        }

        [Fact]
        public void FailuresAreClassifiedWhereTheStatusCodeIsKnown()
        {
            Has(Code("mbiXaddin", "Infrastructure", "Icon", "IconService.cs"),
                "DownloadFailure.IsPermanent(fileResponse.StatusCode)",
                "IconService no longer tells a missing file from a network failure.");
            Has(Code("mbiXaddin", "Infrastructure", "Services", "Ingestion", "DataIngestionService.cs"),
                "DownloadFailure.IsPermanent(dl.StatusCode)",
                "DataIngestionService no longer tells a missing source from a network failure.");
            Has(Code("mbiXaddin", "Infrastructure", "Services", "Sync", "SyncManager.cs"),
                "SourceRetryPolicy.IsRetryable(",
                "SyncManager no longer counts retryable sources through the shared policy.");
        }

        [Fact]
        public void ARetryWaitsForADataRunStillUnwindingInsteadOfFailingAtOnce()
        {
            // SyncManager is single-flight and answers a second run with no report. A run the watchdog just
            // cancelled can still be unwinding — a metadata sheet fetch takes no token and ends only at the
            // 60 s client timeout — so a Retry pressed in that window was turned away and failed at once
            // with "Download failed". It must wait and ask again inside the attempt the watchdog bounds.
            Has(Code("mbiXaddin", "Infrastructure", "Setup", "FirstRunSetupCoordinator.cs"),
                "while((report=await_sync.RunAsync(",
                "A Retry pressed while the previous data run is still unwinding fails at once instead of waiting.");
        }

        [Fact]
        public void TheCoordinatorDecidesThroughThePurePolicies()
        {
            string code = Code("mbiXaddin", "Infrastructure", "Setup", "FirstRunSetupCoordinator.cs");
            Has(code, "SetupWatchdog.Evaluate(", "The coordinator no longer asks the watchdog.");
            Has(code, "SetupRecordPolicy.NeedsSetup(", "The coordinator no longer asks the record policy.");
            Has(code, "SetupStepRules.IconsArrived(", "The coordinator no longer applies the icon rule.");
            Has(code, "SetupStepRules.DataArrived(", "The coordinator no longer applies the data rule.");
        }
    }
}
