using System;
using System.Collections.Generic;
using System.Linq;
using mbi.stationx.core;
using StationX.Core.Tests.Support;
using Xunit;
using static StationX.Core.Tests.Support.Make;

namespace StationX.Core.Tests
{
    /// <summary>The road axis's edge cases and rules (design 4.4.3, 4.8; SX 8.6; H rules of SX 5.3).</summary>
    public class AlignmentTests
    {
        private const double ToTheArc = 1100.0;
        private const double ToTheClothoid = 1150.0;
        private const double End = 1210.0;

        private static HorizontalAlignment ThreeKinds()
        {
            return Road(Straight(100.0), Arc(50.0, 1.0 / 300.0), Clothoid(60.0, 1.0 / 300.0, 0.0));
        }

        private static double Distance(PlanPoint a, PlanPoint b)
        {
            double de = a.E - b.E;
            double dn = a.N - b.N;
            return Math.Sqrt(de * de + dn * dn);
        }

        [Fact]
        public void A_station_at_an_element_end_belongs_to_the_element_ahead()
        {
            var road = ThreeKinds();

            AxisState atArc = road.At(ToTheArc).Value;
            Assert.Equal(1, atArc.ElementIndex);
            Assert.Equal(1.0 / 300.0, atArc.Curvature);

            AxisState atClothoid = road.At(ToTheClothoid).Value;
            Assert.Equal(2, atClothoid.ElementIndex);
            Assert.Equal(1.0 / 300.0, atClothoid.Curvature, 15);

            AxisState atEnd = road.At(End).Value;
            Assert.Equal(2, atEnd.ElementIndex);
            Assert.Equal(0.0, atEnd.Curvature, 15);
        }

        [Fact]
        public void Both_sides_of_an_element_end_agree_in_position_and_heading()
        {
            var road = ThreeKinds();
            foreach (double end in new[] { ToTheArc, ToTheClothoid })
            {
                AxisState behind = road.At(end - 2e-9).Value;
                AxisState ahead = road.At(end).Value;
                Assert.Equal(ahead.ElementIndex - 1, behind.ElementIndex);
                Assert.True(Distance(behind.Point, ahead.Point) <= 3e-9,
                    "position jumps by " + Distance(behind.Point, ahead.Point) + " m at " + end);
                Assert.True(Math.Abs(behind.Heading - ahead.Heading) <= 1e-11,
                    "heading jumps by " + (behind.Heading - ahead.Heading) + " rad at " + end);
            }
        }

        [Fact]
        public void A_station_within_the_slack_of_either_end_is_inside_and_beyond_it_is_outside()
        {
            var road = ThreeKinds();

            Assert.True(road.At(1000.0 - 0.5e-9).IsOk);
            Assert.True(road.At(End + 0.5e-9).IsOk);

            var before = road.At(1000.0 - 2e-9);
            Assert.Equal(EvaluationStatus.OutsideRange, before.Status);
            Assert.Equal(1000.0 - 2e-9, before.Requested);
            Assert.Equal(1000.0, before.RangeFrom);
            Assert.Equal(End, before.RangeTo, 9);
            Assert.Null(before.Value);

            Assert.Equal(EvaluationStatus.OutsideRange, road.At(End + 2e-9).Status);
            Assert.Equal(EvaluationStatus.OutsideRange, road.PointAt(End + 2e-9, 3.0).Status);
        }

        [Fact]
        public void ElementEnds_holds_each_start_and_the_end()
        {
            var road = ThreeKinds();

            Assert.Equal(4, road.ElementEnds.Count);
            Assert.Equal(new[] { 1000.0, 1100.0, 1150.0, 1210.0 },
                         road.ElementEnds.Select(s => Math.Round(s.Station, 9)).ToArray());
            Assert.Equal(StartE, road.ElementEnds[0].Point.E);
            Assert.Equal(StartN, road.ElementEnds[0].Point.N);
            Assert.Equal(StartHeading, road.ElementEnds[0].Heading);
            Assert.Equal(new[] { 0, 1, 2, 2 }, road.ElementEnds.Select(s => s.ElementIndex).ToArray());
            Assert.Equal(0.0, road.ElementEnds[3].Curvature);
            Assert.Equal(1000.0, road.StartStation);
            Assert.Equal(End, road.EndStation, 9);
        }

