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
        internal static readonly TrueTypeFont Font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(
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

        internal static IReadOnlyList<PileTypeSchedule> Types(int number)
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
                new PilePreferences(12000, 60, 60, 30, 100, cover: 75, projection: 40, embedment: 75, bottomCover: 100, roundAsCode: round),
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
                Assert.Contains("SPIRAL H12 @" + pitch + " \u00B7 9000", Notes(sheet.Find("elevation")).OfType<Dimension>().Select(d => d.Text));
            else if (view == "section-A")
                Assert.Contains("H12 @" + pitch, Labels(sheet.Find(view).Scene));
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
            texts.AddRange(Notes(PileBottomTests.Sheet(type).Find("elevation")).OfType<Dimension>().Select(d => d.Text));
            Assert.Contains("SPIRAL H12 @150 \u00B7 8940", texts);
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

        /// <summary>The choice a type is drawn by, as its Settings hand it on.</summary>
        private static PileTypeSchedule By(PileTypeSchedule type, ZoneLengths way)
        {
            typeof(PileTypeSchedule).GetProperty(nameof(PileTypeSchedule.ZoneLengths)).SetValue(type, way);
            return type;
        }

        /// <summary>Each entered interval keeps its length and the steel that actually runs there, in one line (#2520).</summary>
        [Theory]
        [InlineData(5, "SPIRAL H12 @100 \u00B7 3000|SPIRAL H12 @150 \u00B7 6000|LONGITUDINAL 12 H25 \u00B7 9000|RING H20 @2000 \u00B7 9000")]
        [InlineData(6, "SPIRAL H12 @150 \u00B7 9000|LONGITUDINAL 12 H25 \u00B7 9000|RING H20 @1000 \u00B7 3000|RING H20 @2000 \u00B7 6000")]
        [InlineData(10, "SPIRAL H12 @150 \u00B7 9000|LONGITUDINAL 12 H25 \u00B7 9000|RING H20 @2000 \u00B7 9000")]
        [InlineData(11, "SPIRAL H12 @100 \u00B7 3000|SPIRAL H12 @150 \u00B7 3000|SPIRAL H12 @100 \u00B7 3000|LONGITUDINAL 12 H25 \u00B7 4500|LONGITUDINAL 6 H25 \u00B7 4500|RING H20 @2000 \u00B7 9000")]
        [InlineData(16, "SPIRAL H16 @150 \u00B7 20900|SPIRAL H12 @150 \u00B7 4000|LONGITUDINAL 13\u00D72H32 \u00B7 20900|LONGITUDINAL 13 H32 \u00B7 4000|RING H20 @2000 \u00B7 24900")]
        [InlineData(24, "SPIRAL H12 @150 \u00B7 27400|LONGITUDINAL 12\u00D72H25 \u00B7 20500|1400|LONGITUDINAL 12\u00D72H25 \u00B7 5500|RING H20 @2000 \u00B7 27400")]
        public void Zones(int number, string words)
        {
            var type = Types(number).Single();
            var view = PileBottomTests.Sheet(type).Find("elevation");
            var dims = Notes(view).OfType<Dimension>().Where(d => d.From.X == d.To.X && d.From.X < 0 && d.Offset == 0).ToArray();
            Assert.Equal(words, string.Join("|", dims.Select(d => d.Text)));
            var lines = dims.Select(d => Math.Round((-1000 * d.From.X - type.Row.Diameter / 2) / view.Transform.Ratio, 1)).Distinct();
            Assert.Equal(new[] { 11.8, 22.1, 32.4 }, lines);
            var marks = Notes(view).OfType<Polyline>().Where(p => p.Closed && p.Points.Count == 3 && p.Points[0].X < 0).ToArray();
            var top = Assert.Single(marks);
            Assert.Equal(5, (-1000 * top.Points[0].X - type.Row.Diameter / 2) / view.Transform.Ratio, 6);
            // Too short for the two in one line, a zone keeps its steel beside its length.
            Assert.Equal(number == 24 ? new[] { "12\u00D72H25" } : new string[0], Notes(view).OfType<Label>().Where(l => l.Angle != 0).Select(l => l.Text));
            foreach (var dim in dims)
                Assert.EndsWith(DetailParts.Length(Math.Abs(dim.From.Y - dim.To.Y) * 1000), dim.Text);
            Assert.DoesNotContain(Notes(view).OfType<Label>(), l => l.Text.StartsWith("CUT-OFF"));
            Assert.Single(Notes(view).OfType<Dimension>(), d => d.Offset < 0 && d.Text == "75");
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
            var dims = Notes(view).OfType<Dimension>().Where(d => d.From.X == d.To.X && d.From.X < 0 && d.Offset == 0).ToArray();
            Check(type, "ten");
            Assert.Equal(12, dims.Length);
            Assert.All(dims.Skip(1).Take(2), d => Assert.True(d.TextAt.HasValue));
            var figures = dims.Skip(1).Take(2).Select(d => d.Parts(view.Transform.View).OfType<Label>().Single())
                .Select(l => RebarXSheet2Tests.OnPaper(view, l, Font)).ToArray();
            Assert.True(figures[0].MaxY - dims[1].Size > figures[1].MaxY);
            // The 6 m zones have room for all the words; the six of about 3 m keep the steel and the length.
            Assert.Equal(2, dims.Count(d => d.Text == "SPIRAL H12 @100 \u00B7 6000"));
            Assert.Equal(6, dims.Count(d => d.Text.StartsWith("H12 @100 \u00B7 ")));
        }

        private static PileTypeSchedule Example(int diameter, int cage, int[] ends, int main = 0, bool cap = false, int rings = 0, double embedment = 150, int thickness = 500, int secondPitch = 100)
        {
            var project = new PileProject(new PilePreferences(12000, 60, 60, 30, 100, cover: 75, projection: 40,
                embedment: embedment, bottomCover: 100, ringDistribution: RingDistribution.FromTop),
                new[] { new PileTypeRow(0, "P1", diameter, 75, cage, 1) },
                main == 0 ? new[] { new LongitudinalZoneRow(0, "P1", 0, cage, 12, 25) }
                          : new[] { new LongitudinalZoneRow(0, "P1", 0, main, 12, 25), new LongitudinalZoneRow(1, "P1", main, cage, 6, 25) },
                ends.Select((end, i) => new SpiralZoneRow(i, "P1", i == 0 ? 0 : ends[i - 1], end, 12, i == 1 ? secondPitch : 100)).ToArray(),
                new[] { new RingZoneRow(0, "P1", 0, rings == 0 ? cage : rings, 20, 2000) },
                new[] { new PileRow(0, "A", "P1", 1000, 2000, -2, -2.1 - cage / 1000.0, cap: cap ? "C" : null) },
                cap ? new[] { new PileCapRow(0, "C", thickness) } : null);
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
        [InlineData("soffit A")]
        [InlineData("soffit B")]
        [InlineData("pushed")]
        [InlineData("short after a figure")]
        [InlineData("short after joined")]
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
                // The first zone's figure goes under the soffit, into the second zone.
                // A flat length right under an upright one.
                "short after a figure" => Example(1200, 18000, new[] { 400, 450, 18000 }),
                "short after joined" => Example(1200, 18000, new[] { 1500, 1550, 18000 }),
                "soffit A" => Example(600, 9000, new[] { 300, 600, 9000 }, cap: true, embedment: 100, thickness: 3500, secondPitch: 150),
                "soffit B" => Example(600, 30000, new[] { 100, 800, 30000 }, cap: true, embedment: 300, thickness: 3500, secondPitch: 150),
                "pushed" => Example(600, 30000, new[] { 100, 800, 30000 }, cap: true, embedment: 100),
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
            var words = Notes(view).OfType<Dimension>().Single(d => d.Text.StartsWith("SPIRAL H")).Parts(view.Transform.View).OfType<Label>().Single();
            Assert.True(view.Transform.ToPaper(line.Points.Last()).X > RebarXSheet2Tests.OnPaper(view, words, Font).MaxX);
        }

        /// <summary>Prefer the gap above the figure and use the lower gap when that is the only one.</summary>
        [Fact]
        public void WordPlacement()
        {
            // A 1.2 m zone of bars has no room for its length on the same line. Beside the spiral's 600, its words go under that figure.
            double At(int main) => -1000 * Notes(PileBottomTests.Sheet(Example(1200, 18000, new[] { 600, 18000 }, main)).Find("elevation"))
                .OfType<Label>().Single(l => l.Text == "12 H25").Anchor.Y;
            Assert.InRange(At(1000), 650, 750);
            Assert.InRange(At(1200), 650, 750);
            // The lowest spiral zone's 500 stands at 17.75 m, so the lowest 1 m of bars have their words over it, not at their middle, 17.5 m.
            double above = -1000 * Notes(PileBottomTests.Sheet(Example(1200, 18000, new[] { 17500, 18000 }, 17000)).Find("elevation"))
                .OfType<Label>().Single(l => l.Text == "6 H25").Anchor.Y;
            Assert.InRange(above, 17250, 17400);
        }

        private static void Check(PileTypeSchedule type, string id)
        {
            Check(type, id, ZoneLengths.InTheLine);
            Check(type, id, ZoneLengths.BesideTheLine);
        }

        /// <summary>In a break of the line (#2520) the words are the same, centred in a gap as wide as they are and 1 mm more each side.</summary>
        [Fact]
        public void Words_in_a_break_of_the_line()
        {
            Dimension[] Chain(ZoneLengths way) => Notes(PileBottomTests.Sheet(By(Types(24).Single(), way)).Find("elevation")).OfType<Dimension>()
                .Where(d => d.From.X == d.To.X && d.From.X < 0 && d.Offset == 0).ToArray();
            Dimension[] beside = Chain(ZoneLengths.BesideTheLine), inside = Chain(ZoneLengths.InTheLine);
            Assert.Equal(beside.Select(d => d.Text), inside.Select(d => d.Text));
            Assert.All(beside, d => Assert.Equal(0, d.LineBreak));
            Assert.All(inside, d => Assert.Equal(d.Text == "1400" ? 0 : SheetFont.Width(Font)(d.Text) * d.Size / Label.CapHeightPerEm + 2, d.LineBreak, 6));
        }

        /// <summary>Under a cap no zone's words touch the soffit's line, which a pile set 1000 deep in its cap brings down on them.</summary>
        [Theory]
        [InlineData(150)]
        [InlineData(1000)]
        [InlineData(1000, 2600, 1800)]
        [InlineData(1000, 2600, 600, 30000)]
        [InlineData(1500, 1400, 600, 9000)]
        [InlineData(1000, 900, 600, 9000)]
        [InlineData(1000, 2000)]
        [InlineData(1000, 2200)]
        [InlineData(1000, 1200)]
        [InlineData(500, 900)]
        [InlineData(150, 300)]
        public void Words_clear_of_the_soffit(double embedment, int first = 4000, int diameter = 1200, int cage = 18000)
        {
            var type = PileSchedule.Build(new PileProject(new PilePreferences(12000, 60, 60, 30, 100, cover: 75, projection: 40, embedment: embedment, bottomCover: 100),
                new[] { new PileTypeRow(0, "P1", diameter, 75, cage, 1) }, new[] { new LongitudinalZoneRow(0, "P1", 0, cage, 12, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, first, 12, 100), new SpiralZoneRow(1, "P1", first, cage, 12, 150) },
                new[] { new RingZoneRow(0, "P1", 0, cage, 20, 2000) }, new[] { new PileRow(0, "A", "P1", 1000, 2000, -2, -2.1 - cage / 1000.0, cap: "C") },
                new[] { new PileCapRow(0, "C", diameter == 1800 ? 3500 : 2500) })).Types.Single();
            foreach (ZoneLengths way in new[] { ZoneLengths.BesideTheLine, ZoneLengths.InTheLine })
            {
                var view = PileBottomTests.Sheet(By(type, way)).Find("elevation");
                double soffit = view.Transform.ToPaper(new Point2(0, -embedment / 1000)).Y;
                var words = Notes(view).OfType<Dimension>().Where(d => d.From.X == d.To.X && d.From.X < 0 && d.Offset == 0)
                    .SelectMany(d => d.Parts(view.Transform.View).OfType<Label>()).Concat(Notes(view).OfType<Label>().Where(l => l.Angle != 0)).ToArray();
                Assert.True(words.Length >= 4);
                // The words move down the zone rather than go (#2520).
                if (first == 2600 || first < 1500 && cage == 9000) Assert.Contains(words, l => l.Text.Contains("H12 @100"));
                if (first == 4000) Assert.Contains(words, l => l.Text == (embedment == 1000 ? "H12 @100 \u00B7 4000" : "SPIRAL H12 @100 \u00B7 4000"));
                Assert.All(words, l =>
                {
                    Bounds box = RebarXSheet2Tests.OnPaper(view, l, Font);
                    Assert.True(box.MaxY < soffit - 0.5 || box.MinY > soffit + 0.5, way + " " + l.Text);
                });
            }
        }

        internal static void Check(PileTypeSchedule type, string id, ZoneLengths way)
        {
            By(type, way);
            var sheet = PileBottomTests.Sheet(type);
            var view = sheet.Find("elevation");
            if (id == "10" || id == "1800")
                Assert.Contains(sheet.Find("main-bars").Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>(), l => l.Text == "MAIN BARS");
            if (id.Length == 2 || id.Contains("-"))
            {
                // Case 12's third pile and the longer capped piles have less room for the pair.
                bool enlarged = id switch
                {
                    "01" or "03" or "04" or "05" or "06" or "07" or "08" or "09" or "11" or "15" or "17" or "20" => true,
                    "12" => type.Row.Diameter != 1500,
                    "600-6000-" or "600-6000-1500" or "600-18000-" or "600-18000-1500" or "600-30000-" => true,
                    "1200-6000-" or "1200-6000-1500" or "1200-18000-" or "1200-30000-" => true,
                    _ => false
                };
                // The 170 mm title column leaves the longer 2500 piles less width for the pair.
                bool wide = id.StartsWith("2500-") && !id.StartsWith("2500-6000-");
                double scale = 1000.0 / (enlarged ? 15 : wide ? 25 : 20);
                Assert.Equal(scale, sheet.Find("detail-pile-head").Transform.Scale);
                Assert.Equal(scale, sheet.Find("detail-pile-toe").Transform.Scale);
                double section = type.Row.Diameter >= 2150 || id == "10" || id == "1800-6000-1500" ? 20 : 10;
                Assert.All(sheet.Viewports.Where(v => v.Id.StartsWith("section-") || v.Id.StartsWith("details-")),
                           v => Assert.True(v.Transform.Ratio <= section, id + " " + v.Id));
            }
            var notes = Notes(view).ToArray();
            var dims = notes.OfType<Dimension>().Where(d => d.From.X == d.To.X && d.From.X < 0 && d.Offset == 0).ToArray();
            if (id == "rings")
            {
                Assert.EndsWith("11900", dims.Last().Text);
                // The first ring is 75 mm below cut-off. The sixth is the lowest steel.
                Assert.Equal(10075, type.Rings.Max(r => r.At), 6);
                Assert.Equal(-10.075, dims.Last().To.Y, 6);
            }
            var texts = notes.OfType<Label>().Select(l => l.Text).ToArray();
            if (id == "unknown" || id == "high")
            {
                Assert.Contains(sheet.Find("detail-pile-toe").Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>(), l => l.Text == "CAGE BOTTOM −11.000");
                Assert.DoesNotContain(texts, s => s.StartsWith("TOE", StringComparison.Ordinal));
            }
            if (id == "range")
                Assert.Contains("TOE −15.000\nTO −16.500", texts);
            if (id == "700") Assert.DoesNotContain(notes.OfType<Label>(), l => l.Text == "LONGITUDINAL 12 H25");
            if (id == "700") Assert.DoesNotContain(dims, d => d.Text == "LONGITUDINAL 12 H25 \u00B7 2500");
            if (id == "short")
            {
                // Down the line in their zones' order, a text height apart, each in its zone or tied to it by a leader (#1429).
                var figures = dims.Where(d => d.Text == "100").OrderByDescending(d => d.From.Y).Select(d => view.Transform.ToPaper(d.TextAt.Value).Y).ToArray();
                Assert.Equal(3, figures.Length);
                for (int i = 1; i < 3; i++) Assert.True(figures[i - 1] - figures[i] >= 3.2 - 1e-6);
                var errors = new List<string>();
                SmallPaperTests.CheckZoneLeaders(id, view, errors);
                Assert.Empty(errors);
            }
            Assert.All(dims, d =>
            {
                var figure = d.Parts(view.Transform.View).OfType<Label>().Single();
                Assert.Equal(SizeUnit.Paper, figure.Unit);
                Assert.Equal(figure.Angle == 0 ? 2.5 : 3.5, figure.Size);
            });
            Assert.All(notes.OfType<Label>().Where(l => l.Anchor.X < 0 || l.Text.StartsWith("SOFFIT")), l => Assert.Equal(l.Angle == 0 ? 3.5 : 2.5, l.Size));
            // The dimension lines as drawn: whole, or the two pieces beside a break.
            var rules = dims.SelectMany(d => d.Parts(view.Transform.View).OfType<Polyline>())
                .Where(l => l.Points[0].X == l.Points[1].X).Select(l => Bounds.Of(l.Points.Select(view.Transform.ToPaper))).ToList();
            if (type.Cap != null)
                rules.Add(Bounds.Of(view.Scene.Layers.Single(l => l.Id == "cap").Primitives.OfType<Polyline>()
                    .Where(l => l.Points.Count == 2).Last().Points.Select(view.Transform.ToPaper)));
            if (id == "soffit A" || id == "soffit B")
            {
                var letter = Assert.Single(notes.OfType<Label>(), l => l.Anchor.X < 0 && l.Text == id.Last().ToString());
                var box = RebarXSheet2Tests.OnPaper(view, letter, Font);
                double soffit = rules.Last().MinY;
                Assert.Equal(view.Transform.ToPaper(new Point2(0, -type.Cap.Embedment / 1000)).Y, soffit, 6);
                Assert.True(box.MaxY <= soffit - 1 || box.MinY + Label.DescentPerEm * letter.Em >= soffit + 1, id);
            }
            // The lines out to the dimension lines, which stop short of the words.
            rules.AddRange(notes.OfType<Polyline>().Where(l => l.Points.Count == 2 && l.Points[0].Y == l.Points[1].Y && l.Points[0].X < 0 && l.Points[1].X < 0)
                .Select(l => Bounds.Of(l.Points.Select(view.Transform.ToPaper))));
            var cut = type.Cap == null ? view : sheet.Find("detail-pile-head");
            Assert.Contains(cut.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>(), l => l.Text.StartsWith("CUT-OFF"));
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
                Assert.True(!rules.Any(line => line.Intersects(box)), $"{id} {label.Text} {box} meets {rules.FirstOrDefault(line => line.Intersects(box))}");
                boxes.Add((label.Text, box));
            }
            foreach (var layer in view.Scene.Layers.Where(l => l.Id == "section-cut" || l.Id.StartsWith("detail-box.")))
                foreach (var line in layer.Primitives.OfType<Polyline>().Where(l => l.Closed || l.Stroke.Kind == LineKind.Dashed || l.Bounds.MaxX < 0))
                {
                    var points = line.Points.Select(view.Transform.ToPaper).ToArray();
                    if (!line.Closed && line.Stroke.Kind != LineKind.Dashed) boxes.Add((layer.Id, Bounds.Of(points)));
                    else
                    {
                        // Follow the printed dashes continuously round the detail box.
                        var pattern = LinePattern.Dip(line.Stroke.Kind);
                        double dash = pattern[0] * 25.4 / 96, period = dash + pattern[1] * 25.4 / 96, start = 0;
                        for (int j = 0; j < points.Length - (line.Closed ? 0 : 1); j++)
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
