using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml;
using mbi.platform;
using mbi.platform.drawing;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using Platform.Tests.Drawing;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// A pile type's elevation as a scene (plan #310, part R2e), the entity kinds and the lap role. Every schedule is built
    /// through the core's public API, so each size and place checked here is the core's computation.
    /// </summary>
    public class ElevationSceneTests
    {
        private const string Bar1 = "drawing.bar.1";
        private const string Bar2 = "drawing.bar.2";
        private const string Bar3 = "drawing.bar.3";

        [Fact]
        public void An_elevation_draws_the_concrete_rings_and_bars_from_the_core()
        {
            PileTypeSchedule type = Uniform();
            Scene scene = ElevationScene.Draw(type, "v1");

            Assert.Equal(new Point2(0, 0), scene.LocalOrigin);
            Assert.Equal(4 * 1000.0 / 12000, scene.VerticalExaggeration, 12);
            Assert.Equal("v1", scene.Version);
            Assert.Empty(type.Laps);
            AssertLayers(scene, ("concrete", PileRoles.Concrete, 0), ("ring", PileRoles.Ring, 1), ("bar.1", Bar1, 2));

            AssertBox(Assert.Single(Boxes(scene, "concrete")), 0.5, 0, -12, "drawing.concrete", ("drawing.concrete", 1.0), "type", "P1");

            Polyline[] rings = Lines(scene, "ring");
            double[] at = { 0, -2.5, -5, -7.5, -10, -12 };
            Assert.Equal(6, rings.Length);
            for (int i = 0; i < rings.Length; i++)
                AssertRing(rings[i], "P1-04", at[i], 774 / 2000.0);               // inside the T20: 830 - 2 * 20 - 16

            AssertBars(scene, "bar.1",                                     // on the circle of 830 less 20
                (Bar1, "P1-01", -(830 - 20) / 2000.0, 0, -12),
                (Bar1, "P1-01", (830 - 20) / 2000.0, 0, -12));
        }

        [Fact]
        public void A_stock_lap_is_filled_and_its_two_bars_stand_on_two_tracks()
        {
            Scene scene = ElevationScene.Draw(StockLap(), "v2");

            Assert.Equal(4 * 1000.0 / 18000, scene.VerticalExaggeration, 12);
            Assert.Equal("v2", scene.Version);
            AssertLayers(scene, ("concrete", PileRoles.Concrete, 0), ("lap", PileRoles.Lap, 0), ("ring", PileRoles.Ring, 1),
                ("bar.1", Bar1, 2));

            AssertBox(Assert.Single(Boxes(scene, "concrete")), 0.5, 0, -18, "drawing.concrete", ("drawing.concrete", 1.0), "type", "P1");

            AssertBox(Assert.Single(Boxes(scene, "lap")), 830 / 2000.0, -11.2, -12, PileRoles.Lap, null, "type", "P1");

            AssertBars(scene, "bar.1",
                (Bar1, "P1-01", -(830 - 20) / 2000.0, 0, -12),
                (Bar1, "P1-02", -((830 - 20) / 2000.0 - 1.6 * 0.02), -11.2, -18),      // track 1
                (Bar1, "P1-01", (830 - 20) / 2000.0, 0, -12),
                (Bar1, "P1-02", (830 - 20) / 2000.0 - 1.6 * 0.02, -11.2, -18));

            Polyline[] rings = Lines(scene, "ring");
            double[] at = { 0, -2.5, -5, -7.5, -10, -12.5, -15, -17.5, -18 };
            Assert.Equal(9, rings.Length);
            for (int i = 0; i < rings.Length; i++)
                AssertRing(rings[i], "P1-07", at[i], 774 / 2000.0);
        }

        [Fact]
        public void Each_bar_size_takes_its_role_and_each_ring_its_diameter()
        {
            Scene scene = ElevationScene.Draw(SizeChange(), "v1");

            AssertLayers(scene, ("concrete", PileRoles.Concrete, 0), ("lap", PileRoles.Lap, 0), ("ring", PileRoles.Ring, 1),
                ("bar.1", Bar1, 2), ("bar.2", Bar2, 2));

            AssertBox(Assert.Single(Boxes(scene, "lap")), 830 / 2000.0, -6, -7, PileRoles.Lap, null, "type", "P1");

            // The T25 is drawing.bar.1 and the T20 drawing.bar.2, each on the circle of its own size.
            AssertBars(scene, "bar.1",
                (Bar1, "P1-01", -(830 - 25) / 2000.0, 0, -7),
                (Bar1, "P1-01", (830 - 25) / 2000.0, 0, -7));
            AssertBars(scene, "bar.2",
                (Bar2, "P1-02", -((830 - 20) / 2000.0 - 1.6 * 0.02), -6, -12),         // track 1
                (Bar2, "P1-02", (830 - 20) / 2000.0 - 1.6 * 0.02, -6, -12));

            Polyline[] rings = Lines(scene, "ring");
            double[] at = { 0, -2.5, -5, -7.5, -10, -12 };
            Assert.Equal(6, rings.Length);
            for (int i = 0; i < 3; i++)
                AssertRing(rings[i], "P1-07", at[i], 764 / 2000.0);             // inside the T25
            for (int i = 3; i < 6; i++)
                AssertRing(rings[i], "P1-08", at[i], 774 / 2000.0);             // inside the T20
        }

        [Fact]
        public void Sizes_that_grow_downward_keep_their_roles_largest_first()
        {
            // 12T20 over the first 6 m, then 16T25: twelve lines run P1-01 T20 to 7.00 m and P1-03 T25 from 6.00 m; the
            // four lines added start one lap above, at 5.00 m: P1-02 T25 to the bottom.
            PileTypeSchedule type = One(Schedule(Pile, "P1",
                new[] { new LongitudinalZoneRow(0, "P1", 0, 6000, 12, 20), new LongitudinalZoneRow(1, "P1", 6000, 12000, 16, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 4000, 10, 100), new SpiralZoneRow(1, "P1", 4000, 12000, 10, 150) }, Rings));
            Scene scene = ElevationScene.Draw(type, "v1");

            AssertLayers(scene, ("concrete", PileRoles.Concrete, 0), ("lap", PileRoles.Lap, 0), ("ring", PileRoles.Ring, 1),
                ("bar.1", Bar1, 2), ("bar.2", Bar2, 2));

            // The T25 takes drawing.bar.1 though the T20 comes first top down. Of its two patterns, the one that spans the
            // cage comes first and stands at the full radius; the other spans 7 m of 12, at half the radius.
            AssertBars(scene, "bar.1",
                (Bar1, "P1-03", -((830 - 25) / 2000.0 - 1.6 * 0.025), -6, -12),        // track 1
                (Bar1, "P1-03", (830 - 25) / 2000.0 - 1.6 * 0.025, -6, -12),
                (Bar1, "P1-02", -(830 - 25) / 2000.0 * (1 - 1.0 / 2), -5, -12),
                (Bar1, "P1-02", (830 - 25) / 2000.0 * (1 - 1.0 / 2), -5, -12));
            AssertBars(scene, "bar.2",
                (Bar2, "P1-01", -(830 - 20) / 2000.0, 0, -7),
                (Bar2, "P1-01", (830 - 20) / 2000.0, 0, -7));

            Polyline[] rings = Lines(scene, "ring");
            double[] at = { 0, -2.5, -5, -7.5, -10, -12 };
            Assert.Equal(6, rings.Length);
            for (int i = 0; i < 2; i++)
                AssertRing(rings[i], "P1-08", at[i], 774 / 2000.0);             // inside the T20
            for (int i = 2; i < 6; i++)
                AssertRing(rings[i], "P1-09", at[i], 764 / 2000.0);             // inside the T25
        }

        [Fact]
        public void Bar_lines_that_stop_stand_inside_the_longer_ones()
        {
            // 16T20, then 12, then 8: four lines stop at 8.80 m, four at 4.80 m, and eight run the whole cage. The core
            // lists the lines that stop first; here the pattern that spans the most of the cage stands outermost.
            PileTypeSchedule three = One(Schedule(Pile, "P1",
                new[] { new LongitudinalZoneRow(0, "P1", 0, 4000, 16, 20), new LongitudinalZoneRow(1, "P1", 4000, 8000, 12, 20), new LongitudinalZoneRow(2, "P1", 8000, 12000, 8, 20) },
                Spiral, Rings));
            Scene scene = ElevationScene.Draw(three, "v1");
            AssertLayers(scene, ("concrete", PileRoles.Concrete, 0), ("ring", PileRoles.Ring, 1), ("bar.1", Bar1, 2));
            AssertBars(scene, "bar.1",
                (Bar1, "P1-01", -(830 - 20) / 2000.0, 0, -12),
                (Bar1, "P1-01", (830 - 20) / 2000.0, 0, -12),
                (Bar1, "P1-02", -(830 - 20) / 2000.0 * (1 - 1.0 / 3), 0, -8.8),
                (Bar1, "P1-02", (830 - 20) / 2000.0 * (1 - 1.0 / 3), 0, -8.8),
                (Bar1, "P1-03", -(830 - 20) / 2000.0 * (1 - 2.0 / 3), 0, -4.8),
                (Bar1, "P1-03", (830 - 20) / 2000.0 * (1 - 2.0 / 3), 0, -4.8));

            // 16T20, then 12, then 16 again: four lines stop at 4.80 m and start again at 7.20 m. Both patterns span the
            // cage, so they keep the core's order; the two bars of such a line do not overlap, so both take track 0.
            PileTypeSchedule two = One(Schedule(Pile, "P1",
                new[] { new LongitudinalZoneRow(0, "P1", 0, 4000, 16, 20), new LongitudinalZoneRow(1, "P1", 4000, 8000, 12, 20), new LongitudinalZoneRow(2, "P1", 8000, 12000, 16, 20) },
                Spiral, Rings));
            Scene sameSpan = ElevationScene.Draw(two, "v1");
            AssertLayers(sameSpan, ("concrete", PileRoles.Concrete, 0), ("ring", PileRoles.Ring, 1), ("bar.1", Bar1, 2));
            AssertBars(sameSpan, "bar.1",
                (Bar1, "P1-01", -(830 - 20) / 2000.0, 0, -12),
                (Bar1, "P1-01", (830 - 20) / 2000.0, 0, -12),
                (Bar1, "P1-02", -(830 - 20) / 2000.0 * (1 - 1.0 / 2), 0, -4.8),
                (Bar1, "P1-03", -(830 - 20) / 2000.0 * (1 - 1.0 / 2), -7.2, -12),
                (Bar1, "P1-02", (830 - 20) / 2000.0 * (1 - 1.0 / 2), 0, -4.8),
                (Bar1, "P1-03", (830 - 20) / 2000.0 * (1 - 1.0 / 2), -7.2, -12));
        }

        [Fact]
        public void A_line_s_bars_take_the_lowest_track_no_bar_they_overlap_has_taken()
        {
            Scene scene = ElevationScene.Draw(FourBars(), "v1");

            AssertLayers(scene, ("concrete", PileRoles.Concrete, 0), ("lap", PileRoles.Lap, 0), ("ring", PileRoles.Ring, 1),
                ("bar.1", Bar1, 2), ("bar.2", Bar2, 2), ("bar.3", Bar3, 2));
            AssertBox(Assert.Single(Boxes(scene, "lap")), 830 / 2000.0, -11, -12.7, PileRoles.Lap, null, "type", "P1");

            AssertBars(scene, "bar.1",
                (Bar1, "P1-01", -(830 - 25) / 2000.0, 0, -12),                        // track 0
                (Bar1, "P1-02", -((830 - 25) / 2000.0 - 1.6 * 0.025), -11, -12.5),     // track 1
                (Bar1, "P1-01", (830 - 25) / 2000.0, 0, -12),
                (Bar1, "P1-02", (830 - 25) / 2000.0 - 1.6 * 0.025, -11, -12.5));
            AssertBars(scene, "bar.2",
                (Bar2, "P1-03", -((830 - 20) / 2000.0 - 2 * 1.6 * 0.02), -11.5, -12.7),     // track 2
                (Bar2, "P1-03", (830 - 20) / 2000.0 - 2 * 1.6 * 0.02, -11.5, -12.7));
            AssertBars(scene, "bar.3",
                (Bar3, "P1-04", -((830 - 16) / 2000.0 - 3 * 1.6 * 0.016), -11.9, -18),      // track 3
                (Bar3, "P1-04", (830 - 16) / 2000.0 - 3 * 1.6 * 0.016, -11.9, -18));

            // The same, with the T20 ending where the T16 starts: each line is P1-03 T20 from 11.50 to 12.80 m, and P1-04
            // from 12.00 m, where P1-01 ends. P1-04 only touches P1-01, so it takes track 0 again.
            PileTypeSchedule touching = One(Schedule(EighteenMetres, "P1",
                new[] { new LongitudinalZoneRow(0, "P1", 0, 11500, 12, 25), new LongitudinalZoneRow(1, "P1", 11500, 12000, 12, 20), new LongitudinalZoneRow(2, "P1", 12000, 18000, 12, 16) },
                SpiralTo12000, RingsTo18000, toe: -20.5));
            Scene touches = ElevationScene.Draw(touching, "v1");
            AssertBars(touches, "bar.2",
                (Bar2, "P1-03", -((830 - 20) / 2000.0 - 2 * 1.6 * 0.02), -11.5, -12.8),     // track 2
                (Bar2, "P1-03", (830 - 20) / 2000.0 - 2 * 1.6 * 0.02, -11.5, -12.8));
            AssertBars(touches, "bar.3",
                (Bar3, "P1-04", -(830 - 16) / 2000.0, -12, -18),                           // track 0
                (Bar3, "P1-04", (830 - 16) / 2000.0, -12, -18));
        }

        [Fact]
        public void A_lap_is_read_from_the_bars_overlap_not_their_order_in_the_line()
        {
            // Where the bars below start one lap above the change (LowerBarsRunUp), the core lists a line's second bar
            // starting above its first: each of the four lines added at 6.00 m is P1-03 T20 from 5.20 to 6.30 m, then P1-02
            // T32 from 5.02 m. P1-02 laps P1-03 all the same, so it stands one track, 1.6 T32, further in than its own place.
            PileTypeSchedule type = One(Schedule(Pile, "P1",
                new[] { new LongitudinalZoneRow(0, "P1", 0, 6000, 8, 20), new LongitudinalZoneRow(1, "P1", 6000, 6300, 12, 20), new LongitudinalZoneRow(2, "P1", 6300, 12000, 12, 32) },
                Spiral, Rings, lapPosition: SizeChangeLapPosition.LowerBarsRunUp));
            IReadOnlyList<CageBar> added = type.Lines[type.Lines.Count - 1].Bars;
            Assert.Equal(new[] { ("P1-03", 5200.0, 6300.0, 20.0), ("P1-02", 5020.0, 12000.0, 32.0) },
                added.Select(bar => (bar.Mark, bar.From, bar.To, bar.Bar)));

            Scene scene = ElevationScene.Draw(type, "v1");
            AssertLayers(scene, ("concrete", PileRoles.Concrete, 0), ("lap", PileRoles.Lap, 0), ("ring", PileRoles.Ring, 1),
                ("bar.1", Bar1, 2), ("bar.2", Bar2, 2));

            // The eight lines that run the whole cage are one pattern, at the full radius; the four added are the other, at half.
            // Each laps, so its T32, P1-02, is on track 1.
            AssertBars(scene, "bar.2",                                                     // the T20
                (Bar2, "P1-01", -(830 - 20) / 2000.0, 0, -6.3),
                (Bar2, "P1-01", (830 - 20) / 2000.0, 0, -6.3),
                (Bar2, "P1-03", -(830 - 20) / 2000.0 * (1 - 1.0 / 2), -5.2, -6.3),
                (Bar2, "P1-03", (830 - 20) / 2000.0 * (1 - 1.0 / 2), -5.2, -6.3));
            AssertBars(scene, "bar.1",                                                     // the T32
                (Bar1, "P1-02", -((830 - 32) / 2000.0 - 1.6 * 0.032), -5.02, -12),                  // track 1
                (Bar1, "P1-02", (830 - 32) / 2000.0 - 1.6 * 0.032, -5.02, -12),
                (Bar1, "P1-02", -((830 - 32) / 2000.0 * (1 - 1.0 / 2) - 1.6 * 0.032), -5.02, -12),  // track 1, though it starts above P1-03
                (Bar1, "P1-02", (830 - 32) / 2000.0 * (1 - 1.0 / 2) - 1.6 * 0.032, -5.02, -12));
        }

        [Fact]
        public void Each_bar_is_drawn_with_the_role_Bar_gives_its_size()
        {
            // Both drawings look each bar's role up in one map of the type's sizes, read once for the type. The map is the
            // drawings' own, so the elevation is asked: of the four-bars type's three sizes, every bar drawn takes the role
            // PileRoles.Bar gives its size.
            PileTypeSchedule type = FourBars();
            Polyline[] drawn = ElevationScene.Draw(type, "v1").Layers.Where(layer => layer.Id.StartsWith("bar.", StringComparison.Ordinal))
                                                      .SelectMany(layer => layer.Primitives).Cast<Polyline>().ToArray();

            Assert.Equal(8, drawn.Length);
            Assert.Equal(new[] { 16.0, 20.0, 25.0 }, drawn.Select(line => Size(type, line)).Distinct().OrderBy(size => size));
            Assert.All(drawn, line => Assert.Equal(PileRoles.Bar(type, Size(type, line)), line.Stroke.Role));
        }

        [Fact]
        public void A_long_cage_has_a_lap_at_each_stock_joint()
        {
            // A 30 m cage of 20T25: each line is P2-01 from 0 to 12.00 m, P2-01 from 11.00 to 23.00 m, then P2-02 from 22.00 m.
            // The type's mark is typed with a space on each side.
            PileTypeSchedule type = One(Schedule(new PileTypeRow(0, " P2 ", 1200, 75, 30000, 2), "P2",
                new[] { new LongitudinalZoneRow(0, "P2", 0, 30000, 20, 25) },
                new[] { new SpiralZoneRow(0, "P2", 0, 30000, 12, 150) },
                new[] { new RingZoneRow(0, "P2", 0, 30000, 20, 3000) }, toe: -33.5));
            Assert.Equal("P2", type.Mark);
            Assert.Equal(new[] { (11000.0, 12000.0), (22000.0, 23000.0) }, type.Laps.Select(lap => (lap.From, lap.To)));
            Assert.Equal(1026.0, type.SpiralInsideDiameter);

            Scene scene = ElevationScene.Draw(type, "v3");

            Assert.Equal(4 * 1200.0 / 30000, scene.VerticalExaggeration, 12);
            Assert.Equal("v3", scene.Version);
            AssertBox(Assert.Single(Boxes(scene, "concrete")), 0.6, 0, -30, "drawing.concrete", ("drawing.concrete", 1.0), "type", "P2");

            Polygon[] laps = Boxes(scene, "lap");
            Assert.Equal(2, laps.Length);
            AssertBox(laps[0], 1026 / 2000.0, -11, -12, PileRoles.Lap, null, "type", "P2");
            AssertBox(laps[1], 1026 / 2000.0, -22, -23, PileRoles.Lap, null, "type", "P2");

            AssertBars(scene, "bar.1",
                (Bar1, "P2-01", -(1026 - 25) / 2000.0, 0, -12),                       // track 0
                (Bar1, "P2-01", -((1026 - 25) / 2000.0 - 1.6 * 0.025), -11, -23),      // track 1
                (Bar1, "P2-02", -(1026 - 25) / 2000.0, -22, -30),                      // track 0 again: it does not overlap the first
                (Bar1, "P2-01", (1026 - 25) / 2000.0, 0, -12),
                (Bar1, "P2-01", (1026 - 25) / 2000.0 - 1.6 * 0.025, -11, -23),
                (Bar1, "P2-02", (1026 - 25) / 2000.0, -22, -30));

            Polyline[] rings = Lines(scene, "ring");
            Assert.Equal(11, rings.Length);
            for (int i = 0; i < rings.Length; i++)
                AssertRing(rings[i], "P2-05", -3.0 * i, 956 / 2000.0);                // inside the T25: 1026 - 2 * 25 - 20
        }

        [Fact]
        public void A_type_without_ring_zones_has_no_ring_layer()
        {
            PileTypeSchedule type = Uniform(rings: new RingZoneRow[0]);

            AssertLayers(ElevationScene.Draw(type, "v1"), ("concrete", PileRoles.Concrete, 0), ("bar.1", Bar1, 2));
        }

        [Fact]
        public void A_type_an_Error_stopped_is_not_drawn()
        {
            // A ring zone of no size: V-01 stops the rings alone.
            PileSchedule schedule = Schedule(Pile, "P1", SixteenT20, Spiral, new[] { new RingZoneRow(0, "P1", 0, 12000, 0, 2500) });
            PileTypeSchedule type = Assert.Single(schedule.Types);
            Assert.Equal(new[] { BarRole.Ring }, type.Blocked);
            Assert.True(type.SpiralInsideDiameter.HasValue);

            Assert.Throws<ArgumentException>(() => ElevationScene.Draw(type, "v1"));
        }

        [Fact]
        public void The_cage_is_drawn_four_times_as_tall_as_the_pile_is_wide()
        {
            Assert.Equal(4 * 1000.0 / 12000, ElevationScene.Exaggeration(new PileTypeRow(0, "P1", 1000, 75, 12000, 2)), 12);
            Assert.Equal(4 * 1200.0 / 30000, ElevationScene.Exaggeration(new PileTypeRow(0, "P2", 1200, 75, 30000, 8)), 12);
            Assert.Equal(1e6, ElevationScene.Exaggeration(new PileTypeRow(0, "P3", 7812.5, 75, 0.03125, 1)));
        }

        [Fact]
        public void A_scene_takes_the_exaggeration_up_to_its_limit_and_no_further()
        {
            // At the limit: 4 * 7812.5 / 0.03125 is exactly 1e6, the most a scene takes. The low end, 1e-6, cannot come from
            // the core: V-01 refuses a cage longer than 200000 mm, and below it so long a cage needs a pile narrower than
            // 0.05 mm, in which no cage fits (F-01).
            PileTypeSchedule at = One(Schedule(new PileTypeRow(0, "P1", 7812.5, 75, 0.03125, 2), "P1",
                new[] { new LongitudinalZoneRow(0, "P1", 0, 0.03125, 16, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 0.03125, 10, 150) }, new RingZoneRow[0]));
            Assert.Equal(1e6, ElevationScene.Draw(at, "v1").VerticalExaggeration);

            // Past it: 4 * 7812.5 / 0.03 is past 1e6. The drawing asks the scene before it builds one, so it refuses with its
            // own exception, not with the ArgumentOutOfRangeException of the scene's constructor.
            PileTypeSchedule past = One(Schedule(new PileTypeRow(0, "P1", 7812.5, 75, 0.03, 2), "P1",
                new[] { new LongitudinalZoneRow(0, "P1", 0, 0.03, 16, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 0.03, 10, 150) }, new RingZoneRow[0]));
            Assert.False(Scene.TakesExaggeration(ElevationScene.Exaggeration(past.Row)));
            Assert.Throws<ArgumentException>(() => ElevationScene.Draw(past, "v1"));
        }

        [Fact]
        public void A_null_type_or_row_is_refused()
        {
            Assert.Throws<ArgumentNullException>(() => ElevationScene.Draw(null, "v1"));
            Assert.Throws<ArgumentNullException>(() => ElevationScene.Exaggeration(null));
        }

        [Fact]
        public void The_kinds_and_the_lap_role_are_the_agreed_ones()
        {
            Assert.Equal("type", PileEntities.Type);
            Assert.Equal("bar", PileEntities.Bar);
            Assert.Equal("drawing.lap", PileRoles.Lap);
        }

        [Fact]
        public void The_elevations_match_their_pictures()
        {
            AssertPicture("rebarx-elevation-default", Uniform(), "P1's elevation: a 12.000 m cage of 16T20");
            AssertPicture("rebarx-elevation-two-patterns", TwoPatterns(), "P1's elevation: 20T25, ten of them stopping at 12.000 m");
            AssertPicture("rebarx-elevation-size-change", SizeChange(), "P1's elevation: 16T25 lapping 16T20 at 6.000 m");
            AssertPicture("rebarx-elevation-four-bars", FourBars(), "P1's elevation: T25, T20 and T16, four bars of each line at 11.900 m");
        }

        // ---- The inputs ----------------------------------------------------------------------------------------

        /// <summary>The defaults of the tests: one pile type P1, and one zone of each kind over its 12 m cage.</summary>
        private static readonly PileTypeRow Pile = new PileTypeRow(0, "P1", 1000, 75, 12000, 2);
        private static readonly LongitudinalZoneRow[] SixteenT20 = { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 20) };
        private static readonly SpiralZoneRow[] Spiral = { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150) };
        private static readonly RingZoneRow[] Rings = { new RingZoneRow(0, "P1", 0, 12000, 16, 2500) };

        /// <summary>An 18 m cage in a 1000 mm pile, its 16T20 zone and its T16@2500 rings.</summary>
        private static readonly PileTypeRow EighteenMetres = new PileTypeRow(0, "P1", 1000, 75, 18000, 2);
        private static readonly LongitudinalZoneRow[] SixteenT20To18000 = { new LongitudinalZoneRow(0, "P1", 0, 18000, 16, 20) };
        private static readonly RingZoneRow[] RingsTo18000 = { new RingZoneRow(0, "P1", 0, 18000, 16, 2500) };

        /// <summary>The spiral over an 18 m cage: T10@150 down to 4.80 m and T10@100 below it, or down to 12.00 m.</summary>
        private static readonly SpiralZoneRow[] SpiralTo4800 = { new SpiralZoneRow(0, "P1", 0, 4800, 10, 150), new SpiralZoneRow(1, "P1", 4800, 18000, 10, 100) };
        private static readonly SpiralZoneRow[] SpiralTo12000 = { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150), new SpiralZoneRow(1, "P1", 12000, 18000, 10, 100) };

        /// <summary>The defaults: 16T20, T10@150 and T16@2500 over a 12 m cage of a 1000 mm pile.</summary>
        private static PileTypeSchedule Uniform(RingZoneRow[] rings = null)
        {
            return One(Schedule(Pile, "P1", SixteenT20, Spiral, rings ?? Rings));
        }

        /// <summary>An 18 m cage of 16T20, cut from 12 m stock: each line is P1-01 from 0 to 12.00 m, then P1-02 from 11.20 m.</summary>
        private static PileTypeSchedule StockLap()
        {
            return One(Schedule(EighteenMetres, "P1", SixteenT20To18000, SpiralTo4800, RingsTo18000, toe: -20.5));
        }

        /// <summary>
        /// 16T25 over the first 6 m and 16T20 over the last 6 m: each line is P1-01 T25 from 0 to 7.00 m, then P1-02 T20 from
        /// 6.00 m. The spiral is T10@150 down to 7.60 m and T10@100 below it.
        /// </summary>
        private static PileTypeSchedule SizeChange()
        {
            return One(Schedule(Pile, "P1",
                               new[] { new LongitudinalZoneRow(0, "P1", 0, 6000, 16, 25), new LongitudinalZoneRow(1, "P1", 6000, 12000, 16, 20) },
                               new[] { new SpiralZoneRow(0, "P1", 0, 7600, 10, 150), new SpiralZoneRow(1, "P1", 7600, 12000, 10, 100) }, Rings));
        }

        /// <summary>
        /// An 18 m cage: 12T25 to 11.50 m, 12T20 to 11.90 m, then 12T16. Each line is P1-01 T25 from 0 to 12.00 m, P1-02 T25
        /// from 11.00 to 12.50 m, P1-03 T20 from 11.50 to 12.70 m and P1-04 T16 from 11.90 m: from 11.90 to 12.00 m all four
        /// overlap.
        /// </summary>
        private static PileTypeSchedule FourBars()
        {
            return One(Schedule(EighteenMetres, "P1",
                               new[] { new LongitudinalZoneRow(0, "P1", 0, 11500, 12, 25), new LongitudinalZoneRow(1, "P1", 11500, 11900, 12, 20), new LongitudinalZoneRow(2, "P1", 11900, 18000, 12, 16) },
                               SpiralTo12000, RingsTo18000, toe: -20.5));
        }

        /// <summary>
        /// A pile like the R2 drawing page's P1: a 1200 mm pile with an 18 m cage of 20T25, ten of them stopping at 12.00 m;
        /// T12@100 down to 3.00 m and T12@150 below; T16 rings at 2 m.
        /// </summary>
        private static PileTypeSchedule TwoPatterns()
        {
            return One(Schedule(new PileTypeRow(0, "P1", 1200, 75, 18000, 2), "P1",
                               new[] { new LongitudinalZoneRow(0, "P1", 0, 11000, 20, 25), new LongitudinalZoneRow(1, "P1", 11000, 18000, 10, 25) },
                               new[] { new SpiralZoneRow(0, "P1", 0, 3000, 12, 100), new SpiralZoneRow(1, "P1", 3000, 18000, 12, 150) },
                               new[] { new RingZoneRow(0, "P1", 0, 18000, 16, 2000) }, toe: -20.5));
        }

        /// <summary>
        /// Builds a schedule through the core's public API with the preferences and the two piles of the tests, of the type
        /// <paramref name="mark"/>; the piles stand 3.6 m apart on a grid.
        /// </summary>
        /// <param name="lapPosition">Where the lap sits where the longitudinal bar size changes: the bars above run down, unless a test gives another.</param>
        private static PileSchedule Schedule(PileTypeRow type, string mark, LongitudinalZoneRow[] longitudinal, SpiralZoneRow[] spiral,
                                             RingZoneRow[] rings, double toe = -14.5,
                                             SizeChangeLapPosition lapPosition = SizeChangeLapPosition.UpperBarsRunDown)
        {
            var project = new PileProject(new PilePreferences(12000, 40, 60, 40, 100, sizeChangeLapPosition: lapPosition), new[] { type },
                                          longitudinal, spiral, rings,
                                          new[] { new PileRow(0, "A1", mark, 1000.0, 2000.0, -2.5, toe), new PileRow(1, "A2", mark, 1003.6, 2000.0, -2.5, toe) });
            return PileSchedule.Build(project);
        }

        /// <summary>The schedule's one type; the schedule holds no issue.</summary>
        private static PileTypeSchedule One(PileSchedule schedule)
        {
            Assert.Empty(schedule.Issues);
            return Assert.Single(schedule.Types);
        }

        // ---- The assertions ------------------------------------------------------------------------------------

        /// <summary>The scene's layers in order: each id, with its role and its hit priority.</summary>
        private static void AssertLayers(Scene scene, params (string Id, string Role, int Priority)[] expected)
        {
            Assert.Equal(expected.Select(layer => layer.Id), scene.Layers.Select(layer => layer.Id));
            Assert.Equal(expected.Select(layer => layer.Role), scene.Layers.Select(layer => layer.Role));
            Assert.Equal(expected.Select(layer => layer.Priority), scene.Layers.Select(layer => layer.HitPriority));
        }

        private static Layer Layer(Scene scene, string id) => scene.Layers.Single(layer => layer.Id == id);

        /// <summary>The size of the longitudinal bar a drawn bar stands for: that of its mark.</summary>
        private static double Size(PileTypeSchedule type, Polyline line)
        {
            return type.Bars.Single(bar => bar.Role == BarRole.Longitudinal && bar.Mark == line.Entity.Key).Bar;
        }

        /// <summary>The lines of a layer, in drawing order; the layer holds polylines alone.</summary>
        private static Polyline[] Lines(Scene scene, string id)
        {
            IReadOnlyList<Primitive> primitives = Layer(scene, id).Primitives;
            Assert.All(primitives, primitive => Assert.IsType<Polyline>(primitive));
            return primitives.Cast<Polyline>().ToArray();
        }

        /// <summary>The areas of a layer, in drawing order; the layer holds polygons alone.</summary>
        private static Polygon[] Boxes(Scene scene, string id)
        {
            IReadOnlyList<Primitive> primitives = Layer(scene, id).Primitives;
            Assert.All(primitives, primitive => Assert.IsType<Polygon>(primitive));
            return primitives.Cast<Polygon>().ToArray();
        }

        /// <summary>The lines of a layer as the bars they stand for, in order: each its role, mark and x, and the depths it runs from and to.</summary>
        private static void AssertBars(Scene scene, string id, params (string Role, string Mark, double X, double From, double To)[] expected)
        {
            Polyline[] bars = Lines(scene, id);
            Assert.Equal(expected.Length, bars.Length);
            for (int i = 0; i < expected.Length; i++)
                AssertBar(bars[i], expected[i].Role, expected[i].Mark, expected[i].X, expected[i].From, expected[i].To);
        }

        /// <summary>
        /// A box of half a width from a depth to another: its outer loop and no holes, its fill, a stroke (solid, in device
        /// pixels) or none, and what it stands for.
        /// </summary>
        private static void AssertBox(Polygon box, double halfWidth, double from, double to, string fillRole, (string Role, double Width)? stroke,
                                      string kind, string key)
        {
            AssertPoints(box.Outer, (-halfWidth, from), (halfWidth, from), (halfWidth, to), (-halfWidth, to));
            Assert.Empty(box.Holes);
            Assert.Equal(fillRole, box.FillRole);
            if (stroke == null) Assert.Null(box.Stroke);
            else AssertStroke(box.Stroke, stroke.Value.Role, stroke.Value.Width);
            Assert.Equal(new EntityRef(kind, key), box.Entity);
        }

        /// <summary>A bar at x from a depth to another: two points, not closed, the bar's stroke, and the mark it stands for.</summary>
        private static void AssertBar(Polyline line, string role, string mark, double x, double from, double to)
        {
            AssertPoints(line.Points, (x, from), (x, to));
            Assert.False(line.Closed);
            AssertStroke(line.Stroke, role, 1.6);
            Assert.Equal(new EntityRef("bar", mark), line.Entity);
        }

        /// <summary>A ring at a level, half as wide as it is cut: two points, not closed, the ring's stroke, and the mark it is counted in.</summary>
        private static void AssertRing(Polyline line, string mark, double at, double halfWidth)
        {
            AssertPoints(line.Points, (-halfWidth, at), (halfWidth, at));
            Assert.False(line.Closed);
            AssertStroke(line.Stroke, "drawing.ring", 1.6);
            Assert.Equal(new EntityRef("bar", mark), line.Entity);
        }

        /// <summary>A line's points, in metres to 6 places.</summary>
        private static void AssertPoints(IReadOnlyList<Point2> points, params (double X, double Y)[] expected)
        {
            Assert.Equal(expected.Length, points.Count);
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.Equal(expected[i].X, points[i].X, 6);
                Assert.Equal(expected[i].Y, points[i].Y, 6);
            }
        }

        /// <summary>A stroke as the R2 drawing page draws it: solid, a width in device pixels.</summary>
        private static void AssertStroke(StrokeStyle? stroke, string role, double width)
        {
            Assert.True(stroke.HasValue, "There is a stroke.");
            Assert.Equal((role, LineKind.Solid, width, SizeUnit.Device), (stroke.Value.Role, stroke.Value.Kind, stroke.Value.Width, stroke.Value.Unit));
        }

        /// <summary>Draws a type's elevation as its picture, 200 picture pixels to the metre, and holds it to the picture committed under a name.</summary>
        private static void AssertPicture(string name, PileTypeSchedule type, string caption)
        {
            string drawn = SvgPicture.Draw(ElevationScene.Draw(type, "v1"), 200, caption);
            new XmlDocument().LoadXml(drawn);   // well formed, so a browser draws it

            PictureCheck.WriteOrCompare(name, drawn);
        }
    }
}
