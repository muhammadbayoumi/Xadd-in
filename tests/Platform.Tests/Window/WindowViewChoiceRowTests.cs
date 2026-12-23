using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.platform.window;
using Oxygen.Tokens;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// The window's choice row for a module (#1299 part c; IShellContext.CreateChoiceRow): made by the view in its colours and
    /// at its DPI, and drawn again when either changes, as its tables and canvases are (WindowViewCanvasTests). Read from the
    /// choices as Windows prints them. No window is shown: handles are made, and nothing is drawn on screen.
    /// </summary>
    public class WindowViewChoiceRowTests
    {
        private static readonly WindowTheme Light = WindowTheme.From(PackRegistry.ClayLight);
        private static readonly WindowTheme Dark = WindowTheme.From(PackRegistry.ClayDark);

        // A view over a window whose handle is made, never shown, with one row put in a form as a body would be.
        private static void With(Action<TestWindow, WindowView, ChoiceRow> act) => Sta.Run(() =>
        {
            using (var window = new TestWindow())
            using (var view = new WindowView(window, Light, new DrawnFrameTests.FakeApi()))
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(800, 400) })
            {
                IntPtr unused = window.Handle;
                window.SetContent(view.Root);
                ChoiceRow row = view.CreateChoiceRow("Pile type");
                row.SetChoices(new[] { new ChoiceRowItem("P1"), new ChoiceRowItem("P2") }, "P1");
                row.Dock = DockStyle.Top;
                form.Controls.Add(row);
                IntPtr made = form.Handle;
                act(window, view, row);
            }
        });

        [Fact]
        public void A_row_takes_the_windows_colours_and_follows_its_theme()
        {
            With((window, view, row) =>
            {
                AssertDrawnIn(Light, row);
                foreach (WindowTheme theme in new[] { Dark, WindowTheme.Contrast(), Light })
                {
                    view.ApplyTheme(theme);
                    AssertDrawnIn(theme, row);
                }
            });
        }

        [Fact]
        public void A_row_follows_the_windows_DPI()
        {
            With((window, view, row) =>
            {
                Assert.Equal(28, row.Buttons[0].Height);
                int width = row.Buttons[0].Width, height = row.Height;

                ChangeDpi(window, 144);

                Assert.Equal(42, row.Buttons[0].Height);
                Assert.True(row.Buttons[0].Width > width, "the choices take their words at the new DPI");
                Assert.True(row.Height > height, "the row takes the height its parts need");
                using (ChoiceRow later = view.CreateChoiceRow("Later"))
                {
                    later.SetChoices(new[] { new ChoiceRowItem("P1") }, "P1");
                    Assert.Equal(42, later.Buttons[0].Height);
                }
            });
        }

        [Fact]
        public void A_disposed_row_leaves_the_view_and_the_view_disposes_the_rest()
        {
            With((window, view, row) =>
            {
                ChoiceRow loose = view.CreateChoiceRow("Loose");
                Assert.Equal(new[] { row, loose }, view.ChoiceRows);
                row.Dispose();
                Assert.Same(loose, Assert.Single(view.ChoiceRows));
                view.Dispose();
                Assert.True(loose.IsDisposed);
                Assert.Empty(view.ChoiceRows);
                Assert.Throws<ObjectDisposedException>(() => view.CreateChoiceRow("After"));
            });
        }

        // The row's ground, and beside P1's words its fill: the raised choice's, which no two of the three themes share.
        private static void AssertDrawnIn(WindowTheme theme, ChoiceRow row)
        {
            Assert.Equal(theme.Choice.Background.ToArgb(), row.BackColor.ToArgb());
            RadioButton chosen = row.Buttons[0];
            using (var picture = new Bitmap(chosen.Width, chosen.Height))
            {
                chosen.DrawToBitmap(picture, new Rectangle(Point.Empty, chosen.Size));
                Assert.Equal(theme.Choice.Raised.ToArgb(), picture.GetPixel(5, chosen.Height / 2).ToArgb());
            }
        }

        private const int WM_DPICHANGED = 0x02E0;

        // Windows' WM_DPICHANGED for this window: the new DPI in wParam's words, the suggested rectangle in lParam.
        private static void ChangeDpi(TestWindow window, int dpi)
        {
            IntPtr rect = Marshal.AllocHGlobal(16);
            try
            {
                Marshal.WriteInt32(rect, 0, 0);
                Marshal.WriteInt32(rect, 4, 0);
                Marshal.WriteInt32(rect, 8, 900);
                Marshal.WriteInt32(rect, 12, 600);
                var m = Message.Create(window.Handle, WM_DPICHANGED, new IntPtr((dpi << 16) | dpi), rect);
                window.Send(ref m);
            }
            finally
            {
                Marshal.FreeHGlobal(rect);
            }
        }

        // A real hidden owner, never shown, as TableViewTests' window.
        private sealed class TestWindow : ShellWindow
        {
            private readonly Form _owner;

            public TestWindow() : this(new Form { ShowInTaskbar = false })
            {
            }

            private TestWindow(Form owner) : base(new Platform.Tests.Hosting.FakeShellWindowApi(), owner.Handle, 600, 400)
            {
                _owner = owner;
            }

            protected override void Dispose(bool disposing)
            {
                base.Dispose(disposing);
                if (disposing) _owner.Dispose();
            }

            protected override void ShowCore(IWin32Window owner)
            {
            }

            public void Send(ref Message m) => WndProc(ref m);
        }
    }
}
