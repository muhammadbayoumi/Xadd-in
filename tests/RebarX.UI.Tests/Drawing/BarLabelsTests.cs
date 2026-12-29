using System;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using Xunit;

namespace RebarX.UI.Tests.Drawing
{
    /// <summary>
    /// The one label form's two new uses (#1328 b3a): bars that one callout names together, and a lap's words.
    /// </summary>
    public class BarLabelsTests
    {
        [Theory]
        [InlineData(new double[] { 75, 2075, 4075, 6075, 8075, 9000 }, 2000, "2000", "925")]
        [InlineData(new double[] { 75, 1860, 3645, 5430, 7215, 9000 }, 2000, "1785", null)]
        [InlineData(new double[] { 0, 1285.714, 2571.428, 3857.142 }, 1400, "1286", null)]
        [InlineData(new double[] { 0, 1000.5 }, 2000, "1001", null)]
        [InlineData(new double[] { 3000.9, 5001.4 }, 2000.5, "2001", null)]
        [InlineData(new double[] { 0, 2000, 3999.6 }, 2000, "2000", null)]
        [InlineData(new double[] { 0, 2000, 3999.5 }, 2000, "2000", null)]
        [InlineData(new double[] { 0, 2000, 3999.4 }, 2000, "2000", "1999")]
        [InlineData(new double[] { 75, 1075.2, 2075.4, 3075.1 }, 1000.2, "1000", null)]
        [InlineData(new double[] { 75, 1076.2, 2077.4, 75 + 3 * 1001.2, 4079.1 }, 1001.2, "1001", "1001")]
        [InlineData(new double[] { 75, 1076.2, 2077.4, 75 + 3 * 1001.2, 4079.0999 }, 1001.2, "1001", "1000")]
        [InlineData(new double[] { 75, 1075.2, 2075.4, 3075.0999 }, 1000.2, "1000", "1000")]
        [InlineData(new double[] { 75, 100 }, 2000, "25", null)]
        [InlineData(new double[] { 75, 75.25 }, 2000, "0.25", null)]
        [InlineData(new double[] { 75, 2306.2, 4537.4, 6768.6, 8999.8, 9000 }, 2231.2, "2231", "0.2")]
        [InlineData(new double[] { 75 }, 1975, "1975", null)]
        [InlineData(new double[] { }, 2000, "2000", null)]
        [InlineData(new double[] { 9000, 75, 2075, 4075, 6075, 8075 }, 2000, "2000", "925")]
        public void Ring_gaps_use_the_sorted_depths_and_only_name_a_short_final_gap(double[] at, double typed, string first, string last)
        {
            var original = (double[])at.Clone();
            Assert.Equal((first, last), BarLabels.RingGaps(at, typed));
            Assert.Equal(original, at);
        }

        [Fact]
        public void Several_marks_are_named_by_their_numbers_in_the_order_given_then_the_parts_as_one_mark_s_are()
        {
            // Rev 7 names a spiral zone's two bars «05, 06 · T12 @100» (docs/rebarx/pages/2026-12-21-sheet-2-content/build.py:597).
            Assert.Equal("(05, 06) \u00B7 H12 @100", BarLabels.Of(new[] { "P1-05", "P1-06" }, "H12 @100", null));
            Assert.Equal("(06, 05) \u00B7 H12 @100", BarLabels.Of(new[] { "P1-06", "P1-05" }, "H12 @100", null));
            Assert.Equal("(07) \u00B7 10 H25 \u00B7 L = 12000", BarLabels.Of(new[] { "P1-07" }, "10 H25", 12000));
            Assert.Equal("(01, 02)", BarLabels.Of(new[] { "P1-01", "P1-02" }, null, null));

            // One mark is written as the list of that one mark is.
            Assert.Equal(BarLabels.Of(new[] { "P1-01" }, "10 H25", 12000), BarLabels.Of("P1-01", "10 H25", 12000));
            Assert.Equal("(01) \u00B7 10 H25 \u00B7 L = 12000", BarLabels.Of("P1-01", "10 H25", 12000));
        }

