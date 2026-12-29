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

        // The anchors are the bottoms of the type boxes. The two lines use different letter heights.
        private static double Baseline(Label line, double mm) => line.Anchor.Y / mm + Label.DescentPerEm * line.Em;

        private static void CheckCaption(Label title, Label scale, double ratio)
        {
            Assert.Equal(LabelAlignment.BottomCentre, title.Alignment);
            Assert.Equal(LabelAlignment.BottomCentre, scale.Alignment);
            Assert.Equal(SizeUnit.Paper, title.Unit);
            Assert.Equal(SizeUnit.Paper, scale.Unit);
            Near(5, title.Size);
            Near(3.5, scale.Size);
            Assert.Equal("1:" + Count(ratio), scale.Text);
            Near(title.Anchor.X, scale.Anchor.X);
            Near(5.25, Baseline(title, ratio / 1000) - Baseline(scale, ratio / 1000));
        }

        /// <summary>Each cut reports only its own cage's pieces, even if a stock mark repeats.</summary>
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
            int cage = 0;
            foreach (var group in cuts.GroupBy(p => p.From))
            {
                var item = new DetailItem(DetailKind.Spiral, type.SpiralZones[0], group.Key + 100);
                var labels = LayerOf(DetailsScene.Draw(type, new[] { item }, Ratio, "v1"), "details.texts")
                    .Primitives.Cast<Label>().Select(l => l.Text).ToArray();
                Assert.Equal("SPIRAL · CAGE 0" + ++cage, labels[0]);
                Assert.DoesNotContain(labels.Skip(1), l => l.StartsWith("CAGE ", StringComparison.Ordinal));
                Assert.Equal(group.Select(p => BarLabels.Of(p.Mark, p.PerPile + " H12", p.Bar.Length)), labels.Where(l => l.Contains("L =")));
                Assert.Equal(cage == 1, labels.Any(l => l.Contains("AT TOP")));
                Assert.Equal(cage == 3, labels.Any(l => l.Contains("AT TOE")));
            }
        }

        [Fact]
        public void A_shared_ring_mark_names_the_cage_at_the_cut_and_keeps_its_count()
        {
            var type = RingRunsTests.Pile(18000, 25);
            var mark = type.Rings.First().Mark;
            double joint = type.Cages[0].To;
            foreach (var (at, cage, count) in new[] { (joint, "01", "6 OF 10"), (joint + 1, "02", "4 OF 10") })
            {
                var scene = DetailsScene.Draw(type, new[] { Ring(type, at) }, Ratio, "v1");
                var labels = LayerOf(scene, "details.texts").Primitives.Cast<Label>().ToArray();
                Assert.Equal("RING · CAGE " + cage, labels[0].Text);
                Assert.StartsWith("(" + BarLabels.Number(mark) + ")", labels[2].Text);
                CheckCaption(labels[0], labels[1], Ratio);
                Assert.Contains(labels, l => l.Text == count);
                Assert.DoesNotContain(labels.Skip(2), l => l.Text.Contains("CAGE "));
            }
        }

        [Fact]
        public void Custom_can_hide_all_dimensions_and_notes_without_changing_the_scheduled_bars()
        {
            PileTypeSchedule Make(SectionOptions options) => PileSchedule.Build(new PileProject(
                new PilePreferences(12000, 60, 50, 48, 100, projection: 40, bottomCover: 75, sections: options),
                new[] { new PileTypeRow(0, "P1", 1000, 100, 9000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 12, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 9000, 16, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 9000, 20, 2000) }, new PileRow[0])).Types.Single();
            Scene Cut(PileTypeSchedule type) => DetailsScene.Draw(type,
                RebarXSheet2.Assign(PileSections.CutsOf(type), type).First(), Ratio, "v1");
            var standard = Make(SectionOptions.Standard);
            var simple = Make(new SectionOptions(SectionProfile.Custom, spiralDiameter: false, pitch: false,
                stock: false, lap: false, cuts: false, endTurns: false, ringDimensions: false, ringText: false));
            Assert.Equal(standard.Bars.Select(b => (b.Mark, b.Length, b.PerPile)), simple.Bars.Select(b => (b.Mark, b.Length, b.PerPile)));
            var view = Cut(simple);
            Assert.Empty(LayerOf(view, "details.dims").Primitives);
            var captions = LayerOf(view, "details.texts").Primitives.Cast<Label>().ToArray();
            Assert.Equal(new[] { "SPIRAL", "1:10", "RING", "1:10" }, captions.Select(l => l.Text.Split(' ')[0]));
            Assert.Equal("SPIRAL · CAGE 01", captions[0].Text);
            Assert.Equal("RING · CAGE 01", captions[2].Text);
            CheckCaption(captions[0], captions[1], Ratio);
            CheckCaption(captions[2], captions[3], Ratio);
            Near(captions[0].Anchor.Y, captions[2].Anchor.Y);
            var ring = LayerOf(view, "details").Primitives.OfType<Arc>().First();
            Assert.True(Baseline(captions[0], Mm) <= ring.Centre.Y / Mm - simple.Row.Diameter / (2 * Ratio) - 9 + Tolerance);
            var full = Cut(standard);
            var labels = LayerOf(full, "details.texts").Primitives.Cast<Label>().ToArray();
            var turns = labels.Single(l => l.Text == "4.8631 TURNS PER 12000 mm BAR");
            var diameter = labels.Single(l => l.Text == "CENTRELINE DIAMETER = 784 mm");
            var lap = labels.Single(l => l.Text == "LAP 800 mm (50d)");
            var geometry = labels.Single(l => l.Text == "ANGLE 116.71° · RISE 48.63 mm");
            foreach (var label in new[] { turns, diameter, lap, geometry })
            {
                Assert.Equal(LabelAlignment.BottomCentre, label.Alignment);
                Near(labels[0].Anchor.X, label.Anchor.X);
                Assert.Equal(lap.Entity, label.Entity);
            }
            Near(5.2 * Mm, turns.Anchor.Y - diameter.Anchor.Y);
            Near(5.2 * Mm, lap.Anchor.Y - geometry.Anchor.Y);
            var bare = LayerOf(view, "details").Primitives.OfType<Polyline>().ToArray();
            var pieces = LayerOf(full, "details").Primitives.OfType<Polyline>().ToArray();
            Assert.True(diameter.Anchor.Y > pieces.Max(p => p.Bounds.MaxY));
            Assert.True(lap.Anchor.Y < pieces.Min(p => p.Bounds.MinY));
            Assert.Equal(bare.Length + 1, pieces.Length);
            for (int i = 0; i < bare.Length; i++)
            {
                Near(pieces[i].Bounds.Height, bare[i].Bounds.Height);
                Near(pieces[i].Bounds.Width, bare[i].Bounds.Width);
            }
        }

        [Fact]
        public void A_spiral_detail_is_its_zones_true_helix()
        {
            var type = RebarXSheet2Tests.P1();
            var bar = type.Placements.First(b => b.Role == BarRole.Spiral).Bar;
            var scene = DetailsScene.Draw(type, new[] { Spiral(type, 0) }, Ratio, "v1");
            Assert.Equal(PileRoles.Spiral, LayerOf(scene, "details").Role);
            Polyline[] pieces = LayerOf(scene, "details").Primitives.Cast<Polyline>().ToArray();
            // One extra front segment for the lap. A partial turn at either end is retained.
            var helix = pieces.Take(pieces.Length - 1).ToArray();
            double centre = (helix.Max(l => l.Bounds.MaxX) + helix.Min(l => l.Bounds.MinX)) / 2;
            double lap = type.Zones.First(z => z.Table == PileTables.Spiral).SpiralLap.Value;
            double start = helix[0].Points[0].Y;
            double turn = Math.Sqrt(Math.Pow(Math.PI * (1050 - 12), 2) + 100 * 100);
            foreach (var edge in helix)
            {
                bool front = edge.Stroke.Kind == LineKind.Solid;
                Near(front ? 1.2 : 1.2 * 0.7, edge.Stroke.Width);
                Assert.Equal(SizeUnit.Paper, edge.Stroke.Unit);
                Assert.Equal(PileRoles.Spiral, edge.Stroke.Role);
                Assert.Equal(new EntityRef(PileEntities.Bar, bar.Mark), edge.Entity);
                foreach (var point in edge.Points)
                {
                    double along = (start - point.Y) * 1000 / 100 * turn;
                    double angle = (along - bar.Length + lap / 2) * 2 * Math.PI / turn;
                    Near(centre + (1050 - 12) / 2000.0 * Math.Sin(angle), point.X);
                    if (Math.Abs(Math.Cos(angle)) > 1e-8) Assert.Equal(front, Math.Cos(angle) > 0);
                }
            }
            Near(bar.C.Value * 100 / 1000, start - helix.Last().Points.Last().Y);
        }

        [Fact]
        public void A_spiral_details_dimensions_measure_A_and_B()
        {
            PileTypeSchedule type = RebarXSheet2Tests.P1();
            Scene scene = DetailsScene.Draw(type, new[] { Spiral(type, 0) }, Ratio, "v1");
            Dimension[] dims = LayerOf(scene, "details.dims").Primitives.OfType<Dimension>().ToArray();
            Assert.Equal(3, dims.Length);
            Dimension a = dims.Single(d => d.Text == "A = 1050");
            Near(1.05, a.To.X - a.From.X);
            Near(a.To.Y, a.From.Y);
            Assert.Equal(DimensionTextSide.Above, a.TextSide);
            Dimension b = dims.Single(d => d.Text == "B = 100");
            Near(a.To.X, b.From.X);
            Near(0.1, b.From.Y - b.To.Y);
            Near(2.5 * Mm, b.Offset);
            Assert.Equal(DimensionTextSide.Below, b.TextSide);
            Dimension rise = dims.Single(d => d.Text.EndsWith("RISE", StringComparison.Ordinal));
            Near(a.From.X, rise.From.X);
            Near(type.Placements.First(p => p.Role == BarRole.Spiral).Bar.C.Value * 0.1, rise.From.Y - rise.To.Y);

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
            double half = Math.Abs(lap.SweepAngle) / 2, r = lap.Radius + lap.Offset, reach = half >= Math.PI / 2 ? r : r * Math.Sin(half);
            Assert.True(lap.Centre.Y + reach < 0, "the lap's arc passes the detail's top");
            Assert.True((lap.Centre.Y - reach) / mm > Baseline(texts[2], mm) + texts[2].Size, "the lap's arc enters the label");
            Assert.True(texts[2].Anchor.Y / mm > Baseline(texts[0], mm) + texts[0].Size, "the title reaches the label");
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

        /// <summary>A zone split at a joint names only the cut's own spiral.</summary>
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
                Assert.Equal("SPIRAL · CAGE 01", texts[0]);
                Assert.Equal($"1:{ratio}", texts[1]);
                Assert.DoesNotContain("CAGE 01", texts);
                Assert.EndsWith("+1.5 TURNS AT TOP", string.Join(" ", texts));
                Assert.DoesNotContain(texts, line => line.Contains("TOE"));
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
            Assert.Equal("SPIRAL · CAGE 01", spiral[0].Text);
            CheckCaption(spiral[0], spiral[1], Ratio);
            Near(SectionUnits.DetailsWidth(type, Ratio) / 2, spiral[0].Anchor.X / Mm);
            Assert.True(Baseline(spiral[0], Mm) + spiral[0].Size < spiral.Skip(2).Min(l => l.Anchor.Y) / Mm);
            Assert.Contains(spiral, l => l.Text == "3.6782 TURNS PER 12000 mm BAR");
            Assert.Contains(spiral, l => l.Text == "CENTRELINE DIAMETER = 1038 mm");
            Assert.Contains(spiral, l => l.Text == "(04) · 8 H12 · L = 12000");
            Assert.Contains(spiral, l => l.Text == "(05) · 1 H12 · L = 10083" && l.Entity.Equals(new EntityRef(PileEntities.Bar, "P1-05")));
            Assert.Equal("+1.5 TURNS AT TOP", spiral.Last().Text);
            var notes = spiral.Where(l => l.Alignment == LabelAlignment.BottomLeft).ToArray();
            for (int i = 1; i < notes.Length; i++) Near(5.2 * Mm, notes[i - 1].Anchor.Y - notes[i].Anchor.Y);

            Label[] ring = LayerOf(DetailsScene.Draw(type, new[] { Ring(type, 9000) }, Ratio, "v1"), "details.texts").Primitives.Cast<Label>().ToArray();
            Assert.Equal(new[] { "RING · CAGE 01", "1:10", "(08) \u00B7 10 H20 \u00B7 L = 4204" }, ring.Select(l => l.Text));
            CheckCaption(ring[0], ring[1], Ratio);
            Near(48.8, ring[0].Anchor.X / Mm);
            // The ring's own: 13.167 mm down, and its label's foot as far under it as the lap's dimension, 1 mm and 4.8 mm of
            // capitals (#1745); s2:771's 6.5 mm where the lap stays beside the ring.
            Assert.Equal(-(13.1669 + 97.6 + 13.4669), ring[2].Anchor.Y / Mm, 3);

            Assert.All(notes.Concat(ring.Skip(2)), l =>
            {
                Assert.Equal(LabelAlignment.BottomLeft, l.Alignment);
                Assert.Equal(SizeUnit.Paper, l.Unit);
                Near(3.5, l.Size);
            });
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
                Assert.True(ends.Max(p => p.Y) < 0, "the lap passes the top of its box");
                Assert.True(ends.Min(p => p.Y) / mm > Baseline(texts[2], mm) + texts[2].Size, "the lap reaches the label");
                Assert.True(texts[2].Anchor.Y / mm > Baseline(texts[0], mm) + texts[0].Size, "the label overlaps the title");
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
            PileTypeSchedule type = RebarXSheet2Tests.P1();
            // Measure the actual labels of both standalone views.
            var single = new[] { Spiral(type, 0) };
            var ringOnly = new[] { Ring(type, 9000) };
            var spiralScene = DetailsScene.Draw(type, single, Ratio, "v1");
            var ringScene = DetailsScene.Draw(type, ringOnly, Ratio, "v1");
            Near(Drawn(spiralScene), DetailsScene.Height(type, single, Ratio));
            Near(Drawn(ringScene), DetailsScene.Height(type, ringOnly, Ratio));

            var both = new[] { Spiral(type, 0), Ring(type, 9000) };
            double spiral = DetailsScene.Height(type, new[] { both[0] }, Ratio), ring = DetailsScene.Height(type, new[] { both[1] }, Ratio);
            Near(spiral + 6 + ring, DetailsScene.Height(type, both, Ratio));
            Scene scene = DetailsScene.Draw(type, both, Ratio, "v1");
            Near(Drawn(scene), DetailsScene.Height(type, both, Ratio));
            // Each scale ends its detail. The second detail starts 6 mm below the first.
            Label[] scales = LayerOf(scene, "details.texts").Primitives.Cast<Label>().Where(l => l.Text == "1:10").ToArray();
            Assert.Equal(2, scales.Length);
            Near(spiral, -scales[0].Anchor.Y / Mm);
            Near(spiral + 6 + ring, -scales[1].Anchor.Y / Mm);
            double RingCentre(Scene s) => LayerOf(s, "details").Primitives.OfType<Arc>().First().Centre.Y / Mm;
            Near(RingCentre(ringScene) - spiral - 6, RingCentre(scene));

            // In a box Height tall, its top at the scene's top, Holding takes it.
            var box = new Bounds(0, 0, 200, DetailsScene.Height(type, both, Ratio));
            RebarXSheet2.Holding(new Viewport("details-A", scene,
                PaperTransform.AtRatio(box, 10, 1, new Point2(100 * Mm, -box.Height / 2 * Mm))));
        }

        [Fact]
        public void At_1_to_20_the_bars_are_drawn_at_1_to_20_and_the_texts_keep_their_paper_sizes()
        {
            const double Coarser = RebarXSheet2.CoarserSectionRatio, Mm20 = Coarser / 1000;
            PileTypeSchedule type = RebarXSheet2Tests.P1();
            Scene spiral = DetailsScene.Draw(type, new[] { Spiral(type, 0) }, Coarser, "v1");
            Polyline[] pieces = LayerOf(spiral, "details").Primitives.Cast<Polyline>().ToArray();
            Assert.All(pieces.Take(pieces.Length - 1), l => Near(l.Stroke.Kind == LineKind.Solid ? 0.6 : 0.7 * 0.6, l.Stroke.Width));
            Near(0.55 * 0.6, pieces.Last().Stroke.Width);
            Near(1.038, pieces.Max(p => p.Bounds.MaxX) - pieces.Min(p => p.Bounds.MinX));
            Dimension diameter = Assert.Single(LayerOf(spiral, "details.dims").Primitives.OfType<Dimension>(), d => d.Text == "A = 1050");
            Near(52.5 * Mm20, diameter.To.X - diameter.From.X);
            Near(3.5, diameter.Size);
            Label[] texts = LayerOf(spiral, "details.texts").Primitives.Cast<Label>().ToArray();
            Assert.Equal("SPIRAL · CAGE 01", texts[0].Text);
            CheckCaption(texts[0], texts[1], Coarser);
            Assert.Contains(texts, l => l.Text == "LAP 720 mm (60d)");
            Assert.Contains(texts, l => l.Text == "B = 100");
            Near((diameter.From.X + diameter.To.X) / 2, texts[0].Anchor.X);
            Assert.All(texts.Skip(1), l => Near(3.5, l.Size));
            Near(-texts[1].Anchor.Y / Mm20, DetailsScene.Height(type, new[] { Spiral(type, 0) }, Coarser));

            // The ring, 08 (A = 976): r = 24.4 mm, the lap 1 mm inside it and its text 9 mm outside, the label as far under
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
            Assert.Equal("RING · CAGE 01", ringTexts[0].Text);
            CheckCaption(ringTexts[0], ringTexts[1], Coarser);
            At(0, -(5.5 + past + 48.8 + past + 5.8) * Mm20, ringTexts[2].Anchor);
            Near(-ringTexts[1].Anchor.Y / Mm20, DetailsScene.Height(type, new[] { Ring(type, 9000) }, Coarser));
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

        // Each ring's title and scale precede the schedule lines in the layer.
        private static Label[] Lines(Scene scene) => LayerOf(scene, "details.texts").Primitives.Cast<Label>().Skip(2).ToArray();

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
        public void A_ring_detail_uses_the_mark_at_the_cut_when_diameters_change(double at)
        {
            PileTypeSchedule type = TwoSizes();
            ScheduleBar[] rings = RingBars(type);
            Assert.Equal(2, rings.Length);
            Assert.NotEqual(rings[0].A, rings[1].A);
            ScheduleBar selected = at < 10000 ? rings[0] : rings[1];
            Scene scene = DetailsScene.Draw(type, new[] { Ring(type, at) }, Ratio, "v1");
            Arc ring = LayerOf(scene, "details").Primitives.Cast<Arc>().First();
            Assert.Equal(new EntityRef(PileEntities.Bar, selected.Mark), ring.Entity);
            Near(selected.A.Value / 20 * Mm, ring.Radius);
            Assert.Equal("RING · CAGE 01", LayerOf(scene, "details.texts").Primitives.Cast<Label>().First().Text);
            Assert.Equal("A = " + Count(selected.A.Value), Assert.Single(LayerOf(scene, "details.dims").Primitives.OfType<Dimension>()).Text);
            Label line = Assert.Single(Lines(scene));
            Assert.Equal(BarLabels.Of(selected.Mark, selected.PerPile + " H20", selected.Length), line.Text);
            Assert.Equal(ring.Entity, line.Entity);
        }

        [Fact]
        public void Two_ring_zones_of_one_mark_repeat_the_same_schedule_quantity()
        {
            PileTypeSchedule type = TwoAlike();
            ScheduleBar[] rings = RingBars(type);
            var ring = Assert.Single(rings);
            Assert.Equal(2, type.Placements.Count(p => p.Bar == ring));
            Assert.Equal(2, PileSections.CutsOf(type).Select(c => c.Ring.From).Distinct().Count());

            var items = RingItems(type);
            Assert.Equal(2, items.Length);
            foreach (var item in items)
            {
                Scene scene = DetailsScene.Draw(type, new[] { item }, Ratio, "v1");
                Assert.Equal("A = " + Count(ring.A.Value), Assert.Single(LayerOf(scene, "details.dims").Primitives.OfType<Dimension>()).Text);
                Assert.Equal(BarLabels.Of(ring.Mark, ring.PerPile + " H20", ring.Length), Assert.Single(Lines(scene)).Text);
            }
        }

        [Fact]
        public void Three_ring_marks_follow_their_three_sections()
        {
            PileTypeSchedule type = ThreeSizes();
            Assert.Equal(3, RingBars(type).Length);
            var items = RingItems(type);
            Assert.Equal(3, items.Length);
            for (int i = 0; i < items.Length; i++)
            {
                var scene = DetailsScene.Draw(type, new[] { items[i] }, Ratio, "v1");
                var mark = RingBars(type)[i];
                var line = Assert.Single(Lines(scene));
                Assert.Equal(new EntityRef(PileEntities.Bar, mark.Mark), line.Entity);
                var scale = LayerOf(scene, "details.texts").Primitives.Cast<Label>().Single(l => l.Text == "1:10");
                Near(-scale.Anchor.Y / Mm, DetailsScene.Height(type, new[] { items[i] }, Ratio));
            }
        }

        [Fact]
        public void The_ring_lines_end_inside_the_details_box()
        {
            // A three-digit count must not push the last digit of the length outside the viewport.
            PileTypeSchedule type = RebarXSheet2Tests.Type(1250, 40000,
                new[] { new LongitudinalZoneRow(0, "P1", 0, 20000, 16, 32), new LongitudinalZoneRow(1, "P1", 20000, 40000, 16, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 10000, 12, 100), new SpiralZoneRow(1, "P1", 10000, 40000, 12, 150) },

                rings: new[] { new RingZoneRow(0, "P1", 0, 40000, 20, 150) });
            Label[] lines = Lines(DetailsScene.Draw(type, new[] { Ring(type, 5000) }, 20, "v1"));
            var label = Assert.Single(lines);
            Assert.True(Printed(label) <= SectionUnits.DetailsWidth(type, 20));
            double a = type.Bars.Where(b => b.Role != BarRole.Longitudinal).Max(b => b.A.Value);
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

            // Centre the caption on the ring unless that would cut the left of its title.
            Label[] labels = LayerOf(scene, "details.texts").Primitives.Cast<Label>().ToArray();
            CheckCaption(labels[0], labels[1], Ratio);
            double centre = Math.Max(arcs[0].Centre.X / Mm, Printed(labels[0]) / 2);
            Assert.InRange(labels[0].Anchor.X / Mm, centre - Tolerance, centre + 0.5);
            Assert.All(Lines(scene), l => Near(0, l.Anchor.X));

            // Only the lap drawn shorter says so, and its line takes 5 mm.
            bool shortened = share == 0.97;
            Label[] lines = Lines(scene);
            Assert.Equal(shortened ? 2 : 1, lines.Length);
            if (shortened)
            {
                Assert.Equal("LAP 1200 mm IS DRAWN SHORTER, NOT TO SCALE", lines[1].Text);
                Near(5 * Mm, lines[0].Anchor.Y - lines[1].Anchor.Y);
            }
            Assert.True(lines.Last().Anchor.Y / Mm > Baseline(labels[0], Mm) + labels[0].Size);
            Near(-labels[1].Anchor.Y / Mm, DetailsScene.Height(type, new[] { Ring(type, 5000) }, Ratio));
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
            Polyline[] helix = LayerOf(scene, "details").Primitives.Cast<Polyline>().ToArray();
            Near(left + 0.006, helix.Min(p => p.Bounds.MinX));
            Near(right - 0.006, helix.Max(p => p.Bounds.MaxX));
            Near(right, b.From.X);
            var leader = Assert.Single(LayerOf(scene, "details.dims").Primitives.OfType<Polyline>());
            Near(middle, leader.Points[0].X);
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
                // The lap's words stand upright beside the ring and clear its first line. The title is below all lines.
                foreach (ArcDimension lap in LayerOf(view.Scene, "details.dims").Primitives.OfType<ArcDimension>())
                {
                    Label[] texts = LayerOf(view.Scene, "details.texts").Primitives.Cast<Label>().ToArray();
                    int title = Array.FindIndex(texts, l => l.Text.StartsWith("RING", StringComparison.Ordinal));
                    double middle = view.Transform.ToPaper(lap.Centre).Y,
                           half = Printed(new Label(lap.Entity, lap.Centre, lap.Text, lap.Size, lap.Unit, LabelAlignment.BottomLeft, 0, lap.Role)) / 2;
                    Label first = texts[title + 2];
                    Assert.True(middle + half < view.Paper.MaxY, pile + ": the lap's words pass the top of the detail");
                    Assert.True(middle - half > view.Transform.ToPaper(first.Anchor).Y + Label.DescentPerEm * first.Em + first.Size,
                                pile + ": the lap's words run into the ring's line");
                    Assert.True(view.Transform.ToPaper(texts[title].Anchor).Y + Label.DescentPerEm * texts[title].Em + texts[title].Size
                                < view.Transform.ToPaper(texts.Last().Anchor).Y, pile + ": the title reaches the ring's last line");
                }
            }
        }

        [Fact]
        public void A_ring_title_keeps_the_cage_when_the_mark_changes()
        {
            // Zones of 20, 16 and 20 mm rings across five sizes of main bar in one cage.
            double[] bars = { 40, 32, 25, 20, 16 };
            PileTypeSchedule type = RebarXSheet2Tests.Type(1200, 30000,
                bars.Select((bar, i) => new LongitudinalZoneRow(i, "P1", i * 6000, (i + 1) * 6000, 10, bar)).ToArray(),
                new[] { new SpiralZoneRow(0, "P1", 0, 30000, 16, 150) }, null,
                new[] { new RingZoneRow(0, "P1", 0, 10000, 20, 500), new RingZoneRow(1, "P1", 10000, 20000, 16, 500), new RingZoneRow(2, "P1", 20000, 30000, 20, 500) });
            foreach (var item in RingItems(type))
            {
                Label title = LayerOf(DetailsScene.Draw(type, new[] { item }, 20, "v1"), "details.texts").Primitives.Cast<Label>().First();
                Assert.Equal("RING · CAGE 01", title.Text);
                Assert.True(Printed(title) <= SectionUnits.DetailsWidth(type, 20));
            }
        }

        [Fact]
        public void A_ring_is_repeated_even_beside_the_tallest_spiral()
        {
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
            Assert.Equal(new[] { "SPIRAL", "RING" }, Titles("B"));
            Assert.Equal(new[] { "SPIRAL", "RING" }, Titles("C"));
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
        public void Each_ring_stands_right_of_its_own_spiral_at_the_same_level(bool cap)
        {
            PileTypeSchedule type = ShortColumn(cap);
            Assert.Null(RebarXSheet2.DetailsLeftOut(type));
            EndsInItsBoxes(type, cap ? "with a cap" : "without a cap");
            Viewport[] details = PileBottomTests.Sheet(type).Viewports.Where(v => v.Id.StartsWith("details-", StringComparison.Ordinal)).ToArray();
            Assert.Equal(3, details.Length);
            foreach (var both in details)
            {
                var texts = LayerOf(both.Scene, "details.texts").Primitives.Cast<Label>().ToArray();
                var titles = texts.Where(l => l.Text.StartsWith("SPIRAL", StringComparison.Ordinal) || l.Text.StartsWith("RING", StringComparison.Ordinal)).ToArray();
                Assert.Equal(new[] { "SPIRAL", "RING" }, titles.Select(t => t.Text.Split(' ')[0]));
                double ratio = both.Transform.Ratio;
                double mm = ratio / 1000, one = SectionUnits.DetailsWidth(type, ratio);
                var scales = texts.Where(l => l.Text == "1:" + Count(ratio)).ToArray();
                Assert.Equal(2, scales.Length);
                CheckCaption(titles[0], scales[0], ratio);
                CheckCaption(titles[1], scales[1], ratio);
                Near(titles[0].Anchor.Y, titles[1].Anchor.Y);
                Near(one / 2, titles[0].Anchor.X / mm);
                Near(2 * one + 6, both.Paper.Width);
                var steel = LayerOf(both.Scene, "details").Primitives;
                var spiral = steel.OfType<Polyline>();
                var ring = steel.OfType<Arc>().First();
                double ringTitleX = Math.Max(ring.Centre.X / mm, one + 6 + Printed(titles[1]) / 2);
                Assert.InRange(titles[1].Anchor.X / mm, ringTitleX - Tolerance, ringTitleX + 0.5);
                Near(ring.Centre.Y, (spiral.Min(l => l.Bounds.MinY) + spiral.Max(l => l.Bounds.MaxY)) / 2);
                Assert.True(ring.Bounds.MinX >= (one + 6) * mm - Tolerance);
                Assert.Single(texts, l => l.Text.Contains(" H20 "));
            }
        }

        [Fact]
        public void Details_in_two_columns_reserve_the_larger_extents_above_and_below_the_common_axis()
        {
            PileTypeSchedule type = ShortColumn(true);
            DetailItem spiral = Spiral(type, 0), ring = Ring(type, 1500);
            double s = DetailsScene.Height(type, new[] { spiral }, 10), r = DetailsScene.Height(type, new[] { ring }, 10);
            Near(s + 6 + r, DetailsScene.Height(type, new[] { spiral, ring }, 10));
            double a = DetailsScene.CentreFromTop(type, new[] { spiral }, 10), b = DetailsScene.CentreFromTop(type, new[] { ring }, 10);
            Near(Math.Max(a, b) + Math.Max(s - a, r - b), DetailsScene.Height(type, new[] { spiral, ring.ToTheRight() }, 10));
            Assert.True(ring.ToTheRight().Beside);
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
        public void Each_cut_has_its_ring_without_changing_the_number_of_marks_in_the_schedule()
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
                    Assert.Contains(lines, l => l.StartsWith("(" + BarLabels.Number(ring.Mark) + ") ", StringComparison.Ordinal));
                Assert.Equal(RingItems(type).Length, lines.Count(l => l.StartsWith("RING ", StringComparison.Ordinal)));
            }
        }
    }
}
