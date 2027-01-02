using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using mbi.platform.drawing;
using mbi.rebarx.ui.drawing;
using mbi.platform.editing;
using mbi.platform.projects;
using mbi.platform.window;
using mbi.project.file;
using mbi.rebarx.pages;
using mbi.rebarx.project;
using mbi.rebarx.ui;
using mbi.window.core;
using mbi.window.pages;
using RebarX.Tests;
using RebarX.UI.Tests;
using Sheet = RebarX.UI.Tests.Sheet;
using Xunit;
using static mbi.rebarx.ui.RebarXTables;

namespace RebarX.Pages.Tests
{
    public class RebarXPropertiesTests
    {
        private static readonly NumberFormatInfo Numbers = NumberFormatInfo.InvariantInfo;

        internal static RebarXReads Case(int number, Action<RebarXReads, EditService> check = null)
        {
            string name = typeof(RebarXPropertiesTests).Assembly.GetManifestResourceNames().Single(n => n.StartsWith($"Cases/{number:00}-"));
            string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".xlsx");
            var host = new NoHost();
            try
            {
                using (var from = typeof(RebarXPropertiesTests).Assembly.GetManifestResourceStream(name))
                using (var to = File.Create(path)) from.CopyTo(to);
                var product = new RebarXProduct(() => DateTimeOffset.Now, SheetFontOfWindows.Read);
                using var projects = new Projects(new[] { product }, new ProjectFiles(), TextHasher.Instance, host, host, () => DateTimeOffset.Now, TimeSpan.Zero);
                var edits = projects.OpenAsync(path).Result.Project.Edits;
                var tables = edits.Current.Tables;
                var reads = All.ToDictionary(s => s, s => ReadResult.Of(tables[s.TableId]));
                var core = new RebarXReads(TextHasher.Instance, host, () => reads);
                check?.Invoke(core, edits);
                return core;
            }
            finally { File.Delete(path); }
        }

        internal static void CheckLap(GuideSketch sketch, double degrees)
        {
            var shapes = sketch.Scene.Layers.Single().Primitives;
            var ring = shapes.OfType<Arc>().Single(a => a.Stroke.Role == PileRoles.Spiral);
            var laps = shapes.OfType<Arc>().Where(a => a.Stroke.Role == PileRoles.Lap).ToList();
            Assert.Equal(degrees, laps.Sum(a => a.SweepAngle) * 180 / Math.PI, 5);
            Assert.All(laps, a =>
            {
                Assert.Equal(ring.Centre, a.Centre);
                Assert.Equal(ring.Radius - 8, a.Radius);
            });
            Assert.Equal(2, shapes.OfType<Polyline>().Count(l => l.Stroke.Role == "drawing.section-cut" && l.Points.Count == 2));
            Assert.Contains(shapes.OfType<Polyline>(), l => l.Stroke.Role == PileRoles.Lap);
            Assert.Equal(PrintPalette.ThickMm, sketch.Print.WeightMm(PileRoles.Lap));
        }

        internal static void CheckClearance(GuideSketch sketch)
        {
            var shapes = sketch.Scene.Layers.Single().Primitives;
            var width = SheetFont.Width(SheetFont.Read(out _));
            foreach (var label in shapes.OfType<Label>())
            {
                double w = width(label.Text) * label.Em, h = (Label.AscentPerEm + Label.DescentPerEm) * label.Em;
                var corner = label.BoxCorner(w, h, 1);
                double x = label.Anchor.X + corner.Across, y = label.Anchor.Y - corner.Down - h;
                if (label.Angle != 0)
                {
                    Assert.Equal(Math.PI / 2, label.Angle);
                    x = label.Anchor.X + corner.Down;
                    y = label.Anchor.Y + corner.Across;
                    (w, h) = (h, w);
                }
                Assert.InRange(x, 0, sketch.Width - w);
                Assert.InRange(y, 0, sketch.Height - h);
                // Conservative segment bounds, including a pixel for the stroke and two for clearance.
                void Clear(Point2 a, Point2 b) => Assert.True(Math.Max(a.X, b.X) < x - 3 || Math.Min(a.X, b.X) > x + w + 3 ||
                    Math.Max(a.Y, b.Y) < y - 3 || Math.Min(a.Y, b.Y) > y + h + 3, label.Text);
                bool Steel(StrokeStyle s) => s.Role == PileRoles.Spiral || s.Role == PileRoles.Lap || s.Role == "drawing.section-cut";
                foreach (var line in shapes.OfType<Polyline>().Where(l => Steel(l.Stroke)))
                    for (int i = 1; i < line.Points.Count; i++) Clear(line.Points[i - 1], line.Points[i]);
                foreach (var arc in shapes.OfType<Arc>().Where(a => Steel(a.Stroke)))
                {
                    Point2 At(double a) => new Point2(arc.Centre.X + arc.Radius * Math.Cos(a), arc.Centre.Y + arc.Radius * Math.Sin(a));
                    double step = arc.SweepAngle / 180;
                    for (int i = 0; i < 180; i++) Clear(At(arc.StartAngle + i * step), At(arc.StartAngle + (i + 1) * step));
                }
            }
        }

