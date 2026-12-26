using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;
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
    public sealed class FramePlacesTests : IValidationScheduler, IDisposable
    {
        private readonly WindowRegions regions = new(1100, true, KeptParts.Install, _ => { });
        private readonly SampleProject project;
        private readonly IProductPages ducts;
        private readonly List<XElement> sent = new();
        private WindowFrame frame;
        public FramePlacesTests()
        {
            project = DuctX.Sample(this);
            ducts = new DuctX().CreatePages(project, project.Open);
        }

        public IDisposable After(TimeSpan delay, Action action) => new Idle();
        private sealed class Idle : IDisposable { public void Dispose() { } }
        public Task<T> Background<T>(Func<Task<T>> work) => work();
        public void Dispose() { frame?.Dispose(); ducts.Dispose(); project.Dispose(); }

        private void Send(string json)
        {
            using var reader = JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(json), XmlDictionaryReaderQuotas.Max);
            sent.Add(XElement.Load(reader));
        }

        [Fact]
        public void Without_places_the_original_four_numbers_stay()
        {
            frame = new WindowFrame(Send, action => action(), regions);
            frame.Add(new FrameProject(project, ducts, Array.Empty<string>()));
            var root = Assert.Single(sent);
            Assert.Equal("ducts", (string)root.Element("open").Element("page"));
            Assert.Equal(new[] { 1, 2, 3, 4, 5, 6 }, root.Descendants("press").Select(p => (int)p));
            Assert.Empty(Assert.Single(root.Descendants("menu")).Elements());
            Assert.Empty(root.Element("top").Elements());
            Assert.Equal("null", (string)root.Element("account").Attribute("type"));
        }

        private XElement Start(FramePlaces places, Func<string> title = null)
        {
            frame = new WindowFrame(Send, action => action(), regions, places);
            frame.Add(new FrameProject(project, ducts, Array.Empty<string>(), title));
            return Assert.Single(sent);
        }

        private FrameAnswer Press(int number, bool confirmed = false) => frame.Receive(PageMessage.Read(
            WebMessages.Message("press").Add("button", number).Add("confirmed", confirmed).ToString()));

        private static FrameButton Job(string id, Action run = null, ConfirmRequest ask = null) =>
            new(new ButtonSlot(ButtonScope.PerProduct, id, null, new ButtonAction(run ?? (() => { }), confirm: ask)), id);

        [Fact]
        public void Top_buttons_keep_their_numbers_when_wrapped_again()
        {
            int runs = 0;
            var slot = new ButtonSlot(ButtonScope.Fixed, WindowButtons.NewId, "plus", new ButtonAction(() => runs++,
                shortcut: new ButtonShortcut(ConsoleKey.N, ConsoleModifiers.Control)));
            var open = Job("Open");
            var top = Start(new FramePlaces(top: () => new[] { new FrameButton(slot, "New"), open })).Element("top");
            Assert.Equal(new[] { "New", "Open" }, top.Descendants("label").Select(e => e.Value));
            Assert.Equal("Ctrl+N", top.Descendants("key").First().Value);
            Assert.Empty(top.Descendants("from"));
            Assert.Empty(top.Descendants("shortcut"));
            var numbers = top.Descendants("press").Select(e => (int)e).ToArray();
            Assert.Equal(2, numbers.Distinct().Count());
            frame.Changed();
            Assert.Single(sent);
            Assert.Equal(Done, Press(numbers[0]));
            Assert.Equal(1, runs);
        }

        [Fact]
        public void Replacing_slots_sends_a_frame_every_time()
        {
            Start(new FramePlaces(top: () => new[] { Job("New") }));
            frame.Changed();
            frame.Changed();
            Assert.Equal(3, sent.Select(s => (int)s.Element("top").Descendants("press").Single()).Distinct().Count());
        }

        [Fact]
        public void Each_save_runs_for_its_own_project()
        {
            using var other = DuctX.Sample(this);
            using var pages = new DuctX().CreatePages(other, other.Open);
            int a = 0, b = 0;
            var first = Job("save", () => a++);
            var second = Job("save", () => b++);
            Start(new FramePlaces(menu: key => new[] { new[] { key == project.Key ? first : second } }));
            frame.Add(new FrameProject(other, pages, Array.Empty<string>()));
            Assert.Equal(project.Key, (string)sent.Last().Element("open").Element("project"));
            var saves = sent.Last().Element("projects").Descendants("press").Select(e => (int)e).ToArray();
            Assert.Equal(2, saves.Distinct().Count());
            Assert.Equal(Done, Press(saves[1]));
            Assert.Equal((0, 1), (a, b));
            Assert.Equal(Done, Press(saves[0]));
            Assert.Equal((1, 1), (a, b));
        }

        [Fact]
        public void Confirmed_close_removes_the_project_and_its_numbers()
        {
            int runs = 0;
            var save = new FrameButton(new ButtonSlot(ButtonScope.PerProduct, "save", null,
                new ButtonAction(() => { }, shortcut: new ButtonShortcut(ConsoleKey.S, ConsoleModifiers.Control))), "Save", 760);
            Assert.Throws<ArgumentOutOfRangeException>(() => new FrameButton(save.Slot, "Save", -1));
            var close = Job("Close project", () => { runs++; frame.Remove(project.Key); }, new ConfirmRequest("Close?", null, "Close"));
            var root = Start(new FramePlaces(menu: key => new[] { new[] { save }, new[] { close } }));
            var groups = root.Descendants("menu").Single().Elements().Select(g => Assert.Single(g.Element("buttons").Elements())).ToArray();
            Assert.Equal(new[] { "Save", "Close project" }, groups.Select(g => (string)g.Element("label")));
            Assert.Equal("Ctrl+S", groups[0].Element("key").Value);
            Assert.Equal("null", (string)groups[1].Element("key").Attribute("type"));
            Assert.Equal(new[] { 760, 0 }, groups.Select(g => (int)g.Element("from")));
            int number = (int)groups[1].Element("press");
            Assert.Equal("Close?", (string)groups[1].Element("confirm").Element("title"));
            Assert.Equal(Dropped, Press(number));
            Assert.Equal(0, runs);
            Assert.Equal(Done, Press(number, true));
            Assert.Equal(1, runs);
            Assert.Empty(sent.Last().Element("projects").Elements());
            Assert.Equal(Dropped, Press((int)groups[0].Element("press")));
        }

        [Fact]
        public void Empty_groups_and_accounts_disappear()
        {
            var missing = new FrameButton(new ButtonSlot(ButtonScope.Fixed, "missing", null), "Missing");
            var hidden = Job("hidden");
            hidden.Slot.Hide();
            var absent = Job("absent");
            absent.Slot.LeaveOut();
            var menu = new[] { new[] { missing }, new[] { hidden, absent } };
            var root = Start(new FramePlaces(menu: key => menu, account: () => new FrameAccount("Sample", null, menu)));
            Assert.Empty(root.Element("projects").Descendants("menu").Single().Elements());
            Assert.Equal("null", (string)root.Element("account").Attribute("type"));
        }

        [Theory]
        [InlineData(" Sample user ", " Premium ", "S")]
        [InlineData("\u0634\u0631\u0643\u0629", null, "\u0634")]
        [InlineData("\U0001F600 smile", null, "\U0001F600")]
        [InlineData("e\u0301tienne", null, "E\u0301")]
        public void Account_uses_the_first_whole_letter(string name, string plan, string letter)
        {
            var settings = Job(WindowButtons.SettingsId);
            var account = Start(new FramePlaces(account: () => new FrameAccount(name, plan, new[] { new[] { settings } }))).Element("account");
            Assert.Empty(account.Descendants("from"));
            Assert.Equal(name.Trim(), (string)account.Element("name"));
            Assert.Equal(letter, (string)account.Element("letter"));
            if (plan == null) Assert.Equal("null", (string)account.Element("plan").Attribute("type"));
            else Assert.Equal("Premium", (string)account.Element("plan"));
            Assert.Equal(Done, Press((int)account.Descendants("press").Single()));
        }

        [Theory]
        [InlineData(" ", null)]
        [InlineData("Sample", "")]
        public void Blank_account_words_are_refused(string name, string plan) =>
            Assert.Throws<ArgumentException>(() => new FrameAccount(name, plan, Array.Empty<FrameButton[]>()));

        [Fact]
        public void Project_title_is_read_again()
        {
            string title = "Tower A (Zone 2)";
            XElement row(XElement root) => root.Element("projects").Elements().Single();
            Assert.Equal(title, (string)row(Start(null, () => title)).Element("title"));
            title = "Tower A (Zone 3)";
            frame.Changed();
            Assert.Equal(2, sent.Count);
            Assert.Equal(title, (string)row(sent.Last()).Element("title"));
        }
    }
}
