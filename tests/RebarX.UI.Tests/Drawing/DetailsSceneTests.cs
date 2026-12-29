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

        // The sections' scale, 1:10, the details' with them; and a millimetre of paper, in metres at it.
        private const double Ratio = RebarXSheet2.SectionRatio, Mm = Ratio / 1000;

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

        /// <summary>All three cages contribute to one line for each mark.</summary>
        [Fact]
        public void Shared_spiral_over_three_cages()
        {
            var type = PileSchedule.Build(new PileProject(
                new PilePreferences(12000, 60, 48, 48, 100, projection: 40, bottomCover: 75),
                new[] { new PileTypeRow(0, "P1", 1200, 100, 27000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 27000, 12, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 27000, 12, 150) },
                new RingZoneRow[0], new PileRow[0])).Types.Single();
            var cuts = type.Placements.Where(p => p.Role == BarRole.Spiral).ToList();
            Assert.Equal(3, cuts.Select(p => p.From).Distinct().Count());
            var labels = LayerOf(DetailsScene.Draw(type, new[] { Spiral(type, 0) }, Ratio, "v1"), "details.texts")
                .Primitives.Cast<Label>().Select(l => l.Text).ToArray();
            Assert.Equal("SPIRAL 03\u201306   1:10", labels[0]);
            Assert.Equal(4, labels.Count(l => l.Contains("L =")));
            Assert.Contains("(03) \u00B7 " + cuts.Where(p => p.Bar.Length == 12000).Sum(p => p.PerPile)
                            + " H12 \u00B7 L = 12000", labels);
        }

        [Fact]
        public void A_spiral_detail_is_its_zones_true_helix()
        {
            // P1's first spiral zone: A = 1050, B = 100, 12 mm bars. Its helix is w = 105 mm wide, and three turns of p = 10 mm
            // tall under its body's top, 9 mm under the detail's (s2:713) and 5.5 under the splice's row (#1777).
            PileTypeSchedule type = RebarXSheet2Tests.P1();
            Scene scene = DetailsScene.Draw(type, new[] { Spiral(type, 0) }, Ratio, "v1");
            // The bars' layer takes the spiral's role, which names its CAD layer (SheetCad.LayerName).
            Assert.Equal(PileRoles.Spiral, LayerOf(scene, "details").Role);
            Polyline[] halves = LayerOf(scene, "details").Primitives.Cast<Polyline>().ToArray();
            Assert.Equal(7, halves.Length);         // the last is the splice's second piece
            halves = halves.Take(6).ToArray();

            Polyline[] front = halves.Where(h => h.Stroke.Kind == LineKind.Solid).ToArray();
            Polyline[] back = halves.Where(h => h.Stroke.Kind == LineKind.Dashed).ToArray();
            Assert.Equal(3, front.Length);
            Assert.Equal(3, back.Length);
            Assert.All(front, h => Near(1.2, h.Stroke.Width));                  // the bar's 12 mm at 1:10
            Assert.All(back, h => Near(0.7 * 1.2, h.Stroke.Width));             // s2:406
            Assert.All(halves, h => Assert.Equal(SizeUnit.Paper, h.Stroke.Unit));
            Assert.All(halves, h => Assert.Equal(PileRoles.Spiral, h.Stroke.Role));
            Assert.All(halves, h => Assert.Equal(new EntityRef(PileEntities.Bar, "P1-04"), h.Entity));

            // The helix of Helix.Of(0.6, 105.6, -14.5, 10, 3) in mm, taken to metres.
            (IReadOnlyList<Point2[]> f, IReadOnlyList<Point2[]> b) = Helix.Of(0.6, 105.6, -14.5, 10, 3);
            for (int k = 0; k < 3; k++)
            {
                Assert.Equal(f[k].Select(p => new Point2(p.X * Mm, p.Y * Mm)), front[k].Points);
                Assert.Equal(b[k].Select(p => new Point2(p.X * Mm, p.Y * Mm)), back[k].Points);
            }
            Bounds helix = halves.Aggregate(Bounds.Empty, (all, h) => all.Union(h.Bounds));
            Near(0.6 * Mm, helix.MinX);
            Near(105.6 * Mm, helix.MaxX);
            Near(-14.5 * Mm, helix.MaxY);
            Near(-(14.5 + 3 * 10) * Mm, helix.MinY);

            // s2:715: the two faint lines at its edges, 1 mm past its top and its foot.
            Polyline[] faint = LayerOf(scene, "details.dims").Primitives.OfType<Polyline>().Where(l => l.Stroke.Kind == LineKind.Dashed).ToArray();
            Assert.Equal(2, faint.Length);
            Assert.All(faint, l => Assert.Equal(new StrokeStyle(PileRoles.Annotation, LineKind.Dashed, 0.18, SizeUnit.Paper), l.Stroke));
            Assert.Equal(new[] { new Point2(0.6 * Mm, -13.5 * Mm), new Point2(0.6 * Mm, -45.5 * Mm) }, faint[0].Points);
            Assert.Equal(new[] { new Point2(105.6 * Mm, -13.5 * Mm), new Point2(105.6 * Mm, -45.5 * Mm) }, faint[1].Points);
        }

        [Fact]
        public void A_spiral_details_dimensions_measure_A_and_B()
        {
            PileTypeSchedule type = RebarXSheet2Tests.P1();
            Scene scene = DetailsScene.Draw(type, new[] { Spiral(type, 0) }, Ratio, "v1");
            Dimension[] dims = LayerOf(scene, "details.dims").Primitives.OfType<Dimension>().ToArray();
            Assert.Equal(2, dims.Length);

            // s2:722-724: A across the foot, its line 7 mm under it: a negative offset, the left of a line drawn left to right
            // being up.
            Dimension a = dims[0];
            At(0.6 * Mm, -44.5 * Mm, a.From);
            At(105.6 * Mm, -44.5 * Mm, a.To);
            Near(-7 * Mm, a.Offset);
            Assert.Equal("A = 1050", a.Text);
            Assert.Equal(DimensionTextSide.Above, a.TextSide);

            // s2:725-729: B over two successive turns on the right edge, its line 2.5 mm right of it, its text on the far side.
            Dimension b = dims[1];
            At(105.6 * Mm, -19.5 * Mm, b.From);
            At(105.6 * Mm, -29.5 * Mm, b.To);
            Near(2.5 * Mm, b.Offset);
            Assert.Equal("B = 100", b.Text);
            Assert.Equal(DimensionTextSide.Below, b.TextSide);

            Assert.All(dims, d =>
            {
                Near(3.5, d.Size);
                Assert.Equal(SizeUnit.Paper, d.Unit);
                Assert.Equal(PileRoles.Annotation, d.Role);
                Assert.Equal(new EntityRef(PileEntities.Bar, "P1-04"), d.Entity);
            });
        }

        [Theory]
        [InlineData(700.0)]
        [InlineData(800.0)]
        [InlineData(900.0)]
        public void A_long_laps_dimension_clears_the_title_and_the_label(double diameter)
        {
            PileTypeSchedule type = RebarXSheet2Tests.Type(diameter, 9000, new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 12, 25) }, new[] { new SpiralZoneRow(0, "P1", 0, 9000, 12, 150) });
            double mm = 10 / 1000.0;
            Scene scene = DetailsScene.Draw(type, new[] { Ring(type, 5000) }, 10, "v1");
            Label[] texts = LayerOf(scene, "details.texts").Primitives.Cast<Label>().ToArray();
            ArcDimension lap = LayerOf(scene, "details.dims").Primitives.OfType<ArcDimension>().Single();
            Arc[] arcs = LayerOf(scene, "details").Primitives.OfType<Arc>().ToArray();
            double half = Math.Abs(lap.SweepAngle) / 2, r = lap.Radius + lap.Offset, reach = half >= Math.PI / 2 ? r : r * Math.Sin(half);
            Assert.True(lap.Centre.Y + reach < texts[0].Anchor.Y, "share " + half / Math.PI + ": the lap's arc passes the title's foot by " + (lap.Centre.Y + reach - texts[0].Anchor.Y) / mm + " mm");
            Assert.True(lap.Centre.Y - reach > texts[1].Anchor.Y + 4.76 * mm, "the lap's arc enters the label by " + (texts[1].Anchor.Y / mm + 4.76 - (lap.Centre.Y - reach) / mm) + " mm");
        }

        // #1556: the ring detail writes B, the lap the ring is bent with, then the lap Settings asks for, which B meets (the
        // owner's «LAP 770 mm (48Ø)» on #1556, 2026-12-23). Rounded as the code says, 48 H12s, 576, go up to 580, and 48 H16s,
        // 768, to 770; not rounded, B is the lap asked for.
        [Theory]
        [InlineData(12.0, true, 580.0, "LAP 580 mm (48d)")]
        [InlineData(16.0, true, 770.0, "LAP 770 mm (48d)")]
        [InlineData(12.0, false, 576.0, "LAP 576 mm (48d)")]
        [InlineData(16.0, false, 768.0, "LAP 768 mm (48d)")]
        public void A_ring_details_lap_writes_its_B_then_the_lap_settings_ask_for(double bar, bool roundAsCode, double b, string words)
        {
            var project = new PileProject(
                new PilePreferences(12000, 60, 60, 48, 100, roundAsCode: roundAsCode, cover: 75, maxLiftedCageLength: Example.AnyCage),
                new[] { new PileTypeRow(0, "P1", 1200, 75, 18000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, 20, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 18000, 12, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 18000, bar, 2000) },
                new[] { new PileRow(0, "P1-1", "P1", 1000, 2000, -2.5, -20.575) });
            PileTypeSchedule type = PileSchedule.Build(project).Types.Single();
            Assert.Equal(48, type.RingLapInBars);
            Assert.Equal(b, type.Bars.Single(r => r.Role == BarRole.Ring).B);

            Scene scene = DetailsScene.Draw(type, new[] { Ring(type, 9000) }, Ratio, "v1");
            Assert.Equal(words, Assert.Single(LayerOf(scene, "details.dims").Primitives.OfType<ArcDimension>()).Text);
        }

        [Fact]
        public void A_ring_details_lap_is_an_arc_dimension_outside_the_arc()
        {
            // P1's ring, 08: A = 976, B = 1200, 20 mm bars. r = 48.8 mm. Its lap takes 0.3996 of the ring, 71.92 degrees either
            // side of its axis, so the lap's dimension ends (48.8 + 9 + 1.6) sin 71.92 = 56.467 mm over the centre, 7.667 over
            // the ring. The ring starts 1 mm under that, 4.5 + 7.667 + 1 = 13.167 mm down (#1745).
            PileTypeSchedule type = RebarXSheet2Tests.P1();
            Scene scene = DetailsScene.Draw(type, new[] { Ring(type, 9000) }, Ratio, "v1");
            Assert.Equal(PileRoles.Ring, LayerOf(scene, "details").Role);
            double frac = 1200 / (Math.PI * (976 - 20)), past = 59.4 * Math.Sin(Math.PI * frac) - 48.8;
            Assert.Equal(7.667, past, 3);
            var centre = new Point2(48.8 * Mm, -(4.5 + past + 1 + 48.8) * Mm);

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
            Assert.Equal("LAP 1200 mm (60d)", lap.Text);
            Near(3.5, lap.Size);
            Assert.Equal(SizeUnit.Paper, lap.Unit);
            Assert.Equal(PileRoles.Annotation, lap.Role);
            Assert.Equal(new EntityRef(PileEntities.Bar, "P1-08"), lap.Entity);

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

        /// <summary>A pile of two cages has three spiral marks (#1222): the title names them as a range, and a label each stays below.</summary>
        [Fact]
        public void The_spiral_details_title_stays_short_in_a_pile_of_two_cages()
        {
            var project = new PileProject(
                new PilePreferences(12000, 60, 48, 48, 100, projection: 40, bottomCover: 75), new[] { new PileTypeRow(0, "P1", 600, 75, 18000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, 8, 20) }, new[] { new SpiralZoneRow(0, "P1", 0, 18000, 12, 150) },
                new RingZoneRow[0], new PileRow[0]);
            PileTypeSchedule type = PileSchedule.Build(project).Types[0];
            foreach (double ratio in new[] { Ratio, 20.0 })
            {
                string[] texts = LayerOf(DetailsScene.Draw(type, new[] { Spiral(type, 0) }, ratio, "v1"), "details.texts").Primitives.Cast<Label>()
                                     .Select(l => l.Text).ToArray();
                Assert.Equal($"SPIRAL 03\u201305   1:{ratio}", texts[0]);
                string[] notes = texts.Skip(5).ToArray();
                Assert.Equal("(03, 04) \u00B7 +1.5 TURNS AT TOP (03, 05) \u00B7 +1.5 TURNS AT TOE", string.Join(" ", notes));
                Assert.All(notes, line => Assert.True(DetailParts.Width(line) <= SectionUnits.DetailsWidth(type, ratio), line));
                if (ratio == 20) Assert.Contains("AT TOP", notes);
            }
            // A box narrower than the marks with their count, as a small pile's with many cages: the marks take a line of their own.
            BarPlacement[] bars = type.Zones.First(z => z.Table == PileTables.Spiral).Placements.ToArray();
            string[] narrow = SpiralWinding.DetailLines(type, bars, 25);
            Assert.All(narrow, line => Assert.True(DetailParts.Width(line) <= 25, line));
            Assert.Equal("(03, 04) \u00B7 +1.5 TURNS AT TOP (03, 05) \u00B7 +1.5 TURNS AT TOE", string.Join(" ", narrow));
        }

        [Fact]
        public void Every_detail_label_is_decision_4s_form()
        {
            PileTypeSchedule type = RebarXSheet2Tests.P1();
            Label[] spiral = LayerOf(DetailsScene.Draw(type, new[] { Spiral(type, 0) }, Ratio, "v1"), "details.texts").Primitives.Cast<Label>().ToArray();
            Assert.Equal(new[] { "SPIRAL 04, 05   1:10", "LAP", "(04) \u00B7 8 H12 \u00B7 L = 12000", "(05) \u00B7 1 H12 \u00B7 L = 10083", "+1.5 TURNS AT TOP" },
                         spiral.Select(l => l.Text.StartsWith("LAP ", StringComparison.Ordinal) ? "LAP" : l.Text));
            spiral = spiral.Where(l => !l.Text.StartsWith("LAP ", StringComparison.Ordinal)).ToArray();         // its own test: ASplice
            // s2:730-732: the first label 9.5 mm under A's line, the next 5.2 mm under it, each at x = 0.
            At(0, -4.5 * Mm, spiral[0].Anchor);
            At(0, -(44.5 + 7 + 9.5) * Mm, spiral[1].Anchor);
            At(0, -(44.5 + 7 + 9.5 + 5.2) * Mm, spiral[2].Anchor);
            At(0, -(44.5 + 7 + 9.5 + 2 * 5.2) * Mm, spiral[3].Anchor);
            Assert.Equal(new EntityRef(PileEntities.Bar, "P1-05"), spiral[2].Entity);

            Label[] ring = LayerOf(DetailsScene.Draw(type, new[] { Ring(type, 9000) }, Ratio, "v1"), "details.texts").Primitives.Cast<Label>().ToArray();
            Assert.Equal(new[] { "RING 08   1:10", "(08) \u00B7 10 H20 \u00B7 L = 4204" }, ring.Select(l => l.Text));
            // The ring's own: 13.167 mm down, and its label's foot as far under it as the lap's dimension, 1 mm and 4.8 mm of
            // capitals (#1745); s2:771's 6.5 mm where the lap stays beside the ring.
            Assert.Equal(-(13.1669 + 97.6 + 13.4669), ring[1].Anchor.Y / Mm, 3);

            Assert.All(spiral.Concat(ring), l =>
            {
                Assert.Equal(LabelAlignment.BottomLeft, l.Alignment);
                Assert.Equal(SizeUnit.Paper, l.Unit);
            });
            Near(5, spiral[0].Size);
            Near(3.5, spiral[1].Size);
        }

        [Fact]
        public void The_laps_dimension_crosses_neither_the_rings_title_nor_its_label()
        {
            // #1745: a small ring's lap goes nearly half round it, and its dimension ran through both. P1's at both scales.
            PileTypeSchedule type = RebarXSheet2Tests.P1();
            foreach (double ratio in new[] { 10.0, 20.0 })
            {
                double mm = ratio / 1000;
                Scene scene = DetailsScene.Draw(type, new[] { Ring(type, 9000) }, ratio, "v1");
                Label[] texts = LayerOf(scene, "details.texts").Primitives.Cast<Label>().ToArray();
                ArcDimension lap = LayerOf(scene, "details.dims").Primitives.OfType<ArcDimension>().Single();
                Point2[] ends = lap.Parts(PaperTransform.AtRatio(new Bounds(0, 0, 400, 400), ratio, 1, new Point2(0, 0)).View)
                                   .OfType<Polyline>().SelectMany(line => line.Points).ToArray();
                Assert.True(ends.Max(p => p.Y) < texts[0].Anchor.Y, "the lap reaches the title");
                Assert.True(ends.Min(p => p.Y) > texts[1].Anchor.Y + (3.5 + 0.251 * 5) * mm, "the lap reaches the label");
            }
        }

        [Fact]
        public void A_zone_with_no_bar_is_refused()
        {
            PileTypeSchedule type = RebarXSheet2Tests.P1();
            var spiral = new DetailItem(DetailKind.Spiral, new SpiralZoneRow(9, "P1", 0, 1234, 12, 100), 0);
            var e = Assert.Throws<InvalidOperationException>(() => DetailsScene.Draw(type, new[] { spiral }, Ratio, "v1"));
            Assert.Contains("0 to 1234 mm", e.Message);
            Assert.Throws<InvalidOperationException>(() => DetailsScene.Height(type, new[] { spiral }, Ratio));

            var ring = new DetailItem(DetailKind.Ring, new RingZoneRow(9, "P1", 0, 18000, 16, 2000), 9000);
            var r = Assert.Throws<InvalidOperationException>(() => DetailsScene.Draw(type, new[] { ring }, Ratio, "v1"));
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
            Near(9 + 5.5 + 30 + 7 + 9.5 + 3 * 5.2 - 2, DetailsScene.Height(type, details[0], Ratio));
            Near(Drawn(DetailsScene.Draw(type, details[0], Ratio, "v1")) + 3.2, DetailsScene.Height(type, details[0], Ratio));
            Near(Drawn(DetailsScene.Draw(type, details[2], Ratio, "v1")) + 1.5, DetailsScene.Height(type, details[2], Ratio));

            // A cut holding both a spiral and a ring: the two and the 6 mm between them.
            var both = new[] { Spiral(type, 0), Ring(type, 9000) };
            double spiral = DetailsScene.Height(type, new[] { both[0] }, Ratio), ring = DetailsScene.Height(type, new[] { both[1] }, Ratio);
            Near(spiral + 6 + ring, DetailsScene.Height(type, both, Ratio));
            Scene scene = DetailsScene.Draw(type, both, Ratio, "v1");
            Near(Drawn(scene) + 1.5, DetailsScene.Height(type, both, Ratio));
            // The ring stands under the spiral, its title 4.5 mm under its top.
            Label ringTitle = LayerOf(scene, "details.texts").Primitives.Cast<Label>().Single(l => l.Text.StartsWith("RING", StringComparison.Ordinal));
            At(0, -(spiral + 6 + 4.5) * Mm, ringTitle.Anchor);

            // In a box Height tall, its top at the scene's top, Holding takes it.
            var box = new Bounds(0, 0, 200, DetailsScene.Height(type, both, Ratio));
            RebarXSheet2.Holding(new Viewport("details-A", scene,
                PaperTransform.AtRatio(box, 10, 1, new Point2(100 * Mm, -box.Height / 2 * Mm))));
        }

        [Fact]
        public void At_1_to_20_the_bars_are_drawn_at_1_to_20_and_the_texts_keep_their_paper_sizes()
        {
            // #1521: the details take the scale of the sections they stand beside (the owner, «التفاصيل يجب ان تكون بنفس
            // scale»). At 1:20, P1's first spiral zone (A = 1050, B = 100) is a helix 52.5 mm wide, its turns 5 mm apart and
            // its 12 mm bar 0.6 mm wide. What is not to scale keeps its paper millimetres: the title 4.5 mm under the top, the
            // body 9 mm and the splice's row 5.5, A's line 7 mm under the foot, the labels 9.5 and 5.2 mm apart, and every text's size. So no label
            // overlaps another, as they did where the page placed the 1:10 drawing at 1:20. The title prints 1:20.
            const double Coarser = RebarXSheet2.CoarserSectionRatio, Mm20 = Coarser / 1000;
            PileTypeSchedule type = RebarXSheet2Tests.P1();
            Scene spiral = DetailsScene.Draw(type, new[] { Spiral(type, 0) }, Coarser, "v1");
            Polyline[] halves = LayerOf(spiral, "details").Primitives.Cast<Polyline>().Take(6).ToArray();
            Polyline[] front = halves.Where(h => h.Stroke.Kind == LineKind.Solid).ToArray();
            Polyline[] back = halves.Where(h => h.Stroke.Kind == LineKind.Dashed).ToArray();
            Assert.All(front, h => Near(0.6, h.Stroke.Width));
            Assert.All(back, h => Near(0.7 * 0.6, h.Stroke.Width));
            (IReadOnlyList<Point2[]> f, IReadOnlyList<Point2[]> b) = Helix.Of(0.3, 52.8, -14.5, 5, 3);
            for (int k = 0; k < 3; k++)
            {
                Assert.Equal(f[k].Select(p => new Point2(p.X * Mm20, p.Y * Mm20)), front[k].Points);
                Assert.Equal(b[k].Select(p => new Point2(p.X * Mm20, p.Y * Mm20)), back[k].Points);
            }

            Dimension[] dims = LayerOf(spiral, "details.dims").Primitives.OfType<Dimension>().ToArray();
            At(0.3 * Mm20, -29.5 * Mm20, dims[0].From);
            At(52.8 * Mm20, -29.5 * Mm20, dims[0].To);
            Near(-7 * Mm20, dims[0].Offset);
            Assert.Equal("A = 1050", dims[0].Text);
            At(52.8 * Mm20, -17 * Mm20, dims[1].From);
            At(52.8 * Mm20, -22 * Mm20, dims[1].To);
            Near(2.5 * Mm20, dims[1].Offset);
            Assert.All(dims, d => Near(3.5, d.Size));

            Label[] texts = LayerOf(spiral, "details.texts").Primitives.Cast<Label>().ToArray();
            Assert.Equal(new[] { "SPIRAL 04, 05   1:20", "LAP 720 mm (60d)", "(04) \u00B7 8 H12 \u00B7 L = 12000", "(05) \u00B7 1 H12 \u00B7 L = 10083", "+1.5 TURNS AT TOP" },
                         texts.Select(l => l.Text));
            At(0, -4.5 * Mm20, texts[0].Anchor);
            At(0, -(29.5 + 7 + 9.5) * Mm20, texts[2].Anchor);
            At(0, -(29.5 + 7 + 9.5 + 5.2) * Mm20, texts[3].Anchor);
            Near(5, texts[0].Size);
            Assert.All(texts.Skip(1), l => Near(3.5, l.Size));
            Near(9 + 5.5 + 15 + 7 + 9.5 + 3 * 5.2 - 2, DetailsScene.Height(type, new[] { Spiral(type, 0) }, Coarser));

            // The ring, 09 (A = 976): r = 24.4 mm, the lap 1 mm inside it and its text 9 mm outside, the label as far under
            // its foot as the lap's dimension needs: (24.4 + 10.6) sin 71.92 - 24.4 = 8.872 mm (#1745). Its weight is a line weight, the same at any scale.
            Scene ring = DetailsScene.Draw(type, new[] { Ring(type, 9000) }, Coarser, "v1");
            double past = 35 * Math.Sin(1200 / 956.0) - 24.4;
            Assert.Equal(8.872, past, 3);
            var centre = new Point2(24.4 * Mm20, -(5.5 + past + 24.4) * Mm20);
            Arc[] arcs = LayerOf(ring, "details").Primitives.Cast<Arc>().ToArray();
            At(centre.X, centre.Y, arcs[0].Centre);
            Near(24.4 * Mm20, arcs[0].Radius);
            Near(23.4 * Mm20, arcs[1].Radius);
            Assert.All(arcs, arc => Near(0.6, arc.Stroke.Width));
            Near(9 * Mm20, Assert.Single(LayerOf(ring, "details.dims").Primitives.OfType<ArcDimension>()).Offset);
            Label[] ringTexts = LayerOf(ring, "details.texts").Primitives.Cast<Label>().ToArray();
            Assert.Equal("RING 08   1:20", ringTexts[0].Text);
            At(0, -(5.5 + past + 48.8 + past + 5.8) * Mm20, ringTexts[1].Anchor);
            Near(5.5 + past + 48.8 + past + 5.8 + 1.5, DetailsScene.Height(type, new[] { Ring(type, 9000) }, Coarser));
        }

        [Theory]
        [InlineData(0.0)]
        [InlineData(-10.0)]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        public void A_scale_that_is_no_scale_is_refused(double ratio)
        {
            PileTypeSchedule type = RebarXSheet2Tests.P1();
            Assert.Throws<ArgumentOutOfRangeException>(() => DetailsScene.Draw(type, new[] { Spiral(type, 0) }, ratio, "v1"));
            Assert.Throws<ArgumentOutOfRangeException>(() => DetailsScene.Height(type, new[] { Spiral(type, 0) }, ratio));
        }

        // Two runs of main bars, so two 20 mm ring marks of two sizes under one ring zone.
        private static PileTypeSchedule TwoSizes()
            => RebarXSheet2Tests.Type(1200, 18000,
                new[] { new LongitudinalZoneRow(0, "P1", 0, 10000, 20, 32), new LongitudinalZoneRow(1, "P1", 10000, 18000, 10, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 18000, 12, 100) });

        // One run of main bars under two zones of 20 mm rings, so two ring marks of one size, each zone in a cut of its own.
        private static PileTypeSchedule TwoAlike()
            => RebarXSheet2Tests.Type(1200, 18000, new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, 20, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 3000, 12, 100), new SpiralZoneRow(1, "P1", 3000, 18000, 12, 150) }, null,
                new[] { new RingZoneRow(0, "P1", 0, 3000, 20, 1000), new RingZoneRow(1, "P1", 3000, 18000, 20, 2000) });

        // Three runs of main bars under one ring zone.
        private static PileTypeSchedule ThreeSizes()
            => RebarXSheet2Tests.Type(1200, 18000,
                new[] { new LongitudinalZoneRow(0, "P1", 0, 6000, 20, 25), new LongitudinalZoneRow(1, "P1", 6000, 12000, 20, 20), new LongitudinalZoneRow(2, "P1", 12000, 18000, 20, 32) },
                new[] { new SpiralZoneRow(0, "P1", 0, 18000, 12, 100) });

        // One run of main bars under a zone of 20 mm rings and one of 16 mm.
        private static PileTypeSchedule TwoRingBars()
            => RebarXSheet2Tests.Type(1200, 18000, new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, 20, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 18000, 12, 100) }, null,
                new[] { new RingZoneRow(0, "P1", 0, 3000, 20, 1000), new RingZoneRow(1, "P1", 3000, 18000, 16, 2000) });

        // Four cuts, so that the sections and their details are on sheet 3.
        private static PileTypeSchedule FourCuts()
            => RebarXSheet2Tests.Type(1200, 18000,
                new[] { new LongitudinalZoneRow(0, "P1", 0, 10000, 20, 25), new LongitudinalZoneRow(1, "P1", 10000, 18000, 10, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 3000, 12, 100), new SpiralZoneRow(1, "P1", 3000, 15000, 12, 150), new SpiralZoneRow(2, "P1", 15000, 18000, 12, 100) });

        private static ScheduleBar[] RingBars(PileTypeSchedule type) => type.Bars.Where(b => b.Role == BarRole.Ring).ToArray();

        // The marks' lines under a ring: the texts after the title.
        private static Label[] Lines(Scene scene) => LayerOf(scene, "details.texts").Primitives.Cast<Label>().Skip(1).ToArray();

        // A text's width as the PDF prints it, mm of paper.
        private static double Printed(Label text)
            => mbi.platform.drawing.pdf.FontMeasure.Of(Segoe)(text, text.Em).Width;

        private static readonly mbi.platform.drawing.pdf.TrueTypeFont Segoe = new mbi.platform.drawing.pdf.TrueTypeFont(System.IO.File.ReadAllBytes(
            System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));

        private static string Count(double value) => value.ToString("0", System.Globalization.CultureInfo.InvariantCulture);

        private static DetailItem[] RingItems(PileTypeSchedule type)
            => RebarXSheet2.Assign(PileSections.CutsOf(type)).SelectMany(items => items).Where(i => i.Kind == DetailKind.Ring).ToArray();

        [Theory]
        [InlineData(5000.0)]
        [InlineData(15000.0)]
        public void A_ring_detail_draws_its_widest_ring_and_a_line_for_each_mark(double at)
        {
            // The owner's «A تفصيلة واحدة» (#1744): the main bars change size within one ring zone, so there are two 20 mm ring
            // marks, each its own A, and one detail names both, whichever cut it stands beside.
            PileTypeSchedule type = TwoSizes();
            ScheduleBar[] rings = RingBars(type);
            Assert.Equal(2, rings.Length);
            Assert.NotEqual(rings[0].A, rings[1].A);
            ScheduleBar widest = rings.OrderBy(b => b.A).Last();

            Scene scene = DetailsScene.Draw(type, new[] { Ring(type, at) }, Ratio, "v1");
            Arc ring = LayerOf(scene, "details").Primitives.Cast<Arc>().First();
            Assert.Equal(new EntityRef(PileEntities.Bar, widest.Mark), ring.Entity);
            Near(widest.A.Value / 20 * Mm, ring.Radius);
            Assert.Equal("RING " + BarLabels.Number(rings[0].Mark) + ", " + BarLabels.Number(rings[1].Mark) + "   1:10",
                         LayerOf(scene, "details.texts").Primitives.Cast<Label>().First().Text);
            Assert.Equal("A", Assert.Single(LayerOf(scene, "details.dims").Primitives.OfType<Dimension>()).Text);

            Label[] lines = Lines(scene);
            Assert.Equal(rings.Select(b => "(" + BarLabels.Number(b.Mark) + ") \u00B7 " + b.PerPile + " H20 \u00B7 A = " + Count(b.A.Value)
                                           + " \u00B7 L = " + Count(b.Length)), lines.Select(l => l.Text));
            Assert.Equal(rings.Select(b => new EntityRef(PileEntities.Bar, b.Mark)), lines.Select(l => l.Entity));
            Near(5 * Mm, lines[0].Anchor.Y - lines[1].Anchor.Y);
        }

        [Fact]
        public void Two_ring_zones_of_one_mark_share_a_detail_that_writes_their_A_once()
        {
            PileTypeSchedule type = TwoAlike();
            ScheduleBar[] rings = RingBars(type);
            var ring = Assert.Single(rings);
            Assert.Equal(2, type.Placements.Count(p => p.Bar == ring));
            Assert.Equal(2, PileSections.CutsOf(type).Select(c => c.Ring.From).Distinct().Count());

            Scene scene = DetailsScene.Draw(type, new[] { Assert.Single(RingItems(type)) }, Ratio, "v1");
            Assert.Equal("A = " + Count(rings[0].A.Value), Assert.Single(LayerOf(scene, "details.dims").Primitives.OfType<Dimension>()).Text);
            Assert.Equal(rings.Select(b => "(" + BarLabels.Number(b.Mark) + ") \u00B7 " + b.PerPile + " H20 \u00B7 L = " + Count(b.Length)),
                         Lines(scene).Select(l => l.Text));
        }

        [Fact]
        public void Three_ring_marks_take_three_lines_and_the_next_detail_stands_clear()
        {
            PileTypeSchedule type = ThreeSizes();
            Assert.Equal(3, RingBars(type).Length);
            DetailItem ring = Ring(type, 5000);
            Scene scene = DetailsScene.Draw(type, new[] { ring }, Ratio, "v1");
            // The widest is neither the first mark nor the last.
            Assert.Equal(new EntityRef(PileEntities.Bar, RingBars(type)[1].Mark), LayerOf(scene, "details").Primitives.Cast<Arc>().First().Entity);
            Assert.Equal(RingBars(type).Max(b => b.A), RingBars(type)[1].A);
            Label[] lines = Lines(scene);
            Assert.Equal(3, lines.Length);
            Near(5 * Mm, lines[0].Anchor.Y - lines[1].Anchor.Y);
            Near(5 * Mm, lines[1].Anchor.Y - lines[2].Anchor.Y);
            Near(-lines[0].Anchor.Y / Mm + 1.5 + 10, DetailsScene.Height(type, new[] { ring }, Ratio));

            Label[] both = LayerOf(DetailsScene.Draw(type, new[] { ring, Spiral(type, 0) }, Ratio, "v1"), "details.texts").Primitives.Cast<Label>().ToArray();
            Label next = both.Single(l => l.Text.StartsWith("SPIRAL", StringComparison.Ordinal));
            // The title's capitals, 5 mm over its foot, stand under the last line.
            Assert.True(next.Anchor.Y + 5 * Mm < lines[2].Anchor.Y, "the next title runs into the last line");
        }

        [Fact]
        public void The_ring_lines_end_inside_the_details_box()
        {
            // At 1:20 the box, A / 20 + 20 mm, is narrower than two marks' lines with their A: the PDF cut the last digit of L.
            PileTypeSchedule type = RebarXSheet2Tests.Type(1250, 40000,
                new[] { new LongitudinalZoneRow(0, "P1", 0, 20000, 16, 32), new LongitudinalZoneRow(1, "P1", 20000, 40000, 16, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 10000, 12, 100), new SpiralZoneRow(1, "P1", 10000, 40000, 12, 150) },
                // A three-digit count keeps the ungrouped ring line wider than the spiral heading.
                rings: new[] { new RingZoneRow(0, "P1", 0, 40000, 20, 150) });
            Label[] lines = Lines(DetailsScene.Draw(type, new[] { Ring(type, 5000) }, 20, "v1"));
            Assert.Equal(2, lines.Length);
            double widest = lines.Max(l => Printed(l)), a = type.Bars.Where(b => b.Role != BarRole.Longitudinal).Max(b => b.A.Value);
            Assert.True(widest > a / 20 + 20, "the lines fit the box the bars alone take");
            // No wider than it needs: 2 mm more at most, as sheet 3 refuses a pile for a box too wide.
            Assert.InRange(SectionUnits.DetailsWidth(type, 20), widest, widest + 2);
            // At 1:10 the bars are wider than the lines, and the box is as it was.
            Near(a / 10 + 20, SectionUnits.DetailsWidth(type, 10));
        }

        // A pile of one type with rings of the bar and lap given, its cage under a cap.
        private static PileTypeSchedule Small(double diameter, double cover, double ring, double lapInBars = 48)
            => PileSchedule.Build(new PileProject(
                new PilePreferences(12000, 60, 60, lapInBars, 100, roundAsCode: false, cover: cover, projection: 40, embedment: 75, bottomCover: 100, maxLiftedCageLength: Example.AnyCage),
                new[] { new PileTypeRow(0, "P1", diameter, cover, 9000, 1) }, new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 6, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 9000, 12, 150) }, new[] { new RingZoneRow(0, "P1", 0, 9000, ring, 2000) },
                new[] { new PileRow(0, "P1-1", "P1", 1000, 2000, -2, -11.1, cap: "PC1") }, new[] { new PileCapRow(0, "PC1", 1500) })).Types.Single();

        [Theory]
        [InlineData(600.0, 16.0, 60.0, 376.0, 960.0, 0.849, 7.35)]
        [InlineData(600.0, 20.0, 60.0, 376.0, 1200.0, 0.97, 10.47)]
        [InlineData(1200.0, 20.0, 48.0, 976.0, 960.0, 0.320, 0.0)]
        public void A_long_lap_moves_its_ring_right_and_never_closes_it(double diameter, double bar, double lapInBars, double a, double b, double share, double shift)
        {
            var project = new PileProject(
                new PilePreferences(12000, 60, 60, lapInBars, 100, roundAsCode: false, cover: 75, maxLiftedCageLength: Example.AnyCage),
                new[] { new PileTypeRow(0, "P1", diameter, 75, 9000, 1) }, new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 6, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 9000, 12, 150) }, new[] { new RingZoneRow(0, "P1", 0, 9000, bar, 2000) },
                new[] { new PileRow(0, "P1-1", "P1", 1000, 2000, -2, -11) });
            PileTypeSchedule type = PileSchedule.Build(project).Types.Single();
            ScheduleBar ring = Assert.Single(RingBars(type));
            Assert.Equal((a, b), (ring.A.Value, ring.B.Value));

            Scene scene = DetailsScene.Draw(type, new[] { Ring(type, 5000) }, Ratio, "v1");
            Arc[] arcs = LayerOf(scene, "details").Primitives.Cast<Arc>().ToArray();
            Assert.Equal(shift, arcs[0].Centre.X / Mm - a / 20, 2);
            Assert.All(arcs, arc => Near(arcs[0].Centre.X, arc.Centre.X));
            Assert.Equal(share, arcs[1].SweepAngle / (2 * Math.PI), 3);
            Dimension across = LayerOf(scene, "details.dims").Primitives.OfType<Dimension>().Single();
            Near(arcs[0].Centre.X, (across.From.X + across.To.X) / 2);

            ArcDimension lap = LayerOf(scene, "details.dims").Primitives.OfType<ArcDimension>().Single();
            Near(arcs[0].Centre.X, lap.Centre.X);
            Assert.Equal(BarLabels.RingLap(b, lapInBars), lap.Text);         // its true length
            double left = lap.Parts(PaperTransform.AtRatio(new Bounds(0, 0, 400, 400), Ratio, 1, new Point2(0, 0)).View)
                             .OfType<Polyline>().SelectMany(line => line.Points).Min(p => p.X) / Mm;
            // 0.0125 mm off: a tick ends 1.5875 mm past the arc, which the drawing rounds up to 1.6.
            if (shift > 0) Assert.InRange(left, -0.013, 0.013);
            else Assert.True(left > 0);

            // The title and the lines stay at the detail's left.
            Assert.All(LayerOf(scene, "details.texts").Primitives.Cast<Label>(), l => Near(0, l.Anchor.X));

            // Only the lap drawn shorter says so, and its line takes 5 mm.
            bool shortened = share == 0.97;
            Label[] lines = Lines(scene);
            Assert.Equal(shortened ? 2 : 1, lines.Length);
            if (shortened)
            {
                Assert.Equal("LAP 1200 mm IS DRAWN SHORTER, NOT TO SCALE", lines[1].Text);
                Near(5 * Mm, lines[0].Anchor.Y - lines[1].Anchor.Y);
            }
            Assert.Equal(-lines.Last().Anchor.Y / Mm + 1.5, DetailsScene.Height(type, new[] { Ring(type, 5000) }, Ratio), 6);
        }

        [Theory]
        [InlineData(75.0)]
        [InlineData(100.0)]
        public void A_narrow_helix_moves_right_whole(double cover)
        {
            // Its A's words are wider than it is, so it stands off the detail's left, with everything drawn on it.
            PileTypeSchedule type = Small(300, cover, 12);
            Scene scene = DetailsScene.Draw(type, new[] { Spiral(type, 0) }, Ratio, "v1");
            Dimension[] dims = LayerOf(scene, "details.dims").Primitives.OfType<Dimension>().ToArray();
            Dimension a = dims.Single(d => d.Text.StartsWith("A = ", StringComparison.Ordinal)), b = dims.Single(d => d.Text.StartsWith("B = ", StringComparison.Ordinal));
            double left = a.From.X, right = a.To.X, middle = (left + right) / 2;
            Assert.True(left > 0);
            Polyline[] helix = LayerOf(scene, "details").Primitives.Cast<Polyline>().ToArray();
            Near(left, helix[0].Bounds.MinX);
            Near(right, helix[0].Bounds.MaxX);
            Near(middle, helix.Last().Points[6].X);                         // the splice's second piece
            Near(right, b.From.X);
            Polyline[] lines = LayerOf(scene, "details.dims").Primitives.OfType<Polyline>().ToArray();
            Near(left, lines[0].Points[0].X);                               // the faint lines at its edges
            Near(right, lines[1].Points[0].X);
            Near(middle, lines.Last().Points[0].X);                         // the lap words' leader
        }

        [Fact]
        public void Sheet2_IsDrawnForSmallPiles_WithTheirDetailsWhole()
        {
            // #1456, #1608 and #1927: 88 piles, some of which had no sheet, and some whose words the PDF cut.
            foreach (double diameter in new[] { 300.0, 400, 450, 500, 550, 600, 650, 700, 750, 800, 900 })
                foreach (double bar in new[] { 12.0, 16, 20, 25 })
                    foreach (double cover in new[] { 75.0, 100 })
                    {
                        string pile = diameter + " mm, H" + bar + ", cover " + cover;
                        PileTypeSchedule type = Small(diameter, cover, bar);
                        Exception refusal = Record.Exception(() => EndsInItsBoxes(type, pile));
                        Assert.True(refusal == null, pile + ": " + refusal?.Message);
                        Assert.Null(RebarXSheet2.DetailsLeftOut(type));
                    }
        }

        [Fact]
        public void A_600_mm_piles_details_end_inside_their_box()
        {
            // #1927's pile.
            var project = new PileProject(
                new PilePreferences(12000, 60, 48, 48, 100, cover: 100, bottomCover: 100, maxLiftedCageLength: Example.AnyCage),
                new[] { new PileTypeRow(0, "P1", 600, 100, 6000, 1) }, new[] { new LongitudinalZoneRow(0, "P1", 0, 6000, 6, 16) },
                new[] { new SpiralZoneRow(0, "P1", 0, 6000, 8, 150) }, new[] { new RingZoneRow(0, "P1", 0, 6000, 12, 2000) },
                new[] { new PileRow(0, "P1-1", "P1", 1000, 2000, -2, -8.1) });
            EndsInItsBoxes(PileSchedule.Build(project).Types.Single(), "#1927");
        }

        // Every word of the type's spiral and ring details on sheet 2 ends inside its details' box, as the PDF prints it.
        private static void EndsInItsBoxes(PileTypeSchedule type, string pile)
        {
            Viewport[] details = PileBottomTests.Sheet(type).Viewports.Where(v => v.Id.StartsWith("details-", StringComparison.Ordinal)).ToArray();
            Label[] titles = details.SelectMany(v => LayerOf(v.Scene, "details.texts").Primitives.Cast<Label>()).ToArray();
            Assert.Contains(titles, l => l.Text.StartsWith("SPIRAL", StringComparison.Ordinal));
            Assert.Contains(titles, l => l.Text.StartsWith("RING", StringComparison.Ordinal));
            foreach (Viewport view in details)
                foreach (Label words in LayerOf(view.Scene, "details.texts").Primitives.Cast<Label>())
                {
                    double at = view.Transform.ToPaper(words.Anchor).X, width = Printed(words);
                    if (words.Alignment == LabelAlignment.BottomCentre) at -= width / 2;
                    Assert.True(at >= view.Paper.MinX - 1e-6 && at + width <= view.Paper.MaxX + 1e-6,
                                pile + ": " + words.Text + " stands " + at + " to " + (at + width) + " in " + view.Paper.MinX + " to " + view.Paper.MaxX);
                }

            foreach (Viewport view in details)
            {
                // A helix's A starts at the detail's left, however narrow the helix.
                foreach (Dimension a in LayerOf(view.Scene, "details.dims").Primitives.OfType<Dimension>().Where(d => d.Text.StartsWith("A = ", StringComparison.Ordinal)))
                    Assert.True(view.Transform.ToPaper(a.From).X / 2 + view.Transform.ToPaper(a.To).X / 2 - Printed(new Label(a.Entity, a.From, a.Text, a.Size, a.Unit, LabelAlignment.BottomLeft, 0, a.Role)) / 2
                                >= view.Paper.MinX, pile + ": " + a.Text + " passes the box's left");
                // The lap's words stand upright beside the ring, between its title and its first line.
                foreach (ArcDimension lap in LayerOf(view.Scene, "details.dims").Primitives.OfType<ArcDimension>())
                {
                    Label[] texts = LayerOf(view.Scene, "details.texts").Primitives.Cast<Label>().ToArray();
                    int title = Array.FindIndex(texts, l => l.Text.StartsWith("RING", StringComparison.Ordinal));
                    double middle = view.Transform.ToPaper(lap.Centre).Y,
                           half = Printed(new Label(lap.Entity, lap.Centre, lap.Text, lap.Size, lap.Unit, LabelAlignment.BottomLeft, 0, lap.Role)) / 2;
                    Assert.True(middle + half < view.Transform.ToPaper(texts[title].Anchor).Y, pile + ": the lap's words run into the title");
                    Assert.True(middle - half > view.Transform.ToPaper(texts[title + 1].Anchor).Y + 3.5, pile + ": the lap's words run into the ring's line");
                }
            }
        }

        [Fact]
        public void A_ring_titles_marks_out_of_a_row_end_inside_the_details_box()
        {
            // Zones of 20, 16 and 20 mm rings over five bar sizes: the 20 mm marks are not in a row, so the title writes them out.
            double[] bars = { 40, 32, 25, 20, 16 };
            PileTypeSchedule type = RebarXSheet2Tests.Type(1200, 30000,
                bars.Select((bar, i) => new LongitudinalZoneRow(i, "P1", i * 6000, (i + 1) * 6000, 10, bar)).ToArray(),
                new[] { new SpiralZoneRow(0, "P1", 0, 30000, 16, 150) }, null,
                new[] { new RingZoneRow(0, "P1", 0, 10000, 20, 500), new RingZoneRow(1, "P1", 10000, 20000, 16, 500), new RingZoneRow(2, "P1", 20000, 30000, 20, 500) });
            Label title = LayerOf(DetailsScene.Draw(type, new[] { Ring(type, 5000) }, 20, "v1"), "details.texts").Primitives.Cast<Label>().First();
            Assert.Contains(", ", title.Text);
            double width = Printed(title);
            Assert.True(width > type.Bars.Where(b => b.Role != BarRole.Longitudinal).Max(b => b.A.Value) / 20 + 20, title.Text + " fits the box the bars alone take");
            Assert.InRange(SectionUnits.DetailsWidth(type, 20), width, width + 5);
        }

        [Fact]
        public void A_ring_too_tall_for_the_last_section_goes_beside_the_one_with_the_most_room()
        {
            // The last spiral, @200, is the tallest: with the ring's two lines under it the column passed the sheet, and every
            // detail was left out.
            var project = new PileProject(
                new PilePreferences(12000, 60, 60, 48, 100, cover: 100, bottomCover: 100, maxLiftedCageLength: Example.AnyCage),
                new[] { new PileTypeRow(0, "P1", 1000, 100, 9000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 4500, 8, 32), new LongitudinalZoneRow(1, "P1", 4500, 9000, 8, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 2250, 12, 100), new SpiralZoneRow(1, "P1", 2250, 4500, 12, 150), new SpiralZoneRow(2, "P1", 4500, 9000, 12, 200) },
                new[] { new RingZoneRow(0, "P1", 0, 9000, 20, 2000) },
                new[] { new PileRow(0, "P1-1", "P1", 1000, 2000, -2, -11.1) });
            PileTypeSchedule type = PileSchedule.Build(project).Types.Single();
            Assert.Null(RebarXSheet2.DetailsLeftOut(type));
            mbi.platform.drawing.Sheet sheet = PileBottomTests.Sheet(type);
            string[] Titles(string letter) => LayerOf(sheet.Viewports.Single(v => v.Id == "details-" + letter).Scene, "details.texts").Primitives.Cast<Label>()
                .Select(l => l.Text).Where(t => t.StartsWith("SPIRAL", StringComparison.Ordinal) || t.StartsWith("RING", StringComparison.Ordinal)).Select(t => t.Split(' ')[0]).ToArray();
            Assert.Equal(new[] { "SPIRAL", "RING" }, Titles("A"));
            Assert.Equal(new[] { "SPIRAL" }, Titles("B"));
            Assert.Equal(new[] { "SPIRAL" }, Titles("C"));
        }

        // #2081's pile: three spirals equally tall, so that a ring with three marks finds no room under any of them.
        private static PileTypeSchedule ShortColumn(bool cap)
            => PileSchedule.Build(new PileProject(
                new PilePreferences(12000, 60, 48, 48, 100, cover: 100, projection: 40, embedment: 75, bottomCover: 100, maxLiftedCageLength: Example.AnyCage),
                new[] { new PileTypeRow(0, "P1", 1050, 100, 9000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 3000, 9, 40), new LongitudinalZoneRow(1, "P1", 3000, 6000, 9, 32), new LongitudinalZoneRow(2, "P1", 6000, 9000, 9, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 3000, 12, 100), new SpiralZoneRow(1, "P1", 3000, 6000, 12, 150), new SpiralZoneRow(2, "P1", 6000, 9000, 12, 100) },
                new[] { new RingZoneRow(0, "P1", 0, 9000, 20, 2000) },
                new[] { new PileRow(0, "P1-1", "P1", 1000, 2000, -2, -11.1, cap: cap ? "PC1" : null) },
                cap ? new[] { new PileCapRow(0, "PC1", 1500) } : null)).Types.Single();

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_ring_with_no_room_under_a_spiral_stands_right_of_it(bool cap)
        {
            PileTypeSchedule type = ShortColumn(cap);
            Assert.Null(RebarXSheet2.DetailsLeftOut(type));
            EndsInItsBoxes(type, cap ? "with a cap" : "without a cap");
            Viewport[] details = PileBottomTests.Sheet(type).Viewports.Where(v => v.Id.StartsWith("details-", StringComparison.Ordinal)).ToArray();
            Assert.Equal(3, details.Length);
            Viewport both = Assert.Single(details, v => LayerOf(v.Scene, "details").Primitives.OfType<Arc>().Any());
            Label[] titles = LayerOf(both.Scene, "details.texts").Primitives.Cast<Label>().Where(l => l.Text.EndsWith("   1:20", StringComparison.Ordinal)).ToArray();
            Assert.Equal(new[] { "SPIRAL", "RING" }, titles.Select(t => t.Text.Split(' ')[0]));

            // The ring's centre is level with the helix. The titles keep their distance from each drawing.
            double one = SectionUnits.DetailsWidth(type, 20), mm = 2 * Mm; // One scale with the pile head and toe (#2575).
            var bars = LayerOf(both.Scene, "details").Primitives;
            var turns = bars.OfType<Polyline>().Take(6);
            Near((turns.Min(p => p.Bounds.MinY) + turns.Max(p => p.Bounds.MaxY)) / 2, bars.OfType<Arc>().First().Centre.Y);
            Near((one + 6) * mm, titles[1].Anchor.X - titles[0].Anchor.X);
            Near(2 * one + 6, both.Paper.Width);
            Assert.All(details.Where(v => v != both), v => Near(one, v.Paper.Width));
            // The spirals keep their three turns: six half turns and the splice.
            Assert.All(details, v => Assert.Equal(7, LayerOf(v.Scene, "details").Primitives.OfType<Polyline>().Count()));
            // Everything of the ring is in its own column.
            Assert.All(LayerOf(both.Scene, "details").Primitives.OfType<Arc>(), arc => Assert.True(arc.Bounds.MinX >= (one + 6) * mm - Tolerance));
            Assert.Equal(3, LayerOf(both.Scene, "details.texts").Primitives.Cast<Label>().Count(l => l.Text.Contains(" H20 ")));
        }

        /// <summary>Two helixes share a column with the ring to their right, centred on the whole stack.</summary>
        [Fact]
        public void Two_spirals_stand_in_one_column_next_to_the_ring()
        {
            var type = ShortColumn(false);
            var items = new[] { Spiral(type, 0), Spiral(type, 1), Ring(type, 1500).ToTheRight() };
            Scene scene = DetailsScene.Draw(type, items, 10, "v1", row: true);
            var bars = LayerOf(scene, "details").Primitives;
            var ring = bars.OfType<Arc>().First();
            var turns = bars.OfType<Polyline>().ToArray();
            Assert.Equal(14, turns.Length);
            Assert.All(turns, line => Assert.True(line.Bounds.MaxX < ring.Bounds.MinX));
            var first = turns.Take(6);
            var second = turns.Skip(7).Take(6);
            Assert.True(first.Min(line => line.Bounds.MinY) > second.Max(line => line.Bounds.MaxY));
            Near(0, ring.Centre.Y);
            Near(0, (first.Max(line => line.Bounds.MaxY) + second.Min(line => line.Bounds.MinY)) / 2);
        }

        [Fact]
        public void Details_in_two_columns_are_as_tall_as_the_taller()
        {
            PileTypeSchedule type = ShortColumn(true);
            DetailItem spiral = Spiral(type, 0), ring = Ring(type, 1500);
            double s = DetailsScene.Height(type, new[] { spiral }, 10), r = DetailsScene.Height(type, new[] { ring }, 10);
            Near(s + 6 + r, DetailsScene.Height(type, new[] { spiral, ring }, 10));
            Near(Math.Max(s, r), DetailsScene.Height(type, new[] { spiral, ring.ToTheRight() }, 10));
            Assert.True(ring.ToTheRight().With(3).Beside);
            // With no detail to stand beside, it stands as it did, in a box one wide.
            Near(r, DetailsScene.Height(type, new[] { ring.ToTheRight() }, 10));
            Near(SectionUnits.DetailsWidth(type, 10), SectionUnits.DetailsWidth(type, 10, new[] { ring.ToTheRight() }));
            AssertSame(DetailsScene.Draw(type, new[] { ring }, 10, "v1"), DetailsScene.Draw(type, new[] { ring.ToTheRight() }, 10, "v1"));
        }

        private static void AssertSame(Scene expected, Scene actual)
            => Assert.Equal(expected.Layers.SelectMany(l => l.Primitives).Select(p => p.Bounds.ToString()), actual.Layers.SelectMany(l => l.Primitives).Select(p => p.Bounds.ToString()));

        [Fact]
        public void Two_ring_bar_sizes_take_a_detail_each()
        {
            PileTypeSchedule type = TwoRingBars();
            DetailItem[] items = RingItems(type);
            Assert.Equal(2, items.Length);
            foreach (DetailItem item in items)
                Assert.Equal(RingBars(type).Where(b => b.Bar == item.Zone.Bar).Select(b => new EntityRef(PileEntities.Bar, b.Mark)),
                             Lines(DetailsScene.Draw(type, new[] { item }, Ratio, "v1")).Select(l => l.Entity));
        }

        [Fact]
        public void Every_ring_mark_stands_in_one_detail_of_the_types_sheets()
        {
            Assert.True(RebarXSheet3.Needed(FourCuts()));
            foreach (PileTypeSchedule type in new[] { TwoSizes(), TwoAlike(), ThreeSizes(), TwoRingBars(), FourCuts() })
            {
                var title = new TitleBlock("", "", "", "", "", "", TitleBlock.DefaultStatus, "", null);
                mbi.platform.drawing.Sheet sheet = RebarXSheet3.Needed(type)
                    ? RebarXSheet3.Of(type, title, new[] { "NOTE" }, Array.Empty<Party>(), Array.Empty<Revision>(), Array.Empty<Reference>(), null, 4, "v1")
                    : RebarXSheet2.Of(type, title, new[] { "NOTE" }, Array.Empty<Party>(), Array.Empty<Revision>(), Array.Empty<Reference>(), null, 3, "v1");
                string[] lines = sheet.Viewports.Where(v => v.Id.StartsWith("details-", StringComparison.Ordinal))
                    .SelectMany(v => LayerOf(v.Scene, "details.texts").Primitives.Cast<Label>()).Select(l => l.Text).ToArray();
                foreach (ScheduleBar ring in RingBars(type))
                    Assert.Single(lines, l => l.StartsWith("(" + BarLabels.Number(ring.Mark) + ") ", StringComparison.Ordinal));
            }
        }
    }
}
