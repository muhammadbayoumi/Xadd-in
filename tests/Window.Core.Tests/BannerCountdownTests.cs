using System;
using mbi.window.core;
using Xunit;

namespace Window.Core.Tests
{
    /// <summary>
    /// A banner's "Close after" time (W-S6 part 5b, #961): how it counts down, how a pause keeps what is left and how
    /// the time counts on from there. It reads no clock, so each case gives the moments themselves. The time is the
    /// banner time, <see cref="WindowSettings.BannerCloseSeconds"/> seconds in milliseconds.
    /// </summary>
    public class BannerCountdownTests
    {
        [Fact]
        public void It_counts_down_from_its_duration()
        {
            long time = WindowSettings.BannerCloseSeconds * 1000L;
            var countdown = new BannerCountdown(time, 100);

            Assert.Equal(time, countdown.Left(100));
            Assert.Equal(time - 3000, countdown.Left(100 + 3000));
            Assert.False(countdown.Due(100 + time - 1));
            Assert.True(countdown.Due(100 + time));
            Assert.Equal(0, countdown.Left(100 + time * 2));
        }

        [Fact]
        public void A_pause_keeps_what_is_left()
        {
            long time = WindowSettings.BannerCloseSeconds * 1000L;
            var countdown = new BannerCountdown(time, 0);
            Assert.False(countdown.Paused);

            countdown.Pause(2000);

            Assert.True(countdown.Paused);
            Assert.Equal(time - 2000, countdown.Left(50000));
            Assert.False(countdown.Due(50000));
        }

        [Fact]
        public void A_resume_counts_on_from_what_was_left()
        {
            long time = WindowSettings.BannerCloseSeconds * 1000L;
            var countdown = new BannerCountdown(time, 0);
            countdown.Pause(2000);

            countdown.Resume(50000);

            Assert.False(countdown.Paused);
            Assert.False(countdown.Due(50000 + time - 2000 - 1));
            Assert.True(countdown.Due(50000 + time - 2000));
        }

        [Fact]
        public void Pausing_or_resuming_twice_changes_nothing()
        {
            long time = WindowSettings.BannerCloseSeconds * 1000L;
            var countdown = new BannerCountdown(time, 0);
            countdown.Pause(2000);

            // A second pause at a later moment keeps what the first did.
            countdown.Pause(9000);
            Assert.True(countdown.Paused);
            Assert.Equal(time - 2000, countdown.Left(9000));

            // A resume while the time runs does not start it again: it still counts from the first.
            countdown.Resume(50000);
            countdown.Resume(60000);
            Assert.False(countdown.Paused);
            Assert.Equal(time - 2000 - 1000, countdown.Left(51000));
            Assert.True(countdown.Due(50000 + time - 2000));
        }

        // The pointer leaves the banner and comes back: the second pause keeps what is left then, not what the first
        // pause kept.
        [Fact]
        public void A_pause_after_a_resume_keeps_what_is_left_then()
        {
            long time = WindowSettings.BannerCloseSeconds * 1000L;
            var countdown = new BannerCountdown(time, 0);
            countdown.Pause(2000);
            countdown.Resume(50000);

            countdown.Pause(52000);

            Assert.True(countdown.Paused);
            Assert.Equal(time - 2000 - 2000, countdown.Left(90000));
            Assert.False(countdown.Due(90000));
        }

        // The pointer comes over the banner after its time is over: the pause does not give the banner its time back.
        [Fact]
        public void A_pause_once_nothing_is_left_keeps_the_time_over()
        {
            long time = WindowSettings.BannerCloseSeconds * 1000L;
            var countdown = new BannerCountdown(time, 0);

            countdown.Pause(time + 500);

            Assert.True(countdown.Paused);
            Assert.Equal(0, countdown.Left(time + 500));
            Assert.True(countdown.Due(time + 500));
            countdown.Resume(time + 9000);
            Assert.True(countdown.Due(time + 9000));
            Assert.True(countdown.Due(time + 9000 + time));
        }

        [Fact]
        public void A_time_before_the_start_counts_as_none_gone()
        {
            long time = WindowSettings.BannerCloseSeconds * 1000L;
            var countdown = new BannerCountdown(time, 1000);

            Assert.Equal(time, countdown.Left(500));
        }

        // -1 to long.MaxValue is further apart than a long holds: the time gone wraps round under 0, and still counts
        // as all of it gone.
        [Fact]
        public void A_time_since_the_start_too_long_for_a_long_leaves_nothing()
        {
            var countdown = new BannerCountdown(1, -1);

            Assert.Equal(0, countdown.Left(long.MaxValue));
            Assert.True(countdown.Due(long.MaxValue));
        }

        [Theory]
        [InlineData(0L)]
        [InlineData(-1L)]
        public void A_duration_under_1_is_refused(long duration)
        {
            Assert.Equal("duration",
                Assert.Throws<ArgumentOutOfRangeException>(() => new BannerCountdown(duration, 0)).ParamName);
        }

        [Fact]
        public void A_duration_of_1_is_due_after_1()
        {
            var countdown = new BannerCountdown(1, 0);

            Assert.False(countdown.Due(0));
            Assert.True(countdown.Due(1));
        }
    }
}
