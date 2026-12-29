using System;
using mbi.window.core;
using mbi.window.web;
using Xunit;

namespace Window.Web.Tests
{
    public class WindowRegionsTests
    {
        private KeptParts _file = KeptParts.Install;
        private int _writes;

        private void Keep(Func<KeptParts, KeptParts> change)
        {
            _file = change(_file);
            _writes++;
        }

        private static PageMessage Drag(string edge, string state, int? width = null)
        {
            var message = new JsonText().Add("t", "drag").Add("v", 1).Add("edge", edge).Add("state", state);
            if (width.HasValue) message.Add(edge == "pane-height" ? "height" : "width", width.Value);
            return PageMessage.Read(message.ToString());
        }

        private static void Check(WindowRegions regions, int sidebar, bool over, int? sidebarLimit,
            int pane, bool left, bool expanded, int? paneLimit)
        {
            Assert.Equal(sidebar > 0, regions.SidebarOpen);
            Assert.Equal(over, regions.SidebarOverPage);
            Assert.Equal(pane > 0, regions.SidePaneOpen);
            string Edge(int least, int? most) => most.HasValue ? $$"""{"least":{{least}},"most":{{most}}}""" : "null";
            string Flag(bool value) => value ? "true" : "false";
            Assert.Equal("""{"t":"widths","v":1,"sidebar":""" +
                $$"""{"width":{{sidebar}},"over":{{Flag(over)}},"edge":{{Edge(216, sidebarLimit)}}},"pane":""" +
                $$"""{"width":{{pane}},"left":{{Flag(left)}},"expanded":{{Flag(expanded)}},"edge":{{Edge(332, paneLimit)}}}""" +
                "}", regions.Message());
        }

        [Fact]
        public void Each_edge_follows_the_room_left_by_the_other_part()
        {
            var regions = new WindowRegions(1100, true, _file, Keep);
            regions.Change(s => s.OpenSidePane());
            Assert.Equal("""{"t":"widths","v":1,"sidebar":{"width":320,"over":false,"edge":{"least":216,"most":420}},"pane":{"width":332,"left":false,"expanded":false,"edge":{"least":332,"most":460}}}""", regions.Message());
            regions.Drag(Drag("sidebar", "moving", 280));
            Check(regions, 280, false, 420, 332, false, false, 500);
            regions.Drag(Drag("pane", "moving", 400));
            Check(regions, 280, false, 380, 400, false, false, 500);
            regions.Change(s => s.PlacePane(true));
            Check(regions, 280, false, 380, 400, true, false, 500);
            regions.Change(s => s.ToggleExpand());
            Check(regions, 280, false, 420, 820, true, true, null);
            regions.Change(s => s.ToggleExpand());
            regions.Resize(680);
            Check(regions, 0, false, null, 360, true, false, 360);
            regions.Change(s => s.ToggleSidebar());
            Check(regions, 280, true, null, 360, true, false, 360);
            regions.Resize(1100);
            regions.Drag(Drag("sidebar", "restored"));
            regions.Drag(Drag("pane", "restored"));
            Check(regions, 320, false, 420, 332, true, false, 460);
        }

        [Fact]
        public void Handles_appear_only_when_an_edge_can_move()
        {
            var regions = new WindowRegions(600, true, _file, Keep);
            Check(regions, 0, false, null, 0, false, false, null);
            regions.Change(s => s.OpenSidePane());
            Check(regions, 0, false, null, 280, false, false, null);
            regions.Resize(868);
            Check(regions, 216, false, null, 332, false, false, null);
            regions.Resize(869);
            Check(regions, 217, false, 217, 332, false, false, null);
            regions.Change(s => s.CloseSidePane());
            regions.Resize(700);
            Check(regions, 0, false, null, 0, false, false, null);
            regions.Resize(701);
            Check(regions, 320, false, 381, 0, false, false, null);
        }

        // Under 600 the open pane has the page's room, whatever the user chose (#2336): as an expanded pane is drawn, and with no
        // edge to drag. What the user kept stays.
        [Fact]
        public void Under_600_the_open_pane_has_the_page_s_room()
        {
            var regions = new WindowRegions(599, true, new KeptParts(400, 600, false), Keep);
            regions.Change(s => s.OpenSidePane());
            const string message = """{"t":"widths","v":1,"sidebar":{"width":0,"over":false,"edge":null},"pane":{"width":599,"left":false,"expanded":true,"edge":null}}""";
            Assert.Equal(message, regions.Message());
            Assert.True(regions.SidePaneOpen);

            regions.Drag(Drag("pane", "done", 300));
            regions.Drag(Drag("sidebar", "done", 300));
            Assert.Equal(message, regions.Message());
            Assert.Equal(new KeptParts(400, 600, false), _file);

            // At 600 the parts are the user's again: the pane was never expanded by them.
            regions.Resize(600);
            Check(regions, 0, false, null, 280, false, false, null);
        }

