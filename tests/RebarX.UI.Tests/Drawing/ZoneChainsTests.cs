using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.platform.validation;
using mbi.project.file;
using mbi.rebarx.core;
using mbi.rebarx.project;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using Xunit;

namespace RebarX.UI.Tests.Drawing
{
    /// <summary>The printed zone dimensions and levels of sheet 2.</summary>
    public class ZoneChainsTests
    {
        private static readonly TrueTypeFont Font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));

        private sealed class Hasher : mbi.platform.hosting.IContentHasher
        {
            string mbi.platform.hosting.IContentHasher.Sha256Hex(string text)
            {
                using (var hash = System.Security.Cryptography.SHA256.Create())
                    return string.Concat(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(text)).Select(b => b.ToString("x2")));
            }
        }

        private sealed class Reader : IValidationScheduler, IDisposable, IModuleLog
        {
            IDisposable IValidationScheduler.After(TimeSpan delay, Action action) => this;
            Task<T> IValidationScheduler.Background<T>(Func<Task<T>> work) => work();
            void IDisposable.Dispose() { }
            void IModuleLog.Info(string message) { }
            void IModuleLog.Warning(string message) { }
            void IModuleLog.Error(string message, Exception exception) => Failure = exception;
            internal Exception Failure;
        }

        private static IReadOnlyList<PileTypeSchedule> Types(int number)
        {
            var reader = new Reader();
            var path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../docs/rebarx/cases"));
            string folder = Directory.GetDirectories(path, number.ToString("00") + "-*").Single();
            using (var projects = new Projects(new IProduct[] { new RebarXProduct(() => DateTimeOffset.UtcNow, SheetFontFile.Read) },
                new ProjectFiles(), new Hasher(), reader, reader, () => DateTimeOffset.UtcNow, TimeSpan.Zero))
            {
                var opened = Task.Run(() => projects.OpenAsync(Directory.GetFiles(folder, "*.xlsx").Single())).Result;
                Assert.True(opened.Problem == FileProblem.None, reader.Failure?.ToString() ?? opened.Reason);
                return PileSchedule.Build(PileInput.Read(opened.Project.Edits.Current).Project).Types;
            }
        }

        private static IEnumerable<Primitive> Notes(Viewport view) =>
            view.Scene.Layers.Single(l => l.Id == "annotation").Primitives;

        private static PileTypeSchedule DrawingType(bool round, double spacing = 2000, bool split = false)
        {
            var spirals = split
                ? new[] { new SpiralZoneRow(0, "P1", 0, 4500, 12, 148), new SpiralZoneRow(1, "P1", 4500, 9000, 12, 146) }
                : new[] { new SpiralZoneRow(0, "P1", 0, 9000, 12, 148) };
            return PileSchedule.Build(new PileProject(
                new PilePreferences(12000, 60, 60, 30, 100, cover: 75, projection: 40, embedment: 75, bottomCover: 100, roundAsCode: round, sections: new SectionOptions(SectionProfile.Detailed)),
                new[] { new PileTypeRow(0, "P1", 1200, 75, 9000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 12, 25) }, spirals,
                new[] { new RingZoneRow(0, "P1", 0, 9000, 20, spacing) },
                new[] { new PileRow(0, "P-1", "P1", 1000, 2000, -2, -11.1) })).Types.Single();
        }

        private static IEnumerable<string> Labels(Scene scene) =>
            scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().Select(l => l.Text);

        /// <summary>All three views name the pitch of the scheduled spiral.</summary>
        [Theory]
        [InlineData(true, "chain", "145")]
        [InlineData(true, "section-A", "145")]
        [InlineData(true, "elevation", "145")]
        [InlineData(false, "chain", "148")]
        [InlineData(false, "section-A", "148")]
        [InlineData(false, "elevation", "148")]
        public void SpiralPitch(bool round, string view, string pitch)
        {
            var sheet = PileBottomTests.Sheet(DrawingType(round));
            if (view == "chain")
                Assert.Contains("SPIRAL H12 @" + pitch, Notes(sheet.Find("elevation")).OfType<Label>().Select(l => l.Text));
            else
                Assert.Contains(Labels(sheet.Find(view).Scene), text => text.StartsWith("(") && text.EndsWith("H12 @" + pitch));
        }

        /// <summary>Two typed pitches still give two cuts when both wind at 145 mm.</summary>
        [Fact]
        public void SeparateCuts()
        {
            var type = DrawingType(true, split: true);
            var cuts = PileSections.CutsOf(type);
            Assert.Equal(new[] { "A", "B" }, cuts.Select(c => c.Letter));
            Assert.All(cuts, cut => Assert.Contains(Labels(SectionScene.OnSheet(type, cut, 10, "v1")), text => text.EndsWith("H12 @145")));
        }

        /// <summary>A spiral zone that makes no turn has no bar to read a pitch from, and no place in the chain.</summary>
        [Fact]
        public void EmptySpiralZone()
        {
            var type = PileSchedule.Build(new PileProject(new PilePreferences(12000, 60, 60, 30, 100, bottomCover: 100),
                new[] { new PileTypeRow(0, "P1", 1200, 75, 9000, 1) }, new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 12, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 60, 12, 100), new SpiralZoneRow(1, "P1", 60, 9000, 12, 150) },
                new RingZoneRow[0], new PileRow[0])).Types.Single();
            var texts = Notes(PileBottomTests.Sheet(type).Find("elevation")).OfType<Label>().Select(l => l.Text).ToList();
            Assert.Contains("SPIRAL H12 @150", texts);
            Assert.DoesNotContain(texts, text => text.Contains("H12 @100"));
        }

        /// <summary>The elevation title keeps the ring spacing in metres with at least two decimals.</summary>
        [Theory]
        [InlineData(2000, "2.00")]
        [InlineData(1975, "1.975")]
        public void RingSpacing(double spacing, string metres)
        {
            var scene = ElevationScene.Draw(DrawingType(true, spacing), "v1");
            Assert.Contains(Labels(scene), text => text.EndsWith("rings H20 @ " + metres + " m"));
        }

        /// <summary>Each entered interval keeps its length and the steel that actually runs there.</summary>
        [Theory]
        [InlineData(5, "3000 6000 9000 9000", "SPIRAL H12 @100|SPIRAL H12 @150|LONGITUDINAL 12 H25|RING H20 @2000")]
        [InlineData(6, "9000 9000 3000 6000", "SPIRAL H12 @150|LONGITUDINAL 12 H25|RING H20 @1000|RING H20 @2000")]
        [InlineData(10, "9000 9000 9000", "SPIRAL H12 @150|LONGITUDINAL 12 H25|RING H20 @2000")]
        [InlineData(11, "3000 3000 3000 4500 4500 9000", "SPIRAL H12 @100|SPIRAL H12 @150|SPIRAL H12 @100|LONGITUDINAL 12 H25|LONGITUDINAL 6 H25|RING H20 @2000")]
        [InlineData(16, "20900 4000 20900 4000 24900", "SPIRAL H16 @150|SPIRAL H12 @150|LONGITUDINAL 13\u00D72H32|LONGITUDINAL 13 H32|RING H20 @2000")]
        [InlineData(24, "27400 20500 1400 5500 27400", "SPIRAL H12 @150|LONGITUDINAL 12\u00D72H25|12\u00D72H25|LONGITUDINAL 12\u00D72H25|RING H20 @2000")]
        public void Zones(int number, string lengths, string words)
        {
            var type = Types(number).Single();
            var view = PileBottomTests.Sheet(type).Find("elevation");
            var dims = Notes(view).OfType<Dimension>().Where(d => d.From.X == d.To.X && d.From.X < 0).ToArray();
            Assert.Equal(lengths, string.Join(" ", dims.Select(d => d.Text)));
            bool compact = Notes(view).OfType<Label>().Any(l => l.Text == "CUT-OFF");
            var lines = dims.Select(d => Math.Round((-1000 * d.From.X - type.Row.Diameter / 2) / view.Transform.Ratio, 1)).Distinct();
            Assert.Equal(compact ? new[] { 11.8, 20.3, 28.8 } : new[] { 11.8, 22.1, 32.4 }, lines);
            var marks = Notes(view).OfType<Polyline>().Where(p => p.Closed && p.Points.Count == 3 && p.Points[0].X < 0).ToArray();
            Assert.Equal(3, marks.Length);
            Assert.All(marks, p => Assert.Equal(compact ? 31.2 : 34.9, (-1000 * p.Points[0].X - type.Row.Diameter / 2) / view.Transform.Ratio, 6));
            Assert.Equal(words, string.Join("|", Notes(view).OfType<Label>().Where(l => l.Angle != 0).Select(l => l.Text)));
            foreach (var dim in dims)
                Assert.Equal(DetailParts.Length(Math.Abs(dim.From.Y - dim.To.Y) * 1000), dim.Text);
            if (number == 5 || number == 10 || number == 11)
                Assert.Contains(Notes(view).OfType<Label>(), l => l.Text == "CUT-OFF");
        }

        /// <summary>All printable workbooks retain their sheets.</summary>
        [Fact]
        public void Cases()
        {
            int printed = 0;
            for (int n = 1; n <= 24; n++)
                foreach (var type in Types(n))
                {
                    if (n == 13 || n == 18)
                        Assert.Throws<InvalidOperationException>(() => PileBottomTests.Sheet(type));
                    else
                    {
                        Check(type, n.ToString("00"));
                        printed++;
                    }
                }
            Assert.Equal(24, printed);
        }

        /// <summary>The dash of the toe's box and a cut mark keep a clear gap in print (case 19's cut C).</summary>
        [Fact]
        public void The_toe_box_stands_inside_the_cut_marks()
        {
            var type = Types(19).Single();
            var view = PileBottomTests.Sheet(type).Find("elevation");
            double Out(double x) => (-1000 * x - type.Row.Diameter / 2) / view.Transform.Ratio;
            var box = view.Scene.Layers.Single(l => l.Id == "detail-box.toe").Primitives.OfType<Polyline>().Single(p => p.Closed);
            var marks = view.Scene.Layers.Single(l => l.Id == "section-cut").Primitives.OfType<Polyline>().Where(p => p.Points[0].X < 0);
            Assert.Equal(1.5, Out(box.Points.Min(p => p.X)), 6);
            Assert.All(marks, m => Assert.Equal(2, Out(m.Points.Max(p => p.X)), 6));
        }

        /// <summary>Widths and cage lengths cover the scale changes with and without a cap.</summary>
        [Theory]
        [InlineData(600)]
        [InlineData(1200)]
        [InlineData(1800)]
        [InlineData(2150)]
        [InlineData(2500)]
        public void Sizes(int diameter)
        {
            foreach (int cage in new[] { 6000, 18000, 30000 })
                foreach (int? cap in new int?[] { null, 1500 })
                    Check(RebarXSheet2Tests.Type(diameter, cage, new[] { new LongitudinalZoneRow(0, "P1", 0, cage, 12, 25) },
                        new[] { new SpiralZoneRow(0, "P1", 0, cage, 12, 150) }, cap,
                        new[] { new RingZoneRow(0, "P1", 0, cage, diameter == 600 ? 12 : 20, 2000) }, below: 100),
                        diameter + "-" + cage + "-" + cap);
        }

        /// <summary>Short intervals keep level figures even when the words have to go.</summary>
        [Fact]
        public void ShortZones()
        {
            var ends = new[] { 0, 3000, 3100, 3400, 6000, 9000, 12000, 15000, 18000, 24000, 30000 };
            var type = RebarXSheet2Tests.Type(1200, 30000, new[] { new LongitudinalZoneRow(0, "P1", 0, 30000, 12, 25) },
                Enumerable.Range(0, 10).Select(i => new SpiralZoneRow(i, "P1", ends[i], ends[i + 1], 12, 100)).ToArray());
            var view = PileBottomTests.Sheet(type).Find("elevation");
            var dims = Notes(view).OfType<Dimension>().Where(d => d.From.X == d.To.X && d.From.X < 0).ToArray();
            Check(type, "ten");
            Assert.Equal(12, dims.Length);
            Assert.All(dims.Skip(1).Take(2), d => Assert.True(d.TextAt.HasValue));
            var figures = dims.Skip(1).Take(2).Select(d => d.Parts(view.Transform.View).OfType<Label>().Single())
                .Select(l => RebarXSheet2Tests.OnPaper(view, l, Font)).ToArray();
            Assert.True(figures[0].MaxY - dims[1].Size > figures[1].MaxY);
            Assert.Equal(8, Notes(view).OfType<Label>().Count(l => l.Text == "SPIRAL H12 @100"));
        }

        private static PileTypeSchedule Example(int diameter, int cage, int[] ends, int main = 0, bool cap = false, int rings = 0)
        {
            var project = new PileProject(new PilePreferences(12000, 60, 60, 30, 100, cover: 75, projection: 40,
                embedment: 150, bottomCover: 100, ringDistribution: RingDistribution.FromTop),
                new[] { new PileTypeRow(0, "P1", diameter, 75, cage, 1) },
                main == 0 ? new[] { new LongitudinalZoneRow(0, "P1", 0, cage, 12, 25) }
                          : new[] { new LongitudinalZoneRow(0, "P1", 0, main, 12, 25), new LongitudinalZoneRow(1, "P1", main, cage, 6, 25) },
                ends.Select((end, i) => new SpiralZoneRow(i, "P1", i == 0 ? 0 : ends[i - 1], end, 12, 100)).ToArray(),
                new[] { new RingZoneRow(0, "P1", 0, rings == 0 ? cage : rings, 20, 2000) },
                new[] { new PileRow(0, "A", "P1", 1000, 2000, -2, -2.1 - cage / 1000.0, cap: cap ? "C" : null) },
                cap ? new[] { new PileCapRow(0, "C", 500) } : null);
            return PileSchedule.Build(project).Types.Single();
        }

        /// <summary>Level heights and the heading on wide uncapped piles.</summary>
        [Theory]
        [InlineData(1800)]
        [InlineData(1900)]
        [InlineData(2000)]
        [InlineData(2100)]
        [InlineData(2200)]
        [InlineData(2300)]
        [InlineData(2400)]
        [InlineData(2500)]
        public void Wide(int diameter) => Check(PileBottomTests.Type(new double?[] { 100 }, diameter), diameter.ToString());

        /// <summary>Short zones, a thin cap, and rings beyond the cage.</summary>
        [Theory]
        [InlineData("700")]
        [InlineData("300")]
        [InlineData("short")]
        [InlineData("soffit")]
        [InlineData("rings")]
        [InlineData("unknown")]
        [InlineData("range")]
        [InlineData("high")]
        public void Review(string id)
        {
            var type = id switch
            {
                "700" => Example(700, 18000, new[] { 1100, 1400, 18000 }, 2500),
                "300" => Example(1200, 30000, new[] { 300, 30000 }),
                "short" => Example(1200, 30000, new[] { 100, 200, 300, 30000 }),
                "soffit" => Example(1200, 40000, new[] { 40000 }, cap: true),
                "rings" => Example(1200, 9000, new[] { 9000 }, rings: 11900),
                "unknown" => PileBottomTests.Type(new double?[] { null }),
                "range" => PileBottomTests.Type(new double?[] { 4000, 5500 }),
                _ => PileBottomTests.Type(new double?[] { -500 }),
            };
            Check(type, id);
        }

        /// <summary>Shared ends use one rule. A nearer description stops it.</summary>
        [Fact]
        public void Extensions()
        {
            var view = PileBottomTests.Sheet(Types(16).Single()).Find("elevation");
            Assert.Single(Notes(view).OfType<Polyline>(), p => p.Points.All(q => Math.Abs(q.Y + 20.9) < 1e-8));
            view = PileBottomTests.Sheet(Example(1200, 9000, new[] { 9000 }, 4500)).Find("elevation");
            var line = Assert.Single(Notes(view).OfType<Polyline>(), p => p.Points.All(q => Math.Abs(q.Y + 4.5) < 1e-8));
            var words = Notes(view).OfType<Label>().Single(l => l.Text.StartsWith("SPIRAL H"));
            Assert.True(view.Transform.ToPaper(line.Points.Last()).X > RebarXSheet2Tests.OnPaper(view, words, Font).MaxX);
        }

        /// <summary>Prefer the gap above the figure and use the lower gap when that is the only one.</summary>
        [Fact]
        public void WordPlacement()
        {
            double At(PileTypeSchedule type) => -1000 * Notes(PileBottomTests.Sheet(type).Find("elevation"))
                .OfType<Label>().Single(l => l.Text == "LONGITUDINAL 12 H25").Anchor.Y;
            Assert.True(At(Types(10).Single()) < 4500);
            Assert.True(At(Example(1200, 9000, new[] { 900, 9000 }, 1800)) > 900);
        }

        private static void Check(PileTypeSchedule type, string id)
        {
            var sheet = PileBottomTests.Sheet(type);
            var view = sheet.Find("elevation");
            if (id == "10" || id == "1800")
                Assert.Equal(id == "10", sheet.Find("main-bars").Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().Any(l => l.Text == "MAIN BARS"));
            if (id.Length == 2 || id.Contains("-"))
            {
                double endRatio = sheet.Find("detail-pile-head").Transform.Ratio;
                Assert.Equal(endRatio, sheet.Find("detail-pile-toe").Transform.Ratio);
                int expected = id == "16" ? 40 : id == "20" ? 25 : 20;
                Assert.True(endRatio == expected, $"{id} has head/toe 1:{endRatio}, expected 1:{expected}");
                double section = RebarXSheet3.Needed(type) ? RebarXSheet3.Layout(type).Ratio : sheet.Find("section-A").Transform.Ratio;
                Assert.Contains(section, new[] { 10.0, 20, 25, 30, 40, 50 });
                Assert.All(sheet.Viewports.Where(v => v.Id.StartsWith("section-") || v.Id.StartsWith("details-")),
                           v => Assert.Equal(section, v.Transform.Ratio));
            }
            var notes = Notes(view).ToArray();
            var dims = notes.OfType<Dimension>().Where(d => d.From.X == d.To.X && d.From.X < 0).ToArray();
            if (id == "rings")
            {
                Assert.Equal("11900", dims.Last().Text);
                // The first ring is 75 mm below cut-off. The sixth is the lowest steel.
                Assert.Equal(10075, type.Rings.Max(r => r.At), 6);
                Assert.Equal(-10.075, dims.Last().To.Y, 6);
            }
            var texts = notes.OfType<Label>().Select(l => l.Text).ToArray();
            if (id == "unknown" || id == "high")
            {
                Assert.Contains("CAGE BOTTOM", texts);
                Assert.Contains("\u221211.000", texts);
                Assert.DoesNotContain(texts, s => s.StartsWith("TOE"));
            }
            if (id == "range")
                Assert.Equal(new[] { "TOE \u221215.000", "TO \u221216.500" }, texts.Where(s => s.StartsWith("TO")));
            if (id == "700") Assert.DoesNotContain(notes.OfType<Label>(), l => l.Text == "LONGITUDINAL 12 H25");
            if (id == "short")
                for (int i = 1; i < 3; i++)
                    Assert.Equal(3.2, view.Transform.ToPaper(dims[i - 1].TextAt.Value).Y - view.Transform.ToPaper(dims[i].TextAt.Value).Y, 6);
            Assert.All(dims, d =>
            {
                var figure = d.Parts(view.Transform.View).OfType<Label>().Single();
                Assert.Equal(SizeUnit.Paper, figure.Unit);
                Assert.Equal(figure.Angle == 0 ? 2.5 : 3.5, figure.Size);
            });
            Assert.All(notes.OfType<Label>().Where(l => l.Anchor.X < 0 || l.Text.StartsWith("SOFFIT")), l => Assert.Equal(3.5, l.Size));
            var rules = dims.Select(d => Bounds.Of(new[] { view.Transform.ToPaper(d.From), view.Transform.ToPaper(d.To) })).ToList();
            if (type.Cap != null)
                rules.Add(Bounds.Of(view.Scene.Layers.Single(l => l.Id == "cap").Primitives.OfType<Polyline>()
                    .Where(l => l.Points.Count == 2).Last().Points.Select(view.Transform.ToPaper)));
            Assert.Contains(notes.OfType<Label>(), l => l.Text.StartsWith("CUT-OFF"));
            var labels = notes.OfType<Label>().Where(l => l.Anchor.X < 0 || l.Text.StartsWith("SOFFIT"))
                .Concat(notes.OfType<Dimension>().Where(d => d.From.X == d.To.X && d.From.X < 0)
                    .Select(d => d.Parts(view.Transform.View).OfType<Label>().Single()));
            var boxes = new List<(string Name, Bounds Box)>();
            foreach (var label in labels)
            {
                var box = RebarXSheet2Tests.OnPaper(view, label, Font);
                // Discard the descent of these capitals and digits, also after a quarter turn.
                double descent = Label.DescentPerEm * label.Em;
                box = label.Angle == 0 ? new Bounds(box.MinX, box.MinY + descent, box.MaxX, box.MaxY)
                                       : new Bounds(box.MinX, box.MinY, box.MaxX - descent, box.MaxY);
                Assert.True(view.Paper.Contains(box), id + " " + label.Text + " outside " + view.Paper);
                Assert.DoesNotContain(rules, line => line.Intersects(box));
                boxes.Add((label.Text, box));
            }
            foreach (var layer in view.Scene.Layers.Where(l => l.Id == "section-cut" || l.Id.StartsWith("detail-box.")))
                foreach (var line in layer.Primitives.OfType<Polyline>().Where(l => l.Closed || l.Bounds.MaxX < 0))
                {
                    var points = line.Points.Select(view.Transform.ToPaper).ToArray();
                    if (!line.Closed) boxes.Add((layer.Id, Bounds.Of(points)));
                    else
                    {
                        // Follow the printed dashes continuously round the detail box.
                        var pattern = LinePattern.Dip(line.Stroke.Kind);
                        double dash = pattern[0] * 25.4 / 96, period = dash + pattern[1] * 25.4 / 96, start = 0;
                        for (int j = 0; j < points.Length; j++)
                        {
                            Point2 a = points[j], b = points[(j + 1) % points.Length];
                            double dx = b.X - a.X, dy = b.Y - a.Y, span = Math.Sqrt(dx * dx + dy * dy);
                            Point2 At(double d) => new Point2(a.X + d * dx / span, a.Y + d * dy / span);
                            for (double d = -(start % period); d < span; d += period)
                                if (d + dash > 0)
                                    boxes.Add((layer.Id, Bounds.Of(new[] { At(Math.Max(d, 0)), At(Math.Min(d + dash, span)) })));
                            start += span;
                        }
                    }
                }
            // The cap's break lines, each straight piece of them: one through a level's minus would strike it out.
            foreach (var line in view.Scene.Layers.Where(l => l.Id == "cap").SelectMany(l => l.Primitives).OfType<Polyline>().Where(l => l.Points.Count == 6))
            {
                var points = line.Points.Select(view.Transform.ToPaper).ToArray();
                for (int j = 1; j < points.Length; j++) boxes.Add(("cap's break", Bounds.Of(new[] { points[j - 1], points[j] })));
            }
            for (int i = 0; i < boxes.Count; i++)
                foreach (var b in boxes.Skip(i + 1))
                {
                    var a = boxes[i];
                    if (a.Name == b.Name && (a.Name.StartsWith("detail-box.") || a.Name == "cap's break")) continue;
                    if (a.Box.Intersects(b.Box))
                        Assert.Fail(id + " " + a.Name + " " + a.Box + " meets " + b.Name + " " + b.Box);
                }
        }
    }
}
