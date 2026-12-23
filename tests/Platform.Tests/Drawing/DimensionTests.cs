using System;
using System.Collections.Generic;
using System.Drawing;
using System.Xml;
using mbi.platform;
using mbi.platform.drawing;
using Xunit;
using DrawingLabel = mbi.platform.drawing.Label;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// A dimension (#141 phase 2, D3): the distance from one point to another, shown on a line offset from them, drawn,
    /// picked and pictured through the parts <see cref="DimensionLayout"/> lays out. Each test reads the pixels a scene
    /// draws into an off-screen bitmap, as <see cref="SceneRendererTests"/> does, or the text of a picture, or the shape
    /// a point picks, so a dimension drawn without its line, an extension line, a tick or its text, one highlighted in
    /// part, one that cannot be picked on its line or its text, and one culled while it shows all fail.
    /// </summary>
    public class DimensionTests
    {
        private static readonly EntityRef Pile = new EntityRef("pile", "P1");
        private const string Role = "drawing.annotation";

        private static readonly Color Paper = Color.FromArgb(250, 249, 245);
        private static readonly Color Ink = Color.FromArgb(20, 20, 19);
        private static readonly Color Selected = Color.FromArgb(174, 86, 48);

        private static readonly DrawingPalette Palette = new DrawingPalette(Paper, Ink, Selected, new Dictionary<string, Color>
        {
            [Role] = Ink,
        });

        [Fact]
        public void A_dimension_keeps_what_it_is_given_and_lays_out_its_parts()
        {
            ViewTransform view = View();
            Dimension dimension = TheDimension();

            Assert.Equal(Pile, dimension.Entity);
            Assert.Equal(new Point2(-40, 0), dimension.From);
            Assert.Equal(new Point2(40, 0), dimension.To);
            Assert.Equal(-20.0, dimension.Offset);
            Assert.Equal("80", dimension.Text);
            Assert.Equal(14.0, dimension.Size);
            Assert.Equal(SizeUnit.Device, dimension.Unit);
            Assert.Null(dimension.TextAt);
            Assert.Equal(DimensionTextSide.Above, dimension.TextSide);
            Assert.Equal(Role, dimension.Role);

            // The parts are the layout's for the same values: two extension lines, the line, two ticks and the text.
            IReadOnlyList<Primitive> parts = dimension.Parts(view);
            Assert.Equal(6, parts.Count);
            SameParts(parts, DimensionLayout.Parts(Pile, new Point2(-40, 0), new Point2(40, 0), -20, "80", 14, SizeUnit.Device, null,
                                                   DimensionTextSide.Above, Role, view));

            // The text placed away is kept where it was put, a leader among its parts.
            Dimension away = new Dimension(Pile, new Point2(-40, 0), new Point2(40, 0), -20, "80", 14, SizeUnit.Device, new Point2(0, 30), Role);
            Assert.True(away.TextAt.HasValue, "TextAt is not given.");
            Assert.Equal(new Point2(0, 30), away.TextAt.Value);
            IReadOnlyList<Primitive> led = away.Parts(view);
            Assert.Equal(7, led.Count);
            SameParts(led, DimensionLayout.Parts(Pile, new Point2(-40, 0), new Point2(40, 0), -20, "80", 14, SizeUnit.Device, new Point2(0, 30),
                                                 DimensionTextSide.Above, Role, view));
        }

        [Fact]
        public void A_dimension_refuses_what_it_cannot_draw()
        {
            // Each refusal names its argument. An argument that is the same, blank or null is an ArgumentException, one out
            // of range an ArgumentOutOfRangeException; Assert.Throws asks for the exact kind, so neither stands in for the other.
            ArgumentException same = Assert.Throws<ArgumentException>(() => Make(P(0, 0), P(0, 0)));
            Assert.Equal("to", same.ParamName);
            Assert.StartsWith("A dimension's two ends are different points.", same.Message);

            // A dimension 1e-200 m long is under the shortest a view can give a direction on the device at any scale, so
            // its ends are refused as no ends; and two ends a hair apart, at the last bit of 0.5, round to one point once
            // the offset is taken off them.
            double hair = 0.5 + Math.Pow(2, -53);
            Assert.Equal("to", Assert.Throws<ArgumentException>(() => Make(P(0, 0), P(1e-200, 0), offset: 1)).ParamName);
            Assert.Equal("to", Assert.Throws<ArgumentException>(() => Make(P(0.5, 0.5), P(hair, hair), offset: -3)).ParamName);

            // The shortest is the square root of double.Epsilon over the least scale a view draws, 2.2e-150 m, on either
            // axis: one bound on every build, where a square's underflow is not one answer.
            Assert.Equal("to", Assert.Throws<ArgumentException>(() => Make(P(0, 0), P(2e-150, 0), offset: 1)).ParamName);
            Assert.Equal(new Point2(3e-150, 0), Make(P(0, 0), P(3e-150, 0), offset: 1).To);

            Assert.Equal("from", Assert.Throws<ArgumentOutOfRangeException>(() => Make(P(2e9, 0), P(1, 0))).ParamName);
            Assert.Equal("to", Assert.Throws<ArgumentOutOfRangeException>(() => Make(P(0, 0), P(0, 2e9))).ParamName);
            Assert.Equal("offset", Assert.Throws<ArgumentOutOfRangeException>(() => Make(P(-40, 0), P(40, 0), offset: double.NaN)).ParamName);

            ArgumentOutOfRangeException far = Assert.Throws<ArgumentOutOfRangeException>(() => Make(P(-40, 0), P(40, 0), offset: 2e9));
            Assert.Equal("offset", far.ParamName);
            Assert.StartsWith("The offset is within " + mbi.platform.drawing.Scene.MostCoordinate + " m either way.", far.Message);

            Assert.Equal("text", Assert.Throws<ArgumentException>(() => Make(P(-40, 0), P(40, 0), text: "  ")).ParamName);
            Assert.Equal("size", Assert.Throws<ArgumentOutOfRangeException>(() => Make(P(-40, 0), P(40, 0), size: 0)).ParamName);
            Assert.Equal("unit", Assert.Throws<ArgumentOutOfRangeException>(() => Make(P(-40, 0), P(40, 0), unit: (SizeUnit)9)).ParamName);
            Assert.Equal("textAt", Assert.Throws<ArgumentOutOfRangeException>(() => Make(P(-40, 0), P(40, 0), textAt: P(0, 2e9))).ParamName);
            Assert.Equal("textSide", Assert.Throws<ArgumentOutOfRangeException>(() => Make(P(-40, 0), P(40, 0), textSide: (DimensionTextSide)2)).ParamName);
            Assert.Equal("role", Assert.Throws<ArgumentException>(() => Make(P(-40, 0), P(40, 0), role: null)).ParamName);
            Assert.Equal("view", Assert.Throws<ArgumentNullException>(() => TheDimension().Parts(null)).ParamName);
        }

        [Fact]
        public void A_dimension_s_bounds_hold_its_ends_its_line_and_its_text()
        {
            // From (0, 0) to (2, 0) with the line 1 m below: the rectangle of the two points and the line's two ends. The
            // text, sized on the device, adds nothing; placed away, its point is in the rectangle.
            Assert.Equal(new Bounds(0, -1, 2, 0), Make(P(0, 0), P(2, 0), offset: -1, text: "2000", size: 12).Bounds);
            Assert.Equal(new Bounds(0, -1, 2, 3), Make(P(0, 0), P(2, 0), offset: -1, text: "2000", size: 12, textAt: P(1, 3)).Bounds);

            // Sized in metres, the text's box joins the bounds, as a world-sized label's does: about the middle of the
            // line, (1, -1), 0.1 m to the em, a box 2 characters 0.15 m wide and one line 0.15 m tall reaches the diagonal, 0.335410197 m.
            // Placed away, the box lies about where the text is put, (1, 3), and the line's ends are still the bottom.
            PrimitiveTests.AssertBounds(new Bounds(0, -1.335410197, 2, 0),
                                       Make(P(0, 0), P(2, 0), offset: -1, text: "AB", size: 0.1 * Label.CapHeightPerEm, unit: SizeUnit.World).Bounds, 1e-9);
            PrimitiveTests.AssertBounds(new Bounds(0, -1, 2, 3.335410197),
                                       Make(P(0, 0), P(2, 0), offset: -1, text: "AB", size: 0.1 * Label.CapHeightPerEm, unit: SizeUnit.World, textAt: P(1, 3)).Bounds, 1e-9);
        }

        [Fact]
        public void A_dimension_reaches_past_its_bounds_by_its_lines_or_its_text()
        {
            // "2000" at 12 DIP to the em is held to a box 4 characters 1.5 em wide and 1.5 em tall: sqrt(72^2 + 18^2) from its
            // anchor, and the halo's 2 DIP. That is past the 6.5 DIP its lines reach. Its anchor stands another 2 DIP off
            // the line's middle, which lies in the bounds, over the line or under it: the reach counts that lift too, the
            // same on either side (#1328 part a1).
            Assert.Equal(Math.Sqrt(5508) + 4, Make(P(-40, 0), P(40, 0), text: "2000", size: 12 * Label.CapHeightPerEm).DeviceReach(View()), 9);
            Assert.Equal(Math.Sqrt(5508) + 4, Make(P(-40, 0), P(40, 0), text: "2000", size: 12 * Label.CapHeightPerEm, textSide: DimensionTextSide.Below).DeviceReach(View()), 9);

            // The lift is not covered by every text's diagonal: "1" at 3.5 DIP is held to a box 5.25 DIP square standing on
            // its anchor, 2 DIP off the line's middle, so its far top corners are sqrt(2.625^2 + 7.25^2) = 7.711 from that
            // middle and 9.711 with the halo. Its reach is the box's diagonal and 4 DIP, 11.425: without the lift it was
            // 9.425, short of that corner.
            Dimension one = Make(P(-40, 0), P(40, 0), text: "1", size: 3.5 * Label.CapHeightPerEm);
            double corner = Math.Sqrt(1.5 * 3.5 / 2 * (1.5 * 3.5 / 2) + (1.5 * 3.5 + 2) * (1.5 * 3.5 + 2)) + 2;
            Assert.True(one.DeviceReach(View()) >= corner,
                        "The reach is " + one.DeviceReach(View()) + ", under the text's far corner at " + corner + ".");

            // "1" at 1 DIP to the em reaches sqrt(1.5^2 + 1.5^2) + 4, under the lines: an extension line's 6 DIP past the line and
            // half its 1 DIP (a tick reaches 4 x sqrt(2) + 0.8, less). A DIP is 1 px at 96 DPI and 1.5 at 144.
            Dimension small = Make(P(-40, 0), P(40, 0), text: "1", size: Label.CapHeightPerEm);
            Assert.Equal(6.5, small.DeviceReach(View()), 9);
            Assert.Equal(9.75, small.DeviceReach(new ViewTransform(1, 1, new Point2(0, 0), new Size(100, 100), 144)), 9);
        }

        [Fact]
        public void A_dimension_is_drawn_with_its_lines_ticks_and_text()
        {
            Dimension dimension = TheDimension();
            using (var renderer = new SceneRenderer(Palette))
            using (Bitmap picture = SceneRendererTests.Draw(Scene(dimension), View(), renderer))
            {
                // The line is on row 70 from x = 10 to x = 90, and each extension line on its column from row 52 to row 76.
                Assert.True(Inked(picture, 20, 70), "Pixel (20, 70), on the line, is " + picture.GetPixel(20, 70) + ".");
                Assert.True(Inked(picture, 80, 70), "Pixel (80, 70), on the line, is " + picture.GetPixel(80, 70) + ".");
                Assert.True(Inked(picture, 10, 60), "Pixel (10, 60), on an extension line, is " + picture.GetPixel(10, 60) + ".");
                Assert.True(Inked(picture, 90, 60), "Pixel (90, 60), on an extension line, is " + picture.GetPixel(90, 60) + ".");

                // The extension line starts 2 px off the object, at row 52: the row between is the paper, and so is
                // everything far above.
                Assert.True(Near(picture.GetPixel(10, 50), Paper), "Pixel (10, 50), in the gap, is " + picture.GetPixel(10, 50) + ".");
                Assert.True(Near(picture.GetPixel(10, 30), Paper), "Pixel (10, 30), far above, is " + picture.GetPixel(10, 30) + ".");

                // Each tick rises to the right through an end of the line. So one inks (7, 72), below left of the left end
                // at (10, 70), and (11, 68), above right of it, and the same at the right end; (8, 68) and (12, 72), above
                // left and below right, are the paper, where a tick falling to the right would lie.
                Assert.True(Inked(picture, 7, 72), "Pixel (7, 72), on a tick, is " + picture.GetPixel(7, 72) + ".");
                Assert.True(Inked(picture, 11, 68), "Pixel (11, 68), on a tick, is " + picture.GetPixel(11, 68) + ".");
                Assert.True(Inked(picture, 87, 72), "Pixel (87, 72), on a tick, is " + picture.GetPixel(87, 72) + ".");
                Assert.True(Inked(picture, 91, 68), "Pixel (91, 68), on a tick, is " + picture.GetPixel(91, 68) + ".");
                Assert.True(Near(picture.GetPixel(8, 68), Paper), "Pixel (8, 68), off the ticks, is " + picture.GetPixel(8, 68) + ".");
                Assert.True(Near(picture.GetPixel(12, 72), Paper), "Pixel (12, 72), off the ticks, is " + picture.GetPixel(12, 72) + ".");
                Assert.True(Near(picture.GetPixel(88, 68), Paper), "Pixel (88, 68), off the ticks, is " + picture.GetPixel(88, 68) + ".");
                Assert.True(Near(picture.GetPixel(92, 72), Paper), "Pixel (92, 72), off the ticks, is " + picture.GetPixel(92, 72) + ".");

                // The text, "80", stands beside the line, its box's bottom centre 2 px above the line's middle (#1328 part a1):
                // its digits run from row 55 to row 65 here, so the window from (40, 55) to (60, 78) holds ink off the line's
                // row, which the line alone would ink.
                int onRow = 0, above = 0, below = 0;
                for (int x = 40; x <= 60; x++)
                {
                    for (int y = 55; y <= 78; y++)
                    {
                        if (!Inked(picture, x, y)) continue;
                        if (y == 70) onRow++;
                        else if (y < 70) above++;
                        else below++;
                    }
                }

                Assert.True(above > 0, "No pixel from (40, 55) to (60, 69) is inked: the text is not drawn above the line.");

                // No line passes over the text, so its halo has nothing to knock out: the line's row is inked at every x
                // across the text, which spans about x = 43 to x = 56. Where the text sat on the line, the halo left some of
                // that row the paper.
                Assert.Equal(21, onRow);

                // And the text's ink lies wholly above the line: nothing from (40, 71) to (60, 78) is inked. The ticks cross
                // the line at its ends, x = 10 and x = 90, which this window does not reach.
                Assert.Equal(0, below);
            }
        }

        [Fact]
        public void A_dimensions_text_goes_without_its_halo_when_asked()
        {
            foreach (Point2? at in new Point2?[] { null, P(0, 30) })
            {
                var bare = new Dimension(Pile, P(-40, 0), P(40, 0), 0, "80", 14, SizeUnit.Device, at, Role, halo: false);
                Assert.False(bare.Halo);
                Assert.False(TextOf(bare.Parts(View())).Halo);
            }
            Assert.True(TheDimension().Halo);
        }

        [Fact]
        public void A_dimensions_text_stands_above_or_below_its_line()
        {
            // The dimension's line runs along row 70, its middle at (50, 70), and its text reads left to right, so "above"
            // is over the line (#1328 part a1). The label's anchor is the line's middle moved Label.HaloDip, 2 px, that way,
            // and its box stands on the anchor, its bottom centre there. "Below" hangs the text under the line: the anchor
            // 2 px the other way, and the box's top centre on it. Either way the text keeps its angle and its halo.
            ViewTransform view = View();
            DrawingLabel above = TextOf(TheDimension().Parts(view));

            Assert.Equal(LabelAlignment.BottomCentre, above.Alignment);
            Assert.Equal(0.0, above.Angle);
            Assert.True(above.Halo, "The text above the line is not drawn over a halo.");
            Near(new PointF(50, 68), view.ToDevice(above.Anchor));

            DrawingLabel below = TextOf(Make(P(-40, 0), P(40, 0), textSide: DimensionTextSide.Below).Parts(view));

            Assert.Equal(LabelAlignment.TopCentre, below.Alignment);
            Assert.Equal(0.0, below.Angle);
            Assert.True(below.Halo, "The text below the line is not drawn over a halo.");
            Near(new PointF(50, 72), view.ToDevice(below.Anchor));
        }

        [Fact]
        public void A_vertical_dimensions_text_reads_from_below_and_stands_on_its_side()
        {
            // Up from (0, -40) to (0, 40), its line 20 m to their right: the line runs up column 70, and its text is turned
            // π/2 to read from below. So up as the text reads is the line's left on the device: "above" stands the text
            // there, its anchor 2 px left of the line's middle at (68, 50), and "below" stands it on the right, at (72, 50).
            ViewTransform view = View();
            DrawingLabel above = TextOf(Make(P(0, -40), P(0, 40), textSide: DimensionTextSide.Above).Parts(view));
            DrawingLabel below = TextOf(Make(P(0, -40), P(0, 40), textSide: DimensionTextSide.Below).Parts(view));

            Assert.Equal(LabelAlignment.BottomCentre, above.Alignment);
            Assert.Equal(LabelAlignment.TopCentre, below.Alignment);
            Assert.Equal(Math.PI / 2, above.Angle);
            Assert.Equal(Math.PI / 2, below.Angle);
            Near(new PointF(68, 50), view.ToDevice(above.Anchor));
            Near(new PointF(72, 50), view.ToDevice(below.Anchor));

            // Given the other way round, down from (0, 40) to (0, -40) with the line 20 m to their left: the same line on
            // column 70, its angle -π/2 turned by π, so the text still reads from below. The line's normal on the device
            // now points right, not left: the turn flips the lift and "below" flips it back, so the anchor is still 2 px
            // right of the line's middle, at (72, 50).
            DrawingLabel turned = TextOf(Make(P(0, 40), P(0, -40), offset: 20, textSide: DimensionTextSide.Below).Parts(view));

            Assert.Equal(LabelAlignment.TopCentre, turned.Alignment);
            Assert.Equal(Math.PI / 2, turned.Angle);
            Near(new PointF(72, 50), view.ToDevice(turned.Anchor));
        }

        [Fact]
        public void A_horizontal_dimension_given_right_to_left_stands_its_text_above_or_below_its_line()
        {
            // From (40, 0) back to (-40, 0), its line 20 m above them, on row 30: the line's angle is π, which is turned
            // by π, so the text reads left to right, as on the line given the other way round, and "above" is over the
            // line and "below" under it. The line's normal v, as it is given, points down the screen now: the turn sends
            // the text above the line against it, its anchor 2 px over the line's middle at (50, 28), and "below", the
            // turn undone, sends it along v, 2 px under the middle at (50, 32).
            ViewTransform view = View();
            DrawingLabel above = TextOf(Make(P(40, 0), P(-40, 0), textSide: DimensionTextSide.Above).Parts(view));
            DrawingLabel below = TextOf(Make(P(40, 0), P(-40, 0), textSide: DimensionTextSide.Below).Parts(view));

            Assert.Equal(LabelAlignment.BottomCentre, above.Alignment);
            Assert.Equal(LabelAlignment.TopCentre, below.Alignment);
            Assert.Equal(0.0, above.Angle);
            Assert.Equal(0.0, below.Angle);
            Near(new PointF(50, 28), view.ToDevice(above.Anchor));
            Near(new PointF(50, 32), view.ToDevice(below.Anchor));
        }

        [Fact]
        public void A_dimension_placed_away_ignores_its_side()
        {
            // The text hangs level over its leader from where it is placed, on neither side of the line: the side given with
            // `textAt` changes no part.
            ViewTransform view = View();
            IReadOnlyList<Primitive> above = Make(P(-40, 0), P(40, 0), textAt: P(0, 30)).Parts(view);
            IReadOnlyList<Primitive> below = Make(P(-40, 0), P(40, 0), textAt: P(0, 30), textSide: DimensionTextSide.Below).Parts(view);

            SameParts(above, below);
            Assert.Equal(7, above.Count);
            DrawingLabel text = TextOf(above);
            Assert.Equal(new Point2(0, 30), text.Anchor);
            Assert.Equal(LabelAlignment.BottomCentre, text.Alignment);
            Assert.Equal(0.0, text.Angle);
        }

        [Fact]
        public void A_highlighted_dimension_draws_every_part_in_the_highlight_colour()
        {
            Dimension dimension = TheDimension();
            ViewTransform view = View();
            using (var renderer = new SceneRenderer(Palette))
            using (Bitmap picture = SceneRendererTests.Draw(Scene(dimension), view, renderer))
            {
                using (Graphics g = Graphics.FromImage(picture))
                {
                    renderer.Highlight(g, view, new Primitive[] { dimension }, Selected, 0);
                }

                // The line and an extension line. Each was the ink's, which differs from the selection's on every channel
                // by more than 20.
                Near(Selected, picture.GetPixel(20, 70), 20, "Pixel (20, 70), on the line,");
                Near(Selected, picture.GetPixel(10, 60), 20, "Pixel (10, 60), on an extension line,");

                // A tick too. The selection's red lies 88 above its green, the ink's 0 and the paper's 1, so a pixel the
                // selection covers by half has 40 between the two.
                Assert.True(picture.GetPixel(7, 72).R - picture.GetPixel(7, 72).G >= 40,
                            "Pixel (7, 72), on a tick, is " + picture.GetPixel(7, 72) + ".");

                // The text too, above the line, where nothing else is drawn. It is read by hue for the same reason: a
                // glyph covers one pixel whole and its neighbour by a share.
                bool text = false;
                for (int x = 40; x <= 60 && !text; x++)
                {
                    for (int y = 62; y <= 68 && !text; y++)
                        text = picture.GetPixel(x, y).R - picture.GetPixel(x, y).G >= 40;
                }

                Assert.True(text, "No pixel under the text, above the line, carries the selection's colour.");

                // The highlight wears no halo (#1101). Line and text are both the selection's colour, and the text stands
                // beside the line (#1328 part a1), so every pixel of the line's row across the text, from about x = 42 to
                // x = 57, is that colour itself, as it is where no text is: nothing covers the line there to knock it out.
                int bare = 0;
                for (int x = 42; x <= 57; x++)
                {
                    if (Near(Selected, picture.GetPixel(x, 70))) bare++;
                }

                Assert.True(bare >= 8, bare + " of the 16 pixels across the text on row 70 are the selection's colour.");
            }
        }

        [Fact]
        public void A_dimension_is_picked_on_its_line_and_its_text()
        {
            Dimension dimension = TheDimension();
            ViewTransform view = View();
            Scene scene = Scene(dimension);

            Assert.Same(dimension, HitTesting.Pick(scene, view, new Point2(-30, -20), 3, HitTestingTests.Box));
            Assert.Same(dimension, HitTesting.Pick(scene, view, new Point2(0, -20), 3, HitTestingTests.Box));

            // 5 px above the line and past its own reach, 0.5 px, by more than the tolerance: the text's box alone holds
            // the point. The box stands on its anchor 2 px above the line (#1328 part a1) and is 17.5 px tall, so it reaches
            // from 2 px to 19.5 px above the line.
            Assert.Same(dimension, HitTesting.Pick(scene, view, new Point2(0, -15), 3, HitTestingTests.Box));

            // 15 px below the line, and about 13 px from the end of an extension line: past the tolerance.
            Assert.Null(HitTesting.Pick(scene, view, new Point2(-30, -35), 3, HitTestingTests.Box));
            Assert.Equal(0, HitTesting.Distance(dimension, view, new Point2(-30, -20), HitTestingTests.Box));
        }

        [Fact]
        public void A_dimension_far_off_the_view_is_culled_and_one_near_it_is_kept()
        {
            Dimension dimension = TheDimension();
            var layer = new Layer("dimensions", Role, new Primitive[] { dimension }, 0);

            // The dimension reaches about 51 px past its bounds, which end at y = 0: a view 500 m up, of 100 px, shows
            // none of it.
            Assert.Empty(Culling.Visible(layer, new ViewTransform(1, 1, new Point2(0, 500), new Size(100, 100), 96), 0));
            Assert.Equal(new[] { dimension }, Culling.Visible(layer, View(), 0));
        }

        [Fact]
        public void The_dimensions_picture_matches_the_committed_one()
        {
            string drawn = SvgPicture.Draw(Additions(), 30, "A lap's length on its line, and a 75 mm clear spacing over a leader (#141 phase 2)");
            new XmlDocument().LoadXml(drawn);   // well formed, so a browser draws it

            // Each dimension's text is drawn over a halo of the paper, painted under its glyphs.
            Assert.Equal(2, Times(drawn, "paint-order=\"stroke\""));

            PictureCheck.WriteOrCompare("dimensions", drawn);
        }

        [Fact]
        public void A_dimension_past_the_scene_s_edge_is_refused_or_laid_out_as_nothing()
        {
            // An end moved past the scene's edge by the offset is refused (#1208 gate, SHOULD-1).
            Assert.Equal("offset", Assert.Throws<ArgumentOutOfRangeException>(() => Make(P(0, 9e8), P(1, 9e8), offset: 5e8)).ParamName);

            // Points on the edge take a dimension, but its overshoot and ticks would pass it: nothing is laid out.
            Dimension edge = Make(P(0, 1e9), P(1, 1e9), offset: 0);
            Assert.Empty(edge.Parts(View()));

            // Zoomed out to 1e-9 pixels a metre, 6 DIP are more metres than the scene holds (#1208 gate, MUST-1): the
            // dimension lays out nothing, draws without a throw, and is picked nowhere.
            var far = new ViewTransform(1e-9, 1, new Point2(0, 0), new Size(100, 100), 96);
            Dimension dimension = TheDimension();
            Assert.Empty(dimension.Parts(far));
            using (var renderer = new SceneRenderer(Palette))
            using (Bitmap picture = SceneRendererTests.Draw(Scene(dimension), far, renderer))
            {
                Assert.False(Inked(picture, 50, 50));
            }
            Assert.Equal(double.PositiveInfinity, HitTesting.Distance(dimension, far, new Point2(0, -20), HitTestingTests.Box));

            // A line an ulp or so long, after a huge offset, at the least scale: nothing, not a tick with no direction.
            Dimension hair = Make(P(5.57232282854849e-150, 0), P(7.928612624962455e-150, 1.898877200520926e-293), offset: 922551175.026658);
            Assert.Empty(hair.Parts(new ViewTransform(1e-12, 1, new Point2(0, 0), new Size(100, 100), 96)));
        }

        // The additions page's pile with its lap, as HatchTests draws it, and its two dimensions
        // (docs/platform/pages/2026-12-10-drawing-additions/build.py): the lap's length on a line 0.4 m to the right of
        // the pile, and a clear spacing of 75 mm placed a metre above its own line, over a leader.
        private static Scene Additions()
        {
            var concrete = new Polygon(default(EntityRef), new[] { new Point2(-0.5, 0), new Point2(0.5, 0), new Point2(0.5, 12), new Point2(-0.5, 12) },
                null, "drawing.concrete", null);
            var lap = new Polygon(default(EntityRef), new[] { new Point2(-0.48, 6), new Point2(0.48, 6), new Point2(0.48, 7), new Point2(-0.48, 7) },
                null, "drawing.lap", null, FillPattern.Hatch45);
            Primitive[] dimensions =
            {
                new Dimension(Pile, new Point2(0.5, 6), new Point2(0.5, 7), -0.4, "1000", 12, SizeUnit.Device, null, Role),
                new Dimension(Pile, new Point2(2, 3), new Point2(2.075, 3), 0, "75", 12, SizeUnit.Device, new Point2(2.0375, 4), Role),
            };
            return new Scene(new Point2(0, 0), new[]
            {
                new Layer("body", "drawing.concrete", new Primitive[] { concrete, lap }, 0),
                new Layer("dimensions", Role, dimensions, 0),
            }, 1, "picture:dimensions");
        }

        private static Point2 P(double x, double y) => new Point2(x, y);

        // 100 by 100 pixels at 96 DPI, a metre a pixel, centred on (0, 0): world (x, y) lands on pixel (50 + x, 50 - y).
        private static ViewTransform View() => new ViewTransform(1, 1, new Point2(0, 0), new Size(100, 100), 96);

        // The dimension: 80 m from (-40, 0) to (40, 0), its line 20 m below them. So the line is on pixel row 70 from
        // x = 10 to x = 90, the extension lines on columns 10 and 90 from row 52 to row 76, and the text stands beside the
        // line, 2 px above its middle: its anchor at (50, 68).
        private static Dimension TheDimension() => Make(P(-40, 0), P(40, 0));

        // A dimension of the pile: "80" at 14 DIP, 20 m below its points, its text above its line, unless given otherwise.
        private static Dimension Make(Point2 from, Point2 to, double offset = -20, string text = "80", double size = 14,
                                      SizeUnit unit = SizeUnit.Device, Point2? textAt = null, string role = Role,
                                      DimensionTextSide textSide = DimensionTextSide.Above)
            => new Dimension(Pile, from, to, offset, text, size, unit, textAt, role, textSide);

        private static Scene Scene(params Primitive[] shapes)
            => new Scene(new Point2(0, 0), new[] { new Layer("one", Role, shapes, 0) }, 1, "v1");

        // A layout's text: its one label, the part laid out last.
        private static DrawingLabel TextOf(IReadOnlyList<Primitive> parts) => Assert.IsType<DrawingLabel>(parts[parts.Count - 1]);

        // Whether two layouts agree: as many parts, each of the other's kind, standing for the same entity and, for a
        // line, at the same points, and for the text, at the same anchor.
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
                    case DrawingLabel label:
                        Assert.Equal(((DrawingLabel)theirs[i]).Anchor, label.Anchor);
                        break;
                }
            }
        }

        // Inked over half: the pixel's green is at most 135, halfway between the ink's 20 and the paper's 249.
        private static bool Inked(Bitmap picture, int x, int y) => picture.GetPixel(x, y).G <= 135;

        // The folder's colour tolerance, each channel within 2 of the other's.
        private static bool Near(Color a, Color b) => Math.Abs(a.R - b.R) <= 2 && Math.Abs(a.G - b.G) <= 2 && Math.Abs(a.B - b.B) <= 2;

        // Two places on the device, each coordinate within 1e-9 of the other's.
        private static void Near(PointF expected, PointF actual)
            => Assert.True(Math.Abs(expected.X - actual.X) <= 1e-9 && Math.Abs(expected.Y - actual.Y) <= 1e-9,
                           "Expected " + expected + ", got " + actual + ".");

        // Whether each channel of `actual` lies within `tolerance` of `expected`'s.
        private static bool Near(Color expected, Color actual, int tolerance)
            => Math.Abs(expected.R - actual.R) <= tolerance && Math.Abs(expected.G - actual.G) <= tolerance
               && Math.Abs(expected.B - actual.B) <= tolerance;

        private static void Near(Color expected, Color actual, int tolerance, string what)
            => Assert.True(Near(expected, actual, tolerance), what + " is " + actual + ", not " + expected + " within " + tolerance + ".");

        // How many times `part` is written in `text`.
        private static int Times(string text, string part)
        {
            int count = 0;
            for (int at = text.IndexOf(part, StringComparison.Ordinal); at >= 0; at = text.IndexOf(part, at + part.Length, StringComparison.Ordinal))
            {
                count++;
            }

            return count;
        }
    }
}
