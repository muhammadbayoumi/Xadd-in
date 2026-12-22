using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using Xunit;

namespace RebarX.UI.Tests.Drawing
{
    /// <summary>
    /// Sheet 2's spiral and ring details (#1373, part b of #1314): spiral_detail() at s2:707-738 and ring_detail() at
    /// s2:741-776 of docs/rebarx/pages/2026-12-21-sheet-2-content/build.py (rev 7). The page measures on paper in
    /// millimetres; the scene stands them in metres at the sections' 1:10, so a millimetre of paper is 0.01 m. The schedule
    /// is <see cref="RebarXSheet2Tests"/>' P1(): every bar is the core's.
    /// </summary>
    public class DetailsSceneTests
    {
        private const double Tolerance = 1e-9;

        // A millimetre of paper, in metres at 1:10.
        private const double Mm = RebarXSheet2.SectionRatio / 1000;

        private static void Near(double expected, double actual) => Assert.InRange(actual, expected - Tolerance, expected + Tolerance);

        private static void At(double x, double y, Point2 actual)
        {
            Near(x, actual.X);
            Near(y, actual.Y);
        }

        private static DetailItem Spiral(PileTypeSchedule type, int zone)
            => new DetailItem(DetailKind.Spiral, type.SpiralZones[zone], type.SpiralZones[zone].From);

        private static DetailItem Ring(PileTypeSchedule type, double at)
            => new DetailItem(DetailKind.Ring, type.RingZones[0], at);

        private static Layer LayerOf(Scene scene, string id) => Assert.Single(scene.Layers, l => l.Id == id);

        [Fact]
        public void A_spiral_detail_is_its_zones_true_helix()
        {
            // P1's first spiral zone: A = 1050, B = 100, 12 mm bars. Its helix is w = 105 mm wide, and three turns of p = 10 mm
            // tall under its body's top, 9 mm under the detail's (s2:713).
            PileTypeSchedule type = RebarXSheet2Tests.P1();
            Scene scene = DetailsScene.Draw(type, new[] { Spiral(type, 0) }, "v1");
            // The bars' layer takes the spiral's role, which names its CAD layer (SheetCad.LayerName).
            Assert.Equal(PileRoles.Spiral, LayerOf(scene, "details").Role);
            Polyline[] halves = LayerOf(scene, "details").Primitives.Cast<Polyline>().ToArray();
            Assert.Equal(6, halves.Length);

            Polyline[] front = halves.Where(h => h.Stroke.Kind == LineKind.Solid).ToArray();
            Polyline[] back = halves.Where(h => h.Stroke.Kind == LineKind.Dashed).ToArray();
            Assert.Equal(3, front.Length);
            Assert.Equal(3, back.Length);
            Assert.All(front, h => Near(1.2, h.Stroke.Width));                  // the bar's 12 mm at 1:10
            Assert.All(back, h => Near(0.7 * 1.2, h.Stroke.Width));             // s2:406
            Assert.All(halves, h => Assert.Equal(SizeUnit.Paper, h.Stroke.Unit));
            Assert.All(halves, h => Assert.Equal(PileRoles.Spiral, h.Stroke.Role));
            Assert.All(halves, h => Assert.Equal(new EntityRef(PileEntities.Bar, "P1-05"), h.Entity));

            // The helix of Helix.Of(0, 105, -9, 10, 3) in mm, taken to metres.
            (IReadOnlyList<Point2[]> f, IReadOnlyList<Point2[]> b) = Helix.Of(0, 105, -9, 10, 3);
            for (int k = 0; k < 3; k++)
            {
                Assert.Equal(f[k].Select(p => new Point2(p.X * Mm, p.Y * Mm)), front[k].Points);
                Assert.Equal(b[k].Select(p => new Point2(p.X * Mm, p.Y * Mm)), back[k].Points);
            }
            Bounds helix = halves.Aggregate(Bounds.Empty, (all, h) => all.Union(h.Bounds));
            Near(0, helix.MinX);
            Near(105 * Mm, helix.MaxX);
            Near(-9 * Mm, helix.MaxY);
            Near(-(9 + 3 * 10) * Mm, helix.MinY);

            // s2:715: the two faint lines at its edges, 1 mm past its top and its foot.
            Polyline[] faint = LayerOf(scene, "details.dims").Primitives.OfType<Polyline>().ToArray();
            Assert.Equal(2, faint.Length);
            Assert.All(faint, l => Assert.Equal(new StrokeStyle(PileRoles.Annotation, LineKind.Dashed, 0.18, SizeUnit.Paper), l.Stroke));
            Assert.Equal(new[] { new Point2(0, -8 * Mm), new Point2(0, -40 * Mm) }, faint[0].Points);
            Assert.Equal(new[] { new Point2(105 * Mm, -8 * Mm), new Point2(105 * Mm, -40 * Mm) }, faint[1].Points);
        }

