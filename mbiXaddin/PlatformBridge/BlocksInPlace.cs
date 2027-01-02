using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>The body of a table in Excel, as <see cref="BlocksInPlace"/> writes into it. A block's corner counts within the body, from 1.</summary>
    internal interface ITableBody
    {
        /// <summary>Whether a filter hides rows on the table's sheet: the table's own, that of a table beside it, or one of plain cells.</summary>
        bool IsSheetFiltered { get; }

        /// <summary>
        /// What Excel answers to whether one row of the body is hidden. Nothing is asked of several rows at once: for them <c>Hidden</c> tells of the first alone, and
        /// so may <c>RowHeight</c>, by Microsoft's own words.
        /// </summary>
        object RowHidden(int bodyRow);

        /// <summary>What Excel answers to whether one column of the body is hidden.</summary>
        object ColumnHidden(int column);

        /// <summary>Writes the block with one call.</summary>
        void Write(TableCellBlock block);
    }

    /// <summary>
    /// While a filter hides any row on the sheet, Excel starts an array again at each group of cells that show. Seen across hidden rows on 2026-12-29 (#2697)
    /// and across a hidden middle column on 2026-12-30 (#3288): with only row 5 filtered out, row 1 got 11, old, 11 for 11, 12, 13. With no filter or no visible
    /// cell the whole array goes in. Under a filter we refuse a mix of shown and hidden rows in a block before writing, then write each run of shown columns
    /// together and each cell of a hidden column alone.
    /// </summary>
    internal static class BlocksInPlace
    {
        /// <summary>Whether the rows of each block can go in together, before any column is added.</summary>
        internal static bool CanPut(ITableBody body, IReadOnlyList<TableCellBlock> blocks) =>
            blocks.All(block => block.Rows == 1) || CanPut(body, blocks, out _);

        private static bool CanPut(ITableBody body, IReadOnlyList<TableCellBlock> blocks, out bool filtered)
        {
            filtered = blocks.Any(block => block.Rows > 1 || block.Columns > 1) && body.IsSheetFiltered;
            if (!filtered) return true;

            // Whether the rows of each block all show, or are all hidden. An answer that is not clear is no yes. Each row is asked once, whatever the number of blocks.
            var answers = new Dictionary<int, object>();
            object Hidden(int row) => answers.TryGetValue(row, out object known) ? known : answers[row] = body.RowHidden(row);
            return blocks.Where(block => block.Rows > 1).All(block => Hidden(block.BodyRow) is bool first &&
                Enumerable.Range(block.BodyRow + 1, block.Rows - 1).All(row => Hidden(row) is bool hidden && hidden == first));
        }

        // Ask once per column for the whole plan before any write. Only a clear false lets a column join its neighbours.
        private static HashSet<int> HiddenColumns(ITableBody body, IReadOnlyList<TableCellBlock> blocks, bool filtered)
        {
            if (!filtered) return new HashSet<int>();
            var columns = blocks.Where(b => b.Columns > 1).SelectMany(b => Enumerable.Range(b.Column, b.Columns)).Distinct();
            return new HashSet<int>(columns.Where(column => !(body.ColumnHidden(column) is false)));
        }

        private static void WriteColumns(ITableBody body, TableCellBlock block, HashSet<int> hidden)
        {
            if (block.Columns == 1 || hidden.Count == 0) { body.Write(block); return; }
            for (int c = 0; c < block.Columns;)
            {
                bool single = hidden.Contains(block.Column + c);
                int width = 1;
                while (!single && c + width < block.Columns && !hidden.Contains(block.Column + c + width)) width++;
                int height = single ? 1 : block.Rows;
                for (int r = 0; r < block.Rows; r += height)
                    body.Write(Part(block, r, c, height, width));
                c += width;
            }
        }

        private static TableCellBlock Part(TableCellBlock block, int row, int column, int rows, int columns)
        {
            var values = new object[rows, columns];
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < columns; c++) values[r, c] = block.Values[row + r, column + c];
            return new TableCellBlock(block.BodyRow + row, block.Column + column, values);
        }

        /// <summary>Puts a block into rows that were just added, and that nobody has seen yet: row by row where one write would not reach each of them.</summary>
        internal static void PutNew(ITableBody body, TableCellBlock block)
        {
            var blocks = new[] { block };
            bool together = CanPut(body, blocks, out bool filtered);
            var hidden = HiddenColumns(body, blocks, filtered);
            if (together) { WriteColumns(body, block, hidden); return; }
            for (int r = 0; r < block.Rows; r++)
                WriteColumns(body, Part(block, r, 0, 1, block.Columns), hidden);
        }

        /// <summary>
        /// Writes them, or nothing at all, and says why not. The rows are looked at before the lock: an edit waits for a protected sheet, and keeps the ones before it
        /// from being undone, while these rows would be refused after the wait all the same.
        /// </summary>
        /// <param name="body">The table's body.</param>
        /// <param name="blocks">The blocks of one plan.</param>
        /// <param name="sheetName">The table's sheet, for the user.</param>
        /// <param name="isLocked">Whether the sheet is protected and a cell of them locked.</param>
        internal static WriteResult Put(ITableBody body, IReadOnlyList<TableCellBlock> blocks, string sheetName, Func<bool> isLocked)
        {
            if (!CanPut(body, blocks, out bool filtered)) return TableWriteMap.RowsHidden(sheetName);
            if (isLocked()) return TableWriteMap.Locked(sheetName);
            var hidden = HiddenColumns(body, blocks, filtered);
            foreach (TableCellBlock block in blocks) WriteColumns(body, block, hidden);
            return WriteResult.Written;
        }
    }
}
