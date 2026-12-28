using System;
using mbi.stationx.core;
using Xunit;
using static StationX.Core.Tests.Support.Make;

namespace StationX.Core.Tests
{
    public class AlignmentDetailsTests
    {
        [Fact]
        public void The_four_element_sample_has_one_centre_and_two_equal_transition_parameters()
        {
            const double right = -1.0 / 120.0;
            var alignment = Available(HorizontalAlignment.Build(Start(1000, 500000, 2500000, Math.PI / 2),
                new[] { Straight(80), Clothoid(80, 0, right), Arc(120, right), Clothoid(80, right, 0) }));
            var straight = alignment.Details(0);
            var entry = alignment.Details(1);
            var arc = alignment.Details(2);
            var exit = alignment.Details(3);

            Assert.Equal(ElementKind.Straight, straight.Kind);
            Assert.Null(straight.Centre);
            Assert.Null(straight.ClothoidA);
            Assert.Null(straight.StartRadius);
            Assert.Null(straight.EndRadius);
            Assert.Equal(0, straight.Deflection);
            Assert.Same(straight.End, entry.Start);
            Assert.Equal(ElementKind.Clothoid, entry.Kind);
            Assert.Null(entry.StartRadius);
            Assert.Equal(120, entry.EndRadius.Value, 9);
            Assert.Equal(Math.Sqrt(9600), entry.ClothoidA.Value, 10);
            Assert.Equal(entry.ClothoidA, exit.ClothoidA);
            Assert.Null(entry.Centre);
            Assert.Same(entry.End, arc.Start);
            Assert.Equal(ElementKind.Arc, arc.Kind);
            Assert.Equal(1160, arc.Start.Station);
            Assert.Equal(1280, arc.End.Station);
            Assert.Equal(120, arc.Length);
            Assert.Null(arc.ClothoidA);
            // Independently integrated by the midpoint rule over 100,000 equal intervals per element.
            Assert.Equal(500122.213425, arc.Centre.Value.E, 6);
            Assert.Equal(2500119.852308, arc.Centre.Value.N, 6);
            Assert.Equal(19.098593, arc.StartAzimuth, 6);
            Assert.Equal(76.394373, arc.EndAzimuth, 6);
            Assert.Equal(57.295780, arc.Deflection, 6);
            Assert.Same(arc.End, exit.Start);
            Assert.Equal(120, exit.StartRadius.Value, 9);
            Assert.Null(exit.EndRadius);
            Assert.Equal(1360, exit.End.Station);
            Assert.Equal(500173.581432, exit.End.Point.E, 6);
            Assert.Equal(2500237.689719, exit.End.Point.N, 6);
            Assert.Equal(95.492966, exit.EndAzimuth, 6);
        }

        [Theory]
        [InlineData(Side.Left, 10, 350, -20)]
        [InlineData(Side.Right, 350, 10, 20)]
        [InlineData(Side.Left, 20, 20, -360)]
        [InlineData(Side.Right, 20, 20, 360)]
        public void Turning_through_north_keeps_the_sign_and_extent_of_the_turn(
            Side side, double initial, double final, double deflection)
        {
            var frame = TableFrame.Default;
            double length = Math.Abs(deflection) * Math.PI / 180 * 200;
            var start = Start(heading: frame.HeadingFromAzimuth(initial));
            var arc = Available(HorizontalAlignment.Build(start,
                new[] { Arc(length, frame.CurvatureFromRadius(200, side)) })).Details(0);

            Assert.Equal(initial, arc.StartAzimuth, 9);
            Assert.Equal(final, arc.EndAzimuth, 9);
            Assert.Equal(deflection, arc.Deflection, 9);
            Assert.Equal(200, arc.StartRadius.Value, 10);
            Assert.Equal(arc.StartRadius, arc.EndRadius);
            double azimuth = initial * Math.PI / 180;
            double shift = side == Side.Left ? -200 : 200;
            Assert.Equal(StartE + shift * Math.Cos(azimuth), arc.Centre.Value.E, 6);
            Assert.Equal(StartN - shift * Math.Sin(azimuth), arc.Centre.Value.N, 6);
        }

