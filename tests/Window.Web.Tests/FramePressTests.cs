using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.samples;
using mbi.window.core;
using mbi.window.pages;
using mbi.window.web;
using Xunit;
using static mbi.window.web.FrameAnswer;

namespace Window.Web.Tests
{
    public sealed class FramePressTests : IValidationScheduler, IProductPages
    {
        private readonly WindowRegions regions = new(1100, true, KeptParts.Install, _ => { });
        private readonly SampleProject project;
        private readonly IProductPages ducts;
        private readonly WindowFrame frame;
        private readonly Queue<Action> later = new();
        private readonly List<XElement> sent = new();
        private readonly TaskCompletionSource<bool> posted = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public FramePressTests()
        {
            project = DuctX.Sample(this);
            ducts = new DuctX().CreatePages(project, project.Open);
            frame = new WindowFrame(json =>
            {
                using var reader = JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(json), XmlDictionaryReaderQuotas.Max);
                sent.Add(XElement.Load(reader));
            }, action =>
            {
                lock (later) later.Enqueue(action);
                if (workEnded) posted.TrySetResult(true);
            }, regions);
            frame.Going += (source, place) =>
            {
                if (!frame.Open(source.Project.Key, place.PageOrTabId)) frame.ShowTab(place.PageOrTabId);
            };
        }

        private volatile bool workEnded;
        public IDisposable After(TimeSpan delay, Action action) => new Idle();
        private sealed class Idle : IDisposable { public void Dispose() { } }
        public Task<T> Background<T>(Func<Task<T>> work) => work();
        public void Dispose() { frame.Dispose(); ducts.Dispose(); project.Dispose(); }
        public WindowContent Content { get; private set; }
        public event Action ContentChanged;
        public event Action StatusChanged { add { } remove { } }
        public event Action<PagePlace> Going { add { } remove { } }
        public event Action<string> BodyChanged { add { } remove { } }
        private Func<string, PageData> bodies = id => new StartBody("Body");
        public PageData Body(string id) => bodies(id);
        public PagePlace PlaceOf(string tableId, RowSnapshot row) => null;
        void IProductPages.Opened(string pageId) { }
        void IProductPages.Typing(TypedRow row) { }

        private void Replace(PageAction job, params SideTab[] tabs)
        {
            var pages = new[] { new WindowPage("one", "One", new[] { job }), new WindowPage("two", "Two") };
            Content = new WindowContent(new[] { new PageGroup("group", "Group", PageGroupKind.Module,
                new[] { new PageElement("element", "Element", pages) }) }, tabs);
            ContentChanged?.Invoke();
        }

        private void Drain()
        {
            while (true)
            {
                Action next;
                lock (later)
                {
                    if (later.Count == 0) return;
                    next = later.Dequeue();
                }
                next();
            }
        }

        private XElement Read(string page)
        {
            Drain();
            var root = Assert.Single(sent);
            sent.Clear();
            Assert.Equal(page, root.Element("open").Element("page").Value);
            return root;
        }