        [Fact]
        public void Notes_share_their_dimension_with_the_figure_on_the_other_side()
        {
            var shapes = Show(Case(16).Current, SpiralZones).Sections[1].Sketches[0].Scene.Layers.Single().Primitives;
            var labels = shapes.OfType<Label>();
            var diameter = labels.Single(l => l.Text == "A = 800");
            var centreline = labels.Single(l => l.Text == "CENTRELINE DIAMETER = 784 mm");
            var rise = labels.Single(l => l.Text == "729.46 RISE");
            var turns = labels.Single(l => l.Text.Contains("TURNS PER"));
            var lines = shapes.OfType<Polyline>().Where(l => l.Points.Count == 2);
            Assert.Contains(lines, l => l.Points[0].Y == l.Points[1].Y && l.Points[0].Y < diameter.Anchor.Y &&
                l.Points[0].Y > centreline.Anchor.Y && Math.Abs(l.Points[1].X - l.Points[0].X) == 144);
            Assert.Equal(diameter.Anchor.X, centreline.Anchor.X);
            Assert.Equal(Math.PI / 2, turns.Angle);
            Assert.Equal(rise.Anchor.Y, turns.Anchor.Y);
            Assert.Contains(lines, l => l.Points[0].X == l.Points[1].X && l.Points[0].X > rise.Anchor.X &&
                l.Points[0].X < turns.Anchor.X && Math.Abs(l.Points[1].Y - l.Points[0].Y) > 100);
            double ratio = RebarXSheet2.UnderDimensionMm / RebarXSheet2.TextMm;
            Assert.Equal(diameter.Size * ratio, centreline.Size, 6);
            Assert.Equal(rise.Size * ratio, turns.Size, 6);
        }

        [Theory]
        [InlineData(600, 75, 48)]
        [InlineData(3500, 150, 48)]
        [InlineData(1200, 600, 48)]
        [InlineData(600, 150, 150)]
        public void Selected_spiral_follows_the_scheduled_cut(int diameter, int pitch, int lap)
        {
            var read = Typed("Spiral lap", lap, (PileTypes, new[] { Sheet.Row("P1", diameter, 75, 9000, 1) }),
                (SpiralZones, new[] { Sheet.Row("P1", 1, 9000, 12, pitch) }));
            Assert.True(read.TryZone(SpiralZones.TableId, 0, out _, out var zone));
            var bar = zone.Placements.First().Bar;
            var sketch = Show(read, SpiralZones).Sections[1].Sketches[0];
            Assert.Equal(248, sketch.Width);
            var shapes = sketch.Scene.Layers.Single().Primitives;
            var steel = shapes.OfType<Polyline>().SkipWhile(l => l.Stroke.Role != PileRoles.Spiral)
                .TakeWhile(l => l.Stroke.Role == PileRoles.Spiral).ToArray();
            var points = steel.SelectMany(l => l.Points).ToArray();
            double scale = 144 / bar.A.Value;
            Assert.Equal(bar.A.Value - bar.Bar, (points.Max(p => p.X) - points.Min(p => p.X)) / scale, 5);
            Assert.Equal(pitch, 2 * (steel[1].Points[0].Y - steel[2].Points[0].Y) / scale, 5);
            Assert.Equal(bar.C.Value, (points.First().Y - points.Last().Y) / scale / pitch, 4);
            Assert.All(points, p => Assert.InRange(p.Y, 0, sketch.Height));
            var helix = new StockHelix(bar, zone.SpiralLap.Value);
            if (diameter == 3500)
            {
                var labels = shapes.OfType<Label>();
                var rise = labels.Single(l => l.Text.EndsWith(" RISE"));
                var turns = labels.Single(l => l.Text.EndsWith(" TURNS"));
                var stock = labels.Single(l => l.Text == "PER 12000 mm BAR");
                Assert.True(rise.Anchor.X < turns.Anchor.X && turns.Anchor.X < stock.Anchor.X);
                Assert.All(new[] { turns, stock }, note =>
                {
                    Assert.Equal(Math.PI / 2, note.Angle);
                    Assert.Equal(rise.Anchor.Y, note.Anchor.Y);
                });
            }
            if (lap == 150) Assert.True(helix.LapAngle > 360);
            CheckLap(sketch, helix.LapAngle);
            var following = shapes.OfType<Polyline>().SkipWhile(l => l.Stroke.Role != PileRoles.Lap)
                .TakeWhile(l => l.Stroke.Role == PileRoles.Lap || l.Stroke.Role == PileRoles.Spiral)
                .SelectMany(l => l.Points).ToArray();
            Assert.Equal(pitch, (following.First().Y - following.Last().Y) / scale, 5);
            Assert.Contains(helix.Rise.ToString("0.00", Numbers) + " RISE", sketch.Says);
            Assert.Contains(helix.LapAngle.ToString("0.00", Numbers) + "°", sketch.Says);
        }

        [Fact]
        public void Selected_spiral_shows_the_sheet_words_and_only_scheduled_ends()
        {
            var read = Case(16).Current;
            var top = Show(read, SpiralZones).Sections[1].Sketches;
            Assert.Contains("4.8631 TURNS PER 12000 mm BAR", top[0].Says);
            Assert.Contains("729.46 RISE", top[0].Says);
            Assert.Contains("ANGLE 116.71° · RISE 48.63 mm", top[0].Says);
            Assert.Contains("(03) H16", top[0].Caption);
            Assert.Contains(top, g => g.Caption.StartsWith("Head"));
            var bottom = Show(read, SpiralZones, 1).Sections[1].Sketches;
            Assert.Contains("(06) H12", bottom[0].Caption);
            Assert.Contains(bottom, g => g.Caption.StartsWith("Toe"));
            Assert.Single(Show(read, RingZones).Sections);
            Assert.Single(Show(Typed("Spiral end turns", "None"), SpiralZones).Sections[1].Sketches);
            Assert.Contains("11450 mm", Show(Case(1).Current, SpiralZones).Sections[1].Note);
        }

