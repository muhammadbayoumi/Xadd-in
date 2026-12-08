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
            Assert.Empty(schedule.Issues);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Empty(p1.Blocked);
            Assert.Equal(new[] { "P1-01", "P1-02", "P1-03", "P1-04" }, p1.Bars.Select(b => b.Mark));
            Assert.Equal(2, p1.Piles);
            Assert.Equal(810.0, p1.LongitudinalCircle.Value, 9);
        }

        // ---- V-01 --------------------------------------------------------------------------------------------

        [Fact]
        public void An_impossible_stock_length_stops_every_bar_of_every_type()
        {
            var input = new Input { Settings = Input.With(stock: double.NaN) };

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.ValueImpossible);
            Assert.Equal(IssueSeverity.Error, issue.Severity);
            Expect.Cell(issue.Cells.Single(), PileTables.Settings, 0, PileTables.StockLength);
            Expect.Blocks(issue, (OutputKind.LongitudinalBars, null), (OutputKind.SpiralBars, null), (OutputKind.RingBars, null));
            Assert.Equal("NaN", issue.Data["value"]);
            Assert.Equal(PileTables.StockLength, issue.Data["field"]);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Empty(p1.Bars);
            Assert.Equal(new[] { BarRole.Longitudinal, BarRole.Spiral, BarRole.Ring }, p1.Blocked);
            Assert.False(schedule.IsComplete);
        }

        [Theory]
        [InlineData(BarRole.Longitudinal, PileTables.LapLongitudinal)]
        [InlineData(BarRole.Spiral, PileTables.LapSpiral)]
        [InlineData(BarRole.Ring, PileTables.LapRing)]
        public void An_impossible_lap_stops_its_own_bar_type_alone(BarRole role, string column)
        {
            var input = new Input
            {
                Settings = Input.With(lapLong: role == BarRole.Longitudinal ? 250 : 40,
                                      lapSpiral: role == BarRole.Spiral ? 250 : 60,
                                      lapRing: role == BarRole.Ring ? 250 : 40),
            };

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.ValueImpossible);
            Expect.Cell(issue.Cells.Single(), PileTables.Settings, 0, column);
            Assert.Equal(250.0, Number(issue, "value"));
            Expect.Blocks(issue, (Kind(role), null));
            Expect.Only(schedule, PileRules.ValueImpossible);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Equal(new[] { role }, p1.Blocked);
            foreach (BarRole other in Roles.Where(r => r != role))
                Assert.NotEmpty(Expect.Bars(p1, other));
        }

        [Theory]
        [InlineData(5000.0)]
        [InlineData(double.NaN)]
        public void An_impossible_minimum_spacing_blocks_nothing_and_skips_the_spacing_check(double minimum)
        {
            // Made, the check would warn on this cage with either minimum.
            var input = new Input { Settings = Input.With(minimum: minimum) };
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, 40, 20);   // dense: 43.6 mm clear

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.ValueImpossible);
            Assert.Empty(issue.Blocks);
            Assert.DoesNotContain(schedule.Issues, i => i.RuleId == PileRules.ClearSpacing);
            Assert.Equal(4, Expect.Type(schedule, "P1").Bars.Count);
        }

        [Theory]
        [InlineData(0.0, 75.0, 12000.0, "Diameter", null)]
        [InlineData(1000.0, -5.0, 12000.0, "Cover", null)]
        [InlineData(1000.0, 75.0, 250000.0, "CageLength", 810.0)]     // the circle does not read the cage length
        public void An_impossible_pile_type_value_stops_the_type(double diameter, double cover, double cage, string field,
                                                                 double? circle)
        {
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "P1", diameter, cover, cage);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.ValueImpossible);
            Expect.Cell(issue.Cells.Single(), PileTables.Types, 0, field);
            Expect.Blocks(issue, (OutputKind.LongitudinalBars, "P1"), (OutputKind.SpiralBars, "P1"), (OutputKind.RingBars, "P1"));
            Assert.Equal("P1", issue.Data["type"]);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Empty(p1.Bars);
            Assert.Equal(circle, p1.LongitudinalCircle);
            Expect.Only(schedule, PileRules.ValueImpossible);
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
        }

        [Theory]
        [MemberData(nameof(Bounds))]
        public void A_value_on_the_end_of_its_range_is_possible_and_one_past_it_is_not(string column, double value, bool possible)
        {
            var input = new Input();
            switch (column)
            {
                case PileTables.StockLength: input.Settings = Input.With(stock: value); break;
                case PileTables.LapLongitudinal: input.Settings = Input.With(lapLong: value); break;
                case PileTables.LapSpiral: input.Settings = Input.With(lapSpiral: value); break;
                case PileTables.LapRing: input.Settings = Input.With(lapRing: value); break;
                case PileTables.MinClearSpacing: input.Settings = Input.With(minimum: value); break;
                case PileTables.Diameter: input.Types[0] = new PileTypeRow(0, "P1", value, 75, 12000); break;
                case PileTables.Cover: input.Types[0] = new PileTypeRow(0, "P1", 1000, value, 12000); break;
                case PileTables.CageLength: input.Types[0] = new PileTypeRow(0, "P1", 1000, 75, value); break;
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
        public void A_count_that_is_not_whole_stops_the_longitudinal_bars_and_keeps_the_rings()
        {
            var input = new Input();
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, 12.5, 20);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.ValueImpossible);
            Expect.Cell(issue.Cells.Single(), PileTables.Longitudinal, 0, PileTables.Count);
            Expect.Blocks(issue, (OutputKind.LongitudinalBars, "P1"));
            Assert.Equal("true", issue.Data["whole"]);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Empty(Expect.Bars(p1, BarRole.Longitudinal));
            Assert.NotEmpty(Expect.Bars(p1, BarRole.Ring));
            Assert.NotEmpty(Expect.Bars(p1, BarRole.Spiral));
        }

        [Fact]
        public void An_impossible_spiral_bar_stops_the_spiral_and_the_rings_and_the_spacing_check()
        {
            var input = new Input();
            input.Spiral[0] = new SpiralZoneRow(0, "P1", 0, 12000, 0, 150);
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, 40, 20);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.ValueImpossible);
            Expect.Cell(issue.Cells.Single(), PileTables.Spiral, 0, PileTables.Bar);
            Expect.Blocks(issue, (OutputKind.SpiralBars, "P1"), (OutputKind.RingBars, "P1"));
            Expect.Only(schedule, PileRules.ValueImpossible);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Null(p1.LongitudinalCircle);
            Assert.Equal(new[] { BarRole.Longitudinal }, p1.Bars.Select(b => b.Role).Distinct());
        }

        [Fact]
        public void An_impossible_longitudinal_bar_leaves_the_circle_unknown_and_the_spiral_cut()
        {
            // With the bar unknown, nothing can say the cage does not fit: 300 - 2 x 75 - 2 x 10 leaves 130 mm.
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "P1", 300, 75, 12000);
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 100);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.ValueImpossible);
            Expect.Cell(issue.Cells.Single(), PileTables.Longitudinal, 0, PileTables.Bar);
            Expect.Blocks(issue, (OutputKind.LongitudinalBars, "P1"), (OutputKind.RingBars, "P1"));
            Expect.Only(schedule, PileRules.ValueImpossible);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Null(p1.LongitudinalCircle);
            Assert.Equal(new[] { BarRole.Spiral }, p1.Bars.Select(b => b.Role).Distinct());
        }

        [Fact]
        public void A_pitch_no_wider_than_its_bar_is_impossible_and_stops_the_spiral_alone()
        {
            var input = new Input();
            input.Spiral[0] = new SpiralZoneRow(0, "P1", 0, 12000, 10, 10);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.ValueImpossible);
            Expect.Cell(issue.Cells.Single(), PileTables.Spiral, 0, PileTables.Pitch);
            Assert.Equal(10.0, Number(issue, "min"));
            Assert.Equal("true", issue.Data["above"]);
            Expect.Blocks(issue, (OutputKind.SpiralBars, "P1"));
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
            input.Types[0] = new PileTypeRow(0, "  ", 1000, 75, 12000);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.TypeWithoutMark);
            Expect.Cell(issue.Cells.Single(), PileTables.Types, 0, PileTables.Type);
            Assert.Empty(schedule.Types);
            Assert.Equal(5, schedule.Issues.Count(i => i.RuleId == PileRules.UnknownType));
            Issue pile = schedule.Issues.First(i => i.RuleId == PileRules.UnknownType && i.Data.ContainsKey("pile"));
            Assert.Empty(pile.Blocks);
            Assert.All(schedule.Piles, p => Assert.False(p.IsCounted));
        }

        [Fact]
        public void Two_types_with_one_mark_stop_that_mark_and_nothing_else_is_raised()
        {
            var input = new Input();
            input.Types.Add(new PileTypeRow(1, " p1 ", 800, 75, 12000));

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.TypeMarkRepeated);
            Assert.Equal(2, issue.Cells.Count);
            Expect.Blocks(issue, (OutputKind.LongitudinalBars, "P1"), (OutputKind.SpiralBars, "P1"), (OutputKind.RingBars, "P1"));
            Assert.Empty(schedule.Types);
            Expect.Only(schedule, PileRules.TypeMarkRepeated);
            Assert.Equal(2, schedule.Piles.Count);
            Assert.All(schedule.Piles, p => Assert.False(p.IsCounted));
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
        public void A_pile_of_an_unknown_type_is_not_counted()
        {
            var input = new Input();
            input.Piles.Add(new PileRow(2, "B1", "P9", null, null, null, null));

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.UnknownType);
            Expect.Cell(issue.Cells.Single(), PileTables.Piles, 2, PileTables.Type);
            Assert.Empty(issue.Blocks);
            Assert.Equal(2, Expect.Type(schedule, "P1").Piles);
            Assert.Equal(new[] { true, true, false }, schedule.Piles.Select(p => p.IsCounted));
            Assert.Same(input.Piles[2], schedule.Piles[2].Row);
        }

        [Fact]
        public void A_pile_without_a_mark_or_a_type_is_not_counted()
        {
            var input = new Input();
            input.Piles.Add(new PileRow(2, " ", "", null, null, null, null));

            PileSchedule schedule = input.Build();

            Expect.Cell(Expect.Single(schedule, PileRules.PileWithoutMark).Cells.Single(), PileTables.Piles, 2, PileTables.Pile);
            Expect.Cell(Expect.Single(schedule, PileRules.UnknownType).Cells.Single(), PileTables.Piles, 2, PileTables.Type);
            Assert.False(schedule.Piles[2].IsCounted);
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
            yield return new object[] { "beyond", BarRole.Ring, new[] { 0.0, 12500.0 }, "beyond", 12000.0, 12500.0,
                new[] { (PileTables.Rings, 0, PileTables.To), (PileTables.Types, 0, PileTables.CageLength) } };
            yield return new object[] { "bottom", BarRole.Longitudinal, new[] { 0.0, 11000.0 }, "uncovered", 11000.0, 12000.0,
                new[] { (PileTables.Longitudinal, 0, PileTables.To), (PileTables.Types, 0, PileTables.CageLength) } };
        }

        [Theory]
        [MemberData(nameof(Covers))]
        public void Zones_that_do_not_cover_the_cage_stop_their_bar_type_alone(string name, BarRole role, double[] zones,
            string problem, double from, double to, (string Table, int Row, string Column)[] cells)
        {
            var input = new Input();
            if (role == BarRole.Longitudinal) input.Longitudinal.Clear();
            if (role == BarRole.Spiral) input.Spiral.Clear();
            if (role == BarRole.Ring) input.Rings.Clear();
            for (int i = 0; i < zones.Length / 2; i++)
            {
                double f = zones[2 * i], t = zones[2 * i + 1];
                if (role == BarRole.Longitudinal) input.Longitudinal.Add(new LongitudinalZoneRow(i, "P1", f, t, 16, 20));
                if (role == BarRole.Spiral) input.Spiral.Add(new SpiralZoneRow(i, "P1", f, t, 10, 150));
                if (role == BarRole.Ring) input.Rings.Add(new RingZoneRow(i, "P1", f, t, 16, 2500));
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
            OutputKind kind = role == BarRole.Longitudinal ? OutputKind.LongitudinalBars
                : role == BarRole.Spiral ? OutputKind.SpiralBars : OutputKind.RingBars;
            Expect.Blocks(issue, (kind, "P1"));
            Expect.Only(schedule, PileRules.ZonesDoNotCover);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Equal(new[] { role }, p1.Blocked);
            Assert.Empty(Expect.Bars(p1, role));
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
        public void Without_spiral_zones_the_spiral_and_rings_stop_and_the_longitudinal_bars_are_cut()
        {
            var input = new Input();
            input.Spiral.Clear();

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.NoZones);
            Assert.Equal("spiral", issue.Data["role"]);
            Expect.Blocks(issue, (OutputKind.SpiralBars, "P1"), (OutputKind.RingBars, "P1"));
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Null(p1.LongitudinalCircle);
            Assert.Equal(new[] { BarRole.Longitudinal }, p1.Bars.Select(b => b.Role).Distinct());
        }

        [Fact]
        public void Without_ring_zones_a_cage_has_no_rings_and_no_issue()
        {
            var input = new Input();
            input.Rings.Clear();

            PileSchedule schedule = input.Build();

            Assert.True(schedule.IsComplete);
            Assert.Empty(schedule.Issues);
            Assert.Empty(Expect.Bars(Expect.Type(schedule, "P1"), BarRole.Ring));
        }

        [Theory]
        [InlineData(double.NaN, 75.0, PileTables.Diameter)]
        [InlineData(1000.0, double.NaN, PileTables.Cover)]
        public void The_zone_checks_are_made_when_only_the_diameter_or_the_cover_is_impossible(double diameter, double cover,
                                                                                            string column)
        {
            // None of Z-01, Z-02 or L-02 reads the pile's diameter or cover (owner ruling R4: an Error stops only what it feeds).
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "P1", diameter, cover, 12000);
            input.Longitudinal.Clear();
            input.Longitudinal.Add(new LongitudinalZoneRow(0, "P1", 0, 6000, 16, 25));
            input.Longitudinal.Add(new LongitudinalZoneRow(1, "P1", 6500, 12000, 16, 20));
            input.Spiral.Clear();

            PileSchedule schedule = input.Build();

            Assert.Equal(column, Expect.Single(schedule, PileRules.ValueImpossible).Data["field"]);
            Assert.Equal("uncovered", Expect.Single(schedule, PileRules.ZonesDoNotCover).Data["problem"]);
            Assert.Equal("spiral", Expect.Single(schedule, PileRules.NoZones).Data["role"]);
            Expect.Single(schedule, PileRules.BarSizeChanges);
            Expect.Only(schedule, PileRules.ValueImpossible, PileRules.ZonesDoNotCover, PileRules.NoZones, PileRules.BarSizeChanges);
            Assert.Empty(Expect.Type(schedule, "P1").Bars);
        }

        [Fact]
        public void With_the_cage_length_impossible_the_zones_are_checked_for_gaps_and_overlaps_alone()
        {
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "P1", 1000, 75, -5);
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

        // ---- L-01, L-02 ---------------------------------------------------------------------------------------

        [Fact]
        public void A_count_that_rises_going_down_stops_the_longitudinal_bars()
        {
            var input = new Input();
            input.Longitudinal.Clear();
            input.Longitudinal.Add(new LongitudinalZoneRow(0, "P1", 0, 6000, 12, 20));
            input.Longitudinal.Add(new LongitudinalZoneRow(1, "P1", 6000, 12000, 16, 20));

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.CountRises);
            Assert.Equal(6000.0, Number(issue, "at"));
            Assert.Equal("12", issue.Data["countAbove"]);
            Assert.Equal("16", issue.Data["countBelow"]);
            Expect.Blocks(issue, (OutputKind.LongitudinalBars, "P1"));
            Expect.Only(schedule, PileRules.CountRises);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Equal(new[] { BarRole.Longitudinal }, p1.Blocked);
            Assert.Empty(Expect.Bars(p1, BarRole.Longitudinal));
            Assert.NotEmpty(Expect.Bars(p1, BarRole.Ring));
        }

        [Theory]
        [InlineData("beyond", 12000.0, 0.0, 13000.0, 20.0, PileRules.ZonesDoNotCover)]
        [InlineData("short", 12000.0, 0.0, 11000.0, 20.0, PileRules.ZonesDoNotCover)]
        [InlineData("top", 12000.0, 500.0, 12000.0, 20.0, PileRules.ZonesDoNotCover)]
        [InlineData("bar", 12000.0, 0.0, 12000.0, 100.0, PileRules.ValueImpossible)]
        [InlineData("cage", double.NaN, 0.0, 12000.0, 20.0, PileRules.ValueImpossible)]
        public void A_count_that_rises_is_found_beside_another_error_when_the_zones_meet(string name, double cage, double top,
                                                                                          double bottom, double bar, string other)
        {
            // L-01 reads the counts of zones that meet; the cage, where the zones end against it, and their bars play no
            // part (owner ruling R4: an Error stops only what it feeds).
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "P1", 1000, 75, cage);
            input.Longitudinal.Clear();
            input.Longitudinal.Add(new LongitudinalZoneRow(0, "P1", top, 6000, 12, 20));
            input.Longitudinal.Add(new LongitudinalZoneRow(1, "P1", 6000, bottom, 16, bar));

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.CountRises);
            Assert.True(6000.0 == Number(issue, "at"), name);
            Expect.Single(schedule, other);
            Expect.Only(schedule, PileRules.CountRises, other);
            Assert.Empty(Expect.Bars(Expect.Type(schedule, "P1"), BarRole.Longitudinal));
        }

        [Theory]
        [InlineData("gap", 6500.0, 12000.0, 16.0)]
        [InlineData("overlap", 5500.0, 12000.0, 16.0)]
        [InlineData("count", 6000.0, 12000.0, double.NaN)]
        [InlineData("end", 6000.0, double.NaN, 16.0)]
        public void A_count_is_not_compared_across_a_gap_or_with_a_value_refused(string name, double from, double to,
                                                                                double count)
        {
            var input = new Input();
            input.Longitudinal.Clear();
            input.Longitudinal.Add(new LongitudinalZoneRow(0, "P1", 0, 6000, 12, 20));
            input.Longitudinal.Add(new LongitudinalZoneRow(1, "P1", from, to, count, 20));

            PileSchedule schedule = input.Build();

            Assert.True(schedule.Issues.All(i => i.RuleId != PileRules.CountRises), name + ": " + Expect.Describe(schedule));
        }

        [Fact]
        public void A_bar_size_that_changes_between_zones_stops_the_longitudinal_bars_and_rings()
        {
            var input = new Input();
            input.Longitudinal.Clear();
            input.Longitudinal.Add(new LongitudinalZoneRow(0, "P1", 0, 6000, 16, 25));
            input.Longitudinal.Add(new LongitudinalZoneRow(1, "P1", 6000, 12000, 16, 20));

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.BarSizeChanges);
            Assert.Equal(2, issue.Cells.Count);
            Expect.Blocks(issue, (OutputKind.LongitudinalBars, "P1"), (OutputKind.RingBars, "P1"));
            Expect.Only(schedule, PileRules.BarSizeChanges);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Null(p1.LongitudinalCircle);
            Assert.Equal(new[] { BarRole.Spiral }, p1.Bars.Select(b => b.Role).Distinct());
        }

        // ---- F-01, K-01, K-02 ---------------------------------------------------------------------------------

        [Fact]
        public void A_cage_with_no_room_inside_the_pile_stops_every_bar()
        {
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "P1", 200, 75, 12000);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.NoRoom);
            Assert.Equal("cage", issue.Data["part"]);
            Assert.Equal(-10.0, Number(issue, "room"), 9);
            Expect.Blocks(issue, (OutputKind.LongitudinalBars, "P1"), (OutputKind.SpiralBars, "P1"), (OutputKind.RingBars, "P1"));
            Assert.Empty(Expect.Type(schedule, "P1").Bars);
            Assert.Null(Expect.Type(schedule, "P1").LongitudinalCircle);
        }

        [Fact]
        public void A_ring_with_no_room_inside_the_longitudinal_bars_stops_the_rings()
        {
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "P1", 260, 75, 12000);
            input.Rings[0] = new RingZoneRow(0, "P1", 0, 12000, 60, 2500);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.NoRoom);
            Assert.Equal("ring", issue.Data["part"]);
            Expect.Cell(issue.Cells.Single(), PileTables.Rings, 0, PileTables.Bar);
            Expect.Blocks(issue, (OutputKind.RingBars, "P1"));
            Expect.Only(schedule, PileRules.NoRoom, PileRules.ClearSpacing);
            Assert.NotEmpty(Expect.Bars(Expect.Type(schedule, "P1"), BarRole.Spiral));
        }

        [Fact]
        public void A_longitudinal_lap_of_half_a_stock_bar_stops_the_longitudinal_bars()
        {
            var input = new Input { Settings = Input.With(lapLong: 200) };
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 32);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.LapTooLong);
            Assert.Equal("longitudinal", issue.Data["role"]);
            Assert.Equal(6400.0, Number(issue, "lap"));
            Assert.Equal(12000.0, Number(issue, "stock"));
            Expect.Cell(issue.Cells[0], PileTables.Settings, 0, PileTables.LapLongitudinal);
            Expect.Blocks(issue, (OutputKind.LongitudinalBars, "P1"));
            Expect.Only(schedule, PileRules.LapTooLong);
        }

        [Theory]
        [InlineData(150.0, true)]     // 150 x T40 = 6000: half a stock bar
        [InlineData(149.9, false)]    // 5996
        public void A_lap_of_exactly_half_a_stock_bar_is_too_long(double lapLong, bool tooLong)
        {
            var input = new Input { Settings = Input.With(lapLong: lapLong) };
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 40);

            PileSchedule schedule = input.Build();

            Assert.Equal(tooLong ? 1 : 0, schedule.Issues.Count(i => i.RuleId == PileRules.LapTooLong));
            Assert.Equal(tooLong, Expect.Type(schedule, "P1").IsBlocked(BarRole.Longitudinal));
        }

        [Fact]
        public void A_spiral_lap_of_half_a_stock_bar_stops_the_spiral_and_keeps_the_rings()
        {
            var input = new Input { Settings = Input.With(lapSpiral: 200) };
            input.Spiral[0] = new SpiralZoneRow(0, "P1", 0, 12000, 32, 150);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.LapTooLong);
            Assert.Equal("spiral", issue.Data["role"]);
            Expect.Cell(issue.Cells[0], PileTables.Settings, 0, PileTables.LapSpiral);
            Expect.Blocks(issue, (OutputKind.SpiralBars, "P1"));
            Assert.NotEmpty(Expect.Bars(Expect.Type(schedule, "P1"), BarRole.Ring));
        }

        [Fact]
        public void A_ring_longer_than_a_stock_bar_stops_the_rings()
        {
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "P1", 4000, 75, 12000);
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 32);
            input.Rings[0] = new RingZoneRow(0, "P1", 0, 12000, 32, 2500);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.RingLongerThanStock);
            Assert.Equal("13011", issue.Data["length"]);
            Expect.Blocks(issue, (OutputKind.RingBars, "P1"));
            Expect.Only(schedule, PileRules.RingLongerThanStock);
            Assert.Empty(Expect.Bars(Expect.Type(schedule, "P1"), BarRole.Ring));
        }

        [Fact]
        public void A_ring_longer_than_a_stock_bar_is_found_beside_another_error_on_the_rings()
        {
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "P1", 4000, 75, 12000);
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 32);
            input.Rings[0] = new RingZoneRow(0, "P1", 0, 11000, 32, 2500);

            PileSchedule schedule = input.Build();

            Assert.Equal("13011", Expect.Single(schedule, PileRules.RingLongerThanStock).Data["length"]);
            Assert.Equal("uncovered", Expect.Single(schedule, PileRules.ZonesDoNotCover).Data["problem"]);
            Expect.Only(schedule, PileRules.RingLongerThanStock, PileRules.ZonesDoNotCover);
        }

        // ---- S-01 ---------------------------------------------------------------------------------------------

        [Fact]
        public void The_spacing_warning_starts_just_under_the_minimum()
        {
            double clear = 810 * Math.Sin(Math.PI / 16) - 20;

            var at = new Input { Settings = Input.With(minimum: clear) }.Build();
            var under = new Input { Settings = Input.With(minimum: clear + 0.01) }.Build();

            Assert.Empty(at.Issues);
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
            PileSchedule schedule = new Input { Settings = Input.With(minimum: 150) }.Build();

            Assert.Equal(IssueSeverity.Warning, Expect.Single(schedule, PileRules.ClearSpacing).Severity);
            Assert.True(schedule.IsComplete);
        }

        public static IEnumerable<object[]> ErrorsBesideTheSpacing()
        {
            // name, settings, zones (from, to, count), the Error, the spacing warnings: 16T20 has 138 mm clear, under 150.
            yield return new object[] { "gap", Input.With(minimum: 150), new[] { 0.0, 6000, 16, 6500, 12000, 16 },
                                        PileRules.ZonesDoNotCover, 2 };
            yield return new object[] { "lap", Input.With(stock: 8000, lapLong: 200, minimum: 150), new[] { 0.0, 12000, 16 },
                                        PileRules.LapTooLong, 1 };
            yield return new object[] { "rise", Input.With(minimum: 150), new[] { 0.0, 6000, 12, 6000, 12000, 16 },
                                        PileRules.CountRises, 1 };
            yield return new object[] { "stock", Input.With(stock: double.NaN, minimum: 150), new[] { 0.0, 12000, 16 },
                                        PileRules.ValueImpossible, 1 };
            yield return new object[] { "count", Input.With(minimum: 150), new[] { 0.0, 6000, 16, 6000, 12000, 16.5 },
                                        PileRules.ValueImpossible, 1 };
        }

        [Theory]
        [MemberData(nameof(ErrorsBesideTheSpacing))]
        public void The_spacing_is_checked_beside_an_error_that_stops_the_longitudinal_bars(string name, PileSettings settings,
            double[] zones, string error, int warnings)
        {
            // S-01 reads the circle, the minimum and each zone's count; a zone with a refused value is left out (R4).
            var input = new Input { Settings = settings };
            input.Longitudinal.Clear();
            for (int i = 0; i < zones.Length / 3; i++)
                input.Longitudinal.Add(new LongitudinalZoneRow(i, "P1", zones[3 * i], zones[3 * i + 1], zones[3 * i + 2], 20));

            PileSchedule schedule = input.Build();

            Assert.True(schedule.Issues.Any(i => i.RuleId == error), name + ": " + Expect.Describe(schedule));
            Assert.True(Expect.Type(schedule, "P1").IsBlocked(BarRole.Longitudinal), name);
            Assert.True(warnings == schedule.Issues.Count(i => i.RuleId == PileRules.ClearSpacing), name + ": " + Expect.Describe(schedule));
        }

        [Fact]
        public void The_spacing_is_not_checked_when_the_cage_does_not_fit()
        {
            // 210 - 2 x 75 - 2 x 10 - 2 x 20 = 0: F-01, and no circle for the bars to be spaced on.
            var input = new Input { Settings = Input.With(minimum: 150) };
            input.Types[0] = new PileTypeRow(0, "P1", 210, 75, 12000);

            PileSchedule schedule = input.Build();

            Assert.Equal("cage", Expect.Single(schedule, PileRules.NoRoom).Data["part"]);
            Expect.Only(schedule, PileRules.NoRoom);
            Assert.Null(Expect.Type(schedule, "P1").LongitudinalCircle);
        }

        [Fact]
        public void One_bar_has_no_neighbour_to_space_from()
        {
            var input = new Input { Settings = Input.With(minimum: 1000) };
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, 1, 20);

            Assert.Empty(input.Build().Issues);
        }

        // ---- P-01, P-02, P-03 ---------------------------------------------------------------------------------

        [Fact]
        public void Piles_that_share_a_mark_are_all_counted_with_a_warning()
        {
            var input = new Input();
            input.Piles[1] = new PileRow(1, " a1", "P1", null, null, null, null);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.PileMarkRepeated);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Assert.Equal("2", issue.Data["count"]);
            Assert.Equal(2, issue.Cells.Count);
            Assert.Equal(2, Expect.Type(schedule, "P1").Piles);
            Assert.All(schedule.Piles, p => Assert.True(p.IsCounted));
        }

        [Fact]
        public void A_pile_without_a_mark_is_counted_with_a_warning()
        {
            var input = new Input();
            input.Piles[1] = new PileRow(1, "", "P1", null, null, null, null);

            PileSchedule schedule = input.Build();

            Assert.Equal(IssueSeverity.Warning, Expect.Single(schedule, PileRules.PileWithoutMark).Severity);
            Assert.Equal(2, Expect.Type(schedule, "P1").Piles);
            Assert.True(schedule.Piles[1].IsCounted);
        }

        [Fact]
        public void A_type_without_piles_lists_one_piles_bars_with_totals_of_zero()
        {
            var input = new Input();
            input.Piles.Clear();

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.TypeWithoutPiles);
            Assert.Equal(IssueSeverity.Info, issue.Severity);
            Assert.True(schedule.IsComplete);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.All(p1.Bars, b => Assert.Equal(0L, b.Total));
            Assert.True(p1.KgPerPile > 0);
            Assert.Equal(0.0, p1.KgTotal);
        }

        // ---- Cutting, counting and marking --------------------------------------------------------------------

        [Fact]
        public void A_ring_on_a_zone_boundary_is_counted_once()
        {
            var input = new Input();
            input.Rings.Clear();
            input.Rings.Add(new RingZoneRow(0, "P1", 0, 6000, 16, 2000));       // 0, 2000, 4000, 6000
            input.Rings.Add(new RingZoneRow(1, "P1", 6000, 7000, 16, 2000));    // 6000, already counted
            input.Rings.Add(new RingZoneRow(2, "P1", 7000, 12000, 16, 2500));   // 7000, 9500, 12000

            PileSchedule schedule = input.Build();

            Assert.Empty(schedule.Issues);
            var rings = Expect.Bars(Expect.Type(schedule, "P1"), BarRole.Ring).ToList();
            Assert.Equal(new[] { 4, 3 }, rings.Select(r => r.PerPile));
            Assert.Equal(new[] { 0.0, 7000.0 }, rings.Select(r => r.From));
            Assert.All(rings, r => Assert.Null(r.ShapeCode));
        }

        [Theory]
        [InlineData(9999.999997, new[] { 2, 1 })]     // the ring at 10000 is 3e-6 mm past the zone: not in it
        [InlineData(9999.9999995, new[] { 3 })]       // 5e-7 mm: within the tolerance, so it is in it, and counted once
        public void A_ring_is_in_its_zone_to_the_same_tolerance_as_every_position(double end, int[] perPile)
        {
            var input = new Input();
            input.Rings.Clear();
            input.Rings.Add(new RingZoneRow(0, "P1", 0, end, 16, 5000));
            input.Rings.Add(new RingZoneRow(1, "P1", end, 12000, 16, 2500));

            PileSchedule schedule = input.Build();

            Assert.Empty(schedule.Issues);
            Assert.Equal(perPile, Expect.Bars(Expect.Type(schedule, "P1"), BarRole.Ring).Select(r => r.PerPile));
        }

        [Fact]
        public void A_bar_that_stops_less_than_a_lap_above_the_bottom_runs_to_the_bottom_and_no_further()
        {
            // The 8 bars that stop at 11500 would run a lap (40 x 20 = 800) further, past the cage: they stop at the bottom
            // and join the 8 full-length bars in one bar line.
            var input = new Input();
            input.Longitudinal.Clear();
            input.Longitudinal.Add(new LongitudinalZoneRow(0, "P1", 0, 11500, 16, 20));
            input.Longitudinal.Add(new LongitudinalZoneRow(1, "P1", 11500, 12000, 8, 20));

            PileSchedule schedule = input.Build();

            Assert.Empty(schedule.Issues);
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

            Assert.Empty(schedule.Issues);
            Assert.Equal(798.0, Expect.Type(schedule, "P1").LongitudinalCircle.Value, 9);   // 1000 - 2 x 75 - 2 x 16 - 20
        }

        [Fact]
        public void Marks_run_past_nine_in_mark_order()
        {
            var input = new Input();
            input.Spiral.Clear();
            for (int i = 0; i < 5; i++)
                input.Spiral.Add(new SpiralZoneRow(i, "P1", 2400 * i, 2400 * (i + 1), 10, 100));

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
            Assert.Equal(12.0 * 400.0 / 162.0, straight.KgEach, 12);
            Assert.Equal(straight.KgEach * 32, straight.KgTotal, 9);

            ScheduleBar helix = p1.Bars[1];
            Assert.Equal("77", helix.ShapeCode);
            Assert.Equal(850.0, helix.A);
            Assert.Equal(150.0, helix.B);
            Assert.Equal(12000 / BarCutting.HelixTurn(840, 150), helix.C.Value, 12);

            ScheduleBar ring = p1.Bars[3];
            Assert.Equal(BarShape.Ring, ring.Shape);
            Assert.Equal(BarCutting.RoundUp(Math.PI * 774 + 40 * 16), ring.Length);
            Assert.Equal(5, ring.PerPile);
            Assert.Equal(p1.Bars.Sum(b => b.KgEach * b.PerPile), p1.KgPerPile, 9);
        }

        // ---- Input ----------------------------------------------------------------------------------------------

        [Fact]
        public void A_missing_settings_object_or_a_null_row_is_a_programming_error()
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
            Assert.Empty(schedule.Issues);
            Assert.Equal(0.0, schedule.KgTotal);
        }
    }
}
