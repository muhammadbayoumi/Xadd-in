using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using mbi.platform.drawing;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.samples;
using mbi.window.core;
using mbi.window.pages;
using mbi.window.web;
using Xunit;

namespace Window.Web.Tests
{
    /// <summary>One window and its page, with no window: what is said, in which order, and who takes what the page says (#2217).</summary>
    public sealed class WindowTalkTests : IValidationScheduler, IModuleLog, IDisposable
    {
        private static readonly byte[] Font = File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf"));
        private const string Look = @"{""t"":""theme"",""v"":1,""id"":""Clay System""}";

        private readonly Queue<Action> later = new();
        private readonly List<string> sent = new();
        private readonly List<string> infos = new();
        private readonly List<IDisposable> ends = new();
        private KeptParts parts = KeptParts.Install;
        private int kept, looks;
        private WindowSettings choices;
        private SampleProject project;

        public IDisposable After(TimeSpan delay, Action action) => new Idle();
        private sealed class Idle : IDisposable { public void Dispose() { } }
        public Task<T> Background<T>(Func<Task<T>> work) => work();
        public void Info(string message) => infos.Add(message);
        public void Warning(string message) => infos.Add("Warning: " + message);
        public void Error(string message, Exception exception) => infos.Add("Error: " + message);
        public void Dispose() { foreach (IDisposable end in Enumerable.Reverse(ends)) end.Dispose(); }

        private WindowTalk Talk(WindowSettings settings = null, FramePlaces places = null, string point = ".", IWindowClipboard clipboard = null)
        {
            var talk = new WindowTalk(sent.Add, later.Enqueue, this, 1100, 700, settings ?? WindowSettings.Install, parts, change =>
            {
                parts = change(parts);
                kept++;
            }, now => { looks++; return Look.Replace("Clay System", now.Look + " " + now.Theme); },
                change => choices = change(choices ?? WindowSettings.Install), "DuctX", "1.2.3", new NumberFormatInfo { NumberDecimalSeparator = point, NumberGroupSeparator = point == "." ? "," : "." }, Font, places, clipboard);
            ends.Add(talk);
            return talk;
        }

        private WindowTalk Ducts(WindowSettings settings = null, FramePlaces places = null, string point = ".", IWindowClipboard clipboard = null)
        {
            project = DuctX.Sample(this);
            ends.Add(project);
            IProductPages pages = new DuctX().CreatePages(project, project.Open);
            ends.Add(pages);
            WindowTalk talk = Talk(settings, places, point, clipboard);
            talk.Add(new FrameProject(project, pages, Array.Empty<string>()));
            return talk;
        }

        /// <summary>Runs the queue, and gives what was sent since the last time.</summary>
        private string[] Run()
        {
            while (later.Count > 0) later.Dequeue()();
            string[] all = sent.ToArray();
            sent.Clear();
            return all;
        }

        private static string[] Kinds(IEnumerable<string> messages) => messages.Select(m => m.Substring(6, m.IndexOf('"', 6) - 6)).ToArray();

        private static void Say(WindowTalk talk, string name, string fields = "") => talk.Receive(PageMessage.Read(@"{""t"":""" + name + @""",""v"":1" + fields + "}"));

        private static string[] Ready(WindowTalk talk, Func<string[]> run)
        {
            Say(talk, "ready", @",""protocol"":1");
            return run();
        }

        [Fact]
        public void A_title_tab_survives_resize_page_switches_and_return_to_the_pane()
        {
            var talk = Ducts(WindowSettings.Install.WithSidePaneAtStart(true));
            Ready(talk, Run);
            void Pin(string tab, string action) => talk.Receive(PageMessage.Read(WebMessages.Message("pin")
                .Add("project", project.Key).Add("tab", tab).Add("action", action).ToString()));
            string Frame() => Run().Last(m => m.StartsWith("{\"t\":\"frame\""));
            Pin("missing", "show");
            Assert.Empty(Run());
            talk.Resize(510, 550);
            Run();
            Pin("drawing", "show");
            Assert.Contains("\"pinned\":[{\"id\":\"drawing\"", Frame());
            talk.Resize(1450, 760);
            Assert.Contains(Run(), m => m.Contains("\"expanded\":true"));
            Pin("", "page");
            string page = Frame();
            Assert.DoesNotContain("\"tab\":\"drawing\"", page);
            Assert.Contains("\"pinned\"", page);
            Pin("issues", "show");
            string issues = Frame();
            Assert.Contains("\"tab\":\"issues\"", issues);
            Assert.Contains("\"id\":\"drawing\"", issues);
            Pin("drawing", "show");
            Assert.Contains("\"tab\":\"drawing\"", Frame());
            Pin("drawing", "return");
            string restored = Frame();
            Assert.Contains("\"tab\":\"drawing\"", restored);
            Assert.Contains("\"move\"", restored);
            Assert.Contains("\"pinned\":[{\"id\":\"issues\"", restored);
        }

        // What the main window last said of its frame, and of its widths where they changed.
        private static string Frame(IEnumerable<string> messages) => messages.Last(m => m.StartsWith("{\"t\":\"frame\"", StringComparison.Ordinal));
        private static string Widths(IEnumerable<string> messages) => messages.Last(m => m.StartsWith("{\"t\":\"widths\"", StringComparison.Ordinal));

        private string[] Title(WindowTalk talk, string tab, string action = "show")
        {
            talk.Receive(PageMessage.Read(WebMessages.Message("pin").Add("project", project.Key).Add("tab", tab).Add("action", action).ToString()));
            return Run();
        }

        private string[] Go(WindowTalk talk, string page, string tab)
        {
            talk.Receive(PageMessage.Read(WebMessages.Message("open").Add("project", project.Key).Add("page", page).Add("tab", tab).ToString()));
            return Run();
        }

        private static DrawingBody Tall(string title = "View", double width = 1)
        {
            // 1 m by 50 m, so that the height decides.
            var line = new Polyline(default, new[] { new Point2(0, 0), new Point2(width, 50) }, false, new StrokeStyle("drawing.structure", LineKind.Solid, 1, SizeUnit.Device));
            return new DrawingBody(new[] { DrawingView.Of("v", title, new Scene(default, new[] { new Layer("a", "drawing.structure", new[] { line }, 0) }, 1, "v"), PrintPalette.Default) }, "v");
        }

        // The paper has 16 px round what is drawn.
        private static string PaperHeight(int px) => " " + Math.Round((px - 32) * 25.4 / 96, 3).ToString(CultureInfo.InvariantCulture) + @"\""";

        private WindowTalk WithTabs(out Pages pages, params string[] tabs)
        {
            project = DuctX.Sample(this);
            ends.Add(project);
            pages = new Pages { Tabs = tabs.Select(id => new SideTab(id, id)).ToArray(), Drawing = Tall() };
            var talk = Talk(WindowSettings.Install.WithSidePaneAtStart(true));
            talk.Add(new FrameProject(project, pages, Array.Empty<string>()));
            return talk;
        }

        [Fact]
        public void Another_page_leaves_the_title_tab()
        {
            var talk = Ducts(WindowSettings.Install.WithSidePaneAtStart(true));
            Ready(talk, Run);
            var title = Title(talk, "drawing");
            Assert.Contains("\"tab\":\"drawing\"", Frame(title));
            Assert.DoesNotContain("\"move\":", Frame(title));
            var all = Go(talk, "fittings", "");
            Assert.Contains("\"page\":\"fittings\",\"tab\":\"issues\"", Frame(all));
            Assert.Contains("\"move\":", Frame(all));
            Assert.Contains("\"expanded\":false", Widths(all));
        }

        [Fact]
        public void A_title_tab_that_the_product_turns_off_leaves_the_title()
        {
            var talk = WithTabs(out var pages, "tab", "two", "three");
            Ready(talk, Run);
            Title(talk, "tab");
            Title(talk, "two");
            pages.Tabs = new[] { new SideTab("tab", "tab"), new SideTab("two", "two", inactive: InactiveReason.NotDecided), new SideTab("three", "three") };
            pages.Tell();
            var all = Run();
            Assert.Contains("\"tab\":\"three\"", Frame(all));
            Assert.Contains("\"pinned\":[{\"id\":\"tab\",\"title\":\"tab\"}]", Frame(all));
            Assert.Contains("\"expanded\":false", Widths(all));
            // On again it is a tab of the pane, as any new one.
            pages.Tabs = new[] { new SideTab("tab", "tab"), new SideTab("two", "two"), new SideTab("three", "three") };
            pages.Tell();
            Assert.Contains("\"pinned\":[{\"id\":\"tab\",\"title\":\"tab\"}]", Frame(Run()));
        }

        [Fact]
        public void A_tab_returns_from_the_page_and_a_link_finds_it_in_the_title()
        {
            var talk = Ducts(WindowSettings.Install.WithSidePaneAtStart(true));
            Ready(talk, Run);
            talk.Receive(PageMessage.Read(WebMessages.Message("pin").Add("project", "another").Add("tab", "drawing").Add("action", "show").ToString()));
            Assert.Empty(Run());
            Title(talk, "drawing");
            Assert.Contains("\"tab\":\"issues\"", Frame(Title(talk, "", "page")));
            var link = Go(talk, "", "drawing");
            Assert.Contains("\"tab\":\"drawing\"", Frame(link));
            Assert.Contains("\"expanded\":true", Widths(link));
            Title(talk, "", "page");
            var back = Frame(Title(talk, "drawing", "return"));
            Assert.Contains("\"tab\":\"drawing\"", back);
            Assert.DoesNotContain("\"pinned\":[{", back);
        }

        [Fact]
        public void Returning_another_tab_leaves_the_open_title_tab()
        {
            var talk = WithTabs(out _, "tab", "two", "three");
            Ready(talk, Run);
            Title(talk, "tab");
            Title(talk, "two");
            var all = Title(talk, "tab", "return");
            Assert.Contains("\"tab\":\"two\"", Frame(all));
            Assert.Contains("\"pinned\":[{\"id\":\"two\",\"title\":\"two\"}]", Frame(all));
            Assert.DoesNotContain("widths", Kinds(all));
        }

        [Fact]
        public void A_tab_returned_from_the_page_opens_in_the_pane()
        {
            var talk = WithTabs(out _, "tab", "two", "three");
            Ready(talk, Run);
            Title(talk, "two");
            Assert.DoesNotContain("\"tab\":\"two\"", Frame(Title(talk, "", "page")));
            Assert.Contains("\"tab\":\"two\"", Frame(Title(talk, "two", "return")));
        }

        [Fact]
        public void The_side_pane_is_after_a_title_tab_as_it_was_before()
        {
            var talk = WithTabs(out _, "tab", "two", "three");
            Ready(talk, Run);
            Title(talk, "tab");
            Title(talk, "two");
            string page = Frame(Title(talk, "", "page"));
            Press(talk, Button(page, "Side pane"));
            Assert.Contains("\"pane\":{\"width\":0,", Widths(Run()));
            Title(talk, "tab");
            var second = Title(talk, "two");
            Assert.Contains("\"tab\":\"two\"", Frame(second));
            Assert.Contains("\"pane\":{\"width\":0,", Widths(Title(talk, "", "page")));

            // In the title the button brings the pane, with the tab that is still in it.
            Press(talk, Button(Frame(Title(talk, "two")), "Side pane"));
            var all = Run();
            Assert.Contains("\"tab\":\"three\"", Frame(all));
            Assert.DoesNotContain("\"pane\":{\"width\":0,", Widths(all));
            Assert.Contains("\"expanded\":false", Widths(all));
        }

        [Fact]
        public void A_title_tab_closes_the_sidebar_that_lies_over_the_page()
        {
            var talk = Ducts(WindowSettings.Install.WithSidePaneAtStart(true));
            Ready(talk, Run);
            Title(talk, "drawing");
            Title(talk, "", "page");
            talk.Resize(600, 700);
            Run();
            Say(talk, "ready", @",""protocol"":1");
            Press(talk, Button(Frame(Run()), "Expand navigation"));
            Assert.Contains("\"over\":true", Widths(Run()));
            Assert.Contains("\"sidebar\":{\"width\":0,\"over\":false", Widths(Title(talk, "drawing")));
        }

        [Fact]
        public void A_title_tab_and_a_page_over_the_pane_draw_at_their_own_height()
        {
            var talk = WithTabs(out var pages, "tab", "two");
            pages.Page = Tall("Page");
            Ready(talk, Run);
            string Drawn(IEnumerable<string> all, string room) => all.Last(m => m.StartsWith("{\"t\":\"drawing\"", StringComparison.Ordinal) && m.Contains("\"room\":\"" + room + "\""));
            // The top row and the drawing's own choices: 45 and 44. The pane's row of tabs is not there.
            Assert.Contains(PaperHeight(700 - 45 - 44), Drawn(Title(talk, "tab"), "side"));
            string pane = Frame(Title(talk, "tab", "return"));
            Press(talk, Button(pane, "Bottom"));
            // 655 under the top row, half of it the pane's.
            Assert.Contains(PaperHeight(655 - 327 - WindowSizes.StatusLineHeight - 44), Drawn(Run(), "page"));
        }

        [Fact]
        public void A_separate_window_follows_its_tab()
        {
            var talk = WithTabs(out var pages, "tab", "two");
            Ready(talk, Run);
            var child = new List<string>();
            var view = SeparateTab(talk, child, "tab");
            Assert.Contains(child, m => m.StartsWith("{\"t\":\"standalone\"", StringComparison.Ordinal) && m.Contains("\"title\":\"tab\""));
            string[] Told()
            {
                Run();
                var all = child.ToArray();
                child.Clear();
                return all;
            }
            Told();
            view.Resize(1000, 500);
            Assert.Contains(PaperHeight(500 - 44), child.Last(m => m.StartsWith("{\"t\":\"drawing\"", StringComparison.Ordinal)));
            Told();
            view.Resize(800, 500);
            Assert.Contains("\"width\":800", Widths(Told()));
            pages.Drawing = Tall(width: 2);
            pages.Tell();
            Assert.Contains("drawing", Kinds(Told()));
            pages.Drawing = Tall(width: 3);
            pages.TellBody("two");
            Assert.Empty(Told());
            pages.TellBody("tab");
            Assert.Contains("drawing", Kinds(Told()));
            bool activated = false;
            view.Activated += () => activated = true;
            Go(talk, "", "tab");
            Assert.True(activated);
            pages.Tabs = new[] { new SideTab("tab", "tab", inactive: InactiveReason.NotDecided), new SideTab("two", "two") };
            pages.Tell();
            Run();
            Assert.True(view.IsClosed);
        }

        [Fact]
        public void A_title_tab_moved_to_a_window_leaves_the_title_and_takes_no_place_when_it_closes()
        {
            var talk = WithTabs(out _, "tab", "two", "three");
            Ready(talk, Run);
            Title(talk, "two");
            Title(talk, "tab");
            DetachedTab view = null;
            talk.Detaching += made => view = made;
            talk.Receive(PageMessage.Read(WebMessages.Message("detach").Add("project", project.Key).Add("tab", "tab").ToString()));
            var all = Run();
            Assert.Contains("\"tab\":\"three\"", Frame(all));
            Assert.Contains("\"pinned\":[{\"id\":\"two\",\"title\":\"two\"}]", Frame(all));
            Assert.Contains("\"expanded\":false", Widths(all));
            Title(talk, "two");
            view.Dispose();
            all = Run();
            Assert.Contains("\"tab\":\"two\"", Frame(all));
            Assert.DoesNotContain("widths", Kinds(all));
        }

        [Fact]
        public void A_window_that_closes_opens_no_pane_in_another_project()
        {
            var talk = WithTabs(out _, "tab", "two");
            Ready(talk, Run);
            var view = SeparateTab(talk, new List<string>(), "tab");
            var other = DuctX.Sample(this);
            ends.Add(other);
            talk.Add(new FrameProject(other, new Pages { Tabs = new[] { new SideTab("tab", "tab") }, Drawing = Tall() }, Array.Empty<string>()));
            Assert.True(talk.Show(other.Key));
            Press(talk, Button(Frame(Run()), "Side pane"));
            Assert.Contains("\"pane\":{\"width\":0,", Widths(Run()));
            view.Dispose();
            Assert.Empty(Run());
        }

        [Fact]
        public void A_tab_whose_window_fails_comes_back()
        {
            var talk = WithTabs(out _, "tab", "two");
            Ready(talk, Run);
            int asked = 0;
            talk.Detaching += _ =>
            {
                asked++;
                throw new InvalidOperationException("No window.");
            };
            var detach = PageMessage.Read(WebMessages.Message("detach").Add("project", project.Key).Add("tab", "tab").ToString());
            for (int i = 1; i <= 2; i++)
            {
                Assert.Throws<InvalidOperationException>(() => talk.Receive(detach));
                Assert.Equal(i, asked);
                Run();
                Say(talk, "ready", @",""protocol"":1");
                Assert.Contains("\"tab\":\"tab\"", Frame(Run()));
            }
        }

        [Fact]
        public void Detached_tabs_are_live_separate_and_close_with_their_project()
        {
            var talk = Ducts(WindowSettings.Install.WithSidePaneAtStart(true));
            Ready(talk, Run);
            var views = new List<DetachedTab>();
            var child = new List<string>();
            talk.Detaching += view =>
            {
                views.Add(view);
                view.Connect(child.Add, 1000, 720);
                view.Receive(PageMessage.Read(@"{""t"":""ready"",""v"":1,""protocol"":1}"));
            };
            void Detach(string tab, string owner = null) => talk.Receive(PageMessage.Read(WebMessages.Message("detach")
                .Add("project", owner ?? project.Key).Add("tab", tab).ToString()));
            Detach("drawing", "another");
            Detach("unknown");
            Assert.Empty(views);
            Detach("drawing");
            var drawing = Assert.Single(views);
            Run();
            Assert.Contains("drawing", Kinds(child));
            Assert.DoesNotContain("table", Kinds(child));
            bool activated = false;
            drawing.Activated += () => activated = true;
            Detach("drawing");
            Assert.True(activated);
            Assert.Single(views);
            child.Clear();
            Detach("issues");
            Run();
            Assert.Contains("findings", Kinds(child));
            Assert.Equal(2, views.Count);
            child.Clear();
            Say(talk, "setting", @",""id"":""theme"",""value"":""dark""");
            Run();
            Assert.Equal(2, Kinds(child).Count(name => name == "theme"));
            drawing.Dispose();
            Assert.Contains(Run(), m => m.Contains("\"tab\":\"drawing\""));
            Assert.False(views[1].IsClosed);
            Assert.True(talk.Remove(project.Key));
            Assert.True(views[1].IsClosed);
        }

