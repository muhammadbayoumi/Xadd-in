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
        [InlineData(8076, 9000, false)]
        [InlineData(8075, 9000, true)]
        public void Last_gap_needs_both_rings(int from, int to, bool last)
        {
            var type = Pile(1200, 75, 20);
            var rings = DetailParts.Rings(type, new DetailParts.Paper(20), from, to);
            string words = Assert.Single(rings.Callouts).Words;
            Assert.EndsWith("6 H20 @2000" + (last ? "\nLAST 925" : ""), words);
        }

        /// <summary>Both extensions stop above the words on a narrow turn.</summary>
        [Theory]
        [InlineData(300, 100)]
        [InlineData(300, 75)]
        [InlineData(350, 100)]
        public void Narrow_A_reads_below_the_line(int diameter, int cover)
        {
            var type = Pile(diameter, cover, 12);
            var scene = DetailsScene.Draw(type, new[] { new DetailItem(DetailKind.Spiral, type.SpiralZones[0], 0) }, 10, "v1");
            var a = scene.Layers.SelectMany(l => l.Primitives).OfType<Dimension>().Single(d => d.Text.StartsWith("A = "));
            Assert.Equal(DimensionTextSide.Below, a.TextSide);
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
            var arcs = scene.Layers.SelectMany(l => l.Primitives).OfType<Arc>().ToArray();
            Assert.Equal(2, arcs.Length);
            Assert.True(arcs[1].Radius > 0 && arcs[1].Radius < arcs[0].Radius);
        }

        /// <summary>The note reserves its printed width, within two percent.</summary>
        [Fact]
        public void Shortened_lap_note_uses_printed_advances()
        {
            var type = Pile(300, 75, 20);
            var scene = DetailsScene.Draw(type, new[] { new DetailItem(DetailKind.Ring, type.RingZones[0], 5000) }, 10, "v1");
            Label note = scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().Single(l => l.Text.Contains("DRAWN SHORTER"));
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            double width = note.Text.Sum(c => (double)font.Advance(font.GlyphOf(c))) * note.Em / font.UnitsPerEm;
            Assert.InRange(DetailsScene.Widths(type, 10).Words, width, width * 1.02);
        }
    }
}
