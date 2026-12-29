using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using mbiXaddin.PlatformBridge;
using Xunit;

namespace Modules.Tests
{
    /// <summary>
    /// Values go into the rows that they are for, or nowhere (#2697). The body here is made up, and does what the real Excel did on 2026-12-29: an array that spans a
    /// hidden row goes to the rows that show, from its beginning for each group of them, and the cells of one row go in right, hidden or not. That Excel answers what is
    /// hidden as it is said here is seen there.
    /// </summary>
    public class BlocksInPlaceTests
    {
        private sealed class MadeUpBody : ITableBody
        {
            internal readonly object[][] Rows;
            private readonly HashSet<int> _hidden;
            internal int Writes;

            /// <summary>What is answered to every question in place of the truth; an exception is thrown.</summary>
            internal object Answer;

            internal MadeUpBody(params int[] hidden)
            {
                Rows = Enumerable.Range(1, 6).Select(r => Enumerable.Range(1, 3).Select(c => (object)("old " + r + "." + c)).ToArray()).ToArray();
                _hidden = new HashSet<int>(hidden);
            }

            public object RowsHidden(TableCellBlock block)
            {
                if (Answer is Exception error) throw error;
                if (Answer != null) return Answer == (object)"nothing" ? null : Answer;
                int hidden = Enumerable.Range(block.BodyRow, block.Rows).Count(_hidden.Contains);
                return hidden == 0 ? false : hidden == block.Rows ? true : (object)DBNull.Value;
            }

            public void Write(TableCellBlock block)
            {
                Writes++;
                bool isOne = block.Rows == 1;
                int from = 0;
                for (int r = 0; r < block.Rows; r++)
                {
                    if (!isOne && _hidden.Contains(block.BodyRow + r)) { from = 0; continue; }
                    for (int c = 0; c < block.Columns; c++) Rows[block.BodyRow + r - 1][block.Column + c - 1] = block.Values[from, c];
                    from++;
                }
            }

            internal string All => string.Join("/", Rows.Select(row => string.Join("|", row)));
        }

        private static TableCellBlock Block(int row, int column, int rows, int columns)
        {
            var values = new object[rows, columns];
            for (int r = 0; r < rows; r++) for (int c = 0; c < columns; c++) values[r, c] = (row + r) * 100.0 + column + c;
            return new TableCellBlock(row, column, values);
        }

        private static string Due(params TableCellBlock[] blocks)
        {
            var body = new MadeUpBody();
            foreach (TableCellBlock block in blocks)
                for (int r = 0; r < block.Rows; r++) for (int c = 0; c < block.Columns; c++) body.Rows[block.BodyRow + r - 1][block.Column + c - 1] = block.Values[r, c];
            return body.All;
        }

        [Theory]
        [InlineData(1, 3, 2, "2")]
        [InlineData(1, 3, 1, "2")]
        [InlineData(1, 2, 1, "1")]
        [InlineData(1, 2, 2, "1,2")]
        [InlineData(1, 6, 3, "6")]
        public void A_block_with_a_hidden_row_changes_nothing_and_says_so(int row, int rows, int columns, string hidden)
        {
            var body = new MadeUpBody(hidden.Split(',').Select(int.Parse).ToArray());
            Assert.False(BlocksInPlace.Put(body, new[] { Block(row, 1, rows, columns) }));
            Assert.Equal((Due(), 0), (body.All, body.Writes));
        }

        [Theory]
        [InlineData(1, 3, 2, "")]
        [InlineData(1, 3, 2, "4,5")]
        [InlineData(3, 2, 1, "2,5")]
        [InlineData(2, 1, 1, "2")]
        [InlineData(2, 1, 2, "2")]
        public void Rows_that_all_show_and_the_cells_of_one_hidden_row_go_in_with_one_write(int row, int rows, int columns, string hidden)
        {
            var body = new MadeUpBody(hidden.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray());
            var block = Block(row, 2, rows, columns);
            Assert.True(BlocksInPlace.Put(body, new[] { block }));
            Assert.Equal((Due(block), 1), (body.All, body.Writes));
        }

        /// <summary>Only a clear no lets a block in. Any other answer of Excel's counts as hidden, and an error of its own is told as it is, with nothing written.</summary>
        [Theory]
        [InlineData("nothing")]
        [InlineData("?")]
        [InlineData(0)]
        public void An_answer_that_is_no_clear_no_counts_as_hidden(object answer)
        {
            var body = new MadeUpBody { Answer = answer };
            Assert.False(BlocksInPlace.Put(body, new[] { Block(1, 1, 3, 2) }));
            Assert.Equal((Due(), 0), (body.All, body.Writes));
        }

        [Fact]
        public void An_error_in_place_of_an_answer_writes_nothing()
        {
            var body = new MadeUpBody { Answer = new COMException("Excel says no.") };
            Assert.Throws<COMException>(() => BlocksInPlace.Put(body, new[] { Block(1, 1, 1, 1), Block(2, 1, 3, 2) }));
            Assert.Equal((Due(), 0), (body.All, body.Writes));
        }

        /// <summary>Rows that were just added take their values wherever they came, under a folded group too, and nobody is told of a row that is half filled.</summary>
        [Theory]
        [InlineData("", 1)]
        [InlineData("3", 3)]
        [InlineData("2,3,4", 3)]
        public void New_rows_get_their_values_whatever_is_hidden(string hidden, int writes)
        {
            var body = new MadeUpBody(hidden.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray());
            var block = Block(2, 1, 3, 2);
            BlocksInPlace.PutNew(body, block);
            Assert.Equal((Due(block), writes), (body.All, body.Writes));
        }

        /// <summary>All of a paste or none of it: a block that could go in is not written where a later one cannot.</summary>
        [Fact]
        public void One_block_with_a_hidden_row_keeps_the_others_of_its_plan_out()
        {
            var body = new MadeUpBody(5);
            Assert.False(BlocksInPlace.Put(body, new[] { Block(1, 1, 2, 2), Block(4, 1, 2, 2) }));
            Assert.Equal((Due(), 0), (body.All, body.Writes));
        }

        [Fact]
        public void Several_blocks_of_rows_that_show_all_go_in()
        {
            var body = new MadeUpBody(3);
            var blocks = new[] { Block(1, 1, 2, 2), Block(4, 1, 3, 1), Block(3, 3, 1, 1) };
            Assert.True(BlocksInPlace.Put(body, blocks));
            Assert.Equal((Due(blocks), 3), (body.All, body.Writes));
        }
    }
}
