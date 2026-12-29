using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using Xunit;

namespace RebarX.UI.Tests
{
    // Add pile starts with the last pile's values, and not its name (#2068, the coordinator's ruling on #1719).
    public partial class RebarXEditingTests
    {
        private static readonly string PileName = RebarXTables.HeaderOf(PileTables.Piles, PileTables.Pile);

        [Fact]
        public void A_second_add_while_the_first_name_waits_copies_from_the_stored_type()
        {
            var store = TwoTypes();
            With(store, rig =>
            {
                var view = rig.Open(RebarXContent.PileTypesPage).Single();
                var grid = Grid(view);
                int row = grid.RowCount - 1;
                PressAdd(view, "Add pile type");
                store.Tables.FailNext(WriteOutcome.Busy, 2);
                Type(grid, row, "Type", "P4");
                PressAdd(view, "Add pile type");
                Type(grid, row + 1, "Type", "P5");
                while (Service(rig).Pending.Count > 0) Service(rig).RetryPending();
                Application.DoEvents();
                foreach (string name in new[] { "P4", "P5" })
                {
                    Assert.Contains(store.Tables.Read(RebarXTables.PileTypes).Snapshot.Rows, r => r["Type"].Text == name);
                    Assert.Equal(2, store.Tables.Read(RebarXTables.LongitudinalZones).Snapshot.Rows.Count(r => r["Type"].Text == name));
                }
            });
        }

        [Fact]
        public void Undoing_the_desktop_name_closes_the_banner_and_allows_another_copy()
        {
            var store = TwoTypes();
            With(store, rig =>
            {
                var view = rig.Open(RebarXContent.PileTypesPage).Single();
                var grid = Grid(view);
                int row = grid.RowCount - 1;
                PressAdd(view, "Add pile type");
                Type(grid, row, "Diameter", "1300");
                Application.DoEvents();
                Type(grid, row, "Type", "P4");
                Application.DoEvents();
                Assert.Equal(EditStatus.Written, Service(rig).Undo().Status);
                Application.DoEvents();
                Assert.DoesNotContain(rig.Content.Content.Page(RebarXContent.PileTypesPage).Banners, b => b.Text.Contains("starts with"));
                Type(grid, row, "Type", "P5");
                Application.DoEvents();
                Assert.Equal(2, store.Tables.Read(RebarXTables.LongitudinalZones).Snapshot.Rows.Count(r => r["Type"].Text == "P5"));
                AssertZonesOfTypesOnly(store);
            });
        }


        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Deleting_a_type_while_its_name_waits_leaves_no_zones(bool diameterFirst)
        {
            var store = TwoTypes();
            With(store, rig =>
            {
                var view = rig.Open(RebarXContent.PileTypesPage).Single();
                var grid = Grid(view);
                int row = grid.RowCount - 1;
                PressAdd(view, "Add pile type");
                if (diameterFirst) { Type(grid, row, "Diameter", "1300"); Application.DoEvents(); }
                store.Tables.FailNext(WriteOutcome.Busy);
                Type(grid, row, "Type", "P4");
                DeleteZone(view, row);
                while (Service(rig).Pending.Count > 0) Service(rig).RetryPending();
                Application.DoEvents();
                Assert.Equal(2, store.Tables.Read(RebarXTables.PileTypes).Snapshot.Rows.Count);
                AssertZonesOfTypesOnly(store);
            });
        }

        [Fact]
        public void Renaming_a_copy_closes_the_desktop_banner()
        {
            With(new Store(), rig =>
            {
                var view = rig.Open(RebarXContent.PileTypesPage).Single();
                var grid = Grid(view);
                int row = grid.RowCount - 1;
                PressAdd(view, "Add pile type");
                Type(grid, row, "Type", "P2");
                Application.DoEvents();
                Type(grid, row, "Type", "P7");
                Application.DoEvents();
                Assert.DoesNotContain(rig.Content.Content.Page(RebarXContent.PileTypesPage).Banners, b => b.Text.Contains("starts with"));
            });
        }


