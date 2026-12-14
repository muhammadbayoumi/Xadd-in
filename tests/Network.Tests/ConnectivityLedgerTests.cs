using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Xunit;
using mbiXaddin.Infrastructure.Network;

namespace Network.Tests
{
    /// <summary>
    /// Unit tests for <see cref="ConnectivityLedger"/> — the heart of Outcome-Driven Connectivity.
    /// These pin the exact rules that fixed the "offline despite internet, needs a restart" bug:
    /// reachable ⇒ Online instantly; Offline only after 3 CONSECUTIVE transport failures; a single
    /// transient failure never flips state; the StateChanged event fires once per real transition.
    /// </summary>
    public class ConnectivityLedgerTests
    {
        /// <summary>Threshold of consecutive transport failures before Offline (mirrors the SUT const).</summary>
        private const int OfflineThreshold = 3;

        private static (ConnectivityLedger ledger, List<Reachability> events) NewLedger()
        {
            var ledger = new ConnectivityLedger();
            var events = new List<Reachability>();
            ledger.StateChanged += r => { lock (events) events.Add(r); };
            return (ledger, events);
        }

        [Fact]
        public void InitialState_IsUnknown_AndNoLastReachable()
        {
            var ledger = new ConnectivityLedger();

            Assert.Equal(Reachability.Unknown, ledger.State);
            Assert.Equal(DateTime.MinValue, ledger.LastReachableUtc);
        }

        [Fact]
        public void ReportReachable_GoesOnline_RaisesOnce_AndStampsLastReachable()
        {
            var (ledger, events) = NewLedger();

            ledger.ReportReachable();

            Assert.Equal(Reachability.Online, ledger.State);
            Assert.Equal(new[] { Reachability.Online }, events);
            Assert.True(ledger.LastReachableUtc > DateTime.MinValue);
        }

        [Fact]
        public void ReportReachable_WhenAlreadyOnline_DoesNotRaiseAgain()
        {
            var (ledger, events) = NewLedger();

            ledger.ReportReachable();
            ledger.ReportReachable();
            ledger.ReportReachable();

            Assert.Equal(Reachability.Online, ledger.State);
            Assert.Single(events); // only the first Unknown -> Online transition
        }

        [Theory]
        [InlineData(1)]
        [InlineData(OfflineThreshold - 1)] // 2 — still below the threshold
        public void FewerThanThreshold_TransportFailures_StayUnknown_AndSilent(int failures)
        {
            var (ledger, events) = NewLedger();

            for (int i = 0; i < failures; i++) ledger.ReportTransportFailure();

            Assert.Equal(Reachability.Unknown, ledger.State);
            Assert.Empty(events);
        }

        [Fact]
        public void ThreeConsecutiveTransportFailures_GoOffline_AndRaiseOnce()
        {
            var (ledger, events) = NewLedger();

            for (int i = 0; i < OfflineThreshold; i++) ledger.ReportTransportFailure();

            Assert.Equal(Reachability.Offline, ledger.State);
            Assert.Equal(new[] { Reachability.Offline }, events);
        }

        [Fact]
        public void MoreFailures_WhileAlreadyOffline_DoNotRaiseAgain()
        {
            var (ledger, events) = NewLedger();

            for (int i = 0; i < OfflineThreshold + 5; i++) ledger.ReportTransportFailure();

            Assert.Equal(Reachability.Offline, ledger.State);
            Assert.Single(events); // only the crossing transition
        }

        [Fact]
        public void Reachable_ResetsFailureStreak_SoNextSubThresholdFailuresStayOnline()
        {
            var (ledger, events) = NewLedger();

            ledger.ReportTransportFailure(); // streak 1 (Unknown)
            ledger.ReportTransportFailure(); // streak 2 (Unknown)
            ledger.ReportReachable();        // Online, streak reset -> event
            ledger.ReportTransportFailure(); // streak 1
            ledger.ReportTransportFailure(); // streak 2 -> still Online (needs 3 consecutive)

            Assert.Equal(Reachability.Online, ledger.State);
            Assert.Equal(new[] { Reachability.Online }, events);
        }

        [Fact]
        public void Reachable_AfterOffline_RecoversImmediately_AndRaises()
        {
            var (ledger, events) = NewLedger();

            for (int i = 0; i < OfflineThreshold; i++) ledger.ReportTransportFailure(); // Offline
            ledger.ReportReachable();                                                   // Online

            Assert.Equal(Reachability.Online, ledger.State);
            Assert.Equal(new[] { Reachability.Offline, Reachability.Online }, events);
        }

