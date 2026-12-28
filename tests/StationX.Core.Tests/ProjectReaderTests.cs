using System;
using System.Linq;
using mbi.stationx.core;
using Xunit;

namespace StationX.Core.Tests
{
    public class ProjectReaderTests
    {
        private static readonly InputTable Straight = new InputTable(StationXLayout.AlignmentTable,
            new[] { "No.", "Type", "Length", "Start radius", "End radius", "Turn" },
            new object[,] { { 1d, "Straight", 100d, null, null, null } }, false);

        // In another order, with whitespace, case changes, an unused Unit and a fully blank row.
        private static InputTable Project(object east, object tolerance, object version, string extra = null,
                                          bool formulas = false, string name = StationXLayout.ProjectTable)
        {
            return new InputTable(name, new[] { " VALUE ", "Unit", "setting" }, new object[,]
            {
                { 1000d, "m", "Alignment start station" },
                { east, "m", " Alignment Start E " },
                { 2500000d, 2007, "Alignment start N" },
                { -450d, "°", "Alignment start azimuth" },
                { tolerance, "m", "Matching tolerance" },
                { version, null, "Table layout version" },
                { " North ", null, "Project name" },
                { "A1", null, "Alignment name" },
                { "Grid", null, "Coordinate system" },
                { " ", null, null },
                { extra == null ? null : (object)7d, null, extra },
            }, formulas);
        }

        private static ProjectRead Read(InputTable project) => ProjectReader.Read(new[] { Straight, project });

        [Fact]
        public void Settings_are_matched_by_name_and_header_and_keep_the_unreduced_heading()
        {
            var read = Read(Project(500000d, 1d, 1d));

            Assert.Empty(read.Issues);
            Assert.True(read.CanCalculate);
            Assert.True(read.CanEdit);
            Assert.Equal("A1", read.AlignmentName);
            Assert.Equal("North", read.ProjectName);
            Assert.Equal("Grid", read.CoordinateSystem);
            Assert.Equal(1d, read.MatchingTolerance);
            Assert.Equal(1000d, read.Start.Station);
            Assert.Equal(500000d, read.Start.Point.E);
            Assert.Equal(2500000d, read.Start.Point.N);
            Assert.Equal(3 * Math.PI, read.Start.Heading, 12);
            Assert.Equal(1100d, read.Alignment.EndStation);
        }

        [Theory]
        [InlineData(null, "C-02")]
        [InlineData(2007, "C-03")]
        [InlineData("12,5", "C-01")]
        [InlineData(double.PositiveInfinity, "C-04")]
        public void Invalid_start_cells_have_one_cause_and_keep_the_input_row(object value, string rule)
        {
            var read = Read(Project(value, 0.2, 1d));

            Assert.Null(read.Start);
            Assert.Null(read.Alignment);
            Assert.True(read.CanEdit);
            var issue = Assert.Single(read.Issues);
            Assert.Equal(rule, issue.RuleId);
            Assert.Equal(OutputKind.RoadAxis, Assert.Single(issue.Blocks).Kind);
            Assert.Equal(new SourceRef(StationXLayout.ProjectTable, 1, "Value"), Assert.Single(issue.Cells));
            if (rule == "C-01")
            {
                var change = Assert.Single(issue.Fixes[0].Changes);
                Assert.Equal(12.5, change.Value);
                Assert.Empty(Read(Project(change.Value, 0.2, 1d)).Issues);
            }
        }

        [Theory]
        [InlineData(null)]
        [InlineData(0d)]
        [InlineData(-0.1)]
        [InlineData(1.0001)]
        [InlineData(double.NaN)]
        public void A_bad_tolerance_uses_the_default_with_a_fix_without_blocking_the_alignment(object value)
        {
            var read = Read(Project(0d, value, 1d));

            Assert.NotNull(read.Alignment);
            Assert.Equal(0.030, read.MatchingTolerance);
            var issue = Assert.Single(read.Issues);
            Assert.Equal("G-01", issue.RuleId);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            var change = Assert.Single(issue.Fixes[0].Changes);
            Assert.Equal(new SourceRef(StationXLayout.ProjectTable, 4, "Value"), change.Cell);
            Assert.Empty(Read(Project(0d, change.Value, 1d)).Issues);
        }