        [Fact]
        public void A_spiral_details_dimensions_measure_A_and_B()
        {
            PileTypeSchedule type = RebarXSheet2Tests.P1();
            Scene scene = DetailsScene.Draw(type, new[] { Spiral(type, 0) }, "v1");
            Dimension[] dims = LayerOf(scene, "details.dims").Primitives.OfType<Dimension>().ToArray();
            Assert.Equal(2, dims.Length);

            // s2:722-724: A across the foot, its line 7 mm under it: a negative offset, the left of a line drawn left to right
            // being up.
            Dimension a = dims[0];
            At(0, -39 * Mm, a.From);
            At(105 * Mm, -39 * Mm, a.To);
            Near(-7 * Mm, a.Offset);
            Assert.Equal("A = 1,050", a.Text);
            Assert.Equal(DimensionTextSide.Above, a.TextSide);

            // s2:725-729: B over two successive turns on the right edge, its line 2.5 mm right of it, its text on the far side.
            Dimension b = dims[1];
            At(105 * Mm, -14 * Mm, b.From);
            At(105 * Mm, -24 * Mm, b.To);
            Near(2.5 * Mm, b.Offset);
            Assert.Equal("B = 100", b.Text);
            Assert.Equal(DimensionTextSide.Below, b.TextSide);

            Assert.All(dims, d =>
            {
                Near(3.5, d.Size);
                Assert.Equal(SizeUnit.Paper, d.Unit);
                Assert.Equal(PileRoles.Annotation, d.Role);
                Assert.Equal(new EntityRef(PileEntities.Bar, "P1-05"), d.Entity);
            });
        }

        // #1556: the ring detail writes B, the lap the ring is bent with, then the lap Settings asks for, which B meets (the
        // owner's «LAP 770 mm (48Ø)» on #1556, 2026-12-23). Rounded as the code says, 48 H12s, 576, go up to 580, and 48 H16s,
        // 768, to 770; not rounded, B is the lap asked for.
        [Theory]
        [InlineData(12.0, true, 580.0, "LAP 580 mm (48\u00D8)")]
        [InlineData(16.0, true, 770.0, "LAP 770 mm (48\u00D8)")]
        [InlineData(12.0, false, 576.0, "LAP 576 mm (48\u00D8)")]
        [InlineData(16.0, false, 768.0, "LAP 768 mm (48\u00D8)")]
        public void A_ring_details_lap_writes_its_B_then_the_lap_settings_ask_for(double bar, bool roundAsCode, double b, string words)
        {
            var project = new PileProject(
                new PilePreferences(12000, 60, 60, 48, 100, roundAsCode: roundAsCode, cover: 75),
                new[] { new PileTypeRow(0, "P1", 1200, 75, 18000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, 20, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 18000, 12, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 18000, bar, 2000) },
                new[] { new PileRow(0, "P1-1", "P1", 1000, 2000, -2.5, -20.5) });
            PileTypeSchedule type = PileSchedule.Build(project).Types.Single();
            Assert.Equal(48, type.RingLapInBars);
            Assert.Equal(b, type.Bars.Single(r => r.Role == BarRole.Ring).B);

            Scene scene = DetailsScene.Draw(type, new[] { Ring(type, 9000) }, "v1");
            Assert.Equal(words, Assert.Single(LayerOf(scene, "details.dims").Primitives.OfType<ArcDimension>()).Text);
        }

