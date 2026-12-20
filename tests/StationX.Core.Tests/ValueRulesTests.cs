using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using mbi.stationx.core;
using Xunit;

namespace StationX.Core.Tests
{
    /// <summary>
    /// ValueRules (design 4.2.3 and 4.4.4; design-stationx 2.5 and 5.3, C-01 to C-03 and C-06): what each kind of
    /// column takes, the issue each rule raises with its data and its fixes, and the readings of a number typed as
    /// text, whatever the thread's culture.
    /// </summary>
    public class ValueRulesTests
    {
        private static readonly SourceRef Cell = new SourceRef("StationX_Alignment", 2, "Length");
        private static readonly SourceRef TypeCell = new SourceRef("StationX_Alignment", 2, "Type");
        private static readonly List<OutputKey> Blocks =
            new List<OutputKey> { new OutputKey(OutputKind.RoadAxis, null) };

        private static readonly LayoutTable T1 = StationXLayout.Tables(1)[0];
        private static readonly LayoutTable T2 = StationXLayout.Tables(1)[1];

        private static readonly LayoutColumn Length =
            new LayoutColumn("Length", LayoutColumnType.Number, "m", true, null, null, true);
        private static readonly LayoutColumn Version =
            new LayoutColumn("Table layout version", LayoutColumnType.Integer, null, true, null, "0", true);
        private static readonly LayoutColumn Notes =
            new LayoutColumn("Notes", LayoutColumnType.Text, null, true, null, null, true);

        /// <summary>A Length column StationX does not read: required, and never checked.</summary>
        private static readonly LayoutColumn Ignored =
            new LayoutColumn("Length", LayoutColumnType.Number, "m", true, null, null, false);

        /// <summary>T2's Type: a required choice among Straight, Arc and Clothoid.</summary>
        private static LayoutColumn Type => T2.Column("Type");

        [Fact]
        public void A_number_is_fine_in_a_number_and_an_integer_column()
        {
            Assert.Null(ValueRules.Check(Length, 12.5, Cell, Blocks));
            Assert.Null(ValueRules.Check(Version, 2.0, Cell, Blocks));
        }

        [Theory]
        [InlineData("Arc")]
        [InlineData(12.5)]
        [InlineData(true)]
        public void A_text_column_takes_text_a_number_and_a_bool(object raw)
        {
            Assert.Null(ValueRules.Check(Notes, raw, Cell, Blocks));
        }

        [Theory]
        [InlineData("Arc")]
        [InlineData("arc")]
        [InlineData("  ARC ")]
        public void A_choice_is_matched_trimmed_and_ignoring_case(string text)
        {
            Assert.Null(ValueRules.Check(Type, text, TypeCell, Blocks));
        }

