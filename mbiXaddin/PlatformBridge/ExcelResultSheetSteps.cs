// ExcelResultSheetSteps.cs: carries out a result sheet plan's steps 1 to 6 in Excel (P3c, #303; design 3.6.9, 4.6).
// Every decision is ResultSheetPlanner's; this only renames, deletes, resizes, inserts and deletes rows, and clears.

using System;
using System.Linq;
using System.Reflection;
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
    /// sheet a new sheet took (<see cref="Open"/>), and touches no
    /// cell outside the plan's tables, rows and ranges.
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
        /// Steps 1 to 6 of a rewrite in place, in the plan's order: renames, deletes, every kept table's total row off,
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

            // The plan's rows count a total row, but ExistingTable carries no total-row flag (#374 item 16): every kept
            // table is resized without one, and the writer turns it on again where the module's table has one.
            foreach (KeptTable kept in plan.KeptTables)
                WithTable(sheet, kept.Name, table => { if (table.ShowTotals) table.ShowTotals = false; });

            // Step 3: the tables that shrink, at their old header row, before the rows under them go.
            foreach (KeptTable kept in plan.KeptTables.Where(k => k.ResizeBeforeRowChanges))
                Resize(sheet, resultSheet, kept, kept.OldHeaderRow);

            // Step 4: whole rows, in the plan's order, each counted in the rows as they are when it runs.
            foreach (RowChange change in plan.RowChanges)
            {
                WorksheetRenderer.WithRange(sheet, change.Row, 1, change.Row + change.Count - 1, 1, r =>
                {
                    Excel.Range entire = null;
                    try
                    {
                        entire = r.EntireRow;
                        if (change.Kind == RowChangeKind.Insert) entire.Insert(Excel.XlInsertShiftDirection.xlShiftDown, Type.Missing);
                        else entire.Delete(Excel.XlDeleteShiftDirection.xlShiftUp);
                    }
                    finally { ComInterop.Release(entire); }
                });
            }

            // Step 5: the tables that grow or keep their height, at their new header row.
            foreach (KeptTable kept in plan.KeptTables.Where(k => !k.ResizeBeforeRowChanges))
                Resize(sheet, resultSheet, kept, kept.NewHeaderRow);

            // Step 6: the cells the old results held that the new ones do not cover: values and formats (#303 lane call 7).
            foreach (SheetRange clear in plan.ClearRanges)
                WorksheetRenderer.WithRange(sheet, clear.FirstRow, clear.FirstColumn, clear.LastRow, clear.LastColumn, r => r.Clear());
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
