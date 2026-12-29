// ExcelResultSheetSteps.cs: carries out a result sheet plan's steps 1 to 6 in Excel (P3c, #303; design 3.6.9, 4.6).
// Every decision is ResultSheetPlanner's; this only renames, deletes, resizes, inserts and deletes rows, and clears.

using System;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using mbi.platform.editing;
using mbiXaddin.Infrastructure.Engines;
using mbiXaddin.Infrastructure.Interop;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>
    /// Carries out steps 1 to 6 of a <see cref="ResultSheetPlan"/> (its summary) on Excel's thread, inside the caller's
    /// <c>WorksheetRenderer.BeginFastWrite</c> scope. It rewrites in place by whole rows: it never deletes the sheet, never
    /// clears it whole (<c>ClearSheet</c> deletes every table, facts-excel 6.3), never selects, activates only to put back the
    /// sheet a new sheet took (<see cref="Open"/>). A sheet may also allow clearing the whole of an array
    /// that one of its row changes would split.
    /// </summary>
    internal static class ExcelResultSheetSteps
    {
        /// <summary>
        /// The sheet the plan writes to: added at the end under the plan's name when the plan creates it, otherwise found by
        /// that name. Runs on Excel's thread, inside the caller's fast-write scope. The sheet returned is the caller's to release.
        /// </summary>
        public static Excel.Worksheet Open(Excel.Workbook workbook, ResultSheetPlan plan)
        {
            if (workbook == null) throw new ArgumentNullException(nameof(workbook));
            CheckPlan(plan);

            if (!plan.CreatesSheet)
            {
                Excel.Worksheet found = ExcelResultSheetReader.FindWorksheet(workbook, plan.SheetName);
                if (found == null) throw new InvalidOperationException("The workbook has no sheet named '" + plan.SheetName + "'.");
                return found;
            }

            // Worksheets.Add makes the new sheet active; the sheet the user was on is put back, the one activation a result
            // write makes (design 4.6 rule 1 asks that the user is never moved).
            object active = null;
            Excel.Worksheet sheet = null;
            try
            {
                active = workbook.ActiveSheet;
                sheet = WorksheetRenderer.AddSheetAtEnd(workbook, plan.SheetName);
                if (string.Equals(sheet.Name, plan.SheetName, StringComparison.Ordinal))
                {
                    Excel.Worksheet added = sheet;
                    sheet = null;
                    return added;
                }

                // AddSheetAtEnd keeps Excel's own name when naming fails; such a sheet is never kept (design 4.2.4).
                try { sheet.Delete(); }
                catch (Exception) { /* the name is what is reported; a sheet left behind is Excel's empty "SheetN" */ }
                throw new InvalidOperationException("The sheet '" + plan.SheetName + "' could not be named.");
            }
            finally
            {
                if (active != null)
                {
                    try { active.GetType().InvokeMember("Activate", BindingFlags.InvokeMethod, null, active, null); }
                    catch (Exception) { /* the user stays on the new sheet; nothing is lost */ }
                }
                ComInterop.Release(sheet, active);
            }
        }

        /// <summary>
        /// Steps 1 to 6 of a rewrite in place, in the plan's order, once every kept table shows all its rows: renames, deletes, the total rows off that do not stay,
        /// shrinking resizes, row changes, growing resizes, clears. Nothing for a sheet the plan creates. The stamp is left as
        /// it is: the writer writes the new one last (the owner's answer on #303, «اترك الختم للنهاية»). Runs on Excel's
        /// thread, inside the caller's fast-write scope.
        /// </summary>
        public static void Prepare(Excel.Worksheet sheet, ResultSheet resultSheet, ResultSheetPlan plan)
        {
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));
            if (resultSheet == null) throw new ArgumentNullException(nameof(resultSheet));
            CheckPlan(plan);
            if (plan.CreatesSheet) return;

            // Excel writes a block over filtered rows into the wrong ones, and deletes only the rows that show (#1767).
            foreach (KeptTable kept in plan.KeptTables)
                WithTable(sheet, kept.FoundName, ShowAllRows);

            // Step 1: renames, so every later step finds a kept table under the module's name.
            foreach (KeptTable kept in plan.KeptTables.Where(k => !string.Equals(k.FoundName, k.Name, StringComparison.Ordinal)))
                WithTable(sheet, kept.FoundName, table => table.Name = kept.Name);

            // Step 2: deletes, and their cells, whether or not ListObject.Delete clears them (#374 item 11).
            foreach (string name in plan.TablesToDelete)
            {
                int firstRow = 0, firstColumn = 0, rows = 0, columns = 0;
                WithTable(sheet, name, table =>
                {
                    Excel.Range range = null;
                    try
                    {
                        range = table.Range;
                        firstRow = range.Row;
                        firstColumn = range.Column;
                        ExcelResultSheetReader.Size(range, out rows, out columns);
                    }
                    finally { ComInterop.Release(range); }
                    table.Delete();
                });
                WorksheetRenderer.WithRange(sheet, firstRow, firstColumn, firstRow + rows - 1, firstColumn + columns - 1, r => r.Clear());
            }

            // A table is resized without a total row; one that keeps it is never resized: the plan's row changes run inside it.
            foreach (KeptTable kept in plan.KeptTables.Where(k => !k.KeepsTotalRow))
                WithTable(sheet, kept.Name, table => TotalRowOff(sheet, table));

            // Excel refuses a whole-row insert through a table body alongside another table's header (#1855).
            // Release the extra rows before the insert. Step 5 gives the table its final size.
            foreach (KeptTable kept in plan.KeptTables.Where(k => k.RestoreEmptyBody))
                WithTable(sheet, kept.Name, RestoreEmptyBody);

            // Step 3: the tables that shrink, at their old header row, before the rows under them go.
            foreach (KeptTable kept in plan.KeptTables.Where(k => k.ResizeBeforeRowChanges))
                Resize(sheet, resultSheet, kept, kept.OldHeaderRow);

            // Step 4: whole rows, in the plan's order, each counted in the rows as they are when it runs.
            int lastColumn = resultSheet.ClearBlockingArrays && plan.RowChanges.Count != 0 ? LastUsedColumn(sheet) : 0;
            foreach (RowChange change in plan.RowChanges)
            {
                if (resultSheet.ClearBlockingArrays) ClearBlockingArrays(sheet, change, lastColumn);
                if (change.Kind == RowChangeKind.Insert) InsertRows(sheet, change.Row, change.Count);
                else WithRows(sheet, change.Row, change.Count, rows => rows.Delete(Excel.XlDeleteShiftDirection.xlShiftUp));
            }

            // Step 5: the tables that grow or keep their height, at their new header row.
            foreach (KeptTable kept in plan.KeptTables.Where(k => !k.ResizeBeforeRowChanges && !k.KeepsTotalRow))
                Resize(sheet, resultSheet, kept, kept.NewHeaderRow);

            // Step 6: the cells the old results held that the new ones do not cover: values and formats (#303 lane call 7).
            foreach (SheetRange clear in plan.ClearRanges)
                WorksheetRenderer.WithRange(sheet, clear.FirstRow, clear.FirstColumn, clear.LastRow, clear.LastColumn, r => r.Clear());
        }

        private static int LastUsedColumn(Excel.Worksheet sheet)
        {
            Excel.Range used = null, columns = null;
            try
            {
                used = sheet.UsedRange;
                columns = used.Columns;
                return used.Column + columns.Count - 1;
            }
            finally { ComInterop.Release(columns, used); }
        }

        // #1867: Excel refuses a partial array edit. In the usual case this takes one HasArray read
        // per cut, independent of the number of rows moving. Mixed ranges return DBNull in Excel 16.
        private static void ClearBlockingArrays(Excel.Worksheet sheet, RowChange change, int lastColumn)
        {
            bool HasArray(int row, int first, int last)
            {
                bool found = false;
                WorksheetRenderer.WithRange(sheet, row, first, row, last, range => found = !Equals(range.HasArray, false));
                return found;
            }

            SheetRange ArrayAt(int row, int column)
            {
                SheetRange bounds = null;
                WorksheetRenderer.WithCell(sheet, row, column, cell =>
                {
                    Excel.Range current = null;
                    try
                    {
                        current = cell.CurrentArray;
                        ExcelResultSheetReader.Size(current, out int rows, out int columns);
                        int top = current.Row, left = current.Column;
                        bounds = new SheetRange(top, top + rows - 1, left, left + columns - 1);
                    }
                    finally { ComInterop.Release(current); }
                });
                return bounds;
            }

            foreach (SheetRange array in change.SplitArrays(lastColumn, HasArray, ArrayAt))
                WorksheetRenderer.WithRange(sheet, array.FirstRow, array.FirstColumn, array.LastRow, array.LastColumn, r => r.ClearContents());
        }

        private static void RestoreEmptyBody(Excel.ListObject table)
        {
            Excel.Range header = null, original = null;
            try
            {
                header = table.HeaderRowRange;
                original = header.Resize[2, Type.Missing];
                table.Resize(original);
            }
            finally { ComInterop.Release(original, header); }
        }

        // Clears the choices of the table's filter, if any hides rows; its buttons stay.
        private static void ShowAllRows(Excel.ListObject table)
        {
            Excel.AutoFilter filter = null;
            try
            {
                filter = table.AutoFilter;
                if (filter != null && filter.FilterMode) filter.ShowAllData();
            }
            finally { ComInterop.Release(filter); }
        }

        // Inserts the rows in parts, each no longer than the rows already inserted and the one at the place: Excel refuses to
        // insert over rows that reach into the next table.
        private static void InsertRows(Excel.Worksheet sheet, int row, int count)
        {
            for (int inserted = 0; inserted < count;)
            {
                int part = Math.Min(inserted + 1, count - inserted);
                WithRows(sheet, row, part, rows => rows.Insert(Excel.XlInsertShiftDirection.xlShiftDown, Type.Missing));
                inserted += part;
            }
        }

        private static void WithRows(Excel.Worksheet sheet, int row, int count, Action<Excel.Range> body) =>
            WorksheetRenderer.WithRange(sheet, row, 1, row + count - 1, 1, r =>
            {
                Excel.Range entire = null;
                try
                {
                    entire = r.EntireRow;
                    body(entire);
                }
                finally { ComInterop.Release(entire); }
            });

        // Turns the table's total row off. Excel leaves it on, with no error, while a formula elsewhere refers to one of its
        // cells: they are then cut to the end of their row, taking the reference along, and deleted, so that the formula reads
        // #REF! as for any deleted cell, never another cell's number.
        private static void TotalRowOff(Excel.Worksheet sheet, Excel.ListObject table)
        {
            if (!table.ShowTotals) return;
            TurnTotals(sheet, table, false);
            if (!table.ShowTotals) return;

            Excel.Range totals = null;
            int row, columns;
            try
            {
                totals = table.TotalsRowRange;
                row = totals.Row;
                ExcelResultSheetReader.Size(totals, out _, out columns);
            }
            finally { ComInterop.Release(totals); }
            // In one piece, so that a reference to several of them goes along too.
            WorksheetRenderer.WithRange(sheet, row, 1, row, columns, cells =>
                WorksheetRenderer.WithRange(sheet, row, RawTable.SheetColumns - columns + 1, row, RawTable.SheetColumns, aside => cells.Cut(aside)));
            TurnTotals(sheet, table, false);
            WorksheetRenderer.WithRange(sheet, row, RawTable.SheetColumns - columns + 1, row, RawTable.SheetColumns,
                                        aside => aside.Delete(Excel.XlDeleteShiftDirection.xlShiftUp));
            if (table.ShowTotals) throw new InvalidOperationException("Excel keeps the total row of the table '" + table.Name + "'.");
        }

        // Shows the table's total row, or takes it off, and leaves every cell under the table where it stood. Excel moves those cells
        // down a row or up one, in the table's columns alone, unless a table under it holds them, so a note under the results would
        // come apart from what stands beside it (#1856). Excel is asked whether they moved, and only then is a row of cells taken out
        // under the total row, or put back where it was. The row that a total row takes is empty by now, and the results' own.
        internal static void TurnTotals(Excel.Worksheet sheet, Excel.ListObject table, bool shown)
        {
            int lastRow, columns;
            Excel.Range range = null;
            try
            {
                range = table.Range;
                ExcelResultSheetReader.Size(range, out int rows, out columns);
                lastRow = range.Row + rows - 1;
            }
            finally { ComInterop.Release(range); }

            // The first cell that is not the total row's: a cell held so goes along with what Excel moves.
            int under = shown && !table.ShowTotals ? lastRow + 2 : lastRow + 1, moved = 0;
            if (under > RawTable.LastSheetRow)
            {
                table.ShowTotals = shown;
                return;
            }

            WorksheetRenderer.WithCell(sheet, under, 1, cell =>
            {
                table.ShowTotals = shown;
                moved = cell.Row - under;
            });
            if (moved == 0) return;
            try
            {
                if (moved > 0)
                    WorksheetRenderer.WithRange(sheet, under, 1, under, columns, r => r.Delete(Excel.XlDeleteShiftDirection.xlShiftUp));
                else
                    WorksheetRenderer.WithRange(sheet, lastRow, 1, lastRow, columns, r => r.Insert(
                        Excel.XlInsertShiftDirection.xlShiftDown, Excel.XlInsertFormatOrigin.xlFormatFromRightOrBelow));
            }
            catch (COMException)
            {
                // What the user has under the results keeps Excel from it. The results are worth more than the place of a note.
            }
        }

        // A kept table resized to its new height without its total row, its header on headerRow and its first column 1 (the
        // planner refuses a module table anywhere else, TablesMoved).
        private static void Resize(Excel.Worksheet sheet, ResultSheet resultSheet, KeptTable kept, int headerRow)
        {
            ResultTable module = resultSheet.Tables.FirstOrDefault(t => string.Equals(t.Name, kept.Name, StringComparison.OrdinalIgnoreCase));
            if (module == null) throw new InvalidOperationException("The plan keeps the table '" + kept.Name + "', which the sheet does not write.");
            int bodyRows = kept.NewLastRow - kept.NewHeaderRow - (module.TotalRow != null ? 1 : 0);
            WithTable(sheet, kept.Name, table =>
                WorksheetRenderer.WithRange(sheet, headerRow, 1, headerRow + bodyRows, module.Columns.Count, r => table.Resize(r)));

            // The row under the body is where the writer shows the total row again. The plan counts it as the table's, so no
            // clear range covers it, and it may still hold an old body row or another block's title: values and formats go.
            if (module.TotalRow != null)
            {
                int totalRow = headerRow + bodyRows + 1;
                WorksheetRenderer.WithRange(sheet, totalRow, 1, totalRow, module.Columns.Count, r => r.Clear());
            }
        }

        // Finds the table, gives it to body, and releases it; a table the plan names that is not on the sheet throws.
        private static void WithTable(Excel.Worksheet sheet, string name, Action<Excel.ListObject> body)
        {
            Excel.ListObject table = null;
            try
            {
                table = ExcelResultSheetReader.FindTable(sheet, name);
                if (table == null) throw new InvalidOperationException("The table '" + name + "' is not on the sheet.");
                body(table);
            }
            finally { ComInterop.Release(table); }
        }

        private static void CheckPlan(ResultSheetPlan plan)
        {
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            if (plan.Refusal != null) throw new ArgumentException("A refused plan is not written.", nameof(plan));
        }
    }
}
