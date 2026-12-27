using System.Globalization;
using System.Linq;
using mbi.rebarx.core;
using RebarX.Core.Tests.Support;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>
    /// The bottom cover (#1304, #1372): the clear distance from the bottom of the cage to the pile's toe, a type's own or
    /// the preferences', which P-05 adds to the cage when it holds a pile's levels against it. The project is
    /// <see cref="Input"/>'s: a 12 m cage, and two piles 12 m from cut-off (-2.5) to toe (-14.5).
    /// </summary>
    public class BottomCoverTests
    {
        private static double Number(Issue issue, string key)
        {
            return double.Parse(issue.Data[key], CultureInfo.InvariantCulture);
        }

        private static Input WithToes(double toe, PilePreferences preferences, double? typeBottomCover = null)
        {
            var input = new Input { Preferences = preferences };
            input.Types[0] = new PileTypeRow(0, "P1", 1000, 75, 12000, 2, typeBottomCover);
            input.Piles[0] = new PileRow(0, "A1", "P1", 1000.0, 2000.0, -2.5, toe);
            input.Piles[1] = new PileRow(1, "A2", "P1", 1003.6, 2000.0, -2.5, toe);
            return input;
        }

        private static PilePreferences Bottom(double bottomCover)
        {
            return new PilePreferences(12000, 40, 60, 40, 100, bottomCover: bottomCover);
        }

        [Fact]
        public void A_blank_bottom_cover_takes_75_mm()
        {
            PileSchedule schedule = WithToes(-14.5, Bottom(double.NaN)).Build();

            Expect.Only(schedule, PileRules.LevelsDoNotHoldCage, PileRules.TransverseAboveToe);
            var found = schedule.Issues.Where(i => i.RuleId == PileRules.LevelsDoNotHoldCage).ToList();
            Assert.Equal(2, found.Count);
            Assert.Equal(new[] { "A1", "A2" }, found.Select(i => i.Data["pile"]).ToArray());
            foreach (Issue issue in found)
            {
                Assert.Equal("cage", issue.Data["problem"]);
                Assert.Equal(75.0, Number(issue, "bottomCover"));
                Assert.Equal(12000.0, Number(issue, "cage"));
                Assert.Equal(12000.0, Number(issue, "length"), 9);
                Assert.Equal("bottomCover", issue.Data.Keys.Last());
                Assert.Empty(issue.Blocks);
            }
            Assert.Equal(75.0, PilePreferences.DefaultBottomCover);
        }

        [Fact]
        public void A_cage_with_room_for_its_bottom_cover_is_not_warned()
        {
            Assert.Equal(PileRules.RingGapsDiffer, Assert.Single(WithToes(-14.575, Bottom(double.NaN)).Build().Issues).RuleId);
        }

        [Fact]
        public void A_cage_1_mm_short_of_room_for_its_bottom_cover_is_warned()
        {
            PileSchedule schedule = WithToes(-14.574, Bottom(double.NaN)).Build();

            Assert.Equal(2, schedule.Issues.Count(i => i.RuleId == PileRules.LevelsDoNotHoldCage));
        }

        [Fact]
        public void A_type_s_own_bottom_cover_wins()
        {
            Expect.Only(WithToes(-14.5, Bottom(75), typeBottomCover: 0).Build(), PileRules.TransverseAboveToe);

            PileSchedule schedule = WithToes(-14.575, Bottom(0), typeBottomCover: 100).Build();

            Expect.Only(schedule, PileRules.LevelsDoNotHoldCage);
            var levels = schedule.Issues.Where(i => i.RuleId == PileRules.LevelsDoNotHoldCage).ToList();
            Assert.All(levels, i => Assert.Equal(100.0, Number(i, "bottomCover")));
            Assert.Equal(2, levels.Count);
        }

        [Fact]
        public void The_warning_names_the_bottom_cover_cell()
        {
            Issue own = WithToes(-14.5, Bottom(0), typeBottomCover: 75).Build().Issues.First();
            Assert.Equal(4, own.Cells.Count);
            Expect.Cell(own.Cells[0], PileTables.Piles, 0, PileTables.CutOff);
            Expect.Cell(own.Cells[1], PileTables.Piles, 0, PileTables.Toe);
            Expect.Cell(own.Cells[2], PileTables.Types, 0, PileTables.CageLength);
            Expect.Cell(own.Cells[3], PileTables.Types, 0, PileTables.BottomCover);

            Issue taken = WithToes(-14.5, Bottom(75)).Build().Issues.First();
            Assert.Equal(4, taken.Cells.Count);
            Expect.Cell(taken.Cells[3], PileTables.Settings, 0, PileTables.BottomCover);
        }

        [Fact]
        public void A_bottom_cover_of_0_is_cited_too()
        {
            // 11.9 m from cut-off to toe: the 12 m cage is too long with no bottom cover; the 0's cell still names where
            // the cage's room was set (#1304 part b).
            Issue own = WithToes(-14.4, Bottom(75), typeBottomCover: 0).Build().Issues.First();
            Issue taken = WithToes(-14.4, Bottom(0)).Build().Issues.First();

            Assert.Equal(4, own.Cells.Count);
            Expect.Cell(own.Cells[2], PileTables.Types, 0, PileTables.CageLength);
            Expect.Cell(own.Cells[3], PileTables.Types, 0, PileTables.BottomCover);
            Assert.Equal(0.0, Number(own, "bottomCover"));
            Assert.Equal(4, taken.Cells.Count);
            Expect.Cell(taken.Cells[3], PileTables.Settings, 0, PileTables.BottomCover);
        }

        [Fact]
        public void Leaving_the_parameter_out_means_no_bottom_cover()
        {
            Assert.Equal(0.0, new PilePreferences(12000, 40, 60, 40, 100).BottomCover);
            Assert.Null(new PileTypeRow(0, "P1", 1000, 75, 12000, 2).BottomCover);
            Assert.Equal(PileRules.RingGapsDiffer, Assert.Single(new Input().Build().Issues).RuleId);
        }

        [Theory]
        [InlineData(-1.0, null)]                    // the type's own
        [InlineData(501.0, null)]
        [InlineData(double.NaN, null)]
        [InlineData(null, -1.0)]                    // the preferences', which the type takes
        [InlineData(null, 600.0)]
        public void A_bottom_cover_out_of_range_is_refused_and_stops_only_P05(double? type, double? preferences)
        {
            // 11.9 m from cut-off to toe: the 12 m cage would be warned with any valid bottom cover.
            PileSchedule schedule = WithToes(-14.4, Bottom(preferences ?? 0), type).Build();

            Expect.Only(schedule, PileRules.ValueImpossible);
            Issue issue = Expect.Single(schedule, PileRules.ValueImpossible);
            Assert.Empty(issue.Blocks);
            Assert.Equal(PileTables.BottomCover, issue.Data["field"]);
            Assert.Equal(0.0, Number(issue, "min"));
            Assert.Equal(500.0, Number(issue, "max"));
            Assert.False(issue.Data.ContainsKey("above"));
            Assert.Single(issue.Cells);
            if (type.HasValue)
            {
                Assert.Equal("P1", issue.Data["type"]);
                Expect.Cell(issue.Cells[0], PileTables.Types, 0, PileTables.BottomCover);
            }
            else
            {
                Assert.False(issue.Data.ContainsKey("type"));
                Expect.Cell(issue.Cells[0], PileTables.Settings, 0, PileTables.BottomCover);
            }
            Assert.Equal(4, Expect.Type(schedule, "P1").Bars.Count);
        }

        [Theory]
        [InlineData(0.0)]
        [InlineData(500.0)]
        public void Zero_and_500_are_accepted(double bottomCover)
        {
            PileSchedule own = WithToes(-30, Bottom(0), typeBottomCover: bottomCover).Build();
            PileSchedule taken = WithToes(-30, Bottom(bottomCover)).Build();

            Assert.DoesNotContain(own.Issues, i => i.RuleId == PileRules.ValueImpossible);
            Assert.DoesNotContain(taken.Issues, i => i.RuleId == PileRules.ValueImpossible);
        }

        [Fact]
        public void A_preferences_bottom_cover_no_type_takes_is_not_read()
        {
            Expect.Only(WithToes(-14.5, Bottom(600), typeBottomCover: 0).Build(), PileRules.TransverseAboveToe);
        }
    }
}
