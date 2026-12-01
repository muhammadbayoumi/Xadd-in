using System;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// Holds the shape of StatusBarService's write pipeline.
    ///
    /// The file takes an Excel.Application directly, so no test project can construct it — which is why
    /// four defects lived in it long enough for the owner to build a per-render Debug trail to chase them:
    /// a throttle that dropped the last message of a burst instead of deferring it, a retry the code
    /// promised and could not perform, two write routes with different latencies that inverted each
    /// other's order, and a message built outside the lock it was committed in.
    ///
    /// These guards hold the properties the fixes depend on. They are source-text assertions and say so;
    /// the alternative is nothing at all.
    /// </summary>
    public class StatusBarWritePipelineGuardTests
    {
        /// <summary>
        /// The dense text of one method body, from the first `{` at or after <paramref name="from"/> to its
        /// matching `}`. Literals and comments are already blanked by ReadScrubbed, so no brace inside a
        /// string can throw the count off. A fixed character window was the first draft of three guards in
        /// this file, and review found that each of them could pass on a neighbouring method's text.
        /// </summary>
        private static string MethodBody(string dense, int from)
        {
            int open = dense.IndexOf('{', from);
            Assert.True(open >= 0, "no method body found after the signature");

            int depth = 0;
            for (int i = open; i < dense.Length; i++)
            {
                if (dense[i] == '{') depth++;
                else if (dense[i] == '}')
                {
                    depth--;
                    if (depth == 0) return dense.Substring(open, i - open + 1);
                }
            }

            Assert.True(false, "unbalanced braces while bounding a method body");
            return string.Empty;
        }

        private static string Service()
            => SourceTextGuard.Dense(
                SourceTextGuard.ReadScrubbed("mbiXaddin", "Infrastructure", "UI", "StatusBarService.cs"));

        [Fact]
        public void TheThrottleDefersTheMessageInsteadOfDroppingIt()
        {
            string code = Service();

            // The trailing edge. Without a pending slot the throttle has nowhere to put the message it
            // refused, so the last update of a burst is lost and the bar holds a stale value.
            //
            // SCOPED TO Refresh. The first draft searched the whole file for `_pendingText=message` and
            // `ArmFlushLocked(`, and both also appear in OnWriteFailed — so the assertions passed with
            // the throttle's trailing edge deleted outright. Review caught it: a guard that cannot fail
            // for the thing it names is worse than none, because it reports safety.
            int refresh = code.IndexOf("privatevoidRefresh(boolforce=false)", StringComparison.Ordinal);
            Assert.True(refresh >= 0, "Refresh not found — has this guard gone stale?");

            string body = MethodBody(code, refresh);

            Assert.True(body.IndexOf("_pendingText=message", StringComparison.Ordinal) >= 0,
                "The THROTTLE in Refresh must HOLD the message it declines, not return and lose it. " +
                "(OnWriteFailed holding one is a different mechanism and does not satisfy this.)");

            Assert.True(body.IndexOf("ArmFlushLocked(", StringComparison.Ordinal) >= 0,
                "Holding a message is only half of it — Refresh has to arm the flush that delivers it " +
                "when the window closes, or it is still dropped, just more slowly.");
        }

        [Fact]
        public void AFailedWriteUndoesTheDedupeSoARetryIsPossible()
        {
            string code = Service();

            // The old code recorded the text as sent BEFORE Excel accepted it, so an identical message
            // returned early for the rest of the operation. The comment promised a retry that the dedupe
            // made unreachable.
            // Scoped to PostWrite, not the whole file: the first draft's `OnWriteFailed(` search matched
            // the method's OWN declaration, so it passed with every call site removed.
            int post = code.IndexOf("privatevoidPostWrite(", StringComparison.Ordinal);
            Assert.True(post >= 0, "PostWrite not found — has this guard gone stale?");

            Assert.True(MethodBody(code, post).IndexOf("OnWriteFailed(", StringComparison.Ordinal) >= 0,
                "A rejected COM write must be handled where the write happens, not swallowed into a " +
                "comment that claims a retry.");

            int at = code.IndexOf("privatevoidOnWriteFailed(", StringComparison.Ordinal);
            Assert.True(at >= 0, "OnWriteFailed not found — has this guard gone stale?");

            string body = code.Substring(at, Math.Min(600, code.Length - at));
            Assert.True(body.IndexOf("_lastQueuedText=string.Empty", StringComparison.Ordinal) >= 0,
                "On failure the dedupe key must be cleared, or the same text can never be sent again " +
                "and the bar stays blank for the whole operation.");
        }

        [Fact]
        public void TheRetryIsBoundedBecauseMessageFilterAlreadySpentItsOwn()
        {
            string code = Service();

            // COM retry is not this class's decision. MessageFilter, registered once in
            // ThisAddIn_Startup, owns it for the whole add-in and has already retried a rejected call
            // for up to MaxRetryMs (3 s) with an escalating delay. A failure that reaches here means
            // Excel refused for LONGER than that — so an unbounded retry would be a second, unbounded
            // layer on a bounded one. The first draft of this pipeline had exactly that: OnWriteFailed
            // armed a flush, which re-queued, which failed, which armed again, with no counter anywhere.
            // Found by the twin search, not by reading this file.
            Assert.True(code.IndexOf("MaxWriteRetries", StringComparison.Ordinal) >= 0,
                "The retry must have a budget. Without one, a persistently busy Excel is retried every " +
                "100ms for the rest of the session.");

            Assert.True(code.IndexOf("_retryCount>=MaxWriteRetries", StringComparison.Ordinal) >= 0,
                "The budget must actually be CHECKED, not merely declared.");

            int at = code.IndexOf("privatevoidOnWriteFailed(", StringComparison.Ordinal);
            Assert.True(at >= 0, "OnWriteFailed not found — has this guard gone stale?");

            string body = code.Substring(at, Math.Min(1400, code.Length - at));
            Assert.True(body.IndexOf("LogWarning", StringComparison.Ordinal) >= 0,
                "Giving up must be logged at Warning, not Debug: at that point the bar is wrong and will " +
                "stay wrong until something else writes, which belongs in the user's own log. A retry " +
                "stays at Debug — it is expected and self-correcting.");
        }

        [Fact]
        public void ASuccessfulWriteResetsTheRetryBudget()
        {
            string code = Service();

            // The budget is per MESSAGE. If a success did not clear it, a later unrelated failure would
            // inherit a spent budget and give up on its first attempt.
            int at = code.IndexOf("_excelApp.StatusBar=message", StringComparison.Ordinal);
            Assert.True(at >= 0, "The status-bar write not found — has this guard gone stale?");

            string body = code.Substring(at, Math.Min(400, code.Length - at));
            Assert.True(body.IndexOf("_retryCount=0", StringComparison.Ordinal) >= 0,
                "A write Excel accepted must reset the retry budget.");
        }

        [Fact]
        public void WriteOrderIsKeptByASequenceNotByForcingOneRoute()
        {
            string code = Service();

            // This guard asserts the OPPOSITE of its first draft, and the reversal is the finding.
            //
            // Two delivery routes with different latencies did invert each other: an inline write ran
            // immediately while an earlier queued one was still waiting, and the older message then
            // overwrote the newer. The draft's answer was to make EVERY write Post, for one FIFO queue.
            //
            // Review found what that costs. UpdateCommand.HandleExcelRestart runs on the UI thread with
            // no await, writes "Saving workbooks and forcing restart...", then saves every workbook and
            // calls Process.Kill() WITHOUT returning to the message pump. A queued write cannot render
            // there, so the user watches the add-in force-save their workbooks and kill Excel with a
            // blank bar — a symptom UpdateCommand's own comment says was already fixed once.
            //
            // So the inline route stays, and order is kept by a sequence number instead: whichever write
            // runs second sees a newer _renderedSeq and gives up.
            Assert.True(
                code.IndexOf("SynchronizationContext.Current==_uiContext", StringComparison.Ordinal) >= 0,
                "The inline route must stay. A write issued on the UI thread by a path that never returns " +
                "to the message pump can only render inline.");

            Assert.True(code.IndexOf("_uiContext.Post(", StringComparison.Ordinal) >= 0,
                "And a write from another thread must still be queued.");

            Assert.True(code.IndexOf("seq<=_renderedSeq", StringComparison.Ordinal) >= 0,
                "Order is held by the sequence check, which is the only thing standing between the two " +
                "routes and the inversion they used to cause.");

            Assert.True(code.IndexOf("seq=++_writeSeq", StringComparison.Ordinal) >= 0,
                "The sequence must be stamped under the lock that decides the write, or it does not " +
                "describe the decision order.");
        }

        [Fact]
        public void BothTimerCallbacksAreContainedAtTheirBoundary()
        {
            string code = Service();

            // Specific to this project: ThisAddIn registers TaskScheduler.UnobservedTaskException with
            // args.SetObserved(), commented "critical: prevents a full process crash" — and that net
            // covered the Task.Delay().ContinueWith() this class used to use. A System.Threading.Timer
            // callback is NOT a Task, so it is not covered: an escape reaches AppDomain.UnhandledException,
            // which logs and lets the process die, and Rule 6 records what Excel does next. Replacing the
            // continuation with timers moved these callbacks OUT of the only net that stops the crash.
            foreach (string tick in new[] { "privatevoidOnFlushTick(object_)", "privatevoidOnAutoHideTick(object_)" })
            {
                int at = code.IndexOf(tick, StringComparison.Ordinal);
                Assert.True(at >= 0, $"{tick} not found — has this guard gone stale?");

                string body = code.Substring(at, Math.Min(260, code.Length - at));
                Assert.True(body.IndexOf("try{", StringComparison.Ordinal) >= 0
                            && body.IndexOf("catch", StringComparison.Ordinal) >= 0,
                    $"{tick} must contain its own exception. A timer callback is not a Task, so the " +
                    "project's UnobservedTaskException net does not cover it.");
            }
        }

        [Fact]
        public void TheAutoHideIdentityMovesWithItsDeadline()
        {
            string code = Service();

            // A Timer's callback is created ONCE and Change() moves a deadline without replacing it. With
            // the operation token captured in the closure, every later operation re-armed a timer still
            // carrying operation #1's token, the comparison could never match again, and only the FIRST
            // success message ever self-cleared — every one after it stayed on the bar for the session.
            Assert.True(code.IndexOf("_autoHideToken", StringComparison.Ordinal) >= 0,
                "The auto-hide's operation identity must live in a field, so Change() and the identity " +
                "move together.");

            Assert.True(code.IndexOf("_=>AutoHide(", StringComparison.Ordinal) < 0,
                "The token must not be captured in the timer's callback closure: the closure is built " +
                "once and the deadline is moved many times.");
        }

        [Fact]
        public void TheMessageIsBuiltUnderTheLockThatCommitsIt()
        {
            string code = Service();

            // Naming carries the contract: *Locked means the caller holds the lock. The old
            // BuildFinalStringInternal took the lock itself, forcing Refresh into two acquisitions with a
            // race in the gap.
            Assert.True(code.IndexOf("BuildMessageLocked()", StringComparison.Ordinal) >= 0,
                "The builder must run under the caller's lock, not take its own.");

            // The invariant is "the builder does not take the lock", and a dense-text shape match for one
            // exact spelling of that was the first draft — it would pass on `{ if (true) lock (_lock)`
            // and on any reformatting. Bound the body and look inside it instead.
            int build = code.IndexOf("stringBuildMessageLocked()", StringComparison.Ordinal);
            Assert.True(build >= 0, "BuildMessageLocked not found — has this guard gone stale?");

            Assert.True(MethodBody(code, build).IndexOf("lock(_lock)", StringComparison.Ordinal) < 0,
                "BuildMessageLocked must not take _lock ANYWHERE in its body — its caller holds it. " +
                "Taking it again reintroduces the two-acquisition race between building a message and " +
                "committing it, which is one of the two causes of the interleaved ordering.");
        }

        [Fact]
        public void TheThrottleIsMeasuredWithAMonotonicClock()
        {
            string code = Service();

            Assert.True(code.IndexOf("Stopwatch.StartNew()", StringComparison.Ordinal) >= 0,
                "The throttle measures an elapsed interval. With DateTime.Now a backwards clock step " +
                "made the gap negative, so every render was dropped until wall-clock time caught up.");

            Assert.True(code.IndexOf("DateTime.Now", StringComparison.Ordinal) < 0,
                "No DateTime.Now in this file: the one use was the throttle, and it was the defect.");
        }

        [Fact]
        public void BothTimersCanBeStoppedOnTeardown()
        {
            string code = Service();

            // The auto-hide was Task.Delay(...).ContinueWith(...) — untracked, so Dispose could not cancel
            // it and its faults were unobserved.
            Assert.True(code.IndexOf("Task.Delay(3000).ContinueWith", StringComparison.Ordinal) < 0,
                "The auto-hide must not be an orphan continuation.");

            int at = code.IndexOf("publicvoidDispose()", StringComparison.Ordinal);
            Assert.True(at >= 0, "Dispose not found — has this guard gone stale?");

            string body = code.Substring(at, Math.Min(700, code.Length - at));
            foreach (string field in new[] { "_flushTimer", "_autoHideTimer" })
                Assert.True(body.IndexOf(field, StringComparison.Ordinal) >= 0,
                    $"Dispose does not release {field}. An armed one-shot timer holds this service — and " +
                    "Excel's COM proxies through it — past the add-in's teardown.");
        }

        [Fact]
        public void TheDisposedFlagIsVolatile()
        {
            string code = Service();

            // Written on the UI thread by Dispose, read from thread-pool threads by both timers, Refresh,
            // Clear and EndScope. Every other mutable field here is accessed under _lock.
            Assert.True(code.IndexOf("volatilebool_isDisposed", StringComparison.Ordinal) >= 0,
                "_isDisposed is read from thread-pool threads and written on the UI thread with no lock, " +
                "so it needs volatile for the write to be promptly visible.");
        }
    }
}
