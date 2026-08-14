using System;
using mbiXaddin.Core.UI;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// The consecutive-click window used to exist five times, once inside each ribbon command, and every
    /// copy sat behind a VSTO RibbonButton where no test could reach it. These are its first tests.
    ///
    /// `now` is a parameter rather than a read of DateTime.Now precisely so this file can exist.
    /// </summary>
    public class ClickThrottleTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 8, 14, 12, 0, 0, DateTimeKind.Local);

        // ── The first click is always admitted ────────────────────────────────────────────────────

        [Fact]
        public void A_never_stamped_throttle_admits_the_first_click()
        {
            var t = new ClickThrottle();

            Assert.False(t.ShouldThrottle(T0, out int wait));
            Assert.Equal(0, wait);
        }

        // ── Inside the window ─────────────────────────────────────────────────────────────────────

        [Theory]
        [InlineData(0.0, 3)]     // the same instant
        [InlineData(0.5, 3)]     // 2.5s left → rounded UP
        [InlineData(1.0, 2)]
        [InlineData(2.0, 1)]
        [InlineData(2.9, 1)]     // 0.1s left must never read "0 seconds"
        public void Inside_the_window_it_throttles_and_rounds_the_wait_up(double secondsLater, int expectedWait)
        {
            var t = new ClickThrottle();
            t.Stamp(T0);

            Assert.True(t.ShouldThrottle(T0.AddSeconds(secondsLater), out int wait));
            Assert.Equal(expectedWait, wait);
        }

        [Fact]
        public void The_wait_is_never_zero_while_it_is_still_throttling()
        {
            // The message reads "Try again in {wait} second(s)". A zero would make the dialog absurd, and
            // it is reachable through rounding if the clamp is ever removed.
            var t = new ClickThrottle();
            t.Stamp(T0);

            for (double s = 0; s < 3.0; s += 0.05)
            {
                if (t.ShouldThrottle(T0.AddSeconds(s), out int wait))
                    Assert.True(wait >= 1, $"wait was {wait} at +{s}s");
            }
        }

        // ── At and past the boundary ──────────────────────────────────────────────────────────────

        [Theory]
        [InlineData(3.0)]        // exactly the window — the original read `< window`, so this passes
        [InlineData(3.001)]
        [InlineData(60.0)]
        public void At_or_past_the_window_the_click_is_admitted(double secondsLater)
        {
            var t = new ClickThrottle();
            t.Stamp(T0);

            Assert.False(t.ShouldThrottle(T0.AddSeconds(secondsLater), out int wait));
            Assert.Equal(0, wait);
        }

        // ── Stamp is separate from the check, and that is load-bearing ─────────────────────────────

        [Fact]
        public void Checking_alone_never_opens_the_window()
        {
            // IconCommand relies on exactly this: it checks, runs its busy-guard, and stamps only if the
            // work actually proceeds. If ShouldThrottle stamped as a side effect, a click it then turned
            // away would lock the next one out — the bug its comment says was fixed.
            var t = new ClickThrottle();

            Assert.False(t.ShouldThrottle(T0, out _));
            Assert.False(t.ShouldThrottle(T0, out _));
            Assert.False(t.ShouldThrottle(T0, out _));
        }

        [Fact]
        public void Stamping_again_restarts_the_window()
        {
            var t = new ClickThrottle();
            t.Stamp(T0);
            t.Stamp(T0.AddSeconds(2));

            // 2.5s after the FIRST stamp, but only 0.5s after the second.
            Assert.True(t.ShouldThrottle(T0.AddSeconds(2.5), out int wait));
            Assert.Equal(3, wait);
        }

        [Fact]
        public void Reset_admits_the_next_click()
        {
            var t = new ClickThrottle();
            t.Stamp(T0);
            Assert.True(t.ShouldThrottle(T0.AddSeconds(1), out _));

            t.Reset();
            Assert.False(t.ShouldThrottle(T0.AddSeconds(1), out _));
        }

        // ── A clock that moves backwards ───────────────────────────────────────────────────────────

        [Theory]
        [InlineData(-1)]
        [InlineData(-3600)]        // an hour back: a DST shift
        [InlineData(-86400)]
        public void A_clock_that_jumps_backwards_admits_the_click(double secondsEarlier)
        {
            // The five copies all read `since < window`, so a negative gap counted as "far too soon":
            // they derived the wait from a negative number and could refuse the button for hours. This is
            // the one deliberate behaviour change in the extraction.
            var t = new ClickThrottle();
            t.Stamp(T0);

            Assert.False(t.ShouldThrottle(T0.AddSeconds(secondsEarlier), out int wait));
            Assert.Equal(0, wait);
        }

        // ── The window itself ─────────────────────────────────────────────────────────────────────

        [Fact]
        public void The_default_window_is_the_three_seconds_all_five_buttons_used()
        {
            Assert.Equal(3.0, ClickThrottle.DefaultWindowSeconds);
            Assert.Equal(3.0, new ClickThrottle().WindowSeconds);
        }

        [Fact]
        public void A_custom_window_is_honoured()
        {
            var t = new ClickThrottle(10.0);
            t.Stamp(T0);

            Assert.Equal(10.0, t.WindowSeconds);
            Assert.True(t.ShouldThrottle(T0.AddSeconds(5), out int wait));
            Assert.Equal(5, wait);
            Assert.False(t.ShouldThrottle(T0.AddSeconds(10), out _));
        }
    }
}
