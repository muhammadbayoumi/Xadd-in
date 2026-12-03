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

        // Merge gate on #80, must fix: the guards below matched a token, not the statement or the method it sits
        // in, and seven one-line breaks of this half passed every test - two of them leave a new user an empty
        // RateX tab. Each wire is now held whole, inside its own method (Body), and the restore's callers are
        // counted.

        [Fact]
        public void TheRibbonEntersSetupAtLoadBeforeItSubscribes()
        {
            // Unconditionally, between painting the icons and subscribing: the first state event must already find
            // the setup group to render. Without the call a first run opens the full ribbon with no setup group on
            // a machine that has nothing to run on - issue #30 again.
            Has(Body(Ribbon(), "privatevoidInitializeRibbonCore()"),
                "booliconsPainted=ApplyInitialIcons();EnterSetupPresentationIfNeeded();SubscribeToStateChanges(iconsPainted);",
                "Ribbon load no longer enters the setup presentation, unconditionally, right before it subscribes to state changes.");
        }

        [Fact]
        public void OnlyAFirstRunHidesTheRibbonAndEveryHiddenGroupIsRecorded()
        {
            string body = Body(Ribbon(), "privatevoidEnterSetupPresentationIfNeeded()");

            Assert.True(body.StartsWith("{if(_setup==null||!_setup.IsSetupNeeded)return;", StringComparison.Ordinal),
                "EnterSetupPresentationIfNeeded no longer opens by returning unless setup is needed. Inverted, every " +
                "returning user's ribbon is hidden behind the setup group, and a first run shows the full ribbon.");
            Has(body,
                "if(ReferenceEquals(group,this.grpFirstRunSetup))continue;if(!group.Visible)continue;" +
                "group.Visible=false;_hiddenGroupsForSetup.Add(group);",
                "The first-run hide no longer hides every visible group but Setup, or no longer records each one - " +
                "a group that is not recorded is never restored.");
            Assert.True(body.EndsWith("_setupPresentationActive=true;_setup.Changed+=OnSetupChanged;RenderSetupGroup();}", StringComparison.Ordinal),
                "EnterSetupPresentationIfNeeded no longer ends by switching the presentation on, subscribing to the " +
                "coordinator and rendering - the setup group would never be shown.");
        }

        [Fact]
        public void TheSetupGroupFollowsTheView()
        {
            // The whole statement, gate included. The assignment alone stayed green with the gate inverted, and the
            // group starts hidden, so an inverted gate never shows it: an empty RateX tab.
            Has(Body(Ribbon(), "privatevoidRenderSetupGroup()"),
                "if(this.grpFirstRunSetup.Visible!=view.GroupVisible)this.grpFirstRunSetup.Visible=view.GroupVisible;",
                "The setup group's visibility is no longer written whenever it differs from FirstRunSetupView's.");
        }

        [Fact]
        public void TheRestOfTheRibbonReturnsOnlyWhenTheViewStopsHoldingIt()
        {
            string code = Ribbon();

            // "Returns": the restore shows every hidden group again, and leaves setup when told it has finished.
            string restore = Body(code, "privatevoidRestoreTheHiddenRibbon(boolleaveSetup,stringreason)");
            Has(restore, "foreach(vargroupin_hiddenGroupsForSetup){try{group.Visible=true;restored++;}",
                "RestoreTheHiddenRibbon no longer shows each hidden group again - after setup the RateX tab stays empty.");
            Assert.True(restore.EndsWith("if(leaveSetup)LeaveSetupPresentation();}", StringComparison.Ordinal),
                "RestoreTheHiddenRibbon no longer leaves the setup presentation exactly when setup has finished.");

            // "Only when the view stops holding it": two callers, no more. Success gives the ribbon back and leaves
            // setup; a hide that failed part-way gives the groups back and keeps the setup group and its Retry on
            // screen. Any other caller can reveal the ribbon on a failure, against the owner's Retry-only ruling.
            Has(Body(code, "privatevoidRenderSetupGroup()"),
                "if(!view.KeepRibbonHidden)RestoreTheHiddenRibbon(leaveSetup:true,reason:);",
                "The hidden groups come back on something other than the view releasing them, or setup is not left when they do.");
            Has(Body(Body(code, "privatevoidEnterSetupPresentationIfNeeded()"), "catch(Exceptionex)"),
                "RestoreTheHiddenRibbon(leaveSetup:false,reason:);",
                "A hide that failed part-way no longer gives the groups back while keeping the setup group on screen.");

            int calls = Regex.Matches(code, Regex.Escape("RestoreTheHiddenRibbon(")).Count
                        - Regex.Matches(code, Regex.Escape("voidRestoreTheHiddenRibbon(")).Count;
            Assert.True(calls == 2,
                $"RestoreTheHiddenRibbon is called {calls} time(s). Exactly two callers may give the ribbon back: " +
                "the view releasing it, and a hide that failed part-way.");
        }

        // The required-update handover (ruling 4B), held whole and inside its methods (merge gate on #80, should fix:
        // four breaks that locked the setup button or sent its click to the wrong action passed the token guards).

        [Fact]
        public void TheRequiredUpdateSweepLeavesTheSetupGroupAlone()
        {
            // The sweep disables every control except btnCheckUpdates. Without this, the setup group's
            // own update button (4B) would be disabled by the very lock it exists to get past.
            string code = Ribbon();
            Has(Body(code, "privatevoidApplyStateToControls(AddinSnapshotsnap)"),
                "if(item==this.btnCheckUpdates)continue;if(IsSetupGroupControl(item))continue;if(!item.Enabled)continue;" +
                "item.Enabled=false;_blockedControls.Add(item);",
                "The required-update sweep no longer skips the setup group, so its update button is locked out.");
            Has(code,
                "privateboolIsSetupGroupControl(RibbonControlitem)=>item==this.btnFirstRunSetup||" +
                "item==this.lblFirstRunSetupStatus||item==this.lblFirstRunSetupDetail;",
                "IsSetupGroupControl no longer names the setup button and both its labels - the sweep would lock the button.");
        }

        [Fact]
        public void TheSetupButtonRetriesOrRunsTheUpdateCommand()
        {
            string code = Ribbon();

            string click = Body(code, "privatevoidbtnFirstRunSetup_Click(objectsender,RibbonControlEventArgse)");
            Has(click, "switch(_lastSetupView.Value.Action){caseSetupButtonAction.Retry:SafeExecuteAsync(()=>_setup.RetryAsync(),",
                "The setup button no longer retries setup on Retry.");
            Has(click, "caseSetupButtonAction.InstallUpdate:if(_updateCommand==null)return;SafeExecuteAsync(()=>_updateCommand.ExecuteAsync(),",
                "The setup button no longer runs the update command for a required update (4B).");

            string render = Body(code, "privatevoidRenderSetupGroup()");
            Has(render, "varview=FirstRunSetupView.From(_setup.Snapshot,_requiredUpdateLock.IsLocked,CurrentUpdateButton());",
                "The setup group is no longer drawn from the setup snapshot, the required-update lock and the update button's own view.");
            Has(render, "btn.Enabled=view.Button.Enabled;", "The setup button no longer takes Enabled from the view.");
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
        //
        // Merge gate on #80, must fix: nothing held the first-run decider, and the boot guards matched a token
        // without its direction or its callers, so one token switched off every first-run branch with all tests
        // green. Each statement is now held whole, inside its own method.

        private static string Pipeline() => Body(Boot(), "privatestaticasyncTaskRunEnginePipelineAsync(CancellationTokenct)");

        [Fact]
        public void TheBootDecidesFirstRunOnceFromTheSetupRecord()
        {
            // The answer the ribbon reads at load (ruling 1A). Every first-run branch below follows it, so a
            // constant, an inversion or a later overwrite switches them all off - or on for every returning user.
            string body = Pipeline();
            Has(body, "boolfirstRun=_setup?.IsSetupNeeded==true;",
                "The boot no longer decides 'first run' from the setup record.");
            int writes = Regex.Matches(body, "firstRun=(?!=)").Count;
            Assert.True(writes == 1,
                $"firstRun is written {writes} time(s) in the pipeline. It is decided once, from the setup record.");
        }

        [Fact]
        public void AFirstRunStartsItsNoProgressLimitWhenTheDownloadsBegin()
        {
            // Before Begin only the 3-minute ceiling applies: the licence seed and the probe download nothing.
            // Without it a stalled first run waits out the ceiling instead of stopping 30 s after its last byte.
            string body = Pipeline();
            int online = body.IndexOf("if(_state.Snapshot.IsOnline){", StringComparison.Ordinal);
            int lanes = body.IndexOf("varallLanes=Task.WhenAll(", StringComparison.Ordinal);
            Assert.True(online >= 0 && lanes > online, "The online branch or its lane wait moved - re-anchor this guard.");

            int begin = body.IndexOf("if(firstRun)_setup.Begin();", StringComparison.Ordinal);
            Assert.True(begin > online && begin < lanes,
                "A first run no longer tells the setup coordinator its downloads have begun, inside the online branch " +
                "and before the lanes are awaited - its 30 s no-progress limit would never apply.");
        }

        [Fact]
        public void AFirstRunIsSupervisedByTheStallWatchdog()
        {
            // Decision 3: failure is progress that stopped, not a fixed 50 s. The whole ternary, so its arms cannot
            // swap: swapped, a first run is cut at 50 s again (#30), and a warm boot loses its bound altogether -
            // it waits on a setup attempt that never started.
            Has(Pipeline(),
                "boollanesFinished=firstRun" +
                "?await_setup.SuperviseAsync(allLanes,CloudSyncTimeoutMs,ct).ConfigureAwait(false)" +
                ":awaitAwaitAllOrTimeoutAsync(allLanes,CloudSyncTimeoutMs,ct).ConfigureAwait(false);",
                "The first-run lanes, and only they, are no longer supervised by the setup coordinator's watchdog.");
        }

        [Fact]
        public void ACancelledFirstRunLaneIsAFailureNotIdle()
        {
            // The log of 2026-11-29: the timeout reset the icon lane to Idle, and Idle reads as "nothing
            // happened", so nothing on screen said setup had failed.
            string reset = Body(Boot(), "privatestaticvoidResetStuckStates(boolfirstRun=false)");
            Has(reset, "SetIconSyncStatus(firstRun?IconSyncStatus.Error:IconSyncStatus.Idle)",
                "A first-run icon lane cancelled at the timeout is reset to Idle instead of failed.");
            Has(reset, "SetDataSync(firstRun?DataSyncStatus.Failed:DataSyncStatus.Idle)",
                "A first-run data lane cancelled at the timeout is reset to Idle instead of failed.");

            // ...and both paths that stop an unfinished first run's lanes say it is one. Only the body above was
            // held, so a caller passing nothing reset a failed setup to Idle with every test green.
            string body = Pipeline();
            Has(Body(body, "if(!lanesFinished)"), "ResetStuckStates(firstRun:firstRun&&_setup.IsActive);",
                "The watchdog's stop no longer files an unfinished first run's cancelled lanes as failed.");
            // The pipeline's last catch, the one right before its finally: the lanes have catches of their own.
            Has(body, "ResetStuckStates(firstRun:firstRun&&_setup.IsActive);}finally{_isPipelineRunning=0;}",
                "A pipeline failure no longer files an unfinished first run's lanes as failed.");
        }

        [Fact]
        public void FullyOperationalIsClaimedOnlyAfterSetupFinished()
        {
            // How setupFinished is decided, not only that it is used: inverted or constant, "fully operational" is
            // logged after a first run that never finished (the log of 2026-11-29). And decided ONCE (#68; merge gate
            // on #80, should fix; the owner's ruling of 2026-12-03): Boot.Phase and the startup event, keyed on the
            // pipeline alone, called the same boot a success the log said was not operational.
            string body = Body(Boot(), "privatestaticvoidFinalizeStartup(boolpipelineOk=true)");

            Has(body, "boolsetupFinished=_setup==null||!_setup.IsActive;varoutcome=StartupOutcomes.Of(pipelineOk,setupFinished);",
                "FinalizeStartup no longer decides the boot's outcome once, from the pipeline and whether setup finished.");
            Has(body, "_state.SetExtra(,outcome.ToString());", "Boot.Phase no longer reports the one outcome.");
            Has(body, "telemetry.TrackEvent(,,StartupOutcomes.TelemetryDetail(outcome));",
                "The startup event no longer carries the one outcome - a first run without its data reads as a success again.");
            Has(body, "_logger?.LogInfo(outcome==StartupOutcome.Ready?", "The log line no longer reads the one outcome.");
            Lacks(body, "pipelineOk?", "Something in FinalizeStartup decides from the pipeline alone again.");
            Lacks(body, "fullyOperational", "A second 'did startup succeed' decision is back.");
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
            // The block must RETURN, and before the fan-out starts. Without the return it logs that it stands aside
            // and then downloads everything alongside the coordinator's own retry.
            string body = Body(Boot(), "privatestaticvoidOnNetworkReconnected(NetworkSnapshotsnap)");
            int standAside = body.IndexOf("if(_setup?.IsActive==true){", StringComparison.Ordinal);
            int fanOut = body.IndexOf("if(Interlocked.Exchange(ref_isReconnecting,1)==1)return;", StringComparison.Ordinal);
            Assert.True(fanOut >= 0, "The reconnect's re-entry guard moved - re-anchor this guard.");
            Assert.True(standAside >= 0 && standAside < fanOut,
                "The reconnect no longer checks for an active first-run setup before it starts its fan-out.");
            Assert.True(Body(body, "if(_setup?.IsActive==true)").EndsWith("return;}", StringComparison.Ordinal),
                "The reconnect fan-out runs alongside the setup coordinator's own retry, duplicating every download.");
        }

        [Fact]
        public void AFirstRunThatStartsOfflineIsToldSoAtOnce()
        {
            // A first run has no cache to fall back on. Without the report its setup bar shows a wait until the
            // 3-minute ceiling, and only then says there is no connection.
            string body = Pipeline();
            Has(body, "}elseif(firstRun){", "The offline branch no longer singles out a first run.");
            Has(Body(body, "elseif(firstRun)"), "_setup.ReportOffline();",
                "An offline first run is no longer reported to the setup coordinator as offline.");
        }

        [Fact]
        public void AFirstRunWaitsForTheProbesVerdictNotTheTenSecondGate()
        {
            // #66 on a first run (merge gate on #80, should fix; the owner's ruling of 2026-12-03): the boot stopped
            // waiting at 10 s for a probe allowed 12 s and told a new user there was no connection. A first run waits
            // for the verdict, joining the probe already running; an ordinary boot keeps its gate.
            string body = Pipeline();
            Has(body, "varprobeWait=SetupConnectivity.BootProbeWait(firstRun,TimeSpan.FromMilliseconds(NetworkProbeTimeoutMs));",
                "Stage 2 no longer gives a first run the wait for the probe's verdict.");
            Has(body,
                "varprobeTask=_network.RequestProbeAsync(userInvoked:firstRun);" +
                "if(awaitTask.WhenAny(probeTask,Task.Delay(probeWait,ct)).ConfigureAwait(false)!=probeTask)",
                "Stage 2 no longer joins the running probe on a first run and waits as long as SetupConnectivity says.");
            Lacks(body, "Task.Delay(NetworkProbeTimeoutMs,ct)", "Stage 2 waits the fixed 10 s gate on a first run again.");
        }

        [Fact]
        public void ShutdownJoinsTheSetupWorkBeforeTheServicesGo()
        {
            // 4-A (merge gate on #79, should fix): the coordinator's retry and asset fetch ran outside this join, so
            // they could still be running when AddinServices.Shutdown disposed the services under them.
            string body = Body(Boot(), "publicstaticvoidShutdown()");
            int reconnect = body.IndexOf("WaitBounded(_reconnectTask,2000,);", StringComparison.Ordinal);
            int setup = body.IndexOf("WaitBounded(_setup?.StopAsync(),2000,);", StringComparison.Ordinal);
            int services = body.IndexOf("AddinServices.Shutdown();", StringComparison.Ordinal);
            Assert.True(reconnect >= 0 && services > reconnect, "The shutdown join moved - re-anchor this guard.");
            Assert.True(setup > reconnect && setup < services,
                "Shutdown no longer joins the setup coordinator's own work, bounded, before the container disposes the services under it.");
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
            //
            // The whole loop, and nothing after it (should fix on the same gate: this guard checked the loop's
            // first line only, and an `if` for the `while`, an inverted test, a `break;` inside it or a dropped
            // delay each passed).
            string body = Body(Coordinator(), "privateasyncTaskRetryDataAsync(CancellationTokenct)");

            Assert.True(body.EndsWith(
                "while((await_sync.ExecuteAsync(SyncRequest.FullSync(isUserAction:false,forceMetaRefresh:true,includePreflight:false),ct)" +
                ".ConfigureAwait(false)).WasBusy){_logger?.LogInfo(,SourceName);awaitTask.Delay(BusyRetryDelay,ct).ConfigureAwait(false);}}",
                StringComparison.Ordinal),
                "The retry no longer asks SyncManager for a live background run again and again while it is busy, waiting " +
                "between asks - a Retry pressed while the previous data run unwinds would be turned away at once.");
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

            Has(body, "awaitTrack(Task.Run(()=>RetryCoreAsync())).ConfigureAwait(false);",
                "RetryAsync no longer hands its work to the thread pool.");
            foreach (string lane in new[] { "SyncIconsInBackgroundAsync", "RetryDataAsync(", "RequestProbeAsync(", "StartAttemptLocked(", "PublishIfChanged(" })
                Lacks(body, lane, $"RetryAsync runs '{lane}' on its caller's thread again - Excel's UI thread.");
            Lacks(body, "lock(_gate)", "RetryAsync takes the session lock on Excel's UI thread again - it is held across record writes.");
        }

        // ── The coordinator decides nothing itself (merge gate on #79, should fix) ──
        //
        // Its decisions moved into SetupProgress, SetupSession and SetupConnectivity, which UI.Tests proves
        // (SetupSessionTests). These hold that each is APPLIED where it belongs, whole and inside its method: the
        // guard they replace found the call names anywhere in the file, so an inverted or mis-fed call passed it.

        [Fact]
        public void EachTickDoesWhatTheSessionDecides()
        {
            string body = Body(Coordinator(), "privatevoidEvaluate()");

            Has(body,
                "varprogress=ProgressLocked();RecordArrivalsLocked(progress);" +
                "tick=SetupSession.OnTick(progress,_clock.Verdict(_meter.LastActivityTimestamp,_lanesStarted),_snapshot.Percent);" +
                "if(tick.Action==SetupTickAction.KeepRunning)_snapshot=SetupSnapshot.Running(tick.Percent,_clock.SinceStart);",
                "A watchdog tick no longer records what arrived, asks SetupSession.OnTick with the monotonic verdict and the " +
                "bar on screen, and shows the bar it returns.");
            Assert.True(body.EndsWith(
                "if(tick.Action==SetupTickAction.Succeed)Succeed();" +
                "elseif(tick.Action==SetupTickAction.Fail)Fail(tick.Cause,);" +
                "elsePublishIfChanged(force:false);}", StringComparison.Ordinal),
                "A watchdog tick no longer succeeds, fails with the session's cause, or publishes, exactly as SetupSession decided.");
        }

        [Fact]
        public void TheEndOfTheLanesDoesWhatTheSessionDecides()
        {
            string body = Body(Coordinator(), "privatevoidEvaluateAtEnd(stringwhy)");

            Has(body, "varprogress=ProgressLocked();RecordArrivalsLocked(progress);tick=SetupSession.OnLanesFinished(progress);",
                "The end of the lanes no longer records what arrived and asks SetupSession.OnLanesFinished.");
            Assert.True(body.EndsWith("if(tick.Action==SetupTickAction.Succeed)Succeed();elseFail(tick.Cause,why+);}", StringComparison.Ordinal),
                "The end of the lanes no longer succeeds or fails with the session's cause.");
        }

        [Fact]
        public void WhatArrivedIsReadThroughOneObservation()
        {
            string code = Coordinator();
            string body = Body(code, "privateSetupProgressProgressLocked()");

            Has(body, "boolreportIsCurrent=SetupStepRules.IsFromThisAttempt(report,_reportAtAttemptStart);",
                "Only a report of this attempt may count as this attempt's data run.");
            Has(body,
                "running:snap.DataSync?.Status==DataSyncStatus.Running,hasReport:reportIsCurrent," +
                "isAborted:reportIsCurrent&&report.IsAborted,syncWithheld:reportIsCurrent&&report.SyncWithheld," +
                "retryableFailures:reportIsCurrent?report.RetryableFailures:0);",
                "The data lane's facts are no longer taken from this attempt's report alone.");
            Has(body,
                "returnSetupProgress.Of(newSetupObservation(_record,snap.Connectivity," +
                "snap.IconState,snap.IconsDownloaded,snap.IconsTotal,_icons?.LastSyncRetryableFailures??0," +
                "_registry?.Count??0," +
                "data,snap.DataEntitiesDone,snap.DataEntitiesTotal,snap.DataSync?.Status.ToString()));",
                "The observation no longer carries each fact from its own source, in its own place.");

            // None of the old inline definitions may come back anywhere in the file.
            Lacks(code, "IconsArrived&&MetadataArrived&&DataArrived", "'Finished' is defined inline again, beside SetupRequirements.Required.");
            Lacks(code, "newDictionary<SetupStep,double>", "The bar is built from a fixed table again - it throws the day the list grows.");
            foreach (string rule in new[] { "SetupStepRules.IconsArrived(", "SetupStepRules.MetadataArrived(", "SetupStepRules.DataArrived(", "SetupStepRules.CauseOf(" })
                Lacks(code, rule, $"The coordinator applies '{rule}' itself again, instead of through SetupProgress and SetupSession.");
        }

        [Fact]
        public void ArrivalsAndProgressAreRecordedAsTheSessionDecides()
        {
            string body = Body(Coordinator(), "privatevoidRecordArrivalsLocked(SetupProgressprogress)");

            Has(body,
                "varbefore=_record;_record=SetupSession.WithArrivals(_record,progress);boolrecorded=!ReferenceEquals(before,_record);" +
                "if(SetupSession.ShouldPersist(before,_record)){_store.Write(_record);",
                "Newly arrived steps are no longer recorded and written as SetupSession decides - a restart would start over.");
            Assert.True(body.EndsWith(
                "varcounters=progress.Observation.Counters;if(SetupSession.Moved(_highWater,counters,recorded))_clock.StepProgressed();" +
                "_highWater=_highWater.HighWater(counters);}", StringComparison.Ordinal),
                "File progress no longer resets the no-progress clock as SetupSession.Moved decides.");
        }

        [Fact]
        public void BeginRetryAndAReturningConnectionAskTheSession()
        {
            string code = Coordinator();

            string begin = Body(code, "publicvoidBegin()");
            Has(begin, "varaction=SetupSession.OnBegin(_snapshot.Phase);if(action==SetupBeginAction.Ignore)return;",
                "Begin no longer asks SetupSession what the boot reaching its lanes means.");
            Has(begin, "if(action==SetupBeginAction.StartFreshAttempt)StartAttemptLocked(,lanesStarted:true);elseStartNoProgressLimitLocked();",
                "Begin no longer watches the lanes as SetupSession decided - a fresh attempt, or the no-progress limit.");

            Has(Body(code, "publicasyncTaskRetryAsync()"), "if(!SetupSession.CanRetry(Snapshot.Phase))return;",
                "RetryAsync no longer asks SetupSession whether a retry may start.");

            string core = Body(code, "privateasyncTaskRetryCoreAsync()");
            Has(core, "if(!SetupSession.CanRetry(_snapshot.Phase))return;", "The retry no longer re-checks, under the lock, that setup failed.");
            Has(core, "lanes=SetupSession.RetryLanes(ProgressLocked());", "The retry no longer runs exactly the lanes SetupSession names.");
            Has(core,
                "if(lanes.Contains(SetupLane.Icons)&&_icons!=null)work.Add(_icons.SyncIconsInBackgroundAsync(ct));" +
                "if(lanes.Contains(SetupLane.Data)&&_sync!=null)work.Add(RetryDataAsync(ct));",
                "The retry no longer maps each lane SetupSession names to its service.");

            Has(Body(code, "privatevoidOnAddinStateChanged(AddinSnapshotsnap)"),
                "varnow=snap.Connectivity;varbefore=_lastConnectivity;_lastConnectivity=now;" +
                "if(!SetupSession.ShouldAutoRetry(before,now,Snapshot.Phase))return;",
                "A returning connection no longer retries a failed setup exactly when SetupSession says so.");
        }

        // ── Retry needs a confirmed connection (#66; the owner's ruling of 2026-12-03) ──

        [Fact]
        public void RetryDownloadsOnlyOnAConfirmedConnection()
        {
            // IconService and SyncManager each skip their work unless the state is Online, so a Retry that started
            // them on an unfinished probe downloaded nothing and failed with the wrong words. The probe's verdict
            // ends the wait (joining a probe already running), bounded; only the ceiling applies meanwhile.
            string code = Coordinator();
            string core = Body(code, "privateasyncTaskRetryCoreAsync()");

            Has(core, "StartAttemptLocked(,lanesStarted:false);",
                "Retry starts its no-progress limit before the probe answers again - a slow verdict would count as a stall.");
            Has(core,
                "if(_network!=null&&SetupConnectivity.ShouldProbeFirst(_state.Snapshot.Connectivity))" +
                "awaitTask.WhenAny(_network.RequestProbeAsync(userInvoked:true),Task.Delay(SetupConnectivity.VerdictWait,ct)).ConfigureAwait(false);" +
                "if(!SetupConnectivity.CanDownload(_state.Snapshot.Connectivity)){Fail(SetupFailureCause.Offline,);return;}",
                "Retry no longer waits for the probe's verdict and fails as offline without a confirmed connection.");

            int verdict = core.IndexOf("SetupConnectivity.CanDownload(", StringComparison.Ordinal);
            int limit = core.IndexOf("StartNoProgressLimitLocked(", StringComparison.Ordinal);
            int icons = core.IndexOf("SyncIconsInBackgroundAsync(", StringComparison.Ordinal);
            Assert.True(verdict >= 0 && limit > verdict && icons > limit,
                "Retry starts a download, or its no-progress limit, before it has a confirmed connection.");

            foreach (string own in new[] { "ConnectivityStatus.Offline", "ConnectivityStatus.Online", ".IsOnline" })
                Lacks(code, own, $"The coordinator decides connectivity itself again ('{own}'), beside SetupConnectivity.");
        }

        // ── One definition each: the ingestion rule and the boot's licence limit (merge gate on #79, should fix) ──

        [Fact]
        public void RetryAsksTheIngestionRuleAndTheBootsLicenceLimit()
        {
            string code = Coordinator();

            Has(Body(code, "privateasyncTaskRetryDataAsync(CancellationTokenct)"),
                "if(_license!=null&&_security!=null&&IngestionTrustPolicy.ShouldWithholdIngestion((int)_security.Verification))" +
                "awaitTask.WhenAny(_license.CheckLicenseAsync(forceRefresh:true),Task.Delay(LicenceBudget,ct)).ConfigureAwait(false);",
                "Retry no longer checks the licence first exactly when IngestionTrustPolicy would withhold the data it fetches.");
            Lacks(code, "TierVerification.", "The coordinator re-derives the ingestion-withhold rule from the tier again.");

            Has(code, "privatestaticreadonlyTimeSpanLicenceBudget=TimeSpan.FromMilliseconds(BootLimits.LicenseCheckMs);",
                "Retry no longer takes its licence limit from BootLimits.");
            Lacks(code, "TimeSpan.FromSeconds(10)", "Retry re-declares a boot limit as a literal again.");
            Lacks(code, "TimeSpan.FromSeconds(30)", "Retry re-declares a boot limit as a literal again.");
            Has(Boot(), "privateconstintLicenseCheckTimeoutMs=BootLimits.LicenseCheckMs;",
                "The boot's lane A no longer takes its licence limit from BootLimits - the two can drift again.");
        }

        // ── Shutdown can join what the coordinator started (4-A; merge gate on #79, should fix) ──

        [Fact]
        public void EverythingTheCoordinatorStartsIsTrackedForShutdown()
        {
            // The retry, its lanes and the asset fetch after success ran outside the boot's bounded shutdown join,
            // so they could still be running when the container disposed IconService and SyncManager under them.
            string code = Coordinator();

            Has(Body(code, "publicasyncTaskRetryAsync()"), "awaitTrack(Task.Run(()=>RetryCoreAsync())).ConfigureAwait(false);",
                "The retry is no longer tracked for shutdown.");
            Has(Body(code, "privateasyncTaskRetryCoreAsync()"), "varall=Track(Task.WhenAll(work));",
                "The retry's lanes are no longer tracked for shutdown.");
            Has(Body(code, "privatevoidSucceed()"), "varfetch=Track(_assets.CheckAndDownloadAsync(force:false,ct:shutdown));",
                "The asset fetch after setup is no longer tracked for shutdown.");
            Has(Body(code, "privateTaskTrack(Tasktask)"), "{lock(_workGate){_work.RemoveAll(t=>t.IsCompleted);_work.Add(task);}returntask;}",
                "Track no longer keeps the work it is given.");

            string stop = Body(code, "publicTaskStopAsync()");
            Has(stop, "_shutdown.Cancel();", "StopAsync no longer cancels the coordinator's work.");
            Has(stop, "lock(_workGate)pending=_work.Where(t=>!t.IsCompleted).ToArray();", "StopAsync no longer joins the tracked work.");
        }

        // ── #72: first run from the manifest ON DISK (merge gate on #80, should fix, twice) ──

        [Fact]
        public void FirstRunIsDecidedFromTheManifestOnDiskNotTheLoadedFlag()
        {
            // The in-memory IsManifestLoaded is set by the icon prewarm, which races this read: keying on it put
            // existing users through setup on a slow start. Going back to it passed every test before this guard.
            string code = Coordinator();
            string body = Body(code, "publicboolIsSetupNeeded");

            Has(body, "_record=_store.Read();boolhasIcons=File.Exists(IconService.LocalManifestPath);",
                "IsSetupNeeded no longer decides from the record and the manifest file on disk.");
            Has(body, "if(SetupRecordPolicy.IsLegacyInstall(_record,hasIcons))", "IsSetupNeeded no longer asks the legacy rule.");
            Has(body, "_needed=SetupRecordPolicy.NeedsSetup(_record,hasIcons);", "IsSetupNeeded no longer asks the record policy.");
            Lacks(code, "IsManifestLoaded", "The coordinator reads the in-memory manifest flag again (#72).");
        }

        // ── The designer ──

        [Fact]
        public void TheSetupGroupIsDeclaredHiddenAndLastOnTheTab()
        {
            // Read scrubbed wherever code is the claim, so a commented-out line does not count (merge gate on #80,
            // should fix: the raw read passed a commented-out `Visible = false`, which would show the Setup group to
            // every returning user). The two values inside string literals are matched as whole, uncommented lines.
            string code = Code("mbiXaddin", "mbiXRibbon.Designer.cs");
            Has(code, "this.grpFirstRunSetup.Visible=false;", "The setup group is no longer declared hidden.");
            Has(code, "this.btnFirstRunSetup.ControlSize=Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;",
                "The setup button is no longer declared large.");

            string designer = Raw("mbiXaddin", "mbiXRibbon.Designer.cs");
            Assert.Matches(new Regex("^[ \\t]*this\\.grpFirstRunSetup\\.Label = \"Setup\";", RegexOptions.Multiline), designer);
            Assert.Matches(new Regex("^[ \\t]*this\\.btnFirstRunSetup\\.OfficeImageId = \"\\w+\";", RegexOptions.Multiline), designer);

            var adds = Regex.Matches(code, @"this\.tabRateX\.Groups\.Add\(this\.(\w+)\);")
                .Cast<Match>().Select(m => m.Groups[1].Value).ToList();
            Assert.Equal("grpFirstRunSetup", adds.Last());
        }

        [Fact]
        public void TheSetupButtonIsWiredToItsClickHandler()
        {
            // Read scrubbed, so a commented-out line does not count (merge gate on #80, must fix). Unwired, the
            // setup button does nothing: no Retry after a failure, no install for a required update.
            Has(Code("mbiXaddin", "mbiXRibbon.Designer.cs"),
                "this.btnFirstRunSetup.Click+=newMicrosoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.btnFirstRunSetup_Click);",
                "btnFirstRunSetup's Click is no longer wired to btnFirstRunSetup_Click - Retry and the required update's install do nothing.");
        }

        [Fact]
        public void Group2IsLeftExactlyAsItWas()
        {
            string designer = Code("mbiXaddin", "mbiXRibbon.Designer.cs");   // scrubbed: a commented-out Add does not count
            var items = Regex.Matches(designer, @"this\.group2\.Items\.Add\(this\.(\w+)\);")
                .Cast<Match>().Select(m => m.Groups[1].Value).ToArray();

            Assert.Equal(new[] { "btnCheckUpdates", "btnSyncIcons", "btnSyncAssets" }, items);
        }
    }
}
