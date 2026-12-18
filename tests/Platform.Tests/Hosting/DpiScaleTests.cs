using System;
using mbi.platform.hosting;
using Xunit;

namespace Platform.Tests.Hosting
{
    public class DpiScaleTests
    {
        [Theory]
        [InlineData(600, 96, 600)]
        [InlineData(600, 144, 900)]
        [InlineData(45, 120, 56)]   // 56.25
        [InlineData(1, 144, 2)]     // 1.5 rounds away from zero
        [InlineData(3, 144, 5)]     // 4.5 rounds away from zero, not to the even 4
        [InlineData(3, 168, 5)]     // 5.25
        public void Logical_pixels_scale_by_dpi_over_96_rounded_half_away_from_zero(int logical, int dpi, int expected)
        {
            Assert.Equal(expected, DpiScale.ToPixels(logical, dpi));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-96)]
        public void A_dpi_of_zero_or_less_is_refused(int dpi)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => DpiScale.ToPixels(600, dpi));
        }

        // The logical width a window has room for: rounded down, so a part never takes room the window lacks (#754).
        [Theory]
        [InlineData(700, 96, 700)]
        [InlineData(1051, 144, 700)]  // 700.67: the window lacks the 701st logical pixel
        [InlineData(1052, 144, 701)]  // 701.33
        [InlineData(1227, 168, 701)]  // 701.14
        [InlineData(1226, 168, 700)]  // 700.57
        [InlineData(0, 240, 0)]
        public void Device_pixels_give_the_logical_pixels_they_hold_rounded_down(int pixels, int dpi, int expected)
        {
            Assert.Equal(expected, DpiScale.ToLogical(pixels, dpi));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-96)]
        public void ToLogical_refuses_a_dpi_of_zero_or_less(int dpi)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => DpiScale.ToLogical(600, dpi));
        }

        [Fact]
        public void ToLogical_refuses_pixels_under_0_and_holds_the_widest_width()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => DpiScale.ToLogical(-1, 96));
            Assert.Equal(int.MaxValue / 2, DpiScale.ToLogical(int.MaxValue, 192));
        }

        [Fact]
        public void The_default_dpi_is_96()
        {
            Assert.Equal(96, DpiScale.Default);
        }
    }
}
