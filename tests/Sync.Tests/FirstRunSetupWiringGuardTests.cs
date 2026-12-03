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

        private static string Coordinator() => Code("mbiXaddin", "Infrastructure", "Setup", "FirstRunSetupCoordinator.cs");

        /// <summary>
        /// The body of one method, found by its full dense signature and cut at its balanced closing brace —
        /// so a guard holds that method, never a token that also appears elsewhere in the file (review
        /// profile: anchor on a full signature and bound the search to the span that matters). The text is
        /// scrubbed first, so a brace inside a string or a comment cannot unbalance it.
        /// </summary>
        private static string Body(string dense, string signature)
        {
            int at = dense.IndexOf(signature, StringComparison.Ordinal);
            Assert.True(at >= 0, $"No method '{signature}' - re-anchor this guard.");
            Assert.True(dense.IndexOf(signature, at + 1, StringComparison.Ordinal) < 0, $"'{signature}' is not unique.");

            int open = dense.IndexOf('{', at + signature.Length);
            int depth = 0;
            for (int i = open; i < dense.Length; i++)
            {
                if (dense[i] == '{') depth++;
                else if (dense[i] == '}' && --depth == 0) return dense.Substring(open, i - open + 1);
            }

            throw new InvalidOperationException("Unbalanced braces after " + signature);
        }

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

            // Bound the check to the re-run itself. A whole-file count of "forceMetaRefresh:true" had
            // slack - three live calls against a threshold of two - so DELETING this argument (which
            // falls back to RunAsync's default, false) or replacing it with an expression that is false
            // in practice both left the guard green with the defect back. Measured at f6eac30.
            int block = code.IndexOf("syncReport.SyncWithheld", StringComparison.Ordinal);
            Assert.True(block >= 0, "The withheld-sync retry block is gone - re-anchor this guard.");
            int call = code.IndexOf(".RunAsync(", block, StringComparison.Ordinal);
            Assert.True(call >= 0, "The withheld-sync retry no longer re-runs the sync.");
            int open = call + ".RunAsync(".Length;
            string args = code.Substring(open, code.IndexOf(')', open) - open);
            Assert.True(args.StartsWith("forceMetaRefresh:true,", StringComparison.Ordinal),
                "The late-licence re-run no longer passes forceMetaRefresh: true as a literal - " +
                "it would reload the URL-less cached registry. Its arguments: " + args);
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
            // Bound to the loop: the publish must follow each entity's ingest, inside the foreach. A
            // whole-file search for the call stayed green when the call moved after the loop - and then the
            // setup bar sat at 0 for data until the last table finished. (Merge gate on #78, F10.)
            Has(Code("mbiXaddin", "Infrastructure", "Services", "Sync", "SyncManager.cs"),
                "report.Add(awaitIngestEntitySafeAsync(context,scope,isUserAction,metadataLive,ct).ConfigureAwait(false));" +
                "_addinState.SetDataSyncProgress(total,done);}",
                "The data lane no longer publishes its progress right after each entity, so the setup bar stalls on data.");
        }

        [Fact]
        public void FailuresAreClassifiedWhereTheStatusCodeIsKnown()
        {
            // The full shape, so the POLARITY is held, not just the call's presence. The first version
            // checked only that the call appeared, and passed with both decisions inverted - which would
            // lock every new user out behind Retry on a 404 and release the ribbon on a 5xx. (F09.)
            Has(Code("mbiXaddin", "Infrastructure", "Icon", "IconService.cs"),
                "if(!DownloadFailure.IsPermanent(fileResponse.StatusCode))Interlocked.Increment(refretryableFailedCount);" +
                "elsepermanentFiles.Enqueue(icon.FileName);",
                "IconService no longer counts a non-404 failure as retryable and a 404 as a manifest defect.");
            Has(Code("mbiXaddin", "Infrastructure", "Services", "Ingestion", "DataIngestionService.cs"),
                "prep.EarlyResult=DownloadFailure.IsPermanent(dl.StatusCode)" +
                "?IngestionResult.FailPermanent(source.SOURCE_KEY,context.EntityKey,reason)" +
                ":IngestionResult.Fail(source.SOURCE_KEY,context.EntityKey,reason);",
                "DataIngestionService no longer files a 404 as permanent and anything else as retryable.");
            Has(Code("mbiXaddin", "Infrastructure", "Services", "Sync", "SyncManager.cs"),
                "intretryable=SourceRetryPolicy.CountRetryable(",
                "SyncManager no longer counts retryable sources through the shared, tested policy.");
        }

        // ── The count wires part 5 acts on (merge gate on #78, F12) ──

        [Fact]
        public void TheRetryableCountIsTheOneTheReportCarries()
        {
            Has(Code("mbiXaddin", "Infrastructure", "Services", "Sync", "SyncManager.cs"),
                "SourcesDeferred=deferred,SourcesRetryable=retryable}",
                "The entity result no longer carries the retryable count, so a cut-short ingest never holds setup.");
        }

        [Fact]
        public void OnlyALiveRegistryMakesAMissingLinkAPublishingDefect()
        {
            Has(Code("mbiXaddin", "Infrastructure", "Services", "Sync", "SyncManager.cs"),
                "boolmetadataLive=metaOutcome==MetadataOutcome.Fresh;",
                "metadataLive no longer means 'this run's registry came from a live fetch', so deferrals are misfiled.");
        }

        [Fact]
        public void TheIconLanePublishesHowManyFailuresARetryCouldFix()
        {
            Has(Code("mbiXaddin", "Infrastructure", "Icon", "IconService.cs"),
                "Volatile.Write(ref_lastSyncRetryableFailures,retryableFailedCount);",
                "The icon lane no longer publishes its retryable count, so icons cut off by the network count as arrived.");
        }

        [Fact]
        public void TheStateSnapshotCopiesHowManyTablesAreDone()
        {
            Has(Code("mbiXaddin", "Core", "AddinState.cs"),
                "DataEntitiesDone=s.DataEntitiesDone;",
                "The state snapshot no longer copies the data lane's progress, so the setup bar reads 0 for data.");
        }

        // ── Ruling 3A at the two sites that decide a mapping defect (F02, F05) ──

        [Fact]
        public void ASourceWhoseEveryRowFailsMappingIsPermanent()
        {
            string code = Code("mbiXaddin", "Infrastructure", "Services", "Ingestion", "DataIngestionService.cs");
            Has(code, "returnIngestionResult.FailPermanent(sourceKey,context.EntityKey,integrityMsg);",
                "Rows parsed and all dropped is a broken mapping; a retry repeats it, so it must not hold setup.");
            Lacks(code, "returnIngestionResult.Fail(sourceKey,context.EntityKey,integrityMsg);",
                "The zero-valid-rows source is filed as retryable again - every new user's setup is held behind Retry.");

            // The rebuild's twin: bounded to its own block, which runs from its condition to the next statement.
            int start = code.IndexOf("if(mr.totalMapped==0&&p.TotalRowsParsed>0)", StringComparison.Ordinal);
            Assert.True(start >= 0, "The rebuild's zero-valid-rows check is gone - re-anchor this guard.");
            int end = code.IndexOf("writerCounts[", start, StringComparison.Ordinal);
            Assert.True(end > start, "The rebuild's zero-valid-rows block no longer precedes writerCounts - re-anchor.");
            Assert.True(code.Substring(start, end - start).IndexOf("permanent:true", StringComparison.Ordinal) >= 0,
                "A rebuild rolled back for zero valid rows is filed as retryable again; every retry rolls back the same way.");
        }

        // ── One definition of the manifest path (F03, F04) ──

        [Fact]
        public void TheIconManifestPathIsBuiltInOnePlace()
        {
            string code = Code("mbiXaddin", "Infrastructure", "Icon", "IconService.cs");
            int count = Regex.Matches(code, Regex.Escape("Path.Combine(Paths.IconsDir,MapFileName)")).Count;
            Assert.True(count == 1,
                "The manifest path is built " + count + " times in IconService.cs. LocalManifestPath is its one " +
                "definition: if the writer and reader drift from it, the legacy rule looks in the wrong place " +
                "and every existing install is put through first-run setup.");
        }

        // ── The meter measures time on a monotonic clock (F01) ──

        [Fact]
        public void TheByteMeterReadsNoWallClock()
        {
            string code = Code("mbiXaddin", "Infrastructure", "Network", "TransferMeter.cs");
            Lacks(code, "DateTime.UtcNow", "TransferMeter reads the wall clock again: a time sync makes 'since the last byte' negative and blinds the watchdog.");
            Lacks(code, "DateTime.Now", "TransferMeter reads the wall clock again.");
            Has(code, "Stopwatch.GetTimestamp()", "MonotonicTime no longer reads the Stopwatch.");
        }

        // ── The coordinator: the merge gate's three must-fixes on #79 ──

        [Fact]
        public void ARetryWaitsOnWasBusyNotOnAMissingReport()
        {
            // A busy SyncManager answers with a completed, aborted report, never null (SyncBusyAnswerTests), so
            // the old `while ((report = await _sync.RunAsync(...)) == null)` never looped and a Retry pressed
            // while the previous data run was still unwinding was turned away at once. Busy is WasBusy.
            string body = Body(Coordinator(), "privateasyncTaskRetryDataAsync(CancellationTokenct)");

            Has(body, "_sync.ExecuteAsync(SyncRequest.FullSync(isUserAction:false,forceMetaRefresh:true,includePreflight:false),ct)",
                "The retry no longer asks SyncManager for a live, background full sync through ExecuteAsync.");
            Has(body, ".WasBusy)", "The retry no longer waits while SyncManager is busy.");
            Has(body, "awaitTask.Delay(BusyRetryDelay,ct)", "The retry asks a busy SyncManager again without waiting between.");
            Lacks(body, "==null", "The retry reads busy as a null report again - a busy answer is never null.");
            Lacks(body, ".RunAsync(", "The retry goes through RunAsync again, which hides WasBusy.");
        }

        [Fact]
        public void TheCoordinatorReadsNoWallClock()
        {
            // Profile section 2: an elapsed interval is measured with Stopwatch, never a wall clock. The watchdog,
            // its Elapsed and the "is this attempt's report" check all read DateTime before the merge gate on #79.
            string code = Coordinator();

            Lacks(code, "DateTime.UtcNow", "The coordinator reads the wall clock again: a clock step stretches or ends a setup wait.");
            Lacks(code, "DateTime.Now", "The coordinator reads the local wall clock again.");
            Has(code, "newSetupAttemptClock(MonotonicTime.Now,Stopwatch.Frequency)",
                "The attempt clock is no longer fed Stopwatch timestamps.");
            Has(Body(code, "privatevoidEvaluate()"), "_clock.Verdict(_meter.LastActivityTimestamp,_lanesStarted)",
                "The watchdog verdict no longer comes from the monotonic attempt clock and the meter's timestamp.");
            Has(code, "SetupStepRules.IsFromThisAttempt(report,_reportAtAttemptStart)",
                "Which report belongs to the attempt is decided by a clock again, not by identity.");
        }

        [Fact]
        public void RetryHandsItsWorkToThePoolBeforeAnyLaneStarts()
        {
            // #56: a click and an AddinState.Changed subscriber both call RetryAsync on Excel's UI thread, and the
            // lanes' synchronous prefixes (a status-bar scope, the proxy lookup, SQLite) ran there before the
            // merge gate on #79. Only the single-flight gate and the phase check may run before the hop.
            string body = Body(Coordinator(), "publicasyncTaskRetryAsync()");

            Has(body, "awaitTask.Run(()=>RetryCoreAsync()).ConfigureAwait(false);",
                "RetryAsync no longer hands its work to the thread pool.");
            foreach (string lane in new[] { "SyncIconsInBackgroundAsync", "RetryDataAsync(", "RequestProbeAsync(", "StartAttemptLocked(", "PublishIfChanged(" })
                Lacks(body, lane, $"RetryAsync runs '{lane}' on its caller's thread again - Excel's UI thread.");
        }

        [Fact]
        public void TheCoordinatorDecidesThroughThePurePolicies()
        {
            string code = Code("mbiXaddin", "Infrastructure", "Setup", "FirstRunSetupCoordinator.cs");
            // The watchdog is asked through the attempt clock, which hands it monotonic intervals.
            Has(code, "_clock.Verdict(", "The coordinator no longer asks the watchdog.");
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
