using mbi.window.core;
using Xunit;

namespace Window.Core.Tests
{
    /// <summary>
    /// The window's sizes (milestone 2, part 3), which the owner approved on 2026-12-09, the page's floor included
    /// (muhammadbayoumi/oxygen#5, issuecomment-7550606294), as measured and proposed in issuecomment-7549358657. The top
    /// row's height came with the roles of the parts, approved on 2026-12-08 (issuecomment-7508587188).
    /// </summary>
    public class WindowSizesTests
    {
        [Fact]
        public void The_sizes_are_the_ones_the_owner_approved()
        {
            Assert.Equal(600, WindowSizes.MinimumWidth);
            Assert.Equal(400, WindowSizes.MinimumHeight);
            Assert.Equal(320, WindowSizes.PageFloor);
            Assert.Equal(280, WindowSizes.SidePaneNarrowest);
            Assert.Equal(320, WindowSizes.ActivityPanelWidth);
            Assert.Equal(1040, WindowSizes.ActivityPanelShownFrom);
            Assert.Equal(700, WindowSizes.SidebarHiddenUpTo);
            Assert.Equal(320, WindowSizes.SidebarWidth);
            Assert.Equal(216, WindowSizes.SidebarNarrowest);
            Assert.Equal(420, WindowSizes.SidebarWidest);
            Assert.Equal(332, WindowSizes.DraggedSidePaneNarrowest);
            Assert.Equal(48, WindowSizes.SidebarCompactWidth);
            Assert.Equal(45, WindowSizes.TopRowHeight);
            Assert.Equal(40, WindowSizes.StatusLineHeight);
        }

        [Fact]
        public void The_minimum_width_holds_a_side_pane_at_its_narrowest_and_the_page_at_its_floor()
        {
            Assert.Equal(WindowSizes.MinimumWidth, WindowSizes.SidePaneNarrowest + WindowSizes.PageFloor);
        }

        [Fact]
        public void At_the_minimum_height_the_page_keeps_315_more_than_the_256_WCAG_asks_of_content_that_scrolls_sideways()
        {
            int page = WindowSizes.MinimumHeight - WindowSizes.TopRowHeight - WindowSizes.StatusLineHeight;

            Assert.Equal(315, page);
            Assert.True(page >= 256, "WCAG 2.2 1.4.10 allows content that scrolls sideways a height of 256.");
        }
    }
}
