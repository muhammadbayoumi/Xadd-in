using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.rebarx.ui;
using mbiXaddin.PlatformBridge;
using Xunit;

namespace Modules.Tests
{
    /// <summary>
    /// The host's plan for one write, insert or delete on an Excel table, made from the table as it was read just before:
    /// SH-4's write half (#139; #1277 part 1, #1278). The COM store only carries the plan out.
    /// </summary>
    public class TableWriteMapTests
    {
        private sealed class TextHasher : IContentHasher
        {
            public string Sha256Hex(string text) => text;
        }

        private static readonly TableSchema Caps = RebarXTables.PileCaps;
        private static readonly string Cap = Caps.Columns[0].Header;
        private static readonly string Thickness = Caps.Columns[1].Header;

        private static object[,] Block(params object[][] rows)
        {
            var block = (object[,])Array.CreateInstance(typeof(object), new[] { rows.Length, rows[0].Length }, new[] { 1, 1 });
            for (int r = 0; r < rows.Length; r++)
                for (int c = 0; c < rows[r].Length; c++)
                    block[r + 1, c + 1] = rows[r][c];
            return block;
        }

        // The table at header row 4, as the store reads it again before a write; a user's own column "Notes" comes first,
        // so a column is found by its header, never by the schema's order.
        private static ReadResult Read(params object[][] body) =>
            ReadWith(new object[] { "Notes", " " + Thickness.ToUpperInvariant() + " ", Cap }, body);

        // The table at header row 4 under the given headers.
        private static ReadResult ReadWith(object[] headers, params object[][] body)
        {
            var raw = new RawTable(Caps.DefaultName, 4, headers.Length, Block(headers), body.Length, body.Length == 0 ? null : Block(body),
                                   body.Length == 0 ? null : (object)false);
            return TableReadMap.From(new ExcelTableRead(ExcelTableReadStatus.Read, raw, "RebarX Pile caps"), Caps, new TextHasher());
        }

        private static ReadResult TwoCaps() => Read(new object[] { null, 1200.0, "C1" }, new object[] { "x", 900.0, "C2" });

        private static CellWrite Set(string key, int sheetRow, string header, double expected, double value) =>
            new CellWrite(new RowRef(key, sheetRow), header, CellValue.FromNumber(expected), CellValue.FromNumber(value));

        [Fact]
        public void Write_FindsTheColumnByHeader()
        {
            TableWritePlan plan = TableWriteMap.Write(TwoCaps(), Caps, new[] { Set("C2", 6, Thickness, 900.0, 1000.0) });

            Assert.Null(plan.Refusal);
            TableCellWrite cell = Assert.Single(plan.Cells);
            Assert.Equal(2, cell.BodyRow);
            Assert.Equal(2, cell.Column);
            Assert.Equal(1000.0, cell.Value2);
        }

        [Fact]
        public void Write_RowMoved_IsMoved()
        {
            // A sort put C2 on row 5 and C1 on row 6; the window still holds C1 at row 5.
            ReadResult sorted = Read(new object[] { "x", 900.0, "C2" }, new object[] { null, 1200.0, "C1" });

            TableWritePlan plan = TableWriteMap.Write(sorted, Caps, new[] { Set("C1", 5, Thickness, 1200.0, 1300.0) });

            Assert.Equal(WriteOutcome.Moved, plan.Refusal.Outcome);
            Assert.Empty(plan.Cells);
        }

        [Fact]
        public void Write_CellChangedSinceRead_IsConflict()
        {
            TableWritePlan plan = TableWriteMap.Write(TwoCaps(), Caps, new[]
            {
                Set("C1", 5, Thickness, 1200.0, 1250.0),
                Set("C2", 6, Thickness, 850.0, 1000.0),
            });

            Assert.Equal(WriteOutcome.Conflict, plan.Refusal.Outcome);
            Assert.Empty(plan.Cells);
        }

        [Fact]
        public void Write_TableGone_IsMissing()
        {
            ReadResult gone = TableReadMap.From(new ExcelTableRead(ExcelTableReadStatus.Missing, null, null), Caps, new TextHasher());

            TableWritePlan write = TableWriteMap.Write(gone, Caps, new[] { Set("C1", 5, Thickness, 1200.0, 1300.0) });
            TableWritePlan delete = TableWriteMap.Delete(gone, Caps, new[] { new RowRef("C1", 5) });
            TableWritePlan closed = TableWriteMap.Write(TableReadMap.Closed, Caps, new[] { Set("C1", 5, Thickness, 1200.0, 1300.0) });
            TableWritePlan column = TableWriteMap.Write(TwoCaps(), Caps, new[] { Set("C1", 5, "Width", 1200.0, 1300.0) });

            Assert.Equal(WriteOutcome.Missing, write.Refusal.Outcome);
            Assert.Contains(Caps.DefaultName, write.Refusal.Detail);
            Assert.Equal(WriteOutcome.Missing, delete.Refusal.Outcome);
            Assert.Equal(WriteOutcome.Missing, closed.Refusal.Outcome);
            Assert.Equal(WriteOutcome.Missing, column.Refusal.Outcome);
        }

