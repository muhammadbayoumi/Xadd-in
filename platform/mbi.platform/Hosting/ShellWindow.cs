using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace mbi.platform.hosting
{
    /// <summary>
    /// The frame a drawn caption plugs into (the window session's condition 1, #306 -7751186342). The shell window asks it
    /// first for these messages; when it answers true the message is handled, with the frame's <c>m.Result</c>, and
    /// Windows' own handling is skipped. When it answers false, Windows handles it as if there were no frame.
    /// </summary>
    public interface IWindowFrame
    {
        /// <summary>Handles <c>WM_NCCALCSIZE</c>, or returns false to leave it to Windows.</summary>
        bool TryNcCalcSize(ref Message m);

        /// <summary>Handles <c>WM_NCHITTEST</c>, or returns false to leave it to Windows.</summary>
        bool TryNcHitTest(ref Message m);

        /// <summary>
        /// Handles a non-client message, or returns false to leave it to Windows. Asked for <c>WM_NCMOUSEMOVE</c>,
        /// <c>WM_NCMOUSELEAVE</c>, <c>WM_NCLBUTTONDOWN</c>, <c>WM_NCLBUTTONUP</c>, <c>WM_NCLBUTTONDBLCLK</c>,
        /// <c>WM_NCRBUTTONUP</c> and <c>WM_NCACTIVATE</c> (#619): once the hit test answers a caption button
        /// (<c>HTMAXBUTTON</c>, which gives Snap layouts), the pointer over it arrives as these, and left to Windows a press
        /// tracks Windows' own button over the drawn one. A frame that handles <c>WM_NCACTIVATE</c> sets
        /// <c>m.Result</c> to TRUE, or the window stays active.
        /// </summary>
        bool TryNonClientMessage(ref Message m);
    }

    /// <summary>
    /// A module's window over Excel (design 3.2.2, STATIONX-DESIGN.md:944-954): Windows' sizable frame with its minimise
    /// and maximise boxes (Oxygen decision 0028, #488; the window session's condition 2), no taskbar button, owned by the
    /// workbook's window, which is read once. The host creates and shows it inside a Per Monitor v2 block and scales it
    /// itself from logical units at <see cref="Dpi"/> (design 3.3, option C), so WinForms' own scaling is off.
    /// <para>
    /// The window session draws its frame through <see cref="Frame"/> and <see cref="SetContent"/> and never edits this
    /// file. Cleanup hangs on <see cref="Destroyed"/>, because <c>FormClosing</c> never fires when the workbook closes and
    /// destroys the window (SP-S Q1, #131 -7751768393).
    /// </para>
    /// </summary>
    public class ShellWindow : Form, IShellDispatcher
    {
        private const int WM_GETMINMAXINFO = 0x0024;
        private const int WM_NCCALCSIZE = 0x0083;
        private const int WM_NCHITTEST = 0x0084;
        private const int WM_NCACTIVATE = 0x0086;
        private const int WM_NCMOUSEMOVE = 0x00A0;
        private const int WM_NCLBUTTONDOWN = 0x00A1;
        private const int WM_NCLBUTTONUP = 0x00A2;
        private const int WM_NCLBUTTONDBLCLK = 0x00A3;
        private const int WM_NCRBUTTONUP = 0x00A5;
        private const int WM_NCMOUSELEAVE = 0x02A2;
        private const int WM_EXITSIZEMOVE = 0x0232;
        private const int WM_DPICHANGED = 0x02E0;

        private readonly IShellWindowApi _api;
        private readonly int _minLogicalWidth;
        private readonly int _minLogicalHeight;
        private readonly int _threadId;
        private Control _content;
        private Size _minimumPixels;
        private Size _frame;
        private int _lastDpi = DpiScale.Default;
        private bool _shown;
        private bool _destroyed;
        private bool _wasForeground;
        private IDisposable _keys;

        /// <summary>
        /// A window owned by <paramref name="owner"/>, whose client area is at least the given logical size at its DPI.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="api"/> is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="owner"/> is zero.</exception>
        /// <exception cref="ArgumentOutOfRangeException">A minimum is below 1.</exception>
        public ShellWindow(IShellWindowApi api, IntPtr owner, int minLogicalWidth, int minLogicalHeight)
        {
            if (api == null) throw new ArgumentNullException(nameof(api));
            if (owner == IntPtr.Zero) throw new ArgumentException("A shell window has an owner window.", nameof(owner));
            if (minLogicalWidth < 1) throw new ArgumentOutOfRangeException(nameof(minLogicalWidth), minLogicalWidth, "A minimum is positive.");
            if (minLogicalHeight < 1) throw new ArgumentOutOfRangeException(nameof(minLogicalHeight), minLogicalHeight, "A minimum is positive.");

            _api = api;
            OwnerHandle = owner;
            _minLogicalWidth = minLogicalWidth;
            _minLogicalHeight = minLogicalHeight;
            _threadId = Thread.CurrentThread.ManagedThreadId;

            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.Sizable;
            MinimizeBox = true;
            MaximizeBox = true;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
        }

        /// <summary>Raised once when the window's handle is destroyed for good, by any close path. The one cleanup hook.</summary>
        public event EventHandler Destroyed;

        /// <summary>Raised when the user ends a move or a resize (<c>WM_EXITSIZEMOVE</c>): the host saves the placement.</summary>
        public event EventHandler MoveSizeEnded;

        /// <summary>Raised after the window took a new DPI and its suggested bounds; the argument is the new DPI.</summary>
        public event EventHandler<int> WindowDpiChanged;

        /// <summary>The workbook window that owns this one, read once when it was created and never re-read.</summary>
        public IntPtr OwnerHandle { get; }

        /// <summary>
        /// The window's DPI from Windows (<c>GetDpiForWindow</c>), never <c>DeviceDpi</c> (SP-S2). Before the handle exists
        /// or after it is destroyed, the last DPI it had (96 at first): reading it never creates a handle.
        /// </summary>
        public int Dpi => IsHandleCreated && !_destroyed ? _api.DpiOf(Handle) : _lastDpi;

        /// <summary>
        /// The smallest client area the user can drag the window to, in device pixels: the logical minimum at
        /// <see cref="Dpi"/>, which is the content's (#782). <c>WM_GETMINMAXINFO</c> answers it with the window's frame on
        /// top, so a drawn frame's resize borders never come out of it. It is answered there, not through
        /// <c>MinimumSize</c>, whose setter moves (and can activate) a visible window.
        /// </summary>
        public Size MinimumPixels => _minimumPixels;

        /// <summary>
        /// The drawn frame, asked first for <c>WM_NCCALCSIZE</c>, <c>WM_NCHITTEST</c> and the non-client messages
        /// <see cref="IWindowFrame.TryNonClientMessage"/> lists; null leaves Windows' caption.
        /// </summary>
        public IWindowFrame Frame { get; set; }

        /// <summary>Whether the caller is on the thread that created the window.</summary>
        public bool IsUiThread => Thread.CurrentThread.ManagedThreadId == _threadId;

        /// <summary>
        /// Puts <paramref name="root"/> in the window, filling it, in place of the previous root, which is removed and left
        /// to its owner to dispose.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="root"/> is null.</exception>
        public void SetContent(Control root)
        {
            if (root == null) throw new ArgumentNullException(nameof(root));
            SuspendLayout();
            try
            {
                if (_content != null && !ReferenceEquals(_content, root)) Controls.Remove(_content);
                root.Dock = DockStyle.Fill;
                if (!Controls.Contains(root)) Controls.Add(root);
                _content = root;
            }
            finally
            {
                ResumeLayout(true);
            }
        }

        /// <summary>
        /// Applies where the window opens (design 3.10), before it is shown: the restored bounds through
        /// <c>SetWindowPlacement</c>, then maximised when the placement says so. Creates the handle when it has none.
        /// </summary>
        /// <exception cref="InvalidOperationException">The window was already shown.</exception>
        public void ApplyPlacement(OpenPlacement placement)
        {
            if (_shown || Visible) throw new InvalidOperationException("A placement is applied before the window is shown.");
            // Twice: the window is made at the main screen's DPI, and Windows scales the size once more as it changes to a
            // screen of another one. The second call finds it on its own screen, and the size asked for stays (#1992).
            _api.SetPlacement(Handle, placement.Normal);
            _api.SetPlacement(Handle, placement.Normal);
            WindowState = placement.Maximized ? FormWindowState.Maximized : FormWindowState.Normal;
        }

        /// <summary>
        /// The placement to remember under <paramref name="layoutKey"/>; null when the handle is gone or Windows does not
        /// give it.
        /// </summary>
        public WindowPlacementRecord CapturePlacement(string layoutKey)
        {
            if (!IsHandleCreated || _destroyed) return null;
            Rectangle normal;
            bool maximized;
            if (!_api.TryGetPlacement(Handle, out normal, out maximized)) return null;
            return new WindowPlacementRecord(layoutKey, normal, maximized, Dpi);
        }

        /// <summary>
        /// Shows the window owned by <see cref="OwnerHandle"/>. The owner is set once: <c>Form.Show(IWin32Window)</c>
        /// throws once the form is visible.
        /// </summary>
        /// <exception cref="InvalidOperationException">The window was already shown.</exception>
        public void ShowOwned()
        {
            if (_shown || Visible) throw new InvalidOperationException("A shell window is shown once.");
            _shown = true;
            ShowCore(new OwnerWindow(OwnerHandle));
        }

        /// <summary>
        /// Queues <paramref name="action"/> on the window's own thread, in its window procedure and DPI context (design 3.3
        /// rule 2); after the window is destroyed it is dropped.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="action"/> is null.</exception>
        public void Post(Action action)
        {
            if (action == null) throw new ArgumentNullException(nameof(action));
            if (_destroyed || !IsHandleCreated) return;
            try
            {
                BeginInvoke(action);
            }
            catch (InvalidOperationException)
            {
                // The handle went between the check and the post (a re-creation seen from another thread): dropped.
            }
        }

        /// <summary>Shows the form with its owner. Tests replace it, since a test never shows a window.</summary>
        protected virtual void ShowCore(IWin32Window owner) => Show(owner);

        /// <summary>
        /// Every handle is born owned by <see cref="OwnerHandle"/>: <c>Show(owner)</c> sets the owner on the current handle
        /// only, so a re-creation (<c>RightToLeftLayout</c>, <c>FormBorderStyle</c>, <c>ShowInTaskbar</c>) would otherwise
        /// leave it owned by WinForms' hidden window, outside its workbook's z-order and close.
        /// </summary>
        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.Parent = OwnerHandle;
                return cp;
            }
        }

        /// <inheritdoc/>
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyMinimum(Dpi);
        }

        /// <summary>
        /// While the window is active its keys are routed past Excel's loop (#1332; design-shell 3.7, option B: "installed
        /// only while a shell window is active"). Option A, the host's filter forwarding <c>QueryService</c>, cannot work
        /// on .NET Framework 4.8: a form shown outside <c>Application.Run</c> never asks for a component manager.
        /// </summary>
        protected override void OnActivated(EventArgs e)
        {
            if (_keys == null && !_destroyed && IsHandleCreated) _keys = _api.RouteKeys(this);
            base.OnActivated(e);
        }

        /// <summary>Ends the key route: an inactive window gets no keys, and Excel's loop is left as it was.</summary>
        protected override void OnDeactivate(EventArgs e)
        {
            EndKeyRoute();
            base.OnDeactivate(e);
        }

        /// <inheritdoc/>
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            _wasForeground = !e.Cancel && IsHandleCreated && _api.Foreground() == Handle;
        }

        /// <inheritdoc/>
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            // Without this Excel activates another workbook, not the owner (SP-S3). Only when the user was in this window:
            // a close made in code while the user works elsewhere never moves them.
            if (_wasForeground && _api.IsWindow(OwnerHandle)) _api.Activate(OwnerHandle);
        }

        /// <inheritdoc/>
        protected override void OnHandleDestroyed(EventArgs e)
        {
            base.OnHandleDestroyed(e);
            if (RecreatingHandle || _destroyed) return;
            _destroyed = true;
            EndKeyRoute();
            Destroyed?.Invoke(this, EventArgs.Empty);
        }

        /// <inheritdoc/>
        protected override void WndProc(ref Message m)
        {
            switch (m.Msg)
            {
                case WM_NCCALCSIZE:
                    if (Frame != null && Frame.TryNcCalcSize(ref m)) return;
                    break;
                case WM_NCHITTEST:
                    if (Frame != null && Frame.TryNcHitTest(ref m)) return;
                    break;
                case WM_NCMOUSEMOVE:
                case WM_NCMOUSELEAVE:
                case WM_NCLBUTTONDOWN:
                case WM_NCLBUTTONUP:
                case WM_NCLBUTTONDBLCLK:
                case WM_NCRBUTTONUP:
                case WM_NCACTIVATE:
                    if (Frame != null && Frame.TryNonClientMessage(ref m)) return;
                    break;
                case WM_GETMINMAXINFO:
                    base.WndProc(ref m);
                    // MINMAXINFO.ptMinTrackSize is at byte 24 (after ptReserved, ptMaxSize and ptMaxPosition). It is the
                    // whole window's, so the frame comes on top of the client's minimum.
                    Size frame = ReadFrame();
                    Marshal.WriteInt32(m.LParam, 24, _minimumPixels.Width + frame.Width);
                    Marshal.WriteInt32(m.LParam, 28, _minimumPixels.Height + frame.Height);
                    return;
                case WM_DPICHANGED:
                    OnDpiChangedMessage(ref m);
                    return;
                case WM_EXITSIZEMOVE:
                    base.WndProc(ref m);
                    MoveSizeEnded?.Invoke(this, EventArgs.Empty);
                    return;
            }

            base.WndProc(ref m);
        }

        private void EndKeyRoute()
        {
            IDisposable keys = _keys;
            _keys = null;
            keys?.Dispose();
        }

        private void OnDpiChangedMessage(ref Message m)
        {
            // Design 3.3 rule 5: the new DPI is the low word of wParam (x and y are equal), and the suggested rectangle in
            // lParam is applied with SetWindowPos.
            int dpi = (int)((long)m.WParam & 0xFFFF);
            var suggested = Marshal.PtrToStructure<NativeRect>(m.LParam);
            SuspendLayout();
            try
            {
                // The minimum first, as a field: SetWindowPos asks WM_GETMINMAXINFO, so the new DPI's minimum applies.
                ApplyMinimum(dpi);
                _api.SetBounds(Handle, Rectangle.FromLTRB(suggested.Left, suggested.Top, suggested.Right, suggested.Bottom));
            }
            finally
            {
                ResumeLayout(true);
            }

            m.Result = IntPtr.Zero;
            WindowDpiChanged?.Invoke(this, dpi);
        }

        // The window's frame: its size less its client's, read live, so it is Windows' caption and borders or the drawn
        // frame's resize borders, at the DPI the window has (#782). Read only while the window is restored, since that is
        // the size the minimum holds; otherwise the last restored frame. A minimised window's client is empty, and a
        // maximised one under the drawn frame has a resize border at its top that the restored one has not. Until the
        // window has been read restored, the first reading with a client stands in. WinForms keeps the sizes from
        // GetWindowRect and GetClientRect after every move, resize and frame change (WM_WINDOWPOSCHANGED). A DPI change
        // asks for this before Windows resizes the frame, so the old DPI's frame holds until the next resize.
        // Called only from WM_GETMINMAXINFO, which Windows sends to a live handle.
        private Size ReadFrame()
        {
            Size client = ClientSize;
            if (client.Width <= 0 || client.Height <= 0) return _frame;
            Rectangle normal;
            bool maximized;
            if (_frame != Size.Empty && _api.TryGetPlacement(Handle, out normal, out maximized) && maximized) return _frame;
            _frame = new Size(Math.Max(0, Width - client.Width), Math.Max(0, Height - client.Height));
            return _frame;
        }

        private void ApplyMinimum(int dpi)
        {
            if (dpi <= 0) dpi = DpiScale.Default;
            _lastDpi = dpi;
            _minimumPixels = new Size(DpiScale.ToPixels(_minLogicalWidth, dpi), DpiScale.ToPixels(_minLogicalHeight, dpi));
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        private sealed class OwnerWindow : IWin32Window
        {
            public OwnerWindow(IntPtr handle)
            {
                Handle = handle;
            }

            public IntPtr Handle { get; }
        }
    }
}
