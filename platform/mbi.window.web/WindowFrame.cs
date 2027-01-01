using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading.Tasks;
using mbi.platform.window;
using mbi.window.core;
using mbi.window.pages;

namespace mbi.window.web
{
    /// <summary>
    /// Tracks the frame on the window's thread. The caller supplies WebWindow.Post with ModuleGuard.Run
    /// inside the posted callback, so errors reading product bodies stay inside the guard.
    /// The caller owns the projects and their pages.
    /// </summary>
    internal sealed partial class WindowFrame : TabSource, IDisposable
    {
        private readonly Action<string> send;
        private readonly Action<Action> later;
        private readonly FrameText text;
        private readonly FrameButton[] move;
        private readonly FramePlaces places;
        private readonly WindowRegions regions;
        private readonly NavigationHistory history = new NavigationHistory();
        private readonly Dictionary<string, (string Project, string Page, string Part)> destinations =
            new Dictionary<string, (string, string, string)>();
        private sealed class Parts
        {
            internal IReadOnlyList<string> Ids;
            internal string Opening, Open;
            internal string Name(string place, string id) => id == Opening ? place : place + "\u001f" + id;
        }
        private readonly Dictionary<string, Parts> parts = new Dictionary<string, Parts>();
        private bool busy;
        private readonly Queue<WindowQuestion> questions = new Queue<WindowQuestion>();
        private WindowQuestion Question => questions.Count == 0 ? null : questions.Peek();
        private readonly List<FrameProject> projects = new List<FrameProject>();
        private readonly Dictionary<FrameProject, Action> detach = new Dictionary<FrameProject, Action>();
        private FrameProject current;
        private (FrameProject Project, string Page) opened;
        private PagePlace destination;
        private (int Button, int Turn)? waiting, going;

        private int requests;
        private string page, tab, chosen, last;
        private PageData pageBody;
        private bool sidebarOpen, stalePage, staleTab, pending, disposed;
        private bool drawingShown, drawingActive;

        internal WindowFrame(Action<string> send, Action<Action> later, WindowRegions regions, FramePlaces places = null)
        {
            this.send = send ?? throw new ArgumentNullException(nameof(send));
            this.later = later ?? throw new ArgumentNullException(nameof(later));
            this.regions = regions ?? throw new ArgumentNullException(nameof(regions));
            sidebarOpen = regions.SidebarOpen;
            FrameButton Move(string id, string label, Action<WidthShare> change, ButtonShortcut key = null)
                => new FrameButton(new ButtonSlot(ButtonScope.Fixed, id, "check",
                    new ButtonAction(() => regions.Change(change), shortcut: key)), label);
            FrameButton Dock(string id, string label, PaneDock dock) => Move(id, label, share =>
            {
                // Choosing an edge makes that placement visible even when the pane was expanded.
                share.PlacePane(dock);
                if (share.Expanded) share.ToggleExpand();
            });
            move = new[]
            {
                Dock(WindowButtons.PaneLeftId, "Left", PaneDock.Left),
                Dock(WindowButtons.PaneRightId, "Right", PaneDock.Right),
                Move(WindowButtons.ExpandId, "Expand", share => share.ToggleExpand(),
                    new ButtonShortcut(ConsoleKey.Oem5, ConsoleModifiers.Control | ConsoleModifiers.Shift)),
                Dock(WindowButtons.PaneTopId, "Top", PaneDock.Top),
                Dock(WindowButtons.PaneBottomId, "Bottom", PaneDock.Bottom)
            };
            text = new FrameText(history, ShowCurrent, () => regions.Change(s => s.ToggleSidebar(drawingShown && drawingActive)),
                () => ShowPane(titleTab != null || !regions.SidePaneOpen));
            regions.Changed += RegionsChanged;
            this.places = places;
        }

        private void RegionsChanged()
        {
            if (sidebarOpen != regions.SidebarOpen || regions.SidePaneOpen != (tab != null)) Changed();
            sidebarOpen = regions.SidebarOpen;
        }

        internal override event Action<FrameProject, string, PageData> BodyShown;

