using System;
using System.Drawing;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.window.core;

namespace mbi.platform.window
{
    /// <summary>
    /// The window's parts over one module's content (H2's <see cref="IShellView"/>, #589), as W-S6 part 1 builds them
    /// (#306): the root that shares the width (<see cref="WidthShare"/>), A (the top row), E (the status line under the
    /// page) and the drawn frame. B, C's states, D and D5 are drawn empty here; parts 2 to 5 fill them. The host makes it
    /// with the window, puts <see cref="Root"/> and <see cref="Frame"/> on it, and calls <see cref="Show"/> once. UI
    /// thread only.
    /// </summary>
    public sealed class WindowView : IShellView
    {
        private readonly ShellWindow _window;
        private readonly IWindowFrameApi _api;
        private readonly string _host;
        private readonly WindowRoot _root;
        private readonly DrawnFrame _frame;
        private readonly ButtonPart _a1;
        private readonly ButtonPart _a2;
        private readonly ButtonPart _d2;
        private readonly ButtonPart _e1;
        private readonly PageOpener _opener;
        private readonly NavigationHistory _history = new NavigationHistory();
        private readonly WidthShare _share;
        private WindowTheme _theme;
        private IShellContent _bodies;
        private Control _body;
        private bool _disposed;

        /// <summary>Makes the window's parts for <paramref name="window"/>, drawn in <paramref name="theme"/>.</summary>
        /// <param name="window">The shell window the parts go in.</param>
        /// <param name="theme">The colours: one of Oxygen's packs (<see cref="WindowTheme.From"/>), or Windows' contrast colours.</param>
        /// <param name="api">Windows' calls for the drawn frame, which the host gives (guard G13).</param>
        /// <param name="host">The host program's name, which E1 says while the window waits for it ("Excel").</param>
        /// <param name="retry">What E1's Retry does while the line waits for the host, or null where it cannot act yet.</param>
        /// <exception cref="ArgumentNullException"><paramref name="window"/>, <paramref name="theme"/>, <paramref name="api"/> or <paramref name="host"/> is null.</exception>
        public WindowView(ShellWindow window, WindowTheme theme, IWindowFrameApi api, string host, ButtonAction retry = null)
        {
            _window = window ?? throw new ArgumentNullException(nameof(window));
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            _api = api ?? throw new ArgumentNullException(nameof(api));
            _host = host ?? throw new ArgumentNullException(nameof(host));

            _a1 = new ButtonPart("A1", id =>
            {
                switch (id)
                {
                    case "a1.sidebar-toggle": return new ButtonAction(ToggleSidebar);
                    case NavigationButtons.BackId: return NavigationButtons.Back(_history);
                    case NavigationButtons.ForwardId: return NavigationButtons.Forward(_history);
                    default: return null;
                }
            });
            _a2 = new ButtonPart("A2", id =>
            {
                switch (id)
                {
                    case "a2.activity-toggle": return new ButtonAction(ToggleActivity);
                    // ⋯ More's press opens its menu, which the top row draws from the opener's places.
                    case "a2.more": return new ButtonAction(() => { });
                    default: return null;
                }
            });
            _d2 = new ButtonPart("D2", id => null);
            _e1 = new ButtonPart("E1", id => id == "e1.retry" ? retry : null);
            _opener = new PageOpener(_a2, _d2);

            int logicalWidth = Math.Max(WindowSizes.MinimumWidth, Logical(window.ClientSize.Width, window.Dpi));
            // The sidebar's open width is the owed value the owner took from Fluent: NavigationView's OpenPaneLength,
            // 320 (#181 -7741051762, owed value 1); the side pane's is SplitView's, 320 (owed value 5).
            _share = new WidthShare(logicalWidth, 320, 320);

            _root = new WindowRoot(theme, _a1, _a2, _e1, host, _share, api);
            _frame = new DrawnFrame(window, api, _root.Top.ZoneAt);

            window.Activated += OnActivated;
            window.Deactivate += OnDeactivate;
            window.HandleCreated += OnWindowHandleCreated;
            window.WindowDpiChanged += OnWindowDpiChanged;
            window.Resize += OnWindowResize;
            _root.ApplyDpi(window.Dpi);
            if (window.IsHandleCreated) TakeFrame();
        }

        /// <inheritdoc/>
        public Control Root => _root;

        /// <inheritdoc/>
        public IWindowFrame Frame => _frame;

        /// <summary>The page the window shows, or null before <see cref="Show"/>.</summary>
        public WindowPage Page => _opener.Page;

        /// <summary>The colours the window is drawn in.</summary>
        public WindowTheme Theme => _theme;

