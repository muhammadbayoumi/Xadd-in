using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.window;
using Xunit;

namespace Window.Pages.Tests
{
    /// <summary>Which row is which after a new read, and where the user's place goes (#2098).</summary>
    public class TableRowsTests
    {
        private static readonly TableSchema Piles = Schema(new[] { "Pile" }, "Pile", "Type", "Easting", "Length");
        private static readonly TableSchema Zones = Schema(new[] { "Type", "Zone" }, "Type", "Zone", "Length");

        private static TableSchema Schema(string[] keys, params string[] headers) =>
            new TableSchema("t", "T", keys, headers.Select(h => new ColumnSpec(h, h == "Easting" || h == "Length" ? ColumnType.Number : ColumnType.Text, false)).ToArray(), new TableSheetLayout("T"));

        private sealed class Hasher : IContentHasher
        {
            public string Sha256Hex(string text) => text;
        }

        // A read as Excel gives it, under a header on sheet row 4: a text, a double, or null for a blank cell.
        private static TableSnapshot Read(TableSchema schema, params object[][] rows)
        {
            object[,] Block(object[][] cells)
            {
                var block = (object[,])Array.CreateInstance(typeof(object), new[] { cells.Length, cells[0].Length }, new[] { 1, 1 });
                for (int r = 0; r < cells.Length; r++) for (int c = 0; c < cells[r].Length; c++) block[r + 1, c + 1] = cells[r][c];
                return block;
            }
            object[] headers = schema.Columns.Select(c => (object)c.Header).ToArray();
            return TableReading.Read(schema, new RawTable("T", 4, headers.Length, Block(new[] { headers }), rows.Length, Block(rows), false), new Hasher());
        }

        // A pile as the first table writes it: its key, and an Easting of its own by its letter.
        private static object[] P(string key, double length = 1, string was = null) => new object[] { key, "T", (double)(was ?? key)[0], length };

        // A row as the second table writes it.
        private static object[] E(string key, double easting) => new object[] { key, null, easting, null };

        /// <summary>A window's table as far as rows go: what it holds, shows and waits for.</summary>
        private sealed class Held
        {
            private readonly TableSchema _schema;
            // The sheet's own columns: the schema's, or more.
            private readonly TableSchema _sheet;
            public List<TableEditorRow> Rows = new List<TableEditorRow>(), Before = new List<TableEditorRow>();
            public readonly HashSet<(TableEditorRow, string)> Waits = new HashSet<(TableEditorRow, string)>();
            private int _body;

            public Held(TableSchema schema, params object[][] rows) : this(schema, schema, rows) { }

            public Held(TableSchema schema, TableSchema sheet, object[][] rows)
            {
                _schema = schema;
                _sheet = sheet;
                Take(rows);
            }

            public void Take(params object[][] rows) => Take(_sheet, rows);

            public void Take(TableSchema sheet, object[][] rows)
            {
                TableSnapshot read = Window.Pages.Tests.TableRowsTests.Read(sheet, rows);
                TableEditorRow[] match = TableRows.Match(_schema, read, _body, Rows, (row, header) => Waits.Contains((row, header)));
                _body = read.BodyRowCount;
                Before = Rows;
                Rows = read.Rows.Select((r, i) =>
                {
                    TableEditorRow row = match[i] ?? new TableEditorRow(r.Key, r.SheetRow, new Dictionary<string, CellValue>(StringComparer.OrdinalIgnoreCase));
                    foreach (ColumnSpec column in _schema.Columns)
                        if (!Waits.Contains((row, column.Header))) row.Set(column.Header, sheet.FindColumn(column.Header) == null ? CellValue.Empty : r[column.Header]);
                    row.Key = r.Key;
                    row.SheetRow = r.SheetRow;
                    row.ReadFrom(r, read.Headers);
                    return row;
                }).ToList();
            }

            public TableEditorRow Wait(int row, string header, double value)
            {
                Rows[row].Set(header, CellValue.FromNumber(value));
                Waits.Add((Rows[row], header));
                return Rows[row];
            }
        }

