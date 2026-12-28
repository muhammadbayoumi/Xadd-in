using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.window.core;
using mbi.window.pages;
using Xunit;

namespace RebarX.Pages.Tests
{
    public sealed partial class RebarXProductPagesTests
    {
        private TablesBody Cage => Assert.IsType<TablesBody>(_pages.Body("cage"));

        [Fact]
        public void Cage_and_drawing_share_one_choice_without_moving_the_types_cursor()
        {
            Open("12-three-types");
            var pages = _pages.Content.Groups.Single().Elements.Single().Pages;
            Assert.Equal(new[] { "pile-types", "cage", "piles" }, pages.Take(3).Select(p => p.Id));
            SelectType("P1");
            var cursor = pages.First().Selection.Current;
            var first = Cage;
            Assert.Equal("P1", first.Choice.Line.First().Words);
            Assert.Equal(new[] { "Longitudinal", "Spiral", "Rings" }, first.Tables.Select(t => t.Caption));
            _events.Clear();
            first.Choice.Choose("P3");
            Assert.Equal(new[] { "cage", "rebarx.drawing" }, _events);
            Assert.Same(cursor, pages.First().Selection.Current);
            Assert.Equal("Elevation, P3", Drawing.Shown.Parts.First().Caption);
            foreach (var body in new[] { first, Cage })
            foreach (var part in body.Tables)
            {
                Assert.Equal("From–to", part.Derived.First().Header);
                foreach (var row in _project.Edits.Current.Tables[part.Schema.TableId].Rows)
                    Assert.Equal(row["Type"].ToString() == body.Choice.Chosen,
                        part.Shows(part.Schema.Columns.ToDictionary(c => c.Header, c => row[c.Header])));
            }
            Drawing.Choice.Choose("P2");
            Assert.Equal("P2", Cage.Choice.Chosen);
        }

        [Fact]
        public void A_zone_place_and_then_a_type_row_each_choose_their_type()
        {
            Open("12-three-types");
            SelectType("P1");
            var row = _project.Edits.Current.Tables["SpiralZones"].Rows.Single(r => r["Type"].Text == "P2");
            Assert.Equal("cage", _pages.PlaceOf("SpiralZones", row).PageOrTabId);
            Assert.Equal("P2", Cage.Choice.Chosen);
            _pages.Content.Page("cage").Selection.Select(new PageSelection("SpiralZones", row.Key, row.SheetRow), SelectionSource.Page);
            SelectType("P1", column: "Diameter");
            Assert.Equal("P1", Cage.Choice.Chosen);
            Change("SpiralZones", "Type", CellValue.FromText("P9"));
            var missing = _project.Edits.Current.Tables["SpiralZones"].Rows.First();
            Assert.Equal("cage", _pages.PlaceOf("SpiralZones", missing).PageOrTabId);
            Assert.Equal("P1", Cage.Choice.Chosen);
        }

        [Fact]
        public void An_undrawn_type_has_the_same_reason_in_both_places()
        {
            Open("12-three-types");
            var third = _project.Edits.Current.Tables["PileTypes"].Rows.Single(r => r.Key == "P3");
            Write(new EditBatch("Invalid diameter").Set("PileTypes", Ref(third), "Diameter", CellValue.FromNumber(0)));
            var item = Assert.Single(Cage.Choice.Items, i => i.Error != null);
            Assert.Equal("P3", item.Text);
            Cage.Choice.Choose(item.Text);
            Assert.Equal(item.Error, Cage.Choice.Line.Last().Words);
            var drawing = Drawing;
            Assert.Equal(Cage.Choice.Items.Select(i => (i.Text, i.Error)), drawing.Choice.Items.Select(i => (i.Text, i.Error)));
            Assert.Equal(item.Text, drawing.Choice.Chosen);
            Assert.Empty(drawing.Shown.Parts);
            Assert.Equal(item.Error.Replace("Not drawn", "Not drawn: " + item.Text), drawing.Shown.WhyNone);
        }

        [Fact]
        public void A_type_name_is_plain_text_in_the_choice_and_its_line()
        {
            Open();
            const string name = "<img src=x onerror=...>";
            Change("PileTypes", "Type", CellValue.FromText(name));
            Assert.Equal(name, Assert.Single(Cage.Choice.Items).Text);
            Assert.Equal(name, Cage.Choice.Line.First().Words);
            Assert.Equal(name, Drawing.Choice.Chosen);
        }

