using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.window;
using mbi.window.core;

namespace mbi.window.webview
{
    /// <summary>
    /// The window that holds a product's web page. It stands alone: it has no owner, so it stays when Excel is minimized, and
    /// it has a taskbar button of its own. It is made and shown Per Monitor v2 (<see cref="Block"/>), so Windows does not
    /// stretch and blur it on a second screen.
    /// <para>
    /// Closing it always disposes it, as no owner can destroy it from outside. Whoever cleans up after the window does so in
    /// its <c>Disposed</c> event.
    /// </para>
    /// </summary>
    public sealed class WebWindow : PlacementForm, IShellDispatcher
    {
        private const int WM_SYSCOLORCHANGE = 0x0015;
        private const int WM_SETTINGCHANGE = 0x001A;
        private const int WM_GETMINMAXINFO = 0x0024;
        private const int WM_NCCALCSIZE = 0x0083;
        private const int WM_NCACTIVATE = 0x0086;
        private const int WM_SETICON = 0x0080;
        private const int WM_SYSCOMMAND = 0x0112;
        private const int WM_DPICHANGED = 0x02E0;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int SC_CLOSE = 0xF060, SC_MINIMIZE = 0xF020, SC_MAXIMIZE = 0xF030, SC_RESTORE = 0xF120;

        private readonly IShellWindowApi _api;
        private readonly IDpiApi _dpiApi;
        private readonly IModuleLog _log;
        private readonly int _threadId;
        private Control _content;
        private Size _frame;
        private int _textSize;
        // Where the window is being sent, while it goes there: Windows can still have it on the screen it leaves.
        private Rectangle _coming;
        // The window's own size as the text grew under it, or empty. It is the smallest size then, until another DPI.
        private Size _kept;
        private bool _opened;
        private WindowMark _mark;
        // Windows' calls for the title bar while the page draws it, and the buttons over its drawing; null while Windows has its own.
        private IWindowFrameApi _drawn;
        private TitleBarButtons _buttons;
        // Windows' command for the new size that waits; 0 for none.
        private int _size;
        // It waits to come in front.
        private bool _comes;
        // Windows does not make it the active one by itself.
        private bool _staysBehind;
        // Whether its page draws the title bar once it is there.
        private bool _willDraw;
        private bool _active;

        private IWindowFrameApi _taskbar;
        private string _taskbarId;
        private bool _taskbarWarned;

        private WebWindow(IShellWindowApi api, IDpiApi dpiApi, IModuleLog log, string title)
        {
            _api = api;
            _dpiApi = dpiApi;
            _log = log;
            _threadId = Thread.CurrentThread.ManagedThreadId;

            Text = title;
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = true;
        }

        /// <summary>The window's DPI as Windows last gave it, never <c>DeviceDpi</c>, which stays 96 here.</summary>
        public int Dpi { get; private set; }

        /// <summary>
        /// The scale the page is drawn at (#2336): <see cref="Dpi"/> times Windows' text size, rounded. WebView2 draws at both
        /// in a Per Monitor v2 window, so the page has as many more pixels in an inside of the same size. Its inside is counted in
        /// logical pixels by it, and its smallest size is; the kept place is measured by <see cref="Dpi"/> alone.
        /// </summary>
        public int PageDpi { get; private set; }

        /// <summary>
        /// The smallest inside of the window, in device pixels at <see cref="PageDpi"/>. Windows is never given more of it than
        /// the work area of the screen the window is on holds.
        /// </summary>
        public Size MinimumPixels { get; private set; }

        /// <summary>Whether the user's close waits in sight for a decision about the projects.</summary>
        internal Func<bool> AsksBeforeClosing { get; set; }

        /// <summary>In front of the others, also from the taskbar. Not one that is hidden, or that already goes.</summary>
        public void ComeInSight()
        {
            if (IsDisposed || !Visible || Opacity == 0) return;
            // As the taskbar does it: straight from us it would not wait for a silent browser, and Excel would.
            if (WindowState == FormWindowState.Minimized) Take(SC_RESTORE);
            // A Minimize that waits still is older.
            else if (_size == SC_MINIMIZE) _size = 0;
            // In front, it gives the keyboard to the browser, and that waits for it too.
            _comes = BrowserSilent?.Invoke() == true;
            StayBehind(_comes);
            if (!_comes) Activate();
        }

