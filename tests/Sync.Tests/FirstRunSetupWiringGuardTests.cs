using System;
using System.IO;
using System.Linq;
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
    ///
    /// <para>Replaces FirstRunCaptionWiringGuardTests, which pinned the old shape: btnSyncIcons standing
    /// in for the whole add-in inside group2.</para>
    /// </summary>
    public class FirstRunSetupWiringGuardTests
    {
        private static string Code(params string[] parts)
            => SourceTextGuard.Dense(SourceTextGuard.ReadScrubbed(parts));

        private static string Ribbon() => Code("mbiXaddin", "mbiXRibbon.cs");
        private static string Boot() => Code("mbiXaddin", "Bootstrap", "Bootstrapper.cs");

        private static string Raw(params string[] parts)
            => File.ReadAllText(Path.Combine(new[] { SourceTextGuard.RepoRoot() }.Concat(parts).ToArray()));

        private static void Has(string code, string shape, string why)
            => Assert.True(code.IndexOf(shape, StringComparison.Ordinal) >= 0, why);

        private static void Lacks(string code, string shape, string why)
            => Assert.True(code.IndexOf(shape, StringComparison.Ordinal) < 0, why);

        // ── The ribbon: its own group, and the ribbon back only when setup lets go ──

        [Fact]
        public void TheRibbonNoLongerShrinksAroundTheIconButton()
        {
            string code = Ribbon();
            Lacks(code, "SiblingsToHide(", "The ribbon still hides the icon button's siblings inside group2.");
            Lacks(code, "HideSiblingsOfTheIconButton", "The ribbon still performs surgery inside group2.");
            Lacks(code, "IconLabels.FirstRun", "The ribbon still captions btnSyncIcons as the setup message.");
            Lacks(code, "SetFirstRunSetup(", "The ribbon still announces setup through the icon button's state flag.");
        }

        [Fact]
        public void TheRibbonHasNoTimerThatRevealsItAnyway()
        {
            // The 30 s backstop revealed the full ribbon mid-download on every weak first run (#30).
            string code = Ribbon();
            Lacks(code, "RevealBackstop", "A fixed reveal backstop is back.");
            Lacks(code, "_bootRevealTimer", "The ribbon still owns a timer that reveals it regardless of setup.");
        }

        [Fact]
        public void TheSetupGroupFollowsTheView()
        {
            Has(Ribbon(), "grpFirstRunSetup.Visible=view.GroupVisible",
                "The setup group's visibility is no longer driven by FirstRunSetupView.");
        }

        [Fact]
        public void TheRestOfTheRibbonReturnsOnlyWhenTheViewStopsHoldingIt()
        {
            Has(Ribbon(), "if(!view.KeepRibbonHidden)RestoreTheHiddenRibbon(",
                "The hidden groups come back on something other than the view releasing them — a failure " +
                "would reveal the ribbon again, against the owner's Retry-only ruling.");
        }

        [Fact]
        public void TheRequiredUpdateSweepLeavesTheSetupGroupAlone()
        {
            // The sweep disables every control except btnCheckUpdates. Without this, the setup group's
            // own update button (4B) would be disabled by the very lock it exists to get past.
            Has(Ribbon(), "if(IsSetupGroupControl(item))continue;",
                "The required-update sweep no longer skips the setup group, so its update button is locked out.");
        }

        [Fact]
        public void TheSetupButtonRetriesOrRunsTheUpdateCommand()
        {
            string code = Ribbon();
            Has(code, "caseSetupButtonAction.Retry:", "The setup button no longer handles Retry.");
            Has(code, "_setup.RetryAsync()", "Retry no longer reaches the setup coordinator.");
            Has(code, "caseSetupButtonAction.InstallUpdate:", "The setup button no longer handles the required update.");
        }

        [Fact]
        public void TheRibbonListensToTheSetupEventAndLetsGoAtShutdown()
        {
            string code = Ribbon();
            Has(code, "_setup.Changed+=", "The ribbon no longer subscribes to the setup coordinator (10B).");
            Has(code, "_setup.Changed-=", "Shutdown no longer unsubscribes from the setup coordinator.");
        }

        // ── The icon button is the icon lane's again ──

        [Fact]
        public void TheIconButtonNoLongerSpeaksForSetup()
        {
            string code = Code("mbiXaddin", "UI", "Commands", "IconCommand.cs");
            Lacks(code, "IsFirstRunSetup", "IconCommand still reads the first-run flag.");
            Lacks(code, "firstRun:", "IconCommand still passes a first-run fact to IconButtonView.");
            Lacks(code, "BuildFirstRunTip", "IconCommand still builds a first-run tooltip.");
            Lacks(code, "IconStates.", "IconCommand still names a first-run icon state.");
        }

        [Fact]
        public void TheFirstRunFlagLeftTheSharedState()
        {
            // One owner (5A): the coordinator. A second copy in AddinState is the two-owners defect again.
            string code = Code("mbiXaddin", "Core", "AddinState.cs");
            Lacks(code, "IsFirstRunSetup", "AddinState still carries a first-run flag beside the coordinator's.");
        }

        // ── The boot pipeline ──

        [Fact]
        public void AFirstRunIsSupervisedByTheStallWatchdog()
        {
            // Decision 3: failure is progress that stopped, not a fixed 50 s.
            Has(Boot(), "_setup.SuperviseAsync(allLanes",
                "The first-run lanes are no longer supervised by the setup coordinator's watchdog.");
        }

        [Fact]
        public void ACancelledFirstRunLaneIsAFailureNotIdle()
        {
            // The log of 2026-11-29: the timeout reset the icon lane to Idle, and Idle reads as "nothing
            // happened", so nothing on screen said setup had failed.
            string code = Boot();
            Has(code, "SetIconSyncStatus(firstRun?IconSyncStatus.Error:IconSyncStatus.Idle)",
                "A first-run icon lane cancelled at the timeout is reset to Idle instead of failed.");
            Has(code, "SetDataSync(firstRun?DataSyncStatus.Failed:DataSyncStatus.Idle)",
                "A first-run data lane cancelled at the timeout is reset to Idle instead of failed.");
        }

        [Fact]
        public void FullyOperationalIsClaimedOnlyAfterSetupFinished()
        {
            Has(Boot(), "pipelineOk&&setupFinished",
                "FinalizeStartup can again log 'fully operational' after a first run that did not finish.");
        }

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

        [Fact]
        public void AReconnectDuringSetupLeavesTheRetryToTheCoordinator()
        {
            Has(Boot(), "if(_setup?.IsActive==true)",
                "The reconnect fan-out runs alongside the setup coordinator's own retry, duplicating every download.");
        }

        [Fact]
        public void AssetsWaitUntilSetupHasFinished()
        {
            // 2B: assets are not a setup step. Left in the first-run pipeline they compete for a weak link
            // and their bytes would count as setup progress on the shared meter (6B).
            Has(Boot(), "varassetSyncTask=firstRun?Task.CompletedTask:Task.Run(",
                "The asset lane runs during first-run setup again.");
            Has(Code("mbiXaddin", "Infrastructure", "Setup", "FirstRunSetupCoordinator.cs"),
                "CheckAndDownloadAsync(force:false",
                "Nothing fetches the assets once setup has finished.");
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

        // ── The designer ──

        [Fact]
        public void TheSetupGroupIsDeclaredHiddenAndLastOnTheTab()
        {
            string designer = Raw("mbiXaddin", "mbiXRibbon.Designer.cs");

            Assert.Contains("this.grpFirstRunSetup.Visible = false;", designer);
            Assert.Contains("this.grpFirstRunSetup.Label = \"Setup\";", designer);
            Assert.Contains("this.btnFirstRunSetup.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;", designer);
            Assert.Matches("this\\.btnFirstRunSetup\\.OfficeImageId = \"\\w+\";", designer);

            var adds = Regex.Matches(designer, @"this\.tabRateX\.Groups\.Add\(this\.(\w+)\);")
                .Cast<Match>().Select(m => m.Groups[1].Value).ToList();
            Assert.Equal("grpFirstRunSetup", adds.Last());
        }

        [Fact]
        public void Group2IsLeftExactlyAsItWas()
        {
            string designer = Raw("mbiXaddin", "mbiXRibbon.Designer.cs");
            var items = Regex.Matches(designer, @"this\.group2\.Items\.Add\(this\.(\w+)\);")
                .Cast<Match>().Select(m => m.Groups[1].Value).ToArray();

            Assert.Equal(new[] { "btnCheckUpdates", "btnSyncIcons", "btnSyncAssets" }, items);
        }
    }
}
