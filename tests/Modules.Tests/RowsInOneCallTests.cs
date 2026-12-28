using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using mbi.platform.editing;
using mbiXaddin.PlatformBridge;
using Xunit;

namespace Modules.Tests
{
    /// <summary>
    /// The rows of one plan go into a table by a few calls (#2617). The table here is made up, and as strict as Excel is: a step can push down only rows that
    /// the table has, and what stands under it moves with it. That Excel does the same is not proven by these.
    /// </summary>
    public class RowsInOneCallTests
    {
        private sealed class MadeUpTable : ITableRows
        {
            // Each row's cells: a value, and whether a formula gives it. A row's Format says where it has that from.
            internal sealed class Row
            {
                internal object[] Values;
                internal bool[] IsFormula;
                internal string Format = "table";
            }

            internal readonly List<Row> Rows = new List<Row>();
            internal readonly List<string> Calls = new List<string>();
            private readonly int _columns;

            /// <summary>The column that Excel fills in a row it adds, or -1; and in which of the rows that are pushed in it does so as well, by their turn.</summary>
            internal int Calculated = -1;
            internal Func<int, bool> FillsPushed = _ => false;

            /// <summary>Whether Excel leaves the row that it adds blank, and fills only those that are pushed in.</summary>
            internal bool LeavesFirst;
            private int _pushed;

            /// <summary>The call that is refused, counted from 1, and whether every one after it is too.</summary>
            internal int RefuseAt;
            internal bool RefusesOn;

            /// <summary>A step that adds one row too few; and a first row that does not come.</summary>
            internal bool IsShort, IsNone;

            internal MadeUpTable(int rows, int columns = 3)
            {
                _columns = columns;
                for (int r = 0; r < rows; r++) Rows.Add(new Row { Values = Enumerable.Range(0, columns).Select(c => (object)("old" + (r + 1) + "." + c)).ToArray(), IsFormula = new bool[columns] });
            }

            private void Call(string name)
            {
                Calls.Add(name);
                if (RefuseAt > 0 && (Calls.Count == RefuseAt || (RefusesOn && Calls.Count > RefuseAt))) throw new COMException("Excel says no to call " + Calls.Count + ".", unchecked((int)0x800AC472));
            }

            private Row New(string format, bool isFilled)
            {
                var row = new Row { Values = new object[_columns], IsFormula = new bool[_columns], Format = format };
                if (!isFilled || Calculated < 0) return row;
                row.Values[Calculated] = "worked out";
                row.IsFormula[Calculated] = true;
                return row;
            }

            public int Count => Rows.Count;

            public void Add(int? position)
            {
                Call("add " + (position?.ToString() ?? "end"));
                if (!IsNone) Rows.Insert(position == null ? Rows.Count : position.Value - 1, New("table", !LeavesFirst));
            }

            public void PushDown(int position, int count)
            {
                Call("push " + position + " " + count);
                Assert.True(position >= 1 && count >= 1 && position + count - 1 <= Rows.Count, "A step takes rows that are not in the table.");
                string format = Rows[position - 1].Format;
                Rows.InsertRange(position - 1, Enumerable.Range(0, IsShort ? count - 1 : count).Select(_ => New(format, FillsPushed(_pushed++))).ToList());
            }

            public bool[,] Filled(int position, int count)
            {
                Call("filled " + position + " " + count);
                var filled = new bool[count, _columns];
                for (int r = 0; r < count; r++) for (int c = 0; c < _columns; c++) filled[r, c] = Rows[position - 1 + r].IsFormula[c];
                return filled;
            }

            public void FillAs(int position, int count, int column, int of)
            {
                Call("fill " + position + " " + count + " " + column);
                Row from = Rows[of - 1];
                Assert.True(from.IsFormula[column], "It takes the formula of a cell that has none.");
                foreach (Row row in Rows.Skip(position - 1).Take(count))
                {
                    Assert.False(row.IsFormula[column], "A formula is written over.");
                    row.Values[column] = from.Values[column];
                    row.IsFormula[column] = true;
                }
            }

            public void Write(TableCellBlock block)
            {
                Call("write");
                for (int r = 0; r < block.Rows; r++)
                    for (int c = 0; c < block.Columns; c++)
                    {
                        Row row = Rows[block.BodyRow - 1 + r];
                        Assert.False(row.IsFormula[block.Column - 1 + c], "A formula is written over.");
                        Assert.Null(row.Values[block.Column - 1 + c]);
                        row.Values[block.Column - 1 + c] = block.Values[r, c];
                    }
            }

            public void Delete(int position, int count)
            {
                Call("delete " + position + " " + count);
                Rows.RemoveRange(position - 1, count);
            }

            internal string Says() => string.Join("; ", Rows.Select(r => string.Join(" ", r.Values.Select((v, c) => (r.IsFormula[c] ? "=" : "") + (v ?? "_")))));
        }

        // Rows of a plan, as TableWriteMap makes it: each has its name and a number, and nothing between.
        private static List<TableRowInsert> Plan(int position, bool atEnd, int count) =>
            Enumerable.Range(0, count).Select(i => new TableRowInsert(position + i, atEnd, new[] { new TableCellWrite(1, 1, "N" + i), new TableCellWrite(1, 3, (double)i) }, true)).ToList();

