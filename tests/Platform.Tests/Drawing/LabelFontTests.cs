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
    /// anchor whatever its alignment and angle (#338 item 5). The box is measured both ways the canvas may draw: with the
    /// typographic format, and with GDI+'s default, which pads each line by about a sixth of an em at both ends.
    /// </summary>
    public class LabelFontTests
    {
        public static TheoryData<string, string, bool> Texts()
        {
            var data = new TheoryData<string, string, bool>();
            foreach (string font in new[] { "Segoe UI", "Arial", "Tahoma" })
            foreach (string text in new[] { "W", "—", "WWWWWWWW", "MW%—M", "20T25", "+10T25\nP1-02", "Ø25 @ 150", "0.00\n6.00\n12.00", "lap 1.00 m", "%%%%%%" })
            foreach (bool typographic in new[] { true, false })
                data.Add(font, text, typographic);
            return data;
        }

        [Theory]
        [MemberData(nameof(Texts))]
        public void The_box_a_font_lays_a_label_out_in_fits_inside_the_labels_bounds_from_its_anchor(string font, string text, bool typographic)
        {
            const float em = 100;   // pixels
            SizeF box;
            using (var family = new FontFamily(font))
            using (var face = new Font(family, em, GraphicsUnit.Pixel))
            using (var bitmap = new Bitmap(1, 1))
            using (Graphics graphics = Graphics.FromImage(bitmap))
            using (var format = (StringFormat)(typographic ? StringFormat.GenericTypographic : StringFormat.GenericDefault).Clone())
            {
                graphics.TextRenderingHint = TextRenderingHint.AntiAlias;
                format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
                box = graphics.MeasureString(text, face, new PointF(0, 0), format);
            }

            // A label one metre to the em: its bounds reach as far from its anchor as no glyph can.
            var label = new Label(default(EntityRef), new Point2(0, 0), text, 1, SizeUnit.World, LabelAlignment.TopLeft, 0, "drawing.annotation");
            double diagonal = Math.Sqrt(box.Width * box.Width + box.Height * box.Height) / em;

            Assert.True(diagonal <= label.Bounds.MaxX,
                font + (typographic ? " typographic" : " by default") + " lays \"" + text + "\" out " + box.Width / em + " by " + box.Height / em + " em, reaching " + diagonal
                + " em, past the label's " + label.Bounds.MaxX + ".");
        }
    }
}
