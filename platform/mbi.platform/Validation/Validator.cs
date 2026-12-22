using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;

namespace mbi.platform.validation
{
    /// <summary>The findings every view reads (design-shell.md 7.6): the current set, and an event when it changes.</summary>
    public interface IFindingsView
    {
        /// <summary>The set the views show; <see cref="FindingSet.Empty"/> before the first run. Read on the UI thread.</summary>
        FindingSet Current { get; }

        /// <summary>
        /// Raised when <see cref="Current"/> changes, with how it differs from the set before, inside the window's dispatcher
        /// (<see cref="IShellDispatcher"/>), so a handler may touch the shell's controls (design 3.3 rule 2).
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
    /// or by hand, restarts a debounce; when it ends, stage 1 runs on the UI thread on the tables as read
    /// (<see cref="TableFindings"/>) and stage 2, the module's checks, runs off it on the same snapshot. A newer change
    /// cancels the run in progress, and a result whose snapshot is no longer the tables' current one is dropped. The two
    /// stages make one <see cref="FindingSet"/>, compared with the set before by key across every change since it
    /// (<see cref="FindingsDiff"/>), and <see cref="Changed"/> is raised on the UI thread. Every member is called on the UI
    /// thread.
    /// </summary>
    public sealed class Validator : IFindingsView, IDisposable
    {
        private readonly EditService _edits;
        private readonly Func<WorkbookSnapshot, CancellationToken, Task<FindingSet>> _stageTwo;
        private readonly Func<string, string> _sectionOf;
        private readonly IValidationScheduler _scheduler;
        private readonly IShellDispatcher _dispatcher;
        private readonly IModuleLog _log;
        private readonly TimeSpan _debounce;
        private readonly List<ModelChange> _changes = new List<ModelChange>();
        private IDisposable _wait;
        private CancellationTokenSource _run;
        private bool _disposed;

        /// <summary>Creates the pipeline; nothing runs until <see cref="Start"/>.</summary>
        /// <param name="edits">The tables, and their changes.</param>
        /// <param name="stageTwo">The module's checks: <see cref="mbi.platform.hosting.IShellContent.ValidateAsync"/>. Pure, no COM, no UI.</param>
        /// <param name="sectionOf">The section a table's stage-1 findings count in, from its table id; null for none.</param>
        /// <param name="scheduler">The debounce's timer and the background thread.</param>
        /// <param name="dispatcher">The window's dispatcher, where a run's result is published: <see cref="Changed"/>'s
        /// handlers are the shell's views (design 3.3 rule 2).</param>
        /// <param name="log">Where a run that fails is recorded.</param>
        /// <param name="debounce">How long the tables stay unchanged before a run starts; the host chooses it.</param>
        /// <exception cref="ArgumentNullException">An argument other than <paramref name="sectionOf"/> is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="debounce"/> is below zero.</exception>
        public Validator(EditService edits, Func<WorkbookSnapshot, CancellationToken, Task<FindingSet>> stageTwo,
                         Func<string, string> sectionOf, IValidationScheduler scheduler, IShellDispatcher dispatcher,
                         IModuleLog log, TimeSpan debounce)
        {
            _edits = edits ?? throw new ArgumentNullException(nameof(edits));
            _stageTwo = stageTwo ?? throw new ArgumentNullException(nameof(stageTwo));
            _scheduler = scheduler ?? throw new ArgumentNullException(nameof(scheduler));
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            _log = log ?? throw new ArgumentNullException(nameof(log));
            if (debounce < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(debounce), debounce, "A wait is never below zero.");
            _sectionOf = sectionOf;
            _debounce = debounce;
            _edits.ModelChanged += OnModelChanged;
        }

        /// <inheritdoc/>
        public FindingSet Current { get; private set; } = FindingSet.Empty;

        /// <inheritdoc/>
        public event EventHandler<FindingsChanged> Changed;

        /// <summary>
        /// Runs a validation now, with no debounce, on the tables as last read: the first one (design-shell.md 6.4 step 2),
        /// or one the host asks for. A wait or a run in progress is replaced. Does nothing before the tables were read or
        /// after <see cref="Dispose"/>.
        /// </summary>
        public void Start()
        {
            if (_disposed) return;
            CancelWait();
            Run();
        }

