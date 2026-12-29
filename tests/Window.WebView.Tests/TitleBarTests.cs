using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.window.webview;
using mbiXaddin.PlatformBridge;
using Xunit;

namespace Window.WebView.Tests
{
    /// <summary>The three buttons over the page's drawing of them (#2393): messages sent to the handle, as Windows does.</summary>
    [Collection(ActiveWindowTests.Name)]
    public sealed class TitleBarTests : IDisposable
    {
        private const int Test = 0x84, Move = 0xA0, Down = 0xA1, Up = 0xA2, Twice = 0xA3, RightDown = 0xA4, RightUp = 0xA5, Leave = 0x2A2;
        private const int Min = 8, Max = 9, Close = 20, Top = 12, Corner = 14;

        private readonly FakeFrame _api = new FakeFrame();
        private readonly RecordingLog _log = new RecordingLog();
        private readonly Form _window = new Form { StartPosition = FormStartPosition.Manual, FormBorderStyle = FormBorderStyle.None, Bounds = new Rectangle(100, 50, 800, 600) };
        private readonly TitleBarButtons _buttons;
        private readonly List<string> _told = new List<string>();

        public TitleBarTests()
        {
            _buttons = new TitleBarButtons(_window, _api, _log);
            _buttons.Fit(_window.ClientSize, 96);
            _window.Controls.Add(_buttons);
            Assert.NotEqual(IntPtr.Zero, _window.Handle);
            Assert.NotEqual(IntPtr.Zero, _buttons.Handle);
            _buttons.Changed += () => _told.Add(_buttons.Over + (_buttons.Held ? " held" : ""));
        }

        public void Dispose() => _window.Dispose();

        private int HitAt(int x, int y)
        {
            Point screen = _buttons.PointToScreen(new Point(x, y));
            return (int)SendMessage(_buttons.Handle, Test, IntPtr.Zero, new IntPtr((screen.Y << 16) | (screen.X & 0xFFFF)));
        }

        private void Send(params (int Message, int Hit)[] messages)
        {
            foreach ((int message, int hit) in messages) Assert.Equal(IntPtr.Zero, SendMessage(_buttons.Handle, message, new IntPtr(hit), IntPtr.Zero));
        }

        [Fact]
        public void It_stands_over_the_three_at_the_right_end_at_each_scale_and_size()
        {
            Assert.Equal(new Rectangle(662, 0, 138, 45), _buttons.Bounds);
            _buttons.Fit(new Size(1200, 900), 144);
            Assert.Equal(new Rectangle(993, 0, 207, 68), _buttons.Bounds);
            Assert.False(_buttons.TabStop);
            Assert.False(_buttons.CanSelect);
        }

        [Fact]
        public void Windows_is_told_each_button_and_the_edge_over_them()
        {
            Assert.Equal(new[] { Min, Max, Close }, new[] { 23, 69, 115 }.Select(x => HitAt(x, 22)));
            Assert.Equal(new[] { Min, Min, Max, Max, Close, Close }, new[] { 0, 45, 46, 91, 92, 137 }.Select(x => HitAt(x, 44)));
            Assert.Equal(new[] { Top, Top, Top }, new[] { 23, 69, 117 }.Select(x => HitAt(x, 7)));
            Assert.Equal(new[] { Top, Corner, Corner }, new[] { 117, 118, 137 }.Select(x => HitAt(x, 0)));
            Assert.Equal(new[] { Min, Corner }, new[] { HitAt(0, 8), HitAt(137, 7) });

            // The corner of the screen closes a maximized window.
            _api.Maximized = true;
            Assert.Equal(new[] { Min, Max, Close }, new[] { 23, 69, 137 }.Select(x => HitAt(x, 0)));
        }

        [Theory]
        [InlineData(Min, "minimize", false, 0xF020)]
        [InlineData(Max, "maximize", false, 0xF030)]
        [InlineData(Max, "maximize", true, 0xF120)]
        [InlineData(Close, "close", false, 0xF060)]
        public void A_press_is_drawn_and_its_release_sends_Windows_own_command_once(int hit, string name, bool maximized, int command)
        {
            _api.Maximized = maximized;
            Send((Move, hit), (Move, hit), (Down, hit), (Move, hit));
            Assert.Empty(_api.Commands);
            Send((Up, hit));

            Assert.Equal(new[] { name, name + " held", name }, _told);
            Assert.Equal(new[] { command }, _api.Commands);
            // The leave is asked for once, of the control's own window.
            Assert.Equal(new[] { _buttons.Handle }, _api.Leaves);
            Send((Leave, 0));
            Assert.Equal("", _told.Last());
            Send((Move, hit));
            Assert.Equal(2, _api.Leaves.Count);
            Assert.Empty(_api.Passed);
        }

