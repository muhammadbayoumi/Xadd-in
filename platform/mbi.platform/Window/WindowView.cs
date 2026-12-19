using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.window.core;

namespace mbi.platform.window
{
    /// <summary>
    /// The window's parts over one module's content (H2's <see cref="IShellView"/>, #589), as W-S6 part 1 builds them
    /// (#306): the drawn frame, A (the top row) with A3's caption buttons, and under A the root that shares the width
    /// (<see cref="WidthRoot"/>, #754): B, the page with E (the status line) under it, D and D5. A1's toggle turns the
    /// sidebar open, to its icons or over the page (W-S6 part 2a, #807); a press outside the sidebar over the page, or Esc,
    /// closes it, and F6 and Shift+F6 move between the panes (<see cref="WindowRoot"/>).
    /// B shows the top block and the product's pages (<see cref="Sidebar"/>, part 2b); the page shows the open page's body,
    /// the first page's at first, then the one whose row the user picks, or nothing where the content has no page or the
    /// page no body. The host makes it with the window, puts <see cref="Root"/> and <see cref="Frame"/> on it, and calls
    /// <see cref="Show"/> once. UI thread only. D and D5 take their widths now, and their contents come with part 4.
    /// </summary>
    public sealed class WindowView : IShellView
    {
        private readonly ShellWindow _window;
        private readonly IWindowFrameApi _api;
        private readonly WindowRoot _root;
        private readonly TopRow _top;
        private readonly WidthRoot _width;
        private readonly PageArea _page;
        private readonly StatusLine _status;
        private readonly Sidebar _sidebar;
        private readonly DrawnFrame _frame;
        // MOCK (#961)
        private readonly ButtonPart _g4;
        private readonly ButtonPart _g1;
        private readonly List<Image> _menuImages = new List<Image>();
        private ShellViewInfo _info;
        // Each page's body, made once when the page first opens (IShellContent.CreatePageBody), and owned here.
        private readonly Dictionary<string, Control> _bodies = new Dictionary<string, Control>(StringComparer.Ordinal);
        private WindowTheme _theme;
        private IShellContent _content;
        // The content the window shows: Show's, then the product's own at each Redraw.
        private WindowContent _shown;
        private string _openPage;
        private bool _disposed;

        /// <summary>Makes the window's parts for <paramref name="window"/>, drawn in <paramref name="theme"/>.</summary>
        /// <param name="window">The shell window the parts go in.</param>
        /// <param name="theme">The colours: one of Oxygen's packs (<see cref="WindowTheme.From"/>), or Windows' contrast colours.</param>
        /// <param name="api">Windows' calls for the drawn frame, which the host gives (guard G13).</param>
        /// <exception cref="ArgumentNullException">Any argument is null.</exception>
        public WindowView(ShellWindow window, WindowTheme theme, IWindowFrameApi api)
        {
            _window = window ?? throw new ArgumentNullException(nameof(window));
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            _api = api ?? throw new ArgumentNullException(nameof(api));

            var a1 = new ButtonPart("A1", id => id == WindowButtons.SidebarToggleId ? new ButtonAction(ToggleSidebar) : null);
            _top = new TopRow(theme, a1, api) { Dock = DockStyle.Top };
            _top.Title.Click += (s, e) => OpenTitleMenu();
            _status = new StatusLine(theme);
            _page = new PageArea(theme, theme.Page, api);
            _width = new WidthRoot(theme, _page, _status) { Dock = DockStyle.Fill };
            // B1a's places hold no action yet: New to Plugins wait on their use, and More on an item that does not fit. B2's
            // waits on the account menu G4, which part 5 builds (#807, 2c).
            // MOCK (#961): B2 opens G4; G4's Settings and Language open F; A2.1's title opens G1.
            _sidebar = new Sidebar(theme, new ButtonPart("B1a", id => null),
                new ButtonPart("B2", id => id == WindowButtons.AccountId ? new ButtonAction(() => OpenAccountMenu()) : null)) { Dock = DockStyle.Fill };
            _g4 = new ButtonPart("G4", id => id == "g4.settings" ? new ButtonAction(() => OpenSettings(null))
                : id == "g4.language" ? new ButtonAction(() => OpenSettings("f2.language")) : null);
            _g1 = new ButtonPart("G1", id => null);
            _width.Sidebar.Controls.Add(_sidebar);
            _sidebar.Pages.PageChosen += OnPageChosen;
            _sidebar.Pages.HandleCreated += OnPagesHandleCreated;
            _root = new WindowRoot { Dock = DockStyle.Fill, BackColor = theme.Background };
            _width.Shared += OnShared;
            _root.Pressed = OnPressed;
            _root.Escape = CloseSidebarOverPage;
            _root.MovePane = MovePane;
            // Fill first, then the edge: WinForms docks the last added first.
            _root.Controls.Add(_width);
            _root.Controls.Add(_top);
            _frame = new DrawnFrame(window, api, _top.Caption, _top.ZoneAt);

            window.HandleCreated += OnWindowHandleCreated;
            window.WindowDpiChanged += OnWindowDpiChanged;
            window.Resize += OnWindowResize;
            ApplyDpi(window.Dpi);
        }