        private static void AssertZonesOfTypesOnly(Store store)
        {
            var types = store.Tables.Read(RebarXTables.PileTypes).Snapshot.Rows.Select(r => r["Type"].Text).ToArray();
            foreach (var schema in RebarXTables.All.Where(s => s.TableId.EndsWith("Zones")))
                Assert.All(store.Tables.Read(schema).Snapshot.Rows, r => Assert.Contains(r["Type"].Text, types));
        }

        [Fact]
        public void The_second_of_two_added_types_named_first_is_written()
        {
            var store = TwoTypes();
            With(store, rig =>
            {
                var view = rig.Open(RebarXContent.PileTypesPage).Single();
                var grid = Grid(view);
                int row = grid.RowCount - 1;
                PressAdd(view, "Add pile type");
                PressAdd(view, "Add pile type");
                Type(grid, row + 1, "Type", "P5");
                Application.DoEvents();
                Assert.Contains(store.Tables.Read(RebarXTables.PileTypes).Snapshot.Rows, r => r["Type"].Text == "P5");
            });
        }

        [Fact]
        public void A_zone_number_twice_does_not_refuse_the_new_type()
        {
            var rows = TwoTypesRows();
            rows[PileTables.Longitudinal][3][1] = 1;
            var store = new Store(rows);
            With(store, rig =>
            {
                var view = rig.Open(RebarXContent.PileTypesPage).Single();
                var grid = Grid(view);
                int row = grid.RowCount - 1;
                PressAdd(view, "Add pile type");
                Type(grid, row, "Type", "P4");
                Application.DoEvents();
                Assert.Contains(store.Tables.Read(RebarXTables.PileTypes).Snapshot.Rows, r => r["Type"].Text == "P4");
                var copies = store.Tables.Read(RebarXTables.LongitudinalZones).Snapshot.Rows.Where(r => r["Type"].Text == "P4").ToArray();
                Assert.Equal(2, copies.Length);
                Assert.True(copies[1]["No."].IsBlank);
            });
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_name_typed_over_while_Excel_is_busy_leaves_no_zones_of_the_first(bool diameterFirst)
        {
            var store = TwoTypes();
            With(store, rig =>
            {
                var view = rig.Open(RebarXContent.PileTypesPage).Single();
                var grid = Grid(view);
                int row = grid.RowCount - 1;
                PressAdd(view, "Add pile type");
                if (diameterFirst) { Type(grid, row, "Diameter", "1300"); Application.DoEvents(); }
                store.Tables.FailNext(WriteOutcome.Busy, 2);
                Type(grid, row, "Type", "P4");
                Type(grid, row, "Type", "P5");
                while (Service(rig).Pending.Count > 0) Service(rig).RetryPending();
                Application.DoEvents();
                Assert.Contains(store.Tables.Read(RebarXTables.PileTypes).Snapshot.Rows, r => r["Type"].Text == "P5");
                AssertZonesOfTypesOnly(store);
                Assert.Contains(store.Tables.Read(RebarXTables.LongitudinalZones).Snapshot.Rows, r => r["Type"].Text == "P5");
            });
        }

        [Fact]
        public void A_name_pasted_into_an_added_type_copies_no_zones()
        {
            var store = new Store();
            With(store, rig =>
            {
                var view = rig.Open(RebarXContent.PileTypesPage).Single();
                var grid = Grid(view);
                int row = grid.RowCount - 1;
                PressAdd(view, "Add pile type");
                grid.CurrentCell = grid.Rows[row].Cells["Type"];
                Assert.True(grid.PasteText("P2"));
                Application.DoEvents();
                Assert.Equal("P2", store.Tables.Read(RebarXTables.PileTypes).Snapshot.Rows[row]["Type"].Text);
                foreach (var schema in RebarXTables.All.Where(s => s.TableId.EndsWith("Zones")))
                    Assert.All(store.Tables.Read(schema).Snapshot.Rows, r => Assert.Equal("P1", r["Type"].Text));
                Assert.DoesNotContain(rig.Content.Content.Page(RebarXContent.PileTypesPage).Banners, b => b.Text.Contains("starts with"));
            });
        }

        [Fact]
        public void The_copy_banner_is_drawn_at_once_and_stays_across_Recognize_again()
        {
            With(new Store(), rig =>
            {
                bool Says() => rig.Content.Content.Page(RebarXContent.PileTypesPage).Banners.Any(b => b.Text.StartsWith("P2 starts with P1's"));
                var view = rig.Open(RebarXContent.PileTypesPage).Single();
                var grid = Grid(view);
                int row = grid.RowCount - 1;
                bool drawn = false;
                PressAdd(view, "Add pile type");
                rig.Context.Redrawn = () => drawn = Says();
                Type(grid, row, "Type", "P2");
                Assert.True(drawn);
                Press(RecognizeAgain(rig, RebarXContent.PileTypesPage));
                Assert.True(Says());
            });
        }

        [Fact]
        public void The_copy_banner_goes_with_a_Recognize_that_finds_no_such_type()
        {
            var store = new Store();
            With(store, rig =>
            {
                var view = rig.Open(RebarXContent.PileTypesPage).Single();
                var grid = Grid(view);
                PressAdd(view, "Add pile type");
                Type(grid, grid.RowCount - 2, "Type", "P2");
                Application.DoEvents();
                // Renamed in Excel, with no signal: only the new read shows it.
                store.Tables.SetCell(PileTables.Types, Sheet.HeaderRow + 2, "Type", CellValue.FromText("P9"));
                Press(RecognizeAgain(rig, RebarXContent.PileTypesPage));
                Assert.DoesNotContain(rig.Content.Content.Page(RebarXContent.PileTypesPage).Banners, b => b.Text.Contains("starts with"));
            });
        }

        [Fact]
        public void One_undo_takes_the_added_type_and_its_zones()
        {
            var store = new Store();
            With(store, rig =>
            {
                var view = rig.Open(RebarXContent.PileTypesPage).Single();
                var grid = Grid(view);
                int row = grid.RowCount - 1;
                PressAdd(view, "Add pile type");
                Type(grid, row, "Type", "P2");
                Application.DoEvents();
                Service(rig).Undo();
                Assert.Single(store.Tables.Read(RebarXTables.PileTypes).Snapshot.Rows);
                foreach (var schema in RebarXTables.All.Where(s => s.TableId.EndsWith("Zones")))
                    Assert.All(store.Tables.Read(schema).Snapshot.Rows, r => Assert.Equal("P1", r["Type"].Text));
            });
        }

        [Fact]
        public void A_name_pasted_while_Excel_is_busy_copies_no_zones()
        {
            var store = new Store();
            With(store, rig =>
            {
                var view = rig.Open(RebarXContent.PileTypesPage).Single();
                var grid = Grid(view);
                int row = grid.RowCount - 1;
                PressAdd(view, "Add pile type");
                store.Tables.FailNext(WriteOutcome.Busy);
                Type(grid, row, "Diameter", "1300");
                Assert.True(grid.EditorRows[row].IsNew);
                grid.CurrentCell = grid.Rows[row].Cells["Type"];
                Assert.True(grid.PasteText("P2"));
                while (Service(rig).Pending.Count > 0) Service(rig).RetryPending();
                Application.DoEvents();
                Assert.Equal("P2", store.Tables.Read(RebarXTables.PileTypes).Snapshot.Rows[row]["Type"].Text);
                foreach (var schema in RebarXTables.All.Where(s => s.TableId.EndsWith("Zones")))
                    Assert.All(store.Tables.Read(schema).Snapshot.Rows, r => Assert.Equal("P1", r["Type"].Text));
            });
        }

        private static readonly string[] LastPile = { "", "P1", "1018", "2010.8", "-2.5", CellValue.FromNumber(-20.575).ToString(), "", "", "PC1" };

        // A row's values as the grid holds them, in the table's order, up to Cap.
        private static string[] Held(TableEditor grid, int row) =>
            RebarXTables.Piles.Columns.Take(LastPile.Length).Select(c => grid.EditorRows[row][c.Header].ToString()).ToArray();

        private static string[] Stored(Store store, int row) =>
            RebarXTables.Piles.Columns.Take(LastPile.Length).Select(c => store.Tables.Read(RebarXTables.Piles).Snapshot.Rows[row][c.Header].ToString()).ToArray();

        private static string[] Pile(string name, string cutOff = "-2.5") => LastPile.Select((v, i) => i == 0 ? name : i == 4 ? cutOff : v).ToArray();

        private static void PressAdd(TableView view, string text) => Press(Descendants(view).OfType<Button>().Single(b => b.Name == "table.add" && b.Text == text));

        private static void OnPiles(Store store, System.Action<TableView, TableEditor, int> act) => With(store, rig =>
        {
            TableView piles = rig.Open(RebarXContent.PilesPage).Single();
            act(piles, Grid(piles), Grid(piles).RowCount - 1);
        });

        private static Store OneZoneEach()
        {
            var rows = TwoTypesRows();
            rows[PileTables.Longitudinal] = new[] { Sheet.Row("P1", 1, 9000, 12, 25), Sheet.Row("P2", 1, 6000, 8, 20) };
            return new Store(rows);
        }

        [Fact]
        public void Add_zone_on_empty_rings_follows_rename()
        {
            var store = TwoTypes();
            With(store, rig =>
            {
                var view = rig.Open(RebarXContent.CagePage)[2];
                rig.Content.ChooseCageType("P2");
                PressAdd(view, "Add zone");
                store.Tables.SetCell(PileTables.Types, Sheet.HeaderRow + 2, "Type", CellValue.FromText("P9"));
                store.Changed(PileTables.Types);
                rig.Context.RunPosted();
                Assert.Equal("P9", rig.Content.CageType);
                Assert.Equal(2, Grid(view).RowCount);
                Type(Grid(view), 0, LengthHeader, "1200");
                Assert.Contains("P9|1|1200", Stored(store, PileTables.Rings));
            });
        }

        [Fact]
        public void Add_zone_writes_one_copy_and_undo_takes_it_away()
        {
            var store = OneZoneEach();
            With(store, rig =>
            {
                var view = rig.Open(RebarXContent.CagePage)[0];
                var grid = Grid(view);
                PressAdd(view, "Add zone");
                Assert.Equal(new[] { "P1|1|9000", "P1|2|9000", "P2|1|6000" }, Stored(store, PileTables.Longitudinal));
                var saved = store.Tables.Read(RebarXTables.LongitudinalZones).Snapshot.Rows[1];
                Assert.Equal((12d, 25d), (saved["Count"].Number, saved["Bar"].Number));
                Application.DoEvents();
                Assert.Equal((1, LengthHeader), (grid.CurrentCell.RowIndex, grid.CurrentCell.OwningColumn.Name));
                Assert.Equal("2", grid.EditorRows[1][NoHeader].ToString());
                Assert.Equal("9,000–18,000", grid.Rows[1].Cells[RebarXDerived.SpanHeader].Value.ToString());
                rig.Content.ChooseCageType("P2");
                Assert.Equal(new[] { "P2|1" }, Shown(view));
                Assert.Equal(2, grid.RowCount);
                Assert.Equal(EditStatus.Written, Service(rig).Undo().Status);
                Assert.Equal(new[] { "P1|1|9000", "P2|1|6000" }, Stored(store, PileTables.Longitudinal));
            });
        }

        [Fact]
        public void Add_zone_on_empty_rings_waits_with_its_type()
        {
            var store = TwoTypes();
            With(store, rig =>
            {
                var view = rig.Open(RebarXContent.CagePage)[2];
                rig.Content.ChooseCageType("P2");
                PressAdd(view, "Add zone");
                Assert.Single(Stored(store, PileTables.Rings));
                Assert.Equal(2, Grid(view).RowCount);
                rig.Content.ChooseCageType("P1");
                Assert.Equal(2, Grid(view).RowCount);
                rig.Content.ChooseCageType("P2");
                Assert.Equal(2, Grid(view).RowCount);
                Type(Grid(view), 0, LengthHeader, "1200");
                Assert.Contains("P2|1|1200", Stored(store, PileTables.Rings));
            });
        }

        [Fact]
        public void Add_zone_refused_shows_why_and_keeps_no_copy()
        {
            var store = OneZoneEach();
            With(store, rig =>
            {
                var view = rig.Open(RebarXContent.CagePage)[0];
                store.Tables.FailNext(WriteOutcome.Conflict);
                PressAdd(view, "Add zone");
                Assert.Equal(2, Grid(view).RowCount);
                Assert.False(string.IsNullOrEmpty(Grid(view).CurrentCell.ErrorText));
                Assert.Equal(2, Stored(store, PileTables.Longitudinal).Length);
            });
        }

        [Fact]
        public void Add_zone_past_the_cage_is_written_and_warned()
        {
            var store = TwoTypes();
            var clock = new FakeScheduler();
            With(store, rig =>
            {
                var view = rig.Open(RebarXContent.CagePage)[0];
                rig.Context.RunPosted();
                PressAdd(view, "Add zone");
                Assert.Contains("P1|3|8000", Stored(store, PileTables.Longitudinal));
                clock.Elapse();
                rig.Context.RunPosted();
                Assert.Contains(rig.Content.Findings.Current.Findings, f => f.RuleId == "Z-01");
            }, make: WithScheduler(store, clock));
        }

        [Fact]
        public void Add_zone_copies_the_last_visible_zone_and_leaves_the_end_line_blank()
        {
            With(TwoTypes(), rig =>
            {
                var view = rig.Open(RebarXContent.CagePage)[0];
                var grid = Grid(view);
                PressAdd(view, "Add zone");
                Assert.Equal("8000", grid.EditorRows[2][LengthHeader].ToString());
                foreach (var column in grid.Schema.Columns.Skip(2))
                {
                    Assert.Equal(grid.EditorRows[1][column.Header], grid.EditorRows[2][column.Header]);
                    Assert.True(grid.EditorRows[3][column.Header].IsBlank);
                }
            });
        }

        [Fact]
        public void Add_copies_the_last_pile_but_not_its_name()
        {
            var store = new Store();
            OnPiles(store, (piles, grid, rows) =>
            {
                PressAdd(piles, "Add pile");
                Assert.Equal(Pile(""), Held(grid, rows));
                Assert.Equal((rows, PileName), (grid.CurrentCell.RowIndex, grid.CurrentCell.OwningColumn.Name));
                Assert.Equal(0, store.Tables.Calls);

                Type(grid, rows, PileName, "P99");
                Assert.Equal(1, store.Tables.Calls);
                Assert.Equal(Pile("P99"), Stored(store, rows));
            });
        }

        [Fact]
        public void A_value_typed_over_a_copied_one_is_kept()
        {
            var store = new Store();
            OnPiles(store, (piles, grid, rows) =>
            {
                PressAdd(piles, "Add pile");
                Type(grid, rows, RebarXTables.HeaderOf(PileTables.Piles, PileTables.CutOff), "-3");
                Assert.Equal(1, store.Tables.Calls);
                Assert.Equal(Pile("", "-3"), Stored(store, rows));
                Application.DoEvents();

                Type(grid, rows, PileName, "P99");
                Assert.Equal(2, store.Tables.Calls);
                Assert.Equal(Pile("P99", "-3"), Stored(store, rows));
            });
        }

        // Found by ChatGPT's review of #2152: clearing one copied value sent the rest as a pile with no name.
        [Fact]
        public void A_copied_value_cleared_before_anything_is_typed_sends_nothing()
        {
            var store = new Store();
            OnPiles(store, (piles, grid, rows) =>
            {
                PressAdd(piles, "Add pile");
                string toe = RebarXTables.HeaderOf(PileTables.Piles, PileTables.Toe);
                Type(grid, rows, toe, "");
                Assert.True(grid.EditorRows[rows][toe].IsBlank);
                Assert.Equal(0, store.Tables.Calls);

                Type(grid, rows, PileName, "P99");
                Assert.Equal(1, store.Tables.Calls);
                Assert.Equal(Pile("P99").Select((v, i) => i == 5 ? "" : v), Stored(store, rows));
            });
        }

        [Fact]
        public void Add_copies_a_pile_that_still_waits_for_Excel()
        {
            var store = new Store();
            OnPiles(store, (piles, grid, rows) =>
            {
                PressAdd(piles, "Add pile");
                store.Tables.FailNext(WriteOutcome.Busy);
                Type(grid, rows, RebarXTables.HeaderOf(PileTables.Piles, PileTables.CutOff), "-3");
                Assert.True(grid.EditorRows[rows].IsNew);

                PressAdd(piles, "Add pile");
                Assert.Equal(Pile("", "-3"), Held(grid, rows + 1));
            });
        }

        [Fact]
        public void Two_adds_give_two_copies()
        {
            var store = new Store();
            OnPiles(store, (piles, grid, rows) =>
            {
                PressAdd(piles, "Add pile");
                PressAdd(piles, "Add pile");
                Assert.Equal(new[] { Pile(""), Pile("") }, new[] { Held(grid, rows), Held(grid, rows + 1) });
                Assert.Equal((rows + 1, PileName), (grid.CurrentCell.RowIndex, grid.CurrentCell.OwningColumn.Name));
                Assert.Equal(0, store.Tables.Calls);
            });
        }

        [Fact]
        public void The_new_row_line_starts_empty()
        {
            var store = new Store();
            OnPiles(store, (piles, grid, rows) =>
            {
                Type(grid, rows, PileName, "P99");
                Assert.Equal(new[] { "P99", "", "", "", "", "", "", "", "" }, Stored(store, rows));
            });
        }

        [Fact]
        public void Add_zone_never_copies_a_refused_zone_of_another_type()
        {
            var store = OneZoneEach();
            With(store, rig =>
            {
                var view = rig.Open(RebarXContent.CagePage)[0];
                store.Tables.FailNext(WriteOutcome.Conflict);
                Type(Grid(view), 1, LengthHeader, "1200");
                Application.DoEvents();
                int underP1 = Grid(view).RowCount;
                rig.Content.ChooseCageType("P2");
                Application.DoEvents();
                Assert.Equal(underP1 - 1, Grid(view).RowCount);
                PressAdd(view, "Add zone");
                Assert.Equal(new[] { "P1|1|9000", "P2|1|6000", "P2|2|6000" }, Stored(store, PileTables.Longitudinal));
                rig.Content.ChooseCageType("P1");
                Assert.Equal(underP1, Grid(view).RowCount);
            });
        }

        [Fact]
        public void A_copy_refused_later_marks_no_zone_of_the_type_now_shown()
        {
            var store = OneZoneEach();
            With(store, rig =>
            {
                var view = rig.Open(RebarXContent.CagePage)[0];
                store.Tables.FailNext(WriteOutcome.Busy);
                PressAdd(view, "Add zone");
                rig.Content.ChooseCageType("P2");
                store.Tables.FailNext(WriteOutcome.Conflict);
                Service(rig).RetryPending();
                Application.DoEvents();
                Assert.Equal("", Grid(view).Rows[0].Cells[TypeHeader].ErrorText);
                Assert.NotEmpty(Grid(view).TableProblems);
                rig.Content.ChooseCageType("P1");
                Assert.Contains(Grid(view).Rows[1].Cells.Cast<DataGridViewCell>(), cell => cell.ErrorText.Contains("Error:"));
            });
        }

        [Fact]
        public void Deleting_a_type_takes_its_unwritten_zone_along()
        {
            var store = TwoTypes();
            With(store, rig =>
            {
                var view = rig.Open(RebarXContent.CagePage)[2];
                rig.Content.ChooseCageType("P2");
                PressAdd(view, "Add zone");
                store.Tables.DeleteRows(RebarXTables.PileTypes, new[] { new RowRef("P2", Sheet.HeaderRow + 2) });
                store.Changed(PileTables.Types);
                rig.Context.RunPosted();
                Assert.Equal("P1", rig.Content.CageType);
                store.Tables.SetCell(PileTables.Types, Sheet.HeaderRow + 1, "Type", CellValue.FromText("P2"));
                store.Changed(PileTables.Types);
                rig.Context.RunPosted();
                Application.DoEvents();
                Assert.Equal("P2", rig.Content.CageType);
                Assert.Equal(Shown(view).Length + 1, Grid(view).RowCount);
            });
        }

        [Fact]
        public void An_unwritten_zone_follows_a_rename_and_its_undo_in_todays_window()
        {
            var store = TwoTypes();
            With(store, rig =>
            {
                var view = rig.Open(RebarXContent.CagePage)[2];
                rig.Content.ChooseCageType("P2");
                PressAdd(view, "Add zone");
                Assert.Equal(EditStatus.Written, Service(rig).Submit(new EditBatch("Rename").Set(PileTables.Types,
                    new RowRef("P2", Sheet.HeaderRow + 2), "Type", CellValue.FromText("P9"))).Status);
                Application.DoEvents();
                Assert.Equal(("P9", 2), (rig.Content.CageType, Grid(view).RowCount));
                Assert.Equal(EditStatus.Written, Service(rig).Undo().Status);
                Application.DoEvents();
                Assert.Equal(("P2", 2), (rig.Content.CageType, Grid(view).RowCount));
                Type(Grid(view), 0, LengthHeader, "1200");
                Assert.Contains("P2|1|1200", Stored(store, PileTables.Rings));
            });
        }

        [Fact]
        public void Add_on_an_empty_Piles_gives_a_blank_row()
        {
            var store = new Store(PileTables.Piles);
            OnPiles(store, (piles, grid, rows) =>
            {
                Assert.Equal(0, rows);
                PressAdd(piles, "Add pile");
                Assert.All(Held(grid, 0), Assert.Empty);
            });
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Add_type_writes_zones_and_tells_where_they_came_from(bool diameterFirst)
        {
            var store = new Store();
            With(store, rig =>
            {
                var view = rig.Open(RebarXContent.PileTypesPage).Single();
                var grid = Grid(view);
                int row = grid.RowCount - 1;
                PressAdd(view, "Add pile type");
                if (diameterFirst)
                {
                    Type(grid, row, "Diameter", "1300");
                    Application.DoEvents();
                }
                Type(grid, row, "Type", "P2");
                Application.DoEvents();
                foreach (var schema in RebarXTables.All.Where(s => s.TableId.EndsWith("Zones")))
                {
                    var rows = store.Tables.Read(schema).Snapshot.Rows;
                    Assert.Contains(rows, r => r["Type"].Text == "P2");
                    Assert.Equal(rows.Count(r => r["Type"].Text == "P1"), rows.Count(r => r["Type"].Text == "P2"));
                }
                Assert.Contains(rig.Content.Content.Page(RebarXContent.PileTypesPage).Banners,
                    b => b.Text == "P2 starts with P1's bars and zones. Change them in Cage.");
                Type(grid, grid.RowCount - 1, "Type", "P3");
                Application.DoEvents();
                Assert.DoesNotContain(rig.Content.Content.Page(RebarXContent.PileTypesPage).Banners,
                    b => b.Text.Contains("starts with"));
            });
        }

        [Fact]
        public void Add_leaves_a_refused_spiral_length_blank()
        {
            var example = Example.Rows();
            example[PileTables.Spiral][0][2] = "abc";
            var store = new Store(example);
            With(store, rig =>
            {
                var view = rig.Open(RebarXContent.PileTypesPage).Single();
                var grid = Grid(view);
                int row = grid.RowCount - 1;
                PressAdd(view, "Add pile type");
                Type(grid, row, "Type", "P2");
                var rows = store.Tables.Read(RebarXTables.SpiralZones).Snapshot.Rows;
                Assert.Equal(4, rows.Count);
                Assert.True(rows[2]["Length"].IsBlank);
                Assert.Equal(rows[1]["Length"], rows[3]["Length"]);
            });
        }

        [Fact]
        public void Add_copies_the_last_type_but_not_its_name()
        {
            With(new Store(), rig =>
            {
                var view = rig.Open(RebarXContent.PileTypesPage).Single();
                var grid = Grid(view);
                int row = grid.RowCount - 1;
                PressAdd(view, "Add pile type");
                var columns = RebarXTables.PileTypes.Columns;
                Assert.True(grid.EditorRows[row][columns[0].Header].IsBlank);
                foreach (var column in columns.Skip(1))
                    Assert.Equal(grid.EditorRows[row - 1][column.Header], grid.EditorRows[row][column.Header]);
            });
        }
    }
}
