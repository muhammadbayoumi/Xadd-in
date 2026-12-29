using System;
using mbi.platform.drawing.pdf;
using System.Linq;
using mbi.platform.drawing;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using Xunit;

namespace RebarX.UI.Tests.Drawing
{
    /// <summary>The three ways a pile type's levels are written where its piles' cut-offs differ (#1739).</summary>
    public class LevelWaysTests
    {
        // A cap 1.5 m thick with the piles 75 mm into it, a 9 m cage and a toe 0.1 m under it.
        private static PileTypeSchedule Type(double second = -2.4, double?[] below = null, double diameter = 1200, double cage = 9000, double? cap = 1500) =>
            PileBottomTests.Type(below ?? new double?[] { 100, 100 }, diameter, cage, cap, new[] { -2.0, second });

        // A drawing's words in one run, whatever lines they stand on.
        private static string Words(Viewport view) => string.Join(" ", view.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>()
            .Select(l => l.Text.Replace('\n', ' ')));

        [Theory]
        [InlineData(VaryingLevels.HighestToLowest, "CAP TOP \u22120.575 TO \u22120.975", "CUT-OFF \u22122.000 TO \u22122.400", "SOFFIT \u22122.075 TO \u22122.475", "TOE \u221211.100 TO \u221211.500")]
        [InlineData(VaryingLevels.CutOffAndToe, "CAP TOP 1.425 ABOVE CUT-OFF", "CUT-OFF \u22122.000 TO \u22122.400", "SOFFIT 0.075 BELOW CUT-OFF", "TOE \u221211.100 TO \u221211.500")]
        [InlineData(VaryingLevels.FromCutOff, "CAP TOP +1.425", "CUT-OFF \u00B10.000", "SOFFIT \u22120.075", "TOE \u22129.100")]
        public void Each_way_writes_every_level_on_sheet_2(VaryingLevels way, string capTop, string cutOff, string soffit, string toe)
        {
            var sheet = PileBottomTests.Sheet(Type().WithLevels(way));
            string elevation = Words(sheet.Find("elevation")), head = Words(sheet.Find("detail-pile-head"));
            Assert.Contains(capTop, elevation);
            Assert.Contains(capTop, head);
            Assert.Contains(cutOff, head);
            Assert.Contains(soffit, elevation);
            Assert.DoesNotContain(soffit, head);
            Assert.DoesNotContain(cutOff, elevation);
            Assert.Contains(toe, elevation);
            Assert.Contains(way == VaryingLevels.HighestToLowest ? "CAGE BOTTOM −11.000 TO −11.400"
                : way == VaryingLevels.FromCutOff ? "CAGE BOTTOM −9.000" : "CAGE BOTTOM 9.000 BELOW CUT-OFF", elevation);
            Assert.Contains(toe, Words(sheet.Find("detail-pile-toe")));
        }

        /// <summary>From the cut-off, toes at two depths are a range too.</summary>
        [Fact]
        public void Two_depths_of_toe_from_the_cut_off_are_a_range() =>
            Assert.Contains("TOE \u22129.100 TO \u22129.900", Words(PileBottomTests.Sheet(Type(below: new double?[] { 100, 900 }).WithLevels(VaryingLevels.FromCutOff)).Find("elevation")));

        /// <summary>A cage's bottom above a long shaft keeps both its lines on a wide pile, where its name takes two of its own.</summary>
        [Theory]
        [InlineData(VaryingLevels.HighestToLowest, "CAGE BOTTOM \u221211.000 TO \u221212.000")]
        [InlineData(VaryingLevels.CutOffAndToe, "CAGE BOTTOM 9.000 BELOW CUT-OFF")]
        [InlineData(VaryingLevels.FromCutOff, "CAGE BOTTOM \u22129.000")]
        public void The_cage_s_bottom_keeps_both_lines_on_a_wide_pile(VaryingLevels way, string bottom)
        {
            PileTypeSchedule type = Type(-3, new double?[] { 4000, 4000 }, 1800, cap: null).WithLevels(way);
            var view = PileBottomTests.Sheet(type).Find("detail-pile-toe");
            Assert.Contains(bottom, Words(view));
            foreach (ZoneLengths lengths in Enum.GetValues(typeof(ZoneLengths))) ZoneChainsTests.Check(type, "ways " + way, lengths);
        }

        /// <summary>A toe above its cage's foot, which P-05 reports, keeps its own depth, and has no mark at the foot, where it is not (#3152).</summary>
        [Fact]
        public void A_toe_above_the_cage_s_foot_keeps_its_own_depth()
        {
            PileTypeSchedule type = Type(below: new double?[] { -500, -500 }).WithLevels(VaryingLevels.FromCutOff);
            Assert.Equal(("\u22128.500", "\u22128.500"), ElevationScene.ToeLevels(type));
            string words = Words(PileBottomTests.Sheet(type).Find("elevation"));
            Assert.DoesNotContain("TOE ", words);
            Assert.Contains("CAGE BOTTOM \u22129.000", words);
        }

