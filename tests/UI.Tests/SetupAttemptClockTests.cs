using System;
using System.Diagnostics;
using System.Threading;
using mbiXaddin.Core.Setup;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// The watchdog's two intervals, on a monotonic clock (merge gate on #79, must fix: the coordinator timed
    /// both with DateTime.UtcNow, and the review profile's section 2 says an elapsed interval is measured with
    /// Stopwatch, never a wall clock — the project shipped that defect three times before).
    ///
    /// <para>
    /// The clock here is a counter the test moves. Every interval below is the counter's, so nothing in
    /// <see cref="SetupAttemptClock"/> can be reading the wall clock: a time sync or a DST change has nothing to
    /// stretch or shrink. The coordinator feeds it Stopwatch timestamps (FirstRunSetupWiringGuardTests holds that).
    /// </para>
    ///
    /// <para>
    /// The counter runs at HPET's rate, neither 1000 a second (a millisecond) nor 10^7 (a TimeSpan tick): at either
    /// of those a clock that ignored the rate it was given gave the same answers, so the conversion the clock exists
    /// to do went untested (merge gate on #108, T1).
    /// </para>
    /// </summary>
    public class SetupAttemptClockTests
    {
        private const long PerSecond = 14_318_180;
        private long _now = 7_000_000;   // an arbitrary origin: only differences matter

        private SetupAttemptClock Clock() => new SetupAttemptClock(() => _now, PerSecond);
        private void Wait(double seconds) => _now += (long)((decimal)seconds * PerSecond);   // exact for tenths
        private long Stamp() => _now;

        [Fact]
        public void A_download_that_keeps_moving_is_stopped_by_the_ceiling_alone()
        {
            var clock = Clock();
            clock.StartAttempt();
            long lastByte;

            for (int s = 1; s < 180; s++)
            {
                Wait(1);
                lastByte = Stamp();
                Assert.Equal(SetupWatchdogVerdict.KeepWaiting, clock.Verdict(lastByte, lanesStarted: true));
            }

            Wait(1);
            lastByte = Stamp();
            Assert.Equal(SetupWatchdogVerdict.TookTooLong, clock.Verdict(lastByte, lanesStarted: true));
        }

        [Fact]
        public void Thirty_seconds_after_the_last_byte_the_attempt_stops()
        {
            var clock = Clock();
            clock.StartAttempt();
            Wait(5);
            long lastByte = Stamp();

            Wait(29.9);
            Assert.Equal(SetupWatchdogVerdict.KeepWaiting, clock.Verdict(lastByte, lanesStarted: true));
            Wait(0.1);
            Assert.Equal(SetupWatchdogVerdict.NoProgress, clock.Verdict(lastByte, lanesStarted: true));
        }

        [Fact]
        public void A_finished_step_is_progress_the_byte_meter_cannot_see()
        {
            var clock = Clock();
            clock.StartAttempt();
            Wait(25);
            clock.StepProgressed();
            Wait(25);

            Assert.Equal(SetupWatchdogVerdict.KeepWaiting, clock.Verdict(lastByteTimestamp: 0, lanesStarted: true));
            Assert.Equal(TimeSpan.FromSeconds(25), clock.SinceProgress(0));
        }

        [Fact]
        public void Before_the_lanes_start_only_the_ceiling_applies()
        {
            // Licence seed, registry prime and the probe download nothing; a slow probe must not count as a stall.
            var clock = Clock();
            clock.StartAttempt();

            Wait(120);
            Assert.Equal(SetupWatchdogVerdict.KeepWaiting, clock.Verdict(0, lanesStarted: false));
            Wait(60);
            Assert.Equal(SetupWatchdogVerdict.TookTooLong, clock.Verdict(0, lanesStarted: false));
        }

        [Fact]
        public void Bytes_from_before_the_attempt_are_not_its_progress()
        {
            long earlier = Stamp();
            Wait(10);
            var clock = Clock();
            clock.StartAttempt();
            Wait(30);

            Assert.Equal(TimeSpan.FromSeconds(30), clock.SinceProgress(earlier));
            Assert.Equal(SetupWatchdogVerdict.NoProgress, clock.Verdict(earlier, lanesStarted: true));
        }

        [Fact]
        public void A_new_attempt_starts_both_intervals_again()
        {
            var clock = Clock();
            clock.StartAttempt();
            Wait(100);
            clock.StartAttempt();
            Wait(3);

            Assert.Equal(TimeSpan.FromSeconds(3), clock.SinceStart);
            Assert.Equal(TimeSpan.FromSeconds(3), clock.SinceProgress(0));
        }

        [Fact]
        public void The_intervals_come_from_the_clock_it_was_given_and_nothing_else()
        {
            // A frozen counter while real time passes: an implementation that read DateTime or Environment
            // anywhere would see the sleep. This one cannot.
            var clock = Clock();
            clock.StartAttempt();
            Thread.Sleep(50);

            Assert.Equal(TimeSpan.Zero, clock.SinceStart);
            Assert.Equal(TimeSpan.Zero, clock.SinceProgress(0));
        }

        [Fact]
        public void On_the_add_ins_own_clock_a_moment_reads_as_a_moment()
        {
            // The coordinator's source and rate. A clock that read Stopwatch ticks as milliseconds made one real
            // second ten thousand, past the ceiling, and every first run failed 'took too long' on its first tick.
            var clock = new SetupAttemptClock(Stopwatch.GetTimestamp, Stopwatch.Frequency);
            clock.StartAttempt();
            Thread.Sleep(200);

            Assert.InRange(clock.SinceStart, TimeSpan.FromMilliseconds(100), TimeSpan.FromSeconds(10));
            Assert.Equal(SetupWatchdogVerdict.KeepWaiting, clock.Verdict(lastByteTimestamp: 0, lanesStarted: true));
        }

        [Fact]
        public void A_clock_reading_behind_the_start_never_yields_a_negative_interval()
        {
            var clock = Clock();
            clock.StartAttempt();
            Wait(-5);

            Assert.Equal(TimeSpan.Zero, clock.SinceStart);
            Assert.Equal(SetupWatchdogVerdict.KeepWaiting, clock.Verdict(0, lanesStarted: true));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public void A_clock_without_a_rate_is_refused(long perSecond)
            => Assert.Throws<ArgumentOutOfRangeException>(() => new SetupAttemptClock(() => 0, perSecond));

        [Fact]
        public void A_clock_without_a_source_is_refused()
            => Assert.Throws<ArgumentNullException>(() => new SetupAttemptClock(null, PerSecond));

        // ── Which data report belongs to this attempt (merge gate on #79, must fix) ──
        //
        // It was decided by FinishedAt >= DateTime.Now at the attempt's start: two wall-clock instants, so a
        // clock step back or a DST fall-back made this attempt's own report look older than the attempt, and
        // the Data step never arrived. Identity has no clock in it.

        private sealed class Report { }

        [Fact]
        public void A_report_the_attempt_did_not_start_with_is_this_attempts()
            => Assert.True(SetupStepRules.IsFromThisAttempt(new Report(), reportAtAttemptStart: new Report()));

        [Fact]
        public void The_report_the_attempt_started_with_describes_a_run_that_is_over()
        {
            var old = new Report();
            Assert.False(SetupStepRules.IsFromThisAttempt(old, reportAtAttemptStart: old));
        }

        [Fact]
        public void No_report_yet_is_not_this_attempts()
        {
            Assert.False(SetupStepRules.IsFromThisAttempt(null, reportAtAttemptStart: null));
            Assert.False(SetupStepRules.IsFromThisAttempt(null, reportAtAttemptStart: new Report()));
        }

        [Fact]
        public void The_first_report_of_a_session_is_this_attempts()
            => Assert.True(SetupStepRules.IsFromThisAttempt(new Report(), reportAtAttemptStart: null));
    }
}
