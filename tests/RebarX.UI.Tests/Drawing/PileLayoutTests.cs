using System;
using System.IO;
using System.Linq;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.rebarx.core;
using mbi.platform.editing;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using Xunit;

namespace RebarX.UI.Tests.Drawing
{
    /// <summary>Project plan and setting-out table on the same drawing.</summary>
    public class PileLayoutTests
    {
        /// <summary>Layout problems are findings even when the plan can still print.</summary>
        [Fact]
        public void Problems()
        {
            var book = Example.Workbook(Sheet.Read(RebarXTables.Piles,
                Sheet.Row("Missing", "P2"), Sheet.Row("Close", "P1", 0, 0), Sheet.Row("Twin", "P1", 0, 0),
                Sheet.Row("Near", "P1", 0.12345, 0), Sheet.Row("Far", "P1", 900000, 100)));
            var read = RebarXRead.Of(RebarXTables.All.ToDictionary(t => t, t => ReadResult.Of(book.Tables[t.TableId])), TextHasher.Instance);
            var findings = mbi.rebarx.ui.results.RebarXFindings.Of(read.Input, read.Schedule);
            foreach (string rule in new[] { "Layout position", "Layout overlap", "Layout precision", "Layout scale" })
                Assert.Contains(findings, item => item.Finding.RuleId == rule);
            var layout = RebarXSheets.Of(read).Numbers.Layout;
            var position = layout.Warnings.Single(w => w.RuleId == "Layout position");
            Assert.Contains("Missing", position.Title);
            Assert.Equal(2, position.Subjects.Count);
            Assert.Contains("Far", layout.Warnings.Single(w => w.RuleId == "Layout scale").Title);
            var table = layout.Draw(1, 1).Find(RebarXSheet2.PaperId).Scene.Layers
                .Where(l => l.Id.StartsWith("layout.table.")).SelectMany(l => l.Primitives).OfType<Label>().Select(l => l.Text);
            Assert.Contains("Missing", table);
            Assert.Contains("\u2014", table);
        }

        private static RebarXSheets Project(SheetSize size, params object[][] rows)
        {
            var book = Example.Workbook(Sheet.Read(RebarXTables.Piles, rows));
            return RebarXSheets.Of(RebarXRead.Of(RebarXTables.All.ToDictionary(t => t,
                t => ReadResult.Of(book.Tables[t.TableId])), TextHasher.Instance), size: size);
        }

        /// <summary>Extra typed precision is disclosed beside the coordinates.</summary>
        [Fact]
        public void RoundedLevels()
        {
            var project = Project(SheetSize.A1, Sheet.Row("A", "P1", 1, 2, -0.12345, -20));
            Assert.Contains(project.Numbers.Layout.Warnings, w => w.RuleId == "Layout levels");
        }

        /// <summary>A formula's result that Excel shows as 674127.55 is not called rounded; the smallest typed digits are.</summary>
        [Fact]
        public void FormulaIsNotRounded()
        {
            double east = 674120.35 + 2 * 3.6, cutOff = 12.3 - 20.1;
            Assert.NotEqual(674127.55, east);
            Assert.NotEqual(-7.8, cutOff);
            bool Told(string rule, object x, object level) => Project(SheetSize.A1, Sheet.Row("A", "P1", 674120.35, 0), Sheet.Row("B", "P1", x, 0, level, -40))
                .Numbers.Layout.Warnings.Any(w => w.RuleId == rule);
            Assert.False(Told("Layout precision", east, cutOff));
            Assert.False(Told("Layout levels", east, cutOff));
            Assert.True(Told("Layout precision", 674127.55001, cutOff));
            Assert.True(Told("Layout levels", east, -7.80001));
        }

        /// <summary>Without a position the elevation still starts at one.</summary>
        [Fact]
        public void NoPosition()
        {
            var project = Project(SheetSize.A1, Sheet.Row("Blank", "P1"));
            Assert.Empty(project.LayoutPages);
            Assert.Equal(1, project.Numbers["P1"].First);
            Assert.Empty(project.Numbers.Layout.Warnings);
        }

        /// <summary>Paper size changes pagination, never the site coordinates in CAD.</summary>
        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        public void LongSite(int size)
        {
            var paper = size == 1 ? SheetSize.A1 : size == 2 ? SheetSize.A2 : SheetSize.A3;
            var project = Project(paper, Enumerable.Range(0, 300).Select(i =>
                Sheet.Row("R" + i, "P1", 310000.125 + i * 3, 2530000.875)).ToArray());
            var pages = project.LayoutPages.Select(project.LayoutSheet).ToArray();
            Assert.All(pages, CheckPage);
            Assert.Equal(pages.Length + 1, project.Numbers["P1"].First);
            var view = LayoutPlan.Of(RebarXSheetSet.Of(project, out _)).Pages.First().Views.Single();
            Assert.Equal(new Point2(310000125, 2530000875), view.Place.Origin);
            Assert.Equal(DrawingPlacement.OwnCoordinates, view.Place.Drawing.Placement);
            var words = pages.SelectMany(p => p.Find(RebarXSheet2.PaperId).Scene.Layers)
                .SelectMany(l => l.Primitives).OfType<Label>().Select(l => l.Text).ToList();
            Assert.DoesNotContain("TOE (m)", words);
            Assert.Contains("R299", words);
        }

        /// <summary>A moved name gets a leader, and the names with no place are counted and named.</summary>
        [Fact]
        public void Crowded()
        {
            var sheets = Project(SheetSize.A1, Enumerable.Range(1, 40).Select(i =>
                Sheet.Row("Long-" + i, "P1", 10, 10)).ToArray());
            var plan = sheets.LayoutSheet(1).Find("layout").Scene;
            Assert.Contains(plan.Layers, l => l.Id == "layout.leaders");
            var shown = plan.Layers.SelectMany(l => l.Primitives).OfType<Label>().Select(l => l.Text).ToList();
            var lost = Enumerable.Range(1, 40).Select(i => "Long-" + i).Except(shown).ToList();
            var warning = Assert.Single(sheets.Numbers.Layout.Warnings, w => w.RuleId == "Layout names");
            Assert.Equal($"{lost.Count} pile names have no clear space on the plan: {string.Join(", ", lost.Take(3))} and {lost.Count - 3} more.", warning.Title);
            Assert.Equal(3, warning.Subjects.Count);
        }

