using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.window.core;
using mbi.window.pages;

namespace mbi.window.web
{
    internal sealed class ProjectsView : IProjectWindow
    {
        private readonly WindowProjects source;
        private readonly IWindowHost host;
        private readonly WindowTalk talk;
        private readonly WindowFrame frame;
        private readonly TablesView tables;
        private readonly Action<Action> later;
        private readonly IModuleLog log;
        // A failed factory stays here too, so ordinary changes do not keep retrying it.
        private readonly Dictionary<OpenProject, bool> added = new Dictionary<OpenProject, bool>();

        internal ProjectsView(WindowProjects source, IWindowHost host, WindowTalk talk, WindowFrame frame,
                              TablesView tables, Action<Action> later, IModuleLog log)
        {
            this.source = source ?? throw new ArgumentNullException(nameof(source));
            this.host = host ?? throw new ArgumentNullException(nameof(host));
            this.talk = talk;
            this.frame = frame;
            this.tables = tables;
            this.later = later;
            this.log = log;
            Places = new ProjectPlaces(source.Projects, this, source.Program);
            Places.Changed += Sync;
            tables.TypingChanged += frame.Changed;
            frame.Follow(Places, source.Welcome?.Invoke(Places));
            Sync();
        }

        internal ProjectPlaces Places { get; }

        private void Sync() => Sync(null);

        private void Sync(string show)
        {
            var all = Places.All;
            foreach (var gone in added.Keys.Where(p => !all.Any(a => a.Project == p)).ToList())
            {
                // What ends with a project can come back here, and take the next one out before this does.
                if (!added.TryGetValue(gone, out bool shown)) continue;
                added.Remove(gone);
                if (shown) talk.Remove(gone.Key);
            }
            foreach (var actions in all)
            {
                var project = actions.Project;
                if (added.TryGetValue(project, out bool shown) && (shown || show != project.Key)) continue;
                added[project] = false;
                FrameProject item;
                try { item = source.Make(project) ?? throw new InvalidOperationException("The factory gave no pages."); }
                catch (Exception error)
                {
                    log.Error("Could not make pages for " + project.Name + ".", error);
                    continue;
                }
                item.Title = () => actions.Title;
                added[project] = true;
                talk.Add(item);
            }
        }

        internal bool Show(string key)
        {
            // The list's change may still be waiting for the window's thread.
            var project = source.Projects.All.FirstOrDefault(p => p.Key == key);
            Places.Of(project);
            Sync(key);
            return frame.Show(key);
        }

        public string CurrentTableName(OpenProject project) => frame.ProjectKey == project.Key ? talk.CurrentTableName : null;
        public bool IsTyping(OpenProject project) => tables.IsTyping(project.Key);
        public void EndTyping(OpenProject project, Action<string> ended) => tables.Finish(project.Key, ended);
        // The frame cannot refresh the target page while it is handling the press.
        public void GoToTyping(OpenProject project) => later(() =>
        {
            if (source.Projects.All.Contains(project) && tables.GoToTyping(project)) host.ComeInSight();
        });

        public void AskWhere(OpenProject project, Action<string, bool> chosen) =>
            later(() =>
            {
                // The save waits for its answer, so a dialog that fails is one that was cancelled.
                try { host.AskWhere(project.Name, project.Path, chosen); }
                catch
                {
                    chosen(null, false);
                    throw;
                }
            });
        public void AskWhatToOpen(Action<string> chosen) => later(() => host.AskWhatToOpen(chosen));
        public void Minimize() => later(host.Minimize);
        public void Post(Action action) => later(action);
        // What it has to say is on its page, which an expanded pane can hide.
        public void Show(OpenProject project)
        {
            if (frame.ProjectKey == project.Key) frame.Open(project.Key, frame.PageId);
            else Show(project.Key);
        }
        public void ShowProjects() => frame.Open("", WindowFrame.ProjectsPage);

        public void Ask(ClosingQuestion question, Action<ClosingAnswer> answered)
        {
            frame.Ask(new WindowQuestion(question.Title, question.Message, question.Cancel, question.DontSave, question.Save,
                answer => answered(answer == CardAnswer.Action ? ClosingAnswer.Save :
                    answer == CardAnswer.Second ? ClosingAnswer.DontSave : ClosingAnswer.Cancel)));
            later(host.ComeInSight);
        }

        public void Confirm(ConfirmRequest question, Action<bool> answered) =>
            frame.Ask(new WindowQuestion(question.Title, question.Message, "Cancel", null, question.Label,
                answer => answered(answer == CardAnswer.Action)));
    }
}
