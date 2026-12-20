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
        public void A_station_a_rounding_short_of_an_element_end_belongs_to_the_element_ahead()
        {
            // Element starts are sums of typed lengths: 1100 + 32.572 is 1132.5720000000001, one ulp above the typed
            // 1132.572. The slack gives such a station to the element ahead, as design 4.4.3 gives the boundary.
            var typed = HorizontalAlignment.Build(Start(station: 1100.0, heading: 0.0),
                new[] { Straight(32.572), Arc(50.0, 1.0 / 300.0) }).Value;
            Assert.True(typed.ElementEnds[1].Station > 1132.572);

            AxisState atTyped = typed.At(1132.572).Value;
            AxisState halfTheSlackShort = ThreeKinds().At(ToTheArc - 0.5e-9).Value;

            Assert.Equal(1, atTyped.ElementIndex);
            Assert.Equal(1.0 / 300.0, atTyped.Curvature);
            Assert.Equal(1, halfTheSlackShort.ElementIndex);
            Assert.Equal(1.0 / 300.0, halfTheSlackShort.Curvature);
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
            var road = Road(Arc(fullCircle, 1.0 / 50.0), Arc(10.0, 1.0 / 50.0));

            double heading = road.At(road.EndStation).Value.Heading;

            Assert.Equal(StartHeading + 2.0 * Math.PI + 0.2, heading, 12);
        }

        [Fact]
        public void An_element_that_turns_past_a_full_circle_is_C04_and_blocks_the_road_axis()
        {
            // A radius typed in kilometres, or a curvature typed where the radius goes, curls one element into tens of
            // turns. A full circle, a 270-degree loop ramp and a clothoid out of a straight with a spiral angle of π
            // (facts-geometry 1.3) are road geometry and build.
            var cell = new SourceRef(StationXLayout.AlignmentTable, 2, "Radius");
            var kilometres = HorizontalAlignment.Build(Start(),
                new[] { Straight(100.0), new HorizontalElement(ElementKind.Arc, 50.0, 1.0 / 0.3, 1.0 / 0.3, cell) });
            var curvatureForRadius = BuildRoad(Clothoid(100.0, 0.0, 1.0 / 0.00333));
            double reverse = 2.0 * Math.PI / 100.0 * 1.01;
            var reverseClothoid = BuildRoad(Clothoid(100.0, reverse, -reverse));

            foreach (var built in new[] { kilometres, curvatureForRadius, reverseClothoid })
            {
                Assert.False(built.IsAvailable);
                Issue issue = Assert.Single(built.Issues);
                Assert.Equal("C-04", issue.RuleId);
                Assert.Equal(IssueSeverity.Error, issue.Severity);
                Assert.Equal(OutputKind.RoadAxis, Assert.Single(issue.Blocks).Kind);
                Assert.Equal("turn", issue.Data["field"]);
            }
            Assert.Equal(cell, Assert.Single(kilometres.Issues.Single().Cells));
            Assert.Equal("1", kilometres.Issues.Single().Data["index"]);
            Assert.Equal(50.0 / 0.3, double.Parse(kilometres.Issues.Single().Data["value"],
                                                  System.Globalization.CultureInfo.InvariantCulture));

            Assert.Empty(BuildRoad(Arc(2.0 * Math.PI * 50.0, 1.0 / 50.0)).Issues);
            Assert.Empty(BuildRoad(Straight(50.0), Arc(1.5 * Math.PI * 60.0, 1.0 / 60.0), Straight(50.0)).Issues);
            Assert.Empty(BuildRoad(Clothoid(2.0 * Math.PI * 100.0, 0.0, 1.0 / 100.0)).Issues);
            // The Fresnel clothoid to z = √2 turns exactly π in its spiral angle, but its curvature times its length
            // rounds to one ulp past 2π: the limit's relative 1e-9 lets it through.
            double z = Math.Sqrt(2.0);
            Assert.True(Math.PI * z * z > 2.0 * Math.PI);
            Assert.Empty(BuildRoad(Clothoid(z, 0.0, Math.PI * z)).Issues);
        }

        [Fact]
        public void A_zero_or_negative_length_is_H03_and_blocks_the_road_axis()
        {
            var cell = new SourceRef(StationXLayout.AlignmentTable, 1, "Length");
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

        [Theory]
        [InlineData(1.0 / 300.0, 1.0 / 300.0)]
        [InlineData(0.0, 1.0 / 300.0)]
        [InlineData(1.0 / 300.0, 0.0)]
        public void A_straight_with_a_radius_is_an_H02_Warning_and_stays_straight(double k1, double k2)
        {
            var straight = new HorizontalElement(ElementKind.Straight, 100.0, k1, k2, SourceRef.None);
            var built = HorizontalAlignment.Build(Start(heading: 0.0), new[] { straight });
            var intoAClothoid = HorizontalAlignment.Build(Start(heading: 0.0),
                new[] { straight, Clothoid(60.0, 0.0, 1.0 / 300.0) });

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

            // Ignored means ignored everywhere: the joint is judged with the straight's curvature, 0.
            Assert.Equal(new[] { "H-02" }, intoAClothoid.Issues.Rules());
            Assert.Equal(0.0, intoAClothoid.Value.ElementEnds[0].Curvature);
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
        public void H04s_limit_is_one_part_in_a_billion_of_the_curvature()
        {
            // #100 item 4: a radius 1 mm off at R 300 m is reported, and so is anything above relative 1e-9; a
            // difference at the level of rounding is not.
            double k = 1.0 / 300.0;
            var millimetreOff = BuildRoad(Arc(50.0, k), Clothoid(60.0, 1.0 / 300.001, 0.0));
            var justAbove = BuildRoad(Arc(50.0, k), Clothoid(60.0, k * (1.0 + 2e-9), 0.0));
            double fourUlps = k + 4.0 * (k * 1.1102230246251565e-16);
            Assert.NotEqual(k, fourUlps);
            var rounding = BuildRoad(Arc(50.0, k), Clothoid(60.0, fourUlps, 0.0));

            Assert.Equal(new[] { "H-04" }, millimetreOff.Issues.Rules());
            Assert.Equal(new[] { "H-04" }, justAbove.Issues.Rules());
            Assert.Empty(rounding.Issues);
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

            // A lone arc: g is flat at its centre, so no scan step need see it fall.
            var lone = Road(Arc(150.0, 1.0 / 300.0));
            AxisState loneStart = lone.At(StartStation).Value;
            var loneCentre = new PlanPoint(loneStart.Point.E - 300.0 * Math.Sin(loneStart.Heading),
                                           loneStart.Point.N + 300.0 * Math.Cos(loneStart.Heading));
            Assert.Equal(EvaluationStatus.Ambiguous, lone.Locate(loneCentre).Status);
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

        [Theory]
        [InlineData(1.0)]
        [InlineData(-1.0)]
        public void Locate_returns_the_nearest_of_two_unequal_feet(double sense)
        {
            // facts-geometry 1.6 step 3. A hairpin (east 100 m, a half circle of R 50, west 100 m) with the point 30 m
            // from the first straight and 70 m from the second; and a 270-degree loop ramp at R 60 whose exit straight
            // runs 67 m from a point 3 m inside the arc. Both senses, so the offset's sign plays no part in the choice.
            var hairpin = HorizontalAlignment.Build(Start(heading: 0.0),
                new[] { Straight(100.0), Arc(Math.PI * 50.0, sense / 50.0), Straight(100.0) }).Value;
            var loop = HorizontalAlignment.Build(Start(heading: 0.0),
                new[] { Straight(100.0), Arc(1.5 * Math.PI * 60.0, sense / 60.0), Straight(150.0) }).Value;

            StationOffset inTheHairpin = hairpin.Locate(new PlanPoint(StartE + 50.0, StartN + sense * 30.0)).Value;
            StationOffset inTheLoop = loop.Locate(loop.PointAt(1110.0, sense * 3.0).Value).Value;

            Assert.Equal(1050.0, inTheHairpin.Station, 6);
            Assert.Equal(sense * 30.0, inTheHairpin.Offset, 6);
            Assert.Equal(1110.0, inTheLoop.Station, 6);
            Assert.Equal(sense * 3.0, inTheLoop.Offset, 6);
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
        public void Locate_never_takes_a_farthest_point_for_a_foot()
        {
            // A left arc of R 100 m, 100 m long, from the origin heading east: its centre is (0, 100). On a normal at an
            // end, a point 150 m out lies beyond the centre, where that end is the farthest point of the circle and g
            // rises through 0 (facts-geometry 1.6 step 1); 50 m out it lies before the centre, and the end is a foot.
            var arc = HorizontalAlignment.Build(Start(station: 0.0, e: 0.0, n: 0.0, heading: 0.0),
                new[] { Arc(100.0, 0.01) }).Value;
            var straightThenArc = HorizontalAlignment.Build(Start(station: 0.0, e: 0.0, n: 0.0, heading: 0.0),
                new[] { Straight(100.0), Arc(100.0, 0.01) }).Value;
            AxisState arcEnd = arc.At(100.0).Value;

            Func<double, PlanPoint> onTheEndNormal = v => new PlanPoint(arcEnd.Point.E - v * Math.Sin(arcEnd.Heading),
                                                                        arcEnd.Point.N + v * Math.Cos(arcEnd.Heading));

            Assert.Equal(EvaluationStatus.OutsideRange, arc.Locate(new PlanPoint(0.0, 150.0)).Status);
            Assert.Equal(EvaluationStatus.OutsideRange, arc.Locate(onTheEndNormal(150.0)).Status);
            Assert.Equal(EvaluationStatus.OutsideRange, straightThenArc.Locate(new PlanPoint(100.0, 150.0)).Status);

            StationOffset atStart = arc.Locate(new PlanPoint(0.0, 50.0)).Value;
            StationOffset atEnd = arc.Locate(onTheEndNormal(50.0)).Value;
            Assert.Equal(0.0, atStart.Station, 9);
            Assert.Equal(50.0, atStart.Offset, 9);
            Assert.Equal(100.0, atEnd.Station, 9);
            Assert.Equal(50.0, atEnd.Offset, 9);
        }

        [Fact]
        public void Locate_judges_a_foot_past_an_end_by_its_station_as_At_judges_the_station()
        {
            // The same arc, continued past either end by a few nanometres: the foot of a point on that normal lies on
            // the arc's circle at that station. Whether it counts is the station's question, whatever the offset.
            var arc = HorizontalAlignment.Build(Start(station: 0.0, e: 0.0, n: 0.0, heading: 0.0),
                new[] { Arc(100.0, 0.01) }).Value;
            Func<double, double, PlanPoint> onTheCircle = (s, v) => new PlanPoint(
                100.0 * Math.Sin(s / 100.0) - v * Math.Sin(s / 100.0),
                100.0 - 100.0 * Math.Cos(s / 100.0) + v * Math.Cos(s / 100.0));

            foreach (double v in new[] { -100.0, 50.0 })
            {
                Evaluation<StationOffset> justPastTheEnd = arc.Locate(onTheCircle(100.0 + 0.7e-9, v));
                Evaluation<StationOffset> justBeforeTheStart = arc.Locate(onTheCircle(-0.7e-9, v));
                Assert.True(justPastTheEnd.IsOk, "v = " + v);
                Assert.Equal(100.0, justPastTheEnd.Value.Station);
                Assert.True(justBeforeTheStart.IsOk, "v = " + v);
                Assert.Equal(0.0, justBeforeTheStart.Value.Station);

                Assert.Equal(EvaluationStatus.OutsideRange, arc.Locate(onTheCircle(100.0 + 1.8e-9, v)).Status);
                Assert.Equal(EvaluationStatus.OutsideRange, arc.Locate(onTheCircle(-1.8e-9, v)).Status);
            }
            Assert.True(arc.At(100.0 + 0.7e-9).IsOk);
            Assert.Equal(EvaluationStatus.OutsideRange, arc.At(100.0 + 1.8e-9).Status);
        }

        [Fact]
        public void Locate_keeps_a_foot_on_an_end_normal_through_the_points_own_rounding()
        {
            // The re-review on #102. At survey size a point's coordinates carry a few 1e-10 m of rounding, and its
            // foot's station that divided by 1 - κv: on the end normal of an R 44 m arc, 0.8R and 0.9R inside the curve.
            // And a foot a rounding inside the end, where the last scan step also holds a rise of g: 2,500 m out on the
            // end normal of a clothoid from R 20 m to a straight, near the origin.
            int missed = 0;
            for (int h = 0; h < 400; h++)
            {
                double heading = -Math.PI + h * (2.0 * Math.PI / 400.0) + 0.001;
                var loop = HorizontalAlignment.Build(Start(station: 0.0, e: 512345.678, n: 2705983.21, heading: heading),
                    new[] { Straight(120.0), Arc(50.0, 1.0 / 44.0) }).Value;
                var spiral = HorizontalAlignment.Build(Start(station: 0.0, e: 0.0, n: 0.0, heading: 0.3 + h * 1e-3),
                    new[] { Straight(100.0), Clothoid(100.0, 1.0 / 20.0, 0.0) }).Value;
                foreach (var probe in new[]
                {
                    new { Road = loop, Offset = 0.8 * 44.0 }, new { Road = loop, Offset = 0.9 * 44.0 },
                    new { Road = spiral, Offset = 2500.0 },
                })
                {
                    Evaluation<StationOffset> found = probe.Road.Locate(probe.Road.PointAt(probe.Road.EndStation, probe.Offset).Value);
                    if (!found.IsOk || Math.Abs(found.Value.Station - probe.Road.EndStation) > 1e-6) missed++;
                }
            }

            Assert.Equal(0, missed);
        }

        [Fact]
        public void The_inverses_scan_grid_stays_bounded_when_lengths_are_typed_far_too_long()
        {
            // The re-review on #102. A straight of 1,000,000 km and an arc of 50 km: at most 1,000 steps of length and
            // 126 of turn an element, so Build makes the grid without running out of memory.
            var road = HorizontalAlignment.Build(Start(heading: 0.0),
                new[] { Straight(1e9), Arc(50000.0, 1.0 / 8000.0) }).Value;
            var grid = (double[])typeof(HorizontalAlignment)
                .GetField("_scanStation", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .GetValue(road);

            Assert.True(grid.Length <= 1 + 1000 + 1000, "scan nodes: " + grid.Length);
            StationOffset found = road.Locate(road.PointAt(StartStation + 5e8, 3.0).Value).Value;
            Assert.Equal(StartStation + 5e8, found.Station, 3);
            Assert.Equal(3.0, found.Offset, 6);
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
