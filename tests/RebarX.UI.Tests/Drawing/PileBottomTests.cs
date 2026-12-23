using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using Xunit;
using PlatformSheet = mbi.platform.drawing.Sheet;

namespace RebarX.UI.Tests.Drawing
{
    /// <summary>The pile below its cage on sheet 2's elevation (#1523, part b).</summary>
    public class PileBottomTests
    {
        private const double CutOff = -2.0;

        // One type of a 1,200 mm pile and a 9 m cage, or the size given, its bottom cover 100 mm; each pile's shaft below the cage, mm.
        internal static PileTypeSchedule Type(double?[] below, double diameter = 1200, double cage = 9000, double? cap = null, double[] cutOffs = null, double bottomCover = 100,
                                              LongitudinalZoneRow[] runs = null)
        {
            var project = new PileProject(
                new PilePreferences(12000, 60, 60, 30, 100, cover: 75, projection: 40, embedment: 75, bottomCover: bottomCover),
                new[] { new PileTypeRow(0, "P1", diameter, 75, cage, below.Length) },
                runs ?? new[] { new LongitudinalZoneRow(0, "P1", 0, cage, 12, 25) }, new[] { new SpiralZoneRow(0, "P1", 0, cage, 12, 150) },
                new[] { new RingZoneRow(0, "P1", 0, cage, 20, 2000) },
                below.Select((b, i) =>
                {
                    double top = cutOffs == null ? CutOff : cutOffs[i];
                    return new PileRow(i, "P-" + i, "P1", 1000 + 4 * i, 2000, top, b.HasValue ? top - (cage + b.Value) / 1000 : (double?)null, cap: cap.HasValue ? "PC1" : null);
                }).ToArray(),
                cap.HasValue ? new[] { new PileCapRow(0, "PC1", cap.Value) } : null);
            return PileSchedule.Build(project).Types.Single();
        }

        private static Viewport Elevation(PileTypeSchedule type) => Sheet(type).Find(RebarXSheet2.ElevationId);

        internal static PlatformSheet Sheet(PileTypeSchedule type)
            => RebarXSheet2.Of(type, new TitleBlock("[Legal owner]", "[Project]", "[Client]", "[AB]", "[CD]", "[EF]", TitleBlock.DefaultStatus, "PRJ-RX", null),
                               new[] { "NOTE" }, Array.Empty<Party>(), Array.Empty<Revision>(), Array.Empty<Reference>(), null, 3, "v1");

        private static IEnumerable<Primitive> All(Viewport view) => view.Scene.Layers.SelectMany(l => l.Primitives);

        private static Polygon[] Concrete(Viewport view) => view.Scene.Layers.Single(l => l.Id == "concrete").Primitives.Cast<Polygon>().ToArray();

        // The words that tell of the bottom, in the drawing's order.
        private static string[] Words(Viewport view) => All(view).Select(p => (p as Label)?.Text ?? (p as Dimension)?.Text)
            .Where(t => t != null && new[] { "TOE ", "TO ", "CAGE BOTTOM", "BOTTOM COVER", "UNREINFORCED" }.Any(w => t.StartsWith(w, StringComparison.Ordinal))).OrderBy(t => t, StringComparer.Ordinal).ToArray();

        private static double Lowest(IEnumerable<Point2> points) => points.Min(p => p.Y);

        [Theory]
        [InlineData(100.0, -9.1, "BOTTOM COVER 100|TOE \u221211.100")]
        [InlineData(101.0, -9.101, "TOE \u221211.101|UNREINFORCED 101")]
        [InlineData(499.0, -9.499, "TOE \u221211.499|UNREINFORCED 499")]
        // Nearer the toe than the cover (P-05): drawn as typed, and no cover written that is not there.
        [InlineData(50.0, -9.05, "TOE \u221211.050")]
        [InlineData(0.0, -9.0, "")]
        [InlineData(-500.0, -9.0, "")]
        // The levels not known: the type's bottom cover, and no level of the toe.
        [InlineData(null, -9.1, "BOTTOM COVER 100")]
        public void AShortShaft_IsDrawnUnderTheCage_AtItsOwnLength(double? below, double toe, string words)
        {
            Viewport view = Elevation(Type(new[] { below }));
            Polygon pile = Assert.Single(Concrete(view));
            Assert.Equal(toe, Lowest(pile.Outer), 9);
            Assert.Equal(words, string.Join("|", Words(view)));
            AssertNoBarUnderTheCage(view, 9000);
            // The toe stands where the cage's foot stood, whatever is under the cage: 554 mm under the frame's top.
            Assert.Equal(RebarXSheet2.Inside.MaxY - 554, view.Transform.ToPaper(new Point2(0, toe)).Y, 6);
        }