        /// <summary>
        /// The frame was brought up to date, sent or the same as before; <see cref="BodyShown"/> comes after it. It tells that a page
        /// was left, which no body tells where the next page has none. The four below can be read then.
        /// </summary>
        internal override event Action Settled;

        /// <summary>A frame button is about to run.</summary>
        internal event Action Pressing;

        internal event Action<FrameProject, PagePlace> Going;

        internal override string ProjectKey => current?.Project.Key;
        internal override string PageId => page;
        internal override string TabId => tab;

        /// <summary>What the page shows; null while it is empty or loading, or where its body could not be read.</summary>
        internal override PageData PageBody => pageBody;

        /// <summary>Whether another page, or another body of this one, is on its way: <see cref="PageBody"/> is then the one before.</summary>
        internal override bool PageDue => stalePage;

        /// <summary>The text that names a page and its project: two projects of one product have the same page ids.</summary>
        // The length prefix separates the ids even when either contains a separator.
        internal static string PlaceOf(string project, string page) => FormattableString.Invariant($"{project.Length}:{project}{page}");

        internal const string ProjectsPage = "projects";
        internal const string WelcomePage = "welcome";
        private bool hasWelcome, onWelcome;
        private ProjectPlaces projectPlaces;
        private bool restorePane;
        private bool OnProjects => projectPlaces != null && current == null;

        internal void Follow(ProjectPlaces places, ProjectWelcome welcome = null)
        {
            if (disposed) return;
            if (projectPlaces != null) throw new InvalidOperationException();
            projectPlaces = places ?? throw new ArgumentNullException(nameof(places));
            bool hasMenu = true;
            try { hasMenu = places.OpenLines() != null; }
            catch (Exception problem)
            {
                // Let the window start and the next press try again. Report the failure inside the caller's guard.
                later(() => ExceptionDispatchInfo.Capture(problem).Throw());
            }
            hasWelcome = welcome != null;
            onWelcome = hasWelcome && current == null;
            text.Follow(places, () => Open("", ProjectsPage), hasMenu, welcome, () => Open("", WelcomePage));
            places.Changed += Changed;
            Changed();
        }

        internal void Add(FrameProject project)
        {
            if (disposed) return;
            if (project == null) throw new ArgumentNullException(nameof(project));
            if (Find(project.Project.Key) != null)
                throw new ArgumentException("The project is already open.", nameof(project));

            projects.Add(project);
            Listen(project);
            if (current == null && !OnProjects) Select(project, FirstPage(project));
            Changed();
        }

        internal bool Remove(string key)
        {
            var project = Find(key);
            if (project == null) return false;
            detach[project]();
            detach.Remove(project);
            ForgetTabs(project);
            projects.Remove(project);
            if (current == project)
            {
                var next = projects.LastOrDefault();
                Select(next, FirstPage(next));
            }
            Changed();
            return true;
        }

        private FrameProject Find(string key) => projects.Find(p => p.Project.Key == key);

        private static string FirstPage(FrameProject project) => project?.Pages.Content.Groups
            .SelectMany(g => g.Elements).SelectMany(e => e.Pages).FirstOrDefault()?.Id;

        private void Select(FrameProject project, string id)
        {
            LeaveTitle();
            if (current != project)
            {
                staleTab = true;
                destination = null;
            }
            if (current != project || page != id) stalePage = true;
            current = project;
            page = id;
        }

        internal bool Open(string project, string page)
        {
            var target = Find(project);
            bool list = !disposed && projectPlaces != null && project == "" &&
                (page == ProjectsPage || (hasWelcome && page == WelcomePage));
            if (!list && target?.Pages.Content.Page(page) == null) return false;
            // What the user opens now is newer than a place that still waits for its turn.
            destination = null;
            onWelcome = list && page == WelcomePage;
            Select(target, list ? null : page);
            regions.Change(share =>
            {
                if (list && share.SidePaneOpen) restorePane = true;
                if (share.SidebarOverPage) share.ToggleSidebar();
                if (share.Expanded) share.ToggleExpand();
                // Under the minimum width the pane has the page's room whatever the user chose, and the toggle leaves it so
                // (#2336). The page is shown only with the pane closed.
                if (share.Expanded) share.CloseSidePane();
            });
            Changed();
            return true;
        }

