using System.Drawing;

namespace mbi.platform.hosting
{
    /// <summary>
    /// The window's remembered placement under one monitor layout (design 3.10): its restored bounds as
    /// <c>WINDOWPLACEMENT.rcNormalPosition</c> gives them, whether it was maximised, and the DPI it was saved at.
    /// </summary>
    public sealed class WindowPlacementRecord
    {
        /// <summary>A placement as the window had it when it was saved.</summary>
        public WindowPlacementRecord(string layoutKey, Rectangle normal, bool maximized, int dpi)
        {
            LayoutKey = layoutKey;
            Normal = normal;
            Maximized = maximized;
            Dpi = dpi;
        }

        /// <summary>The monitor layout it was saved under (<see cref="MonitorLayout.KeyOf"/>).</summary>
        public string LayoutKey { get; }

        /// <summary>The restored bounds, in device pixels and workspace coordinates, as <c>GetWindowPlacement</c> gave them.</summary>
        public Rectangle Normal { get; }

        /// <summary>Whether the window was maximised.</summary>
        public bool Maximized { get; }

        /// <summary>The window's DPI when it was saved.</summary>
        public int Dpi { get; }

        /// <summary>
        /// Whether the record can be restored: it names a layout, has a positive width and height, and a positive DPI. A
        /// record read from a damaged file is not.
        /// </summary>
        public bool IsUsable => !string.IsNullOrEmpty(LayoutKey) && Normal.Width > 0 && Normal.Height > 0 && Dpi > 0;
    }
}
