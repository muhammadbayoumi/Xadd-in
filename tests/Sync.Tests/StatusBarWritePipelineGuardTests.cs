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
        private static string Service()
            => SourceTextGuard.Dense(
                SourceTextGuard.ReadScrubbed("mbiXaddin", "Infrastructure", "UI", "StatusBarService.cs"));

        [Fact]
        public void TheThrottleDefersTheMessageInsteadOfDroppingIt()
        {
            string code = Service();

            // The trailing edge. Without a pending slot the throttle has nowhere to put the message it
            // refused, so the last update of a burst is lost and the bar holds a stale value.
            Assert.True(code.IndexOf("_pendingText=message", StringComparison.Ordinal) >= 0,
                "The throttle must HOLD the message it declines, not return and lose it.");

            Assert.True(code.IndexOf("ArmFlushLocked(", StringComparison.Ordinal) >= 0,
                "Holding a message is only half of it — something has to deliver it when the window " +
                "closes, or it is still dropped, just more slowly.");
        }

        [Fact]
        public void AFailedWriteUndoesTheDedupeSoARetryIsPossible()
        {
            string code = Service();

            // The old code recorded the text as sent BEFORE Excel accepted it, so an identical message
            // returned early for the rest of the operation. The comment promised a retry that the dedupe
            // made unreachable.
            Assert.True(code.IndexOf("OnWriteFailed(", StringComparison.Ordinal) >= 0,
                "A rejected COM write must be handled, not swallowed into a comment that claims a retry.");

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
        public void EveryWriteTakesTheSameRouteToTheUiThread()
        {
            string code = Service();

            // Two routes with different latencies inverted each other: an inline write ran immediately
            // while an earlier queued one was still waiting, then the older message overwrote the newer.
            Assert.True(
                code.IndexOf("SynchronizationContext.Current==_uiContext", StringComparison.Ordinal) < 0,
                "MarshalToUI must not branch on the current thread. One FIFO queue is what gives writes " +
                "a total order; running inline when already on the UI thread is what broke it.");

            Assert.True(code.IndexOf("_uiContext.Post(", StringComparison.Ordinal) >= 0,
                "Writes reach Excel through Post.");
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

            Assert.True(code.IndexOf("stringBuildMessageLocked(){lock(_lock)", StringComparison.Ordinal) < 0,
                "BuildMessageLocked must not take _lock itself — that reintroduces the two-acquisition " +
                "race between building a message and committing it.");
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