        [Fact]
        public void Selected_spiral_without_pitch_has_no_drawing()
        {
            var read = Typed(null, null, (SpiralZones, new[] { Sheet.Row("P1", 1, 9000, 12, null) }));
            var body = Show(read, SpiralZones);
            Assert.Single(body.Sections);
            Assert.NotNull(Of(body, "A, outer diameter"));
            Assert.NotNull(Of(body, "B, pitch"));
        }

        [Fact]
        public void Selected_spiral_keeps_cage_joints_separate_from_pile_ends()
        {
            var read = Typed("Spiral at a cage joint", "Closing turns",
                (PileTypes, new[] { Sheet.Row("P1", 1200, 75, 18000, 1) }),
                (LongitudinalZones, new[] { Sheet.Row("P1", 1, 18000, 12, 25) }),
                (SpiralZones, new[] { Sheet.Row("P1", 1, 18000, 12, 150) }),
                (RingZones, new[] { Sheet.Row("P1", 1, 18000, 20, 2000) }));
            Assert.Equal(new[] { "Head · Cage 01", "Lower joint · Cage 01", "Upper joint · Cage 02", "Toe · Cage 02" },
                Show(read, SpiralZones).Sections[1].Sketches.Skip(1).Select(g => g.Caption));
        }

        [Fact]
        public void A_lap_only_in_the_cap_keeps_its_facts_beside_the_single_cage_cut()
        {
            var read = Typed("Spiral into the pile cap", true, (SpiralZones, new[]
            {
                Sheet.Row("P1", 1, 150, 12, 150), Sheet.Row("P1", 2, 8850, 12, 150)
            }));
            var body = Show(read, SpiralZones);
            Assert.DoesNotContain("LAP", body.Sections[1].Sketches[0].Says);
            Assert.Equal("576 mm (48d)", Of(body, "Lap"));
            Assert.Equal("3.862 turns", Of(body, "C of a full bar"));
        }

        [Fact]
        public void A_lap_below_a_cage_of_one_bar_is_still_drawn()
        {
            // Case 7 has two cages. A zone that starts just above their joint takes one short bar in the first and laps in the second.
            var reads = Case(7).Current.Reads.ToDictionary(p => p.Key, p => p.Value);
            var type = Case(7).Current.Schedule.Types.Single();
            double joint = type.Cages[0].To, end = type.Cages.Last().To;
            int first = (int)(Math.Floor(joint / 100) * 100) - 300;
            reads[SpiralZones] = ReadResult.Of(Sheet.Read(SpiralZones, Sheet.Row(type.Mark, 1, first, 12, 150), Sheet.Row(type.Mark, 2, (int)end - first, 12, 150)));
            var read = RebarXRead.Of(reads, TextHasher.Instance);
            Assert.True(read.TryZone(SpiralZones.TableId, 1, out _, out var zone), string.Join(",", type.Cages.Select(c => c.From + "-" + c.To)));
            var cages = zone.Placements.Where(p => !p.InCap).GroupBy(p => (p.From, p.To)).Select(g => g.Sum(p => p.PerPile)).ToArray();
            Assert.Equal("1", cages[0].ToString() + (cages.Length > 1 && cages[1] > 1 ? "" : " alone"));
            Assert.Contains("LAP", Show(read, SpiralZones, 1).Sections[1].Sketches[0].Says);
        }

        [Fact]
        public void Selected_spiral_shorter_than_a_turn_is_whole_and_has_no_splice()
        {
            var read = Typed("Spiral end turns", "None", (SpiralZones, new[]
            {
                Sheet.Row("P1", 1, 150, 12, 150), Sheet.Row("P1", 2, 8850, 12, 150)
            }));
            Assert.True(read.TryZone(SpiralZones.TableId, 0, out _, out var zone));
            var bar = Assert.Single(zone.Placements).Bar;
            Assert.InRange(bar.C.Value, 0.01, 0.99);
            var sketch = Assert.Single(Show(read, SpiralZones).Sections[1].Sketches);
            Assert.DoesNotContain("LAP", sketch.Says);
            Assert.Null(Of(Show(read, SpiralZones), "Lap"));
            Assert.Null(Of(Show(read, SpiralZones), "C of a full bar"));
            Assert.Equal("1 × 1,575 mm", Of(Show(read, SpiralZones), "Bars"));
            var points = sketch.Scene.Layers.Single().Primitives.OfType<Polyline>()
                .Where(p => p.Stroke.Role == PileRoles.Spiral).SelectMany(p => p.Points).ToArray();
            Assert.Equal(bar.C.Value * bar.B.Value, (points.First().Y - points.Last().Y) * bar.A.Value / 144, 5);
        }

        private static string Page(TableSchema schema) =>
            schema == Piles ? "piles" : schema == PileTypes ? "pile-types" : schema == PileCaps ? "pile-caps" : "cage";

        // A row's Properties, as the page in front asks for them: one section of values, with no sketch of Help in it.
        private static FactsBody Show(RebarXRead read, TableSchema schema, int index = 0, NumberFormatInfo numbers = null)
        {
            var row = read.Reads[schema].Snapshot.Rows[index];
            var body = RebarXProperties.Of(read, Page(schema), new PageSelection(schema.TableId, row.Key, row.SheetRow), numbers ?? Numbers);
            Assert.Equal(FactsLook.Values, body.Look);
            var section = body.Sections[0];
            if (schema != SpiralZones) Assert.Single(body.Sections);
            else Assert.All(body.Sections.SelectMany(s => s.Sketches), CheckClearance);
            Assert.Empty(section.Sketches);
            return body;
        }

