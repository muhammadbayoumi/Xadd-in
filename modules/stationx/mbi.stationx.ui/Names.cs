using System;

namespace mbi.stationx.ui
{
    /// <summary>
    /// How StationX matches a header, a setting or a choice: trimmed and ignoring case, whatever the thread's culture,
    /// and a blank never matches (STATIONX-DESIGN.md 3.6.3, 4.2.3; design-stationx.md 2.3).
    /// </summary>
    internal static class Names
    {
        internal static bool Same(string text, string name)
        {
            if (string.IsNullOrWhiteSpace(text) || string.IsNullOrWhiteSpace(name)) return false;
            return string.Equals(text.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase);
        }
    }
}
