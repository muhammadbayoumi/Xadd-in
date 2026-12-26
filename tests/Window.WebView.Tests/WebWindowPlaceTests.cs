using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.window.webview;
using mbiXaddin.PlatformBridge;
using Xunit;

namespace Window.WebView.Tests
{
    public class WebWindowPlaceTests
    {
        private const int WM_GETMINMAXINFO = 0x0024, WM_DPICHANGED = 0x02E0;
        private static readonly string Layout = MonitorLayout.KeyOf(new[] { FakeWindows.First, FakeWindows.Second });

        // ptMinTrackSize, as the window answers WM_GETMINMAXINFO.
        private static Size SmallestTrack(WebWindow window)
        {
            var info = new int[10];
            SendMessage(window.Handle, WM_GETMINMAXINFO, IntPtr.Zero, info);
            return new Size(info[6], info[7]);
        }

        [Fact]
        public void It_opens_at_the_saved_place_or_on_the_screen_of_the_window_it_came_from()
        {
            var saved = new WindowPlacementRecord(Layout, new Rectangle(2000, 60, 1200, 900), false, 96);
            var windows = new FakeWindows();
            using (WebWindow window = WebWindowTests.Create(windows, saved)) Assert.Equal(FormWindowState.Normal, window.WindowState);
            Assert.Equal(new[] { saved.Normal }, windows.Placed);

            windows = new FakeWindows();
            using (WebWindowTests.Create(windows, near: FakeWindows.Near)) { }
            Assert.Equal(new[] { PlacementRules.FirstOpen(FakeWindows.Second, new Point(0, 40), 600, 400) }, windows.Placed);

            // A saved size under the smallest one is opened at the smallest.
            windows = new FakeWindows();
            using (WebWindowTests.Create(windows, new WindowPlacementRecord(Layout, new Rectangle(50, 60, 10, 10), false, 96))) { }
            Assert.Equal(new[] { new Rectangle(50, 60, 600, 400) }, windows.Placed);
        }

        [Fact]
        public void It_is_placed_once_more_when_the_first_time_changed_its_DPI()
        {
            var windows = new FakeWindows { DpiOnceMoved = 144 };
            using (WebWindowTests.Create(windows)) { }
            Assert.Equal(2, windows.Placed.Count);
            Assert.Equal(windows.Placed[0], windows.Placed[1]);
        }

        [Fact]
        public void It_opens_maximized_when_it_was_saved_so()
        {
            using (WebWindow window = WebWindowTests.Create(new FakeWindows(), new WindowPlacementRecord(Layout, new Rectangle(0, 0, 900, 700), true, 96)))
                Assert.Equal(FormWindowState.Maximized, window.WindowState);
        }

        [Theory]
        [InlineData(96, 600, 400)]
        [InlineData(144, 900, 600)]
        public void Its_smallest_inside_is_600_by_400_at_its_DPI(int dpi, int width, int height)
        {
            using (WebWindow window = WebWindowTests.Create(new FakeWindows { Dpi = dpi }))
            {
                window.Open();
                Size frame = window.Size - window.ClientSize;
                Assert.True(frame.Width > 0 && frame.Height > 0, frame.ToString());
                Assert.Equal(new Size(width, height), window.MinimumPixels);
                Assert.Equal(new Size(width, height) + frame, SmallestTrack(window));

                window.WindowState = FormWindowState.Minimized; // the inside is then empty, and is no frame
                Assert.Equal(new Size(width, height) + frame, SmallestTrack(window));

                // The frame is read again each time, not once.
                window.WindowState = FormWindowState.Normal;
                window.FormBorderStyle = FormBorderStyle.None;
                Assert.Equal(new Size(width, height), SmallestTrack(window));
                window.WindowState = FormWindowState.Minimized;
                Assert.Equal(new Size(width, height), SmallestTrack(window));
            }
        }

        [Fact]
        public void A_new_DPI_sets_the_smallest_size_first_and_then_the_bounds_Windows_suggests()
        {
            var windows = new FakeWindows();
            using (WebWindow window = WebWindowTests.Create(windows))
            {
                Size smallest = Size.Empty;
                windows.BoundsAsked = () => smallest = window.MinimumPixels;
                // Windows sends equal words; they differ here to show that the low one is read.
                IntPtr result = SendMessage(window.Handle, WM_DPICHANGED, new IntPtr((96 << 16) | 144), new[] { 100, 50, 1300, 950 });

                Assert.Equal(IntPtr.Zero, result);
                Assert.Equal(new[] { Rectangle.FromLTRB(100, 50, 1300, 950) }, windows.Bounds);
                Assert.Equal(new Size(900, 600), smallest);
            }
        }

