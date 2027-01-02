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

        /// <summary>Writes the block with one call.</summary>
        void Write(TableCellBlock block);
    }

    /// <summary>
    /// Puts the blocks of one plan into a table, each value in the row that it is for, or none of them (#2697). While any filter hides rows of the sheet, Excel gives
    /// an array over shown and hidden rows to those that show, from its beginning for each group, and says nothing of it: whatever hides the rows, seen in Excel on
    /// 2026-12-29. It goes in right where all of its rows show, where all are hidden, and where no filter is on: rows that are hidden by hand alone do no harm. The
    /// cells of one row are always right. Rows that a filter hides cannot be shown for the moment of a write: Excel leaves them hidden.
    /// </summary>
    internal static class BlocksInPlace
    {
        /// <summary>Whether each block can go in with one call. All of them are looked at before the first is written.</summary>
        internal static bool CanPut(ITableBody body, IReadOnlyList<TableCellBlock> blocks)
        {
            List<TableCellBlock> several = blocks.Where(block => block.Rows > 1).ToList();
            if (several.Count == 0 || !body.IsSheetFiltered) return true;

            // Whether the rows of each block all show, or are all hidden. An answer that is not clear is no yes. Each row is asked once, whatever the number of blocks.
            var answers = new Dictionary<int, object>();
            object Hidden(int row) => answers.TryGetValue(row, out object known) ? known : answers[row] = body.RowHidden(row);
            return several.All(block => Hidden(block.BodyRow) is bool first &&
                                        Enumerable.Range(block.BodyRow + 1, block.Rows - 1).All(row => Hidden(row) is bool hidden && hidden == first));
        }

        /// <summary>Puts a block into rows that were just added, and that nobody has seen yet: row by row where one write would not reach each of them.</summary>
        internal static void PutNew(ITableBody body, TableCellBlock block)
        {
            if (CanPut(body, new[] { block }))
            {
                body.Write(block);
                return;
            }
            for (int r = 0; r < block.Rows; r++)
            {
                var row = new object[1, block.Columns];
                for (int c = 0; c < block.Columns; c++) row[0, c] = block.Values[r, c];
                body.Write(new TableCellBlock(block.BodyRow + r, block.Column, row));
            }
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
            if (!CanPut(body, blocks)) return TableWriteMap.RowsHidden(sheetName);
            if (isLocked()) return TableWriteMap.Locked(sheetName);
            foreach (TableCellBlock block in blocks) body.Write(block);
            return WriteResult.Written;
        }
    }
}
