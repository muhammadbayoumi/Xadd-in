/* ========================================================================================================
 * FILE: FirstRunSetupCoordinator.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Setup
 * --------------------------------------------------------------------------------------------------------
 * The one owner of the first-run setup session (issue #30, the owner's ruling 5A).
 *
 * It decides whether this start is a first run (the setup record, ruling 1A), watches the required steps
 * arrive (the explicit list in Core/Setup/FirstRunSetup.cs), keeps one progress figure across them, runs
 * the stall watchdog (ruling 3), stops the attempt when progress stops, runs Retry (ruling 1), retries by
 * itself when the connection returns, and writes the record "Complete" only when every required step has
 * arrived. It publishes its own snapshot on its own event, which only the ribbon listens to (ruling 10B).
 *
 * WHAT IT DOES NOT DECIDE. The rules are pure classes proven in UI.Tests - SetupProgress and SetupSession (what
 * arrived, finished, the bar and the bar an attempt opens at, what a tick or the end of the lanes means, what the
 * boot's lanes get once an attempt stops, what a Retry runs and how long it lets the boot's lanes unwind first,
 * when a returning connection retries, what counts as progress, and why setup stops without a connection),
 * SetupConnectivity, SetupRecheck (when a failed setup checks the connection, and what an answer means),
 * SetupRecordPolicy, SetupStepRules, SetupWatchdog with SetupAttemptClock, and SetupProgressMath. This file
 * gathers the facts, applies those rules, and owns the clock, the file and the threads. (It made several of those
 * decisions inline, where no test could reach them: the merge gate on #79, should fix, twice.)
 *
 * WHAT IT STILL DECIDES, with no test that runs it: the phase each step acts in (a tick, the end of the lanes, a
 * failure and a retry's downloads act only on a running attempt, and a success acts once), the causes named by
 * RetryCoreAsync's two exception backstops, and BusyRetryDelay, how long a retry waits before it asks a busy
 * SyncManager again.
 *
 * No test project compiles this file, so FirstRunSetupWiringGuardTests holds it as text: how each rule is
 * applied, and the phase checks above, as whole statements inside the method they belong to. A change that
 * breaks one of them fails that test and says which property went. The backstops' causes and BusyRetryDelay's
 * value are not held (BusyRetryDelay: #111 item 7).
 *
 * THREADS. The watchdog ticks on a thread-pool timer once a second; Retry runs on the pool; a failed setup's
 * checks run on a thread-pool timer that fires once per check (#194 item 2); the record is written from the tick or
 * from Retry. Every mutation of the session happens under _gate, and the event is posted to the
 * UI context captured at construction — the container builds this on the UI thread, because the
 * Bootstrapper resolves it in Initialize, before the pipeline starts. The work it starts by itself is
 * tracked, so Excel's shutdown can join it, bounded, before the services under it are disposed (StopAsync).
 * ======================================================================================================== */

