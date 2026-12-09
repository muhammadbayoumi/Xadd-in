using System;
using System.Drawing;
using mbi.gallery;
using Xunit;

namespace Gallery.Tests
{
    /// <summary>
    /// The contrast function against pairs whose ratio WCAG's formula fixes, so every later contrast test of a
    /// state colour rests on a function that is right at the 4.5:1 and 3:1 lines.
    /// </summary>
    public class ContrastTests
    {
        private static double Ratio(int first, int second) =>
            Contrast.Ratio(Color.FromArgb(first | unchecked((int)0xFF000000)), Color.FromArgb(second | unchecked((int)0xFF000000)));

        [Fact]
        public void Black_on_white_is_21_to_1()
        {
            Assert.Equal(21.0, Contrast.Ratio(Color.Black, Color.White), 6);
        }

        [Fact]
        public void A_colour_on_itself_is_1_to_1()
        {
            Assert.Equal(1.0, Ratio(0x217346, 0x217346), 6);
        }

        [Fact]
        public void Grey_767676_on_white_is_just_above_the_text_line()
        {
            double ratio = Ratio(0x767676, 0xFFFFFF);

            Assert.Equal(4.54, Math.Round(ratio, 2));
            Assert.True(ratio >= 4.5);
        }

        [Fact]
        public void Grey_777777_on_white_is_just_below_the_text_line()
        {
            double ratio = Ratio(0x777777, 0xFFFFFF);

            Assert.Equal(4.48, Math.Round(ratio, 2));
            Assert.True(ratio < 4.5);
        }

        [Theory]
        [InlineData(0xFF0000, 4.00)]
        [InlineData(0x00FF00, 1.37)]
        [InlineData(0x0000FF, 8.59)]
        public void Each_channel_carries_its_own_weight(int colour, double onWhite)
        {
            Assert.Equal(onWhite, Math.Round(Ratio(colour, 0xFFFFFF), 2));
        }

        [Fact]
        public void The_order_of_the_two_colours_does_not_matter()
        {
            Assert.Equal(Ratio(0x323232, 0xFAFAFA), Ratio(0xFAFAFA, 0x323232), 12);
        }

        [Fact]
        public void A_colour_that_is_not_opaque_is_refused()
        {
            Assert.Throws<ArgumentException>(() => Contrast.Ratio(Color.FromArgb(128, 0, 0, 0), Color.White));
        }
    }
}