        /// <inheritdoc/>
        public void Show(WindowContent content, IShellContent bodies, ShellViewInfo info)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (bodies == null) throw new ArgumentNullException(nameof(bodies));
            if (info == null) throw new ArgumentNullException(nameof(info));
            _bodies = bodies;
            string first = FirstPage(content);
            if (first == null) throw new ArgumentException("The content has no page to open.", nameof(content));
            Open(content, first);
            Name(info);
        }

        /// <inheritdoc/>
        public void Redraw(ShellViewInfo info)
        {
            if (info == null) throw new ArgumentNullException(nameof(info));
            if (_opener.Page != null) ShowPage();
            Name(info);
        }

        /// <summary>Opens another page of the content the window shows, as the sidebar will (part 2).</summary>
        /// <exception cref="InvalidOperationException">Nothing is shown yet.</exception>
        public void OpenPage(string pageId)
        {
            if (_opener.Content == null) throw new InvalidOperationException("The window shows no content yet.");
            Open(_opener.Content, pageId);
        }

        /// <summary>Shows E1: the line's state and words, with Retry beside a line that waits for the host.</summary>
        public void ShowLine(LineMessage message) => _root.Status.ShowLine(message);

        /// <summary>Draws the window in other colours, as when Office's theme changes, and gives Windows 11 the edge's.</summary>
        public void ApplyTheme(WindowTheme theme)
        {
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            _root.ApplyTheme(theme);
            if (_window.IsHandleCreated) _api.SetEdgeColour(_window.Handle, theme.Edge);
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _window.Activated -= OnActivated;
            _window.Deactivate -= OnDeactivate;
            _window.HandleCreated -= OnWindowHandleCreated;
            _window.WindowDpiChanged -= OnWindowDpiChanged;
            _window.Resize -= OnWindowResize;
            _opener.Close();
            _body?.Dispose();
            _root.Dispose();
        }

        // Device pixels back to logical ones at a DPI, rounded down so a part never claims a pixel the window lacks.
        internal static int Logical(int pixels, int dpi) => dpi <= 0 ? pixels : pixels * 96 / dpi;

        private static string FirstPage(WindowContent content)
        {
            foreach (PageGroup group in content.Groups)
                foreach (PageElement element in group.Elements)
                    foreach (WindowPage page in element.Pages)
                        return page.Id;
            return null;
        }

        private void Open(WindowContent content, string pageId)
        {
            _opener.Open(content, pageId);
            _history.Visit(pageId);
            Control old = _body;
            _body = _bodies.CreatePageBody(pageId);
            _root.SetBody(_body);
            old?.Dispose();
            ShowPage();
        }

        private void ShowPage()
        {
            ButtonSlot main = _a2.PlaceOf(Row(_a2, "A2.2"));
            _root.Top.ShowPage(_opener.Page, main, _opener.MorePlaces);
            _root.Status.ShowItems(_opener.StatusItems);
        }

        private static ButtonRow Row(ButtonPart part, string code)
        {
            foreach (ButtonRow row in part.Rows)
                if (row.Code == code) return row;
            throw new InvalidOperationException("The part " + part.Code + " has no row " + code + ".");
        }

        // The names go in the Form's text only (owner, #306 -7769626550, Q2): Alt+Tab and screen readers read them.
        private void Name(ShellViewInfo info) => _window.Text = info.WorkbookName + " - " + info.ProductName;

        private void ToggleSidebar()
        {
            _share.ToggleSidebar();
            _root.PerformLayout();
        }

        private void ToggleActivity()
        {
            if (_share.ActivityPanelOpen) _share.CloseActivityPanel();
            else _share.OpenActivityPanel();
            _root.PerformLayout();
        }

        private void TakeFrame()
        {
            // The frame was set after the handle was made: Windows asks WM_NCCALCSIZE again, and the edge takes the theme.
            _api.FrameChanged(_window.Handle);
            _api.SetEdgeColour(_window.Handle, _theme.Edge);
        }

        private void OnWindowHandleCreated(object sender, EventArgs e) => TakeFrame();

        private void OnActivated(object sender, EventArgs e) => _root.Top.SetWindowActive(true);

        private void OnDeactivate(object sender, EventArgs e) => _root.Top.SetWindowActive(false);

        private void OnWindowDpiChanged(object sender, int dpi) => _root.ApplyDpi(dpi);