        [Fact]
        public void A_ring_details_lap_is_an_arc_dimension_outside_the_arc()
        {
            // P1's ring, 09: A = 976, B = 1200, 20 mm bars. r = 48.8 mm, its centre at (r, -(9 + r)) mm.
            PileTypeSchedule type = RebarXSheet2Tests.P1();
            Scene scene = DetailsScene.Draw(type, new[] { Ring(type, 9000) }, "v1");
            Assert.Equal(PileRoles.Ring, LayerOf(scene, "details").Role);
            var centre = new Point2(48.8 * Mm, -57.8 * Mm);
            double frac = 1200 / (Math.PI * (976 - 20));

            Arc[] arcs = LayerOf(scene, "details").Primitives.Cast<Arc>().ToArray();
            Assert.Equal(2, arcs.Length);
            At(centre.X, centre.Y, arcs[0].Centre);                              // the ring, a full circle
            Near(48.8 * Mm, arcs[0].Radius);
            Near(2 * Math.PI, arcs[0].SweepAngle);
            Near(47.8 * Mm, arcs[1].Radius);                                     // the lap, 1 mm inside it
            Near(-Math.PI * frac, arcs[1].StartAngle);
            Near(2 * Math.PI * frac, arcs[1].SweepAngle);
            Assert.All(arcs, arc => Assert.Equal(new StrokeStyle(PileRoles.Ring, LineKind.Solid, 0.6, SizeUnit.Paper), arc.Stroke));

            ArcDimension lap = Assert.Single(LayerOf(scene, "details.dims").Primitives.OfType<ArcDimension>());
            At(centre.X, centre.Y, lap.Centre);
            Near(48.8 * Mm, lap.Radius);
            Near(-Math.PI * frac, lap.StartAngle);
            Near(2 * Math.PI * frac, lap.SweepAngle);
            Near(9 * Mm, lap.Offset);
            Assert.Equal("LAP 1200 mm (60\u00D8)", lap.Text);
            Near(3.5, lap.Size);
            Assert.Equal(SizeUnit.Paper, lap.Unit);
            Assert.Equal(PileRoles.Annotation, lap.Role);
            Assert.Equal(new EntityRef(PileEntities.Bar, "P1-09"), lap.Entity);

            // Its text outside the dimension arc (the owner's QB1 on #1338): further from the centre than the arc's radius.
            ViewTransform view = PaperTransform.AtRatio(new Bounds(0, 0, 200, 200), 10, 1, centre).View;
            Label text = Assert.Single(lap.Parts(view).OfType<Label>());
            Point2 anchor = text.Anchor;
            double out_ = Math.Sqrt((anchor.X - centre.X) * (anchor.X - centre.X) + (anchor.Y - centre.Y) * (anchor.Y - centre.Y));
            Assert.True(out_ > (48.8 + 9) * Mm, out_ + " m from the centre");

            // s2:769-770: A across the ring's diameter, on it.
            Dimension a = Assert.Single(LayerOf(scene, "details.dims").Primitives.OfType<Dimension>());
            At(0, centre.Y, a.From);
            At(97.6 * Mm, centre.Y, a.To);
            Near(0, a.Offset);
            Assert.Equal("A = 976", a.Text);
        }

        [Fact]
        public void Every_detail_label_is_decision_4s_form()
        {
            PileTypeSchedule type = RebarXSheet2Tests.P1();
            Label[] spiral = LayerOf(DetailsScene.Draw(type, new[] { Spiral(type, 0) }, "v1"), "details.texts").Primitives.Cast<Label>().ToArray();
            Assert.Equal(new[] { "SPIRAL 05, 06   1:10", "05 \u00B7 9 H12 \u00B7 L = 12,000", "06 \u00B7 1 H12 \u00B7 L = 1,249" },
                         spiral.Select(l => l.Text));
            // s2:730-732: the first label 9.5 mm under A's line, the next 5.2 mm under it, each at x = 0.
            At(0, -4.5 * Mm, spiral[0].Anchor);
            At(0, -(39 + 7 + 9.5) * Mm, spiral[1].Anchor);
            At(0, -(39 + 7 + 9.5 + 5.2) * Mm, spiral[2].Anchor);
            Assert.Equal(new EntityRef(PileEntities.Bar, "P1-06"), spiral[2].Entity);

            Label[] ring = LayerOf(DetailsScene.Draw(type, new[] { Ring(type, 9000) }, "v1"), "details.texts").Primitives.Cast<Label>().ToArray();
            Assert.Equal(new[] { "RING 09   1:10", "09 \u00B7 10 H20 @2000 \u00B7 L = 4,204" }, ring.Select(l => l.Text));
            At(0, -(9 + 97.6 + 6.5) * Mm, ring[1].Anchor);                    // s2:771: 6.5 mm under the ring's foot

            Assert.All(spiral.Concat(ring), l =>
            {
                Assert.Equal(LabelAlignment.BottomLeft, l.Alignment);
                Assert.Equal(SizeUnit.Paper, l.Unit);
            });
            Near(5, spiral[0].Size);
            Near(3.5, spiral[1].Size);
        }

