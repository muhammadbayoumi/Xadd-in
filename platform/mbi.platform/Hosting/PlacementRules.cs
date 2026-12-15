using System;
using System.Drawing;

namespace mbi.platform.hosting
{
    /// <summary>Where the window opens: its restored bounds, whether it opens maximised, and whether they were remembered.</summary>
    public struct OpenPlacement
    {
        /// <summary>A placement to open at.</summary>
        public OpenPlacement(Rectangle normal, bool maximized, bool remembered)
        {
            Normal = normal;
            Maximized = maximized;
            Remembered = remembered;
        }

        /// <summary>
        /// The restored bounds, in device pixels and in workspace coordinates (measured from the primary monitor's work
        /// area), as <c>SetWindowPlacement</c> reads <c>rcNormalPosition</c> for a top-level window that is not a tool window.
        /// </summary>
        public Rectangle Normal { get; }

        /// <summary>Whether the window opens maximised.</summary>
        public bool Maximized { get; }

        /// <summary>Whether the bounds come from a remembered placement, not from the first-open rule.</summary>
        public bool Remembered { get; }
    }

    /// <summary>
    /// Design 3.10's rules for where the window opens. The host applies the result with <c>SetWindowPlacement</c> inside
    /// the DPI block, which also moves a window that would be off the screen back into view, so these rules do not.
    /// </summary>
    public static class PlacementRules
    {
        /// <summary>
        /// The share of the owner's monitor's work area the window first opens at, in each direction. The session's own
        /// value: the design says only "sized from a fraction of its work area" (STATIONX-DESIGN.md 3.10).
        /// </summary>
        public const double FirstOpenShare = 0.75;

        /// <summary>
        /// The first-open bounds: <see cref="FirstOpenShare"/> of the owner's monitor's work area, at least the minimum
        /// at its DPI and at most the work area, centred in the work area. They are returned in workspace coordinates:
        /// the virtual-screen position less <paramref name="primaryWorkAreaOrigin"/>, the primary monitor's work area's
        /// top-left corner, so a taskbar at the left or the top does not move the window off centre.
        /// </summary>
        public static Rectangle FirstOpen(MonitorInfo owners, Point primaryWorkAreaOrigin, int minLogicalWidth, int minLogicalHeight)
        {
            var area = owners.WorkArea;
            int width = Side(area.Width, minLogicalWidth, owners.Dpi);
            int height = Side(area.Height, minLogicalHeight, owners.Dpi);
            return new Rectangle(
                area.Left + (area.Width - width) / 2 - primaryWorkAreaOrigin.X,
                area.Top + (area.Height - height) / 2 - primaryWorkAreaOrigin.Y,
                width,
                height);
        }

        /// <summary>
        /// Where the window opens: the saved placement when it is usable and was saved under this layout, grown at its
        /// left-top corner to the minimum at its own DPI; otherwise <see cref="FirstOpen"/>, not maximised. Both are in
        /// workspace coordinates.
        /// </summary>
        public static OpenPlacement ForOpen(
            WindowPlacementRecord saved, string layoutKey, MonitorInfo owners, Point primaryWorkAreaOrigin,
            int minLogicalWidth, int minLogicalHeight)
        {
            if (saved == null || !saved.IsUsable || !string.Equals(saved.LayoutKey, layoutKey, StringComparison.Ordinal))
                return new OpenPlacement(FirstOpen(owners, primaryWorkAreaOrigin, minLogicalWidth, minLogicalHeight), false, false);

            var normal = saved.Normal;
            normal.Width = Math.Max(normal.Width, DpiScale.ToPixels(minLogicalWidth, saved.Dpi));
            normal.Height = Math.Max(normal.Height, DpiScale.ToPixels(minLogicalHeight, saved.Dpi));
            return new OpenPlacement(normal, saved.Maximized, true);
        }

        private static int Side(int available, int minLogical, int dpi)
        {
            int share = (int)Math.Round(available * FirstOpenShare, MidpointRounding.AwayFromZero);
            return Math.Min(Math.Max(share, DpiScale.ToPixels(minLogical, dpi)), available);
        }
    }
}
