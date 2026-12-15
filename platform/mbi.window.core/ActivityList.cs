using System;
using System.Collections.Generic;

namespace mbi.window.core
{
    /// <summary>
    /// The runs the window holds, as D5 (the Activity panel) shows them: the background work of a
    /// button's action while it runs, and a short record of each run once it ends (#456). It carries
    /// four duties that the gates of #330 and #345 left for part 6 of the mbi-window, plan #306 step 3:
    /// <list type="bullet">
    /// <item><description>
    /// A bounded list (#342 item 7): an ended run keeps only its outcome, never its
    /// <see cref="ButtonRun"/>, whose token source keeps every callback the work registered, and no
    /// more than <see cref="KeepEnded"/> ended runs are held.
    /// </description></item>
    /// <item><description>
    /// Each run's failure is reported (#342 item 10): <see cref="Refresh"/> reads a faulted task's
    /// error, so a run that ends while the window still reads the list never reaches
    /// <c>TaskScheduler.UnobservedTaskException</c> unseen. A run that ends after the window stops
    /// reading it is not read here: the window keeps reading until <see cref="IsRunning"/> is false, or
    /// leaves that run's error to its work.
    /// </description></item>
    /// <item><description>
    /// Cancel-all when the window closes (#342 item 10): <see cref="CancelAll"/>.
    /// </description></item>
    /// <item><description>
    /// A run whose place <see cref="ButtonPart.ClearOwn"/> removed is still held (#348 item 5): the
    /// window holds a run here when it starts, so the part's forgetting the place loses nothing.
    /// </description></item>
    /// </list>
    /// <para>
    /// The window holds a run here as soon as a press starts it (after
    /// <see cref="ButtonSlot.Press"/>, from <see cref="ButtonSlot.Running"/>), because the run belongs
    /// to its action, not to the place. The window reads the list again when it redraws, as it does a
    /// page's <c>Count</c>, and shows E1's <c>LineState.Running</c> from <see cref="IsRunning"/>.
    /// It holds each run once: an ended run held again adds a second entry.
    /// </para>
    /// Made, changed and read on the window's UI thread. The list starts no thread, queues no work,
    /// takes no lock and never waits (guard G13): it only reads what each run's task says of itself.
    /// </summary>
    public sealed class ActivityList
    {
        /// <summary>
        /// How many ended runs the list keeps, the oldest dropped first. The session's own number:
        /// #342 item 7 asks for a bound, and no source gives one.
        /// </summary>
        public const int KeepEnded = 20;

        // Every run held, in the order held. A list read before a change keeps the same entries in the
        // same order: each change makes a new read-only list. Each entry is read in place, so its Outcome
        // and Failure change when its run ends, and its Run turns null.
        private IReadOnlyList<ActivityRun> _runs;

        // Counts the ends the list has recorded. Each ended entry holds the number it was given, and
        // above KeepEnded the lowest numbers are dropped.
        private int _ended;

        /// <summary>Makes a list that holds no run.</summary>
        public ActivityList()
        {
            _runs = new List<ActivityRun>().AsReadOnly();
        }

        /// <summary>
        /// Every run held, in the order held: running and ended together. A list read before a change
        /// keeps the same entries in the same order: each change makes a new read-only list. Each entry
        /// is read in place, so its <see cref="ActivityRun.Outcome"/> and <see cref="ActivityRun.Failure"/>
        /// change when its run ends, and its <see cref="ActivityRun.Run"/> turns null.
        /// </summary>
        public IReadOnlyList<ActivityRun> Runs
        {
            get { return _runs; }
        }

        /// <summary>
        /// Whether one of the runs is still running, as the list last read it. The window shows E1's
        /// <c>LineState.Running</c> from it.
        /// </summary>
        public bool IsRunning
        {
            get
            {
                foreach (ActivityRun run in _runs)
                    if (run.Outcome == RunOutcome.Running)
                        return true;
                return false;
            }
        }

