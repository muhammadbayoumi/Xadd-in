using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform.editing;
using mbi.platform.modules;

namespace mbi.platform.validation
{
    /// <summary>The findings every view reads (design-shell.md 7.6): the current set, and an event when it changes.</summary>
    public interface IFindingsView
    {
        /// <summary>The set the views show; <see cref="FindingSet.Empty"/> before the first run.</summary>
        FindingSet Current { get; }

        /// <summary>
        /// Raised when <see cref="Current"/> changes, with how it differs from the set before, one change at a time and in
        /// their order. The project's own (<see cref="Validator"/>) raises it on the thread that finished; the window's
        /// (<c>WindowFindings</c>) inside the window's dispatcher, so a handler there may touch the shell's controls (design
        /// 3.3 rule 2).
        /// </summary>
        event EventHandler<FindingsChanged> Changed;
    }

    /// <summary>
    /// The pipeline's time and threads, injected so that a test runs it with no clock and no thread (#138 -7836306178, s4).
    /// The host implements it, never the platform: guard G13 (design 2.6.3) keeps thread-pool work and threading timers out
    /// of platform code, which leaves the UI thread only through the host's background runner. Its stage-2 work runs there,
    /// with a fault observed and returned in the task, never thrown on a pool thread.
    /// </summary>
    public interface IValidationScheduler
    {
        /// <summary>
        /// Runs <paramref name="action"/> once on the UI thread after <paramref name="delay"/>. Disposing the result before
        /// then means it never runs; disposing it after does nothing.
        /// </summary>
        IDisposable After(TimeSpan delay, Action action);

        /// <summary>Starts <paramref name="work"/> off the UI thread and returns its task; it never runs it inline.</summary>
        Task<T> Background<T>(Func<Task<T>> work);
    }

    /// <summary>
    /// The one validation pipeline (STATIONX-DESIGN 3.6.8; design-shell.md 7.5). Each change of the tables, from the window
    /// or by hand, restarts a debounce; when it ends, stage 1 runs on the scheduler's thread on the tables as read
    /// (<see cref="TableFindings"/>) and stage 2, the module's checks, runs in the background on the same snapshot. A newer
    /// change cancels the run in progress, and only the latest run's result is taken. The two
    /// stages make one <see cref="FindingSet"/>, compared with the set before by key across every change since it
    /// (<see cref="FindingsDiff"/>).
    /// <para>
    /// It needs no window and no dispatcher (#1956, task 1): one lock covers a change, a start, a stop and a result, so its
    /// members may be called on any thread. <see cref="Changed"/> is raised on the thread that finished, after the lock is
    /// released, so a listener may wait for another thread's change. A window follows it through <c>WindowFindings</c>.
    /// </para>
    /// </summary>
    public sealed class Validator : IFindingsView, IDisposable
    {
        private readonly EditService _edits;
        private readonly Func<WorkbookSnapshot, CancellationToken, Task<FindingSet>> _stageTwo;
        private readonly Func<string, string> _sectionOf;
        private readonly IValidationScheduler _scheduler;
        private readonly IModuleLog _log;
        private readonly TimeSpan _debounce;
        // Held for every use of the fields below it, and only for work in memory: a run's start and its first stage, or one
        // merge and comparison of two sets of findings. Never while Changed is raised or the log is written, so the window's
        // thread never waits here for a view, a disk or a module's checks.
        private readonly object _gate = new object();
        private readonly List<ModelChange> _changes = new List<ModelChange>();
        private readonly Queue<FindingsChanged> _toRaise = new Queue<FindingsChanged>();
        private FindingSet _current = FindingSet.Empty;
        private bool _raising;
        private IDisposable _wait;
        private object _waitedFor;
        private CancellationTokenSource _run;
        private bool _disposed;

