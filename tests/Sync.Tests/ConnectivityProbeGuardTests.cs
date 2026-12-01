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
        public void TheProbeReturnsOnTheFirstSuccessNotTheSlowestAnswer()
        {
            string code = Monitor();

            Assert.True(code.IndexOf("Task.WhenAll(", StringComparison.Ordinal) < 0,
                "WhenAll waits for the slowest probe. The point of running two in parallel is that the " +
                "FIRST success settles it — the secondary answers in ~200ms while the primary may stall " +
                "for its full 12s timeout.");

            Assert.True(code.IndexOf("FirstSuccessAsync(", StringComparison.Ordinal) >= 0,
                "The verdict must come from a first-success helper.");
        }

        [Fact]
        public void TheLosingProbesFaultsAreObserved()
        {
            string code = Monitor();

            // Returning on the first success leaves the other probe running with nobody awaiting it. An
            // unobserved fault resurfaces from the finalizer as an UnobservedTaskException.
            int at = code.IndexOf("staticvoidObserve(", StringComparison.Ordinal);
            Assert.True(at >= 0,
                "Something must observe the stragglers' faults once FirstSuccessAsync returns early.");

            string body = code.Substring(at, Math.Min(400, code.Length - at));
            Assert.True(body.IndexOf("OnlyOnFaulted", StringComparison.Ordinal) >= 0,
                "Observe must attach a fault continuation, not merely touch the task.");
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

            Assert.True(code.IndexOf("returnuserInvoked?_inFlightProbe:", StringComparison.Ordinal) >= 0,
                "A user-invoked request joins the probe in flight; a background one steps aside. " +
                "Both must avoid starting a second probe.");
        }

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
