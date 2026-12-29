using System;
using mbi.platform.drawing.pdf;
using mbi.window.core;
using mbi.window.pages;

namespace mbi.window.web
{
    // A document frame and a window displaying just one tab share the same body renderers.
    internal abstract class TabSource
    {
        internal abstract string ProjectKey { get; }
        internal abstract string TabId { get; }
        internal abstract bool Shows(string tab);
        internal abstract bool BringUpToDate();
        internal abstract event Action<FrameProject, string, PageData> BodyShown;
        internal abstract event Action Settled;
        internal virtual string PageId => null;
        internal virtual PageData PageBody => null;
        internal virtual bool PageDue => false;
    }

    /// <summary>A live view of one project tab. The original window still owns and edits the project.</summary>
    public sealed class DetachedTab : IDisposable
    {
        private readonly Feed feed;
        private readonly SettingsView settings;
        private readonly PaneView drawing;
        private readonly FindingsView findings;
        private readonly FactsView facts;
        private readonly WindowRegions regions;
        private Action<string> deliver;
        private int height;
        private bool ready;

        internal DetachedTab(FrameProject project, string tab, Action<Action> later, SettingsView settings,
                             PageSelections selections, TrueTypeFont font)
        {
            this.settings = settings;
            feed = new Feed(project, tab, later, Dispose);
            Title = project.Title() + " / " + feed.Name;
            regions = new WindowRegions(WindowSizes.MinimumWidth, false, KeptParts.Install, _ => { });
            regions.Change(share => share.OpenFullPane());
            findings = new FindingsView(feed, selections, Send, later);
            facts = new FactsView(feed, Send, font);
            drawing = new PaneView(feed, regions, font, Send, selections, page: false, availableHeight: () => Math.Max(1, height - WindowTalk.DrawingTools),
                colouredBars: () => settings.ColouredBars);
            settings.ThemeChanged += Send;
            settings.RangeChanged += drawing.Changed;
        }

        /// <summary>Project name and tab caption for the native title bar.</summary>
        public string Title { get; }
        /// <summary>True after the owner or the user has closed this view.</summary>
        public bool IsClosed { get; private set; }
        /// <summary>The owner closed this view, or the tab is no longer available.</summary>
        public event Action Closed;
        /// <summary>The user followed a link to this tab in the main window.</summary>
        public event Action Activated;
        internal void Activate() => Activated?.Invoke();

        /// <summary>Attaches the new window's own page before it becomes ready.</summary>
        public void Connect(Action<string> send, int width, int height)
        {
            if (IsClosed || deliver != null) throw new InvalidOperationException();
            deliver = send ?? throw new ArgumentNullException(nameof(send));
            Resize(width, height);
        }

        private void Send(string message)
        {
            if (ready && !IsClosed) deliver(message);
        }

        /// <summary>Sets the actual client size in logical pixels.</summary>
        public void Resize(int width, int height)
        {
            if (IsClosed || width <= 0 || height <= 0) return;
            this.height = height;
            regions.Resize(width);
            if (!ready) return;
            Send(regions.Message());
            drawing.Changed();
        }

        /// <summary>Only this pane's interactions are routed to the project. The child has no project or file commands.</summary>
        public void Receive(PageMessage message)
        {
            if (message == null) throw new ArgumentNullException(nameof(message));
            if (IsClosed || deliver == null) return;
            if (message.Name == WebMessages.Ready)
            {
                ready = true;
                Send(settings.CurrentTheme);
                Send(regions.Message());
                Send(WebMessages.Message(WebMessages.Standalone).Add("project", feed.ProjectKey)
                    .Add("tab", feed.TabId).Add("title", feed.Name).ToString());
                drawing.Ready();
                findings.Ready();
                facts.Ready();
                feed.Ready();
                return;
            }
            if (!ready || (message.Name != WebMessages.Choose && message.Name != WebMessages.Picked)) return;
            if (message.Text("tab") != feed.TabId || message.Text("project") != feed.ProjectKey) return;
            if (findings.Receive(message) == FrameAnswer.NotMine) drawing.Receive(message);
        }

        /// <summary>Stops listening to the project without closing it.</summary>
        public void Dispose()
        {
            if (IsClosed) return;
            IsClosed = true;
            settings.ThemeChanged -= Send;
            settings.RangeChanged -= drawing.Changed;
            feed.Dispose();
            findings.Dispose();
            facts.Dispose();
            drawing.Dispose();
            deliver = null;
            Activated = null;
            var close = Closed;
            Closed = null;
            close?.Invoke();
        }

        private sealed class Feed : TabSource, IDisposable
        {
            private readonly FrameProject owner;
            private readonly Action<Action> later;
            private readonly Action close;
            private bool dirty, closed, started, valid;

            internal Feed(FrameProject owner, string tab, Action<Action> later, Action close)
            {
                this.owner = owner;
                this.later = later;
                this.close = close;
                TabId = tab;
                Name = owner.Pages.Content.Tab(tab).Title;
                owner.Pages.ContentChanged += Changed;
                owner.Pages.BodyChanged += ChangeBody;
            }

            internal string Name { get; }
            internal override string ProjectKey => owner.Project.Key;
            internal override string TabId { get; }
            internal override event Action<FrameProject, string, PageData> BodyShown;
            internal override event Action Settled;
            internal override bool Shows(string tab) => !closed && valid && tab == TabId;
            internal void Ready() { started = true; Changed(); }
            private void ChangeBody(string id)
            {
                if (id == TabId) Changed();
            }

            private void Changed()
            {
                if (closed || dirty || !started) return;
                dirty = true;
                later(() => BringUpToDate());
            }

            internal override bool BringUpToDate()
            {
                if (!dirty || closed) return !closed && valid;
                dirty = false;
                valid = false;
                if (owner.Pages.Content.Tab(TabId)?.IsActive != true)
                {
                    close();
                    return false;
                }
                var body = owner.Pages.Body(TabId);
                if (closed) return false;
                valid = body != null;
                Settled?.Invoke();
                if (valid) BodyShown?.Invoke(owner, TabId, body);
                return valid;
            }

            public void Dispose()
            {
                closed = true;
                owner.Pages.ContentChanged -= Changed;
                owner.Pages.BodyChanged -= ChangeBody;
            }
        }
    }
}
