using System;
using System.Globalization;
using Xunit;
using mbiXaddin.Core.Utils;

namespace Core.Tests
{
    /// <summary>
    /// Unit tests for <see cref="SmartConverter"/> — the culture-aware, never-throws type converter
    /// that turns raw sheet text into typed values. This is where human data-entry quirks (Arabic
    /// numerals, European vs English separators, currency symbols, locale dates) are absorbed, so it
    /// is the highest-value pure class to lock down with tests.
    /// </summary>
    public class SmartConverterTests
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        // ─────────────────────────────────────────────────────────────
        // ToDecimal — Arabic numerals, currency, and separator handling
        // ─────────────────────────────────────────────────────────────

        [Theory]
        [InlineData("1234", "1234")]
        [InlineData("1234.56", "1234.56")]
        [InlineData("1,234.56", "1234.56")]      // English: comma = thousands, dot = decimal
        [InlineData("1.234,56", "1234.56")]      // European: dot = thousands, comma = decimal
        [InlineData("1,200", "1200")]            // bare comma + 3 digits = thousands, not 1.2
        [InlineData("١٢٣٤", "1234")]              // Eastern-Arabic numerals
        [InlineData("١٢٣٤٫٥٦", "1234.56")]        // Eastern-Arabic numerals + Arabic decimal mark
        [InlineData("﷼ 1,200", "1200")]          // currency symbol stripped
        [InlineData("$99.99", "99.99")]          // currency symbol stripped
        [InlineData("+50", "50")]                // leading plus stripped
        public void ToDecimal_parses_localized_numbers(string input, string expected)
        {
            decimal? result = SmartConverter.ToDecimal(input);
            Assert.True(result.HasValue, $"expected a value for '{input}'");
            Assert.Equal(decimal.Parse(expected, Inv), result.Value);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("abc")]
        [InlineData("not-a-number")]
        public void ToDecimal_returns_null_for_blank_or_garbage(string input)
        {
            Assert.Null(SmartConverter.ToDecimal(input));
        }

        // ─────────────────────────────────────────────────────────────
        // IsTrue — bilingual boolean parsing
        // ─────────────────────────────────────────────────────────────

        [Theory]
        [InlineData("1")]
        [InlineData("true")]
        [InlineData("TRUE")]   // case-insensitive
        [InlineData("yes")]
        [InlineData("y")]
        [InlineData("on")]
        [InlineData("نعم")]
        [InlineData("صح")]
        [InlineData("صحيح")]
        public void IsTrue_recognizes_truthy_values(string input) =>
            Assert.True(SmartConverter.IsTrue(input));

