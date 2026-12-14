using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace mbi.window.core
{
    /// <summary>
    /// What a button does, and how: the one model the owner chose on 2026-12-10 (#262, option B; #306,
    /// issuecomment-7575978973). A place holds one, or none while the button's use is not decided yet. Beside its job
    /// and the condition that says whether the job can act now, it carries what the shell design's ActionDescriptor
    /// added (docs/stationx/design-shell.md 6.3):
    /// <list type="bullet">
    /// <item><description>the words that say why the job cannot act now, for the button's tooltip and its accessible description;</description></item>
    /// <item><description>an emphasis;</description></item>
    /// <item><description>a confirm text, which the window asks before the job runs;</description></item>
    /// <item><description>a shortcut;</description></item>
    /// <item><description>in place of a job, work that runs in the background, with progress and Cancel.</description></item>
    /// </list>
    /// A job runs at once, on the window's thread. Work that waits is not a job: the window would take it as done at its
    /// first wait, and a failure after the wait would end the process or be lost, out of the press's reach. Such work is
    /// background work: it starts on the window's thread and returns its task, and its long part leaves the thread
    /// through the host's background runner (design-shell 12), never a thread of the core's own (guard G13). Two checks
    /// keep it out of a job. A job that returns a task (an async lambda, a lambda or a method that returns one, or a
    /// variable of that type) fails the build. A job that is itself async (an async void method given by name, or an
    /// async lambda kept in a variable) is refused when the action is made. Neither check sees into a lambda that is not
    /// async, so two shapes pass both and stay review rules, as G13 leaves an async lambda handed over as an action: a
    /// lambda kept in an <see cref="Action"/> variable that calls work returning a task, and a lambda that calls an async
    /// void method (G13 refuses those methods under platform/ and modules/). What an action does never changes: a
    /// product changes a per-product place by putting another action in it.
    /// <para>
    /// An action keeps the last run of its work, as the shell design keeps an action's running state (design-shell 5.4).
    /// So its work runs once at a time wherever the action is put: in two places at once, or put back in a place while it
    /// still runs. The run is set and read on the window's UI thread, as the places are. It belongs to this object, not
    /// to what the object does: an action built again from the same data starts with no run. So whoever builds the
    /// actions, as part 6 builds a page's from data, keeps the object while its work may run.
    /// </para>
    /// </summary>
    public sealed class ButtonAction
    {
        // The words of both refusals of a job that waits: the build's, and the one of a job that is an async method.
        internal const string WorkThatWaits = "A job runs at once on the window's thread. Work that awaits, or returns a "
            + "task, is background work: give it a token and a progress reporter, and return its task.";

        private readonly Action _run;
        private readonly Func<CancellationToken, IProgress<double>, Task> _work;
        private readonly Func<bool> _canRun;
        private readonly Func<string> _whyNot;
        private ButtonRun _lastRun;

        /// <summary>An action whose job runs at once, on the window's thread.</summary>
        /// <param name="run">The job.</param>
        /// <param name="canRun">Whether the job can act now, or null when it always can.</param>
        /// <param name="whyNot">
        /// The words that say why it cannot act now, asked only while it cannot, or null to leave them to the window.
        /// Words that are empty or only white space count as none.
        /// </param>
        /// <param name="emphasis">How strongly the window draws the button.</param>
        /// <param name="confirmText">The question the window asks before the job runs, or null where it runs at once.</param>
        /// <param name="shortcut">The key that presses the button, or null.</param>
        /// <exception cref="ArgumentNullException"><paramref name="run"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="run"/> is an async method, <paramref name="whyNot"/> is given without a condition, or
        /// <paramref name="confirmText"/> is empty or only white space.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="emphasis"/> is not one of the three.</exception>
        public ButtonAction(Action run, Func<bool> canRun = null, Func<string> whyNot = null,
            ButtonEmphasis emphasis = ButtonEmphasis.Secondary, string confirmText = null, ButtonShortcut shortcut = null)
            : this(RequireJob(run, nameof(run)), null, canRun, whyNot, emphasis, confirmText, shortcut)
        {
        }

        /// <summary>
        /// Refuses, when the code is built, a job that returns a task: an async lambda, or a call to work that returns a
        /// task. The window would take it as done at its first wait, and a failure after the wait would end the process or
        /// be lost. Give it as background work, which takes a token and a progress reporter and returns its task. A job
        /// that does nothing but throw is refused here too, since the compiler prefers a delegate that returns a value.
        /// </summary>
        /// <param name="run">The job that returns a task.</param>
        /// <param name="canRun">Whether it can act now.</param>
        /// <param name="whyNot">The words that say why it cannot act now.</param>
        /// <param name="emphasis">How strongly the window draws the button.</param>
        /// <param name="confirmText">The question the window asks first.</param>
        /// <param name="shortcut">The key that presses the button.</param>
        /// <exception cref="ArgumentException">Always, where code reaches it without the compiler.</exception>
        [Obsolete(WorkThatWaits, true)]
        public ButtonAction(Func<Task> run, Func<bool> canRun = null, Func<string> whyNot = null,
            ButtonEmphasis emphasis = ButtonEmphasis.Secondary, string confirmText = null, ButtonShortcut shortcut = null)
            : this(RefuseWorkThatWaits(nameof(run)), null, canRun, whyNot, emphasis, confirmText, shortcut)
        {
        }

        /// <summary>An action whose work runs in the background, with progress and Cancel.</summary>
        /// <param name="work">
        /// The work. It starts on the window's thread and returns its task. It stops when its token is cancelled, and it
        /// reports how far it has gone as a fraction from 0 to 1.
        /// </param>
        /// <param name="canRun">Whether the work can start now, or null when it always can.</param>
        /// <param name="whyNot">
        /// The words that say why it cannot start now, asked only while it cannot, or null to leave them to the window.
        /// Words that are empty or only white space count as none.
        /// </param>
        /// <param name="emphasis">How strongly the window draws the button.</param>
        /// <param name="confirmText">The question the window asks before the work starts, or null where it starts at once.</param>
        /// <param name="shortcut">The key that presses the button, or null.</param>
        /// <exception cref="ArgumentNullException"><paramref name="work"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="whyNot"/> is given without a condition, or <paramref name="confirmText"/> is empty or only white
        /// space.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="emphasis"/> is not one of the three.</exception>
        public ButtonAction(Func<CancellationToken, IProgress<double>, Task> work, Func<bool> canRun = null, Func<string> whyNot = null,
            ButtonEmphasis emphasis = ButtonEmphasis.Secondary, string confirmText = null, ButtonShortcut shortcut = null)
            : this(null, work ?? throw new ArgumentNullException(nameof(work)), canRun, whyNot, emphasis, confirmText, shortcut)
        {
        }

        private ButtonAction(Action run, Func<CancellationToken, IProgress<double>, Task> work, Func<bool> canRun,
            Func<string> whyNot, ButtonEmphasis emphasis, string confirmText, ButtonShortcut shortcut)
        {
            if (whyNot != null && canRun == null)
                throw new ArgumentException("Words that say why a job cannot act need the condition that says so.", nameof(whyNot));
            if (emphasis != ButtonEmphasis.Secondary && emphasis != ButtonEmphasis.Primary && emphasis != ButtonEmphasis.Destructive)
                throw new ArgumentOutOfRangeException(nameof(emphasis), emphasis, "An emphasis is secondary, primary or destructive.");
            // Null is the one way to say a job runs without asking, so a blank question is refused where it is given.
            if (confirmText != null && string.IsNullOrWhiteSpace(confirmText))
                throw new ArgumentException("A confirm text is a question, or null where the job runs at once.", nameof(confirmText));
            _run = run;
            _work = work;
            _canRun = canRun;
            _whyNot = whyNot;
            Emphasis = emphasis;
            ConfirmText = confirmText;
            Shortcut = shortcut;
        }

        /// <summary>How strongly the window draws the button.</summary>
        public ButtonEmphasis Emphasis { get; }

        /// <summary>The question the window asks before the job runs, or null where it runs at once.</summary>
        public string ConfirmText { get; }

        /// <summary>The key that presses the button, or null.</summary>
        public ButtonShortcut Shortcut { get; }

        /// <summary>Whether pressing starts work in the background, rather than a job that runs at once.</summary>
        public bool RunsInBackground
        {
            get { return _work != null; }
        }

        internal bool CanRun()
        {
            return _canRun == null || _canRun();
        }

        // The last run of the work, running or ended, or null before the work's first start.
        internal ButtonRun LastRun
        {
            get { return _lastRun; }
        }

        internal bool IsRunning
        {
            get { return _lastRun != null && _lastRun.IsRunning; }
        }

        internal string WhyNot()
        {
            // Null is the one way to say there are no words, so blank words are read as none.
            string words = _whyNot == null ? null : _whyNot();
            return string.IsNullOrWhiteSpace(words) ? null : words;
        }

        internal void Run()
        {
            _run();
        }

        internal void Start()
        {
            // Work that throws, or returns no task, leaves the last run as it was.
            _lastRun = ButtonRun.Start(_work);
        }

        // A job given as a delegate: a place's job as well as an action's.
        internal static Action RequireJob(Action run, string name)
        {
            if (run == null)
                throw new ArgumentNullException(name);
            // An async lambda or method given as a job is async void, which the build cannot refuse when it comes as a
            // method's name or in a variable. The compiler marks every async method with this attribute.
            foreach (Delegate job in run.GetInvocationList())
            {
                if (job.Method.IsDefined(typeof(AsyncStateMachineAttribute), false))
                    throw new ArgumentException(WorkThatWaits, name);
            }
            return run;
        }

        internal static Action RefuseWorkThatWaits(string name)
        {
            throw new ArgumentException(WorkThatWaits, name);
        }
    }
}
