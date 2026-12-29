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
            Assert.Contains("ExcelResultSheetSteps.TurnTotals(sheet,table,true);WorksheetRenderer.WriteDataBlock(sheet,write.TotalRow,write.TotalValues);",
                            SourceTextGuard.Body(content, "privatestaticvoidShowTotals("));
        }

        // Excel moves the cells under a table as its total row appears or goes, in the table's columns alone (#1856). One place turns it,
        // and puts back what moved.
        [Fact]
        public void EveryTotalRowIsTurnedWhereWhatExcelMovesIsPutBack()
        {
            string steps = SourceTextGuard.Dense(SourceTextGuard.ReadScrubbed("mbiXaddin", "PlatformBridge", "ExcelResultSheetSteps.cs"));
            string turn = SourceTextGuard.Body(steps, "internalstaticvoidTurnTotals(");
            Assert.Contains("table.ShowTotals=shown;moved=cell.Row-under;", turn);
            Assert.Contains("if(moved==0)return;", turn);
            Assert.Contains("if(moved>0)WorksheetRenderer.WithRange(sheet,under,1,under,columns,r=>r.Delete(Excel.XlDeleteShiftDirection.xlShiftUp));", turn);
            Assert.Contains("elseWorksheetRenderer.WithRange(sheet,lastRow,1,lastRow,columns,r=>r.Insert(Excel.XlInsertShiftDirection.xlShiftDown,", turn);
            foreach (string elsewhere in new[] { steps.Replace(turn, ""), Content() })
            {
                Assert.DoesNotContain("ShowTotals=true", elsewhere);
                Assert.DoesNotContain("ShowTotals=false", elsewhere);
                Assert.DoesNotContain("ShowTotals=shown", elsewhere);
            }
        }

        // A block written over filtered rows lands in the wrong ones, and the write still ends as written (probed 2026-12-23, #1767).
        [Fact]
        public void EveryKeptTableShowsAllItsRowsBeforeAnythingChanges()
        {
            string steps = SourceTextGuard.Dense(SourceTextGuard.ReadScrubbed("mbiXaddin", "PlatformBridge", "ExcelResultSheetSteps.cs"));
            string prepare = SourceTextGuard.Body(steps, "publicstaticvoidPrepare(");
            int shown = prepare.IndexOf("foreach(KeptTablekeptinplan.KeptTables)WithTable(sheet,kept.FoundName,ShowAllRows);", StringComparison.Ordinal);
            Assert.True(shown >= 0, "Prepare does not show every kept table's rows");
            Assert.True(shown < prepare.IndexOf("table.Name=kept.Name", StringComparison.Ordinal), "a step runs before the rows show");
            Assert.Contains("if(filter!=null&&filter.FilterMode)filter.ShowAllData();", SourceTextGuard.Body(steps, "privatestaticvoidShowAllRows("));
        }

        // In Excel an insert through an auto-expanded body beside another table's header fails (#1855).
        [Fact]
        public void AnExtensionReleasesItsRowsAfterTotalsAndBeforeAnySheetRowsMove()
        {
            string steps = SourceTextGuard.Dense(SourceTextGuard.ReadScrubbed("mbiXaddin", "PlatformBridge", "ExcelResultSheetSteps.cs"));
            string prepare = SourceTextGuard.Body(steps, "publicstaticvoidPrepare(");
            int off = prepare.IndexOf("TotalRowOff(sheet,table)", StringComparison.Ordinal);
            int restore = prepare.IndexOf("Where(k=>k.RestoreEmptyBody))WithTable(sheet,kept.Name,RestoreEmptyBody);", StringComparison.Ordinal);
            int move = prepare.IndexOf("foreach(RowChangechangeinplan.RowChanges)", StringComparison.Ordinal);
            Assert.True(off >= 0 && off < restore && restore < move);
            string body = SourceTextGuard.Body(steps, "privatestaticvoidRestoreEmptyBody(");
            Assert.Contains("original=header.Resize[2,Type.Missing];table.Resize(original);", body);
            Assert.Contains("finally{ComInterop.Release(original,header);}", body);
        }

        // #1867: each row change uses the sheet as left by the previous one. The host must clear the whole
        // array before the row operation. The bounds are tested in RowChangeArrayTests, COM in real Excel.
        [Fact]
        public void BlockingArraysAreClearedBeforeBothKindsOfRowChange()
        {
            string steps = SourceTextGuard.Dense(SourceTextGuard.ReadScrubbed("mbiXaddin", "PlatformBridge", "ExcelResultSheetSteps.cs"));
            string prepare = SourceTextGuard.Body(steps, "publicstaticvoidPrepare(");
            string loop = SourceTextGuard.Body(prepare, "foreach(RowChangechangeinplan.RowChanges)");
            int clear = loop.IndexOf("if(resultSheet.ClearBlockingArrays)ClearBlockingArrays(sheet,change,", StringComparison.Ordinal);
            Assert.True(clear >= 0, "A multi-cell formula beside a mass table can block a whole-row change (#1867).");
            Assert.True(clear < loop.IndexOf("InsertRows(", StringComparison.Ordinal));
            Assert.True(clear < loop.IndexOf("rows.Delete(", StringComparison.Ordinal));
            string body = SourceTextGuard.Body(steps, "privatestaticvoidClearBlockingArrays(");
            Assert.Contains("cell.CurrentArray", body);
            Assert.Contains("!Equals(range.HasArray,false)", body);
            Assert.Contains("foreach(SheetRangearrayinchange.SplitArrays(", body);
            Assert.Contains("array.FirstRow,array.FirstColumn,array.LastRow,array.LastColumn,r=>r.ClearContents()", body);
        }

        // Turning a total row off moves the cells under it, and Excel leaves on, with no error, one that a formula refers to: a
        // table that keeps its total row is neither turned off nor resized (probed 2026-12-23, #1767).
        [Fact]
        public void ATableThatKeepsItsTotalRowIsNeverTurnedOffNorResized()
        {
            string Dense(string file) => SourceTextGuard.Dense(SourceTextGuard.ReadScrubbed("mbiXaddin", "PlatformBridge", file));
            string prepare = SourceTextGuard.Body(Dense("ExcelResultSheetSteps.cs"), "publicstaticvoidPrepare(");
            Assert.Contains("foreach(KeptTablekeptinplan.KeptTables.Where(k=>!k.KeepsTotalRow))WithTable(sheet,kept.Name,table=>TotalRowOff(sheet,table));", prepare);
            Assert.Contains("foreach(KeptTablekeptinplan.KeptTables.Where(k=>!k.ResizeBeforeRowChanges&&!k.KeepsTotalRow))Resize(", prepare);
            Assert.DoesNotContain("ShowTotals", prepare);
            Assert.Contains("firstRow+rows-1,listObject.ShowTotals));", Dense("ExcelResultSheetReader.cs"));
        }
    }
}
