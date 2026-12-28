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
