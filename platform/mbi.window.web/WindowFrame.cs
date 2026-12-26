using System;
using System.Collections.Generic;
using System.Linq;
using mbi.window.core;
using mbi.window.pages;

namespace mbi.window.web
{
    /// <summary>
    /// Tracks the frame on the window's thread. The caller supplies WebWindow.Post with ModuleGuard.Run
    /// inside the posted callback, so errors reading product bodies stay inside the guard.
    /// The caller owns the projects and their pages.
    /// </summary>
    internal sealed class WindowFrame : IDisposable
    {
        private readonly Action<string> send;
        private readonly Action<Action> later;
        private readonly FrameText text = new FrameText();
        private readonly List<FrameProject> projects = new List<FrameProject>();
        private readonly Dictionary<FrameProject, Action> detach = new Dictionary<FrameProject, Action>();
        private FrameProject current;
        private string page, tab, chosen, last;
        private PageData pageBody;
        private bool pane, stalePage, staleTab, pending, disposed;

        internal WindowFrame(Action<string> send, Action<Action> later)
        {
            this.send = send ?? throw new ArgumentNullException(nameof(send));
            this.later = later ?? throw new ArgumentNullException(nameof(later));
        }

        internal event Action<FrameProject, string, PageData> BodyShown;

        internal void Add(FrameProject project)
        {
            if (disposed) return;
            if (project == null) throw new ArgumentNullException(nameof(project));
            if (Find(project.Project.Key) != null)
                throw new ArgumentException("The project is already open.", nameof(project));

            projects.Add(project);
            Listen(project);
            if (current == null) Select(project, FirstPage(project));
            Changed();
        }

        internal bool Remove(string key)
        {
            var project = Find(key);
            if (project == null) return false;
            detach[project]();
            detach.Remove(project);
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
            if (current != project) staleTab = true;
            if (current != project || page != id) stalePage = true;
            current = project;
            page = id;
        }

        internal bool Open(string project, string page)
        {
            var target = Find(project);
            if (target?.Pages.Content.Page(page) == null) return false;
            Select(target, page);
            Changed();
            return true;
        }

        private bool Active(string id) => id != null && current?.Pages.Content.Tab(id)?.IsActive == true;

        internal bool ShowTab(string tab)
        {
            if (!Active(tab)) return false;
            chosen = tab;
            return ShowPane(true);
        }

        internal bool ShowPane(bool open)
        {
            if (disposed) return false;
            pane = open;
            if (!pane) tab = null;
            Changed();
            return true;
        }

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

            void Going(PagePlace place)
            {
                if (current != project) return;
                string id = place.PageOrTabId;
                if (!Open(project.Project.Key, id)) ShowTab(id);
            }

            pages.ContentChanged += ContentChanged;
            pages.StatusChanged += Changed;
            pages.BodyChanged += BodyChanged;
            pages.Going += Going;
            detach.Add(project, () =>
            {
                pages.ContentChanged -= ContentChanged;
                pages.StatusChanged -= Changed;
                pages.BodyChanged -= BodyChanged;
                pages.Going -= Going;
            });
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
            later(Refresh);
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

            if (!Active(chosen)) chosen = null;
            string next = null;
            if (pane && shown != null)
                next = chosen ?? (Active(shown.OpensWithTab) ? shown.OpensWithTab :
                    content.Tabs.FirstOrDefault(t => t.IsActive)?.Id);
            if (next != tab) staleTab = true;
            tab = next;
            return shown;
        }

        private void Refresh()
        {
            pending = false;
            if (disposed) return;

            var shown = Resolve();
            bool content = shown?.State == PageState.Content;
            bool readPage = content && (stalePage || pageBody == null);
            bool readTab = tab != null && staleTab;
            stalePage = staleTab = false;

            if (!content) pageBody = null;
            if (readPage) pageBody = current.Pages.Body(page);
            var tabBody = readTab ? current.Pages.Body(tab) : null;

            string message = text.Write(projects, current, page, tab, pageBody);
            if (message != last)
            {
                send(message);
                last = message;
            }

            if (readPage && !disposed) BodyShown?.Invoke(current, page, pageBody);
            if (readTab && !disposed) BodyShown?.Invoke(current, tab, tabBody);
        }

        /// <summary>Stop listening and cancel any pending refresh.</summary>
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            foreach (var stop in detach.Values) stop();
            detach.Clear();
            projects.Clear();
            current = null;
            pageBody = null;
            BodyShown = null;
        }
    }
}
