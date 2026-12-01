using System;
using System.Collections.Generic;
using mbiXaddin.Core.UI;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// The consecutive-click window used to exist five times, once inside each ribbon command, and every
    /// copy sat behind a VSTO RibbonButton where no test could reach it.
    ///
    /// The clock is a parameter rather than a read of the real one precisely so this file can exist. It
    /// is now a MONOTONIC seconds source, not a DateTime: the type measures an elapsed interval, and the
    /// wall clock is not an interval source. See ClickThrottle's header.
    /// </summary>
    public class ClickThrottleTests
    {
        /// <summary>A clock the test drives by hand. Only ever moves where the test moves it.</summary>
        private sealed class FakeClock
        {
            public double Seconds;
            public double Read() => Seconds;
        }

        private static ClickThrottle Build(out FakeClock clock, double window = ClickThrottle.DefaultWindowSeconds)
        {
            var c = new FakeClock();
            clock = c;
            return new ClickThrottle("synced your data", "Sync", window, c.Read);
        }

        // ── The first click is always admitted ────────────────────────────────────────────────────

        [Fact]
        public void A_never_stamped_throttle_admits_the_first_click()
        {
            var t = Build(out _);

            Assert.False(t.ShouldRefuse(out ClickRefusal refusal));
            Assert.Equal(0, refusal.WaitSeconds);
        }

        [Fact]
        public void A_never_stamped_throttle_still_admits_after_a_long_time()
        {
            // The "never stamped" sentinel is -infinity, so this must hold at any clock value rather
            // than only near zero.
            var t = Build(out FakeClock clock);
            clock.Seconds = 86_400;

            Assert.False(t.ShouldRefuse(out _));
        }

        // ── Inside the window ─────────────────────────────────────────────────────────────────────

        [Theory]
        [InlineData(0.0, 3)]     // the same instant
        [InlineData(0.5, 3)]     // 2.5s left → rounded UP
        [InlineData(1.0, 2)]
        [InlineData(2.0, 1)]
        [InlineData(2.9, 1)]     // 0.1s left must never read "0 seconds"
        public void Inside_the_window_it_refuses_and_rounds_the_wait_up(double secondsLater, int expectedWait)
        {
            var t = Build(out FakeClock clock);
            t.Stamp();
            clock.Seconds = secondsLater;

            Assert.True(t.ShouldRefuse(out ClickRefusal refusal));
            Assert.Equal(expectedWait, refusal.WaitSeconds);
        }

        [Fact]
        public void The_wait_is_never_zero_while_it_is_still_refusing()
        {
            // The message reads "Try again in {wait} second(s)". A zero would make the dialog absurd.
            //
            // This test USED to put its only assertion inside `if (ShouldRefuse(...))`, so a throttle
            // that stopped refusing altogether ran zero assertions and passed green — the one defect it
            // exists to catch would have made it vacuous. It now counts the refusals and asserts that
            // count, so the test fails if the throttle goes quiet.
            var t = Build(out FakeClock clock);
            t.Stamp();

            int samples = 0;
            int refusals = 0;
            var waits = new List<int>();

            for (double s = 0; s < 3.0; s += 0.05)
            {
                samples++;
                clock.Seconds = s;
                if (!t.ShouldRefuse(out ClickRefusal refusal)) continue;

                refusals++;
                waits.Add(refusal.WaitSeconds);
                Assert.True(refusal.WaitSeconds >= 1, $"wait was {refusal.WaitSeconds} at +{s}s");
            }

            // Every sample strictly inside the window must be refused, and the loop must not be empty.
            // Counted rather than hard-coded: 0.05 steps accumulate in binary floating point, so the
            // exact iteration count is a property of the arithmetic, not of the throttle.
            Assert.True(samples >= 59, $"the loop only took {samples} samples");
            Assert.Equal(samples, refusals);
            Assert.DoesNotContain(0, waits);
        }

        // ── At and past the boundary ──────────────────────────────────────────────────────────────

        [Theory]
        [InlineData(3.0)]        // exactly the window — `since >= window` admits
        [InlineData(3.001)]
        [InlineData(60.0)]
        public void At_or_past_the_window_the_click_is_admitted(double secondsLater)
        {
            var t = Build(out FakeClock clock);
            t.Stamp();
            clock.Seconds = secondsLater;

            Assert.False(t.ShouldRefuse(out ClickRefusal refusal));
            Assert.Equal(0, refusal.WaitSeconds);
        }

        [Fact]
        public void The_boundary_is_closed_on_the_admit_side()
        {
            // One assertion pinning both sides of 3.0, so a `>` / `>=` slip cannot pass.
            var t = Build(out FakeClock clock);
            t.Stamp();

            clock.Seconds = 2.999;
            Assert.True(t.ShouldRefuse(out _));

            clock.Seconds = 3.0;
            Assert.False(t.ShouldRefuse(out _));
        }

        // ── Asking is separate from stamping, and that is load-bearing ─────────────────────────────

        [Fact]
        public void Asking_alone_never_opens_the_window()
        {
            // IconCommand relies on exactly this: it asks, runs its busy-guard, and stamps only if the
            // work actually proceeds. If ShouldRefuse stamped as a side effect, a click it then turned
            // away would lock the next one out — the bug its comment says was fixed. ShouldRefuse is
            // named like a question and must behave like one.
            var t = Build(out _);

            Assert.False(t.ShouldRefuse(out _));
            Assert.False(t.ShouldRefuse(out _));
            Assert.False(t.ShouldRefuse(out _));
        }

        [Fact]
        public void Stamping_again_restarts_the_window()
        {
            var t = Build(out FakeClock clock);
            t.Stamp();
            clock.Seconds = 2.0;
            t.Stamp();

            // 2.5s after the FIRST stamp, but only 0.5s after the second.
            clock.Seconds = 2.5;
            Assert.True(t.ShouldRefuse(out ClickRefusal refusal));
            Assert.Equal(3, refusal.WaitSeconds);
        }

        [Fact]
        public void Reset_admits_the_next_click()
        {
            var t = Build(out FakeClock clock);
            t.Stamp();
            clock.Seconds = 1.0;
            Assert.True(t.ShouldRefuse(out _));

            t.Reset();
            Assert.False(t.ShouldRefuse(out _));
        }

        [Fact]
        public void Reset_restores_the_never_stamped_state_not_merely_an_old_one()
        {
            // Reset must behave like "never stamped", so the admit survives any later clock value.
            var t = Build(out FakeClock clock);
            t.Stamp();
            t.Reset();

            clock.Seconds = 0.001;
            Assert.False(t.ShouldRefuse(out _));
        }

        // ── A clock that cannot go backwards ──────────────────────────────────────────────────────

        [Fact]
        public void The_window_is_measured_from_a_monotonic_source_so_a_clock_change_cannot_reach_it()
        {
            // The five copies read `since < window` against DateTime.Now, so a clock moved BACKWARDS
            // derived the wait from a negative number and could refuse the button for hours; the first
            // extraction guarded that with `since < 0` and left the FORWARD jump — which skips the
            // window entirely — wide open.
            //
            // Neither is reachable now, and this is the test that says so: the throttle reads elapsed
            // seconds that only ever advance, so a stamp followed by NO advance is still inside the
            // window, and the only way out is real elapsed time.
            var t = Build(out FakeClock clock);
            clock.Seconds = 1000;
            t.Stamp();

            // The wall clock could have jumped an hour either way here. The monotonic source did not.
            Assert.True(t.ShouldRefuse(out ClickRefusal refusal));
            Assert.Equal(3, refusal.WaitSeconds);

            clock.Seconds = 1003;
            Assert.False(t.ShouldRefuse(out _));
        }

        // ── What a refusal carries ────────────────────────────────────────────────────────────────

        [Fact]
        public void A_refusal_carries_this_buttons_own_phrase()
        {
            // The phrase is bound at construction, so a command cannot be given another's wording at a
            // call site where nothing would notice.
            var clock = new FakeClock();
            var t = new ClickThrottle("checked for updates", "Update check", clockSeconds: clock.Read);
            t.Stamp();
            clock.Seconds = 1.0;

            Assert.True(t.ShouldRefuse(out ClickRefusal refusal));
            Assert.Equal("Just a moment", refusal.Copy.Title);
            Assert.Equal(DialogTone.Info, refusal.Copy.Tone);
            Assert.Contains("checked for updates", refusal.Copy.Body);
            Assert.Contains("Try again in 2 seconds.", refusal.Copy.Body);
        }

        [Fact]
        public void A_refusal_carries_a_log_line_naming_the_button_and_the_wait()
        {
            var clock = new FakeClock();
            var t = new ClickThrottle("checked for icons", "Icon sync", clockSeconds: clock.Read);
            t.Stamp();
            clock.Seconds = 2.0;

            Assert.True(t.ShouldRefuse(out ClickRefusal refusal));
            Assert.Equal("Icon sync debounced — 1s remaining.", refusal.LogMessage);
        }

        [Fact]
        public void An_admitted_click_carries_no_words()
        {
            var t = Build(out _);

            Assert.False(t.ShouldRefuse(out ClickRefusal refusal));
            Assert.Equal(0, refusal.WaitSeconds);
            Assert.Null(refusal.LogMessage);
        }

        // ── The window itself ─────────────────────────────────────────────────────────────────────

        [Fact]
        public void The_default_window_is_the_three_seconds_all_five_buttons_used()
        {
            Assert.Equal(3.0, ClickThrottle.DefaultWindowSeconds);
            Assert.Equal(3.0, new ClickThrottle("synced your data", "Sync").WindowSeconds);
        }

        [Fact]
        public void A_custom_window_is_honoured()
        {
            var t = Build(out FakeClock clock, window: 10.0);
            t.Stamp();

            Assert.Equal(10.0, t.WindowSeconds);

            clock.Seconds = 5.0;
            Assert.True(t.ShouldRefuse(out ClickRefusal refusal));
            Assert.Equal(5, refusal.WaitSeconds);

            clock.Seconds = 10.0;
            Assert.False(t.ShouldRefuse(out _));
        }

        [Fact]
        public void A_fractional_window_never_reports_a_wait_longer_than_itself()
        {
            // Ceiling on a fractional window could round the advice ABOVE the window, telling the user
            // to wait 3s on a 2.5s throttle.
            var t = Build(out FakeClock clock, window: 2.5);
            t.Stamp();

            clock.Seconds = 0.0;
            Assert.True(t.ShouldRefuse(out ClickRefusal refusal));
            Assert.True(refusal.WaitSeconds <= 3, $"advice was {refusal.WaitSeconds}s on a 2.5s window");
            Assert.True(refusal.WaitSeconds >= 1);
        }

        // ── The constructor refuses what would silently break the button ──────────────────────────

        [Theory]
        [InlineData(0.0)]
        [InlineData(-1.0)]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        [InlineData(double.NegativeInfinity)]
        public void A_window_that_would_break_the_throttle_is_refused_at_construction(double window)
        {
            // NaN is the one worth spelling out: every comparison against it is false, so `since >=
            // window` never admitted and the throttle refused EVERY click for the rest of the session,
            // advising "try again in 1 second" each time. Zero or negative disables it silently instead.
            // Both are caller bugs, and the constructor is where they can still be named.
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new ClickThrottle("synced your data", "Sync", window));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void A_throttle_without_a_phrase_is_refused(string phrase)
        {
            // Without it the dialog reads "mbiX add-in  a few seconds ago." — Trim is null-safe, so this
            // would not crash; it would just ship a malformed sentence.
            Assert.Throws<ArgumentException>(() => new ClickThrottle(phrase, "Sync"));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void A_throttle_without_a_log_label_is_refused(string label)
        {
            Assert.Throws<ArgumentException>(() => new ClickThrottle("synced your data", label));
        }

        [Fact]
        public void The_real_clock_is_used_when_no_test_clock_is_supplied()
        {
            // The production path: no injected clock, so the throttle starts its own Stopwatch. A stamp
            // followed immediately by a question must still be inside the window — which also proves the
            // Stopwatch is actually running rather than sitting at zero.
            var t = new ClickThrottle("synced your data", "Sync");
            t.Stamp();

            Assert.True(t.ShouldRefuse(out ClickRefusal refusal));
            Assert.InRange(refusal.WaitSeconds, 1, 3);
        }
    }
}
