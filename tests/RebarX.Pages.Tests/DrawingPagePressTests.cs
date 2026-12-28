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
        public void The_zone_chosen_on_Cage_is_marked_on_the_sheet_and_a_bar_pressed_there_leads_back()
        {
            Open("05-two-spiral-pitches");
            var cell = ZoneCell("SpiralZones", 1);
            _pages.Content.Page("cage").Selection.Select(cell, SelectionSource.Page);
            Assert.NotEmpty(Sheets.Marked);
            Assert.Equal(Drawing.Marked, Sheets.Marked);
            var place = Sheets.Picked(Sheets.Marked.First());
            Assert.Equal(("cage", TableEntities.Row(cell.TableId, cell.Key)), (place.PageOrTabId, place.Entity));
        }
    }
}
