using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using mbi.gallery;
using mbi.window.webview;
using mbiXaddin.PlatformBridge;
using Xunit;
using static Gallery.Tests.WebRunTests;

namespace Gallery.Tests
{
    /// <summary>The page's top row as the window's title bar (#2393), in the real browser: what Windows is told at a point.</summary>
    [Collection(RealBrowserTests.Name)]
    public class WebTitleBarTests
    {
        private const int HTCLIENT = 1, HTCAPTION = 2, HTTOP = 12;

        [RealBrowserFact]
        public void Minimize_returns_while_the_browser_hangs() => WhileHung(8, FormWindowState.Minimized);

        [RealBrowserFact]
        public void Maximize_returns_while_the_browser_hangs() => WhileHung(9, FormWindowState.Maximized);

        private readonly Xunit.Abstractions.ITestOutputHelper _output;

        public WebTitleBarTests(Xunit.Abstractions.ITestOutputHelper output) => _output = output;

        private void WhileHung(int hit, FormWindowState state)
        {
            string root = Path.Combine(Path.GetTempPath(), "mbi-webview-" + Guid.NewGuid().ToString("N"));
            var log = new WebLog();
            Sta.Run(() =>
            {
                try
                {
                    using (var engine = new WebEngine(root, HoldWatch.Instance))
                    using (WebWindow window = WebProduct.Open("clay.light", engine, new ShellSettingsFile(root, log), log).Window)
                    {
                        Until(() => Core(window) != null && Script(window, "!!document.querySelector('.tables table')") == "true");
                        Control buttons = window.Controls.OfType<TitleBarButtons>().Single();
                        void Press()
                        {
                            SendMessage(buttons.Handle, 0xA1, new IntPtr(hit), IntPtr.Zero);
                            SendMessage(buttons.Handle, 0xA2, new IntPtr(hit), IntPtr.Zero);
                            Application.DoEvents();
                        }

                        using (Process browser = Process.GetProcessById((int)Core(window).BrowserProcessId))
                        using (var done = new System.Threading.ManualResetEventSlim())
                        {
                            // The engine has a fresh folder. Hold its process handle even if the id is reused.
                            IntPtr handle = browser.Handle;
                            Task rescue = null;
                            Assert.Equal(0, NtSuspendProcess(handle));
                            try
                            {
                                // Free a blocked window thread even on a regression.
                                rescue = Task.Run(() =>
                                {
                                    try { done.Wait(TimeSpan.FromSeconds(10)); }
                                    finally { Assert.Equal(0, NtResumeProcess(handle)); }
                                });
                                var clock = Stopwatch.StartNew();
                                Until(() => clock.ElapsedMilliseconds > 3100);
                                Assert.False(rescue.IsCompleted);
                                clock.Restart();
                                Press();
                                clock.Stop();
                                _output.WriteLine($"{state} press returned in {clock.ElapsedMilliseconds} ms");
                                Assert.InRange(clock.ElapsedMilliseconds, 0, 500);
                                Assert.False(rescue.IsCompleted);
                                Assert.Equal(FormWindowState.Normal, window.WindowState);
                            }
                            finally
                            {
                                done.Set();
                                if (rescue == null) Assert.Equal(0, NtResumeProcess(handle));
                                else rescue.GetAwaiter().GetResult();
                            }
                        }

                        // It answers again: the press that waited is done.
                        Until(() => window.WindowState == state);
                        Assert.Empty(log.Lines);
                    }
                }
                finally
                {
                    WebEngine.ReleaseAbandoned();
                    Until(() =>
                    {
                        try { Directory.Delete(root, true); return true; }
                        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return false; }
                    });
                }
            }, TimeSpan.FromSeconds(200));
        }