        private static IReadOnlyList<Fact> NumbersOf(FactsBody body) => body.Sections[0].Facts;

        private static string Values(FactsBody body) => string.Join("|", NumbersOf(body).Select(f => f.Value));

        [Fact]
        public void Simple_pile_and_its_three_zones()
        {
            var read = Case(1).Current;
            var spiral = Show(read, SpiralZones);
            Assert.Equal("Spiral zone 1 · P1", spiral.Title);
            Assert.Equal("From–to|Shape code|Bar on one turn|Turns|Spiral length|Bars|Bar marks",
                string.Join("|", spiral.Sections[0].Facts.Select(f => f.Name)));
            Assert.Equal("0–9,000 mm|77, helix|3,107.5 mm|62.5|194,220 mm|16 × 12,000 + 1 × 11,450 mm|P1-02, P1-03", Values(spiral));
            Assert.Equal("One turn is measured along the helix: √((π(A − d))² + B²).", spiral.Sections[0].Note);
            Assert.Contains("3.107,5 mm", Values(Show(read, SpiralZones, numbers: CultureInfo.GetCultureInfo("de-DE").NumberFormat)));
            var bars = Show(read, LongitudinalZones);
            Assert.Equal("Longitudinal zone 1 · P1", bars.Title);
            Assert.Equal("0–9,000 mm|12 H25|951 mm|221 mm|5,890 mm²", Values(bars));
            var rings = Show(read, RingZones);
            Assert.Equal("Ring zone 1 · P1", rings.Title);
            Assert.Equal("0–9,000 mm|905 mm|6|3,850 mm|960 mm (48d)|P1-04", Values(rings));
            Assert.Equal("Cover is to the spiral; the bars sit inside it and the rings inside the bars.", rings.Sections.Single().Note);
            Assert.Equal(rings.Sections.Single().Note, bars.Sections.Single().Note);
            var pile = Show(read, Piles);
            Assert.Equal("Pile P-01", pile.Title);
            Assert.Equal("P1|1,200 mm|9,000 mm|1000.000 m|2000.000 m|-2.00 m|-11.10 m|-11.00 m|100 mm|PC1, 1,500 mm thick|700.0 kg", Values(pile));
            // Today's values, in one section that holds them alone: no sketch above them, no words under them, and no empty line.
            Assert.Equal("Type|Diameter|Cage length|Easting|Northing|Cut-off|Toe|Cage bottom|Below the cage|Pile cap|Mass per pile",
                string.Join("|", NumbersOf(pile).Select(f => f.Name)));
            Assert.Null(pile.None);
            Assert.Equal((null, null), (pile.Sections.Single().Title, pile.Sections.Single().Note));
            Assert.Empty(pile.Sections.Single().Sketches);
        }

        [Fact]
        public void Laps_belong_to_the_zone_where_they_start()
        {
            var read = Case(2).Current;
            Assert.EndsWith("|1,500 mm (60d)", Values(Show(read, LongitudinalZones)));
            var spiral = Values(Show(read, SpiralZones));
            Assert.Contains("|122.7|", spiral);
            Assert.Contains("|20 × 12,000 + 1 × 3,100 + 13 × 12,000 + 1 × 1,175 mm|", spiral);
            read = Case(4).Current;
            Assert.DoesNotContain(Show(read, LongitudinalZones).Sections.Single().Facts, f => f.Name == "Lap");
            Assert.EndsWith("|12 H20|956 mm|227 mm|3,770 mm²|1,500 mm (60d)", Values(Show(read, LongitudinalZones, 1)));
            Assert.Contains("|905, 915 mm|", Values(Show(read, RingZones)));
            Assert.Contains("|3,850, 3,875 mm|", Values(Show(read, RingZones)));
            read = Case(16).Current;
            Assert.EndsWith("|26 H32 in bundles of 2|736 mm|113 mm|20,910 mm²|1,400 mm (43.75d)", Values(Show(read, LongitudinalZones)));
            var lower = Values(Show(read, LongitudinalZones, 1));
            Assert.Contains("|13 H32|", lower);
            Assert.EndsWith("|10,455 mm²", lower);
        }

        [Fact]
        public void Missing_and_invalid_inputs()
        {
            Assert.Equal("0–9 mm|–|–|–|–|–|–|–|–", Values(Show(Case(18).Current, SpiralZones)));
            Assert.DoesNotContain(NumbersOf(Show(Case(8).Current, Piles)), f => f.Name == "Pile cap");
            Assert.Contains("|-2.01 m|9,091 mm|", Values(Show(Case(13).Current, Piles)));
            var reads = Case(1).Current.Reads.ToDictionary(p => p.Key, p => p.Value);
            reads[Piles] = ReadResult.Of(Sheet.Read(Piles, Sheet.Row("A", "P1", 10, 20, -2), Sheet.Row("B", "P9", 10, 20, -2, -11)));
            var read = RebarXRead.Of(reads, TextHasher.Instance);
            Assert.DoesNotContain(NumbersOf(Show(read, Piles)), f => new[] { "Toe", "Cage bottom", "Below the cage" }.Contains(f.Name));
            Assert.Equal("P9|10.000 m|20.000 m|-2.00 m|-11.00 m", Values(Show(read, Piles, 1)));
        }