        [Theory]
        [InlineData(-2146826265)]              // an error value, which would be C-03
        [InlineData(null)]                     // a required column's blank, which would be C-02
        [InlineData("abc")]                    // text for a number, which would be C-01
        [InlineData(12.5)]
        [InlineData(true)]
        public void A_column_stationx_does_not_read_is_never_checked(object raw)
        {
            Assert.Null(ValueRules.Check(Ignored, raw, Cell, Blocks));
            // T1's Unit is the layout's own column that is not read.
            Assert.Null(ValueRules.Check(T1.Column("Unit"), raw, Cell, Blocks));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]                    // C-03 comes before the rule for a blank, which lets a blank pass
        public void An_excel_error_value_is_C_03_whatever_the_column(bool required)
        {
            foreach (LayoutColumn column in EveryKind(required))
            {
                SourceRef cell = CellOf(column);
                Issue issue = Raised(ValueRules.Check(column, -2146826265, cell, Blocks), "C-03", cell);

                Assert.Equal("-2146826265", issue.Data["code"]);
                Assert.Single(issue.Data);
                OnlyGoTo(issue);
            }
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void A_blank_in_a_required_column_is_C_02_whatever_its_kind(string raw)
        {
            foreach (LayoutColumn column in EveryKind(true))
            {
                SourceRef cell = CellOf(column);
                Issue issue = Raised(ValueRules.Check(column, raw, cell, Blocks), "C-02", cell);

                Assert.Empty(issue.Data);
                OnlyGoTo(issue);
            }
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void A_blank_in_a_column_that_is_not_required_is_no_issue(string raw)
        {
            foreach (LayoutColumn column in EveryKind(false))
                Assert.Null(ValueRules.Check(column, raw, CellOf(column), Blocks));
            // T2's Start radius is the layout's own: a blank there means an infinite radius.
            Assert.Null(ValueRules.Check(T2.Column("Start radius"), raw, Cell, Blocks));
        }

        [Theory]
        [InlineData("12,5", 12.5)]             // a comma for the decimal sign
        [InlineData("12.5", 12.5)]             // a point for the decimal sign
        [InlineData(" 125 ", 125.0)]           // trimmed; both readings give one number
        [InlineData("-0,25", -0.25)]           // negative
        [InlineData("1,234.5", 1234.5)]        // a point decimal with commas for thousands
        [InlineData("1.234,5", 1234.5)]        // a comma decimal with points for thousands
        [InlineData("+12,5", 12.5)]            // a leading plus sign, in each pattern
        [InlineData("+12.5", 12.5)]
        [InlineData("0,1", 0.1)]               // not exact in binary: the fix writes it with G17
        public void Text_with_one_reading_is_C_01_and_its_fix_offers_that_number(string text, double value)
        {
            foreach (LayoutColumn column in new[] { Length, Version })
            {
                Issue issue = Raised(ValueRules.Check(column, text, Cell, Blocks), "C-01", Cell);

                // The text is the issue's data as the cell held it, not trimmed.
                Assert.Equal(new KeyValuePair<string, string>("text", text), Assert.Single(issue.Data));
                Offers(issue, Cell, value, value.ToString("G17", CultureInfo.InvariantCulture));
            }
        }

        [Theory]
        [InlineData("1,234")]                  // 1234 or 1.234: two readings
        [InlineData("1.234")]                  // 1234 or 1.234: two readings
        [InlineData("12,5,6")]
        [InlineData("abc")]
        [InlineData("1e3")]                    // no exponent
        [InlineData(".5")]                     // a digit comes before the decimal sign
        [InlineData("12 5")]                   // a space is not a thousands sign
        [InlineData("١٢٫٥")]                   // Arabic-Indic digits with their decimal sign
        [InlineData("١٢٥")]                    // digits that \d would match and double.Parse refuses
        [InlineData("12.")]                    // a digit comes after the decimal sign
        [InlineData("12,")]
        [InlineData("1234,567.5")]             // a lead group of four before a thousands sign
        [InlineData("1.23,5")]                 // a thousands group of two
        public void Text_with_no_reading_or_two_is_C_01_and_only_goes_to_the_cell(string text)
        {
            foreach (LayoutColumn column in new[] { Length, Version })
            {
                Issue issue = Raised(ValueRules.Check(column, text, Cell, Blocks), "C-01", Cell);

                Assert.Equal(new KeyValuePair<string, string>("text", text), Assert.Single(issue.Data));
                OnlyGoTo(issue);
            }
        }

        [Theory]
        [InlineData(true, "TRUE")]
        [InlineData(false, "FALSE")]
        public void A_bool_where_a_number_is_expected_is_C_01_with_no_reading(bool raw, string text)
        {
            Issue issue = Raised(ValueRules.Check(Length, raw, Cell, Blocks), "C-01", Cell);

            Assert.Equal(new KeyValuePair<string, string>("text", text), Assert.Single(issue.Data));
            OnlyGoTo(issue);
        }

        [Fact]
        public void A_number_too_large_for_a_double_is_no_reading()
        {
            // net48 throws OverflowException for it and net8.0 returns an infinity: neither is a reading.
            string huge = "1" + new string('0', 400);

            foreach (LayoutColumn column in new[] { Length, Version })
            {
                Issue issue = Raised(ValueRules.Check(column, huge, Cell, Blocks), "C-01", Cell);

                Assert.Equal(new KeyValuePair<string, string>("text", huge), Assert.Single(issue.Data));
                OnlyGoTo(issue);
            }
        }

        [Theory]
        [InlineData("en-US")]
        [InlineData("de-DE")]
        [InlineData("ar-EG")]
        public void A_number_typed_as_text_is_read_the_same_way_under_every_culture(string culture)
        {
            CultureInfo before = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo(culture);

                Issue comma = Raised(ValueRules.Check(Length, "12,5", Cell, Blocks), "C-01", Cell);
                Offers(comma, Cell, 12.5, "12.5");
                Issue point = Raised(ValueRules.Check(Length, "12.5", Cell, Blocks), "C-01", Cell);
                Offers(point, Cell, 12.5, "12.5");
                // Under de-DE the thread's culture would read 1,234 as one number, 1234.
                OnlyGoTo(Raised(ValueRules.Check(Length, "1,234", Cell, Blocks), "C-01", Cell));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = before;
            }
        }

        [Theory]
        [InlineData("Straigt", "Straight")]    // one letter inserted
        [InlineData("ARK", "Arc")]             // one letter substituted, whatever the case
        [InlineData("Clothoids", "Clothoid")]  // one letter deleted
        [InlineData("Ab", null)]               // two letters from Arc: too far
        [InlineData("Curve", null)]            // no choice is one letter away
        [InlineData("Str", null)]              // too far from Straight
        public void A_choice_stationx_does_not_recognise_is_C_06(string text, string offered)
        {
            Issue issue = Raised(ValueRules.Check(Type, text, TypeCell, Blocks), "C-06", TypeCell);

            Assert.Equal(text, issue.Data["text"]);
            Assert.Equal("Straight, Arc, Clothoid", issue.Data["choices"]);
            Assert.Equal(new[] { "choices", "text" }, issue.Data.Keys.OrderBy(key => key));
            if (offered == null)
                OnlyGoTo(issue);
            else
                Offers(issue, TypeCell, offered, offered);
        }

        [Fact]
        public void A_choice_is_compared_trimmed_and_the_fix_spells_it_as_the_layout_does()
        {
            Issue issue = Raised(ValueRules.Check(Type, "  straigt ", TypeCell, Blocks), "C-06", TypeCell);

            Assert.Equal("straigt", issue.Data["text"]);
            Offers(issue, TypeCell, "Straight", "Straight");
        }

        [Theory]
        [InlineData(3.0, "3")]                 // a number can never match a choice
        [InlineData(0.5, "0.5")]
        [InlineData(true, "TRUE")]             // spelled as C-01 spells it
        public void A_number_or_a_bool_in_a_choice_column_is_C_06(object raw, string text)
        {
            Issue issue = Raised(ValueRules.Check(Type, raw, TypeCell, Blocks), "C-06", TypeCell);

            Assert.Equal(text, issue.Data["text"]);
            Assert.Equal("Straight, Arc, Clothoid", issue.Data["choices"]);
            OnlyGoTo(issue);
        }

        [Theory]
        [InlineData("de-DE")]
        [InlineData("ar-EG")]
        public void A_number_in_a_choice_column_is_written_in_the_invariant_culture(string culture)
        {
            CultureInfo before = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo(culture);

                Issue issue = Raised(ValueRules.Check(Type, 0.5, TypeCell, Blocks), "C-06", TypeCell);

                Assert.Equal("0.5", issue.Data["text"]);
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = before;
            }
        }

