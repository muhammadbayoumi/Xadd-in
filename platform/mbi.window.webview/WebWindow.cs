using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.platform.modules;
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
    public sealed class WebWindow : Form, IShellDispatcher
    {
        private const int WM_GETMINMAXINFO = 0x0024;
        private const int WM_WINDOWPOSCHANGING = 0x0046;
        private const int WM_WINDOWPOSCHANGED = 0x0047;
        private const int WM_SYSCOMMAND = 0x0112;
        private const int WM_DPICHANGED = 0x02E0;
        private const int SC_CLOSE = 0xF060;
        private const int SWP_NOSIZE = 0x0001;
        private const int SWP_NOMOVE = 0x0002;

        private readonly IShellWindowApi _api;
        private readonly IDpiApi _dpiApi;
        private readonly int _threadId;
        private Control _content;
        private Size _frame;
        private bool _opened;
        private bool _placed;

        private WebWindow(IShellWindowApi api, IDpiApi dpiApi, string title)
        {
            _api = api;
            _dpiApi = dpiApi;
            _threadId = Thread.CurrentThread.ManagedThreadId;

            Text = title;
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = true;
        }

        /// <summary>The window's DPI as Windows last gave it, never <c>DeviceDpi</c>, which stays 96 here.</summary>
        public int Dpi { get; private set; }

        /// <summary>The smallest inside of the window, in device pixels at <see cref="Dpi"/>.</summary>
        public Size MinimumPixels { get; private set; }

        /// <summary>
        /// Asked when the user closes the window. Where it says yes the window is only made invisible, and whoever said so closes it soon.
        /// </summary>
        internal Func<bool> PutOffClosing { get; set; }

        /// <summary>
        /// The window has another DPI and its new bounds. Its inside can be as many pixels as before, and then no event of the size
        /// comes. <c>DpiChanged</c> never comes here, since the message is kept from WinForms. A listener guards itself.
        /// </summary>
        internal event Action DpiTaken;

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
        {
            if (api == null) throw new ArgumentNullException(nameof(api));
            if (dpiApi == null) throw new ArgumentNullException(nameof(dpiApi));
            if (log == null) throw new ArgumentNullException(nameof(log));
            if (title == null) throw new ArgumentNullException(nameof(title));

            using (DpiContext block = DpiContext.Enter(DpiAwareness.PerMonitorV2, dpiApi))
            {
                if (!block.Entered) log.Warning("Windows refused the Per Monitor v2 block, so the window can look blurred.");
                var window = new WebWindow(api, dpiApi, title);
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

        /// <summary>
        /// Puts <paramref name="root"/> in the window, filling it, in place of the one before, which is taken out and left to
        /// its owner to dispose.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="root"/> is null.</exception>
        public void SetContent(Control root)
        {
            if (root == null) throw new ArgumentNullException(nameof(root));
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
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            TakeDpi(_api.DpiOf(Handle));
        }

        /// <inheritdoc/>
        protected override void WndProc(ref Message m)
        {
            switch (m.Msg)
            {
                // The user's own close. A program's Close() does not come this way, and is never put off.
                case WM_SYSCOMMAND when ((long)m.WParam & 0xFFF0) == SC_CLOSE && PutOffClosing != null && PutOffClosing():
                    // Not Hide: it tells the browser's control, which waits for the browser, and one that hangs never answers.
                    Opacity = 0;
                    m.Result = IntPtr.Zero;
                    return;

                case WM_GETMINMAXINFO:
                    base.WndProc(ref m);
                    // A minimized window has no inside, so the frame is read only while the window is normal.
                    if (WindowState == FormWindowState.Normal) _frame = Size - ClientSize;
                    Marshal.WriteInt32(m.LParam, 24, MinimumPixels.Width + _frame.Width);
                    Marshal.WriteInt32(m.LParam, 28, MinimumPixels.Height + _frame.Height);
                    return;

                case WM_DPICHANGED:
                    // The smallest size first: setting the bounds asks for it.
                    TakeDpi((int)((long)m.WParam & 0xFFFF));
                    _api.SetBounds(Handle, Rectangle.FromLTRB(Marshal.ReadInt32(m.LParam, 0), Marshal.ReadInt32(m.LParam, 4),
                                                              Marshal.ReadInt32(m.LParam, 8), Marshal.ReadInt32(m.LParam, 12)));
                    DpiTaken?.Invoke();
                    m.Result = IntPtr.Zero;
                    return;

                // Back from minimized or maximized, WinForms sets the window's size again, with the frame of the main screen's
                // scale, and on another scale the window grew each time. Windows has already set the right size by then, so what
                // WinForms asks for meanwhile is refused.
                case WM_WINDOWPOSCHANGED:
                    bool before = _placed;
                    _placed = true;
                    try
                    {
                        base.WndProc(ref m);
                    }
                    finally
                    {
                        _placed = before;
                    }
                    return;

                case WM_WINDOWPOSCHANGING when _placed:
                    int flags = 2 * IntPtr.Size + 16;
                    Marshal.WriteInt32(m.LParam, flags, Marshal.ReadInt32(m.LParam, flags) | SWP_NOSIZE | SWP_NOMOVE);
                    break;
            }

            base.WndProc(ref m);
        }

        private void Place(IntPtr near, WindowPlacementRecord saved)
        {
            OpenPlacement place = PlacementRules.ForOpen(saved, MonitorLayout.KeyOf(_api.Monitors()), _api.MonitorOf(near),
                                                         _api.PrimaryWorkAreaOrigin(), WindowSizes.MinimumWidth, WindowSizes.MinimumHeight);
            int before = _api.DpiOf(Handle);
            _api.SetPlacement(Handle, place.Normal);
            // The window is made with the main screen's scale, and going to another screen scales a size that was already right.
            // The second call finds it on its own screen.
            if (_api.DpiOf(Handle) != before) _api.SetPlacement(Handle, place.Normal);
            if (place.Maximized) WindowState = FormWindowState.Maximized;
        }

        private void TakeDpi(int dpi)
        {
            Dpi = dpi;
            MinimumPixels = new Size(DpiScale.ToPixels(WindowSizes.MinimumWidth, dpi), DpiScale.ToPixels(WindowSizes.MinimumHeight, dpi));
        }
    }
}
