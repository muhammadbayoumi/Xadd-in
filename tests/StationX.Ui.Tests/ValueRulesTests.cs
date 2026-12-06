using System;
using System.Globalization;
using mbi.stationx.ui;
using Xunit;

namespace StationX.Ui.Tests
{
    /// <summary>
    /// Stage 1's value rules (STATIONX-DESIGN.md 3.6.8, 4.2.3): typed numbers in the invariant culture, a table's
    /// text never read as a number, required blanks and unknown choices refused, choices written canonical.
    /// </summary>
    public class ValueRulesTests
    {
        private static AlignmentField Field(string name)
        {
            AlignmentField field = AlignmentLayout.Field(name);
            Assert.NotNull(field);
            return field;
        }

        [Theory]
        [InlineData("12.5", 12.5)]
        [InlineData(" -3.25e2 ", -325.0)]
        [InlineData("+0.001", 0.001)]
        [InlineData("300", 300.0)]
        [InlineData("666918.7164", 666918.7164)]
        public void A_typed_number_is_read_in_the_invariant_culture(string text, double expected)
        {
            ValueCheck check = ValueRules.Typed(Field("Length"), text);

            Assert.True(check.Accepted);
            Assert.Null(check.RuleId);
            Assert.Equal(expected, check.Value);
        }

        [Theory]
        [InlineData("12,5")]
        [InlineData("1,250.5")]
        [InlineData("12.5 m")]
        [InlineData("abc")]
        [InlineData("NaN")]
        [InlineData("Infinity")]
        [InlineData("-Infinity")]
        [InlineData("∞")]
        [InlineData("1e400")]
        public void Typed_text_that_is_not_a_finite_invariant_number_is_C01(string text)
        {
            ValueCheck check = ValueRules.Typed(Field("Length"), text);

            Assert.False(check.Accepted);
            Assert.Equal("C-01", check.RuleId);
            Assert.Null(check.Value);
        }

        [Fact]
        public void The_threads_culture_changes_nothing()
        {
            CultureInfo before = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("de-DE");
                Assert.Equal(12.5, ValueRules.Typed(Field("Length"), "12.5").Value);
                Assert.Equal("C-01", ValueRules.Typed(Field("Length"), "12,5").RuleId);

                CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
                Assert.Equal("Right", ValueRules.Typed(Field("Turn"), "RIGHT").Value);
                Assert.Equal("Clothoid", ValueRules.Read(Field("Type"), "CLOTHOID").Value);
            }
            finally
            {
                CultureInfo.CurrentCulture = before;
            }
        }

        [Theory]
        [InlineData("No.")]
        [InlineData("Type")]
        [InlineData("Length")]
        [InlineData("Alignment start station")]
        [InlineData("Alignment start azimuth")]
        public void A_typed_blank_where_a_value_is_required_is_C02(string name)
        {
            foreach (string text in new[] { string.Empty, "   ", null })
            {
                ValueCheck check = ValueRules.Typed(Field(name), text);

                Assert.Equal("C-02", check.RuleId);
                Assert.Null(check.Value);
            }
        }

        [Theory]
        [InlineData("Start radius")]
        [InlineData("End radius")]
        [InlineData("Turn")]
        public void A_typed_blank_where_none_is_required_is_written_blank(string name)
        {
            ValueCheck check = ValueRules.Typed(Field(name), "  ");

            Assert.True(check.Accepted);
            Assert.Null(check.Value);
        }

        [Theory]
        [InlineData("Type", " arc ", "Arc")]
        [InlineData("Type", "CLOTHOID", "Clothoid")]
        [InlineData("Type", "straight", "Straight")]
        [InlineData("Turn", "left", "Left")]
        [InlineData("Turn", " Right", "Right")]
        public void A_typed_choice_is_matched_trimmed_and_ignoring_case_and_written_canonical(string name, string text,
                                                                                            string expected)
        {
            ValueCheck check = ValueRules.Typed(Field(name), text);

            Assert.True(check.Accepted);
            Assert.Equal(expected, check.Value);
        }

        [Theory]
        [InlineData("Type", "Straigt")]
        [InlineData("Type", "Spiral")]
        [InlineData("Type", "1")]
        [InlineData("Turn", "L")]
        [InlineData("Turn", "Lefts")]
        public void A_typed_choice_StationX_does_not_know_is_C06(string name, string text)
        {
            ValueCheck check = ValueRules.Typed(Field(name), text);

            Assert.Equal("C-06", check.RuleId);
            Assert.Null(check.Value);
        }

        [Fact]
        public void A_number_cell_is_read_as_it_is()
        {
            Assert.Equal(12.5, ValueRules.Read(Field("Length"), 12.5).Value);
            Assert.Equal(-0.0, ValueRules.Read(Field("Start radius"), -0.0).Value);
        }

        [Theory]
        [InlineData("12.5")]
        [InlineData("abc")]
        public void Text_in_a_number_cell_is_C01_even_when_it_reads_as_a_number(string text)
        {
            ValueCheck check = ValueRules.Read(Field("Length"), text);

            Assert.Equal("C-01", check.RuleId);
            Assert.Null(check.Value);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("  ")]
        public void A_blank_cell_reads_blank_whether_or_not_the_field_is_required(string cell)
        {
            foreach (string name in new[] { "No.", "Length", "Start radius", "Type", "Turn" })
            {
                ValueCheck check = ValueRules.Read(Field(name), cell);

                Assert.True(check.Accepted, name);
                Assert.Null(check.Value);
            }
        }

        [Fact]
        public void A_choice_cell_is_matched_as_typed_text_is_and_a_number_there_is_C06()
        {
            Assert.Equal("Arc", ValueRules.Read(Field("Type"), "  ARC").Value);
            Assert.Equal("C-06", ValueRules.Read(Field("Type"), 1.0).RuleId);
            Assert.Equal("C-06", ValueRules.Read(Field("Turn"), "Lft").RuleId);
        }

        [Fact]
        public void A_field_is_required_and_a_cell_holds_only_what_a_sheet_can()
        {
            Assert.Throws<ArgumentNullException>(() => ValueRules.Typed(null, "1"));
            Assert.Throws<ArgumentNullException>(() => ValueRules.Read(null, 1.0));
            Assert.Throws<ArgumentException>(() => ValueRules.Read(Field("Length"), 12));
        }
    }
}
