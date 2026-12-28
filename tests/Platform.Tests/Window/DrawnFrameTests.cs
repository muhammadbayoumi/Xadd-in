using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using mbi.platform.window;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// The drawn frame's answers to Windows (W-S6 part 1, #306): the hit test, and the non-client messages #619 gives it,
    /// which draw the maximise button's hover and press (Snap layouts) and the inactive caption. No window is shown.
    /// </summary>
    public class DrawnFrameTests
    {
        private const int WM_NCCALCSIZE = 0x0083;
        private const int WM_NCHITTEST = 0x0084;
        private const int WM_NCACTIVATE = 0x0086;
        private const int WM_NCMOUSEMOVE = 0x00A0;
        private const int WM_NCLBUTTONDOWN = 0x00A1;
        private const int WM_NCLBUTTONUP = 0x00A2;
        private const int WM_NCLBUTTONDBLCLK = 0x00A3;
        private const int WM_NCRBUTTONUP = 0x00A5;
        private const int WM_NCMOUSELEAVE = 0x02A2;
        private const int HTCAPTION = 2;
        private const int HTMAXBUTTON = 9;
        private const int HTTOP = 12;
        private const int HTTOPLEFT = 13;
        private const int HTTOPRIGHT = 14;
        private const int HTRIGHT = 11;
        private const int HTMINBUTTON = 8;

        internal sealed class FakeApi : IWindowFrameApi
        {
            public IntPtr Own = (IntPtr)DrawnFrame.HTCLIENT;
            public int Frame = 8;
            public int Corner = 20;
            public bool Maximized;
            public int TrackAsked;
            public readonly List<int> Commands = new List<int>();
            public readonly List<Color> Edges = new List<Color>();
            public int FrameChangedAsked;

            public IntPtr DefWindowProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam)
            {
                if (msg != WM_NCCALCSIZE) return Own;
                // What Windows does to the proposed rectangle of a sizable captioned window: the frame comes off each
                // side and the bottom, and the frame and a 23-px caption off the top.
                Marshal.WriteInt32(lParam, 0, Marshal.ReadInt32(lParam, 0) + Frame);
                Marshal.WriteInt32(lParam, 4, Marshal.ReadInt32(lParam, 4) + Frame + 23);
                Marshal.WriteInt32(lParam, 8, Marshal.ReadInt32(lParam, 8) - Frame);
                Marshal.WriteInt32(lParam, 12, Marshal.ReadInt32(lParam, 12) - Frame);
                return IntPtr.Zero;
            }
            public int ResizeFrameHeight(IntPtr hwnd) => Frame;
            public int ResizeFrameWidth(IntPtr hwnd) => Frame;
            public int ResizeCornerWidth(IntPtr hwnd) => Corner;
            public bool IsMaximized(IntPtr hwnd) => Maximized;
            public void FrameChanged(IntPtr hwnd) => FrameChangedAsked++;
            public bool SetEdgeColour(IntPtr hwnd, Color colour)
            {
                Edges.Add(colour);
                return true;
            }
            // How many windows were asked to round their corners, and whether Windows rounds them (false before Windows 11).
            public int CornersAsked;
            public bool Rounds = true;
            public bool SetCorner(IntPtr hwnd)
            {
                CornersAsked++;
                return Rounds;
            }
            public void SystemCommand(IntPtr hwnd, int command) => Commands.Add(command);
            public void TrackNonClientLeave(IntPtr hwnd) => TrackAsked++;
            // Each call: "off", "light" or "dark".
            public readonly List<string> ExplorerLooks = new List<string>();
            // The last look each window was given.
            public readonly Dictionary<IntPtr, string> ExplorerLookOf = new Dictionary<IntPtr, string>();
            public void SetExplorerLook(IntPtr hwnd, bool on, bool dark)
            {
                ExplorerLooks.Add(!on ? "off" : dark ? "dark" : "light");
                ExplorerLookOf[hwnd] = ExplorerLooks[ExplorerLooks.Count - 1];
            }
            // Windows' «Animation effects»: off in the tests, so nothing moves unless a test turns it on.
            public bool Animates;
            public bool AnimatesClientArea() => Animates;
            public bool SetTaskbarIdentity(IntPtr hwnd, string id) => true;
        }

        private sealed class FakeCaption : ICaptionSurface
        {
            public CaptionPart Hover { get; set; }
            public CaptionPart Pressed { get; set; }
            public bool WindowActive { get; set; } = true;
            public readonly List<CaptionPart> Presses = new List<CaptionPart>();
            public void Press(CaptionPart part) => Presses.Add(part);
        }

        private static (DrawnFrame frame, FakeApi api, FakeCaption caption, Form form) Make(int zone = HTCAPTION)
        {
            var form = new Form { StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(100, 100, 600, 400) };
            var api = new FakeApi();
            var caption = new FakeCaption();
            return (new DrawnFrame(form, api, caption, p => zone), api, caption, form);
        }

        private static Message Msg(int msg, int wParam, int lParam = 0)
            => Message.Create(IntPtr.Zero, msg, (IntPtr)wParam, (IntPtr)lParam);

        private static int At(int x, int y) => (y << 16) | (x & 0xFFFF);

        [Fact]
        public void The_pointer_over_maximise_draws_its_hover_and_asks_for_the_leave()
        {
            var (frame, api, caption, form) = Make();
            using (form)
            {
                Message m = Msg(WM_NCMOUSEMOVE, HTMAXBUTTON);
                Assert.True(frame.TryNonClientMessage(ref m));
                Assert.Equal(CaptionPart.Maximize, caption.Hover);
                Assert.Equal(1, api.TrackAsked);
            }
        }

        [Fact]
        public void The_pointer_moving_on_to_the_caption_clears_the_hover_and_leaves_the_move_to_Windows()
        {
            var (frame, _, caption, form) = Make();
            using (form)
            {
                Message m = Msg(WM_NCMOUSEMOVE, HTMAXBUTTON);
                frame.TryNonClientMessage(ref m);
                m = Msg(WM_NCMOUSEMOVE, HTCAPTION);
                Assert.False(frame.TryNonClientMessage(ref m));
                Assert.Equal(CaptionPart.None, caption.Hover);
            }
        }

        [Fact]
        public void A_press_and_release_on_maximise_presses_it_once()
        {
            var (frame, _, caption, form) = Make();
            using (form)
            {
                Message m = Msg(WM_NCLBUTTONDOWN, HTMAXBUTTON);
                Assert.True(frame.TryNonClientMessage(ref m));
                Assert.Equal(CaptionPart.Maximize, caption.Pressed);
                Assert.Equal(IntPtr.Zero, m.Result);

                m = Msg(WM_NCLBUTTONUP, HTMAXBUTTON);
                Assert.True(frame.TryNonClientMessage(ref m));
                Assert.Equal(new[] { CaptionPart.Maximize }, caption.Presses);
                Assert.Equal(CaptionPart.None, caption.Pressed);
            }
        }

        [Fact]
        public void A_release_on_maximise_ends_the_press_so_the_next_move_draws_no_press()
        {
            // The release ends the hold: a move back on maximise draws the hover only (#688 round 2, mutant M27).
            var (frame, _, caption, form) = Make();
            using (form)
            {
                Message m = Msg(WM_NCLBUTTONDOWN, HTMAXBUTTON);
                frame.TryNonClientMessage(ref m);
                m = Msg(WM_NCLBUTTONUP, HTMAXBUTTON);
                frame.TryNonClientMessage(ref m);

                m = Msg(WM_NCMOUSEMOVE, HTMAXBUTTON);
                Assert.True(frame.TryNonClientMessage(ref m));
                Assert.Equal(CaptionPart.None, caption.Pressed);
                Assert.Equal(CaptionPart.Maximize, caption.Hover);
                Assert.Equal(new[] { CaptionPart.Maximize }, caption.Presses);
            }
        }

        [Fact]
        public void The_second_press_of_a_double_click_is_a_press_like_the_first()
        {
            var (frame, _, caption, form) = Make();
            using (form)
            {
                Message m = Msg(WM_NCLBUTTONDBLCLK, HTMAXBUTTON);
                Assert.True(frame.TryNonClientMessage(ref m));
                m = Msg(WM_NCLBUTTONUP, HTMAXBUTTON);
                frame.TryNonClientMessage(ref m);
                Assert.Equal(new[] { CaptionPart.Maximize }, caption.Presses);
            }
        }

        [Fact]
        public void A_release_on_maximise_with_no_press_on_it_does_nothing()
        {
            var (frame, _, caption, form) = Make();
            using (form)
            {
                Message m = Msg(WM_NCLBUTTONUP, HTMAXBUTTON);
                Assert.True(frame.TryNonClientMessage(ref m));
                Assert.Empty(caption.Presses);
            }
        }

        [Fact]
        public void Leaving_while_pressed_cancels_the_press()
        {
            var (frame, _, caption, form) = Make();
            using (form)
            {
                Message m = Msg(WM_NCLBUTTONDOWN, HTMAXBUTTON);
                frame.TryNonClientMessage(ref m);
                m = Msg(WM_NCMOUSELEAVE, 0);
                Assert.False(frame.TryNonClientMessage(ref m));
                Assert.Equal(CaptionPart.None, caption.Hover);
                Assert.Equal(CaptionPart.None, caption.Pressed);

                m = Msg(WM_NCLBUTTONUP, HTMAXBUTTON);
                frame.TryNonClientMessage(ref m);
                Assert.Empty(caption.Presses);
            }
        }

        [Theory]
        [InlineData(WM_NCLBUTTONDOWN)]
        [InlineData(WM_NCLBUTTONUP)]
        [InlineData(WM_NCLBUTTONDBLCLK)]
        [InlineData(WM_NCRBUTTONUP)]
        public void Presses_off_maximise_stay_Windows_own(int msg)
        {
            var (frame, _, caption, form) = Make();
            using (form)
            {
                Message m = Msg(msg, HTCAPTION);
                Assert.False(frame.TryNonClientMessage(ref m));
                Assert.Empty(caption.Presses);
            }
        }

        [Theory]
        [InlineData(0, false)]
        [InlineData(1, true)]
        public void Activation_draws_the_caption_active_or_not_and_lets_the_window_change(int wParam, bool active)
        {
            var (frame, _, caption, form) = Make();
            using (form)
            {
                caption.WindowActive = !active;
                Message m = Msg(WM_NCACTIVATE, wParam);
                Assert.True(frame.TryNonClientMessage(ref m));
                Assert.Equal(active, caption.WindowActive);
                // TRUE, or Windows keeps the window active (#619).
                Assert.Equal((IntPtr)1, m.Result);
            }
        }

        [Fact]
        public void The_leave_is_asked_once_while_the_pointer_stays_on_maximise()
        {
            var (frame, api, _, form) = Make();
            using (form)
            {
                Message m = Msg(WM_NCMOUSEMOVE, HTMAXBUTTON);
                frame.TryNonClientMessage(ref m);
                m = Msg(WM_NCMOUSEMOVE, HTMAXBUTTON);
                frame.TryNonClientMessage(ref m);
                Assert.Equal(1, api.TrackAsked);
            }
        }

        [Theory]
        [InlineData(WM_NCMOUSEMOVE)]
        [InlineData(WM_NCMOUSELEAVE)]
        public void Moving_off_maximise_leaves_another_button_s_hover_alone(int msg)
        {
            var (frame, _, caption, form) = Make();
            using (form)
            {
                caption.Hover = CaptionPart.Minimize;
                Message m = Msg(msg, HTMINBUTTON);
                frame.TryNonClientMessage(ref m);
                Assert.Equal(CaptionPart.Minimize, caption.Hover);
            }
        }

        [Fact]
        public void A_press_with_no_move_before_it_draws_the_hover_too()
        {
            // Touch and pen press without a move first.
            var (frame, _, caption, form) = Make();
            using (form)
            {
                Message m = Msg(WM_NCLBUTTONDOWN, HTMAXBUTTON);
                frame.TryNonClientMessage(ref m);
                Assert.Equal(CaptionPart.Maximize, caption.Hover);
            }
        }

        [Fact]
        public void A_press_dragged_off_maximise_and_back_presses_it_on_release()
        {
            // As Windows' own caption buttons, and our minimise and close, do (#688, requirements should 1).
            var (frame, _, caption, form) = Make();
            using (form)
            {
                Message m = Msg(WM_NCLBUTTONDOWN, HTMAXBUTTON);
                frame.TryNonClientMessage(ref m);

                m = Msg(WM_NCMOUSEMOVE, HTCAPTION);
                frame.TryNonClientMessage(ref m);
                Assert.Equal(CaptionPart.None, caption.Pressed);
                Assert.Equal(CaptionPart.None, caption.Hover);

                m = Msg(WM_NCMOUSEMOVE, HTMAXBUTTON);
                frame.TryNonClientMessage(ref m);
                Assert.Equal(CaptionPart.Maximize, caption.Pressed);

                m = Msg(WM_NCLBUTTONUP, HTMAXBUTTON);
                frame.TryNonClientMessage(ref m);
                Assert.Equal(new[] { CaptionPart.Maximize }, caption.Presses);
                Assert.Equal(CaptionPart.None, caption.Pressed);
            }
        }

        [Fact]
        public void A_release_off_maximise_ends_the_press()
        {
            var (frame, _, caption, form) = Make();
            using (form)
            {
                Message m = Msg(WM_NCLBUTTONDOWN, HTMAXBUTTON);
                frame.TryNonClientMessage(ref m);
                m = Msg(WM_NCLBUTTONUP, HTCAPTION);
                Assert.False(frame.TryNonClientMessage(ref m));
                Assert.Equal(CaptionPart.None, caption.Pressed);

                // Back on maximise with the button up: a hover, not a press.
                m = Msg(WM_NCMOUSEMOVE, HTMAXBUTTON);
                frame.TryNonClientMessage(ref m);
                Assert.Equal(CaptionPart.None, caption.Pressed);
                m = Msg(WM_NCLBUTTONUP, HTMAXBUTTON);
                frame.TryNonClientMessage(ref m);
                Assert.Empty(caption.Presses);
            }
        }

        [Fact]
        public void Losing_activation_mid_press_cancels_it()
        {
            // #688, code quality should 2: Alt+Tab or a dialog while maximise is held.
            var (frame, _, caption, form) = Make();
            using (form)
            {
                Message m = Msg(WM_NCLBUTTONDOWN, HTMAXBUTTON);
                frame.TryNonClientMessage(ref m);
                m = Msg(WM_NCACTIVATE, 0);
                frame.TryNonClientMessage(ref m);
                Assert.Equal(CaptionPart.None, caption.Pressed);
                Assert.Equal(CaptionPart.None, caption.Hover);

                m = Msg(WM_NCLBUTTONUP, HTMAXBUTTON);
                frame.TryNonClientMessage(ref m);
                Assert.Empty(caption.Presses);
            }
        }

        [Fact]
        public void The_hit_test_gives_maximise_where_the_top_row_lays_it()
        {
            var (_, api, _, form) = Make();
            using (form)
            {
                var frame = new DrawnFrame(form, api, new FakeCaption(), p => HTMAXBUTTON);
                Message m = Msg(WM_NCHITTEST, 0, At(400, 120));
                Assert.True(frame.TryNcHitTest(ref m));
                Assert.Equal((IntPtr)HTMAXBUTTON, m.Result);
            }
        }

        [Theory]
        [InlineData(300, 100, HTTOP)]
        [InlineData(300, 107, HTTOP)]          // the band's last row: Top + Frame - 1
        [InlineData(300, 108, HTCAPTION)]      // the first row below it is the top row's
        [InlineData(100, 103, HTTOPLEFT)]
        [InlineData(119, 103, HTTOPLEFT)]      // the corner's last column: Left + Corner - 1
        [InlineData(120, 103, HTTOP)]
        [InlineData(679, 103, HTTOP)]
        [InlineData(680, 103, HTTOPRIGHT)]     // Right - Corner
        [InlineData(699, 103, HTTOPRIGHT)]
        public void The_hit_test_gives_a_top_resize_band_and_its_corners(int x, int y, int expected)
        {
            var (frame, _, _, form) = Make();
            using (form)
            {
                Message m = Msg(WM_NCHITTEST, 0, At(x, y));
                Assert.True(frame.TryNcHitTest(ref m));
                Assert.Equal((IntPtr)expected, m.Result);
            }
        }

        [Fact]
        public void Maximised_the_top_row_has_no_resize_band_whatever_the_form_s_state_says()
        {
            // Windows' own answer, not WindowState: WinForms updates that only after WM_WINDOWPOSCHANGED (#688).
            var (frame, api, _, form) = Make();
            using (form)
            {
                api.Maximized = true;
                Message m = Msg(WM_NCHITTEST, 0, At(300, 100));
                Assert.True(frame.TryNcHitTest(ref m));
                Assert.Equal((IntPtr)HTCAPTION, m.Result);
            }
        }

        [Fact]
        public void Restored_the_band_answers_even_while_the_form_still_says_maximised()
        {
            var (frame, _, _, form) = Make();
            using (form)
            {
                form.WindowState = FormWindowState.Maximized;
                Message m = Msg(WM_NCHITTEST, 0, At(300, 100));
                Assert.True(frame.TryNcHitTest(ref m));
                Assert.Equal((IntPtr)HTTOP, m.Result);
            }
        }

        [Fact]
        public void The_hit_test_leaves_Windows_own_answers_and_the_client()
        {
            var (_, api, _, form) = Make();
            using (form)
            {
                var client = new DrawnFrame(form, api, new FakeCaption(), p => DrawnFrame.HTCLIENT);
                Message m = Msg(WM_NCHITTEST, 0, At(300, 200));
                Assert.False(client.TryNcHitTest(ref m));

                // A side border stays Windows', even where the top row would answer the caption.
                var caption = new DrawnFrame(form, api, new FakeCaption(), p => HTCAPTION);
                api.Own = (IntPtr)HTRIGHT;
                m = Msg(WM_NCHITTEST, 0, At(699, 200));
                Assert.False(caption.TryNcHitTest(ref m));
                Assert.Equal(IntPtr.Zero, m.Result);
            }
        }

        private static (int left, int top, int right, int bottom) CalcSize(DrawnFrame frame, int wParam = 1)
        {
            IntPtr p = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(int)) * 4 * 3 + IntPtr.Size);
            try
            {
                Marshal.WriteInt32(p, 0, 100);
                Marshal.WriteInt32(p, 4, 100);
                Marshal.WriteInt32(p, 8, 700);
                Marshal.WriteInt32(p, 12, 500);
                Message m = Message.Create(IntPtr.Zero, WM_NCCALCSIZE, (IntPtr)wParam, p);
                bool handled = frame.TryNcCalcSize(ref m);
                Assert.Equal(wParam != 0, handled);
                if (handled) Assert.Equal(IntPtr.Zero, m.Result);
                return (Marshal.ReadInt32(p, 0), Marshal.ReadInt32(p, 4), Marshal.ReadInt32(p, 8), Marshal.ReadInt32(p, 12));
            }
            finally
            {
                Marshal.FreeHGlobal(p);
            }
        }

        [Fact]
        public void The_client_takes_the_caption_s_place_and_keeps_Windows_sides()
        {
            var (frame, _, _, form) = Make();
            using (form)
            {
                // Windows takes the frame off the sides and bottom (kept) and the frame and caption off the top (undone).
                Assert.Equal((108, 100, 692, 492), CalcSize(frame));
            }
        }

        [Fact]
        public void Maximised_the_client_starts_below_the_frame_Windows_puts_off_the_monitor()
        {
            var (frame, api, _, form) = Make();
            using (form)
            {
                api.Maximized = true;
                Assert.Equal((108, 108, 692, 492), CalcSize(frame));
            }
        }

        [Fact]
        public void Restored_the_client_takes_the_whole_top_even_while_the_form_still_says_maximised()
        {
            // At WM_NCCALCSIZE WinForms' WindowState is the state the window is leaving (#688, must 1).
            var (frame, _, _, form) = Make();
            using (form)
            {
                form.WindowState = FormWindowState.Maximized;
                Assert.Equal((108, 100, 692, 492), CalcSize(frame));
            }
        }

        [Fact]
        public void A_bare_rectangle_is_left_to_Windows()
        {
            var (frame, _, _, form) = Make();
            using (form)
            {
                Assert.Equal((100, 100, 700, 500), CalcSize(frame, wParam: 0));
            }
        }
    }
}
