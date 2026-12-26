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
    public class WebWindowTests
    {
        internal static WebWindow Create(FakeWindows windows, WindowPlacementRecord saved = null, RecordingLog log = null, IntPtr near = default(IntPtr))
            => WebWindow.Create(windows, windows, log ?? new RecordingLog(), "Title", near, saved);

        [Fact]
        public void It_stands_alone_with_a_taskbar_button()
        {
            using (WebWindow window = Create(new FakeWindows()))
            {
                Assert.Equal("Title", window.Text);
                Assert.True(window.IsHandleCreated);
                Assert.False(window.Visible);
                Assert.True(window.ShowInTaskbar);
                Assert.Equal(IntPtr.Zero, GetWindow(window.Handle, 4)); // GW_OWNER
                Assert.Equal(FormStartPosition.Manual, window.StartPosition);
                Assert.Equal(AutoScaleMode.None, window.AutoScaleMode);
                Assert.Equal(FormBorderStyle.Sizable, window.FormBorderStyle);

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
            Assert.Equal("api", Assert.Throws<ArgumentNullException>(() => WebWindow.Create(null, windows, log, "", IntPtr.Zero, null)).ParamName);
            Assert.Equal("dpiApi", Assert.Throws<ArgumentNullException>(() => WebWindow.Create(windows, null, log, "", IntPtr.Zero, null)).ParamName);
            Assert.Equal("log", Assert.Throws<ArgumentNullException>(() => WebWindow.Create(windows, windows, null, "", IntPtr.Zero, null)).ParamName);
            Assert.Equal("title", Assert.Throws<ArgumentNullException>(() => WebWindow.Create(windows, windows, log, null, IntPtr.Zero, null)).ParamName);
        }

        [Fact]
        public void Everything_is_made_placed_shown_and_read_inside_the_block()
        {
            var windows = new FakeWindows();
            var log = new RecordingLog();
            using (WebWindow window = Create(windows, log: log))
            using (var content = new Panel())
            {
                window.VisibleChanged += (s, e) => windows.Ask("Show");
                content.HandleCreated += (s, e) => windows.Ask("Content");
                Assert.Equal(DpiAwareness.SystemAware, windows.Thread);
                window.Open();
                Assert.Equal(DpiAwareness.SystemAware, windows.Thread);
                window.SetContent(content);
                Assert.Equal(DpiAwareness.SystemAware, windows.Thread);
                Assert.NotNull(window.CapturePlacement());
                Assert.Equal(DpiAwareness.SystemAware, windows.Thread);

                Assert.True(content.IsHandleCreated);
                Assert.Empty(windows.Outside);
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
            }

            Assert.Equal(new[] { "Windows refused the Per Monitor v2 block, so the window can look blurred." }, log.Warnings);
        }

        [Fact]
        public void The_window_and_what_is_put_in_it_are_Per_Monitor_v2()
        {
            using (WebWindow window = WebWindow.Create(NativeShellWindowApi.Instance, NativeDpiApi.Instance, new RecordingLog(), "Title", IntPtr.Zero, null))
            using (var content = new Panel())
            {
                window.Open();
                window.SetContent(content);
                foreach (Control made in new Control[] { window, content })
                    Assert.True(AreDpiAwarenessContextsEqual(GetWindowDpiAwarenessContext(made.Handle), new IntPtr(-4)), made.GetType().Name);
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
                Assert.Equal(new Control[] { second }, window.Controls.Cast<Control>());
                Assert.False(first.IsDisposed);
                window.SetContent(second);
                Assert.Same(window, second.Parent);
                Assert.Throws<ArgumentNullException>(() => window.SetContent(null));
            }
        }

        [Fact]
        public void What_is_posted_runs_on_its_thread_and_is_dropped_once_it_is_closed()
        {
            WebWindow window = Create(new FakeWindows());
            int ran = 0;
            window.Open();
            Assert.True(window.IsUiThread);
            bool other = true;
            var thread = new Thread(() => other = window.IsUiThread);
            thread.Start();
            thread.Join();
            Assert.False(other);
            window.Post(() => ran++);
            Assert.Equal(0, ran);
            Application.DoEvents();
            Assert.Equal(1, ran);
            Assert.Throws<ArgumentNullException>(() => window.Post(null));

            window.Close();
            Assert.True(window.IsDisposed);
            window.Post(() => ran++);
            Application.DoEvents();
            Assert.Equal(1, ran);
        }

        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr window, int which);
        [DllImport("user32.dll")] private static extern IntPtr GetWindowDpiAwarenessContext(IntPtr window);
        [DllImport("user32.dll")] private static extern bool AreDpiAwarenessContextsEqual(IntPtr one, IntPtr other);
    }
}
