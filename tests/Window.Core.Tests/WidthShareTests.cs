using System;
using mbi.window.core;
using Xunit;

namespace Window.Core.Tests
{
    /// <summary>
    /// How the window's width is shared (milestone 2, part 3), by the sizes the owner approved on 2026-12-09
    /// (muhammadbayoumi/oxygen#5, issuecomment-7550606294). The first cases are the six windows the parts page draws to
    /// scale, in its approved version 1796818363-2102. The page draws them with its own copy of these rules (sz_layout in
    /// drafts/mbi-window/parts/build_parts_page.py, on oxygen's branch docs/mbi-window-study), so these cases catch a
    /// change to the core, and a later change to the page is not seen here.
    /// </summary>
    public class WidthShareTests
    {
        private static WidthShare Open(int width, int sidebar, int pane, string open)
        {
            var share = new WidthShare(width, sidebar, pane);
            if (open == "pane")
                share.OpenSidePane();
            if (open == "activity")
                share.OpenActivityPanel();
            return share;
        }

        // The parts page's six windows, drawn to scale by its sz_layout (version 1796818363-2102): the window's width,
        // the sidebar's width, the side pane's width, which panel is open; then the sidebar, page, side pane and Activity
        // panel drawn.
        [Theory]
        [InlineData(1280, 280, 280, "activity", 280, 680, 0, 320)]
        [InlineData(1040, 280, 280, "activity", 280, 440, 0, 320)]
        [InlineData(1030, 280, 280, "activity", 280, 750, 0, 0)]
        [InlineData(701, 357, 280, "pane", 0, 421, 280, 0)]
        [InlineData(700, 280, 280, "none", 0, 700, 0, 0)]
        [InlineData(600, 280, 320, "pane", 0, 320, 280, 0)]
        public void The_parts_page_s_windows_come_out_with_the_widths_it_draws(
            int width, int sidebar, int pane, string open, int sidebarDrawn, int page, int paneDrawn, int activityDrawn)
        {
            var share = Open(width, sidebar, pane, open);

            Assert.Equal(sidebarDrawn, share.SidebarWidth);
            Assert.Equal(page, share.PageWidth);
            Assert.Equal(paneDrawn, share.SidePaneWidth);
            Assert.Equal(activityDrawn, share.ActivityPanelWidth);
            Assert.Equal(sidebarDrawn > 0, share.ShowsModeSwitch);
            Assert.False(share.SidebarOverPage);
        }

        [Fact]
        public void A_new_window_has_its_sidebar_on_and_both_panels_closed()
        {
            var share = new WidthShare(1280, 280, 400);

            Assert.Equal(1280, share.Width);
            Assert.True(share.SidebarOn);
            Assert.False(share.SidebarOverPage);
            Assert.False(share.SidePaneOpen);
            Assert.False(share.ActivityPanelOpen);
            Assert.Equal(280, share.SidebarWidth);
            Assert.Equal(1000, share.PageWidth);
            Assert.Equal(0, share.SidePaneWidth);
            Assert.Equal(0, share.ActivityPanelWidth);
            Assert.True(share.ShowsModeSwitch);
        }

