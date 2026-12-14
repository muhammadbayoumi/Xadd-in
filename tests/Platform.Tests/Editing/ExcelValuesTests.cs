using System;
using mbi.platform.editing;
using Xunit;

namespace Platform.Tests.Editing
{
    /// <summary>The shapes and values Value2 gives, as SP-E1 recorded them (#128, question 8).</summary>
    public class ExcelValuesTests
    {
        [Theory]
        [InlineData(-2146826288, 2000)]
        [InlineData(-2146826281, 2007)]
        [InlineData(-2146826273, 2015)]
        [InlineData(-2146826265, 2023)]
        [InlineData(-2146826259, 2029)]
        [InlineData(-2146826252, 2036)]
        [InlineData(-2146826246, 2042)]
        [InlineData(-2146826243, 2045)]
        [InlineData(-2146826239, 2049)]
        [InlineData(-2146826238, 2050)]
        public void An_error_is_the_Int32_SP_E1_recorded(int value2, int code)
        {
            CellValue cell;
            Assert.True(ExcelValues.TryRead(value2, out cell));
            Assert.Equal(CellKind.Error, cell.Kind);
            Assert.Equal(code, cell.ErrorCode);
        }

        [Fact]
        public void Null_a_double_a_string_and_a_bool_mean_what_they_are()
        {
            CellValue cell;
            Assert.True(ExcelValues.TryRead(null, out cell));
            Assert.Equal(CellKind.Empty, cell.Kind);
            Assert.True(ExcelValues.TryRead(45658.5, out cell));   // a date and time is a double
            Assert.Equal(45658.5, cell.Number);
            Assert.True(ExcelValues.TryRead(" P1 ", out cell));
            Assert.Equal(" P1 ", cell.Text);                       // kept exactly; trimming is the reader's
            Assert.True(ExcelValues.TryRead(true, out cell));
            Assert.True(cell.Boolean);
            Assert.True(ExcelValues.TryRead(false, out cell));     // FALSE too, or a FALSE key would read as TRUE (#307, tests SF-2)
            Assert.Equal(CellKind.Boolean, cell.Kind);
            Assert.False(cell.Boolean);
        }

        [Theory]
        [InlineData(5)]                     // an Int32 that is not an error
        [InlineData(-2146828288)]           // 0x800A0000 with no code
        [InlineData(-2147024809)]           // 0x80070057, another facility
        public void An_Int32_that_is_no_error_is_unsupported(int value)
        {
            CellValue cell;
            Assert.False(ExcelValues.TryRead(value, out cell));
            Assert.Equal(CellKind.Empty, cell.Kind);
        }

        [Fact]
        public void Kinds_Excel_never_gives_are_unsupported()
        {
            CellValue cell;
            Assert.False(ExcelValues.TryRead(12.5m, out cell));
            Assert.False(ExcelValues.TryRead(new DateTime(2026, 12, 10), out cell));
            Assert.False(ExcelValues.TryRead(double.NaN, out cell));
            Assert.False(ExcelValues.TryRead(double.PositiveInfinity, out cell));
            Assert.False(ExcelValues.TryRead(1.5f, out cell));
        }

        [Fact]
        public void A_one_based_block_becomes_a_zero_based_grid()
        {
            object[,] grid = ExcelValues.ToGrid(Sheet.Block(Sheet.Row("a", 1.0), Sheet.Row(null, true)), 2, 2);
            Assert.Equal(0, grid.GetLowerBound(0));
            Assert.Equal("a", grid[0, 0]);
            Assert.Equal(1.0, grid[0, 1]);
            Assert.Null(grid[1, 0]);
            Assert.True((bool)grid[1, 1]);
        }

        [Fact]
        public void One_row_and_one_column_are_blocks_too()
        {
            Assert.Equal(3.0, ExcelValues.ToGrid(Sheet.Block(Sheet.Row(1.0, 2.0, 3.0)), 1, 3)[0, 2]);
            Assert.Equal("c", ExcelValues.ToGrid(Sheet.Block(Sheet.Row("a"), Sheet.Row("b"), Sheet.Row("c")), 3, 1)[2, 0]);
        }

        [Fact]
        public void One_cell_is_a_scalar_and_an_empty_one_is_null()
        {
            Assert.Equal("P1", ExcelValues.ToGrid("P1", 1, 1)[0, 0]);
            Assert.Null(ExcelValues.ToGrid(null, 1, 1)[0, 0]);
            Assert.Equal(7.0, ExcelValues.ToGrid(Sheet.Block(Sheet.Row(7.0)), 1, 1)[0, 0]);
        }

        [Fact]
        public void A_shape_that_does_not_fit_is_the_callers_mistake()
        {
            Assert.Throws<ArgumentException>(() => ExcelValues.ToGrid(Sheet.Block(Sheet.Row(1.0, 2.0)), 1, 3));
            Assert.Throws<ArgumentException>(() => ExcelValues.ToGrid(Sheet.Block(Sheet.Row(1.0, 2.0)), 2, 1));
            Assert.Throws<ArgumentException>(() => ExcelValues.ToGrid("one value", 1, 2));
            Assert.Throws<ArgumentException>(() => ExcelValues.ToGrid(new object[] { 1.0, 2.0 }, 1, 2));
            Assert.Throws<ArgumentException>(() => ExcelValues.ToGrid("a value", 0, 2));

            // Bigger than its counts is a misfit too, never cut down; a scalar covers one cell only; and a 1-D array is
            // refused even for one cell, because Value2 never gives one (#307, tests SF-3).
            Assert.Throws<ArgumentException>(() => ExcelValues.ToGrid(Sheet.Block(Sheet.Row(1.0, 2.0, 3.0)), 1, 2));
            Assert.Throws<ArgumentException>(() => ExcelValues.ToGrid(Sheet.Block(Sheet.Row(1.0), Sheet.Row(2.0)), 1, 1));
            Assert.Throws<ArgumentException>(() => ExcelValues.ToGrid("one value", 2, 1));
            Assert.Throws<ArgumentException>(() => ExcelValues.ToGrid(new object[] { 1.0 }, 1, 1));
            Assert.Empty(ExcelValues.ToGrid(null, 0, 2));
            Assert.Throws<ArgumentOutOfRangeException>(() => ExcelValues.ToGrid(null, -1, 2));
        }

        [Fact]
        public void HasFormula_mixed_or_unknown_counts_as_a_formula()
        {
            Assert.True(ExcelValues.ReadHasFormula(true));
            Assert.False(ExcelValues.ReadHasFormula(false));
            Assert.True(ExcelValues.ReadHasFormula(DBNull.Value));
            Assert.True(ExcelValues.ReadHasFormula(null));
            Assert.Throws<ArgumentException>(() => ExcelValues.ReadHasFormula(1));
        }
    }
}
