using System;
using mbiXaddin.Infrastructure.Interop;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>A table's body in Excel, or one new row of it, as <see cref="BlocksInPlace"/> asks for it. The sheet and the range stay the caller's.</summary>
    internal sealed class ExcelTableBody : ITableBody, IDisposable
    {
        private readonly Excel.Worksheet _worksheet;
        private readonly Excel.Range _cells;

        public ExcelTableBody(Excel.Worksheet worksheet, Excel.Range within)
        {
            _worksheet = worksheet;
            _cells = within.Cells;
        }

        /// <inheritdoc/>
        public object RowsHidden(TableCellBlock block)
        {
            object hidden = null;
            With(block, target =>
            {
                Excel.Range rows = null;
                try
                {
                    rows = target.EntireRow;
                    hidden = rows.Hidden;
                }
                finally { ComInterop.Release(rows); }
            });
            return hidden;
        }

        /// <inheritdoc/>
        public void Write(TableCellBlock block) => With(block, target => target.Value2 = block.Rows == 1 && block.Columns == 1 ? block.Values[0, 0] : block.Values);

        /// <summary>Whether a filter hides rows of a table now. Excel then takes no row in or out of it, and says that it is busy.</summary>
        internal static bool IsFiltered(Excel.ListObject table)
        {
            Excel.AutoFilter filter = null;
            try
            {
                filter = table.AutoFilter;
                return filter != null && filter.FilterMode;
            }
            finally { ComInterop.Release(filter); }
        }

        private void With(TableCellBlock block, Action<Excel.Range> act)
        {
            Excel.Range first = null, last = null, target = null;
            try
            {
                first = (Excel.Range)_cells[block.BodyRow, block.Column];
                if (block.Rows == 1 && block.Columns == 1)
                {
                    act(first);
                    return;
                }
                last = (Excel.Range)_cells[block.BodyRow + block.Rows - 1, block.Column + block.Columns - 1];
                target = _worksheet.Range[first, last];
                act(target);
            }
            finally
            {
                ComInterop.Release(target);
                ComInterop.Release(last);
                ComInterop.Release(first);
            }
        }

        public void Dispose() => ComInterop.Release(_cells);
    }
}
