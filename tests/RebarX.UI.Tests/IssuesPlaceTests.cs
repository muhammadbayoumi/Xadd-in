using System.Linq;
using System.Threading;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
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

        [Fact]
        public void A_row_says_what_happens_if_its_issue_stands_in_concept_v26_s_words()
        {
            // The owner's note 6 on v26 (v26.html:919; #1438 D8), on the checks' own findings from real tables.
            // The minimum clear spacing at -5: only a check reads it, so no output stops. The stock length at 0 stops every bar.
            Assert.Equal("Stops no output", Of(Example.Workbook(Example.Settings(Sheet.Row(12000, 60, 60, 60, -5))), PileRules.ValueImpossible));
            Assert.Equal("Stops the outputs it feeds", Of(Example.Workbook(Example.Settings(Sheet.Row(0, 60, 60, 60, 25))), PileRules.ValueImpossible));
            Assert.Equal("Reported; the outputs are still made", Of(Example.Workbook(Sheet.Read(RebarXTables.Piles,
                Sheet.Row(null, "P1", 1000, 2000, -2.5, -20.5, null, null, "PC1"))), PileRules.PileWithoutMark));
            Assert.Equal("For information", Of(Example.Workbook(Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, 18000, 0)),
                                                                Sheet.Read(RebarXTables.Piles)), PileRules.TypeWithoutPiles));
        }

        [Fact]
        public void An_Error_that_names_no_output_it_stops_never_says_it_stops_none_unless_it_is_a_value_out_of_range()
        {
            // A type with no mark is left out of the schedule, and a zone of a type that does not exist too, though neither names
            // an output; the tables' own checks never name one.
            WorkbookSnapshot noMark = Example.Workbook(Sheet.Read(RebarXTables.PileTypes, Sheet.Row(null, 1200, 75, 18000, 0)));
            Finding left = RebarXFindings.Of(noMark, CancellationToken.None).Findings.First(f => f.RuleId == PileRules.TypeWithoutMark);
            Assert.Empty(left.Blocks);
            Assert.Equal("Stops the outputs it feeds", RebarXIssuesTab.IfItStands(left));
            Finding unknown = RebarXFindings.Of(noMark, CancellationToken.None).Findings.First(f => f.RuleId == PileRules.UnknownType);
            Assert.Empty(unknown.Blocks);
            Assert.Equal("Stops the outputs it feeds", RebarXIssuesTab.IfItStands(unknown));
        }

        [Fact]
        public void An_Error_of_the_tables_own_checks_claims_nothing_of_the_outputs_whether_or_not_it_stops_one()
        {
            // A spiral lap typed as text: the schedule is made all the same, with the lap a blank gives. The row said it stopped.
            WorkbookSnapshot lap = Example.Workbook(Example.Settings(Sheet.Row(12000, 60, "zz", 60, 25)));
            Finding text = RebarXFindings.Of(lap, CancellationToken.None).Findings.Concat(TableFindings.Of(lap, RebarXContent.SectionOf)).First(f => f.RuleId == TableRuleIds.WrongType);
            Assert.Equal(Severity.Error, text.Severity);
            Assert.Null(RebarXIssuesTab.IfItStands(text));
            Assert.Null(RebarXIssuesTab.IfItStands(Found(TableRuleIds.DuplicateKey, "The key 'P1' is on rows 5 and 6.")));
        }

        private static string Of(WorkbookSnapshot workbook, string rule) =>
            RebarXIssuesTab.IfItStands(RebarXFindings.Of(workbook, CancellationToken.None).Findings.First(f => f.RuleId == rule));
    }
}
