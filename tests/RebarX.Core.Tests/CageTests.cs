using System;
using System.Collections.Generic;
using System.Linq;
using mbi.rebarx.core;
using RebarX.Core.Tests.Support;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>
    /// The cages a pile is made in (#1222), on the test pile of #1839's spec: Ø1200, cover 100, 12 H25 with a 60Ø lap and
    /// 40Ø above the cut-off, an H12 spiral at 150 with a 48Ø lap, 12 m stock bars. The expected values are worked out by
    /// hand on #1222 (issuecomment-7990231052 and -7990341022).
    /// </summary>
    public class CageTests
    {
        private static Input Pile(double cage, double lifted = double.NaN, AddedBarsStart added = AddedBarsStart.OneLapAbove,
                                  params double[] zones)        // from, to, count, bar
        {
            var input = new Input
            {
                Preferences = new PilePreferences(12000, 60, 48, 48, 100, addedBarsStart: added, projection: 40, bottomCover: 75,
                                                  maxLiftedCageLength: lifted),
                Types = new List<PileTypeRow> { new PileTypeRow(0, "P1", 1200, 100, cage, 1) },
                Spiral = new List<SpiralZoneRow> { new SpiralZoneRow(0, "P1", 0, cage, 12, 150) },
                Rings = new List<RingZoneRow> { new RingZoneRow(0, "P1", 0, cage, 20, 2000) },
                Piles = new List<PileRow>(),
            };
            return input.WithLongitudinal(zones.Length > 0 ? zones : new double[] { 0, cage, 12, 25 });
        }

        /// <summary>The H16 projects 640 mm. With 860 mm above the change it just overlaps the H25 by 60 x 25.</summary>
        [Theory]
        [InlineData(500, 1, 1140)]
        [InlineData(859, 2, 1499)]
        [InlineData(859.9999999, 1, 0)]
        [InlineData(860, 1, 0)]
        [InlineData(500, 3, 1140)]
        public void SizeLap_at_the_head(double change, int bundle, int used)
        {
            Input input = Pile(12000);
            input.Preferences = new PilePreferences(12000, 60, 48, 48, 100, BarPastSizeChange.Smaller, projection: 40);
            input.Longitudinal = new List<LongitudinalZoneRow>
            {
                new LongitudinalZoneRow(0, "P1", 0, change, 12, 25, bundle),
                new LongitudinalZoneRow(1, "P1", change, 12000, 12, 16, bundle)
            };
            var findings = input.Build().Issues.Where(i => i.RuleId == "Z-14");
            if (used == 0) { Assert.Empty(findings); return; }
            Issue issue = Assert.Single(findings);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Expect.Cell(Assert.Single(issue.Cells), PileTables.Longitudinal, 0, PileTables.To);
            Assert.Equal(("1500", used.ToString(), "head"), (issue.Data["lap"], issue.Data["used"], issue.Data["reason"]));
        }

        /// <summary>The through H20 starts at -800 and ends at 500. Z-10 covers the other 12 lines added at 200.</summary>
        [Fact]
        public void SizeLap_excludes_only_the_lines_Z10_names()
        {
            var issues = PileVectorTheories.Schedule("size-lap-past-line-start-head").Issues;
            var issue = Assert.Single(issues, i => i.RuleId == "Z-14");
            Assert.Equal(("12", "1300", "1920"), (issue.Data["count"], issue.Data["used"], issue.Data["lap"]));
        }

        /// <summary>
        /// The H20 below 1,100 reaches up to its projection, 40 x 20 = 800 mm above cut-off. The 12 through lines' H40 starts at 500
        /// and overlaps it by 1,100 - 500 = 600. The 4 lines added there start a lap higher, so theirs is 1,100 + 800 = 1,900.
        /// </summary>
        [Fact]
        public void SizeLap_reports_the_shortest_of_different_overlaps()
        {
            Input input = Pile(2200);
            input.Preferences = new PilePreferences(12000, 60, 48, 48, 100, BarPastSizeChange.Smaller, AddedBarsStart.OneLapAbove, projection: 40);
            input.Longitudinal = new List<LongitudinalZoneRow>
            {
                new LongitudinalZoneRow(0, "P1", 0, 500, 12, 20),
                new LongitudinalZoneRow(1, "P1", 500, 1100, 16, 40),
                new LongitudinalZoneRow(2, "P1", 1100, 2200, 16, 20)
            };
            var issue = Assert.Single(input.Build().Issues, i => i.RuleId == "Z-14" && i.Data["to"] == "1100");
            Assert.Equal(("16", "600", "2400"), (issue.Data["count"], issue.Data["used"], issue.Data["lap"]));
        }

        /// <summary>Z-10 already reports the short overlap on the added or stopped lines.</summary>
        [Theory]
        [InlineData("size-lap-past-line-start")]
        [InlineData("size-lap-past-line-stop")]
        public void SizeLap_already_reported_by_Z10(string id)
        {
            var issues = PileVectorTheories.Schedule(id).Issues;
            Assert.Contains(issues, i => i.RuleId == "Z-10");
            Assert.DoesNotContain(issues, i => i.RuleId == "Z-14");
        }

        /// <summary>The H40 lap beside threes is 1.2 x 60 x 40. Each side of the H32 run has only 2,500 mm.</summary>
        [Fact]
        public void SizeLap_uses_the_longer_blank_lap_beside_threes()
        {
            var issues = PileVectorTheories.Schedule("bundle-joint-tie").Issues.Where(i => i.RuleId == "Z-14").ToList();
            Assert.Equal(2, issues.Count);
            Assert.All(issues, issue =>
            {
                Assert.Equal(("2500", "2880", "8"), (issue.Data["used"], issue.Data["lap"], issue.Data["count"]));
                Expect.Cell(Assert.Single(issue.Cells), PileTables.Longitudinal, 3, PileTables.To);
            });
        }

        /// <summary>The last 500 mm of cage limit the lap to one third of 60 x 25.</summary>
        [Fact]
        public void SizeLap_at_the_toe_marks_the_last_zone()
        {
            var issue = Assert.Single(PileVectorTheories.Schedule("cages-smaller-toe").Issues, i => i.RuleId == "Z-14");
            Assert.Equal(("500", "1500", "toe"), (issue.Data["used"], issue.Data["lap"], issue.Data["reason"]));
            Expect.Cell(Assert.Single(issue.Cells), PileTables.Longitudinal, 1, PileTables.To);
        }

        /// <summary>Measure the common steel of each pair of sizes independently of the schedule's lap calculation.</summary>
        [Theory]
        [InlineData(FullStockBars.FromTop)]
        [InlineData(FullStockBars.FromBottom)]
        public void SizeLap_of_each_continuing_line_is_full_or_reported(FullStockBars direction)
        {
            var random = new Random(3177);
            for (int i = 0; i < 1000; i++)
            {
                int length = random.Next(6000, 30001);
                int first = random.Next(1, 4500), last = random.Next(first + 1, length);
                int factor = random.Next(40, 101), bundle = i % 3 + 1;
                Input input = Pile(length);
                input.Preferences = new PilePreferences(12000, factor, 48, 48, 100,
                    i % 2 == 0 ? BarPastSizeChange.Smaller : BarPastSizeChange.Larger,
                    projection: 40, fullStockBars: direction);
                input.Longitudinal = new List<LongitudinalZoneRow>
                {
                    new LongitudinalZoneRow(0, "P1", 0, first, 6, 25, bundle),
                    new LongitudinalZoneRow(1, "P1", first, last, 6, 16, bundle),
                    new LongitudinalZoneRow(2, "P1", last, length, 6, 32, bundle)
                };
                var schedule = input.Build();
                var lines = schedule.Types.Single().Lines;
                Assert.Equal(6, lines.Count);
                foreach (var line in lines)
                {
                    foreach (var stock in line.Laps.Where(l => l.Above.Bar == l.Below.Bar))
                        Assert.True(stock.Length >= factor * stock.Above.Bar - BarCutting.Tolerance);
                    // A size lap can span more than one stock bar. Each size occurs in one stretch here.
                    var runs = line.Bars.GroupBy(b => b.Bar).Select(g => (Bar: g.Key, From: g.Min(b => b.From), To: g.Max(b => b.To))).ToArray();
                    for (int k = 1; k < runs.Length; k++)
                    {
                        var a = runs[k - 1];
                        var b = runs[k];
                        double overlap = Math.Min(a.To, b.To) - Math.Max(a.From, b.From);
                        double lap = factor * Math.Max(a.Bar, b.Bar);
                        if (overlap < lap - BarCutting.Tolerance)
                            Assert.Contains(schedule.Issues, x => x.RuleId == "Z-14" && x.Data["lap"] == lap.ToString()
                                && x.Data["used"] == overlap.ToString());
                    }
                }
            }
        }

        [Theory]
        [InlineData(20, ProjectionUnit.BarDiameters, 40, 800)]
        [InlineData(25, ProjectionUnit.BarDiameters, 40, 1000)]
        [InlineData(20, ProjectionUnit.Millimetres, 750, 750)]
        [InlineData(25, ProjectionUnit.Millimetres, 750, 750)]
        [InlineData(32, ProjectionUnit.Millimetres, 743, 743)]
        [InlineData(25, ProjectionUnit.Millimetres, 0, 0)]
        public void Projection_is_applied_before_cutting_in_the_selected_unit(double diameter, ProjectionUnit unit, double value, double expected)
        {
            Input pile = Pile(9000, zones: new double[] { 0, 9000, 12, diameter });
            pile.Preferences = new PilePreferences(12000, 60, 48, 48, 100, projection: value, projectionUnit: unit);
            var schedule = pile.Build();
            Assert.Equal(-expected, schedule.Types.Single().Cages.First().From);
            Assert.All(Expect.Placed(schedule.Types.Single(), BarRole.Longitudinal), b => Assert.Equal(-expected, b.From));
            Assert.Equal(9000 + System.Math.Ceiling(expected / 25) * 25, Expect.Bars(schedule.Types.Single(), BarRole.Longitudinal).Single().Length);
        }

        [Fact]
        public void A_fixed_projection_crosses_the_lift_limit_at_its_actual_length()
        {
            Input pile = Pile(11500);
            pile.Preferences = new PilePreferences(12000, 60, 48, 48, 100, projection: 500, projectionUnit: ProjectionUnit.Millimetres);
            Assert.Single(pile.Build().Types.Single().Cages);
            pile.Preferences = new PilePreferences(12000, 60, 48, 48, 100, projection: 750, projectionUnit: ProjectionUnit.Millimetres);
            Assert.Equal(2, pile.Build().Types.Single().Cages.Count);
        }

        [Theory]
        [InlineData("cages-stopping-1150", 1150, 1222.625)]
        [InlineData("cages-stopping-500", 500, 1233.397)]
        public void Stopping_bars_stay_whole_at_a_removed_joint(string id, double change, double kg)
        {
            PileTypeSchedule type = PileVectorTheories.Schedule(id).Types.Single();
            double foot = change + 3200;
            Assert.Equal(new[] { (2200, 4), (3600, 2) }, type.Bars.Where(b => b.Bar == 12)
                .OrderBy(b => b.Length).Select(b => (b.Length, b.PerPile)));
            Assert.Equal(2, type.Lines.SelectMany(l => l.Bars).Count(b => b.Bar == 12 && b.From == -480 && b.To == 3100));
            Assert.Equal(new[] { (-1280.0, foot), (change, 12000.0) }, type.Cages.Select(c => (c.From, c.To)));
            Assert.Equal(new[] { (-480.0, 3100.0), (100.0, 1700.0), (change, foot) },
                type.Lines.SelectMany(line => line.Laps).OrderBy(l => l.From).Select(l => (l.From, l.To)).Distinct());
            Assert.Equal(kg, type.KgPerPile, 3);
        }

        [Fact]
        public void A_stopping_pair_stays_whole_and_the_long_bars_lap_level_only_at_surviving_joints()
        {
            PileSchedule schedule = PileVectorTheories.Schedule("cages-stopping-pairs");
            PileTypeSchedule type = schedule.Types.Single();
            Assert.Equal(2, type.Lines.SelectMany(l => l.Bars).Count(b => b.Bar == 12 && b.From == -480 && b.To == 4800));
            double[] feet = { 5150, 13950, 22750, 31550 };
            Assert.Equal(feet, type.Cages.Take(type.Cages.Count - 1).Select(c => c.To));
            Assert.All(type.Lines, line => Assert.Equal(feet.Select(f => (f - 3200, f)),
                line.Laps.Where(l => l.Bar == 32).Select(l => (l.From, l.To))));
            // The shortfall at the change of size is still reported. There is no stock lap inside a cage.
            Issue shortfall = Expect.Single(schedule, PileRules.BundleStaggerShort);
            Assert.Equal(("780", "6864"), (shortfall.Data["actual"], shortfall.Data["required"]));
        }

        [Fact]
        public void The_longer_projection_also_sets_the_upper_cages_foot()
        {
            Input input = Pile(4000, zones: new double[] { 0, 50, 1, 25, 50, 150, 1, 16, 150, 4000, 2, 32 });
            input.Preferences = new PilePreferences(12000, 80, 60, 60, 100, BarPastSizeChange.Smaller,
                AddedBarsStart.OneLapAbove, projection: 40, maxLiftedCageLength: 1500, fullStockBars: FullStockBars.FromBottom);
            var schedule = input.Build();
            // The added H32 projects to -40 x 32. Its lap starts at -40 x 16 and ends at -640 + 80 x 32.
            Assert.Equal(new[] { (-1280.0, 1920.0), (-640.0, 2710.0), (150.0, 4000.0) },
                schedule.Types[0].Cages.Select(c => (c.From, c.To)));
            Assert.Equal(new[] { "3200", "3350", "3850" }, Of(schedule, PileRules.CageOverLimit).Select(i => i.Data["length"]));
        }

        [Fact]
        public void The_highest_projection_sets_the_top_when_cut_from_the_bottom()
        {
            Input input = Pile(4000, zones: new double[] { 0, 150, 1, 16, 150, 4000, 2, 32 });
            input.Preferences = new PilePreferences(12000, 80, 60, 60, 100, BarPastSizeChange.Smaller,
                AddedBarsStart.OneLapAbove, projection: 40, maxLiftedCageLength: 1500, fullStockBars: FullStockBars.FromBottom);
            var schedule = input.Build();
            // The added H32 reaches -40 x 32 = -1,280. Its foot is 150 + 80 x 32 = 2,710.
            Assert.Equal(new[] { (-1280.0, 2710.0), (150.0, 4000.0) }, schedule.Types[0].Cages.Select(c => (c.From, c.To)));
            Assert.Equal(new[] { "3990", "3850" }, Of(schedule, PileRules.CageOverLimit).Select(i => i.Data["length"]));
        }

        [Fact]
        public void The_short_zone_lap_fits_inside_the_shared_stretch_of_the_first_two_cages()
        {
            PileSchedule schedule = PileVectorTheories.Schedule("cages-short-zone");
            var type = schedule.Types.Single();
            // H32 reaches 8,200 + 60 x 32 = 10,120. H25 starts at 9,800 - 60 x 25 = 8,300.
            // Its full 1,500 lap with H20 fits in the 1,820 shared by the two cages.
            Assert.Equal(new[] { (-1280.0, 10120.0), (8300.0, 20300.0), (18800.0, 26000.0) },
                type.Cages.Select(c => (c.From, c.To)));
            Assert.All(type.Lines, line => Assert.Contains(line.Laps, lap => lap.From == 8300 && lap.To == 9800 && lap.Bar == 25));
            // One turn is sqrt((988 pi)^2 + 150^2). Wind 10,045, 10,180 and 5,700 at 150,
            // adding 1.5 turns at each outside end and 576 at each joint. The three lengths
            // are 213,337.26, 211,472.75 and 122,746.88. Each stock bar advances 11,424.
            // Round the remainders 7,705.26, 5,840.75 and 8,506.88 up to the next 25.
            Assert.Equal(new[] { "18x12000", "1x7725", "18x12000", "1x5850", "10x12000", "1x8525" },
                Rows(schedule, BarRole.Spiral));
        }

        [Theory]
        [InlineData(FullStockBars.FromTop)]
        [InlineData(FullStockBars.FromBottom)]
        public void The_projection_cuts_the_lap_short(FullStockBars direction)
        {
            Input input = Pile(1200, zones: new double[] { 0, 50, 1, 25, 50, 1200, 1, 16 });
            input.Preferences = new PilePreferences(12000, 80, 60, 60, 100, BarPastSizeChange.Smaller,
                AddedBarsStart.OneLapAbove, projection: 40, maxLiftedCageLength: 1500, fullStockBars: direction);
            var lap = Assert.Single(Assert.Single(input.Build().Types.Single().Lines).Laps);
            // The H16 can reach only -40 x 16. Its overlap to 50 is 690 of the required 80 x 25.
            Assert.Equal((-640.0, 50.0, 690.0), (lap.From, lap.To, lap.Length));
        }

        [Theory]
        [InlineData(FullStockBars.FromTop)]
        [InlineData(FullStockBars.FromBottom)]
        public void Each_bar_fits_one_cage_and_continuing_lines_lap_inside_the_shared_stretch(FullStockBars direction)
        {
            var random = new Random(1922);
            int limitedPiles = 0, limitedJoints = 0, checkedJoints = 0;
            for (int i = 0; i < 3000; i++)
            {
                int a = random.Next(1, 10) * 50, b = a + random.Next(1, 15) * 50, c = b + random.Next(1, 60) * 50;
                int bundle = i % 3 + 1, lap = random.Next(6, 11) * 10, limit = random.Next(1, 13) * 500;
                Input input = Pile(12000);
                input.Preferences = new PilePreferences(12000, lap, 60, 60, 100, BarPastSizeChange.Smaller,
                    AddedBarsStart.OneLapAbove, projection: 40, bottomCover: 75, maxLiftedCageLength: limit,
                    barsPastZoneChange: (BarsPastZoneChange)(i / 3 % 3), barsPastZoneChangeLength: 3000, fullStockBars: direction);
                input.Longitudinal = new List<LongitudinalZoneRow>
                {
                    new LongitudinalZoneRow(0, "P1", 0, a, 6, 25, bundle),
                    new LongitudinalZoneRow(1, "P1", a, b, i % 4 < 2 ? 4 : 6, 16, bundle),
                    new LongitudinalZoneRow(2, "P1", b, c, 8, 32, bundle),
                    new LongitudinalZoneRow(3, "P1", c, 12000, 8, 12, bundle)
                };
                var type = input.Build().Types.Single();
                Assert.NotEmpty(type.Lines);
                Assert.Equal(type.Lines.SelectMany(line => line.Bars).Min(bar => bar.From), type.Cages.First().From);
                Assert.All(type.Bars, bar => Assert.InRange(bar.Length, 1, 12000));
                var checkedHere = new HashSet<int>();
                var limitedHere = new HashSet<int>();
                var unique = new HashSet<int>();
                foreach (var line in type.Lines)
                {
                    for (int k = 1; k < line.Bars.Count; k++)
                    {
                        var above = line.Bars[k - 1];
                        var below = line.Bars[k];
                        double start = Math.Max(above.From, below.From), end = Math.Min(above.To, below.To);
                        if (end - start >= lap * Math.Max(above.Bar, below.Bar))
                            Assert.Contains(line.Laps, l => l.Above == above && l.Below == below && l.From <= start && l.To >= end);
                    }
                    foreach (var bar in line.Bars)
                    {
                        var holding = Enumerable.Range(0, type.Cages.Count)
                            .Where(k => type.Cages[k].From <= bar.From && bar.To <= type.Cages[k].To).ToList();
                        Assert.True(holding.Count > 0, $"Pile {i}, bar {bar.From} to {bar.To}");
                        if (holding.Count == 1) unique.Add(holding[0]);
                    }
                    for (int j = 1; j < type.Cages.Count; j++)
                    {
                        double top = type.Cages[j].From, foot = type.Cages[j - 1].To;
                        if (line.Bars.Min(bar => bar.From) >= top || line.Bars.Max(bar => bar.To) <= foot) continue;
                        checkedHere.Add(j);
                        // A short H32 between H16 and H12 need not carry the joint. The H16 and H12
                        // can lap directly, even though they are not neighbours on the line.
                        var pairs = from upper in line.Bars
                                    where upper.From >= type.Cages[j - 1].From && upper.To <= foot
                                    from lower in line.Bars
                                    where lower != upper && lower.From >= top && lower.To <= type.Cages[j].To
                                    select (upper, lower, need: lap * Math.Max(upper.Bar, lower.Bar));
                        if (pairs.Any(p => Math.Min(p.upper.To, p.lower.To) - Math.Max(p.upper.From, p.lower.From) >= p.need)) continue;
                        Assert.True(pairs.Any(p => p.lower.From == -input.Preferences.Projection * p.lower.Bar &&
                            line.Laps.Any(l => l.Above == p.upper && l.Below == p.lower && l.From == p.lower.From &&
                                l.To == Math.Min(p.upper.To, l.From + p.need))),
                            $"Pile {i}, zones {a}, {b}, {c}, lap {lap}, limit {limit}, shared {top} to {foot}");
                        limitedHere.Add(j);
                    }
                }
                Assert.True(unique.Count == type.Cages.Count, $"Pile {i}, zones {a}, {b}, {c}, lap {lap}, limit {limit}");
                checkedJoints += checkedHere.Count;
                limitedJoints += limitedHere.Count;
                if (limitedHere.Count > 0) limitedPiles++;
            }
            Assert.True(2 * limitedJoints < checkedJoints, $"{limitedPiles} piles, {limitedJoints} of {checkedJoints} joints");
        }

        private static string[] Rows(PileSchedule schedule, BarRole role) =>
            Expect.Placed(schedule.Types[0], role).Select(b => b.PerPile + "x" + b.Bar.Length).ToArray();

        private static Issue[] Of(PileSchedule schedule, string rule) => schedule.Issues.Where(i => i.RuleId == rule).ToArray();

        /// <summary>
        /// #1922: 40 m in cages of up to 24 m, so a bar cut from two stock bars can end at a cage's foot, in a zone above the one its line
        /// ends in. Its notice cites the zone the foot is in, as each line that no joint parts cites the zone it ends in. Cut from the
        /// top, the bars added at 1,000 are parted at 21,500; from the bottom, the bars that stop at 25,000 are parted at 19,000.
        /// </summary>
        [Theory]
        [InlineData(FullStockBars.FromTop, new double[] { 0, 1000, 8, 25, 1000, 25000, 12, 25, 25000, 40000, 16, 25 },
                    new[] { "41000 at 2", "20500 at 1", "20000 at 2", "15000 at 2" })]
        [InlineData(FullStockBars.FromTop, new double[] { 0, 1000, 8, 25, 1000, 21500, 12, 25, 21500, 40000, 16, 25 },     // the joint on a zone's end
                    new[] { "41000 at 2", "20500 at 1", "20000 at 2", "18500 at 2" })]
        [InlineData(FullStockBars.FromBottom, new double[] { 0, 19500, 16, 25, 19500, 25000, 16, 25, 25000, 40000, 8, 25 },
                    new[] { "41000 at 2", "20000 at 0" })]
        public void A_bar_that_ends_at_a_cage_joint_cites_the_zone_the_joint_is_in(FullStockBars full, double[] zones, string[] cited)
        {
            Input input = Pile(40000, zones: zones);
            input.Preferences = new PilePreferences(12000, 60, 48, 48, 100, projection: 40, bottomCover: 75, maxLiftedCageLength: 24000,
                                                    fullStockBars: full);
            Issue[] notices = Of(input.Build(), PileRules.RunOverStock);
            Assert.All(notices, i => Assert.Equal((PileTables.Longitudinal, PileTables.To), (i.Cells[0].Table, i.Cells[0].Column)));
            Assert.Equal(cited, notices.Select(i => i.Data["run"] + " at " + i.Cells[0].Row));
        }

        /// <summary>18 m: cages of 12,000 and 8,500, and each has its own spiral, the upper one a lap past 11,000, its bars' foot.</summary>
        [Fact]
        public void A_long_pile_has_a_spiral_for_each_cage()
        {
            PileSchedule schedule = Pile(18000).Build();
            Assert.Equal(new[] { "12x12000", "12x8500" }, Rows(schedule, BarRole.Longitudinal));
            Assert.Equal(new[] { "20x12000", "1x3100", "13x12000", "1x1175" }, Rows(schedule, BarRole.Spiral));
            Assert.Equal(new[] { (75.0, 11000.0), (75.0, 11000.0), (11000.0, 18000.0), (11000.0, 18000.0) },
                         Expect.Placed(schedule.Types[0], BarRole.Spiral).Select(b => (b.From, b.To)));
            Assert.Equal(5593.0, 4 * schedule.Types[0].KgPerPile, 1);

            Assert.Equal(new[] { (-1000.0, 11000.0), (9500.0, 18000.0) }, schedule.Types[0].Cages.Select(c => (c.From, c.To)));
            Issue split = Expect.Single(schedule, PileRules.CageSplitByStock);
            Assert.Equal(IssueSeverity.Info, split.Severity);
            Assert.Empty(split.Blocks);
            Assert.Equal(("12000", "2", "-1000", "11000", "9500", "18000"),
                         (split.Data["limit"], split.Data["cages"], split.Data["from1"], split.Data["to1"], split.Data["from2"], split.Data["to2"]));
            Assert.False(split.Data.ContainsKey("whole"));
        }

        /// <summary>
        /// The joint's other two choices: 1.5 closing turns on each spiral, with the lap or in its place. A turn is
        /// √((π × 988)² + 150²) = 3,107.5 mm, so the two take 9,322 mm more than none.
        /// </summary>
        [Theory]
        [InlineData(SpiralAtCageJoint.Lap, 0, 1)]
        [InlineData(SpiralAtCageJoint.ClosingTurns, 3, 0)]
        [InlineData(SpiralAtCageJoint.LapAndClosingTurns, 3, 1)]
        [InlineData((SpiralAtCageJoint)3, 0, 1)]        // refused (V-01): the default is used
        public void The_spiral_at_a_joint_is_joined_as_Settings_says(SpiralAtCageJoint joint, double closing, double laps)
        {
            Input input = Pile(18000);
            input.Preferences = new PilePreferences(12000, 60, 48, 48, 100, projection: 40, bottomCover: 75, spiralAtCageJoint: joint);
            PileSchedule schedule = input.Build();
            CageZone zone = schedule.Types[0].Zones.Single(z => z.Table == PileTables.Spiral);
            double turn = zone.SpiralLength.Value / zone.Turns.Value;
            Assert.Equal(17925.0 / 150 + 3 + closing + laps * 576 / turn, zone.Turns.Value, 6);
            Assert.Equal((int)joint == 3, Of(schedule, PileRules.ValueImpossible).Length == 1);

            // Two stretches, regardless of the number of stock pieces. H12 closes in 18 mm each side.
            var stretches = zone.SpiralStretches;
            Assert.Equal(2, stretches.Count);
            double at = schedule.Types[0].Cages[0].To;
            Assert.Equal((75.0, at, at, 18000.0), (stretches[0].From, stretches[0].To, stretches[1].From, stretches[1].To));
            Assert.Same(zone.TopTurns, stretches[0].UpperTurns);
            Assert.Same(zone.ToeTurns, stretches[1].LowerTurns);
            SpiralExtraTurns above = stretches[0].LowerTurns, below = stretches[1].UpperTurns;
            if (closing == 0)
            {
                Assert.Null(above);
                Assert.Null(below);
            }
            else
            {
                Assert.Equal((1.5, at - 18, at), (above.Turns, above.From, above.To));
                Assert.Equal((1.5, at, at + 18), (below.Turns, below.From, below.To));
            }
        }

        [Theory]
        [InlineData(SpiralEndTurns.None, 0)]
        [InlineData(SpiralEndTurns.OneAndAHalf, 1.5)]
        public void A_short_spiral_ending_at_the_joint_keeps_the_scheduled_steel(SpiralEndTurns ends, double extra)
        {
            Input input = Pile(18000);
            input.Spiral[0] = new SpiralZoneRow(0, "P1", 0, 11000, 12, 150);
            input.Preferences = new PilePreferences(12000, 60, 48, 48, 100, projection: 40, bottomCover: 75,
                spiralEndTurns: ends, spiralAtCageJoint: SpiralAtCageJoint.ClosingTurns);
            PileSchedule schedule = input.Build();
            Assert.NotEmpty(Of(schedule, PileRules.ZonesDoNotCover));
            CageZone zone = schedule.Types.Single().Zones.Single(z => z.Table == PileTables.Spiral);
            Assert.Equal(10925.0 / 150 + 2 * extra + 1.5, zone.Turns.Value, 6);
            Assert.Equal(extra, zone.ToeTurns?.Turns ?? 0);
            SpiralExtraTurns lower = Assert.Single(zone.SpiralStretches).LowerTurns;
            Assert.Equal((1.5 + extra, 11000 - (1.5 + extra) * 12, 11000.0), (lower.Turns, lower.From, lower.To));
        }

        [Fact]
        public void Joint_turns_belong_to_each_stretch_even_without_pile_end_turns()
        {
            Input input = Pile(30000);
            input.Preferences = new PilePreferences(12000, 60, 48, 48, 100, projection: 40, bottomCover: 75,
                spiralEndTurns: SpiralEndTurns.None, spiralAtCageJoint: SpiralAtCageJoint.LapAndClosingTurns);
            PileTypeSchedule type = input.Build().Types.Single();
            CageZone zone = type.Zones.Single(z => z.Table == PileTables.Spiral);
            Assert.Null(zone.TopTurns);
            Assert.Null(zone.ToeTurns);
            Assert.All(type.Zones.Where(z => z != zone), z => Assert.Empty(z.SpiralStretches));
            Assert.Equal(3, zone.SpiralStretches.Count);
            Assert.Equal(type.Placements.Where(b => b.Role == BarRole.Spiral).Select(b => (b.From, b.To)).Distinct(),
                         zone.SpiralStretches.Select(s => (s.From, s.To)));
            Assert.Equal(new[] { (false, true), (true, true), (true, false) },
                         zone.SpiralStretches.Select(s => (s.UpperTurns != null, s.LowerTurns != null)));
        }

        /// <summary>Only a change inside a cage adds a lap note, even when another change falls at a joint.</summary>
        [Theory]
        [InlineData(9000, false, false)]
        [InlineData(9000, true, false)]
        [InlineData(18000, false, true)]
        [InlineData(18000, true, true)]
        public void Spiral_changes_inside_a_cage_and_at_a_joint_have_separate_notes(int length, bool inside, bool atJoint)
        {
            Input input = Pile(length);
            // The first 12 m stock bar projects 40 x 25 mm above the head.
            const int joint = 12000 - 40 * 25;
            input.Spiral.Clear();
            if (inside) input.Spiral.Add(new SpiralZoneRow(0, "P1", 0, 3000, 12, 100));
            input.Spiral.Add(new SpiralZoneRow(input.Spiral.Count, "P1", inside ? 3000 : 0, atJoint ? joint : length, 12, 150));
            if (atJoint) input.Spiral.Add(new SpiralZoneRow(input.Spiral.Count, "P1", joint, length, 10, 150));

            PileSchedule schedule = input.Build();
            PileTypeSchedule type = schedule.Types.Single();
            Assert.Equal(atJoint ? 2 : 1, type.Cages.Count);
            if (atJoint) Assert.Equal(joint, type.Cages[0].To);
            var notes = SheetNotes.Lines(type, schedule.Preferences, Array.Empty<string>());
            Assert.Equal(inside ? 1 : 0, notes.Count(line => line == "WHERE THE SPIRAL CHANGES PITCH OR SIZE INSIDE A CAGE, ONE SPIRAL LAPS THE OTHER."));
            Assert.Equal(atJoint, notes.Any(line => line.Contains("JOINT BETWEEN TWO CAGES")));
        }

        /// <summary>A last spiral zone typed short of the cage is followed by no other, so no spiral laps another there.</summary>
        [Fact]
        public void A_last_spiral_zone_that_ends_short_of_the_cage_is_no_change()
        {
            Input input = Pile(9000);
            input.Spiral.Clear();
            input.Spiral.Add(new SpiralZoneRow(0, "P1", 0, 8000, 12, 150));
            PileSchedule schedule = input.Build();
            Assert.DoesNotContain(SheetNotes.Lines(schedule.Types.Single(), schedule.Preferences, Array.Empty<string>()),
                                  line => line.Contains("ONE SPIRAL LAPS THE OTHER"));
        }

        /// <summary>Only a pile with rings and multiple cages needs the upper cage wording.</summary>
        [Theory]
        [InlineData(9000, true, "RINGS ARE FIXED INSIDE THE LONGITUDINAL BARS.")]
        [InlineData(18000, true, "RINGS ARE FIXED INSIDE THE LONGITUDINAL BARS; AT A JOINT THEY ARE THE UPPER CAGE'S.")]
        [InlineData(18000, false, null)]
        public void The_ring_note_names_the_upper_cage_only_at_a_joint(int length, bool rings, string expected)
        {
            Input input = Pile(length);
            if (!rings) input.Rings.Clear();
            PileSchedule schedule = input.Build();
            var notes = SheetNotes.Lines(schedule.Types.Single(), schedule.Preferences, Array.Empty<string>());
            Assert.Equal(expected, notes.SingleOrDefault(line => line.StartsWith("RINGS ARE FIXED", StringComparison.Ordinal)));
        }

        /// <summary>The elevation sheet's note on the spiral's end turns says what happens at the joint, and nothing of one in a single cage.</summary>
        [Theory]
        [InlineData(18000, SpiralEndTurns.OneAndAHalf, SpiralAtCageJoint.Lap,
                    "THE SPIRAL TAKES 1.5 EXTRA TURNS AT ITS TOP AND AT ITS BOTTOM; A CHANGE OF PITCH OR"
                    + "| A JOINT BETWEEN TWO CAGES IS NOT AN END. AT A JOINT THE UPPER CAGE'S SPIRAL LAPS THE LOWER ONE'S.| THE EXTRA TURNS TOUCH EACH OTHER; SHEET 1 DRAWS THEM APART FOR CLARITY."
                    + "|RINGS ARE FIXED INSIDE THE LONGITUDINAL BARS; AT A JOINT THEY ARE THE UPPER CAGE'S.")]
        [InlineData(9000, SpiralEndTurns.None, SpiralAtCageJoint.Lap,
                    "THE SPIRAL TAKES NO EXTRA TURNS AT ITS TOP OR AT ITS BOTTOM.")]
        [InlineData(18000, SpiralEndTurns.None, SpiralAtCageJoint.Lap,
                    "THE SPIRAL TAKES NO EXTRA TURNS AT ITS TOP OR AT ITS BOTTOM.| AT A JOINT THE UPPER CAGE'S SPIRAL LAPS THE LOWER ONE'S."
                    + "|RINGS ARE FIXED INSIDE THE LONGITUDINAL BARS; AT A JOINT THEY ARE THE UPPER CAGE'S.")]
        [InlineData(18000, SpiralEndTurns.None, SpiralAtCageJoint.ClosingTurns,
                    "THE SPIRAL TAKES NO EXTRA TURNS AT ITS TOP OR AT ITS BOTTOM.| THE CLOSING TURNS TOUCH EACH OTHER; SHEET 1 DRAWS THEM APART FOR CLARITY."
                    + "| AT A JOINT BETWEEN TWO CAGES EACH SPIRAL TAKES 1.5 CLOSING TURNS, WITH NO LAP."
                    + "|RINGS ARE FIXED INSIDE THE LONGITUDINAL BARS; AT A JOINT THEY ARE THE UPPER CAGE'S.")]
        [InlineData(18000, SpiralEndTurns.OneAndAHalf, SpiralAtCageJoint.ClosingTurns,
                    "THE SPIRAL TAKES 1.5 EXTRA TURNS AT ITS TOP AND AT ITS BOTTOM; A CHANGE OF PITCH IS NOT AN END.| THE EXTRA AND CLOSING TURNS TOUCH EACH OTHER; SHEET 1 DRAWS THEM APART FOR CLARITY."
                    + "| AT A JOINT BETWEEN TWO CAGES EACH SPIRAL TAKES 1.5 CLOSING TURNS, WITH NO LAP."
                    + "|RINGS ARE FIXED INSIDE THE LONGITUDINAL BARS; AT A JOINT THEY ARE THE UPPER CAGE'S.")]
        [InlineData(18000, SpiralEndTurns.OneAndAHalf, SpiralAtCageJoint.LapAndClosingTurns,
                    "THE SPIRAL TAKES 1.5 EXTRA TURNS AT ITS TOP AND AT ITS BOTTOM; A CHANGE OF PITCH IS NOT AN END.| THE EXTRA AND CLOSING TURNS TOUCH EACH OTHER; SHEET 1 DRAWS THEM APART FOR CLARITY."
                    + "| AT A JOINT BETWEEN TWO CAGES EACH SPIRAL TAKES 1.5 CLOSING TURNS, AND| THE UPPER CAGE'S SPIRAL LAPS THE LOWER ONE'S."
                    + "|RINGS ARE FIXED INSIDE THE LONGITUDINAL BARS; AT A JOINT THEY ARE THE UPPER CAGE'S.")]
        [InlineData(9000, SpiralEndTurns.OneAndAHalf, SpiralAtCageJoint.LapAndClosingTurns,
                    "THE SPIRAL TAKES 1.5 EXTRA TURNS AT ITS TOP AND AT ITS BOTTOM; A CHANGE OF PITCH IS NOT AN END.| THE EXTRA TURNS TOUCH EACH OTHER; SHEET 1 DRAWS THEM APART FOR CLARITY.")]
        public void The_note_on_end_turns_says_what_the_spirals_do_at_a_joint(double cage, SpiralEndTurns ends, SpiralAtCageJoint joint, string note)
        {
            Input input = Pile(cage);
            input.Preferences = new PilePreferences(12000, 60, 48, 48, 100, spiralEndTurns: ends, projection: 40, bottomCover: 75, spiralAtCageJoint: joint);
            PileSchedule schedule = input.Build();
            string[] lines = SheetNotes.Lines(schedule.Types[0], schedule.Preferences, new string[0])
                                       .Where(line => line.Contains("TURNS") || line.Contains("JOINT") || line.Contains("LOWER ONE")).ToArray();
            Assert.Equal(note.Split('|'), lines);
            Assert.All(lines, line => Assert.InRange(line.Length, 1, 101));       // the notes block's width
        }

        /// <summary>11.5 m: 500 over the limit. The notice gives the length that keeps one cage, and typing it does.</summary>
        [Fact]
        public void A_last_cage_that_is_mostly_lap_names_the_length_of_one_cage()
        {
            PileSchedule two = Pile(11500).Build();
            Assert.Equal(new[] { "20x12000", "1x3100", "1x12000", "1x3600" }, Rows(two, BarRole.Spiral));
            Assert.Equal(3774.0, 4 * two.Types[0].KgPerPile, 1);
            Assert.Equal("12500", Expect.Single(two, PileRules.CageSplitByStock).Data["whole"]);

            PileSchedule one = Pile(11500, lifted: 12500).Build();
            Assert.Equal(3772.0, 4 * one.Types[0].KgPerPile, 1);
            Assert.Empty(Of(one, PileRules.CageSplitByStock));
            Assert.Equal(2, Rows(one, BarRole.Spiral).Length);
        }

        /// <summary>
        /// H16 to 10,000 over H32, the H16 running on by the H32's lap: its second piece starts at 10,400, below the H32's top.
        /// The lower cage starts at that top, so its 12 m bars stay whole, not cut at the joint into 1,360 and the rest.
        /// </summary>
        [Fact]
        public void A_cage_starts_at_its_highest_bar_where_the_size_changes()
        {
            Input input = Pile(22000, zones: new double[] { 0, 10000, 12, 16, 10000, 22000, 12, 32 });
            input.Preferences = new PilePreferences(12000, 60, 48, 48, 100, BarPastSizeChange.Smaller, projection: 40, bottomCover: 75);
            PileSchedule schedule = input.Build();

            Assert.Equal(new[] { "12x12000", "12x1525", "12x12000" }, Rows(schedule, BarRole.Longitudinal));
            Issue split = Expect.Single(schedule, PileRules.CageSplitByStock);
            Assert.Equal(("2", "10000", "22000"), (split.Data["cages"], split.Data["from2"], split.Data["to2"]));
        }

        /// <summary>
        /// The same pile where that top decides where the next cage starts: at 22,300 the second cage, 12 m from its H32's top,
        /// takes no more; with 8,000 typed both are over the limit, and the H16's piece is still in the second.
        /// </summary>
        [Theory]
        [InlineData(22300, double.NaN, new double[] { -640, 11360, 10000, 22000, 20080, 22300 })]
        [InlineData(22000, 8000, new double[] { -640, 11360, 10000, 22000 })]
        public void The_highest_bar_of_a_cage_decides_what_it_holds(double cage, double lifted, double[] cages)
        {
            Input input = Pile(cage, zones: new double[] { 0, 10000, 12, 16, 10000, cage, 12, 32 });
            input.Preferences = new PilePreferences(12000, 60, 48, 48, 100, BarPastSizeChange.Smaller, projection: 40, bottomCover: 75,
                                                    maxLiftedCageLength: lifted);
            Assert.Equal(cages, input.Build().Types[0].Cages.SelectMany(c => new[] { c.From, c.To }));
        }

        /// <summary>
        /// H32 to 6,000, H20 to 6,500, then H16: the 500 zone is shorter than what the H32's lap is longer than the H20's, so the
        /// H20s end at 7,700, above the H32s' foot, 7,920. They are in the H32s' cage, whose foot stays, and no H32 is cut.
        /// </summary>
        [Fact]
        public void A_zone_shorter_than_a_lap_leaves_the_cages_foot_where_it_is()
        {
            PileTypeSchedule type = Pile(18000, double.NaN, AddedBarsStart.OneLapAbove, 0, 6000, 12, 32, 6000, 6500, 12, 20, 6500, 18000, 12, 16)
                                        .Build().Types[0];
            Assert.Equal(9200, Assert.Single(type.Bars, b => b.Role == BarRole.Longitudinal && b.Bar == 32).Length);
            Assert.Equal(7920, type.Cages[0].To);
            Assert.Equal(2, type.Cages.Count);
        }

        /// <summary>A zone in two cages gives its spiral lap, 48 x 12, though its part in the lower cage is one bar short of a full one.</summary>
        [Fact]
        public void A_spiral_zone_in_two_cages_gives_its_lap()
        {
            var input = new Input
            {
                Preferences = new PilePreferences(12000, 60, 48, 48, 100, maxLiftedCageLength: 13500),
                Types = new List<PileTypeRow> { new PileTypeRow(0, "P1", 1200, 100, 14500, 1) },
                Spiral = new List<SpiralZoneRow> { new SpiralZoneRow(0, "P1", 0, 12500, 12, 150), new SpiralZoneRow(1, "P1", 12500, 14500, 12, 150) },
                Rings = new List<RingZoneRow>(), Piles = new List<PileRow>(),
            };
            CageZone zone = input.WithLongitudinal(0, 14500, 16, 20).Build().Types[0].Zones.First(z => z.Table == PileTables.Spiral);
            Assert.Equal(576.0, zone.SpiralLap);
        }

        /// <summary>K-04 suggests a higher lap only where no cage is then longer than the crane lifts.</summary>
        [Theory]
        [InlineData(12000, true)]
        [InlineData(8500, false)]
        public void A_raised_lap_never_makes_a_cage_too_long_to_lift(double lifted, bool rises)
        {
            Input input = Pile(14000, zones: new double[] { 0, 11500, 12, 20, 11500, 14000, 12, 25 });
            input.Preferences = new PilePreferences(12000, 60, 48, 48, 100, BarPastSizeChange.Smaller, maxLiftedCageLength: lifted);
            Assert.Equal(rises, Of(input.Build(), PileRules.LastBarHalfLap).Any(i => i.Data.ContainsKey("rise")));
        }

        /// <summary>A cage over a typed limit warns, and is made as it was; one just as long says nothing.</summary>
        [Theory]
        [InlineData(8000, true)]
        [InlineData(9999, true)]
        [InlineData(10000, false)]
        public void A_cage_the_crane_cannot_lift_is_drawn_with_a_warning(double lifted, bool warns)
        {
            PileSchedule plain = Pile(9000).Build(), schedule = Pile(9000, lifted).Build();
            Assert.Equal(plain.Types[0].KgPerPile, schedule.Types[0].KgPerPile);
            Issue[] over = Of(schedule, PileRules.CageOverLimit);
            Assert.Equal(warns ? 1 : 0, over.Length);
            if (!warns) return;
            Assert.Equal((IssueSeverity.Warning, "10000"), (over[0].Severity, over[0].Data["length"]));
            Assert.Empty(over[0].Blocks);
            Assert.False(schedule.Types[0].DrawingStops);
        }

        /// <summary>#1511's pile: bars added at 7,000 cross the joint at 9,500 to 11,000, so they are cut there, a lap over it.</summary>
        [Fact]
        public void A_bar_that_crosses_a_joint_is_cut_and_lapped_there()
        {
            PileSchedule schedule = Pile(18000, double.NaN, AddedBarsStart.AtZoneTop, 0, 7000, 12, 25, 7000, 18000, 16, 25).Build();
            Assert.Equal(new[] { "12x12000", "12x8500", "4x4000", "4x8500" }, Rows(schedule, BarRole.Longitudinal));
            CageLineLap[] laps = schedule.Types[0].Lines.SelectMany(l => l.Laps).ToArray();
            Assert.Equal(16, laps.Length);
            Assert.All(laps, l => Assert.Equal((9500.0, 11000.0, 25.0), (l.From, l.To, l.Bar)));
        }

        /// <summary>
        /// Without its main bars a pile of more than one cage has no joints to cut its spiral at, so it has none; one cage has.
        /// </summary>
        [Theory]
        [InlineData(double.NaN, true)]
        [InlineData(20000, false)]
        public void What_stops_the_main_bars_stops_the_spiral_of_a_pile_of_more_than_one_cage(double lifted, bool stops)
        {
            PileSchedule schedule = Pile(18000, lifted, AddedBarsStart.OneLapAbove, 0, 9000, 12, 25, 10000, 18000, 12, 25).Build();
            Assert.Equal(stops, schedule.Types[0].Blocked.Contains(BarRole.Spiral));
            Assert.Contains(BarRole.Longitudinal, schedule.Types[0].Blocked);
        }

        /// <summary>The bars above the cut-off count: 11.5 m and 1,000 of projection is over a 12 m stock bar.</summary>
        [Fact]
        public void The_projection_counts_where_the_main_bars_are_stopped()
        {
            PileSchedule schedule = Pile(11500, double.NaN, AddedBarsStart.OneLapAbove, 0, 5000, 12, 25, 6000, 11500, 12, 25).Build();
            Assert.Contains(BarRole.Spiral, schedule.Types[0].Blocked);
        }

        [Theory]
        [InlineData(1800, 3, true)]
        [InlineData(2075, 3, true)]    // leaves 275 of the 300 mm a lap must leave (#1903)
        [InlineData(2100, 3, false)]
        [InlineData(1800, 2, false)]
        [InlineData(2400, 3, false)]
        public void A_run_crossing_threes_must_advance_after_its_actual_lap(int stock, int bundle, bool impossible)
        {
            // A blank lap on H25 is 1,500 mm in its own zone but 1,800 where it enters the threes.
            var input = Pile(9000);
            input.Preferences = new PilePreferences(stock, double.NaN, 48, 48, 80, projection: 0, bottomCover: 75);
            input.Longitudinal = new List<LongitudinalZoneRow> { new LongitudinalZoneRow(0, "P1", 0, 1500, 12, 25, 2),
                new LongitudinalZoneRow(1, "P1", 1500, 9000, 6 * bundle, 16, bundle) };
            var schedule = input.Build();
            var type = schedule.Types.Single();
            Assert.Equal(impossible, type.Blocked.Contains(BarRole.Longitudinal));
            Assert.Contains(type.Bars, b => b.Role == BarRole.Spiral);
            if (!impossible) return;
            var finding = Assert.Single(Of(schedule, PileRules.LapTooLong), i => i.Data["role"] == "longitudinal");
            Assert.Equal("1800", finding.Data["lap"]);
            Assert.Equal(IssueSeverity.Warning, finding.Severity);
            Assert.NotEmpty(finding.Cells);
        }

        [Fact]
        public void A_joint_raised_out_of_threes_takes_the_lap_at_its_new_foot()
        {
            var input = Pile(40000);
            input.Preferences = new PilePreferences(12000, double.NaN, 48, 48, 100, projection: 40, bottomCover: 75,
                                                    maxLiftedCageLength: 22400);
            input.Types = new List<PileTypeRow> { new PileTypeRow(0, "P1", 1600, 100, 40000, 1) };
            input.Longitudinal = new List<LongitudinalZoneRow> { new LongitudinalZoneRow(0, "P1", 0, 20500, 24, 25, 2),
                new LongitudinalZoneRow(1, "P1", 20500, 40000, 36, 25, 3) };
            var schedule = input.Build();
            // The raised foot is in the pairs, so the next cage begins 1,500 above it, not 1,800.
            Assert.Equal(new[] { (-1000.0, 19150.0), (17650.0, 40000.0) }, schedule.Types.Single().Cages.Select(c => (c.From, c.To)));
            Assert.Equal("1", Assert.Single(Of(schedule, PileRules.BundleLapsLevel)).Data["joints"]);
        }

        [Fact]
        public void The_next_cage_starts_at_its_highest_bar_after_the_size_change_is_split()
        {
            var input = Pile(9000);
            input.Preferences = new PilePreferences(3000, double.NaN, 48, 48, 80, projection: 40, bottomCover: 75);
            input.Longitudinal = new List<LongitudinalZoneRow> { new LongitudinalZoneRow(0, "P1", 0, 1800, 12, 16, 2),
                new LongitudinalZoneRow(1, "P1", 1800, 9000, 12, 32, 2) };
            var type = input.Build().Types.Single();
            // The piece starting at -200 ends in the upper cage. No lower bar reaches that high.
            Assert.Equal((-120.0, 2800.0), (type.Cages[1].From, type.Cages[1].To));
        }

        [Theory]
        [InlineData(3299, true)]
        [InlineData(3300, false)]
        [InlineData(3400, false)]
        [InlineData(3500, false)]
        public void Threes_at_the_tail_only_change_a_lap_they_reach(int start, bool impossible)
        {
            var input = Pile(9000);
            input.Preferences = new PilePreferences(1800, double.NaN, 48, 48, 80, projection: 0, bottomCover: 100,
                barsPastZoneChange: BarsPastZoneChange.TypedLength, barsPastZoneChangeLength: 2000);
            input.Longitudinal = new List<LongitudinalZoneRow> { new LongitudinalZoneRow(0, "P1", 0, 1500, 12, 25, 2),
                new LongitudinalZoneRow(1, "P1", 1500, start, 6, 16), new LongitudinalZoneRow(2, "P1", start, 9000, 18, 16, 3) };
            var type = input.Build().Types.Single();
            // Six H25 laps at 300 mm advances. The last ends at 3,300. The tail to 3,500 is a single piece.
            Assert.Equal(impossible, type.Blocked.Contains(BarRole.Longitudinal));
            if (!impossible) Assert.Equal(18, type.Lines.Count);
        }

        // #1222, case 16. At 81 mm the second joint clears on the circle (#1946), but not by subtracting the bundle width.
        [Theory]
        [InlineData(80, 1)]
        [InlineData(81, 1)]
        [InlineData(100, 2)]
        public void Case16_checks_the_gap_between_facing_bars_at_each_cage_joint(double minimum, int warnings)
        {
            var input = Pile(24900);
            input.Preferences = new PilePreferences(12000, 43.75, 50, 48, minimum, projection: 53.125, cover: 100);
            input.Types = new List<PileTypeRow> { new PileTypeRow(0, "P1", 1000, 100, 24900, 4) };
            input.Longitudinal = new List<LongitudinalZoneRow> { new LongitudinalZoneRow(0, "P1", 0, 20900, 26, 32, 2),
                new LongitudinalZoneRow(1, "P1", 20900, 24900, 13, 32, 1) };
            input.Spiral = new List<SpiralZoneRow> { new SpiralZoneRow(0, "P1", 0, 20900, 16, 150),
                new SpiralZoneRow(1, "P1", 20900, 24900, 12, 150) };
            var schedule = input.Build();
            Assert.Equal(new[] { 12000.0, 12000.0, 5400.0 }, schedule.Types.Single().Cages.Select(c => c.To - c.From));
            var gaps = Of(schedule, PileRules.ClearSpacing).Where(i => i.Data.ContainsKey("lap")).ToList();
            Assert.Equal(warnings, gaps.Count);
            Assert.Equal(49.7, double.Parse(gaps[0].Data["clear"], System.Globalization.CultureInfo.InvariantCulture), 1);
            if (warnings == 2)
                Assert.Equal(81.4, double.Parse(gaps[1].Data["clear"], System.Globalization.CultureInfo.InvariantCulture), 1);
            Assert.Single(Of(schedule, PileRules.BundleLapsLevel));
            Assert.Empty(Of(schedule, PileRules.BundleStaggerShort));
            Assert.All(gaps, issue => Assert.Empty(issue.Blocks));
        }

        /// <summary>The test pile with H25 bars in bundles, its zones given.</summary>
        private static PileSchedule Paired(double cage, double lifted, params double[] zones)       // from, to, count, per bundle
        {
            Input input = Pile(cage, lifted);
            input.Longitudinal = Enumerable.Range(0, zones.Length / 4)
                .Select(i => new LongitudinalZoneRow(i, "P1", zones[4 * i], zones[4 * i + 1], zones[4 * i + 2], 25, (int)zones[4 * i + 3])).ToList();
            return input.Build();
        }

        private static List<(double From, double To)>[] Cut(PileSchedule schedule) =>
            schedule.Types[0].Lines.Select(l => l.Bars.Select(b => (b.From, b.To)).ToList()).ToArray();

        /// <summary>
        /// Paired bars in cages of one stock bar each lap level at every joint, like single bars, and K-15 names each lap. One
        /// line of the 24 has the bars -1,000 to 11,000, 9,500 to 21,500 and 20,000 to 30,000.
        /// </summary>
        [Fact]
        public void The_bars_of_a_bundle_lap_level_at_a_cage_joint()
        {
            PileSchedule schedule = Paired(30000, double.NaN, 0, 30000, 24, 2);
            Assert.All(Cut(schedule), bars => Assert.Equal(new[] { (-1000.0, 11000.0), (9500.0, 21500.0), (20000.0, 30000.0) }, bars));
            Issue level = Expect.Single(schedule, PileRules.BundleLapsLevel);
            Assert.Equal(IssueSeverity.Warning, level.Severity);
            Assert.Empty(level.Blocks);
            Assert.Equal(("2", "2", "9500", "11000", "20000", "21500"),
                         (level.Data["bundle"], level.Data["joints"], level.Data["from1"], level.Data["to1"], level.Data["from2"], level.Data["to2"]));
        }

        /// <summary>
        /// With two stock bars to a cage the laps inside it stay 1.3 laps, 1,950 mm, apart, and the bars still end level at the
        /// joint: 12,000 + 10,050 for the first of a pair and 10,050 + 12,000 for the second, both down to 19,550.
        /// </summary>
        [Fact]
        public void The_laps_of_a_bundle_inside_a_cage_stay_staggered()
        {
            PileSchedule schedule = Paired(40000, 24000, 0, 40000, 24, 2);
            Assert.Equal(new[] { (-1000.0, 19550.0), (18050.0, 40000.0) }, schedule.Types[0].Cages.Select(c => (c.From, c.To)));
            var cut = Cut(schedule).GroupBy(l => string.Join(" ", l)).ToDictionary(g => g.First(), g => g.Count());
            Assert.Equal(new[] { 12, 12 }, cut.Values);
            Assert.All(cut.Keys, bars => { Assert.Contains(bars, b => b.To == 19550); Assert.Contains(bars, b => b.From == 18050); });
            Assert.Equal(new[] { (-1000.0, 9050.0), (-1000.0, 11000.0) }, cut.Keys.Select(bars => bars[0]).OrderBy(b => b.Item2));
            Assert.Single(Of(schedule, PileRules.BundleLapsLevel));
        }

        /// <summary>No warning where the pairs' second bars end at the joint, 11,000: only one bar of each place laps there.</summary>
        [Fact]
        public void A_bundle_whose_second_bars_end_at_the_joint_gets_no_warning()
        {
            PileSchedule schedule = Paired(18000, double.NaN, 0, 11000, 24, 2, 11000, 18000, 12, 1);
            Assert.Equal(new[] { (-1000.0, 11000.0), (9500.0, 18000.0) }, schedule.Types[0].Cages.Select(c => (c.From, c.To)));
            Assert.Empty(Of(schedule, PileRules.BundleLapsLevel));
        }

        /// <summary>
        /// The spiral's size changes near the joint at 11,000. Its H16 lap, 768 mm along the bar, is a quarter turn, 37 mm deep:
        /// it passes the joint from 10,980 with the H16 above it, and not from 10,900, nor from below the joint.
        /// </summary>
        [Theory]
        [InlineData(10968, 16, 12, true, 80)] // only the H16 lap at its own 150 mm pitch reaches the joint
        [InlineData(10980, 16, 12, true)]
        [InlineData(10900, 16, 12, false)]
        [InlineData(11000, 16, 12, false)]      // the change is the joint: the cages' own lap
        [InlineData(11020, 16, 12, false)]      // the H16 above runs on down, away from it
        [InlineData(11020, 12, 16, true)]       // the H16 below runs on up, over it
        [InlineData(11100, 12, 16, false)]
        public void A_size_change_whose_lap_passes_a_joint_warns(double at, double above, double below, bool warns, int lowerPitch = 150)
        {
            Input input = Pile(18000);
            input.Spiral = new List<SpiralZoneRow> { new SpiralZoneRow(0, "P1", 0, at, above, 150), new SpiralZoneRow(1, "P1", at, 18000, below, lowerPitch) };
            Issue[] found = Of(input.Build(), PileRules.SpiralLapPastJoint);
            Assert.Equal(warns ? 1 : 0, found.Length);
            if (warns) Assert.Equal((IssueSeverity.Warning, at.ToString(), "11000"), (found[0].Severity, found[0].Data["at"], found[0].Data["joint"]));
        }

        /// <summary>
        /// The H25 of 12 bars run past their change to H20 at 10,400 by a 1,500 lap, 12,900 from their top, so K-04
        /// raises the lap by the 900 mm over a stock bar; the lap now ends at the existing joint and the cage lengths are given.
        /// </summary>
        [Fact]
        public void A_lap_K04_would_raise_gives_the_cages_then()
        {
            Input input = Pile(18000);
            input.Longitudinal = new List<LongitudinalZoneRow> { new LongitudinalZoneRow(0, "P1", 0, 10400, 12, 25), new LongitudinalZoneRow(1, "P1", 10400, 18000, 12, 20) };
            Issue half = Expect.Single(input.Build(), PileRules.LastBarHalfLap);
            Assert.Equal(("900", "2", "12000", "8500"),
                         (half.Data[CuttingKeys.Rise], half.Data[CuttingKeys.Cages], half.Data[CuttingKeys.Cage(1)], half.Data[CuttingKeys.Cage(2)]));
        }

        /// <summary>
        /// Limits under the stock bar (#1922): a bar that would start above the cage before it is in that cage, so no cage
        /// starts above the one before, and the spiral is cut at the joints the bars are.
        /// </summary>
        [Theory]
        [InlineData(500)]
        [InlineData(2000)]
        [InlineData(6000)]
        public void A_limit_under_the_stock_bar_keeps_the_cages_in_order(double lifted)
        {
            for (double change = 500; change < 11500; change += 250)
            {
                Input input = Pile(12000, lifted);
                input.Longitudinal = new List<LongitudinalZoneRow> { new LongitudinalZoneRow(0, "P1", 0, change, 12, 12), new LongitudinalZoneRow(1, "P1", change, 12000, 12, 32) };
                PileTypeSchedule type = input.Build().Types[0];
                for (int i = 1; i < type.Cages.Count; i++)
                    Assert.True(type.Cages[i].From >= type.Cages[i - 1].From - 1e-6 && type.Cages[i].To > type.Cages[i - 1].To, "Change at " + change);
                Assert.All(type.Cages, c => Assert.True(c.To > c.From));
                List<double> feet = type.Cages.Take(type.Cages.Count - 1).Select(c => c.To).ToList();
                Assert.All(feet, foot => Assert.Contains(Expect.Placed(type, BarRole.Spiral), b => b.To == foot));
            }
        }

        /// <summary>
        /// The second bars end at 21,500, where the cage's second stock bar does, so nothing is cut shorter to level them: the
        /// cage runs to 21,500, not 19,550.
        /// </summary>
        [Fact]
        public void Nothing_is_cut_shorter_where_the_second_bars_end_at_the_joint()
        {
            PileSchedule schedule = Paired(40000, 24000, 0, 21500, 24, 2, 21500, 40000, 12, 1);
            Assert.Equal(new[] { (-1000.0, 21500.0), (20000.0, 40000.0) }, schedule.Types[0].Cages.Select(c => (c.From, c.To)));
            Assert.Empty(Of(schedule, PileRules.BundleLapsLevel));
        }

        [Fact]
        public void A_returning_bar_that_reaches_above_the_first_cage_takes_it_into_the_second()
        {
            // The two returning H32 bars reach up to -1,280, above the H12 bars at -480.
            // Their foot at 4,350 leaves a single joint, with a 3,200 lap above it.
            Input input = Pile(12000, zones: new double[] { 0, 100, 6, 12, 100, 1150, 4, 16, 1150, 12000, 6, 32 });
            input.Preferences = new PilePreferences(12000, 100, 48, 48, 100, BarPastSizeChange.Smaller,
                AddedBarsStart.OneLapAbove, projection: 40, bottomCover: 75, maxLiftedCageLength: 2000);
            PileTypeSchedule type = input.Build().Types.Single();
            Assert.Equal(new[] { (-1280.0, 4350.0), (1150.0, 12000.0) }, type.Cages.Select(c => (c.From, c.To)));
            Assert.DoesNotContain(Expect.Placed(type, BarRole.Spiral), bar => bar.To == 1700);
        }

        /// <summary>H16 to 1,300, H20 to 1,500 and H32 below, each lapping up or down past its neighbour: the cages stay in order.</summary>
        [Fact]
        public void A_cage_that_would_start_above_the_one_before_it_is_one_with_it()
        {
            Input input = Pile(12000, 500);
            input.Longitudinal = new List<LongitudinalZoneRow>
            {
                new LongitudinalZoneRow(0, "P1", 0, 1300, 12, 16), new LongitudinalZoneRow(1, "P1", 1300, 1500, 12, 20), new LongitudinalZoneRow(2, "P1", 1500, 12000, 12, 32),
            };
            IReadOnlyList<PileCage> cages = input.Build().Types[0].Cages;
            for (int i = 1; i < cages.Count; i++) Assert.True(cages[i].From >= cages[i - 1].From, i + ": " + cages[i].From + " above " + cages[i - 1].From);
        }

        /// <summary>
        /// Pairs of 3,000 stock bars in cages of up to 8,000: at each joint both bars of a pair end and start at one level, and
        /// inside a cage no two of their laps start within 1.3 laps, 975 mm.
        /// </summary>
        [Fact]
        public void Pairs_of_many_bars_are_staggered_in_each_cage_and_level_at_each_joint()
        {
            Input input = Pile(18000, 8000);
            input.Preferences = new PilePreferences(3000, 30, 48, 48, 100, projection: 40, bottomCover: 75, maxLiftedCageLength: 8000);
            input.Longitudinal = new List<LongitudinalZoneRow> { new LongitudinalZoneRow(0, "P1", 0, 18000, 24, 25, 2) };
            PileSchedule schedule = input.Build();
            List<double> feet = schedule.Types[0].Cages.Take(schedule.Types[0].Cages.Count - 1).Select(c => c.To).ToList();
            Assert.Equal(2, feet.Count);
            List<List<(double From, double To)>> pair = Cut(schedule).GroupBy(l => string.Join(" ", l)).Select(g => g.First()).ToList();
            Assert.Equal(2, pair.Count);
            foreach (double foot in feet) Assert.All(pair, bars => Assert.Contains(bars, b => Math.Abs(b.To - foot) < 1e-6));
            List<double>[] inside = pair.Select(bars => bars.Skip(1).Where((b, i) => !feet.Any(f => Math.Abs(bars[i].To - f) < 1e-6)).Select(b => b.From).ToList()).ToArray();
            Assert.All(inside, laps => Assert.NotEmpty(laps));
            foreach (double one in inside[0])
                Assert.All(inside[1], other => Assert.True(Math.Abs(one - other) >= 975 - 1e-6, one + " and " + other));
        }

        private static PileSchedule FromBottom(double cage, double lifted = double.NaN, params double[] zones)      // from, to, count, per bundle
        {
            Input input = Pile(cage, lifted);
            input.Preferences = new PilePreferences(12000, 60, 48, 48, 100, projection: 40, bottomCover: 75, maxLiftedCageLength: lifted,
                                                    fullStockBars: FullStockBars.FromBottom);
            if (zones.Length > 0)
                input.Longitudinal = Enumerable.Range(0, zones.Length / 4)
                    .Select(i => new LongitudinalZoneRow(i, "P1", zones[4 * i], zones[4 * i + 1], zones[4 * i + 2], 25, (int)zones[4 * i + 3])).ToList();
            return input.Build();
        }

        /// <summary>
        /// 18 m with the full stock bars from the bottom (the owner's other choice, #1222): 6,000 to 18,000, and 8,500 on top, the
        /// projection's 1,000 counted. The joint is their lap, 6,000 to 7,500, and the upper spiral runs a lap past 7,500.
        /// </summary>
        [Fact]
        public void The_full_stock_bars_can_start_from_the_bottom()
        {
            PileSchedule schedule = FromBottom(18000);
            Assert.Equal(new[] { "12x12000", "12x8500" }, Rows(schedule, BarRole.Longitudinal));
            Assert.All(Cut(schedule), bars => Assert.Equal(new[] { (-1000.0, 7500.0), (6000.0, 18000.0) }, bars));
            Assert.All(schedule.Types[0].Lines, l => Assert.Equal(new[] { "P1-02", "P1-01" }, l.Bars.Select(b => b.Mark)));
            Assert.Equal(new[] { (-1000.0, 7500.0), (6000.0, 18000.0) }, schedule.Types[0].Cages.Select(c => (c.From, c.To)));
            // 49.5 + 1.5 turns of 3,107.5 and a lap of 576; then 70 + 1.5 turns.
            Assert.Equal(new[] { "13x12000", "1x10550", "19x12000", "1x5150" }, Rows(schedule, BarRole.Spiral));
            Issue lap = Expect.Single(schedule, PileRules.RunOverStock);
            Assert.Equal(("6000", "7500"), (lap.Data[CuttingKeys.LapFrom(1)], lap.Data[CuttingKeys.LapTo(1)]));
        }

        /// <summary>11.5 m: the first cage is 2,000 with a lap of 1,500, so K-11 gives the length of the first two as one, 12,500.</summary>
        [Fact]
        public void From_the_bottom_the_first_cage_is_the_short_one()
        {
            Issue split = Expect.Single(FromBottom(11500), PileRules.CageSplitByStock);
            Assert.Equal(("12500", "first"), (split.Data[CageKeys.Whole], split.Data[CageKeys.Short]));
            Assert.False(Expect.Single(Pile(11500).Build(), PileRules.CageSplitByStock).Data.ContainsKey(CageKeys.Short));
        }

        /// <summary>
        /// A pile of one zone cut from the bottom is the same pile cut from the top, turned over: its bars from the projection's
        /// top, 1,000 up, to the foot, so a level x is there cage - 1,000 - x. Single bars, pairs and threes, one, two and three
        /// stock bars to a cage.
        /// </summary>
        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        public void Cut_from_the_bottom_a_pile_is_the_one_cut_from_the_top_turned_over(int bundle)
        {
            foreach (double cage in new[] { 9000.0, 18000, 26000, 40000, 61000 })
                foreach (double lifted in new[] { double.NaN, 24000, 35000, Input.AnyCage })
                {
                    string[] top = Cut(Paired(cage, lifted, 0, cage, 12 * bundle, bundle))
                        .Select(bars => string.Join(" ", bars.Select(b => (cage - 1000 - b.To) + ".." + (cage - 1000 - b.From)).Reverse())).OrderBy(x => x).ToArray();
                    string[] bottom = Cut(FromBottom(cage, lifted, 0, cage, 12 * bundle, bundle))
                        .Select(bars => string.Join(" ", bars.Select(b => b.From + ".." + b.To))).OrderBy(x => x).ToArray();
                    Assert.Equal(top, bottom);
                }
        }

        /// <summary>
        /// Second bars that stop at 21,000 beside first ones that go on to 40,000: inside a cage their laps still stand 1.3 laps,
        /// 1,950 mm, from the first ones'.
        /// </summary>
        [Fact]
        public void From_the_bottom_a_bundles_shorter_bar_is_staggered_from_the_longer_one()
        {
            var lines = Cut(FromBottom(40000, Input.AnyCage, 0, 21000, 24, 2, 21000, 40000, 12, 1)).GroupBy(l => string.Join(" ", l)).Select(g => g.First()).ToList();
            Assert.Equal(2, lines.Count);
            double[] one = lines[0].Skip(1).Select(b => b.From).ToArray(), other = lines[1].Skip(1).Select(b => b.From).ToArray();
            Assert.All(one, x => Assert.All(other, y => Assert.True(Math.Abs(x - y) >= 1950 - 1e-6, x + " and " + y)));
        }

        /// <summary>
        /// H32 to 3,000 and H20 to 15,500, from the bottom (the user review of #2078): the H20 run is 1,080 to 15,500, 14,420, so 12,000 from
        /// 3,500 and 3,620 on top. The joint falls in the lap of the two sizes, and no bar is cut short for it.
        /// </summary>
        [Fact]
        public void The_lowest_bar_is_a_whole_one_where_the_joint_falls_in_a_size_changes_lap()
        {
            Input input = Pile(15500);
            input.Preferences = new PilePreferences(12000, 60, 48, 48, 100, projection: 40, bottomCover: 75, fullStockBars: FullStockBars.FromBottom);
            input.Longitudinal = new List<LongitudinalZoneRow> { new LongitudinalZoneRow(0, "P1", 0, 3000, 12, 32), new LongitudinalZoneRow(1, "P1", 3000, 15500, 12, 20) };
            PileSchedule schedule = input.Build();
            Assert.All(Cut(schedule), bars => Assert.Equal((3500.0, 15500.0), bars.Last()));
            Assert.Contains(Expect.Bars(schedule.Types[0], BarRole.Longitudinal), b => b.Bar == 20 && b.Length == 12000 && b.PerPile == 12);
        }

        /// <summary>
        /// Blank laps, threes to 17,400 and single bars on to 40,000, from the bottom in cages of 24,000 (the code review of #2078). The
        /// lower cage's bars start level at the joint, and no line has a bar that is nearly all lap: its shortest is over two laps.
        /// </summary>
        [Fact]
        public void No_bar_is_all_lap_where_threes_end_beside_a_joint()
        {
            Input input = Pile(40000, 24000);
            input.Preferences = new PilePreferences(12000, double.NaN, 48, 48, 100, projection: 0, bottomCover: 75, maxLiftedCageLength: 24000,
                                                    fullStockBars: FullStockBars.FromBottom);
            input.Longitudinal = new List<LongitudinalZoneRow> { new LongitudinalZoneRow(0, "P1", 0, 17400, 24, 25, 3), new LongitudinalZoneRow(1, "P1", 17400, 40000, 8, 25) };
            PileTypeSchedule type = input.Build().Types[0];
            double top = type.Cages[1].From;
            Assert.All(type.Lines.Where(l => l.Bars.Last().To == 40000), l => Assert.Contains(l.Bars, b => Math.Abs(b.From - top) < 1e-6));
            Assert.All(type.Lines.SelectMany(l => l.Bars), b => Assert.True(b.To - b.From > 2 * 1500, b.From + " to " + b.To));
        }

        /// <summary>
        /// A blank projection where the short bar on top laps across the cut-off: 11,000 less 12,000 and a lap of 1,500 puts it from -1,000 to
        /// 500. Those bars take the length of bars that lap there, 1,743; at 18,000 the lap is far below and it is 1,128 as from the top.
        /// </summary>
        [Theory]
        [InlineData(11000, FullStockBars.FromBottom, 1743)]
        [InlineData(18000, FullStockBars.FromBottom, 1128)]
        [InlineData(11000, FullStockBars.FromTop, 1128)]
        public void Bars_that_lap_at_the_cut_off_project_by_the_longer_length(double cage, FullStockBars full, double projection)
        {
            Input input = Pile(cage);
            input.Preferences = new PilePreferences(12000, 60, 48, 48, 100, projection: double.NaN, bottomCover: 75, fullStockBars: full);
            PileSchedule schedule = input.Build();
            Assert.All(schedule.Types[0].Lines, l => Assert.Equal(-projection, l.Bars[0].From));
            Assert.Equal(projection.ToString(), Expect.Single(schedule, PileRules.AutomaticProjection).Data["length"]);
        }

        /// <summary>
        /// H25 to 20,900 with a lap of 1,500 past it, 23,400 from the projection's top: three bars, the short one on top. Two hold 22,500, so K-04 raises
        /// the lap by 900 and the run is cut as two (the tests review of #2078).
        /// </summary>
        [Fact]
        public void From_the_bottom_K04_raises_the_lap_by_what_the_short_bar_on_top_adds()
        {
            Input input = Pile(32000);
            input.Preferences = new PilePreferences(12000, 60, 48, 48, 100, projection: 40, bottomCover: 75, maxLiftedCageLength: Input.AnyCage,
                                                    fullStockBars: FullStockBars.FromBottom);
            input.Longitudinal = new List<LongitudinalZoneRow> { new LongitudinalZoneRow(0, "P1", 0, 20900, 12, 25), new LongitudinalZoneRow(1, "P1", 20900, 32000, 12, 20) };
            Issue half = Of(input.Build(), PileRules.LastBarHalfLap).Single(i => i.Data[CuttingKeys.Bar] == "25");
            Assert.Equal(("900", "2"), (half.Data[CuttingKeys.Rise], half.Data[CuttingKeys.RaisedBars]));
        }

        /// <summary>
        /// Pairs of H20 to 15,000 that run on one lap past it, where the first bars change to H32 (the code review of #2078): the second bars'
        /// laps are staggered from the H20 beside them, not from the H32 below, so none is too close: 800 + 15,000 + 1,200 is 11,625 + 6,575 less a lap.
        /// </summary>
        [Fact]
        public void From_the_bottom_a_stopped_bar_is_staggered_from_the_bar_beside_it()
        {
            Input input = Pile(22000);
            input.Preferences = new PilePreferences(12000, 60, 48, 48, 100, projection: 40, bottomCover: 75, maxLiftedCageLength: Input.AnyCage,
                                                    barsPastZoneChange: BarsPastZoneChange.OneLap, fullStockBars: FullStockBars.FromBottom);
            input.Longitudinal = new List<LongitudinalZoneRow> { new LongitudinalZoneRow(0, "P1", 0, 15000, 16, 20, 2), new LongitudinalZoneRow(1, "P1", 15000, 22000, 8, 32) };
            PileSchedule schedule = input.Build();
            Assert.Empty(Of(schedule, PileRules.BundleStaggerShort));
            Assert.Equal(new[] { 6575, 11625 }, Expect.Bars(schedule.Types[0], BarRole.Longitudinal).Where(b => b.Bar == 20 && b.Length != 12000)
                                                     .Select(b => b.Length).Where(l => l == 6575 || l == 11625).OrderBy(l => l));
        }

        /// <summary>
        /// 8,000 typed, H32 to 7,500 and H25 below that run up past it (the user review of #2078): from the bottom two cages would end
        /// at 7,500. They are one, so every cage ends lower than the one above it and no spiral bar has a stretch of nothing.
        /// </summary>
        [Fact]
        public void Two_cages_that_end_at_one_level_are_one()
        {
            Input input = Pile(18000);
            input.Preferences = new PilePreferences(12000, 60, 48, 48, 100, barPastSizeChange: BarPastSizeChange.Smaller, projection: 40, bottomCover: 75,
                                                    maxLiftedCageLength: 8000, fullStockBars: FullStockBars.FromBottom);
            input.Longitudinal = new List<LongitudinalZoneRow> { new LongitudinalZoneRow(0, "P1", 0, 7500, 12, 32), new LongitudinalZoneRow(1, "P1", 7500, 18000, 12, 25) };
            PileTypeSchedule type = input.Build().Types[0];
            for (int i = 1; i < type.Cages.Count; i++) Assert.True(type.Cages[i].To > type.Cages[i - 1].To + 1, i + ": " + type.Cages[i].To);
            Assert.All(Expect.Placed(type, BarRole.Spiral), b => Assert.True(b.To > b.From, b.Mark + ": " + b.From + " to " + b.To));
        }

        /// <summary>
        /// #2083: pairs, 2,900 of single bars and pairs again. The second bars would come back within a lap, so they run on (Z-04) and it is pairs
        /// all the way. From the bottom two bars reach up to 4,900, and the stagger, 1,950, raises the joint to 6,850: 10,050 and 12,000 to a line, in
        /// either order, under bars of 9,350. Read from the zones as typed, the joint stayed at 4,900 with a bar of 3,450, nearly all lap.
        /// </summary>
        [Fact]
        public void A_joint_is_raised_for_the_bundles_that_run_on_through_single_bars()
        {
            Input input = Pile(27400);
            input.Preferences = new PilePreferences(12000, 60, 48, 48, 100, addedBarsStart: AddedBarsStart.OneLapAbove, projection: 40, bottomCover: 75,
                                                    maxLiftedCageLength: 24000, fullStockBars: FullStockBars.FromBottom);
            input.Longitudinal = new List<LongitudinalZoneRow> { new LongitudinalZoneRow(0, "P1", 0, 14500, 16, 25, 2), new LongitudinalZoneRow(1, "P1", 14500, 17400, 8, 25),
                                                                 new LongitudinalZoneRow(2, "P1", 17400, 27400, 16, 25, 2) };
            PileTypeSchedule type = input.Build().Types[0];
            Assert.Equal(new[] { (-1000.0, 8350.0), (6850.0, 27400.0) }, type.Cages.Select(k => (k.From, k.To)));
            string[] lines = type.Lines.Select(l => string.Join(" ", l.Bars.Select(b => b.From + ".." + b.To))).Distinct().OrderBy(l => l, StringComparer.Ordinal).ToArray();
            Assert.Equal(new[] { "-1000..8350 6850..16900 15400..27400", "-1000..8350 6850..18850 17350..27400" }, lines);
        }

        /// <summary>
        /// Pairs at the first bars' lap, 9,000 to 12,000, and pairs again at the joint, from 20,100: two sets of second bars, neither with a lap in
        /// the upper cage. So the joint is not raised, and the cage takes its two whole bars, −1,000 to 21,500 (ChatGPT's review of #2248).
        /// </summary>
        [Fact]
        public void A_joint_is_not_raised_for_bundles_that_are_not_the_same_bars()
        {
            Input input = Pile(30000);
            input.Preferences = new PilePreferences(12000, 60, 48, 48, 100, addedBarsStart: AddedBarsStart.AtZoneTop, projection: 40, bottomCover: 75, maxLiftedCageLength: 24000);
            double[] ends = { 0, 9000, 12000, 20100, 21000, 22000, 30000 };
            input.Longitudinal = Enumerable.Range(0, 6).Select(i => new LongitudinalZoneRow(i, "P1", ends[i], ends[i + 1], i % 2 == 0 ? 8 : 16, 25, i % 2 == 0 ? 1 : 2)).ToList();
            Assert.Equal(new[] { (-1000.0, 21500.0), (20000.0, 30000.0) }, input.Build().Types[0].Cages.Select(k => (k.From, k.To)));
        }

        /// <summary>
        /// 16 bars from end to end, named single between 12,000 and 16,000: they keep their places (Z-03), so the second bars go on past the joint and it
        /// is raised, to 19,550 from the top and 9,450 from the bottom (ChatGPT's second review of #2248).
        /// </summary>
        [Theory]
        [InlineData(FullStockBars.FromTop, 19550, 18050)]
        [InlineData(FullStockBars.FromBottom, 10950, 9450)]
        public void A_joint_is_raised_for_pairs_a_zone_names_single(FullStockBars full, double foot, double top)
        {
            Input input = Pile(30000);
            input.Preferences = new PilePreferences(12000, 60, 48, 48, 100, addedBarsStart: AddedBarsStart.AtZoneTop, projection: 40, bottomCover: 75, maxLiftedCageLength: 24000,
                                                    fullStockBars: full);
            input.Longitudinal = new List<LongitudinalZoneRow> { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 25, 2), new LongitudinalZoneRow(1, "P1", 12000, 16000, 16, 25),
                                                                 new LongitudinalZoneRow(2, "P1", 16000, 30000, 16, 25, 2) };
            PileTypeSchedule type = input.Build().Types[0];
            Assert.Equal((foot, top), (type.Cages[0].To, type.Cages[1].From));
        }

        /// <summary>
        /// A second bar that reaches the joint in one stock bar has no lap to stagger, and raises nothing (ChatGPT's third review of #2248). From the top it
        /// starts at 10,500, 11,000 above the foot at 21,500; from the bottom it ends at 21,000, 11,500 below the lower cage's top at 9,500.
        /// </summary>
        [Theory]
        [InlineData(FullStockBars.FromTop, 21500, 20000)]
        [InlineData(FullStockBars.FromBottom, 11000, 9500)]
        public void A_joint_is_not_raised_for_a_second_bar_that_reaches_it_whole(FullStockBars full, double foot, double top)
        {
            bool down = full == FullStockBars.FromTop;
            Input input = Pile(32000);
            input.Preferences = new PilePreferences(12000, 60, 48, 48, 100, addedBarsStart: AddedBarsStart.OneLapAbove, barsPastZoneChange: BarsPastZoneChange.OneLap,
                                                    projection: 40, bottomCover: 75, maxLiftedCageLength: 24000, fullStockBars: full);
            input.Longitudinal = down
                ? new List<LongitudinalZoneRow> { new LongitudinalZoneRow(0, "P1", 0, 12000, 8, 25), new LongitudinalZoneRow(1, "P1", 12000, 32000, 16, 25, 2) }
                : new List<LongitudinalZoneRow> { new LongitudinalZoneRow(0, "P1", 0, 19500, 16, 25, 2), new LongitudinalZoneRow(1, "P1", 19500, 32000, 8, 25) };
            PileTypeSchedule type = input.Build().Types[0];
            Assert.Equal((foot, top), (type.Cages[0].To, type.Cages[1].From));
        }

        /// <summary>
        /// A cage is as long as its highest and lowest bars, the staggered ones too: a pair's second H25 starts at 9,130 and the first at 10,630, so the
        /// lower cage is 15,220 and not 13,720, and K-12 says that 15,000 does not lift it.
        /// </summary>
        [Fact]
        public void A_cages_length_counts_a_bundles_staggered_bar()
        {
            Input input = Pile(24350);
            input.Preferences = new PilePreferences(6000, double.NaN, 48, 48, 100, BarPastSizeChange.Smaller, AddedBarsStart.AtZoneTop, projection: 40, bottomCover: 75,
                                                    maxLiftedCageLength: 15000, bundleLapStagger: BundleLapStagger.OneLap);
            input.Longitudinal = new List<LongitudinalZoneRow> { new LongitudinalZoneRow(0, "P1", 0, 8050, 16, 32, 2), new LongitudinalZoneRow(1, "P1", 8050, 13350, 16, 25, 2),
                                                                 new LongitudinalZoneRow(2, "P1", 13350, 24350, 8, 25) };
            PileSchedule schedule = input.Build();
            Assert.Equal((9130.0, 24350.0), (schedule.Types[0].Cages.Last().From, schedule.Types[0].Cages.Last().To));
            Assert.Equal("15220", Expect.Single(schedule, PileRules.CageOverLimit).Data[CageKeys.Length]);
        }

        /// <summary>
        /// #2190: 2,700 stock bars, blank laps: an H16's lap beside threes is under them, but an H40's from the first zone, 2,880, is not, and a line
        /// parted at a joint met it. The cut ran for ever. Now K-01 names that lap and the main bars are left out. Bars of 3,200 take it.
        /// </summary>
        [Theory]
        [InlineData(FullStockBars.FromTop)]
        [InlineData(FullStockBars.FromBottom)]
        public void A_line_parted_at_a_joint_never_cuts_for_ever(FullStockBars full)
        {
            Input Of(double stock) => new Input
            {
                Preferences = new PilePreferences(stock, double.NaN, double.NaN, double.NaN, 100, projection: 40, bottomCover: 75, maxLiftedCageLength: 5000,
                                                  barsPastZoneChange: BarsPastZoneChange.TypedLength, barsPastZoneChangeLength: 4400, fullStockBars: full),
                Types = new List<PileTypeRow> { new PileTypeRow(0, "P1", 1500, 75, 24000, 1) },
                Longitudinal = new List<LongitudinalZoneRow> { new LongitudinalZoneRow(0, "P1", 0, 2700, 12, 40), new LongitudinalZoneRow(1, "P1", 2700, 6800, 8, 16),
                                                               new LongitudinalZoneRow(2, "P1", 6800, 24000, 24, 16, 3) },
                Spiral = new List<SpiralZoneRow> { new SpiralZoneRow(0, "P1", 0, 24000, 12, 150) }, Rings = new List<RingZoneRow>(), Piles = new List<PileRow>(),
            };
            PileSchedule Built(Input i) => PileSchedule.Build(new PileProject(i.Preferences, i.Types, i.Longitudinal, i.Spiral, i.Rings, i.Piles, i.Caps));
            PileSchedule schedule = null;
            var thread = new System.Threading.Thread(() => schedule = Built(Of(2700))) { IsBackground = true };
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(20)), "still cutting after 20 s");
            Assert.True(schedule.Types[0].IsBlocked(BarRole.Longitudinal));
            Issue lap = schedule.Issues.Single(i => i.RuleId == PileRules.LapTooLong && i.Data["role"] == "longitudinal");
            Assert.Equal(("2880", "2700"), (lap.Data["lap"], lap.Data["stock"]));
            Assert.False(Built(Of(3200)).Types[0].IsBlocked(BarRole.Longitudinal));

            // A second type whose bars can be cut keeps them: the first one's lap does not reach it (the tests review of #2248).
            Input two = Of(2700);
            two.Types.Add(new PileTypeRow(1, "P2", 1500, 75, 20000, 1));
            two.Longitudinal.Add(new LongitudinalZoneRow(3, "P2", 0, 20000, 24, 16, 3));
            two.Spiral.Add(new SpiralZoneRow(1, "P2", 0, 20000, 12, 150));
            PileSchedule both = Built(two);
            Assert.Equal(new[] { true, false }, both.Types.Select(t => t.IsBlocked(BarRole.Longitudinal)));
        }
    }
}
