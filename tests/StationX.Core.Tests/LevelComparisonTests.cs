using System;
using mbi.stationx.core;
using Xunit;
using static StationX.Core.Tests.Support.Make;

namespace StationX.Core.Tests
{
    /// <summary>The level comparison at supports: information, never pass or fail (owner ruling R14; facts-geometry 5).</summary>
    public class LevelComparisonTests
    {
        // A level road at 100 m, no crossfall, no surfacing, the bridge axis on the road axis: the structure level is
        // exactly 100 m and every height below is exact in binary.
        private static readonly VerticalProfile Level = Profile(Pvi(0.0, 100.0), Pvi(200.0, 100.0));
        private static readonly RoadSurface Flat = Surface(Row(0.0, 0.0, 0.0), Row(200.0, 0.0, 0.0));
        private static readonly SecondaryAxis OnTheRoadAxis = Axis((0.0, 0.0));

        private static SupportLevels Support(double? heightInDrawing, double station = 100.0, double depth = 0.0,
                                             double bearing = 0.0)
        {
            // Founding level 89 m and 1 m of foundation: the top of the foundation is at 90 m.
            return new SupportLevels("P1", station, depth, bearing, 89.0, 1.0, heightInDrawing, SourceRef.None);
        }

        private static LevelComparison Compare(SupportLevels support, double tolerance = 0.25)
        {
            return LevelComparer.Compare(support, OnTheRoadAxis, Level, Flat, tolerance).Value;
        }

        [Fact]
        public void The_difference_is_current_minus_drawing()
        {
            LevelComparison taller = Compare(Support(9.5));
            LevelComparison shorter = Compare(Support(10.5));

            Assert.Equal(10.0, taller.CurrentHeight);
            Assert.Equal(0.5, taller.Difference);
            Assert.Equal(-0.5, shorter.Difference);
        }

        [Fact]
        public void Within_the_tolerance_it_matches_and_beyond_it_differs_and_neither_is_a_failure()
        {
            Assert.Equal(LevelReading.Matches, Compare(Support(10.0)).Reading);
            Assert.Equal(LevelReading.Matches, Compare(Support(9.75)).Reading);
            Assert.Equal(LevelReading.Matches, Compare(Support(10.25)).Reading);
            Assert.Equal(LevelReading.Differs, Compare(Support(9.5)).Reading);
            Assert.Equal(LevelReading.Differs, Compare(Support(10.5)).Reading);
        }

        [Fact]
        public void A_difference_of_exactly_the_tolerance_typed_to_the_millimetre_matches()
        {
            // Design 4.5 and both sample workbooks (an inclusive between -0.03 and 0.03): the ends match. The founding
            // level 81.75 m and 1 m of foundation put the current height at 17.25 m, exact in binary; 17.25 - 17.22 is
            // 0.030000000000001137 and 17.25 - 17.28 is -0.030000000000001137.
            Func<double, LevelComparison> against = drawing => LevelComparer.Compare(
                new SupportLevels("P1", 100.0, 0.0, 0.0, 81.75, 1.0, drawing, SourceRef.None),
                OnTheRoadAxis, Level, Flat, 0.030).Value;

            Assert.True(Math.Abs(against(17.22).Difference.Value) > 0.030);
            Assert.Equal(LevelReading.Matches, against(17.22).Reading);
            Assert.Equal(LevelReading.Matches, against(17.28).Reading);
            Assert.Equal(LevelReading.Differs, against(17.2199).Reading);
            Assert.Equal(LevelReading.Differs, against(17.2801).Reading);
        }

        [Fact]
        public void Without_a_height_from_the_drawing_there_is_no_difference_to_read()
        {
            LevelComparison none = Compare(Support(null));

            Assert.Equal(10.0, none.CurrentHeight);
            Assert.Null(none.HeightInDrawing);
            Assert.Null(none.Difference);
            Assert.Equal(LevelReading.NoDrawingValue, none.Reading);
        }

