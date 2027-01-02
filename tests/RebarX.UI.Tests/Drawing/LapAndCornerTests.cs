using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using mbi.platform;
using mbi.platform.drawing;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using Xunit;

namespace RebarX.UI.Tests.Drawing
{
    public partial class SectionsSheetTests
    {
        [Fact]
        public async Task Every_section_mark_remains_on_the_elevation_or_in_details()
        {
            var issues = new List<string>();
            var report = new List<string>();
            for (int n = 1; n <= 27; n++)
            foreach (var type in PileSchedule.Build(mbi.rebarx.ui.PileInput.Read(await SheetTextFitTests.Book(n)).Project).Types)
            {
                string id = $"{n:00}-{type.Mark}";
                var layouts = Layouts(type);
                var views = layouts.SelectMany(l => l.Viewports(type, "test")).ToArray();
                var sections = views.Where(v => v.Id.StartsWith("section-")).ToArray();
                var other = views.Except(sections).Select(v => v.Scene).ToList();
                if (n != 13 && n != 18)
                    other.AddRange(Sheet2(type,ProjectSheets.ScheduleOf(SheetSize.A1, type)).Viewports.Where(v => !v.Id.StartsWith("section-")).Select(v => v.Scene));
                var pane = ElevationScene.InPane(type,"v1");
                var marks = sections.SelectMany(v => v.Scene.Layers.Single(l => l.Id == "callouts").Primitives.OfType<Marker>()).Select(m => m.Entity.Key).Distinct();
                bool Named(IEnumerable<Scene> scenes, string mark) => scenes.SelectMany(sc => sc.Layers).SelectMany(l => l.Primitives).OfType<Label>()
                    .Any(l => System.Text.RegularExpressions.Regex.IsMatch(l.Text, @"\([^)]*\b" + BarLabels.Number(mark) + @"\b[^)]*\)"));
                foreach (string mark in marks)
                {
                    if (!Named(new[] {pane}, mark)) issues.Add(id + " pane " + mark);
                    if (n != 13 && n != 18 && !Named(other, mark)) issues.Add(id + " sheet " + mark);
                }
                foreach (var v in sections)
                    report.Add($"{id} {v.Id} 1:{v.Transform.Ratio} {v.Paper.Width:0.0}mm " +
                        string.Join("|", v.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().Select(l => l.Text)));
                foreach (var view in views.Except(sections))
                foreach (var d in view.Scene.Layers.SelectMany(l => l.Primitives).OfType<Dimension>().Where(d => d.Text.StartsWith("LAP ")))
                {
                    var bar = type.Bars.Single(b => b.Mark == d.Entity.Key);
                    report.Add($"{id} {d.Entity.Key} 1:{view.Transform.Ratio} pitch {bar.B} {(d.Offset > 0 ? "above" : "below")} {(d.TextShift != 0 ? "outside" : "inside")} {d.Text}");
                }
                if (Environment.GetEnvironmentVariable("REBARX_GALLERY") == "3114")
                    System.IO.File.WriteAllLines("../../case-layout.txt",report.Concat(issues));
            }
            Assert.True(issues.Count == 0, string.Join("\n",issues));
        }

        [Theory]
        [InlineData(16, true)]
        [InlineData(1, false)]
        public async Task Lap_uses_the_chord_and_clear_witnesses(int n, bool above)
        {
            var type = PileSchedule.Build(mbi.rebarx.ui.PileInput.Read(await SheetTextFitTests.Book(n)).Project).Types.First();
            var item = Layouts(type).SelectMany(l => l.AllDetails).First(i => i.Kind == DetailKind.Spiral && DetailsScene.Geometry(type, i).Lap > 0);
            CheckLap(DetailsScene.Draw(type, new[] { item }, above ? 10 : 25, "test"), above ? 10 : 25, above);
        }

        [Fact]
        public void Lap_past_a_turn_reverses_the_chord_and_keeps_the_full_angle()
        {
            var type = RebarXSheet2Tests.Type(500, 9000,
                new[] { new LongitudinalZoneRow(0,"P1",0,9000,6,16) },
                new[] { new SpiralZoneRow(0,"P1",0,9000,25,150) }, rings: Array.Empty<RingZoneRow>());
            var item = new DetailItem(DetailKind.Spiral,type.SpiralZones.Single(),0);
            var scene = DetailsScene.Draw(type,new[] { item },10,"test");
            var all = scene.Layers.SelectMany(l => l.Primitives);
            var note = Assert.Single(all.OfType<Label>(), l => l.Text.StartsWith("ANGLE "));
            var bar = type.Bars.First(b => b.Mark == note.Entity.Key);
            double turn = Math.Sqrt(Math.Pow(Math.PI*(bar.A.Value - bar.Bar),2) + 150*150);
            double angle = 360 * 1500 / turn;
            Assert.True(angle > 360);
            Assert.Contains(angle.ToString("0.00",System.Globalization.CultureInfo.InvariantCulture) + "°",note.Text);
            Assert.InRange(note.Angle, 0.001, Math.PI/2);
            Assert.Contains(all.OfType<Dimension>(),d => d.Text == "LAP 1500 mm (60d)");
            CheckLap(scene,10,false);
        }

