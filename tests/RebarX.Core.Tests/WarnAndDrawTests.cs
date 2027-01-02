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
    /// The owner's rule of 2026-12-23 (#1839): a finding warns and the bars are still made, except where bars run into each
    /// other. The pile and every weight are the spec's (issuecomment-7991362830), worked out apart from this code: Ø1200, cover
    /// 100, a 9,000 cage, 12 H25, an H12 spiral at 150, H20 rings at 2,000, blank laps, 12 m stock and a projection of 40 bars.
    /// It weighs 700.0 kg.
    /// </summary>
    public class WarnAndDrawTests
    {
        private const double Blank = double.NaN;

        private sealed class Pile
        {
            public double Diameter = 1200, Cage = 9000, Stock = 12000, LapLong = Blank, LapSpiral = Blank, LapRing = Blank;
            public double Minimum = 100, Projection = 40, Embedment = Blank, Pitch = 150, Spacing = 2000, SpiralBar = 12, SpiralTo = Blank;
            public double Count = 12, Bundle = Blank, ProjectCover = 75, To = Blank;
            public double? Cover = 100, Piles = 1, BottomCover = null;
            public string Mark = "P1";
            public bool NoSpiral, NoMain;

            public PileSchedule Build()
            {
                double end = double.IsNaN(To) ? Cage : To;
                var input = new Input
                {
                    Preferences = new PilePreferences(Stock, LapLong, LapSpiral, LapRing, Minimum, cover: ProjectCover, projection: Projection,
                                                      embedment: Embedment, bottomCover: 75, maxLiftedCageLength: Input.AnyCage),
                    Types = new List<PileTypeRow> { new PileTypeRow(0, Mark, Diameter, Cover, Cage, Piles, BottomCover) },
                    Longitudinal = new List<LongitudinalZoneRow>(),
                    Spiral = new List<SpiralZoneRow>(),
                    Rings = new List<RingZoneRow> { new RingZoneRow(0, Mark, 0, Cage, 20, Spacing) },
                    Piles = new List<PileRow>(),
                };
                if (!NoMain) input.Longitudinal.Add(new LongitudinalZoneRow(0, Mark, 0, end, Count, 25, Bundle));
                if (!NoSpiral) input.Spiral.Add(new SpiralZoneRow(0, Mark, 0, Cage, SpiralBar, Pitch));
                return input.Build();
            }
        }

        private static double Kg(PileSchedule schedule) => schedule.Types.Single().Bars.Sum(b => b.KgEach * b.PerPile);

        /// <summary>The one issue about <paramref name="field"/>: a Warning with the value typed and the one used.</summary>
        private static Issue Replaced(PileSchedule schedule, string field, string typed, string used)
        {
            Issue issue = Assert.Single(schedule.Issues, i => i.RuleId == PileRules.ValueImpossible);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Assert.Equal(field, issue.Data["field"]);
            Assert.Equal(typed, issue.Data["value"]);
            Assert.Equal(used, issue.Data["used"]);
            Assert.Empty(issue.Blocks);
            Assert.True(schedule.IsComplete, Expect.Describe(schedule));
            return issue;
        }

        [Fact]
        public void The_pile_of_the_spec_weighs_700_kg_and_twice_as_long_1397_7()
        {
            PileSchedule schedule = new Pile().Build();
            Assert.DoesNotContain(schedule.Issues, i => i.RuleId == PileRules.ValueImpossible);
            Assert.Equal(700.0, Kg(schedule), 1);
            Assert.Equal(1397.7, Kg(new Pile { Cage = 18000 }.Build()), 1);
        }

        [Fact]
        public void A_cover_over_its_range_is_used_as_typed()
        {
            PileSchedule schedule = new Pile { Cover = 510 }.Build();
            Replaced(schedule, PileTables.Cover, "510", "510");
            Assert.Equal(512.7, Kg(schedule), 1);
            Assert.Equal(8.9, schedule.Types[0].Zones[0].ClearSpacing.Value, 1);
        }

        [Fact]
        public void A_negative_cover_takes_the_projects()
        {
            PileSchedule schedule = new Pile { Cover = -5, ProjectCover = 100 }.Build();
            Replaced(schedule, PileTables.Cover, "-5", "100");
            Assert.Equal(700.0, Kg(schedule), 1);
        }

        [Fact]
        public void A_project_cover_that_is_none_leaves_out_the_types_that_take_it()
        {
            PileSchedule schedule = new Pile { Cover = null, ProjectCover = -5 }.Build();
            Assert.Equal(IssueSeverity.Warning, Expect.Single(schedule, PileRules.ValueImpossible).Severity);
            Assert.Empty(schedule.Types.Single().Bars);
            Assert.False(schedule.IsComplete);
        }

        [Fact]
        public void A_bottom_cover_refused_leaves_every_bar()
        {
            PileSchedule schedule = new Pile { BottomCover = -5 }.Build();
            Assert.Equal(IssueSeverity.Warning, Expect.Single(schedule, PileRules.ValueImpossible).Severity);
            Assert.Equal(700.0, Kg(schedule), 1);
        }

        [Theory]
        [InlineData(null, IssueSeverity.Info)]     // #1915: Piles holds no pile yet
        [InlineData(-3.0, IssueSeverity.Warning)]
        [InlineData(1.5, IssueSeverity.Warning)]
        public void A_number_of_piles_refused_gives_one_piles_bars_and_no_total(double? piles, IssueSeverity severity)
        {
            PileSchedule schedule = new Pile { Piles = piles }.Build();
            Assert.Equal(severity, Expect.Single(schedule, PileRules.ValueImpossible).Severity);
            Assert.Equal(700.0, Kg(schedule), 1);
            Assert.All(schedule.Types[0].Bars, b => Assert.Equal(0, b.Total));
        }

        [Fact]
        public void A_diameter_left_blank_leaves_out_its_type_alone()
        {
            var input = new Input();
            input.Types.Add(new PileTypeRow(1, "P2", Blank, 75, 12000, 1));
            PileSchedule alone = new Input().Build(), schedule = input.Build();
            Assert.Equal(IssueSeverity.Warning, Expect.Single(schedule, PileRules.ValueImpossible).Severity);
            Assert.Empty(Expect.Type(schedule, "P2").Bars);
            Assert.Equal(alone.Types[0].Bars.Select(b => (b.Mark, b.Length, b.PerPile)),
                         Expect.Type(schedule, "P1").Bars.Select(b => (b.Mark, b.Length, b.PerPile)));
        }

        [Fact]
        public void A_count_that_is_not_whole_goes_up()
        {
            PileSchedule schedule = new Pile { Count = 11.5 }.Build();
            Replaced(schedule, PileTables.Count, "11.5", "12");
            Assert.Equal(700.0, Kg(schedule), 1);
        }

        [Fact]
        public void Bars_per_bundle_that_do_not_divide_the_count_or_are_out_of_range_are_laid_single()
        {
            PileSchedule outside = new Pile { Bundle = 5 }.Build();
            Replaced(outside, PileTables.BarsPerBundle, "5", "1");
            Assert.Equal(700.0, Kg(outside), 1);

            PileSchedule uneven = new Pile { Count = 13, Bundle = 2 }.Build();
            Assert.Equal("2", Replaced(uneven, PileTables.Count, "13", "1").Data["bundle"]);
            Assert.Equal(Kg(new Pile { Count = 13 }.Build()), Kg(uneven), 6);
        }

        [Fact]
        public void A_bar_thinner_than_any_made_is_used_as_typed()
        {
            PileSchedule schedule = new Pile { SpiralBar = 3, LapSpiral = 48 }.Build();
            Replaced(schedule, PileTables.Bar, "3", "3");
            Assert.Equal(531.1, Kg(schedule), 1);
        }

        [Fact]
        public void A_spiral_bar_left_blank_leaves_out_the_spiral_alone()
        {
            PileSchedule schedule = new Pile { SpiralBar = Blank }.Build();
            Issue issue = Expect.Single(schedule, PileRules.ValueImpossible);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Expect.Blocks(issue, (OutputKind.SpiralBars, "P1"));
            Assert.False(schedule.Types[0].DrawingStops);
            Assert.Equal(6, Expect.Bars(schedule.Types[0], BarRole.Ring).Sum(b => b.PerPile));     // each 2,000 of 9,000, and the bottom
            Assert.Empty(Expect.Bars(schedule.Types[0], BarRole.Spiral));
            Assert.Equal(12, Expect.Bars(schedule.Types[0], BarRole.Longitudinal).Sum(b => b.PerPile));
        }

        [Fact]
        public void A_ring_spacing_of_0_leaves_out_the_rings_alone()
        {
            PileSchedule schedule = new Pile { Spacing = 0 }.Build();
            Assert.Equal(IssueSeverity.Warning, Expect.Single(schedule, PileRules.ValueImpossible).Severity);
            Assert.Equal(643.0, Kg(schedule), 1);
        }

        /// <summary>Bars with no room between them are the one stop: H12 turns 12 apart touch, and 12.5 apart do not.</summary>
        [Theory]
        [InlineData(12, true)]
        [InlineData(5, true)]
        [InlineData(12.5, false)]
        public void A_pitch_not_more_than_its_bar_is_the_error_that_is_left(double pitch, bool stops)
        {
            PileSchedule schedule = new Pile { Pitch = pitch }.Build();
            List<Issue> refused = schedule.Issues.Where(i => i.RuleId == PileRules.ValueImpossible).ToList();
            Assert.Equal(stops ? 1 : 0, refused.Count);
            if (stops) Assert.Equal(IssueSeverity.Error, refused[0].Severity);
        }

        [Fact]
        public void A_stock_length_off_the_step_is_cut_to_the_step_below()
        {
            PileSchedule schedule = new Pile { Cage = 18000, Stock = 11990 }.Build();
            Replaced(schedule, PileTables.StockLength, "11990", "11975");
            Assert.Equal(1397.7, Kg(schedule), 1);
            Assert.Equal(new[] { (11975, 12), (8525, 12) },
                         Expect.Bars(schedule.Types[0], BarRole.Longitudinal).Select(b => ((int)b.Length, b.PerPile)));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(40000)]
        public void A_stock_length_out_of_its_range_is_read_as_12_m(double stock)
        {
            PileSchedule schedule = new Pile { Cage = 18000, Stock = stock }.Build();
            Replaced(schedule, PileTables.StockLength, stock.ToString(CultureInfo.InvariantCulture), "12000");
            Assert.Equal(1397.7, Kg(schedule), 1);
        }

        [Fact]
        public void A_number_that_is_none_is_read_as_blank()
        {
            Replaced(new Pile { Embedment = -5 }.Build(), PileTables.Embedment, "-5", "blank");
            Replaced(new Pile { Projection = -5 }.Build(), PileTables.Projection, "-5", "0");
            Replaced(new Pile { Minimum = -5 }.Build(), PileTables.MinClearSpacing, "-5", "100");
            PileSchedule lap = new Pile { Cage = 18000, LapLong = -5 }.Build();
            Replaced(lap, PileTables.LapLongitudinal, "-5", "blank");
            Assert.Equal(1397.7, Kg(lap), 1);
        }

        [Theory]
        [InlineData(240, null, 1883.3)]
        [InlineData(480, "1500", 1397.7)]
        public void A_lap_of_half_a_stock_bar_is_used_until_no_bar_could_be_cut(double lap, string used, double kg)
        {
            PileSchedule schedule = new Pile { Cage = 18000, LapLong = lap }.Build();
            Issue tooLong = Expect.Single(schedule, PileRules.LapTooLong);
            Assert.Equal(IssueSeverity.Warning, tooLong.Severity);
            Assert.Equal(used, tooLong.Data.TryGetValue("used", out string value) ? value : null);
            Assert.Equal(kg, Kg(schedule), 1);
            if (used == null)
                Assert.Equal(new[] { (12000, 24), (7000, 12) },
                             Expect.Bars(schedule.Types[0], BarRole.Longitudinal).Select(b => ((int)b.Length, b.PerPile)));
        }

        /// <summary>A lap as long as the stock bar when blank too cannot be cut by any rule: those bars alone are left out.</summary>
        [Fact]
        public void Bars_no_lap_could_cut_are_left_out_alone()
        {
            PileSchedule schedule = new Pile { Stock = 1400, LapSpiral = 48 }.Build();
            Assert.Equal(IssueSeverity.Warning, schedule.Issues.First(i => i.RuleId == PileRules.LapTooLong).Severity);
            Assert.Equal(new[] { BarRole.Longitudinal }, schedule.Types[0].Blocked);
            Assert.NotEmpty(Expect.Bars(schedule.Types[0], BarRole.Spiral));
        }

        [Fact]
        public void A_lap_under_300_mm_is_used_as_typed()
        {
            PileSchedule schedule = new Pile { LapSpiral = 20 }.Build();
            Assert.Equal(IssueSeverity.Warning, Expect.Single(schedule, PileRules.LapTooShort).Severity);
            Assert.Equal(695.2, Kg(schedule), 1);
        }

        [Fact]
        public void A_ring_longer_than_a_stock_bar_is_made_at_its_length()
        {
            PileSchedule schedule = new Pile { Diameter = 4200 }.Build();
            Assert.Equal(IssueSeverity.Warning, Expect.Single(schedule, PileRules.RingLongerThanStock).Severity);
            ScheduleBar ring = Assert.Single(Expect.Bars(schedule.Types[0], BarRole.Ring));
            Assert.Equal((13275, 6), ((int)ring.Length, ring.PerPile));
        }

        /// <summary>
        /// Two H32 with laps of 1,920 need 3 × 2,496 in a stock bar less a lap; 6 m leaves 4,080. They lap at one level.
        /// </summary>
        [Fact]
        public void A_bundle_whose_stagger_does_not_fit_laps_at_one_level()
        {
            var input = new Input { Preferences = Input.With(stock: 6000, lapLong: 60) };
            input.Longitudinal = new List<LongitudinalZoneRow> { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 32, 2) };
            PileSchedule schedule = input.Build();
            Assert.Equal(IssueSeverity.Warning, Expect.Single(schedule, PileRules.LapTooLong).Severity);
            var single = new Input { Preferences = Input.With(stock: 6000, lapLong: 60) }.WithLongitudinal(0, 12000, 16, 32);
            Assert.Equal(Expect.Bars(single.Build().Types[0], BarRole.Longitudinal).Select(b => (b.Length, b.PerPile)),
                         Expect.Bars(schedule.Types[0], BarRole.Longitudinal).Select(b => (b.Length, b.PerPile)));
        }

        /// <summary>
        /// Bars that only touch stop the drawings too, and S-01 says why where the project asks for no clear spacing (#1906):
        /// six H32 bars side by side on a circle of 3 x 32 = 96, one of each line or, at the lap in 18 m, three pairs.
        /// </summary>
        [Theory]
        [InlineData(9000, 6, LapClearSpacing.PairAsOneBar)]
        [InlineData(18000, 3, LapClearSpacing.PairAsOneBar)]
        [InlineData(18000, 3, LapClearSpacing.EachBarAlone)]
        public void Bars_that_only_touch_stop_the_drawings_with_a_finding_at_a_minimum_of_0(double cage, double count, LapClearSpacing by)
        {
            var input = new Input { Preferences = Input.With(minimum: 0, lapSpacing: by) }.WithLongitudinal(0, cage, count, 32);
            input.Types[0] = new PileTypeRow(0, "P1", 96 + 2 * 75 + 2 * 10, 75, cage, 1);
            input.Spiral[0] = new SpiralZoneRow(0, "P1", 0, cage, 10, 150);
            input.Rings.Clear();
            input.Piles.Clear();

            PileSchedule schedule = input.Build();

            Issue touching = Expect.Single(schedule, PileRules.ClearSpacing);
            Assert.Equal(IssueSeverity.Error, touching.Severity);
            Assert.Equal(0, double.Parse(touching.Data["clear"], CultureInfo.InvariantCulture), 6);
            Assert.True(schedule.Types[0].BarsCollide);
            Assert.True(schedule.Types[0].DrawingStops);
        }

        /// <summary>
        /// The stop at a lap goes by the real bars, a lapped pair side by side, also where the setting counts each bar alone
        /// (#1906): 24 H32 lap 24 H16 inside 460. A pair is 48 wide and there is room; 48 bars of 32 spread evenly have none.
        /// </summary>
        [Fact]
        public void A_lap_with_no_room_for_each_bar_alone_warns_and_is_drawn_where_the_pairs_have_room()
        {
            var input = new Input { Preferences = Input.With(minimum: 0, lapSpacing: LapClearSpacing.EachBarAlone) }
                .WithLongitudinal(0, 6000, 24, 32, 6000, 12000, 24, 16);
            input.Types[0] = new PileTypeRow(0, "P1", 460 + 2 * 75 + 2 * 10, 75, 12000, 1);
            input.Rings.Clear();
            input.Piles.Clear();

            PileSchedule schedule = input.Build();

            Issue lap = Expect.Single(schedule, PileRules.ClearSpacing);
            Assert.Equal((IssueSeverity.Warning, "bars", "48"), (lap.Severity, lap.Data["lap"], lap.Data["count"]));
            Assert.Equal((460 - 32) * Math.Sin(Math.PI / 48) - 32, double.Parse(lap.Data["clear"], CultureInfo.InvariantCulture), 6);
            Assert.False(schedule.Types[0].BarsCollide);
            Assert.False(schedule.Types[0].DrawingStops);
        }

        /// <summary>The spec's stop: Ø600 with 24 H32 has 12.9 mm between bars, and −19.1 where a pair laps in 18 m.</summary>
        [Theory]
        [InlineData(9000, false)]
        [InlineData(18000, true)]
        public void Bars_that_run_into_each_other_are_the_one_stop_and_stay_in_the_schedule(double cage, bool collide)
        {
            var input = new Input
            {
                Preferences = new PilePreferences(12000, Blank, Blank, Blank, 100),
                Types = new List<PileTypeRow> { new PileTypeRow(0, "P1", 600, 100, cage, 1) },
                Longitudinal = new List<LongitudinalZoneRow> { new LongitudinalZoneRow(0, "P1", 0, cage, 24, 32) },
                Spiral = new List<SpiralZoneRow> { new SpiralZoneRow(0, "P1", 0, cage, 12, 150) },
                Rings = new List<RingZoneRow>(),
                Piles = new List<PileRow>(),
            };
            PileSchedule schedule = input.Build();
            Assert.Equal(collide, schedule.Types[0].BarsCollide);
            Assert.Equal(collide, schedule.Issues.Any(i => i.RuleId == PileRules.ClearSpacing && i.Severity == IssueSeverity.Error));
            Assert.NotEmpty(Expect.Bars(schedule.Types[0], BarRole.Longitudinal));
        }

        [Fact]
        public void A_zone_past_the_cages_end_counts_its_whole_length()
        {
            PileSchedule schedule = new Pile { To = 9500 }.Build();
            Issue beyond = Expect.Single(schedule, PileRules.ZonesDoNotCover);
            Assert.Equal((IssueSeverity.Warning, "beyond", "9000", "9500"),
                         (beyond.Severity, beyond.Data["problem"], beyond.Data["from"], beyond.Data["to"]));
            Assert.Equal(9500, schedule.Types[0].LongitudinalZones.Single().To);
            Assert.Equal(723.1, Kg(schedule), 1);
        }

        [Fact]
        public void With_no_spiral_the_main_bars_and_the_rings_are_still_made()
        {
            PileSchedule schedule = new Pile { NoSpiral = true }.Build();
            Assert.Equal(IssueSeverity.Warning, Expect.Single(schedule, PileRules.NoZones).Severity);
            Assert.Equal(new[] { BarRole.Longitudinal, BarRole.Ring }, schedule.Types[0].Bars.Select(b => b.Role).Distinct());
            Assert.Equal(1000, schedule.Types[0].SpiralInsideDiameter);     // 1200 less two covers, and no spiral bar
        }

        [Fact]
        public void With_no_main_bars_the_spiral_is_still_made()
        {
            PileSchedule schedule = new Pile { NoMain = true }.Build();
            Assert.Equal(IssueSeverity.Warning, Expect.Single(schedule, PileRules.NoZones).Severity);
            Assert.Equal(new[] { BarRole.Spiral }, schedule.Types[0].Bars.Select(b => b.Role).Distinct());
        }

        /// <summary>#1886: a type with no zones in any table is not finished, not wrong; one zone, even a ring's, makes the rest missing.</summary>
        [Theory]
        [InlineData(false, IssueSeverity.Info)]
        [InlineData(true, IssueSeverity.Warning)]
        public void A_type_with_no_zones_at_all_is_information_and_with_one_a_warning(bool ring, IssueSeverity severity)
        {
            var input = new Input();
            input.Longitudinal.Clear();
            input.Spiral.Clear();
            if (!ring) input.Rings.Clear();

            PileSchedule schedule = input.Build();

            List<Issue> none = schedule.Issues.Where(i => i.RuleId == PileRules.NoZones).ToList();
            Assert.Equal(new[] { ("longitudinal", severity), ("spiral", severity) }, none.Select(i => (i.Data["role"], i.Severity)));
            // The bars stay blocked, as before.
            Expect.Blocks(none[0], (OutputKind.LongitudinalBars, "P1"), (OutputKind.RingBars, "P1"));
            Expect.Blocks(none[1], (OutputKind.SpiralBars, "P1"));
            Assert.Empty(Expect.Type(schedule, "P1").Bars);
        }

        /// <summary>
        /// The coordinator on #1915: a blank count is not wrong while Piles holds no pile, zones or not; once it holds one that
        /// names another type, or none, this type was missed. A count typed wrong always warns.
        /// </summary>
        [Theory]
        [InlineData(false, null, null, IssueSeverity.Info)]
        [InlineData(true, null, null, IssueSeverity.Info)]
        [InlineData(true, null, "P9", IssueSeverity.Warning)]
        [InlineData(false, null, "", IssueSeverity.Warning)]
        [InlineData(false, 2.5, null, IssueSeverity.Warning)]
        public void A_blank_pile_count_is_information_until_Piles_holds_a_pile(bool ring, double? count, string pileOf, IssueSeverity severity)
        {
            var input = new Input();
            input.Types[0] = new PileTypeRow(0, "P1", 1000, 75, 12000, count);
            input.Piles.Clear();
            if (pileOf != null) input.Piles.Add(new PileRow(0, "A1", pileOf, null, null, null, null));
            input.Longitudinal.Clear();
            input.Spiral.Clear();
            if (!ring) input.Rings.Clear();

            Issue issue = Expect.Single(input.Build(), PileRules.ValueImpossible);
            Expect.Cell(issue.Cells.Single(), PileTables.Types, 0, PileTables.PileCount);
            Assert.Equal(severity, issue.Severity);
        }

        /// <summary>A pitch or a ring spacing no more than its bar: the turns run into each other. The drawing stops; the bars stay listed.</summary>
        [Theory]
        [InlineData(10, 2000, PileTables.Pitch)]
        [InlineData(150, 20, PileTables.Spacing)]
        public void Turns_that_run_into_each_other_stop_the_drawing_and_stay_in_the_schedule(double pitch, double spacing, string column)
        {
            PileSchedule schedule = new Pile { Pitch = pitch, Spacing = spacing }.Build();
            Issue issue = Expect.Single(schedule, PileRules.ValueImpossible);
            Assert.Equal((IssueSeverity.Error, column), (issue.Severity, issue.Data["field"]));
            Assert.Empty(issue.Blocks);
            Assert.True(schedule.Types[0].BarsCollide);
            Assert.True(schedule.Types[0].DrawingStops);
            Assert.False(schedule.IsComplete);
            Assert.Equal(new[] { BarRole.Longitudinal, BarRole.Spiral, BarRole.Ring }, schedule.Types[0].Bars.Select(b => b.Role).Distinct());
        }

        /// <summary>
        /// Main bars that run into each other stop the drawing where they have no lap too: 36 H32 inside 376 mm, in a cage
        /// shorter than its stock bar.
        /// </summary>
        [Fact]
        public void Main_bars_that_run_into_each_other_away_from_a_lap_stop_the_drawing()
        {
            var input = new Input();
            input.Types.Clear();
            input.Types.Add(new PileTypeRow(0, "P1", 600, 100, 9000, 1));
            input.WithLongitudinal(0, 9000, 36, 32);
            input.Spiral.Clear();
            input.Spiral.Add(new SpiralZoneRow(0, "P1", 0, 9000, 12, 150));
            input.Rings.Clear();
            input.Rings.Add(new RingZoneRow(0, "P1", 0, 9000, 16, 3000));

            PileTypeSchedule type = input.Build().Types[0];

            Assert.Empty(type.Laps);
            Assert.True(type.BarsCollide);
            Assert.True(type.DrawingStops);
        }

        /// <summary>
        /// H12 at 150 typed in metres, 0.012 at 0.15 (#1902): a pitch over its bar, but under 1 mm, would wind 59,500 turns in the
        /// 9 m cage. The spiral is left out, and the rest is made. The least is 1 mm however thin the bar.
        /// </summary>
        [Theory]
        [InlineData(0.012, 0.15, false)]
        [InlineData(0.5, 0.999, false)]
        [InlineData(0.5, 1, true)]
        [InlineData(4, 5, true)]
        public void A_pitch_over_its_bar_and_under_1_mm_leaves_out_the_spiral(double bar, double pitch, bool wound)
        {
            PileSchedule schedule = new Pile { SpiralBar = bar, Pitch = pitch }.Build();
            PileTypeSchedule type = schedule.Types[0];
            List<Issue> refused = schedule.Issues.Where(i => i.RuleId == PileRules.ValueImpossible && i.Data["field"] == PileTables.Pitch).ToList();

            Assert.Equal(wound, refused.Count == 0);
            Assert.Equal(wound, Expect.Bars(type, BarRole.Spiral).Any());
            Assert.Equal(new[] { BarRole.Longitudinal, BarRole.Ring }, type.Bars.Select(b => b.Role).Distinct().Where(r => r != BarRole.Spiral));
            Assert.True((type.Zones.Single(z => z.Table == PileTables.Spiral).Turns ?? 0) <= 9000);     // no more than one a mm of the cage
            if (wound) return;
            Issue issue = Assert.Single(refused);
            Expect.Blocks(issue, (OutputKind.SpiralBars, "P1"));
            Assert.Equal((IssueSeverity.Warning, "1", "2000", false), (issue.Severity, issue.Data["min"], issue.Data["max"], issue.Data.ContainsKey("above")));
            Assert.False(type.BarsCollide);
        }

        /// <summary>With a bar that is blank or refused, no bar can give the pitch its least: it is the 1 mm, and 1 is allowed.</summary>
        [Theory]
        [InlineData(Blank, 0.5)]
        [InlineData(Blank, 3000)]
        [InlineData(-12, 0.5)]
        [InlineData(-12, 3000)]
        public void A_pitch_beside_a_bar_with_no_size_is_held_to_1_mm(double bar, double pitch)
        {
            PileSchedule schedule = new Pile { SpiralBar = bar, Pitch = pitch }.Build();
            Issue issue = Assert.Single(schedule.Issues, i => i.RuleId == PileRules.ValueImpossible && i.Data["field"] == PileTables.Pitch);
            Assert.Equal((IssueSeverity.Warning, "1", "2000", false), (issue.Severity, issue.Data["min"], issue.Data["max"], issue.Data.ContainsKey("above")));
        }

        /// <summary>The rings' spacing has the same least: H20 at 150 typed in metres (#1902).</summary>
        [Fact]
        public void A_spacing_over_its_bar_and_under_1_mm_leaves_out_the_rings()
        {
            var input = new Input();
            input.Rings[0] = new RingZoneRow(0, "P1", 0, 12000, 0.02, 0.15);
            PileSchedule schedule = input.Build();
            Issue issue = Assert.Single(schedule.Issues, i => i.RuleId == PileRules.ValueImpossible && i.Data["field"] == PileTables.Spacing);

            Expect.Blocks(issue, (OutputKind.RingBars, "P1"));
            Assert.Equal((IssueSeverity.Warning, "1"), (issue.Severity, issue.Data["min"]));
            Assert.Empty(schedule.Types[0].Rings);
            Assert.NotEmpty(Expect.Bars(schedule.Types[0], BarRole.Spiral));
        }

        /// <summary>A pitch that is not more than its bar keeps its own finding, which names the bar, however thin that is.</summary>
        [Fact]
        public void A_pitch_not_more_than_a_bar_under_1_mm_still_names_the_bar()
        {
            PileSchedule schedule = new Pile { SpiralBar = 0.5, Pitch = 0.3 }.Build();
            Issue issue = Assert.Single(schedule.Issues, i => i.RuleId == PileRules.ValueImpossible && i.Data["field"] == PileTables.Pitch);
            Assert.Equal((IssueSeverity.Error, "0.5"), (issue.Severity, issue.Data["min"]));
            Expect.Blocks(issue, (OutputKind.SpiralBars, "P1"));
        }

        /// <summary>A spacing under 1 mm would lay rings without end: no rings, and the rest is made.</summary>
        [Fact]
        public void A_spacing_under_1_mm_leaves_out_the_rings()
        {
            PileSchedule schedule = new Pile { Spacing = 0.0001 }.Build();
            Expect.Blocks(Expect.Single(schedule, PileRules.ValueImpossible), (OutputKind.RingBars, "P1"));
            Assert.True(schedule.Types[0].DrawingStops);
            Assert.Empty(Expect.Bars(schedule.Types[0], BarRole.Ring));
        }

        [Fact]
        public void A_zone_wholly_past_the_cage_and_its_lap_are_kept()
        {
            var schedule = new Input().WithLongitudinal(0, 12000, 16, 25, 12000, 14000, 16, 20).Build();
            Assert.Equal(IssueSeverity.Warning, Expect.Single(schedule, PileRules.ZonesDoNotCover).Severity);
            Assert.All(schedule.Types[0].Lines, line =>
            {
                Assert.Contains(line.Bars, b => b.Bar == 25 && b.To > 12000);
                Assert.Contains(line.Bars, b => b.Bar == 20 && b.From == 12000 && b.To == 14000);
            });
        }

        [Fact]
        public void A_zone_wholly_past_the_cage_still_has_its_values_checked()
        {
            var schedule = new Input().WithLongitudinal(0, 12000, 16, 20, 12000, 14000, 7.5, Blank).Build();
            Assert.Contains(schedule.Issues, i => i.Data.TryGetValue("field", out string field) && field == PileTables.Bar);
            Assert.Contains(schedule.Issues, i => i.Data.TryGetValue("field", out string field) && field == PileTables.Count);
        }

        /// <summary>One main bar size left blank: the rings sit inside the other, which is known.</summary>
        [Fact]
        public void One_main_bar_of_two_left_blank_keeps_the_rings()
        {
            PileTypeSchedule type = new Input().WithLongitudinal(0, 6000, 16, 25, 6000, 12000, 16, Blank).Build().Types[0];
            Assert.Equal(new[] { BarRole.Longitudinal }, type.Blocked);
            Assert.NotEmpty(Expect.Bars(type, BarRole.Ring));
        }

        /// <summary>A cage typed in metres holds no spiral turn and no ring, the first standing 75 mm down: the schedule says so.</summary>
        [Fact]
        public void A_cage_too_shallow_for_a_spiral_or_a_ring_says_that_none_is_made()
        {
            PileSchedule schedule = new Pile { Cage = 9 }.Build();
            List<Issue> none = schedule.Issues.Where(i => i.RuleId == PileRules.NoZones).ToList();
            Assert.Equal(new[] { "spiral", "ring" }, none.Select(i => i.Data["role"]));
            Assert.All(none, i => Assert.Equal((IssueSeverity.Warning, "9", "75"), (i.Severity, i.Data["cage"], i.Data["first"])));
            Assert.Equal(new[] { OutputKind.SpiralBars, OutputKind.RingBars }, none.Select(i => Assert.Single(i.Blocks).Kind));
            Assert.False(schedule.IsComplete);
            Assert.False(schedule.Types[0].DrawingStops);
            ScheduleBar bar = Assert.Single(schedule.Types[0].Bars);
            Assert.Equal((12, 1025), (bar.PerPile, bar.Length));     // 9 and the 40 bars above the cut-off, up to 25 mm
        }

        /// <summary>A cage shorter than the pile is wide was likely typed in metres: a Warning, whatever its zones say, and nothing left out.</summary>
        [Theory]
        [InlineData(9, 9000, true)]
        [InlineData(9, 9, true)]
        [InlineData(1199, 1199, true)]
        [InlineData(1200, 1200, false)]
        [InlineData(9000, 9000, false)]
        public void A_cage_shorter_than_the_diameter_warns(double cage, double to, bool warns)
        {
            PileSchedule schedule = new Pile { Cage = cage, To = to }.Build();
            List<Issue> found = schedule.Issues.Where(i => i.RuleId == PileRules.CageShorterThanDiameter).ToList();
            Assert.Equal(warns ? 1 : 0, found.Count);
            if (!warns) return;
            Assert.Equal(IssueSeverity.Warning, found[0].Severity);
            Assert.Equal((cage.ToString(System.Globalization.CultureInfo.InvariantCulture), "1200"), (found[0].Data["cage"], found[0].Data["diameter"]));
            Assert.Empty(found[0].Blocks);
            Expect.Cell(found[0].Cells[0], PileTables.Types, 0, PileTables.CageLength);
        }

        /// <summary>With no cage length there is no pile to draw, so the drawing stops; the bars do not collide.</summary>
        [Theory]
        [InlineData(Blank)]
        [InlineData(0)]
        [InlineData(250000)]
        public void A_cage_length_that_cannot_be_used_stops_the_drawing(double cage)
        {
            PileTypeSchedule type = new Pile { Cage = cage, To = 9000 }.Build().Types[0];
            Assert.True(type.DrawingStops);
            Assert.False(type.BarsCollide);
        }

        /// <summary>With no spiral the cover is the main bars'.</summary>
        [Theory]
        [InlineData(false, "COVER TO THE SPIRAL: 100 mm.")]
        [InlineData(true, "COVER TO THE MAIN BARS: 100 mm.")]
        public void The_cover_note_names_the_outermost_bars_there_are(bool noSpiral, string note)
        {
            PileSchedule schedule = new Pile { NoSpiral = noSpiral }.Build();
            Assert.Contains(note, SheetNotes.Lines(schedule.Types[0], schedule.Preferences, new string[0]));
        }

        /// <summary>A type with neither main bars nor a spiral has no cover to name and nothing to cut (#1904).</summary>
        [Theory]
        [InlineData(true, false, 1, 1)]
        [InlineData(false, true, 1, 1)]
        [InlineData(true, true, 0, 0)]
        public void The_notes_name_no_cover_and_no_cutting_without_bars(bool noMain, bool noSpiral, int cover, int cutting)
        {
            PileSchedule schedule = new Pile { NoMain = noMain, NoSpiral = noSpiral }.Build();
            Assert.Equal(cover == 0, schedule.Types[0].Bars.Count == 0);
            IReadOnlyList<string> notes = SheetNotes.Lines(schedule.Types[0], schedule.Preferences, new string[0]);
            Assert.Equal((cover, cutting), (notes.Count(n => n.StartsWith("COVER TO ", StringComparison.Ordinal)),
                                            notes.Count(n => n.StartsWith("BARS ARE CUT FROM ", StringComparison.Ordinal))));
        }

        /// <summary>K-01 names the bar size its lap is of: with H32 over H40, both too long, it is the H40's (#1904).</summary>
        [Fact]
        public void A_lap_too_long_names_its_bar_size()
        {
            var input = new Input { Preferences = Input.With(lapLong: 200) };
            input.Longitudinal.Clear();
            input.Longitudinal.Add(new LongitudinalZoneRow(0, "P1", 0, 6000, 16, 32));
            input.Longitudinal.Add(new LongitudinalZoneRow(1, "P1", 6000, 12000, 16, 40));
            Issue lap = Expect.Single(input.Build(), PileRules.LapTooLong);
            Assert.Equal(("40", "8000"), (lap.Data["bar"], lap.Data["lap"]));
        }

        [Fact]
        public void A_mark_given_twice_is_the_first_rows()
        {
            var input = new Input();
            input.Types.Add(new PileTypeRow(1, "p1", 1500, 75, 12000, 1));
            PileSchedule schedule = input.Build();
            Assert.Equal(IssueSeverity.Warning, Expect.Single(schedule, PileRules.TypeMarkRepeated).Severity);
            Assert.Equal(1000, Assert.Single(schedule.Types).Row.Diameter);
            Assert.True(schedule.Types[0].Bars.Count > 0);
        }

        [Fact]
        public void A_row_without_a_mark_and_one_of_an_unknown_type_leave_the_rest()
        {
            var input = new Input();
            input.Types.Add(new PileTypeRow(1, " ", 1500, 75, 12000, 1));
            input.Longitudinal.Add(new LongitudinalZoneRow(1, "P9", 0, 12000, 16, 20));
            PileSchedule schedule = input.Build();
            Assert.Equal(IssueSeverity.Warning, Expect.Single(schedule, PileRules.TypeWithoutMark).Severity);
            Assert.Equal(IssueSeverity.Warning, Expect.Single(schedule, PileRules.UnknownType).Severity);
            Assert.Equal(new Input().Build().Types[0].Bars.Count, schedule.Types[0].Bars.Count);
        }

        [Fact]
        public void A_type_row_without_a_mark_leaves_the_schedule_incomplete()
        {
            var input = new Input();
            input.Types.Add(new PileTypeRow(1, " ", 1500, 75, 12000, 1));
            PileSchedule schedule = input.Build();
            Assert.Equal(new[] { PileRules.TypeWithoutMark }, schedule.Issues.Select(i => i.RuleId));
            Assert.False(schedule.IsComplete);
        }

        [Fact]
        public void A_mark_too_long_for_a_cell_is_scheduled_and_its_bars_marks_are_cut_to_fit()
        {
            string mark = new string('P', PileMarks.MaxLength + 5);
            PileSchedule schedule = new Pile { Mark = mark }.Build();
            Assert.Equal(IssueSeverity.Warning, Expect.Single(schedule, PileRules.TypeMarkTooLong).Severity);
            Assert.Equal(mark, schedule.Types[0].Mark);
            Assert.All(schedule.Types[0].Bars, b => Assert.True(b.Mark.Length <= PileMarks.MaxLength + 8));
            Assert.Equal(700.0, Kg(schedule), 1);
        }
    }
}
