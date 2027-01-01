using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.window.core;
using mbi.window.pages;

namespace mbi.window.web
{
    /// <summary>Writes successive frames for one window and keeps the places of the last frame.</summary>
    internal sealed class FrameText
    {
        private int last;
        private WindowPage shown;
        private static readonly FramePlaces Empty = new FramePlaces();
        private readonly ButtonSlot back, forward, sidebar, sidePane;
        private ProjectPlaces followed;
        private ButtonSlot add, list, openMenu;
        private IReadOnlyList<PageAction> openLines;
        private int answer;

        private ProjectWelcome welcome;
        internal ProjectWelcome Welcome => welcome;

        internal void Follow(ProjectPlaces projects, Action show, bool hasMenu, ProjectWelcome start = null, Action begin = null)
        {
            followed = projects;
            welcome = start;
            add = new ButtonSlot(ButtonScope.Fixed, WindowButtons.NewId, "plus", start == null ? projects.New.Action :
                new ButtonAction(begin, shortcut: projects.New.Action.Shortcut));
            list = new ButtonSlot(ButtonScope.Fixed, WindowButtons.ProjectsId, "archive", show);
            if (hasMenu) openMenu = new ButtonSlot(ButtonScope.Fixed, "projects.open.menu", null, () =>
            {
                openLines = projects.OpenLines();
                answer++;
            });
        }

        internal FrameText() : this(new NavigationHistory(), () => { }, () => { }, () => { }) { }

        internal FrameText(NavigationHistory history, Action show, Action toggleSidebar, Action togglePane)
        {
            sidebar = new ButtonSlot(ButtonScope.Fixed, WindowButtons.SidebarToggleId, "panel-left",
                new ButtonAction(toggleSidebar, shortcut: new ButtonShortcut(ConsoleKey.B, ConsoleModifiers.Control)));
            sidePane = new ButtonSlot(ButtonScope.Fixed, WindowButtons.SidePaneToggleId, "panel-right",
                new ButtonAction(togglePane, shortcut: new ButtonShortcut(ConsoleKey.Oem5, ConsoleModifiers.Control)));
            back = new ButtonSlot(ButtonScope.Fixed, NavigationButtons.BackId, "chevron-left",
                new ButtonAction(() => { history.Back(); show(); }, () => history.CanGoBack, () => "No page before this one",
                    shortcut: new ButtonShortcut(ConsoleKey.LeftArrow, ConsoleModifiers.Alt)));
            forward = new ButtonSlot(ButtonScope.Fixed, NavigationButtons.ForwardId, "chevron-right",
                new ButtonAction(() => { history.Forward(); show(); }, () => history.CanGoForward, () => "No page after this one",
                    shortcut: new ButtonShortcut(ConsoleKey.RightArrow, ConsoleModifiers.Alt)));
        }

        private Dictionary<object, int> presses = new Dictionary<object, int>();
        private Dictionary<int, ButtonSlot> places = new Dictionary<int, ButtonSlot>();
        private Dictionary<int, ButtonAction> actions = new Dictionary<int, ButtonAction>();

        internal ButtonSlot Place(int press) => places.TryGetValue(press, out var slot) ? slot : null;

        /// <summary>What the button did when it was written: a yes was given to that, and not to what its place holds now.</summary>
        internal ButtonAction Asked(int press) => actions.TryGetValue(press, out var action) ? action : null;

        private static readonly CardAnswer[] Answers = { CardAnswer.Cancel, CardAnswer.Second, CardAnswer.Action };

        internal bool TakeAnswer(WindowQuestion question, int number, out CardAnswer answer)
        {
            foreach (var choice in Answers)
            {
                if (!presses.TryGetValue((question, choice), out int press) || press != number) continue;
                // Retire all three even if the callback immediately asks the very same object again.
                foreach (var old in Answers) presses.Remove((question, old));
                answer = choice;
                return true;
            }
            answer = default;
            return false;
        }

