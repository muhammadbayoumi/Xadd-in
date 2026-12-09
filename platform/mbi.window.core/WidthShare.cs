using System;

namespace mbi.window.core
{
    /// <summary>
    /// How the window's width is shared between the sidebar (B), the page (C), the side pane (D) and the Activity
    /// panel (D5), by the sizes the owner approved on 2026-12-09 (<see cref="WindowSizes"/>). As the window narrows:
    /// <list type="number">
    /// <item><description>the Activity panel hides under <see cref="WindowSizes.ActivityPanelShownFrom"/>;</description></item>
    /// <item><description>the sidebar hides at <see cref="WindowSizes.SidebarHiddenUpTo"/> or narrower, or sooner where the
    /// page would fall under <see cref="WindowSizes.PageFloor"/>;</description></item>
    /// <item><description>then the side pane narrows, down to <see cref="WindowSizes.SidePaneNarrowest"/>.</description></item>
    /// </list>
    /// The page takes the rest, so it and the parts beside it add up to the window's width, and it keeps its floor at
    /// the window's minimum width and wider. Under the minimum width, which the window does not narrow to, the floor gives
    /// way and no part goes below 0. A part that hides or narrows keeps the width the user gave it, and takes it again
    /// when the window widens. The side pane and the Activity panel take turns, as Supabase's panels do, until Claude
    /// is measured with both open. StationX's shell design shares the width another way
    /// (docs/stationx/design-shell.md 5.3 and 5.5); #275 records which one governs. Not thread-safe: the window uses
    /// it on its UI thread.
    /// </summary>
    public sealed class WidthShare
    {
        private readonly int _sidebarWidth;
        private int _width;
        private int _sidePaneWidth;
        private bool _sidebarOn = true;
        private bool _sidebarOverPage;
        private bool _sidePaneOpen;
        private bool _activityPanelOpen;

        /// <summary>Starts a window with its sidebar on and both panels closed.</summary>
        /// <param name="width">The window's width now.</param>
        /// <param name="sidebarWidth">The sidebar's width, as the user left it.</param>
        /// <param name="sidePaneWidth">The side pane's width, as the user left it.</param>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="width"/> is under 0, <paramref name="sidebarWidth"/> is not over 0, or
        /// <paramref name="sidePaneWidth"/> is under <see cref="WindowSizes.SidePaneNarrowest"/>.
        /// </exception>
        public WidthShare(int width, int sidebarWidth, int sidePaneWidth)
        {
            RequireWidth(width);
            if (sidebarWidth <= 0)
                throw new ArgumentOutOfRangeException(nameof(sidebarWidth), sidebarWidth, "The sidebar needs a width over 0.");
            if (sidePaneWidth < WindowSizes.SidePaneNarrowest)
                throw new ArgumentOutOfRangeException(nameof(sidePaneWidth), sidePaneWidth,
                    "The side pane is at least " + WindowSizes.SidePaneNarrowest + " wide.");
            _width = width;
            _sidebarWidth = sidebarWidth;
            _sidePaneWidth = sidePaneWidth;
        }

        /// <summary>The window's width now.</summary>
        public int Width => _width;

        /// <summary>
        /// The user's choice to show the sidebar, which shows wherever it has room. The window's width can hide it
        /// without changing the choice.
        /// </summary>
        public bool SidebarOn => _sidebarOn;

        /// <summary>
        /// Whether the sidebar is drawn over the page, which keeps its width: the toggle's answer where the sidebar has
        /// no room. It closes by the toggle, or once the sidebar has room again.
        /// </summary>
        public bool SidebarOverPage => _sidebarOverPage;

        /// <summary>Whether the side pane is open. Opening it closes the Activity panel.</summary>
        public bool SidePaneOpen => _sidePaneOpen;

        /// <summary>
        /// Whether the Activity panel is open. Opening it closes the side pane. Open, it still hides under
        /// <see cref="WindowSizes.ActivityPanelShownFrom"/>.
        /// </summary>
        public bool ActivityPanelOpen => _activityPanelOpen;

        /// <summary>
        /// The sidebar's width as drawn: beside the page, or over it (<see cref="SidebarOverPage"/>), or 0 when it is
        /// not drawn.
        /// </summary>
        public int SidebarWidth => SidebarBeside() > 0 || _sidebarOverPage ? _sidebarWidth : 0;

        /// <summary>The page's width: what the parts beside it leave.</summary>
        public int PageWidth => _width - SidebarBeside() - SidePane() - ActivityPanel();