        [Fact]
        public void At_every_width_the_parts_add_up_to_the_window_and_the_page_keeps_its_floor()
        {
            foreach (int sidebar in new[] { 1, 280, 420, 900 })
            foreach (int pane in new[] { 280, 300, 520 })
            foreach (string open in new[] { "none", "pane", "activity" })
            foreach (bool sidebarOn in new[] { true, false })
            foreach (SidebarCollapse collapse in new[] { SidebarCollapse.Hidden, SidebarCollapse.Icons })
            {
                var share = new WidthShare(2400, sidebar, pane) { Collapse = collapse };
                if (!sidebarOn)
                    share.ToggleSidebar();
                if (open == "pane")
                    share.OpenSidePane();
                if (open == "activity")
                    share.OpenActivityPanel();

                bool sidebarShown = false, panelShown = false;
                for (int width = 0; width <= 2400; width++)
                {
                    share.Resize(width);
                    string at = width + " wide, sidebar " + sidebar + (sidebarOn ? " on" : " off") + ", pane " + pane
                                + ", " + open + " open, " + collapse;
                    int beside = share.SidebarWidth;
                    bool panelFits = !sidebarOn || width - sidebar - 320 >= 320;
                    bool room = width > 700 && width - sidebar - (open == "pane" ? pane : 0) >= 320;
                    // Off, the sidebar leaves its icons, 48 wide, where the settings choose them and the window is wider
                    // than 700 (#807); otherwise nothing.
                    bool rail = !sidebarOn && collapse == SidebarCollapse.Icons && width > 700;

                    Assert.False(share.SidebarOverPage, at);
                    Assert.True(beside + share.PageWidth + share.SidePaneWidth + share.ActivityPanelWidth == width, at);
                    Assert.True(share.PageWidth >= 0, at);
                    if (width >= WindowSizes.MinimumWidth)
                        Assert.True(share.PageWidth >= WindowSizes.PageFloor, at);
                    Assert.True(share.ActivityPanelWidth == (open == "activity" && width >= 1040 && panelFits ? 320 : 0), at);
                    if (open == "pane")
                        Assert.True(share.SidePaneWidth >= Math.Min(280, width) && share.SidePaneWidth <= pane, at);
                    else
                        Assert.True(share.SidePaneWidth == 0, at);
                    Assert.True(beside == (sidebarOn && room ? sidebar : rail ? 48 : 0), at);
                    Assert.True(share.SidebarCompact == rail, at);
                    Assert.True(share.ShowsModeSwitch == (sidebarOn && room), at);

                    // Widening never hides a part that showed at a narrower width.
                    Assert.True(!sidebarShown || beside > 0, at);
                    Assert.True(!panelShown || share.ActivityPanelWidth > 0, at);
                    sidebarShown |= beside > 0;
                    panelShown |= share.ActivityPanelWidth > 0;
                }
            }
        }

        [Fact]
        public void A_side_pane_dragged_under_280_keeps_the_floor_at_every_width()
        {
            foreach (int sidebar in new[] { 1, 280, 420 })
            {
                var share = Open(2400, sidebar, 520, "pane");
                share.DragSidePane(100);

                for (int width = 0; width <= 2400; width++)
                {
                    share.Resize(width);
                    string at = width + " wide, sidebar " + sidebar;

                    Assert.True(share.SidebarWidth + share.PageWidth + share.SidePaneWidth == width, at);
                    if (width >= WindowSizes.MinimumWidth)
                        Assert.True(share.PageWidth >= WindowSizes.PageFloor, at);
                }
            }
        }

        [Fact]
        public void The_Activity_panel_hides_under_1040_and_shows_again_when_the_window_widens()
        {
            var share = Open(1280, 280, 280, "activity");

            share.Resize(1039);
            Assert.Equal(0, share.ActivityPanelWidth);
            Assert.True(share.ActivityPanelOpen);
            Assert.Equal(759, share.PageWidth);

            share.Resize(1040);
            Assert.Equal(320, share.ActivityPanelWidth);
            Assert.Equal(440, share.PageWidth);
        }

        [Fact]
        public void The_sidebar_hides_at_700_and_shows_at_701_without_the_user_s_choice_changing()
        {
            var share = new WidthShare(701, 280, 280);
            Assert.Equal(280, share.SidebarWidth);
            Assert.Equal(421, share.PageWidth);
            Assert.True(share.ShowsModeSwitch);

            share.Resize(700);
            Assert.Equal(0, share.SidebarWidth);
            Assert.Equal(700, share.PageWidth);
            Assert.False(share.ShowsModeSwitch);
            Assert.True(share.SidebarOn);

            share.Resize(701);
            Assert.Equal(280, share.SidebarWidth);
        }

