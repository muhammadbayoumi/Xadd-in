using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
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
        [InlineData(12000.000005, 1500.0, 2, 1501)]      // just past the tolerance of a stock bar: a second bar
        [InlineData(1000.0, 1500.0, 1, 1000)]            // shorter than the lap
        [InlineData(1500.0, 1500.0, 1, 1500)]            // as long as the lap
        [InlineData(18000.0, 1500.0, 2, 7500)]           // the study's P1 full-length bars
        [InlineData(22500.0, 1500.0, 2, 12000)]          // two stock bars and one lap, exactly
        [InlineData(22500.0000001, 1500.0, 2, 12000)]    // within the tolerance of two stock bars and one lap
        [InlineData(22500.000005, 1500.0, 3, 1501)]      // just past it: a third bar, not a last bar of 12001
        [InlineData(22500.5, 1500.0, 3, 1501)]           // half a mm more needs a third bar
        [InlineData(30000.0, 1600.0, 3, 9200)]           // three bars
        public void A_run_takes_as_few_lapped_stock_bars_as_cover_it(double run, double lap, int bars, int last)
        {
            BarRun cut = BarCutting.Cut(run, 12000, lap);

            Assert.Equal(bars, cut.Bars);
            Assert.Equal(bars - 1, cut.FullBars);
            Assert.Equal(last, cut.LastLength);
        }

        [Fact]
        public void No_bar_is_longer_than_a_stock_bar_just_past_where_a_run_needs_one_more()
        {
            // Past lap + n (stock - lap), the count and the last bar's length must agree to the same tolerance, at every
            // lap and count, however the division rounds (#239, the merge gate's finding A1).
            const double stock = 12000;
            double[] pasts = { 0, 1e-7, 5e-7, 1e-6, 1.5e-6, 2e-6, 5e-6, 1e-5, 1.2e-5, 1e-4, 1e-3, 0.5 };
            var wrong = new List<string>();
            foreach (double lap in new[] { 0.0, 1000.0, 1500.0 })
            {
                foreach (int n in new[] { 1, 2, 3, 5, 17 })
                {
                    foreach (double past in pasts)
                    {
                        double run = lap + n * (stock - lap) + past;
                        BarRun cut = BarCutting.Cut(run, stock, lap);
                        if (cut.LastLength > stock || (cut.Bars > 1 && cut.LastLength < lap))
                        {
                            wrong.Add(run.ToString("R", CultureInfo.InvariantCulture) + " with a lap of " + lap + ": "
                                      + cut.Bars + " bars, the last " + cut.LastLength);
                        }
                    }
                }
            }

            Assert.True(wrong.Count == 0, wrong.Count + " runs cut wrong: " + string.Join("; ", wrong.Take(5)));
        }

        [Theory]
        [InlineData(7500.0, 7500)]
        [InlineData(7500.0000001, 7500)]
        [InlineData(7500.000002, 7501)]
        [InlineData(7500.0005, 7501)]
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
        public void A_helix_is_wound_on_its_inside_diameter_plus_one_bar()
        {
            // A spiral of T12 inside a 1026 mm circle: its centre line is 1038 mm across.
            Assert.Equal(1038, BarCutting.HelixCentreDiameter(1026, 12));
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
