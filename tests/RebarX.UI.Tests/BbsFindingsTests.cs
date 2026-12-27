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
            // A stock length typed as text: the platform's wrong type and the core's V-01 on one cell. A blank lap is neither
            // since #1368: it takes the code's lap. 12,000 mm is used, so the example's cutting notice stays (#1839).
            object[] row = Example.SettingsRow();
            row[0] = "long";
            PileInput input = PileInput.Read(Example.Workbook(Example.Settings(row)));

            IReadOnlyList<CellFindings> groups = BbsFindings.Group(input, PileSchedule.Build(input.Project).Issues);

            Assert.Equal(new[] { "Settings 5 '' Stock length: value.wrong-type | V-01", "PileTypes 5 'P1' Cage length:  | K-11", "LongitudinalZones 6 'P1\u001F2' Length:  | K-06", "RingZones 5 'P1\u001F1' Spacing:  | Z-09" }, groups.Select(Describe));
        }

        /// <summary>A diameter and a cage length that are text (row 5) and a key left blank (row 6) in the types, and a blank pile mark in the piles; P1 counts its piles.</summary>
        [Fact]
        public void Groups_follow_the_tables_then_the_rows_then_the_columns()
        {
            TableSnapshot types = Sheet.Read(RebarXTables.PileTypes,
                Sheet.Row("P1", "wide", 75, "long", null),
                Sheet.Row(null, 1200, 75, 18000, 24));
            TableSnapshot piles = Sheet.Read(RebarXTables.Piles, Sheet.Row(null, "P1", 1000, 2000, -2.5, -20.575));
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
                Sheet.Row("A1", "P1", 1000, 2000, -2.5, -20.575),
                Sheet.Row("A1", "P1", 1003.6, 2000, -2.5, -20.575));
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
                Sheet.Row("A1", 1000, 2000, -2.5, -20.575),
                Sheet.Row(null, 1003.6, 2000, -2.5, -20.575));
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

            Assert.Equal(new[] { "PileTypes 0 '' Pile count: table.missing-optional-header | ",
                                 "PileTypes 5 'P1' Cage length:  | K-11", "PileTypes 6 'P2' Type:  | Z-02 Z-02",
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
            // 18,000 mm stock bars, so not even the example's cutting notice is left (#1447).
            // Fifteen equal gaps between the first ring at 75 and the last at 18,000.
            var rings = Sheet.Read(RebarXTables.RingZones, Sheet.Row("P1", 1, 18000, 16, 1195));
            PileInput input = PileInput.Read(Example.Workbook(Example.SettingsWithStock(18000), rings));

            Assert.Empty(BbsFindings.Group(input, PileSchedule.Build(input.Project).Issues));
        }

        [Fact]
        public void A_null_input_or_issue_list_is_refused()
        {
            PileInput input = PileInput.Read(Example.Workbook());

            Assert.Throws<ArgumentNullException>(() => BbsFindings.Group(null, new Issue[0]));
            Assert.Throws<ArgumentNullException>(() => BbsFindings.Group(input, null));
        }

        [Fact]
        public void A_mark_typed_twice_counts_once_at_its_highest_severity()
        {
            // The platform finds the key A1 on rows 5 and 6 (two Errors), one key typed twice; the core's P-01 Warning is on
            // row 5's cell: the three are one finding, an Error. Only two piles name P1, which types 24: P-06, a Warning on the types' row.
            TableSnapshot piles = Sheet.Read(RebarXTables.Piles,
                Sheet.Row("A1", "P1", 1000, 2000, -2.5, -20.575),
                Sheet.Row("A1", "P1", 1003.6, 2000, -2.5, -20.575));

            Assert.Equal("E1 W2 I2", Counts(piles));
        }

        [Fact]
        public void A_key_of_several_columns_typed_twice_counts_once()
        {
            // Two longitudinal zones of P1 are both zone 1: the platform finds the key 'P1 / 1' on rows 5 and 6, and no core
            // issue cites both, yet it is one key repeated.
            TableSnapshot zones = Sheet.Read(RebarXTables.LongitudinalZones, Sheet.Row("P1", 1, 10000, 20, 25), Sheet.Row("P1", 1, 8000, 10, 25));

            Assert.Equal("E1 W2 I2", Counts(zones));
        }

        [Fact]
        public void One_key_repeated_in_two_tables_counts_once_in_each()
        {
            // Zone 1 of P1 is typed twice in the longitudinal zones and twice in the ring zones: the key 'P1 / 1' repeated
            // in two tables is two findings.
            TableSnapshot longitudinal = Sheet.Read(RebarXTables.LongitudinalZones, Sheet.Row("P1", 1, 10000, 20, 25), Sheet.Row("P1", 1, 8000, 10, 25));
            TableSnapshot rings = Sheet.Read(RebarXTables.RingZones, Sheet.Row("P1", 1, 10000, 16, 2000), Sheet.Row("P1", 1, 8000, 16, 2000));

            Assert.Equal("E2 W2 I2", Counts(longitudinal, rings));
        }

        [Fact]
        public void Keys_the_platform_takes_as_one_count_once_however_spelled()
        {
            // Rows 5 and 6 are zone 1 of P1 and of p1: one key to the platform, which finds it repeated on each row.
            TableSnapshot zones = Sheet.Read(RebarXTables.LongitudinalZones, Sheet.Row("P1", 1, 10000, 20, 25), Sheet.Row("p1", 1, 8000, 10, 25));
            PileInput input = PileInput.Read(Example.Workbook(zones));
            Assert.Equal(2, BbsFindings.Group(input, new Issue[0]).SelectMany(g => g.Problems).Count(p => p.Kind == TableProblemKind.DuplicateKey));

            Assert.Equal("E1 W1 I2", Counts(zones));
        }

        [Fact]
        public void Core_issues_that_cite_one_shared_cell_stay_two_findings()
        {
            // The longitudinal zone and the ring zone both reach 20000, beyond P1's 18000 mm cage: each issue is listed under
            // its own zone's To, and also cites the cage length. Two zones to fix are two findings, as the summary lists them.
            TableSnapshot longitudinal = Sheet.Read(RebarXTables.LongitudinalZones, Sheet.Row("P1", 1, 20000, 20, 25));
            TableSnapshot rings = Sheet.Read(RebarXTables.RingZones, Sheet.Row("P1", 1, 20000, 16, 2000));

            Assert.Equal("E0 W3 I1", Counts(longitudinal, rings));
        }

        [Fact]
        public void Short_piles_of_one_type_count_each()
        {
            // Three piles of P1 are 7.5 m long, shorter than its 18000 mm cage: a P-05 Warning on each, all citing the cage
            // length; three piles to fix. P1 types 3 piles, so no P-06.
            TableSnapshot types = Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, 18000, 3));
            TableSnapshot piles = Sheet.Read(RebarXTables.Piles,
                Sheet.Row("A1", "P1", 1000, 2000, -2.5, -10),
                Sheet.Row("A2", "P1", 1003.6, 2000, -2.5, -10),
                Sheet.Row("A3", "P1", 1007.2, 2000, -2.5, -10));

            Assert.Equal("E0 W4 I2", Counts(types, piles));
        }

        [Fact]
        public void Two_cells_of_one_row_count_twice_though_they_share_its_key()
        {
            // Pile A1's cut-off and toe are text: two findings on two cells of one row, not a repeated key. P1 types 24
            // piles and one names it: P-06, a Warning.
            TableSnapshot piles = Sheet.Read(RebarXTables.Piles, Sheet.Row("A1", "P1", 1000, 2000, "high", "low"));

            Assert.Equal("E2 W3 I2", Counts(piles));      // and no level: the cage stands on the toe, Z-06 (#1561)
        }

        [Fact]
        public void A_cell_with_an_error_and_a_later_warning_counts_as_an_error()
        {
            // Row 6 has no mark: the platform's missing key (an Error) and then the core's P-02 (a Warning), on one cell. P1
            // types 24 piles and one names it: P-06, a Warning.
            TableSnapshot piles = Sheet.Read(RebarXTables.Piles,
                Sheet.Row("A1", "P1", 1000, 2000, -2.5, -20.575),
                Sheet.Row(null, "P1", 1003.6, 2000, -2.5, -20.575));

            Assert.Equal("E1 W2 I2", Counts(piles));
        }

        [Fact]
        public void Findings_on_two_cells_count_twice()
        {
            // The stock length is 0 and P1's ring size is 0: a V-01 on each of two cells.
            object[] row = Example.SettingsRow();
            row[0] = 0;
            TableSnapshot settings = Example.Settings(row);
            TableSnapshot rings = Sheet.Read(RebarXTables.RingZones, Sheet.Row("P1", 1, 18000, 0, 2000));

            Assert.Equal("E0 W2 I2", Counts(settings, rings));
        }

        [Fact]
        public void A_platform_finding_and_a_core_issue_on_one_cell_count_once()
        {
            // P1's Cover is text: the platform's WrongType and the core's V-01 on the blank it reads, both on that cell.
            TableSnapshot types = Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, "wide", 18000, 24));

            Assert.Equal("E1 W1 I2", Counts(types));
        }

        [Fact]
        public void Zero_piles_and_the_toe_count_as_warnings()
        {
            // P1 types a count of 0 and no pile names it: P-03, Warning.
            TableSnapshot types = Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, 18000, 0));
            TableSnapshot piles = Sheet.Read(RebarXTables.Piles);

            Assert.Equal("E0 W3 I2", Counts(types, piles));       // and Z-06, no pile giving a toe (#1561)
        }

        [Fact]
        public void Issues_folded_under_a_missing_column_count_with_it_once()
        {
            // The piles lack the Type column: the platform's one finding, with the core's V-04 on each row under it; the
            // second row also lacks its mark (the platform's missing key and the core's P-02 on that cell).
            // No pile has a type, so P1 is counted from its typed count: one Info more, P-08 (#1962).
            object[] headers = RebarXTables.Piles.Columns.Select(c => (object)c.Header).Where(h => (string)h != "Type").ToArray();
            TableSnapshot piles = Sheet.ReadUnder(RebarXTables.Piles, headers,
                Sheet.Row("A1", 1000, 2000, -2.5, -20.575),
                Sheet.Row(null, 1003.6, 2000, -2.5, -20.575));
            PileInput input = PileInput.Read(Example.Workbook(piles));
            IReadOnlyList<Issue> issues = PileSchedule.Build(input.Project).Issues;
            int pilesFindings = BbsFindings.Group(input, issues).Count(g => g.Cell != null && g.Cell.TableId == PileTables.Piles);

            FindingCounts counts = BbsFindings.Count(input, issues);

            Assert.Equal(2, pilesFindings);
            Assert.Equal("E2 W2 I3", string.Format(CultureInfo.InvariantCulture, "E{0} W{1} I{2}", counts.Errors, counts.Warnings, counts.Info));
        }

        [Fact]
        public void A_null_input_or_issue_list_is_refused_by_count()
        {
            PileInput input = PileInput.Read(Example.Workbook());

            Assert.Equal("input", Assert.Throws<ArgumentNullException>(() => BbsFindings.Count(null, new Issue[0])).ParamName);
            Assert.Equal("issues", Assert.Throws<ArgumentNullException>(() => BbsFindings.Count(input, null)).ParamName);
        }

        /// <summary>The counts of the example workbook with the tables given in place of its own, as "E1 W0 I0".</summary>
        private static string Counts(params TableSnapshot[] instead)
        {
            PileInput input = PileInput.Read(Example.Workbook(instead));
            FindingCounts counts = BbsFindings.Count(input, PileSchedule.Build(input.Project).Issues);
            return string.Format(CultureInfo.InvariantCulture, "E{0} W{1} I{2}", counts.Errors, counts.Warnings, counts.Info);
        }

        private static string Describe(CellFindings group)
        {
            return group.Cell.TableId + " " + group.Cell.SheetRow.ToString(CultureInfo.InvariantCulture) + " '" + group.Cell.Key + "' " + group.Cell.Header + ": "
                   + string.Join(" ", group.Problems.Select(p => p.RuleId)) + " | " + string.Join(" ", group.Issues.Select(i => i.RuleId));
        }
    }
}
