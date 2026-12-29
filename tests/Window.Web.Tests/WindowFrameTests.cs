using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.samples;
using mbi.window.core;
using mbi.window.pages;
using mbi.window.web;
using Xunit;

namespace Window.Web.Tests
{
    public sealed class WindowFrameTests : IValidationScheduler, IProductPages
    {
        private readonly WindowRegions regions = new(1100, true, KeptParts.Install, _ => { });
        private readonly SampleProject project;
        private readonly IProductPages pages;
        private readonly Queue<Action> later = new();
        private readonly List<string> sent = new();
        private readonly List<string> order = new();
        private DrawingBody drawing;

        public WindowFrameTests()
        {
            project = DuctX.Sample(this);
            pages = new DuctX().CreatePages(project, project.Open);
        }

        public IDisposable After(TimeSpan delay, Action action) => new Idle();
        private sealed class Idle : IDisposable { public void Dispose() { } }
        public Task<T> Background<T>(Func<Task<T>> work) => work();
        public void Dispose() { pages.Dispose(); project.Dispose(); }

        private static void Edit(SampleProject sample, string column, CellValue value)
        {
            var row = sample.Edits.Current.Tables["ducts"].Rows.Single(r => r.Key == "D-01");
            var batch = new EditBatch(column).Set("ducts", new RowRef(row.Key, row.SheetRow), column, value);
            Assert.Equal(EditStatus.Written, sample.Edits.Submit(batch).Status);
        }

        private static void Press(PageAction action) =>
            Assert.True(new ButtonSlot(ButtonScope.PerProduct, action.Id, action.Glyph, action.Action).Press());

        [Fact]
        public void Reading_inside_content_changed_keeps_the_old_scene()
        {
            DrawingBody Read() => (DrawingBody)pages.Body("drawing");
            var before = Read().Shown.Parts.Single().Scene;
            DrawingBody early = null;
            pages.ContentChanged += () => early = Read();
            Edit(project, "Size", CellValue.Empty);
            Assert.Same(before, early.Shown.Parts.Single().Scene);
            Assert.NotEqual(project.Edits.Current.Fingerprint, early.Shown.Parts.Single().Scene.Version);
        }

        [Fact]
        public void Regions_are_required() =>
            Assert.Throws<ArgumentNullException>(() => new WindowFrame(sent.Add, later.Enqueue, null));

        [Fact]
        public void Reading_parts_adds_no_visit_and_missing_parts_leave_both_buttons_off()
        {
            using var frame = Start(false);
            string place = WindowFrame.PlaceOf(project.Key, "ducts");
            frame.TakeParts(place, new[] { "a", "b" }, "a");
            frame.Changed();
            Assert.Null(Run());
            Assert.False(frame.OpenPart("missing"));
            Assert.True(frame.OpenPart("b"));
            Assert.DoesNotContain("No page before this one", Run("frame"));
            frame.TakeParts(place, new[] { "a" }, "a");
            string message = Run("frame");
            Assert.Contains("No page before this one", message);
            Assert.Contains("No page after this one", message);
            Assert.False(frame.OpenPart("b"));
        }

        // A product may name another opening part at each reading. Nobody went anywhere then.
        [Fact]
        public void Another_opening_part_adds_no_visit()
        {
            using var frame = Start(false);
            string place = WindowFrame.PlaceOf(project.Key, "ducts");
            frame.TakeParts(place, new[] { "a", "b" }, "a");
            frame.TakeParts(place, new[] { "a", "b" }, "b");
            Assert.Null(Run());
            Assert.Equal("a", frame.PartOf(place));
            // The first one is gone, and the user was there: the page opens the part that opens it now.
            frame.TakeParts(place, new[] { "b", "c" }, "c");
            Assert.Null(Run());
            Assert.Equal("c", frame.PartOf(place));
        }

        [Fact]
        public void A_project_that_was_closed_leaves_no_open_part()
        {
            using var frame = Start(false);
            string place = WindowFrame.PlaceOf(project.Key, "ducts");
            frame.TakeParts(place, new[] { "a", "b" }, "a");
            Assert.True(frame.OpenPart("b"));
            frame.Remove(project.Key);
            while (later.Count > 0) later.Dequeue()();
            Assert.Null(frame.PartOf(place));
        }

