using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using mbi.platform;
using mbi.platform.drawing;
using Xunit;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// Picking (design-shell.md 8.3): the shape a point picks (<see cref="HitTesting.Pick"/>), of the shapes whose ink
    /// lies within a tolerance of the point: the one in the layer of the highest hit priority, then the nearest, then the
    /// one drawn last. Every kind is picked at grid coordinates, in each unit and under exaggerations of 0.3, 1 and 2,
    /// and a large arc costs a pick little. Every number expected here was worked out by hand.
    /// </summary>
    public class PickTests
    {
        /// <summary>The tolerance, in device pixels.</summary>
        private const double T = 3;

        /// <summary>2 device-independent pixels wide: 2 px at 96 DPI, so half its width is 1 px.</summary>
        private static readonly StrokeStyle Pen = new StrokeStyle("drawing.structure", LineKind.Solid, 2, SizeUnit.Device);

        [Theory]
        [InlineData(SizeUnit.Device, 0.3)]
        [InlineData(SizeUnit.Device, 1)]
        [InlineData(SizeUnit.Device, 2)]
        [InlineData(SizeUnit.Paper, 0.3)]
        [InlineData(SizeUnit.Paper, 1)]
        [InlineData(SizeUnit.Paper, 2)]
        [InlineData(SizeUnit.World, 0.3)]
        [InlineData(SizeUnit.World, 1)]
        [InlineData(SizeUnit.World, 2)]
        public void A_point_within_the_tolerance_picks_every_kind_at_grid_coordinates(SizeUnit unit, double ve)
        {
            // Each sample of KindSamples, alone in a layer. From a point of the sample the probe goes D px down, and for
            // an arc it goes D px left from the arc's point at π. The sample's ink lies `ink` px from that point: half a
            // stroke's width for a line, an area or an arc (3 px in device units, 2.8346 in paper and 10,000 in world),
            // a dot's radius (8, 7.5591 and 30,000), the same and 0.5 for a ring or a cross, nothing for a label and
            // 24 px for a symbol. So the distance is D - ink: 2.75 at D = ink + T - 0.25, which is picked, and 3.25 at
            // D = ink + T + 0.25.
            var view = new ViewTransform(100_000, ve, DrawingSamples.Grid, DrawingSamples.Screen, 96);
            var failures = new List<string>();
            foreach (Primitive sample in KindSamples.All(unit, DrawingSamples.Grid))
            {
                Scene scene = Scene(ve, new Layer("all", "drawing.structure", new Primitive[] { sample }, 0));
                Point2 from;
                bool goesLeft;
                double ink;
                switch (sample)
                {
                    case SceneImage image:
                        // A party logo has no row to pick, even at its centre.
                        Assert.Null(HitTesting.Pick(scene, view, image.Box.Centre, T, DrawingSamples.Box));
                        continue;
                    case Polyline line:
                        from = line.Points[0];
                        goesLeft = false;
                        ink = Half(line.Stroke, view);
                        break;
                    case Polygon area:
                        // The middle of its first edge, from Outer[0] to Outer[1].
                        from = new Point2((area.Outer[0].X + area.Outer[1].X) / 2, (area.Outer[0].Y + area.Outer[1].Y) / 2);
                        goesLeft = false;
                        ink = Half(area.Stroke.Value, view);
                        break;
                    case Arc arc:
                        from = new Point2(arc.Centre.X - arc.Radius, arc.Centre.Y);
                        goesLeft = true;
                        ink = Half(arc.Stroke, view);
                        break;
                    case Marker dot when dot.Kind == MarkerKind.Dot:
                        from = dot.Point;
                        goesLeft = false;
                        ink = KindSamples.Pixels(dot.Size, dot.Unit, view) / 2;
                        break;
                    case Marker marker:
                        // A ring's circle and a cross's arms are drawn 1 px wide, so 0.5 px about themselves.
                        from = marker.Point;
                        goesLeft = false;
                        ink = KindSamples.Pixels(marker.Size, marker.Unit, view) / 2 + 0.5;
                        break;
                    case Label label when !SceneRenderer.LabelDrawn(view.DeviceLength(label.Em, label.Unit), view.Dpi):
                        // A label the renderer leaves out (here 0.4 m at 100,000 px a metre, past LargestEm) is not picked
                        // even on its anchor (#149, C2).
                        if (HitTesting.Pick(scene, view, label.Anchor, T, DrawingSamples.Box) != null)
                            failures.Add(sample.Entity.Key + " in " + unit + " is picked, though it is not drawn.");
                        continue;
                    case Label label:
                        from = label.Anchor;
                        goesLeft = false;
                        ink = 0;
                        break;
                    case Symbol symbol:
                        // 24 DIPs at 96 DPI: the square it is drawn in reaches 24 px from its anchor on each axis.
                        from = symbol.Anchor;
                        goesLeft = false;
                        ink = 24;
                        break;
                    case Dimension _: continue; // picked on its line and its text in DimensionTests
                    case ArcDimension _: continue; // picked on its arc and its text in ArcDimensionTests
                    default:
                        throw new InvalidOperationException("No probe for " + sample.GetType().Name + ".");
                }

                foreach (bool within in new[] { true, false })
                {
                    double d = ink + T + (within ? -0.25 : 0.25);
                    Point2 probe = goesLeft ? new Point2(from.X - d / view.Scale, from.Y)
                                            : new Point2(from.X, from.Y - d / view.ScaleUp);
                    Primitive picked = HitTesting.Pick(scene, view, probe, T, DrawingSamples.Box);
                    if (within ? !ReferenceEquals(picked, sample) : picked != null)
                        failures.Add(sample.Entity.Key + " in " + unit + " at an exaggeration of " + ve + ", D = " + d + " px: "
                                     + (picked == null ? "nothing is picked" : picked.Entity.Key + " is picked")
                                     + (within ? " within the tolerance." : " beyond the tolerance."));
                }
            }

            Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
        }

        [Fact]
        public void A_world_marker_is_picked_above_and_below_under_an_exaggeration_of_0_3()
        {
            // 0.6 m at 100,000 px a metre, drawn at the scale across: a ring 60,000 px across, so r = 30,000 at every
            // exaggeration, and o = 0.5. A point d px from its centre is |d - 30,000| - 0.5 from the ring: 30,003.25 px
            // gives 2.75, within the tolerance, and 30,003.75 px gives 3.25, beyond it.
            var view = new ViewTransform(100_000, 0.3, DrawingSamples.Grid, DrawingSamples.Screen, 96);
            var ring = new Marker(new EntityRef("t", "ring"), DrawingSamples.Grid, MarkerKind.Ring, 0.6, SizeUnit.World,
                                  "drawing.bar");
            Scene scene = Scene(0.3, new Layer("rings", "drawing.structure", new Primitive[] { ring }, 0));

            // Up the device, where the scale is 30,000: 1.00010833 m above the grid point in the scene is picked, and
            // 1.000125 m is not.
            Assert.Same(ring, HitTesting.Pick(scene, view, DrawingSamples.At(view, 0, 30_003.25), T, DrawingSamples.Box));
            Assert.Null(HitTesting.Pick(scene, view, DrawingSamples.At(view, 0, 30_003.75), T, DrawingSamples.Box));

            // Down: the same two distances below it.
            Assert.Same(ring, HitTesting.Pick(scene, view, DrawingSamples.At(view, 0, -30_003.25), T, DrawingSamples.Box));
            Assert.Null(HitTesting.Pick(scene, view, DrawingSamples.At(view, 0, -30_003.75), T, DrawingSamples.Box));
        }

        [Fact]
        public void Priority_beats_distance()
        {
            // Dot B is centred 6 px right of the point, so 2 px from its disc, and dot A on the point, so 0. B's layer
            // has the higher priority, so B is picked.
            var view = new ViewTransform(100_000, 1, DrawingSamples.Grid, DrawingSamples.Screen, 96);
            Marker b = Dot(new EntityRef("t", "B"), DrawingSamples.At(view, 6, 0));
            Marker a = Dot(new EntityRef("t", "A"), DrawingSamples.Grid);
            Scene scene = Scene(1, new Layer("high", "drawing.structure", new Primitive[] { b }, 1),
                                   new Layer("low", "drawing.structure", new Primitive[] { a }, 0));

            Assert.Same(b, HitTesting.Pick(scene, view, DrawingSamples.Grid, T, DrawingSamples.Box));
        }

        [Fact]
        public void Distance_beats_drawing_order()
        {
            // Dot A is centred 5 px from the point, so 1 px from its disc, and dot B, drawn after it in the same layer,
            // 6 px, so 2. The nearer is picked.
            var view = new ViewTransform(100_000, 1, DrawingSamples.Grid, DrawingSamples.Screen, 96);
            Marker a = Dot(new EntityRef("t", "A"), DrawingSamples.At(view, 5, 0));
            Marker b = Dot(new EntityRef("t", "B"), DrawingSamples.At(view, -6, 0));
            Scene scene = Scene(1, new Layer("dots", "drawing.structure", new Primitive[] { a, b }, 0));

            Assert.Same(a, HitTesting.Pick(scene, view, DrawingSamples.Grid, T, DrawingSamples.Box));
        }

        [Fact]
        public void A_tie_goes_to_the_shape_drawn_last()
        {
            // Each dot is centred 6 px from the point, so every distance is 2.
            var view = new ViewTransform(100_000, 1, DrawingSamples.Grid, DrawingSamples.Screen, 96);
            Marker a = Dot(new EntityRef("t", "A"), DrawingSamples.At(view, 6, 0));
            Marker b = Dot(new EntityRef("t", "B"), DrawingSamples.At(view, -6, 0));
            string role = "drawing.structure";

            // In one layer, the dot drawn last.
            Assert.Same(b, HitTesting.Pick(Scene(1, new Layer("dots", role, new Primitive[] { a, b }, 0)),
                                           view, DrawingSamples.Grid, T, DrawingSamples.Box));
            Assert.Same(a, HitTesting.Pick(Scene(1, new Layer("dots", role, new Primitive[] { b, a }, 0)),
                                           view, DrawingSamples.Grid, T, DrawingSamples.Box));

            // In two layers of one priority, the dot in the layer that comes later.
            Assert.Same(b, HitTesting.Pick(Scene(1, new Layer("first", role, new Primitive[] { a }, 0),
                                               new Layer("second", role, new Primitive[] { b }, 0)),
                                           view, DrawingSamples.Grid, T, DrawingSamples.Box));
        }

        [Fact]
        public void An_empty_entity_is_never_picked()
        {
            // A dot with no entity is on the point, so 0 px from it, and is never picked.
            var view = new ViewTransform(100_000, 1, DrawingSamples.Grid, DrawingSamples.Screen, 96);
            Marker drawingOnly = Dot(default(EntityRef), DrawingSamples.Grid);
            Scene alone = Scene(1, new Layer("only", "drawing.structure", new Primitive[] { drawingOnly }, 0));

            Assert.Null(HitTesting.Pick(alone, view, DrawingSamples.Grid, T, DrawingSamples.Box));

            // In a layer of priority 1, it does not keep dot A, whose disc is 2 px from the point in a layer of
            // priority 0, from being picked.
            Marker a = Dot(new EntityRef("t", "A"), DrawingSamples.At(view, 6, 0));
            Scene both = Scene(1, new Layer("high", "drawing.structure", new Primitive[] { drawingOnly }, 1),
                                  new Layer("low", "drawing.structure", new Primitive[] { a }, 0));

            Assert.Same(a, HitTesting.Pick(both, view, DrawingSamples.Grid, T, DrawingSamples.Box));
        }

        [Fact]
        public void Nothing_beyond_the_tolerance_is_picked()
        {
            // A dot centred 8 px from the point, so 4 px from its disc; at grid coordinates, where 8e-5 m rounds to
            // its nearest double, 4.0000144. That is beyond a tolerance of 3 and within one of 4.25.
            var view = new ViewTransform(100_000, 1, DrawingSamples.Grid, DrawingSamples.Screen, 96);
            Marker far = Dot(new EntityRef("t", "A"), DrawingSamples.At(view, 8, 0));
            Scene dots = Scene(1, new Layer("dots", "drawing.structure", new Primitive[] { far }, 0));

            Assert.Null(HitTesting.Pick(dots, view, DrawingSamples.Grid, T, DrawingSamples.Box));
            Assert.Same(far, HitTesting.Pick(dots, view, DrawingSamples.Grid, 4.25, DrawingSamples.Box));

            // A dot centred on the point is 0 px from it, so it is picked at a tolerance of 0.
            Marker centre = Dot(new EntityRef("t", "A"), DrawingSamples.Grid);
            Scene one = Scene(1, new Layer("dots", "drawing.structure", new Primitive[] { centre }, 0));

            Assert.Same(centre, HitTesting.Pick(one, view, DrawingSamples.Grid, 0, DrawingSamples.Box));

            // A scene with no layers picks nothing.
            Assert.Null(HitTesting.Pick(Scene(1), view, DrawingSamples.Grid, T, DrawingSamples.Box));
        }

        [Fact]
        public void Pick_refuses_what_it_cannot_pick()
        {
            // Dot A is on the point, so it is picked wherever nothing is refused.
            var view = new ViewTransform(100_000, 1, DrawingSamples.Grid, DrawingSamples.Screen, 96);
            Point2 point = DrawingSamples.Grid;
            TextMeasure measure = DrawingSamples.Box;
            Marker a = Dot(new EntityRef("t", "A"), point);
            Scene scene = Scene(1, new Layer("dots", "drawing.structure", new Primitive[] { a }, 0));

            Assert.Equal("scene", Assert.Throws<ArgumentNullException>(() => HitTesting.Pick(null, view, point, T, measure)).ParamName);
            Assert.Equal("view", Assert.Throws<ArgumentNullException>(() => HitTesting.Pick(scene, null, point, T, measure)).ParamName);
            Assert.Equal("measure", Assert.Throws<ArgumentNullException>(() => HitTesting.Pick(scene, view, point, T, null)).ParamName);

            // -1, NaN, infinity and one past the largest margin are refused; the largest margin itself is taken.
            foreach (double tolerance in new[] { -1.0, double.NaN, double.PositiveInfinity, ViewTransform.MostMargin + 1 })
                Assert.Equal("tolerancePixels",
                            Assert.Throws<ArgumentOutOfRangeException>(() => HitTesting.Pick(scene, view, point, tolerance, measure)).ParamName);
            Assert.Same(a, HitTesting.Pick(scene, view, point, ViewTransform.MostMargin, measure));

            Assert.Equal("point", Assert.Throws<ArgumentOutOfRangeException>(() => HitTesting.Pick(scene, view, new Point2(2e9, 0), T, measure)).ParamName);

            // A view at an exaggeration of 2 for a scene at 1.
            var exaggerated = new ViewTransform(100_000, 2, DrawingSamples.Grid, DrawingSamples.Screen, 96);
            Assert.Equal("view", Assert.Throws<ArgumentException>(() => HitTesting.Pick(scene, exaggerated, point, T, measure)).ParamName);

            // A label whose measure gives no size.
            var label = new Label(new EntityRef("t", "label"), DrawingSamples.Grid, "AB", 16, SizeUnit.Device, LabelAlignment.TopLeft, 0,
                                  "drawing.annotation");
            Scene labels = Scene(1, new Layer("labels", "drawing.annotation", new Primitive[] { label }, 0));

            Assert.Throws<InvalidOperationException>(() => HitTesting.Pick(labels, view, point, T, (text, em) => new SizeF(-1, 20)));
        }

        [Fact]
        public void A_large_arc_is_flattened_only_within_the_tolerance()
        {
            // A circle of 1,000 m at 100,000 px a metre is 1e8 px in radius, and drawn 2 px wide, so h = 1. From its
            // centre, Distance flattens the whole circle to 0.01 px, 262,145 points, and gives 1e8 - 1. A pick needs
            // that distance right only up to its tolerance: its window reaches 3 + 1 + 1 = 5 px from the centre, no
            // chord of the circle comes near it, and nothing is picked without flattening.
            var view = new ViewTransform(100_000, 1, DrawingSamples.Grid, DrawingSamples.Screen, 96);
            var circle = new Arc(new EntityRef("t", "circle"), DrawingSamples.Grid, 1_000, 0, 2 * Math.PI, Pen);
            Scene scene = Scene(1, new Layer("arcs", "drawing.structure", new Primitive[] { circle }, 0));
            var watch = Stopwatch.StartNew();

            double distance = HitTesting.Distance(circle, view, DrawingSamples.Grid, DrawingSamples.Box);
            watch.Stop();
            long whole = watch.ElapsedTicks;
            Assert.InRange(distance, 1e8 - 1 - 0.02, 1e8 - 1 + 0.02);

            // The fastest of three picks takes less than a tenth of the Distance call.
            long fastest = long.MaxValue;
            for (int i = 0; i < 3; i++)
            {
                watch.Restart();
                Primitive picked = HitTesting.Pick(scene, view, DrawingSamples.Grid, T, DrawingSamples.Box);
                watch.Stop();
                fastest = Math.Min(fastest, watch.ElapsedTicks);
                Assert.Null(picked);
            }

            Assert.True(fastest < whole / 10.0, "The fastest of three picks took " + Milliseconds(fastest)
                        + " and Distance " + Milliseconds(whole) + ".");
        }

        /// <summary>A scene at an exaggeration, its origin at (0, 0) and its version "v1".</summary>
        private static Scene Scene(double ve, params Layer[] layers) => new Scene(new Point2(0, 0), layers, ve, "v1");

        /// <summary>A dot 8 DIPs across, so 4 px in radius at 96 DPI.</summary>
        private static Marker Dot(EntityRef entity, Point2 at)
            => new Marker(entity, at, MarkerKind.Dot, 8, SizeUnit.Device, "drawing.bar");

        /// <summary>Half the stroke's width, in device pixels.</summary>
        private static double Half(StrokeStyle stroke, ViewTransform view)
            => KindSamples.Pixels(stroke.Width, stroke.Unit, view) / 2;

        /// <summary>A time in Stopwatch ticks, in milliseconds.</summary>
        private static string Milliseconds(long ticks)
            => (ticks * 1000.0 / Stopwatch.Frequency).ToString("F3", CultureInfo.InvariantCulture) + " ms";
    }
}