        [Fact]
        public void Ready_repeats_the_open_tabs_facts_once()
        {
            project = DuctX.Sample(this);
            ends.Add(project);
            var pages = new DuctX().CreatePages(project, project.Open);
            var product = new WithBody(pages, id => id == "drawing" ? new FactsBody("Details", null, "No selection.") : pages.Body(id));
            ends.Add(product);
            var talk = Talk();
            talk.Add(new FrameProject(project, product, Array.Empty<string>()));
            talk.Receive(PageMessage.Read(WebMessages.Message("open").Add("project", project.Key).Add("page", "").Add("tab", "drawing").ToString()));
            string Reload() => Assert.Single(Ready(talk, Run), m => m.StartsWith("{\"t\":\"facts\""));
            string first = Reload();
            Assert.EndsWith("\"none\":\"No selection.\",\"sections\":[]}", first);
            Assert.Equal(first, Reload());
        }

        [Fact]
        public void Issues_follow_the_open_tab_and_ready_repeats_the_whole_list()
        {
            var talk = Ducts();
            void Open(string page, string tab) => talk.Receive(PageMessage.Read(WebMessages.Message("open")
                .Add("project", project.Key).Add("page", page).Add("tab", tab).ToString()));
            string[] Issues() => Run().Where(m => m.StartsWith("{\"t\":\"findings\"")).ToArray();
            Ready(talk, Run);
            Open(DuctX.SettingsPage, "");
            Open("", "issues");
            var waiting = Assert.Single(Issues());
            Assert.Contains("\"rows\":[]", waiting);
            Assert.Contains("""{"name":"Checking for issues","slow":"The checks are taking longer than 10 seconds. The list fills when they finish.","after":10000}""", waiting);
            project.Check();
            var list = Assert.Single(Issues());
            PaneViewTests.AssertFixture(list, project.Key);
            project.Check();
            Assert.Empty(Issues());
            Assert.Contains(list, Ready(talk, Run));
            talk.Receive(PageMessage.Read(WebMessages.Message("choose").Add("project", project.Key)
                .Add("tab", "issues").Add("what", "finding").Add("value", "1").ToString()));
            Assert.Contains(Run(), m => m.StartsWith("{\"t\":\"go\"") && m.Contains("\"table\":\"ducts\",\"row\":2") && m.Contains("\"stay\":false"));
            Open("", "drawing");
            Run();
            var row = project.Edits.Current.Tables["ducts"].Rows.Last();
            project.Edits.Submit(new EditBatch("Size").Set("ducts", new RowRef(row.Key, row.SheetRow), "Size", CellValue.FromText("A")));
            project.Check();
            Assert.Empty(Issues());
            Open("", "issues");
            Assert.Contains("\"empty\":\"No issues.\",\"note\":null", Assert.Single(Issues()));
        }

        [Fact]
        public void A_broken_finding_destination_reports_the_note_before_throwing_on_its_own_turn()
        {
            project = DuctX.Sample(this);
            ends.Add(project);
            var pages = new DuctX().CreatePages(project, project.Open);
            var list = (FindingsBody)pages.Body("issues");
            var broken = new FindingsBody(list.Place, _ => throw new InvalidOperationException("Destination"),
                (_, outcome) => outcome.ToString(), list.Options);
            var product = new WithBody(pages, id => id == "issues" ? broken : pages.Body(id));
            ends.Add(product);
            var talk = Talk();
            talk.Add(new FrameProject(project, product, Array.Empty<string>()));
            project.Check();
            talk.Receive(PageMessage.Read(WebMessages.Message("open").Add("project", project.Key).Add("page", "").Add("tab", "issues").ToString()));
            Ready(talk, Run);
            talk.Receive(PageMessage.Read(WebMessages.Message("choose").Add("project", project.Key)
                .Add("tab", "issues").Add("what", "finding").Add("value", "1").ToString()));
            Assert.Contains("\"note\":\"NotThisTable\"", Assert.Single(sent));
            Assert.Equal("Destination", Assert.Throws<InvalidOperationException>(() => Run()).Message);
        }

