using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.validation;
using Platform.Tests.Editing;
using Xunit;
using static Platform.Tests.Editing.Sheet;

namespace Platform.Tests.Validation
{
    /// <summary>Stage 1 on manual edits (#853): each problem a read finds becomes a finding, named as TableFindings says.</summary>
    public class TableFindingsTests
    {
        private static EntityRef PileRow(string key) => TableEntities.Row("piles", key);

        private static EntityRef PileCell(string key, string header) => TableEntities.Cell("piles", key, header);

        private static TableSchema Settings() => new TableSchema("settings", "Demo_Settings", new string[0], new[]
        {
            new ColumnSpec("Cover", ColumnType.Number, required: true),
            new ColumnSpec("Grade", ColumnType.Text, required: false),
        }, new TableSheetLayout("Settings"));

        [Fact]
        public void A_cell_s_problem_names_the_cell_first_then_its_row()
        {
            TableSnapshot table = Piles.Read(Row("P1", 10.0), Row("P2", "long"));
            TableProblem problem = Assert.Single(table.Problems);

            Finding finding = Assert.Single(TableFindings.Of(table, "inputs"));

            Assert.Equal(TableRuleIds.WrongType, finding.RuleId);
            Assert.Equal(Severity.Error, finding.Severity);
            Assert.Equal(problem.Message, finding.Title);
            Assert.Null(finding.Detail);
            Assert.Equal("inputs", finding.SectionId);
            Assert.Equal(new[] { PileCell("P2", "Length"), PileRow("P2") }, finding.Subjects);
            Assert.Empty(finding.Blocks);
            Assert.Empty(finding.Fixes);

            var set = new FindingSet(new[] { finding }, 0, table.Fingerprint);
            Assert.Same(finding, Assert.Single(set.About(PileRow("p2"))));   // a row tint reads the row alone (#830 OPTIONAL-4)
            Assert.Same(finding, Assert.Single(set.About(PileCell("P2", " length "))));
            Assert.Empty(set.About(PileRow("P1")));
        }

        [Fact]
        public void A_finding_carries_the_rule_id_the_window_s_refusal_carries()
        {
            TableSchema schema = Piles.Schema(value => value.Number > 0 ? null : new ValueProblem("RX-L01", "A pile has a length."));
            TableSnapshot table = Piles.Read(schema, Piles.Headers, Row("P1", -2.0), Row("P2", "x"), Row("P3", null));

            IReadOnlyList<Finding> findings = TableFindings.Of(table, null);

            Assert.Equal(new[] { "RX-L01", TableRuleIds.WrongType, TableRuleIds.MissingValue }, findings.Select(f => f.RuleId));
            Assert.Equal(TableReading.CheckCell(schema, "Length", CellValue.FromNumber(-2.0), "P1", 0).RuleId, findings[0].RuleId);
            Assert.Equal(TableReading.CheckCell(schema, "Length", CellValue.FromText("x"), "P2", 0).RuleId, findings[1].RuleId);
            Assert.Equal(TableReading.CheckCell(schema, "Length", CellValue.Empty, "P3", 0).RuleId, findings[2].RuleId);
            Assert.All(findings, f => Assert.Equal(Severity.Error, f.Severity));
        }

        [Fact]
        public void A_missing_optional_column_is_a_warning_and_a_missing_required_one_an_error_each_on_its_column()
        {
            TableSnapshot table = Piles.Read(Piles.Schema(), new object[] { "Mark", "Active", "Support" }, Row("P1", true, "Pier"));

            IReadOnlyList<Finding> findings = TableFindings.Of(table, null)
                .Where(f => f.RuleId.StartsWith("table.", StringComparison.Ordinal)).ToList();

            Assert.Equal(2, findings.Count);
            Assert.Equal(TableRuleIds.MissingHeader, findings[0].RuleId);
            Assert.Equal(Severity.Error, findings[0].Severity);
            Assert.Equal(new[] { TableEntities.Column("piles", "Length") }, findings[0].Subjects);
            Assert.Equal(TableRuleIds.MissingOptionalHeader, findings[1].RuleId);
            Assert.Equal(Severity.Warning, findings[1].Severity);
            Assert.Equal(new[] { TableEntities.Column("piles", "Count") }, findings[1].Subjects);
        }

