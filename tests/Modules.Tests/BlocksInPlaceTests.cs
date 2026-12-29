using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using mbiXaddin.PlatformBridge;
using Xunit;

namespace Modules.Tests
{
    /// <summary>
    /// Each value goes into the row that it is for (#2697). The body here is made up, and does what the real Excel did on 2026-12-29: with a hidden row in it, a block
    /// written by one array goes into the rows that show, and the values are other rows'. That Excel puts a cell by itself right is seen there, not here.
    /// </summary>
    public class BlocksInPlaceTests
    {
        private sealed class MadeUpBody : ITableBody
        {
            internal readonly List<object[]> Rows = new List<object[]>();
            internal readonly HashSet<int> Hidden = new HashSet<int>();
            internal readonly List<string> Calls = new List<string>();

            /// <summary>The workbook's macro: it runs after each write whose event is not held.</summary>
            internal Action<MadeUpBody> OnChange = _ => { };
            internal int Changes, RefuseWrite;
            private int _held, _writes;

            internal MadeUpBody(int rows, params int[] hidden)
            {
                for (int r = 1; r <= rows; r++) Rows.Add(new object[] { "P" + r, r * 1000.0, "0" + r, "=A" + r });
                Hidden.UnionWith(hidden);
            }

            public object RowsHidden(TableCellBlock block)
            {
                int hidden = Enumerable.Range(block.BodyRow, block.Rows).Count(Hidden.Contains);
                return hidden == 0 ? false : hidden == block.Rows ? true : (object)DBNull.Value;
            }

            public void Write(TableCellBlock block)
            {
                Calls.Add("write " + block.Rows + "x" + block.Columns);
                if (++_writes == RefuseWrite) throw new COMException("Excel says no.");
                bool isOne = block.Rows == 1 && block.Columns == 1;
                int from = 0;
                for (int r = 0; r < block.Rows; r++)
                {
                    if (!isOne && Hidden.Contains(block.BodyRow + r)) continue;
                    for (int c = 0; c < block.Columns; c++) Rows[block.BodyRow + r - 1][block.Column + c - 1] = block.Values[from, c];
                    from++;
                }
                if (_held > 0) return;
                Changes++;
                OnChange(this);
            }

            public Action Keep(TableCellBlock cell)
            {
                Assert.Equal((1, 1), (cell.Rows, cell.Columns));
                Calls.Add("keep");
                object was = Rows[cell.BodyRow - 1][cell.Column - 1];
                return () => Rows[cell.BodyRow - 1][cell.Column - 1] = was;
            }

            public IDisposable HoldEvents()
            {
                _held++;
                return new Until(() => _held--);
            }

            internal bool IsHeld => _held > 0;

            private sealed class Until : IDisposable
            {
                private readonly Action _end;
                internal Until(Action end) => _end = end;
                public void Dispose() => _end();
            }
        }

        // Values of the kinds that Value2 takes, another in each place.
        private static object[,] Values(int rows, int columns)
        {
            var kinds = new Func<int, object>[] { i => 100.5 + i, i => "text " + i, i => i % 2 == 0, i => null };
            var values = new object[rows, columns];
            for (int r = 0; r < rows; r++) for (int c = 0; c < columns; c++) values[r, c] = kinds[(r + c) % 4](r * columns + c);
            return values;
        }

        private static string All(MadeUpBody body) => string.Join("\n", body.Rows.Select(row => string.Join("|", row.Select(v => v == null ? "nothing" : v.GetType().Name + " " + v))));

        // Each value at its own place, and no other cell another one.
        private static string Due(MadeUpBody before, params TableCellBlock[] blocks)
        {
            foreach (TableCellBlock block in blocks)
                for (int r = 0; r < block.Rows; r++) for (int c = 0; c < block.Columns; c++) before.Rows[block.BodyRow + r - 1][block.Column + c - 1] = block.Values[r, c];
            return All(before);
        }

        [Theory]
        [InlineData(3, 2, "2")]
        [InlineData(3, 2, "2,4")]
        [InlineData(3, 1, "2")]
        [InlineData(2, 2, "1")]
        [InlineData(2, 1, "1,2")]
        [InlineData(1, 2, "1")]
        [InlineData(3, 2, "")]
        [InlineData(5, 4, "1,2,3,4,5")]
        public void Every_value_goes_into_its_own_row_whatever_is_hidden(int rows, int columns, string hidden)
        {
            int[] rowsHidden = hidden.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();
            var body = new MadeUpBody(5, rowsHidden);
            var block = new TableCellBlock(1, 1, Values(rows, columns));

            BlocksInPlace.Put(body, new[] { block });

            Assert.Equal(Due(new MadeUpBody(5), block), All(body));
        }

        [Fact]
        public void The_made_up_body_puts_a_block_with_a_hidden_row_wrong_as_Excel_does()
        {
            var body = new MadeUpBody(4, 2);
            var block = new TableCellBlock(1, 1, Values(3, 2));
            body.Write(block);
            Assert.NotEqual(Due(new MadeUpBody(4), block), All(body));
        }

        [Fact]
        public void Rows_that_all_show_stay_one_write_with_no_question_more_than_whether_they_do()
        {
            var body = new MadeUpBody(5, 5);
            BlocksInPlace.Put(body, new[] { new TableCellBlock(1, 1, Values(4, 3)) });
            Assert.Equal(new[] { "write 4x3" }, body.Calls);
            Assert.Equal(1, body.Changes);
        }

        /// <summary>A workbook that sorts its table at every change: the rows move only once every value is in, and each keeps its own.</summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_macro_that_sorts_at_every_change_finds_every_value_in(bool isFiltered)
        {
            var body = new MadeUpBody(4, isFiltered ? new[] { 2 } : new int[0]);
            body.OnChange = b => b.Rows.Sort((x, y) => string.CompareOrdinal((string)y[0], (string)x[0]));
            TableCellBlock[] blocks = isFiltered ? new[] { new TableCellBlock(1, 2, new object[,] { { 1.0 }, { 2.0 }, { 3.0 } }) }
                                                 : new[] { new TableCellBlock(1, 2, new object[,] { { 1.0 } }), new TableCellBlock(2, 2, new object[,] { { 2.0 }, { 3.0 } }) };

            BlocksInPlace.Put(body, blocks);

            Assert.Equal(new object[] { "P4", "P3", "P2", "P1" }, body.Rows.Select(r => r[0]));
            Assert.Equal(new object[] { 4000.0, 3.0, 2.0, 1.0 }, body.Rows.Select(r => r[1]));
            Assert.Equal(1, body.Changes);
            Assert.False(body.IsHeld);
        }

        /// <summary>Excel refuses one cell of a block that goes in cell by cell: the cells before it are as they were, a formula and a text of digits among them.</summary>
        [Theory]
        [InlineData(1)]
        [InlineData(4)]
        [InlineData(12)]
        public void A_refusal_leaves_none_of_the_block_there_and_is_told(int at)
        {
            var body = new MadeUpBody(4, 2) { RefuseWrite = at };

            Assert.Throws<COMException>(() => BlocksInPlace.Put(body, new[] { new TableCellBlock(1, 1, Values(3, 4)) }));

            Assert.Equal(All(new MadeUpBody(4)), All(body));
            Assert.False(body.IsHeld);
        }

        [Fact]
        public void No_block_asks_nothing_of_Excel()
        {
            var body = new MadeUpBody(2);
            BlocksInPlace.Put(body, new TableCellBlock[0]);
            Assert.Empty(body.Calls);
        }
    }
}
