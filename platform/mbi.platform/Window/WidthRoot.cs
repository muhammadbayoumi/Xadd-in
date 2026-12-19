using System;
using System.Drawing;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.window.core;

namespace mbi.platform.window
{
    /// <summary>
    /// The window's root under the top row, which shares the width (#754; the stage-2 map, #306 -7769680791): B, the
    /// sidebar; C, the page, with E, the status line, under it only; D, the side pane; and D5, the Activity panel, left to
    /// right. <see cref="WidthShare"/> decides each part's width in logical pixels (<see cref="WindowSizes"/>, oxygen#5
    /// -7550606294) from the window's logical width, the whole logical pixels its client area holds at its DPI
    /// (<see cref="DpiScale.ToLogical"/>). Each part beside the page then takes its width at the DPI
    /// (<see cref="DpiScale.ToPixels"/>), and the page takes the rest, so the parts tile the width; the page keeps its
    /// floor within a pixel of that rounding. The sidebar over the page (<see cref="WidthShare.SidebarOverPage"/>) is
    /// drawn on top of the page, which keeps its width. A part with no width is hidden, so it is neither drawn nor read.
    /// B is 320 open, 48 with its icons only where <see cref="WindowView.SidebarCollapse"/> chooses them, or hidden (W-S6 part 2a, #807;
    /// hidden when turned off by default, the owner's decision of 2026-12-18, #807 -7846441125). B, D and D5 are empty places until W-S6
    /// parts 2b, 2c and 4 put their contents in them; each draws its 1-pixel edge on the page's side, which its width
    /// counts. UI thread only.
    /// </summary>
    internal sealed class WidthRoot : Control
    {
        private readonly WidthShare _share = new WidthShare(0, WindowSizes.SidebarWidth, WindowSizes.SidePaneWidth);
        private readonly Place _sidebar;
        private readonly Control _pageColumn;
        private readonly Place _sidePane;
        private readonly Place _activityPanel;
        private int _dpi = DpiScale.Default;

        /// <param name="theme">The colours the places are filled with.</param>
        /// <param name="page">C, the page, which fills its column above E.</param>
        /// <param name="status">E, the status line, docked under the page.</param>
        /// <exception cref="ArgumentNullException">Any argument is null.</exception>
        public WidthRoot(WindowTheme theme, Control page, StatusLine status)
        {
            if (theme == null) throw new ArgumentNullException(nameof(theme));
            if (page == null) throw new ArgumentNullException(nameof(page));
            if (status == null) throw new ArgumentNullException(nameof(status));

            _sidebar = new Place("Sidebar", edgeOnTheRight: true);
            _sidePane = new Place("Side pane", edgeOnTheRight: false);
            _activityPanel = new Place("Activity panel", edgeOnTheRight: false);
            _pageColumn = new Control();
            page.Dock = DockStyle.Fill;
            status.Dock = DockStyle.Bottom;
            // Fill first, then the edge: WinForms docks the last added first.
            _pageColumn.Controls.Add(page);
            _pageColumn.Controls.Add(status);

            Controls.Add(_sidebar);
            Controls.Add(_pageColumn);
            Controls.Add(_sidePane);
            Controls.Add(_activityPanel);
            // The sidebar over the page is drawn on top of it: the first child is the topmost.
            Controls.SetChildIndex(_sidebar, 0);
            ApplyTheme(theme);
        }

        /// <summary>B, the sidebar's place.</summary>
        public Control Sidebar => _sidebar;

        /// <summary>C with E under it: the page's column.</summary>
        public Control PageColumn => _pageColumn;

        /// <summary>D, the side pane's place.</summary>
        public Control SidePane => _sidePane;

        /// <summary>D5, the Activity panel's place.</summary>
        public Control ActivityPanel => _activityPanel;

        /// <summary>The window's width in whole logical pixels, as the root last shared it.</summary>
        public int LogicalWidth => _share.Width;

        /// <summary>Whether the sidebar shows open, beside the page or over it (<see cref="WidthShare.SidebarOpen"/>), which A1's toggle names.</summary>
        public bool SidebarOpen => _share.SidebarOpen;

        /// <summary>
        /// Raised each time the width has been shared again and the parts laid out by it: after a change, a resize or a
        /// DPI change, so what reads the share (the toggle's words) never lags it.
        /// </summary>
        public event EventHandler Shared;

        /// <summary>Whether the sidebar shows its icons only (<see cref="WidthShare.SidebarCompact"/>).</summary>
        public bool SidebarCompact => _share.SidebarCompact;

        /// <summary>What a sidebar turned off leaves beside the page (<see cref="WidthShare.Collapse"/>).</summary>
        public SidebarCollapse SidebarCollapse => _share.Collapse;

        /// <summary>Whether the side pane is open (<see cref="WidthShare.SidePaneOpen"/>).</summary>
        public bool SidePaneOpen => _share.SidePaneOpen;

