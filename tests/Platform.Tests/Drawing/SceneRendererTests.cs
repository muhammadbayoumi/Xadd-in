using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using Xunit;
using DrawingLabel = mbi.platform.drawing.Label;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// The canvas's renderer (#149, C1) draws a scene through a view into an off-screen bitmap: no window is opened
    /// (mbi-skills#179). Each test reads pixels where the view puts a shape, so a shape drawn in the wrong place, the wrong
    /// colour or not at all fails.
    /// </summary>
    public class SceneRendererTests
    {
        [Fact]
        public void Image_is_upright_and_centred()
        {
            using var pixels = new Bitmap(40, 20);
            using (var g = Graphics.FromImage(pixels)) g.FillRectangle(Brushes.Red, 0, 0, 40, 10);
            using var stream = new System.IO.MemoryStream();
            pixels.Save(stream, ImageFormat.Png);
            var image = new SceneImage(new Bounds(-40, -40, 40, 40), new ImageData(stream.ToArray()));
            using var picture = Draw(Scene(image), View(100, 100, 0, 0, 1));
            AssertColour(Color.Red, picture.GetPixel(50, 40));
            AssertColour(Paper, picture.GetPixel(50, 60));
            AssertColour(Paper, picture.GetPixel(50, 20));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(2)]
        [InlineData(4)]
        [InlineData(6)]
        public void Image_with_sixteen_bit_samples_is_visible(int type)
        {
            var data = new ImageData(KindSamples.Png(16, 8, type, 16));
            var image = new SceneImage(new Bounds(-40, -40, 40, 40), data);
            using var picture = Draw(Scene(image), View(100, 100, 0, 0, 1));
            Assert.NotEqual(Paper.ToArgb(), picture.GetPixel(50, 45).ToArgb());
        }

        [Fact]
        public void Image_is_cut_at_the_sheet_viewport_edge()
        {
            var image = new SceneImage(new Bounds(90, 40, 110, 60), new ImageData(KindSamples.Png(20, 20)));
            var transform = new PaperTransform(new Bounds(0, 0, 100, 100), 1, 1, new Point2(50, 50));
            var sheet = new Sheet(SheetSize.A4, new[] { new Viewport("model", Scene(image), transform) }, PrintPalette.Default);
            using var picture = Draw(SheetScene.Of(sheet), View(100, 100, 100, 50, 4));
            Assert.NotEqual(Paper.ToArgb(), picture.GetPixel(30, 50).ToArgb());
            AssertColour(Paper, picture.GetPixel(70, 50));
        }

        private static readonly Color Paper = Color.FromArgb(250, 249, 245);
        private static readonly Color Ink = Color.FromArgb(20, 20, 19);
        private static readonly Color Selected = Color.FromArgb(174, 86, 48);
        private static readonly Color Bar = Color.FromArgb(180, 68, 27);
        private static readonly Color Concrete = Color.FromArgb(120, 116, 106);

        private static readonly DrawingPalette Palette = new DrawingPalette(Paper, Ink, Selected, new Dictionary<string, Color>
        {
            ["drawing.bar.1"] = Bar,
            ["drawing.concrete"] = Concrete,
        });

        private static readonly EntityRef P1 = new EntityRef("pile", "P1");

        /// <summary>Checks the renderer's font cache and the height of a bold capital.</summary>
        [Fact]
        public void Bold_uses_its_own_advance_and_preserves_capital_height()
        {
            var label = new DrawingLabel(P1, default, "Heading", 60, SizeUnit.Device, LabelAlignment.Centre, 0, "drawing.bar.1");
            using var renderer = new SceneRenderer(Palette);
            var regular = renderer.Measure(label, label.Em);
            Assert.True(renderer.Measure(label.WithBold(), label.Em).Width > regular.Width);
            Assert.Equal(regular, renderer.Measure(label, label.Em));
            var capital = new DrawingLabel(P1, default, "H", 60, SizeUnit.Device, LabelAlignment.Centre, 0, "drawing.bar.1");
            using var picture = Draw(Scene(capital.WithBold()), View(200, 200, 0, 0, 1));
            Assert.InRange(InkedArea(picture).Height, 58, 62);
        }

        [Fact]
        public void Capitals_are_drawn_the_labels_size_tall()
        {
            var label = new DrawingLabel(P1, new Point2(0, 0), "H", 60, SizeUnit.Device, LabelAlignment.Centre, 0, "drawing.bar.1");
            using (Bitmap picture = Draw(Scene(label), View(200, 200, 0, 0, 1)))
                Assert.InRange(InkedArea(picture).Height, 58, 62);
        }

        [Fact]
        public void The_background_is_the_palettes()
        {
            using (Bitmap picture = Draw(Scene(), View(100, 100, 0, 0, 1)))
            {
                AssertColour(Paper, picture.GetPixel(10, 10));
                AssertColour(Paper, picture.GetPixel(90, 90));
            }
        }

        [Fact]
        public void A_line_is_drawn_where_the_view_puts_it_in_its_roles_colour()
        {
            // A line along y = 0, 3 DIP wide: at 96 DPI it covers rows 48.5 to 51.5, so rows 49 and 50 are fully inked.
            Scene scene = Scene(Line(-40, 0, 40, 0, "drawing.bar.1", 3));
            using (Bitmap picture = Draw(scene, View(100, 100, 0, 0, 1)))
            {
                AssertColour(Bar, picture.GetPixel(50, 50));
                AssertColour(Bar, picture.GetPixel(20, 49));
                AssertColour(Paper, picture.GetPixel(50, 45));
                AssertColour(Paper, picture.GetPixel(50, 55));
                AssertColour(Paper, picture.GetPixel(5, 50));  // the line ends at x = 10
            }
        }

        [Fact]
        public void A_stroke_sized_in_device_pixels_grows_with_the_dpi()
        {
            // 2 DIP at 192 DPI is 4 pixels: rows 48 to 52.
            Scene scene = Scene(Line(-40, 0, 40, 0, "drawing.bar.1", 2));
            using (Bitmap picture = Draw(scene, new ViewTransform(1, 1, new Point2(0, 0), new Size(100, 100), 192)))
            {
                AssertColour(Bar, picture.GetPixel(50, 48));
                AssertColour(Bar, picture.GetPixel(50, 51));
                AssertColour(Paper, picture.GetPixel(50, 46));
            }
        }

        // #677: an axis-aligned stroke covers whole device pixels, so its role keeps its full contrast on screen. A 1 DIP
        // line is 1 px at 100 % and 2 px at 150 % and 200 %; wherever its coordinate falls, every pixel across it is either
        // the role's colour or the paper, never a blend of the two.
        [Theory]
        [InlineData(96, 0.0, 1)]
        [InlineData(96, 0.3, 1)]
        [InlineData(96, 0.5, 1)]
        [InlineData(144, 0.0, 2)]
        [InlineData(144, 0.25, 2)]
        [InlineData(192, 0.0, 2)]
        [InlineData(192, 0.7, 2)]
        public void An_axis_aligned_stroke_covers_whole_device_pixels(int dpi, double at, int pixels)
        {
            var view = new ViewTransform(1, 1, new Point2(0, 0), new Size(100, 100), dpi);
            using (Bitmap across = Draw(Scene(Line(-40, at, 40, at, "drawing.bar.1", 1)), view))
            using (Bitmap down = Draw(Scene(Line(at, -40, at, 40, "drawing.bar.1", 1)), view))
            {
                Assert.Equal((pixels, 0), Crossing(across, 50, vertical: false));
                Assert.Equal((pixels, 0), Crossing(down, 50, vertical: true));
            }
        }

        [Fact]
        public void A_stroke_thinner_than_a_device_pixel_still_covers_one()
        {
            using (Bitmap picture = Draw(Scene(Line(-40, 0, 40, 0, "drawing.bar.1", 0.4)), View(100, 100, 0, 0, 1)))
            {
                Assert.Equal((1, 0), Crossing(picture, 50, vertical: false));
            }
        }

        [Fact]
        public void A_rectangles_outline_and_fill_share_one_snapped_edge()
        {
            // An area whose edges fall between pixels: its 1 DIP outline is crisp on every side.
            var outline = new StrokeStyle("drawing.concrete", LineKind.Solid, 1, SizeUnit.Device);
            var square = new Polygon(P1, new[] { new Point2(-20.4, -20.4), new Point2(20.4, -20.4), new Point2(20.4, 20.4), new Point2(-20.4, 20.4) },
                null, null, outline);
            using (Bitmap picture = Draw(Scene(square), View(100, 100, 0, 0, 1)))
            {
                (int left, int leftBlend) = Crossing(picture, 50, vertical: true, from: 20, to: 40, colour: Concrete);
                (int top, int topBlend) = Crossing(picture, 50, vertical: false, from: 20, to: 40, colour: Concrete);
                Assert.Equal((1, 0), (left, leftBlend));
                Assert.Equal((1, 0), (top, topBlend));
            }
        }

        // #149 stage 5 round 3: a curve is always blended at its edges, so a 1 DIP curve at 100 % gets 2 device pixels and
        // keeps a core of at least 85 % of its role's colour.
        [Fact]
        public void A_thin_curve_keeps_a_core_in_its_roles_colour_at_100_percent()
        {
            var thin = new StrokeStyle("drawing.bar.1", LineKind.Solid, 1, SizeUnit.Device);
            var ring = new Arc(P1, new Point2(0, 0), 30.3, 0, 2 * Math.PI, thin);
            using (Bitmap picture = Draw(Scene(ring), View(100, 100, 0, 0, 1)))
            {
                int full = 0, crossings = 0;
                for (int a = 0; a < 360; a += 5)
                {
                    double t = a * Math.PI / 180;
                    bool hit = false;
                    for (double r = 27; r <= 34 && !hit; r += 0.25)
                    {
                        int x = (int)Math.Floor(50 + r * Math.Cos(t)), y = (int)Math.Floor(50 - r * Math.Sin(t));
                        hit = Coverage(picture.GetPixel(x, y), Bar) >= 0.85;   // 1 DIP at 100 % before round 3 peaked near 0.5
                    }

                    crossings++;
                    if (hit) full++;
                }

                Assert.Equal(crossings, full);
            }
        }

        // A stroke weighs the same at every scale: its least width is 1 DIP, not 1 device pixel.
        [Fact]
        public void A_hairline_is_at_least_one_DIP_wide_at_every_scale()
        {
            var hair = new Polyline(P1, new[] { new Point2(-40, 0), new Point2(40, 0) }, false, new StrokeStyle("drawing.bar.1", LineKind.Solid, 0.001, SizeUnit.World));
            using (Bitmap picture = Draw(Scene(hair), new ViewTransform(1, 1, new Point2(0, 0), new Size(100, 100), 192)))
            {
                Assert.Equal((2, 0), Crossing(picture, 50, vertical: false));
            }
        }

        // Whole pixels are for snapped straight lines only: a slanted 1 DIP line at 150 % keeps its 1.5 px, so a dense
        // spiral weighs the same at 150 % as at 100 % and 200 % (stage 5 round 4).
        [Fact]
        public void A_slanted_stroke_keeps_its_exact_width_at_150_percent()
        {
            var view = new ViewTransform(1, 1, new Point2(0, 0), new Size(150, 150), 144);
            using (Bitmap picture = Draw(Scene(Line(-40, -4, 40, 4, "drawing.bar.1", 1)), view))
            {
                double ink = 0;
                for (int y = 0; y < picture.Height; y++) ink += Math.Max(0, Coverage(picture.GetPixel(75, y), Bar));
                Assert.InRange(ink, 1.3, 1.75);
            }
        }

        // Dash patterns are in DIP: at 200 % the first dash of a dashed line is twice as many pixels as at 100 %.
        [Theory]
        [InlineData(96)]
        [InlineData(192)]
        public void A_dash_keeps_its_length_in_DIP(int dpi)
        {
            var view = new ViewTransform(1, 1, new Point2(0, 0), new Size(200, 100), dpi);
            using (Bitmap picture = Draw(Scene(Line(-90, 0, 90, 0, "drawing.bar.1", 1, LineKind.Dashed)), view))
            {
                int row = 50, x = 0;
                while (x < picture.Width && !Near(picture.GetPixel(x, row), Bar)) x++;
                int start = x;
                while (x < picture.Width && Near(picture.GetPixel(x, row), Bar)) x++;
                Assert.InRange(x - start, 6 * dpi / 96 - 1, 6 * dpi / 96 + 1);
            }
        }

        // How far a pixel lies from the paper towards `ink`: 0 is paper, 1 is the ink itself.
        private static double Coverage(Color pixel, Color ink)
        {
            double num = 0, den = 0;
            foreach ((int p, int i, int b) in new[] { (pixel.R, ink.R, Paper.R), (pixel.G, ink.G, Paper.G), (pixel.B, ink.B, Paper.B) })
            {
                num += (p - b) * (i - b);
                den += (i - b) * (i - b);
            }

            return num / den;
        }

        // Walks across a stroke through `through` (a row for a vertical stroke, a column for a horizontal one) and counts
        // the pixels in the stroke's colour and those that are neither it nor the paper.
        private static (int Inked, int Blended) Crossing(Bitmap picture, int through, bool vertical, int from = 30, int to = 70, Color? colour = null)
        {
            Color stroke = colour ?? Bar;
            int inked = 0, blended = 0;
            for (int i = from; i < to; i++)
            {
                Color c = vertical ? picture.GetPixel(i, through) : picture.GetPixel(through, i);
                if (Near(c, stroke)) inked++;
                else if (!Near(c, Paper)) blended++;
            }

            return (inked, blended);
        }

        [Fact]
        public void A_role_the_palette_does_not_know_is_drawn_in_ink()
        {
            Scene scene = Scene(Line(-40, 0, 40, 0, "drawing.unknown", 3));
            using (Bitmap picture = Draw(scene, View(100, 100, 0, 0, 1)))
            {
                AssertColour(Ink, picture.GetPixel(50, 50));
            }
        }

        [Fact]
        public void A_dashed_line_has_gaps_and_a_solid_one_has_none()
        {
            using (Bitmap solid = Draw(Scene(Line(-45, 0, 45, 0, "drawing.bar.1", 2, LineKind.Solid)), View(100, 100, 0, 0, 1)))
            using (Bitmap dashed = Draw(Scene(Line(-45, 0, 45, 0, "drawing.bar.1", 2, LineKind.Dashed)), View(100, 100, 0, 0, 1)))
            {
                Assert.Equal(0, PaperAlong(solid, 49, 10, 90));
                Assert.True(PaperAlong(dashed, 49, 10, 90) >= 20, "A dashed line leaves the paper showing in its gaps.");
                Assert.True(PaperAlong(dashed, 49, 10, 90) <= 60, "A dashed line is mostly dashes.");
            }
        }

        [Fact]
        public void An_area_is_filled_translucent_by_the_even_odd_rule_and_its_hole_left_empty()
        {
            var outer = new[] { new Point2(-40, -40), new Point2(40, -40), new Point2(40, 40), new Point2(-40, 40) };
            var hole = new[] { new Point2(-10, -10), new Point2(10, -10), new Point2(10, 10), new Point2(-10, 10) };
            var area = new Polygon(P1, outer, new IReadOnlyList<Point2>[] { hole }, "drawing.bar.1", null);
            using (Bitmap picture = Draw(Scene(area), View(100, 100, 0, 0, 1)))
            {
                Color filled = picture.GetPixel(25, 25);
                Assert.InRange(filled.R, Blend(Bar.R, Paper.R) - 3, Blend(Bar.R, Paper.R) + 3);
                Assert.InRange(filled.G, Blend(Bar.G, Paper.G) - 3, Blend(Bar.G, Paper.G) + 3);
                AssertColour(Paper, picture.GetPixel(50, 50));
            }
        }

        [Fact]
        public void A_concrete_fill_is_recessed_on_the_dark_canvas_but_its_edge_stays_light()
        {
            var palette = DrawingPalettes.From(Oxygen.Tokens.PackRegistry.ClayDark);
            var outer = new[] { new Point2(-30, -30), new Point2(30, -30), new Point2(30, 30), new Point2(-30, 30) };
            var area = new Polygon(P1, outer, null, "drawing.concrete",
                new StrokeStyle("drawing.concrete", LineKind.Solid, 3, SizeUnit.Device));
            using var renderer = new SceneRenderer(palette);
            using var picture = Draw(Scene(area), View(100, 100, 0, 0, 1), renderer);
            AssertColour(Color.FromArgb(25, 25, 23), picture.GetPixel(50, 50));
            AssertColour(palette.Of("drawing.concrete"), picture.GetPixel(50, 20));
        }

        [Fact]
        public void An_area_with_a_stroke_and_no_fill_draws_only_its_edge()
        {
            var outer = new[] { new Point2(-30, -30), new Point2(30, -30), new Point2(30, 30), new Point2(-30, 30) };
            var area = new Polygon(P1, outer, Array.Empty<IReadOnlyList<Point2>>(), null,
                new StrokeStyle("drawing.concrete", LineKind.Solid, 3, SizeUnit.Device));
            using (Bitmap picture = Draw(Scene(area), View(100, 100, 0, 0, 1)))
            {
                AssertColour(Concrete, picture.GetPixel(50, 20));   // the top edge at y = 30 is row 20
                AssertColour(Paper, picture.GetPixel(50, 50));
            }
        }

        [Fact]
        public void Grid_coordinates_near_2_7_million_metres_draw_at_their_pixel()
        {
            // The view is centred 2.7 million metres out; a single-precision transform would lose the half metre.
            double x = 2_700_000.5;
            Scene scene = Scene(Line(x - 40, 0.5, x + 40, 0.5, "drawing.bar.1", 3));
            using (Bitmap picture = Draw(scene, View(100, 100, x, 0, 1)))
            {
                AssertColour(Bar, picture.GetPixel(50, 49));   // y = 0.5 is row 49.5
                AssertColour(Paper, picture.GetPixel(50, 55));
            }
        }

        [Fact]
        public void A_line_far_longer_than_the_device_is_cut_to_it_and_still_drawn()
        {
            // At a million pixels to the metre the line's ends are 2e12 pixels away: clipped in the scene first, it draws.
            Scene scene = Scene(Line(-2e6, 0, 2e6, 0, "drawing.bar.1", 3));
            using (Bitmap picture = Draw(scene, View(100, 100, 0, 0, 1e6)))
            {
                AssertColour(Bar, picture.GetPixel(1, 50));
                AssertColour(Bar, picture.GetPixel(98, 50));
            }
        }

        [Fact]
        public void A_shape_outside_the_view_draws_nothing()
        {
            Scene scene = Scene(Line(500, 0, 600, 0, "drawing.bar.1", 3));
            using (Bitmap picture = Draw(scene, View(100, 100, 0, 0, 1)))
            {
                Assert.Equal(100 * 100, PaperIn(picture));
            }
        }

        [Fact]
        public void A_dot_sized_in_device_pixels_keeps_its_size_at_any_zoom()
        {
            var dot = new Marker(P1, new Point2(0, 0), MarkerKind.Dot, 10, SizeUnit.Device, "drawing.bar.1");
            using (Bitmap near = Draw(Scene(dot), View(100, 100, 0, 0, 1)))
            using (Bitmap far = Draw(Scene(dot), View(100, 100, 0, 0, 1000)))
            {
                AssertColour(Bar, near.GetPixel(50, 50));
                AssertColour(Bar, far.GetPixel(50, 50));
                AssertColour(Paper, near.GetPixel(50, 58));
                AssertColour(Paper, far.GetPixel(50, 58));
            }
        }

        [Fact]
        public void A_dot_sized_in_metres_grows_with_the_zoom()
        {
            var dot = new Marker(P1, new Point2(0, 0), MarkerKind.Dot, 1, SizeUnit.World, "drawing.bar.1");
            using (Bitmap small = Draw(Scene(dot), View(100, 100, 0, 0, 4)))
            using (Bitmap large = Draw(Scene(dot), View(100, 100, 0, 0, 60)))
            {
                AssertColour(Paper, small.GetPixel(50, 60));   // 4 px across
                AssertColour(Bar, large.GetPixel(50, 60));     // 60 px across: rows 20 to 80
            }
        }

        [Fact]
        public void A_label_is_drawn_from_its_anchor_by_its_alignment_within_its_measured_box()
        {
            var label = new DrawingLabel(P1, new Point2(-30, 10), "P1 toe", 14, SizeUnit.Device, LabelAlignment.TopLeft, 0, "drawing.bar.1");
            using (var renderer = new SceneRenderer(Palette))
            using (Bitmap picture = Draw(Scene(label), View(100, 100, 0, 0, 1), renderer))
            {
                SizeF box = renderer.Measure(label, label.Em);
                Assert.True(box.Width > 14 && box.Height > 10, "The box holds the text: " + box);

                // The anchor is at (20, 40): every inked pixel lies right of it and below it, inside the box.
                Rectangle inked = InkedArea(picture);
                Assert.False(inked.IsEmpty, "The label is drawn.");
                Assert.True(inked.Left >= 19 && inked.Top >= 39, "Inked from " + inked.Location + ".");
                Assert.True(inked.Right <= 20 + Math.Ceiling(box.Width) + 1, "Inked to x " + inked.Right + "; box " + box.Width + ".");
                Assert.True(inked.Bottom <= 40 + Math.Ceiling(box.Height) + 1, "Inked to y " + inked.Bottom + "; box " + box.Height + ".");
            }
        }

        [Fact]
        public void A_label_measures_larger_at_a_larger_size()
        {
            var label = new DrawingLabel(P1, new Point2(0, 0), "Zone 2", 10, SizeUnit.Device, LabelAlignment.Centre, 0, "drawing.bar.1");
            using (var renderer = new SceneRenderer(Palette))
            {
                SizeF small = renderer.Measure(label, 10), large = renderer.Measure(label, 20);
                Assert.InRange(large.Width / small.Width, 1.7, 2.3);
                Assert.InRange(large.Height / small.Height, 1.7, 2.3);
            }
        }

        [Fact]
        public void A_turned_label_is_drawn_along_its_direction()
        {
            // Turned a quarter turn counter-clockwise in the scene, the text runs up the device from its anchor.
            var label = new DrawingLabel(P1, new Point2(0, -30), "Level -12.000", 12, SizeUnit.Device, LabelAlignment.BottomLeft,
                Math.PI / 2, "drawing.bar.1");
            using (Bitmap picture = Draw(Scene(label), View(100, 100, 0, 0, 1)))
            {
                Rectangle inked = InkedArea(picture);
                Assert.True(inked.Height > inked.Width * 2, "The text runs up: " + inked + ".");
                Assert.True(inked.Bottom <= 81, "It starts at the anchor, row 80: " + inked + ".");
            }
        }

        [Fact]
        public void Symbols_are_drawn_in_ink()
        {
            var bar = new Symbol(default(EntityRef), SymbolKind.ScaleBar, new Point2(-30, 0), 60);
            using (Bitmap picture = Draw(Scene(bar), View(100, 100, 0, 0, 1)))
            {
                Assert.True(Count(picture, c => Near(c, Ink)) > 30, "The scale bar is inked.");
            }
        }

        [Fact]
        public void A_highlight_draws_the_shapes_over_the_drawing_in_its_colour_and_wider()
        {
            Polyline line = Line(-40, 0, 40, 0, "drawing.bar.1", 1);
            ViewTransform view = View(100, 100, 0, 0, 1);
            using (var renderer = new SceneRenderer(Palette))
            using (Bitmap picture = Draw(Scene(line), view, renderer))
            using (Graphics g = Graphics.FromImage(picture))
            {
                renderer.Highlight(g, view, new Primitive[] { line }, Selected, 4);
                AssertColour(Selected, picture.GetPixel(50, 50));
                AssertColour(Selected, picture.GetPixel(50, 48));   // 1 + 4 DIP: rows 47.5 to 52.5
                AssertColour(Paper, picture.GetPixel(50, 44));
            }
        }

        [Fact]
        public void A_selection_with_a_halo_knocks_the_drawing_out_around_its_stroke()
        {
            // #623 Q1: a 1.6 DIP stroke widened by 2 is 3.6 DIP of selection (rows 48.2 to 51.8), over a halo 2 DIP wider
            // on each side, 7.6 DIP (rows 46.2 to 53.8), in the paper. A wide bar crosses under it, so where the halo
            // shows, the bar is knocked out; past the halo the bar still shows.
            Polyline under = Line(0, -40, 0, 40, "drawing.bar.1", 20);
            Polyline line = Line(-40, 0, 40, 0, "drawing.concrete", 1.6);
            ViewTransform view = View(100, 100, 0, 0, 1);
            using (var renderer = new SceneRenderer(Palette))
            using (Bitmap picture = Draw(Scene(under, line), view, renderer))
            using (Graphics g = Graphics.FromImage(picture))
            {
                renderer.Highlight(g, view, new Primitive[] { line }, Selected, 2, Paper, 2);
                AssertColour(Selected, picture.GetPixel(50, 49));
                AssertColour(Selected, picture.GetPixel(50, 50));
                AssertColour(Paper, picture.GetPixel(50, 47));     // the halo band above the selection, over the bar
                AssertColour(Paper, picture.GetPixel(50, 52));     // and below it
                AssertColour(Paper, picture.GetPixel(20, 47));     // over the paper, it is the paper still
                AssertColour(Bar, picture.GetPixel(50, 44));       // past the halo, the bar shows
                AssertColour(Bar, picture.GetPixel(50, 56));
            }
        }

        [Fact]
        public void A_halo_is_as_wide_as_the_shapes_own_stroke_plus_twice_its_width()
        {
            // The halo follows the stroke: a 6 DIP stroke widened by 2 is 8 DIP of selection (rows 46 to 54) inside 12 DIP
            // of halo (rows 44 to 56); a 1.6 DIP stroke's halo (rows 46.2 to 53.8) would leave row 44 to the bar.
            Polyline under = Line(0, -40, 0, 40, "drawing.bar.1", 20);
            Polyline line = Line(-40, 0, 40, 0, "drawing.concrete", 6);
            ViewTransform view = View(100, 100, 0, 0, 1);
            using (var renderer = new SceneRenderer(Palette))
            using (Bitmap picture = Draw(Scene(under, line), view, renderer))
            using (Graphics g = Graphics.FromImage(picture))
            {
                renderer.Highlight(g, view, new Primitive[] { line }, Selected, 2, Paper, 2);
                AssertColour(Selected, picture.GetPixel(50, 46));
                AssertColour(Paper, picture.GetPixel(50, 44));
                AssertColour(Paper, picture.GetPixel(50, 55));
                AssertColour(Bar, picture.GetPixel(50, 42));
            }
        }

        [Fact]
        public void A_halo_under_several_shapes_never_cuts_another_selected_shape()
        {
            // Two selected lines cross: every halo is drawn before any selection, so where they cross the selection is
            // whole in both directions.
            Polyline across = Line(-40, 0, 40, 0, "drawing.bar.1", 1.6);
            Polyline down = Line(0, -40, 0, 40, "drawing.bar.1", 1.6);
            ViewTransform view = View(100, 100, 0, 0, 1);
            using (var renderer = new SceneRenderer(Palette))
            using (Bitmap picture = Draw(Scene(across, down), view, renderer))
            using (Graphics g = Graphics.FromImage(picture))
            {
                renderer.Highlight(g, view, new Primitive[] { across, down }, Selected, 2, Paper, 2);
                AssertColour(Selected, picture.GetPixel(47, 49));  // the across line, inside the down line's halo
                AssertColour(Selected, picture.GetPixel(49, 47));  // the down line, inside the across line's halo
            }
        }

        [Fact]
        public void A_halo_refuses_a_width_that_is_negative_or_not_finite()
        {
            ViewTransform view = View(10, 10, 0, 0, 1);
            using (var renderer = new SceneRenderer(Palette))
            using (var picture = new Bitmap(10, 10))
            using (Graphics g = Graphics.FromImage(picture))
            {
                var none = Array.Empty<Primitive>();
                Assert.Throws<ArgumentOutOfRangeException>(() => renderer.Highlight(g, view, none, Selected, 2, Paper, -1));
                Assert.Throws<ArgumentOutOfRangeException>(() => renderer.Highlight(g, view, none, Selected, 2, Paper, double.NaN));
                Assert.Throws<ArgumentOutOfRangeException>(() => renderer.Highlight(g, view, none, Selected, 2, Paper, double.PositiveInfinity));
                Assert.Throws<ArgumentOutOfRangeException>(() => renderer.Highlight(g, view, none, Selected, -1, Paper, 2));
                Assert.Throws<ArgumentNullException>(() => renderer.Highlight(g, view, null, Selected, 2, Paper, 2));
            }
        }

        [Fact]
        public void The_renderer_refuses_what_it_cannot_draw()
        {
            using (var renderer = new SceneRenderer(Palette))
            using (var picture = new Bitmap(10, 10))
            using (Graphics g = Graphics.FromImage(picture))
            {
                Assert.Throws<ArgumentNullException>(() => renderer.Draw(null, Scene(), View(10, 10, 0, 0, 1)));
                Assert.Throws<ArgumentNullException>(() => renderer.Draw(g, null, View(10, 10, 0, 0, 1)));
                Assert.Throws<ArgumentNullException>(() => renderer.Draw(g, Scene(), null));
                Assert.Throws<ArgumentNullException>(() => new SceneRenderer(null));
            }

            var disposed = new SceneRenderer(Palette);
            disposed.Dispose();
            using (var picture = new Bitmap(10, 10))
            using (Graphics g = Graphics.FromImage(picture))
            {
                Assert.Throws<ObjectDisposedException>(() => disposed.Draw(g, Scene(), View(10, 10, 0, 0, 1)));
            }
        }

        [Fact]
        public void A_palette_names_its_colours_and_falls_back_to_ink()
        {
            Assert.Equal(Bar, Palette.Of("drawing.bar.1"));
            Assert.Equal(Ink, Palette.Of("drawing.unknown"));
            Assert.Equal(Ink, Palette.Of(null));
            Assert.Throws<ArgumentNullException>(() => new DrawingPalette(Paper, Ink, Selected, null));
        }

        internal static Bitmap Draw(Scene scene, ViewTransform view, SceneRenderer renderer = null)
        {
            var picture = new Bitmap(view.Device.Width, view.Device.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(picture))
            {
                if (renderer != null)
                {
                    renderer.Draw(g, scene, view);
                }
                else
                {
                    using (var own = new SceneRenderer(Palette))
                    {
                        own.Draw(g, scene, view);
                    }
                }
            }

            return picture;
        }

        // The owner's stage-6 answer 3 (#149 -7834551849, «خط الشبح ISO (مُوصى به)»): the partly hidden line is ISO 128-2
        // type 05, one long dash and two short ones, every pattern in DIP and decided once, in the core.
        [Fact]
        public void Every_line_kind_has_one_pattern_in_DIP()
        {
            Assert.Empty(LinePattern.Dip(LineKind.Solid));
            Assert.Equal(new[] { 6.0, 4 }, LinePattern.Dip(LineKind.Dashed));
            Assert.Equal(new[] { 8.0, 3, 2, 3 }, LinePattern.Dip(LineKind.DashDot));
            Assert.Equal(new[] { 12.0, 3, 3, 3, 3, 3 }, LinePattern.Dip(LineKind.Phantom));
            Assert.Throws<ArgumentOutOfRangeException>(() => LinePattern.Dip((LineKind)99));
            foreach (LineKind kind in (LineKind[])Enum.GetValues(typeof(LineKind)))
            {
                var svg = new System.Text.StringBuilder();
                SvgPicture.StrokeOf(svg, 1, new StrokeStyle("drawing.bar.1", kind, 1, SizeUnit.Device));
                string pattern = string.Join(" ", LinePattern.Dip(kind).Select(d => d.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                Assert.Equal(kind != LineKind.Solid, svg.ToString().Contains("stroke-dasharray=\"" + pattern + "\""));
            }
        }

        [Fact]
        public void A_phantom_line_is_a_long_dash_and_two_short_ones()
        {
            var view = new ViewTransform(1, 1, new Point2(0, 0), new Size(200, 100), 96);
            using (Bitmap picture = Draw(Scene(Line(-95, 0, 95, 0, "drawing.bar.1", 1, LineKind.Phantom)), view))
            {
                var runs = new List<int>();
                int x = 5;
                while (x < 195)
                {
                    while (x < 195 && Coverage(picture.GetPixel(x, 50), Bar) < 0.5) x++;
                    int start = x;
                    while (x < 195 && Coverage(picture.GetPixel(x, 50), Bar) >= 0.5) x++;
                    if (x > start && x < 195 && start > 5) runs.Add(x - start);
                }

                int longs = runs.Count(r => r >= 11 && r <= 13), shorts = runs.Count(r => r >= 2 && r <= 4);
                Assert.True(longs >= 4, "Long dashes: " + string.Join(",", runs));
                Assert.InRange(shorts, 2 * longs - 2, 2 * longs + 2);
            }
        }

        // An area with no outline is a fill alone: its edges sit on pixel edges, so no edge pixel is half inked.
        [Fact]
        public void A_fill_without_an_outline_has_no_half_inked_edge()
        {
            var square = new Polygon(P1, new[] { new Point2(-20.4, -20.4), new Point2(20.4, -20.4), new Point2(20.4, 20.4), new Point2(-20.4, 20.4) },
                null, "drawing.bar.1", null);
            using (Bitmap picture = Draw(Scene(square), View(100, 100, 0, 0, 1)))
            {
                Color fill = Color.FromArgb(Blend(Bar.R, Paper.R), Blend(Bar.G, Paper.G), Blend(Bar.B, Paper.B));
                for (int x = 20; x < 40; x++)
                {
                    double c = Coverage(picture.GetPixel(x, 50), fill);
                    Assert.True(c < 0.1 || c > 0.9, "Column " + x + " is " + c.ToString("0.00") + " inked.");
                }
            }
        }

        [Fact]
        public void A_highlighted_fill_without_an_outline_gets_a_crisp_edge()
        {
            var square = new Polygon(P1, new[] { new Point2(-20.4, -20.4), new Point2(20.4, -20.4), new Point2(20.4, 20.4), new Point2(-20.4, 20.4) },
                null, "drawing.bar.1", null);
            ViewTransform view = View(100, 100, 0, 0, 1);
            using (var renderer = new SceneRenderer(Palette))
            using (Bitmap picture = Draw(Scene(square), view, renderer))
            using (Graphics g = Graphics.FromImage(picture))
            {
                renderer.Highlight(g, view, new Primitive[] { square }, Selected, 2);
                Color fill = Color.FromArgb(Blend(Bar.R, Paper.R), Blend(Bar.G, Paper.G), Blend(Bar.B, Paper.B));
                int inked = 0, blended = 0;
                for (int x = 20; x < 40; x++)
                {
                    Color c = picture.GetPixel(x, 50);
                    if (Near(c, Selected)) inked++;
                    else if (!Near(c, Paper) && !Near(c, fill)) blended++;
                }

                Assert.Equal((2, 0), (inked, blended));
            }
        }

        // An outline wider than the margin is cut where its own width cannot show the cut (arch SHOULD-1 on #789).
        [Fact]
        public void A_wide_outline_far_off_the_view_paints_no_edge_inside_it()
        {
            var square = new Polygon(P1, new[] { new Point2(-1000, -1000), new Point2(1000, -1000), new Point2(1000, 1000), new Point2(-1000, 1000) },
                null, null, new StrokeStyle("drawing.bar.1", LineKind.Solid, 200, SizeUnit.Device));
            using (Bitmap picture = Draw(Scene(square), View(100, 100, 0, 0, 1)))
            {
                Assert.Equal(100 * 100, PaperIn(picture));
            }
        }

        [Fact]
        public void A_wide_line_crossing_the_view_is_drawn_without_a_cut_end()
        {
            var line = new Polyline(P1, new[] { new Point2(-5, -100000), new Point2(5, 100000) }, false,
                new StrokeStyle("drawing.bar.1", LineKind.Solid, 300, SizeUnit.Device));
            using (Bitmap picture = Draw(Scene(line), View(100, 100, 0, 0, 1)))
            {
                Assert.Equal(0, PaperIn(picture));
            }
        }

        // A size GDI+ cannot draw is left out, as a label past LargestEm is (arch SHOULD-2 on #789).
        [Fact]
        public void A_stroke_marker_or_symbol_too_large_to_draw_is_left_out()
        {
            var view = new ViewTransform(1, 1, new Point2(0, 0), new Size(100, 100), 960);
            var huge = new Primitive[]
            {
                new Polyline(P1, new[] { new Point2(-4, 0), new Point2(4, 0.3) }, false, new StrokeStyle("drawing.bar.1", LineKind.Solid, mbi.platform.drawing.Scene.MostSize, SizeUnit.Device)),
                new Polyline(P1, new[] { new Point2(-4, 0), new Point2(4, 0) }, false, new StrokeStyle("drawing.bar.1", LineKind.Dashed, mbi.platform.drawing.Scene.MostSize, SizeUnit.Device)),
                new Polygon(P1, new[] { new Point2(-4, -4), new Point2(4, -4), new Point2(4, 4) }, null, null, new StrokeStyle("drawing.bar.1", LineKind.Solid, mbi.platform.drawing.Scene.MostSize, SizeUnit.Device)),
                new Marker(P1, new Point2(0, 0), MarkerKind.Dot, mbi.platform.drawing.Scene.MostSize, SizeUnit.Device, "drawing.bar.1"),
                new Marker(P1, new Point2(0, 0), MarkerKind.Ring, mbi.platform.drawing.Scene.MostSize, SizeUnit.Device, "drawing.bar.1"),
                new Marker(P1, new Point2(0, 0), MarkerKind.Cross, mbi.platform.drawing.Scene.MostSize, SizeUnit.Device, "drawing.bar.1"),
                new Symbol(P1, SymbolKind.NorthArrow, new Point2(0, 0), mbi.platform.drawing.Scene.MostSize),
                new Symbol(P1, SymbolKind.ScaleBar, new Point2(0, 0), mbi.platform.drawing.Scene.MostSize),
            };
            foreach (Primitive primitive in huge)
            {
                using (var renderer = new SceneRenderer(Palette))
                using (Bitmap picture = Draw(Scene(primitive), view, renderer))
                using (Graphics g = Graphics.FromImage(picture))
                {
                    Assert.Equal(100 * 100, PaperIn(picture));
                    renderer.Highlight(g, view, new[] { primitive }, Selected, 2, Paper, 2);
                }
            }
        }

        [Fact]
        public void Drawing_leaves_the_callers_graphics_settings_as_they_were()
        {
            Polyline line = Line(-40, 0, 40, 0, "drawing.bar.1", 1);
            ViewTransform view = View(100, 100, 0, 0, 1);
            using (var renderer = new SceneRenderer(Palette))
            using (var picture = new Bitmap(100, 100))
            using (Graphics g = Graphics.FromImage(picture))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.None;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.SingleBitPerPixel;
                renderer.Draw(g, Scene(line), view);
                renderer.Highlight(g, view, new Primitive[] { line }, Selected, 2, Paper, 2);
                Assert.Equal(System.Drawing.Drawing2D.SmoothingMode.None, g.SmoothingMode);
                Assert.Equal(System.Drawing.Drawing2D.PixelOffsetMode.None, g.PixelOffsetMode);
                Assert.Equal(System.Drawing.Text.TextRenderingHint.SingleBitPerPixel, g.TextRenderingHint);
            }
        }

        // Where a label's box sits from its anchor is decided once, in the core, for the renderer and the hit test.
        [Theory]
        [InlineData(LabelAlignment.TopLeft, 0, 0)]
        [InlineData(LabelAlignment.TopCentre, -0.5, 0)]
        [InlineData(LabelAlignment.TopRight, -1, 0)]
        [InlineData(LabelAlignment.MiddleLeft, 0, -0.5)]
        [InlineData(LabelAlignment.Centre, -0.5, -0.5)]
        [InlineData(LabelAlignment.MiddleRight, -1, -0.5)]
        [InlineData(LabelAlignment.BottomLeft, 0, -1)]
        [InlineData(LabelAlignment.BottomCentre, -0.5, -1)]
        [InlineData(LabelAlignment.BottomRight, -1, -1)]
        public void A_labels_box_sits_from_its_anchor_by_its_alignment(LabelAlignment alignment, double across, double down)
        {
            Assert.Equal((across, down), DrawingLabel.BoxOffset(alignment));
            Assert.Throws<InvalidOperationException>(() => DrawingLabel.BoxOffset((LabelAlignment)99));
        }

        // #677: the fill and its outline share one snapped edge at every scale: the outline in whole pixels of its own
        // colour, the fill's tint straight inside it, and no blended pixel or paper sliver between (tests MUST-1 on #789).
        [Theory]
        [InlineData(96, 1)]
        [InlineData(144, 2)]
        [InlineData(192, 2)]
        public void A_filled_area_and_its_outline_share_one_snapped_edge_at_every_scale(int dpi, int outline)
        {
            var square = new Polygon(P1, new[] { new Point2(-20.4, -20.4), new Point2(20.4, -20.4), new Point2(20.4, 20.4), new Point2(-20.4, 20.4) },
                null, "drawing.bar.1", new StrokeStyle("drawing.concrete", LineKind.Solid, 1, SizeUnit.Device));
            using (Bitmap picture = Draw(Scene(square), new ViewTransform(1, 1, new Point2(0, 0), new Size(100, 100), dpi)))
            {
                Color fill = Tint(Bar);
                int inked = 0, other = 0, last = -1;
                for (int x = 20; x < 40; x++)
                {
                    Color c = picture.GetPixel(x, 50);
                    if (Near(c, Concrete)) { inked++; last = x; }
                    else if (!Near(c, Paper) && !Near(c, fill)) other++;
                }

                Assert.Equal((outline, 0), (inked, other));
                AssertColour(fill, picture.GetPixel(last + 1, 50));
            }
        }

        // Round 3: an area's slanted outline is a curve, so a 1 DIP outline at 100 % gets 2 px and keeps its core.
        [Fact]
        public void A_slanted_area_outline_keeps_a_core_in_its_roles_colour_at_100_percent()
        {
            var diamond = new Polygon(P1, new[] { new Point2(0, -30.3), new Point2(30.3, 0), new Point2(0, 30.3), new Point2(-30.3, 0) },
                null, null, new StrokeStyle("drawing.bar.1", LineKind.Solid, 1, SizeUnit.Device));
            using (Bitmap picture = Draw(Scene(diamond), View(100, 100, 0, 0, 1)))
            {
                for (int y = 35; y <= 45; y += 5)
                {
                    double core = 0;
                    for (int x = 10; x < 50; x++) core = Math.Max(core, Coverage(picture.GetPixel(x, y), Bar));
                    Assert.True(core >= 0.85, "Row " + y + " peaks at " + core.ToString("0.00") + ".");
                }
            }
        }

        // The least width of a slanted stroke is 1 DIP, not 1 device pixel (tests SHOULD-1 on #789).
        [Fact]
        public void A_slanted_hairline_is_at_least_one_DIP_wide()
        {
            var hair = new Polyline(P1, new[] { new Point2(-40, -4), new Point2(40, 4) }, false, new StrokeStyle("drawing.bar.1", LineKind.Solid, 0.001, SizeUnit.World));
            using (Bitmap picture = Draw(Scene(hair), new ViewTransform(1, 1, new Point2(0, 0), new Size(100, 100), 192)))
            {
                double ink = 0;
                for (int y = 0; y < picture.Height; y++) ink += Math.Max(0, Coverage(picture.GetPixel(50, y), Bar));
                Assert.InRange(ink, 1.75, 2.3);
            }
        }

        // A ring is drawn round its point and left empty; a cross is two arms (tests SHOULD-2 on #789).
        [Theory]
        [InlineData(SizeUnit.Device)]
        [InlineData(SizeUnit.World)]
        public void A_ring_is_hollow_and_a_cross_is_two_arms(SizeUnit unit)
        {
            var ring = new Marker(P1, new Point2(0, 0), MarkerKind.Ring, 40, unit, "drawing.bar.1");
            var cross = new Marker(P1, new Point2(0, 0), MarkerKind.Cross, 40, unit, "drawing.bar.1");
            using (Bitmap r = Draw(Scene(ring), View(100, 100, 0, 0, 1)))
            using (Bitmap c = Draw(Scene(cross), View(100, 100, 0, 0, 1)))
            {
                AssertColour(Paper, r.GetPixel(50, 50));
                AssertColour(Paper, r.GetPixel(60, 50));
                Assert.True(Coverage(r.GetPixel(70, 50), Bar) > 0.4 || Coverage(r.GetPixel(69, 50), Bar) > 0.4, "The ring is drawn at its radius.");
                Assert.True(Coverage(c.GetPixel(60, 50), Bar) > 0.4 || Coverage(c.GetPixel(60, 49), Bar) > 0.4, "The cross's arm across.");
                Assert.True(Coverage(c.GetPixel(50, 60), Bar) > 0.4 || Coverage(c.GetPixel(49, 60), Bar) > 0.4, "The cross's arm up and down.");
                AssertColour(Paper, c.GetPixel(60, 60));
            }
        }

        // Every alignment puts the drawn text inside the box the hit test picks (tests SHOULD-3 on #789).
        [Theory]
        [InlineData(LabelAlignment.TopLeft)]
        [InlineData(LabelAlignment.TopCentre)]
        [InlineData(LabelAlignment.TopRight)]
        [InlineData(LabelAlignment.MiddleLeft)]
        [InlineData(LabelAlignment.Centre)]
        [InlineData(LabelAlignment.MiddleRight)]
        [InlineData(LabelAlignment.BottomLeft)]
        [InlineData(LabelAlignment.BottomCentre)]
        [InlineData(LabelAlignment.BottomRight)]
        public void A_label_is_drawn_inside_its_box_for_every_alignment(LabelAlignment alignment)
        {
            var label = new DrawingLabel(P1, new Point2(0, 0), "P1 toe", 14, SizeUnit.Device, alignment, 0, "drawing.bar.1");
            using (var renderer = new SceneRenderer(Palette))
            using (Bitmap picture = Draw(Scene(label), View(100, 100, 0, 0, 1), renderer))
            {
                SizeF box = renderer.Measure(label, label.Em);
                (double across, double down) = DrawingLabel.BoxOffset(alignment);
                double left = 50 + across * box.Width, top = 50 + down * box.Height;
                Rectangle inked = InkedArea(picture);
                Assert.False(inked.IsEmpty, "The label is drawn.");
                Assert.True(inked.Left >= left - 1 && inked.Right <= left + box.Width + 1, "Inked " + inked + "; box from x " + left + ", " + box.Width + " wide.");
                Assert.True(inked.Top >= top - 1 && inked.Bottom <= top + box.Height + 1, "Inked " + inked + "; box from y " + top + ", " + box.Height + " tall.");
            }
        }

        // A turned label leaves no transform behind for the shapes after it (tests SHOULD-4 on #789).
        [Fact]
        public void A_shape_after_a_turned_label_is_drawn_where_the_view_puts_it()
        {
            var label = new DrawingLabel(P1, new Point2(-30, 30), "P1", 14, SizeUnit.Device, LabelAlignment.TopLeft, Math.PI / 3, "drawing.concrete");
            using (Bitmap picture = Draw(Scene(label, Line(-40, -30, 40, -30, "drawing.bar.1", 3)), View(100, 100, 0, 0, 1)))
            {
                AssertColour(Bar, picture.GetPixel(50, 80));
                AssertColour(Bar, picture.GetPixel(20, 80));
            }
        }

        // A north arrow points up, wider at its base; a scale bar is a level line with end ticks and says its length in
        // metres (tests SHOULD-5 on #789).
        [Fact]
        public void A_north_arrow_points_up_and_a_scale_bar_lies_level()
        {
            var arrow = new Symbol(P1, SymbolKind.NorthArrow, new Point2(0, 0), 40);
            var bar = new Symbol(P1, SymbolKind.ScaleBar, new Point2(-30, -20), 60);
            using (Bitmap a = Draw(Scene(arrow), View(100, 100, 0, 0, 1)))
            using (Bitmap b = Draw(Scene(bar), View(100, 100, 0, 0, 1)))
            {
                Func<Bitmap, int, int> row = (p, y) => Count(p, 0, 100, y, c => Coverage(c, Ink) > 0.5);
                Assert.True(row(a, 58) > row(a, 38) + 6, "Near the base " + row(a, 58) + ", near the tip " + row(a, 38) + ".");
                Assert.Equal(0, row(a, 28));
                Assert.True(Coverage(b.GetPixel(50, 70), Ink) > 0.5, "The bar's middle.");
                Assert.True(row(b, 70) >= 56, "The bar runs its length: " + row(b, 70) + ".");
                AssertColour(Paper, b.GetPixel(50, 80));
            }

            Assert.Equal("60 m", SceneRenderer.ScaleBarText(View(100, 100, 0, 0, 1), 60));
            Assert.Equal("0.6 m", SceneRenderer.ScaleBarText(View(100, 100, 0, 0, 100), 60));
        }

        // A highlighted area shows its edge in the selection's colour and keeps its own fill (tests SHOULD-6 on #789).
        [Fact]
        public void A_highlighted_area_keeps_its_fill_and_shows_its_edge_selected()
        {
            var square = new Polygon(P1, new[] { new Point2(-20, -20), new Point2(20, -20), new Point2(20, 20), new Point2(-20, 20) },
                null, "drawing.bar.1", new StrokeStyle("drawing.concrete", LineKind.Solid, 1, SizeUnit.Device));
            ViewTransform view = View(100, 100, 0, 0, 1);
            using (var renderer = new SceneRenderer(Palette))
            using (Bitmap picture = Draw(Scene(square), view, renderer))
            using (Graphics g = Graphics.FromImage(picture))
            {
                renderer.Highlight(g, view, new Primitive[] { square }, Selected, 2);
                AssertColour(Tint(Bar), picture.GetPixel(50, 50));
                AssertColour(Selected, picture.GetPixel(30, 50));
            }
        }

        // #677 for markers and the scale bar: a ring is a curve with a core in its role's colour, and a cross's arms and a
        // scale bar's line are snapped whole pixels, at every scale (cold read MUST-1 on #789).
        [Theory]
        [InlineData(96, 1)]
        [InlineData(144, 2)]
        [InlineData(192, 2)]
        public void Rings_crosses_and_scale_bars_keep_their_roles_colour_at_every_scale(int dpi, int whole)
        {
            var view = new ViewTransform(1, 1, new Point2(0, 0), new Size(100, 100), dpi);
            double r = 20 * dpi / 96.0;
            using (Bitmap ring = Draw(Scene(new Marker(P1, new Point2(0, 0), MarkerKind.Ring, 40, SizeUnit.Device, "drawing.bar.1")), view))
            using (Bitmap cross = Draw(Scene(new Marker(P1, new Point2(0, 0), MarkerKind.Cross, 40, SizeUnit.Device, "drawing.bar.1")), view))
            using (Bitmap bar = Draw(Scene(new Symbol(P1, SymbolKind.ScaleBar, new Point2(-30, -20), 60)), view))
            {
                double core = 0;
                for (int x = 50; x < 100; x++) core = Math.Max(core, Coverage(ring.GetPixel(x, 50), Bar));
                Assert.True(core >= 0.85, "The ring peaks at " + core.ToString("0.00") + ".");
                Assert.Equal((whole, 0), Crossing(cross, (int)(50 + r / 2), vertical: false, from: 40, to: 60));
                Assert.Equal((whole, 0), Crossing(bar, (int)(20 + 30 * dpi / 96.0), vertical: false, from: 64, to: 77, colour: Ink));
            }
        }

        // What is drawn and what is picked never part: a view that exaggerates y otherwise than its scene is refused, as
        // the hit test refuses it (cold read SHOULD-1 on #789).
        [Fact]
        public void A_view_with_another_vertical_exaggeration_than_the_scene_is_refused()
        {
            var scene = new mbi.platform.drawing.Scene(new Point2(0, 0), new[] { new Layer("all", "drawing.bar.1", new Primitive[] { Line(-40, 0, 40, 0, "drawing.bar.1", 1) }, 0) }, 10, "v1");
            using (var renderer = new SceneRenderer(Palette))
            using (var picture = new Bitmap(100, 100))
            using (Graphics g = Graphics.FromImage(picture))
            {
                Assert.Throws<ArgumentException>(() => renderer.Draw(g, scene, View(100, 100, 0, 0, 1)));
            }
        }

        // A highlight lies centred on the stroke it covers: at 150 % a 1 DIP line is 2 px and 2 DIP more is 3, so the
        // highlight is 6 px, even as the line, never 5 px blended on the line's grid (the #789 review).
        [Fact]
        public void A_highlight_keeps_the_strokes_parity_so_it_lies_crisp_on_it()
        {
            Polyline line = Line(-40, 0, 40, 0, "drawing.bar.1", 1);
            var view = new ViewTransform(1, 1, new Point2(0, 0), new Size(100, 100), 144);
            using (var renderer = new SceneRenderer(Palette))
            using (Bitmap picture = Draw(Scene(line), view, renderer))
            using (Graphics g = Graphics.FromImage(picture))
            {
                renderer.Highlight(g, view, new Primitive[] { line }, Selected, 2);
                Assert.Equal((6, 0), Crossing(picture, 50, vertical: false, from: 40, to: 60, colour: Selected));
            }
        }

        private static Color Tint(Color role) => Color.FromArgb(Blend(role.R, Paper.R), Blend(role.G, Paper.G), Blend(role.B, Paper.B));

        private static int Count(Bitmap picture, int from, int to, int row, Func<Color, bool> test)
        {
            int n = 0;
            for (int x = from; x < to; x++) if (test(picture.GetPixel(x, row))) n++;
            return n;
        }

        private static ViewTransform View(int width, int height, double centreX, double centreY, double scale)
            => new ViewTransform(scale, 1, new Point2(centreX, centreY), new Size(width, height), 96);

        private static Scene Scene(params Primitive[] primitives)
            => new Scene(new Point2(0, 0), new[] { new Layer("all", "drawing.bar.1", primitives, 0) }, 1, "v1");

        private static Polyline Line(double x1, double y1, double x2, double y2, string role, double width, LineKind kind = LineKind.Solid)
            => new Polyline(P1, new[] { new Point2(x1, y1), new Point2(x2, y2) }, false, new StrokeStyle(role, kind, width, SizeUnit.Device));

        private static int Blend(int colour, int paper) => (int)Math.Round(colour * 89 / 255.0 + paper * (1 - 89 / 255.0));

        private static int PaperAlong(Bitmap picture, int row, int from, int to)
        {
            int count = 0;
            for (int x = from; x < to; x++)
            {
                if (Near(picture.GetPixel(x, row), Paper)) count++;
            }

            return count;
        }

        private static int PaperIn(Bitmap picture) => Count(picture, c => Near(c, Paper));

        private static int Count(Bitmap picture, Func<Color, bool> test)
        {
            int count = 0;
            for (int y = 0; y < picture.Height; y++)
            {
                for (int x = 0; x < picture.Width; x++)
                {
                    if (test(picture.GetPixel(x, y))) count++;
                }
            }

            return count;
        }

        private static Rectangle InkedArea(Bitmap picture)
        {
            int left = int.MaxValue, top = int.MaxValue, right = -1, bottom = -1;
            for (int y = 0; y < picture.Height; y++)
            {
                for (int x = 0; x < picture.Width; x++)
                {
                    if (Near(picture.GetPixel(x, y), Paper)) continue;
                    left = Math.Min(left, x);
                    top = Math.Min(top, y);
                    right = Math.Max(right, x + 1);
                    bottom = Math.Max(bottom, y + 1);
                }
            }

            return right < 0 ? Rectangle.Empty : Rectangle.FromLTRB(left, top, right, bottom);
        }

        private static bool Near(Color a, Color b) => Math.Abs(a.R - b.R) <= 2 && Math.Abs(a.G - b.G) <= 2 && Math.Abs(a.B - b.B) <= 2;

        private static void AssertColour(Color expected, Color actual)
            => Assert.True(Near(expected, actual), "Expected " + expected + ", drawn " + actual + ".");
    }
}