using mbiXaddin.Core;
using mbiXaddin.Core.Assets;
using mbiXaddin.Core.Logging;
using mbiXaddin.Core.Security;
using mbiXaddin.Core.Setup;
using mbiXaddin.Infrastructure.Icon;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Security;
using mbiXaddin.Infrastructure.Services;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace mbiXaddin.Infrastructure.Setup
{
    public interface IFirstRunSetup
    {
        /// <summary>
        /// Whether this start must set up before the ribbon is usable. Decided once, from disk: the setup
        /// record and whether an icon manifest exists. A legacy install (icons, no record) is written
        /// "Complete" the first time this is asked, so existing users never see setup.
        /// </summary>
        bool IsSetupNeeded { get; }

        /// <summary>Setup is running or waiting for a retry: the group is on screen and the ribbon held back.</summary>
        bool IsActive { get; }

        SetupSnapshot Snapshot { get; }

        /// <summary>Raised on the UI thread when something the ribbon can show has changed.</summary>
        event Action<SetupSnapshot> Changed;

        /// <summary>
        /// The boot pipeline is about to start the download lanes. From here the no-progress limit applies
        /// as well as the ceiling. The attempt itself started when setup was first found to be needed, so a
        /// pipeline that dies before this point still ends at the ceiling instead of hiding the ribbon forever.
        /// </summary>
        void Begin();

        /// <summary>The boot pipeline found no confirmed connection: there is nothing to wait for.</summary>
        void ReportOffline();

        /// <summary>
        /// Waits for the boot lanes under the watchdog. Returns true when the lanes finished by
        /// themselves, false when the watchdog stopped the attempt — the caller then cancels them. Once
        /// setup has succeeded, the remaining lanes get <paramref name="afterSuccessMs"/> more, the same
        /// fixed bound an ordinary start uses.
        /// </summary>
        Task<bool> SuperviseAsync(Task lanes, int afterSuccessMs, CancellationToken ct);

        /// <summary>Runs every required step that has not arrived. The setup button and a returning connection call it.</summary>
        Task RetryAsync();

        /// <summary>
        /// Excel is closing. Stops the watchdog and a failed setup's checks, cancels the work the coordinator started
        /// by itself (a retry and its lanes, the asset fetch after success, a check's wait for its probe), and returns
        /// a task that completes once that work has ended. The Bootstrapper waits on it, bounded, before the container
        /// disposes the services that work runs on (4-A; merge gate on #79, should fix). Never faults.
        /// </summary>
        Task StopAsync();
    }

    public sealed class FirstRunSetupCoordinator : IFirstRunSetup, IDisposable
    {
        private const string SourceName = "Setup";

        private static readonly TimeSpan Tick = TimeSpan.FromSeconds(1);
        private static readonly TimeSpan BusyRetryDelay = TimeSpan.FromSeconds(2);

        // The boot's own licence limit (lane A), from its one definition - not a second literal (merge gate on #79).
        private static readonly TimeSpan LicenceBudget = TimeSpan.FromMilliseconds(BootLimits.LicenseCheckMs);

        private readonly IAddinState _state;
        private readonly ILoggerService _logger;
        private readonly IIconService _icons;
        private readonly IMetadataRegistry _registry;
        private readonly ILicenseService _license;
        private readonly INetworkMonitor _network;
        private readonly IAssetService _assets;
        private readonly ISecurityContext _security;
        private readonly SyncManager _sync;
        private readonly TransferMeter _meter;
        private readonly SetupRecordStore _store;
        private readonly SynchronizationContext _uiContext;

        private readonly object _gate = new object();
        private readonly CancellationTokenSource _shutdown = new CancellationTokenSource();

        // ── Decided once ──
        private bool? _needed;
        private SetupRecord _record = SetupRecord.Missing;

        // ── The session (under _gate) ──
        private SetupSnapshot _snapshot = SetupSnapshot.NotNeeded;
        private SetupSnapshot _published;
        private int _attempt;
        // The attempt's two intervals, on the Stopwatch clock (merge gate on #79, must fix: they were wall-clock
        // differences, so a time sync could stretch a stalled setup's wait or end a healthy one early).
        // Used under _gate.
        private readonly SetupAttemptClock _clock = new SetupAttemptClock(MonotonicTime.Now, Stopwatch.Frequency);

        // The data report on record when the attempt started. Any OTHER report is this attempt's: identity, not
        // FinishedAt, which is a wall-clock instant (merge gate on #79, must fix).
        private DataSyncReport _reportAtAttemptStart;
        private long _attemptStartBytes;        // the shared meter at the start, for "how much came down"
        private SetupCounters _highWater;       // the furthest each counter reached in this attempt

        // False while there is nothing to download yet: the boot's local stages (licence seed, registry prime,
        // the probe), or a Retry still waiting for the probe's verdict. Until then only the ceiling applies: the
        // no-progress limit would otherwise fire on a slow probe before a single download had begun.
        private bool _lanesStarted;
        private TaskCompletionSource<bool> _attemptStopped = NewStopSignal();
        private CancellationTokenSource _retryCts;
        private Timer _timer;
        private int _retrying;

        // The checks a failed setup runs by itself (#194 item 2). Under _gate. One check at a time: the timer is one-shot
        // and re-armed only when a check ends. Each failure starts a new series, and the series number tells a check
        // that was still running when setup moved on that its answer no longer counts.
        private Timer _recheck;
        private int _recheckSeries;
        private int _rechecksRun;
        private bool _recheckFailed;

        // The boot lanes, kept so a Retry gives the cancelled ones a moment to finish before starting the same
        // services again: SyncManager is single-flight, and a run still unwinding would turn the retry away.
        private Task _bootLanes;
        private ConnectivityStatus _lastConnectivity = ConnectivityStatus.Unknown;

        // Work started by the coordinator itself - a retry, its lanes, the asset fetch after success - so StopAsync
        // can join it (4-A; merge gate on #79, should fix). Its own lock: Track runs on Excel's UI thread when the
        // setup button is clicked, and must never wait behind _gate, which is held across record writes.
        private readonly object _workGate = new object();
        private readonly List<Task> _work = new List<Task>();

        public event Action<SetupSnapshot> Changed;

        public FirstRunSetupCoordinator(
            IAddinState state, ILoggerService logger, IIconService icons, IMetadataRegistry registry,
            ILicenseService license, INetworkMonitor network, IAssetService assets, ISecurityContext security,
            SyncManager sync)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _logger = logger;
            _icons = icons;
            _registry = registry;
            _license = license;
            _network = network;
            _assets = assets;
            _security = security;
            _sync = sync;
            _meter = TransferMeter.Shared;
            _store = new SetupRecordStore(Path.Combine(Paths.LocalRoot, "setup.json"), logger);
            _uiContext = SynchronizationContext.Current;

            // A returning connection retries a failed setup by itself (the issue's proposal; the button stays).
            _state.Changed += OnAddinStateChanged;
        }

        // ═══════════════════════════════════════════════════════════
        // Whether this is a first run (ruling 1A)
        // ═══════════════════════════════════════════════════════════

        public bool IsSetupNeeded
        {
            get
            {
                lock (_gate)
                {
                    if (_needed.HasValue) return _needed.Value;

                    // An unreadable record reads as Unreadable, not Missing: it is never taken for a legacy
                    // install, so setup resumes (the owner's ruling of 2026-12-03; SetupRecordStore).
                    _record = _store.Read();

                    // Possession of a manifest ON DISK, never IconService.IsManifestLoaded: the in-memory flag is
                    // set by the icon prewarm, which races this read, and keying on it put every existing user
                    // through setup on a slow start (#72).
                    bool hasIcons = File.Exists(IconService.LocalManifestPath);

                    if (SetupRecordPolicy.IsLegacyInstall(_record, hasIcons))
                    {
                        // Every install that ever finished an icon download predates the record. Write it
                        // Complete now, so the next start does not even need to look at the icon folder.
                        _record = _record.Complete();
                        _store.Write(_record);
                        _logger?.LogInfo("Setup record created for an existing install — setup is not needed.", SourceName);
                    }

                    _needed = SetupRecordPolicy.NeedsSetup(_record, hasIcons);
                    if (_needed.Value)
                    {
                        _logger?.LogInfo(
                            $"First-run setup needed (record: {_record.State}, already arrived: " +
                            $"{Describe(_record.CompletedSteps)}).", SourceName);

                        // The clock starts now, not when the lanes do: if the boot never reaches them, the
                        // ceiling still ends the wait with Retry instead of a ribbon hidden for good.
                        StartAttemptLocked("startup", lanesStarted: false);
                    }

                    return _needed.Value;
                }
            }
        }

        // Lock-free: a reference read is atomic, and these are read on Excel's UI thread (the ribbon, the
        // reconnect check, Retry's phase check), which must never wait behind the session lock.
        public bool IsActive => Volatile.Read(ref _snapshot).IsActive;

        public SetupSnapshot Snapshot => Volatile.Read(ref _snapshot);

        // ═══════════════════════════════════════════════════════════
        // An attempt: begin, supervise, end
        // ═══════════════════════════════════════════════════════════

        public void Begin()
        {
            if (!IsSetupNeeded) return;

            lock (_gate)
            {
                var action = SetupSession.OnBegin(_snapshot.Phase);
                if (action == SetupBeginAction.Ignore) return;

                _record = _record.Begin();
                _store.Write(_record);

                if (action == SetupBeginAction.StartFreshAttempt)
                    StartAttemptLocked("the boot lanes started after the wait had ended", lanesStarted: true);
                else
                    StartNoProgressLimitLocked("Setup: the download lanes are starting.");
            }

            PublishIfChanged(force: true);
        }

        public void ReportOffline()
        {
            if (!IsSetupNeeded) return;
            Fail(SetupSession.OnNoConfirmedConnection().Cause, "the boot found no confirmed connection");
        }

        public async Task<bool> SuperviseAsync(Task lanes, int afterSuccessMs, CancellationToken ct)
        {
            if (lanes == null) return true;

            Task stopped;
            lock (_gate)
            {
                stopped = _attemptStopped.Task;
                _bootLanes = lanes;
            }

            var cancelled = Task.Delay(Timeout.Infinite, ct);
            var winner = await Task.WhenAny(lanes, stopped, cancelled).ConfigureAwait(false);

            if (winner == lanes)
            {
                EvaluateAtEnd("the boot lanes finished");
                return true;
            }

            if (winner == cancelled) return false;

            // The attempt stopped: what that means for the lanes is SetupSession's answer. False tells the caller
            // to cancel them.
            if (SetupSession.LanesAfterStop(Snapshot.Phase) == SetupStoppedLanes.FinishWithinTheOrdinaryBound)
                return await Task.WhenAny(lanes, Task.Delay(afterSuccessMs, ct)).ConfigureAwait(false) == lanes;

            return false;
        }

        private void StartAttemptLocked(string why, bool lanesStarted)
        {
            _attempt++;
            _lanesStarted = lanesStarted;
            _clock.StartAttempt();
            _reportAtAttemptStart = _state.Snapshot.DataSync?.LastReport;
            _attemptStartBytes = _meter.TotalBytes;
            _highWater = default(SetupCounters);
            _attemptStopped = NewStopSignal();
            _snapshot = SetupSnapshot.Running(SetupSession.OpeningPercent(_record), TimeSpan.Zero);

            StopRechecksLocked();
            _timer?.Dispose();
            _timer = new Timer(_ => SafeTick(), null, Tick, Tick);

            _logger?.LogInfo(
                $"Setup attempt {_attempt} started ({why}). Waiting for: {Describe(SetupRequirements.Required)}; " +
                $"already arrived: {Describe(_record.CompletedSteps)}. Stops after " +
                $"{SetupWatchdog.NoProgressLimit.TotalSeconds:F0}s without progress or " +
                $"{SetupWatchdog.Ceiling.TotalMinutes:F0} min in all.", SourceName);
        }

        /// <summary>The downloads are starting: from here the no-progress limit applies as well as the ceiling.</summary>
        private void StartNoProgressLimitLocked(string log)
        {
            _lanesStarted = true;
            _clock.StepProgressed();
            _logger?.LogInfo(log, SourceName);
        }

        private void SafeTick()
        {
            try { Evaluate(); }
            catch (Exception ex)
            {
                // A tick that throws must not take the timer down with it: the next tick tries again.
                _logger?.LogWarning($"Setup watchdog tick failed: {ex.Message}", SourceName);
            }
        }

        /// <summary>One look at the facts: record what arrived, then do what SetupSession.OnTick decides.</summary>
        private void Evaluate()
        {
            SetupTick tick;

            lock (_gate)
            {
                if (_snapshot.Phase != SetupPhase.Running) return;

                var progress = ProgressLocked();
                RecordArrivalsLocked(progress);

                // Both intervals on the Stopwatch clock: the attempt's own, and the meter's for the last byte.
                tick = SetupSession.OnTick(progress, _clock.Verdict(_meter.LastActivityTimestamp, _lanesStarted), _snapshot.Percent);
                if (tick.Action == SetupTickAction.KeepRunning)
                    _snapshot = SetupSnapshot.Running(tick.Percent, _clock.SinceStart);
            }

            if (tick.Action == SetupTickAction.Succeed) Succeed();
            else if (tick.Action == SetupTickAction.Fail) Fail(tick.Cause, "the watchdog stopped the attempt");
            else PublishIfChanged(force: false);
        }

        /// <summary>The lanes of this attempt have all finished: whatever has not arrived now, will not.</summary>
        private void EvaluateAtEnd(string why)
        {
            SetupTick tick;

            lock (_gate)
            {
                if (_snapshot.Phase != SetupPhase.Running) return;

                var progress = ProgressLocked();
                RecordArrivalsLocked(progress);
                tick = SetupSession.OnLanesFinished(progress);
            }

            if (tick.Action == SetupTickAction.Succeed) Succeed();
            else Fail(tick.Cause, why + " with steps missing");
        }

        private void Succeed()
        {
            TimeSpan took;
            int attempt;
            long kb;

            lock (_gate)
            {
                if (_snapshot.Phase == SetupPhase.Succeeded) return;
                kb = (_meter.TotalBytes - _attemptStartBytes) / 1024;

                StopTimerLocked();
                _record = _record.Complete();
                _store.Write(_record);
                _snapshot = SetupSnapshot.Succeeded;
                _attemptStopped.TrySetResult(true);
                took = _clock.SinceStart;
                attempt = _attempt;
            }

            _logger?.LogInfo(
                $"First-run setup finished: every required download arrived (attempt {attempt}, " +
                $"{took.TotalSeconds:F0}s, {kb} KB received). The full ribbon is back and setup will not run again.", SourceName);

            PublishIfChanged(force: true);

            // Assets wait until now (ruling 2B): they are not a setup step, and fetching them during setup
            // would compete for a weak link and count as setup progress on the shared meter (ruling 6B).
            if (_assets != null && TryShutdownToken(out CancellationToken shutdown))
            {
                var fetch = Track(_assets.CheckAndDownloadAsync(force: false, ct: shutdown));
                fetch.ContinueWith(
                    t => _logger?.LogWarning($"Asset fetch after setup failed: {t.Exception?.GetBaseException().Message}", SourceName),
                    CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
            }
        }

        private void Fail(SetupFailureCause cause, string why)
        {
            string facts;

            lock (_gate)
            {
                if (_snapshot.Phase != SetupPhase.Running) return;

                StopTimerLocked();
                facts = ProgressLocked() + $"; {(_meter.TotalBytes - _attemptStartBytes) / 1024} KB received in " +
                        $"{_clock.SinceStart.TotalSeconds:F0}s";
                _snapshot = SetupSnapshot.Failed(cause, _snapshot.Percent);
                _attemptStopped.TrySetResult(false);
                _retryCts?.Cancel();
                StartRechecksLocked();
            }

            _logger?.LogWarning(
                $"First-run setup did not finish — {cause} ({why}). {facts}. The setup group offers Retry; the " +
                "full ribbon stays hidden until setup succeeds.", SourceName);

            PublishIfChanged(force: true);
        }

        // ═══════════════════════════════════════════════════════════
        // Retry (ruling 1) — the button, or a returning connection
        // ═══════════════════════════════════════════════════════════

        public async Task RetryAsync()
        {
            if (Interlocked.CompareExchange(ref _retrying, 1, 0) != 0) return;

            try
            {
                // Only the single-flight gate and this phase check run on the caller's thread. Two callers - the
                // setup button's click and the AddinState.Changed subscriber - are on Excel's UI thread (a setup
                // check, #194 item 2, calls from the pool), and everything after the hop must not be: the timer,
                // the record, the probe, and each lane's synchronous prefix (a status-bar scope, the proxy lookup,
                // SQLite) (#56; merge gate on #79, must fix).
                if (!SetupSession.CanRetry(Snapshot.Phase)) return;

                await Track(Task.Run(() => RetryCoreAsync())).ConfigureAwait(false);
            }
            finally
            {
                Interlocked.Exchange(ref _retrying, 0);
            }
        }

        /// <summary>The retry itself, on the thread pool. Every exit leaves the phase decided.</summary>
        private async Task RetryCoreAsync()
        {
            CancellationToken ct;
            Task stopped;
            Task previous;

            try
            {
                if (!TryShutdownToken(out CancellationToken shutdown)) return;

                lock (_gate)
                {
                    if (!SetupSession.CanRetry(_snapshot.Phase)) return;

                    _retryCts?.Dispose();
                    _retryCts = CancellationTokenSource.CreateLinkedTokenSource(shutdown);
                    ct = _retryCts.Token;

                    // Only the ceiling while the probe is asked: nothing downloads yet, and a slow verdict is not
                    // a stall. The no-progress limit starts with the downloads, as it does on the boot (Begin).
                    StartAttemptLocked("retry", lanesStarted: false);
                    stopped = _attemptStopped.Task;
                    previous = _bootLanes;
                }

                PublishIfChanged(force: true);

                // 1. Let lanes the watchdog cancelled finish unwinding, briefly, before asking the same
                //    single-flight services again.
                if (previous != null && !previous.IsCompleted)
                    await Task.WhenAny(previous, Task.Delay(SetupSession.PreviousLanesGrace, ct)).ConfigureAwait(false);

                // 2. A confirmed connection first (#66; the owner's ruling of 2026-12-03). The download services
                //    skip their work unless the state is Online, so starting them on an unfinished probe would
                //    download nothing and fail with the wrong words. The probe's verdict ends this wait - joining a
                //    probe already running - bounded by the limit setup uses for "the connection has given out".
                //    No confirmed connection: say so; the automatic retry resumes once it is confirmed.
                if (_network != null && SetupConnectivity.ShouldProbeFirst(_state.Snapshot.Connectivity))
                    await Task.WhenAny(_network.RequestProbeAsync(userInvoked: true), Task.Delay(SetupConnectivity.VerdictWait, ct))
                              .ConfigureAwait(false);

                if (!SetupConnectivity.CanDownload(_state.Snapshot.Connectivity))
                {
                    Fail(SetupSession.OnNoConfirmedConnection().Cause, "no confirmed connection when Retry started");
                    return;
                }

                // 3. Only what has not arrived yet; from here the no-progress limit applies too.
                IReadOnlyList<SetupLane> lanes;
                lock (_gate)
                {
                    if (_snapshot.Phase != SetupPhase.Running) return;

                    lanes = SetupSession.RetryLanes(ProgressLocked());

                    // Written as begun before anything downloads, as Begin does on the boot. A first run whose boot
                    // found no connection never reached Begin, so its record is still missing; a retry cut off after
                    // the icon lane wrote its manifest, with no step arrived, then read as an install that predates
                    // the record, was written Complete, and setup never ran again (merge gate on #80, should fix).
                    _record = _record.Begin();
                    _store.Write(_record);
                    StartNoProgressLimitLocked("Setup retry: the connection is confirmed — the downloads are starting.");
                }

                var work = new List<Task>();
                if (lanes.Contains(SetupLane.Icons) && _icons != null) work.Add(_icons.SyncIconsInBackgroundAsync(ct));
                if (lanes.Contains(SetupLane.Data) && _sync != null) work.Add(RetryDataAsync(ct));

                var all = Track(Task.WhenAll(work));

                // When the watchdog stops this attempt the work is cancelled and finishes later on its own;
                // observe it so a cancellation fault cannot surface as an unobserved-task exception.
                _ = all.ContinueWith(
                    t => _logger?.LogDebug($"Setup retry work ended after its attempt: {t.Exception?.GetBaseException().Message}", SourceName),
                    CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);

                var winner = await Task.WhenAny(all, stopped).ConfigureAwait(false);

                if (winner == all)
                {
                    // Observe faults here; the lanes log their own failures, and the end-of-attempt check
                    // turns whatever did not arrive into the cause.
                    if (all.IsFaulted)
                        _logger?.LogWarning($"Setup retry: a step failed — {all.Exception?.GetBaseException().Message}", SourceName);
                    EvaluateAtEnd("the retry finished");
                }
            }
            catch (OperationCanceledException)
            {
                // The watchdog stopped this attempt (Fail cancels _retryCts and has already decided the
                // phase), or Excel is closing. Only the second needs nothing at all.
                if (!_shutdown.IsCancellationRequested)
                    Fail(SetupFailureCause.NoProgress, "the retry was cancelled");
            }
            catch (Exception ex)
            {
                _logger?.LogError("Setup retry failed.", ex, SourceName);
                Fail(SetupFailureCause.DownloadFailed, "the retry threw");
            }
        }

        /// <summary>
        /// The licence first when it has no verdict (ingestion is withheld without one), then the data lane
        /// with LIVE metadata: a cache-built registry holds no source links, so a retry on it would defer
        /// every source and download nothing (issue #30, 7A).
        /// </summary>
        private async Task RetryDataAsync(CancellationToken ct)
        {
            // The ingestion rule itself, not a re-derivation of it (merge gate on #79, should fix): SyncManager
            // withholds new ingestion exactly when IngestionTrustPolicy says so.
            if (_license != null && _security != null
                && IngestionTrustPolicy.ShouldWithholdIngestion((int)_security.Verification))
                await Task.WhenAny(_license.CheckLicenseAsync(forceRefresh: true), Task.Delay(LicenceBudget, ct))
                          .ConfigureAwait(false);

            ct.ThrowIfCancellationRequested();

            // SyncManager is single-flight. A refused run comes back as SyncOutcome.Busy, whose Report is a
            // completed, aborted report - never null - so busy is WasBusy and nothing else (merge gate on #79,
            // must fix; SyncBusyAnswerTests). The run this retry replaces may still be unwinding after the
            // watchdog cancelled it (a metadata sheet fetch takes no token: #71), so busy means "not yet", not
            // "failed". Ask again until the run is accepted; this attempt's watchdog still bounds the wait and
            // cancels the delay (Fail cancels _retryCts). No preflight: Retry probed the network itself.
            while ((await _sync.ExecuteAsync(SyncRequest.FullSync(isUserAction: false, forceMetaRefresh: true, includePreflight: false), ct)
                        .ConfigureAwait(false)).WasBusy)
            {
                _logger?.LogInfo("Setup retry: the previous data run is still finishing — starting as soon as it ends.", SourceName);
                await Task.Delay(BusyRetryDelay, ct).ConfigureAwait(false);
            }
        }

        private void OnAddinStateChanged(AddinSnapshot snap)
        {
            try
            {
                var now = snap.Connectivity;
                var before = _lastConnectivity;
                _lastConnectivity = now;

                if (!SetupSession.ShouldAutoRetry(before, now, Snapshot.Phase)) return;

                _logger?.LogInfo("Connection returned while setup was waiting — retrying setup.", SourceName);
                RetryAsync().ContinueWith(
                    t => _logger?.LogWarning($"Automatic setup retry failed: {t.Exception?.GetBaseException().Message}", SourceName),
                    CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
            }
            catch (Exception ex)
            {
                _logger?.LogWarning($"Setup could not react to a state change: {ex.Message}", SourceName);
            }
        }

        // ═══════════════════════════════════════════════════════════
        // The checks a failed setup runs by itself (#194 item 2)
        // ═══════════════════════════════════════════════════════════

        /// <summary>A failure starts a new series of checks, from the shortest wait.</summary>
        private void StartRechecksLocked()
        {
            _recheckSeries++;
            _rechecksRun = 0;
            _recheckFailed = false;
            ScheduleRecheckLocked();
        }

        /// <summary>The next check, after SetupRecheck's wait, on a thread-pool timer that fires once.</summary>
        private void ScheduleRecheckLocked()
        {
            StopRechecksLocked();
            if (_network == null || !TryShutdownToken(out _)) return;

            int series = _recheckSeries;
            _recheck = new Timer(_ => Track(RecheckAsync(series)), null, SetupRecheck.WaitBefore(_rechecksRun), Timeout.InfiniteTimeSpan);
        }

        private void StopRechecksLocked()
        {
            _recheck?.Dispose();
            _recheck = null;
        }

        /// <summary>
        /// A check acts only while its series is the latest, setup has failed, and Excel is not closing. Disposing the
        /// timer does not cancel a callback already queued, so a check that slipped past StopAsync stops here.
        /// </summary>
        private bool IsCurrentCheckLocked(int series, out CancellationToken shutdown)
        {
            shutdown = CancellationToken.None;
            return series == _recheckSeries && SetupSession.CanRetry(_snapshot.Phase) && TryShutdownToken(out shutdown);
        }

        /// <summary>One check: the quiet probe, then what SetupRecheck.After makes of its answer. Never throws.</summary>
        private async Task RecheckAsync(int series)
        {
            try
            {
                CancellationToken shutdown;
                lock (_gate)
                {
                    if (!IsCurrentCheckLocked(series, out shutdown)) return;
                }

                // StopAsync joins this task, and Excel's close waits on StopAsync on the UI thread. The probe takes no token
                // and can run about 16.5 s, so the wait for it ends when Excel closes - bounded the way a Retry's wait for
                // the verdict is, and a verdict later than that counts as no answer (merge gate on #220: code quality S1,
                // performance F1). A delay that ends by itself leaves no registration on the shutdown token behind.
                Task<bool> probe = _network.RecheckAsync();
                Task first = await Task.WhenAny(probe, Task.Delay(SetupConnectivity.VerdictWait, shutdown)).ConfigureAwait(false);
                bool answered = first == probe && await probe.ConfigureAwait(false);

                SetupRecheckAction action;
                int run;
                lock (_gate)
                {
                    // Setup may have moved on while the probe ran: a Retry, the automatic one that the probe's own answer
                    // started through OnAddinStateChanged, or Excel closing. Either way this series is over.
                    if (!IsCurrentCheckLocked(series, out _)) return;

                    action = SetupRecheck.After(answered, _recheckFailed);
                    run = ++_rechecksRun;
                    if (!answered) _recheckFailed = true;

                    if (action == SetupRecheckAction.CheckAgain) ScheduleRecheckLocked();
                    else StopRechecksLocked();
                }

                if (action == SetupRecheckAction.Retry)
                {
                    _logger?.LogInfo($"Setup check {run}: the connection answers again — retrying setup.", SourceName);
                    await RetryAsync().ConfigureAwait(false);
                }
                else if (action == SetupRecheckAction.Stop)
                {
                    _logger?.LogInfo(
                        "Setup check: the connection answers, so its return is not what setup is missing. The checks stop; " +
                        "Retry stays on the setup button.", SourceName);
                }
                else
                {
                    _logger?.LogInfo($"Setup check {run}: no answer — the next in {SetupRecheck.WaitBefore(run).TotalSeconds:F0}s.", SourceName);
                }
            }
            catch (Exception ex)
            {
                _logger?.LogWarning($"Setup check failed: {ex.Message}", SourceName);
            }
        }

        // ═══════════════════════════════════════════════════════════
        // Facts
        // ═══════════════════════════════════════════════════════════

        /// <summary>One look at the add-in, read under _gate, and what it means (SetupProgress).</summary>
        private SetupProgress ProgressLocked()
        {
            var snap = _state.Snapshot;

            // Data: only a report from THIS attempt counts — an older one describes a run that is over.
            var report = snap.DataSync?.LastReport;
            bool reportIsCurrent = SetupStepRules.IsFromThisAttempt(report, _reportAtAttemptStart);
            var data = new DataRunFacts(
                running: snap.DataSync?.Status == DataSyncStatus.Running,
                hasReport: reportIsCurrent,
                isAborted: reportIsCurrent && report.IsAborted,
                syncWithheld: reportIsCurrent && report.SyncWithheld,
                retryableFailures: reportIsCurrent ? report.RetryableFailures : 0);

            return SetupProgress.Of(new SetupObservation(
                _record, snap.Connectivity,
                snap.IconState, snap.IconsDownloaded, snap.IconsTotal, _icons?.LastSyncRetryableFailures ?? 0,
                _registry?.Count ?? 0,
                data, snap.DataEntitiesDone, snap.DataEntitiesTotal, snap.DataSync?.Status.ToString()));
        }

        /// <summary>
        /// Persists every newly arrived step, so a restart resumes instead of starting over, and treats any
        /// finished file, table or step as progress for the watchdog — "file progress" in ruling 3, beside
        /// the byte meter.
        /// </summary>
        private void RecordArrivalsLocked(SetupProgress progress)
        {
            var before = _record;
            _record = SetupSession.WithArrivals(_record, progress);
            bool recorded = !ReferenceEquals(before, _record);

            if (SetupSession.ShouldPersist(before, _record))
            {
                _store.Write(_record);
                _logger?.LogInfo($"Setup: arrived so far — {Describe(_record.CompletedSteps)}.", SourceName);
            }

            var counters = progress.Observation.Counters;
            if (SetupSession.Moved(_highWater, counters, recorded)) _clock.StepProgressed();
            _highWater = _highWater.HighWater(counters);
        }

        // ═══════════════════════════════════════════════════════════
        // Publishing (ruling 10B: an event only the ribbon listens to)
        // ═══════════════════════════════════════════════════════════

        private void PublishIfChanged(bool force)
        {
            SetupSnapshot snap;
            lock (_gate)
            {
                snap = _snapshot;
                if (!force && snap.LooksSameAs(_published, Core.UI.FirstRunSetupView.LongWaitAfter)) return;
                _published = snap;
            }

            if (_uiContext != null)
            {
                // Read the subscriber list at delivery time, as AddinStateService does: a ribbon that
                // subscribes a moment after a publish still gets the next one, and never a stale list.
                _uiContext.Post(_ => Deliver(snap), null);
            }
            else
            {
                Deliver(snap);
            }
        }

        private void Deliver(SetupSnapshot snap)
        {
            var handler = Changed;
            if (handler == null) return;

            try { handler(snap); }
            catch (Exception ex) { _logger?.LogError("Setup snapshot delivery failed.", ex, SourceName); }
        }

        // ═══════════════════════════════════════════════════════════
        // Helpers and teardown
        // ═══════════════════════════════════════════════════════════

        private void StopTimerLocked()
        {
            _timer?.Dispose();
            _timer = null;
        }

        /// <summary>Remembers work the coordinator started by itself, for StopAsync. Returns it unchanged.</summary>
        private Task Track(Task task)
        {
            lock (_workGate)
            {
                _work.RemoveAll(t => t.IsCompleted);
                _work.Add(task);
            }
            return task;
        }

        public Task StopAsync()
        {
            lock (_gate)
            {
                StopTimerLocked();
                StopRechecksLocked();
                _attemptStopped.TrySetResult(false);
            }

            try { _shutdown.Cancel(); }
            catch (ObjectDisposedException ex) { _logger?.LogDebug($"Setup shutdown token already gone: {ex.Message}", SourceName); }

            Task[] pending;
            lock (_workGate) pending = _work.Where(t => !t.IsCompleted).ToArray();

            if (pending.Length == 0) return Task.CompletedTask;

            // Never faults: cancelled or failed work is the expected end of work stopped at shutdown.
            return Task.WhenAll(pending).ContinueWith(
                _ => { }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }

        /// <summary>
        /// The shutdown token, unless Excel is already closing (cancelled, or disposed by Dispose). Work that
        /// would start after that point is simply not started.
        /// </summary>
        private bool TryShutdownToken(out CancellationToken token)
        {
            try
            {
                token = _shutdown.Token;
                return !token.IsCancellationRequested;
            }
            catch (ObjectDisposedException)
            {
                token = CancellationToken.None;
                return false;
            }
        }

        private static TaskCompletionSource<bool> NewStopSignal()
            => new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);


        private static string Describe(IEnumerable<SetupStep> steps)
        {
            var list = steps?.ToList() ?? new List<SetupStep>();
            return list.Count == 0 ? "nothing" : string.Join(", ", list);
        }

        public void Dispose()
        {
            try { _state.Changed -= OnAddinStateChanged; }
            catch (Exception ex) { _logger?.LogDebug($"Setup unsubscribe failed: {ex.Message}", SourceName); }

            lock (_gate)
            {
                StopTimerLocked();
                StopRechecksLocked();
                _attemptStopped.TrySetResult(false);
            }

            try { _shutdown.Cancel(); }
            catch (ObjectDisposedException ex) { _logger?.LogDebug($"Setup shutdown token already gone: {ex.Message}", SourceName); }

            _retryCts?.Dispose();
            _shutdown.Dispose();
            Changed = null;
        }
    }
    // ════════════════════════════════════════════════════════════════════════════════════════════════
    // MOCK (#225, stage 4). Branch mock/225-refused-save NEVER MERGES.
    // Shows the ribbon one setup state, named in %TEMP%\mbix-mock-setup-state.txt (a SetupFailureCause name,
    // Running or RunningEarly), so the study can draw it in Excel. Only the ribbon holds this wrapper: the
    // Bootstrapper keeps the real coordinator, so nothing is downloaded, recorded or retried because of it.
    //
    // After the second stage 5 review (should fix 2): Retry on a failed state shows setup running again, as
    // the build's Retry does (a new attempt at elapsed zero), holds it for RetryHold so it can be drawn, then
    // fails the same way, as a refused save does when nothing was fixed. Each change is posted to Excel's UI
    // thread, as the coordinator's are; nothing waits on that thread.
    // ════════════════════════════════════════════════════════════════════════════════════════════════
    internal sealed class StudyMockSetup : IFirstRunSetup
    {
        private static readonly TimeSpan RetryHold = TimeSpan.FromSeconds(10);

        // MOCK (#225, SF2; D4/D5 of 2026-12-08): a refused save that nothing fixed fails at once under the
        // owner's design (every Retry checks storage first, comment 7507011971), so its Retry fails after a
        // moment; a connection failure waits for the probe or the downloads, so its Retry holds for RetryHold.
        // Each attempt is counted, as the failed state's third line needs.
        private static readonly TimeSpan InstantFail = TimeSpan.FromMilliseconds(150);
        private int _attempts = 1;

        private readonly IFirstRunSetup _real;
        private readonly SetupSnapshot _failed;     // what a Retry fails back into; null for a running state
        private readonly SynchronizationContext _ui;
        private readonly ILoggerService _logger;
        private SetupSnapshot _current;
        private int _retrying;

        private StudyMockSetup(IFirstRunSetup real, SetupSnapshot shown, ILoggerService logger)
        {
            _real = real;
            _current = shown;
            _failed = shown.Phase == SetupPhase.Failed ? shown : null;
            _logger = logger;
            // Wrap runs on Excel's UI thread (the ribbon's constructor), as the coordinator's constructor does.
            _ui = SynchronizationContext.Current ?? new System.Windows.Forms.WindowsFormsSynchronizationContext();
            Current = this;
            if (_failed != null) mbiXaddin.Core.UI.StudyMockLive.FailedBefore = true;
        }

        /// <summary>MOCK (#225 stage 4, 2026-12-09): the one instance, for the ribbon's live file.</summary>
        public static StudyMockSetup Current { get; private set; }

        /// <summary>
        /// MOCK (#225 SF2, #237 S7; 2026-12-09): "phase=running|auto|failed|done", "percent=N", "elapsed=N" and
        /// "cause=Name" in %TEMP%\mbix-mock-live.txt publish one snapshot. "auto" is an automatic retry after a
        /// failure; "running" is the first attempt of a first run. Called on Excel's UI thread by the ribbon's timer.
        /// </summary>
        public void PublishLive(string phase, int percent, int elapsedSeconds, string causeName)
        {
            var elapsed = TimeSpan.FromSeconds(Math.Max(0, elapsedSeconds));
            switch ((phase ?? string.Empty).ToLowerInvariant())
            {
                case "running":
                    mbiXaddin.Core.UI.StudyMockLive.FailedBefore = false;
                    Publish(SetupSnapshot.Running(percent, elapsed));
                    break;
                case "auto":
                    mbiXaddin.Core.UI.StudyMockLive.FailedBefore = true;
                    Publish(SetupSnapshot.Running(percent, elapsed));
                    break;
                case "failed":
                    SetupFailureCause cause;
                    if (!Enum.TryParse(causeName ?? string.Empty, true, out cause))
                        cause = _failed?.Cause ?? SetupFailureCause.Offline;
                    mbiXaddin.Core.UI.StudyMockLive.FailedBefore = true;
                    Publish(SetupSnapshot.Failed(cause, percent));
                    break;
                // MOCK (#225, the owner's "mbi" tab of 2026-12-09): "done" finishes setup in the background, as a
                // later success does, so the pictures show where Office goes when the selected mbi tab empties.
                case "done":
                    Publish(SetupSnapshot.Succeeded);
                    break;
                default:
                    return;
            }
            _logger?.LogWarning("MOCK #225: live phase " + phase + " " + percent + "% elapsed=" + elapsedSeconds
                                + "s cause=" + causeName, "SetupMock");
        }

        public static IFirstRunSetup Wrap(IFirstRunSetup real, ILoggerService logger)
        {
            try
            {
                string path = Path.Combine(Path.GetTempPath(), "mbix-mock-setup-state.txt");
                if (!File.Exists(path)) return real;

                string name = File.ReadAllText(path).Trim();

                // After stage 5 (S4): setup running past its long-wait line, the widest running state, so the
                // study can draw the group open at a width where a failure then folds it.
                if (string.Equals(name, "Running", StringComparison.OrdinalIgnoreCase))
                {
                    logger?.LogWarning("MOCK #225: the ribbon shows setup running, past its long-wait line.", "SetupMock");
                    return new StudyMockSetup(real, SetupSnapshot.Running(40, TimeSpan.FromSeconds(30)), logger);
                }

                // After the second stage 5 review (#232 item 3): setup running before its long-wait line, the
                // line a Retry shows first, so the study can measure where Office collapses it.
                if (string.Equals(name, "RunningEarly", StringComparison.OrdinalIgnoreCase))
                {
                    logger?.LogWarning("MOCK #225: the ribbon shows setup running, before its long-wait line.", "SetupMock");
                    return new StudyMockSetup(real, SetupSnapshot.Running(40, TimeSpan.FromSeconds(3)), logger);
                }

                // MOCK (#237; never merges): setup stays real here; StudyMockIconSync below shows the shared bar
                // on its two surfaces outside the Setup group.
                if (string.Equals(name, "IconSync", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(name, "IconSyncStill", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(name, "IconSyncTicking", StringComparison.OrdinalIgnoreCase))
                    return real;

                SetupFailureCause cause;
                if (!Enum.TryParse(name, out cause) || cause == SetupFailureCause.None)
                {
                    logger?.LogWarning("MOCK #225: unknown state '" + name + "' - the real setup is shown.", "SetupMock");
                    return real;
                }

                logger?.LogWarning("MOCK #225: the ribbon shows the failed setup state '" + cause + "'.", "SetupMock");
                return new StudyMockSetup(real, SetupSnapshot.Failed(cause, 66), logger);
            }
            catch (Exception ex)
            {
                logger?.LogWarning("MOCK #225: " + ex.Message + " - the real setup is shown.", "SetupMock");
                return real;
            }
        }

        public bool IsSetupNeeded => true;
        public bool IsActive => true;
        public SetupSnapshot Snapshot => Volatile.Read(ref _current);

        public event Action<SetupSnapshot> Changed;

        public void Begin() { }
        public void ReportOffline() { }
        public Task<bool> SuperviseAsync(Task lanes, int afterSuccessMs, CancellationToken ct) => Task.FromResult(true);

        public Task RetryAsync()
        {
            if (_failed == null || Snapshot.Phase != SetupPhase.Failed) return Task.FromResult(0);
            if (Interlocked.CompareExchange(ref _retrying, 1, 0) != 0) return Task.FromResult(0);

            int attempts = Interlocked.Increment(ref _attempts);
            DateTime startedAt = DateTime.Now;
            bool atOnce = mbiXaddin.Core.UI.SetupCopy.IsRefusedSave(_failed.Cause);

            _logger?.LogWarning("MOCK #225: Retry pressed - setup runs again, then fails "
                                + (atOnce ? "at once" : "after " + RetryHold.TotalSeconds + " s")
                                + " as '" + _failed.Cause + "' (attempt " + attempts + ").", "SetupMock");
            Publish(SetupSnapshot.Running(40, TimeSpan.Zero));
            Task.Delay(atOnce ? InstantFail : RetryHold).ContinueWith(_ =>
            {
                Publish(SetupSnapshot.Failed(_failed.Cause, _failed.Percent, attempts, startedAt));
                Interlocked.Exchange(ref _retrying, 0);
            }, TaskScheduler.Default);
            return Task.FromResult(0);
        }

        public Task StopAsync() => Task.FromResult(0);

        private void Publish(SetupSnapshot snap)
        {
            Volatile.Write(ref _current, snap);
            _ui.Post(_ =>
            {
                var handler = Changed;
                handler?.Invoke(snap);
            }, null);
        }
    }

    // ════════════════════════════════════════════════════════════════════════════════════════════════
    // MOCK (#237). Branch mock/237-bar-lines NEVER MERGES.
    // The shared text bar has two surfaces besides the Setup group, and both appear only after setup: Excel's
    // status bar during work the user started, and the icon button's SuperTip while icons sync. With the state
    // "IconSync", once start-up has ended (the status bar is no longer silent), this shows both as a user's icon
    // sync draws them at 12 of 30 files: the icon state is set to Syncing, and a user-action status scope
    // "Icon Sync" reports 40 % in the icon service's own words (IconService.cs:526), with a file name taken from
    // Icons/icons_map.json. Nothing is downloaded. A two-second timer puts either back if other work changes it;
    // it never waits on Excel's UI thread.
    // ════════════════════════════════════════════════════════════════════════════════════════════════
    internal static class StudyMockIconSync
    {
        private const int Total = 30;
        private const int Done = 12;                                        // 40 %, as in the Setup group's mock
        private const string Item = "btnSubscription/shield-search.png";    // from Icons/icons_map.json

        private static System.Threading.Timer _timer;          // held here so it is not collected
        private static IDisposable _userAction;                // held: the status bar shows only a user's work
        private static mbiXaddin.Infrastructure.UI.IStatusScope _scope;
        private static int _busy;
        private static bool _still;                            // MOCK (#237): "IconSyncStill", set once
        private static bool _ticking;                          // MOCK (#237): "IconSyncTicking", one file a second
        private static int _done = Done;

        public static void StartIfAsked(
            IAddinState state, mbiXaddin.Infrastructure.UI.IStatusBarService statusBar, ILoggerService logger)
        {
            try
            {
                if (state == null || statusBar == null) return;

                string path = Path.Combine(Path.GetTempPath(), "mbix-mock-setup-state.txt");
                if (!File.Exists(path)) return;
                string name = File.ReadAllText(path).Trim();

                // MOCK (#237, 2026-12-08): "IconSyncStill" sets the icon state once, with no user action, no
                // status scope and no timer after it. In the first picture session the icon button's tooltip
                // would not open under "IconSync", and the other buttons of its group showed no hover either;
                // this state takes away everything the mock adds but the state itself, to see whether they did it.
                if (string.Equals(name, "IconSyncStill", StringComparison.OrdinalIgnoreCase))
                {
                    _still = true;
                    logger?.LogWarning("MOCK #237: icons are shown syncing, 12 of 30 files, set once.", "SetupMock");
                    _timer = new System.Threading.Timer(_ => Tick(state, statusBar, logger), null, 2000, 2000);
                    return;
                }
                // MOCK (#237, 2026-12-09): "IconSyncTicking" moves the sync on by one file a second, from 12 of 30,
                // starting again at 12 after 30, so the picture can show what an open tooltip does when a real sync
                // reports its next file (the live-tick state). "IconSync" holds 12 of 30 and never moves.
                if (string.Equals(name, "IconSyncTicking", StringComparison.OrdinalIgnoreCase))
                {
                    _ticking = true;
                    logger?.LogWarning("MOCK #237: icons are shown syncing, one more file each second.", "SetupMock");
                    _timer = new System.Threading.Timer(_ => Tick(state, statusBar, logger), null, 2000, 1000);
                    return;
                }
                if (!string.Equals(name, "IconSync", StringComparison.OrdinalIgnoreCase)) return;

                logger?.LogWarning("MOCK #237: icons are shown syncing, 12 of 30 files, once start-up ends.", "SetupMock");
                _timer = new System.Threading.Timer(_ => Tick(state, statusBar, logger), null, 2000, 2000);
            }
            catch (Exception ex)
            {
                logger?.LogWarning("MOCK #237: " + ex.Message, "SetupMock");
            }
        }

        private static void Tick(
            IAddinState state, mbiXaddin.Infrastructure.UI.IStatusBarService statusBar, ILoggerService logger)
        {
            if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0) return;
            try
            {
                if (statusBar.IsSilent) return;   // start-up has not ended yet

                if (_still)
                {
                    state.SetIconSyncProgress(Total, Done);
                    state.SetIconSyncStatus(IconSyncStatus.Syncing);
                    _timer?.Dispose();             // once: nothing puts it back afterwards
                    return;
                }

                if (_ticking)
                {
                    _done = _done >= Total ? Done : _done + 1;
                    state.SetIconSyncProgress(Total, _done);
                    state.SetIconSyncStatus(IconSyncStatus.Syncing);
                    if (_scope == null)
                    {
                        _userAction = state.BeginUserAction();
                        _scope = statusBar.BeginScope("Icon Sync");
                    }
                    _scope.ReportProgress(_done * 100 / Total, "Processing Assets", "Item: " + Item);
                    return;
                }

                var snap = state.Snapshot;
                if (snap.IconState != IconSyncStatus.Syncing || snap.IconsTotal != Total || snap.IconsDownloaded != Done)
                {
                    state.SetIconSyncProgress(Total, Done);
                    state.SetIconSyncStatus(IconSyncStatus.Syncing);
                }

                if (_scope == null)
                {
                    _userAction = state.BeginUserAction();
                    _scope = statusBar.BeginScope("Icon Sync");
                }
                _scope.ReportProgress(Done * 100 / Total, "Processing Assets", "Item: " + Item);
            }
            catch (Exception ex)
            {
                logger?.LogWarning("MOCK #237: " + ex.Message, "SetupMock");
            }
            finally
            {
                Interlocked.Exchange(ref _busy, 0);
            }
        }
    }
}