        [Fact]
        public void Insert_IntoEmptyTable_TakesTheInsertRow()
        {
            var row = new Dictionary<string, CellValue>
            {
                [Cap] = CellValue.FromText("C9"),
                [Thickness] = CellValue.FromNumber(1500.0),
                ["Width"] = CellValue.FromNumber(3.0),
            };

            TableWritePlan plan = TableWriteMap.Insert(Read(), Caps, 0, new[] { row, row });

            Assert.Null(plan.Refusal);
            Assert.Equal(2, plan.Inserts.Count);
            // The first row is added with no position (AtEnd), the call that fills an empty table's insert row (8cf0da8d).
            TableRowInsert first = plan.Inserts[0];
            Assert.True(first.AtEnd);
            Assert.True(plan.Inserts[1].AtEnd);
            // Only the columns given are written, so a calculated column keeps its formula; a header the table lacks is dropped.
            Assert.Equal(new[] { 2, 3 }, first.Cells.Select(c => c.Column).OrderBy(c => c).ToArray());
            Assert.Equal("'C9", first.Cells.Single(c => c.Column == 3).Value2);
            Assert.Equal(new[] { 5, 6 }, plan.Inserted.Select(r => r.SheetRow).ToArray());
            Assert.Equal("C9", plan.Inserted[0].Key);
        }

        [Fact]
        public void Insert_OnATableGoneOrRefused_IsRefusedNotThrown()
        {
            ReadResult gone = TableReadMap.From(new ExcelTableRead(ExcelTableReadStatus.Missing, null, null), Caps, new TextHasher());
            var row = new Dictionary<string, CellValue> { [Cap] = CellValue.FromText("C3") };

            TableWritePlan missing = TableWriteMap.Insert(gone, Caps, 0, new[] { row });
            TableWritePlan busy = TableWriteMap.Insert(TableReadMap.Refused(ExcelRefusals.Suspended), Caps, 0, new[] { row });

            Assert.Equal(WriteOutcome.Missing, missing.Refusal.Outcome);
            Assert.Contains(Caps.DefaultName, missing.Refusal.Detail);
            Assert.Empty(missing.Inserts);
            Assert.Equal(WriteOutcome.Busy, busy.Refusal.Outcome);
        }

        // ---- A column of the product's that the table lacks, as in a project made before it (#2643)

        private static CellWrite SetNew(string key, int sheetRow, CellValue expected, CellValue value) => new CellWrite(new RowRef(key, sheetRow), Thickness, expected, value);

        [Fact]
        public void Write_brings_a_missing_column_once_behind_the_tables_own()
        {
            ReadResult read = ReadWith(new object[] { Cap, "Notes" }, new object[] { "C1", null }, new object[] { "C2", "x" });
            TableWritePlan plan = TableWriteMap.Write(read, Caps, new[] { SetNew("C1", 5, CellValue.Empty, CellValue.FromNumber(900.0)), SetNew("C2", 6, CellValue.Empty, CellValue.FromNumber(1000.0)) });

            Assert.Null(plan.Refusal);
            Assert.Equal(new[] { Thickness }, plan.NewColumns.Select(c => c.Header));
            Assert.Equal(new (int, int, object)[] { (1, 3, 900.0), (2, 3, 1000.0) }, plan.Cells.Select(c => (c.BodyRow, c.Column, c.Value2)));
            Assert.Empty(TableWriteMap.Write(TwoCaps(), Caps, new[] { Set("C2", 6, Thickness, 900.0, 1000.0) }).NewColumns);
        }