        [Fact]
        public void FullCycle_Online_Offline_Online_RaisesEachTransitionInOrder()
        {
            var (ledger, events) = NewLedger();

            ledger.ReportReachable();                                                   // Online
            for (int i = 0; i < OfflineThreshold; i++) ledger.ReportTransportFailure(); // Offline
            ledger.ReportReachable();                                                   // Online

            Assert.Equal(
                new[] { Reachability.Online, Reachability.Offline, Reachability.Online },
                events);
        }

        [Fact]
        public void ReportNetworkDown_GoesOfflineImmediately_OnASingleCall_AndRaisesOnce()
        {
            var (ledger, events) = NewLedger();

            ledger.ReportNetworkDown(); // ONE definitive OS signal — no threshold

            Assert.Equal(Reachability.Offline, ledger.State);
            Assert.Equal(new[] { Reachability.Offline }, events);
        }

        [Fact]
        public void ReportNetworkDown_FromOnline_FlipsToOffline()
        {
            var (ledger, events) = NewLedger();

            ledger.ReportReachable();   // Online
            ledger.ReportNetworkDown(); // -> Offline

            Assert.Equal(Reachability.Offline, ledger.State);
            Assert.Equal(new[] { Reachability.Online, Reachability.Offline }, events);
        }

        [Fact]
        public void ReportNetworkDown_WhenAlreadyOffline_DoesNotRaiseAgain()
        {
            var (ledger, events) = NewLedger();

            ledger.ReportNetworkDown();
            ledger.ReportNetworkDown();

            Assert.Equal(Reachability.Offline, ledger.State);
            Assert.Single(events);
        }

        [Fact]
        public void Reachable_AfterNetworkDown_RecoversToOnline()
        {
            var (ledger, events) = NewLedger();

            ledger.ReportNetworkDown(); // Offline (adapter gone)
            ledger.ReportReachable();   // adapter back + request succeeded -> Online

            Assert.Equal(Reachability.Online, ledger.State);
            Assert.Equal(new[] { Reachability.Offline, Reachability.Online }, events);
        }

        [Fact]
        public void StateChanged_ObserverThatThrows_DoesNotBreakTheLedger()
        {
            var ledger = new ConnectivityLedger();
            ledger.StateChanged += _ => throw new InvalidOperationException("observer boom");

            var ex = Record.Exception(() => ledger.ReportReachable());

            Assert.Null(ex); // the ledger swallows observer failures
            Assert.Equal(Reachability.Online, ledger.State);
        }

        [Fact]
        public async Task ConcurrentReports_DoNotThrow_AndLeaveAValidState()
        {
            var ledger = new ConnectivityLedger();
            var tasks = new List<Task>();

            for (int i = 0; i < 8; i++)
            {
                bool reach = i % 2 == 0;
                tasks.Add(Task.Run(() =>
                {
                    for (int j = 0; j < 2000; j++)
                    {
                        if (reach) ledger.ReportReachable();
                        else ledger.ReportTransportFailure();
                    }
                }));
            }

            await Task.WhenAll(tasks);

            Assert.True(
                ledger.State == Reachability.Online ||
                ledger.State == Reachability.Offline ||
                ledger.State == Reachability.Unknown);
        }

        [Fact]
        public void ReachableReports_CountsEveryAnswer_AndNothingElse()
        {
            // A failed setup's check reads this before and after it runs (#194 item 2): only an answer may move it, even
            // one that changes no state, or a dead connection would read as one that answered.
            var (ledger, _) = NewLedger();
            Assert.Equal(0, ledger.ReachableReports);

            ledger.ReportTransportFailure();
            ledger.ReportNetworkDown();
            Assert.Equal(0, ledger.ReachableReports);

            ledger.ReportReachable();
            ledger.ReportReachable();   // already Online: no new state, still an answer
            Assert.Equal(2, ledger.ReachableReports);

            for (int i = 0; i < OfflineThreshold; i++) ledger.ReportTransportFailure();
            Assert.Equal(2, ledger.ReachableReports);
        }

        [Fact]
        public async Task ReachableReports_LosesNoAnswerUnderConcurrency()
        {
            var ledger = new ConnectivityLedger();
            var tasks = new List<Task>();
            for (int i = 0; i < 8; i++)
                tasks.Add(Task.Run(() => { for (int j = 0; j < 2000; j++) ledger.ReportReachable(); }));

            await Task.WhenAll(tasks);

            Assert.Equal(16000, ledger.ReachableReports);
        }
    }
}
