using System;
using System.Collections.Generic;
using System.Linq;
using mbi.window.core;

namespace mbi.window.web
{
    internal sealed class SettingsView
    {
        private static readonly (WindowLook Is, string Value, string Text)[] Looks =
            { (WindowLook.Clay, "clay", "Clay"), (WindowLook.Mint, "mint", "Mint"), (WindowLook.Mbi, "mbi", "mbi") };
        private static readonly (WindowThemeChoice Is, string Value, string Text)[] Themes =
        {
            (WindowThemeChoice.System, "system", "Same as Office"),
            (WindowThemeChoice.Light, "light", "Light"),
            (WindowThemeChoice.Dark, "dark", "Dark")
        };
        private static readonly (PaneDock Is, string Value, string Text)[] Sides =
        {
            (PaneDock.Left, "left", "Left"), (PaneDock.Right, "right", "Right"),
            (PaneDock.Top, "top", "Top"), (PaneDock.Bottom, "bottom", "Bottom")
        };
        private static readonly (bool Is, string Value, string Text)[] Switch = { (true, "true", ""), (false, "false", "") };
        private static readonly (bool Is, string Value, string Text)[] Press = { (true, "", "Reset window settings") };

        private static readonly (bool Is, string Value, string Text)[] Zones =
            { (true, "bars", "Theme colour"), (false, "band", "Light band") };

        private static readonly (DrawingColour Is, string Value, string Text)[] Colours =
        {
            (DrawingColour.Standard, "standard", "Standard"),
            (DrawingColour.Ochre, "ochre", "Ochre"),
            (DrawingColour.Teal, "teal", "Teal"),
            (DrawingColour.Magenta, "magenta", "Magenta")
        };

        internal bool ColouredBars => settings.ColouredBars;
        internal event Action RangeChanged;

        private readonly Action<string> send;
        private readonly WindowRegions regions;
        private readonly Func<WindowSettings, string> theme;
        private readonly Action<Func<WindowSettings, WindowSettings>> keep;
        private readonly string product, version;
        private readonly FrameButton button;
        private WindowSettings settings;
        private string last;

        // The window is drawn from the copy here, so a choice holds while it is open, also when it could not be kept.
        internal SettingsView(Action<string> send, WindowSettings settings, WindowRegions regions,
            Func<WindowSettings, string> theme, Action<Func<WindowSettings, WindowSettings>> keep, string product, string version)
        {
            this.send = send ?? throw new ArgumentNullException(nameof(send));
            this.settings = settings ?? throw new ArgumentNullException(nameof(settings));
            this.regions = regions ?? throw new ArgumentNullException(nameof(regions));
            this.theme = theme ?? throw new ArgumentNullException(nameof(theme));
            this.keep = keep ?? throw new ArgumentNullException(nameof(keep));
            this.product = product ?? throw new ArgumentNullException(nameof(product));
            this.version = version ?? throw new ArgumentNullException(nameof(version));
            button = new FrameButton(new ButtonSlot(ButtonScope.Fixed, WindowButtons.SettingsId, "settings",
                new ButtonAction(() => Show(true), shortcut: new ButtonShortcut(ConsoleKey.OemComma, ConsoleModifiers.Control))),
                "Settings");
        }

        // An account with an empty menu is not written, so without a host's account the product's name holds the button.
        internal FrameAccount Account(FrameAccount host)
        {
            if (host == null) return new FrameAccount(product, null, new[] { new[] { button } });
            var groups = host.Menu.ToList();
            var first = new[] { button }.Concat(groups.FirstOrDefault() ?? Enumerable.Empty<FrameButton>());
            return new FrameAccount(host.Name, host.Plan, new[] { first }.Concat(groups.Skip(1)));
        }

        internal void Ready()
        {
            last = null;
            LookAgain();
            if (settings.PageBar) SendPageBar();
        }

        private void SendPageBar() =>
            send(WebMessages.Message(WebMessages.PageBar).Add("shown", settings.PageBar).ToString());

        internal event Action<string> ThemeChanged;
        internal string CurrentTheme => last ?? theme(settings);

        // Call it when Office's or Windows' colours have changed.
        internal void LookAgain()
        {
            string text = theme(settings);
            if (text == last) return;
            send(text);
            last = text;
            ThemeChanged?.Invoke(text);
        }