        [Fact]
        public void Opening_a_part_closes_the_sidebar_over_the_page()
        {
            using var frame = Start(false);
            regions.Resize(600);
            regions.Change(s => s.ToggleSidebar());
            Assert.True(regions.SidebarOpen);
            frame.TakeParts(WindowFrame.PlaceOf(project.Key, "ducts"), new[] { "a", "b" }, "a");
            Assert.True(frame.OpenPart("b"));
            Assert.False(regions.SidebarOpen);
        }

        [Fact]
        public void Only_visibility_changes_queue_a_frame()
        {
            using var frame = Start(false);
            int widths = 0;
            regions.Changed += () => widths++;
            regions.Change(s => s.DragSidebar(300));
            Assert.Equal(1, widths);
            Assert.Empty(later);
            regions.Resize(600);
            Assert.Contains("Expand navigation", Run("frame"));
            regions.Resize(1100);
            Assert.Contains("Collapse navigation", Run("frame"));
            regions.Change(s => s.OpenSidePane());
            Assert.Contains("drawing", Run("frame", "drawing"));
            regions.Change(s => s.CloseSidePane());
            Assert.Contains("\"tab\":null", Run("frame"));
        }

        [Fact]
        public void Losing_the_last_tab_closes_the_pane()
        {
            var groups = new[] { new PageGroup("group", "Group", PageGroupKind.Module,
                new[] { new PageElement("element", "Element", new[] { new WindowPage("one", "One") }) }) };
            Content = new WindowContent(groups, new[] { new SideTab("tab", "Tab") });
            using var frame = new WindowFrame(sent.Add, later.Enqueue, regions);
            frame.Add(new FrameProject(project, this, Array.Empty<string>()));
            frame.ShowPane(true);
            later.Dequeue()();
            Assert.True(regions.SidePaneOpen);
            Content = new WindowContent(groups, new[] { new SideTab("tab", "Tab", inactive: InactiveReason.NotDecided) });
            StatusChanged();
            later.Dequeue()();
            Assert.False(regions.SidePaneOpen);
            Assert.Contains("\"sidePane\":null", sent.Last());
            Assert.Contains("\"tab\":null", sent.Last());
        }

        private WindowFrame Start(bool pane = true)
        {
            var frame = new WindowFrame(text => { sent.Add(text); order.Add("frame"); }, later.Enqueue, regions);
            frame.BodyShown += (source, id, body) =>
            {
                order.Add(id);
                if (id == "drawing") drawing = Assert.IsType<DrawingBody>(body);
            };
            frame.Add(new FrameProject(project, pages, Array.Empty<string>()));
            if (pane) frame.ShowPane(true);
            if (pane) Run("frame", "ducts", "drawing");
            else Assert.Contains("\"tab\":null", Run("frame", "ducts"));
            return frame;
        }

        private string Run(params string[] expected)
        {
            Assert.Empty(order);
            Assert.Single(later);
            later.Dequeue()();
            Assert.Empty(later);
            Assert.Equal(expected, order);
            string message = sent.SingleOrDefault();
            order.Clear();
            sent.Clear();
            return message;
        }

        // Under 600 the open pane has the page's room whatever the user chose (#2336). The toggle that ends an expansion
        // changes nothing there, so a page opened is shown by closing the pane.
        [Fact]
        public void A_page_opened_under_600_closes_the_pane_that_has_the_page_s_room()
        {
            using var frame = Start();
            regions.Resize(599);
            Assert.Contains("\"expanded\":true", regions.Message());
            Run("frame");

            Assert.True(frame.Open(project.Key, "fittings"));

            Assert.False(regions.SidePaneOpen);
            Assert.Equal("""{"t":"widths","v":1,"sidebar":{"width":0,"over":false,"edge":null},"pane":{"width":0,"left":false,"expanded":false,"edge":null}}""",
                regions.Message());
            Assert.Contains("\"page\":\"fittings\",\"tab\":null", Run("frame", "fittings"));
        }

