using System;
using mbi.stationx.core;
using Xunit;

namespace StationX.Core.Tests
{
    /// <summary>
    /// The one conversion between the tables' frame and the core's math frame (design 4.1; SX-3 part 1): a start
    /// azimuth to a heading, a radius with its turn to a curvature, a signed lateral offset to the core's.
    /// </summary>
    public class TableFrameTests
    {
        private const double Tolerance = 1e-12;

        [Fact]
        public void Default_is_positive_right()
        {
            Assert.True(TableFrame.Default.OffsetPositiveRight);
        }

        [Theory]
        [InlineData(0.0, Math.PI / 2)]
        [InlineData(90.0, 0.0)]
        [InlineData(180.0, -Math.PI / 2)]
        [InlineData(270.0, -Math.PI)]
        [InlineData(360.0, -3.0 * Math.PI / 2)]                  // not reduced
        [InlineData(-90.0, Math.PI)]
        [InlineData(100.55310850256683, -0.18418648968999962)]   // Sample 1
        [InlineData(266.95015943803253, -3.0883628941225867)]    // Sample 2's start
        public void Azimuth_to_heading(double azimuth, double heading)
        {
            Assert.Equal(heading, TableFrame.Default.HeadingFromAzimuth(azimuth), Tolerance);
        }

        [Theory]
        [InlineData(Math.PI / 2, 0.0, 1e-12)]
        [InlineData(0.0, 90.0, 1e-12)]
        [InlineData(-Math.PI / 2, 180.0, 1e-12)]
        [InlineData(Math.PI, 270.0, 0.0)]                        // exactly
        [InlineData(-0.18418648968978726, 100.55310850255466, 1e-12)]
        // Sample 2's typed heading, which gives -93.05 before the reduction.
        [InlineData(3.194822413057, 266.95015943803253, 1e-9)]
        public void Heading_to_azimuth(double heading, double azimuth, double tolerance)
        {
            Assert.Equal(azimuth, TableFrame.Default.AzimuthFromHeading(heading), tolerance);
        }

        [Fact]
        public void Heading_to_azimuth_never_returns_360()
        {
            // The next double above π/2: the azimuth comes out a hair below 0, and the reduction rounds it to 360.
            Assert.Equal(0.0, TableFrame.Default.AzimuthFromHeading(1.5707963267948968), Tolerance);
        }

        [Theory]
        [InlineData(0.0)]
        [InlineData(45.5)]
        [InlineData(359.999999)]
        [InlineData(100.55310850256683)]
        public void Azimuth_round_trip(double azimuth)
        {
            double heading = TableFrame.Default.HeadingFromAzimuth(azimuth);

            Assert.Equal(azimuth, TableFrame.Default.AzimuthFromHeading(heading), 1e-9);
        }

        [Theory]
        [InlineData(300.0, Side.Left, 1.0 / 300.0)]
        [InlineData(300.0, Side.Right, -1.0 / 300.0)]
        [InlineData(double.PositiveInfinity, Side.Left, 0.0)]
        [InlineData(double.PositiveInfinity, Side.Right, 0.0)]
        public void Radius_and_turn_to_curvature(double radius, Side turn, double curvature)
        {
            Assert.Equal(curvature, TableFrame.Default.CurvatureFromRadius(radius, turn), Tolerance);
        }

        [Theory]
        [InlineData(0.0)]
        [InlineData(-5.0)]
        [InlineData(double.NaN)]
        [InlineData(double.NegativeInfinity)]
        public void A_radius_that_is_not_a_radius_is_refused(double radius)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => TableFrame.Default.CurvatureFromRadius(radius, Side.Left));
        }

        [Theory]
        [InlineData(300.0, (Side)0)]                             // no side at all
        [InlineData(300.0, (Side)3)]                             // past Right, which is 2
        [InlineData(double.PositiveInfinity, (Side)0)]           // a blank radius does not skip the check of the turn
        public void A_turn_that_is_neither_side_is_refused(double radius, Side turn)
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => TableFrame.Default.CurvatureFromRadius(radius, turn));
        }

        [Theory]
        [InlineData(1.0 / 300.0, 300.0, Side.Left)]
        [InlineData(-1.0 / 450.0, 450.0, Side.Right)]
        [InlineData(0.0, double.PositiveInfinity, Side.Left)]
        public void Curvature_to_radius_and_turn(double curvature, double radius, Side turn)
        {
            Side found;

            double back = TableFrame.Default.RadiusFromCurvature(curvature, out found);

            Assert.Equal(radius, back, Tolerance);
            Assert.Equal(turn, found);
        }

        [Fact]
        public void Radius_round_trip()
        {
            foreach (double radius in new[] { 0.5, 300.0, 5000.0 })
            {
                foreach (Side side in new[] { Side.Left, Side.Right })
                {
                    Side turn;

                    double back = TableFrame.Default.RadiusFromCurvature(
                        TableFrame.Default.CurvatureFromRadius(radius, side), out turn);

                    Assert.Equal(radius, back, Tolerance * radius);
                    Assert.Equal(side, turn);
                }
            }
        }

        [Fact]
        public void Lateral_offsets()
        {
            var positiveLeft = new TableFrame(false);

            Assert.Equal(-2.5, TableFrame.Default.LateralToCore(2.5), Tolerance);
            Assert.Equal(2.5, TableFrame.Default.LateralToTable(-2.5), Tolerance);
            Assert.Equal(2.5, positiveLeft.LateralToCore(2.5), Tolerance);
            Assert.Equal(-2.5, positiveLeft.LateralToTable(-2.5), Tolerance);
        }

        [Theory]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        [InlineData(double.NegativeInfinity)]
        public void Non_finite_input_is_refused(double value)
        {
            Side turn;

            Assert.Throws<ArgumentOutOfRangeException>(() => TableFrame.Default.HeadingFromAzimuth(value));
            Assert.Throws<ArgumentOutOfRangeException>(() => TableFrame.Default.AzimuthFromHeading(value));
            Assert.Throws<ArgumentOutOfRangeException>(() => TableFrame.Default.LateralToCore(value));
            Assert.Throws<ArgumentOutOfRangeException>(() => TableFrame.Default.LateralToTable(value));
            Assert.Throws<ArgumentOutOfRangeException>(() => TableFrame.Default.RadiusFromCurvature(value, out turn));
        }
    }
}
