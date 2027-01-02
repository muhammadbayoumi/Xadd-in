using System;
using System.Collections.Generic;
using System.Globalization;
using mbi.platform.drawing.pdf;
using mbi.platform.modules;
using mbi.window.core;

namespace mbi.window.web
{
    /// <summary>
    /// All that one window and its page say to each other (#2217): the settings, the frame, the regions, the tables and the side pane,
    /// and which of them a message is for. It knows no window. Every member is called on the window's thread, where the projects' signals and
    /// their findings' must come too.
    /// </summary>
    public sealed class WindowTalk : IDisposable
    {
        // The rows over the side pane's drawing: the pane's tabs, 45, and its choices, 44, in pane.css. The page
        // fits the drawing again, so this need not be exact.
        internal const int DrawingTools = 44;
        private const int RowsOverTheDrawing = 45 + DrawingTools;

        private readonly Action<string> _send;
        private readonly Action<Action> _later;
        private readonly IModuleLog _log;
        private readonly WindowRegions _regions;
        private readonly SettingsView _settings;
        private readonly WindowFrame _frame;
        private readonly PageSelections _selections;
        private readonly TrueTypeFont _font;
        private readonly FindingsView _findings;
        private readonly FactsView _facts;
        private readonly PaneView _pane, _page;
        private bool _sizing;
        private readonly TablesView _tables;
        private readonly ResultsView _results;
        private readonly Dictionary<string, FrameProject> _ending = new Dictionary<string, FrameProject>();
        private ProjectsView _projects;
        private string _caption;
        private bool _openPane, _ready, _disposed;

        /// <summary>A window that has no project yet.</summary>
        /// <param name="send">Sends a message to the page. What is sent while the page is not ready is lost, and its next <c>ready</c> asks for all.</param>
        /// <param name="later">Runs something on the window's thread after what runs now. What it runs can throw what a product throws, so it is guarded there.</param>
        /// <param name="log">Takes a line for a message that nobody takes.</param>
        /// <param name="width">The inside of the window in logical pixels.</param>
        /// <param name="height">The same, its height.</param>
        /// <param name="settings">The user's choices as they were kept.</param>
        /// <param name="parts">The widths and the pane's side as they were kept.</param>
        /// <param name="keep">Keeps them.</param>
        /// <param name="theme">Gives the message of the look, <see cref="WebMessages.Theme"/>, for the user's choices and the colours round the window as they are now.</param>
        /// <param name="change">Changes the kept choices: it gets what is kept now, so another window's choice stays.</param>
        /// <param name="product">The product's name, for Settings.</param>
        /// <param name="version">Its version, for Settings.</param>
        /// <param name="separators">The user's separators.</param>
        /// <param name="font">A TrueType font's file, which the drawings are measured in.</param>
        /// <param name="places">The window's own buttons; null for none.</param>
        /// <param name="clipboard">The window's clipboard for paste, or null when unavailable.</param>
        /// <exception cref="ArgumentNullException">A required argument is null.</exception>
        public WindowTalk(Action<string> send, Action<Action> later, IModuleLog log, int width, int height, WindowSettings settings, KeptParts parts,
                          Action<Func<KeptParts, KeptParts>> keep, Func<WindowSettings, string> theme,
                          Action<Func<WindowSettings, WindowSettings>> change, string product, string version, NumberFormatInfo separators, byte[] font, FramePlaces places = null,
                          IWindowClipboard clipboard = null)
        {
            if (send == null) throw new ArgumentNullException(nameof(send));
            if (later == null) throw new ArgumentNullException(nameof(later));
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (separators == null) throw new ArgumentNullException(nameof(separators));
            if (font == null) throw new ArgumentNullException(nameof(font));
            _log = log ?? throw new ArgumentNullException(nameof(log));
            // An action that another thread posted while the window closed can still run after its end.
            // And what is said before the first ready would reach the page before its look, where the ready is already on its way.
            _send = message => { if (_ready && !_disposed) send(message); };
            _later = action => later(() => { if (!_disposed) action(); });

            _openPane = settings.SidePaneAtStart;
            _regions = new WindowRegions(width, settings.SidebarAtStart, parts, keep, height);
            // Before the others listen: the page has a width before what is drawn at it.
            _regions.Changed += SendWidths;
            _settings = new SettingsView(_send, settings, _regions, theme, change, product, version);
            places = places ?? new FramePlaces();
            _frame = new WindowFrame(_send, _later, _regions, new FramePlaces(places.Top, places.Menu, () => _settings.Account(places.Account())));
            var face = _font = new TrueTypeFont(font);
            _tables = new TablesView(_frame, _send, _later, separators, clipboard, face);
            _frame.BodyShown += ShowItems;
            _results = new ResultsView(_frame, _send, separators);
            _selections = new PageSelections(_frame, _tables.SessionOf, _send);
            _findings = new FindingsView(_frame, _selections, _send, _later);
            _facts = new FactsView(_frame, _send, face);
            _pane = new PaneView(_frame, _regions, face, _send, _selections, page: false, availableHeight: () => Math.Max(1, _regions.SidePaneHeight - (_frame.TitleActive ? DrawingTools : RowsOverTheDrawing)),
                colouredBars: () => _settings.ColouredBars);
            _settings.RangeChanged += _pane.Changed;
            _page = new PaneView(_frame, _regions, face, _send, _selections, page: true,
                availableHeight: () => Math.Max(1, _regions.PageHeight - WindowSizes.StatusLineHeight - DrawingTools));
            _regions.Changed += Draw;
        }