        [Fact]
        public void ALongShaft_IsBroken_WithItsLevelsAndItsLength()
        {
            PileTypeSchedule type = Type(new double?[] { 4000 });
            Viewport view = Elevation(type), deeper = Elevation(Type(new double?[] { 21000 }));
            Assert.Equal(new[] { "CAGE BOTTOM", "TOE \u221215.000", "UNREINFORCED 4000" }, Words(view));
            Assert.Equal(new[] { "CAGE BOTTOM", "TOE \u221232.000", "UNREINFORCED" }, Words(deeper));
            Assert.Single(All(deeper).OfType<Dimension>(), d => d.Text == "21000");
            Assert.Single(All(view).OfType<Label>(), l => l.Text == "\u221211.000");      // the cage's level on its second line: the pile is wide
            Assert.Contains("CAGE BOTTOM \u22128.000", Words(Elevation(Type(new double?[] { 4000 }, 600, 6000))));
            AssertNoBarUnderTheCage(view, 9000);

            // 44 mm of paper under the cage, whatever the length, in two pieces 3 mm apart.
            Polygon[] pieces = Concrete(view);
            Assert.Equal(2, pieces.Length);
            double Paper(double y) => view.Transform.ToPaper(new Point2(0, y)).Y;
            Assert.Equal(44, Paper(-9) - Paper(Lowest(pieces[1].Outer)), 6);
            double half = pieces[0].Outer.Max(p => p.X);
            Assert.Equal(3, Paper(Lowest(pieces[0].Outer.Where(p => p.X == half))) - Paper(pieces[1].Outer.Where(p => p.X == half).Max(p => p.Y)), 6);
            Assert.Equal(pieces.SelectMany(p => p.Outer).Select(p => p.Y), Concrete(deeper).SelectMany(p => p.Outer).Select(p => p.Y));
            Assert.Equal((524 - 44) / (1 + 1425.0 / 9000), RebarXSheet2.CageHeight(type), 6);
            Label name = All(view).OfType<Label>().Single(l => l.Text.StartsWith("ELEVATION ", StringComparison.Ordinal));
            Assert.Equal(13, Paper(Lowest(pieces[1].Outer)) - Paper(name.Anchor.Y), 6);

            // The length is dimensioned from the cage's foot to the toe.
            Dimension length = All(view).OfType<Dimension>().Single(d => d.Text.StartsWith("UNREINFORCED", StringComparison.Ordinal));
            Assert.Equal(-9, length.From.Y, 9);
            Assert.Equal(Lowest(pieces[1].Outer), length.To.Y, 9);
        }

        [Fact]
        public void AShaftOf500_IsBroken_WhateverItsLevelsAre()
        {
            // Cut-off -4.7 and toe -11.2 leave 499.99999999999909 mm in the machine's numbers.
            Assert.Equal(2, Concrete(Elevation(Type(new double?[] { 500 }, cage: 6000, cutOffs: new[] { -4.7 }))).Length);
            Assert.Equal(2, Concrete(Elevation(Type(new double?[] { 500 }))).Length);
        }

        [Fact]
        public void TheLongestShaftDecidesTheBreak_AndTheRangesRunFromTheHighestToe()
        {
            // No room for a range beside the pile, so each takes two lines; the top one says what it is.
            Assert.Equal(new[] { "100 TO 4000", "CAGE BOTTOM", "TO \u221215.000", "TOE \u221211.100", "UNREINFORCED" },
                         All(Elevation(Type(new double?[] { 100, 4000 }, 1800))).Select(p => (p as Label)?.Text ?? (p as Dimension)?.Text)
                             .Where(t => t != null && (t.Contains("TO") || t == "UNREINFORCED") && !t.StartsWith("CAP ", StringComparison.Ordinal) && !t.StartsWith("DETAIL", StringComparison.Ordinal)).OrderBy(t => t, StringComparer.Ordinal));
            Viewport words = Elevation(Type(new double?[] { 100, 499 }));
            Assert.Single(Concrete(words));
            Assert.Contains("UNREINFORCED 100 TO 499", Words(words));
            Assert.Equal(-9.499, Lowest(Concrete(words)[0].Outer), 9);
        }

