using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// Holds the fix for an empty table (#1220 follow-up): <c>ExcelTableSheet</c> takes an Excel.Worksheet, so no test
    /// project can compile it. A table created over its header row alone has no body row in Excel: its one blank row is
    /// the insert row, and <c>ListColumn.DataBodyRange</c> is null (probed 2026-12-21, Excel 16, an invisible instance:
    /// header-only range gave ListRows 0, DataBodyRange null, InsertRowRange the row under the header). Reading it threw
    /// "created without a body row" for every RebarX table but Settings, and the creation rolled back. The columns are
    /// formatted on the sheet's rows from the draft's first body row to its <c>FormatLastRow</c> instead.
    /// Source-text assertions, scrubbed of comments and literals.
    /// </summary>
    public class TableCreationEmptyTableGuardTests
    {
        private static string Sheet()
            => SourceTextGuard.Dense(
                SourceTextGuard.ReadScrubbed("mbiXaddin", "PlatformBridge", "ExcelTableSheet.cs"));

        [Fact]
        public void TheColumnsAreNotFormattedThroughDataBodyRange()
        {
            Assert.DoesNotContain("DataBodyRange", Sheet());
        }

        [Fact]
        public void EachColumnIsFormattedFromTheFirstBodyRowToTheDraftsFormatLastRow()
        {
            Assert.Contains("WorksheetRenderer.WithRange(sheet,draft.FirstBodyRow,c.Column,draft.FormatLastRow,c.Column,", Sheet());
        }
    }
}