        /// <summary>Follows the host's project list for the life of the window.</summary>
        public void Follow(WindowProjects projects, IWindowHost host)
        {
            if (_disposed) return;
            if (_projects != null) throw new InvalidOperationException();
            _projects = new ProjectsView(projects, host, this, _frame, _tables, _later, _log);
            _projects.Places.ClosingEnded += () => ClosingEnded?.Invoke();
            _projects.Places.Begin();
        }

        /// <summary>The user has decided about closing, of one project or of all, or a save failed.</summary>
        public event Action ClosingEnded;

        /// <summary>The host opens a separate window and connects this live tab to its own page.</summary>
        public event Action<DetachedTab> Detaching;

        /// <summary>Starts closing all projects if the page and the list are ready.</summary>
        public bool CloseAll(Action<bool> ended)
        {
            if (_disposed || !_ready || _projects == null) return false;
            _projects.Places.CloseAll(ended);
            return true;
        }

        internal string CurrentTableName => _selections.CurrentTableName;

        /// <summary>Reads changes in open workbooks when the window comes to the front.</summary>
        public void ComeBack()
        {
            if (!_disposed) _projects?.Places.ComeBack();
        }

        /// <summary>The product's button was pressed in the spreadsheet program: the project of the workbook in front there is shown, or why it cannot be.</summary>
        public void Pressed()
        {
            if (!_disposed) _projects?.Places.Pressed();
        }

        /// <summary>Adds an open project. The first one is shown.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="project"/> is null.</exception>
        /// <exception cref="ArgumentException">It is open already.</exception>
        public void Add(FrameProject project)
        {
            if (_disposed) return;
            _frame.Add(project);
            if (project.Ended != null) _ending.Add(project.Project.Key, project);
            _tables.Follow(project);
            // Not before there is a project: with no tab to show the frame closes the pane.
            if (!_openPane) return;
            _openPane = false;
            _frame.ShowPane(true);
        }

        /// <summary>Shows an open project at its first page, as a press on it in the sidebar; nothing where it is shown already. False where it is not open.</summary>
        public bool Show(string key) => !_disposed && (_projects?.Show(key) ?? _frame.Show(key));

        /// <summary>Takes a project out. Whoever made it closes it after this. False where it is not open.</summary>
        public bool Remove(string key)
        {
            if (_disposed) return false;
            _tables.Remove(key);
            if (!_frame.Remove(key)) return false;
            if (_ending.TryGetValue(key, out var project))
            {
                _ending.Remove(key);
                End(project);
            }
            return true;
        }

        private void End(FrameProject project)
        {
            try { project.Ended(); }
            catch (Exception error) { _log.Error("Could not end pages for " + project.Project.Name + ".", error); }
        }

        /// <summary>The inside of the window in logical pixels, when it changes. Never while the window is minimized: it has none then.</summary>
        /// <param name="width">Its width.</param>
        /// <param name="height">Its height.</param>
        /// <param name="moving">Whether the user is dragging the window's edge: the page gets the widths alone. It is told once more at the end.</param>
        public void Resize(int width, int height, bool moving = false)
        {
            if (_disposed) return;
            Size(() => _regions.Resize(width, height), moving);
        }

        private void Size(Action change, bool moving)
        {
            _sizing = true;
            try { change(); }
            finally { _sizing = false; }
            // The last moving width can be repeated without a Changed event.
            if (!moving) Draw();
        }

        private void Draw()
        {
            if (_sizing) return;
            _pane.Changed();
            _page.Changed();
        }