        [Fact]
        public void Empty_fittings_can_undo_the_deletion_of_all_ducts()
        {
            WindowTalk talk = Ducts();
            var batch = new EditBatch("Delete");
            foreach (var row in project.Edits.Current.Tables["ducts"].Rows)
                batch.DeleteRow("ducts", new RowRef(row.Key, row.SheetRow));
            project.Edits.Submit(batch);
            Say(talk, "open", @",""project"":""" + project.Key + @""",""page"":""fittings"",""tab"":""""");
            var empty = Ready(talk, Run);
            Assert.DoesNotContain("table", Kinds(empty));
            Assert.Contains(empty, m => m.Contains("No ducts yet."));
            Say(talk, "undo", @",""page"":"""",""project"":""" + project.Key + @""",""edit"":1");
            var messages = Run();
            var kinds = Kinds(messages);
            Assert.True(Array.IndexOf(kinds, "frame") >= 0 && Array.IndexOf(kinds, "frame") < Array.IndexOf(kinds, "answer"));
            Assert.True(Array.IndexOf(kinds, "answer") < Array.IndexOf(kinds, "go"));
            Assert.Contains("\"page\":\"" + WindowFrame.PlaceOf(project.Key, "ducts") + "\"", messages.Single(m => m.StartsWith("{\"t\":\"answer\"")));
            Assert.Contains("\"table\":\"ducts\"", messages.Single(m => m.StartsWith("{\"t\":\"go\"")));
        }

        [Fact]
        public void An_undo_works_where_the_body_of_the_open_page_failed()
        {
            project = DuctX.Sample(this);
            ends.Add(project);
            var pages = new WithBody(new DuctX().CreatePages(project, project.Open), _ => throw new InvalidOperationException("No body."));
            ends.Add(pages);
            WindowTalk talk = Talk();
            var row = project.Edits.Current.Tables["ducts"].Rows[0];
            project.Edits.Submit(new EditBatch("Fix").Set("ducts", new RowRef(row.Key, row.SheetRow), "Length", CellValue.FromNumber(5)));
            talk.Add(new FrameProject(project, pages, Array.Empty<string>()));
            Say(talk, "ready", @",""protocol"":1");
            while (later.Count > 0)
            {
                try { later.Dequeue()(); }
                catch (InvalidOperationException) { }
            }
            Say(talk, "undo", @",""page"":"""",""project"":""" + project.Key + @""",""edit"":1");
            Assert.Equal(CellValue.FromNumber(4200), project.Edits.Current.Tables["ducts"].Rows[0]["Length"]);
        }

        internal string[] Results(ResultsBody body = null)
        {
            project = DuctX.Sample(this);
            ends.Add(project);
            IProductPages pages = new DuctX().CreatePages(project, project.Open);
            ends.Add(pages);
            var talk = Talk();
            talk.Add(new FrameProject(project, body == null ? pages : new WithBody(pages, _ => body), Array.Empty<string>()));
            Say(talk, "open", $",\"project\":\"{project.Key}\",\"page\":\"losses\",\"tab\":\"\"");
            return Ready(talk, Run).Where(m => m.StartsWith("{\"t\":\"table\""))
                .Select(m => m.Replace(WindowFrame.PlaceOf(project.Key, "losses"), "9:project-1losses")).ToArray();
        }

        internal sealed class WithBody : IProductPages
        {
            private readonly IProductPages pages;
            private readonly Func<string, PageData> body;
            public WithBody(IProductPages pages, Func<string, PageData> body) { this.pages = pages; this.body = body; }
            public WindowContent Content => pages.Content;
            public event Action ContentChanged { add => pages.ContentChanged += value; remove => pages.ContentChanged -= value; }
            public event Action StatusChanged { add => pages.StatusChanged += value; remove => pages.StatusChanged -= value; }
            public event Action<PagePlace> Going { add => pages.Going += value; remove => pages.Going -= value; }
            private Action<string> bodyChanged;
            public event Action<string> BodyChanged { add { pages.BodyChanged += value; bodyChanged += value; } remove { pages.BodyChanged -= value; bodyChanged -= value; } }
            public void TellBody(string id) => bodyChanged?.Invoke(id);
            public PageData Body(string id) => body(id);
            public PagePlace PlaceOf(string tableId, RowSnapshot row) => pages.PlaceOf(tableId, row);
            void IProductPages.Opened(string pageId) { }
            void IProductPages.Typing(TypedRow row) { }
            public void Dispose() => pages.Dispose();
        }

        [Fact]
        public void A_detached_drawing_shows_the_selected_zone_as_Settings_says()
        {
            project = DuctX.Sample(this);
            ends.Add(project);
            var pages = new DuctX().CreatePages(project, project.Open);
            var drawing = (DrawingBody)pages.Body("drawing");
            var product = new WithBody(pages, id => id != "drawing" ? pages.Body(id)
                : new DrawingBody(drawing.Views, drawing.Shown.Id, drawing.Show, range: new Bounds(0, 0, 1, 1)));
            ends.Add(product);
            var talk = Talk(WindowSettings.Install.WithSidePaneAtStart(true));
            talk.Add(new FrameProject(project, product, Array.Empty<string>()));
            Ready(talk, Run);
            var child = new List<string>();
            DetachedTab view = null;
            talk.Detaching += tab =>
            {
                view = tab;
                tab.Connect(child.Add, 1000, 720);
                tab.Receive(PageMessage.Read(@"{""t"":""ready"",""v"":1,""protocol"":1}"));
            };
            talk.Receive(PageMessage.Read(WebMessages.Message("detach").Add("project", project.Key).Add("tab", "drawing").ToString()));
            Run();
            Assert.DoesNotContain(child, m => m.Contains("\"band\""));
            Say(talk, "setting", @",""id"":""zone"",""value"":""band""");
            Assert.Contains("\"band\"", child.Last());
            Say(talk, "setting", @",""id"":""zone"",""value"":""bars""");
            Assert.DoesNotContain("\"band\"", child.Last());
            int before = child.Count;
            view.Dispose();
            Say(talk, "setting", @",""id"":""zone"",""value"":""band""");
            Assert.Equal(before, child.Count);
        }

        [Fact]
        public void A_sketch_over_the_tables_goes_while_its_tab_has_a_window_of_its_own()
        {
            project = DuctX.Sample(this);
            ends.Add(project);
            var pages = new DuctX().CreatePages(project, project.Open);
            var guide = DuctX.SizeGuide();
            var product = new WithBody(pages, id => id != DuctX.DuctsPage ? pages.Body(id)
                : new TablesBody(null, new[] { new TablePart(DuctX.Ducts) },
                    () => new TableSketch("drawing", "Overview", guide.Says, guide.Scene, 480, 128, guide.Print)));
            ends.Add(product);
            var talk = Talk(WindowSettings.Install.WithSidePaneAtStart(true));
            talk.Add(new FrameProject(project, product, Array.Empty<string>()));
            Ready(talk, Run);
            Say(talk, "open", @",""project"":""" + project.Key + @""",""tab"":"""",""page"":""" + DuctX.DuctsPage + @"""");
            bool Overview() => Run().Any(m => m.Contains("Overview"));
            Assert.False(Overview());
            DetachedTab view = null;
            talk.Detaching += tab =>
            {
                view = tab;
                tab.Connect(_ => { }, 1000, 720);
                tab.Receive(PageMessage.Read(@"{""t"":""ready"",""v"":1,""protocol"":1}"));
            };
            Say(talk, "detach", @",""project"":""" + project.Key + @""",""tab"":""drawing""");
            Assert.NotNull(view);
            Assert.False(Overview());
            view.Dispose();             // the drawing comes back to the pane
            Assert.False(Overview());
            Say(talk, "open", @",""project"":""" + project.Key + @""",""page"":"""",""tab"":""issues""");
            Assert.True(Overview());
        }

