using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using mbi.window.core;
using mbi.window.web;
using Xunit;
using static mbi.window.web.FrameAnswer;

namespace Window.Web.Tests
{
    public class SettingsViewTests
    {
        private static readonly string[] Ids =
            { "look", "theme", "page-bar", "bar-colour", "spiral-colour", "ring-colour", "zone", "pane-side", "sidebar-at-start", "pane-at-start", "reset", "version" };

        private readonly List<string> sent = new();
        private readonly List<Func<WindowSettings, WindowSettings>> kept = new();
        private readonly List<Func<KeptParts, KeptParts>> parts = new();
        private readonly WindowRegions regions;
        private Func<WindowSettings, string> theme = s => $"{s.Look} {s.Theme}";
        private Exception locked;
        private SettingsView view;

        public SettingsViewTests()
        {
            regions = Regions(KeptParts.Install);
            Start(regions, WindowSettings.Install);
        }

        private WindowRegions Regions(KeptParts from)
        {
            var made = new WindowRegions(1100, true, from, change => Keep(parts, change));
            made.Changed += () => sent.Add(made.Message());
            return made;
        }

        private void Keep<T>(List<T> list, T change)
        {
            sent.Add("kept");
            if (locked != null) throw locked;
            list.Add(change);
        }

        private void Start(WindowRegions at, WindowSettings from)
        {
            view = new SettingsView(sent.Add, from, at, s => theme(s), change => Keep(kept, change), "Sample product", "1.2.3");
            view.Ready();
            sent.Clear();
        }

        private static PageMessage Setting(string id, string value)
        {
            var message = WebMessages.Message("setting").Add("id", id);
            return PageMessage.Read((value == null ? message : message.Add("value", value)).ToString());
        }

        private void Choose(string id, string value = "") => Assert.Equal(Done, view.Receive(Setting(id, value)));

        private static XElement Read(string json)
        {
            using var reader = JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(json), XmlDictionaryReaderQuotas.Max);
            return XElement.Load(reader);
        }

        private static string Of(XElement at, string name) => at.Element(name).Value;
        private static List<XElement> Rows(string json) => Read(json).Descendants("rows").SelectMany(r => r.Elements()).ToList();

        // The card as the page would show it now, which also proves that the message is one.
        private static string Value(string json, string id)
        {
            Assert.StartsWith("""{"t":"settings","v":1,"open":""", json);
            return Of(Rows(json).Single(r => Of(r, "id") == id), "value");
        }

        // What was sent, by name: a theme message is no JSON here.
        private string[] Sent() => sent.Select(s => s[0] == '{' ? Of(Read(s), "t") : s).ToArray();

        private ButtonSlot Button() => view.Account(null).Menu.Single().Single().Slot;

        private string Opened()
        {
            sent.Clear();
            Assert.True(Button().Press());
            return Assert.Single(sent);
        }

