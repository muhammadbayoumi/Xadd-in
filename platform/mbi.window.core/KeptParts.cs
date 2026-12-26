using System;

namespace mbi.window.core
{
    /// <summary>
    /// What the web window keeps of its parts between two openings: the widths the user dragged the sidebar and the side
    /// pane to, and the side the pane sits on (#1969, 2.11). They are not in <see cref="WindowSettings"/>, whose six
    /// values are those of the Settings sheet. A width is in logical pixels at 100 %, so it holds on every screen, and
    /// null where the user never dragged that edge, so a later change of the opening width reaches them. How far an edge
    /// goes is <see cref="WidthShare"/>'s to say, not this class's. The model does not change; two are equal when their
    /// three values are.
    /// </summary>
    public sealed class KeptParts : IEquatable<KeptParts>
    {
        /// <summary>Makes what is kept of the window's parts.</summary>
        /// <param name="sidebarWidth">The width the user dragged the sidebar to, 1 or more, or null.</param>
        /// <param name="sidePaneWidth">The width the user dragged the side pane to, 1 or more, or null.</param>
        /// <param name="paneOnLeft">Whether the side pane sits on the page's left.</param>
        /// <exception cref="ArgumentOutOfRangeException">A width is under 1.</exception>
        public KeptParts(int? sidebarWidth, int? sidePaneWidth, bool paneOnLeft)
        {
            if (sidebarWidth < 1)
                throw new ArgumentOutOfRangeException(nameof(sidebarWidth), sidebarWidth, "A kept width is 1 or more.");
            if (sidePaneWidth < 1)
                throw new ArgumentOutOfRangeException(nameof(sidePaneWidth), sidePaneWidth, "A kept width is 1 or more.");
            SidebarWidth = sidebarWidth;
            SidePaneWidth = sidePaneWidth;
            PaneOnLeft = paneOnLeft;
        }

        /// <summary>The width the user dragged the sidebar to, or null where they never did.</summary>
        public int? SidebarWidth { get; }

        /// <summary>The width the user dragged the side pane to, or null where they never did.</summary>
        public int? SidePaneWidth { get; }

        /// <summary>Whether the side pane sits on the page's left (<see cref="WidthShare.PaneOnLeft"/>).</summary>
        public bool PaneOnLeft { get; }

        /// <summary>A window nobody changed: neither edge dragged, and the pane on the right, as <see cref="WidthShare"/> starts.</summary>
        public static KeptParts Install { get; } = new KeptParts(null, null, false);

        /// <summary>Whether two have the same three values.</summary>
        public static bool operator ==(KeptParts left, KeptParts right)
        {
            return ReferenceEquals(left, null) ? ReferenceEquals(right, null) : left.Equals(right);
        }

        /// <summary>Whether two differ in a value.</summary>
        public static bool operator !=(KeptParts left, KeptParts right)
        {
            return !(left == right);
        }

        /// <summary>Whether the other has the same three values.</summary>
        /// <param name="other">The other, or null.</param>
        public bool Equals(KeptParts other)
        {
            return !ReferenceEquals(other, null)
                && SidebarWidth == other.SidebarWidth
                && SidePaneWidth == other.SidePaneWidth
                && PaneOnLeft == other.PaneOnLeft;
        }

        /// <summary>Whether the object is one with the same three values.</summary>
        /// <param name="obj">The object, or null.</param>
        public override bool Equals(object obj)
        {
            return Equals(obj as KeptParts);
        }

        /// <summary>A hash from the three values.</summary>
        public override int GetHashCode()
        {
            unchecked
            {
                return ((SidebarWidth ?? 0) * 31 + (SidePaneWidth ?? 0)) * 31 + (PaneOnLeft ? 1 : 0);
            }
        }
    }
}
