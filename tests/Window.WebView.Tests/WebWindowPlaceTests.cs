using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.window.webview;
using mbiXaddin.PlatformBridge;
using Xunit;
using Xunit.Abstractions;

namespace Window.WebView.Tests
{
    public class WebWindowPlaceTests
    {
        private const int WM_GETMINMAXINFO = 0x0024, WM_DPICHANGED = 0x02E0;
        private static readonly string Layout = MonitorLayout.KeyOf(new[] { FakeWindows.First, FakeWindows.Second });
        private readonly ITestOutputHelper _output;

        public WebWindowPlaceTests(ITestOutputHelper output) => _output = output;

        // ptMinTrackSize, as the window answers WM_GETMINMAXINFO.
        private static Size SmallestTrack(WebWindow window) => SmallestTrack(window.Handle);

        private static Size SmallestTrack(IntPtr window)
        {
            var info = new int[10];
            SendMessage(window, WM_GETMINMAXINFO, IntPtr.Zero, info);
            return new Size(info[6], info[7]);
        }

        public static IEnumerable<object[]> TrackSizes()
        {
            foreach (int dpi in new[] { 96, 120, 144, 192 })
            {
                yield return new object[] { dpi, FormWindowState.Normal, false, true };
                yield return new object[] { dpi, FormWindowState.Normal, false, false };
                foreach (var state in new[] { FormWindowState.Maximized, FormWindowState.Minimized })
                {
                    yield return new object[] { dpi, state, false, false };
                    yield return new object[] { dpi, state, true, false };
                }
            }
        }

        // The page owns the top, but Windows still owns the sides and bottom. Measure them on the
        // normal handle: a simulated DPI message scales the page, not this desktop's native borders.
        [Theory]
        [MemberData(nameof(TrackSizes))]
        public void With_its_own_title_bar_the_smallest_track_keeps_the_normal_frame(
            int dpi, FormWindowState state, bool restore, bool changingDpi)
        {
            var windows = new FakeWindows { Dpi = dpi == 96 ? 144 : 96 };
            using (var window = WebWindow.Create(windows, windows, new RecordingLog(), "Title", IntPtr.Zero, null, true))
            {
                window.Open();
                window.DrawTitleBar(NativeWindowFrameApi.Instance, Color.Red);
                var outside = new int[4];
                var client = new int[4];
                Assert.True(GetWindowRect(window.Handle, outside));
                Assert.True(GetClientRect(window.Handle, client));
                var normal = new Size(outside[2] - outside[0], outside[3] - outside[1]);
                var inside = new Size(client[2], client[3]);
                Size frame = normal - inside;
                var minimum = new Size(600 * dpi / 96, 400 * dpi / 96);

                Size moving = Size.Empty;
                if (changingDpi) windows.BoundsAsked = () => moving = SmallestTrack(window);
                SendMessage(window.Handle, WM_DPICHANGED, new IntPtr((dpi << 16) | dpi), new[] { 2000, 60, 3400, 960 });

                if (state != FormWindowState.Normal) window.WindowState = state;
                if (restore)
                {
                    Assert.Equal(state, window.WindowState);
                    window.WindowState = FormWindowState.Normal;
                }
                Size track = changingDpi ? moving : SmallestTrack(window);
                string step = changingDpi ? "Changing DPI" : restore ? $"Restored from {state}" : state.ToString();
                string sizes = $"{step}, state={window.WindowState}, DPI={window.Dpi}, normal={normal}, " +
                    $"normal client={inside}, frame={frame}, outside={window.Size}, client={window.ClientSize}, " +
                    $"minimum={window.MinimumPixels}, expected inside={minimum}, expected track={minimum + frame}, track={track}";
                _output.WriteLine(sizes);
                Assert.True(window.WindowState == (restore ? FormWindowState.Normal : state) && window.Dpi == dpi &&
                    window.MinimumPixels == minimum && track == minimum + frame, sizes);
            }
        }

