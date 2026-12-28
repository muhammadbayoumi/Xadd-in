using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;

namespace mbi.platform.modules
{
    /// <summary>How a write through <c>IResultSheets</c> ended (#638).</summary>
    public enum ResultSheetsWriteStatus
    {
        /// <summary>Every sheet of the set was written.</summary>
        Written,

        /// <summary>A sheet's plan refused; <see cref="ResultSheetsWrite.Refusal"/> says why, and an agreement may lift it. Nothing was written.</summary>
        Refused,

        /// <summary>The workbook or a sheet cannot be written as it stands; <see cref="ResultSheetsWrite.Block"/> says why. Nothing was written.</summary>
        Blocked,

        /// <summary>
        /// A step failed after writing began. The sheets before it are written. A sheet this write added is deleted again,
        /// unless Excel would not (<see cref="ResultSheetsWrite.LeftSheet"/>); a sheet rewritten in place is left as far as
        /// the write got (<see cref="ResultSheetsWrite.CutOffSheet"/>), and may have lost tables of earlier layouts
        /// (<see cref="ResultSheetsWrite.PossiblyDroppedTables"/>).
        /// </summary>
        Failed,
    }

    /// <summary>Why a write is <see cref="ResultSheetsWriteStatus.Blocked"/>.</summary>
    public enum ResultSheetsBlock
    {
        /// <summary>Not blocked.</summary>
        None,

        /// <summary>The workbook of the press is no longer open.</summary>
        WorkbookClosed,

        /// <summary>The workbook is open in Protected View, which takes no write (W-01).</summary>
        ProtectedView,

        /// <summary>The workbook is a legacy shared workbook, which takes no table (W-04; D-S4, #171).</summary>
        SharedWorkbook,

        /// <summary>A sheet must be added or deleted and the workbook's structure is protected.</summary>
        StructureProtected,

        /// <summary>A rewrite would push the sheet's used rows past Excel's last row (#374 item 3).</summary>
        RowsDoNotFit,

        /// <summary>A table the plan keeps has its header row switched off: the user's edit is reported, not fixed (#303 -7707308977).</summary>
        HeaderRowHidden,

        /// <summary>A printed sheet to rewrite is protected.</summary>
        SheetProtected,
    }

    /// <summary>The printed operation that could not be completed.</summary>
    public enum PrintedOperation
    {
        /// <summary>No printed operation failed.</summary>
        None,
        /// <summary>Add a form.</summary>
        Create,
        /// <summary>Delete an obsolete form.</summary>
        Delete,
        /// <summary>Rewrite an existing form.</summary>
        Rewrite,
    }

    /// <summary>One sheet of the set, written.</summary>
    public sealed class WrittenResultSheet
    {
        /// <summary>Creates the record of one sheet written.</summary>
        public WrittenResultSheet(string sheetName, bool created, bool isDiverted, string outputFingerprint,
                                  IEnumerable<string> droppedTables, IEnumerable<string> changedTables, bool pageSetupApplied)
        {
            if (string.IsNullOrWhiteSpace(sheetName)) throw new ArgumentException("A sheet name is required.", nameof(sheetName));
            if (!ResultSheetWrite.IsFingerprint(outputFingerprint))
                throw new ArgumentException("The output fingerprint is 64 lowercase hexadecimal digits.", nameof(outputFingerprint));
            SheetName = sheetName;
            Created = created;
            IsDiverted = isDiverted;
            OutputFingerprint = outputFingerprint;
            DroppedTables = (droppedTables ?? Enumerable.Empty<string>()).ToList().AsReadOnly();
            ChangedTables = (changedTables ?? Enumerable.Empty<string>()).ToList().AsReadOnly();
            PageSetupApplied = pageSetupApplied;
        }

        /// <summary>The sheet's name, as written.</summary>
        public string SheetName { get; }

        /// <summary>Whether the sheet was added; otherwise it was rewritten in place.</summary>
        public bool Created { get; }

        /// <summary>Whether the results went to "(n)" because the sheet of their name is someone else's: the user is told (R-05).</summary>
        public bool IsDiverted { get; }

        /// <summary>The output fingerprint stamped on the sheet, of the values as Excel holds them after the write.</summary>
        public string OutputFingerprint { get; }

        /// <summary>The tables of earlier table layouts deleted for good; the user is told (the owner's answer 5 on #303).</summary>
        public IReadOnlyList<string> DroppedTables { get; }

        /// <summary>The tables created again with other columns, with the user's agreement (the owner's answer 7 on #303).</summary>
        public IReadOnlyList<string> ChangedTables { get; }

        /// <summary>Whether the page setup was applied; most often it is not for want of a printer. The results stand either way (#303).</summary>
        public bool PageSetupApplied { get; }
    }