        // Where the program is minimized while the window waits, Windows makes the window the active one by itself, and that holds
        // Excel's thread until the browser answers. The style stops it. It goes only once the browser has answered: taken off while
        // the user sends the window away, it holds the thread too.
        private void StayBehind(bool stays)
        {
            if (_staysBehind == stays) return;
            _staysBehind = stays;
            UpdateStyles();
        }

        /// <inheritdoc/>
        protected override CreateParams CreateParams
        {
            get
            {
                var parameters = base.CreateParams;
                if (_staysBehind) parameters.ExStyle |= WS_EX_NOACTIVATE;
                return parameters;
            }
        }

        /// <summary>Continues the user's close once the projects have been dealt with.</summary>
        internal void CloseAsked()
        {
            if (!WaitForPage()) Close();
        }

        private bool WaitForPage()
        {
            if (PutOffClosing?.Invoke() != true) return false;
            // Not Hide: it tells the browser's control, which waits for the browser, and one that hangs never answers.
            Opacity = 0;
            return true;
        }

        /// <summary>
        /// Asked when the user closes the window. Where it says yes the window is only made invisible, and whoever said so closes it soon.
        /// </summary>
        internal Func<bool> PutOffClosing { get; set; }

        /// <summary>
        /// The window is about to be disposed, and its controls are there still. <c>Disposed</c> comes after they have gone. A listener guards
        /// itself.
        /// </summary>
        internal event Action Leaving;

        /// <summary>Whether the browser has missed a turn and still has not answered.</summary>
        internal Func<bool> BrowserSilent { get; set; }

        /// <summary>
        /// Whether a new size waits for a silent browser: minimized, maximized or restored, by a button of ours, the taskbar or a double click.
        /// Windows tells the browser of it and waits, and Excel's thread with it.
        /// </summary>
        internal bool WaitsForBrowser => _size != 0 || _comes;

        /// <summary>The browser was asked again, or has gone: the last new size that waited for it is taken, unless it is silent still.</summary>
        internal void BrowserAsked()
        {
            if (!WaitsForBrowser && !_staysBehind || IsDisposed || BrowserSilent?.Invoke() == true) return;
            StayBehind(false);
            if (_size != 0) Take(_size);
            if (!_comes) return;
            _comes = false;
            Activate();
        }

        // A new size by Windows' own command: at once, or once the browser answers.
        private void Take(int size)
        {
            Message command = Message.Create(Handle, WM_SYSCOMMAND, (IntPtr)size, IntPtr.Zero);
            WndProc(ref command);
        }

        /// <summary>
        /// The window has another DPI and its new bounds, or it read another text size of Windows as it became the active one.
        /// Its inside can be as many pixels as before, and then no event of the size comes. <c>DpiChanged</c> never comes here,
        /// since the message is kept from WinForms. A listener guards itself.
        /// </summary>
        internal event Action DpiTaken;

        /// <summary>What <see cref="Caption"/> says may be another. A listener guards itself.</summary>
        internal event Action CaptionChanged;

        /// <summary>
        /// The title bar as the page draws it: the button under the pointer, whether it is held, whether the window is in front, and
        /// whether it is maximized. Null while Windows has its own.
        /// </summary>
        internal (string Over, bool Held, bool Active, bool Maximized)? Caption =>
            _buttons == null ? ((string, bool, bool, bool)?)null : (_buttons.Over, _buttons.Held, _active, _drawn.IsMaximized(Handle));

        /// <summary>
        /// Takes Windows' title bar off, for a page that draws one in its top row (#2393): its place goes to the window's inside. The
        /// styles stay, and with them the shade, the round corners, the taskbar and Snap. It is Windows' own again once the page is gone
        /// (<see cref="SetContent"/>, <see cref="GiveTitleBarBack"/>). Called again it sets the edge alone.
        /// </summary>
        /// <param name="api">Windows' calls.</param>
        /// <param name="edge">The colour of the line Windows 11 draws round the window.</param>
        internal void DrawTitleBar(IWindowFrameApi api, Color edge)
        {
            using (Block())
            {
                if (_drawn == null)
                {
                    _drawn = api;
                    _buttons = new TitleBarButtons(this, api, _log);
                    _buttons.Changed += () => CaptionChanged?.Invoke();
                    Controls.Add(_buttons);
                    // Over the browser's window.
                    _buttons.BringToFront();
                    api.FrameChanged(Handle);
                    FitButtons();
                }

                api.SetEdgeColour(Handle, edge);
            }

            CaptionChanged?.Invoke();
        }