        [Fact]
        public void A_label_is_written_from_its_parts_its_count_and_spacing_left_out_where_not_given()
        {
            // #1546's code quality pass, SHOULD-2: the callouts and the bars beside the pile give the label's parts, and
            // BarLabels joins them, once.
            const BarShapeReference bs = BarShapeReference.Bs8666Of2005;
            Assert.Equal("(01) \u00B7 20 H25", BarLabels.Of(new[] { "P2-01" }, 20, 25, bs, null, null));
            Assert.Equal("(05, 06) \u00B7 H12 @100", BarLabels.Of(new[] { "P1-05", "P1-06" }, null, 12, bs, 100, null));
            Assert.Equal("(09) \u00B7 6 H16 @3000", BarLabels.Of(new[] { "P1-09" }, 6, 16, bs, 3000, null));
            Assert.Equal("(09) \u00B7 1 H16 @112.5", BarLabels.Of(new[] { "P1-09" }, 1, 16, bs, 112.5, null));
            Assert.Equal("(07) \u00B7 10 H25 \u00B7 L = 12000", BarLabels.Of(new[] { "P1-07" }, 10, 25, bs, null, 12000));
            Assert.Equal("marks", Assert.Throws<ArgumentException>(() => BarLabels.Of(new string[0], 10, 25, bs, null, null)).ParamName);
        }

        [Fact]
        public void Several_marks_refuse_no_list_an_empty_one_and_a_missing_mark()
        {
            Assert.Equal("marks", Assert.Throws<ArgumentNullException>(() => BarLabels.Of((string[])null, "H12 @100", null)).ParamName);
            Assert.Equal("marks", Assert.Throws<ArgumentException>(() => BarLabels.Of(new string[0], "H12 @100", null)).ParamName);
            Assert.Equal("marks", Assert.Throws<ArgumentNullException>(() => BarLabels.Of(new[] { "P1-05", null }, "H12 @100", null)).ParamName);
            Assert.Equal("mark", Assert.Throws<ArgumentNullException>(() => BarLabels.Of((string)null, "10 H25", null)).ParamName);
        }

        [Theory]
        // The main bars beside the pile wrote a lap so before #1328 b3a (MainBarsScene, s2:672-678), and the elevation's lap
        // callout writes it the same way (s2:603-605). The overlap is rounded to a whole millimetre before it is counted in bars.
        [InlineData(1500.0, 25.0, "LAP 1500 mm (60d)")]
        [InlineData(1000.4, 25.0, "LAP 1000 mm (40d)")]
        [InlineData(999.6, 25.0, "LAP 1000 mm (40d)")]
        [InlineData(1000.0, 32.0, "LAP 1000 mm (31.25d)")]
        [InlineData(1262.5, 25.0, "LAP 1263 mm (50.5d)")]       // half a mm goes up, as in the notes and the bar schedule (#1659)
        [InlineData(472.5, 10.0, "LAP 473 mm (47.25d)")]
        public void A_lap_is_its_overlap_in_whole_millimetres_and_in_its_bar_s_diameters(double overlap, double bar, string expected)
        {
            Assert.Equal(expected, BarLabels.Lap(overlap, bar));
        }

        [Theory]
        // A ring's lap (#1556, the owner's «LAP 770 mm (48Ø)», 2026-12-23): B in whole millimetres, rounded as a lap's overlap
        // is, then the lap Settings asks for, which B meets. B over the bar is not what the brackets hold.
        [InlineData(770.0, 48.0, "LAP 770 mm (48d)")]           // 48 H16s, 768, up to 5 mm
        [InlineData(580.0, 48.0, "LAP 580 mm (48d)")]           // 48 H12s, 576, up to 5 mm
        [InlineData(1187.5, 47.5, "LAP 1188 mm (47.5d)")]       // 47.5 H25s, not rounded: half a mm goes up, as Lap
        [InlineData(1188.5, 47.54, "LAP 1189 mm (47.54d)")]
        [InlineData(1262.5, 50.5, "LAP 1263 mm (50.5d)")]
        public void A_rings_lap_is_its_B_in_whole_millimetres_and_the_lap_settings_ask_for(double b, double lapInBars, string expected)
        {
            Assert.Equal(expected, BarLabels.RingLap(b, lapInBars));
        }
    }
}
