using System;
using System.Runtime.InteropServices;
using mbiXaddin.Infrastructure.Engines;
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

        /// <inheritdoc/>
        public Action Keep(TableCellBlock cell)
        {
            bool isFormula = false;
            object held = null;
            With(cell, target =>
            {
                isFormula = target.HasFormula is bool has && has;
                held = isFormula ? target.Formula : target.Value2;
            });
            // Excel would read a text again as if it were typed, and an error's number as a number.
            if (!isFormula) held = held is string text && text.Length > 0 ? "'" + text : held is int error ? new ErrorWrapper(error) : held;
            return () => With(cell, target =>
            {
                if (isFormula) target.Formula = held;
                else target.Value2 = held;
            });
        }

        /// <inheritdoc/>
        public IDisposable HoldEvents()
        {
            Excel.Application app = null;
            try
            {
                app = _worksheet.Application;
                return new Held(app, WorksheetRenderer.BeginFastWrite(app));
            }
            catch (Exception)
            {
                ComInterop.Release(app);
                throw;
            }
        }

        private sealed class Held : IDisposable
        {
            private readonly Excel.Application _app;
            private readonly IDisposable _scope;

            internal Held(Excel.Application app, IDisposable scope)
            {
                _app = app;
                _scope = scope;
            }

            public void Dispose()
            {
                try { _scope.Dispose(); }
                finally { ComInterop.Release(_app); }
            }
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