    /// <summary>What a write through <c>IResultSheets</c> did (#638). The host builds it through the four factories.</summary>
    public sealed class ResultSheetsWrite
    {
        private static readonly IReadOnlyList<WrittenResultSheet> NoSheets = new WrittenResultSheet[0];
        private static readonly IReadOnlyList<string> NoTables = new string[0];

        private ResultSheetsWrite(ResultSheetsWriteStatus status, IReadOnlyList<WrittenResultSheet> sheets, string sheetName,
                                  ResultSheetRefusal refusal, ResultSheetsBlock block, IReadOnlyList<string> tables, Exception error,
                                  string leftSheet, string cutOffSheet, IReadOnlyList<string> possiblyDroppedTables,
                                  IEnumerable<string> deletedSheets = null, PrintedOperation printedAction = PrintedOperation.None)
        {
            Status = status;
            Sheets = sheets;
            SheetName = sheetName;
            Refusal = refusal;
            Block = block;
            Tables = tables;
            Error = error;
            LeftSheet = leftSheet;
            CutOffSheet = cutOffSheet;
            PossiblyDroppedTables = possiblyDroppedTables;
            DeletedSheets = (deletedSheets ?? NoTables).ToList().AsReadOnly();
            PrintedAction = printedAction;
        }

        /// <summary>How it ended.</summary>
        public ResultSheetsWriteStatus Status { get; }

        /// <summary>The sheets written, in the set's order: all of them when written, those before the failure when one failed, otherwise none.</summary>
        public IReadOnlyList<WrittenResultSheet> Sheets { get; }

        /// <summary>Obsolete forms actually deleted before completion or failure.</summary>
        public IReadOnlyList<string> DeletedSheets { get; }

        /// <summary>The printed operation that failed or was blocked, if known.</summary>
        public PrintedOperation PrintedAction { get; }

        /// <summary>The sheet refused, blocked or failed; <c>null</c> when written, and when a block is the whole workbook's.</summary>
        public string SheetName { get; }

        /// <summary>For <see cref="ResultSheetsWriteStatus.Refused"/>, the plan's refusal, which says why and what is in the way; otherwise <c>null</c>.</summary>
        public ResultSheetRefusal Refusal { get; }

        /// <summary>For <see cref="ResultSheetsWriteStatus.Blocked"/>, why; otherwise <see cref="ResultSheetsBlock.None"/>.</summary>
        public ResultSheetsBlock Block { get; }

        /// <summary>For <see cref="ResultSheetsBlock.HeaderRowHidden"/>, the kept tables whose header row is off, under their names on the sheet; otherwise empty.</summary>
        public IReadOnlyList<string> Tables { get; }

        /// <summary>For <see cref="ResultSheetsWriteStatus.Failed"/>, the exception that stopped the write, for the log: its type only, since its message may hold a path; otherwise <c>null</c>.</summary>
        public Exception Error { get; }

        /// <summary>For <see cref="ResultSheetsWriteStatus.Failed"/>, a sheet this write added that Excel would not delete again; otherwise <c>null</c>.</summary>
        public string LeftSheet { get; }

        /// <summary>
        /// For <see cref="ResultSheetsWriteStatus.Failed"/> on a sheet rewritten in place that is still in the workbook, that sheet;
        /// otherwise <c>null</c>, and also when the sheet was gone before the write reached it, since nothing of it was cut off. It
        /// is left as far as the write got, under its old stamp, which is written last (the owner on #303, «اترك الختم للنهاية»).
        /// The next press may refuse it: when rows were already inserted or deleted it refuses <see cref="ResultSheetRefusalKind.TablesMoved"/>,
        /// which no agreement lifts (#303 -7748861389); otherwise it may read the sheet as changed by hand, which an agreement can
        /// lift. So the module tells the user what to do: <see cref="ResultSheetsCopy.CutOffBody"/> (#533 item 1).
        /// </summary>
        public string CutOffSheet { get; }

        /// <summary>
        /// For <see cref="ResultSheetsWriteStatus.Failed"/> with a <see cref="CutOffSheet"/>, the tables of earlier layouts the write was
        /// to delete from it, which may already be gone for good; the user is told, as after a write (the owner's answer 5 on #303).
        /// Otherwise empty.
        /// </summary>
        public IReadOnlyList<string> PossiblyDroppedTables { get; }

        /// <summary>Every sheet of the set was written: <paramref name="sheets"/>, in the set's order.</summary>
        public static ResultSheetsWrite Written(IEnumerable<WrittenResultSheet> sheets, IEnumerable<string> deletedSheets = null)
        {
            if (sheets == null) throw new ArgumentNullException(nameof(sheets));
            List<WrittenResultSheet> list = sheets.ToList();
            if (list.Count == 0) throw new ArgumentException("A written set has at least one sheet.", nameof(sheets));
            if (list.Any(s => s == null)) throw new ArgumentException("A sheet is missing.", nameof(sheets));
            return new ResultSheetsWrite(ResultSheetsWriteStatus.Written, list.AsReadOnly(), null, null, ResultSheetsBlock.None, NoTables,
                                         null, null, null, NoTables, deletedSheets);
        }

