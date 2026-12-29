using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using mbi.platform.editing;
using mbi.platform.projects;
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
            Assert.Equal(drawing.Shown.WhyNone, Assert.Single(drawing.Notes).Text);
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

        private TableSession Zones(int index)
        {
            var session = new TableSession(_project.Edits, Cage.Tables[index], new EditNumbers(),
                NumberFormatInfo.CurrentInfo, _project.Findings);
            _pages.BodyChanged += id => { if (id == "cage") session.Take(Cage.Tables[index]); };
            return session;
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task Deleting_P3_releases_only_its_unfinished_spiral_and_saves_the_written_length(bool draft)
        {
            Open("12-three-types");
            Cage.Choice.Choose("P3");
            using var zones = Zones(1);
            int row = Assert.Single(zones.Rows);
            if (draft) zones.Draft(row, "Length", "89.");
            else zones.Type(1, row, "Length", "ab");
            Assert.Contains(draft ? "89." : "ab", zones.WhyNotFinished);
            using var types = Session();
            types.Delete(1, new[] { types.Rows.Last() });
            Assert.DoesNotContain(Cage.Choice.Items, item => item.Text == "P3");
            Assert.Null(zones.WhyNotFinished);
            Assert.False(zones.IsTyping);
            Assert.Equal(FileProblem.None, (await _projects.SaveAsync(_project)).Problem);
            using var other = ProjectsOf(_owner.Product);
            var saved = (await other.OpenAsync(_project.Path)).Project;
            Assert.DoesNotContain(saved.Edits.Current.Tables["PileTypes"].Rows, r => r["Type"].Text == "P3");
            Assert.Equal(9000, saved.Edits.Current.Tables["SpiralZones"].Rows.Single(r => r["Type"].Text == "P3")["Length"].Number);
        }

        [Fact]
        public void Undoing_the_deletion_of_P3_restores_its_written_length_only()
        {
            Open("12-three-types");
            Cage.Choice.Choose("P3");
            using var zones = Zones(1);
            zones.Type(1, Assert.Single(zones.Rows), "Length", "ab");
            using var types = Session();
            types.Delete(1, new[] { types.Rows.Last() });
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            Cage.Choice.Choose("P3");
            Assert.Equal("9,000", Cell(zones, "Length", Assert.Single(zones.Rows)).Text);
            Assert.Null(zones.WhyNotFinished);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Deleting_P3_keeps_a_hidden_P2_refusal(bool added)
        {
            Open("12-three-types");
            Cage.Choice.Choose("P2");
            using var zones = Zones(1);
            int row = added ? -1 : Assert.Single(zones.Rows);
            zones.Type(1, row, "Length", "ab");
            Cage.Choice.Choose("P3");
            using var types = Session();
            types.Delete(1, new[] { types.Rows.Last() });
            Cage.Choice.Choose("P1");
            Assert.DoesNotContain(row, zones.Rows);
            Assert.Contains("ab", zones.WhyNotFinished);
            Assert.Equal((row, "Length"), zones.Unfinished.Value);
        }

        [Fact]
        public void Add_writes_one_copy_and_undo_removes_it()
        {
            Open("12-three-types");
            using var session = Zones(0);
            int added = session.Add();
            var rows = _project.Edits.Current.Tables["LongitudinalZones"].Rows;
            Assert.Equal(new[] { "P1", "P1", "P2", "P3" }, rows.Select(r => r["Type"].Text));
            Assert.Equal((2d, 9000d), (rows[1]["No."].Number, rows[1]["Length"].Number));
            foreach (string column in new[] { "Count", "Bar" }) Assert.Equal(rows[0][column], rows[1][column]);
            Assert.Equal("2", Cell(session, "No.", added).Text);
            Assert.Equal("9,000–18,000", Cell(session, "From–to", added).Text);
            Cage.Choice.Choose("P2");
            Assert.Equal("P2", Cell(session, "Type", Assert.Single(session.Rows)).Text);
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            Assert.Equal(3, _project.Edits.Current.Tables["LongitudinalZones"].Rows.Count);
        }

        [Fact]
        public void A_copy_past_the_cage_is_written_and_warned()
        {
            Open("12-three-types");
            using var session = Zones(0);
            session.Add(1, -1);
            _project.Check();
            Assert.Equal(4, _project.Edits.Current.Tables["LongitudinalZones"].Rows.Count);
            Assert.Contains(_project.Findings.Current.Findings, f => f.RuleId == "Z-01");
        }

        [Fact]
        public void Add_with_no_zone_waits_for_a_value_under_its_original_type()
        {
            Open("12-three-types");
            var row = _project.Edits.Current.Tables["SpiralZones"].Rows.First();
            Write(new EditBatch("Delete").DeleteRow("SpiralZones", Ref(row)));
            using var session = Zones(1);
            int added = session.Add();
            Assert.Equal(2, _project.Edits.Current.Tables["SpiralZones"].Rows.Count);
            Cage.Choice.Choose("P3");
            Assert.DoesNotContain(added, session.Rows);
            session.Type(1, added, "Length", "1200");
            Assert.Equal("P1", _project.Edits.Current.Tables["SpiralZones"].Rows.Single(r => r["Length"].Number == 1200)["Type"].Text);
        }

        [Fact]
        public void A_zone_sent_after_another_choice_goes_to_the_type_it_began_under()
        {
            Open("12-three-types");
            using var session = Zones(1);
            session.Type(1, -1, "Length", "abc");
            Cage.Choice.Choose("P3");
            session.Type(2, -1, "Length", "1200");
            var row = Assert.Single(_project.Edits.Current.Tables["SpiralZones"].Rows, r => r["Length"].Number == 1200);
            Assert.Equal(("P1", 2d), (row["Type"].Text, row["No."].Number));
        }

        [Fact]
        public void The_last_line_s_text_waits_under_its_type()
        {
            Open("12-three-types");
            using var session = Zones(1);
            session.Draft(-1, "Length", "11.");
            Cage.Choice.Choose("P3");
            Assert.Null(session.Open);
            session.Type(1, -1, "Length", "1150");
            var row = Assert.Single(_project.Edits.Current.Tables["SpiralZones"].Rows, r => r["Length"].Number == 1150);
            Assert.Equal("P1", row["Type"].Text);
        }

        [Fact]
        public void Deleting_a_type_discards_its_unwritten_row_and_last_line()
        {
            Open("12-three-types");
            using var session = Zones(2);
            session.Type(1, -1, "Length", "abc");
            session.Draft(-2, "Length", "11.");
            var row = _project.Edits.Current.Tables["PileTypes"].Rows.First();
            Write(new EditBatch("Delete").DeleteRow("PileTypes", Ref(row)));
            Assert.False(session.HoldsTyped);
            using var types = Session();
            types.Type(1, -3, "Type", "P1");
            Cage.Choice.Choose("P1");
            Assert.DoesNotContain(-1, session.Rows);
            Assert.Null(session.Open);
        }

        [Fact]
        public void A_hidden_draft_is_sent_under_the_new_name()
        {
            Open("12-three-types");
            using var session = Zones(2);
            session.Draft(-1, "Length", "11.");
            Cage.Choice.Choose("P3");
            Rename("P1", "P7");
            Assert.Null(session.Open);
            session.Type(1, -1, "Length", "1150");
            var added = Assert.Single(_project.Edits.Current.Tables["RingZones"].Rows, r => r["Length"].Number == 1150);
            Assert.Equal("P7", added["Type"].Text);
        }

        [Fact]
        public void A_new_type_can_be_selected_again_after_undo_and_redo()
        {
            Open("12-three-types");
            using var session = Session();
            session.Type(1, -1, "Type", "P4");
            SelectType("P4");
            Assert.Equal("P4", Cage.Choice.Chosen);
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            _pages.Content.Page("pile-types").Selection.Select(null, SelectionSource.Page);
            Assert.Equal("P1", Cage.Choice.Chosen);
            Assert.Equal(EditStatus.Written, _project.Edits.Redo().Status);
            SelectType("P4");
            Assert.Equal("P4", Cage.Choice.Chosen);
        }

        private void Rename(string from, string to)
        {
            var row = _project.Edits.Current.Tables["PileTypes"].Rows.Single(r => r.Key == from);
            Write(new EditBatch("Rename").Set("PileTypes", Ref(row), "Type", CellValue.FromText(to)));
        }

        [Fact]
        public void A_refused_row_follows_its_type_to_its_new_name()
        {
            Open("12-three-types");
            using var session = Zones(2);
            session.Type(1, -1, "Length", "abc");
            Rename("P1", "P7");
            Assert.Contains(-1, session.Rows);
            session.Type(2, -1, "Length", "1200");
            Assert.Equal("P7", _project.Edits.Current.Tables["RingZones"].Rows.Single(r => r["Length"].Number == 1200)["Type"].Text);
        }

        [Fact]
        public void The_last_line_follows_rename_and_undo()
        {
            Open("12-three-types");
            using var session = Zones(2);
            session.Draft(-1, "Length", "11.");
            Rename("P1", "P7");
            Assert.NotNull(session.Open);
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            Assert.NotNull(session.Open);
            session.Type(1, -1, "Length", "1150");
            Assert.Equal("P1", _project.Edits.Current.Tables["RingZones"].Rows.Single(r => r["Length"].Number == 1150)["Type"].Text);
        }

        [Fact]
        public void The_row_of_a_type_put_back_chooses_it_again()
        {
            Open("12-three-types");
            SelectType("P3");
            var row = _project.Edits.Current.Tables["PileTypes"].Rows.Single(r => r.Key == "P3");
            Write(new EditBatch("Delete").DeleteRow("PileTypes", Ref(row)));
            _pages.Content.Page("pile-types").Selection.Select(null, SelectionSource.Page);
            Assert.Equal("P1", Cage.Choice.Chosen);
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            SelectType("P3");
            Assert.Equal("P3", Cage.Choice.Chosen);
        }

        [Fact]
        public void A_pane_choice_after_Cages_leaves_the_next_row_pressed_its_say()
        {
            Open("12-three-types");
            SelectType("P1");
            Cage.Choice.Choose("P3");
            Drawing.Choice.Choose("P2");
            SelectType("P1", column: "Diameter");
            Assert.Equal("P1", Cage.Choice.Chosen);
        }

        [Fact]
        public void Another_cell_on_the_same_row_chooses_it_after_Cage()
        {
            Open("12-three-types");
            SelectType("P1");
            Cage.Choice.Choose("P3");
            SelectType("P1", column: "Diameter");
            Assert.Equal("P1", Cage.Choice.Chosen);
        }

        [Fact]
        public void An_edit_on_Cage_does_not_follow_the_old_types_cursor()
        {
            Open("12-three-types");
            SelectType("P1");
            Cage.Choice.Choose("P3");
            using var session = Zones(1);
            session.Type(1, Assert.Single(session.Rows), "Length", "7000");
            Assert.Equal("P3", Cage.Choice.Chosen);
        }

        [Fact]
        public void A_renamed_type_stays_the_one_chosen_and_after_its_undo()
        {
            Open("12-three-types");
            Cage.Choice.Choose("P3");
            Rename("P3", "P7");
            Assert.Equal(("P7", "P7"), (Cage.Choice.Chosen, Drawing.Choice.Chosen));
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            Assert.Equal(("P3", "P3"), (Cage.Choice.Chosen, Drawing.Choice.Chosen));
        }

        [Fact]
        public void A_type_s_row_tells_cage_and_drawing()
        {
            Open("12-three-types");
            SelectType("P1");
            _events.Clear();
            SelectType("P3");
            // The frame is told too, since the menu's Open this type's cage goes by the row (#2501).
            Assert.Equal(new[] { "cage", "rebarx.drawing" }, _events.Where(e => !e.StartsWith("count")));
        }

        [Fact]
        public void Cage_writes_numbers_as_the_window_does()
        {
            var before = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("de-DE");
                Open();
                Change("SpiralZones", "Length", CellValue.FromNumber(1000.5));
                using var session = Zones(1);
                Assert.EndsWith("1.000,5", Cell(session, "From–to").Text);
            }
            finally { CultureInfo.CurrentCulture = before; }
        }

        [Fact]
        public void A_copied_zone_keeps_its_number_and_can_be_edited_after_switching_back()
        {
            Open("12-three-types");
            using var session = Zones(1);
            var length = Cell(session, "Length").Text;
            int added = session.Add();
            Assert.Equal(4, _project.Edits.Current.Tables["SpiralZones"].Rows.Count);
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
            Assert.Equal("1,000–1,500", Cell(rings, "From–to", added).Text);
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
