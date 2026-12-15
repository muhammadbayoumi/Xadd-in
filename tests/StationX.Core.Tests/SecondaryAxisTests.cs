using System;
using System.Linq;
using mbi.stationx.core;
using Xunit;
using static StationX.Core.Tests.Support.Make;

namespace StationX.Core.Tests
{
    /// <summary>Secondary axes (owner ruling R8; facts-geometry 1.5; A rules of SX 5.3).</summary>
    public class SecondaryAxisTests
    {
        [Fact]
        public void A_single_row_is_a_constant_offset_at_every_station()
        {
            var axis = Axis((2400.0, 9.425));

            Assert.Equal(9.425, axis.OffsetAt(-1e6).Value);
            Assert.Equal(9.425, axis.OffsetAt(2650.0).Value);
            Assert.True(double.IsNegativeInfinity(axis.StartStation));
            Assert.True(double.IsPositiveInfinity(axis.EndStation));
        }

        [Fact]
        public void A_varying_offset_is_linear_between_rows_and_not_extrapolated()
        {
            var axis = Axis((1000.0, 2.0), (1300.0, 6.5));

            Assert.Equal(5.0, axis.OffsetAt(1200.0).Value, 12);
            Assert.True(axis.OffsetAt(1300.0 + 0.5e-9).IsOk);
            var beyond = axis.OffsetAt(1300.0 + 2e-9);
            Assert.Equal(EvaluationStatus.OutsideRange, beyond.Status);
            Assert.Equal(1000.0, beyond.RangeFrom);
            Assert.Equal(1300.0, beyond.RangeTo);
        }

        [Fact]
        public void The_axis_in_plan_is_the_road_point_moved_along_the_normal()
        {
            var road = HorizontalAlignment.Build(Start(heading: 0.0), new[] { Straight(400.0) }).Value;
            var axis = Axis((1000.0, 2.0), (1300.0, 6.5));

            SecondaryAxisState at = axis.At(road, 1200.0).Value;

            Assert.Equal(StartE + 200.0, at.Point.E, 9);
            Assert.Equal(StartN + 5.0, at.Point.N, 9);
            Assert.Equal(5.0, at.Offset, 12);
            Assert.Equal(4.5 / 300.0, at.OffsetRate, 15);
            Assert.Equal(Math.Atan2(4.5 / 300.0, 1.0), at.TurnFromRoadNormal, 15);
            Assert.Equal(1200.0, at.Road.Station);
        }

        [Fact]
        public void A_constant_offset_outside_a_curve_stays_parallel_and_turns_nothing()
        {
            var road = Road(Straight(50.0), Arc(160.0, 1.0 / 300.0));
            var axis = Axis((1000.0, -4.25));

            SecondaryAxisState at = axis.At(road, 1100.0).Value;

            Assert.Equal(0.0, at.OffsetRate);
            Assert.Equal(0.0, at.TurnFromRoadNormal);
            PlanPoint expected = road.PointAt(1100.0, -4.25).Value;
            Assert.Equal(expected.E, at.Point.E, 9);
            Assert.Equal(expected.N, at.Point.N, 9);
        }

        [Fact]
        public void An_offset_that_reaches_the_centre_of_curvature_has_no_axis_there_A05()
        {
            var road = Road(Straight(50.0), Arc(100.0, 1.0 / 300.0));

            var atCentre = Axis((1000.0, 300.0)).At(road, 1100.0);
            var beyondCentre = Axis((1000.0, 310.0)).At(road, 1100.0);
            var justInside = Axis((1000.0, 299.9)).At(road, 1100.0);
            var onTheStraight = Axis((1000.0, 310.0)).At(road, 1020.0);

            Assert.Equal(EvaluationStatus.OutsideRange, atCentre.Status);
            Assert.True(double.IsNaN(atCentre.RangeFrom) && double.IsNaN(atCentre.RangeTo));
            Assert.Equal(1100.0, atCentre.Requested);
            Assert.Equal(EvaluationStatus.OutsideRange, beyondCentre.Status);
            Assert.True(justInside.IsOk);
            Assert.True(onTheStraight.IsOk);
        }