        /// <summary>Creates the pipeline; nothing runs until <see cref="Start"/>.</summary>
        /// <param name="edits">The tables, and their changes.</param>
        /// <param name="stageTwo">The module's checks: the content's <c>ValidateAsync</c>. Pure, no COM, no UI.</param>
        /// <param name="sectionOf">The section a table's stage-1 findings count in, from its table id; null for none.</param>
        /// <param name="scheduler">The debounce's timer and the background thread.</param>
        /// <param name="log">Where a run or a listener that fails is recorded.</param>
        /// <param name="debounce">How long the tables stay unchanged before a run starts; the host chooses it.</param>
        /// <exception cref="ArgumentNullException">An argument other than <paramref name="sectionOf"/> is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="debounce"/> is below zero.</exception>
        public Validator(EditService edits, Func<WorkbookSnapshot, CancellationToken, Task<FindingSet>> stageTwo,
                         Func<string, string> sectionOf, IValidationScheduler scheduler, IModuleLog log, TimeSpan debounce)
        {
            _edits = edits ?? throw new ArgumentNullException(nameof(edits));
            _stageTwo = stageTwo ?? throw new ArgumentNullException(nameof(stageTwo));
            _scheduler = scheduler ?? throw new ArgumentNullException(nameof(scheduler));
            _log = log ?? throw new ArgumentNullException(nameof(log));
            if (debounce < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(debounce), debounce, "A wait is never below zero.");
            _sectionOf = sectionOf;
            _debounce = debounce;
            _edits.ModelChanged += OnModelChanged;
        }

        /// <inheritdoc/>
        public FindingSet Current
        {
            get { lock (_gate) return _current; }
        }

        /// <summary>
        /// Whether a newer check waits or runs, so that <see cref="Current"/> is about to be replaced: from each change of the
        /// tables, and each <see cref="Start"/>, until that check's result is taken.
        /// </summary>
        public bool Pending
        {
            get { lock (_gate) return _wait != null || _run != null; }
        }

        /// <inheritdoc/>
        public event EventHandler<FindingsChanged> Changed;

        /// <summary>
        /// Runs a validation now, with no debounce, on the tables as last read: the first one (design-shell.md 6.4 step 2),
        /// or one the host asks for. A wait or a run in progress is replaced. Does nothing before the tables were read or
        /// after <see cref="Dispose"/>.
        /// </summary>
        public void Start()
        {
            Action follow;
            lock (_gate)
            {
                if (_disposed) return;
                CancelWait();
                follow = Run();
            }
            follow?.Invoke();
        }

        /// <summary>Stops listening and cancels the run in progress; a result that comes back later is dropped.</summary>
        public void Dispose()
        {
            lock (_gate)
            {
                if (_disposed) return;
                _disposed = true;
                _toRaise.Clear();
                CancelWait();
                CancelRun();
            }
            _edits.ModelChanged -= OnModelChanged;
        }

        private void OnModelChanged(object sender, ModelChange change)
        {
            lock (_gate)
            {
                if (_disposed) return;
                if (change.Rekeyed.Count > 0) _changes.Add(change);   // the comparison reads a change only for its rekeys
                CancelRun();
                CancelWait();
                var waited = new object();
                _waitedFor = waited;
                _wait = _scheduler.After(_debounce, () => Waited(waited));
            }
        }

        private void Waited(object waited)
        {
            Action follow;
            lock (_gate)
            {
                if (!ReferenceEquals(waited, _waitedFor)) return;   // a newer change, a start or Dispose came first
                _wait = null;
                _waitedFor = null;
                follow = Run();
            }
            follow?.Invoke();
        }

