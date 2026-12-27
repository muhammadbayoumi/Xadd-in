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
            using (var projects = new Projects(new IProduct[] { new RebarXProduct(() => DateTimeOffset.UtcNow) },
                new ProjectFiles(), new Hasher(), reader, reader, () => DateTimeOffset.UtcNow, TimeSpan.Zero))
            {
                var opened = Task.Run(() => projects.OpenAsync(Directory.GetFiles(folder, "*.xlsx").Single())).Result;
                Assert.True(opened.Problem == FileProblem.None, reader.Failure?.ToString() ?? opened.Reason);
                return PileSchedule.Build(PileInput.Read(opened.Project.Edits.Current).Project).Types;
            }
        }

        private static IEnumerable<Primitive> Notes(Viewport view) =>
            view.Scene.Layers.Single(l => l.Id == "annotation").Primitives;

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
            Assert.Equal(12, dims.Length);
            Assert.All(dims.Skip(1).Take(2), d => Assert.True(d.TextAt.HasValue));
            var figures = dims.Skip(1).Take(2).Select(d => d.Parts(view.Transform.View).OfType<Label>().Single())
                .Select(l => RebarXSheet2Tests.OnPaper(view, l, Font)).ToArray();
            Assert.True(figures[0].MaxY - dims[1].Size > figures[1].MaxY);
            Assert.Equal(8, Notes(view).OfType<Label>().Count(l => l.Text == "SPIRAL H12 @100"));
        }

        private static void Check(PileTypeSchedule type, string id)
        {
            var sheet = PileBottomTests.Sheet(type);
            var view = sheet.Find("elevation");
            Assert.Equal(id == "20" ? 25 : 20, sheet.Find("detail-pile-head").Transform.Ratio);
            Assert.Equal(id == "20" ? 25 : 20, sheet.Find("detail-pile-toe").Transform.Ratio);
            double section = type.Row.Diameter >= 2150 || id == "10" || id == "1800-6000-1500" ? 20 : 10;
            Assert.All(sheet.Viewports.Where(v => v.Id.StartsWith("section-") || v.Id.StartsWith("details-")),
                       v => Assert.True(v.Transform.Ratio <= section, id + " " + v.Id));
            var notes = Notes(view).ToArray();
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
