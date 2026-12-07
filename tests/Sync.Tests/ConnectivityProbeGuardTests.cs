using System;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// Holds the shape of the connectivity probe and the OS-event debounce in NetworkMonitor.
    ///
    /// The monitor takes IStatusBarService and IHttpClientService, but reads
    /// NetworkInterface.GetIsNetworkAvailable() as a static, so it cannot be constructed in a test as it
    /// stands. The properties below are the ones the fixes depend on, asserted against source text.
    ///
    /// What they hold, and what it cost to learn it:
    ///   * Task.WhenAll waited for the SLOWEST probe, defeating the first-success design its own comment
    ///     described — and all five ribbon commands await this method with no timeout, so a stalling
    ///     primary froze the clicked button for twelve seconds.
    ///   * The debounce handled the FIRST OS event of a burst and dropped the rest, and the first event is
    ///     the unsettled one (adapter up, no DHCP address yet) — the "works only after a restart" symptom.
    ///   * It measured that window with the wall clock, so a backwards step discarded every event until
    ///     wall-clock time caught up.
    /// </summary>
    public class ConnectivityProbeGuardTests
    {
        private static string Monitor()
            => SourceTextGuard.Dense(
                SourceTextGuard.ReadScrubbed("mbiXaddin", "Infrastructure", "Network", "NetworkMonitor.cs"));

        [Fact]
        public void TheProbeWaitsForTheDECISIVEEndpointBeforeAnsweringAtAll()
        {
            string code = Monitor();

            // This guard asserts the OPPOSITE of what its first draft did, and the reversal is the point.
            //
            // The draft held "return on the first success", reasoning from the probe's own comment that
            // GitHub's ~200ms answer could keep the add-in online while the primary stalled. That is
            // false one layer down: HttpClientService.ReportsConnectivity gates EVERY ledger write behind
            // Host.EndsWith("google.com"), deliberately, because a GitHub version-check "routinely fails
            // independently of the backend". So the secondary writes nothing to the ledger — and the
            // ledger is the only writer of _state.Connectivity, which starts Unknown.
            //
            // Returning early would therefore have handed callers online:true while IsOnline was still
            // false, and all seven of them read IsOnline on the very next line. Boot Stage 2 would have
            // skipped stages 3-4 outright. Awaiting both probes is what makes the answer true.
            Assert.True(code.IndexOf("FirstSuccessAsync", StringComparison.Ordinal) < 0,
                "First-success-wins cannot produce a verdict here: only the critical endpoint writes the " +
                "ledger, so returning on the secondary reports online while IsOnline is still false.");

            Assert.True(code.IndexOf("WhenAllObservedAsync(", StringComparison.Ordinal) >= 0,
                "Both probes must be awaited, so the decisive one has reported before the method answers.");
        }

        [Fact]
        public void EveryProbeFaultIsObservedAndTheVerdictSurvivesOne()
        {
            string code = Monitor();

            // A bare Task.WhenAll rethrows the FIRST fault, which skipped the verdict and the status-bar
            // line below it — so a successful secondary went unreported when the primary threw.
            Assert.True(code.IndexOf("Task.WhenAll(", StringComparison.Ordinal) < 0,
                "A bare WhenAll rethrows and skips the verdict; await each probe and observe its fault.");

            int at = code.IndexOf("staticasyncTaskWhenAllObservedAsync(", StringComparison.Ordinal);
            Assert.True(at >= 0, "WhenAllObservedAsync not found — has this guard gone stale?");

            string body = code.Substring(at, Math.Min(500, code.Length - at));
            Assert.True(body.IndexOf("catch", StringComparison.Ordinal) >= 0,
                "Each probe must be awaited inside a catch, so a fault is observed rather than rethrown.");

            Assert.True(code.IndexOf("staticboolSucceeded(", StringComparison.Ordinal) >= 0,
                "The verdict must be read from each task's own outcome after the wait, not from the " +
                "wait completing.");
        }

        [Fact]
        public void NothingOfTheProbesOwnWorkRunsUnderTheGate()
        {
            string code = Monitor();

            // An async method runs its body SYNCHRONOUSLY up to its first real await. Assigning
            // `_inFlightProbe = RunProbeAsync(...)` inside the lock therefore ran BeginScope (which takes
            // StatusBarService's lock), GetIsNetworkAvailable, and both GetAsync prefixes — including a
            // synchronous system-proxy resolution — while holding _probeGate. A ribbon click arrives on
            // the UI thread, so the UI thread could block in Monitor.Enter behind a thread-pool thread
            // doing all of that, with no message pump.
            Assert.True(code.IndexOf("_inFlightProbe=RunProbeAsync(", StringComparison.Ordinal) < 0,
                "The probe must not be STARTED under _probeGate: an async method's prefix runs on the " +
                "calling thread, and that thread can be Excel's UI thread.");

            Assert.True(code.IndexOf("newTaskCompletionSource<bool>()", StringComparison.Ordinal) >= 0,
                "The gate should reserve the slot with a placeholder and nothing more.");

            Assert.True(code.IndexOf("Task.Run(async()=>", StringComparison.Ordinal) >= 0,
                "The probe body belongs off the caller's thread entirely.");
        }

        [Fact]
        public void TheSettleHasItsOwnLockAndADeadline()
        {
            string code = Monitor();

            // Sharing _probeGate would have made the definitive "no adapter" path — documented as
            // instant — wait behind a running probe.
            Assert.True(code.IndexOf("_settleGate", StringComparison.Ordinal) >= 0,
                "The settle timer needs its own lock, or the instant-offline path is no longer instant.");

            // And a burst that never stops would re-arm forever, starving revalidation completely.
            Assert.True(code.IndexOf("NetworkSettleDeadline", StringComparison.Ordinal) >= 0,
                "Re-arming on every event needs a ceiling: a flapping VPN or docking station produces a " +
                "continuous stream of address changes, and without a deadline the probe never runs.");
        }

        [Fact]
        public void AUserInvokedProbeJoinsTheOneInFlight()
        {
            string code = Monitor();

            // The old code took a SemaphoreSlim with an unbounded WaitAsync(), so a second click queued a
            // second full probe behind the first.
            Assert.True(code.IndexOf("_probeLock", StringComparison.Ordinal) < 0,
                "The unbounded semaphore wait is what made two clicks cost two probes.");

            Assert.True(code.IndexOf("_inFlightProbe", StringComparison.Ordinal) >= 0,
                "There must be a handle on the running probe so a second request can join it.");

            Assert.True(code.IndexOf("returnuserInvoked||recheck?_inFlightProbe:", StringComparison.Ordinal) >= 0,
                "A user-invoked request and a setup check join the probe in flight; a background one steps aside. " +
                "All of them must avoid starting a second probe.");
        }

        [Fact]
        public void ASetupCheckIsQuietAndCountsAnswersFromTheStartOfTheProbeItWaitsFor()
        {
            // #194 item 2: a failed setup checks the connection every few minutes, for as long as Excel stays open. Every
            // error reaches telemetry, which takes 50 a session, so a check that logged its failures as errors would use
            // the cap up in about four hours of outage, and later real errors would never reach us.
            string code = Monitor();

            string recheck = Body(code, "publicasyncTask<bool>RecheckAsync()");
            Assert.True(recheck.IndexOf(
                    "Taskprobe=StartProbe(userInvoked:false,recheck:true,outlongbefore);awaitprobe.ConfigureAwait(false);" +
                    "return_ledger.ReachableReports>before;", StringComparison.Ordinal) >= 0,
                "A check must count the answers that arrive while the probe it waits for runs - not compare clock times, " +
                "and not read the state, which a stale Online would answer for a dead connection.");

            // Joining a probe already running, the check counts from that probe's start: counted from the moment it
            // joined, a Google answer that came first would read as no answer, and the next one as a returned connection.
            Assert.True(code.IndexOf(
                    "if(busy){reportsAtStart=_reportsAtProbeStart;returnuserInvoked||recheck?_inFlightProbe:", StringComparison.Ordinal) >= 0,
                "A check that joins the probe in flight must count answers from that probe's start.");
            Assert.True(code.IndexOf(
                    "_inFlightProbe=reservation.Task;_reportsAtProbeStart=reportsAtStart;}", StringComparison.Ordinal) >= 0,
                "A probe must record, as it starts, the count a check joining it will count from.");
            // ...and that count is read as the probe starts and not written again. With `reportsAtStart = 0` anywhere in
            // StartProbe, every check after Google's first answer of the session would read as answered, and in a stale
            // Online the first check would stop the checks for a dead connection. A guard on the opening statement alone let
            // that line in after the reservation (merge gate on #220: tests SF1, then the tests re-review's SF-A), so
            // StartProbe is pinned whole, and the count a joining check reads is written in one place.
            string startProbe = Body(code, "privateTaskStartProbe(booluserInvoked,boolrecheck,outlongreportsAtStart)");
            Assert.True(startProbe ==
                    "{reportsAtStart=_ledger.ReachableReports;if(!_isRunning||_isDisposed)returnTask.FromResult(0);" +
                    "TaskCompletionSource<bool>reservation;" +
                    "lock(_probeGate){boolbusy=_inFlightProbe!=null&&!_inFlightProbe.IsCompleted;" +
                    "if(busy){reportsAtStart=_reportsAtProbeStart;returnuserInvoked||recheck?_inFlightProbe:Task.FromResult(0);}" +
                    "reservation=newTaskCompletionSource<bool>();_inFlightProbe=reservation.Task;_reportsAtProbeStart=reportsAtStart;}" +
                    "Task.Run(async()=>{try{awaitRunProbeAsync(userInvoked,quiet:recheck).ConfigureAwait(false);}" +
                    "catch(Exceptionex){_logger?.LogWarning($);}finally{reservation.TrySetResult(true);}});" +
                    "returnreservation.Task;}",
                "A probe must count from the answers already counted when it starts - not from zero, not from an older count. " +
                "StartProbe is now: " + startProbe);
            Assert.True(Count(code, "_reportsAtProbeStart=") == 1,
                "The count a check joining the probe counts from must be written only where the probe starts.");

            Assert.True(code.IndexOf("awaitRunProbeAsync(userInvoked,quiet:recheck)", StringComparison.Ordinal) >= 0,
                "A setup check must run the probe quietly, and only a setup check.");
            // Every other caller - the boot, an OS event, a ribbon click, Retry - comes through RequestProbeAsync, which must
            // stay loud. It is expression-bodied, so it is pinned whole: Body would take the next brace, RecheckAsync's
            // (merge gate on #220, tests SF2).
            Assert.Equal(1, Count(code, "publicTaskRequestProbeAsync(booluserInvoked=false)=>StartProbe(userInvoked,recheck:false,out_);"));
            // ...and inside the monitor nothing reaches the quiet probe another way. StartProbe has two callers,
            // RequestProbeAsync and RecheckAsync, and RecheckAsync has none: an OS event that called either of them directly
            // would run the probe after a network change quietly, its failures warnings that never reach us (merge gate on
            // #220, tests re-review SF-C). Callers outside the monitor are #221 item 13.
            Assert.True(Count(code, "StartProbe(") == 3,
                "StartProbe must be reached only through RequestProbeAsync and RecheckAsync: its declaration and those two calls.");
            Assert.True(Count(code, "RecheckAsync()") == 2,
                "Nothing inside the monitor may call RecheckAsync: it must appear only as the interface member and its implementation.");
            // The condition and the one statement it controls, as one shape at the top of RunProbeAsync. The `if` has no
            // braces, so a guard on the condition alone let a statement slip in between and every probe, quiet checks
            // included, open the line (merge gate on #220: tests O2a, raised to should fix by the adversary).
            Assert.True(Body(code, "privateasyncTaskRunProbeAsync(booluserInvoked,boolquiet)").StartsWith(
                    "{IStatusScopescope=null;try{" +
                    "if(!quiet&&(userInvoked||(_state.Snapshot!=null&&_state.Snapshot.Origin==AddinOrigin.UserAction)))" +
                    "scope=_statusBar.BeginScope();", StringComparison.Ordinal),
                "A quiet probe must open no status-bar line.");
            // ...and it is the monitor's one use of the status bar: a second BeginScope after that span, or in a helper, would
            // open the line for quiet checks too (merge gate on #220, tests re-review SF-B).
            Assert.True(Count(code, "_statusBar.") == 1,
                "The status-bar line must open in one place, under the condition that keeps a quiet probe silent.");
            Assert.Equal(2, Count(code, "timeout:ProbeTimeout,quiet:quiet)") + Count(code, "timeout:SecondaryProbeTimeout,quiet:quiet)"));
        }

        [Fact]
        public void AQuietRequestLogsItsFailureAsAWarningAndStartsNoDiagnostic()
        {
            string code = SourceTextGuard.Dense(
                SourceTextGuard.ReadScrubbed("mbiXaddin", "Infrastructure", "Network", "HttpClientService.cs"));

            Assert.True(code.IndexOf("=>ExecuteAsync(HttpMethod.Get,url,null,scope,bypassCache,ct,timeout,quiet);", StringComparison.Ordinal) >= 0,
                "GetAsync no longer hands its quiet flag on: every setup check's failure would be an error again.");

            // Quiet is a setup check's alone. The interface and the class default it to false and PostAsync passes false;
            // any of them flipped would turn the failures of the icon, asset, update, data and metadata downloads into
            // warnings that never reach us, with no diagnostic (merge gate on #220, tests SF3).
            Assert.Equal(1, Count(code, "TimeSpan?timeout=null,boolquiet=false);"));
            Assert.Equal(1, Count(code, "TimeSpan?timeout=null,boolquiet=false)=>ExecuteAsync(HttpMethod.Get,"));
            Assert.Equal(1, Count(code, "=>ExecuteAsync(HttpMethod.Post,url,payload,scope,bypassCache:true,ct:ct,timeout:null,quiet:false);"));

            string execute = Body(code, "privateasyncTask<ApiResponse>ExecuteAsync(");
            Assert.Equal(2, Count(execute, "LogRequestFailure(quiet,"));
            Assert.Equal(2, Count(execute, "awaitReportTransportFailureAsync(url,diagnose:!quiet).ConfigureAwait(false);"));
            Assert.Equal(0, Count(execute, "LogError("));

            Assert.True(Body(code, "privatevoidLogRequestFailure(boolquiet,stringmessage,Exceptionex)").IndexOf(
                    "{if(quiet)_logger?.LogWarning($,SourceName);else_logger?.LogError(message,ex,SourceName);}", StringComparison.Ordinal) == 0,
                "Only a quiet request's failure may be a warning; every other failure stays an error, which reaches us.");

            // Still counted toward Offline: three failed checks are what turn a stale Online into Offline, so that the
            // connection's return is a transition again. Pinned as the method's opening statement, with the flag read once,
            // by the diagnostic alone: a guard that only found the call let `diagnose ? ReportTransportFailure() : 0` pass.
            string report = Body(code, "privateasyncTaskReportTransportFailureAsync(stringurl,booldiagnose=true)");
            Assert.True(report.StartsWith("{if(ReportsConnectivity(url)){intstreak=_ledger?.ReportTransportFailure()??0;", StringComparison.Ordinal),
                "A quiet failure must still count toward Offline, exactly as any other transport failure does.");
            Assert.Equal(1, Count(report, "diagnose"));
            Assert.True(report.IndexOf("if(diagnose)awaitRunDeepNetworkDiagnosticsAsync(url).ConfigureAwait(false);", StringComparison.Ordinal) >= 0,
                "A quiet failure must not start the deep diagnostic, which logs errors of its own.");
        }

        private static int Count(string code, string shape)
        {
            int n = 0;
            for (int at = code.IndexOf(shape, StringComparison.Ordinal); at >= 0; at = code.IndexOf(shape, at + shape.Length, StringComparison.Ordinal)) n++;
            return n;
        }

        private static string Body(string dense, string signature) => SourceTextGuard.Body(dense, signature);

        [Fact]
        public void TheOsEventDebounceActsOnTheLastEventOfTheBurst()
        {
            string code = Monitor();

            Assert.True(code.IndexOf("ArmSettle()", StringComparison.Ordinal) >= 0,
                "A burst of OS network events must re-arm a timer, so the action runs once after the " +
                "burst stops. Acting on the first event acts on the unsettled state.");

            Assert.True(code.IndexOf("OnNetworkSettled()", StringComparison.Ordinal) >= 0,
                "The settled handler is where the revalidation belongs.");

            // The definitive signal must NOT be delayed — "no adapter" is already the final answer.
            int at = code.IndexOf("privatevoidOnOsNetworkChanged(stringreason)", StringComparison.Ordinal);
            Assert.True(at >= 0, "OnOsNetworkChanged not found — has this guard gone stale?");

            string body = code.Substring(at, Math.Min(700, code.Length - at));
            Assert.True(body.IndexOf("ReportNetworkDown()", StringComparison.Ordinal) >= 0,
                "An absent adapter must still be reported immediately, not deferred behind the settle " +
                "delay — otherwise the add-in claims to be online while it plainly is not.");
        }

        [Fact]
        public void TheDebounceNoLongerMeasuresTimeWithTheWallClock()
        {
            string code = Monitor();

            Assert.True(code.IndexOf("DateTime.UtcNow.Ticks", StringComparison.Ordinal) < 0,
                "The debounce window was measured by subtracting wall-clock ticks. UtcNow survives DST " +
                "but not an NTP step or a hand-set clock, and a backwards step made the gap negative so " +
                "every OS network event was discarded until wall-clock time caught up. The timer is now " +
                "the interval, so there is nothing to subtract.");

            Assert.True(code.IndexOf("_lastNetworkEventTick", StringComparison.Ordinal) < 0,
                "The tick field is dead with the arithmetic that used it.");
        }

        [Fact]
        public void TheSettleTimerIsReleasedOnTeardown()
        {
            string code = Monitor();

            int at = code.IndexOf("publicvoidDispose()", StringComparison.Ordinal);
            Assert.True(at >= 0, "Dispose not found — has this guard gone stale?");

            string body = code.Substring(at, Math.Min(600, code.Length - at));
            Assert.True(body.IndexOf("_settleTimer", StringComparison.Ordinal) >= 0,
                "Dispose must release the settle timer. An armed one-shot timer holds the monitor — and " +
                "the HTTP service and ledger it references — past the add-in's teardown.");
        }
    }
}
