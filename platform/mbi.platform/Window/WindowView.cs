using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.drawing;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.validation;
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
        // D and D5 (W-S6 part 4, #900).
        private readonly SidePaneView _pane;
        private readonly ActivityView _activity;
        private readonly ButtonPart _d1;
        private readonly ButtonPart _d2;
        private readonly ButtonPart _g5;
        private readonly ButtonPart _g6;
        private readonly ButtonSlot _activityToggle;
        // A2, B2's menu G4 and A2.1's menu G1 (W-S6 part 5, #961): the open page fills A2.2 and A2.5 through the opener.
        private readonly ButtonPart _a2;
        private readonly ButtonPart _g1;
        private readonly ButtonPart _g4;
        private readonly PageOpener _opener;
        private readonly List<Image> _menuImages = new List<Image>();
        private readonly Dictionary<string, Control> _tabBodies = new Dictionary<string, Control>(StringComparer.Ordinal);
        private ContextMenuStrip _menu;
        private string _openTab;
        private ActivityList _runs;
        // Each page's body, made once when first shown (IShellContent.CreatePageBody), and owned here.
        private readonly Dictionary<string, Control> _bodies = new Dictionary<string, Control>(StringComparer.Ordinal);
        // The modules' tables it made (CreateTable), drawn again at each theme and DPI until they are disposed.
        private readonly List<TableView> _tables = new List<TableView>();
        internal TableNumberFormat TableNumbers { get; set; }
        private NumberFormatInfo _tableFormat;
        // The modules' drawing canvases it made (CreateCanvas; T6a, #1167), redrawn the same way.
        private readonly List<DrawingCanvas> _canvases = new List<DrawingCanvas>();
        // The modules' lists of findings it made (CreateFindingsList, #1438), redrawn the same way.
        private readonly List<FindingsList> _lists = new List<FindingsList>();
        // The modules' choice rows it made (CreateChoiceRow; #1299 part c), redrawn the same way.
        private readonly List<ChoiceRow> _choiceRows = new List<ChoiceRow>();
        // The modules' links it made (CreateLink, #1439), redrawn the same way; their font is the body's, which follows the DPI.
        private readonly List<LinkLine> _links = new List<LinkLine>();
        private readonly IControlThemeApi _controlTheme;
        private readonly IDpiApi _dpiApi;
        private WindowTheme _theme;
        // The confirm card open over the window, if any: an Office theme change rethemes it at once (#994).
        private AlertCard _openCard;
        private int _dpi = DpiScale.Default;
        private IShellContent _content;
        // The content the window shows: Show's, then the product's own at each Redraw.
        private WindowContent _shown;
        private string _openPage;
        private bool _disposed;

        /// <summary>Makes the window's parts for <paramref name="window"/>, drawn in <paramref name="theme"/>.</summary>
        /// <param name="window">The shell window the parts go in.</param>
        /// <param name="theme">The colours: one of Oxygen's packs (<see cref="WindowTheme.From"/>), or Windows' contrast colours.</param>
        /// <param name="api">Windows' calls for the drawn frame, which the host gives (guard G13).</param>
        /// <param name="controlTheme">
        /// Windows' call that gives a table's native parts the dark look (guard G13), which the host gives; null leaves them in
        /// Windows' default look.
        /// </param>
        /// <param name="dpiApi">Windows' thread DPI calls, which the host gives (guard G13): pages and the confirm card are made inside a
        /// Per-Monitor v2 <see cref="DpiContext"/> with it (#545, #994); null leaves the thread's context as it is.</param>
        /// <exception cref="ArgumentNullException"><paramref name="window"/>, <paramref name="theme"/> or <paramref name="api"/> is null.</exception>
        public WindowView(ShellWindow window, WindowTheme theme, IWindowFrameApi api, IControlThemeApi controlTheme = null, IDpiApi dpiApi = null)
        {
            _window = window ?? throw new ArgumentNullException(nameof(window));
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            _api = api ?? throw new ArgumentNullException(nameof(api));
            _controlTheme = controlTheme;
            _dpiApi = dpiApi;
            // G2: a press on a button that asks first shows the confirm card over this window (#887, #994).
            SlotPress.SetAsker(window, (request, emphasis) =>
            {
                try { return AlertCard.AskOver(window, window.Dpi, _theme, _api, request, emphasis, card => _openCard = card, dpiApi); }
                finally { _openCard = null; }
            });

            var a1 = new ButtonPart("A1", id => id == WindowButtons.SidebarToggleId ? new ButtonAction(ToggleSidebar) : null);
            _top = new TopRow(theme, a1, api) { Dock = DockStyle.Top };
            _a2 = new ButtonPart("A2", id =>
                id == WindowButtons.ActivityToggleId ? new ButtonAction(ToggleActivity)
                : id == WindowButtons.TitleMenuId ? new ButtonAction(() => ShowMenu(WindowButtons.TitleMenuId))
                // ⋯ More's place carries its action, so a press opens its menu; the opener shows it only while the page has
                // other actions (#961 stage 5 round 2, must 1).
                : id == WindowButtons.MoreId ? new ButtonAction(() => ShowMenu(WindowButtons.MoreId))
                : null);
            _activityToggle = _a2[WindowButtons.ActivityToggleId];
            _d1 = new ButtonPart("D1", id =>
                id == WindowButtons.OpenTabId ? new ButtonAction(() => ShowMenu(WindowButtons.OpenTabId))
                : id == WindowButtons.MoveId ? new ButtonAction(() => ShowMenu(WindowButtons.MoveId))
                : id == WindowButtons.SidePaneToggleId ? new ButtonAction(TogglePane)
                : null);
            _d2 = new ButtonPart("D2", id => null);
            _opener = new PageOpener(_a2, _d2);
            // No page is open yet: A2.2 is left out until one opens with a main action.
            _opener.Close();
            // G4's Settings and Language open F, which W-S6 part 5b builds: until then they are drawn inactive (#961).
            _g4 = new ButtonPart("G4", id => null);
            _g1 = new ButtonPart("G1", id => null);
            _g5 = new ButtonPart("G5", id => null);
            // G6.1: left and right act, top and bottom wait (owner, #900); G6.2 acts; G6.3 waits by its row.
            _g6 = new ButtonPart("G6", id =>
                id == WindowButtons.PaneLeftId ? new ButtonAction(() => _width.Change(s => s.PlacePane(true)))
                : id == WindowButtons.PaneRightId ? new ButtonAction(() => _width.Change(s => s.PlacePane(false)))
                : id == WindowButtons.ExpandId ? new ButtonAction(() => ToggleExpand())
                : null);
            _top.PutPanelToggles(_activityToggle, _d1[WindowButtons.SidePaneToggleId]);
            _top.PutPageButtons(_a2);
            _status = new StatusLine(theme);
            _page = new PageArea(theme, theme.Page, api);
            _width = new WidthRoot(theme, _page, _status) { Dock = DockStyle.Fill };
            // B1a's places hold no action yet: New to Plugins wait on their use, and More on an item that does not fit. B2
            // opens the account menu G4 (#807, 2c; W-S6 part 5, #961).
            _sidebar = new Sidebar(theme, new ButtonPart("B1a", id => null),
                new ButtonPart("B2", id => id == WindowButtons.AccountId ? new ButtonAction(() => ShowMenu(WindowButtons.AccountId)) : null))
                { Dock = DockStyle.Fill };
            _width.Sidebar.Controls.Add(_sidebar);
            // D1 lies in the pane, above D2, on either side of the page (the owner's «الخيار 1 (موصى به)», #900).
            _pane = new SidePaneView(theme) { Dock = DockStyle.Fill };
            _pane.PutButtons(_d1[WindowButtons.OpenTabId], _d1[WindowButtons.MoveId]);
            _width.SidePane.Controls.Add(_pane);
            _activity = new ActivityView(theme) { Dock = DockStyle.Fill };
            _width.ActivityPanel.Controls.Add(_activity);
            _sidebar.Pages.PageChosen += OnPageChosen;
            _sidebar.Pages.HandleCreated += OnPagesHandleCreated;
            _root = new WindowRoot { Dock = DockStyle.Fill, BackColor = theme.Background };
            _width.Shared += OnShared;
            _root.Pressed = OnPressed;
            _root.Escape = CloseSidebarOverPage;
            _root.MovePane = MovePane;
            _root.Expand = ToggleExpand;
            // Fill first, then the edge: WinForms docks the last added first.
            _root.Controls.Add(_width);
            _root.Controls.Add(_top);
            _frame = new DrawnFrame(window, api, _top.Caption, _top.ZoneAt);

            window.HandleCreated += OnWindowHandleCreated;
            window.Activated += OnWindowActivated;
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
            _pane.ShowTabs(content.Tabs, _openTab, OpenTab);
            Name(info);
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
                    ShowBody(content.Page(_openPage));
                    // A2 too: the page's title and actions may have changed.
                    ShowPageButtons(_openPage);
                }
                else
                {
                    _openPage = null;
                    _page.Show(null, null);
                    ShowPageButtons(null);
                    _sidebar.Pages.ShowOpen(null);
                    OpenPage(FirstPage(content));
                }
                ShowPaneTabs(content);
            }
            // D5: the window reads its runs again when it redraws, as ActivityList says, so a run that ended shows how it
            // ended (#982's gate, quality SHOULD-4).
            if (_runs != null)
            {
                _runs.Refresh();
                _activity.Show(_runs.Runs);
            }
            Name(info);
            _sidebar.ShowAccount(info);
        }

        /// <summary>
        /// Opens the side pane on a tab: its button raised in D1, its toolbar in D2, its body in D3. A tab the content does
        /// not hold, or one that is inactive, opens nothing.
        /// </summary>
        public void OpenTab(string tabId)
        {
            WindowContent content = _shown;
            SideTab tab = content?.Tab(tabId);
            if (tab == null || !tab.IsActive) return;
            Control body;
            if (!_tabBodies.TryGetValue(tabId, out body))
            {
                body = _content.CreateTabBody(tabId);
                _tabBodies[tabId] = body;
            }
            _openTab = tabId;
            _pane.Show(tab, _d2[WindowButtons.TabMenuId], body);
            _pane.ShowTabs(content.Tabs, _openTab, OpenTab);
            if (!_width.SidePaneOpen) _width.Change(s => s.OpenSidePane());
        }

        /// <summary>
        /// Shows the runs D5 holds (the window's <see cref="ActivityList"/>), and keeps the list: each <see cref="Redraw"/>
        /// reads it again (<see cref="ActivityList.Refresh"/>) and shows it, as the list's contract says. Nothing else redraws
        /// D5 between redraws yet, and no product calls this until D5 is wired (Developer-only).
        /// </summary>
        public void ShowRuns(ActivityList runs)
        {
            _runs = runs;
            _activity.Show(runs?.Runs);
        }

        private void OnWindowActivated(object sender, EventArgs e)
        {
            if (TableNumbers == null) return;
            _tableFormat = _tables.Count == 0 ? null : TableNumbers.Read();
            foreach (TableView table in _tables) table.NumberFormat = _tableFormat;
        }

        /// <inheritdoc/>
        public TableView CreateTable(TableSchema schema)
        {
            if (schema == null) throw new ArgumentNullException(nameof(schema));
            if (_disposed) throw new ObjectDisposedException(nameof(WindowView));
            var table = new TableView(schema, _theme, _dpi, _controlTheme);
            if (TableNumbers != null)
            {
                if (_tableFormat == null) _tableFormat = TableNumbers.Read();
                table.NumberFormat = _tableFormat;
            }
            _tables.Add(table);
            table.Disposed += OnTableDisposed;
            return table;
        }

        /// <inheritdoc/>
        public DrawingCanvas CreateCanvas(string caption)
        {
            if (caption == null) throw new ArgumentNullException(nameof(caption));
            if (_disposed) throw new ObjectDisposedException(nameof(WindowView));
            var canvas = new DrawingCanvas { AccessibleName = caption, Palette = _theme.Drawing };
            canvas.ApplyDpi(_dpi);
            _canvases.Add(canvas);
            canvas.Disposed += OnCanvasDisposed;
            return canvas;
        }

        /// <inheritdoc/>
        public FindingsList CreateFindingsList(IFindingsView findings, Func<Finding, string> place, FindingsListOptions options)
        {
            if (findings == null) throw new ArgumentNullException(nameof(findings));
            if (_disposed) throw new ObjectDisposedException(nameof(WindowView));
            // The window's question, not its answer: the list asks it each time it makes its bars, as a page asks for its
            // skeleton, so a change of Windows' «Animation effects» holds from the next bars (#1438 round 6, review A should 1).
            var list = new FindingsList(findings, place, options, _theme, _dpi, _controlTheme, () => _api?.AnimatesClientArea() ?? false);
            _lists.Add(list);
            list.Disposed += OnListDisposed;
            list.FocusLeft += (sender, e) => FocusOpenTab();
            return list;
        }

        // A list whose last row went from under the focus gives it to its tab's button in D1, which names where the focus was,
        // whatever the order Tab takes through the pane (#1438 round 3). A strip takes the focus on an item, as F6 gives it.
        private void FocusOpenTab()
        {
            ToolStrip strip = _pane.Tabs;
            ToolStripItem button = strip.Items.Cast<ToolStripItem>()
                .FirstOrDefault(i => i.Visible && string.Equals(i.Name, _openTab, StringComparison.Ordinal));
            if (button == null || !strip.Focus()) return;
            button.Select();
        }

        /// <summary>The lists of findings the view draws again at each theme and DPI: those it made and not disposed.</summary>
        internal IReadOnlyList<FindingsList> FindingsLists => _lists.AsReadOnly();

        private void OnListDisposed(object sender, EventArgs e) => _lists.Remove((FindingsList)sender);

        /// <inheritdoc/>
        public ChoiceRow CreateChoiceRow(string label)
        {
            if (string.IsNullOrWhiteSpace(label)) throw new ArgumentException("A choice row has a label.", nameof(label));
            if (_disposed) throw new ObjectDisposedException(nameof(WindowView));
            // The row takes the tables' seam, so that Windows draws its own parts in the pack's theme (#1299 stage 5, must fix 1).
            var row = new ChoiceRow(label, _theme, _dpi) { ThemeApi = _controlTheme };
            _choiceRows.Add(row);
            row.Disposed += OnChoiceRowDisposed;
            return row;
        }

        /// <summary>The choice rows the view draws again at each theme and DPI: those it made and that are not disposed.</summary>
        internal IReadOnlyList<ChoiceRow> ChoiceRows => _choiceRows.AsReadOnly();

        private void OnChoiceRowDisposed(object sender, EventArgs e) => _choiceRows.Remove((ChoiceRow)sender);

        /// <inheritdoc/>
        public LinkLine CreateLink(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) throw new ArgumentException("A link has words.", nameof(text));
            if (_disposed) throw new ObjectDisposedException(nameof(WindowView));
            var link = new LinkLine(text, _theme);
            _links.Add(link);
            link.Disposed += OnLinkDisposed;
            return link;
        }

        private void OnLinkDisposed(object sender, EventArgs e) => _links.Remove((LinkLine)sender);

        /// <summary>The tables the view draws again at each theme and DPI: those it made and that are not disposed.</summary>
        internal IReadOnlyList<TableView> Tables => _tables.AsReadOnly();

        /// <summary>The drawing canvases the view draws again at each theme and DPI: those it made and that are not disposed.</summary>
        internal IReadOnlyList<DrawingCanvas> Canvases => _canvases.AsReadOnly();

        private void OnTableDisposed(object sender, EventArgs e) => _tables.Remove((TableView)sender);

        private void OnCanvasDisposed(object sender, EventArgs e) => _canvases.Remove((DrawingCanvas)sender);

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
            _pane.ApplyTheme(theme);
            _activity.ApplyTheme(theme);
            if (_sidebar.Pages.IsHandleCreated) TakeExplorerLook();
            _status.ApplyTheme(theme);
            _openCard?.Retheme(theme);
            // The modules' tables, shown or waiting in a body not open now (R4, #310).
            foreach (TableView table in _tables.ToList()) table.ApplyTheme(theme);
            // And the modules' drawing canvases, wherever they wait (T6a, #1167).
            foreach (DrawingCanvas canvas in _canvases.ToList()) canvas.Palette = theme.Drawing;
            foreach (FindingsList list in _lists.ToList()) list.ApplyTheme(theme);
            // And the modules' choice rows (#1299 part c).
            foreach (ChoiceRow row in _choiceRows.ToList()) row.ApplyTheme(theme);
            foreach (LinkLine link in _links.ToList()) link.ApplyTheme(theme);
            if (_window.IsHandleCreated) _api.SetEdgeColour(_window.Handle, theme.Edge);
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _window.HandleCreated -= OnWindowHandleCreated;
            _window.Activated -= OnWindowActivated;
            _window.WindowDpiChanged -= OnWindowDpiChanged;
            _window.Resize -= OnWindowResize;
            _width.Shared -= OnShared;
            _sidebar.Pages.PageChosen -= OnPageChosen;
            _sidebar.Pages.HandleCreated -= OnPagesHandleCreated;
            foreach (Control body in _bodies.Values) body?.Dispose();
            foreach (Control body in _tabBodies.Values) body?.Dispose();
            _menu?.Dispose();
            foreach (Image i in _menuImages) i.Dispose();
            _bodies.Clear();
            // A table or a canvas the content made and put in no body the view owns goes with the view too.
            foreach (TableView table in _tables.ToList()) table.Dispose();
            _tables.Clear();
            foreach (DrawingCanvas canvas in _canvases.ToList()) canvas.Dispose();
            _canvases.Clear();
            foreach (FindingsList list in _lists.ToList()) list.Dispose();
            _lists.Clear();
            foreach (ChoiceRow row in _choiceRows.ToList()) row.Dispose();
            _choiceRows.Clear();
            foreach (LinkLine link in _links.ToList()) link.Dispose();
            _links.Clear();
            _root.Dispose();
        }

        // D1.5: opens the pane on its last tab, or the open page's own, or the first the product supplies; or closes it.
        private void TogglePane()
        {
            if (_width.SidePaneOpen) { _width.Change(s => s.CloseSidePane()); return; }
            string tab = _openTab ?? PageTab() ?? FirstTab();
            if (tab != null) OpenTab(tab); else _width.Change(s => s.OpenSidePane());
        }

        // A2.4: the Activity panel, which takes turns with the pane (#281).
        private void ToggleActivity() => _width.Change(s => { if (s.ActivityPanelOpen) s.CloseActivityPanel(); else s.OpenActivityPanel(); });

        private bool ToggleExpand()
        {
            if (!_width.SidePaneOpen) return false;
            _width.Change(s => s.ToggleExpand());
            return true;
        }

        // D after a redraw: the content's tabs again; a body whose tab is gone is disposed, and where the open tab is gone,
        // the pane closes (#872's rule for pages, held for tabs). Where it stays, D2 shows its title and main button again,
        // as C shows the open page again (#903): both may have changed (#982's gate, quality SHOULD-1).
        private void ShowPaneTabs(WindowContent content)
        {
            foreach (string gone in _tabBodies.Keys.Where(id => content.Tab(id) == null).ToList())
            {
                Control body = _tabBodies[gone];
                _tabBodies.Remove(gone);
                body?.Dispose();
            }
            if (_openTab != null && !(content.Tab(_openTab)?.IsActive ?? false))
            {
                _openTab = null;
                _pane.Show(null, _d2[WindowButtons.TabMenuId], null);
                if (_width.SidePaneOpen) _width.Change(s => s.CloseSidePane());
            }
            else if (_openTab != null)
            {
                Control body;
                _tabBodies.TryGetValue(_openTab, out body);
                _pane.Show(content.Tab(_openTab), _d2[WindowButtons.TabMenuId], body);
            }
            _pane.ShowTabs(content.Tabs, _openTab, OpenTab);
        }

        private string PageTab() => _openPage == null ? null : _shown?.Page(_openPage)?.OpensWithTab;

        private string FirstTab()
        {
            if (_shown == null) return null;
            foreach (SideTab tab in _shown.Tabs) if (tab.IsActive) return tab.Id;
            return null;
        }

        /// <summary>
        /// Opens the menu of the button <paramref name="buttonId"/>, as a native menu (#181's map, rows G1, G4, G5, G6):
        /// G5 or G6 under its D1 button; G4, the account menu, above B2 (<see cref="WindowButtons.AccountId"/>); G1, the
        /// page's menu, under the open page's title (<see cref="WindowButtons.TitleMenuId"/>); or ⋯ More's, under it
        /// (<see cref="WindowButtons.MoreId"/>). The menu is made again at each open, and opens only while its button shows.
        /// </summary>
        /// <exception cref="ArgumentException"><paramref name="buttonId"/> opens no menu.</exception>
        public ContextMenuStrip ShowMenu(string buttonId, bool stayOpen = false)
        {
            ContextMenuStrip menu;
            ToolStrip owner;
            Point at;
            var direction = ToolStripDropDownDirection.BelowLeft;
            ToolStripItem button;
            int dpi = _window.Dpi;
            switch (buttonId)
            {
                case WindowButtons.OpenTabId:
                case WindowButtons.MoveId:
                    menu = buttonId == WindowButtons.OpenTabId
                        ? PaneMenus.TabKinds(_shown?.Tabs ?? new SideTab[0], _openTab, _g5, OpenTab, _theme, dpi, Fresh())
                        : PaneMenus.MoveTo(_g6, _width.PaneOnLeft, _width.Expanded, _theme, dpi, Fresh());
                    // + and Move sit at D1's right end, so their menus open leftward under the button, inside the window.
                    owner = _pane.Tabs;
                    button = owner.Items[buttonId];
                    at = button == null ? Point.Empty : new Point(button.Bounds.Right, button.Bounds.Bottom);
                    break;
                case WindowButtons.AccountId:
                    // G4 opens upward from B2, at its left, as Claude's account menu does.
                    menu = WindowMenus.Account(_g4, _sidebar.Account.SignedIn, _theme, dpi, Fresh());
                    owner = _sidebar.Foot;
                    button = _sidebar.Account;
                    at = new Point(button.Bounds.Left, button.Bounds.Top);
                    direction = ToolStripDropDownDirection.AboveRight;
                    break;
                case WindowButtons.TitleMenuId:
                    // G1 opens under the title, at its left, as Claude's session title's menu does.
                    menu = WindowMenus.Title(_g1, _theme, dpi, Fresh());
                    owner = _top.A2;
                    button = owner.Items[WindowButtons.TitleMenuId];
                    ToolStripItem title = owner.Items[WindowButtons.TitleTextName];
                    at = new Point(title.Bounds.Left, button?.Bounds.Bottom ?? 0);
                    direction = ToolStripDropDownDirection.BelowRight;
                    break;
                case WindowButtons.MoreId:
                    menu = WindowMenus.More(_opener.MorePlaces, _theme, dpi, Fresh());
                    owner = _top.A2End;
                    button = owner.Items[WindowButtons.MoreId];
                    at = button == null ? Point.Empty : new Point(button.Bounds.Right, button.Bounds.Bottom);
                    break;
                default:
                    throw new ArgumentException("The button '" + buttonId + "' opens no menu.", nameof(buttonId));
            }
            _menu?.Dispose();
            _menu = menu;
            // The gallery keeps a menu open on a desktop that is never active, where a menu closes as the window loses focus.
            _menu.AutoClose = !stayOpen;
            if (button != null && button.Available && owner.Visible) _menu.Show(owner, at, direction);
            return _menu;
        }

        // The icons of the menu open before are freed with it: the list is the next menu's.
        private List<Image> Fresh()
        {
            foreach (Image i in _menuImages) i.Dispose();
            _menuImages.Clear();
            return _menuImages;
        }

        // A2 for the open page: its title beside A2.1's ⌄, A2.2 its main action, A2.3 its export and ⋯ More its other ones;
        // none without a page.
        // E2 follows the page too: the open product's status items after E1 (#1128), read again at each open and redraw.
        private void ShowPageButtons(string pageId)
        {
            WindowPage page = pageId == null ? null : _shown?.Page(pageId);
            if (page == null) _opener.Close(); else _opener.Open(_shown, pageId);
            _top.ShowPage(page?.Title, _opener.ExportPlaces);
            _status.ShowItems(_opener.StatusItems, OpenStatusItem);
        }

        // E2: a status item that opens the side pane's tab or a page opens it; one that runs an action is pressed in the line.
        private void OpenStatusItem(StatusItem item)
        {
            if (item.OpensTab != null) OpenTab(item.OpensTab);
            if (item.OpensPage != null) OpenPage(item.OpensPage);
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
            _top.SetPanels(_width.SidePaneOpen, _width.ActivityPanelOpen);
            _sidebar.SetCompact(_width.SidebarCompact);
        }

        // A page picked in B1b opens; picked in the sidebar over the page, it closes the sidebar, as NavigationView's overlay
        // pane closes when an item is picked [NV]. A page the window opens itself (the first, or after a redraw) leaves it.
        private void OnPageChosen(string pageId)
        {
            OpenPage(pageId);
            if (_width.SidebarOverPage) ToggleSidebar();
        }

        /// <summary>
        /// Opens a page of the content in C as the content asks (<see cref="IShellPages.ShowPage"/>, #1438), as a press of its row
        /// in B1b does, and shows it: an expanded side pane, which hides the page (G6.2, WidthRoot), gives it its place back
        /// first, so a press in the pane that opens a page, such as an Issues row, never goes where nothing shows. B1b's own
        /// presses leave the pane as it is. The sidebar over the page closes, as it closes when a page is picked in it
        /// (<see cref="OnPageChosen"/>), so the cell the press goes to is never under it (WCAG 2.4.11; #1599's shell read,
        /// -7976526504, part 4). A page the content does not hold opens nothing.
        /// </summary>
        public void ShowPage(string pageId)
        {
            if (pageId == null || _content == null || _shown?.Page(pageId) == null) return;
            if (_width.Expanded) _width.Change(s => s.ToggleExpand());
            OpenPage(pageId);
            CloseSidebarOverPage();
        }

        // Opens a page in C: its body, made the first time, and its row marked in B1b.
        private void OpenPage(string pageId)
        {
            if (pageId == null || _content == null) return;
            if (pageId != _openPage)
            {
                ShowBody(_shown.Page(pageId));
                _openPage = pageId;
                ShowPageButtons(pageId);
            }
            _sidebar.Pages.ShowOpen(pageId);
        }

        // When Cage opens before its first pile type, only the empty state is shown. Building its tables then
        // lets a later edit refill a detached body, leaving the grids under a hidden WinForms window in Excel.
        // Make the body when it can be attached, whether by navigation or by a redraw of the open page.
        private void ShowBody(WindowPage page)
        {
            using (_dpiApi != null ? DpiContext.Enter(DpiAwareness.PerMonitorV2, _dpiApi) : null)
            {
                Control body = null;
                if (page != null && page.State == PageState.Content && !_bodies.TryGetValue(page.Id, out body))
                {
                    body = _content.CreatePageBody(page.Id);
                    _bodies[page.Id] = body;
                }
                _page.Show(page, body);
            }
        }

        // B1b takes File Explorer's look, dark in a dark pack, for what Windows still draws of it, its scroll bar; its rows,
        // their fold chevrons included, are the window's own (#1027). A contrast theme takes Windows' own look back.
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

        /// <summary>
        /// The panes F6 moves between, in reading order: A1, A2's title, B, C, then D's three (D1's and D2's strips, which F6
        /// enters by an item, and D's body), D before C where the pane is on the left (G6.1); then A2's actions, D1.end's
        /// toggles and D5.
        /// </summary>
        internal Control[] Panes
        {
            get
            {
                Control[] d = { _pane.Tabs, _pane.Header, _width.SidePane };
                var panes = new List<Control> { _top.A1, _top.A2, _width.Sidebar };
                if (_width.PaneOnLeft) { panes.AddRange(d); panes.Add(_width.PageColumn); }
                else { panes.Add(_width.PageColumn); panes.AddRange(d); }
                panes.Add(_top.A2End);
                panes.Add(_top.End);
                panes.Add(_width.ActivityPanel);
                return panes.ToArray();
            }
        }

        /// <summary>D, the side pane's inside: D1, D2 and D3.</summary>
        internal SidePaneView SidePane => _pane;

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

        // The status line's buttons do count toward F6 (#1128): while the line holds a button it sets TabStop, which makes a
        // ToolStrip CanSelect, so the line is counted here and the page column takes F6 through it, onto that button. With
        // no button the line is no tab stop, and F6 reaches the page column only by what its body holds (#824's round-1
        // re-review, architecture SHOULD-1).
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
            _dpi = dpi <= 0 ? DpiScale.Default : dpi;
            foreach (TableView table in _tables.ToList()) table.ApplyDpi(_dpi);
            foreach (DrawingCanvas canvas in _canvases.ToList()) canvas.ApplyDpi(_dpi);
            foreach (FindingsList list in _lists.ToList()) list.ApplyDpi(_dpi);
            foreach (ChoiceRow row in _choiceRows.ToList()) row.ApplyDpi(_dpi);
            _top.ApplyDpi(dpi);
            _sidebar.ApplyDpi(dpi);
            _status.ApplyDpi(dpi);
            _pane.ApplyDpi(dpi);
            _activity.ApplyDpi(dpi);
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
