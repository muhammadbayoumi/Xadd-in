using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using mbi.platform;
using mbi.platform.drawing;
using Xunit;
using DrawingLabel = mbi.platform.drawing.Label;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// A label that stands off its point, as the window's painter draws it (#1969, 2.34a): the same picture, moved. What the
    /// drawing core does with the offset is tested by LabelOffsetTests in Drawing.Core.Tests.
    /// </summary>
    public class LabelOffsetDrawnTests
    {
        private static readonly DrawingPalette Palette = new DrawingPalette(Color.FromArgb(250, 249, 245), Color.FromArgb(20, 20, 19), Color.FromArgb(174, 86, 48),
            new Dictionary<string, Color> { ["drawing.bar.1"] = Color.FromArgb(180, 68, 27), ["drawing.annotation"] = Color.FromArgb(20, 20, 19) });

        [Theory]
        [InlineData(96, 0, 40, 0)]
        [InlineData(144, 0, 60, 0)]
        [InlineData(96, 90, 0, -40)]
        [InlineData(144, 90, 0, -60)]
        public void A_label_and_its_halo_are_drawn_the_offset_along_the_text(int dpi, double degrees, int right, int down)
        {
            using (Bitmap at = Draw(dpi, degrees, 0), off = Draw(dpi, degrees, 40))
            {
                // To within a pixel: 32-bit arithmetic rounds a turned text's place otherwise than 64-bit does.
                Moved("ink", Box(at, c => c.R < 100), Box(off, c => c.R < 100), right, down);
                Moved("halo", Box(at, IsPaper), Box(off, IsPaper), right, down);
            }
        }

        private static bool IsPaper(Color c) => c.ToArgb() == Palette.Background.ToArgb();

        // Each of a box's four edges is where the other's is, moved.
        private static void Moved(string what, Rectangle from, Rectangle to, int right, int down)
        {
            Assert.True(from.Width > 5 && from.Height > 5, "the " + what + " is there: " + from);
            bool same = Math.Abs(to.Left - from.Left - right) <= 1 && Math.Abs(to.Right - from.Right - right) <= 1
                     && Math.Abs(to.Top - from.Top - down) <= 1 && Math.Abs(to.Bottom - from.Bottom - down) <= 1;
            Assert.True(same, "the " + what + " went from " + from + " to " + to + ", not " + right + " right and " + down + " down");
        }

        // The box round the pixels of one kind.
        private static Rectangle Box(Bitmap picture, Func<Color, bool> isOne)
        {
            int left = picture.Width, top = picture.Height, right = 0, bottom = 0;
            for (int y = 0; y < picture.Height; y++)
            for (int x = 0; x < picture.Width; x++)
            {
                if (!isOne(picture.GetPixel(x, y))) continue;
                left = Math.Min(left, x);
                right = Math.Max(right, x + 1);
                top = Math.Min(top, y);
                bottom = Math.Max(bottom, y + 1);
            }

            return right == 0 ? Rectangle.Empty : Rectangle.FromLTRB(left, top, right, bottom);
        }

        // "P1" over a field of the bar's colour that covers the picture, so that only the label can differ between two.
        private static Bitmap Draw(int dpi, double degrees, double across)
        {
            var field = new Polyline(default(EntityRef), new[] { new Point2(-5, 0), new Point2(5, 0) }, false, new StrokeStyle("drawing.bar.1", LineKind.Solid, 1000, SizeUnit.Device));
            var label = new DrawingLabel(default(EntityRef), new Point2(0, 0), "P1", 14, SizeUnit.Device, LabelAlignment.BottomLeft, degrees * Math.PI / 180, "drawing.annotation", true, across, 0);
            var view = new ViewTransform(100, 1, new Point2(0, 0), new Size(400, 400), dpi);
            var picture = new Bitmap(400, 400, PixelFormat.Format32bppArgb);
            using (var renderer = new SceneRenderer(Palette))
            using (Graphics g = Graphics.FromImage(picture))
                renderer.Draw(g, new Scene(new Point2(0, 0), new[] { new Layer("all", "drawing.bar.1", new Primitive[] { field, label }, 0) }, 1, "v1"), view);
            return picture;
        }
    }
}