        [Fact]
        public void A_joint_uses_the_radius_of_each_element_even_when_they_disagree()
        {
            var alignment = Road(Arc(80, 0.005), Clothoid(50, 0.0025, 0.005), Clothoid(40, 0.005, 0.0));
            var first = alignment.Details(0);
            var second = alignment.Details(1);
            Assert.Same(first.End, second.Start);
            Assert.Equal(200, first.EndRadius.Value, 9);
            Assert.Equal(400, second.StartRadius.Value, 9);
            Assert.Equal(200, second.EndRadius.Value, 9);
            Assert.Equal(Math.Sqrt(20000), second.ClothoidA.Value, 9);
            Assert.Equal(-0.1875 * 180 / Math.PI, second.Deflection, 10);
            Assert.Equal(second.EndRadius, alignment.Details(2).StartRadius);
            Assert.Equal(Math.Sqrt(8000), alignment.Details(2).ClothoidA.Value, 9);
        }

        [Fact]
        public void Report_values_round_trip_through_the_project_reader_in_number_order()
        {
            var original = Road(Clothoid(50, 0, -0.002), Arc(100, -0.002), Clothoid(60, -0.002, 0));
            var first = original.Details(0);
            var settings = new InputTable(StationXLayout.ProjectTable, new[] { "Setting", "Value", "Unit" },
                new object[,]
                {
                    { "Alignment start station", first.Start.Station, "m" },
                    { "Alignment start E", first.Start.Point.E, "m" },
                    { "Alignment start N", first.Start.Point.N, "m" },
                    { "Alignment start azimuth", first.StartAzimuth, "°" },
                    { "Matching tolerance", 0.03, "m" },
                    { "Table layout version", (double)StationXLayout.CurrentVersion, null }
                }, false);
            var rows = new object[3, 6];
            for (int i = 0; i < 3; i++)
            {
                var details = original.Details(i);
                rows[2 - i, 0] = 1.0 + i;
                rows[2 - i, 1] = details.Kind.ToString();
                rows[2 - i, 2] = details.Length;
                rows[2 - i, 3] = details.StartRadius;
                rows[2 - i, 4] = details.EndRadius;
                rows[2 - i, 5] = details.Deflection > 0 ? "Right" : "Left";
            }
            var elements = new InputTable(StationXLayout.AlignmentTable,
                new[] { "No.", "Type", "Length", "Start radius", "End radius", "Turn" }, rows, false);
            var read = ProjectReader.Read(new[] { settings, elements });
            Assert.Empty(read.Issues);
            Assert.Equal(new[] { 2, 1, 0 }, read.ElementRows);
            for (int i = 0; i < 3; i++)
            {
                var expected = original.Details(i);
                var actual = read.Alignment.Details(i);
                Assert.Equal(expected.End.Station, actual.End.Station);
                Assert.Equal(expected.End.Point.E, actual.End.Point.E, 7);
                Assert.Equal(expected.End.Point.N, actual.End.Point.N, 7);
                Assert.Equal(expected.EndAzimuth, actual.EndAzimuth, 9);
            }
        }

        [Fact]
        public void A_symmetric_reverse_spiral_has_zero_deflection_but_a_finite_parameter()
        {
            var detail = Road(Clothoid(50, 0.0025, -0.0025)).Details(0);
            Assert.Equal(0, detail.Deflection);
            Assert.Equal(100, detail.ClothoidA.Value, 10);
            Assert.Null(detail.Centre);
        }

        [Fact]
        public void A_short_arc_retains_its_length_and_turn_even_at_a_large_station_and_heading()
        {
            const double length = 0.00001;
            var start = Start(station: 1e9, heading: 2 * Math.PI * 1e5);
            var detail = Available(HorizontalAlignment.Build(start, new[] { Arc(length, 1e-6) })).Details(0);
            Assert.Equal(length, detail.Length);
            Assert.Equal(-1e-11 * 180 / Math.PI, detail.Deflection, 15);
        }

        [Fact]
        public void A_nearly_straight_transition_does_not_overflow_the_square_of_its_parameter()
        {
            var detail = Road(Clothoid(20, 0, 1e-307)).Details(0);
            Assert.InRange(detail.ClothoidA.Value, 1.41421356e154, 1.41421357e154);
        }

        [Fact]
        public void A_radius_beyond_the_double_range_has_no_display_number_or_centre()
        {
            var detail = Road(Arc(10, 1e-310)).Details(0);
            Assert.Null(detail.Centre);
            Assert.Null(detail.StartRadius);
            Assert.Null(detail.EndRadius);
        }

        [Fact]
        public void The_last_station_is_not_an_additional_element()
        {
            var alignment = Road(Straight(10));
            Assert.Throws<ArgumentOutOfRangeException>(() => alignment.Details(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => alignment.Details(1));
        }
    }
}