        [Fact]
        public void A_size_asked_for_while_Windows_tells_of_a_new_one_is_refused()
        {
            using (WebWindow window = WebWindowTests.Create(new FakeWindows()))
            {
                window.Open();
                int asked = 0;
                EventHandler ask = (s, e) =>
                {
                    asked++;
                    window.TopMost = !window.TopMost; // tells of a new place inside this one, and must not end the refusal
                    window.Size = new Size(700, 700);
                    window.Location = new Point(5, 5);
                };
                window.SizeChanged += ask;
                window.Bounds = new Rectangle(30, 40, 900, 650);
                window.SizeChanged -= ask;

                Assert.Equal(1, asked);
                var at = new int[4];
                Assert.True(GetWindowRect(window.Handle, at));
                Assert.Equal(new Rectangle(30, 40, 900, 650), Rectangle.FromLTRB(at[0], at[1], at[2], at[3]));
                window.Size = new Size(700, 700);
                Assert.Equal(new Size(700, 700), window.Size);

                // A handler that throws must not leave the window refusing every later size.
                // WinForms hands what is thrown inside a message to ThreadException; with no one there it opens a dialog, which
                // waits on the hidden desktop where nobody sees it.
                var thrown = new List<string>();
                ThreadExceptionEventHandler heard = (s, e) => thrown.Add(e.Exception.Message);
                EventHandler fail = (s, e) => throw new InvalidOperationException("Oh.");
                Application.ThreadException += heard;
                window.SizeChanged += fail;
                window.Size = new Size(720, 720);
                window.SizeChanged -= fail;
                Application.ThreadException -= heard;
                Assert.Equal(new[] { "Oh." }, thrown);
                window.Size = new Size(740, 740);
                Assert.Equal(new Size(740, 740), window.Size);
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void On_each_screen_of_this_computer_it_opens_with_its_size_and_keeps_it(bool maximized)
        {
            var api = NativeShellWindowApi.Instance;
            IReadOnlyList<MonitorInfo> screens;
            Point origin;
            using (DpiContext.Enter(DpiAwareness.PerMonitorV2, NativeDpiApi.Instance))
            {
                screens = api.Monitors();
                origin = api.PrimaryWorkAreaOrigin();
            }

            foreach (MonitorInfo screen in screens)
            {
                var asked = new Rectangle(screen.WorkArea.X + 60, screen.WorkArea.Y + 40, DpiScale.ToPixels(800, screen.Dpi), DpiScale.ToPixels(500, screen.Dpi));
                var place = new Rectangle(asked.X - origin.X, asked.Y - origin.Y, asked.Width, asked.Height); // placements count from the main screen's work area
                using (WebWindow window = WebWindow.Create(api, NativeDpiApi.Instance, new RecordingLog(), "Title", IntPtr.Zero,
                    new WindowPlacementRecord(MonitorLayout.KeyOf(screens), place, maximized, screen.Dpi)))
                {
                    window.Open();
                    Assert.Equal(screen.Dpi, window.Dpi);
                    for (int round = 0; round < 3; round++)
                    {
                        window.WindowState = FormWindowState.Normal;
                        Assert.Equal(asked, window.Bounds);
                        window.WindowState = FormWindowState.Minimized;
                        window.WindowState = FormWindowState.Normal;
                        Assert.Equal(asked, window.Bounds);
                        window.WindowState = FormWindowState.Maximized;
                    }

                    window.WindowState = FormWindowState.Normal;
                    foreach (MonitorInfo next in screens)
                    {
                        using (window.Block()) api.SetBounds(window.Handle, new Rectangle(new Point(next.WorkArea.X + 100, next.WorkArea.Y + 100), window.Size));
                        Assert.Equal(next.Dpi, window.Dpi);
                        // Windows rounds a pixel at each change of scale.
                        Assert.InRange(window.Width, DpiScale.ToPixels(800, next.Dpi) - 2, DpiScale.ToPixels(800, next.Dpi) + 2);
                        Assert.InRange(window.Height, DpiScale.ToPixels(500, next.Dpi) - 2, DpiScale.ToPixels(500, next.Dpi) + 2);
                    }
                }
            }
        }

        [Fact]
        public void Its_place_is_read_with_its_screens_and_its_DPI()
        {
            var windows = new FakeWindows { Dpi = 144, Maximized = true };
            using (WebWindow window = WebWindowTests.Create(windows))
            {
                WindowPlacementRecord place = window.CapturePlacement();
                Assert.Equal(Layout, place.LayoutKey);
                Assert.Equal(new Rectangle(10, 20, 800, 600), place.Normal);
                Assert.True(place.Maximized);
                Assert.Equal(144, place.Dpi);
                windows.Reads = false;
                Assert.Null(window.CapturePlacement());
            }
        }

        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, [In, Out] int[] lParam);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, [Out] int[] rect);
    }
}
