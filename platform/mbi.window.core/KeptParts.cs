using System;

namespace mbi.window.core
{
    /// <summary>
    /// The web window remembers its pane position and dragged sizes between openings. Each size is in logical pixels,
    /// or null where the user has kept the default. Docking a pane above the page leaves its side width alone.
    /// </summary>
    public sealed class KeptParts : IEquatable<KeptParts>
    {
        /// <summary>Makes what is kept of the window's parts.</summary>
        /// <param name="sidebarWidth">The width the user dragged the sidebar to, 1 or more, or null.</param>
        /// <param name="sidePaneWidth">The width the user dragged the side pane to, 1 or more, or null.</param>
        /// <param name="paneOnLeft">Whether the side pane sits on the page's left.</param>
        /// <exception cref="ArgumentOutOfRangeException">A width is under 1.</exception>
        public KeptParts(int? sidebarWidth, int? sidePaneWidth, bool paneOnLeft)
            : this(sidebarWidth, sidePaneWidth, paneOnLeft ? PaneDock.Left : PaneDock.Right, null) { }

        /// <summary>The saved position and the three independent sizes.</summary>
        public KeptParts(int? sidebarWidth, int? sidePaneWidth, PaneDock dock, int? sidePaneHeight)
        {
            if (sidebarWidth < 1)
                throw new ArgumentOutOfRangeException(nameof(sidebarWidth), sidebarWidth, "A kept width is 1 or more.");
            if (sidePaneWidth < 1)
                throw new ArgumentOutOfRangeException(nameof(sidePaneWidth), sidePaneWidth, "A kept width is 1 or more.");
            if (sidePaneHeight < 1)
                throw new ArgumentOutOfRangeException(nameof(sidePaneHeight), sidePaneHeight, "A kept height is 1 or more.");
            if (!Enum.IsDefined(typeof(PaneDock), dock))
                throw new ArgumentOutOfRangeException(nameof(dock));
            SidebarWidth = sidebarWidth;
            SidePaneWidth = sidePaneWidth;
            Dock = dock;
            SidePaneHeight = sidePaneHeight;
        }

        /// <summary>The width the user dragged the sidebar to, or null where they never did.</summary>
        public int? SidebarWidth { get; }

        /// <summary>The width the user dragged the side pane to, or null where they never did.</summary>
        public int? SidePaneWidth { get; }

        /// <summary>Whether the side pane sits on the page's left (<see cref="WidthShare.PaneOnLeft"/>).</summary>
        public bool PaneOnLeft => Dock == PaneDock.Left;

        /// <summary>The side of the page chosen for the pane.</summary>
        public PaneDock Dock { get; }

        /// <summary>The height chosen for a pane above or below the page, or null for automatic sizing.</summary>
        public int? SidePaneHeight { get; }

        /// <summary>A window nobody changed: neither edge dragged, and the pane on the right, as <see cref="WidthShare"/> starts.</summary>
        public static KeptParts Install { get; } = new KeptParts(null, null, false);

        /// <summary>Whether two have the same values.</summary>
        public static bool operator ==(KeptParts left, KeptParts right)
        {
            return ReferenceEquals(left, null) ? ReferenceEquals(right, null) : left.Equals(right);
        }

        /// <summary>Whether two differ in a value.</summary>
        public static bool operator !=(KeptParts left, KeptParts right)
        {
            return !(left == right);
        }

        /// <summary>Whether the other has the same values.</summary>
        /// <param name="other">The other, or null.</param>
        public bool Equals(KeptParts other)
        {
            return !ReferenceEquals(other, null)
                && SidebarWidth == other.SidebarWidth
                && SidePaneWidth == other.SidePaneWidth
                && SidePaneHeight == other.SidePaneHeight
                && Dock == other.Dock;
        }

        /// <summary>Whether the object is one with the same values.</summary>
        /// <param name="obj">The object, or null.</param>
        public override bool Equals(object obj)
        {
            return Equals(obj as KeptParts);
        }

        /// <summary>A hash from the saved values.</summary>
        public override int GetHashCode()
        {
            unchecked
            {
                return (((SidebarWidth ?? 0) * 31 + (SidePaneWidth ?? 0)) * 31 + (SidePaneHeight ?? 0)) * 31 + (int)Dock;
            }
        }
    }
}
