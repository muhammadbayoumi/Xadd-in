using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using Platform.Tests.Drawing;
using Xunit;
using PlatformSheet = mbi.platform.drawing.Sheet;

namespace RebarX.UI.Tests.Drawing
{
    /// <summary>Sheet 2 with the loose spiral and rings of the workbook cases.</summary>
    public class CapTiesSceneTests
    {
        private static PileProject Project(int number, double height = double.NaN, bool on = true)
        {
            bool pairs = number == 16;
            double length = pairs ? 24900 : number == 24 ? 27400 : 9000;
            var preferences = new PilePreferences(12000, pairs ? 43.75 : 60, pairs ? 50 : 48, 48, pairs ? 80 : 100,
                projection: pairs ? 53.125 : 40, embedment: 75, bottomCover: 100, spiralIntoCap: on, spiralIntoCapLength: height,
                maxLiftedCageLength: number == 24 ? 24000 : double.NaN);
            return new PileProject(preferences, new[] { new PileTypeRow(0, "P1", pairs ? 1000 : 1200, 100, length, 1) },
                pairs ? new[] { new LongitudinalZoneRow(0, "P1", 0, 20900, 26, 32, 2), new LongitudinalZoneRow(1, "P1", 20900, length, 13, 32) }
                : number == 24 ? new[] { new LongitudinalZoneRow(0, "P1", 0, 20500, 24, 25, 2), new LongitudinalZoneRow(1, "P1", 20500, 21900, 12, 25),
                                         new LongitudinalZoneRow(2, "P1", 21900, length, 24, 25, 2) }
                : new[] { new LongitudinalZoneRow(0, "P1", 0, length, 12, 25) },
                pairs ? new[] { new SpiralZoneRow(0, "P1", 0, 20900, 16, 150), new SpiralZoneRow(1, "P1", 20900, length, 12, 150) }
                      : new[] { new SpiralZoneRow(0, "P1", 0, length, 12, 150) },
                new[] { new RingZoneRow(0, "P1", 0, length, 20, 2000) },
                new[] { new PileRow(0, "A1", "P1", 1000, 2000, -2, -2.1 - length / 1000, cap: number == 8 ? null : "PC1") },
                number == 8 ? null : new[] { new PileCapRow(0, "PC1", pairs ? 2500 : number == 14 ? 600 : 1500) });
        }

        private static PlatformSheet Sheet(int number, double height = double.NaN, bool on = true)
        {
            var project = Project(number, height, on);
            var type = PileSchedule.Build(project).Types.Single();
            var title = new TitleBlock("[Owner]", "[Project]", "[Client]", "[AB]", "[CD]", "[EF]", TitleBlock.DefaultStatus, "PRJ-RX", null);
            return RebarXSheet2.Of(SheetSize.A1, type, title, SheetNotes.Lines(type, project.Preferences, Array.Empty<string>()), [], [], [], null, 3, "v1", new List<string>().AddRange);
        }

        private static IEnumerable<T> Items<T>(Viewport view, string layer = null) where T : Primitive
            => view.Scene.Layers.Where(l => layer == null || l.Id == layer).SelectMany(l => l.Primitives).OfType<T>();

        [Fact]
        public void Pane_head_names_both_cap_spirals()
        {
            var type = PileSchedule.Build(Project(1)).Types.Single();
            var head = PileEnds.Of(SheetSize.A1, type, "v1").Value.Head;
            Assert.Contains(Items<Label>(head), l => l.Text == "(05, 06) H12 @150 +1.5 TURNS");
        }

        /// <summary>Read down the head, including the short dimension below the cut-off.</summary>
        [Theory]
        [InlineData(1, double.NaN, "925")]
        [InlineData(8, double.NaN, "925")]
        [InlineData(14, double.NaN, "925")]
        [InlineData(16, double.NaN, "1625")]
        [InlineData(1, 500, "500")]
        public void Head(int number, double height, string expected)
        {
            var head = Sheet(number, height).Find(RebarXSheet2.HeadDetailSlot);
            var labels = Items<Label>(head).OrderByDescending(l => l.Anchor.Y).Select(l => l.Text).ToArray();
            // In 16 the 450 mm setback leaves five rings before the joint at 10300.
            // From the cap top tie to the first cage ring is 1625 + 450 > 2000, so add one at cut-off.
            Assert.Equal(number == 16
                ? new[] { "(11) 2 H20 @1625", "(09, 10) H16 @150 +1.5 TURNS", "(08) 5 H20 @2000", "(03) H16 @150 +1.5 TURNS", "(01) 26 H32" }
                : new[] { "(07) 1 H20", number == 14 ? "(05, 06) H12 @150" : "(05, 06) H12 @150 +1.5 TURNS", "(04) 6 H20 @2000", "(02) H12 @150 +1.5 TURNS", "(01) 12 H25" },
                labels.Where(s => s.StartsWith("(")));
            Assert.Equal(2, labels.Count(s => s.EndsWith("+1.5 TURNS")));
            Assert.Equal(new[] { number == 16 ? "1700" : "1000", expected, "75" },
                Items<Dimension>(head).Where(d => d.Entity.Kind == PileEntities.Bar).OrderByDescending(d => d.From.Y).Select(d => d.Text));
            foreach (string layer in new[] { "head.spiral", "head.ring" })
                Assert.Equal(int.Parse(expected) / 1000.0, Items<Polyline>(head, layer).Max(p => p.Bounds.MaxY), 6);
        }