        [Fact]
        public void Starting_off_in_a_narrow_window_stays_off()
        {
            var regions = new WindowRegions(600, false, _file, Keep);
            Check(regions, 0, false, null, 0, false, false, null);
            regions.Resize(1100);
            Check(regions, 0, false, null, 0, false, false, null);
        }

        [Fact]
        public void Finishing_a_drag_keeps_both_widths_and_the_latest_side()
        {
            var regions = new WindowRegions(1100, true, new KeptParts(null, 700, false), Keep);
            regions.Change(s => s.OpenSidePane());
            regions.Drag(Drag("sidebar", "moving", 290));
            regions.Drag(Drag("sidebar", "moving", 250));
            Assert.Equal(0, _writes);
            _file = new KeptParts(null, 700, true);
            regions.Drag(Drag("sidebar", "done", 250));
            Assert.Equal(1, _writes);
            Assert.Equal(new KeptParts(250, 460, true), _file);
            regions.Drag(Drag("sidebar", "restored"));
            Assert.Equal(new KeptParts(null, 460, true), _file);
            regions.Drag(Drag("pane", "restored"));
            Assert.Equal(new KeptParts(null, null, true), _file);
            Assert.Equal(3, _writes);
        }

        [Fact]
        public void Moving_the_pane_keeps_the_latest_widths()
        {
            var regions = new WindowRegions(1100, true, _file, Keep);
            _file = new KeptParts(270, 410, false);
            regions.Change(s => s.PlacePane(true));
            Assert.Equal(new KeptParts(270, 410, true), _file);
            var next = new WindowRegions(1100, true, _file, Keep);
            next.Change(s => s.OpenSidePane());
            Check(next, 270, false, 370, 410, true, false, 510);
            Assert.Equal(1, _writes);
        }

        [Fact]
        public void Reset_puts_the_side_and_both_widths_back()
        {
            var regions = new WindowRegions(1100, true, _file, Keep);
            regions.Change(s => s.OpenSidePane());
            regions.Drag(Drag("sidebar", "done", 250));
            regions.Drag(Drag("pane", "done", 400));
            regions.Change(s => { s.PlacePane(true); s.CloseSidePane(); });
            Assert.Equal(new KeptParts(250, 400, true), _file);
            int count = 0;
            regions.Changed += () => count++;
            regions.Reset();
            Assert.Equal(1, count);
            Assert.Equal(KeptParts.Install, _file);
            Assert.False(regions.PaneOnLeft);
            Check(regions, 320, false, 420, 0, false, false, null);

            _file = new KeptParts(270, 410, true);
            regions.Reset();
            Assert.Equal(1, count);
            Assert.Equal(KeptParts.Install, _file);
            regions.Change(s => s.OpenSidePane());
            Check(regions, 320, false, 420, 332, false, false, 460);
        }

        [Theory]
        [InlineData(PaneDock.Top, "top")]
        [InlineData(PaneDock.Bottom, "bottom")]
        public void A_stacked_pane_shares_the_column_and_remembers_both_dimensions(PaneDock dock, string word)
        {
            _file = new KeptParts(300, 460, dock, null);
            var regions = new WindowRegions(800, true, _file, Keep, 645);
            regions.Change(s => s.OpenSidePane());
            Assert.Equal((500, 500, 300, 300), (regions.PageWidth, regions.SidePaneWidth, regions.PageHeight, regions.SidePaneHeight));
            Assert.Contains($$""","dock":"{{word}}","height":300,"edge":{"least":160,"most":440}""", regions.Message());
            regions.Drag(Drag("pane-height", "moving", int.MaxValue));
            Assert.Equal((160, 440), (regions.PageHeight, regions.SidePaneHeight));
            Assert.Equal(0, _writes);
            regions.Drag(Drag("pane-height", "done", 260));
            Assert.Equal(new KeptParts(300, 460, dock, 260), _file);
            regions.Drag(Drag("sidebar", "done", 280));
            Assert.Equal(new KeptParts(280, 460, dock, 260), _file);

            regions.Resize(570, 305);
            Assert.Equal((570, 570, 130, 130), (regions.PageWidth, regions.SidePaneWidth, regions.PageHeight, regions.SidePaneHeight));
            regions.Resize(1200, 645);
            regions.Change(s => s.ToggleExpand());
            Assert.Equal((0, 600), (regions.PageHeight, regions.SidePaneHeight));
            regions.Change(s => s.ToggleExpand());
            Assert.Equal((340, 260), (regions.PageHeight, regions.SidePaneHeight));
            regions.Change(s => s.PlacePane(false));
            regions.Drag(Drag("pane-height", "done", 410));
            Assert.Equal(new KeptParts(280, 460, PaneDock.Right, 260), _file);
            Assert.Equal((460, 460, 600, 600), (regions.PageWidth, regions.SidePaneWidth, regions.PageHeight, regions.SidePaneHeight));
            regions.Change(s => s.PlacePane(dock));
            Assert.Equal(260, regions.SidePaneHeight);
            regions.Drag(Drag("pane-height", "restored"));
            Assert.Equal(300, regions.SidePaneHeight);
            Assert.Null(_file.SidePaneHeight);
            regions.Reset();
            Assert.Equal(PaneDock.Right, regions.Dock);
            Assert.Equal(KeptParts.Install, _file);
        }

