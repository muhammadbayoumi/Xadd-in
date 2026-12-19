using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.window.core;
using Oxygen.Tokens;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// The window at its minimum, with the drawn frame (#782): the minimum is the content's, 600 x 400 logical pixels
    /// (oxygen#5 -7550606294), so the frame's resize borders come on top of it and the page keeps its floor. No window is
    /// shown: a hidden handle is sized, and Windows holds it at the minimum the window answers.
    /// </summary>
    public class WindowMinimumTests
    {
        private static WindowTheme Dark => WindowTheme.From(PackRegistry.ClayDark);

        // A real hidden owner, never shown: the window's handle is created owned by it, so a made-up handle would fail.
        private sealed class TestWindow : ShellWindow
        {
            private readonly Form _owner;

            public TestWindow(int dpi) : this(new Form { ShowInTaskbar = false }, dpi)
            {
            }

            private TestWindow(Form owner, int dpi)
                : base(new Platform.Tests.Hosting.FakeShellWindowApi { Dpi = dpi }, owner.Handle, WindowSizes.MinimumWidth, WindowSizes.MinimumHeight)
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
        }

        private sealed class NoBodies : IShellContent
        {
            public WindowContent Content => throw new NotSupportedException();
            public Control CreateTabBody(string tabId) => null;
            public Control CreatePageBody(string pageId) => null;
            public Task<FindingSet> ValidateAsync(WorkbookSnapshot snapshot, CancellationToken cancellation) => Task.FromResult(FindingSet.Empty);
            public void Dispose()
            {
            }
        }

        [Theory]
        [InlineData(96)]
        [InlineData(144)]
        public void At_its_minimum_the_window_keeps_the_page_s_floor_beside_the_open_side_pane(int dpi)
        {
            // DrawnFrameTests.FakeApi keeps an 8-pixel resize border off each side and the bottom, as Windows' frame does.
            using (var window = new TestWindow(dpi))
            {
                // In ShellHost's order: the handle first, so the view takes the window's DPI.
                Assert.NotEqual(IntPtr.Zero, window.Handle);
                using (var view = new WindowView(window, Dark, new DrawnFrameTests.FakeApi()))
                {
                    window.Frame = view.Frame;
                    window.SetContent(view.Root);
                    view.Show(new WindowContent(new PageGroup[0]), new NoBodies(), new ShellViewInfo("StationX", null, "Book1"));
                    // A resize asks WM_NCCALCSIZE again, so the drawn frame's borders are the window's; then the smallest.
                    window.Size = new Size(1000, 700);
                    window.Size = new Size(1, 1);
                    view.WidthRoot.Change(share => share.OpenSidePane());

                    // Before #782 the client was the minimum less the frame: 584 x 392 at 96 DPI, and the page 304 wide.
                    Assert.Equal(window.MinimumPixels, window.ClientSize);
                    Assert.True(DpiScale.ToLogical(view.WidthRoot.ClientSize.Width, dpi) >= WindowSizes.MinimumWidth, view.WidthRoot.ClientSize.ToString());
                    Assert.Equal(WindowSizes.MinimumWidth, view.WidthRoot.LogicalWidth);
                    // The side pane at its narrowest beside the page: Visible is false on a hidden window, so its width says.
                    Assert.Equal(DpiScale.ToPixels(WindowSizes.SidePaneNarrowest, dpi), view.WidthRoot.SidePane.Width);
                    // Each part takes its width at the DPI, rounded, and the page the rest: its floor within a pixel (WidthRoot).
                    Assert.True(view.WidthRoot.PageColumn.Width >= DpiScale.ToPixels(WindowSizes.PageFloor, dpi) - 1,
                        view.WidthRoot.PageColumn.Width.ToString());
                    // At the minimum height the page keeps 315 between the top row and the status line
                    // (WindowSizes.MinimumHeight), within a pixel of the two rows' rounding: 67.5 and 60 at 144 DPI.
                    int page = WindowSizes.MinimumHeight - WindowSizes.TopRowHeight - WindowSizes.StatusLineHeight;
                    Assert.True(view.Page.Height >= DpiScale.ToPixels(page, dpi) - 1, view.Page.Height.ToString());
                }
            }
        }
    }
}
