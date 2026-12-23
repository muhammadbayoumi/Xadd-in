using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using Xunit;

namespace RebarX.UI.Tests.Drawing
{
    /// <summary>DETAIL: PILE TOE on sheet 2, and the box on the elevation that names it (#1411).</summary>
    public class ToeDetailSceneTests
    {
        private static Viewport Toe(PileTypeSchedule type) => PileBottomTests.Sheet(type).Find(RebarXSheet2.ToeDetailSlot);

        private static IEnumerable<Primitive> All(Viewport view) => view.Scene.Layers.SelectMany(l => l.Primitives);

        private static double PaperY(Viewport view, double depth) => view.Transform.ToPaper(new Point2(0, -depth / 1000)).Y;

        private static string[] Labels(Viewport view) => All(view).OfType<Label>().Select(l => l.Text).ToArray();

        private static string[] Lengths(Viewport view) => All(view).OfType<Dimension>().Select(d => d.Text).OrderBy(t => t, StringComparer.Ordinal).ToArray();

        // The concrete's outlines on paper.
        private static Point2[][] Concrete(Viewport view) => view.Scene.Layers.Single(l => l.Id == "toe.concrete").Primitives.OfType<Polygon>()
            .Select(p => p.Outer.Select(view.Transform.ToPaper).ToArray()).ToArray();

        [Fact]
        public void TheToe_IsDrawnTrue_WithItsLevels_ItsCovers_AndItsBars()
        {
            Viewport view = Toe(PileBottomTests.Type(new double?[] { 100 }));

            // At 1:20: the pile 60 mm across, and its toe 100 mm of bottom cover, 5 mm of paper, under the cage.
            Point2[] pile = Assert.Single(Concrete(view));
            Assert.Equal(60, pile.Max(p => p.X) - pile.Min(p => p.X), 6);
            Assert.Equal(5, PaperY(view, 9000) - pile.Min(p => p.Y), 6);
            Assert.Contains("DETAIL: PILE TOE   1:20", Labels(view));
            Assert.Contains("CAGE BOTTOM \u221211.000", Labels(view));
            Assert.Contains("TOE \u221211.100", Labels(view));
            // The bottom cover, one pitch, and the side cover, from the pile's face to the spiral.
            Assert.Equal(new[] { "100", "150", "75" }, Lengths(view));
            Dimension side = All(view).OfType<Dimension>().Single(d => d.Text == "75");
            Assert.Equal(-0.6, side.From.X, 9);
            Assert.Equal(-0.525, side.To.X, 9);
            Dimension pitch = All(view).OfType<Dimension>().Single(d => d.Text == "150");
            Assert.Equal(0.15, pitch.From.Y - pitch.To.Y, 9);

            // Its bars, its spiral and its rings by their marks, as the elevation names them, and none under the cage's bottom.
            foreach (string words in new[] { "12 H25", "H12 @150", "H20 @2000" })
                Assert.Single(Labels(view), t => t.Contains(words));
            Polyline[] steel = view.Scene.Layers.Where(l => l.Id != "toe.concrete" && l.Id != "toe.texts").SelectMany(l => l.Primitives).OfType<Polyline>().ToArray();
            Assert.Equal(-9, steel.SelectMany(p => p.Points).Min(p => p.Y), 9);
            Assert.All(new[] { "toe.spiral", "toe.ring", "toe.bar.25" }, id => Assert.Contains(view.Scene.Layers, l => l.Id == id));
        }

