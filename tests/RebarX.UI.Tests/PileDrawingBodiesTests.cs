using System;
using System.IO;
using mbi.platform.projects;
using mbi.project.file;
using mbi.window.core;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.rebarx.core;
using mbi.rebarx.pages;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using mbi.window.pages;
using Xunit;

namespace RebarX.UI.Tests
{
    public class PileDrawingBodiesTests
    {
        [Fact]
        public async System.Threading.Tasks.Task The_second_spiral_is_marked_in_the_elevation()
        {
            var sheets = Sheets((await Drawing.SheetTextFitTests.Book(5)).Tables.Values.ToArray());
            var row = sheets.Read.Snapshot.Tables[PileTables.Spiral].Rows[1];
            var cell = new PageSelection(PileTables.Spiral, row.Key, row.SheetRow, "Pitch");
            var body = RebarXTabs.Drawing(sheets, "P1", _ => { }, cage: cell);
            var part = body.MainPart;
            var shapes = part.Scene.Layers.SelectMany(l => l.Primitives).Where(p => body.Marked.Contains(p.Entity));
            Assert.NotEmpty(shapes);
            Assert.Equal(TableEntities.Row(PileTables.Spiral, row.Key), body.Picked(shapes.First().Entity).Entity);
            Assert.Contains(body.Shown.Parts.Where(p => p.GroupTitle == "Sections").SelectMany(p => p.Scene.Layers).SelectMany(l => l.Primitives),
                p => body.Marked.Contains(p.Entity));
        }