        private static void CheckLap(Scene scene, double scale, bool? above)
        {
            var all = scene.Layers.SelectMany(l => l.Primitives).ToArray();
            var dim = Assert.Single(all.OfType<Dimension>(), d => d.Text.StartsWith("LAP "));
            var ground = Assert.Single(all.OfType<Polygon>());
            Assert.Equal(1, ground.Opacity);
            Assert.Equal(DrawingRoles.Paper,ground.FillRole);
            var steel = scene.Layers.First().Primitives.Cast<Polyline>().ToArray();
            var main = steel.TakeWhile((p, i) => i == 0 || p.Points.First() == steel[i-1].Points.Last()).ToArray();
            var end = main.Last().Points.Last();
            var start = steel[main.Length].Points.First();
            var note = Assert.Single(all.OfType<Label>(), l => l.Text.StartsWith("ANGLE "));
            var paper = PaperTransform.AtRatio(new Bounds(0,0,500,500), scale, 1, default);
            var parts = dim.Parts(paper.View);
            var title = parts.OfType<Label>().Single();
            Near(title.Angle, note.Angle);
            Near(RebarXSheet2.UnderDimensionMm, note.Size);
            double u = Math.Cos(note.Angle), v = Math.Sin(note.Angle);
            double X(Point2 p) => p.X*u + p.Y*v;
            double Y(Point2 p) => p.Y*u - p.X*v;
            double bar = steel.First(p => p.Stroke.Kind == LineKind.Solid).Stroke.Width * scale / 1000;
            var a = new Point2(start.X, start.Y + bar + 0.0004 * scale);
            Assert.InRange(Math.Abs(Y(a)-Y(end)),0,bar * 0.1);
            if (above.HasValue) Assert.Equal(above.Value, dim.Offset > 0);
            var witnesses = scene.Layers[1].Primitives.OfType<Polyline>()
                .Where(p => p.Points.Count == 2 && p.Entity == dim.Entity && p.Points.First().Y != p.Points.Last().Y)
                .OrderBy(p => X(p.Points.First())).ToArray();
            Assert.True(witnesses.Length >= 2);
            foreach (var w in witnesses)
                Near(X(w.Points.First()), X(w.Points.Last()));
            var left = X(end) < X(a);
            Near(X(end), X((left ? witnesses.First() : witnesses.Last()).Points.First()));
            Near(X(end), X(left ? dim.From : dim.To));
            Near(Y(end), Y(dim.From));
            Assert.InRange(Math.Abs(X(a)-X((left ? witnesses.Last() : witnesses.First()).Points.First())), 0, bar * 0.1);
            Assert.DoesNotContain(scene.Layers[1].Primitives.OfType<Polyline>(), l => l.Points.Count == 2 && l.Entity != dim.Entity);
            Assert.True(Y(title.Anchor) > Y(note.Anchor));
            foreach (var label in new[] { title, note })
            {
                Assert.InRange(X(label.Anchor), ground.Outer.Min(X), ground.Outer.Max(X));
                Assert.InRange(Y(label.Anchor), ground.Outer.Min(Y), ground.Outer.Max(Y));
            }
            foreach (var path in steel)
            foreach (var p in path.Points)
            {
                double r = path.Stroke.Width * scale / 2000;
                if (path.Stroke.Kind == LineKind.Solid && X(p) >= ground.Outer.Min(X)-r && X(p) <= ground.Outer.Max(X)+r)
                    Assert.False(Y(p) >= ground.Outer.Min(Y)-r && Y(p) <= ground.Outer.Max(Y)+r);
                foreach (var w in witnesses)
                    if (Math.Abs(X(p)-X(w.Points.First())) < r)
                        Assert.False(Y(p) > w.Points.Min(Y)-r && Y(p) < w.Points.Max(Y)+r);
            }
            if (dim.Offset < 0)
                Assert.True(ground.Bounds.MaxY < scene.Layers[1].Primitives.OfType<Polyline>().Where(p => p.Points.Count > 2)
                    .Select(p => p.Bounds.MinY).DefaultIfEmpty(steel.Last().Points.Last().Y).Min());
        }

        private static void ClearLeaders(Scene scene, double ratio, string id)
        {
            var names = scene.Layers.Single(l => l.Id == "callouts").Primitives;
            var steel = scene.Layers.Where(l => l.Id.StartsWith("bar.")).SelectMany(l => l.Primitives).OfType<Marker>();
            var leaders = names.OfType<Polyline>().ToArray();
            var dots = names.OfType<Marker>().ToArray();
            double Cross(Point2 a, Point2 b, Point2 p) => (b.X-a.X)*(p.Y-a.Y)-(b.Y-a.Y)*(p.X-a.X);
            foreach (var line in leaders)
            {
                var a = line.Points.First();
                var b = line.Points.Last();
                double Gap(Point2 p)
                {
                    double dx = b.X-a.X, dy = b.Y-a.Y;
                    double t = Math.Max(0,Math.Min(1,((p.X-a.X)*dx + (p.Y-a.Y)*dy)/(dx*dx+dy*dy)));
                    return Math.Sqrt(Math.Pow(a.X+t*dx-p.X,2)+Math.Pow(a.Y+t*dy-p.Y,2));
                }
                foreach (var m in steel.Where(m => m.Point != a))
                    Assert.True(Gap(m.Point) >= m.Size/2, $"{id} {line.Entity.Key} crosses {m.Entity.Key}");
                foreach (var m in dots.Where(m => m.Entity != line.Entity))
                    Assert.True(Gap(m.Point) >= m.Size*ratio/2000, $"{id} {line.Entity.Key} crosses a dot");
                foreach (var other in leaders.Where(l => l != line))
                {
                    var c = other.Points.First();
                    var d = other.Points.Last();
                    Assert.False(Cross(a,b,c)*Cross(a,b,d) < 0 && Cross(c,d,a)*Cross(c,d,b) < 0, id);
                }
            }
        }