        [Theory]
        [InlineData(300.0, 15, "300", "TOE \u221211.300")]
        [InlineData(499.0, 24.95, "499", "TOE \u221211.499")]
        [InlineData(50.0, 2.5, "50", "TOE \u221211.050")]
        [InlineData(null, 5, "100", null)]          // its levels not known: the bottom cover, and no level of the toe
        [InlineData(0.0, 0, null, null)]
        [InlineData(-500.0, 0, null, null)]
        public void AShortShaft_IsDrawnAtItsOwnLength(double? below, double paper, string length, string toe)
        {
            Viewport view = Toe(PileBottomTests.Type(new[] { below }));
            Point2[] pile = Assert.Single(Concrete(view));
            Assert.Equal(paper, PaperY(view, 9000) - pile.Min(p => p.Y), 6);
            Assert.Equal(new[] { length, "150", "75" }.Where(t => t != null).OrderBy(t => t, StringComparer.Ordinal), Lengths(view));
            Assert.Equal(toe, Labels(view).SingleOrDefault(t => t.StartsWith("TOE", StringComparison.Ordinal)));
        }

        [Fact]
        public void ALongShaft_IsBroken_AndRangesRunFromTheHighestToe()
        {
            Viewport one = Toe(PileBottomTests.Type(new double?[] { 4000 })), range = Toe(PileBottomTests.Type(new double?[] { 4000, 5500 }));
            Assert.Equal(2, Concrete(one).Length);
            Assert.Contains("UNREINFORCED 4000", Lengths(one));
            Assert.Contains("TOE \u221215.000", Labels(one));
            Assert.Contains("UNREINFORCED 4000 TO 5500", Lengths(range));
            Assert.Contains("TOE \u221215.000\nTO \u221216.500", Labels(range));
            Assert.Contains("100 TO 480", Lengths(Toe(PileBottomTests.Type(new double?[] { 100, 480 }))));
            // Different cut-offs have no one level of the cage's bottom.
            string[] apart = Labels(Toe(PileBottomTests.Type(new double?[] { 100, 100 }, cutOffs: new[] { -2.0, -3.0 })));
            Assert.DoesNotContain(apart, t => t.StartsWith("CAGE BOTTOM", StringComparison.Ordinal));
            Assert.Contains("TOE \u221211.100\nTO \u221212.100", apart);
        }

        [Fact]
        public void ABarThatStopsInsideTheDetail_EndsWhereTheCoreEndsIt_AndIsNamed()
        {
            Viewport view = Toe(PileBottomTests.Type(new double?[] { 100 }, runs: new[] { new LongitudinalZoneRow(0, "P1", 0, 8500, 24, 25), new LongitudinalZoneRow(1, "P1", 8500, 9000, 12, 25) }));
            // Twelve of the 24 bars stop at the change, half a metre over the cage's bottom.
            double[] feet = view.Scene.Layers.Single(l => l.Id == "toe.bar.25").Primitives.Cast<Polyline>().Select(p => Math.Round(p.Points.Min(q => q.Y), 6)).Distinct().OrderBy(y => y).ToArray();
            Assert.Equal(new[] { -9, -8.5 }, feet);
            Assert.Equal(2, Labels(view).Count(t => t.Contains("12 H25")));
        }

        public static IEnumerable<object[]> Sizes() => new[] { 700.0, 900, 1200, 1500, 1750, 1900, 2000, 2200, 2500, 2700 }.Select(d => new object[] { d });

