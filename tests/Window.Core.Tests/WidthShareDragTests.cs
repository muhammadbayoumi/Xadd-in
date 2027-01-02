using System;
using mbi.window.core;
using Xunit;

namespace Window.Core.Tests
{
    /// <summary>
    /// How the window's width is shared where the user drags its two edges: the web window (#1969, 2.2). The widths are
    /// the owner's of 2026-12-26, and shares() in docs/platform/pages/2026-12-26-web-window-frame/frame.js gives the same
    /// ones. Today's window is held by <see cref="WidthShareTests"/>, which did not change.
    /// </summary>
    public class WidthShareDragTests
    {
        private static WidthShare Open(int width, string open = "nothing", int? sidebar = null, int? pane = null)
        {
            WidthShare share = WidthShare.WithDraggedEdges(width, sidebar, pane);
            if (open == "pane") share.OpenSidePane();
            if (open == "activity") share.OpenActivityPanel();
            return share;
        }

        // The parts as the issue's table writes them: sidebar / page / the pane or the Activity panel.
        private static string Parts(WidthShare share)
            => share.SidebarWidth + " / " + share.PageWidth + " / " + (share.SidePaneWidth + share.ActivityPanelWidth);

        // ---------- the share ----------

        [Theory]
        [InlineData(600, "0 / 600 / 0", "0 / 320 / 280", "0 / 320 / 280", "0 / 600 / 0")]
        [InlineData(700, "0 / 700 / 0", "0 / 368 / 332", "0 / 368 / 332", "0 / 700 / 0")]
        [InlineData(701, "320 / 381 / 0", "0 / 369 / 332", "0 / 369 / 332", "320 / 381 / 0")]
        [InlineData(867, "320 / 547 / 0", "0 / 535 / 332", "0 / 535 / 332", "320 / 547 / 0")]
        [InlineData(868, "320 / 548 / 0", "216 / 320 / 332", "0 / 536 / 332", "320 / 548 / 0")]
        [InlineData(900, "320 / 580 / 0", "248 / 320 / 332", "0 / 568 / 332", "320 / 580 / 0")]
        [InlineData(972, "320 / 652 / 0", "320 / 320 / 332", "0 / 640 / 332", "320 / 652 / 0")]
        [InlineData(1040, "320 / 720 / 0", "320 / 388 / 332", "0 / 708 / 332", "320 / 400 / 320")]
        [InlineData(1100, "320 / 780 / 0", "320 / 448 / 332", "0 / 768 / 332", "320 / 460 / 320")]
        public void A_window_that_opens_with_nothing_dragged_narrows_its_sidebar_and_then_hides_it(
            int width, string nothing, string pane, string paneSidebarOff, string activity)
        {
            Assert.Equal(nothing, Parts(Open(width)));
            Assert.Equal(pane, Parts(Open(width, "pane")));
            WidthShare off = Open(1700);
            off.ToggleSidebar();
            off.OpenSidePane();
            off.Resize(width);
            Assert.Equal(paneSidebarOff, Parts(off));
            Assert.Equal(activity, Parts(Open(width, "activity")));
        }

        [Theory]
        [InlineData(700, "pane", "0 / 320 / 380")]
        [InlineData(867, "pane", "0 / 367 / 500")]
        [InlineData(868, "pane", "216 / 320 / 332")]
        [InlineData(1040, "pane", "388 / 320 / 332")]
        [InlineData(1100, "pane", "420 / 320 / 360")]
        [InlineData(1040, "activity", "400 / 320 / 320")]
        public void Kept_widths_give_way_the_pane_first_then_the_sidebar(int width, string open, string parts)
        {
            Assert.Equal(parts, Parts(Open(width, open, 420, 500)));
        }

