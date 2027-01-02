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
    /// Values go into the cells that they are for, or nowhere (#2697, #3288). The body here answers and writes as Excel did on 2026-12-29 and 2026-12-30:
    /// <see cref="The_made_up_table_does_what_Excel_did"/> holds it to that record. An earlier one answered as its author thought Excel would,
    /// and passed a mend that failed there.
    /// </summary>
    public class BlocksInPlaceTests
    {
        private sealed class MadeUpBody : ITableBody, IContentHasher
        {
            internal readonly object[][] Rows;
            private readonly HashSet<int> _hidden;
            internal readonly HashSet<int> HiddenColumns = new HashSet<int>();
            internal readonly List<int> ColumnsAsked = new List<int>();
            internal readonly List<int> RowsAsked = new List<int>();
            internal int Writes;
            internal int ColumnAnswerOn;
            internal object ColumnAnswer;

            /// <summary>What is answered on a row in place of the truth; an exception is thrown.</summary>
            internal object Answer;

            /// <summary>The one row that it is answered on; 0 for every row.</summary>
            internal int AnswerOn;

            /// <param name="isFiltered">Whether a filter is on, on the sheet, whatever hides the rows.</param>
            /// <param name="hidden">The hidden rows.</param>
            /// <param name="rows">How many rows it has.</param>
            internal MadeUpBody(bool isFiltered, IEnumerable<int> hidden, int rows = 6)
            {
                Rows = Enumerable.Range(1, rows).Select(r => Enumerable.Range(1, 5).Select(c => (object)("old " + r + "." + c)).ToArray()).ToArray();
                IsSheetFiltered = isFiltered;
                _hidden = new HashSet<int>(hidden);
            }

            public bool IsSheetFiltered { get; }

            public object RowHidden(int bodyRow)
            {
                RowsAsked.Add(bodyRow);
                if (AnswerOn != 0 && AnswerOn != bodyRow) return _hidden.Contains(bodyRow);
                if (Answer is Exception error) throw error;
                return Answer == null ? _hidden.Contains(bodyRow) : Answer == (object)"nothing" ? null : Answer;
            }

            public object ColumnHidden(int column)
            {
                ColumnsAsked.Add(column);
                if (column != ColumnAnswerOn) return HiddenColumns.Contains(column);
                if (ColumnAnswer is Exception error) throw error;
                return ColumnAnswer;
            }

            // Excel starts the array over at every visible rectangle. If no cell shows, it writes the whole array.
            public void Write(TableCellBlock block)
            {
                Writes++;
                bool skips = IsSheetFiltered && Enumerable.Range(block.BodyRow, block.Rows).Any(row => !_hidden.Contains(row)) &&
                             Enumerable.Range(block.Column, block.Columns).Any(column => !HiddenColumns.Contains(column));
                int fromRow = 0;
                for (int r = 0; r < block.Rows; r++)
                {
                    if (skips && _hidden.Contains(block.BodyRow + r)) { fromRow = 0; continue; }
                    int fromColumn = 0;
                    for (int c = 0; c < block.Columns; c++)
                    {
                        if (skips && HiddenColumns.Contains(block.Column + c)) { fromColumn = 0; continue; }
                        Rows[block.BodyRow + r - 1][block.Column + c - 1] = block.Values[fromRow, fromColumn++];
                    }
                    fromRow++;
                }
            }

            string IContentHasher.Sha256Hex(string text) => text;

            internal string All => string.Join("/", Rows.Select(row => string.Join("|", row)));
        }

        private static bool Put(ITableBody body, IReadOnlyList<TableCellBlock> blocks) =>
            BlocksInPlace.Put(body, blocks, "RebarX Piles", () => false).Outcome == WriteOutcome.Written;

        private static int[] Numbers(string list) => list.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();

        private static TableCellBlock Block(int row, int column, int rows, int columns)
        {
            var values = new object[rows, columns];
            for (int r = 0; r < rows; r++) for (int c = 0; c < columns; c++) values[r, c] = (row + r) * 100.0 + column + c;
            return new TableCellBlock(row, column, values);
        }

        private static string Due(params TableCellBlock[] blocks)
        {
            var body = new MadeUpBody(false, new int[0]);
            foreach (TableCellBlock block in blocks)
                for (int r = 0; r < block.Rows; r++) for (int c = 0; c < block.Columns; c++) body.Rows[block.BodyRow + r - 1][block.Column + c - 1] = block.Values[r, c];
            return body.All;
        }

        /// <summary>
        /// The record of the real Excel: the numbers 81, 82 and 83 over the rows 1 to 3 of six that hold 1001 to 1006. It was the same by the table's own filter, by one
        /// of a table beside it, by one of plain cells, and by hand while a filter was on. The last two records are for a hidden middle column.
        /// </summary>
        [Theory]
        [InlineData(true, "", "81,82,83,1004,1005,1006")]
        [InlineData(true, "5", "81,82,83,1004,1005,1006")]
        [InlineData(true, "1", "1001,81,82,1004,1005,1006")]
        [InlineData(true, "2", "81,1002,81,1004,1005,1006")]
        [InlineData(true, "3", "81,82,1003,1004,1005,1006")]
        [InlineData(true, "1,2,3", "81,82,83,1004,1005,1006")]
        [InlineData(false, "", "81,82,83,1004,1005,1006")]
        [InlineData(false, "1", "81,82,83,1004,1005,1006")]
        [InlineData(false, "2", "81,82,83,1004,1005,1006")]
        [InlineData(false, "3", "81,82,83,1004,1005,1006")]
        [InlineData(false, "1,2,3", "81,82,83,1004,1005,1006")]
        [InlineData(false, "", "11,12,13/21,22,23/31,32,33", 2)]
        [InlineData(true, "5", "11,old,11/21,old,21/31,old,31", 2)]
        public void The_made_up_table_does_what_Excel_did(bool isFiltered, string hidden, string held, int hiddenColumn = 0)
        {
            var body = new MadeUpBody(isFiltered, Numbers(hidden));
            if (hiddenColumn != 0)
            {
                body.HiddenColumns.Add(hiddenColumn);
                for (int r = 0; r < 3; r++) body.Rows[r][hiddenColumn - 1] = "old";
                body.Write(new TableCellBlock(1, 1, new object[,] { { 11, 12, 13 }, { 21, 22, 23 }, { 31, 32, 33 } }));
                Assert.Equal(held, string.Join("/", body.Rows.Take(3).Select(row => string.Join(",", row.Take(3)))));
                return;
            }

            for (int r = 0; r < 6; r++) body.Rows[r][0] = 1001 + r;
            var block = new TableCellBlock(1, 1, new object[,] { { 81 }, { 82 }, { 83 } });

            body.Write(block);
            Assert.Equal(held, string.Join(",", body.Rows.Select(row => row[0])));
        }

        [Theory]
        [InlineData(1, 3, 3, "5", "2", 5)]
        [InlineData(1, 3, 3, "5", "1", 4)]
        [InlineData(1, 3, 3, "5", "3", 4)]
        [InlineData(1, 2, 5, "5", "2,3", 6)]
        [InlineData(1, 3, 3, "5", "1,2,3", 9)]
        [InlineData(2, 1, 3, "5", "2", 3)]
        [InlineData(1, 3, 3, "1,2,3", "2", 5)]
        [InlineData(1, 3, 3, "5", "5", 1)]
        public void Only_under_a_filter_each_hidden_cell_goes_in_alone(int row, int rows, int columns, string hiddenRows, string hiddenColumns, int writes)
        {
            var block = Block(row, 1, rows, columns);
            foreach (bool filtered in new[] { false, true })
            {
                var body = new MadeUpBody(filtered, Numbers(hiddenRows));
                body.HiddenColumns.UnionWith(Numbers(hiddenColumns));
                Assert.True(Put(body, new[] { block }));
                Assert.Equal(Due(block), body.All);
                Assert.Equal(filtered ? writes : 1, body.Writes);
                Assert.Equal(Enumerable.Range(1, filtered ? columns : 0), body.ColumnsAsked.OrderBy(c => c));
                if (!filtered) Assert.Empty(body.RowsAsked);
            }
        }

        [Fact]
        public void Two_blocks_over_the_same_columns_ask_each_column_once()
        {
            var body = new MadeUpBody(true, new[] { 3 }) { HiddenColumns = { 3 } };
            var blocks = new[] { Block(1, 2, 2, 3), Block(4, 2, 2, 3) };
            Assert.True(Put(body, blocks));
            Assert.Equal(Due(blocks), body.All);
            Assert.Equal(new[] { 2, 3, 4 }, body.ColumnsAsked.OrderBy(c => c));
        }

        [Theory]
        [InlineData(1, 3)]
        [InlineData(3, 9)]
        public void New_rows_are_split_at_a_hidden_column(int rows, int writes)
        {
            var body = new MadeUpBody(true, new[] { 3 }) { HiddenColumns = { 2 } };
            var block = Block(2, 1, rows, 3);
            BlocksInPlace.PutNew(body, block);
            Assert.Equal((Due(block), writes), (body.All, body.Writes));
            Assert.Equal(new[] { 1, 2, 3 }, body.ColumnsAsked.OrderBy(c => c));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("?")]
        [InlineData(0)]
        public void An_unclear_column_answer_counts_as_hidden(object answer)
        {
            var body = new MadeUpBody(true, new[] { 5 }) { ColumnAnswerOn = 2, ColumnAnswer = answer, HiddenColumns = { 2 } };
            var block = Block(1, 1, 3, 3);
            Assert.True(Put(body, new[] { block }));
            Assert.Equal((Due(block), 5), (body.All, body.Writes));
        }

        [Fact]
        public void An_error_on_the_last_column_leaves_the_whole_plan_unwritten()
        {
            var error = new COMException("Excel says no.");
            var body = new MadeUpBody(true, new[] { 5 }) { ColumnAnswerOn = 5, ColumnAnswer = error, HiddenColumns = { 2 } };
            var blocks = new[] { Block(1, 1, 2, 3), Block(3, 4, 2, 2) };
            Assert.Same(error, Assert.Throws<COMException>(() => Put(body, blocks)));
            Assert.Equal((Due(), 0), (body.All, body.Writes));
        }

        [Fact]
        public void Six_edits_saved_together_read_back_as_the_window_wrote_them()
        {
            var body = new MadeUpBody(true, new[] { 5 }) { HiddenColumns = { 3 } };
            TableSchema schema = RebarXTables.PileCaps;
            var headers = new object[,] { { schema.Columns[0].Header, schema.Columns[1].Header, "B", "C", "Notes" } };
            TableSnapshot Read()
            {
                var values = new object[6, 5];
                for (int r = 0; r < 6; r++) for (int c = 0; c < 5; c++) values[r, c] = body.Rows[r][c];
                return TableReading.Read(schema, new RawTable(schema.DefaultName, 1, 5, headers, 6, values, false), body);
            }

            TableSnapshot before = Read();
            var writes = new List<CellWrite>();
            for (int r = 0; r < 2; r++)
            {
                RowSnapshot row = before.Rows[r];
                for (int c = 1; c <= 3; c++)
                {
                    string header = before.Headers[c];
                    writes.Add(new CellWrite(new RowRef(row.Key, row.SheetRow), header, row[header], CellValue.FromNumber(10 * (r + 1) + c), isHeld: true));
                }
            }
            TableWritePlan plan = TableWriteMap.Write(ReadResult.Of(before), schema, writes);
            Assert.Null(plan.Refusal);
            var blocks = TableWriteMap.Blocks(plan.Cells);
            Assert.Single(blocks);
            Assert.True(Put(body, blocks));
            TableSnapshot after = Read();
            foreach (CellWrite write in writes)
                Assert.Equal(write.Value, after.Rows[write.Row.SheetRow - after.HeaderRow - 1][write.Header]);
        }

        [Fact]
        public void Three_thousand_rows_by_three_columns_are_asked_once_and_written_once()
        {
            var body = new MadeUpBody(true, new int[0], 3000);
            Assert.True(Put(body, new[] { Block(1, 1, 3000, 3) }));
            Assert.Equal(Enumerable.Range(1, 3000), body.RowsAsked.OrderBy(r => r));
            Assert.Equal(new[] { 1, 2, 3 }, body.ColumnsAsked.OrderBy(c => c));
            Assert.Equal(1, body.Writes);
        }

        [Theory]
        [InlineData(1, 3, 2, "1")]
        [InlineData(1, 3, 2, "2")]
        [InlineData(1, 3, 1, "3")]
        [InlineData(1, 3, 1, "1,2")]
        [InlineData(1, 6, 3, "6")]
        [InlineData(2, 2, 1, "3,5")]
        [InlineData(2, 3, 1, "2")]
        [InlineData(4, 3, 2, "4,5")]
        public void Shown_and_hidden_rows_under_a_filter_change_nothing_and_say_so(int row, int rows, int columns, string hidden)
        {
            var body = new MadeUpBody(true, Numbers(hidden));
            Assert.False(Put(body, new[] { Block(row, 1, rows, columns) }));
            Assert.Equal((Due(), 0), (body.All, body.Writes));
        }

        /// <summary>What Excel puts right is not refused: rows that all show or are all hidden, one row, and rows that are hidden by hand while no filter is on.</summary>
        [Theory]
        [InlineData(true, 1, 3, 2, "")]
        [InlineData(true, 1, 3, 2, "4,5")]
        [InlineData(true, 3, 2, 1, "2,5")]
        [InlineData(true, 1, 3, 2, "1,2,3")]
        [InlineData(true, 2, 1, 1, "2")]
        [InlineData(true, 2, 1, 2, "2")]
        [InlineData(false, 1, 3, 2, "2")]
        [InlineData(false, 1, 3, 2, "1")]
        [InlineData(false, 1, 6, 3, "3,6")]
        public void What_Excel_puts_right_goes_in_with_one_write(bool isFiltered, int row, int rows, int columns, string hidden)
        {
            var body = new MadeUpBody(isFiltered, Numbers(hidden));
            var block = Block(row, columns == 3 ? 1 : 2, rows, columns);
            Assert.True(Put(body, new[] { block }));
            Assert.Equal((Due(block), 1), (body.All, body.Writes));
        }

        /// <summary>A question for each row of a large table takes its time in Excel: none is asked without a filter, none twice, and none after the first that decides.</summary>
        [Theory]
        [InlineData(false, "2", true, 0)]
        [InlineData(true, "", true, 3000)]
        [InlineData(true, "2", false, 2)]
        [InlineData(true, "3000", false, 3000)]
        public void A_large_table_is_asked_no_more_than_it_takes(bool isFiltered, string hidden, bool goesIn, int asked)
        {
            var body = new MadeUpBody(isFiltered, Numbers(hidden), 3000);
            Assert.Equal(goesIn, Put(body, new[] { Block(1, 1, 3000, 1), Block(1, 3, 3000, 1), Block(1, 2, 1, 1) }));
            Assert.Equal((asked, goesIn ? 3 : 0), (body.RowsAsked.Count, body.Writes));
            Assert.Empty(body.ColumnsAsked);
            Assert.Equal(goesIn ? "300001" : "old 3000.1", Convert.ToString(body.Rows[2999][0], System.Globalization.CultureInfo.InvariantCulture));
        }

        /// <summary>Only a clear answer lets shown and hidden rows be told apart. Any other keeps the block out, and an error is told as it is, with nothing written.</summary>
        [Theory]
        [InlineData("nothing", 0)]
        [InlineData("?", 0)]
        [InlineData(0, 0)]
        [InlineData("nothing", 1)]
        [InlineData("nothing", 3)]
        public void An_answer_that_is_not_clear_keeps_the_block_out(object answer, int on)
        {
            var body = new MadeUpBody(true, new int[0]) { Answer = answer, AnswerOn = on };
            Assert.False(Put(body, new[] { Block(1, 1, 3, 2) }));
            Assert.Equal((Due(), 0), (body.All, body.Writes));
        }

        /// <summary>One row cannot mix shown and hidden rows, so its row visibility is never asked for.</summary>
        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        public void One_row_is_not_asked_about(int row)
        {
            var body = new MadeUpBody(true, new[] { 2 }) { Answer = "nothing" };
            var block = Block(row, 1, 1, 3);
            Assert.True(Put(body, new[] { block }));
            Assert.Equal((Due(block), 0), (body.All, body.RowsAsked.Count));
        }

        [Fact]
        public void An_error_in_place_of_an_answer_writes_nothing()
        {
            var body = new MadeUpBody(true, new[] { 3 }) { Answer = new COMException("Excel says no.") };
            Assert.Throws<COMException>(() => Put(body, new[] { Block(1, 1, 1, 1), Block(2, 1, 3, 2) }));
            Assert.Equal((Due(), 0), (body.All, body.Writes));
        }

        /// <summary>Rows that were just added take their values wherever they came, and nobody is told of a row that is half filled.</summary>
        [Theory]
        [InlineData(true, "", 1)]
        [InlineData(true, "3", 3)]
        [InlineData(true, "2,3,4", 1)]
        [InlineData(false, "3", 1)]
        public void New_rows_get_their_values_whatever_is_hidden(bool isFiltered, string hidden, int writes)
        {
            var body = new MadeUpBody(isFiltered, Numbers(hidden));
            var block = Block(2, 1, 3, 2);
            BlocksInPlace.PutNew(body, block);
            Assert.Equal((Due(block), writes), (body.All, body.Writes));
        }

        /// <summary>All of a paste or none of it: a block that could go in is not written where a later one cannot.</summary>
        [Fact]
        public void One_block_that_cannot_go_in_keeps_the_others_of_its_plan_out()
        {
            var body = new MadeUpBody(true, new[] { 5 }) { HiddenColumns = { 2 } };
            Assert.False(Put(body, new[] { Block(1, 1, 2, 2), Block(4, 1, 2, 2) }));
            Assert.Equal((Due(), 0), (body.All, body.Writes));
            Assert.Empty(body.ColumnsAsked);
        }

        /// <summary>
        /// On a protected sheet an edit waits, and nothing before it can be undone meanwhile. Rows that cannot go in are told first, so nobody waits for that; rows that
        /// can are told as locked, with nothing written.
        /// </summary>
        [Theory]
        [InlineData("2", WriteOutcome.RowsHidden, false)]
        [InlineData("", WriteOutcome.Locked, true)]
        public void Rows_that_cannot_go_in_are_told_before_a_lock(string hidden, WriteOutcome told, bool isLockAsked)
        {
            var body = new MadeUpBody(true, Numbers(hidden)) { HiddenColumns = { 2 } };
            bool asked = false;
            WriteResult result = BlocksInPlace.Put(body, new[] { Block(1, 1, 3, 2) }, "RebarX Piles", () => asked = true);
            Assert.Equal((told, isLockAsked, Due(), 0), (result.Outcome, asked, body.All, body.Writes));
            Assert.Empty(body.ColumnsAsked);
        }

        [Fact]
        public void Several_blocks_of_rows_that_show_all_go_in()
        {
            var body = new MadeUpBody(true, new[] { 3 });
            var blocks = new[] { Block(1, 1, 2, 2), Block(4, 1, 3, 1), Block(3, 3, 1, 1) };
            Assert.True(Put(body, blocks));
            Assert.Equal((Due(blocks), 3), (body.All, body.Writes));
        }
    }
}