        [Fact]
        public void A_stacked_pane_keeps_a_height_that_can_be_used()
        {
            _file = new KeptParts(300, 460, PaneDock.Bottom, 260);
            var regions = new WindowRegions(800, true, _file, Keep, 645);
            regions.Change(s => s.OpenSidePane());
            regions.Drag(Drag("pane-height", "moving", 10));
            Assert.Equal(160, regions.SidePaneHeight);
            regions.Drag(Drag("pane-height", "done", 260));

            // The width belongs to a pane at the side.
            int writes = _writes;
            regions.Drag(Drag("pane", "done", 400));
            Assert.Equal((writes, new KeptParts(300, 460, PaneDock.Bottom, 260)), (_writes, _file));

            // Too short to choose a height in, so none is taken from it.
            regions.Resize(800, 305);
            regions.Drag(Drag("pane-height", "done", 200));
            Assert.Equal(260, _file.SidePaneHeight);
            regions.Resize(800, 645);
            Assert.Equal(260, regions.SidePaneHeight);

            regions.Reset();
            regions.Change(s => s.PlacePane(PaneDock.Bottom));
            regions.Change(s => s.OpenSidePane());
            Assert.Equal(300, regions.SidePaneHeight);
        }

        [Fact]
        public void Only_a_different_message_raises_changed()
        {
            var regions = new WindowRegions(1100, true, _file, Keep);
            int count = 0;
            regions.Changed += () => count++;
            regions.Drag(Drag("sidebar", "moving", 0));
            Check(regions, 216, false, 420, 0, false, false, null);
            Assert.Equal(1, count);
            regions.Drag(Drag("sidebar", "done", 100));
            regions.Resize(1100);
            regions.Change(s => { s.ToggleSidebar(); s.ToggleSidebar(); });
            Assert.Equal(1, count);
            regions.Change(s => s.OpenSidePane());
            Assert.Equal(2, count);
            regions.Resize(1099);
            Assert.Equal(3, count);
        }

        [Theory]
        [InlineData("page", "done", 280, "no edge named \"page\".")]
        [InlineData("sidebar", "end", 280, "no state named \"end\".")]
        [InlineData("sidebar", "moving", null, "no whole number in \"width\".")]
        public void Refused_drags_leave_everything_alone(string edge, string state, int? width, string reason)
        {
            var regions = new WindowRegions(1100, true, _file, Keep);
            string before = regions.Message();
            var error = Assert.Throws<PageMessageException>(() => regions.Drag(Drag(edge, state, width)));
            Assert.Equal("The page's message \"drag\" has " + reason, error.Message);
            Assert.Equal(before, regions.Message());
            Assert.Equal(0, _writes);
        }

        [Fact]
        public void Missing_arguments_and_failed_changes_raise_no_event()
        {
            Assert.Throws<ArgumentNullException>(() => new WindowRegions(1100, true, null, Keep));
            Assert.Throws<ArgumentNullException>(() => new WindowRegions(1100, true, _file, null));
            var regions = new WindowRegions(1100, true, _file, Keep);
            int count = 0;
            regions.Changed += () => count++;
            Assert.Throws<ArgumentNullException>(() => regions.Change(null));
            Assert.Throws<InvalidOperationException>(() => regions.Change(s => s.ToggleExpand()));
            Assert.Equal(0, count);
            Assert.Equal(0, _writes);
        }
    }
}