        internal FrameAnswer Receive(PageMessage message)
        {
            if (message == null) throw new ArgumentNullException(nameof(message));
            if (message.Name != WebMessages.Setting) return FrameAnswer.NotMine;

            Func<WindowSettings, WindowSettings> change = null;
            Action move = null;
            string id = message.Text("id");
            switch (id)
            {
                case "zone":
                    bool bars = Chosen(message, Zones);
                    change = had => had.WithColouredBars(bars);
                    break;
                case "bar-colour":
                    var ofBars = Chosen(message, Colours);
                    change = had => had.WithDrawing(had.Drawing.WithBars(ofBars));
                    break;
                case "spiral-colour":
                    var ofSpiral = Chosen(message, Colours);
                    change = had => had.WithDrawing(had.Drawing.WithSpiral(ofSpiral));
                    break;
                case "ring-colour":
                    var ofRings = Chosen(message, Colours);
                    change = had => had.WithDrawing(had.Drawing.WithRings(ofRings));
                    break;
                case "look":
                    var look = Chosen(message, Looks);
                    change = had => had.WithLook(look);
                    break;
                case "theme":
                    var choice = Chosen(message, Themes);
                    change = had => had.WithTheme(choice);
                    break;
                case "page-bar":
                    bool shown = Chosen(message, Switch);
                    change = had => had.WithPageBar(shown);
                    break;
                case "pane-side":
                    var dock = Chosen(message, Sides);
                    move = () => regions.Change(share => share.PlacePane(dock));
                    break;
                case "sidebar-at-start":
                    bool sidebar = Chosen(message, Switch);
                    change = had => had.WithSidebarAtStart(sidebar);
                    break;
                case "pane-at-start":
                    bool pane = Chosen(message, Switch);
                    change = had => had.WithSidePaneAtStart(pane);
                    break;
                case "reset":
                    Chosen(message, Press);
                    change = had => had.Reset();
                    move = regions.Reset;
                    break;
                default:
                    throw new PageMessageException($"The page's message \"{message.Name}\" has no setting named \"{id}\".");
            }

            // Keeping can wait for the file, so the page has its answer first.
            if (change != null)
            {
                var previous = settings;
                settings = change(settings);
                if (previous.ColouredBars != ColouredBars) RangeChanged?.Invoke();
                LookAgain();
                if (previous.PageBar != settings.PageBar) SendPageBar();
            }
            move?.Invoke();
            Show(false);
            if (change != null) keep(change);
            return FrameAnswer.Done;
        }

        private static T Chosen<T>(PageMessage message, (T Is, string Value, string Text)[] choices)
        {
            string value = message.Text("value");
            foreach (var choice in choices)
                if (choice.Value == value) return choice.Is;
            throw new PageMessageException(
                $"The page's message \"{message.Name}\" has no choice \"{value}\" for \"{message.Text("id")}\".");
        }

        private void Show(bool open) => send(WebMessages.Message(WebMessages.Settings).Add("open", open).Add("sections", new[]
        {
            Section("appearance", "Appearance", "palette", "A Windows contrast theme is on, so its colours are used.",
                List("look", "Look", "The colours of the window.", Looks, settings.Look),
                List("theme", "Theme", "The same as Office, until you choose.", Themes, settings.Theme,
                    mode => mode == WindowThemeChoice.System ? "monitor" : mode == WindowThemeChoice.Light ? "sun" : "moon"),
                OnOff("page-bar", "Bar beside the open page", "Marks the open page in the sidebar.", settings.PageBar),
                Colour("bar", "Main bars in the drawing", "On the screen. The PDF and CAD files keep theirs.", settings.Drawing.Bars),
                Colour("spiral", "Spiral in the drawing", null, settings.Drawing.Spiral),
                Colour("ring", "Rings in the drawing", null, settings.Drawing.Rings),
                List("zone", "Selected zone in the drawing", null, Zones, ColouredBars)),
            Section("window", "Window", "app-window", null,
                List("pane-side", "Side pane", "The side of the page it stands on.", Sides, regions.Dock),
                OnOff("sidebar-at-start", "Sidebar at start", "Shows the sidebar when the window opens.", settings.SidebarAtStart),
                OnOff("pane-at-start", "Side pane at start", "Opens the side pane when the window opens.", settings.SidePaneAtStart),
                Row("reset", "Reset", "Puts the window's settings back as they were at install.", "button", "", Choices(Press))),
            Section("about", "About", "info", null,
                Row("version", product, null, "words", "Version " + version))
        }).ToString());

        private static JsonText Section(string id, string title, string glyph, string note, params JsonText[] rows) => new JsonText()
            .Add("id", id).Add("title", title).Add("glyph", glyph).Text("note", note).Add("rows", rows);

        // An older page still shows the text list when it does not know the optional icons.
        private static JsonText List<T>(string id, string title, string help, (T Is, string Value, string Text)[] choices, T now,
            Func<T, string> glyph = null) =>
            Row(id, title, help, "list", choices.Single(choice => choice.Is.Equals(now)).Value, Choices(choices, glyph));

        // Each choice names the variable of its colour, which the look's message holds; Standard is the part's own.
        private static JsonText Colour(string part, string title, string help, DrawingColour now) =>
            Row(part + "-colour", title, help, "list", Colours.Single(colour => colour.Is == now).Value, Colours.Select(colour =>
                new JsonText().Add("value", colour.Value).Add("text", colour.Text)
                    .Add("colour", colour.Is == DrawingColour.Standard ? "--standard-" + part : "--choice-" + colour.Value)).ToArray());

        private static JsonText OnOff(string id, string title, string help, bool now) =>
            Row(id, title, help, "switch", now ? "true" : "false");

        private static JsonText Row(string id, string title, string help, string kind, string value, params JsonText[] choices) =>
            new JsonText().Add("id", id).Add("title", title).Text("help", help).Add("kind", kind).Add("value", value)
                .Add("choices", choices);

        private static JsonText[] Choices<T>((T Is, string Value, string Text)[] choices, Func<T, string> glyph = null) =>
            choices.Select(choice =>
            {
                var item = new JsonText().Add("value", choice.Value).Add("text", choice.Text);
                return glyph == null ? item : item.Add("glyph", glyph(choice.Is));
            }).ToArray();
    }
}