        // Each value has the place of its own column, whichever comes first.
        [Fact]
        public void Two_missing_columns_stand_side_by_side_in_the_order_of_their_values()
        {
            TableSchema settings = RebarXTables.Settings;
            string[] headers = settings.Columns.Select(c => c.Header).ToArray();
            var raw = new RawTable(settings.DefaultName, 4, 2, Block(new object[] { headers[0], "Notes" }), 1, Block(new object[] { null, "x" }), false);
            ReadResult read = TableReadMap.From(new ExcelTableRead(ExcelTableReadStatus.Read, raw, "Settings"), settings, new TextHasher());
            CellWrite Sets(string header, double value) => new CellWrite(new RowRef("", 5), header, CellValue.Empty, CellValue.FromNumber(value));

            TableWritePlan plan = TableWriteMap.Write(read, settings, new[] { Sets(headers[2], 2.0), Sets(headers[1], 1.0), Sets(headers[0], 7.0) });
            Assert.Null(plan.Refusal);
            Assert.Equal(new[] { headers[2], headers[1] }, plan.NewColumns.Select(c => c.Header));
            Assert.Equal(new[] { (3, 2.0), (4, 1.0), (1, 7.0) }, plan.Cells.Select(c => (c.Column, (double)c.Value2)));

            TableWritePlan row = TableWriteMap.Insert(read, settings, 1, new[] { new Dictionary<string, CellValue> { [headers[1]] = CellValue.FromNumber(1.0), [headers[2]] = CellValue.FromNumber(2.0) } });
            Assert.Equal(new[] { (3, 1.0), (4, 2.0) }, row.Inserts.Single().Cells.Select(c => (c.Column, (double)c.Value2)));
        }

        [Fact]
        public void Write_brings_no_column_for_a_blank_value_nor_with_a_refusal()
        {
            ReadResult read = ReadWith(new object[] { Cap }, new object[] { "C1" });
            TableWritePlan blank = TableWriteMap.Write(read, Caps, new[] { SetNew("C1", 5, CellValue.Empty, CellValue.FromText(" ")) });
            Assert.Null(blank.Refusal);
            Assert.Empty(blank.NewColumns);
            Assert.Empty(blank.Cells);

            WriteOutcome Outcome(ReadResult of, params CellWrite[] writes)
            {
                TableWritePlan plan = TableWriteMap.Write(of, Caps, writes);
                Assert.Empty(plan.NewColumns);
                return plan.Refusal.Outcome;
            }
            Assert.Equal(WriteOutcome.Conflict, Outcome(read, SetNew("C1", 5, CellValue.FromNumber(900.0), CellValue.FromNumber(1000.0))));
            Assert.Equal(WriteOutcome.Missing, Outcome(read, SetNew("C1", 5, CellValue.Empty, CellValue.FromNumber(1.0)), new CellWrite(new RowRef("C1", 5), "Grout", CellValue.Empty, CellValue.FromText("C40"))));

            // Without the key column no row is known from another.
            Assert.Equal(WriteOutcome.Missing, Outcome(ReadWith(new object[] { Thickness }, new object[] { 900.0 }), new CellWrite(new RowRef("", 5), Cap, CellValue.Empty, CellValue.FromText("C1"))));
        }

        [Fact]
        public void Insert_brings_the_columns_of_its_values_and_drops_what_the_product_does_not_know()
        {
            ReadResult read = ReadWith(new object[] { "Notes", Cap });
            TableWritePlan plan = TableWriteMap.Insert(read, Caps, 0, new[]
            {
                new Dictionary<string, CellValue> { [Cap] = CellValue.FromText("C1"), [Thickness] = CellValue.Empty, ["Grout"] = CellValue.FromText("C40") },
                new Dictionary<string, CellValue> { [Thickness] = CellValue.FromNumber(900.0), [Cap] = CellValue.FromText("C2") },
            });

            Assert.Equal(new[] { Thickness }, plan.NewColumns.Select(c => c.Header));
            Assert.Equal(new[] { "2", "2 3" }, plan.Inserts.Select(i => string.Join(" ", i.Cells.Select(c => c.Column).OrderBy(c => c))));
            Assert.Equal(new[] { "C1", "C2" }, plan.Inserted.Select(r => r.Key));
            Assert.Empty(TableWriteMap.Insert(read, Caps, 0, new[] { new Dictionary<string, CellValue> { [Cap] = CellValue.FromText("C1"), [Thickness] = CellValue.Empty } }).NewColumns);
        }

        [Fact]
        public void Insert_LeavesABlankValueUnwritten_SoACalculatedColumnKeepsItsFormula()
        {
            var row = new Dictionary<string, CellValue>
            {
                [Cap] = CellValue.FromText("C3"),
                ["Notes"] = CellValue.Empty,
                [Thickness] = CellValue.FromText("  "),
            };

            TableWritePlan plan = TableWriteMap.Insert(TwoCaps(), Caps, 2, new[] { row });

            TableCellWrite cell = Assert.Single(Assert.Single(plan.Inserts).Cells);
            Assert.Equal(3, cell.Column);
        }

