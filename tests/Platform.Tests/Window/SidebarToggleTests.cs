using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.platform.window;
using mbi.window.core;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// W-S6 part 2a (#807): A1's sidebar toggle over B's three states, 320 open, 48 icons and hidden, and the sidebar over
    /// the page at 700 and narrower, which a press outside it or Esc closes (NavigationView's LeftMinimal light dismiss,
    /// #181 -7741202976), with F6 and Shift+F6 between the panes. No window is shown: the presses are Windows' own
    /// WM_PARENTNOTIFY, sent to the view's root.
    /// </summary>
    public partial class WindowPartsTests
    {
        private const int WM_PARENTNOTIFY = 0x0210;
        private const int WM_LBUTTONDOWN = 0x0201;
        private const int WM_RBUTTONDOWN = 0x0204;
        private const int WM_CREATE = 0x0001;

        private static WindowView OpenView(TestWindow window, int width)
        {
            var view = new WindowView(window, Dark, new DrawnFrameTests.FakeApi());
            IntPtr unused = window.Handle;
            window.SetContent(view.Root);
            view.Show(new WindowContent(new PageGroup[0]), new Bodies(), new ShellViewInfo("RebarX", null, "Book1"));
            window.ClientSize = new Size(width, 600);
            return view;
        }

        private static TopRow Top(WindowView view) => view.Root.Controls.OfType<TopRow>().Single();

        // Windows tells each ancestor of a pressed child, in the ancestor's client coordinates.
        private static void PressAt(WindowView view, Point inRoot, int button = WM_LBUTTONDOWN)
        {
            var m = Message.Create(view.Root.Handle, WM_PARENTNOTIFY, new IntPtr(button),
                new IntPtr((inRoot.Y << 16) | (inRoot.X & 0xFFFF)));
            ((WindowRoot)view.Root).Send(ref m);
        }

        private static Point InRoot(WindowView view, Control part, Point inPart) =>
            view.Root.PointToClient(part.PointToScreen(inPart));

        // The owner's decision of 2026-12-18 (#807 -7846441125): turned off, the sidebar hides fully, as Claude's does.
        [Fact]
        public void Wider_than_700_the_toggle_hides_the_open_sidebar_fully_by_default_and_shows_it_again()
        {
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 1000))
            {
                ToolStripItem toggle = Top(view).A1.Items["a1.sidebar-toggle"];
                Assert.Equal(SidebarCollapse.Hidden, view.SidebarCollapse);

                toggle.PerformClick();
                Assert.False(view.WidthRoot.SidebarCompact);
                Assert.False(view.WidthRoot.Sidebar.Visible);
                Assert.Equal(0, view.WidthRoot.PageColumn.Left);
                Assert.Equal(1000, view.WidthRoot.PageColumn.Width);
                Assert.Equal("Expand navigation", toggle.AccessibleName);

                toggle.PerformClick();
                Assert.Equal(320, view.WidthRoot.Sidebar.Width);
                Assert.Equal(320, view.WidthRoot.PageColumn.Left);
                Assert.Equal("Collapse navigation", toggle.AccessibleName);
            }
        }

        // The icons may be chosen instead (F's Window row will choose them, #807 -7846513733); the choice lays the
        // window out again at once, and reads back.
        [Fact]
        public void Wider_than_700_the_toggle_turns_the_open_sidebar_to_its_48_icons_and_back_where_the_settings_choose_them()
        {
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 1000))
            {
                ToolStripItem toggle = Top(view).A1.Items["a1.sidebar-toggle"];
                toggle.PerformClick();
                view.SidebarCollapse = SidebarCollapse.Icons;
                Assert.Equal(SidebarCollapse.Icons, view.SidebarCollapse);
                Assert.Equal(SidebarCollapse.Icons, view.WidthRoot.SidebarCollapse);
                Assert.True(view.WidthRoot.SidebarCompact);
                Assert.Equal(WindowSizes.SidebarCompactWidth, view.WidthRoot.Sidebar.Width);
                toggle.PerformClick();
                Assert.Equal(320, view.WidthRoot.Sidebar.Width);
                Assert.Equal("Collapse navigation", toggle.AccessibleName);

                toggle.PerformClick();
                Assert.True(view.WidthRoot.SidebarCompact);
                Assert.Equal(WindowSizes.SidebarCompactWidth, view.WidthRoot.Sidebar.Width);
                Assert.Equal(48, view.WidthRoot.PageColumn.Left);
                Assert.Equal("Expand navigation", toggle.AccessibleName);

                toggle.PerformClick();
                Assert.Equal(320, view.WidthRoot.Sidebar.Width);
                Assert.Equal("Collapse navigation", toggle.AccessibleName);
            }
        }

        [Fact]
        public void At_700_the_toggle_opens_the_sidebar_over_the_page_and_a_press_outside_it_closes_it()
        {
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 700))
            {
                ToolStripItem toggle = Top(view).A1.Items["a1.sidebar-toggle"];
                Assert.Equal(0, view.WidthRoot.Sidebar.Width);
                // The sidebar is on but hidden: the next press opens it, and the toggle says so (#824's gate, MUST-1).
                Assert.Equal("Expand navigation", toggle.AccessibleName);

                toggle.PerformClick();
                Assert.True(view.WidthRoot.SidebarOverPage);
                Assert.Equal("Collapse navigation", toggle.AccessibleName);
                Assert.Equal(new Rectangle(0, 0, 320, view.WidthRoot.Height), view.WidthRoot.Sidebar.Bounds);

                // A press inside the sidebar keeps it open.
                PressAt(view, InRoot(view, view.WidthRoot.Sidebar, new Point(100, 100)));
                Assert.True(view.WidthRoot.SidebarOverPage);

                // A press on the toggle is the toggle's own: the press does not close it first, or the click would open it again.
                Rectangle onToggle = toggle.Bounds;
                PressAt(view, InRoot(view, Top(view).A1, new Point(onToggle.Left + onToggle.Width / 2, onToggle.Top + onToggle.Height / 2)));
                Assert.True(view.WidthRoot.SidebarOverPage);

                // A press on the page, with any button, closes it.
                PressAt(view, InRoot(view, view.WidthRoot.PageColumn, new Point(500, 100)), WM_RBUTTONDOWN);
                Assert.False(view.WidthRoot.SidebarOverPage);
                Assert.Equal(0, view.WidthRoot.Sidebar.Width);
                Assert.Equal("Expand navigation", toggle.AccessibleName);

                // With the sidebar closed, a press changes nothing.
                PressAt(view, InRoot(view, view.WidthRoot.PageColumn, new Point(500, 100)));
                Assert.Equal(0, view.WidthRoot.Sidebar.Width);
                Assert.False(view.WidthRoot.SidebarOverPage);
            }
        }

        [Fact]
        public void A_press_elsewhere_in_the_top_row_closes_the_sidebar_over_the_page_too()
        {
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 700))
            {
                Top(view).A1.Items["a1.sidebar-toggle"].PerformClick();
                ToolStripItem menu = Top(view).A1.Items["a1.menu"];
                PressAt(view, InRoot(view, Top(view).A1, new Point(menu.Bounds.Left + 2, menu.Bounds.Top + 2)));
                Assert.False(view.WidthRoot.SidebarOverPage);
            }
        }

        // WM_PARENTNOTIFY tells of a child created or destroyed as well as of a press: only a button down is a press, with
        // any of the five buttons (#824's gate, tests SHOULD-1 and SHOULD-5).
        [Theory]
        [InlineData(0x0201, true)]          // WM_LBUTTONDOWN
        [InlineData(0x0204, true)]          // WM_RBUTTONDOWN
        [InlineData(0x0207, true)]          // WM_MBUTTONDOWN
        [InlineData(0x0001020B, true)]      // WM_XBUTTONDOWN, XBUTTON1 in the high word
        [InlineData(0x0002020B, true)]      // WM_XBUTTONDOWN, XBUTTON2
        [InlineData(0x0001, false)]         // WM_CREATE
        [InlineData(0x0002, false)]         // WM_DESTROY
        [InlineData(0x0202, false)]         // WM_LBUTTONUP
        [InlineData(0x0200, false)]         // WM_MOUSEMOVE
        public void Only_a_button_down_is_a_press(int wParam, bool press)
        {
            Assert.Equal(press, WindowRoot.IsPressNotice(new IntPtr(wParam)));
        }

        // F6 walks the panes in reading order: A1, B, C, D, D5 (Microsoft's keyboard accelerators; #181 -7741202976). D's
        // strips D1 and D2 are panes of their own, since F6 enters a strip by its item, and D1.end's toggles come before
        // D5 (W-S6 part 4, #900). A2's title follows A1, and A2's actions come before D1.end (W-S6 part 5, #961). With the
        // pane on the page's left (G6.1), D comes before C.
        [Fact]
        public void F6_s_panes_are_A1_B_C_D_and_D5_in_reading_order()
        {
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 1000))
            {
                Control[] d = { view.SidePane.Tabs, view.SidePane.Header, view.WidthRoot.SidePane };
                Assert.Equal(new[] { Top(view).A1, Top(view).A2, view.WidthRoot.Sidebar, view.WidthRoot.PageColumn }
                    .Concat(d).Concat(new Control[] { Top(view).A2End, Top(view).End, view.WidthRoot.ActivityPanel }).ToArray(), view.Panes);

                view.WidthRoot.Change(s => s.PlacePane(left: true));

                Assert.Equal(new[] { Top(view).A1, Top(view).A2, view.WidthRoot.Sidebar }.Concat(d)
                    .Concat(new Control[] { view.WidthRoot.PageColumn, Top(view).A2End, Top(view).End, view.WidthRoot.ActivityPanel }).ToArray(), view.Panes);
            }
        }

        // A pane takes F6 only where it shows and holds something that acts: a strip with an enabled item, or a control that
        // is a tab stop (#824's gate, tests SHOULD-2). The controls stand alone, so no window is shown.
        [Fact]
        public void A_pane_takes_F6_only_where_it_shows_something_that_acts()
        {
            using (var strip = new ToolStrip())
            using (var empty = new Panel())
            using (var page = new Panel())
            using (var hidden = new Panel { Visible = false })
            using (var off = new Panel { Enabled = false })
            {
                var item = new ToolStripButton("a") { Enabled = false };
                strip.Items.Add(item);
                Assert.False(WindowView.Takes(strip));
                // A ToolStrip is never CanSelect, so this is the case that kept F6 out of A1.
                Assert.False(strip.CanSelect);
                item.Enabled = true;
                Assert.True(WindowView.Takes(strip));
                strip.Visible = false;
                Assert.False(WindowView.Takes(strip));
                strip.Visible = true;
                item.Available = false;
                Assert.False(WindowView.Takes(strip));

                // A label is no item that acts, so a strip of labels does not take F6.
                using (var labels = new ToolStrip())
                {
                    labels.Items.Add(new ToolStripStatusLabel("words"));
                    Assert.False(WindowView.Takes(labels));
                }

                Assert.False(WindowView.Takes(empty));
                page.Controls.Add(new Label());
                Assert.False(WindowView.Takes(page));
                // The page column's status line: a strip nested in a pane is never selected by SelectNextControl, so even
                // an item that acts in it does not make the pane take F6 (#824's round-1 re-review, architecture SHOULD-1).
                var status = new StatusStrip();
                status.Items.Add(new ToolStripStatusLabel("words"));
                status.Items.Add(new ToolStripButton("b"));
                page.Controls.Add(status);
                Assert.False(WindowView.Takes(page));
                var inner = new Panel();
                inner.Controls.Add(new TextBox());
                page.Controls.Add(inner);
                Assert.True(WindowView.Takes(page));

                hidden.Controls.Add(new TextBox());
                Assert.False(WindowView.Takes(hidden));
                off.Controls.Add(new TextBox());
                Assert.False(WindowView.Takes(off));
            }
        }

        // F6 into a strip selects its first item that acts: shown, enabled and selectable, so never a label (#824's round-1
        // re-review, tests SHOULD-1). Moving the focus itself needs a shown window: it is on the owner's Excel check (#807).
        [Fact]
        public void F6_into_a_strip_picks_its_first_item_that_acts()
        {
            using (var strip = new ToolStrip())
            {
                var label = new ToolStripLabel("words");
                var hidden = new ToolStripButton("hidden") { Available = false };
                var off = new ToolStripButton("off") { Enabled = false };
                var first = new ToolStripButton("first");
                var second = new ToolStripButton("second");
                strip.Items.AddRange(new ToolStripItem[] { label, hidden, off, first, second });
                Assert.Same(first, WindowView.FirstActing(strip));
                first.Enabled = false;
                Assert.Same(second, WindowView.FirstActing(strip));
                second.Available = false;
                Assert.Null(WindowView.FirstActing(strip));
            }
        }

        [Fact]
        public void A_child_s_other_news_is_not_a_press()
        {
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 700))
            {
                Top(view).A1.Items["a1.sidebar-toggle"].PerformClick();
                PressAt(view, InRoot(view, view.WidthRoot.PageColumn, new Point(500, 100)), WM_CREATE);
                Assert.True(view.WidthRoot.SidebarOverPage);
            }
        }

        // NavigationView: Esc closes the pane opened over the content (#181's map, [NV] keyboard table).
        [Fact]
        public void Esc_closes_the_sidebar_over_the_page_and_otherwise_is_left_to_the_page()
        {
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 700))
            {
                var root = (WindowRoot)view.Root;
                Assert.False(root.Key(Keys.Escape));
                Top(view).A1.Items["a1.sidebar-toggle"].PerformClick();
                Assert.True(root.Key(Keys.Escape));
                Assert.False(view.WidthRoot.SidebarOverPage);
                Assert.False(root.Key(Keys.Escape | Keys.Shift));
            }
        }

        // A window narrowed to 700 with the sidebar open hides it, so the toggle's next press opens it: its words follow
        // the resize as well as a press (#824's gate, quality MUST-1).
        [Fact]
        public void A_window_narrowed_to_700_names_the_toggle_for_opening_and_widened_for_closing()
        {
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 1000))
            {
                ToolStripItem toggle = Top(view).A1.Items["a1.sidebar-toggle"];
                Assert.Equal("Collapse navigation", toggle.AccessibleName);
                window.ClientSize = new Size(700, 600);
                Assert.Equal(0, view.WidthRoot.Sidebar.Width);
                Assert.Equal("Expand navigation", toggle.AccessibleName);
                window.ClientSize = new Size(1000, 600);
                Assert.Equal(320, view.WidthRoot.Sidebar.Width);
                Assert.Equal("Collapse navigation", toggle.AccessibleName);
            }
        }

        [Fact]
        public void A_window_widened_past_the_sidebar_s_room_closes_it_over_the_page_and_shows_it_open_beside()
        {
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 700))
            {
                Top(view).A1.Items["a1.sidebar-toggle"].PerformClick();
                window.ClientSize = new Size(1000, 600);
                Assert.False(view.WidthRoot.SidebarOverPage);
                Assert.Equal(320, view.WidthRoot.Sidebar.Width);
                Assert.Equal(320, view.WidthRoot.PageColumn.Left);
                Assert.Equal("Collapse navigation", Top(view).A1.Items["a1.sidebar-toggle"].AccessibleName);
            }
        }

        // F6 and Shift+F6 go to the next and the previous pane (Microsoft's keyboard accelerators, [KA]; #181 -7741202976):
        // A1, B, C, D and D5 in reading order, skipping a pane that is hidden or holds nothing to take the focus, and
        // round from the last to the first.
        [Theory]
        [InlineData(-1, true, 0)]
        [InlineData(-1, false, 4)]
        [InlineData(0, true, 2)]
        [InlineData(2, true, 4)]
        [InlineData(4, true, 0)]
        [InlineData(0, false, 4)]
        [InlineData(4, false, 2)]
        public void F6_moves_to_the_next_pane_that_can_take_the_focus(int current, bool forward, int expected)
        {
            // B (1) and D (3) cannot take the focus here.
            var takes = new HashSet<int> { 0, 2, 4 };
            Assert.Equal(expected, WindowRoot.NextPane(5, current, forward, i => takes.Contains(i)));
        }

        [Fact]
        public void F6_with_no_pane_that_can_take_the_focus_moves_nowhere()
        {
            Assert.Equal(-1, WindowRoot.NextPane(5, 2, true, i => false));
            Assert.Equal(2, WindowRoot.NextPane(5, 2, true, i => i == 2));
            Assert.Equal(-1, WindowRoot.NextPane(0, -1, true, i => true));
        }

        [Fact]
        public void F6_is_the_root_s_and_other_keys_are_not()
        {
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 1000))
            {
                var root = (WindowRoot)view.Root;
                var moves = new List<bool>();
                root.MovePane = forward =>
                {
                    moves.Add(forward);
                    return true;
                };
                Assert.True(root.Key(Keys.F6));
                Assert.True(root.Key(Keys.F6 | Keys.Shift));
                Assert.False(root.Key(Keys.F6 | Keys.Control));
                Assert.False(root.Key(Keys.F5));
                Assert.Equal(new[] { true, false }, moves);
            }
        }
    }
}
