using System;
using System.Collections.Generic;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.rebarx.ui;
using mbi.window.core;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// After a Calculate that writes the BBS, the side pane opens on the Drawing tab, so the user sees that it has content
    /// (#1287, the owner's word after trying the path in Excel); a Calculate that writes nothing leaves the pane as it is.
    /// </summary>
    public class DrawingAfterCalculateTests
    {
        private static readonly WorkbookRef Workbook = new WorkbookRef("wb-1", "Piles.xlsx");

        [Fact]
        public void Calculate_Written_ShowsTheDrawingTab()
        {
            var sheets = new Sheets
            {
                Answer = ResultSheetsWrite.Written(new[]
                {
                    new WrittenResultSheet("RebarX BBS", created: true, isDiverted: false, outputFingerprint: new string('b', 64),
                                           droppedTables: null, changedTables: null, pageSetupApplied: false),
                }),
            };
            var context = new EditingContext(null);
            using (RebarXContent content = Window(context, sheets))
            {
                Assert.Empty(context.TabsShown);

                Assert.True(Assert.Single(content.Content.StatusItems).Place.Press());

                Assert.Single(sheets.Calls);
                Assert.Equal(new[] { RebarXDrawingTab.TabId }, context.TabsShown);
            }
        }

        [Fact]
        public void Calculate_Refused_LeavesTheTab()
        {
            var context = new EditingContext(null);
            // Blocked, failed, or thrown while the host planned: none opens the tab.
            var sheets = new Sheets { Answer = ResultSheetsWrite.Blocked(ResultSheetsBlock.WorkbookClosed) };
            using (RebarXContent content = Window(context, sheets))
            {
                Assert.True(Assert.Single(content.Content.StatusItems).Place.Press());
                sheets.Answer = ResultSheetsWrite.Failed(new WrittenResultSheet[0], "RebarX BBS", false, null, new InvalidOperationException("no"));
                Assert.True(Assert.Single(content.Content.StatusItems).Place.Press());
                sheets.Throw = new InvalidOperationException("planning failed");
                Assert.True(Assert.Single(content.Content.StatusItems).Place.Press());

                Assert.Equal(3, sheets.Calls.Count);
                Assert.Empty(context.TabsShown);
            }
        }

        // RebarX's content over the example's seven tables, with what Calculate writes through; no window draws it.
        private static RebarXContent Window(EditingContext context, Sheets sheets) =>
            new RebarXContent(context, new RebarXEditingTests.Store().Tables, sheets, TextHasher.Instance, Workbook,
                              () => new DateTimeOffset(2026, 12, 21, 9, 0, 0, TimeSpan.FromHours(3)));

        /// <summary>The host's result sheets: each call, and the ending the test sets, or the exception it throws.</summary>
        private sealed class Sheets : IResultSheets
        {
            public List<ResultSheetSet> Calls { get; } = new List<ResultSheetSet>();

            public ResultSheetsWrite Answer { get; set; }

            public Exception Throw { get; set; }

            public ResultSheetsWrite Write(WorkbookRef workbook, ResultSheetSet set, string inputFingerprint, ResultSheetAgreements agreed)
            {
                Calls.Add(set);
                if (Throw != null) throw Throw;
                return Answer;
            }
        }
    }
}
