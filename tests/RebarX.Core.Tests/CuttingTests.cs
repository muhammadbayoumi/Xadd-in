using System;
using mbi.rebarx.core;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>The cutting rules alone (<see cref="BarCutting"/>), at their edges.</summary>
    public class CuttingTests
    {
        [Theory]
        [InlineData(11500.0, 1500.0, 1, 11500)]          // shorter than a stock bar: one bar
        [InlineData(12000.0, 1500.0, 1, 12000)]          // exactly a stock bar: one bar
        [InlineData(12000.0000001, 1500.0, 1, 12000)]    // within the tolerance of a stock bar
        [InlineData(18000.0, 1500.0, 2, 7500)]           // the study's P1 full-length bars
        [InlineData(22500.0, 1500.0, 2, 12000)]          // two stock bars and one lap, exactly
        [InlineData(22500.5, 1500.0, 3, 1501)]           // half a mm more needs a third bar
        [InlineData(30000.0, 1600.0, 3, 9200)]           // three bars
        public void A_run_takes_as_few_lapped_stock_bars_as_cover_it(double run, double lap, int bars, int last)
        {
            BarRun cut = BarCutting.Cut(run, 12000, lap);

            Assert.Equal(bars, cut.Bars);
            Assert.Equal(bars - 1, cut.FullBars);
            Assert.Equal(last, cut.LastLength);
        }

        [Theory]
        [InlineData(7500.0, 7500)]
        [InlineData(7500.0000001, 7500)]
        [InlineData(7500.01, 7501)]
        [InlineData(7499.2, 7500)]
        public void A_length_is_rounded_up_to_a_whole_mm(double length, int rounded)
        {
            Assert.Equal(rounded, BarCutting.RoundUp(length));
        }

        [Fact]
        public void A_bar_weighs_its_diameter_squared_over_162_kg_a_metre()
        {
            Assert.Equal(144.0 / 162.0, BarCutting.KgPerMetre(12), 15);
            Assert.Equal(625.0 / 162.0, BarCutting.KgPerMetre(25), 15);
        }

        [Fact]
        public void A_helix_turn_is_exact_and_longer_than_its_circle()
        {
            double turn = BarCutting.HelixTurn(1038, 150);

            Assert.Equal(Math.Sqrt(Math.PI * 1038 * Math.PI * 1038 + 150 * 150), turn, 9);
            Assert.True(turn > Math.PI * 1038);
            Assert.Equal(Math.PI * 1038, BarCutting.HelixTurn(1038, 0), 9);
        }
    }
}
