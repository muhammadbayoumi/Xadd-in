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

        [Fact]
        public void The_scaled_toe_title_survives_the_CAD_viewport_clip()
        {
            var sheet = PileBottomTests.Sheet(PileBottomTests.Type(new double?[] { 100 }, 2950, 18000));
            var toe = sheet.Find(RebarXSheet2.ToeDetailSlot);
            Assert.Equal(25, toe.Transform.Ratio, 6);
            var texts = mbi.cad.SheetCad.Build(sheet).Entities.OfType<ACadSharp.Entities.MText>().Select(t => t.Value);
            Assert.Contains("DETAIL: PILE HEAD   1:25", texts);
            Assert.Contains("DETAIL: PILE TOE   1:25", texts);
        }

        private static string[] Lengths(Viewport view) => All(view).OfType<Dimension>().Select(d => d.Text).OrderBy(t => t, StringComparer.Ordinal).ToArray();

        // Where a dimension starts and ends, m under the cut-off.
        private static double[] Ends(Viewport view, string words)
        {
            Dimension at = All(view).OfType<Dimension>().Single(d => d.Text == words);
            return new[] { Math.Round(at.From.Y, 6), Math.Round(at.To.Y, 6) };
        }

        private static double Lowest(Viewport view, string layer) => view.Scene.Layers.Single(l => l.Id == layer).Primitives.OfType<Polyline>().SelectMany(p => p.Points).Min(p => p.Y);

        // Three runs of bars, down to 6 at the bottom: the longest callouts, which leave the detail little free room.
        private static LongitudinalZoneRow[] Runs() => new[] { 18, 12, 6 }.Select((count, i) => new LongitudinalZoneRow(i, "P1", i * 3000, (i + 1) * 3000, count, 25)).ToArray();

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
            // The pitch on the turn next to the last at it, over the flat turns' 3 x 24 mm (#1892): 9,000 - 72 - 2 x 150 = 8,628.
            Assert.Equal(new[] { -8.628, -8.778 }, Ends(view, "150").Select(y => Math.Round(y, 6)));
            Assert.Equal(new[] { -9, -9.1 }, Ends(view, "100"));
            // Each level's mark points at its own depth.
            Assert.Equal(new[] { -9.1, -9 }, view.Scene.Layers.Single(l => l.Id == "toe.texts").Primitives.OfType<Polygon>().Select(m => Math.Round(m.Outer[0].Y, 6)).OrderBy(y => y));

            // Its bars, its spiral and its rings by their marks, as the elevation names them, and none under the cage's bottom.
            foreach (string words in new[] { "12 H25", "H12 @150", "H20 @2000" })
                Assert.Single(Labels(view), t => t.Contains(words));
            Polyline[] steel = view.Scene.Layers.Where(l => l.Id != "toe.concrete" && l.Id != "toe.texts").SelectMany(l => l.Primitives).OfType<Polyline>().ToArray();
            Assert.Equal(-9, steel.SelectMany(p => p.Points).Min(p => p.Y), 9);
            Assert.All(new[] { "toe.spiral", "toe.ring", "toe.bar.25" }, id => Assert.Equal(-9, Lowest(view, id), 6));
            Assert.Equal(-9.1, Lowest(view, "toe.concrete"), 6);
            Assert.All(view.Scene.Layers.Single(l => l.Id == "toe.bar.25").Primitives.OfType<Polyline>(), bar => Assert.Equal(25 / 20.0, bar.Stroke.Width, 6));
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
            // How low each piece of the concrete goes, m.
            double[] view(Viewport v) => v.Scene.Layers.Single(l => l.Id == "toe.concrete").Primitives.OfType<Polygon>().Select(p => p.Outer.Min(q => q.Y)).ToArray();
            Viewport one = Toe(PileBottomTests.Type(new double?[] { 4000 })), range = Toe(PileBottomTests.Type(new double?[] { 4000, 5500 }));
            Assert.Equal(2, Concrete(one).Length);
            // From the cage's bottom to the toe, the break under the cage.
            Assert.Equal(new[] { -9, Math.Round(view(one).Min(), 6) }, Ends(one, "UNREINFORCED 4000"));
            Assert.All(view(one), y => Assert.True(y < -9));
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
            // Over the change they stand as the section there places 24, those that stop and those that go on in turn round the cage.
            double[] Across(double foot) => view.Scene.Layers.Single(l => l.Id == "toe.bar.25").Primitives.Cast<Polyline>()
                .Where(p => Math.Abs(p.Points.Min(q => q.Y) - foot) < 1e-6).Select(p => p.Points[0].X / (0.525 - 0.0245)).Select(x => Math.Round(x, 1)).Distinct().OrderBy(x => x).ToArray();
            Assert.Equal(Enumerable.Range(0, 24).Where(k => k % 2 == 0).Select(k => Math.Round(Math.Sin(k * Math.PI / 12), 1)).Select(x => x + 0.0).Distinct().OrderBy(x => x), Across(-9));
            Assert.Equal(Enumerable.Range(0, 24).Where(k => k % 2 == 1).Select(k => Math.Round(Math.Sin(k * Math.PI / 12), 1)).Distinct().OrderBy(x => x), Across(-8.5));
        }

        [Fact]
        public void ABarOfTheLastZone_IsDrawnAndNamed_ThoughTheLargerOneOverItReachesTheBottomToo()
        {
            // The 25 mm bars run one lap, 60 x 25 = 1,500 mm, past the change at 8,000: to the cage's bottom, beside the 20 mm bars.
            Viewport view = Toe(PileBottomTests.Type(new double?[] { 100 }, runs: new[] { new LongitudinalZoneRow(0, "P1", 0, 8000, 12, 25), new LongitudinalZoneRow(1, "P1", 8000, 9000, 12, 20) }));
            foreach (string size in new[] { "20", "25" })
            {
                Assert.Contains(Labels(view), t => t.Contains("12 H" + size));
                Assert.Equal(-9, Lowest(view, "toe.bar." + size), 6);
            }
        }

        [Fact]
        public void ThePitch_IsTheLowestSpiralZones()
        {
            var project = new PileProject(new PilePreferences(12000, 60, 60, 30, 100, cover: 75, projection: 40, embedment: 75, bottomCover: 100),
                new[] { new PileTypeRow(0, "P1", 1200, 75, 9000, 1) }, new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 12, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 8000, 12, 100), new SpiralZoneRow(1, "P1", 8000, 9000, 12, 200) },
                new[] { new RingZoneRow(0, "P1", 0, 9000, 20, 2000) }, new[] { new PileRow(0, "A1", "P1", 0, 0, -2.0, -11.1) });
            Assert.Contains("200", Lengths(Toe(PileSchedule.Build(project).Types.Single())));
        }

        public static IEnumerable<object[]> Sizes() => new[] { 700.0, 900, 1200, 1500, 1750, 1900, 2000, 2150, 2200, 2500, 2700 }.Select(d => new object[] { d });

        [Theory]
        [MemberData(nameof(Sizes))]
        public void TheToe_IsNeverSmallerThanTheElevation_AndItsWordsMeetNothing(double diameter)
        {
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            foreach ((double?[] below, LongitudinalZoneRow[] runs, double[] cutOffs) in new[] { new double?[] { 100 }, new double?[] { 100, 150 }, new double?[] { 100, 220 }, new double?[] { 100, 300 }, new double?[] { 100, 480 },
                                                 new double?[] { 4000 }, new double?[] { 4000, 5500 }, new double?[] { null } }
                         .SelectMany(b => new[] { (b, (LongitudinalZoneRow[])null, (double[])null), (b, Runs(), null), (b, null, new[] { -2.0, -3.0 }.Take(b.Length).ToArray()) }))
            {
                if (runs != null && diameter > 2200) continue;      // sheet 2 has no room for the three sections of so wide a pile
                PileTypeSchedule type = PileBottomTests.Type(below, diameter, cutOffs: cutOffs, runs: runs);
                Viewport view = Toe(type);
                Assert.Contains("DETAIL: PILE TOE   1:" + view.Transform.Ratio, Labels(view));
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
                // The levels' lines, and the lines down beside the pile of its lengths: no text is struck through by one.
                double face = diameter / 2000;
                var lines = All(view).OfType<Polyline>().Where(l => l.Points.Count == 2 && l.Points.All(p => p.X > face - 1e-9) && Math.Abs(l.Points[0].X - face) < 1e-9 && l.Points[0].Y == l.Points[1].Y)
                                     .Select(l => (A: view.Transform.ToPaper(l.Points[0]), B: view.Transform.ToPaper(l.Points[1])))
                                     .Concat(All(view).OfType<Dimension>().Where(d => d.Offset != 0).Select(d => (A: view.Transform.ToPaper(new Point2(d.From.X + d.Offset, d.To.Y)), B: view.Transform.ToPaper(new Point2(d.From.X + d.Offset, d.From.Y))))).ToArray();
                double left = pile.SelectMany(p => p).Min(p => p.X), right = pile.SelectMany(p => p).Max(p => p.X);
                for (int i = 0; i < texts.Length; i++)
                {
                    var a = texts[i];
                    Assert.True(a.X0 >= view.Paper.MinX - 0.01 && a.X1 <= view.Paper.MaxX + 0.01 && a.Y0 >= view.Paper.MinY - 0.01 && a.Y1 <= view.Paper.MaxY + 0.01, a.Text + " passes the detail's box.");
                    if (!a.Text.StartsWith("DETAIL", StringComparison.Ordinal)) Assert.True(a.X1 < left || a.X0 > right, a.Text + " stands on the pile.");
                    Assert.All(lines, l => Assert.False(a.X0 < Math.Max(l.A.X, l.B.X) && Math.Min(l.A.X, l.B.X) < a.X1 && a.Y0 < Math.Max(l.A.Y, l.B.Y) && Math.Min(l.A.Y, l.B.Y) < a.Y1,
                                                        "A line runs through " + a.Text + " at " + diameter + " with " + string.Join(",", below) + " below."));
                    for (int k = i + 1; k < texts.Length; k++)
                        Assert.False(a.X0 < texts[k].X1 && texts[k].X0 < a.X1 && a.Y0 < texts[k].Y1 && texts[k].Y0 < a.Y1, a.Text + " meets " + texts[k].Text + " at " + diameter);
                }
            }
        }

        [Fact]
        public void TheToe_SharesTheHeadScale_WhereTheMainBarsLeaveItNoFreeRoom()
        {
            var sheet = PileBottomTests.Sheet(PileBottomTests.Type(new double?[] { 100 }, 2000, runs: new[]
            {
                new LongitudinalZoneRow(0, "P1", 0, 2500, 24, 32), new LongitudinalZoneRow(1, "P1", 2500, 3000, 24, 25), new LongitudinalZoneRow(2, "P1", 3000, 3500, 20, 25),
                new LongitudinalZoneRow(3, "P1", 3500, 6000, 16, 25), new LongitudinalZoneRow(4, "P1", 6000, 9000, 12, 25),
            }));
            Viewport view = sheet.Find(RebarXSheet2.ToeDetailSlot);
            Assert.Equal(170.12, view.Paper.Width, 6);
            Assert.Equal(25, view.Transform.Ratio);
            Assert.Equal(sheet.Find(RebarXSheet2.HeadDetailSlot).Transform.Ratio, view.Transform.Ratio);
            Assert.Contains("CAGE BOTTOM \u221211.000", Labels(view));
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
