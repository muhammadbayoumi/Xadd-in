using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;

namespace mbi.platform.hosting
{
    /// <summary>One monitor as the host reads it: its bounds and work area in device pixels, its DPI, and whether it is primary.</summary>
    public struct MonitorInfo
    {
        /// <summary>A monitor from what the host read.</summary>
        public MonitorInfo(Rectangle bounds, Rectangle workArea, int dpi, bool isPrimary)
        {
            Bounds = bounds;
            WorkArea = workArea;
            Dpi = dpi;
            IsPrimary = isPrimary;
        }

        /// <summary>The whole monitor, in virtual-screen device pixels.</summary>
        public Rectangle Bounds { get; }

        /// <summary>The monitor less the taskbar and docked bars, in virtual-screen device pixels.</summary>
        public Rectangle WorkArea { get; }

        /// <summary>The monitor's DPI.</summary>
        public int Dpi { get; }

        /// <summary>Whether this is the primary monitor.</summary>
        public bool IsPrimary { get; }
    }

    /// <summary>
    /// The key a remembered placement is kept under: the window's place is remembered per monitor layout, because positions
    /// depend on this machine's monitors (design 3.10).
    /// </summary>
    public static class MonitorLayout
    {
        /// <summary>
        /// One string per layout: each monitor as "X,Y,WxH@DPI" from its bounds, in the invariant culture, sorted ordinally
        /// and joined by ";", so the order the monitors are listed in does not change the key.
        /// </summary>
        /// <exception cref="ArgumentException">The list is null or empty.</exception>
        public static string KeyOf(IEnumerable<MonitorInfo> monitors)
        {
            var parts = monitors?.Select(Part).ToList();
            if (parts == null || parts.Count == 0) throw new ArgumentException("A layout has at least one monitor.", nameof(monitors));
            parts.Sort(StringComparer.Ordinal);
            return string.Join(";", parts);
        }

        private static string Part(MonitorInfo m) =>
            string.Format(CultureInfo.InvariantCulture, "{0},{1},{2}x{3}@{4}", m.Bounds.X, m.Bounds.Y, m.Bounds.Width, m.Bounds.Height, m.Dpi);
    }
}