        // Windows' frame round a window of its own on this computer: a place is the outside.
        private static Size Frame()
        {
            using (WebWindow window = WebWindowTests.Create(new FakeWindows())) return window.Size - window.ClientSize;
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
            Assert.Equal(new[] { new Rectangle(new Point(50, 60), new Size(600, 400) + Frame()) }, windows.Placed);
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

        // The screen's scale times Windows' text size (#2336): WebView2 draws the page at both, so the smallest inside, 600 × 400
        // on the page, takes as many pixels.
        [Theory]
        [InlineData(96, 100, 96, 600, 400)]
        [InlineData(144, 100, 144, 900, 600)]
        [InlineData(96, 200, 192, 1200, 800)]
        public void Its_smallest_inside_is_600_by_400_at_the_scale_its_page_is_drawn_at(int dpi, int text, int pageDpi, int width, int height)
        {
            using (WebWindow window = WebWindowTests.Create(new FakeWindows { Dpi = dpi, Text = text }))
            {
                window.Open();
                Size frame = window.Size - window.ClientSize;
                Assert.True(frame.Width > 0 && frame.Height > 0, frame.ToString());
                Assert.Equal(pageDpi, window.PageDpi);
                Assert.Equal(dpi, window.Dpi);
                Assert.Equal(new Size(width, height), window.MinimumPixels);
                Assert.Equal(new Size(width, height) + frame, SmallestTrack(window));

                window.WindowState = FormWindowState.Minimized; // the inside is then empty, and is no frame
                Assert.Equal(new Size(width, height) + frame, SmallestTrack(window));
            }
        }

        // 96 at 105 % is 100.8. The smallest inside is a whole 600 × 400 on the page: 631 pixels would be 599.
        [Fact]
        public void An_uneven_scale_is_rounded_and_the_page_has_a_whole_600_at_the_smallest()
        {
            using (WebWindow window = WebWindowTests.Create(new FakeWindows { Text = 105 }))
            {
                Assert.Equal(101, window.PageDpi);
                Assert.Equal(new Size(632, 421), window.MinimumPixels);
            }

            for (int text = 100; text <= 225; text++)
                using (WebWindow window = WebWindowTests.Create(new FakeWindows { Dpi = 120, Text = text }))
                    Assert.Equal(new Size(600, 400), new Size(DpiScale.ToLogical(window.MinimumPixels.Width, window.PageDpi), DpiScale.ToLogical(window.MinimumPixels.Height, window.PageDpi)));
        }

        [Fact]
        public void The_page_s_scale_rounds_the_screen_s_times_the_text_size()
        {
            using (WebWindow window = WebWindowTests.Create(new FakeWindows { Dpi = 120, Text = 225 }))
            {
                Assert.Equal(270, window.PageDpi);
                Assert.Equal(new Size(1688, 1125), window.MinimumPixels);
            }
        }

        // At Windows' text of 225 % the smallest inside is 1350 × 900, taller than a screen of 768 has: the status line would stay
        // out of reach. So Windows is given no more than the screen holds, the frame counted.
        [Fact]
        public void Windows_is_never_given_a_smallest_size_the_screen_does_not_hold()
        {
            using (WebWindow window = WebWindowTests.Create(new FakeWindows { Text = 225, Screen = FakeWindows.Small }))
            {
                window.Open();
                Size frame = window.Size - window.ClientSize;
                Assert.Equal(new Size(1350, 900), window.MinimumPixels);
                Assert.Equal(new Size(1350 + frame.Width, 728), SmallestTrack(window));
            }
        }

        [Fact]
        public void The_smallest_width_too_is_held_to_the_screen()
        {
            var narrow = new MonitorInfo(new Rectangle(0, 0, 1080, 1920), new Rectangle(0, 0, 1080, 1880), 96, true);
            using (WebWindow window = WebWindowTests.Create(new FakeWindows { Text = 225, Screen = narrow }))
                Assert.Equal(1080, SmallestTrack(window).Width);
        }

        // Windows can ask while it still has the window on the screen it leaves: the one it comes to counts.
        [Fact]
        public void On_its_way_to_a_smaller_screen_the_smaller_one_counts()
        {
            var windows = new FakeWindows { Text = 225, Screen = FakeWindows.Small, Here = FakeWindows.Second };
            using (WebWindow window = WebWindowTests.Create(windows))
            {
                Assert.True(SmallestTrack(window).Height > 728);
                Size asked = Size.Empty;
                windows.BoundsAsked = () => asked = SmallestTrack(window);
                SendMessage(window.Handle, WM_DPICHANGED, new IntPtr((96 << 16) | 96), new[] { 20, 10, 1320, 710 });
                Assert.Equal(728, asked.Height);
                Assert.True(SmallestTrack(window).Height > 728);
            }
        }

        // At a text of 100 % a place that is large enough comes back as it was saved, whichever screen its middle lies on; and one
        // screen's work area holds what PlacementRules alone would have raised past it.
        [Fact]
        public void A_place_across_two_screens_stays_and_belongs_to_the_one_that_holds_most_of_it()
        {
            var left = new MonitorInfo(new Rectangle(-2560, 800, 2560, 1440), new Rectangle(-2560, 800, 2560, 1400), 144, false);
            var main = new MonitorInfo(new Rectangle(0, 0, 1920, 1080), new Rectangle(0, 0, 1920, 1040), 96, true);
            var kept = new Rectangle(-330, 560, 640, 500);
            Rectangle Opened(int text)
            {
                var windows = new FakeWindows { Screen = main, Other = left, Text = text };
                using (WebWindowTests.Create(windows, new WindowPlacementRecord(MonitorLayout.KeyOf(new[] { main, left }), kept, false, 96))) { }
                return Assert.Single(windows.Placed);
            }

            Assert.Equal(kept, Opened(100));
            // Raised by the main screen's 96, and brought inside it.
            Size raised = new Size(1200, 800) + Frame();
            Assert.Equal(new Rectangle(new Point(0, 1040 - raised.Height), raised), Opened(200));
        }

        [Fact]
        public void A_saved_place_is_not_raised_past_the_screen_at_a_text_of_100_either()
        {
            var small = new MonitorInfo(new Rectangle(0, 0, 1366, 768), new Rectangle(0, 0, 1366, 728), 192, true);
            var windows = new FakeWindows { Dpi = 192, Screen = small };
            using (WebWindowTests.Create(windows, new WindowPlacementRecord(MonitorLayout.KeyOf(new[] { small, FakeWindows.Second }), new Rectangle(0, 0, 1240, 728), false, 192))) { }
            Assert.Equal(new Rectangle(0, 0, 1240, 728), Assert.Single(windows.Placed));
        }

        // A taskbar at the left and the top: a place counts from the corner of the main work area, and the width is held too.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void With_a_taskbar_at_the_left_and_the_top_it_opens_inside_the_rest(bool remembered)
        {
            var screen = new MonitorInfo(new Rectangle(0, 0, 1366, 768), new Rectangle(62, 40, 1304, 728), 96, true);
            var windows = new FakeWindows { Text = 225, Screen = screen };
            WindowPlacementRecord saved = remembered ? new WindowPlacementRecord(MonitorLayout.KeyOf(new[] { screen, FakeWindows.Second }), new Rectangle(5, 5, 600, 400), false, 96) : null;
            using (WebWindowTests.Create(windows, saved)) { }
            Assert.Equal(new Rectangle(0, 0, 1304, 728), Assert.Single(windows.Placed));
        }

        // 220 of it on the first screen of the list and 380 on the second.
        [Fact]
        public void The_screen_that_holds_the_most_need_not_be_the_first()
        {
            var first = new MonitorInfo(new Rectangle(0, 0, 1920, 1080), new Rectangle(0, 0, 1920, 1040), 96, true);
            var windows = new FakeWindows { Text = 200, Screen = first };
            using (WebWindowTests.Create(windows, new WindowPlacementRecord(MonitorLayout.KeyOf(new[] { first, FakeWindows.Second }), new Rectangle(1700, 100, 600, 400), false, 96))) { }
            Assert.Equal(new Rectangle(new Point(1920, 100), new Size(1200, 800) + Frame()), Assert.Single(windows.Placed));
        }

        // Windows still has the hidden window on the first screen while it is sent to the second, which is smaller.
        [Fact]
        public void As_it_opens_on_a_smaller_screen_that_one_counts()
        {
            var second = new MonitorInfo(new Rectangle(1920, 0, 1366, 640), new Rectangle(1920, 0, 1366, 600), 96, false);
            Size asked = Size.Empty;
            var windows = new FakeWindows { Text = 200, Other = second };
            windows.PlacedNow = hwnd => asked = SmallestTrack(hwnd);
            using (WebWindow window = WebWindowTests.Create(windows, new WindowPlacementRecord(MonitorLayout.KeyOf(new[] { FakeWindows.First, second }), new Rectangle(2000, 0, 600, 400), false, 96)))
            {
                Assert.Equal(600, asked.Height);
                Assert.True(SmallestTrack(window).Height > 800);
            }
        }

        // Windows gives a window its smallest size at the next restore: a window that a bigger text has outgrown stays as it is.
        [Fact]
        public void A_text_that_grows_under_the_window_does_not_make_it_grow_at_the_next_restore()
        {
            var windows = new FakeWindows { Normal = new Rectangle(1000, 450, 700, 560) };
            using (WebWindow window = WebWindowTests.Create(windows))
            {
                Size before = SmallestTrack(window);
                Assert.True(before.Width < 700 && before.Height < 560);
                windows.Text = 200;
                Activate(window);
                Assert.Equal(new Size(1200, 800), window.MinimumPixels);
                Assert.Equal(new Size(700, 560), SmallestTrack(window));

                // Another screen's DPI brings bounds of its own, and the smallest size counts again.
                SendMessage(window.Handle, WM_DPICHANGED, new IntPtr((96 << 16) | 96), new[] { 100, 50, 1500, 950 });
                Assert.True(SmallestTrack(window).Width >= 1200);
            }
        }

        // The real calls, with a bigger text said by a fake: a small place low on the screen opens whole, also the second time.
        [Theory]
        [InlineData(100)]
        [InlineData(150)]
        [InlineData(225)]
        public void On_this_computer_a_raised_place_ends_inside_the_work_area(int text)
        {
            var api = NativeShellWindowApi.Instance;
            var dpi = new BiggerText { Text = text };
            using (DpiContext.Enter(DpiAwareness.PerMonitorV2, dpi))
            {
                IReadOnlyList<MonitorInfo> screens = api.Monitors();
                Point origin = api.PrimaryWorkAreaOrigin();
                MonitorInfo screen = screens.First(s => s.IsPrimary);
                int width = DpiScale.ToPixels(620, screen.Dpi), height = DpiScale.ToPixels(440, screen.Dpi);
                var saved = new WindowPlacementRecord(MonitorLayout.KeyOf(screens), new Rectangle(screen.WorkArea.Right - origin.X - width, screen.WorkArea.Bottom - origin.Y - height, width, height), false, screen.Dpi);
                for (int time = 0; time < 2; time++)
                {
                    using (WebWindow window = WebWindow.Create(api, dpi, new RecordingLog(), "Title", IntPtr.Zero, saved))
                    {
                        window.Open();
                        Assert.True(screen.WorkArea.Contains(window.Bounds), window.Bounds + " in " + screen.WorkArea);
                        WindowPlacementRecord kept = window.CapturePlacement();
                        if (time == 1) Assert.Equal(saved.Normal, kept.Normal);
                        saved = kept;
                    }
                }
            }
        }

        private sealed class BiggerText : IDpiApi
        {
            public int Text;
            public IntPtr ContextOf(DpiAwareness awareness) => NativeDpiApi.Instance.ContextOf(awareness);
            public IntPtr SetThreadContext(IntPtr context) => NativeDpiApi.Instance.SetThreadContext(context);
            public int TextSize() => Text;
        }

        [Fact]
        public void A_saved_place_is_raised_to_the_smallest_inside_and_keeps_its_corner()
        {
            var windows = new FakeWindows { Text = 200 };
            using (WebWindowTests.Create(windows, new WindowPlacementRecord(Layout, new Rectangle(100, 100, 600, 400), false, 96))) { }
            Assert.Equal(new[] { new Rectangle(new Point(100, 100), new Size(1200, 800) + Frame()) }, windows.Placed);
        }

        // Raised no further than the screen holds, and brought inside its work area. The first opening is in the middle of the
        // screen; a remembered place keeps its corner where it can.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Where_it_opens_is_raised_to_the_smallest_inside_no_further_than_the_screen_holds(bool remembered)
        {
            var windows = new FakeWindows { Text = 225, Screen = FakeWindows.Small };
            string layout = MonitorLayout.KeyOf(new[] { FakeWindows.Small, FakeWindows.Second });
            WindowPlacementRecord saved = remembered ? new WindowPlacementRecord(layout, new Rectangle(100, 100, 600, 400), false, 96) : null;
            using (WebWindowTests.Create(windows, saved)) { }

            Rectangle placed = Assert.Single(windows.Placed);
            int width = Math.Min(1350 + Frame().Width, 1366);
            Assert.Equal(new Rectangle(remembered ? 1366 - width : (1366 - width) / 2, 0, width, 728), placed);
            Assert.True(FakeWindows.Small.WorkArea.Contains(placed), placed.ToString());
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
                var told = new System.Collections.Generic.List<string>();
                window.DpiTaken += () => told.Add(window.Dpi + ", " + windows.Bounds.Count);
                IntPtr result = SendMessage(window.Handle, WM_DPICHANGED, new IntPtr((96 << 16) | 144), new[] { 100, 50, 1300, 950 });

                Assert.Equal(IntPtr.Zero, result);
                Assert.Equal(new[] { Rectangle.FromLTRB(100, 50, 1300, 950) }, windows.Bounds);
                Assert.Equal(new Size(900, 600), smallest);
                // Once both are taken.
                Assert.Equal(new[] { "144, 1" }, told);
            }
        }

