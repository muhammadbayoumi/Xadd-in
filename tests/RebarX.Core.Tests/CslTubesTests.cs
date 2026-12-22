using System;
using System.Collections.Generic;
using mbi.rebarx.core;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>
    /// The CSL tubes' count, length and positions (#1172, the owner's answers at #1132 -7888654155): one tube per 300 mm
    /// of diameter, 4 to 8, a typed count winning; the tube from the cage's bottom to a run above the cut-off; and the
    /// tubes inside the longitudinal bars, the first midway between the first two bars.
    /// </summary>
    public sealed class CslTubesTests
    {
        [Theory]
        [InlineData(600, 4)]     // 2 steps: the fewest decides
        [InlineData(1000, 4)]
        [InlineData(1200, 4)]    // exactly 4 steps: 4, never 5
        [InlineData(1201, 5)]    // a part of a step counts as a whole one
        [InlineData(1500, 5)]
        [InlineData(1800, 6)]
        [InlineData(2400, 8)]
        [InlineData(2401, 8)]    // 9 by the rule, lowered to the most
        [InlineData(3000, 8)]
        [InlineData(300, 4)]
        [InlineData(2100.0000000000005, 7)]   // 7 steps that divide a hair above 7: the 1e-9 keeps them 7
        [InlineData(1200.001, 5)]              // a thousandth of a mm past 4 steps is a part of a step: the epsilon stays tiny
        public void The_count_is_one_tube_per_300_mm_between_4_and_8(double diameter, int expected)
        {
            Assert.Equal(expected, CslTubes.Count(diameter, null));
        }

        [Fact]
        public void A_typed_count_wins_over_the_rule()
        {
            Assert.Equal(2, CslTubes.Count(1500, 2));
            Assert.Equal(0, CslTubes.Count(1500, 0));
            Assert.Equal(12, CslTubes.Count(1500, 12));
        }

        [Fact]
        public void A_negative_typed_count_is_refused()
        {
            Assert.Equal("typed", Assert.Throws<ArgumentOutOfRangeException>(() => CslTubes.Count(1000, -1)).ParamName);
        }

        [Theory]
        [InlineData(0, false)]
        [InlineData(-1, false)]
        [InlineData(double.NaN, false)]
        [InlineData(double.PositiveInfinity, false)]
        [InlineData(0, true)]
        [InlineData(-1, true)]
        [InlineData(double.NaN, true)]
        [InlineData(double.PositiveInfinity, true)]
        public void A_diameter_that_is_no_diameter_is_refused(double diameter, bool typed)
        {
            int? count = typed ? 4 : (int?)null;
            Assert.Equal("pileDiameter",
                         Assert.Throws<ArgumentOutOfRangeException>(() => CslTubes.Count(diameter, count)).ParamName);
        }

        [Fact]
        public void The_length_is_the_cage_and_the_run_above_the_cut_off()
        {
            Assert.Equal(19000, CslTubes.Length(18000, 1000));
            Assert.Equal(18000, CslTubes.Length(18000, 0));
            Assert.Equal(13250, CslTubes.Length(12500, 750));
        }

        [Theory]
        [InlineData(0, 1000, "cageLength")]
        [InlineData(double.NaN, 1000, "cageLength")]
        [InlineData(18000, -1, "aboveCutOff")]
        [InlineData(18000, double.PositiveInfinity, "aboveCutOff")]
        [InlineData(18000, double.NaN, "aboveCutOff")]
        public void A_length_input_out_of_range_is_refused(double cageLength, double aboveCutOff, string name)
        {
            Assert.Equal(name,
                         Assert.Throws<ArgumentOutOfRangeException>(() => CslTubes.Length(cageLength, aboveCutOff)).ParamName);
        }

        [Fact]
        public void The_radius_puts_the_tube_inside_the_longitudinal_bars()
        {
            Assert.Equal(463, CslTubes.Radius(1026, 25, 50), 9);
            Assert.Equal(458, CslTubes.Radius(1026, 32, 46), 9);    // a bar and half a tube that differ
            Assert.Equal(26, CslTubes.Radius(152, 25, 50), 9);      // just over half a tube still fits
        }

        [Theory]
        [InlineData(0, 25, 50, "spiralInsideDiameter")]
        [InlineData(1026, 0, 50, "longitudinalBar")]
        [InlineData(1026, 25, 0, "tubeDiameter")]
        [InlineData(double.NaN, 25, 50, "spiralInsideDiameter")]
        [InlineData(100, 25, 50, "tubeDiameter")]       // the radius, 0, is at most half a tube: they do not fit
        [InlineData(150, 25, 50, "tubeDiameter")]       // the radius is exactly half a tube: still refused
        public void A_radius_input_out_of_range_is_refused(double inside, double bar, double tube, string name)
        {
            Assert.Equal(name, Assert.Throws<ArgumentOutOfRangeException>(() => CslTubes.Radius(inside, bar, tube)).ParamName);
        }

        [Fact]
        public void The_tubes_stand_evenly_starting_midway_between_the_first_two_bars()
        {
            IReadOnlyList<double> four = CslTubes.Angles(4, 20);
            Assert.Equal(4, four.Count);
            for (int k = 0; k < 4; k++) Assert.Equal(Math.PI / 20 + k * Math.PI / 2, four[k], 12);

            IReadOnlyList<double> five = CslTubes.Angles(5, 30);
            Assert.Equal(5, five.Count);
            Assert.Equal(Math.PI / 30, five[0], 12);
            for (int k = 1; k < 5; k++) Assert.Equal(2 * Math.PI / 5, five[k] - five[k - 1], 12);
        }

        [Fact]
        public void No_tubes_have_no_angles()
        {
            Assert.Empty(CslTubes.Angles(0, 20));
            IReadOnlyList<double> oneBar = CslTubes.Angles(2, 1);
            Assert.Equal(Math.PI, oneBar[0], 12);
            Assert.Equal(2 * Math.PI, oneBar[1], 12);
        }

        [Fact]
        public void Angles_input_out_of_range_is_refused()
        {
            Assert.Equal("count", Assert.Throws<ArgumentOutOfRangeException>(() => CslTubes.Angles(-1, 20)).ParamName);
            Assert.Equal("longitudinalBars", Assert.Throws<ArgumentOutOfRangeException>(() => CslTubes.Angles(4, 0)).ParamName);
        }

        [Fact]
        public void The_defaults_are_the_owners_answers()
        {
            Assert.Equal(300, CslTubes.MillimetresPerTube);
            Assert.Equal(4, CslTubes.Fewest);
            Assert.Equal(8, CslTubes.Most);
            Assert.Equal(50, CslTubes.DefaultTubeDiameter);
            Assert.Equal(1000, CslTubes.DefaultAboveCutOff);
        }
    }
}
