using System;
using System.IO;

namespace mbi.rebarx.ui
{
    /// <summary>
    /// The file of the font RebarX's sheets are composed and exported with: Windows' own Segoe UI. The project half opens no file, so this half reads it and
    /// gives it (<see cref="drawing.SheetFont.From"/>, #2486).
    /// </summary>
    internal static class SheetFontFile
    {
        internal static string Path => System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf");

        internal static byte[] Read() => File.ReadAllBytes(Path);
    }
}