        /// <summary>Gives Windows its title bar back, for a window whose page is not there. Nothing where Windows has it.</summary>
        internal void GiveTitleBarBack()
        {
            if (_drawn == null) return;
            using (Block())
            {
                IWindowFrameApi api = _drawn;
                TitleBarButtons buttons = _buttons;
                _drawn = null;
                _buttons = null;
                buttons.Dispose();
                api.FrameChanged(Handle);
                // It is painted as it was when it went, in front or behind, until it is told.
                api.DefWindowProc(Handle, WM_NCACTIVATE, _active ? (IntPtr)1 : IntPtr.Zero, IntPtr.Zero);
            }

            CaptionChanged?.Invoke();
        }

        /// <summary>Whether the caller is on the thread that made the window.</summary>
        public bool IsUiThread => Thread.CurrentThread.ManagedThreadId == _threadId;

        /// <summary>
        /// Makes the window in its place, still hidden: where <paramref name="saved"/> says, or else in the middle of the
        /// screen that <paramref name="near"/> is on.
        /// </summary>
        /// <param name="api">The host's window calls.</param>
        /// <param name="dpiApi">The host's DPI calls.</param>
        /// <param name="log">Takes a warning when Windows refuses the Per Monitor v2 block.</param>
        /// <param name="title">The window's title.</param>
        /// <param name="near">The window the user came from; it may be zero.</param>
        /// <param name="saved">The place saved before; null when nothing was saved.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static WebWindow Create(IShellWindowApi api, IDpiApi dpiApi, IModuleLog log, string title, IntPtr near, WindowPlacementRecord saved)
            => Create(api, dpiApi, log, title, near, saved, false);

        /// <summary>The same, for a page that draws the title bar: the smallest size counts none of Windows' own, also before the page is there.</summary>
        internal static WebWindow Create(IShellWindowApi api, IDpiApi dpiApi, IModuleLog log, string title, IntPtr near, WindowPlacementRecord saved, bool drawsTitleBar)
        {
            if (api == null) throw new ArgumentNullException(nameof(api));
            if (dpiApi == null) throw new ArgumentNullException(nameof(dpiApi));
            if (log == null) throw new ArgumentNullException(nameof(log));
            if (title == null) throw new ArgumentNullException(nameof(title));

            using (DpiContext block = DpiContext.Enter(DpiAwareness.PerMonitorV2, dpiApi))
            {
                if (!block.Entered) log.Warning("Windows refused the Per Monitor v2 block, so the window can look blurred.");
                var window = new WebWindow(api, dpiApi, log, title) { _willDraw = drawsTitleBar };
                window.CreateHandle();
                window.Place(near, saved);
                return window;
            }
        }

        /// <summary>Shows the window, once.</summary>
        /// <exception cref="InvalidOperationException">The window was opened before.</exception>
        public void Open()
        {
            if (_opened) throw new InvalidOperationException("A web window is opened once.");
            _opened = true;
            using (Block()) Show();
        }

        /// <summary>Shows a product's mark in the title bar and on the taskbar, once. Without one of that name nothing changes.</summary>
        /// <param name="glyph">The mark's name among <see cref="LucideIcons"/>.</param>
        /// <exception cref="InvalidOperationException">The window shows a mark already.</exception>
        public void ShowMark(string glyph)
        {
            if (_mark != null) throw new InvalidOperationException("A web window shows one mark.");
            if (LucideIcons.ShapesOf(glyph).Count == 0) return;
            _mark = new WindowMark(this, _log, glyph, WindowMark.OnTitle, WindowMark.OnTaskbar);
            Disposed += (s, e) => _mark.Dispose();
            DpiTaken += _mark.Draw;
            _mark.Draw();
        }

        /// <summary>Gives Windows one icon of the window's: 0 is the title bar's, 1 the taskbar's. <c>Icon</c> would give both the same picture.</summary>
        internal void TakeIcon(int which, Icon icon)
        {
            Message message = Message.Create(Handle, WM_SETICON, new IntPtr(which), icon.Handle);
            DefWndProc(ref message);
        }

        /// <summary>
        /// Puts <paramref name="root"/> in the window, filling it, in place of the one before, which is taken out and left to
        /// its owner to dispose.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="root"/> is null.</exception>
        public void SetContent(Control root)
        {
            if (root == null) throw new ArgumentNullException(nameof(root));
            GiveTitleBarBack();
            using (Block())
            {
                if (_content != null && !ReferenceEquals(_content, root)) Controls.Remove(_content);
                root.Dock = DockStyle.Fill;
                if (!Controls.Contains(root)) Controls.Add(root);
                _content = root;
            }
        }