        // The simple pile with some tables typed anew, and one of its settings.
        internal static RebarXRead Typed(string setting, object choice, params (TableSchema Table, object[][] Rows)[] tables)
        {
            var reads = Case(1).Current.Reads.ToDictionary(p => p.Key, p => p.Value);
            var row = reads[Settings].Snapshot.Rows[0];
            object Cell(string header) => header == setting ? choice : row[header].Kind switch
            {
                CellKind.Number => row[header].Number,
                CellKind.Boolean => row[header].Boolean,
                CellKind.Empty => null,
                _ => row[header].Text
            };
            reads[Settings] = ReadResult.Of(Sheet.Read(Settings, Settings.Columns.Select(c => Cell(c.Header)).ToArray()));
            foreach (var (table, rows) in tables) reads[table] = ReadResult.Of(Sheet.Read(table, rows));
            return RebarXRead.Of(reads, TextHasher.Instance);
        }

        private static string Of(FactsBody body, string name) => NumbersOf(body).SingleOrDefault(f => f.Name == name)?.Value;

        [Fact]
        public void A_full_bar_is_one_with_another_after_it_in_its_cage()
        {
            var read = Typed(null, null, (PileTypes, new[] { Sheet.Row("P1", 600, 75, 20000, 1) }),
                (LongitudinalZones, new[] { Sheet.Row("P1", 1, 20000, 8, 20) }),
                (SpiralZones, new[] { Sheet.Row("P1", 1, 10300, 10, 200), Sheet.Row("P1", 2, 2000, 10, 200), Sheet.Row("P1", 3, 7700, 10, 200) }),
                (RingZones, new[] { Sheet.Row("P1", 1, 20000, 16, 2000) }));
            var crossing = Show(read, SpiralZones, 1);
            Assert.Equal("1 × 7,250 + 1 × 7,700 mm", Of(crossing, "Bars"));
            Assert.Null(Of(crossing, "C of a full bar"));
            Assert.Null(crossing.Sections[1].Note);
            Assert.DoesNotContain(crossing.Sections[1].Sketches, g => g.Says.Contains("LAP"));
            Assert.Contains("TURNS PER 12000 mm BAR", Show(read, SpiralZones).Sections[1].Sketches[0].Says);
        }

        [Fact]
        public void A_lap_above_the_pile_head_is_the_top_zones()
        {
            var tables = new[] { (PileTypes, new[] { Sheet.Row("P1", 1200, 75, 11500, 1) }), (LongitudinalZones, new[] { Sheet.Row("P1", 1, 11500, 12, 25) }),
                (SpiralZones, new[] { Sheet.Row("P1", 1, 11500, 12, 150) }), (RingZones, new[] { Sheet.Row("P1", 1, 11500, 20, 2000) }) };
            var read = Typed("Full stock bars", "From bottom", tables);
            Assert.Contains(read.Schedule.Types[0].Lines.SelectMany(line => line.Laps), l => l.From < 0);
            Assert.Equal("1,500 mm (60d)", Of(Show(read, LongitudinalZones), "Lap"));
        }

        [Fact]
        public void Marks_are_written_and_matched_as_the_core_does()
        {
            var read = Typed(null, null, (PileTypes, new[] { Sheet.Row(null, 999, 75, 5000, 1), Sheet.Row(1.1, 1200, 75, 9000, 1), Sheet.Row(1.1, 900, 75, 8000, 1) }),
                (SpiralZones, new[] { Sheet.Row(1.1, null, 9000, 12, 150), Sheet.Row(null, 2, 9000, 12, 150) }),
                (PileCaps, new[] { Sheet.Row(null, 777), Sheet.Row(3.3, 1500), Sheet.Row(3.3, 900), Sheet.Row("PC9", "thick") }),
                (Piles, new[]
                {
                    Sheet.Row(2.2, 1.1, null, null, null, null, null, null, 3.3), Sheet.Row("A", Sheet.Error(2042), null, null, -2, -20, null, null, Sheet.Error(2042)),
                    Sheet.Row("B", null, null, null, null, null, null, null, "PC9"), Sheet.Row("C"), Sheet.Row(null, "P9")
                }));
            Assert.Equal("Spiral zone · 1.1", Show(read, SpiralZones).Title);
            Assert.Equal("Spiral zone 2", Show(read, SpiralZones, 1).Title);
            var pile = Show(read, Piles);
            Assert.Equal("Pile 2.2", pile.Title);
            Assert.StartsWith("1.1|1,200 mm|9,000 mm|3.3, 1,500 mm thick|", Values(pile));
            Assert.Equal("#N/A|-2.00 m|-20.00 m|#N/A", Values(Show(read, Piles, 1)));
            Assert.Equal("PC9", Values(Show(read, Piles, 2)));
            Assert.Equal("Pile", Show(read, Piles, 4).Title);
            var bare = RebarXProperties.Of(read, "piles", new PageSelection(Piles.TableId, "C", read.Reads[Piles].Snapshot.Rows[3].SheetRow), Numbers);
            // A row with a mark alone has no values yet.
            Assert.Equal(("Pile C", "This row has no values yet."), (bare.Title, bare.Sections[0].Note));
            Assert.Empty(bare.Sections[0].Facts);
        }

