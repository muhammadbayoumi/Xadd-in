using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Win32;

namespace TwoScreens
{
    /// <summary>
    /// One window with no owner and its own taskbar button. The new way is a Per Monitor v2 window that scales itself, as the
    /// product's ShellWindow does. The old way is a System aware window that WinForms scales once, as the first test's
    /// ShellForm was.
    /// </summary>
    internal class QuickWindow : Form
    {
        private const int WM_GETMINMAXINFO = 0x0024, WM_WINDOWPOSCHANGING = 0x0046, WM_WINDOWPOSCHANGED = 0x0047, WM_DISPLAYCHANGE = 0x007E,
            WM_ENTERSIZEMOVE = 0x0231, WM_EXITSIZEMOVE = 0x0232, WM_DPICHANGED = 0x02E0;

        // In logical pixels, 96 to the inch.
        private static readonly Size First = new Size(1100, 700), Smallest = new Size(640, 420);
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
        private static readonly string PlaceFile = Path.Combine(Program.Folder, "place.txt");

        private readonly bool _old;
        private readonly Timer _settle = new Timer { Interval = 600 };
        private readonly Dictionary<string, object> _cells = new Dictionary<string, object>();
        private WebView2 _view;
        private TaskCompletionSource<bool> _browserEnded;
        private bool _ready, _dragging, _closed, _placed;
        private Size _minimum, _frame;

        // What the log last said, so that a line is written only for a change.
        private FormWindowState _state;
        private Rectangle _bounds;
        private int _screen, _dpi, _moves, _sizes, _checks;
        private string _screens;

        internal QuickWindow(bool old)
        {
            _old = old;
            Icon = SystemIcons.Application;
            ShowInTaskbar = true;
            if (old)
            {
                SuspendLayout();
                StartPosition = FormStartPosition.CenterScreen;
                AutoScaleDimensions = new SizeF(96, 96);
                AutoScaleMode = AutoScaleMode.Dpi;
                Size = First;
                MinimumSize = Smallest;
                ResumeLayout(true);
            }
            else
            {
                StartPosition = FormStartPosition.Manual;
                AutoScaleMode = AutoScaleMode.None;
            }
            _settle.Tick += Settled;
            StartPage();
        }

