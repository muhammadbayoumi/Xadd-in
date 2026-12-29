using System.Collections.Generic;
using System.Linq;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>The body of a table in Excel, as <see cref="BlocksInPlace"/> writes into it. A block's corner counts within the body, from 1.</summary>
    internal interface ITableBody
    {
        /// <summary>What Excel answers to whether the block's rows are hidden: false for none of them, true for all, and nothing for some.</summary>
        object RowsHidden(TableCellBlock block);

        /// <summary>Writes the block with one call.</summary>
        void Write(TableCellBlock block);
    }

    /// <summary>
    /// Puts the blocks of one plan into a table, each value in the row that it is for, or none of them (#2697). Under a filter Excel gives an array that spans a hidden
    /// row to the rows that show, from its beginning for each group of them, and says nothing of it: seen in Excel on 2026-12-29. One cell by itself is right there.
    /// </summary>
    internal static class BlocksInPlace
    {
        /// <summary>Whether each block can go in with one call. All of them are looked at before the first is written.</summary>
        internal static bool CanPut(ITableBody body, IReadOnlyList<TableCellBlock> blocks) =>
            blocks.All(block => (block.Rows == 1 && block.Columns == 1) || (body.RowsHidden(block) is bool hidden && !hidden));

        /// <summary>Writes them, or nothing at all. False where a row of one of them is hidden.</summary>
        internal static bool Put(ITableBody body, IReadOnlyList<TableCellBlock> blocks)
        {
            if (!CanPut(body, blocks)) return false;
            foreach (TableCellBlock block in blocks) body.Write(block);
            return true;
        }
    }
}