        [Fact]
        public async Task Section_corners_and_ring_counts_in_every_case()
        {
            for (int n = 1; n <= 27; n++)
            foreach (var type in PileSchedule.Build(mbi.rebarx.ui.PileInput.Read(await SheetTextFitTests.Book(n)).Project).Types)
            foreach (var layout in Layouts(type))
            {
                double ratio = layout.Ratio;
                if (n == 16) Assert.True(SectionUnits.Width(type, 10) <= 120);
                foreach (var unit in layout.Units)
                {
                    var scene = SectionScene.OnSheet(type, unit.Cut, ratio, "test");
                    ClearLeaders(scene,ratio,$"{n} {unit.Cut.Letter}");
                    var all = scene.Layers.SelectMany(l => l.Primitives).ToArray();
                    var labels = all.OfType<Label>().ToArray();
                    Assert.DoesNotContain(labels, l => l.Text.Contains("(") || l.Anchor == default);
                    Assert.Contains(labels, l => l.Size == RebarXSheet2.UnderDimensionMm && l.Anchor.Y > type.Row.Diameter / 2000);
                    var names = scene.Layers.Single(l => l.Id == "callouts").Primitives;
                    foreach (var arc in all.OfType<Arc>().Where(a => a.Stroke.Role != PileRoles.Concrete))
                    {
                        var bar = type.Bars.Single(b => b.Mark == arc.Entity.Key);
                        Near(Math.Max(0.5,bar.Bar / ratio), paperWidth(arc));
                        if (bar.Role == BarRole.Ring && unit.Cut.Ring != null)
                        {
                            var runs = DetailParts.CageRuns(type,unit.Cut.Ring).Where(r => r.Mark == bar.Mark &&
                                DetailItem.CageAt(type,r.Rings[0].At) == DetailItem.CageAt(type,unit.Cut.At));
                            foreach (var run in runs.Where(r => r.First != null))
                                Assert.Contains(labels,l => l.Entity == arc.Entity && l.Text.Contains("@" + run.First));
                        }
                        double paperWidth(Arc a) => a.Stroke.Unit == SizeUnit.World ? a.Stroke.Width * 1000 / ratio : a.Stroke.Width;
                        Assert.Contains(labels, l => l.Text == (bar.Role == BarRole.Ring ? "RING" : "SPIRAL"));
                    }
                    foreach (var line in names.OfType<Polyline>())
                    {
                        Assert.Equal(2, line.Points.Count);
                        var dot = names.OfType<Marker>().Single(m => m.Entity.Equals(line.Entity));
                        Assert.NotEqual(PileRoles.Annotation, dot.Role);
                        var words = names.OfType<Label>().Where(l => l.Entity.Equals(dot.Entity)).ToArray();
                        Assert.All(words, l => Assert.True(Math.Abs(l.Anchor.X) > 0 && Math.Abs(l.Anchor.Y) > 0));
                    }
                }
                foreach (var item in layout.AllDetails)
                {
                    var scene = DetailsScene.Draw(type, new[]{item}, ratio, "test");
                    if (item.Kind == DetailKind.Spiral)
                    {
                        if (DetailsScene.Geometry(type,item).Lap > 0) CheckLap(scene, ratio, null);
                        continue;
                    }
                    var labels = scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().ToArray();
                    foreach (var line in labels.Where(l => l.Text.StartsWith("(") && l.Text.Contains("L =")))
                    {
                        var mark = type.Bars.Single(b => b.Mark == line.Entity.Key);
                        int count = type.Rings.Count(r => r.Mark == mark.Mark && DetailItem.CageAt(type,r.At) == item.Cage(type));
                        Assert.StartsWith("(" + BarLabels.Number(mark.Mark) + ") " + count + " ", line.Text);
                        if (count < mark.PerPile) Assert.Contains(labels, l => l.Text == count + " OF " + mark.PerPile + " IN PILE");
                        foreach (var run in DetailParts.CageRuns(type,(RingZoneRow)item.Zone).Where(r => r.Mark == mark.Mark && r.First != null && DetailItem.CageAt(type,r.Rings[0].At) == item.Cage(type)))
                            Assert.Contains("@" + run.First, line.Text);
                    }
                }
            }
        }
    }
}
