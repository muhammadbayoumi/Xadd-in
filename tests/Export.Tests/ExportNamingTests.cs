using mbiXaddin.Core.Utils;
using Xunit;

namespace Export.Tests
{
    /// <summary>
    /// Exercises the pure Excel-naming rules used across the export pipeline (sheet/table name
    /// sanitization + column-index → letter mapping). These ran inside ExportEngine/WorksheetRenderer
    /// with no coverage; extracting them to ExportNaming makes the edge cases testable in isolation.
    /// </summary>
    public class ExportNamingTests
    {
        // ════════════════════════════════════════════════════════════
        // SanitizeSheetName
        // ════════════════════════════════════════════════════════════

        [Theory]
        [InlineData(null, "Sheet")]
        [InlineData("", "Sheet")]
        [InlineData("   ", "Sheet")]
        [InlineData("Suppliers", "Suppliers")]
        [InlineData("أسعار المواد", "أسعار المواد")]   // non-Latin is preserved
        public void SanitizeSheetName_basic(string input, string expected)
            => Assert.Equal(expected, ExportNaming.SanitizeSheetName(input));

        [Fact]
        public void SanitizeSheetName_replaces_all_forbidden_chars()
            => Assert.Equal("a_b_c_d_e_f_g_h", ExportNaming.SanitizeSheetName("a/b\\c*d[e]f:g?h"));

        [Fact]
        public void SanitizeSheetName_trims_surrounding_whitespace()
            => Assert.Equal("Hello", ExportNaming.SanitizeSheetName("   Hello   "));

        [Fact]
        public void SanitizeSheetName_caps_at_31_chars()
        {
            string result = ExportNaming.SanitizeSheetName(new string('x', 50));
            Assert.Equal(31, result.Length);
        }

        [Fact]
        public void SanitizeSheetName_exactly_31_is_unchanged()
        {
            string name = new string('x', 31);
            Assert.Equal(name, ExportNaming.SanitizeSheetName(name));
        }

        // ════════════════════════════════════════════════════════════
        // SanitizeTableName
        // ════════════════════════════════════════════════════════════

        [Theory]
        [InlineData(null, "Table1")]
        [InlineData("", "Table1")]
        [InlineData("   ", "Table1")]
        [InlineData("T_SUPPLIER", "T_SUPPLIER")]
        [InlineData("My Table", "My_Table")]      // spaces → underscore
        [InlineData("a-b-c", "a_b_c")]            // dashes → underscore
        [InlineData("a.b!c@d#e", "abcde")]        // invalid identifier chars stripped
        [InlineData("a/b\\c*d[e]f:g?h", "abcdefgh")]
        public void SanitizeTableName_basic(string input, string expected)
            => Assert.Equal(expected, ExportNaming.SanitizeTableName(input));

        [Fact]
        public void SanitizeTableName_prefixes_underscore_when_starting_with_digit()
            => Assert.Equal("_2024_RATES", ExportNaming.SanitizeTableName("2024_RATES"));

        [Fact]
        public void SanitizeTableName_all_invalid_chars_fall_back_to_default()
            => Assert.Equal("Table1", ExportNaming.SanitizeTableName("@#!."));

        [Fact]
        public void SanitizeTableName_caps_at_255_chars()
            => Assert.Equal(255, ExportNaming.SanitizeTableName(new string('a', 400)).Length);

        // ════════════════════════════════════════════════════════════
        // GetColumnLetter
        // ════════════════════════════════════════════════════════════

        [Theory]
        [InlineData(1, "A")]
        [InlineData(2, "B")]
        [InlineData(26, "Z")]
        [InlineData(27, "AA")]
        [InlineData(28, "AB")]
        [InlineData(52, "AZ")]
        [InlineData(53, "BA")]
        [InlineData(702, "ZZ")]
        [InlineData(703, "AAA")]
        public void GetColumnLetter_maps_index_to_excel_letter(int col, string expected)
            => Assert.Equal(expected, ExportNaming.GetColumnLetter(col));

        [Fact]
        public void GetColumnLetter_zero_or_negative_is_empty()
        {
            Assert.Equal("", ExportNaming.GetColumnLetter(0));
            Assert.Equal("", ExportNaming.GetColumnLetter(-5));
        }

        // ════════════════════════════════════════════════════════════
        // ResolveHeader — alias > DISPLAY_HEADER > attribute key
        // ════════════════════════════════════════════════════════════

        [Theory]
        [InlineData("Rate 2025", "Rate [EGP]", "Rate_EGP", "Rate 2025")]   // alias wins
        [InlineData(null, "Rate [EGP]", "Rate_EGP", "Rate [EGP]")]          // no alias → DISPLAY_HEADER
        [InlineData("", "Rate [EGP]", "Rate_EGP", "Rate [EGP]")]            // blank alias → DISPLAY_HEADER
        [InlineData("   ", "Rate [EGP]", "Rate_EGP", "Rate [EGP]")]         // whitespace alias → DISPLAY_HEADER
        [InlineData(null, null, "Rate_EGP", "Rate_EGP")]                    // nothing → raw key
        [InlineData(null, "", "Rate_EGP", "Rate_EGP")]                      // blank header → raw key
        [InlineData(null, "   ", "Rate_EGP", "Rate_EGP")]                   // whitespace header → raw key
        public void ResolveHeader_falls_back_correctly(string alias, string displayHeader, string key, string expected)
            => Assert.Equal(expected, ExportNaming.ResolveHeader(alias, displayHeader, key));
    }
}