        private static string At(Held held, TableEditorRow row) => row == null ? "none" : (row.Key.Length == 0 ? "blank" : row.Key) + "@" + row.SheetRow;

        public static IEnumerable<object[]> Places()
        {
            object[] Case(int on, string goes, bool same, params object[][] read) => new object[] { on, goes, same, read };
            yield return Case(1, "blank@6", true, P("A"), P(null, was: "B"), P("C"), P("D"));
            yield return Case(1, "blank@6", false, P("A"), P(null, 9, "B"), P("C"), P("D"));
            yield return Case(1, "Z@6", false, P("A"), P("Z", was: "B"), P("C"), P("D"));
            yield return Case(1, "C@6", false, P("A"), P("C"), P("D"));
            yield return Case(2, "D@7", false, P("A"), P("B"), P("D"));
            yield return Case(3, "C@7", false, P("A"), P("B"), P("C"));
            yield return Case(2, "D@6", false, P("B"), P("D"));
            yield return Case(2, "Y@7", false, P("W"), P("X"), P("Y"));
            yield return Case(1, "B@7", true, P("D"), P("C"), P("B"), P("A"));
            // A stands in B's place, and the user was never on it.
            yield return Case(1, "C@7", false, P("D"), P("A"), P("C"));
        }

        [Theory]
        [MemberData(nameof(Places))]
        public void The_users_place_goes_to(int on, string goes, bool same, object[][] read)
        {
            var held = new Held(Piles, P("A"), P("B"), P("C"), P("D"));
            TableEditorRow current = held.Rows[on];
            int sheetRow = current.SheetRow;
            held.Take(read);

            TableEditorRow now = TableRows.Current(current, sheetRow, held.Before, held.Rows, held.Before, null, out bool still);

            Assert.Equal((goes, same), (At(held, now), still));
            Assert.Equal(same, ReferenceEquals(current, now));
        }

        [Fact]
        public void A_hidden_row_gives_its_place_to_the_nearest_shown_and_none_shown_gives_none()
        {
            var held = new Held(Piles, P("A"), P("B"), P("C"), P("D"));
            TableEditorRow b = held.Rows[1];
            List<TableEditorRow> all = held.Rows;

            Assert.Same(all[2], TableRows.Current(b, 6, all, all.Where(r => r != b).ToList(), all, null, out bool same));
            Assert.False(same);
            var others = new Held(Piles, P("W"));
            others.Rows[0].SheetRow = 60;
            Assert.Null(TableRows.Current(b, 6, all, others.Rows, all.Concat(others.Rows).ToList(), null, out same));
        }

