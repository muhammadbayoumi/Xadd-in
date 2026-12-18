using System;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.window.core;

namespace mbi.platform.window
{
    /// <summary>
    /// The window's parts over one module's content (H2's <see cref="IShellView"/>, #589), as W-S6 part 1 builds them
    /// (#306): the drawn frame, A (the top row) with A3's caption buttons, and under A the root that shares the width
    /// (<see cref="WidthRoot"/>, #754): B, the page with E (the status line) under it, D and D5.
    /// The page shows the first page's body, or nothing where the content has no page or the page no body. The host makes
    /// it with the window, puts <see cref="Root"/> and <see cref="Frame"/> on it, and calls <see cref="Show"/> once. UI
    /// thread only. B, D and D5 take their widths now and stay empty places until W-S6 parts 2 and 4.
    /// </summary>
    public sealed class WindowView : IShellView
    {
        private readonly ShellWindow _window;
        private readonly IWindowFrameApi _api;
        private readonly Control _root;
        private readonly TopRow _top;
        private readonly WidthRoot _width;
        private readonly Panel _page;
        private readonly StatusLine _status;
        private readonly DrawnFrame _frame;
        private WindowTheme _theme;
        private Control _body;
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

            _top = new TopRow(theme, api) { Dock = DockStyle.Top };
            _status = new StatusLine(theme);
            _page = new Panel { BackColor = theme.Background };
            _width = new WidthRoot(theme, _page, _status) { Dock = DockStyle.Fill };
            _root = new Control { Dock = DockStyle.Fill, BackColor = theme.Background };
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

        /// <summary>The page, which holds the open page's body.</summary>
        public Control Page => _page;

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
            string first = FirstPage(content);
            if (first != null)
            {
                _body = bodies.CreatePageBody(first);
                if (_body != null)
                {
                    _body.Dock = DockStyle.Fill;
                    _page.Controls.Add(_body);
                }
            }
            Name(info);
            // The host sets Frame after it makes the view and before Show, on a window whose handle exists: the frame is
            // taken here, once Windows can ask it.
            if (_window.IsHandleCreated) TakeFrame();
        }

        /// <inheritdoc/>
        public void Redraw(ShellViewInfo info)
        {
            if (info == null) throw new ArgumentNullException(nameof(info));
            Name(info);
        }

        /// <summary>Shows E1, the line's words.</summary>
        public void ShowLine(LineMessage message) => _status.ShowLine(message);

        /// <summary>Draws the window in other colours, and gives Windows 11 the edge's.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="theme"/> is null.</exception>
        public void ApplyTheme(WindowTheme theme)
        {
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            _root.BackColor = theme.Background;
            _page.BackColor = theme.Background;
            _top.ApplyTheme(theme);
            _width.ApplyTheme(theme);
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
            _body?.Dispose();
            _root.Dispose();
        }

        private static string FirstPage(WindowContent content)
        {
            foreach (PageGroup group in content.Groups)
                foreach (PageElement element in group.Elements)
                    foreach (WindowPage page in element.Pages)
                        return page.Id;
            return null;
        }

        // The names go in the Form's text only (owner, #306 -7769626550, Q2): Alt+Tab and screen readers read them.
        private void Name(ShellViewInfo info) => _window.Text = info.WorkbookName + " - " + info.ProductName;

        private void ApplyDpi(int dpi)
        {
            _top.ApplyDpi(dpi);
            _status.ApplyDpi(dpi);
            _width.ApplyDpi(dpi);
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