        [Fact]
        public void A_new_DPI_reads_Windows_text_size_again()
        {
            var windows = new FakeWindows { Text = 150 };
            using (WebWindow window = WebWindowTests.Create(windows))
            {
                Size smallest = Size.Empty;
                windows.BoundsAsked = () => smallest = window.MinimumPixels;
                Assert.Equal(144, window.PageDpi);

                // The user changed it before the window came to the other screen.
                windows.Text = 200;
                SendMessage(window.Handle, WM_DPICHANGED, new IntPtr((96 << 16) | 144), new[] { 100, 50, 1300, 950 });

                Assert.Equal(288, window.PageDpi);
                Assert.Equal(new Size(1800, 1200), smallest);
            }
        }

        // The user leaves the window to change Windows' text size in Settings, so it is read again each time the window is the
        // active one. Another one raises what a new DPI raises; the same one nothing. The window is not resized by itself.
        [Fact]
        public void Windows_text_size_is_read_again_as_the_window_becomes_the_active_one()
        {
            var windows = new FakeWindows { Text = 200 };
            using (WebWindow window = WebWindowTests.Create(windows))
            {
                int taken = 0;
                window.DpiTaken += () => taken++;
                Rectangle bounds = window.Bounds;
                Assert.Equal(new Size(1200, 800), window.MinimumPixels);

                windows.Text = 100;
                Activate(window);
                Assert.Equal(96, window.PageDpi);
                Assert.Equal(new Size(600, 400), window.MinimumPixels);
                Assert.Equal(1, taken);
                Assert.Equal(bounds, window.Bounds);

                Activate(window);
                Assert.Equal(1, taken);

                windows.Text = 225;
                Activate(window);
                Assert.Equal(216, window.PageDpi);
                Assert.Equal(2, taken);
            }
        }