        [Fact]
        public void Absent_settings_do_not_gain_a_fictitious_row_or_write_into_another_cell()
        {
            var table = new InputTable(StationXLayout.ProjectTable, new[] { "Setting", "Value", "Unit" },
                new object[,] { { "Table layout version", 1d, null } }, false);

            var read = Read(table);

            Assert.Null(read.Alignment);
            Assert.Equal(0.030, read.MatchingTolerance);
            Assert.Contains(read.Issues, i => i.RuleId == "G-01");
            Assert.Contains(read.Issues, i => i.RuleId == "H-01" && i.Data["setting"] == "Alignment start N");
            Assert.All(read.Issues, i => Assert.All(i.Fixes, f => Assert.Empty(f.Changes)));
        }

        [Fact]
        public void A_repeated_start_setting_names_both_rows_and_does_not_pick_one()
        {
            var read = Read(Project(0d, 0.03, 1d, "alignment start e"));

            Assert.Null(read.Alignment);
            var issue = Assert.Single(read.Issues);
            Assert.Equal("T-03", issue.RuleId);
            Assert.Equal(new[] { 1, 10 }, issue.Cells.Select(c => c.Row).ToArray());
            Assert.Equal(OutputKind.RoadAxis, Assert.Single(issue.Blocks).Kind);
        }

        [Fact]
        public void A_case_only_rename_keeps_the_canonical_table_id_for_fixes()
        {
            var read = Read(Project("12,5", 0.03, 1d, name: "stationx_project"));
            var issue = Assert.Single(read.Issues);
            Assert.Equal(StationXLayout.ProjectTable, Assert.Single(issue.Cells).Table);
            Assert.Equal(StationXLayout.ProjectTable, Assert.Single(issue.Fixes[0].Changes).Cell.Table);
        }

        [Fact]
        public void A_duplicate_optional_setting_does_not_block_the_alignment()
        {
            var read = Read(Project(1d, 0.03, 1d, "Project name"));
            Assert.NotNull(read.Alignment);
            Assert.Null(read.ProjectName);
            Assert.Empty(Assert.Single(read.Issues).Blocks);
        }

        [Fact]
        public void Unknown_settings_and_formulas_are_reported_without_rewriting_the_table()
        {
            var read = Read(Project(0d, 0.03, 1d, "Notes", formulas: true));
            Assert.NotNull(read.Alignment);
            Assert.Contains(read.Issues, i => i.RuleId == "T-04" && i.Severity == IssueSeverity.Info);
            Assert.Contains(read.Issues, i => i.RuleId == "C-05" && i.Severity == IssueSeverity.Warning);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("1")]
        [InlineData(0d)]
        [InlineData(1.5)]
        [InlineData(double.NaN)]
        public void Invalid_versions_disable_both_calculation_and_editing(object version)
        {
            var read = Read(Project(0d, 0.03, version));
            Assert.False(read.CanEdit);
            Assert.False(read.CanCalculate);
            Assert.Null(read.Alignment);
            var issue = Assert.Single(read.Issues);
            Assert.Equal("T-05", issue.RuleId);
            Assert.Contains(issue.Blocks, b => b.Kind == OutputKind.Editing);
            Assert.Contains(issue.Blocks, b => b.Kind == OutputKind.Calculation);
        }

        [Fact]
        public void A_newer_layout_is_not_interpreted_or_downgraded()
        {
            var future = new InputTable(StationXLayout.ProjectTable, new[] { "Setting", "Value", "Unit", "Extra" },
                new object[,] { { "Table layout version", 2d, null, null }, { null, 123d, null, null } }, true);
            var read = Read(future);
            Assert.False(read.CanEdit);
            Assert.False(read.CanCalculate);
            Assert.Null(read.Alignment);
            var issue = Assert.Single(read.Issues);
            Assert.Equal("T-07", issue.RuleId);
            Assert.Empty(issue.Fixes);
        }

