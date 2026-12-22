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
            BarRun cut = BarCutting.Cut(run, 12000, lap, 1);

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
            foreach (int step in new[] { 1, 25 })
            foreach (double lap in new[] { 0.0, 1000.0, 1500.0 })
            {
                foreach (int n in new[] { 1, 2, 3, 5, 17 })
                {
                    foreach (double past in pasts)
                    {
                        double run = lap + n * (stock - lap) + past;
                        BarRun cut = BarCutting.Cut(run, stock, lap, step);
                        if (cut.LastLength > stock || (cut.Bars > 1 && cut.LastLength < lap))
                        {
                            wrong.Add(run.ToString("R", CultureInfo.InvariantCulture) + " with a lap of " + lap + " at " + step + " mm: "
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
            Assert.Equal(rounded, BarCutting.RoundUp(length, 1));
        }

        [Theory]
        [InlineData(1248.3, 1250)]          // P1-05 (#670): 1249 at the whole mm
        [InlineData(4218.2, 4225)]          // P1-07: 4219
        [InlineData(4203.4, 4225)]          // P1-08: 4204
        [InlineData(1250.0, 1250)]          // a multiple stays
        [InlineData(1250.0000001, 1250)]    // within the tolerance of a multiple
        [InlineData(1250.000002, 1275)]     // just past it
        [InlineData(1250.5, 1275)]
        [InlineData(12000.0, 12000)]
        [InlineData(0.4, 25)]
        public void A_length_is_rounded_up_to_a_multiple_of_25_mm(double length, int rounded)
        {
            Assert.Equal(rounded, BarCutting.RoundUp(length, 25));
        }

        [Theory]
        [InlineData(10180.0, 25, 10175)]        // bundle-count-drop-25-mm: the second bar's first bar, 12,000 less 1,820
        [InlineData(11090.0, 25, 11075)]
        [InlineData(1250.0, 25, 1250)]          // a multiple stays
        [InlineData(1249.9999999, 25, 1250)]    // within the tolerance of a multiple
        [InlineData(1249.99, 25, 1225)]         // just under it
        [InlineData(7500.9, 1, 7500)]
        [InlineData(7499.9999999, 1, 7500)]
        public void A_length_is_rounded_down_to_the_step(double length, int step, int rounded)
        {
            Assert.Equal(rounded, BarCutting.RoundDown(length, step));     // a bundle's staggered first bar (#1501)
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-25)]
        public void A_step_under_1_mm_is_refused(int step)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => BarCutting.RoundUp(1000, step));
            Assert.Throws<ArgumentOutOfRangeException>(() => BarCutting.RoundDown(1000, step));
            Assert.Throws<ArgumentOutOfRangeException>(() => BarCutting.Cut(1000, 12000, 1500, step));
        }

        [Fact]
        public void The_step_takes_no_bar_away_nor_adds_one_and_rounds_only_the_last_bar()
        {
            // BS 8666:2000 7.1 rounds the length on the schedule; the bars a run needs are cut at the whole mm (#670). A stock
            // that is not a multiple of 25 (11990) tells a count at the whole mm from one at the step, just past where a run
            // needs one more bar (#696's tests SHOULD-1).
            double[] pasts = { 0, 1e-7, 5e-7, 1e-6, 1.5e-6, 2e-6, 5e-6, 1e-5, 1e-4, 0.5 };
            var wrong = new List<string>();
            foreach (double stock in new[] { 12000.0, 11990.0 })
            foreach (double lap in new[] { 0.0, 1000.0, 1500.0 })
            {
                var runs = new List<double>();
                for (double run = 500; run < 40000; run += 137.3)
                    runs.Add(run);
                foreach (int n in new[] { 1, 2, 3, 5, 17 })
                    runs.AddRange(pasts.Select(past => lap + n * (stock - lap) + past));
                foreach (double run in runs)
                {
                    BarRun mm = BarCutting.Cut(run, stock, lap, 1);
                    BarRun step = BarCutting.Cut(run, stock, lap, 25);
                    if (step.Bars != mm.Bars || step.LastLength != BarCutting.RoundUp(mm.LastLength, 25))
                        wrong.Add(run.ToString("R", CultureInfo.InvariantCulture) + " from " + stock + " with a lap of " + lap);
                }
            }

            Assert.True(wrong.Count == 0, wrong.Count + " runs differ: " + string.Join("; ", wrong.Take(5)));
        }

        [Theory]
        [InlineData(976.0, 975)]            // a ring's A (#1556, the owner's answer issuecomment-7964274316): down, inside the bars
        [InlineData(975.0, 975)]            // a multiple stays
        [InlineData(974.9999999, 975)]      // within the tolerance below a multiple
        [InlineData(974.99999, 970)]        // just past it
        [InlineData(152.0, 150)]            // a pitch
        [InlineData(4.5, 0)]
        public void A_length_is_rounded_down_to_a_multiple_of_5_mm(double length, int rounded)
        {
            Assert.Equal(rounded, BarCutting.RoundDown(length, 5));
        }

        [Theory]
        [InlineData(true, 25, 5)]       // BS 8666:2005 7.1 and Figure 1's footnote (#1556)
        [InlineData(false, 1, 0)]       // up to the whole mm alone; the dimensions as worked out
        public void The_box_gives_the_schedule_its_steps(bool roundAsCode, int length, int dimension)
        {
            var preferences = new PilePreferences(12000, 40, 60, 40, 100, roundAsCode: roundAsCode);

            Assert.Equal(roundAsCode, preferences.RoundAsCode);
            Assert.Equal(length, preferences.CutLengthStep);
            Assert.Equal(dimension, preferences.DimensionStep);
        }

        [Fact]
        public void A_new_project_rounds_as_the_code_says_and_an_unknown_reference_gives_no_step()
        {
            // The owner's answer, #1556 issuecomment-7964322326: «مُعلَّمة (مُوصى به)».
            var preferences = new PilePreferences(12000, 40, 60, 40, 100);
            var unknown = new PilePreferences(12000, 40, 60, 40, 100, barShapeReference: (BarShapeReference)99);

            Assert.True(preferences.RoundAsCode);
            Assert.Equal(25, BarShapes.LengthStep(BarShapeReference.Bs8666Of2005));
            Assert.Equal(5, BarShapes.DimensionStep(BarShapeReference.Bs8666Of2005));
            Assert.Throws<ArgumentOutOfRangeException>(() => BarShapes.LengthStep((BarShapeReference)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => BarShapes.DimensionStep((BarShapeReference)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => unknown.CutLengthStep);
            Assert.Throws<ArgumentOutOfRangeException>(() => unknown.DimensionStep);
        }

        [Theory]
        [InlineData(BarShapeReference.Bs8666Of2020, BarShape.Straight, "00")]     // BS 8666:2020 Table 5, shape 00: straight, L = A
        [InlineData(BarShapeReference.Bs8666Of2020, BarShape.Helix, "77")]        // Table 5, shape 77: a helix, A outside diameter, B pitch, C turns
        [InlineData(BarShapeReference.Bs8666Of2020, BarShape.Ring, "75")]         // Table 5, shape 75: a lapped circle, L = pi (A - d) + B + 25
        [InlineData(BarShapeReference.Bs8666Of2005, BarShape.Straight, "00")]     // BS 8666:2005 Table 3, shape 00: straight, L = A
        [InlineData(BarShapeReference.Bs8666Of2005, BarShape.Helix, "77")]        // Table 3, shape 77: a helix, A outside diameter, B pitch, C turns
        [InlineData(BarShapeReference.Bs8666Of2005, BarShape.Ring, "75")]         // Table 3, shape 75: a lapped circle, L = pi (A - d) + B
        public void Each_edition_gives_each_shape_its_code(BarShapeReference reference, BarShape shape, string code)
        {
            Assert.Equal(code, BarShapes.Code(reference, shape));
        }

        [Fact]
        public void A_new_project_takes_BS_8666_2020_and_a_project_may_name_2005_each_with_the_steel_letter_H()
        {
            // The owner's answers on #1555: «2020 هي الافتراضية للمشروع الجديد» (-7963703376), and both editions stay in the
            // settings (-7963549076). BS 8666:2005 was RebarX's first reference (#669 issuecomment-7799899845).
            var preferences = new PilePreferences(12000, 40, 60, 40, 100);

            Assert.Equal(BarShapeReference.Bs8666Of2020, preferences.BarShapeReference);
            Assert.Equal(BarShapeReference.Bs8666Of2020, default(BarShapeReference));     // which a blank cell takes
            Assert.Equal(BarShapeReference.Bs8666Of2005,
                         new PilePreferences(12000, 40, 60, 40, 100, barShapeReference: BarShapeReference.Bs8666Of2005).BarShapeReference);
            Assert.Equal("BS 8666:2020", BarShapes.Name(BarShapeReference.Bs8666Of2020));
            Assert.Equal("BS 8666:2005", BarShapes.Name(BarShapeReference.Bs8666Of2005));
            Assert.Equal("H", BarShapes.SteelLetter(BarShapeReference.Bs8666Of2020));     // 2020 Table 1: H, B500A to 12 mm, then B500B or B500C
            Assert.Equal("H", BarShapes.SteelLetter(BarShapeReference.Bs8666Of2005));     // 2005 Table 1: H, B500A, B500B or B500C
            Assert.Throws<ArgumentOutOfRangeException>(() => BarShapes.Code((BarShapeReference)2, BarShape.Straight));
            Assert.Throws<ArgumentOutOfRangeException>(() => BarShapes.Code(BarShapeReference.Bs8666Of2020, (BarShape)3));
            Assert.Throws<ArgumentOutOfRangeException>(() => BarShapes.Code(BarShapeReference.Bs8666Of2005, (BarShape)3));
            Assert.Throws<ArgumentOutOfRangeException>(() => BarShapes.SteelLetter((BarShapeReference)2));
            Assert.Throws<ArgumentOutOfRangeException>(() => BarShapes.Name((BarShapeReference)2));
        }

        [Fact]
        public void Shape_75_is_its_circle_and_its_lap_in_2005_and_25_mm_more_in_2020()
        {
            // Shape 75, A the outside diameter and B the lap: BS 8666:2005 Table 3 gives L = pi (A - d) + B, and BS 8666:2020
            // Table 5 gives L = pi (A - d) + B + 25 (#1555 -7962372655). CS-02's ring (#1513): A 976 and an H20 bar, so its
            // centre line A - d is 956; its lap is 60 x 20 = 1,200.
            Assert.Equal(Math.PI * 956 + 1200, BarShapes.RingLength(BarShapeReference.Bs8666Of2005, 956, 1200));
            Assert.Equal(Math.PI * 956 + 1200 + 25, BarShapes.RingLength(BarShapeReference.Bs8666Of2020, 956, 1200));
            Assert.Throws<ArgumentOutOfRangeException>(() => BarShapes.RingLength((BarShapeReference)2, 956, 1200));
        }

        [Theory]
        [InlineData(8, 0.395)]
        [InlineData(10, 0.617)]
        [InlineData(12, 0.888)]
        [InlineData(16, 1.578)]
        [InlineData(20, 2.466)]
        [InlineData(25, 3.853)]
        [InlineData(32, 6.313)]
        [InlineData(40, 9.865)]
        public void A_bar_weighs_the_steel_density_times_its_area_kg_a_metre(double bar, double rounded)
        {
            double exact = 7850.0 * Math.PI * (bar / 1000.0) * (bar / 1000.0) / 4.0;
            Assert.Equal(exact, BarCutting.KgPerMetre(bar), 12);
            Assert.Equal(rounded, Math.Round(BarCutting.KgPerMetre(bar), 3, MidpointRounding.AwayFromZero));
        }

        [Fact]
        public void The_steel_is_7850_kg_a_cubic_metre_and_no_longer_the_workbook_s_d_squared_over_162()
        {
            Assert.Equal(7850.0, BarCutting.SteelDensity);
            // A 16 mm bar: 1.578 kg/m, where d^2 / 162 gave 1.580.
            Assert.NotEqual(Math.Round(16.0 * 16.0 / 162.0, 3), Math.Round(BarCutting.KgPerMetre(16), 3, MidpointRounding.AwayFromZero));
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