        [Fact]
        public void The_button_opens_the_card_with_every_row()
        {
            var root = Read(Opened());
            Assert.Equal("true", Of(root, "open"));
            var sections = root.Element("sections").Elements().ToList();
            Assert.Equal(new[] { "Appearance palette", "Window app-window", "About info" },
                sections.Select(s => Of(s, "title") + " " + Of(s, "glyph")));
            Assert.Equal("A Windows contrast theme is on, so its colours are used.", Of(sections[0], "note"));
            Assert.All(sections.Skip(1), s => Assert.Equal("null", (string)s.Element("note").Attribute("type")));
            Assert.Equal(new[] { 7, 4, 1 }, sections.Select(s => s.Element("rows").Elements().Count()));

            var rows = Rows(sent[0]);
            Assert.Equal(Ids, rows.Select(r => Of(r, "id")));
            Assert.Equal(new[] {
                "Look | The colours of the window. | list | clay | clay Clay, mint Mint, mbi mbi",
                "Theme | The same as Office, until you choose. | list | system | system Same as Office, light Light, dark Dark",
                "Bar beside the open page | Marks the open page in the sidebar. | switch | false | ",
                "Main bars in the drawing | On the screen. The PDF and CAD files keep theirs. | list | standard | standard Standard, ochre Ochre, teal Teal, magenta Magenta",
                "Spiral in the drawing |  | list | standard | standard Standard, ochre Ochre, teal Teal, magenta Magenta",
                "Rings in the drawing |  | list | standard | standard Standard, ochre Ochre, teal Teal, magenta Magenta",
                "Selected zone in the drawing |  | list | bars | bars Theme colour, band Light band",
                "Side pane | The side of the page it stands on. | list | right | left Left, right Right, top Top, bottom Bottom",
                "Sidebar at start | Shows the sidebar when the window opens. | switch | true | ",
                "Side pane at start | Opens the side pane when the window opens. | switch | false | ",
                "Reset | Puts the window's settings back as they were at install. | button |  |  Reset window settings",
                "Sample product |  | words | Version 1.2.3 | "
            }, rows.Select(r => string.Join(" | ", new[] { "title", "help", "kind", "value" }.Select(n => Of(r, n))
                .Concat(new[] { string.Join(", ", r.Element("choices").Elements().Select(c => Of(c, "value") + " " + Of(c, "text"))) }))));
            Assert.Equal(new[] { "monitor", "sun", "moon" }, rows[1].Element("choices").Elements().Select(c => Of(c, "glyph")));
            Assert.Equal("null", (string)rows.Last().Element("help").Attribute("type"));
            Assert.Equal(new[] { "bar", "spiral", "ring" }.Select(part => "--standard-" + part + " --choice-ochre --choice-teal --choice-magenta"),
                rows.Where(r => Of(r, "id").EndsWith("-colour")).Select(r => string.Join(" ", r.Element("choices").Elements().Select(c => Of(c, "colour")))));
            Assert.DoesNotContain(rows.Where(r => !Of(r, "id").EndsWith("-colour")), r => r.Descendants("colour").Any());
            Assert.Empty(kept);
        }

        [Fact]
        public void The_page_mark_follows_changes_and_returns_after_the_look()
        {
            const string on = """{"t":"pageBar","v":1,"shown":true}""";
            const string off = """{"t":"pageBar","v":1,"shown":false}""";
            Choose("page-bar", "true");
            Assert.Equal(on, sent[0]);
            Assert.Equal("true", Value(sent[1], "page-bar"));
            Start(regions, Assert.Single(kept)(WindowSettings.Install));
            view.Ready();
            Assert.Equal(new[] { "Clay System", on }, sent);
            sent.Clear();
            Choose("page-bar", "true");
            Choose("theme", "dark");
            Assert.DoesNotContain("pageBar", Sent());
            sent.Clear();
            Choose("page-bar", "false");
            Assert.Equal(off, sent[0]);
            Choose("page-bar", "true");
            sent.Clear();
            Choose("reset");
            Assert.Equal(off, Assert.Single(sent.Where(s => s.Contains("pageBar"))));
            Assert.Equal("false", Value(Opened(), "page-bar"));
        }

        [Fact]
        public void The_shared_sample()
        {
            string path = Path.Combine(AppContext.BaseDirectory, "../../../../Web.Tests/js/settings.data.js");
            string sample = "export const settings = " + Opened() + ";\n";
            Assert.True(File.Exists(path) && File.ReadAllText(path).Replace("\r\n", "\n") == sample, sample);
        }

        [Theory]
        [InlineData("mint", WindowLook.Mint)]
        [InlineData("mbi", WindowLook.Mbi)]
        public void A_look_is_seen_before_it_is_kept_and_only_it_is_kept(string value, WindowLook look)
        {
            Choose("look", value);
            Assert.Equal(new[] { look + " System", "settings", "kept" }, Sent());
            Assert.Equal("false", Of(Read(sent[1]), "open"));
            Assert.Equal(value, Value(sent[1], "look"));
            Assert.Equal(Other.WithLook(look), Assert.Single(kept)(Other));
        }