        [Fact]
        public void Two_choices_one_letter_away_offer_no_fix()
        {
            var column = new LayoutColumn("Turn", LayoutColumnType.Choice, null, true, new[] { "Left", "Lift" }, null,
                                          true);

            Issue issue = Raised(ValueRules.Check(column, "Loft", Cell, Blocks), "C-06", Cell);

            // Loft is one letter from Left and from Lift, so only the user knows which was meant.
            Assert.Equal("Loft", issue.Data["text"]);
            Assert.Equal("Left, Lift", issue.Data["choices"]);
            OnlyGoTo(issue);
        }

        [Fact]
        public void The_turn_column_is_checked_through_its_own_choices()
        {
            LayoutColumn turn = T2.Column("Turn");

            // It is not required, so a blank is fine.
            Assert.Null(ValueRules.Check(turn, null, Cell, Blocks));
            Issue issue = Raised(ValueRules.Check(turn, "Riht", Cell, Blocks), "C-06", Cell);

            Assert.Equal("Riht", issue.Data["text"]);
            Assert.Equal("Left, Right", issue.Data["choices"]);
            Offers(issue, Cell, "Right", "Right");
            // Two letters swapped are two steps, not one.
            OnlyGoTo(Raised(ValueRules.Check(turn, "Rigth", Cell, Blocks), "C-06", Cell));
        }