        [Fact]
        public void Insert_AtANegativePosition_IsMissing()
        {
            var row = new Dictionary<string, CellValue> { [Cap] = CellValue.FromText("C3") };

            TableWritePlan plan = TableWriteMap.Insert(TwoCaps(), Caps, -1, new[] { row });

            Assert.Equal(WriteOutcome.Missing, plan.Refusal.Outcome);
            Assert.Contains("-1", plan.Refusal.Detail);
            Assert.Empty(plan.Inserts);
        }

        [Fact]
        public void A_header_is_matched_trimmed_and_the_first_column_wins()
        {
            // The window names the column with padding; the sheet repeats the header, and the first column is the one written.
            ReadResult twice = ReadWith(new object[] { Cap, Thickness, " " + Thickness.ToLowerInvariant() }, new object[] { "C1", 1200.0, 7.0 });

            TableWritePlan padded = TableWriteMap.Write(TwoCaps(), Caps, new[] { Set("C1", 5, " " + Thickness + " ", 1200.0, 1300.0) });
            TableWritePlan first = TableWriteMap.Write(twice, Caps, new[] { Set("C1", 5, Thickness, 1200.0, 1300.0) });
            var row = new Dictionary<string, CellValue>(StringComparer.Ordinal)
            {
                [Cap] = CellValue.FromText("C2"),
                [" " + Cap.ToUpperInvariant() + " "] = CellValue.FromText("C9"),
            };
            TableWritePlan inserted = TableWriteMap.Insert(TwoCaps(), Caps, 2, new[] { row });

            Assert.Null(padded.Refusal);
            Assert.Equal(2, Assert.Single(padded.Cells).Column);
            Assert.Null(first.Refusal);
            Assert.Equal(2, Assert.Single(first.Cells).Column);
            Assert.Equal("'C2", Assert.Single(Assert.Single(inserted.Inserts).Cells).Value2);
            Assert.Equal("C2", Assert.Single(inserted.Inserted).Key);
        }

        [Fact]
        public void Refusals_name_the_key_and_the_code()
        {
            ReadResult sorted = Read(new object[] { "x", 900.0, "C2" }, new object[] { null, 1200.0, "C1" });

            TableWritePlan moved = TableWriteMap.Write(sorted, Caps, new[] { Set("C1", 5, Thickness, 1200.0, 1300.0) });
            WriteResult failed = TableWriteMap.Error(unchecked((int)0x80004005), false);

            Assert.Contains("C1", moved.Refusal.Detail);
            Assert.Contains("80004005", failed.Detail);
        }

        [Fact]
        public void Insert_InTheMiddle_GoesAtItsPosition()
        {
            var row = new Dictionary<string, CellValue> { [Cap] = CellValue.FromText("C3") };

            TableWritePlan plan = TableWriteMap.Insert(TwoCaps(), Caps, 1, new[] { row });
            TableWritePlan beyond = TableWriteMap.Insert(TwoCaps(), Caps, 3, new[] { row });

            TableRowInsert insert = Assert.Single(plan.Inserts);
            Assert.False(insert.AtEnd);
            Assert.Equal(2, insert.Position);
            Assert.Equal(6, Assert.Single(plan.Inserted).SheetRow);
            Assert.Equal(WriteOutcome.Missing, beyond.Refusal.Outcome);
        }

        [Fact]
        public void Delete_ManyRows_GoesBottomUp()
        {
            ReadResult three = Read(new object[] { null, 1200.0, "C1" }, new object[] { null, 900.0, "C2" }, new object[] { null, 800.0, "C3" });

            TableWritePlan plan = TableWriteMap.Delete(three, Caps, new[] { new RowRef("C1", 5), new RowRef("C3", 7), new RowRef("C1", 5) });
            TableWritePlan moved = TableWriteMap.Delete(three, Caps, new[] { new RowRef("C1", 5), new RowRef("C2", 7) });

            Assert.Null(plan.Refusal);
            Assert.Equal(new[] { 3, 1 }, plan.Deletes.ToArray());
            Assert.Equal(WriteOutcome.Moved, moved.Refusal.Outcome);
            Assert.Empty(moved.Deletes);
        }

