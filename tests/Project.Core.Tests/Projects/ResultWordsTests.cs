using System;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.platform.projects;
using Xunit;

namespace Platform.Tests.ProjectList
{
    /// <summary>Why the results are not in an open workbook that was saved without them, in words for the user (#1956, section 4.3).</summary>
    public class ResultWordsTests
    {
        private static string WhyNot(ResultSheetRefusalKind kind) => ResultSheetsCopy.WhyNot(ResultSheetsWrite.Refused("RebarX BBS", new ResultSheetRefusal(kind, "RebarX BBS", null, null)));

        [Theory]
        [InlineData(ResultSheetRefusalKind.UserTableAmongResults, "The sheet RebarX BBS has a table of yours where the results go. Move it to another sheet.")]
        [InlineData(ResultSheetRefusalKind.NameTaken, "A name in the workbook is one that RebarX BBS needs for its table. Rename it.")]
        [InlineData(ResultSheetRefusalKind.NoFreeName, "Too many sheets are called RebarX BBS. Delete some of them.")]
        [InlineData(ResultSheetRefusalKind.TablesMoved, "The sheet RebarX BBS or its tables were changed by hand. Delete that sheet, and it is made anew.")]
        [InlineData(ResultSheetRefusalKind.TablesElsewhere, "The sheet RebarX BBS or its tables were changed by hand. Delete that sheet, and it is made anew.")]
        public void A_refusal_says_what_helps(ResultSheetRefusalKind kind, string words) => Assert.Equal(words, WhyNot(kind));

        [Theory]
        [InlineData(ResultSheetsBlock.WorkbookClosed, "The workbook is closed.")]
        [InlineData(ResultSheetsBlock.ProtectedView, "The workbook is open in Protected View. Enable editing there.")]
        [InlineData(ResultSheetsBlock.SharedWorkbook, "The workbook is shared, and a shared one takes no tables. Stop sharing it.")]
        [InlineData(ResultSheetsBlock.StructureProtected, "The workbook's structure is protected, so RebarX BBS can't be added. Unprotect it.")]
        [InlineData(ResultSheetsBlock.RowsDoNotFit, "The sheet RebarX BBS has no room for all of the results. Delete what stands under them.")]
        [InlineData(ResultSheetsBlock.HeaderRowHidden, "The sheet RebarX BBS has a table whose header row is hidden. Show it.")]
        public void A_block_says_what_helps(ResultSheetsBlock block, string words)
        {
            bool isWhole = block == ResultSheetsBlock.WorkbookClosed || block == ResultSheetsBlock.ProtectedView || block == ResultSheetsBlock.SharedWorkbook;
            Assert.Equal(words, ResultSheetsCopy.WhyNot(ResultSheetsWrite.Blocked(block, isWhole ? null : "RebarX BBS", block == ResultSheetsBlock.HeaderRowHidden ? new[] { "Bars" } : null)));
        }

        /// <summary>Printed failures refer to the affected form, even after a result sheet succeeded.</summary>
        [Theory]
        [InlineData(false, "added")]
        [InlineData(true, "deleted")]
        public void Form_failure_names_the_operation(bool deleting, string verb)
        {
            var done = new WrittenResultSheet("Results", true, false, new string('a', 64), null, null, true);
            var write = ResultSheetsWrite.Failed(new[] { done }, "Form", false, null, new InvalidOperationException(),
                printedAction: deleting ? PrintedOperation.Delete : PrintedOperation.Create);
            Assert.Contains("Form could not be " + verb, ResultSheetsCopy.WhyNot(write));
            Assert.DoesNotContain("Results", ResultSheetsCopy.WhyNot(write));
        }

        /// <summary>Protection messages distinguish sheet contents and structural changes.</summary>
        [Fact]
        public void Protection_names_the_blocked_change()
        {
            var deletion = ResultSheetsWrite.Blocked(ResultSheetsBlock.StructureProtected, "Form", deleting: true);
            Assert.Contains("Form can't be deleted", ResultSheetsCopy.WhyNot(deletion));
            var rewrite = ResultSheetsWrite.Blocked(ResultSheetsBlock.SheetProtected, "Form");
            Assert.Contains("Form is protected. Unprotect", ResultSheetsCopy.WhyNot(rewrite));
        }

        // The owner's answer of 2026-12-26: a save asks nothing about what the user added to the file.
        [Fact]
        public void Everything_that_can_be_agreed_to_is()
        {
            foreach (ResultSheetAgreements one in Enum.GetValues(typeof(ResultSheetAgreements)).Cast<ResultSheetAgreements>()) Assert.True(ProjectFileResults.Agreed.HasFlag(one), one.ToString());
        }

        // Every kind has its words, a new one too.
        [Fact]
        public void No_reason_is_without_words()
        {
            foreach (ResultSheetRefusalKind kind in Enum.GetValues(typeof(ResultSheetRefusalKind)).Cast<ResultSheetRefusalKind>()) Assert.EndsWith(".", WhyNot(kind));
            Assert.Equal("The sheet RebarX BBS could not be finished, so it may hold only part of the results. The reason is in the Log Viewer.",
                ResultSheetsCopy.WhyNot(ResultSheetsWrite.Failed(null, "RebarX BBS", true, null, new InvalidOperationException())));
            Assert.Null(ResultSheetsCopy.WhyNot(ResultSheetsWrite.Written(new[] { new WrittenResultSheet("RebarX BBS", true, false, new string('a', 64), null, null, true) })));
            Assert.Throws<ArgumentNullException>(() => ResultSheetsCopy.WhyNot(null));
        }
    }
}