        [Fact]
        public void A_repeated_layout_version_never_selects_a_version_or_allows_editing()
        {
            var read = Read(Project(0d, 0.03, 1d, "Table layout version"));

            Assert.False(read.CanCalculate);
            Assert.False(read.CanEdit);
            Assert.Equal("T-03", Assert.Single(read.Issues).RuleId);
        }

        [Fact]
        public void Finish_creation_is_offered_only_when_the_named_tables_have_their_headers()
        {
            var project = Project(0d, 0.03, null);
            var complete = Read(project);
            var incomplete = ProjectReader.Read(new[] { project });

            Assert.Equal(SuggestionKind.FinishCreating, Assert.Single(complete.Issues).Fixes[0].Kind);
            Assert.Contains(incomplete.Issues, i => i.RuleId == "T-05" && i.Fixes[0].Kind == SuggestionKind.GoToCell);
            Assert.Contains(incomplete.Issues, i => i.RuleId == "T-01" && i.Cells[0].Table == StationXLayout.AlignmentTable);
        }

        [Fact]
        public void Each_absent_input_table_is_reported()
        {
            var read = ProjectReader.Read(Array.Empty<InputTable>());
            Assert.Equal(new[] { StationXLayout.ProjectTable, StationXLayout.AlignmentTable },
                read.Issues.Where(i => i.RuleId == "T-01").Select(i => i.Cells[0].Table));
        }

        [Fact]
        public void Missing_optional_columns_read_as_empty_and_leave_the_warning_to_the_platform()
        {
            var project = new InputTable(StationXLayout.ProjectTable, new[] { "Setting", "Value" },
                new object[,] {
                    { "Table layout version", 1d }, { "Matching tolerance", 0.03 },
                    { "Alignment start station", 1000d }, { "Alignment start azimuth", 0d },
                    { "Alignment start E", 0d }, { "Alignment start N", 0d }
                }, false);
            var alignment = new InputTable(StationXLayout.AlignmentTable, new[] { "No.", "Type", "Length" },
                new object[,] { { 1d, "Straight", 90d } }, false);

            var read = ProjectReader.Read(new[] { project, alignment });

            Assert.NotNull(read.Alignment);
            Assert.Equal(1090d, read.Alignment.EndStation);
            Assert.Empty(read.Issues);
        }

        [Fact]
        public void Missing_table_offers_each_matching_candidate_but_never_reads_it()
        {
            var a = Project(1d, 0.03, 1d, name: "A");
            var b = Project(2d, 0.03, 1d, name: "B");
            var read = ProjectReader.Read(new[] { a, Straight, b });
            Assert.Null(read.Start);
            Assert.False(read.CanEdit);
            var issue = Assert.Single(read.Issues);
            Assert.Equal("T-01", issue.RuleId);
            Assert.Equal(2, issue.Fixes.Count);
            Assert.All(issue.Fixes, f => Assert.Equal(SuggestionKind.RenameTable, f.Kind));
            var restore = Assert.Single(ProjectReader.Read(new[] { Straight }).Issues);
            Assert.Equal(SuggestionKind.RestoreTable, Assert.Single(restore.Fixes).Kind);
        }

        [Fact]
        public void A_copy_does_not_replace_the_named_table()
        {
            var read = ProjectReader.Read(new[] { Project(1d, 0.03, 1d, name: "Other"), Straight, Project(2d, 0.03, 1d) });
            Assert.Equal(2d, read.Start.Point.E);
            Assert.Equal("T-08", Assert.Single(read.Issues).RuleId);
        }

        [Fact]
        public void A_missing_header_and_extra_column_are_distinguished()
        {
            var table = new InputTable(StationXLayout.ProjectTable, new[] { "Setting", "Val.ue", "Unit", "Notes" },
                new object[0, 4], false);
            var read = Read(table);
            Assert.Null(read.Alignment);
            Assert.Contains(read.Issues, i => i.RuleId == "T-02" && i.Fixes[0].Kind == SuggestionKind.RenameHeader);
            Assert.Contains(read.Issues, i => i.RuleId == "T-04" && i.Cells[0].Column == "Notes");
        }
    }
}