        [Fact]
        public void DifferentCutOffs_LeaveOutTheCagesLevel_AndKeepTheToesAndTheLength()
        {
            string[] words = Words(Elevation(Type(new double?[] { 4000, 4000 }, 600, cutOffs: new[] { -2.0, -3.0 })));
            Assert.Equal(new[] { "TOE \u221215.000 TO \u221216.000", "UNREINFORCED 4000" }, words);
        }

        [Fact]
        public void TheScreensElevation_EndsWithItsCage()
        {
            Scene screen = ElevationScene.Draw(Type(new double?[] { 4000 }), "v1");
            Assert.Equal(-9, Lowest(((Polygon)Assert.Single(screen.Layers.Single(l => l.Id == "concrete").Primitives)).Outer), 9);
            Assert.DoesNotContain(screen.Layers.SelectMany(l => l.Primitives).OfType<Label>(), l => l.Text.Contains("TOE") || l.Text.Contains("BOTTOM"));
        }

        [Theory]
        [InlineData(600.0, 6000.0, null)]
        [InlineData(900.0, 9000.0, null)]         // drawn narrower than the elevation's name
        [InlineData(1200.0, 9000.0, 800.0)]       // and here by its thin cap
        [InlineData(1200.0, 9000.0, 1500.0)]
        [InlineData(1200.0, 30000.0, 700.0)]      // drawn narrow, its diameter beside it at the foot
        [InlineData(1000.0, 30000.0, 1000.0)]     // its diameter under the foot
        [InlineData(2000.0, 24000.0, 3000.0)]     // drawn as wide as a pile is
        public void TheBottomsWords_MeetNoOtherText_AndStayInTheElevationsBox(double diameter, double cage, double? cap)
        {
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            foreach (double?[] below in new[] { new double?[] { 100 }, new double?[] { 300 }, new double?[] { 100, 480 }, new double?[] { 4000 }, new double?[] { 4000, 15500 }, new double?[] { null } })
            {
                Viewport view = Elevation(Type(below, diameter, cage, cap));
                (string Text, double X0, double X1, double Y0, double Y1)[] texts = All(view).Select(p =>
                {
                    var d = p as Dimension;
                    if (d != null && !d.TextAt.HasValue && d.From.Y == 0) return null;
                    return p as Label ?? (d == null ? null : new Label(d.Entity, d.TextAt ?? new Point2(0, d.From.Y + d.Offset), d.Text, 3.5, SizeUnit.Paper, LabelAlignment.BottomCentre, 0, d.Role));
                }).Where(l => l != null).Select(l =>
                {
                    Bounds b = RebarXSheet2Tests.OnPaper(view, l, font);
                    double foot = b.MinY + Label.DescentPerEm * l.Em;
                    return (l.Text, b.MinX, b.MaxX, foot, foot + l.Size);
                }).ToArray();
                double under = view.Transform.ToPaper(new Point2(0, -cage / 1000)).Y + 5;
                foreach (var a in texts.Where(t => t.Y0 < under))
                {
                    Assert.True(a.X0 >= view.Paper.MinX - 0.01 && a.X1 <= view.Paper.MaxX + 0.01, a.Text + " passes the elevation's box.");
                    foreach (var b in texts.Where(t => t.Text != a.Text))
                        Assert.False(a.X0 < b.X1 && b.X0 < a.X1 && a.Y0 < b.Y1 && b.Y0 < a.Y1, a.Text + " meets " + b.Text + " with " + string.Join(",", below) + " below.");
                }
            }
        }

        private static void AssertNoBarUnderTheCage(Viewport view, double cage)
        {
            foreach (Layer layer in view.Scene.Layers.Where(l => l.Id == "spiral" || l.Id == "ring" || l.Id.StartsWith("bar.", StringComparison.Ordinal)))
                Assert.True(Lowest(layer.Primitives.OfType<Polyline>().SelectMany(p => p.Points)) >= -cage / 1000 - 1e-9, layer.Id + " runs under the cage.");
        }
    }
}
