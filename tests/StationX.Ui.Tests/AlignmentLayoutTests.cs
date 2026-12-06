using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using mbi.stationx.ui;
using Xunit;

namespace StationX.Ui.Tests
{
    /// <summary>
    /// The layout the Alignment page reads and writes: STATIONX-DESIGN.md 4.2.2 and 4.2.3, design-stationx.md 2.3, the
    /// brief's words for the start, and "Alignment" wherever the owner reads a word.
    /// </summary>
    public class AlignmentLayoutTests
    {
        [Fact]
        public void The_elements_table_has_the_six_columns_of_the_design_in_order()
        {
            Assert.Equal(new[] { "No.", "Type", "Length", "Start radius", "End radius", "Turn" },
                         AlignmentLayout.ElementHeaders);
            Assert.Equal(AlignmentLayout.ElementHeaders, AlignmentLayout.ElementFields.Select(f => f.Name));
            Assert.Equal(AlignmentLayout.ElementHeaders, AlignmentLayout.ElementFields.Select(f => f.Label));
        }

        [Fact]
        public void The_settings_table_is_setting_value_and_unit()
        {
            Assert.Equal(new[] { "Setting", "Value", "Unit" }, AlignmentLayout.SettingsHeaders);
        }

        [Fact]
        public void The_start_is_four_settings_shown_with_the_words_of_the_brief()
        {
            IReadOnlyList<AlignmentField> start = AlignmentLayout.StartFields;

            Assert.Equal(new[] { "Alignment start station", "Alignment start E", "Alignment start N", "Alignment start azimuth" },
                         start.Select(f => f.Name));
            Assert.Equal(new[] { "Station at start", "Start E", "Start N", "Start azimuth" }, start.Select(f => f.Label));
            Assert.Equal(new[] { "m", "m", "m", "° clockwise from north" }, start.Select(f => f.Unit));
        }

        [Theory]
        [InlineData("No.", null, "0.######", true)]
        [InlineData("Length", "m", "0.000", true)]
        [InlineData("Start radius", "m", "0.000", false)]
        [InlineData("End radius", "m", "0.000", false)]
        [InlineData("Alignment start station", "m", "0.000", true)]
        [InlineData("Alignment start E", "m", "0.000", true)]
        [InlineData("Alignment start N", "m", "0.000", true)]
        [InlineData("Alignment start azimuth", "° clockwise from north", "0.000000", true)]
        public void Each_number_has_the_unit_format_and_blank_rule_of_the_design(string name, string unit, string format,
                                                                                bool required)
        {
            AlignmentField field = AlignmentLayout.Field(name);

            Assert.NotNull(field);
            Assert.True(field.IsNumber);
            Assert.Null(field.Choices);
            Assert.Equal(unit, field.Unit);
            Assert.Equal(format, field.Format);
            Assert.Equal(required, field.Required);
        }

        [Theory]
        [InlineData("Type", true, new[] { "Straight", "Arc", "Clothoid" })]
        [InlineData("Turn", false, new[] { "Left", "Right" })]
        public void Each_choice_has_the_choices_of_the_design(string name, bool required, string[] choices)
        {
            AlignmentField field = AlignmentLayout.Field(name);

            Assert.NotNull(field);
            Assert.False(field.IsNumber);
            Assert.Null(field.Unit);
            Assert.Null(field.Format);
            Assert.Equal(required, field.Required);
            Assert.Equal(choices, field.Choices);
        }

        [Fact]
        public void A_field_is_found_trimmed_and_ignoring_case()
        {
            Assert.Same(AlignmentLayout.Field("Length"), AlignmentLayout.Field("  length "));
            Assert.Same(AlignmentLayout.StartFields[1], AlignmentLayout.Field("ALIGNMENT START E"));
            Assert.Null(AlignmentLayout.Field("Notes"));
            Assert.Null(AlignmentLayout.Field("   "));
            Assert.Null(AlignmentLayout.Field(null));
        }

        [Fact]
        public void Every_word_the_owner_reads_says_alignment_and_never_road_axis_or_bridge()
        {
            var words = typeof(AlignmentLayout).GetFields(BindingFlags.Public | BindingFlags.Static)
                                               .Where(f => f.IsLiteral && f.FieldType == typeof(string))
                                               .Select(f => (string)f.GetRawConstantValue())
                                               .ToList();
            words.AddRange(AlignmentLayout.SettingsHeaders);
            foreach (AlignmentField field in AlignmentLayout.StartFields.Concat(AlignmentLayout.ElementFields))
            {
                words.Add(field.Name);
                words.Add(field.Label);
                words.Add(field.Unit ?? string.Empty);
                words.AddRange(field.Choices ?? new string[0]);
            }

            var forbidden = new[] { "road", "axis", "bridge" };
            var found = words.Where(w => forbidden.Any(f => w.IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0))
                             .ToList();

            Assert.True(words.Count > 20, "The layout's words were not all read: " + words.Count);
            Assert.True(found.Count == 0, "The data is \"Alignment\" in what the owner reads: " + string.Join(", ", found));
        }
    }
}
