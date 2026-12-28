using System;
using System.Linq;
using mbi.rebarx.core;
using RebarX.Core.Tests.Support;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>
    /// By default the first ring and the first spiral turn sit 75 mm below the pile head (#1561 -7965409129, ACI MNL-66(20), FND-150
    /// item 9), while the zones stay typed from 0 and Z-01 checks them from the head.
    /// </summary>
    public class HeadRuleTests
    {
        private static PileTypeSchedule P1(Input input)
        {
            PileSchedule schedule = input.Build();
            Expect.Consistent(schedule);
            Assert.DoesNotContain(schedule.Issues, i => i.Severity == IssueSeverity.Error);
            return Expect.Type(schedule, "P1");
        }

        private static Input Zones(RingDistribution rings, double[] spiral, double[] ring)
        {
            var input = new Input { Preferences = Input.With(rings: rings, roundAsCode: false) };
            input.Types[0] = new PileTypeRow(0, "P1", 1200, 75, 18000, 2);
            input.WithLongitudinal(0, 18000, 20, 25);
            input.Piles.Clear();
            input.Spiral.Clear();
            for (int i = 0; i < spiral.Length / 3; i++)
                input.Spiral.Add(new SpiralZoneRow(i, "P1", spiral[3 * i], spiral[3 * i + 1], 12, spiral[3 * i + 2]));
            input.Rings.Clear();
            for (int i = 0; i < ring.Length / 3; i++)
                input.Rings.Add(new RingZoneRow(i, "P1", ring[3 * i], ring[3 * i + 1], 20, ring[3 * i + 2]));
            return input;
        }

        private static double[] Levels(PileTypeSchedule type) => type.Rings.Select(r => r.At).ToArray();

        [Theory]
        [InlineData(true, true, "both")]
        [InlineData(true, false, "spiral")]
        [InlineData(false, true, "rings")]
        [InlineData(false, false, null)]
        public void Clearing_the_box_warns_once_for_the_roles_made(bool spiral, bool rings, string part)
        {
            var input = new Input { Preferences = new PilePreferences(12000, 40, 60, 40, 100, transverseBelowHead: false) };
            if (!spiral) input.Spiral.Clear();
            if (!rings) input.Rings.Clear();
            var schedule = input.Build();
            var type = Expect.Type(schedule, "P1");
            if (spiral) Assert.Equal(0, type.Placements.First(p => p.Role == BarRole.Spiral).From);
            if (rings) Assert.Equal(0, type.Rings.First().At);
            var warning = schedule.Issues.SingleOrDefault(i => i.RuleId == "Z-11");
            if (part == null) Assert.Null(warning);
            else
            {
                Assert.Equal(IssueSeverity.Warning, warning.Severity);
                Assert.Equal(part, warning.Data["part"]);
                Assert.Equal("75", warning.Data["first"]);
                Expect.Cell(warning.Cells.Single(), PileTables.Settings, 0, "TransverseBelowHead");
            }
        }

        /// <summary>An H60 ring has no room in the top zone (F-01), so the first ring made is lower, and the Warning names the spiral alone.</summary>
        [Theory]
        [InlineData(3000, 5000)]
        [InlineData(50, 2050)]
        public void Rings_that_start_lower_are_not_named_in_the_head_warning(double end, double first)
        {
            PileTypeSchedule type = Loose(260, false, new RingZoneRow(0, "P1", 0, end, 60, 2000), new RingZoneRow(1, "P1", end, 9000, 10, 2000));
            Assert.Equal(first, Levels(type).First(at => at > 0));       // the loose rings in the cap are above it
            Issue warning = Assert.Single(_loose.Issues, i => i.RuleId == PileRules.TransverseAtHead);
            Assert.Equal("spiral", warning.Data["part"]);
        }

        /// <summary>With the box cleared the cage's own first ring is at the cut-off, so the loose rings in the cap leave that place to it.</summary>
        [Theory]
        [InlineData(false, new[] { -500.0, 0, 500 })]
        [InlineData(true, new[] { -500.0, 0, 75 })]
        public void No_two_rings_share_the_cut_off(bool below, double[] first)
            => Assert.Equal(first, Levels(Loose(1200, below, new RingZoneRow(0, "P1", 0, 9000, 20, 500))).Take(3));

        /// <summary>The last turn of a 140 mm cage on its toe is at 65, so a zone from 66 has none because of the toe, not of the head.</summary>
        [Fact]
        public void A_zone_under_75_that_the_toe_leaves_empty_is_named_at_the_toe()
        {
            PileSchedule schedule = PileSchedule.Build(new PileProject(
                new PilePreferences(12000, 40, 60, 40, 100, bottomCover: 0, transverseBelowHead: false),
                new[] { new PileTypeRow(0, "P1", 1200, 75, 140, 1) }, new[] { new LongitudinalZoneRow(0, "P1", 0, 140, 20, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 66, 12, 150), new SpiralZoneRow(1, "P1", 66, 74, 12, 150), new SpiralZoneRow(2, "P1", 74, 140, 12, 150) },
                new RingZoneRow[0], new PileRow[0]));
            Assert.Equal("toe", Assert.Single(schedule.Issues, i => i.RuleId == PileRules.EmptySpiralZone).Data["problem"]);
        }

        private PileSchedule _loose;

        private PileTypeSchedule Loose(double diameter, bool below, params RingZoneRow[] rings)
        {
            _loose = PileSchedule.Build(new PileProject(
                new PilePreferences(12000, 60, 48, 48, 100, projection: 40, bottomCover: 75, spiralIntoCap: true, spiralIntoCapLength: 500, transverseBelowHead: below),
                new[] { new PileTypeRow(0, "P1", diameter, 75, 9000, 1) }, new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 4, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 9000, 8, 150) }, rings, new PileRow[0]));
            return _loose.Types.Single();
        }

        [Fact]
        public void A_stopped_spiral_is_not_named_in_the_head_warning()
        {
            var input = new Input { Preferences = new PilePreferences(12000, 40, 60, 40, 100, transverseBelowHead: false) };
            input.Spiral[0] = new SpiralZoneRow(0, "P1", 500, 12000, 10, 150);
            var schedule = input.Build();
            Assert.True(Expect.Type(schedule, "P1").IsBlocked(BarRole.Spiral));
            Assert.Equal("rings", Assert.Single(schedule.Issues, i => i.RuleId == PileRules.TransverseAtHead).Data["part"]);
        }

        [Fact]
        public void The_distance_is_75_mm() => Assert.Equal(75, PilePreferences.FirstTransverseBelowHead);

        [Fact]
        public void The_first_ring_is_75_below_the_head_the_next_at_its_spacing_and_the_bottom_ring_stays()
        {
            PileTypeSchedule type = P1(Zones(RingDistribution.FromTopWithBottomRing, new[] { 0.0, 18000, 150 }, new[] { 0.0, 18000, 2000 }));
            Assert.Equal(new[] { 75.0, 2075, 4075, 6075, 8075, 10075, 12075, 14075, 16075, 18000 }, Levels(type));
        }

        [Fact]
        public void Even_rings_are_spread_between_75_and_the_zones_bottom()
        {
            PileTypeSchedule type = P1(Zones(RingDistribution.EvenWithBothEnds, new[] { 0.0, 18000, 150 }, new[] { 0.0, 18000, 5975 }));
            Assert.Equal(new[] { 75.0, 6050, 12025, 18000 }, Levels(type));
        }

        [Fact]
        public void Rings_from_the_top_alone_start_at_75()
        {
            PileTypeSchedule type = P1(Zones(RingDistribution.FromTop, new[] { 0.0, 18000, 150 }, new[] { 0.0, 18000, 6000 }));
            Assert.Equal(new[] { 75.0, 6075, 12075 }, Levels(type));
        }

        [Fact]
        public void The_first_spiral_zone_starts_at_75_and_loses_the_turns_above_it_and_the_next_zone_does_not_move()
        {
            PileTypeSchedule type = P1(Zones(RingDistribution.FromTop, new[] { 0.0, 3000, 100, 3000, 18000, 150 }, new[] { 0.0, 18000, 2000 }));
            // The second zone's turns are its own 100, its end's 1.5 and its lap with the first, 60 x 12 mm of bar (#1214).
            Assert.Equal(new[] { 2925 / 100.0 + 1.5, Math.Round(15000 / 150.0 + 1.5 + 720 / BarCutting.HelixTurn(1038, 150), 9) },
                         type.Zones.Where(z => z.Table == PileTables.Spiral).Select(z => Math.Round(z.Turns.Value, 9)));
            Assert.Equal(new[] { (75.0, 3000.0), (3000.0, 18000.0) },
                         type.Placements.Where(b => b.Role == BarRole.Spiral).Select(b => (b.From, b.To)).Distinct());
            Assert.Equal(new[] { 0.0, 3000 }, type.SpiralZones.Select(z => z.From));     // the zones stay as typed
        }

        [Theory]
        [InlineData(40.0)]
        [InlineData(75.0)]
        public void A_first_zone_that_ends_in_the_top_75_makes_no_turn_and_the_next_zone_takes_the_end(double end)
        {
            PileTypeSchedule type = P1(Zones(RingDistribution.FromTop, new[] { 0.0, end, 100, end, 18000, 150 }, new[] { 0.0, end, 1000, end, 18000, 2000 }));
            CageZone[] spiral = type.Zones.Where(z => z.Table == PileTables.Spiral).ToArray();
            Assert.Equal((0.0, 0.0, 0), (spiral[0].Turns.Value, spiral[0].SpiralLength.Value, spiral[0].Marks.Count));
            Assert.Equal((18000 - 75) / 150.0 + 3, spiral[1].Turns.Value, 9);     // both ends' extra turns
            // One ring at 75 whichever zone holds it: a ring on a boundary is the zone above's.
            Assert.Equal(new[] { 75.0, 2075, 4075, 6075, 8075, 10075, 12075, 14075, 16075 }, Levels(type));
        }

        [Fact]
        public void A_zone_typed_from_75_is_still_a_gap_at_the_head()
        {
            PileSchedule schedule = Zones(RingDistribution.FromTop, new[] { 75.0, 18000, 150 }, new[] { 0.0, 18000, 2000 }).Build();
            Assert.Contains(schedule.Issues, i => i.RuleId == PileRules.ZonesDoNotCover && i.Severity == IssueSeverity.Error);
        }

        /// <summary>Only wound zones report a changed pitch, once each, even across cage joints.</summary>
        [Fact]
        public void Spiral_findings_group_the_affected_cells_by_cause()
        {
            Input input = AboveToe(0, new double[0], new[] { 0.0, 30, 148, 30, 75, 148, 75, 15000, 148, 15000, 17925, 154.9, 17925, 18000, 148 },
                                   new[] { 0.0, 18000, 2000 });
            input.Preferences = new PilePreferences(12000, 40, 60, 40, 100, roundAsCode: true, bottomCover: 0);
            PileSchedule schedule = input.Build();
            Issue pitch = Expect.Single(schedule, PileRules.SpiralPitchRounded);
            Assert.Equal(IssueSeverity.Warning, pitch.Severity);
            Assert.Equal(new[] { 5.0, 2, 148, 145, 154.9, 150 },
                         new[] { "step", "zones", "pitch1", "used1", "pitch2", "used2" }
                             .Select(k => double.Parse(pitch.Data[k], System.Globalization.CultureInfo.InvariantCulture)));
            Assert.Equal(new[] { 2, 3 }, pitch.Cells.Select(c => c.Row));
            Assert.All(pitch.Cells, c => Expect.Cell(c, PileTables.Spiral, c.Row, PileTables.Pitch));

            Issue[] empty = schedule.Issues.Where(i => i.RuleId == PileRules.EmptySpiralZone).ToArray();
            Assert.Equal(2, empty.Length);
            Issue head = empty.Single(i => i.Data["problem"] == "head"), toe = empty.Single(i => i.Data["problem"] == "toe");
            Assert.Equal("75", head.Data["first"]);
            Assert.Equal("17925", toe.Data["first"]);
            Assert.Equal(new[] { 0, 1 }, head.Cells.Select(c => c.Row));
            Expect.Cell(Assert.Single(toe.Cells), PileTables.Spiral, 4, PileTables.To);
            Assert.All(empty, i =>
            {
                Assert.Equal(IssueSeverity.Warning, i.Severity);
                Assert.All(i.Cells, c => Expect.Cell(c, PileTables.Spiral, c.Row, PileTables.To));
            });
        }

        /// <summary>A formula such as =1.1*100 gives 110.00000000000001, which is 110 to anyone who reads the cell.</summary>
        [Theory]
        [InlineData(110.00000000000001)]
        [InlineData(109.99999999999999)]
        public void A_pitch_a_formula_leaves_off_its_multiple_is_as_typed(double pitch)
        {
            Input input = AboveToe(0, new double[0], new[] { 0.0, 18000, pitch }, new[] { 0.0, 18000, 2000 });
            input.Preferences = new PilePreferences(12000, 40, 60, 40, 100, roundAsCode: true, bottomCover: 0);
            Assert.DoesNotContain(input.Build().Issues, i => i.RuleId == PileRules.SpiralPitchRounded);
        }

        /// <summary>A 140 mm cage on its toe has no room for any turn, so nothing says that a pitch was rounded or that other zones' spiral is made.</summary>
        [Fact]
        public void A_cage_with_no_turn_at_all_names_no_zone_and_no_pitch()
        {
            Input input = AboveToe(0, new double[0], new[] { 0.0, 60, 148, 60, 140, 148 }, new[] { 0.0, 140, 2000 });
            input.Types[0] = new PileTypeRow(0, "P1", 1200, 75, 140, 2);
            input.Longitudinal.Clear();
            input.WithLongitudinal(0, 140, 20, 25);
            input.Preferences = new PilePreferences(12000, 40, 60, 40, 100, roundAsCode: true, bottomCover: 0);
            PileSchedule schedule = input.Build();
            Assert.Equal(new[] { "ring", "spiral" }, schedule.Issues.Where(i => i.RuleId == PileRules.NoZones)
                .Select(i => i.Data["role"]).OrderBy(role => role));
            Assert.DoesNotContain(schedule.Issues, i => i.RuleId == PileRules.TransverseAboveToe || i.RuleId == PileRules.EmptyRingZone);
            Assert.DoesNotContain(schedule.Issues, i => i.RuleId == PileRules.SpiralPitchRounded || i.RuleId == PileRules.EmptySpiralZone);
        }

        /// <summary>Z-02 names what set the toe only where the toe, not the zones' ends, took the room (#2490).</summary>
        [Theory]
        [InlineData(140, false, "150", "cover", PileTables.BottomCover)]
        [InlineData(140, true, "150", "levels", PileTables.Toe)]
        [InlineData(60, false, null, null, null)]
        public void No_turn_names_the_toe_where_the_toe_is_the_cause(int cage, bool levels, string toe, string by, string column)
        {
            Input input = AboveToe(10, levels ? new[] { 150.0, 400.0 } : new double[0], new[] { 0.0, cage, 150 }, new[] { 0.0, cage, 2000 });
            input.Types[0] = new PileTypeRow(0, "P1", 1200, 75, cage, 2);
            input.Longitudinal.Clear();
            input.WithLongitudinal(0, cage, 20, 25);
            Issue issue = Assert.Single(input.Build().Issues, i => i.RuleId == PileRules.NoZones && i.Data["role"] == "spiral");
            Assert.Equal(new[] { toe, by }, new[] { "toe", "by" }.Select(key => issue.Data.TryGetValue(key, out string value) ? value : null));
            Assert.Equal(new[] { PileTables.CageLength, column }.Where(c => c != null), issue.Cells.Select(c => c.Column));
            if (levels) Assert.Equal(0, issue.Cells.Last().Row);        // the shorter pile's alone
        }

        /// <summary>At the last permitted level a single ring fits, but a spiral needs depth (#2490).</summary>
        [Theory]
        [InlineData(60, false, 2)]
        [InlineData(75, false, 1)]
        [InlineData(150, true, 1)]
        [InlineData(151, true, 0)]
        public void The_toe_can_leave_no_room_even_for_the_first_level(int cage, bool below, int missing)
        {
            Input input = AboveToe(0, new double[0], new[] { 0.0, cage, 150 }, new[] { 0.0, cage, 2000 });
            input.Types[0] = new PileTypeRow(0, "P1", 1200, 75, cage, 2);
            input.Longitudinal.Clear();
            input.WithLongitudinal(0, cage, 20, 25);
            input.Preferences = new PilePreferences(12000, 40, 60, 40, 100, bottomCover: 0, transverseBelowHead: below);
            PileSchedule schedule = input.Build();
            Assert.Equal(missing, schedule.Issues.Count(i => i.RuleId == PileRules.NoZones));
            Assert.DoesNotContain(schedule.Issues, i => i.RuleId == PileRules.EmptyRingZone);
            if (missing == 2) Assert.DoesNotContain(schedule.Issues, i => i.RuleId == PileRules.TransverseAboveToe);
        }

        // ---- The bottom: the last ring and turn 75 above the toe ---------------------------------------------------

        /// <summary><see cref="Zones"/>' 18 m cage, with piles whose toes are the given depths below the cut-off, mm, or none and the bottom cover given.</summary>
        private static Input AboveToe(double bottomCover, double[] shafts, double[] spiral, double[] ring, RingDistribution rings = RingDistribution.FromTopWithBottomRing)
        {
            Input input = Zones(rings, spiral, ring);
            input.Preferences = new PilePreferences(12000, 40, 60, 40, 100, ringDistribution: rings, roundAsCode: false, maxLiftedCageLength: Input.AnyCage,
                                                    bottomCover: bottomCover);
            for (int i = 0; i < shafts.Length; i++) input.Piles.Add(new PileRow(i, "A" + (i + 1), "P1", null, null, 0, -shafts[i] / 1000));
            return input;
        }

        /// <summary>
        /// The lowest level a ring and a turn may stand at, and so the last ring, 75 above the toe: of the shortest pile that holds the
        /// cage, or with no levels of the bottom cover. The spiral's turns are its length over 150 and the 3 at its two ends.
        /// </summary>
        [Theory]
        [InlineData(0, new double[0], 17925)]
        [InlineData(50, new double[0], 17975)]
        [InlineData(75, new double[0], 18000)]
        [InlineData(0, new[] { 18000.0 }, 17925)]
        [InlineData(0, new[] { 18075.0 }, 18000)]
        [InlineData(0, new[] { 20000.0, 18030.0 }, 17955)]      // the shortest
        [InlineData(0, new[] { 17000.0, 18030.0 }, 17955)]      // the first is too short for the cage (P-05)
        [InlineData(0, new[] { 17000.0 }, 18000)]               // no pile holds it: as typed, and P-05
        public void The_last_ring_and_turn_stand_75_above_the_toe(double bottomCover, double[] shafts, double last)
        {
            PileSchedule schedule = AboveToe(bottomCover, shafts, new[] { 0.0, 18000, 150 }, new[] { 0.0, 18000, 2000 }).Build();
            PileTypeSchedule type = Expect.Type(schedule, "P1");
            Assert.Equal(last, Levels(type).Last(), 6);
            Assert.Equal((last - 75) / 150 + 3, type.Zones.Single(z => z.Table == PileTables.Spiral).Turns.Value, 6);
            Assert.Equal(last, Expect.Placed(type, BarRole.Spiral).Max(b => b.To), 6);
            Assert.Equal(18000, Expect.Placed(type, BarRole.Longitudinal).Max(b => b.To));        // the main bars go on
            Issue[] told = schedule.Issues.Where(i => i.RuleId == PileRules.TransverseAboveToe).ToArray();
            Assert.Equal(last < 18000 ? 1 : 0, told.Length);
            if (told.Length == 0) return;
            Assert.Equal(IssueSeverity.Warning, told[0].Severity);
            Assert.Empty(told[0].Blocks);
            // The cell that cures it: the shortest pile's toe, or with no levels the bottom cover.
            Assert.Equal(new[] { shafts.Length == 0 ? PileTables.BottomCover : PileTables.Toe, PileTables.CageLength }, told[0].Cells.Select(c => c.Column));
            Assert.Equal(shafts.Length == 0 ? "cover" : "levels", told[0].Data["by"]);
            if (shafts.Length > 0) Assert.Equal(shafts.Length - 1, told[0].Cells[0].Row);
        }

        /// <summary>Even rings are spread again to the last one's level, and rings from the top alone keep theirs and gain none.</summary>
        [Theory]
        [InlineData(RingDistribution.EvenWithBothEnds, 5950, new[] { 75.0, 6025, 11975, 17925 })]
        [InlineData(RingDistribution.FromTop, 5950, new[] { 75.0, 6025, 11975, 17925 })]
        [InlineData(RingDistribution.FromTop, 5975, new[] { 75.0, 6050, 12025 })]      // its last stood at 18,000
        public void The_other_spreads_end_at_the_same_level(RingDistribution rings, double spacing, double[] levels)
        {
            Assert.Equal(levels, Levels(P1(AboveToe(0, new double[0], new[] { 0.0, 18000, 150 }, new[] { 0.0, 18000, spacing }, rings))));
        }

        /// <summary>
        /// Zones from 17,950, wholly below 17,925: the ring zone has no ring, and says so, and the spiral's end turns are the zone's above.
        /// </summary>
        [Fact]
        public void A_zone_below_the_last_level_has_no_ring_and_no_turn()
        {
            PileSchedule schedule = AboveToe(0, new double[0], new[] { 0.0, 17950, 150, 17950, 18000, 100 }, new[] { 0.0, 17950, 2000, 17950, 18000, 2000 }).Build();
            PileTypeSchedule type = Expect.Type(schedule, "P1");
            Assert.Equal("toe", Expect.Single(schedule, PileRules.EmptyRingZone).Data["problem"]);
            Assert.Equal(17925, Levels(type).Last());
            CageZone[] spiral = type.Zones.Where(z => z.Table == PileTables.Spiral).ToArray();
            Assert.Equal((17925.0 - 75) / 150 + 3, spiral[0].Turns.Value, 6);
            Assert.Equal(0, spiral[1].Turns.Value);
        }

        /// <summary>Z-06 only where something moved (the review of #2156): rings from the top alone that end higher anyway, and no spiral, move nothing.</summary>
        [Theory]
        [InlineData(2000, false)]       // the last ring at 16,075
        [InlineData(5975, true)]        // the last at 18,000 is gone
        public void The_line_comes_only_where_a_ring_or_a_turn_moved(double spacing, bool moved)
        {
            Input input = AboveToe(0, new double[0], new double[0], new[] { 0.0, 18000, spacing }, RingDistribution.FromTop);
            Assert.Equal(moved, input.Build().Issues.Any(i => i.RuleId == PileRules.TransverseAboveToe));
        }

        /// <summary>A spiral whose last zone is typed past the cage is made as typed whole: 0 to 17,950 and on to 18,100, with no gap at 17,925.</summary>
        [Fact]
        public void A_spiral_typed_past_the_cage_keeps_its_zones_together()
        {
            PileTypeSchedule type = Expect.Type(AboveToe(0, new double[0], new[] { 0.0, 17950, 150, 17950, 18100, 150 }, new[] { 0.0, 18000, 2000 }).Build(), "P1");
            Assert.Equal(new[] { (75.0, 17950.0), (17950.0, 18100.0) }, type.Zones.SelectMany(z => z.SpiralStretches).Select(z => (z.From, z.To)));
            Assert.Equal(17925, Levels(type).Last());
            // Only the ring moved, and the line says so.
            Assert.Equal("rings", Expect.Single(AboveToe(0, new double[0], new[] { 0.0, 17950, 150, 17950, 18100, 150 }, new[] { 0.0, 18000, 2000 }).Build(), PileRules.TransverseAboveToe).Data["part"]);
        }

        /// <summary>The part that moved: the spiral alone beside rings from the top that end higher, and both.</summary>
        [Theory]
        [InlineData(RingDistribution.FromTop, "spiral")]
        [InlineData(RingDistribution.FromTopWithBottomRing, "both")]
        public void The_line_names_what_moved(RingDistribution rings, string part)
        {
            Assert.Equal(part, Expect.Single(AboveToe(0, new double[0], new[] { 0.0, 18000, 150 }, new[] { 0.0, 18000, 2000 }, rings).Build(), PileRules.TransverseAboveToe).Data["part"]);
        }

        /// <summary>
        /// A zone from 17,950, under the 17,925: typed, the zone above has the ring at 17,950, but that one is gone too, its last at 17,625. The
        /// reason is the toe, not a ring that is not there (ChatGPT's second review of #2156).
        /// </summary>
        [Fact]
        public void A_zone_under_the_level_names_no_ring_that_is_gone()
        {
            PileSchedule schedule = AboveToe(0, new double[0], new[] { 0.0, 18000, 150 }, new[] { 0.0, 17950, 325, 17950, 18000, 100 }, RingDistribution.FromTop).Build();
            Assert.Equal(17625, Levels(Expect.Type(schedule, "P1")).Last());
            Issue empty = Expect.Single(schedule, PileRules.EmptyRingZone);
            Assert.Equal(("toe", "17925"), (empty.Data["problem"], empty.Data["first"]));
        }

        /// <summary>
        /// 11,075 with bars that project 1,000: the spiral ends at 11,000, on the joint itself. It takes its 1.5 closing turns there, which the notes
        /// give, and they tell of no other spiral.
        /// </summary>
        [Fact]
        public void The_notes_give_the_closing_turns_of_a_spiral_that_ends_on_the_joint()
        {
            Input input = Zones(RingDistribution.FromTopWithBottomRing, new[] { 0.0, 11075, 150 }, new[] { 0.0, 11075, 2000 });
            input.Types[0] = new PileTypeRow(0, "P1", 1200, 75, 11075, 2);
            input.WithLongitudinal(0, 11075, 20, 25);
            input.Preferences = new PilePreferences(12000, 60, 60, 40, 100, spiralEndTurns: SpiralEndTurns.None, projection: 40, bottomCover: 0,
                                                    spiralAtCageJoint: SpiralAtCageJoint.LapAndClosingTurns);
            PileSchedule schedule = input.Build();
            PileTypeSchedule type = schedule.Types[0];
            Assert.Equal((11000.0, 1.5), (type.Zones.SelectMany(z => z.SpiralStretches).Single().To, type.Zones.SelectMany(z => z.SpiralStretches).Single().LowerTurns.Turns));
            string[] lines = SheetNotes.Lines(type, schedule.Preferences, new string[0]).ToArray();
            Assert.Contains(" WHERE IT ENDS AT THE JOINT BETWEEN TWO CAGES THE SPIRAL TAKES 1.5 CLOSING TURNS.", lines);
            Assert.DoesNotContain(lines, l => l.Contains("LAPS THE LOWER ONE") || l.Contains("EACH SPIRAL"));
        }

        /// <summary>Rings from the top at 100 in a zone from 17,875: the zone above has the one there, and the next, 17,975, is below 17,925.</summary>
        [Fact]
        public void A_ring_zone_the_level_leaves_empty_says_so()
        {
            Issue empty = Expect.Single(AboveToe(0, new double[0], new[] { 0.0, 18000, 150 }, new[] { 0.0, 17875, 200, 17875, 18000, 100 }, RingDistribution.FromTop).Build(), PileRules.EmptyRingZone);
            Assert.Equal(("toe", "17925"), (empty.Data["problem"], empty.Data["first"]));
        }

        /// <summary>Two types: the first's level does not reach the second, whose cage ends 75 above its toe.</summary>
        [Fact]
        public void A_types_level_does_not_reach_the_next_type()
        {
            Input input = AboveToe(0, new double[0], new[] { 0.0, 18000, 150 }, new[] { 0.0, 18000, 2000 });
            input.Types.Add(new PileTypeRow(1, "P2", 1200, 75, 18000, 2, 75));
            input.Longitudinal.Add(new LongitudinalZoneRow(1, "P2", 0, 18000, 20, 25));
            input.Spiral.Add(new SpiralZoneRow(1, "P2", 0, 18000, 12, 150));
            input.Rings.Add(new RingZoneRow(1, "P2", 0, 18000, 20, 2000));
            PileSchedule schedule = input.Build();
            Assert.Equal((17925.0, 18000.0), (Levels(Expect.Type(schedule, "P1")).Last(), Levels(Expect.Type(schedule, "P2")).Last()));
            Assert.Equal("P1", Expect.Single(schedule, PileRules.TransverseAboveToe).Data["type"]);
        }

        /// <summary>
        /// 11,050 with bars that project 1,000: the joint at 11,000 is below the last turn, 10,975, so there is one spiral and the sheet's notes
        /// say nothing of a joint. At 18,000 they do.
        /// </summary>
        [Theory]
        [InlineData(11050, false)]
        [InlineData(18000, true)]
        public void The_notes_tell_of_a_joint_only_where_the_spiral_reaches_it(double cage, bool told)
        {
            Input input = Zones(RingDistribution.FromTopWithBottomRing, new[] { 0.0, cage, 150 }, new[] { 0.0, cage, 2000 });
            input.Types[0] = new PileTypeRow(0, "P1", 1200, 75, cage, 2);
            input.WithLongitudinal(0, cage, 20, 25);
            input.Preferences = new PilePreferences(12000, 60, 60, 40, 100, projection: 40, bottomCover: 0);
            PileSchedule schedule = input.Build();
            Assert.Equal(2, schedule.Types[0].Cages.Count);
            Assert.Equal(told, SheetNotes.Lines(schedule.Types[0], schedule.Preferences, new string[0]).Any(l => l.Contains("LAPS THE LOWER ONE")));
        }
    }
}
