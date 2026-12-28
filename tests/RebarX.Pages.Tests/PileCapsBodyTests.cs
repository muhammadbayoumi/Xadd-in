using mbi.platform.editing;
using mbi.rebarx.pages;
using mbi.rebarx.project;
using mbi.rebarx.ui;
using Xunit;

namespace RebarX.Pages.Tests
{
    public sealed partial class RebarXProductPagesTests
    {
        [Fact]
        public void Pile_caps_has_words_and_starts_blank()
        {
            Open();
            var part = Assert.Single(PileCapsBody.Of(((RebarXProject)_project.Work).ReadOf).Tables);
            Assert.Same(RebarXTables.PileCaps, part.Schema);
            Assert.Equal(("Add pile cap", "New pile cap", "No pile caps yet."), (part.Words.Add, part.Words.NewRow, part.Words.Empty));
            Assert.Null(part.WhyNoRows);
            Assert.Empty(part.Lists);
            Assert.Empty(part.Derived);
            Assert.False(part.AddCopiesLast);
            Assert.NotNull(part.RefusalWords);
            Assert.True(part.FaultsInFindings);
            var missing = ReadResult.Fail(WriteOutcome.Missing, null);
            Assert.Equal(RebarXWords.Unread(part.Schema, missing), Assert.Single(PileCapsBody.Of(_ => missing).Tables).WhyNoRows);
        }
    }
}