        [Fact]
        public void A_press_with_no_move_before_it_asks_for_the_leave_too()
        {
            Send((Down, Close), (Move, Close));
            Assert.Equal(new[] { _buttons.Handle }, _api.Leaves);
            Send((Leave, 0));
            Assert.Equal(("", false), (_buttons.Over, _buttons.Held));
        }

        [Fact]
        public void A_button_kept_by_a_screen_reader_does_nothing_once_the_page_or_the_window_is_gone()
        {
            AccessibleObject bar = _buttons.AccessibilityObject, maximize = bar.GetChild(1);
            _api.Maximized = true;
            _buttons.Dispose();
            foreach (bool closed in new[] { false, true })
            {
                if (closed) _window.Dispose();
                maximize.DoDefaultAction();
                Assert.Equal(("Maximize", Rectangle.Empty), (maximize.Name, maximize.Bounds));
            }
            Assert.Empty(_api.Commands);
        }

        [Fact]
        public void A_double_click_is_two_presses()
        {
            Send((Move, Min), (Down, Min), (Up, Min), (Twice, Min), (Up, Min));
            Assert.Equal(new[] { 0xF020, 0xF020 }, _api.Commands);
        }

        [Fact]
        public void Off_its_button_a_press_waits_and_back_on_it_it_counts()
        {
            Send((Move, Max), (Down, Max), (Move, Close), (Move, Top), (Move, Max), (Up, Max));
            // No other button is drawn while one is pressed.
            Assert.Equal(new[] { "maximize", "maximize held", "", "maximize held", "maximize" }, _told);
            Assert.Equal(new[] { 0xF030 }, _api.Commands);
        }

        [Theory]
        [InlineData("another button")]
        [InlineData("the edge")]
        [InlineData("left")]
        [InlineData("behind")]
        [InlineData("never pressed")]
        public void A_press_that_ends_elsewhere_sends_nothing(string how)
        {
            Send((Move, Max));
            if (how != "never pressed") Send((Down, Max));
            if (how == "another button") Send((Up, Close));
            if (how == "the edge") Send((Up, Top));
            if (how == "left") Send((Leave, 0));
            if (how == "behind") _buttons.Drop();
            Send((Up, Max));
            Assert.Empty(_api.Commands);
            Assert.False(_buttons.Held);
        }

        [Fact]
        public void A_press_on_the_edge_goes_to_the_window_after_it_and_the_right_button_does_nothing()
        {
            Send((Move, Max), (Down, Corner));
            Assert.Equal("", _told.Last());
            Assert.Empty(_api.Passed);
            Application.DoEvents();
            Assert.Equal(new[] { (_window.Handle, Down, Corner) }, _api.Passed);

            Send((RightDown, Close), (RightUp, Close), (0xAB, Close), (0xAC, Close));
            Application.DoEvents();
            Assert.Single(_api.Passed);
            Assert.Empty(_api.Commands);
        }

        [Fact]
        public void A_screen_reader_finds_three_buttons_and_presses_them()
        {
            AccessibleObject bar = _buttons.AccessibilityObject;
            Assert.Equal(("Window controls", AccessibleRole.TitleBar, 3), (bar.Name, bar.Role, bar.GetChildCount()));
            AccessibleObject[] all = Enumerable.Range(0, 3).Select(bar.GetChild).ToArray();
            Assert.Equal(new[] { "Minimize", "Maximize", "Close" }, all.Select(b => b.Name));
            Assert.All(all, b => Assert.Equal(AccessibleRole.PushButton, b.Role));
            Point corner = _buttons.PointToScreen(Point.Empty);
            Assert.Equal(new[] { 0, 46, 92 }.Select(x => new Rectangle(corner.X + x, corner.Y, 46, 45)), all.Select(b => b.Bounds));
            Assert.Null(bar.GetChild(3));

            _api.Maximized = true;
            Assert.Equal("Restore", all[1].Name);
            foreach (AccessibleObject button in all) button.DoDefaultAction();
            Assert.Equal(new[] { 0xF020, 0xF120, 0xF060 }, _api.Commands);
        }

