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
                         groups.Select(g => g.TableId + " " + g.SheetRow + " '" + g.Key + "' " + g.Header));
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
                         groups.Where(g => g.TableId == PileTables.Piles).Select(Describe));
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
            return group.TableId + " " + group.SheetRow.ToString(CultureInfo.InvariantCulture) + " '" + group.Key + "' " + group.Header + ": "
                   + string.Join(" ", group.Problems.Select(p => p.RuleId)) + " | " + string.Join(" ", group.Issues.Select(i => i.RuleId));
        }
    }
}
