using System;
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
        private const int WM_NCCALCSIZE = 0x0083;
        private const int WM_NCHITTEST = 0x0084;
        private const int WM_EXITSIZEMOVE = 0x0232;
        private const int WM_DPICHANGED = 0x02E0;
        private static readonly IntPtr OwnerHwnd = new IntPtr(0x1234);

        private sealed class TestWindow : ShellWindow
        {
            public IWin32Window ShownWith;

            public TestWindow(IShellWindowApi api) : base(api, OwnerHwnd, 600, 400)
            {
            }

            public void Send(ref Message m) => WndProc(ref m);

            public void RaiseClosed() => OnFormClosed(new FormClosedEventArgs(CloseReason.UserClosing));

            public void Kill() => DestroyHandle();

            protected override void ShowCore(IWin32Window owner) => ShownWith = owner;
        }

        private sealed class Frame : IWindowFrame
        {
            public bool Answer;
            public int CalcAsked;
            public int HitAsked;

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

        private static TestWindow Create(FakeShellWindowApi api)
        {
            var w = new TestWindow(api);
            Assert.NotEqual(IntPtr.Zero, w.Handle);
            return w;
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
                Assert.Equal(OwnerHwnd, w.OwnerHandle);
            }
        }

        [Theory]
        [InlineData(96, 600, 400)]
        [InlineData(144, 900, 600)]
        public void The_minimum_size_is_scaled_to_the_window_dpi(int dpi, int width, int height)
        {
            using (var w = Create(new FakeShellWindowApi { Dpi = dpi }))
            {
                Assert.Equal(new Size(width, height), w.MinimumSize);
                Assert.Equal(dpi, w.Dpi);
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

        [Fact]
        public void A_frame_that_declines_leaves_the_message_to_windows()
        {
            using (var w = Create(new FakeShellWindowApi()))
            {
                var frame = new Frame { Answer = false };
                w.Frame = frame;
                // A point far outside the window: Windows answers HTNOWHERE (0), never the frame's 2.
                var hit = Message.Create(w.Handle, WM_NCHITTEST, IntPtr.Zero, new IntPtr(unchecked((short)-30000) & 0xFFFF));

                w.Send(ref hit);

                Assert.Equal(1, frame.HitAsked);
                Assert.NotEqual(new IntPtr(2), hit.Result);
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
                IntPtr rect = Marshal.AllocHGlobal(16);
                try
                {
                    Marshal.WriteInt32(rect, 0, 100);
                    Marshal.WriteInt32(rect, 4, 50);
                    Marshal.WriteInt32(rect, 8, 1300);
                    Marshal.WriteInt32(rect, 12, 950);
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
                Assert.Equal(new Size(900, 600), w.MinimumSize);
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
            var api = new FakeShellWindowApi();
            using (var w = Create(api))
            {
                var normal = new Rectangle(40, 30, 1000, 700);

                w.ApplyPlacement(new OpenPlacement(normal, maximized, true));

                Assert.Equal(new[] { normal }, api.Placed);
                Assert.Equal(state, w.WindowState);
            }
        }

        [Fact]
        public void A_window_is_shown_once_with_its_owner_and_placed_only_before()
        {
            using (var w = Create(new FakeShellWindowApi()))
            {
                w.ShowOwned();

                Assert.Equal(OwnerHwnd, w.ShownWith.Handle);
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
            w.Post(() => { });
            Assert.Throws<ArgumentNullException>(() => w.Post(null));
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
        [InlineData(true, 1)]
        [InlineData(false, 0)]
        public void Closing_activates_a_live_owner_only(bool alive, int activations)
        {
            var api = new FakeShellWindowApi { OwnerAlive = alive };
            using (var w = Create(api))
            {
                w.RaiseClosed();

                Assert.Equal(activations, api.Activated.Count);
                if (alive) Assert.Equal(OwnerHwnd, api.Activated[0]);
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
    }
}
