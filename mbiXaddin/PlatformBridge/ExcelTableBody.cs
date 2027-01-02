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
        public bool IsSheetFiltered => HasFilterOn(_worksheet);

        /// <inheritdoc/>
        public object RowHidden(int bodyRow) => Hidden(bodyRow, 1, byRow: true);

        /// <inheritdoc/>
        public object ColumnHidden(int column) => Hidden(1, column, byRow: false);

        private object Hidden(int bodyRow, int column, bool byRow)
        {
            Excel.Range cell = null, entire = null;
            try
            {
                cell = (Excel.Range)_cells[bodyRow, column];
                entire = byRow ? cell.EntireRow : cell.EntireColumn;
                return entire.Hidden;
            }
            finally
            {
                ComInterop.Release(entire);
                ComInterop.Release(cell);
            }
        }

        /// <inheritdoc/>
        public void Write(TableCellBlock block) => With(block, target => target.Value2 = block.Rows == 1 && block.Columns == 1 ? block.Values[0, 0] : block.Values);

        /// <summary>
        /// Whether any filter hides rows on the sheet. The sheet's FilterMode depends on the selection, so ask the filter of plain cells and each table's too.
        /// </summary>
        internal static bool HasFilterOn(Excel.Worksheet worksheet)
        {
            if (worksheet.FilterMode || FilterMode(worksheet.AutoFilter)) return true;
            Excel.ListObjects tables = null;
            try
            {
                tables = worksheet.ListObjects;
                int count = tables.Count;
                for (int i = 1; i <= count; i++)
                {
                    Excel.ListObject table = null;
                    try
                    {
                        table = tables[i];
                        if (IsFiltered(table)) return true;
                    }
                    finally { ComInterop.Release(table); }
                }
                return false;
            }
            finally { ComInterop.Release(tables); }
        }

        /// <summary>Whether a table's own filter hides rows of it now. Excel then takes no row in or out of it but at its end, and says that it is busy.</summary>
        internal static bool IsFiltered(Excel.ListObject table) => FilterMode(table.AutoFilter);

        private static bool FilterMode(Excel.AutoFilter filter)
        {
            try { return filter != null && filter.FilterMode; }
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