        [Theory]
        [InlineData("=1+", "'=1+")]
        [InlineData("=C1+1", "'=C1+1")]
        [InlineData("+x", "'+x")]
        [InlineData("-abc", "'-abc")]
        [InlineData("1-01", "1-01")]
        [InlineData("@Cap", "'@Cap")]
        [InlineData("'quoted", "''quoted")]
        [InlineData("-Infinity", "'-Infinity")]
        [InlineData("+Infinity", "'+Infinity")]
        [InlineData("-NaN", "'-NaN")]
        [InlineData("Infinity", "Infinity")]
        [InlineData("NaN", "NaN")]
        [InlineData("-5", "-5")]
        [InlineData("+1.5E3", "+1.5E3")]
        [InlineData("C1", "C1")]
        [InlineData("a=b", "a=b")]
        public void Text_Excel_would_read_as_a_formula_is_written_as_text(string text, string expected)
        {
            var write = new CellWrite(new RowRef("C1", 5), Thickness, CellValue.FromNumber(1200.0), CellValue.FromText(text));
            var row = new Dictionary<string, CellValue> { [Thickness] = CellValue.FromText(text) };

            TableWritePlan written = TableWriteMap.Write(TwoCaps(), Caps, new[] { write });
            TableWritePlan inserted = TableWriteMap.Insert(TwoCaps(), Caps, 2, new[] { row });

            Assert.Equal(expected, Assert.Single(written.Cells).Value2);
            Assert.Equal(expected, Assert.Single(Assert.Single(inserted.Inserts).Cells).Value2);
        }

        // #1768: Excel's General reads the first ones as a date, 7, TRUE, 100000 and an error.
        [Theory]
        [InlineData("1-01")]
        [InlineData("1/2")]
        [InlineData("007")]
        [InlineData("TRUE")]
        [InlineData("1E5")]
        [InlineData("#N/A")]
        [InlineData("A1-01")]
        [InlineData("-5")]
        [InlineData("=1+")]
        [InlineData("'quoted")]
        [InlineData("C1")]
        public void Text_in_a_text_column_is_written_as_text(string text)
        {
            var write = new CellWrite(new RowRef("C1", 5), Cap, CellValue.FromText("C1"), CellValue.FromText(text));
            var row = new Dictionary<string, CellValue> { [" " + Cap.ToUpperInvariant()] = CellValue.FromText(text) };

            TableWritePlan written = TableWriteMap.Write(TwoCaps(), Caps, new[] { write });
            TableWritePlan inserted = TableWriteMap.Insert(TwoCaps(), Caps, 2, new[] { row });

            Assert.Equal("'" + text, Assert.Single(written.Cells).Value2);
            Assert.Equal("'" + text, Assert.Single(Assert.Single(inserted.Inserts).Cells).Value2);
        }

        // #2010: a deleted row coming back, in a table with a user's own column, a second column of one name and one with none.
        [Fact]
        public void Insert_of_a_deleted_row_writes_every_column_and_text_as_the_text_it_was()
        {
            ReadResult read = ReadWith(new object[] { "Notes", Thickness, Cap, "notes ", "" }, new object[] { null, 900.0, "C2", null, null });
            var row = new RowCells(
                new Dictionary<string, CellValue> { ["Notes"] = CellValue.FromText("1-01"), [Thickness] = CellValue.FromNumber(1200.0), [Cap] = CellValue.FromText("C1") },
                new[] { new NamelessCell("notes ", 1, CellValue.FromText("007")), new NamelessCell("", 0, CellValue.FromNumber(5.0)) });

            TableWritePlan plan = TableWriteMap.Insert(read, Caps, 0, new[] { row });

            Assert.Equal(new (int, object)[] { (1, "'1-01"), (2, 1200.0), (3, "'C1"), (4, "'007"), (5, 5.0) },
                         Assert.Single(plan.Inserts).Cells.OrderBy(c => c.Column).Select(c => (c.Column, c.Value2)));
        }

        // The user put a column in to the left meanwhile: 1-01 goes to the second Thickness, never over the first, and stays text
        // though the first holds numbers.
        [Fact]
        public void Insert_of_a_deleted_row_follows_a_column_that_moved_and_drops_one_that_is_gone()
        {
            ReadResult read = ReadWith(new object[] { "New", Thickness, Thickness + " ", Cap });
            var row = new RowCells(
                new Dictionary<string, CellValue> { [Thickness] = CellValue.FromNumber(10.0), [Cap] = CellValue.FromText("C1") },
                new[] { new NamelessCell(Thickness, 1, CellValue.FromText("1-01")), new NamelessCell("notes", 1, CellValue.FromText("x")) });

            TableWritePlan plan = TableWriteMap.Insert(read, Caps, 0, new[] { row });

            Assert.Equal(new (int, object)[] { (2, 10.0), (3, "'1-01"), (4, "'C1") },
                         Assert.Single(plan.Inserts).Cells.OrderBy(c => c.Column).Select(c => (c.Column, c.Value2)));
        }

