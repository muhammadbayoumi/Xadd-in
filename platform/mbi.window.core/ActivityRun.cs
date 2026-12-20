using System;
using System.Threading.Tasks;

namespace mbi.window.core
{
    /// <summary>
    /// One run D5 (the Activity panel) shows: the background work of a button's action while it runs, and
    /// a short record of it once it ends (#456). The window shows a running run's progress and Cancel
    /// through <see cref="Run"/>, and an ended run's <see cref="Outcome"/> and <see cref="Failure"/>.
    /// An ended run keeps only that record, never its <see cref="ButtonRun"/>: the run's token source
    /// keeps every callback the work registered (#342 item 7), so <see cref="Run"/> is null once the
    /// run has ended. An <see cref="ActivityList"/> makes an entry when the window holds a run, and
    /// reads it on the window's UI thread, as the window reads the entry.
    /// </summary>
    public sealed class ActivityRun
    {
        internal ActivityRun(string label, ButtonRun run)
        {
            Label = label;
            Run = run;
            Outcome = RunOutcome.Running;
        }

        /// <summary>The product's words for the work, such as its action's label.</summary>
        public string Label { get; }

        /// <summary>
        /// The run while it runs, which carries its progress and its Cancel, or null once the run has
        /// ended: so the list keeps no ended run's token source.
        /// </summary>
        public ButtonRun Run { get; private set; }

        /// <summary>
        /// How the run ended: done, failed or cancelled. <see cref="RunOutcome.Running"/> while it runs,
        /// as the list last read it.
        /// </summary>
        public RunOutcome Outcome { get; private set; }

        /// <summary>
        /// The failure's words once the run failed: the message of the first exception the faulted task
        /// holds, once nested aggregates are flattened; where it holds none, the aggregate's own message.
        /// Null while the run runs, and after a run that did not fail.
        /// </summary>
        public string Failure { get; private set; }

        /// <summary>
        /// What the run made, which D5.3 opens once it is done (RebarX: the sheet it wrote, oxygen#7 buttons.md, D5), or
        /// null where it makes nothing to open. Set by the product when it holds the run.
        /// </summary>
        public PageAction Made { get; set; }

        // The list's number for the run's end, where the list has recorded it ended: the lower the
        // number, the earlier the run ended, wherever it was held. The list drops the lowest first.
        internal int EndNumber { get; private set; }

        // Reads the run's task for ActivityList, which calls this for each run it holds, with the number
        // it gives the run's end. Where the task has completed, this records the outcome and lets the
        // run go. A faulted task's error is read here, which marks it observed, so it never reaches
        // TaskScheduler.UnobservedTaskException unseen (#342 item 10). Says whether the run has just
        // ended.
        internal bool Read(int endNumber)
        {
            // An ended run was read when it ended.
            if (Run == null)
                return false;
            Task task = Run.Task;
            if (!task.IsCompleted)
                return false;
            if (task.IsFaulted)
            {
                Outcome = RunOutcome.Failed;
                // A fault can nest aggregates: the words are the first exception's, once they are flattened.
                // Where the flattened aggregate holds none, its own message is read instead.
                AggregateException flat = task.Exception.Flatten();
                Failure = flat.InnerExceptions.Count > 0 ? flat.InnerExceptions[0].Message : flat.Message;
            }
            else
            {
                Outcome = task.IsCanceled ? RunOutcome.Cancelled : RunOutcome.Done;
            }
            Run = null;
            EndNumber = endNumber;
            return true;
        }
    }
}