        /// <summary>One circle and one table row, even on the smallest sheet.</summary>
        [Fact]
        public void Single()
        {
            var project = Project(SheetSize.A3, Sheet.Row("Alone", "P1", 1, 2));
            var sheet = project.LayoutSheet(1);
            CheckPage(sheet);
            Assert.Single(sheet.Find("layout").Scene.Layers.SelectMany(l => l.Primitives).OfType<Arc>());
            Assert.NotEmpty(SheetPdf.Write(sheet, SheetFont.Read(out _)));
        }

        /// <summary>The plan is available before any cage has been detailed.</summary>
        [Fact]
        public void LayoutAlone()
        {
            var book = Example.Workbook(Sheet.Read(RebarXTables.PileTypes));
            var sheets = RebarXSheets.Of(RebarXRead.Of(RebarXTables.All.ToDictionary(t => t,
                t => ReadResult.Of(book.Tables[t.TableId])), TextHasher.Instance));
            var body = new mbi.rebarx.pages.PileDrawingBodies().Sheets(sheets, null, null, _ => { }, _ => { });
            Assert.Same(sheets.LayoutSheet(1), body.Shown.Sheet);
            Assert.True(RebarXExport.CanExport(sheets, null));
            Assert.DoesNotContain(sheets.Numbers.Layout.Warnings, w => w.RuleId == "Layout diameter");
        }

        /// <summary>A mistyped coordinate can need a further decade of the same ISO scale series.</summary>
        [Fact]
        public void Remote()
        {
            var sheets = Project(SheetSize.A1, Sheet.Row("One", "P1", 0, 0), Sheet.Row("Two", "P1", 90000000, 0));
            Assert.Equal(200000000, sheets.LayoutSheet(1).Find("layout").Transform.Ratio, 3);
            Assert.Contains(sheets.Numbers.Layout.Warnings, w => w.RuleId == "Layout scale");
        }

        /// <summary>Only axes with an aligned row and room to label every interval get a chain.</summary>
        [Fact]
        public void StraightRows()
        {
            string[] Figures(params object[][] piles) => Project(SheetSize.A1, piles).LayoutSheet(1).Find("layout")
                .Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().Select(l => l.Text).ToArray();
            var straight = Figures(Sheet.Row("A", "P1", 1, 2), Sheet.Row("B", "P1", 6, 2), Sheet.Row("C", "P1", 11, 2));
            Assert.Equal(2, straight.Count(t => t == "5000"));
            Assert.Contains("10000", straight);
            var turned = Figures(Sheet.Row("A", "P1", 1, 2), Sheet.Row("B", "P1", 6, 5), Sheet.Row("C", "P1", 11, 8));
            Assert.DoesNotContain("5000", turned);
            Assert.Contains("10000", turned);
            var tight = Figures(Sheet.Row("A", "P1", 1, 2), Sheet.Row("B", "P1", 1.01, 2), Sheet.Row("C", "P1", 11, 2));
            Assert.DoesNotContain("9990", tight);
            Assert.Contains("10000", tight);
        }

        private static PileLayout Sample(int count, int across, int types, SheetSize size, bool wide = false)
        {
            int gap = wide ? 3 : 4;
            var rows = Enumerable.Range(0, count).Select(i => Sheet.Row(wide ? "ABUTMENT-NORTH-EAST-PILE-" + i : "P" + (i + 1),
                "T" + (1 + i % types), 100 + gap * (i % across), 200 + gap * (i / across), -1, -19)).ToArray();
            var input = PileInput.Read(Example.Workbook(Sheet.Read(RebarXTables.Piles, rows),
                Sheet.Read(RebarXTables.PileTypes, Enumerable.Range(1, types).Select(i => Sheet.Row("T" + i, 1000, 75, 18000)).ToArray())));
            return PileLayout.Fit(input, size, "sample");
        }

        private static Viewport Proof(PileLayout layout, string file)
        {
            var sheet = layout.Draw(1, layout.Count);
            if (Environment.GetEnvironmentVariable("LAYOUT_PROOFS") is string folder)
                File.WriteAllBytes(Path.Combine(folder, file + ".pdf"), SheetPdf.Write(sheet, SheetFont.Read(out _)));
            return sheet.Find("layout");
        }

        /// <summary>No name can be clipped or drawn across other ink.</summary>
        [Fact]
        public void LongNames()
        {
            var layout = Sample(30, 6, 1, SheetSize.A3, true);
            var view = Proof(layout, "layout-long-a3");
            var parts = view.Scene.Layers.SelectMany(l => l.Primitives).ToList();
            var font = SheetFont.Read(out _);
            Bounds Paper(Primitive p) => p is Label l ? FontMeasure.OnPaper(l, view.Transform, font)
                : Bounds.Of(new[] { view.Transform.ToPaper(new Point2(p.Bounds.MinX, p.Bounds.MinY)),
                                    view.Transform.ToPaper(new Point2(p.Bounds.MaxX, p.Bounds.MaxY)) });
            var names = parts.OfType<Label>().Where(l => l.Text.StartsWith("ABUTMENT")).ToList();
            Assert.NotEmpty(names);
            Assert.All(names, n => Assert.Equal(2.5, n.Size));
            foreach (var leader in view.Scene.Layers.Where(l => l.Id == "layout.leaders").SelectMany(l => l.Primitives))
            {
                Assert.True(view.Paper.Contains(Paper(leader)));
                Assert.DoesNotContain(parts, p => p != leader && Paper(p).Intersects(Paper(leader)));
            }
            foreach (var name in names)
            {
                Assert.True(view.Paper.Contains(Paper(name)));
                Assert.DoesNotContain(parts, p => p != name && Paper(p).Intersects(Paper(name)));
            }
            Assert.Contains(layout.Warnings, w => w.RuleId == "Layout names" && w.Title.StartsWith((30 - names.Count) + " "));
        }

