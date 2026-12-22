using System;
using System.Collections.Generic;
using mbi.rebarx.core;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>
    /// The spacers of a pile's cage (#1132): a level takes one spacer per foot of the pile's diameter and at least the
    /// fewest, and the levels stand from the top of the cage to its bottom, at most a spacing apart, as a published
    /// drilled-shaft contract's clause and the owner's choice (#1132 -7888654155) give them.
    /// </summary>
    public sealed class SpacersTests
    {
        [Theory]
        [InlineData(600, 4, 4)]       // under 2 feet: the fewest decides
        [InlineData(1200, 4, 4)]      // just under 4 feet
        [InlineData(1219.2, 4, 4)]    // exactly 4 feet: 4, never 5
        [InlineData(9448.800000000001, 4, 31)]  // 31 feet as 304.8 * 31 computes it: the division lands a hair above 31
        [InlineData(1220, 4, 5)]      // a part of a foot past 4 counts as a whole one
        [InlineData(1500, 4, 5)]      // 4.92 feet
        [InlineData(2400, 4, 8)]      // 7.87 feet
        [InlineData(1500, 6, 6)]      // a fewest above the rule
        [InlineData(900, 1, 3)]       // just under 3 feet, with no fewest above it
        public void A_level_gets_one_spacer_per_foot_of_diameter_and_at_least_the_fewest(double pileDiameter, int fewest,
                                                                                        int expected)
        {
            Assert.Equal(expected, Spacers.PerLevel(pileDiameter, fewest));
        }

        [Theory]
        [InlineData(0, 4, "pileDiameter")]
        [InlineData(double.NaN, 4, "pileDiameter")]
        [InlineData(double.PositiveInfinity, 4, "pileDiameter")]
        [InlineData(1000, 0, "fewest")]
        public void A_per_level_input_out_of_range_is_refused(double pileDiameter, int fewest, string name)
        {
            ArgumentOutOfRangeException refused =
                Assert.Throws<ArgumentOutOfRangeException>(() => Spacers.PerLevel(pileDiameter, fewest));

            Assert.Equal(name, refused.ParamName);
        }

        [Fact]
        public void The_levels_run_from_the_top_at_the_spacing_and_end_at_the_bottom()
        {
            IReadOnlyList<double> levels = Spacers.Levels(18000, 2400);

            Assert.Equal(new[] { 0.0, 2400.0, 4800.0, 7200.0, 9600.0, 12000.0, 14400.0, 16800.0, 18000.0 }, levels);
            Assert.Equal(9, levels.Count);
        }

        [Fact]
        public void A_cage_that_is_a_multiple_of_the_spacing_ends_on_one_level()
        {
            IReadOnlyList<double> levels = Spacers.Levels(12000, 2400);

            Assert.Equal(new[] { 0.0, 2400.0, 4800.0, 7200.0, 9600.0, 12000.0 }, levels);
            Assert.Equal(6, levels.Count);

            // A cage a hair longer takes the same number of levels: the bottom stands for the level that falls within a
            // hair of it.
            IReadOnlyList<double> aHairLonger = Spacers.Levels(12000.0000001, 2400);

            Assert.Equal(6, aHairLonger.Count);
            Assert.Equal(12000.0000001, aHairLonger[5]);
        }

        [Fact]
        public void A_cage_shorter_than_the_spacing_has_a_level_at_each_end()
        {
            Assert.Equal(new[] { 0.0, 1000.0 }, Spacers.Levels(1000, 2400));
        }

        [Fact]
        public void Many_levels_do_not_drift()
        {
            IReadOnlyList<double> levels = Spacers.Levels(30000, 0.1);

            Assert.Equal(300001, levels.Count);
            Assert.Equal(29999.9, levels[299999], 9);
        }

        [Theory]
        [InlineData(0, 2400, "cageLength")]
        [InlineData(-1, 2400, "cageLength")]
        [InlineData(18000, 0, "spacing")]
        [InlineData(18000, double.NaN, "spacing")]
        public void A_levels_input_out_of_range_is_refused(double cageLength, double spacing, string name)
        {
            ArgumentOutOfRangeException refused =
                Assert.Throws<ArgumentOutOfRangeException>(() => Spacers.Levels(cageLength, spacing));

            Assert.Equal(name, refused.ParamName);
        }

        [Fact]
        public void A_pile_takes_its_spacers_per_level_times_its_levels()
        {
            Assert.Equal(36, Spacers.PerPile(1200, 4, 18000, 2400));     // 4 a level on 9 levels
            Assert.Equal(30, Spacers.PerPile(1500, 4, 12000, 2400));     // 5 a level on 6 levels
        }
    }
}