        // #2010, measured in Excel 16: the Int32 a read gives for an error is written as a number, in one cell and in a block; its wrapper is the error.
        [Fact]
        public void An_error_is_written_as_the_error_it_was()
        {
            CellValue notAvailable = CellValue.FromError(2042), divideByZero = CellValue.FromError(2007);
            var row = new RowCells(new Dictionary<string, CellValue> { ["Notes"] = notAvailable, [Thickness] = divideByZero }, new NamelessCell[0]);
            var write = new CellWrite(new RowRef("C1", 5), Thickness, CellValue.FromNumber(1200.0), divideByZero);

            TableWritePlan inserted = TableWriteMap.Insert(TwoCaps(), Caps, 2, new[] { row });
            TableWritePlan written = TableWriteMap.Write(TwoCaps(), Caps, new[] { write });

            Assert.Equal(new[] { -2146826246, -2146826281 }, Assert.Single(inserted.Inserts).Cells.OrderBy(c => c.Column).Select(c => Assert.IsType<ErrorWrapper>(c.Value2).ErrorCode));
            Assert.Equal(-2146826281, Assert.IsType<ErrorWrapper>(Assert.Single(written.Cells).Value2).ErrorCode);
        }

        // Text a paste left in a number column: a finding before the delete, and the same finding after the Undo.
        [Fact]
        public void Text_of_a_deleted_row_comes_back_as_text_in_a_number_column_too()
        {
            var row = new RowCells(new Dictionary<string, CellValue> { [Thickness] = CellValue.FromText("1-01") }, new NamelessCell[0]);

            TableWritePlan plan = TableWriteMap.Insert(TwoCaps(), Caps, 2, new[] { row });

            Assert.Equal("'1-01", Assert.Single(Assert.Single(plan.Inserts).Cells).Value2);
        }

        // #1956, section 4.1: a cell of an open project's workbook that holds a formula by now is not written over, though its value is as it was.
        [Fact]
        public void A_formula_that_came_since_the_project_looked_is_not_written_over()
        {
            var raw = new RawTable(Caps.DefaultName, 4, 3, Block(new object[] { "Notes", Thickness, Cap }), 1, Block(new object[] { null, 900.0, "C2" }), DBNull.Value, Block(new object[] { "", "=450*2", "C2" }));
            ReadResult read = TableReadMap.From(new ExcelTableRead(ExcelTableReadStatus.Read, raw, "RebarX Pile caps"), Caps, new TextHasher());
            CellWrite Of(string header, CellValue was, bool isHeld) => new CellWrite(new RowRef("C2", 5), header, was, CellValue.FromNumber(1000.0), isHeld);

            TableWritePlan plan = TableWriteMap.Write(read, Caps, new[] { Of("Notes", CellValue.Empty, true), Of(Thickness, CellValue.FromNumber(900.0), true) });

            Assert.Equal(WriteOutcome.Conflict, plan.Refusal.Outcome);
            Assert.Contains("holds a formula", plan.Refusal.Detail);
            Assert.Null(TableWriteMap.Write(read, Caps, new[] { Of("Notes", CellValue.Empty, true) }).Refusal);

            // What the user types in the add-in's own table goes over a formula, as it always did.
            Assert.Null(TableWriteMap.Write(read, Caps, new[] { Of(Thickness, CellValue.FromNumber(900.0), false) }).Refusal);
        }

        // A new row of the project: Excel fills its calculated columns as it adds the row, and those cells are left out then.
        [Fact]
        public void Insert_of_a_new_row_of_the_project_leaves_what_Excel_fills()
        {
            var values = new Dictionary<string, CellValue> { ["Notes"] = CellValue.Empty, [Thickness] = CellValue.FromNumber(1200.0), [Cap] = CellValue.FromText("C1") };
            TableRowInsert Of(IReadOnlyDictionary<string, CellValue> row) => Assert.Single(TableWriteMap.Insert(TwoCaps(), Caps, 2, new[] { row }).Inserts);

            TableRowInsert added = Of(new RowCells(values, new NamelessCell[0], true));

            Assert.True(added.KeepsFormulas);
            Assert.Equal(new[] { 2, 3 }, added.Cells.Select(c => c.Column).OrderBy(c => c));
            Assert.Equal(3, Assert.Single(TableWriteMap.Beside(added.Cells, column => column == 1)).Column);

            // A deleted row that comes back in the add-in's own table is written whole, as it always was.
            Assert.False(Of(new RowCells(values, new NamelessCell[0])).KeepsFormulas);
            Assert.False(Of(values).KeepsFormulas);
        }