        [Fact]
        public void Marks_are_typed_as_the_core_reads_them_in_the_titles_of_types_and_caps()
        {
            var read = Typed(null, null, (PileTypes, new[] { Sheet.Row(1.1, 1200, 75, 9000, 1), Sheet.Row(null, 999, 75, 5000, 1) }),
                (PileCaps, new[] { Sheet.Row(3.3, 1500), Sheet.Row(null, 777) }));
            Assert.Equal("Pile type 1.1", Show(read, PileTypes).Title);
            Assert.Equal("Pile type", Show(read, PileTypes, 1).Title);
            Assert.Equal("1,200 mm", Values(Show(read, PileTypes)).Split('|').First());
            Assert.Equal("Pile cap 3.3", Show(read, PileCaps).Title);
            Assert.Equal("Pile cap", Show(read, PileCaps, 1).Title);
        }

        [Fact]
        public void Levels_stand_only_with_a_cage_and_have_no_minus_zero()
        {
            RebarXRead With(double cage, double cut, double toe) =>
                Typed(null, null, (PileTypes, new[] { Sheet.Row("P1", 1200, 75, cage, 1) }), (Piles, new[] { Sheet.Row("A", "p1", null, null, cut, toe) }));
            Assert.Null(Of(Show(With(0, -2, -11), Piles), "Cage bottom"));
            Assert.Equal("0 mm", Of(Show(With(9000, -2.12, -11.12), Piles), "Below the cage"));
        }

        [Fact]
        public void No_row_says_so_in_the_words_of_the_page_in_front()
        {
            var read = Case(1).Current;
            var gone = new PageSelection(Piles.TableId, null, 999);
            string elsewhere = "Select a row in Pile types, Cage, Piles, Pile caps, or Title block to see its properties.";
            foreach (var (page, words) in new[]
            {
                ("pile-types", "Select a pile type to see its properties."), ("cage", "Select a zone to see its properties."),
                ("piles", "Select a pile to see its properties."), ("pile-caps", "Select a pile cap to see its properties."),
                ("schedule", elsewhere), ("drawing", elsewhere), ("settings", elsewhere), (null, elsewhere)
            })
            {
                // A row that was just removed, and no read at all.
                foreach (var body in new[] { RebarXProperties.Of(read, page, gone, Numbers), RebarXProperties.Of(null, page, null, Numbers) })
                {
                    Assert.Equal(("Properties", words), (body.Title, body.None));
                    Assert.Equal(FactsLook.Values, body.Look);
                    Assert.Empty(body.Sections);
                }
            }
            // The New line, and a row of a table that is not the page in front's.
            Assert.Equal("Select a pile to see its properties.", RebarXProperties.Of(read, "piles", new PageSelection(Piles.TableId, "new"), Numbers).None);
            Assert.Equal("Select a pile to see its properties.", RebarXProperties.Of(read, "piles", null, Numbers).None);
            Assert.Equal("Select a pile type to see its properties.",
                RebarXProperties.Of(read, "pile-types", new PageSelection(Piles.TableId, "P-01", 5), Numbers).None);
        }

        [Fact]
        public void Every_zone_matches_its_table_cells()
        {
            foreach (int number in Enumerable.Range(1, 21))
                Case(number, CheckCells);
        }

        [Fact]
        public void Every_type_matches_its_table_cells()
        {
            foreach (int number in Enumerable.Range(1, 21))
                Case(number, (core, edits) => CheckTypeCells(core, edits, Numbers));
            // With a decimal comma too, as the table shows them.
            Case(12, (core, edits) => CheckTypeCells(core, edits, CultureInfo.GetCultureInfo("de-DE").NumberFormat));
        }

        private static string Total(string bars) => !bars.Contains(" × ") ? bars : bars.Replace(" mm", "").Split(new[] { " + " }, StringSplitOptions.None)
            .Sum(b => int.Parse(b.Split(' ')[0], Numbers)).ToString(Numbers);

        [Fact]
        public void A_spiral_zone_that_makes_no_turn_has_no_bars_as_in_its_table()
        {
            var read = Typed(null, null, (SpiralZones, new[] { new object[] { "P1", 1, 50, 12, 150 }, new object[] { "P1", 2, 8950, 12, 150 } }));
            Assert.True(read.TryZone(SpiralZones.TableId, 0, out _, out var zone));
            Assert.Empty(zone.Placements);
            Assert.Equal("0", Of(Show(read, SpiralZones), "Bars"));
            Assert.Single(Show(read, SpiralZones).Sections);
        }

        [Theory]
        [InlineData(false, "COVER TO THE SPIRAL: 100 mm.", "Cover is to the spiral; the bars sit inside it and the rings inside the bars.")]
        [InlineData(true, "COVER TO THE MAIN BARS: 100 mm.", "Cover is to the main bars; the rings sit inside them.")]
        public void What_the_cover_is_to_is_said_as_on_the_sheet(bool leftOut, string sheet, string note)
        {
            var read = Typed(null, null, leftOut ? new[] { (SpiralZones, Array.Empty<object[]>()) } : Array.Empty<(TableSchema, object[][])>());
            Assert.Contains(sheet, mbi.rebarx.core.SheetNotes.Lines(read.TypeAt(0), read.Schedule.Preferences, Array.Empty<string>()));
            foreach (var schema in new[] { LongitudinalZones, RingZones }) Assert.Equal(note, Show(read, schema).Sections.Single().Note);
        }

        [Fact]
        public void The_chosen_row_is_found_by_its_key_where_another_stands_at_its_place()
        {
            var read = Case(12).Current;
            var rows = read.Reads[Piles].Snapshot.Rows;
            string At(string key, int place) => RebarXProperties.Of(read, "piles", new PageSelection(Piles.TableId, key, rows[place].SheetRow), Numbers).Title;
            Assert.Equal("Pile " + rows[0].Key, At(rows[0].Key, 0));
            Assert.Equal("Pile " + rows[0].Key, At(rows[0].Key, 1)); // A row was added above it.
            Assert.Equal("Properties", At("gone", 1));
            Assert.Equal("Properties", At(null, 1));
        }

