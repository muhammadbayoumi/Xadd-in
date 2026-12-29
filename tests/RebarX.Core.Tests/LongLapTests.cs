using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using mbi.rebarx.core;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>
    /// Laps that take most of a stock bar (#1903). They are used as typed (#1839), so each stock bar reaches only a little further
    /// than the one above it, and they are too long to stagger. A cage is raised for a bundle's stagger, and a raise past the foot
    /// of the bar before the last sent the walk back up the pile: it never ended, or gave cages out of order and bars of a
    /// negative length. Each pile is cut from its top, and again turned over and cut from its bottom.
    /// </summary>
    public class LongLapTests
    {
        private const double Tol = BarCutting.Tolerance;

        // `zones` are (from, to, count, bar, bars per bundle) from the end the full stock bars start from.
        private static PileProject Pile(bool fromBottom, double stock, double lap, double limit, BundleLapStagger stagger, double[] zones,
                                        bool rounded = true, BarPastSizeChange past = BarPastSizeChange.Larger,
                                        AddedBarsStart added = AddedBarsStart.AtZoneTop, double projection = 0)
        {
            double cage = zones[zones.Length - 4];
            var main = Enumerable.Range(0, zones.Length / 5).Select(i => zones.Skip(5 * i).Take(5).ToArray());
            if (fromBottom) main = main.Reverse().Select(z => new[] { cage - z[1], cage - z[0], z[2], z[3], z[4] });
            var preferences = new PilePreferences(stock, lap, double.NaN, double.NaN, 100, past, added, roundAsCode: rounded, projection: projection,
                                                  bundleLapStagger: stagger, maxLiftedCageLength: limit,
                                                  fullStockBars: fromBottom ? FullStockBars.FromBottom : FullStockBars.FromTop);
            return new PileProject(preferences, new[] { new PileTypeRow(0, "P1", 1200, 75, cage, 1) },
                                   main.Select((z, i) => new LongitudinalZoneRow(i, "P1", z[0], z[1], z[2], z[3], z[4])),
                                   new[] { new SpiralZoneRow(0, "P1", 0, cage, 12, 150) }, new RingZoneRow[0], new PileRow[0]);
        }

        // It takes milliseconds or it never ends, so the wait can be long enough for any machine.
        internal static void Ends(Action work, Func<string> what)
        {
            Task run = Task.Run(work);
            Assert.True(Task.WhenAny(run, Task.Delay(TimeSpan.FromSeconds(30))).Result == run, what() + " was still being built after 30 s.");
            run.GetAwaiter().GetResult();     // a failure as it was thrown, not wrapped
        }

        private static readonly double[] OverPairs = { 0, 10000, 12, 40, 1, 10000, 30000, 18, 20, 2 };

        public static TheoryData<double, double, double, BundleLapStagger, double[], double[], double[]> TooLongToStagger =>
            new TheoryData<double, double, double, BundleLapStagger, double[], double[], double[]>
            {
                // Laps of 200 bar diameters, inside V-01's range, and a crane limit under the stock bar: each cage is one bar.
                { 12000, 200, 9000, BundleLapStagger.OnePointThreeLaps, OverPairs,
                  new double[] { 0, 4000, 8000, 10000, 18000 }, new double[] { 12000, 16000, 18000, 22000, 30000 } },
                // The same with room for two bars: the second is not raised to 5,600, above the first one's foot.
                { 12000, 200, 17000, BundleLapStagger.OnePointThreeLaps, OverPairs,
                  new double[] { 0, 8000, 18000 }, new double[] { 16000, 22000, 30000 } },
                { 6000, 150, 9000, BundleLapStagger.OneLap, new double[] { 0, 10000, 12, 32, 1, 10000, 30000, 18, 16, 3 },
                  new double[] { 0, 3600, 7200, 13600, 17200, 20800, 24400 }, new double[] { 8400, 12000, 16000, 19600, 23200, 26800, 30000 } },
                // The seventh bar passes the limit, and a raise by 4,800 would take its foot, 13,200, back up to the third one's.
                { 6000, 150, 13000, BundleLapStagger.OneLap, new double[] { 0, 10000, 12, 32, 1, 10000, 30000, 18, 16, 2 },
                  new double[] { 0, 7200, 17200 }, new double[] { 12000, 19600, 30000 } },
                // A raise to 7,290 would start the next cage 30 below this one: 22 cages, and not five.
                { 12000, 181.5, double.NaN, BundleLapStagger.OnePointThreeLaps, OverPairs,
                  new double[] { 0, 4740, 9480, 10000, 18370 }, new double[] { 12000, 16740, 17260, 22000, 30000 } },
                // No lap typed: 2,400, and 2,880 beside the threes, longer than the stock bar. No foot is moved to stand there.
                { 2800, double.NaN, 3300, BundleLapStagger.OneLap, new double[] { 0, 1500, 12, 40, 1, 1500, 4000, 24, 20, 2, 4000, 8000, 24, 20, 3 },
                  new double[] { 0, 800, 1500, 2940, 4220, 5580 }, new double[] { 3200, 4000, 4380, 5660, 7020, 8000 } },
            };

        /// <summary>
        /// Single bars over a smaller bar in bundles, which their long lap carries them into: no cage is raised for them, and each
        /// ends at the last of its stock bars within the crane's limit. The levels are by hand, from the end the bars are cut from:
        /// each foot a stock bar less a lap past the one before it.
        /// </summary>
        [Theory]
        [MemberData(nameof(TooLongToStagger))]
        public void Laps_too_long_to_stagger_raise_no_cage(double stock, double lap, double limit, BundleLapStagger stagger, double[] zones,
                                                           double[] tops, double[] feet)
        {
            double cage = zones[zones.Length - 4];
            Ends(() =>
            {
                foreach (bool fromBottom in new[] { false, true })
                {
                    PileTypeSchedule type = PileSchedule.Build(Pile(fromBottom, stock, lap, limit, stagger, zones)).Types.Single();
                    var cages = type.Cages.Select(c => (c.From, c.To));
                    if (fromBottom) cages = cages.Reverse().Select(c => (cage - c.To, cage - c.From));
                    Assert.Equal(tops.Zip(feet, (from, to) => (from, to)), cages);
                }
            }, () => "The pile");
        }

        /// <summary>
        /// Random piles aimed at the raise: bundles, short stock lengths, laps to within 100 mm of them, and blank ones that grow
        /// beside threes. Whatever is typed, each cage ends below the one above it, holds a stock bar of the longest line, and no
        /// bar has a length of nothing or less.
        /// </summary>
        [Fact]
        public void Each_cage_ends_below_the_one_above_it_whatever_is_typed()
        {
            for (int i = 0; i < 600; i++)
            {
                int at = i;
                Ends(() =>
                {
                    PileTypeSchedule type = PileSchedule.Build(Random(at)).Types.Single();
                    string pile = "Pile " + at + ": " + string.Join(" ", type.Cages.Select(c => c.From + ">" + c.To));
                    // The joint is the upper cage's foot, or, cut from the bottom, the lower one's top.
                    var joints = type.Cages.Select(c => at % 2 == 0 ? c.To : c.From).ToList();
                    Assert.True(joints.Zip(joints.Skip(1), (upper, lower) => lower > upper + Tol).All(below => below), pile);
                    Assert.True(type.Cages.Count <= type.Lines.Select(line => line.Bars.Count).DefaultIfEmpty(0).Max(), pile);
                    Assert.True(type.Bars.All(bar => bar.Length > 0), pile);
                }, () => "Pile " + at);
            }
        }

        private static PileProject Random(int seed)
        {
            var random = new Random(seed / 2);      // each pile from its top, then turned over
            double Pick(params double[] of) => of[random.Next(of.Length)];
            double stock = 25 * random.Next(40, 360), cage = 25 * random.Next(200, 1000), upper = Pick(25, 32, 40, 50);
            double lap = random.Next(2) == 0 ? double.NaN : Math.Floor(Math.Min(stock * (0.3 + 0.6 * random.NextDouble()), stock - 100) / upper);
            double limit = Pick(double.NaN, stock, stock + 25 * random.Next(200), 2 * stock);
            int count = random.Next(2, 5);
            double[] ends = Enumerable.Range(1, count - 1).Select(_ => 25.0 * random.Next(1, (int)cage / 25)).Concat(new[] { 0, cage }).OrderBy(x => x).ToArray();
            double[] zones = Enumerable.Range(0, count).SelectMany(i =>
            {
                double bundle = i == 0 ? Pick(1, 1, 1, 2) : Pick(1, 2, 2, 3, 3);
                return new[] { ends[i], ends[i + 1], bundle * 6 * random.Next(1, 4), i == 0 ? upper : Pick(12, 16, 20, 25, 32, 40, 50), bundle };
            }).ToArray();
            return Pile(seed % 2 == 1, stock, lap, limit, random.Next(2) == 0 ? BundleLapStagger.OneLap : BundleLapStagger.OnePointThreeLaps, zones,
                        random.Next(4) > 0, random.Next(2) == 0 ? BarPastSizeChange.Larger : BarPastSizeChange.Smaller,
                        random.Next(2) == 0 ? AddedBarsStart.AtZoneTop : AddedBarsStart.OneLapAbove, Pick(0, 40, double.NaN));
        }

        /// <summary>
        /// The issue's pile in pairs, 468 bar diameters typed: a lap leaves 300 mm of a stock bar, the least it may, so each line takes 65
        /// of them, each 300 below the one above it, and each is a cage: the shortest step a schedule can have.
        /// </summary>
        [Fact]
        public void Pairs_at_a_lap_that_leaves_300_mm_of_the_stock_bar_are_laid_300_mm_apart()
        {
            var expected = Enumerable.Range(0, 65).Select(i => (-1000.0 + 300 * i, Math.Min(11000.0 + 300 * i, 30000.0))).ToList();
            Ends(() =>
            {
                PileTypeSchedule type = PileSchedule.Build(Pile(false, 12000, 468, double.NaN, BundleLapStagger.OnePointThreeLaps,
                                                                new double[] { 0, 30000, 12, 25, 2 }, projection: 40)).Types.Single();
                Assert.Equal(12, type.Lines.Count);
                Assert.All(type.Lines, line => Assert.Equal(expected, line.Bars.Select(b => (b.From, b.To))));
                Assert.Equal(expected, type.Cages.Select(c => (c.From, c.To)));
            }, () => "The pile");
        }
    }
}