        [Fact]
        public void A_setting_that_takes_a_number_checks_its_value_cell_like_a_number_column()
        {
            LayoutSetting startE = Setting("Alignment start E");

            Issue text = Raised(ValueRules.Check(startE, "12,5", Cell, Blocks), "C-01", Cell);
            Offers(text, Cell, 12.5, "12.5");
            Issue blank = Raised(ValueRules.Check(startE, null, Cell, Blocks), "C-02", Cell);

            Assert.Empty(blank.Data);
            OnlyGoTo(blank);
        }

        [Fact]
        public void A_setting_that_takes_text_and_is_not_required_takes_a_blank()
        {
            LayoutSetting projectName = Setting("Project name");

            Assert.Null(ValueRules.Check(projectName, null, Cell, Blocks));
            Assert.Null(ValueRules.Check(projectName, "12,5", Cell, Blocks));
        }

        [Fact]
        public void A_setting_that_takes_an_integer_shares_the_number_rules()
        {
            LayoutSetting version = Setting("Table layout version");

            Assert.Null(ValueRules.Check(version, 2.0, Cell, Blocks));
            // Whether an integer has a fraction is the reader's rule, not this one's.
            Issue issue = Raised(ValueRules.Check(version, "2,5", Cell, Blocks), "C-01", Cell);

            Offers(issue, Cell, 2.5, "2.5");
        }

        [Fact]
        public void A_null_column_or_setting_is_refused()
        {
            Assert.Throws<ArgumentNullException>(() => ValueRules.Check((LayoutColumn)null, 12.5, Cell, Blocks));
            Assert.Throws<ArgumentNullException>(() => ValueRules.Check((LayoutSetting)null, 12.5, Cell, Blocks));
        }

        [Fact]
        public void A_cell_in_row_0_is_one_cell()
        {
            var cell = new SourceRef("StationX_Alignment", 0, "Length");

            Assert.Null(ValueRules.Check(Length, 12.5, cell, Blocks));
            Assert.Null(ValueRules.Check(Setting("Alignment start E"), 12.5, cell, Blocks));
        }

        [Theory]
        [InlineData("T", 2, null)]             // no column
        [InlineData("T", 2, "")]
        [InlineData("T", -1, "Length")]        // a row below 0
        [InlineData(null, 2, "Length")]        // no table
        [InlineData("", 2, "Length")]
        public void A_reference_that_is_not_one_cell_is_refused(string table, int row, string column)
        {
            var cell = new SourceRef(table, row, column);

            // 12.5 is a fine value, so the reference itself is refused, before any rule runs.
            ArgumentException byColumn = Assert.Throws<ArgumentException>(
                () => ValueRules.Check(Length, 12.5, cell, Blocks));
            ArgumentException bySetting = Assert.Throws<ArgumentException>(
                () => ValueRules.Check(Setting("Alignment start E"), 12.5, cell, Blocks));

            Assert.Equal("cell", byColumn.ParamName);
            Assert.Equal("cell", bySetting.ParamName);
        }

        [Fact]
        public void No_cell_at_all_is_refused()
        {
            ArgumentException error = Assert.Throws<ArgumentException>(
                () => ValueRules.Check(Length, 12.5, SourceRef.None, Blocks));

            Assert.Equal("cell", error.ParamName);
        }

        [Fact]
        public void A_by_setting_column_is_refused()
        {
            // T1's Value column: each of its cells is checked through its setting's overload.
            ArgumentException error = Assert.Throws<ArgumentException>(
                () => ValueRules.Check(T1.Column("Value"), 12.5, Cell, Blocks));

            Assert.Equal("column", error.ParamName);
        }