        /// <summary>Holds a run the window has just started, with the product's words for it.</summary>
        /// <param name="label">The product's words for the work, such as its action's label.</param>
        /// <param name="run">
        /// The run, as <see cref="ButtonSlot.Running"/> gives it after <see cref="ButtonSlot.Press"/>.
        /// </param>
        /// <returns>
        /// The run's entry. Where the list already holds the same run and it is still running, that entry
        /// is returned and none is added. A run that has ended is no longer known to the list, so the
        /// window holds a run once, when a press starts it.
        /// </returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="label"/> or <paramref name="run"/> is null.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="label"/> is empty or only white space.
        /// </exception>
        public ActivityRun Hold(string label, ButtonRun run)
        {
            CoreText.Require(label, nameof(label), "A run needs words that are not empty.");
            if (run == null)
                throw new ArgumentNullException(nameof(run));
            foreach (ActivityRun held in _runs)
                if (ReferenceEquals(held.Run, run))
                    return held;
            var entry = new ActivityRun(label, run);
            var runs = new List<ActivityRun>(_runs.Count + 1);
            runs.AddRange(_runs);
            runs.Add(entry);
            // The new entry is read at once, as Refresh reads it: a run that has already ended is
            // recorded ended.
            Read(entry);
            _runs = runs.AsReadOnly();
            return entry;
        }

        /// <summary>
        /// Reads each running run's task again, and records a run that has ended: done, failed with its
        /// failure's words, or cancelled. Then, where more than <see cref="KeepEnded"/> runs have
        /// ended, it drops the oldest ended ones. A running run is never dropped.
        /// </summary>
        /// <returns>Whether anything changed: a run ended, or one was dropped.</returns>
        public bool Refresh()
        {
            bool changed = false;
            int ended = 0;
            foreach (ActivityRun run in _runs)
            {
                changed |= Read(run);
                if (run.Outcome != RunOutcome.Running)
                    ended++;
            }
            // The ended runs that ended first are dropped, wherever they were held: the lowest end
            // numbers.
            int dropped = Math.Max(0, ended - KeepEnded);
            if (!changed && dropped == 0)
                return false;
            // The highest end number dropped, or 0 where none is: no run is given that number.
            int lastDropped = 0;
            if (dropped > 0)
            {
                var endedNumbers = new List<int>(ended);
                foreach (ActivityRun run in _runs)
                    if (run.Outcome != RunOutcome.Running)
                        endedNumbers.Add(run.EndNumber);
                endedNumbers.Sort();
                lastDropped = endedNumbers[dropped - 1];
            }
            var runs = new List<ActivityRun>(_runs.Count - dropped);
            foreach (ActivityRun run in _runs)
            {
                if (run.Outcome != RunOutcome.Running && run.EndNumber <= lastDropped)
                    continue;
                runs.Add(run);
            }
            _runs = runs.AsReadOnly();
            return true;
        }

        // Reads a run as this list does: where the read records the run ended, its entry is given the
        // next end number, so that the runs that ended first are known wherever they were held. Says
        // whether the run has just ended.
        private bool Read(ActivityRun entry)
        {
            if (!entry.Read(_ended + 1))
                return false;
            _ended++;
            return true;
        }

        /// <summary>
        /// Asks every running run to stop, through <see cref="ButtonRun.Cancel"/>: the window's closing
        /// does this (#342 item 10). A Cancel that throws, as a work's token callback can (#342 item 6),
        /// does not stop the others: every run is asked first, then what each threw is thrown together.
        /// It does not read the runs again: the window calls <see cref="Refresh"/> after, and goes on
        /// calling it until <see cref="IsRunning"/> is false.
        /// </summary>
        /// <exception cref="AggregateException">
        /// A run's Cancel threw. Its inner exceptions are what each threw, in the order of the runs.
        /// </exception>
        public void CancelAll()
        {
            var thrown = new List<Exception>();
            foreach (ActivityRun run in _runs)
            {
                if (run.Outcome != RunOutcome.Running)
                    continue;
                try
                {
                    run.Run.Cancel();
                }
                catch (Exception error)
                {
                    thrown.Add(error);
                }
            }
            if (thrown.Count > 0)
                throw new AggregateException(thrown);
        }
    }
}