        [Fact]
        public void An_offset_is_positive_to_the_left_looking_toward_increasing_stations()
        {
            var road = HorizontalAlignment.Build(Start(heading: 0.0), new[] { Straight(100.0) }).Value;

            PlanPoint left = road.PointAt(1050.0, 2.0).Value;

            Assert.Equal(StartE + 50.0, left.E, 9);
            Assert.Equal(StartN + 2.0, left.N, 9);
        }

        [Fact]
        public void A_heading_is_continuous_along_the_axis_and_never_reduced_to_one_turn()
        {
            double fullCircle = 2.0 * Math.PI * 50.0;
            var road = Road(Arc(fullCircle + 10.0, 1.0 / 50.0));

            double heading = road.At(road.EndStation).Value.Heading;

            Assert.Equal(StartHeading + 2.0 * Math.PI + 0.2, heading, 12);
        }

        [Fact]
        public void A_zero_or_negative_length_is_H03_and_blocks_the_road_axis()
        {
            var cell = new SourceRef("StationX_AxisElements", 1, "Length");
            var zero = new HorizontalElement(ElementKind.Straight, 0.0, 0.0, 0.0, cell);
            var negative = new HorizontalElement(ElementKind.Arc, -5.0, 0.01, 0.01, SourceRef.None);

            foreach (var bad in new[] { zero, negative })
            {
                var built = HorizontalAlignment.Build(Start(), new[] { Straight(100.0), bad });
                Assert.False(built.IsAvailable);
                Issue issue = Assert.Single(built.Issues);
                Assert.Equal("H-03", issue.RuleId);
                Assert.Equal(IssueSeverity.Error, issue.Severity);
                Assert.Equal(OutputKind.RoadAxis, Assert.Single(issue.Blocks).Kind);
                Assert.Equal("1", issue.Data["index"]);
            }

            var withCell = HorizontalAlignment.Build(Start(), new[] { Straight(100.0), zero });
            Assert.Equal(cell, Assert.Single(withCell.Issues.Single().Cells));
        }

        [Fact]
        public void A_one_micrometre_element_computes_without_dividing_by_zero()
        {
            double k = 1.0 / 200.0;
            var road = Road(Straight(10.0), Clothoid(1e-6, 0.0, k), Arc(1e-6, k), Clothoid(1e-6, k, 0.0),
                            Straight(10.0));

            foreach (AxisState s in road.ElementEnds)
            {
                Assert.False(double.IsNaN(s.Point.E) || double.IsNaN(s.Point.N) || double.IsNaN(s.Heading));
            }
            // 1e-8 rad of turn on a heading of 0.4 rad: the comparison is good to the heading's last digit.
            double turn = road.At(road.EndStation).Value.Heading - StartHeading;
            Assert.True(Math.Abs(turn - 2e-6 * k) <= 1e-15, "turn " + turn);
            Assert.True(road.At(1010.0 + 1.5e-6).IsOk);
        }

        [Fact]
        public void An_axis_with_no_elements_is_H06()
        {
            var built = HorizontalAlignment.Build(Start(), new HorizontalElement[0]);

            Assert.False(built.IsAvailable);
            Issue issue = Assert.Single(built.Issues);
            Assert.Equal("H-06", issue.RuleId);
            Assert.Equal(IssueSeverity.Error, issue.Severity);
            Assert.Equal(OutputKind.RoadAxis, Assert.Single(issue.Blocks).Kind);
        }