        /// <summary>
        /// Stage 1 now, stage 2 in the background, both on the snapshot read now. What it returns follows stage 2 to its end,
        /// and is called once the lock is released: a stage 2 that has ended by then finishes and raises inside that call.
        /// </summary>
        private Action Run()
        {
            CancelRun();
            WorkbookSnapshot snapshot = _edits.Current;
            if (snapshot.Version == 0) return null;   // the tables were never read

            IReadOnlyList<Finding> stageOne = TableFindings.Of(snapshot, _sectionOf);
            var run = new CancellationTokenSource();
            _run = run;
            CancellationToken token = run.Token;
            Task<FindingSet> stageTwo;
            try
            {
                stageTwo = _scheduler.Background(() => _stageTwo(snapshot, token));
            }
            catch (Exception exception) when (!(exception is OutOfMemoryException))
            {
                stageTwo = Faulted(exception);
            }
            return () => stageTwo.ContinueWith(done =>
            {
                Action log;
                try
                {
                    lock (_gate) log = Finish(run, snapshot, stageOne, done);
                }
                catch (Exception exception) when (!(exception is OutOfMemoryException))
                {
                    log = () => _log.Error("The checks' result could not be taken; the findings before it are kept.", exception);
                }
                try
                {
                    log?.Invoke();
                }
                finally
                {
                    Raise();
                }
            }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }

        /// <summary>
        /// Raises the changes one at a time, in the order they were taken. A thread that finds another one raising leaves its
        /// change to that one, so two results never cross on their way to a listener.
        /// </summary>
        private void Raise()
        {
            while (true)
            {
                FindingsChanged changed;
                lock (_gate)
                {
                    if (_raising || _toRaise.Count == 0) return;
                    _raising = true;
                    changed = _toRaise.Dequeue();
                }
                try
                {
                    Changed?.Invoke(this, changed);
                }
                catch (Exception exception) when (!(exception is OutOfMemoryException))
                {
                    _log.Error("A view of the findings failed; the findings themselves are kept.", exception);
                }
                finally
                {
                    lock (_gate) _raising = false;
                }
            }
        }

        /// <summary>
        /// Under the lock: takes a run's result, unless it is no longer the latest run. Every new
        /// <see cref="EditService.Current"/> is followed by <see cref="EditService.ModelChanged"/>, which cancels the run, so a
        /// result whose snapshot is no longer current is never the latest run's (EditService.Flush). Returns what to write in
        /// the log once the lock is released, or null.
        /// </summary>
        private Action Finish(CancellationTokenSource run, WorkbookSnapshot snapshot, IReadOnlyList<Finding> stageOne, Task<FindingSet> done)
        {
            if (!ReferenceEquals(run, _run) || run.IsCancellationRequested) return null;   // Dispose and newer changes cancel it
            _run = null;

            FindingSet stageTwo = null;
            Action log = null;
            if (done.IsFaulted)
                log = () => _log.Error("The module's checks failed; only the tables' own findings are shown.", done.Exception.GetBaseException());
            else if (done.IsCanceled)
                log = () => _log.Warning("The module's checks cancelled themselves; only the tables' own findings are shown.");
            else if (done.Result == null)
                log = () => _log.Warning("The module's checks returned no findings set; only the tables' own findings are shown.");
            else
                stageTwo = done.Result;

            FindingSet next = Merge(stageOne, stageTwo, snapshot.Fingerprint);
            _toRaise.Enqueue(FindingsDiff.Compare(_current, next, _changes));
            _changes.Clear();
            _current = next;
            return log;
        }

        /// <summary>
        /// Stage 1's findings first, then stage 2's. A stage-2 finding with the key of one of stage 1's is the same finding:
        /// the module's copy takes its place, since it may add what stage 1 never does (what it blocks, its fixes). The passed
        /// count is stage 2's; the fingerprint is the snapshot's, never the module's word.
        /// </summary>
        private static FindingSet Merge(IReadOnlyList<Finding> stageOne, FindingSet stageTwo, string fingerprint)
        {
            var findings = new List<Finding>(stageOne);
            if (stageTwo != null)
            {
                var at = new Dictionary<string, int>(StringComparer.Ordinal);
                for (int i = 0; i < findings.Count; i++) at[findings[i].Key] = i;
                foreach (Finding finding in stageTwo.Findings)
                {
                    if (at.TryGetValue(finding.Key, out int i)) findings[i] = finding;
                    else findings.Add(finding);
                }
            }
            return new FindingSet(findings, stageTwo?.PassedCount ?? 0, fingerprint, checksFailed: stageTwo == null);
        }

        private static Task<FindingSet> Faulted(Exception exception)
        {
            var failed = new TaskCompletionSource<FindingSet>();
            failed.SetException(exception);
            return failed.Task;
        }

        private void CancelWait()
        {
            _wait?.Dispose();
            _wait = null;
            _waitedFor = null;
        }

        private void CancelRun()
        {
            // Cancelled, never disposed: the module may still hold its token, and a source with no timer holds nothing to free.
            if (_run == null) return;
            _run.Cancel();
            _run = null;
        }
    }
}