        [Fact]
        public void A_zone_with_no_bar_is_refused()
        {
            PileTypeSchedule type = RebarXSheet2Tests.P1();
            var spiral = new DetailItem(DetailKind.Spiral, new SpiralZoneRow(9, "P1", 0, 1234, 12, 100), 0);
            var e = Assert.Throws<InvalidOperationException>(() => DetailsScene.Draw(type, new[] { spiral }, "v1"));
            Assert.Contains("0 to 1234 mm", e.Message);
            Assert.Throws<InvalidOperationException>(() => DetailsScene.Height(type, new[] { spiral }));

            var ring = new DetailItem(DetailKind.Ring, new RingZoneRow(9, "P1", 0, 18000, 16, 2000), 9000);
            var r = Assert.Throws<InvalidOperationException>(() => DetailsScene.Draw(type, new[] { ring }, "v1"));
            Assert.Contains("16 mm ring bar", r.Message);
        }

        // The scene's height on paper, mm: from its top, y = 0, to the lowest of what Holding measures (every primitive but the
        // texts) and the texts' anchors.
        private static double Drawn(Scene scene)
        {
            Bounds all = scene.Layers.SelectMany(l => l.Primitives).Aggregate(Bounds.Empty, (b, p) => b.Union(p.Bounds));
            return -all.MinY / Mm;
        }

        [Fact]
        public void Height_is_the_drawn_scenes_height_on_paper()
        {
            // The answer 2 on #1373: Height gives the details' total height from the formulas Draw uses (s2:738, s2:776). Holding
            // measures the drawing without its texts; the texts' anchors lie inside it too, and Height ends where s2 ends each
            // detail: 3.2 mm under the spiral's last label's line (5.2 - 2, s2:732, s2:738), 1.5 mm under the ring's (s2:776).
            PileTypeSchedule type = RebarXSheet2Tests.P1();
            IReadOnlyList<SectionCut> cuts = PileSections.CutsOf(type);

            // P1's details, one a cut.
            IReadOnlyList<IReadOnlyList<DetailItem>> details = RebarXSheet2.Assign(cuts);
            Near(9 + 30 + 7 + 9.5 + 2 * 5.2 - 2, DetailsScene.Height(type, details[0]));
            Near(Drawn(DetailsScene.Draw(type, details[0], "v1")) + 3.2, DetailsScene.Height(type, details[0]));
            Near(Drawn(DetailsScene.Draw(type, details[2], "v1")) + 1.5, DetailsScene.Height(type, details[2]));

            // A cut holding both a spiral and a ring: the two and the 6 mm between them.
            var both = new[] { Spiral(type, 0), Ring(type, 9000) };
            double spiral = DetailsScene.Height(type, new[] { both[0] }), ring = DetailsScene.Height(type, new[] { both[1] });
            Near(spiral + 6 + ring, DetailsScene.Height(type, both));
            Scene scene = DetailsScene.Draw(type, both, "v1");
            Near(Drawn(scene) + 1.5, DetailsScene.Height(type, both));
            // The ring stands under the spiral, its title 4.5 mm under its top.
            Label ringTitle = LayerOf(scene, "details.texts").Primitives.Cast<Label>().Single(l => l.Text.StartsWith("RING", StringComparison.Ordinal));
            At(0, -(spiral + 6 + 4.5) * Mm, ringTitle.Anchor);

            // In a box Height tall, its top at the scene's top, Holding takes it.
            var box = new Bounds(0, 0, 200, DetailsScene.Height(type, both));
            RebarXSheet2.Holding(new Viewport("details-A", scene,
                PaperTransform.AtRatio(box, 10, 1, new Point2(100 * Mm, -box.Height / 2 * Mm))));
        }

        [Fact]
        public void A_ring_zone_draws_the_ring_of_the_mark_at_its_cut()
        {
            // The owner's answer 3 on #1373: the main bars change size within one ring zone, so the zone holds two 20 mm ring
            // marks, each its own A; the ring drawn is the one whose stretch holds the cut's level.
            PileTypeSchedule type = RebarXSheet2Tests.Type(1200, 18000,
                new[] { new LongitudinalZoneRow(0, "P1", 0, 10000, 20, 32), new LongitudinalZoneRow(1, "P1", 10000, 18000, 10, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 18000, 12, 100) });
            ScheduleBar[] rings = type.Bars.Where(b => b.Role == BarRole.Ring).ToArray();
            Assert.Equal(2, rings.Length);
            Assert.NotEqual(rings[0].A, rings[1].A);

            foreach (double at in new[] { 5000.0, 15000.0 })
            {
                ScheduleBar held = rings.Single(b => b.From <= at && at <= b.To);
                Scene scene = DetailsScene.Draw(type, new[] { Ring(type, at) }, "v1");
                Arc ring = LayerOf(scene, "details").Primitives.Cast<Arc>().First();
                Assert.Equal(new EntityRef(PileEntities.Bar, held.Mark), ring.Entity);
                Near(held.A.Value / 20 * Mm, ring.Radius);
            }
        }
    }
}