        internal string Write(IReadOnlyList<FrameProject> projects, FrameProject open, string page, string tab, PageData body,
            FramePlaces window = null, bool sidebarOpen = true, FrameButton[] move = null, WindowQuestion question = null, int? rowTurn = null,
            Func<string, bool> docked = null, IReadOnlyList<SideTab> pinned = null)
        {
            var content = open?.Pages.Content;
            var current = page == null ? null : content?.Page(page);
            var selection = current == null ? null : new JsonText().Add("project", open.Project.Key)
                .Add("page", current.Id).Text("tab", tab);
            bool onProjects = followed != null && open == null;
            bool atStart = onProjects && welcome != null && page == WindowFrame.WelcomePage;
            var buttons = new Buttons(this, onProjects && !atStart ? openMenu : null);
            if (onProjects) selection = new JsonText().Add("project", "").Add("page", atStart ? WindowFrame.WelcomePage : WindowFrame.ProjectsPage).AddNull("tab");
            var all = followed?.All;
            ProjectActions Of(FrameProject project) => all?.FirstOrDefault(a => a.Project.Key == project.Project.Key);
            var selected = open == null ? null : Of(open);
            var status = content?.StatusItems.AsEnumerable() ?? Enumerable.Empty<StatusItem>();
            if (selected != null) status = new[] { selected.State }.Concat(status);
            window = window ?? Empty;
            IEnumerable<JsonText> Top()
            {
                if (followed != null)
                {
                    var create = buttons.WriteButton(add, "New", () => add);
                    yield return atStart ? create.Add("current", true) : create;
                    var button = buttons.WriteButton(list, ProjectPlaces.Title, () => list);
                    yield return onProjects && !atStart ? button.Add("current", true) : button;
                }
                foreach (var button in buttons.Rows(window.Top())) yield return button;
            }
            JsonText Tab(SideTab item) => new JsonText().Add("id", item.Id).Add("title", item.Title);
            bool InPane(SideTab item) => item.IsActive && (docked == null || docked(item.Id));
            var result = WebMessages.Message(WebMessages.Frame).Object("open", selection)
                .Add("projects", projects.Select(p => Project(p).Add("menu", buttons.Menu(Of(p), window.Menu(p.Project.Key)))))
                .Object("page", atStart ? buttons.Welcome(followed, welcome) : onProjects ? buttons.Projects(followed) :
                    current == null ? null : buttons.Page(open.Project.Key, current, body, selected))
                .Add("tabs", content == null ? Enumerable.Empty<JsonText>() : content.Tabs.Where(t => t.Id == tab || InPane(t)).Select(Tab))
                .Add("status", status.Select(buttons.Status))
                .Add("back", buttons.WriteButton(back, "Back", () => back))
                .Add("forward", buttons.WriteButton(forward, "Forward", () => forward))
                .Add("top", Top())
                .Object("account", buttons.Account(window.Account()))
                .Add("sidebar", buttons.WriteButton(sidebar, sidebarOpen ? "Collapse navigation" : "Expand navigation", () => sidebar))
                .Object("sidePane", content?.Tabs.Any(InPane) == true
                    ? buttons.WriteButton(sidePane, "Side pane", () => sidePane) : null);
            if (pinned?.Count > 0) result.Add("pinned", pinned.Select(Tab));
            if (tab != null && move != null) result.Add("move", buttons.Rows(move));
            if (question != null) result.Add("ask", buttons.Question(question));
            if (rowTurn > 0) result.Add("rowTurn", rowTurn.Value);
            if (followed != null && current != null) result.Add("keys", buttons.Actions(new[] { followed.Open }));
            if (openLines != null) result.Add("openLines", new JsonText().Add("number", answer).Add("buttons", buttons.Actions(openLines)));
            string message = result.ToString();
            presses = buttons.Presses;
            places = buttons.Places;
            actions = buttons.Written;
            shown = current;
            return message;
        }

        private static JsonText Project(FrameProject project) => new JsonText()
            .Add("id", project.Project.Key).Add("title", project.Title()).Add("mark", project.Mark)
            .Add("elements", project.Pages.Content.Groups.SelectMany(group => group.Elements.Select(element =>
                new JsonText().Add("group", group.Id).Add("id", element.Id).Add("title", element.Title)
                    .Add("pages", element.Pages.Select(Row)))));

        private static JsonText Row(WindowPage page) => new JsonText().Add("id", page.Id).Add("title", page.Title)
            .Text("section", page.Section).Text("count", page.Count > 0 ? Counts.Number(page.Count.Value, NumberFormatInfo.CurrentInfo) : null);

        // Build a fresh index before replacing the previous one. A missing object loses its number.
        private sealed class Buttons
        {
            private readonly FrameText previous;
            private readonly ButtonSlot openMenu;
            internal readonly Dictionary<object, int> Presses = new Dictionary<object, int>();
            internal readonly Dictionary<int, ButtonSlot> Places = new Dictionary<int, ButtonSlot>();
            internal readonly Dictionary<int, ButtonAction> Written = new Dictionary<int, ButtonAction>();

            internal Buttons(FrameText previous, ButtonSlot openMenu)
            {
                this.previous = previous;
                this.openMenu = openMenu;
            }

            internal IEnumerable<JsonText> Menu(ProjectActions actions, IEnumerable<IEnumerable<FrameButton>> menu)
            {
                if (actions != null)
                {
                    // PageAction is stable for the life of the project. Button keeps its slot across frames.
                    var files = new List<JsonText>();
                    if (actions.OpenThere != null) files.Add(Button(actions.OpenThere).Add("from", 1000));
                    files.Add(Button(actions.Save).Add("from", 760));
                    files.Add(Button(actions.SaveAs).Add("from", 0));
                    yield return new JsonText().Add("buttons", files);
                    yield return new JsonText().Add("buttons", new[] { Button(actions.Close).Add("from", 0) });
                }
                foreach (var group in Groups(menu, project: true)) yield return group;
            }

