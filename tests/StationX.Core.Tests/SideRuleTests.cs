using System;
using mbi.stationx.core;
using Xunit;

namespace StationX.Core.Tests
{
    /// <summary>Owner ruling R13: a point's side and its signed offset are both kept and must agree.</summary>
    public class SideRuleTests
    {
        [Theory]
        [InlineData(Side.Left, 0.25, true)]
        [InlineData(Side.Left, -0.25, false)]
        [InlineData(Side.Right, -0.25, true)]
        [InlineData(Side.Right, 0.25, false)]
        [InlineData(Side.Left, 0.0, true)]
        [InlineData(Side.Right, 0.0, true)]
        [InlineData(Side.Left, 1e-300, true)]
        [InlineData(Side.Right, 1e-300, false)]
        public void A_side_agrees_with_an_offset_on_that_side_and_with_zero(Side side, double offset, bool agrees)
        {
            Assert.Equal(agrees, SideRule.Agrees(side, offset));
        }

        [Fact]
        public void A_negative_zero_agrees_with_either_side()
        {
            double negativeZero = -0.0;
            Assert.True(double.IsNegativeInfinity(1.0 / negativeZero), "the literal is not a negative zero");

            Assert.True(SideRule.Agrees(Side.Left, negativeZero));
            Assert.True(SideRule.Agrees(Side.Right, negativeZero));
        }

        [Fact]
        public void Point_38_of_SEC06_typed_right_with_dX_to_the_left_disagrees()
        {
            // Sample bridge 1 types it dX = +0.25 on its +dX side (left) with side "S" (right): facts-geometry 8.4.
            Assert.False(SideRule.Agrees(Side.Right, 0.25));
        }

        [Fact]
        public void An_undefined_side_or_a_NaN_offset_is_a_programming_error()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => SideRule.Agrees((Side)0, 1.0));
            Assert.Throws<ArgumentOutOfRangeException>(() => SideRule.Agrees(Side.Left, double.NaN));
        }
    }
}