        /// <summary>
        /// The place to save, with today's screens and the window's DPI; null when Windows does not give it. It is called while
        /// the window is open, for example in <c>FormClosing</c>.
        /// </summary>
        public WindowPlacementRecord CapturePlacement()
        {
            using (Block())
            {
                if (!_api.TryGetPlacement(Handle, out Rectangle normal, out bool maximized)) return null;
                return new WindowPlacementRecord(MonitorLayout.KeyOf(_api.Monitors()), normal, maximized, Dpi);
            }
        }

        /// <summary>
        /// Queues <paramref name="action"/> on the window's own thread; once the window has no handle any more it is dropped.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="action"/> is null.</exception>
        public void Post(Action action)
        {
            if (action == null) throw new ArgumentNullException(nameof(action));
            try
            {
                BeginInvoke(action);
            }
            catch (InvalidOperationException)
            {
                // The window is closed: dropped.
            }
        }

        /// <summary>
        /// The Per Monitor v2 block. Everything in the window is made inside it, and after an await the thread is out of it
        /// again, so whoever makes a control or a browser enters it again. Excel calls the add-in with a thread that is only
        /// System aware, and one browser can serve only windows of the same awareness (error 0x8007139F otherwise).
        /// </summary>
        internal DpiContext Block() => DpiContext.Enter(DpiAwareness.PerMonitorV2, _dpiApi);

        /// <inheritdoc/>
        protected override void Dispose(bool disposing)
        {
            if (disposing) Leaving?.Invoke();
            base.Dispose(disposing);
        }

        internal void TakeTaskbarIdentity(IWindowFrameApi api, string id)
        {
            _taskbar = api;
            _taskbarId = id;
            SetTaskbarIdentity(id);
        }

        private void SetTaskbarIdentity(string id)
        {
            if (_taskbar == null) return;
            ModuleGuard.Run(_log, "Setting the window's taskbar button", () =>
            {
                if (_taskbar.SetTaskbarIdentity(Handle, id) || _taskbarWarned) return;
                _taskbarWarned = true;
                _log.Warning("Windows did not give the window a taskbar button of its own.");
            });
        }

        /// <inheritdoc/>
        protected override void OnHandleDestroyed(EventArgs e)
        {
            SetTaskbarIdentity(null);
            base.OnHandleDestroyed(e);
        }

        /// <inheritdoc/>
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            SetTaskbarIdentity(_taskbarId);
            TakeDpi(_api.DpiOf(Handle));
            // A handle made again gets WinForms' own icons after this.
            if (_mark != null) Post(_mark.Draw);
        }

        /// <inheritdoc/>
        protected override void OnClientSizeChanged(EventArgs e)
        {
            FitButtons();
            base.OnClientSizeChanged(e);
            // Maximized is told by a new size: Win+Up and a double click change it too.
            if (_buttons != null) CaptionChanged?.Invoke();
        }

