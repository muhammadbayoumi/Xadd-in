using mbi.platform;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.rebarx.ui;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// The rule a row of the Issues tab names on its place line (#1438, round 3's capture): a module's rule where the title
    /// does not begin with it, so a person can look it up; never an id of the tables' own checks, which names nothing a
    /// person can look up, as Supabase's row line names the entity and never the lint's id
    /// (AdvisorPanel.utils.ts@86c813ec:133-139).
    /// </summary>
    public class IssuesPlaceTests
    {
        private static Finding Found(string ruleId, string title) =>
            new Finding(ruleId, Severity.Error, title, null, "piles", new[] { TableEntities.Row("Piles", "A-01") }, null, null);

        [Fact]
        public void A_row_names_a_module_s_rule_where_its_title_lacks_it_and_never_an_id_of_the_tables_own_checks()
        {
            Assert.Equal("K-04", RebarXIssuesTab.RuleShown(Found("K-04", "Bar P1-04 adds only 500 mm: 1,500 of its 2,000 mm is lap.")));
            Assert.Null(RebarXIssuesTab.RuleShown(Found("Z-02", "Z-02 Error (type P4, role longitudinal)")));
            Assert.Null(RebarXIssuesTab.RuleShown(Found(TableRuleIds.MissingKey, "'Pile' is empty, so the row has no key.")));
            Assert.Null(RebarXIssuesTab.RuleShown(Found(TableRuleIds.WrongType, "'Cut-off' holds text where a number goes.")));
            Assert.Null(RebarXIssuesTab.RuleShown(Found(TableRuleIds.MissingOptionalHeader, "The table has no 'Notes' column.")));
        }
    }
}