        /// <summary>Stops listening and cancels the run in progress; a result that comes back later is dropped.</summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _edits.ModelChanged -= OnModelChanged;
            CancelWait();
            CancelRun();
        }

        private void OnModelChanged(object sender, ModelChange change)
        {
            if (change.Rekeyed.Count > 0) _changes.Add(change);   // the comparison reads a change only for its rekeys
            CancelRun();
            CancelWait();
            _wait = _scheduler.After(_debounce, () =>
            {
                _wait = null;
                Run();
            });
        }

        /// <summary>Stage 1 now, stage 2 off the UI thread, both on the snapshot read now.</summary>
        private void Run()
        {
            CancelRun();
            WorkbookSnapshot snapshot = _edits.Current;
            if (snapshot.Version == 0) return;   // the tables were never read

            // MOCK: stage 1's time on the UI thread (#1438 round 2, B7).
            var mockOne = System.Diagnostics.Stopwatch.StartNew();
            IReadOnlyList<Finding> stageOne = TableFindings.Of(snapshot, _sectionOf);
            mbi.platform.window.MockLook.LastStageOneMs = mockOne.Elapsed.TotalMilliseconds;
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
            stageTwo.ContinueWith(done => _dispatcher.Post(() => Finish(run, snapshot, stageOne, done)),
                                  CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }

        /// <summary>
        /// On the UI thread: publishes a run's result, unless it is no longer the latest run. Every new
        /// <see cref="EditService.Current"/> is followed by <see cref="EditService.ModelChanged"/>, which cancels the run, so a
        /// result whose snapshot is no longer current is never the latest run's (EditService.Flush).
        /// </summary>
        private void Finish(CancellationTokenSource run, WorkbookSnapshot snapshot, IReadOnlyList<Finding> stageOne, Task<FindingSet> done)
        {
            if (!ReferenceEquals(run, _run) || run.IsCancellationRequested) return;   // Dispose and newer changes cancel it
            // MOCK: the whole posted task's time on the UI thread: the merge, the diff, and every Changed handler (#1438 round 2, B7).
            var mockFinish = System.Diagnostics.Stopwatch.StartNew();
            try { MockFinishBody(run, snapshot, stageOne, done); }
            finally { mbi.platform.window.MockLook.LastFinishMs = mockFinish.Elapsed.TotalMilliseconds; }
        }

        private void MockFinishBody(CancellationTokenSource run, WorkbookSnapshot snapshot, IReadOnlyList<Finding> stageOne, Task<FindingSet> done)
        {
            _run = null;

            FindingSet stageTwo = null;
            if (done.IsFaulted)
                _log.Error("The module's checks failed; only the tables' own findings are shown.", done.Exception.GetBaseException());
            else if (done.IsCanceled)
                _log.Warning("The module's checks cancelled themselves; only the tables' own findings are shown.");
            else if (done.Result == null)
                _log.Warning("The module's checks returned no findings set; only the tables' own findings are shown.");
            else
                stageTwo = done.Result;

            var mockPart = System.Diagnostics.Stopwatch.StartNew();
            var mockParts = new System.Text.StringBuilder();
            FindingSet next = Merge(stageOne, stageTwo, snapshot.Fingerprint);
            mockParts.Append("merge ").Append(mockPart.Elapsed.TotalMilliseconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
            mockPart.Restart();
            FindingsChanged changed = FindingsDiff.Compare(Current, next, _changes);
            mockParts.Append(", compare ").Append(mockPart.Elapsed.TotalMilliseconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
            _changes.Clear();
            Current = next;
            // MOCK: each Changed handler timed on its own, named by its target's type (#1438 round 2, B7).
            if (Changed != null)
                foreach (EventHandler<FindingsChanged> handler in Changed.GetInvocationList())
                {
                    mockPart.Restart();
                    handler(this, changed);
                    mockParts.Append(", ").Append(handler.Target?.GetType().Name ?? handler.Method.DeclaringType?.Name).Append('.').Append(handler.Method.Name)
                             .Append(' ').Append(mockPart.Elapsed.TotalMilliseconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
                }
            mbi.platform.window.MockLook.LastFinishParts = mockParts.ToString();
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
