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
                                              LongitudinalZoneRow[] runs = null, double pitch = 150)
        {
            var project = new PileProject(
                new PilePreferences(12000, 60, 60, 30, 100, cover: 75, projection: 40, embedment: 75, bottomCover: bottomCover),
                new[] { new PileTypeRow(0, "P1", diameter, 75, cage, below.Length) },
                runs ?? new[] { new LongitudinalZoneRow(0, "P1", 0, cage, 12, 25) }, new[] { new SpiralZoneRow(0, "P1", 0, cage, 12, pitch) },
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

        internal static PlatformSheet Sheet(PileTypeSchedule type, SheetSize size = null)
            => RebarXSheet2.Of(size ?? SheetSize.A1, type, new TitleBlock("[Legal owner]", "[Project]", "[Client]", "[AB]", "[CD]", "[EF]", TitleBlock.DefaultStatus, "PRJ-RX", null),
                               new[] { "NOTE" }, Array.Empty<Party>(), Array.Empty<Revision>(), Array.Empty<Reference>(), null, RebarXSheet3.SheetsOf(size ?? SheetSize.A1, type), "v1", new List<string>().AddRange);

        private static IEnumerable<Primitive> All(Viewport view) => view.Scene.Layers.SelectMany(l => l.Primitives);

        private static Polygon[] Concrete(Viewport view) => view.Scene.Layers.Single(l => l.Id == "concrete").Primitives.Cast<Polygon>().ToArray();

        // The words that tell of the bottom, in the drawing's order.
        private static string[] Words(Viewport view)
        {
            return All(view).Select(p => (p as Label)?.Text ?? (p as Dimension)?.Text)
                .Where(t => t != null).SelectMany(t => t.Split('\n'))
                .Where(t => t != null && new[] { "TOE ", "TO ", "CAGE BOTTOM", "BOTTOM COVER", "UNREINFORCED" }.Any(w => t.StartsWith(w, StringComparison.Ordinal))).OrderBy(t => t, StringComparer.Ordinal).ToArray();
        }

        [Fact]
        public void Bottom_cover_is_distinct_from_the_last_tie_distance()
        {
            var sheet = Sheet(Type(new double?[] { null }, bottomCover: 50));
            Assert.Contains(All(sheet.Find(RebarXSheet2.ToeDetailSlot)).OfType<Dimension>(), d => d.From.X == d.To.X && d.Text == "75");
            Assert.Contains("BOTTOM COVER 50", Words(sheet.Find("elevation")));
        }

        private static double Lowest(IEnumerable<Point2> points) => points.Min(p => p.Y);

        [Theory]
        [InlineData(100.0, -9.1, "TOE −11.100")]
        [InlineData(101.0, -9.101, "TOE \u221211.101|UNREINFORCED 101")]
        [InlineData(499.0, -9.499, "TOE \u221211.499|UNREINFORCED 499")]
        // Nearer the toe than the cover (P-05): drawn as typed, and no cover written that is not there.
        [InlineData(50.0, -9.05, "TOE \u221211.050")]
        [InlineData(0.0, -9.0, "TOE \u221211.000")]
        [InlineData(-500.0, -9.0, "")]
        // The levels not known: the type's bottom cover, and no level of the toe.
        [InlineData(null, -9.1, "")]
        public void AShortShaft_IsDrawnUnderTheCage_AtItsOwnLength(double? below, double toe, string words)
        {
            Viewport view = Elevation(Type(new[] { below }));
            Polygon pile = Assert.Single(Concrete(view));
            Assert.Equal(toe, Lowest(pile.Outer), 9);
            Assert.Equal(words, string.Join("|", Words(view)));
            if (below == null || below < 0) Assert.Contains("CAGE BOTTOM −11.000", ToeWords(Type(new[] { below })));
            AssertNoBarUnderTheCage(view, 9000);
            // The toe stands where the cage's foot stood, whatever is under the cage: 554 mm under the frame's top.
            Assert.Equal(RebarXSheet2.Inside(SheetSize.A1).MaxY - 554, view.Transform.ToPaper(new Point2(0, toe)).Y, 6);
        }

        // Every toe is higher than its own cage's bottom, where the drawn shaft ends: no toe's level may stand there (#3152).
        [Theory]
        [InlineData(-500.0, -500.0, 0)]
        [InlineData(-500.0, -200.0, 0)]
        // One pile reaches below its cage, and the shaft is drawn to its toe.
        [InlineData(-500.0, 300.0, 1)]
        public void Toes_above_their_cages_are_not_marked_at_the_cage_bottom_where_cut_offs_differ(double first, double second, int marks)
        {
            var type = Type(new double?[] { first, second }, cutOffs: new[] { -2.0, -3.0 });
            Assert.Null(type.CutOff);
            var words = Words(Elevation(type));
            Assert.Equal(marks, words.Count(w => w.StartsWith("TOE ", StringComparison.Ordinal)));
            Assert.Contains(words.Concat(ToeWords(type)), w => w.StartsWith("CAGE BOTTOM", StringComparison.Ordinal));
        }

        [Theory]
        [InlineData(100.0, null, 75.0, "TOE \u221211.100|UNREINFORCED 100")]
        [InlineData(75.0, null, 75.0, "TOE −11.075")]
        // One pile short of the cover: no cover is written, as it is not every pile's.
        [InlineData(50.0, 100.0, 100.0, "TO \u221211.100|TOE \u221211.050")]
        public void TheCover_IsTheTypesOwn_AndOnlyWhereEveryPileHasIt(double first, double? second, double cover, string words)
            {
                var type = Type(second.HasValue ? new[] { first, second } : new double?[] { first }, bottomCover: cover);
                var sheet = Sheet(type);
                Assert.Equal(words, string.Join("|", Words(sheet.Find(RebarXSheet2.ElevationId))));
                var vertical = All(sheet.Find(RebarXSheet2.ToeDetailSlot)).OfType<Dimension>().Where(d => d.From.X == d.To.X);
                Assert.Equal(first == cover ? 1 : 0, vertical.Count(d => d.Text == DetailParts.Length(cover)));
            }

        [Fact]
        public void AShortShaftsWords_PointAtItsMiddle_OnThePilesFace()
        {
            // 300 mm under a 9,000 mm cage: its middle is 9.150 m down, and the face of a 1,200 mm pile 0.600 m out.
            Viewport view = Elevation(Type(new double?[] { 300 }));
            Label words = All(view).OfType<Label>().Single(l => l.Text == "UNREINFORCED 300");
            Assert.Equal(-9.126025763, words.Anchor.Y, 9);
            Assert.Contains(All(view).OfType<Marker>(), m => Math.Abs(m.Point.X - 0.6) < 1e-9 && Math.Abs(m.Point.Y + 9.15) < 1e-9);
        }

        [Fact]
        public void TheLevels_HaveTheirLinesAndMarks_AndTheLengthStandsOnTheRight()
        {
            Viewport view = Elevation(Type(new double?[] { 4000 }));
            double toe = Lowest(Concrete(view).SelectMany(c => c.Outer));
            foreach (double at in new[] { toe })
            {
                // The hollow point stands on the level, in the same column as the cut-off.
                var mark = Assert.Single(All(view).OfType<Polyline>(), l => l.Closed && l.Points.Count == 3 && Math.Abs(l.Points[0].Y - at) < 1e-9);
                Assert.Equal(0.6 + 6.8 * 20 / 1000, mark.Points[0].X, 8);
                Assert.All(mark.Points.Skip(1), p => Assert.True(p.Y > at));
                Assert.Contains(All(view).OfType<Polyline>(), l => l.Points.All(p => Math.Abs(p.Y - at) < 1e-9)
                    && l.Bounds.MinX < mark.Points[0].X && l.Bounds.MaxX >= mark.Points[0].X);
            }
            Dimension length = All(view).OfType<Dimension>().Single(d => d.Text == "UNREINFORCED 4000");
            Assert.Equal(new[] { 0.6, 0.6, 0.08 }, new[] { length.From.X, length.To.X, length.Offset }.Select(v => Math.Round(v, 9)));
        }

        [Fact]
        public void TheBreak_IsAZigzag_OnBothItsEdges()
        {
            // 1.5 mm of paper up and down from each edge, the edges 3 mm apart.
            Viewport view = Elevation(Type(new double?[] { 4000 }));
            double Paper(Point2 p) => view.Transform.ToPaper(p).Y;
            Polygon[] pieces = Concrete(view);
            double[] upper = pieces[0].Outer.Where(p => p.Y < -9).Select(Paper).OrderBy(y => y).ToArray(),
                     lower = pieces[1].Outer.Where(p => p.Y > Lowest(pieces[1].Outer) + 1e-9).Select(Paper).OrderBy(y => y).ToArray();
            foreach (double[] edge in new[] { upper, lower })
            {
                double level = edge[edge.Length / 2];
                Assert.Equal(new[] { -1.5, 0, 0, 0, 0, 1.5 }, edge.Select(y => Math.Round(y - level, 6)));
            }
            Assert.Equal(3, upper[2] - lower[2], 6);
        }

        [Fact]
        public void ACageTypedInMetres_GetsNoSheet_HoweverLongTheShaftBelowIt()
        {
            // 9 for 9,000 (case 13): under a 1,500 mm cap, 1,425 mm of it over the cut-off, the cage would stand
            // (524 - 44) / (1 + 1425 / 9) = 3.0 mm tall, where its three callouts need 3 x 1.45 x 3.5 = 15.2 mm.
            PileTypeSchedule typed = Type(new double?[] { 9091 }, cage: 9, cap: 1500);
            Exception refusal = Record.Exception(() => Elevation(typed));
            Assert.True(RebarXSheet2.IsNoFit(refusal), refusal?.ToString());
            // 480 / (1 + 1425 / 46) = 15.01 mm is refused too, and 480 / (1 + 1425 / 47) = 15.33 mm is drawn.
            Assert.True(RebarXSheet2.IsNoFit(Record.Exception(() => Elevation(Type(new double?[] { 9000 }, cage: 46, cap: 1500)))));
            Elevation(Type(new double?[] { 9000 }, cage: 47, cap: 1500));
        }

        [Fact]
        public void ALongShaft_IsBroken_WithItsLevelsAndItsLength()
        {
            PileTypeSchedule type = Type(new double?[] { 4000 });
            Viewport view = Elevation(type), deeper = Elevation(Type(new double?[] { 21000 }));
            Assert.Equal(new[] { "TOE \u221215.000", "UNREINFORCED 4000" }, Words(view));
            Assert.Equal(new[] { "TOE −32.000", "UNREINFORCED" }, Words(deeper));
            Assert.Single(All(deeper).OfType<Dimension>(), d => d.Text == "21000");
            Assert.Contains("CAGE BOTTOM −11.000", ToeWords(type));
            Assert.Contains("CAGE BOTTOM −8.000", ToeWords(Type(new double?[] { 4000 }, 600, 6000)));
            AssertNoBarUnderTheCage(view, 9000);

            // 44 mm of paper under the cage, whatever the length, in two pieces 3 mm apart.
            Polygon[] pieces = Concrete(view);
            Assert.Equal(2, pieces.Length);
            double Paper(double y) => view.Transform.ToPaper(new Point2(0, y)).Y;
            Assert.Equal(44, Paper(-9) - Paper(Lowest(pieces[1].Outer)), 6);
            double half = pieces[0].Outer.Max(p => p.X);
            Assert.Equal(3, Paper(Lowest(pieces[0].Outer.Where(p => p.X == half))) - Paper(pieces[1].Outer.Where(p => p.X == half).Max(p => p.Y)), 6);
            Assert.Equal(pieces.SelectMany(p => p.Outer).Select(p => p.Y), Concrete(deeper).SelectMany(p => p.Outer).Select(p => p.Y));
            Assert.Equal((524 - 44) / (1 + 1425.0 / 9000), RebarXSheet2.CageHeight(SheetSize.A1, type), 6);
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
            var type = Type(new double?[] { 100, 4000 }, 1800);
            Assert.Contains("CAGE BOTTOM −11.000", ToeWords(type));
            Assert.Contains("TOE −11.100\nTO −15.000", All(Elevation(type)).OfType<Label>().Select(l => l.Text));
            Assert.Contains(All(Elevation(type)).OfType<Dimension>(), d => d.Text == "100 TO 4000");
            Assert.Contains("UNREINFORCED", Words(Elevation(type)));
            Assert.Equal(new[] { "UNREINFORCED", "100 TO 499" }, All(Elevation(Type(new double?[] { 100, 499 })))
                .OfType<Label>().Where(l => l.Text == "UNREINFORCED" || l.Text == "100 TO 499").Select(l => l.Text));
            Viewport words = Elevation(Type(new double?[] { 100, 499 }, 1800));
            Assert.Single(Concrete(words));
            // On two lines where the pile leaves its words no room for one, on the callout's own pitch.
            Label[] range = All(words).OfType<Label>().Where(l => l.Text == "UNREINFORCED" || l.Text == "100 TO 499").ToArray();
            Assert.Equal(new[] { "UNREINFORCED", "100 TO 499" }, range.Select(l => l.Text));
            Assert.Equal(1.45 * 3.5, words.Transform.ToPaper(range[0].Anchor).Y - words.Transform.ToPaper(range[1].Anchor).Y, 6);
            Assert.Contains("UNREINFORCED 10 TO 499", Words(Elevation(Type(new double?[] { 10, 499 }, 600))));
            Assert.Equal(-9.499, Lowest(Concrete(words)[0].Outer), 9);
        }

        [Fact]
        public void DifferentCutOffs_ShowBothLevels_AndKeepTheLength()
        {
            var type = Type(new double?[] { 4000, 4000 }, 600, cutOffs: new[] { -2.0, -3.0 });
            var view = Elevation(type);
            Assert.Equal(new[] { "TO −16.000", "TO −3.000", "TOE −15.000", "UNREINFORCED 4000" }, Words(view));
            Assert.Contains("CAGE BOTTOM −11.000\nTO −12.000", ToeWords(type));
            Assert.Contains("CUT-OFF −2.000\nTO −3.000", All(Sheet(type).Find("detail-pile-head")).OfType<Label>().Select(l => l.Text));
                }

                private static string[] ToeWords(PileTypeSchedule type)
                    => All(Sheet(type).Find("detail-pile-toe")).OfType<Label>().Select(l => l.Text).ToArray();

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
        [InlineData(1800.0, 9000.0, null)]        // so wide that a short range takes two lines
        [InlineData(1500.0, 9000.0, null)]
        [InlineData(1200.0, 9000.0, null)]
        [InlineData(1200.0, 18000.0, null)]
        [InlineData(1200.0, 6000.0, null)]        // and here the cage's level
        public void TheBottomsWords_MeetNoOtherText_AndStayInTheElevationsBox(double diameter, double cage, double? cap)
        {
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            foreach (double?[] below in new[] { new double?[] { 100 }, new double?[] { 300 }, new double?[] { 100, 110 }, new double?[] { 100, 150 }, new double?[] { 100, 200 }, new double?[] { 100, 480 }, new double?[] { 4000 }, new double?[] { 4000, 15500 }, new double?[] { null } })
            {
                Viewport view = Elevation(Type(below, diameter, cage, cap));
                (string Text, double X0, double X1, double Y0, double Y1)[] texts = All(view).Select(p =>
                {
                    var d = p as Dimension;
                    if (d != null && !d.TextAt.HasValue && d.From.Y == 0) return null;
                    if (d != null && d.From.X == d.To.X && d.From.X < 0) return d.Parts(view.Transform.View).OfType<Label>().Single();
                    return p as Label ?? (d == null ? null : new Label(d.Entity, d.TextAt ?? new Point2(0, d.From.Y + d.Offset), d.Text, 3.5, SizeUnit.Paper, LabelAlignment.BottomCentre, 0, d.Role));
                }).Where(l => l != null).Select(l =>
                {
                    Bounds b = RebarXSheet2Tests.OnPaper(view, l, font);
                    double foot = b.MinY + Label.DescentPerEm * l.Em;
                    return (l.Text, b.MinX, b.MaxX, foot, foot + l.Size);
                }).ToArray();
                double under = view.Transform.ToPaper(new Point2(0, -cage / 1000)).Y + 5;
                // The toe detail's box and its leader (#1411), a point every hundredth of each of their lines.
                Point2[] box = view.Scene.Layers.Single(l => l.Id == "detail-box.toe").Primitives.OfType<Polyline>()
                    .SelectMany(l => l.Points.Zip(l.Points.Skip(1), (p, q) => (P: view.Transform.ToPaper(p), Q: view.Transform.ToPaper(q))))
                    .SelectMany(s => Enumerable.Range(0, 101).Select(i => new Point2(s.P.X + (s.Q.X - s.P.X) * i / 100, s.P.Y + (s.Q.Y - s.P.Y) * i / 100))).ToArray();
                foreach (var a in texts.Where(t => t.Y0 < under))
                {
                    Assert.False(box.Any(p => p.X > a.X0 && p.X < a.X1 && p.Y > a.Y0 && p.Y < a.Y1), "The toe detail's box or leader runs through " + a.Text + " with " + string.Join(",", below) + " below.");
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
