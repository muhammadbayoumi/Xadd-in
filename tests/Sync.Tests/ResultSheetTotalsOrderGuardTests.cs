using System;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// Holds #1765's fix: <c>ExcelResultSheetContent</c> takes an Excel.Worksheet, so no test project can run it. Showing a
    /// table's total row moves the cells under the table down a row, in that table's columns alone, unless a table under it
    /// holds them (probed 2026-12-23, Excel 16, an invisible instance). A lower table created after that took its title as its
    /// header, and every later write of the sheet was refused. So every table is there before any total row shows.
    /// Source-text assertions, scrubbed of comments and literals.
    /// </summary>
    public class ResultSheetTotalsOrderGuardTests
    {
        private static string Content()
            => SourceTextGuard.Dense(
                SourceTextGuard.ReadScrubbed("mbiXaddin", "PlatformBridge", "ExcelResultSheetContent.cs"));

        [Fact]
        public void EveryTableIsThereBeforeAnyTotalRowShows()
        {
            string write = SourceTextGuard.Body(Content(), "publicstaticvoidWrite(");
            const string tables = "foreach(ResultTableWritetableinwrite.Tables)EnsureTable(sheet,table);";
            const string totals = "foreach(ResultTableWritetableinwrite.Tables.Where(t=>t.TotalRow!=0))ShowTotals(sheet,table);";
            int first = write.IndexOf(tables, StringComparison.Ordinal);
            int second = write.IndexOf(totals, StringComparison.Ordinal);
            Assert.True(first >= 0, "Write has no loop of its own that puts every table on the sheet");
            Assert.True(second > first, "Write does not show the total rows in a later loop");
        }

        [Fact]
        public void TheLoopOfTablesShowsNoTotalRow()
        {
            string content = Content();
            Assert.DoesNotContain("ShowTotals", SourceTextGuard.Body(content, "privatestaticvoidEnsureTable("));
            Assert.Contains("table.ShowTotals=true;WorksheetRenderer.WriteDataBlock(sheet,write.TotalRow,write.TotalValues);",
                            SourceTextGuard.Body(content, "privatestaticvoidShowTotals("));
        }
    }
}