        /// <summary>A long name at the plan's edge goes to the side where the view has room for it.</summary>
        [Fact]
        public void LongNameAtTheEdge()
        {
            const string name = "PIER 1 LEFT CARRIAGEWAY NORTH SIDE PILE 01";
            var view = Project(SheetSize.A3, Sheet.Row(name, "P1", 1, 1), Sheet.Row("2", "P1", 26, 11)).LayoutSheet(1).Find("layout");
            var label = Assert.Single(view.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>(), l => l.Text == name);
            Assert.True(view.Paper.Contains(FontMeasure.OnPaper(label, view.Transform, SheetFont.Read(out _))));
            Assert.Contains(view.Scene.Layers, l => l.Id == "layout.leaders");
        }

        /// <summary>Shared patterns print both types beside the pile name.</summary>
        [Fact]
        public void SevenTypes()
        {
            var view = Proof(Sample(42, 7, 7, SheetSize.A1), "layout-seven");
            var parts = view.Scene.Layers.SelectMany(l => l.Primitives).ToList();
            Assert.Contains(parts.OfType<Label>(), l => l.Text == "P1 (T1)");
            Assert.Contains(parts.OfType<Label>(), l => l.Text == "P7 (T7)");
            Assert.Equal(12, parts.OfType<Polygon>().Count());
        }

        /// <summary>The plan can use the first page alone when that preserves more names.</summary>
        [Fact]
        public void FiveHundred()
        {
            var layout = Sample(500, 25, 2, SheetSize.A1);
            var view = Proof(layout, "layout-500-1");
            Assert.Equal(200, view.Transform.Ratio);
            CheckTitle(layout.Draw(1, layout.Count), "PILE COORDINATES: SEE SHEETS 2\u2013" + layout.Count);
            Assert.Equal(500, view.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().Count(l => l.Text.StartsWith("P")));
            Assert.DoesNotContain(layout.Draw(1, layout.Count).Find("paper").Scene.Layers, l => l.Id.StartsWith("layout.table."));
            var rows = Enumerable.Range(2, layout.Count - 1).SelectMany(i => layout.Draw(i, layout.Count).Find("paper").Scene.Layers)
                .Where(l => l.Id.StartsWith("layout.table.")).SelectMany(l => l.Primitives).OfType<Label>()
                .Select(l => l.Text).Where(t => t.StartsWith("P") && t != "PILE");
            Assert.Equal(Enumerable.Range(1, 500).Select(i => "P" + i), rows);
        }

        /// <summary>A plan that takes all the height it may have leaves the words under it their room, with the table on its sheet or on the next ones.</summary>
        [Theory]
        [InlineData(4, 1, 5, 20)]
        [InlineData(500, 25, 3.7, 8)]
        public void Tallest(int count, int across, double low, double high)
        {
            RebarXSheets Site(double gap) => Project(SheetSize.A1, Enumerable.Range(0, count).Select(i =>
                Sheet.Row("P" + (i + 1), "P1", 100 + 4 * (i % across), 200 + gap * (i / across))).ToArray());
            double Scale(double gap) => Site(gap).LayoutSheet(1).Find("layout").Transform.Ratio;
            // Halve to the widest spacing that keeps the scale: one step more and the plan no longer fits.
            double scale = Scale(low);
            Assert.True(Scale(high) > scale);
            while (high - low > 0.01)
            {
                double middle = (low + high) / 2;
                if (Scale(middle) == scale) low = middle;
                else high = middle;
            }
            var site = Site(low);
            int last = site.LayoutPages.Count();
            CheckTitle(site.LayoutSheet(1), count == 4 ? null : "PILE COORDINATES: SEE SHEET" + (last == 2 ? " 2" : "S 2\u2013" + last));
        }

        /// <summary>Text in numeric fields cannot have been rounded.</summary>
        [Fact]
        public void TextCoordinates()
        {
            var layout = Project(SheetSize.A1, Sheet.Row("A", "P1", "abc", 2, "bad", -1), Sheet.Row("B", "P1", 1, 2)).Numbers.Layout;
            Assert.DoesNotContain(layout.Warnings, w => w.RuleId == "Layout precision" || w.RuleId == "Layout levels");
        }

        /// <summary>The table prints pile and type cells even with no cage.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void TableLetters(bool cage)
        {
            var book = Example.Workbook(Sheet.Read(RebarXTables.Piles, Sheet.Row("A\u6C34", "P\u6C34", 1, 2)),
                cage ? Example.Table(PileTables.Types) : Sheet.Read(RebarXTables.PileTypes));
            var input = PileInput.Read(book);
            var findings = mbi.rebarx.ui.results.SheetFontWarnings.Of(input, PileSchedule.Build(input.Project), SheetSize.A1);
            Assert.Equal(2, findings.Count(f => f.Title.Contains("U+6C34")));
        }

        /// <summary>The count warning covers both plans.</summary>
        [Fact]
        public void OneReason()
        {
            var project = Project(SheetSize.A1, Sheet.Row("A", "P1", 1, 2), Sheet.Row("B", "P1"));
            var warnings = mbi.rebarx.ui.results.RebarXFindings.Of(project.Read.Input, project.Schedule);
            Assert.DoesNotContain(warnings, f => f.Finding.RuleId == "Layout position");
            Assert.Contains(warnings, f => f.Finding.RuleId == "P-04" && f.Finding.Detail.Contains("B is counted") && f.Finding.Detail.Contains("pile layout plan"));
        }

        /// <summary>Unknown types and invalid diameters already have a finding on their cell.</summary>
        [Fact]
        public void DiameterOnce()
        {
            var project = Project(SheetSize.A1, Sheet.Row("A", "Unknown", 1, 2));
            var warnings = mbi.rebarx.ui.results.RebarXFindings.Of(project.Read.Input, project.Schedule);
            Assert.Contains(warnings, f => f.Finding.RuleId == PileRules.UnknownType);
            Assert.DoesNotContain(warnings, f => f.Finding.RuleId == "Layout diameter");
        }