        /// <inheritdoc/>
        public Control Root => _root;

        /// <inheritdoc/>
        public IWindowFrame Frame => _frame;

        /// <summary>C, the open page: its banners, then its body, empty state or skeleton (W-S6 part 3, #903).</summary>
        public Control Page => _page;

        /// <summary>The part of C under its banners: the open page's body, empty state or skeleton.</summary>
        internal Control PageContent => _page.Content;

        /// <summary>The root that shares the width under the top row.</summary>
        internal WidthRoot WidthRoot => _width;

        /// <summary>The colours the window is drawn in.</summary>
        public WindowTheme Theme => _theme;

        /// <inheritdoc/>
        public void Show(WindowContent content, IShellContent bodies, ShellViewInfo info)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (bodies == null) throw new ArgumentNullException(nameof(bodies));
            if (info == null) throw new ArgumentNullException(nameof(info));
            _content = bodies;
            _shown = content;
            _sidebar.Pages.Fill(content);
            OpenPage(FirstPage(content));
            Name(info);
            _info = info;
            _sidebar.ShowAccount(info);
            // The host sets Frame after it makes the view and before Show, on a window whose handle exists: the frame is
            // taken here, once Windows can ask it.
            if (_window.IsHandleCreated) TakeFrame();
        }

        /// <inheritdoc/>
        /// <remarks>
        /// B1b is filled again from the content, so a page added or gone and a count changed show (#872's gate, architecture
        /// SHOULD-2). The open page stays open while the content still holds it; otherwise the first page opens. A body
        /// whose page the content no longer holds is disposed, as the view owns it.
        /// </remarks>
        public void Redraw(ShellViewInfo info)
        {
            if (info == null) throw new ArgumentNullException(nameof(info));
            if (_content != null)
            {
                WindowContent content = _content.Content;
                _shown = content;
                var held = new HashSet<string>(PagesOf(content));
                foreach (string gone in _bodies.Keys.Where(id => !held.Contains(id)).ToList())
                {
                    Control body = _bodies[gone];
                    _bodies.Remove(gone);
                    body?.Dispose();
                }
                _sidebar.Pages.Fill(content);
                if (_openPage != null && held.Contains(_openPage))
                {
                    _sidebar.Pages.ShowOpen(_openPage);
                    // The open page's banners and state may have changed: C shows them again (W-S6 part 3, #903).
                    Control body;
                    _bodies.TryGetValue(_openPage, out body);
                    _page.Show(content.Page(_openPage), body);
                }
                else
                {
                    _openPage = null;
                    _page.Show(null, null);
                    _sidebar.Pages.ShowOpen(null);
                    OpenPage(FirstPage(content));
                }
            }
            Name(info);
            _sidebar.ShowAccount(info);
        }

        /// <summary>Shows E1, the line's words.</summary>
        public void ShowLine(LineMessage message) => _status.ShowLine(message);

        /// <summary>Draws the window in other colours, and gives Windows 11 the edge's.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="theme"/> is null.</exception>
        public void ApplyTheme(WindowTheme theme)
        {
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            _root.BackColor = theme.Background;
            _page.ApplyTheme(theme);
            _top.ApplyTheme(theme);
            _width.ApplyTheme(theme);
            _sidebar.ApplyTheme(theme);
            if (_sidebar.Pages.IsHandleCreated) TakeExplorerLook();
            _status.ApplyTheme(theme);
            if (_window.IsHandleCreated) _api.SetEdgeColour(_window.Handle, theme.Edge);
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _window.HandleCreated -= OnWindowHandleCreated;
            _window.WindowDpiChanged -= OnWindowDpiChanged;
            _window.Resize -= OnWindowResize;
            _width.Shared -= OnShared;
            _sidebar.Pages.PageChosen -= OnPageChosen;
            _sidebar.Pages.HandleCreated -= OnPagesHandleCreated;
            foreach (Control body in _bodies.Values) body?.Dispose();
            _bodies.Clear();
            _root.Dispose();
        }

