using System;

namespace mbi.window.core
{
    /// <summary>
    /// How the window's width is shared between the sidebar (B), the page (C), the side pane (D) and the Activity
    /// panel (D5), by the sizes the owner approved on 2026-12-09 (<see cref="WindowSizes"/>). As the window narrows:
    /// <list type="number">
    /// <item><description>the Activity panel hides under <see cref="WindowSizes.ActivityPanelShownFrom"/>, and wherever a
    /// sidebar that is on would not fit beside it, so no part hides and comes back as the window narrows (the owner's
    /// choice of 2026-12-09, #281);</description></item>
    /// <item><description>the sidebar hides at <see cref="WindowSizes.SidebarHiddenUpTo"/> or narrower, or sooner where the
    /// page would fall under <see cref="WindowSizes.PageFloor"/>;</description></item>
    /// <item><description>then the side pane narrows, down to <see cref="WindowSizes.SidePaneNarrowest"/>.</description></item>
    /// </list>
    /// A sidebar the user turned off hides fully by default, as Claude's does (<see cref="SidebarCollapse.Hidden"/>, the
    /// owner's decision of 2026-12-18, #807 -7846441125). Where <see cref="Collapse"/> is set to its icons
    /// (<see cref="SidebarCollapse.Icons"/>), it leaves them beside the page, <see cref="WindowSizes.SidebarCompactWidth"/>
    /// wide, wherever the window is wider than <see cref="WindowSizes.SidebarHiddenUpTo"/>: NavigationView's menu button
    /// closes its open pane to its compact one in <c>Left</c> mode (#807, settled by the source on #181 -7741202976). A
    /// sidebar that is on and has no room hides, as the owner approved it on 2026-12-09, beside a side pane too.
    /// The page takes the rest, so it and the parts beside it add up to the window's width, and it keeps its floor at
    /// the window's minimum width and wider. Under the minimum width, which the window does not narrow to, the floor gives
    /// way and no part goes below 0. A part that hides or narrows keeps the width the user gave it, and takes it again
    /// when the window widens. The side pane and the Activity panel take turns, as Supabase's panels do, until Claude
    /// is measured with both open. StationX's design shares the width another way (docs/stationx/STATIONX-DESIGN.md 3.4.2
    /// and 3.4.4, which win over their long form, design-shell.md 5.3 and 5.5); #275 records which one governs. Not
    /// thread-safe: the window uses it on its UI thread.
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
        private SidebarCollapse _collapse = SidebarCollapse.Hidden;
        private bool _paneOnLeft;
        private bool _expanded;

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
        /// without changing the choice; the toggle's latest press sets it, at any width (<see cref="ToggleSidebar"/>).
        /// </summary>
        public bool SidebarOn => _sidebarOn;

        /// <summary>
        /// Whether the sidebar is drawn over the page, which keeps its width: the toggle's answer where the sidebar has
        /// no room. It closes by the toggle, or once the sidebar has room again, where it shows beside the page instead.
        /// </summary>
        public bool SidebarOverPage => _sidebarOverPage;

        /// <summary>Whether the side pane is open. Opening it closes the Activity panel.</summary>
        public bool SidePaneOpen => _sidePaneOpen;

        /// <summary>
        /// Whether the Activity panel is open. Opening it closes the side pane. Open, it still hides under
        /// <see cref="WindowSizes.ActivityPanelShownFrom"/>, and where a sidebar that is on would not fit beside it.
        /// </summary>
        public bool ActivityPanelOpen => _activityPanelOpen;

        /// <summary>
        /// The sidebar's width as drawn: open beside the page, or over it (<see cref="SidebarOverPage"/>), or its icons
        /// only (<see cref="SidebarCompact"/>), or 0 when it is not drawn.
        /// </summary>
        public int SidebarWidth => _sidebarOverPage ? _sidebarWidth : SidebarBeside();

        /// <summary>
        /// What a sidebar turned off leaves beside the page: nothing (the default, as Claude) or its icons. F's Window row
        /// will set it, and nothing stores it until then (#807 -7861734826); it changes nothing while the sidebar is on.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">The value is not one of <see cref="SidebarCollapse"/>'s.</exception>
        public SidebarCollapse Collapse
        {
            get => _collapse;
            set
            {
                if (value != SidebarCollapse.Hidden && value != SidebarCollapse.Icons)
                    throw new ArgumentOutOfRangeException(nameof(value), value, "The sidebar collapses to nothing or to its icons.");
                _collapse = value;
            }
        }

        /// <summary>
        /// Whether the sidebar is drawn with its icons only, <see cref="WindowSizes.SidebarCompactWidth"/> wide, beside
        /// the page: while it is off, its <see cref="Collapse"/> is <see cref="SidebarCollapse.Icons"/>, and the window is
        /// wider than <see cref="WindowSizes.SidebarHiddenUpTo"/>.
        /// </summary>
        public bool SidebarCompact => !_sidebarOn && _collapse == SidebarCollapse.Icons && _width > WindowSizes.SidebarHiddenUpTo;

        /// <summary>The page's width: what the parts beside it leave; 0 while the pane is expanded (G6.2).</summary>
        public int PageWidth => _expanded ? 0 : _width - SidebarBeside() - SidePane() - ActivityPanel();

        /// <summary>
        /// Whether the side pane sits on the page's left, between the sidebar and the page (G6.1, the owner's
        /// «يمين ويسار (مُوصى به)», #900): it takes the same width either side.
        /// </summary>
        public bool PaneOnLeft => _paneOnLeft;

        /// <summary>
        /// Whether the side pane is expanded (G6.2, #306 -7749688133): it takes the window beside the sidebar and the page
        /// is hidden, the one place the page goes under <see cref="WindowSizes.PageFloor"/>. Pressed again, or the pane
        /// closed, the three parts come back at the widths the user had.
        /// </summary>
        public bool Expanded => _expanded;