        // An open project at its first page. What is shown already stays where the user left it.
        internal bool Show(string key)
        {
            var project = disposed ? null : Find(key);
            return project != null && (project == current || Open(key, FirstPage(project)));
        }

        private bool Active(string id) => id != null && current?.Pages.Content.Tab(id)?.IsActive == true;

        internal bool ShowTab(string tab)
        {
            if (!Active(tab)) return false;
            if (floating.TryGetValue((current, tab), out var child))
            {
                child.Activate();
                return true;
            }
            if (Pinned(tab)) return ShowTitle(tab);
            chosen = tab;
            return ShowPane(true);
        }

        internal bool ShowPane(bool open)
        {
            if (disposed) return false;
            LeaveTitle();
            restorePane = false;
            regions.Change(share =>
            {
                if (open) share.OpenSidePane();
                else share.CloseSidePane();
            });
            Changed();
            return true;
        }

        // Asked before anything the page sends reaches a page's body, so it never reaches one from before a change. False where
        // the window ends, or runs a button.
        internal override bool BringUpToDate()
        {
            if (disposed || busy) return false;
            if (pending) Refresh();
            return true;
        }

        // Whether the tab's body that was told last is still what the window shows. It is not where reading it anew failed, or
        // closed its project.
        internal override bool Shows(string tab) => !disposed && this.tab == tab && !staleTab;

        private void Listen(FrameProject project)
        {
            var pages = project.Pages;
            void ContentChanged()
            {
                // A product may still have the old drawing until its edit finishes.
                if (current == project) stalePage = staleTab = true;
                Changed();
            }

            void BodyChanged(string id)
            {
                if (current != project) return;
                if (id == page) stalePage = true;
                else if (id == tab) staleTab = true;
                else return;
                Changed();
            }

            void Requested(PagePlace place)
            {
                if (current != project || place == null) return;
                // The last request wins. An earlier press no longer has a destination.
                if (waiting.HasValue) Pressed(waiting.Value);
                waiting = null;
                requests++;
                destination = place;
                Changed();
            }

            pages.ContentChanged += ContentChanged;
            pages.StatusChanged += Changed;
            pages.BodyChanged += BodyChanged;
            pages.Going += Requested;
            detach.Add(project, () =>
            {
                pages.ContentChanged -= ContentChanged;
                pages.StatusChanged -= Changed;
                pages.BodyChanged -= BodyChanged;
                pages.Going -= Requested;
            });
        }

        internal FrameAnswer Receive(PageMessage message)
        {
            switch (message.Name)
            {
                case WebMessages.ProjectSetup:
                    if (busy || !BringUpToDate() || !OnProjects || !onWelcome || Question != null ||
                        !(text.Welcome?.Setup is ProjectSetup setup) || setup.Session != message.Text("session"))
                        return FrameAnswer.Dropped;
                    switch (message.Text("action"))
                    {
                        case "change": setup.Change(message.Text("field"), message.Text("value")); break;
                        case "cancel": text.Welcome.Setup = null; break;
                        case "continue": if (setup.Accept()) text.Welcome.Setup = null; break;
                        default: return FrameAnswer.Dropped;
                    }
                    Changed();
                    return FrameAnswer.Done;
                case WebMessages.Pin:
                    return Pin(message) ? FrameAnswer.Done : FrameAnswer.Dropped;
                case WebMessages.Press:
                    return Press(message.Number("button"), message.Flag("confirmed"),
                        message.Has("paneActive") && message.Flag("paneActive"));
                case WebMessages.Open:
                    string project = message.Text("project");
                    string target = message.Text("page");
                    string side = message.Text("tab");
                    if (!BringUpToDate()) return FrameAnswer.Dropped;
                    bool opened = side.Length == 0 ? target.Length != 0 && Open(project, target)
                        : target.Length == 0 && current?.Project.Key == project && ShowTab(side);
                    return opened ? FrameAnswer.Done : FrameAnswer.Dropped;
                // With a tab it is the side pane's.
                case WebMessages.Choose when message.Text("tab").Length == 0:
                    return Choose(message.Text("project"), message.Text("page"), message.Text("what"), message.Text("value"));
                default:
                    return FrameAnswer.NotMine;
            }
        }

