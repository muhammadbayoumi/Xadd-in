using System;
using System.Linq;
using mbi.rebarx.core;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>Raise lap by, where the vectors do not reach (#1628): a cell that is no length, and the row a warning points at.</summary>
    public class RaiseLapTests
    {
        // 20 H25 to 10,000 over 20 H20, laps of 60 diameters: 1,500 at the change.
        private static PileSchedule Build(double? raise, double bundle = 1, double? last = null)
            => PileSchedule.Build(new PileProject(new PilePreferences(12000, 60, 48, 48, 100, bottomCover: 75),
                new[] { new PileTypeRow(0, "P1", 1200, 75, 30000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 10000, 20, 25, bundle, raise), new LongitudinalZoneRow(1, "P1", 10000, 30000, 20, 20, raiseLapBy: last) },
                new[] { new SpiralZoneRow(0, "P1", 0, 30000, 12, 150) }, new[] { new RingZoneRow(0, "P1", 0, 30000, 16, 2000) }, new PileRow[0]));

        private static string Bars(PileSchedule schedule)
            => string.Join("; ", schedule.Types.Single().Bars.Select(b => b.Bar + " " + b.PerPile + " x " + b.Length));

        [Theory]
        [InlineData(double.NaN)]        // a text
        [InlineData(-100)]
        public void A_cell_that_is_no_length_makes_the_bars_of_a_blank_one(double raise)
        {
            Assert.Equal(Bars(Build(null)), Bars(Build(raise)));
            Assert.NotEqual(Bars(Build(null)), Bars(Build(500)));
        }

        [Fact]
        public void A_corrected_bundle_keeps_the_raise()
            => Assert.Equal(Bars(Build(500)), Bars(Build(500, bundle: 7)));

        [Fact]
        public void The_warning_points_at_the_row_it_is_typed_in()
        {
            Issue issue = Assert.Single(Build(null, last: 500).Issues, i => i.RuleId == PileRules.LapNotRaised);
            Assert.Equal(1, Assert.Single(issue.Cells).Row);
        }
    }
}
