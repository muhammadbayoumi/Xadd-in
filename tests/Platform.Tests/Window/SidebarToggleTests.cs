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

        [Fact]
        public void Wider_than_700_the_toggle_turns_the_open_sidebar_to_its_48_icons_and_back()
        {
            using (var window = new TestWindow())
            using (WindowView view = OpenView(window, 1000))
            {
                ToolStripItem toggle = Top(view).A1.Items["a1.sidebar-toggle"];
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

                toggle.PerformClick();
                Assert.True(view.WidthRoot.SidebarOverPage);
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
