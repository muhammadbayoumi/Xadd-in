// ExcelResultWriter.cs: writes a module's result sheet set into a workbook (P3c, #303; design 3.6.9, 4.6).
// It plans every sheet with mbi.platform's ResultSheetPlanner, then carries the plans out through the other P3c parts.

using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbiXaddin.Infrastructure.Engines;
using mbiXaddin.Infrastructure.Interop;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>How writing a result sheet set ended.</summary>
    internal enum ExcelResultWriteStatus
    {
        /// <summary>Every sheet of the set was written.</summary>
        Written,

        /// <summary>A sheet's plan refused (the owner's answers on #303); its <see cref="ResultSheetPlan.Refusal"/> says why. Nothing was written.</summary>
        Refused,

        /// <summary>A sheet must be added and the workbook's structure is protected. Nothing was written.</summary>
        StructureProtected,

        /// <summary>A rewrite would push the sheet's used rows past Excel's last row (#374 item 3). Nothing was written.</summary>
        RowsDoNotFit,

        /// <summary>A table the plan keeps has its header row switched off: the user's edit is reported, not fixed (#303 -7707308977). Nothing was written.</summary>
        HeaderRowHidden,

        /// <summary>
        /// A step failed after writing began. The sheets before it are written. A sheet this write added is deleted again, since
        /// nothing refers to it yet; one Excel would not delete is named in <see cref="ExcelResultWriteResult.LeftSheet"/>. A
        /// sheet rewritten in place is left as far as the write got, under its old stamp, which is written last (the owner on
        /// #303, «اترك الختم للنهاية»), and is not rolled back: undoing it could break references (facts-excel 6.3). The next
        /// press may then read it as changed by hand (R-02), or, when rows were already inserted, refuse it
        /// <see cref="ResultSheetRefusalKind.TablesMoved"/>, which no agreement lifts; the owner chose this knowing it
        /// (#303 -7748861389).
        /// </summary>
        Failed,
    }

    /// <summary>One sheet of the set, written.</summary>
    internal sealed class ExcelResultSheetWritten
    {
        public ExcelResultSheetWritten(string sheetName, bool created, bool isDiverted, string outputFingerprint,
                                       IEnumerable<string> droppedTables, IEnumerable<string> changedTables, Exception pageSetupError)
        {
            SheetName = sheetName;
            Created = created;
            IsDiverted = isDiverted;
            OutputFingerprint = outputFingerprint;
            DroppedTables = (droppedTables ?? Enumerable.Empty<string>()).ToList().AsReadOnly();
            ChangedTables = (changedTables ?? Enumerable.Empty<string>()).ToList().AsReadOnly();
            PageSetupError = pageSetupError;
        }

        /// <summary>The sheet's name, as written.</summary>
        public string SheetName { get; }

        /// <summary>Whether the sheet was added.</summary>
        public bool Created { get; }

        /// <summary>Whether the results went to "(n)" because the sheet of their name is someone else's: the user is told (R-05).</summary>
        public bool IsDiverted { get; }

        /// <summary>The output fingerprint stamped in row 4, of the values as Excel holds them after the write.</summary>
        public string OutputFingerprint { get; }

        /// <summary>The tables of earlier table layouts deleted for good; the user is told (answer 5).</summary>
        public IReadOnlyList<string> DroppedTables { get; }

        /// <summary>The tables created again with other columns, with the user's agreement (answer 7).</summary>
        public IReadOnlyList<string> ChangedTables { get; }

        /// <summary>Why the page setup was not applied, most often no printer; <c>null</c> when it was. The results stand (the owner on #303).</summary>
        public Exception PageSetupError { get; }
    }

    /// <summary>What writing a result sheet set did.</summary>
    internal sealed class ExcelResultWriteResult
    {
        public ExcelResultWriteResult(ExcelResultWriteStatus status, IEnumerable<ExcelResultSheetWritten> sheets = null, string sheetName = null,
                                      ResultSheetPlan plan = null, IEnumerable<string> tables = null, Exception error = null,
                                      string leftSheet = null)
        {
            LeftSheet = leftSheet;
            Status = status;
            Sheets = (sheets ?? Enumerable.Empty<ExcelResultSheetWritten>()).ToList().AsReadOnly();
            SheetName = sheetName;
            Plan = plan;
            Tables = (tables ?? Enumerable.Empty<string>()).ToList().AsReadOnly();
            Error = error;
        }

        /// <summary>How it ended.</summary>
        public ExcelResultWriteStatus Status { get; }

        /// <summary>The sheets written, in the set's order: all of them when written, those before the failure when one failed, otherwise none.</summary>
        public IReadOnlyList<ExcelResultSheetWritten> Sheets { get; }

        /// <summary>The sheet refused, blocked or failed; <c>null</c> when every sheet was written.</summary>
        public string SheetName { get; }

        /// <summary>
        /// For <see cref="ExcelResultWriteStatus.Refused"/>, the refused plan, whose <see cref="ResultSheetPlan.Refusal"/> says why
        /// and what is in the way; for <see cref="ExcelResultWriteStatus.Failed"/>, the plan of the sheet that failed, whose
        /// <see cref="ResultSheetPlan.DroppedTables"/> may already be deleted; otherwise <c>null</c>.
        /// </summary>
        public ResultSheetPlan Plan { get; }

        /// <summary>The kept tables whose header row is off, under their names on the sheet, for <see cref="ExcelResultWriteStatus.HeaderRowHidden"/>; otherwise empty.</summary>
        public IReadOnlyList<string> Tables { get; }

        /// <summary>The exception that stopped a write midway; otherwise <c>null</c>.</summary>
        public Exception Error { get; }

        /// <summary>For <see cref="ExcelResultWriteStatus.Failed"/>, a sheet this write added that Excel would not delete again; otherwise <c>null</c>.</summary>
        public string LeftSheet { get; }
    }

    /// <summary>
    /// Writes a module's result sheet set into a workbook on Excel's thread (design 3.6.9, 4.6). It plans every sheet first,
    /// and writes nothing when one refuses. A sheet already written is rewritten in place, by whole rows, so every reference
    /// into it keeps working; no sheet of the user's or of earlier results is deleted or cleared whole, and the user stays on
    /// their sheet. Protected View and legacy shared workbooks are the caller's to refuse first (W-01, W-04; D-S4, #171). Text is written as
    /// text, the values in blocks, then the formats and the page setup, and each sheet's stamp last, with the input
    /// fingerprint it is given and the output fingerprint of the values read back. Like every write, it clears Excel's undo
    /// list (design 4.6 rule 1; SP-E1 Q2). It holds no COM object after it returns; the workbook is the caller's.
    /// </summary>
    internal static class ExcelResultWriter
    {
        /// <summary>
        /// Writes <paramref name="set"/> into <paramref name="workbook"/>. The input fingerprint is stamped as given: checking it
        /// against the tables is the caller's (design 3.6.9; #303 -7672428317 point 1). Runs on Excel's thread.
        /// </summary>
        public static ExcelResultWriteResult Write(Excel.Workbook workbook, ResultSheetSet set, string inputFingerprint, IContentHasher hasher,
                                                   ResultSheetAgreements agreed = ResultSheetAgreements.None)
        {
            if (workbook == null) throw new ArgumentNullException(nameof(workbook));
            if (set == null) throw new ArgumentNullException(nameof(set));
            if (hasher == null) throw new ArgumentNullException(nameof(hasher));
            if (!ResultSheetWrite.IsFingerprint(inputFingerprint))
                throw new ArgumentException("The input fingerprint is 64 lowercase hexadecimal digits.", nameof(inputFingerprint));

            // Every sheet is planned against one read of the names before any is written, so a refusal writes nothing
            // (#303 lane call 5); a set's sheets never share a name or a table name.
            WorkbookNames names = ExcelTables.ReadNames(workbook);
            var plans = new List<KeyValuePair<ResultSheet, ResultSheetPlan>>(set.Sheets.Count);
            var planned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ResultSheet sheet in set.Sheets)
            {
                var hidden = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var found = new Dictionary<string, ExistingSheet>(StringComparer.Ordinal);
                ResultSheetPlan plan = ResultSheetPlanner.Plan(set.Stamp, sheet, names, name =>
                {
                    ExistingSheet existing = ExcelResultSheetReader.Inspect(workbook, name, hidden);
                    found[name] = existing;
                    return existing;
                }, agreed);

                if (plan.Refusal != null)
                    return new ExcelResultWriteResult(ExcelResultWriteStatus.Refused, sheetName: plan.SheetName, plan: plan);
                if (!plan.CreatesSheet)
                {
                    // Only a table the plan keeps stops the write: a user's table with its header off is not in the way.
                    List<string> keptHidden = plan.KeptTables.Select(k => k.FoundName).Where(hidden.Contains).ToList();
                    if (keptHidden.Count > 0)
                        return new ExcelResultWriteResult(ExcelResultWriteStatus.HeaderRowHidden, sheetName: plan.SheetName, tables: keptHidden);
                    if (!ResultSheetWrite.RowsFit(plan, found[plan.SheetName].LastUsedRow))
                        return new ExcelResultWriteResult(ExcelResultWriteStatus.RowsDoNotFit, sheetName: plan.SheetName);
                }
                if (!planned.Add(plan.SheetName))
                    throw new InvalidOperationException("Two sheets of the set are written to '" + plan.SheetName + "'.");
                plans.Add(new KeyValuePair<ResultSheet, ResultSheetPlan>(sheet, plan));
            }

            ResultSheetPlan adding = plans.Select(p => p.Value).FirstOrDefault(p => p.CreatesSheet);
            if (adding != null && WorksheetRenderer.IsStructureProtected(workbook))
                return new ExcelResultWriteResult(ExcelResultWriteStatus.StructureProtected, sheetName: adding.SheetName);

            var written = new List<ExcelResultSheetWritten>(plans.Count);
            Excel.Application app = null;
            try
            {
                app = workbook.Application;
                // Events off for this one bounded write (design 3.6.9, 4.6 rule 5).
                using (WorksheetRenderer.BeginFastWrite(app))
                {
                    foreach (KeyValuePair<ResultSheet, ResultSheetPlan> pair in plans)
                    {
                        try
                        {
                            written.Add(WriteSheet(workbook, set.Stamp, pair.Key, pair.Value, inputFingerprint, hasher));
                        }
                        catch (Exception ex)
                        {
                            string left = pair.Value.CreatesSheet && !DeleteAdded(workbook, pair.Value.SheetName) ? pair.Value.SheetName : null;
                            return new ExcelResultWriteResult(ExcelResultWriteStatus.Failed, written, pair.Value.SheetName, pair.Value,
                                                              error: ex, leftSheet: left);
                        }
                    }
                }
            }
            finally { ComInterop.Release(app); }

            return new ExcelResultWriteResult(ExcelResultWriteStatus.Written, written);
        }

        // Deletes a sheet this write added, alerts off in the fast-write scope; false when Excel would not (ExcelTableCreation's RollBack).
        private static bool DeleteAdded(Excel.Workbook workbook, string sheetName)
        {
            Excel.Worksheet added = null;
            try
            {
                added = ExcelResultSheetReader.FindWorksheet(workbook, sheetName);
                if (added == null) return true;
                added.Delete();
                return true;
            }
            catch (Exception) { return false; }
            finally { ComInterop.Release(added); }
        }

        /// <summary>
        /// One sheet: open, prepare, write, read the tables back for the output fingerprint, page setup, then the stamp. Runs on
        /// Excel's thread, inside the caller's fast-write scope.
        /// </summary>
        private static ExcelResultSheetWritten WriteSheet(Excel.Workbook workbook, ResultStamp stamp, ResultSheet sheet, ResultSheetPlan plan,
                                                         string inputFingerprint, IContentHasher hasher)
        {
            Excel.Worksheet worksheet = null;
            try
            {
                worksheet = ExcelResultSheetSteps.Open(workbook, plan);
                ExcelResultSheetSteps.Prepare(worksheet, sheet, plan);
                ResultSheetWrite write = ResultSheetWrite.Of(stamp, sheet, plan);
                ExcelResultSheetContent.Write(worksheet, write);

                // The output fingerprint is of the values as Excel holds them after the write (design 4.6 row 5, R-02).
                IReadOnlyList<ResultTableCells> cells = ExcelResultSheetReader.ReadTables(worksheet, sheet.Tables.Select(t => t.Name).ToList());
                string output = ResultFingerprints.Of(cells, hasher);
                Exception pageSetupError = ExcelResultSheetContent.ApplyPageSetup(worksheet, sheet.PageSetup, write);

                // The stamp last (the owner on #303, «اترك الختم للنهاية»): a write cut off before it leaves the old one.
                ExcelResultSheetContent.WriteStamp(worksheet, write, stamp.Cells(inputFingerprint, output, plan.Layout.LastRow));
                return new ExcelResultSheetWritten(plan.SheetName, plan.CreatesSheet, plan.IsDiverted, output,
                                                   plan.DroppedTables, plan.ChangedTables, pageSetupError);
            }
            finally { ComInterop.Release(worksheet); }
        }
    }
}
