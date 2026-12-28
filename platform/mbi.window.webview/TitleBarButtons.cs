using System;
using System.Drawing;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.window;
using mbi.window.core;

namespace mbi.window.webview
{
    /// <summary>
    /// Minimize, maximize and close over the page's own drawing of them (#2393). It paints nothing: it is there because the page cannot tell
    /// Windows where maximize is, which the Snap layouts ask for, and so that the three answer while the browser does not. What it
    /// hears is told to the page, which draws it. Windows' own answers to these messages would draw its own buttons, so none is asked
    /// for. Its Windows calls go through <see cref="IWindowFrameApi"/>.
    /// </summary>
    internal sealed class TitleBarButtons : Control
    {
        /// <summary>What the page calls each button, from left to right.</summary>
        internal static readonly string[] Names = { "minimize", "maximize", "close" };

        private const int Minimize = 0, Maximize = 1, Close = 2, None = -1;
        private const int LogicalWidth = 46;

        private const int HTCLIENT = 1, HTTOP = 12, HTTOPRIGHT = 14;
        private static readonly int[] Hits = { 8, 9, 20 }; // HTMINBUTTON, HTMAXBUTTON, HTCLOSE

        private const int WM_NCHITTEST = 0x0084;
        private const int WM_NCMOUSEMOVE = 0x00A0;
        private const int WM_NCLBUTTONDOWN = 0x00A1;
        private const int WM_NCLBUTTONUP = 0x00A2;
        private const int WM_NCLBUTTONDBLCLK = 0x00A3;
        private const int WM_NCRBUTTONDOWN = 0x00A4;
        private const int WM_NCXBUTTONDBLCLK = 0x00AD;
        private const int WM_NCMOUSELEAVE = 0x02A2;

        private const int SC_MINIMIZE = 0xF020, SC_MAXIMIZE = 0xF030, SC_CLOSE = 0xF060, SC_RESTORE = 0xF120;
        private const int WS_EX_TRANSPARENT = 0x20;

        private readonly Form _window;
        private readonly IWindowFrameApi _api;
        private readonly IModuleLog _log;
        // The button under the pointer, and the one that was pressed and not released yet.
        private int _over = None;
        private int _pressed = None;
        // The command of a press that came while the browser was silent; 0 for none.
        private int _kept;

        /// <summary>Makes the control; <see cref="Fit"/> gives it its place.</summary>
        /// <param name="window">The window whose buttons these are.</param>
        /// <param name="api">Windows' calls.</param>
        /// <param name="log">Takes what a listener throws.</param>
        internal TitleBarButtons(Form window, IWindowFrameApi api, IModuleLog log)
        {
            _window = window ?? throw new ArgumentNullException(nameof(window));
            _api = api ?? throw new ArgumentNullException(nameof(api));
            _log = log ?? throw new ArgumentNullException(nameof(log));
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
        }

        /// <summary>What <see cref="Over"/> or <see cref="Held"/> says is another.</summary>
        internal event Action Changed;

        /// <summary>The button to draw as under the pointer, by its name, or an empty text. While one is pressed no other is.</summary>
        internal string Over => _over == None || (_pressed != None && _pressed != _over) ? "" : Names[_over];

        /// <summary>Whether that button is drawn pressed.</summary>
        internal bool Held => _pressed != None && _pressed == _over;

        /// <summary>Takes the control's place: the right end of the window's inside, as wide and high as the page draws the three.</summary>
        /// <param name="inside">The window's inside, in device pixels.</param>
        /// <param name="dpi">The scale the page is drawn at.</param>
        internal void Fit(Size inside, int dpi)
        {
            int width = DpiScale.ToPixels(Names.Length * LogicalWidth, dpi);
            Bounds = new Rectangle(inside.Width - width, 0, width, DpiScale.ToPixels(WindowSizes.TopRowHeight, dpi));
        }

        /// <summary>Drops a press, since its release may never come here: the window is no longer in front.</summary>
        internal void Drop() => Take(None, None);

