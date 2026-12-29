using System.Collections.Generic;
using System.Linq;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>The body of a table in Excel, as <see cref="BlocksInPlace"/> writes into it. A block's corner counts within the body, from 1.</summary>
    internal interface ITableBody
    {
        /// <summary>Whether a filter hides rows on the table's sheet: the table's own, that of a table beside it, or one of plain cells.</summary>
        bool IsSheetFiltered { get; }

        /// <summary>The height of the block's rows, a number, where they all have the same one: 0 where all are hidden. No number where some are hidden and some show.</summary>
        object RowHeight(TableCellBlock block);

        /// <summary>What Excel answers to whether one row of the body is hidden. For several rows at once it answers for the first alone, so it is not asked for them.</summary>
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
        internal static bool CanPut(ITableBody body, IReadOnlyList<TableCellBlock> blocks) =>
            blocks.All(block => block.Rows == 1) || !body.IsSheetFiltered || blocks.All(block => block.Rows == 1 || AreAlike(body, block));

        // Whether the rows of a block all show, or are all hidden. An answer that is not clear is no yes.
        private static bool AreAlike(ITableBody body, TableCellBlock block)
        {
            // One height for them all: a hidden row's is 0. Rows of several heights have none either, so then each is asked.
            if (body.RowHeight(block) is double) return true;
            if (!(body.RowHidden(block.BodyRow) is bool first)) return false;
            for (int r = 1; r < block.Rows; r++)
                if (!(body.RowHidden(block.BodyRow + r) is bool hidden) || hidden != first) return false;
            return true;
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

        /// <summary>Writes them, or nothing at all: false where Excel would give one of them to other rows.</summary>
        internal static bool Put(ITableBody body, IReadOnlyList<TableCellBlock> blocks)
        {
            if (!CanPut(body, blocks)) return false;
            foreach (TableCellBlock block in blocks) body.Write(block);
            return true;
        }
    }
}
