using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// The rows the platform reads become the core's rows (plan #310, part R1). The core cites a row by its 0-based place in
    /// its table's read, so a cited row reaches its sheet row only while the mapping keeps every row the platform read, in
    /// its order. The shell session asked R1 to pin three cases (#310 issuecomment-7645429423): a blank row between two,
    /// a row without a key, and the Settings row.
    /// </summary>
    public class InputReadingTests
    {
        [Fact]
        public void The_example_read_from_its_tables_schedules_as_the_same_project_built_in_code()
        {
            PileInput input = PileInput.Read(Example.Workbook());
            PileSchedule read = PileSchedule.Build(input.Project);

            Assert.Equal(Show.Schedule(PileSchedule.Build(Example.InCode())), Show.Schedule(read));
            Assert.True(read.IsComplete);
            Assert.Equal(Example.ModelKgTotal, read.KgTotal, 6);
        }

        [Fact]
        public void A_row_keeps_its_place_in_the_read_when_a_blank_row_stands_before_it()
        {
            TableSnapshot types = Sheet.Read(RebarXTables.PileTypes,
                Sheet.Row("P1", 1200, 75, 18000, 24),
                Sheet.Row(),
                Sheet.Row("P2", "1200", 75, 18000, 24));
            PileInput input = PileInput.Read(Sheet.Workbook(Example.Settings(), types));

            Assert.Equal(new[] { "0 P1", "1 P2" }, input.Project.Types.Select(t => t.Row + " " + t.Mark));
            Issue issue = PileSchedule.Build(input.Project).Issues.Single(i => i.RuleId == PileRules.ValueImpossible);
            Assert.Equal("PileTypes RebarX_PileTypes 7 'P2' Diameter", Describe(input.Find(issue.Cells.Single())));
        }

        [Fact]
        public void A_row_without_a_key_keeps_its_place_and_an_empty_key()
        {
            TableSnapshot types = Sheet.Read(RebarXTables.PileTypes,
                Sheet.Row("P1", 1200, 75, 18000, 24),
                Sheet.Row(null, 1200, 75, 18000, 24),
                Sheet.Row("P2", 1200, 75, 18000, 24));
            PileInput input = PileInput.Read(Sheet.Workbook(Example.Settings(), types));

            Assert.Equal(new[] { "P1", "", "P2" }, input.Project.Types.Select(t => t.Mark));
            Issue issue = PileSchedule.Build(input.Project).Issues.Single(i => i.RuleId == PileRules.TypeWithoutMark);
            InputCell cell = input.Find(issue.Cells.Single());
            Assert.Equal("PileTypes RebarX_PileTypes 6 '' Type", Describe(cell));

            // The platform's own finding on that cell names the same row, key and column, so the two can be shown together.
            TableProblem missing = types.Problems.Single(p => p.RuleId == TableRuleIds.MissingKey);
            Assert.Equal(Place(cell), Place(missing));
        }

        [Fact]
        public void The_preferences_row_is_row_0_of_its_table_and_has_no_key()
        {
            // A blank stock length: the core refuses it (V-01) and the platform reports it missing, on one cell. A blank lap
            // is neither since #1368: it takes the code's lap.
            TableSnapshot settings = Example.Settings(Sheet.Row(null, 60, 60, 60, 100));
            PileInput input = PileInput.Read(Example.Workbook(settings));

            Assert.True(double.IsNaN(input.Project.Preferences.StockLength));
            Issue issue = PileSchedule.Build(input.Project).Issues
                .Single(i => i.RuleId == PileRules.ValueImpossible && i.Cells.Any(c => c.Column == PileTables.StockLength));
            InputCell cell = input.Find(issue.Cells.Single(c => c.Column == PileTables.StockLength));
            Assert.Equal("Settings RebarX_Settings 5 '' Stock length", Describe(cell));
            Assert.Equal(Place(cell), Place(settings.Problems.Single(p => p.RuleId == TableRuleIds.MissingValue)));
        }

        /// <summary>
        /// The owner's answer 3: a blank option takes the recommended choice. Blank is the platform's word for it: empty, a
        /// formula's "" and spaces alike, so the core never refuses a cell the platform calls blank and reports nothing on.
        /// </summary>
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void A_blank_option_takes_the_recommended_choice(object blank)
        {
            object[] row = FullSettings((PileTables.BottomCover, 0));     // every column, as the example types none past Bar sizes
            foreach (string option in Options.All.Keys)
                row[RebarXTables.CoreColumns(PileTables.Settings).ToList().IndexOf(option)] = blank;
            TableSnapshot settings = Example.Settings(row);
            PileInput input = PileInput.Read(Sheet.Workbook(settings));

            Assert.Empty(settings.Problems);
            Assert.All(Options.All.Keys, option => Assert.Equal(0, Options.Of(input.Project.Preferences, option)));
        }

        /// <summary>
        /// Each option's choices read as the core's values of the same names, the words without their spaces; a reference
        /// reads as the value whose name a person writes, such as "BS 8666:2005" (<see cref="BarShapes.Name"/>, #669), and a
        /// test pile's title and a zone's words (#2520) and its levels (#1739) by their own words.
        /// </summary>
        [Fact]
        public void Each_choice_reads_as_the_cores_value_of_its_name()
        {
            int read = 0;
            foreach (KeyValuePair<string, Type> option in Options.All)
            {
                ColumnSpec column = RebarXTables.Settings.FindColumn(RebarXTables.HeaderOf(PileTables.Settings, option.Key));
                foreach (string choice in column.Choices)
                {
                    PileInput input = PileInput.Read(Sheet.Workbook(Example.Settings(SettingsWith(option.Key, choice))));
                    object value = Enum.ToObject(option.Value, Options.Of(input.Project.Preferences, option.Key));
                    string name = value is DetailingReference code ? DetailingReferences.Name(code) : value is BarShapeReference reference ? BarShapes.Name(reference)
                        : value is CoordinateGrid grid ? CoordinateGrids.Name(grid)
                        // The titles' own words, the owner's answer to #1132's Q1 (-7983077358).
                        : value is TestPileTitle title ? (title == TestPileTitle.TestPileType ? "TEST PILE TYPE <type>" : "PILE TYPE <type> (TEST PILE)")
                        : value is ZoneLengths lengths ? (lengths == ZoneLengths.BesideTheLine ? "Beside the line" : "In a break of the line")
                        : value is VaryingLevels levels ? new[] { "From highest to lowest", "Levels at cut-off and toe only", "Above or below the cut-off" }[(int)levels]
                        : value.ToString();
                    Assert.Equal(choice.Replace(" ", ""), name.Replace(" ", ""), ignoreCase: true);
                    read++;
                }
            }
            Assert.Equal(37, read);     // Includes the three ways of joining cage spirals.
        }

        /// <summary>
        /// The box beside the code (#1556): TRUE rounds as the code says and FALSE to the whole mm, and a blank takes it ticked,
        /// as creation writes it (the owner's «مُعلَّمة (مُوصى به)», -7964322326). A value that is neither, a text "FALSE"
        /// too, reaches the core as null, which V-01 refuses, stopping every bar (the review of #1626): the platform names it
        /// as wrong, and no guess becomes a schedule that claims to comply.
        /// </summary>
        [Theory]
        [InlineData(true, true)]
        [InlineData(false, false)]
        [InlineData(null, true)]
        [InlineData("No", null)]
        [InlineData("FALSE", null)]
        [InlineData("TRUE", null)]
        [InlineData(0.0, null)]
        public void The_box_beside_the_code_reads_as_ticked_or_cleared_a_blank_as_ticked_and_any_other_value_as_neither(object cell, bool? expected)
        {
            PileInput input = PileInput.Read(Sheet.Workbook(Example.Settings(SettingsWith(PileTables.RoundAsCode, cell))));

            Assert.Equal(expected, input.Project.Preferences.RoundAsCode);
            Assert.Equal(expected == null, input.HasError);
        }

        [Fact]
        public void A_workbook_saved_before_the_box_has_the_ticked_schedule()
        {
            var headers = RebarXTables.Settings.Columns.Select(c => (object)c.Header).ToArray();
            var row = SettingsWith(PileTables.TransverseBelowHead, true);
            int box = RebarXTables.CoreColumns(PileTables.Settings).ToList().IndexOf(PileTables.TransverseBelowHead);
            var old = Sheet.ReadUnder(RebarXTables.Settings, headers.Take(box).ToArray(), row.Take(box).ToArray());
            PileSchedule Build(TableSnapshot settings) => PileSchedule.Build(PileInput.Read(Example.Workbook(settings)).Project);
            var before = Build(old);
            var ticked = Build(Example.Settings(row));
            Assert.True(before.Preferences.TransverseBelowHead);
            Assert.Equal(ticked.KgTotal, before.KgTotal);
            Assert.Equal(ticked.Types.Single().Placements.Select(p => (p.Role, p.From, p.To, p.Bar.Length, p.Bar.PerPile)),
                         before.Types.Single().Placements.Select(p => (p.Role, p.From, p.To, p.Bar.Length, p.Bar.PerPile)));
            Assert.Equal(ticked.Issues.Select(i => i.RuleId), before.Issues.Select(i => i.RuleId));
        }

        [Theory]
        [InlineData(true, 75)]
        [InlineData(null, 75)]
        [InlineData(false, 0)]
        [InlineData("wrong", 75)]
        public void The_head_setting_controls_the_first_ring_and_turn(object cell, double depth)
        {
            var book = Example.Workbook(Example.Settings(SettingsWith(PileTables.TransverseBelowHead, cell)));
            var schedule = PileSchedule.Build(PileInput.Read(book).Project);
            var type = schedule.Types.Single();
            Assert.Equal(depth, type.Rings.First().At);
            Assert.Equal(depth, type.Placements.First(p => p.Role == BarRole.Spiral).From);
            Assert.Equal(depth == 0, schedule.Issues.Any(i => i.RuleId == "Z-11"));
            var refused = schedule.Issues.Where(i => i.RuleId == "V-01" && i.Cells.Any(c => c.Column == PileTables.TransverseBelowHead)).ToList();
            Assert.Equal(cell is string ? 1 : 0, refused.Count);
            if (refused.Count == 0) return;
            Assert.True(IssueWords.TryWord(refused[0], BarShapeReference.Bs8666Of2020, out string title, out _));
            Assert.EndsWith("is neither TRUE nor FALSE; TRUE is used.", title);
        }

        /// <summary>
        /// One decider for a blank box (the review of #1626): creation writes <see cref="PilePreferences.DefaultRoundAsCode"/>,
        /// a blank box reads as it, and a project that gives no box takes it, so the page and the schedule agree on it.
        /// </summary>
        [Fact]
        public void A_blank_box_reads_as_the_box_creation_writes_and_the_core_takes_when_given_none()
        {
            CellValue start = RebarXTables.StartingSettingsRow()[RebarXTables.HeaderOf(PileTables.Settings, PileTables.RoundAsCode)];
            PileInput blank = PileInput.Read(Sheet.Workbook(Example.Settings(SettingsWith(PileTables.RoundAsCode, null))));
            object core = typeof(PilePreferences).GetConstructors().Single().GetParameters().Single(p => p.Name == "roundAsCode").DefaultValue;

            Assert.Equal(CellKind.Boolean, start.Kind);
            Assert.Equal(start.Boolean, blank.Project.Preferences.RoundAsCode);
            Assert.Equal(start.Boolean, core);
        }

        [Theory]
        [InlineData("  from TOP  ", RingDistribution.FromTop)]
        [InlineData("EVEN WITH BOTH ENDS", RingDistribution.EvenWithBothEnds)]
        public void A_choice_is_read_trimmed_and_ignoring_case(string typed, RingDistribution expected)
        {
            PileInput input = PileInput.Read(Sheet.Workbook(Example.Settings(SettingsWith(PileTables.RingDistribution, typed))));

            Assert.Equal(expected, input.Project.Preferences.RingDistribution);
        }

        /// <summary>
        /// A mistyped option is never taken in silence as the default: the core warns that the default is used (V-01, #1839),
        /// and the platform says the cell holds none of the choices. A typed number is no choice either: the owner chose words.
        /// </summary>
        [Theory]
        [InlineData("Fromtop")]
        [InlineData(2.0)]
        [InlineData(true)]
        [InlineData(-2146826246)] // #N/A, as Value2 gives an error
        public void An_option_that_holds_no_choice_is_warned_of_and_the_default_is_used(object typed)
        {
            TableSnapshot settings = Example.Settings(SettingsWith(PileTables.RingDistribution, typed));
            PileInput input = PileInput.Read(Example.Workbook(settings));

            Assert.False(Enum.IsDefined(typeof(RingDistribution), input.Project.Preferences.RingDistribution));
            PileSchedule schedule = PileSchedule.Build(input.Project);
            Issue issue = Assert.Single(Cutting.ButNotices(schedule.Issues));
            Assert.Equal(PileRules.ValueImpossible + " Warning", issue.RuleId + " " + issue.Severity);
            Assert.Equal("Settings RebarX_Settings 5 '' Ring distribution", Describe(input.Find(issue.Cells.Single())));
            Assert.Empty(schedule.Types.Single().Blocked);
            Assert.Equal(RingDistribution.FromTopWithBottomRing, schedule.Preferences.RingDistribution);
            Assert.Equal(Place(input.Find(issue.Cells.Single())), Place(settings.Problems.Single()));
        }

        [Theory]
        [InlineData("ACI 318-25", 0)]
        [InlineData(null, 0)]               // an older workbook's, or a blank
        [InlineData("ACI 318-19", 1)]       // RebarX has no rules for it: warned, and the default used
        public void The_detailing_reference_is_read_by_its_name(object typed, int warnings)
        {
            WorkbookSnapshot book = Example.Workbook(Example.Settings(SettingsWith(PileTables.DetailingReference, typed)));
            Assert.Equal(DetailingReference.Aci318Of2025, PileSchedule.Build(PileInput.Read(book).Project).Preferences.DetailingReference);
            var told = RebarXFindings.Of(book, System.Threading.CancellationToken.None).Findings.Where(f => (f.Title + f.Detail).Contains("Detailing reference")).ToList();
            Assert.Equal(warnings, told.Count);
            Assert.All(told, f => Assert.Equal(Severity.Warning, f.Severity));
        }

        [Fact]
        public void The_detailing_references_offered_are_the_ones_with_rules()
            => Assert.Equal(new[] { "ACI 318-25" }, RebarXTables.Settings.FindColumn(RebarXTables.HeaderOf(PileTables.Settings, PileTables.DetailingReference)).Choices);

        [Theory]
        [InlineData("Beside the line", ZoneLengths.BesideTheLine, 0)]
        [InlineData("In a break of the line", ZoneLengths.InTheLine, 0)]
        [InlineData(null, ZoneLengths.BesideTheLine, 0)]        // an older workbook's, or a blank
        [InlineData("In the line", ZoneLengths.BesideTheLine, 1)]    // no such choice: warned, and the default used
        public void Where_a_zone_s_length_stands_is_read(object typed, ZoneLengths read, int warnings)
        {
            WorkbookSnapshot book = Example.Workbook(Example.Settings(SettingsWith(PileTables.ZoneLengths, typed)));
            // The type holds it, which the elevation draws from (ZoneChains).
            PileTypeSchedule type = PileSchedule.Build(PileInput.Read(book).Project).Types.Single();
            Assert.Equal(read, type.ZoneLengths);
            Assert.Empty(type.Blocked);
            var told = RebarXFindings.Of(book, System.Threading.CancellationToken.None).Findings.Where(f => (f.Title + f.Detail).Contains("Zone lengths")).ToList();
            Assert.Equal(warnings, told.Count);
            Assert.All(told, f => Assert.Equal(Severity.Warning, f.Severity));
        }

        [Theory]
        [InlineData("From highest to lowest", VaryingLevels.HighestToLowest, 0)]
        [InlineData("Levels at cut-off and toe only", VaryingLevels.CutOffAndToe, 0)]
        [InlineData("Above or below the cut-off", VaryingLevels.FromCutOff, 0)]
        [InlineData(null, VaryingLevels.HighestToLowest, 0)]        // an older workbook's, or a blank
        [InlineData("Depths", VaryingLevels.HighestToLowest, 1)]    // no such choice: warned, and the default used
        public void How_levels_are_written_where_cut_offs_differ_is_read(object typed, VaryingLevels read, int warnings)
        {
            WorkbookSnapshot book = Example.Workbook(Example.Settings(SettingsWith(PileTables.VaryingLevels, typed)));
            PileTypeSchedule type = PileSchedule.Build(PileInput.Read(book).Project).Types.Single();
            Assert.Equal(read, type.VaryingLevels);
            Assert.Empty(type.Blocked);
            var told = RebarXFindings.Of(book, System.Threading.CancellationToken.None).Findings.Where(f => (f.Title + f.Detail).Contains("Levels where cut-offs differ")).ToList();
            Assert.Equal(warnings, told.Count);
            Assert.All(told, f => Assert.Equal(Severity.Warning, f.Severity));
        }

        [Theory]
        [InlineData("From top", FullStockBars.FromTop, 0)]
        [InlineData("From bottom", FullStockBars.FromBottom, 0)]
        [InlineData(null, FullStockBars.FromTop, 0)]        // an older workbook's, or a blank
        [InlineData("Bottom", FullStockBars.FromTop, 1)]    // no such choice: warned, and the default used
        public void The_end_the_full_stock_bars_start_from_is_read(object typed, FullStockBars read, int warnings)
        {
            WorkbookSnapshot book = Example.Workbook(Example.Settings(SettingsWith(PileTables.FullStockBars, typed)));
            PileSchedule schedule = PileSchedule.Build(PileInput.Read(book).Project);
            Assert.Equal(read, schedule.Preferences.FullStockBars);
            Assert.Empty(schedule.Types.Single().Blocked);
            var told = RebarXFindings.Of(book, System.Threading.CancellationToken.None).Findings.Where(f => (f.Title + f.Detail).Contains("Full stock bars")).ToList();
            Assert.Equal(warnings, told.Count);
            Assert.All(told, f => Assert.Equal(Severity.Warning, f.Severity));
        }

        [Theory]
        [InlineData("Lapp")]
        [InlineData(2.0)]
        [InlineData(true)]
        [InlineData(-2146826246)] // Excel #N/A
        public void An_invalid_spiral_joint_warns_once_and_keeps_the_complete_lap_schedule(object typed)
        {
            WorkbookSnapshot book = Example.Workbook(Example.Settings(SettingsWith(PileTables.SpiralAtCageJoint, typed)));
            PileInput input = PileInput.Read(book);
            PileSchedule schedule = PileSchedule.Build(input.Project);
            Assert.Equal(SpiralAtCageJoint.Lap, schedule.Preferences.SpiralAtCageJoint);
            Assert.Empty(schedule.Types.Single().Blocked);

            BbsSchedule bbs = BbsSchedule.Of(input);
            IReadOnlyList<string> lines = BbsSummary.Lines(bbs);
            Assert.StartsWith("Errors 0 \u00B7 Warnings 1 ", lines[0]);
            Assert.False(bbs.IsPartial);
            Assert.Contains("Every pile type is complete.", lines);
            string warning = Assert.Single(lines, line => line.Contains("RebarX_Settings row 5, Spiral at a cage joint"));
            Assert.Contains("Lap is used", warning);
            var finding = Assert.Single(RebarXFindings.Of(book, System.Threading.CancellationToken.None).Findings,
                                        f => f.Title.Contains("Spiral at a cage joint"));
            Assert.Equal(Severity.Warning, finding.Severity);
            Assert.Empty(finding.Blocks);
        }

        /// <summary>
        /// Every option is read from its own cell: mistyped, each one reaches the core as no value of its enum and the core
        /// refuses that cell (V-01), so no option is silently taken as its default (#669: the bar-shapes reference too).
        /// </summary>
        [Fact]
        public void Every_option_mistyped_is_refused_on_its_own_cell()
        {
            foreach (KeyValuePair<string, Type> option in Options.All)
            {
                PileInput input = PileInput.Read(Example.Workbook(Example.Settings(SettingsWith(option.Key, "no such choice"))));

                object value = Enum.ToObject(option.Value, Options.Of(input.Project.Preferences, option.Key));
                Assert.False(Enum.IsDefined(option.Value, value), option.Key);
                Assert.Contains(PileSchedule.Build(input.Project).Issues, i => i.RuleId == PileRules.ValueImpossible
                                                                             && i.Cells.Any(c => c.Column == option.Key));
            }
        }

        /// <summary>
        /// A pile's On key plan (#736 issuecomment-7834837007): Yes and No read trimmed and ignoring case, a blank cell is No,
        /// and any other text reaches the core as no choice, which it refuses on the pile's own cell.
        /// </summary>
        [Fact]
        public void A_piles_on_key_plan_reads_yes_no_or_blank_and_anything_else_is_refused_on_its_cell()
        {
            TableSnapshot piles = Sheet.Read(RebarXTables.Piles,
                Sheet.Row("A1", "P1", 1000, 2000, -2.5, -20.575, null, " yes "), Sheet.Row("A2", "P1", 1003.6, 2000, -2.5, -20.575, null, "NO"),
                Sheet.Row("A3", "P1", 1007.2, 2000, -2.5, -20.575, null, null), Sheet.Row("A4", "P1", 1010.8, 2000, -2.5, -20.575, null, "maybe"));
            PileInput input = PileInput.Read(Example.Workbook(piles));

            Assert.Equal(new[] { OnKeyPlan.Yes, OnKeyPlan.No, OnKeyPlan.No }, input.Project.Piles.Take(3).Select(p => p.OnKeyPlan));
            Assert.False(Enum.IsDefined(typeof(OnKeyPlan), input.Project.Piles[3].OnKeyPlan));
            Issue refused = Assert.Single(PileSchedule.Build(input.Project).Issues, i => i.RuleId == PileRules.ValueImpossible);
            InputCell cell = input.Find(refused.Cells.Single());
            Assert.Equal(RebarXTables.HeaderOf(PileTables.Piles, PileTables.OnKeyPlan), cell.Header);
            Assert.Equal("A4", cell.Key);
        }

        [Fact]
        public void A_number_that_is_blank_or_no_number_reaches_the_core_as_unreadable()
        {
            TableSnapshot types = Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", "1200", true, Sheet.Error(2042), null));
            PileTypeRow type = PileInput.Read(Sheet.Workbook(types)).Project.Types.Single();

            Assert.True(double.IsNaN(type.Diameter), "text");
            Assert.True(double.IsNaN(type.Cover.Value), "TRUE");
            Assert.True(double.IsNaN(type.CageLength), "#N/A");
            Assert.Null(type.Piles);
        }

        [Fact]
        public void A_mark_reaches_the_core_as_Excel_shows_it()
        {
            TableSnapshot types = Sheet.Read(RebarXTables.PileTypes,
                Sheet.Row(" P1 ", 1200, 75, 18000, 24), Sheet.Row(7, 1200, 75, 18000, 24), Sheet.Row(2.5, 1200, 75, 18000, 24),
                Sheet.Row(Sheet.Error(2042), 1200, 75, 18000, 24), Sheet.Row(true, 1200, 75, 18000, 24));

            Assert.Equal(new[] { " P1 ", "7", "2.5", "", "TRUE" }, PileInput.Read(Sheet.Workbook(types)).Project.Types.Select(t => t.Mark));
            Assert.Equal(new[] { "P1", "7", "2.5", "", "TRUE" }, types.Rows.Select(r => r.Key));
        }

        [Fact]
        public void A_decimal_and_its_text_repeat_one_mark_to_the_core()
        {
            TableSnapshot types = Sheet.Read(RebarXTables.PileTypes, Sheet.Row(0.1, 1200, 75, 18000, 12), Sheet.Row("0.1", 1200, 75, 18000, 12));

            Assert.Contains(PileSchedule.Build(PileInput.Read(Example.Workbook(types)).Project).Issues, i => i.RuleId == PileRules.TypeMarkRepeated);
        }

        // Two numbers never share a mark: 15 digits that are not the number exactly give way to 17.
        [Fact]
        public void Two_numbers_that_differ_past_fifteen_digits_keep_two_marks()
        {
            Assert.NotEqual(PileInput.MarkOf(CellValue.FromNumber(0.3)), PileInput.MarkOf(CellValue.FromNumber(0.1 + 0.2)));
        }

        /// <summary>
        /// #1768: a type's name is found by its zones and piles as typed, and where a workbook made before holds it as a
        /// number, a date's too, while a new row holds its text. So each gives the example's schedule, with no more findings.
        /// </summary>
        [Theory]
        [InlineData("007", "007")]
        [InlineData("1-01", "1-01")]
        [InlineData(7, 7)]
        [InlineData(7, "7")]
        [InlineData("7", 7)]
        [InlineData(46023, 46023)]
        [InlineData(1.1, "1.1")]
        [InlineData("2.1", 2.1)]
        public void A_types_zones_and_piles_find_it_by_its_name_as_typed_or_as_an_older_workbook_holds_it(object name, object named)
        {
            Dictionary<string, object[][]> rows = Example.Rows();
            TableSnapshot Named(string table, object mark, int column) =>
                Sheet.Read(RebarXTables.Find(table), rows[table].Select(r => r.Select((cell, c) => c == column ? mark : cell).ToArray()).ToArray());

            PileSchedule example = PileSchedule.Build(PileInput.Read(Example.Workbook()).Project);
            PileSchedule schedule = PileSchedule.Build(PileInput.Read(Example.Workbook(
                Named(PileTables.Types, name, 0), Named(PileTables.Longitudinal, named, 0), Named(PileTables.Spiral, named, 0),
                Named(PileTables.Rings, named, 0), Named(PileTables.Piles, named, 1))).Project);

            Assert.True(example.KgTotal > 0);
            Assert.Equal(example.KgTotal, schedule.KgTotal);
            Assert.Equal(24, schedule.Piles.Count);
            Assert.Equal(example.Issues.Select(i => i.RuleId), schedule.Issues.Select(i => i.RuleId));
        }

        /// <summary>
        /// #315: whether two rows name one pile type, or one pile, is decided twice: by the platform's key rule
        /// (<see cref="RowSnapshot.Key"/>, compared ignoring case) and by the core, which trims a mark and compares it
        /// ignoring case. A decimal is the one exception: to the core 0.1 is the text "0.1", as Excel shows both (#1768), and
        /// to the platform it is not (the owner's answer on #314), so the core alone reports that repeat. The mapping keeps the mark as the cell shows it, because a zone's and a pile's Type are no
        /// single-column key, so it holds the two to each other here instead: two rows repeat a key to the platform
        /// exactly when they repeat a mark to the core, over trimmed text, case, and a number or TRUE typed as a mark.
        /// </summary>
        [Theory]
        [InlineData("P1", " p1 ", true)]
        [InlineData("P1", "P2", false)]
        [InlineData("P1", "P 1", false)]
        [InlineData(7, "7", true)]
        [InlineData(7, "7.0", false)]
        [InlineData(2.5, " 2.5 ", true)]
        [InlineData(true, "true", true)]
        [InlineData(-2146826246, -2146826246, false)]
        [InlineData("  ", "  ", false)]
        public void Two_rows_are_one_mark_to_the_core_exactly_when_the_platform_reads_them_as_one_key(object first, object second, bool repeated)
        {
            TableSnapshot types = Sheet.Read(RebarXTables.PileTypes, Sheet.Row(first, 1200, 75, 18000, 12), Sheet.Row(second, 1200, 75, 18000, 12));
            TableSnapshot piles = Sheet.Read(RebarXTables.Piles, Sheet.Row(first, "P1"), Sheet.Row(second, "P1"));
            IReadOnlyList<Issue> issues = PileSchedule.Build(PileInput.Read(Example.Workbook(types, piles)).Project).Issues;

            Assert.Equal(new[] { repeated, repeated }, new[]
            {
                types.Problems.Any(p => p.RuleId == TableRuleIds.DuplicateKey),
                issues.Any(i => i.RuleId == PileRules.TypeMarkRepeated),
            });
            Assert.Equal(new[] { repeated, repeated }, new[]
            {
                piles.Problems.Any(p => p.RuleId == TableRuleIds.DuplicateKey),
                issues.Any(i => i.RuleId == PileRules.PileMarkRepeated),
            });
        }

        [Fact]
        public void A_piles_coordinates_and_levels_may_be_left_blank_but_not_left_unreadable()
        {
            TableSnapshot piles = Sheet.Read(RebarXTables.Piles, Sheet.Row("A1", "P1", null, 2000, "-2.5", -20.5));
            PileRow pile = PileInput.Read(Sheet.Workbook(piles)).Project.Piles.Single();

            Assert.Equal("A1 P1", pile.Mark + " " + pile.Type);
            Assert.Null(pile.X);
            Assert.Equal(2000, pile.Y);
            Assert.True(double.IsNaN(pile.CutOff.Value));
            Assert.Equal(-20.5, pile.Toe);
        }

        /// <summary>
        /// A pile's coordinate or level the platform calls blank (empty, a formula's "", spaces) is not given: it reaches the
        /// core as null, and nothing reports it, since the four columns are optional. Anything else that is not a number
        /// (TRUE, FALSE, an error, text) reaches the core as NaN, and the platform reports its cell. The core refuses such a
        /// level by V-01; such a coordinate only leaves its pile out of P-04's count (the core's <c>HasCoordinates</c>), so
        /// the platform's finding is its only report (#335's re-review, T1).
        /// </summary>
        [Fact]
        public void A_piles_coordinate_or_level_is_not_given_only_when_blank()
        {
            object[] blanks = { null, "", "   " };
            var unreadable = new (object Value, string Rule)[]
            {
                (true, TableRuleIds.WrongType), (false, TableRuleIds.WrongType), (Sheet.Error(2042), TableRuleIds.ErrorValue),
                ("-2.5", TableRuleIds.WrongType), ("x", TableRuleIds.WrongType),
            };

            foreach (string column in new[] { PileTables.X, PileTables.Y, PileTables.CutOff, PileTables.Toe })
            {
                string header = RebarXTables.HeaderOf(PileTables.Piles, column);
                bool level = column == PileTables.CutOff || column == PileTables.Toe;
                foreach (object blank in blanks)
                    Assert.Equal(header + ": not given | platform: | core:" + (level ? " " + PileRules.MissingPileLevels : ""), ReadAs(column, blank));     // #1911
                foreach (var (value, rule) in unreadable)
                {
                    Assert.Equal(header + ": NaN | platform: " + rule + " " + header + " 5 | core:" + (level ? " " + PileRules.ValueImpossible : ""),
                                 ReadAs(column, value));
                }
            }

            // The example's piles with one cell of the first changed: what reaches the core, what the platform reports on
            // the table, and the rules the core raises on that cell.
            string ReadAs(string column, object value)
            {
                object[][] rows = Example.Rows()[PileTables.Piles];
                rows[0][RebarXTables.CoreColumns(PileTables.Piles).ToList().IndexOf(column)] = value;
                TableSnapshot piles = Sheet.Read(RebarXTables.Piles, rows);
                PileInput input = PileInput.Read(Example.Workbook(piles));
                PileRow pile = input.Project.Piles.First();
                double? read = column == PileTables.X ? pile.X : column == PileTables.Y ? pile.Y : column == PileTables.CutOff ? pile.CutOff : pile.Toe;
                IEnumerable<string> core = PileSchedule.Build(input.Project).Issues
                    .Where(i => i.Cells.Any(c => c.Table == PileTables.Piles && c.Row == 0 && c.Column == column)).Select(i => i.RuleId);

                string shown = read == null ? "not given" : double.IsNaN(read.Value) ? "NaN" : read.Value.ToString(CultureInfo.InvariantCulture);
                return RebarXTables.HeaderOf(PileTables.Piles, column) + ": " + shown
                       + " | platform:" + string.Concat(piles.Problems.Select(p => " " + p.RuleId + " " + p.Header + " " + p.SheetRow))
                       + " | core:" + string.Concat(core.Select(rule => " " + rule));
            }
        }

        /// <summary>
        /// Each of the Settings row's numbers is read from its own cell. Every other read types the same 60 in all three laps,
        /// so a lap read from another lap's cell would pass them all (#335's re-review, T2).
        /// </summary>
        [Fact]
        public void Each_preferences_number_is_read_from_its_own_cell()
        {
            IReadOnlyList<string> core = RebarXTables.CoreColumns(PileTables.Settings);
            object[] row = Example.SettingsRow();
            row[core.ToList().IndexOf(PileTables.StockLength)] = 11000.0;
            row[core.ToList().IndexOf(PileTables.LapLongitudinal)] = 40.0;
            row[core.ToList().IndexOf(PileTables.LapSpiral)] = 50.0;
            row[core.ToList().IndexOf(PileTables.LapRing)] = 60.0;
            row[core.ToList().IndexOf(PileTables.MinClearSpacing)] = 90.0;

            PilePreferences settings = PileInput.Read(Example.Workbook(Example.Settings(row))).Project.Preferences;

            Assert.Equal(new[] { 11000.0, 40.0, 50.0, 60.0, 90.0 },
                         new[] { settings.StockLength, settings.LapLongitudinal, settings.LapSpiral, settings.LapRing, settings.MinClearSpacing });
        }

        /// <summary>
        /// A cell names its table as the read found it, for a row and for a row the read does not hold; only a table the
        /// read lacks is named as it is created.
        /// </summary>
        [Fact]
        public void A_cell_names_its_table_as_the_read_found_it()
        {
            TableSnapshot types = Sheet.ReadNamed(RebarXTables.PileTypes, "Table3", Example.Rows()[PileTables.Types]);
            PileInput input = PileInput.Read(Example.Workbook(types));

            Assert.Equal("PileTypes Table3 5 'P1' Diameter", Describe(input.Find(new SourceRef(PileTables.Types, 0, PileTables.Diameter))));
            Assert.Equal("PileTypes Table3 0 null Diameter", Describe(input.Find(new SourceRef(PileTables.Types, 99, PileTables.Diameter))));
            Assert.Equal("PileTypes RebarX_PileTypes 0 null Diameter",
                         Describe(PileInput.Read(Sheet.Workbook()).Find(new SourceRef(PileTables.Types, 0, PileTables.Diameter))));
        }

        [Fact]
        public void A_column_the_table_lacks_reads_as_blank_cells()
        {
            object[] headers = { "Type", "Diameter", "Cover", "Pile count", "Bottom cover", "CSL tube count", "Test pile" };
            TableSnapshot types = Sheet.ReadUnder(RebarXTables.PileTypes, headers, Sheet.Row("P1", 1200, 75, 24));
            PileTypeRow type = PileInput.Read(Sheet.Workbook(types)).Project.Types.Single();

            Assert.True(double.IsNaN(type.CageLength));
            Assert.Equal(TableRuleIds.MissingHeader + " Cage length", string.Join("; ", types.Problems.Select(p => p.RuleId + " " + p.Header)));
        }

        [Fact]
        public void A_table_the_read_lacks_is_empty_and_its_cells_name_their_table_and_column_with_no_row()
        {
            PileInput input = PileInput.Read(Sheet.Workbook());

            Assert.Empty(input.Project.Types);
            Assert.Empty(input.Project.Longitudinal);
            Assert.Empty(input.Project.Spiral);
            Assert.Empty(input.Project.Rings);
            Assert.Empty(input.Project.Piles);
            Assert.Empty(input.Project.Caps);
            Assert.True(double.IsNaN(input.Project.Preferences.StockLength));
            Assert.All(Options.All.Keys, option => Assert.Equal(0, Options.Of(input.Project.Preferences, option)));
            Assert.Equal("Settings RebarX_Settings 0 null Stock length", Describe(input.Find(new SourceRef(PileTables.Settings, 0, PileTables.StockLength))));
            Assert.Equal("Piles RebarX_Piles 0 null null", Describe(input.Find(new SourceRef(PileTables.Piles, -1, null))));
        }

        [Fact]
        public void A_preferences_table_without_its_row_gives_blank_numbers_and_the_recommended_options()
        {
            TableSnapshot settings = Sheet.Read(RebarXTables.Settings);
            PileInput input = PileInput.Read(Sheet.Workbook(settings));

            Assert.True(double.IsNaN(input.Project.Preferences.LapLongitudinal));
            Assert.All(Options.All.Keys, option => Assert.Equal(0, Options.Of(input.Project.Preferences, option)));
            Assert.Equal(TableRuleIds.WrongRowCount, settings.Problems.Single().RuleId);
            Assert.Equal("Settings RebarX_Settings 0 null Longitudinal lap",
                         Describe(input.Find(new SourceRef(PileTables.Settings, 0, PileTables.LapLongitudinal))));
        }

        [Fact]
        public void A_preferences_table_of_two_rows_is_read_from_its_first()
        {
            TableSnapshot settings = Example.Settings(Sheet.Row(12000, 60, 60, 60, 100), Sheet.Row(6000, 40, 40, 40, 50));
            PileInput input = PileInput.Read(Sheet.Workbook(settings));

            Assert.Equal(12000, input.Project.Preferences.StockLength);
            Assert.Equal(TableRuleIds.WrongRowCount, settings.Problems.Single().RuleId);
            Assert.Equal("Settings RebarX_Settings 5 '' Stock length", Describe(input.Find(new SourceRef(PileTables.Settings, 0, PileTables.StockLength))));
        }

        [Fact]
        public void A_cell_names_its_whole_row_or_table_and_nothing_the_tables_do_not_hold()
        {
            PileInput input = PileInput.Read(Example.Workbook());

            Assert.Null(input.Find(SourceRef.None));
            Assert.Equal("LongitudinalZones RebarX_LongitudinalZones 0 null null", Describe(input.Find(new SourceRef(PileTables.Longitudinal, -1, null))));
            Assert.Equal("LongitudinalZones RebarX_LongitudinalZones 6 'P1 / 2' null", Describe(input.Find(new SourceRef(PileTables.Longitudinal, 1, null))));
            Assert.Equal("LongitudinalZones RebarX_LongitudinalZones 0 null Length", Describe(input.Find(new SourceRef(PileTables.Longitudinal, 2, PileTables.To))));
            Assert.Throws<KeyNotFoundException>(() => input.Find(new SourceRef("Types", 0, null)));
            Assert.Throws<KeyNotFoundException>(() => input.Find(new SourceRef(PileTables.Types, 0, PileTables.Pitch)));
            Assert.Throws<ArgumentNullException>(() => PileInput.Read(null));
        }

        /// <summary>
        /// The core cites only cells the tables hold. Each column of each table is left blank in turn in the example's
        /// first row, and every cell of every issue the core raises is found.
        /// </summary>
        [Fact]
        public void Every_cell_the_core_cites_is_a_cell_of_the_tables()
        {
            var rules = new HashSet<string>();
            foreach (TableSchema table in RebarXTables.All)
            {
                for (int column = 0; column < table.Columns.Count; column++)
                {
                    object[][] rows = Example.Rows()[table.TableId];
                    // A column past the example's row, such as the drawing sheet's (#1188), is blank already, and so is a
                    // table the example leaves empty, such as the sheet's blocks' (#1264).
                    if (rows.Length > 0 && column < rows[0].Length) rows[0][column] = null;
                    PileInput input = PileInput.Read(Example.Workbook(Sheet.Read(table, rows)));

                    foreach (Issue issue in PileSchedule.Build(input.Project).Issues)
                    {
                        foreach (SourceRef source in issue.Cells)
                        {
                            InputCell cell = input.Find(source);
                            Assert.True(cell.SheetRow > 0 || source.Row < 0, Show.Issue(issue));
                            Assert.Equal(source.Column == null, cell.Header == null);
                        }
                        rules.Add(issue.RuleId);
                    }
                }
            }

            // Blank cells reach V-01 and the marks' rules, so the test cannot pass by finding no issue.
            Assert.Superset(new HashSet<string> { PileRules.ValueImpossible, PileRules.TypeWithoutMark, PileRules.PileWithoutMark }, rules);
        }

        // ---- R1b: the concept page's input levels (#310, "Amended 2026-12-15 by the concept page") ------------------

        /// <summary>
        /// The owner's answer «المشروع، ويغيّره النوع» (#310 issuecomment-7747486697): the cover is set once in Settings,
        /// and a type that leaves its own blank takes it. The project read so schedules as the same project with the cover
        /// typed in the type.
        /// </summary>
        [Fact]
        public void A_type_whose_cover_is_blank_takes_the_cover_in_settings()
        {
            TableSnapshot types = Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, null, 18000, 24));
            PileInput input = PileInput.Read(Example.Workbook(types));

            Assert.Null(input.Project.Types.Single().Cover);
            Assert.Equal(75, input.Project.Preferences.Cover);
            Assert.Empty(types.Problems);
            Assert.Equal(Show.Schedule(PileSchedule.Build(Example.InCode())), Show.Schedule(PileSchedule.Build(input.Project)));
        }

        [Fact]
        public void A_type_whose_cover_is_typed_keeps_it_over_the_one_in_settings()
        {
            TableSnapshot types = Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 50, 18000, 24));
            PileSchedule schedule = PileSchedule.Build(PileInput.Read(Example.Workbook(types)).Project);

            // The spiral's inside diameter: 1200 - 2 x 50 - 2 x 12, the 50 being the type's own.
            Assert.Equal(1076.0, schedule.Types.Single().SpiralInsideDiameter);
        }

        /// <summary>
        /// The bars' projection into the pile cap (#788): typed, it reaches the core as typed, and the example's bars that
        /// reach the cut-off start 40 bar diameters above it. A blank passes NaN for the calculated Ld.
        /// </summary>
        [Fact]
        public void A_typed_projection_reaches_the_core_and_a_blank_uses_development_length()
        {
            int column = RebarXTables.CoreColumns(PileTables.Settings).ToList().IndexOf(PileTables.Projection);
            object[] typed = Example.SettingsRow();
            typed[column] = 40;
            PileInput projected = PileInput.Read(Example.Workbook(Example.Settings(typed)));
            object[] empty = Example.SettingsRow();
            empty[column] = null;
            PileInput blank = PileInput.Read(Example.Workbook(Example.Settings(empty)));

            Assert.Equal(40, projected.Project.Preferences.Projection);
            Assert.True(double.IsNaN(blank.Project.Preferences.Projection));
            Assert.All(PileSchedule.Build(projected.Project).Types.Single().Placements.Where(b => b.Role == BarRole.Longitudinal),
                       bar => Assert.Equal(-1000.0, bar.From));
            var automatic = PileSchedule.Build(blank.Project);
            Assert.Equal(-1128, automatic.Types.Single().Lines.First().Bars.First().From);
            Assert.Equal("1128", Assert.Single(automatic.Issues, i => i.RuleId == PileRules.AutomaticProjection).Data["length"]);
        }

        [Theory]
        [InlineData("mm", 750, 750)]
        [InlineData("d", 40, 1000)]
        [InlineData(null, 40, 1000)]
        public void Projection_units_are_separate_from_the_number(string unit, double value, double extension)
        {
            object[] row = Example.SettingsRow();
            var fields = RebarXTables.CoreColumns(PileTables.Settings).ToList();
            Array.Resize(ref row, fields.Count);
            row[fields.IndexOf(PileTables.Projection)] = value;
            row[fields.IndexOf(PileTables.ProjectionUnit)] = unit;
            var input = PileInput.Read(Example.Workbook(Example.Settings(row)));
            var schedule = PileSchedule.Build(input.Project);
            Assert.Equal(-extension, schedule.Types.Single().Placements.Where(b => b.Role == BarRole.Longitudinal).Min(b => b.From));
        }

        [Theory]
        [InlineData("At lower cage start", 8800, 1, 67.3)]
        [InlineData("At zone top", 10000, 1, 67.3)]
        [InlineData("One lap above", 8080, 2, 51.4)]
        public void Added_bars_can_match_the_lower_cage_from_settings(string option, double start, int pieces, double lapGap)
        {
            object[] row = Example.SettingsRow();
            var fields = RebarXTables.CoreColumns(PileTables.Settings).ToList();
            Array.Resize(ref row, fields.Count);
            row[fields.IndexOf(PileTables.LapSections)] = "Where needed";
            row[fields.IndexOf(PileTables.AddedBarsStart)] = option;
            row[fields.IndexOf(PileTables.Projection)] = 40;
            var input = PileInput.Read(Example.Workbook(Example.Settings(row),
                Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1000, 100, 18000, 24)),
                Sheet.Read(RebarXTables.LongitudinalZones, Sheet.Row("P1", 1, 10000, 10, 32), Sheet.Row("P1", 2, 8000, 14, 32)),
                Sheet.Read(RebarXTables.SpiralZones, Sheet.Row("P1", 1, 18000, 16, 150))));
            var schedule = PileSchedule.Build(input.Project);
            var type = Assert.Single(schedule.Types);
            Assert.Equal(10000, type.LongitudinalZones[1].From);
            Assert.Equal(14, type.Lines.Count);
            Assert.All(type.Lines.Skip(10), line =>
            {
                Assert.Equal(pieces, line.Bars.Count);
                Assert.Equal(start, line.Bars.First().From);
                Assert.Equal(18000, line.Bars.Last().To);
            });
            var lap = Assert.Single(schedule.Issues, i => i.RuleId == PileRules.ClearSpacing && i.Data.ContainsKey("lap"));
            Assert.Equal(lapGap, double.Parse(lap.Data["clear"], System.Globalization.CultureInfo.InvariantCulture), 1);
            if (option == "At lower cage start")
            {
                Assert.All(type.Lines, line => Assert.Equal(9200, line.Bars.Last().To - line.Bars.Last().From));
                Assert.Equal(9760, Assert.Single(mbi.rebarx.ui.drawing.PileSections.CutsOf(type), c => c.AtLap).At);
            }
        }

        [Theory]
        [InlineData("Yes")]
        [InlineData("No")]
        [InlineData(null)]
        public void UnrecognizedOldLapHeaderUsesDefault(string typed)
        {
            var headers = RebarXTables.Settings.Columns.Select(c => c.Header).Where(h => h != "Cage sections").ToArray();
            int index = Array.IndexOf(headers, "Lap sections");
            headers[index] = "Show lap sections";
            var row = Example.SettingsRow();
            Array.Resize(ref row, headers.Length);
            row[index] = typed;
            var settings = Sheet.ReadUnder(RebarXTables.Settings, headers, row);
            var preferences = PileInput.Read(Example.Workbook(settings)).Project.Preferences;
            Assert.Equal(LapSections.None, preferences.LapSections);
            Assert.Equal(CageSections.EveryCage, preferences.CageSections);
        }

        [Theory]
        [InlineData(null, null, 2, 0)]
        [InlineData("Every cage", "None", 2, 0)]
        [InlineData("Same steel once", "Where needed", 1, 0)]
        [InlineData("Same steel once", "Every lap", 2, 1)]
        [InlineData("Every cage", "Every lap", 3, 1)]
        [InlineData("unknown", "unknown", 2, 0)]
        public void SectionChoices(string cages, string laps, int expected, int atLap)
        {
            var fields = RebarXTables.CoreColumns(PileTables.Settings).ToList();
            Assert.Contains("CageSections", fields);
            var row = SettingsWith("CageSections", cages);
            row[fields.IndexOf("LapSections")] = laps;
            var book = Example.Workbook(Example.Settings(row),
                Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1500, 100, 18000, 24)),
                Sheet.Read(RebarXTables.LongitudinalZones, Sheet.Row("P1", 1, 18000, 10, 25)),
                Sheet.Read(RebarXTables.SpiralZones, Sheet.Row("P1", 1, 18000, 16, 150)));
            var type = Assert.Single(PileSchedule.Build(PileInput.Read(book).Project).Types);
            var cuts = mbi.rebarx.ui.drawing.PileSections.CutsOf(type);
            Assert.Equal(expected, cuts.Count);
            Assert.Equal(atLap, cuts.Count(c => c.AtLap));
            Assert.Equal(type.Laps.First().From / 2, cuts.First().At);
        }

        [Theory]
        [InlineData(null, 2)]
        [InlineData("Where needed", 3)]
        [InlineData("Every lap", 3)]
        [InlineData("None", 2)]
        public void Lap_detail_switch_only_changes_the_drawing(string choice, int sections)
        {
            var fields = RebarXTables.CoreColumns(PileTables.Settings).ToList();
            Assert.Contains(PileTables.LapSections, fields);
            object[] row = Example.SettingsRow();
            Array.Resize(ref row, fields.Count);
            row[fields.IndexOf(PileTables.LapSections)] = choice;
            bool enabled = sections == 3;
            row[fields.IndexOf(PileTables.AddedBarsStart)] = "At zone top";
            row[fields.IndexOf(PileTables.Projection)] = 40;
            var input = PileInput.Read(Example.Workbook(Example.Settings(row),
                Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1000, 100, 18000, 24)),
                Sheet.Read(RebarXTables.LongitudinalZones, Sheet.Row("P1", 1, 10000, 10, 32), Sheet.Row("P1", 2, 8000, 14, 32)),
                Sheet.Read(RebarXTables.SpiralZones, Sheet.Row("P1", 1, 18000, 16, 150))));
            var schedule = PileSchedule.Build(input.Project);
            var type = Assert.Single(schedule.Types);
            Assert.Equal(24, type.Lines.Sum(l => l.Bars.Count));
            Assert.Equal(2, schedule.Issues.Count(i => i.RuleId == PileRules.ClearSpacing));
            var cuts = mbi.rebarx.ui.drawing.PileSections.CutsOf(type);
            Assert.Equal(sections, cuts.Count);
            Assert.Equal(enabled, input.Project.Preferences.LapSections != LapSections.None);
            Assert.Equal(enabled ? new[] { "A", "B", "C" } : new[] { "A", "B" }, cuts.Select(c => c.Letter));
            Assert.Equal(enabled, cuts.Any(c => c.AtLap));
        }

        [Theory]
        [InlineData(null, 100, true)]
        [InlineData(20, 100, false)]
        [InlineData(25, 100, true)]
        [InlineData(20, 105, true)]
        [InlineData(0, 100, true)]
        public void Maximum_aggregate_size_relaxes_only_the_default_minimum_at_a_lap(int? aggregate, int minimum, bool warns)
        {
            var fields = RebarXTables.CoreColumns(PileTables.Settings).ToList();
            Assert.Contains(PileTables.MaxAggregateSize, fields);
            object[] row = Example.SettingsRow();
            Array.Resize(ref row, fields.Count);
            row[fields.IndexOf(PileTables.MaxAggregateSize)] = aggregate;
            row[fields.IndexOf(PileTables.MinClearSpacing)] = minimum;
            row[fields.IndexOf(PileTables.Projection)] = 40;
            var input = PileInput.Read(Example.Workbook(Example.Settings(row),
                Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 100, 18000, 24)),
                Sheet.Read(RebarXTables.LongitudinalZones, Sheet.Row("P1", 1, 18000, 20, 25))));
            var schedule = PileSchedule.Build(input.Project);
            Assert.Equal(123.8, schedule.Types.Single().Zones[0].ClearSpacing.Value, 1);
            var findings = schedule.Issues.Where(i => i.RuleId == PileRules.ClearSpacing).ToList();
            Assert.Equal(warns ? 1 : 0, findings.Count);
            if (warns) Assert.Equal("pairs", findings.Single().Data["lap"]);
        }

        [Theory]
        [InlineData("40d")]
        [InlineData("40Ø")]
        [InlineData("750 mm")]
        public void Text_in_projection_warns_without_parsing_the_suffix(string typed)
        {
            object[] row = Example.SettingsRow();
            row[RebarXTables.CoreColumns(PileTables.Settings).ToList().IndexOf(PileTables.Projection)] = typed;
            TableSnapshot settings = Example.Settings(row);
            var problem = Assert.Single(settings.Problems);
            Assert.True(problem.IsWarning);
            Assert.Equal(Severity.Warning, Assert.Single(TableFindings.Of(settings, null)).Severity);
            Assert.Contains("0 mm", problem.Message);
            var input = PileInput.Read(Example.Workbook(settings));
            Assert.Equal(0, input.Project.Preferences.Projection);
            Assert.Equal(0, PileSchedule.Build(input.Project).Types.Single().Placements.Where(b => b.Role == BarRole.Longitudinal).Min(b => b.From));
        }

        /// <summary>
        /// The embedment of the piles' heads in their caps (#788): typed, it reaches the core as typed, and a type under a cap
        /// takes it; blank, it reaches the core as NaN, which is none.
        /// </summary>
        [Fact]
        public void The_embedment_typed_in_settings_reaches_the_core_and_a_blank_one_is_none()
        {
            int column = RebarXTables.CoreColumns(PileTables.Settings).ToList().IndexOf(PileTables.Embedment);
            object[] typed = Example.SettingsRow();
            typed[column] = 75;
            PileInput embedded = PileInput.Read(Example.Workbook(Example.Settings(typed)));
            PileInput blank = PileInput.Read(Example.Workbook());

            Assert.Equal(75, embedded.Project.Preferences.Embedment);
            Assert.True(double.IsNaN(blank.Project.Preferences.Embedment));
            Assert.Equal(75.0, PileSchedule.Build(embedded.Project).Types.Single().Cap.Embedment);
            Assert.Equal(0.0, PileSchedule.Build(blank.Project).Types.Single().Cap.Embedment);
        }

        /// <summary>
        /// Bars past a zone change (#1500): each choice reaches the core as its number, and the length typed beside it as
        /// typed; blank, the option is None, the zone's end (#1494), and the length NaN.
        /// </summary>
        [Theory]
        [InlineData("One lap", null, BarsPastZoneChange.OneLap, double.NaN)]
        [InlineData("Typed length", 500.0, BarsPastZoneChange.TypedLength, 500.0)]
        [InlineData(null, null, BarsPastZoneChange.None, double.NaN)]
        public void Bars_past_a_zone_change_reach_the_core_with_their_length(string choice, double? length, BarsPastZoneChange read,
                                                                             double readLength)
        {
            PileInput input = PileInput.Read(Example.Workbook(Example.Settings(FullSettings(
                (PileTables.BarsPastZoneChange, choice), (PileTables.BarsPastZoneChangeLength, length)))));

            Assert.Equal(read, input.Project.Preferences.BarsPastZoneChange);
            if (double.IsNaN(readLength)) Assert.True(double.IsNaN(input.Project.Preferences.BarsPastZoneChangeLength));
            else Assert.Equal(readLength, input.Project.Preferences.BarsPastZoneChangeLength);
        }

        /// <summary>
        /// The pile caps table and the piles' Cap (#788, the owner's «جدول Pile caps (مُوصى به)»): each cap row reaches the core
        /// in its place with its name and thickness, each pile with the cap it names as Excel shows it, and a type takes the
        /// thickness most of its piles stand under.
        /// </summary>
        [Fact]
        public void The_pile_caps_and_the_cap_each_pile_names_reach_the_core()
        {
            TableSnapshot caps = Sheet.Read(RebarXTables.Find(PileTables.Caps), Sheet.Row("PC1", 1500), Sheet.Row("PC2", "1800"), Sheet.Row(3, 2000));
            TableSnapshot piles = Sheet.Read(RebarXTables.Piles,
                Sheet.Row("A1", "P1", 1000, 2000, -2.5, -20.575, null, null, "PC1"),
                Sheet.Row("A2", "P1", 1003.6, 2000, -2.5, -20.575, null, null, 3),
                Sheet.Row("A3", "P1", 1007.2, 2000, -2.5, -20.575, null, null, null));
            PileInput input = PileInput.Read(Example.Workbook(caps, piles));

            Assert.Equal(new[] { "0 PC1 1500", "1 PC2 NaN", "2 3 2000" },
                         input.Project.Caps.Select(c => c.Row + " " + c.Cap + " " + c.Thickness.ToString(CultureInfo.InvariantCulture)));
            Assert.Equal(new[] { "PC1", "3", "" }, input.Project.Piles.Select(p => p.Cap));
            PileSchedule schedule = PileSchedule.Build(input.Project);
            Issue thickness = schedule.Issues.Single(i => i.RuleId == PileRules.ValueImpossible);
            Assert.Equal("PileCaps RebarX_PileCaps 6 'PC2' Thickness", Describe(input.Find(thickness.Cells.Single())));
            Issue differ = schedule.Issues.Single(i => i.RuleId == PileRules.CapThicknessesDiffer);
            Assert.Equal("Piles RebarX_Piles 5 'A1' Cap", Describe(input.Find(differ.Cells.First())));
            Assert.Equal(1500.0, schedule.Types.Single().Cap.Thickness);
        }

        /// <summary>A cover the type inherits is refused on its own cell, in Settings, not on the type's blank one.</summary>
        [Fact]
        public void An_inherited_cover_that_is_blank_is_refused_on_its_cell_in_settings()
        {
            object[] settings = Example.SettingsRow();
            settings[RebarXTables.CoreColumns(PileTables.Settings).ToList().IndexOf(PileTables.Cover)] = null;
            TableSnapshot types = Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, null, 18000, 24));
            PileInput input = PileInput.Read(Example.Workbook(Example.Settings(settings), types));

            Issue issue = Cutting.ButNotices(PileSchedule.Build(input.Project).Issues).Single();
            Assert.Equal(PileRules.ValueImpossible, issue.RuleId);
            Assert.Equal("Settings RebarX_Settings 5 '' Cover", Describe(input.Find(issue.Cells.Single())));
        }

        /// <summary>
        /// The owner's answer «من Piles إن وُجدت صفوف» (#310 issuecomment-7747486697): a type with rows in Piles is counted
        /// from them, so its Pile count may be left blank.
        /// </summary>
        [Fact]
        public void A_blank_pile_count_is_counted_from_the_piles_rows()
        {
            TableSnapshot types = Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, 18000, null));
            PileInput input = PileInput.Read(Example.Workbook(types));
            PileSchedule schedule = PileSchedule.Build(input.Project);

            Assert.Null(input.Project.Types.Single().Piles);
            Assert.Empty(types.Problems);
            Assert.Equal(Show.Schedule(PileSchedule.Build(Example.InCode())), Show.Schedule(schedule));
            Assert.Equal(24, schedule.Types.Single().Piles);
        }

        /// <summary>
        /// The owner's answer «وافق على «من» التلقائية» (#310 issuecomment-7747731959), and the concept page, which types a
        /// zone's Length alone (#508 issuecomment-7748971714): a zone's From and To are never typed. Its type's zones run
        /// down from the top of the cage in the order of their No., each starting where the one before it ended; another
        /// type's rows, and the order of the rows in the table, change nothing.
        /// </summary>
        [Fact]
        public void A_zones_from_and_to_are_summed_from_its_types_lengths_in_the_order_of_their_numbers()
        {
            TableSnapshot types = Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, 18000, 24), Sheet.Row("P2", 900, 75, 12000, 1));
            TableSnapshot longitudinal = Sheet.Read(RebarXTables.LongitudinalZones,
                Sheet.Row("P1", 2, 6000, 20, 25), Sheet.Row("P2", 1, 12000, 12, 20), Sheet.Row(" p1 ", 1, 4000, 20, 25), Sheet.Row("P1", 3, 8000, 10, 25));
            PileInput input = PileInput.Read(Example.Workbook(types, longitudinal));

            Assert.Equal(new[] { "P1 4000-10000", "P2 0-12000", " p1  0-4000", "P1 10000-18000" },
                         input.Project.Longitudinal.Select(z => z.Type + " " + z.From + "-" + z.To));
        }

        /// <summary>
        /// The platform's fingerprint of a table sorts its rows, so a sort changes nothing it sees (design 3.6.6). The zones'
        /// order is their No.'s, so a sort changes nothing the core sees either.
        /// </summary>
        [Fact]
        public void A_zone_table_sorted_another_way_schedules_as_before()
        {
            TableSnapshot longitudinal = Sheet.Read(RebarXTables.LongitudinalZones, Enumerable.Reverse(Example.Rows()[PileTables.Longitudinal]).ToArray());
            TableSnapshot spiral = Sheet.Read(RebarXTables.SpiralZones, Enumerable.Reverse(Example.Rows()[PileTables.Spiral]).ToArray());

            string inCode = Show.Schedule(PileSchedule.Build(Example.InCode()));
            string sorted = Show.Schedule(PileSchedule.Build(PileInput.Read(Example.Workbook(longitudinal, spiral)).Project));

            // An issue cites a row where the sheet holds it: the example's one, the K-06 of its run over a stock bar (#1447),
            // cites zone 2's To, the first row once the table is reversed.
            string zone2 = PileTables.Longitudinal + "[1]." + PileTables.To;
            Assert.Contains(zone2, inCode);
            Assert.Contains(PileTables.Longitudinal + "[0]." + PileTables.To, sorted);
            Assert.DoesNotContain(zone2, sorted);
            Assert.Equal(inCode, sorted.Replace(PileTables.Longitudinal + "[0]." + PileTables.To, zone2));
        }

        /// <summary>
        /// A No. that is blank or no number is the platform's finding on the key. The zone still reaches the core, after its
        /// type's numbered zones. Zones of one No., the platform's repeated key, are ordered by their contents, as the
        /// platform's fingerprint is, so that the rows' order in the table changes nothing (#512 architecture S1).
        /// </summary>
        [Fact]
        public void A_zone_whose_number_is_no_number_comes_after_its_types_numbered_zones()
        {
            TableSnapshot rings = Sheet.Read(RebarXTables.RingZones,
                Sheet.Row("P1", null, 8000, 20, 2000), Sheet.Row("P1", 1, 6000, 20, 2000), Sheet.Row("P1", 1, 4000, 20, 2000));
            PileInput input = PileInput.Read(Example.Workbook(rings));

            Assert.Equal(new[] { "10000-18000", "4000-10000", "0-4000" }, input.Project.Rings.Select(z => z.From + "-" + z.To));
            Assert.Equal(new[] { TableRuleIds.MissingKey, TableRuleIds.DuplicateKey, TableRuleIds.DuplicateKey },
                         rings.Problems.Select(p => p.RuleId).OrderBy(id => id == TableRuleIds.MissingKey ? 0 : 1));
        }

        /// <summary>
        /// Two zones of one No., or two without one, swapped in the table, still start and end where they did: the tie is
        /// broken by each row's cells, never by its place.
        /// </summary>
        [Theory]
        [InlineData(1, 1)]
        [InlineData(null, null)]
        [InlineData("x", "x")]
        public void Zones_of_one_number_swapped_in_the_table_start_and_end_where_they_did(object first, object second)
        {
            object[] a = Sheet.Row("P1", first, 6000, 20, 25), b = Sheet.Row("P1", second, 4000, 20, 25), c = Sheet.Row("P1", 2, 8000, 10, 25);
            var orders = new[] { new[] { a, b, c }, new[] { b, a, c }, new[] { c, b, a } };

            var seen = orders.Select(rows =>
            {
                PileInput input = PileInput.Read(Example.Workbook(Sheet.Read(RebarXTables.LongitudinalZones, rows)));
                return string.Join(", ", input.Project.Longitudinal
                    .Select(z => z.Count + "T" + z.Bar + " " + z.From + "-" + z.To).OrderBy(t => t, StringComparer.Ordinal));
            }).ToList();

            Assert.Single(seen.Distinct());
        }

        /// <summary>
        /// A Length past the cage limit is refused on its own cell, and ends no zone: the zone after it starts where the
        /// last one before it ended, so its own correct cells are not blamed (#512 quality 1).
        /// </summary>
        [Fact]
        public void A_length_past_the_cage_limit_is_refused_alone_and_the_zone_after_it_is_not()
        {
            TableSnapshot spiral = Sheet.Read(RebarXTables.SpiralZones,
                Sheet.Row("P1", 1, PileTables.MaxCageLength + 50000, 12, 100), Sheet.Row("P1", 2, 18000, 12, 150));
            PileInput input = PileInput.Read(Example.Workbook(spiral));

            Assert.Equal(new[] { 0.0, 0.0 }, input.Project.Spiral.Select(z => z.From));
            Assert.Equal(18000, input.Project.Spiral[1].To);
            Issue[] refused = PileSchedule.Build(input.Project).Issues.Where(i => i.RuleId == PileRules.ValueImpossible).ToArray();
            Assert.Equal(new[] { "SpiralZones RebarX_SpiralZones 5 'P1 / 1' Length" },
                         refused.SelectMany(i => i.Cells).Select(c => Describe(input.Find(c))).Distinct());
        }

        /// <summary>
        /// A Length of 0, or below it, ends no zone either: its To is refused on its own Length, and the zone after it
        /// starts at the end of the last one before it, which its From then cites.
        /// </summary>
        [Theory]
        [InlineData(0, "3000 3000")]
        [InlineData(-2000, "3000 1000")]
        public void A_length_of_zero_or_less_is_passed_over_by_the_zone_after_it(double length, string zone2)
        {
            TableSnapshot spiral = Sheet.Read(RebarXTables.SpiralZones,
                Sheet.Row("P1", 1, 3000, 12, 100), Sheet.Row("P1", 2, length, 12, 100), Sheet.Row("P1", 3, 15000, 12, 150));
            PileInput input = PileInput.Read(Example.Workbook(spiral));

            Assert.Equal(new[] { "0 3000", zone2, "3000 18000" },
                         input.Project.Spiral.Select(z => z.From.ToString(CultureInfo.InvariantCulture) + " " + z.To.ToString(CultureInfo.InvariantCulture)));
            Assert.Equal("SpiralZones RebarX_SpiralZones 5 'P1 / 1' Length",
                         Describe(input.Find(new SourceRef(PileTables.Spiral, 2, PileTables.From))));
            Assert.Equal("SpiralZones RebarX_SpiralZones 6 'P1 / 2' Length",
                         Describe(input.Find(new SourceRef(PileTables.Spiral, 1, PileTables.To))));
        }

        /// <summary>
        /// A Length that is no number ends no zone: the zone after it starts where the last number before it ended. That
        /// zone's To is refused, on its Length, and the zone after it is not refused again for it.
        /// </summary>
        [Fact]
        public void A_length_that_is_no_number_is_passed_over_by_the_zone_after_it()
        {
            TableSnapshot spiral = Sheet.Read(RebarXTables.SpiralZones,
                Sheet.Row("P1", 1, 3000, 12, 100), Sheet.Row("P1", 2, "x", 12, 100), Sheet.Row("P1", 3, 15000, 12, 150));
            PileInput input = PileInput.Read(Example.Workbook(spiral));

            Assert.Equal(new[] { "0 3000", "3000 NaN", "3000 18000" },
                         input.Project.Spiral.Select(z => z.From.ToString(CultureInfo.InvariantCulture) + " " + z.To.ToString(CultureInfo.InvariantCulture)));
            Issue refused = PileSchedule.Build(input.Project).Issues.Single(i => i.RuleId == PileRules.ValueImpossible);
            Assert.Equal("SpiralZones RebarX_SpiralZones 6 'P1 / 2' Length", Describe(input.Find(refused.Cells.Single())));
        }

        /// <summary>
        /// The core still knows each zone's From and To, and may cite them. The tables hold neither, so each is the Length
        /// it came from: a To is its own zone's Length, and a From the Length of the zone before it by No., wherever that
        /// row stands. The first zone's From, the top of the cage, comes from no cell and names its row.
        /// </summary>
        [Fact]
        public void A_from_or_to_the_core_cites_is_the_length_it_came_from()
        {
            TableSnapshot longitudinal = Sheet.Read(RebarXTables.LongitudinalZones, Enumerable.Reverse(Example.Rows()[PileTables.Longitudinal]).ToArray());
            PileInput input = PileInput.Read(Example.Workbook(longitudinal));

            Assert.Equal("LongitudinalZones RebarX_LongitudinalZones 6 'P1 / 1' Length",
                         Describe(input.Find(new SourceRef(PileTables.Longitudinal, 0, PileTables.From))));
            Assert.Equal("LongitudinalZones RebarX_LongitudinalZones 5 'P1 / 2' Length",
                         Describe(input.Find(new SourceRef(PileTables.Longitudinal, 0, PileTables.To))));
            Assert.Equal("LongitudinalZones RebarX_LongitudinalZones 6 'P1 / 1' null",
                         Describe(input.Find(new SourceRef(PileTables.Longitudinal, 1, PileTables.From))));
            Assert.Equal("LongitudinalZones RebarX_LongitudinalZones 0 null null",
                         Describe(input.Find(new SourceRef(PileTables.Longitudinal, 9, PileTables.From))));
            Assert.Equal("LongitudinalZones RebarX_LongitudinalZones 0 null null",
                         Describe(input.Find(new SourceRef(PileTables.Longitudinal, -1, PileTables.From))));
        }

        /// <summary>
        /// Z-01 with typed lengths: no gap or overlap can be typed, so it is the lengths' sum against the cage. A sum short
        /// of the cage leaves its bottom uncovered, cited on the last zone's Length and the type's Cage length.
        /// </summary>
        [Fact]
        public void Lengths_that_fall_short_of_the_cage_leave_its_bottom_uncovered()
        {
            TableSnapshot longitudinal = Sheet.Read(RebarXTables.LongitudinalZones, Sheet.Row("P1", 1, 10000, 20, 25), Sheet.Row("P1", 2, 7000, 10, 25));
            PileInput input = PileInput.Read(Example.Workbook(longitudinal));

            Issue uncovered = PileSchedule.Build(input.Project).Issues.Single(i => i.RuleId == PileRules.ZonesDoNotCover);
            Assert.Equal(new[] { "LongitudinalZones RebarX_LongitudinalZones 6 'P1 / 2' Length", "PileTypes RebarX_PileTypes 5 'P1' Cage length" },
                         uncovered.Cells.Select(c => Describe(input.Find(c))));
        }

        /// <summary>
        /// A number in a kept drawing sheet cell reads as its text (#1188, reshaped -7891746058): the project's notes are
        /// read as a mark is, so 123 is the note "123".
        /// </summary>
        [Fact]
        public void A_number_in_a_title_block_cell_reads_as_its_text()
        {
            PileInput input = PileInput.Read(Example.Workbook(Example.Settings(FullSettings((RebarXTables.Notes, 123)))));

            Assert.Equal(new[] { "123" }, input.ProjectNotes);
        }

        /// <summary>An error in the notes cell, such as #N/A, reads blank: no note.</summary>
        [Fact]
        public void An_error_in_a_title_block_cell_reads_blank()
        {
            PileInput input = PileInput.Read(Example.Workbook(Example.Settings(FullSettings((RebarXTables.Notes, Sheet.Error(2042))))));

            Assert.Empty(input.ProjectNotes);
        }

        [Fact]
        public void No_settings_row_gives_a_blank_title_block_and_no_notes()
        {
            PileInput input = PileInput.Read(Example.Workbook(Sheet.Read(RebarXTables.Settings)));

            Assert.Empty(input.ProjectNotes);
        }

        /// <summary>
        /// A Settings table made before the drawing sheet's columns: the notes read as none, the core's values read as
        /// before, and the platform reports each missing column as a Warning alone, since every one of them is optional.
        /// </summary>
        [Fact]
        public void A_settings_table_without_the_new_columns_reads_blank()
        {
            object[] headers = RebarXTables.Settings.Columns.Select(c => (object)c.Header).ToArray();
            int embedment = RebarXTables.CoreColumns(PileTables.Settings).ToList().IndexOf(PileTables.Embedment);
            TableSnapshot settings = Sheet.ReadUnder(RebarXTables.Settings, headers.Take(embedment + 1).ToArray(), Example.SettingsRow());
            PileInput input = PileInput.Read(Example.Workbook(settings));

            Assert.Empty(input.ProjectNotes);
            Assert.Equal(12000, input.Project.Preferences.StockLength);
            Assert.Equal(new object[] { RebarXTables.HeaderOf(PileTables.Settings, RebarXTables.ProjectName),
                                        RebarXTables.HeaderOf(PileTables.Settings, RebarXTables.DrawnBy),
                                        RebarXTables.HeaderOf(PileTables.Settings, RebarXTables.CheckedBy),
                                        RebarXTables.HeaderOf(PileTables.Settings, RebarXTables.ApprovedBy),
                                        RebarXTables.HeaderOf(PileTables.Settings, RebarXTables.Notes),
                                        RebarXTables.HeaderOf(PileTables.Settings, RebarXTables.BarSizes),
                                        RebarXTables.HeaderOf(PileTables.Settings, PileTables.BottomCover),
                                        RebarXTables.HeaderOf(PileTables.Settings, PileTables.BarsPastZoneChange),
                                        RebarXTables.HeaderOf(PileTables.Settings, PileTables.BarsPastZoneChangeLength),
                                        RebarXTables.HeaderOf(PileTables.Settings, PileTables.BundleLapStagger),
                                        RebarXTables.HeaderOf(PileTables.Settings, PileTables.CslTubeDiameter),
                                        RebarXTables.HeaderOf(PileTables.Settings, PileTables.CslAboveCutOff),
                                        RebarXTables.HeaderOf(PileTables.Settings, PileTables.SpacerFewest),
                                        RebarXTables.HeaderOf(PileTables.Settings, PileTables.SpacerSpacing),
                                        RebarXTables.HeaderOf(PileTables.Settings, PileTables.OverCasting),
                                        RebarXTables.HeaderOf(PileTables.Settings, PileTables.PositionTolerance),
                                        RebarXTables.HeaderOf(PileTables.Settings, PileTables.VerticalityTolerance),
                                        RebarXTables.HeaderOf(PileTables.Settings, PileTables.ConcreteGrade),
                                        RebarXTables.HeaderOf(PileTables.Settings, PileTables.Slump),
                                        RebarXTables.HeaderOf(PileTables.Settings, PileTables.ConcreteMethod),
                                        RebarXTables.HeaderOf(PileTables.Settings, PileTables.ConcreteTests),
                                        RebarXTables.HeaderOf(PileTables.Settings, PileTables.SteelGrade),
                                        RebarXTables.HeaderOf(PileTables.Settings, PileTables.TestPileTitle),
                                        RebarXTables.HeaderOf(PileTables.Settings, PileTables.SettingOutPiles),
                                        RebarXTables.HeaderOf(PileTables.Settings, PileTables.CoordinateGrid),
                                        RebarXTables.HeaderOf(PileTables.Settings, PileTables.ProjectionUnit),
                                        RebarXTables.HeaderOf(PileTables.Settings, PileTables.MaxAggregateSize),
                                        RebarXTables.HeaderOf(PileTables.Settings, PileTables.LapSections),
                                        RebarXTables.HeaderOf(PileTables.Settings, PileTables.MaxLiftedCageLength),
                                        RebarXTables.HeaderOf(PileTables.Settings, PileTables.SpiralAtCageJoint),
                                        RebarXTables.HeaderOf(PileTables.Settings, PileTables.FullStockBars),
                                        RebarXTables.HeaderOf(PileTables.Settings, PileTables.DetailingReference),
                                        "Spiral into the pile cap", "Spiral height in the pile cap", "Spiral and rings 75 mm from head", "Legal owner",
                                        "Zone lengths",
                                        "Levels where cut-offs differ", "Cage sections", "Warning choices",
                                        "Drawing number prefix", "Document type", "Drawing title", "Scale", "Note choices", "PDF files", "CAD drawings", "CAD frame" },
                         headers.Skip(embedment + 1));
            Assert.Equal(39, settings.Problems.Count);
            Assert.False(RebarXTables.SeparatePdfs(input));
            Assert.False(RebarXTables.OneDrawing(input));
            Assert.False(RebarXTables.CompleteDrawings(input));
            Assert.True(input.Project.Preferences.TransverseBelowHead);
            Assert.False(input.Project.Preferences.SpiralIntoCap);
            Assert.True(double.IsNaN(input.Project.Preferences.SpiralIntoCapLength));
            Assert.Equal(FullStockBars.FromTop, input.Project.Preferences.FullStockBars);
            Assert.Equal(DetailingReference.Aci318Of2025, input.Project.Preferences.DetailingReference);
            Assert.Equal(VaryingLevels.HighestToLowest, input.Project.Preferences.VaryingLevels);
            Assert.Equal(ZoneLengths.BesideTheLine, input.Project.Preferences.ZoneLengths);
            Assert.Equal(SpiralAtCageJoint.Lap, input.Project.Preferences.SpiralAtCageJoint);
            Assert.True(double.IsNaN(input.Project.Preferences.MaxLiftedCageLength));
            Assert.Equal(LapSections.None, input.Project.Preferences.LapSections);
            Assert.True(double.IsNaN(input.Project.Preferences.MaxAggregateSize));
            Assert.Equal(ProjectionUnit.BarDiameters, input.Project.Preferences.ProjectionUnit);
            Assert.All(settings.Problems, p => Assert.True(PileInput.IsWarning(p), p.ToString()));
        }

        /// <summary>The project's notes (#681, the owner's answer on #610 step 6): each line of the cell is one note.</summary>
        [Fact]
        public void Each_line_of_project_notes_is_one_note()
        {
            PileInput input = PileInput.Read(Example.Workbook(Example.Settings(FullSettings((RebarXTables.Notes, "First note\nSecond note")))));

            Assert.Equal(new[] { "First note", "Second note" }, input.ProjectNotes);
        }

        /// <summary>
        /// Bottom cover (#1304): Settings' cell, or a type's own, reads as the core's value, and a blank one in Settings as NaN,
        /// which the core takes as 75 mm; P-05 then names the cell the bottom cover came from.
        /// </summary>
        [Fact]
        public void A_bottom_cover_is_read_and_P05_names_its_cell()
        {
            // An 18 m cage in 18 m piles: a blank Bottom cover, 75 mm, leaves it no room.
            TableSnapshot full = Sheet.Read(RebarXTables.Piles, Sheet.Row("P-01", "P1", 1000, 2000, -2.5, -20.5));
            PileInput blank = PileInput.Read(Example.Workbook(Example.Settings(FullSettings()), full));
            Assert.True(double.IsNaN(blank.Project.Preferences.BottomCover));
            Assert.Null(blank.Project.Types.Single().BottomCover);
            Issue inherited = PileSchedule.Build(blank.Project).Issues.First(i => i.RuleId == PileRules.LevelsDoNotHoldCage);
            Assert.Equal("Settings RebarX_Settings 5 '' Bottom cover", Describe(blank.Find(inherited.Cells.Last())));

            // A type's own wins, and its cell is named.
            TableSnapshot types = Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, 18000, 24, 50));
            PileInput own = PileInput.Read(Example.Workbook(Example.Settings(FullSettings((PileTables.BottomCover, 0))), types, full));
            Assert.Equal(0, own.Project.Preferences.BottomCover);
            Assert.Equal(50, own.Project.Types.Single().BottomCover);
            Issue typed = PileSchedule.Build(own.Project).Issues.First(i => i.RuleId == PileRules.LevelsDoNotHoldCage);
            Assert.Equal("PileTypes RebarX_PileTypes 5 'P1' Bottom cover", Describe(own.Find(typed.Cells.Last())));

            // Settings' typed 0 is no bottom cover: the cage may reach the toe, so no P-05.
            PileInput none = PileInput.Read(Example.Workbook(Example.Settings(FullSettings((PileTables.BottomCover, 0))), full));
            Assert.DoesNotContain(PileSchedule.Build(none.Project).Issues, i => i.RuleId == PileRules.LevelsDoNotHoldCage);
        }

        /// <summary>The example's Settings row as long as the table, with the cells given set by the core's column names.</summary>
        private static object[] FullSettings(params (string Column, object Value)[] cells)
        {
            List<string> columns = RebarXTables.CoreColumns(PileTables.Settings).ToList();
            object[] start = Example.SettingsRow();
            var row = new object[columns.Count];
            Array.Copy(start, row, start.Length);
            foreach (var cell in cells)
                row[columns.IndexOf(cell.Column)] = cell.Value;
            return row;
        }

        /// <summary>
        /// The example's Settings row with one cell typed; a column past the example's row, such as Bars past zone change
        /// (#1500), takes every column, with the example's Bottom cover of 0.
        /// </summary>
        private static object[] SettingsWith(string column, object value)
        {
            int at = RebarXTables.CoreColumns(PileTables.Settings).ToList().IndexOf(column);
            object[] row = Example.SettingsRow();
            if (at >= row.Length) row = FullSettings((PileTables.BottomCover, 0));
            row[at] = value;
            return row;
        }

        /// <summary>A cell as its table's id and Excel name, its sheet row, its key as a person reads it, and its header.</summary>
        private static string Describe(InputCell cell) => cell.TableId + " " + cell.ExcelName + " " + Place(cell.SheetRow, cell.Key, cell.Header);

        /// <summary>A platform finding as the same three: where a finding and a core issue meet.</summary>
        private static string Place(TableProblem problem) => Place(problem.SheetRow, problem.Key, problem.Header);

        private static string Place(InputCell cell) => Place(cell.SheetRow, cell.Key, cell.Header);

        private static string Place(int sheetRow, string key, string header)
            => sheetRow + " " + (key == null ? "null" : "'" + TableReading.DisplayKey(key) + "'") + " " + (header ?? "null");
    }
}
