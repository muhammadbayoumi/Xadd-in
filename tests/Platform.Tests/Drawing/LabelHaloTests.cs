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
    /// A label's halo (#141 phase 2): a band of the background colour, <see cref="DrawingLabel.HaloDip"/> wide on every side
    /// of its glyphs, that knocks out the lines under the text, so they pass behind the letters. Each test reads the pixels a
    /// scene draws into an off-screen bitmap, as <see cref="SceneRendererTests"/> does, or the text of a picture, so a halo
    /// drawn in the wrong colour, in the wrong place or not at all fails.
    /// </summary>
    public class LabelHaloTests
    {
        private static readonly Color Paper = Color.FromArgb(250, 249, 245);
        private static readonly Color Ink = Color.FromArgb(20, 20, 19);
        private static readonly Color Selected = Color.FromArgb(174, 86, 48);
        private static readonly Color Bar = Color.FromArgb(180, 68, 27);

        private static readonly DrawingPalette Palette = new DrawingPalette(Paper, Ink, Selected, new Dictionary<string, Color>
        {
            ["drawing.bar.1"] = Bar,
            ["drawing.annotation"] = Ink,
        });

        [Fact]
        public void A_label_has_a_halo_only_when_asked()
        {
            // The eight-argument constructor asks for none; the nine-argument one says.
            var at = new Point2(1, 2);
            DrawingLabel eight = new DrawingLabel(default(EntityRef), at, "20T25", 12, SizeUnit.Device, LabelAlignment.Centre, 0, "drawing.annotation");
            DrawingLabel asked = new DrawingLabel(default(EntityRef), at, "20T25", 12, SizeUnit.Device, LabelAlignment.Centre, 0, "drawing.annotation", true);
            DrawingLabel notAsked = new DrawingLabel(default(EntityRef), at, "20T25", 12, SizeUnit.Device, LabelAlignment.Centre, 0, "drawing.annotation", false);

            Assert.False(eight.Halo);
            Assert.True(asked.Halo);
            Assert.False(notAsked.Halo);
        }

        [Fact]
        public void The_new_constructor_refuses_what_the_old_one_refuses()
        {
            // One bad argument at a time, each refused under its own name, as the eight-argument constructor refuses it.
            Assert.Equal("text", Assert.Throws<ArgumentException>(() => Asked(" ", 1, SizeUnit.Device, LabelAlignment.Centre, 0, "r")).ParamName);
            Assert.Equal("size", Assert.Throws<ArgumentOutOfRangeException>(() => Asked("a", 0, SizeUnit.Device, LabelAlignment.Centre, 0, "r")).ParamName);
            Assert.Equal("unit", Assert.Throws<ArgumentOutOfRangeException>(() => Asked("a", 1, (SizeUnit)9, LabelAlignment.Centre, 0, "r")).ParamName);
            Assert.Equal("alignment", Assert.Throws<ArgumentOutOfRangeException>(() => Asked("a", 1, SizeUnit.Device, (LabelAlignment)99, 0, "r")).ParamName);
            Assert.Equal("angle", Assert.Throws<ArgumentOutOfRangeException>(() => Asked("a", 1, SizeUnit.Device, LabelAlignment.Centre, double.NaN, "r")).ParamName);
            Assert.Equal("role", Assert.Throws<ArgumentException>(() => Asked("a", 1, SizeUnit.Device, LabelAlignment.Centre, 0, null)).ParamName);
        }

        [Theory]
        [InlineData(SizeUnit.Device, 96)]
        [InlineData(SizeUnit.Device, 144)]
        [InlineData(SizeUnit.Paper, 96)]
        [InlineData(SizeUnit.Paper, 144)]
        [InlineData(SizeUnit.World, 96)]
        [InlineData(SizeUnit.World, 144)]
        public void A_halo_grows_the_reach_on_the_device_and_not_the_bounds(SizeUnit unit, int dpi)
        {
            // The halo is sized on the device: 2 DIP past the glyphs whatever the label's unit, so 2 px at 96 DPI and 3 at
            // 144. The world bounds stay the same: they are the glyphs' box in metres, and a halo has no size in metres.
            var at = new Point2(10, 10);
            var withHalo = new DrawingLabel(default(EntityRef), at, "A", 3, unit, LabelAlignment.Centre, 0, "drawing.annotation", true);
            var without = new DrawingLabel(default(EntityRef), at, "A", 3, unit, LabelAlignment.Centre, 0, "drawing.annotation", false);
            var view = new ViewTransform(50, 1, new Point2(0, 0), new Size(200, 100), dpi);

            Assert.Equal(2.0 * dpi / 96, withHalo.DeviceReach(view) - without.DeviceReach(view), 9);
            Assert.Equal(without.Bounds, withHalo.Bounds);
        }

        [Fact]
        public void A_halo_knocks_out_the_line_under_the_text()
        {
            // The bar runs through the middle of the text. Without a halo it shows between the letters; with one, the band
            // of paper round the glyphs covers it there. Past the text the bar is the same in both pictures.
            ViewTransform view = View();
            using (var renderer = new SceneRenderer(Palette))
            using (Bitmap plain = Draw(view, renderer, TheBar(), Text(halo: false)))
            using (Bitmap haloed = Draw(view, renderer, TheBar(), Text(halo: true)))
            {
                Rectangle box = Box(renderer.Measure(Text(halo: false), 20));
                int plainBar = BarColoured(plain, box), haloedBar = BarColoured(haloed, box);

                Assert.True(plainBar > 0, "Without a halo the bar shows inside the text's box.");
                Assert.True(2 * haloedBar <= plainBar, "With a halo at most half of the bar shows inside the text's box: " + haloedBar + " pixels of " + plainBar + ".");
                Assert.True(BarColoured(plain.GetPixel(10, 50)), "Past the text, the bar shows without a halo.");
                Assert.True(BarColoured(haloed.GetPixel(10, 50)), "Past the text, the bar shows with a halo.");
            }
        }

        [Fact]
        public void A_label_without_a_halo_draws_as_before()
        {
            // The eight-argument constructor's label, and the nine-argument one's with no halo asked for: one picture.
            ViewTransform view = View();
            var eight = new DrawingLabel(default(EntityRef), new Point2(0, 0), "HHHH", 20, SizeUnit.Device, LabelAlignment.Centre, 0, "drawing.annotation");
            using (var renderer = new SceneRenderer(Palette))
            using (Bitmap before = Draw(view, renderer, TheBar(), eight))
            using (Bitmap after = Draw(view, renderer, TheBar(), Text(halo: false)))
            {
                Assert.True(Count(after, Inked) > 0, "The text is drawn.");
                Assert.Equal(0, Different(before, after));
            }
        }

        [Fact]
        public void A_highlighted_label_draws_no_halo()
        {
            // A highlight draws a label in its own colour over the drawing, with no band round it: the canvas's selection
            // look, not a knockout. So a label with a halo and one without are highlighted alike.
            ViewTransform view = View();
            using (var renderer = new SceneRenderer(Palette))
            using (Bitmap alone = Draw(view, renderer, TheBar()))
            using (Bitmap asked = Draw(view, renderer, TheBar()))
            using (Bitmap notAsked = Draw(view, renderer, TheBar()))
            {
                Highlight(view, renderer, asked, Text(halo: true));
                Highlight(view, renderer, notAsked, Text(halo: false));

                Assert.True(Different(alone, asked) > 0, "The highlight drew the label.");
                Assert.Equal(0, Different(asked, notAsked));
            }
        }

        [Fact]
        public void A_picture_draws_the_halo_as_a_paper_stroke_under_the_text()
        {
            const string stroke = @" stroke=""#ffffff"" stroke-width=""4"" stroke-linejoin=""round"" paint-order=""stroke""";
            string haloed = SvgPicture.Draw(Scene(Text(halo: true)), 40, "halo");
            string plain = SvgPicture.Draw(Scene(Text(halo: false)), 40, "halo");
            string through = ViewPicture.Draw(Scene(Text(halo: true)), new ViewTransform(1, 1, new Point2(0, 0), new Size(200, 100), 144), 8, "halo");

            // A scene picture's pixel is a DIP, so the stroke is 4; at 144 DPI a view's is 6.
            Assert.Equal(1, Times(haloed, stroke));
            Assert.DoesNotContain("paint-order", plain);
            Assert.Contains(@"stroke-width=""6"" stroke-linejoin=""round"" paint-order=""stroke""", through);
        }

        [Fact]
        public void The_halo_picture_matches_the_committed_one()
        {
            string drawn = SvgPicture.Draw(Elevation(), 30, "A label over a bar: without a halo at 4 m, with one at 8 m (#141 phase 2)");
            new XmlDocument().LoadXml(drawn);   // well formed, so a browser draws it

            PictureCheck.WriteOrCompare("label-halo", drawn);
        }

        // The additions page's elevation (docs/platform/pages/2026-12-10-drawing-additions/build.py): a pile 1 m across and
        // 12 m long, a bar on each side, and a bar label over the right one.
        private static Scene Elevation()
        {
            var concrete = new Polygon(default(EntityRef), new[] { new Point2(-0.5, 0), new Point2(0.5, 0), new Point2(0.5, 12), new Point2(-0.5, 12) },
                null, "drawing.concrete", null);
            var bar = new StrokeStyle("drawing.bar.1", LineKind.Solid, 2.5, SizeUnit.Device);
            var bars = new Primitive[]
            {
                new Polyline(default(EntityRef), new[] { new Point2(-0.33, 0), new Point2(-0.33, 12) }, false, bar),
                new Polyline(default(EntityRef), new[] { new Point2(0.33, 0), new Point2(0.33, 12) }, false, bar),
            };
            var labels = new Primitive[]
            {
                new DrawingLabel(default(EntityRef), new Point2(0.33, 4), "20T25", 12, SizeUnit.Device, LabelAlignment.Centre, 0, "drawing.annotation"),
                new DrawingLabel(default(EntityRef), new Point2(0.33, 8), "20T25", 12, SizeUnit.Device, LabelAlignment.Centre, 0, "drawing.annotation", true),
            };
            return new Scene(new Point2(0, 0), new[]
            {
                new Layer("body", "drawing.concrete", new[] { concrete }, 0),
                new Layer("bars", "drawing.bar.1", bars, 0),
                new Layer("labels", "drawing.annotation", labels, 0),
            }, 1, "picture:label-halo");
        }

        // The nine-argument constructor, with its halo asked for.
        private static DrawingLabel Asked(string text, double size, SizeUnit unit, LabelAlignment alignment, double angle, string role)
            => new DrawingLabel(default(EntityRef), new Point2(0, 0), text, size, unit, alignment, angle, role, true);

        // 200 by 100 pixels at 96 DPI, 1 px a metre, centred on (0, 0): world (x, y) lands on pixel (100 + x, 50 - y).
        private static ViewTransform View() => new ViewTransform(1, 1, new Point2(0, 0), new Size(200, 100), 96);

        // The bar: along y = 0 from x = -90 to x = 90, 3 DIP wide, so rows 49 to 51 from column 10 to 190.
        private static Polyline TheBar()
            => new Polyline(default(EntityRef), new[] { new Point2(-90, 0), new Point2(90, 0) }, false,
                            new StrokeStyle("drawing.bar.1", LineKind.Solid, 3, SizeUnit.Device));

        // The text: "HHHH" centred on (0, 0), so the bar runs through the middle of its letters.
        private static DrawingLabel Text(bool halo)
            => new DrawingLabel(default(EntityRef), new Point2(0, 0), "HHHH", 20, SizeUnit.Device, LabelAlignment.Centre, 0, "drawing.annotation", halo);

        private static Scene Scene(params Primitive[] shapes)
            => new Scene(new Point2(0, 0), new[] { new Layer("one", "drawing.structure", shapes, 0) }, 1, "v1");

        private static Bitmap Draw(ViewTransform view, SceneRenderer renderer, params Primitive[] shapes)
            => SceneRendererTests.Draw(Scene(shapes), view, renderer);

        private static void Highlight(ViewTransform view, SceneRenderer renderer, Bitmap bitmap, Primitive text)
        {
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                renderer.Highlight(g, view, new Primitive[] { text }, Selected, 0);
            }
        }

        // The text's box, as the renderer measures it, centred on pixel (100, 50).
        private static Rectangle Box(SizeF size)
            => new Rectangle((int)Math.Round(100 - size.Width / 2), (int)Math.Round(50 - size.Height / 2),
                             (int)Math.Round(size.Width), (int)Math.Round(size.Height));

        // Bar-coloured: the bar's red is 180 and its green 68; the paper's are 250 and 249, the ink's 20 and 20.
        private static bool BarColoured(Color pixel) => pixel.R >= 150 && pixel.G <= 110;

        private static int BarColoured(Bitmap picture, Rectangle box)
        {
            int count = 0;
            for (int y = box.Top; y < box.Bottom; y++)
            {
                for (int x = box.Left; x < box.Right; x++)
                {
                    if (BarColoured(picture.GetPixel(x, y))) count++;
                }
            }

            return count;
        }

        // The text's ink over the paper or over the bar: neither of those is so dark.
        private static bool Inked(Color pixel) => pixel.R <= 100;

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

        // How many pixels of the two bitmaps differ.
        private static int Different(Bitmap a, Bitmap b)
        {
            int count = 0;
            for (int y = 0; y < a.Height; y++)
            {
                for (int x = 0; x < a.Width; x++)
                {
                    if (a.GetPixel(x, y).ToArgb() != b.GetPixel(x, y).ToArgb()) count++;
                }
            }

            return count;
        }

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