        // The maximise glyph turns to restore and back.
        private void OnWindowResize(object sender, EventArgs e) => _root.Top.Caption.Invalidate();
    }

    /// <summary>
    /// The root that shares the width (#281, oxygen#5 -7550606294): A across the top, then B, C with E under it, D and
    /// D5 side by side, each as wide as <see cref="WidthShare"/> says at the window's width in logical pixels. B, D and D5
    /// are empty in part 1, each with its 1-pixel edge towards the page in the theme's border.
    /// </summary>
    internal sealed class WindowRoot : Control
    {
        private readonly WidthShare _share;
        private readonly Panel _b;
        private readonly Panel _c;
        private readonly Panel _page;
        private readonly Panel _d;
        private readonly Panel _d5;
        private WindowTheme _theme;
        private int _dpi = 96;

        public WindowRoot(WindowTheme theme, ButtonPart a1, ButtonPart a2, ButtonPart e1, string host, WidthShare share, IWindowFrameApi api)
        {
            _theme = theme;
            _share = share;
            Name = "root";
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);

            Top = new TopRow(theme, a1, a2, api) { Name = "A" };
            Status = new StatusLine(theme, e1, host);
            _b = Part("B", AccessibleRole.Pane);
            _d = Part("D", AccessibleRole.Pane);
            _d5 = Part("D5", AccessibleRole.Pane);
            _page = new Panel { Name = "C1", Dock = DockStyle.Fill };
            _c = Part("C", AccessibleRole.Client);
            _c.Controls.Add(_page);
            _c.Controls.Add(Status);
            _b.Paint += (s, e) => Edge(e.Graphics, _b, right: true);
            _d.Paint += (s, e) => Edge(e.Graphics, _d, right: false);
            _d5.Paint += (s, e) => Edge(e.Graphics, _d5, right: false);
            Controls.AddRange(new Control[] { Top, _b, _c, _d, _d5 });
            ApplyTheme(theme);
        }

        public new TopRow Top { get; }

        public StatusLine Status { get; }

        public Panel Page => _page;

        public void SetBody(Control body)
        {
            _page.Controls.Clear();
            if (body == null) return;
            body.Dock = DockStyle.Fill;
            _page.Controls.Add(body);
        }

        public void ApplyTheme(WindowTheme theme)
        {
            _theme = theme;
            BackColor = theme.Background;
            foreach (Panel part in new[] { _b, _c, _page, _d, _d5 }) part.BackColor = theme.Background;
            Top.ApplyTheme(theme);
            Status.ApplyTheme(theme);
            Invalidate(true);
        }

        public void ApplyDpi(int dpi)
        {
            _dpi = dpi;
            Top.ApplyDpi(dpi);
            Status.ApplyDpi(dpi);
            PerformLayout();
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            if (Width <= 0 || Height <= 0) return;
            _share.Resize(WindowView.Logical(Width, _dpi));
            int top = Scale(WindowSizes.TopRowHeight);
            int sidebar = _share.SidebarOn && !_share.SidebarOverPage ? Scale(_share.SidebarWidth) : 0;
            Top.SetA1Width(sidebar);
            Top.SetToggles(_share.SidebarOn, _share.ActivityPanelOpen);
            Top.SetBounds(0, 0, Width, top);

            int h = Math.Max(0, Height - top);
            int side = Scale(_share.SidePaneWidth);
            int activity = Scale(_share.ActivityPanelWidth);
            int page = Math.Max(0, Width - sidebar - side - activity);
            _b.Visible = sidebar > 0 || _share.SidebarOverPage;
            _b.SetBounds(0, top, _share.SidebarOverPage ? Scale(_share.SidebarWidth) : sidebar, h);
            _c.SetBounds(sidebar, top, page, h);
            _d.Visible = side > 0;
            _d.SetBounds(sidebar + page, top, side, h);
            _d5.Visible = activity > 0;
            _d5.SetBounds(sidebar + page + side, top, activity, h);
            if (_share.SidebarOverPage) _b.BringToFront();
        }

        private int Scale(int logical) => DpiScale.ToPixels(logical, _dpi);

        // The parts' names as assistive technology reads them.
        private static string PartName(string code)
        {
            switch (code)
            {
                case "B": return "Sidebar";
                case "C": return "Page";
                case "D": return "Side pane";
                default: return "Activity";
            }
        }

        private Panel Part(string name, AccessibleRole role)
        {
            return new Panel { Name = name, AccessibleName = PartName(name), AccessibleRole = role };
        }

        private void Edge(Graphics g, Control part, bool right)
        {
            using (var pen = new Pen(_theme.Border))
            {
                int x = right ? part.Width - 1 : 0;
                g.DrawLine(pen, x, 0, x, part.Height);
            }
        }
    }
}
