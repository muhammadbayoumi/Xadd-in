using System.Collections.Generic;
using System.Linq;
using System.Threading;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>A new row still being typed shows no fault for the cells not typed yet (#1916).</summary>
    public class TypedRowTests
    {
        // Row 6, the second: a type the user is adding below the example's P1.
        private const int Second = 6;

        [Fact]
        public void Its_blank_cells_are_information_until_it_is_left()
        {
            WorkbookSnapshot workbook = Types(Sheet.Row("P2"));

            Assert.Equal(new[] { "Diameter is empty, so P2 isn't drawn.", "Cage length is empty, so P2 isn't drawn." }, Errors(workbook, null));
            Assert.Empty(Errors(workbook, Typed(Second)));
            Assert.Equal(2, Shown(workbook, Typed(Second)).Count(f => f.RuleId == TableRuleIds.MissingValue && f.Severity == Severity.Info));
            // Another row's, or another table's, changes nothing here.
            Assert.Equal(2, Errors(workbook, Typed(5)).Count);
            Assert.Equal(2, Errors(workbook, new TypedRow(PileTables.Piles, Second)).Count);
        }

        [Fact]
        public void A_wrong_value_in_it_is_an_error_at_once()
            => Assert.Equal(new[] { "Diameter needs a number, not the text 'abc', so P2 isn't drawn." }, Errors(Types(Sheet.Row("P2", "abc")), Typed(Second)));

        [Fact]
        public void A_row_with_no_name_yet_is_quiet_unless_another_row_lacks_one_too()
        {
            Assert.Empty(Errors(Types(Sheet.Row(null, 1200)), Typed(Second)));
            Assert.Contains("Rows 6, 7 of Pile types have no Type.", Errors(Types(Sheet.Row(null, 1200), Sheet.Row(null, 900, 75, 9000)), Typed(Second)));
        }

        // Only the table's own check finds a pile with no Type, and a cap with no Thickness is found by both.
        [Theory]
        [InlineData(PileTables.Piles)]
        [InlineData(PileTables.Caps)]
        public void A_pile_and_a_cap_are_quiet_in_the_same_way(string table)
        {
            object[][] rows = Example.Rows()[table].Concat(new[] { Sheet.Row("New") }).ToArray();
            WorkbookSnapshot workbook = FindingWordsTests.Workbook(new KeyValuePair<string, object[][]>(table, rows));
            int last = Example.Table(table).Rows.Last().SheetRow + 1;

            Assert.Single(Errors(workbook, null));
            Assert.Empty(Errors(workbook, new TypedRow(table, last)));
        }

        private static TypedRow Typed(int row) => new TypedRow(PileTables.Types, row);

        private static WorkbookSnapshot Types(params object[][] added)
            => FindingWordsTests.Workbook(new KeyValuePair<string, object[][]>(PileTables.Types, Example.Rows()[PileTables.Types].Take(1).Concat(added).ToArray()));

        private static List<string> Errors(WorkbookSnapshot workbook, TypedRow typed)
            => Shown(workbook, typed).Where(f => f.Severity == Severity.Error).Select(f => f.Title).ToList();

        // As the validator joins them: RebarX's finding takes the place of the table's own of the same key.
        private static List<Finding> Shown(WorkbookSnapshot workbook, TypedRow typed)
        {
            List<Finding> module = RebarXFindings.Of(workbook, CancellationToken.None, typed).Findings.ToList();
            return TableFindings.Of(workbook, RebarXContent.SectionOf).Where(own => module.All(f => f.Key != own.Key)).Concat(module).ToList();
        }
    }
}