        [Fact]
        public void Depth_and_bearing_height_come_off_the_structure_level()
        {
            LevelComparison c = Compare(Support(null, depth: 1.5, bearing: 0.25));

            Assert.Equal(100.0, c.StructureElevation);
            Assert.Equal(98.25, c.PierTopElevation);
            Assert.Equal(90.0, c.FoundationTopElevation);
            Assert.Equal(8.25, c.CurrentHeight);
            Assert.Equal("P1", c.Support);
            Assert.Equal(100.0, c.Station);
        }

        [Fact]
        public void The_structure_level_takes_the_crossfall_at_the_axis_and_the_surfacing()
        {
            var profile = Profile(Pvi(0.0, 100.0), Pvi(200.0, 104.0));
            var surface = Surface(Row(0.0, 0.025, -0.025, 0.0, 0.06), Row(200.0, 0.025, -0.025, 0.0, 0.06));
            var axis = Axis((0.0, 9.425));

            LevelComparison c = LevelComparer.Compare(Support(null), axis, profile, surface, 0.03).Value;

            Assert.Equal(102.0, c.RoadElevation, 12);
            Assert.Equal(0.02, c.GradeAhead, 15);
            Assert.Equal(9.425, c.OffsetToAxis);
            Assert.Equal(0.025 * 9.425, c.RiseAtAxis, 15);
            Assert.Equal(0.06, c.Surfacing, 15);
            Assert.Equal(102.0 + 0.025 * 9.425 - 0.06, c.StructureElevation, 12);
        }

        [Fact]
        public void At_an_angle_point_the_comparison_carries_both_grades()
        {
            var profile = Profile(Pvi(0.0, 100.0), Pvi(100.0, 101.0), Pvi(200.0, 100.0));

            LevelComparison c = LevelComparer.Compare(Support(null), OnTheRoadAxis, profile, Flat, 0.03).Value;

            Assert.Equal(0.01, c.GradeBehind, 15);
            Assert.Equal(-0.01, c.GradeAhead, 15);
        }

        [Fact]
        public void A_support_outside_the_profile_the_surface_or_the_offsets_is_outside()
        {
            var shortSurface = Surface(Row(0.0, 0.0, 0.0), Row(50.0, 0.0, 0.0));
            var shortAxis = Axis((0.0, 1.0), (50.0, 1.0));

            Assert.Equal(EvaluationStatus.OutsideRange,
                LevelComparer.Compare(Support(null, station: 250.0), OnTheRoadAxis, Level, Surface(Row(0.0, 0.0, 0.0)), 0.03).Status);
            Assert.Equal(EvaluationStatus.OutsideRange,
                LevelComparer.Compare(Support(null), OnTheRoadAxis, Level, shortSurface, 0.03).Status);
            Assert.Equal(EvaluationStatus.OutsideRange,
                LevelComparer.Compare(Support(null), shortAxis, Level, Flat, 0.03).Status);
        }

        [Theory]
        [InlineData(0.0)]
        [InlineData(-0.03)]
        [InlineData(double.NaN)]
        public void The_tolerance_must_be_greater_than_zero(double tolerance)
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => LevelComparer.Compare(Support(10.0), OnTheRoadAxis, Level, Flat, tolerance));
        }

        [Fact]
        public void Programming_errors_throw()
        {
            Assert.Throws<ArgumentNullException>(() => LevelComparer.Compare(null, OnTheRoadAxis, Level, Flat, 0.03));
            Assert.Throws<ArgumentNullException>(() => LevelComparer.Compare(Support(1.0), null, Level, Flat, 0.03));
            Assert.Throws<ArgumentNullException>(() => LevelComparer.Compare(Support(1.0), OnTheRoadAxis, null, Flat, 0.03));
            Assert.Throws<ArgumentNullException>(() => LevelComparer.Compare(Support(1.0), OnTheRoadAxis, Level, null, 0.03));
            Assert.Throws<ArgumentOutOfRangeException>(() => Support(double.NaN));
            Assert.Throws<ArgumentNullException>(() => new SupportLevels(null, 0, 0, 0, 0, 0, null, SourceRef.None));
        }
    }
}