        private FrameAnswer Choose(string project, string id, string what, string value)
        {
            // A body that went stale while it was asked for is another page's, or could not be read.
            if (!BringUpToDate() || stalePage || current?.Project.Key != project || page != id) return FrameAnswer.Dropped;
            if (pageBody is DrawingBody) return FrameAnswer.NotMine;
            if (what != "choice") return FrameAnswer.Dropped;
            var choice = (pageBody as TablesBody)?.Choice;
            if (choice?.Items.Any(i => i.Text == value) != true) return FrameAnswer.Dropped;
            choice.Choose(value);
            return FrameAnswer.Done;
        }

        internal void Ask(WindowQuestion question)
        {
            if (disposed) return;
            questions.Enqueue(question ?? throw new ArgumentNullException(nameof(question)));
            if (questions.Count == 1) Changed();
        }

        // Only a destination requested during this action can answer it. It is read on the posted turn.
        internal FrameAnswer PressRow(PageMessage message, bool blocked)
        {
            var press = (Button: message.Number("button"), Turn: message.Has("turn") ? message.Number("turn") : 0);
            int before = requests;
            try { return blocked ? FrameAnswer.Done : Press(press.Button, message.Flag("confirmed")); }
            finally
            {
                if (requests != before && destination != null) waiting = press;
                else Pressed(press);
            }
        }

        private void Pressed((int Button, int Turn) press)
        {
            var reply = WebMessages.Message(WebMessages.Pressed).Add("button", press.Button);
            if (press.Turn != 0) reply.Add("turn", press.Turn);
            send(reply.ToString());
        }

        internal string AnswerWithGo(JsonText go)
        {
            if (going?.Turn > 0) go.Add("turn", going.Value.Turn);
            going = null;
            return go.ToString();
        }

        private FrameAnswer Press(int number, bool confirmed, bool paneActive = false)
        {
            // A dialog can turn the message loop inside a button job. The card has already closed on the page.
            if (!disposed && !confirmed && Question != null && text.TakeAnswer(Question, number, out var answer))
            {
                var question = questions.Dequeue();
                try { question.Answer(answer); }
                finally { Changed(); }
                return FrameAnswer.Done;
            }
            if (disposed || busy)
            {
                Changed();
                return FrameAnswer.Dropped;
            }

            busy = true;
            try
            {
                if (pending) Refresh();
                var slot = text.Place(number);
                if (disposed || slot == null) return FrameAnswer.Dropped;
                // The product can have put another action there and not have said so yet: a yes runs only what was asked about.
                var asked = text.Asked(number);
                if (slot.State == ButtonState.Active && (confirmed ? asked != null && asked == slot.Action : slot.Confirm == null)) Pressing?.Invoke();
                drawingActive = paneActive;
                bool ran = confirmed ? asked != null && slot.PressConfirmed(asked) : slot.Confirm == null && slot.Press();
                if (!ran) return FrameAnswer.Dropped;
                // Its own button is off while it runs. The rest of the window stays free, as in today's window.
                slot.Running?.Task.ContinueWith(Completed, TaskScheduler.Default);
                return FrameAnswer.Done;
            }
            finally
            {
                drawingActive = false;
                busy = false;
                Changed();
            }
        }

        private void Completed(Task work)
        {
            var failure = work.Exception?.InnerException;
            later(() =>
            {
                Changed();
                if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
            });
        }

        internal event Action<string, string> PartShown;

        internal string PartOf(string place) => parts.TryGetValue(place, out var known) ? known.Open : null;

        internal void TakeParts(string place, IReadOnlyList<string> ids, string opening)
        {
            if (ids.Count == 0)
            {
                if (parts.Remove(place)) Changed();
                return;
            }
            string before = PartOf(place);
            // The page's own name in the history stands for the part that opened it first, while that is there.
            string first = before == null ? opening : parts[place].Opening;
            if (!ids.Contains(first)) first = opening;
            parts[place] = new Parts { Ids = ids, Opening = first, Open = ids.Contains(before) ? before : opening };
            // The first body gives the existing visit its opening part. Later bodies may remove visits.
            if (before != null) Changed();
        }

