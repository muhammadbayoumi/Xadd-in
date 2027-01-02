using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.platform.validation;
using mbi.project.file;
using mbi.window.core;
using mbi.window.pages;

namespace mbi.excelrun
{
    /// <summary>
    /// The project's side of the web window, without a window: the same list of projects, and the same Save and Open in Excel, that a press there comes to
    /// (<see cref="ProjectPlaces"/>). What the user would see is the banners and the state.
    /// </summary>
    internal sealed class Desk : IProjectWindow, IDisposable
    {
        private readonly ConcurrentQueue<Action> _posted = new ConcurrentQueue<Action>();
        private readonly Projects _projects;
        private readonly ProjectPlaces _places;
        private readonly Action _mustLive;

        /// <param name="program">Excel's workbooks; null for a desk with no Excel.</param>
        /// <param name="mustLive">Throws where Excel has ended; null for none.</param>
        internal Desk(AddIn addin, ISpreadsheet program, string recovery, Action mustLive) : this(addin.Product, addin.Hasher, addin.Scheduler, addin.Log, program, recovery, mustLive) { }

        /// <summary>The same without the add-in, for the tests in CI, where it cannot be built.</summary>
        internal Desk(IProduct product, IContentHasher hasher, IValidationScheduler scheduler, IModuleLog log, ISpreadsheet program, string recovery, Action mustLive)
        {
            _mustLive = mustLive ?? (() => { });
            _projects = new Projects(new[] { product }, new ProjectFiles(), hasher, scheduler, log, () => DateTimeOffset.Now, ShellContextValidation.Debounce,
                                     recovery == null ? null : new RecoveryFolder(recovery, log));
            _places = new ProjectPlaces(_projects, this, program);
        }

        internal Projects Projects => _projects;

        /// <summary>The names that the next questions for a file get.</summary>
        internal readonly Queue<string> Names = new Queue<string>();

        internal ProjectActions Open(string path)
        {
            Task<ProjectOpened> opening = _projects.OpenAsync(path);
            Until(() => opening.IsCompleted, 60, "opening " + Path.GetFileName(path));
            if (opening.Result.Project == null) throw new StopException(Path.GetFileName(path) + " did not open as a project: " + opening.Result.Reason);
            ProjectActions one = null;
            Until(() => (one = _places.All.FirstOrDefault(a => a.Project == opening.Result.Project)) != null, 20, "the list");
            return one;
        }

        /// <summary>Presses one of its buttons, and waits until its work has ended and what it says stands still. Gives what the user reads then.</summary>
        internal string Press(ProjectActions project, PageAction button)
        {
            var slot = new ButtonSlot(ButtonScope.PerProduct, button.Id, null, button.Action);
            if (!slot.Press()) return "The button " + button.Label + " is off: " + (slot.ReasonText ?? slot.Reason.ToString()) + " " + Says(project);
            string said = null;
            var still = Stopwatch.StartNew();
            Until(() =>
            {
                string now = Says(project);
                if (now != said || slot.Running?.IsRunning == true || project.Project.IsSaving) { said = now; still.Restart(); }
                return still.Elapsed.TotalSeconds > 1.5;
            }, 120, button.Label);
            return said;
        }

        internal static string Says(ProjectActions project) =>
            project.State.Text + (project.Banners.Count == 0 ? "" : ". " + string.Join(" / ", project.Banners.Select(b => b.Text)));

        internal void Change(OpenProject project, Action<EditBatch> gesture)
        {
            var batch = new EditBatch("A change");
            gesture(batch);
            EditTicket ticket = project.Edits.Submit(batch);
            if (ticket.Status != EditStatus.Written) throw new StopException("A change in the project was refused: " + ticket.Refusal + " " + ticket.Detail);
            Pump(0.3);
        }

        internal void Pump(double seconds)
        {
            var clock = Stopwatch.StartNew();
            do { Turn(); } while (clock.Elapsed.TotalSeconds < seconds);
        }

        private void Until(Func<bool> done, int seconds, string what)
        {
            var clock = Stopwatch.StartNew();
            while (!done())
            {
                if (clock.Elapsed.TotalSeconds > seconds) throw new StopException("Nothing came of " + what + " within " + seconds + " seconds.");
                Turn();
            }
        }

        private void Turn()
        {
            _mustLive();
            Application.DoEvents();
            while (_posted.TryDequeue(out Action act)) act();
            Thread.Sleep(10);
        }

        // No page is shown here, so no table is the one in front of the user.
        string IProjectWindow.CurrentTableName(OpenProject project) => null;

        bool IProjectWindow.IsTyping(OpenProject project) => false;
        void IProjectWindow.EndTyping(OpenProject project, Action<string> ended) => ended(null);
        void IProjectWindow.GoToTyping(OpenProject project) { }
        void IProjectWindow.AskWhere(OpenProject project, Action<string, bool> chosen) => chosen(Names.Count == 0 ? null : Names.Dequeue(), false);
        void IProjectWindow.AskWhatToOpen(Action<string> chosen) => chosen(null);
        void IProjectWindow.Ask(ClosingQuestion question, Action<ClosingAnswer> answered) => answered(ClosingAnswer.DontSave);
        void IProjectWindow.Confirm(ConfirmRequest question, Action<bool> answered) => answered(false);
        void IProjectWindow.Show(OpenProject project) { }
        void IProjectWindow.Minimize() { }
        void IProjectWindow.ShowProjects() { }
        void IProjectWindow.Post(Action action) => _posted.Enqueue(action);

        public void Dispose()
        {
            _places.Dispose();
            _projects.Dispose();
        }
    }
}