        /// <summary>
        /// Before it is shown: where it was when it was last closed, set as the product sets it, or else the middle of the
        /// main screen. Windows brings a place that is off every screen back into view. The old way always opens centred.
        /// </summary>
        internal void Place()
        {
            if (_old) return;
            SetMinimum(Native.GetDpiForWindow(Handle));
            if (File.Exists(PlaceFile))
            {
                int[] n = File.ReadAllText(PlaceFile).Split(',').Select(int.Parse).ToArray();
                var place = new Native.Placement
                {
                    Length = Marshal.SizeOf(typeof(Native.Placement)),
                    Normal = new Native.Rect { Left = n[0], Top = n[1], Right = n[2], Bottom = n[3] },
                };
                // The window starts with the main screen's scale. Put on another screen it is scaled once more, on top of a size
                // that was already right (1100x700 opened as 880x560). The second call finds it on its own screen.
                Native.SetWindowPlacement(Handle, ref place);
                Native.SetWindowPlacement(Handle, ref place);
                if (n[4] == 1) WindowState = FormWindowState.Maximized;
                Log.Write("placed", $"asked for {place.Normal}, got {Where()}");
                return;
            }
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            int width = Math.Min(Pixels(First.Width), area.Width), height = Math.Min(Pixels(First.Height), area.Height);
            Native.SetWindowPos(Handle, IntPtr.Zero, area.X + (area.Width - width) / 2, area.Y + (area.Height - height) / 2, width, height,
                Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
        }

        private void SavePlace()
        {
            var place = new Native.Placement { Length = Marshal.SizeOf(typeof(Native.Placement)) };
            if (_old || !Native.GetWindowPlacement(Handle, ref place)) return;
            Native.Rect r = place.Normal;
            File.WriteAllText(PlaceFile, $"{r.Left},{r.Top},{r.Right},{r.Bottom},{(WindowState == FormWindowState.Maximized ? 1 : 0)}");
        }

        private string Title => _old ? "Two screens: the OLD way" : "Two screens: the new way";

        private DpiBlock Block() => _old ? null : new DpiBlock(DpiBlock.PerMonitorV2);

        private int Pixels(int logical) => (int)Math.Round(logical * _dpi / 96.0, MidpointRounding.AwayFromZero);

        private void SetMinimum(int dpi)
        {
            _dpi = dpi;
            _minimum = new Size(Pixels(Smallest.Width), Pixels(Smallest.Height));
        }

        // ---- The page

        /// <summary>
        /// Makes the web view and loads the page. After an await the thread is System aware again, so each part that makes a
        /// window goes into the block again.
        /// </summary>
        private async void StartPage()
        {
            Text = Title + " (opening the page, please wait)";
            for (int attempt = 1; !_closed; attempt++)
            {
                WebView2 view;
                using (Block())
                {
                    view = new WebView2 { Dock = DockStyle.Fill };
                    Controls.Add(view);
                }
                _view = view;
                try
                {
                    // A folder for each way: a System aware window cannot join a Per Monitor v2 window's browser (0x8007139F).
                    var environment = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Program.Folder, _old ? "data-old" : "data-new"));
                    var ended = _browserEnded = new TaskCompletionSource<bool>();
                    environment.BrowserProcessExited += (s, e) =>
                    {
                        Log.Write("browser", $"process {e.BrowserProcessId} ended: {e.BrowserProcessExitKind}");
                        ended.TrySetResult(true);
                    };
                    Task made;
                    using (Block()) made = view.EnsureCoreWebView2Async(environment);
                    await made;
                    OpenPage(view.CoreWebView2);
                    return;
                }
                catch (Exception e)
                {
                    if (_closed) return;
                    Log.Write("failed", $"the page did not open, attempt {attempt}: {e.GetType().Name} 0x{e.HResult:X8} {e.Message}");
                    Controls.Remove(view);
                    view.Dispose();
                    if (attempt == 5)
                    {
                        using (Block()) Controls.Add(new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Text = "The page did not open. The reason is in two-screens.log." });
                        return;
                    }
                }
                // The browser of an earlier run can still be ending (0x800700AA).
                await Task.Delay(1000);
            }
        }

        private void OpenPage(CoreWebView2 core)
        {
            CoreWebView2Settings settings = core.Settings;
            // The browser's own zoom would change the page's ratio, which is what is being watched.
            settings.IsZoomControlEnabled = false;
            settings.IsPinchZoomEnabled = false;
            settings.AreBrowserAcceleratorKeysEnabled = false;
            settings.AreDevToolsEnabled = false;
            settings.IsStatusBarEnabled = false;
            core.SetVirtualHostNameToFolderMapping("two-screens.invalid", Path.Combine(Program.Folder, "page"), CoreWebView2HostResourceAccessKind.Deny);
            core.WebMessageReceived += Received;
            core.ProcessFailed += Failed;
            Log.Write("browser", $"process {core.BrowserProcessId} started");
            core.Navigate("https://two-screens.invalid/index.html");
        }

        /// <summary>
        /// Starts a new browser process in this same program after the old one ended. After a change of scale this is where a
        /// System aware window stays blank (WebView2Feedback #2611).
        /// </summary>
        private async void StartAgain()
        {
            if (_view.IsDisposed) return;
            _ready = false;
            Controls.Remove(_view);
            _view.Dispose();
            await Task.WhenAny(_browserEnded.Task, Task.Delay(10000));
            StartPage();
        }

        private void Failed(object sender, CoreWebView2ProcessFailedEventArgs e)
        {
            Log.Write("failed", $"{e.ProcessFailedKind}: {e.Reason}, exit code 0x{e.ExitCode:X8}");
            // Later, not inside WebView2's own event.
            if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited) BeginInvoke((Action)StartAgain);
            else if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited) BeginInvoke((Action)(() => { _ready = false; _view.CoreWebView2.Reload(); }));
        }

        private void Received(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            var m = Json.Deserialize<Dictionary<string, object>>(e.WebMessageAsJson);
            switch ((string)m["t"])
            {
                case "ready":
                    _ready = true;
                    Text = Title;
                    Log.Write("page", $"loaded, {m["w"]}x{m["h"]} at ratio {m["ratio"]}");
                    Send(new { t = "cells", cells = _cells });
                    TellPage();
                    Watch();
                    break;
                case "ratio": Log.Write("ratio", $"page {m["from"]} -> {m["to"]}"); Watch(); break;
                case "visible": Log.Write("page", (string)m["value"]); break;
                case "click": Clicked((string)m["what"], Convert.ToDouble(m["x"]), Convert.ToDouble(m["y"]), Convert.ToDouble(m["ratio"])); break;
                case "cell": _cells[(string)m["id"]] = m["text"]; break;
                case "typed": Log.Write("typed", $"{m["id"]} = \"{m["text"]}\""); break;
                case "list": Log.Write("list", $"chose {m["value"]}"); break;
                case "again":
                    // As "End task" in Task Manager would: Failed then starts a new browser process in this same program.
                    Log.Write("again", "the button was pressed, so the browser process is ended");
                    Process.GetProcessById((int)_view.CoreWebView2.BrowserProcessId).Kill();
                    break;
                case "old": Process.Start(Application.ExecutablePath, "--old"); break;
            }
        }

        private void Send(object message)
        {
            if (_ready) _view.CoreWebView2.PostWebMessageAsJson(Json.Serialize(message));
        }

        private void TellPage() => Send(new { t = "window", old = _old, screen = Native.ScreenDpi(Handle) * 100 / 96, dpi = Native.GetDpiForWindow(Handle) });

        /// <summary>Where the page says the click was, against where Windows says the pointer is, both read as this window reads them.</summary>
        private void Clicked(string what, double x, double y, double ratio)
        {
            using (new DpiBlock(Native.GetWindowDpiAwarenessContext(Handle)))
            {
                Native.GetCursorPos(out Point p);
                Native.ScreenToClient(_view.Handle, ref p);
                double dx = x * ratio - p.X, dy = y * ratio - p.Y;
                Log.Write("click", $"{what}; the page says pixel {x * ratio:0},{y * ratio:0}, the pointer is at {p.X},{p.Y}: {Math.Sqrt(dx * dx + dy * dy):0} apart");
            }
        }

        // ---- What changed

        /// <summary>After every move, resize, minimize and restore. Scale and state are written at once, moves and sizes when they stop.</summary>
        private void Watch()
        {
            FormWindowState state = WindowState;
            int screen = Native.ScreenDpi(Handle), dpi = Native.GetDpiForWindow(Handle);
            if (state != _state) Log.Write(state == FormWindowState.Normal ? "restored" : state.ToString().ToLowerInvariant(), Where());
            if (screen != _screen || dpi != _dpi)
            {
                Log.Write("scale", $"the screen under the window: {_screen * 100 / 96} % -> {screen * 100 / 96} %; window DPI {dpi}");
                _screen = screen;
                _dpi = dpi;
                TellPage();
            }
            if (state != FormWindowState.Minimized)
            {
                if (Location != _bounds.Location) _moves++;
                if (Size != _bounds.Size) _sizes++;
                _bounds = Bounds;
            }
            _state = state;
            _checks = 0;
            _settle.Stop();
            _settle.Start();
        }

        /// <summary>Nothing changed for a moment.</summary>
        private async void Settled(object sender, EventArgs e)
        {
            _settle.Stop();
            string screens = Native.Screens();
            if (screens != _screens) Log.Write("screens", screens);
            _screens = screens;
            if (_dragging) return;
            if (_moves + _sizes > 0) Log.Write("now", $"{Where()}; {_moves} moves and {_sizes} resizes since the last such line");
            _moves = _sizes = 0;
            if (_ready && WindowState != FormWindowState.Minimized) await Check(_view);
        }

        /// <summary>Compares the page's numbers with the window's, and says so in the log and on the page. A difference is looked at again, three times.</summary>
        private async Task Check(WebView2 view)
        {
            Dictionary<string, object> page;
            try
            {
                page = Json.Deserialize<Dictionary<string, object>>(await view.CoreWebView2.ExecuteScriptAsync("({ w: innerWidth, h: innerHeight, ratio: devicePixelRatio })"));
            }
            catch (Exception e)
            {
                if (!_closed && view == _view && _ready) Log.Write("check", $"WRONG, the page did not answer: {e.Message}");
                return;
            }
            if (_closed || view != _view || page == null) return;
            double w = Convert.ToDouble(page["w"]), h = Convert.ToDouble(page["h"]), ratio = Convert.ToDouble(page["ratio"]);
            int screen = Native.ScreenDpi(Handle), dpi = Native.GetDpiForWindow(Handle);
            // The ratio is the screen's scale times Windows' text size (WebView2's documentation of RasterizationScale).
            string wrong = dpi != screen ? "Windows stretches this window"
                : Math.Abs(ratio - dpi / 96.0 * TextSize() / 100) > 0.01 ? "the page's ratio is not the window's"
                : Math.Abs(w * ratio - ClientSize.Width) > ratio + 1 || Math.Abs(h * ratio - ClientSize.Height) > ratio + 1 ? "the page's size is not the window's"
                : null;
            Log.Write("check", $"{(wrong == null ? "OK" : "WRONG, " + wrong)}: page {w}x{h} at ratio {ratio:0.###}; window inside {ClientSize.Width}x{ClientSize.Height}, DPI {dpi}, screen DPI {screen}");
            Send(new { t = "check", ok = wrong == null, say = wrong ?? "Numbers agree" });
            if (wrong != null && ++_checks <= 3) _settle.Start();
        }

        private string Where() => $"{WindowState.ToString().ToLowerInvariant()}, {Width}x{Height} at {Left},{Top}, inside {ClientSize.Width}x{ClientSize.Height}, "
            + $"window DPI {Native.GetDpiForWindow(Handle)}, screen {Native.ScreenDpi(Handle) * 100 / 96} %";

        private static int TextSize() => Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Accessibility", "TextScaleFactor", 100) as int? ?? 100;

        // ---- The window

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            _dpi = Native.GetDpiForWindow(Handle);
            _screen = Native.ScreenDpi(Handle);
            _screens = Native.Screens();
            Log.Write("start", $"process {Process.GetCurrentProcess().Id}, {(Environment.Is64BitProcess ? 64 : 32)}-bit; "
                + $"window {Native.Awareness(Native.GetWindowDpiAwarenessContext(Handle))}, system DPI {Native.GetDpiForSystem()}, text size {TextSize()} %; "
                + $"WebView2 Runtime {CoreWebView2Environment.GetAvailableBrowserVersionString()}, Windows {Environment.OSVersion.Version}");
            Log.Write("screens", _screens);
        }

        protected override void WndProc(ref Message m)
        {
            switch (m.Msg)
            {
                case WM_DPICHANGED when !_old:
                    OnDpiChangedMessage(ref m);
                    return;
                case WM_GETMINMAXINFO when !_old:
                    base.WndProc(ref m);
                    // ptMinTrackSize is at byte 24. It is the whole window's, so the frame comes on top of the inside's minimum.
                    if (WindowState == FormWindowState.Normal && ClientSize.Width > 0) _frame = Size - ClientSize;
                    Marshal.WriteInt32(m.LParam, 24, _minimum.Width + _frame.Width);
                    Marshal.WriteInt32(m.LParam, 28, _minimum.Height + _frame.Height);
                    return;
                case WM_WINDOWPOSCHANGED when !_old:
                    // Coming back from minimized or maximized, WinForms sets the size again from the inside's size and the frame
                    // of the MAIN screen's scale, so on another scale the window grew by 2x8 pixels each time. Windows has already
                    // set the right size, so a size that WinForms asks for in here is refused.
                    _placed = true;
                    try { base.WndProc(ref m); }
                    finally { _placed = false; }
                    Watch();
                    return;
                case WM_WINDOWPOSCHANGING when _placed:
                    // flags is at byte 24 in 32 bits and 32 in 64 bits.
                    int at = 2 * IntPtr.Size + 16;
                    Marshal.WriteInt32(m.LParam, at, Marshal.ReadInt32(m.LParam, at) | Native.SWP_NOSIZE | Native.SWP_NOMOVE);
                    break;
            }
            base.WndProc(ref m);
            switch (m.Msg)
            {
                case WM_WINDOWPOSCHANGED: Watch(); break;
                case WM_DISPLAYCHANGE: Log.Write("display", "Windows says that a screen changed"); Watch(); break;
                case WM_ENTERSIZEMOVE: _dragging = true; Log.Write("drag", "starts, " + Where()); break;
                case WM_EXITSIZEMOVE: _dragging = false; Log.Write("drag", "ends, " + Where()); Watch(); break;
            }
        }

        /// <summary>
        /// As the product's ShellWindow: the new minimum first, then the rectangle that Windows suggests, result zero, and
        /// WinForms never sees the message. The page needs nothing here: it fills the window, and WebView2 follows the screen.
        /// </summary>
        private void OnDpiChangedMessage(ref Message m)
        {
            int dpi = (int)((long)m.WParam & 0xFFFF), from = _dpi;
            var r = Marshal.PtrToStructure<Native.Rect>(m.LParam);
            Log.Write("dpi", $"{from} -> {dpi}; the window was {Width}x{Height} at {Left},{Top}, Windows suggests {r}");
            SuspendLayout();
            try
            {
                SetMinimum(dpi);
                Native.SetWindowPos(Handle, IntPtr.Zero, r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top, Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
            }
            finally
            {
                ResumeLayout(true);
            }
            m.Result = IntPtr.Zero;
            Log.Write("dpi", "done: " + Where());
            TellPage();
            Watch();
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            _view?.Focus();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (!e.Cancel) SavePlace();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _closed = true;
            _settle.Stop();
            Log.Write("closed", $"{e.CloseReason}, {Where()}");
            _view.Dispose();
            base.OnFormClosed(e);
        }
    }
}