        /// <inheritdoc/>
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams made = base.CreateParams;
                made.ExStyle |= WS_EX_TRANSPARENT;
                return made;
            }
        }

        /// <inheritdoc/>
        protected override void OnPaintBackground(PaintEventArgs e)
        {
        }

        /// <inheritdoc/>
        protected override void OnPaint(PaintEventArgs e)
        {
        }

        /// <inheritdoc/>
        protected override void WndProc(ref Message m)
        {
            int hit = (int)(long)m.WParam;
            switch (m.Msg)
            {
                case WM_NCHITTEST:
                    long at = (long)m.LParam;
                    m.Result = (IntPtr)HitAt(new Point(unchecked((short)at), unchecked((short)(at >> 16))));
                    return;

                case WM_NCMOUSEMOVE:
                    Take(Array.IndexOf(Hits, hit), _pressed);
                    break;

                case WM_NCMOUSELEAVE:
                    Drop();
                    break;

                // A double click is two presses.
                case WM_NCLBUTTONDOWN:
                case WM_NCLBUTTONDBLCLK:
                    int down = Array.IndexOf(Hits, hit);
                    Take(down, down);
                    if (down == None) PassToEdge(m.Msg, m.WParam, m.LParam);
                    break;

                case WM_NCLBUTTONUP:
                    int up = Array.IndexOf(Hits, hit);
                    bool same = up != None && up == _pressed;
                    Take(up, None);
                    // Last: close can end this control.
                    if (same) Press(up);
                    break;

                default:
                    // The other buttons of the mouse do nothing here.
                    if (m.Msg >= WM_NCRBUTTONDOWN && m.Msg <= WM_NCXBUTTONDBLCLK) break;
                    base.WndProc(ref m);
                    return;
            }

            m.Result = IntPtr.Zero;
        }

        // The top of the window is still where it is made higher, over its buttons too, and its corner wider. Not while it is maximized.
        private int HitAt(Point screen)
        {
            Rectangle window = _window.Bounds;
            if (!_api.IsMaximized(_window.Handle) && screen.Y < window.Top + _api.ResizeFrameHeight(_window.Handle))
                return screen.X >= window.Right - _api.ResizeCornerWidth(_window.Handle) ? HTTOPRIGHT : HTTOP;
            Point here = PointToClient(screen);
            return ClientRectangle.Contains(here) ? Hits[here.X * Names.Length / Width] : HTCLIENT;
        }

        private Rectangle PlaceOf(int button)
        {
            int left = button * Width / Names.Length;
            return new Rectangle(left, 0, (button + 1) * Width / Names.Length - left, Height);
        }

        // The form's own edge takes the press, once this message has ended: Windows holds the thread until the resizing does.
        private void PassToEdge(int message, IntPtr hit, IntPtr at) => BeginInvoke(new Action(() =>
        {
            if (!_window.IsDisposed) _api.DefWindowProc(_window.Handle, message, hit, at);
        }));

        private void Take(int over, int pressed)
        {
            string was = Over;
            bool held = Held;
            // Asked for by whatever finds the pointer here first, a press too. On this control's own handle: asked for the form's, Windows
            // would say at once that the pointer has left.
            if (_over == None && over != None) _api.TrackNonClientLeave(Handle);
            _over = over;
            _pressed = pressed;
            if (was != Over || held != Held) ModuleGuard.Run(_log, "Telling the page the title bar's buttons", () => Changed?.Invoke());
        }

        private void Press(int button)
        {
            int command = button == Minimize ? SC_MINIMIZE : button == Close ? SC_CLOSE : _api.IsMaximized(_window.Handle) ? SC_RESTORE : SC_MAXIMIZE;
            // Windows waits for the browser during a size change, so the press waits instead, and the last one counts. Close has its own
            // wait (WebWindow.PutOffClosing).
            bool waits = button != Close && Silent;
            _kept = waits ? command : 0;
            if (!waits) _api.SystemCommand(_window.Handle, command);
        }

        private bool Silent => _window is WebWindow web && web.BrowserSilent?.Invoke() == true;

        /// <summary>
        /// Does the press that was kept, where the browser answers again. A browser that is ended takes its press with it: this control
        /// goes with the title bar.
        /// </summary>
        internal void TakeKept()
        {
            if (_kept == 0 || Silent) return;
            int command = _kept;
            _kept = 0;
            _api.SystemCommand(_window.Handle, command);
        }

        /// <inheritdoc/>
        protected override AccessibleObject CreateAccessibilityInstance() => new Bar(this);

        private sealed class Bar : ControlAccessibleObject
        {
            private readonly TitleBarButtons _owner;

            internal Bar(TitleBarButtons owner) : base(owner) => _owner = owner;

            public override string Name => "Window controls";

            public override AccessibleRole Role => AccessibleRole.TitleBar;

            public override int GetChildCount() => Names.Length;

            public override AccessibleObject GetChild(int index) => index >= 0 && index < Names.Length ? new Button(_owner, index) : null;
        }

        private sealed class Button : AccessibleObject
        {
            private readonly TitleBarButtons _owner;
            private readonly int _button;

            internal Button(TitleBarButtons owner, int button)
            {
                _owner = owner;
                _button = button;
            }

            // A screen reader can keep it after the page has gone, or the window.
            private bool Gone => _owner.IsDisposed || _owner._window.IsDisposed;

            public override string Name => _button == Minimize ? "Minimize" : _button != Maximize ? "Close"
                : !Gone && _owner._api.IsMaximized(_owner._window.Handle) ? "Restore" : "Maximize";

            public override AccessibleRole Role => AccessibleRole.PushButton;

            public override string DefaultAction => "Press";

            public override AccessibleObject Parent => _owner.AccessibilityObject;

            public override Rectangle Bounds => Gone ? Rectangle.Empty : _owner.RectangleToScreen(_owner.PlaceOf(_button));

            public override void DoDefaultAction()
            {
                if (!Gone) _owner.Press(_button);
            }
        }
    }
}
