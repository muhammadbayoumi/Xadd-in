// ResultSheetsMap.cs: maps what ExcelResultWriter.Write returns onto the platform's ResultSheetsWrite (#638 PR B).
// COM-free, so Modules.Tests links it and proves it over every ExcelResultWriteStatus: the two enums cannot drift apart.

using System;
using System.Linq;
using mbi.platform.modules;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>The one place an <see cref="ExcelResultWriteResult"/> becomes a <see cref="ResultSheetsWrite"/>.</summary>
    internal static class ResultSheetsMap
    {
        /// <summary>
        /// The platform's result for <paramref name="result"/>. <paramref name="sheetStillThere"/> is asked only for a sheet
        /// rewritten in place that failed: whether the workbook still has a sheet of that name, so a sheet the write found
        /// gone is never named cut off (#642 quality S1).
        /// </summary>
        public static ResultSheetsWrite From(ExcelResultWriteResult result, Func<string, bool> sheetStillThere)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            if (sheetStillThere == null) throw new ArgumentNullException(nameof(sheetStillThere));

            switch (result.Status)
            {
                case ExcelResultWriteStatus.Written:
                    return ResultSheetsWrite.Written(result.Sheets.Select(Sheet), result.DeletedSheets);
                case ExcelResultWriteStatus.Refused:
                    return ResultSheetsWrite.Refused(result.SheetName, result.Plan.Refusal);
                case ExcelResultWriteStatus.StructureProtected:
                    return ResultSheetsWrite.Blocked(ResultSheetsBlock.StructureProtected, result.SheetName, deleting: result.Deleting);
                case ExcelResultWriteStatus.SheetProtected:
                    return ResultSheetsWrite.Blocked(ResultSheetsBlock.SheetProtected, result.SheetName);
                case ExcelResultWriteStatus.RowsDoNotFit:
                    return ResultSheetsWrite.Blocked(ResultSheetsBlock.RowsDoNotFit, result.SheetName);
                case ExcelResultWriteStatus.HeaderRowHidden:
                    return ResultSheetsWrite.Blocked(ResultSheetsBlock.HeaderRowHidden, result.SheetName, result.Tables);
                case ExcelResultWriteStatus.Failed:
                    bool rewrite = result.PrintedRewrite || result.Plan?.CreatesSheet == false;
                    bool cutOff = rewrite && sheetStillThere(result.SheetName);
                    return ResultSheetsWrite.Failed(result.Sheets.Select(Sheet), result.SheetName, cutOff, result.LeftSheet, result.Error,
                        cutOff ? result.Plan?.DroppedTables : null, result.DeletedSheets,
                        result.Plan != null ? PrintedOperation.None : result.Deleting ? PrintedOperation.Delete :
                        result.PrintedRewrite ? PrintedOperation.Rewrite : PrintedOperation.Create);
                default:
                    throw new ArgumentOutOfRangeException(nameof(result), result.Status, "Not a status ResultSheetsMap knows.");
            }
        }

        /// <summary>One sheet written. The page-setup exception stays with the host, which logs it; the module gets whether it applied.</summary>
        public static WrittenResultSheet Sheet(ExcelResultSheetWritten sheet) =>
            new WrittenResultSheet(sheet.SheetName, sheet.Created, sheet.IsDiverted, sheet.OutputFingerprint, sheet.DroppedTables,
                                   sheet.ChangedTables, sheet.PageSetupError == null);
    }
}
