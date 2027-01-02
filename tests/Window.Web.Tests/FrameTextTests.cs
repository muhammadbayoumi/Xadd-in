using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading.Tasks;
using System.Xml;
using mbi.platform.editing;
using System.Xml.Linq;
using mbi.platform.validation;
using mbi.samples;
using mbi.window.core;
using mbi.window.pages;
using mbi.window.web;
using Xunit;

namespace Window.Web.Tests
{
    public sealed class FrameTextTests : IValidationScheduler, IProductPages
    {
        private readonly SampleProject project;
        private readonly IProductPages ducts;
        private readonly FrameText frame = new FrameText();
        public FrameTextTests()
        {
            project = DuctX.Sample(this);
            ducts = new DuctX().CreatePages(project, project.Open);
        }

        public IDisposable After(TimeSpan delay, Action action) => new Idle();
        private sealed class Idle : IDisposable { public void Dispose() { } }
        public Task<T> Background<T>(Func<Task<T>> work) => work();
        public void Dispose() { ducts.Dispose(); project.Dispose(); }
        public WindowContent Content { get; private set; }
        public event Action ContentChanged { add { } remove { } }
        public event Action StatusChanged { add { } remove { } }
        public event Action<PagePlace> Going { add { } remove { } }
        public event Action<string> BodyChanged { add { } remove { } }
        public PageData Body(string id) => throw new InvalidOperationException();
        public PagePlace PlaceOf(string tableId, RowSnapshot row) => null;
        void IProductPages.Opened(string pageId) { }
        void IProductPages.Typing(TypedRow row) { }

        private static XElement Read(string json)
        {
            using var reader = JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(json), XmlDictionaryReaderQuotas.Max);
            return XElement.Load(reader);
        }

        private static void Null(XElement field) => Assert.Equal("null", (string)field.Attribute("type"));
        private static PageAction Job(string id) => new PageAction(id, id, null, new ButtonAction(() => { }));
        private XElement Show(WindowPage page, StatusItem status = null, params string[] shapes)
        {
            Content = new WindowContent(new[] { new PageGroup("group", "Group", PageGroupKind.Module,
                new[] { new PageElement("element", "Element", new[] { page, new WindowPage("other", "Other") { Count = 0 } }) }) },
                new[] { new SideTab("later", "Later", inactive: InactiveReason.NotDecided) },
                status == null ? null : new[] { status });
            var open = new FrameProject(project, this, shapes);
            return Read(frame.Write(new[] { open }, open, page.Id, null, new StartBody("Body")));
        }

        [Theory]
        [InlineData(".")]
        [InlineData(" ")]
        public void Sidebar_uses_the_users_group(string group)
        {
            var before = System.Globalization.CultureInfo.CurrentCulture;
            try
            {
                var culture = new System.Globalization.CultureInfo("de-DE");
                culture.NumberFormat.NumberGroupSeparator = group;
                System.Globalization.CultureInfo.CurrentCulture = culture;
                var root = Show(new WindowPage("items", "Items") { Count = 1234 });
                Assert.Equal("1" + group + "234", root.Descendants("pages").Single().Elements().First().Element("count").Value);
            }
            finally { System.Globalization.CultureInfo.CurrentCulture = before; }
        }