        // Values that are all unlike those at install, as another Excel may have written them.
        private static readonly WindowSettings Other = new(WindowLook.Mint, WindowThemeChoice.Dark, BannerTime.CloseByItself,
            false, true, SidebarCollapse.Icons, true, new DrawingColours(DrawingColour.Ochre, DrawingColour.Teal, DrawingColour.Magenta));

        [Theory]
        [InlineData("look", "clay")]
        [InlineData("theme", "system")]
        [InlineData("theme", "light")]
        [InlineData("theme", "dark")]
        [InlineData("sidebar-at-start", "true")]
        [InlineData("sidebar-at-start", "false")]
        [InlineData("pane-at-start", "true")]
        [InlineData("pane-at-start", "false")]
        public void Each_choice_changes_its_own_value(string id, string value)
        {
            var expected = (id, value) switch
            {
                ("look", _) => Other.WithLook(WindowLook.Clay),
                ("theme", "system") => Other.WithTheme(WindowThemeChoice.System),
                ("theme", "light") => Other.WithTheme(WindowThemeChoice.Light),
                ("theme", _) => Other,
                ("sidebar-at-start", _) => Other.WithSidebarAtStart(value == "true"),
                _ => Other.WithSidePaneAtStart(value == "true")
            };
            Choose(id, value);
            Assert.Equal(value, Value(sent[sent.Count - 2], id));
            Assert.Equal(expected, Assert.Single(kept)(Other));
            Assert.Empty(parts);
        }

        [Theory]
        [InlineData("bar-colour")]
        [InlineData("spiral-colour")]
        [InlineData("ring-colour")]
        public void A_part_s_colour_is_sent_with_the_look_and_kept_alone(string id)
        {
            theme = s => $"{s.Drawing.Bars} {s.Drawing.Spiral} {s.Drawing.Rings}";
            view.LookAgain();
            foreach (var (value, colour) in new[] { ("magenta", DrawingColour.Magenta), ("teal", DrawingColour.Teal), ("ochre", DrawingColour.Ochre), ("standard", DrawingColour.Standard) })
            {
                sent.Clear();
                kept.Clear();
                Choose(id, value);
                DrawingColours Changed(DrawingColours of) => id == "bar-colour" ? of.WithBars(colour) : id == "spiral-colour" ? of.WithSpiral(colour) : of.WithRings(colour);
                var now = Changed(DrawingColours.Standard);
                Assert.Equal(new[] { $"{now.Bars} {now.Spiral} {now.Rings}", "settings", "kept" }, Sent());
                Assert.Equal(value, Value(sent[1], id));
                Assert.Equal(Other.WithDrawing(Changed(Other.Drawing)), Assert.Single(kept)(Other));
            }
        }

        [Theory]
        [InlineData("band", false)]
        [InlineData("bars", true)]
        public void A_saved_zone_choice_survives_another_change_and_reopening(string choice, bool bars)
        {
            Choose("zone", choice);
            var saved = Assert.Single(kept)(Other.WithColouredBars(!bars));
            Assert.Equal(Other.WithColouredBars(bars), saved);
            Start(regions, saved.WithLook(WindowLook.Clay));
            Assert.Equal(choice, Value(Opened(), "zone"));
        }

        [Fact]
        public void The_card_shows_the_settings_the_window_starts_with()
        {
            Start(Regions(new KeptParts(null, null, true)), Other);
            string card = Opened();
            Assert.Equal(new[] { "mint", "dark", "false", "ochre", "teal", "magenta", "bars", "left", "false", "true", "", "Version 1.2.3" }, Ids.Select(id => Value(card, id)));
        }

        [Fact]
        public void A_choice_that_cannot_be_kept_holds_in_the_window()
        {
            locked = new IOException();
            Assert.Same(locked, Assert.Throws<IOException>(() => view.Receive(Setting("look", "mint"))));
            Assert.Equal(new[] { "Mint System", "settings", "kept" }, Sent());
            Assert.Equal("mint", Value(sent[1], "look"));
            Assert.Equal("mint", Value(Opened(), "look"));
        }