            internal JsonText Welcome(ProjectPlaces places, ProjectWelcome welcome)
            {
                var start = new JsonText().Add("title", welcome.Title).AddNull("text").AddNull("notice")
                    .Add("actions", Actions(new[] { places.Open })).Object("choice", Choice(welcome.Create))
                    .Add("breaks", welcome.Breaks)
                    .Add("recent", Actions(places.Recent));
                if (welcome.Setup is ProjectSetup setup)
                {
                    var values = new JsonText();
                    var choices = new JsonText();
                    foreach (var pair in setup.Values) values.Add(pair.Key, pair.Value);
                    foreach (var pair in setup.Choices) choices.Add(pair.Key, pair.Value);
                    start.Add("setup", new JsonText().Add("session", setup.Session).Add("layout", setup.Layout)
                        .Add("values", values).Add("choices", choices));
                }
                return new JsonText().Add("state", "content").AddNull("main").Add("more", Array.Empty<JsonText>())
                    .AddNull("export").Add("banners", Banners("", null, places.Banners, places.Dismiss))
                    .Object("start", start).AddNull("choice").AddNull("projects");
            }

            internal JsonText Projects(ProjectPlaces places)
            {
                var start = places.Start;
                var table = start != null ? null : new JsonText().Add("open", Button(places.Open)).Add("add", Button(places.New))
                    .Add("headers", ProjectRow.Headers).Add("rows", places.Rows.Select(row => new JsonText()
                        .Add("id", row.Key).Add("show", Number(row.Key, () =>
                            new ButtonSlot(ButtonScope.Fixed, row.Key, null, row.Show)))
                        .Add("cells", row.Cells).Add("close", Button(row.Close))));
                return new JsonText().Add("state", "content").AddNull("main").Add("more", Array.Empty<JsonText>())
                    .AddNull("export").Add("banners", Banners("", null, places.Banners, places.Dismiss))
                    .Object("start", start == null ? null : Start(start, start.Actions.Skip(1).Concat(start.Actions.Take(1))))
                    .AddNull("choice").Add("title", ProjectPlaces.Title).Object("projects", table);
            }

            internal JsonText Page(string project, WindowPage page, PageData body, ProjectActions actions) => new JsonText()
                .Add("state", Word(page.State)).Object("main", Button(page.MainAction))
                .Add("more", Actions(page.OtherActions))
                .Object("export", Button(page.Export)?.Add("others", Actions(page.Export.Alternatives)))
                .Add("banners", (actions == null ? Enumerable.Empty<JsonText>() : Banners(project, null, actions.Banners, actions.Dismiss))
                    .Concat(Banners(project, page.Id, page.Banners, id => previous.shown?.Close(id))))
                .Object("start", Start(page, body))
                .Object("choice", PaneText.Choice((body as TablesBody)?.Choice));

            // The number belongs to what is read, and not to the object: a product makes its banners and its pages anew. So its press
            // closes the banner on the page that is shown then.
            private IEnumerable<JsonText> Banners(string project, string page, IEnumerable<PageBanner> banners, Action<string> dismiss)
                => banners.Select(b => new JsonText().Add("id", b.Id).Add("text", b.Text)
                    .Add("kind", b.Kind == BannerKind.StopsWork ? "stop" : Word(b.Kind)).Add("actions", Actions(b.Actions))
                    .Number("close", b.Stays || b.Kind == BannerKind.StopsWork ? (int?)null :
                        Number((project, page, b.Id, b.Text, b.Kind),
                            () => new ButtonSlot(ButtonScope.Fixed, b.Id, "x", () => dismiss(b.Id)))));

            internal JsonText Status(StatusItem item) => new JsonText().Add("id", item.Id).Add("text", item.Text)
                .Add("tone", Word(item.Tone)).Text("opensPage", item.OpensPage).Text("opensTab", item.OpensTab)
                .Object("action", item.Place == null ? null : WriteButton(item.Place, item.Text, () => item.Place));

            private JsonText Start(WindowPage page, PageData body)
            {
                if (page.State == PageState.Empty)
                    return new JsonText().Text("title", page.EmptyText).Text("text", page.EmptyDetail).AddNull("notice")
                        .Add("actions", Actions(new[] { page.EmptyAction })).Object("choice", Choice(page.EmptyChoice));
                if (page.State == PageState.Content && body is StartBody start)
                    return Start(start, start.Actions);
                return null;
            }

