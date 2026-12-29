using Xunit;

namespace Sync.Tests
{
    // The VSTO helpers are outside this test assembly. Check the individual getters and the
    // finally paths used by #1867, including the intermediate range for the whole worksheet.
    public class WorksheetRendererRangeGuardTests
    {
        private static string Helper(string signature) => SourceTextGuard.Body(SourceTextGuard.Dense(
            SourceTextGuard.ReadScrubbed("mbiXaddin", "Infrastructure", "Engines", "WorksheetRenderer.cs")), signature);

        [Fact]
        public void ProjectSheetsSetDirectionOnlyOnTheNewWorksheet()
        {
            string body = Helper("internalstaticExcel.WorksheetAddProjectSheet(");
            Assert.Contains("sheet=AddSheetAtEnd(wb,name);", body);
            Assert.Contains("sheet.DisplayRightToLeft=false;", body);
            Assert.DoesNotContain("DefaultSheetDirection", body);
            Assert.DoesNotContain("DisplayRightToLeft", Helper("publicstaticExcel.WorksheetAddSheetAtEnd("));
            foreach (string file in new[] { "ExcelTableSheet.cs", "ExcelResultSheetSteps.cs", "ExcelPrintedSheets.cs" })
            {
                string source = SourceTextGuard.Dense(SourceTextGuard.ReadScrubbed("mbiXaddin", "PlatformBridge", file));
                Assert.Contains("WorksheetRenderer.AddProjectSheet(", source);
                Assert.DoesNotContain("WorksheetRenderer.AddSheetAtEnd(", source);
            }
        }

        [Fact]
        public void WithRangeReleasesTheCellsRangeAfterTheTwoCorners()
        {
            string body = Helper("publicstaticvoidWithRange(");
            Assert.Contains("try{cells=sheet.Cells;first=(Excel.Range)cells[r1,c1];last=(Excel.Range)cells[r2,c2];", body);
            Assert.Contains("body(range);}finally{ComInterop.Release(range);ComInterop.Release(last);" +
                            "ComInterop.Release(first);ComInterop.Release(cells);}", body);
        }

        [Fact]
        public void WithCellReleasesTheCellsRangeAfterTheIndexedCell()
        {
            string body = Helper("publicstaticvoidWithCell(");
            Assert.Contains("try{cells=sheet.Cells;cell=(Excel.Range)cells[row,col];body(cell);}", body);
            Assert.Contains("finally{ComInterop.Release(cell);ComInterop.Release(cells);}", body);
        }
    }
}