        [Fact]
        public void The_same_colours_are_not_sent_again()
        {
            theme = s => "contrast";
            view.LookAgain();
            sent.Clear();
            Choose("theme", "light");
            Assert.Equal(new[] { "settings", "kept" }, Sent());
            Assert.Single(kept);
        }

        [Fact]
        public void A_start_row_changes_nothing_in_the_open_window()
        {
            Choose("sidebar-at-start", "false");
            Choose("pane-at-start", "true");
            Assert.Equal(new[] { "settings", "kept", "settings", "kept" }, Sent());
            Assert.True(regions.SidebarOpen);
            Assert.False(regions.SidePaneOpen);
        }

        [Fact]
        public void The_same_value_is_answered_too()
        {
            Choose("look", "clay");
            Choose("pane-side", "right");
            Assert.Equal(new[] { "settings", "kept", "settings" }, Sent());
        }

        [Fact]
        public void The_side_is_the_regions_own()
        {
            Choose("pane-side", "left");
            Assert.Equal(new[] { "kept", "widths", "settings" }, Sent());
            Assert.Equal("left", Value(sent[2], "pane-side"));
            Assert.Equal(new KeptParts(270, 410, true), Assert.Single(parts)(new KeptParts(270, 410, false)));
            Assert.Empty(kept);
            regions.Change(share => share.PlacePane(false));
            Assert.Equal("right", Value(Opened(), "pane-side"));
            regions.Change(share => share.PlacePane(true));
            Assert.Equal("left", Value(Opened(), "pane-side"));
            Choose("pane-side", "top");
            Assert.Equal(PaneDock.Top, regions.Dock);
            regions.Change(share => share.PlacePane(PaneDock.Bottom));
            Assert.Equal("bottom", Value(Opened(), "pane-side"));
        }

        [Fact]
        public void Reset_puts_the_settings_the_side_and_the_widths_back()
        {
            var moved = Regions(new KeptParts(280, null, true));
            Start(moved, Other);
            Choose("reset");
            Assert.Equal(new[] { "Clay System", "kept", "widths", "settings", "kept" }, Sent());
            Assert.Equal(Regions(KeptParts.Install).Message(), sent[2]);
            Assert.Equal(new[] { "clay", "system", "false", "standard", "standard", "standard", "bars", "right", "true", "false" }, Ids.Take(10).Select(id => Value(sent[3], id)));
            Assert.Equal(WindowSettings.Install, Assert.Single(kept)(Other));
            Assert.Equal(KeptParts.Install, Assert.Single(parts)(new KeptParts(270, 410, true)));
        }

        // Another Excel may have written other values since, so both are still kept.
        [Fact]
        public void Reset_with_nothing_changed_sends_only_the_card()
        {
            Choose("reset");
            Assert.Equal(new[] { "kept", "settings", "kept" }, Sent());
            Assert.Equal(WindowSettings.Install, Assert.Single(kept)(Other));
            Assert.Equal(KeptParts.Install, Assert.Single(parts)(new KeptParts(270, 410, true)));
        }

        [Theory]
        [InlineData("look", "blue", "no choice \"blue\" for \"look\".")]
        [InlineData("look", "Mint", "no choice \"Mint\" for \"look\".")]
        [InlineData("ring-colour", "Teal", "no choice \"Teal\" for \"ring-colour\".")]
        [InlineData("theme", "1", "no choice \"1\" for \"theme\".")]
        [InlineData("pane-side", "true", "no choice \"true\" for \"pane-side\".")]
        [InlineData("sidebar-at-start", "", "no choice \"\" for \"sidebar-at-start\".")]
        [InlineData("reset", "all", "no choice \"all\" for \"reset\".")]
        [InlineData("x", "", "no setting named \"x\".")]
        [InlineData("version", "", "no setting named \"version\".")]
        [InlineData("look", null, "no text in \"value\".")]
        public void Refused_choices_leave_everything_alone(string id, string value, string reason)
        {
            var error = Assert.Throws<PageMessageException>(() => view.Receive(Setting(id, value)));
            Assert.Equal("The page's message \"setting\" has " + reason, error.Message);
            Assert.Empty(sent);
            Assert.Equal(new[] { "clay", "system", "false", "standard", "standard", "standard", "bars", "right", "true", "false" }, Ids.Take(10).Select(row => Value(Opened(), row)));
        }

