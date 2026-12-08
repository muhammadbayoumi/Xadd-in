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

        [Fact]
        public void An_impossible_ring_lap_stops_the_rings_alone()
        {
            var input = new Input { Settings = Input.With(lapRing: -1) };

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.ValueImpossible);
            Expect.Blocks(issue, (OutputKind.RingBars, null));
            Expect.Only(schedule, PileRules.ValueImpossible);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Empty(Expect.Bars(p1, BarRole.Ring));
            Assert.NotEmpty(Expect.Bars(p1, BarRole.Longitudinal));
            Assert.NotEmpty(Expect.Bars(p1, BarRole.Spiral));
        }

        [Fact]
        public void An_impossible_minimum_spacing_blocks_nothing_and_skips_the_spacing_check()
        {
            var input = new Input { Settings = Input.With(minimum: -1) };
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, 40, 20);   // dense: 43.6 mm clear

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.ValueImpossible);
            Assert.Empty(issue.Blocks);
            Assert.DoesNotContain(schedule.Issues, i => i.RuleId == PileRules.ClearSpacing);
            Assert.Equal(4, Expect.Type(schedule, "P1").Bars.Count);
        }

        [Theory]
        [InlineData(0.0, 75.0, 12000.0, "Diameter")]
        [InlineData(1000.0, -5.0, 12000.0, "Cover")]
        [InlineData(1000.0, 75.0, 250000.0, "CageLength")]
        public void An_impossible_pile_type_value_stops_the_type(double diameter, double cover, double cage, string field)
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
            Assert.Null(p1.LongitudinalCircle);
            Expect.Only(schedule, PileRules.ValueImpossible);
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
            Expect.Blocks(pile, (OutputKind.Pile, "A1"));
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
            Expect.Blocks(issue, (OutputKind.Pile, "B1"));
            Assert.Equal(2, Expect.Type(schedule, "P1").Piles);
            Assert.Equal(3, schedule.Piles.Count);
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
            Assert.NotEmpty(Expect.Bars(Expect.Type(schedule, "P1"), BarRole.Ring));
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
            Expect.Blocks(issue, (OutputKind.LongitudinalBars, "P1"));
            Expect.Only(schedule, PileRules.LapTooLong);
        }

        [Fact]
        public void A_spiral_lap_of_half_a_stock_bar_stops_the_spiral_and_keeps_the_rings()
        {
            var input = new Input { Settings = Input.With(lapSpiral: 200) };
            input.Spiral[0] = new SpiralZoneRow(0, "P1", 0, 12000, 32, 150);

            PileSchedule schedule = input.Build();

            Issue issue = Expect.Single(schedule, PileRules.LapTooLong);
            Assert.Equal("spiral", issue.Data["role"]);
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
        }

        [Fact]
        public void A_pile_without_a_mark_is_counted_with_a_warning()
        {
            var input = new Input();
            input.Piles[1] = new PileRow(1, "", "P1", null, null, null, null);

            PileSchedule schedule = input.Build();

            Assert.Equal(IssueSeverity.Warning, Expect.Single(schedule, PileRules.PileWithoutMark).Severity);
            Assert.Equal(2, Expect.Type(schedule, "P1").Piles);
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
