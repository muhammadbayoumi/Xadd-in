using System;
using System.Linq;
using mbi.stationx.core;
using Xunit;

namespace StationX.Core.Tests
{
    public class AlignmentReaderTests
    {
        private static readonly string[] Headers = { "No.", "Type", "Length", "Start radius", "End radius", "Turn" };

        private static ProjectRead Read(object[,] rows, string[] headers = null, double north = 2500000d)
        {
            var settings = new InputTable(StationXLayout.ProjectTable, new[] { "Setting", "Value", "Unit" },
                new object[,]
                {
                    { "Alignment start station", 1000d, "m" },
                    { "Alignment start E", 500000d, "m" },
                    { "Alignment start N", north, "m" },
                    { "Alignment start azimuth", 0d, "°" },
                    { "Matching tolerance", 0.03, "m" },
                    { "Table layout version", 1d, null }
                }, false);
            var table = new InputTable(StationXLayout.AlignmentTable, headers ?? Headers, rows, false);
            return ProjectReader.Read(new[] { table, settings });
        }

        [Fact]
        public void A_sorted_chain_uses_the_real_table_rows_even_when_columns_are_moved()
        {
            var read = Read(new object[,]
            {
                { " rigHT ", 60d, 300d, "Clothoid", 4d, null },
                { null, null, null, "   ", null, null },
                { null, 100d, null, " STRAIGHT ", 1d, null },
                { "Right", 50d, 300d, "arc", 1.5d, null }
            }, new[] { "Turn", " Length ", "Start radius", "type", "No.", "End radius" });

            Assert.Empty(read.Issues);
            Assert.Equal(new[] { 2, 3, 0 }, read.ElementRows);
            var ends = read.Alignment.ElementEnds;
            Assert.Equal(new[] { 1000d, 1100d, 1150d, 1210d }, ends.Select(e => e.Station));
            Assert.Equal(500018.024, ends[3].Point.E, 3);
            Assert.Equal(2500208.117, ends[3].Point.N, 3);
            Assert.Equal(15.278875, TableFrame.Default.AzimuthFromHeading(ends[3].Heading), 6);
        }

        [Fact]
        public void Empty_rows_are_skipped_and_only_an_empty_table_gets_H06()
        {
            var read = Read(new object[2, 6]);
            var issue = Assert.Single(read.Issues);
            Assert.Equal("H-06", issue.RuleId);
            Assert.Equal(StationXLayout.AlignmentTable, Assert.Single(issue.Cells).Table);
            Assert.Equal(SuggestionKind.GoToCell, Assert.Single(issue.Fixes).Kind);
            Assert.Null(read.Alignment);
        }

        [Theory]
        [InlineData("Arc", null, null, "Right", "H-02", "Start radius")]
        [InlineData("Arc", 300d, null, null, "H-02", "Turn")]
        [InlineData("Clothoid", null, 200d, null, "H-02", "Turn")]
        [InlineData("Clothoid", null, null, "Right", "H-02", "Start radius")]
        [InlineData("Arc", 0d, null, "Left", "C-04", "Start radius")]
        [InlineData("Clothoid", null, -2d, "Right", "C-04", "End radius")]
        [InlineData("Arc", double.Epsilon, null, "Right", "C-04", "Start radius")]
        [InlineData("Arc", double.NaN, null, "Right", "C-04", "Start radius")]
        [InlineData("Arc", 1d, null, "Right", "C-04", "Length")]
        [InlineData("Arc", "350", null, "Left", "C-01", "Start radius")]
        [InlineData("Clothoid", null, 2007, "Right", "C-03", "End radius")]
        [InlineData("Arc", 300d, null, "Ahead", "C-06", "Turn")]
        [InlineData("", null, null, null, "C-02", "Type")]
        public void One_finding_per_cause_on_the_original_cell(string type, object r1, object r2, string turn,
                                                               string rule, string column)
        {
            var read = Read(new object[,]
            {
                { 2d, "Straight", 100d, null, null, null },
                { 1.5d, type, 20d, r1, r2, turn }
            });
            var issue = Assert.Single(read.Issues);
            Assert.Equal(rule, issue.RuleId);
            Assert.Equal("1.5", issue.Data["no"]);
            Assert.Equal(new SourceRef(StationXLayout.AlignmentTable, 1, column), issue.Cells[0]);
            Assert.Equal(OutputKind.RoadAxis, Assert.Single(issue.Blocks).Kind);
            Assert.NotEmpty(issue.Fixes);
            Assert.Null(read.Alignment);
            Assert.Empty(read.ElementRows);
        }

        [Theory]
        [InlineData(0d, "H-03")]
        [InlineData(-2d, "H-03")]
        [InlineData("12,5", "C-01")]
        [InlineData(null, "C-02")]
        [InlineData(double.PositiveInfinity, "C-04")]
        [InlineData(double.MaxValue, "C-04")]
        public void Unsafe_lengths_do_not_reach_the_geometry(object length, string rule)
        {
            var read = Read(new object[,] { { 3d, "Straight", length, null, null, null } });
            var issue = Assert.Single(read.Issues);
            Assert.Equal(rule, issue.RuleId);
            Assert.Equal("Length", issue.Cells[0].Column);
            Assert.Null(read.Alignment);
        }

