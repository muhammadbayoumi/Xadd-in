using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.rebarx.core;
using RebarX.Core.Tests.Support;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>
    /// The results the core gives each zone row of a pile type, <see cref="PileTypeSchedule.Zones"/> (#1422, #1378 part 1):
    /// a longitudinal zone's clear spacing, a spiral zone's turns and spiral length, and the marks of the bars each spiral and
    /// ring zone made (#1532). Every expected value is worked out by
    /// hand beside it, on <see cref="Input"/>'s P1: a 1000 mm pile, cover 75, T10 spiral, so the spiral's inside diameter is
    /// 1000 − 2 × 75 − 2 × 10 = 830 mm and the helix's centre-line diameter 830 + 10 = 840 mm.
    /// </summary>
    public class CageZoneTests
    {
        // ---- Bar circle and steel area (#2658) ----------------------------------------------------------------------

        [Theory]
        [InlineData(16, 20, 1, 810, 5026.548)]
        [InlineData(16, 20, 2, 810, 5026.548)] // Eight pairs still contain sixteen bars.
        [InlineData(12, 25, 1, 805, 5890.486)]
        [InlineData(1, 20, 1, 810, 314.159)]
        public void A_longitudinal_zone_gives_the_bar_circle_and_area_of_all_its_bars(
            int count, int bar, int bundle, double circle, double area)
        {
            var input = new Input();
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, count, bar, bundle);

            CageZone zone = Zone(input.Build(), PileTables.Longitudinal, 0);

            Assert.Equal(circle, zone.BarCircle.Value);
            Assert.Equal(area, zone.SteelArea.Value, 3);
        }

        [Fact]
        public void Steel_area_counts_the_bars_that_continue_through_a_short_zone()
        {
            // Eight bars entered in the middle, but all sixteen T20 continue through its 500 mm.
            var input = new Input().WithLongitudinal(0, 6000, 16, 20, 6000, 6500, 8, 20, 6500, 12000, 16, 20);

            Assert.Equal(5026.548, Zone(input.Build(), PileTables.Longitudinal, 1).SteelArea.Value, 3);
        }

        [Fact]
        public void Each_zones_bar_circle_is_for_its_own_bar_size()
        {
            PileSchedule schedule = new Input().WithLongitudinal(0, 6000, 16, 25, 6000, 12000, 16, 20).Build();

            Assert.Equal(805, Zone(schedule, PileTables.Longitudinal, 0).BarCircle.Value);
            Assert.Equal(810, Zone(schedule, PileTables.Longitudinal, 1).BarCircle.Value);
        }

        [Fact]
        public void A_cage_without_room_has_no_bar_circle_or_steel_area()
        {
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "P1", 1000, 500, 12000, 2);

            PileSchedule schedule = input.Build();

            Expect.Single(schedule, PileRules.NoRoom);
            Assert.True(Expect.Type(schedule, "P1").IsBlocked(BarRole.Longitudinal));
            Assert.Null(Zone(schedule, PileTables.Longitudinal, 0).BarCircle);
            Assert.Null(Zone(schedule, PileTables.Longitudinal, 0).SteelArea);
        }

        [Fact]
        public void Spiral_and_ring_zones_have_no_bar_circle_or_steel_area()
        {
            PileSchedule schedule = new Input().Build();

            foreach (string table in new[] { PileTables.Spiral, PileTables.Rings })
            {
                Assert.Null(Zone(schedule, table, 0).BarCircle);
                Assert.Null(Zone(schedule, table, 0).SteelArea);
            }
        }

        // ---- Clear spacing ------------------------------------------------------------------------------------------

        [Theory]
        // 2T20, the fewest bars that have a clear spacing, on the circle 830 − 20 = 810 mm: 810 × sin(π/2) − 20 =
        // 810 × 1 − 20 = 790 mm (#1430 gate, tests SHOULD-1).
        [InlineData(2, 790.0)]
        // 4T20: 810 × sin(π/4) − 20 = 810 × 0.70710678… − 20 = 552.75649… mm.
        [InlineData(4, 552.75649276110)]
        // 16T20: 810 × sin(π/16) − 20 = 810 × 0.19509032… − 20 = 138.02316… mm.
        [InlineData(16, 138.02316083306)]
        // 20T20: 810 × sin(π/20) − 20 = 810 × 0.15643447… − 20 = 106.71192… mm, above the minimum of 100.
        [InlineData(20, 106.71191668259)]
        public void A_longitudinal_zone_carries_the_clear_spacing_of_its_bars(int count, double clear)
        {
            var input = new Input();
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, count, 20);

            PileSchedule schedule = input.Build();

            Expect.Only(schedule);
            CageZone zone = Zone(schedule, PileTables.Longitudinal, 0);
            Assert.Equal(clear, zone.ClearSpacing.Value, 8);
            Assert.Null(zone.Turns);
            Assert.Null(zone.SpiralLength);
        }

        [Fact]
        public void A_zone_of_fewer_than_2_bars_has_no_clear_spacing()
        {
            // One bar has no neighbour: there is no spacing to give, and S-01 has none to check.
            var input = new Input().WithLongitudinal(0, 12000, 1, 20);

            PileSchedule schedule = input.Build();

            Expect.Only(schedule);
            CageZone zone = Zone(schedule, PileTables.Longitudinal, 0);
            Assert.Null(zone.ClearSpacing);
            Assert.NotNull(Zone(schedule, PileTables.Spiral, 0).Turns);     // the other bar types still have theirs
        }

        // ---- Turns and spiral length --------------------------------------------------------------------------------

        [Theory]
        // One zone, 0 to 12000 at 150, is both the top and the bottom. Its first turn is 75 below the head (#1561):
        // 11925 / 150 = 79.5 turns, + 1.5 + 1.5 = 82.5.
        [InlineData(SpiralEndTurns.OneAndAHalf, 82.5)]
        // No end turns: 11925 / 150 = 79.5 turns.
        [InlineData(SpiralEndTurns.None, 79.5)]
        public void A_single_spiral_zone_takes_both_end_turns_as_settings_say(SpiralEndTurns endTurns, double turns)
        {
            PileSchedule schedule = new Input { Preferences = Input.With(endTurns: endTurns) }.Build();

            Expect.Only(schedule);
            Assert.Equal(turns, Zone(schedule, PileTables.Spiral, 0).Turns.Value, 10);
        }

        [Theory]
        // Top 0–2000 at 100, its first turn at 75: 1925 / 100 = 19.25, + 1.5 = 20.75. Middle 2000–9000 at 200: 7000 / 200 = 35, a change of pitch
        // takes none. Bottom 9000–12000 at 120: 3000 / 120 = 25, + 1.5 = 26.5. The middle and the bottom each start one lap above
        // the zone before, 60 × 10 = 600 mm along the bar (#1214): 600 / 2646.50578 = 0.22671 and 600 / 2641.66479 = 0.22713 turn.
        [InlineData(SpiralEndTurns.OneAndAHalf, 20.75, 35.0, 26.5)]
        // No end turns: 19.25, 35 and 25.
        [InlineData(SpiralEndTurns.None, 19.25, 35.0, 25.0)]
        public void The_top_and_bottom_spiral_zones_take_the_end_turns_and_a_change_of_pitch_takes_none(
            SpiralEndTurns endTurns, double top, double middle, double bottom)
        {
            var input = ThreeSpiralZones(endTurns);

            PileSchedule schedule = input.Build();

            Expect.Only(schedule);
            Assert.Equal(top, Zone(schedule, PileTables.Spiral, 1).Turns.Value, 10);
            Assert.Equal(middle + 0.2267140331, Zone(schedule, PileTables.Spiral, 2).Turns.Value, 9);
            Assert.Equal(bottom + 0.2271294989, Zone(schedule, PileTables.Spiral, 0).Turns.Value, 9);
        }

        [Fact]
        public void A_spiral_zone_s_length_is_its_turns_times_the_helix_s_turn()
        {
            // One turn of the helix on the 840 mm centre line: √((π × 840)² + pitch²).
            //   at 100: √(2638.93783² + 100²) = 2640.83185 mm;  at 200: √(2638.93783² + 200²) = 2646.50578 mm;
            //   at 120: √(2638.93783² + 120²) = 2641.66479 mm.
            // Top: 20.75 × 2640.83185 = 54,797.261 mm. Middle: 35 × 2646.50578 = 92,627.702 mm, and its lap with the top, 600
            // (#1214). Bottom: 26.5 × 2641.66479 = 70,004.117 mm, and its lap with the middle, 600.
            PileSchedule schedule = ThreeSpiralZones(SpiralEndTurns.OneAndAHalf).Build();

            Expect.Only(schedule);
            Assert.Equal(54797.260909, Zone(schedule, PileTables.Spiral, 1).SpiralLength.Value, 5);
            Assert.Equal(93227.702444, Zone(schedule, PileTables.Spiral, 2).SpiralLength.Value, 5);
            Assert.Equal(70604.116948, Zone(schedule, PileTables.Spiral, 0).SpiralLength.Value, 5);
            Assert.Null(Zone(schedule, PileTables.Spiral, 0).ClearSpacing);
        }

        [Fact]
        public void A_single_spiral_zone_s_length_counts_both_end_turns()
        {
            // 82.5 turns × √((π × 840)² + 150²) = 82.5 × 2643.19747 = 218,063.791 mm.
            PileSchedule schedule = new Input().Build();

            Assert.Equal(218063.7912749, Zone(schedule, PileTables.Spiral, 0).SpiralLength.Value, 5);
        }

        // ---- End turns and the pieces' lap (#1841) ----------------------------------------------------------------------

        [Fact]
        public void The_extra_turns_touch_each_other_at_the_spiral_s_two_ends()
        {
            // T10: 1.5 turns are 15 mm deep. The first turn is 75 below the head (#1561), and the cage ends at 12000.
            CageZone zone = Zone(new Input().Build(), PileTables.Spiral, 0);

            Assert.Equal((1.5, 75.0, 90.0), Of(zone.TopTurns));
            Assert.Equal((1.5, 11985.0, 12000.0), Of(zone.ToeTurns));
        }

        [Fact]
        public void No_end_turns_in_Settings_leaves_a_zone_without_them()
        {
            CageZone zone = Zone(new Input { Preferences = Input.With(endTurns: SpiralEndTurns.None) }.Build(), PileTables.Spiral, 0);

            Assert.Null(zone.TopTurns);
            Assert.Null(zone.ToeTurns);
            Assert.NotNull(zone.SpiralLap);
        }

        [Theory]
        [InlineData(2)]
        [InlineData(3)]
        public void The_top_zone_has_the_top_s_turns_the_last_the_toe_s_and_one_between_neither(int zones)
        {
            var input = new Input();
            input.Spiral.Clear();
            for (int i = 0; i < zones; i++) input.Spiral.Add(new SpiralZoneRow(i, "P1", 12000.0 * i / zones, 12000.0 * (i + 1) / zones, 10, 150));

            PileSchedule schedule = input.Build();

            for (int i = 0; i < zones; i++)
            {
                CageZone zone = Zone(schedule, PileTables.Spiral, i);
                Assert.Equal(i == 0, zone.TopTurns != null);
                Assert.Equal(i == zones - 1, zone.ToeTurns != null);
            }
        }

        [Fact]
        public void A_first_zone_too_short_for_a_turn_gives_the_top_s_turns_to_the_next()
        {
            // The first zone ends at 60, above the first turn's 75.
            var input = new Input();
            input.Spiral.Clear();
            input.Spiral.Add(new SpiralZoneRow(0, "P1", 0, 60, 10, 50));
            input.Spiral.Add(new SpiralZoneRow(1, "P1", 60, 12000, 10, 150));

            PileSchedule schedule = input.Build();

            CageZone shortZone = Zone(schedule, PileTables.Spiral, 0);
            Assert.Null(shortZone.TopTurns);
            Assert.Null(shortZone.ToeTurns);
            Assert.Null(shortZone.SpiralLap);
            Assert.Equal((1.5, 75.0, 90.0), Of(Zone(schedule, PileTables.Spiral, 1).TopTurns));
        }

        [Fact]
        public void The_extra_turns_stay_inside_a_zone_shorter_than_they_are_deep()
        {
            // From the first turn at 75 to the zone's end at 80: 5 mm for turns 15 deep.
            var input = new Input();
            input.Spiral.Clear();
            input.Spiral.Add(new SpiralZoneRow(0, "P1", 0, 80, 10, 50));
            input.Spiral.Add(new SpiralZoneRow(1, "P1", 80, 12000, 10, 150));

            Assert.Equal((1.5, 75.0, 80.0), Of(Zone(input.Build(), PileTables.Spiral, 0).TopTurns));
        }

        [Theory]
        // A typed lap of 60 diameters of T10.
        [InlineData(60, 600)]
        // A blank one is the code's, as the bars are cut with it.
        [InlineData(double.NaN, double.NaN)]
        public void A_zone_of_several_pieces_gives_the_lap_they_are_joined_with(double typed, double lap)
        {
            PilePreferences preferences = Input.With(lapSpiral: typed);
            CageZone zone = Zone(new Input { Preferences = preferences }.Build(), PileTables.Spiral, 0);

            double expected = double.IsNaN(lap) ? preferences.LapLength(BarRole.Spiral, 10) : lap;
            Assert.Equal(expected, zone.SpiralLap.Value, 9);
            Assert.Equal(expected / 10, zone.SpiralLapInBars.Value, 9);
        }

        [Fact]
        public void A_typed_lap_no_bar_can_be_cut_with_gives_the_blank_s()
        {
            // 1,300 diameters of T10 are 13,000 mm, longer than the stock bar: the bars are cut with the blank's lap (K-01).
            CageZone zone = Zone(new Input { Preferences = Input.With(lapSpiral: 1300) }.Build(), PileTables.Spiral, 0);

            double blank = Input.With(lapSpiral: double.NaN).LapLength(BarRole.Spiral, 10);
            Assert.Equal(blank, zone.SpiralLap.Value, 9);
            Assert.Equal(blank / 10, zone.SpiralLapInBars.Value, 9);
        }

        [Fact]
        public void The_toe_s_extra_turns_stay_inside_a_short_last_zone()
        {
            var input = new Input();
            input.Spiral.Clear();
            input.Spiral.Add(new SpiralZoneRow(0, "P1", 0, 11990, 10, 150));
            input.Spiral.Add(new SpiralZoneRow(1, "P1", 11990, 12000, 10, 150));

            Assert.Equal((1.5, 11990.0, 12000.0), Of(Zone(input.Build(), PileTables.Spiral, 1).ToeTurns));
        }

        [Fact]
        public void A_zone_made_in_one_piece_has_no_lap()
        {
            // The top 300 mm at 150: 225 / 150 + 1.5 = 3 turns of 2,643 mm, one bar under 12,000. The zone below takes several.
            var input = new Input();
            input.Spiral.Clear();
            input.Spiral.Add(new SpiralZoneRow(0, "P1", 0, 300, 10, 150));
            input.Spiral.Add(new SpiralZoneRow(1, "P1", 300, 12000, 10, 150));

            PileSchedule schedule = input.Build();

            Assert.Single(Zone(schedule, PileTables.Spiral, 0).Marks);
            Assert.Null(Zone(schedule, PileTables.Spiral, 0).SpiralLap);
            Assert.Null(Zone(schedule, PileTables.Spiral, 0).SpiralLapInBars);
            Assert.Equal(600, Zone(schedule, PileTables.Spiral, 1).SpiralLap.Value, 9);
        }

        private static (double, double, double) Of(SpiralExtraTurns turns) => (turns.Turns, turns.From, turns.To);

        // ---- What has no value --------------------------------------------------------------------------------------

        [Fact]
        public void Stopped_longitudinal_bars_have_no_clear_spacing()
        {
            // A gap from 6000 to 7000 (Z-01) stops the longitudinal bars, though their geometry is known: 16T20 would be
            // 138.02 mm apart. The spiral is not stopped and keeps its 82.5 turns.
            var input = new Input().WithLongitudinal(0, 6000, 16, 20, 7000, 12000, 16, 20);

            PileSchedule schedule = input.Build();

            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.True(p1.IsBlocked(BarRole.Longitudinal));
            Assert.Null(Zone(schedule, PileTables.Longitudinal, 0).ClearSpacing);
            Assert.Null(Zone(schedule, PileTables.Longitudinal, 1).ClearSpacing);
            Assert.Null(Zone(schedule, PileTables.Longitudinal, 0).BarCircle);
            Assert.Null(Zone(schedule, PileTables.Longitudinal, 0).SteelArea);
            Assert.False(p1.IsBlocked(BarRole.Spiral));
            Assert.Equal(82.5, Zone(schedule, PileTables.Spiral, 0).Turns.Value, 10);
        }

        [Fact]
        public void A_stopped_spiral_has_no_turns_and_no_length()
        {
            // A gap from 6000 to 7000 (Z-01) stops the spiral alone; the longitudinal zone keeps its 138.02 mm (as above).
            var input = new Input();
            input.Spiral.Clear();
            input.Spiral.Add(new SpiralZoneRow(0, "P1", 0, 6000, 10, 150));
            input.Spiral.Add(new SpiralZoneRow(1, "P1", 7000, 12000, 10, 150));

            PileSchedule schedule = input.Build();

            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.True(p1.IsBlocked(BarRole.Spiral));
            foreach (int row in new[] { 0, 1 })
            {
                Assert.Null(Zone(schedule, PileTables.Spiral, row).Turns);
                Assert.Null(Zone(schedule, PileTables.Spiral, row).SpiralLength);
                Assert.Null(Zone(schedule, PileTables.Spiral, row).Marks);         // #1532
                Assert.Null(Zone(schedule, PileTables.Spiral, row).TopTurns);      // #1841
                Assert.Null(Zone(schedule, PileTables.Spiral, row).SpiralLap);
            }
            Assert.False(p1.IsBlocked(BarRole.Longitudinal));
            Assert.Equal(138.02316083306, Zone(schedule, PileTables.Longitudinal, 0).ClearSpacing.Value, 8);
        }

        [Fact]
        public void A_ring_zone_has_no_results_of_these()
        {
            PileSchedule schedule = new Input().Build();

            CageZone ring = Zone(schedule, PileTables.Rings, 0);
            Assert.Equal((0.0, 12000.0), (ring.From, ring.To));
            Assert.Null(ring.ClearSpacing);
            Assert.Null(ring.Turns);
            Assert.Null(ring.SpiralLength);
            Assert.Null(ring.TopTurns);
            Assert.Null(ring.SpiralLap);
        }

        // ---- S-01 reads the same value ------------------------------------------------------------------------------

        [Fact]
        public void S01_warns_on_the_clear_spacing_the_zone_carries()
        {
            // 24T20: 810 × sin(π/24) − 20 = 810 × 0.13052619… − 20 = 85.72622… mm, under the minimum of 100.
            var input = new Input();
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, 24, 20);

            PileSchedule schedule = input.Build();

            Issue spacing = Expect.Single(schedule, PileRules.ClearSpacing);
            double clear = double.Parse(spacing.Data["clear"], CultureInfo.InvariantCulture);
            Assert.Equal(85.72621569824, clear, 8);
            Assert.Equal(clear, Zone(schedule, PileTables.Longitudinal, 0).ClearSpacing.Value);     // every digit
        }

        [Fact]
        public void The_clear_spacing_is_given_when_the_minimum_is_refused()
        {
            // A refused minimum (V-01) is 100, so S-01 warns of the 24T20 zone's 85.72622 mm, the spacing the zone gives.
            var input = new Input { Preferences = Input.With(minimum: -1) };
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, 24, 20);

            PileSchedule schedule = input.Build();

            Expect.Replaced(schedule, PileTables.MinClearSpacing, "-1", "100");
            Assert.Equal("100", Expect.Single(schedule, PileRules.ClearSpacing).Data["minimum"]);
            Assert.Equal(85.72621569824, Zone(schedule, PileTables.Longitudinal, 0).ClearSpacing.Value, 8);
        }

        // ---- The numbers the owner saw -----------------------------------------------------------------------------

        [Fact]
        public void The_gallery_s_P1_gives_the_numbers_of_1378_s_page()
        {
            // The gallery's sample P1, typed in (tools/gallery/TableEditorSamples.cs): a 1200 mm pile, cover 75, an 18 m cage,
            // 20T25 to 10 m then 10T25, a T12 spiral at 100 to 3 m then at 150. #1378's page showed the owner 132 and 284 mm,
            // 31.5 and 101.5 turns, 102,769 and 331,339 mm; since #1561 the first turn is 75 below the head, 0.75 turn fewer.
            // The spiral's inside diameter: 1200 − 2 × 75 − 2 × 12 = 1026 mm; the bars' circle 1026 − 25 = 1001 mm.
            //   20T25: 1001 × sin(π/20) − 25 = 1001 × 0.15643447 − 25 = 131.59090 mm.
            //   10T25: 1001 × sin(π/10) − 25 = 1001 × 0.30901699 − 25 = 284.32601 mm.
            // Turns: 2925 / 100 + 1.5 = 30.75 at the top; 15000 / 150 + 1.5 = 101.5 at the bottom.
            // One turn on the 1026 + 12 = 1038 mm centre line, π × 1038 = 3260.97317 mm around:
            //   at 100: √(3260.97317² + 100²) = 3262.50610 mm, × 30.75 = 100,322.063 mm;
            //   at 150: √(3260.97317² + 150²) = 3264.42124 mm, × 101.5 = 331,338.756 mm; and since #1214 its lap with the top
            //   zone, 60 × 12 = 720, 0.22056 turn: 332,058.756 mm.
            var input = new Input().WithLongitudinal(0, 10000, 20, 25, 10000, 18000, 10, 25);
            input.Types[0] = new PileTypeRow(0, "P1", 1200, 75, 18000, 2);
            input.Spiral.Clear();
            input.Spiral.Add(new SpiralZoneRow(0, "P1", 0, 3000, 12, 100));
            input.Spiral.Add(new SpiralZoneRow(1, "P1", 3000, 18000, 12, 150));
            input.Rings[0] = new RingZoneRow(0, "P1", 0, 18000, 20, 2000);

            PileSchedule schedule = input.Build();

            Assert.DoesNotContain(schedule.Issues, i => i.Severity == IssueSeverity.Error);
            Assert.Equal(131.59089951, Zone(schedule, PileTables.Longitudinal, 0).ClearSpacing.Value, 7);
            Assert.Equal(284.32601137, Zone(schedule, PileTables.Longitudinal, 1).ClearSpacing.Value, 7);
            Assert.Equal(30.75, Zone(schedule, PileTables.Spiral, 0).Turns.Value, 10);
            Assert.Equal(101.5 + 720 / 3264.421241, Zone(schedule, PileTables.Spiral, 1).Turns.Value, 8);
            Assert.Equal(100322.062536, Zone(schedule, PileTables.Spiral, 0).SpiralLength.Value, 5);
            Assert.Equal(332058.756049, Zone(schedule, PileTables.Spiral, 1).SpiralLength.Value, 5);
        }

        // ---- The list -----------------------------------------------------------------------------------------------

        [Fact]
        public void Each_zone_row_has_one_entry_in_the_order_of_the_zone_lists()
        {
            // Rows typed out of order are listed as the zone lists sort them: longitudinal, spiral, then rings.
            var input = new Input().WithLongitudinal(6000, 12000, 16, 20, 0, 6000, 16, 20);
            input.Rings.Clear();
            input.Rings.Add(new RingZoneRow(0, "P1", 6000, 12000, 16, 2500));
            input.Rings.Add(new RingZoneRow(1, "P1", 0, 6000, 16, 2500));

            PileSchedule schedule = ThreeSpiralZones(SpiralEndTurns.OneAndAHalf, input).Build();

            Expect.Only(schedule);
            Assert.Equal(new[]
                         {
                             (PileTables.Longitudinal, 1, 0.0, 6000.0), (PileTables.Longitudinal, 0, 6000.0, 12000.0),
                             (PileTables.Spiral, 1, 0.0, 2000.0), (PileTables.Spiral, 2, 2000.0, 9000.0),
                             (PileTables.Spiral, 0, 9000.0, 12000.0),
                             (PileTables.Rings, 1, 0.0, 6000.0), (PileTables.Rings, 0, 6000.0, 12000.0),
                         },
                         Expect.Type(schedule, "P1").Zones.Select(z => (z.Table, z.Row, z.From, z.To)));
        }

        // ---- The marks of the bars a zone made (#1532) ------------------------------------------------------------------

        [Fact]
        public void A_spiral_zone_lists_its_full_stock_bars_then_its_last_bar()
        {
            // 16T20 is P1-01. The spiral zones make their bars top down, rows 1, 2 and 0, each longer than a 12 m stock bar
            // (their lengths above: 54,797, 93,228 and 70,604 mm), so each makes its full stock bars, then its last bar:
            // P1-02 to P1-07. The rings make P1-08.
            PileSchedule schedule = ThreeSpiralZones(SpiralEndTurns.OneAndAHalf).Build();

            Expect.Only(schedule);
            Assert.Equal(new[] { "P1-02", "P1-03" }, Zone(schedule, PileTables.Spiral, 1).Marks);
            Assert.Equal(new[] { "P1-04", "P1-05" }, Zone(schedule, PileTables.Spiral, 2).Marks);
            Assert.Equal(new[] { "P1-06", "P1-07" }, Zone(schedule, PileTables.Spiral, 0).Marks);
            Assert.Equal(new[] { "P1-08" }, Zone(schedule, PileTables.Rings, 0).Marks);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            foreach (CageZone zone in p1.Zones.Where(z => z.Table == PileTables.Spiral))
            {
                BarPlacement[] bars = zone.Placements.ToArray();
                Assert.All(bars, bar => Assert.Equal((BarRole.Spiral, Math.Max(zone.From, 75), zone.To), (bar.Role, bar.From, bar.To)));
                Assert.Equal(1, bars[1].PerPile);                                   // the last bar is one bar
            }
        }

        [Fact]
        public void A_ring_zone_lists_the_rings_it_placed_and_a_ring_on_a_boundary_is_the_zone_that_placed_it()
        {
            // 16T25 to 6 m, then 16T20: the T25 bars lap 1000 down to 7 m. Rings from the top alone, T16, in three zones
            // (RuleTests' «a zone whose one ring is the zone above's»); 16T25, 16T20 and the spiral's two bars are P1-01 to P1-04.
            //   0–6000 at 1975 places 75, 2050, 4025 and 6000, all of one size: P1-05, 4 rings.
            //   6000–7000 at 2000 has one ring, at 6000, and the zone above has a ring there, so it places none.
            //   7000–12000 at 2500 places 7000, 9500 and 12000. 7000, where the T25 lap ends, is the larger bar's: P1-05, one
            //   ring from 7000 to 7000; 9500 and 12000 sit inside the T20 bars: P1-06, 2 rings.
            // P1-05 lies inside the middle zone too (6000–7000). By position it is that zone's; the bottom zone placed it.
            var input = new Input { Preferences = Input.With(rings: RingDistribution.FromTop) }
                .WithLongitudinal(0, 6000, 16, 25, 6000, 12000, 16, 20);
            input.Rings.Clear();
            input.Rings.Add(new RingZoneRow(0, "P1", 0, 6000, 16, 1975));
            input.Rings.Add(new RingZoneRow(1, "P1", 6000, 7000, 16, 2000));
            input.Rings.Add(new RingZoneRow(2, "P1", 7000, 12000, 16, 2500));

            PileSchedule schedule = input.Build();

            Expect.Only(schedule, PileRules.EmptyRingZone);     // the middle zone's (#1594)
            Assert.Equal(new[] { "P1-05" }, Zone(schedule, PileTables.Rings, 0).Marks);
            Assert.Empty(Zone(schedule, PileTables.Rings, 1).Marks);
            Assert.Equal(new[] { "P1-05", "P1-06" }, Zone(schedule, PileTables.Rings, 2).Marks);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            BarPlacement boundary = Zone(schedule, PileTables.Rings, 2).Placements.Single(b => b.Mark == "P1-05");
            Assert.Equal((BarRole.Ring, 7000.0, 7000.0, 1), (boundary.Role, boundary.From, boundary.To, boundary.PerPile));
            Assert.Equal(new[] { 4, 0, 3 }, p1.Zones.Where(z => z.Table == PileTables.Rings)
                                                 .Select(z => z.Placements.Sum(p => p.PerPile)));
        }

        [Fact]
        public void A_longitudinal_zone_has_no_marks_nor_has_a_zone_whose_bar_type_an_Error_stopped()
        {
            // A refused ring spacing stops the rings alone; the spiral zone keeps its marks, P1-02 and P1-03 after 16T20's P1-01.
            var input = new Input();
            input.Rings[0] = new RingZoneRow(0, "P1", 0, 12000, 16, double.NaN);

            PileSchedule schedule = input.Build();

            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.True(p1.IsBlocked(BarRole.Ring));
            Assert.False(p1.IsBlocked(BarRole.Spiral));
            Assert.Null(Zone(schedule, PileTables.Longitudinal, 0).Marks);
            Assert.Null(Zone(schedule, PileTables.Rings, 0).Marks);
            Assert.Equal(new[] { "P1-02", "P1-03" }, Zone(schedule, PileTables.Spiral, 0).Marks);
        }

        // ---- Helpers ------------------------------------------------------------------------------------------------

        /// <summary>
        /// P1's spiral in three zones, typed out of order: row 0 is the bottom, 9000–12000 at 120; row 1 the top, 0–2000 at
        /// 100; row 2 the middle, 2000–9000 at 200.
        /// </summary>
        private static Input ThreeSpiralZones(SpiralEndTurns endTurns, Input input = null)
        {
            input = input ?? new Input();
            input.Preferences = Input.With(endTurns: endTurns);
            input.Spiral.Clear();
            input.Spiral.Add(new SpiralZoneRow(0, "P1", 9000, 12000, 10, 120));
            input.Spiral.Add(new SpiralZoneRow(1, "P1", 0, 2000, 10, 100));
            input.Spiral.Add(new SpiralZoneRow(2, "P1", 2000, 9000, 10, 200));
            return input;
        }

        /// <summary>P1's one zone of <paramref name="table"/> at <paramref name="row"/>.</summary>
        private static CageZone Zone(PileSchedule schedule, string table, int row)
        {
            List<CageZone> found = Expect.Type(schedule, "P1").Zones.Where(z => z.Table == table && z.Row == row).ToList();
            Assert.True(found.Count == 1, "P1 has " + found.Count + " zones of " + table + " at row " + row + ".");
            return found[0];
        }

        /// <summary>
        /// Each run and each zone gives its own placements (#1459), whose counts add up to the schedule's, and a ring stands in one of its
        /// zone's. On the vectors' spread of piles, the placements of a run are its bar lines' stock bars.
        /// </summary>
        [Theory]
        [MemberData(nameof(PileVectorTheories.CaseIds), MemberType = typeof(PileVectorTheories))]
        public void The_placements_hold_every_bar_of_the_schedule_where_it_stands(string id)
        {
            foreach (PileTypeSchedule type in PileVectorTheories.Schedule(id).Types)
            {
                Assert.Equal(type.Bars.Count, type.Bars.Select(b => (b.Role, b.Shape, b.Bar, b.Length, b.A, b.B)).Distinct().Count());
                Assert.Equal(type.KgPerPile, type.Placements.Sum(p => p.PerPile * p.Bar.KgEach), 9);
                Assert.All(type.Zones.Where(z => z.Placements != null), z =>
                    Assert.Equal(type.Bars.Where(b => z.Placements.Any(p => p.Bar == b)).Select(b => b.Mark), z.Marks));
                Assert.Equal(type.Bars.Select(b => (b.Mark, b.PerPile)), type.Placements.GroupBy(p => p.Bar).Select(g => (g.Key.Mark, g.Sum(p => p.PerPile))));
                Assert.Equal(type.Placements.Where(p => p.Role != BarRole.Longitudinal), type.Zones.Where(z => z.Placements != null).SelectMany(z => z.Placements));
                Assert.All(type.Zones.Where(z => z.Placements != null), z =>
                    Assert.All(z.Placements, p => Assert.Equal((z.Table, z.Row, (int?)null), (p.Table, p.Row.Value, p.Run))));
                foreach (BarPlacement rings in type.Placements.Where(p => p.Role == BarRole.Ring))
                {
                    CageRing[] own = type.Rings.Where(r => r.Placement == rings).ToArray();
                    Assert.Equal(rings.PerPile, own.Length);
                    Assert.All(own, r => Assert.InRange(r.At, rings.From - 1e-6, rings.To + 1e-6));
                }
                ILookup<int, CageBar> cut = type.Lines.SelectMany(l => l.Bars).ToLookup(b => b.Run);
                foreach (var run in type.Placements.Where(p => p.Role == BarRole.Longitudinal).GroupBy(p => p.Run.Value))
                {
                    Assert.Equal(run.Sum(p => p.PerPile), cut[run.Key].Count());
                    Assert.Equal((cut[run.Key].Min(b => b.From), cut[run.Key].Max(b => b.To)), (run.First().From, run.First().To));
                }
            }
        }
    }
}
