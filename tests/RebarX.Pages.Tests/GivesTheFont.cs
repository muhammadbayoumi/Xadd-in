using System.Runtime.CompilerServices;
using mbi.rebarx.ui.drawing;
using RebarX.Tests;

namespace RebarX.Pages.Tests
{
    /// <summary>The suite is the host of the tests that make no product: it gives the sheets' font (#2486).</summary>
    internal static class GivesTheFont
    {
        [ModuleInitializer]
        internal static void Give() => SheetFont.From(SheetFontOfWindows.Read);
    }
}
