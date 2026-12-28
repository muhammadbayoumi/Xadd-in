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
            frame.Follow(Places);
            Sync();
        }

        internal ProjectPlaces Places { get; }

        private void Sync() => Sync(null);

        private void Sync(string show)
        {
            var all = Places.All;
            foreach (var gone in added.Keys.Where(p => !all.Any(a => a.Project == p)).ToList())
            {
                bool shown = added[gone];
                added.Remove(gone);
                if (shown) talk.Remove(gone.Key);
            }
            foreach (var actions in all)
            {
                var project = actions.Project;
                if (added.TryGetValue(project, out bool shown) && (shown || show != project.Key)) continue;
                FrameProject item;
                try { item = source.Make(project); }
                catch (Exception error)
                {
                    added[project] = false;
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

        public bool IsTyping(OpenProject project) => tables.IsTyping(project.Key);
        public void EndTyping(OpenProject project, Action<string> ended) => tables.Finish(project.Key, ended);
        public void AskWhere(OpenProject project, Action<string, bool> chosen) =>
            later(() => host.AskWhere(project.Name, project.Path, chosen));
        public void AskWhatToOpen(Action<string> chosen) => later(() => host.AskWhatToOpen(chosen));
        public void Minimize() => later(host.Minimize);
        public void Post(Action action) => later(action);
        public void Show(OpenProject project) => Show(project.Key);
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
