using System;
using System.Linq;
using mbiXaddin.Core.Setup;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// The checks a failed setup runs by itself (#194 item 2; the owner's decision of 2026-12-07): a connection that comes
    /// back with no Windows network event still retries setup, without straining the machine. The coordinator applies
    /// these rules; FirstRunSetupWiringGuardTests holds that wiring.
    /// </summary>
    public class SetupRecheckTests
    {
        [Fact]
        public void The_waits_between_checks_grow_to_ten_minutes_and_stay_there()
        {
            var waits = Enumerable.Range(0, 8).Select(SetupRecheck.WaitBefore).ToArray();

            Assert.Equal(
                new[]
                {
                    TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(4),
                    TimeSpan.FromMinutes(8), TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(10)
                },
                waits);
            Assert.Equal(TimeSpan.FromMinutes(10), SetupRecheck.LongestWait);
        }

        [Fact]
        public void A_count_below_zero_waits_as_the_first_check_does()
            => Assert.Equal(SetupRecheck.WaitBefore(0), SetupRecheck.WaitBefore(-1));

        [Fact]
        public void The_first_hour_runs_nine_checks_and_each_later_hour_six()
        {
            // The figures the owner approved the design on, with each check taken as instant: a check lasts seconds.
            var at = new double[30];   // past three hours: the 30th check falls at 205.5 min
            double minutes = 0;
            for (int run = 0; run < at.Length; run++)
            {
                minutes += SetupRecheck.WaitBefore(run).TotalMinutes;
                at[run] = minutes;
            }

            Assert.Equal(9, at.Count(m => m <= 60));
            Assert.Equal(6, at.Count(m => m > 60 && m <= 120));
            Assert.Equal(6, at.Count(m => m > 120 && m <= 180));
        }

        [Fact]
        public void A_check_with_no_answer_checks_again()
        {
            Assert.Equal(SetupRecheckAction.CheckAgain, SetupRecheck.After(answered: false, anEarlierCheckFailed: false));
            Assert.Equal(SetupRecheckAction.CheckAgain, SetupRecheck.After(answered: false, anEarlierCheckFailed: true));
        }

        [Fact]
        public void An_answer_after_a_check_with_none_means_the_connection_came_back_and_setup_retries()
            => Assert.Equal(SetupRecheckAction.Retry, SetupRecheck.After(answered: true, anEarlierCheckFailed: true));

        [Fact]
        public void An_answer_at_the_first_check_stops_the_checks_because_the_connection_was_never_what_failed()
        {
            // A refused save, say: the connection works, so a retry would fail the same way, and checking again would only
            // cost the network something every ten minutes for as long as Excel stays open.
            Assert.Equal(SetupRecheckAction.Stop, SetupRecheck.After(answered: true, anEarlierCheckFailed: false));
        }
    }
}