        [Fact]
        public void A_repeated_header_names_its_column()
        {
            TableSnapshot table = Piles.Read(Piles.Schema(), new object[] { "Mark", "Length", "length " }, Row("P1", 1.0, 2.0));

            Finding repeated = Assert.Single(TableFindings.Of(table, null), f => f.RuleId == TableRuleIds.DuplicateHeader);

            Assert.Equal(new[] { TableEntities.Column("piles", "LENGTH") }, repeated.Subjects);
        }

        [Fact]
        public void The_rows_that_share_a_key_are_one_finding_on_that_row()
        {
            TableSnapshot table = Piles.Read(Row("P1", 1.0), Row("P2", 2.0), Row("p1", 3.0), Row("P1", 4.0));
            Assert.Equal(3, table.Problems.Count);

            Finding repeated = Assert.Single(TableFindings.Of(table, null));

            Assert.Equal(TableRuleIds.DuplicateKey, repeated.RuleId);
            Assert.Equal(new[] { PileRow("P1") }, repeated.Subjects);
            Assert.Equal("The key 'P1' is on rows 2, 4, 5.", repeated.Title);
            Assert.Null(repeated.Detail);
        }

        [Fact]
        public void A_shared_key_s_title_names_five_rows_and_counts_the_rest()
        {
            object[][] rows = Enumerable.Range(0, 7).Select(i => Row("P1", 1.0)).ToArray();

            Finding repeated = Assert.Single(TableFindings.Of(Piles.Read(rows), null));

            Assert.Equal("The key 'P1' is on rows 2, 3, 4, 5, 6 and 2 more.", repeated.Title);
        }

        [Fact]
        public void A_shared_key_s_title_shows_the_key_as_the_read_s_own_message_does()
        {
            TableSnapshot twoColumns = Piles.Read(Piles.Schema(null, "Mark", "Support"), Piles.Headers,
                Row("P1", 1.0, null, null, "pier"), Row("P1", 2.0, null, null, "Pier"));
            string longMark = new string('M', 45);
            TableSnapshot longKey = Piles.Read(Row(longMark, 1.0), Row(longMark, 2.0));

            Assert.Equal("The key 'P1 / Pier' is on rows 2, 3.", Assert.Single(TableFindings.Of(twoColumns, null)).Title);
            Assert.Equal("The key '" + new string('M', 40) + "...' is on rows 2, 3.", Assert.Single(TableFindings.Of(longKey, null)).Title);
            Assert.Contains("'P1 / Pier'", twoColumns.Problems[0].Message);   // the read's own message shows it the same way
        }

        [Fact]
        public void Rows_without_a_key_share_one_finding_per_rule_and_column_and_its_detail_names_the_other_rows()
        {
            TableSnapshot table = Piles.Read(Row(null, 1.0), Row("P2", 2.0), Row(null, "x"), Row(null, 3.0));

            IReadOnlyList<Finding> findings = TableFindings.Of(table, null);

            Assert.Equal(new[] { TableRuleIds.MissingKey, TableRuleIds.WrongType }, findings.Select(f => f.RuleId));
            Finding noKey = findings[0];
            Assert.Equal(new[] { PileCell("", "Mark"), PileRow("") }, noKey.Subjects);
            Assert.Equal(table.Problems.First(p => p.Kind == TableProblemKind.MissingKey).Message, noKey.Title);
            Assert.Equal("Also on rows 4, 5.", noKey.Detail);
            Assert.Equal(new[] { PileCell("", "Length"), PileRow("") }, findings[1].Subjects);
            Assert.Null(findings[1].Detail);

            var set = new FindingSet(findings, 0, table.Fingerprint);
            Assert.Equal(2, set.About(PileRow("")).Count);
        }

        [Fact]
        public void A_one_row_table_with_several_rows_names_the_table_and_gathers_its_rows_problems()
        {
            TableSnapshot table = Piles.Read(Settings(), new object[] { "Cover", "Grade" }, Row("a", "C30"), Row("b", "C35"));

            IReadOnlyList<Finding> findings = TableFindings.Of(table, null);

            Assert.Equal(new[] { TableRuleIds.WrongRowCount, TableRuleIds.WrongType }, findings.Select(f => f.RuleId));
            Assert.Equal(new[] { TableEntities.Table("settings") }, findings[0].Subjects);
            Assert.Equal(new[] { TableEntities.Cell("settings", "", "Cover"), TableEntities.Row("settings", "") }, findings[1].Subjects);
            Assert.Equal("Also on row 3.", findings[1].Detail);
        }