        /// <summary>The plan of <paramref name="sheetName"/> refused, for <paramref name="refusal"/>'s reason. Nothing was written.</summary>
        public static ResultSheetsWrite Refused(string sheetName, ResultSheetRefusal refusal)
        {
            if (string.IsNullOrWhiteSpace(sheetName)) throw new ArgumentException("A sheet name is required.", nameof(sheetName));
            if (refusal == null) throw new ArgumentNullException(nameof(refusal));
            return new ResultSheetsWrite(ResultSheetsWriteStatus.Refused, NoSheets, sheetName, refusal, ResultSheetsBlock.None, NoTables,
                                         null, null, null, NoTables);
        }

        /// <summary>
        /// The write is blocked for <paramref name="block"/>. Nothing was written. A block of the whole workbook
        /// (<see cref="ResultSheetsBlock.WorkbookClosed"/>, <see cref="ResultSheetsBlock.ProtectedView"/>,
        /// <see cref="ResultSheetsBlock.SharedWorkbook"/>) names no sheet; the others name the sheet, and
        /// <see cref="ResultSheetsBlock.HeaderRowHidden"/> alone names its tables.
        /// </summary>
        public static ResultSheetsWrite Blocked(ResultSheetsBlock block, string sheetName = null, IEnumerable<string> tables = null, bool deleting = false)
        {
            List<string> named = (tables ?? Enumerable.Empty<string>()).ToList();
            switch (block)
            {
                case ResultSheetsBlock.WorkbookClosed:
                case ResultSheetsBlock.ProtectedView:
                case ResultSheetsBlock.SharedWorkbook:
                    if (sheetName != null) throw new ArgumentException("A block of the whole workbook names no sheet.", nameof(sheetName));
                    break;
                case ResultSheetsBlock.StructureProtected:
                case ResultSheetsBlock.SheetProtected:
                case ResultSheetsBlock.RowsDoNotFit:
                case ResultSheetsBlock.HeaderRowHidden:
                    if (string.IsNullOrWhiteSpace(sheetName)) throw new ArgumentException("A block of a sheet names the sheet.", nameof(sheetName));
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(block), block, "Not a block.");
            }
            if ((block == ResultSheetsBlock.HeaderRowHidden) != (named.Count > 0))
                throw new ArgumentException("Only a hidden header row names tables, and it names at least one.", nameof(tables));
            if (named.Any(string.IsNullOrWhiteSpace)) throw new ArgumentException("A table name is missing.", nameof(tables));
            return new ResultSheetsWrite(ResultSheetsWriteStatus.Blocked, NoSheets, sheetName, null, block, named.AsReadOnly(),
                                         null, null, null, NoTables, printedAction: deleting ? PrintedOperation.Delete : PrintedOperation.None);
        }