        [Fact]
        public void A_listener_that_fails_is_logged_and_the_button_still_works()
        {
            _buttons.Changed += () => throw new InvalidOperationException("no page");
            Send((Down, Close), (Up, Close));
            Assert.Equal(new[] { 0xF060 }, _api.Commands);
            Assert.All(_log.Errors, error => Assert.EndsWith(" no page", error));
            Assert.Equal(2, _log.Errors.Count);
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
    }

    /// <summary>The window that gives its title bar to the page (#2393), with Windows' own frame.</summary>
    [Collection(ActiveWindowTests.Name)]
    public sealed class DrawnTitleBarTests : IDisposable
    {
        private readonly FakeWindows _windows = new FakeWindows();
        private readonly FakeFrame _api = new FakeFrame();
        private readonly WebWindow _window;
        private int _told;

        public DrawnTitleBarTests()
        {
            _window = WebWindowTests.Create(_windows);
            _window.CaptionChanged += () => _told++;
            _window.Open();
        }

        public void Dispose() => _window.Dispose();

        private TitleBarButtons Buttons => _window.Controls.OfType<TitleBarButtons>().SingleOrDefault();

        // How far the inside is from the outside, at the left, the top, the right and the bottom.
        private int[] Edges()
        {
            Rectangle inside = _window.RectangleToScreen(_window.ClientRectangle), outside = _window.Bounds;
            return new[] { inside.Left - outside.Left, inside.Top - outside.Top, outside.Right - inside.Right, outside.Bottom - inside.Bottom };
        }

        private int Send(int message, int wParam) => (int)SendMessage(_window.Handle, message, new IntPtr(wParam), IntPtr.Zero);

        [Fact]
        public void It_takes_the_top_alone_and_gives_it_back_with_the_content()
        {
            Rectangle outside = _window.Bounds;
            int[] windows = Edges();
            Assert.True(windows[1] > windows[3] + 10);
            Assert.Null(_window.Caption);

            _window.DrawTitleBar(_api, Color.Red);
            Assert.Equal(new[] { windows[0], 0, windows[2], windows[3] }, Edges());
            Assert.Equal(outside, _window.Bounds);
            Assert.Equal(_window.ClientSize.Width, Buttons.Right);
            Assert.NotNull(_window.Caption);
            Assert.True(_told > 0);
            // Again, the edge alone.
            TitleBarButtons first = Buttons;
            _window.DrawTitleBar(_api, Color.Blue);
            Assert.Same(first, Buttons);
            Assert.Equal(new[] { Color.Red, Color.Blue }, _api.Edges);

            using (var panel = new Panel())
            {
                _window.SetContent(panel);
                Assert.Equal(windows, Edges());
                Assert.Null(Buttons);
                Assert.Null(_window.Caption);
                Assert.True(first.IsDisposed);
                Assert.Equal(outside, _window.Bounds);

                // Over what is in the window.
                _window.DrawTitleBar(_api, Color.Red);
                Assert.Equal(0, _window.Controls.GetChildIndex(Buttons));
                _window.GiveTitleBarBack();
                _window.GiveTitleBarBack();
                Assert.Equal(windows, Edges());
                Assert.Same(panel, Assert.Single(_window.Controls.Cast<Control>()));
            }
        }

        // The real calls: Windows says that it is maximized, and how much of its frame is off the screen.
        [Fact]
        public void Maximized_nothing_of_it_is_off_the_screen_and_its_place_comes_back_each_time()
        {
            _window.DrawTitleBar(NativeWindowFrameApi.Instance, Color.Red);
            _window.Bounds = new Rectangle(100, 60, 900, 700);
            Rectangle bounds = _window.Bounds;
            Size inside = _window.ClientSize;
            for (int i = 0; i < 3; i++)
            {
                _window.WindowState = FormWindowState.Maximized;
                Assert.Equal(NativeWindowFrameApi.Instance.ResizeFrameHeight(_window.Handle), Edges()[1]);
                Assert.True(_window.Caption.Value.Maximized);
                Assert.Equal(_window.ClientSize.Width, Buttons.Right);

                _window.WindowState = FormWindowState.Normal;
                Assert.Equal((bounds, inside), (_window.Bounds, _window.ClientSize));
                Assert.False(_window.Caption.Value.Maximized);
                _window.WindowState = FormWindowState.Minimized;
                _window.WindowState = FormWindowState.Normal;
                Assert.Equal((bounds, inside), (_window.Bounds, _window.ClientSize));
            }
        }

