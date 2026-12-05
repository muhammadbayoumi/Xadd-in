using System;
using System.Linq;
using mbi.stationx.core;
using StationX.Core.Tests.Harness;
using Xunit;
using static StationX.Core.Tests.Support.Make;

namespace StationX.Core.Tests
{
    /// <summary>Placing a section by shear (facts-geometry 4; design 4.4.5; SX 8.6).</summary>
    public class PlacementTests
    {
        private static readonly Built<HorizontalAlignment> TheRoad =
            BuildRoad(Straight(100.0), Arc(150.0, 1.0 / 300.0), Straight(100.0));

        private static readonly Built<VerticalProfile> TheProfile = BuildProfile(Pvi(900.0, 200.0), Pvi(1500.0, 212.0));

        // One slope rising to the left at 2.5 %, 0.06 m of surfacing.
        private static readonly Built<RoadSurface> TheSurface =
            BuildSurface(Row(900.0, 0.025, -0.025, 0.0, 0.06), Row(1500.0, 0.025, -0.025, 0.0, 0.06));

        private static readonly SecondaryAxis BridgeAxis = Axis((1000.0, 4.25));

        private static SectionPlacer Placer()
        {
            return new SectionPlacer(TheRoad, TheProfile, TheSurface);
        }

        private static Built<HorizontalAlignment> BlockedRoad()
        {
            var blocked = BuildRoad(Straight(0.0));
            Assert.False(blocked.IsAvailable);
            return blocked;
        }

        [Fact]
        public void The_reference_level_is_the_road_profile_plus_the_rise_to_the_axis_minus_the_surfacing()
        {
            double zRef = Placer().ReferenceElevation(BridgeAxis, 1050.0).Value;

            Assert.Equal(200.0 + 0.02 * 150.0 + 0.025 * 4.25 - 0.06, zRef, 12);
        }

        [Fact]
        public void The_frame_points_plus_dX_left_and_a_positive_skew_turns_it_counter_clockwise()
        {
            AxisState road = TheRoad.Value.At(1050.0).Value;
            PlanPoint b = BridgeAxis.At(TheRoad.Value, 1050.0).Value.Point;

            PlacementFrame square = Placer().Frame(BridgeAxis, 1050.0, 0.0).Value;
            PlacementFrame skewed = Placer().Frame(BridgeAxis, 1050.0, 0.2).Value;

            Assert.Equal(road.Heading + Math.PI / 2.0, square.Direction, 15);
            Assert.Equal(road.Heading + Math.PI / 2.0 + 0.2, skewed.Direction, 15);
            Assert.Equal(b.E, square.Origin.E);
            Assert.Equal(b.N, square.Origin.N);
            Assert.Equal(0.2, skewed.Skew);
            Assert.Equal(4.25, skewed.Axis.Offset);
        }

        [Theory]
        [InlineData(0.0)]
        [InlineData(0.3)]
        [InlineData(-0.2)]
        public void A_point_with_dX_0_is_the_axis_point_at_the_reference_level_plus_dY(double skew)
        {
            var placer = Placer();
            PlanPoint b = BridgeAxis.At(TheRoad.Value, 1050.0).Value.Point;
            double zRef = placer.ReferenceElevation(BridgeAxis, 1050.0).Value;

            PlacedPoint p = placer.Place(BridgeAxis, 1050.0, skew, 0.0, -1.5);

            Assert.Equal(b.E, p.E.Value, 9);
            Assert.Equal(b.N, p.N.Value, 9);
            Assert.Equal(zRef - 1.5, p.Z.Value, 9);
            Assert.Equal(1050.0, p.RoadStation.Value, 9);
            Assert.Equal(4.25, p.RoadOffset.Value, 9);
        }

        [Fact]
        public void An_orthogonal_section_needs_no_plan_geometry_for_its_elevations()
        {
            var placer = new SectionPlacer(BlockedRoad(), TheProfile, TheSurface);

            PlacedPoint p = placer.Place(BridgeAxis, 1050.0, 0.0, 3.0, -1.0);

            Assert.Null(p.E);
            Assert.Null(p.N);
            Assert.Equal(200.0 + 0.02 * 150.0 + 0.025 * 4.25 - 0.06 - 1.0 + 0.025 * 3.0, p.Z.Value, 12);
            Assert.Equal(1050.0, p.RoadStation.Value);
            Assert.Equal(7.25, p.RoadOffset.Value);
            Assert.True(placer.ReferenceElevation(BridgeAxis, 1050.0).IsOk);
        }

        [Fact]
        public void A_skewed_section_needs_the_road_axis_for_its_elevations()
        {
            var placer = new SectionPlacer(BlockedRoad(), TheProfile, TheSurface);

            PlacedPoint p = placer.Place(BridgeAxis, 1050.0, 0.3, 3.0, -1.0);

            Assert.Null(p.E);
            Assert.Null(p.Z);
            Assert.Null(p.RoadStation);
            Assert.Equal(3.0, p.DX);
            Assert.Equal(-1.0, p.DY);
        }

