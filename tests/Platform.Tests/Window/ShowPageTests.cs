using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.window;
using mbi.window.core;
using Oxygen.Tokens;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// A page the content asks to show (IShellPages.ShowPage, #1438): an expanded side pane gives the page its place back,
    /// and a press in B1b leaves the pane as it is (#1438 round 2 of its review).
    /// </summary>
    public class ShowPageTests
    {
        private static readonly WindowTheme Light = WindowTheme.From(PackRegistry.ClayLight);

        private static readonly mbi.platform.hosting.ShellViewInfo Info = new mbi.platform.hosting.ShellViewInfo("RebarX", null, "Book1");

        private static WindowContent TwoPages() => new WindowContent(
            new[]
            {
                new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new[]
                {
                    new PageElement("rebarx.piles", "Piles", new[]
                    {
                        new WindowPage("rebarx.inputs", "Inputs"),
                        new WindowPage("rebarx.schedule", "Bar schedule"),
                    }),
                }),
            },
            new[] { new SideTab("rebarx.issues", "Issues") });

        [Fact]
        public void The_content_s_page_takes_back_an_expanded_pane_s_place_and_a_sidebar_press_leaves_it()
        {
            using (var window = new TestWindow())
            using (var view = new WindowView(window, Light, new DrawnFrameTests.FakeApi()))
            {
                IntPtr unused = window.Handle;
                window.SetContent(view.Root);
                view.Show(TwoPages(), new Bodies(), Info);
                window.ClientSize = new Size(1100, 600);
                view.OpenTab("rebarx.issues");
                view.WidthRoot.Change(s => s.ToggleExpand());
                Assert.True(view.WidthRoot.Expanded);

                // B1b's own press opens the page and leaves the pane expanded, as before #1438.
                PageTree pages = view.WidthRoot.Sidebar.Controls.OfType<Sidebar>().Single().Pages;
                IntPtr made = pages.Handle;
                pages.SelectedNode = pages.Find("rebarx.schedule");
                Assert.Equal("rebarx.schedule", view.OpenPageId);
                Assert.True(view.WidthRoot.Expanded);

                // The content's ask, such as an Issues row's press, shows the page: the pane gives its place back.
                view.ShowPage("rebarx.inputs");
                Assert.Equal("rebarx.inputs", view.OpenPageId);
                Assert.False(view.WidthRoot.Expanded);

                // A page the content does not hold opens nothing, and leaves the pane as it is.
                view.WidthRoot.Change(s => s.ToggleExpand());
                view.ShowPage("rebarx.nowhere");
                Assert.Equal("rebarx.inputs", view.OpenPageId);
                Assert.True(view.WidthRoot.Expanded);
            }
        }

        private sealed class TestWindow : mbi.platform.hosting.ShellWindow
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
        }

        private sealed class Bodies : mbi.platform.hosting.IShellContent
        {
            public WindowContent Content => throw new NotSupportedException();

            public Control CreateTabBody(string tabId) => new Panel { Name = "body." + tabId };

            public Control CreatePageBody(string pageId) => new Panel { Name = "page." + pageId };

            public System.Threading.Tasks.Task<mbi.platform.validation.FindingSet> ValidateAsync(mbi.platform.editing.WorkbookSnapshot snapshot,
                System.Threading.CancellationToken cancellation) => System.Threading.Tasks.Task.FromResult(mbi.platform.validation.FindingSet.Empty);

            public void Dispose()
            {
            }
        }
    }
}