        /// <summary>Beside the pile, a zone's rings are told by the gaps in the pile: the ring in the cap is no part of them (#2858).</summary>
        [Theory]
        [InlineData(RingDistribution.FromTopWithBottomRing, 9000, 2000, "RING H20 @2000 \u00B7 9000")]
        [InlineData(RingDistribution.EvenWithBothEnds, 9000, 2000, "RING H20 @1785 \u00B7 9000")]
        [InlineData(RingDistribution.FromTop, 1500, 2000, "RING H20 @2000 \u00B7 1500")]   // one ring in the pile: the spacing typed
        public void Ring_zone(RingDistribution rings, double zone, double spacing, string words)
        {
            var preferences = new PilePreferences(12000, 60, 48, 48, 100, projection: 40, embedment: 75, bottomCover: 100, ringDistribution: rings, spiralIntoCap: true);
            var type = PileSchedule.Build(new PileProject(preferences, new[] { new PileTypeRow(0, "P1", 1200, 100, 9000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 12, 25) }, new[] { new SpiralZoneRow(0, "P1", 0, 9000, 12, 150) },
                new[] { new RingZoneRow(0, "P1", 0, zone, 20, spacing) },
                new[] { new PileRow(0, "A1", "P1", 1000, 2000, -2, -11.1, cap: "PC1") }, new[] { new PileCapRow(0, "PC1", 1500) })).Types.Single();
            Assert.Contains(type.Rings, r => r.Placement.InCap);
            var scene = ElevationScene.Draw(type, "v1", RebarXSheet2.ElevationExaggeration(SheetSize.A1, type), null, RebarXSheet2.ElevationRatioOf(SheetSize.A1, type));
            Assert.Equal(words, Assert.Single(scene.Layers.SelectMany(l => l.Primitives).OfType<Dimension>(), d => d.Text.StartsWith("RING ")).Text);
        }

        /// <summary>Check each segment, including the horizontal end of a bent leader.</summary>
        [Theory]
        [InlineData(1), InlineData(16), InlineData(24)]
        public void Leaders_do_not_cross(int number)
        {
            var head = Sheet(number).Find(RebarXSheet2.HeadDetailSlot);
            var lines = Items<Polyline>(head, "head.texts").Where(p => p.Entity.Kind == PileEntities.Bar).ToArray();
            Assert.True(lines.Length >= 5);
            double Side(Point2 a, Point2 b, Point2 p) => (b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X);
            foreach (var line in lines)
            foreach (var other in lines.TakeWhile(l => l != line))
            foreach (var (a, b) in line.Points.Zip(line.Points.Skip(1), (a, b) => (a, b)))
            foreach (var (c, d) in other.Points.Zip(other.Points.Skip(1), (c, d) => (c, d)))
                Assert.False(Side(a, b, c) * Side(a, b, d) < 0 && Side(c, d, a) * Side(c, d, b) < 0);
        }

        /// <summary>Measure both upright labels with the sheet font.</summary>
        [Theory]
        [InlineData(1, 15), InlineData(16, 25)]
        public void Heights_are_clear(int number, double scale)
        {
            var head = Sheet(number).Find(RebarXSheet2.HeadDetailSlot);
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            var dims = Items<Dimension>(head).Where(d => d.To.Y == 0 && d.From.Y > 0).OrderBy(d => d.Offset).ToArray();
            Assert.Equal(2, dims.Length);
            Assert.Equal(scale, head.Transform.Ratio, 6);
            Assert.Equal(-10, dims[0].Offset * 1000 / scale, 6);
            Assert.Equal(-3.4, dims[1].Offset * 1000 / scale, 6);
            Bounds Box(Dimension d) => RebarXSheet2Tests.OnPaper(head, d.Parts(head.Transform.View).OfType<Label>().Single(), font);
            Assert.True(Box(dims[0]).MaxX < Box(dims[1]).MinX);
        }

        /// <summary>The head alone names these marks and the diameter clears the turns.</summary>
        [Fact]
        public void Elevation()
        {
            var view = Sheet(1).Find(RebarXSheet2.ElevationId);
            Assert.Contains(Items<Polyline>(view, "spiral"), p => p.Bounds.MaxY > 0.9);
            Assert.Contains(Items<Polyline>(view, "ring"), p => p.Bounds.MaxY > 0.9);
            Assert.DoesNotContain(Items<Label>(view), l => l.Text.StartsWith("TOP ") || l.Text.StartsWith("(05") || l.Text.StartsWith("(07"));
            var diameter = Items<Dimension>(view).Single(d => d.Text == "\u00D81200");
            Assert.True(diameter.From.Y <= -9 && diameter.Offset < 0);
        }