        internal bool OpenPart(string id)
        {
            if (disposed || page == null || !parts.TryGetValue(PlaceOf(ProjectKey, page), out var known) ||
                !known.Ids.Contains(id)) return false;
            known.Open = id;
            regions.Change(share => { if (share.SidebarOverPage) share.ToggleSidebar(); });
            Changed();
            return true;
        }

        private void ShowCurrent()
        {
            var destination = destinations[history.Current];
            string place = PlaceOf(destination.Project, destination.Page);
            if (parts.TryGetValue(place, out var known))
            {
                known.Open = destination.Part ?? known.Opening;
                if (ProjectKey == destination.Project && page == destination.Page) PartShown?.Invoke(place, known.Open);
            }
            // The page that is open is not read again, but a pane or a sidebar over it goes.
            Open(destination.Project, destination.Page);
        }

        private void Visit()
        {
            destinations.Clear();
            if (projectPlaces != null) destinations.Add(PlaceOf("", ProjectsPage), ("", ProjectsPage, null));
            if (hasWelcome) destinations.Add(PlaceOf("", WelcomePage), ("", WelcomePage, null));
            foreach (var project in projects)
            {
                string key = project.Project.Key;
                foreach (var item in project.Pages.Content.Groups.SelectMany(g => g.Elements).SelectMany(e => e.Pages))
                {
                    string place = PlaceOf(key, item.Id);
                    destinations.Add(place, (key, item.Id, null));
                    if (parts.TryGetValue(place, out var known))
                        foreach (string id in known.Ids)
                            if (id != known.Opening) destinations.Add(known.Name(place, id), (key, item.Id, id));
                }
            }
            foreach (string gone in parts.Keys.Where(p => !destinations.ContainsKey(p)).ToArray()) parts.Remove(gone);
            history.Keep(destinations.ContainsKey);
            if (OnProjects) history.Visit(PlaceOf("", onWelcome ? WelcomePage : ProjectsPage));
            if (page != null)
            {
                string place = PlaceOf(ProjectKey, page);
                history.Visit(parts.TryGetValue(place, out var known) ? known.Name(place, known.Open) : place);
            }
        }

        internal void Ready()
        {
            last = null;
            stalePage = staleTab = true;
            Changed();
        }

        internal void Changed()
        {
            if (disposed || pending) return;
            pending = true;
            later(() =>
            {
                // Only the posted turn can take the last request. A synchronous refresh may still be inside the edit.
                // Nor may a turn inside a button that still runs, as under a dialog: the button's end asks for another.
                if (!busy)
                {
                    var place = destination;
                    destination = null;
                    going = waiting;
                    waiting = null;
                    try
                    {
                        if (!disposed && place != null) Going?.Invoke(current, place);
                    }
                    finally
                    {
                        var unanswered = going;
                        going = null;
                        if (unanswered.HasValue) Pressed(unanswered.Value);
                    }
                }
                Refresh();
            });
        }

        private WindowPage Resolve()
        {
            var content = current?.Pages.Content;
            var shown = content?.Page(page);
            if (shown == null)
            {
                page = FirstPage(current);
                shown = content?.Page(page);
                stalePage = true;
            }

            // Projects has no tabs. The one the user chose waits with the pane.
            if (current != null && pins.TryGetValue(current, out var titles)) titles.RemoveAll(id => !Active(id));
            if (titleTab != null && !Active(titleTab)) LeaveTitle();
            if (!OnProjects && !Docked(chosen)) chosen = null;
            bool active = titleTab != null || content?.Tabs.Any(t => Docked(t.Id)) == true;
            if (OnProjects && regions.SidePaneOpen) restorePane = true;
            if (restorePane && shown != null && active)
            {
                restorePane = false;
                regions.Change(share =>
                {
                    share.OpenSidePane();
                    if (share.Expanded) share.CloseSidePane();
                });
            }
            string next = null;
            if (regions.SidePaneOpen && shown != null)
                next = titleTab ?? chosen ?? (Docked(shown.OpensWithTab) ? shown.OpensWithTab :
                    content.Tabs.FirstOrDefault(t => Docked(t.Id))?.Id);
            if (next != tab) staleTab = true;
            tab = next;
            if (regions.SidePaneOpen && !active)
                regions.Change(share => share.CloseSidePane());
            return shown;
        }

