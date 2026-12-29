using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.drawing.svg;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using Platform.Tests.Drawing;
using Xunit;
using PlatformSheet = mbi.platform.drawing.Sheet;

namespace RebarX.UI.Tests.Drawing
{
    /// <summary>
    /// Where a pile type's sections and their details go (#1521). The elevation sheet's middle column takes them at 1:10, else at 1:20
    /// (the owner's choice A, as the coordinator ruled on #1521's Q2), the details always at their sections' scale. A type of
    /// more than three cuts has them all on its sections sheet (<see cref="RebarXSheet3"/>), the owner's answers
    /// (a) to (d) of 2026-12-22.
    /// </summary>
    public class SectionsSheetTests
    {
        [Theory]
        [InlineData("order")]
        [InlineData("width")]
        [InlineData("size")]
        [InlineData("overlap")]
        [InlineData("ring")]
        public async System.Threading.Tasks.Task Approved_details(string check)
        {
            var errors = new List<string>();
            var font = SheetFont.Read(out _);
            void Inspect(string name, PileTypeSchedule type)
            {
                var previous = new Dictionary<string, int>();
                foreach (var layout in Layouts(type))
                {
                    var titles = new List<(double X, double Y, string Text)>();
                    foreach (var view in layout.Viewports(type, "test").Where(v => v.Id.StartsWith("details-") || v.Id.StartsWith("cage-")))
                    {
                        var parts = view.Scene.Layers.SelectMany(l => l.Primitives).ToArray();
                        var labels = parts.OfType<Label>().ToArray();
                        var dimensions = parts.OfType<Dimension>().ToArray();
                        double width = SectionUnits.DetailsWidth(type, layout.Ratio);
                        if (check == "overlap") SheetTextFitTests.CheckRow(name, view, errors);
                        if (check == "size")
                        {
                            foreach (var d in dimensions.Where(d => d.Text.StartsWith("A = ") || d.Text.EndsWith(" RISE")))
                            {
                                bool rise = d.Text.EndsWith(" RISE");
                                var notes = labels.Where(l => l.Entity.Key == d.Entity.Key && (rise
                                    ? Math.Abs(l.Anchor.Y - (d.From.Y + d.To.Y) / 2) < 1e-6 &&
                                      (l.Text.EndsWith(" mm BAR") || l.Text.EndsWith(" TURNS"))
                                    : Math.Abs(l.Anchor.X - (d.From.X + d.To.X) / 2) < 1e-6 &&
                                      Math.Abs(l.Anchor.Y - d.From.Y - d.Offset) < 10 * layout.Ratio / 1000 &&
                                      (l.Text.StartsWith("CENTRELINE") || l.Text.StartsWith("= ")))).ToArray();
                                string whole = string.Join(" ", notes.Select(l => l.Text));
                                double length = (rise ? d.From.Y - d.To.Y : d.To.X - d.From.X) * 1000 / layout.Ratio;
                                Assert.NotEmpty(notes);
                                Near(3.5, d.Size);
                                Assert.Equal(SheetFont.PrintedMm(whole) * 5 / 7 + 1 <= length ? 1 : 2, notes.Length);
                                Assert.All(notes, l => Near(d.Size * 5 / 7, l.Size));
                            }
                        }
                        foreach (var label in labels)
                        {
                            var box = FontMeasure.OnPaper(label, view.Transform, font, fromCapitals: true);
                            if (label.Text.Contains(" · CAGE "))
                                titles.Add((box.MinX, box.MinY, label.Text));
                            if (check == "width" && type.Bars.Any(b => b.Role == BarRole.Spiral && b.Mark == label.Entity.Key))
                            {
                                // The whole ink box, including ANGLE and the scheduled cuts.
                                if (box.MinX < view.Paper.MinX - Tolerance || box.MaxX > view.Paper.MinX + width + Tolerance)
                                    errors.Add(name + " outside spiral column: " + label.Text);
                            }
                            if (check != "width" || !(label.Text.EndsWith(" mm BAR") || label.Text.EndsWith(" TURNS"))) continue;
                            if (label.Angle != Math.PI / 2 || box.MinX < view.Paper.MinX || box.MaxX > view.Paper.MinX + width ||
                                !dimensions.Any(d => d.Text.EndsWith(" RISE") && d.Entity.Key == label.Entity.Key &&
                                    d.From.X + d.Offset < label.Anchor.X && label.Anchor.X < dimensions.First(a => a.Text.StartsWith("A = ") && a.Entity.Key == label.Entity.Key).From.X &&
                                    Math.Abs(label.Anchor.Y - (d.From.Y + d.To.Y) / 2) < 1e-6))
                                errors.Add(name + " " + label.Text);
                        }
                        if (check == "ring")
                        foreach (var arc in parts.OfType<ArcDimension>())
                        {
                            var bar = type.Bars.Single(b => b.Mark == arc.Entity.Key);
                            Near(bar.B.Value, arc.SweepAngle * (bar.A.Value - bar.Bar) / 2);
                            var path = parts.OfType<Polyline>().FirstOrDefault(p => p.Entity.Key == bar.Mark && p.Stroke.Role == PileRoles.Ring);
                            Assert.NotNull(path);
                            Near(Math.Max(0.6, bar.Bar / layout.Ratio), path.Stroke.Width);
                            Assert.Contains(labels, l => l.Entity.Key == bar.Mark && l.Text.StartsWith("CENTRELINE"));
                        }
                    }
                    if (check != "order") continue;
                    Assert.DoesNotContain(layout.AllDetails, i => i.Shared != null);
                    Assert.Equal(layout.AllDetails.Count(), titles.Count);
                    foreach (var title in titles.OrderByDescending(t => Math.Round(t.Y, 4)).ThenBy(t => t.X))
                    {
                        string kind = title.Text.Split(' ')[0];
                        int cage = int.Parse(title.Text.Substring(title.Text.Length - 2));
                        if (previous.TryGetValue(kind, out int last) && cage < last) errors.Add(name + " " + title.Text);
                        previous[kind] = cage;
                    }
                }
            }
            Inspect("four", FourCages());
            Inspect("800", TallStock());
            for (int n = 1; n <= 27; n++)
            foreach (var type in PileSchedule.Build(mbi.rebarx.ui.PileInput.Read(await SheetTextFitTests.Book(n)).Project).Types)
                Inspect(n + "-" + type.Mark, type);
            Assert.True(errors.Count == 0, string.Join("\n", errors));
        }

        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        public void Approved_continuation(int count)
        {
            for (int depth = 150; depth <= 1800; depth += 25)
            {
                var type = RebarXSheet2Tests.Type(1200, 9000, new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 12, 25) },
                    new[] { Spiral(0, 0, 3000, 150), Spiral(1, 3000, 3000 + depth, 150), Spiral(2, 3000 + depth, 9000, 150) });
                var zone = type.SpiralZones[1];
                var bars = PileSections.SpiralBars(type, zone).SelectMany(p => Enumerable.Repeat(p.Bar, p.PerPile)).OrderByDescending(b => b.Length).ToArray();
                if (bars.Length != count) continue;
                double turn = Math.Sqrt(Math.Pow(Math.PI * (bars[0].A.Value - bars[0].Bar), 2) + 150 * 150);
                if (count == 2 && bars[1].Length >= turn) continue;
                var scene = DetailsScene.Draw(type, new[] { new DetailItem(DetailKind.Spiral, zone, zone.From) }, 10, "test");
                var paths = scene.Layers.First().Primitives.Cast<Polyline>().ToArray();
                int first = paths.TakeWhile((p, i) => i == 0 || p.Points.First() == paths[i - 1].Points.Last()).Count();
                var next = paths.Skip(first).ToArray();
                Assert.Equal(count == 1, next.Length == 0);
                var marks = scene.Layers[1].Primitives.OfType<Polyline>().Where(p => p.Points.Count > 2);
                Assert.Equal(count == 3 ? 1 : 0, marks.Count());
                if (count > 1)
                    Near(Math.Min(turn * 400 / 360, bars[1].Length), (next.First().Points.First().Y - next.Last().Points.Last().Y) * 1000 * turn / 150);
                return;
            }
            Assert.Fail("Missing fixture");
        }

        [Fact]
        public async System.Threading.Tasks.Task Stock_turns_on_the_sheet_match_the_printed_count()
        {
            double tallest = 0;
            string tallestCase = null;
            void Check(string name, PileTypeSchedule type)
            {
                var layouts = Layouts(type);
                var items = layouts.SelectMany(p => p.AllDetails).Where(i => i.Kind == DetailKind.Spiral).ToArray();
                var expected = RebarXSheet2.Assign(PileSections.CutsOf(type), type).SelectMany(r => r)
                    .Where(i => i.Kind == DetailKind.Spiral).Select(i => (i.Zone.Row, i.Cage(type))).Distinct();
                Assert.Equal(expected.OrderBy(k => k), items.SelectMany(i => i.Parts).Select(i => (i.Zone.Row, i.Cage(type))).Distinct().OrderBy(k => k));
                int drawn = 0;
                foreach (var layout in layouts)
                foreach (var view in layout.Viewports(type, "test").Where(v => v.Id.StartsWith("details-") || v.Id.StartsWith("cage-")))
                {
                    Near(layout.Ratio, view.Transform.Ratio);
                    var lines = view.Scene.Layers.Single(l => l.Id == "details").Primitives.OfType<Polyline>()
                        .Where(p => p.Stroke.Role == PileRoles.Spiral).ToArray();
                    int start = 0;
                    foreach (var label in view.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().Where(l => l.Text.Contains(" TURNS PER ") || l.Text.EndsWith(" TURNS")))
                    {
                        // Read the continuous stock path. The next bar's lap is a separate path.
                        double Rise()
                        {
                            var first = lines[start++];
                            int end = start;
                            while (end < lines.Length && lines[end].Points.First().Equals(lines[end - 1].Points.Last())) end++;
                            start = end;
                            return 1000 * (first.Points.First().Y - lines[end - 1].Points.Last().Y);
                        }
                        var bar = type.Bars.Single(b => b.Mark == label.Entity.Key);
                        Assert.Equal(bar.Mark, lines[start].Entity.Key);
                        double rise = Rise();
                        if (rise >= bar.B.Value)
                            Assert.Contains(view.Scene.Layers.SelectMany(l => l.Primitives).OfType<Dimension>(),
                                d => d.Entity.Key == bar.Mark && d.Text.StartsWith("B = ") && Math.Abs((d.From.Y - d.To.Y) * 1000 - bar.B.Value) < 1e-6);
                        Assert.Equal(label.Text.Split(' ')[0], (rise / bar.B.Value).ToString("0.0000", CultureInfo.InvariantCulture));
                        if (name != "stock" && name != "shared" && rise / layout.Ratio > tallest)
                            (tallest, tallestCase) = (rise / layout.Ratio, name);
                        if (DetailsScene.Geometry(type, items[drawn++]).Lap > 0)
                        {
                            Rise();
                            // A gap in the hidden half lets the leader through.
                            if (start < lines.Length && lines[start - 1].Stroke.Kind == LineKind.Dashed &&
                                lines[start].Stroke.Kind == LineKind.Dashed && lines[start].Entity.Equals(lines[start - 1].Entity)) Rise();
                        }
                    }
                    Assert.Equal(lines.Length, start);
                }
                Assert.Equal(items.Length, drawn);
                if (name == "stock" || name == "shared") Assert.All(layouts, l => Near(10, l.Ratio));
                if (name != "13" && name != "18")
                    WriteGallery(name, type);
            }
            Check("stock", TallStock());
            Check("shared", FourCages());
            for (int n = 1; n <= 27; n++)
            foreach (var type in PileSchedule.Build(mbi.rebarx.ui.PileInput.Read(await SheetTextFitTests.Book(n)).Project).Types)
                Check(n == 12 ? "12-" + type.Mark.Substring(1) : n.ToString("00"), type);
            Assert.Equal("09", tallestCase);
        }

        private static void WriteGallery(string name, PileTypeSchedule type)
        {
            if (Environment.GetEnvironmentVariable("REBARX_GALLERY") != "3114") return;
            string folder = Directory.CreateDirectory("../../3114/pictures").FullName;
            int total = ProjectSheets.ScheduleOf(type);
            var elevation = Sheet2(type, total);
            var sheet = RebarXSheet3.Needed(type) ? Sheet3(type, total) : elevation;
            string Svg(PlatformSheet page) => SheetSvg.Write(page, SheetFont.Read(out _), "pile-" + name)
                .Replace("var(--drawing-ink)", "#000").Replace("><", ">\n<");
            void Save(string file, string svg) => File.WriteAllText(Path.Combine(folder, file + ".svg"), svg);
            Save(name + "-sheet", Svg(sheet));
            if (sheet != elevation) Save(name + "-elevation", Svg(elevation));
            var views = sheet.Viewports.Where(v => v.Id.StartsWith("section-") || v.Id.StartsWith("details-") || v.Id.StartsWith("cage-")).ToArray();
            void CloseUp(string file, Viewport[] row)
            {
                double left = row.Min(v => v.Paper.MinX), top = row.Max(v => v.Paper.MaxY);
                string box = FormattableString.Invariant($"viewBox=\"{left:0.###} {sheet.Size.Height - top:0.###} {row.Max(v => v.Paper.MaxX) - left:0.###} {top - row.Min(v => v.Paper.MinY):0.###}\"");
                Save(file, Svg(new PlatformSheet(sheet.Size, row, sheet.Print)).Replace("viewBox=\"0 0 841 594\"", box));
            }
            CloseUp(name + "-after", views);
            if (name != "shared") return;
            var shared = SharedItems(type);
            var column = RebarXSheet2.RingsToTheRight(new[] { (IReadOnlyList<DetailItem>)shared }).Single();
            double height = SectionUnits.Measure(type, column, 10, true).Height;
            double width = SectionUnits.Width(type, 10);
            var layout = new SectionsLayout(10, 1, true);
            double drop = SectionUnits.Measure(type, column, 10, true).Drop;
            layout.Add(PileSections.CutsOf(type).Single(), new Bounds(20, 500 - height, 20 + width, 500 - drop), column,
                new Bounds(26 + width, 500 - height, 26 + width + SectionUnits.DetailsWidth(type, 10, column), 500));
            CloseUp("shared-counts", layout.Viewports(type, "test").ToArray());
        }

        /// <summary>Section layout ratios on main, including the layouts of 13 and 18 whose 9 mm cages prevent export.</summary>
        [Fact]
        public async System.Threading.Tasks.Task Case_scales_never_shrink_to_fit_spirals()
        {
            int[] ratios = { 10, 10, 10, 10, 10, 10, 10, 10, 10, 20,
                             10, 10, 10, 10, 10, 10, 10, 10, 10, 10,
                             10, 10, 10, 10, 10, 10, 25 };
            for (int n = 1; n <= 27; n++)
            {
                var types = PileSchedule.Build(mbi.rebarx.ui.PileInput.Read(await SheetTextFitTests.Book(n)).Project).Types;
                Assert.NotEmpty(types);
                foreach (var type in types)
                {
                    double ratio = RebarXSheet3.Needed(type) ? RebarXSheet3.SectionRatioOf(type)
                                                            : RebarXSheet2.Layout.Of(type).Sections.Ratio;
                    Assert.Equal(ratios[n - 1], ratio);
                }
            }
        }

        [Fact]
        public async System.Threading.Tasks.Task Case16_each_section_names_its_cage_and_its_cuts()
        {
            var type = PileSchedule.Build(mbi.rebarx.ui.PileInput.Read(await SheetTextFitTests.Book(16)).Project).Types.Single();
            var sheet = Sheet2(type, 3);
            void Check(string cut, string cage, string stock, string end, string count)
            {
                var words = sheet.Find("details-" + cut).Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>()
                    .Select(l => l.Text).Where(t => t.Contains("L = ") || t.Contains(" OF ") || t.StartsWith("SPIRAL ")
                        || t.StartsWith("RING ") || t.StartsWith("SCALE ")).ToArray();
                void CheckDetail(string title, string first, string second)
                {
                    int i = Array.IndexOf(words, title + " · CAGE " + cage);
                    Assert.True(i >= 2);
                    Assert.Equal(first, words[i - 2]);
                    Assert.Equal(second, words[i - 1]);
                    Assert.Equal("SCALE 1:10", words[i + 1]);
                }
                CheckDetail("SPIRAL", stock, end);
                CheckDetail("RING", count + " OF 13", "(08) 13 H20 · L = 3125");
            }
            Check("A", "01", "(03) 15 H16 · L = 12000", "(04) 1 H16 · L = 4725", "5");
            Check("A", "02", "(03) 15 H16 · L = 12000", "(05) 1 H16 · L = 7200", "6");
            Check("B", "03", "(06) 6 H12 · L = 12000", "(07) 1 H12 · L = 1025", "2");
        }

        [Fact]
        public async System.Threading.Tasks.Task Cage_counts_reconcile_with_every_scheduled_mark()
        {
            for (int n = 1; n <= 27; n++)
            foreach (var type in PileSchedule.Build(mbi.rebarx.ui.PileInput.Read(await SheetTextFitTests.Book(n)).Project).Types)
                Check(type, Layouts(type).SelectMany(p => p.AllDetails), Layouts(type)[0].Ratio);
            var shared = FourCages();
            Check(shared, SharedItems(shared), 10);

            void Check(PileTypeSchedule type, IEnumerable<DetailItem> items, double ratio)
            {
                var counts = new Dictionary<(string Mark, int Cage, int Zone), int>();
                foreach (var item in items)
                {
                    var words = DetailsScene.Draw(type, new[] { item }, ratio, "v1").Layers.SelectMany(l => l.Primitives)
                        .OfType<Label>().Select(l => l.Text).ToArray();
                    string title = words[words.Length - 2];
                    Assert.Contains(" · CAGE", title);
                    Assert.Equal("SCALE " + SectionUnits.Scale(ratio), words.Last());
                    if (type.Cages.Count == 1) Assert.DoesNotContain(words, w => w.Contains(" OF "));
                    int current = item.Cage(type);
                    string ringMark = null;
                    int ringTotal = 0;
                    foreach (string value in words)
                    {
                        if (value.StartsWith("CAGE ")) current = int.Parse(value.Substring(5));
                        if (value.Contains(" OF ") && item.Shared != null)
                        {
                            Assert.EndsWith(" OF " + ringTotal, value);
                            counts.Add((ringMark, current, -1), int.Parse(value.Split(' ')[0]));
                        }
                        var match = System.Text.RegularExpressions.Regex.Match(value, @"^(?:CAP )?\((\d+)\) (\d+) .* L = ");
                        if (!match.Success) continue;
                        int count = int.Parse(match.Groups[2].Value);
                        void Record(int cage, int amount)
                        {
                            var key = (match.Groups[1].Value, cage, item.Kind == DetailKind.Spiral ? item.Zone.Row : -1);
                            if (counts.TryGetValue(key, out int repeated)) Assert.Equal(repeated, amount);
                            counts[key] = amount;
                        }
                        if (value.StartsWith("CAP ")) Record(0, count);
                        else if (item.Kind == DetailKind.Ring && type.Cages.Count > 1)
                        {
                            if (item.Shared == null)
                            {
                                string share = Assert.Single(words, w => w.Contains(" OF "));
                                Assert.EndsWith(" OF " + count, share);
                                Record(current, int.Parse(share.Split(' ')[0]));
                            }
                            else
                            {
                                ringMark = match.Groups[1].Value;
                                ringTotal = count;
                            }
                        }
                        else Record(current, count);
                    }
                }
                foreach (var bar in type.Bars.Where(b => b.Role != BarRole.Longitudinal))
                    Assert.Equal(bar.PerPile, counts.Where(p => p.Key.Mark == BarLabels.Number(bar.Mark)).Sum(p => p.Value));
            }
        }

        private static PileTypeSchedule FourCages()
        {
            const int length = 38000;
            var type = PileSchedule.Build(new PileProject(
                new PilePreferences(12000, 60, 48, 48, 100, projection: 40, bottomCover: 75),
                new[] { new PileTypeRow(0, "P1", 1200, 100, length, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, length, 12, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, length, 12, 150) },
                new[] { new RingZoneRow(0, "P1", 0, length, 20, 2000) }, new PileRow[0])).Types.Single();
            return type;
        }

        [Fact]
        public async System.Threading.Tasks.Task Section_callouts_clear_all_dimension_lines()
        {
            var errors = new List<string>();
            void Check(string name, PileTypeSchedule type)
            {
                foreach (var layout in Layouts(type))
                foreach (var view in layout.Viewports(type, "test").Where(v => v.Id.StartsWith("section-")))
                    SheetTextFitTests.CheckRow(name, view, errors);
            }
            Check("Shared", FourCages());
            for (int n = 1; n <= 27; n++)
            foreach (var type in PileSchedule.Build(mbi.rebarx.ui.PileInput.Read(await SheetTextFitTests.Book(n)).Project).Types)
                Check(n + " " + type.Mark, type);
            Assert.True(errors.Count == 0, string.Join("\n", errors));
        }

        private static IReadOnlyList<SectionsLayout> Layouts(PileTypeSchedule type)
            => RebarXSheet3.Needed(type) ? RebarXSheet3.Pages(type) : new[] { RebarXSheet2.Layout.Of(type).Sections };

        private static DetailItem[] SharedItems(PileTypeSchedule type)
            => RebarXSheet2.Arrangements(type, RebarXSheet2.Assign(PileSections.CutsOf(type), type)).Last().Single().ToArray();

        [Fact]
        public void Four_cages_fit_in_the_free_space_under_the_section()
        {
            var type = FourCages();
            var sheet = Sheet2(type, 3);
            var views = sheet.Viewports.Where(v => v.Id.StartsWith("details-") || v.Id.StartsWith("cage-")).ToArray();
            Assert.All(views, v => Near(10, v.Transform.Ratio));
            Assert.Equal(8, views.SelectMany(DetailTitles).Count());
            Assert.All(views.SelectMany(DetailTitles), t => Assert.Contains(" · CAGE ", t));
            Near(15, sheet.Find(RebarXSheet2.HeadDetailSlot).Transform.Ratio);
            Near(15, sheet.Find(RebarXSheet2.ToeDetailSlot).Transform.Ratio);
            var failures = new List<string>();
            SheetTextFitTests.Check("Four cages", sheet, failures);
            Assert.True(failures.Count == 0, string.Join("\n", failures));
        }

        [Fact]
        public void Shared_lines_align_each_cage_separately_and_print_the_ring_mark_first()
        {
            var type = FourCages();
            var scene = DetailsScene.Draw(type, SharedItems(type), 10, "shared");
            var labels = scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().Select(l => l.Text).ToArray();
            Assert.Contains("SPIRAL · CAGES 01–04", labels);
            var rows = scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().ToArray();
            int first = Array.IndexOf(labels, "CAGE 01");
            var body = rows.Skip(first).TakeWhile(l => !l.Text.StartsWith("SPIRAL")).ToArray();
            Assert.Equal(new[] { "CAGE 01", "(03) 20 H12 · L = 12000", "(04) 1 H12 · L = 3100", "+1.5 TURNS AT TOP",
                "CAGE 02", "(03) 19 H12 · L = 12000", "(05) 1 H12 · L = 1050",
                "CAGE 03", "(03) 19 H12 · L = 12000", "(05) 1 H12 · L = 1050",
                "CAGE 04", "(03) 11 H12 · L = 12000", "(06) 1 H12 · L = 3300", "+1.5 TURNS AT TOE" }, body.Select(l => l.Text));
            Assert.True(body[1].Anchor.X > body[0].Anchor.X);
            foreach (int i in new[] { 0, 4, 7, 10 }) Near(body[i].Anchor.Y, body[i + 1].Anchor.Y);
            Assert.All(body, l => Near(body[l.Text.StartsWith("CAGE ") ? 0 : 1].Anchor.X, l.Anchor.X));
            Near(5.2, (body[1].Anchor.Y - body[2].Anchor.Y) * 100);
            Near(6.2, (body[3].Anchor.Y - body[4].Anchor.Y) * 100);
            Assert.Single(labels, l => l == "(07) 20 H20 · L = 3850");
            int ring = Array.IndexOf(labels, "(07) 20 H20 · L = 3850");
            Assert.Equal(new[] { "CAGE 01", "6 OF 20", "CAGE 02", "5 OF 20", "CAGE 03", "5 OF 20", "CAGE 04", "4 OF 20" },
                         labels.Skip(ring + 1).Take(8));
            for (int i = ring + 1; i < ring + 9; i += 2)
            {
                Near(rows[i].Anchor.Y, rows[i + 1].Anchor.Y);
                Near(rows[ring + 2].Anchor.X, rows[i + 1].Anchor.X);
            }
            Near(6, (rows[ring + 2].Anchor.Y - rows[ring + 4].Anchor.Y) * 100);
        }

        private const double Tolerance = 1e-6;

        [Fact]
        public async System.Threading.Tasks.Task Scheduled_spirals_in_all_cases()
        {
            var errors = new List<string>();
            for (int n = 1; n <= 27; n++)
            foreach (var type in PileSchedule.Build(mbi.rebarx.ui.PileInput.Read(await SheetTextFitTests.Book(n)).Project).Types)
            {
                foreach (var zone in type.SpiralZones)
                {
                    var cuts = PileSections.SpiralBars(type, zone).ToArray();
                    if (cuts.Length == 0)
                    {
                        Assert.DoesNotContain(type.Placements, p => p.Role == BarRole.Spiral && p.Row == zone.Row);
                        continue;
                    }
                    var bar = cuts.OrderByDescending(p => p.Bar.Length).First().Bar;
                    var scheduled = type.Zones.Single(z => z.Table == PileTables.Spiral && z.Row == zone.Row);
                    double lap = scheduled.SpiralLap ?? 0;
                    var item = new DetailItem(DetailKind.Spiral, zone, zone.From);
                    var scene = DetailsScene.Draw(type, new[] { item }, 10, "v1");
                    if (n == 16 && bar.Bar == 16)
                    {
                        var words = scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().Select(l => l.Text);
                        Assert.Contains("4.8631 TURNS PER 12000 mm BAR", words);
                        Assert.Contains("CENTRELINE DIAMETER = 784 mm", words);
                        Assert.Contains("LAP 800 mm (50d)", words);
                        Assert.Contains("ANGLE 116.71° · RISE 48.63 mm", words);
                        Assert.Contains(scene.Layers.SelectMany(l => l.Primitives).OfType<Dimension>(), d => d.Text == "729.46 RISE");
                    }
                    var lines = scene.Layers.First().Primitives.Cast<Polyline>().ToArray();
                    var main = lines.TakeWhile((l, i) => i == 0 || l.Points.First().Equals(lines[i - 1].Points.Last())).ToArray();
                    Assert.All(lines, l => Near(bar.Bar / 10 * (l.Stroke.Kind == LineKind.Solid ? 1 : Helix.BackShare), l.Stroke.Width));
                    var next = lines.Except(main).ToArray();
                    var points = main.SelectMany(l => l.Points).ToArray();
                    double diameter = 1000 * (points.Max(p => p.X) - points.Min(p => p.X)) + bar.Bar;
                    double pitch = bar.B.Value, centre = bar.A.Value - bar.Bar;
                    double length = Math.Sqrt(Math.Pow(Math.PI * centre, 2) + pitch * pitch);
                    double rise = 1000 * (main.First().Points.First().Y - main.Min(l => l.Points.Last().Y));
                    void Check(string what, double expected, double actual)
                    {
                        if (double.IsNaN(actual) || Math.Abs(actual - expected) > Tolerance)
                            errors.Add($"{n:00} {bar.Mark} {what} expected {expected} drawn {actual}");
                    }
                    if (bar.Length >= length) Check("outside", bar.A.Value, diameter);
                    Check("turns", bar.Length / length, rise / pitch);
                    for (int i = 1; i + 2 < main.Length; i++)
                        Check("pitch", pitch, 1000 * (main[i].Points.First().Y - main[i + 2].Points.First().Y));
                    double lapRise = lap * pitch / length;
                    if (next.Length > 0)
                    {
                        double extent = 1000 * (next.First().Points.First().Y - next.Last().Points.Last().Y);
                        double nextLength = cuts.First(p => p.Bar != bar || p.PerPile > 1).Bar.Length;
                        Check("continuation", Math.Min(nextLength, Math.Max(lap, length * 400 / 360)), extent * length / pitch);
                        double offset = 1000 * (points.Last().Y - next.First().Points.First().Y) + lapRise;
                        offset -= 0.4 * 10; // Remove the paper gap before checking physical contact.
                        double Distance(double angle) => Math.Sqrt(Math.Pow(centre * Math.Sin(angle / 2), 2)
                            + Math.Pow(offset - pitch * angle / (2 * Math.PI), 2));
                        double lo = 0, hi = Math.PI / 2;
                        for (int j = 0; j < 80; j++)
                        {
                            double step = (hi - lo) / 3;
                            if (Distance(lo + step) < Distance(hi - step)) hi -= step;
                            else lo += step;
                        }
                        Check("contact", bar.Bar, Distance(lo));
                    }
                    // Recover the projected helix from depth at every vertex, including partial ends.
                    var a = scene.Layers.SelectMany(l => l.Primitives).OfType<Dimension>().Single(d => d.Text.StartsWith("A ="));
                    double axis = (a.From.X + a.To.X) / 2;
                    Check("A", bar.A.Value, (a.To.X - a.From.X) * 1000);
                    foreach (var piece in new[] { main, next }.Where(p => p.Length != 0))
                    {
                        double end = piece == next ? next.First().Points.First().Y - lapRise / 1000 : points.Last().Y;
                        foreach (var segment in piece)
                        foreach (var point in segment.Points)
                        {
                            double angle = 2 * Math.PI * ((end - point.Y) * 1000 / pitch + (lap > 0 ? lap : bar.Length) / (2 * length));
                            Check("profile", centre / 2 * Math.Sin(angle), (point.X - axis) * 1000);
                        }
                    }
                }
            }
            Assert.True(errors.Count == 0, string.Join("\n", errors));
        }

        /// <summary>The ring and helix share the section axis on paper, even with different labels below them.</summary>
        [Fact]
        public void Case01_details_share_the_section_axis()
        {
            var type = PileSchedule.Build(BarScheduleFormTests.Case("01-simple-pile")).Types.Single();
            var sheet = Sheet2(type, 3);
            var details = sheet.Find("details-A");
            Near(10, details.Transform.Ratio);
            var captions = new[] { sheet.Find("section-A"), details }.SelectMany(v =>
                v.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().Where(l => l.Size == RebarXSheet2.TitleMm)
                    .Select(l => v.Transform.ToPaper(l.Anchor))).ToArray();
            Assert.Equal(3, captions.Length);
            Assert.All(captions, p => Near(captions[0].Y, p.Y));
            CheckScales(details, 10);
            var bars = details.Scene.Layers.Single(l => l.Id == "details").Primitives;
            var ring = details.Scene.Layers.SelectMany(l => l.Primitives).OfType<ArcDimension>().First();
            var turns = bars.OfType<Polyline>().Where(p => p.Stroke.Role == PileRoles.Spiral).ToArray();
            Assert.True(ring.Bounds.MinX > turns.Max(p => p.Bounds.MaxX));
            double axis = sheet.Find("section-A").Transform.ToPaper(new Point2(0, 0)).Y;
            Near(axis, details.Transform.ToPaper(ring.Centre).Y);
            Near(axis, details.Transform.ToPaper(new Point2(0, (turns.Min(p => p.Bounds.MinY) + turns.Max(p => p.Bounds.MaxY)) / 2)).Y);
        }

        /// <summary>
        /// Case 01's row as the elevation sheet prints it, for the eye: the section, its spiral and its ring on one line (#2780). The two
        /// viewports alone, as the sheet's own SVG writes them, in black, a line for each element.
        /// </summary>
        [Fact]
        public void Case01_the_row_is_as_drawn()
        {
            PlatformSheet sheet = Sheet2(PileSchedule.Build(BarScheduleFormTests.Case("01-simple-pile")).Types.Single(), 3);
            var row = new[] { sheet.Find("section-A"), sheet.Find("details-A") };
            Bounds paper = sheet.Size.Paper, section = row[0].Paper, details = row[1].Paper;
            string svg = SheetSvg.Write(new PlatformSheet(sheet.Size, row, sheet.Print), SheetFont.Read(out _), "row");
            string whole = string.Format(CultureInfo.InvariantCulture, "viewBox=\"0 0 {0} {1}\"", paper.Width, paper.Height);
            Assert.Contains(whole, svg);
            double top = Math.Max(section.MaxY, details.MaxY), bottom = Math.Min(section.MinY, details.MinY);
            string near = string.Format(CultureInfo.InvariantCulture, "viewBox=\"{0:0.###} {1:0.###} {2:0.###} {3:0.###}\"",
                                        section.MinX, paper.Height - top, details.MaxX - section.MinX, top - bottom);
            PictureCheck.WriteOrCompare("rebarx-sheet-row", svg.Replace(whole, near).Replace("var(--drawing-ink)", "#000").Replace("><", ">\n<") + "\n");
        }

        /// <summary>One row would push the second column past the blocks. All four cuts keep their layout.</summary>
        [Fact]
        public void Case11_keeps_both_columns_at_one_to_ten()
        {
            var type = PileSchedule.Build(BarScheduleFormTests.Case("11-four-sections")).Types.Single();
            var layout = RebarXSheet3.Layout(type);
            Near(10, layout.Ratio);
            Assert.False(layout.Row);
            Assert.Equal(4, layout.Units.Count);
            Assert.All(layout.Units, u => Assert.Equal(2, u.Details.Count));
            Assert.Null(RebarXSheet2.DetailsWarning(type));
        }

        /// <summary>A more compact grouping must not promote the scale the ladder selected.</summary>
        [Fact]
        public void A_shorter_row_keeps_the_sections_sheet_scale()
        {
            var layout = RebarXSheet3.Layout(Counts(14, 1600));
            Near(25, layout.Ratio);
            Assert.True(layout.Row);
            Assert.Equal(new[] { DetailKind.Spiral, DetailKind.Ring }, layout.Units.SelectMany(u => u.Details).Select(i => i.Kind));
        }

        private static readonly TitleBlock Title = new TitleBlock("[Legal owner]", "[Project]", "[Client]", "[AB]", "[CD]", "[EF]",
                                                                  TitleBlock.DefaultStatus, "PRJ-RX", null);

        private static readonly IReadOnlyList<string> Notes = new[] { "ALL DIMENSIONS ARE IN mm AND LEVELS IN m. DO NOT SCALE." };

        // P1's two runs of main bars: 20 T25 to 10 m, then 10 T25 to the toe.
        private static LongitudinalZoneRow[] TwoRuns()
            => new[] { new LongitudinalZoneRow(0, "P1", 0, 10000, 20, 25), new LongitudinalZoneRow(1, "P1", 10000, 18000, 10, 25) };

        private static SpiralZoneRow Spiral(int row, double from, double to, double pitch) => new SpiralZoneRow(row, "P1", from, to, 12, pitch);

        // At 1:15 the two-run pile shows 1000 mm above cut-off and 522 below, with 7 and 11 mm margins.
        private const double EnlargedPairHeight = (1000 + 522) / 15.0 + 7 + 11;

        // P1's zones on the diameter given: three cuts, at the top, at 3 m where the spiral opens out and at 10 m where the
        // main bars change.
        private static PileTypeSchedule Three(double diameter)
            => RebarXSheet2Tests.Type(diameter, 18000, TwoRuns(), new[] { Spiral(0, 0, 3000, 100), Spiral(1, 3000, 18000, 150) });

        // Four cuts with spirals beside A, B and D. In a row the shared ring stands with A,
        // otherwise beside C, the first cut without its own spiral.
        private static PileTypeSchedule Four(double diameter, RingZoneRow[] rings = null)
            => RebarXSheet2Tests.Type(diameter, 18000, TwoRuns(),
                                      new[] { Spiral(0, 0, 3000, 100), Spiral(1, 3000, 15000, 150), Spiral(2, 15000, 18000, 100) }, null, rings);

        // P1's zones with the spiral changing at 6 m as well: five cuts, A to E.
        private static PileTypeSchedule Five(double diameter)
            => RebarXSheet2Tests.Type(diameter, 18000, TwoRuns(),
                                      new[] { Spiral(0, 0, 3000, 100), Spiral(1, 3000, 6000, 150), Spiral(2, 6000, 15000, 125), Spiral(3, 15000, 18000, 100) });

        // Four's spiral zones with runs of main bars of one length: more than three cuts, and, from nine runs, a main bars' column
        // too wide for the elevation sheet's head and toe details side by side.
        private static PileTypeSchedule Runs(int runs, double diameter)
            => RebarXSheet2Tests.Type(diameter, 18000,
                                      Enumerable.Range(0, runs).Select(i => new LongitudinalZoneRow(i, "P1", i * 18000.0 / runs, (i + 1) * 18000.0 / runs, runs + 11 - i, 25)).ToArray(),
                                      new[] { Spiral(0, 0, 3000, 100), Spiral(1, 3000, 15000, 150), Spiral(2, 15000, 18000, 100) });

        private static PlatformSheet Sheet2(PileTypeSchedule type, int sheets)
            => RebarXSheet2.Of(type, Title, Notes, Array.Empty<Party>(), Array.Empty<Revision>(), Array.Empty<Reference>(), null, sheets, "v1");

        private static PlatformSheet Sheet3(PileTypeSchedule type, int sheets = 4)
            => RebarXSheet3.Of(type, Title, Notes, Array.Empty<Party>(), Array.Empty<Revision>(), Array.Empty<Reference>(), null, sheets, "v1");

        /// <summary>The spiral details in the six workbook cases give turns only to the scheduled marks.</summary>
        [Theory]
        [InlineData(1, 9000, "+1.5 TURNS AT TOP AND TOE")]
        [InlineData(2, 18000, "+1.5 TURNS AT TOP +1.5 TURNS AT TOE")]
        [InlineData(7, 11500, "+1.5 TURNS AT TOP +1.5 TURNS AT TOE")]
        [InlineData(16, 24900, "+1.5 TURNS AT TOP +1.5 TURNS AT TOE")]
        [InlineData(21, 24900, "+1.5 TURNS AT TOP +1.5 TURNS AT TOE")]
        [InlineData(22, 18000, "+1.5 TURNS AT TOP +1.5 TURNS AT TOE")]
        public void Spiral_turns_by_mark(int number, double length, string expected)
        {
            bool bundled = number == 16 || number == 21;
            string id = bundled ? "TP1" : "P1";
            var project = new PileProject(
                bundled ? new PilePreferences(12000, 43.75, 50, 48, 80, cover: 100, projection: 53.125, embedment: 75, bottomCover: 100, showLapSections: true)
                        : new PilePreferences(12000, 60, 48, 48, 100, cover: 100, projection: 40, embedment: 75, bottomCover: 100,
                                              fullStockBars: number == 22 ? FullStockBars.FromBottom : FullStockBars.FromTop),
                new[] { new PileTypeRow(0, id, bundled ? 1000 : 1200, 100, length, 1) },
                bundled ? new[] { new LongitudinalZoneRow(0, id, 0, 20900, 26, 32, 2),
                                  number == 21 ? new LongitudinalZoneRow(1, id, 20900, length, 26, 25, 2)
                                               : new LongitudinalZoneRow(1, id, 20900, length, 13, 32) }
                        : new[] { new LongitudinalZoneRow(0, id, 0, length, 12, 25) },
                bundled ? new[] { new SpiralZoneRow(0, id, 0, 20900, 16, 150), new SpiralZoneRow(1, id, 20900, length, 12, 150) }
                        : new[] { Spiral(0, 0, length, 150) },
                new[] { new RingZoneRow(0, id, 0, length, 20, 2000) },
                new[] { new PileRow(0, "P-01", id, 1000, 2000, -2, -2.1 - length / 1000, cap: "PC1") },
                new[] { new PileCapRow(0, "PC1", bundled ? 2500 : 1500) });
            var type = PileSchedule.Build(project).Types.Single();
            var sheet = number == 21 ? Sheet3(type) : Sheet2(type, 3);
            var notes = new List<string>();
            foreach (var view in Named(sheet, "details-"))
                foreach (Label line in view.Scene.Layers.Single(l => l.Id == "details.texts").Primitives.OfType<Label>())
                {
                    if (!line.Text.Contains("+") && !line.Text.StartsWith("AT ", StringComparison.Ordinal)) continue;
                    Assert.True(view.Transform.ToPaper(line.Anchor).X + DetailParts.Width(line.Text) <= view.Paper.MaxX + Tolerance, line.Text);
                    notes.Add(line.Text.Split(':').Last().Trim());
                }
            Assert.Equal(expected, string.Join(" ", notes.OrderByDescending(note => note.Contains("TOP"))));
        }

        private static Viewport[] Named(PlatformSheet sheet, string prefix)
            => sheet.Viewports.Where(v => v.Id.StartsWith(prefix, StringComparison.Ordinal)).ToArray();

        // The details' titles, SPIRAL ... and RING ..., each ending with its scale.
        private static IEnumerable<string> DetailTitles(Viewport details)
            => details.Scene.Layers.Single(l => l.Id == "details.texts").Primitives.OfType<Label>().Select(l => l.Text)
                      .Where(t => t.StartsWith("SPIRAL ", StringComparison.Ordinal) || t.StartsWith("RING ", StringComparison.Ordinal));

        private static void CheckScales(Viewport details, double ratio)
        {
            var labels = details.Scene.Layers.Single(l => l.Id == "details.texts").Primitives.Cast<Label>().ToArray();
            foreach (var title in labels.Where(l => l.Size == RebarXSheet2.TitleMm))
            {
                var scale = labels[Array.IndexOf(labels, title) + 1];
                Assert.Equal("SCALE " + SectionUnits.Scale(ratio), scale.Text);
                Near(title.Anchor.X, scale.Anchor.X);
                Assert.True(title.Anchor.Y > scale.Anchor.Y);
                Assert.Equal(LabelAlignment.BottomCentre, title.Alignment);
                Assert.Equal(LabelAlignment.BottomCentre, scale.Alignment);
            }
        }

        private static string[] TitleBlockTexts(PlatformSheet sheet)
            => sheet.Viewports[0].Scene.Layers.Where(l => l.Id == "block.title").SelectMany(l => l.Primitives).OfType<Label>()
                    .Select(l => l.Text).ToArray();

        /// <summary>Generated sheet text uses ungrouped numbers, including dimensions, notes and the title block.</summary>
        [Theory]
        [InlineData(false, false)]
        [InlineData(true, false)]
        [InlineData(false, true)]
        public void Sheet_numbers_have_no_thousands_separator(bool bundled, bool capped)
        {
            var preferences = new PilePreferences(12000, 60, 60, 60, 100, roundAsCode: false,
                barShapeReference: BarShapeReference.Bs8666Of2005, cover: 75, projection: 40, embedment: 75,
                maxLiftedCageLength: Example.AnyCage, showLapSections: false);
            var runs = bundled ? new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, 20, 25, 2) } : TwoRuns();
            var type = RebarXSheet2Tests.Type(1200, 18000, runs,
                new[] { Spiral(0, 0, 3000, 100), Spiral(1, 3000, 10000, 150), Spiral(2, 10000, 15000, 125), Spiral(3, 15000, 18000, 100) },
                capped ? 1500 : (double?)null);
            var notes = SheetNotes.Lines(type, preferences, Array.Empty<string>());
            if (bundled) Assert.Contains(notes, line => line.Contains("STAGGERED"));

            // No key plan or user-entered notes. The paper viewport includes both notes and title.
            var sheets = new[]
            {
                RebarXSheet2.Of(type, Title, notes, 4, "v1"),
                RebarXSheet3.Of(type, Title, notes, Array.Empty<Party>(), Array.Empty<Revision>(), Array.Empty<Reference>(), null, 4, "v1")
            };
            foreach (var sheet in sheets)
            {
                var primitives = sheet.Viewports.SelectMany(v => v.Scene.Layers).SelectMany(l => l.Primitives).ToList();
                var texts = primitives.OfType<Label>().Select(l => l.Text)
                    .Concat(primitives.OfType<Dimension>().Select(d => d.Text))
                    .Concat(primitives.OfType<ArcDimension>().Select(d => d.Text));
                Assert.All(texts, text => Assert.DoesNotMatch("[0-9],[0-9]{3}", text ?? ""));
            }
        }

        private static void Near(double expected, double actual) => Assert.InRange(actual, expected - Tolerance, expected + Tolerance);

        private static void Box(double minX, double minY, double maxX, double maxY, Bounds actual)
        {
            Near(minX, actual.MinX);
            Near(minY, actual.MinY);
            Near(maxX, actual.MaxX);
            Near(maxY, actual.MaxY);
        }

        [Fact]
        public void Sheet2_SectionsTooTallAt1To10_AreDrawnAt1To20_WithTheirDetailsAt1To20()
        {
            // P1's three cuts on a 1500 mm pile. At 1:10 its units, 197.04 by 180.25 mm, need 114.25 + 3 x (2 + 180.25) = 661 mm
            // of the column's 574, with the details or without. At 1:20 they are 122.04 by 105.25 mm and need
            // the additional depth of the spiral labels is included in the height of the stack.
            PileTypeSchedule type = Three(1500);
            PlatformSheet sheet = Sheet2(type, 3);
            Assert.Null(RebarXSheet2.DetailsLeftOut(type));

            Viewport[] sections = Named(sheet, "section-"), details = Named(sheet, "details-");
            Assert.Equal(new[] { "section-A", "section-B", "section-C" }, sections.Select(v => v.Id));
            Assert.Equal(new[] { "details-A", "details-B", "details-C" }, details.Select(v => v.Id));
            Assert.Equal(6, details.SelectMany(DetailTitles).Count());
            Assert.All(sections.Concat(details), v => Near(20, v.Transform.Ratio));
            Assert.All(details, v => CheckScales(v, 20));

            for (int i = 0; i < sections.Length; i++)
            {
                Near(sections[i].Paper.MaxX + 6, details[i].Paper.MinX);
                Near(SectionUnits.DetailsWidth(type, 20) + 6 + DetailsScene.Widths(type, 20).Ring, details[i].Paper.Width);
                Assert.True(details[i].Paper.Height >= 105.25);
                if (i > 0) Near(details[i - 1].Paper.MinY - 2, details[i].Paper.MaxY);
            }

            // The elevation sheet draws the sections, so its title block still names them.
            Assert.Contains("24 PILES \u00B7 DIAMETER 1500 \u00B7 ELEVATION AND SECTIONS", TitleBlockTexts(sheet));
        }

        [Fact]
        public void Sheet2_SectionsTooWideAt1To10_AreDrawnAt1To20()
        {
            // #1541: with two runs of main bars and cover 75, a pile over about 1,750 mm has its section and its details' box
            // at 1:10 pass into the blocks column, whatever its number of cuts. At 1:20 they take half the room the pile did.
            // P1's main bars and one spiral zone give two cuts, at the top and at 10 m where the main bars change.
            foreach (double diameter in new[] { 1800.0, 2000, 2400 })
            {
                PileTypeSchedule type = RebarXSheet2Tests.Type(diameter, 18000, TwoRuns(), new[] { Spiral(0, 0, 18000, 150) });
                Assert.Equal(2, PileSections.CutsOf(type).Count);
                PlatformSheet sheet = Sheet2(type, 3);
                Viewport[] drawn = Named(sheet, "section-").Concat(Named(sheet, "details-")).ToArray();
                Assert.Equal(2, Named(sheet, "section-").Length);
                Assert.Equal(diameter == 2400 ? 2 : 4, Named(sheet, "details-").SelectMany(DetailTitles).Count());
                Assert.All(drawn, v => Near(20, v.Transform.Ratio));
                Assert.All(drawn, v => Assert.True(v.Paper.MaxX <= RebarXSheet2.BlocksColumn.MinX, v.Id + " " + v.Paper));
            }

            // A 1600 mm pile still fits the column at 1:10.
            PileTypeSchedule fits = RebarXSheet2Tests.Type(1600, 18000, TwoRuns(), new[] { Spiral(0, 0, 18000, 150) });
            Assert.All(Named(Sheet2(fits, 3), "section-"), v => Near(10, v.Transform.Ratio));
        }

        [Fact]
        public void Sheet2_ATypeTooTallEvenAt1To25_IsRefused_NamingTheBoxAndTheScale()
        {
            // P1's three cuts on a 3100 mm pile: at 1:25 its units are 30.25 + 124 = 154.25 mm tall and need
            // 114.25 + 3 x (2 + 154.25) = 583 mm of the column's 574.
            PileTypeSchedule type = Three(3100);
            var e = Assert.Throws<InvalidOperationException>(() => Sheet2(type, 3));
            Assert.Equal("The box \"detail-pile-head\" and 3 sections at 1:25, each 154.25 mm tall, need 583 mm down the middle "
                         + "column and the frame's drawing area has 574 mm: the pile type does not fit the elevation sheet.", e.Message);
            Assert.Throws<InvalidOperationException>(() => RebarXSheet2.Slots(type));
            Assert.Throws<InvalidOperationException>(() => RebarXSheet2.DetailsLeftOut(type));
        }

        // The owner's choice A on #1670 (2026-12-27): three cuts too tall for the column at 1:20, from 2500 mm, are drawn at 1:25 on
        // the same sheet, every detail beside them. 2400 mm, which 1:20 holds, keeps it.
        [Theory]
        [InlineData(2400.0, 20.0)]
        [InlineData(2500.0, 25.0)]
        [InlineData(3000.0, 25.0)]
        public void Sheet2_SectionsTooTallAt1To20_AreDrawnAt1To25_WithTheirDetails(double diameter, double ratio)
        {
            PileTypeSchedule type = Three(diameter);
            Assert.False(RebarXSheet3.Needed(type));
            Assert.Null(RebarXSheet2.DetailsLeftOut(type));
            PlatformSheet sheet = Sheet2(type, 3);
            Viewport[] sections = Named(sheet, "section-"), details = Named(sheet, "details-");
            Assert.Equal(new[] { "section-A", "section-B", "section-C" }, sections.Select(v => v.Id));
            Assert.All(sections.Concat(details), v => Near(ratio, v.Transform.Ratio));
            string[] titles = details.SelectMany(DetailTitles).ToArray();
            Assert.Equal(diameter == 2500 ? 6 : 3, titles.Length);
            Assert.All(details, v => CheckScales(v, ratio));
            if (ratio < 25) return;

            // At 1:25 the last ring's words end over the frame's bottom centring mark, 10 mm tall, with 1 mm clear.
            Assert.All(details.SelectMany(CentringMarks.Words), w => Assert.True(w.MinY >= 21 - Tolerance
                || w.MinX >= RebarXSheet2.Size.Width / 2 + 1 || w.MaxX <= RebarXSheet2.Size.Width / 2 - 1, w.ToString()));
        }

        // One run of main bars and three spiral zones, 6 m each, unless a test gives its own: the ring's detail shares the last cut.
        private static PileTypeSchedule ThreeZones(double diameter, double[] pitches, RingZoneRow[] rings = null, double cage = 18000, double? cap = null)
            => RebarXSheet2Tests.Type(diameter, cage, new[] { new LongitudinalZoneRow(0, "P1", 0, cage, 28, 32) },
                                      pitches.Select((pitch, i) => Spiral(i, cage / 3 * i, cage / 3 * (i + 1), pitch)).ToArray(), cap,
                                      rings ?? new[] { new RingZoneRow(0, "P1", 0, cage, 20, 2000) });

        private static PileTypeSchedule TallStock() => ThreeZones(800, new[] { 300.0, 350.0, 300.0 });

        /// <summary>The spiral alone stands beside the section and needs no second column.</summary>
        [Fact]
        public void A_spiral_alone_shares_its_sections_axis()
        {
            var type = RebarXSheet2Tests.Type(1000, 9000, new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 12, 25) },
                new[] { Spiral(0, 0, 9000, 150) }, rings: Array.Empty<RingZoneRow>());
            var sheet = Sheet2(type, 3);
            var details = Assert.Single(Named(sheet, "details-"));
            var turns = details.Scene.Layers.Single(l => l.Id == "details").Primitives.OfType<Polyline>();
            var section = sheet.Find("section-A");
            Near(section.Paper.MaxX + 6, details.Paper.MinX);
            Near(SectionUnits.DetailsWidth(type, 10), details.Paper.Width);
            double middle = (turns.Min(p => p.Bounds.MinY) + turns.Max(p => p.Bounds.MaxY)) / 2;
            Near(section.Transform.ToPaper(new Point2(0, 0)).Y, details.Transform.ToPaper(new Point2(0, middle)).Y);
        }

        // At 1:25 the one column comes first: a unit grown by a spiral and the ring under it fits too, and prints the ring's words at
        // the height of the frame's bottom centring mark (#1670).
        [Theory]
        [InlineData(2500.0)]
        [InlineData(2600.0)]
        [InlineData(2800.0)]
        public void Sheet2_At1To25_TheRingUnderASpiral_EndsOverTheCentringMark(double diameter)
        {
            PileTypeSchedule type = ThreeZones(diameter, new[] { 100.0, 150.0, 200.0 });
            Viewport[] sections = Named(Sheet2(type, 3), "section-"), details = Named(Sheet2(type, 3), "details-");
            Assert.All(sections.Concat(details), v => Near(25, v.Transform.Ratio));
            Assert.Equal(diameter == 2800 ? 4 : 6, details.SelectMany(DetailTitles).Count());
            Assert.All(sections, v => Near(sections[0].Paper.Height, v.Paper.Height));
            Assert.All(details.SelectMany(CentringMarks.Words), w => Assert.True(w.MinY >= 21 - Tolerance
                || w.MinX >= RebarXSheet2.Size.Width / 2 + 1 || w.MaxX <= RebarXSheet2.Size.Width / 2 - 1, w.ToString()));
        }

        // The one column ends with the last section, a tall last spiral over the ring included: it does not hang under it (#1670).
        [Theory]
        [InlineData(2500.0)]
        [InlineData(2600.0)]
        public void Sheet2_At1To25_TheOneColumnEndsWithTheLastSection(double diameter)
        {
            PlatformSheet sheet = Sheet2(ThreeZones(diameter, new[] { 100.0, 150.0, 300.0 }), 3);
            Viewport[] sections = Named(sheet, "section-"), details = Named(sheet, "details-");
            Assert.Equal(6, details.SelectMany(DetailTitles).Count());
            Assert.All(sections.Concat(details), v => Near(25, v.Transform.Ratio));
            Assert.True(details.Last().Paper.MinY >= sections.Last().Paper.MinY - Tolerance, details.Last().Paper + " " + sections.Last().Paper);
        }

        // A pile whose details stand beside their own sections keeps them there, and its heading, though one column would hold them.
        [Fact]
        public void Sheet2_DetailsThatFitBesideTheirSections_DoNotMoveToOneColumn()
        {
            PileTypeSchedule type = Three(1500);
            RebarXSheet2.Layout layout = RebarXSheet2.Layout.Of(type);
            Assert.NotNull(SectionUnits.OneColumn(type, RebarXSheet2.Arrangements(type, RebarXSheet2.Assign(PileSections.CutsOf(type))).Last(), 20, 100));
            Assert.False(layout.OneColumn);
            Assert.True(layout.Heading);
            Assert.All(layout.Sections.Units, u => { Near(u.Section.MinY, u.DetailsBox.Value.MinY); Near(u.Section.MaxY, u.DetailsBox.Value.MaxY); });
        }

        [Fact]
        public void Tall_spirals_keep_the_section_scale()
        {
            PileTypeSchedule type = ThreeZones(1200, new[] { 250.0, 200.0, 250.0 });
            Assert.Null(RebarXSheet2.DetailsLeftOut(type));
            var full = RebarXSheet2.Assign(PileSections.CutsOf(type));
            double unit = SectionUnits.Height(type, 10);
            Assert.Null(SectionUnits.OneColumn(type, full, 10, RebarXSheet2.Size.Height - 10 - 3 * unit - 2 * SectionUnits.GapMm));
            var layouts = Layouts(type);
            Assert.All(layouts, p => Near(10, p.Ratio));
            Assert.Equal(3, layouts.SelectMany(p => p.AllDetails).Count(i => i.Kind == DetailKind.Spiral));
        }

        // Repeated cuts can share a detail where the column has no room.
        [Fact]
        public void Sheet2_RepeatedCuts_KeepTheirDetailsWhenThereIsRoom()
        {
            PileTypeSchedule type = RebarXSheet2Tests.Type(2500, 18000,
                Enumerable.Range(0, 3).Select(i => new LongitudinalZoneRow(i, "P1", i * 6000, (i + 1) * 6000, 30 - 5 * i, 25)).ToArray(),
                new[] { Spiral(0, 0, 18000, 150) });
            Assert.All(RebarXSheet2.Assign(PileSections.CutsOf(type)), items => Assert.Equal(2, items.Count));
            PlatformSheet sheet = Sheet2(type, 3);
            Assert.Equal(3, Named(sheet, "section-").Length);
            Assert.All(Named(sheet, "section-"), v => Near(25, v.Transform.Ratio));
            Assert.Equal(2, Named(sheet, "details-").SelectMany(DetailTitles).Count());
            Assert.Equal("details-C", Assert.Single(RebarXSheet2.Slots(type)).Id);
        }

        [Fact]
        public void Overflow_keeps_all_details_at_one_to_twenty_five()
        {
            PileTypeSchedule type = ThreeZones(3000, new[] { 100.0, 150.0, 200.0 },
                Enumerable.Range(0, 3).Select(i => new RingZoneRow(i, "P1", i * 6000, (i + 1) * 6000, new[] { 16, 20, 25 }[i], 2000)).ToArray());
            Assert.All(Layouts(type), p => Near(25, p.Ratio));
            Assert.Equal(6, Layouts(type).Sum(p => p.AllDetails.Count()));
            Assert.Null(RebarXSheet2.DetailsWarning(type));
        }

        [Fact]
        public void Sheet2_At1To25_ATypeWithNoSpiralAndNoRing_IsDrawn()
        {
            PileTypeSchedule type = RebarXSheet2Tests.Type(2500, 18000,
                Enumerable.Range(0, 3).Select(i => new LongitudinalZoneRow(i, "P1", i * 6000, (i + 1) * 6000, 30 - 5 * i, 25)).ToArray(),
                Array.Empty<SpiralZoneRow>(), null, Array.Empty<RingZoneRow>());
            Assert.Null(RebarXSheet2.DetailsLeftOut(type));
            Assert.All(Named(Sheet2(type, 3), "section-"), v => Near(25, v.Transform.Ratio));
        }

        // A sheet that has its details beside its sections once its main bars' heading is left out keeps them there.
        [Fact]
        public void Sheet2_OneRun_LeavesOutItsHeading_BeforeItsDetailsTakeOneColumn()
        {
            PileTypeSchedule type = ThreeZones(2300, new[] { 100.0, 150.0, 200.0 }, null, 9000, 1500);
            Viewport[] details = Named(Sheet2(type, 3), "details-");
            Assert.Equal(6, details.SelectMany(DetailTitles).Count());
            double[] titles = details.SelectMany(v => v.Scene.Layers.Single(l => l.Id == "details.texts").Primitives.OfType<Label>()
                .Where(l => l.Text.StartsWith("SPIRAL ", StringComparison.Ordinal) || l.Text.StartsWith("RING ", StringComparison.Ordinal))
                .Select(l => Math.Round(v.Transform.ToPaper(l.Anchor).X, 3))).Distinct().ToArray();
            Assert.Equal(2, titles.Length);                      // the ring stands right of its spiral, not under it
        }

        // Six cuts from six spiral zones of 3 m, at 1000 and 1100 mm by turns, under 20 bars of 25 mm (ChatGPT's case on #2471).
        private static PileTypeSchedule Six(double diameter, params double[] ringSizes)
            => RebarXSheet2Tests.Type(diameter, 18000, new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, 20, 25) },
                Enumerable.Range(0, 6).Select(i => Spiral(i, 3000 * i, 3000 * i + 3000, i % 2 == 0 ? 1000 : 1100)).ToArray(), null,
                ringSizes.Select((size, i) => new RingZoneRow(i, "P1", 18000.0 / ringSizes.Length * i, 18000.0 / ringSizes.Length * (i + 1), size, 2000)).ToArray());

        [Theory]
        [InlineData(2700.0)]
        [InlineData(3000.0)]
        public void Six_cuts_keep_all_bar_sizes_and_their_scale(double diameter)
        {
            string[] spirals = { "spiral 0-3000", "spiral 3000-6000", "spiral 6000-9000", "spiral 9000-12000", "spiral 12000-15000", "spiral 15000-18000" };
            foreach (bool three in new[] { false, true })
            {
                PileTypeSchedule type = three ? Six(diameter, 16, 20, 25) : Six(diameter, 20);
                var pages = SectionSheets(type);
                var views = pages.SelectMany(p => p.Viewports.Skip(1)).ToArray();
                Assert.Equal(new[] { "section-A", "section-B", "section-C", "section-D", "section-E", "section-F" }, views.Where(v => v.Id.StartsWith("section-")).Select(v => v.Id));
                Assert.All(views, v => Near(25, v.Transform.Ratio));
                var drawn = Layouts(type).SelectMany(p => p.AllDetails).ToList();
                Assert.Equal(spirals, drawn.Where(d => d.Kind == DetailKind.Spiral).Select(d => d.ToString()));
                Assert.Equal(three ? new[] { 16.0, 20, 25 } : new[] { 20.0 },
                    drawn.Where(d => d.Kind == DetailKind.Ring).Select(d => d.Zone.Bar).Distinct().OrderBy(b => b));
                Assert.Equal(drawn.Count, views.Where(v => v.Id.StartsWith("details-")).SelectMany(DetailTitles).Count());
                Assert.Null(RebarXSheet2.DetailsWarning(type));
            }
        }

        private static PlatformSheet[] SectionSheets(PileTypeSchedule type)
            => Enumerable.Range(0, RebarXSheet3.Count(type)).Select(i => RebarXSheet3.Of(type, Title, Notes, Array.Empty<Party>(),
                Array.Empty<Revision>(), Array.Empty<Reference>(), null, ProjectSheets.ScheduleOf(type), "v1", page: i)).ToArray();

        [Fact]
        public void Additional_sections_sheets_precede_the_bar_schedule()
        {
            PileTypeSchedule type = Six(3000, 16, 20, 25, 28, 32, 40);
            var pages = SectionSheets(type);
            Assert.True(pages.Length > 1);
            Assert.Equal(6, pages.Sum(p => Named(p, "section-").Length));
            Assert.Equal(2 + pages.Length, ProjectSheets.ScheduleOf(type));
            Assert.Equal(9 + pages.Length, ProjectSheets.ScheduleOf(type, 8));
            var drawn = Layouts(type).SelectMany(p => p.AllDetails).ToArray();
            Assert.Equal(6, drawn.Count(d => d.Kind == DetailKind.Spiral));
            Assert.Equal(new[] { 16.0, 20, 25, 28, 32, 40 }, drawn.Where(d => d.Kind == DetailKind.Ring).Select(d => d.Zone.Bar).OrderBy(b => b));
            Assert.Null(RebarXSheet2.DetailsWarning(type));
        }

        [Fact]
        public void DetailsWarning_explains_identical_adjacent_zones()
        {
            double[] pitches = { 1000, 1000, 1100, 1000, 1100, 1000, 1100 };
            PileTypeSchedule type = RebarXSheet2Tests.Type(3000, 21000, new[] { new LongitudinalZoneRow(0, "P1", 0, 21000, 20, 25) },
                pitches.Select((pitch, i) => Spiral(i, 3000 * i, 3000 * i + 3000, pitch)).ToArray(), null,
                new[] { new RingZoneRow(0, "P1", 0, 9000, 16, 2000), new RingZoneRow(1, "P1", 9000, 15000, 20, 2000), new RingZoneRow(2, "P1", 15000, 21000, 25, 2000) });
            Assert.Equal(6, PileSections.CutsOf(type).Count);
            Assert.Equal("Sheet 2 for pile type P1 has no detail of the spiral from 3000 to 6000 mm: the bar and pitch are the same as in the zone beside it, "
                         + "whose section and detail stand for both.", RebarXSheet2.DetailsWarning(type));
        }

        // One cut and two on the widest pile the owner was promised: every detail is drawn, at 1:20.
        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        public void Sheet2_OneOrTwoCutsAt3000_HaveEveryDetail(int cuts)
        {
            SpiralZoneRow[] spirals = cuts == 1 ? new[] { Spiral(0, 0, 18000, 150) } : new[] { Spiral(0, 0, 9000, 100), Spiral(1, 9000, 18000, 150) };
            PileTypeSchedule type = RebarXSheet2Tests.Type(3000, 18000, new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, 28, 32) }, spirals);
            PlatformSheet sheet = Sheet2(type, 3);
            Assert.Equal(cuts, Named(sheet, "section-").Length);
            Assert.Equal(cuts + 1, Named(sheet, "details-").SelectMany(DetailTitles).Count());
            Assert.All(Named(sheet, "section-").Concat(Named(sheet, "details-")), v => Near(20, v.Transform.Ratio));
            Assert.Null(RebarXSheet2.DetailsWarning(type));
        }

        // A section at a lap, when the project requests one, names both of the bars that lap.
        [Theory]
        [InlineData(2700.0, 1)]
        [InlineData(3000.0, 1)]
        [InlineData(3000.0, 2)]
        public void Sections_AtALap_At1To25_NoNameTouchesAnotherOrItsLine(double diameter, int bundle)
        {
            PileTypeSchedule type = RebarXSheet2Tests.Type(diameter, 18000,
                new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 72, 32, bundle), new LongitudinalZoneRow(1, "P1", 9000, 18000, 72, 25, bundle) },
                new[] { Spiral(0, 0, 3000, 100), Spiral(1, 3000, 15000, 150), Spiral(2, 15000, 18000, 100) }, null, null, 12000, 0, true);
            SectionCut lap = PileSections.CutsOf(type).First(c => c.AtLap);
            Viewport[] sections = Named(RebarXSheet3.Needed(type) ? Sheet3(type) : Sheet2(type, 3), "section-");
            Assert.All(sections, v => { Near(25, v.Transform.Ratio); NamesClear(v, DetailParts.Line); });
            Assert.True(sections.Single(v => v.Id == "section-" + lap.Letter).Scene.Layers.Single(l => l.Id == "callouts").Primitives.OfType<Label>().Count() >= 5);
        }

        // Two spiral zones alike and one under the other are one section and one detail: the user is told of the other (#2470).
        [Fact]
        public void DetailsWarning_NamesTheSpiralZoneAnotherStandsFor()
        {
            LongitudinalZoneRow[] run = { new LongitudinalZoneRow(0, "P1", 0, 18000, 28, 32) };
            PileTypeSchedule alike = RebarXSheet2Tests.Type(3000, 18000, run, new[] { Spiral(0, 0, 4500, 100), Spiral(1, 4500, 9000, 100), Spiral(2, 9000, 13500, 150), Spiral(3, 13500, 18000, 200) });
            Assert.Equal(3, PileSections.CutsOf(alike).Count);
            Assert.Equal("Sheet 1 for pile type P1 has no detail of the spiral from 4500 to 9000 mm: the bar and pitch are the same as in the zone beside it, "
                         + "whose section and detail stand for both.", RebarXSheet2.DetailsWarning(alike));
            Assert.Null(RebarXSheet2.DetailsWarning(ThreeZones(3000, new[] { 100.0, 150.0, 200.0 })));
            Assert.Null(RebarXSheet2.DetailsWarning(Four(3000)));
        }

        // Each name's box on paper stands clear of the others' boxes and of the lines to their bars.
        private static void NamesClear(Viewport section, double line)
        {
            Layer callouts = section.Scene.Layers.Single(l => l.Id == "callouts");
            Label[] names = callouts.Primitives.OfType<Label>().ToArray();
            Polyline[] leaders = callouts.Primitives.OfType<Polyline>().ToArray();
            Assert.True(names.Length >= 3);
            Assert.Equal(names.Length, leaders.Length);
            Bounds[] boxes = names.Select(n => (At: section.Transform.ToPaper(n.Anchor), n.Text))
                .Select(n => new Bounds(n.At.X, n.At.Y - line / 2, n.At.X + DetailParts.Width(n.Text), n.At.Y + line / 2)).ToArray();
            for (int i = 0; i < names.Length; i++)
                for (int j = 0; j < names.Length; j++)
                {
                    if (i == j) continue;
                    Assert.False(boxes[i].MinX < boxes[j].MaxX && boxes[j].MinX < boxes[i].MaxX
                                 && boxes[i].MinY < boxes[j].MaxY - Tolerance && boxes[j].MinY < boxes[i].MaxY - Tolerance, section.Id + " " + names[i].Text + " over " + names[j].Text);
                    Point2[] to = leaders[j].Points.Select(p => section.Transform.ToPaper(p)).ToArray();
                    Assert.False(to.Any(p => p.Y > boxes[i].MinY + Tolerance && p.Y < boxes[i].MaxY - Tolerance)
                                 && to.Max(p => p.X) > boxes[i].MinX && to.Min(p => p.X) < boxes[i].MaxX, section.Id + " " + names[j].Text + "'s line in " + names[i].Text);
                }
        }

        // Two bundles leave one gap at the right: the spiral's and the ring's names take two places in it (#1670). They were on one line.
        [Theory]
        [InlineData(1200.0, 2, 10.0)]
        [InlineData(2000.0, 2, 20.0)]
        [InlineData(2500.0, 2, 25.0)]
        [InlineData(3000.0, 2, 25.0)]
        [InlineData(3000.0, 1, 25.0)]
        public void Sections_OfFourBars_NoNameTouchesAnotherOrItsLine(double diameter, int bundle, double ratio)
        {
            var run = new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, 4, 32, bundle) };
            Viewport[] two = Named(Sheet2(RebarXSheet2Tests.Type(diameter, 18000, run, new[] { Spiral(0, 0, 6000, 100), Spiral(1, 6000, 12000, 150), Spiral(2, 12000, 18000, 200) }), 3), "section-");
            Assert.All(two, v => Near(ratio, v.Transform.Ratio));
            Viewport[] three = Named(Sheet3(RebarXSheet2Tests.Type(diameter, 18000, run,
                new[] { Spiral(0, 0, 4000, 100), Spiral(1, 4000, 9000, 150), Spiral(2, 9000, 14000, 200), Spiral(3, 14000, 18000, 250) })), "section-");
            Assert.All(two.Concat(three), v => NamesClear(v, v.Transform.Ratio == 25 ? DetailParts.Line : 1.45 * RebarXSheet2.TextMm));
        }

        // The shorter bar labels change where the leaders can end at 1:10 and 1:20.
        [Theory]
        [InlineData(1200.0, 20, 1, 10.0, "61.798,15.358 56.3,36.699 70.046,7.368")]
        [InlineData(1200.0, 20, 2, 10.0, "61.798,-14.274 61.798,14.274 56.3,30.506 70.046,0")]
        [InlineData(2000.0, 28, 1, 20.0, "51.798,9.98 46.3,32.492 60.046,4.876")]
        [InlineData(2000.0, 28, 2, 20.0, "51.798,-9.363 51.798,9.363 46.3,35.925 60.046,0")]
        public void Section_AtTheFinerScales_KeepsItsNamesPlaces(double diameter, int bars, int bundle, double ratio, string places)
        {
            PileTypeSchedule type = RebarXSheet2Tests.Type(diameter, 18000, new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, bars, 32, bundle) },
                                                           new[] { Spiral(0, 0, 9000, 100), Spiral(1, 9000, 18000, 150) });
            Point2[] at = SectionScene.OnSheet(type, PileSections.CutsOf(type)[0], ratio, "v").Layers.Single(l => l.Id == "callouts").Primitives.OfType<Label>()
                                      .Select(l => new Point2(l.Anchor.X * 1000 / ratio, l.Anchor.Y * 1000 / ratio)).ToArray();
            double[][] expected = places.Split(' ').Select(p => p.Split(',').Select(n => double.Parse(n, CultureInfo.InvariantCulture)).ToArray()).ToArray();
            Assert.Equal(expected.Length, at.Length);
            for (int i = 0; i < at.Length; i++)
            {
                Assert.InRange(at[i].X, expected[i][0] - 0.001, expected[i][0] + 0.001);
                Assert.InRange(at[i].Y, expected[i][1] - 0.001, expected[i][1] + 0.001);
            }
        }

        // The crowded sections: laps of two bar sizes, and bundles (#1670).
        [Theory]
        [InlineData(2700.0, 1)]
        [InlineData(3000.0, 1)]
        [InlineData(2700.0, 2)]
        [InlineData(3000.0, 2)]
        public void Sheet3_At1To25_NoNameCoversAnother(double diameter, int bundle)
        {
            foreach (int bars in new[] { 24, 30, 36, 44 })
            {
                PileTypeSchedule type = RebarXSheet2Tests.Type(diameter, 18000,
                    new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, bars, 32, bundle), new LongitudinalZoneRow(1, "P1", 9000, 18000, bars - 4, 25, bundle) },
                    new[] { Spiral(0, 0, 3000, 100), Spiral(1, 3000, 15000, 150), Spiral(2, 15000, 18000, 100) });
                foreach (Viewport section in Named(Sheet3(type), "section-"))
                {
                    Near(25, section.Transform.Ratio);
                    NamesClear(section, DetailParts.Line);
                }
            }
        }

        // At 1:25 a section's names, each over a band of the paper's colour, stand a whole line apart: closer, one name's band covered
        // the foot of the name over it (#1670).
        [Theory]
        [InlineData(2500.0)]
        [InlineData(2700.0)]
        [InlineData(3000.0)]
        public void Sheet2_At1To25_NoNameCoversAnother(double diameter)
        {
            foreach (int bars in new[] { 20, 28, 36 })
            {
                PileTypeSchedule type = RebarXSheet2Tests.Type(diameter, 18000, new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, bars, 32) },
                                                               new[] { Spiral(0, 0, 6000, 100), Spiral(1, 6000, 12000, 150), Spiral(2, 12000, 18000, 200) });
                foreach (Viewport section in Named(Sheet2(type, 3), "section-"))
                {
                    Near(25, section.Transform.Ratio);
                    NamesClear(section, DetailParts.Line);
                }
            }
        }

        // The same choice on the sections sheet: from 2700 mm four cuts are too wide for the room at 1:20.
        [Theory]
        [InlineData(2600.0, 20.0)]
        [InlineData(2700.0, 25.0)]
        [InlineData(3000.0, 25.0)]
        public void Sheet3_TooWideAt1To20_IsDrawnAt1To25_WithItsDetails(double diameter, double ratio)
        {
            foreach (PileTypeSchedule type in new[] { Four(diameter), Five(diameter) })
            {
                Near(ratio, RebarXSheet3.SectionRatioOf(type));
                PlatformSheet sheet = Sheet3(type);
                Viewport[] details = Named(sheet, "details-");
                Assert.Equal(PileSections.CutsOf(type).Count, Named(sheet, "section-").Length);
                Assert.Equal(type.SpiralZones.Count, RebarXSheet3.Layout(type).Units.SelectMany(u => u.Details)
                    .Where(i => i.Kind == DetailKind.Spiral).Select(i => i.Zone.Row).Distinct().Count());
                Assert.Contains(details.SelectMany(DetailTitles), title => title == "RING · CAGE 01");
                Assert.All(Named(sheet, "section-").Concat(details), v => Near(ratio, v.Transform.Ratio));
            }
        }

        // At 1:25 the names of a lap of two bar sizes stand clear of the circle: with 1:20's room they covered its edge (#1670).
        [Fact]
        public void Sheet3_At1To25_TheNamesStandClearOfTheCircle()
        {
            PileTypeSchedule type = RebarXSheet2Tests.Type(3000, 18000,
                new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 36, 32), new LongitudinalZoneRow(1, "P1", 9000, 18000, 28, 25) },
                new[] { Spiral(0, 0, 3000, 100), Spiral(1, 3000, 15000, 150), Spiral(2, 15000, 18000, 100) });
            foreach (Viewport section in Named(Sheet3(type), "section-"))
            {
                Near(25, section.Transform.Ratio);
                double middle = section.Transform.ToPaper(new Point2(0, 0)).X;
                Bounds[] right = CentringMarks.Words(section).Where(w => w.MinX > middle && w.Width > 10 && w.MaxY < section.Paper.MaxY - 10 && w.MinY > section.Paper.MinY + 15).ToArray();
                Assert.NotEmpty(right);
                Assert.All(right, w => Assert.True(w.MinX >= middle + 60, section.Id + " " + w));
            }
        }

        // The owner's second choice A on #1670: a pile whose details do not fit beside their own sections has them in one column, as
        // near them as they can stand. The sections keep the scale and the places they had without them.
        [Theory]
        [InlineData(1200.0, null, 10.0, true, 254.68)]
        [InlineData(1200.0, 1500.0, 10.0, true, 242.62)]
        [InlineData(2400.0, null, 20.0, false, 254.68)]
        [InlineData(2400.0, 1500.0, 20.0, true, 254.68)]
        public void Sheet2_DetailsThatFitOnlyInOneColumn_StandInIt_AndTheSectionsStay(double diameter, double? cap, double ratio, bool heading, double left)
        {
            PileTypeSchedule type = RebarXSheet2Tests.Type(diameter, 18000, new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, 20, 25) },
                                                           new[] { Spiral(0, 0, 3000, 100), Spiral(1, 3000, 15000, 150), Spiral(2, 15000, 18000, 100) }, cap);
            Assert.Null(RebarXSheet2.DetailsLeftOut(type));
            if (RebarXSheet3.Needed(type))
            {
                Assert.All(Layouts(type), p => Near(ratio, p.Ratio));
                Assert.Equal(3, Layouts(type).SelectMany(p => p.AllDetails).Count(i => i.Kind == DetailKind.Spiral));
                return;
            }
            PlatformSheet sheet = Sheet2(type, 3);
            Viewport[] sections = Named(sheet, "section-"), details = Named(sheet, "details-");
            Assert.All(sections.Concat(details), v => Near(ratio, v.Transform.Ratio));
            Assert.Equal(diameter == 1200 ? 6 : 4, details.SelectMany(DetailTitles).Count()); // Separate cage drawings where they fit.

            // The places and the heading main printed these piles with on 2026-12-27, without their details (5078ebbc).
            Assert.Equal(3, sections.Length);
            for (int i = 0; i < 3; i++) Box(left, 316 - 152.25 * i, left + 167.04, 466.25 - 152.25 * i, sections[i].Paper);
            Assert.Equal(heading, RebarXSheet2.Layout.Of(type).Heading);

            // The details one under another in the cuts' order, in the sections' height, level at the left.
            Assert.Equal(new[] { "details-A", "details-B", "details-C" }, details.Select(v => v.Id));
            Assert.True(details[0].Paper.MaxY <= sections[0].Paper.MaxY + Tolerance);
            Assert.True(details[2].Paper.MinY >= sections[2].Paper.MinY - Tolerance);
            for (int i = 1; i < 3; i++)
            {
                Assert.True(details[i].Paper.MaxY <= details[i - 1].Paper.MinY + Tolerance);
                Near(details[0].Paper.MinX, details[i].Paper.MinX);
            }

            // The ring's last line ends over the frame's bottom centring mark, 10 mm tall, with 1 mm clear.
            Assert.All(details.SelectMany(CentringMarks.Words), w => Assert.True(w.MinY >= 21 - Tolerance
                || w.MinX >= RebarXSheet2.Size.Width / 2 + 1 || w.MaxX <= RebarXSheet2.Size.Width / 2 - 1, w.ToString()));
        }

        [Fact]
        public void OneColumn_PutsEachBoxByItsSection_GivesNoneToACutWithoutDetails_AndRefusesTooMany()
        {
            PileTypeSchedule type = Three(1200);
            IReadOnlyList<DetailItem> ring = RebarXSheet2.Assign(PileSections.CutsOf(type))[0].Where(i => i.Kind == DetailKind.Ring).ToList();
            IReadOnlyList<DetailItem> none = Array.Empty<DetailItem>();
            double unit = SectionUnits.Height(type, 10), tall = DetailsScene.Height(type, ring, 10) + 6;

            // Room for each: its box's middle at its section's, and a cut without details has no box and holds no room.
            var places = SectionUnits.OneColumn(type, new[] { ring, none, none }, 10, 50);
            Assert.Null(places[1]);
            Assert.Null(places[2]);
            Near(50 + unit / 2, (places[0].Value.Top + places[0].Value.Bottom) / 2);
            Near(tall, places[0].Value.Bottom - places[0].Value.Top);

            // More than the column's room, down to the frame's centring mark, is refused, never drawn over another.
            IReadOnlyList<DetailItem> many = Enumerable.Repeat(ring[0], 2 + (int)(3 * (unit + 2) / DetailsScene.Height(type, ring, 10))).ToList();
            Assert.Null(SectionUnits.OneColumn(type, new[] { many, none, none }, 10, 50));
        }

        [Fact]
        public void Three_ring_sizes_move_with_the_sections_at_one_to_twenty()
        {
            PileTypeSchedule type = RebarXSheet2Tests.Type(2400, 18000, new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, 20, 25) },
                                                           new[] { Spiral(0, 0, 3000, 100), Spiral(1, 3000, 15000, 150), Spiral(2, 15000, 18000, 100) }, null,
                                                           RebarXSheet2Tests.ThreeRingSizes());
            IReadOnlyList<IReadOnlyList<DetailItem>> details = RebarXSheet2.Assign(PileSections.CutsOf(type));
            Assert.All(details, row => Assert.Equal(2, row.Count));
            Assert.Empty(Named(Sheet2(type, ProjectSheets.ScheduleOf(type)), "section-"));
            Assert.All(Layouts(type), p => Near(20, p.Ratio));
            Assert.Equal(6, Layouts(type).Sum(p => p.AllDetails.Count()));
        }

        [Fact]
        public void Sheet2_OfATypeWithMoreThanThreeCuts_KeepsTheHeadAndToeRowAlone()
        {
            // The owner's (c) and (d) on #1521: a type of more than three cuts has every section on its sections sheet. The elevation sheet
            // draws no section and no detail; its middle column holds the head and toe row, centred in the frame's height.
            PileTypeSchedule type = Four(1200);
            Assert.Equal(4, PileSections.CutsOf(type).Count);
            Assert.True(RebarXSheet3.Needed(type));
            PlatformSheet sheet = Sheet2(type, 4);
            Assert.Empty(Named(sheet, "section-"));
            Assert.Empty(Named(sheet, "details-"));
            Assert.Null(RebarXSheet2.DetailsLeftOut(type));
            Assert.Empty(RebarXSheet2.Slots(type));

            // Centre the enlarged pair with its 5 mm reference to sheet 3, set 2 mm below the row (#1521).
            Bounds head = sheet.Find(RebarXSheet2.HeadDetailSlot).Paper;
            Near(584 - (574 - (EnlargedPairHeight + 2 + 5)) / 2, head.MaxY);
            Label see = Assert.Single(sheet.Viewports[0].Scene.Layers.Single(l => l.Id == RebarXSheet2.SeeSectionsId).Primitives.OfType<Label>());
            Assert.Equal("SECTIONS A TO D: SEE SHEET 2", see.Text);
            Near(head.MinX, see.Anchor.X);
            Near(head.MinY - 2, see.Anchor.Y);
            Assert.Equal(LabelAlignment.TopLeft, see.Alignment);
            Near(5, see.Size);
            Assert.Equal(2, RebarXSheet3.SectionsSheetOf(type));
            Assert.Equal(3, RebarXSheet3.SheetsOf(type));
            Assert.Equal(1, RebarXSheet3.SectionsSheetOf(RebarXSheet2Tests.P1()));
            Assert.Equal(2, RebarXSheet3.SheetsOf(RebarXSheet2Tests.P1()));
            Assert.DoesNotContain(Sheet2(RebarXSheet2Tests.P1(), 3).Viewports[0].Scene.Layers, l => l.Id == RebarXSheet2.SeeSectionsId);

            string[] texts = TitleBlockTexts(sheet);
            Assert.Contains("PILE TYPE P1", texts);
            Assert.Contains("24 PILES \u00B7 DIAMETER 1200 \u00B7 ELEVATION", texts);
            Assert.Contains("PRJ-RX-01", texts);
            Assert.Contains("1 OF 4", texts);

            // Its sections sheet comes before its schedule, so it has 3 sheets at least.
            Assert.Throws<ArgumentOutOfRangeException>(() => Sheet2(type, 2));
        }

        [Fact]
        public void Sheet3_IsMade_OnlyForMoreThanThreeCuts()
        {
            PileTypeSchedule p1 = RebarXSheet2Tests.P1();
            Assert.Equal(3, PileSections.CutsOf(p1).Count);
            Assert.False(RebarXSheet3.Needed(p1));
            var three = Assert.Throws<ArgumentException>(() => Sheet3(p1));
            Assert.Equal("type", three.ParamName);
            Assert.StartsWith("The pile type has no sections sheet: it has 3 cuts or fewer.", three.Message);
            Assert.Throws<ArgumentException>(() => RebarXSheet3.SectionRatioOf(p1));
            Assert.StartsWith("The sections sheet is one of 3 sheets or more.",
                              Assert.Throws<ArgumentOutOfRangeException>(() => Sheet3(Four(1200), 2)).Message);
            Assert.Throws<ArgumentNullException>(() => RebarXSheet3.Needed(null));
            Assert.Throws<ArgumentNullException>(() => RebarXSheet3.Of(Four(1200), null, Notes, Array.Empty<Party>(), Array.Empty<Revision>(),
                                                                        Array.Empty<Reference>(), null, 4, "v1"));
        }

        [Fact]
        public void Sheet3_DrawsEverySection_ItsDetailsBeside_At1To10_InColumnsCentredInTheRoom()
        {
            PileTypeSchedule type = Four(1200);
            PlatformSheet sheet = Sheet3(type);
            Assert.Equal(new[] { RebarXSheet2.PaperId, "section-A", "details-A", "section-B", "details-B", "section-C", "details-C",
                                 "section-D", "details-D" }, sheet.Viewports.Select(v => v.Id));
            Box(10, 10, 681, 584, RebarXSheet3.Room);
            Near(10, RebarXSheet3.SectionRatioOf(type));
            Viewport[] sections = Named(sheet, "section-"), details = Named(sheet, "details-");
            Assert.All(sections.Concat(details), v => Near(10, v.Transform.Ratio));
            Assert.All(details, v => CheckScales(v, 10));

            Near(sections[0].Paper.MinX - 10, 681 - details.Last().Paper.MaxX);
            for (int i = 0; i < 4; i++)
            {
                Near(167.04, sections[i].Paper.Width);
                Near(SectionUnits.DetailsWidth(type, 10), details[i].Paper.Width);
                Near(sections[i].Paper.MaxX + 6, details[i].Paper.MinX);
                Near(sections[i].Paper.MinY, details[i].Paper.MinY);
                Assert.Equal(2, DetailTitles(details[i]).Count());
                if (i % 2 == 1) Near(details[i - 1].Paper.MinY - 2, details[i].Paper.MaxY);
            }
            Near(details[0].Paper.MaxY, details[2].Paper.MaxY);
            Near(594 - details[0].Paper.MaxY, Math.Min(details[1].Paper.MinY, details[3].Paper.MinY));
        }

        [Fact]
        public void Sheet3_StartsAColumn_WhereTheNextUnitWithItsGapWouldPassTheRoom()
        {
            var type = Four(1120);
            var sheet = Sheet3(type);
            Near(10, RebarXSheet3.SectionRatioOf(type));
            var details = Named(sheet, "details-");
            Near(details[0].Paper.MinY - 2, details[1].Paper.MaxY);
            Assert.True(details.Take(3).Sum(v => v.Paper.Height) + 4 > RebarXSheet3.Room.Height);
            Near(details[0].Paper.MaxY, details[2].Paper.MaxY);
            Near(details[0].Paper.MaxX + 6, sheet.Find("section-C").Paper.MinX);
        }

        [Fact]
        public void Sheet3_FourSections_KeepTheWholeSpiralsAndRingInTwoColumns()
        {
            // At 1:10 the complete scheduled bars and ring fit in two columns.
            PileTypeSchedule type = RebarXSheet2Tests.Type(1110, 18000, TwoRuns(),
                new[] { Spiral(0, 0, 3000, 100), Spiral(1, 3000, 10000, 150), Spiral(2, 10000, 15000, 200), Spiral(3, 15000, 18000, 100) });
            IReadOnlyList<IReadOnlyList<DetailItem>> assigned = RebarXSheet2.Assign(PileSections.CutsOf(type));
            Assert.Equal(new[] { 2, 2, 2, 2 }, assigned.Select(items => items.Count));
            double grown = SectionUnits.HeightWith(type, assigned[3], 10);
            Assert.Equal(249.346, grown, 3);

            PlatformSheet sheet = Sheet3(type);
            Near(10, RebarXSheet3.SectionRatioOf(type));
            Viewport[] sections = Named(sheet, "section-"), details = Named(sheet, "details-");
            Assert.Equal(2, sections.Select(v => v.Paper.MinX).Distinct().Count());
            Assert.All(details, v => Assert.Equal(2, DetailTitles(v).Count()));
            Assert.All(sections.Zip(details, (section, detail) => (section, detail)), pair =>
                Near(pair.section.Paper.MaxX + 6, pair.detail.Paper.MinX));
            Assert.All(details, v => CheckScales(v, 10));
            Assert.Equal(8, details.SelectMany(DetailTitles).Count());
        }

        [Fact]
        public void Sheet3_AUnitItsSpiralGrows_PushesTheNextUnitToTheNextColumn()
        {
            // A full 12 m bar at 300 mm pitch makes B taller than its pile circle.
            PileTypeSchedule type = RebarXSheet2Tests.Type(800, 18000, TwoRuns(),
                new[] { Spiral(0, 0, 3000, 100), Spiral(1, 3000, 15000, 300), Spiral(2, 15000, 18000, 100) });
            Assert.Equal(258.625, SectionUnits.HeightWith(type, RebarXSheet2.Assign(PileSections.CutsOf(type))[1].Take(1).ToArray(), 10), 3);
            PlatformSheet sheet = Sheet3(type);
            Near(10, RebarXSheet3.SectionRatioOf(type));
            Viewport[] sections = Named(sheet, "section-"), details = Named(sheet, "details-");
            Assert.True(details[1].Paper.Height > details[0].Paper.Height);
            Near(details[0].Paper.MinY - 2, details[1].Paper.MaxY);
            Near(details[0].Paper.MaxY, details[2].Paper.MaxY);
            Assert.True(sections.Last().Paper.MinX > details[1].Paper.MaxX);
            Near(sections[1].Paper.MaxX + 6, details[1].Paper.MinX);
        }

        [Fact]
        public void Sheet3_OfATypeWithNoRing_NamesItsSpiralDetailsOnly()
        {
            // The same spiral may appear at two cuts.
            PlatformSheet sheet = Sheet3(Four(1200, Array.Empty<RingZoneRow>()));
            Assert.Contains("24 PILES \u00B7 DIAMETER 1200 \u00B7 SECTIONS AND SPIRAL DETAILS", TitleBlockTexts(sheet));
            Assert.Equal(new[] { "details-A", "details-B", "details-C", "details-D" }, Named(sheet, "details-").Select(v => v.Id));
        }

        // The line under the title names the details the sheet draws, and only those (the coordinator's ruling on #1521,
        // -7968882412): Four's details as Assign places them, its spirals alone, its ring alone, or none. A type drawn today
        // always has a spiral, so the last two are laid out here by hand; the first two are drawn whole above and below.
        [Theory]
        [InlineData(true, true, "SECTIONS, SPIRAL AND RING DETAILS")]
        [InlineData(true, false, "SECTIONS AND SPIRAL DETAILS")]
        [InlineData(false, true, "SECTIONS AND RING DETAILS")]
        [InlineData(false, false, "SECTIONS")]
        public void Sheet3_NamesOnlyTheDetailsItDraws(bool spirals, bool rings, string shows)
        {
            PileTypeSchedule type = Four(1200);
            IReadOnlyList<SectionCut> cuts = PileSections.CutsOf(type);
            IReadOnlyList<IReadOnlyList<DetailItem>> details = RebarXSheet2.Assign(cuts);
            Assert.Contains(details, items => items.Any(d => d.Kind == DetailKind.Spiral));
            Assert.Contains(details, items => items.Any(d => d.Kind == DetailKind.Ring));

            var sections = new SectionsLayout(RebarXSheet2.SectionRatio, RebarXSheet3.Number);
            var box = new Bounds(0, 0, 1, 1);
            for (int i = 0; i < cuts.Count; i++)
                sections.Add(cuts[i], box, details[i].Where(d => d.Kind == DetailKind.Spiral ? spirals : rings).ToList(), box);
            Assert.Equal(shows, RebarXSheet3.Shows(sections));
        }

        [Fact]
        public void ATypeWhoseBarsCollide_IsRefused_ByTheSectionsSheet_AsBySheet2()
        {
            // Rings no further apart than their bar's size run into each other, so no scene draws the type (PileScenes.Drawable).
            var rings = new[] { new RingZoneRow(0, "P1", 0, 18000, 20, 20) };
            PileTypeSchedule four = Four(1200, rings);
            PileTypeSchedule three = RebarXSheet2Tests.Type(1200, 18000, TwoRuns(), new[] { Spiral(0, 0, 3000, 100), Spiral(1, 3000, 18000, 150) }, null, rings);
            Assert.Equal(PileLeftOutReason.BarsCollide, PileScenes.Refusal(four));
            foreach (ArgumentException e in new[] { Assert.Throws<ArgumentException>(() => Sheet3(four)),
                                                    Assert.Throws<ArgumentException>(() => Sheet2(three, 3)) })
            {
                Assert.Equal("type", e.ParamName);
                Assert.StartsWith("The pile type is not drawn: its drawing stops.", e.Message);
            }
        }

        [Fact]
        public void EverySection_IsNamedUnderIt_WithItsScale()
        {
            // #1412: «SECTION A–A» in 5 mm letters and under it «1:10», as rev 7 titles a section
            // (docs/rebarx/pages/2026-12-16-drawing-sheet-sections/build.py:167-180), its line 9 mm under the circle and the
            // scale's 1.5 letters of 3.5 mm lower, centred on the pile. On the elevation sheet at both scales, and on the sections sheet.
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            foreach ((PileTypeSchedule type, PlatformSheet sheet, string scale) in new[]
            {
                (RebarXSheet2Tests.P1(), Sheet2(RebarXSheet2Tests.P1(), 3), "SCALE 1:10"), (Three(2000), Sheet2(Three(2000), 3), "SCALE 1:20"),
                (Four(1200), Sheet3(Four(1200)), "SCALE 1:10"),
            })
            {
                IReadOnlyList<SectionCut> cuts = PileSections.CutsOf(type);
                Assert.Equal(cuts.Count, Named(sheet, "section-").Length);
                foreach (SectionCut cut in cuts)
                {
                    Viewport view = sheet.Find(RebarXSheet2.SectionId(cut));
                    Label[] title = view.Scene.Layers.Single(l => l.Id == "title").Primitives.Cast<Label>().ToArray();
                    Assert.Equal(new[] { "SECTION " + cut.Letter + "–" + cut.Letter, scale }, title.Select(l => l.Text));
                    Assert.Equal(new[] { 5.0, 3.5 }, title.Select(l => l.Size));
                    Point2 axis = view.Transform.ToPaper(new Point2(0, 0));
                    double foot = axis.Y - type.Row.Diameter / 2 / view.Transform.Ratio;
                    Bounds name = RebarXSheet2Tests.OnPaper(view, title[0], font), under = RebarXSheet2Tests.OnPaper(view, title[1], font);
                    Near(foot - 9, name.MinY + Label.DescentPerEm * title[0].Em);
                    Near(foot - 14.25, under.MinY + Label.DescentPerEm * title[1].Em);
                    foreach (Bounds box in new[] { name, under })
                    {
                        Near(axis.X, (box.MinX + box.MaxX) / 2);
                        Assert.True(view.Paper.Contains(box), cut.Letter + "'s title " + box + " passes its unit " + view.Paper + ".");
                    }
                }
            }
        }

        [Fact]
        public void EverySection_IsDimensioned_ByItsDiameterAndItsCover()
        {
            // #1412, as rev 7 dimensions a section (docs/rebarx/pages/2026-12-16-drawing-sheet-sections/build.py:145-155): the
            // pile's diameter on a line 5 mm over the circle, and the cover to the spiral at the pile's middle on the left, its
            // figure outside the circle. Both numbers are the schedule's. On the elevation sheet at both scales, and on the sections sheet.
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            foreach ((PileTypeSchedule type, PlatformSheet sheet, string diameter, double cover) in new[]
            {
                (RebarXSheet2Tests.P1(), Sheet2(RebarXSheet2Tests.P1(), 3), "Ø1200", 75.0), (Three(2000), Sheet2(Three(2000), 3), "Ø2000", 75.0),
                (Four(1200), Sheet3(Four(1200)), "Ø1200", 75.0), (Covered(50), Sheet2(Covered(50), 3), "Ø1200", 50.0),
            })
                foreach (Viewport view in Named(sheet, "section-"))
                {
                    double ratio = view.Transform.Ratio, r = type.Row.Diameter / 2 / ratio;
                    Point2 axis = view.Transform.ToPaper(new Point2(0, 0));
                    Dimension[] dims = view.Scene.Layers.Single(l => l.Id == "dimensions").Primitives.Cast<Dimension>().ToArray();
                    Assert.Equal(new[] { diameter, cover.ToString("0") }, dims.Select(d => d.Text));
                    Assert.All(dims, d => Assert.Equal((3.5, SizeUnit.Paper), (d.Size, d.Unit)));

                    Point2 from = view.Transform.ToPaper(dims[0].From), to = view.Transform.ToPaper(dims[0].To);
                    Near(axis.X - r, from.X);
                    Near(axis.X + r, to.X);
                    Near(r + 5, from.Y - axis.Y + dims[0].Offset * 1000 / ratio);
                    from = view.Transform.ToPaper(dims[1].From);
                    to = view.Transform.ToPaper(dims[1].To);
                    Near(axis.X - r, from.X);
                    Near(axis.X - r + cover / ratio, to.X);
                    Near(axis.Y, to.Y);

                    // Their figures stand in the unit, the cover's clear of the circle and of the diameter's line up from its side.
                    Bounds Figure(Dimension d) => FontMeasure.OnPaper(d.Parts(view.Transform.View).OfType<Label>().Single(), view.Transform, font);
                    Assert.True(Figure(dims[1]).MaxX < axis.X - r - 1, "The cover's figure meets the circle.");
                    Assert.True(Figure(dims[0]).MaxY < view.Paper.MaxY, "The diameter's figure passes the unit's top.");
                }
        }

        [Theory]
        [InlineData(75.0, 12.0)]
        [InlineData(62.5, 12.0)]
        [InlineData(150.0, 12.0)]
        [InlineData(112.5, 14.746)]
        [InlineData(112.25, 17.496)]
        public void ACoversWholeFigure_PrintsInItsSectionsUnit(double cover, double left)
        {
            // 112.5 lost its first digit at the unit's left edge and printed 12.5 (#1877's gate): the room there grows with it,
            // and the unit keeps its width, so that no pile's sheet is refused for its cover's figure.
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            Viewport view = Assert.Single(Named(Sheet2(Covered(cover), 3), "section-"));
            Near(167.04, view.Paper.Width);
            Assert.InRange(view.Transform.ToPaper(new Point2(0, 0)).X - 60 - view.Paper.MinX, left - 0.01, left + 0.01);
            Dimension dimension = view.Scene.Layers.Single(l => l.Id == "dimensions").Primitives.Cast<Dimension>().Last();
            var figure = new Label(default(EntityRef), dimension.TextAt.Value, dimension.Text, 3.5, SizeUnit.Paper, LabelAlignment.BottomCentre, 0, PileRoles.Annotation);
            Bounds box = RebarXSheet2Tests.OnPaper(view, figure, font);
            Assert.True(view.Paper.Contains(box), dimension.Text + " " + box + " passes its unit " + view.Paper + ".");
        }

        // A 1200 mm pile with one zone and the given cover, mm.
        private static PileTypeSchedule Covered(double cover)
        {
            var project = new PileProject(new PilePreferences(12000, 60, 60, 60, 100, cover: cover, maxLiftedCageLength: Example.AnyCage), new[] { new PileTypeRow(0, "P1", 1200, null, 9000, 4) },
                                          new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 12, 25) }, new[] { new SpiralZoneRow(0, "P1", 0, 9000, 12, 150) },
                                          new RingZoneRow[0], new PileRow[0]);
            return PileSchedule.Build(project).Types.Single();
        }

        [Fact]
        public void ASectionWithNoCover_IsDimensionedByItsDiameterAlone()
        {
            PileTypeSchedule type = RebarXSheet2Tests.P1();
            Assert.Equal(new[] { "Ø1200" }, SectionScene.Dimensions(type.Mark, 1200, 0, 10).Select(d => d.Text));
            Assert.Equal(new[] { "Ø1200" }, SectionScene.Dimensions(type.Mark, 1200, double.NaN, 10).Select(d => d.Text));
        }

        [Theory]
        [InlineData(250.0)]
        [InlineData(300.0)]
        [InlineData(600.0)]
        public void ASmallPilesTitle_AtTheCoarserScale_StaysWholeInItsUnit(double diameter)
        {
            // At 1:20 a small pile's circle is narrower than its title, which then moves right, never cut at the unit's edge.
            PileTypeSchedule type = RebarXSheet2Tests.Type(diameter, 9000, new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 6, 12) },
                                                           new[] { new SpiralZoneRow(0, "P1", 0, 9000, 8, 150) });
            SectionCut cut = PileSections.CutsOf(type)[0];
            var unit = new Bounds(300, 100, 300 + SectionUnits.Width(type, 20), 100 + SectionUnits.Height(type, 20));
            var view = new Viewport("section-A", SectionScene.OnSheet(type, cut, 20, "v1"), RebarXSheet2.Placed(unit, 20, 1, SectionUnits.Axis(unit, type, 20)));
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            foreach (Label line in view.Scene.Layers.Single(l => l.Id == "title").Primitives.Cast<Label>())
            {
                Bounds box = RebarXSheet2Tests.OnPaper(view, line, font);
                Assert.True(unit.Contains(box), line.Text + " " + box + " passes " + unit);
            }
        }

        [Fact]
        public void TheWindowsSection_KeepsItsOwnCaption_WithNoTitleInTheDrawing()
        {
            // The Drawing pane names each section over its canvas, where a scale on paper means nothing.
            PileTypeSchedule p1 = RebarXSheet2Tests.P1();
            Assert.DoesNotContain(SectionScene.Draw(p1, PileSections.CutsOf(p1)[0], "v1").Layers, l => l.Id == "title");
        }

        [Theory]
        [InlineData(1500.0, 100.0)]
        [InlineData(1900.0, 200.0)]
        [InlineData(850.0, 200.0)]
        public void Sheet3_NoWordsStandOnACentringMark(double diameter, double pitch)
        {
            // #1864: the frame's bottom mark stood between "=" and "4,750" in the label under the last ring, read as a 1.
            int zones = diameter == 1500 ? 4 : 3;
            double Down(int i) => 18000.0 * i / zones;
            PileTypeSchedule type = RebarXSheet2Tests.Type(diameter, 18000, TwoRuns(),
                Enumerable.Range(0, zones).Select(i => Spiral(i, Down(i), Down(i + 1), pitch + 25 * (i % 3))).ToArray(), null,
                new[] { new RingZoneRow(0, "P1", 0, 9000, 20, 2000), new RingZoneRow(1, "P1", 9000, 18000, 20, 3000) });
            PlatformSheet sheet = Sheet3(type);
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            double middle = SheetSize.A1.Width / 2, end = SheetFrame.DefaultMarginMm + SheetFrame.CentringMarkReachMm;
            foreach (Viewport view in Named(sheet, "section-").Concat(Named(sheet, "details-")))
            {
                Assert.True(RebarXSheet3.Room.Contains(view.Paper), view.Id + " " + view.Paper + " passes the room.");
                foreach (Label words in view.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>())
                {
                    Bounds box = RebarXSheet2Tests.OnPaper(view, words, font);
                    Assert.True(box.MaxX < middle - 0.5 || box.MinX > middle + 0.5 || (box.MinY > end && box.MaxY < SheetSize.A1.Height - end),
                                "«" + words.Text + "» " + box + " stands on a centring mark.");
                }
            }
        }

        [Fact]
        public void Sheet2_TheElevationsLevelsCutLettersAndCapTop_KeepTheirSides()
        {
            // #1864: which side of its place each of these is written on. Turned, a level or a letter runs into the pile, and
            // CAP TOP leaves the cap.
            Viewport elevation = Sheet2(RebarXSheet2Tests.Type(1200, 18000, TwoRuns(), new[] { Spiral(0, 0, 3000, 100), Spiral(1, 3000, 18000, 150) }, 1500), 3)
                                 .Find(RebarXSheet2.ElevationId);
            Label[] words = elevation.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().ToArray();
            string[] Sides(Func<Label, bool> which) => words.Where(which).Select(l => l.Text + " " + l.Alignment).ToArray();

            Assert.Single(words, l => l.Text.StartsWith("CUT-OFF") && l.Alignment == LabelAlignment.BottomRight);
            Assert.Equal(new[] { "A BottomCentre", "B BottomCentre", "C BottomCentre" }, Sides(l => l.Text.Length == 1 && l.Anchor.X < 0));
            Assert.Equal(new[] { "A MiddleLeft", "B MiddleLeft", "C MiddleLeft" }, Sides(l => l.Text.Length == 1 && l.Anchor.X > 0));
            Label cap = Assert.Single(words, l => l.Text.StartsWith("CAP TOP", StringComparison.Ordinal));
            Assert.Equal(LabelAlignment.BottomRight, cap.Alignment);
        }

        [Fact]
        public void Sheet2_TheElevation_ShowsThePilesDiameterOverItsTop_AndTheCoverNearItsFoot()
        {
            // #1412, as rev 7 draws the elevation (docs/rebarx/pages/2026-12-16-drawing-sheet-elevation-full/build.py): the
            // pile's diameter on a line 8 mm over its top, face to face (:384-389), and a callout COVER 75, 750 mm over the
            // cage's foot, its dot on the pile's right face and a line from there in over the cover (:234, :423-425).
            foreach ((PileTypeSchedule type, string diameter, string words) in new[]
            {
                (RebarXSheet2Tests.P1(), "Ø1200", "COVER 75"), (Three(2000), "Ø2000", "COVER 75"), (Covered(62.5), "Ø1200", "COVER 62.5"),
            })
            {
                Viewport view = Sheet2(type, 3).Find(RebarXSheet2.ElevationId);
                Primitive[] drawn = view.Scene.Layers.Single(l => l.Id == "annotation").Primitives.ToArray();
                double half = type.Row.Diameter / 2000, length = type.Row.CageLength / 1000;      // m
                Dimension width = Assert.Single(drawn.OfType<Dimension>(), d => d.From.Y == d.To.Y);
                Assert.Equal((diameter, 3.5, SizeUnit.Paper), (width.Text, width.Size, width.Unit));
                Assert.Equal((new Point2(-half, 0), new Point2(half, 0)), (width.From, width.To));
                // Bare on the cap's fill, as SOFFIT and CAP TOP are.
                Assert.False(width.Halo);
                Near(8, view.Transform.ToPaper(new Point2(0, width.Offset)).Y - view.Transform.ToPaper(new Point2(0, 0)).Y);

                Label cover = Assert.Single(drawn.OfType<Label>(), l => l.Text.StartsWith("COVER", StringComparison.Ordinal));
                Assert.Equal(words, cover.Text);
                int at = Array.IndexOf(drawn, cover);
                var dot = Assert.IsType<Marker>(drawn[at - 2]);
                Near(half, dot.Point.X);
                Near(-(length - 0.75), dot.Point.Y);
                Point2[] line = Assert.IsType<Polyline>(drawn[at + 1]).Points.ToArray();
                Assert.Equal(new[] { Math.Round(half - type.Cover / 1000, 9), Math.Round(half, 9) }, line.Select(p => Math.Round(p.X, 9)));
                Assert.All(line, p => Near(dot.Point.Y, p.Y));
            }
        }

        [Fact]
        public void TheElevationsCover_StandsClearOfACutsLevel()
        {
            // The bars change at 4.5 m, so a cut runs 750 mm over the foot, where the cover would else stand.
            PileTypeSchedule type = RebarXSheet2Tests.Type(600, 6000,
                new[] { new LongitudinalZoneRow(0, "P1", 0, 4500, 12, 25), new LongitudinalZoneRow(1, "P1", 4500, 6000, 6, 25) },
                new[] { Spiral(0, 0, 1200, 100), Spiral(1, 1200, 6000, 150) }, null);
            Assert.Contains(PileSections.CutsOf(type), cut => Math.Abs(cut.At - 5250) < 1e-6);
            double ratio = RebarXSheet2.ElevationRatioOf(type), exaggeration = RebarXSheet2.ElevationExaggeration(type);
            Label cover = Assert.Single(ElevationScene.Draw(type, "v1", exaggeration, null, ratio).Layers.SelectMany(l => l.Primitives).OfType<Label>(),
                                        l => l.Text.StartsWith("COVER ", StringComparison.Ordinal));
            Assert.All(PileSections.CutsOf(type), cut =>
                Assert.True(Math.Abs(-cover.Anchor.Y * 1000 - cut.At) * exaggeration / ratio >= 1.45 * 3.5 - 1e-6, "The cover stands on cut " + cut.Letter + "."));
        }

        [Theory]
        // With section places, an inner pattern crosses the figure over the head even with three zones. The elevation sheet refuses
        // four zones today (#1655), so the elevation is drawn on its own, at its scale across.
        [InlineData(1200.0, 9000.0, 1500.0, 3, true)]
        [InlineData(1200.0, 9000.0, 1500.0, 4, true)]
        // Long piles are drawn narrow (ElevationRatioOf): the bars would pass behind the figure, and in the last the cap's top too.
        [InlineData(1000.0, 30000.0, 1000.0, 1, true)]
        [InlineData(1000.0, 25000.0, 900.0, 1, true)]
        [InlineData(1200.0, 30000.0, 700.0, 1, true)]
        // Drawn 14 mm wide, narrower than its figure.
        [InlineData(1200.0, 18000.0, 500.0, 1, true)]
        // A thin cap whose top alone would run through the figure, and no cap at all.
        [InlineData(1200.0, 18000.0, 400.0, 1, true)]
        [InlineData(900.0, 20000.0, 600.0, 1, true)]
        [InlineData(900.0, 31000.0, 900.0, 1, true)]
        [InlineData(750.0, 25000.0, 750.0, 1, true)]
        [InlineData(1200.0, 18000.0, null, 1, false)]
        // The top of the pile head's dashed box alone: just inside a cap's top, and over bars without a cap.
        [InlineData(900.0, 30000.0, 900.0, 1, true, 20.0)]
        [InlineData(1200.0, 45000.0, null, 1, true)]
        public void TheElevationsDiameter_StandsWhereNoLineRunsThroughIt(double diameter, double cage, double? cap, int zones, bool under, double bar = 25)
        {
            PileTypeSchedule type = RebarXSheet2Tests.Type(diameter, cage,
                Enumerable.Range(0, zones).Select(i => new LongitudinalZoneRow(i, "P1", cage / 5 * i, i == zones - 1 ? cage : cage / 5 * (i + 1), 6 * (zones - i) + 6, bar)).ToArray(),
                new[] { Spiral(0, 0, cage, 150) }, cap);
            double ratio = RebarXSheet2.ElevationRatioOf(type), exaggeration = RebarXSheet2.ElevationExaggeration(type), down = exaggeration * 1000 / ratio;
            Scene elevation = ElevationScene.Draw(type, "v1", exaggeration, null, ratio);
            // With the pile head's box, as the elevation sheet adds it.
            Layer box = HeadDetailScene.OnElevation(type, HeadDetailScene.PlanOf(type, 177.88, 114.25), elevation, ratio, exaggeration, 110 * ratio, 100);
            Primitive[] drawn = elevation.Layers.Concat(new[] { box }).SelectMany(l => l.Primitives).ToArray();
            Dimension width = Assert.Single(drawn.OfType<Dimension>(), d => d.From.Y == d.To.Y);
            Assert.False(width.Halo);
            Assert.Equal(DimensionTextSide.Above, width.TextSide);
            Label name = Assert.Single(drawn.OfType<Label>(), l => l.Text == "ELEVATION P1 \u00B7 NTS");
            Near(under ? -cage / 1000 : 0, width.From.Y);
            Near(!under ? 8 : width.TextAt.HasValue ? -7.4 : -7, width.Offset * down);      // beside the pile, 0.4 mm lower, under the toe detail's leader (#2859)
            Near(under ? -18.5 : -13, (name.Anchor.Y + cage / 1000) * down);

            // The figure's letters, mm of paper from the axis and from the line: 3.5 mm tall, 1.1 to 1.6 over it, 2.9 mm a character. They
            // stand over the pile's own width, or, where that is too narrow for them, clear of its right face, on the line run out.
            double line = (width.From.Y + width.Offset) * down, half = width.Text.Length * 2.9 / 2, face = diameter / 2 / ratio, middle = 0;
            if (width.TextAt.HasValue)
            {
                Assert.True(half + 0.25 > face, "The figure had room between the extension lines.");
                middle = width.TextAt.Value.X * 1000 / ratio;
                Near(line, width.TextAt.Value.Y * down);
                Assert.True(middle - half > face + 1.6, "The right extension line runs through the figure.");
            }
            else Assert.True(half < face, "The extension lines run through the figure.");
            foreach (Polyline p in drawn.OfType<Polyline>())
                for (int i = 1; i < p.Points.Count; i++)
                {
                    double x0 = p.Points[i - 1].X * 1000 / ratio, x1 = p.Points[i].X * 1000 / ratio, y0 = p.Points[i - 1].Y * down, y1 = p.Points[i].Y * down;
                    Assert.False(Math.Min(x0, x1) < middle + half && Math.Max(x0, x1) > middle - half && Math.Min(y0, y1) < line + 5.1 && Math.Max(y0, y1) > line + 1.1,
                                 p.Stroke.Role + " runs through the figure.");
                }
        }

        [Fact]
        public void Sheet2_TheElevationsCover_TakesAFreePlace_AndMovesNoOtherCallout()
        {
            // Leave the same 450 mm cage inside the concrete when removing the 75 mm cover on both sides.
            Viewport Elevation(double side)
            {
                var project = new PileProject(new PilePreferences(12000, 60, 60, 60, 100, cover: side),
                    new[] { new PileTypeRow(0, "P1", 450 + 2 * side, null, 1500, 4) },
                    new[] { new LongitudinalZoneRow(0, "P1", 0, 900, 12, 25), new LongitudinalZoneRow(1, "P1", 900, 1500, 6, 25) },
                    new[] { Spiral(0, 0, 200, 100), Spiral(1, 200, 500, 150), Spiral(2, 500, 1500, 200) },
                    new[] { new RingZoneRow(0, "P1", 0, 1500, 20, 2000) }, new PileRow[0]);
                return Sheet2(PileSchedule.Build(project).Types.Single(), 3).Find(RebarXSheet2.ElevationId);
            }
            Label[] Column(Viewport elevation) => elevation.Scene.Layers.Single(l => l.Id == "annotation").Primitives.OfType<Label>()
                .Where(l => l.Alignment == LabelAlignment.MiddleLeft && l.Text.Length > 1).ToArray();
            Viewport view = Elevation(75);
            Label[] lines = Column(view);
            Label cover = Assert.Single(lines, l => l.Text == "COVER 75");
            double at = view.Transform.ToPaper(cover.Anchor).Y;
            Assert.InRange(cover.Anchor.Y, -1.5, 0);
            var toe = view.Scene.Layers.Single(l => l.Id == "detail-box.toe");
            double caption = view.Transform.ToPaper(toe.Primitives.OfType<Label>().Single().Anchor).Y;
            double leader = toe.Primitives.OfType<Polyline>().Last().Points.Max(p => view.Transform.ToPaper(p).Y);
            Assert.All(lines, line =>
            {
                double centre = view.Transform.ToPaper(line.Anchor).Y;
                Assert.True(centre - caption > RebarXSheet2.TextMm && centre - leader > RebarXSheet2.TextMm / 2, line.Text);
            });
            // #2156 leaves 75 mm at each end. At 1:20 across and (1500 + 1425) / 524 down, the three
            // flat half turns take 3 x 24 x 5.58206 / 20 = 20.095 mm. The first front centre is 75 + 20.095 + 75.
            // Counting up from 1425 - 20.095 gives the bar at minus 3 pitches of 200 and the last spiral at
            // minus 350. Each following row adds 1.45 x 3.5 x 5.58206 = 28.329 mm, including both TOPs.
            Label[] others = lines.Where(l => l != cover).ToArray();
            Assert.Equal(new[] { -0.1701, -0.1984, -0.5, -0.5283, -0.5567, -0.8049, -0.8332, -1.0549, -1.0832, -1.1116 },
                         others.Select(l => Math.Round(l.Anchor.Y, 4)));
            Assert.Equal(new[] { "+1.5 TURNS AT TOP", "TOP 0.200", "TOP 0.500", "+1.5 TURNS AT TOE" },
                         new[] { others[1].Text, others[4].Text, others[8].Text, others[9].Text });
            Assert.Equal(Column(Elevation(0)).Select(l => (l.Text, l.Anchor.Y)), others.Select(l => (l.Text, l.Anchor.Y)));
            Assert.All(lines.Where(l => l != cover), l => Assert.True(Math.Abs(view.Transform.ToPaper(l.Anchor).Y - at) >= 1.45 * 3.5 - 0.01, l.Text));
        }

        /// <summary>A crowded column gives up the pitch changes' levels before the end turns.</summary>
        [Fact]
        public void Lower_spirals_in_a_short_cage_keep_both_turns()
        {
            // Ten 60 mm stretches between the two 75 mm end covers.
            var zones = Enumerable.Range(0, 10).Select(i => Spiral(i, i == 0 ? 0 : 75 + 60 * i,
                i == 9 ? 750 : 135 + 60 * i, i % 2 == 0 ? 100 : 120)).ToArray();
            var project = new PileProject(new PilePreferences(12000, 60, 60, 60, 100, cover: 75),
                new[] { new PileTypeRow(0, "P1", 600, null, 750, 4) }, new[] { new LongitudinalZoneRow(0, "P1", 0, 750, 12, 25) },
                zones, Array.Empty<RingZoneRow>(), Array.Empty<PileRow>());
            var type = PileSchedule.Build(project).Types.Single();
            double ratio = RebarXSheet2.ElevationRatioOf(type), exaggeration = RebarXSheet2.ElevationExaggeration(type);
            // One pitch clear of the top and each cut, at 5.075 x (750 + 1425) / 524 = 21.065 mm per row.
            // At most 2 rows before the first cut, 3 in the next 97.5 mm, 1 in each of eight 60 mm gaps
            // and 4 after the last cut. Only 17 places for 10 pitches, 9 TOPs, 2 turns, a bar and cover (23).
            Assert.Equal(21.065, 1.45 * 3.5 * ratio / exaggeration, 3);
            Assert.Equal(new[] { 67.5, 165, 225, 285, 345, 405, 465, 525, 585, 645 }, PileSections.CutsOf(type).Select(c => c.At));
            string[] Column(Scene scene) => scene.Layers.Single(l => l.Id == "annotation").Primitives.OfType<Label>()
                .Where(l => l.Alignment == LabelAlignment.MiddleLeft && l.Text.Length > 1).Select(l => l.Text).ToArray();
            string[] shortColumn = Column(Sheet2(type, 3).Find(RebarXSheet2.ElevationId).Scene);
            Assert.Equal(10, shortColumn.Count(t => t.Contains(" H12 @")));
            Assert.Equal(new[] { "+1.5 TURNS AT TOP", "+1.5 TURNS AT TOE" },
                         shortColumn.Where(t => t.StartsWith("TOP ", StringComparison.Ordinal) || t.StartsWith("+", StringComparison.Ordinal)));
            // Twice the paper height admits all nine starts, from 135 to 615 mm.
            string[] tall = Column(ElevationScene.Draw(type, "v1", exaggeration, null, ratio / 2));
            Assert.Equal(23, tall.Length);
            // Counts go before starts. With room each repeated middle mark names one bar.
            // The end bars have their own extra turns.
            Assert.Equal(8, tall.Count(t => t.Contains(" 1 H12 @")));
            Assert.Equal(shortColumn.OrderBy(t => t), tall.Where(t => !t.StartsWith("TOP ", StringComparison.Ordinal))
                .Select(t => t.Replace(" 1 H12 @", " H12 @")).OrderBy(t => t));
            Assert.Equal(zones.Skip(1).Select(z => FormattableString.Invariant($"TOP {z.From / 1000:0.000}")),
                         tall.Where(t => t.StartsWith("TOP ", StringComparison.Ordinal)));
        }

        [Fact]
        public void Holding_NamesTheSheet_ItsDrawingDoesNotFit()
        {
            // A drawing that passes its box is refused, never clipped, on the sheet it is on: P1's section in a box 100 mm wide.
            PileTypeSchedule p1 = RebarXSheet2Tests.P1();
            SectionCut cut = PileSections.CutsOf(p1)[0];
            var small = new Bounds(300, 100, 400, 250);
            var drawn = new Viewport("section-A", SectionScene.Draw(p1, cut, "v1"), PaperTransform.AtRatio(small, 10, 1, new Point2(-0.02, 0)));
            Assert.EndsWith(": the pile type does not fit sheet 1.", Assert.Throws<InvalidOperationException>(() => RebarXSheet2.Holding(drawn)).Message);
            Assert.EndsWith(": the pile type does not fit sheet 2.",
                            Assert.Throws<InvalidOperationException>(() => RebarXSheet2.Holding(drawn, RebarXSheet3.Number)).Message);

            // The sections sheet lays its sections out as its own, and holds each drawing on it.
            Assert.Equal(RebarXSheet3.Number, RebarXSheet3.Layout(Four(1200)).Sheet);
            var sections = new SectionsLayout(RebarXSheet2.SectionRatio, RebarXSheet3.Number);
            sections.Add(cut, small, Array.Empty<DetailItem>(), new Bounds(406, 100, 531, 250));
            Assert.EndsWith(": the pile type does not fit sheet 2.",
                            Assert.Throws<InvalidOperationException>(() => sections.Viewports(p1, "v1").ToList()).Message);

            // So are its details: A's spiral in a box 20 mm wide, beside a unit that holds its section.
            var unit = new Bounds(300, 100, 300 + SectionUnits.Width(p1, 10), 100 + SectionUnits.Height(p1, 10));
            var details = new SectionsLayout(RebarXSheet2.SectionRatio, RebarXSheet3.Number);
            details.Add(cut, unit, RebarXSheet2.Assign(PileSections.CutsOf(p1))[0], new Bounds(unit.MaxX + 6, unit.MinY, unit.MaxX + 26, unit.MaxY));
            var narrow = Assert.Throws<InvalidOperationException>(() => details.Viewports(p1, "v1").ToList());
            Assert.StartsWith("The box \"details-A\" ", narrow.Message);
            Assert.EndsWith(": the pile type does not fit sheet 2.", narrow.Message);

            // The elevation sheet lays its sections out as its own, so their refusals name the elevation sheet.
            Assert.Equal(1, RebarXSheet2.Layout.Of(p1).Sections.Sheet);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        public void Sheet3_AGrownUnit_CountsAtItsGrownHeight_WhereTheColumnBreaks(int grown)
        {
            // The grown row can start the column or stand in it. The next column starts at the same top.
            double[] pitches = { 100, 100 };
            pitches[grown] = 300;
            PileTypeSchedule type = RebarXSheet2Tests.Type(800, 18000, TwoRuns(),
                new[] { Spiral(0, 0, 3000, pitches[0]), Spiral(1, 3000, 6000, pitches[1]), Spiral(2, 6000, 15000, 150), Spiral(3, 15000, 18000, 100) });
            IReadOnlyList<IReadOnlyList<DetailItem>> assigned = RebarXSheet2.Assign(PileSections.CutsOf(type));
            Assert.Equal(5, assigned.Count);
            double turns = grown == 0 ? 5.2 : 0;
            Assert.Equal(258.625 + turns, SectionUnits.HeightWith(type, assigned[grown].Take(1).ToArray(), 10), 3);

            PlatformSheet sheet = Sheet3(type);
            Near(10, RebarXSheet3.SectionRatioOf(type));
            var details = Named(sheet, "details-");
            var sections = Named(sheet, "section-");
            Assert.Equal(2, sections.Select(v => v.Paper.MinX).Distinct().Count());
            Assert.True(details[grown].Paper.Height > SectionUnits.Height(type, 10));
            var second = sections.First(v => v.Paper.MinX > sections[0].Paper.MaxX);
            var units = RebarXSheet3.Layout(type).Units;
            var start = units.Single(u => RebarXSheet2.SectionId(u.Cut) == second.Id);
            Near(details[0].Paper.MaxY, start.DetailsBox?.MaxY ?? second.Paper.MaxY);
        }

        [Fact]
        public void Sheet3_TitleBlock_NamesTheSectionsSheet_AndTheBlocksStandAsOnSheet2()
        {
            // The title names the type. The subtitle and drawing number identify the sections sheet.
            PileTypeSchedule type = Four(1200);
            PlatformSheet three = Sheet3(type), two = Sheet2(type, 4);
            string[] texts = TitleBlockTexts(three);
            Assert.Contains("PILE TYPE P1", texts);
            Assert.Contains("24 PILES \u00B7 DIAMETER 1200 \u00B7 SECTIONS, SPIRAL AND RING DETAILS", texts);
            Assert.Contains("PRJ-RX-02", texts);
            Assert.Contains("2 OF 4", texts);

            // The notes stay fixed (#660). The legend takes its height from this sheet's entries.
            RebarXScheduleSheetTests.SamePaper(two.Viewports[0], three.Viewports[0]);
        }

        [Fact]
        public void Sheet3_TooWideAt1To10_IsDrawnAt1To20()
        {
            // Four cuts of a 1500 mm pile. At 1:10 its units, 180.25 mm tall, stand three to a column, and two columns, each
            // 197.04 + 6 + 155 = 358.04 mm wide, need 722.08 mm of the room's 671. At 1:20 the four stand in one column,
            // 4 x 105.25 + 3 x 2 = 427 mm tall and 122.04 + 6 + 87.5 + 6 + 87.5 = 309.04 mm wide, centred in the room.
            PileTypeSchedule type = Four(1500);
            PlatformSheet sheet = Sheet3(type);
            Near(20, RebarXSheet3.SectionRatioOf(type));
            Viewport[] sections = Named(sheet, "section-"), details = Named(sheet, "details-");
            Assert.Equal(4, sections.Length);
            Assert.Equal(8, details.SelectMany(DetailTitles).Count());
            Assert.All(sections.Concat(details), v => Near(20, v.Transform.Ratio));
            Assert.All(details, v => CheckScales(v, 20));
            Assert.All(sections, v => Near(681 - details.Max(d => d.Paper.MaxX), v.Paper.MinX - 10));
            for (int i = 1; i < details.Length; i++) Near(details[i - 1].Paper.MinY - 2, details[i].Paper.MaxY);
        }

        [Fact]
        public void Six_cuts_keep_their_full_spirals_at_one_to_twenty()
        {
            PileTypeSchedule type = RebarXSheet2Tests.Type(2650, 18000,
                Enumerable.Range(0, 6).Select(i => new LongitudinalZoneRow(i, "P1", i * 3000, (i + 1) * 3000, 40 - i, 25)).ToArray(),
                new[] { Spiral(0, 0, 3000, 100), Spiral(1, 3000, 6000, 340), Spiral(2, 6000, 15000, 330), Spiral(3, 15000, 18000, 340) }, null,
                Enumerable.Range(0, 3).Select(i => new RingZoneRow(i, "P1", i * 6000, (i + 1) * 6000, new[] { 16, 20, 25 }[i], 2000)).ToArray());
            Assert.Equal(6, PileSections.CutsOf(type).Count);
            Near(20, RebarXSheet3.SectionRatioOf(type));
            var details = SectionSheets(type).SelectMany(p => Named(p, "details-")).ToArray();
            Assert.Equal(4, Layouts(type).SelectMany(p => p.AllDetails).Where(i => i.Kind == DetailKind.Spiral).Select(i => i.Zone.Row).Distinct().Count());
            Assert.All(details, v => CheckScales(v, 20));
        }

        // Many spiral zones over two bar sizes, so one ring detail with two lines (#1976): a box wider than the lines need gave the
        // first no room for its columns, and the second line gave the other a third column until its ring stood elsewhere.
        [Theory]
        [InlineData(1500.0, 10)]
        [InlineData(2000.0, 8)]
        public void Sheet3_WithManyCuts_HasRoomForTheRingsLines(double diameter, int zones)
        {
            double cage = zones * 3000;
            PileTypeSchedule type = RebarXSheet2Tests.Type(diameter, cage,
                new[] { new LongitudinalZoneRow(0, "P1", 0, cage / 2, 16, 32), new LongitudinalZoneRow(1, "P1", cage / 2, cage, 16, 25) },
                Enumerable.Range(0, zones).Select(i => Spiral(i, i * 3000, (i + 1) * 3000, i % 2 == 0 ? 100 : 150)).ToArray());
            PlatformSheet sheet = Sheet3(type);
            Near(20, RebarXSheet3.SectionRatioOf(type));
            var titles = Named(sheet, "details-").SelectMany(DetailTitles).ToArray();
            Assert.Equal(zones, titles.Count(t => t.StartsWith("SPIRAL ", StringComparison.Ordinal)));
            Assert.Equal(diameter == 1500 ? zones : 1, titles.Count(t => t.StartsWith("RING ", StringComparison.Ordinal)));
        }

        [Fact]
        public void Sheet3_TooWideEvenAt1To40_IsRefused_NamingTheBox()
        {
            // Thirty cuts of a 3000 mm pile at 1:40: units 30.25 + 75 = 105.25 mm tall stand five to a column, and six columns,
            // each 59 + 75 = 134 mm wide without a detail, need 834 mm of the room's 671. The first passes the frame.
            PileTypeSchedule type = RebarXSheet2Tests.Type(3000, 30000, new[] { new LongitudinalZoneRow(0, "P1", 0, 30000, 32, 32) },
                Enumerable.Range(0, 30).Select(i => Spiral(i, i * 1000, (i + 1) * 1000, i % 2 == 0 ? 100 : 150)).ToArray());
            Assert.Equal(30, PileSections.CutsOf(type).Count);
            var e = Assert.Throws<InvalidOperationException>(() => Sheet3(type));
            Assert.StartsWith("The box \"section-A\" ", e.Message);
            Assert.EndsWith(" passes the frame's drawing area (10, 10)-(831, 584). The sections at 1:40 do not fit the pile type's sections sheet.",
                            e.Message);
        }

        // One sections sheet, never two: where the sections fit it at none of 1:10, 1:20 and 1:25, they go to 1:30, else to 1:40, all of
        // them and their details at that one scale (the owner's choice A on #2575).
        [Theory]
        [InlineData(12, 3000.0, 30)]
        [InlineData(16, 2600.0, 40)]
        [InlineData(16, 3000.0, 40)]
        public void Sheet3_sections_that_fit_no_larger_scale_go_to_a_smaller_one(int counts, double diameter, double ratio)
        {
            PileTypeSchedule type = Counts(counts, diameter);
            PlatformSheet sheet = Sheet3(type);
            Assert.Equal(PileSections.CutsOf(type).Count, Named(sheet, "section-").Length);
            Assert.All(Named(sheet, "section-").Concat(Named(sheet, "details-")), v => Near(ratio, v.Transform.Ratio));
            Assert.All(Named(sheet, "section-"), v => Assert.Contains(v.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>(), l => l.Text == "SCALE 1:" + ratio));
            Assert.Null(RebarXSheet2.DetailsWarning(type));          // no detail is left out for it
            Assert.Equal(0, NamesOnSections(sheet, diameter));
        }

        [Fact]
        public void Large_sections_have_continuation_sheets()
        {
            PileTypeSchedule type = Four(6500);
            Assert.Equal(40, RebarXSheet3.SectionRatioOf(type));
            Assert.Equal(4, SectionSheets(type).Sum(p => Named(p, "section-").Length));
            Assert.Null(RebarXSheet2.DetailsWarning(type));
        }

        // Nine marks lap at this section and the bars leave their names no places a whole line apart: the names stand so, and their leaders bend to them.
        [Theory]
        [InlineData(7, 3000, 36, 2, 30, 6.64)]
        [InlineData(7, 1200, 24, 1, 20, 6.4)]        // names passed the bars, and leaders bent at their dots crossed
        [InlineData(8, 3000, 36, 2, 30, 6.64)]
        [InlineData(13, 3000, 40, 2, 40, 5.4)]      // leaders bent before the last dot crossed here
        [InlineData(14, 1600, 40, 2, 25, 4.09)]      // names spread over the section's box refused the sheet here
        public void Sheet3_names_the_bars_leave_no_room_for_stand_a_line_apart_on_bent_leaders(int counts, double diameter, int most, int step, double ratio, double apart)
        {
            PileTypeSchedule type = RebarXSheet2Tests.Type(diameter, 12000,
                Enumerable.Range(0, counts).Select(i => new LongitudinalZoneRow(i, "P1", i * 12000.0 / counts, (i + 1) * 12000.0 / counts, most - step * i, 32)).ToArray(),
                new[] { Spiral(0, 0, 12000, 150) }, below: 100);
            Viewport section = Named(Sheet3(type), "section-").First();
            Near(ratio, section.Transform.Ratio);
            List<Primitive> callouts = section.Scene.Layers.Single(l => l.Id == "callouts").Primitives.ToList();
            double mm = 1000 / section.Transform.Ratio;
            List<Label> names = callouts.OfType<Label>().OrderByDescending(l => l.Anchor.Y).ToList();
            for (int i = 1; i < names.Count; i++)
                Assert.True((names[i - 1].Anchor.Y - names[i].Anchor.Y) * mm >= apart, names[i - 1].Text + " / " + names[i].Text + " " + (names[i - 1].Anchor.Y - names[i].Anchor.Y) * mm);
            List<Polyline> leaders = callouts.OfType<Polyline>().ToList();
            Assert.Contains(leaders, l => l.Points.Count > 2);
            Assert.All(names, name => Assert.True(Math.Abs(name.Anchor.Y) < diameter / 2000, name.Text));
            Assert.Equal(leaders.Count, names.Count);
            // Where they bend, the leaders stand in their names' order, clear of each other.
            double[] bends = names.Select(n => leaders.Single(l => l.Entity.Equals(n.Entity)).Points[1].Y).ToArray();
            for (int i = 1; i < bends.Length; i++) Assert.True((bends[i - 1] - bends[i]) * mm > 1.99, names[i].Text);
            // Each leader runs from its own dot to its own name, and none crosses another.
            foreach (Label name in names)
            {
                Polyline leader = leaders.Single(l => l.Entity.Equals(name.Entity));
                Marker dot = callouts.OfType<Marker>().Single(m => m.Entity.Equals(name.Entity));
                Assert.Equal(dot.Point, leader.Points[0]);
            }
            double Side(Point2 a, Point2 b, Point2 p) => (b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X);
            bool Cross(Point2 a, Point2 b, Point2 c, Point2 d) => Side(a, b, c) * Side(a, b, d) < -1e-12 && Side(c, d, a) * Side(c, d, b) < -1e-12;
            for (int i = 0; i < leaders.Count; i++)
                for (int j = i + 1; j < leaders.Count; j++)
                    Assert.DoesNotContain(leaders[i].Points.Skip(1).Select((p, m) => (leaders[i].Points[m], p)), s =>
                        leaders[j].Points.Skip(1).Select((q, m) => (leaders[j].Points[m], q)).Any(t => Cross(s.Item1, s.Item2, t.Item1, t.Item2)));
        }

        // The line names the cuts from the first to the last, however many there are: five cuts are A TO E (#1597's tests
        // review, SHOULD-6).
        [Fact]
        public void Sheet2_NamesEveryCut_ItSendsToSheet3_FromTheFirstToTheLast()
        {
            PileTypeSchedule type = Five(1200);
            Assert.Equal("ABCDE", string.Concat(PileSections.CutsOf(type).Select(c => c.Letter)));
            Label see = Assert.Single(Sheet2(type, 4).Viewports[0].Scene.Layers.Single(l => l.Id == RebarXSheet2.SeeSectionsId)
                                                     .Primitives.OfType<Label>());
            Assert.Equal("SECTIONS A TO E: SEE SHEET 2", see.Text);
        }

        // Ø4500 with two cuts, P1's main bars and one spiral zone: every step of the ladder fits the column's height, and at
        // every step a box runs into the blocks column. Of refuses the type, and Slots and DetailsLeftOut refuse it in the
        // same words, the last step's (#1597's tests review, SHOULD-7).
        [Fact]
        public void SlotsAndDetailsLeftOut_RefuseATypeNoStepFitsForItsBoxes_InOfsWords()
        {
            PileTypeSchedule type = RebarXSheet2Tests.Type(4500, 18000, TwoRuns(), new[] { Spiral(0, 0, 18000, 150) });
            Assert.Equal("AB", string.Concat(PileSections.CutsOf(type).Select(c => c.Letter)));
            string refused = Assert.Throws<InvalidOperationException>(() => Sheet2(type, 3)).Message;
            Assert.EndsWith(" overlap.", refused);
            Assert.DoesNotContain("does not fit sheet 2", refused);
            Assert.Equal(refused, Assert.Throws<InvalidOperationException>(() => RebarXSheet2.Slots(type)).Message);
            Assert.Equal(refused, Assert.Throws<InvalidOperationException>(() => RebarXSheet2.DetailsLeftOut(type)).Message);
        }

        // A pile whose number of main bars changes five times in a 30 m cage, bars of 12 m, one spiral and one ring zone (#2483).
        internal static PileTypeSchedule FiveChanges(double diameter, double? cap)
            => RebarXSheet2Tests.Type(diameter, 30000,
                                      Enumerable.Range(0, 6).Select(i => new LongitudinalZoneRow(i, "P1", i * 5000, (i + 1) * 5000, 20 - 2 * i, 32)).ToArray(),
                                      new[] { Spiral(0, 0, 30000, 150) }, cap, below: 100);

        // A 30 m pile whose main bars go down by two at each of the counts, with one spiral.
        internal static PileTypeSchedule Counts(int counts, double diameter)
            => RebarXSheet2Tests.Type(diameter, 30000,
                                      Enumerable.Range(0, counts).Select(i => new LongitudinalZoneRow(i, "P1", i * 30000.0 / counts, (i + 1) * 30000.0 / counts, 32 - 2 * i, 32)).ToArray(),
                                      new[] { Spiral(0, 0, 30000, 150) }, below: 100);

        // A column of sections with no detail beside it keeps no width for one where the sheet would else be refused (#2575).
        [Theory]
        [InlineData(9, 2200.0)]
        [InlineData(9, 2600.0)]
        [InlineData(12, 2200.0)]
        [InlineData(12, 2600.0)]
        public void A_column_without_details_gives_its_width_back(int counts, double diameter)
        {
            PileTypeSchedule type = Counts(counts, diameter);
            SectionsLayout laid = RebarXSheet3.Layout(type);
            Assert.Equal(25, laid.Ratio);
            Assert.Equal(PileSections.CutsOf(type).Count, laid.Units.Count);
            Assert.Null(RebarXSheet2.DetailsWarning(type));          // no detail is left out for it
            var columns = laid.Units.GroupBy(u => u.Section.MinX).OrderBy(c => c.Key).ToList();
            var bare = columns.Where(c => c.All(u => u.Details.Count == 0)).ToList();
            Assert.NotEmpty(bare);
            Assert.All(bare.SelectMany(c => c), u => Assert.Null(u.DetailsBox));
            Assert.All(columns.Except(bare).SelectMany(c => c), u => Assert.NotNull(u.DetailsBox));
            double Right(IEnumerable<SectionsLayout.Unit> column) => column.Max(u => Math.Max(u.Section.MaxX, u.DetailsBox?.MaxX ?? 0));
            for (int i = 1; i < columns.Count; i++)
                Assert.Equal(SectionUnits.DetailsGapMm, columns[i].Key - Right(columns[i - 1]), 6);
            // The group stands in the room's middle.
            Assert.Equal(columns[0].Key - RebarXSheet3.Room.MinX, RebarXSheet3.Room.MaxX - Right(columns.Last()), 6);
            Assert.True(columns[0].Key >= RebarXSheet3.Room.MinX);
            // Every name stands right of the bar it points to, so none covers it.
            var leaders = laid.Viewports(type, "v1").SelectMany(v => v.Scene.Layers).Where(l => l.Id == "callouts").SelectMany(l => l.Primitives).OfType<Polyline>().ToList();
            Assert.NotEmpty(leaders);
            Assert.All(leaders, l => Assert.True(l.Points[0].X < l.Points[1].X));
        }

        // It is tried before a detail is left out: this pile's sheet was printed without its spiral.
        [Fact]
        public void A_column_without_details_gives_its_width_back_before_a_detail_is_left_out()
        {
            PileTypeSchedule type = RebarXSheet2Tests.Type(2750, 30000,
                Enumerable.Range(0, 8).Select(i => new LongitudinalZoneRow(i, "P1", i * 3750, (i + 1) * 3750, 32 - 2 * i, 32)).ToArray(),
                new[] { Spiral(0, 0, 30000, 2000) }, below: 100, rings: new RingZoneRow[0]);
            Assert.Null(RebarXSheet2.DetailsWarning(type));
            Assert.Equal(8, Layouts(type).Sum(p => p.Units.Count));
            Assert.Equal(DetailKind.Spiral, Assert.Single(Layouts(type).SelectMany(p => p.AllDetails)).Kind);
        }

        // Keep the empty column's boxes unless their space is needed for the ring.
        [Theory]
        [InlineData(1800, true)]
        [InlineData(2200, false)]
        public void A_column_without_details_keeps_its_width_where_the_sheet_has_it(double diameter, bool reserved)
        {
            SectionsLayout laid = RebarXSheet3.Layout(Counts(5, diameter));
            Assert.Equal(20, laid.Ratio);
            Assert.True(laid.Row);
            Assert.All(laid.Units.Take(4), u => Assert.NotNull(u.DetailsBox));
            Assert.Equal(reserved, laid.Units.Last().DetailsBox.HasValue);
        }

        // How many bar names stand on their section: the name starts short of the circle's edge at its height.
        private static int NamesOnSections(PlatformSheet sheet, double diameter)
            => Named(sheet, "section-").Sum(v =>
            {
                double mm = 1000 / v.Transform.Ratio, r = diameter / 2 / v.Transform.Ratio;
                return v.Scene.Layers.Single(l => l.Id == "callouts").Primitives.OfType<Label>().Count(l =>
                {
                    double y = Math.Max(0, Math.Abs(l.Anchor.Y * mm) - RebarXSheet2.TextMm / 2);
                    return y < r && l.Anchor.X * mm - 0.8 < Math.Sqrt(r * r - y * y);
                });
            });

        // The shorter names clear their section at 1:20 without moving the detail boxes.
        [Theory]
        [InlineData(5, 1400.0)]
        [InlineData(5, 1800.0)]
        [InlineData(5, 2200.0)]
        [InlineData(5, 2600.0)]
        public void Sheet3_the_names_stand_clear_of_their_section(int counts, double diameter)
        {
            PileTypeSchedule type = Counts(counts, diameter);
            SectionsLayout laid = RebarXSheet3.Layout(type);
            Assert.Equal(20, laid.Ratio);
            Assert.False(laid.NamesCover(type));         // shorter labels now fit the original width
            PlatformSheet sheet = Sheet3(type);
            Assert.Equal(0, NamesOnSections(sheet, diameter));
            Assert.Equal(laid.Units.Where(u => u.Details.Count > 0).Select(u => u.DetailsBox.Value.MinX), Named(sheet, "details-").Select(v => v.Transform.Paper.MinX));
            Assert.Null(RebarXSheet2.DetailsWarning(type));
            Assert.All(laid.Units, u => Assert.Equal(SectionUnits.Width(type, 20), u.Section.Width, 6));
            double right = laid.Units.Max(u => u.DetailsBox?.MaxX ?? u.Section.MaxX);
            // In the room's middle, save that the Ø2200's words stand 3.3 mm off it, clear of the frame's centring mark.
            double off = (laid.Units.Min(u => u.Section.MinX) - RebarXSheet3.Room.MinX - (RebarXSheet3.Room.MaxX - right)) / 2;
            Assert.InRange(Math.Abs(off), 0, diameter == 2200 ? 3.5 : 1e-6);
        }

        // The elevation sheet also keeps its original section width.
        [Fact]
        public void Sheet2_the_names_stand_clear_of_their_section()
        {
            PileTypeSchedule type = OnSheet2();
            PlatformSheet sheet = Sheet2(type, 3);
            Assert.All(Named(sheet, "section-"), v => Assert.Equal(20, v.Transform.Ratio));
            Assert.Equal(0, NamesOnSections(sheet, 1400));
            Bounds section = Named(sheet, "section-").First().Transform.Paper;
            Assert.Equal(SectionUnits.Width(type, 20), section.Width, 6);
            var details = Named(sheet, "details-");
            Assert.Equal(3, details.Length);
            Assert.All(details, v => Assert.Equal(section.MaxX + SectionUnits.DetailsGapMm, v.Paper.MinX, 6));
        }

        internal static PileTypeSchedule OnSheet2() => RebarXSheet2Tests.Type(1400, 30000,
            Enumerable.Range(0, 3).Select(i => new LongitudinalZoneRow(i, "P1", i * 10000, (i + 1) * 10000, 16 - 2 * i, 20)).ToArray(),
            new[] { Spiral(0, 0, 30000, 150) }, below: 100);

        // Names that are clear already stay where they are.
        [Fact]
        public void Names_clear_of_their_section_do_not_move()
        {
            PileTypeSchedule type = Counts(3, 2200);
            SectionsLayout laid = RebarXSheet3.Layout(type);
            Assert.Equal(20, laid.Ratio);
            Assert.False(laid.NamesCover(type));
            Assert.All(laid.Units, u => Assert.Equal(SectionUnits.Width(type, laid.Ratio), u.Section.Width, 9));
        }

        [Fact]
        public void Sheet2_names_clear_of_their_section_do_not_move()
        {
            PileTypeSchedule type = Counts(2, 2200);
            Assert.False(RebarXSheet3.Needed(type));
            List<Viewport> sections = Named(Sheet2(type, 3), "section-").ToList();
            Assert.NotEmpty(sections);
            Assert.All(sections, v => Assert.Equal(20, v.Transform.Ratio));
            Assert.All(sections, v => Assert.Equal(SectionUnits.Width(type, 20), v.Transform.Paper.Width, 9));
        }

        // Where the main bars' columns leave no width for both details, the toe's stands under the head's at the head's scale: the
        // sections are on the sections sheet, so the column has the height (#2483).
        [Theory]
        [InlineData(1400.0, null)]
        [InlineData(1400.0, 1500.0)]
        [InlineData(3000.0, null)]
        [InlineData(3000.0, 1500.0)]
        public void The_toe_stands_under_the_head_where_the_two_have_no_width(double diameter, double? cap)
        {
            PileTypeSchedule type = FiveChanges(diameter, cap);
            PlatformSheet sheet = Sheet2(type, 4);
            Viewport View(string id) => sheet.Viewports.Single(v => v.Id == id);
            Viewport head = View(RebarXSheet2.HeadDetailSlot), toe = View(RebarXSheet2.ToeDetailSlot);
            if (diameter == 1400 && cap == null)
            {
                // Without a cap the enlarged pair fits side by side. The initial stack still needs both rows.
                var original = RebarXSheet2.Layout.BeforeEnlargement(type, SheetFont.Read(out _));
                Assert.Equal(original.HeadDetail.MinX, original.ToeDetail.MinX, 9);
                Assert.Equal(8, original.HeadDetail.MinY - original.ToeDetail.MaxY, 9);
                Assert.Equal(91, original.ToeDetail.Height, 9);
                Assert.Equal(6, toe.Paper.MinX - head.Paper.MaxX, 9);
                Assert.Equal(head.Paper.MinY, toe.Paper.MinY, 9);
                Assert.Equal(15, head.Transform.Ratio, 9);
            }
            else
            {
                Assert.Equal(head.Paper.MinX, toe.Paper.MinX, 9);
                Assert.Equal(8, head.Paper.MinY - toe.Paper.MaxY, 9);
                Assert.Equal(91, toe.Paper.Height, 9);
            }
            Assert.Equal(head.Transform.Ratio, toe.Transform.Ratio);
            Assert.True(Math.Max(head.Paper.MaxX, toe.Paper.MaxX) < RebarXSheet2.BlocksColumn.MinX);
            // The line that sends to the sections sheet is under both, and the group stands in the frame's middle.
            Label see = Assert.Single(sheet.Viewports[0].Scene.Layers.Single(l => l.Id == RebarXSheet2.SeeSectionsId).Primitives.OfType<Label>());
            Assert.Equal("SECTIONS A TO F: SEE SHEET 2", see.Text);
            Assert.Equal(2, toe.Paper.MinY - see.Anchor.Y, 9);
            Assert.Equal(RebarXSheet2.Inside.MaxY - head.Paper.MaxY, see.Anchor.Y - RebarXSheet2.TitleMm - RebarXSheet2.Inside.MinY, 9);
            Assert.Null(RebarXSheet2.DetailsLeftOut(type));
        }

        // The head's detail over the toe's still takes the free height: a 4 m cap is drawn whole, and in its own box (#2483).
        [Fact]
        public void The_head_over_the_toe_takes_the_height_a_deep_cap_needs()
        {
            var layout = RebarXSheet2.Layout.Of(FiveChanges(1400, 4000));
            Assert.True(layout.Under);
            Assert.Equal(0, layout.HeadPlan.Cut);
            Assert.Equal(20, layout.HeadPlan.Ratio);       // in the head's first height it is whole only at 1:100
            Assert.Equal(20, layout.ToePlan.Ratio);
            Assert.True(layout.HeadDetail.Height > 4000 / layout.HeadPlan.Ratio);
            Assert.True(layout.HeadPlan.Foot + layout.HeadPlan.Above / layout.HeadPlan.Ratio <= layout.HeadDetail.Height + 1e-6);
        }

        // Where both have the width they stay side by side, on one foot.
        [Fact]
        public void The_toe_stays_beside_the_head_where_the_two_have_the_width()
        {
            PlatformSheet sheet = Sheet2(Five(1200), 4);
            Bounds head = sheet.Viewports.Single(v => v.Id == RebarXSheet2.HeadDetailSlot).Paper, toe = sheet.Viewports.Single(v => v.Id == RebarXSheet2.ToeDetailSlot).Paper;
            Assert.Equal(6, toe.MinX - head.MaxX, 9);
            Assert.Equal(head.MinY, toe.MinY, 9);
        }

        // A type of more than three cuts has the head and toe details alone in the elevation sheet's middle column. Runs enough widen the main
        // bars' column until no detail has room beside it: the sheet leaves the two out and says so (#2875). More runs leave no room for
        // the line to the sections sheet either: Of refuses the type, and Slots and DetailsLeftOut refuse it in the same words (#1597's tests
        // review, SHOULD-7).
        [Fact]
        public void SlotsAndDetailsLeftOut_RefuseATypeWithNoRoomForTheReference_InOfsWords()
        {
            Assert.NotNull(Sheet2(Runs(9, 1200), 4).Find(RebarXSheet2.HeadDetailSlot));
            PileTypeSchedule crowded = Runs(30, 1200), type = Runs(45, 1200);
            Assert.True(RebarXSheet3.Needed(crowded) && RebarXSheet3.Needed(type));
            var sheet = Sheet2(crowded, 4);
            Assert.Null(sheet.Find(RebarXSheet2.HeadDetailSlot));
            Assert.Null(sheet.Find(RebarXSheet2.ToeDetailSlot));
            Assert.Contains("leaves out the pile head and toe details", RebarXSheet2.ScaleWarning(crowded, sheet));
            string refused = Assert.Throws<InvalidOperationException>(() => Sheet2(type, 4)).Message;
            Assert.Contains("no room for the sections reference", refused);
            Assert.Equal(refused, Assert.Throws<InvalidOperationException>(() => RebarXSheet2.Slots(type)).Message);
            Assert.Equal(refused, Assert.Throws<InvalidOperationException>(() => RebarXSheet2.DetailsLeftOut(type)).Message);
        }
    }
}