        [Theory]
        [InlineData(96, 100, 600, 400, 138)]
        [InlineData(144, 100, 900, 600, 207)]
        [InlineData(96, 200, 1200, 800, 276)]
        public void The_smallest_inside_and_the_buttons_follow_the_scale(int dpi, int text, int width, int height, int buttons)
        {
            _windows.Text = text;
            _window.DrawTitleBar(_api, Color.Red);
            SendMessage(_window.Handle, 0x02E0, new IntPtr((dpi << 16) | dpi), new[] { 100, 60, 1500, 1000 });
            _window.Size = new Size(10, 10);
            Assert.Equal(new Size(width, height), _window.ClientSize);
            var info = new int[10];
            SendMessage(_window.Handle, 0x0024, IntPtr.Zero, info);
            Size frame = _window.Size - _window.ClientSize;
            Assert.Equal(new Size(width, height), new Size(info[6], info[7]) - frame);
            Assert.Equal(buttons, Buttons.Width);
            Assert.Equal(_window.ClientSize.Width, Buttons.Right);
        }

        // Closed at its smallest it comes back as it was: Windows' title bar, there while the page opens, does not count.
        [Fact]
        public void The_smallest_window_is_as_high_as_it_opens_as_with_its_page()
        {
            Size least = Size.Empty;
            foreach (bool saved in new[] { false, true })
            {
                var windows = new FakeWindows();
                WindowPlacementRecord record = saved ? new WindowPlacementRecord(MonitorLayout.KeyOf(new[] { FakeWindows.First, FakeWindows.Second }), new Rectangle(new Point(100, 100), least), false, 96) : null;
                using (WebWindow window = WebWindow.Create(windows, windows, new RecordingLog(), "Title", IntPtr.Zero, record, true))
                {
                    if (saved) Assert.Equal(new[] { new Rectangle(new Point(100, 100), least) }, windows.Placed);
                    window.Open();
                    window.Size = new Size(10, 10);
                    Size opening = window.Size;
                    window.DrawTitleBar(_api, Color.Red);
                    window.Size = new Size(10, 10);
                    least = window.Size;
                    Assert.Equal(opening, least);
                    Assert.Equal(new Size(600, 400), window.ClientSize);
                }
            }
        }

        [Fact]
        public void The_window_in_front_is_told_and_one_behind_drops_the_press()
        {
            _window.DrawTitleBar(_api, Color.Red);
            // Windows paints nothing: it is told yes, and is not asked.
            Assert.Equal(1, Send(0x86, 1));
            Assert.True(_window.Caption.Value.Active);
            SendMessage(Buttons.Handle, 0xA1, new IntPtr(20), IntPtr.Zero);
            Assert.Equal(("close", true), (_window.Caption.Value.Over, _window.Caption.Value.Held));

            int before = _told;
            Assert.Equal(1, Send(0x86, 0));
            Assert.Equal(("", false, false, false), _window.Caption.Value);
            Assert.True(_told > before);
            SendMessage(Buttons.Handle, 0xA2, new IntPtr(20), IntPtr.Zero);
            Assert.Empty(_api.Commands);
        }

        // Windows tells the browser each new size and waits for it, whoever asked: a button of ours, the taskbar or a double click.
        [Fact]
        public void The_last_size_asked_for_while_the_browser_was_silent_is_taken_once_it_answers()
        {
            bool silent = true;
            _window.BrowserSilent = () => silent;
            Assert.Equal(0, Send(0x0112, 0xF030));
            Assert.Equal(0, Send(0x0112, 0xF020));
            _window.BrowserAsked();
            Assert.Equal(FormWindowState.Normal, _window.WindowState);
            silent = false;
            _window.BrowserAsked();
            Assert.Equal(FormWindowState.Minimized, _window.WindowState);
            // Windows waits for the browser as the window comes back, too.
            silent = true;
            Send(0x0112, 0xF120);
            Assert.Equal(FormWindowState.Minimized, _window.WindowState);
            silent = false;
            _window.BrowserAsked();
            Assert.Equal(FormWindowState.Normal, _window.WindowState);
            // Taken once.
            _window.BrowserAsked();
            Assert.Equal(FormWindowState.Normal, _window.WindowState);

            // It answered between two turns, and the user went on: the older size is not taken after the newer one.
            silent = true;
            Send(0x0112, 0xF020);
            silent = false;
            Send(0x0112, 0xF030);
            _window.BrowserAsked();
            Assert.Equal(FormWindowState.Maximized, _window.WindowState);
            Send(0x0112, 0xF120);

            // The X takes its place, also where the window stays after it.
            silent = true;
            _window.PutOffClosing = () => true;
            Send(0x0112, 0xF020);
            Send(0x0112, 0xF060);
            silent = false;
            _window.BrowserAsked();
            Assert.Equal(FormWindowState.Normal, _window.WindowState);
            _window.PutOffClosing = null;
        }