        [Theory]
        [InlineData(ElementKind.Arc, 0.0, 0.0, "arc-without-radius")]
        [InlineData(ElementKind.Arc, 1.0 / 300.0, 1.0 / 250.0, "arc-radii-differ")]
        [InlineData(ElementKind.Clothoid, 1.0 / 300.0, 1.0 / 300.0, "clothoid-radii-equal")]
        [InlineData(ElementKind.Clothoid, 0.0, 0.0, "clothoid-radii-equal")]
        public void Fields_that_do_not_fit_the_kind_are_H02_Errors(ElementKind kind, double k1, double k2,
                                                                   string reason)
        {
            var built = HorizontalAlignment.Build(Start(),
                new[] { Straight(100.0), new HorizontalElement(kind, 50.0, k1, k2, SourceRef.None) });

            Assert.False(built.IsAvailable);
            Issue issue = Assert.Single(built.Issues);
            Assert.Equal("H-02", issue.RuleId);
            Assert.Equal(IssueSeverity.Error, issue.Severity);
            Assert.Equal(reason, issue.Data["reason"]);
            Assert.Equal("1", issue.Data["index"]);
        }

        [Fact]
        public void A_straight_with_a_radius_is_an_H02_Warning_and_stays_straight()
        {
            var built = HorizontalAlignment.Build(Start(heading: 0.0),
                new[] { new HorizontalElement(ElementKind.Straight, 100.0, 1.0 / 300.0, 1.0 / 300.0, SourceRef.None) });

            Assert.True(built.IsAvailable);
            Issue issue = Assert.Single(built.Issues);
            Assert.Equal("H-02", issue.RuleId);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Assert.Empty(issue.Blocks);
            Assert.Equal("straight-with-radius", issue.Data["reason"]);
            AxisState end = built.Value.At(1100.0).Value;
            Assert.Equal(0.0, end.Curvature);
            Assert.Equal(StartE + 100.0, end.Point.E, 9);
            Assert.Equal(StartN, end.Point.N, 9);
        }

        [Fact]
        public void A_clothoid_whose_radius_differs_from_its_neighbour_at_a_joint_is_an_H04_Warning()
        {
            var into = HorizontalAlignment.Build(Start(), new[] { Arc(50.0, 1.0 / 300.0), Clothoid(60.0, 1.0 / 350.0, 0.0) });
            var outOf = HorizontalAlignment.Build(Start(), new[] { Clothoid(60.0, 0.0, 1.0 / 300.0), Straight(50.0) });

            foreach (var built in new[] { into, outOf })
            {
                Assert.True(built.IsAvailable);
                Issue issue = Assert.Single(built.Issues);
                Assert.Equal("H-04", issue.RuleId);
                Assert.Equal(IssueSeverity.Warning, issue.Severity);
                Assert.Equal(2, issue.Cells.Count);
            }
        }

        [Fact]
        public void A_joint_beside_an_element_in_H02_error_is_not_judged()
        {
            // The clothoid's equal radii are already an Error; its fix (make it an arc) changes the joint anyway.
            var built = BuildRoad(Straight(100.0), Clothoid(50.0, 1.0 / 300.0, 1.0 / 300.0), Straight(10.0));

            Assert.Equal(new[] { "H-02" }, built.Issues.Rules());
        }

        [Fact]
        public void Joints_that_match_or_hold_no_clothoid_raise_no_H04()
        {
            var matching = BuildRoad(Arc(50.0, 1.0 / 300.0), Clothoid(60.0, 1.0 / 300.0, 0.0), Straight(10.0));
            var compound = BuildRoad(Arc(50.0, 1.0 / 300.0), Arc(50.0, 1.0 / 250.0));
            var straightToArc = BuildRoad(Straight(50.0), Arc(50.0, -1.0 / 250.0));

            Assert.Empty(matching.Issues);
            Assert.Empty(compound.Issues);
            Assert.Empty(straightToArc.Issues);
        }