        // The kept place is measured by the screen's DPI alone, whatever the text size.
        [Fact]
        public void Its_place_is_kept_by_the_screens_DPI_at_any_text_size()
        {
            using (WebWindow window = WebWindowTests.Create(new FakeWindows { Text = 200 }))
                Assert.Equal(96, window.CapturePlacement().Dpi);
        }

        // As when the user comes back to the window from Settings. Not the message: WinForms tells it to the form that is
        // active on the desktop, which another test's window is while this class runs beside the others.
        private static void Activate(WebWindow window) =>
            typeof(Form).GetMethod("OnActivated", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(window, new object[] { EventArgs.Empty });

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
            // The scale the page is drawn at on a screen: the screen's times Windows' text size, whatever it is on this computer (#2336).
            int text = NativeDpiApi.Instance.TextSize();
            int Scale(int dpi) => (int)Math.Round(dpi * text / 100.0, MidpointRounding.AwayFromZero);
            IReadOnlyList<MonitorInfo> screens;
            Point origin;
            using (DpiContext.Enter(DpiAwareness.PerMonitorV2, NativeDpiApi.Instance))
            {
                screens = api.Monitors();
                origin = api.PrimaryWorkAreaOrigin();
            }

            foreach (MonitorInfo screen in screens)
            {
                // 800 × 500 on the page, which the smallest window leaves whole at any text size.
                var asked = new Rectangle(screen.WorkArea.X + 60, screen.WorkArea.Y + 40, DpiScale.ToPixels(800, Scale(screen.Dpi)),
                                          DpiScale.ToPixels(500, Scale(screen.Dpi)));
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
                        int width = asked.Width * next.Dpi / screen.Dpi, height = asked.Height * next.Dpi / screen.Dpi;
                        Assert.InRange(window.Width, width - 2, width + 2);
                        Assert.InRange(window.Height, height - 2, height + 2);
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
        [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr window, [Out] int[] rect);
    }
}
