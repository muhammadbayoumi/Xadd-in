using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using mbi.platform.drawing;
using mbi.platform.hosting;
using mbi.platform.window;
using Oxygen.Tokens;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// The window's drawing canvas for a module (T6a, #1167; IShellContext.CreateCanvas): made by the view in its
    /// drawing palette and at its DPI, and drawn again when either changes, as its tables are (R4, #310). No window is
    /// shown: handles are made, and nothing is drawn on screen.
    /// </summary>
    public class WindowViewCanvasTests
    {
        private static readonly WindowTheme Light = WindowTheme.From(PackRegistry.ClayLight);
        private static readonly WindowTheme Dark = WindowTheme.From(PackRegistry.ClayDark);

        // A view over a window whose handle is made, never shown, with one canvas put in a form as a body would be.
        private static void With(WindowTheme theme, Action<TestWindow, WindowView, DrawingCanvas> act)
        {
            using (var window = new TestWindow())
            using (var view = new WindowView(window, theme, new DrawnFrameTests.FakeApi()))
            {
                IntPtr unused = window.Handle;
                window.SetContent(view.Root);
                DrawingCanvas canvas = view.CreateCanvas("Cage");
                using (var form = new Form { ShowInTaskbar = false, Size = new Size(800, 400) })
                {
                    canvas.Dock = DockStyle.Fill;
                    form.Controls.Add(canvas);
                    IntPtr made = form.Handle;
                    act(window, view, canvas);
                }
            }
        }

        [Fact]
        public void A_canvas_takes_the_windows_palette_and_follows_its_theme()
        {
            With(Light, (window, view, canvas) =>
            {
                AssertSameColours(DrawingPalettes.From(PackRegistry.ClayLight), canvas.Palette);

                // One waiting in no body the window shows, as a table in a page's body not open now.
                using (DrawingCanvas waiting = view.CreateCanvas("Waiting"))
                {
                    view.ApplyTheme(Dark);
                    AssertSameColours(DrawingPalettes.From(PackRegistry.ClayDark), canvas.Palette);
                    AssertSameColours(DrawingPalettes.From(PackRegistry.ClayDark), waiting.Palette);

                    // A canvas made after a change takes the window's palette at once.
                    using (DrawingCanvas later = view.CreateCanvas("Later"))
                        AssertSameColours(DrawingPalettes.From(PackRegistry.ClayDark), later.Palette);

                    view.ApplyTheme(WindowTheme.Contrast());
                    AssertSameColours(DrawingPalettes.Contrast(), canvas.Palette);
                    AssertSameColours(DrawingPalettes.Contrast(), waiting.Palette);
                }
            });
        }

        [Fact]
        public void A_canvas_follows_the_windows_DPI()
        {
            With(Light, (window, view, canvas) =>
            {
                Assert.Equal(96, canvas.Dpi);

                ChangeDpi(window, 144);

                Assert.Equal(144, canvas.Dpi);
                // A canvas made after the change takes the window's DPI at once.
                using (DrawingCanvas later = view.CreateCanvas("Later"))
                    Assert.Equal(144, later.Dpi);
            });
        }

        [Fact]
        public void A_canvas_is_named_by_its_caption()
        {
            With(Light, (window, view, canvas) =>
            {
                Assert.Equal("Cage", canvas.AccessibleName);
                // So assistive technology reads the diagram by that name.
                Assert.Equal("Cage", canvas.AccessibilityObject.Name);
                Assert.Equal("Piles", view.CreateCanvas("Piles").AccessibleName);
            });
        }

        [Fact]
        public void A_disposed_canvas_leaves_the_view()
        {
            With(Light, (window, view, inBody) =>
            {
                DrawingCanvas loose = view.CreateCanvas("Loose");
                Assert.Equal(2, view.Canvases.Count);
                Assert.Contains(inBody, view.Canvases);
                Assert.Contains(loose, view.Canvases);

                // Its body gone, as a page's is at a redraw: the canvas in it goes with it, and the view lets it go.
                inBody.Parent.Dispose();
                Assert.True(inBody.IsDisposed);
                Assert.DoesNotContain(inBody, view.Canvases);

                // One the content disposed itself too.
                loose.Dispose();
                Assert.Empty(view.Canvases);
            });
        }

        [Fact]
        public void The_view_disposes_its_canvases()
        {
            With(Light, (window, view, canvas) =>
            {
                // One the content made and put in no body the view owns: the view is the last to hold it.
                DrawingCanvas loose = view.CreateCanvas("Loose");

                view.Dispose();

                Assert.True(loose.IsDisposed);
                Assert.Empty(view.Canvases);
            });
        }

        [Fact]
        public void CreateCanvas_refuses_a_null_caption()
        {
            With(Light, (window, view, canvas) =>
            {
                Assert.Throws<ArgumentNullException>(() => view.CreateCanvas(null));
                Assert.Same(canvas, Assert.Single(view.Canvases));
            });
        }

        [Fact]
        public void CreateCanvas_after_the_view_is_gone_throws_ObjectDisposedException()
        {
            With(Light, (window, view, canvas) =>
            {
                view.Dispose();

                Assert.Throws<ObjectDisposedException>(() => view.CreateCanvas("After"));
                Assert.Empty(view.Canvases);
            });
        }

        // DrawingPalette has no value equality, and DrawingPalettes.From makes a new one at each call: a palette is
        // compared by its colours, the paper, the ink, the selection, the ring and every role.
        private static void AssertSameColours(DrawingPalette expected, DrawingPalette actual)
        {
            Assert.Equal(expected.Background.ToArgb(), actual.Background.ToArgb());
            Assert.Equal(expected.Ink.ToArgb(), actual.Ink.ToArgb());
            Assert.Equal(expected.Selection.ToArgb(), actual.Selection.ToArgb());
            Assert.Equal(expected.Ring.ToArgb(), actual.Ring.ToArgb());
            foreach (string role in DrawingPalettes.Roles)
                Assert.Equal(expected.Of(role).ToArgb(), actual.Of(role).ToArgb());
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