        // What the project holds goes into the open workbook as it is: a text in a number column, and one in a column of the user's own.
        [Fact]
        public void Text_that_a_cell_held_is_written_as_text_in_any_column()
        {
            ReadResult read = ReadWith(new object[] { "Notes", Thickness, Cap }, new object[] { null, 900.0, "C2" });

            TableWritePlan plan = TableWriteMap.Write(read, Caps, new[]
            {
                new CellWrite(new RowRef("C2", 5), "Notes", CellValue.Empty, CellValue.FromText("007"), true),
                new CellWrite(new RowRef("C2", 5), Thickness, CellValue.FromNumber(900.0), CellValue.FromText("1-01"), true),
            });

            Assert.Equal(new object[] { "'007", "'1-01" }, plan.Cells.Select(c => c.Value2));
        }

        // Every text column, not only those whose sheet keeps what is typed (ColumnSpec.KeepsTyped).
        [Fact]
        public void Text_in_a_text_column_that_holds_no_name_is_written_as_text_too()
        {
            ColumnSpec drawnBy = RebarXTables.Settings.FindColumn("Drawn by");

            Assert.False(drawnBy.KeepsTyped);
            Assert.Equal("'007", TableWriteMap.ToValue2(CellValue.FromText("007"), drawnBy));
        }

        [Fact]
        public void A_number_and_a_blank_in_a_text_column_are_written_as_they_are()
        {
            var number = new CellWrite(new RowRef("C1", 5), Cap, CellValue.FromText("C1"), CellValue.FromNumber(7));
            var blank = new CellWrite(new RowRef("C2", 6), Cap, CellValue.FromText("C2"), CellValue.Empty);

            TableWritePlan plan = TableWriteMap.Write(TwoCaps(), Caps, new[] { number, blank });

            Assert.Equal(new object[] { 7.0, null }, plan.Cells.Select(c => c.Value2));
        }

        [Fact]
        public void A_rectangular_paste_is_one_block()
        {
            var cells = new List<TableCellWrite>();
            for (int r = 3; r <= 5; r++)
                for (int c = 2; c <= 4; c++)
                    cells.Add(new TableCellWrite(r, c, r * 10.0 + c));
            cells.Reverse();

            TableCellBlock block = Assert.Single(TableWriteMap.Blocks(cells));

            Assert.Equal(3, block.BodyRow);
            Assert.Equal(2, block.Column);
            Assert.Equal(3, block.Rows);
            Assert.Equal(3, block.Columns);
            Assert.Equal(32.0, block.Values[0, 0]);
            Assert.Equal(54.0, block.Values[2, 2]);
        }

        [Fact]
        public void Cells_that_are_not_one_rectangle_split_into_runs_and_keep_the_gaps()
        {
            var cells = new[]
            {
                new TableCellWrite(1, 1, "a"), new TableCellWrite(1, 2, "b"), new TableCellWrite(1, 4, "d"),
                new TableCellWrite(2, 1, "e"), new TableCellWrite(2, 2, "f"), new TableCellWrite(4, 1, "g"),
                new TableCellWrite(1, 2, "B"),
            };

            IReadOnlyList<TableCellBlock> blocks = TableWriteMap.Blocks(cells);

            Assert.Equal(3, blocks.Count);
            Assert.Equal(new object[] { "a", "B", "e", "f" }, blocks[0].Values.Cast<object>().ToArray());
            Assert.Equal(2, blocks[0].Rows);
            Assert.Equal((1, 4), (blocks[1].BodyRow, blocks[1].Column));
            Assert.Equal((4, 1), (blocks[2].BodyRow, blocks[2].Column));
            Assert.Empty(TableWriteMap.Blocks(new TableCellWrite[0]));
        }

        // Each block as its top-left cell, its size and its values in row order.
        private static string[] Shapes(IReadOnlyList<TableCellBlock> blocks) =>
            blocks.Select(b => b.BodyRow + "," + b.Column + " " + b.Rows + "x" + b.Columns + " " +
                               string.Join("", b.Values.Cast<object>())).ToArray();

        /// <summary>Under a filter Excel takes a row only at the table's end, and none out (#2697, seen in Excel).</summary>
        [Theory]
        [InlineData(0, false)]
        [InlineData(int.MaxValue, true)]
        public void Under_a_filter_a_table_takes_rows_at_its_end_only(int position, bool takes)
        {
            ReadResult read = TwoCaps();
            var row = new Dictionary<string, CellValue> { [Cap] = CellValue.FromText("C9") };
            TableWritePlan plan = TableWriteMap.Insert(read, Caps, Math.Min(position, read.Snapshot.BodyRowCount), new[] { row, new Dictionary<string, CellValue> { [Cap] = CellValue.FromText("C10") } });
            Assert.Null(plan.Refusal);
            Assert.Equal(takes, TableWriteMap.TakesRows(plan, () => true, () => true));
            Assert.True(TableWriteMap.TakesRows(plan, () => false, () => true));
        }

