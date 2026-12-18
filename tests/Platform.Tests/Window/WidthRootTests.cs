using System;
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
    /// The window's root under the top row, which shares the width by <see cref="WidthShare"/> and
    /// <see cref="WindowSizes"/> (#754, W-S6 part 1): B, C with E under it, D and D5, at every DPI, with a test per
    /// breakpoint. The breakpoints are in logical pixels (oxygen#5 -7550606294), so a window holds one at a DPI from the
    /// first device pixel that holds the whole logical pixel. No window is shown.
    /// </summary>
    public class WidthRootTests
    {
        private static WindowTheme Light => WindowTheme.From(PackRegistry.ClayLight);

        // 100 % to 250 %: the steps Windows offers, and 175 %, whose scale rounds on most widths.
        public static readonly TheoryData<int> Dpis = new TheoryData<int> { 96, 120, 144, 168, 192, 240 };

        private const int Height = 600;

        private static WidthRoot Root(int dpi, int pixels)
        {
            var root = new WidthRoot(Light, new Panel(), new StatusLine(Light));
            root.ApplyDpi(dpi);
            root.Size = new Size(pixels, Height);
            root.PerformLayout();
            return root;
        }

        // The first device pixel width that holds the whole of a logical width at a DPI.
        private static int FirstHolding(int logical, int dpi) => (int)Math.Ceiling(logical * (double)dpi / DpiScale.Default);

        private static int Px(int logical, int dpi) => DpiScale.ToPixels(logical, dpi);

        // The page's column and the parts beside it, left to right, tile the root's width with no gap and no overlap.
        private static void AssertTiled(WidthRoot root)
        {
            Control[] beside = new[] { root.Sidebar, root.PageColumn, root.SidePane, root.ActivityPanel }
                .Where(c => c.Visible && !(c == root.Sidebar && root.Share.SidebarOverPage)).ToArray();
            int x = 0;
            foreach (Control part in beside)
            {
                Assert.Equal(x, part.Left);
                Assert.Equal(0, part.Top);
                Assert.Equal(root.ClientSize.Height, part.Height);
                x = part.Right;
            }
            Assert.Equal(root.ClientSize.Width, x);
        }

        [Theory]
        [MemberData(nameof(Dpis))]
        public void The_sidebar_hides_at_SidebarHiddenUpTo_and_shows_one_logical_pixel_wider(int dpi)
        {
            int shown = FirstHolding(WindowSizes.SidebarHiddenUpTo + 1, dpi);
            using (WidthRoot root = Root(dpi, shown - 1))
            {
                Assert.False(root.Sidebar.Visible);
                Assert.Equal(0, root.PageColumn.Left);
                Assert.Equal(shown - 1, root.PageColumn.Width);
                AssertTiled(root);

                root.Width = shown;
                root.PerformLayout();
                Assert.True(root.Sidebar.Visible);
                Assert.Equal(Px(WindowSizes.SidebarWidth, dpi), root.Sidebar.Width);
                Assert.Equal(root.Sidebar.Right, root.PageColumn.Left);
                AssertTiled(root);
            }
        }

        [Theory]
        [MemberData(nameof(Dpis))]
        public void With_the_side_pane_open_the_sidebar_hides_where_the_page_would_fall_under_PageFloor(int dpi)
        {
            // 320 + 320 + 320: the sidebar, the page's floor and the side pane at its width.
            int room = WindowSizes.SidebarWidth + WindowSizes.PageFloor + WindowSizes.SidePaneWidth;
            Assert.True(room > WindowSizes.SidebarHiddenUpTo + 1, "the floor, not the 700 breakpoint, decides here");
            int shown = FirstHolding(room, dpi);
            using (WidthRoot root = Root(dpi, shown - 1))
            {
                root.Change(s => s.OpenSidePane());
                Assert.False(root.Sidebar.Visible);
                Assert.Equal(Px(WindowSizes.SidePaneWidth, dpi), root.SidePane.Width);
                Assert.True(root.PageColumn.Width >= Px(WindowSizes.PageFloor, dpi) - 1, "the floor, within a pixel of rounding");
                AssertTiled(root);

                root.Width = shown;
                root.PerformLayout();
                Assert.True(root.Sidebar.Visible);
                Assert.True(root.PageColumn.Width >= Px(WindowSizes.PageFloor, dpi) - 1, "the floor, within a pixel of rounding");
                Assert.Equal(root.ClientSize.Width, root.SidePane.Right);
                AssertTiled(root);
            }
        }

        [Theory]
        [MemberData(nameof(Dpis))]
        public void At_the_minimum_width_the_side_pane_narrows_to_SidePaneNarrowest_and_the_page_keeps_its_floor(int dpi)
        {
            using (WidthRoot root = Root(dpi, FirstHolding(WindowSizes.MinimumWidth, dpi)))
            {
                root.Change(s => s.OpenSidePane());
                Assert.False(root.Sidebar.Visible);
                Assert.Equal(Px(WindowSizes.SidePaneNarrowest, dpi), root.SidePane.Width);
                Assert.True(root.PageColumn.Width >= Px(WindowSizes.PageFloor, dpi) - 1, "the floor, within a pixel of rounding");
                AssertTiled(root);
            }
        }

        [Theory]
        [MemberData(nameof(Dpis))]
        public void The_Activity_panel_shows_from_ActivityPanelShownFrom(int dpi)
        {
            int shown = FirstHolding(WindowSizes.ActivityPanelShownFrom, dpi);
            using (WidthRoot root = Root(dpi, shown - 1))
            {
                root.Change(s => s.OpenActivityPanel());
                Assert.False(root.ActivityPanel.Visible);
                AssertTiled(root);

                root.Width = shown;
                root.PerformLayout();
                Assert.True(root.ActivityPanel.Visible);
                Assert.Equal(Px(WindowSizes.ActivityPanelWidth, dpi), root.ActivityPanel.Width);
                Assert.Equal(root.ClientSize.Width, root.ActivityPanel.Right);
                Assert.True(root.Sidebar.Visible);
                AssertTiled(root);
            }
        }

        [Theory]
        [MemberData(nameof(Dpis))]
        public void Every_width_from_the_minimum_to_twice_the_Activity_panel_s_breakpoint_is_tiled(int dpi)
        {
            using (WidthRoot root = Root(dpi, 0))
            {
                foreach (Action<WidthShare> state in new Action<WidthShare>[] { s => s.CloseSidePane(), s => s.OpenSidePane(), s => s.OpenActivityPanel() })
                {
                    root.Change(state);
                    for (int w = FirstHolding(WindowSizes.MinimumWidth, dpi); w <= FirstHolding(2 * WindowSizes.ActivityPanelShownFrom, dpi); w += 7)
                    {
                        root.Width = w;
                        root.PerformLayout();
                        AssertTiled(root);
                        Assert.True(root.PageColumn.Width >= Px(WindowSizes.PageFloor, dpi) - 1, "page " + root.PageColumn.Width + " at " + w);
                        Assert.Equal(DpiScale.ToLogical(w, dpi), root.Share.Width);
                    }
                }
            }
        }

        [Fact]
        public void E_sits_under_the_page_only()
        {
            using (WidthRoot root = Root(96, 1200))
            {
                root.Change(s => s.OpenSidePane());
                StatusLine status = root.PageColumn.Controls.OfType<StatusLine>().Single();
                Assert.Equal(DockStyle.Bottom, status.Dock);
                Assert.Equal(root.PageColumn.ClientSize.Width, status.Width);
                Assert.Equal(root.PageColumn.ClientSize.Height, status.Bottom);
                // The sidebar and the side pane run the root's full height beside it.
                Assert.Equal(Height, root.Sidebar.Height);
                Assert.Equal(Height, root.SidePane.Height);
                Assert.Equal(new[] { root.Sidebar, root.PageColumn, root.SidePane },
                    new Control[] { root.Sidebar, root.PageColumn, root.SidePane }.OrderBy(c => c.Left).ToArray());
            }
        }

        [Theory]
        [MemberData(nameof(Dpis))]
        public void The_toggle_where_the_sidebar_has_no_room_draws_it_over_the_page(int dpi)
        {
            int narrow = FirstHolding(WindowSizes.SidebarHiddenUpTo, dpi);
            using (WidthRoot root = Root(dpi, narrow))
            {
                root.Change(s => s.ToggleSidebar());
                Assert.True(root.Share.SidebarOverPage);
                Assert.True(root.Sidebar.Visible);
                Assert.Equal(new Rectangle(0, 0, Px(WindowSizes.SidebarWidth, dpi), Height), root.Sidebar.Bounds);
                // The page keeps its width under it, and the sidebar is drawn on top.
                Assert.Equal(new Rectangle(0, 0, narrow, Height), root.PageColumn.Bounds);
                Assert.Equal(0, root.Controls.GetChildIndex(root.Sidebar));
                AssertTiled(root);

                root.Change(s => s.ToggleSidebar());
                Assert.False(root.Sidebar.Visible);
            }
        }

        [Fact]
        public void The_sidebar_over_a_page_narrower_than_itself_stops_at_the_root_s_edge()
        {
            using (WidthRoot root = Root(96, 200))
            {
                root.Change(s => s.ToggleSidebar());
                Assert.Equal(200, root.Sidebar.Width);
            }
        }

        [Fact]
        public void A_DPI_change_shares_the_width_again()
        {
            using (WidthRoot root = Root(96, 1052))
            {
                Assert.True(root.Sidebar.Visible);
                Assert.Equal(320, root.Sidebar.Width);
                // 1,052 pixels at 150 % hold 701 logical pixels: the sidebar stays, 480 pixels wide.
                root.ApplyDpi(144);
                Assert.Equal(701, root.Share.Width);
                Assert.Equal(480, root.Sidebar.Width);
                // At 175 % they hold 601: the sidebar hides.
                root.ApplyDpi(168);
                Assert.False(root.Sidebar.Visible);
                AssertTiled(root);
            }
        }

        [Fact]
        public void A_part_with_no_width_is_hidden_so_it_is_not_drawn_or_read()
        {
            using (WidthRoot root = Root(96, 900))
            {
                Assert.True(root.Sidebar.Visible);
                Assert.False(root.SidePane.Visible);
                Assert.False(root.ActivityPanel.Visible);
                Assert.Equal("Sidebar", root.Sidebar.AccessibleName);
                Assert.Equal("Side pane", root.SidePane.AccessibleName);
                Assert.Equal("Activity panel", root.ActivityPanel.AccessibleName);
            }
        }

        [Fact]
        public void The_side_pane_and_the_Activity_panel_take_turns()
        {
            using (WidthRoot root = Root(96, 1400))
            {
                root.Change(s => s.OpenSidePane());
                Assert.True(root.SidePane.Visible);
                root.Change(s => s.OpenActivityPanel());
                Assert.False(root.SidePane.Visible);
                Assert.True(root.ActivityPanel.Visible);
                AssertTiled(root);
            }
        }

        [Fact]
        public void A_new_theme_fills_every_place()
        {
            using (WidthRoot root = Root(96, 900))
            {
                WindowTheme dark = WindowTheme.From(PackRegistry.ClayDark);
                root.ApplyTheme(dark);
                Assert.All(new[] { root, root.Sidebar, root.PageColumn, root.SidePane, root.ActivityPanel },
                    c => Assert.Equal(dark.Background, c.BackColor));
            }
        }

        [Fact]
        public void The_root_refuses_what_it_cannot_lay_out()
        {
            var page = new Panel();
            var status = new StatusLine(Light);
            Assert.Throws<ArgumentNullException>(() => new WidthRoot(null, page, status));
            Assert.Throws<ArgumentNullException>(() => new WidthRoot(Light, null, status));
            Assert.Throws<ArgumentNullException>(() => new WidthRoot(Light, page, null));
            using (WidthRoot root = Root(96, 900))
                Assert.Throws<ArgumentNullException>(() => root.Change(null));
        }
    }
}