        [Fact]
        public void Without_a_profile_a_point_keeps_its_plan_and_has_no_elevation()
        {
            var placer = new SectionPlacer(TheRoad, BuildProfile(Pvi(900.0, 200.0)), TheSurface);

            PlacedPoint p = placer.Place(BridgeAxis, 1050.0, 0.0, 3.0, -1.0);

            Assert.NotNull(p.E);
            Assert.NotNull(p.N);
            Assert.Null(p.Z);
        }

        [Fact]
        public void A_skewed_point_beyond_the_road_axis_has_its_plan_but_no_elevation()
        {
            // At 1000.5 a skew of +0.5 rad sends +dX back along the road: 10 m of dX is 4.8 m before the start.
            PlacedPoint p = Placer().Place(BridgeAxis, 1000.5, 0.5, 10.0, 0.0);

            Assert.NotNull(p.E);
            Assert.NotNull(p.N);
            Assert.Null(p.RoadStation);
            Assert.Null(p.Z);
        }

        [Fact]
        public void A_skewed_point_whose_own_station_is_outside_the_surface_rows_has_no_elevation()
        {
            var road = HorizontalAlignment.Build(Start(station: 900.0), new[] { Straight(300.0) });
            var surface = BuildSurface(Row(1000.0, 0.025, -0.025), Row(1100.0, 0.025, -0.025));
            var placer = new SectionPlacer(road, TheProfile, surface);

            PlacedPoint p = placer.Place(BridgeAxis, 1000.5, 0.5, 10.0, 0.0);

            Assert.NotNull(p.E);
            Assert.True(p.RoadStation.Value < 1000.0, "the point's own station " + p.RoadStation);
            Assert.Null(p.Z);
        }

        [Fact]
        public void A_station_outside_a_varying_offset_places_nothing()
        {
            var shortAxis = Axis((1000.0, 4.0), (1050.0, 5.0));

            PlacedPoint p = Placer().Place(shortAxis, 1080.0, 0.0, 1.0, 0.0);

            Assert.Null(p.E);
            Assert.Null(p.N);
            Assert.Null(p.Z);
            Assert.Null(p.RoadStation);
            Assert.Null(p.RoadOffset);
        }

        [Fact]
        public void Frame_and_reference_level_are_asked_for_only_when_their_inputs_are_built()
        {
            var noRoad = new SectionPlacer(BlockedRoad(), TheProfile, TheSurface);
            var noProfile = new SectionPlacer(TheRoad, BuildProfile(Pvi(900.0, 200.0)), TheSurface);

            Assert.Throws<InvalidOperationException>(() => noRoad.Frame(BridgeAxis, 1050.0, 0.0));
            Assert.Throws<InvalidOperationException>(() => noProfile.ReferenceElevation(BridgeAxis, 1050.0));
            Assert.Throws<ArgumentNullException>(() => Placer().Place(null, 1050.0, 0.0, 0.0, 0.0));
            Assert.Throws<ArgumentNullException>(() => new SectionPlacer(null, TheProfile, TheSurface));
        }

        [Fact]
        public void The_core_places_by_shear_never_by_rotation()
        {
            // section_placement.json carries the same arc section twice: sheared (the method) and rotated (for
            // comparison only, facts-geometry 4.3). The core must give the first and not the second.
            var file = VectorFile.Load("section_placement.json");
            var sheared = file.Case("PL-ARC-ORTHO");
            var rotated = file.Case("PL-ARC-ROTATE");
            var inp = sheared["inputs"];
            var road = VectorModel.BuildAlignment(
                (Newtonsoft.Json.Linq.JObject)VectorFile.Load("alignment.json").Case("AL-ELEMENT-ENDS")["inputs"]["alignment"]);
            var placer = new SectionPlacer(road, VectorModel.BuildProfile((Newtonsoft.Json.Linq.JArray)inp["profile"]),
                VectorModel.BuildSurface((Newtonsoft.Json.Linq.JArray)inp["crossfall"], (double)inp["surfacing"]));
            var axis = VectorModel.Axis("Bridge axis", (Newtonsoft.Json.Linq.JArray)inp["bridge_offset"]);

            var pairs = sheared["expected"]["points"].Zip(rotated["expected"]["points"], (s, r) => new { s, r });
            foreach (var pair in pairs.Where(p => (double)p.s["dY"] != 0.0))
            {
                PlacedPoint p = placer.Place(axis, (double)inp["station"], 0.0, (double)pair.s["dX"], (double)pair.s["dY"]);
                Assert.Equal((double)pair.s["E"], p.E.Value, 1e-6);
                Assert.Equal((double)pair.s["Z"], p.Z.Value, 1e-6);
                double moved = Math.Abs(p.E.Value - (double)pair.r["E"]) + Math.Abs(p.Z.Value - (double)pair.r["Z"]);
                Assert.True(moved > 1e-5, "the point sits where a rotation would put it");
            }
        }
    }
}
