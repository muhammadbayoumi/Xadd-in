using System;
using mbiXaddin.Infrastructure.Interop;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>
    /// A table's rows in Excel, as <see cref="RowsInOneCall"/> asks for them. Excel does not draw while it is held. Its events and its questions stay as the user
    /// has them.
    /// </summary>
    internal sealed class ExcelTableRows : ITableRows, IDisposable
    {
        private readonly Excel.Worksheet _worksheet;
        private readonly Excel.ListObject _table;
        private readonly Excel.Application _app;
        private readonly bool _wasDrawing;

        /// <summary>Holds a table of a sheet; both stay the caller's.</summary>
        public ExcelTableRows(Excel.Worksheet worksheet, Excel.ListObject table)
        {
            _worksheet = worksheet;
            _table = table;
            _app = worksheet.Application;
            _wasDrawing = _app.ScreenUpdating;
            _app.ScreenUpdating = false;
        }

        /// <inheritdoc/>
        public int Count
        {
            get
            {
                Excel.ListRows rows = null;
                try
                {
                    rows = _table.ListRows;
                    return rows.Count;
                }
                finally { ComInterop.Release(rows); }
            }
        }

        /// <inheritdoc/>
        public void Add(int? position)
        {
            Excel.ListRows rows = null;
            Excel.ListRow row = null;
            try
            {
                rows = _table.ListRows;
                row = position == null ? rows.Add(Type.Missing) : rows.Add(position.Value);
            }
            finally
            {
                ComInterop.Release(row);
                ComInterop.Release(rows);
            }
        }

        /// <inheritdoc/>
        public void PushDown(int position, int count) => With(position, count, null, rows => rows.Insert(Excel.XlInsertShiftDirection.xlShiftDown, Excel.XlInsertFormatOrigin.xlFormatFromRightOrBelow));

        /// <inheritdoc/>
        public bool[] Filled(int row)
        {
            bool[] filled = null;
            With(row, 1, null, cells =>
            {
                object any = cells.HasFormula, columns = cells.Value2;
                filled = new bool[columns is Array all ? all.GetLength(1) : 1];
                if (any is bool one && !one) return;
                for (int c = 0; c < filled.Length; c++) filled[c] = ExcelTables.HoldsFormula(cells, 0, c);
            });
            return filled;
        }

        /// <inheritdoc/>
        public void FillAs(int position, int count, int column, int of)
        {
            object formula = null;
            With(of, 1, column, cell => formula = cell.FormulaR1C1);
            With(position, count, column, cells =>
            {
                if (!(cells.HasFormula is bool all && all)) cells.FormulaR1C1 = formula;
            });
        }

        /// <inheritdoc/>
        public void Write(TableCellBlock block)
        {
            Excel.Range body = null;
            try
            {
                body = _table.DataBodyRange;
                ExcelTableStore.SetBlock(_worksheet, body, block);
            }
            finally { ComInterop.Release(body); }
        }

        /// <inheritdoc/>
        public void Delete(int position, int count) => With(position, count, null, rows => rows.Delete(Excel.XlDeleteShiftDirection.xlShiftUp));

        // Some rows of the body, or one column of them.
        private void With(int position, int count, int? column, Action<Excel.Range> act)
        {
            Excel.Range body = null, columns = null, first = null, last = null, range = null;
            try
            {
                body = _table.DataBodyRange;
                columns = body.Columns;
                first = (Excel.Range)body.Cells[position, column + 1 ?? 1];
                last = (Excel.Range)body.Cells[position + count - 1, column + 1 ?? columns.Count];
                range = _worksheet.Range[first, last];
                act(range);
            }
            finally
            {
                ComInterop.Release(range);
                ComInterop.Release(last);
                ComInterop.Release(first);
                ComInterop.Release(columns);
                ComInterop.Release(body);
            }
        }

        /// <summary>Lets Excel draw again, if it did.</summary>
        public void Dispose()
        {
            try { _app.ScreenUpdating = _wasDrawing; }
            finally { ComInterop.Release(_app); }
        }
    }
}