        [Theory]
        [InlineData("0")]
        [InlineData("false")]
        [InlineData("No")]
        [InlineData("n")]
        [InlineData("off")]
        [InlineData("لا")]
        [InlineData("خطأ")]
        [InlineData("غلط")]
        public void IsTrue_recognizes_falsy_values(string input) =>
            Assert.False(SmartConverter.IsTrue(input));

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("maybe")]
        [InlineData("2")]
        public void IsTrue_returns_null_for_unknown(string input) =>
            Assert.Null(SmartConverter.IsTrue(input));

        // ─────────────────────────────────────────────────────────────
        // ToDateTime — multiple formats + Arabic numerals
        // ─────────────────────────────────────────────────────────────

        [Theory]
        [InlineData("2025-01-15")]
        [InlineData("15/01/2025")]              // dd/MM/yyyy (day > 12 so unambiguous)
        [InlineData("٢٠٢٥-٠١-١٥")]               // Eastern-Arabic numerals
        public void ToDateTime_parses_to_jan_15_2025(string input)
        {
            DateTime? result = SmartConverter.ToDateTime(input);
            Assert.True(result.HasValue, $"expected a date for '{input}'");
            Assert.Equal(new DateTime(2025, 1, 15), result.Value.Date);
        }

        [Fact]
        public void ToDateTime_parses_full_datetime()
        {
            DateTime? result = SmartConverter.ToDateTime("2025-01-15 14:30:00");
            Assert.Equal(new DateTime(2025, 1, 15, 14, 30, 0), result);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("not-a-date")]
        public void ToDateTime_returns_null_for_invalid(string input) =>
            Assert.Null(SmartConverter.ToDateTime(input));

        // ─────────────────────────────────────────────────────────────
        // ToGuid
        // ─────────────────────────────────────────────────────────────

        [Fact]
        public void ToGuid_parses_valid_guid()
        {
            var g = Guid.NewGuid();
            Assert.Equal(g, SmartConverter.ToGuid(g.ToString()));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("not-a-guid")]
        public void ToGuid_returns_null_for_invalid(string input) =>
            Assert.Null(SmartConverter.ToGuid(input));

        // ─────────────────────────────────────────────────────────────
        // ChangeType — general conversion incl. Nullable, rounding, enums
        // ─────────────────────────────────────────────────────────────

        private enum Color { Red, Green, Blue }

        [Fact]
        public void ChangeType_string_trims() =>
            Assert.Equal("hello", SmartConverter.ChangeType("  hello  ", typeof(string)));

        [Fact]
        public void ChangeType_int_from_clean_integer() =>
            Assert.Equal(123, SmartConverter.ChangeType("123", typeof(int)));

        [Theory]
        [InlineData("12.7", 13)]
        [InlineData("12.3", 12)]
        [InlineData("12.5", 12)]   // NOTE: Math.Round default is banker's rounding (half-to-even): 12.5 -> 12
        [InlineData("13.5", 14)]   //       and 13.5 -> 14, not "always round half up"
        public void ChangeType_int_rounds_decimal(string input, int expected) =>
            Assert.Equal(expected, SmartConverter.ChangeType(input, typeof(int)));

        [Fact]
        public void ChangeType_decimal() =>
            Assert.Equal(99.99m, SmartConverter.ChangeType("99.99", typeof(decimal)));

        [Fact]
        public void ChangeType_bool() =>
            Assert.Equal(true, SmartConverter.ChangeType("نعم", typeof(bool)));

        [Fact]
        public void ChangeType_unwraps_nullable() =>
            Assert.Equal(42, SmartConverter.ChangeType("42", typeof(int?)));

        [Fact]
        public void ChangeType_enum_case_insensitive() =>
            Assert.Equal(Color.Green, SmartConverter.ChangeType("green", typeof(Color)));

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void ChangeType_returns_null_for_blank(string input) =>
            Assert.Null(SmartConverter.ChangeType(input, typeof(int)));

        // ─────────────────────────────────────────────────────────────
        // ParseToDbValue — logical-type → storage value
        // ─────────────────────────────────────────────────────────────

        [Fact]
        public void ParseToDbValue_decimal() =>
            Assert.Equal(99.99m, SmartConverter.ParseToDbValue("99.99", "DECIMAL"));

        [Fact]
        public void ParseToDbValue_int() =>
            Assert.Equal(123, SmartConverter.ParseToDbValue("123", "INT"));

        [Fact]
        public void ParseToDbValue_bool_stored_as_one() =>
            Assert.Equal(1, SmartConverter.ParseToDbValue("yes", "BOOL"));   // SQLite stores bool as 0/1

        [Fact]
        public void ParseToDbValue_bool_stored_as_zero() =>
            Assert.Equal(0, SmartConverter.ParseToDbValue("no", "BOOL"));

        [Fact]
        public void ParseToDbValue_date_is_normalized_string() =>
            Assert.Equal("2025-01-15", SmartConverter.ParseToDbValue("15/01/2025", "DATE"));

        [Fact]
        public void ParseToDbValue_text_passthrough_trimmed() =>
            Assert.Equal("hello", SmartConverter.ParseToDbValue("  hello  ", "TEXT"));

        [Fact]
        public void ParseToDbValue_returns_null_for_blank() =>
            Assert.Null(SmartConverter.ParseToDbValue(null, "INT"));

        [Fact]
        public void ParseToDbValue_returns_null_for_unparseable_decimal() =>
            Assert.Null(SmartConverter.ParseToDbValue("abc", "DECIMAL"));
    }
}