        [Fact]
        public void A_fix_that_writes_a_number_clears_its_issue()
        {
            Issue issue = Raised(ValueRules.Check(Length, "12,5", Cell, Blocks), "C-01", Cell);
            // SetCells is the first of the two fixes.
            object written = Assert.Single(issue.Fixes[0].Changes).Value;

            Assert.Equal(12.5, Assert.IsType<double>(written));
            Assert.Null(ValueRules.Check(Length, written, Cell, Blocks));
        }

        [Fact]
        public void A_fix_that_writes_a_choice_clears_its_issue()
        {
            Issue issue = Raised(ValueRules.Check(Type, "Straigt", TypeCell, Blocks), "C-06", TypeCell);
            // SetCells is the first of the two fixes.
            object written = Assert.Single(issue.Fixes[0].Changes).Value;

            Assert.Equal("Straight", written);
            Assert.Null(ValueRules.Check(Type, written, TypeCell, Blocks));
        }

        [Fact]
        public void No_blocks_given_blocks_nothing_and_the_list_is_copied()
        {
            Issue noBlocks = ValueRules.Check(Length, "abc", Cell, null);
            var blocks = new List<OutputKey> { new OutputKey(OutputKind.RoadAxis, null) };
            Issue copied = ValueRules.Check(Length, "abc", Cell, blocks);

            blocks.Clear();
            Assert.Equal("C-01", noBlocks.RuleId);
            Assert.Empty(noBlocks.Blocks);
            Assert.Equal(new[] { new OutputKey(OutputKind.RoadAxis, null) }, copied.Blocks);
        }

        /// <summary>
        /// The rule's one issue about the cell: an Error, with that cell only, blocking exactly what the row feeds.
        /// </summary>
        private static Issue Raised(Issue issue, string ruleId, SourceRef cell)
        {
            Assert.NotNull(issue);

            Assert.Equal(ruleId, issue.RuleId);
            Assert.Equal(IssueSeverity.Error, issue.Severity);
            Assert.Equal(new[] { cell }, issue.Cells);
            Assert.Equal(Blocks, issue.Blocks);
            return issue;
        }

        /// <summary>GoToCell is the only fix, and it writes nothing.</summary>
        private static void OnlyGoTo(Issue issue)
        {
            FixSuggestion fix = Assert.Single(issue.Fixes);

            Assert.Equal(SuggestionKind.GoToCell, fix.Kind);
            Assert.Empty(fix.Changes);
            Assert.Empty(fix.Data);
        }

        /// <summary>
        /// The issue offers two fixes: SetCells, whose one change writes a value to the cell and whose data holds what
        /// it writes, and GoToCell second.
        /// </summary>
        private static void Offers(Issue issue, SourceRef cell, object value, string written)
        {
            Assert.Collection(issue.Fixes,
                set =>
                {
                    Assert.Equal(SuggestionKind.SetCells, set.Kind);
                    CellChange change = Assert.Single(set.Changes);
                    Assert.Equal(cell, change.Cell);
                    Assert.Equal(value, change.Value);
                    Assert.Equal("value", Assert.Single(set.Data).Key);
                    Assert.Equal(written, Assert.Single(set.Data).Value);
                },
                goTo => Assert.Equal(SuggestionKind.GoToCell, goTo.Kind));
        }

        /// <summary>
        /// A Number, a Text and a Choice column of one requirement: T2's Type when a value is required, and its Turn
        /// when it is not. For the rules that apply to every kind.
        /// </summary>
        private static LayoutColumn[] EveryKind(bool required)
        {
            return new[]
            {
                new LayoutColumn("Length", LayoutColumnType.Number, "m", required, null, null, true),
                new LayoutColumn("Notes", LayoutColumnType.Text, null, required, null, null, true),
                required ? T2.Column("Type") : T2.Column("Turn"),
            };
        }

        /// <summary>The cell of a column: the Type cell for T2's Type, and the Length cell for the rest.</summary>
        private static SourceRef CellOf(LayoutColumn column)
        {
            return column == T2.Column("Type") ? TypeCell : Cell;
        }

        /// <summary>T1's setting of that name.</summary>
        private static LayoutSetting Setting(string name)
        {
            return Assert.Single(T1.Settings, setting => setting.Name == name);
        }
    }
}
