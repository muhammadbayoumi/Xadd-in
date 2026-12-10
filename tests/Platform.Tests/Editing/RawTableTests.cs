using System;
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
    }
}
