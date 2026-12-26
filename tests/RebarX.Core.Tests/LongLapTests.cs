using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using mbi.rebarx.core;
using RebarX.Core.Tests.Support;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>
    /// A lap just under the stock length (#1903). It is used as typed (#1839), so each stock bar reaches only a little further
    /// than the one above it, and a bar line takes hundreds or thousands of them. The pile is the issue's: 12 H25 in a 30 m cage,
    /// cut from 12 m bars, with no rounding.
    /// </summary>
    public class LongLapTests
    {
        private static PileProject Project(double lap, bool oneCage, double bundle)
        {
            var preferences = new PilePreferences(12000, lap, double.NaN, double.NaN, 100, roundAsCode: false, projection: 40,
                                                  maxLiftedCageLength: oneCage ? Input.AnyCage : double.NaN);
            return new PileProject(preferences, new[] { new PileTypeRow(0, "P1", 1200, 100, 30000, 1) },
                                   new[] { new LongitudinalZoneRow(0, "P1", 0, 30000, 12, 25, bundle) },
                                   new[] { new SpiralZoneRow(0, "P1", 0, 30000, 12, 150) },
                                   new[] { new RingZoneRow(0, "P1", 0, 30000, 20, 2000) }, new PileRow[0]);
        }

        // The work of a schedule, as the memory it asks for: the same on a slow machine and a fast one.
        private static double BytesPerStockBar(double lap, bool oneCage, double bundle, out int stockBars)
        {
            PileProject project = Project(lap, oneCage, bundle);
            long before = GC.GetAllocatedBytesForCurrentThread();
            PileSchedule schedule = PileSchedule.Build(project);
            long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            stockBars = schedule.Types.Single().Lines.Sum(line => line.Bars.Count);
            return (double)bytes / stockBars;
        }

        /// <summary>
        /// Laps that leave 100 mm and 25 mm of the stock bar: four times the stock bars take four times the work, not sixteen. A
        /// blank crane limit makes a cage of each stock bar, and one that lifts any cage makes one of them all.
        /// </summary>
        [Theory]
        [InlineData(false, 1)]
        [InlineData(true, 1)]
        [InlineData(false, 2)]
        [InlineData(true, 2)]
        public void Four_times_the_stock_bars_take_four_times_the_work(bool oneCage, double bundle)
        {
            BytesPerStockBar(400, oneCage, bundle, out _);      // what is made once, on the first build

            double few = BytesPerStockBar(476, oneCage, bundle, out int fewer), many = BytesPerStockBar(479, oneCage, bundle, out int more);

            Assert.Equal((12 * 191, 12 * 761), (fewer, more));
            Assert.True(many < 1.5 * few, "A stock bar took " + few.ToString("N0") + " bytes among " + fewer + ", and " + many.ToString("N0")
                                          + " among " + more + ".");
        }

        /// <summary>
        /// The issue's lap of 479 bar diameters leaves 25 mm: 761 whole stock bars to a line, each 25 below the one above it, and a
        /// cage of each. The main bars at one place fill the circle many times over, so none is clear of the next: the chord
        /// between two places is 0, less a bar.
        /// </summary>
        [Fact]
        public void A_lap_that_leaves_25_mm_lays_each_bar_25_mm_below_the_one_above()
        {
            PileTypeSchedule type = PileSchedule.Build(Project(479, false, 1)).Types.Single();
            var expected = Enumerable.Range(0, 761).Select(i => (-1000.0 + 25 * i, 11000.0 + 25 * i)).ToList();

            Assert.Equal(12, type.Lines.Count);
            Assert.All(type.Lines, line => Assert.Equal(expected, line.Bars.Select(b => (b.From, b.To))));
            Assert.Equal(expected, type.Cages.Select(c => (c.From, c.To)));
            CageLap lap = Assert.Single(type.Laps);
            Assert.Equal((-975, 29975), (lap.From, lap.To));
            Assert.True(type.BarsCollide);
        }

        [Fact]
        public void The_clear_spacing_there_is_none_and_the_laps_are_one()
        {
            Issue spacing = Expect.Single(PileSchedule.Build(Project(479, true, 1)), PileRules.ClearSpacing);

            Assert.Equal((IssueSeverity.Error, "-975", "29975", "12", "-25"),
                         (spacing.Severity, spacing.Data["from"], spacing.Data["to"], spacing.Data["count"], spacing.Data["clear"]));
        }

        /// <summary>
        /// Single bars over a smaller bar in bundles, which their long lap carries them into. A cage there ends higher for the
        /// bundle's stagger, and these laps are too long to stagger: raised so far, the next cage started where this one did, and
        /// the walk down the pile never ended. The first has laps V-01 passes, 200 bar diameters, and the second none typed.
        /// </summary>
        [Theory]
        [InlineData(12000, 200, double.NaN, 40, 20, 2, BundleLapStagger.OnePointThreeLaps)]
        [InlineData(3000, double.NaN, double.NaN, 32, 16, 3, BundleLapStagger.OnePointThreeLaps)]
        [InlineData(6000, 150, 9000, 32, 16, 3, BundleLapStagger.OneLap)]
        public void A_cage_never_starts_where_the_one_above_it_did(double stock, double lap, double limit, double above, double below, int bundle,
                                                                   BundleLapStagger stagger)
        {
            var preferences = new PilePreferences(stock, lap, double.NaN, double.NaN, 100, projection: 40, bundleLapStagger: stagger,
                                                  maxLiftedCageLength: limit);
            var project = new PileProject(preferences, new[] { new PileTypeRow(0, "P1", 1200, 75, 30000, 1) },
                                          new[] { new LongitudinalZoneRow(0, "P1", 0, 10000, 12, above), new LongitudinalZoneRow(1, "P1", 10000, 30000, 18, below, bundle) },
                                          new[] { new SpiralZoneRow(0, "P1", 0, 30000, 12, 150) }, new RingZoneRow[0], new PileRow[0]);

            // It takes milliseconds or it never ends, so the wait can be long enough for any machine.
            PileSchedule schedule = null;
            var building = new Thread(() => schedule = PileSchedule.Build(project)) { IsBackground = true };
            building.Start();
            Assert.True(building.Join(TimeSpan.FromSeconds(30)), "The schedule was still being built after 30 s.");

            IReadOnlyList<PileCage> cages = schedule.Types.Single().Cages;
            Assert.True(cages.Count > 1);
            Assert.All(cages.Skip(1).Zip(cages, (lower, upper) => (lower, upper)), pair => Assert.True(pair.lower.From > pair.upper.From && pair.lower.To > pair.upper.To));
            Assert.All(cages, cage => Assert.True(cage.To - cage.From <= schedule.Preferences.CageLimit + BarCutting.Tolerance));
            Assert.Equal(30000, cages[cages.Count - 1].To);
        }
    }
}