        /// <summary>
        /// What A1's toggle leaves when it turns the sidebar off: nothing, as Claude's sidebar does (the default, the owner's
        /// decision of 2026-12-18, #807 -7846441125), or its icons. F's Window section will set it (#807 -7846513733), and
        /// nothing stores it until then (#807 -7861734826); the window lays out again at once.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">The value is not one of <see cref="mbi.window.core.SidebarCollapse"/>'s.</exception>
        public SidebarCollapse SidebarCollapse
        {
            get => _width.SidebarCollapse;
            set => _width.Change(s => s.Collapse = value);
        }

        // A1's toggle: the latest press decides (#281).
        private void ToggleSidebar() => _width.Change(s => s.ToggleSidebar());

        // The toggle's words say what its next press does, after every sharing of the width: a press, and a resize across
        // 700 that hides or shows the sidebar (#824's gate, quality MUST-1).
        // The sidebar shows its icons only when the share says so (#807 -7836289784, gap 1).
        private void OnShared(object sender, EventArgs e)
        {
            _top.SetSidebarOpen(_width.SidebarOpen);
            _sidebar.SetCompact(_width.SidebarCompact);
        }

        // A page picked in B1b opens; picked in the sidebar over the page, it closes the sidebar, as NavigationView's overlay
        // pane closes when an item is picked [NV]. A page the window opens itself (the first, or after a redraw) leaves it.
        private void OnPageChosen(string pageId)
        {
            OpenPage(pageId);
            if (_width.SidebarOverPage) ToggleSidebar();
        }

        // Opens a page in C: its body, made the first time, and its row marked in B1b.
        private void OpenPage(string pageId)
        {
            if (pageId == null || _content == null) return;
            if (pageId != _openPage)
            {
                Control body;
                if (!_bodies.TryGetValue(pageId, out body))
                {
                    body = _content.CreatePageBody(pageId);
                    _bodies[pageId] = body;
                }
                // Only the open page is in C: its banners, then its body, empty state or skeleton (W-S6 part 3, #903).
                // The other bodies wait, made, until their page opens again.
                _page.Show(_shown?.Page(pageId), body);
                _openPage = pageId;
            }
            _sidebar.Pages.ShowOpen(pageId);
            _top.SetTitle(_shown?.Page(pageId)?.Title);
        }

        /// <summary>MOCK (#961): opens G4 above B2, as Claude opens it.</summary>
        internal ContextMenuStrip OpenAccountMenu()
        {
            ShellAccount account = _info?.Account;
            string who = account == null ? _info?.ProductName : account.Name + " \u00B7 " + account.Plan;
            ContextMenuStrip menu = WindowMenus.Account(_g4, who, _theme, _window.Dpi, _top.Title.Font, _menuImages);
            AccountButton button = _sidebar.Account;
            ToolStrip foot = _sidebar.Foot;
            Rectangle at = button.Bounds;
            menu.Show(foot, new Point(at.Left, at.Top), ToolStripDropDownDirection.AboveRight);
            Opened = menu;
            return menu;
        }

        /// <summary>MOCK (#961): opens G1 under A2.1's title.</summary>
        internal ContextMenuStrip OpenTitleMenu()
        {
            ContextMenuStrip menu = WindowMenus.Title(_g1, null, _theme, _window.Dpi, _top.Title.Font, _menuImages);
            ToolStripItem title = _top.Title;
            menu.Show(title.Owner, new Point(title.Bounds.Left, title.Bounds.Bottom));
            Opened = menu;
            return menu;
        }

        /// <summary>MOCK (#961): opens F over the dimmed window, at a section, or Appearance.</summary>
        internal SettingsSheet OpenSettings(string section)
        {
            Rectangle client = _window.RectangleToScreen(_window.ClientRectangle);
            var scrim = new SettingsScrim(_root) { Bounds = client };
            scrim.Show(_window);
            var sheet = new SettingsSheet(_theme, _window.Dpi, section, typeof(WindowView).Assembly.GetName().Version.ToString());
            sheet.Place(client);
            sheet.FormClosed += (s, e) => { scrim.Close(); scrim.Dispose(); sheet.Dispose(); };
            sheet.Show(scrim);
            Opened = sheet;
            return sheet;
        }

        /// <summary>MOCK (#961): the menu or sheet part 5 opened last, for the gallery's markers.</summary>
        internal Control Opened { get; private set; }

        // B1b's fold glyphs are File Explorer's chevrons (the window study's chevron-down and chevron-right, oxygen#7), dark
        // in a dark pack; a contrast theme takes Windows' own look back.
        private void OnPagesHandleCreated(object sender, EventArgs e) => TakeExplorerLook();

        private void TakeExplorerLook() => _api.SetExplorerLook(_sidebar.Pages.Handle, !_theme.IsContrast, _theme.IsDark);