        /// <summary>Excel takes the rows at the same height out of a filtered table beside ours too (#3209), so one filter anywhere on the sheet refuses the delete.</summary>
        [Theory]
        [InlineData(false, false, true)]
        [InlineData(false, true, false)]
        [InlineData(true, true, false)]
        public void Rows_are_deleted_only_while_no_filter_on_the_sheet_hides_any(bool isTableFiltered, bool isSheetFiltered, bool takes)
        {
            ReadResult read = TwoCaps();
            RowSnapshot first = read.Snapshot.Rows[0];
            TableWritePlan plan = TableWriteMap.Delete(read, Caps, new[] { new RowRef(first.Key, first.SheetRow) });
            Assert.Null(plan.Refusal);
            Assert.Equal(takes, TableWriteMap.TakesRows(plan, () => isTableFiltered, () => isSheetFiltered));
        }

        /// <summary>Hidden rows are told with the sheet, what hides them and what to do, and never as a busy Excel, for which the edit would wait (#2697).</summary>
        [Fact]
        public void Hidden_rows_are_told_with_what_helps()
        {
            WriteResult result = TableWriteMap.RowsHidden("RebarX Piles");
            Assert.Equal((WriteOutcome.RowsHidden, "The sheet 'RebarX Piles' is filtered in Excel, so this could go into the wrong rows. Clear the filters on that sheet, then try again."),
                         (result.Outcome, result.Detail));
        }

        [Fact]
        public void A_gap_row_with_the_same_columns_makes_two_blocks()
        {
            var cells = new[]
            {
                new TableCellWrite(1, 1, "a"), new TableCellWrite(1, 2, "b"),
                new TableCellWrite(3, 1, "c"), new TableCellWrite(3, 2, "d"),
            };

            Assert.Equal(new[] { "1,1 1x2 ab", "3,1 1x2 cd" }, Shapes(TableWriteMap.Blocks(cells)));
        }

        [Fact]
        public void Next_rows_of_different_widths_make_two_blocks()
        {
            var cells = new[]
            {
                new TableCellWrite(1, 1, "a"), new TableCellWrite(1, 2, "b"), new TableCellWrite(1, 3, "c"),
                new TableCellWrite(2, 1, "d"), new TableCellWrite(2, 2, "e"),
            };

            Assert.Equal(new[] { "1,1 1x3 abc", "2,1 1x2 de" }, Shapes(TableWriteMap.Blocks(cells)));
        }

        [Fact]
        public void Next_rows_of_the_same_width_at_other_columns_make_two_blocks()
        {
            var shifted = new[] { new TableCellWrite(1, 4, "a"), new TableCellWrite(2, 1, "b") };
            var wider = new[] { new TableCellWrite(1, 1, "a"), new TableCellWrite(1, 2, "b"), new TableCellWrite(2, 3, "c") };

            Assert.Equal(new[] { "1,4 1x1 a", "2,1 1x1 b" }, Shapes(TableWriteMap.Blocks(shifted)));
            Assert.Equal(new[] { "1,1 1x2 ab", "2,3 1x1 c" }, Shapes(TableWriteMap.Blocks(wider)));
        }

        [Theory]
        [InlineData(unchecked((int)0x800A03EC), false, WriteOutcome.Busy)]
        [InlineData(unchecked((int)0x800A03EC), true, WriteOutcome.Locked)]
        [InlineData(unchecked((int)0x800AC472), false, WriteOutcome.Busy)]
        [InlineData(unchecked((int)0x800A01A8), false, WriteOutcome.Missing)]
        [InlineData(unchecked((int)0x80004005), false, WriteOutcome.Failed)]
        public void A_refused_write_is_busy_locked_closed_or_failed_by_its_code(int hresult, bool lockedCell, WriteOutcome expected)
        {
            Assert.Equal(expected, TableWriteMap.Error(hresult, lockedCell).Outcome);
        }

        [Fact]
        public void A_read_Excel_refused_refuses_the_write_the_same_way()
        {
            TableWritePlan plan = TableWriteMap.Write(TableReadMap.Refused(ExcelRefusals.Suspended), Caps,
                                                      new[] { Set("C1", 5, Thickness, 1200.0, 1300.0) });

            Assert.Equal(WriteOutcome.Busy, plan.Refusal.Outcome);
        }

        [Fact]
        public void A_protected_sheet_is_locked_and_named()
        {
            WriteResult result = TableWriteMap.Locked("RebarX Pile caps");

            Assert.Equal(WriteOutcome.Locked, result.Outcome);
            Assert.Contains("RebarX Pile caps", result.Detail);
        }
    }
}