        [Fact]
        public void Another_message_is_not_the_settings_own()
        {
            Assert.Equal(NotMine, view.Receive(PageMessage.Read("""{"t":"press","v":1,"button":1,"confirmed":false}""")));
            Assert.Empty(sent);
        }

        [Fact]
        public void Colours_go_on_every_ready_and_otherwise_only_when_they_change()
        {
            view.LookAgain();
            Assert.Empty(sent);
            theme = s => "dark now";
            view.LookAgain();
            view.LookAgain();
            Assert.Equal(new[] { "dark now" }, sent);
            view.Ready();
            view.Ready();
            Assert.Equal(new[] { "dark now", "dark now", "dark now" }, sent);
        }

        private static FrameButton Job(string id) =>
            new(new ButtonSlot(ButtonScope.Fixed, id, null, new ButtonAction(() => { })), id);

        private string[] Menu(params FrameButton[][] host) => view.Account(new FrameAccount("Sample user", "Premium", host))
            .Menu.Select(group => string.Join(" ", group.Select(b => b.Label))).ToArray();

        [Fact]
        public void Settings_is_the_first_row_of_the_account()
        {
            Assert.Equal(new[] { "Settings", "logout" }, Menu(Array.Empty<FrameButton>(), new[] { Job("logout") }));
            Assert.Equal(new[] { "Settings help", "logout" }, Menu(new[] { Job("help") }, new[] { Job("logout") }));
            Assert.Equal(new[] { "Settings" }, Menu());
            var account = view.Account(new FrameAccount("Sample user", "Premium", Array.Empty<FrameButton[]>()));
            Assert.Equal(new[] { "Sample user", "Premium" }, new[] { account.Name, account.Plan });
            var none = view.Account(null);
            Assert.Equal("Sample product", none.Name);
            Assert.Null(none.Plan);
            Assert.Equal("Settings", Assert.Single(Assert.Single(none.Menu)).Label);
        }

        [Fact]
        public void The_button_is_one_slot_at_every_call()
        {
            var slot = Button();
            Assert.Same(slot, Button());
            Assert.Same(slot, view.Account(new FrameAccount("Sample user", null, new[] { new[] { Job("help") } })).Menu.First().First().Slot);
            Assert.Equal(ButtonScope.Fixed, slot.Scope);
            Assert.Equal(new[] { WindowButtons.SettingsId, "settings" }, new[] { slot.Id, slot.Glyph });
            Assert.Equal(new ButtonShortcut(ConsoleKey.OemComma, ConsoleModifiers.Control), slot.Shortcut);
        }

        [Fact]
        public void Missing_arguments_are_refused()
        {
            var from = WindowSettings.Install;
            Action<string> send = sent.Add;
            Action<Func<WindowSettings, WindowSettings>> keep = kept.Add;
            foreach (Func<SettingsView> make in new Func<SettingsView>[] {
                () => new SettingsView(null, from, regions, theme, keep, "P", "1"),
                () => new SettingsView(send, null, regions, theme, keep, "P", "1"),
                () => new SettingsView(send, from, null, theme, keep, "P", "1"),
                () => new SettingsView(send, from, regions, null, keep, "P", "1"),
                () => new SettingsView(send, from, regions, theme, null, "P", "1"),
                () => new SettingsView(send, from, regions, theme, keep, null, "1"),
                () => new SettingsView(send, from, regions, theme, keep, "P", null) })
                Assert.Throws<ArgumentNullException>(make);
            Assert.Throws<ArgumentNullException>(() => view.Receive(null));
        }
    }
}