        /// <summary>Before any cage, the layout still prints the project, signatures, parties and revision.</summary>
        [Fact]
        public void LayoutColumnLetters()
        {
            var settings = Example.ExampleDrawingSettings();
            var columns = RebarXTables.CoreColumns(PileTables.Settings).ToList();
            Array.Resize(ref settings, columns.Count);
            settings[columns.IndexOf(RebarXTables.ProjectName)] = "Site\u6C34";
            settings[columns.IndexOf(RebarXTables.DrawnBy)] = "X\u6C34";
            var input = PileInput.Read(Example.Workbook(Example.Settings(settings), Sheet.Read(RebarXTables.PileTypes),
                Sheet.Read(RebarXTables.Parties, Sheet.Row("Owner", "Owner\u6C34")),
                Sheet.Read(RebarXTables.Revisions, Sheet.Row("A", "2026-01-01", "Issue\u6C34", "X", "Y", "Z"))));
            var findings = mbi.rebarx.ui.results.SheetFontWarnings.Of(input, PileSchedule.Build(input.Project), SheetSize.A1);
            Assert.Equal(4, findings.Count(f => f.Title.Contains("U+6C34")));
        }

        /// <summary>Where small symbols cannot carry hatch, the label identifies each type.</summary>
        [Fact]
        public void SmallSymbols()
        {
            var layout = Sample(6 * 81, 81, 6, SheetSize.A1);
            var parts = layout.Draw(1, layout.Count).Find("layout").Scene.Layers.SelectMany(l => l.Primitives);
            Assert.Empty(parts.OfType<Polygon>());
            Assert.Contains(parts.OfType<Label>(), l => l.Text.EndsWith("(T1)"));
        }

        /// <summary>Repeatable, opt-in measurements on the same drawing input without workbook reading.</summary>
        [Fact]
        public void LargeSite()
        {
            var input = PileInput.Read(Example.Workbook(Sheet.Read(RebarXTables.Piles, Enumerable.Range(0, 2000)
                .Select(i => Sheet.Row("P" + i, "P1", 100 + 4 * (i % 50), 200 + 4 * (i / 50), -1, -19)).ToArray())));
            PileLayout Fit() => PileLayout.Fit(input, SheetSize.A1, "test");
            var layout = Fit();
            var scene = layout.Draw(1, layout.Count).Find("layout").Scene;
            Assert.Equal(2000, scene.Layers.SelectMany(l => l.Primitives).OfType<Arc>().Count());
            // The time target applies to isolated runs, not when sharing a machine with other tests.
            if (Environment.GetEnvironmentVariable("LAYOUT_TIMINGS") != "1") return;
            var times = Enumerable.Range(0, 3).Select(i =>
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                Assert.Equal(layout.Count, Fit().Count);
                return watch.ElapsedMilliseconds;
            }).OrderBy(t => t).ToArray();
            Assert.True(times[1] < 100, $"Median {times[1]} ms");
        }

        /// <summary>Layout type lookup uses the same trimmed, case-insensitive marks as the schedule.</summary>
        [Fact]
        public void MarkLookup()
        {
            var project = Project(SheetSize.A1, Sheet.Row("A", "P1", 0, 0), Sheet.Row("B", " p1 ", 5, 0),
                Sheet.Row("C", " P1", 10, 0), Sheet.Row("D", "p1", 15, 0));
            Assert.DoesNotContain(project.Numbers.Layout.Warnings, w => w.RuleId == "Layout diameter");
            var page = project.LayoutSheet(1);
            Assert.Equal(4, page.Find("layout").Scene.Layers.SelectMany(l => l.Primitives).OfType<Arc>().Count());
            Assert.Single(page.Find("paper").Scene.Layers.Single(l => l.Id == "block.keyplan").Primitives.OfType<Arc>());
        }

        /// <summary>The grid writes a minus as the table does, and a pile without a type shows its name alone.</summary>
        [Fact]
        public void GridMinusAndNoType()
        {
            var project = Project(SheetSize.A3, Sheet.Row("A", "P1", -50.5, -80.25), Sheet.Row("B", "P2", -10.5, -40.25), Sheet.Row("D", "", -30, -60));
            var words = project.LayoutSheet(1).Find("layout").Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().Select(l => l.Text).ToList();
            Assert.Contains(words, w => w.StartsWith("N \u2212"));
            Assert.DoesNotContain(words, w => w.Contains("-"));
            Assert.Contains("A (P1)", words);
            Assert.Contains("D", words);
        }

        private static Label[] KeyLabels(PileLayout layout, double width) =>
            layout.Key(new Bounds(0, 0, width, 100)).OfType<Label>().ToArray();

        /// <summary>The table, key and title count unplaced piles too.</summary>
        [Fact]
        public void AllRows()
        {
            var layout = Project(SheetSize.A1, Sheet.Row("A", "P1", 1, 2), Sheet.Row("B", "P1"), Sheet.Row("C", "P2")).Numbers.Layout;
            var labels = KeyLabels(layout, 150).Select(l => l.Text);
            Assert.Contains("2 PILES", labels);
            Assert.Contains("3 PILES", labels);
            Assert.Contains("1 PILE", labels);
            var one = Project(SheetSize.A1, Sheet.Row("A", "P1", 1, 2)).LayoutSheet(1);
            Assert.Contains(one.Find("paper").Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>(), l => l.Text == "1 PILE");
        }

        /// <summary>The sheet keeps both ends of ambiguous names and reports what was shortened.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void LongRows(bool a1)
        {
            string name = a1 ? new string('W', 119) : "PIER 1 LEFT CARRIAGEWAY NORTH SIDE PILE 0";
            var layout = Project(a1 ? SheetSize.A1 : SheetSize.A3, Sheet.Row(name + "1", "P1", 310000.125, 2530000.875, -1, -19),
                Sheet.Row(name + "2", "P1", 310004.125, 2530003.875, -1, -19)).Numbers.Layout;
            Proof(layout, a1 ? "layout-long-a1" : "layout-long-a3");
            var paper = layout.Draw(1, layout.Count).Find("paper");
            var table = paper.Scene.Layers.First(l => l.Id == "layout.table.0").Primitives;
            var room = RebarXSheet3.Room(a1 ? SheetSize.A1 : SheetSize.A3);
            var font = SheetFont.Read(out _);
            foreach (var part in table)
            {
                var bounds = part is Label label ? FontMeasure.OnPaper(label, paper.Transform, font) : part.Bounds;
                Assert.InRange(bounds.MinX, room.MinX, room.MaxX);
                Assert.InRange(bounds.MaxX, room.MinX, room.MaxX);
            }
            var names = table.OfType<Label>().Where(l => l.Text.Contains("\u2026")).ToArray();
            if (a1)
            {
                var fitted = table.OfType<Label>().Where(l => l.Text.StartsWith("W")).ToArray();
                Assert.Equal(2, fitted.Length);
                Assert.All(fitted, l => Assert.InRange(l.Size, 2.5, 3.49999));
            }
            else
            {
                Assert.Equal(2, names.Select(l => l.Text).Distinct().Count());
                foreach (var suffix in new[] { "1", "2" })
                    Assert.Contains(layout.Warnings, f => f.Title.Contains(name + suffix));
            }
        }