        [Fact]
        public void Problems_on_one_row_with_no_other_row_are_counted()
        {
            TableSnapshot table = Piles.Read(Piles.Schema(), new object[] { "Mark", "Length", 1.5m, 2.5m }, Row("P1", 1.0));
            Assert.Equal(2, table.Problems.Count(p => p.Kind == TableProblemKind.UnsupportedValue));

            Finding odd = Assert.Single(TableFindings.Of(table, null), f => f.RuleId == TableRuleIds.UnsupportedValue);

            Assert.Equal(new[] { TableEntities.Table("piles") }, odd.Subjects);
            Assert.Equal("1 more like it.", odd.Detail);
        }

        [Fact]
        public void A_value_Excel_never_gives_in_a_cell_names_the_cell()
        {
            Finding odd = Assert.Single(TableFindings.Of(Piles.Read(Row("P1", 1.5m)), null));

            Assert.Equal(TableRuleIds.UnsupportedValue, odd.RuleId);
            Assert.Equal(Severity.Error, odd.Severity);
            Assert.Equal(new[] { PileCell("P1", "Length"), PileRow("P1") }, odd.Subjects);
        }

        [Fact]
        public void A_value_Excel_never_gives_under_a_blank_header_names_its_row()
        {
            Finding odd = Assert.Single(TableFindings.Of(Piles.Read(Piles.Schema(), new object[] { "Mark", "Length", null },
                Row("P1", 1.0, 1.5m)), null), f => f.RuleId == TableRuleIds.UnsupportedValue);

            Assert.Equal(new[] { PileRow("P1") }, odd.Subjects);
        }

        [Fact]
        public void The_table_s_own_problems_come_first_then_the_rows_in_sheet_order()
        {
            TableSnapshot table = Piles.Read(Piles.Schema(), new object[] { "Mark", "Length", "Active" },
                Row("P1", "x", true), Row("P2", 1.0, "no"), Row("P3", null, false));

            IReadOnlyList<Finding> findings = TableFindings.Of(table, null);

            Assert.Equal(table.Problems.Select(p => p.RuleId), findings.Select(f => f.RuleId));
            Assert.Equal(TableRuleIds.MissingOptionalHeader, findings[0].RuleId);
            Assert.Equal(new[] { "P1", "P2", "P3" }, findings.Skip(2).Select(f => f.Subjects[1].Key.Substring("piles/".Length)));
        }

        [Fact]
        public void A_snapshot_s_findings_go_table_by_table_in_table_id_order_into_one_set()
        {
            TableSnapshot piles = Piles.Read(Row(null, "x"), Row(null, null, 3.0), Row("P1", 1.0), Row("P1", 2.0));
            TableSnapshot settings = Piles.Read(Settings(), new object[] { "Cover", "Grade" });
            var snapshot = new WorkbookSnapshot(new[] { piles, settings }, 1, TextHasher.Instance);

            IReadOnlyList<Finding> findings = TableFindings.Of(snapshot, id => id == "piles" ? "inputs" : null);

            Assert.Equal(TableFindings.Of(piles, "inputs").Select(f => f.Key).Concat(TableFindings.Of(settings, null).Select(f => f.Key)),
                         findings.Select(f => f.Key));
            Assert.Equal(new[] { "inputs", "inputs", "inputs", "inputs", null }, findings.Select(f => f.SectionId));
            var set = new FindingSet(findings, 0, snapshot.Fingerprint);   // no two findings share a key
            Assert.Equal(findings.Count, set.Count(Severity.Error) + set.Count(Severity.Warning));
            Assert.All(TableFindings.Of(snapshot, null), f => Assert.Null(f.SectionId));
        }

        [Fact]
        public void A_table_with_no_problem_has_no_finding()
        {
            Assert.Empty(TableFindings.Of(Piles.Read(Row("P1", 1.0)), "inputs"));
        }

        [Fact]
        public void Only_a_missing_optional_column_is_a_warning_of_every_kind()
        {
            foreach (TableProblemKind kind in Enum.GetValues(typeof(TableProblemKind)))
            {
                Severity expected = kind == TableProblemKind.MissingOptionalHeader ? Severity.Warning : Severity.Error;
                Assert.Equal(expected, TableFindings.SeverityOf(new TableProblem(kind, "r", "m")));
            }
            Assert.Throws<ArgumentNullException>(() => TableFindings.SeverityOf(null));
        }

        [Fact]
        public void Null_snapshots_are_refused()
        {
            Assert.Throws<ArgumentNullException>(() => TableFindings.Of((TableSnapshot)null, null));
            Assert.Throws<ArgumentNullException>(() => TableFindings.Of((WorkbookSnapshot)null, null));
        }
    }
}
