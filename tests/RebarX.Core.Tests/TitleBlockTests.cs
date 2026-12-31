using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using mbi.rebarx.core;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>
    /// The title block's values and each sheet's drawing number (#755, the owner's answers on #610 step 8): what is
    /// kept of each value, and the number typed for a pile type, or the made one.
    /// </summary>
    public sealed class TitleBlockTests
    {
        /// <summary>A title block with the prefix and the typed numbers given.</summary>
        private static TitleBlock Block(string prefix, params KeyValuePair<string, string>[] typed)
        {
            return new TitleBlock("Firm", "Tower A", "Owner Co", "A. Artist", "B. Checker", "C. Engineer",
                                  "FOR APPROVAL", prefix, typed);
        }

        /// <summary>A row of the pile types table: its type mark, and the drawing number typed in it.</summary>
        private static KeyValuePair<string, string> Pair(string type, string number)
        {
            return new KeyValuePair<string, string>(type, number);
        }

        [Fact]
        public void MeasureOnlyThePrefixThatCanFitOnceForAllMarks()
        {
            var block = new TitleBlock("", "", "", "", "", "", "", "", null, drawingTitle: new string('W', 30000));
            int measured = 0;
            var fit = block.FitTitles(text =>
            {
                if (text.Contains("W")) measured += text.Length;
                return text.Length;
            }, 60);
            for (int i = 1; i <= 100; i++) Assert.EndsWith("… P" + i, fit("P" + i).Text);
            Assert.Equal(61, measured);
        }

        [Fact]
        public void DefaultTitleKeepsEvenAnOversizeMark()
        {
            var mark = new string('W', 100);
            var typed = new TitleBlock("", "", "", "", "", "", "", "", null, drawingTitle: "PILES");
            Assert.Equal(mark, typed.FitTitles(s => s.Length, 10)(mark).Text);
            Assert.Equal("PILE TYPE " + mark, Block("").FitTitles(s => s.Length, 10)(mark).Text);
        }

        [Fact]
        public void Each_value_is_kept_trimmed()
        {
            var block = new TitleBlock("  Firm  ", " Tower A ", "  Owner Co ", " A. Artist  ", "  B. Checker ",
                                       " C. Engineer  ", "  FOR APPROVAL ", "  PRJ-RX  ", null);

            Assert.Equal("Firm", block.LegalOwner);
            Assert.Equal("Tower A", block.Project);
            Assert.Equal("Owner Co", block.Client);
            Assert.Equal("A. Artist", block.DrawnBy);
            Assert.Equal("B. Checker", block.CheckedBy);
            Assert.Equal("C. Engineer", block.ApprovedBy);
            Assert.Equal("FOR APPROVAL", block.Status);
            Assert.Equal("PRJ-RX", block.DrawingNumberPrefix);
        }

        [Fact]
        public void A_null_value_is_empty()
        {
            var block = new TitleBlock(null, null, null, null, null, null, null, null, null);

            Assert.Equal(string.Empty, block.LegalOwner);
            Assert.Equal(string.Empty, block.Project);
            Assert.Equal(string.Empty, block.Client);
            Assert.Equal(string.Empty, block.DrawnBy);
            Assert.Equal(string.Empty, block.CheckedBy);
            Assert.Equal(string.Empty, block.ApprovedBy);
            Assert.Equal(string.Empty, block.Status);
            Assert.Equal(string.Empty, block.DrawingNumberPrefix);
        }

        [Fact]
        public void A_blank_status_stays_blank()
        {
            var block = new TitleBlock(null, null, null, null, null, null, "   ", null, null);

            Assert.Equal(string.Empty, block.Status);
        }

        [Fact]
        public void The_default_status_is_for_approval()
        {
            Assert.Equal("FOR APPROVAL", TitleBlock.DefaultStatus);
        }

        [Fact]
        public void A_typed_number_replaces_only_the_prefix()
        {
            var block = Block("PRJ-RX", Pair("P1", "S-100"));

            Assert.Equal("S-100-01", block.DrawingNumber("P1", 1));
            Assert.Equal("S-100-02", block.DrawingNumber("P1", 2));
            Assert.Equal("S-100-03", block.DrawingNumber("P1", 3));
        }

        [Fact]
        public void Project_numbers_include_the_latest_revision()
        {
            var title = Block("ABC-ST");
            Assert.Equal("ABC-ST-01-A", title.DrawingNumber("P1", 1, " A "));
            Assert.Equal("ABC-ST-02-A", title.DrawingNumber("P1", 2, " A "));
            Assert.Equal("ABC-ST-03-A", title.DrawingNumber("P2", 3, " A "));
            Assert.Equal("ABC-ST-04-A", title.DrawingNumber("P2", 4, " A "));
            Assert.Equal("ABC-ST-01", title.DrawingNumber("P1", 1, " "));
            Assert.Equal("01-A", Block("").DrawingNumber("P1", 1, "A"));
            Assert.Equal("ABC-ST-01-A", Block(" ABC-ST- ").DrawingNumber("P1", 1, "A"));
            Assert.Equal("ABC-01-A", Block("ABC- -").DrawingNumber("P1", 1, "A"));
            Assert.Equal("ABC-ST-P2", Block("ABC-ST-").ScheduleNumber("P2", null));
        }

        [Fact]
        public void A_typed_number_is_trimmed()
        {
            Assert.Equal("S-100-01", Block("PRJ-RX", Pair("P1", "  S-100 ")).DrawingNumber("P1", 1));
        }

        [Fact]
        public void A_type_is_matched_trimmed_and_ignoring_case()
        {
            Assert.Equal("S-100-01", Block("PRJ-RX", Pair(" p1 ", "S-100")).DrawingNumber("P1", 1));
        }

        [Fact]
        public void A_blank_number_with_a_prefix_is_made_from_the_prefix_and_sheet()
        {
            var block = Block("PRJ-RX", Pair("P1", ""));

            Assert.Equal("PRJ-RX-01", block.DrawingNumber("P1", 1));
            Assert.Equal("PRJ-RX-02", block.DrawingNumber("P1", 2));
        }

        [Fact]
        public void A_type_with_no_row_takes_the_made_number()
        {
            Assert.Equal("PRJ-RX-01", Block("PRJ-RX").DrawingNumber("P2", 1));
        }

        [Fact]
        public void A_blank_number_and_a_blank_prefix_give_the_sheet()
        {
            Assert.Equal("01", Block(null, Pair("P1", "  ")).DrawingNumber("P1", 1));
        }

        [Fact]
        public void The_type_mark_is_left_out()
        {
            Assert.Equal("01", Block("").DrawingNumber(" p1 ", 1));
        }

        [Theory]
        [InlineData(9, "09")]
        [InlineData(12, "12")]
        [InlineData(100, "100")]
        public void The_sheet_takes_two_digits_or_more(int sheet, string expected)
        {
            Assert.Equal(expected, Block("").DrawingNumber("P1", sheet));
        }

        [Fact]
        public void The_first_row_of_a_type_counts()
        {
            Assert.Equal("PRJ-RX-01",
                         Block("PRJ-RX", Pair("P1", ""), Pair("P1", "S-200")).DrawingNumber("P1", 1));
            Assert.Equal("S-100-01", Block("PRJ-RX", Pair("P1", "S-100"), Pair("P1", "S-200")).DrawingNumber("P1", 1));
        }

        [Fact]
        public void A_null_key_is_a_blank_type()
        {
            Assert.Equal("S-100-01", Block("PRJ-RX", Pair(null, "S-1"), Pair("P1", "S-100")).DrawingNumber("P1", 1));
        }

        [Fact]
        public void A_null_number_is_blank()
        {
            Assert.Equal("PRJ-RX-01", Block("PRJ-RX", Pair("P1", null)).DrawingNumber("P1", 1));
        }

        [Fact]
        public void Null_typed_numbers_are_none()
        {
            var block = new TitleBlock(null, null, null, null, null, null, null, "", null);

            Assert.Equal("01", block.DrawingNumber("P1", 1));
        }

        [Fact]
        public void The_pairs_are_copied()
        {
            var typed = new List<KeyValuePair<string, string>> { Pair("P1", "S-100") };
            var block = new TitleBlock(null, null, null, null, null, null, null, "PRJ-RX", typed);

            typed.Clear();

            Assert.Equal("S-100-01", block.DrawingNumber("P1", 1));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("  ")]
        public void A_blank_type_is_refused(string type)
        {
            ArgumentException refused = Assert.Throws<ArgumentException>(() => Block("PRJ-RX").DrawingNumber(type, 1));

            Assert.Equal("type", refused.ParamName);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public void A_sheet_below_one_is_refused(int sheet)
        {
            ArgumentOutOfRangeException refused =
                Assert.Throws<ArgumentOutOfRangeException>(() => Block("PRJ-RX").DrawingNumber("P1", sheet));

            Assert.Equal("sheet", refused.ParamName);
        }

        [Theory]
        [InlineData("ar-SA")]
        [InlineData("fa-IR")]
        public void The_number_is_the_same_under_another_culture(string culture)
        {
            CultureInfo before = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo(culture);

                Assert.Equal("PRJ-01", Block("PRJ").DrawingNumber("P1", 1));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = before;
            }
        }
    }
}