        [Fact]
        public void Locate_finds_no_foot_before_the_start_or_after_the_end()
        {
            var road = HorizontalAlignment.Build(Start(heading: 0.0), new[] { Straight(100.0) }).Value;

            var before = road.Locate(new PlanPoint(StartE - 5.0, StartN + 3.0));
            var after = road.Locate(new PlanPoint(StartE + 108.0, StartN));

            Assert.Equal(EvaluationStatus.OutsideRange, before.Status);
            Assert.Equal(EvaluationStatus.OutsideRange, after.Status);
            Assert.Equal(1000.0, after.RangeFrom);
            Assert.Equal(1100.0, after.RangeTo);
        }

        [Fact]
        public void Locate_at_an_arcs_centre_is_Ambiguous()
        {
            var road = Road(Straight(100.0), Arc(150.0, 1.0 / 300.0), Straight(100.0));
            AxisState arcStart = road.At(ToTheArc).Value;
            var centre = new PlanPoint(arcStart.Point.E - 300.0 * Math.Sin(arcStart.Heading),
                                       arcStart.Point.N + 300.0 * Math.Cos(arcStart.Heading));

            Assert.Equal(EvaluationStatus.Ambiguous, road.Locate(centre).Status);
        }

        [Fact]
        public void Locate_between_two_equally_near_feet_is_Ambiguous()
        {
            // A hairpin: east 100 m, a half circle of R 50 to the left, west 100 m. The point midway between the two
            // straights is 50 m from each.
            var road = HorizontalAlignment.Build(Start(heading: 0.0),
                new[] { Straight(100.0), Arc(Math.PI * 50.0, 1.0 / 50.0), Straight(100.0) }).Value;

            var found = road.Locate(new PlanPoint(StartE + 50.0, StartN + 50.0));

            Assert.Equal(EvaluationStatus.Ambiguous, found.Status);
        }

        [Fact]
        public void Locate_on_the_axis_at_an_element_end_returns_that_station()
        {
            var road = ThreeKinds();
            foreach (double end in new[] { 1000.0, ToTheArc, ToTheClothoid, End })
            {
                PlanPoint onAxis = road.PointAt(end, 0.0).Value;
                StationOffset found = road.Locate(onAxis).Value;
                Assert.Equal(end, found.Station, 8);
                Assert.Equal(0.0, found.Offset, 8);
            }
        }

        [Fact]
        public void The_road_axis_keeps_its_own_copy_of_the_elements()
        {
            var elements = new List<HorizontalElement> { Straight(100.0) };
            var road = HorizontalAlignment.Build(Start(), elements).Value;

            elements.Add(Straight(50.0));

            Assert.Equal(1100.0, road.EndStation);
            Assert.Equal(2, road.ElementEnds.Count);
        }

        [Fact]
        public void Programming_errors_throw_and_data_problems_do_not()
        {
            Assert.Throws<ArgumentNullException>(() => HorizontalAlignment.Build(null, new[] { Straight(1.0) }));
            Assert.Throws<ArgumentNullException>(() => HorizontalAlignment.Build(Start(), null));
            Assert.ThrowsAny<ArgumentException>(() => HorizontalAlignment.Build(Start(), new HorizontalElement[] { null }));
            Assert.Throws<ArgumentOutOfRangeException>(() => new HorizontalElement(ElementKind.Straight, double.NaN, 0, 0, SourceRef.None));
            Assert.Throws<ArgumentOutOfRangeException>(() => new HorizontalElement(ElementKind.Arc, 10, double.PositiveInfinity, 0, SourceRef.None));
            Assert.Throws<ArgumentOutOfRangeException>(() => new HorizontalElement((ElementKind)7, 10, 0, 0, SourceRef.None));
            Assert.Throws<ArgumentOutOfRangeException>(() => new AlignmentStart(double.NaN, new PlanPoint(0, 0), 0, SourceRef.None));
            Assert.Throws<ArgumentOutOfRangeException>(() => new AlignmentStart(0, new PlanPoint(double.NaN, 0), 0, SourceRef.None));
        }
    }
}