        [Fact]
        public void The_sidebar_hides_sooner_where_the_page_would_fall_under_its_floor()
        {
            Assert.Equal(480, new WidthShare(800, 480, 280).SidebarWidth);
            Assert.Equal(0, new WidthShare(800, 481, 280).SidebarWidth);

            // With the Activity panel open the sidebar counts only its own room: the panel gives way to it.
            Assert.Equal(780, Open(1100, 780, 280, "activity").SidebarWidth);
            Assert.Equal(0, Open(1100, 781, 280, "activity").SidebarWidth);

            Assert.Equal(280, Open(1280, 280, 680, "pane").SidebarWidth);
            var narrow = Open(1280, 280, 681, "pane");
            Assert.Equal(0, narrow.SidebarWidth);
            Assert.Equal(681, narrow.SidePaneWidth);
            Assert.Equal(599, narrow.PageWidth);
        }

        [Fact]
        public void The_side_pane_narrows_after_the_sidebar_hides_down_to_280_and_takes_its_width_again()
        {
            var share = Open(1000, 280, 500, "pane");
            Assert.Equal(0, share.SidebarWidth);
            Assert.Equal(500, share.SidePaneWidth);
            Assert.Equal(500, share.PageWidth);

            share.Resize(780);
            Assert.Equal(460, share.SidePaneWidth);
            Assert.Equal(320, share.PageWidth);

            share.Resize(600);
            Assert.Equal(280, share.SidePaneWidth);
            Assert.Equal(320, share.PageWidth);

            share.Resize(1280);
            Assert.Equal(280, share.SidebarWidth);
            Assert.Equal(500, share.SidePaneWidth);
            Assert.Equal(500, share.PageWidth);
        }

        [Fact]
        public void Under_the_minimum_width_the_floor_gives_way_and_no_part_goes_below_0()
        {
            var share = Open(500, 280, 400, "pane");
            Assert.Equal(280, share.SidePaneWidth);
            Assert.Equal(220, share.PageWidth);

            share.Resize(200);
            Assert.Equal(200, share.SidePaneWidth);
            Assert.Equal(0, share.PageWidth);

            share.Resize(0);
            Assert.Equal(0, share.SidebarWidth);
            Assert.Equal(0, share.SidePaneWidth);
            Assert.Equal(0, share.PageWidth);
        }

        [Fact]
        public void The_side_pane_and_the_Activity_panel_take_turns()
        {
            var share = new WidthShare(1600, 280, 400);

            share.OpenActivityPanel();
            share.OpenSidePane();
            Assert.True(share.SidePaneOpen);
            Assert.False(share.ActivityPanelOpen);
            Assert.Equal(400, share.SidePaneWidth);
            Assert.Equal(0, share.ActivityPanelWidth);

            share.OpenActivityPanel();
            Assert.True(share.ActivityPanelOpen);
            Assert.False(share.SidePaneOpen);
            Assert.Equal(320, share.ActivityPanelWidth);
            Assert.Equal(0, share.SidePaneWidth);

            share.CloseActivityPanel();
            Assert.False(share.ActivityPanelOpen);
            Assert.False(share.SidePaneOpen);
            Assert.Equal(1320, share.PageWidth);

            share.OpenSidePane();
            share.CloseSidePane();
            Assert.False(share.SidePaneOpen);
            Assert.False(share.ActivityPanelOpen);
            Assert.Equal(1320, share.PageWidth);
        }

        [Fact]
        public void Opening_an_open_panel_or_closing_a_closed_one_changes_nothing()
        {
            var share = new WidthShare(1600, 280, 400);

            share.CloseSidePane();
            share.CloseActivityPanel();
            Assert.False(share.SidePaneOpen);
            Assert.False(share.ActivityPanelOpen);
            Assert.Equal(1320, share.PageWidth);

            share.OpenSidePane();
            share.OpenSidePane();
            share.CloseActivityPanel();
            Assert.True(share.SidePaneOpen);
            Assert.False(share.ActivityPanelOpen);
            Assert.Equal(400, share.SidePaneWidth);

            share.OpenActivityPanel();
            share.OpenActivityPanel();
            share.CloseSidePane();
            Assert.True(share.ActivityPanelOpen);
            Assert.False(share.SidePaneOpen);
            Assert.Equal(320, share.ActivityPanelWidth);
        }