        [RealBrowserFact]
        public void The_top_row_is_the_title_bar_and_its_buttons_are_where_the_page_draws_them()
        {
            string root = Path.Combine(Path.GetTempPath(), "mbi-webview-" + Guid.NewGuid().ToString("N"));
            var log = new WebLog();
            Sta.Run(() =>
            {
                try
                {
                    using (var engine = new WebEngine(root, HoldWatch.Instance))
                    using (WebWindow window = WebProduct.Open("clay.light", engine, new ShellSettingsFile(root, log), log).Window)
                    {
                        Until(() => Core(window) != null && Script(window, "!!document.querySelector('.caps') && !!document.querySelector('.tables table')") == "true");
                        using (window.Block()) window.Bounds = new Rectangle(80, 60, 1200, 800);
                        double[] Box(string what) => Script(window, "(r => [r.left, r.top, r.right, r.bottom].map(x => x * devicePixelRatio).join())(document.querySelector('" + what + "').getBoundingClientRect())")
                            .Trim('"').Split(',').Select(x => double.Parse(x, CultureInfo.InvariantCulture)).ToArray();
                        Point Middle(string what)
                        {
                            double[] box = Box(what);
                            return new Point((int)((box[0] + box[2]) / 2), (int)((box[1] + box[3]) / 2));
                        }
                        // What stands there, and what it says.
                        (IntPtr Window, bool Ours, int Hit) At(Point inside)
                        {
                            using (window.Block())
                            {
                                Point screen = window.PointToScreen(inside);
                                IntPtr there = WindowFromPoint(screen);
                                return (there, GetWindowThreadProcessId(there, out _) == GetCurrentThreadId(),
                                        (int)SendMessage(there, 0x84, IntPtr.Zero, new IntPtr((screen.Y << 16) | (screen.X & 0xFFFF))));
                            }
                        }
                        void Agree(string when)
                        {
                            Control buttons = window.Controls.OfType<TitleBarButtons>().Single();
                            // The browser rounds its page to whole pixels of its own: at 125 % a window of 1482 has a page of 1483.
                            Until(() => Math.Abs(Box(".caps")[2] - buttons.Right) <= 2);
                            double[] box = Box(".caps");
                            double[] ours = { buttons.Left, buttons.Top, buttons.Right, buttons.Bottom };
                            Assert.True(box.Zip(ours, (a, b) => Math.Abs(a - b)).All(off => off <= 2), when + ": " + string.Join(",", box) + " and " + buttons.Bounds);
                            using (window.Block())
                            {
                                Point close = window.PointToScreen(new Point(buttons.Right - buttons.Width / 6, buttons.Height / 2));
                                Assert.Equal(buttons.Handle, WindowFromPoint(close));
                            }
                        }

                        Agree("normal");
                        Point drag = Middle(".top-drag");
                        Until(() => At(drag).Hit == HTCAPTION);
                        Assert.Equal((true, HTCAPTION), (At(drag).Ours, At(drag).Hit));
                        Assert.Equal(HTCAPTION, At(Middle(".top-title")).Hit);
                        Assert.Equal(HTTOP, At(new Point(drag.X, 0)).Hit);
                        // A button of the row is the page's.
                        (IntPtr Window, bool Ours, int Hit) button = At(Middle(".top-side button"));
                        Assert.Equal((false, HTCLIENT), (button.Ours, button.Hit));

                        // A double click on the row, as Windows sends it: maximized, and back.
                        Rectangle before = window.Bounds;
                        void Twice() => PostMessage(At(Middle(".top-drag")).Window, 0xA3, new IntPtr(HTCAPTION), IntPtr.Zero);
                        Twice();
                        Until(() => window.WindowState == FormWindowState.Maximized);
                        Until(() => Script(window, "document.querySelectorAll('.caps').length") == "1" && Script(window, "innerWidth * devicePixelRatio >= " + (window.ClientSize.Width - 2)) == "true");
                        Agree("maximized");
                        Until(() => At(Middle(".top-drag")).Hit == HTCAPTION);
                        Twice();
                        Until(() => window.WindowState == FormWindowState.Normal);
                        Assert.Equal(before, window.Bounds);

                        window.Size = new Size(10, 10);
                        Until(() => Script(window, "innerWidth * devicePixelRatio <= " + (window.ClientSize.Width + 2)) == "true");
                        Agree("smallest");

                        // The page hears of its buttons what the window hears.
                        Control over = window.Controls.OfType<TitleBarButtons>().Single();
                        // By the window in front and behind: with no pointer over a button, Windows says at once that it has left.
                        foreach (int front in new[] { 1, 0, 1 })
                        {
                            SendMessage(window.Handle, 0x86, new IntPtr(front), IntPtr.Zero);
                            Until(() => Script(window, "!!document.querySelector('.caps[data-inactive]')") == (front == 0 ? "true" : "false"));
                        }

                        // What stands over the page for a while, and the row after it.
                        double ratio = double.Parse(Script(window, "devicePixelRatio"), CultureInfo.InvariantCulture);
                        void Click(Point at)
                        {
                            foreach (string type in new[] { "mouseMoved", "mousePressed", "mouseReleased" })
                            {
                                bool moved = type == "mouseMoved";
                                Task<string> sent = Core(window).CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent", string.Format(CultureInfo.InvariantCulture,
                                    "{{\"type\":\"{0}\",\"x\":{1},\"y\":{2},\"button\":\"{3}\",\"clickCount\":{4}}}", type, at.X / ratio, at.Y / ratio, moved ? "none" : "left", moved ? 0 : 1));
                                Until(() => sent.IsCompleted);
                            }
                        }
                        void Wide(int width)
                        {
                            using (window.Block()) window.Size = new Size(width, 800);
                            Until(() => Script(window, "Math.abs(innerWidth * devicePixelRatio - " + window.ClientSize.Width + ") <= 2") == "true");
                        }

                        // A menu: a press on the row closes it.
                        Wide(1300);
                        const string menus = "document.querySelectorAll('.menu:popover-open').length";
                        Click(Middle("[aria-label=\"More for this page\"]"));
                        Until(() => Script(window, menus) == "1");
                        Click(Middle(".top-drag"));
                        Until(() => Script(window, menus) == "0" && At(Middle(".top-drag")).Hit == HTCAPTION);

                        // The sidebar over the page: the same.
                        // The overlay threshold is in CSS pixels. The Win32 window size is in device pixels.
                        Wide((int)Math.Round(680 * ratio));
                        const string sides = "document.querySelectorAll('.over-press').length";
                        Until(() => Script(window, sides) == "0");
                        Click(Middle(".top-side button"));
                        Until(() => Script(window, sides) == "1");
                        Click(Middle(".top-drag"));
                        Until(() => Script(window, sides) == "0" && At(Middle(".top-drag")).Hit == HTCAPTION);

                        // A card: the three work under it, and the row after it.
                        Wide(1300);
                        void Press(int hit)
                        {
                            SendMessage(over.Handle, 0xA1, new IntPtr(hit), IntPtr.Zero);
                            SendMessage(over.Handle, 0xA2, new IntPtr(hit), IntPtr.Zero);
                        }
                        Script(window, "document.body.append(Object.assign(document.createElement('dialog'), { id: 'card' })); document.querySelector('#card').showModal()");
                        Press(9);
                        Until(() => window.WindowState == FormWindowState.Maximized);
                        Press(9);
                        Until(() => window.WindowState == FormWindowState.Normal);
                        Script(window, "document.querySelector('#card').close()");
                        Until(() => At(Middle(".top-drag")).Hit == HTCAPTION);

                        // A browser that hangs: the control answers, and close takes the window away.
                        Assert.Empty(log.Lines);
                        using (Process browser = Process.GetProcessById((int)Core(window).BrowserProcessId))
                        {
                            Assert.Equal(0, NtSuspendProcess(browser.Handle));
                            try
                            {
                                var clock = Stopwatch.StartNew();
                                Assert.Equal(20, At(new Point(over.Right - over.Width / 6, over.Height / 2)).Hit);
                                Press(20);
                                Until(() => window.IsDisposed || window.Opacity == 0);
                                Assert.InRange(clock.ElapsedMilliseconds, 0, 1000);
                                Until(() => window.IsDisposed);
                            }
                            finally
                            {
                                // Or the window's end would wait for it, where something here failed.
                                if (!browser.HasExited) browser.Kill();
                            }
                        }
                    }

                    Assert.Contains("does not answer", Assert.Single(log.Lines));
                }
                finally
                {
                    WebEngine.ReleaseAbandoned();
                    Until(() =>
                    {
                        try { Directory.Delete(root, true); return true; }
                        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return false; }
                    });
                }
            }, TimeSpan.FromSeconds(200));
        }

        [DllImport("user32.dll")]
        private static extern IntPtr WindowFromPoint(Point point);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);

        [DllImport("ntdll.dll")]
        private static extern int NtSuspendProcess(IntPtr process);

        [DllImport("ntdll.dll")]
        private static extern int NtResumeProcess(IntPtr process);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PostMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
    }
}