        [Theory]
        [InlineData("Z-07", "Pitch")]
        [InlineData("Z-08", "Length")]
        public void Spiral_warnings_mark_the_affected_cell(string rule, string header)
        {
            Open();
            using var session = new TableSession(_project.Edits, Cage.Tables[1], new EditNumbers(),
                NumberFormatInfo.CurrentInfo, _project.Findings);
            int first = Assert.Single(session.Rows);
            if (rule == "Z-07") session.Type(1, first, "Pitch", "148");
            else
            {
                session.Type(1, first, "Length", "50");
                session.Type(2, session.Add(), "Length", "8950");
            }
            _project.Check();
            var warning = Assert.Single(_project.Findings.Current.Findings, f => f.RuleId == rule);
            Assert.Contains(warning.Title, Cell(session, header, first).Mark.Message);
        }

        [Fact]
        public void Undo_restores_the_type_after_all_types_are_deleted()
        {
            Open("12-three-types");
            Cage.Choice.Choose("P3");
            var batch = new EditBatch("Delete types");
            foreach (var row in _project.Edits.Current.Tables["PileTypes"].Rows.Reverse())
                batch.DeleteRow("PileTypes", Ref(row));
            Write(batch);
            var empty = _pages.Content.Page("cage");
            Assert.Equal(PageState.Empty, empty.State);
            Assert.Equal("No pile types yet.", empty.EmptyText);
            Assert.Equal("Cage holds the bars of a pile type, so a type comes first.", empty.EmptyDetail);
            Assert.Equal("Add pile type", empty.EmptyAction.Label);
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            Assert.Equal("P3", Cage.Choice.Chosen);
            Assert.Equal(PageState.Content, empty.State);
            Assert.Equal(3, Cage.Tables.Count);
        }

        [Fact]
        public void An_added_zone_waits_under_its_type_and_takes_its_next_number()
        {
            Open("12-three-types");
            using var session = new TableSession(_project.Edits, Cage.Tables[1], new EditNumbers(), NumberFormatInfo.CurrentInfo);
            _pages.BodyChanged += id => { if (id == "cage") session.Take(Cage.Tables[1]); };
            var length = Cell(session, "Length").Text;
            int added = session.Add();
            Cage.Choice.Choose("P3");
            Assert.DoesNotContain(added, session.Rows);
            Assert.Equal("P3", Cell(session, "Type").Text);
            Cage.Choice.Choose("P1");
            Assert.Equal(length, Cell(session, "Length", added).Text);
            session.Type(1, added, "Length", "1200");
            var rows = _project.Edits.Current.Tables["SpiralZones"].Rows;
            Assert.Equal(new[] { "P1", "P1", "P2", "P3" }, rows.Select(r => r["Type"].Text));
            Assert.Equal(2, rows[1]["No."].Number);
            Assert.Equal(1200, rows[1]["Length"].Number);
        }

        [Fact]
        public void Add_on_rings_copies_only_the_values_and_recalculates_the_spans()
        {
            Open("12-three-types");
            Cage.Choice.Choose("P3");
            using var rings = new TableSession(_project.Edits, Cage.Tables.Last(), new EditNumbers(), NumberFormatInfo.CurrentInfo);
            int first = Assert.Single(rings.Rows);
            int added = rings.Add();
            foreach (var header in new[] { "Length", "Bar", "Spacing" })
                Assert.Equal(Cell(rings, header, first).Text, Cell(rings, header, added).Text);
            rings.Type(1, added, "Length", "500");
            Assert.Equal("2", Cell(rings, "No.", added).Text);
            Assert.Equal("P3", Cell(rings, "Type", added).Text);
            rings.Type(2, first, "Length", "1000");
            Assert.Equal("1000–1500", Cell(rings, "From–to", added).Text);
            rings.Type(3, first, "Bar", "18");
            Assert.Equal("18 is not one of Settings' Bar sizes.", Cell(rings, "Bar", first).Mark.Message);
        }

        [Theory]
        [InlineData("Settings", "Cover")]
        [InlineData("PileTypes", "Diameter")]
        [InlineData("PileCaps", "Thickness")]
        [InlineData("Piles", "Easting")]
        [InlineData("LongitudinalZones", "Length")]
        [InlineData("SpiralZones", "Length")]
        [InlineData("RingZones", "Length")]
        public void Cage_follows_schedule_inputs(string table, string column)
        {
            Open();
            Change(table, column, CellValue.FromNumber(1250));
            Assert.Contains("cage", _events);
        }
    }
}
