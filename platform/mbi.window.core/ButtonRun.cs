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
    /// the progress is written and read whole with Interlocked, and Cancel reads the task's own state.
    /// </summary>
    public sealed class ButtonRun
    {
        // Valid progress runs from 0 to 1, so NaN is free to mean that the work has not reported yet.
        private static readonly long NoReport = BitConverter.DoubleToInt64Bits(double.NaN);

        // Not disposed. Releasing it when the work ends would take a continuation, which is work the core would queue of
        // its own. It has no timer and links no other token, so all it can hold is the wait handle a work may ask for,
        // and that handle's own finalizer releases it.
        private readonly CancellationTokenSource _cancel = new CancellationTokenSource();
        private long _progress = NoReport;

        private ButtonRun()
        {
        }

        /// <summary>The work's task: it completes when the work ends, faults with the work's error, or is cancelled.</summary>
        public Task Task { get; private set; }

        /// <summary>How far the work has gone, from 0 to 1, as it last reported, or null before its first report.</summary>
        public double? Progress
        {
            get
            {
                double progress = BitConverter.Int64BitsToDouble(Interlocked.Read(ref _progress));
                return double.IsNaN(progress) ? (double?)null : progress;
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
            // NaN fails both comparisons, so it is refused with the values outside the range.
            if (!(value >= 0 && value <= 1))
                throw new ArgumentOutOfRangeException(nameof(value), value, "Progress is a fraction from 0 to 1.");
            Interlocked.Exchange(ref _progress, BitConverter.DoubleToInt64Bits(value));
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
