using System;
using System.Linq;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>
    /// The font a sheet is composed and exported with, so that both take the same advances. It is Windows' own Segoe UI, a file, so the host reads it and
    /// gives it as it makes RebarX (<see cref="mbi.rebarx.project.RebarXProduct"/>, #2486). Public as the sheets' composers are: whoever composes one gives its font.
    /// </summary>
    public static class SheetFont
    {
        private static readonly object Gate = new object();
        private static Func<byte[]> _file;
        private static TrueTypeFont _font;

        /// <summary>Takes what reads the font's file. It is read when a sheet first needs it. Two hosts in one process give the same file, and the first one's stays.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="file"/> is null.</exception>
        public static void From(Func<byte[]> file)
        {
            if (file == null) throw new ArgumentNullException(nameof(file));
            lock (Gate) _file = _file ?? file;
        }

        /// <summary>The font, or null and why it could not be read.</summary>
        /// <exception cref="InvalidOperationException">No host has given it. Without it a sheet would be measured otherwise and nobody told.</exception>
        internal static TrueTypeFont Read(out Exception error)
        {
            lock (Gate)
            {
                if (_file == null) throw new InvalidOperationException("The host has not given the sheets' font.");
                error = null;
                try { return _font ?? (_font = new TrueTypeFont(_file())); }
                catch (Exception ex)
                {
                    error = ex;
                    return null;
                }
            }
        }

        internal static bool ProjectNameFits(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return true;
            var font = Read(out _);
            return SheetBlockContent.ProjectNameFits(name, font == null ? null : Width(font));
        }

        /// <summary>The width of a text's longest line at the sheets' text height, mm of paper; estimated where the font could not be read.</summary>
        internal static double PrintedMm(string text)
        {
            var font = Read(out _);
            return font == null ? DetailParts.Width(text) : text.Split('\n').Max(Width(font)) * RebarXSheet2.TextMm / Label.CapHeightPerEm;
        }

        internal static Func<string, double> Width(TrueTypeFont font) => text =>
        {
            double units = 0;
            for (int i = 0; i < text.Length; i++)
            {
                int point = char.IsSurrogatePair(text, i) ? char.ConvertToUtf32(text, i++) : text[i];
                units += font.Advance(font.GlyphOf(point));
            }
            return units / font.UnitsPerEm;
        };
    }
}