        [Fact]
        public void Where_the_sidebar_has_room_the_toggle_turns_it_to_its_icons_and_back()
        {
            var share = new WidthShare(1280, 280, 280);
            share.Collapse = SidebarCollapse.Icons;

            share.ToggleSidebar();
            Assert.False(share.SidebarOn);
            Assert.False(share.SidebarOverPage);
            Assert.True(share.SidebarCompact);
            Assert.Equal(48, share.SidebarWidth);
            Assert.Equal(1232, share.PageWidth);
            Assert.False(share.ShowsModeSwitch);

            share.ToggleSidebar();
            Assert.True(share.SidebarOn);
            Assert.False(share.SidebarCompact);
            Assert.Equal(280, share.SidebarWidth);
            Assert.Equal(1000, share.PageWidth);
            Assert.True(share.ShowsModeSwitch);
        }

        [Fact]
        public void Where_the_sidebar_has_no_room_the_toggle_opens_it_over_the_page_which_keeps_its_width()
        {
            var share = new WidthShare(700, 280, 280);

            share.ToggleSidebar();
            Assert.True(share.SidebarOverPage);
            Assert.True(share.SidebarOn);
            Assert.Equal(280, share.SidebarWidth);
            Assert.Equal(700, share.PageWidth);
            Assert.False(share.ShowsModeSwitch);

            share.ToggleSidebar();
            Assert.False(share.SidebarOverPage);
            Assert.False(share.SidebarOn);
            Assert.False(share.SidebarCompact);
            Assert.Equal(0, share.SidebarWidth);
            Assert.Equal(700, share.PageWidth);

            var off = new WidthShare(1280, 280, 280);
            off.ToggleSidebar();
            off.Resize(700);
            off.ToggleSidebar();
            Assert.True(off.SidebarOverPage);
            Assert.True(off.SidebarOn);
            Assert.Equal(280, off.SidebarWidth);
            off.Resize(1000);
            Assert.False(off.SidebarOverPage);
            Assert.Equal(280, off.SidebarWidth);
            Assert.Equal(720, off.PageWidth);
        }

        // The owner's choice of 2026-12-09 (#281), as Microsoft's NavigationView: provisional until Claude's toggle is
        // measured at 700 or narrower.
        [Fact]
        public void The_toggle_s_latest_press_decides_whether_the_sidebar_shows_once_there_is_room()
        {
            var opened = new WidthShare(1280, 280, 280) { Collapse = SidebarCollapse.Icons };
            opened.ToggleSidebar();
            opened.Resize(700);
            opened.ToggleSidebar();
            opened.Resize(1280);
            Assert.False(opened.SidebarOverPage);
            Assert.True(opened.SidebarOn);
            Assert.Equal(280, opened.SidebarWidth);
            Assert.Equal(1000, opened.PageWidth);
            Assert.True(opened.ShowsModeSwitch);
            opened.Resize(700);
            Assert.False(opened.SidebarOverPage);
            Assert.Equal(0, opened.SidebarWidth);

            var closed = new WidthShare(1280, 280, 280) { Collapse = SidebarCollapse.Icons };
            closed.Resize(700);
            closed.ToggleSidebar();
            closed.ToggleSidebar();
            closed.Resize(1280);
            Assert.False(closed.SidebarOn);
            Assert.True(closed.SidebarCompact);
            Assert.Equal(48, closed.SidebarWidth);
            Assert.Equal(1232, closed.PageWidth);
            Assert.False(closed.ShowsModeSwitch);
        }

