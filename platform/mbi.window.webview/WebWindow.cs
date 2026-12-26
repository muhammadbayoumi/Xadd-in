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
    /// A window of its own: it has no owner, so it stays when Excel is minimized, and it has a taskbar button. It is made and
    /// shown inside a Per Monitor v2 block and sizes itself, so it is sharp on every monitor. Windows draws its title bar.
    /// Whoever has to clean up after it does so in its <c>Disposed</c>: closing it disposes it.
    /// </summary>
    public sealed class WebWindow : Form, IShellDispatcher
    {
        private const int WM_GETMINMAXINFO = 0x0024;
        private const int WM_WINDOWPOSCHANGING = 0x0046;
        private const int WM_WINDOWPOSCHANGED = 0x0047;
        private const int WM_DPICHANGED = 0x02E0;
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

        /// <summary>The smallest inside of the window, in device pixels at its DPI.</summary>
        public Size MinimumPixels { get; private set; }

        /// <summary>Whether the caller is on the thread that made the window.</summary>
        public bool IsUiThread => Thread.CurrentThread.ManagedThreadId == _threadId;

        /// <summary>
        /// Makes the window in its place, still hidden: where <paramref name="saved"/> says (null when nothing was saved), or
        /// else in the middle of the screen that the window <paramref name="near"/> is on.
        /// </summary>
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
                window.Place(near, saved);
                return window;
            }
        }

        /// <summary>Shows the window, once.</summary>
        /// <exception cref="InvalidOperationException">The window was already opened.</exception>
        public void Open()
        {
            if (_opened) throw new InvalidOperationException("A web window is opened once.");
            _opened = true;
            using (Block()) Show();
        }

        /// <summary>
        /// Puts <paramref name="root"/> in the window, filling it, in place of what was there, which is left to its owner to
        /// dispose. It enters the block itself.
        /// </summary>
        public void SetContent(Control root)
        {
            if (root == null) throw new ArgumentNullException(nameof(root));
            using (Block())
            {
                if (_content != null) Controls.Remove(_content);
                root.Dock = DockStyle.Fill;
                Controls.Add(root);
            }

            _content = root;
        }

        /// <summary>The place to save, under today's screens; null when Windows does not give it.</summary>
        public WindowPlacementRecord CapturePlacement()
        {
            using (Block())
            {
                if (!_api.TryGetPlacement(Handle, out Rectangle normal, out bool maximized)) return null;
                return new WindowPlacementRecord(MonitorLayout.KeyOf(_api.Monitors()), normal, maximized, Dpi);
            }
        }

        /// <summary>Queues <paramref name="action"/> on the window's thread; once the window is closed it is dropped.</summary>
        public void Post(Action action)
        {
            if (action == null) throw new ArgumentNullException(nameof(action));
            try
            {
                BeginInvoke(action);
            }
            catch (InvalidOperationException)
            {
                // The window has no handle any more: dropped.
            }
        }

        /// <summary>
        /// The block that everything in the window is made in. After an await the thread is out of it again, so whoever makes a
        /// control or a browser enters it again.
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
                case WM_GETMINMAXINFO:
                    base.WndProc(ref m);
                    if (WindowState == FormWindowState.Normal) _frame = Size - ClientSize;
                    Marshal.WriteInt32(m.LParam, 24, MinimumPixels.Width + _frame.Width);
                    Marshal.WriteInt32(m.LParam, 28, MinimumPixels.Height + _frame.Height);
                    return;
                case WM_DPICHANGED:
                    TakeDpi((int)((long)m.WParam & 0xFFFF));
                    _api.SetBounds(Handle, Rectangle.FromLTRB(
                        Marshal.ReadInt32(m.LParam, 0), Marshal.ReadInt32(m.LParam, 4), Marshal.ReadInt32(m.LParam, 8), Marshal.ReadInt32(m.LParam, 12)));
                    m.Result = IntPtr.Zero;
                    return;
                case WM_WINDOWPOSCHANGED:
                    bool before = _placed;
                    _placed = true;
                    try { base.WndProc(ref m); }
                    finally { _placed = before; }
                    return;
                case WM_WINDOWPOSCHANGING when _placed:
                    int at = 2 * IntPtr.Size + 16;
                    Marshal.WriteInt32(m.LParam, at, Marshal.ReadInt32(m.LParam, at) | SWP_NOSIZE | SWP_NOMOVE);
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
