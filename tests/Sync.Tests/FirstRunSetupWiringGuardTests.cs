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

        // ── The boot pipeline ──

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
    }
}