        // The owner's choice of 2026-12-09 (#281). A 420 sidebar is one the owner's Claude had; as built before, it hid
        // at 1,059 and came back at 1,039.
        [Fact]
        public void The_Activity_panel_gives_way_to_a_sidebar_that_is_on_so_no_part_comes_back_as_the_window_narrows()
        {
            var share = Open(1100, 420, 280, "activity");
            share.Collapse = SidebarCollapse.Icons;
            Assert.Equal(420, share.SidebarWidth);
            Assert.Equal(320, share.ActivityPanelWidth);
            Assert.Equal(360, share.PageWidth);

            share.Resize(1060);
            Assert.Equal(420, share.SidebarWidth);
            Assert.Equal(320, share.ActivityPanelWidth);
            Assert.Equal(320, share.PageWidth);

            share.Resize(1059);
            Assert.Equal(420, share.SidebarWidth);
            Assert.Equal(0, share.ActivityPanelWidth);
            Assert.Equal(639, share.PageWidth);
            Assert.True(share.ActivityPanelOpen);
            Assert.True(share.ShowsModeSwitch);

            // With the sidebar off nothing holds the panel back, and the toggle turns the sidebar on again beside it.
            share.ToggleSidebar();
            Assert.Equal(48, share.SidebarWidth);
            Assert.Equal(320, share.ActivityPanelWidth);
            Assert.Equal(691, share.PageWidth);
            share.ToggleSidebar();
            Assert.False(share.SidebarOverPage);
            Assert.Equal(420, share.SidebarWidth);
            Assert.Equal(0, share.ActivityPanelWidth);

            share.Resize(1040);
            Assert.Equal(420, share.SidebarWidth);
            Assert.Equal(0, share.ActivityPanelWidth);
            Assert.Equal(620, share.PageWidth);

            // A sidebar too wide to fit even alone still holds the panel back, so the panel does not come back either.
            var wide = Open(1100, 781, 280, "activity");
            Assert.Equal(0, wide.SidebarWidth);
            Assert.Equal(0, wide.ActivityPanelWidth);
            Assert.Equal(1100, wide.PageWidth);
            wide.Resize(1101);
            Assert.Equal(781, wide.SidebarWidth);
            Assert.Equal(0, wide.ActivityPanelWidth);
            Assert.Equal(320, wide.PageWidth);
            wide.Resize(1421);
            Assert.Equal(781, wide.SidebarWidth);
            Assert.Equal(320, wide.ActivityPanelWidth);
            Assert.Equal(320, wide.PageWidth);
        }

        [Fact]
        public void The_sidebar_over_the_page_closes_once_it_has_room_and_does_not_come_back_by_itself()
        {
            var resized = new WidthShare(700, 280, 280);
            resized.ToggleSidebar();
            resized.Resize(1000);
            Assert.False(resized.SidebarOverPage);
            Assert.Equal(280, resized.SidebarWidth);
            Assert.Equal(720, resized.PageWidth);
            Assert.True(resized.ShowsModeSwitch);
            resized.Resize(700);
            Assert.False(resized.SidebarOverPage);
            Assert.Equal(0, resized.SidebarWidth);

            // The Activity panel gives way to the sidebar, so closing it or opening the side pane never gives room;
            // opening the Activity panel closes the side pane, which does.
            var swapped = Open(900, 400, 400, "pane");
            swapped.ToggleSidebar();
            Assert.True(swapped.SidebarOverPage);
            swapped.OpenActivityPanel();
            Assert.False(swapped.SidebarOverPage);
            Assert.Equal(400, swapped.SidebarWidth);
            Assert.Equal(500, swapped.PageWidth);

            var dragged = Open(1000, 400, 400, "pane");
            dragged.ToggleSidebar();
            Assert.True(dragged.SidebarOverPage);
            dragged.DragSidePane(280);
            Assert.False(dragged.SidebarOverPage);
            Assert.Equal(400, dragged.SidebarWidth);
            Assert.Equal(320, dragged.PageWidth);

            var shut = Open(1000, 400, 400, "pane");
            shut.ToggleSidebar();
            shut.CloseSidePane();
            Assert.False(shut.SidebarOverPage);
            Assert.Equal(400, shut.SidebarWidth);
        }

        [Fact]
        public void Opening_a_panel_that_takes_the_sidebar_s_room_leaves_it_hidden_not_over_the_page()
        {
            var share = new WidthShare(900, 280, 400);

            share.OpenSidePane();

            Assert.Equal(0, share.SidebarWidth);
            Assert.False(share.SidebarOverPage);
            Assert.True(share.SidebarOn);
            Assert.Equal(400, share.SidePaneWidth);
            Assert.Equal(500, share.PageWidth);
        }

