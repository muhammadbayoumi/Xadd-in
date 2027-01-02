using System;
using System.IO;
using System.Linq;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using Xunit;

namespace RebarX.UI.Tests.Drawing
{
    /// <summary>Ring spacing at the ends of a pile and details of small rings and spirals.</summary>
    public class SmallDetailTests
    {
        private static PileTypeSchedule Pile(double diameter, double cover, double ring)
            => PileSchedule.Build(new PileProject(
                new PilePreferences(12000, 60, 60, 48, 100, roundAsCode: false, cover: cover, projection: 40, embedment: 75, bottomCover: 100, maxLiftedCageLength: Example.AnyCage),
                new[] { new PileTypeRow(0, "P1", diameter, cover, 9000, 1) }, new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 6, 16) },
                new[] { new SpiralZoneRow(0, "P1", 0, 9000, 8, 150) }, new[] { new RingZoneRow(0, "P1", 0, 9000, ring, 2000) },
                new[] { new PileRow(0, "P1-1", "P1", 1000, 2000, -2, -11.1, cap: "PC1") }, new[] { new PileCapRow(0, "PC1", 1500) })).Types.Single();

        /// <summary>Seeing just the final ring, or earlier rings only, does not show the last gap.</summary>
        [Theory]
        [InlineData(0, 8075, false)]
        [InlineData(8076, 9000, true)]
        [InlineData(8075, 9000, true)]
        public void Last_gap_is_named_at_the_last_ring(int from, int to, bool last)
        {
            var type = Pile(1200, 75, 20);
            var rings = DetailParts.Rings(type, new DetailParts.Paper(20), from, to, gaps: true);
            string words = Assert.Single(rings.Callouts).Words;
            Assert.EndsWith("6 H20 @2000" + (last ? "\nLAST 925" : ""), words);
            Assert.EndsWith("6 H20 @2000", Assert.Single(DetailParts.Rings(type, new DetailParts.Paper(20), from, to).Callouts).Words);
        }

        // The labels of an end's detail on sheet 2.
        private static string[] Labels(PileTypeSchedule type, string slot)
            => PileBottomTests.Sheet(type).Find(slot).Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().Select(l => l.Text).ToArray();

        /// <summary>
        /// The last gap takes no other name's place: under a 1300 mm cap the head has no row to spare, and names both spirals of a pile
        /// whose first ends 400 mm down.
        /// </summary>
        [Theory]
        [InlineData(1300)]
        [InlineData(1400)]
        [InlineData(1600)]
        public void A_crowded_head_names_both_spirals(double cap)
        {
            var type = RebarXSheet2Tests.Type(1200, 12000, new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 400, 12, 100), new SpiralZoneRow(1, "P1", 400, 12000, 16, 125) }, cap,
                new[] { new RingZoneRow(0, "P1", 0, 12000, 20, 2000) });
            string[] labels = Labels(type, RebarXSheet2.HeadDetailSlot);
            Assert.Contains(labels, l => l.EndsWith("H12 @100 +1.5 TURNS", StringComparison.Ordinal));
            Assert.Contains(labels, l => l.EndsWith("H16 @125", StringComparison.Ordinal));
        }

        /// <summary>
        /// In the head, a short first ring zone gives its last gap where a row is left for it: after the spiral's turns, and over
        /// the detail's name.
        /// </summary>
        [Fact]
        public void A_head_gives_the_last_gap_after_the_turns_and_over_its_name()
        {
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            int given = 0, left = 0;
            foreach (double diameter in new double[] { 900, 1200, 1500 })
                foreach (double cap in new double[] { 1000, 1300, 1500, 1600, 1800 })
                    foreach (var ends in new[] { new[] { 0.0, 400, 12000 }, new[] { 0.0, 600, 12000 }, new[] { 0.0, 400, 800, 12000 } })
                    {
                        var type = RebarXSheet2Tests.Type(diameter, 12000, new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 25) },
                            Enumerable.Range(0, ends.Length - 1).Select(i => new SpiralZoneRow(i, "P1", ends[i], ends[i + 1], i % 2 == 0 ? 12 : 16, 100 + 25 * i)).ToArray(), cap,
                            new[] { new RingZoneRow(0, "P1", 0, 400, 20, 300), new RingZoneRow(1, "P1", 400, 12000, 20, 2000) });
                        Viewport head = PileBottomTests.Sheet(type).Find(RebarXSheet2.HeadDetailSlot);
                        Label[] labels = head.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().ToArray();
                        Label gap = labels.SingleOrDefault(l => l.Text.StartsWith("LAST", StringComparison.Ordinal));
                        if (gap == null) { left++; continue; }
                        given++;
                        string pile = diameter + ", cap " + cap + ", " + string.Join("/", ends);
                        Assert.True(labels.Any(l => l.Text.EndsWith("+1.5 TURNS")), pile + " gives the gap and not the turns");
                        Bounds name = RebarXSheet2Tests.OnPaper(head, labels.Single(l => l.Text.StartsWith("DETAIL", StringComparison.Ordinal)), font);
                        Assert.True(RebarXSheet2Tests.OnPaper(head, gap, font).MinY > name.MaxY + 1, pile + ": the gap stands at the name's height");
                    }
            Assert.True(given > 3 && left > 3, given + " given, " + left + " left out");
        }

        /// <summary>A toe with four short ring zones keeps its spiral's turns and leaves the last gaps to the elevation.</summary>
        [Fact]
        public void A_crowded_toe_leaves_the_last_gaps_out_before_the_turns()
        {
            double[] ends = { 0, 11400, 11550, 11700, 11850, 12000 };
            var type = RebarXSheet2Tests.Type(900, 12000, new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 12, 100) }, 1500,
                Enumerable.Range(0, 5).Select(i => new RingZoneRow(i, "P1", ends[i], ends[i + 1], 20, 60)).ToArray());
            var original = RebarXSheet2.Layout.BeforeEnlargement(SheetSize.A1, type, SheetFont.Read(out _));
            var toe = original.DetailViews(type, "v1").Single(v => v.Id == RebarXSheet2.ToeDetailSlot);
            var labels = toe.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().Select(l => l.Text).ToArray();
            Assert.Contains(labels, t => t.EndsWith("+1.5 TURNS"));
            Assert.DoesNotContain(labels, l => l.StartsWith("LAST", StringComparison.Ordinal));

            // The enlarged toe has room for the final gap of the first run as well as the turns.
            var enlarged = Labels(type, RebarXSheet2.ToeDetailSlot);
            Assert.Contains(enlarged, t => t.EndsWith("+1.5 TURNS"));
            var rings = DetailParts.CageRuns(type, type.RingZones[0]).Single().Rings;
            Assert.Equal(11355, rings[rings.Length - 2].At);
            Assert.Equal(11400, rings.Last().At);
            Assert.Contains("LAST 45", enlarged);
        }

        /// <summary>Both extensions stop above the words on a narrow turn.</summary>
        [Theory]
        [InlineData(300, 100)]
        [InlineData(300, 75)]
        [InlineData(350, 100)]
        public void Narrow_A_reads_above_the_line_with_the_diameter_below(int diameter, int cover)
        {
            var type = Pile(diameter, cover, 12);
            var scene = DetailsScene.Draw(type, new[] { new DetailItem(DetailKind.Spiral, type.SpiralZones[0], 0) }, 10, "v1");
            var a = scene.Layers.SelectMany(l => l.Primitives).OfType<Dimension>().Single(d => d.Text.StartsWith("A = "));
            Assert.Equal(DimensionTextSide.Above, a.TextSide);
            var note = scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().Single(l => l.Text.StartsWith("CENTRELINE"));
            Assert.True(note.Anchor.Y < a.From.Y);
            Assert.Equal((a.From.X + a.To.X) / 2, note.Anchor.X, 8);
            // On the sheet, the words end over the first mark's row.
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            var layout = RebarXSheet3.Needed(SheetSize.A1, type) ? RebarXSheet3.Layout(SheetSize.A1, type) : RebarXSheet2.Layout.Of(SheetSize.A1, type).Sections;
            Viewport view = layout.Viewports(type, "test").First(v => v.Id.StartsWith("details-", StringComparison.Ordinal));
            Primitive[] drawn = view.Scene.Layers.SelectMany(l => l.Primitives).ToArray();
            Label words = drawn.OfType<Dimension>().SelectMany(d => d.Parts(view.Transform.View)).OfType<Label>().First(l => l.Text.StartsWith("A = ", StringComparison.Ordinal));
            double row = drawn.OfType<Label>().Where(l => l.Text.StartsWith("(02)", StringComparison.Ordinal)).Max(l => RebarXSheet2Tests.OnPaper(view, l, font).MaxY);
            double under = RebarXSheet2Tests.OnPaper(view, words, font).MinY;
            Assert.True(under >= row - 0.01, under + " under " + row);
        }

        /// <summary>The lap still has a positive radius inside a very small ring.</summary>
        [Theory]
        [InlineData(220, 10)]
        [InlineData(220, 20)]
        [InlineData(218, 10)]
        [InlineData(216, 10)]
        public void Tiny_ring_keeps_its_lap(int diameter, int ratio)
        {
            var type = Pile(diameter, 75, 12);
            var scene = DetailsScene.Draw(type, new[] { new DetailItem(DetailKind.Ring, type.RingZones[0], 5000) }, ratio, "v1");
            var lap = Assert.Single(scene.Layers.SelectMany(l => l.Primitives).OfType<ArcDimension>());
            var path = Assert.Single(scene.Layers.First().Primitives.OfType<Polyline>());
            Assert.False(path.Closed);
            Assert.True(path.Points.First().Y > lap.Centre.Y);
            Assert.True(path.Points.Last().Y < lap.Centre.Y);
        }

        /// <summary>The note reserves its printed width, within two percent.</summary>
        [Fact]
        public void Shortened_lap_note_uses_printed_advances()
        {
            var type = Pile(300, 75, 20);
            var scene = DetailsScene.Draw(type, new[] { new DetailItem(DetailKind.Ring, type.RingZones[0], 5000) }, 10, "v1");
            Label note = scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().Single(l => l.Text.Contains("DRAWN SHORTER"));
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            double width = FontMeasure.Of(font)(note, note.Em).Width;
            Assert.InRange(DetailsScene.Widths(type, 10).Words, width, width * 1.02);
        }
    }
}
