/* ========================================================================================================
 * FILE: WorksheetRenderer.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Engines
 * --------------------------------------------------------------------------------------------------------
 * Shared low-level worksheet renderer — the SINGLE place that performs the raw Excel-interop mechanics of
 * writing a grid of values onto a worksheet as a styled ListObject. Both the metadata-driven ExportEngine
 * (user export) and the raw DataExplorer path (developer quick-inspect) delegate their Excel mechanics here
 * so that COM hygiene, fast-write app-state save/restore, sheet-name sanitization, and the bulk-write
 * strategy live in ONE place instead of being duplicated and drifting apart.
 *
 * COM RULE (see Infrastructure.Interop.ComInterop, "Conventions & Coding Rules" Rule 5):
 *   - Every RCW obtained locally here (Range / Window / Sheets / ListObjects / ListObject ...) is released
 *     in a finally via ComInterop.Release so Excel interop objects do not accumulate and leave a ghost
 *     EXCEL.EXE after the workbook closes.
 *   - The caller-owned roots (the passed-in Application / Workbook) are NEVER released — VSTO owns them.
 *   - The worksheet returned by PrepareSheet is handed to the caller, which releases it when done.
 *
 * SCOPE NOTE: this renderer writes a RAW grid. All metadata-driven concerns (visible-column selection,
 * per-column formats/validation, header colors, footer, sheet protection, linked entities) remain the
 * responsibility of ExportEngine and are layered on top of these primitives.
 * ======================================================================================================== */