        /// <inheritdoc/>
        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            // The user leaves the window to change Windows' text size in Settings, so it is read again each time the window is
            // the active one. The window stays as it is: its smallest size follows, and the page is told its inside anew.
            int text = _dpiApi.TextSize();
            if (text == _textSize) return;
            // Windows gives a window its smallest size at the next restore, from its corner. One that the text has outgrown would
            // grow past the screen there, and be kept so. It is raised as it opens next, where it is brought inside.
            using (Block()) _kept = _api.TryGetPlacement(Handle, out Rectangle normal, out _) ? normal.Size : Size.Empty;
            TakeText(text);
            FitButtons();
            DpiTaken?.Invoke();
        }

        private static bool IsSize(int command) => command == SC_MINIMIZE || command == SC_MAXIMIZE || command == SC_RESTORE;

        /// <inheritdoc/>
        protected override void WndProc(ref Message m)
        {
            switch (m.Msg)
            {
                // The user's own close. A program's Close() does not come this way, and is never put off.
                case WM_SYSCOMMAND when ((long)m.WParam & 0xFFF0) == SC_CLOSE:
                    _size = 0;
                    _comes = false;
                    if (AsksBeforeClosing?.Invoke() != true && !WaitForPage()) break;
                    m.Result = IntPtr.Zero;
                    return;

                // The last one counts, also over one that waits still and is older.
                case WM_SYSCOMMAND when IsSize((int)((long)m.WParam & 0xFFF0)):
                    // Sent away by the user, it does not come in front after it.
                    if (((long)m.WParam & 0xFFF0) == SC_MINIMIZE) _comes = false;
                    bool waits = BrowserSilent?.Invoke() == true;
                    _size = waits ? (int)((long)m.WParam & 0xFFF0) : 0;
                    if (!waits) break;
                    m.Result = IntPtr.Zero;
                    return;

                // Windows' colours, or its light and dark.
                case WM_SYSCOLORCHANGE:
                case WM_SETTINGCHANGE:
                    base.WndProc(ref m);
                    _mark?.Draw();
                    return;

                case WM_NCCALCSIZE when _drawn != null && m.WParam != IntPtr.Zero:
                    TakeInside(ref m);
                    return;

                case WM_NCACTIVATE:
                    _active = m.WParam != IntPtr.Zero;
                    if (_drawn == null) break;
                    // The release of a press may never come to a window that is behind.
                    if (!_active) _buttons.Drop();
                    CaptionChanged?.Invoke();
                    // Windows would paint its own title over the page's row.
                    m.Result = (IntPtr)1;
                    return;

                case WM_GETMINMAXINFO:
                    base.WndProc(ref m);
                    // A minimized window has no inside, so the frame is read only while the window is normal.
                    if (WindowState == FormWindowState.Normal) _frame = FrameNow();
                    // Out of the block the screen has another size.
                    Size room, least = MinimumPixels + _frame;
                    using (Block())
                    {
                        MonitorInfo here = _api.MonitorOf(m.HWnd);
                        room = (_coming.IsEmpty ? here : ScreenOf(_coming, _api.Monitors(), here)).WorkArea.Size;
                    }

                    // Never more than the screen holds (#2336): at Windows' text of 225 % the smallest inside is 1350 × 900, and
                    // on a screen of 768 the status line would stay out of reach.
                    if (!_kept.IsEmpty) least = new Size(Math.Min(least.Width, _kept.Width), Math.Min(least.Height, _kept.Height));
                    Marshal.WriteInt32(m.LParam, 24, Math.Min(least.Width, room.Width));
                    Marshal.WriteInt32(m.LParam, 28, Math.Min(least.Height, room.Height));
                    return;

                case WM_DPICHANGED:
                    // The smallest size first: setting the bounds asks for it.
                    TakeDpi((int)((long)m.WParam & 0xFFFF));
                    Rectangle suggested = Rectangle.FromLTRB(Marshal.ReadInt32(m.LParam, 0), Marshal.ReadInt32(m.LParam, 4),
                                                             Marshal.ReadInt32(m.LParam, 8), Marshal.ReadInt32(m.LParam, 12));
                    Send(suggested, () => _api.SetBounds(Handle, suggested));
                    FitButtons();
                    DpiTaken?.Invoke();
                    m.Result = IntPtr.Zero;
                    return;
            }

            base.WndProc(ref m);
        }

        private void Place(IntPtr near, WindowPlacementRecord saved)
        {
            IReadOnlyList<MonitorInfo> screens = _api.Monitors();
            MonitorInfo owners = _api.MonitorOf(near);
            Point origin = _api.PrimaryWorkAreaOrigin();
            OpenPlacement place = PlacementRules.ForOpen(saved, MonitorLayout.KeyOf(screens), owners, origin,
                                                         WindowSizes.MinimumWidth, WindowSizes.MinimumHeight);
            var raised = new OpenPlacement(Raised(place, saved, screens, owners, origin), place.Maximized, place.Remembered);
            Send(new Rectangle(raised.Normal.X + origin.X, raised.Normal.Y + origin.Y, raised.Normal.Width, raised.Normal.Height),
                 () => ApplyOpenPlacement(_api, raised));
        }

        // Moves the window, and tells WM_GETMINMAXINFO where to meanwhile. A move to another scale has a second one inside it.
        private void Send(Rectangle to, Action move)
        {
            Rectangle before = _coming;
            _coming = to;
            try
            {
                move();
            }
            finally
            {
                _coming = before;
            }
        }

        // Where the window opens, in workspace coordinates, raised to the smallest inside at the scale its page is drawn at and
        // the frame round it (#2336), which is never more than its screen's work area holds. The first opening stays in the middle of its screen. A
        // remembered place is grown at its corner as PlacementRules grows it, and brought inside the work area where it grew past
        // the edge; one that is large enough is left as it is.
        private Rectangle Raised(OpenPlacement place, WindowPlacementRecord saved, IReadOnlyList<MonitorInfo> screens, MonitorInfo owners, Point origin)
        {
            // As it was saved: PlacementRules has raised it already, by the DPI alone and past a small work area.
            Rectangle from = place.Remembered ? saved.Normal : place.Normal;
            MonitorInfo screen = place.Remembered ? ScreenOf(new Rectangle(from.X + origin.X, from.Y + origin.Y, from.Width, from.Height), screens, owners) : owners;
            var area = new Rectangle(screen.WorkArea.X - origin.X, screen.WorkArea.Y - origin.Y,
                                     screen.WorkArea.Width, screen.WorkArea.Height);
            int dpi = place.Remembered ? saved.Dpi : screen.Dpi;
            // The frame as it is there: the window is still made at the first screen's scale.
            Size frame = FrameNow(), least = Least(PageScale(dpi, _textSize)) + new Size(Scaled(frame.Width, dpi), Scaled(frame.Height, dpi));
            int width = Math.Max(from.Width, Math.Min(least.Width, area.Width));
            int height = Math.Max(from.Height, Math.Min(least.Height, area.Height));
            if (width == from.Width && height == from.Height) return from;
            if (!place.Remembered)
                return new Rectangle(area.Left + (area.Width - width) / 2, area.Top + (area.Height - height) / 2, width, height);
            return new Rectangle(Math.Max(area.Left, Math.Min(from.X, area.Right - width)),
                                 Math.Max(area.Top, Math.Min(from.Y, area.Bottom - height)), width, height);
        }

        // The screen that holds the most of a window, as Windows has it; the one given where none holds any.
        private static MonitorInfo ScreenOf(Rectangle window, IReadOnlyList<MonitorInfo> screens, MonitorInfo otherwise)
        {
            MonitorInfo best = otherwise;
            long most = 0;
            foreach (MonitorInfo screen in screens)
            {
                Rectangle part = Rectangle.Intersect(window, screen.Bounds);
                if ((long)part.Width * part.Height <= most) continue;
                most = (long)part.Width * part.Height;
                best = screen;
            }

            return best;
        }

        // The message starts with the window's outside, which Windows turns into its inside: the sides and the bottom are kept, and the top
        // is the window's own. A maximized window has that much of its frame off the screen.
        private void TakeInside(ref Message m)
        {
            int top = Marshal.ReadInt32(m.LParam, 4);
            _drawn.DefWindowProc(m.HWnd, m.Msg, m.WParam, m.LParam);
            Marshal.WriteInt32(m.LParam, 4, _drawn.IsMaximized(m.HWnd) ? top + _drawn.ResizeFrameHeight(m.HWnd) : top);
            m.Result = IntPtr.Zero;
        }

        // What the outside has round the inside. Windows' title bar is left out where the page will draw one: a window closed at its smallest
        // came back higher by it. The bottom has as much as each side.
        private Size FrameNow()
        {
            Size frame = Size - ClientSize;
            return _willDraw ? new Size(frame.Width, frame.Width / 2) : frame;
        }

        private void FitButtons()
        {
            // A minimized window has no inside.
            if (_buttons != null && WindowState != FormWindowState.Minimized) _buttons.Fit(ClientSize, PageDpi);
        }

        private void TakeDpi(int dpi)
        {
            Dpi = dpi;
            _kept = Size.Empty;
            // Read when the window is made, and at a new DPI.
            TakeText(_dpiApi.TextSize());
        }

        // The page's scale follows, and the smallest inside with it.
        private void TakeText(int text)
        {
            _textSize = text;
            PageDpi = PageScale(Dpi, text);
            MinimumPixels = Least(PageDpi);
        }

        private static Size Least(int pageDpi) => new Size(Whole(WindowSizes.MinimumWidth, pageDpi), Whole(WindowSizes.MinimumHeight, pageDpi));

        // As many pixels as the page counts at least so much in: at an uneven scale a rounded 600 came back as 599, and the page
        // was then under its smallest width.
        private static int Whole(int logical, int pageDpi)
        {
            int pixels = DpiScale.ToPixels(logical, pageDpi);
            return DpiScale.ToLogical(pixels, pageDpi) < logical ? pixels + 1 : pixels;
        }

        private int Scaled(int pixels, int dpi) => (int)Math.Ceiling((double)pixels * dpi / Dpi);

        private static int PageScale(int dpi, int text) => (int)Math.Round(dpi * text / 100.0, MidpointRounding.AwayFromZero);
    }
}
