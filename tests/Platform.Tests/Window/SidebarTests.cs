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

        // An element whose pages take the sections given, in order, as the concept lists RebarX's pages under
        // headings (v26; #1096): a section's words for each page, or "-" for a page under none. The pages are
        // A, B, C, ..., and their ids the element's id, a dot and the small letter.
        private static WindowContent InSections(string sections, string elementId = "rebarx.piles")
        {
            string[] of = sections.Split(',');
            var pages = new WindowPage[of.Length];
            for (int i = 0; i < of.Length; i++)
            {
                string letter = ((char)('a' + i)).ToString();
                pages[i] = new WindowPage(elementId + "." + letter, letter.ToUpperInvariant(),
                    section: of[i] == "-" ? null : of[i]);
            }
            return new WindowContent(new[]
            {
                new PageGroup("rebarx", "RebarX", PageGroupKind.Module,
                    new[] { new PageElement(elementId, "Piles", pages) }),
            });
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
            using (var sidebar = new Sidebar(Dark, new ButtonPart("B1a", id => null), new ButtonPart("B2", id => null)))
            {
                ToolStripItem[] items = sidebar.TopBlock.Items.Cast<ToolStripItem>().ToArray();
                Assert.Equal(new[] { "b1a.new", "b1a.search", "b1a.projects", "b1a.artifacts", "b1a.plugins", "b1a.more" },
                    items.Select(item => item.Name));
                Assert.Equal(new[] { "New", "Search", "Projects", "Artifacts", "Plugins", "More" }, items.Select(item => item.AccessibleName));
                Assert.All(items, item => Assert.False(item.Enabled));
                // New to Plugins: their use is not decided (#267). More is decided, and has no item to show yet.
                Assert.All(items.Take(5), item => Assert.Equal(WindowWords.NotDecided, item.AccessibleDescription));
                Assert.Equal(item(items, "b1a.more").AccessibleName + "\n" + item(items, "b1a.more").AccessibleDescription,
                    item(items, "b1a.more").ToolTipText);
                Assert.IsType<ToolStripDropDownButton>(item(items, "b1a.more"));
                Assert.All(items, item => Assert.NotNull(item.Image));
            }

            ToolStripItem item(ToolStripItem[] all, string id) => all.Single(i => i.Name == id);
        }

        [Fact]
        public void B1a_shows_its_words_while_open_and_its_icons_only_at_48_where_B1b_is_not_shown()
        {
            using (var sidebar = new Sidebar(Dark, new ButtonPart("B1a", id => null), new ButtonPart("B2", id => null)))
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
            using (var sidebar = new Sidebar(Dark, new ButtonPart("B1a", id => null), new ButtonPart("B2", id => null)))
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
                // Every row takes the tree's own type, as B1a's places do: no row's font or colour of its own (#1027).
                Assert.Null(group.NodeFont);
                Assert.True(group.ForeColor.IsEmpty);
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

        // The element's rows as B1b lists them, each by what it shows: a page's title, a heading's words after
        // ">", and "|" for a line.
        private static string[] RowsOf(TreeNode element) => element.Nodes.Cast<TreeNode>().Select(node =>
            node.Name.StartsWith("section:", StringComparison.Ordinal) ? ">" + node.Text
                : node.Name.StartsWith("line:", StringComparison.Ordinal) ? "|" : node.Text).ToArray();

        // A heading's or a line's row by its name, as Windows finds a row by its name. PageTree.Find gives neither.
        private static TreeNode RowOf(PageTree tree, string name) => tree.Nodes.Find(name, true).Single();

        // An element's pages in sections, each under a heading before its first page: a, b under Input, c under
        // Output, and d under none, after a line. Sections are told apart by letter and by case; a page under none
        // takes the line only after a page under one; the heading comes again where its section starts again
        // (#1096; the concept, v26).
        [Theory]
        [InlineData("Input,Input,Output,-", ">Input,A,B,>Output,C,|,D")]
        [InlineData("Input,Input", ">Input,A,B")]
        [InlineData("Input,input", ">Input,A,>input,B")]
        [InlineData("Input", ">Input,A")]
        [InlineData("-,-,Input", "A,B,>Input,C")]
        [InlineData("Input,-", ">Input,A,|,B")]
        [InlineData("Input,-,Input", ">Input,A,|,B,>Input,C")]
        [InlineData("-,-", "A,B")]
        [InlineData("-", "A")]
        public void A_section_heading_comes_before_the_first_page_of_each_section(string sections, string rows)
        {
            using (var tree = new PageTree(Dark))
            {
                tree.Fill(InSections(sections));
                Assert.Equal(rows.Split(','), RowsOf(tree.Find("rebarx.piles")));
            }
        }

        // An element whose pages name no section has the rows it had: its pages, and nothing else, in their order
        // (#1096).
        [Fact]
        public void An_element_without_sections_is_listed_as_before()
        {
            using (var tree = new PageTree(Dark))
            {
                tree.Fill(RebarX());
                TreeNode piles = tree.Find("rebarx.piles");
                Assert.Equal(new[] { "Bar schedule", "Inputs" }, RowsOf(piles));
                Assert.All(piles.Nodes.Cast<TreeNode>(), node => Assert.IsType<WindowPage>(node.Tag));
            }
        }

        // A heading's and a line's names are never a page's id: each holds its element and the index of the page
        // it comes before. Their tags are of their own two classes, which hold neither a page nor a group nor
        // an element (#1096).
        [Fact]
        public void A_heading_and_a_line_are_named_for_their_element_and_the_page_they_come_before()
        {
            using (var tree = new PageTree(Dark))
            {
                tree.Fill(InSections("Input,Input,Output,-"));
                TreeNode[] rows = tree.Find("rebarx.piles").Nodes.Cast<TreeNode>().ToArray();
                Assert.Equal(new[] { "Input", "A", "B", "Output", "C", "", "D" }, rows.Select(node => node.Text));
                Assert.Equal(new[] { "section:rebarx.piles:0", "rebarx.piles.a", "rebarx.piles.b",
                                 "section:rebarx.piles:2", "rebarx.piles.c", "line:rebarx.piles:3", "rebarx.piles.d" },
                    rows.Select(node => node.Name));
                // The two classes are PageTree's own and private to it.
                var hidden = System.Reflection.BindingFlags.NonPublic;
                Assert.Equal(typeof(PageTree).GetNestedType("SectionHeading", hidden), rows[0].Tag.GetType());
                Assert.Equal(typeof(PageTree).GetNestedType("SectionHeading", hidden), rows[3].Tag.GetType());
                Assert.Equal(typeof(PageTree).GetNestedType("SectionLine", hidden), rows[5].Tag.GetType());
            }
        }

        // A heading and a line open nothing: a click anywhere on either, and Enter or Space on either as the
        // selected row, raise no PageChosen. The pages round them open as before (#1096).
        [Fact]
        public void A_heading_and_a_line_open_nothing()
        {
            using (var tree = new PageTree(Dark) { Size = new Size(320, 300) })
            {
                IntPtr unused = tree.Handle;
                var chosen = new List<string>();
                tree.PageChosen += chosen.Add;
                tree.Fill(InSections("Input,Input,Output,-"));
                TreeNode[] inert = { RowOf(tree, "section:rebarx.piles:0"), RowOf(tree, "section:rebarx.piles:2"),
                                     RowOf(tree, "line:rebarx.piles:3") };
                foreach (TreeNode row in inert)
                {
                    Click(tree, row, new Point(12, row.Bounds.Top + 4));
                    Click(tree, row, new Point(tree.ClientSize.Width - 12, row.Bounds.Top + 4));
                    tree.SelectedNode = row;
                    Press(tree, Keys.Enter);
                    Press(tree, Keys.Space);
                    Assert.Same(row, tree.SelectedNode);
                }
                Assert.Empty(chosen);

                TreeNode page = tree.Find("rebarx.piles.c");
                Click(tree, page, new Point(12, page.Bounds.Top + 4));
                Assert.Equal(new[] { "rebarx.piles.c" }, chosen);
            }
        }

        // A heading and a line have no sign and no icon, and Find gives none of them: every page's id finds its
        // page's row, and a heading's or a line's own name, which no page carries here, finds nothing (#1096).
        [Fact]
        public void A_heading_and_a_line_have_no_sign_and_are_not_found_by_a_page_id()
        {
            WindowContent content = InSections("Input,Input,Output,-");
            using (var tree = new PageTree(Dark))
            {
                tree.Fill(content);
                TreeNode[] inert = { RowOf(tree, "section:rebarx.piles:0"), RowOf(tree, "section:rebarx.piles:2"),
                                     RowOf(tree, "line:rebarx.piles:3") };
                Assert.All(inert, row => Assert.Null(PageTree.SignOf(row)));
                Assert.All(inert, row => Assert.Null(PageTree.GlyphOf(row)));
                foreach (WindowPage page in content.Groups[0].Elements[0].Pages)
                    Assert.Same(page, tree.Find(page.Id)?.Tag);
                Assert.Null(tree.Find("section:rebarx.piles:0"));
                Assert.Null(tree.Find("line:rebarx.piles:3"));
            }
        }

        // A page may carry the name a heading takes, "section:" and its element and its index: the heading and such
        // a page then share one name. The page's own row is the one found, and the one marked as the open page's;
        // the heading is neither (#1096).
        [Fact]
        public void A_page_whose_id_is_shaped_like_a_heading_s_name_keeps_its_own_row()
        {
            var first = new WindowPage("rebarx.piles.a", "A", section: "Input");
            var shaped = new WindowPage("section:rebarx.piles:0", "A", section: "Input");
            var content = new WindowContent(new[]
            {
                new PageGroup("rebarx", "RebarX", PageGroupKind.Module,
                    new[] { new PageElement("rebarx.piles", "Piles", new[] { first, shaped }) }),
            });
            using (var tree = new PageTree(Dark) { Size = new Size(320, 300) })
            {
                IntPtr unused = tree.Handle;
                tree.Fill(content);
                TreeNode[] named = tree.Nodes.Find(shaped.Id, true);
                Assert.Equal(2, named.Length);
                Assert.Same(named[1], tree.Find(shaped.Id));
                tree.ShowOpen(shaped.Id);
                Assert.Same(named[1], tree.SelectedNode);
                Assert.False(tree.IsOpenRow(named[0]));
                Assert.True(tree.IsOpenRow(named[1]));
            }
        }

        // A heading takes its group row's font and colour, as its group row is drawn: with the tree's own type
        // and colours, and none of its own (#1027; #1096).
        [Fact]
        public void A_heading_takes_the_group_rows_font_and_colour()
        {
            using (var tree = new PageTree(Dark))
            {
                tree.Fill(InSections("Input,-,Output"));
                TreeNode group = tree.Find("rebarx");
                TreeNode[] headings = { RowOf(tree, "section:rebarx.piles:0"), RowOf(tree, "section:rebarx.piles:2") };
                Assert.All(headings, heading => Assert.Equal(group.NodeFont, heading.NodeFont));
                Assert.All(headings, heading => Assert.Equal(group.ForeColor, heading.ForeColor));
                // What the group's row takes today: a row shows the tree's own by having none of its own.
                Assert.Null(group.NodeFont);
                Assert.True(group.ForeColor.IsEmpty);
            }
        }

        // A line row is the ground and one line, and nothing else: 1 logical pixel high at the tree's DPI, in the
        // border colour, across the row at its vertical middle. Under the pointer, and with the focus ring asked
        // for, it draws the same (#1096).
        [Theory]
        [InlineData(96, 15, 1)]
        [InlineData(144, 23, 2)]
        [InlineData(192, 31, 2)]
        public void A_line_is_drawn_one_logical_pixel_high_across_the_row_and_nothing_else(int dpi, int top, int height)
        {
            // The line must show on the ground for the rest to mean anything.
            Assert.NotEqual(Dark.Background.ToArgb(), Dark.Border.ToArgb());
            using (PageTree tree = TreeOf(Dark, dpi, InSections("Input,-")))
            {
                // Tall enough that no scrollbar narrows the rows at 192 DPI (six rows of 64 px overflow 300).
                tree.Size = new Size(320, 1000);
                TreeNode separator = RowOf(tree, "line:rebarx.piles:1");
                var row = new Rectangle(0, 0, 320, tree.ItemHeight);
                Assert.Equal(new Rectangle(0, top, 320, height), tree.LineBox(row));
                foreach (bool hot in new[] { false, true })
                    foreach (bool ring in new[] { false, true })
                    {
                        tree.SetHot(hot ? separator : null);
                        using (Bitmap drawn = DrawRowOf(tree, separator, ring))
                        {
                            Rectangle band = new Rectangle(0, top, 320, height);
                            Assert.True(AllAre(drawn, band, Dark.Border));
                            Assert.True(AllAre(drawn, Rectangle.FromLTRB(0, 0, 320, top), Dark.Background));
                            Rectangle below = Rectangle.FromLTRB(0, top + height, 320, drawn.Height);
                            Assert.True(AllAre(drawn, below, Dark.Background));
                        }
                    }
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

        // B1b takes File Explorer's look for its scroll bar, dark in a dark pack, light in a light one (its rows are the
        // window's own, #1027); a contrast theme takes Windows' own look back. The look is asked for when the tree first has a handle, then again at each theme.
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
                Assert.Equal(new[] { bodies.Made["rebarx.schedule"] }, view.PageContent.Controls.Cast<Control>());

                tree.SelectedNode = tree.Find("rebarx.inputs");
                Assert.Equal("rebarx.inputs", view.OpenPageId);
                Assert.Equal(new[] { bodies.Made["rebarx.inputs"] }, view.PageContent.Controls.Cast<Control>());

                tree.SelectedNode = tree.Find("rebarx.schedule");
                Assert.Equal(new[] { "rebarx.schedule", "rebarx.inputs" }, bodies.Asked);
                Assert.Equal(new[] { bodies.Made["rebarx.schedule"] }, view.PageContent.Controls.Cast<Control>());
            }
            Assert.All(bodies.Made.Values, body => Assert.True(body.IsDisposed));
        }

        [Fact]
        public void Returning_to_an_initially_empty_page_attaches_its_body_in_the_window_dpi_context()
        {
            var dpi = new AlertCardTests.FakeDpiApi();
            var content = RebarX();
            WindowPage page = content.Page("rebarx.inputs");
            page.State = PageState.Empty;
            var bodies = new PageBodies { Drawn = content };
            var contexts = new List<IntPtr>();
            bodies.Making = body =>
            {
                if (body.Name != page.Id) return;
                contexts.Add(dpi.Sets.LastOrDefault());
                body.ParentChanged += (s, e) =>
                {
                    if (body.Parent != null) contexts.Add(dpi.Sets.LastOrDefault());
                };
            };
            using (var window = new TestWindow())
            using (var view = new WindowView(window, Dark, new DrawnFrameTests.FakeApi(), dpiApi: dpi))
            {
                IntPtr unused = window.Handle;
                window.SetContent(view.Root);
                view.Show(content, bodies, new ShellViewInfo("RebarX", null, "Piles.xlsx"));
                PageTree tree = SidebarOf(view).Pages;
                unused = tree.Handle;
                tree.SelectedNode = tree.Find(page.Id);
                Assert.DoesNotContain(page.Id, bodies.Asked);
                tree.SelectedNode = tree.Find("rebarx.schedule");
                page.State = PageState.Content;
                tree.SelectedNode = tree.Find(page.Id);
                Assert.Same(view.PageContent, bodies.Made[page.Id].Parent);
                Assert.Equal(new[] { AlertCardTests.FakeDpiApi.PerMonitorV2, AlertCardTests.FakeDpiApi.PerMonitorV2 }, contexts);
                Assert.Equal(AlertCardTests.FakeDpiApi.Old, dpi.Sets.Last());
            }
        }

        [Fact]
        public void Redrawing_an_initially_empty_page_makes_its_body_once_when_it_can_be_shown()
        {
            var content = RebarX();
            WindowPage page = content.Page("rebarx.schedule");
            page.State = PageState.Empty;
            var bodies = new PageBodies { Drawn = content };
            var info = new ShellViewInfo("RebarX", null, "Piles.xlsx");
            using (var window = new TestWindow())
            using (var view = new WindowView(window, Dark, new DrawnFrameTests.FakeApi()))
            {
                IntPtr unused = window.Handle;
                window.SetContent(view.Root);
                view.Show(content, bodies, info);
                view.Redraw(info);
                Assert.Empty(bodies.Asked);
                page.State = PageState.Content;
                view.Redraw(info);
                Control body = bodies.Made[page.Id];
                Assert.Same(view.PageContent, body.Parent);
                page.State = PageState.Empty;
                view.Redraw(info);
                Assert.Null(body.Parent);
                page.State = PageState.Content;
                view.Redraw(info);
                Assert.Same(view.PageContent, body.Parent);
                Assert.Equal(new[] { page.Id }, bodies.Asked);
            }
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
            using (var sidebar = new Sidebar(Dark, new ButtonPart("B1a", id => null), new ButtonPart("B2", id => null)))
            {
                Assert.Null(WindowView.FirstActing(sidebar.TopBlock));
                // A strip that is a tab stop can be selected: B1a is one only while an item of it acts.
                Assert.False(sidebar.TopBlock.TabStop);
                Assert.True(WindowView.Takes(sidebar));
                sidebar.SetCompact(true);
                Assert.False(WindowView.Takes(sidebar));
            }
        }

        private const int WM_KEYDOWN = 0x0100;

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);

        // A key as Windows sends it to the tree: its own WM_KEYDOWN, so the tree moves its selection as it does for a user.
        private static void Press(PageTree tree, Keys key) => SendMessage(tree.Handle, WM_KEYDOWN, (IntPtr)(int)key, IntPtr.Zero);

        // The arrow keys move through the rows and open nothing; Enter or Space opens the selected page [NV] (#872's gate,
        // architecture MUST-1).
        [Fact]
        public void The_arrow_keys_move_through_the_pages_without_opening_them_and_Enter_or_Space_opens_one()
        {
            using (var tree = new PageTree(Dark))
            {
                IntPtr unused = tree.Handle;
                var chosen = new List<string>();
                tree.PageChosen += chosen.Add;
                tree.Fill(RebarX());
                tree.ShowOpen("rebarx.schedule");

                Press(tree, Keys.Down);
                Assert.Same(tree.Find("rebarx.inputs"), tree.SelectedNode);
                Press(tree, Keys.Up);
                Press(tree, Keys.Up);
                Assert.Same(tree.Find("rebarx.piles"), tree.SelectedNode);
                Assert.Empty(chosen);

                // Enter on a parent's row folds it and opens nothing; Enter again unfolds it (#1027).
                Press(tree, Keys.Enter);
                Assert.False(tree.Find("rebarx.piles").IsExpanded);
                Press(tree, Keys.Enter);
                Assert.True(tree.Find("rebarx.piles").IsExpanded);
                Assert.Empty(chosen);
                Press(tree, Keys.Down);
                Press(tree, Keys.Down);
                Press(tree, Keys.Enter);
                Assert.Equal(new[] { "rebarx.inputs" }, chosen);

                tree.ShowOpen("rebarx.inputs");
                Press(tree, Keys.Up);
                Press(tree, Keys.Space);
                Assert.Equal(new[] { "rebarx.inputs", "rebarx.schedule" }, chosen);
            }
        }

        [Fact]
        public void Over_the_page_the_arrow_keys_leave_the_sidebar_open_and_Enter_opens_the_page_and_closes_it()
        {
            var bodies = new PageBodies();
            using (var window = new TestWindow())
            using (WindowView view = OpenRebarX(window, 700, bodies))
            {
                Top(view).A1.Items[WindowButtons.SidebarToggleId].PerformClick();
                PageTree tree = SidebarOf(view).Pages;
                Press(tree, Keys.Down);
                Assert.True(view.WidthRoot.SidebarOverPage);
                Assert.Equal("rebarx.schedule", view.OpenPageId);
                Assert.Equal(new[] { "rebarx.schedule" }, bodies.Asked);

                Press(tree, Keys.Enter);
                Assert.False(view.WidthRoot.SidebarOverPage);
                Assert.Equal("rebarx.inputs", view.OpenPageId);
            }
        }

        // The open page keeps its mark wherever the selection goes, and leaving the tree puts the selection back on it
        // (#872's gate, SHOULD-2 of quality and architecture).
        [Fact]
        public void The_open_page_stays_marked_where_the_selection_goes_and_the_selection_returns_to_it_on_leaving()
        {
            using (var tree = new PageTree(Dark))
            {
                IntPtr unused = tree.Handle;
                tree.Fill(RebarX());
                tree.ShowOpen("rebarx.schedule");

                tree.SelectedNode = tree.Find("rebarx");
                Assert.True(tree.IsOpenRow(tree.Find("rebarx.schedule")));
                Assert.False(tree.IsOpenRow(tree.Find("rebarx")));
                Press(tree, Keys.Down);
                Press(tree, Keys.Down);
                Press(tree, Keys.Down);
                Assert.Same(tree.Find("rebarx.inputs"), tree.SelectedNode);
                Assert.True(tree.IsOpenRow(tree.Find("rebarx.schedule")));
                Assert.False(tree.IsOpenRow(tree.Find("rebarx.inputs")));

                typeof(Control).GetMethod("OnLeave", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    .Invoke(tree, new object[] { EventArgs.Empty });
                Assert.Same(tree.Find("rebarx.schedule"), tree.SelectedNode);
            }
        }

        // A redraw reads the content again (IShellView.Redraw): a count changed and a page added show, a page gone lets its
        // body go, and the open page stays open while the content holds it (#872's gate, architecture SHOULD-2).
        [Fact]
        public void A_redraw_reads_the_pages_again_keeping_the_open_page_while_the_content_holds_it()
        {
            var bodies = new PageBodies();
            using (var window = new TestWindow())
            using (WindowView view = OpenRebarX(window, 1000, bodies))
            {
                PageTree tree = SidebarOf(view).Pages;
                IntPtr unused = tree.Handle;
                tree.SelectedNode = tree.Find("rebarx.inputs");
                Control inputs = bodies.Made["rebarx.inputs"];
                Control schedule = bodies.Made["rebarx.schedule"];
                var info = new ShellViewInfo("RebarX", null, "Piles.xlsx");

                var cages = new WindowPage("rebarx.cages", "Cages");
                bodies.Drawn = new WindowContent(new[]
                {
                    new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new[]
                    {
                        new PageElement("rebarx.piles", "Piles", new[] { new WindowPage("rebarx.inputs", "Inputs"), cages }),
                    }),
                });
                view.Redraw(info);
                Assert.Equal("rebarx.inputs", view.OpenPageId);
                Assert.Same(tree.Find("rebarx.inputs"), tree.SelectedNode);
                Assert.NotNull(tree.Find("rebarx.cages"));
                Assert.Null(tree.Find("rebarx.schedule"));
                Assert.True(schedule.IsDisposed);
                Assert.False(inputs.IsDisposed);
                Assert.Equal(new[] { inputs }, view.PageContent.Controls.Cast<Control>());

                bodies.Drawn = RebarX(issues: 5);
                view.Redraw(info);
                Assert.Equal("rebarx.inputs", view.OpenPageId);
                Assert.Equal("5", PageTree.SignOf(tree.Find("rebarx.schedule")));

                bodies.Drawn = new WindowContent(new[]
                {
                    new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new[]
                    {
                        new PageElement("rebarx.piles", "Piles", new[] { cages }),
                    }),
                });
                view.Redraw(info);
                Assert.Equal("rebarx.cages", view.OpenPageId);
                Assert.True(inputs.IsDisposed);
                Assert.Same(tree.Find("rebarx.cages"), tree.SelectedNode);

                bodies.Drawn = new WindowContent(new PageGroup[0]);
                view.Redraw(info);
                Assert.Null(view.OpenPageId);
                Assert.Empty(view.PageContent.Controls);
                Assert.Null(tree.SelectedNode);
            }
        }

        // A theme reaches B: its ground, B1a's strip and icons, and B1b's rows and group labels (#872's gate, tests SHOULD-2).
        [Fact]
        public void A_theme_change_draws_the_sidebar_in_the_new_colours()
        {
            using (var window = new TestWindow())
            using (WindowView view = OpenRebarX(window, 1000, new PageBodies()))
            {
                Sidebar sidebar = SidebarOf(view);
                Image before = sidebar.TopBlock.Items[0].Image;
                WindowTheme light = WindowTheme.From(PackRegistry.ClayLight);
                view.ApplyTheme(light);

                Assert.Equal(light.Background, sidebar.BackColor);
                Assert.Equal(light.Background, sidebar.TopBlock.BackColor);
                Assert.Equal(light.Background, sidebar.Pages.BackColor);
                Assert.Equal(light.Foreground, sidebar.Pages.ForeColor);

                Assert.NotSame(before, sidebar.TopBlock.Items[0].Image);
                Assert.Equal(light.Hover, sidebar.Pages.RowFill(true, false));
                // B1a's strip is drawn by a renderer in the new colours: its pressed and hovered places take the new hover.
                Assert.Equal(light.Hover, ((ToolStripProfessionalRenderer)sidebar.TopBlock.Renderer).ColorTable.ButtonSelectedHighlight);
            }
        }

        // What OnDrawNode draws, by its rules, at the DPI: the fill across the row less B1a's 8 inset on both sides, the icon
        // column and the chevron 8 in from the fill's ends, and the sign in a 24-wide box 4 from the fill's end (#872's
        // gate, tests SHOULD-3; #1027).
        [Theory]
        [InlineData(96, 8, 304, 16, 304, 16, 284, 24)]
        [InlineData(144, 12, 296, 24, 296, 24, 266, 36)]
        public void A_row_s_parts_sit_where_B1a_s_do(int dpi, int fillLeft, int fillWidth, int iconLeft, int chevronRight, int icon,
            int signLeft, int signWidth)
        {
            using (var tree = new PageTree(Dark))
            {
                tree.ApplyDpi(dpi);
                var row = new Rectangle(0, 64, 320, DpiScale.ToPixels(PageTree.RowHeight, dpi));
                Assert.Equal(new Rectangle(fillLeft, 64, fillWidth, row.Height), tree.FillBox(row));
                Rectangle iconBox = tree.IconBox(row);
                Assert.Equal(iconLeft, iconBox.Left);
                Assert.Equal(new Size(icon, icon), iconBox.Size);
                Assert.Equal(64 + (row.Height - icon) / 2, iconBox.Top);
                Assert.Equal(chevronRight, tree.ChevronBox(row).Right);
                Assert.Equal(new Rectangle(signLeft, 64, signWidth, row.Height), tree.SignBox(row));
            }
        }

        // The open page's row and the row under the pointer take the window's hover fill, as B1a's places do; selection
        // and focus never paint Windows' highlight (the owner's finding, #1027), in a pack and in a contrast theme alike.
        [Fact]
        public void A_row_is_filled_only_when_it_is_the_open_page_s_or_under_the_pointer()
        {
            foreach (WindowTheme theme in new[] { Dark, WindowTheme.From(PackRegistry.ClayLight), WindowTheme.Contrast() })
                using (var tree = new PageTree(theme))
                {
                    Assert.Equal(theme.Hover, tree.RowFill(true, false));
                    Assert.Equal(theme.Hover, tree.RowFill(false, true));
                    Assert.Equal(theme.Hover, tree.RowFill(true, true));
                    Assert.Null(tree.RowFill(false, false));
                }
        }

        // A click already folds a parent row, so the tree answers the reflected NM_DBLCLK with 1 and Windows skips its own
        // toggle: a double-click folds once, not twice back to where it was (#1038's gate, code quality SHOULD-1).
        [Theory]
        [InlineData(-3, 1)]  // NM_DBLCLK: handled, default toggle skipped
        [InlineData(-2, 0)]  // NM_CLICK: passed on
        public void A_double_click_notice_is_answered_so_Windows_does_not_toggle_again(int code, int expected)
        {
            IntPtr header = System.Runtime.InteropServices.Marshal.AllocHGlobal(3 * IntPtr.Size);
            try
            {
                System.Runtime.InteropServices.Marshal.WriteIntPtr(header, 0, IntPtr.Zero);
                System.Runtime.InteropServices.Marshal.WriteIntPtr(header, IntPtr.Size, IntPtr.Zero);
                System.Runtime.InteropServices.Marshal.WriteInt32(header, 2 * IntPtr.Size, code);
                var m = Message.Create(IntPtr.Zero, 0x2000 + 0x004E, IntPtr.Zero, header);
                Assert.Equal(expected == 1, PageTree.IsDoubleClickNotice(m));
                if (expected == 1)
                    using (var tree = new PageTree(Dark))
                    {
                        // Only the handled notice is sent: a passed-on one would reach the native tree, which no test creates.
                        var args = new object[] { m };
                        typeof(PageTree).GetMethod("WndProc", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                            .Invoke(tree, args);
                        Assert.Equal((IntPtr)1, ((Message)args[0]).Result);
                    }
            }
            finally { System.Runtime.InteropServices.Marshal.FreeHGlobal(header); }
        }

        // B1b's focus ring is B1a's: only on the selected row while the tree has the focus and Windows shows focus cues.
        [Fact]
        public void The_focus_ring_shows_only_on_the_selected_row_while_focused_with_cues()
        {
            foreach (bool selected in new[] { false, true })
                foreach (bool focused in new[] { false, true })
                    foreach (bool cues in new[] { false, true })
                        Assert.Equal(selected && focused && cues, PageTree.ShowsRing(selected, focused, cues));
        }

        private static Bitmap DrawRowOf(PageTree tree, TreeNode node, bool ring, int width = 320)
        {
            var bitmap = new Bitmap(width, tree.ItemHeight);
            using (Graphics g = Graphics.FromImage(bitmap)) tree.DrawRow(g, node, 0, ring);
            return bitmap;
        }

        private static PageTree TreeOf(WindowTheme theme, int dpi, WindowContent content)
        {
            var tree = new PageTree(theme);
            tree.ApplyDpi(dpi);
            tree.Size = new Size(320, 300);
            tree.Fill(content);
            return tree;
        }

        private static bool AllAre(Bitmap bitmap, Rectangle box, Color colour)
        {
            for (int x = box.Left; x < box.Right; x++)
                for (int y = box.Top; y < box.Bottom; y++)
                    if (bitmap.GetPixel(x, y).ToArgb() != colour.ToArgb()) return false;
            return true;
        }

        // The ring is B1a's: 2 DIP in the pack's ring role, inset round the fill's box, and never Windows' highlight in a
        // pack (#1027; #1038's gate, tests MUST-1). Without the ring the box's edge is the ground.
        [Theory]
        [InlineData(96)]
        [InlineData(144)]
        public void The_focus_ring_is_drawn_2_DIP_in_the_ring_colour_round_the_fill(int dpi)
        {
            foreach (WindowTheme theme in new[] { Dark, WindowTheme.From(PackRegistry.ClayLight), WindowTheme.Contrast() })
                using (PageTree tree = TreeOf(theme, dpi, RebarX()))
                {
                    TreeNode node = tree.Find("rebarx.inputs");
                    Rectangle box = tree.FillBox(new Rectangle(0, 0, 320, tree.ItemHeight));
                    int width = Math.Max(1, DpiScale.ToPixels(2, dpi));
                    int middle = tree.ItemHeight / 2;
                    using (Bitmap ringed = DrawRowOf(tree, node, true))
                    {
                        Assert.Equal(theme.Focus.ToArgb(), ringed.GetPixel(box.Left, middle).ToArgb());
                        Assert.Equal(theme.Focus.ToArgb(), ringed.GetPixel(box.Left + width - 1, middle).ToArgb());
                        Assert.Equal(theme.Background.ToArgb(), ringed.GetPixel(box.Left + width, middle).ToArgb());
                        Assert.Equal(theme.Focus.ToArgb(), ringed.GetPixel(box.Left + 4 * width, box.Top).ToArgb());
                        Assert.True(AllAre(ringed, new Rectangle(0, 0, box.Left, tree.ItemHeight), theme.Background));
                        if (theme.Focus.ToArgb() != SystemColors.Highlight.ToArgb())
                            for (int x = 0; x < ringed.Width; x++)
                                for (int y = 0; y < ringed.Height; y++)
                                    Assert.NotEqual(SystemColors.Highlight.ToArgb(), ringed.GetPixel(x, y).ToArgb());
                    }
                    using (Bitmap plain = DrawRowOf(tree, node, false))
                    {
                        Assert.Equal(theme.Background.ToArgb(), plain.GetPixel(box.Left, middle).ToArgb());
                        Assert.Equal(theme.Background.ToArgb(), plain.GetPixel(box.Left + 4 * width, box.Top).ToArgb());
                    }
                }
        }

        private static WindowContent RebarXWithMark(string glyph)
        {
            var inputs = new WindowPage("rebarx.inputs", "Inputs");
            var piles = new PageElement("rebarx.piles", "Piles", new[] { inputs });
            return new WindowContent(new[] { new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new[] { piles }, glyph) });
        }

        // A group's mark is drawn in the icon column; a group with none, or with a name the window has no icon for, leaves
        // the column empty (#1027; #1038's gate, tests SHOULD-2).
        [Theory]
        [InlineData(96)]
        [InlineData(144)]
        public void A_group_s_mark_is_drawn_in_the_icon_column_and_an_unknown_one_is_not(int dpi)
        {
            foreach (string glyph in new[] { "rebarx", null, "no-such-icon" })
                using (PageTree tree = TreeOf(Dark, dpi, RebarXWithMark(glyph)))
                {
                    TreeNode group = tree.Find("rebarx");
                    Assert.Equal(glyph == "rebarx" ? "rebarx" : null, PageTree.GlyphOf(group));
                    Rectangle column = tree.IconBox(new Rectangle(0, 0, 320, tree.ItemHeight));
                    using (Bitmap row = DrawRowOf(tree, group, false))
                        Assert.Equal(glyph != "rebarx", AllAre(row, column, Dark.Background));
                }
        }

        private static Bitmap Reference(string icon, WindowTheme theme, int dpi, Size size)
        {
            var bitmap = new Bitmap(size.Width, size.Height);
            using (Graphics g = Graphics.FromImage(bitmap))
            using (Bitmap image = LucideIcons.Draw(icon, theme.IconForeground, dpi))
            {
                g.Clear(theme.Background);
                g.DrawImage(image, new Rectangle(Point.Empty, size));
            }
            return bitmap;
        }

        // A row that holds rows shows its fold chevron at the row's end, down while open and right while folded, never in
        // the icon column; its words stop before the chevron, however long (#1027; #1038's gate, tests SHOULD-3).
        [Theory]
        [InlineData(96)]
        [InlineData(144)]
        public void A_parent_row_s_chevron_sits_at_its_end_and_follows_its_fold(int dpi)
        {
            using (PageTree tree = TreeOf(Dark, dpi, RebarX()))
            {
                TreeNode element = tree.Find("rebarx.piles");
                element.Text = string.Concat(Enumerable.Repeat("Piles and pile caps ", 12));
                Rectangle line = new Rectangle(0, 0, 320, tree.ItemHeight);
                Rectangle chevron = tree.ChevronBox(line);
                Rectangle box = tree.FillBox(line);
                foreach (bool open in new[] { true, false })
                {
                    if (open) element.Expand(); else element.Collapse();
                    using (Bitmap row = DrawRowOf(tree, element, false))
                    using (Bitmap expected = Reference(open ? "chevron-down" : "chevron-right", Dark, dpi, chevron.Size))
                    {
                        for (int x = 0; x < chevron.Width; x++)
                            for (int y = 0; y < chevron.Height; y++)
                                Assert.Equal(expected.GetPixel(x, y).ToArgb(), row.GetPixel(chevron.Left + x, chevron.Top + y).ToArgb());
                        Assert.True(AllAre(row, Rectangle.FromLTRB(chevron.Right, 0, box.Right, tree.ItemHeight), Dark.Background));
                        Assert.True(AllAre(row, tree.IconBox(line), Dark.Background));
                    }
                }
            }
        }

        // The row under the pointer takes the hover fill, set by the pointer's move and cleared when it leaves (#1027;
        // #1038's gate, tests SHOULD-4).
        [Fact]
        public void The_row_under_the_pointer_is_filled_and_the_pointer_s_move_finds_it()
        {
            using (PageTree tree = TreeOf(Dark, 96, RebarX()))
            {
                TreeNode node = tree.Find("rebarx.inputs");
                Rectangle box = tree.FillBox(new Rectangle(0, 0, 320, tree.ItemHeight));
                int middle = tree.ItemHeight / 2;
                tree.SetHot(node);
                using (Bitmap hot = DrawRowOf(tree, node, false))
                    Assert.Equal(Dark.Hover.ToArgb(), hot.GetPixel(box.Left + 1, middle).ToArgb());
                tree.SetHot(null);
                using (Bitmap rest = DrawRowOf(tree, node, false))
                    Assert.Equal(Dark.Background.ToArgb(), rest.GetPixel(box.Left + 1, middle).ToArgb());

                IntPtr unused = tree.Handle;
                tree.ExpandAll();
                Rectangle bounds = node.Bounds;
                Assert.False(bounds.IsEmpty);
                typeof(TreeView).GetMethod("OnMouseMove", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    .Invoke(tree, new object[] { new MouseEventArgs(MouseButtons.None, 0, 200, bounds.Top + bounds.Height / 2, 0) });
                Assert.Same(node, tree.HotRow);
            }
        }

        // B1b follows where WinForms actually draws B1a's icons and words, which is not where the places' padding asks: the
        // sidebar hands the tree the positions B1a's renderer reports, at the DPI (#1027).
        [Theory]
        [InlineData(96)]
        [InlineData(144)]
        public void B1b_s_icon_column_and_words_start_where_B1a_draws_its(int dpi)
        {
            using (var sidebar = new Sidebar(Dark, new ButtonPart("B1a", id => null), new ButtonPart("B2", id => null)))
            {
                sidebar.Bounds = new Rectangle(0, 0, 320, 600);
                sidebar.ApplyDpi(dpi);
                sidebar.PerformLayout();
                int icon = 0, words = 0;
                ToolStripItem placed = null;
                var renderer = (WindowRenderer)sidebar.TopBlock.Renderer;
                renderer.IconPlaced += (item, left) => { icon = left; placed = item; };
                renderer.WordsPlaced += (item, left) => words = left;
                using (var bitmap = new Bitmap(320, 600))
                {
                    sidebar.TopBlock.DrawToBitmap(bitmap, new Rectangle(0, 0, 320, 600));
                    Assert.True(icon > 0 && words > icon);
                    // The reported places are where B1a's ink really starts, not only what the events say: the icon's
                    // first drawn pixel lies within a third of the 16 box after the icon's left, and the words' first
                    // pixel within TextRenderer's own padding after the words' box starts (#1038's gate, tests SHOULD-1).
                    Rectangle band = placed.Bounds;
                    int ground = bitmap.GetPixel(band.Left + 1, band.Top + 1).ToArgb();
                    int FirstInk(int from, int to)
                    {
                        for (int x = from; x < to; x++)
                            for (int y = band.Top; y < band.Bottom; y++)
                                if (bitmap.GetPixel(x, y).ToArgb() != ground) return x;
                        return -1;
                    }
                    int iconInk = FirstInk(band.Left + 2, words);
                    int wordsInk = FirstInk(words, band.Right);
                    Assert.InRange(iconInk, icon, icon + DpiScale.ToPixels(LucideIcons.Size, dpi) / 3);
                    // Where TextRenderer starts the same words in the same font, drawn from a box at 0: B1a's words box
                    // starts that far before their first pixel.
                    int lead;
                    using (var probe = new Bitmap(band.Width, band.Height))
                    {
                        using (Graphics g = Graphics.FromImage(probe))
                        {
                            g.Clear(Color.White);
                            TextRenderer.DrawText(g, placed.Text, placed.Font, new Rectangle(0, 0, band.Width, band.Height), Color.Black,
                                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                        }
                        lead = -1;
                        for (int x = 0; x < probe.Width && lead < 0; x++)
                            for (int y = 0; y < probe.Height; y++)
                                if (probe.GetPixel(x, y).ToArgb() != Color.White.ToArgb()) { lead = x; break; }
                    }
                    Assert.InRange(wordsInk, words + lead - 1, words + lead + 1);
                }
                Assert.Equal(icon, sidebar.Pages.IconLeft);
                Assert.Equal(words, sidebar.Pages.TextLeft);
                Assert.Equal(sidebar.TopBlock.Left, sidebar.Pages.Left);
            }
        }

        // The words of a group and of an element start where B1a's do; a page's one 16 step further in.
        [Theory]
        [InlineData(96, 16)]
        [InlineData(144, 24)]
        public void A_page_s_words_sit_one_step_in_from_its_element_s(int dpi, int step)
        {
            using (var tree = new PageTree(Dark))
            {
                tree.ApplyDpi(dpi);
                tree.Fill(RebarX());
                tree.TextLeft = 45;
                Assert.Equal(45, tree.WordsLeft(tree.Find("rebarx")));
                Assert.Equal(45, tree.WordsLeft(tree.Find("rebarx.piles")));
                Assert.Equal(45 + step, tree.WordsLeft(tree.Find("rebarx.schedule")));
            }
        }

        // A place that acts: its click presses it, and B1a then takes the focus (#872's gate, tests SHOULD-4). More is the
        // decided place; New to Plugins stay inactive while their use is not decided, whatever acts on them (#267).
        [Fact]
        public void A_B1a_place_that_acts_is_pressed_by_its_click_and_makes_the_block_a_tab_stop()
        {
            int pressed = 0;
            var b1a = new ButtonPart("B1a", id => id == WindowButtons.SidebarMoreId ? new ButtonAction(() => pressed++) : null);
            using (var sidebar = new Sidebar(Dark, b1a, new ButtonPart("B2", id => null)))
            {
                ToolStripItem more = sidebar.TopBlock.Items[WindowButtons.SidebarMoreId];
                Assert.True(more.Enabled);
                Assert.True(sidebar.TopBlock.TabStop);
                Assert.Same(more, WindowView.FirstActing(sidebar.TopBlock));
                more.PerformClick();
                Assert.Equal(1, pressed);
                Assert.False(sidebar.TopBlock.Items[WindowButtons.NewId].Enabled);
            }
        }

        private static void Click(PageTree tree, TreeNode node, Point at, MouseButtons button = MouseButtons.Left) =>
            typeof(TreeView).GetMethod("OnNodeMouseClick", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(tree, new object[] { new TreeNodeMouseClickEventArgs(node, button, 1, at.X, at.Y) });

        // Windows raises no selection change for a click on the row the keyboard left selected; the click opens it all the
        // same, wherever on the row it lands (FullRowSelect, #1027). A right click opens nothing (#872 round 1, quality
        // SHOULD-1). A click on a row that holds rows folds it, and a second unfolds it; it opens no page.
        [Fact]
        public void A_click_anywhere_on_a_page_s_row_opens_it_and_on_a_parent_s_row_folds_it()
        {
            using (var tree = new PageTree(Dark) { Size = new Size(320, 300) })
            {
                IntPtr unused = tree.Handle;
                var chosen = new List<string>();
                tree.PageChosen += chosen.Add;
                tree.Fill(RebarX());
                tree.ShowOpen("rebarx.schedule");
                Press(tree, Keys.Down);
                TreeNode inputs = tree.Find("rebarx.inputs");
                Assert.Same(inputs, tree.SelectedNode);

                Click(tree, inputs, new Point(tree.ClientSize.Width - 12, inputs.Bounds.Top + 4), MouseButtons.Right);
                Assert.Empty(chosen);
                Click(tree, inputs, new Point(tree.ClientSize.Width - 12, inputs.Bounds.Top + 4));
                Assert.Equal(new[] { "rebarx.inputs" }, chosen);

                TreeNode piles = tree.Find("rebarx.piles");
                Click(tree, piles, new Point(12, piles.Bounds.Top + 4));
                Assert.False(piles.IsExpanded);
                Click(tree, piles, new Point(12, piles.Bounds.Top + 4));
                Assert.True(piles.IsExpanded);
                Assert.Equal(new[] { "rebarx.inputs" }, chosen);
            }
        }

        // Enter or Space on a row that holds rows folds and unfolds it, as APG's disclosure button does; on a page's row it
        // opens the page.
        [Fact]
        public void Enter_or_Space_on_a_parent_s_row_folds_it_and_on_a_page_s_opens_it()
        {
            using (var tree = new PageTree(Dark) { Size = new Size(320, 300) })
            {
                IntPtr unused = tree.Handle;
                var chosen = new List<string>();
                tree.PageChosen += chosen.Add;
                tree.Fill(RebarX());
                tree.ShowOpen("rebarx.schedule");
                TreeNode group = tree.Find("rebarx");
                tree.SelectedNode = group;
                Press(tree, Keys.Enter);
                Assert.False(group.IsExpanded);
                Press(tree, Keys.Space);
                Assert.True(group.IsExpanded);
                Assert.Empty(chosen);
                tree.SelectedNode = tree.Find("rebarx.schedule");
                tree.SelectedNode = tree.Find("rebarx.inputs");
                Assert.Equal(new[] { "rebarx.inputs" }, chosen);
            }
        }

        // Leaving the tree selects the open page's row again only while it shows: a group the user folded stays folded
        // (#872 round 1, quality SHOULD-2).
        [Fact]
        public void Leaving_the_tree_leaves_a_folded_group_folded()
        {
            using (var tree = new PageTree(Dark))
            {
                IntPtr unused = tree.Handle;
                tree.Fill(RebarX());
                tree.ShowOpen("rebarx.schedule");
                TreeNode piles = tree.Find("rebarx.piles");
                tree.SelectedNode = piles;
                piles.Collapse();

                typeof(Control).GetMethod("OnLeave", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    .Invoke(tree, new object[] { EventArgs.Empty });
                Assert.False(piles.IsExpanded);
                Assert.Same(piles, tree.SelectedNode);
                Assert.True(tree.IsOpenRow(tree.Find("rebarx.schedule")));
            }
        }

        // Folded at the top, by its glyph, which keeps the rows under it unfolded: every parent counts, not only the open
        // page's own (#872 round 2, tests SHOULD-1; the reviewer's probe).
        [Fact]
        public void Leaving_the_tree_leaves_a_folded_module_group_folded()
        {
            using (var tree = new PageTree(Dark))
            {
                IntPtr unused = tree.Handle;
                tree.Fill(RebarX());
                tree.ShowOpen("rebarx.schedule");
                TreeNode group = tree.Find("rebarx");
                tree.SelectedNode = group;
                group.Collapse(true);
                Assert.True(tree.Find("rebarx.piles").IsExpanded);

                typeof(Control).GetMethod("OnLeave", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    .Invoke(tree, new object[] { EventArgs.Empty });
                Assert.False(group.IsExpanded);
                Assert.Same(group, tree.SelectedNode);
            }
        }

        // A click on another row moves the selection first, by the mouse, then raises the click: the page opens once
        // (#872 round 2, tests OPTIONAL-1; the reviewer's probe).
        [Fact]
        public void A_click_that_moves_the_selection_opens_the_page_once()
        {
            using (var tree = new PageTree(Dark) { Size = new Size(320, 300) })
            {
                IntPtr unused = tree.Handle;
                var chosen = new List<string>();
                tree.PageChosen += chosen.Add;
                tree.Fill(RebarX());
                tree.ShowOpen("rebarx.schedule");
                TreeNode inputs = tree.Find("rebarx.inputs");
                typeof(TreeView).GetMethod("OnAfterSelect", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    .Invoke(tree, new object[] { new TreeViewEventArgs(inputs, TreeViewAction.ByMouse) });
                Click(tree, inputs, new Point(inputs.Bounds.Left + 4, inputs.Bounds.Top + 4));
                Assert.Equal(new[] { "rebarx.inputs" }, chosen);
            }
        }

        // OnDrawNode onto a bitmap, with no window shown: the open page's row keeps its fill while another row is selected,
        // and its sign is drawn in its box (#872 round 1, tests SHOULD-1; the reviewer's probe).
        [Fact]
        public void The_open_page_s_row_is_drawn_with_its_fill_and_its_sign()
        {
            using (var tree = new PageTree(Dark) { Size = new Size(320, 300) })
            {
                IntPtr unused = tree.Handle;
                tree.Fill(RebarX());
                tree.ShowOpen("rebarx.schedule");
                tree.SelectedNode = tree.Find("rebarx.inputs");
                TreeNode schedule = tree.Find("rebarx.schedule");
                TreeNode inputs = tree.Find("rebarx.inputs");
                System.Reflection.MethodInfo draw = typeof(TreeView).GetMethod("OnDrawNode",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                using (var bitmap = new Bitmap(320, 300))
                using (Graphics graphics = Graphics.FromImage(bitmap))
                {
                    draw.Invoke(tree, new object[] { new DrawTreeNodeEventArgs(graphics, schedule, schedule.Bounds, TreeNodeStates.Default) });
                    draw.Invoke(tree, new object[] { new DrawTreeNodeEventArgs(graphics, inputs, inputs.Bounds, TreeNodeStates.Selected) });
                    // The open page's fill covers the row less B1a's inset, from its start to its end, not only its words.
                    Rectangle row = new Rectangle(0, schedule.Bounds.Top, tree.ClientSize.Width, tree.ItemHeight);
                    Rectangle fill = tree.FillBox(row);
                    Assert.Equal(Dark.Hover.ToArgb(), bitmap.GetPixel(fill.Left + 1, fill.Top + 1).ToArgb());
                    Assert.Equal(Dark.Hover.ToArgb(), bitmap.GetPixel(fill.Right - 1, fill.Top + 1).ToArgb());
                    Assert.Equal(Dark.Background.ToArgb(), bitmap.GetPixel(fill.Left - 1, fill.Top + 1).ToArgb());
                    Assert.Equal(Dark.Background.ToArgb(), bitmap.GetPixel(fill.Right, fill.Top + 1).ToArgb());
                    // The selected row without the focus takes no fill, and never Windows' highlight: only the open page is
                    // marked.
                    Assert.Equal(Dark.Background.ToArgb(), bitmap.GetPixel(fill.Left + 1, inputs.Bounds.Top + 1).ToArgb());

                    Rectangle box = tree.SignBox(row);
                    bool inked = false;
                    for (int x = box.Left; x < box.Right; x++)
                        for (int y = box.Top; y < box.Bottom; y++)
                            inked |= bitmap.GetPixel(x, y).ToArgb() != Dark.Hover.ToArgb();
                    Assert.True(inked);
                }
            }
        }

        // Wider than 700 a pick leaves the sidebar beside the page as it is; only the sidebar over the page closes on a pick
        // (#872 round 1, tests SHOULD-2).
        [Fact]
        public void A_page_picked_in_the_sidebar_beside_the_page_leaves_it_open()
        {
            using (var window = new TestWindow())
            using (WindowView view = OpenRebarX(window, 1000, new PageBodies()))
            {
                PageTree tree = SidebarOf(view).Pages;
                IntPtr unused = tree.Handle;
                // Picked as a user picks it: a click on its words (#872 round 2, quality OPTIONAL-1).
                TreeNode inputs = tree.Find("rebarx.inputs");
                Click(tree, inputs, new Point(inputs.Bounds.Left + 4, inputs.Bounds.Top + 4));
                Assert.Equal("rebarx.inputs", view.OpenPageId);
                Assert.True(view.WidthRoot.SidebarOpen);
                Assert.Equal(320, view.WidthRoot.Sidebar.Width);
            }
        }

        // A page the window opens itself, after a redraw, leaves the sidebar over the page open: only the user's pick
        // closes it (#872 round 1, tests SHOULD-3).
        [Fact]
        public void A_redraw_that_opens_another_page_leaves_the_sidebar_over_the_page_open()
        {
            var bodies = new PageBodies();
            using (var window = new TestWindow())
            using (WindowView view = OpenRebarX(window, 700, bodies))
            {
                Top(view).A1.Items[WindowButtons.SidebarToggleId].PerformClick();
                Assert.True(view.WidthRoot.SidebarOverPage);
                bodies.Drawn = new WindowContent(new[]
                {
                    new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new[]
                    {
                        new PageElement("rebarx.piles", "Piles", new[] { new WindowPage("rebarx.inputs", "Inputs") }),
                    }),
                });
                view.Redraw(new ShellViewInfo("RebarX", null, "Piles.xlsx"));
                Assert.Equal("rebarx.inputs", view.OpenPageId);
                Assert.True(view.WidthRoot.SidebarOverPage);
            }
        }

        /// <summary>A body per page, made on asking, in the order asked.</summary>
        private sealed class PageBodies : IShellContent
        {
            public Action<Control> Making;
            public readonly List<string> Asked = new List<string>();
            public readonly Dictionary<string, Control> Made = new Dictionary<string, Control>();
            // What a redraw reads (IShellContent.Content); the window's open gives its content to Show.
            public WindowContent Drawn;
            public WindowContent Content => Drawn ?? throw new NotSupportedException();
            public Control CreateTabBody(string tabId) => null;

            public System.Threading.Tasks.Task<mbi.platform.validation.FindingSet> ValidateAsync(mbi.platform.editing.WorkbookSnapshot snapshot,
                System.Threading.CancellationToken cancellation) => System.Threading.Tasks.Task.FromResult(mbi.platform.validation.FindingSet.Empty);

            public Control CreatePageBody(string pageId)
            {
                Asked.Add(pageId);
                var body = new Panel { Name = pageId };
                Making?.Invoke(body);
                Made[pageId] = body;
                return body;
            }

            public void Dispose()
            {
            }
        }
    }
}
