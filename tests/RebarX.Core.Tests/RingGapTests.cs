using System.Linq;
using mbi.rebarx.core;
using RebarX.Core.Tests.Support;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>
    /// Z-09 (#2470): the owner's choice of 2026-12-28. It warns where a gap between rings is wider than the Spacing typed, or where all of a
    /// zone's gaps changed. Each case that stays silent has a test by its name. The pile: an 18 m cage, its first ring 75 mm down.
    /// </summary>
    public class RingGapTests
    {
        private const RingDistribution Bottom = RingDistribution.FromTopWithBottomRing, Even = RingDistribution.EvenWithBothEnds, Top = RingDistribution.FromTop;

        // ---- Silent ----

        [Fact]
        public void Silent_a_shorter_last_gap_above_the_bottom_ring()
        {
            PileSchedule schedule = Build(Bottom, (0, 18000, 2000));
            Expect.Only(schedule);
            Assert.Equal(new[] { 2000.0, 2000, 2000, 2000, 2000, 2000, 2000, 2000, 1925 }, Gaps(schedule));
        }

        [Fact]
        public void Silent_a_shorter_last_gap_in_each_of_several_zones()
        {
            PileSchedule schedule = Build(Bottom, (0, 9000, 2000), (9000, 18000, 2500));
            Expect.Only(schedule);
            Assert.Equal(new[] { 2000.0, 2000, 2000, 2000, 925, 2500, 2500, 2500, 1500 }, Gaps(schedule));
        }

        [Fact]
        public void Silent_from_top_alone_which_leaves_the_bottom_of_the_zone_without_a_ring()
        {
            PileSchedule schedule = Build(Top, (0, 18000, 2000));
            Expect.Only(schedule);
            Assert.Equal(16075.0, Levels(schedule).Last());         // 1,925 above the bottom
        }

        [Fact]
        public void Silent_a_shorter_gap_from_a_zone_from_top_to_the_next()
        {
            PileSchedule schedule = Build(Top, (0, 9000, 2000), (9000, 18000, 3000));
            Expect.Only(schedule);
            Assert.Equal(new[] { 2000.0, 2000, 2000, 2000, 925, 3000, 3000, 3000 }, Gaps(schedule));
        }

        [Fact]
        public void Silent_even_rings_where_the_spacing_divides_the_zone()
        {
            PileSchedule schedule = Build(Even, (0, 18000, 3585));
            Expect.Only(schedule);
            Assert.Equal(new[] { 3585.0, 3585, 3585, 3585, 3585 }, Gaps(schedule));
        }

        [Fact]
        public void Silent_a_zone_with_one_ring_and_no_gap()
        {
            PileSchedule schedule = Build(Top, (0, 1500, 2000), (1500, 18000, 2000));
            Expect.Only(schedule);
            Assert.Equal(1425.0, Gaps(schedule).First());           // from the one ring to the next zone's first
        }

        [Fact]
        public void Silent_a_last_gap_cut_short_at_the_toe_which_Z_06_tells()
        {
            Input input = Of(Bottom, (0, 18000, 2000));
            input.Piles[0] = new PileRow(0, "A1", "P1", 1000.0, 2000.0, -2.5, -20.5);
            input.Piles[1] = new PileRow(1, "A2", "P1", 1003.6, 2000.0, -2.5, -20.5);
            input.Preferences = new PilePreferences(18000, 40, 60, 40, 100, maxLiftedCageLength: Input.AnyCage);
            PileSchedule schedule = input.Build();
            Expect.Only(schedule, PileRules.TransverseAboveToe);
            Assert.Equal(1850.0, Gaps(schedule).Last());
        }

        private static PileSchedule Every(RingDistribution option, params (double From, double To, double Spacing)[] zones)
        {
            Input input = Of(option, zones);
            input.Preferences = new PilePreferences(18000, 40, 60, 40, 100, ringDistribution: option,
                maxLiftedCageLength: Input.AnyCage, everyRingGap: true);
            return input.Build();
        }

        [Fact]
        public void Every_difference_includes_the_bottom_ring()
        {
            var schedule = Every(Bottom, (0, 18000, 2000));
            Expect.Only(schedule, "Z-12");
            var issue = Expect.Single(schedule, "Z-12");
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Assert.Equal(PileTables.Spacing, Assert.Single(issue.Cells).Column);
            Assert.Equal(("P1", Bottom.ToString(), "1", "0", "18000", "2000", "1925"),
                (issue.Data["type"], issue.Data["option"], issue.Data["zones"], issue.Data["from1"],
                 issue.Data["to1"], issue.Data["spacing1"], issue.Data["used1"]));
        }

        [Fact]
        public void Every_difference_groups_zones_by_type()
        {
            var schedule = Every(Bottom, (0, 9000, 2000), (9000, 18000, 2500));
            Expect.Only(schedule, "Z-12");
            var issue = Expect.Single(schedule, "Z-12");
            Assert.Equal(new[] { 0, 1 }, issue.Cells.Select(c => c.Row));
            Assert.Equal(("2", "925", "1500"), (issue.Data["zones"], issue.Data["used1"], issue.Data["used2"]));
        }

        [Fact]
        public void From_top_counts_only_real_gaps_in_the_zone_they_start_in()
        {
            Expect.Only(Every(Top, (0, 18000, 2000)));
            var schedule = Every(Top, (0, 9000, 2000), (9000, 18000, 2500));
            Expect.Only(schedule, "Z-12");
            var issue = Expect.Single(schedule, "Z-12");
            Assert.Equal(0, Assert.Single(issue.Cells).Row);
            Assert.Equal("925", issue.Data["used1"]);
        }

        [Fact]
        public void Every_difference_skips_matching_and_already_reported_zones()
        {
            Told(Every(Even, (0, 18000, 2000)), (0, 1991.667));
            Expect.Only(Every(Even, (0, 18000, 3585)));
            var schedule = Every(Bottom, (0, 1575, 2000), (1575, 18000, 3000));
            Expect.Only(schedule, "Z-09", "Z-12");
            Assert.Equal(0, Assert.Single(Expect.Single(schedule, "Z-09").Cells).Row);
            Assert.Equal(1, Assert.Single(Expect.Single(schedule, "Z-12").Cells).Row);
        }

        /// <summary>The one ring's gap runs to the next zone's first ring.</summary>
        [Fact]
        public void Every_difference_includes_a_zone_with_one_ring()
        {
            var schedule = Every(Top, (0, 1500, 2000), (1500, 18000, 2000));
            Expect.Only(schedule, "Z-12");
            var issue = Expect.Single(schedule, "Z-12");
            Assert.Equal(0, Assert.Single(issue.Cells).Row);
            Assert.Equal("1425", issue.Data["used1"]);

            schedule = Every(Top, (0, 9000, 2000), (9000, 10500, 2000), (10500, 18000, 2500));
            Expect.Only(schedule, "Z-12");
            issue = Expect.Single(schedule, "Z-12");
            Assert.Equal(new[] { 0, 1 }, issue.Cells.Select(c => c.Row));
            Assert.Equal(("925", "1500"), (issue.Data["used1"], issue.Data["used2"]));
        }

        /// <summary>The middle zone's 40 mm rings have no room, so nothing stands between 8,075 and the last zone: no zone made that gap.</summary>
        [Theory]
        [InlineData(Top, null)]
        [InlineData(Bottom, "925")]
        public void A_gap_across_a_zone_left_out_is_no_zones_last_gap(RingDistribution option, string used)
        {
            Input input = Of(option, (0, 9000, 2000), (9000, 12000, 1000), (12000, 18000, 2000));
            input.Preferences = new PilePreferences(18000, 40, 60, 40, 100, ringDistribution: option,
                maxLiftedCageLength: Input.AnyCage, everyRingGap: true);
            input.Types[0] = new PileTypeRow(0, "P1", 240, 75, 18000, 2);
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 18000, 4, 20);
            for (int i = 0; i < 3; i++)
                input.Rings[i] = new RingZoneRow(i, "P1", input.Rings[i].From, input.Rings[i].To, i == 1 ? 40 : 10, input.Rings[i].Spacing);
            PileSchedule schedule = input.Build();
            Expect.Single(schedule, PileRules.NoRoom);
            Assert.Equal(used == null ? new string[0] : new[] { used },
                schedule.Issues.Where(i => i.RuleId == "Z-12").Select(i => i.Data["used1"]));
        }

        // ---- Told ----

        [Fact]
        public void Told_even_rings_since_every_gap_changes()
        {
            PileSchedule schedule = Build(Even, (0, 18000, 2000));
            Told(schedule, (0, 1991.667));
            Assert.All(Gaps(schedule), gap => Assert.Equal(1991.667, gap, 3));
        }

        [Fact]
        public void Told_only_the_zones_whose_every_gap_changed()
        {
            Told(Build(Even, (0, 9000, 2000), (9000, 18000, 1500)), (0, 1785));
            Told(Build(Bottom, (0, 9000, 2000), (9000, 10000, 2000), (10000, 18000, 2200)), (1, 1000));
        }

        /// <summary>Its one gap is all it has, so the whole zone changed.</summary>
        [Theory]
        [InlineData(RingDistribution.FromTopWithBottomRing)]
        [InlineData(RingDistribution.EvenWithBothEnds)]
        public void Told_a_zone_shorter_than_its_spacing(RingDistribution option)
            => Told(Build(option, (0, 1575, 2000), (1575, 18000, 3285)), (0, 1500));

        /// <summary>No option leaves a gap wider than the Spacing, so Z-09's other cause has no case today: Expect.ZonesAgree holds it on every pile.</summary>
        [Fact]
        public void No_option_leaves_a_gap_wider_than_typed()
        {
            foreach (RingDistribution option in new[] { Bottom, Even, Top })
                for (double joint = 100; joint < 18000; joint += 700)
                {
                    PileSchedule schedule = Build(option, (0, joint, 2000), (joint, 18000, 3000));
                    double[] at = Levels(schedule);
                    for (int i = 1; i < at.Length; i++)
                        Assert.True(at[i] - at[i - 1] <= (at[i - 1] < joint - 0.001 ? 2000 : 3000) + 0.001, option + " " + joint + ": " + at[i - 1] + " to " + at[i]);
                }
        }

        // ---- The ring left out at the cage's end (#298) ----

        /// <summary>The cage here is 18 m, so the spacing leaves the rest: the owner's rule keeps each gap as typed and tells the room at the ends.</summary>
        [Theory]
        [InlineData(2200, true, 9, "200", "200")]           // 400 left, shared
        [InlineData(1790, true, 11, "75", "25")]            // 100 left: the first ring stays at 75
        [InlineData(1790, false, 11, "50", "50")]
        [InlineData(5000, true, 5, null, null)]             // 3,000 left, over half
        [InlineData(1800, true, 11, null, null)]            // ten whole spacings, but not under 75
        [InlineData(2400, true, 9, null, null)]             // 1,200 left: half a spacing exactly
        public void The_cages_last_ring_is_left_out_where_little_is_left(double spacing, bool below, int rings, string top, string bottom)
        {
            Input input = Of(Bottom, (0, 18000, spacing));
            input.Preferences = new PilePreferences(18000, 40, 60, 40, 100, maxLiftedCageLength: Input.AnyCage, transverseBelowHead: below);
            PileSchedule schedule = input.Build();
            Assert.Equal(rings, Levels(schedule).Length);
            if (top == null)
            {
                Assert.DoesNotContain(schedule.Issues, i => i.RuleId == PileRules.CageEndRingLeftOut);
                Assert.Equal(18000, Levels(schedule).Last());
                return;
            }
            Assert.All(Gaps(schedule), gap => Assert.Equal(spacing, gap, 6));
            Issue issue = Expect.Single(schedule, PileRules.CageEndRingLeftOut);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Assert.Equal((top, bottom, "P1"), (issue.Data["top"], issue.Data["bottom"], issue.Data["type"]));
            Assert.Equal(new[] { (PileTables.Rings, 0, PileTables.To), (PileTables.Rings, 0, PileTables.Spacing) }, issue.Cells.Select(c => (c.Table, c.Row, c.Column)));
            Assert.Equal(double.Parse(top), Levels(schedule)[0], 6);
            Assert.Equal(18000 - double.Parse(bottom), Levels(schedule).Last(), 6);
        }

        /// <summary>Under another zone the rest stays at the cage's end, up to a quarter of the spacing; a zone that does not end the cage keeps its bottom ring.</summary>
        [Fact]
        public void Under_another_zone_up_to_a_quarter_of_a_spacing_is_left_at_the_bottom()
        {
            PileSchedule schedule = Build(Bottom, (0, 9100, 1000), (9100, 18000, 2100));        // 500 left of 2,100
            Issue issue = Expect.Single(schedule, PileRules.CageEndRingLeftOut);
            Assert.False(issue.Data.ContainsKey("top"));
            Assert.Equal("500", issue.Data["bottom"]);
            Assert.Equal(new[] { (PileTables.Rings, 1, PileTables.To), (PileTables.Rings, 1, PileTables.Spacing) }, issue.Cells.Select(c => (c.Table, c.Row, c.Column)));
            Assert.Contains(9100.0, Levels(schedule));
            Assert.Equal(17500, Levels(schedule).Last());
            schedule = Build(Bottom, (0, 9100, 1000), (9100, 18000, 2080));                     // 580 of 2,080
            Expect.Only(schedule);
            Assert.Equal(18000, Levels(schedule).Last());
        }

        private static Input Of(RingDistribution option, params (double From, double To, double Spacing)[] zones)
        {
            var input = new Input { Preferences = Input.With(stock: 18000, rings: option) };
            input.Types[0] = new PileTypeRow(0, "P1", 1000, 75, 18000, 2);
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 18000, 16, 20);
            input.Spiral[0] = new SpiralZoneRow(0, "P1", 0, 18000, 10, 150);
            input.Rings.Clear();
            for (int i = 0; i < zones.Length; i++)
                input.Rings.Add(new RingZoneRow(i, "P1", zones[i].From, zones[i].To, 16, zones[i].Spacing));
            input.Piles[0] = new PileRow(0, "A1", "P1", 1000.0, 2000.0, -2.5, -20.575);
            input.Piles[1] = new PileRow(1, "A2", "P1", 1003.6, 2000.0, -2.5, -20.575);
            return input;
        }

        private static PileSchedule Build(RingDistribution option, params (double From, double To, double Spacing)[] zones) => Of(option, zones).Build();

        private static double[] Levels(PileSchedule schedule) => Expect.Type(schedule, "P1").Rings.Select(r => r.At).OrderBy(at => at).ToArray();

        private static double[] Gaps(PileSchedule schedule)
        {
            double[] at = Levels(schedule);
            return at.Skip(1).Select((level, i) => System.Math.Round(level - at[i], 6)).ToArray();
        }

        // The zones Z-09 names, each a row and the gap made; no other finding.
        private static void Told(PileSchedule schedule, params (int Row, double Gap)[] zones)
        {
            Expect.Only(schedule, PileRules.RingGapsDiffer);
            Issue issue = Expect.Single(schedule, PileRules.RingGapsDiffer);
            Assert.Equal(zones.Select(z => z.Row), issue.Cells.Select(c => c.Row));
            for (int i = 0; i < zones.Length; i++)
                Assert.Equal(zones[i].Gap, double.Parse(issue.Data["used" + (i + 1)], System.Globalization.CultureInfo.InvariantCulture), 3);
        }
    }
}
