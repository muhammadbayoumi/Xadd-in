using System;
using System.Collections.Generic;
using System.Linq;
using mbi.rebarx.core;
using RebarX.Core.Tests.Support;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>The longitudinal bar lines and laps a <see cref="PileTypeSchedule"/> carries for the drawing.</summary>
    public class CageLineTests
    {
        [Fact]
        public void A_run_of_one_stock_bar_is_one_bar_and_no_lap()
        {
            var input = new Input();

            PileSchedule schedule = input.Build();

            Expect.Only(schedule);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Equal(16, p1.Lines.Count);
            foreach (CageLine line in p1.Lines)
                ExpectLine(line, ("P1-01", 0, 12000, 20));
            Assert.Empty(p1.Laps);
            MatchesSchedule(p1);
        }

        [Fact]
        public void A_ring_of_the_bars_own_size_does_not_mark_them()
        {
            // The default T16 rings over the whole cage give a ring bar with the run's own from, to and size: every bar
            // line still takes the longitudinal bar's mark alone.
            var input = new Input().WithLongitudinal(0, 12000, 16, 16);

            PileSchedule schedule = input.Build();

            Expect.Only(schedule);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Equal(16, p1.Lines.Count);
            foreach (CageLine line in p1.Lines)
                ExpectLine(line, ("P1-01", 0, 12000, 16));
            MatchesSchedule(p1);
        }

        [Fact]
        public void The_study_example_stops_ten_lines_and_laps_ten()
        {
            var input = new Input
            {
                Preferences = Input.With(lapLong: 60, lapSpiral: 60, lapRing: 60),
                Types = new List<PileTypeRow> { new PileTypeRow(0, "P1", 1200, 75, 18000, 2) },
                Spiral = new List<SpiralZoneRow>
                {
                    new SpiralZoneRow(0, "P1", 0, 3000, 12, 100),
                    new SpiralZoneRow(1, "P1", 3000, 18000, 12, 150),
                },
                Rings = new List<RingZoneRow> { new RingZoneRow(0, "P1", 0, 18000, 20, 2000) },
                Piles = new List<PileRow>
                {
                    new PileRow(0, "A1", "P1", 1000.0, 2000.0, -2.5, -20.575),
                    new PileRow(1, "A2", "P1", 1003.6, 2000.0, -2.5, -20.575),
                },
            }.WithLongitudinal(0, 10000, 20, 25, 10000, 18000, 10, 25);

            PileSchedule schedule = input.Build();

            Expect.Only(schedule, PileRules.RunOverStock);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Equal(20, p1.Lines.Count);
            // The ten lines that stop end at 10000, the zone's end (#1494, BarsPastZoneChange None).
            for (int i = 0; i < 10; i++)
                ExpectLine(p1.Lines[i], ("P1-03", 0, 10000, 25));
            for (int i = 10; i < 20; i++)
                ExpectLine(p1.Lines[i], ("P1-01", 0, 12000, 25), ("P1-02", 10500, 18000, 25));
            ExpectLaps(p1.Laps, (10500, 12000));
            Assert.Equal(new[] { ("P1-01", 12000, 10), ("P1-02", 7500, 10), ("P1-03", 10000, 10) },
                         Expect.Bars(p1, BarRole.Longitudinal).Select(b => (b.Mark, b.Length, b.PerPile)));
            MatchesSchedule(p1);
        }

        [Fact]
        public void The_lines_that_stop_come_first_even_where_their_lap_reaches_the_bottom()
        {
            // The four lines that stop at 11500 run their lap to the cage bottom (BarsPastZoneChange OneLap). They come
            // first all the same, with the four that stop at 6000, before the last zone's eight lines.
            var input = new Input { Preferences = Input.With(pastChange: BarsPastZoneChange.OneLap) }
                .WithLongitudinal(0, 6000, 16, 20, 6000, 11500, 12, 20, 11500, 12000, 8, 20);

            PileSchedule schedule = input.Build();

            Expect.Only(schedule, PileRules.BarsOutsideZone);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Equal(16, p1.Lines.Count);
            for (int i = 0; i < 4; i++)
                ExpectLine(p1.Lines[i], ("P1-01", 0, 12000, 20));
            for (int i = 4; i < 8; i++)
                ExpectLine(p1.Lines[i], ("P1-02", 0, 6800, 20));
            for (int i = 8; i < 16; i++)
                ExpectLine(p1.Lines[i], ("P1-01", 0, 12000, 20));
            Assert.Empty(p1.Laps);
            MatchesSchedule(p1);
        }

        [Fact]
        public void A_size_change_laps_every_line_where_the_sizes_meet()
        {
            var input = new Input().WithLongitudinal(0, 6000, 16, 25, 6000, 12000, 16, 20);

            PileSchedule schedule = input.Build();

            Expect.Only(schedule);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Equal(16, p1.Lines.Count);
            foreach (CageLine line in p1.Lines)
            {
                ExpectLine(line, ("P1-01", 0, 7000, 25), ("P1-02", 6000, 12000, 20));
                Assert.Equal(new[] { 1, 2 }, line.Bars.Select(b => b.Run));     // one line, two runs (#1582's review)
            }
            ExpectLaps(p1.Laps, (6000, 7000));
            MatchesSchedule(p1);
        }

        [Fact]
        public void A_type_without_its_spiral_keeps_its_bar_lines_and_laps()
        {
            // No spiral rows: the spiral and the rings stop, so the cage is not checked and S-01 does not run. The
            // longitudinal bars are cut all the same, with their lines and laps.
            var input = new Input { Spiral = new List<SpiralZoneRow>() }.WithLongitudinal(0, 6000, 16, 25, 6000, 12000, 16, 20);

            PileSchedule schedule = input.Build();

            Expect.Single(schedule, PileRules.NoZones);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.False(p1.IsBlocked(BarRole.Longitudinal));
            Assert.True(p1.IsBlocked(BarRole.Spiral));
            Assert.Equal(16, p1.Lines.Count);
            foreach (CageLine line in p1.Lines)
                ExpectLine(line, ("P1-01", 0, 7000, 25), ("P1-02", 6000, 12000, 20));
            ExpectLaps(p1.Laps, (6000, 7000));
            MatchesSchedule(p1);
        }

        [Fact]
        public void A_run_of_three_stock_bars_gives_each_its_mark()
        {
            var input = new Input
            {
                Types = new List<PileTypeRow> { new PileTypeRow(0, "P1", 1000, 75, 30000, 2) },
                Longitudinal = new List<LongitudinalZoneRow> { new LongitudinalZoneRow(0, "P1", 0, 30000, 16, 20) },
                Spiral = new List<SpiralZoneRow> { new SpiralZoneRow(0, "P1", 0, 30000, 10, 150) },
                Rings = new List<RingZoneRow> { new RingZoneRow(0, "P1", 0, 30000, 16, 2500) },
                Piles = new List<PileRow>
                {
                    new PileRow(0, "A1", "P1", 1000.0, 2000.0, -2.5, -32.575),
                    new PileRow(1, "A2", "P1", 1003.6, 2000.0, -2.5, -32.575),
                },
            };

            PileSchedule schedule = input.Build();

            Expect.Only(schedule, PileRules.RunOverStock);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Equal(16, p1.Lines.Count);
            foreach (CageLine line in p1.Lines)
                ExpectLine(line, ("P1-01", 0, 12000, 20), ("P1-01", 11200, 23200, 20), ("P1-02", 22400, 30000, 20));
            ExpectLaps(p1.Laps, (11200, 12000), (22400, 23200));
            Assert.Equal(new[] { ("P1-01", 32), ("P1-02", 16) },
                         Expect.Bars(p1, BarRole.Longitudinal).Select(b => (b.Mark, b.PerPile)));
            MatchesSchedule(p1);
        }

        [Fact]
        public void A_bundles_staggered_run_of_three_stock_bars_gives_each_its_mark()
        {
            // A_run_of_three_stock_bars_gives_each_its_mark's bars, 2 to a bundle (#1582's review): each second bar starts
            // with a 10,950 bar, 12,000 less 1.3 x 800 rounded down to 25, so its laps run 1,050 above the first bar's, and
            // its run is 10,950 + 12,000 + 8,650, sharing the full bar with the first run.
            var input = new Input
            {
                Types = new List<PileTypeRow> { new PileTypeRow(0, "P1", 1000, 75, 30000, 2) },
                Longitudinal = new List<LongitudinalZoneRow> { new LongitudinalZoneRow(0, "P1", 0, 30000, 16, 20, 2) },
                Spiral = new List<SpiralZoneRow> { new SpiralZoneRow(0, "P1", 0, 30000, 10, 150) },
                Rings = new List<RingZoneRow> { new RingZoneRow(0, "P1", 0, 30000, 16, 2500) },
                Piles = new List<PileRow>
                {
                    new PileRow(0, "A1", "P1", 1000.0, 2000.0, -2.5, -32.575),
                    new PileRow(1, "A2", "P1", 1003.6, 2000.0, -2.5, -32.575),
                },
            };

            PileSchedule schedule = input.Build();

            Expect.Only(schedule, PileRules.RunOverStock);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Equal(16, p1.Lines.Count);
            for (int i = 0; i < 8; i++)
                ExpectLine(p1.Lines[i], ("P1-01", 0, 12000, 20), ("P1-01", 11200, 23200, 20), ("P1-02", 22400, 30000, 20));
            for (int i = 8; i < 16; i++)
                ExpectLine(p1.Lines[i], ("P1-03", 0, 10950, 20), ("P1-01", 10150, 22150, 20), ("P1-04", 21350, 30000, 20));
            ExpectLaps(p1.Laps, (10150, 10950), (11200, 12000), (21350, 22150), (22400, 23200));
            Assert.Equal(new[] { ("P1-01", 16), ("P1-02", 8), ("P1-03", 8), ("P1-01", 8), ("P1-04", 8) },
                         Expect.Placed(p1, BarRole.Longitudinal).Select(b => (b.Mark, b.PerPile)));
            // both runs start, end and are sized alike, so only the run number tells their bars apart; the cage carries it,
            // since identical bars of two runs share one mark (#1459, #1582's review)
            Assert.Single(Expect.Placed(p1, BarRole.Longitudinal).Select(b => (b.From, b.To, b.Bar.Bar)).Distinct());
            for (int i = 0; i < 16; i++)
                Assert.All(p1.Lines[i].Bars, b => Assert.Equal(i < 8 ? 1 : 2, b.Run));
            MatchesSchedule(p1);
        }

        [Fact]
        public void A_bundles_staggered_first_bar_a_whole_stock_bar_long_is_drawn_under_the_whole_bars_mark()
        {
            // The vector bundle-first-bar-whole-25-mm (#1582's review): each second bar starts one lap above 7,085, at 5,685,
            // with a 5,990 staggered first bar, cut to 6,000, so its run is 3 x 6,000 + 1,425, the three under one mark.
            PileSchedule schedule = PileSchedule.Build(PileVectorTheories.CaseInput("bundle-first-bar-whole-25-mm"));

            PileTypeSchedule d1000 = Expect.Type(schedule, "D1000");
            List<CageLine> second = d1000.Lines.Where(l => Math.Abs(l.Bars[0].From - 5685) < 1e-6).ToList();
            Assert.Equal(13, second.Count);
            foreach (CageLine line in second)
            {
                ExpectLine(line, ("D1000-01", 5685, 11675, 32), ("D1000-01", 10275, 16275, 32),
                           ("D1000-01", 14875, 20875, 32), ("D1000-03", 19475, 20900, 32));
                Assert.All(line.Bars, b => Assert.Equal(2, b.Run));
            }
            Assert.All(d1000.Lines.Except(second), l => Assert.All(l.Bars, b => Assert.Equal(1, b.Run)));
            MatchesSchedule(d1000);
        }

        [Theory]
        [InlineData(1, 2, 43.75, BundleLapStagger.OnePointThreeLaps)]      // #1624: a second bar added below the top
        [InlineData(1, 3, 43.75, BundleLapStagger.OnePointThreeLaps)]      // the second and third added together
        [InlineData(2, 3, 43.75, BundleLapStagger.OnePointThreeLaps)]      // a third added beside a pair
        [InlineData(1, 3, 70, BundleLapStagger.OnePointThreeLaps)]         // laps so long that some depths clear no first bar
        [InlineData(1, 3, 43.75, BundleLapStagger.OneLap)]
        public void No_two_laps_of_a_bundle_start_within_a_stagger_wherever_its_bars_are_added(int above, int bundle, double laps,
                                                                                            BundleLapStagger option)
        {
            double lap = laps * 32, stagger = option == BundleLapStagger.OneLap ? lap : 1.3 * lap;
            int cut = 0;
            for (double from = 1000; from <= 20000; from += 100)
            {
                var input = new Input
                {
                    Preferences = Input.With(lapLong: laps, stagger: option),
                    Types = new List<PileTypeRow> { new PileTypeRow(0, "P1", 1000, 75, 24900, 1) },
                    Longitudinal = new List<LongitudinalZoneRow>
                    {
                        new LongitudinalZoneRow(0, "P1", 0, from, 13 * above, 32, above),
                        new LongitudinalZoneRow(1, "P1", from, 20900, 13 * bundle, 32, bundle),
                        new LongitudinalZoneRow(2, "P1", 20900, 24900, 13, 32),
                    },
                    Spiral = new List<SpiralZoneRow> { new SpiralZoneRow(0, "P1", 0, 24900, 10, 150) },
                    Rings = new List<RingZoneRow> { new RingZoneRow(0, "P1", 0, 24900, 16, 2500) },
                    Piles = new List<PileRow> { new PileRow(0, "A1", "P1", 1000.0, 2000.0, -2.5, -27.4) },
                };
                PileTypeSchedule p1 = Expect.Type(input.Build(), "P1");
                Assert.Equal(13 * bundle, p1.Lines.Count);

                // The 13 places are alike, so the lines that differ are one bundle's bars; only bars with no lap can be alike in it.
                List<List<double>> bars = p1.Lines.GroupBy(l => string.Join(" ", l.Bars.Select(b => b.From + "-" + b.To)))
                                            .Select(g => { Assert.True(g.Count() == 13 || g.First().Bars.Count == 1, "From " + from + ": " + g.Count() + " bars lap alike."); return g.First().Bars.Skip(1).Select(b => b.From).ToList(); })
                                            .ToList();
                for (int i = 0; i < bars.Count; i++)
                    for (int j = 0; j < i; j++)
                        foreach (double one in bars[i])
                            foreach (double other in bars[j])
                            {
                                cut++;
                                Assert.True(Math.Abs(one - other) >= stagger - 1e-6,
                                    "From " + from + ": laps at " + one + " and " + other + ", under " + stagger + " apart.");
                            }
            }
            Assert.True(cut > 100, "Compared " + cut + " laps.");
        }

        [Fact]
        public void A_run_within_the_tolerance_of_two_groups_keeps_its_own_groups_marks()
        {
            // Zones 1 and 2 are a millionth of a millimetre long or less, so the three lines that stop run, one lap past
            // their zones (BarsPastZoneChange OneLap), to 15800, 15800.00000075 and 15800.0000015: the middle one lies
            // within the tolerance of two groups. It takes the marks of the one it joined, the first.
            var input = new Input
            {
                Preferences = Input.With(pastChange: BarsPastZoneChange.OneLap),
                Types = new List<PileTypeRow> { new PileTypeRow(0, "P1", 1000, 75, 30000, 2) },
                Longitudinal = new List<LongitudinalZoneRow>
                {
                    new LongitudinalZoneRow(0, "P1", 0, 15000, 4, 20),
                    new LongitudinalZoneRow(1, "P1", 15000, 15000.00000075, 3, 20),
                    new LongitudinalZoneRow(2, "P1", 15000.00000075, 15000.0000015, 2, 20),
                    new LongitudinalZoneRow(3, "P1", 15000.0000015, 30000, 1, 20),
                },
                Spiral = new List<SpiralZoneRow> { new SpiralZoneRow(0, "P1", 0, 30000, 10, 150) },
                Rings = new List<RingZoneRow> { new RingZoneRow(0, "P1", 0, 30000, 16, 2500) },
                Piles = new List<PileRow>
                {
                    new PileRow(0, "A1", "P1", 1000.0, 2000.0, -2.5, -32.575),
                    new PileRow(1, "A2", "P1", 1003.6, 2000.0, -2.5, -32.575),
                },
            };

            PileSchedule schedule = input.Build();

            Expect.Only(schedule, PileRules.RunOverStock, PileRules.BarsOutsideZone);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Equal(4, p1.Lines.Count);
            ExpectLine(p1.Lines[0], ("P1-01", 0, 12000, 20), ("P1-03", 11200, 15800.0000015, 20));
            ExpectLine(p1.Lines[1], ("P1-01", 0, 12000, 20), ("P1-04", 11200, 15800.00000075, 20));
            ExpectLine(p1.Lines[2], ("P1-01", 0, 12000, 20), ("P1-04", 11200, 15800, 20));
            ExpectLine(p1.Lines[3], ("P1-01", 0, 12000, 20), ("P1-01", 11200, 23200, 20), ("P1-02", 22400, 30000, 20));
            ExpectLaps(p1.Laps, (11200, 12000), (22400, 23200));
            MatchesSchedule(p1);
        }

        [Fact]
        public void A_run_that_joins_an_older_group_keeps_that_groups_marks()
        {
            // Two lines stop at 11200, running their lap to the bottom (BarsPastZoneChange OneLap) to form (0, 12000), then
            // return from 10700 and stop at 11800 to form (10700, 12000). The six full-length lines then join (0, 12000),
            // the older group.
            var input = new Input { Preferences = Input.With(pastChange: BarsPastZoneChange.OneLap) }
                .WithLongitudinal(0, 11200, 8, 20, 11200, 11500, 6, 20, 11500, 11800, 8, 20, 11800, 12000, 6, 20);

            PileSchedule schedule = input.Build();

            Expect.Only(schedule, PileRules.BarsOutsideZone);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Equal(8, p1.Lines.Count);
            for (int i = 0; i < 2; i++)
                ExpectLine(p1.Lines[i], ("P1-01", 0, 12000, 20), ("P1-02", 10700, 12000, 20));
            for (int i = 2; i < 8; i++)
                ExpectLine(p1.Lines[i], ("P1-01", 0, 12000, 20));
            ExpectLaps(p1.Laps, (10700, 12000));
            MatchesSchedule(p1);
        }

        [Fact]
        public void A_bar_added_where_one_stopped_shares_the_matching_cut()
        {
            var input = new Input
            {
                Preferences = Input.With(addedStart: AddedBarsStart.OneLapAbove),
                Types = new List<PileTypeRow> { new PileTypeRow(0, "P1", 1000, 75, 18000, 2) },
                Spiral = new List<SpiralZoneRow> { new SpiralZoneRow(0, "P1", 0, 18000, 10, 150) },
                Rings = new List<RingZoneRow> { new RingZoneRow(0, "P1", 0, 18000, 16, 2500) },
                Piles = new List<PileRow>
                {
                    new PileRow(0, "A1", "P1", 1000.0, 2000.0, -2.5, -20.575),
                    new PileRow(1, "A2", "P1", 1003.6, 2000.0, -2.5, -20.575),
                },
            }.WithLongitudinal(0, 6000, 16, 20, 6000, 12000, 8, 20, 12000, 18000, 16, 20);

            PileSchedule schedule = input.Build();

            Expect.Only(schedule, PileRules.RunOverStock, PileRules.BarsOutsideZone, PileRules.CageEndRingLeftOut);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Equal(16, p1.Lines.Count);
            for (int i = 0; i < 8; i++)
                ExpectLine(p1.Lines[i], ("P1-01", 0, 12000, 20), ("P1-02", 11200, 18000, 20));
            for (int i = 8; i < 16; i++)
                ExpectLine(p1.Lines[i], ("P1-03", 0, 6000, 20), ("P1-02", 11200, 18000, 20));
            ExpectLaps(p1.Laps, (11200, 12000));
            MatchesSchedule(p1);
        }

        [Fact]
        public void A_blocked_longitudinal_bar_type_has_no_lines_and_no_laps()
        {
            var input = new Input().WithLongitudinal(0, 12000, 0, 20);     // no bars to lay

            PileSchedule schedule = input.Build();

            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.True(p1.IsBlocked(BarRole.Longitudinal));
            Assert.Empty(p1.Lines);
            Assert.Empty(p1.Laps);
        }

        [Fact]
        public void A_lap_of_half_a_stock_bar_has_its_lines_and_its_laps()
        {
            // K-01 warns of the T32 lap, 3200 of a 6000 bar, and it is used: the T32 bars stand 0 to 6000 and 2800 to 8200, and the
            // T25, lapped 2500, 5000 to 11000 and 8500 to 12000.
            var input = new Input { Preferences = Input.With(stock: 6000, lapLong: 100) }.WithLongitudinal(0, 5000, 16, 32, 5000, 12000, 16, 25);

            PileSchedule schedule = input.Build();

            Assert.Empty(Expect.Single(schedule, PileRules.LapTooLong).Blocks);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Equal(16, p1.Lines.Count);
            Assert.All(p1.Lines, line => Assert.Equal(new[] { (0.0, 6000.0), (2800.0, 8200.0), (5000.0, 11000.0), (8500.0, 12000.0) },
                                                      line.Bars.Select(b => (b.From, b.To))));
            Assert.Equal(new[] { (2800.0, 8200.0), (8500.0, 11000.0) }, p1.Laps.Select(l => (l.From, l.To)));
        }

        [Theory]
        [InlineData(20.0)]
        [InlineData(25.0)]     // the size changes at 6 m, so the rings sit inside the bars' arrangement
        public void A_lap_no_stock_bar_can_cut_leaves_no_lines_and_no_laps(double upper)
        {
            // 100 x 20 = 2000 of a 1000 bar, and the lap a blank takes is longer than the bar too (K-01).
            var input = new Input { Preferences = Input.With(stock: 1000, lapLong: 100) }
                .WithLongitudinal(0, 6000, 16, upper, 6000, 12000, 16, 20);

            PileSchedule schedule = input.Build();

            Assert.Contains((OutputKind.LongitudinalBars, "P1"),
                            schedule.Issues.Single(i => i.RuleId == PileRules.LapTooLong && i.Data["role"] == "longitudinal")
                                           .Blocks.Select(b => (b.Kind, b.Subject)));
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.True(p1.IsBlocked(BarRole.Longitudinal));
            Assert.Empty(p1.Lines);
            Assert.Empty(p1.Laps);
        }

        [Fact]
        public void Case_04s_size_change_is_a_lap_of_1500_sized_by_the_larger_bar()
        {
            // The owner's question on docs/rebarx/cases/04-smaller-bars-below, sheet 2 (#1583): 12 H25 to 5,000, then 12 H20 to
            // 9,000, at 60 bar diameters, the larger bars running on.
            CageLineLap lap = SizeChangeLap(25, 20, BarPastSizeChange.Larger);

            Assert.Equal((5000, 6500, 1500, 25), (lap.From, lap.To, lap.Length, lap.Bar));
            Assert.Equal(new[] { ("P1-01", 1, 25.0), ("P1-02", 2, 20.0) },
                         new[] { lap.Above, lap.Below }.Select(b => (b.Mark, b.Run, b.Bar)));
        }

        [Theory]
        [InlineData(25, 20, BarPastSizeChange.Smaller, 3500, 5000)]     // the T20 bars run up
        [InlineData(20, 25, BarPastSizeChange.Larger, 3500, 5000)]      // the T25 bars run up
        [InlineData(20, 25, BarPastSizeChange.Smaller, 5000, 6500)]     // the T20 bars run down
        public void At_a_size_change_the_chosen_bar_runs_on_by_the_larger_bars_lap(double above, double below, BarPastSizeChange past,
                                                                                  double from, double to)
        {
            CageLineLap lap = SizeChangeLap(above, below, past);

            Assert.Equal((from, to, 1500, 25), (lap.From, lap.To, lap.Length, lap.Bar));
        }

        [Fact]
        public void A_line_with_a_lap_in_a_run_and_one_at_a_size_change_gives_both_top_down()
        {
            // 16 T25 to 15,000 at 40 bar diameters is 12,000 + 5,000, lapped 1,000, and laps the T20 below by 1,000.
            PileTypeSchedule p1 = Expect.Type(Pile18000().WithLongitudinal(0, 15000, 16, 25, 15000, 18000, 16, 20).Build(), "P1");

            Assert.Equal(16, p1.Lines.Count);
            foreach (CageLine line in p1.Lines)
            {
                ExpectLineLaps(line, (11000, 12000, 25), (15000, 16000, 25));
                Assert.Equal(new[] { true, false }, line.Laps.Select(l => l.Above.Run == l.Below.Run));
                Assert.All(line.Laps, (l, i) => { Assert.Same(line.Bars[i], l.Above); Assert.Same(line.Bars[i + 1], l.Below); });
            }
        }

        [Fact]
        public void Each_bar_of_a_bundle_has_its_own_laps_at_its_own_level()
        {
            // A_bundles_staggered_run_of_three_stock_bars_gives_each_its_mark's bars over 18,000: the second bars lap 1,050 higher.
            Input input = Pile18000();
            input.Longitudinal = new List<LongitudinalZoneRow> { new LongitudinalZoneRow(0, "P1", 0, 18000, 16, 20, 2) };

            PileTypeSchedule p1 = Expect.Type(input.Build(), "P1");

            Assert.Equal(16, p1.Lines.Count);
            for (int i = 0; i < 16; i++)
                if (i < 8) ExpectLineLaps(p1.Lines[i], (11200, 12000, 20));
                else ExpectLineLaps(p1.Lines[i], (10150, 10950, 20));
        }

        [Theory]
        [InlineData(3000, 8000, 9000)]      // it runs on to 9,000, 1,000 beside the bar added at 8,000
        [InlineData(3500, 8000, 9500)]      // an overlap longer than a lap also stays
        public void An_overlap_of_a_line_that_stops_and_comes_back_is_sized_by_no_bar(double pastLength, double from, double to)
        {
            // 1,000 is one lap of the T25 bars, but it is what a typed length leaves, not a lap: no bar sizes it (#1583).
            Input input = Pile18000().WithLongitudinal(0, 6000, 20, 25, 6000, 9000, 10, 25, 9000, 18000, 20, 25);
            input.Preferences = Input.With(addedStart: AddedBarsStart.OneLapAbove, pastChange: BarsPastZoneChange.TypedLength,
                                           pastChangeLength: pastLength);

            PileTypeSchedule p1 = Expect.Type(input.Build(), "P1");

            List<CageLine> back = p1.Lines.Where(l => l.Bars[0].To < 12000).ToList();
            Assert.Equal(10, back.Count);
            foreach (CageLine line in back)
                ExpectLineLaps(line, (from, to, double.NaN));
            foreach (CageLine line in p1.Lines.Except(back))
                ExpectLineLaps(line, (11000, 12000, 25));
        }

        [Fact]
        public void A_size_change_lap_cut_short_by_the_cages_bottom_is_sized_by_no_bar()
        {
            // The T25 bars would run 1,000 past 11,400; the cage ends 600 below it. A change just a lap up is a whole lap.
            PileTypeSchedule cut = Expect.Type(new Input().WithLongitudinal(0, 11400, 16, 25, 11400, 12000, 16, 20).Build(), "P1");
            PileTypeSchedule whole = Expect.Type(new Input().WithLongitudinal(0, 11000, 16, 25, 11000, 12000, 16, 20).Build(), "P1");

            Assert.All(cut.Lines, line => ExpectLineLaps(line, (11400, 12000, double.NaN)));
            Assert.All(whole.Lines, line => ExpectLineLaps(line, (11000, 12000, 25)));
        }

        [Fact]
        public void A_size_change_lap_is_whole_where_the_upper_runs_last_bar_starts_inside_it()
        {
            // The T16 bars run a T32 lap, 1,280, past 11,000, to 12,280: 12,000, then a last bar from 11,360, inside that lap.
            Input input = Pile18000().WithLongitudinal(0, 11000, 16, 16, 11000, 18000, 16, 32);
            input.Preferences = Input.With(pastSize: BarPastSizeChange.Smaller);
            PileTypeSchedule p1 = Expect.Type(input.Build(), "P1");

            Assert.All(p1.Lines, line => ExpectLineLaps(line, (11360, 12000, 16), (11000, 12280, 32)));
        }

        [Fact]
        public void A_size_change_lap_with_a_bar_that_stops_before_it_ends_is_sized_by_no_bar()
        {
            // The T25 bars run 1,000 past 5,000; eight of the T20 bars they lap stop at 5,300, 300 into that lap.
            PileTypeSchedule p1 = Expect.Type(
                Pile18000().WithLongitudinal(0, 5000, 16, 25, 5000, 5300, 16, 20, 5300, 18000, 8, 20).Build(), "P1");

            List<CageLine> stopped = p1.Lines.Where(l => l.Bars.Last().To < 18000).ToList();
            Assert.Equal((16, 8), (p1.Lines.Count, stopped.Count));
            Assert.All(stopped, line => ExpectLineLaps(line, (5000, 5300, double.NaN)));
            Assert.All(p1.Lines.Except(stopped), line => ExpectLineLaps(line, (5000, 6000, 25), (16200, 17000, 20)));
        }

        [Fact]
        public void A_line_that_changes_size_then_stops_and_comes_back_sizes_the_first_lap_alone()
        {
            // The T25 bars start a lap above 3,000. Ten lines stop at 6,000, run on 3,000, and come back at 8,000.
            Input input = Pile18000().WithLongitudinal(0, 3000, 20, 20, 3000, 6000, 20, 25, 6000, 9000, 10, 25, 9000, 18000, 20, 25);
            input.Preferences = Input.With(pastChange: BarsPastZoneChange.TypedLength, pastChangeLength: 3000);

            PileTypeSchedule p1 = Expect.Type(input.Build(), "P1");

            List<CageLine> back = p1.Lines.Where(l => l.Bars.Count == 3 && Math.Abs(l.Bars[1].To - 9000) < 1e-6).ToList();
            Assert.Equal((20, 10), (p1.Lines.Count, back.Count));
            Assert.All(back, line => ExpectLineLaps(line, (2000, 3000, 25), (8000, 9000, double.NaN)));
            Assert.All(p1.Lines.Except(back), line => ExpectLineLaps(line, (2000, 3000, 25), (13000, 14000, 25)));
        }

        private static CageLineLap SizeChangeLap(double above, double below, BarPastSizeChange past)
        {
            Input input = Pile18000().WithLongitudinal(0, 5000, 12, above, 5000, 9000, 12, below);
            input.Preferences = Input.With(lapLong: 60, pastSize: past);
            input.Types = new List<PileTypeRow> { new PileTypeRow(0, "P1", 1000, 75, 9000, 1) };
            input.Spiral = new List<SpiralZoneRow> { new SpiralZoneRow(0, "P1", 0, 9000, 10, 150) };
            input.Rings = new List<RingZoneRow> { new RingZoneRow(0, "P1", 0, 9000, 16, 2500) };
            input.Piles = new List<PileRow> { new PileRow(0, "A1", "P1", 1000.0, 2000.0, -2.5, -11.5) };
            PileTypeSchedule p1 = Expect.Type(input.Build(), "P1");
            Assert.Equal(12, p1.Lines.Count);
            List<CageLineLap> laps = p1.Lines.Select(line => Assert.Single(line.Laps)).ToList();
            Assert.Single(laps.Select(l => (l.From, l.To, l.Bar, l.Above.Mark, l.Below.Mark)).Distinct());
            return laps[0];
        }

        /// <summary>P1, 1,000 mm across with a cage of 18,000, its spiral and rings over it all; the test gives its bars.</summary>
        private static Input Pile18000()
        {
            return new Input
            {
                Types = new List<PileTypeRow> { new PileTypeRow(0, "P1", 1000, 75, 18000, 1) },
                Spiral = new List<SpiralZoneRow> { new SpiralZoneRow(0, "P1", 0, 18000, 10, 150) },
                Rings = new List<RingZoneRow> { new RingZoneRow(0, "P1", 0, 18000, 16, 2500) },
                Piles = new List<PileRow> { new PileRow(0, "A1", "P1", 1000.0, 2000.0, -2.5, -20.575) },
            };
        }

        private static void ExpectLineLaps(CageLine line, params (double From, double To, double Bar)[] expected)
        {
            Assert.Equal(expected.Select(l => (l.From, l.To, l.To - l.From, l.Bar)),
                         line.Laps.Select(l => (Math.Round(l.From, 6), Math.Round(l.To, 6), Math.Round(l.Length, 6), l.Bar)));
        }

        private static void ExpectLine(CageLine line, params (string Mark, double From, double To, double Bar)[] expected)
        {
            Assert.Equal(expected.Length, line.Bars.Count);
            for (int i = 0; i < expected.Length; i++)
            {
                CageBar actual = line.Bars[i];
                Assert.Equal(expected[i].Mark, actual.Mark);
                Assert.Equal(expected[i].From, actual.From, 6);
                Assert.Equal(expected[i].To, actual.To, 6);
                Assert.Equal(expected[i].Bar, actual.Bar);
            }
        }

        private static void ExpectLaps(IReadOnlyList<CageLap> laps, params (double From, double To)[] expected)
        {
            Assert.Equal(expected.Length, laps.Count);
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.Equal(expected[i].From, laps[i].From, 6);
                Assert.Equal(expected[i].To, laps[i].To, 6);
            }
        }

        /// <summary>
        /// Every bar on every line carries a longitudinal schedule bar's mark, matches its diameter and rounded cut length,
        /// and each longitudinal schedule bar appears on the lines as many times as its <see cref="ScheduleBar.PerPile"/>.
        /// </summary>
        private static void MatchesSchedule(PileTypeSchedule type, int step = 25)
        {
            Dictionary<string, ScheduleBar> longitudinal = Expect.Bars(type, BarRole.Longitudinal)
                .ToDictionary(b => b.Mark);
            Dictionary<string, int> counts = longitudinal.Keys.ToDictionary(m => m, m => 0);
            foreach (CageBar bar in type.Lines.SelectMany(l => l.Bars))
            {
                Assert.True(longitudinal.ContainsKey(bar.Mark), "Unknown mark " + bar.Mark + ".");
                ScheduleBar scheduled = longitudinal[bar.Mark];
                Assert.Equal(scheduled.Bar, bar.Bar);
                Assert.Equal(scheduled.Length, BarCutting.RoundUp(bar.To - bar.From, step));
                counts[bar.Mark]++;
            }
            foreach (ScheduleBar scheduled in longitudinal.Values)
                Assert.Equal(scheduled.PerPile, counts[scheduled.Mark]);
        }
    }
}
