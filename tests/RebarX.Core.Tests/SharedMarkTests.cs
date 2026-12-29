using System.Linq;
using mbi.rebarx.core;
using RebarX.Core.Tests.Support;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>One schedule row for identical cuts, with each place still counted separately.</summary>
    public class SharedMarkTests
    {
        /// <summary>The last whole stock bar and the other run's stock bars all share a mark.</summary>
        [Fact]
        public void Whole_bars_share_a_mark_inside_and_across_runs()
        {
            var schedule = PileVectorTheories.Schedule("count-drop-zone-end");
            Expect.Only(schedule, PileRules.ClearSpacing, PileRules.RunOverStock, PileRules.CageSplitByStock);
            var type = Assert.Single(schedule.Types);
            Assert.Equal(new[] { (32.0, 12000, 52), (32.0, 5400, 13) },
                type.Bars.Where(b => b.Role == BarRole.Longitudinal).Select(b => (b.Bar, b.Length, b.PerPile)));
            Assert.Equal(new[] { 26, 13, 13 }, type.Placements.Where(p => p.Bar == type.Bars[0]).Select(p => p.PerPile));
        }

        /// <summary>Each run keeps the notice for its own overlap.</summary>
        [Fact]
        public void Two_runs_with_the_same_last_mark_keep_both_notices()
        {
            var schedule = PileVectorTheories.Schedule("cages-blank-lap-beside-threes");
            Expect.Only(schedule, PileRules.BundleChange, PileRules.LapTooLong, PileRules.ClearSpacing,
                        PileRules.BundleStaggerShort, PileRules.LastBarHalfLap, PileRules.LapOnLap, PileRules.BundleLapsLevel);
            Assert.Equal(2, schedule.Issues.Count(i => i.RuleId == PileRules.LapOnLap && i.Data[CuttingKeys.Mark] == "P1-01"));
        }

        /// <summary>Changing any printed dimension or the size keeps the cuts separate.</summary>
        [Theory]
        [InlineData("workbook-spiral", "W", 2, 3, "Length", PileRules.CageShorterThanDiameter)]
        [InlineData("size-change-larger-runs-on", "C", 7, 9, "A")]
        [InlineData("example-p1", "P1", 4, 6, "B", PileRules.TransverseAboveToe, PileRules.RunOverStock, PileRules.CageSplitByStock)]
        [InlineData("size-change-options", "M2", 1, 2, "Bar", PileRules.ClearSpacing, PileRules.CageSplitByStock, PileRules.ZonesDoNotCover, PileRules.CageEndRingLeftOut)]
        public void One_difference_keeps_two_marks(string id, string type, int first, int second, string difference, params string[] rules)
        {
            var schedule = PileVectorTheories.Schedule(id);
            Expect.Only(schedule, rules);
            var bars = Expect.Type(schedule, type).Bars;
            ScheduleBar a = bars[first - 1], b = bars[second - 1];
            Assert.NotEqual(a.Mark, b.Mark);
            Assert.Equal((a.Role, a.Shape), (b.Role, b.Shape));
            Assert.Equal(difference == "Length", a.Length != b.Length);
            Assert.Equal(difference == "Bar", a.Bar != b.Bar);
            Assert.Equal(difference == "A", a.A != b.A);
            Assert.Equal(difference == "B", a.B != b.B);
        }

        /// <summary>Rings and spirals keep separate marks even at the same diameter.</summary>
        [Fact]
        public void Rings_and_spirals_have_separate_marks()
        {
            var input = new Input();
            input.Rings[0] = new RingZoneRow(0, "P1", 0, 12000, 10, 2500);
            var schedule = input.Build();
            Expect.Only(schedule);
            var bars = Assert.Single(schedule.Types).Bars;
            var ring = Assert.Single(bars, b => b.Role == BarRole.Ring);
            Assert.Contains(bars, b => b.Role == BarRole.Spiral && b.Bar == ring.Bar && b.Mark != ring.Mark);
        }

        /// <summary>Equal cuts in different types belong to different schedules.</summary>
        [Fact]
        public void A_mark_belongs_to_one_type()
        {
            var input = new Input();
            input.Types.Add(new PileTypeRow(1, "P2", 1000, 75, 12000, 1));
            input.Longitudinal.Add(new LongitudinalZoneRow(1, "P2", 0, 12000, 16, 20));
            input.Spiral.Add(new SpiralZoneRow(1, "P2", 0, 12000, 10, 150));
            input.Rings.Add(new RingZoneRow(1, "P2", 0, 12000, 16, 2500));
            input.Piles.Add(new PileRow(2, "B1", "P2", null, null, null, null));
            var schedule = input.Build();
            Expect.Only(schedule);
            Assert.Equal(new[] { "P1-01", "P2-01" }, schedule.Types.Select(type => Assert.Single(type.Bars, b => b.Role == BarRole.Longitudinal).Mark));
        }
    }
}
