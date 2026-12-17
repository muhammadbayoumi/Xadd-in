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

        internal sealed class FakeApi : IWindowFrameApi
        {
            public IntPtr Own = (IntPtr)DrawnFrame.HTCLIENT;
            public int Frame = 8;
            public int TrackAsked;
            public readonly List<int> Commands = new List<int>();
            public readonly List<Color> Edges = new List<Color>();
            public int FrameChangedAsked;

            public IntPtr DefWindowProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam) => Own;
            public int ResizeFrameHeight(IntPtr hwnd) => Frame;
            public int ResizeFrameWidth(IntPtr hwnd) => Frame;
            public void FrameChanged(IntPtr hwnd) => FrameChangedAsked++;
            public bool SetEdgeColour(IntPtr hwnd, Color colour)
            {
                Edges.Add(colour);
                return true;
            }
            public void SystemCommand(IntPtr hwnd, int command) => Commands.Add(command);
            public void TrackNonClientLeave(IntPtr hwnd) => TrackAsked++;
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

        [Fact]
        public void The_hit_test_gives_a_top_resize_band_and_its_corners()
        {
            var (frame, _, _, form) = Make();
            using (form)
            {
                Message m = Msg(WM_NCHITTEST, 0, At(300, 103));
                Assert.True(frame.TryNcHitTest(ref m));
                Assert.Equal((IntPtr)HTTOP, m.Result);

                m = Msg(WM_NCHITTEST, 0, At(105, 103));
                frame.TryNcHitTest(ref m);
                Assert.Equal((IntPtr)HTTOPLEFT, m.Result);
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

                api.Own = (IntPtr)11; // HTRIGHT: a side border stays Windows'.
                m = Msg(WM_NCHITTEST, 0, At(699, 200));
                Assert.False(client.TryNcHitTest(ref m));
            }
        }

        [Fact]
        public void The_client_takes_the_caption_s_place_and_keeps_Windows_sides()
        {
            var (frame, _, _, form) = Make();
            using (form)
            {
                // Windows' answer (the fake leaves it as it was) keeps the sides; the top goes back to the proposed top.
                IntPtr p = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(int)) * 4 * 3 + IntPtr.Size);
                try
                {
                    Marshal.WriteInt32(p, 0, 100);
                    Marshal.WriteInt32(p, 4, 100);
                    Marshal.WriteInt32(p, 8, 700);
                    Marshal.WriteInt32(p, 12, 500);
                    Message m = Message.Create(IntPtr.Zero, WM_NCCALCSIZE, (IntPtr)1, p);
                    Assert.True(frame.TryNcCalcSize(ref m));
                    Assert.Equal(100, Marshal.ReadInt32(p, 4));
                    Assert.Equal(IntPtr.Zero, m.Result);
                }
                finally
                {
                    Marshal.FreeHGlobal(p);
                }
            }
        }
    }
}
