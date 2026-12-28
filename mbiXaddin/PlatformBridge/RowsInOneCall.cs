using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>What <see cref="RowsInOneCall"/> asks of a table's rows, each counted from 1 in the body. Excel's is <c>ExcelTableRows</c>.</summary>
    internal interface ITableRows
    {
        /// <summary>How many rows the table has.</summary>
        int Count { get; }

        /// <summary>Adds one row at a position, or under the last one, as Excel does it for the user: with the table's formats and its columns' formulas.</summary>
        void Add(int? position);

        /// <summary>Adds as many blank rows at a position as it pushes down: the rows from there on, which are in the table all. Each takes the format of the row below.</summary>
        void PushDown(int position, int count);

        /// <summary>By column, from 0, whether a row's cell holds a formula.</summary>
        bool[] Filled(int row);

        /// <summary>Gives a column's cells in some rows the formula that one of them has, if they have none.</summary>
        void FillAs(int position, int count, int column, int of);

        /// <summary>Writes a block of cells, its top row counted in the body.</summary>
        void Write(TableCellBlock block);

        /// <summary>Deletes rows that stand together.</summary>
        void Delete(int position, int count);
    }

    /// <summary>
    /// Puts the rows of one plan into a table by a few calls, whatever their number (#2617): a call for each row and each of its cells kept Excel busy for
    /// about a minute with 300 rows.
    /// <para>
    /// The first row comes as Excel adds one for the user, so its formats and its formulas are right. The others push it down, in steps that double, since a
    /// step can push down no more rows than the table has from there on. After each step the table must have as many rows as it is to have: nothing is written
    /// before that is so. Where a call is refused, the rows that came go again.
    /// </para>
    /// </summary>
    internal static class RowsInOneCall
    {
        /// <summary>
        /// Whether rows go in this way: more than one, of a project's open workbook. The rows of the add-in's own tables come one at a time still, until this way
        /// is proven in Excel.
        /// </summary>
        internal static bool IsFor(IReadOnlyList<TableRowInsert> inserts) => inserts.Count > 1 && inserts.All(insert => insert.KeepsFormulas);

        /// <summary>Adds the rows and writes their cells, but those that Excel filled with a formula.</summary>
        /// <param name="table">The table.</param>
        /// <param name="inserts">The rows, which stand together in the order they are given (<see cref="TableWriteMap.Insert"/>).</param>
        /// <returns>Null where it is done, else why nothing was written. What a call throws comes through.</returns>
        internal static WriteResult Put(ITableRows table, IReadOnlyList<TableRowInsert> inserts)
        {
            int at = inserts[0].Position, before = table.Count, come = 0;
            try
            {
                table.Add(inserts[0].AtEnd ? (int?)null : at);
                come = 1;
                if (table.Count != before + come) return Other(before + come, table.Count);
                bool[] filled = table.Filled(at);
                while (come < inserts.Count)
                {
                    int count = Math.Min(inserts.Count - come, table.Count - at + 1);
                    table.PushDown(at, count);
                    come += count;
                    if (table.Count != before + come) return Other(before + come, table.Count);
                }

                // The first row is the last of them by now.
                for (int c = 0; c < filled.Length; c++) if (filled[c]) table.FillAs(at, inserts.Count, c, at + inserts.Count - 1);
                IEnumerable<TableCellWrite> cells = inserts.SelectMany((insert, i) => TableWriteMap.Beside(insert.Cells, c => filled[c]).Select(cell => new TableCellWrite(at + i, cell.Column, cell.Value2)));
                foreach (TableCellBlock block in TableWriteMap.Blocks(cells.ToList())) table.Write(block);
                return null;
            }
            catch (Exception)
            {
                TakeBack(table, at, before, inserts.Count);
                throw;
            }
        }

        // The table has another number of rows than it is to have, so where the new ones are is not known, and nothing more is done to it.
        private static WriteResult Other(int meant, int now) => WriteResult.Fail(WriteOutcome.Failed, "The table has " + now + " rows after a step that should have made them " + meant + ".");

        private static void TakeBack(ITableRows table, int at, int before, int count)
        {
            try
            {
                int come = table.Count - before;
                if (come > 0 && come <= count) table.Delete(at, come);
            }
            catch (Exception)
            {
                // Excel takes no call by now. The refusal that began it is what is told, and the next read finds what is there.
            }
        }
    }
}
