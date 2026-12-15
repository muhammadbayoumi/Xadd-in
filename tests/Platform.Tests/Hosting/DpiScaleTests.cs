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

        [Fact]
        public void The_default_dpi_is_96()
        {
            Assert.Equal(96, DpiScale.Default);
        }
    }
}
