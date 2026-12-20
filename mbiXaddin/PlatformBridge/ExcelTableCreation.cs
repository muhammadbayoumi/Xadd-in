// ExcelTableCreation.cs: the Excel half of P2b, creating a module's missing tables (design 4.2.7 steps 1 and 2; D-S7 A).
// It reads the workbook's facts, follows the pure plan and check of mbi.platform, and rolls back what it created.

using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbiXaddin.Infrastructure.Engines;
using mbiXaddin.Infrastructure.Interop;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>
    /// Creates a module's missing tables in a workbook, on Excel's thread (design 4.2.7 steps 1 and 2). It checks first and
    /// writes nothing when a check fails. It creates the missing tables in the schemas' order and leaves present ones
    /// alone, so a second run creates only what is still missing. When a step fails, it deletes the sheets it created,
    /// best effort, and touches nothing else. It writes each created table's starting rows, and none into a table already
    /// present. It holds no COM object after it returns. The workbook is the caller's and is not released.
    /// </summary>
    internal static class ExcelTableCreation
    {
        /// <summary>
        /// Creates the module's tables the workbook does not hold yet, on Excel's thread (design 4.2.7 steps 1 and 2).
        /// Each table it creates gets its starting rows from <paramref name="startingRows"/>, keyed by table id, written in
        /// the same run, so a failure deletes the sheet with its rows. The faults of the schemas and of the starting rows
        /// (<see cref="TableCreationPlanner.Plan"/>, <see cref="TableSheetDraft.For(TableSchema, IReadOnlyList{IReadOnlyDictionary{string, CellValue}})"/>)
        /// reach the caller as exceptions, before anything is written.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="workbook"/> or <paramref name="schemas"/> is null.</exception>
        public static ExcelTableCreationResult Create(Excel.Workbook workbook, IReadOnlyList<TableSchema> schemas,
                                                      IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyDictionary<string, CellValue>>> startingRows)
        {
            if (workbook == null) throw new ArgumentNullException(nameof(workbook));
            if (schemas == null) throw new ArgumentNullException(nameof(schemas));

            bool protectedView = IsInProtectedView(workbook);
            bool sharedWorkbook = workbook.MultiUserEditing;
            bool structureProtected = WorksheetRenderer.IsStructureProtected(workbook);

            WorkbookNames names = ExcelTables.ReadNames(workbook);
            TableCreationPlan plan = TableCreationPlanner.Plan(schemas, names, startingRows);

            TableCreationBlock block = TableCreationCheck.Check(protectedView, sharedWorkbook, structureProtected, plan);
            if (block != TableCreationBlock.None)
                return new ExcelTableCreationResult(ExcelTableCreationStatus.Blocked, block, plan, null, null, null, null);

            if (plan.ToCreate.Count == 0)
                return new ExcelTableCreationResult(ExcelTableCreationStatus.Created, block, plan, null, null, null, null);

            // Every draft is made before writing begins, so a fault in the rows throws with the workbook untouched.
            List<TableSheetDraft> drafts = plan.ToCreate.Select(s => TableSheetDraft.For(s, plan.RowsFor(s))).ToList();

            var created = new List<string>();
            var listsLeftOut = new List<string>();
            Excel.Application app = null;
            try
            {
                app = workbook.Application;
                using (WorksheetRenderer.BeginFastWrite(app))
                {
                    try
                    {
                        foreach (TableSheetDraft draft in drafts)
                        {
                            ExcelTableSheet.Create(workbook, draft, created);
                            listsLeftOut.AddRange(draft.Columns.Where(c => c.ChoiceListLeftOut)
                                                       .Select(c => draft.TableName + "[" + c.Header + "]"));
                        }
                    }
                    catch (Exception ex)
                    {
                        // Still inside the fast-write scope, so Excel asks nothing while the sheets are deleted.
                        List<string> left = RollBack(workbook, created);
                        return new ExcelTableCreationResult(ExcelTableCreationStatus.Failed, block, plan, null, ex, left, null);
                    }
                }
            }
            finally
            {
                ComInterop.Release(app);
            }

            return new ExcelTableCreationResult(ExcelTableCreationStatus.Created, block, plan, created, null, null, listsLeftOut);
        }

        // Whether one of Excel's Protected View windows shows this workbook. On Excel's thread. ExcelResultSheets asks it too.
        internal static bool IsInProtectedView(Excel.Workbook workbook)
        {
            Excel.Application app = null;
            Excel.ProtectedViewWindows windows = null;
            try
            {
                app = workbook.Application;
                windows = app.ProtectedViewWindows;
                string fullName = workbook.FullName;
                int count = windows.Count;
                for (int i = 1; i <= count; i++)
                {
                    Excel.ProtectedViewWindow window = null;
                    Excel.Workbook shown = null;
                    try
                    {
                        window = windows[i];
                        shown = window.Workbook;
                        if (string.Equals(shown.FullName, fullName, StringComparison.OrdinalIgnoreCase)) return true;
                    }
                    finally
                    {
                        ComInterop.Release(shown);
                        ComInterop.Release(window);
                    }
                }

                return false;
            }
            finally
            {
                ComInterop.Release(windows);
                ComInterop.Release(app);
            }
        }

        // Deletes the sheets this run created, from the last to the first, each on its own; gives back the names it could
        // not delete, in the order tried. It touches no other sheet. On Excel's thread.
        private static List<string> RollBack(Excel.Workbook workbook, List<string> created)
        {
            var left = new List<string>();
            Excel.Sheets worksheets = null;
            try
            {
                worksheets = workbook.Worksheets;
                for (int i = created.Count - 1; i >= 0; i--)
                {
                    Excel.Worksheet sheet = null;
                    try
                    {
                        sheet = (Excel.Worksheet)worksheets[created[i]];
                        sheet.Delete();
                    }
                    catch (Exception)
                    {
                        left.Add(created[i]);
                    }
                    finally
                    {
                        ComInterop.Release(sheet);
                    }
                }
            }
            catch (Exception)
            {
                // The sheets collection itself could not be read: every sheet not yet tried is left.
                for (int i = created.Count - 1; i >= 0; i--)
                    if (!left.Contains(created[i])) left.Add(created[i]);
            }
            finally
            {
                ComInterop.Release(worksheets);
            }

            return left;
        }
    }
}
