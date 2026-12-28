using System.Linq;
using mbi.platform.editing;
using mbi.stationx.core;
using mbi.stationx.ui;
using mbi.window.core;
using mbi.window.pages;
using Xunit;

namespace StationX.Pages.Tests
{
    public sealed partial class AlignmentPageTests
    {
        private FactsBody Inspect(PageSelection selection = null) =>
            StationDetails.Body(Work.Read, _project.Edits.Current, selection);

        private static string DetailValue(FactsBody body, string name) =>
            body.Sections.SelectMany(s => s.Facts).Single(f => f.Name == name).Value;

        [Fact]
        public void The_overview_uses_the_complete_read_and_marks_the_current_setting()
        {
            Assert.Equal("Not calculated", DetailValue(Inspect(), "Alignment"));
            Start();
            Add(1, "Straight", 80);
            Add(2, "Arc", 120, 120);
            var row = Setting("Alignment start E");
            var body = Inspect(new PageSelection(T1, row.Key, row.SheetRow, "Value"));
            Assert.Equal("1+000.000", DetailValue(body, "Alignment start station"));
            Assert.Equal("1+200.000", DetailValue(body, "End station"));
            Assert.Equal("200.000 m", DetailValue(body, "Length"));
            Assert.Equal("2", DetailValue(body, "Elements"));
            var current = Assert.Single(body.Sections.SelectMany(section => section.Facts), f => f.Current);
            Assert.Equal("500000.000 m", current.Value);
            Assert.Equal("0.030 m", DetailValue(body, "Matching tolerance"));
        }

        [Fact]
        public void Details_resolve_sheet_rows_to_their_true_positions_under_sorting()
        {
            Start();
            Add(2, "Arc", 50, 300);
            Add(1, "Straight", 100);
            Add(3, "Clothoid", 60, 300);
            var rows = _project.Edits.Current.Tables[T2].Rows;
            var arc = Inspect(new PageSelection(T2, rows[0].Key, rows[0].SheetRow, "Centre E"));
            Assert.Equal("Element 2", arc.Title);
            Assert.Equal("Arc", DetailValue(arc, "Type"));
            Assert.Equal("1+100.000", DetailValue(arc, "Start station"));
            Assert.Equal("1+150.000", DetailValue(arc, "End station"));
            Assert.Equal("500300.000 m", DetailValue(arc, "Centre E"));
            Assert.Equal("2500100.000 m", DetailValue(arc, "Centre N"));
            Assert.Equal("9.549297°", DetailValue(arc, "Deflection"));
            Assert.Equal("300.000 m", DetailValue(arc, "End radius"));
            Assert.Equal("Centre E", Assert.Single(arc.Sections.SelectMany(s => s.Facts), f => f.Current).Name);
            var spiral = Inspect(new PageSelection(T2, rows[2].Key));
            Assert.Equal("134.164 m", DetailValue(spiral, "Clothoid A"));
            Assert.Equal("Tangent", DetailValue(spiral, "End radius"));
            Assert.Equal("500018.024 m", DetailValue(spiral, "End E"));
            var straight = Inspect(new PageSelection(T2, rows[1].Key));
            Assert.DoesNotContain(straight.Sections, section => section.Title == "Curve");
            Assert.Equal("0.000000°", DetailValue(straight, "Start azimuth"));
        }

        [Fact]
        public void Invalid_geometry_shows_the_selected_problem_and_undo_recovers_coordinates()
        {
            Start();
            Add(1, "Straight", 75);
            var first = _project.Edits.Current.Tables[T2].Rows.Single();
            var selection = new PageSelection(T2, first.Key, first.SheetRow);
            Assert.Equal("2500075.000 m", DetailValue(Inspect(selection), "End N"));
            Add(2, "Arc", 50);
            var blocked = Inspect(selection);
            Assert.Equal("Not calculated", DetailValue(blocked, "Alignment"));
            Assert.DoesNotContain(blocked.Sections, section => section.Title == "Coordinates");
            Add(3, "Straight", 0);
            var invalid = Inspect(new PageSelection(T2, "3"));
            Assert.Contains("H-03", Assert.Single(invalid.Sections).Note);
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            Assert.Equal("2500075.000 m", DetailValue(Inspect(selection), "End N"));
        }

        [Fact]
        public void A_reused_position_or_an_ambiguous_key_never_leads_to_another_elements_details()
        {
            Start();
            Add(1, "Straight", 100);
            Add(2, "Straight", 10);
            var rows = _project.Edits.Current.Tables[T2].Rows;
            Assert.Empty(Inspect(new PageSelection(T2, "1", rows[1].SheetRow)).Sections);
            Assert.Empty(Inspect(new PageSelection(T2, "2", rows[1].SheetRow + 1)).Sections);
            Assert.Empty(Inspect(new PageSelection(T2, null, rows[1].SheetRow)).Sections);
            // The editor rejects duplicate keys. A file can already contain them on open.
            var elements = new object[,] { { 1.00001d, "Straight", 100d }, { 1.00001d, "Straight", 10d } };
            var raw = new RawTable(T2, 4, 3, new object[,] { { "No.", "Type", "Length" } }, 2, elements, false);
            var table = TableReading.Read(_product.Format.Tables.Single(t => t.TableId == T2), raw, this);
            var settings = _project.Edits.Current.Tables[T1];
            var snapshot = new WorkbookSnapshot(new[] { settings, table }, 1, this);
            var read = ProjectReader.Read(new[] {
                new InputTable(T1, settings.Headers, new object[,] {
                    { "Table layout version", 1d, null }, { "Alignment start station", 1000d, "m" },
                    { "Alignment start E", 500000d, "m" }, { "Alignment start N", 2500000d, "m" },
                    { "Alignment start azimuth", 0d, "°" }
                }, false),
                new InputTable(T2, table.Headers, elements, false)
            });
            var first = table.Rows[0];
            Assert.NotNull(StationDetails.Body(read, snapshot, new PageSelection(T2, first.Key)).None);
            var duplicate = StationDetails.Body(read, snapshot, new PageSelection(T2, first.Key, first.SheetRow));
            Assert.Equal("Element 1.00001", duplicate.Title);
            Assert.Contains("H-05", Assert.Single(duplicate.Sections).Note);
        }
    }
}
