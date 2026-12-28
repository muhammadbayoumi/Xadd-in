using System;
using System.IO;

namespace RebarX.Tests
{
    /// <summary>What a host gives RebarX for its sheets: the file of Windows' Segoe UI (#2486). For the suites with no window, which have no host of their own.</summary>
    internal static class SheetFontOfWindows
    {
        internal static byte[] Read() => File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf"));
    }
}