        [Fact]
        public void Coming_in_sight_waits_for_a_silent_browser_until_the_user_sends_the_window_away()
        {
            // Off too early, the style holds the thread that it is there to free.
            bool StaysBehind() => (GetWindowLong(_window.Handle, -20) & 0x08000000) != 0;
            bool silent = true;
            _window.BrowserSilent = () => silent;
            Assert.False(StaysBehind());
            _window.ComeInSight();
            Assert.True(_window.WaitsForBrowser);
            Assert.True(StaysBehind());
            Send(0x0112, 0xF020);
            _window.BrowserAsked();
            Assert.True(StaysBehind());
            silent = false;
            _window.BrowserAsked();
            Assert.False(StaysBehind());
            Assert.False(_window.WaitsForBrowser);
            Assert.Equal(FormWindowState.Minimized, _window.WindowState);

            silent = true;
            _window.ComeInSight();
            Assert.Equal(FormWindowState.Minimized, _window.WindowState);
            silent = false;
            _window.BrowserAsked();
            Assert.False(_window.WaitsForBrowser);
            Assert.Equal(FormWindowState.Normal, _window.WindowState);
            _window.ComeInSight();
            Assert.False(_window.WaitsForBrowser);

            // A Minimize that waits still is older.
            silent = true;
            Send(0x0112, 0xF020);
            _window.ComeInSight();
            silent = false;
            _window.BrowserAsked();
            Assert.Equal(FormWindowState.Normal, _window.WindowState);
            Assert.False(_window.WaitsForBrowser);

            silent = true;
            _window.ComeInSight();
            _window.PutOffClosing = () => true;
            Send(0x0112, 0xF060);
            Assert.False(_window.WaitsForBrowser);
            Assert.True(StaysBehind());
            // Nothing waits for the browser now, and the window may stay after all.
            silent = false;
            _window.BrowserAsked();
            Assert.False(StaysBehind());
            _window.PutOffClosing = null;
        }

        [Fact]
        public void A_press_asks_Windows_also_while_the_browser_is_silent()
        {
            _window.BrowserSilent = () => true;
            _window.DrawTitleBar(_api, Color.Red);
            foreach (int message in new[] { 0xA1, 0xA2 }) SendMessage(Buttons.Handle, message, new IntPtr(8), IntPtr.Zero);
            Assert.Equal(new[] { 0xF020 }, _api.Commands);
        }

        // Windows paints it as it was when it went, until it is told.
        [Fact]
        public void The_title_bar_given_back_is_told_whether_the_window_is_in_front()
        {
            _window.DrawTitleBar(_api, Color.Red);
            foreach (int front in new[] { 0, 1 })
            {
                Send(0x86, front);
                _api.Passed.Clear();
                _window.GiveTitleBarBack();
                Assert.Equal(new[] { (_window.Handle, 0x86, front) }, _api.Passed);
                _window.DrawTitleBar(_api, Color.Red);
            }
        }

        [Fact]
        public void The_pointer_over_a_button_and_its_press_are_told_by_the_window()
        {
            using (WebWindow window = WebWindowTests.Create(new FakeWindows()))
            {
                int told = 0;
                window.Open();
                window.DrawTitleBar(_api, Color.Red);
                window.CaptionChanged += () => told++;
                IntPtr buttons = window.Controls.OfType<TitleBarButtons>().Single().Handle;
                SendMessage(buttons, 0xA0, new IntPtr(20), IntPtr.Zero);
                Assert.Equal(1, told);
                SendMessage(buttons, 0xA1, new IntPtr(20), IntPtr.Zero);
                Assert.Equal(2, told);
            }
        }

