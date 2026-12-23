using System;
using System.Drawing;
using System.Windows.Forms;
using mbi.platform.drawing;
using mbi.platform.hosting;
using mbi.platform.window;
using Oxygen.Tokens;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// The window's link for a module's body (#1439; IShellLinks.CreateLink): the pack's link colour, underlined, following
    /// the theme; read out as a link; with the window's focus ring. No window is shown.
    /// </summary>
    public class LinkLineTests
    {
        private static readonly WindowTheme Light = WindowTheme.From(PackRegistry.ClayLight);
        private static readonly WindowTheme Dark = WindowTheme.From(PackRegistry.ClayDark);

        private static void With(Action<WindowView, LinkLine> act) => Sta.Run(() =>
        {
            using (var window = new TestWindow())
            using (var view = new WindowView(window, Light, new DrawnFrameTests.FakeApi()))
                act(view, view.CreateLink("Not drawn: P&1 (Error)"));
        });

        [Fact]
        public void A_link_is_drawn_in_the_packs_link_colour_underlined_and_follows_the_theme()
        {
            With((view, link) =>
            {
                Assert.Equal(LinkBehavior.AlwaysUnderline, link.LinkBehavior);
                foreach (WindowTheme theme in new[] { Light, Dark, WindowTheme.Contrast(), Light })
                {
                    view.ApplyTheme(theme);
                    Color expected = theme.Drawing.Of(DrawingPalettes.Link);
                    // Pressed or followed before, it keeps the colour: it goes to the same place each time.
                    Assert.Equal(new[] { expected, expected, expected }, new[] { link.LinkColor, link.ActiveLinkColor, link.VisitedLinkColor });
                }
            });
        }

        [Fact]
        public void A_link_is_a_tab_stop_its_whole_text_is_the_link_and_an_ampersand_is_a_letter()
        {
            With((view, link) =>
            {
                Assert.True(link.TabStop);
                Assert.False(link.UseMnemonic);
                Assert.Equal((0, link.Text.Length), (link.LinkArea.Start, link.LinkArea.Length));
                Assert.Equal("Not drawn: P&1 (Error)", link.AccessibilityObject.Name);
            });
        }

        [Fact]
        public void The_focused_link_has_the_windows_ring_and_an_unfocused_one_has_none()
        {
            With((view, link) =>
            {
                using (var form = new Form { ShowInTaskbar = false, Size = new Size(400, 200) })
                using (var other = new TextBox { Top = 60 })
                {
                    form.Controls.Add(link);
                    form.Controls.Add(other);
                    form.Show();
                    // The cues are shown, as after a key (WM_UPDATEUISTATE, UIS_CLEAR, UISF_HIDEFOCUS).
                    SendMessage(form.Handle, 0x0128, (IntPtr)((1 << 16) | 2), IntPtr.Zero);
                    int ring = Light.Focus.ToArgb();

                    link.Focus();
                    Assert.Equal(ring, Corner(link));

                    other.Focus();
                    Assert.NotEqual(ring, Corner(link));
                }
            });
        }

        private static int Corner(Control control)
        {
            using (var bitmap = new Bitmap(control.Width, control.Height))
            {
                control.DrawToBitmap(bitmap, new Rectangle(Point.Empty, control.Size));
                Assert.Equal(bitmap.GetPixel(0, 0), bitmap.GetPixel(control.Width - 1, control.Height - 1));
                return bitmap.GetPixel(0, 0).ToArgb();
            }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [Fact]
        public void A_link_has_words_and_one_let_go_leaves_the_view_working()
        {
            With((view, link) =>
            {
                Assert.Throws<ArgumentException>(() => view.CreateLink(" "));
                link.Dispose();
                view.ApplyTheme(Dark);
            });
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