        /// <summary>The toe detail's dashed box is open round the diameter's figure under the toe, and whole where the figure stands elsewhere (#2859).</summary>
        [Theory]
        [InlineData(true), InlineData(false)]
        public void Toe_box(bool on)
        {
            var view = Sheet(1, on: on).Find(RebarXSheet2.ElevationId);
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            var figure = Items<Dimension>(view).Single(d => d.Text == "\u00D81200").Parts(view.Transform.View).OfType<Label>().Single();
            Bounds text = RebarXSheet2Tests.OnPaper(view, figure, font);
            var box = Items<Polyline>(view, "detail-box.toe").First();
            Assert.Equal(!on, box.Closed);
            var foot = box.Points.Select(view.Transform.ToPaper).ToArray();
            if (!on) { Assert.Equal(4, foot.Length); return; }
            Assert.Equal(6, foot.Length);
            Assert.Equal(foot[0].Y, foot[5].Y, 6);
            Assert.InRange(foot[0].Y, text.MinY, text.MaxY);                    // the foot is level with the figure
            Assert.InRange(foot[0].X - text.MaxX, 0.5, 2);
            Assert.InRange(text.MinX - foot[5].X, 0.5, 2);
            foreach (var (a, b) in foot.Zip(foot.Skip(1), (a, b) => (a, b)))    // and no piece of the box meets it
                Assert.False(Bounds.Of(new[] { a, b }).Intersects(text));
        }

        /// <summary>On a pile too narrow for its figure, the \u00D8, which reaches 4.89 mm over its anchor in Segoe UI, keeps under the leader of the toe detail (#2859).</summary>
        [Theory]
        [InlineData(600), InlineData(700)]
        public void Narrow_figure_and_leader(double diameter)
        {
            var type = PileSchedule.Build(new PileProject(new PilePreferences(12000, 60, 48, 48, 100, projection: 40, embedment: 75, bottomCover: 100),
                new[] { new PileTypeRow(0, "P1", diameter, 100, 60000, 1) }, new[] { new LongitudinalZoneRow(0, "P1", 0, 60000, 8, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 60000, 12, 150) }, new[] { new RingZoneRow(0, "P1", 0, 60000, 12, 2000) },
                new[] { new PileRow(0, "A1", "P1", 1000, 2000, -2, -62.1, cap: "PC1") }, new[] { new PileCapRow(0, "PC1", 1500) })).Types.Single();
            var view = PileBottomTests.Sheet(type).Find(RebarXSheet2.ElevationId);
            var figure = Items<Dimension>(view).Single(d => d.Text == "\u00D8" + diameter);
            var box = Items<Polyline>(view, "detail-box.toe").ToArray();
            Assert.True(box[0].Closed);
            double leader = view.Transform.ToPaper(box[1].Points[0]).Y - box[1].Stroke.Width / 2;
            Assert.InRange(leader - view.Transform.ToPaper(figure.TextAt.Value).Y - 4.89, 0.1, 0.5);
            Assert.Equal(figure.From.Y + figure.Offset, figure.TextAt.Value.Y, 6);      // the figure still stands on its line
        }

        /// <summary>Distinguish the two sets of turns in the shared detail.</summary>
        [Fact]
        public void Spiral_detail()
        {
            var text = string.Join(" ", Sheet(1).Viewports.SelectMany(v => Items<Label>(v, "details.texts")).Select(l => l.Text));
            Assert.Contains("(05, 06) +1.5 TURNS AT BOTH ENDS", text);
            Assert.Contains("(02, 03) +1.5 TURNS AT TOP AND TOE", text);
            Assert.Contains("(07) 1 H20", text);
        }

        /// <summary>Case 01 without loose bars retains its original drawing.</summary>
        [Fact]
        public void Off()
        {
            var sheet = Sheet(1, on: false);
            var head = sheet.Find(RebarXSheet2.HeadDetailSlot);
            Assert.Equal(3, Items<Marker>(head).Count());
            Assert.Equal(new[] { "1500", "1000", "75", "75", "100" }, Items<Dimension>(head).Select(d => d.Text));
            // Nothing stands over the bars' tops or between them: no turn or ring is drawn above the cut-off anywhere.
            foreach (var view in new[] { head, sheet.Find(RebarXSheet2.ElevationId) })
                Assert.DoesNotContain(view.Scene.Layers.Where(l => l.Id.EndsWith("spiral") || l.Id.EndsWith("ring")).SelectMany(l => l.Primitives).OfType<Polyline>(),
                                      p => p.Bounds.MaxY > 1e-9);
            // A height typed while the option is off changes no line of the sheet.
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            Assert.Equal(SheetPdf.Write(sheet, font), SheetPdf.Write(Sheet(1, 500, on: false), font));
        }
    }
}
