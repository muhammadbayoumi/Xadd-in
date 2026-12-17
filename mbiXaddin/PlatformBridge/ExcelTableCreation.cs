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
    /// <summary>How creating a module's tables ended (design 4.2.7).</summary>
    internal enum ExcelTableCreationStatus
    {
        /// <summary>Every table to create was created, or none was missing.</summary>
        Created,

        /// <summary>A check stopped the creation before anything was written.</summary>
        Blocked,

        /// <summary>A step failed after writing began; the sheets this run created were deleted, as far as Excel allowed.</summary>
        Failed,
    }

    /// <summary>What creating a module's tables did (design 4.2.7).</summary>
    internal sealed class ExcelTableCreationResult
    {
        /// <summary>Stores a run's outcome; a null list is stored as an empty one.</summary>
        public ExcelTableCreationResult(ExcelTableCreationStatus status, TableCreationBlock block, TableCreationPlan plan,
                                        IReadOnlyList<string> createdSheets, Exception error, IReadOnlyList<string> sheetsLeft,
                                        IReadOnlyList<string> choiceListsLeftOut)
        {
            Status = status;
            Block = block;
            Plan = plan;
            CreatedSheets = Copy(createdSheets);
            Error = error;
            SheetsLeft = Copy(sheetsLeft);
            ChoiceListsLeftOut = Copy(choiceListsLeftOut);
        }

        /// <summary>How the run ended.</summary>
        public ExcelTableCreationStatus Status { get; }

        /// <summary>What stopped the creation when <see cref="Status"/> is <see cref="ExcelTableCreationStatus.Blocked"/>; otherwise <see cref="TableCreationBlock.None"/>.</summary>
        public TableCreationBlock Block { get; }

        /// <summary>
        /// The plan the run followed, always set: its <see cref="TableCreationPlan.SheetsTaken"/> and
        /// <see cref="TableCreationPlan.NamesTaken"/> say which names are in the way, and its
        /// <see cref="TableCreationPlan.ToCreate"/> and <see cref="TableCreationPlan.Present"/> what was missing and what was there.
        /// </summary>
        public TableCreationPlan Plan { get; }

        /// <summary>When <see cref="Status"/> is <see cref="ExcelTableCreationStatus.Created"/>, the sheets created, in the order created (empty when nothing was missing); otherwise empty.</summary>
        public IReadOnlyList<string> CreatedSheets { get; }

        /// <summary>The exception that stopped the run when <see cref="Status"/> is <see cref="ExcelTableCreationStatus.Failed"/>; otherwise <c>null</c>.</summary>
        public Exception Error { get; }

        /// <summary>When <see cref="Status"/> is <see cref="ExcelTableCreationStatus.Failed"/>, the sheets this run created that could not be deleted, in the order tried; otherwise empty.</summary>
        public IReadOnlyList<string> SheetsLeft { get; }

        /// <summary>
        /// When <see cref="Status"/> is <see cref="ExcelTableCreationStatus.Created"/>, each created column that has choices
        /// but got no in-cell list (<see cref="ColumnDraft.ChoiceListLeftOut"/>), as <c>Table[Header]</c>, in the order
        /// created; otherwise empty. The window reports them, so that a list left out is never silent.
        /// </summary>
        public IReadOnlyList<string> ChoiceListsLeftOut { get; }

        private static IReadOnlyList<string> Copy(IReadOnlyList<string> list) =>
            (list ?? new string[0]).ToList().AsReadOnly();
    }

    /// <summary>
    /// Creates a module's missing tables in a workbook, on Excel's thread (design 4.2.7 steps 1 and 2). It checks first and
    /// writes nothing when a check fails. It creates the missing tables in the schemas' order and leaves present ones
    /// alone, so a second run creates only what is still missing. When a step fails, it deletes the sheets it created,
    /// best effort, and touches nothing else. It writes no row of values (step 3 is the caller's), and holds no COM object
    /// after it returns. The workbook is the caller's and is not released.
    /// </summary>
    internal static class ExcelTableCreation
    {
        /// <summary>
        /// Creates the module's tables the workbook does not hold yet, on Excel's thread (design 4.2.7 steps 1 and 2).
        /// The schemas' own faults (<see cref="TableCreationPlanner.Plan"/>) reach the caller as exceptions.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="workbook"/> or <paramref name="schemas"/> is null.</exception>
        public static ExcelTableCreationResult Create(Excel.Workbook workbook, IReadOnlyList<TableSchema> schemas)
        {
            if (workbook == null) throw new ArgumentNullException(nameof(workbook));
            if (schemas == null) throw new ArgumentNullException(nameof(schemas));

            bool protectedView = IsInProtectedView(workbook);
            bool sharedWorkbook = workbook.MultiUserEditing;
            bool structureProtected = WorksheetRenderer.IsStructureProtected(workbook);

            WorkbookNames names = ExcelTables.ReadNames(workbook);
            TableCreationPlan plan = TableCreationPlanner.Plan(schemas, names);

            TableCreationBlock block = TableCreationCheck.Check(protectedView, sharedWorkbook, structureProtected, plan);
            if (block != TableCreationBlock.None)
                return new ExcelTableCreationResult(ExcelTableCreationStatus.Blocked, block, plan, null, null, null, null);

            if (plan.ToCreate.Count == 0)
                return new ExcelTableCreationResult(ExcelTableCreationStatus.Created, block, plan, null, null, null, null);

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
                        foreach (TableSchema schema in plan.ToCreate)
                        {
                            TableSheetDraft draft = TableSheetDraft.For(schema);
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