        [Fact]
        public void A_zone_above_the_first_turn_marks_nothing()
        {
            var sheets = Sheets(Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, 12000, 4)),
                Sheet.Read(RebarXTables.SpiralZones, Sheet.Row("P1", 1, 60, 10, 50), Sheet.Row("P1", 2, 11940, 10, 150)));
            var rows = sheets.Read.Snapshot.Tables[PileTables.Spiral].Rows;
            DrawingBody At(int index) => RebarXTabs.Drawing(sheets, "P1", _ => { },
                cage: new PageSelection(PileTables.Spiral, rows[index].Key, rows[index].SheetRow));
            Assert.Empty(At(0).Marked);
            Assert.NotEmpty(At(1).Marked);
        }

        [Fact]
        public void The_plan_and_drawing_follow_rows_until_a_manual_choice_of_the_same_type()
        {
            var services = new NoHost();
            var product = new RebarXPaged(services, SheetFontFile.Read, new RebarXExport(null, services));
            using var projects = new Projects(new[] { product.Product }, new ProjectFiles(), TextHasher.Instance,
                services, services, () => DateTimeOffset.Now, TimeSpan.Zero);
            string root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
            string path = Path.Combine(root, "12-three-types.xlsx");
            try
            {
                using (var from = GetType().Assembly.GetManifestResourceStream("Cases/12-three-types.xlsx"))
                using (var to = File.Create(path)) from.CopyTo(to);
                var project = projects.OpenAsync(path).Result.Project;
                using var pages = product.CreatePages(project, project.Work);
                var piles = project.Edits.Current.Tables[PileTables.Piles];
                var edit = new EditBatch("Five piles");
                var names = new[] { "A-01", "A-02", "A-03", "B-01", "B-02" };
                var types = new[] { "P1", "P1", "P2", "P2", "P3" };
                for (int i = 0; i < names.Length; i++)
                {
                    var row = new RowRef(piles.Rows[i].Key, piles.Rows[i].SheetRow);
                    edit.Set(PileTables.Piles, row, piles.Headers[0], CellValue.FromText(names[i]));
                    edit.Set(PileTables.Piles, row, RebarXTables.HeaderOf(PileTables.Piles, PileTables.Type), CellValue.FromText(types[i]));
                }
                Assert.Equal(EditStatus.Written, project.Edits.Submit(edit).Status);
                piles = project.Edits.Current.Tables[PileTables.Piles];
                var channel = pages.Content.Page("piles").Selection;
                DrawingBody Body() => (DrawingBody)pages.Body("rebarx.drawing");
                var scene = Body().Shown.Parts[0].Scene;
                void Select(int index, string expected)
                {
                    var row = piles.Rows[index];
                    channel.Select(new PageSelection(PileTables.Piles, row.Key, row.SheetRow), SelectionSource.Page);
                    var plan = Body();
                    Assert.Equal(TableEntities.Row(PileTables.Piles, row.Key), Assert.Single(plan.Marked));
                    Assert.Same(scene, plan.Shown.Parts[0].Scene);
                    Assert.Equal(expected, Body().Choice.Chosen);
                }
                Select(0, "P1");
                Select(2, "P2");
                Body().Choice.Choose("P3");
                Select(3, "P3");
                Select(0, "P1");
                channel.Select(null, SelectionSource.Page);
                Assert.Empty(Body().Marked);
            }
            finally { Directory.Delete(root, true); }
        }
        private sealed class Dialogs : IDialogs
        {
            public Func<string, string> Answer;
            public int Calls;
            public string ChooseFolder(string title) => null;
            public string SaveFile(string title, string fileName, string filter)
            {
                Calls++;
                return Answer(fileName);
            }
            public void Error(string title, string message) => throw new InvalidOperationException(message);
            public void Inform(string title, string message) => throw new NotSupportedException();
            public void Warn(string title, string message) => throw new NotSupportedException();
            public void Success(string title, string message) => throw new NotSupportedException();
            public bool Confirm(string title, string message, string label) => throw new NotSupportedException();
            public bool Confirm(string title, string message, string label, ButtonEmphasis emphasis) => throw new NotSupportedException();
        }

        [Theory]
        [InlineData("pdf")]
        [InlineData("cad")]
        [InlineData("cancel")]
        [InlineData("close")]
        public void Export_from_drawing_uses_the_existing_writer(string choice)
        {
            var services = new NoHost();
            var dialogs = new Dialogs();
            var writer = new RebarXExport(dialogs, services);
            var product = new RebarXPaged(services, SheetFontFile.Read, writer);
            using var projects = new Projects(new[] { product.Product }, new ProjectFiles(), TextHasher.Instance,
                services, services, () => DateTimeOffset.Now, TimeSpan.Zero);
            string root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
            try
            {
                string path = Path.Combine(root, "01-simple-pile.xlsx");
                using (var from = GetType().Assembly.GetManifestResourceStream("Cases/01-simple-pile.xlsx"))
                using (var to = File.Create(path)) from.CopyTo(to);
                var project = projects.OpenAsync(path).Result.Project;
                using var pages = (RebarXProductPages)product.CreatePages(project, project.Work);
                pages.Body("drawing");
                var pdf = pages.Content.Page("drawing").Export;
                Assert.NotNull(pdf);
                var action = pdf.Alternatives.Single(a => a.Id == (choice == "cad" ? "rebarx.export-cad" : "rebarx.export-pdf"));
                var slot = new ButtonSlot(ButtonScope.PerProduct, action.Id, "file", action.Action);
                var actual = Directory.CreateDirectory(Path.Combine(root, "actual")).FullName;
                dialogs.Answer = name =>
                {
                    Assert.Equal(1, dialogs.Calls);
                    Assert.False(slot.Press());
                    if (choice == "close") pages.Dispose();
                    return choice == "cancel" ? null : Path.Combine(actual, name);
                };
                Assert.True(slot.Press());
                Assert.Equal(1, dialogs.Calls);
                if (choice == "cancel" || choice == "close")
                {
                    Assert.Empty(Directory.GetFiles(actual));
                    Assert.DoesNotContain(pages.Content.StatusItems, item => item.Id == "rebarx.saved");
                    return;
                }
                var saved = Assert.Single(pages.Content.StatusItems, item => item.Id == "rebarx.saved").Text;
                if (choice == "cad")
                {
                    var drawings = Directory.GetFiles(actual, "*.dwg");
                    Assert.NotEmpty(drawings);
                    Assert.All(drawings, file => Assert.True(File.Exists(Path.ChangeExtension(file, ".dxf"))));
                    return;
                }
                string expected = Directory.CreateDirectory(Path.Combine(root, "expected")).FullName;
                dialogs.Answer = name => Path.Combine(expected, name);
                Assert.Equal(writer.Run(false, pages.Sheets, "P1", project.Name, () => true), saved);
                var files = Directory.GetFiles(expected);
                Assert.NotEmpty(files);
                Assert.Equal(files.Length, Directory.GetFiles(actual).Length);
                foreach (var file in files)
                    Assert.Equal(File.ReadAllBytes(file), File.ReadAllBytes(Path.Combine(actual, Path.GetFileName(file))));
            }
            finally { Directory.Delete(root, true); }
        }

        internal static RebarXSheets Sheets(params TableSnapshot[] tables)
        {
            var book = Example.Workbook(tables);
            return RebarXSheets.Of(RebarXRead.Of(RebarXTables.All.ToDictionary(s => s,
                s => ReadResult.Of(book.Tables[s.TableId])), TextHasher.Instance));
        }

        [Fact]
        public async System.Threading.Tasks.Task The_page_uses_the_export_sheets_and_their_refusal_reasons()
        {
            SheetFont.From(SheetFontFile.Read);
            for (int number = 1; number <= 27; number++)
            {
                var book = await Drawing.SheetTextFitTests.Book(number);
                var sheets = Sheets(book.Tables.Values.ToArray());
                foreach (var type in sheets.Drawings.Types)
                {
                    string mark = type.Mark;
                    var body = _bodies.Sheets(sheets, mark, null, _ => { }, _ => { });
                    Assert.Equal(sheets.ElevationView(mark), body.Shown.Title);
                    Assert.Same(sheets.SheetOf(mark, out string why), body.Shown.Sheet);
                    Assert.Equal(why, body.Shown.WhyNone);
                    if (sheets.ScheduleSheetView(mark) != null)
                    {
                        var schedule = body.Views.Single(v => v.Id == "Schedule");
                        Assert.Equal(sheets.ScheduleSheetView(mark), schedule.Title);
                        Assert.Same(sheets.ScheduleSheetOf(mark, out why), schedule.Sheet);
                        Assert.Equal(why, schedule.WhyNone);
                    }
                    if (sheets.NeedsSectionsSheet(mark))
                    {
                        var sections = body.Views.Single(v => v.Title == sheets.SectionsView(mark));
                        Assert.Same(sheets.SectionsSheetOf(mark, out why), sections.Sheet);
                        Assert.Equal(why, sections.WhyNone);
                    }
                    if (sheets.NeedsListsSheet(mark))
                    {
                        var lists = body.Views.Single(v => v.Title == sheets.ListsSheetView(mark));
                        Assert.Same(sheets.ListsSheetOf(mark, out why), lists.Sheet);
                        Assert.Equal(why, lists.WhyNone);
                    }
                    using var files = new SheetFiles();
                    var export = new RebarXExport(files, null);
                    if (export.Can(sheets, mark))
                    {
                        Assert.NotNull(export.Run(false, sheets, mark, "Example", () => true));
                        Assert.Equal(files.Titles(), body.Views.Select(v => v.Title));
                    }
                    else Assert.Contains(body.Views, v => v.WhyNone == export.WhyNot(sheets, mark));
                }
            }
        }

        // Only the numbered drawing PDFs are views. The separate A4 schedule and warnings are reports.
        private sealed class SheetFiles : IDialogs, IDisposable
        {
            private readonly string _folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;

            public string ChooseFolder(string title) => null;
            public string SaveFile(string title, string fileName, string filter) => Path.Combine(_folder, "Example - " + fileName.Substring(fileName.LastIndexOf("Sheet ", StringComparison.Ordinal)));
            public string[] Titles() => Directory.GetFiles(_folder, "Example - Sheet *.pdf")
                .Select(path => Path.GetFileNameWithoutExtension(path).Substring("Example - ".Length))
                .OrderBy(title => int.Parse(title.Substring("Sheet ".Length))).ToArray();
            public void Dispose() => Directory.Delete(_folder, true);
            public void Error(string title, string message) => throw new InvalidOperationException(message);
            public void Inform(string title, string message) => throw new InvalidOperationException(message);
            public void Warn(string title, string message) => throw new InvalidOperationException(message);
            public void Success(string title, string message) => throw new InvalidOperationException(message);
            public bool Confirm(string title, string message, string confirmLabel) => throw new InvalidOperationException(message);
            public bool Confirm(string title, string message, string confirmLabel, ButtonEmphasis emphasis) => throw new InvalidOperationException(message);
        }

        [Fact]
        public void Schedule_follows_the_type_until_it_has_no_cage()
        {
            var simple = Sheets();
            var trial = Sheets(ExportTests.CaseTables(true, false));
            var body = _bodies.Sheets(simple, "P1", "Schedule", _ => { }, _ => { });
            Assert.Equal("Sheet 2", body.Shown.Title);
            body = _bodies.Sheets(trial, "P1", body.Shown.Id, _ => { }, _ => { });
            Assert.Equal("Sheet 4", body.Shown.Title);
            Assert.Same(trial.ScheduleSheetOf("P1", out _), body.Shown.Sheet);
            var empty = Sheets(Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P2", 1200, 75, 18000, 4)));
            body = _bodies.Sheets(empty, "P2", body.Shown.Id, _ => { }, _ => { });
            Assert.Equal("Elevation sheet", Assert.Single(body.Views).Title);
            Assert.NotNull(body.Shown.WhyNone);
        }

        [Theory]
        [InlineData(false, "P1 has 1 error. The export adds a page that lists it.")]
        [InlineData(true, "P1 has 2 errors. The export adds a page that lists them.")]
        public void Export_counts_errors_on_piles(bool two, string words)
        {
            var piles = Example.Rows()[PileTables.Piles];
            piles[0][0] = piles[1][0];
            if (two) piles[2][0] = piles[3][0];
            var sheets = Sheets(Sheet.Read(RebarXTables.Piles, piles));
            var body = _bodies.Sheets(sheets, "P1", null, _ => { }, _ => { });
            Assert.True(RebarXExport.CanExport(sheets, "P1"));
            Assert.Equal(words, Assert.Single(body.Notes).Text);
        }

        [Fact]
        public void Rounded_pitch_links_to_checks()
        {
            var sheets = Sheets(Sheet.Read(RebarXTables.SpiralZones, Sheet.Row("P1", 1, 18000, 12, 148)));
            var body = _bodies.Sheets(sheets, "P1", "Elevation", _ => { }, _ => { });
            var note = Assert.Single(body.Notes);
            Assert.Equal("P1 has 1 warning. The export adds a page that lists it.", note.Text);
            Assert.Equal(TableEntities.Cell(PileTables.Types, "P1", "Checks"), note.GoTo().Entity);
        }

        [Fact]
        public void The_sheets_own_warnings_are_counted_and_told_with_no_press()
        {
            // At the default 170 mm this pile's details get a larger scale and no warning.
            var settings = Example.ExampleDrawingSettings();
            var columns = RebarXTables.CoreColumns(PileTables.Settings).ToList();
            Array.Resize(ref settings, columns.Count);
            settings[columns.IndexOf(RebarXTables.TitleColumnWidth)] = "150";
            var sheets = Sheets(RebarXSheetsTests.SmallerDetails().Append(Example.Settings(settings)).ToArray());
            var notes = _bodies.Sheets(sheets, "P1", null, _ => { }, _ => { }).Notes;
            Assert.Equal("P1 has 5 warnings. The export adds a page that lists them.", notes.First().Text);
            Assert.NotNull(notes.First().GoTo);
            Assert.Equal(2, notes.Count);
            Assert.StartsWith(Assert.Single(sheets.ScaleWarnings).Value, notes.Last().Text);
            Assert.Null(notes.Last().GoTo);
        }

        /// <summary>The web window follows the lists view between types and falls back to the elevation sheet.</summary>
        [Fact]
        public void ListsViewFollowsTheAvailableSheets()
        {
            var simple = Sheets(ExportTests.CaseTables(false, true));
            var trial = Sheets(ExportTests.CaseTables(true, true));
            var body = _bodies.Sheets(simple, "P1", null, _ => { }, _ => { });
            Assert.Equal(new[] { "Sheet 1", "Sheet 2", "Sheet 3" }, body.Views.Select(v => v.Title));
            Assert.Contains(body.Notes, n => n.Text.Contains(simple.ListWarnings["P1"].Detail) && n.GoTo == null);
            Assert.Equal("P1 has 1 warning. The export adds a page that lists it.", body.Notes.First().Text);
            Assert.Null(body.Notes.First().GoTo); // The sheet's own warning is in no cell of Pile types' Checks.
            Assert.Equal(3, simple.Made);
            string simpleViewId = body.Views.Last().Id;
            body = _bodies.Sheets(simple, "P1", simpleViewId, _ => { }, _ => { });
            Assert.Same(simple.ListsSheetOf("P1", out _), body.Shown.Sheet);
            body = _bodies.Sheets(trial, "P1", body.Shown.Id, _ => { }, _ => { });
            Assert.Equal(new[] { "Sheet 1", "Sheet 2", "Sheet 3", "Sheet 4", "Sheet 5" }, body.Views.Select(v => v.Title));
            Assert.Equal("Sheet 5", body.Shown.Title);
            Assert.Equal(simpleViewId, body.Shown.Id);
            Assert.Same(trial.ListsSheetOf("P1", out _), body.Shown.Sheet);
            body = _bodies.Sheets(Sheets(ExportTests.CaseTables(true, false)), "P1", body.Shown.Id, _ => { }, _ => { });
            Assert.Equal(new[] { "Sheet 1", "Sheet 2", "Sheet 3", "Sheet 4" }, body.Views.Select(v => v.Title));
            Assert.Equal("Sheet 1", body.Shown.Title);
        }

        [Fact]
        public void The_pane_makes_no_sheets()
        {
            var sheets = Sheets();
            DrawingBody Body() => RebarXTabs.Drawing(sheets, "gone", _ => { });
            var body = Body();
            Assert.Equal("Pile type", body.Choice.Label);
            Assert.Equal("P1", Assert.Single(body.Choice.Items).Text);
            Assert.Equal("P1", body.Choice.Chosen);
            Assert.Equal("Elevation and sections", Assert.Single(body.Views).Title);
            Assert.Null(body.Picked(new EntityRef(PileEntities.Bar, "unknown")));
            var parts = body.Shown.Parts;
            Assert.Equal(4 + PileSections.CutsOf(sheets.Schedule.Types.Single()).Count, parts.Count);
            Assert.Equal("Elevation, P1", parts[1].Caption);
            Assert.Same(body.MainPart, parts[1]);
            Assert.All(parts.Take(2), p => Assert.False(p.SecondColumn));
            Assert.All(parts.Skip(2), p => Assert.True(p.SecondColumn));
            Assert.NotNull(parts.Last().Viewport);
            Assert.Equal(480, parts[1].Height);
            Assert.Same(parts[1].Scene, Body().Shown.Parts[1].Scene);
            var sections = sheets.Drawings.Types.Single().Sections;
            for (int i = 0; i < sections.Count; i++)
            {
                Assert.Equal(240, parts[i + 2].Height);
                Assert.Equal(RebarXDrawingTab.SectionCaption(sections[i], "P1"), parts[i + 2].Caption);
                Assert.Same(sections[i].Scene, parts[i + 2].Scene);
            }
            Assert.Null(body.Show);
            Assert.Equal(0, sheets.Made);
        }

        [Fact]
        public void A_fourth_cut_adds_the_sections_sheet()
        {
            var sheets = Sheets(Sheet.Read(RebarXTables.SpiralZones,
                Sheet.Row("P1", 1, 3000, 12, 100), Sheet.Row("P1", 2, 12000, 12, 150), Sheet.Row("P1", 3, 3000, 12, 100)));
            var body = _bodies.Sheets(sheets, "P1", null, _ => { }, _ => { });
            Assert.Equal(3, sheets.Made);
            Assert.Same(sheets.SheetOf("P1", out _), body.Shown.Sheet);
            Assert.Equal(3, body.Views.Count);
            Assert.True(body.Views[1].IsMade);
            body = _bodies.Sheets(sheets, "P1", body.Views[1].Id, _ => { }, _ => { });
            Assert.All(body.Views, v => Assert.True(v.IsMade));
            Assert.Equal("Sheet 2", body.Shown.Title);
            Assert.NotNull(body.Shown.Sheet);
            Assert.Same(sheets.SectionsSheetOf("P1", out _), body.Shown.Sheet);

            // A type without that sheet keeps showing a sheet.
            body = _bodies.Sheets(Sheets(), "P1", body.Shown.Id, _ => { }, _ => { });
            Assert.Equal("Sheet 1", body.Shown.Title);
        }

        [Fact]
        public void A_cage_can_be_chosen_before_it_is_entered()
        {
            var sheets = Sheets(Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P2", 1200, 75, 18000, 4), Example.Rows()[PileTables.Types][0]));
            string mark = null;
            var body = RebarXTabs.Drawing(sheets, mark, m => mark = m);
            Assert.Equal("P1", body.Choice.Chosen);
            Assert.Empty(body.Notes);
            body.Choice.Choose("P2");
            var waiting = RebarXTabs.Drawing(sheets, mark, _ => { });
            Assert.Empty(waiting.Notes); // Said in the two places alone.
            Assert.Equal(Groups, waiting.Shown.Parts.Select(part => part.GroupTitle));
            Assert.NotNull(waiting.MainPart.Scene);
            Assert.Equal(new[] { "Cage not entered yet", "Cage not entered yet" }, waiting.Shown.Parts.Skip(2).Select(part => part.Words));
            body = _bodies.Sheets(sheets, mark, null, _ => { }, _ => { });
            Assert.Equal("P2", body.Choice.Chosen);
            Assert.Null(sheets.SheetOf("P2", out string why));
            Assert.Equal(why, body.Shown.WhyNone);
        }

        [Theory]
        [InlineData(PileLeftOutReason.Error, null, "Error. Issues says what to change.")]
        [InlineData(PileLeftOutReason.SizeMissing, null, "needs a valid Diameter, Cover and Cage length. Issues says what to change.")]
        [InlineData(PileLeftOutReason.BarsCollide, null, "its bars run into each other. Issues says what to change.")]
        [InlineData(PileLeftOutReason.Proportion, null, "Proportion.")]
        [InlineData(PileLeftOutReason.Proportion, "its Cage length, 0.03 mm, is too short to draw. Lengths are in mm",
            "its Cage length, 0.03 mm, is too short to draw. Lengths are in mm.")]
        public void Drawing_page_reasons(PileLeftOutReason reason, string shortCage, string words)
        {
            var type = new PileLeftOut("P1", reason, 0.03, shortCage);
            Assert.Equal("P1 isn't drawn: " + words, PileDrawingBodies.PageReason(type));
        }

        [Theory]
        [InlineData(PileLeftOutReason.Error, "Error")]
        [InlineData(PileLeftOutReason.SizeMissing, "needs a valid Diameter, Cover and Cage length")]
        [InlineData(PileLeftOutReason.BarsCollide, "bars run into each other")]
        [InlineData(PileLeftOutReason.Proportion, "short cage")]
        public void Reasons_and_links_match_the_existing_tab(PileLeftOutReason reason, string why)
        {
            var type = new PileLeftOut("P3", reason, 1, "short cage");
            var note = PileDrawingBodies.NotDrawn(type, m => PagePlace.Of("issues." + m));
            Assert.Equal("Not drawn: P3 (" + why + ")", note.Text);
            if (reason == PileLeftOutReason.Proportion) Assert.Null(note.GoTo);
            else Assert.Equal("issues.P3", note.GoTo().PageOrTabId);
        }

        [Fact]
        public void The_drawing_shows_the_reason_it_was_not_made()
        {
            const string reason = "Spiral zones could not be read. Choose Recognize again.";
            var body = RebarXTabs.Drawing(null, null, null, whyNone: reason);
            Assert.Equal(reason, body.Shown.WhyNone);
        }

        [Fact]
        public void Nothing_drawn_keeps_the_reasons()
        {
            var sheets = Sheets(Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, null, 4)));
            var body = RebarXTabs.Drawing(sheets, null, _ => { });
            var cage = RebarXTabs.Drawing(sheets, "P1", _ => { }, cage: new PageSelection(PileTables.Spiral, null, 1));
            Assert.Empty(cage.Marked);
            Assert.Null(cage.Picked(default));
            Assert.Equal("P1", body.Choice.Chosen);
            Assert.Equal(Assert.Single(body.Notes).Text, body.MainPart.Words);
            Assert.Equal("Not drawn: P1 (needs a valid Diameter, Cover and Cage length)", Assert.Single(body.Notes).Text);
        }

        [Fact]
        public void An_omitted_choice_never_shows_another_elevation()
        {
            var sheets = Sheets(Sheet.Read(RebarXTables.PileTypes, Example.Rows()[PileTables.Types][0],
                Sheet.Row("P3", 1200, 75, null, 4)));
            var body = RebarXTabs.Drawing(sheets, "P3", _ => { });
            Assert.Equal(new[] { "P1", "P3" }, body.Choice.Items.Select(i => i.Text));
            Assert.Equal("P3", body.Choice.Chosen);
            Assert.NotNull(body.Choice.Items.Last().Error);
            Assert.Equal(Groups, body.Shown.Parts.Select(p => p.GroupTitle));
            Assert.NotNull(body.Shown.Parts[0].Scene);
            Assert.Equal(new[] { "Not drawn.", "Not drawn." }, body.Shown.Parts.Skip(2).Select(p => p.Words));
            Assert.Equal("Not drawn: P3 (needs a valid Diameter, Cover and Cage length)", body.MainPart.Words);
        }

        private static readonly string[] Groups = { "Plan", "Elevation", "Sections", "Head and toe" };

        [Fact]
        public void The_plan_stays_where_the_types_cannot_be_drawn()
        {
            var read = Sheets(Sheet.Read(RebarXTables.Piles, Sheet.Row("A", "P1", 0, 0), Sheet.Row("B", "P1", 5, 5))).Read;
            var body = RebarXTabs.Drawing(null, null, _ => { }, whyNone: "Parties could not be read.", onPiles: true, read: read);
            Assert.Equal(Groups, body.Shown.Parts.Select(p => p.GroupTitle));
            Assert.NotNull(body.Shown.Parts[0].Scene);
            Assert.All(body.Shown.Parts.Skip(1), p => Assert.Equal("Parties could not be read.", p.Words));
            Assert.Equal("piles", body.Picked(TableEntities.Row(PileTables.Piles, "B")).PageOrTabId);
        }

        private readonly PileDrawingBodies _bodies = new PileDrawingBodies();

        private DrawingBody Plan(params object[][] rows) => RebarXTabs.Drawing(Sheets(Sheet.Read(RebarXTables.Piles, rows)), null, _ => { }, bodies: _bodies);

        [Fact]
        public void One_note_per_reason_in_order_and_the_first_row_is_the_target()
        {
            var body = Plan(Sheet.Row("Z", "P1", 0, "abc"), Sheet.Row("A", "P1", 0), Sheet.Row("B", "P1", 1),
                            Sheet.Row(null, "P2", 2, 1e9));
            Assert.Equal(new[] {
                "Not on the plan: A, B (no Easting or Northing)",
                "Not on the plan: Z (Easting or Northing is not a number)",
                "Not on the plan: row 8 (Easting or Northing is over 100 000 000 m)"
            }, body.Notes.Select(n => n.Text));
            Assert.Equal("piles", body.Notes[0].GoTo().PageOrTabId);
            Assert.Equal(TableEntities.Row(PileTables.Piles, "A"), body.Notes[0].GoTo().Entity);
            Assert.Null(body.Notes[2].GoTo);   // No pile of it has a name to go to.

            body = Plan(Sheet.Row(null, "P1"), Sheet.Row("B", "P1"), Sheet.Row("C", "P1"));
            Assert.Equal("Not on the plan: row 5, B, C (no Easting or Northing)", Assert.Single(body.Notes).Text);
            Assert.Equal(TableEntities.Row(PileTables.Piles, "B"), body.Notes[0].GoTo().Entity);
        }

        [Fact]
        public void Empty_plans_distinguish_no_piles_from_missing_places()
        {
            Assert.Equal("No piles yet.", Plan().Shown.Parts[0].Words);
            var body = Plan(Enumerable.Range(7, 120).Select(i => Sheet.Row("P" + i, "P1")).ToArray());
            Assert.Equal("No pile has an Easting and a Northing yet.", body.Shown.Parts[0].Words);
            Assert.Equal("Not on the plan: P7, P8, P9 and 117 more (no Easting or Northing)", Assert.Single(body.Notes).Text);
        }

        [Fact]
        public void Only_the_four_plan_fields_change_the_scene()
        {
            Scene Draw(int cover, int level, double x, double y, string mark, string type, string version)
            {
                var input = PileInput.Read(Example.Workbook(
                    Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, cover, 18000, 4)),
                    Sheet.Read(RebarXTables.Piles, Sheet.Row(mark, type, x, y, level))));
                return _bodies.Plan(input, version, new System.Collections.Generic.List<BodyNote>()).Scene;
            }
            var first = Draw(75, 0, 1, 2, "A", "P1", "1");
            Assert.Same(first, Draw(80, 0, 1, 2, "A", "P1", "2"));
            Assert.Same(first, Draw(80, 1, 1, 2, "A", "P1", "3"));
            var east = Draw(80, 1, 3, 2, "A", "P1", "3");
            Assert.NotSame(first, east);
            var north = Draw(80, 1, 3, 4, "A", "P1", "3");
            Assert.NotSame(east, north);
            var name = Draw(80, 1, 3, 4, "B", "P1", "3");
            Assert.NotSame(north, name);
            Assert.NotSame(name, Draw(80, 1, 3, 4, "B", "P2", "3"));
        }

        [Fact]
        public void The_input_pages_keep_their_drawing_defaults()
        {
            Assert.Equal(new[] { "Drawing", "Properties", "Help", "Issues" }, RebarXTabs.All.Select(t => t.Title));
            Assert.Equal("rebarx.drawing", RebarXTabs.OpensWith("piles"));
            Assert.Equal("rebarx.drawing", RebarXTabs.OpensWith("pile-types"));
            Assert.Equal("rebarx.drawing", RebarXTabs.OpensWith("cage"));
            Assert.Null(RebarXTabs.OpensWith("pile-caps"));
            Assert.Null(RebarXTabs.OpensWith("settings"));
        }
    }
}
