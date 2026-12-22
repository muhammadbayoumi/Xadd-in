using mbi.platform;
using mbi.platform.validation;
using mbi.platform.window;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// The list of findings the Issues tab shows (#1438): what a run must change before the list fills again (round 2 of its
    /// review, cost).
    /// </summary>
    public class FindingsListTests
    {
        private static Finding Found(string title, Severity severity = Severity.Warning, string key = "A-01", string detail = null) =>
            new Finding("Z-02", severity, title, detail, "piles", new[] { TableEntities.Row("piles", key) }, null, null);

        private static FindingSet Set(bool failed = false, params Finding[] findings) => new FindingSet(findings, 0, "run", failed);

        [Fact]
        public void A_run_that_changes_nothing_the_rows_show_is_the_same_and_any_change_is_not()
        {
            FindingSet before = Set(false, Found("Z-02 Warning (type P4)"));
            Assert.True(FindingsList.Same(FindingsDiff.Compare(before, Set(false, Found("Z-02 Warning (type P4)")), null)));

            // A finding that comes, or goes.
            Assert.False(FindingsList.Same(FindingsDiff.Compare(before, Set(false, Found("Z-02 Warning (type P4)"), Found("K-01 Error", Severity.Error, "A-02")), null)));
            Assert.False(FindingsList.Same(FindingsDiff.Compare(before, Set(false), null)));
            // A kept finding with other words, another kind, or another detail.
            Assert.False(FindingsList.Same(FindingsDiff.Compare(before, Set(false, Found("Z-02 Warning (type P5)")), null)));
            Assert.False(FindingsList.Same(FindingsDiff.Compare(before, Set(false, Found("Z-02 Warning (type P4)", Severity.Error)), null)));
            Assert.False(FindingsList.Same(FindingsDiff.Compare(before, Set(false, Found("Z-02 Warning (type P4)", detail: "More")), null)));
            // The checks failing, and the first run after none.
            Assert.False(FindingsList.Same(FindingsDiff.Compare(before, Set(true, Found("Z-02 Warning (type P4)")), null)));
            Assert.False(FindingsList.Same(FindingsDiff.Compare(FindingSet.Empty, Set(false), null)));
        }
    }
}