        [Theory]
        [InlineData(3000, 5, false)]
        [InlineData(3000, 2990, false)]
        [InlineData(3000, 3001, true)]
        [InlineData(3000, 1, false)]
        [InlineData(1, 1, false)]
        [InlineData(0, 1, true)]
        public void Three_hundred_rows_come_by_a_few_calls_each_at_its_place(int rows, int position, bool atEnd)
        {
            var table = new MadeUpTable(rows);
            string before = table.Says();
            Assert.Null(RowsInOneCall.Put(table, Plan(position, atEnd, 300)));

            Assert.Equal(rows + 300, table.Count);
            Assert.Equal(Enumerable.Range(0, 300).Select(i => ("N" + i, (object)null, (object)(double)i, "table")),
                         table.Rows.Skip(position - 1).Take(300).Select(r => ((string)r.Values[0], r.Values[1], r.Values[2], r.Format)));
            Assert.InRange(table.Calls.Count, 1, 14);
            Assert.Equal(atEnd ? "add end" : "add " + position, table.Calls[0]);
            Assert.Equal(2, table.Calls.Count(c => c == "write"));

            // The others are as they were, in their order.
            table.Rows.RemoveRange(position - 1, 300);
            Assert.Equal(before, table.Says());
        }

        // Excel fills the first row's calculated cell. Whether it fills those that are pushed in is not known: none, all or some, it ends alike.
        [Theory]
        [InlineData("none")]
        [InlineData("all")]
        [InlineData("some")]
        public void Each_row_has_the_formula_that_Excel_gave_the_first(string pushed)
        {
            var table = new MadeUpTable(4) { Calculated = 2, FillsPushed = turn => pushed == "all" || (pushed == "some" && turn % 2 == 1) };
            Assert.Null(RowsInOneCall.Put(table, Plan(2, false, 6)));
            Assert.Equal("old1.0 old1.1 old1.2; " + string.Join("; ", Enumerable.Range(0, 6).Select(i => "N" + i + " _ =worked out")) + "; old2.0 old2.1 old2.2; old3.0 old3.1 old3.2; old4.0 old4.1 old4.2", table.Says());
        }

        // Only a row that was pushed in has a formula: it keeps that, and the others their values.
        [Fact]
        public void A_formula_that_the_first_row_has_not_is_not_written_over()
        {
            var table = new MadeUpTable(4) { Calculated = 2, LeavesFirst = true, FillsPushed = turn => turn == 1 };
            Assert.Null(RowsInOneCall.Put(table, Plan(1, false, 3)));
            Assert.StartsWith("N0 _ 0; N1 _ =worked out; N2 _ 2; old1.0", table.Says());
        }

        // Whatever call is refused, the table is as it was, and the refusal comes through.
        [Fact]
        public void A_refusal_takes_back_the_rows_that_came()
        {
            var whole = new MadeUpTable(4) { Calculated = 1 };
            RowsInOneCall.Put(whole, Plan(5, true, 6));
            for (int call = 1; call <= whole.Calls.Count; call++)
            {
                var table = new MadeUpTable(4) { Calculated = 1, RefuseAt = call };
                string before = table.Says();
                Assert.Throws<COMException>(() => RowsInOneCall.Put(table, Plan(5, true, 6)));
                Assert.Equal(before, table.Says());
            }
        }

        // Excel takes no call after that one either: the first refusal is the one that is told, and what came stands there for the next read.
        [Fact]
        public void A_refusal_that_cannot_be_taken_back_is_told_as_it_was()
        {
            var table = new MadeUpTable(4) { RefuseAt = 4, RefusesOn = true };
            Assert.Equal("Excel says no to call 4.", Assert.Throws<COMException>(() => RowsInOneCall.Put(table, Plan(2, false, 3))).Message);
            Assert.Equal(new[] { "add 2", "push 2 2", "filled 2 3", "write", "delete 2 3" }, table.Calls);
            Assert.Equal(7, table.Count);
        }

        // A step did not do what it says. Nobody knows then which rows are the new ones: no cell is written, and none is deleted.
        [Fact]
        public void Nothing_is_written_into_a_table_that_has_another_number_of_rows()
        {
            var table = new MadeUpTable(4) { IsShort = true };
            WriteResult result = RowsInOneCall.Put(table, Plan(2, false, 3));
            Assert.Equal(WriteOutcome.Failed, result.Outcome);
            Assert.Contains("6 rows", result.Detail);
            Assert.DoesNotContain(table.Calls, c => c.StartsWith("write") || c.StartsWith("delete"));

            // Not even the first one came: no row is pushed either.
            table = new MadeUpTable(4) { IsNone = true };
            Assert.Contains("4 rows", RowsInOneCall.Put(table, Plan(2, false, 3)).Detail);
            Assert.Equal(new[] { "add 2" }, table.Calls);
        }

        // Rows of the add-in's own tables come one at a time still, and so does one alone.
        [Fact]
        public void Only_the_rows_of_a_projects_workbook_come_in_one_call()
        {
            TableRowInsert Row(bool keepsFormulas) => new TableRowInsert(1, false, new TableCellWrite[0], keepsFormulas);
            Assert.True(RowsInOneCall.IsFor(new[] { Row(true), Row(true) }));
            Assert.False(RowsInOneCall.IsFor(new[] { Row(true) }));
            Assert.False(RowsInOneCall.IsFor(new[] { Row(false), Row(false) }));
            Assert.False(RowsInOneCall.IsFor(new[] { Row(true), Row(false) }));
            Assert.False(RowsInOneCall.IsFor(new TableRowInsert[0]));
        }
    }
}
