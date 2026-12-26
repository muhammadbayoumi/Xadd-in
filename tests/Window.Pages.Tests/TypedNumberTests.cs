using System.Globalization;
using mbi.platform.window;
using Xunit;

namespace Window.Pages.Tests
{
    /// <summary>How a table reads a number the user typed or pasted (#2059): a misplaced separator is never another number.</summary>
    public class TypedNumberTests
    {
        private static NumberFormatInfo Format(string group, string point, params int[] sizes) => new NumberFormatInfo
        {
            NumberGroupSeparator = group, NumberDecimalSeparator = point, NumberGroupSizes = sizes.Length == 0 ? new[] { 3 } : sizes,
        };

        private static void Reads(double? expected, string text, NumberFormatInfo format)
        {
            bool read = TypedNumber.TryRead(text, format, out double number);
            Assert.Equal((text, expected), (text, read ? number : (double?)null));
        }

        [Theory]
        [InlineData("512343,80", null)]
        [InlineData("1,5", null)]
        [InlineData("512,343.80", 512343.8)]
        [InlineData("1,234,567", 1234567.0)]
        [InlineData("12,34,567", null)]
        [InlineData("1,23", null)]
        [InlineData(",123", null)]
        [InlineData("1,,234", null)]
        [InlineData("1234,567", null)]
        [InlineData("1,234,", null)]
        [InlineData("1.234,5", null)]
        [InlineData("1.234,567", null)]
        [InlineData("1,234.567,8", null)]
        [InlineData("-1,234.5", -1234.5)]
        [InlineData("+1,234", 1234.0)]
        [InlineData("-,123", null)]
        [InlineData("1,234-", null)]
        [InlineData("(1,234)", null)]
        [InlineData("1234-", null)]
        [InlineData("(1234)", null)]
        [InlineData(" 1,234 ", 1234.0)]
        [InlineData("1.5e3", 1500.0)]
        [InlineData("1,234e2", 123400.0)]
        [InlineData("1,234E2", 123400.0)]
        [InlineData("1,234e1,0", null)]
        [InlineData("1.5e1,000", null)]
        [InlineData("1 234", null)]
        [InlineData("12500", 12500.0)]
        [InlineData(".5", 0.5)]
        [InlineData("", null)]
        [InlineData(",", null)]
        [InlineData("1,abc", null)]
        [InlineData("NaN", null)]
        [InlineData("1e999", null)]
        public void An_English_number(string text, double? expected) => Reads(expected, text, Format(",", "."));

        [Theory]
        [InlineData("512343,80", 512343.8)]
        [InlineData("1,5", 1.5)]
        [InlineData("512,343.80", null)]
        [InlineData("1,234,567", null)]
        [InlineData("1.234,5", 1234.5)]
        [InlineData("1.234", 1234.0)]
        [InlineData("1.5", null)]
        [InlineData("1.5e3", null)]
        public void A_German_number(string text, double? expected) => Reads(expected, text, Format(".", ","));

        [Fact]
        public void A_no_break_space_between_groups_is_typed_as_a_plain_one()
        {
            foreach (int space in new[] { 0xA0, 0x202F })
            {
                string own = ((char)space).ToString();
                NumberFormatInfo format = Format(own, ",");
                Reads(512343.8, "512 343,80", format);
                Reads(512343.8, "512" + own + "343,80", format);
                Reads(1234567, " 1 234 567 ", format);
                Reads(null, "12 34", format);
                Reads(null, "1  234", format);
            }
        }

        [Fact]
        public void The_groups_sizes_are_the_formats()
        {
            // Indian: three, then twos. A last size of 0 leaves the rest in one group.
            Reads(1234567, "12,34,567", Format(",", ".", 3, 2));
            Reads(12345678, "1,23,45,678", Format(",", ".", 3, 2));
            Reads(null, "1,234,567", Format(",", ".", 3, 2));
            Reads(1234567, "1234,567", Format(",", ".", 3, 0));
            Reads(null, "1,234,567", Format(",", ".", 3, 0));
            Reads(null, "1,234", Format(",", ".", 0));
        }

        [Fact]
        public void The_users_own_culture_reads_what_it_writes()
        {
            foreach (string name in new[] { "en-US", "de-DE", "fr-FR", "en-IN", "de-CH" })
            {
                NumberFormatInfo format = CultureInfo.GetCultureInfo(name).NumberFormat;
                Reads(-1234567.25, (-1234567.25).ToString("N2", format), format);
            }
        }
    }
}
