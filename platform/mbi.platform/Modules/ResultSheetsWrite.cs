using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;

namespace mbi.platform.modules
{
    /// <summary>How a write through <see cref="IResultSheets"/> ended (#638).</summary>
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
        /// the write got (<see cref="ResultSheetsWrite.CutOffSheet"/>).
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

        /// <summary>A sheet must be added and the workbook's structure is protected.</summary>
        StructureProtected,

        /// <summary>A rewrite would push the sheet's used rows past Excel's last row (#374 item 3).</summary>
        RowsDoNotFit,

        /// <summary>A table the plan keeps has its header row switched off: the user's edit is reported, not fixed (#303 -7707308977).</summary>
        HeaderRowHidden,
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

    /// <summary>What a write through <see cref="IResultSheets"/> did (#638). The host builds it through the four factories.</summary>
    public sealed class ResultSheetsWrite
    {
        private static readonly IReadOnlyList<WrittenResultSheet> NoSheets = new WrittenResultSheet[0];
        private static readonly IReadOnlyList<string> NoTables = new string[0];

        private ResultSheetsWrite(ResultSheetsWriteStatus status, IReadOnlyList<WrittenResultSheet> sheets, string sheetName,
                                  ResultSheetRefusal refusal, ResultSheetsBlock block, IReadOnlyList<string> tables, Exception error,
                                  string leftSheet, string cutOffSheet)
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
        }

        /// <summary>How it ended.</summary>
        public ResultSheetsWriteStatus Status { get; }

        /// <summary>The sheets written, in the set's order: all of them when written, those before the failure when one failed, otherwise none.</summary>
        public IReadOnlyList<WrittenResultSheet> Sheets { get; }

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
        /// For <see cref="ResultSheetsWriteStatus.Failed"/> on a sheet rewritten in place, that sheet; otherwise <c>null</c>. It is
        /// left as far as the write got, under its old stamp, which is written last (the owner on #303, «اترك الختم للنهاية»).
        /// When rows were already inserted, the next press refuses it <see cref="ResultSheetRefusalKind.TablesMoved"/>, which no
        /// agreement lifts (#303 -7748861389), so the module tells the user what to do: <see cref="ResultSheetsCopy.CutOffBody"/> (#533 item 1).
        /// </summary>
        public string CutOffSheet { get; }

        /// <summary>Every sheet of the set was written: <paramref name="sheets"/>, in the set's order.</summary>
        public static ResultSheetsWrite Written(IEnumerable<WrittenResultSheet> sheets)
        {
            if (sheets == null) throw new ArgumentNullException(nameof(sheets));
            List<WrittenResultSheet> list = sheets.ToList();
            if (list.Count == 0) throw new ArgumentException("A written set has at least one sheet.", nameof(sheets));
            if (list.Any(s => s == null)) throw new ArgumentException("A sheet is missing.", nameof(sheets));
            return new ResultSheetsWrite(ResultSheetsWriteStatus.Written, list.AsReadOnly(), null, null, ResultSheetsBlock.None, NoTables,
                                         null, null, null);
        }

        /// <summary>The plan of <paramref name="sheetName"/> refused, for <paramref name="refusal"/>'s reason. Nothing was written.</summary>
        public static ResultSheetsWrite Refused(string sheetName, ResultSheetRefusal refusal)
        {
            if (string.IsNullOrWhiteSpace(sheetName)) throw new ArgumentException("A sheet name is required.", nameof(sheetName));
            if (refusal == null) throw new ArgumentNullException(nameof(refusal));
            return new ResultSheetsWrite(ResultSheetsWriteStatus.Refused, NoSheets, sheetName, refusal, ResultSheetsBlock.None, NoTables,
                                         null, null, null);
        }

        /// <summary>
        /// The write is blocked for <paramref name="block"/>. Nothing was written. A block of the whole workbook
        /// (<see cref="ResultSheetsBlock.WorkbookClosed"/>, <see cref="ResultSheetsBlock.ProtectedView"/>,
        /// <see cref="ResultSheetsBlock.SharedWorkbook"/>) names no sheet; the others name the sheet, and
        /// <see cref="ResultSheetsBlock.HeaderRowHidden"/> alone names its tables.
        /// </summary>
        public static ResultSheetsWrite Blocked(ResultSheetsBlock block, string sheetName = null, IEnumerable<string> tables = null)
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
                                         null, null, null);
        }

        /// <summary>
        /// The write of <paramref name="sheetName"/> failed with <paramref name="error"/> after <paramref name="written"/> were
        /// written. A sheet <paramref name="rewrittenInPlace"/> is cut off (<see cref="CutOffSheet"/>); a sheet added that Excel
        /// would not delete again is <paramref name="leftSheet"/>, which can only be that sheet.
        /// </summary>
        public static ResultSheetsWrite Failed(IEnumerable<WrittenResultSheet> written, string sheetName, bool rewrittenInPlace, string leftSheet,
                                               Exception error)
        {
            if (string.IsNullOrWhiteSpace(sheetName)) throw new ArgumentException("A sheet name is required.", nameof(sheetName));
            if (error == null) throw new ArgumentNullException(nameof(error));
            if (leftSheet != null && (rewrittenInPlace || !string.Equals(leftSheet, sheetName, StringComparison.Ordinal)))
                throw new ArgumentException("Only the sheet this write added and failed on can be left.", nameof(leftSheet));
            List<WrittenResultSheet> list = (written ?? Enumerable.Empty<WrittenResultSheet>()).ToList();
            if (list.Any(s => s == null)) throw new ArgumentException("A sheet is missing.", nameof(written));
            return new ResultSheetsWrite(ResultSheetsWriteStatus.Failed, list.AsReadOnly(), sheetName, null, ResultSheetsBlock.None, NoTables,
                                         error, leftSheet, rewrittenInPlace ? sheetName : null);
        }
    }

    /// <summary>
    /// The words a module shows after a write through <see cref="IResultSheets"/> (#638). The first is the message after a write
    /// cut off midway (#533 item 1): the sheet is left as far as the write got, the next press refuses it, and no agreement
    /// lifts that, so the words say what to do.
    /// </summary>
    public static class ResultSheetsCopy
    {
        /// <summary>The title after a write cut off midway: "<paramref name="moduleName"/> couldn't finish the results".</summary>
        public static string CutOffTitle(string moduleName)
        {
            if (moduleName == null) throw new ArgumentNullException(nameof(moduleName));
            return moduleName + " couldn't finish the results";
        }

        /// <summary>The body after a write cut off midway on <paramref name="sheetName"/> (<see cref="ResultSheetsWrite.CutOffSheet"/>).</summary>
        public static string CutOffBody(string moduleName, string sheetName)
        {
            if (moduleName == null) throw new ArgumentNullException(nameof(moduleName));
            if (sheetName == null) throw new ArgumentNullException(nameof(sheetName));
            return "Writing stopped partway through the sheet '" + sheetName + "', so it holds only part of the new results. " + moduleName +
                   " won't write to this sheet again as it stands. Delete the sheet, or put its tables back as " + moduleName +
                   " wrote them, then calculate again.";
        }
    }
}