        [Fact]
        public void Two_rows_with_one_name_show_the_one_the_user_is_on()
        {
            var read = Typed(null, null, (PileTypes, new[] { Sheet.Row("P1", 1200, 75, 9000, 1), Sheet.Row("P1", 900, 50, 8000, 2) }),
                (PileCaps, new[] { Sheet.Row("PC1", 1500), Sheet.Row("PC1", 1800) }), (Piles, Array.Empty<object[]>()));
            // The selection carries a name and a sheet row: of two rows with one name, the one at that place
            // is the user's.
            string At(TableSchema schema, int index)
            {
                var rows = read.Reads[schema].Snapshot.Rows;
                var body = RebarXProperties.Of(read, Page(schema), new PageSelection(schema.TableId, rows[1].Key, rows[index].SheetRow), Numbers);
                return NumbersOf(body).First().Value;
            }
            Assert.Equal(new[] { "1,200 mm", "900 mm" }, new[] { At(PileTypes, 0), At(PileTypes, 1) });
            Assert.Equal(new[] { "1,500 mm", "1,800 mm" }, new[] { At(PileCaps, 0), At(PileCaps, 1) });
        }

        [Fact]
        public void A_pile_cap_shows_its_thickness_and_how_many_piles_name_it()
        {
            var read = Typed(null, null,
                (PileCaps, new[] { Sheet.Row("PC1", 1500), Sheet.Row("pc2", 900), Sheet.Row(3.3, 800), Sheet.Row("PC4"), Sheet.Row("PC5", 700) }),
                (Piles, new[]
                {
                    Sheet.Row("A", "P1", null, null, -2, -11, null, null, "pc1"), Sheet.Row("B", "P1", null, null, -2, -11, null, null, " PC1 "),
                    Sheet.Row("C", "P1", null, null, -2, -11, null, null, "PC2"), Sheet.Row("D", "P1", null, null, -2, -11, null, null, 3.3),
                    Sheet.Row("E", "P1", null, null, -2, -11, null, null, null), Sheet.Row("F", "P1", null, null, -2, -11, null, null, "PC1 ")
                }));
            var body = Show(read, PileCaps);
            Assert.Equal("Pile cap PC1", body.Title);
            Assert.Equal("Thickness|Piles", string.Join("|", NumbersOf(body).Select(f => f.Name)));
            Assert.Equal("1,500 mm|3", Values(body));
            Assert.Equal((null, null), (body.None, body.Sections.Single().Note));
            // One cap, as the core reads names: letter case and the spaces around one are nothing.
            Assert.Equal("Pile cap pc2", Show(read, PileCaps, 1).Title);
            Assert.Equal("900 mm|1", Values(Show(read, PileCaps, 1)));
            Assert.Equal("Pile cap 3.3", Show(read, PileCaps, 2).Title);
            Assert.Equal("800 mm|1", Values(Show(read, PileCaps, 2)));
            // A row with its name alone has no values yet.
            Assert.Equal(("Pile cap PC4", "This row has no values yet."),
                (Show(read, PileCaps, 3).Title, Show(read, PileCaps, 3).Sections.Single().Note));
            // A cap that no pile names.
            Assert.Equal("700 mm|0", Values(Show(read, PileCaps, 4)));
        }

        [Fact]
        public void A_pile_type_shows_its_own_values_then_what_comes_of_them()
        {
            // Case 1's P1: its Cover, Bottom cover and Pile count are blank, and each shows what is used, as the
            // table's cells do.
            var body = Show(Case(1).Current, PileTypes);
            var names = new List<string> { "Diameter", "Cover", "Cage length", "Bottom cover" };
            var values = new List<string> { "1,200 mm", "100 mm", "9,000 mm", "100 mm" };
            // A blank CSL tube count follows the Diameter, where the build shows the column.
            if (RebarXTables.ShowsUnreadInputs)
            {
                names.Add("CSL tube count");
                values.Add("4");
            }
            names.AddRange(new[] { "Pile count", "Mass per pile", "Mass", "Checks" });
            values.AddRange(new[] { "4", "700.0 kg", "2,800.0 kg", "OK" });
            Assert.Equal("Pile type P1", body.Title);
            Assert.Equal(names, NumbersOf(body).Select(f => f.Name));
            Assert.Equal(values, NumbersOf(body).Select(f => f.Value));
            Assert.Equal((null, null), (body.None, body.Sections.Single().Note));
        }

        [Fact]
        public void A_blank_cover_shows_what_is_used_as_the_table_does()
        {
            // What Properties says of a type's two covers; a Cover it shows nothing of is null.
            (string Cover, string Bottom) Covers(RebarXRead read)
            {
                var facts = NumbersOf(Show(read, PileTypes));
                return (facts.FirstOrDefault(f => f.Name == "Cover")?.Value, facts.Single(f => f.Name == "Bottom cover").Value);
            }
            RebarXRead Type(string setting, object ofSettings, object own) =>
                Typed(setting, ofSettings, (PileTypes, new[] { Sheet.Row("P1", 1200, own, 9000, 1) }));
            // Case 1's Settings give 100 mm for each: a type that says none of its own shows them, as the table's
            // italics do.
            Assert.Equal(("100 mm", "100 mm"), Covers(Type(null, null, null)));
            // A Cover of the type's own stands.
            Assert.Equal(("75 mm", "100 mm"), Covers(Type(null, null, 75)));
            Assert.Equal(("60 mm", "100 mm"), Covers(Type("Cover", 60, null)));
            // A Settings Cover that is no number shows nothing, and a blank Settings Bottom cover is the core's 75 mm.
            Assert.Equal((null, "100 mm"), Covers(Type("Cover", null, null)));
            Assert.Equal(("100 mm", "75 mm"), Covers(Type("Bottom cover", null, null)));
        }

