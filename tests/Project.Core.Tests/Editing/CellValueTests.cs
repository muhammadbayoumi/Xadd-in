using System;
using mbi.platform.editing;
using Xunit;

namespace Platform.Tests.Editing
{
    public class CellValueTests
    {
        [Fact]
        public void Default_is_an_empty_cell()
        {
            Assert.Equal(CellKind.Empty, default(CellValue).Kind);
            Assert.Equal(CellValue.Empty, default(CellValue));
            Assert.Equal("", default(CellValue).ToString());
            Assert.True(CellValue.Empty.IsBlank);   // so a required value, a key and a row all see it as missing (#307, tests SF-7)
        }

        [Theory]
        [InlineData(-0.0)]
        [InlineData(4.94E-324)]                    // the smallest subnormal
        [InlineData(2.2250738585072009E-308)]      // the largest subnormal
        [InlineData(-4.94E-324)]
        public void Minus_zero_and_subnormals_become_plus_zero_as_Excel_keeps_them(double value)
        {
            // SP-X5 (#128): Excel gives these back as +0, so the snapshot holds what Excel will hold.
            Assert.Equal(0L, BitConverter.DoubleToInt64Bits(CellValue.FromNumber(value).Number));
        }

        [Fact]
        public void The_smallest_normal_number_is_kept_exactly()
        {
            double smallestNormal = 2.2250738585072014E-308;
            Assert.Equal(BitConverter.DoubleToInt64Bits(smallestNormal),
                         BitConverter.DoubleToInt64Bits(CellValue.FromNumber(smallestNormal).Number));
            Assert.Equal(BitConverter.DoubleToInt64Bits(-smallestNormal),
                         BitConverter.DoubleToInt64Bits(CellValue.FromNumber(-smallestNormal).Number));
        }

        [Theory]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        [InlineData(double.NegativeInfinity)]
        public void A_cell_cannot_hold_NaN_or_an_infinity(double value)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => CellValue.FromNumber(value));
        }

        [Fact]
        public void Empty_text_is_text_and_blank()
        {
            CellValue text = CellValue.FromText("");
            Assert.Equal(CellKind.Text, text.Kind);
            Assert.NotEqual(CellValue.Empty, text);
            Assert.True(text.IsBlank);
            Assert.True(CellValue.FromText(" \t ").IsBlank);
            Assert.False(CellValue.FromText(" a ").IsBlank);
            Assert.False(CellValue.FromNumber(0).IsBlank);
            Assert.False(CellValue.FromBoolean(false).IsBlank);
            Assert.False(CellValue.FromError(2042).IsBlank);
            Assert.Throws<ArgumentNullException>(() => CellValue.FromText(null));
        }

        [Fact]
        public void Equality_is_by_kind_and_value()
        {
            Assert.Equal(CellValue.FromNumber(1.5), CellValue.FromNumber(1.5));
            Assert.True(CellValue.FromText("A") == CellValue.FromText("A"));
            Assert.True(CellValue.FromText("A") != CellValue.FromText("a"));
            Assert.NotEqual(CellValue.FromNumber(1), CellValue.FromText("1"));
            Assert.NotEqual(CellValue.FromNumber(1), CellValue.FromBoolean(true));
            Assert.Equal(CellValue.FromError(2007), CellValue.FromError(2007));
            Assert.Equal(CellValue.FromBoolean(true), CellValue.FromBoolean(true));
            Assert.Equal(CellValue.FromBoolean(false), CellValue.FromBoolean(false));   // every kind has its equal pair (#307, tests re-review 1)
            Assert.Equal(CellValue.FromNumber(-0.0).GetHashCode(), CellValue.FromNumber(0.0).GetHashCode());
            Assert.Throws<ArgumentOutOfRangeException>(() => CellValue.FromError(0));

            // Two values of one kind differ by their value, whatever the kind (#307, tests SF-1).
            Assert.NotEqual(CellValue.FromNumber(1), CellValue.FromNumber(2));
            Assert.NotEqual(CellValue.FromBoolean(true), CellValue.FromBoolean(false));
            Assert.NotEqual(CellValue.FromError(2007), CellValue.FromError(2042));
            Assert.True(CellValue.FromNumber(1).Equals((object)CellValue.FromNumber(1)));
            Assert.False(CellValue.FromNumber(1).Equals((object)CellValue.FromNumber(2)));
            Assert.False(CellValue.FromNumber(1).Equals((object)"1"));

            // The kind decides first: a 0 and a FALSE are not an empty cell, although the fields they hold are the default.
            Assert.NotEqual(CellValue.FromNumber(0), CellValue.Empty);
            Assert.NotEqual(CellValue.FromBoolean(false), CellValue.Empty);
        }

        [Fact]
        public void A_number_reads_in_G17_whatever_the_culture()
        {
            // Design 3.6.6: G17 with the invariant culture wherever a person reads a number.
            string text = Under.Culture("de-DE", () => CellValue.FromNumber(0.1).ToString());
            Assert.Equal("0.10000000000000001", text);
            Assert.Equal("12.5", Under.Culture("ar-EG", () => CellValue.FromNumber(12.5).ToString()));
            Assert.Equal("TRUE", CellValue.FromBoolean(true).ToString());
            Assert.Equal("FALSE", CellValue.FromBoolean(false).ToString());   // keys and choices are built from this text (#307, tests SF-2)
            Assert.Equal("#DIV/0!", CellValue.FromError(2007).ToString());
        }

        [Theory]
        [InlineData(2000, "#NULL!")]
        [InlineData(2007, "#DIV/0!")]
        [InlineData(2015, "#VALUE!")]
        [InlineData(2023, "#REF!")]
        [InlineData(2029, "#NAME?")]
        [InlineData(2036, "#NUM!")]
        [InlineData(2042, "#N/A")]
        [InlineData(2043, "#GETTING_DATA")]
        [InlineData(2045, "#SPILL!")]
        [InlineData(2046, "#CONNECT!")]
        [InlineData(2047, "#BLOCKED!")]
        [InlineData(2048, "#UNKNOWN!")]
        [InlineData(2049, "#FIELD!")]
        [InlineData(2050, "#CALC!")]
        [InlineData(1999, "#ERROR(1999)")]
        public void Each_error_code_has_its_name(int code, string name)
        {
            Assert.Equal(name, ExcelErrors.NameOf(code));

            // And back, for those Excel has a name for.
            int back;
            bool known = !name.StartsWith("#ERROR(", StringComparison.Ordinal);
            Assert.Equal(known, ExcelErrors.TryCodeOf(name.ToLowerInvariant(), out back));
            Assert.Equal(known ? code : 0, back);
        }
    }
}
