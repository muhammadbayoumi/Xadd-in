using System;
using System.IO;
using mbi.platform.projects;
using mbi.project.file;
using mbi.window.core;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.editing;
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
            var body = RebarXTabs.Drawing(sheets, "P1", null, _ => { }, _ => { }, cage: cell);
            var part = body.Shown.Parts.First();
            var shapes = part.Scene.Layers.SelectMany(l => l.Primitives).Where(p => body.Marked.Contains(p.Entity));
            Assert.NotEmpty(shapes);
            Assert.Equal(TableEntities.Row(PileTables.Spiral, row.Key), body.Picked(shapes.First().Entity).Entity);
            Assert.Contains(body.Shown.Parts.Skip(1).SelectMany(p => p.Scene.Layers).SelectMany(l => l.Primitives),
                p => body.Marked.Contains(p.Entity));
        }

        [Fact]
        public void A_zone_above_the_first_turn_marks_nothing()
        {
            var sheets = Sheets(Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, 12000, 4)),
                Sheet.Read(RebarXTables.SpiralZones, Sheet.Row("P1", 1, 60, 10, 50), Sheet.Row("P1", 2, 11940, 10, 150)));
            var rows = sheets.Read.Snapshot.Tables[PileTables.Spiral].Rows;
            DrawingBody At(int index) => RebarXTabs.Drawing(sheets, "P1", null, _ => { }, _ => { },
                cage: new PageSelection(PileTables.Spiral, rows[index].Key, rows[index].SheetRow));
            Assert.Empty(At(0).Marked);
            Assert.NotEmpty(At(1).Marked);
        }

        [Fact]
        public void The_plan_and_drawing_follow_rows_until_a_manual_choice_of_the_same_type()
        {
            var services = new NoHost();
            var product = new RebarXPaged(services, SheetFontFile.Read);
            using var projects = new Projects(new[] { product.Product }, new ProjectFiles(), TextHasher.Instance,
                services, services, () => DateTimeOffset.Now, TimeSpan.Zero);
            string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".xlsx");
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
                DrawingBody Body(string tab) => (DrawingBody)pages.Body("rebarx." + tab);
                var scene = Body("plan").Shown.Parts.Single().Scene;
                void Select(int index, string expected)
                {
                    var row = piles.Rows[index];
                    channel.Select(new PageSelection(PileTables.Piles, row.Key, row.SheetRow), SelectionSource.Page);
                    var plan = Body("plan");
                    Assert.Equal(TableEntities.Row(PileTables.Piles, row.Key), Assert.Single(plan.Marked));
                    Assert.Same(scene, plan.Shown.Parts.Single().Scene);
                    Assert.Equal(expected, Body("drawing").Choice.Chosen);
                }
                Select(0, "P1");
                Select(2, "P2");
                Body("drawing").Choice.Choose("P3");
                Select(3, "P3");
                Select(0, "P1");
                channel.Select(null, SelectionSource.Page);
                Assert.Empty(Body("plan").Marked);
            }
            finally { File.Delete(path); }
        }
        private static RebarXSheets Sheets(params TableSnapshot[] tables)
        {
            var book = Example.Workbook(tables);
            return RebarXSheets.Of(RebarXRead.Of(RebarXTables.All.ToDictionary(s => s,
                s => ReadResult.Of(book.Tables[s.TableId])), TextHasher.Instance));
        }

        /// <summary>The selected schedule follows the type even when sections take its old number.</summary>
        [Fact]
        public async System.Threading.Tasks.Task ScheduleFollowsTheType()
        {
            var simple = Sheets((await Drawing.SheetTextFitTests.Book(1)).Tables.Values.ToArray());
            var trial = Sheets((await Drawing.SheetTextFitTests.Book(11)).Tables.Values.ToArray());
            var body = RebarXTabs.Drawing(simple, "P1", null, _ => { }, _ => { });
            Assert.Equal(new[] { "Elevation and sections", "Sheet 2", "Sheet 3" }, body.Views.Select(v => v.Title));
            body = RebarXTabs.Drawing(simple, "P1", body.Views.Last().Id, _ => { }, _ => { });
            Assert.Same(simple.ScheduleSheetOf("P1", out _), body.Shown.Sheet);
            body = RebarXTabs.Drawing(trial, "P1", body.Shown.Id, _ => { }, _ => { });
            Assert.Equal("Sheet 4", body.Shown.Title);
            Assert.Same(trial.ScheduleSheetOf("P1", out _), body.Shown.Sheet);

            // P2 has no cage yet, so no schedule: Sheet 2 says why.
            var noCage = Sheets(Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P2", 1200, 75, 18000, 4)));
            body = RebarXTabs.Drawing(noCage, "P2", body.Shown.Id, _ => { }, _ => { });
            Assert.Equal(new[] { "Elevation and sections", "Sheet 2" }, body.Views.Select(v => v.Title));
            Assert.Equal("Sheet 2", body.Shown.Title);
        }

        /// <summary>The web window follows the lists view between types and falls back to Sheet 2.</summary>
        [Fact]
        public void ListsViewFollowsTheAvailableSheets()
        {
            var simple = Sheets(ExportTests.CaseTables(false, true));
            var trial = Sheets(ExportTests.CaseTables(true, true));
            var body = RebarXTabs.Drawing(simple, "P1", "Sheet 4", _ => { }, _ => { });
            Assert.Equal(new[] { "Elevation and sections", "Sheet 2", "Sheet 3", "Sheet 4" }, body.Views.Select(v => v.Title));
            string simpleViewId = body.Shown.Id;
            Assert.Same(simple.ListsSheetOf("P1", out _), body.Shown.Sheet);
            body = RebarXTabs.Drawing(trial, "P1", body.Shown.Id, _ => { }, _ => { });
            Assert.Equal(new[] { "Elevation and sections", "Sheet 2", "Sheet 3", "Sheet 4", "Sheet 5" }, body.Views.Select(v => v.Title));
            Assert.Equal("Sheet 5", body.Shown.Title);
            Assert.Equal(simpleViewId, body.Shown.Id);
            Assert.Same(trial.ListsSheetOf("P1", out _), body.Shown.Sheet);
            body = RebarXTabs.Drawing(Sheets(ExportTests.CaseTables(true, false)), "P1", body.Shown.Id, _ => { }, _ => { });
            Assert.Equal(new[] { "Elevation and sections", "Sheet 2", "Sheet 3", "Sheet 4" }, body.Views.Select(v => v.Title));
            Assert.Equal("Sheet 2", body.Shown.Title);
        }

        [Fact]
        public void Only_the_chosen_view_is_made()
        {
            var sheets = Sheets();
            string view = null;
            DrawingBody Body() => RebarXTabs.Drawing(sheets, "gone", view, _ => { }, id => view = id);
            var body = Body();
            Assert.Equal("Pile type", body.Choice.Label);
            Assert.Equal("P1", Assert.Single(body.Choice.Items).Text);
            Assert.Equal("P1", body.Choice.Chosen);
            Assert.Equal(new[] { "Elevation and sections", "Sheet 2", "Sheet 3" }, body.Views.Select(v => v.Title));
            Assert.Null(body.Picked);
            Assert.False(body.Views[1].IsMade);
            var parts = body.Shown.Parts;
            Assert.Equal(1 + PileSections.CutsOf(sheets.Schedule.Types.Single()).Count, parts.Count);
            Assert.Equal("Elevation, P1", parts[0].Caption);
            Assert.Equal(480, parts[0].Height);
            Assert.Same(parts[0].Scene, Body().Shown.Parts[0].Scene);
            var sections = sheets.Drawings.Types.Single().Sections;
            for (int i = 0; i < sections.Count; i++)
            {
                Assert.Equal(240, parts[i + 1].Height);
                Assert.Equal(RebarXDrawingTab.SectionCaption(sections[i], "P1"), parts[i + 1].Caption);
                Assert.Same(sections[i].Scene, parts[i + 1].Scene);
            }
            body.Show(body.Views[1].Id);
            body = Body();
            Assert.False(body.Views[0].IsMade);
            Assert.NotNull(body.Shown.Sheet);
            Assert.Same(sheets.SheetOf("P1", out _), body.Shown.Sheet);
        }

        [Fact]
        public void A_fourth_cut_adds_the_sections_sheet()
        {
            var sheets = Sheets(Sheet.Read(RebarXTables.SpiralZones,
                Sheet.Row("P1", 1, 3000, 12, 100), Sheet.Row("P1", 2, 12000, 12, 150), Sheet.Row("P1", 3, 3000, 12, 100)));
            var body = RebarXTabs.Drawing(sheets, "P1", null, _ => { }, _ => { });
            Assert.Equal(4, body.Views.Count);
            Assert.False(body.Views[2].IsMade);
            body = RebarXTabs.Drawing(sheets, "P1", body.Views[2].Id, _ => { }, _ => { });
            Assert.Single(body.Views, v => v.IsMade);
            Assert.Equal(RebarXSheets.SectionsSheetView, body.Shown.Title);
            Assert.NotNull(body.Shown.Sheet);
            Assert.Same(sheets.SectionsSheetOf("P1", out _), body.Shown.Sheet);

            // A type without that sheet keeps showing a sheet.
            body = RebarXTabs.Drawing(Sheets(), "P1", body.Shown.Id, _ => { }, _ => { });
            Assert.Equal(RebarXSheets.SheetView, body.Shown.Title);
        }

        [Fact]
        public void A_cage_can_be_chosen_before_it_is_entered()
        {
            var sheets = Sheets(Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P2", 1200, 75, 18000, 4), Example.Rows()[PileTables.Types][0]));
            string mark = null;
            var body = RebarXTabs.Drawing(sheets, mark, null, m => mark = m, _ => { });
            Assert.Equal("P1", body.Choice.Chosen);
            body.Choice.Choose("P2");
            body = RebarXTabs.Drawing(sheets, mark, body.Views[1].Id, _ => { }, _ => { });
            Assert.Equal("P2", body.Choice.Chosen);
            Assert.Equal(RebarXResults.NoCageYet, Assert.Single(body.Notes).Text);
            Assert.Null(sheets.SheetOf("P2", out string why));
            Assert.Equal(why, body.Shown.WhyNone);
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
            var body = RebarXTabs.Drawing(null, null, null, null, null, whyNone: reason);
            Assert.Equal(reason, body.Shown.WhyNone);
        }

        [Fact]
        public void Nothing_drawn_keeps_the_reasons()
        {
            var sheets = Sheets(Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, null, 4)));
            var body = RebarXTabs.Drawing(sheets, null, null, _ => { }, _ => { });
            var cage = RebarXTabs.Drawing(sheets, "P1", null, _ => { }, _ => { }, cage: new PageSelection(PileTables.Spiral, null, 1));
            Assert.Empty(cage.Marked);
            Assert.Null(cage.Picked);
            Assert.Equal("P1", body.Choice.Chosen);
            Assert.Equal(Assert.Single(body.Notes).Text, Assert.Single(body.Views).WhyNone);
            Assert.Equal("Not drawn: P1 (needs a valid Diameter, Cover and Cage length)", Assert.Single(body.Notes).Text);
        }

        [Fact]
        public void An_omitted_choice_never_shows_another_elevation()
        {
            var sheets = Sheets(Sheet.Read(RebarXTables.PileTypes, Example.Rows()[PileTables.Types][0],
                Sheet.Row("P3", 1200, 75, null, 4)));
            var body = RebarXTabs.Drawing(sheets, "P3", null, _ => { }, _ => { });
            Assert.Equal(new[] { "P1", "P3" }, body.Choice.Items.Select(i => i.Text));
            Assert.Equal("P3", body.Choice.Chosen);
            Assert.NotNull(body.Choice.Items.Last().Error);
            Assert.Empty(body.Shown.Parts);
            Assert.Equal("Not drawn: P3 (needs a valid Diameter, Cover and Cage length)", body.Shown.WhyNone);
        }

        private readonly PileDrawingBodies _bodies = new PileDrawingBodies();

        private DrawingBody Plan(params object[][] rows) => RebarXTabs.Plan(_bodies,
            PileInput.Read(Example.Workbook(Sheet.Read(RebarXTables.Piles, rows))), "v");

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
            Assert.Equal("No piles yet.", Plan().Shown.WhyNone);
            var body = Plan(Enumerable.Range(7, 120).Select(i => Sheet.Row("P" + i, "P1")).ToArray());
            Assert.Equal("No pile has an Easting and a Northing yet.", body.Shown.WhyNone);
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
                return RebarXTabs.Plan(_bodies, input, version).Shown.Parts.Single().Scene;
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
        public void The_chosen_tab_overrides_the_page_default()
        {
            Assert.Equal(new[] { "Drawing", "Plan" }, RebarXTabs.All.Select(t => t.Title));
            Assert.Equal("rebarx.plan", RebarXTabs.OpensWith("piles"));
            Assert.Equal("rebarx.drawing", RebarXTabs.OpensWith("pile-types"));
            Assert.Equal("rebarx.drawing", RebarXTabs.OpensWith("cage"));
            Assert.Equal("rebarx.plan", RebarXTabs.OpensWith("cage", "rebarx.plan"));
            Assert.Equal("rebarx.drawing", RebarXTabs.OpensWith("piles", "rebarx.drawing"));
            Assert.Null(RebarXTabs.OpensWith("settings"));
        }
    }
}
