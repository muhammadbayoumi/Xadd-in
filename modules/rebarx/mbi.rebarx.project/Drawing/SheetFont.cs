using System;
using System.IO;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>The same Segoe UI advances for composing a sheet and exporting it.</summary>
    internal static class SheetFont
    {
        private static readonly object Gate = new object();
        private static TrueTypeFont _font;
        internal static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf");

        internal static TrueTypeFont Read(out Exception error)
        {
            lock (Gate)
            {
                error = null;
                try { return _font ?? (_font = new TrueTypeFont(File.ReadAllBytes(FilePath))); }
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