        [Fact]
        public void Ducts_and_the_shared_sample()
        {
            var open = new FrameProject(project, ducts, new[] { "path M2 6h14", "circle 5 6 2" });
            string message = frame.Write(new[] { open }, open, "ducts", "drawing", null);
            var root = Read(message);
            Assert.Equal(new[] { project.Key, "ducts", "drawing" }, root.Element("open").Elements().Select(e => e.Value));
            var element = Assert.Single(root.Descendants("elements").Single().Elements());
            Assert.Equal("ductx", element.Element("group").Value);
            Assert.Equal("duct", element.Element("id").Value);
            var rows = element.Element("pages").Elements().ToList();
            Assert.Equal(5, rows.Count);
            Assert.Equal("2", rows.Single(r => r.Element("id").Value == "ducts").Element("count").Value);
            Assert.All(rows.Where(r => r.Element("id").Value != "ducts"), r => Null(r.Element("count")));
            var page = root.Element("page");
            var main = page.Element("main");
            Assert.Equal("Calculate", main.Element("label").Value);
            Assert.Equal("1", main.Element("press").Value);
            Assert.Equal("primary", main.Element("emphasis").Value);
            Assert.True((bool)main.Element("on"));
            var more = Assert.Single(page.Element("more").Elements());
            Assert.Equal("Add fitting", more.Element("label").Value);
            Assert.Equal("2", more.Element("press").Value);
            Null(page.Element("export"));
            Null(page.Element("start"));
            Assert.Equal(new[] { "Drawing", "Issues" }, root.Element("tabs").Descendants("title").Select(t => t.Value));
            var status = root.Element("status").Element("item");
            Assert.Equal("Calculate · inputs changed", status.Element("text").Value);
            Assert.Equal("neutral", status.Element("tone").Value);
            Null(status.Element("action"));
            Assert.Equal("3", root.Element("back")?.Element("press").Value);
            Assert.Equal("4", root.Element("forward").Element("press").Value);
            Assert.False((bool)root.Element("back").Element("on"));
            Assert.Equal("No page before this one", root.Element("back").Element("why").Value);
            Assert.All(page.Descendants("press"), press => Null(press.Parent.Element("key")));
            Assert.Equal("Alt+ArrowLeft", root.Element("back").Element("key").Value);
            Assert.Equal("Alt+ArrowRight", root.Element("forward").Element("key").Value);
            Assert.Equal("Ctrl+B", root.Element("sidebar").Element("key").Value);
            Assert.Equal("Ctrl+\\", root.Element("sidePane").Element("key").Value);
            Assert.Equal(5, (int)root.Element("sidebar").Element("press"));
            Assert.Equal(6, (int)root.Element("sidePane").Element("press"));
            string path = Path.Combine(AppContext.BaseDirectory, "../../../../Web.Tests/js/frame.data.js");
            string sample = "export const frame = " + message.Replace(project.Key, "project-1") + ";\n";
            FrameButton Job(string id, string label, string glyph = null, ButtonShortcut key = null, int from = 0) =>
                new(new ButtonSlot(ButtonScope.Fixed, id, glyph, new ButtonAction(() => { }, shortcut: key)), label, from);
            var top = new[] {
                Job(WindowButtons.NewId, "New", "plus", new ButtonShortcut(ConsoleKey.N, ConsoleModifiers.Control)),
                Job("open", "Open") };
            var save = Job("save", "Save", key: new ButtonShortcut(ConsoleKey.S, ConsoleModifiers.Control), from: 760);
            var menu = new[] { new[] { save }, new[] { Job("close", "Close project") } };
            var account = new FrameAccount("Sample user", "Premium", new[] {
                new[] { Job(WindowButtons.SettingsId, "Settings") }, new[] { Job("logout", "Log out") } });
            var places = new FramePlaces(() => top, key => menu, () => account);
            string full = frame.Write(new[] { open }, open, "ducts", "drawing", null, places);
            sample += "export const full = " + full.Replace(project.Key, "project-1") + ";\n";
            Assert.True(File.Exists(path) && File.ReadAllText(path).Replace("\r\n", "\n") == sample, sample);
        }

        [Fact]
        public void The_row_over_the_tables_stands_in_the_page()
        {
            var open = new FrameProject(project, ducts, Array.Empty<string>());
            XElement Choice(string page) => Read(frame.Write(new[] { open }, open, page, null, ducts.Body(page))).Element("page").Elements().Last();
            var choice = Choice("fittings");
            Assert.Equal("choice", choice.Name.LocalName);
            Assert.Equal("Duct", choice.Element("label").Value);
            Assert.Equal("D-01", choice.Element("chosen").Value);
            var items = choice.Element("items").Elements().ToArray();
            Assert.Equal(new[] { "D-01", "D-02" }, items.Select(i => i.Element("text").Value));
            Null(items[0].Element("error"));
            Assert.Equal("Duct D-02 has no size.", items[1].Element("error").Value);
            var last = choice.Element("line").Elements().Last();
            Assert.Equal(new[] { "", "2 fittings", "derived", "The rows of Fittings that name the duct." }, last.Elements().Select(e => e.Value));
            Null(Choice("ducts"));
        }

        [Fact]
        public void Only_the_open_project_supplies_buttons()
        {
            using var next = DuctX.Sample(this);
            using var pages = new DuctX().CreatePages(next, next.Open);
            var first = new FrameProject(project, ducts, Array.Empty<string>());
            var second = new FrameProject(next, pages, Array.Empty<string>());
            var root = Read(frame.Write(new[] { first, second }, second, "start", null, pages.Body("start")));
            Assert.Equal(new[] { project.Key, next.Key }, root.Element("projects").Elements().Select(p => p.Element("id").Value));
            Assert.Equal(2, root.Descendants("pages").Count(p => p.Descendants("id").Any(i => i.Value == "ducts")));
            var start = root.Element("page").Element("start");
            Assert.Equal("What are we sizing?", start.Element("title").Value);
            Assert.Equal("The numbers here mean nothing.", start.Element("notice").Value);
            var read = start.Element("actions").Element("item");
            Assert.Equal("read", read.Element("id").Value);
            Assert.False((bool)read.Element("on"));
            Assert.Equal("No model is open.", read.Element("why").Value);
            Assert.Single(root.Element("page").Descendants("press"));
        }

