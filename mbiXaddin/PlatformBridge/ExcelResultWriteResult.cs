// ExcelResultWriteResult.cs: what ExcelResultWriter.Write returns (P3c, #303). COM-free, so Modules.Tests links it with
// ResultSheetsMap.cs and proves the map over every status (#638). Moved here from ExcelResultWriter.cs unchanged.

using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>How writing a result sheet set ended.</summary>
    internal enum ExcelResultWriteStatus
    {
        /// <summary>Every sheet of the set was written.</summary>
        Written,

        /// <summary>A sheet's plan refused (the owner's answers on #303); its <see cref="ResultSheetPlan.Refusal"/> says why. Nothing was written.</summary>
        Refused,

        /// <summary>A sheet must be added or deleted and the workbook's structure is protected. Nothing was written.</summary>
        StructureProtected,

        /// <summary>A printed sheet is protected against rewriting.</summary>
        SheetProtected,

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
        /// <summary>Records the completed sheets and any block or failure.</summary>
        public ExcelResultWriteResult(ExcelResultWriteStatus status, IEnumerable<ExcelResultSheetWritten> sheets = null, string sheetName = null,
                                      ResultSheetPlan plan = null, IEnumerable<string> tables = null, Exception error = null,
                                      string leftSheet = null, bool printedRewrite = false, bool deleting = false,
                                      IEnumerable<string> deletedSheets = null)
        {
            PrintedRewrite = printedRewrite;
            Deleting = deleting;
            DeletedSheets = (deletedSheets ?? Enumerable.Empty<string>()).ToList().AsReadOnly();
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
        /// <see cref="ResultSheetPlan.DroppedTables"/> may already be deleted. Null for printed sheets and other statuses.
        /// </summary>
        public ResultSheetPlan Plan { get; }

        /// <summary>Whether a failed printed sheet was being rewritten in place.</summary>
        public bool PrintedRewrite { get; }

        /// <summary>Whether a deletion was blocked or failed.</summary>
        public bool Deleting { get; }

        /// <summary>Forms successfully removed, including before a failure.</summary>
        public IReadOnlyList<string> DeletedSheets { get; }

        /// <summary>The kept tables whose header row is off, under their names on the sheet, for <see cref="ExcelResultWriteStatus.HeaderRowHidden"/>; otherwise empty.</summary>
        public IReadOnlyList<string> Tables { get; }

        /// <summary>The exception that stopped a write midway; otherwise <c>null</c>.</summary>
        public Exception Error { get; }

        /// <summary>For <see cref="ExcelResultWriteStatus.Failed"/>, a sheet this write added that Excel would not delete again; otherwise <c>null</c>.</summary>
        public string LeftSheet { get; }
    }
}
