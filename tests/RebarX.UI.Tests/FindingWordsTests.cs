using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// The words of the findings that warn and let the drawing go on, and of those that stop it where bars run into each other
    /// (#1839). Each test reads the example workbook with the cells its input changes, and compares every V-01, or every
    /// finding of its rule, as "Severity: title | line".
    /// </summary>
    public class FindingWordsTests
    {
        private static readonly string Minus = ((char)0x2212).ToString();

        // A value replaced: the words name the one typed and the one used.
        [Theory]
        [InlineData(PileTables.Longitudinal, PileTables.Count, 11.5, "Count is 11.5; 12 is used.", "It must be a whole number from 1 to 1,000. Correct Count in Longitudinal zones.")]
        [InlineData(PileTables.Settings, PileTables.MinClearSpacing, -5, "Minimum clear spacing is -5 mm; 100 mm is used.", "It must be 0 to 1,000 mm. Correct Minimum clear spacing in Settings.")]
        [InlineData(PileTables.Settings, PileTables.LapSpiral, -5, "Spiral lap is -5d; the code's lap is used, as for a blank cell.", "It must be 0 to 200d. Correct Spiral lap in Settings.")]
        [InlineData(PileTables.Settings, PileTables.MaxLiftedCageLength, 250000, "Maximum lifted cage length is 250,000 mm; the stock length is used, as for a blank cell.", "It must be 0 to 200,000 mm. Correct Maximum lifted cage length in Settings.")]
        [InlineData(PileTables.Settings, PileTables.StockLength, 12030, "Stock length is 12,030 mm; 12,025 mm is used.", "It goes in steps of 25 mm. Correct Stock length in Settings.")]
        [InlineData(PileTables.Settings, PileTables.StockLength, 0, "Stock length is 0 mm; 12,000 mm is used.", "It must be 1,000 to 30,000 mm. Correct Stock length in Settings.")]
        public void A_value_that_is_replaced_is_named_beside_the_one_used(string table, string column, object typed, string title, string detail)
            => Assert.Equal(new[] { Warning(title.Replace("-", Minus), detail) }, Of(PileRules.ValueImpossible, Put(table, 0, column, typed)));

        // A value nothing takes the place of: the words say what is left out.
        [Theory]
        [InlineData(PileTables.Rings, PileTables.Bar, 0, "Bar is 0 mm; it must be 4 to 60 mm.", "P1's rings are left out. Correct Bar in Ring zones.")]
        [InlineData(PileTables.Types, PileTables.Diameter, 0, "Diameter is 0 mm; it must be more than 0 and at most 10,000 mm.",
                    "P1's bars are left out. Correct Diameter in Pile types.")]
        public void A_value_nothing_takes_the_place_of_says_what_is_left_out(string table, string column, object typed, string title, string detail)
            => Assert.Equal(new[] { Warning(title, detail) }, Of(PileRules.ValueImpossible, Put(table, 0, column, typed)));

        [Fact]
        public void A_zone_s_wrong_length_is_named_as_typed()
            => Assert.Contains(Warning("Length is " + Minus + "3,000 mm; it must be more than 0.", "P1's spiral is left out. Correct Length in Spiral zones."),
                               Of(PileRules.ValueImpossible, Put(PileTables.Spiral, 0, RebarXTables.Length, -3000)));

        [Fact]
        public void A_pitch_not_more_than_its_bar_stops_the_drawings_and_keeps_the_schedule()
            => Assert.Equal(new[]
            {
                "Error: Pitch is 12 mm, not more than its 12 mm bar: the bars run into each other."
                + " | P1 has no drawings. Its bar schedule is still written. Correct Pitch in Spiral zones.",
            }, Of(PileRules.ValueImpossible, Put(PileTables.Spiral, 0, PileTables.Pitch, 12)));

        // H12 at 150 and H20 at 150 typed in metres (#1902): over its bar, but far under the least, which the words give.
        [Theory]
        [InlineData(PileTables.Spiral, PileTables.Pitch, 0.012, "Pitch is 0.15 mm; it must be 1 to 2,000 mm.", "P1's spiral is left out. Correct Pitch in Spiral zones.")]
        [InlineData(PileTables.Rings, PileTables.Spacing, 0.02, "Spacing is 0.15 mm; it must be 1 to 200,000 mm.", "P1's rings are left out. Correct Spacing in Ring zones.")]
        public void A_bar_and_its_spacing_typed_in_metres_leave_the_bars_out(string table, string column, double bar, string title, string detail)
            => Assert.Equal(new[] { Warning("Bar is " + bar.ToString(System.Globalization.CultureInfo.InvariantCulture) + " mm; it is used as typed.",
                                            "It must be 4 to 60 mm. Correct Bar in " + RebarXTables.Words(table) + "."), Warning(title, detail) },
                            Of(PileRules.ValueImpossible, Put(table, 0, PileTables.Bar, bar), Put(table, 0, column, 0.15)));

        [Fact]
        public void Main_bars_that_run_into_each_other_stop_the_drawings_and_close_ones_do_not()
        {
            // 200 bars of 25 mm round a 1,200 mm pile overlap; 40 stand under the 100 mm the Settings ask for.
            string[] over = Of(PileRules.ClearSpacing, Put(PileTables.Longitudinal, 0, PileTables.Count, 200));
            Assert.Contains(over, words => words.StartsWith("Error: P1's main bars run into each other", StringComparison.Ordinal)
                                           && words.EndsWith("| P1 has no drawings. Its bar schedule is still written. Type fewer or smaller bars: Count in Longitudinal zones.", StringComparison.Ordinal));

            string[] close = Of(PileRules.ClearSpacing, Put(PileTables.Longitudinal, 0, PileTables.Count, 40));
            Assert.NotEmpty(close);
            Assert.All(close, words => Assert.StartsWith("Warning: P1's main bars are ", words));
            Assert.All(close, words => Assert.EndsWith(" mm apart from 0 to 10,000 mm, under the least, 100 mm. | Concrete may not flow between them. Correct Count or Bar in Longitudinal zones, or Minimum clear spacing in Settings.",
                                                       words.Replace(" at the lap", "").Replace("from 8,500 to 10,000", "from 0 to 10,000")));
        }

        /// <summary>A lap in the pile cap stands above the cut-off: its levels are said so, never as a depth below nought (#825).</summary>
        [Theory]
        [InlineData("-1000", "600", "from 1,000 mm above the cut-off to 600 mm below it")]
        [InlineData("-1000", "-250.5", "from 1,000 to 250.5 mm above the cut-off")]
        [InlineData("-1000", "0", "from 1,000 mm above the cut-off down to it")]
        [InlineData("-1000", "0.01", "from 1,000 mm above the cut-off down to it")]
        [InlineData("-0.01", "600", "from 0 to 600 mm")]
        [InlineData("0", "600", "from 0 to 600 mm")]
        [InlineData("8500", "10000", "from 8,500 to 10,000 mm")]
        public void A_lap_above_the_cut_off_is_said_so(string from, string to, string where)
        {
            var data = new Dictionary<string, string>
            {
                ["type"] = "P1", ["from"] = from, ["to"] = to, ["count"] = "24", ["clear"] = "60", ["minimum"] = "100", ["lap"] = "pairs",
            };
            var issue = (Issue)typeof(Issue).GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic).Single()
                .Invoke(new object[] { PileRules.ClearSpacing, IssueSeverity.Warning, null, null, data });
            Assert.True(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2020, out string title, out _));
            Assert.Equal("P1's main bars are 60 mm apart at the lap " + where + ", under the least, 100 mm.", title);
        }

        /// <summary>
        /// The bars run into each other at a lap and are close beside it. The Error keeps its own words, and the close bars
        /// are named after it, in the window and in the summary of the bar schedule (#1904).
        /// </summary>
        [Fact]
        public void Close_bars_beside_ones_that_collide_do_not_contradict_the_error()
        {
            var crowded = new KeyValuePair<string, object[][]>(PileTables.Longitudinal, new[] { Sheet.Row("P1", 1, 18000, 56, 32) });
            string words = Assert.Single(Of(PileRules.ClearSpacing, crowded));
            Assert.StartsWith("Error: P1's main bars run into each other at the lap from ", words);
            Assert.Contains(" | P1 has no drawings. Its bar schedule is still written. Type fewer or smaller bars: Count in Longitudinal zones. P1's main bars are ", words);
            const string beside = " mm apart from 0 to 18,000 mm, under the least, 100 mm. Concrete may not flow between them. Correct Count or Bar in Longitudinal zones, or Minimum clear spacing in Settings";
            Assert.EndsWith(beside + ".", words);
            string line = Assert.Single(BbsSummary.Lines(BbsSchedule.Of(PileInput.Read(Workbook(crowded)))), l => l.Contains("run into each other"));
            Assert.Contains(beside, line);

            // Fewer bars are close in the zone and at its laps, and none collide: their line stays.
            string close = Assert.Single(Of(PileRules.ClearSpacing, new KeyValuePair<string, object[][]>(PileTables.Longitudinal, new[] { Sheet.Row("P1", 1, 18000, 32, 32) })));
            Assert.StartsWith("Warning: ", close);
            Assert.Contains(" apart at the lap from ", close);
            Assert.Contains(" | Concrete may not flow between them.", close);
        }

        /// <summary>
        /// 200 H40 bars run into each other, and their lap can't be cut from a 2,000 mm stock bar, so with no spiral and no rings
        /// nothing is in the bar schedule, and the Error does not say it is written (#1904).
        /// </summary>
        [Theory]
        [InlineData(false, " | P1 has no drawings and no bar schedule. Type fewer")]
        [InlineData(true, " | P1 has no drawings. Its bar schedule is still written. Type fewer")]
        public void Bars_that_collide_name_the_bar_schedule_only_where_there_is_one(bool spiral, string says)
        {
            var tables = new List<KeyValuePair<string, object[][]>>
            {
                Put(PileTables.Settings, 0, PileTables.StockLength, 2000),
                new KeyValuePair<string, object[][]>(PileTables.Longitudinal, new[] { Sheet.Row("P1", 1, 18000, 200, 40) }),
                new KeyValuePair<string, object[][]>(PileTables.Rings, new object[0][]),
            };
            if (!spiral) tables.Add(new KeyValuePair<string, object[][]>(PileTables.Spiral, new object[0][]));
            Assert.Contains(says, Assert.Single(Of(PileRules.ClearSpacing, tables.ToArray())));
            BbsSchedule bbs = BbsSchedule.Of(PileInput.Read(Workbook(tables.ToArray())));
            Assert.Equal(spiral, bbs.LeftOut.Count == 0);
            Assert.Contains(BbsSummary.Lines(bbs), l => l.Contains(says.Substring(3)));
        }

        /// <summary>
        /// A close-bars warning never says the bars are made as typed (#2918): bundles of 3 do not divide 32 bars, so single bars are used,
        /// and at a 1,400 mm stock length the bars are left out.
        /// </summary>
        [Theory]
        [InlineData(12000, 3)]
        [InlineData(1400, 1)]
        public void Close_bars_are_not_said_to_be_made_as_typed(int stock, int bundle)
        {
            var tables = new[]
            {
                Put(PileTables.Settings, 0, PileTables.StockLength, stock),
                new KeyValuePair<string, object[][]>(PileTables.Longitudinal, new[] { Sheet.Row("P1", 1, 18000, 32, 25, bundle) }),
            };
            string words = Assert.Single(Of(PileRules.ClearSpacing, tables));
            Assert.StartsWith("Warning: ", words);
            Assert.DoesNotContain("as typed", words);
            Assert.Contains(" | Concrete may not flow between them. Correct Count or Bar in Longitudinal zones, or Minimum clear spacing in Settings.", words);
            string[] close = BbsSummary.Lines(BbsSchedule.Of(PileInput.Read(Workbook(tables)))).Where(l => l.Contains(" mm apart from ")).ToArray();
            Assert.NotEmpty(close);
            Assert.All(close, line => Assert.DoesNotContain("as typed", line));
            Assert.All(close, line => Assert.Contains("Concrete may not flow between them.", line));
        }

        [Fact]
        public void A_small_spacing_shortfall_does_not_read_as_145_under_145()
        {
            var pairs = new KeyValuePair<string, object[][]>(PileTables.Longitudinal,
                new[] { Sheet.Row("P1", 1, 18000, 28, 32, 2) });
            string[] checks = Of(PileRules.ClearSpacing, pairs, Put(PileTables.Settings, 0, PileTables.MinClearSpacing, 145),
                Put(PileTables.Types, 0, PileTables.Cover, 100), Put(PileTables.Spiral, 0, PileTables.Bar, 16),
                Put(PileTables.Spiral, 1, PileTables.Bar, 16));
            Assert.Contains(checks, text => text.Contains("bundles are 144.96 mm apart") && text.Contains("under the least, 145 mm"));
        }

        [Fact]
        public void A_cage_with_no_room_stops_the_drawings()
        {
            string words = Assert.Single(Of(PileRules.NoRoom, Put(PileTables.Types, 0, PileTables.Cover, 500), Put(PileTables.Types, 0, PileTables.Diameter, 1000)));
            Assert.StartsWith("Error: P1 has no room for its cage: its bars run into each other. | P1 has no drawings, and its bars are left out.", words);
            Assert.EndsWith(" mm across. Correct Diameter or Cover in Pile types, or use smaller bars.", words);
        }

        [Fact]
        public void A_type_without_a_bar_s_zones_says_which_bars_are_left_out()
            => Assert.Equal(new[] { Warning("P1 has no spiral zones.", "P1's spiral is left out. No row says which bars to use. Add a row for P1 to Spiral zones.") }, Of(PileRules.NoZones, Without(PileTables.Spiral)));

        [Fact]
        public void A_short_cage_does_not_discard_the_spiral_and_rings_in_longer_zones()
            => Assert.Empty(Of(PileRules.NoZones, Put(PileTables.Types, 0, PileTables.CageLength, 9)));

        [Fact]
        public void A_cage_shorter_than_its_pile_is_wide_names_both_and_the_unit()
            => Assert.Equal(new[] { Warning("P1's cage is 9 mm long, shorter than the pile is wide, 1,200 mm.", "It looks typed in metres. Bar lengths follow the zones. Type it in mm: Cage length in Pile types.") },
                            Of(PileRules.CageShorterThanDiameter, Put(PileTables.Types, 0, PileTables.CageLength, 9)));

        [Fact]
        public void Ring_zones_that_end_before_the_first_ring_of_a_long_cage_do_not_blame_the_cage()
            => Assert.Equal(new[] { Warning("P1 has no rings: its ring zones end before the first ring, 75 mm down.", "Correct Length in Ring zones.") },
                            Of(PileRules.NoZones, Put(PileTables.Rings, 0, RebarXTables.Length, 50)));

        [Fact]
        public void A_short_cage_of_no_length_in_metres_is_not_said_to_be_in_metres()
            => Assert.Equal(new[] { Warning("P1's cage is 900 mm long, shorter than the pile is wide, 1,200 mm.",
                                            "Bar lengths follow the zones. Check Cage length in Pile types.") },
                            Of(PileRules.CageShorterThanDiameter, Put(PileTables.Types, 0, PileTables.CageLength, 900)));

        [Fact]
        public void Zones_past_the_cage_give_both_lengths_and_the_distance_past_the_toe()
            => Assert.Equal(new[] { Warning("P1's spiral zones add up to 19,000 mm, but its cage is 18,000 mm long.", "RebarX kept the zone lengths as entered, ending 1,000 mm past the cage bottom. The bars extend 925 mm past the toe of the shortest pile. Either length could be wrong. Check Cage length in Pile types and Length in Spiral zones.") },
                            Of(PileRules.ZonesDoNotCover, Put(PileTables.Spiral, 1, RebarXTables.Length, 16000)));

        [Fact]
        public void A_type_row_with_no_mark_or_a_mark_on_two_rows_says_what_becomes_of_it()
        {
            object[] row = Example.Rows()[PileTables.Types][0];
            object[] blank = (object[])row.Clone();
            blank[0] = null;
            Assert.Equal(new[] { Error("Row 6 of Pile types has no Type.", "A row with no Type is left out, as no zone can name it. Type its mark: Type in Pile types.") },
                         Of(TableRuleIds.MissingKey, new KeyValuePair<string, object[][]>(PileTables.Types, new[] { row, blank })));
            Assert.Equal(new[] { Error("Type P1 is on rows 5, 6 of Pile types.", "Its first row is used and the others are left out, as a mark names one type. Change the mark on the other rows.") },
                         Of(TableRuleIds.DuplicateKey, new KeyValuePair<string, object[][]>(PileTables.Types, new[] { row, row })));
        }

        [Fact]
        public void A_pile_and_a_zone_of_a_type_that_does_not_exist_are_left_out()
        {
            Assert.Equal(new[] { Warning("A zone names type P9, which Pile types does not hold.", "The zone is left out, as there is no such type to put it in. Correct its Type, or add P9 to Pile types.") },
                         Of(PileRules.UnknownType, Add(PileTables.Rings, "P9", 1, 18000, 20, 2000)));
            Assert.Equal(new[] { Warning("A pile names type P9, which Pile types does not hold.", "The pile is left out, as there is no such type to put it in. Correct its Type, or add P9 to Pile types.") },
                         Of(PileRules.UnknownType, Add(PileTables.Piles, "P99", "P9", 2000, 2000, -2.5, -20.575, null, "PC1")));
        }

        [Fact]
        public void A_lap_too_short_and_one_of_half_a_stock_bar_are_used_as_typed()
        {
            string[] tooShort = Of(PileRules.LapTooShort, Put(PileTables.Settings, 0, PileTables.LapSpiral, 1));
            Assert.All(tooShort, words => Assert.Matches("^Warning: P1's spiral lap is 12 mm, shorter than the least, [0-9,]+ mm. \\| It is used as typed, but too short a lap may not carry the bar's force. Correct Spiral lap in Settings.$", words));
            Assert.NotEmpty(tooShort);

            // 60 diameters of 25 mm are 1,500 mm: half a 3,000 mm stock bar, which can still be cut.
            string[] half = Of(PileRules.LapTooLong, Put(PileTables.Settings, 0, PileTables.StockLength, 3000));
            Assert.Contains(Warning("P1's main bar lap for H25 is 1,500 mm, half a 3,000 mm stock bar or more.", "That lap is used, but where bars lap, it takes much of the steel. Correct Longitudinal lap in Settings, or Stock length in Settings."), half);
        }

        [Fact]
        public void A_lap_no_stock_bar_can_hold_names_the_lap_used()
        {
            // 200 diameters of 25 mm are 5,000 mm, more than a 4,000 mm stock bar.
            string[] words = Of(PileRules.LapTooLong, Put(PileTables.Settings, 0, PileTables.StockLength, 4000), Put(PileTables.Settings, 0, PileTables.LapLongitudinal, 200));
            Assert.Contains(words, w => System.Text.RegularExpressions.Regex.IsMatch(w,
                "^Warning: P1's main bar lap for H25 is 5,000 mm, too long for a 4,000 mm stock bar; [0-9,]+ mm is used. \\| A lap must leave at least 300 mm of each stock bar, so the lap of a blank cell is used. Correct Longitudinal lap in Settings.$"));
        }

        /// <summary>K-01 keeps the ordinary replacement in the title and gives the longer lap before the stagger warning.</summary>
        [Fact]
        public void A_replaced_lap_beside_threes_names_both_lengths()
        {
            var zones = new KeyValuePair<string, object[][]>(PileTables.Longitudinal,
                new[] { Sheet.Row("P1", 1, 6000, 12, 40), Sheet.Row("P1", 2, 12000, 36, 32, 3) });
            string[] words = Of(PileRules.LapTooLong, zones, Put(PileTables.Settings, 0, PileTables.StockLength, 6000),
                Put(PileTables.Settings, 0, PileTables.LapLongitudinal, 150));
            Assert.Contains(Warning("P1's main bar lap for H40 is 6,000 mm, too long for a 6,000 mm stock bar; 2,400 mm is used.",
                "A lap must leave at least 300 mm of each stock bar, so the lap of a blank cell is used."
                + " Beside bundles of three it is 20 % longer, 2,880 mm."
                + " Where the stock bar is too short for the selected stagger, the bars in each bundle lap at one level."
                + " Correct Longitudinal lap in Settings."), words);
        }

        /// <summary>Only the second H40 zone laps beside threes. K-01 names the first.</summary>
        [Fact]
        public void A_later_zone_of_the_same_size_reports_the_longer_lap()
        {
            var zones = new KeyValuePair<string, object[][]>(PileTables.Longitudinal,
                new[] { Sheet.Row("P1", 1, 4000, 12, 40), Sheet.Row("P1", 2, 8000, 12, 32), Sheet.Row("P1", 3, 6000, 36, 40, 3) });
            string warning = Assert.Single(Of(PileRules.LapTooLong, zones, Put(PileTables.Settings, 0, PileTables.StockLength, 6000),
                Put(PileTables.Settings, 0, PileTables.LapLongitudinal, 150)));
            Assert.Contains("2,400 mm is used.", warning);
            Assert.Contains("Beside bundles of three it is 20 % longer, 2,880 mm.", warning);
            Assert.DoesNotContain("too long too", warning);
        }

        /// <summary>Each other replaced size speaks once, largest first, with only lengths actually cut.</summary>
        [Theory]
        [InlineData(150, "40 32", " H32's lap of 4,800 mm is too long too; 1,920 mm is used.")]
        [InlineData(200, "40 25 32 25", " H32's lap of 6,400 mm is too long too; 1,920 mm is used. H25's lap of 5,000 mm is too long too; 1,500 mm is used.")]
        [InlineData(150, "40 32 -32", " H32's lap of 4,800 mm is too long too; 1,920 mm is used, and 2,304 mm beside bundles of three.")]
        [InlineData(150, "40 -32", " Beside bundles of three it is 20 % longer, 2,880 mm. H32's lap of 4,800 mm is too long too; 2,304 mm is used.")]
        [InlineData(150, "40 25", "")]
        [InlineData(150, "-40 40", " Away from bundles of three it is 2,400 mm.")]
        [InlineData(150, "-40", "")]
        [InlineData(150, "-40 25", " Away from bundles of three it is 2,400 mm.")]
        [InlineData(150, "-40 40 32", " Away from bundles of three it is 2,400 mm. H32's lap of 4,800 mm is too long too; 1,920 mm is used.")]
        public void Other_replaced_laps_follow_the_named_lap(int typed, string sizes, string expected)
        {
            var rows = sizes.Split(' ').Select(int.Parse).Select((bar, i) =>
                Sheet.Row("P1", i + 1, 9000, bar < 0 ? 36 : 12, Math.Abs(bar), bar < 0 ? 3 : 1)).ToArray();
            var zones = new KeyValuePair<string, object[][]>(PileTables.Longitudinal, rows);
            var workbook = Workbook(zones, Put(PileTables.Settings, 0, PileTables.StockLength, 5000),
                Put(PileTables.Settings, 0, PileTables.LapLongitudinal, typed));
            var finding = Assert.Single(RebarXFindings.Of(workbook, CancellationToken.None).Findings, f => f.RuleId == PileRules.LapTooLong);
            Assert.Equal(TableEntities.Cell(PileTables.Settings, "", "Longitudinal lap"), finding.Subjects[0]);
            Assert.Equal(rows.Length + 2, finding.Subjects.Count);
            Assert.Equal(TableEntities.Cell(PileTables.Settings, "", "Stock length"), finding.Subjects[1]);
            string header = RebarXTables.HeaderOf(PileTables.Longitudinal, PileTables.Bar);
            for (int i = 1; i <= rows.Length; i++)
                Assert.Contains(TableEntities.Cell(PileTables.Longitudinal, "P1\u001f" + i, header), finding.Subjects);
            Assert.Contains("so the lap of a blank cell is used." + expected + (sizes.Contains("-") ? " Where" : " Correct"), finding.Detail);
        }

        /// <summary>K-01 explains why even the default lap leaves the main bars out.</summary>
        [Fact]
        public void A_stock_bar_too_short_for_the_default_lap_names_the_setting()
        {
            string[] words = Of(PileRules.LapTooLong, Put(PileTables.Settings, 0, PileTables.StockLength, 1500));
            Assert.Contains(words, w => w.EndsWith("P1's main bars are left out. A lap must leave at least 300 mm of each stock bar. Correct Stock length in Settings.", StringComparison.Ordinal));
        }

        [Fact]
        public void A_ring_longer_than_its_stock_bar_is_drawn_and_listed()
        {
            string words = Assert.Single(Of(PileRules.RingLongerThanStock, Put(PileTables.Settings, 0, PileTables.StockLength, 3500)));
            Assert.Matches("^Warning: P1's ring is [0-9,]+ mm long, longer than the 3,500 mm stock bar. \\| It is drawn and listed at that length, but can't be cut in one piece. Correct Stock length in Settings, or make the ring by other means.$", words);
        }

        [Fact]
        public void No_core_rule_of_this_rule_s_kind_is_shown_by_its_data()
        {
            // Every finding of every wrong value above reads as words: none starts with its table's Excel name.
            foreach (string column in RebarXTables.CoreColumns(PileTables.Settings))
            {
                if (RebarXTables.Spec(PileTables.Settings, column).Type != ColumnType.Number) continue;
                foreach (string words in Of(PileRules.ValueImpossible, Put(PileTables.Settings, 0, column, -7)))
                    Assert.DoesNotContain("RebarX_", words);
            }
        }

        private static string Error(string title, string detail) => "Error: " + title + " | " + detail;

        private static string Warning(string title, string detail) => "Warning: " + title + " | " + detail;

        // The findings of a rule, in words, of the example workbook with these tables in place of its own; two changes to one
        // table are both made.
        private static string[] Of(string rule, params KeyValuePair<string, object[][]>[] tables)
            => RebarXFindings.Of(Workbook(tables), CancellationToken.None).Findings.Where(f => f.RuleId == rule)
                             .Select(f => f.Severity + ": " + f.Title + " | " + f.Detail).ToArray();

        internal static WorkbookSnapshot Workbook(params KeyValuePair<string, object[][]>[] tables)
        {
            Dictionary<string, object[][]> own = Example.Rows();
            foreach (KeyValuePair<string, object[][]> table in tables)
            {
                object[][] now = own[table.Key], was = Example.Rows()[table.Key];
                own[table.Key] = table.Value.Length != was.Length ? table.Value
                    : table.Value.Select((row, r) => row.Select((cell, c) => r < was.Length && c < was[r].Length && Equals(cell, was[r][c]) && c < now[r].Length
                                                                                 ? now[r][c] : cell).ToArray()).ToArray();
            }
            return Example.Workbook(own.Select(t => Sheet.Read(RebarXTables.Find(t.Key), t.Value)).ToArray());
        }

        // The example's rows of a table with one cell changed, by the core's name of its column.
        internal static KeyValuePair<string, object[][]> Put(string table, int row, string column, object value)
        {
            object[][] rows = Example.Rows()[table];
            int at = RebarXTables.CoreColumns(table).ToList().IndexOf(column);
            Assert.True(at >= 0, column);
            if (rows[row].Length <= at) Array.Resize(ref rows[row], at + 1);
            rows[row][at] = value;
            return new KeyValuePair<string, object[][]>(table, rows);
        }

        internal static KeyValuePair<string, object[][]> Without(string table) => new KeyValuePair<string, object[][]>(table, new object[0][]);

        private static KeyValuePair<string, object[][]> Add(string table, params object[] row)
            => new KeyValuePair<string, object[][]>(table, Example.Rows()[table].Concat(new[] { row }).ToArray());
    }
}