        [Fact]
        public void A_page_opened_at_1100_ends_the_users_expansion_and_keeps_the_pane()
        {
            using var frame = Start();
            regions.Change(s => s.ToggleExpand());
            Assert.True(regions.SidePaneOpen);

            Assert.True(frame.Open(project.Key, "fittings"));

            Assert.True(regions.SidePaneOpen);
            Assert.Contains("\"pane\":{\"width\":332,\"left\":false,\"expanded\":false,\"edge\":{\"least\":332,\"most\":460}}", regions.Message());
            Assert.Contains("\"page\":\"fittings\",\"tab\":\"drawing\"", Run("frame", "fittings"));
        }

        [Fact]
        public void Added_and_opened_together() { using var frame = Start(); }

        [Theory]
        [InlineData("ducts")]
        [InlineData("losses")]
        public void Size_removed_refreshes_both_after_the_edit(string page)
        {
            using var frame = Start();
            if (page == "losses")
            {
                Assert.True(frame.Open(project.Key, page));
                Run("frame", "losses");
            }
            var before = drawing.Shown.Parts.Single().Scene;
            Edit(project, "Size", CellValue.Empty);
            string message = Run("frame", "ducts", "drawing");
            Assert.DoesNotContain("\"id\":\"losses\"", message);
            Assert.Contains("\"page\":\"ducts\"", message);
            Assert.NotSame(before, drawing.Shown.Parts.Single().Scene);
            Assert.Equal(project.Edits.Current.Fingerprint, drawing.Shown.Parts.Single().Scene.Version);
        }

        [Fact]
        public void It_says_when_it_has_settled_after_the_frame_and_before_the_bodies()
        {
            using var frame = Start();
            string at = null;
            frame.Settled += () => { order.Add("settled"); at = frame.ProjectKey + "/" + frame.PageId + "/" + frame.TabId; };
            Assert.True(frame.Open(project.Key, "start"));
            Run("frame", "settled", "start");
            Assert.Equal(project.Key + "/start/drawing", at);
            // The same frame again is not sent.
            frame.Changed();
            Run("settled");
            frame.Remove(project.Key);
            Run("frame", "settled");
            Assert.Equal("//", at);
        }

        [Fact]
        public void Length_changes_only_the_drawing()
        {
            using var frame = Start();
            Edit(project, "Length", CellValue.FromNumber(6000));
            Run("drawing");
        }

        [Fact]
        public void Start_body_is_in_the_frame_and_survives_a_reread()
        {
            using var frame = Start();
            Assert.True(frame.Open(project.Key, "start"));
            Assert.Contains("What are we sizing?", Run("frame", "start"));
            frame.Changed();
            Run();
        }

        [Fact]
        public void Going_opens_the_pane_then_keeps_the_drawing()
        {
            using var frame = Start(false);
            frame.Going += (source, place) =>
            {
                if (!frame.Open(source.Project.Key, place.PageOrTabId)) frame.ShowTab(place.PageOrTabId);
            };
            var ducts = pages.Content.Page("ducts");
            Press(ducts.MainAction);
            string message = Run("frame", "drawing");
            Assert.Contains("Pressure loss calculated", message);
            Assert.Contains("\"tab\":\"drawing\"", message);
            Press(ducts.OtherActions.Single());
            Assert.Contains("\"page\":\"fittings\",\"tab\":\"drawing\"", Run("frame", "fittings"));
        }

        [Fact]
        public void Reload_replays_both_once()
        {
            using var frame = Start();
            frame.Ready();
            Run("frame", "ducts", "drawing");
            frame.Changed();
            Run();
        }

        [Fact]
        public void Other_project_cannot_navigate_or_invalidate_the_open_one()
        {
            using var next = DuctX.Sample(this);
            using var other = new DuctX().CreatePages(next, next.Open);
            using var frame = Start();
            var second = new FrameProject(next, other, Array.Empty<string>());
            frame.Add(second);
            Assert.Throws<ArgumentException>(() => frame.Add(second));
            Assert.Contains(next.Key, Run("frame"));
            frame.Going += (_, _) => Assert.Fail("An inactive project requested navigation.");
            Edit(next, "Length", CellValue.FromNumber(6000));
            Run();
            Press(other.Content.Page("ducts").OtherActions.Single());
            Assert.Empty(later);
            Assert.True(frame.Remove(project.Key));
            Assert.Contains("\"project\":\"" + next.Key + "\",\"page\":\"ducts\"", Run("frame", "ducts", "drawing"));
            Assert.True(frame.Remove(next.Key));
            Assert.Contains("\"open\":null", Run("frame"));
            Edit(next, "Size", CellValue.Empty);
            Assert.Empty(later);
        }

