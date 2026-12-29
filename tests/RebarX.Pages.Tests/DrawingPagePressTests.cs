using System.Linq;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.window.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
using mbi.window.pages;
using Xunit;

namespace RebarX.Pages.Tests
{
    /// <summary>Where the presses on the page Drawing, and in the tabs beside it, lead, and what its lines say (#2508).</summary>
    public sealed partial class RebarXProductPagesTests
    {
        [Fact]
        public void A_plan_press_follows_the_pile_even_after_a_manual_choice()
        {
            Open("12-three-types");
            _pages.Opened("pile-types");
            var row = Piles.Rows.First(r => r["Type"].Text == "P2");
            _pages.Content.Page("piles").Selection.Select(new PageSelection("Piles", row.Key, row.SheetRow), SelectionSource.Page);
            Drawing.Choice.Choose("P1");
            var before = Drawing;
            Assert.Equal(before.MainPart.Group, before.FirstGroup);
            var pile = TableEntities.Row("Piles", row.Key);
            var place = before.Picked(pile);
            Assert.Equal(("piles", pile), (place.PageOrTabId, place.Entity));
            Assert.Equal("P2", Drawing.Choice.Chosen);
            Assert.Same(before.Shown.Parts.First().Scene, Drawing.Shown.Parts.First().Scene);
            Assert.NotSame(before.MainPart.Scene, Drawing.MainPart.Scene);
            Assert.NotSame(before.Shown.Parts.Last().Viewport, Drawing.Shown.Parts.Last().Viewport);
        }

        [Fact]
        public void Project_warnings_do_not_promise_a_page_when_export_is_off()
        {
            Open();
            _export.Disabled = true;
            Assert.Empty(Sheets.Notes);
        }

        [Theory]
        [InlineData(false, "P1 has 1 warning. The export adds a page that lists it.")]
        [InlineData(true, "P1 has 1 warning.")]
        public void Warning_follows_export(bool disabled, string words)
        {
            Open();
            Change("SpiralZones", "Pitch", CellValue.FromNumber(148));
            _export.Disabled = disabled;
            Assert.Equal(words, Assert.Single(Sheets.Notes).Text);
        }

        [Fact]
        public void A_collision_has_one_error_and_no_export()
        {
            Open();
            Change("PileTypes", "Diameter", CellValue.FromNumber(200));
            Assert.Equal("P1 has 1 error.", Sheets.Notes.Last().Text);
            Assert.False(Pdf().Press());
        }

        private Finding FindingOn(EntityRef cell) =>
            _project.Findings.Current.Findings.First(f => f.Subjects.FirstOrDefault().Equals(cell));

        [Fact]
        public void A_press_on_an_issue_goes_to_its_cell_and_first_chooses_the_type_of_a_zone()
        {
            Open("12-three-types");
            Change("PileTypes", "Diameter", CellValue.FromNumber(0));
            var spirals = _project.Edits.Current.Tables["SpiralZones"].Rows;
            var row = spirals.Single(r => r["Type"].Text == "P3");
            Assert.Equal(EditStatus.Written, _project.Edits.Submit(new EditBatch("Type").Set("SpiralZones",
                new RowRef(row.Key, row.SheetRow), "Pitch", CellValue.FromNumber(0))).Status);
            _project.Check();
            var issues = Assert.IsType<FindingsBody>(_pages.Body("rebarx.issues"));

            var diameter = TableEntities.Cell("PileTypes", "P1", "Diameter");
            var place = issues.GoTo(FindingOn(diameter));
            Assert.Equal(("pile-types", diameter), (place.PageOrTabId, place.Entity));
            Assert.Equal("P1", Cage.Choice.Chosen);

            var pitch = TableEntities.Cell("SpiralZones", row.Key, "Pitch");
            place = issues.GoTo(FindingOn(pitch));
            Assert.Equal(("cage", pitch), (place.PageOrTabId, place.Entity));
            Assert.Equal("P3", Cage.Choice.Chosen);
        }

        [Fact]
        public void A_type_left_out_opens_what_stops_it_in_the_pane_and_keeps_its_warnings_on_the_page()
        {
            Open("12-three-types");
            Change("PileTypes", "Diameter", CellValue.FromNumber(0));
            _project.Check();
            var stops = FindingOn(TableEntities.Cell("PileTypes", "P1", "Diameter"));
            Assert.Same(stops, Assert.Single(Drawing.Notes).GoTo().Finding);

            var warnings = Sheets.Notes.Last();
            Assert.StartsWith("P1 has ", warnings.Text);
            var place = warnings.GoTo();
            Assert.Equal(("pile-types", TableEntities.Cell("PileTypes", "P1", RebarXResults.Checks)), (place.PageOrTabId, place.Entity));
        }

        [Fact]
        public void A_type_with_no_warnings_says_that_the_project_has_some()
        {
            Open();
            var note = Assert.Single(Sheets.Notes);
            Assert.Equal("The export adds a page with the project's warnings.", note.Text);
            Assert.Null(note.GoTo);
        }

        [Fact]
        public void The_sheet_keeps_the_marks_and_the_way_back_of_the_zone_it_was_opened_from()
        {
            Open("05-two-spiral-pitches");
            var cell = ZoneCell("SpiralZones", 1);
            _pages.Opened("cage");
            _pages.Content.Page("cage").Selection.Select(cell, SelectionSource.Page);
            _events.Clear();
            _pages.Opened("drawing");
            Assert.Equal(new[] { "rebarx.details", "rebarx.help" }, _events);
            Assert.NotEmpty(Sheets.Marked);
            Assert.Equal(Drawing.Marked, Sheets.Marked);
            var place = Sheets.Picked(Sheets.Marked.First());
            Assert.Equal(("cage", TableEntities.Row(cell.TableId, cell.Key)), (place.PageOrTabId, place.Entity));
        }

        [Fact]
        public void Going_from_Cage_to_the_sheet_keeps_its_zone_in_the_window_and_Pile_types_lets_it_go()
        {
            using var talk = CageDrawing();
            Show(talk, "cage");
            Cell(talk, "SpiralZones", 2);
            string marks = Drawing.Marked.First().ToString();
            Show(talk, "drawing");
            Assert.Contains(marks, Assert.Single(_sent, m => m.StartsWith("{\"t\":\"marked\"") && m.Contains("\"room\":\"page\"")));
            Assert.DoesNotContain(_sent, m => m.StartsWith("{\"t\":\"marked\"") && m.Contains("\"room\":\"side\""));
            Send(talk, "picked", $",\"room\":\"page\",\"project\":\"{_project.Key}\",\"page\":\"drawing\",\"tab\":\"\",\"entity\":\"{marks}\"");
            Assert.Contains(_sent, m => m.Contains("\"table\":\"SpiralZones\""));

            Show(talk, "pile-types");
            Show(talk, "drawing");
            Assert.DoesNotContain(_sent, m => m.StartsWith("{\"t\":\"marked\"") && m.Contains(marks));
            Assert.Null(Sheets.Picked);
        }
    }
}
