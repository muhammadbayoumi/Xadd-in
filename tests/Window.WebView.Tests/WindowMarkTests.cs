using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using mbi.window.webview;
using Xunit;

namespace Window.WebView.Tests
{
    /// <summary>A product's mark in the title bar and on the taskbar (#2473).</summary>
    public class WindowMarkTests
    {
        private static IntPtr IconOf(WebWindow window, int which) => SendMessage(window.Handle, 0x007F, new IntPtr(which), IntPtr.Zero);

        // The size of an icon, and the colour of its solid pixels.
        private static (Size Size, Color Colour) Read(IntPtr handle)
        {
            using (Icon icon = Icon.FromHandle(handle))
            using (Bitmap drawn = icon.ToBitmap())
            {
                Color[] solid = Enumerable.Range(0, drawn.Width * drawn.Height).Select(i => drawn.GetPixel(i % drawn.Width, i / drawn.Width)).Where(c => c.A == 255).ToArray();
                Assert.NotEmpty(solid);
                Assert.Equal(0, drawn.GetPixel(0, 0).A);
                return (drawn.Size, Assert.Single(solid.Distinct()));
            }
        }

        [Theory]
        [InlineData(96)]
        [InlineData(120)]
        [InlineData(192)]
        public void Each_place_has_the_mark_in_its_size_and_colour_and_again_at_a_change(int dpi)
        {
            using (WebWindow window = WebWindowTests.Create(new FakeWindows()))
            {
                Color title = Color.FromArgb(255, 0, 0), taskbar = Color.FromArgb(255, 255, 255);
                Assert.Equal(96, window.Dpi);
                using (var mark = new WindowMark(window, "rebarx", () => title, () => taskbar))
                {
                    Assert.Equal((new Size(16, 16), title), Read(IconOf(window, 0)));
                    Assert.Equal((new Size(32, 32), taskbar), Read(IconOf(window, 1)));

                    taskbar = Color.FromArgb(0, 0, 0);
                    window.DpiTaken += mark.Draw;
                    SendMessage(window.Handle, 0x02E0, new IntPtr((dpi << 16) | dpi), new[] { 0, 0, 1000, 640 });
                    Assert.Equal((new Size(dpi / 6, dpi / 6), title), Read(IconOf(window, 0)));
                    Assert.Equal((new Size(dpi / 3, dpi / 3), taskbar), Read(IconOf(window, 1)));
                }
            }
        }

        [Fact]
        public void A_window_draws_its_mark_again_with_Windows_colours_and_lets_go_of_it_at_its_end()
        {
            WebWindow window = WebWindowTests.Create(new FakeWindows());
            IntPtr plain = IconOf(window, 1);
            window.ShowMark("no such mark");
            Assert.Equal(plain, IconOf(window, 1));

            window.ShowMark("rebarx");
            Assert.Throws<InvalidOperationException>(() => window.ShowMark("rebarx"));
            IntPtr first = IconOf(window, 1);
            Assert.NotEqual(plain, first);
            Assert.Equal(new Size(32, 32), Read(first).Size);
            foreach (int message in new[] { 0x001A, 0x0015 })
            {
                IntPtr before = IconOf(window, 1);
                SendMessage(window.Handle, message, IntPtr.Zero, IntPtr.Zero);
                Assert.NotEqual(before, IconOf(window, 1));
                Assert.False(IsIcon(before));
            }

            IntPtr[] last = { IconOf(window, 0), IconOf(window, 1) };
            Assert.All(last, icon => Assert.True(IsIcon(icon)));
            window.Close();
            Assert.All(last, icon => Assert.False(IsIcon(icon)));
        }

        [Fact]
        public void The_mark_is_white_only_where_Windows_is_dark()
        {
            Assert.Equal(Color.White, WindowMark.OnTaskbar(0));
            Assert.Equal(Color.Black, WindowMark.OnTaskbar(1));
            Assert.Equal(Color.Black, WindowMark.OnTaskbar(null));
        }

        private static bool IsIcon(IntPtr icon) => GetIconInfo(icon, new byte[64]);

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, int[] lParam);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetIconInfo(IntPtr icon, byte[] info);
    }
}
