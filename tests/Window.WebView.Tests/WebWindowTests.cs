using System;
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
    /// <summary>The web window itself: it stands alone, and everything in it is made Per Monitor v2.</summary>
    public class WebWindowTests
    {
        private const uint GW_OWNER = 4;

        internal static WebWindow Create(FakeWindows windows, WindowPlacementRecord saved = null, RecordingLog log = null, IntPtr near = default(IntPtr)) =>
            WebWindow.Create(windows, windows, log ?? new RecordingLog(), "Title", near, saved);

        [Fact]
        public void It_stands_alone_with_a_taskbar_button()
        {
            using (WebWindow window = Create(new FakeWindows()))
            {
                Assert.Equal("Title", window.Text);
                Assert.True(window.IsHandleCreated);
                Assert.False(window.Visible);
                Assert.True(window.ShowInTaskbar);
                Assert.Equal(IntPtr.Zero, GetWindow(window.Handle, GW_OWNER));
                Assert.Equal(FormStartPosition.Manual, window.StartPosition);
                Assert.Equal(AutoScaleMode.None, window.AutoScaleMode);
                Assert.Equal(FormBorderStyle.Sizable, window.FormBorderStyle);
                Assert.True(window.ControlBox && window.MinimizeBox && window.MaximizeBox);

                window.Open();
                Assert.True(window.Visible);
                Assert.Throws<InvalidOperationException>(() => window.Open());
            }
        }

        [Fact]
        public void Nothing_is_made_without_its_arguments()
        {
            var windows = new FakeWindows();
            var log = new RecordingLog();
            Assert.Equal("api", Assert.Throws<ArgumentNullException>(() => WebWindow.Create(null, windows, log, "Title", IntPtr.Zero, null)).ParamName);
            Assert.Equal("dpiApi", Assert.Throws<ArgumentNullException>(() => WebWindow.Create(windows, null, log, "Title", IntPtr.Zero, null)).ParamName);
            Assert.Equal("log", Assert.Throws<ArgumentNullException>(() => WebWindow.Create(windows, windows, null, "Title", IntPtr.Zero, null)).ParamName);
            Assert.Equal("title", Assert.Throws<ArgumentNullException>(() => WebWindow.Create(windows, windows, log, null, IntPtr.Zero, null)).ParamName);
        }

        [Fact]
        public void Everything_is_made_and_shown_inside_the_block()
        {
            var windows = new FakeWindows();
            var log = new RecordingLog();
            using (WebWindow window = Create(windows, log: log))
            using (var panel = new Panel())
            {
                window.VisibleChanged += (s, e) => windows.Ask("the window is shown");
                panel.HandleCreated += (s, e) => windows.Ask("the panel's handle");
                Assert.Equal(DpiAwareness.SystemAware, windows.Thread);

                window.Open();
                Assert.Equal(DpiAwareness.SystemAware, windows.Thread);

                window.SetContent(panel);
                Assert.Equal(DpiAwareness.SystemAware, windows.Thread);

                Assert.NotNull(window.CapturePlacement());
                Assert.Equal(DpiAwareness.SystemAware, windows.Thread);

                Assert.True(panel.IsHandleCreated);
                Assert.Empty(windows.Outside);

                // A form cannot stand inside another control: the block is left all the same.
                using (var form = new Form())
                    Assert.Throws<ArgumentException>(() => window.SetContent(form));
                Assert.Equal(DpiAwareness.SystemAware, windows.Thread);
                Assert.Empty(log.Warnings);
            }
        }

        [Fact]
        public void A_refused_block_is_logged_once_and_the_window_opens()
        {
            var log = new RecordingLog();
            using (WebWindow window = Create(new FakeWindows { Refuses = true }, log: log))
            {
                window.Open();
                Assert.True(window.Visible);
                Assert.Equal("Windows refused the Per Monitor v2 block, so the window can look blurred.", Assert.Single(log.Warnings));
            }
        }

        [Fact]
        public void The_window_and_what_is_put_in_it_are_Per_Monitor_v2()
        {
            using (WebWindow window = WebWindow.Create(NativeShellWindowApi.Instance, NativeDpiApi.Instance, new RecordingLog(), "Title", IntPtr.Zero, null))
            using (var panel = new Panel())
            {
                window.Open();
                window.SetContent(panel);
                foreach (IntPtr handle in new[] { window.Handle, panel.Handle })
                    Assert.True(AreDpiAwarenessContextsEqual(GetWindowDpiAwarenessContext(handle), new IntPtr(-4)));
            }
        }

        [Fact]
        public void Its_content_fills_it_and_the_old_one_is_left_to_its_owner()
        {
            using (WebWindow window = Create(new FakeWindows()))
            using (var first = new Panel())
            using (var second = new Panel())
            {
                window.SetContent(first);
                Assert.Equal(DockStyle.Fill, first.Dock);

                window.SetContent(second);
                Assert.Same(second, Assert.Single(window.Controls.Cast<Control>()));
                Assert.Equal(DockStyle.Fill, second.Dock);
                Assert.False(first.IsDisposed);

                window.SetContent(second);
                Assert.Same(second, Assert.Single(window.Controls.Cast<Control>()));

                Assert.Throws<ArgumentNullException>(() => window.SetContent(null));
            }
        }

        [Fact]
        public void What_is_posted_runs_on_its_thread_and_is_dropped_once_it_is_closed()
        {
            WebWindow window = Create(new FakeWindows());
            Assert.True(window.IsUiThread);
            // A thread, not a Task: a Task that is waited for can run on the waiting thread itself.
            bool elsewhere = true;
            var other = new Thread(() => elsewhere = window.IsUiThread);
            other.Start();
            other.Join();
            Assert.False(elsewhere);

            int runs = 0;
            window.Post(() => runs++);
            Assert.Equal(0, runs);
            Application.DoEvents();
            Assert.Equal(1, runs);
            Assert.Throws<ArgumentNullException>(() => window.Post(null));

            bool there = false;
            int ran = 0;
            var poster = new Thread(() => window.Post(() =>
            {
                there = window.IsUiThread;
                ran++;
            }));
            poster.Start();
            poster.Join();
            Assert.Equal(0, ran);
            Application.DoEvents();
            Assert.Equal(1, ran);
            Assert.True(there);

            window.Close();
            Assert.True(window.IsDisposed);
            window.Post(() => runs++);
            Application.DoEvents();
            Assert.Equal(1, runs);
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr hwnd, uint command);

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindowDpiAwarenessContext(IntPtr hwnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool AreDpiAwarenessContextsEqual(IntPtr a, IntPtr b);
    }
}
