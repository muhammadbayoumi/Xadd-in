using System;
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

        // The table asks for a pile's Type and RebarX warns of it too: one fault, so both are quiet (the UI lane's read of #1919).
        [Fact]
        public void A_pile_with_no_Type_yet_is_quiet_and_one_with_a_wrong_Type_is_not()
        {
            object[][] example = Example.Rows()[PileTables.Piles];
            int last = Example.Table(PileTables.Piles).Rows.Last().SheetRow + 1;
            string[] Told(object[] row, TypedRow typed) =>
                Shown(FindingWordsTests.Workbook(new KeyValuePair<string, object[][]>(PileTables.Piles, example.Concat(new[] { row }).ToArray())), typed)
                    .Where(f => f.Title.Contains("ype") && f.Severity != Severity.Info).Select(f => f.Title).ToArray();

            Assert.Equal(new[] { "Type is empty, so the pile is left out." }, Told(Sheet.Row("New"), null));
            Assert.Empty(Told(Sheet.Row("New"), new TypedRow(PileTables.Piles, last)));
            // A type typed wrong is told at once.
            Assert.Equal(new[] { "A pile names type P7, which Pile types does not hold." }, Told(Sheet.Row("New", "P7"), new TypedRow(PileTables.Piles, last)));
        }

        [Theory]
        [InlineData(PileTables.Longitudinal)]
        [InlineData(PileTables.Spiral)]
        [InlineData(PileTables.Rings)]
        public void A_zone_row_whose_length_is_wrong_is_told_while_it_is_typed(string zones)
        {
            object[][] rows = Example.Rows()[zones].Select(r => (object[])r.Clone()).ToArray();
            int length = RebarXTables.Find(zones).Columns.ToList().FindIndex(c => c.Header == RebarXTables.HeaderOf(zones, RebarXTables.Length));
            rows[0][length] = 90000;
            WorkbookSnapshot workbook = FindingWordsTests.Workbook(new KeyValuePair<string, object[][]>(zones, rows));
            string[] all = Shown(workbook, null).Where(f => f.Severity != Severity.Info).Select(f => f.Title).ToArray();

            Assert.NotEmpty(all);
            Assert.Equal(all, Shown(workbook, new TypedRow(zones, Example.Table(zones).Rows[0].SheetRow)).Where(f => f.Severity != Severity.Info).Select(f => f.Title));
        }

        // #1915: the first pile, half typed, does not make the types it leaves out missed; once it is left, they are.
        [Fact]
        public void The_first_pile_being_typed_does_not_warn_of_a_type_with_no_piles()
        {
            var type = new KeyValuePair<string, object[][]>(PileTables.Types, new[] { Sheet.Row("P1", 1200, 75, 18000) });
            WorkbookSnapshot With(params object[][] piles) => FindingWordsTests.Workbook(type, new KeyValuePair<string, object[][]>(PileTables.Piles, piles));
            int Missed(WorkbookSnapshot workbook, int row) => Shown(workbook, row == 0 ? null : new TypedRow(PileTables.Piles, row))
                .Count(f => f.Severity == Severity.Warning && f.Title == "P1's number of piles isn't known, so it has no totals.");

            Assert.Equal(0, Missed(With(Sheet.Row("A1")), 5));
            Assert.Equal(0, Missed(With(Sheet.Row("A1", "P9")), 5));
            Assert.Equal(1, Missed(With(Sheet.Row("A1")), 0));
            Assert.Equal(1, Missed(With(Sheet.Row("A1", "P9"), Sheet.Row("A2")), 6));
        }

        // #1915: with a pile in Piles, the type being typed is not missed yet, with sizes or without; another type is.
        [Fact]
        public void The_type_being_typed_does_not_warn_of_its_own_pile_count()
        {
            var piles = new KeyValuePair<string, object[][]>(PileTables.Piles, new[] { Sheet.Row("A1", "P9") });
            string[] Missed(object[] second, TypedRow typed) =>
                Shown(FindingWordsTests.Workbook(piles, new KeyValuePair<string, object[][]>(PileTables.Types, new[] { Sheet.Row("P1", 1200, 75, 18000), second })), typed)
                    .Where(f => f.Severity == Severity.Warning && f.Title.EndsWith("so it has no totals.", StringComparison.Ordinal)).Select(f => f.Title.Substring(0, 2)).ToArray();

            foreach (object[] second in new[] { Sheet.Row("P2"), Sheet.Row("P2", 900, 75, 12000) })
            {
                Assert.Equal(new[] { "P1", "P2" }, Missed(second, null));
                Assert.Equal(new[] { "P1" }, Missed(second, Typed(Second)));
            }
        }

        // #3188: the pile layout plan does not miss the place of a pile still being typed; a wrong place, and other piles, are told.
        [Fact]
        public void The_layout_plan_does_not_miss_a_pile_still_being_typed()
        {
            object[] Pile(string name, object type, object x, object y)
            {
                var columns = RebarXTables.Find(PileTables.Piles).Columns.ToList();
                var row = new object[columns.Count];
                void Put(string header, object value) => row[columns.FindIndex(c => c.Header == RebarXTables.HeaderOf(PileTables.Piles, header))] = value;
                Put(PileTables.Pile, name); Put(PileTables.Type, type); Put(PileTables.X, x); Put(PileTables.Y, y);
                return row;
            }
            // The new pile has no Type yet: with one, P-04 tells its missing place instead ("P1 has 2 piles, but only 1 has ...").
            var type = new KeyValuePair<string, object[][]>(PileTables.Types, new[] { Sheet.Row("P1", 1200, 75, 18000) });
            string[] Told(bool typing, params object[][] piles) =>
                Shown(FindingWordsTests.Workbook(type, new KeyValuePair<string, object[][]>(PileTables.Piles, piles)), typing ? new TypedRow(PileTables.Piles, 4 + piles.Length) : null)
                    .Where(f => f.Severity == Severity.Warning && f.RuleId.StartsWith("Layout ", StringComparison.Ordinal)).Select(f => f.Title).ToArray();
            object[] first = Pile("A1", "P1", 0, 0);

            foreach (var (row, words) in new[]
            {
                (Pile("New", null, null, null), "Not on the pile layout plan: New."),
                (Pile("New", null, 10, null), "Not on the pile layout plan: New."),
                (Pile(null, null, 10, null), "Not on the pile layout plan: row 6."),
            })
            {
                Assert.Equal(new[] { words }, Told(false, first, row));
                Assert.Empty(Told(true, first, row));
            }
            // The first pile of all, with its Easting typed and its Northing not.
            Assert.Equal(new[] { "No pile layout plan: New." }, Told(false, Pile("New", "P1", 10, null)));
            Assert.Empty(Told(true, Pile("New", "P1", 10, null)));
            // A wrong place, and another pile with none.
            Assert.Equal(new[] { "Not on the pile layout plan: New." }, Told(true, first, Pile("New", null, 2e8, null)));
            Assert.Equal(new[] { "Not on the pile layout plan: New." }, Told(true, first, Pile("New", null, "abc", null)));
            Assert.Equal(new[] { "Not on the pile layout plan: A2." }, Told(true, first, Pile("A2", null, null, null), Pile("New", null, null, null)));
            Assert.Equal(new[] { "Not on the pile layout plan: A2, New." }, Told(false, first, Pile("A2", null, null, null), Pile("New", null, null, null)));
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
