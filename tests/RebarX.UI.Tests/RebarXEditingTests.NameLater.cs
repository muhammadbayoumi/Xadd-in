using System.Linq;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using Xunit;

namespace RebarX.UI.Tests
{
    public partial class RebarXEditingTests
    {
        /// <summary>#1925: a row's name typed or changed after its other values leaves the cursor where Tab put it.</summary>
        public partial class FirstPile
        {
            [Theory]
            [InlineData(RebarXContent.PileTypesPage, PileTables.Types, PileTables.Diameter, "1200", "1300", "7|1300")]
            [InlineData(RebarXContent.PileTypesPage, PileTables.Types, PileTables.CageLength, "12000", "1300", "7|1300||12000")]
            [InlineData(RebarXContent.PilesPage, PileTables.Piles, PileTables.X, "5", "101", "7|101|5")]
            [InlineData(RebarXContent.PileCapsPage, PileTables.Caps, PileTables.Thickness, "900", "800", "7|800")]
            public void A_name_typed_after_another_value_keeps_the_next_value_out_of_it(string page, string table, string first, string value, string next, string row)
            {
                WithEmptyProject((rig, store) =>
                {
                    TableEditor grid = OnNewRow(rig, page, table, first);
                    int at = grid.CurrentCell.RowIndex, before = Filled(store, grid.Schema).Length;
                    TypeRow(rig, value);
                    GoTo(rig, grid, at, 0);
                    TypeRow(rig, "7");
                    Assert.Equal((at, 1), (grid.CurrentCell.RowIndex, grid.CurrentCell.ColumnIndex));
                    TypeRow(rig, next);
                    Assert.Equal(new[] { row }, Filled(store, grid.Schema).Skip(before));
                });
            }

            // The row is the one being typed still, so what is not typed yet is not marked (#1916).
            [Fact]
            public void A_row_named_after_another_value_is_judged_when_it_is_left()
            {
                var clock = new FakeScheduler();
                WithEmptyProject((rig, store) =>
                {
                    TableEditor types = AddFirstType(rig);
                    GoTo(rig, types, 0, 1);
                    TypeRow(rig, "1200");
                    GoTo(rig, types, 0, 0);
                    TypeRow(rig, "101");
                    Checked(rig, clock);
                    Assert.Empty(Marks(types));

                    TabToTheNextRow(rig, types);
                    Checked(rig, clock);
                    Assert.Equal(new[] { "Cage length: Error: Cage length is empty, so 101 isn't drawn." }, Marks(types));
                }, clock);
            }

            [Fact]
            public void A_filled_row_s_name_typed_again_keeps_the_cursor()
            {
                WithEmptyProject((rig, store) =>
                {
                    TableEditor grid = AddFirstType(rig);
                    TypeRow(rig, "101", "1200", "75", "12000");
                    grid.CurrentCell = grid.Rows[0].Cells[0];
                    TypeRow(rig, "102", "1300");
                    Assert.Equal((0, 2), (grid.CurrentCell.RowIndex, grid.CurrentCell.ColumnIndex));
                    Assert.Equal(new[] { "102|1300|75|12000" }, Filled(store, RebarXTables.PileTypes));
                });
            }

            [Theory]
            [InlineData(PileTables.Longitudinal, PileTables.Bar, "101|1|12000|20|25")]
            [InlineData(PileTables.Spiral, PileTables.Pitch, "101|1|12000|20|25")]
            [InlineData(PileTables.Rings, PileTables.Spacing, "101|1|12000|20|25")]
            public void A_zone_s_last_value_typed_first_keeps_the_others_in_their_cells(string table, string last, string row)
            {
                WithEmptyProject((rig, store) =>
                {
                    AddFirstType(rig);
                    TypeRow(rig, "101", "1200", "75", "12000");
                    GoToCage(rig);
                    TabInto(rig, table);
                    TableEditor grid = FocusedGrid(rig);
                    int at = grid.CurrentCell.RowIndex, start = grid.CurrentCell.ColumnIndex;
                    grid.CurrentCell = grid.Rows[at].Cells[RebarXTables.HeaderOf(table, last)];
                    TypeRow(rig, "25");
                    GoTo(rig, grid, at, start);
                    TypeRow(rig, "12000", "20");
                    Assert.Equal(row, Filled(store, grid.Schema).Single());
                });
            }

            // The rows that hold a value, without the blank columns at their end: a column added later changes none of them.
            private static string[] Filled(Store store, TableSchema schema) =>
                Rows(store, schema).Select(r => r.TrimEnd('|')).Where(r => r.Length > 0).ToArray();

            // A click on the cell, whichever table Tab went on to.
            private static void GoTo(Rig rig, TableEditor grid, int row, int column)
            {
                grid.Focus();
                grid.CurrentCell = grid.Rows[row].Cells[column];
                Pump(rig);
            }

            // The page's grid with the cursor in its new row, on the column.
            private static TableEditor OnNewRow(Rig rig, string page, string table, string column)
            {
                rig.Context.OpenPage(page);
                Pump(rig);
                TableEditor grid = Descendants(rig.Form).OfType<TableEditor>().Single(g => g.Schema.TableId == table && g.Parent.Visible);
                ((TableView)grid.Parent).GoToNewRowLine();
                Pump(rig);
                GoTo(rig, grid, grid.CurrentCell.RowIndex, grid.Columns[RebarXTables.HeaderOf(table, column)].Index);
                return grid;
            }
        }
    }
}
