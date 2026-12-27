using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbiXaddin.PlatformBridge;
using Xunit;

namespace Platform.Tests.Hosting
{
    public class ShellWindowTests
    {
        private const int WM_GETMINMAXINFO = 0x0024;
        private const int WM_NCCALCSIZE = 0x0083;
        private const int WM_NCHITTEST = 0x0084;
        private const int WM_EXITSIZEMOVE = 0x0232;
        private const int WM_DPICHANGED = 0x02E0;
        private static readonly IntPtr OwnerHwnd = new IntPtr(0x1234);

        private sealed class TestWindow : ShellWindow
        {
            public IWin32Window ShownWith;

            public TestWindow(IShellWindowApi api, IntPtr owner) : base(api, owner, 600, 400)
            {
            }

            public IntPtr BornParent => CreateParams.Parent;

            public void Recreate() => RecreateHandle();

            public void RaiseClosing() => OnFormClosing(new FormClosingEventArgs(CloseReason.UserClosing, false));

            public void Send(ref Message m) => WndProc(ref m);

            public void RaiseClosed() => OnFormClosed(new FormClosedEventArgs(CloseReason.UserClosing));

            public void Kill() => DestroyHandle();

            public void RaiseActivated() => OnActivated(EventArgs.Empty);

            public void RaiseDeactivate() => OnDeactivate(EventArgs.Empty);

            protected override void ShowCore(IWin32Window owner) => ShownWith = owner;
        }

        private sealed class Frame : IWindowFrame
        {
            public bool Answer;
            public int CalcAsked;
            public int HitAsked;
            public readonly List<int> NonClientAsked = new List<int>();

            public bool TryNonClientMessage(ref Message m)
            {
                NonClientAsked.Add(m.Msg);
                if (Answer) m.Result = new IntPtr(5);
                return Answer;
            }

            public bool TryNcCalcSize(ref Message m)
            {
                CalcAsked++;
                if (Answer) m.Result = new IntPtr(7);
                return Answer;
            }

            public bool TryNcHitTest(ref Message m)
            {
                HitAsked++;
                if (Answer) m.Result = new IntPtr(2);
                return Answer;
            }
        }

        // A real hidden owner: every handle is created owned by it (CreateParams.Parent), so a made-up handle would fail.
        private static TestWindow Create(FakeShellWindowApi api, bool withHandle = true)
        {
            var owner = new Form { ShowInTaskbar = false };
            var w = new TestWindow(api, owner.Handle);
            w.Disposed += (s, e) => owner.Dispose();
            if (withHandle) Assert.NotEqual(IntPtr.Zero, w.Handle);
            return w;
        }

        private static IntPtr Rect(int left, int top, int right, int bottom)
        {
            IntPtr rect = Marshal.AllocHGlobal(16);
            Marshal.WriteInt32(rect, 0, left);
            Marshal.WriteInt32(rect, 4, top);
            Marshal.WriteInt32(rect, 8, right);
            Marshal.WriteInt32(rect, 12, bottom);
            return rect;
        }

