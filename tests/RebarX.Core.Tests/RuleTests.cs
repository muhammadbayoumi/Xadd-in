using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.rebarx.core;
using RebarX.Core.Tests.Support;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>Each rule of the v0.1 catalogue (<see cref="PileRules"/>): when it fires, what it points at, what it stops.</summary>
    public class RuleTests
    {
        private static double Number(Issue issue, string key)
        {
            return double.Parse(issue.Data[key], CultureInfo.InvariantCulture);
        }

        private static OutputKind Kind(BarRole role)
        {
            return role == BarRole.Longitudinal ? OutputKind.LongitudinalBars
                : role == BarRole.Spiral ? OutputKind.SpiralBars : OutputKind.RingBars;
        }

        private static readonly BarRole[] Roles = { BarRole.Longitudinal, BarRole.Spiral, BarRole.Ring };

        [Fact]
        public void The_sample_project_is_complete_with_four_marks()
        {
            PileSchedule schedule = new Input().Build();

            Assert.True(schedule.IsComplete, Expect.Describe(schedule));
            Expect.Only(schedule);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Empty(p1.Blocked);
            Assert.Equal(new[] { "P1-01", "P1-02", "P1-03", "P1-04" }, p1.Bars.Select(b => b.Mark));
            Assert.Equal(2, p1.Piles);
            Assert.Equal(830.0, p1.SpiralInsideDiameter.Value, 9);     // 1000 - 2 x 75 - 2 x 10
        }

        /// <summary>A blank hides both ranges, but the pile and its bars still count.</summary>
        [Theory]
        [InlineData(-2.5, null, PileTables.Toe)]
        [InlineData(null, -14.5, PileTables.CutOff)]
        [InlineData(null, null, PileTables.CutOff, PileTables.Toe)]
        public void Missing_levels_explain_the_omitted_toe(double? cutOff, double? toe, params string[] columns)
        {
            var input = new Input();
            input.Piles[1] = new PileRow(1, "A2", "P1", 1003.6, 2000, cutOff, toe);
            PileSchedule schedule = input.Build();
            Issue issue = Expect.Single(schedule, PileRules.MissingPileLevels);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Assert.Empty(issue.Blocks);
            Assert.Equal(("P1", "1", "2", cutOff.HasValue ? "0" : "1", toe.HasValue ? "0" : "1"),
                         (issue.Data["type"], issue.Data["count"], issue.Data["piles"], issue.Data["cutOffs"], issue.Data["toes"]));
            Assert.Equal(columns.Length, issue.Cells.Count);
            for (int i = 0; i < columns.Length; i++)
                Expect.Cell(issue.Cells[i], PileTables.Piles, 1, columns[i]);
            PileTypeSchedule type = Expect.Type(schedule, "P1");
            Assert.Null(type.Toe);
            Assert.Null(type.BelowCage);
            Assert.False(type.DrawingStops);
            Expect.BuiltAs(new Input().Build(), schedule, PileRules.MissingPileLevels);
        }

        [Fact]
        public void Missing_levels_are_told_once_for_a_type_however_many_piles_have_them()
        {
            var input = new Input { Piles = Enumerable.Range(0, 100).Select(i => new PileRow(i, "A" + i, "P1", 1000 + 3.6 * i, 2000, -2.5, null)).ToList() };
            Issue issue = Expect.Single(input.Build(), PileRules.MissingPileLevels);
            Assert.Equal(("100", "100", "0", "100", 100), (issue.Data["count"], issue.Data["piles"], issue.Data["cutOffs"], issue.Data["toes"], issue.Cells.Count));
        }

        /// <summary>Levels are optional for a whole type.</summary>
        [Fact]
        public void Missing_levels_are_silent_when_the_type_has_no_levels()
        {
            var input = new Input();
            input.Piles[0] = new PileRow(0, "A1", "P1", 1000, 2000, null, null);
            input.Piles[1] = new PileRow(1, "A2", "P1", 1003.6, 2000, null, null);
            Expect.Only(input.Build());
        }

        // ---- V-01 --------------------------------------------------------------------------------------------

        [Fact]
        public void An_impossible_stock_length_is_read_as_12_m_in_every_type()
        {
            var input = new Input { Preferences = Input.With(stock: double.NaN) };

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Replaced(schedule, PileTables.StockLength, "NaN", "12000");
            Expect.Cell(issue.Cells.Single(), PileTables.Settings, 0, PileTables.StockLength);
            Expect.BuiltAs(new Input { Preferences = Input.With(stock: 12000) }.Build(), schedule);
        }

        [Theory]
        [InlineData(BarRole.Longitudinal, PileTables.LapLongitudinal)]
        [InlineData(BarRole.Spiral, PileTables.LapSpiral)]
        public void A_lap_over_its_range_is_used_as_typed_by_its_own_bar_type_alone(BarRole role, string column)
        {
            PileSchedule schedule = LapOf(role, 250), inRange = LapOf(role, 200);

            Issue issue = Expect.Replaced(schedule, column, "250", "250");
            Expect.Cell(issue.Cells.Single(), PileTables.Settings, 0, column);
            // Less its laps, the steel is as long as with a lap in the range: each lap is the one typed.
            Assert.Equal(LessLaps(inRange, role, 200), LessLaps(schedule, role, 250), 0);
            foreach (BarRole other in Roles.Where(r => r != role))
                Assert.Equal(Lengths(inRange, other), Lengths(schedule, other));
        }

        // No rule holds a ring's lap against the stock bar as K-01 does the others', so one over its range is a blank's.
        [Fact]
        public void A_ring_lap_over_its_range_is_read_as_blank()
        {
            PileSchedule schedule = LapOf(BarRole.Ring, 1e9);

            Expect.Replaced(schedule, PileTables.LapRing, "1000000000", "blank");
            Expect.BuiltAs(LapOf(BarRole.Ring, double.NaN), schedule);
        }

        // V-01 and K-01 say the same of a lap no bar can be cut with: a blank's is used.
        [Fact]
        public void A_lap_over_its_range_that_no_bar_can_be_cut_with_is_read_as_blank()
        {
            PileSchedule schedule = LapOf(BarRole.Longitudinal, 600);

            Expect.Replaced(schedule, PileTables.LapLongitudinal, "600", "blank");
            Assert.Equal(Lengths(LapOf(BarRole.Longitudinal, double.NaN), BarRole.Longitudinal), Lengths(schedule, BarRole.Longitudinal));
        }

        /// <summary>The sample pile with an 18 m cage and one bar type's lap typed, its cut lengths to the whole mm.</summary>
        private static PileSchedule LapOf(BarRole role, double lap)
        {
            return Cage(18000, Input.With(lapLong: role == BarRole.Longitudinal ? lap : 40, lapSpiral: role == BarRole.Spiral ? lap : 60,
                                          lapRing: role == BarRole.Ring ? lap : 40, roundAsCode: false), 0, 18000, 16, 20).Build();
        }

        /// <summary>
        /// The length of one bar line, one spiral or one ring of <see cref="LapOf"/>, less its laps of <paramref name="lap"/> bar
        /// diameters: a line and a spiral of n bars have n - 1 laps, and a ring has one.
        /// </summary>
        private static double LessLaps(PileSchedule schedule, BarRole role, double lap)
        {
            List<ScheduleBar> bars = Expect.Bars(Expect.Type(schedule, "P1"), role).ToList();
            int pieces = bars.Sum(b => b.PerPile), lines = role == BarRole.Longitudinal ? 16 : role == BarRole.Spiral ? 1 : pieces;
            int laps = role == BarRole.Ring ? pieces : pieces - lines;
            return (bars.Sum(b => (double)b.Length * b.PerPile) - laps * lap * bars[0].Bar) / lines;
        }

        private static IEnumerable<(int, int)> Lengths(PileSchedule schedule, BarRole role)
        {
            return Expect.Bars(Expect.Type(schedule, "P1"), role).Select(b => (b.Length, b.PerPile));
        }

        [Theory]
        [InlineData(5000.0, "5000")]
        [InlineData(double.NaN, "NaN")]
        public void An_impossible_minimum_spacing_is_100_and_the_spacing_is_checked_by_it(double minimum, string typed)
        {
            var input = new Input { Preferences = Input.With(minimum: minimum) };
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, 40, 20);   // dense: 43.6 mm clear

            PileSchedule schedule = input.Build();

            Expect.Replaced(schedule, PileTables.MinClearSpacing, typed, "100");
            Assert.Equal(100.0, Number(Expect.Single(schedule, PileRules.ClearSpacing), "minimum"));
            Assert.Equal(4, Expect.Type(schedule, "P1").Bars.Count);
        }

        [Theory]
        [InlineData(0.0, 12000.0, "Diameter", null)]
        [InlineData(1000.0, 250000.0, "CageLength", 830.0)]     // the section does not read the cage length
        // A typed number of piles stops nothing: A_typed_count_refused_without_rows_gives_one_piles_bars_and_no_total. A cover
        // takes the project's: A_types_cover_that_is_none_stops_it_only_where_the_project_has_none_either.
        public void An_impossible_diameter_or_cage_length_leaves_the_type_out(double diameter, double cage, string field, double? inside)
        {
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "P1", diameter, 75, cage, 2);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.ValueImpossible);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Assert.False(issue.Data.ContainsKey("used"));
            Expect.Cell(issue.Cells.Single(), PileTables.Types, 0, field);
            Expect.Blocks(issue, (OutputKind.LongitudinalBars, "P1"), (OutputKind.SpiralBars, "P1"), (OutputKind.RingBars, "P1"));
            Assert.Equal("P1", issue.Data["type"]);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Empty(p1.Bars);
            Assert.Equal(inside, p1.SpiralInsideDiameter);
            Expect.Only(schedule, PileRules.ValueImpossible);
            Assert.False(schedule.IsComplete);
        }

        [Fact]
        public void An_infinite_cover_leaves_the_type_out_and_the_schedule_incomplete()
        {
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "P1", 1000, double.PositiveInfinity, 12000, 2);

            PileSchedule schedule = input.Build();

            Assert.Empty(Expect.Type(schedule, "P1").Bars);
            Assert.False(schedule.IsComplete);
        }

        [Fact]
        public void A_types_cover_that_is_none_stops_it_only_where_the_project_has_none_either()
        {
            // The project's cover is blank, so both cells are refused, and the project's, the last to look to, stops the type.
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "P1", 1000, -5, 12000, 2);

            PileSchedule schedule = input.Build();

            Expect.Only(schedule, PileRules.ValueImpossible);
            Assert.All(schedule.Issues, i => Assert.Equal(IssueSeverity.Warning, i.Severity));
            Assert.Equal(new[] { PileTables.Types, PileTables.Settings }, schedule.Issues.Select(i => i.Cells.Single().Table));
            Assert.Empty(schedule.Issues[0].Blocks);
            Expect.Blocks(schedule.Issues[1], (OutputKind.LongitudinalBars, "P1"), (OutputKind.SpiralBars, "P1"), (OutputKind.RingBars, "P1"));
            Assert.Empty(Expect.Type(schedule, "P1").Bars);
            Assert.Null(Expect.Type(schedule, "P1").SpiralInsideDiameter);
            Assert.False(schedule.IsComplete);
        }

        public static IEnumerable<object[]> Bounds()
        {
            // column, value, possible: each range's ends and a step past each (PileScheduleBuilder's ranges).
            foreach (string lap in new[] { PileTables.LapLongitudinal, PileTables.LapSpiral, PileTables.LapRing })
            {
                yield return new object[] { lap, 0.0, true };
                yield return new object[] { lap, -0.5, false };
                yield return new object[] { lap, 200.0, true };
                yield return new object[] { lap, 200.5, false };
            }
            yield return new object[] { PileTables.Projection, 0.0, true };
            yield return new object[] { PileTables.Projection, -0.5, false };
            yield return new object[] { PileTables.Projection, 200.0, true };
            yield return new object[] { PileTables.Projection, 200.5, false };
            yield return new object[] { PileTables.StockLength, 1000.0, true };
            yield return new object[] { PileTables.StockLength, 999.5, false };
            yield return new object[] { PileTables.StockLength, 30000.0, true };
            yield return new object[] { PileTables.StockLength, 30000.5, false };
            yield return new object[] { PileTables.MinClearSpacing, 0.0, true };
            yield return new object[] { PileTables.MinClearSpacing, -0.5, false };
            yield return new object[] { PileTables.MinClearSpacing, 1000.0, true };
            yield return new object[] { PileTables.MinClearSpacing, 1000.5, false };
            yield return new object[] { PileTables.Diameter, 0.0, false };
            yield return new object[] { PileTables.Diameter, 10000.0, true };
            yield return new object[] { PileTables.Diameter, 10000.5, false };
            yield return new object[] { PileTables.Cover, 0.0, true };
            yield return new object[] { PileTables.Cover, -0.5, false };
            yield return new object[] { PileTables.Cover, 500.0, true };
            yield return new object[] { PileTables.Cover, 500.5, false };
            yield return new object[] { PileTables.CageLength, 0.0, false };
            yield return new object[] { PileTables.CageLength, 200000.0, true };
            yield return new object[] { PileTables.CageLength, 200000.5, false };
            yield return new object[] { PileTables.From, 0.0, true };
            yield return new object[] { PileTables.From, -0.5, false };
            yield return new object[] { PileTables.To, 200000.0, true };
            yield return new object[] { PileTables.To, 200000.5, false };
            yield return new object[] { PileTables.Bar, 4.0, true };
            yield return new object[] { PileTables.Bar, 3.5, false };
            yield return new object[] { PileTables.Bar, 60.0, true };
            yield return new object[] { PileTables.Bar, 60.5, false };
            yield return new object[] { PileTables.Count, 1.0, true };
            yield return new object[] { PileTables.Count, 0.0, false };
            yield return new object[] { PileTables.Count, 1000.0, true };
            yield return new object[] { PileTables.Count, 1001.0, false };
            yield return new object[] { PileTables.Pitch, 10.5, true };
            yield return new object[] { PileTables.Pitch, 2000.0, true };
            yield return new object[] { PileTables.Pitch, 2000.5, false };
            yield return new object[] { PileTables.Spacing, 16.0, false };
            yield return new object[] { PileTables.Spacing, 16.5, true };
            yield return new object[] { PileTables.Spacing, 200000.0, true };
            yield return new object[] { PileTables.Spacing, 200000.5, false };
            yield return new object[] { PileTables.PileCount, 0.0, true };
            yield return new object[] { PileTables.PileCount, -1.0, false };
            yield return new object[] { PileTables.PileCount, 100000.0, true };
            yield return new object[] { PileTables.PileCount, 100001.0, false };
            yield return new object[] { PileTables.PileCount, 2.5, false };
            yield return new object[] { PileTables.CutOff, -1000.0, true };
            yield return new object[] { PileTables.CutOff, -1000.5, false };
            yield return new object[] { PileTables.CutOff, 10000.0, true };
            yield return new object[] { PileTables.CutOff, 10000.5, false };
            yield return new object[] { PileTables.Toe, -1000.0, true };
            yield return new object[] { PileTables.Toe, -1000.5, false };
            yield return new object[] { PileTables.Toe, 10000.0, true };
            yield return new object[] { PileTables.Toe, 10000.5, false };
        }

        [Theory]
        [MemberData(nameof(Bounds))]
        public void A_value_on_the_end_of_its_range_is_possible_and_one_past_it_is_not(string column, double value, bool possible)
        {
            var input = new Input();
            switch (column)
            {
                case PileTables.StockLength: input.Preferences = Input.With(stock: value); break;
                case PileTables.LapLongitudinal: input.Preferences = Input.With(lapLong: value); break;
                case PileTables.LapSpiral: input.Preferences = Input.With(lapSpiral: value); break;
                case PileTables.LapRing: input.Preferences = Input.With(lapRing: value); break;
                case PileTables.MinClearSpacing: input.Preferences = Input.With(minimum: value); break;
                case PileTables.Projection: input.Preferences = Input.With(projection: value); break;
                case PileTables.Diameter: input.Types[0] = new PileTypeRow(0, "P1", value, 75, 12000, 2); break;
                case PileTables.Cover:
                    input.Preferences = new PilePreferences(12000, 40, 60, 40, 100, cover: 75);     // what a cover of none takes
                    input.Types[0] = new PileTypeRow(0, "P1", 1000, value, 12000, 2);
                    break;
                case PileTables.CageLength: input.Types[0] = new PileTypeRow(0, "P1", 1000, 75, value, 2); break;
                case PileTables.PileCount: input.Types[0] = new PileTypeRow(0, "P1", 1000, 75, 12000, value); break;
                case PileTables.CutOff: input.Piles[0] = new PileRow(0, "A1", "P1", 1000.0, 2000.0, value, -14.5); break;
                case PileTables.Toe: input.Piles[0] = new PileRow(0, "A1", "P1", 1000.0, 2000.0, -2.5, value); break;
                case PileTables.From: input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", value, 12000, 16, 20); break;
                case PileTables.To: input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, value, 16, 20); break;
                case PileTables.Bar: input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, 16, value); break;
                case PileTables.Count: input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, value, 20); break;
                case PileTables.Pitch: input.Spiral[0] = new SpiralZoneRow(0, "P1", 0, 12000, 10, value); break;
                case PileTables.Spacing: input.Rings[0] = new RingZoneRow(0, "P1", 0, 12000, 16, value); break;
                default: throw new ArgumentException(column);
            }

            PileSchedule schedule = input.Build();

            var refused = schedule.Issues.Where(i => i.RuleId == PileRules.ValueImpossible && i.Data["field"] == column).ToList();
            if (possible)
            {
                Assert.True(refused.Count == 0, column + " " + value + ": " + Expect.Describe(schedule));
                return;
            }
            Issue issue = Assert.Single(refused);
            Assert.Equal(value, Number(issue, "value"));
        }

        [Fact]
        public void A_count_that_is_not_whole_goes_up_to_the_next()
        {
            var input = new Input();
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, 12.5, 20);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Replaced(schedule, PileTables.Count, "12.5", "13");
            Expect.Cell(issue.Cells.Single(), PileTables.Longitudinal, 0, PileTables.Count);
            Assert.Equal("true", issue.Data["whole"]);
            Expect.BuiltAs(new Input().WithLongitudinal(0, 12000, 13, 20).Build(), schedule);
        }

        [Fact]
        public void An_impossible_spiral_bar_leaves_out_the_spiral_and_the_rest_stands_as_if_it_were_0()
        {
            var input = new Input();
            input.Spiral[0] = new SpiralZoneRow(0, "P1", 0, 12000, 0, 150);
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, 40, 20);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.ValueImpossible);
            Expect.Cell(issue.Cells.Single(), PileTables.Spiral, 0, PileTables.Bar);
            Expect.Blocks(issue, (OutputKind.SpiralBars, "P1"));
            Expect.Only(schedule, PileRules.ValueImpossible, PileRules.ClearSpacing);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Equal(850, p1.SpiralInsideDiameter);     // 1000 less two covers
            Assert.Equal(new[] { BarRole.Longitudinal, BarRole.Ring }, p1.Bars.Select(b => b.Role).Distinct());
        }

        [Fact]
        public void An_impossible_longitudinal_bar_leaves_the_fit_unchecked_and_the_spiral_cut()
        {
            // With the bar unknown, nothing can say the cage does not fit: 300 - 2 x 75 - 2 x 10 leaves 130 mm.
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "P1", 300, 75, 12000, 2);
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 100);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.ValueImpossible);
            Expect.Cell(issue.Cells.Single(), PileTables.Longitudinal, 0, PileTables.Bar);
            Expect.Blocks(issue, (OutputKind.LongitudinalBars, "P1"), (OutputKind.RingBars, "P1"));
            Expect.Only(schedule, PileRules.ValueImpossible);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Equal(130.0, p1.SpiralInsideDiameter);
            Assert.Equal(new[] { BarRole.Spiral }, p1.Bars.Select(b => b.Role).Distinct());
        }

        [Fact]
        public void A_pitch_no_wider_than_its_bar_is_an_Error_and_its_bars_stay_listed()
        {
            var input = new Input();
            input.Spiral[0] = new SpiralZoneRow(0, "P1", 0, 12000, 10, 10);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.ValueImpossible);
            Expect.Cell(issue.Cells.Single(), PileTables.Spiral, 0, PileTables.Pitch);
            Assert.Equal(10.0, Number(issue, "min"));
            Assert.Equal("true", issue.Data["above"]);
            Assert.Equal(IssueSeverity.Error, issue.Severity);
            Assert.Empty(issue.Blocks);
            Assert.NotEmpty(Expect.Bars(Expect.Type(schedule, "P1"), BarRole.Spiral));
            Assert.NotEmpty(Expect.Bars(Expect.Type(schedule, "P1"), BarRole.Ring));
        }

        [Fact]
        public void A_zone_that_ends_where_it_starts_is_impossible()
        {
            var input = new Input();
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 3000, 3000, 16, 20);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.ValueImpossible);
            Expect.Cell(issue.Cells.Single(), PileTables.Longitudinal, 0, PileTables.To);
            Assert.Equal(3000.0, Number(issue, "min"));
            Expect.Only(schedule, PileRules.ValueImpossible);
        }

        // ---- V-02, V-03, V-04 ---------------------------------------------------------------------------------

        [Fact]
        public void A_type_without_a_mark_is_left_out_and_its_rows_name_no_type()
        {
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "  ", 1000, 75, 12000, 2);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.TypeWithoutMark);
            Expect.Cell(issue.Cells.Single(), PileTables.Types, 0, PileTables.Type);
            Assert.Empty(schedule.Types);
            Assert.Equal(5, schedule.Issues.Count(i => i.RuleId == PileRules.UnknownType));
            Issue pile = schedule.Issues.First(i => i.RuleId == PileRules.UnknownType && i.Data.ContainsKey("pile"));
            Assert.Empty(pile.Blocks);
            Assert.All(schedule.Piles, p => Assert.Null(p.TypeMark));
        }

        /// <summary>
        /// A mark one character past the longest the core takes is scheduled as typed with a Warning (V-05), its zones and piles
        /// with it, and its bars' marks are cut to fit in a cell of 32,767 characters. The longest raises nothing.
        /// </summary>
        [Fact]
        public void A_type_mark_too_long_for_its_bar_marks_is_scheduled_and_they_are_cut()
        {
            PileSchedule schedule = Marked(new string('P', 32767 - 7)).Build();

            Issue issue = Expect.Single(schedule, PileRules.TypeMarkTooLong);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Expect.Cell(issue.Cells.Single(), PileTables.Types, 0, PileTables.Type);
            Assert.Equal(new[] { "length 32760", "max 32759" }, issue.Data.Select(d => d.Key + " " + d.Value));
            Assert.Empty(issue.Blocks);
            Expect.Only(schedule, PileRules.TypeMarkTooLong);
            Assert.Equal(32760, schedule.Types.Single().Mark.Length);
            Assert.Equal(schedule.Types[0].Mark, schedule.Piles.Single().TypeMark);

            PileSchedule longest = Marked(new string('P', 32767 - 8)).Build();
            Expect.Only(longest);
            Assert.All(longest.Types.Single().Bars, b => Assert.True(b.Mark.Length <= 32767));
            Assert.Equal(longest.Types[0].Bars.Select(b => (b.Mark, b.Length, b.PerPile)),
                         schedule.Types[0].Bars.Select(b => (b.Mark, b.Length, b.PerPile)));
        }

        /// <summary>The sample pile, one of it, with its type's mark <paramref name="mark"/>.</summary>
        private static Input Marked(string mark)
        {
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, mark, 1000, 75, 12000, 1);
            input.Longitudinal[0] = new LongitudinalZoneRow(0, mark, 0, 12000, 16, 20);
            input.Spiral[0] = new SpiralZoneRow(0, mark, 0, 12000, 10, 150);
            input.Rings[0] = new RingZoneRow(0, mark, 0, 12000, 16, 2500);
            input.Piles.Clear();
            input.Piles.Add(new PileRow(0, "A1", mark, 1000.0, 2000.0, -2.5, -14.575));
            return input;
        }

        [Fact]
        public void Two_types_with_one_mark_are_the_first_rows_and_nothing_else_is_raised()
        {
            var input = new Input();
            input.Types.Add(new PileTypeRow(1, " p1 ", 800, 75, 12000, 2));

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.TypeMarkRepeated);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Assert.Equal(2, issue.Cells.Count);
            Assert.Empty(issue.Blocks);
            Expect.Only(schedule, PileRules.TypeMarkRepeated);
            Assert.Same(input.Types[0], schedule.Types.Single().Row);
            Assert.Equal(Lines(new Input().Build()), Lines(schedule));
            Assert.Equal(Rings(new Input().Build()), Rings(schedule));
            Assert.Equal(new[] { "P1", "P1" }, schedule.Piles.Select(p => p.TypeMark));
            Assert.False(schedule.IsComplete);     // the second row is left out
        }

        [Fact]
        public void A_zone_of_an_unknown_type_is_left_out()
        {
            var input = new Input();
            input.Spiral.Add(new SpiralZoneRow(1, "P9", 0, 12000, 10, 150));

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.UnknownType);
            Expect.Cell(issue.Cells.Single(), PileTables.Spiral, 1, PileTables.Type);
            Assert.Empty(issue.Blocks);
            Assert.Equal("P9", issue.Data["type"]);
            Assert.Empty(Expect.Type(schedule, "P1").Blocked);
            Assert.False(schedule.IsComplete);
        }

        [Fact]
        public void A_pile_of_an_unknown_type_belongs_to_no_type()
        {
            var input = new Input();
            input.Piles.Add(new PileRow(2, "B1", "P9", null, null, null, null));

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.UnknownType);
            Expect.Cell(issue.Cells.Single(), PileTables.Piles, 2, PileTables.Type);
            Assert.Empty(issue.Blocks);
            Assert.Equal(2, Expect.Type(schedule, "P1").Piles);
            Assert.Equal(new[] { "P1", "P1", null }, schedule.Piles.Select(p => p.TypeMark));
            Assert.Same(input.Piles[2], schedule.Piles[2].Row);
        }

        [Fact]
        public void A_type_without_a_mark_is_left_out_so_the_schedule_is_not_complete()
        {
            var input = new Input();
            input.Types.Add(new PileTypeRow(1, " ", 1200, 75, 12000, 3));

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.TypeWithoutMark);
            Expect.Cell(issue.Cells.Single(), PileTables.Types, 1, PileTables.Type);
            Expect.Only(schedule, PileRules.TypeWithoutMark);
            Assert.False(schedule.IsComplete);
        }

        [Fact]
        public void A_pile_without_a_mark_or_a_type_belongs_to_no_type()
        {
            var input = new Input();
            input.Piles.Add(new PileRow(2, " ", "", null, null, null, null));

            PileSchedule schedule = input.Build();

            Expect.Cell(Expect.Single(schedule, PileRules.PileWithoutMark).Cells.Single(), PileTables.Piles, 2, PileTables.Pile);
            Expect.Cell(Expect.Single(schedule, PileRules.UnknownType).Cells.Single(), PileTables.Piles, 2, PileTables.Type);
            Assert.Null(schedule.Piles[2].TypeMark);
            Assert.Equal(2, Expect.Type(schedule, "P1").Piles);
        }

        // ---- Z-01, Z-02 ---------------------------------------------------------------------------------------

        public static IEnumerable<object[]> Covers()
        {
            // role, zones (from, to), problem, from, to, cells (table, row, column)
            yield return new object[] { "top", BarRole.Longitudinal, new[] { 500.0, 12000.0 }, "uncovered", 0.0, 500.0,
                new[] { (PileTables.Longitudinal, 0, PileTables.From) } };
            yield return new object[] { "gap", BarRole.Longitudinal, new[] { 0.0, 4000.0, 4500.0, 12000.0 }, "uncovered", 4000.0, 4500.0,
                new[] { (PileTables.Longitudinal, 0, PileTables.To), (PileTables.Longitudinal, 1, PileTables.From) } };
            yield return new object[] { "overlap", BarRole.Spiral, new[] { 0.0, 3000.0, 2500.0, 12000.0 }, "overlap", 2500.0, 3000.0,
                new[] { (PileTables.Spiral, 0, PileTables.To), (PileTables.Spiral, 1, PileTables.From) } };
            yield return new object[] { "nested", BarRole.Spiral, new[] { 0.0, 12000.0, 2000.0, 3000.0 }, "overlap", 2000.0, 3000.0,
                new[] { (PileTables.Spiral, 0, PileTables.To), (PileTables.Spiral, 1, PileTables.From) } };
        }

        [Theory]
        [MemberData(nameof(Covers))]
        public void Explicit_gaps_and_overlaps_stop_their_bar_type_alone(string name, BarRole role, double[] zones,
            string problem, double from, double to, (string Table, int Row, string Column)[] cells)
        {
            var input = new Input();
            if (role == BarRole.Longitudinal) input.Longitudinal.Clear();
            if (role == BarRole.Spiral) input.Spiral.Clear();
            for (int i = 0; i < zones.Length / 2; i++)
            {
                double f = zones[2 * i], t = zones[2 * i + 1];
                if (role == BarRole.Longitudinal) input.Longitudinal.Add(new LongitudinalZoneRow(i, "P1", f, t, 16, 20));
                if (role == BarRole.Spiral) input.Spiral.Add(new SpiralZoneRow(i, "P1", f, t, 10, 150));
            }

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.ZonesDoNotCover);
            Assert.True(issue.Severity == IssueSeverity.Error, name);
            Assert.Equal(problem, issue.Data["problem"]);
            Assert.Equal(from, Number(issue, "from"));
            Assert.Equal(to, Number(issue, "to"));
            Assert.Equal(cells.Length, issue.Cells.Count);
            for (int i = 0; i < cells.Length; i++)
                Expect.Cell(issue.Cells[i], cells[i].Table, cells[i].Row, cells[i].Column);
            Expect.Blocks(issue, (Kind(role), "P1"));
            Expect.Only(schedule, PileRules.ZonesDoNotCover);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Equal(new[] { role }, p1.Blocked);
            Assert.Empty(Expect.Bars(p1, role));
        }

        [Theory]
        [InlineData(BarRole.Longitudinal, 11000)]
        [InlineData(BarRole.Spiral, 11000)]
        [InlineData(BarRole.Ring, 11000)]
        [InlineData(BarRole.Longitudinal, 12500)]
        [InlineData(BarRole.Spiral, 12500)]
        [InlineData(BarRole.Ring, 12500)]
        public void A_different_zone_total_warns_and_keeps_the_end(BarRole role, double end)
        {
            var input = Input.OnItsToe();
            if (role == BarRole.Longitudinal) input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, end, 16, 20);
            if (role == BarRole.Spiral) input.Spiral[0] = new SpiralZoneRow(0, "P1", 0, end, 10, 150);
            if (role == BarRole.Ring) input.Rings[0] = new RingZoneRow(0, "P1", 0, end, 16, 2500);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.ZonesDoNotCover);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Assert.Equal(end > 12000 ? "beyond" : "uncovered", issue.Data["problem"]);
            Assert.Equal(Math.Min(12000, end), Number(issue, "from"));
            Assert.Equal(Math.Max(12000, end), Number(issue, "to"));
            if (end > 12000) Assert.Equal(500, Number(issue, "pastToe"));
            else Assert.False(issue.Data.ContainsKey("pastToe"));
            Assert.Equal(2, issue.Cells.Count);
            string table = role == BarRole.Longitudinal ? PileTables.Longitudinal : role == BarRole.Spiral ? PileTables.Spiral : PileTables.Rings;
            Expect.Cell(issue.Cells[0], table, 0, PileTables.To);
            Expect.Cell(issue.Cells[1], PileTables.Types, 0, PileTables.CageLength);
            Assert.Empty(issue.Blocks);
            var type = Expect.Type(schedule, "P1");
            Assert.Equal(12000, type.Row.CageLength);
            Assert.Equal(end, Expect.Placed(type, role).Max(b => b.To));
            if (role == BarRole.Ring) Assert.Equal(end, type.Rings.Max(r => r.At));      // as typed, past the cage or short of it (#1561)
            Assert.Empty(type.Blocked);
        }

        [Fact]
        public void Without_longitudinal_zones_the_longitudinal_bars_and_rings_stop()
        {
            var input = new Input();
            input.Longitudinal.Clear();

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.NoZones);
            Assert.Equal("longitudinal", issue.Data["role"]);
            Expect.Blocks(issue, (OutputKind.LongitudinalBars, "P1"), (OutputKind.RingBars, "P1"));
            Expect.Only(schedule, PileRules.NoZones);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Equal(new[] { BarRole.Spiral }, p1.Bars.Select(b => b.Role).Distinct());
        }

        [Fact]
        public void Without_spiral_zones_the_spiral_alone_is_left_out()
        {
            var input = new Input();
            input.Spiral.Clear();

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.NoZones);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Assert.Equal("spiral", issue.Data["role"]);
            Expect.Blocks(issue, (OutputKind.SpiralBars, "P1"));
            Assert.False(schedule.IsComplete);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Equal(850.0, p1.SpiralInsideDiameter.Value, 9);     // 1000 - 2 x 75, and no spiral bar
            Assert.Equal(new[] { BarRole.Longitudinal, BarRole.Ring }, p1.Bars.Select(b => b.Role).Distinct());
        }

        [Fact]
        public void Without_ring_zones_a_cage_has_no_rings_and_no_issue()
        {
            var input = new Input();
            input.Rings.Clear();

            PileSchedule schedule = input.Build();

            Assert.True(schedule.IsComplete);
            Expect.Only(schedule);
            Assert.Empty(Expect.Bars(Expect.Type(schedule, "P1"), BarRole.Ring));
        }

        [Theory]
        [InlineData(double.NaN, 75.0, PileTables.Diameter)]
        [InlineData(1000.0, double.NaN, PileTables.Cover)]     // refused on the type's cell and the project's, blank too
        public void The_zone_checks_are_made_when_only_the_diameter_or_the_cover_is_impossible(double diameter, double cover,
                                                                                            string column)
        {
            // Neither Z-01 nor Z-02 reads the pile's diameter or cover (owner ruling R4: an Error stops only what it feeds).
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "P1", diameter, cover, 12000, 2);
            input.Longitudinal.Clear();
            input.Longitudinal.Add(new LongitudinalZoneRow(0, "P1", 0, 6000, 16, 25));
            input.Longitudinal.Add(new LongitudinalZoneRow(1, "P1", 6500, 12000, 16, 20));
            input.Spiral.Clear();

            PileSchedule schedule = input.Build();

            Assert.Equal(new[] { column }, schedule.Issues.Where(i => i.RuleId == PileRules.ValueImpossible)
                                                          .Select(i => i.Data["field"]).Distinct());
            Assert.Equal("uncovered", Expect.Single(schedule, PileRules.ZonesDoNotCover).Data["problem"]);
            Assert.Equal("spiral", Expect.Single(schedule, PileRules.NoZones).Data["role"]);
            Expect.Only(schedule, PileRules.ValueImpossible, PileRules.ZonesDoNotCover, PileRules.NoZones);
            Assert.Empty(Expect.Type(schedule, "P1").Bars);
        }

        [Fact]
        public void With_the_cage_length_impossible_the_zones_are_checked_for_gaps_and_overlaps_alone()
        {
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "P1", 1000, 75, -5, 2);
            input.Longitudinal.Clear();
            input.Longitudinal.Add(new LongitudinalZoneRow(0, "P1", 0, 6000, 16, 20));
            input.Longitudinal.Add(new LongitudinalZoneRow(1, "P1", 6500, 12000, 16, 20));

            PileSchedule schedule = input.Build();

            Assert.Equal(PileTables.CageLength, Expect.Single(schedule, PileRules.ValueImpossible).Data["field"]);
            Issue gap = Expect.Single(schedule, PileRules.ZonesDoNotCover);
            Assert.Equal("uncovered", gap.Data["problem"]);
            Assert.Equal(6000.0, Number(gap, "from"));
            Assert.Equal(6500.0, Number(gap, "to"));
            Expect.Only(schedule, PileRules.ValueImpossible, PileRules.ZonesDoNotCover);
        }

        [Theory]
        [InlineData("ring spacing", PileTables.Rings, PileTables.Spacing)]
        [InlineData("ring bar", PileTables.Rings, PileTables.Bar)]
        [InlineData("longitudinal count", PileTables.Longitudinal, PileTables.Count)]
        [InlineData("longitudinal bar", PileTables.Longitudinal, PileTables.Bar)]
        [InlineData("spiral pitch", PileTables.Spiral, PileTables.Pitch)]
        public void Zones_are_checked_for_cover_beside_a_refused_value_the_check_does_not_read(string name, string table,
                                                                                               string field)
        {
            // Z-01 reads where each zone starts and ends, and nothing else (owner ruling R4: an Error stops only what it feeds).
            var input = new Input();
            if (table == PileTables.Longitudinal)
            {
                input.Longitudinal.Clear();
                input.Longitudinal.Add(new LongitudinalZoneRow(0, "P1", 0, 5000, 16, 20));
                input.Longitudinal.Add(field == PileTables.Count
                    ? new LongitudinalZoneRow(1, "P1", 6000, 12000, double.NaN, 20)
                    : new LongitudinalZoneRow(1, "P1", 6000, 12000, 16, 100));
            }
            else if (table == PileTables.Spiral)
            {
                input.Spiral.Clear();
                input.Spiral.Add(new SpiralZoneRow(0, "P1", 0, 5000, 10, 150));
                input.Spiral.Add(new SpiralZoneRow(1, "P1", 6000, 12000, 10, double.NaN));
            }
            else
            {
                input.Rings.Clear();
                input.Rings.Add(new RingZoneRow(0, "P1", 0, 5000, 16, 2500));
                input.Rings.Add(field == PileTables.Spacing
                    ? new RingZoneRow(1, "P1", 6000, 12000, 16, double.NaN)
                    : new RingZoneRow(1, "P1", 6000, 12000, 100, 2500));
            }

            PileSchedule schedule = input.Build();

            Issue refused = Expect.Single(schedule, PileRules.ValueImpossible);
            Assert.Equal(field, refused.Data["field"]);
            Expect.Cell(refused.Cells[0], table, 1, field);
            Issue gap = Expect.Single(schedule, PileRules.ZonesDoNotCover);
            Assert.True("uncovered" == gap.Data["problem"], name);
            Assert.Equal(5000.0, Number(gap, "from"));
            Assert.Equal(6000.0, Number(gap, "to"));
            Expect.Only(schedule, PileRules.ValueImpossible, PileRules.ZonesDoNotCover);
        }

        [Fact]
        public void A_zone_whose_from_is_refused_leaves_the_cover_unchecked()
        {
            // The zone cannot be placed on the cage, so whether a gap or an overlap is beside it is unknown.
            var input = new Input();
            input.Rings.Clear();
            input.Rings.Add(new RingZoneRow(0, "P1", 0, 5000, 16, 2500));
            input.Rings.Add(new RingZoneRow(1, "P1", double.NaN, 12000, 16, 2500));

            PileSchedule schedule = input.Build();

            Assert.Equal(PileTables.From, Expect.Single(schedule, PileRules.ValueImpossible).Data["field"]);
            Expect.Only(schedule, PileRules.ValueImpossible);
        }

        // ---- How the longitudinal bars are arranged: a bar size per zone, and a count that rises ----------------

        /// <summary>P1's longitudinal bars as (bar, length, per pile, from, to), in mark order.</summary>
        private static (double, int, int, double, double)[] Lines(PileSchedule schedule)
        {
            return Expect.Placed(Expect.Type(schedule, "P1"), BarRole.Longitudinal)
                         .Select(b => (b.Bar.Bar, b.Bar.Length, b.PerPile, b.From, b.To)).ToArray();
        }

        /// <summary>P1's rings as (per pile, from, to, length), in mark order.</summary>
        private static (int, double, double, int)[] Rings(PileSchedule schedule)
        {
            return Expect.Placed(Expect.Type(schedule, "P1"), BarRole.Ring)
                         .Select(b => (b.PerPile, b.From, b.To, b.Bar.Length)).ToArray();
        }

        /// <summary>A T16 ring of the sample pile inside longitudinal bars of <paramref name="dl"/>: 830 mm inside the spiral.</summary>
        private static int RingLength(double dl)
        {
            return BarCutting.RoundUp(Math.PI * (830 - 2 * dl - 16) + 40 * 16, 25);
        }

        [Theory]
        [InlineData(AddedBarsStart.OneLapAbove, 5200.0)]     // one lap, 40 x 20 = 800, above the zone that needs them
        [InlineData(AddedBarsStart.AtZoneTop, 6000.0)]
        public void Bars_added_going_down_start_where_the_option_says(AddedBarsStart start, double from)
        {
            var input = new Input { Preferences = Input.With(addedStart: start) }.WithLongitudinal(0, 6000, 12, 20, 6000, 12000, 16, 20);

            PileSchedule schedule = input.Build();

            Assert.True(schedule.IsComplete, Expect.Describe(schedule));
            var warnings = schedule.Issues.Where(i => i.RuleId == PileRules.ClearSpacing).ToArray();
            Assert.Equal(from < 6000 ? new[] { (from, 6000d), (6000d, 12000d) } : new[] { (6000d, 12000d) },
                         warnings.Select(i => (Number(i, "from"), Number(i, "to"))));
            Assert.All(warnings, i => Assert.Equal(810 * Math.Sin(Math.PI / 24) - 20, Number(i, "clear"), 9));
            Assert.Equal(new[] { (20.0, 12000, 12, 0.0, 12000.0), (20.0, (int)(12000 - from), 4, from, 12000.0) }, Lines(schedule));
            Assert.Equal(new[] { (6, 0.0, 12000.0, RingLength(20)) }, Rings(schedule));
        }

        [Fact]
        public void The_bars_added_last_are_the_first_to_stop()
        {
            // 10 bars, 6 added at the zone top (#1511), 4 of those 6 stopping at 9000, their zone's end (#1494).
            var input = new Input().WithLongitudinal(0, 4000, 10, 20, 4000, 9000, 16, 20, 9000, 12000, 12, 20);

            PileSchedule schedule = input.Build();

            Expect.Only(schedule);
            Assert.Equal(new[] { (20.0, 12000, 10, 0.0, 12000.0), (20.0, 8000, 2, 4000.0, 12000.0), (20.0, 5000, 4, 4000.0, 9000.0) },
                         Lines(schedule));
        }

        [Theory]
        [InlineData(25, 20, BarPastSizeChange.Larger, 7000.0, 6000.0, 7000.0, 3)]
        [InlineData(25, 20, BarPastSizeChange.Smaller, 6000.0, 5000.0, 6000.0, 3)]
        [InlineData(20, 25, BarPastSizeChange.Larger, 6000.0, 5000.0, 5000.0, 2)]
        [InlineData(20, 25, BarPastSizeChange.Smaller, 7000.0, 6000.0, 6000.0, 3)]
        public void Where_the_bar_size_changes_the_chosen_bar_runs_on_by_the_larger_bars_lap(double above, double below,
            BarPastSizeChange past, double upperEnd, double lowerStart, double ringsChange, int ringsAbove)
        {
            // The owner's table on #1558: by size and not by place. The lap is the T25 bars', 40 x 25 = 1000, in every row.
            var input = new Input { Preferences = Input.With(pastSize: past) }
                .WithLongitudinal(0, 6000, 16, above, 6000, 12000, 16, below);

            PileSchedule schedule = input.Build();

            Expect.Only(schedule);
            Assert.Equal(new[] { (above, (int)upperEnd, 16, 0.0, upperEnd), (below, (int)(12000 - lowerStart), 16, lowerStart, 12000.0) },
                         Lines(schedule));
            // Each ring sits inside the largest bar where it is (#231 issuecomment-7517656844, decision 4). They sit at 75,
            // 2575, 5075, 7575, 10075 and the bottom.
            Assert.Equal(new[] { (ringsAbove, 0.0, ringsChange, RingLength((int)above)),
                                 (6 - ringsAbove, ringsChange, 12000.0, RingLength((int)below)) }, Rings(schedule));
        }

        [Fact]
        public void A_ring_where_the_larger_bars_end_sits_inside_them()
        {
            var input = new Input().WithLongitudinal(0, 6000, 16, 25, 6000, 12000, 16, 20);
            input.Rings[0] = new RingZoneRow(0, "P1", 0, 12000, 16, 6925);   // 75, 7000, 12000; the T25 bars end at 7000

            PileSchedule schedule = input.Build();

            Expect.Only(schedule);
            Assert.Equal(new[] { (2, 0.0, 7000.0, RingLength(25)), (1, 7000.0, 12000.0, RingLength(20)) }, Rings(schedule));
        }

        [Fact]
        public void Bars_added_where_the_size_changes_start_a_lap_of_their_own_bar_above()
        {
            // 10T20 then 16T25, the T20 running on: they lap 1000 mm down to 7000; the 6 added start 1000 mm above 6000.
            var input = new Input { Preferences = Input.With(pastSize: BarPastSizeChange.Smaller) }.WithLongitudinal(0, 6000, 10, 20, 6000, 12000, 16, 25);

            PileSchedule schedule = input.Build();

            Assert.Equal(89.8, Number(Expect.Single(schedule, PileRules.ClearSpacing), "clear"), 1);
            Assert.Equal(new[] { (20.0, 7000, 10, 0.0, 7000.0), (25.0, 7000, 6, 5000.0, 12000.0), (25.0, 6000, 10, 6000.0, 12000.0) },
                         Lines(schedule));
            Assert.Equal(new[] { (2, 0.0, 5000.0, RingLength(20)), (4, 5000.0, 12000.0, RingLength(25)) }, Rings(schedule));
        }

        [Theory]
        [InlineData(BarPastSizeChange.Larger)]
        [InlineData(BarPastSizeChange.Smaller)]
        public void Bars_that_stop_where_the_size_changes_end_there_and_the_rest_lap_as_the_option_says(BarPastSizeChange past)
        {
            // 20T25 then 10T20 at 6 m (#1494, BarsPastZoneChange None): the 10 lines that stop end at 6000, their zone's end;
            // the 10 that go on lap the T20 by 1000, running down, or the T20 up (#1558). With the T20
            // up beside the lines that stop, 80.9 mm is left clear, which S-01 warns of: no minimum here.
            var input = new Input { Preferences = Input.With(pastSize: past, minimum: 0) }.WithLongitudinal(0, 6000, 20, 25, 6000, 12000, 10, 20);

            PileSchedule schedule = input.Build();

            Expect.Only(schedule);
            var expected = past == BarPastSizeChange.Larger
                ? new[] { (25.0, 7000, 10, 0.0, 7000.0), (25.0, 6000, 10, 0.0, 6000.0), (20.0, 6000, 10, 6000.0, 12000.0) }
                : new[] { (25.0, 6000, 20, 0.0, 6000.0), (20.0, 7000, 10, 5000.0, 12000.0) };
            Assert.Equal(expected, Lines(schedule));
        }

        [Theory]
        [InlineData(BarPastSizeChange.Larger)]
        [InlineData(BarPastSizeChange.Smaller)]
        public void Bars_that_stop_where_the_size_changes_run_their_own_lap(BarPastSizeChange past)
        {
            // BarsPastZoneChange OneLap, as before #1494: the lines that stop run their own bar's lap, 40 x 25 = 1000. The lap
            // leaves 80.9 mm clear, which S-01 warns of (Bars_that_stop_at_a_lap_are_counted_there): no minimum here.
            var input = new Input { Preferences = Input.With(pastSize: past, minimum: 0, pastChange: BarsPastZoneChange.OneLap) }
                .WithLongitudinal(0, 6000, 20, 25, 6000, 12000, 10, 20);

            PileSchedule schedule = input.Build();

            Expect.Only(schedule, PileRules.BarsOutsideZone);
            var expected = past == BarPastSizeChange.Larger
                ? new[] { (25.0, 7000, 20, 0.0, 7000.0), (20.0, 6000, 10, 6000.0, 12000.0) }
                : new[] { (25.0, 7000, 10, 0.0, 7000.0), (25.0, 6000, 10, 0.0, 6000.0), (20.0, 7000, 10, 5000.0, 12000.0) };
            Assert.Equal(expected, Lines(schedule));
        }

        public static IEnumerable<object[]> Ends()
        {
            // name, expected rule, the bar past a size change, the run past a zone change, zones (from, to, count, bar), the lines, the rings (per pile, to)
            yield return new object[] { "added at the top", PileRules.BarsOutsideZone, BarPastSizeChange.Larger, BarsPastZoneChange.None,
                new[] { 0.0, 500, 10, 20, 500, 12000, 16, 20 },
                new[] { (20.0, 12000, 16, 0.0, 12000.0) }, new[] { (6, 12000.0) } };
            yield return new object[] { "larger bars at the bottom", PileRules.ShortSizeLap, BarPastSizeChange.Larger, BarsPastZoneChange.None,
                new[] { 0.0, 11500, 16, 25, 11500, 12000, 16, 20 },
                new[] { (25.0, 12000, 16, 0.0, 12000.0), (20.0, 500, 16, 11500.0, 12000.0) }, new[] { (6, 12000.0) } };
            yield return new object[] { "smaller bars at the top", PileRules.ShortSizeLap, BarPastSizeChange.Smaller, BarsPastZoneChange.None,
                new[] { 0.0, 500, 16, 25, 500, 12000, 16, 20 },
                new[] { (20.0, 12000, 16, 0.0, 12000.0), (25.0, 500, 16, 0.0, 500.0) }, new[] { (1, 500.0), (5, 12000.0) } };
            // The 10 T32 bars lap 40 x 32 = 1280 down to 1780; the 8 T25 bars added for 500 to 780 start at the top and run
            // their lap, 1000, to 1780 too (BarsPastZoneChange OneLap): two runs alike but for their bar, kept apart, the
            // larger first.
            yield return new object[] { "added at the top beside larger bars that run alike", PileRules.BarsOutsideZone, BarPastSizeChange.Larger,
                BarsPastZoneChange.OneLap,
                new[] { 0.0, 500, 10, 32, 500, 780, 18, 25, 780, 12000, 10, 25 },
                new[] { (32.0, 1780, 10, 0.0, 1780.0), (25.0, 1780, 8, 0.0, 1780.0), (25.0, 11500, 10, 500.0, 12000.0) },
                new[] { (1, 1780.0), (5, 12000.0) } };
            // The same cage under the default: the 8 T25 bars end at 780, their zone's end (#1494).
            yield return new object[] { "added at the top, ending at their zone", PileRules.BarsOutsideZone, BarPastSizeChange.Larger,
                BarsPastZoneChange.None,
                new[] { 0.0, 500, 10, 32, 500, 780, 18, 25, 780, 12000, 10, 25 },
                new[] { (32.0, 1780, 10, 0.0, 1780.0), (25.0, 780, 8, 0.0, 780.0), (25.0, 11500, 10, 500.0, 12000.0) },
                new[] { (1, 1780.0), (5, 12000.0) } };
        }

        [Theory]
        [MemberData(nameof(Ends))]
        public void No_bar_starts_above_the_top_or_runs_past_the_bottom(string name, string expected, BarPastSizeChange pastSize,
            BarsPastZoneChange past, double[] zones, (double, int, int, double, double)[] lines, (int, double)[] rings)
        {
            // No minimum: from 500 to 1780 the OneLap case's 10 lapped pairs beside 8 T25 bars leave 81.6 mm clear (S-01).
            // Lengths to the whole mm, so that each bar's length is its extent.
            var input = new Input { Preferences = Input.With(pastSize: pastSize, minimum: 0, roundAsCode: false,
                                                             pastChange: past) }
                .WithLongitudinal(zones);

            PileSchedule schedule = input.Build();

            Assert.True(schedule.Issues.All(i => i.RuleId == expected), name + ": " + Expect.Describe(schedule));
            Assert.NotEmpty(schedule.Issues);
            Assert.Equal(lines, Lines(schedule));
            Assert.Equal(rings, Rings(schedule).Select(r => (r.Item1, r.Item3)));
        }

        public static IEnumerable<object[]> OptionsRefused()
        {
            // name, settings, the settings with the option's default, zones, the column, the value typed, the default, the last choice
            double[] sizes = { 0, 6000, 16, 25, 6000, 12000, 16, 20 };
            double[] rising = { 0, 6000, 12, 20, 6000, 12000, 16, 20 };
            double[] dropping = { 0, 6000, 16, 20, 6000, 12000, 12, 20 };
            double[] both = { 0, 6000, 10, 20, 6000, 12000, 16, 25 };
            PilePreferences larger = Input.With(pastSize: BarPastSizeChange.Larger),
                            atTop = Input.With(addedStart: AddedBarsStart.AtZoneTop);
            yield return new object[] { "bar past a size change, the size changes", Input.With(pastSize: (BarPastSizeChange)2), larger,
                                        sizes, PileTables.BarPastSizeChange, "2", "0", "1" };
            yield return new object[] { "bar past a size change, one size", Input.With(pastSize: (BarPastSizeChange)(-1)), larger,
                                        rising, PileTables.BarPastSizeChange, "-1", "0", "1" };
            yield return new object[] { "added bars, the count rises", Input.With(addedStart: (AddedBarsStart)3), atTop, rising,
                                        PileTables.AddedBarsStart, "3", "0", "2" };
            yield return new object[] { "added bars, the count stays", Input.With(addedStart: (AddedBarsStart)3), atTop, sizes,
                                        PileTables.AddedBarsStart, "3", "0", "2" };
            yield return new object[] { "added bars, both", Input.With(addedStart: (AddedBarsStart)3), atTop, both,
                                        PileTables.AddedBarsStart, "3", "0", "2" };
            yield return new object[] { "bars past a zone change", Input.With(pastChange: (BarsPastZoneChange)3),
                                        Input.With(pastChange: BarsPastZoneChange.None), dropping, PileTables.BarsPastZoneChange, "3", "0", "2" };
            yield return new object[] { "ring spread", Input.With(rings: (RingDistribution)3),
                                        Input.With(rings: RingDistribution.FromTopWithBottomRing), sizes, PileTables.RingDistribution, "3", "0", "2" };
            yield return new object[] { "spiral end turns", Input.With(endTurns: (SpiralEndTurns)(-1)),
                                        Input.With(endTurns: SpiralEndTurns.OneAndAHalf), sizes, PileTables.SpiralEndTurns, "-1", "0", "1" };
        }

        [Theory]
        [MemberData(nameof(OptionsRefused))]
        public void An_option_outside_its_choices_takes_its_default(string name, PilePreferences settings, PilePreferences defaults,
            double[] zones, string column, string typed, string used, string last)
        {
            PileSchedule schedule = new Input { Preferences = settings }.WithLongitudinal(zones).Build();

            Issue issue = Expect.Replaced(schedule, column, typed, used);
            Expect.Cell(issue.Cells.Single(), PileTables.Settings, 0, column);
            Assert.True(last == issue.Data["max"], name);
            Assert.Equal("true", issue.Data["whole"]);
            Expect.BuiltAs(new Input { Preferences = defaults }.WithLongitudinal(zones).Build(), schedule);
        }

        [Theory]
        [InlineData(12010.0, true, 25L, 12000.0)]     // the owner's example: a full bar of 12025 from 12010
        [InlineData(11990.0, true, 25L, 11975.0)]
        [InlineData(12000.5, false, 1L, 12000.0)]
        public void A_stock_length_that_is_not_a_multiple_of_the_step_is_cut_to_the_step_below(double stock, bool roundAsCode, long step,
                                                                                               double used)
        {
            // Every cut length is rounded up to the step, so a stock length off the step would schedule a full bar longer than its
            // stock bar (#697): the bars are cut from the step below it (#1839). An 18 m cage has full bars.
            PileSchedule schedule = Cage(18000, Input.With(stock: stock, roundAsCode: roundAsCode), 0, 18000, 16, 20).Build();

            Issue issue = Expect.Replaced(schedule, PileTables.StockLength, stock.ToString(CultureInfo.InvariantCulture),
                                          used.ToString(CultureInfo.InvariantCulture));
            Expect.Cell(issue.Cells.Single(), PileTables.Settings, 0, PileTables.StockLength);
            Assert.Equal(step, (long)Number(issue, "step"));
            Assert.Equal(new[] { "field", "step", "used", "value" }, issue.Data.Keys.OrderBy(k => k, StringComparer.Ordinal));
            Assert.Equal(used, Expect.Type(schedule, "P1").Bars.Max(b => b.Length));
            Expect.BuiltAs(Cage(18000, Input.With(stock: used, roundAsCode: roundAsCode), 0, 18000, 16, 20).Build(), schedule);
        }

        [Theory]
        [InlineData(12010.0, false)]
        [InlineData(12025.0, true)]
        [InlineData(1000.0, true)]
        [InlineData(30000.0, true)]
        public void A_stock_length_on_the_step_is_taken_and_no_full_bar_is_longer(double stock, bool roundAsCode)
        {
            var input = new Input { Preferences = Input.With(stock: stock, roundAsCode: roundAsCode) };
            input.Types[0] = new PileTypeRow(0, "P1", 1000, 75, 40000, 2);
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 40000, 16, 20);
            input.Spiral[0] = new SpiralZoneRow(0, "P1", 0, 40000, 10, 150);
            input.Rings[0] = new RingZoneRow(0, "P1", 0, 40000, 16, 2500);

            PileSchedule schedule = input.Build();

            Assert.DoesNotContain(schedule.Issues, i => i.RuleId == PileRules.ValueImpossible);
            // A ring of about 3 m is longer than a 1 m stock bar, and made at its length with a Warning of its own (K-02).
            bool ringsLonger = schedule.Issues.Any(i => i.RuleId == PileRules.RingLongerThanStock);
            Assert.Equal(stock == 1000, ringsLonger);
            Assert.All(Expect.Type(schedule, "P1").Bars.Where(b => !(ringsLonger && b.Role == BarRole.Ring)),
                       b => Assert.True(b.Length <= stock, b.Mark + " is " + b.Length));
        }

        [Fact]
        public void The_checks_that_read_the_stock_read_the_length_used()
        {
            // A T32 ring of 13025 mm is longer than the 12000 a stock length of 12010 is cut as (K-02).
            var input = new Input { Preferences = Input.With(stock: 12010) };
            input.Types[0] = new PileTypeRow(0, "P1", 4000, 75, 12000, 2);
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 32);
            input.Rings[0] = new RingZoneRow(0, "P1", 0, 12000, 32, 2500);

            PileSchedule schedule = input.Build();

            Assert.Equal("25", Expect.Replaced(schedule, PileTables.StockLength, "12010", "12000").Data["step"]);
            Assert.Equal(12000.0, Number(Expect.Single(schedule, PileRules.RingLongerThanStock), "stock"));
            Expect.Only(schedule, PileRules.ValueImpossible, PileRules.RingLongerThanStock);
        }

        [Theory]
        [InlineData(true, "12000")]      // the default reference's step, 25 mm
        [InlineData(false, "12010")]     // the whole mm
        public void A_stock_length_out_of_range_is_not_held_to_the_step_and_one_in_it_is_by_the_reference_used(bool roundAsCode,
                                                                                                               string used)
        {
            // One finding on the cell: the range's.
            PileSchedule below = new Input { Preferences = Input.With(stock: 999.5, roundAsCode: roundAsCode) }.Build();
            Assert.False(Expect.Replaced(below, PileTables.StockLength, "999.5", "12000").Data.ContainsKey("step"));

            // A refused reference takes the default one, whose step is known (#1556), so the stock length is held to it.
            PileSchedule both = new Input
            {
                Preferences = Input.With(stock: 12010.5, roundAsCode: roundAsCode, shapes: (BarShapeReference)(-1)),
            }.Build();
            Expect.Only(both, PileRules.ValueImpossible);
            Assert.Equal(new[] { (PileTables.BarShapeReference, "0"), (PileTables.StockLength, used) },
                         both.Issues.Select(i => (i.Data["field"], i.Data["used"])));
        }

        [Fact]
        public void A_box_neither_ticked_nor_cleared_is_read_as_ticked()
        {
            // A box that holds neither TRUE nor FALSE is read as a blank one, which is ticked (#1556).
            PileSchedule schedule = Cage(18000, Input.With(roundAsCode: null), 0, 18000, 16, 20).Build();

            Issue issue = Expect.Replaced(schedule, PileTables.RoundAsCode, "-1", "1");
            Expect.Cell(issue.Cells.Single(), PileTables.Settings, 0, PileTables.RoundAsCode);
            Assert.Equal("1", issue.Data["max"]);
            Assert.Equal("true", issue.Data["whole"]);
            Expect.BuiltAs(Cage(18000, Input.With(roundAsCode: true), 0, 18000, 16, 20).Build(), schedule);

            // The stock length is held to the ticked box's step, 25 mm: 12010.5 is cut as 12000.
            PileSchedule offStep = new Input { Preferences = Input.With(stock: 12010.5, roundAsCode: null) }.Build();
            Assert.Equal(new[] { (PileTables.RoundAsCode, "1"), (PileTables.StockLength, "12000") },
                         offStep.Issues.Select(i => (i.Data["field"], i.Data["used"])));
        }

        [Theory]
        [InlineData(2)]     // past BS 8666:2005, the last of the two editions (#1555)
        [InlineData(-1)]
        public void A_shape_reference_refused_is_the_default_edition_for_every_bar(int reference)
        {
            var input = new Input { Preferences = Input.With(shapes: (BarShapeReference)reference) };

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Replaced(schedule, PileTables.BarShapeReference, reference.ToString(CultureInfo.InvariantCulture), "0");
            Expect.Cell(issue.Cells.Single(), PileTables.Settings, 0, PileTables.BarShapeReference);
            Assert.Equal("1", issue.Data["max"]);
            Assert.Equal("true", issue.Data["whole"]);
            Assert.All(Expect.Type(schedule, "P1").Bars, b => Assert.Equal(BarShapeReference.Bs8666Of2020, b.ShapeReference));
            Expect.BuiltAs(new Input { Preferences = Input.With(shapes: BarShapeReference.Bs8666Of2020) }.Build(), schedule);
        }

        [Fact]
        public void Every_bar_and_type_carries_the_projects_shape_reference()
        {
            PileTypeSchedule p1 = Expect.Type(new Input().Build(), "P1");

            Assert.Equal(BarShapeReference.Bs8666Of2005, p1.ShapeReference);
            Assert.All(p1.Bars, b => Assert.Equal(BarShapeReference.Bs8666Of2005, b.ShapeReference));
        }

        [Theory]
        [InlineData(false)]     // one bar size: a ring's room needs no place
        [InlineData(true)]      // the size changes: which bars a ring sits inside needs its place, the default spread's
        public void A_rings_room_is_checked_beside_a_ring_spread_refused(bool sizesVary)
        {
            // The 300 mm pile, 130 mm inside the spiral: a T50 ring inside T40 bars has no room.
            var input = new Input { Preferences = Input.With(minimum: 0, rings: (RingDistribution)3) }
                .WithLongitudinal(sizesVary ? new[] { 0.0, 6000, 6, 40, 6000, 12000, 6, 20 } : new[] { 0.0, 12000, 6, 40 });
            input.Types[0] = new PileTypeRow(0, "P1", 300, 75, 12000, 2);
            input.Rings[0] = new RingZoneRow(0, "P1", 0, 12000, 50, 2500);

            PileSchedule schedule = input.Build();

            Assert.Equal(PileTables.RingDistribution, Expect.Single(schedule, PileRules.ValueImpossible).Data["field"]);
            Assert.Equal("ring", Expect.Single(schedule, PileRules.NoRoom).Data["part"]);
            Assert.Empty(Expect.Bars(Expect.Type(schedule, "P1"), BarRole.Ring));
        }

        [Fact]
        public void A_longitudinal_lap_refused_is_a_blank_ones_in_every_type()
        {
            PileSchedule schedule = OneAndTwoSizes(-5).Build();

            Expect.Replaced(schedule, PileTables.LapLongitudinal, "-5", "blank");
            Expect.BuiltAs(OneAndTwoSizes(double.NaN).Build(), schedule);
        }

        /// <summary>The sample pile, and P2, whose longitudinal bars change size and so size its rings by their arrangement.</summary>
        private static Input OneAndTwoSizes(double lapLong)
        {
            var input = new Input { Preferences = Input.With(lapLong: lapLong) };
            input.Types.Add(new PileTypeRow(1, "P2", 1000, 75, 12000, 2));
            input.Longitudinal.Add(new LongitudinalZoneRow(1, "P2", 0, 6000, 16, 25));
            input.Longitudinal.Add(new LongitudinalZoneRow(2, "P2", 6000, 12000, 16, 20));
            input.Spiral.Add(new SpiralZoneRow(1, "P2", 0, 12000, 10, 150));
            input.Rings.Add(new RingZoneRow(1, "P2", 0, 12000, 16, 2500));
            return input;
        }

        [Fact]
        public void A_bar_size_refused_is_not_a_size_the_bars_change_to()
        {
            // T25, then a T70 that V-01 refuses: the bars have one valid size, so the rings all sit inside the T25.
            PileSchedule schedule = new Input().WithLongitudinal(0, 6000, 16, 25, 6000, 12000, 16, 70).Build();

            Assert.All(Rings(schedule), ring => Assert.Equal(RingLength(25), ring.Item4));
            Assert.NotEmpty(Rings(schedule));
        }

        [Fact]
        public void A_bar_on_the_end_of_its_range_is_a_size_the_bars_change_from()
        {
            // T4, the smallest bar V-01 accepts, then T20: the size changes, so the rings down to 6 m sit inside the T4 bars, which run on.
            // A lap of 75 bar diameters is 300 mm with the T4, the shortest K-03 accepts.
            var input = new Input { Preferences = Input.With(lapLong: 75, pastSize: BarPastSizeChange.Smaller) }.WithLongitudinal(0, 6000, 16, 4, 6000, 12000, 16, 20);

            PileSchedule schedule = input.Build();

            Expect.Only(schedule);
            Assert.Equal(new[] { (3, 0.0, 6000.0, RingLength(4)), (3, 6000.0, 12000.0, RingLength(20)) }, Rings(schedule));
        }

        [Theory]
        [InlineData("count", 0.0, 6000.0, 0.0, PileRules.ValueImpossible)]
        [InlineData("from", double.NaN, 6000.0, 16.0, PileRules.ValueImpossible)]
        [InlineData("gap", 0.0, 5500.0, 16.0, PileRules.ZonesDoNotCover)]
        public void Where_the_size_changes_what_stops_the_bars_arrangement_stops_the_rings(string name, double from, double to,
                                                                                           double count, string rule)
        {
            var input = new Input().WithLongitudinal(from, to, count, 25, 6000, 12000, 16, 20);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, rule);
            Expect.Blocks(issue, (OutputKind.LongitudinalBars, "P1"), (OutputKind.RingBars, "P1"));
            Assert.True(issue.Blocks.Count == 2, name);
            Expect.Only(schedule, rule);
            Assert.Equal(new[] { BarRole.Longitudinal, BarRole.Ring }, Expect.Type(schedule, "P1").Blocked);
        }

        [Fact]
        public void A_lap_of_more_than_half_a_stock_bar_is_run_past_the_size_change_and_sizes_the_rings()
        {
            // 200 x 32 = 6400, more than half a stock bar (K-01): the T32 bars run it past 6 m to the bottom, and every ring sits
            // inside them.
            var input = new Input { Preferences = Input.With(lapLong: 200) }.WithLongitudinal(0, 6000, 16, 32, 6000, 12000, 16, 20);

            PileSchedule schedule = input.Build();

            Assert.Empty(Expect.Single(schedule, PileRules.LapTooLong).Blocks);
            Expect.Only(schedule, PileRules.LapTooLong, PileRules.ShortSizeLap);
            Issue shortened = Expect.Single(schedule, PileRules.ShortSizeLap);
            Assert.Equal(("6000", "6400"), (shortened.Data["used"], shortened.Data["lap"]));
            Assert.Equal(new[] { (32.0, 12000, 16, 0.0, 12000.0), (20.0, 6000, 16, 6000.0, 12000.0) }, Lines(schedule));
            Assert.Equal(new[] { (6, 0.0, 12000.0, RingLength(32)) }, Rings(schedule));
        }

        [Theory]
        [InlineData(40.0, true)]      // 250 - 2 x 75 - 2 x 10 = 80 mm inside the spiral: two T40 leave no room
        [InlineData(30.0, false)]
        public void The_cage_fits_when_its_largest_bar_does(double lower, bool noRoom)
        {
            var input = new Input().WithLongitudinal(0, 6000, 6, 20, 6000, 12000, 6, lower);
            input.Types[0] = new PileTypeRow(0, "P1", 250, 75, 12000, 2);

            PileSchedule schedule = input.Build();

            var found = schedule.Issues.Where(i => i.RuleId == PileRules.NoRoom && i.Data["part"] == "cage").ToList();
            Assert.True((noRoom ? 1 : 0) == found.Count, Expect.Describe(schedule));
            if (noRoom) Assert.Equal(0.0, Number(found[0], "room"), 9);
        }

        [Fact]
        public void A_ring_has_room_by_the_bars_where_it_sits()
        {
            // 300 - 2 x 75 - 2 x 10 = 130 mm inside the spiral: a T50 ring inside T40 bars has 130 - 80 - 50 = 0, inside T20
            // bars 40. The T40 bars run their lap, 1600, down to 7600.
            var input = new Input { Preferences = Input.With(minimum: 0) }.WithLongitudinal(0, 6000, 6, 40, 6000, 12000, 6, 20);
            input.Types[0] = new PileTypeRow(0, "P1", 300, 75, 12000, 2);
            input.Rings.Clear();
            input.Rings.Add(new RingZoneRow(0, "P1", 0, 7000, 50, 3500));       // 75, 3575, 7000
            input.Rings.Add(new RingZoneRow(1, "P1", 7000, 12000, 50, 2500));   // 9500, 12000

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.NoRoom);
            Assert.Equal("ring", issue.Data["part"]);
            Assert.Equal(0.0, Number(issue, "room"), 9);
            Expect.Cell(issue.Cells.Single(), PileTables.Rings, 0, PileTables.Bar);
            // Where they lap, the T40 and T20 bars overlap, -15 mm clear: S-01 warns of it.
            Expect.Only(schedule, PileRules.NoRoom, PileRules.ClearSpacing);
        }

        [Fact]
        public void A_ring_zone_across_a_size_change_has_room_by_its_larger_bars()
        {
            // One T50 ring zone in the pile above: its rings at 75 to 7575 sit inside the T40 bars, with no room; those at
            // 10075 and 12000, inside the T20 bars, would fit.
            PileSchedule schedule = RingsAcrossT40AndT20(12000).Build();

            Issue issue = Expect.Single(schedule, PileRules.NoRoom);
            Assert.Equal("ring", issue.Data["part"]);
            Assert.Equal(0.0, Number(issue, "room"), 9);
            Expect.Only(schedule, PileRules.NoRoom, PileRules.ClearSpacing);     // the lapped bars overlap, as above
        }

        [Fact]
        public void A_cage_refused_leaves_unknown_which_bars_the_rings_sit_inside_where_the_size_changes()
        {
            // The runs end at the cage bottom, so they read the cage length: with it refused, which bars each ring sits inside,
            // and so its room, is unknown (owner ruling R4: a check is made only when the values it reads are valid).
            PileSchedule schedule = RingsAcrossT40AndT20(200001).Build();

            Assert.Equal(PileTables.CageLength, Expect.Single(schedule, PileRules.ValueImpossible).Data["field"]);
            Expect.Only(schedule, PileRules.ValueImpossible);
        }

        /// <summary>The 300 mm pile above, 6T40 to 6 m then 6T20, with one T50 ring zone: 75, 2575, 5075, 7575, 10075, 12000.</summary>
        private static Input RingsAcrossT40AndT20(double cage)
        {
            var input = new Input { Preferences = Input.With(minimum: 0) }.WithLongitudinal(0, 6000, 6, 40, 6000, 12000, 6, 20);
            input.Types[0] = new PileTypeRow(0, "P1", 300, 75, cage, 2);
            input.Rings[0] = new RingZoneRow(0, "P1", 0, 12000, 50, 2500);
            return input;
        }

        [Fact]
        public void A_ring_longer_than_a_stock_bar_is_found_inside_the_smallest_bars()
        {
            // 3660 - 2 x 75 - 2 x 10 = 3490 mm inside the spiral: a T32 ring inside the T32 bars is 11943 mm, inside the T20
            // bars below 7280 it is 12018, 12025 on the schedule (lengths up to 25 mm, the default).
            var input = new Input().WithLongitudinal(0, 6000, 16, 32, 6000, 12000, 16, 20);
            input.Types[0] = new PileTypeRow(0, "P1", 3660, 75, 12000, 2);
            input.Rings[0] = new RingZoneRow(0, "P1", 0, 12000, 32, 2500);

            PileSchedule schedule = input.Build();

            Assert.Equal("12025", Expect.Single(schedule, PileRules.RingLongerThanStock).Data["length"]);
            Expect.Only(schedule, PileRules.RingLongerThanStock);
        }

        [Fact]
        public void Each_zones_spacing_is_measured_with_its_own_bar()
        {
            // 16T25: (830 - 25) sin(pi / 16) - 25 = 132 mm clear, under 135; 16T20: 138 mm. The lap where the size changes has
            // a warning of its own, with its lapped pairs (S-01 at the laps, below).
            var input = new Input { Preferences = Input.With(minimum: 135) }.WithLongitudinal(0, 6000, 16, 25, 6000, 12000, 16, 20);

            PileSchedule schedule = input.Build();

            Issue issue = schedule.Issues.Single(i => i.RuleId == PileRules.ClearSpacing && !i.Data.ContainsKey("lap"));
            Assert.Equal(6000.0, Number(issue, "to"));
            Assert.Equal((830 - 25) * Math.Sin(Math.PI / 16) - 25, Number(issue, "clear"), 9);
            Assert.Equal("pairs", schedule.Issues.Single(i => i.RuleId == PileRules.ClearSpacing && i.Data.ContainsKey("lap"))
                                                 .Data["lap"]);
            Expect.Only(schedule, PileRules.ClearSpacing);
        }

        public static IEnumerable<object[]> RingZonesWithNoRingToPlace()
        {
            // name, the longitudinal zones (from, to, count, bar), the T16 ring zones (from, to, spacing), the one issue, the
            // rings per pile. No zone here has a ring of its own to place: that is an issue, never an exception (#245 item 27, #1594).
            var sizes = new[] { 0.0, 6000, 16, 25, 6000, 12000, 16, 20 };
            var oneSize = new[] { 0.0, 12000, 16, 20 };
            yield return new object[] { "a spacing refused where the size changes", sizes, new[] { 0.0, 12000, double.NaN },
                                        PileRules.ValueImpossible, 0 };
            yield return new object[] { "a zone whose one ring is the zone above's", sizes,
                                        new[] { 0.0, 6000, 1975, 6000, 7000, 2000, 7000, 12000, 2500 }, PileRules.EmptyRingZone, 7 };
            yield return new object[] { "rings past the cage bottom where the size changes", sizes, new[] { 0.0, 12500, 2500 },
                                        PileRules.ZonesDoNotCover, 5 };     // cut at 12 m: 75, 2575, 5075, 7575, 10075
            yield return new object[] { "a spacing refused below a zone that places its rings", oneSize,
                                        new[] { 0.0, 6000, 2000, 6000, 12000, double.NaN }, PileRules.ValueImpossible, 0 };
        }

        [Theory]
        [MemberData(nameof(RingZonesWithNoRingToPlace))]
        public void A_ring_zone_with_no_ring_of_its_own_to_place_is_an_issue(string name, double[] longitudinal,
            double[] rings, string rule, int perPile)
        {
            // Rings from the top alone: the one spread where a zone can have no ring of its own; the others give each zone
            // its bottom ring.
            var input = new Input { Preferences = Input.With(rings: RingDistribution.FromTop) }.WithLongitudinal(longitudinal);
            input.Rings.Clear();
            for (int i = 0; i < rings.Length / 3; i++)
                input.Rings.Add(new RingZoneRow(i, "P1", rings[3 * i], rings[3 * i + 1], 16, rings[3 * i + 2]));

            PileSchedule schedule = input.Build();

            Assert.True(new[] { rule }.SequenceEqual(schedule.Issues.Select(i => i.RuleId)), name + ": " + Expect.Describe(schedule));
            Assert.True(perPile == Expect.Bars(Expect.Type(schedule, "P1"), BarRole.Ring).Sum(b => b.PerPile),
                        name + ": " + Expect.Describe(schedule));
        }

        /// <summary>
        /// Z-05 (#1594), with its cells and what it says of the zone. Every spread can leave out a zone that ends above the first
        /// ring's level, 75; only From top one whose ring the zone above has. A zone that ends at 75 has its ring.
        /// </summary>
        [Theory]
        [InlineData(RingDistribution.FromTop, 6075, 7000, "shared", 6075)]
        [InlineData(RingDistribution.FromTop, 6075, 8075, null, 0)]         // its next ring is at its end
        [InlineData(RingDistribution.FromTop, 6000, 7000, null, 0)]         // the zone above has its last at 4,075: this one's is at 6,000
        [InlineData(RingDistribution.FromTopWithBottomRing, 6075, 7000, null, 0)]
        [InlineData(RingDistribution.EvenWithBothEnds, 6075, 7000, null, 0)]
        [InlineData(RingDistribution.FromTop, 40, 7000, "head", 75)]
        [InlineData(RingDistribution.FromTopWithBottomRing, 40, 7000, "head", 75)]
        [InlineData(RingDistribution.EvenWithBothEnds, 40, 7000, "head", 75)]
        [InlineData(RingDistribution.FromTopWithBottomRing, 75, 7000, null, 0)]
        public void A_ring_zone_left_with_no_ring_is_told(RingDistribution distribution, double first, double second, string problem, double level)
        {
            var input = new Input { Preferences = Input.With(rings: distribution) };
            input.Rings.Clear();
            double[] ends = { 0, first, second, 12000 };
            for (int i = 0; i < 3; i++) input.Rings.Add(new RingZoneRow(i, "P1", ends[i], ends[i + 1], 16, 2000));

            PileSchedule schedule = input.Build();

            Assert.Equal(problem == null ? 0 : 1, schedule.Issues.Count(i => i.RuleId != PileRules.RingGapsDiffer));
            if (problem == null) return;
            Issue issue = Expect.Single(schedule, PileRules.EmptyRingZone);
            Assert.Equal((IssueSeverity.Warning, problem, level), (issue.Severity, issue.Data["problem"], Number(issue, "first")));
            Assert.Empty(issue.Blocks);
            Assert.Equal(problem == "head" ? new[] { (0, "To") } : new[] { (1, "Spacing"), (1, "To") }, issue.Cells.Select(c => (c.Row, c.Column)));
        }

        [Fact]
        public void A_run_longer_than_a_stock_bar_is_cut_with_its_own_bars_lap_below_a_size_change()
        {
            // 16T32 to 2 m, then 16T20 to the bottom of a 20 m cage: the T32 bars run their 1280 mm lap down to 3280; the T20
            // run, 18000 mm, takes a 12 m stock bar and the rest with a T20 lap, 6000 + 800.
            // Lengths to the whole mm, so that each bar's length is its extent.
            var input = new Input { Preferences = Input.With(roundAsCode: false) }
                .WithLongitudinal(0, 2000, 16, 32, 2000, 20000, 16, 20);
            input.Types[0] = new PileTypeRow(0, "P1", 1000, 75, 20000, 2);
            input.Spiral[0] = new SpiralZoneRow(0, "P1", 0, 20000, 10, 150);
            input.Rings[0] = new RingZoneRow(0, "P1", 0, 20000, 16, 2500);
            input.Piles.Clear();

            PileSchedule schedule = input.Build();

            Expect.Only(schedule, PileRules.RunOverStock);
            Assert.Equal(new[] { (32.0, 3280, 16), (20.0, 12000, 16), (20.0, 6800, 16) },
                         Lines(schedule).Select(l => (l.Item1, l.Item2, l.Item3)));
        }

        [Fact]
        public void Zones_find_their_type_as_the_types_table_writes_the_mark_where_the_size_changes()
        {
            // Which sizes the bars change between is read before the zones are: with the mark written " p1 ", the T25 and
            // T20 zones still make two ring marks, as P1's do.
            var input = new Input();
            input.Longitudinal.Clear();
            input.Longitudinal.Add(new LongitudinalZoneRow(0, " p1 ", 0, 6000, 16, 25));
            input.Longitudinal.Add(new LongitudinalZoneRow(1, " p1 ", 6000, 12000, 16, 20));

            PileSchedule schedule = input.Build();

            Expect.Only(schedule);
            Assert.Equal(new[] { (3, 0.0, 7000.0, RingLength(25)), (3, 7000.0, 12000.0, RingLength(20)) }, Rings(schedule));
        }

        // ---- Where the count drops: how far the bars that stop run (#1494, #1500) ------------------------------------

        [Theory]
        [InlineData(BarsPastZoneChange.None, double.NaN, 6000.0)]          // the default: the zone's end, the design drawing's
        [InlineData(BarsPastZoneChange.OneLap, double.NaN, 6800.0)]        // one lap, 40 x 20 = 800, as before #1494
        [InlineData(BarsPastZoneChange.TypedLength, 500.0, 6500.0)]
        [InlineData(BarsPastZoneChange.None, 500.0, 6000.0)]               // a length typed but not chosen is not read
        public void Bars_that_stop_end_at_their_zone_or_run_past_it_as_the_option_says(BarsPastZoneChange past, double length,
                                                                                       double end)
        {
            // 16T20 to 6 m, then 12T20: the 4 lines that stop.
            var input = new Input { Preferences = Input.With(pastChange: past, pastChangeLength: length) }
                .WithLongitudinal(0, 6000, 16, 20, 6000, 12000, 12, 20);

            PileSchedule schedule = input.Build();

            Expect.Only(schedule, PileRules.BarsOutsideZone);
            Assert.Equal(new[] { (20.0, 12000, 12, 0.0, 12000.0), (20.0, (int)end, 4, 0.0, end) }, Lines(schedule));
        }

        [Theory]
        [InlineData(0.0, 6000.0)]          // the ends of the range, 0 to 5000 mm: 0 ends the bars at their zone
        [InlineData(5000.0, 11000.0)]
        public void A_typed_length_from_0_to_5000_is_taken(double length, double end)
        {
            var input = new Input { Preferences = Input.With(pastChange: BarsPastZoneChange.TypedLength, pastChangeLength: length) }
                .WithLongitudinal(0, 6000, 16, 20, 6000, 12000, 12, 20);

            PileSchedule schedule = input.Build();

            Expect.Only(schedule, PileRules.BarsOutsideZone);
            Assert.Equal(new[] { (20.0, 12000, 12, 0.0, 12000.0), (20.0, (int)end, 4, 0.0, end) }, Lines(schedule));
        }

        [Fact]
        public void A_run_past_the_zone_stops_at_the_cage_bottom()
        {
            // The 8 lines that stop at 11500 would run 5000 further: they stop at the bottom, 12000, and join the 8
            // full-length lines in one bar.
            var input = new Input { Preferences = Input.With(pastChange: BarsPastZoneChange.TypedLength, pastChangeLength: 5000) }
                .WithLongitudinal(0, 11500, 16, 20, 11500, 12000, 8, 20);

            PileSchedule schedule = input.Build();

            Expect.Only(schedule, PileRules.BarsOutsideZone);
            Assert.Equal(new[] { (20.0, 12000, 16, 0.0, 12000.0) }, Lines(schedule));
        }

        [Fact]
        public void The_bars_that_stop_at_their_zone_are_not_at_the_lap()
        {
            // 20T25 then 10T20 at 6 m: the 10 lines that go on lap 1000 down to 7 m, and the 10 that stop end at 6000. From 6
            // to 7 m the 10 lapped pairs are alone, (830 - 25) sin(pi/10) - 45 = 203.8 mm, and 20T25 alone leaves 100.9: no
            // S-01, where one lap past gives 20 places there (Bars_that_stop_at_a_lap_are_counted_there).
            var input = new Input().WithLongitudinal(0, 6000, 20, 25, 6000, 12000, 10, 20);

            Expect.Only(input.Build());
        }

        [Theory]
        [InlineData(BarsPastZoneChange.TypedLength, 5001.0)]
        [InlineData(BarsPastZoneChange.TypedLength, -1.0)]
        [InlineData(BarsPastZoneChange.TypedLength, double.NaN)]     // blank, and chosen
        [InlineData(BarsPastZoneChange.None, 5001.0)]                // typed and not read
        public void A_typed_length_blank_or_out_of_its_range_runs_the_bars_no_further_than_their_zone(BarsPastZoneChange past,
                                                                                                      double length)
        {
            PileSchedule schedule = Dropping(past, length).Build();

            Issue issue = Expect.Replaced(schedule, PileTables.BarsPastZoneChangeLength, length.ToString(CultureInfo.InvariantCulture), "0");
            Expect.Cell(issue.Cells.Single(), PileTables.Settings, 0, PileTables.BarsPastZoneChangeLength);
            Assert.Equal("0", issue.Data["min"]);
            Assert.Equal("5000", issue.Data["max"]);
            Assert.Equal(new[] { (20.0, 12000, 12, 0.0, 12000.0), (20.0, 6000, 4, 0.0, 6000.0) }, Lines(schedule));
            Expect.BuiltAs(Dropping(BarsPastZoneChange.None, double.NaN).Build(), schedule);
        }

        /// <summary>P1's 16T20 are 12 below 6 m; P2's count stays and P3's rises, so neither reads the length.</summary>
        private static Input Dropping(BarsPastZoneChange past, double length)
        {
            var input = new Input { Preferences = Input.With(pastChange: past, pastChangeLength: length) }
                .WithLongitudinal(0, 6000, 16, 20, 6000, 12000, 12, 20);
            AddSteadyType(input);
            AddRisingType(input);
            return input;
        }

        [Fact]
        public void A_refused_length_where_the_size_changes_leaves_the_rings_sized_by_the_length_used()
        {
            // 20T25 then 10T20 at 6 m: the rings sit inside the bars' arrangement.
            double[] zones = { 0, 6000, 20, 25, 6000, 12000, 10, 20 };
            PileSchedule schedule = new Input { Preferences = Input.With(pastChange: BarsPastZoneChange.TypedLength, pastChangeLength: 5001) }
                .WithLongitudinal(zones).Build();

            Expect.Replaced(schedule, PileTables.BarsPastZoneChangeLength, "5001", "0");
            Expect.BuiltAs(new Input().WithLongitudinal(zones).Build(), schedule);
        }

        /// <summary>
        /// A second type, P2, with 16T25 to 6 m and then 16T20: its count stays 16 across the zone change and never drops, so
        /// a refusal of Bars past zone change must leave it alone, as it must a count that rises (#1534's gate, round 2).
        /// </summary>
        private static void AddSteadyType(Input input)
        {
            input.Types.Add(new PileTypeRow(1, "P2", 1000, 75, 12000, 2));
            input.Longitudinal.Add(new LongitudinalZoneRow(input.Longitudinal.Count, "P2", 0, 6000, 16, 25));
            input.Longitudinal.Add(new LongitudinalZoneRow(input.Longitudinal.Count, "P2", 6000, 12000, 16, 20));
            input.Spiral.Add(new SpiralZoneRow(1, "P2", 0, 12000, 10, 150));
            input.Rings.Add(new RingZoneRow(1, "P2", 0, 12000, 16, 2500));
        }

        /// <summary>
        /// A third type, P3, with 12T20 to 6 m and then 16T20: its count rises and never drops, so it reads Added bars start
        /// and never Bars past zone change, and a refusal of the second must leave it alone (#1534's gate, tests SHOULD-1).
        /// </summary>
        private static void AddRisingType(Input input)
        {
            input.Types.Add(new PileTypeRow(input.Types.Count, "P3", 1000, 75, 12000, 2));
            input.Longitudinal.Add(new LongitudinalZoneRow(input.Longitudinal.Count, "P3", 0, 6000, 12, 20));
            input.Longitudinal.Add(new LongitudinalZoneRow(input.Longitudinal.Count, "P3", 6000, 12000, 16, 20));
            input.Spiral.Add(new SpiralZoneRow(input.Spiral.Count, "P3", 0, 12000, 10, 150));
            input.Rings.Add(new RingZoneRow(input.Rings.Count, "P3", 0, 12000, 16, 2500));
        }

        // ---- F-01, K-01, K-02, K-03 ----------------------------------------------------------------------------

        [Fact]
        public void A_cage_with_no_room_inside_the_pile_stops_every_bar()
        {
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "P1", 200, 75, 12000, 2);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.NoRoom);
            Assert.Equal("cage", issue.Data["part"]);
            Assert.Equal(-10.0, Number(issue, "room"), 9);
            Expect.Blocks(issue, (OutputKind.LongitudinalBars, "P1"), (OutputKind.SpiralBars, "P1"), (OutputKind.RingBars, "P1"));
            Assert.Empty(Expect.Type(schedule, "P1").Bars);
            Assert.Null(Expect.Type(schedule, "P1").SpiralInsideDiameter);
        }

        [Fact]
        public void A_ring_with_no_room_inside_the_longitudinal_bars_is_left_out_alone()
        {
            // 260 - 2 x 75 - 2 x 10 = 90 mm inside the spiral, 50 inside the T20 bars: a T60 ring has no room and a T16 has.
            var input = new Input().WithLongitudinal(0, 12000, 3, 20);
            input.Types[0] = new PileTypeRow(0, "P1", 260, 75, 12000, 2);
            input.Rings[0] = new RingZoneRow(0, "P1", 0, 6000, 60, 2500);
            input.Rings.Add(new RingZoneRow(1, "P1", 6000, 12000, 16, 2500));

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.NoRoom);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Assert.Equal("ring", issue.Data["part"]);
            Expect.Cell(issue.Cells.Single(), PileTables.Rings, 0, PileTables.Bar);
            Assert.Empty(issue.Blocks);     // not every ring
            Expect.Only(schedule, PileRules.NoRoom, PileRules.ClearSpacing);
            Assert.False(schedule.IsComplete);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Equal(new[] { BarRole.Longitudinal, BarRole.Spiral, BarRole.Ring }, p1.Bars.Select(b => b.Role).Distinct());
            Assert.All(Expect.Bars(p1, BarRole.Ring), b => Assert.Equal(16.0, b.Bar));
            Assert.Equal(0, Assert.Single(p1.RingZonesLeftOut).Row);

            // A stopped ring type is in Blocked, whole: its zones are not told twice.
            input.Rings[1] = new RingZoneRow(1, "P1", 6000, 12000, double.NaN, 2500);
            p1 = Expect.Type(input.Build(), "P1");
            Assert.Contains(BarRole.Ring, p1.Blocked);
            Assert.Empty(p1.RingZonesLeftOut);
        }

        [Theory]
        [InlineData(PileTables.Spacing, 12000.0, 40.0, double.NaN)]
        [InlineData(PileTables.StockLength, double.NaN, 40.0, 2500.0)]
        [InlineData(PileTables.LapRing, 12000.0, 250.0, 2500.0)]
        public void A_ring_with_no_room_is_found_beside_a_refused_value_the_check_does_not_read(string field, double stock,
                                                                                               double lapRing, double spacing)
        {
            // F-01 reads the section, the spiral, the ring's bar and the bars it sits inside, never the ring spacing, the
            // stock length or the ring lap (owner ruling R4).
            var input = new Input { Preferences = Input.With(stock: stock, lapRing: lapRing) };
            input.Types[0] = new PileTypeRow(0, "P1", 260, 75, 12000, 2);
            input.Rings[0] = new RingZoneRow(0, "P1", 0, 12000, 60, spacing);

            PileSchedule schedule = input.Build();

            Assert.Equal("ring", Expect.Single(schedule, PileRules.NoRoom).Data["part"]);
            Assert.Equal(field, Expect.Single(schedule, PileRules.ValueImpossible).Data["field"]);
            Expect.Only(schedule, PileRules.NoRoom, PileRules.ValueImpossible, PileRules.ClearSpacing);
        }

        [Fact]
        public void A_longitudinal_lap_of_half_a_stock_bar_is_used_as_typed()
        {
            // 200 x 32 = 6400: over 18 m, a 12 m stock bar and the rest with its lap, 6000 + 6400.
            var input = Cage(18000, Input.With(stock: 12500, lapLong: 200), 0, 18000, 16, 32);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.LapTooLong);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Assert.Equal("longitudinal", issue.Data["role"]);
            Assert.Equal(6400.0, Number(issue, "lap"));
            Assert.Equal(12500.0, Number(issue, "stock"));
            Assert.False(issue.Data.ContainsKey("used"));
            Expect.Cell(issue.Cells[0], PileTables.Settings, 0, PileTables.LapLongitudinal);
            Assert.Empty(issue.Blocks);
            Assert.True(schedule.IsComplete, Expect.Describe(schedule));
            Assert.Equal(new[] { (32.0, 12500, 16, 0.0, 18000.0), (32.0, 11900, 16, 0.0, 18000.0) }, Lines(schedule));
        }

        [Theory]
        [InlineData(150.0, true)]     // 150 x T40 = 6000: half a stock bar
        [InlineData(149.9, false)]    // 5996
        public void A_lap_of_exactly_half_a_stock_bar_is_warned_and_used(double lapLong, bool tooLong)
        {
            var input = new Input { Preferences = Input.With(lapLong: lapLong) };
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 40);

            PileSchedule schedule = input.Build();

            Assert.Equal(tooLong ? 1 : 0, schedule.Issues.Count(i => i.RuleId == PileRules.LapTooLong && i.Severity == IssueSeverity.Warning));
            Assert.Equal(new[] { (40.0, 12000, 16, 0.0, 12000.0) }, Lines(schedule));
        }

        [Fact]
        public void A_spiral_lap_of_half_a_stock_bar_is_used_as_typed()
        {
            // 200 x 32 = 6400 mm; 60 x 32 = 1920. Less its laps, the spiral is as long with either.
            PileSchedule schedule = ThickSpiral(200), shorter = ThickSpiral(60);

            Issue issue = Expect.Single(schedule, PileRules.LapTooLong);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Assert.Equal("spiral", issue.Data["role"]);
            Expect.Cell(issue.Cells[0], PileTables.Settings, 0, PileTables.LapSpiral);
            Assert.Empty(issue.Blocks);
            Assert.Equal(LessLaps(shorter, BarRole.Spiral, 60), LessLaps(schedule, BarRole.Spiral, 200), 0);
            Assert.Equal(Rings(shorter), Rings(schedule));
        }

        /// <summary>The sample pile with a T32 spiral, its cut lengths to the whole mm.</summary>
        private static PileSchedule ThickSpiral(double lap)
        {
            var input = new Input { Preferences = Input.With(lapSpiral: lap, roundAsCode: false) };
            input.Spiral[0] = new SpiralZoneRow(0, "P1", 0, 12000, 32, 150);
            return input.Build();
        }

        [Fact]
        public void A_ring_longer_than_a_stock_bar_is_made_at_its_length()
        {
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "P1", 4000, 75, 12000, 2);
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 32);
            input.Rings[0] = new RingZoneRow(0, "P1", 0, 12000, 32, 2500);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.RingLongerThanStock);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Assert.Equal("13025", issue.Data["length"]);
            Assert.Empty(issue.Blocks);
            Expect.Only(schedule, PileRules.RingLongerThanStock);
            Assert.True(schedule.IsComplete);
            Assert.Equal(new[] { (6, 0.0, 12000.0, 13025) }, Rings(schedule));
        }

        [Fact]
        public void A_ring_longer_than_a_stock_bar_is_found_beside_another_error_on_the_rings()
        {
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "P1", 4000, 75, 12000, 2);
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 32);
            input.Rings[0] = new RingZoneRow(0, "P1", 0, 11000, 32, 2500);

            PileSchedule schedule = input.Build();

            Assert.Equal("13025", Expect.Single(schedule, PileRules.RingLongerThanStock).Data["length"]);
            Assert.Equal("uncovered", Expect.Single(schedule, PileRules.ZonesDoNotCover).Data["problem"]);
            Expect.Only(schedule, PileRules.RingLongerThanStock, PileRules.ZonesDoNotCover);
        }

        [Theory]
        [InlineData(14.0, true)]      // 14 x 20 = 280 mm, under 300
        [InlineData(15.0, false)]     // 15 x 20 = 300 mm, the minimum itself
        public void A_longitudinal_lap_under_300_mm_is_warned_and_used(double lapLong, bool under)
        {
            // Over 18 m, a 12 m stock bar and the rest with the lap typed.
            PileSchedule schedule = Cage(18000, Input.With(lapLong: lapLong, roundAsCode: false), 0, 18000, 16, 20).Build();

            Assert.Equal(new[] { 12000, 6000 + (int)(lapLong * 20) }, Lines(schedule).Select(l => l.Item2));
            if (!under)
            {
                Assert.DoesNotContain(schedule.Issues, i => i.RuleId == PileRules.LapTooShort);
                return;
            }
            Issue issue = Expect.Single(schedule, PileRules.LapTooShort);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Assert.Equal("P1", issue.Data["type"]);
            Assert.Equal("longitudinal", issue.Data["role"]);
            Assert.Equal(280.0, Number(issue, "lap"));
            Assert.Equal(300.0, Number(issue, "minimum"));
            Assert.Equal(2, issue.Cells.Count);
            Expect.Cell(issue.Cells[0], PileTables.Settings, 0, PileTables.LapLongitudinal);
            Expect.Cell(issue.Cells[1], PileTables.Longitudinal, 0, PileTables.Bar);
            Assert.Empty(issue.Blocks);
            Assert.True(schedule.IsComplete);
        }

        [Fact]
        public void A_lap_under_300_mm_is_warned_for_the_zone_whose_bar_makes_it()
        {
            // 14 x 25 = 350 mm with the T25 bars, 14 x 20 = 280 with the T20: warned with the T20 zone's bar alone. The T25 bars
            // run their 350 past 6 m, and the rings above 6350 sit inside them.
            var input = new Input { Preferences = Input.With(lapLong: 14) }.WithLongitudinal(0, 6000, 16, 25, 6000, 12000, 16, 20);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.LapTooShort);
            Assert.Equal(280.0, Number(issue, "lap"));
            Assert.Equal(2, issue.Cells.Count);
            Expect.Cell(issue.Cells[1], PileTables.Longitudinal, 1, PileTables.Bar);
            Assert.Empty(issue.Blocks);
            Expect.Only(schedule, PileRules.LapTooShort);
            Assert.Equal(new[] { (25.0, 6350, 16, 0.0, 6350.0), (20.0, 6000, 16, 6000.0, 12000.0) }, Lines(schedule));
            Assert.Equal(new[] { (3, 0.0, 6350.0, RingLength(25)), (3, 6350.0, 12000.0, RingLength(20)) }, Rings(schedule));
        }

        [Fact]
        public void A_spiral_lap_under_300_mm_is_warned_and_used()
        {
            PileSchedule schedule = new Input { Preferences = Input.With(lapSpiral: 29, roundAsCode: false) }.Build();     // 29 x 10 = 290
            PileSchedule longer = new Input { Preferences = Input.With(roundAsCode: false) }.Build();                      // 60 x 10

            Issue issue = Expect.Single(schedule, PileRules.LapTooShort);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Assert.Equal("spiral", issue.Data["role"]);
            Assert.Equal(290.0, Number(issue, "lap"));
            Expect.Cell(issue.Cells[0], PileTables.Settings, 0, PileTables.LapSpiral);
            Expect.Cell(issue.Cells[1], PileTables.Spiral, 0, PileTables.Bar);
            Assert.Empty(issue.Blocks);
            Expect.Only(schedule, PileRules.LapTooShort);
            Assert.Equal(LessLaps(longer, BarRole.Spiral, 60), LessLaps(schedule, BarRole.Spiral, 29), 0);
        }

        [Fact]
        public void The_lap_that_closes_a_ring_has_no_minimum()
        {
            // 5 x 16 = 80 mm: a welded ring takes its weld length (#231 issuecomment-7550283817).
            Expect.Only(new Input { Preferences = Input.With(lapRing: 5) }.Build());
        }

        [Fact]
        public void A_refused_bar_is_not_held_against_the_lap_minimum()
        {
            // 15 x 20 = 300 mm passes; a bar of 0, which V-01 refuses, would make 0 mm, and K-03 reads only the bars used. One
            // under the smallest made is used, so it is held: 15 x 3 = 45 mm.
            Input Below(double bar) => new Input { Preferences = Input.With(lapLong: 15) }
                .WithLongitudinal(0, 6000, 16, 20, 6000, 12000, 16, bar);

            PileSchedule refused = Below(0).Build();
            Assert.Equal(PileTables.Bar, Expect.Single(refused, PileRules.ValueImpossible).Data["field"]);
            Expect.Only(refused, PileRules.ValueImpossible);

            PileSchedule thin = Below(3).Build();
            Expect.Replaced(thin, PileTables.Bar, "3", "3");
            Assert.Equal(45.0, Number(Expect.Single(thin, PileRules.LapTooShort), "lap"));
        }

        [Theory]
        [InlineData(PileTables.LapLongitudinal)]
        [InlineData(PileTables.LapSpiral)]
        public void A_lap_refused_is_not_held_against_the_minimum(string column)
        {
            // -5 bar diameters: V-01 refuses it, and K-03 reads only a valid lap.
            PilePreferences settings = column == PileTables.LapLongitudinal ? Input.With(lapLong: -5) : Input.With(lapSpiral: -5);

            PileSchedule schedule = new Input { Preferences = settings }.Build();

            Assert.Equal(column, Expect.Single(schedule, PileRules.ValueImpossible).Data["field"]);
            Expect.Only(schedule, PileRules.ValueImpossible);
        }

        [Fact]
        public void The_lap_minimum_is_checked_beside_an_error_that_stops_the_bars()
        {
            // A gap between the zones (Z-01) stops the bars; K-03 reads the lap and the bars alone, so it is made (R4), with
            // the shorter of the two laps, 14 x 16 = 224.
            var input = new Input { Preferences = Input.With(lapLong: 14) }.WithLongitudinal(0, 5500, 16, 20, 6000, 12000, 16, 16);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.LapTooShort);
            Assert.Equal(224.0, Number(issue, "lap"));
            Assert.Equal(3, issue.Cells.Count);
            Expect.Single(schedule, PileRules.ZonesDoNotCover);
            Expect.Only(schedule, PileRules.LapTooShort, PileRules.ZonesDoNotCover);
        }

        // ---- S-01 ---------------------------------------------------------------------------------------------

        [Fact]
        public void The_spacing_warning_starts_just_under_the_minimum()
        {
            double clear = 810 * Math.Sin(Math.PI / 16) - 20;

            var at = new Input { Preferences = Input.With(minimum: clear) }.Build();
            var under = new Input { Preferences = Input.With(minimum: clear + 0.01) }.Build();

            Expect.Only(at);
            Issue issue = Expect.Single(under, PileRules.ClearSpacing);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Assert.Empty(issue.Blocks);
            Assert.Equal(clear, Number(issue, "clear"), 9);
            Assert.Equal("16", issue.Data["count"]);
            Expect.Cell(issue.Cells.Single(), PileTables.Longitudinal, 0, PileTables.Count);
            Assert.Equal(4, Expect.Type(under, "P1").Bars.Count);
        }

        [Fact]
        public void A_warning_leaves_the_schedule_complete()
        {
            PileSchedule schedule = new Input { Preferences = Input.With(minimum: 150) }.Build();

            Assert.Equal(IssueSeverity.Warning, Expect.Single(schedule, PileRules.ClearSpacing).Severity);
            Assert.True(schedule.IsComplete);
        }

        public static IEnumerable<object[]> FindingsBesideTheSpacing()
        {
            // name, settings, zones (from, to, count), the other finding, whether it stops the longitudinal bars, the clear
            // spacings warned, under 150: 16T20 has 138 mm.
            double sixteen = 810 * Math.Sin(Math.PI / 16) - 20;
            yield return new object[] { "gap", Input.With(minimum: 150), new[] { 0.0, 6000, 16, 6500, 12000, 16 },
                                        PileRules.ZonesDoNotCover, true, new[] { sixteen, sixteen } };
            // 200 x 20 = 4000, half an 8 m stock bar: used, so each bar laps once, 40 wide.
            yield return new object[] { "lap", Input.With(stock: 8000, lapLong: 200, minimum: 150), new[] { 0.0, 12000, 16 },
                                        PileRules.LapTooLong, false, new[] { sixteen, SectionGap(16, 20, 20) } };
            yield return new object[] { "option", Input.With(minimum: 150, addedStart: (AddedBarsStart)5),
                                        new[] { 0.0, 6000, 12, 6000, 12000, 16 }, PileRules.ValueImpossible, false, new[] { 810 * Math.Sin(Math.PI / 24) - 20 } };
            // 12 m stock and 12 m bars, with no lap.
            yield return new object[] { "stock", Input.With(stock: double.NaN, minimum: 150), new[] { 0.0, 12000, 16 },
                                        PileRules.ValueImpossible, false, new[] { sixteen } };
            yield return new object[] { "count", Input.With(minimum: 150), new[] { 0.0, 6000, 16, 6000, 12000, 16.5 },
                                        PileRules.ValueImpossible, false, new[] { 810 * Math.Sin(Math.PI / 32) - 20, 810 * Math.Sin(Math.PI / 32) - 20 } };
            yield return new object[] { "count refused", Input.With(minimum: 150), new[] { 0.0, 6000, 16, 6000, 12000, 0 },
                                        PileRules.ValueImpossible, true, new[] { sixteen } };
            yield return new object[] { "lap refused", Input.With(lapLong: 250, minimum: 150), new[] { 0.0, 12000, 16 },
                                        PileRules.ValueImpossible, false, new[] { sixteen } };
        }

        [Theory]
        [MemberData(nameof(FindingsBesideTheSpacing))]
        public void The_spacing_is_checked_beside_another_finding(string name, PilePreferences settings, double[] zones, string rule,
            bool stops, double[] warned)
        {
            // S-01 reads the circle, the minimum and each zone's count; a zone with a refused value is left out (R4).
            var input = new Input { Preferences = settings };
            input.Longitudinal.Clear();
            for (int i = 0; i < zones.Length / 3; i++)
                input.Longitudinal.Add(new LongitudinalZoneRow(i, "P1", zones[3 * i], zones[3 * i + 1], zones[3 * i + 2], 20));

            PileSchedule schedule = input.Build();

            Assert.True(schedule.Issues.Any(i => i.RuleId == rule), name + ": " + Expect.Describe(schedule));
            Assert.True(stops == Expect.Type(schedule, "P1").IsBlocked(BarRole.Longitudinal), name);
            double[] clear = schedule.Issues.Where(i => i.RuleId == PileRules.ClearSpacing).Select(i => Number(i, "clear")).ToArray();
            Assert.True(warned.Length == clear.Length, name + ": " + Expect.Describe(schedule));
            for (int i = 0; i < warned.Length; i++) Assert.Equal(warned[i], clear[i], 9);
        }

        [Fact]
        public void The_spacing_is_not_checked_when_the_cage_does_not_fit()
        {
            // 210 - 2 x 75 - 2 x 10 - 2 x 20 = 0: F-01, and no circle for the bars to be spaced on.
            var input = new Input { Preferences = Input.With(minimum: 150) };
            input.Types[0] = new PileTypeRow(0, "P1", 210, 75, 12000, 2);

            PileSchedule schedule = input.Build();

            Assert.Equal("cage", Expect.Single(schedule, PileRules.NoRoom).Data["part"]);
            Expect.Only(schedule, PileRules.NoRoom);
            Assert.Null(Expect.Type(schedule, "P1").SpiralInsideDiameter);
        }

        [Fact]
        public void One_bar_has_no_neighbour_to_space_from()
        {
            var input = new Input { Preferences = Input.With(minimum: 1000) };
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, 1, 20);

            Expect.Only(input.Build());
        }

        // ---- S-01 at the laps --------------------------------------------------------------------------------

        /// <summary>P1 with a longer cage, its spiral and rings to the bottom, and no piles listed: their levels hold 12 m.</summary>
        private static Input Cage(double length, PilePreferences settings, params double[] zones)
        {
            var input = new Input { Preferences = settings }.WithLongitudinal(zones);
            input.Types[0] = new PileTypeRow(0, "P1", 1000, 75, length, 2);
            input.Spiral[0] = new SpiralZoneRow(0, "P1", 0, length, 10, 150);
            input.Rings[0] = new RingZoneRow(0, "P1", 0, length, 16, 2500);
            input.Piles.Clear();
            return input;
        }

        // Two adjacent identical groups centred on the 830 mm spiral. Project the facing
        // bar centre onto the bisector normal, then deduct the two surface radii.
        private static double SectionGap(int places, params double[] sizes)
        {
            double diameter = 830 - sizes.Max();
            double angle = Math.PI / places;
            for (int i = 1; i < sizes.Length; i++)
                angle -= Math.Asin((sizes[i - 1] + sizes[i]) / (2 * diameter));
            return diameter * Math.Sin(angle) - (sizes[0] + sizes.Last()) / 2;
        }

        [Theory]
        [InlineData(LapClearSpacing.PairAsOneBar, 16, 50.0, "pairs")]     // each lapped pair one bar, 25 + 25 wide
        [InlineData(LapClearSpacing.EachBarAlone, 32, 25.0, "bars")]
        public void A_stock_length_lap_is_checked_with_every_bar_there(LapClearSpacing lapSpacing, int count, double width,
                                                                       string lap)
        {
            // 16T25 over 18 m: the run takes a 12 m stock bar and the rest, 7000, which laps it 1000 from 11 m to 12 m.
            PileSchedule schedule = Cage(18000, Input.With(minimum: 110, lapSpacing: lapSpacing), 0, 18000, 16, 25).Build();

            Issue issue = Expect.Single(schedule, PileRules.ClearSpacing);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Assert.Empty(issue.Blocks);
            Assert.Equal(lap, issue.Data["lap"]);
            Assert.Equal(11000.0, Number(issue, "from"));
            Assert.Equal(12000.0, Number(issue, "to"));
            Assert.Equal(count.ToString(CultureInfo.InvariantCulture), issue.Data["count"]);
            Assert.Equal(width == 25 ? SectionGap(count, 25) : SectionGap(count, 25, width - 25), Number(issue, "clear"), 9);
            Assert.Equal(110.0, Number(issue, "minimum"));
            Expect.Cell(issue.Cells.Single(), PileTables.Longitudinal, 0, PileTables.Count);
            Expect.Only(schedule, PileRules.ClearSpacing, PileRules.RunOverStock, PileRules.CageEndRingLeftOut);
        }

        [Fact]
        public void The_lap_warning_starts_just_under_the_minimum()
        {
            double clear = SectionGap(16, 25, 25);

            PileSchedule at = Cage(18000, Input.With(minimum: clear + 5e-7), 0, 18000, 16, 25).Build();     // within the tolerance
            PileSchedule under = Cage(18000, Input.With(minimum: clear + 0.01), 0, 18000, 16, 25).Build();

            Expect.Only(at, PileRules.RunOverStock, PileRules.CageEndRingLeftOut);
            Assert.Equal("pairs", Expect.Single(under, PileRules.ClearSpacing).Data["lap"]);
        }

        [Fact]
        public void A_lap_where_the_size_changes_names_the_counts_of_both_zones()
        {
            // 16T25 then 16T20 at 6 m, the T25 bars lapping 1000 down to 7 m: 16 lapped pairs, 112 mm clear, under 120; each
            // zone alone has 132 and 138.
            var input = new Input { Preferences = Input.With(minimum: 120) }.WithLongitudinal(0, 6000, 16, 25, 6000, 12000, 16, 20);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.ClearSpacing);
            Assert.Equal(6000.0, Number(issue, "from"));
            Assert.Equal(7000.0, Number(issue, "to"));
            Assert.Equal(SectionGap(16, 25, 20), Number(issue, "clear"), 9);
            Assert.Equal(2, issue.Cells.Count);
            Expect.Cell(issue.Cells[0], PileTables.Longitudinal, 0, PileTables.Count);
            Expect.Cell(issue.Cells[1], PileTables.Longitudinal, 1, PileTables.Count);
            Expect.Only(schedule, PileRules.ClearSpacing);
        }

        [Theory]
        [InlineData(LapClearSpacing.PairAsOneBar, 20)]
        [InlineData(LapClearSpacing.EachBarAlone, 30)]
        public void Bars_that_stop_at_a_lap_are_counted_there(LapClearSpacing lapSpacing, int count)
        {
            // 20T25 then 10T20 at 6 m: the 10 bars that go on lap 1000 down to 7 m, and the 10 that stop run their lap there
            // (BarsPastZoneChange OneLap; under the default they end at 6000: The_bars_that_stop_at_their_zone_are_not_at_the_lap).
            var input = new Input { Preferences = Input.With(lapSpacing: lapSpacing, pastChange: BarsPastZoneChange.OneLap) }
                .WithLongitudinal(0, 6000, 20, 25, 6000, 12000, 10, 20);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.ClearSpacing);
            Assert.Equal(6000.0, Number(issue, "from"));
            Assert.Equal(7000.0, Number(issue, "to"));
            Assert.Equal(count.ToString(CultureInfo.InvariantCulture), issue.Data["count"]);
            // Each 25/20 pair is between singles. Its 25 faces a 25 across the narrower of its two gaps.
            double pairedGap = 805 * Math.Sin(Math.PI / 20 - Math.Asin(22.5 / 805) / 2) - 25;
            Assert.Equal(lapSpacing == LapClearSpacing.PairAsOneBar ? pairedGap : SectionGap(count, 25), Number(issue, "clear"), 9);
        }

        [Theory]
        [InlineData(LapClearSpacing.PairAsOneBar, 20, 50.0, "pairs")]     // 20 places, 8 of them a bar added beside one that stopped
        [InlineData(LapClearSpacing.EachBarAlone, 28, 25.0, "bars")]
        public void A_bar_added_where_one_stopped_stands_beside_it(LapClearSpacing lapSpacing, int count, double width,
                                                                    string lap)
        {
            // The eight returning bars start at 6 m and the stopped bars end at 7 m. A full lap stays (#1618).
            var input = new Input { Preferences = Input.With(lapSpacing: lapSpacing, pastChange: BarsPastZoneChange.OneLap,
                                                            addedStart: AddedBarsStart.OneLapAbove) }
                .WithLongitudinal(0, 6000, 20, 25, 6000, 7000, 12, 25, 7000, 12000, 20, 25);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.ClearSpacing);
            Assert.Equal(lap, issue.Data["lap"]);
            Assert.Equal(6000.0, Number(issue, "from"));
            Assert.Equal(7000.0, Number(issue, "to"));
            Assert.Equal(count.ToString(CultureInfo.InvariantCulture), issue.Data["count"]);
            Assert.Equal(width == 25 ? SectionGap(count, 25) : SectionGap(count, 25, width - 25), Number(issue, "clear"), 9);
            Assert.Equal(new[] { 0, 1, 2 }, issue.Cells.Select(c => c.Row));
            Assert.All(issue.Cells, cell => Expect.Cell(cell, PileTables.Longitudinal, cell.Row, PileTables.Count));
            Expect.Only(schedule, PileRules.ClearSpacing, PileRules.BarsOutsideZone);
        }

        [Fact]
        public void Bars_added_where_bars_stopped_are_pairs_in_those_places()
        {
            // The six bars that stop extend 500 mm to 6.5 m and the six added start at 5.5 m. As pairs, 16 places leave
            // (830 - 25) sin(pi/16) - 50 = 107.05 mm, over 100.
            var input = new Input { Preferences = Input.With(addedStart: AddedBarsStart.OneLapAbove,
                                                            pastChange: BarsPastZoneChange.TypedLength, pastChangeLength: 500) }
                .WithLongitudinal(0, 6000, 16, 25, 6000, 6500, 10, 25, 6500, 12000, 16, 25);

            Expect.Only(input.Build(), PileRules.BarsOutsideZone);
        }

        [Fact]
        public void Bars_added_where_bars_stopped_are_counted_with_every_bar_there_alone()
        {
            // The same cage, each bar alone: the 22 bars from 5.5 to 6.5 m leave 89.56 mm.
            var input = new Input { Preferences = Input.With(lapSpacing: LapClearSpacing.EachBarAlone, addedStart: AddedBarsStart.OneLapAbove,
                                                            pastChange: BarsPastZoneChange.TypedLength, pastChangeLength: 500) }
                .WithLongitudinal(0, 6000, 16, 25, 6000, 6500, 10, 25, 6500, 12000, 16, 25);

            Issue issue = Expect.Single(input.Build(), PileRules.ClearSpacing);
            Assert.Equal(5500.0, Number(issue, "from"));
            Assert.Equal(6500.0, Number(issue, "to"));
            Assert.Equal("22", issue.Data["count"]);
            Assert.Equal((830 - 25) * Math.Sin(Math.PI / 22) - 25, Number(issue, "clear"), 9);
        }

        [Fact]
        public void Laps_apart_are_warned_apart()
        {
            // 16T32 to 2 m, then 16T20 over 20 m: the T32 bars lap 1280 down to 3280, 104 mm clear; the T20 run, 18000, laps a
            // stock bar from 13.2 m to 14 m, 118 mm. Both under 120, each its own warning, the T20 zone's count alone on the
            // second.
            PileSchedule schedule = Cage(20000, Input.With(minimum: 120), 0, 2000, 16, 32, 2000, 20000, 16, 20).Build();

            var laps = schedule.Issues.Where(i => i.RuleId == PileRules.ClearSpacing).ToList();
            Assert.Equal(new[] { (2000.0, 3280.0), (13200.0, 14000.0) }, laps.Select(i => (Number(i, "from"), Number(i, "to"))));
            Assert.Equal(SectionGap(16, 32, 20), Number(laps[0], "clear"), 9);
            Assert.Equal(SectionGap(16, 20, 20), Number(laps[1], "clear"), 9);
            Expect.Cell(laps[1].Cells.Single(), PileTables.Longitudinal, 1, PileTables.Count);
            Expect.Only(schedule, PileRules.ClearSpacing, PileRules.RunOverStock);
        }

        [Fact]
        public void A_stock_refused_finds_the_laps_of_12_m_bars()
        {
            // 16T25 to 11.5 m, then 16T20 over 18 m, the stock refused and read as 12 m: the T25 run, 12500, laps a stock bar from
            // 11 m, and has three bars in a line from 11.5 m to 12 m, 25 + 25 + 20 wide (the vectors' laps-and-spacing).
            PileSchedule schedule = Cage(18000, Input.With(stock: double.NaN, minimum: 120), 0, 11500, 16, 25, 11500, 18000, 16, 20)
                .Build();

            Issue issue = Expect.Single(schedule, PileRules.ClearSpacing);
            Assert.Equal(11000.0, Number(issue, "from"));
            Assert.Equal(12500.0, Number(issue, "to"));
            Assert.Equal(SectionGap(16, 25, 25, 20), Number(issue, "clear"), 9);
            Expect.Replaced(schedule, PileTables.StockLength, "NaN", "12000");
        }

        [Fact]
        public void The_stock_laps_of_a_lap_of_half_a_stock_bar_are_checked()
        {
            // 200 x 25 = 5000, over half an 8 m stock bar (K-01), and used: a bar starts every 3 m, at 0, 3, 6, 9 and 12, so from
            // 3 m to 17 m there is always a lap, and three T25 in a line from 6 m.
            PileSchedule schedule = Cage(18000, Input.With(stock: 8000, lapLong: 200, minimum: 110), 0, 18000, 16, 25).Build();

            Assert.Empty(Expect.Single(schedule, PileRules.LapTooLong).Blocks);
            Issue lap = Expect.Single(schedule, PileRules.ClearSpacing);
            Assert.Equal(3000.0, Number(lap, "from"));
            Assert.Equal(17000.0, Number(lap, "to"));
            Assert.Equal(SectionGap(16, 25, 25, 25), Number(lap, "clear"), 9);
        }

        [Fact]
        public void A_lap_of_half_a_stock_bar_for_one_size_cuts_every_run()
        {
            // #298 item 1. On 6 m stock at 100 bar diameters, the T32 lap is 3200, over half a stock bar (K-01), and used: the T32
            // run, 0 to 8200, is cut 0 to 6000 and 2800 to 8200. The T25 lap is 2500: the T25 run, 5000 to 12000, is cut 5000 to
            // 11000 and 8500 to 12000. Its 16 lapped pairs there leave 107.45 mm, under 120. From
            // 2800 to 8200 there is a lap throughout, two T32 beside a T25 from 5 m to 6 m, 67.44 mm.
            var input = new Input { Preferences = Input.With(stock: 6000, lapLong: 100, minimum: 120) }
                .WithLongitudinal(0, 5000, 16, 32, 5000, 12000, 16, 25);

            PileSchedule schedule = input.Build();

            Issue tooLong = Expect.Single(schedule, PileRules.LapTooLong);
            Assert.Equal(3200.0, Number(tooLong, "lap"));
            Assert.Equal(6000.0, Number(tooLong, "stock"));
            Assert.Empty(tooLong.Blocks);
            Expect.Cell(tooLong.Cells.Last(), PileTables.Longitudinal, 0, PileTables.Bar);
            var laps = schedule.Issues.Where(i => i.RuleId == PileRules.ClearSpacing).OrderBy(i => Number(i, "from")).ToList();
            Assert.Equal(new[] { (2800.0, 8200.0), (8500.0, 11000.0) }, laps.Select(i => (Number(i, "from"), Number(i, "to"))));
            Assert.Equal(SectionGap(16, 32, 32, 25), Number(laps[0], "clear"), 9);
            Assert.Equal(SectionGap(16, 25, 25), Number(laps[1], "clear"), 9);
            Expect.Cell(laps[1].Cells.Single(), PileTables.Longitudinal, 1, PileTables.Count);
        }

        [Fact]
        public void A_stock_length_out_of_range_cuts_its_runs_from_12_m()
        {
            // 31000 is past the longest stock bar V-01 takes, and read as 12 m: the 40 m run laps every 11 m, and the 16 lapped
            // pairs of each lap leave 107.45 mm, under 120.
            PileSchedule schedule = Cage(40000, Input.With(stock: 31000, minimum: 120), 0, 40000, 16, 25).Build();

            Expect.Replaced(schedule, PileTables.StockLength, "31000", "12000");
            List<Issue> laps = schedule.Issues.Where(i => i.RuleId == PileRules.ClearSpacing).ToList();
            Assert.Equal(new[] { (11000.0, 12000.0), (22000.0, 23000.0), (33000.0, 34000.0) },
                         laps.Select(i => (Number(i, "from"), Number(i, "to"))));
            Assert.All(laps, i => Assert.Equal(SectionGap(16, 25, 25), Number(i, "clear"), 9));
        }

        [Fact]
        public void A_lap_of_half_a_stock_bar_is_checked_with_the_lap_where_the_size_changes()
        {
            // 200 x 25 = 5000, over half an 8 m stock bar (K-01), and used: the T25 bars run 5000 past 6 m to 11 m, cut 0 to 8000
            // and 3000 to 11000, so from 6 m to 8 m two T25 stand beside a T20: 87.71 mm clear.
            var input = new Input { Preferences = Input.With(stock: 8000, lapLong: 200, minimum: 120) }
                .WithLongitudinal(0, 6000, 16, 25, 6000, 12000, 16, 20);

            PileSchedule schedule = input.Build();

            Issue lap = Expect.Single(schedule, PileRules.ClearSpacing);
            Assert.Equal(3000.0, Number(lap, "from"));
            Assert.Equal(11000.0, Number(lap, "to"));
            Assert.Equal(SectionGap(16, 25, 25, 20), Number(lap, "clear"), 9);
            Assert.Empty(Expect.Single(schedule, PileRules.LapTooLong).Blocks);
        }

        [Fact]
        public void A_lap_under_300_mm_is_checked_for_its_spacing()
        {
            // 14 x 20 = 280 mm (K-03), and used: the T25 bars run 14 x 25 = 350 past 6 m, and the 16 lapped pairs there leave
            // 112 mm, under 120; each zone alone has 132 and 138.
            var input = new Input { Preferences = Input.With(lapLong: 14, minimum: 120) }
                .WithLongitudinal(0, 6000, 16, 25, 6000, 12000, 16, 20);

            PileSchedule schedule = input.Build();

            Expect.Single(schedule, PileRules.LapTooShort);
            Issue lap = Expect.Single(schedule, PileRules.ClearSpacing);
            Assert.Equal((6000.0, 6350.0), (Number(lap, "from"), Number(lap, "to")));
            Assert.Equal(SectionGap(16, 25, 20), Number(lap, "clear"), 9);
            Expect.Only(schedule, PileRules.LapTooShort, PileRules.ClearSpacing);
        }

        [Fact]
        public void The_laps_are_not_checked_when_the_cage_does_not_fit()
        {
            // 220 - 2 x 75 - 2 x 10 = 50 mm inside the spiral: no room for two T25 (F-01), and no circle for a lap's bars.
            var input = new Input().WithLongitudinal(0, 6000, 16, 25, 6000, 12000, 16, 20);
            input.Types[0] = new PileTypeRow(0, "P1", 220, 75, 12000, 2);

            PileSchedule schedule = input.Build();

            Assert.Equal("cage", Expect.Single(schedule, PileRules.NoRoom).Data["part"]);
            Expect.Only(schedule, PileRules.NoRoom);
        }

        [Theory]
        [InlineData(BarPastSizeChange.Larger, 11500.0, 11500.0, 12000.0)]     // the T25 bars run down to the bottom
        [InlineData(BarPastSizeChange.Smaller, 500.0, 0.0, 500.0)]            // the T20 bars run up to the top
        public void A_lap_at_the_bottom_or_the_top_of_the_cage_is_checked(BarPastSizeChange past, double change,
                                                                           double from, double to)
        {
            // 16T25 then 16T20, the lap cut off by the cage's end: the 16 lapped pairs leave 112 mm, under 120.
            var input = new Input { Preferences = Input.With(minimum: 120, pastSize: past) }
                .WithLongitudinal(0, change, 16, 25, change, 12000, 16, 20);

            PileSchedule schedule = input.Build();

            Issue lap = Expect.Single(schedule, PileRules.ClearSpacing);
            Assert.Equal(from, Number(lap, "from"));
            Assert.Equal(to, Number(lap, "to"));
            Expect.Only(schedule, PileRules.ClearSpacing, PileRules.ShortSizeLap);
            Issue shortened = Expect.Single(schedule, PileRules.ShortSizeLap);
            Assert.Equal(("500", "1000", from == 0 ? "cutOff" : "toe"),
                         (shortened.Data["used"], shortened.Data["lap"], shortened.Data["reason"]));
        }

        [Fact]
        public void A_lap_spacing_option_outside_its_choices_checks_the_laps_by_its_default()
        {
            PileSchedule Spaced(LapClearSpacing option) => new Input { Preferences = Input.With(minimum: 135, lapSpacing: option) }
                .WithLongitudinal(0, 6000, 16, 25, 6000, 12000, 16, 20).Build();

            PileSchedule schedule = Spaced((LapClearSpacing)2);

            Issue option = Expect.Replaced(schedule, PileTables.LapClearSpacing, "2", "0");
            Expect.Cell(option.Cells.Single(), PileTables.Settings, 0, PileTables.LapClearSpacing);
            Assert.Equal("1", option.Data["max"]);
            // The zone's, 132 mm, and the lap's, each pair as one bar.
            Assert.Equal(new[] { null, "pairs" }, schedule.Issues.Where(i => i.RuleId == PileRules.ClearSpacing)
                                                                .Select(i => i.Data.TryGetValue("lap", out string lap) ? lap : null));
            Expect.BuiltAs(Spaced(LapClearSpacing.PairAsOneBar), schedule);
        }

        [Fact]
        public void One_bar_line_has_no_neighbour_at_its_lap()
        {
            // 1T25 then 1T20: the one bar line laps its own continuation, and has no neighbour to space from.
            var input = new Input { Preferences = Input.With(minimum: 1000) }.WithLongitudinal(0, 6000, 1, 25, 6000, 12000, 1, 20);

            Expect.Only(input.Build());
        }

        // ---- P-01 to P-05 --------------------------------------------------------------------------------------

        [Fact]
        public void Piles_that_share_a_mark_keep_their_type_with_a_warning()
        {
            var input = new Input();
            input.Piles[1] = new PileRow(1, " a1", "P1", 1003.6, 2000.0, null, null);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.PileMarkRepeated);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Assert.Equal("2", issue.Data["count"]);
            Assert.Equal(2, issue.Cells.Count);
            Assert.Equal(2, Expect.Type(schedule, "P1").Piles);
            Assert.All(schedule.Piles, p => Assert.Equal("P1", p.TypeMark));
        }

        [Fact]
        public void A_pile_without_a_mark_keeps_its_type_with_a_warning()
        {
            var input = new Input();
            input.Piles[1] = new PileRow(1, "", "P1", 1003.6, 2000.0, null, null);

            PileSchedule schedule = input.Build();

            Assert.Equal(IssueSeverity.Warning, Expect.Single(schedule, PileRules.PileWithoutMark).Severity);
            Assert.Equal(2, Expect.Type(schedule, "P1").Piles);
            Assert.Equal("P1", schedule.Piles[1].TypeMark);
        }

        [Fact]
        public void A_pile_belongs_to_its_type_as_the_types_table_writes_the_mark()
        {
            var input = new Input();
            input.Piles[1] = new PileRow(1, "A2", " p1 ", 1003.6, 2000.0, null, null);

            PileSchedule schedule = input.Build();

            Expect.Only(schedule, PileRules.MissingPileLevels);
            Assert.Equal(new[] { "P1", "P1" }, schedule.Piles.Select(p => p.TypeMark));
        }

        // ---- R1b: the pile count and the cover by input level (#310 issuecomment-7747486697) ---------------------

        [Fact]
        public void A_type_with_rows_in_piles_is_counted_from_them_and_a_typed_count_that_differs_is_warned()
        {
            // «من Piles إن وُجدت صفوف»: the rows are the count, and a difference from the typed count is shown (P-06,
            // which leaves P-04 its own meaning, #231 issuecomment-7517020486).
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "P1", 1000, 75, 12000, 24);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.TypedCountDiffers);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Assert.Empty(issue.Blocks);
            Assert.Equal("P1", issue.Data["type"]);
            Assert.Equal("24", issue.Data["count"]);
            Assert.Equal("2", issue.Data["piles"]);
            Assert.Equal(3, issue.Data.Count);
            Expect.Cell(issue.Cells.Single(), PileTables.Types, 0, PileTables.PileCount);
            Expect.Only(schedule, PileRules.TypedCountDiffers);
            Assert.True(schedule.IsComplete);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Equal(2, p1.Piles);
            Assert.All(p1.Bars, b => Assert.Equal(2, b.Piles));
            Assert.Equal(16L * 2, p1.Bars[0].Total);
            Assert.Equal(p1.KgPerPile * 2, p1.KgTotal, 9);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(3)]
        public void Every_row_of_the_type_is_one_pile_with_or_without_coordinates_and_levels(int rows)
        {
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "P1", 1000, 75, 12000, null);
            input.Piles.Clear();
            for (int i = 0; i < rows; i++)
                input.Piles.Add(new PileRow(i, "A" + (i + 1), i == 1 ? " p1 " : "P1", i == 0 ? 1000.0 : (double?)null, null, null, null));

            PileSchedule schedule = input.Build();

            if (rows == 0)
            {
                // No rows and no count: the count is refused, as any blank number is.
                Expect.Cell(Expect.Single(schedule, PileRules.ValueImpossible).Cells.Single(), PileTables.Types, 0, PileTables.PileCount);
                return;
            }
            Expect.Only(schedule);
            Assert.Equal(rows, Expect.Type(schedule, "P1").Piles);
        }

        [Fact]
        public void A_typed_count_that_matches_the_rows_is_not_warned_and_a_type_without_rows_keeps_its_typed_count_and_says_so()
        {
            var input = new Input();
            input.Types.Add(new PileTypeRow(1, "P2", 1000, 75, 12000, 7));
            input.Longitudinal.Add(new LongitudinalZoneRow(1, "P2", 0, 12000, 16, 20));
            input.Spiral.Add(new SpiralZoneRow(1, "P2", 0, 12000, 10, 150));

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.CountedAsTyped);
            Assert.Equal(IssueSeverity.Info, issue.Severity);
            Assert.Empty(issue.Blocks);
            Expect.Cell(issue.Cells.Single(), PileTables.Types, 1, PileTables.PileCount);
            Assert.Equal(("P2", "7"), (issue.Data["type"], issue.Data["count"]));
            Expect.Only(schedule, PileRules.CountedAsTyped);
            Assert.Equal(2, Expect.Type(schedule, "P1").Piles);
            Assert.Equal(7, Expect.Type(schedule, "P2").Piles);
        }

        /// <summary>P-08 (#1962) is raised only for a count that is used, over 0, beside piles that are all of other types, or of none.</summary>
        [Theory]
        [InlineData(4.0, "P9", PileRules.CountedAsTyped)]
        [InlineData(4.0, "", PileRules.CountedAsTyped)]
        [InlineData(4.0, null, null)]                           // no pile at all: a project entered by counts alone
        [InlineData(0.0, "P9", PileRules.TypeWithoutPiles)]
        [InlineData(null, "P9", PileRules.ValueImpossible)]
        [InlineData(2.5, "P9", PileRules.ValueImpossible)]
        [InlineData(4.0, " p1 ", PileRules.TypedCountDiffers)]
        [InlineData(1.0, "P1", null)]
        public void A_type_counted_from_its_typed_count_beside_other_piles_says_so(double? typed, string pile, string rule)
        {
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "P1", 1000, 75, 12000, typed);
            input.Piles.Clear();
            if (pile != null) input.Piles.Add(new PileRow(0, "A1", pile, null, null, null, null));

            string[] counts = { PileRules.CountedAsTyped, PileRules.TypeWithoutPiles, PileRules.ValueImpossible, PileRules.TypedCountDiffers };
            Assert.Equal(rule == null ? new string[0] : new[] { rule },
                         input.Build().Issues.Select(i => i.RuleId).Where(counts.Contains));
        }

        [Fact]
        public void A_pile_of_an_unknown_type_counts_for_no_type()
        {
            var input = new Input();
            input.Piles.Add(new PileRow(2, "B1", "P9", null, null, null, null));

            PileSchedule schedule = input.Build();

            Expect.Single(schedule, PileRules.UnknownType);
            Expect.Only(schedule, PileRules.UnknownType);
            Assert.Equal(2, Expect.Type(schedule, "P1").Piles);
        }

        [Theory]
        [InlineData(double.NaN)]
        [InlineData(-1.0)]
        [InlineData(2.5)]
        public void A_typed_count_refused_beside_rows_is_reported_and_stops_nothing(double piles)
        {
            // The rows are the count, so the typed one feeds no bar: its V-01 blocks nothing, and it is not compared.
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "P1", 1000, 75, 12000, piles);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.ValueImpossible);
            Expect.Cell(issue.Cells.Single(), PileTables.Types, 0, PileTables.PileCount);
            Assert.Empty(issue.Blocks);
            Expect.Only(schedule, PileRules.ValueImpossible);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Empty(p1.Blocked);
            Assert.Equal(2, p1.Piles);
        }

        [Theory]
        [InlineData(double.NaN)]
        [InlineData(-1.0)]
        public void A_typed_count_refused_without_rows_gives_one_piles_bars_and_no_total(double piles)
        {
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "P1", 1000, 75, 12000, piles);
            input.Piles.Clear();

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.ValueImpossible);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Expect.Cell(issue.Cells.Single(), PileTables.Types, 0, PileTables.PileCount);
            Assert.Empty(issue.Blocks);
            Expect.Only(schedule, PileRules.ValueImpossible);
            Assert.False(schedule.IsComplete);     // the totals are left out
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Equal(0, p1.Piles);
            Assert.Equal(new Input().Build().Types[0].Bars.Select(b => (b.Mark, b.Length, b.PerPile)),
                         p1.Bars.Select(b => (b.Mark, b.Length, b.PerPile)));
        }

        [Fact]
        public void A_type_of_no_piles_lists_one_piles_bars_with_totals_of_zero()
        {
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "P1", 1000, 75, 12000, 0);
            input.Piles.Clear();

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.TypeWithoutPiles);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Expect.Cell(issue.Cells.Single(), PileTables.Types, 0, PileTables.PileCount);
            Expect.Only(schedule, PileRules.TypeWithoutPiles);
            Assert.True(schedule.IsComplete);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.All(p1.Bars, b => Assert.Equal(0L, b.Total));
            Assert.True(p1.KgPerPile > 0);
            Assert.Equal(0.0, p1.KgTotal);
        }

        [Fact]
        public void A_type_typed_as_no_piles_that_has_rows_is_counted_from_them_and_warned()
        {
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "P1", 1000, 75, 12000, 0);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.TypedCountDiffers);
            Assert.Equal("0", issue.Data["count"]);
            Assert.Equal("2", issue.Data["piles"]);
            Expect.Only(schedule, PileRules.TypedCountDiffers);
            Assert.Equal(2, Expect.Type(schedule, "P1").Piles);
        }

        [Fact]
        public void A_type_some_of_whose_piles_have_no_coordinates_is_warned_by_P04()
        {
            // P-04 keeps the owner's meaning (#231 issuecomment-7517020486, «P1: 24 piles, 23 coordinates»): the type's
            // piles, now its rows, against those of them with an X and a Y both given and finite.
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "P1", 1000, 75, 12000, null);
            input.Piles.Add(new PileRow(2, "A3", "P1", 1007.2, null, -2.5, -14.575));
            input.Piles.Add(new PileRow(3, "A4", "P1", double.NaN, 2000.0, -2.5, -14.575));
            input.Piles.Add(new PileRow(4, "A5", "P1", 1000.0, double.NaN, -2.5, -14.575));

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.PileCountDiffers);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Assert.Empty(issue.Blocks);
            Assert.Equal("P1", issue.Data["type"]);
            Assert.Equal("5", issue.Data["count"]);
            Assert.Equal("2", issue.Data["coordinates"]);
            Assert.Equal(3, issue.Data.Count);
            Expect.Cell(issue.Cells.Single(), PileTables.Types, 0, PileTables.PileCount);
            Expect.Only(schedule, PileRules.PileCountDiffers);
            Assert.Equal(5, Expect.Type(schedule, "P1").Piles);
        }

        [Fact]
        public void A_type_none_of_whose_piles_have_coordinates_is_not_warned_by_P04()
        {
            // The coordinates are for the shop drawing alone: a type with none at all is not warned.
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "P1", 1000, 75, 12000, null);
            input.Piles[0] = new PileRow(0, "A1", "P1", null, null, -2.5, -14.575);
            input.Piles[1] = new PileRow(1, "A2", "P1", 1003.6, null, -2.5, -14.575);

            PileSchedule schedule = input.Build();

            Expect.Only(schedule);
        }

        [Fact]
        public void A_typed_count_and_missing_coordinates_are_two_warnings()
        {
            // P-06 compares the typed count with the rows, P-04 the rows with their coordinates; each says its own.
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "P1", 1000, 75, 12000, 5);
            input.Piles[1] = new PileRow(1, "A2", "P1", null, null, -2.5, -14.575);

            PileSchedule schedule = input.Build();

            Issue typed = Expect.Single(schedule, PileRules.TypedCountDiffers);
            Assert.Equal("5", typed.Data["count"]);
            Assert.Equal("2", typed.Data["piles"]);
            Issue coordinates = Expect.Single(schedule, PileRules.PileCountDiffers);
            Assert.Equal("2", coordinates.Data["count"]);
            Assert.Equal("1", coordinates.Data["coordinates"]);
            Expect.Only(schedule, PileRules.TypedCountDiffers, PileRules.PileCountDiffers);
        }

        [Fact]
        public void A_type_whose_cover_is_blank_takes_the_project_cover()
        {
            // «المشروع، ويغيّره النوع»: the spiral's inside diameter is 1000 - 2 x 50 - 2 x 10 with the project's 50.
            var input = new Input { Preferences = new PilePreferences(12000, 40, 60, 40, 100, cover: 50) };
            input.Types[0] = new PileTypeRow(0, "P1", 1000, null, 12000, 2);

            PileSchedule schedule = input.Build();

            Expect.Only(schedule);
            Assert.Equal(880.0, Expect.Type(schedule, "P1").SpiralInsideDiameter);
        }

        [Fact]
        public void A_type_whose_cover_is_typed_overrides_the_project_cover()
        {
            var input = new Input { Preferences = new PilePreferences(12000, 40, 60, 40, 100, cover: 50) };

            PileSchedule schedule = input.Build();

            Expect.Only(schedule);
            Assert.Equal(830.0, Expect.Type(schedule, "P1").SpiralInsideDiameter);     // 1000 - 2 x 75 - 2 x 10
        }

        [Theory]
        [InlineData(double.NaN)]
        [InlineData(-5.0)]
        public void A_project_cover_that_is_none_is_reported_once_on_its_cell_and_stops_the_types_that_take_it(double cover)
        {
            PileSchedule schedule = Covered(cover, null, 1000).Build();

            Issue issue = Expect.Single(schedule, PileRules.ValueImpossible);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Expect.Cell(issue.Cells.Single(), PileTables.Settings, 0, PileTables.Cover);
            Assert.False(issue.Data.ContainsKey("type"));
            Expect.Blocks(issue, (OutputKind.LongitudinalBars, "P1"), (OutputKind.SpiralBars, "P1"), (OutputKind.RingBars, "P1"),
                          (OutputKind.LongitudinalBars, "P2"), (OutputKind.SpiralBars, "P2"), (OutputKind.RingBars, "P2"));
            Expect.Only(schedule, PileRules.ValueImpossible, PileRules.CountedAsTyped, PileRules.TransverseAboveToe);
            Assert.False(schedule.IsComplete);
            Assert.Empty(Expect.Type(schedule, "P1").Bars);
            Assert.Null(Expect.Type(schedule, "P2").SpiralInsideDiameter);
            Assert.Empty(Expect.Type(schedule, "P3").Blocked);
        }

        [Fact]
        public void A_project_cover_over_its_range_is_reported_once_and_used_by_the_types_that_take_it()
        {
            PileSchedule schedule = Covered(500.5, null, 2000).Build();     // a pile with room for it

            Issue issue = Expect.Replaced(schedule, PileTables.Cover, "500.5", "500.5");
            Expect.Cell(issue.Cells.Single(), PileTables.Settings, 0, PileTables.Cover);
            Assert.False(issue.Data.ContainsKey("type"));
            Expect.BuiltAs(Covered(75, 500.5, 2000).Build(), schedule);
        }

        /// <summary>P1 and P2 with the cover <paramref name="own"/>, null taking the project's, and P3 with 75 of its own.</summary>
        private static Input Covered(double project, double? own, double diameter)
        {
            var input = new Input { Preferences = new PilePreferences(12000, 40, 60, 40, 100, cover: project) };
            input.Types[0] = new PileTypeRow(0, "P1", diameter, own, 12000, 2);
            input.Types.Add(new PileTypeRow(1, "P2", diameter, own, 12000, 1));
            input.Types.Add(new PileTypeRow(2, "P3", 1000, 75, 12000, 1));
            foreach (string mark in new[] { "P2", "P3" })
            {
                input.Longitudinal.Add(new LongitudinalZoneRow(1, mark, 0, 12000, 16, 20));
                input.Spiral.Add(new SpiralZoneRow(1, mark, 0, 12000, 10, 150));
            }
            return input;
        }

        [Fact]
        public void A_project_cover_no_type_takes_is_not_read()
        {
            var input = new Input { Preferences = new PilePreferences(12000, 40, 60, 40, 100, cover: double.NaN) };

            Expect.Only(input.Build());
        }

        [Fact]
        public void No_room_cites_the_cover_the_type_takes()
        {
            var input = new Input { Preferences = new PilePreferences(12000, 40, 60, 40, 100, cover: 490) };
            input.Types[0] = new PileTypeRow(0, "P1", 1000, null, 12000, 2);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.NoRoom);
            Assert.Equal(2, issue.Cells.Count);
            Expect.Cell(issue.Cells[0], PileTables.Types, 0, PileTables.Diameter);
            Expect.Cell(issue.Cells[1], PileTables.Settings, 0, PileTables.Cover);
        }

        [Theory]
        [InlineData(-14.5, null)]          // 12.000 m from cut-off to toe: the 12 m cage fits exactly
        [InlineData(-14.499, "cage")]      // 11.999 m: the cage is 1 mm too long
        [InlineData(-2.5, "cage")]         // the toe at the cut-off
        [InlineData(-2.499, "toe")]        // the toe 1 mm above the cut-off
        public void Each_piles_levels_are_held_against_its_types_cage(double toe, string problem)
        {
            var input = Input.OnItsToe();
            input.Piles[1] = new PileRow(1, "A2", " p1 ", 1003.6, 2000.0, -2.5, toe);

            PileSchedule schedule = input.Build();

            var found = schedule.Issues.Where(i => i.RuleId == PileRules.LevelsDoNotHoldCage).ToList();
            // A1 is 12 m long; A2 at another length, its toe not above its cut-off, also makes P1 two lengths (P-07).
            Expect.Only(schedule, PileRules.LevelsDoNotHoldCage, PileRules.PileLengthsDiffer, PileRules.TransverseAboveToe);
            Assert.Equal(problem == "cage", schedule.Issues.Any(i => i.RuleId == PileRules.PileLengthsDiffer));
            Assert.True(schedule.IsComplete);
            Assert.Equal(4, Expect.Type(schedule, "P1").Bars.Count);
            if (problem == null)
            {
                Assert.Empty(found);
                return;
            }
            Issue issue = Assert.Single(found);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Assert.Empty(issue.Blocks);
            Assert.Equal(problem, issue.Data["problem"]);
            Assert.Equal("P1", issue.Data["type"]);
            Assert.Equal("A2", issue.Data["pile"]);
            Assert.Equal(-2.5, Number(issue, "cutOff"));
            Assert.Equal(toe, Number(issue, "toe"));
            Expect.Cell(issue.Cells[0], PileTables.Piles, 1, PileTables.CutOff);
            Expect.Cell(issue.Cells[1], PileTables.Piles, 1, PileTables.Toe);
            if (problem == "toe")
            {
                Assert.Equal(5, issue.Data.Count);
                Assert.Equal(2, issue.Cells.Count);
                return;
            }
            Assert.Equal(12000.0, Number(issue, "cage"));
            Assert.Equal((-2.5 - toe) * 1000, Number(issue, "length"), 9);
            Assert.Equal(4, issue.Cells.Count);
            Expect.Cell(issue.Cells[2], PileTables.Types, 0, PileTables.CageLength);
            Expect.Cell(issue.Cells[3], PileTables.Settings, 0, PileTables.BottomCover);     // its 0 is cited (#1304 part b)
        }

        [Fact]
        public void A_cage_as_long_as_its_pile_fits_whatever_the_levels_round_to()
        {
            // -4.9 - (-16.9) is 11.999999999999998 in binary: 12 m, which holds the 12 m cage to the tolerance.
            var input = Input.OnItsToe();
            input.Piles[1] = new PileRow(1, "A2", "P1", 1003.6, 2000.0, -4.9, -16.9);

            PileSchedule schedule = input.Build();

            Expect.Only(schedule, PileRules.TransverseAboveToe);
        }

        [Theory]
        [InlineData(null, -10.0)]
        [InlineData(-2.5, null)]
        public void A_level_left_out_leaves_the_levels_unchecked(double? cutOff, double? toe)
        {
            // Both given, 7.5 m would be short of the 12 m cage.
            var input = new Input();
            input.Piles[1] = new PileRow(1, "A2", "P1", 1003.6, 2000.0, cutOff, toe);

            Expect.Only(input.Build(), PileRules.MissingPileLevels);
        }

        [Theory]
        [InlineData(double.NaN, -10.0, PileTables.CutOff)]
        [InlineData(-2.5, double.PositiveInfinity, PileTables.Toe)]
        public void A_level_refused_stops_nothing_but_the_level_check(double cutOff, double toe, string field)
        {
            var input = new Input();
            input.Piles[1] = new PileRow(1, "A2", "P1", 1003.6, 2000.0, cutOff, toe);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.ValueImpossible);
            Expect.Cell(issue.Cells.Single(), PileTables.Piles, 1, field);
            Assert.Empty(issue.Blocks);
            Expect.Only(schedule, PileRules.ValueImpossible);
            Assert.Empty(Expect.Type(schedule, "P1").Blocked);
        }

        [Fact]
        public void A_toe_above_the_cut_off_is_found_whatever_the_piles_type()
        {
            // It reads the two levels alone (owner ruling R4): a pile of no known type is checked, and so is one whose type's
            // cage is refused.
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "P1", 1000, 75, double.NaN, 1);
            input.Piles[0] = new PileRow(0, "A1", "P1", null, null, -14.5, -2.5);
            input.Piles[1] = new PileRow(1, "B1", " P9 ", null, null, -14.5, -2.5);

            PileSchedule schedule = input.Build();

            var toes = schedule.Issues.Where(i => i.RuleId == PileRules.LevelsDoNotHoldCage).ToList();
            Assert.Equal(new[] { "A1", "B1" }, toes.Select(i => i.Data["pile"]));
            Assert.Equal(new[] { "P1", "P9" }, toes.Select(i => i.Data["type"]));
            Assert.All(toes, i => Assert.Equal("toe", i.Data["problem"]));
            Expect.Only(schedule, PileRules.LevelsDoNotHoldCage, PileRules.ValueImpossible, PileRules.UnknownType);
        }

        [Fact]
        public void A_cage_refused_is_not_held_against_the_levels()
        {
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "P1", 1000, 75, 250000, 2);

            PileSchedule schedule = input.Build();

            Assert.Equal(PileTables.CageLength, Expect.Single(schedule, PileRules.ValueImpossible).Data["field"]);
            Expect.Only(schedule, PileRules.ValueImpossible);
        }

        [Fact]
        public void Piles_of_two_lengths_are_warned_beside_a_refused_cage()
        {
            // P-07 reads the levels alone, never the cage (owner ruling R4): A1 is 12 m long, A2 13 m.
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "P1", 1000, 75, 250000, 2);
            input.Piles[1] = new PileRow(1, "A2", "P1", 1003.6, 2000.0, -2.5, -15.5);

            PileSchedule schedule = input.Build();

            Assert.Equal(PileTables.CageLength, Expect.Single(schedule, PileRules.ValueImpossible).Data["field"]);
            Expect.Single(schedule, PileRules.PileLengthsDiffer);
            Expect.Only(schedule, PileRules.ValueImpossible, PileRules.PileLengthsDiffer);
        }

        [Fact]
        public void Piles_of_one_type_at_two_lengths_are_warned_once_from_the_shortest()
        {
            // The owner's example on #592: B-01 is 13.5 m long, A-03 and C-01 12.5 m each, though C-01 sits 1 m lower.
            // The answer «طول الخازوق (مُوصى به)» compares lengths, so A-03 and C-01 are one kind, listed first.
            var input = new Input();
            input.Piles.Clear();
            input.Piles.Add(new PileRow(0, "B-01", "P1", 1000.0, 2000.0, -2.0, -15.5));
            input.Piles.Add(new PileRow(1, "A-03", "P1", 1003.6, 2000.0, -2.0, -14.5));
            input.Piles.Add(new PileRow(2, "C-01", "P1", 1007.2, 2000.0, -3.0, -15.5));

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.PileLengthsDiffer);
            Expect.Only(schedule, PileRules.PileLengthsDiffer, PileRules.TypedCountDiffers);
            Assert.True(schedule.IsComplete);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Assert.Empty(issue.Blocks);
            Assert.Equal(6, issue.Data.Count);
            Assert.Equal("P1", issue.Data["type"]);
            Assert.Equal("2", issue.Data["lengths"]);
            Assert.Equal(12500.0, Number(issue, "length1"));
            Assert.Equal("2", issue.Data["piles1"]);
            Assert.Equal(13500.0, Number(issue, "length2"));
            Assert.Equal("1", issue.Data["piles2"]);
            Assert.Equal(6, issue.Cells.Count);
            Expect.Cell(issue.Cells[0], PileTables.Piles, 1, PileTables.CutOff);
            Expect.Cell(issue.Cells[1], PileTables.Piles, 1, PileTables.Toe);
            Expect.Cell(issue.Cells[2], PileTables.Piles, 2, PileTables.CutOff);
            Expect.Cell(issue.Cells[3], PileTables.Piles, 2, PileTables.Toe);
            Expect.Cell(issue.Cells[4], PileTables.Piles, 0, PileTables.CutOff);
            Expect.Cell(issue.Cells[5], PileTables.Piles, 0, PileTables.Toe);
        }

        [Theory]
        [InlineData(-2.5, -14.5, -16.6, "14100")]         // #1508: (cut-off - toe) x 1000 is 14100.000000000002
        [InlineData(612.35, 600.35, 598.25, "14100")]     // levels far from zero leave more noise: 14100.000000000022
        [InlineData(9999.7, 9987.7, 9985.6, "14100")]     // and the most near the highest level taken, 10,000 m
        [InlineData(-2.05, -14.05, -16.15, "14100")]       // noise below: 14099.999999999998
        [InlineData(142.96, 130.96, 128.86, "14100")]
        [InlineData(-56.3, -68.3, -65.4, "9100")]         // noise that 15 digits hold: 9100.00000000001
        [InlineData(735.4, 723.4, 726.45, "8950")]        // 8949.99999999993
        [InlineData(-2.5, -14.5, -16.6005, "14100.5")]    // half a millimetre typed is kept
        [InlineData(-2.5, -14.5, -16.600123, "14100.123")]
        public void A_piles_length_reads_as_its_levels_give_it(double cutOff, double toe, double lower, string length)
        {
            // Two lengths of one type, P-07, and a cage longer than both piles, P-05.
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "P1", 1000, 75, 15000, 2);
            input.Piles[0] = new PileRow(0, "A1", "P1", 1000.0, 2000.0, cutOff, toe);
            input.Piles[1] = new PileRow(1, "A2", "P1", 1003.6, 2000.0, cutOff, lower);

            PileSchedule schedule = input.Build();

            Issue differ = Expect.Single(schedule, PileRules.PileLengthsDiffer);
            Assert.Equal(new[] { "12000", length }.OrderBy(l => double.Parse(l, CultureInfo.InvariantCulture)),
                         new[] { differ.Data["length1"], differ.Data["length2"] });
            Issue cage = schedule.Issues.Single(i => i.RuleId == PileRules.LevelsDoNotHoldCage && i.Data["pile"] == "A2");
            Assert.Equal(length, cage.Data["length"]);
        }

        [Fact]
        public void A_cage_half_a_millimetre_too_long_reads_longer_than_its_pile()
        {
            // The coordinator's ruling on #1508: only the noise goes. A 14,101 mm cage, no cover under it, in a pile of 14,100.5: a
            // length rounded to the millimetre would read 14101, and P-05 would warn of a cage that fits.
            var input = Input.OnItsToe();
            input.Types[0] = new PileTypeRow(0, "P1", 1000, 75, 14101, 1);
            input.Piles.RemoveAt(1);
            input.Piles[0] = new PileRow(0, "A1", "P1", 1000.0, 2000.0, -2.5, -16.6005);

            Issue issue = Expect.Single(input.Build(), PileRules.LevelsDoNotHoldCage);

            Assert.Equal("14101", issue.Data["cage"]);
            Assert.Equal("14100.5", issue.Data["length"]);
            Assert.Equal(0.0, Number(issue, "bottomCover"));
            Assert.True(Number(issue, "cage") + Number(issue, "bottomCover") > Number(issue, "length"));
        }

        [Fact]
        public void A_bundles_stagger_reads_without_the_noise_of_its_product()
        {
            // #1508: 1.3 laps of 48 x 16 = 768 mm is 998.40000000000009 in doubles.
            var input = new Input { Preferences = Input.With(stock: 1600, lapLong: 48) };
            input.Longitudinal.Clear();
            input.Longitudinal.Add(new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 16, barsPerBundle: 2));

            Assert.Equal("998.4", Expect.Single(input.Build(), PileRules.LapTooLong).Data["stagger"]);
        }

        [Theory]
        [InlineData(10000.000000001, "10000.000000001")]              // a digit past the limit is what V-01 refuses
        [InlineData(10000.000000000002, "10000.000000000002")]        // and so is a formula's last bit: never "10000, max 10000"
        [InlineData(10000 + 1.0 / 3, "10000.333333333334")]           // a real fraction keeps its digits
        [InlineData(-1000.1, "-1000.1")]
        public void A_refused_value_reads_in_every_digit(double level, string text)
        {
            var input = new Input();
            input.Piles[1] = new PileRow(1, "A2", "P1", 1003.6, 2000.0, -2.5, level);

            Assert.Equal(text, Expect.Single(input.Build(), PileRules.ValueImpossible).Data["value"]);
        }

        [Fact]
        public void Each_length_of_a_type_is_listed_with_its_piles()
        {
            // Three lengths: A1 12 m, A2 13 m, A3 and A4 14 m.
            var input = new Input();
            input.Piles.Clear();
            input.Piles.Add(new PileRow(0, "A1", "P1", 1000.0, 2000.0, -2.5, -14.5));
            input.Piles.Add(new PileRow(1, "A2", "P1", 1003.6, 2000.0, -2.5, -15.5));
            input.Piles.Add(new PileRow(2, "A3", "P1", 1007.2, 2000.0, -2.5, -16.5));
            input.Piles.Add(new PileRow(3, "A4", "P1", 1010.8, 2000.0, -1.5, -15.5));

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.PileLengthsDiffer);
            Assert.Equal(8, issue.Data.Count);
            Assert.Equal("3", issue.Data["lengths"]);
            Assert.Equal(12000.0, Number(issue, "length1"));
            Assert.Equal("1", issue.Data["piles1"]);
            Assert.Equal(13000.0, Number(issue, "length2"));
            Assert.Equal("1", issue.Data["piles2"]);
            Assert.Equal(14000.0, Number(issue, "length3"));
            Assert.Equal("2", issue.Data["piles3"]);
            Assert.Equal(new[] { 0, 0, 1, 1, 2, 2, 3, 3 }, issue.Cells.Select(c => c.Row).ToArray());
            Assert.Equal(new[] { PileTables.CutOff, PileTables.Toe, PileTables.CutOff, PileTables.Toe, PileTables.CutOff,
                                 PileTables.Toe, PileTables.CutOff, PileTables.Toe },
                         issue.Cells.Select(c => c.Column).ToArray());
        }

        [Theory]
        [InlineData(-3.5, -15.5)]          // 1 m lower, the same 12 m: one cage suits both
        [InlineData(-2.5, -14.5000000001)] // 0.0000001 mm longer: within the tolerance, one length
        public void Piles_of_one_length_are_not_warned_wherever_they_sit(double cutOff, double toe)
        {
            var input = Input.OnItsToe();
            input.Piles[1] = new PileRow(1, "A2", "P1", 1003.6, 2000.0, cutOff, toe);

            PileSchedule schedule = input.Build();

            Expect.Only(schedule, PileRules.TransverseAboveToe);
        }

        [Fact]
        public void The_piles_of_one_length_are_cited_in_the_order_of_their_rows()
        {
            // A1's 12.2 m reads 12200.000000000002 mm and A2's 12200 mm: one length, A1 still first.
            var input = new Input();
            input.Piles.Clear();
            input.Piles.Add(new PileRow(0, "A1", "P1", 1000.0, 2000.0, -2.1, -14.3));
            input.Piles.Add(new PileRow(1, "A2", "P1", 1003.6, 2000.0, -2.5, -14.7));
            input.Piles.Add(new PileRow(2, "A3", "P1", 1007.2, 2000.0, -2.5, -15.5));

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.PileLengthsDiffer);
            Assert.Equal("2", issue.Data["piles1"]);
            Assert.Equal(new[] { 0, 0, 1, 1, 2, 2 }, issue.Cells.Select(c => c.Row).ToArray());
        }

        [Fact]
        public void A_kind_is_held_to_its_shortest_length_not_to_the_last_it_took()
        {
            // 12000 mm, then 0.0000006 mm and 0.0000012 mm longer, then 13000 mm. The second is within the 1e-6 mm tolerance
            // of the first; the third of the second, not of the first, so it starts a kind of its own.
            var input = new Input();
            input.Piles.Clear();
            input.Piles.Add(new PileRow(0, "A1", "P1", 1000.0, 2000.0, -2.5, -14.5));
            input.Piles.Add(new PileRow(1, "A2", "P1", 1003.6, 2000.0, -2.5, -14.5 - 6e-10));
            input.Piles.Add(new PileRow(2, "A3", "P1", 1007.2, 2000.0, -2.5, -14.5 - 12e-10));
            input.Piles.Add(new PileRow(3, "A4", "P1", 1010.8, 2000.0, -2.5, -15.5));

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.PileLengthsDiffer);
            Assert.Equal("3", issue.Data["lengths"]);
            Assert.Equal(12000.0, Number(issue, "length1"));     // the kind's shortest, not A2's
            Assert.Equal("2", issue.Data["piles1"]);
            Assert.Equal("1", issue.Data["piles2"]);
            Assert.Equal(13000.0, Number(issue, "length3"));
        }

        [Fact]
        public void Lengths_a_millimetre_apart_are_two()
        {
            var input = Input.OnItsToe();
            input.Piles[1] = new PileRow(1, "A2", "P1", 1003.6, 2000.0, -2.5, -14.501);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.PileLengthsDiffer);
            Assert.Equal(12000.0, Number(issue, "length1"));
            Assert.Equal(12001.0, Number(issue, "length2"), 6);
            Expect.Only(schedule, PileRules.PileLengthsDiffer, PileRules.TransverseAboveToe);
        }

        [Theory]
        [InlineData(-2.5, -1.5, "P1", PileRules.LevelsDoNotHoldCage)]  // the toe above the cut-off: no length
        [InlineData(-2.5, null, "P1", PileRules.MissingPileLevels)]                           // no toe: no length
        [InlineData(-2.5, -2000.0, "P1", PileRules.ValueImpossible)]   // a toe V-01 refuses: no length
        [InlineData(-2.5, -10.5, "Q9", PileRules.UnknownType)]         // a pile of no known type: no type to split; P1
                                                                       // then has one row for its two typed (P-06)
        public void A_pile_without_a_length_of_its_type_is_not_compared(double cutOff, double? toe, string type, string other)
        {
            // A1 is 12 m long; A2 would be 8 m, or has no length of P1's.
            var input = new Input();
            input.Piles[1] = new PileRow(1, "A2", type, 1003.6, 2000.0, cutOff, toe);

            PileSchedule schedule = input.Build();

            Assert.DoesNotContain(schedule.Issues, i => i.RuleId == PileRules.PileLengthsDiffer);
            if (type == "Q9") Expect.Only(schedule, other, PileRules.TypedCountDiffers);
            else Expect.Only(schedule, other);
        }

        [Fact]
        public void The_piles_checks_are_made_beside_a_refused_diameter()
        {
            // P-06, P-05 and P-07 read the number entered, the piles table, the levels and the cage, never the section
            // (owner ruling R4). A2 is 7.5 m long and A1 12 m.
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "P1", double.NaN, 75, 12000, 0);
            input.Piles[1] = new PileRow(1, "A2", "P1", 1003.6, 2000.0, -2.5, -10);

            PileSchedule schedule = input.Build();

            Assert.Equal(PileTables.Diameter, Expect.Single(schedule, PileRules.ValueImpossible).Data["field"]);
            Expect.Single(schedule, PileRules.TypedCountDiffers);
            Issue levels = Expect.Single(schedule, PileRules.LevelsDoNotHoldCage);
            Assert.Equal("cage", levels.Data["problem"]);
            Assert.Equal("A2", levels.Data["pile"]);
            Expect.Single(schedule, PileRules.PileLengthsDiffer);
            Expect.Only(schedule, PileRules.ValueImpossible, PileRules.TypedCountDiffers, PileRules.LevelsDoNotHoldCage,
                        PileRules.PileLengthsDiffer);
        }

        // ---- Cutting, counting and marking --------------------------------------------------------------------

        [Fact]
        public void A_ring_on_a_zone_boundary_is_counted_once()
        {
            var input = new Input();
            input.Rings.Clear();
            input.Rings.Add(new RingZoneRow(0, "P1", 0, 6000, 16, 2000));       // 75, 2075, 4075, 6000
            input.Rings.Add(new RingZoneRow(1, "P1", 6000, 7000, 16, 2000));    // 6000, already counted; 7000, its bottom
            input.Rings.Add(new RingZoneRow(2, "P1", 7000, 12000, 16, 2500));   // 7000, already counted; 9500, 12000

            PileSchedule schedule = input.Build();

            Expect.Only(schedule, PileRules.RingGapsDiffer);        // the middle zone's one gap is 1000
            var rings = Expect.Placed(Expect.Type(schedule, "P1"), BarRole.Ring).ToList();
            Assert.Equal(new[] { 4, 1, 2 }, rings.Select(r => r.PerPile));
            Assert.Equal(new[] { 0.0, 6000.0, 7000.0 }, rings.Select(r => r.From));
            Assert.All(rings, r => Assert.Equal("75", r.Bar.ShapeCode));     // BS 8666:2005 shape 75, a lapped circle (#669)
        }

        [Theory]
        // From the top alone: the ring at 10075 is 3e-6 mm past the zone, so not in it; 5e-7 mm, within the tolerance, so
        // in it, and counted once.
        [InlineData(RingDistribution.FromTop, 10074.999997, new[] { 2, 1 })]
        [InlineData(RingDistribution.FromTop, 10074.9999995, new[] { 3 })]
        // With a bottom ring: the ring at 10075 is the zone's bottom to the tolerance, so it takes no other; 3e-6 mm above
        // the bottom, the bottom takes its own ring, which the zone below counts once.
        [InlineData(RingDistribution.FromTopWithBottomRing, 10075.0000005, new[] { 3, 1 })]
        [InlineData(RingDistribution.FromTopWithBottomRing, 10075.000003, new[] { 4, 1 })]
        // Spread evenly: 5e-7 mm over two spacings is two spacings; 3e-6 mm over is three.
        [InlineData(RingDistribution.EvenWithBothEnds, 10075.0000005, new[] { 3, 1 })]
        [InlineData(RingDistribution.EvenWithBothEnds, 10075.000003, new[] { 4, 1 })]
        public void A_ring_is_in_its_zone_to_the_same_tolerance_as_every_position(RingDistribution distribution, double end,
                                                                                   int[] perPile)
        {
            var input = new Input { Preferences = Input.With(rings: distribution) };
            input.Rings.Clear();
            input.Rings.Add(new RingZoneRow(0, "P1", 0, end, 16, 5000));
            input.Rings.Add(new RingZoneRow(1, "P1", end, 12000, 16, 2500));

            PileSchedule schedule = input.Build();

            // Where the zone above takes the ring at the boundary, this one has none of its own (Z-05), or one: the bottom ring, 1,925 mm
            // under the boundary's and not the 2,500 typed (Z-09, #2470).
            Assert.Equal(perPile.Length == 1 ? new[] { PileRules.EmptyRingZone } :
                         distribution != RingDistribution.FromTop ? new[] { PileRules.RingGapsDiffer } : new string[0], schedule.Issues.Select(x => x.RuleId));
            Assert.Equal(perPile, Expect.Placed(Expect.Type(schedule, "P1"), BarRole.Ring).Select(r => r.PerPile));
        }

        [Fact]
        public void A_bar_that_stops_less_than_a_lap_above_the_bottom_runs_to_the_bottom_and_no_further()
        {
            // The 8 bars that stop at 11500 would run a lap (40 x 20 = 800) further (BarsPastZoneChange OneLap), past the
            // cage: they stop at the bottom and join the 8 full-length bars in one bar line.
            var input = new Input { Preferences = Input.With(pastChange: BarsPastZoneChange.OneLap) };
            input.Longitudinal.Clear();
            input.Longitudinal.Add(new LongitudinalZoneRow(0, "P1", 0, 11500, 16, 20));
            input.Longitudinal.Add(new LongitudinalZoneRow(1, "P1", 11500, 12000, 8, 20));

            PileSchedule schedule = input.Build();

            Expect.Only(schedule, PileRules.BarsOutsideZone);
            ScheduleBar line = Assert.Single(Expect.Bars(Expect.Type(schedule, "P1"), BarRole.Longitudinal));
            Assert.Equal(12000, line.Length);
            Assert.Equal(16, line.PerPile);
        }

        [Fact]
        public void The_largest_spiral_bar_sets_the_cage_wherever_it_is()
        {
            var input = new Input();
            input.Spiral.Clear();
            input.Spiral.Add(new SpiralZoneRow(0, "P1", 0, 6000, 10, 150));
            input.Spiral.Add(new SpiralZoneRow(1, "P1", 6000, 12000, 16, 150));

            PileSchedule schedule = input.Build();

            Expect.Only(schedule);
            Assert.Equal(818.0, Expect.Type(schedule, "P1").SpiralInsideDiameter.Value, 9);   // 1000 - 2 x 75 - 2 x 16
        }

        [Fact]
        public void Marks_run_past_nine_in_mark_order()
        {
            var input = new Input();
            input.Spiral.Clear();
            // Distinct printed pitches keep ten spiral marks after identical cuts are combined.
            for (int i = 0; i < 5; i++)
                input.Spiral.Add(new SpiralZoneRow(i, "P1", 2400 * i, 2400 * (i + 1), 10, 100 + 25 * i));

            PileTypeSchedule p1 = Expect.Type(input.Build(), "P1");

            Assert.Equal(12, p1.Bars.Count);
            Assert.Equal("P1-10", p1.Bars[9].Mark);
            Assert.Equal("P1-12", p1.Bars[11].Mark);
            Assert.Equal(BarRole.Longitudinal, p1.Bars[0].Role);
            Assert.Equal(BarRole.Ring, p1.Bars[11].Role);
        }

        [Fact]
        public void Bars_carry_their_counts_dimensions_and_weights()
        {
            PileTypeSchedule p1 = Expect.Type(new Input().Build(), "P1");

            ScheduleBar straight = p1.Bars[0];
            Assert.Equal("00", straight.ShapeCode);
            Assert.Equal(12000, straight.Length);
            Assert.Equal(12000.0, straight.A);
            Assert.Null(straight.B);
            Assert.Equal(16, straight.PerPile);
            Assert.Equal(32L, straight.Total);
            Assert.Equal(12.0 * 7850.0 * Math.PI * 0.020 * 0.020 / 4.0, straight.KgEach, 12);
            Assert.Equal(straight.KgEach * 32, straight.KgTotal, 9);

            ScheduleBar helix = p1.Bars[1];
            Assert.Equal("77", helix.ShapeCode);
            Assert.Equal(850.0, helix.A);
            Assert.Equal(150.0, helix.B);
            Assert.Equal(12000 / BarCutting.HelixTurn(840, 150), helix.C.Value, 12);

            ScheduleBar ring = p1.Bars[3];
            Assert.Equal(BarShape.Ring, ring.Shape);
            Assert.Equal("75", ring.ShapeCode);     // BS 8666:2005 Table 3, shape 75: A the outside diameter, B the lap (#669)
            Assert.Equal(774.0 + 16, ring.A);       // centre line 830 - 2 * 20 - 16, and one bar
            Assert.Equal(40.0 * 16, ring.B);
            Assert.Null(ring.C);
            Assert.Equal(BarCutting.RoundUp(Math.PI * 774 + 40 * 16, 25), ring.Length);
            Assert.Equal(6, ring.PerPile);
            Assert.Equal(p1.Bars.Sum(b => b.KgEach * b.PerPile), p1.KgPerPile, 9);
        }

        [Theory]
        [InlineData(RingDistribution.FromTopWithBottomRing, new[] { 3, 3 })]     // 75, 2675, 5275 | 7875, 10475, 12000
        [InlineData(RingDistribution.EvenWithBothEnds, new[] { 4, 2 })]          // 6 at 2385: 75 to 7230 | 9615, 12000
        [InlineData(RingDistribution.FromTop, new[] { 3, 2 })]                   // 75, 2675, 5275 | 7875, 10475
        public void Rings_are_spread_as_the_option_says(RingDistribution distribution, int[] perPile)
        {
            // 16T25 to 6.3 m, then 16T20: the T25 bars lap 1000 down to 7.3 m, and the rings above sit inside them.
            var input = new Input { Preferences = Input.With(rings: distribution) }.WithLongitudinal(0, 6300, 16, 25, 6300, 12000, 16, 20);
            input.Rings[0] = new RingZoneRow(0, "P1", 0, 12000, 16, 2600);

            PileSchedule schedule = input.Build();

            Expect.Only(schedule, distribution == RingDistribution.EvenWithBothEnds ? new[] { PileRules.RingGapsDiffer } : new string[0]);
            Assert.Equal(perPile, Rings(schedule).Select(r => r.Item1));
        }

        [Theory]
        [InlineData(SpiralEndTurns.OneAndAHalf, 3.0)]     // one zone is both ends: 1.5 + 1.5 turns
        [InlineData(SpiralEndTurns.None, 0.0)]
        public void A_spiral_takes_its_end_turns_as_the_option_says(SpiralEndTurns endTurns, double extra)
        {
            PileSchedule schedule = new Input { Preferences = Input.With(endTurns: endTurns) }.Build();

            Expect.Only(schedule);
            BarRun cut = BarCutting.Cut((11925.0 / 150 + extra) * BarCutting.HelixTurn(840, 150), 12000, 60 * 10, 25);
            Assert.Equal(new[] { (cut.FullBars, 12000), (1, cut.LastLength) },
                         Expect.Bars(Expect.Type(schedule, "P1"), BarRole.Spiral).Select(b => (b.PerPile, b.Length)));
        }

        [Fact]
        public void The_end_turns_go_to_the_top_and_bottom_zones_and_a_change_of_pitch_takes_none()
        {
            var input = new Input();
            input.Spiral.Clear();
            input.Spiral.Add(new SpiralZoneRow(0, "P1", 9000, 12000, 10, 100));     // out of order: sorted, the bottom zone
            input.Spiral.Add(new SpiralZoneRow(1, "P1", 0, 3000, 10, 100));
            input.Spiral.Add(new SpiralZoneRow(2, "P1", 3000, 9000, 10, 200));

            PileSchedule schedule = input.Build();

            Expect.Only(schedule);
            BarRun top = BarCutting.Cut((2925.0 / 100 + 1.5) * BarCutting.HelixTurn(840, 100), 12000, 600, 25);     // from 75 (#1561)
            // The middle and the bottom each run on by their lap with the zone above, 600 (#1214).
            BarRun end = BarCutting.Cut((3000.0 / 100 + 1.5) * BarCutting.HelixTurn(840, 100) + 600, 12000, 600, 25);
            BarRun middle = BarCutting.Cut(6000.0 / 200 * BarCutting.HelixTurn(840, 200) + 600, 12000, 600, 25);
            Assert.Equal(new[] { (top.FullBars, 12000), (1, top.LastLength), (middle.FullBars, 12000), (1, middle.LastLength),
                                 (end.FullBars, 12000), (1, end.LastLength) },
                         Expect.Placed(Expect.Type(schedule, "P1"), BarRole.Spiral).Select(b => (b.PerPile, b.Bar.Length)));
        }

        [Theory]
        // The bar above and below 6000, the option, and how far each zone's bar runs on, mm: 60 diameters of the larger bar, on
        // the larger or the smaller bar, wherever it stands (#1214, the owner's answers, -7890592237; #1558).
        [InlineData(12, 10, BarPastSizeChange.Larger, 720, 0)]
        [InlineData(12, 10, BarPastSizeChange.Smaller, 0, 720)]
        [InlineData(10, 12, BarPastSizeChange.Larger, 0, 720)]
        [InlineData(10, 12, BarPastSizeChange.Smaller, 720, 0)]
        // One bar: the lower zone starts one lap up whatever the option, one pitch or two.
        [InlineData(10, 10, BarPastSizeChange.Larger, 0, 600)]
        [InlineData(10, 10, BarPastSizeChange.Smaller, 0, 600)]
        public void Where_two_spiral_zones_meet_one_runs_on_by_their_lap(double above, double below, BarPastSizeChange past,
            double upperOn, double lowerOn)
        {
            var input = new Input { Preferences = Input.With(pastSize: past, endTurns: SpiralEndTurns.None,
                                                             roundAsCode: false) };
            input.Spiral.Clear();
            input.Spiral.Add(new SpiralZoneRow(0, "P1", 0, 6000, above, 100));
            input.Spiral.Add(new SpiralZoneRow(1, "P1", 6000, 12000, below, 150));

            PileSchedule schedule = input.Build();

            Expect.Only(schedule);
            double inside = 1000 - 2 * 75 - 2 * Math.Max(above, below);
            double upper = 5925.0 / 100 * BarCutting.HelixTurn(inside + above, 100);        // from 75 (#1561)
            double lower = 6000.0 / 150 * BarCutting.HelixTurn(inside + below, 150);
            CageZone[] zones = Expect.Type(schedule, "P1").Zones.Where(z => z.Table == PileTables.Spiral).ToArray();
            Assert.Equal(upper + upperOn, zones[0].SpiralLength.Value, 6);
            Assert.Equal(lower + lowerOn, zones[1].SpiralLength.Value, 6);
            BarRun first = BarCutting.Cut(upper + upperOn, 12000, 60 * above, 1), second = BarCutting.Cut(lower + lowerOn, 12000, 60 * below, 1);
            Assert.Equal(new[] { (first.FullBars, 12000), (1, first.LastLength), (second.FullBars, 12000), (1, second.LastLength) },
                         Expect.Bars(Expect.Type(schedule, "P1"), BarRole.Spiral).Select(b => (b.PerPile, b.Length)));
        }

        [Fact]
        public void A_spiral_zone_between_two_others_can_run_on_both_ways()
        {
            // T12, T12, then T10: the middle zone starts one lap up beside the same bar, and runs one on down past the change.
            var input = new Input { Preferences = Input.With(endTurns: SpiralEndTurns.None, roundAsCode: false) };
            input.Spiral.Clear();
            input.Spiral.Add(new SpiralZoneRow(0, "P1", 0, 4000, 12, 100));
            input.Spiral.Add(new SpiralZoneRow(1, "P1", 4000, 8000, 12, 150));
            input.Spiral.Add(new SpiralZoneRow(2, "P1", 8000, 12000, 10, 150));

            PileSchedule schedule = input.Build();

            Expect.Only(schedule);
            CageZone[] zones = Expect.Type(schedule, "P1").Zones.Where(z => z.Table == PileTables.Spiral).ToArray();
            double inside = 1000 - 2 * 75 - 2 * 12;
            Assert.Equal(3925.0 / 100 * BarCutting.HelixTurn(inside + 12, 100), zones[0].SpiralLength.Value, 6);
            Assert.Equal(4000.0 / 150 * BarCutting.HelixTurn(inside + 12, 150) + 720 + 720, zones[1].SpiralLength.Value, 6);
            Assert.Equal(4000.0 / 150 * BarCutting.HelixTurn(inside + 10, 150), zones[2].SpiralLength.Value, 6);
        }

        [Fact]
        public void A_refused_size_change_option_laps_a_spiral_whose_size_changes_by_its_default()
        {
            PileSchedule schedule = TwoSpirals((BarPastSizeChange)2);

            Issue issue = Expect.Replaced(schedule, PileTables.BarPastSizeChange, "2", "0");
            Expect.Cell(issue.Cells.Single(), PileTables.Settings, 0, PileTables.BarPastSizeChange);
            Expect.BuiltAs(TwoSpirals(BarPastSizeChange.Larger), schedule);
        }

        private static PileSchedule TwoSpirals(BarPastSizeChange pastSize)
        {
            var input = new Input { Preferences = Input.With(pastSize: pastSize) };
            input.Spiral.Clear();
            input.Spiral.Add(new SpiralZoneRow(0, "P1", 0, 6000, 12, 150));
            input.Spiral.Add(new SpiralZoneRow(1, "P1", 6000, 12000, 10, 150));
            return input.Build();
        }

        // ---- Input ----------------------------------------------------------------------------------------------

        [Fact]
        public void A_missing_preferences_object_or_a_null_row_is_a_programming_error()
        {
            Assert.Throws<ArgumentNullException>(() => new PileProject(null, null, null, null, null, null));
            Assert.Throws<ArgumentException>(() => new PileProject(Input.With(), new PileTypeRow[] { null }, null, null, null, null));
            Assert.Throws<ArgumentNullException>(() => PileSchedule.Build(null));
        }

        [Fact]
        public void Null_tables_are_empty_tables()
        {
            PileSchedule schedule = PileSchedule.Build(new PileProject(Input.With(), null, null, null, null, null));

            Assert.Empty(schedule.Types);
            Expect.Only(schedule);
            Assert.Equal(0.0, schedule.KgTotal);
        }

        // ---- The key plan's piles (#736) -------------------------------------------------------------------------

        /// <summary>P1's two piles and a P2 with one pile, B1, each pile with its coordinates.</summary>
        private static Input TwoTypes(KeyPlanPiles keyPlan, OnKeyPlan a1 = OnKeyPlan.No, OnKeyPlan a2 = OnKeyPlan.No,
                                      OnKeyPlan b1 = OnKeyPlan.No)
        {
            var input = new Input { Preferences = Input.With(keyPlan: keyPlan) };
            input.Types.Add(new PileTypeRow(1, "P2", 1000, 75, 12000, null));
            input.Longitudinal.Add(new LongitudinalZoneRow(1, "P2", 0, 12000, 16, 20));
            input.Spiral.Add(new SpiralZoneRow(1, "P2", 0, 12000, 10, 150));
            input.Piles.Clear();
            input.Piles.Add(new PileRow(0, "A1", "P1", 1000.0, 2000.0, -2.5, -14.575, a1));
            input.Piles.Add(new PileRow(1, "A2", "P1", 1003.6, 2000.0, -2.5, -14.575, a2));
            input.Piles.Add(new PileRow(2, "B1", "P2", 1010.0, 2005.0, -2.5, -14.575, b1));
            return input;
        }

        private static string Plan(PileSchedule schedule, string type)
        {
            IReadOnlyList<KeyPlanPile> plan = schedule.KeyPlan(Expect.Type(schedule, type));
            return plan == null ? null : string.Join(" ", plan.Select(p => p.Pile.Row.Mark + (p.OwnType ? "*" : "")));
        }

        [Fact]
        public void A_new_projects_key_plan_shows_the_types_own_piles()
        {
            // The owner's answer «النوع (مُوصى به)» (#736): a new project starts with the type the sheet is for.
            Assert.Equal(KeyPlanPiles.Type, new PilePreferences(12000, 40, 60, 40, 100).KeyPlanPiles);
            PileSchedule schedule = TwoTypes(KeyPlanPiles.Type, b1: OnKeyPlan.Yes).Build();

            Assert.Equal(KeyPlanPiles.Type, schedule.KeyPlanPiles);
            Assert.Equal("A1* A2*", Plan(schedule, "P1"));
            Assert.Equal("B1*", Plan(schedule, "P2"));
            Expect.Only(schedule);
        }

        [Fact]
        public void The_whole_projects_key_plan_fills_the_types_piles_and_leaves_the_others_open()
        {
            PileSchedule schedule = TwoTypes(KeyPlanPiles.Project).Build();

            Assert.Equal("A1* A2* B1", Plan(schedule, "P1"));
            Assert.Equal("A1 A2 B1*", Plan(schedule, "P2"));
        }

        [Fact]
        public void A_key_plan_of_chosen_piles_shows_the_piles_marked_on_it_whatever_their_type()
        {
            // The owner's answer (#736 issuecomment-7834837007): the piles chosen are the Piles rows marked Yes.
            PileSchedule schedule = TwoTypes(KeyPlanPiles.ChosenPiles, a2: OnKeyPlan.Yes, b1: OnKeyPlan.Yes).Build();

            Assert.Equal("A2* B1", Plan(schedule, "P1"));
            Assert.Equal("A2 B1*", Plan(schedule, "P2"));
            Assert.Equal("", Plan(TwoTypes(KeyPlanPiles.ChosenPiles).Build(), "P1"));
        }

        [Fact]
        public void A_pile_without_both_coordinates_is_left_off_the_key_plan()
        {
            Input input = TwoTypes(KeyPlanPiles.Project);
            input.Piles[0] = new PileRow(0, "A1", "P1", null, 2000.0, -2.5, -14.575);
            input.Piles[2] = new PileRow(2, "B1", "P2", 1010.0, null, -2.5, -14.575);

            Assert.Equal("A2*", Plan(input.Build(), "P1"));
        }

        [Theory]
        [InlineData(double.NaN, 2000.0)]
        [InlineData(1003.6, double.NaN)]
        [InlineData(double.PositiveInfinity, 2000.0)]
        [InlineData(1003.6, double.NegativeInfinity)]
        public void A_pile_whose_coordinate_is_no_number_is_left_off_the_key_plan_as_P04_counts_it(double x, double y)
        {
            // One rule decides whether a pile has coordinates, for P-04 and the key plan alike (PileRow.HasCoordinates):
            // a cell that holds no number reaches the core as NaN.
            Input input = TwoTypes(KeyPlanPiles.Project);
            input.Piles[1] = new PileRow(1, "A2", "P1", x, y, -2.5, -14.575);

            Assert.Equal("A1* B1", Plan(input.Build(), "P1"));
        }

        [Fact]
        public void A_pile_of_no_scheduled_type_is_an_open_pile_on_the_whole_projects_plan()
        {
            Input input = TwoTypes(KeyPlanPiles.Project);
            input.Piles.Add(new PileRow(3, "C1", "P9", 1020.0, 2000.0, -2.5, -14.575));

            Assert.Equal("A1* A2* B1 C1", Plan(input.Build(), "P1"));
        }

        [Theory]
        [InlineData(3)]
        [InlineData(-1)]
        public void A_key_plan_setting_refused_shows_the_types_own_piles(int keyPlan)
        {
            PileSchedule schedule = TwoTypes((KeyPlanPiles)keyPlan).Build();

            Issue issue = Expect.Replaced(schedule, PileTables.KeyPlanPiles, keyPlan.ToString(CultureInfo.InvariantCulture), "0");
            Expect.Cell(issue.Cells.Single(), PileTables.Settings, 0, PileTables.KeyPlanPiles);
            Assert.Equal("2", issue.Data["max"]);
            Expect.Only(schedule, PileRules.ValueImpossible);
            Assert.Equal("A1* A2*", Plan(schedule, "P1"));
            Assert.Equal("B1*", Plan(schedule, "P2"));
            Assert.Empty(Expect.Type(schedule, "P1").Blocked);
        }

        [Theory]
        [InlineData(2)]
        [InlineData(-1)]
        public void A_pile_marked_neither_yes_nor_no_is_refused_on_its_cell_and_stops_a_plan_of_chosen_piles(int mark)
        {
            PileSchedule schedule = TwoTypes(KeyPlanPiles.ChosenPiles, a1: OnKeyPlan.Yes, a2: (OnKeyPlan)mark).Build();

            Issue issue = Expect.Single(schedule, PileRules.ValueImpossible);
            Expect.Cell(issue.Cells.Single(), PileTables.Piles, 1, PileTables.OnKeyPlan);
            Assert.DoesNotContain(issue.Data, d => d.Key == "type");
            Assert.Equal("1", issue.Data["max"]);
            Expect.Blocks(issue, (OutputKind.KeyPlan, null));
            Expect.Only(schedule, PileRules.ValueImpossible);
            Assert.Null(Plan(schedule, "P1"));
        }

        [Fact]
        public void A_pile_marked_neither_yes_nor_no_stops_no_plan_that_does_not_read_the_marks()
        {
            PileSchedule schedule = TwoTypes(KeyPlanPiles.Type, a2: (OnKeyPlan)2).Build();

            Issue issue = Expect.Single(schedule, PileRules.ValueImpossible);
            Expect.Cell(issue.Cells.Single(), PileTables.Piles, 1, PileTables.OnKeyPlan);
            Assert.Empty(issue.Blocks);
            Assert.Equal("A1* A2*", Plan(schedule, "P1"));
        }

        // ---- The projection into the pile cap (#788) -------------------------------------------------------------

        [Fact]
        public void An_explicit_zero_projects_nothing()
        {
            PileSchedule schedule = new Input { Preferences = Input.With(projection: 0) }.Build();

            Expect.Only(schedule);
            Assert.All(Expect.Placed(Expect.Type(schedule, "P1"), BarRole.Longitudinal), bar => Assert.Equal(0.0, bar.From));
        }

        [Fact]
        public void The_bars_that_reach_the_cut_off_start_the_projection_above_it_and_are_cut_again()
        {
            // 16T20 the whole 12 m cage, 40 bar diameters into the cap: each run, 12800 mm, is longer than a stock bar, so it
            // is cut again into a stock bar and the rest with its lap (40 x 20): 12000 and 1600.
            var input = new Input { Preferences = Input.With(projection: 40) };

            PileSchedule schedule = input.Build();

            Expect.Only(schedule, PileRules.LastBarHalfLap);
            List<BarPlacement> bars = Expect.Placed(Expect.Type(schedule, "P1"), BarRole.Longitudinal).ToList();
            Assert.Equal(new[] { 12000, 1600 }, bars.Select(b => b.Bar.Length));
            Assert.All(bars, bar => Assert.Equal(-800.0, bar.From));
            Assert.All(bars, bar => Assert.Equal(16, bar.PerPile));
        }

        [Fact]
        public void A_run_that_starts_below_the_cut_off_does_not_project()
        {
            // 16T25 to 6 m, then 16T20, the smaller bars running up the larger bar's lap (40 x 25 = 1000): the T20 runs start at
            // 5 m and keep their length; the T25 runs, 6 m, start 1000 mm above the cut-off.
            var input = new Input
            {
                Preferences = Input.With(pastSize: BarPastSizeChange.Smaller,
                                         projection: 40),
            }.WithLongitudinal(0, 6000, 16, 25, 6000, 12000, 16, 20);

            PileSchedule schedule = input.Build();

            List<BarPlacement> bars = Expect.Placed(Expect.Type(schedule, "P1"), BarRole.Longitudinal).ToList();
            BarPlacement upper = bars.Single(b => b.Bar.Bar == 25), lower = bars.Single(b => b.Bar.Bar == 20);
            Assert.Equal(-1000.0, upper.From);
            Assert.Equal(7000, upper.Bar.Length);
            Assert.Equal(5000.0, lower.From);
            Assert.Equal(7000, lower.Bar.Length);
        }

        [Theory]
        [InlineData(250.0)]
        [InlineData(-5.0)]
        public void An_impossible_projection_projects_nothing(double projection)
        {
            PileSchedule schedule = new Input { Preferences = Input.With(projection: projection) }.Build();

            Issue issue = Expect.Replaced(schedule, PileTables.Projection, projection.ToString(CultureInfo.InvariantCulture), "0");
            Expect.Cell(issue.Cells.Single(), PileTables.Settings, 0, PileTables.Projection);
            Expect.BuiltAs(new Input().Build(), schedule);
        }

        [Fact]
        public void An_impossible_projection_leaves_the_rings_where_the_bar_size_changes()
        {
            double[] zones = { 0, 6000, 16, 25, 6000, 12000, 16, 20 };
            PileSchedule schedule = new Input { Preferences = Input.With(projection: double.PositiveInfinity) }.WithLongitudinal(zones).Build();

            Assert.Equal("0", Expect.Single(schedule, PileRules.ValueImpossible).Data["used"]);
            Expect.BuiltAs(new Input().WithLongitudinal(zones).Build(), schedule);
        }

        // ---- Bundles (#1501) -----------------------------------------------------------------------------------

        [Theory]
        [InlineData(double.NaN)]
        [InlineData(1.0)]
        public void A_blank_bundle_or_1_lays_single_bars(double bundle)
        {
            PileSchedule single = new Input().Build();
            var input = new Input();
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 20, bundle);

            PileSchedule schedule = input.Build();

            Expect.Only(schedule);
            Assert.Equal(Lines(single), Lines(schedule));
        }

        [Theory]
        [InlineData(4.0)]      // EN 1992-1-1 8.9.3(3) laps no bundle of more than three bars
        [InlineData(0.0)]
        [InlineData(1.5)]
        public void A_bundle_outside_1_to_3_whole_bars_lays_single_bars(double bundle)
        {
            var input = new Input();
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, 12, 20, bundle);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Replaced(schedule, PileTables.BarsPerBundle, bundle.ToString(CultureInfo.InvariantCulture), "1");
            Expect.Cell(issue.Cells.Single(), PileTables.Longitudinal, 0, PileTables.BarsPerBundle);
            Assert.Equal("3", issue.Data["max"]);
            Assert.Equal("true", issue.Data["whole"]);
            Expect.BuiltAs(new Input().WithLongitudinal(0, 12000, 12, 20).Build(), schedule);
        }

        [Fact]
        public void A_count_that_is_not_a_whole_number_of_bundles_is_laid_in_single_bars()
        {
            var input = new Input();
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, 15, 20, 2);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Replaced(schedule, PileTables.Count, "15", "1");     // used: the bars per bundle
            Assert.Equal(2, issue.Cells.Count);
            Expect.Cell(issue.Cells[0], PileTables.Longitudinal, 0, PileTables.Count);
            Expect.Cell(issue.Cells[1], PileTables.Longitudinal, 0, PileTables.BarsPerBundle);
            Assert.Equal(2.0, Number(issue, "bundle"));
            Expect.BuiltAs(new Input().WithLongitudinal(0, 12000, 15, 20).Build(), schedule);
        }

        [Theory]
        [InlineData(11.5, 12.0, true)]      // 12 bars are 6 bundles of 2
        [InlineData(12.5, 13.0, false)]     // 13 are not whole bundles, so they are laid single, with a Warning of its own
        public void A_count_that_goes_up_is_held_to_its_bundle_as_the_count_used(double count, double up, bool bundled)
        {
            var input = new Input();
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, count, 20, 2);
            var whole = new Input();
            whole.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, up, 20, bundled ? 2 : 1);

            PileSchedule schedule = input.Build();

            List<Issue> refused = schedule.Issues.Where(i => i.RuleId == PileRules.ValueImpossible).ToList();
            Assert.Equal(bundled ? 1 : 2, refused.Count);
            Expect.Cell(refused[0].Cells.Single(), PileTables.Longitudinal, 0, PileTables.Count);
            Assert.Equal((count, up), (Number(refused[0], "value"), Number(refused[0], "used")));
            if (!bundled) Assert.Equal((2.0, 1.0), (Number(refused[1], "bundle"), Number(refused[1], "used")));
            Expect.BuiltAs(whole.Build(), schedule);
        }

        [Theory]
        [InlineData(600, true)]
        [InlineData(800, false)]
        public void ZoneWarning_checks_the_actual_places_even_without_a_splice(int diameter, bool clash)
        {
            var input = new Input { Preferences = Input.With(lapLong: 60) };
            input.Types[0] = new PileTypeRow(0, "P1", diameter, 100, 9000, 2);
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 5000, 20, 32);
            input.Longitudinal.Add(new LongitudinalZoneRow(1, "P1", 5000, 9000, 26, 32, 2));
            input.Spiral[0] = new SpiralZoneRow(0, "P1", 0, 9000, 12, 150);
            input.Rings.Clear();
            var schedule = input.Build();
            var type = schedule.Types.Single();
            Assert.Equal(IssueSeverity.Warning, Expect.Single(schedule, PileRules.BundleChange).Severity);
            var places = type.Lines.SelectMany(l => l.Bars).Where(b => b.To == 9000).GroupBy(b => b.Place).ToList();
            Assert.Equal(20, places.Count);
            Assert.Equal(6, places.Count(p => p.Count() == 2));
            Assert.Equal(clash, type.BarsCollide);
            Assert.Equal(clash, type.DrawingStops);
            var limits = schedule.Issues.Where(i => i.RuleId == PileRules.ClearSpacing).OrderBy(i => Number(i, "from")).ToList();
            Assert.Equal(new[] { 3080.0, 5000.0 }, limits.Select(i => Number(i, "from")));
            Assert.Equal(new[] { 5000.0, 9000.0 }, limits.Select(i => Number(i, "to")));
            Assert.Equal(clash, schedule.Issues.Any(i => i.RuleId == PileRules.ClearSpacing && i.Severity == IssueSeverity.Error));
            Assert.Empty(type.Laps);
        }

        [Theory]
        [InlineData(9750, 8075)]
        [InlineData(11800, 10075)]
        public void ZoneWarning_measures_overrun_at_the_last_placed_ring(int end, int last)
        {
            var input = new Input { Preferences = Input.With(rings: RingDistribution.FromTop) };
            input.Types[0] = new PileTypeRow(0, "P1", 1200, 100, 9000, 1);
            input.Piles = new List<PileRow> { new PileRow(0, "P-01", "P1", 1000, 2000, -2, -11.1) };
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 9000, 12, 25);
            input.Spiral[0] = new SpiralZoneRow(0, "P1", 0, 9000, 12, 150);
            input.Rings[0] = new RingZoneRow(0, "P1", 0, end, 20, 2000);
            var schedule = input.Build();
            var issue = Expect.Single(schedule, PileRules.ZonesDoNotCover);
            Assert.Equal(end, Number(issue, "to"));
            Assert.Equal(last, schedule.Types.Single().Rings.Max(r => r.At));
            if (last > 9100) Assert.Equal(last - 9100, Number(issue, "pastToe"), 6);
            else Assert.False(issue.Data.ContainsKey("pastToe"));
        }

        [Fact]
        public void Bundles_that_change_their_places_keep_the_continuing_bars()
        {
            // 8 bundles of 2T20 to 6 m, then 12T20: 12 places below the 8 above, and more bars go on than the 8 first bars.
            var input = new Input();
            input.Longitudinal.Clear();
            input.Longitudinal.Add(new LongitudinalZoneRow(0, "P1", 0, 6000, 16, 20, 2));
            input.Longitudinal.Add(new LongitudinalZoneRow(1, "P1", 6000, 12000, 12, 20));

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.BundleChange);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Assert.Equal("P1", issue.Data["type"]);
            Assert.Equal("places", issue.Data["problem"]);
            Assert.Equal("16", issue.Data["above"]);
            Assert.Equal("2", issue.Data["aboveBundle"]);
            Assert.Equal("12", issue.Data["below"]);
            Assert.Equal("1", issue.Data["belowBundle"]);
            Assert.Equal(6000.0, Number(issue, "from"));
            Assert.Equal(4, issue.Cells.Count);
            Expect.Cell(issue.Cells[0], PileTables.Longitudinal, 0, PileTables.Count);
            Expect.Cell(issue.Cells[1], PileTables.Longitudinal, 0, PileTables.BarsPerBundle);
            Expect.Cell(issue.Cells[2], PileTables.Longitudinal, 1, PileTables.Count);
            Expect.Cell(issue.Cells[3], PileTables.Longitudinal, 1, PileTables.BarsPerBundle);
            Assert.Empty(issue.Blocks);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            var continuing = p1.Lines.SelectMany(l => l.Bars).Where(b => b.To == 12000).ToList();
            Assert.Equal(12, continuing.Count);
            Assert.Equal(new[] { 1, 1, 1, 1, 2, 2, 2, 2 }, continuing.GroupBy(b => b.Place).Select(g => g.Count()).OrderBy(n => n));
            Assert.NotEmpty(Expect.Bars(p1, BarRole.Ring));
            Expect.Only(schedule, PileRules.BundleChange);
        }

        [Theory]
        [InlineData(16.0, 2.0, 8.0, 1.0)]      // 8 bundles of 2, then their 8 first bars: each keeps its place
        [InlineData(16.0, 2.0, 4.0, 1.0)]      // then 4 of them: those that go on keep theirs
        [InlineData(8.0, 1.0, 16.0, 2.0)]      // 8 bars, then a second bar beside each
        [InlineData(12.0, 1.0, 12.0, 1.0)]     // single bars on both sides: no bundle to check
        [InlineData(16.0, 2.0, 16.0, 2.0)]     // 8 bundles of 2 on both sides (#1582's review)
        [InlineData(24.0, 3.0, 16.0, 2.0)]     // 8 bundles of 3, then 8 of 2: the third bars stop, each pair keeps its place
        public void Bundles_whose_bars_keep_their_places_are_laid(double above, double aboveBundle, double below,
                                                                  double belowBundle)
        {
            var input = new Input();
            input.Longitudinal.Clear();
            input.Longitudinal.Add(new LongitudinalZoneRow(0, "P1", 0, 6000, above, 20, aboveBundle));
            input.Longitudinal.Add(new LongitudinalZoneRow(1, "P1", 6000, 12000, below, 20, belowBundle));

            PileSchedule schedule = input.Build();

            Assert.DoesNotContain(schedule.Issues, i => i.RuleId == PileRules.BundleChange);
            Assert.False(Expect.Type(schedule, "P1").IsBlocked(BarRole.Longitudinal));
            Assert.NotEmpty(Expect.Bars(Expect.Type(schedule, "P1"), BarRole.Longitudinal));
        }

        [Fact]
        public void Bundles_added_where_single_bars_stood_in_fewer_places_warn()
        {
            // 12T20, then 8 bundles of 2T20: 8 places below the 12 above, and 12 bars would go on.
            var input = new Input();
            input.Longitudinal.Clear();
            input.Longitudinal.Add(new LongitudinalZoneRow(0, "P1", 0, 6000, 12, 20));
            input.Longitudinal.Add(new LongitudinalZoneRow(1, "P1", 6000, 12000, 16, 20, 2));

            Issue issue = Expect.Single(input.Build(), PileRules.BundleChange);

            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Assert.Empty(issue.Blocks);
            Assert.Equal("places", issue.Data["problem"]);
            Assert.Equal("1", issue.Data["aboveBundle"]);
            Assert.Equal("2", issue.Data["belowBundle"]);
        }

        [Fact]
        public void A_bundle_whose_bar_size_changes_keeps_the_arrangement_and_the_rings()
        {
            var input = new Input();
            input.Longitudinal.Clear();
            input.Longitudinal.Add(new LongitudinalZoneRow(0, "P1", 0, 6000, 16, 25, 2));
            input.Longitudinal.Add(new LongitudinalZoneRow(1, "P1", 6000, 12000, 8, 20));

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.BundleChange);
            Assert.Equal("size", issue.Data["problem"]);
            Assert.Equal(4, issue.Cells.Count);
            Expect.Cell(issue.Cells[0], PileTables.Longitudinal, 0, PileTables.Bar);
            Expect.Cell(issue.Cells[1], PileTables.Longitudinal, 0, PileTables.BarsPerBundle);
            Expect.Cell(issue.Cells[2], PileTables.Longitudinal, 1, PileTables.Bar);
            Expect.Cell(issue.Cells[3], PileTables.Longitudinal, 1, PileTables.BarsPerBundle);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Assert.Empty(issue.Blocks);
            var type = Expect.Type(schedule, "P1");
            Assert.Empty(type.Blocked);
            Assert.Contains(type.Placements, b => b.Bar.Bar == 20 && b.PerPile == 8 && b.To == 12000);
            Assert.NotEmpty(type.Rings);
        }

        [Fact]
        public void A_refused_zone_is_not_checked_for_its_bundle_change()
        {
            var input = new Input();
            input.Longitudinal.Clear();
            input.Longitudinal.Add(new LongitudinalZoneRow(0, "P1", 0, 6000, 16, 20, 4));
            input.Longitudinal.Add(new LongitudinalZoneRow(1, "P1", 6000, 12000, 12, 20));

            PileSchedule schedule = input.Build();

            Expect.Single(schedule, PileRules.ValueImpossible);
            Assert.DoesNotContain(schedule.Issues, i => i.RuleId == PileRules.BundleChange);
        }

        [Theory]
        // Lapped 40 x 32 = 1,280 mm, staggered 1.3 laps = 1,664, or one lap, 1,280; cut lengths to 25 mm. The last bar of
        // a bundle starts its first stock bar a stagger shorter for each bar before it, rounded down; less its lap, that
        // bar must still be a stagger long. Where it is, that first stock bar is cut, one to each of the bundles. The last
        // two rows stand a step either side of that limit (#1582's review).
        [InlineData(4500.0, 16.0, 2.0, BundleLapStagger.OnePointThreeLaps, true, 2825.0)]     // 2,836 down: 1,545 < 1,664
        [InlineData(4500.0, 16.0, 2.0, BundleLapStagger.OneLap, false, 3200.0)]               // 3,220 down: 1,920 >= 1,280
        [InlineData(6000.0, 16.0, 2.0, BundleLapStagger.OnePointThreeLaps, false, 4325.0)]    // 4,336 down: 3,045
        [InlineData(6000.0, 18.0, 3.0, BundleLapStagger.OnePointThreeLaps, true, 2650.0)]     // then 2,661 down: 1,370
        [InlineData(4600.0, 16.0, 2.0, BundleLapStagger.OnePointThreeLaps, true, 2925.0)]     // 2,936 down: 1,645 < 1,664
        [InlineData(4625.0, 16.0, 2.0, BundleLapStagger.OnePointThreeLaps, false, 2950.0)]    // 2,961 down: 1,670
        public void A_stock_bar_too_short_to_stagger_a_bundles_laps_laps_them_at_one_level(double stock, double count,
            double bundle, BundleLapStagger stagger, bool tooShort, double first)
        {
            var input = new Input { Preferences = Input.With(stock: stock, stagger: stagger) };
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, count, 32, bundle);

            PileSchedule schedule = input.Build();

            Assert.Equal(tooShort ? 1 : 0, schedule.Issues.Count(i => i.RuleId == PileRules.LapTooLong));
            bool staggered = Expect.Bars(Expect.Type(schedule, "P1"), BarRole.Longitudinal)
                                   .Any(b => b.Length == first && b.PerPile == count / bundle);     // rounded down (#1582's review)
            Assert.Equal(!tooShort, staggered);
            if (!tooShort) return;
            Issue issue = Expect.Single(schedule, PileRules.LapTooLong);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Assert.Equal("P1", issue.Data["type"]);
            Assert.Equal("longitudinal", issue.Data["role"]);
            Assert.Equal(1280.0, Number(issue, "lap"));
            Assert.Equal(stock, Number(issue, "stock"));
            Assert.Equal(bundle, Number(issue, "bundle"));
            Assert.Equal(1.3 * 1280, Number(issue, "stagger"), 9);
            Assert.Equal(5, issue.Cells.Count);
            Expect.Cell(issue.Cells[0], PileTables.Settings, 0, PileTables.LapLongitudinal);
            Expect.Cell(issue.Cells[1], PileTables.Settings, 0, PileTables.StockLength);
            Expect.Cell(issue.Cells[2], PileTables.Settings, 0, PileTables.BundleLapStagger);
            Expect.Cell(issue.Cells[3], PileTables.Longitudinal, 0, PileTables.Bar);
            Expect.Cell(issue.Cells[4], PileTables.Longitudinal, 0, PileTables.BarsPerBundle);
            Assert.Empty(issue.Blocks);
            // Every bar is cut as a single bar is, its laps level with its bundle's others.
            var single = new Input { Preferences = Input.With(stock: stock) }.WithLongitudinal(0, 12000, count, 32);
            Assert.Equal(Lines(single.Build()), Lines(schedule));
        }

        [Fact]
        public void A_lap_of_half_a_stock_bar_is_too_long_once_for_a_bundle()
        {
            var input = new Input { Preferences = Input.With(lapLong: 200) };
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 32, 2);

            Issue issue = Expect.Single(input.Build(), PileRules.LapTooLong);

            Assert.False(issue.Data.ContainsKey("bundle"));
        }

        [Theory]
        // 14 bundles of 2T32 on the circle 830: 798 sin(pi/14) - 64 = 113.6 mm between them, over 100. From 6,000 bars the laps
        // are staggered (3,045 >= 1,664), and a third bar stands beside each pair, 96 wide. From 4,500 K-01 finds the stagger does
        // not fit (2,825 - 1,280 = 1,545), so both bars lap at one level, four side by side, 128 wide.
        [InlineData(4500.0, false, 128.0)]
        [InlineData(6000.0, true, 96.0)]
        public void A_bundles_stock_laps_are_measured_with_every_bar_that_laps_there(double stock, bool staggered, double wide)
        {
            var input = new Input { Preferences = Input.With(stock: stock) };
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, 28, 32, 2);

            PileSchedule schedule = input.Build();

            Assert.Equal(staggered, schedule.Issues.All(i => i.RuleId != PileRules.LapTooLong));
            Issue lap = schedule.Issues.First(i => i.RuleId == PileRules.ClearSpacing && i.Data.ContainsKey("lap"));
            Assert.Equal(SectionGap(14, Enumerable.Repeat(32.0, (int)wide / 32).ToArray()), Number(lap, "clear"), 9);
        }

        [Fact]
        public void A_bundles_clear_spacing_is_between_bundles()
        {
            // 20 bundles of 2T20 on the circle 830: 86.92 mm between the outer bars, under 100; 40 single bars leave 43.6.
            var bundled = new Input();
            bundled.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, 40, 20, 2);
            var single = new Input();
            single.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, 40, 20);

            Issue between = Expect.Single(bundled.Build(), PileRules.ClearSpacing);
            Issue apart = Expect.Single(single.Build(), PileRules.ClearSpacing);

            Assert.Equal(SectionGap(20, 20, 20), Number(between, "clear"), 9);
            Assert.Equal("40", between.Data["count"]);
            Assert.Equal("2", between.Data["bundle"]);
            Assert.Equal(810 * Math.Sin(Math.PI / 40) - 20, Number(apart, "clear"), 9);
            Assert.False(apart.Data.ContainsKey("bundle"));
        }

        [Fact]
        public void A_stagger_outside_its_choices_is_1_3_laps()
        {
            PileSchedule schedule = Bundled((BundleLapStagger)2);

            Issue issue = Expect.Replaced(schedule, PileTables.BundleLapStagger, "2", "0");
            Expect.Cell(issue.Cells.Single(), PileTables.Settings, 0, PileTables.BundleLapStagger);
            Assert.Equal("1", issue.Data["max"]);
            Assert.Equal("true", issue.Data["whole"]);
            Expect.BuiltAs(Bundled(BundleLapStagger.OnePointThreeLaps), schedule);
        }

        /// <summary>8 bundles of 2T20 over 18 m, where each bar laps.</summary>
        private static PileSchedule Bundled(BundleLapStagger stagger)
        {
            Input input = Cage(18000, Input.With(stagger: stagger), 0, 18000, 16, 20);
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 18000, 16, 20, 2);
            return input.Build();
        }

        [Fact]
        public void A_stagger_outside_its_choices_stops_nothing_where_no_type_bundles()
        {
            PileSchedule schedule = new Input { Preferences = Input.With(stagger: (BundleLapStagger)2) }.Build();

            Assert.Empty(Expect.Single(schedule, PileRules.ValueImpossible).Blocks);
            Assert.NotEmpty(Expect.Bars(Expect.Type(schedule, "P1"), BarRole.Longitudinal));
        }
    }
}
