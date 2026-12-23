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
    /// The window's parts the Issues tab leans on (#1438, round 2 of its review): a page the content asks to show
    /// (IShellPages.ShowPage) takes back an expanded pane's place where a press in B1b does not, and a tab whose count
    /// changes keeps its button, so a keyboard user keeps their place.
    /// </summary>
    public class IssuesWindowTests
    {
        private static readonly WindowTheme Light = WindowTheme.From(PackRegistry.ClayLight);

        private static readonly mbi.platform.hosting.ShellViewInfo Info = new mbi.platform.hosting.ShellViewInfo("RebarX", null, "Book1");

        private static WindowContent TwoPages(params SideTab[] tabs) => new WindowContent(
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
            tabs.Length > 0 ? tabs : new[] { new SideTab("rebarx.issues", "Issues") });

        [Fact]
        public void A_count_that_changes_keeps_its_tab_s_button_and_says_the_new_count()
        {
            var issues = new SideTab("rebarx.issues", "Issues") { Count = 3, CountWords = "1 error, 2 warnings" };
            var bodies = new Bodies();
            using (var window = new TestWindow())
            using (var view = new WindowView(window, Light, new DrawnFrameTests.FakeApi()))
            {
                IntPtr unused = window.Handle;
                window.SetContent(view.Root);
                bodies.Drawn = TwoPages(issues, new SideTab("rebarx.drawing", "Drawing"));
                view.Show(bodies.Drawn, bodies, Info);
                window.ClientSize = new Size(1100, 600);
                view.OpenTab("rebarx.issues");
                TabButton before = view.SidePane.Tabs.Items.OfType<TabButton>().First();
                Assert.Equal("Issues, 1 error, 2 warnings", before.AccessibleName);

                issues.Count = 2;
                issues.CountWords = "2 warnings";
                view.Redraw(Info);
                TabButton after = view.SidePane.Tabs.Items.OfType<TabButton>().First();
                Assert.Same(before, after);
                Assert.Equal("2", after.Sign);
                Assert.Equal("Issues, 2 warnings", after.AccessibleName);
                Assert.True(after.Checked);

                // Four digits are wider than B1b's 24: the box takes the count's own width, so nothing is cut. The count is
                // grouped, as the rows' numbers are (#1438 round 3), the same on every machine (Counts, round 4).
                issues.Count = 1234;
                issues.CountWords = null;
                view.Redraw(Info);
                string grouped = "1,234";
                Assert.Equal(grouped, after.Sign);
                using (var sign = new Font(mbi.platform.drawing.SceneRenderer.LabelTypeface + " Semibold", 12, FontStyle.Regular, GraphicsUnit.Pixel))
                    Assert.True(after.SignBox >= TextRenderer.MeasureText(grouped, sign, Size.Empty, TextFormatFlags.NoPadding).Width);
                Assert.True(after.SignBox > 24);
                // In Segoe UI Semibold, the profile's weight for emphasis, not Bold (D9; #1599's shell read, part 1).
                Font drawn = view.SidePane.SignFont;
                Assert.Equal(mbi.platform.drawing.SceneRenderer.LabelTypeface + " Semibold", drawn.FontFamily.Name);
                Assert.False(drawn.Bold);
                Assert.Equal("Issues, " + grouped, after.AccessibleName);

                // A count that goes keeps the button too: no sign, and the title alone.
                issues.Count = null;
                view.Redraw(Info);
                Assert.Same(before, view.SidePane.Tabs.Items.OfType<TabButton>().First());
                Assert.Null(after.Sign);
                Assert.Equal("Issues", after.AccessibleName);
            }
        }

        [Fact]
        public void The_content_s_page_takes_back_an_expanded_pane_s_place_and_a_sidebar_press_leaves_it()
        {
            using (var window = new TestWindow())
            using (var view = new WindowView(window, Light, new DrawnFrameTests.FakeApi()))
            {
                IntPtr unused = window.Handle;
                window.SetContent(view.Root);
                var bodies = new Bodies();
                bodies.Drawn = TwoPages();
                view.Show(bodies.Drawn, bodies, Info);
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

        // The content's ask is a press of the page's row in B1b (IShellPages.ShowPage): a pick in the sidebar over the page
        // closes it (OnPageChosen), so the ask closes it too, and the cell a press goes to is never under it (WCAG 2.4.11;
        // #1599's shell read, -7976526504, part 4).
        [Fact]
        public void The_content_s_page_closes_the_sidebar_over_the_page_as_a_press_of_its_row_does()
        {
            using (var window = new TestWindow())
            using (var view = new WindowView(window, Light, new DrawnFrameTests.FakeApi()))
            {
                IntPtr unused = window.Handle;
                window.SetContent(view.Root);
                var bodies = new Bodies();
                bodies.Drawn = TwoPages();
                view.Show(bodies.Drawn, bodies, Info);
                window.ClientSize = new Size(700, 600);
                view.WidthRoot.Change(s => s.ToggleSidebar());
                Assert.True(view.WidthRoot.SidebarOverPage);

                view.ShowPage("rebarx.inputs");
                Assert.Equal("rebarx.inputs", view.OpenPageId);
                Assert.False(view.WidthRoot.SidebarOverPage);

                // A page the content does not hold opens nothing, and leaves the sidebar as it is.
                view.WidthRoot.Change(s => s.ToggleSidebar());
                Assert.True(view.WidthRoot.SidebarOverPage);
                view.ShowPage("rebarx.nowhere");
                Assert.True(view.WidthRoot.SidebarOverPage);
            }
        }

        // No findings yet: the list shows its skeleton.
        [Fact]
        public void The_issue_list_s_skeleton_pulses_where_Windows_animates_inside_windows_as_the_page_s_does()
        {
            // The window gives the list its question, which the list asks as it makes its bars, as a page asks for its
            // skeleton (IWindowFrameApi.AnimatesClientArea; #1438 round 5, review A should 1; round 6, review A should 1).
            foreach (bool animates in new[] { true, false })
            {
                using (var window = new TestWindow())
                using (var view = new WindowView(window, Light, new DrawnFrameTests.FakeApi { Animates = animates }))
                using (var form = new Form { ShowInTaskbar = false, Size = new Size(600, 400) })
                {
                    FindingsList list = view.CreateFindingsList(new NoFindings(), null, null);
                    list.Dock = DockStyle.Fill;
                    form.Controls.Add(list);
                    form.Show();
                    Application.DoEvents();
                    Assert.True(list.ShowsSkeleton);
                    Assert.Equal(animates, list.SkeletonPulses);
                }
            }
        }

        private sealed class TestWindow : mbi.platform.hosting.ShellWindow
        {
            public void Send(ref Message m) => WndProc(ref m);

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

        [Fact]
        public void A_theme_and_a_DPI_change_reach_the_window_s_lists()
        {
            using (var window = new TestWindow())
            using (var view = new WindowView(window, Light, new DrawnFrameTests.FakeApi()))
            using (FindingsList list = view.CreateFindingsList(new NoFindings(), null, null))
            {
                IntPtr unused = window.Handle;
                window.SetContent(view.Root);
                WindowTheme dark = WindowTheme.From(PackRegistry.ClayDark);
                Assert.NotEqual(dark.Background.ToArgb(), Light.Background.ToArgb());
                view.ApplyTheme(dark);
                Assert.Equal(dark.Background.ToArgb(), list.BackColor.ToArgb());
                Assert.Equal(dark.Foreground.ToArgb(), list.Grid.DefaultCellStyle.ForeColor.ToArgb());

                int before = list.Dpi;
                IntPtr rect = System.Runtime.InteropServices.Marshal.AllocHGlobal(16);
                try
                {
                    foreach (int i in new[] { 0, 1 }) System.Runtime.InteropServices.Marshal.WriteInt32(rect, i * 4, 0);
                    System.Runtime.InteropServices.Marshal.WriteInt32(rect, 8, 900);
                    System.Runtime.InteropServices.Marshal.WriteInt32(rect, 12, 600);
                    // WM_DPICHANGED, as Windows sends it when the window goes to a screen of another scale.
                    var m = Message.Create(window.Handle, 0x02E0, new IntPtr((192 << 16) | 192), rect);
                    window.Send(ref m);
                }
                finally
                {
                    System.Runtime.InteropServices.Marshal.FreeHGlobal(rect);
                }
                Assert.NotEqual(192, before);
                Assert.Equal(192, list.Dpi);
            }
        }

        private sealed class NoFindings : mbi.platform.validation.IFindingsView
        {
            public mbi.platform.validation.FindingSet Current => mbi.platform.validation.FindingSet.Empty;

            public event EventHandler<mbi.platform.validation.FindingsChanged> Changed { add { } remove { } }
        }

        private sealed class Bodies : mbi.platform.hosting.IShellContent
        {
            // What Redraw reads: the test sets it before it redraws.
            public WindowContent Drawn { get; set; }

            public WindowContent Content => Drawn ?? throw new NotSupportedException();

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