        [Fact]
        public void In_every_window_the_parts_add_up_and_a_drag_leaves_the_page_its_floor_and_the_other_part_its_width()
        {
            foreach (string open in new[] { "nothing", "pane", "activity" })
            foreach (int sidebar in new[] { 216, 320, 420 })
            foreach (int pane in new[] { 332, 500, 900 })
            foreach (int to in new[] { int.MinValue, 250, 400, int.MaxValue })
            foreach (bool dragSidebar in new[] { true, false })
            for (int width = 0; width <= 1700; width++)
            {
                WidthShare share = Open(width, open, sidebar, pane);
                Holds(share, width, "opened");
                int other = dragSidebar ? share.SidePaneWidth + share.ActivityPanelWidth : share.SidebarWidth;

                if (dragSidebar) share.DragSidebar(to);
                else share.DragSidePane(to);

                Holds(share, width, "dragged to " + to);
                int now = dragSidebar ? share.SidePaneWidth + share.ActivityPanelWidth : share.SidebarWidth;
                if (now != other) Assert.Fail(Case(share, "the other part was " + other));
            }
        }

        private static void Holds(WidthShare share, int width, string what)
        {
            int sum = share.SidebarWidth + share.PageWidth + share.SidePaneWidth + share.ActivityPanelWidth;
            bool sidebar = share.SidebarWidth == 0 || (share.SidebarWidth >= 216 && share.SidebarWidth <= 420);
            // Under 600 an open pane has the page's room: nothing of it is squeezed (#2336).
            bool whole = !share.SidePaneOpen || width >= 600 || (share.Expanded && share.PageWidth == 0 && share.SidePaneWidth == width);
            if (sum != width || !sidebar || !whole || (width >= 600 && share.PageWidth < 320)) Assert.Fail(Case(share, what));
        }

        private static string Case(WidthShare share, string what) => share.Width + " " + what + ": " + Parts(share);

        [Theory]
        [InlineData(1100, "0 / 608 / 492")]
        [InlineData(869, "0 / 429 / 440")]
        [InlineData(868, "0 / 428 / 440")]
        public void A_drawing_shares_only_the_width_freed_by_this_collapse(int width, string collapsed)
        {
            WidthShare share = Open(width, "pane");
            string original = Parts(share);
            share.ToggleSidebar(shareWithPane: true);
            Assert.Equal(collapsed, Parts(share));
            Assert.Null(share.KeptSidePaneWidth);
            share.Resize(600);
            Assert.Equal("0 / 320 / 280", Parts(share));
            share.Resize(width);
            Assert.Equal(collapsed, Parts(share));
            share.ToggleSidebar();
            Assert.Equal(original, Parts(share));
            share.ToggleSidebar();
            Assert.Equal(332, share.SidePaneWidth);
        }

        [Fact]
        public void A_kept_or_dragged_pane_width_wins_until_reset()
        {
            WidthShare share = Open(1100, "pane", pane: 410);
            share.ToggleSidebar(shareWithPane: true);
            Assert.Equal("0 / 690 / 410", Parts(share));
            Assert.Equal(410, share.KeptSidePaneWidth);
            share.ToggleSidebar();
            share.RestoreSidePaneWidth();
            share.ToggleSidebar(shareWithPane: true);
            Assert.Equal(492, share.SidePaneWidth);
            share.DragSidePane(430);
            share.ToggleSidebar();
            Assert.Equal(430, share.SidePaneWidth);
            share.ToggleSidebar(shareWithPane: true);
            Assert.Equal(430, share.SidePaneWidth);
            Assert.Equal(430, share.KeptSidePaneWidth);

            // Also dragged back to where it opens, and after a restart.
            share.DragSidePane(332);
            share = Open(1100, "pane", pane: share.KeptSidePaneWidth);
            share.ToggleSidebar(shareWithPane: true);
            Assert.Equal(332, share.SidePaneWidth);
            share.RestoreSidePaneWidth();
            Assert.Null(share.KeptSidePaneWidth);
        }

        [Fact]
        public void A_sidebar_over_the_drawing_returns_the_extra_width_only_when_it_docks()
        {
            WidthShare share = Open(1100, "pane");
            share.ToggleSidebar(shareWithPane: true);
            share.Resize(850);
            share.ToggleSidebar();
            Assert.True(share.SidebarOverPage);
            Assert.Equal(492, share.SidePaneWidth);
            share.Resize(1100);
            Assert.Equal("320 / 448 / 332", Parts(share));
        }

