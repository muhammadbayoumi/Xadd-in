// ExcelWorkbookChanges.cs: the change signal of SH-4 (#139; #1277 part 1, #1278). It listens to SheetChange on the workbook
// a module's window holds, finds which of the module's tables a change touched, or took from the workbook, and reports each
// once per burst. It never
// reads a table: the receiver calls EditService.MarkChanged and then ReadChanged (#139 -7835778560).

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using mbi.platform.editing;
using mbiXaddin.Core.Logging;
using mbiXaddin.Infrastructure.Interop;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>
    /// Watches one workbook's <c>SheetChange</c> for a module's tables until disposed, on Excel's thread. A burst of changes
    /// is reported once, on a later turn of Excel's message loop, when no change came for <see cref="BurstMilliseconds"/>
    /// (#139's debounce): each touched table's id, or <c>null</c> once when a change could not be placed.
    /// <para>
    /// A table that is gone is on no sheet for a change to touch (#1831), so the end of each burst also looks at which of the
    /// module's tables the workbook holds, and reports one that went or came since the last look. A deleted sheet raises no
    /// SheetChange, only <c>SheetDeactivate</c>, whether it was the active one or not, so that starts a burst too. A table
    /// converted to a range raises nothing: the next change, or the next move to another sheet, finds it gone.
    /// </para>
    /// </summary>
    internal sealed class ExcelWorkbookChanges : IDisposable
    {
        /// <summary>The quiet time that ends a burst, about 150 ms (#139).</summary>
        internal const int BurstMilliseconds = 150;

        /// <summary>The handle of a workbook that is not watched.</summary>
        internal static IDisposable None { get; } = new Nothing();

        private readonly Excel.Workbook _book;
        private readonly Dictionary<string, string> _tableIdOf = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Action<string> _changed;
        private readonly ILoggerService _logger;
        private readonly System.Windows.Forms.Timer _burst;
        private readonly Excel.WorkbookEvents_SheetChangeEventHandler _handler;
        private readonly Excel.WorkbookEvents_SheetDeactivateEventHandler _left;
        // The module's tables the workbook held at the last look.
        private HashSet<string> _held = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<string> _touched = new List<string>();
        private bool _unknown;
        private bool _disposed;

        private ExcelWorkbookChanges(Excel.Workbook book, IReadOnlyList<TableSchema> schemas, Action<string> changed, ILoggerService logger)
        {
            _book = book;
            _changed = changed;
            _logger = logger;
            foreach (TableSchema schema in schemas)
            {
                if (schema == null) throw new ArgumentException("A schema is missing.", nameof(schemas));
                if (!_tableIdOf.ContainsKey(schema.DefaultName)) _tableIdOf.Add(schema.DefaultName, schema.TableId);
            }
            // A WinForms timer ticks on the thread that made it, Excel's, on a later turn of its message loop.
            _burst = new System.Windows.Forms.Timer { Interval = BurstMilliseconds };
            _burst.Tick += OnBurstEnded;
            _handler = OnSheetChange;
            _left = OnSheetDeactivate;
            // What it holds now is the start, not a change.
            Look();
            _touched.Clear();
        }

        /// <summary>Starts watching <paramref name="book"/>, which stays the caller's and is never released here.</summary>
        internal static IDisposable Watch(Excel.Workbook book, IReadOnlyList<TableSchema> schemas, Action<string> changed, ILoggerService logger)
        {
            var watcher = new ExcelWorkbookChanges(book, schemas, changed, logger);
            book.SheetChange += watcher._handler;
            book.SheetDeactivate += watcher._left;
            return watcher;
        }

        /// <summary>Stops watching: the window closed. A change still waiting is dropped.</summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _burst.Stop();
            _burst.Tick -= OnBurstEnded;
            _burst.Dispose();
            _touched.Clear();
            try
            {
                _book.SheetChange -= _handler;
                _book.SheetDeactivate -= _left;
            }
            catch (InvalidComObjectException)
            {
                // The workbook closed first: its events went with it.
            }
            catch (COMException)
            {
                // The same, as Excel says it.
            }
        }

        // Excel's thread: marks the tables the changed range touches, and restarts the burst's quiet time. The sheet and the
        // range are Excel's event arguments, never released here.
        private void OnSheetChange(object sheet, Excel.Range target)
        {
            if (_disposed) return;
            try
            {
                Place(sheet as Excel.Worksheet, target);
            }
            catch (Exception ex) when (ex is COMException || ex is InvalidComObjectException)
            {
                _unknown = true;
            }
            // Even where no table is touched: the change may be a table's own deletion.
            _burst.Stop();
            _burst.Start();
        }

        // Excel's thread: the user moved to another sheet, or a sheet was deleted.
        private void OnSheetDeactivate(object sheet)
        {
            if (_disposed) return;
            _burst.Stop();
            _burst.Start();
        }

        // Marks as touched each of the module's tables that went from the workbook, or came to it, since the last look. Where
        // Excel refuses the look, a cell being edited or the workbook closing, the next burst looks again.
        private void Look()
        {
            var held = new HashSet<string>(StringComparer.Ordinal);
            try
            {
                Excel.Sheets sheets = null;
                try
                {
                    sheets = _book.Worksheets;
                    int count = sheets.Count;
                    for (int i = 1; i <= count; i++)
                    {
                        Excel.Worksheet worksheet = null;
                        Excel.ListObjects listObjects = null;
                        try
                        {
                            worksheet = (Excel.Worksheet)sheets[i];
                            listObjects = worksheet.ListObjects;
                            int tables = listObjects.Count;
                            for (int j = 1; j <= tables; j++)
                            {
                                Excel.ListObject listObject = null;
                                try
                                {
                                    listObject = listObjects[j];
                                    string tableId;
                                    if (_tableIdOf.TryGetValue(listObject.Name, out tableId)) held.Add(tableId);
                                }
                                finally { ComInterop.Release(listObject); }
                            }
                        }
                        finally
                        {
                            ComInterop.Release(listObjects);
                            ComInterop.Release(worksheet);
                        }
                    }
                }
                finally { ComInterop.Release(sheets); }
            }
            catch (Exception ex) when (ex is COMException || ex is InvalidComObjectException || ex is InvalidCastException)
            {
                return;
            }
            var turned = new HashSet<string>(_held, StringComparer.Ordinal);
            turned.SymmetricExceptWith(held);
            _held = held;
            foreach (string tableId in turned)
            {
                if (!_touched.Contains(tableId)) _touched.Add(tableId);
            }
        }

        // The module's tables on the sheet whose range, or the row under it that a typed row joins, meets a changed area.
        private void Place(Excel.Worksheet worksheet, Excel.Range target)
        {
            if (worksheet == null || target == null) return;
            Excel.ListObjects listObjects = null;
            try
            {
                listObjects = worksheet.ListObjects;
                int count = listObjects.Count;
                for (int i = 1; i <= count; i++)
                {
                    Excel.ListObject listObject = null;
                    Excel.Range range = null;
                    try
                    {
                        listObject = listObjects[i];
                        string tableId;
                        if (!_tableIdOf.TryGetValue(listObject.Name, out tableId) || _touched.Contains(tableId)) continue;
                        range = listObject.Range;
                        if (Meets(Bounds(range, extraRow: true), target)) _touched.Add(tableId);
                    }
                    finally
                    {
                        ComInterop.Release(range);
                        ComInterop.Release(listObject);
                    }
                }
            }
            finally { ComInterop.Release(listObjects); }
        }

        private static (int Top, int Left, int Bottom, int Right) Bounds(Excel.Range range, bool extraRow)
        {
            Excel.Range rows = null, columns = null;
            try
            {
                rows = range.Rows;
                columns = range.Columns;
                int top = range.Row, left = range.Column;
                return (top, left, top + rows.Count - 1 + (extraRow ? 1 : 0), left + columns.Count - 1);
            }
            finally
            {
                ComInterop.Release(columns);
                ComInterop.Release(rows);
            }
        }

        // Whether any area of the changed range overlaps the bounds.
        private static bool Meets((int Top, int Left, int Bottom, int Right) table, Excel.Range target)
        {
            Excel.Areas areas = null;
            try
            {
                areas = target.Areas;
                int count = areas.Count;
                for (int i = 1; i <= count; i++)
                {
                    Excel.Range area = null;
                    try
                    {
                        area = areas[i];
                        var changed = Bounds(area, extraRow: false);
                        if (changed.Top <= table.Bottom && changed.Bottom >= table.Top &&
                            changed.Left <= table.Right && changed.Right >= table.Left) return true;
                    }
                    finally { ComInterop.Release(area); }
                }
                return false;
            }
            finally { ComInterop.Release(areas); }
        }

        // A later turn of Excel's loop, the burst over: report each touched table once, or "unknown" once.
        private void OnBurstEnded(object sender, EventArgs e)
        {
            _burst.Stop();
            if (_disposed) return;
            Look();
            List<string> touched = new List<string>(_touched);
            bool unknown = _unknown;
            _touched.Clear();
            _unknown = false;
            try
            {
                if (unknown) _changed(null);
                else foreach (string tableId in touched) _changed(tableId);
            }
            catch (Exception ex)
            {
                // A tick's exception would reach Excel's message loop; the window reads again on its next signal.
                _logger?.LogError("A table change could not be reported.", ex, ExcelTableStore.LogSource);
            }
        }

        private sealed class Nothing : IDisposable
        {
            public void Dispose()
            {
            }
        }
    }
}
