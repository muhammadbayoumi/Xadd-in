using System;
using System.Globalization;
using System.Linq;
using mbi.platform;
using mbi.platform.editing;
using mbi.stationx.ui;
using mbi.window.core;
using mbi.window.pages;
using Xunit;

namespace StationX.Pages.Tests
{
    public sealed partial class AlignmentPageTests
    {
        [Theory]
        [InlineData(0, "0+000.000")]
        [InlineData(-0.0001, "0+000.000")]
        [InlineData(-1.25, "-0+001.250")]
        [InlineData(999.9999, "1+000.000")]
        [InlineData(-5392.125, "-5+392.125")]
        [InlineData(12345006.02, "12345+006.020")]
        public void Chainage_is_display_only_and_carries_rounded_metres(double station, string expected) =>
            Assert.Equal(expected, StationDisplay.FormatStation(station));

        private string Line => string.Join(" / ", Alignment.Choice.Line.Select(run => run.ToString()));

        [Fact]
        public void Summary_uses_the_current_name_and_replaces_unavailable_results_after_each_edit()
        {
            Start();
            Add(1, "Straight", 80);
            using (var project = Session(Assert.IsType<TablesBody>(_pages.Body("project")).Tables.Single()))
            {
                project.Type(1, project.Rows.Single(r => project.SheetRowOf(r) == Setting("Alignment name").SheetRow), "Value", "A02");
                Drain();
            }
            Assert.Contains("A02", Line);
            Assert.Contains("1+000.000 → 1+080.000", Line);
            Assert.Contains("Length 80.000 m", Line);
            Assert.Contains("1 element", Line);
            Add(2, "Arc", 0, 120);
            Assert.DoesNotContain("1+080.000", Line);
            Assert.Equal(StatusTone.Error, Assert.Single(_pages.Content.StatusItems).Tone);
            Assert.NotEmpty(_pages.Content.Page("alignment").Banners);
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            Assert.Contains("1+080.000", Line);
            Assert.Equal(StatusTone.Success, Assert.Single(_pages.Content.StatusItems).Tone);
            Assert.Empty(_pages.Content.Page("alignment").Banners);
        }

        [Fact]
        public void Only_inputs_are_editable_and_the_project_and_sheet_row_ids_survive_the_three_web_views()
        {
            Start();
            Add(2, "Arc", 50, 300);
            Add(1, "Straight", 100);
            var before = _project.Edits.Current;
            Assert.Equal("Inputs", Alignment.Choice.Chosen);
            using (var session = Session(Alignment.Tables[1]))
            {
                var first = session.Rows[0];
                string Value(int index, string column) => session.CellsOf(session.Rows[index]).Single(v => v.Header == column).Text;
                Assert.Equal("1+100.000", Value(0, "Start station"));
                void Switch(string name)
                {
                    Alignment.Choice.Choose(name);
                    Assert.Equal(name, Alignment.Choice.Chosen);
                    session.Take(Alignment.Tables.Last(), true, true);
                    Drain();
                    Assert.Equal(first, session.Rows[0]);
                }
                Switch("Results");
                Assert.NotNull(session.AddReason);
                Assert.NotNull(session.DeleteReason(first));
                Assert.Equal("2500100.000", Value(0, "Start N"));
                Assert.Equal("0.000000", Value(1, "End azimuth"));
                session.Type(1, first, "Type", "Straight");
                Drain();
                Assert.Equal("Arc", Value(0, "Type"));
                Switch("Curves");
                Assert.Equal("500300.000", Value(0, "Centre E"));
                Assert.Equal("2500100.000", Value(0, "Centre N"));
                Assert.Equal("9.549297", Value(0, "Deflection"));
                Assert.Empty(Value(1, "Centre E"));
                Assert.Empty(Value(0, "Clothoid A"));
                Switch("Inputs");
                Assert.Same(before, _project.Edits.Current);
                Assert.Null(session.AddReason);
                session.Type(2, first, "Length", "55");
                Drain();
                Assert.Equal("1+155.000", Value(0, "End station"));
                Switch("Results");
                Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
                Drain();
                Assert.Equal("9.549297", Value(0, "End azimuth"));
                Assert.Equal("alignment", _pages.PlaceOf(T2, before.Tables[T2].Rows[0]).PageOrTabId);
                Assert.Equal("Inputs", Alignment.Choice.Chosen);
            }
        }

        [Fact]
        public void Add_numbered_row_preserves_fractional_and_unordered_existing_numbers_and_undo()
        {
            Start();
            Add(7, "Straight", 50);
            Add(1, "Straight", 10);
            var first = _project.Edits.Current.Tables[T2].Rows[0];
            var rekey = new EditBatch("Fractional key").Set(T2, new RowRef(first.Key, first.SheetRow), "No.", CellValue.FromNumber(7.5));
            Assert.Equal(EditStatus.Written, _project.Edits.Submit(rekey).Status);
            Alignment.Choice.Choose("Curves");
            PagePlace place = null;
            _pages.Going += next => place = next;
            ((StationPages)_pages).AddNumbered();
            Drain();
            Assert.Equal("Inputs", Alignment.Choice.Chosen);
            Assert.Equal(TableEntities.Cell(T2, "8", "Type"), place.Entity);
            Assert.Equal(new[] { 7.5, 1.0, 8.0 }, _project.Edits.Current.Tables[T2].Rows.Select(r => r["No."].Number));
            Assert.Null(Work.Read.Alignment);
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            Assert.Equal(1060, Work.Read.Alignment.EndStation);
            Assert.Equal(2, _project.Edits.Current.Tables[T2].Rows.Count);
        }
    }
}
