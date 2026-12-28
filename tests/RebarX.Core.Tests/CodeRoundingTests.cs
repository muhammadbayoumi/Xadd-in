using System;
using System.Collections.Generic;
using System.Linq;
using mbi.rebarx.core;
using RebarX.Core.Tests.Support;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>
    /// The schedule rounds as its bar-shapes reference says, or it does not (#1556, the owner's answers issuecomment-7964274316
    /// and -7964322326). Ticked, cut lengths go up to 25 mm (BS 8666:2005 7.1) and the bending dimensions to 5 mm (its
    /// Figure 1), each the way that keeps the bar where it must be. Not ticked, cut lengths go up to the whole mm and the
    /// dimensions stay as worked out.
    /// </summary>
    public class CodeRoundingTests
    {
        /// <summary>
        /// #1556's pile (tools/rebarx/pile_model.py, round-as-code): Ø1750, cover 75, a 6,000 cage of 20T25, the spiral T16
        /// at 100 then T12 at 152, T16 rings at 2,000 with laps of 48 diameters. The spiral's inside is 1568, so the T12
        /// spiral's A is 1592, the rings' A 1518 and their lap 768: none of them on 5 mm.
        /// </summary>
        private static Input Pile(bool roundAsCode)
        {
            return new Input
            {
                Preferences = Input.With(lapLong: 60, lapSpiral: 60, lapRing: 48, roundAsCode: roundAsCode),
                Types = new List<PileTypeRow> { new PileTypeRow(0, "R1", 1750, 75, 6000, 2) },
                Longitudinal = new List<LongitudinalZoneRow> { new LongitudinalZoneRow(0, "R1", 0, 6000, 20, 25) },
                Spiral = new List<SpiralZoneRow>
                {
                    new SpiralZoneRow(0, "R1", 0, 2000, 16, 100),
                    new SpiralZoneRow(1, "R1", 2000, 6000, 12, 152),
                },
                Rings = new List<RingZoneRow> { new RingZoneRow(0, "R1", 0, 6000, 16, 2000) },
                Piles = new List<PileRow>(),
            };
        }

        [Fact]
        public void Ticked_each_dimension_goes_to_5_mm_the_way_that_keeps_its_bar_in_place()
        {
            PileSchedule schedule = Pile(true).Build();
            PileTypeSchedule r1 = Expect.Type(schedule, "R1");
            ScheduleBar[] t12 = Expect.Bars(r1, BarRole.Spiral).Where(b => b.Bar == 12).ToArray();
            ScheduleBar ring = Expect.Bars(r1, BarRole.Ring).Single();

            Expect.Only(schedule, PileRules.SpiralPitchRounded, PileRules.RingLapRounded);
            Assert.Equal(1568, r1.SpiralInsideDiameter);
            Assert.NotEmpty(t12);
            Assert.All(t12, b => Assert.Equal(1595, b.A));      // 1592 up: the spiral still goes round the bars
            Assert.All(t12, b => Assert.Equal(150, b.B));       // 152 down: the turns no further apart than the zone says
            Assert.Equal(1515, ring.A);                         // 1518 down: the ring stays inside the bars, as 976 is 975
            Assert.Equal(770, ring.B);                          // 768 up: the lap is never short
            Assert.All(r1.Rings, r => Assert.Equal(1515 - 16, r.Diameter));
        }

        /// <summary>
        /// A type carries the rings' lap as Settings asks for it, in bar diameters, which sheet 2's ring detail writes after B
        /// (the owner's «LAP 770 mm (48Ø)» on #1556, 2026-12-23): the typed lap, and the code's where it is blank. Ticked, B is
        /// that lap times the bar up to 5 mm; not ticked, the lap times the bar.
        /// </summary>
        [Theory]
        [InlineData(48.0, true, 48.0, 770.0)]
        [InlineData(48.0, false, 48.0, 768.0)]
        [InlineData(double.NaN, true, PilePreferences.LeastLapSpiral, 770.0)]
        [InlineData(43.75, true, 43.75, 700.0)]
        public void A_type_carries_the_rings_lap_settings_ask_for_which_its_B_meets(double typed, bool roundAsCode, double asked, double b)
        {
            Input input = Pile(roundAsCode);
            input.Preferences = Input.With(lapLong: 60, lapSpiral: 60, lapRing: typed, roundAsCode: roundAsCode);
            PileSchedule schedule = input.Build();
            PileTypeSchedule r1 = Expect.Type(schedule, "R1");
            var warnings = schedule.Issues.Where(i => i.RuleId == PileRules.RingLapRounded).ToList();
            if (typed * 16 < b)
            {
                Issue warning = Assert.Single(warnings);
                Assert.Equal(IssueSeverity.Warning, warning.Severity);
                Expect.Cell(Assert.Single(warning.Cells), PileTables.Settings, 0, PileTables.LapRing);
            }
            else Assert.Empty(warnings);
            Assert.Equal(asked, r1.RingLapInBars);
            Assert.Equal(b, Expect.Bars(r1, BarRole.Ring).Single().B);
        }

        [Fact]
        public void Ticked_the_lengths_and_the_turns_follow_from_the_rounded_dimensions()
        {
            PileTypeSchedule r1 = Expect.Type(Pile(true).Build(), "R1");
            ScheduleBar ring = Expect.Bars(r1, BarRole.Ring).Single();
            ScheduleBar last = Expect.Bars(r1, BarRole.Spiral).Last();
            CageZone zone = r1.Zones.Single(z => z.Table == PileTables.Spiral && z.From == 2000);
            double turn = BarCutting.HelixTurn(1595 - 12, 150);

            // pi (1515 - 16) + 770 = 5479.2, up to 5500; the model's round-as-code case.
            Assert.Equal(5500, ring.Length);
            Assert.Equal(4000.0 / 150 + 1.5, zone.Turns.Value, 9);
            Assert.Equal(zone.Turns.Value * turn, zone.SpiralLength.Value, 6);
            Assert.Equal(4800, last.Length);
            Assert.Equal(last.Length / turn, last.C.Value, 9);
            Assert.All(r1.Bars, b => Assert.True(b.Length % 25 == 0, b.Mark + " is " + b.Length));
            Assert.All(r1.Bars, b => Assert.True(b.A % 5 == 0 && (b.B ?? 0) % 5 == 0, b.Mark + ": A " + b.A + ", B " + b.B));
        }

        /// <summary>
        /// A ring is cut from its B as rounded (the tests review of #1626, SHOULD-3). On a D 800 pile with a T12 spiral and T25
        /// bars, a T16 ring's A of 576 goes down to 575 and its B of 768 up to 770: pi (575 - 16) + 770 = 2526.2, up to 2550.
        /// From B as worked out it would be 2524.2, up to 2525, a ring 1.2 mm short of the shape it is bent to.
        /// </summary>
        [Fact]
        public void A_rings_cut_length_comes_from_its_B_as_rounded()
        {
            var input = new Input
            {
                Preferences = Input.With(lapLong: 60, lapSpiral: 60, lapRing: 48, roundAsCode: true),
                Types = new List<PileTypeRow> { new PileTypeRow(0, "R1", 800, 75, 6000, 2) },
                Longitudinal = new List<LongitudinalZoneRow> { new LongitudinalZoneRow(0, "R1", 0, 6000, 12, 25) },
                Spiral = new List<SpiralZoneRow> { new SpiralZoneRow(0, "R1", 0, 6000, 12, 150) },
                Rings = new List<RingZoneRow> { new RingZoneRow(0, "R1", 0, 6000, 16, 2000) },
                Piles = new List<PileRow>(),
            };
            ScheduleBar ring = Expect.Bars(Expect.Type(input.Build(), "R1"), BarRole.Ring).Single();
            Assert.Equal(575, ring.A);
            Assert.Equal(770, ring.B);
            Assert.Equal(2550, ring.Length);
        }

        [Fact]
        public void Not_ticked_the_lengths_go_up_to_the_whole_mm_and_the_dimensions_stay_as_worked_out()
        {
            PileSchedule schedule = Pile(false).Build();
            PileTypeSchedule r1 = Expect.Type(schedule, "R1");
            ScheduleBar[] t12 = Expect.Bars(r1, BarRole.Spiral).Where(b => b.Bar == 12).ToArray();
            ScheduleBar ring = Expect.Bars(r1, BarRole.Ring).Single();
            CageZone zone = r1.Zones.Single(z => z.Table == PileTables.Spiral && z.From == 2000);

            Expect.Only(schedule);
            Assert.All(t12, b => Assert.Equal(1592, b.A));
            Assert.All(t12, b => Assert.Equal(152, b.B));
            Assert.Equal(1518, ring.A);
            Assert.Equal(768, ring.B);
            Assert.All(r1.Rings, r => Assert.Equal(1518 - 16, r.Diameter));
            Assert.Equal(5487, ring.Length);                    // pi (1518 - 16) + 768 = 5486.6, up to the whole mm
            Assert.Equal(2775, t12.Last().Length);
            Assert.Equal(4000.0 / 152 + 1.5, zone.Turns.Value, 9);
        }

        [Theory]
        [InlineData(12.0, 14.0, 60.0)]      // down to 10 would be under the bar: its turns would run into each other
        [InlineData(10.0, 12.0, 60.0)]      // down to 10 would be the bar itself: its turns touching
        [InlineData(4.0, 4.5, 75.0)]        // down to nothing: no turn at all (a 4 mm bar laps 75 x 4 = 300 mm, K-03's least)
        public void A_pitch_within_a_step_above_its_bar_stays_as_given(double bar, double pitch, double lap)
        {
            // V-01 asks that a pitch be more than its bar and 1 mm at least, so rounding it down could put it on the bar or below.
            var input = new Input { Preferences = Input.With(lapSpiral: lap) };
            input.Spiral[0] = new SpiralZoneRow(0, "P1", 0, 12000, bar, pitch);

            PileSchedule schedule = input.Build();
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");

            Assert.DoesNotContain(schedule.Issues, i => i.Severity == IssueSeverity.Error);
            Assert.All(Expect.Bars(p1, BarRole.Spiral), b => Assert.Equal(pitch, b.B));
            Assert.All(Expect.Bars(p1, BarRole.Spiral), b => Assert.Equal(850, b.A));
            Assert.Equal((12000 - 75) / pitch + 3, p1.Zones.Single(z => z.Table == PileTables.Spiral).Turns.Value, 9);
        }

        [Fact]
        public void A_ring_too_long_for_its_stock_is_measured_as_the_code_rounds_it()
        {
            // The ring of the reference-refused test (RuleTests): A 3766 down to 3765, so pi 3733 + 1280 = 13007.6, up to 13025,
            // where at the whole mm and as worked out it is 13011.
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "P1", 4000, 75, 12000, 2);
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 32);
            input.Rings[0] = new RingZoneRow(0, "P1", 0, 12000, 32, 2500);

            PileSchedule schedule = input.Build();

            Assert.Equal("13025", Expect.Single(schedule, PileRules.RingLongerThanStock).Data["length"]);
            Expect.Only(schedule, PileRules.RingLongerThanStock);
        }

        [Fact]
        public void A_box_neither_ticked_nor_cleared_finds_a_ring_longer_than_its_stock_as_a_ticked_one()
        {
            // A box neither ticked nor cleared is read as ticked (V-01, #1839), so K-02 measures the ring above as the schedule
            // rounds it: 13025, where the whole mm is 13011 (#1556, #1619).
            var input = new Input { Preferences = Input.With(roundAsCode: null) };
            input.Types[0] = new PileTypeRow(0, "P1", 4000, 75, 12000, 2);
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 32);
            input.Rings[0] = new RingZoneRow(0, "P1", 0, 12000, 32, 2500);

            PileSchedule schedule = input.Build();

            Assert.Equal("13025", Expect.Single(schedule, PileRules.RingLongerThanStock).Data["length"]);
            Expect.Replaced(schedule, PileTables.RoundAsCode, "-1", "1");
            Expect.Only(schedule, PileRules.RingLongerThanStock, PileRules.ValueImpossible);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_ring_that_fits_only_before_its_A_goes_down_has_no_room(bool roundAsCode)
        {
            // The spiral's inside is 80, inside 4T18: a ring's A is 44, down to 40 when ticked. A T40 ring's centre line is 4
            // as worked out and 0 as it would be bent, so F-01 refuses it then: it measures the ring the schedule would give.
            var input = new Input { Preferences = Input.With(minimum: 0, roundAsCode: roundAsCode) };
            input.Types[0] = new PileTypeRow(0, "P1", 200, 50, 12000, 2);
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, 4, 18);
            input.Rings[0] = new RingZoneRow(0, "P1", 0, 12000, 40, 2500);

            PileSchedule schedule = input.Build();

            if (roundAsCode)
            {
                Assert.Equal(0, double.Parse(Expect.Single(schedule, PileRules.NoRoom).Data["room"],
                                             System.Globalization.CultureInfo.InvariantCulture));
                Assert.Empty(Expect.Bars(Expect.Type(schedule, "P1"), BarRole.Ring));
            }
            else
            {
                Assert.DoesNotContain(schedule.Issues, i => i.RuleId == PileRules.NoRoom);
                Assert.Equal(44, Expect.Bars(Expect.Type(schedule, "P1"), BarRole.Ring).Single().A);
            }
        }
    }
}
