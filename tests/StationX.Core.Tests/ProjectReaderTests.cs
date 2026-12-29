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
    /// Reading T1, the project's table, into the model (design 4.2.6, 4.4.4; #126): rules T-03, T-04, G-01, H-01 and
    /// C-01 to C-03 with their fixes, and the values read. Names, order and defaults come from the layout and are
    /// never typed again, except in a row that names a setting for its case. A case starts from a complete T1, with a
    /// value for each setting, and changes one thing. Each checks the whole issue: its rule, severity, cells, blocks,
    /// data and each fix's kind, changes and data; that it is the only one; and the value read.
    /// </summary>
    public class ProjectReaderTests
    {
        /// <summary>An Excel error value, #REF!, as <c>Value2</c> gives it.</summary>
        private const int Ref = -2146826265;

        /// <summary>The tolerance a complete T1 gives, so that a value read is told from the default used.</summary>
        private const double Given = 0.05;

        /// <summary>
        /// What a complete T1 gives the start, in the layout's order: the station, E, N and the azimuth.
        /// </summary>
        private static readonly double[] StartValues = { 250.0, 332510.25, 4125876.5, 45.5 };

        /// <summary>What a complete T1 gives the texts, in the layout's order.</summary>
        private static readonly string[] TextValues = { "Bridge 1", "UTM 38N", "Axis A" };

        private static readonly LayoutTable T1 = StationXLayout.Tables(StationXLayout.CurrentVersion)
            .Single(table => table.Name == StationXLayout.ProjectTable);

        /// <summary>T1's settings, in the layout's order.</summary>
        private static readonly List<LayoutSetting> Settings = T1.Settings.ToList();

        /// <summary>T1's headers in the layout's order.</summary>
        private static readonly string[] Headers = T1.Columns.Select(column => column.Header).ToArray();

        /// <summary>The header that names a setting: the layout's key.</summary>
        private static readonly string SettingHeader = T1.Key[0];

        /// <summary>The header of the column whose cells take their type from their setting.</summary>
        private static readonly string ValueHeader =
            T1.Columns.Single(column => column.Type == LayoutColumnType.BySetting).Header;

        /// <summary>Where the layout puts the Setting column among its columns.</summary>
        private static readonly int SettingAt = Array.IndexOf(Headers, SettingHeader);

        /// <summary>
        /// The settings whose numbers make the road axis's start, in the layout's order: T1's numbers that must have
        /// a value.
        /// </summary>
        private static readonly LayoutSetting[] Start =
            Settings.Where(setting => setting.Type == LayoutColumnType.Number && setting.Required).ToArray();

        /// <summary>The setting whose number is the matching tolerance: T1's number with a default.</summary>
        private static readonly LayoutSetting Tolerance =
            Settings.Single(setting => setting.Type == LayoutColumnType.Number && setting.DefaultValue.HasValue);

        /// <summary>The setting that holds the table layout version: T1's integer.</summary>
        private static readonly LayoutSetting Version =
            Settings.Single(setting => setting.Type == LayoutColumnType.Integer);

        /// <summary>
        /// The settings whose values are texts, in the layout's order: the project's name, its coordinate system and
        /// the alignment's name.
        /// </summary>
        private static readonly LayoutSetting[] Texts =
            Settings.Where(setting => setting.Type == LayoutColumnType.Text).ToArray();

        /// <summary>What T1 and a setting of the start feed: an Error blocks the road axis.</summary>
        private static readonly OutputKey[] RoadAxis = { new OutputKey(OutputKind.RoadAxis, null) };

        /// <summary>What the table layout version feeds: an Error blocks editing, then calculation.</summary>
        private static readonly OutputKey[] EditingAndCalculation =
            { new OutputKey(OutputKind.Editing, null), new OutputKey(OutputKind.Calculation, null) };

        /// <summary>What any other setting feeds: an Error blocks nothing.</summary>
        private static readonly OutputKey[] Nothing = new OutputKey[0];

        /// <summary>The fix that only goes to a cell: it writes nothing and carries no data.</summary>
        private static readonly (SuggestionKind Kind, object Writes, string[] Data) GoTo =
            (SuggestionKind.GoToCell, null, null);

        [Fact]
        public void A_complete_table_is_read_with_no_issue()
        {
            ReadOutcome outcome = Read(Sheet(Complete()));

            Assert.Empty(outcome.Issues);
            AssertEverything(outcome, Settings.IndexOf(Start[0]));
        }

        [Fact]
        public void Rows_in_reverse_order_with_names_in_another_case_and_spaces_at_both_ends_are_read_the_same()
        {
            object[][] rows = Enumerable.Reverse(Settings)
                                         .Select(setting => Named(Pad(setting.Name.ToUpperInvariant()), ValueOf(setting)))
                                         .ToArray();

            ReadOutcome outcome = Read(Sheet(rows));

            Assert.Empty(outcome.Issues);
            // The station's row is now the mirror of its place in the layout.
            AssertEverything(outcome, rows.Length - 1 - Settings.IndexOf(Start[0]));
        }

        [Fact]
        public void Reordered_columns_with_a_notes_column_first_give_the_same_values_and_only_T04_for_the_notes()
        {
            string[] sheet = new[] { "Notes" }.Concat(Enumerable.Reverse(Headers)).ToArray();

            ReadOutcome outcome = Read(Sheet(T1.Name, sheet, Complete()));

            AssertIssue(Assert.Single(outcome.Issues), "T-04", IssueSeverity.Info,
                        new[] { new SourceRef(T1.Name, -1, "Notes") }, Nothing,
                        new[] { "table", T1.Name, "column", "Notes" });
            AssertEverything(outcome, Settings.IndexOf(Start[0]));
        }

        [Fact]
        public void A_missing_table_is_only_T01_and_nothing_is_read()
        {
            ReadOutcome outcome = Read();

            Only(outcome, "T-01", IssueSeverity.Error, Whole(), RoadAxis, new[] { "table", T1.Name }, Restore(T1.Name));
            AssertNothingRead(outcome);
        }

        public static IEnumerable<object[]> ReadHeaders =>
            new[] { SettingHeader, ValueHeader }.Select(header => new object[] { header });

        [Theory]
        [MemberData(nameof(ReadHeaders))]
        public void A_table_without_its_setting_or_its_value_column_is_only_T02_and_nothing_is_read(string header)
        {
            string[] sheet = Headers.Where(one => one != header).ToArray();

            ReadOutcome outcome = Read(Sheet(T1.Name, sheet, Complete()));

            Only(outcome, "T-02", IssueSeverity.Error, Whole(), RoadAxis, new[] { "table", T1.Name, "column", header },
                 Add(T1.Name, header));
            AssertNothingRead(outcome);
        }

        public static IEnumerable<object[]> SkippedRows =>
            new[]
            {
                new object[] { new object[] { null, null, null } },
                new object[] { new object[] { " ", "\t", "   " } },
                new object[] { new object[] { null, null, Ref } },        // only the Unit cell, an error value
            };

        [Theory]
        [MemberData(nameof(SkippedRows))]
        public void A_row_with_neither_a_setting_nor_a_value_is_skipped_whatever_else_it_holds(object[] spare)
        {
            ReadOutcome outcome = Read(Sheet(With(Complete(), 4, spare)));

            Assert.Empty(outcome.Issues);
            AssertEverything(outcome, Settings.IndexOf(Start[0]) + 1);
        }

        [Fact]
        public void A_blank_name_beside_a_value_is_C02_on_the_setting_cell_and_blocks_nothing()
        {
            ReadOutcome outcome = Read(Sheet(Plus(Complete(), Named(null, 5.0))));

            Only(outcome, "C-02", IssueSeverity.Error, new[] { Cell(Settings.Count, SettingHeader) }, Nothing,
                 new string[0], GoTo);
            AssertEverything(outcome, Settings.IndexOf(Start[0]));
        }

        [Fact]
        public void An_error_value_as_the_name_is_C03_on_the_setting_cell()
        {
            ReadOutcome outcome = Read(Sheet(Plus(Complete(), Named(Ref, null))));

            Only(outcome, "C-03", IssueSeverity.Error, new[] { Cell(Settings.Count, SettingHeader) }, Nothing,
                 new[] { "code", "-2146826265" }, GoTo);
            AssertEverything(outcome, Settings.IndexOf(Start[0]));
        }

        [Fact]
        public void An_unknown_setting_is_T04_and_its_value_is_not_read()
        {
            // The value is an error value, which would be C-03 if it were read.
            ReadOutcome outcome = Read(Sheet(Plus(Complete(), Named("Notes", Ref))));

            Only(outcome, "T-04", IssueSeverity.Info, new[] { Cell(Settings.Count, SettingHeader) }, Nothing,
                 new[] { "table", T1.Name, "setting", "Notes" });
            AssertEverything(outcome, Settings.IndexOf(Start[0]));
        }

        [Theory]
        [InlineData(42.0, "42")]
        [InlineData(12.5, "12.5")]
        public void A_number_as_the_name_is_T04_with_the_number_as_text(double number, string text)
        {
            ReadOutcome outcome = Read(Sheet(Plus(Complete(), Named(number, null))));

            Only(outcome, "T-04", IssueSeverity.Info, new[] { Cell(Settings.Count, SettingHeader) }, Nothing,
                 new[] { "table", T1.Name, "setting", text });
            AssertEverything(outcome, Settings.IndexOf(Start[0]));
        }

        public static IEnumerable<object[]> EverySetting => Settings.Select(setting => new object[] { setting.Name });

        [Theory]
        [MemberData(nameof(EverySetting))]
        public void A_setting_on_two_rows_is_T03_only_and_none_of_its_values_is_read(string name)
        {
            LayoutSetting setting = Setting(name);
            int at = Settings.IndexOf(setting);
            // The second row is put first in the sheet: the cells follow the sheet's order, not the layout's.
            ReadOutcome outcome = Read(Sheet(With(Complete(), 0, Row(setting, 999.0))));

            AssertIssue(Assert.Single(outcome.Issues), "T-03", IssueSeverity.Error,
                        new[] { Cell(0, SettingHeader), Cell(at + 1, SettingHeader) }, BlocksOf(setting),
                        new[] { "setting", setting.Name }, GoTo);
            AssertUnread(outcome, setting, Settings.IndexOf(Start[0]) + 1);
        }

        [Fact]
        public void A_setting_on_three_rows_is_T03_with_its_cells_in_the_sheets_order()
        {
            // One row before the layout's own and one after it.
            object[][] rows = Plus(With(Complete(), 0, Row(Version, 2.0)), Row(Version, 3.0));
            int at = Settings.IndexOf(Version);

            ReadOutcome outcome = Read(Sheet(rows));

            AssertIssue(Assert.Single(outcome.Issues), "T-03", IssueSeverity.Error,
                        new[] { Cell(0, SettingHeader), Cell(at + 1, SettingHeader),
                                Cell(Settings.Count + 1, SettingHeader) },
                        EditingAndCalculation, new[] { "setting", Version.Name }, GoTo);
            AssertUnread(outcome, Version, Settings.IndexOf(Start[0]) + 1);
        }

        [Fact]
        public void A_tolerance_with_no_row_is_G01_about_the_table_and_the_default_is_used()
        {
            double used = Tolerance.DefaultValue.Value;
            ReadOutcome outcome = Read(Sheet(Without(Tolerance)));

            Only(outcome, "G-01", IssueSeverity.Warning, Whole(), Nothing, new[] { "used", Number(used) }, GoTo);
            Assert.Equal(used, outcome.Input.Settings.MatchingTolerance);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void A_blank_tolerance_is_G01_on_its_cell_whose_fix_writes_the_default(string raw)
        {
            double used = Tolerance.DefaultValue.Value;
            ReadOutcome outcome = Read(Sheet(Changed(Tolerance, raw)));

            Only(outcome, "G-01", IssueSeverity.Warning, ValueCell(Tolerance), Nothing, new[] { "used", Number(used) },
                 Set(used, Number(used)));
            Assert.Equal(used, outcome.Input.Settings.MatchingTolerance);
        }

        [Theory]
        [InlineData(0.0)]
        [InlineData(-0.01)]
        [InlineData(1.0000001)]
        public void A_tolerance_outside_its_limits_is_G01_that_also_says_the_number(double number)
        {
            double used = Tolerance.DefaultValue.Value;
            ReadOutcome outcome = Read(Sheet(Changed(Tolerance, number)));

            Only(outcome, "G-01", IssueSeverity.Warning, ValueCell(Tolerance), Nothing,
                 new[] { "value", Number(number), "used", Number(used) }, Set(used, Number(used)));
            Assert.Equal(used, outcome.Input.Settings.MatchingTolerance);
        }

        [Theory]
        [InlineData(1.0)]
        [InlineData(double.Epsilon)]
        public void A_tolerance_at_its_limits_is_read_with_no_issue(double number)
        {
            ReadOutcome outcome = Read(Sheet(Changed(Tolerance, number)));

            Assert.Empty(outcome.Issues);
            Assert.Equal(number, outcome.Input.Settings.MatchingTolerance);
        }

        [Fact]
        public void A_tolerance_typed_as_text_is_only_C01_and_the_default_is_used()
        {
            double used = Tolerance.DefaultValue.Value;
            ReadOutcome outcome = Read(Sheet(Changed(Tolerance, "0,05")));

            Only(outcome, "C-01", IssueSeverity.Error, ValueCell(Tolerance), Nothing, new[] { "text", "0,05" },
                 Set(0.05, Number(0.05)), GoTo);
            Assert.Equal(used, outcome.Input.Settings.MatchingTolerance);
        }

        [Fact]
        public void A_tolerance_that_is_an_error_value_is_only_C03_and_the_default_is_used()
        {
            double used = Tolerance.DefaultValue.Value;
            ReadOutcome outcome = Read(Sheet(Changed(Tolerance, Ref)));

            Only(outcome, "C-03", IssueSeverity.Error, ValueCell(Tolerance), Nothing, new[] { "code", "-2146826265" },
                 GoTo);
            Assert.Equal(used, outcome.Input.Settings.MatchingTolerance);
        }

        public static IEnumerable<object[]> BadTolerances =>
            new object[] { null, "", 0.0, -0.01, 1.0000001 }.Select(raw => new object[] { raw });

        [Theory]
        [MemberData(nameof(BadTolerances))]
        public void The_G01_fix_clears_its_issue(object raw)
        {
            int at = Settings.IndexOf(Tolerance);
            object[][] rows = Changed(Tolerance, raw);
            Issue issue = Assert.Single(Read(Sheet(rows)).Issues);

            Assert.Equal("G-01", issue.RuleId);
            rows[at] = Row(Tolerance, Assert.Single(Assert.Single(issue.Fixes).Changes).Value);

            ReadOutcome after = Read(Sheet(rows));
            Assert.Empty(after.Issues);
            Assert.Equal(Tolerance.DefaultValue.Value, after.Input.Settings.MatchingTolerance);
        }

        public static IEnumerable<object[]> StartSettings => Start.Select(setting => new object[] { setting.Name });

        [Theory]
        [MemberData(nameof(StartSettings))]
        public void A_start_setting_with_no_row_is_H01_about_the_table(string name)
        {
            LayoutSetting setting = Setting(name);
            ReadOutcome outcome = Read(Sheet(Without(setting)));

            Only(outcome, "H-01", IssueSeverity.Error, Whole(), RoadAxis, new[] { "setting", setting.Name }, GoTo);
            Assert.Null(outcome.Input.RoadStart);
            AssertSettings(outcome);
        }

        [Theory]
        [MemberData(nameof(StartSettings))]
        public void A_start_setting_with_a_blank_value_is_H01_on_its_cell_only(string name)
        {
            LayoutSetting setting = Setting(name);
            foreach (object blank in new object[] { null, "  " })
            {
                ReadOutcome outcome = Read(Sheet(Changed(setting, blank)));

                // H-01, and never C-02 too: it is the only issue.
                Only(outcome, "H-01", IssueSeverity.Error, ValueCell(setting), RoadAxis,
                     new[] { "setting", setting.Name }, GoTo);
                Assert.Null(outcome.Input.RoadStart);
                AssertSettings(outcome);
            }
        }

        [Fact]
        public void Four_blank_start_values_give_four_H01_in_the_layouts_order()
        {
            object[][] rows = Complete();
            foreach (LayoutSetting setting in Start)
                rows[Settings.IndexOf(setting)] = Row(setting, null);

            ReadOutcome outcome = Read(Sheet(rows));

            Assert.Equal(Start.Length, outcome.Issues.Count);
            for (int i = 0; i < Start.Length; i++)
                AssertIssue(outcome.Issues[i], "H-01", IssueSeverity.Error, ValueCell(Start[i]), RoadAxis,
                            new[] { "setting", Start[i].Name }, GoTo);
            Assert.Null(outcome.Input.RoadStart);
            AssertSettings(outcome);
        }

        [Theory]
        [MemberData(nameof(StartSettings))]
        public void A_start_value_typed_as_text_is_C01_that_blocks_the_road_axis(string name)
        {
            LayoutSetting setting = Setting(name);
            ReadOutcome outcome = Read(Sheet(Changed(setting, "12,5")));

            Only(outcome, "C-01", IssueSeverity.Error, ValueCell(setting), RoadAxis, new[] { "text", "12,5" },
                 Set(12.5, "12.5"), GoTo);
            Assert.Null(outcome.Input.RoadStart);
            AssertSettings(outcome);
        }

        [Theory]
        [MemberData(nameof(StartSettings))]
        public void A_start_value_that_is_an_error_value_is_C03_that_blocks_the_road_axis(string name)
        {
            LayoutSetting setting = Setting(name);
            ReadOutcome outcome = Read(Sheet(Changed(setting, Ref)));

            Only(outcome, "C-03", IssueSeverity.Error, ValueCell(setting), RoadAxis, new[] { "code", "-2146826265" },
                 GoTo);
            Assert.Null(outcome.Input.RoadStart);
            AssertSettings(outcome);
        }

        [Theory]
        [InlineData(-30.0)]
        [InlineData(0.0)]
        [InlineData(360.0)]
        [InlineData(725.5)]
        [InlineData(1E308)]          // times pi it is past the largest double
        public void Any_finite_azimuth_is_read(double azimuth)
        {
            ReadOutcome outcome = Read(Sheet(Changed(Start[3], azimuth)));

            Assert.Empty(outcome.Issues);
            Assert.Equal(TableFrame.Default.HeadingFromAzimuth(azimuth), outcome.Input.RoadStart.Heading);
            AssertSettings(outcome);
        }

        public static IEnumerable<object[]> TextSettings => Texts.Select(setting => new object[] { setting.Name });

        [Theory]
        [MemberData(nameof(TextSettings))]
        public void A_text_setting_that_is_blank_or_has_no_row_gives_null_and_no_issue(string name)
        {
            LayoutSetting setting = Setting(name);
            ReadOutcome[] outcomes =
            {
                Read(Sheet(Changed(setting, null))), Read(Sheet(Changed(setting, ""))),
                Read(Sheet(Changed(setting, "   "))), Read(Sheet(Without(setting))),
            };

            Assert.All(outcomes, outcome => Assert.Empty(outcome.Issues));
            Assert.All(outcomes, outcome => AssertText(outcome, setting, null));
        }

        [Theory]
        [MemberData(nameof(TextSettings))]
        public void A_text_setting_is_read_trimmed_and_a_number_or_a_bool_as_text(string name)
        {
            LayoutSetting setting = Setting(name);
            ReadOutcome spaced = Read(Sheet(Changed(setting, Pad("Bridge"))));
            ReadOutcome number = Read(Sheet(Changed(setting, 12.5)));
            ReadOutcome flag = Read(Sheet(Changed(setting, true)));
            ReadOutcome[] outcomes = { spaced, number, flag };

            Assert.All(outcomes, outcome => Assert.Empty(outcome.Issues));
            AssertText(spaced, setting, "Bridge");
            AssertText(number, setting, "12.5");
            AssertText(flag, setting, "TRUE");
        }

        [Theory]
        [MemberData(nameof(TextSettings))]
        public void A_text_setting_that_is_an_error_value_is_C03_that_blocks_nothing_and_gives_null(string name)
        {
            LayoutSetting setting = Setting(name);
            ReadOutcome outcome = Read(Sheet(Changed(setting, Ref)));

            Only(outcome, "C-03", IssueSeverity.Error, ValueCell(setting), Nothing, new[] { "code", "-2146826265" },
                 GoTo);
            AssertText(outcome, setting, null);
        }

        [Theory]
        [InlineData("de-DE")]
        [InlineData("ar-EG")]
        public void A_number_read_as_text_and_a_number_written_to_data_are_invariant_under_a_decimal_comma(
            string culture)
        {
            CultureInfo before = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo(culture);
                double used = Tolerance.DefaultValue.Value;
                object[][] rows = Changed(Texts[0], 12.5);
                rows[Settings.IndexOf(Tolerance)] = Row(Tolerance, "0,05");
                ReadOutcome text = Read(Sheet(rows));
                rows[Settings.IndexOf(Tolerance)] = Row(Tolerance, null);
                ReadOutcome blank = Read(Sheet(rows));

                AssertText(text, Texts[0], "12.5");
                AssertIssue(Assert.Single(text.Issues), "C-01", IssueSeverity.Error, ValueCell(Tolerance), Nothing,
                            new[] { "text", "0,05" }, Set(0.05, Number(0.05)), GoTo);
                Assert.Equal(used, text.Input.Settings.MatchingTolerance);
                AssertIssue(Assert.Single(blank.Issues), "G-01", IssueSeverity.Warning, ValueCell(Tolerance), Nothing,
                            new[] { "used", Number(used) }, Set(used, Number(used)));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = before;
            }
        }

        [Theory]
        [InlineData(2.0, 2)]
        [InlineData(2147483647.0, 2147483647)]
        [InlineData(1.5, 0)]
        [InlineData(0.0, 0)]
        [InlineData(-1.0, 0)]
        [InlineData(3000000000.0, 0)]
        [InlineData(2147483648.0, 0)]
        [InlineData("1", 0)]
        [InlineData(null, 0)]
        [InlineData(Ref, 0)]
        public void The_version_is_the_cells_whole_number_from_1_and_0_for_anything_else(object raw, int version)
        {
            ReadOutcome outcome = Read(Sheet(Changed(Version, raw)));

            Assert.Empty(outcome.Issues);
            Assert.Equal(version, outcome.Input.LayoutVersion);
            AssertStart(outcome.Input, Settings.IndexOf(Start[0]));
        }

        [Fact]
        public void A_version_with_no_row_gives_0_and_no_issue()
        {
            ReadOutcome outcome = Read(Sheet(Without(Version)));

            Assert.Empty(outcome.Issues);
            AssertUnread(outcome, Version, Settings.IndexOf(Start[0]));
        }

        [Fact]
        public void A_T04_row_a_repeated_project_name_and_a_blank_azimuth_are_T04_T03_H01_in_that_order()
        {
            LayoutSetting azimuth = Start[3];
            object[][] rows = Plus(Complete(), Named("Notes", null), Row(Texts[0], "Other"));
            rows[Settings.IndexOf(azimuth)] = Row(azimuth, null);

            ReadOutcome outcome = Read(Sheet(rows));

            Assert.Collection(outcome.Issues,
                issue => AssertIssue(issue, "T-04", IssueSeverity.Info,
                                     new[] { Cell(Settings.Count, SettingHeader) }, Nothing,
                                     new[] { "table", T1.Name, "setting", "Notes" }),
                issue => AssertIssue(issue, "T-03", IssueSeverity.Error,
                                     new[] { Cell(Settings.IndexOf(Texts[0]), SettingHeader),
                                             Cell(Settings.Count + 1, SettingHeader) },
                                     Nothing, new[] { "setting", Texts[0].Name }, GoTo),
                issue => AssertIssue(issue, "H-01", IssueSeverity.Error, ValueCell(azimuth), RoadAxis,
                                     new[] { "setting", azimuth.Name }, GoTo));
            AssertText(outcome, Texts[0], null);
            Assert.Null(outcome.Input.RoadStart);
        }

        [Fact]
        public void A_repeated_start_setting_is_T03_and_each_other_start_setting_is_still_checked_by_itself()
        {
            LayoutSetting azimuth = Start[3];
            object[][] rows = Plus(Complete(), Row(Start[0], 999.0));
            rows[Settings.IndexOf(azimuth)] = Row(azimuth, null);

            ReadOutcome outcome = Read(Sheet(rows));

            Assert.Collection(outcome.Issues,
                issue => AssertIssue(issue, "T-03", IssueSeverity.Error,
                                     new[] { Cell(Settings.IndexOf(Start[0]), SettingHeader),
                                             Cell(Settings.Count, SettingHeader) },
                                     RoadAxis, new[] { "setting", Start[0].Name }, GoTo),
                issue => AssertIssue(issue, "H-01", IssueSeverity.Error, ValueCell(azimuth), RoadAxis,
                                     new[] { "setting", azimuth.Name }, GoTo));
            Assert.Null(outcome.Input.RoadStart);
        }

        [Fact]
        public void The_issues_come_in_the_order_locators_rows_in_the_sheets_order_then_settings()
        {
            string[] sheet = new[] { "Notes" }.Concat(Headers).ToArray();
            LayoutSetting azimuth = Start[3];
            object[][] rows = With(Complete(), 2, Named("Notes", null));
            rows = With(rows, 5, Named(null, 5.0));
            rows[RowOf(rows, azimuth)] = Row(azimuth, null);

            ReadOutcome outcome = Read(Sheet(T1.Name, sheet, rows));

            Assert.Collection(outcome.Issues,
                issue => AssertIssue(issue, "T-04", IssueSeverity.Info, new[] { new SourceRef(T1.Name, -1, "Notes") },
                                     Nothing, new[] { "table", T1.Name, "column", "Notes" }),
                issue => AssertIssue(issue, "T-04", IssueSeverity.Info, new[] { Cell(2, SettingHeader) }, Nothing,
                                     new[] { "table", T1.Name, "setting", "Notes" }),
                issue => AssertIssue(issue, "C-02", IssueSeverity.Error, new[] { Cell(5, SettingHeader) }, Nothing,
                                     new string[0], GoTo),
                issue => AssertIssue(issue, "H-01", IssueSeverity.Error,
                                     new[] { Cell(RowOf(rows, azimuth), ValueHeader) }, RoadAxis,
                                     new[] { "setting", azimuth.Name }, GoTo));
        }

        [Fact]
        public void The_cells_name_the_table_as_the_sheet_spells_it_and_the_column_as_the_layout_does()
        {
            string upper = T1.Name.ToUpperInvariant();
            string[] sheet = Headers.Select(header => Pad(header.ToUpperInvariant())).ToArray();
            object[][] rows = Plus(Complete(), Named("Notes", null));
            rows[Settings.IndexOf(Start[3])] = Row(Start[3], null);

            ReadOutcome outcome = Read(Sheet(upper, sheet, rows));

            Assert.Collection(outcome.Issues,
                issue => AssertIssue(issue, "T-04", IssueSeverity.Info,
                                     new[] { new SourceRef(upper, Settings.Count, SettingHeader) }, Nothing,
                                     new[] { "table", T1.Name, "setting", "Notes" }),
                issue => AssertIssue(issue, "H-01", IssueSeverity.Error,
                                     new[] { new SourceRef(upper, Settings.IndexOf(Start[3]), ValueHeader) }, RoadAxis,
                                     new[] { "setting", Start[3].Name }, GoTo));
        }

        [Fact]
        public void Programming_errors_throw()
        {
            var empty = new Dictionary<string, InputTable>();

            Assert.Equal(new[] { "tables", "frame" },
                         new[]
                         {
                             Assert.Throws<ArgumentNullException>(
                                 () => ProjectReader.Read(null, TableFrame.Default)).ParamName,
                             Assert.Throws<ArgumentNullException>(() => ProjectReader.Read(empty, null)).ParamName,
                         });
        }

        /// <summary>T1's setting of that name.</summary>
        private static LayoutSetting Setting(string name)
        {
            return Assert.Single(Settings, setting => setting.Name == name);
        }

        /// <summary>
        /// What an Error about the setting blocks, by what the layout says of it: the road axis for a setting of the
        /// start, editing then calculation for the version, and nothing for any other.
        /// </summary>
        private static OutputKey[] BlocksOf(LayoutSetting setting)
        {
            if (Array.IndexOf(Start, setting) >= 0) return RoadAxis;
            return setting == Version ? EditingAndCalculation : Nothing;
        }

        /// <summary>
        /// A complete T1: a row for each setting of the layout, in the layout's order, each with a value of its own,
        /// so that a swap of two is seen.
        /// </summary>
        private static object[][] Complete()
        {
            return Settings.Select(setting => Row(setting, ValueOf(setting))).ToArray();
        }

        /// <summary>The value a complete T1 gives the setting.</summary>
        private static object ValueOf(LayoutSetting setting)
        {
            if (setting == Tolerance) return Given;
            if (setting == Version) return (double)StationXLayout.CurrentVersion;
            int at = Array.IndexOf(Start, setting);
            return at >= 0 ? (object)StartValues[at] : TextValues[Array.IndexOf(Texts, setting)];
        }

        /// <summary>A row of T1 as the layout orders its columns: the setting, its value and its unit.</summary>
        private static object[] Row(LayoutSetting setting, object value)
        {
            return Headers.Select(header => header == SettingHeader ? setting.Name
                                                  : header == ValueHeader ? value : setting.Unit).ToArray();
        }

        /// <summary>
        /// A row as the layout orders its columns, whose Setting cell holds this: nothing, when it is null.
        /// </summary>
        private static object[] Named(object name, object value)
        {
            return Headers.Select(header => header == SettingHeader ? name : header == ValueHeader ? value : null)
                          .ToArray();
        }

        /// <summary>A complete T1 with the setting's value changed to this.</summary>
        private static object[][] Changed(LayoutSetting setting, object raw)
        {
            object[][] rows = Complete();
            rows[Settings.IndexOf(setting)] = Row(setting, raw);
            return rows;
        }

        /// <summary>A complete T1 without the setting's row.</summary>
        private static object[][] Without(LayoutSetting setting)
        {
            return Complete().Where(row => !Equals(row[SettingAt], setting.Name)).ToArray();
        }

        /// <summary>The rows with others put after the last one.</summary>
        private static object[][] Plus(object[][] rows, params object[][] others)
        {
            return rows.Concat(others).ToArray();
        }

        /// <summary>The rows with others put in at a place, in the order given.</summary>
        private static object[][] With(object[][] rows, int at, params object[][] others)
        {
            return rows.Take(at).Concat(others).Concat(rows.Skip(at)).ToArray();
        }

        /// <summary>The row that names the setting, or -1 when there is none.</summary>
        private static int RowOf(object[][] rows, LayoutSetting setting)
        {
            return Array.FindIndex(rows, row => Equals(row[SettingAt], setting.Name));
        }

        /// <summary>T1 with these rows, in this order, under the layout's headers.</summary>
        private static InputTable Sheet(params object[][] rows)
        {
            return Sheet(T1.Name, Headers, rows);
        }

        /// <summary>
        /// A table with these headers. Each value goes under its header as the locator finds it, trimmed and without
        /// case; a column of the user's stays empty.
        /// </summary>
        private static InputTable Sheet(string name, string[] sheet, object[][] rows)
        {
            var body = new object[rows.Length, sheet.Length];
            for (int r = 0; r < rows.Length; r++)
            {
                for (int c = 0; c < sheet.Length; c++)
                {
                    int at = Array.FindIndex(Headers, header => string.Equals(header.Trim(), sheet[c].Trim(),
                                                                              StringComparison.OrdinalIgnoreCase));
                    body[r, c] = at < 0 ? null : rows[r][at];
                }
            }
            return new InputTable(name, sheet, body, false);
        }

        /// <summary>
        /// Reads the workbook whose tables are these, each keyed by its own name, in the default frame.
        /// </summary>
        private static ReadOutcome Read(params InputTable[] workbook)
        {
            var tables = workbook.ToDictionary(table => table.Name, table => table, StringComparer.Ordinal);
            return ProjectReader.Read(tables, TableFrame.Default);
        }

        /// <summary>One cell of T1: its row, and the column as the layout spells its header.</summary>
        private static SourceRef Cell(int row, string header)
        {
            return new SourceRef(T1.Name, row, header);
        }

        /// <summary>The cells of an issue about the setting's Value cell where a complete T1 has it.</summary>
        private static SourceRef[] ValueCell(LayoutSetting setting)
        {
            return new[] { Cell(Settings.IndexOf(setting), ValueHeader) };
        }

        /// <summary>The cells of an issue about the whole of T1.</summary>
        private static SourceRef[] Whole()
        {
            return new[] { new SourceRef(T1.Name, -1, null) };
        }

        /// <summary>The text with one U+0020 at each end.</summary>
        private static string Pad(string text)
        {
            return new string(' ', 1) + text + new string(' ', 1);
        }

        /// <summary>A number as the issue data writes it: every digit kept, in the invariant culture.</summary>
        private static string Number(double value)
        {
            return value.ToString("G17", CultureInfo.InvariantCulture);
        }

        /// <summary>The fix that writes a value to the issue's cell, and says what it writes.</summary>
        private static (SuggestionKind Kind, object Writes, string[] Data) Set(object value, string written)
        {
            return (SuggestionKind.SetCells, value, new[] { "value", written });
        }

        private static (SuggestionKind Kind, object Writes, string[] Data) Add(string table, string column)
        {
            return (SuggestionKind.AddColumn, null, new[] { "table", table, "column", column });
        }

        private static (SuggestionKind Kind, object Writes, string[] Data) Restore(string table)
        {
            return (SuggestionKind.RestoreTable, null, new[] { "table", table });
        }

        /// <summary>That the read gave exactly one issue, and the whole of it.</summary>
        private static Issue Only(ReadOutcome outcome, string rule, IssueSeverity severity, SourceRef[] cells,
                                  OutputKey[] blocks, string[] data,
                                  params (SuggestionKind Kind, object Writes, string[] Data)[] fixes)
        {
            return AssertIssue(Assert.Single(outcome.Issues), rule, severity, cells, blocks, data, fixes);
        }

        /// <summary>
        /// The whole of one issue: its rule, severity, cells, blocks, data and each fix's kind, changes and data. A
        /// fix that writes writes one value, to the cell the issue is about.
        /// </summary>
        private static Issue AssertIssue(Issue issue, string rule, IssueSeverity severity, SourceRef[] cells,
                                         OutputKey[] blocks, string[] data,
                                         params (SuggestionKind Kind, object Writes, string[] Data)[] fixes)
        {
            Assert.Equal(rule, issue.RuleId);
            Assert.Equal(severity, issue.Severity);
            Assert.Equal(cells, issue.Cells);
            Assert.Equal(blocks, issue.Blocks);
            AssertPairs(issue.Data, data);
            Assert.Equal(fixes.Select(fix => fix.Kind), issue.Fixes.Select(fix => fix.Kind));
            for (int i = 0; i < fixes.Length; i++)
            {
                if (fixes[i].Writes == null)
                    Assert.Empty(issue.Fixes[i].Changes);
                else
                {
                    CellChange change = Assert.Single(issue.Fixes[i].Changes);
                    Assert.Equal(cells[0], change.Cell);
                    Assert.Equal(fixes[i].Writes, change.Value);
                }
                AssertPairs(issue.Fixes[i].Data, fixes[i].Data);
            }
            return issue;
        }

        /// <summary>That the data holds these pairs, each read by its key, and no more.</summary>
        private static void AssertPairs(IReadOnlyDictionary<string, string> data, string[] pairs)
        {
            pairs = pairs ?? new string[0];
            Assert.Equal(pairs.Length / 2, data.Count);
            for (int i = 0; i < pairs.Length; i += 2)
            {
                Assert.True(data.TryGetValue(pairs[i], out string value), "The data has no '" + pairs[i] + "'.");
                Assert.Equal(pairs[i + 1], value);
            }
        }

        /// <summary>
        /// That everything of a complete T1 was read: the settings, and the start from the station's row at this
        /// place in the sheet.
        /// </summary>
        private static void AssertEverything(ReadOutcome outcome, int stationRow)
        {
            AssertSettings(outcome);
            AssertStart(outcome.Input, stationRow);
        }

        /// <summary>
        /// That nothing of T1 was read: null texts, the default tolerance, no start and version 0.
        /// </summary>
        private static void AssertNothingRead(ReadOutcome outcome)
        {
            Assert.NotNull(outcome.Input);
            AssertTexts(outcome.Input, null, null, null);
            Assert.Equal(Tolerance.DefaultValue.Value, outcome.Input.Settings.MatchingTolerance);
            Assert.Null(outcome.Input.RoadStart);
            Assert.Equal(0, outcome.Input.LayoutVersion);
        }

        /// <summary>
        /// That the settings were read: the texts as a complete T1 gives them, its tolerance and its version.
        /// </summary>
        private static void AssertSettings(ReadOutcome outcome)
        {
            AssertTexts(outcome.Input, TextValues[0], TextValues[1], TextValues[2]);
            Assert.Equal(Given, outcome.Input.Settings.MatchingTolerance);
            Assert.Equal(StationXLayout.CurrentVersion, outcome.Input.LayoutVersion);
        }

        /// <summary>
        /// That the setting gives no value while every other still gives its own: null for a text, the default for
        /// the tolerance, no start for a setting of the start, and 0 for the version.
        /// </summary>
        private static void AssertUnread(ReadOutcome outcome, LayoutSetting setting, int stationRow)
        {
            string[] texts = (string[])TextValues.Clone();
            int text = Array.IndexOf(Texts, setting);
            if (text >= 0) texts[text] = null;
            AssertTexts(outcome.Input, texts[0], texts[1], texts[2]);
            Assert.Equal(setting == Tolerance ? Tolerance.DefaultValue.Value : Given,
                         outcome.Input.Settings.MatchingTolerance);
            Assert.Equal(setting == Version ? 0 : StationXLayout.CurrentVersion, outcome.Input.LayoutVersion);
            if (Array.IndexOf(Start, setting) >= 0)
                Assert.Null(outcome.Input.RoadStart);
            else
                AssertStart(outcome.Input, stationRow);
        }

        /// <summary>
        /// That the start was read: its four numbers, and its source, the Value cell of the station's row.
        /// </summary>
        private static void AssertStart(ProjectInput input, int stationRow)
        {
            Assert.Equal(StartValues[0], input.RoadStart.Station);
            Assert.Equal(new PlanPoint(StartValues[1], StartValues[2]), input.RoadStart.Point);
            Assert.Equal(TableFrame.Default.HeadingFromAzimuth(StartValues[3]), input.RoadStart.Heading);
            Assert.Equal(Cell(stationRow, ValueHeader), input.RoadStart.Source);
        }

        /// <summary>
        /// That the texts are these: the layout's text settings in its order are the project's name, its coordinate
        /// system and the alignment's name.
        /// </summary>
        private static void AssertTexts(ProjectInput input, string projectName, string coordinateSystem,
                                        string alignmentName)
        {
            Assert.Equal(projectName, input.Settings.ProjectName);
            Assert.Equal(coordinateSystem, input.Settings.CoordinateSystem);
            Assert.Equal(alignmentName, input.Settings.AlignmentName);
        }

        /// <summary>
        /// That this text setting gives this value, and the other two keep the values a complete T1 gives.
        /// </summary>
        private static void AssertText(ReadOutcome outcome, LayoutSetting setting, string expected)
        {
            string[] texts = (string[])TextValues.Clone();
            texts[Array.IndexOf(Texts, setting)] = expected;
            AssertTexts(outcome.Input, texts[0], texts[1], texts[2]);
        }
    }
}