        /// <summary>Puts the side pane on the page's left or right (G6.1).</summary>
        public void PlacePane(bool left)
        {
            _paneOnLeft = left;
            Settle();
        }

        /// <summary>Expands the open side pane, or restores the three parts (G6.2, Ctrl+Shift+\).</summary>
        /// <exception cref="InvalidOperationException">The side pane is closed.</exception>
        public void ToggleExpand()
        {
            if (!_sidePaneOpen)
                throw new InvalidOperationException("The side pane is closed, so it has nothing to expand.");
            _expanded = !_expanded;
            Settle();
        }

        /// <summary>The side pane's width as drawn, or 0 while it is closed.</summary>
        public int SidePaneWidth => SidePane();

        /// <summary>The Activity panel's width as drawn, or 0 while it is closed or hidden.</summary>
        public int ActivityPanelWidth => ActivityPanel();

        /// <summary>
        /// Whether A1 shows its mode switch: only while the sidebar is open beside the page, not while it shows its icons
        /// only. Claude's goes when the window's width hides the sidebar; what its toggle does to the switch is not
        /// measured yet. A1 keeps its menu, the sidebar toggle, back and forward at every width.
        /// </summary>
        public bool ShowsModeSwitch => SidebarOpenBeside();

        /// <summary>
        /// Whether the sidebar shows open at its full width, beside the page or over it: what A1's toggle's next press
        /// closes. Otherwise (its icons, or hidden where it has no room) the next press opens it, so the toggle's words
        /// follow this, not <see cref="SidebarOn"/>: at 700 the sidebar is on and hidden, and a press opens it.
        /// </summary>
        public bool SidebarOpen => _sidebarOverPage || SidebarOpenBeside();

        /// <summary>Takes the window's new width.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="width"/> is under 0.</exception>
        public void Resize(int width)
        {
            RequireWidth(width);
            _width = width;
            Settle();
        }

        /// <summary>
        /// A1's sidebar toggle, whose latest press decides whether the sidebar shows. Where the sidebar has room, it
        /// turns the sidebar on or off, and off leaves what <see cref="Collapse"/> says. Where it has none, it
        /// opens the sidebar over the page, or closes it, as
        /// Supabase's and Microsoft's do; once there is room, the sidebar shows beside the page if that press opened it,
        /// as Microsoft's NavigationView does. The owner chose this on 2026-12-09 (#281); it stays provisional until
        /// Claude's toggle is measured at 700 or narrower.
        /// </summary>
        public void ToggleSidebar()
        {
            if (SidebarHasRoom())
            {
                _sidebarOn = !_sidebarOn;
            }
            else
            {
                _sidebarOverPage = !_sidebarOverPage;
                _sidebarOn = _sidebarOverPage;
            }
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
            _expanded = false;
            Settle();
        }

        /// <summary>Opens the Activity panel, and closes the side pane.</summary>
        public void OpenActivityPanel()
        {
            _activityPanelOpen = true;
            _sidePaneOpen = false;
            _expanded = false;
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

        // The Activity panel gives way first: it hides wherever a sidebar that is on would not fit beside it, whether or
        // not the sidebar then has room itself, so neither comes back as the window narrows. The side pane is not
        // counted, since the two take turns. Counted in long, as in SidebarHasRoom.
        private int ActivityPanel()
        {
            if (!_activityPanelOpen || _width < WindowSizes.ActivityPanelShownFrom)
                return 0;
            bool fitsBesideTheSidebar =
                _width - (long)_sidebarWidth - WindowSizes.ActivityPanelWidth >= WindowSizes.PageFloor;
            return _sidebarOn && !fitsBesideTheSidebar ? 0 : WindowSizes.ActivityPanelWidth;
        }

        // The room the sidebar would have if it were on: the toggle asks it while the sidebar is off. The sidebar hides
        // before the side pane narrows, so the pane counts at the user's width; the Activity panel gives way to the
        // sidebar, so it does not count. Counted in long: two widths near int.MaxValue would otherwise wrap around and
        // seem to leave room.
        private bool SidebarHasRoom()
        {
            long pane = _sidePaneOpen ? _sidePaneWidth : 0;
            return _width > WindowSizes.SidebarHiddenUpTo && _width - (long)_sidebarWidth - pane >= WindowSizes.PageFloor;
        }

        private bool SidebarOpenBeside()
        {
            return _sidebarOn && SidebarHasRoom();
        }

        // What the sidebar takes of the page's width: its own width while it is open beside the page, its icons' while
        // it is off, and nothing while it is hidden or drawn over the page.
        private int SidebarBeside()
        {
            if (SidebarOpenBeside())
                return _sidebarWidth;
            return SidebarCompact ? WindowSizes.SidebarCompactWidth : 0;
        }

        // The open sidebar shows only where the side pane fits at the user's width, and the Activity panel never shows
        // beside the side pane, so only the page's floor narrows the pane, the sidebar's icons counted: down to its
        // narrowest, which the icons leave room for wider than 700, and under the window's minimum width, to the
        // window's width.
        private int SidePane()
        {
            if (!_sidePaneOpen)
                return 0;
            if (_expanded)
                return Math.Max(0, _width - SidebarBeside());
            int pane = Math.Max(WindowSizes.SidePaneNarrowest,
                Math.Min(_sidePaneWidth, _width - SidebarBeside() - WindowSizes.PageFloor));
            return Math.Min(_width, pane);
        }

        // The sidebar over the page stands in for a sidebar with no room, so it closes once the sidebar has room, which
        // then shows beside the page: the press that opened it also turned it on.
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