        /// <summary>
        /// The write of <paramref name="sheetName"/> failed with <paramref name="error"/> after <paramref name="written"/> were
        /// written. <paramref name="cutOff"/> is true for a sheet rewritten in place that is still in the workbook, which is then
        /// <see cref="CutOffSheet"/>; it is false for a sheet added, and for an in-place sheet already gone when the write reached it.
        /// A sheet added that Excel would not delete again is <paramref name="leftSheet"/>, which can only be that sheet. The tables
        /// the cut-off sheet may have lost are <paramref name="possiblyDroppedTables"/>.
        /// </summary>
        public static ResultSheetsWrite Failed(IEnumerable<WrittenResultSheet> written, string sheetName, bool cutOff, string leftSheet,
                                               Exception error, IEnumerable<string> possiblyDroppedTables = null,
                                               IEnumerable<string> deletedSheets = null, PrintedOperation printedAction = PrintedOperation.None)
        {
            if (string.IsNullOrWhiteSpace(sheetName)) throw new ArgumentException("A sheet name is required.", nameof(sheetName));
            if (error == null) throw new ArgumentNullException(nameof(error));
            if (leftSheet != null && (cutOff || !string.Equals(leftSheet, sheetName, StringComparison.Ordinal)))
                throw new ArgumentException("Only the sheet this write added and failed on can be left.", nameof(leftSheet));
            List<WrittenResultSheet> list = (written ?? Enumerable.Empty<WrittenResultSheet>()).ToList();
            if (list.Any(s => s == null)) throw new ArgumentException("A sheet is missing.", nameof(written));
            List<string> dropped = (possiblyDroppedTables ?? Enumerable.Empty<string>()).ToList();
            if (dropped.Count > 0 && !cutOff)
                throw new ArgumentException("Only a sheet cut off can have lost tables.", nameof(possiblyDroppedTables));
            if (dropped.Any(string.IsNullOrWhiteSpace)) throw new ArgumentException("A table name is missing.", nameof(possiblyDroppedTables));
            return new ResultSheetsWrite(ResultSheetsWriteStatus.Failed, list.AsReadOnly(), sheetName, null, ResultSheetsBlock.None, NoTables,
                                         error, leftSheet, cutOff ? sheetName : null, dropped.AsReadOnly(), deletedSheets, printedAction);
        }
    }

    /// <summary>
    /// The words a module shows after a write through <c>IResultSheets</c> (#638). The first is the message after a write
    /// cut off midway (#533 item 1): the sheet is left as far as the write got and the next press may refuse it, so the words say
    /// what to do. The owner chose these words on 2026-12-17 (#638 -7799091212).
    /// </summary>
    public static class ResultSheetsCopy
    {
        /// <summary>The title after a write cut off midway: "<paramref name="moduleName"/> couldn't finish the results".</summary>
        public static string CutOffTitle(string moduleName)
        {
            if (moduleName == null) throw new ArgumentNullException(nameof(moduleName));
            return moduleName + " couldn't finish the results";
        }

        /// <summary>
        /// Why the results are not in the workbook, and what helps, for a window that saves the workbook all the same (#1956, section 4.3); null where they are.
        /// What an agreement would lift is told too, though that window gives every one.
        /// </summary>
        public static string WhyNot(ResultSheetsWrite write)
        {
            if (write == null) throw new ArgumentNullException(nameof(write));
            string sheet = write.SheetName == null ? null : "The sheet " + write.SheetName;
            switch (write.Status)
            {
                case ResultSheetsWriteStatus.Written:
                    return null;
                case ResultSheetsWriteStatus.Failed:
                    if (write.PrintedAction == PrintedOperation.Delete)
                        return sheet + " could not be deleted. The reason is in the Log Viewer.";
                    if (write.PrintedAction == PrintedOperation.Create)
                        return sheet + (write.LeftSheet == null ? " could not be added." : " was added but could not be finished or removed.")
                            + " The reason is in the Log Viewer.";
                    return sheet + " could not be finished, so it may hold only part of the results. The reason is in the Log Viewer.";
                case ResultSheetsWriteStatus.Refused:
                    switch (write.Refusal.Kind)
                    {
                        case ResultSheetRefusalKind.UserTableAmongResults:
                            return sheet + " has a table of yours where the results go. Move it to another sheet.";
                        case ResultSheetRefusalKind.NameTaken:
                            return "A name in the workbook is one that " + write.SheetName + " needs for its table. Rename it.";
                        case ResultSheetRefusalKind.NoFreeName:
                            return "Too many sheets are called " + write.SheetName + ". Delete some of them.";
                        default:
                            return sheet + " or its tables were changed by hand. Delete that sheet, and it is made anew.";
                    }
                default:
                    switch (write.Block)
                    {
                        case ResultSheetsBlock.WorkbookClosed:
                            return "The workbook is closed.";
                        case ResultSheetsBlock.ProtectedView:
                            return "The workbook is open in Protected View. Enable editing there.";
                        case ResultSheetsBlock.SharedWorkbook:
                            return "The workbook is shared, and a shared one takes no tables. Stop sharing it.";
                        case ResultSheetsBlock.StructureProtected:
                            return "The workbook's structure is protected, so " + write.SheetName +
                                (write.PrintedAction == PrintedOperation.Delete ? " can't be deleted." : " can't be added.") + " Unprotect it.";
                        case ResultSheetsBlock.SheetProtected:
                            return sheet + " is protected. Unprotect it.";
                        case ResultSheetsBlock.RowsDoNotFit:
                            return sheet + " has no room for all of the results. Delete what stands under them.";
                        default:
                            return sheet + " has a table whose header row is hidden. Show it.";
                    }
            }
        }

        /// <summary>The body after a write cut off midway on <paramref name="sheetName"/> (<see cref="ResultSheetsWrite.CutOffSheet"/>).</summary>
        public static string CutOffBody(string moduleName, string sheetName)
        {
            if (moduleName == null) throw new ArgumentNullException(nameof(moduleName));
            if (sheetName == null) throw new ArgumentNullException(nameof(sheetName));
            return "Writing stopped partway through the sheet '" + sheetName + "', so it may hold only part of the new results. " +
                   "Calculate again. If " + moduleName + " then refuses the sheet, delete it or put its tables back as " + moduleName +
                   " wrote them.";
        }
    }
}