        private static int Button(string frame, string label)
        {
            int at = frame.IndexOf(@",""label"":""" + label + @"""", StringComparison.Ordinal);
            string press = @"""press"":";
            return int.Parse(frame.Substring(frame.LastIndexOf(press, at, StringComparison.Ordinal) + press.Length).Split(',')[0], CultureInfo.InvariantCulture);
        }

        private static void Press(WindowTalk talk, int button) => Say(talk, "press", @",""button"":" + button + @",""confirmed"":false");

        private sealed class Five : IWindowClipboard
        {
            public string ReadText() => "5";
            public string ReadSpreadsheet(string text, out bool failed)
            {
                failed = false;
                return null;
            }
        }

        private DetachedTab SeparateTab(WindowTalk talk, List<string> child, string id = "drawing")
        {
            DetachedTab view = null;
            talk.Detaching += tab =>
            {
                view = tab;
                tab.Connect(child.Add, 1000, 720);
                tab.Receive(PageMessage.Read(@"{""t"":""ready"",""v"":1,""protocol"":1}"));
            };
            talk.Receive(PageMessage.Read(WebMessages.Message("detach").Add("project", project.Key).Add("tab", id).ToString()));
            Run();
            return view;
        }

        private WindowTalk WithDrawing(Func<DrawingBody, DrawingBody> make, FramePlaces places = null, Func<string> title = null)
        {
            project = DuctX.Sample(this);
            ends.Add(project);
            var pages = new DuctX().CreatePages(project, project.Open);
            var drawing = (DrawingBody)pages.Body("drawing");
            var product = new WithBody(pages, id => id == "drawing" ? make(drawing) : pages.Body(id));
            ends.Add(product);
            var talk = Talk(WindowSettings.Install.WithSidePaneAtStart(true), places);
            talk.Add(new FrameProject(project, product, Array.Empty<string>(), title));
            Ready(talk, Run);
            return talk;
        }

        private PageMessage Choose(string what, string value, string tab = "drawing") => PageMessage.Read(WebMessages.Message("choose")
            .Add("project", project.Key).Add("page", "").Add("tab", tab).Add("what", what).Add("value", value).ToString());

        private void ShowAnotherProject(WindowTalk talk)
        {
            var other = PumpX.Sample(this);
            ends.Add(other);
            IProductPages pages = new PumpX().CreatePages(other, other.Open);
            ends.Add(pages);
            talk.Add(new FrameProject(other, pages, Array.Empty<string>()));
            Assert.True(talk.Show(other.Key));
            Run();
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_link_in_a_separate_window_shows_its_own_project(bool behind)
        {
            var talk = WithDrawing(d => new DrawingBody(d.Views, d.Shown.Id, d.Show, notes: new[] { new BodyNote("See fittings", () => PagePlace.Of("fittings")) }));
            var view = SeparateTab(talk, new List<string>());
            if (behind) ShowAnotherProject(talk);
            view.Receive(Choose("note", "See fittings"));
            string frame = Run().Last(m => m.StartsWith("{\"t\":\"frame\""));
            Assert.Contains("\"open\":{\"project\":\"" + project.Key + "\",\"page\":\"fittings\"", frame);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_pick_in_a_separate_window_moves_its_own_projects_cursor(bool behind)
        {
            var talk = Ducts(WindowSettings.Install.WithSidePaneAtStart(true));
            Ready(talk, Run);
            var view = SeparateTab(talk, new List<string>());
            if (behind) ShowAnotherProject(talk);
            view.Receive(PageMessage.Read(WebMessages.Message("picked").Add("project", project.Key).Add("page", "").Add("tab", "drawing")
                .Add("room", "side").Add("entity", "row:ducts/D-02").ToString()));
            Assert.Contains(Run(), m => m.StartsWith("{\"t\":\"go\"") && m.Contains("\"table\":\"ducts\",\"row\":2"));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void An_issue_in_a_separate_window_moves_its_own_projects_cursor(bool behind)
        {
            var talk = Ducts(WindowSettings.Install.WithSidePaneAtStart(true));
            Ready(talk, Run);
            var child = new List<string>();
            var view = SeparateTab(talk, child, "issues");
            project.Check();
            Run();
            Assert.Contains("\"id\":1,", child.Last(m => m.StartsWith("{\"t\":\"findings\"")));
            if (behind) ShowAnotherProject(talk);
            view.Receive(Choose("finding", "1", "issues"));
            Assert.Contains(Run(), m => m.StartsWith("{\"t\":\"go\"") && m.Contains("\"table\":\"ducts\""));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_choice_is_dropped_while_a_button_works(bool separate)
        {
            int chosen = 0;
            Action during = () => { };
            var button = new FrameButton(new ButtonSlot(ButtonScope.Fixed, "job", null, new ButtonAction(() => during())), "Job");
            var choice = new RowChoice("Pile", new[] { new ChoiceRowItem("A"), new ChoiceRowItem("B") }, "A", _ => chosen++);
            var talk = WithDrawing(d => new DrawingBody(d.Views, d.Shown.Id, d.Show, choice), new FramePlaces(() => new[] { button }));
            Say(talk, "ready", @",""protocol"":1");
            string frame = Run().Last(m => m.StartsWith("{\"t\":\"frame\""));
            var view = separate ? SeparateTab(talk, new List<string>()) : null;
            void Pick()
            {
                if (separate) view.Receive(Choose("choice", "B"));
                else talk.Receive(Choose("choice", "B"));
            }
            during = Pick;
            int at = frame.IndexOf(",\"label\":\"Job\"", StringComparison.Ordinal);
            string press = "\"press\":";
            string id = frame.Substring(frame.LastIndexOf(press, at, StringComparison.Ordinal) + press.Length).Split(',')[0];
            Say(talk, "press", @",""button"":" + id + @",""confirmed"":false");
            Assert.Equal(0, chosen);
            Run();
            Pick();
            Assert.Equal(1, chosen);
        }

        [Fact]
        public void A_separate_windows_title_follows_the_projects_name()
        {
            string name = "Project 1";
            var talk = WithDrawing(d => d, title: () => name);
            var view = SeparateTab(talk, new List<string>());
            Assert.Equal("Project 1 / Drawing", view.Title);
            int told = 0;
            view.TitleChanged += () => told++;
            void Refresh(string page)
            {
                talk.Receive(PageMessage.Read(WebMessages.Message("open").Add("project", project.Key).Add("page", page).Add("tab", "").ToString()));
                Run();
            }
            name = "Tower";
            Refresh("fittings");
            Refresh("ducts");
            Assert.Equal(("Tower / Drawing", 1), (view.Title, told));
            view.Dispose();
            name = "Bridge";
            Refresh("fittings");
            Assert.Equal(("Tower / Drawing", 1), (view.Title, told));
        }

        [Fact]
        public void Paste_stores_the_windows_number_and_answers_once()
        {
            WindowTalk talk = Ducts(clipboard: new Five());
            Ready(talk, Run);
            Say(talk, "paste", @",""page"":""" + WindowFrame.PlaceOf(project.Key, "ducts") +
                @""",""table"":""ducts"",""rows"":""1"",""columns"":""6:Length"",""edit"":1");
            Assert.Equal(CellValue.FromNumber(5), project.Edits.Current.Tables["ducts"].Rows.Single(r => r.Key == "D-01")["Length"]);
            Assert.Single(Kinds(Run()), "answer");
        }

        [Fact]
        public void A_ready_page_gets_its_look_its_places_and_then_what_stands_in_them()
        {
            WindowTalk talk = Ducts();
            // Nothing before that: it would come without its look.
            Assert.Empty(Run());
            string[] all = Ready(talk, Run);
            Assert.Equal(new[] { "theme", "widths", "frame", "table", "table" }, Kinds(all));
            Assert.Equal(Look, all[0]);
            // Loaded again, it gets all of it again.
            Assert.Equal(all, Ready(talk, Run));
            Assert.Empty(infos);
        }

        // The page holds the table's keys until this answer, and by no clock: one that never comes would leave the table deaf.
        [Theory]
        [InlineData("refused", "abc", true, false)]
        [InlineData("off", "1200", false, false)]
        [InlineData("done, and nothing opened", "1200", true, false)]
        [InlineData("failed", "1200", true, true)]
        public void Every_press_by_a_rows_key_is_answered(string how, string value, bool on, bool fails)
        {
            var action = new FrameButton(new ButtonSlot(ButtonScope.Fixed, "row", null,
                new ButtonAction(() => { if (fails) throw new InvalidOperationException("No."); }, () => on, () => "Not now.",
                    shortcut: new ButtonShortcut(ConsoleKey.Enter, ConsoleModifiers.Control))), "Open row");
            var talk = Ducts(places: new FramePlaces(() => new[] { action }));
            int button = Button(Ready(talk, Run)[2], "Open row");
            string page = WindowFrame.PlaceOf(project.Key, "ducts");
            Say(talk, "select", $",\"page\":\"{page}\",\"table\":\"ducts\",\"row\":2,\"column\":\"Length\",\"here\":true");
            Say(talk, "typed", $",\"page\":\"{page}\",\"table\":\"ducts\",\"row\":2,\"column\":\"Length\",\"edit\":1,\"text\":\"{value}\",\"back\":false");
            Run();
            try { Say(talk, "press", @",""button"":" + button + @",""confirmed"":false,""rowKey"":true"); }
            catch (InvalidOperationException) when (fails) { }
            string[] kinds = Kinds(Run());
            Assert.True(kinds.Count(k => k == "pressed") == 1, how + ": " + string.Join(", ", kinds));
        }

        [Theory]
        [InlineData("Length", "abc", false)]
        [InlineData("Mark", "D-01", false)]
        [InlineData("Length", "1200", true)]
        public void A_page_shortcut_waits_for_the_cell(string column, string value, bool opens)
        {
            int runs = 0;
            var action = new FrameButton(new ButtonSlot(ButtonScope.Fixed, "row", null,
                new ButtonAction(() => runs++, shortcut: new ButtonShortcut(ConsoleKey.Enter, ConsoleModifiers.Control))), "Open row");
            var talk = Ducts(places: new FramePlaces(() => new[] { action }));
            int button = Button(Ready(talk, Run)[2], "Open row");
            string page = WindowFrame.PlaceOf(project.Key, "ducts");
            Say(talk, "select", $",\"page\":\"{page}\",\"table\":\"ducts\",\"row\":2,\"column\":\"{column}\",\"here\":true");
            Say(talk, "typed", $",\"page\":\"{page}\",\"table\":\"ducts\",\"row\":2,\"column\":\"{column}\",\"edit\":1,\"text\":\"{value}\",\"back\":false");
            Say(talk, "press", @",""button"":" + button + @",""confirmed"":false,""rowKey"":true");
            var messages = Run();
            Assert.Equal(opens, runs == 1);
            if (opens) return;
            Assert.Contains(messages, m => m.Contains("\"refused\""));
            Press(talk, button);
            Assert.Equal(1, runs);
        }

        // Only the press that Ctrl+Enter sends with the value waits for it. The next button that the user presses is another wish.
        [Fact]
        public void A_refused_cell_stops_no_other_button()
        {
            var talk = Ducts();
            int button = Button(Ready(talk, Run)[2], "Collapse navigation");
            string page = WindowFrame.PlaceOf(project.Key, "ducts");
            Say(talk, "typed", $",\"page\":\"{page}\",\"table\":\"ducts\",\"row\":2,\"column\":\"Length\",\"edit\":1,\"text\":\"abc\",\"back\":false");
            Run();
            Press(talk, button);
            Assert.Contains("widths", Kinds(Run()));
        }

        [Fact]
        public void A_refused_cell_loses_nothing_that_is_typed_after_it()
        {
            var talk = Ducts();
            Ready(talk, Run);
            string page = WindowFrame.PlaceOf(project.Key, "ducts");
            void Type(int edit, string text) => Say(talk, "typed",
                $",\"page\":\"{page}\",\"table\":\"ducts\",\"row\":2,\"column\":\"Length\",\"edit\":{edit},\"text\":\"{text}\",\"back\":false");
            Type(1, "abc");
            Type(2, "1200");
            Assert.Equal(CellValue.FromNumber(1200), project.Edits.Current.Tables["ducts"].Rows.Single(r => r.Key == "D-02")["Length"]);
        }

        // The cursor now belongs to the other page.
        [Fact]
        public void A_press_after_another_page_runs()
        {
            var talk = Ducts();
            Ready(talk, Run);
            string page = WindowFrame.PlaceOf(project.Key, "ducts");
            Say(talk, "typed", $",\"page\":\"{page}\",\"table\":\"ducts\",\"row\":2,\"column\":\"Length\",\"edit\":1,\"text\":\"abc\",\"back\":false");
            Say(talk, "open", $",\"project\":\"{project.Key}\",\"page\":\"fittings\",\"tab\":\"\"");
            int button = Button(Run().Last(m => m.StartsWith("{\"t\":\"frame\"")), "Collapse navigation");
            Press(talk, button);
            Assert.Contains("widths", Kinds(Run()));
        }

        // The card asks after the press, and its yes comes with nothing between it and the refused cell.
        [Fact]
        public void The_yes_of_a_card_is_never_stopped_by_a_refused_cell()
        {
            int runs = 0;
            var ask = new FrameButton(new ButtonSlot(ButtonScope.Fixed, "ask", null,
                new ButtonAction(() => runs++, confirm: new ConfirmRequest("Run?", null, "Run"))), "Ask first");
            var talk = Ducts(places: new FramePlaces(() => new[] { ask }));
            int button = Button(Ready(talk, Run)[2], "Ask first");
            string page = WindowFrame.PlaceOf(project.Key, "ducts");
            Say(talk, "typed", $",\"page\":\"{page}\",\"table\":\"ducts\",\"row\":2,\"column\":\"Length\",\"edit\":1,\"text\":\"abc\",\"back\":false");
            Say(talk, "press", @",""button"":" + button + @",""confirmed"":true");
            Assert.Equal(1, runs);
        }

        [Fact]
        public void Calculate_opens_the_pane_at_its_width_before_it_is_drawn_in()
        {
            WindowTalk talk = Ducts();
            string frame = Ready(talk, Run)[2];
            Press(talk, Button(frame, "Calculate"));
            string[] all = Run();
            Assert.Equal(new[] { "widths", "frame", "pane", "drawing", "marked" }, Kinds(all));
            Assert.Contains(@"""pane"":{""width"":332,", all[0]);
            Assert.Contains(@"""tab"":""drawing""", all[1]);

            // The pane's own after the frame, also for a page that was loaded again.
            Assert.Equal(new[] { "theme", "widths", "frame", "table", "table", "pane", "drawing", "marked" }, Kinds(Ready(talk, Run)));
        }

        [Fact]
        public void An_edge_that_is_dragged_is_sent_at_once_and_kept_at_its_end()
        {
            WindowTalk talk = Ducts();
            Ready(talk, Run);
            Say(talk, "drag", @",""edge"":""sidebar"",""state"":""moving"",""width"":280");
            Assert.Contains(@"""sidebar"":{""width"":280,", Assert.Single(Run()));
            Assert.Equal(0, kept);
            Say(talk, "drag", @",""edge"":""sidebar"",""state"":""done"",""width"":280");
            Assert.Empty(Run());
            Assert.Equal(1, kept);
            Assert.Equal(280, parts.SidebarWidth);

            Assert.Throws<PageMessageException>(() => Say(talk, "drag", @",""edge"":""x"",""state"":""done"",""width"":280"));
            Say(talk, "drag", @",""edge"":""sidebar"",""state"":""moving"",""width"":300");
            Assert.Equal(new[] { "widths" }, Kinds(Run()));
        }

        [Fact]
        public void The_drawing_is_fitted_again_when_the_panes_edge_is_let_go()
        {
            WindowTalk talk = Ducts(WindowSettings.Install.WithSidePaneAtStart(true));
            Ready(talk, Run);
            Say(talk, "drag", @",""edge"":""pane"",""state"":""moving"",""width"":400");
            Assert.Equal(new[] { "widths" }, Kinds(Run()));
            Say(talk, "drag", @",""edge"":""pane"",""state"":""done"",""width"":400");
            Assert.Equal(new[] { "drawing", "marked" }, Kinds(Run()));
        }

        [Fact]
        public void The_page_has_the_panes_width_before_the_drawing_made_for_it()
        {
            WindowTalk talk = Ducts(WindowSettings.Install.WithSidePaneAtStart(true));
            Ready(talk, Run);
            Say(talk, "drag", @",""edge"":""pane"",""state"":""done"",""width"":400");
            Run();
            talk.Resize(1000, 700);
            Assert.Equal(new[] { "widths", "drawing", "marked" }, Kinds(Run()));
        }

        [Fact]
        public void A_window_whose_edge_is_dragged_is_drawn_once_at_the_end()
        {
            WindowTalk talk = Ducts(WindowSettings.Install.WithSidePaneAtStart(true));
            Press(talk, Button(Ready(talk, Run)[2], "Expand"));
            Run();
            foreach (int width in new[] { 1050, 1000 }) talk.Resize(width, 700, true);
            Assert.Equal(new[] { "widths", "widths" }, Kinds(Run()));
            talk.Resize(1000, 700);
            Assert.Equal(new[] { "drawing", "marked" }, Kinds(Run()));
            // The height alone counts too, and the same size does not.
            talk.Resize(1000, 600, true);
            Assert.Empty(Run());
            talk.Resize(1000, 600);
            Assert.Equal(new[] { "drawing", "marked" }, Kinds(Run()));
            talk.Resize(1000, 600);
            Assert.Empty(Run());
        }

        [Fact]
        public void The_drawing_has_the_height_that_the_rows_over_it_leave()
        {
            project = DuctX.Sample(this);
            ends.Add(project);
            // 1 m by 50 m, so that the height decides; its paper has 16 px round it.
            var line = new Polyline(default, new[] { new Point2(0, 0), new Point2(1, 50) }, false, new StrokeStyle("drawing.structure", LineKind.Solid, 1, SizeUnit.Device));
            var tall = DrawingView.Of("v", "View", new Scene(default, new[] { new Layer("a", "drawing.structure", new[] { line }, 0) }, 1, "v"), PrintPalette.Default);
            WindowTalk talk = Talk(WindowSettings.Install.WithSidePaneAtStart(true));
            talk.Add(new FrameProject(project, new Pages { Tabs = new[] { new SideTab("tab", "Tab") }, Drawing = new DrawingBody(new[] { tall }, "v") }, Array.Empty<string>()));
            string Height(int px) => " " + Math.Round((px - 32) * 25.4 / 96, 3).ToString(CultureInfo.InvariantCulture) + @"\""";
            // The top row, the pane's tabs and its choices: 45, 45 and 44. The status line stands under the page alone.
            Assert.Contains(Height(700 - 134), Ready(talk, Run).Last());
            talk.Resize(1100, 500);
            Assert.Contains(Height(500 - 134), Ready(talk, Run).Last());
        }

        [Fact]
        public void The_windows_own_places_and_the_users_separators_arrive()
        {
            FrameButton Slot(string label) => new FrameButton(new ButtonSlot(ButtonScope.Fixed, label, null, new ButtonAction(() => { })), label);
            var account = new FrameAccount("Sample user", null, new[] { new[] { Slot("Log out") } });
            WindowTalk talk = Ducts(places: new FramePlaces(() => new[] { Slot("New") }, key => new[] { new[] { Slot("Save") } }, () => account), point: ",");
            string frame = Ready(talk, Run)[2];
            Assert.Contains(@"""account"":{""name"":""Sample user""", frame);
            foreach (string label in new[] { "New", "Save", "Settings", "Log out" }) Assert.Contains(@"""label"":""" + label + @"""", frame);
            Say(talk, "typed", @",""page"":""" + WindowFrame.PlaceOf(project.Key, "ducts") + @""",""table"":""ducts"",""row"":2,""column"":""Length"",""edit"":1,""text"":""3,1"",""back"":false");
            Run();
            Assert.Equal(CellValue.FromNumber(3.1), project.Edits.Current.Tables["ducts"].Rows.Single(r => r.Key == "D-02")["Length"]);
        }

        [Fact]
        public void A_narrow_window_loses_its_sidebar_once()
        {
            WindowTalk talk = Ducts();
            Ready(talk, Run);
            talk.Resize(600, 700);
            string[] all = Run();
            Assert.Equal(new[] { "widths", "frame" }, Kinds(all));
            Assert.Contains(@"""sidebar"":{""width"":0,", all[0]);
            talk.Resize(600, 700);
            Assert.Empty(Run());
        }

        [Fact]
        public void A_paste_for_an_unknown_page_and_an_unknown_press_log_only_the_dropped_names()
        {
            WindowTalk talk = Ducts();
            Ready(talk, Run);
            Say(talk, "paste", @",""page"":""secret""");
            Press(talk, 99);
            Assert.Equal(new[] { "The window dropped the page's \"paste\" message.", "The window dropped the page's \"press\" message." }, infos);
            Assert.Empty(Run());
        }

        [Fact]
        public void A_page_loaded_again_finds_the_place_the_history_and_what_was_typed()
        {
            WindowTalk talk = Ducts();
            Ready(talk, Run);
            string at = WindowFrame.PlaceOf(project.Key, "ducts");
            Say(talk, "typed", @",""page"":""" + at + @""",""table"":""ducts"",""row"":2,""column"":""Length"",""edit"":1,""text"":""3,1"",""back"":false");
            Assert.Contains(@"""state"":""refused""", Assert.Single(Run()));
            Say(talk, "open", @",""project"":""" + project.Key + @""",""page"":""fittings"",""tab"":""""");
            Run();

            string[] all = Ready(talk, Run);
            Assert.Equal(new[] { "theme", "widths", "frame", "table" }, Kinds(all));
            Assert.Contains(@"""page"":""fittings""", all[2]);
            Assert.Contains(@"""last"":1,", all[3]);
            Press(talk, Button(all[2], "Back"));
            string[] back = Run();
            Assert.Equal(new[] { "frame", "table", "table" }, Kinds(back));
            Assert.Contains(@"""3,1""", back[1]);
            Assert.Contains(@"""state"":""refused""", back[1]);
            Assert.Empty(infos);
        }

        [Fact]
        public void Settings_opens_and_a_choice_changes_the_look_alone()
        {
            WindowTalk talk = Ducts();
            string frame = Ready(talk, Run)[2];
            // With no account of the host's, the product's name holds the button.
            Assert.Contains(@"""account"":{""name"":""DuctX""", frame);
            Press(talk, Button(frame, "Settings"));
            string open = Assert.Single(Run());
            Assert.StartsWith(@"{""t"":""settings"",""v"":1,""open"":true", open);
            Assert.Contains("Version 1.2.3", open);

            Say(talk, "setting", @",""id"":""look"",""value"":""mint""");
            string[] all = Run();
            Assert.Equal(new[] { "theme", "settings" }, Kinds(all));
            Assert.Contains("Mint System", all[0]);
            Assert.Equal(WindowLook.Mint, choices.Look);
            Assert.Contains("Mint System", Ready(talk, Run)[0]);
            Assert.Empty(infos);
        }

        [Fact]
        public void Colours_that_changed_round_the_window_go_once()
        {
            WindowTalk talk = Ducts();
            Ready(talk, Run);
            int before = looks;
            talk.LookAgain();
            Assert.Equal(before + 1, looks);
            Assert.Empty(Run());
        }

        [Fact]
        public void The_buttons_of_the_sidebar_and_the_pane_are_for_now_and_keep_no_setting()
        {
            WindowTalk talk = Ducts();
            string frame = Ready(talk, Run)[2];
            Press(talk, Button(frame, "Collapse navigation"));
            Assert.Contains(@"""sidebar"":{""width"":0,", Run()[0]);
            Press(talk, Button(frame, "Side pane"));
            Assert.Contains(@"""pane"":{""width"":332,", Run()[0]);
            Assert.Null(choices);
        }

        [Fact]
        public void The_active_side_drawing_gains_half_the_sidebar_until_reopened_without_saving_a_width()
        {
            WindowTalk talk = Ducts(WindowSettings.Install.WithSidePaneAtStart(true));
            int toggle = Button(Ready(talk, Run)[2], "Collapse navigation");
            Say(talk, "press", @",""button"":" + toggle + @",""confirmed"":false,""paneActive"":true");
            var collapsed = Run();
            Assert.Contains(@"""pane"":{""width"":492,", collapsed[0]);
            Assert.Contains("drawing", Kinds(collapsed));
            Press(talk, toggle);
            Assert.Contains(@"""pane"":{""width"":332,", Run()[0]);
            Press(talk, toggle);
            Assert.Contains(@"""pane"":{""width"":332,", Run()[0]);
            Assert.Equal(0, kept);
        }

        [Fact]
        public void Another_tab_after_the_drawing_gains_no_width()
        {
            WindowTalk talk = Ducts(WindowSettings.Install.WithSidePaneAtStart(true));
            int toggle = Button(Ready(talk, Run)[2], "Collapse navigation");
            Say(talk, "open", @",""project"":""" + project.Key + @""",""page"":"""",""tab"":""issues""");
            Run();
            Say(talk, "press", @",""button"":" + toggle + @",""confirmed"":false,""paneActive"":true");
            Assert.Contains(@"""pane"":{""width"":332,", Run()[0]);
        }

        // The pane still says that it was the active side: only what it shows decides.
        [Theory]
        [InlineData(false, 332)]
        [InlineData(true, 492)]
        public void A_side_pane_gains_width_for_a_sheet_and_not_for_nothing(bool sheet, int width)
        {
            DrawingView view = sheet
                ? DrawingView.Of("v", "View", new Sheet(SheetSize.A4, new[] { Viewport.PaperSpace("paper",
                    new Scene(new Point2(0, 0), new[] { SheetFrame.Build(SheetSize.A4, SheetFrame.DefaultMarginMm) }, 1, "p"), SheetSize.A4) }, PrintPalette.Default))
                : DrawingView.None("v", "View", "No rows");
            project = DuctX.Sample(this);
            ends.Add(project);
            WindowTalk talk = Talk(WindowSettings.Install.WithSidePaneAtStart(true));
            talk.Add(new FrameProject(project, new Pages
            {
                Tabs = new[] { new SideTab("tab", "Tab") },
                Drawing = new DrawingBody(new[] { view }, "v")
            }, Array.Empty<string>()));
            int toggle = Button(Ready(talk, Run)[2], "Collapse navigation");
            Say(talk, "press", @",""button"":" + toggle + @",""confirmed"":false,""paneActive"":true");
            string widths = Run()[0];
            Assert.Contains(@"""sidebar"":{""width"":0,", widths);
            Assert.Contains($@"""pane"":{{""width"":{width},", widths);
        }

        [Fact]
        public void The_window_opens_as_its_settings_say()
        {
            WindowTalk talk = Ducts(WindowSettings.Install.WithSidebarAtStart(false).WithSidePaneAtStart(true));
            string[] all = Ready(talk, Run);
            Assert.Equal(new[] { "theme", "widths", "frame", "table", "table", "pane", "drawing", "marked" }, Kinds(all));
            Assert.Contains(@"""sidebar"":{""width"":0,", all[1]);
            Assert.Contains(@"""pane"":{""width"":332,", all[1]);
            Assert.Contains(@"""tab"":""drawing""", all[2]);

            // Also where the page is ready before there is a project, and only for the first one.
            WindowTalk early = Talk(WindowSettings.Install.WithSidePaneAtStart(true));
            Assert.Equal(new[] { "theme", "widths", "frame" }, Kinds(Ready(early, Run)));
            early.Add(new FrameProject(project, new DuctX().CreatePages(project, project.Open), Array.Empty<string>()));
            string[] opened = Run();
            Assert.Equal(new[] { "widths", "frame", "table", "table", "pane", "drawing", "marked" }, Kinds(opened));

            // The user closes the pane: another project does not open it again.
            Press(early, Button(opened[1], "Side pane"));
            Run();
            SampleProject next = DuctX.Sample(this);
            ends.Add(next);
            early.Add(new FrameProject(next, new DuctX().CreatePages(next, next.Open), Array.Empty<string>()));
            Assert.Equal(new[] { "frame" }, Kinds(Run()));
        }

        [Fact]
        public void The_host_shows_a_project_and_one_that_is_shown_stays_where_it_is()
        {
            WindowTalk talk = Ducts();
            SampleProject next = DuctX.Sample(this);
            ends.Add(next);
            talk.Add(new FrameProject(next, new DuctX().CreatePages(next, next.Open), Array.Empty<string>()));
            Ready(talk, Run);

            Assert.True(talk.Show(next.Key));
            string[] all = Run();
            Assert.Equal(new[] { "frame", "table", "table" }, Kinds(all).Where(kind => kind != "words"));
            Assert.Contains(@"""open"":{""project"":""" + next.Key, all[0]);
            Assert.True(talk.Show(next.Key));
            Assert.False(talk.Show("x"));
            Assert.Empty(Run());
        }

        [Fact]
        public void The_title_bar_is_told_before_the_frame_and_the_same_one_once()
        {
            WindowTalk talk = Ducts();
            Assert.DoesNotContain("caption", Kinds(Ready(talk, Run)));

            talk.Caption("close", true, true, false);
            Assert.Equal(new[] { @"{""t"":""caption"",""v"":1,""over"":""close"",""held"":true,""active"":true,""maximized"":false}" }, Run());
            talk.Caption("close", true, true, false);
            Assert.Empty(Run());
            // Gone, the page is told nothing, and the next one hears the last of it after its look.
            talk.Gone();
            talk.Caption("", false, false, true);
            Assert.Empty(Run());
            string[] kinds = Kinds(Ready(talk, Run));
            Assert.Equal(new[] { "theme", "widths", "caption" }, kinds.Take(3));
            Assert.Contains("frame", kinds.Skip(3));
        }

        [Fact]
        public void A_project_that_is_taken_out_leaves_nothing_behind()
        {
            WindowTalk talk = Ducts();
            Ready(talk, Run);
            string at = WindowFrame.PlaceOf(project.Key, "ducts");
            Assert.False(talk.Remove("x"));
            Assert.True(talk.Remove(project.Key));
            Say(talk, "typed", @",""page"":""" + at + @""",""table"":""ducts"",""row"":1,""column"":""Length"",""edit"":1,""text"":""1"",""back"":false");
            Assert.Equal(new[] { "The window dropped the page's \"typed\" message." }, infos);
            string[] all = Run();
            Assert.Equal(new[] { "frame", "words" }, Kinds(all));
            Assert.Contains(@"""open"":null", all[0]);
        }

        [Fact]
        public void Both_rooms_share_one_cursor_and_one_go()
        {
            using var sample = DuctX.Sample(this);
            using var pages = new DuctX().CreatePages(sample, sample.Open);
            using var talk = Talk(WindowSettings.Install.WithSidePaneAtStart(true));
            int changes = 0;
            var selection = pages.Content.Page("ducts").Selection;
            selection.Changed += (_, _) => changes++;
            talk.Add(new FrameProject(sample, pages, Array.Empty<string>()));
            var initial = Ready(talk, Run);
            Assert.Equal("D-01", selection.Current.Key);
            Assert.Equal(1, changes);
            Press(talk, Button(initial.Single(m => m.StartsWith("{\"t\":\"frame\"")), "Add fitting"));
            Assert.Single(Kinds(Run()), kind => kind == "go");
        }

        [Fact]
        public void A_page_scene_waits_for_width_and_for_the_end_of_a_drag()
        {
            using var sample = PumpX.Sample(this);
            using var pumps = new PumpX().CreatePages(sample, sample.Open);
            using var talk = Talk(WindowSettings.Install.WithSidePaneAtStart(true));
            var pages = new Pages
            {
                Tabs = new[] { new SideTab("tab", "Tab") },
                Drawing = new DrawingBody(new[] { DrawingView.None("v", "View", "No rows") }, "v"),
                Page = pumps.Body("layout")
            };
            talk.Add(new FrameProject(sample, pages, Array.Empty<string>()));
            var first = Ready(talk, Run);
            Assert.Contains(first, m => m.Contains("\"none\":\"No rows\""));
            Press(talk, Button(first[2], "Expand"));
            Run();
            var expanded = Ready(talk, Run);
            Assert.DoesNotContain(expanded, m => m.Contains("\"room\":\"page\""));
            Press(talk, Button(expanded[2], "Expand"));
            Assert.Contains(Run(), m => m.StartsWith("{\"t\":\"drawing\"") && m.Contains("\"room\":\"page\""));
            talk.Resize(1400, 700, true);
            Assert.DoesNotContain("drawing", Kinds(Run()));
            talk.Resize(1400, 700);
            Assert.Contains("\"room\":\"page\"", Assert.Single(Run()));
        }

        [Fact]
        public void A_page_that_is_left_is_not_drawn_again_for_the_widths_of_the_next()
        {
            using var sample = PumpX.Sample(this);
            using var pages = new PumpX().CreatePages(sample, sample.Open);
            using var talk = Talk(WindowSettings.Install.WithSidePaneAtStart(true));
            talk.Add(new FrameProject(sample, pages, Array.Empty<string>()));
            Ready(talk, Run);
            void Open(string page) => Say(talk, "open", $",\"project\":\"{sample.Key}\",\"page\":\"{page}\",\"tab\":\"\"");
            Open("sheet");
            Press(talk, Button(Run()[0], "Expand"));
            Run();
            // The sheet waits for the page's width, and another page gives the width back.
            Assert.DoesNotContain(Ready(talk, Run), m => m.Contains("\"room\":\"page\""));
            Open("list");
            var all = Run();
            Assert.Contains("table", Kinds(all));
            Assert.DoesNotContain(all, m => m.Contains("\"room\":\"page\""));
        }

        [Fact]
        public void A_pick_on_the_page_gives_the_keyboard_to_the_row_it_opens()
        {
            using var sample = PumpX.Sample(this);
            using var pages = new PumpX().CreatePages(sample, sample.Open);
            using var talk = Talk();
            talk.Add(new FrameProject(sample, pages, Array.Empty<string>()));
            Ready(talk, Run);
            Say(talk, "open", $",\"project\":\"{sample.Key}\",\"page\":\"sheet\",\"tab\":\"\"");
            Run();
            Say(talk, "picked", $",\"room\":\"page\",\"project\":\"{sample.Key}\",\"page\":\"sheet\",\"tab\":\"\",\"entity\":\"row:sizes/P-1\"");
            string go = Assert.Single(Run(), m => m.StartsWith("{\"t\":\"go\""));
            Assert.Contains("\"row\":1", go);
            Assert.Contains("\"stay\":false", go);
        }

        [Fact]
        public void A_cell_the_user_chooses_is_marked_in_the_side_drawing()
        {
            WindowTalk talk = Ducts(WindowSettings.Install.WithSidePaneAtStart(true));
            Ready(talk, Run);
            Say(talk, "select", $",\"page\":\"{WindowFrame.PlaceOf(project.Key, "ducts")}\",\"table\":\"ducts\",\"here\":true,\"went\":false,\"row\":2,\"column\":\"Length\"");
            Assert.Contains("row:ducts/D-02", Assert.Single(Run(), m => m.StartsWith("{\"t\":\"marked\"")));
        }

        [Fact]
        public void A_sheet_that_is_opened_again_goes_whole()
        {
            using var sample = PumpX.Sample(this);
            using var pages = new PumpX().CreatePages(sample, sample.Open);
            using var talk = Talk();
            talk.Add(new FrameProject(sample, pages, Array.Empty<string>()));
            Ready(talk, Run);
            foreach (string page in new[] { "sheet", "list", "sheet" })
            {
                Say(talk, "open", $",\"project\":\"{sample.Key}\",\"page\":\"{page}\",\"tab\":\"\"");
                var kinds = Kinds(Run());
                if (page == "sheet") Assert.Equal(new[] { "pane", "drawing" }, kinds.Where(k => k != "frame" && k != "words"));
            }
        }

        [Fact]
        public void Another_projects_sheet_takes_the_place_of_none()
        {
            // The two have the same type, view and caption: the page would keep the first one's zoom and place.
            using var first = PumpX.Sample(this);
            using var second = PumpX.Sample(this);
            using var pages = new PumpX().CreatePages(first, first.Open);
            using var others = new PumpX().CreatePages(second, second.Open);
            using var talk = Talk();
            talk.Add(new FrameProject(first, pages, Array.Empty<string>()));
            talk.Add(new FrameProject(second, others, Array.Empty<string>()));
            Ready(talk, Run);
            void Open(IProject one) => Say(talk, "open", $",\"project\":\"{one.Key}\",\"page\":\"sheet\",\"tab\":\"\"");
            Open(first);
            Run();
            Open(second);
            var all = Run();
            Assert.Equal(new[] { "frame", "pane", "pane", "drawing" }, Kinds(all));
            Assert.Contains("\"view\":\"\"", all[1]);
            Assert.Contains("\"view\":\"plan\"", all[2]);
        }

        [Fact]
        public void A_page_scene_has_the_pages_height_and_its_own_marks()
        {
            using var sample = DuctX.Sample(this);
            using var talk = Talk();
            var line = new Polyline(default, new[] { new Point2(0, 0), new Point2(1, 50) }, false, new StrokeStyle("drawing.structure", LineKind.Solid, 1, SizeUnit.Device));
            var tall = DrawingView.Of("v", "View", new Scene(default, new[] { new Layer("a", "drawing.structure", new[] { line }, 0) }, 1, "v"), PrintPalette.Default);
            talk.Add(new FrameProject(sample, new Pages { Page = new DrawingBody(new[] { tall }, "v", marked: new[] { new mbi.platform.EntityRef("row", "one") }) }, Array.Empty<string>()));
            var all = Ready(talk, Run);
            Assert.Equal("""{"t":"marked","v":1,"room":"page","entities":["row:one"]}""", all.Last());
            // The top row, the choices and the status line are taken off; the paper has 16 px round the line.
            int height = 700 - WindowSizes.TopRowHeight - 44 - WindowSizes.StatusLineHeight - 32;
            Assert.Contains(" " + Math.Round(height * 25.4 / 96, 3).ToString(CultureInfo.InvariantCulture) + @"\""", all[all.Length - 2]);
        }

        [Fact]
        public void A_sheet_choice_must_name_the_open_page_and_project()
        {
            using var sample = PumpX.Sample(this);
            using var pages = new PumpX().CreatePages(sample, sample.Open);
            using var talk = Talk();
            talk.Add(new FrameProject(sample, pages, Array.Empty<string>()));
            Ready(talk, Run);
            Say(talk, "open", $",\"project\":\"{sample.Key}\",\"page\":\"sheet\",\"tab\":\"\"");
            Run();
            void Choose(string key, string page) => Say(talk, "choose",
                $",\"project\":\"{key}\",\"page\":\"{page}\",\"tab\":\"\",\"what\":\"choice\",\"value\":\"P-2\"");
            Choose(sample.Key, "list");
            Choose("other", "sheet");
            Assert.Empty(Run());
            Assert.Equal(2, infos.Count);
            Choose(sample.Key, "sheet");
            var changed = Run();
            Assert.Equal(new[] { "pane", "drawing" }, Kinds(changed));
            Assert.Contains("row:sizes/P-2", changed[1]);
        }

        [Fact]
        public void Sheets_keep_their_own_ids_and_picks()
        {
            using var sample = DuctX.Sample(this);
            using var talk = Talk(WindowSettings.Install.WithSidePaneAtStart(true));
            var picks = new List<string>();
            DrawingBody Body(string room)
            {
                var entity = new mbi.platform.EntityRef("row", room);
                var line = new Polyline(entity, new[] { new Point2(0, 0), new Point2(1, 8) }, false,
                    new StrokeStyle("drawing.structure", LineKind.Solid, 1, SizeUnit.Paper));
                var scene = new Scene(default, new[] { new Layer("a", "drawing.structure", new[] { line }, 0) }, 1, "v");
                var sheet = new Sheet(SheetSize.A4, new[] { new Viewport("one", scene, PaperTransform.AtRatio(new Bounds(20, 20, 120, 120), 100, 1, default)) }, PrintPalette.Default);
                return new DrawingBody(new[] { DrawingView.Of("v", "Sheet", sheet) }, "v", picked: e => { picks.Add(room); return null; });
            }
            var pages = new Pages { Tabs = new[] { new SideTab("tab", "Tab") }, Drawing = Body("side"), Page = Body("page") };
            talk.Add(new FrameProject(sample, pages, Array.Empty<string>()));
            Assert.Throws<PageMessageException>(() => Say(talk, "picked", @",""entity"":""row:side"""));
            Ready(talk, Run);
            var all = Ready(talk, Run);
            var ids = new HashSet<string>();
            foreach (string room in new[] { "page", "side" })
            {
                var messages = all.Where(m => m.Contains("\"room\":\"" + room + "\"")).ToArray();
                Assert.Equal(new[] { "pane", "drawing" }, Kinds(messages));
                var names = messages[1].Replace("\\\"", "\"").Split(new[] { " id=\"" }, StringSplitOptions.None).Skip(1);
                Assert.NotEmpty(names);
                foreach (var name in names) Assert.True(ids.Add(name.Split('"')[0]));
                void Pick(string entity, string of, string page, string tab) =>
                    Say(talk, "picked", $",\"room\":\"{room}\",\"project\":\"{of}\",\"page\":\"{page}\",\"tab\":\"{tab}\",\"entity\":\"row:{entity}\"");
                bool own = room == "page";
                foreach (string key in new[] { "side", "page" }) Pick(key, sample.Key, own ? "one" : "", own ? "" : "tab");
                // A press on the drawing that was there before.
                Pick(room, "other", own ? "one" : "", own ? "" : "tab");
                Pick(room, sample.Key, own ? "other" : "", own ? "" : "other");
            }
            Assert.Equal(new[] { "page", "side" }, picks);
            pages.Tell();
            Assert.DoesNotContain("drawing", Kinds(Run()));
            talk.Resize(1300, 800);
            Assert.DoesNotContain("drawing", Kinds(Run()));
        }

        [Fact]
        public void One_drawing_in_two_tabs_or_projects_is_sent_for_each()
        {
            // The page names the tab a drawing came for when it is pressed.
            using var sample = DuctX.Sample(this);
            using var talk = Talk(WindowSettings.Install.WithSidePaneAtStart(true));
            var line = new Polyline(default, new[] { new Point2(0, 0), new Point2(1, 8) }, false, new StrokeStyle("drawing.structure", LineKind.Solid, 1, SizeUnit.Device));
            var body = new DrawingBody(new[] { DrawingView.Of("v", "View", new Scene(default, new[] { new Layer("a", "drawing.structure", new[] { line }, 0) }, 1, "v"), PrintPalette.Default) }, "v");
            talk.Add(new FrameProject(sample, new Pages { Tabs = new[] { new SideTab("tab", "Tab"), new SideTab("two", "Two") }, Drawing = body, Page = body }, Array.Empty<string>()));
            Ready(talk, Run);
            foreach (string tab in new[] { "two", "tab" })
            {
                Say(talk, "open", $",\"project\":\"{sample.Key}\",\"page\":\"\",\"tab\":\"{tab}\"");
                Assert.Equal(new[] { "frame", "pane", "drawing" }, Kinds(Run()));
            }
            using var other = DuctX.Sample(this);
            talk.Add(new FrameProject(other, new Pages { Tabs = new[] { new SideTab("tab", "Tab") }, Drawing = body, Page = body }, Array.Empty<string>()));
            Run();
            Assert.True(talk.Show(other.Key));
            Assert.Contains(Run(), m => m.StartsWith("{\"t\":\"drawing\"") && m.Contains("\"room\":\"side\""));
        }

        [Fact]
        public void Item_commands_reach_only_the_current_project_and_errors_return_to_the_page()
        {
            var talk = WithTabs(out var pages);
            var line = new ItemLine("k", "A1", "An item", "t", "3.00", "2", "6.00", "alias",
                new[] { "4" }, new[] { "test" });
            int received = 0;
            pages.Page = new ItemListBody("Bill", new[] { line }, new[] { line }, Array.Empty<ItemLine>(),
                new[] { "Field" }, "k", null, (command, key, field) => {
                    received++;
                    Assert.Equal("quantity", command);
                    Assert.Equal("k", key);
                    Assert.Equal("0", field("quantity"));
                    return "Invalid quantity";
                });
            var messages = Ready(talk, Run);
            Assert.Contains("itemList", Kinds(messages));
            Assert.Contains(messages, text => text.Contains("An item") && text.Contains("6.00"));
            void Change(string page) => talk.Receive(PageMessage.Read(WebMessages.Message("itemCommand")
                .Add("page", page).Add("command", "quantity").Add("key", "k").Add("quantity", "0").ToString()));
            Change("another");
            Assert.Equal(0, received);
            Change(WindowFrame.PlaceOf(project.Key, "one"));
            Assert.Equal(1, received);
            Assert.Contains(Run(), text => text.Contains("Invalid quantity"));
        }

        private sealed class Pages : IProductPages
        {
            public SideTab[] Tabs = Array.Empty<SideTab>();
            private readonly PageGroup[] groups = { new PageGroup("g", "G", PageGroupKind.Module, new[] { new PageElement("e", "E", new[] { new WindowPage("one", "One") }) }) };
            public WindowContent Content => new WindowContent(groups, Tabs);
            public bool Fails;
            public DrawingBody Drawing;
            public PageData Page;
            public void Tell() => ContentChanged?.Invoke();
            public event Action ContentChanged;
            public event Action StatusChanged { add { } remove { } }
            public event Action<PagePlace> Going { add { } remove { } }
            public event Action<string> BodyChanged;
            public void TellBody(string id) => BodyChanged?.Invoke(id);
            public PageData Body(string id) => id == "tab" ? (PageData)Drawing : Fails ? throw new InvalidOperationException("No body.") : Page ?? new StartBody("Now");
            public PagePlace PlaceOf(string tableId, RowSnapshot row) => null;
            void IProductPages.Opened(string pageId) { }
            void IProductPages.Typing(TypedRow row) { }
            public void Dispose() { }
        }

        // Empty words take the page's tables away, so none may come for a page that has one.
        [Fact]
        public void A_record_after_results_is_not_taken_away()
        {
            WindowTalk talk = Ducts();
            Ready(talk, Run);
            void Open(string page) => Say(talk, "open", @",""project"":""" + project.Key + @""",""page"":""" + page + @""",""tab"":""""");
            Open("losses");
            Run();
            Open("settings");
            Assert.Equal(new[] { "frame", "record", "table" }, Kinds(Run()));
            Open("start");
            Assert.Equal(new[] { "frame", "words" }, Kinds(Run()));
        }

        // The first page with no table takes the tables away. On the next one there is nothing left to take.
        [Fact]
        public void Of_two_pages_with_no_table_only_the_first_clears_the_page()
        {
            WindowTalk talk = Ducts();
            SampleProject next = DuctX.Sample(this);
            ends.Add(next);
            talk.Add(new FrameProject(next, new DuctX().CreatePages(next, next.Open), Array.Empty<string>()));
            Ready(talk, Run);
            string[] Start(string project)
            {
                Say(talk, "open", @",""project"":""" + project + @""",""page"":""start"",""tab"":""""");
                return Kinds(Run());
            }
            Assert.Equal(new[] { "frame", "words" }, Start(project.Key));
            Assert.Equal(new[] { "frame" }, Start(next.Key));
        }

        [Fact]
        public void A_page_with_no_table_does_not_keep_the_last_ones()
        {
            WindowTalk talk = Ducts();
            Ready(talk, Run);
            void Open(string page) => Say(talk, "open", @",""project"":""" + project.Key + @""",""page"":""" + page + @""",""tab"":""""");
            Open("losses");
            Assert.Equal(new[] { "frame", "table" }, Kinds(Run()));
            Open("start");
            string[] all = Run();
            Assert.Equal(new[] { "frame", "words" }, Kinds(all));
            Assert.Equal(WebMessages.WordsText(""), all[1]);
            // Once: there is nothing left to take away.
            Open("start");
            Assert.DoesNotContain("words", Kinds(Run()));
            Open("ducts");
            Assert.Equal(new[] { "frame", "table", "table" }, Kinds(Run()));
            Open("start");
            Assert.Equal(new[] { "frame", "words" }, Kinds(Run()));
            // A page that was loaded again has none.
            Open("ducts");
            Run();
            Open("start");
            Assert.Equal(new[] { "theme", "widths", "frame" }, Kinds(Ready(talk, Run)));
            Open("ducts");
            Run();
            talk.Remove(project.Key);
            Assert.Equal(new[] { "frame", "words" }, Kinds(Run()));
        }

        [Fact]
        public void Results_return_whole_after_a_visit_elsewhere_or_a_reload()
        {
            WindowTalk talk = Ducts(point: ",");
            Ready(talk, Run);
            string[] Open(string key, string page)
            {
                Say(talk, "open", $",\"project\":\"{key}\",\"page\":\"{page}\",\"tab\":\"\"");
                return Run();
            }
            var first = Open(project.Key, "losses");
            Assert.Contains("\"14,0\"", first.Last());
            Assert.Equal(new[] { "frame", "table", "table" }, Kinds(Open(project.Key, "ducts")));
            Assert.Equal(first.Last(), Open(project.Key, "losses").Last());
            var again = Ready(talk, Run);
            Assert.Equal(new[] { "theme", "widths", "frame", "table" }, Kinds(again));
            Assert.Equal(first.Last(), again.Last());
            var other = DuctX.Sample(this);
            ends.Add(other);
            var pages = new DuctX().CreatePages(other, other.Open);
            ends.Add(pages);
            talk.Add(new FrameProject(other, pages, Array.Empty<string>()));
            Assert.Equal(first.Last().Replace(project.Key, other.Key), Open(other.Key, "losses").Last());
        }

        [Fact]
        public void Results_take_only_selections_here_and_one_page_late()
        {
            WindowTalk talk = Ducts();
            Ready(talk, Run);
            void Open(string page) => Say(talk, "open", $",\"project\":\"{project.Key}\",\"page\":\"{page}\",\"tab\":\"\"");
            Open("losses");
            Run();
            string cell = $",\"page\":\"{WindowFrame.PlaceOf(project.Key, "losses")}\",\"table\":\"DuctX_Losses\",\"row\":1,\"column\":\"Mark\"";
            Say(talk, "select", cell);
            Assert.Empty(Run());
            Assert.Empty(infos);
            var before = project.Edits.Current;
            foreach (string edit in new[] { "typed", "paste", "delete" })
                Say(talk, edit, cell + ",\"edit\":1");
            Assert.Same(before, project.Edits.Current);
            Assert.Equal(3, infos.Count);
            Assert.All(infos, line => Assert.Contains("dropped", line));
            Open("ducts");
            Run();
            Say(talk, "select", cell);
            Assert.Equal(3, infos.Count);
            Open("settings");
            Run();
            Say(talk, "select", cell);
            Assert.Equal(4, infos.Count);
        }

        // A schedule that was not worked out yet, or not any more: one page is now a start, now results.
        [Fact]
        public void Results_that_give_way_on_their_own_page_go_once_and_come_back_whole()
        {
            project = DuctX.Sample(this);
            ends.Add(project);
            IProductPages pages = new DuctX().CreatePages(project, project.Open);
            ends.Add(pages);
            bool ready = true;
            WindowTalk talk = Talk();
            talk.Add(new FrameProject(project, new WithBody(pages, id => id == "losses" && !ready ? new StartBody("No results yet.") : pages.Body(id)), Array.Empty<string>()));
            Say(talk, "open", $",\"project\":\"{project.Key}\",\"page\":\"losses\",\"tab\":\"\"");
            string first = Ready(talk, Run).Last();
            void Change(double length)
            {
                var row = project.Edits.Current.Tables["ducts"].Rows[0];
                project.Edits.Submit(new EditBatch("Length").Set("ducts", new RowRef(row.Key, row.SheetRow), "Length", CellValue.FromNumber(length)));
            }
            double was = project.Edits.Current.Tables["ducts"].Rows[0]["Length"].Number;
            ready = false;
            Change(6000);
            Assert.Equal(new[] { "frame", "words" }, Kinds(Run()));
            Say(talk, "select", $",\"page\":\"{WindowFrame.PlaceOf(project.Key, "losses")}\",\"table\":\"DuctX_Losses\",\"row\":1,\"column\":\"Mark\"");
            Assert.Empty(infos);
            Change(5000);
            Assert.DoesNotContain("words", Kinds(Run()));
            ready = true;
            Change(was);
            Assert.Equal(first, Run().Last());
        }

        [Fact]
        public void Results_refresh_only_when_changed_and_undo_returns_to_the_duct()
        {
            WindowTalk talk = Ducts();
            Ready(talk, Run);
            string ducts = WindowFrame.PlaceOf(project.Key, "ducts");
            Say(talk, "typed", $",\"page\":\"{ducts}\",\"table\":\"ducts\",\"row\":1,\"column\":\"Length\",\"edit\":1,\"text\":\"4500\",\"back\":false");
            Run();
            Say(talk, "open", $",\"project\":\"{project.Key}\",\"page\":\"losses\",\"tab\":\"\"");
            Run();
            var reload = Ready(talk, Run);
            Assert.Equal(new[] { "theme", "widths", "frame", "answer", "table" }, Kinds(reload));
            Assert.Contains("\"edit\":1", reload[3]);
            void Change(int index, double length)
            {
                var row = project.Edits.Current.Tables["ducts"].Rows[index];
                project.Edits.Submit(new EditBatch("Length").Set("ducts", new RowRef(row.Key, row.SheetRow), "Length", CellValue.FromNumber(length)));
            }
            Change(0, 6000);
            Assert.Contains("\"20.0\"", Assert.Single(Run()));
            Change(1, 3200);
            Assert.Empty(Run());
            Say(talk, "undo", $",\"page\":\"{WindowFrame.PlaceOf(project.Key, "losses")}\",\"edit\":2");
            Assert.Contains(Run(), m => m.Contains("\"t\":\"go\"") && m.Contains(ducts));
            Assert.Equal(CellValue.FromNumber(3100), project.Edits.Current.Tables["ducts"].Rows[1]["Length"]);
        }

        [Fact]
        public void The_panes_own_choices_reach_it()
        {
            WindowTalk talk = Ducts(WindowSettings.Install.WithSidePaneAtStart(true));
            Ready(talk, Run);
            Say(talk, "choose", @",""project"":""" + project.Key + @""",""page"":"""",""tab"":""drawing"",""what"":""view"",""value"":""sheet""");
            string[] all = Run();
            Assert.Equal(new[] { "pane", "drawing", "marked" }, Kinds(all));
            Assert.Contains(@"""view"":""sheet""", all[0]);
            Assert.Empty(infos);
        }

        [Fact]
        public void A_window_that_changes_while_its_page_loads_again_is_drawn_once_after_the_frame()
        {
            WindowTalk talk = Ducts(WindowSettings.Install.WithSidePaneAtStart(true));
            Ready(talk, Run);
            Say(talk, "ready", @",""protocol"":1");
            talk.Resize(1000, 700);
            Assert.Equal(new[] { "theme", "widths", "widths", "frame", "table", "table", "pane", "drawing", "marked" }, Kinds(Run()));
        }

        [Fact]
        public void The_pane_goes_with_its_last_tab()
        {
            project = DuctX.Sample(this);
            ends.Add(project);
            var pages = new Pages { Tabs = new[] { new SideTab("tab", "Tab") } };
            WindowTalk talk = Talk(WindowSettings.Install.WithSidePaneAtStart(true));
            talk.Add(new FrameProject(project, pages, Array.Empty<string>()));
            Ready(talk, Run);
            pages.Tabs = new[] { new SideTab("tab", "Tab", inactive: InactiveReason.NotDecided) };
            pages.Tell();
            string[] all = Run();
            Assert.Contains(@"""pane"":{""width"":0,", all.Single(m => m.StartsWith(@"{""t"":""widths""", StringComparison.Ordinal)));
        }

        [Fact]
        public void A_fault_that_waits_to_be_told_ends_with_the_window()
        {
            project = DuctX.Sample(this);
            ends.Add(project);
            foreach (bool closed in new[] { false, true })
            {
                WindowTalk talk = Talk();
                talk.Add(new FrameProject(project, new Pages { Fails = true }, Array.Empty<string>()));
                later.Dequeue()();
                if (closed)
                {
                    talk.Dispose();
                    Run();
                }
                else Assert.Throws<InvalidOperationException>(() => Run());
            }
        }

        [Fact]
        public void After_its_end_it_says_and_does_nothing()
        {
            WindowTalk talk = Ducts();
            Ready(talk, Run);
            Say(talk, "ready", @",""protocol"":1");
            sent.Clear();
            talk.Dispose();
            // What was asked for before the end, and what comes after it.
            Assert.Empty(Run());
            RowSnapshot row = project.Edits.Current.Tables["ducts"].Rows.First();
            project.Edits.Submit(new EditBatch("Size").Set("ducts", new RowRef(row.Key, row.SheetRow), "Size", CellValue.Empty));
            talk.Resize(600, 700);
            int before = looks;
            talk.LookAgain();
            Assert.Equal(before, looks);
            Say(talk, "paste");
            Assert.False(talk.Remove(project.Key));
            Assert.Empty(Run());
            Assert.Empty(infos);
        }
    }
}
