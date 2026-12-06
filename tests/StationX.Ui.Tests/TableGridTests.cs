using System;
using System.Collections.Generic;
using mbi.stationx.ui;
using Xunit;

namespace StationX.Ui.Tests
{
    /// <summary>A table as plain values: a copy, cells a sheet can hold, columns found as the reader finds them.</summary>
    public class TableGridTests
    {
        [Fact]
        public void A_grid_keeps_what_it_was_made_from_even_when_that_changes()
        {
            var headers = new List<string> { "No.", "Length" };
            var row = new List<object> { 1.0, 120.0 };
            var rows = new List<List<object>> { row };

            var grid = new TableGrid(headers, rows);
            headers[0] = "Changed";
            row[1] = 5.0;
            rows.Add(new List<object> { 2.0, 3.0 });

            Assert.Equal(new[] { "No.", "Length" }, grid.Headers);
            Assert.Single(grid.Rows);
            Assert.Equal(new object[] { 1.0, 120.0 }, grid.Rows[0]);
        }

        [Fact]
        public void A_grid_cannot_be_changed_through_what_it_returns()
        {
            var grid = new TableGrid(new[] { "No." }, new[] { new object[] { 1.0 } });

            Assert.Throws<NotSupportedException>(() => ((IList<object>)grid.Rows[0])[0] = 2.0);
            Assert.Throws<NotSupportedException>(() => ((IList<string>)grid.Headers)[0] = "Changed");
            Assert.Throws<NotSupportedException>(() => ((IList<IReadOnlyList<object>>)grid.Rows).RemoveAt(0));
        }

        public static IEnumerable<object[]> Cells()
        {
            yield return new object[] { null };
            yield return new object[] { "text" };
            yield return new object[] { string.Empty };
            yield return new object[] { 12.5 };
            yield return new object[] { -0.0 };
        }

        [Theory]
        [MemberData(nameof(Cells))]
        public void A_cell_is_blank_a_finite_number_or_text(object cell)
        {
            var grid = new TableGrid(new[] { "A" }, new[] { new[] { cell } });

            Assert.Equal(cell, grid.Rows[0][0]);
        }

        public static IEnumerable<object[]> NotCells()
        {
            yield return new object[] { 12 };
            yield return new object[] { 12.5f };
            yield return new object[] { 12.5m };
            yield return new object[] { true };
            yield return new object[] { double.NaN };
            yield return new object[] { double.PositiveInfinity };
            yield return new object[] { new DateTime(2026, 12, 6) };
        }

        [Theory]
        [MemberData(nameof(NotCells))]
        public void Anything_else_is_refused(object cell)
        {
            Assert.Throws<ArgumentException>(() => new TableGrid(new[] { "A" }, new[] { new[] { cell } }));
        }

        [Fact]
        public void A_row_has_one_cell_per_header()
        {
            Assert.Throws<ArgumentException>(() => new TableGrid(new[] { "No.", "Length" }, new[] { new object[] { 1.0 } }));
            Assert.Throws<ArgumentException>(() => new TableGrid(new[] { "No." }, new[] { new object[] { 1.0, 2.0 } }));
            Assert.Throws<ArgumentException>(() => new TableGrid(new[] { "No." }, new object[][] { null }));
            Assert.Throws<ArgumentException>(() => new TableGrid(new string[] { null }, new object[0][]));
        }

        [Fact]
        public void A_column_is_found_trimmed_and_ignoring_case_and_a_missing_one_reads_blank()
        {
            var grid = new TableGrid(new[] { " No. ", "LENGTH" }, new[] { new object[] { 1.0, 120.0 } });

            Assert.Equal(0, grid.ColumnOf("No."));
            Assert.Equal(1, grid.ColumnOf("  length"));
            Assert.Equal(-1, grid.ColumnOf("Notes"));
            Assert.Equal(-1, grid.ColumnOf(null));
            Assert.Equal(120.0, grid.Cell(0, "Length"));
            Assert.Null(grid.Cell(0, "Notes"));
        }
    }
}