        [Fact]
        public void The_new_row_line_is_no_row_to_go_to_but_keeps_its_own_cursor()
        {
            var held = new Held(Piles, P("A"), P("B"), P("C"), P("D"));
            var line = new TableEditorRow(string.Empty, 0, new Dictionary<string, CellValue>(StringComparer.OrdinalIgnoreCase));
            List<TableEditorRow> before = held.Rows.Append(line).ToList(), now = held.Rows.Take(3).Append(line).ToList();

            Assert.Same(held.Rows[2], TableRows.Current(held.Rows[3], 8, before, now, before, line, out _));
            Assert.Same(line, TableRows.Current(line, 0, before, now, before, line, out bool same));
            Assert.True(same);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_cleared_key_is_the_same_row_also_while_another_cell_of_it_waits(bool waits)
        {
            var held = new Held(Piles, P("A"), new object[] { "B", "T", 2.0, 1.0 }, P("C"));
            TableEditorRow b = held.Rows[1];
            if (waits) held.Wait(1, "Easting", 7);
            else b.Set("Easting", CellValue.FromNumber(7));
            held.Take(P("A"), new object[] { null, "T", 2.0, 1.0 }, P("C"));
            Assert.Equal(waits, ReferenceEquals(b, held.Rows[1]));
        }

        [Fact]
        public void Another_row_in_the_place_of_a_deleted_one_takes_none_of_its_waits()
        {
            var held = new Held(Piles, P("A"), P("B"), P("C"));
            TableEditorRow b = held.Wait(1, "Length", 77);
            held.Take(P("A"), new object[] { null, "X", 5.0, 6.0 }, P("C"));
            Assert.DoesNotContain(b, held.Rows);
            Assert.Equal(CellValue.FromNumber(6), held.Rows[1]["Length"]);
        }

        public static IEnumerable<object[]> Waiting()
        {
            object[][] blanks = { E("A", 1), E(null, 2), E(null, 3), E("D", 4) };
            object[] Case(object[][] before, int waits, int goes, params object[][] read) => new object[] { before, waits, goes, read };
            yield return Case(blanks, 1, 2, E("A", 1), E("N", 8), E(null, 2), E(null, 3), E("D", 4));
            yield return Case(blanks, 1, 2, E("A", 1), E(null, 3), E(null, 2), E("D", 4));
            yield return Case(blanks, 1, -1, E("A", 1), E(null, 3), E("D", 4));
            yield return Case(blanks, 1, 1, E("A", 1), E(null, 5), E(null, 3), E("D", 4));
            yield return Case(blanks, 1, 1, E("A", 1), new object[] { null, null, 2.0, 77.0 }, E(null, 3), E("D", 4));
            yield return Case(new[] { E("A", 1), E(null, 2), E(null, 2), E("D", 4) }, 2, 1, E(null, 2), E(null, 2), E("D", 4));
            yield return Case(new[] { E("A", 1), E("B", 2), E("B", 3), E("D", 4) }, 2, 3, E("A", 1), E("N", 8), E("B", 2), E("B", 3), E("D", 4));
            // The name is shared in the new read only.
            yield return Case(new[] { E("A", 1), E("B", 2), E("D", 4) }, 1, 2, E("A", 1), E("B", 8), E("B", 2), E("D", 4));
            yield return Case(new[] { E("A", 1), E("B", 2), E(null, 3), E("D", 4) }, 1, -1, E("A", 1), E(null, 3), E("D", 4));
        }

        [Theory]
        [MemberData(nameof(Waiting))]
        public void A_waiting_value_stays_with_its_own_row(object[][] before, int waits, int goes, object[][] read)
        {
            var held = new Held(Piles, before);
            List<TableEditorRow> were = held.Rows;
            TableEditorRow row = held.Wait(waits, "Length", 77);
            held.Take(read);
            Assert.Equal(goes, held.Rows.IndexOf(row));
            // Every row but the one that waits, and that the read still has, goes on as it was.
            foreach (TableEditorRow other in held.Rows.Where(r => r != row))
                Assert.Equal(were.Any(w => w != row && w["Easting"] == other["Easting"]), were.Contains(other));
        }

        public static IEnumerable<object[]> Untold()
        {
            object[] Case(object[][] before, int waits, int goes, params object[][] read) => new object[] { before, waits, goes, read };
            // One of two alike is gone, and nothing says which.
            yield return Case(new[] { E("B", 2), E("B", 3), E("D", 4) }, 0, -1, E("B", 3), E("D", 4));
            yield return Case(new[] { E(null, 2), E(null, 2), E("D", 4) }, 0, -1, E(null, 2), E("D", 4));
            yield return Case(new[] { E(null, 2), E(null, 2), E("D", 4) }, 1, -1, E(null, 2), E(null, 5), E("D", 4));
            // Another row in its place: a row more in the table, or a name of its own.
            yield return Case(new[] { E("A", 1), E(null, 2) }, 1, -1, E("A", 1), E(null, 8), E("D", 4));
            yield return Case(new[] { E("A", 1), E(null, 2) }, 1, -1, E("A", 1), E("Z", 9));
            // A name cleared: a cell that waits may differ, and no other may, not even as a blank.
            yield return Case(new[] { E("A", 1), E("B", 2) }, 1, 1, E("A", 1), new object[] { null, null, 2.0, 8.0 });
            yield return Case(new[] { E("A", 1), new object[] { "B", "T", 2.0, null } }, 1, -1, E("A", 1), new object[] { null, "T", null, null });
            // Not where the row still stands, twice.
            yield return Case(new[] { E("A", 1), E("B", 2) }, 1, -1, E("A", 1), E(null, 2), E("B", 2), E("B", 2));
        }

        [Theory]
        [MemberData(nameof(Untold))]
        public void A_waiting_value_goes_to_no_row_that_may_be_another(object[][] before, int waits, int goes, object[][] read)
        {
            var held = new Held(Piles, before);
            TableEditorRow row = held.Wait(waits, "Length", 77);
            held.Take(read);
            Assert.Equal(goes, held.Rows.IndexOf(row));
        }

        [Fact]
        public void The_users_own_column_tells_two_rows_apart_and_a_column_more_tells_none()
        {
            TableSchema wider = Schema(new[] { "Pile" }, "Pile", "Type", "Easting", "Length", "Mine");
            object[] Own(string key, double easting, string mine) => new object[] { key, null, easting, null, mine };
            var held = new Held(Piles, wider, new[] { Own(null, 2, "x"), Own(null, 2, "y") });
            TableEditorRow row = held.Wait(0, "Length", 77);
            held.Take(Own(null, 2, "y"), Own(null, 2, "x"));
            Assert.Same(row, held.Rows[1]);

            held = new Held(Piles, E("A", 1), E("B", 2));
            row = held.Wait(1, "Length", 77);
            held.Take(wider, new[] { Own("A", 1, null), Own(null, 2, "z") });
            Assert.DoesNotContain(row, held.Rows);
        }

        [Fact]
        public void Rows_that_hold_the_same_go_by_the_sheets_order_however_the_window_holds_them()
        {
            var held = new Held(Piles, E(null, 2), E(null, 2), E("D", 4));
            TableEditorRow row = held.Wait(1, "Length", 77);
            held.Rows.Reverse();
            held.Take(E("N", 8), E(null, 2), E(null, 2), E("D", 4));
            Assert.Same(row, held.Rows[2]);
        }

        [Fact]
        public void A_name_the_window_typed_and_Excel_holds_now_leaves_the_user_on_the_row()
        {
            var held = new Held(Piles, E("A", 1), E(null, 2));
            TableEditorRow row = held.Rows[1];
            row.Set("Pile", CellValue.FromText("K"));
            held.Take(E("A", 1), E("K", 9));
            Assert.Same(row, held.Rows[1]);
        }

        [Theory]
        [InlineData(2)]
        [InlineData(3)]
        public void An_added_row_is_the_one_with_its_values_where_another_has_its_name(double easting)
        {
            var held = new Held(Piles, E("A", 1), E("B", 2));
            TableEditorRow b = held.Wait(1, "Length", 77);
            var added = new TableEditorRow(string.Empty, 0, new Dictionary<string, CellValue>(StringComparer.OrdinalIgnoreCase) { ["Pile"] = CellValue.FromText("B"), ["Easting"] = CellValue.FromNumber(5) });
            held.Rows.Insert(0, added);
            held.Take(E("A", 1), E("B", easting), E("B", 5));
            Assert.Same(added, held.Rows[2]);
            Assert.Equal(easting == 2, held.Rows.Contains(b));
        }

        [Fact]
        public void A_part_of_a_key_that_waits_is_no_other_zones()
        {
            var held = new Held(Zones, new object[] { "P", "1", 5.0 });
            TableEditorRow row = held.Rows[0];
            row.Set("Type", CellValue.FromText("Q"));
            held.Waits.Add((row, "Type"));
            held.Take(new object[] { "S", null, 5.0 });
            Assert.DoesNotContain(row, held.Rows);
        }

        [Fact]
        public void A_zone_is_the_same_with_a_part_of_its_key_cleared_and_not_with_the_other_changed()
        {
            foreach (string zone in new[] { "1", "2" })
            {
                var held = new Held(Zones, new object[] { "P1", "1", 5.0 }, new object[] { "P2", "1", 6.0 });
                TableEditorRow first = held.Rows[0];
                held.Take(new object[] { null, zone, 5.0 }, new object[] { "P2", "1", 6.0 });
                Assert.Equal(zone == "1", ReferenceEquals(first, held.Rows[0]));
            }
        }

        [Fact]
        public void A_zone_is_the_same_with_one_part_of_its_key_waiting_and_the_other_cleared()
        {
            var held = new Held(Zones, new object[] { "P1", "1", 5.0 }, new object[] { "P2", "1", 6.0 });
            TableEditorRow first = held.Rows[0];
            first.Set("Zone", CellValue.FromText("2"));
            held.Waits.Add((first, "Zone"));
            held.Take(new object[] { null, "1", 5.0 }, new object[] { "P2", "1", 6.0 });
            Assert.Same(first, held.Rows[0]);
        }

        // The first value under a column that the table lacked brings the column (#2643). The user is on the row still, with or without a name.
        [Fact]
        public void A_row_is_the_same_once_its_value_brought_a_column_of_the_products()
        {
            TableSchema old = Schema(new[] { "Pile" }, "Pile", "Type", "Easting");
            var held = new Held(Piles, old, new[] { new object[] { null, null, 1.0 }, new object[] { null, null, 2.0 } });
            TableEditorRow[] were = held.Rows.ToArray();
            were[1].Set("Length", CellValue.FromNumber(77));
            held.Take(Piles, new[] { new object[] { null, null, 1.0, null }, new object[] { null, null, 2.0, 77.0 } });
            Assert.Equal(were, held.Rows);

            // Then its name is cleared, and nothing else.
            held = new Held(Piles, old, new[] { new object[] { "A", null, 1.0 } });
            were = held.Rows.ToArray();
            held.Take(Piles, new[] { new object[] { null, null, 1.0, null } });
            Assert.Equal(were, held.Rows);
        }

        [Fact]
        public void Rows_without_a_key_are_not_told_by_their_place_when_the_columns_are_others()
        {
            var held = new Held(Piles, E("A", 1), E(null, 2), E(null, 3));
            TableEditorRow waits = held.Wait(1, "Length", 77);
            TableSchema wider = Schema(new[] { "Pile" }, "Pile", "Type", "Easting", "Length", "Mine");
            TableSnapshot read = Read(wider, new object[] { "A", null, 1.0, null, null }, new object[] { null, null, 3.0, null, "x" }, new object[] { null, null, 2.0, null, null });
            TableEditorRow[] match = TableRows.Match(Piles, read, 3, held.Rows, (row, header) => row == waits && header == "Length");
            Assert.Same(held.Rows[0], match[0]);
            Assert.DoesNotContain(waits, match);
        }

        [Fact]
        public void A_key_cleared_and_then_typed_again_leaves_the_user_on_the_row()
        {
            var held = new Held(Piles, P("A"), P("B"), P("C"));
            TableEditorRow b = held.Rows[1];
            held.Take(P("A"), P(null, was: "B"), P("C"));
            held.Take(P("A"), P("B"), P("C"));
            TableEditorRow now = TableRows.Current(b, 6, held.Before, held.Rows, held.Before, null, out _);
            Assert.Equal("B@6", At(held, now));
        }

        [Fact]
        public void A_row_the_window_added_is_the_one_the_read_holds_under_its_key()
        {
            var held = new Held(Piles, P("A"));
            var added = new TableEditorRow(string.Empty, 0, new Dictionary<string, CellValue>(StringComparer.OrdinalIgnoreCase) { ["Pile"] = CellValue.FromText("N") });
            held.Rows.Add(added);
            held.Take(P("A"), P("N"));
            Assert.Same(added, held.Rows[1]);
        }
    }
}
