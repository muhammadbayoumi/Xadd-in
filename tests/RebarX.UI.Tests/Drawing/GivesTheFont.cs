using System.Runtime.CompilerServices;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;

namespace RebarX.UI.Tests
{
    /// <summary>The suite is the host of the tests that ask the core or a drawing with no window made: it gives the sheets' font, as RebarX's window does (#2486).</summary>
    internal static class GivesTheFont
    {
        [ModuleInitializer]
        internal static void Give() => SheetFont.From(SheetFontFile.Read);
    }
}