        [Fact]
        public void Dragging_the_side_pane_s_edge_stops_at_280_and_where_the_page_would_fall_under_320()
        {
            var share = Open(1280, 280, 400, "pane");

            share.DragSidePane(900);
            Assert.Equal(680, share.SidePaneWidth);
            Assert.Equal(320, share.PageWidth);
            Assert.Equal(280, share.SidebarWidth);

            share.DragSidePane(100);
            Assert.Equal(280, share.SidePaneWidth);
            Assert.Equal(720, share.PageWidth);

            share.DragSidePane(500);
            share.Resize(1600);
            Assert.Equal(500, share.SidePaneWidth);

            var hidden = Open(780, 280, 280, "pane");
            Assert.Equal(0, hidden.SidebarWidth);
            hidden.DragSidePane(600);
            Assert.Equal(460, hidden.SidePaneWidth);
            Assert.Equal(320, hidden.PageWidth);

            // A drag under 280 keeps 280, so the sidebar's room is still counted with the pane at 280.
            var floor = Open(860, 280, 400, "pane");
            floor.DragSidePane(100);
            Assert.Equal(280, floor.SidePaneWidth);
            Assert.Equal(0, floor.SidebarWidth);
            Assert.Equal(580, floor.PageWidth);

            // At the sidebar's room edge: 879 - 280 - 280 = 319, one short of the floor, so it stays hidden until 880.
            var edge = Open(879, 280, 400, "pane");
            edge.DragSidePane(100);
            Assert.Equal(0, edge.SidebarWidth);
            Assert.Equal(280, edge.SidePaneWidth);
            Assert.Equal(599, edge.PageWidth);
            edge.Resize(880);
            Assert.Equal(280, edge.SidebarWidth);
            Assert.Equal(320, edge.PageWidth);

            // The sidebar over the page takes none of the page's width, so the drag's limit does not count it.
            var over = Open(1000, 400, 400, "pane");
            over.ToggleSidebar();
            over.DragSidePane(600);
            Assert.Equal(600, over.SidePaneWidth);
            Assert.Equal(400, over.PageWidth);
            Assert.True(over.SidebarOverPage);

            var tiny = Open(500, 280, 280, "pane");
            tiny.DragSidePane(400);
            Assert.Equal(280, tiny.SidePaneWidth);
            Assert.Equal(220, tiny.PageWidth);
            tiny.DragSidePane(int.MinValue);
            Assert.Equal(280, tiny.SidePaneWidth);
        }

        [Fact]
        public void Dragging_a_closed_side_pane_is_refused()
        {
            var share = new WidthShare(1280, 280, 400);

            Assert.Throws<InvalidOperationException>(() => share.DragSidePane(500));
            share.OpenActivityPanel();
            Assert.Throws<InvalidOperationException>(() => share.DragSidePane(500));
            share.OpenSidePane();
            Assert.Equal(400, share.SidePaneWidth);
        }

        [Fact]
        public void Widths_that_cannot_be_are_refused()
        {
            Assert.Equal("width", Assert.Throws<ArgumentOutOfRangeException>(() => new WidthShare(-1, 280, 280)).ParamName);
            Assert.Equal("sidebarWidth", Assert.Throws<ArgumentOutOfRangeException>(() => new WidthShare(1280, 0, 280)).ParamName);
            Assert.Equal("sidePaneWidth", Assert.Throws<ArgumentOutOfRangeException>(() => new WidthShare(1280, 280, 279)).ParamName);

            var share = new WidthShare(0, 1, 280);
            share.Resize(1280);
            Assert.Equal("width", Assert.Throws<ArgumentOutOfRangeException>(() => share.Resize(-1)).ParamName);
            Assert.Equal(1280, share.Width);
            Assert.Equal(1, share.SidebarWidth);
        }