using System;
using mbiXaddin.Core.Utils;
using mbiXaddin.Infrastructure.Interop;
using mbiXaddin.Core.Logging;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.Infrastructure.Engines
{
    /// <summary>
    /// Stateless helper that owns the raw Excel-interop mechanics shared by every export path.
    /// </summary>
    public static class WorksheetRenderer
    {
        private const string SourceName = "WorksheetRenderer";

        // P1: shared row cap for content-measuring AutoFit. Excel's AutoFit measures the rendered width
        // of EVERY cell in a column — O(rows) per column of synchronous COM work on the UI thread — so
        // above this many rows the export/preview paths substitute fixed widths instead of measuring,
        // to avoid freezing Excel. (WrapText, which additionally recomputes row heights, is capped lower.)
        public const int AutoFitRowLimit = 5000;

        /// <summary>Actionable message shown when a workbook's structure protection blocks the export.
        /// Kept here so both export paths show identical wording.</summary>
        public const string ProtectedWorkbookMessage =
            "The workbook is protected, so the export cannot add a new sheet. " +
            "Unprotect it (Review ▸ Protect Workbook) or open a new workbook, then export again.";

        /// <summary>True when the workbook's STRUCTURE is protected (blocks adding/deleting sheets).
        /// Worksheet-level protection does NOT block adding a sheet, so it is not flagged here.</summary>
        public static bool IsStructureProtected(Excel.Workbook wb) => wb != null && wb.ProtectStructure;

        // ════════════════════════════════════════════════════════════
        // SECTION 1: FAST-WRITE APP-STATE SCOPE  (Issue 7)
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Disables ScreenUpdating / EnableEvents / DisplayAlerts for a bulk write and restores the
        /// PREVIOUS values on Dispose — it never assumes they were true. Use with <c>using</c>:
        /// <code>using (WorksheetRenderer.BeginFastWrite(app)) { ... }</code>
        /// </summary>
        public static IDisposable BeginFastWrite(Excel.Application app) => new FastWriteScope(app);

        private sealed class FastWriteScope : IDisposable
        {
            private readonly Excel.Application _app;
            private readonly bool _prevScreenUpdating;
            private readonly bool _prevEnableEvents;
            private readonly bool _prevDisplayAlerts;
            private bool _disposed;

            public FastWriteScope(Excel.Application app)
            {
                _app = app;
                if (app == null) return;

                _prevScreenUpdating = app.ScreenUpdating;
                _prevEnableEvents = app.EnableEvents;
                _prevDisplayAlerts = app.DisplayAlerts;

                try
                {
                    app.ScreenUpdating = false;
                    app.EnableEvents = false;
                    app.DisplayAlerts = false;
                }
                catch
                {
                    // Excel took some of them and refused another: nobody holds this scope then, so it puts back what it took.
                    Dispose();
                    throw;
                }
            }

            public void Dispose()
            {
                if (_disposed || _app == null) return;
                _disposed = true;

                // Best-effort restore — restoring UI state must never throw (Excel may be busy or
                // tearing down). Each is guarded independently so one failure does not skip the rest.
                try { _app.ScreenUpdating = _prevScreenUpdating; } catch { /* Excel busy/torn down */ }
                try { _app.EnableEvents = _prevEnableEvents; } catch { /* Excel busy/torn down */ }
                try { _app.DisplayAlerts = _prevDisplayAlerts; } catch { /* Excel busy/torn down */ }
            }
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 2: COM-SAFE RANGE ACCESS  (Issues 6 & 15)
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Acquires the rectangular range [r1,c1]:[r2,c2], invokes <paramref name="body"/> with it, then
        /// releases the range, its two corner cells and the sheet's Cells range in a finally. The sheet is caller-owned
        /// and never released. This is the single COM-safe replacement for the
        /// <c>sheet.Range[(Range)sheet.Cells[..], (Range)sheet.Cells[..]]</c> pattern.
        /// </summary>
        public static void WithRange(Excel.Worksheet sheet, int r1, int c1, int r2, int c2, Action<Excel.Range> body)
        {
            if (sheet == null || body == null) return;

            Excel.Range cells = null, first = null, last = null, range = null;
            try
            {
                cells = sheet.Cells;
                first = (Excel.Range)cells[r1, c1];
                last = (Excel.Range)cells[r2, c2];
                range = sheet.Range[first, last];
                body(range);
            }
            finally
            {
                ComInterop.Release(range);
                ComInterop.Release(last);
                ComInterop.Release(first);
                ComInterop.Release(cells);
            }
        }

        /// <summary>Acquires a single cell [row,col], invokes <paramref name="body"/>, releases it.</summary>
        public static void WithCell(Excel.Worksheet sheet, int row, int col, Action<Excel.Range> body)
        {
            if (sheet == null || body == null) return;

            Excel.Range cells = null, cell = null;
            try
            {
                cells = sheet.Cells;
                cell = (Excel.Range)cells[row, col];
                body(cell);
            }
            finally
            {
                ComInterop.Release(cell);
                ComInterop.Release(cells);
            }
        }

        /// <summary>Acquires a whole column, invokes <paramref name="body"/>, releases it.</summary>
        public static void WithColumn(Excel.Worksheet sheet, int col, Action<Excel.Range> body)
        {
            if (sheet == null || body == null) return;

            Excel.Range column = null;
            try { column = (Excel.Range)sheet.Columns[col]; body(column); }
            finally { ComInterop.Release(column); }
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 3: SHEET LIFECYCLE
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Returns a fresh, ready worksheet for the given desired name.
        /// When <paramref name="replaceExisting"/> is true, an existing sheet with the same (sanitized)
        /// name is deleted first (reuse semantics — DataExplorer). Otherwise a unique name is derived by
        /// appending " (n)" (append semantics — ExportEngine). The returned sheet is caller-owned.
        /// </summary>
        public static Excel.Worksheet PrepareSheet(Excel.Workbook wb, string desiredName, bool replaceExisting)
        {
            if (wb == null) throw new ArgumentNullException(nameof(wb));

            // A structure-protected workbook rejects adding/deleting sheets (Excel surfaces the cryptic
            // 0x800A03EC). Fail fast with the shared actionable message instead.
            if (IsStructureProtected(wb))
                throw new InvalidOperationException(ProtectedWorkbookMessage);

            string sanitized = SanitizeSheetName(desiredName);

            if (replaceExisting)
            {
                DeleteSheetIfExists(wb, sanitized);
                return AddSheetAtEnd(wb, sanitized);
            }

            return AddSheetAtEnd(wb, UniqueSheetName(wb, sanitized));
        }

        /// <summary>Adds a new worksheet after the last sheet and best-effort names it. Caller owns the result.</summary>
        public static Excel.Worksheet AddSheetAtEnd(Excel.Workbook wb, string name)
        {
            Excel.Sheets allSheets = null;
            object afterSheet = null;
            Excel.Sheets worksheets = null;
            Excel.Worksheet sheet;
            try
            {
                allSheets = wb.Sheets;
                afterSheet = allSheets[allSheets.Count];
                worksheets = wb.Worksheets;
                sheet = (Excel.Worksheet)worksheets.Add(Type.Missing, afterSheet, Type.Missing, Type.Missing);
            }
            finally
            {
                ComInterop.Release(afterSheet);
                ComInterop.Release(worksheets);
                ComInterop.Release(allSheets);
            }

            // Sheet-name collisions / invalid chars are expected — Excel keeps the auto name on failure.
            try { sheet.Name = name; }
            catch { /* invalid/duplicate name — keep Excel's auto-generated name */ }

            return sheet;
        }

        /// <summary>New project sheets start with column A on the left, independent of Excel's default direction.</summary>
        internal static Excel.Worksheet AddProjectSheet(Excel.Workbook wb, string name)
        {
            Excel.Worksheet sheet = AddSheetAtEnd(wb, name);
            try { sheet.DisplayRightToLeft = false; }
            catch (System.Runtime.InteropServices.COMException) { /* Keep the new sheet if Excel refuses the view change. */ }
            return sheet;
        }

        /// <summary>Clears an existing sheet: removes tables, AutoFilter, protection, then all content.</summary>
        public static void ClearSheet(Excel.Worksheet sheet)
        {
            if (sheet == null) return;

            Excel.ListObjects listObjects = null;
            try
            {
                listObjects = sheet.ListObjects;
                while (listObjects.Count > 0)
                {
                    Excel.ListObject lo = null;
                    try { lo = listObjects[1]; lo.Delete(); }
                    finally { ComInterop.Release(lo); }
                }
            }
            finally { ComInterop.Release(listObjects); }

            if (sheet.AutoFilterMode) sheet.AutoFilterMode = false;

            // The sheet may already be unprotected, or protected with a password we don't have —
            // Cells.Clear() below handles either case, so a failure here is expected and ignored.
            try { sheet.Unprotect(); } catch { /* already unprotected or password-protected */ }

            Excel.Range cells = null;
            try { cells = sheet.Cells; cells.Clear(); }
            finally { ComInterop.Release(cells); }
        }

        private static bool SheetExists(Excel.Workbook wb, string name)
        {
            Excel.Sheets sheets = null;
            try
            {
                sheets = wb.Worksheets;
                int count = sheets.Count;
                for (int i = 1; i <= count; i++)
                {
                    Excel.Worksheet s = null;
                    try
                    {
                        s = (Excel.Worksheet)sheets[i];
                        if (string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase)) return true;
                    }
                    finally { ComInterop.Release(s); }
                }
                return false;
            }
            finally { ComInterop.Release(sheets); }
        }

        private static void DeleteSheetIfExists(Excel.Workbook wb, string name)
        {
            // Caller is expected to have suppressed DisplayAlerts (BeginFastWrite) so Delete() is silent.
            Excel.Sheets sheets = null;
            try
            {
                sheets = wb.Worksheets;
                int count = sheets.Count;
                for (int i = 1; i <= count; i++)
                {
                    Excel.Worksheet s = null;
                    try
                    {
                        s = (Excel.Worksheet)sheets[i];
                        if (string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase))
                        {
                            s.Delete();
                            return;
                        }
                    }
                    finally { ComInterop.Release(s); }
                }
            }
            finally { ComInterop.Release(sheets); }
        }

        /// <summary>Derives a unique sheet name by appending " (n)" until it does not collide.</summary>
        public static string UniqueSheetName(Excel.Workbook wb, string baseName)
        {
            baseName = SanitizeSheetName(baseName);
            string name = baseName;
            int suffix = 1;
            while (SheetExists(wb, name))
            {
                string truncated = baseName.Length > 27 ? baseName.Substring(0, 27) : baseName;
                name = $"{truncated} ({suffix++})";
            }
            return name;
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 4: GRID WRITE  (bulk, single interop call each)
        // ════════════════════════════════════════════════════════════

        /// <summary>Bulk-writes the header text into row 1 via a single interop call.</summary>
        public static void WriteHeaderRow(Excel.Worksheet sheet, string[] headers)
        {
            if (sheet == null || headers == null || headers.Length == 0) return;

            int cols = headers.Length;
            var values = new object[1, cols];
            for (int i = 0; i < cols; i++) values[0, i] = headers[i];

            WithRange(sheet, 1, 1, 1, cols, range => range.Value2 = values);
        }

        /// <summary>
        /// Bulk-writes a 2D value block starting at <paramref name="startRow"/>, column 1, in a single
        /// interop call. <paramref name="values"/> is [rows, cols].
        /// </summary>
        public static void WriteDataBlock(Excel.Worksheet sheet, int startRow, object[,] values)
        {
            if (sheet == null || values == null) return;

            int rows = values.GetLength(0);
            int cols = values.GetLength(1);
            if (rows == 0 || cols == 0) return;

            WithRange(sheet, startRow, 1, startRow + rows - 1, cols, range => range.Value2 = values);
        }

        /// <summary>
        /// Bulk-writes a single column of strings starting at row 1 of <paramref name="col"/> in one
        /// interop call (replaces per-cell writes — Issue 15). Used for the hidden validation-list helper.
        /// </summary>
        public static void WriteColumnValues(Excel.Worksheet sheet, int col, string[] items)
        {
            if (sheet == null || items == null || items.Length == 0) return;

            int rows = items.Length;
            var values = new object[rows, 1];
            for (int i = 0; i < rows; i++) values[i, 0] = items[i];

            WithRange(sheet, 1, col, rows, col, range => range.Value2 = values);
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 5: TABLE (ListObject) + AUTOFILTER FALLBACK
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Creates an Excel Table (ListObject) over [1,1]:[totalRows,colCount]. Falls back to a plain
        /// AutoFilter if ListObject creation fails. <paramref name="totalRows"/> includes the header row.
        /// </summary>
        public static bool CreateTable(
            Excel.Worksheet sheet, int totalRows, int colCount, string tableName, string tableStyle,
            bool showAutoFilterDropdown, ILoggerService log = null)
        {
            if (sheet == null || totalRows <= 0 || colCount <= 0) return false;

            bool created = false;
            try
            {
                WithRange(sheet, 1, 1, totalRows, colCount, range =>
                {
                    Excel.ListObjects listObjects = null;
                    Excel.ListObject table = null;
                    try
                    {
                        listObjects = sheet.ListObjects;
                        table = listObjects.Add(
                            Excel.XlListObjectSourceType.xlSrcRange, range, Type.Missing, Excel.XlYesNoGuess.xlYes);

                        if (!string.IsNullOrEmpty(tableName))
                        {
                            try { table.Name = tableName; }
                            catch { /* duplicate/invalid table name — keep Excel's auto name */ }
                        }
                        if (!string.IsNullOrEmpty(tableStyle)) table.TableStyle = tableStyle;
                        table.ShowAutoFilterDropDown = showAutoFilterDropdown;
                        table.ShowTotals = false;
                        created = true;
                    }
                    finally
                    {
                        ComInterop.Release(table);
                        ComInterop.Release(listObjects);
                    }
                });
            }
            catch (Exception ex)
            {
                log?.LogWarning($"ListObject creation failed, falling back to AutoFilter: {ex.Message}", SourceName);
                ApplyAutoFilterFallback(sheet, colCount, totalRows, log);
                return false;
            }
            return created;
        }

        private static void ApplyAutoFilterFallback(Excel.Worksheet sheet, int colCount, int totalRows, ILoggerService log)
        {
            try
            {
                WithRange(sheet, 1, 1, totalRows, colCount, range =>
                    range.AutoFilter(1, Type.Missing, Excel.XlAutoFilterOperator.xlAnd, Type.Missing, true));
            }
            catch (Exception ex)
            {
                // AutoFilter is cosmetic — failure (e.g. empty range, merged cells) must not block export.
                log?.LogDebug($"AutoFilter fallback failed for '{SafeSheetName(sheet)}': {ex.Message}", SourceName);
            }
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 6: VIEW / FREEZE
        // ════════════════════════════════════════════════════════════

        /// <summary>Auto-fits ALL columns to content. Cosmetic — failure is ignored.</summary>
        public static void AutoFitColumns(Excel.Worksheet sheet)
        {
            if (sheet == null) return;

            Excel.Range columns = null;
            try { columns = sheet.Columns; columns.AutoFit(); }
            catch { /* AutoFit is cosmetic — ignore if Excel rejects it */ }
            finally { ComInterop.Release(columns); }
        }

        /// <summary>
        /// P1: row-guarded AutoFit for callers that have no fixed-width fallback of their own (e.g. the
        /// DataExplorer dev export). Above <see cref="AutoFitRowLimit"/> the content-measuring pass is
        /// skipped (default widths kept) and a warning is logged instead of freezing the UI thread.
        /// Returns true when AutoFit actually ran.
        /// </summary>
        public static bool AutoFitColumnsGuarded(Excel.Worksheet sheet, int rowCount, ILoggerService log = null, string context = null)
        {
            if (sheet == null) return false;
            if (rowCount > AutoFitRowLimit)
            {
                log?.LogWarning(
                    $"{context ?? "AutoFit"}: skipped for {rowCount} rows (exceeds the {AutoFitRowLimit}-row limit) — " +
                    "content-measuring AutoFit is too slow on the UI thread. Default column widths kept.",
                    SourceName);
                return false;
            }
            AutoFitColumns(sheet);
            return true;
        }

        /// <summary>Auto-fits a single column to content. Cosmetic — failure is ignored.</summary>
        public static void AutoFitColumn(Excel.Worksheet sheet, int col)
        {
            if (sheet == null) return;

            Excel.Range column = null;
            try { column = (Excel.Range)sheet.Columns[col]; column.AutoFit(); }
            catch { /* AutoFit is cosmetic — ignore if Excel rejects it */ }
            finally { ComInterop.Release(column); }
        }

        /// <summary>Freezes the top (header) row — DataExplorer style (SplitRow = 1 + FreezePanes).</summary>
        public static void FreezeTopRow(Excel.Application app, Excel.Worksheet sheet)
        {
            if (app == null || sheet == null) return;

            Excel.Window win = null;
            try
            {
                sheet.Activate();
                win = app.ActiveWindow;
                win.SplitRow = 1;
                win.FreezePanes = true;
            }
            catch { /* freeze is cosmetic — ignore if Excel is busy */ }
            finally { ComInterop.Release(win); }
        }

        /// <summary>
        /// Freezes rows/columns above-and-left of <paramref name="address"/> — ExportEngine style.
        /// <paramref name="rowOffset"/> shifts the anchor down by that many rows; pass the number of
        /// header-banner rows inserted above the table so the frozen row still tracks the real
        /// column-header row.
        /// </summary>
        public static void FreezePanesAt(Excel.Worksheet sheet, string address, int rowOffset = 0)
        {
            if (sheet == null || string.IsNullOrEmpty(address)) return;

            Excel.Application app = null;
            Excel.Window win = null;
            Excel.Range anchor = null;
            Excel.Range shifted = null;
            try
            {
                sheet.Activate();
                app = sheet.Application;
                win = app.ActiveWindow;
                win.FreezePanes = false;
                anchor = sheet.Range[address];
                shifted = rowOffset != 0 ? anchor.Offset[rowOffset, 0] : anchor;
                shifted.Select();
                win.FreezePanes = true;
            }
            catch { /* freeze is cosmetic — ignore if Excel is busy or the address is invalid */ }
            finally
            {
                if (shifted != null && !ReferenceEquals(shifted, anchor)) ComInterop.Release(shifted);
                ComInterop.Release(anchor);
                ComInterop.Release(win);
                ComInterop.Release(app);
            }
        }

        /// <summary>
        /// Inserts <paramref name="count"/> blank rows at the very top of the sheet, shifting all
        /// existing content (table, ListObject, footer) down. Used to make room for a header banner
        /// above an already-rendered table.
        /// </summary>
        public static void InsertRowsAtTop(Excel.Worksheet sheet, int count)
        {
            if (sheet == null || count < 1) return;

            Excel.Range rows = null;
            try
            {
                rows = sheet.Range["1:" + count];
                rows.Insert(Excel.XlInsertShiftDirection.xlShiftDown);
            }
            finally { ComInterop.Release(rows); }
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 7: NAME SANITIZERS (delegated to the pure, unit-tested Core.Utils.ExportNaming)
        // ════════════════════════════════════════════════════════════

        /// <summary>Sanitizes a worksheet name. See <see cref="ExportNaming.SanitizeSheetName"/>.</summary>
        public static string SanitizeSheetName(string name) => ExportNaming.SanitizeSheetName(name);

        /// <summary>Sanitizes a ListObject (table) name. See <see cref="ExportNaming.SanitizeTableName"/>.</summary>
        public static string SanitizeTableName(string key) => ExportNaming.SanitizeTableName(key);

        private static string SafeSheetName(Excel.Worksheet sheet)
        {
            try { return sheet?.Name; }
            catch { return "?"; }
        }
    }
}
