using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>The findings of one press grouped by cell: the platform's, with the core's under them (#334).</summary>
    public class BbsFindingsTests
    {
        [Fact]
        public void A_platform_finding_and_a_core_issue_on_one_cell_are_one_group()
        {
            PileInput input = PileInput.Read(Example.Workbook(Example.Preferences(Sheet.Row(12000, 60, null, 60, 100))));

            IReadOnlyList<CellFindings> groups = BbsFindings.Group(input, PileSchedule.Build(input.Project).Issues);

            Assert.Equal(new[] { "Preferences 5 '' Spiral lap: value.missing | V-01" }, groups.Select(Describe));
        }

        /// <summary>A diameter and a cage length that are text (row 5) and a key left blank (row 6) in the types, and a blank pile mark in the piles; P1 counts its piles.</summary>
        [Fact]
        public void Groups_follow_the_tables_then_the_rows_then_the_columns()
        {
            TableSnapshot types = Sheet.Read(RebarXTables.PileTypes,
                Sheet.Row("P1", "wide", 75, "long", null),
                Sheet.Row(null, 1200, 75, 18000, 24));
            TableSnapshot piles = Sheet.Read(RebarXTables.Piles, Sheet.Row(null, "P1", 1000, 2000, -2.5, -20.5));
            PileInput input = PileInput.Read(Example.Workbook(types, piles));

            IReadOnlyList<CellFindings> groups = BbsFindings.Group(input, PileSchedule.Build(input.Project).Issues);

            Assert.Equal(new[] { "PileTypes 5 'P1' Diameter", "PileTypes 5 'P1' Cage length", "PileTypes 6 '' Type", "Piles 5 '' Pile" },
                         groups.Select(g => g.Cell.TableId + " " + g.Cell.SheetRow + " '" + g.Cell.Key + "' " + g.Cell.Header));
        }

        /// <summary>
        /// A pile mark typed twice: the platform finds each row's repeated key, and the core cites both rows in one P-01,
        /// which is listed once, under the first row.
        /// </summary>
        [Fact]
        public void An_issue_that_cites_several_cells_is_listed_under_its_first()
        {
            TableSnapshot piles = Sheet.Read(RebarXTables.Piles,
                Sheet.Row("A1", "P1", 1000, 2000, -2.5, -20.5),
                Sheet.Row("A1", "P1", 1003.6, 2000, -2.5, -20.5));
            PileInput input = PileInput.Read(Example.Workbook(piles));

            IReadOnlyList<CellFindings> groups = BbsFindings.Group(input, PileSchedule.Build(input.Project).Issues);

            Assert.Equal(new[] { "Piles 5 'A1' Pile: table.duplicate-key | P-01", "Piles 6 'A1' Pile: table.duplicate-key | " },
                         groups.Where(g => g.Cell.TableId == PileTables.Piles).Select(Describe));
        }

        /// <summary>
        /// The piles' Type column is missing: the platform says so once, of the whole table, and the core finds each pile's
        /// type blank (V-04). Both piles' issues are under the platform's one finding; the second pile's blank mark, on a column
        /// the table holds, keeps its own group.
        /// </summary>
        [Fact]
        public void A_core_issue_on_a_missing_column_is_under_the_platforms_one_finding()
        {
            object[] headers = RebarXTables.Piles.Columns.Select(c => (object)c.Header).Where(h => (string)h != "Type").ToArray();
            TableSnapshot piles = Sheet.ReadUnder(RebarXTables.Piles, headers,
                Sheet.Row("A1", 1000, 2000, -2.5, -20.5),
                Sheet.Row(null, 1003.6, 2000, -2.5, -20.5));
            PileInput input = PileInput.Read(Example.Workbook(piles));

            IReadOnlyList<CellFindings> groups = BbsFindings.Group(input, PileSchedule.Build(input.Project).Issues);

            Assert.Equal(new[] { "Piles 0 '' Type: table.missing-header | V-04 V-04", "Piles 6 '' Pile: table.missing-key | P-02" },
                         groups.Where(g => g.Cell.TableId == PileTables.Piles).Select(Describe));
        }

        /// <summary>
        /// The types lack the optional Pile count column, so each type counts its piles, and P2 has none. The platform's
        /// finding of the missing column folds nothing: the core's V-01 on P2's count is that type's own finding, not a
        /// column blank on every row, so it keeps P2's cell.
        /// </summary>
        [Fact]
        public void A_core_issue_on_a_missing_optional_column_keeps_its_own_cell()
        {
            object[] headers = RebarXTables.PileTypes.Columns.Select(c => (object)c.Header).Where(h => (string)h != "Pile count").ToArray();
            TableSnapshot types = Sheet.ReadUnder(RebarXTables.PileTypes, headers,
                Sheet.Row("P1", 1200, 75, 18000),
                Sheet.Row("P2", 1200, 75, 18000));
            PileInput input = PileInput.Read(Example.Workbook(types));

            IReadOnlyList<CellFindings> groups = BbsFindings.Group(input, PileSchedule.Build(input.Project).Issues);

            Assert.Equal(new[] { "PileTypes 0 '' Pile count: table.missing-optional-header | ", "PileTypes 6 'P2' Type:  | Z-02 Z-02",
                                 "PileTypes 6 'P2' Pile count:  | V-01" },
                         groups.Where(g => g.Cell.TableId == PileTables.Types).Select(Describe));
        }

        /// <summary>
        /// A zone's key is its Type and its No. together: a key of two columns names no one cell, so the platform's repeated
        /// key stays on the whole row, and that row's group comes before its cells' groups, such as a Count that is text.
        /// </summary>
        [Fact]
        public void A_repeated_key_of_several_columns_stays_on_its_row_before_its_cells()
        {
            TableSnapshot longitudinal = Sheet.Read(RebarXTables.LongitudinalZones,
                Sheet.Row("P1", 1, 10000, "twenty", 25),
                Sheet.Row("P1", 1, 8000, 10, 25));
            PileInput input = PileInput.Read(Example.Workbook(longitudinal));

            IReadOnlyList<CellFindings> groups = BbsFindings.Group(input, PileSchedule.Build(input.Project).Issues);

            // The platform joins a key's parts with U+001F.
            Assert.Equal(new[] { "LongitudinalZones 5 'P1\u001F1' : table.duplicate-key | ", "LongitudinalZones 5 'P1\u001F1' Count: value.wrong-type | V-01" },
                         groups.Where(g => g.Cell.TableId == PileTables.Longitudinal && g.Cell.SheetRow == 5).Select(Describe));
        }

        [Fact]
        public void A_press_without_findings_has_no_groups()
        {
            PileInput input = PileInput.Read(Example.Workbook());

            Assert.Empty(BbsFindings.Group(input, PileSchedule.Build(input.Project).Issues));
        }

        [Fact]
        public void A_null_input_or_issue_list_is_refused()
        {
            PileInput input = PileInput.Read(Example.Workbook());

            Assert.Throws<ArgumentNullException>(() => BbsFindings.Group(null, new Issue[0]));
            Assert.Throws<ArgumentNullException>(() => BbsFindings.Group(input, null));
        }

        private static string Describe(CellFindings group)
        {
            return group.Cell.TableId + " " + group.Cell.SheetRow.ToString(CultureInfo.InvariantCulture) + " '" + group.Cell.Key + "' " + group.Cell.Header + ": "
                   + string.Join(" ", group.Problems.Select(p => p.RuleId)) + " | " + string.Join(" ", group.Issues.Select(i => i.RuleId));
        }
    }
}