        [Fact]
        public void Nothing_open()
        {
            var root = Read(frame.Write(Array.Empty<FrameProject>(), null, null, null, null));
            Assert.NotNull(root.Element("sidebar"));
            foreach (string key in new[] { "open", "page", "sidePane" }) Null(root.Element(key));
            foreach (string key in new[] { "projects", "tabs", "status" }) Assert.Empty(root.Element(key).Elements());
            Assert.False((bool)root.Element("back").Element("on"));
            Assert.False((bool)root.Element("forward").Element("on"));
        }

        [Fact]
        public void Counts_and_shapes()
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            var root = Show(new WindowPage("one", "One") { Count = 1005 }, null,
                "rect 1 2 3 4", "rect 1 2 3 4 5", "line 1 2 3 4", "polyline 1 2 3 4");
            Assert.Equal("1.005", root.Descendants("count").First().Value);
            Null(root.Descendants("count").Last());
            var fields = root.Descendants("fields").ToArray();
            Assert.Null(fields[0].Element("rx"));
            Assert.Equal("5", fields[1].Element("rx").Value);
            Assert.Equal("4", fields[2].Element("y2").Value);
            Assert.Equal("1 2 3 4", fields[3].Element("points").Value);
        }

        [Theory]
        [InlineData("ellipse 1 2")]
        [InlineData("ellipse 1 2 3")]
        [InlineData("path   ")]
        [InlineData("line 1 2 3")]
        [InlineData("circle 1 2 3 4")]
        [InlineData("path")]
        [InlineData("")]
        [InlineData(null)]
        public void Bad_mark(string shape) => Assert.Throws<ArgumentException>(() => new FrameProject(project, this, new[] { shape }));

        [Fact]
        public void Live_slots_follow_objects_and_forget_absent_buttons()
        {
            bool ready = false;
            var run = new ButtonAction(() => { }, () => ready, () => "No row yet.", ButtonEmphasis.Primary, new ConfirmRequest("Go?", null, "Go"));
            var page = new WindowPage("one", "One", new[] { new PageAction("go", "Go", null, run) });
            var main = Show(page).Descendants("main").Single();
            Assert.Equal("No row yet.", main.Element("why").Value);
            Assert.Equal("Go?", main.Element("confirm").Element("title").Value);
            Null(main.Element("confirm").Element("text"));
            var slot = frame.Place(1);
            Assert.Same(run, slot.Action);
            ready = true;
            main = Show(page).Descendants("main").Single();
            Assert.True((bool)main.Element("on"));
            Assert.Equal("1", main.Element("press").Value);
            Assert.Same(slot, frame.Place(1));
            Show(new WindowPage("two", "Two"));
            Assert.Null(frame.Place(1));
            Assert.Equal("5", Show(page).Element("page").Descendants("press").Single().Value);
        }

        [Fact]
        public void Other_pages_only_supply_rows_and_a_replacement_cannot_reuse_a_press()
        {
            var unseen = new PageAction("go", "Go", null, new ButtonAction(() => { },
                () => throw new InvalidOperationException("An unopened page was queried.")));
            var other = new WindowPage("other", "Other", new[] { unseen });
            var open = new FrameProject(project, this, Array.Empty<string>());
            int Write(PageAction action)
            {
                var page = new WindowPage("one", "One", new[] { action }, emptyAction: action) { State = PageState.Empty };
                Content = new WindowContent(new[] { new PageGroup("group", "Group", PageGroupKind.Module,
                    new[] { new PageElement("element", "Element", new[] { page, other }) }) });
                var root = Read(frame.Write(new[] { open }, open, "one", null, null));
                var numbers = root.Element("page").Descendants("press").Select(p => (int)p).ToArray();
                Assert.Equal(2, numbers.Length);
                Assert.Equal(numbers[0], numbers[1]);
                return numbers[0];
            }

            int old = Write(Job("go"));
            int replacement = Write(Job("go"));
            Assert.True(replacement > old);
            Assert.Null(frame.Place(old));
        }

        [Fact]
        public void Each_word_stands_under_its_own_name()
        {
            var ask = new ButtonAction(() => { }, confirm: new ConfirmRequest("Go?", "It is far.", "Go there"));
            var choice = new PageChoice("pick", "Pick one", null, new[] { Job("a") });
            var page = new WindowPage("one", "One", new[] { new PageAction("go", "Go", null, ask) }, emptyText: "Nothing yet",
                emptyDetail: "Add the first.", emptyChoice: choice, section: "Input") { State = PageState.Empty };
            var root = Show(page, new StatusItem("places", "Places", opensPage: "other"));
            string Of(XElement at, string name) => at.Element(name).Value;
            var asked = root.Descendants("confirm").Single(c => (string)c.Attribute("type") == "object");
            Assert.Equal(new[] { "Go?", "It is far.", "Go there" }, new[] { Of(asked, "title"), Of(asked, "text"), Of(asked, "label") });
            var start = root.Element("page").Element("start");
            Assert.Equal(new[] { "Nothing yet", "Add the first." }, new[] { Of(start, "title"), Of(start, "text") });
            Assert.Equal(new[] { "pick", "Pick one", "secondary" }, new[] { "id", "label", "emphasis" }.Select(n => Of(start.Element("choice"), n)));
            Assert.Equal("Input", Of(root.Descendants("pages").Elements().First(), "section"));
            var status = root.Element("status").Elements().Single();
            Assert.Equal("other", Of(status, "opensPage"));
            Null(status.Element("opensTab"));
            status = Show(new WindowPage("two", "Two"), new StatusItem("places", "Places", opensTab: "later")).Element("status").Elements().Single();
            Assert.Equal("later", Of(status, "opensTab"));
            Null(status.Element("opensPage"));
            using var next = DuctX.Sample(this);
            using var pages = new DuctX().CreatePages(next, next.Open);
            var open = new FrameProject(next, pages, Array.Empty<string>());
            var body = (StartBody)pages.Body("start");
            var words = Read(frame.Write(new[] { open }, open, "start", null, new StartBody(body.Title, "Choose a model.", body.Actions, body.Notice)));
            Assert.Equal("Choose a model.", Of(words.Element("page").Element("start"), "text"));
        }

        [Fact]
        public async Task Reasons_and_distinct_banners()
        {
            var done = new TaskCompletionSource<bool>();
            var first = new PageAction("again", "Again", null, new ButtonAction(() => { }, () => false));
            var second = new PageAction("again", "Again", null, new ButtonAction((token, progress) => done.Task));
            var page = new WindowPage("one", "One");
            page.Show(new PageBanner("a", "A", actions: new[] { first }));
            page.Show(new PageBanner("b", "B", actions: new[] { second }));
            var buttons = Show(page).Descendants("banners").Single().Descendants("actions").Elements().ToArray();
            var off = buttons.Single(b => b.Element("why").Value == "Not available yet");
            Assert.Same(first.Action, frame.Place((int)off.Element("press")).Action);
            var slot = frame.Place((int)buttons.Single(b => b != off).Element("press"));
            Assert.Same(second.Action, slot.Action);
            Assert.True(slot.Press());
            try { Assert.Contains("Running", Show(page).Descendants("why").Select(w => w.Value)); }
            finally { done.SetResult(true); await slot.Running.Task; }
        }

        [Fact]
        public void A_banner_that_stays_has_no_number_that_closes_it()
        {
            var page = new WindowPage("one", "One");
            page.Show(new PageBanner("copy", "This is a copy.", stays: true));
            page.Show(new PageBanner("note", "Saved."));
            var root = Show(page);
            Assert.Null(Close(root, "copy"));
            Assert.NotNull(Close(root, "note"));
        }

        // The number that closes a banner, or null for one that stays.
        private static int? Close(XElement root, string id)
        {
            var banner = root.Element("page").Element("banners").Elements().Single(b => b.Element("id").Value == id);
            var close = banner.Elements().Last();
            Assert.Equal("close", close.Name.LocalName);
            return (string)close.Attribute("type") == "null" ? null : (int?)close;
        }

        [Fact]
        public void A_banner_closes_by_the_number_of_its_words()
        {
            XElement With(string text, BannerKind kind, params PageAction[] actions)
            {
                var page = new WindowPage("one", "One");
                page.Show(new PageBanner("stays", "Stop", BannerKind.StopsWork));
                page.Show(new PageBanner("warns", "Careful", BannerKind.Warning));
                page.Show(new PageBanner("note", text, kind, actions));
                return Show(page);
            }

            var root = With("Saved.", BannerKind.Info);
            int first = Close(root, "note").Value;
            Assert.Null(Close(root, "stays"));
            Assert.NotEqual(first, Close(root, "warns").Value);
            Assert.Equal(first, Close(With("Saved.", BannerKind.Info), "note"));
            int words = Close(With("Saved twice.", BannerKind.Info), "note").Value;
            int kind = Close(With("Saved twice.", BannerKind.Warning), "note").Value;
            Assert.Equal(3, new[] { first, words, kind }.Distinct().Count());
            // Gone for one frame, it is another banner.
            Show(new WindowPage("one", "One"));
            root = With("Saved twice.", BannerKind.Warning, Job("a"), Job("b"));
            int back = Close(root, "note").Value;
            Assert.NotEqual(kind, back);
            // As Tab goes: the banner's own buttons, then its close.
            var numbers = root.Descendants("actions").SelectMany(a => a.Descendants("press")).Select(p => (int)p).ToArray();
            Assert.Equal(new[] { back - 2, back - 1 }, numbers);
        }

        [Fact]
        public void The_same_banner_elsewhere_has_another_number()
        {
            using var next = DuctX.Sample(this);
            int Write(SampleProject source, string id)
            {
                var pages = new[] { new WindowPage("one", "One"), new WindowPage("two", "Two") };
                foreach (var page in pages) page.Show(new PageBanner("note", "Saved."));
                Content = new WindowContent(new[] { new PageGroup("group", "Group", PageGroupKind.Module, new[] { new PageElement("element", "Element", pages) }) });
                var open = new FrameProject(source, this, Array.Empty<string>());
                return Close(Read(frame.Write(new[] { open }, open, id, null, null)), "note").Value;
            }

            Assert.Equal(3, new[] { Write(project, "one"), Write(project, "two"), Write(next, "two") }.Distinct().Count());
        }

        [Fact]
        public void Empty_wins_and_unusable_controls_disappear()
        {
            var missing = new PageAction("later-job", "Later", null, null);
            var choice = new PageChoice("pick", "Pick", null, new[] { missing });
            var split = new PageAction("send", "Send", null, null, new[] { Job("copy") });
            var page = new WindowPage("one", "One", new[] { missing }, emptyText: "Empty", emptyChoice: choice,
                emptyAction: missing, export: split) { State = PageState.Empty };
            page.Show(new PageBanner("note", "Note", actions: new[] { missing }));
            var root = Show(page);
            Assert.Empty(root.Element("page").Descendants("press"));
            Assert.Empty(root.Element("tabs").Elements());
            Null(root.Element("page").Element("start").Element("choice"));
            Null(root.Descendants("export").Single());
            Assert.Equal("Empty", root.Descendants("start").Single().Element("title").Value);
            var live = new WindowPage("two", "Two", export: new PageAction("send", "Send", null, Job("job").Action,
                new[] { missing, Job("copy") }), emptyChoice: new PageChoice("pick", "Pick", null, new[] { missing, Job("add") })) { State = PageState.Empty };
            root = Show(live);
            Assert.Equal("copy", root.Descendants("others").Single().Descendants("id").Single().Value);
            Assert.Equal("add", root.Descendants("items").Single().Descendants("id").Single().Value);
        }

        [Theory]
        [InlineData(typeof(PageState), "content empty loading")]
        [InlineData(typeof(BannerKind), "info warning stop")]
        [InlineData(typeof(StatusTone), "neutral info warning error success")]
        [InlineData(typeof(ButtonEmphasis), "secondary primary destructive")]
        public void Every_value_has_a_word(Type type, string words)
        {
            var actual = new List<string>();
            foreach (object value in Enum.GetValues(type))
            {
                var page = new WindowPage("one", "One") { State = value is PageState s ? s : PageState.Content };
                page.Show(new PageBanner("note", "Note", value is BannerKind k ? k : BannerKind.Info));
                var item = new StatusItem("result", "Result", value is StatusTone t ? t : StatusTone.Neutral,
                    action: new ButtonAction(() => { }, emphasis: value is ButtonEmphasis e ? e : ButtonEmphasis.Secondary));
                var root = Show(page, item);
                var status = root.Element("status");
                Assert.Same(item.Place, frame.Place((int)status.Descendants("press").Single()));
                Assert.Equal("Result", status.Descendants("label").Single().Value);
                Assert.Single(root.Descendants("kind"));
                if (page.State == PageState.Loading) Null(root.Descendants("start").Single());
                string key = value is PageState ? "state" : value is BannerKind ? "kind" : value is StatusTone ? "tone" : "emphasis";
                actual.Add((value is ButtonEmphasis ? status : root).Descendants(key).Single().Value);
            }
            Assert.Equal(words, string.Join(" ", actual));
        }
    }
}