        /// <summary>Office's or Windows' colours may have changed: sends the look alone, when it is another one.</summary>
        public void LookAgain()
        {
            if (!_disposed) _settings.LookAgain();
        }

        /// <summary>The title bar's buttons as the page draws them, when one of the four may be another. Not before the page has the title bar.</summary>
        /// <param name="over">The button under the pointer, <c>minimize</c>, <c>maximize</c> or <c>close</c>, or an empty text.</param>
        /// <param name="held">Whether that button is held down.</param>
        /// <param name="active">Whether the window is in front.</param>
        /// <param name="maximized">Whether it is maximized.</param>
        public void Caption(string over, bool held, bool active, bool maximized)
        {
            string text = WebMessages.CaptionText(over, held, active, maximized);
            if (_disposed || text == _caption) return;
            _caption = text;
            _send(text);
        }

        /// <summary>The page is gone: nothing is sent until the next one is ready, which asks for all.</summary>
        public void Gone() => _ready = false;

        private void ShowItems(FrameProject owner, string page, mbi.window.pages.PageData data)
        {
            if (data is mbi.window.pages.ItemListBody items && page == _frame.PageId)
                _send(ItemListView.Message(WindowFrame.PlaceOf(owner.Project.Key, page), items));
        }

        private void SendWidths() => _send(_regions.Message());

        /// <summary>Takes a message of the page.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="message"/> is null.</exception>
        /// <exception cref="PageMessageException">A field is missing or invalid. The next message is taken as before.</exception>
        public void Receive(PageMessage message)
        {
            if (message == null) throw new ArgumentNullException(nameof(message));
            if (_disposed) return;
            if (message.Name == WebMessages.Press && message.Has("rowKey") && message.Flag("rowKey"))
            {
                _frame.PressRow(message, _selections.RowBlocked).Log(message, _log.Info);
                return;
            }
            if (message.Name == WebMessages.ItemCommand)
            {
                if (_ready && _frame.BringUpToDate() && _frame.PageBody is mbi.window.pages.ItemListBody items
                    && message.Text("page") == WindowFrame.PlaceOf(_frame.ProjectKey, _frame.PageId))
                {
                    string problem = items.Apply(message.Text("command"), message.Text("key"), message.Text);
                    if (!string.IsNullOrEmpty(problem))
                        _send(WebMessages.Message(WebMessages.ItemList).Add("page", message.Text("page")).Add("error", problem).ToString());
                }
                return;
            }
            if (message.Name == WebMessages.Ready) Ready();
            else if (message.Name == WebMessages.Detach)
            {
                var open = Detaching;
                if (_ready && open != null)
                    _frame.Detach(message, (project, id) => new DetachedTab(_frame, project, id, _later, _settings, _selections, _font), open);
            }
            else if (message.Name == WebMessages.Drag) Size(() => _regions.Drag(message), message.Text("state") == "moving");
            else
            {
                if (message.Name == WebMessages.Select && _frame.BringUpToDate()) _selections.Select(message);
                FrameAnswer answer = _frame.Receive(message);
                if (answer == FrameAnswer.NotMine) answer = _settings.Receive(message);
                if (answer == FrameAnswer.NotMine) answer = _findings.Receive(message);
                if (answer == FrameAnswer.NotMine) answer = _pane.Receive(message);
                if (answer == FrameAnswer.NotMine) answer = _page.Receive(message);
                if (answer == FrameAnswer.NotMine) answer = _results.Receive(message);
                if (answer == FrameAnswer.NotMine) answer = _tables.Receive(message);
                answer.Log(message, _log.Info);
            }
        }

        // The page has lost everything. Its colours and its places first, then what is drawn in them.
        private void Ready()
        {
            _ready = true;
            _settings.Ready();
            SendWidths();
            if (_caption != null) _send(_caption);
            _tables.Ready();
            _results.Ready();
            _findings.Ready();
            _facts.Ready();
            _pane.Ready();
            _page.Ready();
            _frame.Ready();
        }

        /// <summary>Lets go of everything, and does nothing from then on. It disposes no project.</summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _projects?.Places.Dispose();
            _regions.Changed -= SendWidths;
            _regions.Changed -= Draw;
            _findings.Dispose();
            _facts.Dispose();
            _pane.Dispose();
            _page.Dispose();
            _selections.Dispose();
            _results.Dispose();
            _tables.Dispose();
            _frame.BodyShown -= ShowItems;
            _frame.Dispose();
            foreach (var project in _ending.Values) End(project);
            _ending.Clear();
        }
    }
}