        /// <summary>A cap's soffit level with the cut-off is a real level too where the cut-off is one.</summary>
        [Fact]
        public void A_level_at_the_cut_off_is_written_as_the_cut_off_is()
        {
            Assert.Equal(new[] { "\u22122.000", "TO \u22122.400" }, ElevationScene.LevelLines(Type().WithLevels(VaryingLevels.CutOffAndToe), 0));
            Assert.Equal(new[] { "\u00B10.000" }, ElevationScene.LevelLines(Type().WithLevels(VaryingLevels.FromCutOff), 0));
        }

        /// <summary>A pile with no toe takes no cut-off away: each level is still written the way chosen.</summary>
        [Theory]
        [InlineData(VaryingLevels.HighestToLowest, "CUT-OFF \u22122.000 TO \u22122.400", "SOFFIT \u22122.075 TO \u22122.475")]
        [InlineData(VaryingLevels.CutOffAndToe, "CUT-OFF \u22122.000 TO \u22122.400", "SOFFIT 0.075 BELOW CUT-OFF")]
        [InlineData(VaryingLevels.FromCutOff, "CUT-OFF \u00B10.000", "SOFFIT \u22120.075")]
        public void A_missing_toe_keeps_the_way(VaryingLevels way, string cutOff, string soffit)
        {
            string words = Words(PileBottomTests.Sheet(Type(below: new double?[] { 100, null }).WithLevels(way)).Find("elevation"));
            Assert.Contains(cutOff, Words(PileBottomTests.Sheet(Type(below: new double?[] { 100, null }).WithLevels(way)).Find("detail-pile-head")));
            Assert.Contains(soffit, words);
            Assert.Contains(way == VaryingLevels.HighestToLowest ? "CAGE BOTTOM −11.000 TO −11.400"
                : way == VaryingLevels.FromCutOff ? "CAGE BOTTOM −9.000" : "CAGE BOTTOM 9.000 BELOW CUT-OFF", words);
            Assert.DoesNotContain("TOE \u2212", words);
        }

        /// <summary>One cut-off is written as a level whatever Settings says, and a missing cut-off leaves the depths as they were.</summary>
        [Theory]
        [InlineData(VaryingLevels.HighestToLowest)]
        [InlineData(VaryingLevels.CutOffAndToe)]
        [InlineData(VaryingLevels.FromCutOff)]
        public void The_way_changes_only_piles_whose_cut_offs_differ(VaryingLevels way)
        {
            var one = PileBottomTests.Sheet(Type(-2.0).WithLevels(way));
            string shared = Words(one.Find("elevation"));
            Assert.Contains("TOE \u221211.100", shared);
            Assert.Contains("TOE \u221211.100", Words(one.Find("detail-pile-toe")));
            Assert.Contains("CAP TOP −0.575", shared);
            Assert.Contains("CUT-OFF −2.000", Words(one.Find("detail-pile-head")));
            var noToe = Type(double.NaN, new double?[] { null, null }).WithLevels(way);
            Assert.Contains("CAGE BOTTOM 9.000", Words(PileBottomTests.Sheet(noToe).Find("elevation")));
            var noLevel = PileBottomTests.Sheet(Type(double.NaN).WithLevels(way));
            string missing = Words(noLevel.Find("elevation"));
            Assert.Contains("CUT-OFF 0.000", Words(noLevel.Find("detail-pile-head")));
            Assert.Contains("SOFFIT 0.075", missing);
        }

        /// <summary>No level meets another, a zone's words, a line or the paper's edge, in either way the zones' lengths are written (#2520).</summary>
        [Theory]
        [InlineData(700, 9000, 1500)]
        [InlineData(1200, 9000, null)]
        [InlineData(1200, 18000, 1500)]
        [InlineData(1800, 12000, 1000)]
        [InlineData(2500, 18000, 2000)]
        public void No_level_meets_anything(double diameter, double cage, int? cap)
        {
            foreach (VaryingLevels way in Enum.GetValues(typeof(VaryingLevels)))
            {
                PileTypeSchedule type = Type(below: new double?[] { 600, 900 }, diameter: diameter, cage: cage, cap: cap).WithLevels(way);
                foreach (ZoneLengths lengths in Enum.GetValues(typeof(ZoneLengths)))
                    ZoneChainsTests.Check(type, "ways " + way, lengths);
                // The details' own words clear one another too: a level of two lines comes down to the bars' names.
                foreach (string id in new[] { "detail-pile-head", "detail-pile-toe" })
                {
                    Viewport view = PileBottomTests.Sheet(type).Find(id);
                    var words = view.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>()
                        .Select(l => (l.Text, Box: FontMeasure.OnPaper(l, view.Transform, ZoneChainsTests.Font, fromCapitals: true))).ToArray();
                    for (int i = 0; i < words.Length; i++)
                        for (int j = 0; j < i; j++)
                        {
                            Bounds a = words[i].Box, b = words[j].Box;
                            Assert.False(Math.Min(a.MaxX, b.MaxX) - Math.Max(a.MinX, b.MinX) > 0.1 && Math.Min(a.MaxY, b.MaxY) - Math.Max(a.MinY, b.MinY) > 0.1,
                                         way + " " + id + ": " + words[i].Text + " meets " + words[j].Text);
                        }
                }
            }
        }
    }
}