        [Fact]
        public void Widths_too_large_to_add_up_in_an_int_do_not_wrap_around()
        {
            var share = Open(2000, int.MaxValue, int.MaxValue, "pane");

            Assert.Equal(0, share.SidebarWidth);
            Assert.Equal(1680, share.SidePaneWidth);
            Assert.Equal(320, share.PageWidth);
        }
        // The owner's decision of 2026-12-18 (#807 -7846441125, -7846513733): a sidebar turned off hides fully, as Claude's
        // does, unless the window's settings choose its icons. Hidden is the default.
        [Fact]
        public void Off_the_sidebar_hides_fully_by_default_as_Claude_s_does()
        {
            var share = new WidthShare(1280, WindowSizes.SidebarWidth, WindowSizes.SidePaneWidth);
            Assert.Equal(SidebarCollapse.Hidden, share.Collapse);

            share.ToggleSidebar();
            Assert.False(share.SidebarCompact);
            Assert.False(share.SidebarOpen);
            Assert.Equal(0, share.SidebarWidth);
            Assert.Equal(1280, share.PageWidth);

            share.Resize(701);
            Assert.Equal(0, share.SidebarWidth);
            Assert.Equal(701, share.PageWidth);

            share.Resize(1280);
            share.ToggleSidebar();
            Assert.True(share.SidebarOpen);
            Assert.Equal(WindowSizes.SidebarWidth, share.SidebarWidth);
            Assert.Equal(960, share.PageWidth);
        }

        [Fact]
        public void The_collapse_mode_changes_what_a_sidebar_turned_off_leaves_and_nothing_else()
        {
            var share = new WidthShare(1280, WindowSizes.SidebarWidth, 320);
            share.OpenSidePane();
            share.ToggleSidebar();
            Assert.Equal(0, share.SidebarWidth);
            Assert.Equal(960, share.PageWidth);

            share.Collapse = SidebarCollapse.Icons;
            Assert.True(share.SidebarCompact);
            Assert.Equal(48, share.SidebarWidth);
            Assert.Equal(912, share.PageWidth);
            Assert.Equal(320, share.SidePaneWidth);
            Assert.False(share.SidebarOn);

            share.Collapse = SidebarCollapse.Hidden;
            Assert.False(share.SidebarCompact);
            Assert.Equal(0, share.SidebarWidth);

            // On, the mode does not show.
            share.ToggleSidebar();
            share.Collapse = SidebarCollapse.Icons;
            Assert.True(share.SidebarOpen);
            Assert.Equal(WindowSizes.SidebarWidth, share.SidebarWidth);
        }

        // At 700 or narrower the sidebar has no room in either mode: the toggle opens it over the page and closes it.
        [Theory]
        [InlineData(SidebarCollapse.Hidden)]
        [InlineData(SidebarCollapse.Icons)]
        public void At_700_the_toggle_opens_the_sidebar_over_the_page_in_either_mode(SidebarCollapse mode)
        {
            var share = new WidthShare(700, WindowSizes.SidebarWidth, WindowSizes.SidePaneWidth) { Collapse = mode };
            Assert.Equal(0, share.SidebarWidth);
            share.ToggleSidebar();
            Assert.True(share.SidebarOverPage);
            Assert.Equal(WindowSizes.SidebarWidth, share.SidebarWidth);
            Assert.Equal(700, share.PageWidth);
            share.ToggleSidebar();
            Assert.False(share.SidebarOverPage);
            Assert.Equal(0, share.SidebarWidth);
        }

        [Fact]
        public void A_collapse_mode_that_is_not_one_of_the_two_is_refused()
        {
            var share = new WidthShare(1280, WindowSizes.SidebarWidth, WindowSizes.SidePaneWidth);
            Assert.Throws<ArgumentOutOfRangeException>(() => share.Collapse = (SidebarCollapse)7);
            Assert.Equal(SidebarCollapse.Hidden, share.Collapse);
        }

            // The sidebar's icons, 48 wide: NavigationView's CompactPaneLength in Left mode, which its menu button closes the
        // open pane to (#181 -7741202976, Oxygen's mandate; #807). The width rule stays the owner's 700.
        [Fact]
        public void Off_the_sidebar_leaves_its_icons_48_wide_wider_than_700_and_nothing_at_700_or_narrower()
        {
            var share = new WidthShare(1280, WindowSizes.SidebarWidth, WindowSizes.SidePaneWidth);
            share.Collapse = SidebarCollapse.Icons;
            share.ToggleSidebar();

            share.Resize(701);
            Assert.True(share.SidebarCompact);
            Assert.Equal(WindowSizes.SidebarCompactWidth, share.SidebarWidth);
            Assert.Equal(653, share.PageWidth);

            share.Resize(700);
            Assert.False(share.SidebarCompact);
            Assert.Equal(0, share.SidebarWidth);
            Assert.Equal(700, share.PageWidth);

            share.Resize(701);
            Assert.True(share.SidebarCompact);
            Assert.Equal(48, share.SidebarWidth);
        }

