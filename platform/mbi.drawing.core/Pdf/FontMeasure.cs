using System;
using System.Drawing;

namespace mbi.platform.drawing.pdf
{
    /// <summary>Measures labels with the advances and line spacing used to print them.</summary>
    public static class FontMeasure
    {
        /// <summary>Gives the measure for fitting scenes drawn in this font.</summary>
        public static TextMeasure Of(TrueTypeFont font)
        {
            if (font == null) throw new ArgumentNullException(nameof(font));
            return (label, em) =>
            {
                string[] lines = label.Text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
                double longest = 0;
                foreach (string text in lines)
                {
                    string line = VisualText.Of(text);
                    double width = 0;
                    for (int i = 0; i < line.Length; i++)
                    {
                        // Half a pair alone, as in a name that was cut, counts as one character, as SheetPdf counts it.
                        int scalar = char.IsSurrogatePair(line, i) ? char.ConvertToUtf32(line[i], line[++i]) : line[i];
                        int advance = font.Advance(font.GlyphOf(scalar));
                        width += Math.Round(advance * 1000.0 / font.UnitsPerEm, MidpointRounding.AwayFromZero);
                    }
                    longest = Math.Max(longest, width);
                }
                double pitch = (font.Ascent - font.Descent) * em / font.UnitsPerEm;
                return new SizeF((float)(longest * em / 1000), (float)(lines.Length * pitch));
            };
        }
    }
}
