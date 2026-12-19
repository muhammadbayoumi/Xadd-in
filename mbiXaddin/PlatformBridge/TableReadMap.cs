// TableReadMap.cs: how one ExcelTables.ReadTable ends as the platform's ReadResult (SH-4's read slice, #139). Pure, so the
// tests compile it beside ExcelTableRead.cs; ExcelWorkbookTables calls it.

using System.Globalization;
using mbi.platform.editing;
using mbi.platform.hosting;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>Maps what Excel gave for one table, or how Excel refused, to a <see cref="ReadResult"/>.</summary>
    internal static class TableReadMap
    {
        /// <summary>The read of a workbook the host no longer holds, or that was closed under it.</summary>
        internal static ReadResult Closed { get; } = ReadResult.Fail(WriteOutcome.Missing, "The workbook is closed.");

        /// <summary>
        /// A table that was read becomes its snapshot, through the platform's rules (<see cref="TableReading.Read"/>); a
        /// table with no such name is <see cref="WriteOutcome.Missing"/>; one whose header row is switched off cannot be
        /// matched to its columns, so it is <see cref="WriteOutcome.Failed"/>, with the sheet that holds it.
        /// </summary>
        internal static ReadResult From(ExcelTableRead read, TableSchema schema, IContentHasher hasher)
        {
            switch (read.Status)
            {
                case ExcelTableReadStatus.Read:
                    return ReadResult.Of(TableReading.Read(schema, read.Raw, hasher));
                case ExcelTableReadStatus.HeaderRowHidden:
                    return ReadResult.Fail(WriteOutcome.Failed,
                        "The table '" + schema.DefaultName + "' on the sheet '" + read.SheetName + "' has its header row switched off.");
                default:
                    return ReadResult.Fail(WriteOutcome.Missing, "The workbook has no table named '" + schema.DefaultName + "'.");
            }
        }

        /// <summary>
        /// A read that ended in a COM error: a code that means the workbook was closed under the read
        /// (<see cref="AnchorRules.MeansClosed"/>) reads as <see cref="Closed"/>, and any other as <see cref="Refused"/>.
        /// </summary>
        internal static ReadResult Error(int hresult) => AnchorRules.MeansClosed(hresult) ? Closed : Refused(hresult);

        /// <summary>A read Excel refused: busy (a cell being edited, a calculation, a dialog) or failed, by its code.</summary>
        internal static ReadResult Refused(int hresult)
        {
            WriteOutcome outcome = ExcelRefusals.OutcomeOf(hresult, lockedCell: false);
            return ReadResult.Fail(outcome, "Excel refused the read (0x" + hresult.ToString("X8", CultureInfo.InvariantCulture) + ").");
        }
    }
}
