using System;
using System.Drawing;
using System.Drawing.Text;
using mbi.platform;
using mbi.platform.drawing;
using Xunit;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// A label's reach is measured without a font (Label.Reach). Here it is held to real fonts: the box GDI+ lays common
    /// texts out in, in Segoe UI, Arial and Tahoma, at the label's em size, fits inside the label's bounds from its
    /// anchor whatever its alignment and angle (#338 item 5).
    /// </summary>
    public class LabelFontTests
    {
        public static TheoryData<string, string> Texts()
        {
            var data = new TheoryData<string, string>();
            foreach (string font in new[] { "Segoe UI", "Arial", "Tahoma" })
            foreach (string text in new[] { "W", "WWWWWWWW", "MW%—M", "20T25", "+10T25\nP1-02", "Ø25 @ 150", "0.00\n6.00\n12.00", "lap 1.00 m", "%%%%%%" })
                data.Add(font, text);
            return data;
        }

        [Theory]
        [MemberData(nameof(Texts))]
        public void The_box_a_font_lays_a_label_out_in_fits_inside_the_labels_bounds_from_its_anchor(string font, string text)
        {
            const float em = 100;   // pixels
            SizeF box;
            using (var family = new FontFamily(font))
            using (var face = new Font(family, em, GraphicsUnit.Pixel))
            using (var bitmap = new Bitmap(1, 1))
            using (Graphics graphics = Graphics.FromImage(bitmap))
            using (var format = (StringFormat)StringFormat.GenericTypographic.Clone())
            {
                graphics.TextRenderingHint = TextRenderingHint.AntiAlias;
                format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
                box = graphics.MeasureString(text, face, new PointF(0, 0), format);
            }

            // A label one metre to the em: its bounds reach as far from its anchor as no glyph can.
            var label = new Label(default(EntityRef), new Point2(0, 0), text, 1, SizeUnit.World, LabelAlignment.TopLeft, 0, "drawing.annotation");
            double diagonal = Math.Sqrt(box.Width * box.Width + box.Height * box.Height) / em;

            Assert.True(diagonal <= label.Bounds.MaxX,
                font + " lays \"" + text + "\" out " + box.Width / em + " by " + box.Height / em + " em, reaching " + diagonal
                + " em, past the label's " + label.Bounds.MaxX + ".");
        }
    }
}