        [Fact]
        public void Unknown_places_do_nothing_and_the_chosen_tab_survives_closing()
        {
            using var frame = Start();
            Assert.False(frame.Remove("none"));
            Assert.False(frame.Open("none", "ducts"));
            Assert.False(frame.Open(project.Key, "none"));
            Assert.False(frame.ShowTab("none"));
            Assert.Empty(later);
            Assert.True(frame.ShowTab("issues"));
            Run("frame", "issues");
            frame.ShowPane(false);
            Run("frame");
            frame.Open(project.Key, "settings");
            frame.ShowPane(true);
            Run("frame", "settings", "issues");
        }

        [Fact]
        public void Dispose_cancels_pending_and_future_work()
        {
            var frame = Start();
            frame.Ready();
            frame.Dispose();
            regions.Resize(600);
            Run();
            Edit(project, "Size", CellValue.Empty);
            Assert.Empty(later);
            Assert.Empty(order);
        }

        public WindowContent Content { get; private set; }
        public event Action ContentChanged { add { } remove { } }
        public event Action StatusChanged;
        public event Action<PagePlace> Going { add { } remove { } }
        public event Action<string> BodyChanged { add { } remove { } }
        void IProductPages.Opened(string pageId) => order.Add("opened " + pageId);

        [Fact]
        public void Only_showing_a_different_project_or_page_calls_Opened_before_both_bodies()
        {
            Content = pages.Content;
            using var other = new WindowFrameTests { Content = Content };
            using var frame = new WindowFrame(sent.Add, later.Enqueue, regions);
            void Check(WindowFrameTests owner, params string[] expected)
            {
                while (later.Count > 0) later.Dequeue()();
                Assert.Equal(expected, owner.order);
                owner.order.Clear();
            }

            frame.Add(new FrameProject(project, this, Array.Empty<string>()));
            frame.ShowPane(true);
            Check(this, "opened ducts", "ducts", "drawing");
            frame.Add(new FrameProject(other.project, other, Array.Empty<string>()));
            Check(other);
            frame.Open(other.project.Key, "ducts");
            Check(other, "opened ducts", "ducts", "drawing");
            frame.Ready();
            Check(other, "ducts", "drawing");
            frame.Open(other.project.Key, "fittings");
            Check(other, "opened fittings", "fittings");
            frame.Open(other.project.Key, "ducts");
            Check(other, "opened ducts", "ducts");
            frame.Remove(other.project.Key);
            Check(this, "opened ducts", "ducts", "drawing");
            frame.Remove(project.Key);
            Check(this);
            Assert.Empty(other.order);
        }
        private int reads;
        public PageData Body(string id) { reads++; order.Add(id); return new StartBody("Now shown"); }
        public PagePlace PlaceOf(string tableId, RowSnapshot row) => null;
        void IProductPages.Typing(TypedRow row) { }

        [Fact]
        public void Status_alone_can_enter_content()
        {
            var page = new WindowPage("one", "One") { State = PageState.Empty };
            Content = new WindowContent(new[] { new PageGroup("group", "Group", PageGroupKind.Module,
                new[] { new PageElement("element", "Element", new[] { page }) }) },
                new[] { new SideTab("later", "Later", inactive: InactiveReason.NotDecided) });
            using var frame = new WindowFrame(sent.Add, later.Enqueue, regions);
            frame.Add(new FrameProject(project, this, Array.Empty<string>()));
            Assert.False(frame.ShowTab("later"));
            later.Dequeue()();
            Assert.Equal(0, reads);
            page.State = PageState.Content;
            StatusChanged();
            later.Dequeue()();
            Assert.Contains("Now shown", sent.Last());
            StatusChanged();
            later.Dequeue()();
            Assert.Equal(1, reads);
        }
    }
}
