using System.Linq;
using mbi.rebarx.core;
using RebarX.Core.Tests.Support;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>
    /// What a type's schedule carries of its piles below the cage (#1523 part a): the toes, the shaft left under the cage and
    /// the bottom cover. The project is <see cref="Input"/>'s: a 12 m cage and two piles cut off at -2.5.
    /// </summary>
    public class BelowCageTests
    {
        private static PileTypeSchedule P1(double? cutOff1, double? toe1, double? cutOff2, double? toe2, double cage = 12000,
                                           double bottomCover = double.NaN, double? own = null)
        {
            var input = new Input { Preferences = new PilePreferences(12000, 40, 60, 40, 100, bottomCover: bottomCover) };
            input.Types[0] = new PileTypeRow(0, "P1", 1000, 75, cage, 2, own);
            input.Piles[0] = new PileRow(0, "A1", "P1", 1000.0, 2000.0, cutOff1, toe1);
            input.Piles[1] = new PileRow(1, "A2", "P1", 1003.6, 2000.0, cutOff2, toe2);
            return Expect.Type(input.Build(), "P1");
        }

        private static void Is(double least, double most, PileRange actual)
        {
            Assert.NotNull(actual);
            Assert.Equal(least, actual.Least, 6);
            Assert.Equal(most, actual.Most, 6);
        }

        [Fact]
        public void One_toe_gives_both_ends_alike()
        {
            PileTypeSchedule type = P1(-2.5, -18.5, -2.5, -18.5);
            Is(-18.5, -18.5, type.Toe);
            Is(4000, 4000, type.BelowCage);
        }

        [Fact]
        public void Two_toes_give_the_deepest_and_the_highest_and_the_least_and_the_most_below_the_cage()
        {
            PileTypeSchedule type = P1(-2.5, -20.0, -2.5, -18.5);
            Is(-20.0, -18.5, type.Toe);
            Is(4000, 5500, type.BelowCage);
        }

        [Fact]
        public void Two_cut_offs_with_one_length_leave_one_length_below_the_cage()
        {
            // -2.4 - -18.4 and -2.5 - -18.5 are 16 m each, and differ in their last binary digits.
            PileTypeSchedule type = P1(-2.4, -18.4, -2.5, -18.5);
            Is(-18.5, -18.4, type.Toe);
            Is(4000, 4000, type.BelowCage);
            Assert.Equal(type.BelowCage.Least, type.BelowCage.Most);
            Assert.Null(type.CutOff);
        }

        [Theory]
        [InlineData(-2.5, null)]              // a blank toe
        [InlineData(null, -18.5)]             // a blank cut-off
        [InlineData(-2.5, -1500.0)]           // a refused toe (V-01, below -1000 m)
        [InlineData(-1500.0, -1501.0)]        // both refused
        [InlineData(12500.0, -18.5)]          // a refused cut-off alone (V-01, over 10000 m)
        [InlineData(-18.5, -2.5)]             // a toe above its cut-off (P-05)
        public void One_pile_without_its_two_levels_leaves_the_type_without_them(double? cutOff, double? toe)
        {
            PileTypeSchedule type = P1(-2.5, -18.5, cutOff, toe);
            Assert.Null(type.Toe);
            Assert.Null(type.BelowCage);
            Assert.Equal(75, type.BottomCover);
        }

        [Fact]
        public void A_type_whose_piles_are_only_a_typed_number_has_no_toe()
        {
            var input = new Input();
            input.Piles.Clear();
            PileTypeSchedule type = Expect.Type(input.Build(), "P1");
            Assert.Null(type.Toe);
            Assert.Null(type.BelowCage);
        }

        [Fact]
        public void A_cage_longer_than_its_pile_leaves_nothing_below_it()
        {
            // P-05 reports that pile, as it did. The other has 4 m left.
            var input = new Input();
            input.Piles[0] = new PileRow(0, "A1", "P1", 1000.0, 2000.0, -2.5, -12.5);
            input.Piles[1] = new PileRow(1, "A2", "P1", 1003.6, 2000.0, -2.5, -18.5);
            PileSchedule schedule = input.Build();
            Is(0, 4000, Expect.Type(schedule, "P1").BelowCage);
            Assert.Equal("A1", schedule.Issues.Single(i => i.RuleId == PileRules.LevelsDoNotHoldCage).Data["pile"]);
        }

        [Fact]
        public void A_refused_cage_length_leaves_the_toe_and_no_length_below_the_cage()
        {
            PileTypeSchedule type = P1(-2.5, -18.5, -2.5, -18.5, cage: -1);
            Is(-18.5, -18.5, type.Toe);
            Assert.Null(type.BelowCage);
        }

        [Theory]
        [InlineData(double.NaN, null, 75.0)]       // blank everywhere: the default
        [InlineData(100.0, null, 100.0)]           // Settings'
        [InlineData(100.0, 50.0, 50.0)]            // the type's own
        [InlineData(100.0, 0.0, 0.0)]
        [InlineData(-1.0, null, null)]             // Settings' refused
        [InlineData(-1.0, 50.0, 50.0)]             // refused, but the type gives its own
        [InlineData(100.0, -1.0, null)]            // the type's own refused
        public void The_bottom_cover_is_the_one_the_type_takes(double settings, double? own, double? expected)
        {
            Assert.Equal(expected, P1(-2.5, -18.5, -2.5, -18.5, bottomCover: settings, own: own).BottomCover);
        }
    }
}
