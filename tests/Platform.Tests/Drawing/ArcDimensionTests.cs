using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using Xunit;
using DrawingLabel = mbi.platform.drawing.Label;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// An arc dimension (#1328 part a2, decision 5): the length of an arc, shown on an arc outside it with extension
    /// lines, ticks and its text outside that arc, drawn, picked and laid out through the parts <see cref="DimensionLayout"/>
    /// lays out. Each test reads the pixels a scene draws into an off-screen bitmap, as <see cref="DimensionTests"/> does,
    /// or the shape a point picks, so an arc drawn without its text, a tick or an extension line, one whose text stands
    /// inside its arc, and one that cannot be picked on its arc or its text all fail.
    /// </summary>
    public class ArcDimensionTests
    {
        private static readonly EntityRef Pile = new EntityRef("pile", "P1");
        private const string Role = "drawing.annotation";

        private static readonly Color Paper = Color.FromArgb(250, 249, 245);
        private static readonly Color Ink = Color.FromArgb(20, 20, 19);

        private static readonly DrawingPalette Palette = new DrawingPalette(Paper, Ink, Ink, new Dictionary<string, Color>
        {
            [Role] = Ink,
        });

        [Fact]
        public void An_arc_dimension_keeps_what_it_is_given_and_lays_out_its_parts()
        {
            ViewTransform view = View();
            ArcDimension arc = TheArc();

            Assert.Equal(Pile, arc.Entity);
            Assert.Equal(new Point2(0, 0), arc.Centre);
            Assert.Equal(20.0, arc.Radius);
            Assert.Equal(-Math.PI / 6, arc.StartAngle);
            Assert.Equal(Math.PI / 3, arc.SweepAngle);
            Assert.Equal(10.0, arc.Offset);
            Assert.Equal("60", arc.Text);
            Assert.Equal(8.0, arc.Size);
            Assert.Equal(SizeUnit.Device, arc.Unit);
            Assert.Equal(Role, arc.Role);

            // Two extension lines, the arc, two ticks and the text, each standing for the pile: the layout's own parts
            // for the same values.
            IReadOnlyList<Primitive> parts = arc.Parts(view);
            Assert.Equal(6, parts.Count);
            Assert.Equal(new[] { typeof(Polyline), typeof(Polyline), typeof(Arc), typeof(Polyline), typeof(Polyline), typeof(DrawingLabel) },
                         parts.Select(part => part.GetType()));
            SameParts(parts, DimensionLayout.ArcParts(Pile, P(0, 0), 20, -Math.PI / 6, Math.PI / 3, 10, "60", 8, SizeUnit.Device, Role, view));
        }

        public static IEnumerable<object[]> Refusals()
        {
            yield return new object[] { typeof(ArgumentOutOfRangeException), "centre", (Func<ArcDimension>)(() => Make(centre: P(2e9, 0))) };
            yield return new object[] { typeof(ArgumentOutOfRangeException), "radius", (Func<ArcDimension>)(() => Make(radius: 0)) };
            yield return new object[] { typeof(ArgumentOutOfRangeException), "radius", (Func<ArcDimension>)(() => Make(radius: 2e9)) };
            yield return new object[] { typeof(ArgumentOutOfRangeException), "startAngle", (Func<ArcDimension>)(() => Make(startAngle: double.NaN)) };
            yield return new object[] { typeof(ArgumentOutOfRangeException), "startAngle", (Func<ArcDimension>)(() => Make(startAngle: 2e6)) };
            yield return new object[] { typeof(ArgumentOutOfRangeException), "sweepAngle", (Func<ArcDimension>)(() => Make(sweepAngle: 0)) };
            yield return new object[] { typeof(ArgumentOutOfRangeException), "sweepAngle", (Func<ArcDimension>)(() => Make(sweepAngle: 2 * Math.PI)) };
            yield return new object[] { typeof(ArgumentOutOfRangeException), "sweepAngle", (Func<ArcDimension>)(() => Make(sweepAngle: -2 * Math.PI)) };
            yield return new object[] { typeof(ArgumentOutOfRangeException), "sweepAngle", (Func<ArcDimension>)(() => Make(sweepAngle: double.NaN)) };
            yield return new object[] { typeof(ArgumentOutOfRangeException), "offset", (Func<ArcDimension>)(() => Make(offset: double.NaN)) };
            yield return new object[] { typeof(ArgumentOutOfRangeException), "offset", (Func<ArcDimension>)(() => Make(offset: -20)) };
            yield return new object[] { typeof(ArgumentOutOfRangeException), "offset", (Func<ArcDimension>)(() => Make(offset: 2e9)) };
            // A dimension arc 2e-150 m long is under the shortest a dimension takes, the square root of double.Epsilon
            // over the least scale a view draws, 2.2e-150 m.
            yield return new object[] { typeof(ArgumentException), "sweepAngle", (Func<ArcDimension>)(() => Make(radius: 1, offset: 0, sweepAngle: 2e-150)) };
            yield return new object[] { typeof(ArgumentException), "text", (Func<ArcDimension>)(() => Make(text: "  ")) };
            yield return new object[] { typeof(ArgumentException), "text", (Func<ArcDimension>)(() => Make(text: null)) };
            yield return new object[] { typeof(ArgumentOutOfRangeException), "size", (Func<ArcDimension>)(() => Make(size: 0)) };
            yield return new object[] { typeof(ArgumentOutOfRangeException), "unit", (Func<ArcDimension>)(() => Make(unit: (SizeUnit)9)) };
            yield return new object[] { typeof(ArgumentException), "role", (Func<ArcDimension>)(() => Make(role: "")) };
            yield return new object[] { typeof(ArgumentException), "role", (Func<ArcDimension>)(() => Make(role: null)) };
        }

        [Theory]
        [MemberData(nameof(Refusals))]
        public void An_arc_dimension_refuses_what_it_cannot_draw(Type kind, string parameter, Func<ArcDimension> make)
        {
            // Each refusal names its argument. An argument that is the same, blank or null is an ArgumentException, one out
            // of range an ArgumentOutOfRangeException; Assert.Throws asks for the exact kind, so neither stands in for the other.
            ArgumentException error = Assert.IsAssignableFrom<ArgumentException>(Assert.Throws(kind, () => make()));

            Assert.Equal(parameter, error.ParamName);
        }

        [Fact]
        public void An_arc_dimension_takes_what_its_refusals_leave()
        {
            // A dimension arc 3e-150 m long is over the shortest, and a sweep a hair under a full turn, which an arc of
            // the scene keeps as the full turn, is under it here too: it still has two ends.
            Assert.Equal(3e-150, Make(radius: 1, offset: 0, sweepAngle: 3e-150).SweepAngle);
            double turn = 2 * Math.PI - 1e-9;
            Assert.Equal(turn, Make(sweepAngle: turn).SweepAngle);
            Assert.Equal(-turn, Make(sweepAngle: -turn).SweepAngle);
            Assert.Equal("view", Assert.Throws<ArgumentNullException>(() => TheArc().Parts(null)).ParamName);
        }

        [Fact]
        public void An_arc_dimensions_bounds_hold_its_arcs_and_its_text()
        {
            // Measured ±30° at radius 20 and drawn at radius 30: the rectangle of the two arcs, from 20 cos 30° across
            // to 30, and 15 up and down. The text, sized on the device, adds nothing.
            PrimitiveTests.AssertBounds(new Bounds(20 * Math.Cos(Math.PI / 6), -15, 30, 15), TheArc().Bounds, 1e-9);

            // Sized in metres, 2 m to the em, the text's box joins the bounds, as a world-sized label's does: about the middle of
            // the dimension arc, (30, 0), a box 2 characters 3 m wide and one line 3 m tall, 6.708 m to the diagonal.
            double box = Math.Sqrt(45);
            PrimitiveTests.AssertBounds(new Bounds(20 * Math.Cos(Math.PI / 6), -15, 30 + box, 15),
                                       Make(size: 2 * Label.CapHeightPerEm, unit: SizeUnit.World).Bounds, 1e-9);
        }

        [Fact]
        public void An_arc_dimensions_parts_stand_where_the_rules_put_them()
        {
            ViewTransform view = View();
            IReadOnlyList<Primitive> parts = TheArc().Parts(view);
            double c = Math.Cos(Math.PI / 6), s = Math.Sin(Math.PI / 6);

            // The dimension arc: round the origin, 30 m out, over the measured arc's angles, a solid 1 DIP line.
            Arc arc = Assert.IsType<Arc>(parts[2]);
            Assert.Equal(new Point2(0, 0), arc.Centre);
            Assert.Equal(30.0, arc.Radius);
            Assert.Equal(-Math.PI / 6, arc.StartAngle);
            Assert.Equal(Math.PI / 3, arc.SweepAngle);
            Assert.Equal(Role, arc.Stroke.Role);
            Assert.Equal(LineKind.Solid, arc.Stroke.Kind);
            Assert.Equal(1.0, arc.Stroke.Width);
            Assert.Equal(SizeUnit.Device, arc.Stroke.Unit);

            // The first extension line runs out from the measured arc at -30°: it starts 2 px off it, at radius 22, and
            // runs 6 px past the dimension arc, to radius 36. So on the device it runs from (50 + 22 cos 30°, 61), 11 px
            // under the middle, to (50 + 36 cos 30°, 68). The second is the same at +30°, above the middle.
            Polyline first = Assert.IsType<Polyline>(parts[0]), second = Assert.IsType<Polyline>(parts[1]);
            Near(50 + 22 * c, 61, first.Points[0]);
            Near(50 + 36 * c, 68, first.Points[1]);
            Near(50 + 22 * c, 39, second.Points[0]);
            Near(50 + 36 * c, 32, second.Points[1]);

            // Each tick passes through an end of the arc, (50 + 30 cos 30°, 65) and (50 + 30 cos 30°, 35), and reaches
            // 4 px each way along the end's tangent on the device, turned a quarter turn anticlockwise on the screen: the
            // arc turns up there, so the tangent at the first end is (cos 30°, sin 30°) on the screen and at the last
            // (-cos 30°, sin 30°). Each is 1.6 DIP wide.
            Polyline low = Assert.IsType<Polyline>(parts[3]), high = Assert.IsType<Polyline>(parts[4]);
            Near(50 + 30 * c - 4 * (s - c), 65 + 4 * (c + s), low.Points[0]);
            Near(50 + 30 * c + 4 * (s - c), 65 - 4 * (c + s), low.Points[1]);
            Near(50 + 30 * c + 4 * (s + c), 35 + 4 * (c - s), high.Points[0]);
            Near(50 + 30 * c - 4 * (s + c), 35 - 4 * (c - s), high.Points[1]);
            Assert.Equal(DimensionLayout.LineWidthDip, first.Stroke.Width);
            Assert.Equal(DimensionLayout.LineWidthDip, second.Stroke.Width);
            Assert.Equal(DimensionLayout.TickWidthDip, low.Stroke.Width);
            Assert.Equal(DimensionLayout.TickWidthDip, high.Stroke.Width);

            // The text stands outside the arc at its middle, (80, 50): its anchor 2 px further out, at (82, 50). The arc
            // runs up there, so the text is turned π/2 and reads from below; outward is +x, which is down as it reads,
            // so its box's top centre stands on the anchor and it hangs outward.
            DrawingLabel text = Assert.IsType<DrawingLabel>(parts[5]);
            Near(82, 50, text.Anchor);
            Assert.Equal(Math.PI / 2, text.Angle, 9);
            Assert.Equal(LabelAlignment.TopCentre, text.Alignment);
            Assert.True(text.Halo, "The text is not drawn over a halo.");
            Assert.Equal("60", text.Text);
            Assert.Equal(8.0, text.Size);
        }

        [Fact]
        public void An_arc_dimension_turning_the_other_way_puts_its_text_outside_too()
        {
            // The same arc given clockwise, from +30° turning -60°: its middle is still at (80, 50), and the tangent
            // there points down, -π/2, which is turned by π: the text still reads from below, outside the arc.
            ViewTransform view = View();
            IReadOnlyList<Primitive> parts = Make(startAngle: Math.PI / 6, sweepAngle: -Math.PI / 3).Parts(view);

            Assert.Equal(6, parts.Count);
            Arc arc = Assert.IsType<Arc>(parts[2]);
            Assert.Equal(30.0, arc.Radius);
            Assert.Equal(Math.PI / 6, arc.StartAngle);
            Assert.Equal(-Math.PI / 3, arc.SweepAngle);

            // The first extension line now stands at the start, +30°.
            Near(50 + 22 * Math.Cos(Math.PI / 6), 39, Assert.IsType<Polyline>(parts[0]).Points[0]);

            DrawingLabel text = Assert.IsType<DrawingLabel>(parts[5]);
            Near(82, 50, text.Anchor);
            Assert.Equal(Math.PI / 2, text.Angle, 9);
            Assert.Equal(LabelAlignment.TopCentre, text.Alignment);
        }

        [Fact]
        public void An_arc_dimension_on_the_left_reads_from_below_with_its_text_outside()
        {
            // From 150° turning 60°, its middle at 180°: the anchor is 30 m left of the centre and 2 px further left,
            // at (18, 50). The tangent there points down, -π/2, turned by π so the text reads from below; outward is -x,
            // which is up as it reads, so its box's bottom centre stands on the anchor.
            ViewTransform view = View();
            IReadOnlyList<Primitive> parts = Make(startAngle: 5 * Math.PI / 6).Parts(view);

            Assert.Equal(6, parts.Count);
            DrawingLabel text = Assert.IsType<DrawingLabel>(parts[5]);
            Near(18, 50, text.Anchor);
            Assert.Equal(Math.PI / 2, text.Angle, 9);
            Assert.Equal(LabelAlignment.BottomCentre, text.Alignment);
        }

        [Fact]
        public void An_arc_dimension_with_no_offset_has_no_extension_lines()
        {
            // With no offset the dimension arc lies on the measured arc: there is nothing for an extension line to run
            // to, so none is laid out, and the ticks stand on the arc itself.
            IReadOnlyList<Primitive> parts = Make(offset: 0).Parts(View());

            Assert.Equal(4, parts.Count);
            Assert.Equal(new[] { typeof(Arc), typeof(Polyline), typeof(Polyline), typeof(DrawingLabel) }, parts.Select(part => part.GetType()));
            Assert.Equal(20.0, Assert.IsType<Arc>(parts[0]).Radius);
        }

        [Fact]
        public void An_arc_dimension_at_144_DPI_lifts_its_text_one_and_a_half_times_as_far()
        {
            // A DIP is 1.5 px at 144 DPI, and the text's lift off the arc is a halo's band of 2 DIP, measured on the
            // device: the anchor stands 3 px out from the arc's middle at (80, 50), at (83, 50), where 96 DPI puts it at
            // (82, 50). The text is turned and aligned as it is at 96 DPI.
            IReadOnlyList<Primitive> parts = TheArc().Parts(new ViewTransform(1, 1, new Point2(0, 0), new Size(100, 100), 144));

            Assert.Equal(6, parts.Count);
            DrawingLabel text = Assert.IsType<DrawingLabel>(parts[5]);
            Near(83, 50, text.Anchor);
            Assert.Equal(Math.PI / 2, text.Angle, 9);
            Assert.Equal(LabelAlignment.TopCentre, text.Alignment);
        }

        [Fact]
        public void An_arc_dimension_under_an_exaggeration_stands_its_text_out_along_the_device_s_outward()
        {
            // The same arc turned to put its middle at 45°, from 15° turning 60°, in a view that draws y twice as long as
            // x. The middle of the dimension arc, (30 cos 45°, 30 sin 45°) m, is at (71.2132, 7.5736) on the device.
            // Outward is (cos 45°, sin 45°) in the scene, (0.7071, -1.4142) through the view and (0.4472, -0.8944) as a
            // unit. 2 px along it the anchor is at (72.1076, 5.7847), off the arc and away from the centre. The tangent
            // at the middle runs up and left, so the text is turned to read down and right, at -π/4; outward is up as it
            // reads, so its box's bottom centre stands on the anchor.
            ViewTransform view = new ViewTransform(1, 2, new Point2(0, 0), new Size(100, 100), 96);
            IReadOnlyList<Primitive> parts = Make(startAngle: Math.PI / 12).Parts(view);

            Assert.Equal(6, parts.Count);
            DrawingLabel text = Assert.IsType<DrawingLabel>(parts[5]);
            double lift = 2 / Math.Sqrt(5);
            Near(50 + 30 * Math.Cos(Math.PI / 4) + lift, 50 - 60 * Math.Cos(Math.PI / 4) - 2 * lift, text.Anchor, 2);
            Assert.Equal(-Math.PI / 4, text.Angle, 9);
            Assert.Equal(LabelAlignment.BottomCentre, text.Alignment);
        }

        [Fact]
        public void An_arc_dimension_under_an_exaggeration_lays_its_ticks_along_the_device_tangent()
        {
            // The same view and arc. At the first end, 15°, the dimension arc's end is (30 cos 15°, 30 sin 15°) m, at
            // (78.9778, 34.4709) on the device. Its tangent is (-sin 15°, cos 15°) in the scene, (-0.258819, -1.931852)
            // through the view, 1.949112 long: as a unit on the device, u = (-0.132788, -0.991144). Turned a quarter turn
            // anticlockwise on the screen, v = (uy, -ux), so the tick reaches 4(u + v) = (-4.495730, -3.433425) each way
            // from the end: from (83.4735, 37.9043) to (74.4820, 31.0374). It follows the device's tangent, the steeper
            // one: along the scene's, it would lie (-4.8990, -2.8284) from the end instead.
            ViewTransform view = new ViewTransform(1, 2, new Point2(0, 0), new Size(100, 100), 96);
            Polyline tick = Assert.IsType<Polyline>(Make(startAngle: Math.PI / 12).Parts(view)[3]);

            double tx = -Math.Sin(Math.PI / 12), ty = -2 * Math.Cos(Math.PI / 12);
            double span = Math.Sqrt(tx * tx + ty * ty), ux = tx / span, uy = ty / span;
            double across = 4 * (ux + uy), down = 4 * (uy - ux);
            Near(50 + 30 * Math.Cos(Math.PI / 12) - across, 50 - 60 * Math.Sin(Math.PI / 12) - down, tick.Points[0], 2);
            Near(50 + 30 * Math.Cos(Math.PI / 12) + across, 50 - 60 * Math.Sin(Math.PI / 12) + down, tick.Points[1], 2);
        }

        [Fact]
        public void An_arc_dimension_is_drawn_with_its_arc_ticks_and_text()
        {
            // The arc with its text at 12 DIP. The renderer leaves out a label under 10 DIP (SceneRenderer.LeastLabelDip),
            // so TheArc's text, at 8, would draw nothing; a text's size moves no other part.
            ArcDimension arc = Make(size: 12);
            using (var renderer = new SceneRenderer(Palette))
            using (Bitmap picture = SceneRendererTests.Draw(Scene(arc), View(), renderer))
            {
                // The arc is drawn at radius 30: inked at its middle, (80, 50). Inside it the paper shows at (75, 50)
                // and (60, 50): the measured arc is not drawn, and the text stands outside.
                Assert.True(Inked(picture, 80, 50), "Pixel (80, 50), on the arc, is " + picture.GetPixel(80, 50) + ".");
                Assert.True(Near(picture.GetPixel(75, 50), Paper), "Pixel (75, 50), inside the arc, is " + picture.GetPixel(75, 50) + ".");
                Assert.True(Near(picture.GetPixel(60, 50), Paper), "Pixel (60, 50), inside the arc, is " + picture.GetPixel(60, 50) + ".");
                Assert.True(Near(picture.GetPixel(78, 50), Paper), "Pixel (78, 50), inside the arc, is " + picture.GetPixel(78, 50) + ".");

                // The extension lines: each runs from radius 22 to 36 at ±30°, so each passes through the centre of
                // (71, 62) and of (71, 37), at radius 25. The first starts 2 px off the object, at (69.05, 61): the paper
                // shows 3 px short of it, at (66, 59).
                Assert.True(Inked(picture, 71, 62), "Pixel (71, 62), on an extension line, is " + picture.GetPixel(71, 62) + ".");
                Assert.True(Inked(picture, 71, 37), "Pixel (71, 37), on an extension line, is " + picture.GetPixel(71, 37) + ".");
                Assert.True(Near(picture.GetPixel(66, 59), Paper), "Pixel (66, 59), in the gap off the object, is " + picture.GetPixel(66, 59) + ".");

                // A tick passes through each end of the arc, (50 + 30 cos 30°, 65) and (50 + 30 cos 30°, 35).
                Assert.True(Inked(picture, 76, 65), "Pixel (76, 65), on a tick at the arc's first end, is " + picture.GetPixel(76, 65) + ".");
                Assert.True(Inked(picture, 76, 35), "Pixel (76, 35), on a tick at the arc's last end, is " + picture.GetPixel(76, 35) + ".");

                // Off the arc each tick is on its own. At the last end the tangent points up and left on the screen, so
                // the tick rises to the left: 3 px along it from the end is (71.88, 33.90), inked, where one falling the
                // other way would lie 4 px off, at (77.08, 30.90), the paper. At the first end the tick runs down, 3 px
                // along it (74.88, 60.90).
                Assert.True(Inked(picture, 71, 33), "Pixel (71, 33), on the tick past the arc's last end, is " + picture.GetPixel(71, 33) + ".");
                Assert.True(Near(picture.GetPixel(77, 30), Paper), "Pixel (77, 30), off the ticks, is " + picture.GetPixel(77, 30) + ".");
                Assert.True(Inked(picture, 74, 60), "Pixel (74, 60), on the tick past the arc's first end, is " + picture.GetPixel(74, 60) + ".");

                // The text, "60", hangs outward from its anchor at (82, 50), reading upward, 12 px to the em: its digits
                // tint pixels from x = 87 to 95 and y = 43 to 57, each an antialiased stroke that need not ink a pixel
                // half. Hung inward from its anchor instead, nothing from (83, 44) to (95, 56) is tinted. Inside the
                // arc, from (64, 44) to (77, 56), the paper shows untouched: no line, tick or text is drawn there.
                int inside = 0, outside = 0;
                for (int x = 64; x <= 95; x++)
                {
                    for (int y = 44; y <= 56; y++)
                    {
                        if (!Tinted(picture, x, y)) continue;
                        if (x <= 77) inside++;
                        else if (x >= 83) outside++;
                    }
                }

                Assert.Equal(0, inside);
                Assert.True(outside >= 6, outside + " pixels from (83, 44) to (95, 56) are tinted: the text is not drawn outside the arc.");
            }
        }

        [Fact]
        public void An_arc_dimension_is_picked_on_its_arc_and_its_text()
        {
            ViewTransform view = View();
            Scene scene = Scene(TheArc());

            // The arc's middle, (80, 50); the text 5 px out from its anchor, at (87, 50), inside its box; and (65, 50),
            // between the measured arc and the dimension arc, 5 px from the first and 15 from the second: nothing.
            Assert.Same(scene.Layers[0].Primitives[0], HitTesting.Pick(scene, view, new Point2(30, 0), 3, HitTestingTests.Box));
            Assert.Same(scene.Layers[0].Primitives[0], HitTesting.Pick(scene, view, new Point2(37, 0), 3, HitTestingTests.Box));
            Assert.Null(HitTesting.Pick(scene, view, new Point2(15, 0), 3, HitTestingTests.Box));
            Assert.Equal(0, HitTesting.Distance(TheArc(), view, new Point2(30, 0), HitTestingTests.Box));
        }

        [Fact]
        public void An_arc_dimension_reaches_past_its_bounds_by_its_lines_or_its_text()
        {
            // The every-kind sample, "LAP = 600", its capitals 12 DIP: held to a box 9 characters 1.5 em wide and 1.5 em
            // tall, sqrt(162^2 + 18^2) over the capitals' share of the em from its anchor, and the halo's 2 DIP, and 2 DIP more for its anchor's lift off the
            // arc's middle. That is past the 6.5 DIP its lines reach. A DIP is 1 px at 96 DPI and 1.5 at 144.
            ArcDimension sample = KindSamples.All(SizeUnit.Device, new Point2(0, 0)).OfType<ArcDimension>().Single();
            Assert.Equal(Math.Sqrt(26568) / Label.CapHeightPerEm + 4, sample.DeviceReach(View()), 9);
            Assert.Equal(1.5 * (Math.Sqrt(26568) / Label.CapHeightPerEm + 4), sample.DeviceReach(new ViewTransform(1, 1, new Point2(0, 0), new Size(100, 100), 144)), 9);

            // "1" at 1 DIP to the em reaches sqrt(1.5^2 + 1.5^2) + 4, under the lines: an extension line's 6 DIP past the arc
            // and half its 1 DIP, 6.5.
            ArcDimension small = Make(text: "1", size: Label.CapHeightPerEm);
            Assert.Equal(6.5, small.DeviceReach(View()), 9);
            Assert.Equal(9.75, small.DeviceReach(new ViewTransform(1, 1, new Point2(0, 0), new Size(100, 100), 144)), 9);
        }

        [Fact]
        public void An_arc_dimension_past_the_scene_s_edge_is_laid_out_as_nothing()
        {
            // Arcs on the scene's edge take a dimension, but their overshoots and ticks would pass it: nothing is laid out.
            Assert.Empty(Make(centre: P(0, 1e9 - 1), startAngle: 0).Parts(View()));

            // An arc a billion metres round, its middle on the edge though its ends are 500 m short of it: its text
            // stands 2 px out from the middle, so nothing is laid out there either, and not a text past the edge.
            ArcDimension wide = new ArcDimension(Pile, P(0, 0), 1e9, Math.PI / 2 - 1e-3, 2e-3, 0, "60", 8, SizeUnit.Device, Role);
            Assert.True(wide.Bounds.MaxY == 1e9 && wide.Bounds.MaxX < 1e6, "The arc's middle is on the edge and its ends are not.");
            Assert.Empty(wide.Parts(View()));

            // Zoomed out to 1e-9 pixels a metre, 6 DIP are more metres than the scene holds (#1208 gate, MUST-1): the
            // dimension lays out nothing, draws without a throw, and is picked nowhere.
            var far = new ViewTransform(1e-9, 1, new Point2(0, 0), new Size(100, 100), 96);
            ArcDimension arc = TheArc();
            Assert.Empty(arc.Parts(far));
            using (var renderer = new SceneRenderer(Palette))
            using (Bitmap picture = SceneRendererTests.Draw(Scene(arc), far, renderer))
            {
                Assert.False(Inked(picture, 50, 50));
            }

            Assert.Equal(double.PositiveInfinity, HitTesting.Distance(arc, far, new Point2(30, 0), HitTestingTests.Box));
        }

        private static Point2 P(double x, double y) => new Point2(x, y);

        // 100 by 100 pixels at 96 DPI, a metre a pixel, centred on (0, 0): world (x, y) lands on pixel (50 + x, 50 - y).
        private static ViewTransform View() => new ViewTransform(1, 1, new Point2(0, 0), new Size(100, 100), 96);

        // The arc dimension: the arc ±30° at radius 20 round the origin, its dimension arc at radius 30 and its text
        // outside that. So the dimension arc is inked from (76, 65) through (80, 50) to (76, 35).
        private static ArcDimension TheArc() => Make();

        // An arc dimension of the pile: "60" at 8 DIP, its dimension arc 10 m outside a 20 m arc, unless given otherwise.
        private static ArcDimension Make(Point2? centre = null, double radius = 20, double startAngle = -Math.PI / 6,
                                         double sweepAngle = Math.PI / 3, double offset = 10, string text = "60", double size = 8,
                                         SizeUnit unit = SizeUnit.Device, string role = Role)
            => new ArcDimension(Pile, centre ?? P(0, 0), radius, startAngle, sweepAngle, offset, text, size, unit, role);

        private static Scene Scene(params Primitive[] shapes)
            => new Scene(new Point2(0, 0), new[] { new Layer("one", Role, shapes, 0) }, 1, "v1");

        // Whether two layouts agree: as many parts, each of the other's kind, standing for the same entity and, for a
        // line, at the same points, for an arc, the same arc and stroke, and for the text, at the same anchor.
        private static void SameParts(IReadOnlyList<Primitive> ours, IReadOnlyList<Primitive> theirs)
        {
            Assert.Equal(theirs.Count, ours.Count);
            for (int i = 0; i < ours.Count; i++)
            {
                Assert.Equal(theirs[i].GetType(), ours[i].GetType());
                Assert.Equal(theirs[i].Entity, ours[i].Entity);
                switch (ours[i])
                {
                    case Polyline line:
                        Assert.Equal(((Polyline)theirs[i]).Points, line.Points);
                        break;
                    case Arc arc:
                        Arc other = (Arc)theirs[i];
                        Assert.Equal(other.Centre, arc.Centre);
                        Assert.Equal(other.Radius, arc.Radius);
                        Assert.Equal(other.StartAngle, arc.StartAngle);
                        Assert.Equal(other.SweepAngle, arc.SweepAngle);
                        Assert.Equal(other.Stroke, arc.Stroke);
                        break;
                    case DrawingLabel label:
                        Assert.Equal(((DrawingLabel)theirs[i]).Anchor, label.Anchor);
                        break;
                }
            }
        }

        // A world point on the device, each coordinate within 1e-9 of (x, y): a metre a pixel either way, unless the view
        // draws y `exaggeration` times as long.
        private static void Near(double x, double y, Point2 world, double exaggeration = 1)
            => Assert.True(Math.Abs(x - (50 + world.X)) <= 1e-9 && Math.Abs(y - (50 - exaggeration * world.Y)) <= 1e-9,
                           "Expected (" + x + ", " + y + "), got (" + (50 + world.X) + ", " + (50 - exaggeration * world.Y) + ").");

        // Inked over half: the pixel's green is at most 135, halfway between the ink's 20 and the paper's 249.
        private static bool Inked(Bitmap picture, int x, int y) => picture.GetPixel(x, y).G <= 135;

        // Off the paper at all, by more than a twentieth of the ink: an antialiased text's stroke. A halo is drawn in
        // the paper's own colour, so it tints nothing.
        private static bool Tinted(Bitmap picture, int x, int y) => picture.GetPixel(x, y).G < 240;

        // The folder's colour tolerance, each channel within 2 of the other's.
        private static bool Near(Color a, Color b) => Math.Abs(a.R - b.R) <= 2 && Math.Abs(a.G - b.G) <= 2 && Math.Abs(a.B - b.B) <= 2;
    }
}
