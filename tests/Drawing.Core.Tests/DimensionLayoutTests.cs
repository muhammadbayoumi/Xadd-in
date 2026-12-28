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
    /// A dimension laid out as the parts the drawing core draws (#141 phase 2, D3): <see cref="DimensionLayout.Parts"/>
    /// turns a dimension's values and a view into extension lines, the dimension line, two ticks, an optional leader
    /// and the text with a halo, standing beside the line on its side (#1328 part a1). Every number is worked out by hand
    /// and typed, never taken from the layout's formulas, so a length that is not kept on the device, a tick turned the
    /// other way or a text that reads upside down fails.
    /// </summary>
    public class DimensionLayoutTests
    {
        private static readonly EntityRef Pile = new EntityRef("pile", "P1");
        private const string Role = "drawing.annotation";

        private static Point2 P(double x, double y) => new Point2(x, y);

        // 400 by 300 pixels centred on (0, 0). The view's centre and size change no part.
        private static ViewTransform View(double scale, double ve = 1, double dpi = 96)
            => new ViewTransform(scale, ve, new Point2(0, 0), new Size(400, 300), dpi);

        // The parts of a dimension of the pile, "2000" at 12 DIP, its text beside the line, above it, unless `textAt` is given.
        private static IReadOnlyList<Primitive> Parts(Point2 from, Point2 to, double offset, ViewTransform view,
                                                      Point2? textAt = null)
            => DimensionLayout.Parts(Pile, from, to, offset, "2000", 12, SizeUnit.Device, textAt, DimensionTextSide.Above, Role, view);

        [Fact]
        public void A_dimension_with_an_offset_lays_out_extension_lines_a_line_ticks_and_its_text()
        {
            // 2 m across at 50 px a metre is 100 px. The offset of -1 m puts the dimension line a metre below the
            // object: on the right of from -> to, whose left is up. Each extension line starts 2 px (0.04 m) off the
            // object and runs 6 px (0.12 m) past the dimension line. A tick reaches 4 px (0.08 m) along each axis of
            // the line, so it rises to the right. The text stands 2 px (0.04 m) above the line's middle, its box's bottom
            // centre on that anchor: it reads left to right, so "above" is over the line.
            IReadOnlyList<Primitive> parts = Parts(P(0, 0), P(2, 0), -1, View(50));

            Are(parts, Pile,
                line => Line(line, P(0, -0.04), P(0, -1.12), 1),
                line => Line(line, P(2, -0.04), P(2, -1.12), 1),
                line => Line(line, P(0, -1), P(2, -1), 1),
                line => Line(line, P(-0.08, -1.08), P(0.08, -0.92), 1.6),
                line => Line(line, P(1.92, -1.08), P(2.08, -0.92), 1.6),
                text => Text(text, P(1, -0.96), LabelAlignment.BottomCentre, 0));
        }

        [Fact]
        public void Under_an_exaggeration_lengths_on_the_device_keep_their_size()
        {
            // At an exaggeration of 0.5 a metre up is 25 px, half of one across. So the 2 px gap is 0.08 m up, the 6 px
            // overshoot 0.24 m and a tick's 4 px 0.16 m; across, nothing changes. The text's 2 px off the line is 0.08 m up.
            IReadOnlyList<Primitive> parts = Parts(P(0, 0), P(2, 0), -1, View(50, ve: 0.5));

            Are(parts, Pile,
                line => Line(line, P(0, -0.08), P(0, -1.24), 1),
                line => Line(line, P(2, -0.08), P(2, -1.24), 1),
                line => Line(line, P(0, -1), P(2, -1), 1),
                line => Line(line, P(-0.08, -1.16), P(0.08, -0.84), 1.6),
                line => Line(line, P(1.92, -1.16), P(2.08, -0.84), 1.6),
                text => Text(text, P(1, -0.92), LabelAlignment.BottomCentre, 0));
        }

        [Fact]
        public void At_150_percent_the_lengths_grow_with_the_dpi()
        {
            // At 144 DPI a DIP is 1.5 px: the gap is 3 px (0.06 m), the overshoot 9 px (0.18 m) and a tick's reach 6 px
            // (0.12 m). The text's 2 DIP off the line is 3 px (0.06 m). The strokes keep their width in DIP, 1 and 1.6,
            // which the renderer scales.
            IReadOnlyList<Primitive> parts = Parts(P(0, 0), P(2, 0), -1, View(50, dpi: 144));

            Are(parts, Pile,
                line => Line(line, P(0, -0.06), P(0, -1.18), 1),
                line => Line(line, P(2, -0.06), P(2, -1.18), 1),
                line => Line(line, P(0, -1), P(2, -1), 1),
                line => Line(line, P(-0.12, -1.12), P(0.12, -0.88), 1.6),
                line => Line(line, P(1.88, -1.12), P(2.12, -0.88), 1.6),
                text => Text(text, P(1, -0.94), LabelAlignment.BottomCentre, 0));
        }

        [Fact]
        public void A_vertical_dimension_reads_from_below_whichever_way_it_is_given()
        {
            // Up from (0, 0), the offset of 0.5 m puts the dimension line half a metre to the left, and the line's
            // angle is π/2: it reads from below as it is. Given the other way round, the line's angle is -π/2, which
            // is turned by π, and the line lies half a metre to the left of that way round, at x = 0.5.
            // Both read from below, so "above" is the line's left on the device: the text's anchor is 2 px (0.04 m)
            // left of the line, whichever way round the dimension is given.
            IReadOnlyList<Primitive> up = Parts(P(0, 0), P(0, 3), 0.5, View(50));

            Are(up, Pile,
                line => Line(line, P(-0.04, 0), P(-0.62, 0), 1),
                line => Line(line, P(-0.04, 3), P(-0.62, 3), 1),
                line => Line(line, P(-0.5, 0), P(-0.5, 3), 1),
                line => Line(line, P(-0.42, -0.08), P(-0.58, 0.08), 1.6),
                line => Line(line, P(-0.42, 2.92), P(-0.58, 3.08), 1.6),
                text => Text(text, P(-0.54, 1.5), LabelAlignment.BottomCentre, Math.PI / 2));

            IReadOnlyList<Primitive> down = Parts(P(0, 3), P(0, 0), 0.5, View(50));

            Are(down, Pile,
                IsLine, IsLine,
                line => Line(line, P(0.5, 3), P(0.5, 0), 1),
                IsLine, IsLine,
                text => Text(text, P(0.46, 1.5), LabelAlignment.BottomCentre, Math.PI / 2));
        }

        [Fact]
        public void Text_is_turned_so_it_never_reads_upside_down()
        {
            // The lines' own angles are π, -3π/4, 3π/4 and π/4. The first three are turned by π, to 0, π/4 and -π/4;
            // the last reads as it is.
            var cases = new[]
            {
                (from: P(2, 0), to: P(0, 0), angle: 0.0),
                (from: P(0, 0), to: P(-1, -1), angle: Math.PI / 4),
                (from: P(0, 0), to: P(-1, 1), angle: -Math.PI / 4),
                (from: P(0, 0), to: P(1, 1), angle: Math.PI / 4),
            };

            foreach (var (from, to, angle) in cases)
            {
                IReadOnlyList<Primitive> parts = Parts(from, to, 0, View(50));

                Are(parts, Pile, IsLine, IsLine, IsLine, text => Angle(text, angle));
            }
        }

        [Fact]
        public void A_dimension_on_its_object_has_no_extension_lines()
        {
            // With no offset the dimension line lies on the object from (0, 0) to (2, 0): there is nothing for an
            // extension line to run to, so none is laid out, and the ticks stand on the object. The text stands 2 px
            // (0.04 m) above the line, clear of the object.
            IReadOnlyList<Primitive> parts = Parts(P(0, 0), P(2, 0), 0, View(50));

            Are(parts, Pile,
                line => Line(line, P(0, 0), P(2, 0), 1),
                line => Line(line, P(-0.08, -0.08), P(0.08, 0.08), 1.6),
                line => Line(line, P(1.92, -0.08), P(2.08, 0.08), 1.6),
                text => Text(text, P(1, 0.04), LabelAlignment.BottomCentre, 0));
        }

        [Fact]
        public void An_extension_line_no_longer_than_its_gap_is_left_out()
        {
            // At 50 px a metre an offset of 0.03 m is an extension line 1.5 px long, and one of 0.04 m exactly 2 px:
            // neither is longer than its gap, so both are left out and the dimension line comes first. At 0.05 m it is
            // 2.5 px: it runs from 2 px (0.04 m) off the object to 6 px (0.12 m) past the dimension line at 0.05 m.
            Are(Parts(P(0, 0), P(2, 0), 0.03, View(50)), Pile,
                line => Line(line, P(0, 0.03), P(2, 0.03), 1), IsLine, IsLine, IsText);
            Are(Parts(P(0, 0), P(2, 0), 0.04, View(50)), Pile,
                line => Line(line, P(0, 0.04), P(2, 0.04), 1), IsLine, IsLine, IsText);
            Are(Parts(P(0, 0), P(2, 0), 0.05, View(50)), Pile,
                line => Line(line, P(0, 0.04), P(0, 0.17), 1), IsLine, IsLine, IsLine, IsLine, IsText);
        }

        [Fact]
        public void Text_placed_away_hangs_level_over_a_leader_from_the_line_s_middle()
        {
            // A dimension 0.1 m across is 5 px, so the second tick stands at 0.1 m and the middle of the line is at
            // x = 0.05. The text placed half a metre up hangs from its anchor, level, over a leader from the middle of
            // the line. Placed on that middle itself, there is nothing to lead to.
            Are(Parts(P(0, 0), P(0.1, 0), 0, View(50), textAt: P(0.05, 0.5)), Pile,
                line => Line(line, P(0, 0), P(0.1, 0), 1),
                line => Line(line, P(-0.08, -0.08), P(0.08, 0.08), 1.6),
                line => Line(line, P(0.02, -0.08), P(0.18, 0.08), 1.6),
                line => Line(line, P(0.05, 0), P(0.05, 0.5), 1),
                text => Text(text, P(0.05, 0.5), LabelAlignment.BottomCentre, 0));

            Are(Parts(P(0, 0), P(0.1, 0), 0, View(50), textAt: P(0.05, 0)), Pile,
                line => Line(line, P(0, 0), P(0.1, 0), 1),
                line => Line(line, P(-0.08, -0.08), P(0.08, 0.08), 1.6),
                line => Line(line, P(0.02, -0.08), P(0.18, 0.08), 1.6),
                text => Text(text, P(0.05, 0), LabelAlignment.BottomCentre, 0));
        }

        /// <summary>
        /// A leader that comes down on its text ends over the capitals, not through them (#2520): over the baseline by the
        /// letters' 12 px, the descent under it, 514 to the capitals' 1434 units, and the 2 px band.
        /// </summary>
        [Fact]
        public void A_leader_from_above_ends_over_its_text()
        {
            double top = -0.5 + (12 * (1 + 514 / 1434.0) + 2) / 50;
            Are(Parts(P(0, 0), P(0.1, 0), 0, View(50), textAt: P(0.05, -0.5)), Pile, IsLine, IsLine, IsLine,
                line => Line(line, P(0.05, 0), P(0.05, top), 1),
                text => Text(text, P(0.05, -0.5), LabelAlignment.BottomCentre, 0));

            // Aslant, it keeps its direction.
            Are(Parts(P(0, 0), P(0.1, 0), 0, View(50), textAt: P(0.55, -0.5)), Pile, IsLine, IsLine, IsLine,
                line => Line(line, P(0.05, 0), P(0.05 - top, top), 1), IsText);

            // With its text just under the line there is no room for one: it would run through the letters.
            Are(Parts(P(0, 0), P(0.1, 0), 0, View(50), textAt: P(0.05, -0.1)), Pile, IsLine, IsLine, IsLine, IsText);

            // Twice as tall as wide, the letters are half as high in the scene.
            Are(Parts(P(0, 0), P(0.1, 0), 0, View(50, ve: 2), textAt: P(0.05, -0.5)), Pile, IsLine, IsLine, IsLine,
                line => Line(line, P(0.05, 0), P(0.05, -0.5 + (top + 0.5) / 2), 1), IsText);
        }

        /// <summary>A break of 20 px in a line of 100 px leaves 40 px, 0.8 m, at each end, with the text centred between them (#2520).</summary>
        [Fact]
        public void A_break_leaves_the_line_in_two_pieces_with_the_text_between()
        {
            Are(Broken(P(2, 0), 20), Pile, line => Line(line, P(0, 0), P(0.8, 0), 1), line => Line(line, P(1.2, 0), P(2, 0), 1),
                IsLine, IsLine, text => Text(text, P(1, 0), LabelAlignment.Centre, 0));
            // Up a page the text turns with the line, and a break as long as the line leaves the ticks and the text.
            Are(Broken(P(0, 2), 20), Pile, line => Line(line, P(0, 0), P(0, 0.8), 1), line => Line(line, P(0, 1.2), P(0, 2), 1),
                IsLine, IsLine, text => Text(text, P(0, 1), LabelAlignment.Centre, Math.PI / 2));
            // Twice as tall as wide, that line is 200 px long and its pieces 90 px.
            Are(Broken(P(0, 2), 20, ve: 2), Pile, line => Line(line, P(0, 0), P(0, 0.9), 1), line => Line(line, P(0, 1.1), P(0, 2), 1),
                IsLine, IsLine, IsText);
            Are(Broken(P(2, 0), 100), Pile, IsLine, IsLine, text => Text(text, P(1, 0), LabelAlignment.Centre, 0));
        }

        private static IReadOnlyList<Primitive> Broken(Point2 to, double lineBreak, double ve = 1) =>
            new Dimension(Pile, P(0, 0), to, 0, "2000", 12, SizeUnit.Device, null, Role, lineBreak: lineBreak).Parts(View(50, ve: ve));

        [Fact]
        public void A_break_is_refused_below_0_and_with_a_text_placed_away()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Broken(P(2, 0), -1));
            Assert.ThrowsAny<ArgumentException>(() => Broken(P(2, 0), double.NaN));
            Assert.Throws<ArgumentException>(() => new Dimension(Pile, P(0, 0), P(2, 0), 0, "2000", 12, SizeUnit.Device, P(1, 1), Role, lineBreak: 5));
        }

        [Fact]
        public void A_slanted_dimension_under_an_exaggeration_keeps_its_extension_lines_square_to_it_in_the_scene()
        {
            // At an exaggeration of 2 the offset of 1 m along (-1, 1) / √2 is (-35.36, -70.71) px on the device: 79.06
            // px long, and twice as steep as in the scene. The extension line is measured along it there and turned
            // back, so its 2 px gap and 6 px overshoot keep it on that diagonal, square to the dimension in the scene.
            IReadOnlyList<Primitive> parts = Parts(P(0, 0), P(1, 1), 1, View(50, ve: 2));

            Are(parts, Pile,
                line => Line(line, P(-0.017888544, 0.017888544), P(-0.760772413, 0.760772413), 1, 1e-8),
                IsLine, IsLine,
                // The tick at a = (-0.7071, 0.7071) is 45° to the line on the device, not in the scene: the line runs
                // (50, -100) px, so u = (0.4472, -0.8944), v = (-0.8944, -0.4472), and 4 px of u + v is (-1.7889, -5.3666) px,
                // which is (-0.035777, 0.053666) m (the #1150 gate's hand-worked numbers).
                line => Line(line, P(-0.671329694, 0.653441150), P(-0.742883869, 0.760772413), 1.6, 1e-8),
                IsLine, IsText);
        }

        [Fact]
        public void Grid_coordinates_keep_their_millimetres()
        {
            // A clear spacing of 75 mm at 1000 px a metre is 75 px, at grid coordinates: 2.7 million metres out, where
            // a double steps 4.7e-10 m and a float a quarter of a metre. A tick's 4 px are 4 mm along each axis, and
            // the text stands 2 px (2 mm) above the line's middle, halfway between the two points.
            var from = new Point2(2_700_100.125, 1_234_050.25);
            var to = new Point2(2_700_100.2, 1_234_050.25);
            IReadOnlyList<Primitive> parts = Parts(from, to, 0, View(1000));

            Are(parts, Pile,
                line => Line(line, from, to, 1, 1e-8),
                line => Line(line, P(2_700_100.121, 1_234_050.246), P(2_700_100.129, 1_234_050.254), 1.6, 1e-8),
                IsLine,
                text => Text(text, P(2_700_100.1625, 1_234_050.252), LabelAlignment.BottomCentre, 0, 1e-8));
        }

        [Fact]
        public void Every_part_carries_the_entity_even_an_empty_one()
        {
            // Case 1 for an empty entity: drawing only, and every part says so.
            IReadOnlyList<Primitive> parts = DimensionLayout.Parts(default(EntityRef), P(0, 0), P(2, 0), -1, "2000", 12,
                                                                   SizeUnit.Device, null, DimensionTextSide.Above, Role, View(50));

            Are(parts, default(EntityRef), IsLine, IsLine, IsLine, IsLine, IsLine, IsText);
            Assert.All(parts, part => Assert.True(part.Entity.IsEmpty));
        }

        [Fact]
        public void The_parts_cannot_be_changed()
        {
            // Case 1's parts, in a collection nothing can be added to.
            IReadOnlyList<Primitive> parts = Parts(P(0, 0), P(2, 0), -1, View(50));

            Are(parts, Pile, IsLine, IsLine, IsLine, IsLine, IsLine, IsText);
            Assert.Throws<NotSupportedException>(() => ((IList<Primitive>)parts).Add(parts[0]));
        }

        [Fact]
        public void Every_part_takes_the_text_size_unit_and_role_it_is_given()
        {
            // Not the text, size, unit and role the other cases share, so a part that kept one of them by its own shows
            // here: the leader's stroke and the text's among them.
            IReadOnlyList<Primitive> parts = DimensionLayout.Parts(Pile, P(0, 0), P(0.1, 0), 0, "3 500", 9,
                                                                   SizeUnit.Paper, P(0.05, 0.5),
                                                                   DimensionTextSide.Above, "drawing.structure", View(50));

            Are(parts, Pile, IsLine, IsLine, IsLine, IsLine, IsText);
            Assert.All(parts.Take(4), part => Assert.Equal("drawing.structure", ((Polyline)part).Stroke.Role));
            DrawingLabel text = (DrawingLabel)parts[4];
            Assert.Equal("3 500", text.Text);
            Assert.Equal(9, text.Size);
            Assert.Equal(SizeUnit.Paper, text.Unit);
            Assert.Equal("drawing.structure", text.Role);
        }

        // The parts as expected: as many as the inspectors, each in that order and of the kind its inspector asks for,
        // and each standing for `entity`.
        private static void Are(IReadOnlyList<Primitive> parts, EntityRef entity, params Action<Primitive>[] expected)
        {
            Assert.Collection(parts, expected);
            Assert.All(parts, part => Assert.Equal(entity, part.Entity));
        }

        private static void IsLine(Primitive part) => Assert.IsType<Polyline>(part);

        private static void IsText(Primitive part) => Assert.IsType<DrawingLabel>(part);

        // A line of the dimension: open, with exactly the two expected points, each coordinate within `tolerance`, and
        // a solid stroke `width` DIP wide in the annotation's role.
        private static void Line(Primitive part, Point2 from, Point2 to, double width, double tolerance = 1e-9)
        {
            var line = Assert.IsType<Polyline>(part);
            Assert.False(line.Closed);
            Assert.Equal(2, line.Points.Count);
            Near(from, line.Points[0], tolerance);
            Near(to, line.Points[1], tolerance);
            Assert.Equal(Role, line.Stroke.Role);
            Assert.Equal(LineKind.Solid, line.Stroke.Kind);
            Assert.Equal(width, line.Stroke.Width);
            Assert.Equal(SizeUnit.Device, line.Stroke.Unit);
        }

        // The dimension's text: over a halo, at the expected anchor, each coordinate within `tolerance`, and with the
        // expected alignment and angle.
        private static void Text(Primitive part, Point2 anchor, LabelAlignment alignment, double angle,
                                 double tolerance = 1e-9)
        {
            var text = Assert.IsType<DrawingLabel>(part);
            Near(anchor, text.Anchor, tolerance);
            Assert.Equal("2000", text.Text);
            Assert.Equal(12, text.Size);
            Assert.Equal(SizeUnit.Device, text.Unit);
            Assert.Equal(Role, text.Role);
            Assert.Equal(alignment, text.Alignment);
            Near(angle, text.Angle);
            Assert.True(text.Halo);
        }

        // The text's angle alone.
        private static void Angle(Primitive part, double angle) => Near(angle, Assert.IsType<DrawingLabel>(part).Angle);

        // An angle in radians, equal to within 1e-12: a turn by π leaves a rounding.
        private static void Near(double expected, double actual)
            => Assert.True(Math.Abs(expected - actual) <= 1e-12, "The angle is " + actual + ", not " + expected + ".");

        private static void Near(Point2 expected, Point2 actual, double tolerance)
            => Assert.True(Math.Abs(expected.X - actual.X) <= tolerance && Math.Abs(expected.Y - actual.Y) <= tolerance,
                           "Expected " + expected + ", within " + tolerance + " of it; got " + actual + ".");
    }
}