        [Fact]
        public void A_finite_origin_and_length_must_still_produce_finite_coordinates()
        {
            var read = Read(new object[,] { { 1d, "Straight", 1e304, null, null, null } }, north: double.MaxValue);
            var issue = Assert.Single(read.Issues);
            Assert.Equal("C-04", issue.RuleId);
            Assert.Equal("Length", issue.Cells[0].Column);
            Assert.Null(read.Alignment);
        }

        [Fact]
        public void A_bad_middle_row_cannot_create_a_joint_between_its_neighbours()
        {
            var read = Read(new object[,]
            {
                { 1d, "Arc", 10d, 300d, null, "Left" },
                { 2d, "Arc", "12,5", 250d, null, "Left" },
                { 3d, "Clothoid", 15d, 250d, null, "Left" }
            });
            var issue = Assert.Single(read.Issues);
            Assert.Equal("C-01", issue.RuleId);
            Assert.Equal(12.5, Assert.Single(issue.Fixes[0].Changes).Value);
            Assert.Null(read.Alignment);
        }

        [Fact]
        public void A_change_of_turn_cannot_be_fixed_by_copying_a_radius()
        {
            var read = Read(new object[,]
            {
                { 1d, "Arc", 10d, 300d, null, "Left" },
                { 2d, "Clothoid", 15d, 250d, null, "Right" }
            });
            var issue = Assert.Single(read.Issues);
            Assert.Equal("H-04", issue.RuleId);
            Assert.Equal(SuggestionKind.GoToCell, Assert.Single(issue.Fixes).Kind);
        }

        [Fact]
        public void A_renumber_fix_covers_all_nonempty_rows_in_sheet_order()
        {
            var rows = new object[,]
            {
                { 7d, "Straight", 10d, null, null, null },
                { null, null, null, null, null, null },
                { 7d, "Straight", 20d, null, null, null },
                { null, "Straight", 30d, null, null, null },
                { 9d, "Straight", 40d, null, null, null }
            };
            var read = Read(rows);
            Assert.Null(read.Alignment);
            Assert.All(read.Issues, issue => Assert.Equal("H-05", issue.RuleId));
            Assert.Equal(new[] { 0, 2, 3 }, read.Issues.SelectMany(i => i.Cells).Select(c => c.Row).OrderBy(x => x));
            var fix = read.Issues.First().Fixes.First();
            Assert.Equal(SuggestionKind.Renumber, fix.Kind);
            Assert.Equal(new object[] { 1d, 2d, 3d, 4d }, fix.Changes.Select(c => c.Value));
            Apply(rows, fix);
            Assert.Empty(Read(rows).Issues);
            Assert.Null(rows[1, 0]);
        }

        [Theory]
        [InlineData("Straight", null, null, "Right", IssueSeverity.Warning, "H-02")]
        [InlineData("Straight", 20d, null, "Left", IssueSeverity.Warning, "H-02")]
        [InlineData("Clothoid", 300d, 300d, "Left", IssueSeverity.Error, "H-02")]
        [InlineData("Arc", 300d, 301d, "Right", IssueSeverity.Error, "H-02")]
        [InlineData("Straigt", null, null, null, IssueSeverity.Error, "C-06")]
        public void A_field_fix_clears_the_original_finding(string type, object r1, object r2, string turn,
                                                            IssueSeverity severity, string rule)
        {
            var rows = new object[,] { { 1d, type, 20d, r1, r2, turn } };
            var read = Read(rows);
            var issue = Assert.Single(read.Issues);
            Assert.Equal(rule, issue.RuleId);
            Assert.Equal(severity, issue.Severity);
            Assert.Equal(severity == IssueSeverity.Warning, read.Alignment != null);
            var fix = issue.Fixes.First();
            Assert.Equal(SuggestionKind.SetCells, fix.Kind);
            Apply(rows, fix);
            Assert.Empty(Read(rows).Issues);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_joint_fix_uses_the_neighbours_typed_radius_and_the_clothoids_actual_row(bool before)
        {
            const double radius = 237.25;
            var rows = new object[,]
            {
                { 3d, "Arc", 10d, radius, null, "Left" },
                { before ? 2d : 4d, "Clothoid", 10d, before ? null : (object)250d, before ? (object)250d : null, "Left" }
            };
            var read = Read(rows);
            var issue = Assert.Single(read.Issues);
            Assert.Equal("H-04", issue.RuleId);
            Assert.NotNull(read.Alignment);
            Assert.Empty(issue.Blocks);
            var fix = issue.Fixes.First();
            var change = Assert.Single(fix.Changes);
            Assert.Equal(new SourceRef(StationXLayout.AlignmentTable, 1, before ? "End radius" : "Start radius"), change.Cell);
            Assert.Equal(radius, change.Value);
            Apply(rows, fix);
            Assert.Empty(Read(rows).Issues);
        }

        private static void Apply(object[,] cells, FixSuggestion fix)
        {
            foreach (var change in fix.Changes)
                cells[change.Cell.Row, Array.IndexOf(Headers, change.Cell.Column)] = change.Value;
        }
    }
}