        /// <summary>The side pane's width as drawn, or 0 while it is closed.</summary>
        public int SidePaneWidth => SidePane();

        /// <summary>The Activity panel's width as drawn, or 0 while it is closed or hidden.</summary>
        public int ActivityPanelWidth => ActivityPanel();

        /// <summary>
        /// Whether A1 shows its mode switch: only while the sidebar takes its width beside the page. Claude's goes when
        /// the window's width hides the sidebar; what its toggle does to the switch is not measured yet. A1 keeps its
        /// menu, the sidebar toggle, back and forward at every width.
        /// </summary>
        public bool ShowsModeSwitch => SidebarBeside() > 0;

        /// <summary>Takes the window's new width.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="width"/> is under 0.</exception>
        public void Resize(int width)
        {
            RequireWidth(width);
            _width = width;
            Settle();
        }

        /// <summary>
        /// A1's sidebar toggle. Where the sidebar has room, it turns the sidebar on or off. Where it has none, it opens
        /// the sidebar over the page, or closes it, as Supabase's and Microsoft's do, until Claude's is measured there.
        /// </summary>
        public void ToggleSidebar()
        {
            if (SidebarHasRoom())
                _sidebarOn = !_sidebarOn;
            else
                _sidebarOverPage = !_sidebarOverPage;
        }

        /// <summary>Opens the side pane, and closes the Activity panel.</summary>
        public void OpenSidePane()
        {
            _sidePaneOpen = true;
            _activityPanelOpen = false;
            Settle();
        }

        /// <summary>Closes the side pane.</summary>
        public void CloseSidePane()
        {
            _sidePaneOpen = false;
            Settle();
        }

        /// <summary>Opens the Activity panel, and closes the side pane.</summary>
        public void OpenActivityPanel()
        {
            _activityPanelOpen = true;
            _sidePaneOpen = false;
            Settle();
        }

        /// <summary>Closes the Activity panel.</summary>
        public void CloseActivityPanel()
        {
            _activityPanelOpen = false;
            Settle();
        }

        /// <summary>
        /// Moves the side pane's edge. The pane takes <paramref name="width"/>, but stops at
        /// <see cref="WindowSizes.SidePaneNarrowest"/> and where the page would fall under its floor. It keeps the width
        /// it took as the window narrows and widens.
        /// </summary>
        /// <exception cref="InvalidOperationException">The side pane is closed.</exception>
        public void DragSidePane(int width)
        {
            if (!_sidePaneOpen)
                throw new InvalidOperationException("The side pane is closed, so it has no edge to drag.");
            int widest = _width - SidebarBeside() - WindowSizes.PageFloor;
            _sidePaneWidth = Math.Max(WindowSizes.SidePaneNarrowest, Math.Min(width, widest));
            Settle();
        }

        private int ActivityPanel()
        {
            return _activityPanelOpen && _width >= WindowSizes.ActivityPanelShownFrom ? WindowSizes.ActivityPanelWidth : 0;
        }

        // The sidebar hides before the side pane narrows, so its room is counted with the pane at the user's width.
        // Counted in long: two widths near int.MaxValue would otherwise wrap around and seem to leave room.
        private bool SidebarHasRoom()
        {
            long pane = _sidePaneOpen ? _sidePaneWidth : 0;
            return _width > WindowSizes.SidebarHiddenUpTo
                   && _width - (long)_sidebarWidth - pane - ActivityPanel() >= WindowSizes.PageFloor;
        }

        private int SidebarBeside()
        {
            return _sidebarOn && SidebarHasRoom() ? _sidebarWidth : 0;
        }

        // The sidebar shows only where the side pane fits at the user's width, and the Activity panel never shows beside
        // the side pane, so only the page's floor narrows the pane: down to its narrowest, and under the window's minimum
        // width, to the window's width.
        private int SidePane()
        {
            if (!_sidePaneOpen)
                return 0;
            int pane = Math.Max(WindowSizes.SidePaneNarrowest, Math.Min(_sidePaneWidth, _width - WindowSizes.PageFloor));
            return Math.Min(_width, pane);
        }

        // The sidebar over the page stands in for a sidebar with no room, so it closes once the sidebar has room.
        private void Settle()
        {
            if (SidebarHasRoom())
                _sidebarOverPage = false;
        }

        private static void RequireWidth(int width)
        {
            if (width < 0)
                throw new ArgumentOutOfRangeException(nameof(width), width, "A window's width is not under 0.");
        }
    }
}
