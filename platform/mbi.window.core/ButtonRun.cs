using System;
using System.Threading;
using System.Threading.Tasks;

namespace mbi.window.core
{
    /// <summary>
    /// One run of a button's background work, with its progress and its Cancel (#262, the owner's answer of
    /// 2026-12-10). The Activity panel (D5) shows it while it runs. The work reports from its own thread while the
    /// window reads on its UI thread, so every member may be used from any thread. It starts no thread, queues no work,
    /// takes no lock and never waits, as the module code rules ask of all code under platform/ (guard G13, design 2.9):
    /// the progress is an int, written and read whole with Volatile, and Cancel reads the task's own state.
    /// </summary>
    public sealed class ButtonRun
    {
        // Progress is held in steps of 2^-30, so that 0 to 1 fits an int, and -1 means that the work has not reported
        // yet. An int is read and written whole on every runtime without a lock, and its 4-byte alignment keeps it inside
        // one cache line. An 8-byte field does not stay there in 32-bit Excel, where the runtime aligns fields to 4 bytes,
        // and each locked write across a line locks the bus (#330's merge gate).
        private const double Steps = 1 << 30;

        // Not disposed. Releasing it when the work ends would take a continuation, which is work the core would queue of
        // its own. It has no timer and links no other token, so all it can hold is the wait handle a work may ask for,
        // and that handle's own finalizer releases it.
        private readonly CancellationTokenSource _cancel = new CancellationTokenSource();
        private int _progress = -1;

        private ButtonRun()
        {
        }

        /// <summary>The work's task: it completes when the work ends, faults with the work's error, or is cancelled.</summary>
        public Task Task { get; private set; }

        /// <summary>
        /// How far the work has gone, from 0 to 1, as it last reported to within a billionth, or null before its first
        /// report. A report below 0 counts as 0 and one above 1 as 1; one that is not a number leaves it as it was.
        /// </summary>
        public double? Progress
        {
            get
            {
                int progress = Volatile.Read(ref _progress);
                return progress < 0 ? (double?)null : progress / Steps;
            }
        }

        /// <summary>Whether the work is still running.</summary>
        public bool IsRunning
        {
            get { return !Task.IsCompleted; }
        }

        /// <summary>Asks the work to stop, through its token. Once the work's task has completed, it does nothing.</summary>
        public void Cancel()
        {
            if (!Task.IsCompleted)
                _cancel.Cancel();
        }

        internal static ButtonRun Start(Func<CancellationToken, IProgress<double>, Task> work)
        {
            var run = new ButtonRun();
            Task task = work(run._cancel.Token, new Reporter(run));
            if (task == null)
                throw new InvalidOperationException("Background work returns its task, so that its run can end.");
            run.Task = task;
            return run;
        }

        private void Report(double value)
        {
            // A report is held to 0 to 1, never refused: a refusal throws on the work's thread and fails the work, and a
            // sum of fractions ends a hair outside the range, as a hundred steps of 1/100 end at 1.0000000000000007. The
            // add-in's progress bars clamp the same way. A value that is not a number says nothing, so it changes nothing.
            if (double.IsNaN(value))
                return;
            // Cut to the step below, which reads back less than a billionth short.
            Volatile.Write(ref _progress, (int)(Math.Max(0.0, Math.Min(1.0, value)) * Steps));
        }

        private sealed class Reporter : IProgress<double>
        {
            private readonly ButtonRun _run;

            internal Reporter(ButtonRun run)
            {
                _run = run;
            }

            public void Report(double value)
            {
                _run.Report(value);
            }
        }
    }
}