        /// <summary>Whether the Activity panel is open (<see cref="WidthShare.ActivityPanelOpen"/>).</summary>
        public bool ActivityPanelOpen => _share.ActivityPanelOpen;

        /// <summary>Whether the side pane sits on the page's left (<see cref="WidthShare.PaneOnLeft"/>).</summary>
        public bool PaneOnLeft => _share.PaneOnLeft;

        /// <summary>Whether the side pane is expanded (<see cref="WidthShare.Expanded"/>).</summary>
        public bool Expanded => _share.Expanded;

        /// <summary>Whether the sidebar is drawn over the page (<see cref="WidthShare.SidebarOverPage"/>).</summary>
        public bool SidebarOverPage => _share.SidebarOverPage;

        /// <summary>
        /// Changes the share (the sidebar's toggle, a panel opened or closed) and lays the parts out by it: the one way to
        /// change it, so no change leaves the layout stale. The share is not handed out otherwise.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="change"/> is null.</exception>
        public void Change(Action<WidthShare> change)
        {
            if (change == null) throw new ArgumentNullException(nameof(change));
            change(_share);
            PerformLayout();
        }

        /// <summary>Takes the window's DPI, and shares the width again at it.</summary>
        public void ApplyDpi(int dpi)
        {
            _dpi = dpi <= 0 ? DpiScale.Default : dpi;
            PerformLayout();
        }

        /// <exception cref="ArgumentNullException"><paramref name="theme"/> is null.</exception>
        public void ApplyTheme(WindowTheme theme)
        {
            if (theme == null) throw new ArgumentNullException(nameof(theme));
            BackColor = theme.Background;
            _pageColumn.BackColor = theme.Background;
            foreach (Place place in new[] { _sidebar, _sidePane, _activityPanel }) place.ApplyTheme(theme);
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            int width = ClientSize.Width;
            int height = ClientSize.Height;
            _share.Resize(DpiScale.ToLogical(width, _dpi));

            int sidebar = Math.Min(width, Pixels(_share.SidebarWidth));
            int left = _share.SidebarOverPage ? 0 : sidebar;
            int pane = Pixels(_share.SidePaneWidth);
            int activity = Pixels(_share.ActivityPanelWidth);
            int page = Math.Max(0, width - left - pane - activity);

            // Showing or hiding a place asks this root to lay out again: once is enough.
            SuspendLayout();
            try
            {
                Put(_sidebar, 0, sidebar, height);
                // G6.1: the pane on the page's left sits between the sidebar and the page, its edge on the page's side.
                bool paneLeft = _share.PaneOnLeft;
                _sidePane.EdgeOnTheRight = paneLeft;
                Put(_sidePane, paneLeft ? left : left + page, pane, height);
                Put(_pageColumn, paneLeft ? left + pane : left, page, height);
                // G6.2: the expanded pane hides the page, the one place the page goes under its floor.
                _pageColumn.Visible = !_share.Expanded;
                Put(_activityPanel, left + page + pane, activity, height);
            }
            finally
            {
                ResumeLayout(false);
            }
            Shared?.Invoke(this, EventArgs.Empty);
        }

        private int Pixels(int logical) => logical == 0 ? 0 : DpiScale.ToPixels(logical, _dpi);

        // The page's column always shows; a place shows only while its part has a width.
        private void Put(Control part, int x, int width, int height)
        {
            part.Bounds = new Rectangle(x, 0, width, height);
            part.Visible = width > 0 || part == _pageColumn;
        }

        /// <summary>
        /// A part's place: empty until the part's own commit fills it, with the part's 1-pixel edge on the page's side,
        /// which its padding keeps clear of the content.
        /// </summary>
        private sealed class Place : Panel
        {
            private bool _edgeOnTheRight;

            public bool EdgeOnTheRight
            {
                get => _edgeOnTheRight;
                set
                {
                    if (_edgeOnTheRight == value) return;
                    _edgeOnTheRight = value;
                    Padding = value ? new Padding(0, 0, 1, 0) : new Padding(1, 0, 0, 0);
                    Invalidate();
                }
            }
            private Color _edge;

            public Place(string name, bool edgeOnTheRight)
            {
                _edgeOnTheRight = edgeOnTheRight;
                AccessibleName = name;
                AccessibleRole = AccessibleRole.Pane;
                Padding = edgeOnTheRight ? new Padding(0, 0, 1, 0) : new Padding(1, 0, 0, 0);
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                    | ControlStyles.ResizeRedraw, true);
                Visible = false;
            }

            public void ApplyTheme(WindowTheme theme)
            {
                BackColor = theme.Background;
                _edge = theme.Border;
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                using (var line = new SolidBrush(_edge))
                    e.Graphics.FillRectangle(line, _edgeOnTheRight ? Width - 1 : 0, 0, 1, Height);
            }
        }
    }
}
