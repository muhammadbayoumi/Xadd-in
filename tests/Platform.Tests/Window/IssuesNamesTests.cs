using mbi.platform;
using mbi.platform.validation;
using mbi.platform.window;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// What a screen reader hears of an Issues row (#1438, round 1 of its review, -7958330322): it says its kind once.
    /// </summary>
    public class IssuesNamesTests
    {
        private static Finding Found(Severity severity, string title) =>
            new Finding("Z-02", severity, title, null, "piles", new[] { TableEntities.Row("piles", "A-01") }, null, null);

        [Fact]
        public void A_row_says_its_kind_once()
        {
            // The checks' own titles name their kind: the title alone.
            Assert.Equal("Z-02 Error (type P4, role longitudinal)", FindingsList.NameOf(Found(Severity.Error, "Z-02 Error (type P4, role longitudinal)")));
            Assert.Equal("P-03 Info (type P4)", FindingsList.NameOf(Found(Severity.Info, "P-03 Info (type P4)")));
            // Words of their own do not: the kind first, as the sign is seen first.
            Assert.Equal("Info: Bar P1-04 adds only 500 mm.", FindingsList.NameOf(Found(Severity.Info, "Bar P1-04 adds only 500 mm.")));
            // A longer word that holds the kind's is not the kind.
            Assert.Equal("Warning: Warnings were found.", FindingsList.NameOf(Found(Severity.Warning, "Warnings were found.")));
        }
    }
}