        [Fact]
        public void The_icons_keep_their_48_beside_an_open_side_pane_which_narrows_for_the_page_s_floor()
        {
            var share = new WidthShare(1280, WindowSizes.SidebarWidth, 520);
            share.Collapse = SidebarCollapse.Icons;
            share.ToggleSidebar();
            share.OpenSidePane();

            share.Resize(701);
            Assert.True(share.SidebarCompact);
            Assert.Equal(48, share.SidebarWidth);
            Assert.Equal(333, share.SidePaneWidth);
            Assert.Equal(320, share.PageWidth);

            // The side pane's drag stops where the page would fall under its floor, the icons counted.
            share.Resize(1000);
            share.DragSidePane(900);
            Assert.Equal(632, share.SidePaneWidth);
            Assert.Equal(320, share.PageWidth);
            // What the drag stored, not only what is drawn: wider, the pane keeps the 632 it stopped at (gate SHOULD-1).
            share.Resize(1280);
            Assert.Equal(632, share.SidePaneWidth);
        }

        [Fact]
        public void Where_the_sidebar_has_no_room_its_icons_turn_to_the_sidebar_over_the_page()
        {
            // 760 - 320 - 320 leaves 120: no room for the open sidebar beside the side pane.
            var share = new WidthShare(1280, WindowSizes.SidebarWidth, 320);
            share.Collapse = SidebarCollapse.Icons;
            share.ToggleSidebar();
            share.OpenSidePane();
            share.Resize(760);
            Assert.True(share.SidebarCompact);

            share.ToggleSidebar();
            Assert.True(share.SidebarOverPage);
            Assert.False(share.SidebarCompact);
            Assert.Equal(320, share.SidebarWidth);
            Assert.Equal(440, share.PageWidth);

            share.ToggleSidebar();
            Assert.False(share.SidebarOverPage);
            Assert.True(share.SidebarCompact);
            Assert.Equal(48, share.SidebarWidth);
        }

        [Fact]
        public void A_new_window_shows_its_sidebar_open_not_its_icons()
        {
            Assert.False(new WidthShare(1280, 320, 320).SidebarCompact);
            Assert.False(new WidthShare(701, 320, 320).SidebarCompact);
            Assert.False(new WidthShare(700, 320, 320).SidebarCompact);
        }

        // What the toggle's next press closes: the sidebar open at its full width, beside the page or over it. On and
        // hidden at 700, or as icons, it is not open, and a press opens it (#824's gate, quality MUST-1).
        [Fact]
        public void The_sidebar_is_open_only_where_it_shows_at_its_full_width()
        {
            var share = new WidthShare(1000, WindowSizes.SidebarWidth, WindowSizes.SidePaneWidth);
            share.Collapse = SidebarCollapse.Icons;
            Assert.True(share.SidebarOpen);
            share.ToggleSidebar();
            Assert.True(share.SidebarCompact);
            Assert.False(share.SidebarOpen);
            share.ToggleSidebar();
            share.Resize(700);
            Assert.True(share.SidebarOn);
            Assert.Equal(0, share.SidebarWidth);
            Assert.False(share.SidebarOpen);
            share.ToggleSidebar();
            Assert.True(share.SidebarOverPage);
            Assert.True(share.SidebarOpen);
            share.ToggleSidebar();
            Assert.False(share.SidebarOpen);
        }

        [Fact]
        public void A_sidebar_on_with_no_room_beside_a_side_pane_is_not_open()
        {
            var share = new WidthShare(701, WindowSizes.SidebarWidth, WindowSizes.SidePaneWidth);
            share.OpenSidePane();
            Assert.True(share.SidebarOn);
            Assert.Equal(0, share.SidebarWidth);
            Assert.False(share.SidebarOpen);
        }
    }
}
