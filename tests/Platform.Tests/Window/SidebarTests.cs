using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.platform.window;
using mbi.window.core;
using Oxygen.Tokens;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// W-S6 part 2b (#807): B's content. B1a, the top block, draws the button list's six places in order (#267), each
    /// inactive with its reason, with its words while the sidebar is open and its icons only at 48; B1b lists the product's
    /// groups, elements and pages (#306 -7705789443), a page's row opens the page, and a page's count is a sign at the
    /// row's end (#181 -7741202976). No window is shown.
    /// </summary>
    public partial class WindowPartsTests
    {
        // RebarX's first version as the core's tests hold it (RebarXFirstVersionTests): RebarX > Piles > Bar schedule, with
        // its 3 issues, and Inputs.
        private static WindowContent RebarX(int? issues = 3)
        {
            var schedule = new WindowPage("rebarx.schedule", "Bar schedule") { Count = issues };
            var inputs = new WindowPage("rebarx.inputs", "Inputs");
            var piles = new PageElement("rebarx.piles", "Piles", new[] { schedule, inputs });
            return new WindowContent(new[] { new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new[] { piles }) });
        }

        private static Sidebar SidebarOf(WindowView view) => view.WidthRoot.Sidebar.Controls.OfType<Sidebar>().Single();

        private static WindowView OpenRebarX(TestWindow window, int width, PageBodies bodies)
        {
            var view = new WindowView(window, Dark, new DrawnFrameTests.FakeApi());
            IntPtr unused = window.Handle;
            window.SetContent(view.Root);
            view.Show(RebarX(), bodies, new ShellViewInfo("RebarX", null, "Piles.xlsx"));
            window.ClientSize = new Size(width, 600);
            return view;
        }

        [Fact]
        public void B1a_draws_the_list_s_six_places_in_order_each_inactive_with_its_reason()
        {
            using (var sidebar = new Sidebar(Dark, new ButtonPart("B1a", id => null)))
            {
                ToolStripItem[] items = sidebar.TopBlock.Items.Cast<ToolStripItem>().ToArray();
                Assert.Equal(new[] { "b1a.new", "b1a.search", "b1a.projects", "b1a.artifacts", "b1a.plugins", "b1a.more" },
                    items.Select(item => item.Name));
                Assert.Equal(new[] { "New", "Search", "Projects", "Artifacts", "Plugins", "More" }, items.Select(item => item.AccessibleName));
                Assert.All(items, item => Assert.False(item.Enabled));
                // New to Plugins: their use is not decided (#267). More is decided, and has no item to show yet.
                Assert.All(items.Take(5), item => Assert.Equal(WindowWords.NotDecided, item.AccessibleDescription));
                Assert.Equal(item(items, "b1a.more").AccessibleName + ": " + item(items, "b1a.more").AccessibleDescription,
                    item(items, "b1a.more").ToolTipText);
                Assert.IsType<ToolStripDropDownButton>(item(items, "b1a.more"));
                Assert.All(items, item => Assert.NotNull(item.Image));
            }

            ToolStripItem item(ToolStripItem[] all, string id) => all.Single(i => i.Name == id);
        }

        [Fact]
        public void B1a_shows_its_words_while_open_and_its_icons_only_at_48_where_B1b_is_not_shown()
        {
            using (var sidebar = new Sidebar(Dark, new ButtonPart("B1a", id => null)))
            {
                sidebar.Bounds = new Rectangle(0, 0, 320, 600);
                sidebar.PerformLayout();
                Assert.All(sidebar.TopBlock.Items.Cast<ToolStripItem>(), item =>
                {
                    Assert.Equal(ToolStripItemDisplayStyle.ImageAndText, item.DisplayStyle);
                    Assert.Equal(item.AccessibleName, item.Text);
                    Assert.Equal(new Size(320 - 2 * 8, 32), item.Size);
                });
                Assert.True(sidebar.Pages.Visible);

                sidebar.SetCompact(true);
                sidebar.Bounds = new Rectangle(0, 0, 48, 600);
                sidebar.PerformLayout();
                Assert.All(sidebar.TopBlock.Items.Cast<ToolStripItem>(), item =>
                {
                    Assert.Equal(ToolStripItemDisplayStyle.Image, item.DisplayStyle);
                    Assert.Equal(new Size(32, 32), item.Size);
                    Assert.Equal(8, item.Margin.Left);
                });
                Assert.False(sidebar.Pages.Visible);

                sidebar.SetCompact(false);
                Assert.True(sidebar.Pages.Visible);
                Assert.Equal(ToolStripItemDisplayStyle.ImageAndText, sidebar.TopBlock.Items[0].DisplayStyle);
            }
        }

        // Claude's rows are 32 tall (oxygen#5 -7483940503), at the DPI; the block is as tall as its six rows and its padding.
        [Theory]
        [InlineData(96, 32, 6 * 32 + 16)]
        [InlineData(144, 48, 6 * 48 + 24)]
        [InlineData(192, 64, 6 * 64 + 32)]
        public void The_sidebar_s_rows_are_32_tall_at_the_DPI(int dpi, int row, int block)
        {
            using (var sidebar = new Sidebar(Dark, new ButtonPart("B1a", id => null)))
            {
                sidebar.Bounds = new Rectangle(0, 0, 480, 900);
                sidebar.ApplyDpi(dpi);
                Assert.Equal(row, sidebar.TopBlock.Items[0].Height);
                Assert.Equal(block, sidebar.TopBlock.Height);
                Assert.Equal(row, sidebar.Pages.ItemHeight);
            }
        }

        [Fact]
        public void B1b_lists_each_group_its_elements_and_their_pages_every_group_open()
        {
            using (var tree = new PageTree(Dark))
            {
                tree.Fill(RebarX());
                TreeNode group = Assert.Single(tree.Nodes.Cast<TreeNode>());
                Assert.Equal("RebarX", group.Text);
                Assert.Equal(Dark.MutedForeground, group.ForeColor);
                Assert.NotNull(group.NodeFont);
                TreeNode piles = Assert.Single(group.Nodes.Cast<TreeNode>());
                Assert.Equal("Piles", piles.Text);
                Assert.Equal(new[] { "Bar schedule", "Inputs" }, piles.Nodes.Cast<TreeNode>().Select(node => node.Text));
                Assert.Equal(new[] { "rebarx.schedule", "rebarx.inputs" }, piles.Nodes.Cast<TreeNode>().Select(node => node.Name));
                Assert.True(group.IsExpanded);
                Assert.True(piles.IsExpanded);

                tree.Fill(new WindowContent(new PageGroup[0]));
                Assert.Empty(tree.Nodes);
            }
        }

        // The sign is the page's count, 0 included; a page with none, a group and an element draw none.
        [Fact]
        public void A_page_s_count_is_its_row_s_sign()
        {
            using (var tree = new PageTree(Dark))
            {
                tree.Fill(RebarX(3));
                Assert.Equal("3", PageTree.SignOf(tree.Find("rebarx.schedule")));
                Assert.Null(PageTree.SignOf(tree.Find("rebarx.inputs")));
                Assert.Null(PageTree.SignOf(tree.Find("rebarx")));
                Assert.Null(PageTree.SignOf(tree.Find("rebarx.piles")));
                tree.Fill(RebarX(0));
                Assert.Equal("0", PageTree.SignOf(tree.Find("rebarx.schedule")));
            }
        }

        [Fact]
        public void Picking_a_page_s_row_chooses_the_page_and_showing_the_open_page_does_not()
        {
            using (var tree = new PageTree(Dark))
            {
                IntPtr unused = tree.Handle;
                var chosen = new List<string>();
                tree.PageChosen += chosen.Add;
                tree.Fill(RebarX());

                tree.ShowOpen("rebarx.schedule");
                Assert.Same(tree.Find("rebarx.schedule"), tree.SelectedNode);
                Assert.Empty(chosen);

                tree.SelectedNode = tree.Find("rebarx.inputs");
                tree.SelectedNode = tree.Find("rebarx.piles");
                tree.SelectedNode = tree.Find("rebarx");
                Assert.Equal(new[] { "rebarx.inputs" }, chosen);

                tree.ShowOpen(null);
                Assert.Null(tree.SelectedNode);
            }
        }

        // Windows selects the open page's row again when the tree first gets its handle, as the sidebar first shows; that is
        // not the user's pick.
        [Fact]
        public void The_tree_s_first_handle_does_not_choose_the_open_page_again()
        {
            using (var tree = new PageTree(Dark))
            {
                var chosen = new List<string>();
                tree.PageChosen += chosen.Add;
                tree.Fill(RebarX());
                tree.ShowOpen("rebarx.schedule");

                IntPtr unused = tree.Handle;
                Assert.Same(tree.Find("rebarx.schedule"), tree.SelectedNode);
                Assert.Empty(chosen);
            }
        }

        // B1b's fold glyphs are File Explorer's chevrons, dark in a dark pack, light in a light one; a contrast theme takes
        // Windows' own look back. The look is asked for when the tree first has a handle, then again at each theme.
        [Fact]
        public void B1b_takes_File_Explorer_s_look_in_the_pack_s_mode_and_Windows_own_in_a_contrast_theme()
        {
            var api = new DrawnFrameTests.FakeApi();
            using (var window = new TestWindow())
            using (var view = new WindowView(window, Dark, api))
            {
                IntPtr unused = window.Handle;
                window.SetContent(view.Root);
                view.Show(RebarX(), new PageBodies(), new ShellViewInfo("RebarX", null, "Piles.xlsx"));
                view.ApplyTheme(WindowTheme.From(PackRegistry.ClayLight));
                Assert.Empty(api.ExplorerLooks);

                unused = SidebarOf(view).Pages.Handle;
                Assert.Equal(new[] { "light" }, api.ExplorerLooks);
                view.ApplyTheme(Dark);
                view.ApplyTheme(WindowTheme.Contrast());
                view.ApplyTheme(WindowTheme.From(PackRegistry.ClayLight));
                Assert.Equal(new[] { "light", "dark", "off", "light" }, api.ExplorerLooks);
            }
        }

        // The sidebar's first show over the page is the toggle's press; its tree's first handle must not close it.
        [Fact]
        public void The_sidebar_opened_over_the_page_stays_open_as_its_pages_first_show()
        {
            using (var window = new TestWindow())
            using (WindowView view = OpenRebarX(window, 700, new PageBodies()))
            {
                Assert.False(SidebarOf(view).Pages.IsHandleCreated);
                Top(view).A1.Items[WindowButtons.SidebarToggleId].PerformClick();
                IntPtr unused = SidebarOf(view).Pages.Handle;
                Assert.True(view.WidthRoot.SidebarOverPage);
                Assert.Equal("rebarx.schedule", view.OpenPageId);
            }
        }

        [Fact]
        public void The_window_opens_the_first_page_then_the_page_whose_row_is_picked_making_each_body_once()
        {
            var bodies = new PageBodies();
            using (var window = new TestWindow())
            using (WindowView view = OpenRebarX(window, 1000, bodies))
            {
                PageTree tree = SidebarOf(view).Pages;
                IntPtr unused = tree.Handle;
                Assert.Equal("rebarx.schedule", view.OpenPageId);
                Assert.Same(tree.Find("rebarx.schedule"), tree.SelectedNode);
                Assert.Equal(new[] { "rebarx.schedule" }, bodies.Asked);
                Assert.Equal(new[] { bodies.Made["rebarx.schedule"] }, view.Page.Controls.Cast<Control>());

                tree.SelectedNode = tree.Find("rebarx.inputs");
                Assert.Equal("rebarx.inputs", view.OpenPageId);
                Assert.Equal(new[] { bodies.Made["rebarx.inputs"] }, view.Page.Controls.Cast<Control>());

                tree.SelectedNode = tree.Find("rebarx.schedule");
                Assert.Equal(new[] { "rebarx.schedule", "rebarx.inputs" }, bodies.Asked);
                Assert.Equal(new[] { bodies.Made["rebarx.schedule"] }, view.Page.Controls.Cast<Control>());
            }
            Assert.All(bodies.Made.Values, body => Assert.True(body.IsDisposed));
        }

        // NavigationView closes its overlay pane when an item is picked [NV].
        [Fact]
        public void A_page_picked_in_the_sidebar_over_the_page_closes_it()
        {
            using (var window = new TestWindow())
            using (WindowView view = OpenRebarX(window, 700, new PageBodies()))
            {
                Top(view).A1.Items[WindowButtons.SidebarToggleId].PerformClick();
                Assert.True(view.WidthRoot.SidebarOverPage);
                PageTree tree = SidebarOf(view).Pages;
                IntPtr unused = tree.Handle;
                tree.SelectedNode = tree.Find("rebarx.inputs");
                Assert.False(view.WidthRoot.SidebarOverPage);
                Assert.Equal("rebarx.inputs", view.OpenPageId);
            }
        }

        [Fact]
        public void The_sidebar_shows_its_icons_only_when_the_toggle_turns_it_to_48()
        {
            using (var window = new TestWindow())
            using (WindowView view = OpenRebarX(window, 1000, new PageBodies()))
            {
                Sidebar sidebar = SidebarOf(view);
                view.SidebarCollapse = SidebarCollapse.Icons;
                Assert.False(sidebar.Compact);
                Top(view).A1.Items[WindowButtons.SidebarToggleId].PerformClick();
                Assert.True(view.WidthRoot.SidebarCompact);
                Assert.True(sidebar.Compact);
                Assert.False(sidebar.Pages.Visible);
                Top(view).A1.Items[WindowButtons.SidebarToggleId].PerformClick();
                Assert.False(sidebar.Compact);
            }
        }

        // F6 reaches B through its pages, since B1a's places are all inactive (#824's Takes); at 48 the pages are not
        // shown, so B holds nothing F6 can take. The sidebar stands alone, so no window is shown.
        [Fact]
        public void F6_takes_the_sidebar_by_its_pages()
        {
            using (var sidebar = new Sidebar(Dark, new ButtonPart("B1a", id => null)))
            {
                Assert.Null(WindowView.FirstActing(sidebar.TopBlock));
                // A strip that is a tab stop can be selected: B1a is one only while an item of it acts.
                Assert.False(sidebar.TopBlock.TabStop);
                Assert.True(WindowView.Takes(sidebar));
                sidebar.SetCompact(true);
                Assert.False(WindowView.Takes(sidebar));
            }
        }

        /// <summary>A body per page, made on asking, in the order asked.</summary>
        private sealed class PageBodies : IShellContent
        {
            public readonly List<string> Asked = new List<string>();
            public readonly Dictionary<string, Control> Made = new Dictionary<string, Control>();
            public WindowContent Content => throw new NotSupportedException();
            public Control CreateTabBody(string tabId) => null;

            public System.Threading.Tasks.Task<mbi.platform.validation.FindingSet> ValidateAsync(mbi.platform.editing.WorkbookSnapshot snapshot,
                System.Threading.CancellationToken cancellation) => System.Threading.Tasks.Task.FromResult(mbi.platform.validation.FindingSet.Empty);

            public Control CreatePageBody(string pageId)
            {
                Asked.Add(pageId);
                var body = new Panel { Name = pageId };
                Made[pageId] = body;
                return body;
            }

            public void Dispose()
            {
            }
        }
    }
}
