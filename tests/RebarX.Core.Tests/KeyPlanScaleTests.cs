using System;
using mbi.rebarx.core;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>
    /// The key plan's scale (#736, "settled by sources"): the largest of ISO 5455:1979's reductions, 1:1, 1:2 and 1:5 times a
    /// power of ten, up to 1:50000, at which the piles' outline fits the room, as the drawn page's builder takes it
    /// (docs/rebarx/pages/2026-12-17-drawing-sheet-pile-key/build.py, ISO_5455).
    /// </summary>
    public sealed class KeyPlanScaleTests
    {
        [Theory]
        [InlineData(18000, 10800, 200, 120, 100)]      // 180 x 108 mm at 1:100; 360 mm at 1:50 is too wide
        [InlineData(20000, 1000, 200, 120, 100)]       // exactly the room's width at 1:100
        [InlineData(20001, 1000, 200, 120, 200)]       // a mm wider takes the next reduction
        [InlineData(1000, 24001, 200, 120, 500)]       // the height decides: 120.005 mm at 1:200
        [InlineData(150, 100, 200, 120, 1)]            // a plan that fits at full size is drawn at 1:1
        [InlineData(0, 0, 200, 120, 1)]
        [InlineData(10000000, 100, 200, 120, 50000)]   // the last of the series
        public void The_scale_is_the_largest_of_the_series_that_fits(double width, double height, double roomWidth,
                                                                       double roomHeight, int expected)
        {
            Assert.Equal(expected, KeyPlanScale.Largest(width, height, roomWidth, roomHeight));
        }

        [Fact]
        public void A_plan_that_fits_at_no_scale_of_the_series_has_none()
        {
            Assert.Null(KeyPlanScale.Largest(10000001, 100, 200, 120));
        }

        [Theory]
        [InlineData(-1, 0, 200, 120)]
        [InlineData(0, double.NaN, 200, 120)]
        [InlineData(0, 0, 0, 120)]
        [InlineData(0, 0, 200, double.PositiveInfinity)]
        public void A_size_that_is_no_size_is_the_callers_mistake(double width, double height, double roomWidth, double roomHeight)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => KeyPlanScale.Largest(width, height, roomWidth, roomHeight));
        }

        [Fact]
        public void The_series_runs_from_1_to_50000_in_steps_of_1_2_and_5()
        {
            Assert.Equal(new[] { 1, 2, 5, 10, 20, 50, 100, 200, 500, 1000, 2000, 5000, 10000, 20000, 50000 }, KeyPlanScale.Series);
        }
    }
}