        [Fact]
        public void The_sidebar_over_the_page_and_the_original_window_never_share()
        {
            WidthShare over = Open(867, "pane");
            over.ToggleSidebar(shareWithPane: true);
            Assert.True(over.SidebarOverPage);
            over.ToggleSidebar(shareWithPane: true);
            Assert.Equal("0 / 535 / 332", Parts(over));

            var original = new WidthShare(1100, 320, 332);
            original.OpenSidePane();
            original.ToggleSidebar(shareWithPane: true);
            Assert.Equal("0 / 768 / 332", Parts(original));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_closed_pane_comes_back_at_its_own_width(bool byActivity)
        {
            WidthShare share = Open(1100, "pane");
            share.ToggleSidebar(shareWithPane: true);
            Assert.Equal(492, share.SidePaneWidth);
            if (byActivity) share.OpenActivityPanel();
            else share.CloseSidePane();
            share.OpenSidePane();
            Assert.Equal(332, share.SidePaneWidth);
        }

        // ---------- the drags ----------

        [Fact]
        public void The_sidebar_stops_at_216_and_at_420_and_where_the_page_is_320()
        {
            WidthShare alone = Open(1280);
            Assert.Equal(420, alone.SidebarDragLimit);
            alone.DragSidebar(100);
            Assert.Equal(216, alone.SidebarWidth);
            alone.DragSidebar(900);
            Assert.Equal(420, alone.SidebarWidth);

            WidthShare besideThePane = Open(1000, "pane");
            Assert.Equal(348, besideThePane.SidebarDragLimit);
            besideThePane.DragSidebar(900);
            Assert.Equal("348 / 320 / 332", Parts(besideThePane));

            WidthShare besideActivity = Open(1040, "activity");
            Assert.Equal(400, besideActivity.SidebarDragLimit);
            besideActivity.DragSidebar(900);
            Assert.Equal("400 / 320 / 320", Parts(besideActivity));
            Assert.Equal(400, besideActivity.KeptSidebarWidth);
        }

        [Fact]
        public void The_pane_stops_at_332_and_where_the_page_is_320()
        {
            WidthShare share = Open(1100, "pane");
            Assert.Equal(460, share.SidePaneDragLimit);

            share.DragSidePane(2000);
            Assert.Equal("320 / 320 / 460", Parts(share));
            share.DragSidePane(0);
            Assert.Equal("320 / 448 / 332", Parts(share));
        }

        [Fact]
        public void A_sidebar_dragged_narrower_gives_its_room_to_the_page_and_does_not_push_the_panes_edge()
        {
            WidthShare share = Open(1100, "pane", null, 700);
            Assert.Equal("320 / 320 / 460", Parts(share));

            share.DragSidebar(250);

            Assert.Equal("250 / 390 / 460", Parts(share));
            Assert.Equal(460, share.KeptSidePaneWidth);
        }

        [Fact]
        public void A_drag_that_does_not_move_the_edge_keeps_the_users_width()
        {
            WidthShare share = Open(900, "pane");
            Assert.Equal("248 / 320 / 332", Parts(share));

            share.DragSidebar(249);

            Assert.Equal("248 / 320 / 332", Parts(share));
            share.Resize(1100);
            Assert.Equal(320, share.SidebarWidth);

            // The window leaves the pane under 332 here, so its edge is not dragged.
            WidthShare narrow = Open(620, "pane", null, 500);
            Assert.Equal(300, narrow.SidePaneDragLimit);
            narrow.DragSidePane(310);
            Assert.Equal(300, narrow.SidePaneWidth);
            Assert.Equal(500, narrow.KeptSidePaneWidth);
        }

        [Fact]
        public void Beside_an_expanded_pane_the_sidebar_leaves_room_for_the_page_and_the_pane_to_come_back()
        {
            WidthShare wide = Open(1100, "pane");
            wide.ToggleExpand();
            Assert.Equal(420, wide.SidebarDragLimit);
            wide.DragSidebar(400);
            Assert.Equal(400, wide.SidebarWidth);

            WidthShare share = Open(1000, "pane");
            share.ToggleExpand();
            Assert.Equal(share.SidePaneWidth, share.SidePaneDragLimit);
            share.DragSidePane(400);
            Assert.Equal("320 / 0 / 680", Parts(share));
            Assert.Null(share.KeptSidePaneWidth);
            Assert.Equal(348, share.SidebarDragLimit);
            share.DragSidebar(900);
            Assert.Equal("348 / 0 / 652", Parts(share));

            share.ToggleExpand();
            Assert.Equal("348 / 320 / 332", Parts(share));
        }

        [Fact]
        public void A_sidebar_that_is_not_beside_the_page_is_not_dragged()
        {
            WidthShare off = Open(1280);
            off.ToggleSidebar();
            Assert.Equal(0, off.SidebarDragLimit);
            off.DragSidebar(400);
            Assert.Null(off.KeptSidebarWidth);

            off.Collapse = SidebarCollapse.Icons;
            Assert.Equal(48, off.SidebarDragLimit);
            off.DragSidebar(400);
            Assert.Null(off.KeptSidebarWidth);

            // Its icons count beside the pane: at 900 the pane goes as far as 532.
            off.Resize(900);
            off.OpenSidePane();
            Assert.Equal("48 / 520 / 332", Parts(off));
            Assert.Equal(532, off.SidePaneDragLimit);

            // Beside the pane at 800 it is hidden, and its button opens it over the page, which keeps its width.
            WidthShare over = Open(800, "pane", 400);
            Assert.Equal("0 / 468 / 332", Parts(over));
            over.ToggleSidebar();
            Assert.True(over.SidebarOverPage);
            Assert.Equal("400 / 468 / 332", Parts(over));
            Assert.Equal(400, over.SidebarDragLimit);
            over.DragSidebar(300);
            Assert.Equal(400, over.SidebarWidth);
            Assert.Equal(400, over.KeptSidebarWidth);

            WidthShare closed = Open(1280);
            Assert.Equal(0, closed.SidePaneDragLimit);
            closed.DragSidePane(500);
            Assert.Null(closed.KeptSidePaneWidth);
        }

        [Fact]
        public void A_double_click_gives_an_edge_its_opening_width_back()
        {
            WidthShare share = Open(1700, "pane", 400, 600);
            Assert.Equal("400 / 700 / 600", Parts(share));

            share.RestoreSidebarWidth();
            Assert.Equal("320 / 780 / 600", Parts(share));
            share.RestoreSidePaneWidth();
            Assert.Equal("320 / 1048 / 332", Parts(share));
            Assert.Null(share.KeptSidebarWidth);
            Assert.Null(share.KeptSidePaneWidth);
        }

        [Fact]
        public void The_edge_answers_while_the_pane_holds_the_lent_width()
        {
            Assert.Equal(430, Lent(share => share.DragSidePane(430)));
            Assert.Equal(332, Lent(share => share.DragSidePane(332)));
            Assert.Equal(332, Lent(share => share.RestoreSidePaneWidth()));

            static int Lent(Action<WidthShare> then)
            {
                WidthShare share = Open(1100, "pane");
                share.ToggleSidebar(shareWithPane: true);
                Assert.Equal(492, share.SidePaneWidth);
                then(share);
                return share.SidePaneWidth;
            }
        }

        [Fact]
        public void An_expanded_or_a_closed_pane_is_lent_no_width()
        {
            WidthShare expanded = Open(1100, "pane");
            expanded.ToggleExpand();
            expanded.ToggleSidebar(shareWithPane: true);
            expanded.ToggleExpand();
            Assert.Equal(332, expanded.SidePaneWidth);

            WidthShare closed = Open(1100);
            closed.ToggleSidebar(shareWithPane: true);
            closed.OpenSidePane();
            Assert.Equal(332, closed.SidePaneWidth);
        }

        // ---------- what is kept ----------

        [Theory]
        [InlineData(100, 280, 216, 332)]
        [InlineData(420, 500, 420, 500)]
        [InlineData(int.MaxValue, int.MinValue, 420, 332)]
        [InlineData(320, 332, null, 332)]
        [InlineData(null, null, null, null)]
        public void Kept_widths_from_a_file_take_the_nearest_the_edges_go_to(int? sidebar, int? pane, int? keptSidebar, int? keptPane)
        {
            WidthShare share = Open(1280, "pane", sidebar, pane);

            Assert.Equal(keptSidebar, share.KeptSidebarWidth);
            Assert.Equal(keptPane, share.KeptSidePaneWidth);
        }

        [Fact]
        public void The_windows_own_width_never_changes_what_is_kept()
        {
            WidthShare share = Open(1700, "pane", 400, 600);

            foreach (int width in new[] { 868, 600, 0, 1040, 1700 }) share.Resize(width);

            Assert.Equal(400, share.KeptSidebarWidth);
            Assert.Equal(600, share.KeptSidePaneWidth);
            Assert.Equal("400 / 700 / 600", Parts(share));
        }

        [Fact]
        public void A_window_has_a_width_of_0_or_more()
        {
            Assert.Equal("width", Assert.Throws<ArgumentOutOfRangeException>(() => WidthShare.WithDraggedEdges(-1, null, null)).ParamName);
        }

        // ---------- under the minimum width ----------

        // The web window is under 600 where its screen is too small for its smallest one, as where Windows' text is big: 1920 at
        // 150 % with a text of 225 % leaves 569 (#2336). The open pane then has the page's room, as an expanded one does.
        [Theory]
        [InlineData(600, false, "0 / 320 / 280")]
        [InlineData(599, true, "0 / 0 / 599")]
        [InlineData(320, true, "0 / 0 / 320")]
        [InlineData(0, true, "0 / 0 / 0")]
        public void A_web_window_under_600_shows_its_open_pane_expanded(int width, bool expanded, string parts)
        {
            WidthShare share = Open(width, "pane", 400, 600);

            Assert.Equal(expanded, share.Expanded);
            Assert.Equal(parts, Parts(share));

            // No edge is dragged there, and what the user kept stays.
            Assert.Equal(0, share.SidebarDragLimit);
            Assert.Equal(share.SidePaneWidth, share.SidePaneDragLimit);
            share.DragSidebar(300);
            share.DragSidePane(300);
            Assert.Equal(parts, Parts(share));
            Assert.Equal(400, share.KeptSidebarWidth);
            Assert.Equal(600, share.KeptSidePaneWidth);
        }

        [Fact]
        public void Under_600_a_closed_pane_leaves_the_page_the_window()
        {
            Assert.Equal("0 / 599 / 0", Parts(Open(599)));

            // Closed while it had the page's room: it is not expanded when it opens again, wider.
            WidthShare share = Open(599, "pane");
            Assert.True(share.Expanded);
            share.CloseSidePane();
            Assert.False(share.Expanded);
            Assert.Equal("0 / 599 / 0", Parts(share));
            share.Resize(1100);
            share.OpenSidePane();
            Assert.Equal("320 / 448 / 332", Parts(share));
            Assert.False(share.Expanded);
        }

        [Fact]
        public void ToggleExpand_changes_nothing_under_600_and_the_users_choice_comes_back()
        {
            WidthShare share = Open(599, "pane");
            share.ToggleExpand();
            Assert.True(share.Expanded);
            Assert.Equal("0 / 0 / 599", Parts(share));

            share.Resize(1100);
            Assert.False(share.Expanded);
            Assert.Equal("320 / 448 / 332", Parts(share));
        }

        [Fact]
        public void What_the_user_expanded_is_expanded_under_600_and_above()
        {
            WidthShare share = Open(1100, "pane");
            share.ToggleExpand();
            foreach (int width in new[] { 599, 0, 1100 })
            {
                share.Resize(width);
                Assert.True(share.Expanded);
                Assert.Equal(0, share.PageWidth);
            }
            Assert.Equal("320 / 0 / 780", Parts(share));
            share.ToggleExpand();
            Assert.Equal("320 / 448 / 332", Parts(share));
        }

        [Fact]
        public void Under_600_the_sidebar_still_opens_over_the_pane_that_keeps_the_whole_width()
        {
            WidthShare share = Open(599, "pane");
            share.ToggleSidebar();
            Assert.True(share.SidebarOverPage);
            Assert.Equal("320 / 0 / 599", Parts(share));
            Assert.Equal(320, share.SidebarDragLimit);

            // As anywhere else, it closes once there is room for it beside the page.
            share.Resize(1100);
            Assert.False(share.SidebarOverPage);
            Assert.Equal("320 / 448 / 332", Parts(share));
        }

        [Fact]
        public void A_tab_opened_full_in_a_small_window_stays_full_as_the_window_grows()
        {
            var share = Open(570, "pane", pane: 390);
            Assert.True(share.Expanded);
            share.OpenFullPane();
            share.Resize(1200);
            Assert.Equal("320 / 0 / 880", Parts(share));
            share.ToggleExpand();
            Assert.Equal("320 / 490 / 390", Parts(share));
        }

        [Theory]
        [InlineData(PaneDock.Top)]
        [InlineData(PaneDock.Bottom)]
        public void The_sidebar_and_the_page_keep_their_room_when_the_pane_is_stacked(PaneDock dock)
        {
            var share = Open(701, "pane", pane: 410);
            share.PlacePane(dock);
            Assert.Equal("320 / 381 / 381", Parts(share));
            Assert.Equal(381, share.SidebarDragLimit);
            share.DragSidebar(410);
            share.DragSidePane(600);
            Assert.Equal("381 / 320 / 320", Parts(share));
            share.Resize(1250);
            share.PlacePane(PaneDock.Left);
            Assert.Equal("381 / 459 / 410", Parts(share));
        }

        // ---------- today's window ----------

        [Fact]
        public void Todays_window_has_no_edge_to_drag()
        {
            var today = new WidthShare(1280, WindowSizes.SidebarWidth, WindowSizes.SidePaneWidth);
            today.OpenSidePane();

            Assert.Throws<InvalidOperationException>(() => today.DragSidebar(300));
            Assert.Throws<InvalidOperationException>(() => today.DragSidePane(400));
            Assert.Throws<InvalidOperationException>(() => today.RestoreSidebarWidth());
            Assert.Throws<InvalidOperationException>(() => today.RestoreSidePaneWidth());
            Assert.Equal(320, today.SidebarDragLimit);
            Assert.Equal(320, today.SidePaneDragLimit);
            Assert.Null(today.KeptSidebarWidth);
            Assert.Null(today.KeptSidePaneWidth);
            Assert.Equal("320 / 640 / 320", Parts(today));
        }

        // It is never drawn under 600: there its numbers are as they were, and only the user expands the pane (#2336).
        [Fact]
        public void Todays_window_under_600_is_as_it_was()
        {
            var today = new WidthShare(599, WindowSizes.SidebarWidth, WindowSizes.SidePaneWidth);
            today.OpenSidePane();
            Assert.False(today.Expanded);
            Assert.Equal("0 / 319 / 280", Parts(today));

            today.ToggleExpand();
            Assert.True(today.Expanded);
            Assert.Equal("0 / 0 / 599", Parts(today));
        }

        [Theory]
        [InlineData(700, "0 / 380 / 320")]
        [InlineData(900, "0 / 580 / 320")]
        [InlineData(972, "320 / 332 / 320")]
        public void Todays_window_hides_its_sidebar_and_never_narrows_it(int width, string parts)
        {
            var today = new WidthShare(width, WindowSizes.SidebarWidth, WindowSizes.SidePaneWidth);
            today.OpenSidePane();

            Assert.Equal(parts, Parts(today));
        }
    }
}
