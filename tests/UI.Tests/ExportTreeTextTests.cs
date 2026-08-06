using mbiXaddin.Core.UI;
using Xunit;

namespace UI.Tests
{
    // Menu wording for the export tree. It lives in the pure layer for one reason: "1 rows" is the kind
    // of defect that ships, because it only appears for the single category nobody tests with — and the
    // Sika table has exactly one such category (Weatherproofing sealant, 1 product).
    public class ExportTreeTextTests
    {
        [Fact]
        public void One_row_is_singular()
            => Assert.Equal("(1 row)", ExportTreeText.RowCount(1));

        [Theory]
        [InlineData(0, "(0 rows)")]
        [InlineData(2, "(2 rows)")]
        [InlineData(87, "(87 rows)")]
        public void Everything_else_is_plural(int n, string expected)
            => Assert.Equal(expected, ExportTreeText.RowCount(n));

        // The label used to read "Export all" at every level, so the same two words meant the whole
        // table at the root and one category inside a folder, with nothing to tell them apart.
        [Fact]
        public void An_export_item_names_the_scope_it_covers()
        {
            Assert.Equal("Export Sika  (87 rows)", ExportTreeText.ExportItem("Sika", 87));
            Assert.Equal("Export Water proofing  (12 rows)", ExportTreeText.ExportItem("Water proofing", 12));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void A_missing_scope_degrades_to_a_bare_verb_not_a_dangling_one(string scope)
        {
            // "Export  (5 rows)", never "Export   (5 rows)" with a hole where a name should be.
            Assert.Equal("Export  (5 rows)", ExportTreeText.ExportItem(scope, 5));
        }

        [Fact]
        public void Scope_whitespace_is_trimmed_so_the_spacing_stays_even()
            => Assert.Equal("Export Sika  (3 rows)", ExportTreeText.ExportItem("  Sika  ", 3));

        [Fact]
        public void A_value_item_is_the_value_then_its_count()
        {
            Assert.Equal("Concrete repairing  (2 rows)", ExportTreeText.ValueItem("Concrete repairing", 2));
            Assert.Equal("Weatherproofing sealant  (1 row)", ExportTreeText.ValueItem("Weatherproofing sealant", 1));
        }

        // Counts are machine data. Formatting them against the ambient culture is how a digit group
        // separator or an Eastern-Arabic numeral reaches a ribbon label on a localized machine.
        [Fact]
        public void Counts_are_formatted_invariantly()
        {
            var previous = System.Globalization.CultureInfo.CurrentCulture;
            try
            {
                System.Globalization.CultureInfo.CurrentCulture =
                    new System.Globalization.CultureInfo("ar-SA");
                Assert.Equal("(1234 rows)", ExportTreeText.RowCount(1234));
            }
            finally { System.Globalization.CultureInfo.CurrentCulture = previous; }
        }
    }
}