        [Fact]
        public void Move_places_and_expands_the_open_pane()
        {
            Start();
            Assert.Equal(Done, Open("", "drawing"));
            var buttons = Read("ducts").Element("move");
            Assert.NotNull(buttons);
            Assert.Equal(new[] { "Left", "Right", "Expand", "Top", "Bottom" }, buttons.Descendants("label").Select(e => e.Value));
            Assert.Equal(@"Ctrl+Shift+\", Button(buttons, "Expand").Element("key").Value);
            foreach (string label in new[] { "Left", "Right", "Expand", "Expand", "Top", "Expand", "Bottom" })
            {
                string before = regions.Message();
                Assert.Equal(Done, Press((int)Button(buttons, label).Element("press")));
                Assert.NotEqual(before, regions.Message());
            }
            Assert.Equal(PaneDock.Bottom, regions.Dock);
            Assert.False(regions.Expanded);
        }

        private XElement Start(PageAction job = null)
        {
            if (job != null) Replace(job);
            frame.Add(new FrameProject(project, job == null ? ducts : this, Array.Empty<string>()));
            return Read(job == null ? "ducts" : "one");
        }

        private FrameAnswer Press(int number, bool yes = false) => frame.Receive(PageMessage.Read(
            WebMessages.Message("press").Add("button", number).Add("confirmed", yes).ToString()));

        private FrameAnswer Open(string page, string tab = "", string key = null) => frame.Receive(PageMessage.Read(
            WebMessages.Message("open").Add("project", key ?? project.Key).Add("page", page).Add("tab", tab).ToString()));

        private static XElement Button(XElement root, string label) =>
            root.Descendants("press").Select(e => e.Parent).Single(b => b.Element("label").Value == label);

        [Fact]
        public void Widths_precede_the_frame()
        {
            var first = Start();
            Assert.Equal("Collapse navigation", first.Element("sidebar").Element("label").Value);
            Assert.Equal("Side pane", first.Element("sidePane").Element("label").Value);
            var widths = new List<string>();
            regions.Changed += () => widths.Add(regions.Message());
            Assert.Equal(Done, Press(5));
            Assert.Contains("\"sidebar\":{\"width\":0", Assert.Single(widths));
            Assert.Empty(sent);
            Assert.Equal("Expand navigation", Read("ducts").Element("sidebar").Element("label").Value);
            Assert.Equal(Done, Press(6));
            Assert.Contains("\"pane\":{\"width\":332", widths.Last());
            Assert.Equal("drawing", Read("ducts").Element("open").Element("tab").Value);
            Assert.Equal(Done, Press(6));
            Assert.Contains("\"pane\":{\"width\":0", widths.Last());
            Assert.Equal("null", (string)Read("ducts").Element("open").Element("tab").Attribute("type"));
        }

        [Fact]
        public void Page_visits_clear_the_overlay_even_on_the_current_page()
        {
            Start();
            regions.Resize(600);
            Read("ducts");
            void Overlay()
            {
                Assert.Equal(Done, Press(5));
                Assert.True(regions.SidebarOverPage);
            }
            Overlay();
            Read("ducts");
            Assert.Equal(Done, Open("ducts"));
            Assert.False(regions.SidebarOverPage);
            Read("ducts");
            Overlay();
            Read("ducts");
            Assert.Equal(Done, Open("fittings"));
            Assert.False(regions.SidebarOverPage);
            Read("fittings");
            Overlay();
            Read("fittings");
            Assert.Equal(Done, Press(3));
            Assert.False(regions.SidebarOverPage);
            Read("ducts");
            Overlay();
            var root = Read("ducts");
            Assert.Equal(Done, Press((int)Button(root, "Add fitting").Element("press")));
            Drain();
            Assert.False(regions.SidebarOverPage);
            Read("fittings");
        }

        [Fact]
        public void A_tab_keeps_the_overlay_and_forward_clears_both_obstructions_together()
        {
            Start();
            Assert.Equal(Done, Open("fittings"));
            Read("fittings");
            Assert.Equal(Done, Press(3));
            Read("ducts");
            regions.Resize(600);
            Assert.Equal(Done, Press(5));
            Assert.Equal(Done, Open("", "drawing"));
            Assert.True(regions.SidebarOverPage);
            regions.Change(s => s.ToggleExpand());
            int changes = 0;
            regions.Changed += () => changes++;
            Assert.Equal(Done, Press(4));
            Assert.Equal(1, changes);
            Assert.False(regions.SidebarOverPage);
            Assert.Contains("\"expanded\":false", regions.Message());
        }

        [Fact]
        public void Visiting_a_page_ends_expansion_but_keeps_the_pane()
        {
            Start();
            frame.ShowPane(true);
            regions.Change(s => s.ToggleExpand());
            Assert.Equal(Done, Open("fittings"));
            Assert.True(regions.SidePaneOpen);
            Assert.Contains("\"expanded\":false", regions.Message());
        }

        [Fact]
        public async Task The_rest_of_the_window_is_free_while_work_runs()
        {
            var done = new TaskCompletionSource<bool>();
            int runs = 0;
            var root = Start(new PageAction("go", "Go", null, new ButtonAction((token, progress) => { runs++; return done.Task; })));
            int go = (int)Button(root, "Go").Element("press");
            Assert.Equal(Done, Press(go));
            Assert.Equal("Running", Button(Read("one"), "Go").Element("why").Value);
            Assert.Equal(Dropped, Press(go));
            Assert.Equal(1, runs);
            Assert.Equal(Done, Open("two"));
            var two = Read("two");
            Assert.Equal(Done, Press((int)Button(two, "Back").Element("press")));
            root = Read("one");
            Assert.Equal("Running", Button(root, "Go").Element("why").Value);
            workEnded = true;
            done.SetResult(true);
            await posted.Task;
            Assert.Equal("true", Button(Read("one"), "Go").Element("on").Value);
        }

        [Fact]
        public void A_body_that_fails_shows_no_other_pages_words_and_holds_nothing_back()
        {
            bodies = id => id == "two" ? throw new InvalidOperationException("Oh.") : new StartBody("Words of " + id);
            int back = (int)Button(Start(new PageAction("go", "Go", null, new ButtonAction(() => { }))), "Back").Element("press");
            Assert.Equal(Done, Open("two"));
            Assert.Equal("Oh.", Assert.Throws<InvalidOperationException>(Drain).Message);
            Assert.Equal("null", (string)Read("two").Element("page").Element("start").Attribute("type"));
            frame.Changed();
            try { Drain(); } catch (InvalidOperationException) { }
            Assert.DoesNotContain(sent, each => each.Descendants("title").Any(t => t.Value == "Words of one"));
            sent.Clear();
            // The next press is not lost to the page that fails.
            Assert.Equal(Done, Press(back));
            Assert.Equal("Words of one", Read("one").Element("page").Element("start").Element("title").Value);
        }

        private List<string> Shown(Action<string> heard = null)
        {
            var shown = new List<string>();
            frame.BodyShown += (source, id, body) => { shown.Add(source.Project.Key == project.Key ? id : "other " + id); heard?.Invoke(id); };
            Replace(new PageAction("go", "Go", null, new ButtonAction(() => { })), new SideTab("notes", "Notes"));
            frame.Add(new FrameProject(project, this, Array.Empty<string>()));
            frame.ShowPane(true);
            return shown;
        }

        [Fact]
        public void A_tab_that_fails_is_asked_for_again()
        {
            bool fails = true;
            bodies = id => id == "notes" && fails ? throw new InvalidOperationException("Oh.") : new StartBody(id);
            var shown = Shown();
            Assert.Throws<InvalidOperationException>(Drain);
            Assert.Equal(new[] { "one" }, shown);
            fails = false;
            frame.Changed();
            Drain();
            Assert.Equal(new[] { "one", "notes" }, shown);
        }

        [Fact]
        public void What_a_turn_that_fails_owed_comes_with_the_next()
        {
            bool fails = true;
            var shown = Shown(id => { if (id == "one" && fails) throw new InvalidOperationException("Oh."); });
            Assert.Throws<InvalidOperationException>(Drain);
            fails = false;
            frame.Changed();
            Drain();
            Assert.Equal(new[] { "one", "one", "notes" }, shown);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_project_closed_while_it_is_asked_gives_its_words_to_no_other(bool whileRead)
        {
            using var next = DuctX.Sample(this);
            using var pages = new DuctX().CreatePages(next, next.Open);
            void Close() { if (frame.Remove(project.Key)) { } }
            bodies = id => { if (whileRead && id == "one") Close(); return new StartBody("Words of one"); };
            var shown = Shown(id => { if (!whileRead && id == "one") Close(); });
            frame.Add(new FrameProject(next, pages, Array.Empty<string>()));
            Drain();
            Assert.Equal(whileRead ? new[] { "other ducts", "other drawing" } : new[] { "one", "other ducts", "other drawing" }, shown);
            Assert.DoesNotContain(sent, each => each.Element("open").Element("project")?.Value == next.Key && each.Descendants("title").Any(t => t.Value == "Words of one"));
        }

        [Fact]
        public void A_window_that_ends_while_it_asks_sends_nothing_more()
        {
            bodies = id => { frame.Dispose(); return new StartBody(id); };
            var shown = Shown();
            Drain();
            Assert.Empty(sent);
            Assert.Empty(shown);
        }

        [Fact]
        public void An_open_names_one_thing()
        {
            Start();
            Assert.Equal(Dropped, Open("fittings", "drawing"));
            Assert.Equal(Dropped, Open(""));
        }

        [Fact]
        public void Reload_keeps_numbers_and_calculate_opens_the_drawing()
        {
            Start();
            frame.Ready();
            Read("ducts");
            Assert.Equal(Done, Press(1));
            var root = Read("ducts");
            Assert.Equal("drawing", root.Element("open").Element("tab").Value);
            Assert.Contains("\"width\":332", regions.Message());
            Assert.Contains("Pressure loss calculated", root.Value);
        }

        [Fact]
        public void History_forgets_missing_pages_before_a_queued_open()
        {
            Start();
            Assert.Equal(Done, Press(2));
            Read("fittings");
            Assert.Equal(Dropped, Press(1));
            Assert.Equal(Done, Press(3));
            Read("ducts");
            Assert.Equal(Done, Press(4));
            Read("fittings");
            foreach (var id in new[] { "losses", "ducts", "losses" })
            {
                Assert.Equal(Done, Open(id));
                Read(id);
            }
            regions.Resize(600);
            regions.Change(s => s.ToggleSidebar());
            var row = project.Edits.Current.Tables["ducts"].Rows.Single(r => r.Key == "D-01");
            var batch = new EditBatch("Size").Set("ducts", new RowRef(row.Key, row.SheetRow), "Size", CellValue.Empty);
            Assert.Equal(EditStatus.Written, project.Edits.Submit(batch).Status);
            Assert.Equal(Dropped, Open("losses"));
            Assert.True(regions.SidebarOverPage);
            Assert.Single(sent);
            Assert.False((bool)Read("ducts").Element("forward").Element("on"));
            Assert.Equal(Done, Press(3));
            Read("fittings");
            Assert.Equal(Done, Press(3));
            Read("ducts");
            Assert.Equal(Dropped, Press(3));
        }

        [Fact]
        public void Empty_action_goes_to_ducts()
        {
            Start();
            Assert.Equal(Done, Open("fittings"));
            Read("fittings");
            var batch = new EditBatch("Remove");
            foreach (var row in project.Edits.Current.Tables["ducts"].Rows)
                batch.DeleteRow("ducts", new RowRef(row.Key, row.SheetRow));
            Assert.Equal(EditStatus.Written, project.Edits.Submit(batch).Status);
            Assert.Equal(Done, Press((int)Button(Read("fittings"), "Add duct").Element("press")));
            var add = Button(Read("ducts"), "Add fitting");
            Assert.Equal("No ducts yet.", add.Element("why").Value);
            Assert.Equal(Dropped, Press((int)add.Element("press")));
        }

        [Fact]
        public void Projects_have_separate_places_and_buttons()
        {
            Start();
            Assert.Equal(Dropped, Open("ducts", "", "missing"));
            Assert.Equal(Dropped, Open("", "issues", "missing"));
            Assert.Equal(Dropped, Open("", "none"));
            Assert.Equal(Dropped, Press(99));
            Drain();
            Assert.Empty(sent);
            using var other = DuctX.Sample(this);
            using var pages = new DuctX().CreatePages(other, other.Open);
            frame.Add(new FrameProject(other, pages, Array.Empty<string>()));
            Read("ducts");
            Assert.Equal(Dropped, Open("", "issues", other.Key));
            Assert.Equal(Done, Open("ducts", "", other.Key));
            Assert.Equal(other.Key, Read("ducts").Element("open").Element("project").Value);
            Assert.Equal(Dropped, Press(1));
            Assert.Equal(Done, Press(3));
            Assert.Equal(project.Key, Read("ducts").Element("open").Element("project").Value);
            Assert.Equal(Done, Press(4));
            Read("ducts");
            frame.Remove(other.Key);
            var root = Read("ducts");
            Assert.Equal(project.Key, root.Element("open").Element("project").Value);
            Assert.False((bool)root.Element("back").Element("on"));
            Assert.False((bool)root.Element("forward").Element("on"));
        }

        [Fact]
        public void Only_the_final_answer_logs_an_unclaimed_name()
        {
            Start();
            Assert.Equal(NotMine, frame.Receive(PageMessage.Read("{\"t\":\"picked\",\"v\":1}")));
            var message = PageMessage.Read("{\"t\":\"paste\",\"v\":1}");
            Assert.Contains(message.Name, WebMessages.ToWindow);
            var lines = new List<string>();
            var answer = frame.Receive(message);
            Assert.Equal(NotMine, answer);
            answer.Log(message, lines.Add);
            Assert.Equal("The page sent \"paste\", and nothing here takes it.", Assert.Single(lines));
            Assert.Throws<PageMessageException>(() => frame.Receive(PageMessage.Read("{\"t\":\"press\",\"v\":1,\"button\":1}")));
            Assert.Throws<PageMessageException>(() => frame.Receive(PageMessage.Read("{\"t\":\"open\",\"v\":1,\"project\":\"x\",\"page\":\"ducts\",\"tab\":1}")));
            Drain();
            Assert.Empty(sent);
        }

        [Fact]
        public void Yes_belongs_to_one_object_and_rechecks_its_condition()
        {
            int first = 0, second = 0;
            bool enabled = true;
            PageAction Delete(Action run) => new("delete", "Delete", null, new ButtonAction(run, () => enabled,
                () => "Gone", ButtonEmphasis.Destructive, new ConfirmRequest("Delete A?", null, "Delete")));
            var job = Delete(() => first++);
            Start(job);
            Assert.Equal(Dropped, Press(1));
            Assert.Equal(0, first);
            Assert.Equal(Done, Press(1, true));
            Replace(job);
            Assert.Equal(Done, Press(1, true));
            Assert.Equal(2, first);
            Replace(Delete(() => second++));
            Assert.Equal(Dropped, Press(1, true));
            Assert.Equal((2, 0), (first, second));
            int next = (int)Button(Read("one"), "Delete").Element("press");
            Assert.Equal(Done, Press(next, true));
            Drain();
            enabled = false;
            Assert.Equal(Dropped, Press(next, true));
            Assert.Equal("Gone", Button(Read("one"), "Delete").Element("why").Value);
            Assert.Equal((2, 1), (first, second));
        }

        [Theory]
        [InlineData(true, true)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(false, false)]
        public void Yes_never_runs_what_took_the_place_since(bool told, bool nextAsks)
        {
            int first = 0, second = 0;
            var ask = new ConfirmRequest("Delete A?", null, "Delete");
            var slot = new ButtonSlot(ButtonScope.PerProduct, "delete", null, new ButtonAction(() => first++, confirm: ask));
            string last = null;
            using var window = new WindowFrame(json => last = json, action => action(), regions,
                new FramePlaces(top: () => new[] { new FrameButton(slot, "Delete") }));
            int Number()
            {
                using var reader = JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(last), XmlDictionaryReaderQuotas.Max);
                return (int)Button(XElement.Load(reader), "Delete").Element("press");
            }
            FrameAnswer Yes(int number) => window.Receive(PageMessage.Read(
                WebMessages.Message("press").Add("button", number).Add("confirmed", true).ToString()));

            window.Add(new FrameProject(project, ducts, Array.Empty<string>()));
            int asked = Number();
            window.Changed();
            Assert.Equal(asked, Number());
            slot.Put("delete", null, new ButtonAction(() => second++, confirm: nextAsks ? ask : null));
            if (told)
            {
                window.Changed();
                Assert.NotEqual(asked, Number());
            }
            Assert.Equal(Dropped, Yes(asked));
            Assert.Equal((0, 0), (first, second));
            // The window has said the new one by now.
            Assert.NotEqual(asked, Number());
            Assert.Equal(Done, Yes(Number()));
            Assert.Equal((0, 1), (first, second));
        }

        // The product makes its pages anew, with one banner on the first.
        private WindowPage Banner(string text)
        {
            Replace(new PageAction("go", "Go", null, new ButtonAction(() => { })));
            var page = Content.Page("one");
            page.Show(new PageBanner("note", text));
            return page;
        }

        private static IEnumerable<int> Closes(XElement root) =>
            root.Element("page").Element("banners").Elements().Select(b => (int)b.Element("close"));

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_banner_closes_on_the_page_that_is_open_then(bool anew)
        {
            var page = Banner("Saved.");
            frame.Add(new FrameProject(project, this, Array.Empty<string>()));
            int close = Closes(Read("one")).Single();
            if (anew) page = Banner("Saved.");
            Assert.Equal(Done, Press(close));
            Assert.Empty(page.Banners);
            Drain();
            Assert.Empty(Closes(sent.Last()));
            // Made anew, its page is written before the press and once more after it.
            Assert.Equal(anew ? 2 : 1, sent.Count);
            sent.Clear();
            Assert.Equal(Dropped, Press(close));
        }

        [Fact]
        public void Words_that_nobody_has_read_are_not_closed()
        {
            Banner("Saved.");
            frame.Add(new FrameProject(project, this, Array.Empty<string>()));
            int close = Closes(Read("one")).Single();
            var page = Banner("Not saved.");
            Assert.Equal(Dropped, Press(close));
            Assert.Equal("Not saved.", Assert.Single(page.Banners).Text);
            Drain();
            int now = Closes(sent.Last()).Single();
            Assert.NotEqual(close, now);
            Assert.Equal(Done, Press(now));
            Assert.Empty(page.Banners);
        }

        [Fact]
        public void A_dialog_cannot_nest_jobs_and_a_failure_releases_the_window()
        {
            int calls = 0;
            Start(new PageAction("job", "Job", null, new ButtonAction(() =>
            {
                if (++calls == 1) throw new InvalidOperationException("Oh.");
                if (calls == 2)
                {
                    Assert.Equal(Dropped, Press(1));
                    Assert.Equal(Dropped, Open("two"));
                }
            })));
            Assert.Equal("Oh.", Assert.Throws<InvalidOperationException>(() => Press(1)).Message);
            Assert.Equal(Done, Press(1));
            Assert.Equal(2, calls);
        }

        [Theory]
        [InlineData("failed")]
        [InlineData("cancelled")]
        [InlineData("disposed")]
        public async Task Completion_returns_through_the_queue(string outcome)
        {
            var done = new TaskCompletionSource<bool>();
            Start(new PageAction("job", "Job", null, new ButtonAction((token, progress) => done.Task)));
            Assert.Equal(Done, Press(1));
            Assert.Equal("Running", Button(Read("one"), "Job").Element("why").Value);
            Assert.Equal(Dropped, Press(1));
            Drain();
            Assert.Empty(sent);
            if (outcome == "disposed") frame.Dispose();
            workEnded = true;
            if (outcome == "failed") done.SetException(new InvalidOperationException("No."));
            else if (outcome == "cancelled") done.SetCanceled();
            else done.SetResult(true);
            Assert.Same(posted.Task, await Task.WhenAny(posted.Task, Task.Delay(5000)));
            Assert.Empty(sent);
            if (outcome == "failed") Assert.Equal("No.", Assert.Throws<InvalidOperationException>(Drain).Message);
            if (outcome == "disposed") { Drain(); Assert.Empty(sent); }
            else Assert.True((bool)Button(Read("one"), "Job").Element("on"));
        }
    }
}