        private void Refresh()
        {
            if (!pending) return;
            pending = false;
            if (disposed) return;

            var shown = Resolve();
            if (opened != (current, page))
            {
                opened = (current, page);
                if (shown != null) current.Pages.Opened(page);
                if (disposed || opened != (current, page)) return;
            }
            Visit();
            bool content = shown?.State == PageState.Content;
            bool readPage = content && (stalePage || pageBody == null);
            bool readTab = tab != null && staleTab;
            stalePage = staleTab = false;

            // A product or a listener may close the project, open another page or end the window while it is asked. What was read
            // is then no longer what is shown, and the turn that this has asked for reads again.
            var project = current;
            string pageRead = page, tabRead = tab;
            bool Moved() => disposed || current != project || page != pageRead;

            // A body that fails holds nothing back: the frame goes without it, never with the words of the page before, and the
            // next change asks again. The failure is thrown on its own turn, inside the caller's guard.
            PageData Read(string id)
            {
                try { return project.Pages.Body(id); }
                catch (Exception problem)
                {
                    later(() => ExceptionDispatchInfo.Capture(problem).Throw());
                    return null;
                }
            }

            try
            {
                if (!content) pageBody = null;
                if (readPage)
                {
                    pageBody = null;
                    var body = Read(pageRead);
                    if (!Moved()) pageBody = body;
                }
                // The record is known only after reading the page. Keep the previous page's tab choice for the way back.
                bool InPane(string id) => Docked(id) && (!(pageBody is RecordBody record) || !record.OnlyRecordTabs ||
                    id == record.Table.About || id == record.FaultsTab && RecordBody.ShowFindings(project.Project.Findings.Current));
                if (!Moved() && titleTab == null && tabRead != null && !InPane(tabRead))
                {
                    tab = tabRead = project.Pages.Content.Tabs.FirstOrDefault(t => InPane(t.Id))?.Id;
                    readTab = tabRead != null;
                }
                var tabBody = readTab && !Moved() ? Read(tabRead) : null;
                if (Moved())
                {
                    staleTab |= readTab;
                    return;
                }
                if (readTab && tabBody == null) staleTab = true;
                if (readTab || tab == null)
                    drawingShown = tabBody is DrawingBody drawing && (drawing.Shown.Parts.Count > 0 || drawing.Shown.Sheet != null);

                string message = text.Write(projects, current, OnProjects && onWelcome ? WelcomePage : page, tab, pageBody, places, regions.SidebarOpen,
                    titleTab == null ? move : null, Question, going?.Turn, InPane, Titles());
                if (message != last)
                {
                    send(message);
                    last = message;
                }

                Settled?.Invoke();
                if (readPage && pageBody != null && !Moved()) BodyShown?.Invoke(project, pageRead, pageBody);
                if (tabBody != null && !Moved() && tab == tabRead) BodyShown?.Invoke(project, tabRead, tabBody);
            }
            catch
            {
                // What was due and may not have been told is due again.
                stalePage |= readPage;
                staleTab |= readTab;
                throw;
            }
        }

        /// <summary>Stop listening and cancel any pending refresh.</summary>
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            regions.Changed -= RegionsChanged;
            if (projectPlaces != null) projectPlaces.Changed -= Changed;
            foreach (var stop in detach.Values) stop();
            foreach (var child in floating.Values.ToArray()) child.Dispose();
            pins.Clear();
            detach.Clear();
            projects.Clear();
            questions.Clear();
            current = null;
            opened = default;
            pageBody = null;
            BodyShown = null;
            Pressing = null;
            Settled = null;
        }
    }
}