        [Fact]
        public void The_three_answer_on_a_screen_at_the_left_and_above()
        {
            using (var window = new Form { StartPosition = FormStartPosition.Manual, FormBorderStyle = FormBorderStyle.None, Bounds = new Rectangle(-1500, -900, 800, 600) })
            using (var buttons = new TitleBarButtons(window, _api, new RecordingLog()))
            {
                buttons.Fit(window.ClientSize, 96);
                window.Controls.Add(buttons);
                Assert.NotEqual(IntPtr.Zero, window.Handle);
                Assert.Equal(new[] { 8, 9, 20 }, new[] { 23, 69, 115 }.Select(x =>
                {
                    Point screen = buttons.PointToScreen(new Point(x, 22));
                    Assert.True(screen.X < 0 && screen.Y < 0);
                    return (int)SendMessage(buttons.Handle, 0x84, IntPtr.Zero, new IntPtr((screen.Y << 16) | (screen.X & 0xFFFF)));
                }));
            }
        }

        [Fact]
        public void It_paints_nothing()
        {
            using (var window = new Form { FormBorderStyle = FormBorderStyle.None, Size = new Size(400, 300) })
            using (var buttons = new TitleBarButtons(window, _api, new RecordingLog()))
            using (var picture = new Bitmap(138, 45))
            {
                buttons.Fit(window.ClientSize, 96);
                window.Controls.Add(buttons);
                Assert.NotEqual(IntPtr.Zero, window.Handle);
                Assert.Equal(0x20, GetWindowLong(buttons.Handle, -20) & 0x20);
                using (Graphics on = Graphics.FromImage(picture))
                {
                    on.Clear(Color.Red);
                    IntPtr hdc = on.GetHdc();
                    SendMessage(buttons.Handle, 0x14, hdc, IntPtr.Zero);
                    SendMessage(buttons.Handle, 0x318, hdc, new IntPtr(4 | 8));
                    on.ReleaseHdc(hdc);
                }
                Assert.Equal(Color.Red.ToArgb(), picture.GetPixel(20, 20).ToArgb());
            }
        }

        [Fact]
        public void The_three_follow_a_new_text_size_where_the_inside_stays()
        {
            var windows = new FakeWindows();
            using (WebWindow window = WebWindowTests.Create(windows))
            {
                window.Open();
                window.DrawTitleBar(_api, Color.Red);
                Control buttons = window.Controls.OfType<TitleBarButtons>().Single();
                Assert.Equal(138, buttons.Width);
                windows.Text = 150;
                SendMessage(window.Handle, 6, IntPtr.Zero, IntPtr.Zero);
                SendMessage(window.Handle, 6, new IntPtr(1), IntPtr.Zero);
                Assert.Equal(207, buttons.Width);
            }
        }

        [Fact]
        public void The_three_follow_a_new_scale_alone()
        {
            var windows = new FakeWindows();
            using (WebWindow window = WebWindowTests.Create(windows))
            {
                window.Open();
                window.DrawTitleBar(_api, Color.Red);
                window.Bounds = new Rectangle(50, 50, 1000, 700);
                Control buttons = window.Controls.OfType<TitleBarButtons>().Single();
                SendMessage(window.Handle, 0x02E0, new IntPtr((120 << 16) | 120), new[] { 50, 50, 1050, 750 });
                Assert.Equal(new Size(1000, 700), window.Size);
                Assert.Equal(173, buttons.Width);
            }
        }

        [Fact]
        public void In_front_before_its_page_it_is_in_front_with_it()
        {
            using (WebWindow window = WebWindowTests.Create(new FakeWindows()))
            {
                window.Open();
                SendMessage(window.Handle, 0x86, new IntPtr(1), IntPtr.Zero);
                window.DrawTitleBar(_api, Color.Red);
                Assert.True(window.Caption.Value.Active);
            }
        }

        [Fact]
        public void Windows_is_not_asked_to_paint_the_title()
        {
            using (WebWindow window = WebWindowTests.Create(new FakeWindows()))
            {
                window.Open();
                window.DrawTitleBar(_api, Color.Red);
                Application.DoEvents();
                var ear = new Ear();
                ear.AssignHandle(window.Handle);
                try
                {
                    SendMessage(window.Handle, 0x86, IntPtr.Zero, IntPtr.Zero);
                    SendMessage(window.Handle, 0x86, new IntPtr(1), IntPtr.Zero);
                    Assert.Equal(new[] { 0x86, 0x86 }, ear.Heard);
                }
                finally { ear.ReleaseHandle(); }
            }
        }

        private sealed class Ear : NativeWindow
        {
            public readonly System.Collections.Generic.List<int> Heard = new System.Collections.Generic.List<int>();
            protected override void WndProc(ref Message m) { Heard.Add(m.Msg); base.WndProc(ref m); }
        }

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr window, int index);

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, int[] lParam);
    }
}