        [Theory]
        [MemberData(nameof(Sizes))]
        public void TheToe_IsNeverSmallerThanTheElevation_AndItsWordsMeetNothing(double diameter)
        {
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            foreach (double?[] below in new[] { new double?[] { 100 }, new double?[] { 100, 480 }, new double?[] { 4000, 15500 }, new double?[] { null } })
            {
                PileTypeSchedule type = PileBottomTests.Type(below, diameter);
                Viewport view = Toe(type);
                Assert.True(view.Transform.Ratio <= RebarXSheet2.ElevationRatioOf(type) + 1e-9, "1:" + view.Transform.Ratio + " is smaller than the elevation, 1:" + RebarXSheet2.ElevationRatioOf(type));
                (string Text, double X0, double X1, double Y0, double Y1)[] texts = All(view).Select(p =>
                {
                    var d = p as Dimension;
                    return p as Label ?? (d == null ? null : new Label(d.Entity, d.TextAt.Value, d.Text, 3.5, SizeUnit.Paper, LabelAlignment.BottomCentre, 0, d.Role));
                }).Where(l => l != null).Select(l =>
                {
                    Bounds b = RebarXSheet2Tests.OnPaper(view, l, font);
                    double foot = b.MinY + Label.DescentPerEm * l.Em;
                    return (l.Text, b.MinX, b.MaxX, foot, b.MaxY - (Label.AscentPerEm - Label.CapHeightPerEm) * l.Em);
                }).ToArray();
                Point2[][] pile = Concrete(view);
                double left = pile.SelectMany(p => p).Min(p => p.X), right = pile.SelectMany(p => p).Max(p => p.X);
                for (int i = 0; i < texts.Length; i++)
                {
                    var a = texts[i];
                    Assert.True(a.X0 >= view.Paper.MinX - 0.01 && a.X1 <= view.Paper.MaxX + 0.01 && a.Y0 >= view.Paper.MinY - 0.01 && a.Y1 <= view.Paper.MaxY + 0.01, a.Text + " passes the detail's box.");
                    if (!a.Text.StartsWith("DETAIL", StringComparison.Ordinal)) Assert.True(a.X1 < left || a.X0 > right, a.Text + " stands on the pile.");
                    for (int k = i + 1; k < texts.Length; k++)
                        Assert.False(a.X0 < texts[k].X1 && texts[k].X0 < a.X1 && a.Y0 < texts[k].Y1 && texts[k].Y0 < a.Y1, a.Text + " meets " + texts[k].Text + " at " + diameter);
                }
            }
        }

        [Fact]
        public void TheToe_KeepsItsScale_WhereThreeRunsOfBarsLeaveItNoFreeRoom()
        {
            // The elevation is 1:22.7, 2,000 mm on 88 mm of paper, so the detail is 1:20 in the slot's own 170.12 mm.
            LongitudinalZoneRow[] runs = new[] { 18, 12, 6 }.Select((count, i) => new LongitudinalZoneRow(i, "P1", i * 3000, (i + 1) * 3000, count, 25)).ToArray();
            Viewport view = Toe(PileBottomTests.Type(new double?[] { 100 }, 2000, runs: runs));
            Assert.Equal(170.12, view.Paper.Width, 6);
            Assert.Equal(20, view.Transform.Ratio);
            Assert.Contains("CAGE BOTTOM\n\u221211.000", Labels(view));
        }

        [Theory]
        [InlineData(700.0)]
        [InlineData(1200.0)]
        [InlineData(2500.0)]
        public void TheElevation_BoxesWhatTheDetailDraws_AndNamesIt(double diameter)
        {
            foreach (double below in new[] { 100.0, 4000 })
            {
                Viewport elevation = PileBottomTests.Sheet(PileBottomTests.Type(new double?[] { below }, diameter)).Find(RebarXSheet2.ElevationId),
                         toe = Toe(PileBottomTests.Type(new double?[] { below }, diameter));
                Layer layer = elevation.Scene.Layers.Single(l => l.Id == "detail-box.toe");
                Polyline box = layer.Primitives.OfType<Polyline>().Single(p => p.Closed);
                Assert.Equal("DETAIL: PILE TOE", Assert.Single(layer.Primitives.OfType<Label>()).Text);
                // The box starts at the depth the detail's break stands at, and goes round the pile and its toe.
                Assert.Equal(Concrete(toe).SelectMany(p => p).Max(p => p.Y), toe.Transform.ToPaper(new Point2(0, box.Points.Max(p => p.Y))).Y, 6);
                Point2[] pile = elevation.Scene.Layers.Single(l => l.Id == "concrete").Primitives.OfType<Polygon>().SelectMany(p => p.Outer).ToArray();
                Assert.True(box.Points.Min(p => p.Y) < pile.Min(p => p.Y) && box.Points.Min(p => p.X) < -diameter / 2000 && box.Points.Max(p => p.X) > diameter / 2000);
            }
        }
    }
}