        [Fact]
        public void A_row_with_its_name_alone_has_no_values_yet()
        {
            var read = Typed(null, null, (PileTypes, new[] { Sheet.Row("P4"), Sheet.Row("P5", 800, null, 4000, null) }),
                (PileCaps, new[] { Sheet.Row("PC9") }),
                (Piles, new[]
                {
                    Sheet.Row("A", "p4", null, null, -2, -11, null, null, "pc9"), Sheet.Row("B", " P4 ", null, null, -2, -11, null, null, null),
                    Sheet.Row("C", "P5", null, null, -2, -11, null, null, null)
                }));
            // Though two piles name the type and one the cap, and Settings gives covers that a blank cell shows.
            Assert.Equal(("Pile type P4", "This row has no values yet."),
                (Show(read, PileTypes).Title, Show(read, PileTypes).Sections.Single().Note));
            Assert.Equal(("Pile cap PC9", "This row has no values yet."),
                (Show(read, PileCaps).Title, Show(read, PileCaps).Sections.Single().Note));
            Assert.Empty(NumbersOf(Show(read, PileTypes)));
            Assert.Empty(NumbersOf(Show(read, PileCaps)));
            // A value of its own ends it: the covers a blank cell shows, and a blank Pile count counting the piles
            // that name it.
            var typed = Show(read, PileTypes, 1);
            Assert.Equal(("Pile type P5", (string)null), (typed.Title, typed.Sections.Single().Note));
            Assert.Equal(("800 mm", "4,000 mm", "100 mm", "1"),
                (Of(typed, "Diameter"), Of(typed, "Cage length"), Of(typed, "Cover"), Of(typed, "Pile count")));
        }

        // Each value Properties shows of a type is its cell's text, with the column's unit after it as every value
        // here has its own: what was typed, what a blank cell shows in its place, and each of the type's results.
        private static void CheckTypeCells(RebarXReads core, EditService edits, NumberFormatInfo numbers)
        {
            var read = core.Current;
            var schema = RebarXTables.PileTypes;
            var part = PileTypesBody.Of(s => read.Reads[s], new RebarXResults(core)).Tables[0];
            var columns = part.Schema.Columns.Skip(1).Select(c => c.Header).Concat(part.Derived.Select(d => d.Header));
            using (var session = new TableSession(edits, part, new EditNumbers(), numbers))
            {
                var rows = read.Reads[schema].Snapshot.Rows;
                Assert.Equal(rows.Count, session.Rows.Count);
                for (int i = 0; i < rows.Count; i++)
                {
                    var body = Show(read, schema, i, numbers);
                    var facts = NumbersOf(body).ToDictionary(f => f.Name, f => f.Value);
                    var cells = session.CellsOf(session.Rows[i]).ToDictionary(c => c.Header, c => c.Text);
                    // A row with its name alone says so, whatever the table shows its blank cells take.
                    if (facts.Count == 0)
                    {
                        Assert.Equal("This row has no values yet.", body.Sections.Single().Note);
                        Assert.All(part.Schema.Columns.Skip(1), c => Assert.True(rows[i][c.Header].IsBlank, c.Header));
                        continue;
                    }
                    var expected = columns.Where(c => cells[c].Length > 0).ToDictionary(c => c, c => cells[c] + Unit(part, c, cells[c]));
                    Assert.Equal(expected.OrderBy(p => p.Key), facts.OrderBy(p => p.Key));
                }
            }
        }

        // A cell's unit as Properties writes it after the value: none after a dash.
        private static string Unit(TablePart part, string column, string text)
        {
            string unit = part.Derived.FirstOrDefault(d => d.Header == column)?.Unit ?? part.Schema.FindColumn(column)?.Unit;
            return text == "–" || unit == null ? "" : " " + unit;
        }

        private static void CheckCells(RebarXReads core, EditService edits)
        {
            var results = new RebarXResults(core);
            foreach (var schema in new[] { LongitudinalZones, SpiralZones, RingZones })
            {
                var part = new TablePart(schema).WithDerived(RebarXDerived.ZoneSpans(schema, () => Numbers).Concat(results.ZoneColumns(schema)));
                using var session = new TableSession(edits, part, new EditNumbers(), Numbers);
                Assert.Equal(core.Current.Reads[schema].Snapshot.Rows.Count, session.Rows.Count);
                for (int i = 0; i < session.Rows.Count; i++)
                {
                    var details = Show(core.Current, schema, i).Sections[0].Facts.ToDictionary(f => f.Name, f => f.Value);
                    var cells = session.CellsOf(session.Rows[i]).ToDictionary(c => c.Header, c => c.Text);
                    foreach (var column in part.Derived)
                    {
                        var value = cells[column.Header];
                        // Properties breaks the table's count down by cut length.
                        if (column.Header == "Bars")
                        {
                            Assert.Equal(value.Split(' ')[0], Total(details["Bars"]));
                            continue;
                        }
                        Assert.Equal(value == "–" || column.Unit == null ? value : value + " " + column.Unit, details[column.Header]);
                    }
                }
            }
        }
    }
}
