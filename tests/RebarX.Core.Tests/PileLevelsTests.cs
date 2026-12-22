using System;
using mbi.rebarx.core;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>
    /// The levels around a pile's cut-off (#1175, the owner's answers at #1132 -7888654155): the platform, the top of the
    /// concrete, the cut-off, the cage's bottom and the toe, with the gap from the cage to the toe and the bored depth.
    /// </summary>
    public sealed class PileLevelsTests
    {
        [Fact]
        public void The_levels_follow_from_the_cut_off_the_cage_and_the_over_casting()
        {
            PileLevels levels = PileLevels.Of(-2.5, -21.0, 18000, 1000, 0.0);

            Assert.Equal(-1.5, levels.TopOfConcrete, 9);
            Assert.Equal(-20.5, levels.CageBottom, 9);
            Assert.Equal(500, levels.GapBelowCage, 9);
            Assert.Equal(21.0, levels.BoredDepth.Value, 9);
            Assert.Equal(0.0, levels.Platform.Value, 9);
            Assert.Equal(-2.5, levels.CutOff, 9);
            Assert.Equal(-21.0, levels.Toe, 9);
        }

        [Fact]
        public void The_bored_depth_runs_from_the_platform_to_the_toe()
        {
            PileLevels levels = PileLevels.Of(-2.5, -21.0, 18000, 1000, 1.2);

            Assert.Equal(1.2, levels.Platform.Value, 9);
            Assert.Equal(22.2, levels.BoredDepth.Value, 9);
        }

        [Fact]
        public void A_pile_without_a_platform_has_no_bored_depth()
        {
            PileLevels levels = PileLevels.Of(-2.5, -21.0, 18000, 1000, null);

            Assert.Null(levels.Platform);
            Assert.Null(levels.BoredDepth);
            Assert.Equal(-1.5, levels.TopOfConcrete, 9);
            Assert.Equal(-20.5, levels.CageBottom, 9);
            Assert.Equal(500, levels.GapBelowCage, 9);
            Assert.Equal(-2.5, levels.CutOff, 9);
            Assert.Equal(-21.0, levels.Toe, 9);
        }

        [Fact]
        public void No_over_casting_puts_the_concrete_at_the_cut_off()
        {
            Assert.Equal(-2.5, PileLevels.Of(-2.5, -21.0, 18000, 0, null).TopOfConcrete, 9);
        }

        [Fact]
        public void The_default_over_casting_is_1000_mm()
        {
            Assert.Equal(1000, PileLevels.DefaultOverCasting);
        }

        [Fact]
        public void A_cage_that_reaches_the_toe_leaves_no_gap()
        {
            Assert.Equal(0, PileLevels.Of(-2.5, -20.5, 18000, 1000, null).GapBelowCage, 6);
        }

        [Fact]
        public void A_cage_past_the_toe_has_a_negative_gap()
        {
            Assert.Equal(-500, PileLevels.Of(-2.5, -20.0, 18000, 1000, null).GapBelowCage, 6);
        }

        [Fact]
        public void A_toe_above_the_cut_off_is_not_refused_here()
        {
            // P-05 reports it; the levels still come out.
            Assert.Equal(-1.0, PileLevels.Of(-2.5, -1.0, 18000, 1000, null).Toe, 9);
        }

        [Theory]
        [InlineData(double.NaN, -21.0, 18000, 1000, 0.0, "cutOff")]
        [InlineData(-2.5, double.PositiveInfinity, 18000, 1000, 0.0, "toe")]
        [InlineData(-2.5, -21.0, 0, 1000, 0.0, "cageLength")]
        [InlineData(-2.5, -21.0, -1, 1000, 0.0, "cageLength")]
        [InlineData(-2.5, -21.0, double.NaN, 1000, 0.0, "cageLength")]
        [InlineData(-2.5, -21.0, 18000, -1, 0.0, "overCasting")]
        [InlineData(-2.5, -21.0, 18000, double.NaN, 0.0, "overCasting")]
        [InlineData(-2.5, -21.0, 18000, 1000, double.NaN, "platform")]
        [InlineData(-2.5, -21.0, 18000, 1000, double.NegativeInfinity, "platform")]
        public void An_input_out_of_range_is_refused(double cutOff, double toe, double cageLength, double overCasting,
                                                     double platform, string name)
        {
            ArgumentOutOfRangeException refused =
                Assert.Throws<ArgumentOutOfRangeException>(() => PileLevels.Of(cutOff, toe, cageLength, overCasting, platform));

            Assert.Equal(name, refused.ParamName);
        }
    }
}
