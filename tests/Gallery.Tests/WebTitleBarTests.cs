using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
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
        public void The_top_row_is_the_title_bar_and_its_buttons_are_where_the_page_draws_them()
        {
            string root = Path.Combine(Path.GetTempPath(), "mbi-webview-" + Guid.NewGuid().ToString("N"));
            var log = new WebLog();
            Sta.Run(() =>
            {
                try
                {
                    using (var engine = new WebEngine(root))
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

                        // The page hears of its buttons what the control over them hears.
                        Control over = window.Controls.OfType<TitleBarButtons>().Single();
                        // A press and no move: with no pointer over it, Windows would say at once that a moved one has left.
                        SendMessage(over.Handle, 0xA1, new IntPtr(20), IntPtr.Zero);
                        Until(() => Script(window, "!!document.querySelector('.caps > [data-over]:last-child')") == "true");
                        SendMessage(over.Handle, 0x2A2, IntPtr.Zero, IntPtr.Zero);
                        Until(() => Script(window, "!!document.querySelector('.caps > [data-over]')") == "false");

                        // Close, from the control.
                        SendMessage(over.Handle, 0xA1, new IntPtr(20), IntPtr.Zero);
                        SendMessage(over.Handle, 0xA2, new IntPtr(20), IntPtr.Zero);
                        Until(() => window.IsDisposed);
                    }

                    Assert.True(log.Lines.Count == 0, string.Join(Environment.NewLine, log.Lines));
                }
                finally
                {
                    WebEngine.ReleaseAbandoned();
                }
            }, TimeSpan.FromSeconds(200));
        }

        [DllImport("user32.dll")]
        private static extern IntPtr WindowFromPoint(Point point);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PostMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
    }
}
