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
    /// Two windows share their width by it. In today's window, which the constructor starts, no edge is dragged, and the
    /// sidebar and the side pane keep their widths until the sidebar hides. In the web window
    /// (<see cref="WithDraggedEdges"/>, #1969) the user drags both edges, and the two give way first: a side pane dragged
    /// wide goes down to <see cref="WindowSizes.DraggedSidePaneNarrowest"/>, and then the sidebar to
    /// <see cref="WindowSizes.SidebarNarrowest"/> before it hides. Everything else holds for both.
    /// <para>
    /// A sidebar the user turned off hides fully by default, as Claude's does (<see cref="SidebarCollapse.Hidden"/>, the
    /// owner's decision of 2026-12-18, #807 -7846441125). Where <see cref="Collapse"/> is set to its icons
    /// (<see cref="SidebarCollapse.Icons"/>), it leaves them beside the page, <see cref="WindowSizes.SidebarCompactWidth"/>
    /// wide, wherever the window is wider than <see cref="WindowSizes.SidebarHiddenUpTo"/>: NavigationView's menu button
    /// closes its open pane to its compact one in <c>Left</c> mode (#807, settled by the source on #181 -7741202976). A
    /// sidebar that is on and has no room hides, as the owner approved it on 2026-12-09, beside a side pane too.
    /// The page takes the rest, so it and the parts beside it add up to the window's width, and it keeps its floor at
    /// the window's minimum width and wider. Under the minimum width, which today's window does not narrow to, the
    /// floor gives way and no part goes below 0. The web window is under it where its screen is too small for its
    /// smallest window, as where Windows' text is big (#2336): with the pane open, it then has the page's room
    /// (<see cref="Expanded"/>). A part that hides or narrows keeps the width the user gave it, and takes it again
    /// when the window widens. The side pane and the Activity panel take turns, as Supabase's panels do, until Claude is
    /// measured with both open. StationX's design shares the width another way (docs/stationx/STATIONX-DESIGN.md 3.4.2
    /// and 3.4.4, which win over their long form, design-shell.md 5.3 and 5.5); #275 records which one governs. Not
    /// thread-safe: the window uses it on its UI thread.
    /// </para>
    /// </summary>
    public sealed class WidthShare
    {
        // Whether the user drags the sidebar's and the side pane's edges: the web window. Today's window does not.
        private readonly bool _edgesDragged;
        private int _sidebarWidth;
        private int _width;
        private int _sidePaneWidth;
        private bool _paneDragged;
        // For one collapse only. The user's own width stays in _sidePaneWidth, even if the window narrows.
        private int? _sharedPaneWidth;
        private bool _sidebarOn = true;
        private bool _sidebarOverPage;
        private bool _sidePaneOpen;
        private bool _activityPanelOpen;
        private SidebarCollapse _collapse = SidebarCollapse.Hidden;
        private PaneDock _dock;
        private bool _expanded;

        /// <summary>Starts today's window, whose edges are not dragged, with its sidebar on and both panels closed.</summary>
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

        // The web window, its widths within what the edges are dragged to.
        private WidthShare(int width, int sidebarWidth, int sidePaneWidth, bool edgesDragged)
            : this(width, sidebarWidth, sidePaneWidth)
        {
            _edgesDragged = edgesDragged;
        }

        /// <summary>
        /// Starts the web window, whose user drags the sidebar's and the side pane's edges, with its sidebar on and both
        /// panels closed. The two widths come from a file, so one past what its edge is dragged to takes the nearest.
        /// </summary>
        /// <param name="width">The window's width now.</param>
        /// <param name="sidebarWidth">The sidebar's width as the user left it (<see cref="KeptSidebarWidth"/>), or null where they never dragged it: <see cref="WindowSizes.SidebarWidth"/>.</param>
        /// <param name="sidePaneWidth">The side pane's width as the user left it (<see cref="KeptSidePaneWidth"/>), or null where they never dragged it: <see cref="WindowSizes.DraggedSidePaneNarrowest"/>.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="width"/> is under 0.</exception>
        public static WidthShare WithDraggedEdges(int width, int? sidebarWidth, int? sidePaneWidth)
        {
            return new WidthShare(width,
                Math.Max(WindowSizes.SidebarNarrowest, Math.Min(WindowSizes.SidebarWidest, sidebarWidth ?? WindowSizes.SidebarWidth)),
                Math.Max(WindowSizes.DraggedSidePaneNarrowest, sidePaneWidth ?? WindowSizes.DraggedSidePaneNarrowest),
                true) { _paneDragged = sidePaneWidth.HasValue };
        }

        /// <summary>The window's width now.</summary>
        public int Width => _width;

        /// <summary>
        /// The user's choice to show the sidebar, which shows wherever it has room. The window's width can hide it
        /// without changing the choice; the toggle's latest press sets it, at any width (<see cref="ToggleSidebar()"/>).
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
        public int PageWidth => Expanded ? 0 : _width - SidebarBeside() - SidePane() - ActivityPanel();

        /// <summary>
        /// Whether the side pane sits on the page's left, between the sidebar and the page (G6.1, the owner's
        /// «يمين ويسار (مُوصى به)», #900): it takes the same width either side.
        /// </summary>
        public bool PaneOnLeft => _dock == PaneDock.Left;

        /// <summary>Which edge the pane will occupy after a restore.</summary>
        public PaneDock Dock => _dock;

        /// <summary>Whether the pane and page share the same column.</summary>
        public bool Stacked => _dock == PaneDock.Top || _dock == PaneDock.Bottom;

        /// <summary>
        /// Whether the side pane is expanded (G6.2, #306 -7749688133): it takes the window beside the sidebar and the page
        /// is hidden, the one place the page goes under <see cref="WindowSizes.PageFloor"/>. Pressed again, or the pane
        /// closed, the three parts come back at the widths the user had. The web window's is so by itself under
        /// <see cref="WindowSizes.MinimumWidth"/> with the pane open (#2336), whatever the user chose: the page's floor
        /// would squeeze it out of a window the screen has no more room for.
        /// </summary>
        public bool Expanded => _expanded || TooNarrowForThePage();

        /// <summary>Puts the side pane on the page's left or right (G6.1).</summary>
        public void PlacePane(bool left) => PlacePane(left ? PaneDock.Left : PaneDock.Right);

        /// <summary>Places the pane beside, above or below the page, without changing its saved width.</summary>
        public void PlacePane(PaneDock dock)
        {
            if (!Enum.IsDefined(typeof(PaneDock), dock)) throw new ArgumentOutOfRangeException(nameof(dock));
            _dock = dock;
            Settle();
        }

        /// <summary>
        /// Expands the open side pane, or restores the three parts (G6.2, Ctrl+Shift+\). Under the minimum width, where the
        /// pane has the page's room whatever the user chose, it changes nothing: the choice comes back as it was once the
        /// window is wider.
        /// </summary>
        /// <exception cref="InvalidOperationException">The side pane is closed.</exception>
        public void ToggleExpand()
        {
            if (!_sidePaneOpen)
                throw new InvalidOperationException("The side pane is closed, so it has nothing to expand.");
            if (TooNarrowForThePage()) return;
            _expanded = !_expanded;
            Settle();
        }

        /// <summary>The side pane's width as drawn, or 0 while it is closed.</summary>
        public int SidePaneWidth => Stacked && _sidePaneOpen ? _width - SidebarBeside() : SidePane();

        /// <summary>
        /// The widest the sidebar's edge is dragged now: <see cref="WindowSizes.SidebarWidest"/>, or less where the page
        /// would fall under its floor beside the pane or the Activity panel as drawn. Beside an expanded pane it leaves room
        /// for the page and the pane at its narrowest to come back. Where the edge cannot be dragged, the drawn width.
        /// </summary>
        public int SidebarDragLimit => !_edgesDragged || !SidebarOpenBeside()
            ? SidebarWidth
            : Math.Min(WindowSizes.SidebarWidest,
                _width - WindowSizes.PageFloor - (Expanded ? SidePaneLeast() : SidePane()) - ActivityPanel());

        /// <summary>
        /// The widest the side pane's edge is dragged now: where the page is at its floor beside the sidebar as drawn. Where
        /// the edge cannot be dragged, the drawn width.
        /// </summary>
        public int SidePaneDragLimit => SidePaneIsDragged() ? _width - WindowSizes.PageFloor - SidebarBeside() : SidePane();

        /// <summary>
        /// The sidebar's width as the user left it, for <see cref="WithDraggedEdges"/> the next time, or null where it is the
        /// opening one, and in today's window. Only a drag or a double click changes it, never the window's own width.
        /// </summary>
        public int? KeptSidebarWidth => _edgesDragged && _sidebarWidth != WindowSizes.SidebarWidth ? _sidebarWidth : (int?)null;

        /// <summary>
        /// The side pane's width as the user left it, for <see cref="WithDraggedEdges"/> the next time, or null where it is
        /// the opening one and they never dragged it there, and in today's window. A drag of either edge or a double click
        /// changes it, never the window's own width.
        /// </summary>
        public int? KeptSidePaneWidth => _edgesDragged && (_paneDragged || _sidePaneWidth != WindowSizes.DraggedSidePaneNarrowest) ? _sidePaneWidth : (int?)null;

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
        public void ToggleSidebar() => ToggleSidebar(false);

        /// <summary>
        /// In the web window a collapse beside the active drawing gives it half the space the sidebar frees
        /// until the user chooses a pane width. Opening the sidebar returns both to their usual widths.
        /// </summary>
        public void ToggleSidebar(bool shareWithPane)
        {
            if (SidebarHasRoom())
            {
                _sharedPaneWidth = null;
                if (shareWithPane && _edgesDragged && !_paneDragged && _sidebarOn && _sidePaneOpen && !Expanded && !Stacked)
                {
                    int left = _collapse == SidebarCollapse.Icons ? WindowSizes.SidebarCompactWidth : 0;
                    _sharedPaneWidth = SidePane() + (SidebarBeside() - left) / 2;
                }
                _sidebarOn = !_sidebarOn;
            }
            else
            {
                _sidebarOverPage = !_sidebarOverPage;
                _sidebarOn = _sidebarOverPage;
            }
        }

        /// <summary>
        /// Drags the sidebar's edge to a width, which stops at <see cref="WindowSizes.SidebarNarrowest"/> and at
        /// <see cref="SidebarDragLimit"/>. The side pane keeps the width it is drawn at, so its edge is not pushed. A drag
        /// that does not move the edge, or a sidebar that is not beside the page, changes nothing.
        /// </summary>
        /// <param name="width">The width the pointer or a key asks for, in logical pixels.</param>
        /// <exception cref="InvalidOperationException">Today's window: its edges are not dragged.</exception>
        public void DragSidebar(int width)
        {
            RequireDraggedEdges();
            if (!SidebarOpenBeside())
                return;
            int to = Math.Max(WindowSizes.SidebarNarrowest, Math.Min(width, SidebarDragLimit));
            if (to == SidebarBeside())
                return;
            if (_sidePaneOpen && !Expanded && !Stacked)
                _sidePaneWidth = SidePane();
            _sidebarWidth = to;
        }

        /// <summary>
        /// Drags the side pane's edge to a width, which stops at <see cref="WindowSizes.DraggedSidePaneNarrowest"/> and at
        /// <see cref="SidePaneDragLimit"/>. A drag that does not move the edge changes nothing, nor does one of a pane that
        /// is closed or expanded, or that the window leaves under its narrowest.
        /// </summary>
        /// <param name="width">The width the pointer or a key asks for, in logical pixels.</param>
        /// <exception cref="InvalidOperationException">Today's window: its edges are not dragged.</exception>
        public void DragSidePane(int width)
        {
            RequireDraggedEdges();
            if (!SidePaneIsDragged())
                return;
            int to = Math.Max(WindowSizes.DraggedSidePaneNarrowest, Math.Min(width, SidePaneDragLimit));
            if (to == SidePane())
                return;
            _paneDragged = true;
            _sharedPaneWidth = null;
            _sidePaneWidth = to;
        }

        /// <summary>
        /// The double click on the sidebar's edge: its opening width again, <see cref="WindowSizes.SidebarWidth"/>. It is not
        /// a drag, so the window shares its width anew, the side pane's too.
        /// </summary>
        /// <exception cref="InvalidOperationException">Today's window: its edges are not dragged.</exception>
        public void RestoreSidebarWidth()
        {
            RequireDraggedEdges();
            _sidebarWidth = WindowSizes.SidebarWidth;
        }

        /// <summary>
        /// The double click on the side pane's edge: its opening width again,
        /// <see cref="WindowSizes.DraggedSidePaneNarrowest"/>, and the window shares its width anew.
        /// </summary>
        /// <exception cref="InvalidOperationException">Today's window: its edges are not dragged.</exception>
        public void RestoreSidePaneWidth()
        {
            RequireDraggedEdges();
            _paneDragged = false;
            _sharedPaneWidth = null;
            _sidePaneWidth = WindowSizes.DraggedSidePaneNarrowest;
        }

        /// <summary>Opens the side pane, and closes the Activity panel.</summary>
        public void OpenSidePane()
        {
            _sidePaneOpen = true;
            _activityPanelOpen = false;
            Settle();
        }

        /// <summary>A title tab occupies all the page's room even after a narrow window grows.</summary>
        public void OpenFullPane()
        {
            _expanded = true;
            OpenSidePane();
        }

        /// <summary>Closes the side pane.</summary>
        public void CloseSidePane()
        {
            _sharedPaneWidth = null;
            _sidePaneOpen = false;
            _expanded = false;
            Settle();
        }

        /// <summary>Opens the Activity panel, and closes the side pane.</summary>
        public void OpenActivityPanel()
        {
            _sharedPaneWidth = null;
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

        // The narrowest each part becomes before the sidebar hides. In today's window neither gives way before that, so
        // each is its own width, and one rule serves both windows.
        private int SidebarLeast() => _edgesDragged ? WindowSizes.SidebarNarrowest : _sidebarWidth;

        private int SidePaneLeast() => Stacked ? 0 : _edgesDragged ? WindowSizes.DraggedSidePaneNarrowest : _sidePaneWidth;

        // Whether the window is under its minimum width with the pane open, which only the web window can be: its screen is too
        // small for the smallest window where Windows' text is big (#2336). The pane then has the page's room, as an expanded
        // one does, and the user's own choice is left as it was.
        private bool TooNarrowForThePage() => _edgesDragged && _sidePaneOpen && !Stacked && _width < WindowSizes.MinimumWidth;

        // Whether the side pane's edge is dragged now: it is beside the page, and the window has room for it at its
        // narrowest or wider.
        private bool SidePaneIsDragged()
            => _edgesDragged && _sidePaneOpen && !Expanded && SidePane() >= WindowSizes.DraggedSidePaneNarrowest;

        private void RequireDraggedEdges()
        {
            if (!_edgesDragged)
                throw new InvalidOperationException("Today's window has no edge to drag.");
        }

        // The Activity panel gives way first: it hides wherever a sidebar that is on would not fit beside it at its
        // narrowest, whether or not the sidebar then has room itself, so neither comes back as the window narrows. With
        // dragged edges the sidebar always fits. The side pane is not counted, since the two take turns. Counted in long,
        // as in SidebarHasRoom.
        private int ActivityPanel()
        {
            if (!_activityPanelOpen || _width < WindowSizes.ActivityPanelShownFrom)
                return 0;
            bool fitsBesideTheSidebar =
                _width - (long)SidebarLeast() - WindowSizes.ActivityPanelWidth >= WindowSizes.PageFloor;
            return _sidebarOn && !fitsBesideTheSidebar ? 0 : WindowSizes.ActivityPanelWidth;
        }

        // The room the sidebar would have if it were on: the toggle asks it while the sidebar is off. It hides only where
        // it does not fit at its narrowest beside the open side pane at its own: in today's window both are the user's
        // widths. The Activity panel gives way to the sidebar, so it does not count. Counted in long: two widths near
        // int.MaxValue would otherwise wrap around and seem to leave room.
        private bool SidebarHasRoom()
        {
            long pane = _sidePaneOpen ? SidePaneLeast() : 0;
            return _width > WindowSizes.SidebarHiddenUpTo && _width - (long)SidebarLeast() - pane >= WindowSizes.PageFloor;
        }

        private bool SidebarOpenBeside()
        {
            return _sidebarOn && SidebarHasRoom();
        }

        // What the sidebar takes of the page's width: while it is open beside the page, the user's width, or what is left
        // beside the page's floor, the open pane at its narrowest and the Activity panel, whichever is smaller. In today's
        // window what is left is never the smaller. Its icons' width while it is off, and nothing while it is hidden or
        // drawn over the page.
        private int SidebarBeside()
        {
            if (SidebarOpenBeside())
                return Math.Min(_sidebarWidth,
                    _width - WindowSizes.PageFloor - (_sidePaneOpen ? SidePaneLeast() : 0) - ActivityPanel());
            return SidebarCompact ? WindowSizes.SidebarCompactWidth : 0;
        }

        // The open sidebar shows only where the side pane fits beside it: at the user's width in today's window, and at 332
        // or more where the edges are dragged. The Activity panel never shows beside the side pane, so only the page's floor
        // narrows the pane, the sidebar's icons counted: down to its narrowest, which the icons leave room for wider than
        // 700, and under the window's minimum width, to the window's width.
        private int SidePane()
        {
            // The width taken away from the page. A stacked pane uses the same column.
            if (!_sidePaneOpen || Stacked)
                return 0;
            if (Expanded)
                return Math.Max(0, _width - SidebarBeside());
            int pane = Math.Max(WindowSizes.SidePaneNarrowest,
                Math.Min(_sharedPaneWidth ?? _sidePaneWidth, _width - SidebarBeside() - WindowSizes.PageFloor));
            return Math.Min(_width, pane);
        }

        // The sidebar over the page stands in for a sidebar with no room, so it closes once the sidebar has room, which
        // then shows beside the page: the press that opened it also turned it on.
        private void Settle()
        {
            if (SidebarHasRoom())
            {
                _sidebarOverPage = false;
                if (_sidebarOn) _sharedPaneWidth = null;
            }
        }

        private static void RequireWidth(int width)
        {
            if (width < 0)
                throw new ArgumentOutOfRangeException(nameof(width), width, "A window's width is not under 0.");
        }
    }
}