        /// <summary>Measure every key label including on the narrow column.</summary>
        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        public void KeyWidth(int n)
        {
            var input = PileInput.Read(Example.Workbook(Sheet.Read(RebarXTables.PileTypes, Sheet.Row("ABUTMENT-WEST", 1000, 75, 18000)),
                Sheet.Read(RebarXTables.Piles, Sheet.Row("S", "ABUTMENT-WEST", 0, 0))));
            var layout = PileLayout.Fit(input, new[] { SheetSize.A1, SheetSize.A2, SheetSize.A3 }[n - 1], "sample");
            Proof(layout, "layout-key-a" + n);
            var paper = layout.Draw(1, layout.Count).Find("paper");
            var font = SheetFont.Read(out _);
            foreach (int width in new[] { 170, 130, 100 })
            {
                var boxes = KeyLabels(layout, width).Select(l => FontMeasure.OnPaper(l, paper.Transform, font)).ToArray();
                for (int i = 0; i < boxes.Length; i++)
                {
                    Assert.True(boxes[i].MaxX <= width - 23);
                    Assert.DoesNotContain(boxes.Skip(i + 1), boxes[i].Intersects);
                }
            }
        }

        /// <summary>A key that cannot fit has an explicit warning.</summary>
        [Fact]
        public void MissingKey() => Assert.Contains(Sample(50, 10, 50, SheetSize.A3).Warnings, f => f.RuleId == "Layout key");

        /// <summary>A short dimension goes outside the extensions.</summary>
        [Fact]
        public void ShortOverall()
        {
            foreach (var size in new[] { SheetSize.A1, SheetSize.A2, SheetSize.A3 })
            {
                var view = Proof(Project(size, Sheet.Row("S", "P1", 0, 0), Sheet.Row("N", "P1", 10, 0.1)).Numbers.Layout, "layout-short-" + size.Name);
                var items = view.Scene.Layers.SelectMany(l => l.Primitives);
                var text = items.OfType<Label>().Single(l => l.Text == "100");
                var box = FontMeasure.OnPaper(text, view.Transform, SheetFont.Read(out _));
                Assert.True(box.MaxY < view.Transform.ToPaper(default).Y || box.MinY > view.Transform.ToPaper(new Point2(0, .1)).Y);
            }
        }

        /// <summary>The larger ISO step must require more space than even the plan alone has.</summary>
        [Theory]
        [InlineData(10, 8, 200)]
        [InlineData(20, 16, 500)]
        [InlineData(5, 4, 100)]
        public void LargestStep(int dx, int dy, int denominator)
        {
            var layout = Project(SheetSize.A1, Enumerable.Range(0, 100).Select(i =>
                Sheet.Row("P" + (100 + i), "P1", dx * (i % 10), dy * (i / 10), -1, -19)).ToArray()).Numbers.Layout;
            var view = Proof(layout, "layout-100-" + dx);
            Assert.Equal(denominator, view.Transform.Ratio);
            Assert.Equal(2, layout.Count);
            Assert.DoesNotContain(layout.Warnings, w => w.RuleId == "Layout names");
            int larger = KeyPlanScale.Series.Last(n => n < denominator);
            Assert.True((dx * 9 + 1.2) * 1000 / larger > view.Paper.Width - 84);
            var pages = Enumerable.Range(1, layout.Count).Select(i => layout.Draw(i, layout.Count)).ToArray();
            int Rows(mbi.platform.drawing.Sheet page) => page.Find("paper").Scene.Layers.Where(l => l.Id.StartsWith("layout.table."))
                .SelectMany(l => l.Primitives).OfType<Label>().Count(l => l.Text == "P1");
            Assert.Equal(100, pages.Sum(Rows));
            if (dx == 10)
            {
                Assert.Equal(27, Rows(pages[0]));
                if (Environment.GetEnvironmentVariable("LAYOUT_PROOFS") is string folder)
                    File.WriteAllBytes(Path.Combine(folder, "layout-100-next.pdf"), SheetPdf.Write(pages[1], SheetFont.Read(out _)));
            }
        }

        /// <summary>Even an unusable first position reaches Issues.</summary>
        [Theory]
        [InlineData(100000001, 0)]
        [InlineData("abc", null)]
        [InlineData(null, 1)]
        public void RefusedPlace(object x, object y)
        {
            var page = Project(SheetSize.A1, Sheet.Row("A", "P1", x, y));
            Assert.Empty(page.LayoutPages);
            Assert.Contains(mbi.rebarx.ui.results.RebarXFindings.Of(page.Read.Input, page.Schedule), f => f.Finding.RuleId == "Layout position");
        }

        /// <summary>Impossible scales do not stop the remaining drawings.</summary>
        [Fact]
        public void BeyondScale()
        {
            var page = Project(SheetSize.A3, Sheet.Row("West", "P1", -90000000, 0), Sheet.Row("East", "P1", 90000000, 0));
            Assert.Empty(page.LayoutPages);
            Assert.Equal(1, page.Numbers["P1"].First);
            Assert.Contains(page.Numbers.Layout.Warnings, f => f.RuleId == "Layout scale" && f.Title.Contains("West"));
        }