        [Fact]
        public void The_constructor_refuses_bad_arguments()
        {
            var api = new FakeShellWindowApi();
            Assert.Throws<ArgumentNullException>(() => new ShellWindow(null, OwnerHwnd, 600, 400));
            Assert.Throws<ArgumentException>(() => new ShellWindow(api, IntPtr.Zero, 600, 400));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ShellWindow(api, OwnerHwnd, 0, 400));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ShellWindow(api, OwnerHwnd, 600, 0));
        }

        [Fact]
        public void It_has_a_sizable_frame_with_both_boxes_and_no_taskbar_button()
        {
            using (var w = Create(new FakeShellWindowApi()))
            {
                Assert.Equal(FormBorderStyle.Sizable, w.FormBorderStyle);
                Assert.True(w.MinimizeBox);
                Assert.True(w.MaximizeBox);
                Assert.False(w.ShowInTaskbar);
                Assert.Equal(AutoScaleMode.None, w.AutoScaleMode);
                Assert.Equal(FormStartPosition.Manual, w.StartPosition);
                Assert.NotEqual(IntPtr.Zero, w.OwnerHandle);
                Assert.Equal(w.OwnerHandle, w.BornParent);
            }
        }

        // A drawn frame that keeps the given sides and bottom outside the client, as DrawnFrame keeps Windows' resize borders
        // (#782); the top stays the window's own. A non-zero wParam is the only form it answers, as DrawnFrame's.
        private sealed class InsetFrame : IWindowFrame
        {
            public int Side;
            public int Bottom;

            public bool TryNcCalcSize(ref Message m)
            {
                if (m.WParam == IntPtr.Zero) return false;
                Marshal.WriteInt32(m.LParam, 0, Marshal.ReadInt32(m.LParam, 0) + Side);
                Marshal.WriteInt32(m.LParam, 8, Marshal.ReadInt32(m.LParam, 8) - Side);
                Marshal.WriteInt32(m.LParam, 12, Marshal.ReadInt32(m.LParam, 12) - Bottom);
                m.Result = IntPtr.Zero;
                return true;
            }

            public bool TryNcHitTest(ref Message m) => false;

            public bool TryNonClientMessage(ref Message m) => false;
        }

        // ptMinTrackSize, as the window answers WM_GETMINMAXINFO.
        private static Size MinTrack(TestWindow w)
        {
            IntPtr info = Marshal.AllocHGlobal(40);
            try
            {
                for (int i = 0; i < 40; i += 4) Marshal.WriteInt32(info, i, 0);
                var m = Message.Create(w.Handle, WM_GETMINMAXINFO, IntPtr.Zero, info);
                w.Send(ref m);
                return new Size(Marshal.ReadInt32(info, 24), Marshal.ReadInt32(info, 28));
            }
            finally
            {
                Marshal.FreeHGlobal(info);
            }
        }

        // The window's frame, read from WinForms' own bounds: what lies between the window's rectangle and its client.
        private static Size FrameOf(Form w) => new Size(w.Width - w.ClientSize.Width, w.Height - w.ClientSize.Height);

        [Theory]
        [InlineData(96, 600, 400)]
        [InlineData(144, 900, 600)]
        public void The_minimum_size_is_scaled_to_the_window_dpi(int dpi, int width, int height)
        {
            using (var w = Create(new FakeShellWindowApi { Dpi = dpi }))
            {
                Assert.Equal(new Size(width, height), w.MinimumPixels);
                Assert.Equal(dpi, w.Dpi);
                Assert.Equal(Size.Empty, w.MinimumSize);
                // No drawn frame: the minimum is the client's, and Windows' own caption and borders come on top (#782).
                Size frame = FrameOf(w);
                Assert.True(frame.Width > 0 && frame.Height > 0, frame.ToString());
                Assert.Equal(new Size(width + frame.Width, height + frame.Height), MinTrack(w));
            }
        }

        [Theory]
        [InlineData(8, 8)]
        [InlineData(11, 5)]
        public void With_a_drawn_frame_the_minimum_track_size_is_the_client_minimum_plus_the_frame_s_inset(int side, int bottom)
        {
            using (var w = Create(new FakeShellWindowApi()))
            {
                w.Frame = new InsetFrame { Side = side, Bottom = bottom };
                // A resize asks WM_NCCALCSIZE again, so the frame's inset is the window's.
                w.Size = new Size(800, 600);
                Assert.Equal(new Size(2 * side, bottom), FrameOf(w));

                Assert.Equal(new Size(600 + 2 * side, 400 + bottom), MinTrack(w));
            }
        }

        [Fact]
        public void Dragged_to_its_smallest_the_window_keeps_the_minimum_client()
        {
            using (var w = Create(new FakeShellWindowApi()))
            {
                w.Frame = new InsetFrame { Side = 8, Bottom = 8 };
                w.Size = new Size(800, 600);
                // Windows holds the window at its minimum track size: asked for 1 x 1, it gives the minimum.
                w.Size = new Size(1, 1);
                Assert.Equal(w.MinimumPixels, w.ClientSize);
            }
        }

        [Fact]
        public void A_maximised_window_answers_its_restored_inset()
        {
            // DrawnFrame adds a resize border at the top of a maximised window, which the restored one has not: the inset
            // read while maximised would hold the restored window too tall (#782).
            var api = new FakeShellWindowApi();
            using (var w = Create(api))
            {
                var frame = new InsetFrame { Side = 8, Bottom = 8 };
                w.Frame = frame;
                w.Size = new Size(800, 600);
                Assert.Equal(new Size(616, 408), MinTrack(w));

                api.PlacementMaximized = true;
                frame.Bottom = 16;
                w.Size = new Size(820, 620);
                Assert.Equal(new Size(16, 16), FrameOf(w));

                Assert.Equal(new Size(616, 408), MinTrack(w));
            }
        }

        [Fact]
        public void A_window_maximised_before_its_frame_was_read_answers_the_frame_it_has()
        {
            // A window opened maximised has no restored frame to keep: the frame it has stands in, never none.
            var api = new FakeShellWindowApi { PlacementMaximized = true };
            using (var w = Create(api))
            {
                Size frame = FrameOf(w);
                Assert.True(frame.Width > 0 && frame.Height > 0, frame.ToString());
                Assert.Equal(new Size(600 + frame.Width, 400 + frame.Height), MinTrack(w));
            }
        }

        [Fact]
        public void A_client_wider_than_the_window_takes_nothing_off_the_minimum()
        {
            using (var w = Create(new FakeShellWindowApi()))
            {
                w.Frame = new InsetFrame { Side = -5, Bottom = 0 };
                w.Size = new Size(800, 600);
                Assert.Equal(new Size(-10, 0), FrameOf(w));

                Assert.Equal(new Size(600, 400), MinTrack(w));
            }
        }

        [Fact]
        public void A_window_with_no_client_area_answers_the_last_inset()
        {
            // A minimised window's client is 0 x 0: window minus client is then the whole window, never its frame.
            using (var w = Create(new FakeShellWindowApi()))
            {
                var frame = new InsetFrame { Side = 8, Bottom = 8 };
                w.Frame = frame;
                w.Size = new Size(800, 600);
                Assert.Equal(new Size(616, 408), MinTrack(w));

                frame.Side = 400;
                w.Size = new Size(800, 610);
                Assert.Equal(0, w.ClientSize.Width);

                Assert.Equal(new Size(616, 408), MinTrack(w));
            }
        }

        [Fact]
        public void The_frame_s_inset_is_read_again_once_it_changes()
        {
            using (var w = Create(new FakeShellWindowApi()))
            {
                var frame = new InsetFrame { Side = 8, Bottom = 8 };
                w.Frame = frame;
                w.Size = new Size(800, 600);
                Assert.Equal(new Size(616, 408), MinTrack(w));

                frame.Side = 12;
                frame.Bottom = 3;
                w.Size = new Size(820, 620);

                Assert.Equal(new Size(624, 403), MinTrack(w));
            }
        }

        [Fact]
        public void SetContent_docks_and_replaces_without_disposing_the_old_root()
        {
            using (var w = Create(new FakeShellWindowApi()))
            using (var first = new Panel())
            using (var second = new Panel())
            {
                w.SetContent(first);
                Assert.Equal(DockStyle.Fill, first.Dock);
                Assert.Same(w, first.Parent);

                w.SetContent(second);
                Assert.Null(first.Parent);
                Assert.False(first.IsDisposed);
                Assert.Same(w, second.Parent);
                Assert.Single(w.Controls.OfType<Control>());

                w.SetContent(second);
                Assert.Single(w.Controls.OfType<Control>());
                Assert.Throws<ArgumentNullException>(() => w.SetContent(null));
            }
        }

        [Fact]
        public void A_frame_that_answers_handles_both_messages()
        {
            using (var w = Create(new FakeShellWindowApi()))
            {
                var frame = new Frame { Answer = true };
                w.Frame = frame;
                var calc = Message.Create(w.Handle, WM_NCCALCSIZE, IntPtr.Zero, IntPtr.Zero);
                var hit = Message.Create(w.Handle, WM_NCHITTEST, IntPtr.Zero, IntPtr.Zero);

                w.Send(ref calc);
                w.Send(ref hit);

                Assert.Equal(new IntPtr(7), calc.Result);
                Assert.Equal(new IntPtr(2), hit.Result);
                Assert.Equal(1, frame.CalcAsked);
                Assert.Equal(1, frame.HitAsked);
            }
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_frame_that_declines_or_no_frame_leaves_both_messages_to_windows(bool withFrame)
        {
            using (var w = Create(new FakeShellWindowApi()))
            {
                var frame = new Frame { Answer = false };
                if (withFrame) w.Frame = frame;
                // A point far outside the window: Windows answers HTNOWHERE (0).
                var hit = Message.Create(w.Handle, WM_NCHITTEST, IntPtr.Zero, new IntPtr(unchecked((short)-30000) & 0xFFFF));
                hit.Result = new IntPtr(99);
                IntPtr rect = Rect(0, 0, 400, 300);
                try
                {
                    var calc = Message.Create(w.Handle, WM_NCCALCSIZE, IntPtr.Zero, rect);
                    calc.Result = new IntPtr(99);

                    w.Send(ref hit);
                    w.Send(ref calc);

                    Assert.Equal(IntPtr.Zero, hit.Result);
                    Assert.Equal(IntPtr.Zero, calc.Result);
                }
                finally
                {
                    Marshal.FreeHGlobal(rect);
                }

                Assert.Equal(withFrame ? 1 : 0, frame.HitAsked);
                Assert.Equal(withFrame ? 1 : 0, frame.CalcAsked);
                Assert.Empty(frame.NonClientAsked);
            }
        }

        // #619: the pointer over a drawn caption button arrives as these, and WM_NCACTIVATE draws the active and inactive
        // caption. wParam HTNOWHERE (0) and a point far outside keep Windows' own answer inert on the hidden window.
        private static readonly (int Msg, long WindowsAnswer)[] NonClient =
        {
            (0x00A0, 0), // WM_NCMOUSEMOVE
            (0x02A2, 0), // WM_NCMOUSELEAVE
            (0x00A1, 0), // WM_NCLBUTTONDOWN
            (0x00A2, 0), // WM_NCLBUTTONUP
            (0x00A3, 0), // WM_NCLBUTTONDBLCLK
            (0x00A5, 0), // WM_NCRBUTTONUP
            (0x0086, 1), // WM_NCACTIVATE (wParam TRUE): Windows answers TRUE, so the window goes on activating
        };

        public static IEnumerable<object[]> NonClientMessages => NonClient.Select(x => new object[] { x.Msg });

        public static IEnumerable<object[]> NonClientMessagesWithWindowsAnswer => NonClient.Select(x => new object[] { x.Msg, x.WindowsAnswer });

        private static readonly IntPtr FarOutside = new IntPtr(unchecked((int)0x8AD08AD0)); // (-30000, -30000)

        private static IntPtr WParamOf(int msg) => msg == 0x0086 ? new IntPtr(1) : IntPtr.Zero;

        [Theory]
        [MemberData(nameof(NonClientMessages))]
        public void A_frame_that_answers_handles_each_non_client_message(int msg)
        {
            using (var w = Create(new FakeShellWindowApi()))
            {
                var frame = new Frame { Answer = true };
                w.Frame = frame;
                var m = Message.Create(w.Handle, msg, WParamOf(msg), FarOutside);

                w.Send(ref m);

                Assert.Equal(new IntPtr(5), m.Result);
                Assert.Equal(new[] { msg }, frame.NonClientAsked);
                Assert.Equal(0, frame.HitAsked);
                Assert.Equal(0, frame.CalcAsked);
            }
        }

        [Theory]
        [MemberData(nameof(NonClientMessagesWithWindowsAnswer))]
        public void A_frame_that_declines_or_no_frame_leaves_each_non_client_message_to_windows(int msg, long windowsAnswer)
        {
            foreach (bool withFrame in new[] { true, false })
            {
                using (var w = Create(new FakeShellWindowApi()))
                {
                    var frame = new Frame { Answer = false };
                    if (withFrame) w.Frame = frame;
                    var m = Message.Create(w.Handle, msg, WParamOf(msg), FarOutside);
                    m.Result = new IntPtr(99);

                    w.Send(ref m);

                    Assert.Equal(new IntPtr(windowsAnswer), m.Result);
                    Assert.Equal(withFrame ? new[] { msg } : new int[0], frame.NonClientAsked);
                }
            }
        }

        [Theory]
        [InlineData(0x00A4)] // WM_NCRBUTTONDOWN
        [InlineData(0x02A0)] // WM_NCMOUSEHOVER
        public void Other_non_client_messages_are_not_asked(int msg)
        {
            using (var w = Create(new FakeShellWindowApi()))
            {
                var frame = new Frame { Answer = true };
                w.Frame = frame;
                var m = Message.Create(w.Handle, msg, IntPtr.Zero, FarOutside);

                w.Send(ref m);

                Assert.Empty(frame.NonClientAsked);
                Assert.NotEqual(new IntPtr(5), m.Result);
            }
        }


        [Fact]
        public void WM_DPICHANGED_moves_to_the_suggested_rectangle_and_rescales_the_minimum()
        {
            var api = new FakeShellWindowApi();
            using (var w = Create(api))
            {
                int raised = 0;
                w.WindowDpiChanged += (s, dpi) => raised = dpi;
                IntPtr rect = Rect(100, 50, 1300, 950);
                try
                {
                    var m = Message.Create(w.Handle, WM_DPICHANGED, new IntPtr((96 << 16) | 144), rect); // Windows sends equal words; the low word is the one read.
                    m.Result = new IntPtr(99);

                    w.Send(ref m);

                    Assert.Equal(IntPtr.Zero, m.Result);
                }
                finally
                {
                    Marshal.FreeHGlobal(rect);
                }

                Assert.Equal(new[] { Rectangle.FromLTRB(100, 50, 1300, 950) }, api.Bounds);
                Assert.Equal(new Size(900, 600), w.MinimumPixels);
                Assert.Equal(144, raised);
            }
        }

        [Fact]
        public void WM_EXITSIZEMOVE_raises_MoveSizeEnded()
        {
            using (var w = Create(new FakeShellWindowApi()))
            {
                int raised = 0;
                w.MoveSizeEnded += (s, e) => raised++;
                var m = Message.Create(w.Handle, WM_EXITSIZEMOVE, IntPtr.Zero, IntPtr.Zero);

                w.Send(ref m);

                Assert.Equal(1, raised);
            }
        }

        [Theory]
        [InlineData(false, FormWindowState.Normal)]
        [InlineData(true, FormWindowState.Maximized)]
        public void ApplyPlacement_sets_the_bounds_then_the_state(bool maximized, FormWindowState state)
        {
            var api = new FakeShellWindowApi { Dpi = 120 };
            using (var w = Create(api))
            {
                var normal = new Rectangle(200, 60, 1100, 700);

                w.ApplyPlacement(new OpenPlacement(normal, maximized, true));

                Assert.Equal(new[] { normal }, api.Placed);
                Assert.Equal(normal, api.Now);
                Assert.Equal(state, w.WindowState);
            }
        }

        [Theory]
        [InlineData(120, 96, false)]
        [InlineData(96, 120, false)]
        [InlineData(120, 96, true)]
        public void ApplyPlacement_on_a_screen_of_another_scaling_keeps_the_size_asked_for(int main, int second, bool maximized)
        {
            // #1992: 1100x700 asked for on the second screen opened at 880x560, and smaller again after each close.
            var api = new FakeShellWindowApi { Dpi = main, TargetDpi = second };
            using (var w = Create(api))
            {
                var normal = new Rectangle(2220, 75, 1100, 700);
                var area = new Rectangle(1920, 0, 1920, 1080);
                api.MonitorList[0] = new MonitorInfo(api.MonitorList[0].Bounds, api.MonitorList[0].WorkArea, main, true);
                api.MonitorList.Add(new MonitorInfo(area, area, second, false));
                string layout = MonitorLayout.KeyOf(api.Monitors());
                var saved = new WindowPlacementRecord(layout, normal, maximized, second);
                w.ApplyPlacement(PlacementRules.ForOpen(saved, layout, api.MonitorList[0], Point.Empty, 600, 400));

                Assert.Equal(new[] { normal, normal }, api.Placed);
                Assert.Equal(normal, api.Now);
                Assert.Equal(second, w.Dpi);
                Assert.Equal(maximized ? FormWindowState.Maximized : FormWindowState.Normal, w.WindowState);
            }
        }

        [Fact]
        public void A_missing_second_monitor_opens_on_the_remaining_screen()
        {
            var api = new FakeShellWindowApi();
            var primary = api.MonitorList[0];
            var area = new Rectangle(1920, 0, 1920, 1080);
            var second = new MonitorInfo(area, area, 120, false);
            var saved = new WindowPlacementRecord(MonitorLayout.KeyOf(new[] { primary, second }),
                                                  new Rectangle(2220, 75, 1100, 700), true, second.Dpi);
            using (var w = Create(api))
            {
                w.ApplyPlacement(PlacementRules.ForOpen(saved, MonitorLayout.KeyOf(api.Monitors()), primary, Point.Empty, 600, 400));
                Assert.True(primary.WorkArea.Contains(api.Now));
                Assert.Equal(FormWindowState.Normal, w.WindowState);
            }
        }

        [Theory]
        [InlineData(0xF020, FormWindowState.Minimized)]
        [InlineData(0xF030, FormWindowState.Maximized)]
        public void Restore_keeps_the_outer_bounds_with_a_smaller_frame(int command, FormWindowState state)
        {
            using (var w = Create(new FakeShellWindowApi()))
            {
                // Give the window a frame 2 x 8 pixels smaller than WinForms' default on this screen.
                Size frame = FrameOf(w);
                w.Frame = new InsetFrame { Side = frame.Width / 2 - 1, Bottom = frame.Height - 8 };
                w.Bounds = new Rectangle(50, 50, 800, 500);
                w.Show();
                Rectangle normal = w.Bounds;
                for (int i = 0; i < 3; i++)
                {
                    SendMessage(w.Handle, 0x0112, new IntPtr(command), IntPtr.Zero);
                    Assert.Equal(state, w.WindowState);
                    SendMessage(w.Handle, 0x0112, new IntPtr(0xF120), IntPtr.Zero);
                    Assert.Equal(FormWindowState.Normal, w.WindowState);
                    Assert.Equal(normal, w.Bounds);
                }
            }
        }

        [Fact]
        public void A_window_is_shown_once_with_its_owner_and_placed_only_before()
        {
            using (var w = Create(new FakeShellWindowApi()))
            {
                w.ShowOwned();

                Assert.Equal(w.OwnerHandle, w.ShownWith.Handle);
                Assert.Throws<InvalidOperationException>(() => w.ShowOwned());
                Assert.Throws<InvalidOperationException>(() => w.ApplyPlacement(new OpenPlacement(new Rectangle(0, 0, 9, 9), false, false)));
            }
        }

        [Fact]
        public void CapturePlacement_builds_the_record_at_the_window_dpi()
        {
            var api = new FakeShellWindowApi { Dpi = 144, PlacementMaximized = true };
            using (var w = Create(api))
            {
                var record = w.CapturePlacement("layout");

                Assert.Equal("layout", record.LayoutKey);
                Assert.Equal(api.PlacementNormal, record.Normal);
                Assert.True(record.Maximized);
                Assert.Equal(144, record.Dpi);

                api.PlacementOk = false;
                Assert.Null(w.CapturePlacement("layout"));
            }
        }

        [Fact]
        public void Destroyed_fires_once_and_later_posts_are_dropped()
        {
            var api = new FakeShellWindowApi();
            var w = Create(api);
            int raised = 0;
            w.Destroyed += (s, e) => raised++;

            w.Kill();
            Assert.NotEqual(IntPtr.Zero, w.Handle); // a later touch makes a new handle, not a re-creation
            w.Kill();
            w.Dispose();

            Assert.Equal(1, raised);
            Assert.Null(w.CapturePlacement("layout"));
            Assert.Equal(96, w.Dpi);
            w.Post(() => { });
            Assert.Throws<ArgumentNullException>(() => w.Post(null));
        }

        [Fact]
        public void Its_keys_are_routed_only_while_it_is_active()
        {
            // #1332, design-shell 3.7 option B: Excel's loop keeps the keys it pumps, so the window asks the host to route
            // its own while it is active, and ends the route when it is deactivated or destroyed.
            var api = new FakeShellWindowApi();
            var w = Create(api);
            Assert.Empty(api.Routed);

            w.RaiseActivated();
            Assert.Equal(new Control[] { w }, api.Routed);
            w.RaiseActivated();
            Assert.Single(api.Routed);

            w.RaiseDeactivate();
            Assert.Equal(1, api.RoutesEnded);
            w.RaiseDeactivate();
            Assert.Equal(1, api.RoutesEnded);

            w.RaiseActivated();
            Assert.Equal(2, api.Routed.Count);
            // A re-creation keeps the route: the hook follows the window, not one handle.
            w.Recreate();
            Assert.Equal(2, api.Routed.Count);
            Assert.Equal(1, api.RoutesEnded);

            w.Kill();
            Assert.Equal(2, api.RoutesEnded);
            w.RaiseActivated(); // a destroyed window asks for no route
            Assert.Equal(2, api.Routed.Count);
            w.Dispose();
            Assert.Equal(2, api.RoutesEnded);
        }

        [Fact]
        public void IsUiThread_is_true_on_the_creating_thread_only()
        {
            using (var w = Create(new FakeShellWindowApi()))
            {
                Assert.True(w.IsUiThread);
                bool other = true;
                var t = new System.Threading.Thread(() => other = w.IsUiThread);
                t.Start();
                t.Join();
                Assert.False(other);
            }
        }

        [Theory]
        [InlineData(true, true, 1)]
        [InlineData(true, false, 0)]
        [InlineData(false, true, 0)]
        public void Closing_activates_a_live_owner_only_when_the_user_was_in_the_window(bool alive, bool foreground, int activations)
        {
            var api = new FakeShellWindowApi { OwnerAlive = alive };
            using (var w = Create(api))
            {
                if (foreground) api.ForegroundWindow = w.Handle;
                w.RaiseClosing();
                w.RaiseClosed();

                Assert.Equal(activations, api.Activated.Count);
                if (activations == 1) Assert.Equal(w.OwnerHandle, api.Activated[0]);
            }
        }

        [Fact]
        public void A_recreated_handle_is_born_owned_and_raises_no_Destroyed()
        {
            var api = new FakeShellWindowApi();
            using (var w = Create(api))
            {
                int raised = 0;
                w.Destroyed += (s, e) => raised++;
                IntPtr before = w.Handle;
                api.Dpi = 144;

                w.Recreate();

                Assert.NotEqual(before, w.Handle);
                Assert.Equal(0, raised);
                Assert.Equal(w.OwnerHandle, w.BornParent);
                Assert.Equal(new Size(900, 600), w.MinimumPixels);
            }
        }

        [Fact]
        public void Post_runs_on_a_live_window_and_is_dropped_before_the_handle()
        {
            using (var early = Create(new FakeShellWindowApi(), withHandle: false))
            {
                early.Post(() => { });
                Assert.False(early.IsHandleCreated);
                Assert.Equal(96, early.Dpi);
                Assert.False(early.IsHandleCreated);
            }

            using (var w = Create(new FakeShellWindowApi()))
            {
                bool ran = false;
                w.Post(() => ran = true);
                Application.DoEvents();
                Assert.True(ran);
            }
        }

        [Fact]
        public void The_native_api_answers_for_a_real_hidden_window()
        {
            var api = NativeShellWindowApi.Instance;
            using (var form = new Form { ShowInTaskbar = false })
            {
                IntPtr h = form.Handle;
                Assert.True(api.IsWindow(h));
                Assert.False(api.IsWindow(IntPtr.Zero));
                Assert.True(api.DpiOf(h) >= 96);
                Assert.NotEmpty(api.Monitors());
                Assert.Contains(api.Monitors(), m => m.IsPrimary);

                var target = new Rectangle(30, 40, 500, 300);
                Assert.True(api.SetPlacement(h, target));
                Assert.False(form.Visible);
                Rectangle normal;
                bool maximized;
                Assert.True(api.TryGetPlacement(h, out normal, out maximized));
                Assert.Equal(target, normal);
                Assert.False(maximized);
            }
        }

        [Fact]
        public void A_window_restored_down_after_it_was_minimized_maximized_is_not_told_maximized()
        {
            const int maximize = 0xF030, minimize = 0xF020, restore = 0xF120;
            using (var form = new Form { ShowInTaskbar = false })
            {
                form.Show();
                bool AfterCommand(int command)
                {
                    SendMessage(form.Handle, 0x0112, new IntPtr(command), IntPtr.Zero); // WM_SYSCOMMAND, as the title bar's buttons send it
                    Assert.True(NativeShellWindowApi.Instance.TryGetPlacement(form.Handle, out _, out bool maximized));
                    return maximized;
                }

                Assert.True(AfterCommand(maximize));
                Assert.True(AfterCommand(minimize)); // Remembered: it comes back maximized.
                Assert.True(AfterCommand(restore));
                Assert.False(AfterCommand(restore)); // Restored down: Windows leaves its flag set.
            }
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);
    }
}
