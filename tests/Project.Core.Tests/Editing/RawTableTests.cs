using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using Xunit;
using static Platform.Tests.Editing.Sheet;

namespace Platform.Tests.Editing
{
    /// <summary>The three reads of design 3.6.3, checked once where the host's Excel layer hands them over.</summary>
    public class RawTableTests
    {
        private static readonly object Header = Block(new object[] { "Mark", "Length" });

        [Fact]
        public void A_raw_table_keeps_where_it_sits()
        {
            var raw = new RawTable("Piles", 3, 2, Header, 1, Block(Row("P1", 1.0)), false);
            Assert.Equal("Piles", raw.ExcelName);
            Assert.Equal(3, raw.HeaderRow);
            Assert.Equal(2, raw.ColumnCount);
            Assert.Equal(1, raw.RowCount);
        }

        [Fact]
        public void A_raw_table_refuses_counts_outside_a_sheet()
        {
            Assert.Throws<ArgumentException>(() => new RawTable(" ", 1, 2, Header, 0, null, null));
            Assert.Throws<ArgumentOutOfRangeException>(() => new RawTable("Piles", 0, 2, Header, 0, null, null));
            Assert.Throws<ArgumentOutOfRangeException>(() => new RawTable("Piles", 1, 0, null, 0, null, null));
            Assert.Throws<ArgumentOutOfRangeException>(() => new RawTable("Piles", 1, 16385, null, 0, null, null));
            Assert.Throws<ArgumentOutOfRangeException>(() => new RawTable("Piles", 1, 2, Header, -1, null, null));
            Assert.Throws<ArgumentOutOfRangeException>(() => new RawTable("Piles", 1048576, 1, "Mark", 1, "P1", false));
            Assert.Equal(1048575, new RawTable("Piles", 1048575, 1, "Mark", 1, "P1", false).HeaderRow);
        }

        [Fact]
        public void A_raw_table_checks_its_shapes_once()
        {
            Assert.Throws<ArgumentException>(() => new RawTable("Piles", 1, 2, Header, 2, Block(Row("P1", 1.0)), false));
            Assert.Throws<ArgumentException>(() => new RawTable("Piles", 1, 3, Header, 0, null, null));
            Assert.Throws<ArgumentException>(() => new RawTable("Piles", 1, 2, Header, 0, Block(Row("P1", 1.0)), null));
            Assert.Throws<ArgumentException>(() => new RawTable("Piles", 1, 2, Header, 1, Block(Row("P1", 1.0)), 1));
        }

        [Fact]
        public void A_refusal_names_the_read_that_was_wrong()
        {
            // The host's Excel layer hands over three reads; a refusal names the one that did not fit (#307, code-quality S2).
            Assert.Equal("headerValue2", Assert.Throws<ArgumentException>(() => new RawTable("Piles", 1, 3, Header, 0, null, null)).ParamName);
            Assert.Equal("bodyValue2",
                Assert.Throws<ArgumentException>(() => new RawTable("Piles", 1, 2, Header, 2, Block(Row("P1", 1.0)), false)).ParamName);
            Assert.Equal("hasFormula",
                Assert.Throws<ArgumentException>(() => new RawTable("Piles", 1, 2, Header, 1, Block(Row("P1", 1.0)), 1)).ParamName);
            Assert.Equal("rowCount", Assert.Throws<ArgumentOutOfRangeException>(() => new RawTable("Piles", 1048576, 1, "Mark", 1, "P1", false)).ParamName);
            Assert.Equal("headerRow", Assert.Throws<ArgumentOutOfRangeException>(() => new RawTable("Piles", 0, 2, Header, 0, null, null)).ParamName);
        }

        [Fact]
        public void A_table_without_a_body_needs_no_formula_flag()
        {
            Assert.Equal(0, new RawTable("Piles", 1, 2, Header, 0, null, "anything").RowCount);
        }

        // Excel gives a cell's formula as its text, a value as its own text, and a text that begins with "=" (typed with an apostrophe) as that text. A formula
        // can give that very text, so such a cell is asked by itself.
        [Fact]
        public void A_cell_holds_a_formula_where_its_formula_is_not_its_own_text()
        {
            object[,] values = Block(Row("P1", 2.0), Row("=1+1", 3.0), Row("=B1", "=A1")), formulas = Block(Row("P1", "=1+1"), Row("=1+1", "3"), Row("=B1", "=A1"));
            var asked = new List<(int, int)>();
            var raw = new RawTable("Piles", 3, 2, Header, 3, values, DBNull.Value, formulas, (row, column) =>
            {
                asked.Add((row, column));
                return row == 2 && column == 1;
            });
            Assert.Equal(new[] { (4, 1), (6, 1) }, raw.Formulas.OrderBy(f => f));
            Assert.Equal(new[] { (1, 0), (2, 0), (2, 1) }, asked);
        }

        [Fact]
        public void A_table_that_is_not_asked_for_its_formulas_does_not_tell_them()
        {
            Assert.Null(new RawTable("Piles", 3, 2, Header, 1, Block(Row("P1", 1.0)), true).Formulas);

            // One cell alone: Excel gives its formula bare.
            Assert.Equal(new[] { (4, 0) }, new RawTable("Marks", 3, 1, "Mark", 1, "P1", true, "=A1").Formulas);
            Assert.Equal("bodyFormula", Assert.Throws<ArgumentException>(() => new RawTable("Piles", 3, 2, Header, 1, Block(Row("P1", 1.0)), true, "=A1")).ParamName);
        }

        // Also in a row that is blank otherwise, which is no row of the table.
        [Fact]
        public void A_table_that_was_read_tells_its_formulas()
        {
            var schema = new TableSchema("marks", "Marks", new[] { "Mark" }, new[] { new ColumnSpec("Mark", ColumnType.Text, required: true) }, new TableSheetLayout("Marks"));
            TableSnapshot table = TableReading.Read(schema, new RawTable("Marks", 3, 2, Block(new object[] { "Mark", "Mine" }), 3, Block(Row("P1", 2.0), Row("P2", 3.0), Row(null, "")), DBNull.Value,
                Block(Row("P1", "=1+1"), Row("P2", "3"), Row("", "=A6&A6"))), TextHasher.Instance);
            Assert.Equal((2, 3), (table.Rows.Count, table.BodyRowCount));
            foreach (TableSnapshot one in new[] { table, table.With(new TableProblem[0]) })
                Assert.Equal((true, false, false, true), (one.HoldsFormula(4, 1), one.HoldsFormula(4, 0), one.HoldsFormula(5, 1), one.HoldsFormula(6, 1)));
        }
    }
}