        /// <summary>The id of the page the window shows, or null while none is open.</summary>
        internal string OpenPageId => _openPage;

        // NavigationView's light dismiss: a press outside the sidebar over the page closes it. A press on the toggle is the
        // toggle's own, which closes it by its click.
        private void OnPressed(Point screen)
        {
            if (!_width.SidebarOverPage) return;
            if (_width.RectangleToScreen(_width.Sidebar.Bounds).Contains(screen) || _top.IsOnToggle(screen)) return;
            ToggleSidebar();
        }

        private bool CloseSidebarOverPage()
        {
            if (!_width.SidebarOverPage) return false;
            ToggleSidebar();
            return true;
        }

        // F6 and Shift+F6: A1, B, C, D and D5 in reading order, each where it shows and holds something that takes the
        // focus.
        private bool MovePane(bool forward)
        {
            Control[] panes = Panes;
            int current = Array.FindIndex(panes, p => p.ContainsFocus);
            int next = WindowRoot.NextPane(panes.Length, current, forward, i => Takes(panes[i]));
            if (next < 0 || next == current) return next >= 0;
            Control pane = panes[next];
            var strip = pane as ToolStrip;
            if (strip == null) return pane.SelectNextControl(null, true, true, true, false);
            // A strip takes the focus on its first item that acts, which then draws the focus ring (WindowRenderer).
            if (!strip.Focus()) return false;
            FirstActing(strip)?.Select();
            return true;
        }

        /// <summary>The panes F6 moves between, in reading order: A1, B, C, D and D5.</summary>
        internal Control[] Panes => new Control[] { _top.A1, _width.Sidebar, _width.PageColumn, _width.SidePane, _width.ActivityPanel };

        // Whether a pane holds a control the focus can go to, by the way MovePane enters it: a pane that is a strip, by an
        // item that acts; any other pane, by a control that is a tab stop and can be selected.
        internal static bool Takes(Control pane)
        {
            if (!pane.Visible || !pane.Enabled) return false;
            // A ToolStrip is never CanSelect (WinForms turns its Selectable style off), yet Focus() takes it: what counts
            // is an item that acts (#824's gate: the CanSelect test had kept F6 out of A1).
            var strip = pane as ToolStrip;
            if (strip != null) return FirstActing(strip) != null;
            return HoldsTabStop(pane);
        }

        // SelectNextControl, which enters a pane that is not a strip, never selects a strip nested in it (one is never
        // CanSelect), so a nested strip's items do not count: the page column's status line holds only a label (#824's
        // round-1 re-review, architecture SHOULD-1).
        private static bool HoldsTabStop(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                if (!child.Visible || !child.Enabled) continue;
                if ((child.TabStop && child.CanSelect) || HoldsTabStop(child)) return true;
            }
            return false;
        }

        // An item acts when it shows, is enabled and can be selected; a label, the status line's included, cannot.
        internal static ToolStripItem FirstActing(ToolStrip strip)
        {
            foreach (ToolStripItem item in strip.Items)
                if (item.Available && item.Enabled && item.CanSelect) return item;
            return null;
        }

        private static IEnumerable<string> PagesOf(WindowContent content)
        {
            foreach (PageGroup group in content.Groups)
                foreach (PageElement element in group.Elements)
                    foreach (WindowPage page in element.Pages)
                        yield return page.Id;
        }

        private static string FirstPage(WindowContent content)
        {
            foreach (string page in PagesOf(content))
                return page;
            return null;
        }

        // The names go in the Form's text only (owner, #306 -7769626550, Q2): Alt+Tab and screen readers read them.
        private void Name(ShellViewInfo info) => _window.Text = info.WorkbookName + " - " + info.ProductName;

        private void ApplyDpi(int dpi)
        {
            _top.ApplyDpi(dpi);
            _sidebar.ApplyDpi(dpi);
            _status.ApplyDpi(dpi);
            _width.ApplyDpi(dpi);
            _page.ApplyDpi(dpi);
        }

        private void TakeFrame()
        {
            // The frame was set after the handle was made: Windows asks WM_NCCALCSIZE again, and the edge takes the theme.
            _api.FrameChanged(_window.Handle);
            _api.SetEdgeColour(_window.Handle, _theme.Edge);
        }

        private void OnWindowHandleCreated(object sender, EventArgs e) => TakeFrame();

        private void OnWindowDpiChanged(object sender, int dpi) => ApplyDpi(dpi);

        // The maximise glyph turns to restore and back.
        private void OnWindowResize(object sender, EventArgs e) => _top.Caption.Invalidate();
    }
}