        /// <summary>Many piles sharing one place require one overlap group.</summary>
        [Theory]
        [InlineData(500, false)]
        [InlineData(2000, false)]
        [InlineData(5000, false)]
        [InlineData(2000, true)]
        public void GroupSpeed(int count, bool same)
        {
            var input = PileInput.Read(Example.Workbook(Sheet.Read(RebarXTables.Piles, Enumerable.Range(0, count)
                .Select(i => Sheet.Row("P" + i, "P1", 100 + (same ? 0 : 4 * (i % 50)), 200 + (same ? 0 : 4 * (i / 50)), -1, -19)).ToArray())));
            PileLayout Fit() => PileLayout.Fit(input, SheetSize.A1, "test");
            var layout = Fit();
            if (same) Assert.Contains(layout.Warnings, f => f.RuleId == "Layout overlap" && f.Title.Contains("1997 more"));
            if (Environment.GetEnvironmentVariable("LAYOUT_TIMINGS") != "1") return;
            var times = Enumerable.Range(0, 5).Select(i =>
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                Assert.Equal(layout.Count, Fit().Count);
                return watch.ElapsedMilliseconds;
            }).OrderBy(t => t).ToArray();
            if (Environment.GetEnvironmentVariable("LAYOUT_PROOFS") is string path)
                File.AppendAllText(Path.Combine(path, "times.txt"), $"{count} {same} {string.Join(",", times)}\n");
            if (same) Assert.True(times[2] < 500);
        }

        /// <summary>Rounding links to the actual fields and tangency is allowed.</summary>
        [Fact]
        public void RoundedFields()
        {
            var layout = Project(SheetSize.A1, Sheet.Row("A", "P1", 21, 3.141592, -1, -19.0009)).Numbers.Layout;
            string Field(string rule) => Assert.Single(layout.Warnings.Single(f => f.RuleId == rule).Subjects).Key;
            Assert.EndsWith("/Northing", Field("Layout precision"), StringComparison.OrdinalIgnoreCase);
            Assert.EndsWith("/Toe", Field("Layout levels"), StringComparison.OrdinalIgnoreCase);
            var tangent = Project(SheetSize.A1, Sheet.Row("A", "P1", 100000, 0), Sheet.Row("B", "P1", 100001.2, 0));
            Assert.DoesNotContain(tangent.Numbers.Layout.Warnings, f => f.RuleId == "Layout overlap");
        }

        /// <summary>Empty columns disappear and diameter rounding is reported.</summary>
        [Fact]
        public void DiameterPrecision()
        {
            var input = PileInput.Read(Example.Workbook(Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P 1", 1000.1234, 75, 18000)),
                Sheet.Read(RebarXTables.Piles, Sheet.Row("", " P 1 ", 0, 0))));
            var layout = PileLayout.Fit(input, SheetSize.A1, "test");
            Assert.Contains(KeyLabels(layout, 150), l => l.Text == "1000.123 mm");
            Assert.Contains(layout.Warnings, w => w.Title.Contains("Diameter"));
            Assert.Contains(layout.Draw(1, 1).Find("paper").Scene.Layers.First(l => l.Id == "layout.table.0").Primitives.OfType<Label>(), l => l.Text == "1000.123");
            Assert.DoesNotContain(layout.Draw(1, 1).Find("paper").Scene.Layers.First(l => l.Id == "layout.table.0").Primitives.OfType<Label>(), l => l.Text == "PILE");
        }

        /// <summary>Validation uses the same scale as the selected paper.</summary>
        [Fact]
        public void IssuePaper()
        {
            var page = Project(SheetSize.A3, Sheet.Row("A", "P1", 0, 0), Sheet.Row("B", "P1", 200, 0));
            var findings = mbi.rebarx.ui.results.RebarXFindings.Of(page.Read.Input, page.Schedule, size: page.Size);
            Assert.Contains(findings, item => item.Finding.RuleId == "Layout scale");
            Assert.Contains(mbi.rebarx.ui.results.ProjectWarnings.FindingsOf(page.Read, page.Size),
                item => item.Finding.RuleId == "Layout scale");
        }

        /// <summary>Repeated marks with positions and extreme valid coordinates still print each row.</summary>
        [Fact]
        public void RepeatedMarks()
        {
            string type = new string('T', 120), mark = new string('W', 120);
            var project = Project(SheetSize.A3, Sheet.Row("A  B", "", -99999999.125, -3),
                Sheet.Row("A  B", "P1", -99999998, -2), Sheet.Row(mark, type, -99999997, -1));
            var table = project.LayoutSheet(1).Find("paper").Scene.Layers.Where(l => l.Id.StartsWith("layout.table."))
                .SelectMany(l => l.Primitives).OfType<Label>().ToList();
            Assert.Equal(2, table.Count(l => l.Text == "A  B"));
            Assert.Contains(table, l => l.Text == "\u221299999999.125");
            Assert.Contains(project.Numbers.Layout.Warnings, w => w.Title.Contains(type));
            Assert.All(table, label => Assert.True(label.Size >= 2.5));
        }

        private static object[][] Groups()
        {
            return Enumerable.Range(0, 12).SelectMany(g =>
            {
                int across = 2 + g % 2;
                double angle = g == 5 || g == 6 ? Math.PI / 6 : 0;
                return Enumerable.Range(0, 2 * across).Select(i =>
                {
                    double x = (i % across) * (g == 0 ? 3 : 3.6), y = i / across * 3.6;
                    return Sheet.Row($"P-A{g + 1:00}-{i + 1:00}", new[] { "B", "A", "C" }[g % 3],
                        Math.Round(456702.125 + g % 4 * 14 + x * Math.Cos(angle) - y * Math.Sin(angle), 3),
                        Math.Round(2345602.875 + g / 4 * 10 + x * Math.Sin(angle) + y * Math.Cos(angle), 3), -1.25, -19.325);
                });
            }).ToArray();
        }

        // The plan's title stands under it, as every other drawing's does, and strikes neither the plan nor the table.
        // A table's rows from the top down, each read left to right with the place of every text.
        private static (double X, string Text)[][] Rows(mbi.platform.drawing.Sheet page) =>
            page.Find(RebarXSheet2.PaperId).Scene.Layers.Where(l => l.Id.StartsWith("layout.table."))
                .SelectMany(l => l.Primitives.OfType<Label>().GroupBy(t => Math.Round(t.Anchor.Y, 3)).OrderByDescending(g => g.Key))
                .Select(g => g.OrderBy(t => t.Anchor.X).Select(t => (Math.Round(t.Anchor.X, 3), t.Text)).ToArray()).ToArray();

        /// <summary>Every value of the setting-out table stands under its own heading.</summary>
        [Fact]
        public void ValuesUnderTheirHeadings()
        {
            var rows = Rows(Project(SheetSize.A1, Sheet.Row("A", "P1", 310000.125, 2530000.875, -1, -19)).LayoutSheet(1));
            Assert.Equal(2, rows.Length);
            Assert.Equal(new[] { "PILE", "TYPE", "EASTING (m)", "NORTHING (m)", "CUT-OFF (m)", "TOE (m)", "DIA. (mm)" }, rows[0].Select(c => c.Text));
            Assert.Equal(new[] { "A", "P1", "310000.125", "2530000.875", "\u22121.000", "\u221219.000", "1200" }, rows[1].Select(c => c.Text));
            Assert.Equal(rows[0].Select(c => c.X), rows[1].Select(c => c.X));
        }

        /// <summary>The heading on each sheet counts the piles that its table holds, from 1, and names the next sheet.</summary>
        [Fact]
        public void HeadingCountsItsPiles()
        {
            const int count = 420;
            var site = Project(SheetSize.A1, Enumerable.Range(0, count).Select(i => Sheet.Row("N" + (i + 1), "P1", 4 * (i % 30), 4 * (i / 30))).ToArray());
            int last = site.LayoutPages.Count(), next = 1;
            Assert.True(last > 1);
            foreach (int number in site.LayoutPages)
            {
                var page = site.LayoutSheet(number);
                var names = Rows(page).Select(r => r[0].Text).Where(t => t != "PILE").ToArray();
                Assert.NotEmpty(names);
                Assert.Equal(Enumerable.Range(next, names.Length).Select(i => "N" + i), names);
                string heading = "PILE COORDINATES   /   " + next + " TO " + (next + names.Length - 1) + " OF 420" +
                    (number < last ? "   /   CONTINUED ON SHEET " + (number + 1) : "");
                Assert.Equal(heading, Assert.Single(page.Find(RebarXSheet2.PaperId).Scene.Layers.Single(l => l.Id == "layout.title")
                    .Primitives.OfType<Label>(), l => l.Text.StartsWith("PILE COORDINATES")).Text);
                next += names.Length;
            }
            Assert.Equal(count + 1, next);
        }

        private static void CheckTitle(mbi.platform.drawing.Sheet page, string table = null)
        {
            var view = page.Find("layout");
            var paper = page.Find(RebarXSheet2.PaperId);
            var font = SheetFont.Read(out _);
            var words = paper.Scene.Layers.Single(l => l.Id == "layout.title").Primitives.OfType<Label>().ToList();
            Assert.Equal("PILE LAYOUT PLAN   SCALE 1:" + view.Transform.Ratio, Assert.Single(words, l => l.Size == RebarXSheet2.TitleMm).Text);
            Assert.Equal(table == null, paper.Scene.Layers.Any(l => l.Id.StartsWith("layout.table.")));
            if (table != null) Assert.Contains(words, l => l.Text == table);
            double floor = view.Scene.Layers.SelectMany(l => l.Primitives).Min(p => p is Label l ? FontMeasure.OnPaper(l, view.Transform, font).MinY
                : view.Transform.ToPaper(new Point2(p.Bounds.MinX, p.Bounds.MinY)).Y);
            foreach (var word in words.OrderByDescending(l => l.Anchor.Y))
            {
                var box = FontMeasure.OnPaper(word, paper.Transform, font);
                Assert.InRange(box.MaxY, 0, floor - 0.5);
                // The frame is 10 mm in, and the sheet's contents keep 16 mm from it.
                Assert.InRange(box.MinY, 26, SheetSize.A1.Height);
                floor = box.MinY;
            }
            Assert.All(paper.Scene.Layers.Where(l => l.Id.StartsWith("layout.table.")), t => Assert.InRange(t.Bounds.MaxY, 0, floor - 1));
        }

        private static void CheckPage(mbi.platform.drawing.Sheet page)
        {
            var paper = page.Find(RebarXSheet2.PaperId);
            var font = SheetFont.Read(out _);
            var layers = paper.Scene.Layers;
            var marks = layers.Single(l => l.Id == "sheet.grid").Primitives.OfType<Polyline>()
                .Where(p => p.Bounds.Width > SheetFrame.DefaultMarginMm || p.Bounds.Height > SheetFrame.DefaultMarginMm)
                .Select(p => p.Bounds.Inflate(5.25, 5.25)).ToArray();
            Assert.Equal(4, marks.Length);
            foreach (var item in layers.Where(l => l.Id.StartsWith("layout.")).SelectMany(l => l.Primitives))
            {
                var box = item is Label text ? FontMeasure.OnPaper(text, paper.Transform, font) : item.Bounds;
                Assert.DoesNotContain(marks, m => m.Intersects(box));
            }
            foreach (var v in page.Viewports.Where(v => v.Id == "layout"))
                Assert.DoesNotContain(marks, m => m.Intersects(v.Paper));
            if (page.Find("layout") != null && layers.Any(l => l.Id.StartsWith("layout.table."))) CheckTitle(page);
            var key = layers.Single(l => l.Id == "block.keyplan").Primitives;
            Assert.Single(layers.SelectMany(l => l.Primitives).OfType<Symbol>(), s => s.Kind == SymbolKind.NorthArrow);
            Assert.Contains(key.OfType<Label>(), l => l.Text == "TOTAL");
            Assert.Equal(3, key.OfType<Label>().Select(l => l.Anchor.X).Distinct().Count());
        }

        /// <summary>Every placed pile has a true circle, one plan label and one table entry.</summary>
        [Theory]
        [InlineData(24, 6)]
        [InlineData(24, 6, true)]
        [InlineData(300, 25, true)]
        [InlineData(60, 0, true)]
        public void PlanAndTable(int count, int across, bool spacing = false)
        {
            var piles = count == 60 ? Groups() : Enumerable.Range(0, count).Select(i => Sheet.Row(
                "P" + (i + 1).ToString("000"), i % 3 == 0 ? "B" : "A",
                456702.125 + (count == 300 ? 4.5 : 5) * (i % across), 2345602.875 + 5 * (i / across), -1.25, -19.325)).ToArray();
            var settings = Example.ExampleDrawingSettings();
            int grid = RebarXTables.CoreColumns(PileTables.Settings).ToList().IndexOf(PileTables.CoordinateGrid);
            var columns = RebarXTables.CoreColumns(PileTables.Settings).ToList();
            Array.Resize(ref settings, columns.Count);
            settings[columns.IndexOf(RebarXTables.ProjectName)] = "FICTIONAL PROJECT / SAMPLE QUAY";
            settings[columns.IndexOf(RebarXTables.DrawnBy)] = "XX";
            settings[columns.IndexOf(RebarXTables.CheckedBy)] = "YY";
            settings[columns.IndexOf(RebarXTables.ApprovedBy)] = "ZZ";
            settings[grid] = CoordinateGrids.Name(CoordinateGrid.Wgs84UtmZone38N);
            var input = PileInput.Read(Example.Workbook(Example.Settings(settings), Sheet.Read(RebarXTables.Piles, piles),
                Sheet.Read(RebarXTables.Parties, Sheet.Row("Owner", "FICTIONAL QUAY OWNER"),
                    Sheet.Row("Owner's consultant", "FICTIONAL DESIGN CONSULTANTS"), Sheet.Row("Contractor", "FICTIONAL PILING WORKS")),
                Sheet.Read(RebarXTables.Revisions, Sheet.Row("A", "2026-01-01", "SAMPLE FOR REVIEW", "XX", "YY", "ZZ")),
                Sheet.Read(RebarXTables.PileTypes, Sheet.Row("C", 900, 75, 18000), Sheet.Row("A", 1000, 75, 18000), Sheet.Row("B", 1200, 75, 18000))));
            var layout = PileLayout.Fit(input, SheetSize.A1, "test", spacing);
            var pages = Enumerable.Range(1, layout.Count).Select(n => layout.Draw(n, layout.Count)).ToArray();
            Assert.All(pages, CheckPage);
            foreach (var page in pages)
            {
                var paper = page.Find("paper");
                var labels = paper.Scene.Layers.Single(l => l.Id == "block.keyplan").Primitives.OfType<Label>().ToArray();
                var boxesInKey = labels.Select(l => FontMeasure.OnPaper(l, paper.Transform, SheetFont.Read(out _))).ToArray();
                for (int i = 0; i < labels.Length; i++) Assert.DoesNotContain(boxesInKey.Skip(i + 1), boxesInKey[i].Intersects);
                Assert.Equal(piles.GroupBy(p => p[1]).OrderBy(g => g.Key).Select(g => g.Count() + " PILES").Concat(new[] { count + " PILES" }),
                    labels.Where(l => l.Text.EndsWith(" PILES")).Select(l => l.Text));
            }
            var plan = pages[0].Find("layout").Scene;
            Assert.Equal(new Point2(456702.125, 2345602.875), plan.LocalOrigin);
            var parts = plan.Layers.SelectMany(l => l.Primitives).ToArray();
            Assert.Equal(count == 300 ? 11 : spacing && count == 24 ? 8 : 0, parts.OfType<Label>().Count(l => l.Text == "5000"));
            if (count == 300) Assert.Equal(24, parts.OfType<Label>().Count(l => l.Text == "4500"));
            if (count == 60) Assert.DoesNotContain(parts.OfType<Label>(), l => l.Text == "3600");
            if (count == 300) Assert.DoesNotContain(parts.OfType<Polyline>(), p => Math.Abs(p.Bounds.Width - 0.64) < 1e-6);
            Assert.Equal(count, parts.OfType<Arc>().Count());
            Assert.Equal(0.6, parts.OfType<Arc>().First().Radius);
            var names = piles.Select(p => (string)p[0]).ToArray();
            Assert.Equal(names, parts.OfType<Label>().Select(l => l.Text).Where(names.Contains));
            var words = pages.SelectMany(p => p.Find(RebarXSheet2.PaperId).Scene.Layers)
                .SelectMany(l => l.Primitives).OfType<Label>().Select(l => l.Text).ToArray();
            Assert.Equal(names, words.Where(names.Contains));
            Assert.Contains("456702.125", words);
            Assert.Contains("2345602.875", words);
            Assert.Contains("PILE LAYOUT PLAN", words);
            Assert.Equal(count == 300 ? 2 : 1, pages.Length);
            foreach (string head in new[] { "EASTING (m)", "NORTHING (m)", "CUT-OFF (m)", "TOE (m)", "DIA. (mm)" })
                Assert.Contains(head, words);
            var view = pages[0].Find("layout");
            var boxes = parts.OfType<Label>().Where(l => names.Contains(l.Text))
                .Select(l => FontMeasure.OnPaper(l, view.Transform, SheetFont.Read(out _))).ToArray();
            foreach (var circle in parts.OfType<Arc>())
            {
                var crosses = parts.OfType<Polyline>().Where(l =>
                    Math.Abs(l.Bounds.Centre.X - circle.Centre.X) < 1e-8 && Math.Abs(l.Bounds.Centre.Y - circle.Centre.Y) < 1e-8 &&
                    (l.Bounds.Width == 0 || l.Bounds.Height == 0) && l.Bounds.Width + l.Bounds.Height > 2 * circle.Radius).ToArray();
                Assert.Equal(2, crosses.Length);
                double half = crosses.Max(l => l.Bounds.Width) * view.Transform.Scale / 2;
                var occupied = Bounds.Of(view.Transform.ToPaper(circle.Centre)).Inflate(half, half);
                Assert.DoesNotContain(boxes, occupied.Intersects);
            }
            for (int j = 0; j < boxes.Length; j++) Assert.DoesNotContain(boxes.Skip(j + 1), boxes[j].Intersects);
            for (int i = 0; i < pages.Length; i++)
            {
                var pdf = SheetPdf.Write(pages[i], SheetFont.Read(out _));
                if (Environment.GetEnvironmentVariable("LAYOUT_PROOFS") is string folder)
                    File.WriteAllBytes(Path.Combine(folder, spacing && count == 24 ? "layout-24-spacing.pdf" : $"layout-{count}-{i + 1}.pdf"), pdf);
            }
        }
    }
}