            private JsonText Start(StartBody start, IEnumerable<PageAction> actions) =>
                new JsonText().Add("title", start.Title).Text("text", start.Text).Text("notice", start.Notice)
                    .Add("actions", Actions(actions)).AddNull("choice");

            private JsonText Choice(PageChoice choice)
            {
                if (choice == null) return null;
                var items = Actions(choice.Items).ToList();
                return items.Count == 0 ? null : new JsonText().Add("id", choice.Id).Add("label", choice.Label)
                    .Text("glyph", choice.Glyph).Add("emphasis", Word(choice.Emphasis)).Add("items", items);
            }

            internal IEnumerable<JsonText> Actions(IEnumerable<PageAction> actions) =>
                actions.Where(a => a?.Action != null).Select(Button);

            private JsonText Button(PageAction action)
            {
                if (action?.Action == null) return null;
                var button = WriteButton(action, action.Label, () => new ButtonSlot(ButtonScope.Fixed, action.Id, action.Glyph, action.Action));
                if (openMenu != null && action == previous.followed.Open) button.Add("menu", Number(openMenu, () => openMenu));
                return button;
            }

            internal IEnumerable<JsonText> Rows(IEnumerable<FrameButton> rows, bool project = false)
            {
                foreach (var row in rows)
                {
                    var slot = row.Slot;
                    if (slot.Action == null) continue;
                    var state = slot.State;
                    if (state == ButtonState.Hidden || state == ButtonState.LeftOut) continue;
                    var button = WriteButton(slot, row.Label, () => slot, state);
                    yield return project ? button.Add("from", row.From) : button;
                }
            }

            internal IEnumerable<JsonText> Groups(IEnumerable<IEnumerable<FrameButton>> menu, bool project = false)
            {
                foreach (var group in menu)
                {
                    var rows = Rows(group, project).ToList();
                    if (rows.Count != 0) yield return new JsonText().Add("buttons", rows);
                }
            }

            internal JsonText Account(FrameAccount account)
            {
                if (account == null) return null;
                var menu = Groups(account.Menu).ToList();
                return menu.Count == 0 ? null : new JsonText().Add("name", account.Name)
                    .Text("plan", account.Plan).Add("letter", account.Letter).Add("menu", menu);
            }

            internal JsonText WriteButton(object key, string label, Func<ButtonSlot> make, ButtonState? state = null)
            {
                // Another action in a place that asks is another question, so it is another number, and the open card closes.
                if (key is ButtonSlot place && place.Confirm != null) key = (place, place.Action);
                int press = Number(key, make);
                ButtonSlot slot = Places[press];
                Written[press] = slot.Action;
                bool on = (state ?? slot.State) == ButtonState.Active;
                string why = on ? null : slot.ReasonText ?? (slot.Running?.IsRunning == true ? "Running" : "Not available yet");
                var ask = slot.Confirm;
                return new JsonText().Add("id", slot.Id).Add("press", press).Add("label", label).Text("glyph", slot.Glyph)
                    .Add("emphasis", Word(slot.Emphasis)).Add("on", on).Text("why", why)
                    .Object("confirm", ask == null ? null : new JsonText().Add("title", ask.Title)
                        .Text("text", ask.Message).Add("label", ask.Label))
                    .Text("key", slot.Shortcut == null ? null : ShortcutText.Of(slot.Shortcut));
            }

            internal JsonText Question(WindowQuestion question)
            {
                var answers = new List<JsonText>();
                void Add(CardAnswer answer, string label) => answers.Add(new JsonText().Add("answer", Word(answer))
                    .Add("press", Number((question, answer))).Add("label", label));
                Add(CardAnswer.Cancel, question.Cancel);
                if (question.Second != null) Add(CardAnswer.Second, question.Second);
                Add(CardAnswer.Action, question.Action);
                return new JsonText().Add("title", question.Title).Text("text", question.Text).Add("answers", answers);
            }

            private int Number(object key, Func<ButtonSlot> make = null)
            {
                if (Presses.TryGetValue(key, out int press)) return press;
                if (!previous.presses.TryGetValue(key, out press)) press = checked(++previous.last);
                Presses.Add(key, press);
                if (make != null) Places.Add(press, previous.Place(press) ?? make());
                return press;
            }

            private static string Word(Enum value) => value.ToString().ToLowerInvariant();
        }
    }

    internal static class FrameFields
    {
        internal static JsonText Text(this JsonText json, string name, string value) =>
            value == null ? json.AddNull(name) : json.Add(name, value);

        internal static JsonText Object(this JsonText json, string name, JsonText value) =>
            value == null ? json.AddNull(name) : json.Add(name, value);

        internal static JsonText Number(this JsonText json, string name, int? value) =>
            value == null ? json.AddNull(name) : json.Add(name, value.Value);
    }
}