        [Fact]
        public void A_station_outside_the_road_axis_or_the_offsets_has_no_axis_there()
        {
            var road = Road(Straight(100.0));

            var outsideRoad = Axis((900.0, 3.0), (1200.0, 3.0)).At(road, 1150.0);
            var outsideOffsets = Axis((1000.0, 3.0), (1050.0, 3.0)).At(road, 1080.0);

            Assert.Equal(EvaluationStatus.OutsideRange, outsideRoad.Status);
            Assert.Equal(1000.0, outsideRoad.RangeFrom);
            Assert.Equal(1100.0, outsideRoad.RangeTo);
            Assert.Equal(EvaluationStatus.OutsideRange, outsideOffsets.Status);
            Assert.Equal(1050.0, outsideOffsets.RangeTo);
        }

        [Fact]
        public void An_axis_with_no_rows_is_A01_and_two_rows_on_one_station_are_A03()
        {
            var empty = SecondaryAxis.Build("Bridge axis", new OffsetRow[0]);
            var shared = BuildAxis((1000.0, 3.0), (1000.0, 4.0), (1100.0, 3.0));

            Assert.False(empty.IsAvailable);
            Issue none = Assert.Single(empty.Issues);
            Assert.Equal("A-01", none.RuleId);
            Assert.Equal(new OutputKey(OutputKind.AxisOffsets, "Bridge axis"), Assert.Single(none.Blocks));
            Assert.False(shared.IsAvailable);
            Issue twice = Assert.Single(shared.Issues);
            Assert.Equal("A-03", twice.RuleId);
            Assert.Equal(IssueSeverity.Error, twice.Severity);
            Assert.Equal(2, twice.Cells.Count);
            Assert.Equal("Bridge axis", twice.Blocks.Single().Subject);
        }

        [Fact]
        public void At_an_interior_row_the_rate_and_the_turn_are_the_piece_aheads()
        {
            // #100 item 6: as at an element boundary, the piece ahead decides. Behind: +2 / 100; ahead: -3 / 200.
            var road = HorizontalAlignment.Build(Start(heading: 0.0), new[] { Straight(400.0) }).Value;
            var axis = Axis((1000.0, 2.0), (1100.0, 4.0), (1300.0, 1.0));

            SecondaryAxisState atRow = axis.At(road, 1100.0).Value;

            Assert.Equal(4.0, atRow.Offset);
            Assert.Equal(-0.015, atRow.OffsetRate, 15);
            Assert.Equal(Math.Atan2(-0.015, 1.0), atRow.TurnFromRoadNormal, 15);
            Assert.Equal(0.02, axis.At(road, 1050.0).Value.OffsetRate, 15);
        }

        [Fact]
        public void Rows_in_any_order_give_the_same_offsets()
        {
            var ordered = Axis((1000.0, 2.0), (1100.0, 4.0), (1300.0, 1.0));
            var shuffled = Axis((1300.0, 1.0), (1000.0, 2.0), (1100.0, 4.0));

            foreach (double s in new[] { 1000.0, 1050.0, 1100.0, 1250.0, 1300.0 })
            {
                Assert.Equal(ordered.OffsetAt(s).Value, shuffled.OffsetAt(s).Value);
            }
        }

        [Fact]
        public void Programming_errors_throw()
        {
            Assert.Throws<ArgumentNullException>(() => SecondaryAxis.Build(null, new[] { new OffsetRow(0, 1, SourceRef.None) }));
            Assert.Throws<ArgumentNullException>(() => SecondaryAxis.Build("A", null));
            Assert.Throws<ArgumentOutOfRangeException>(() => new OffsetRow(0.0, double.NaN, SourceRef.None));
            Assert.Throws<ArgumentNullException>(() => Axis((0.0, 1.0)).At(null, 0.0));
        }
    }
}
