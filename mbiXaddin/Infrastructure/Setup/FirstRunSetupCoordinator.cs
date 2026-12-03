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
 * WHAT IT DOES NOT DO. It decides nothing itself: every rule is a pure class proven in UI.Tests
 * (SetupRecordPolicy, SetupStepRules, SetupWatchdog, SetupProgressMath). This file gathers the facts,
 * applies those rules, and owns the clock, the file and the threads.
 *
 * THREADS. The watchdog ticks on a thread-pool timer once a second; Retry runs on the pool; the record is
 * written from either. Every mutation of the session happens under _gate, and the event is posted to the
 * UI context captured at construction — the container builds this on the UI thread, because the
 * Bootstrapper resolves it in Initialize, before the pipeline starts.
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

        /// <summary>The boot pipeline found no connection: there is nothing to wait for.</summary>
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
    }

    public sealed class FirstRunSetupCoordinator : IFirstRunSetup, IDisposable
    {
        private const string SourceName = "Setup";

        private static readonly TimeSpan Tick = TimeSpan.FromSeconds(1);
        private static readonly TimeSpan ProbeBudget = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan LicenceBudget = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan PreviousAttemptGrace = TimeSpan.FromSeconds(5);
        private static readonly TimeSpan BusyRetryDelay = TimeSpan.FromSeconds(2);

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
        private int _lastIconsDone, _lastDataDone, _lastRegistered;

        // False while the boot is still on its local stages (licence seed, registry prime, the probe).
        // Until the lanes start there is nothing to download, so only the ceiling applies: the no-progress
        // limit would otherwise fire on a slow probe before a single download had begun.
        private bool _lanesStarted;
        private TaskCompletionSource<bool> _attemptStopped = NewStopSignal();
        private CancellationTokenSource _retryCts;
        private Timer _timer;
        private int _retrying;

        // The boot lanes, kept so a Retry gives the cancelled ones a moment to finish before starting the same
        // services again: SyncManager is single-flight, and a run still unwinding would turn the retry away.
        private Task _bootLanes;
        private ConnectivityStatus _lastConnectivity = ConnectivityStatus.Unknown;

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

                    _record = _store.Read();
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
                if (_snapshot.Phase == SetupPhase.Succeeded) return;

                _record = _record.Begin();
                _store.Write(_record);

                if (_snapshot.Phase == SetupPhase.Failed)
                {
                    // The wait already ended (the ceiling, before the boot reached its lanes). The lanes are
                    // starting anyway, so watch them as a fresh attempt rather than ignore what they bring.
                    StartAttemptLocked("the boot lanes started after the wait had ended", lanesStarted: true);
                }
                else
                {
                    _lanesStarted = true;
                    _clock.StepProgressed();
                    _logger?.LogInfo("Setup: the download lanes are starting.", SourceName);
                }
            }

            PublishIfChanged(force: true);
        }

        public void ReportOffline()
        {
            if (!IsSetupNeeded) return;
            Fail(SetupFailureCause.Offline, "the boot found no connection");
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

            // The attempt stopped. A watchdog failure means the lanes must be cancelled; a success means
            // only that setup no longer needs them, and the rest get the ordinary fixed bound.
            if (Snapshot.Phase == SetupPhase.Succeeded)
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
            _lastIconsDone = _lastDataDone = _lastRegistered = 0;
            _attemptStopped = NewStopSignal();
            _snapshot = SetupSnapshot.Running(BaselinePercent(), TimeSpan.Zero);

            _timer?.Dispose();
            _timer = new Timer(_ => SafeTick(), null, Tick, Tick);

            _logger?.LogInfo(
                $"Setup attempt {_attempt} started ({why}). Waiting for: {Describe(SetupRequirements.Required)}; " +
                $"already arrived: {Describe(_record.CompletedSteps)}. Stops after " +
                $"{SetupWatchdog.NoProgressLimit.TotalSeconds:F0}s without progress or " +
                $"{SetupWatchdog.Ceiling.TotalMinutes:F0} min in all.", SourceName);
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

        /// <summary>One look at the facts: record what arrived, move the bar, ask the watchdog.</summary>
        private void Evaluate()
        {
            SetupFailureCause? fail = null;
            bool succeed = false;

            lock (_gate)
            {
                if (_snapshot.Phase != SetupPhase.Running) return;

                var facts = GatherLocked();
                RecordArrivalsLocked(facts);

                if (facts.AllArrived)
                {
                    succeed = true;
                }
                else
                {
                    // Both intervals on the Stopwatch clock: the attempt's own, and the meter's for the last byte.
                    var verdict = _clock.Verdict(_meter.LastActivityTimestamp, _lanesStarted);

                    if (verdict != SetupWatchdogVerdict.KeepWaiting)
                        fail = SetupStepRules.CauseOf(facts.Offline, verdict, facts.DataWithheld);
                    else
                        _snapshot = SetupSnapshot.Running(
                            SetupProgressMath.Monotonic(_snapshot.Percent, facts.Percent), _clock.SinceStart);
                }
            }

            if (succeed) Succeed();
            else if (fail.HasValue) Fail(fail.Value, "the watchdog stopped the attempt");
            else PublishIfChanged(force: false);
        }

        /// <summary>The lanes of this attempt have all finished: whatever has not arrived now, will not.</summary>
        private void EvaluateAtEnd(string why)
        {
            SetupFailureCause? fail = null;
            bool succeed = false;

            lock (_gate)
            {
                if (_snapshot.Phase != SetupPhase.Running) return;

                var facts = GatherLocked();
                RecordArrivalsLocked(facts);

                if (facts.AllArrived) succeed = true;
                else fail = SetupStepRules.CauseOf(facts.Offline, SetupWatchdogVerdict.KeepWaiting, facts.DataWithheld);
            }

            if (succeed) Succeed();
            else if (fail.HasValue) Fail(fail.Value, why + " with steps missing");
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
                var fetch = _assets.CheckAndDownloadAsync(force: false, ct: shutdown);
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
                var gathered = GatherLocked();
                facts = gathered + $"; {(_meter.TotalBytes - _attemptStartBytes) / 1024} KB received in " +
                        $"{_clock.SinceStart.TotalSeconds:F0}s";
                _snapshot = SetupSnapshot.Failed(cause, _snapshot.Percent);
                _attemptStopped.TrySetResult(false);
                _retryCts?.Cancel();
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
                // Only the single-flight gate and this phase check run on the caller's thread. Both callers - the
                // setup button's click and the AddinState.Changed subscriber - are on Excel's UI thread, and
                // everything after the hop must not be: the timer, the record, the probe, and each lane's
                // synchronous prefix (a status-bar scope, the proxy lookup, SQLite) (#56; merge gate on #79,
                // must fix).
                if (Snapshot.Phase != SetupPhase.Failed) return;

                await Task.Run(() => RetryCoreAsync()).ConfigureAwait(false);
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
                    if (_snapshot.Phase != SetupPhase.Failed) return;

                    _retryCts?.Dispose();
                    _retryCts = CancellationTokenSource.CreateLinkedTokenSource(shutdown);
                    ct = _retryCts.Token;

                    StartAttemptLocked("retry", lanesStarted: true);
                    stopped = _attemptStopped.Task;
                    previous = _bootLanes;
                }

                PublishIfChanged(force: true);

                // 1. Let lanes the watchdog cancelled finish unwinding, briefly, before asking the same
                //    single-flight services again.
                if (previous != null && !previous.IsCompleted)
                    await Task.WhenAny(previous, Task.Delay(PreviousAttemptGrace, ct)).ConfigureAwait(false);

                // 2. Look before downloading: a machine confirmed offline fails at once, with the right words.
                //    A probe that did not conclude (Unknown, Checking) is not proof of offline: the downloads
                //    go ahead and the watchdog judges them.
                if (_network != null && !_state.Snapshot.IsOnline)
                    await Task.WhenAny(_network.RequestProbeAsync(userInvoked: true), Task.Delay(ProbeBudget, ct))
                              .ConfigureAwait(false);

                if (_state.Snapshot.Connectivity == ConnectivityStatus.Offline)
                {
                    Fail(SetupFailureCause.Offline, "still no connection when Retry started");
                    return;
                }

                // 3. Only what has not arrived yet.
                bool iconsMissing, dataMissing;
                lock (_gate)
                {
                    var facts = GatherLocked();
                    iconsMissing = !facts.IconsArrived;
                    dataMissing = !facts.MetadataArrived || !facts.DataArrived;
                }

                var work = new List<Task>();
                if (iconsMissing && _icons != null) work.Add(_icons.SyncIconsInBackgroundAsync(ct));
                if (dataMissing && _sync != null) work.Add(RetryDataAsync(ct));

                var all = Task.WhenAll(work);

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
            if (_license != null && _security != null && _security.Verification == TierVerification.Unverified)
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

                if (now != ConnectivityStatus.Online || before == ConnectivityStatus.Online) return;
                if (Snapshot.Phase != SetupPhase.Failed) return;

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
        // Facts
        // ═══════════════════════════════════════════════════════════

        private sealed class Facts
        {
            public bool IconsArrived, MetadataArrived, DataArrived, Offline, DataWithheld;
            public int Percent, IconsDone, IconsTotal, DataDone, DataTotal, Registered, IconRetryable, DataRetryable;
            public string IconState, DataState;

            public bool AllArrived => IconsArrived && MetadataArrived && DataArrived;

            public override string ToString()
                => $"icons {(IconsArrived ? "arrived" : $"{IconsDone}/{IconsTotal} ({IconState}, retryable {IconRetryable})")}, " +
                   $"metadata {(MetadataArrived ? "arrived" : "missing")}, " +
                   $"data {(DataArrived ? "arrived" : $"{DataDone}/{DataTotal} ({DataState}, retryable {DataRetryable})")}" +
                   (Offline ? ", offline" : string.Empty) + (DataWithheld ? ", licence not verified" : string.Empty);
        }

        private Facts GatherLocked()
        {
            var snap = _state.Snapshot;
            var f = new Facts
            {
                Offline = snap.Connectivity == ConnectivityStatus.Offline,
                IconsDone = snap.IconsDownloaded,
                IconsTotal = snap.IconsTotal,
                IconState = snap.IconState.ToString(),
                IconRetryable = _icons?.LastSyncRetryableFailures ?? 0,
                Registered = _registry?.Count ?? 0,
                DataDone = snap.DataEntitiesDone,
                DataTotal = snap.DataEntitiesTotal,
                DataState = snap.DataSync?.Status.ToString()
            };

            // Icons: arrived now, or on an earlier start (the record keeps it across restarts).
            f.IconsArrived = _record.HasStep(SetupStep.Icons)
                             || SetupStepRules.IconsArrived(snap.IconState, f.IconRetryable);

            f.MetadataArrived = _record.HasStep(SetupStep.Metadata) || SetupStepRules.MetadataArrived(f.Registered);

            // Data: only a report from THIS attempt counts — an older one describes a run that is over.
            var report = snap.DataSync?.LastReport;
            bool reportIsCurrent = SetupStepRules.IsFromThisAttempt(report, _reportAtAttemptStart);
            var dataFacts = new DataRunFacts(
                running: snap.DataSync?.Status == DataSyncStatus.Running,
                hasReport: reportIsCurrent,
                isAborted: reportIsCurrent && report.IsAborted,
                syncWithheld: reportIsCurrent && report.SyncWithheld,
                retryableFailures: reportIsCurrent ? report.RetryableFailures : 0);
            f.DataRetryable = dataFacts.RetryableFailures;
            f.DataWithheld = dataFacts.SyncWithheld;
            f.DataArrived = _record.HasStep(SetupStep.Data) || SetupStepRules.DataArrived(dataFacts);

            // One bar across the explicit list, in its order.
            var fractions = new Dictionary<SetupStep, double>
            {
                [SetupStep.Icons] = SetupProgressMath.Fraction(f.IconsArrived, f.IconsDone, f.IconsTotal),
                [SetupStep.Metadata] = f.MetadataArrived ? 1.0 : 0.0,
                [SetupStep.Data] = SetupProgressMath.Fraction(f.DataArrived, f.DataDone, f.DataTotal)
            };
            f.Percent = SetupProgressMath.Percent(SetupRequirements.Required.Select(s => fractions[s]));
            return f;
        }

        /// <summary>
        /// Persists every newly arrived step, so a restart resumes instead of starting over, and treats any
        /// finished file, table or step as progress for the watchdog — "file progress" in ruling 3, beside
        /// the byte meter.
        /// </summary>
        private void RecordArrivalsLocked(Facts f)
        {
            var before = _record;
            if (f.IconsArrived) _record = _record.WithStep(SetupStep.Icons);
            if (f.MetadataArrived) _record = _record.WithStep(SetupStep.Metadata);
            if (f.DataArrived) _record = _record.WithStep(SetupStep.Data);

            if (!ReferenceEquals(before, _record) && _record.State != SetupRecordState.Complete)
            {
                _store.Write(_record);
                _logger?.LogInfo($"Setup: arrived so far — {Describe(_record.CompletedSteps)}.", SourceName);
            }

            bool moved = f.IconsDone > _lastIconsDone || f.DataDone > _lastDataDone || f.Registered > _lastRegistered
                         || !ReferenceEquals(before, _record);
            if (moved) _clock.StepProgressed();

            _lastIconsDone = Math.Max(_lastIconsDone, f.IconsDone);
            _lastDataDone = Math.Max(_lastDataDone, f.DataDone);
            _lastRegistered = Math.Max(_lastRegistered, f.Registered);
        }

        private int BaselinePercent()
            => SetupProgressMath.Percent(SetupRequirements.Required.Select(s => _record.HasStep(s) ? 1.0 : 0.0));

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
                _attemptStopped.TrySetResult(false);
            }

            try { _shutdown.Cancel(); }
            catch (ObjectDisposedException ex) { _logger?.LogDebug($"Setup shutdown token already gone: {ex.Message}", SourceName); }

            _retryCts?.Dispose();
            _shutdown.Dispose();
            Changed = null;
        }
    }

    /// <summary>
    /// Reads and writes the setup record (Core/Setup/FirstRunSetup.cs) at %LOCALAPPDATA%\MBI\mbiXaddin\setup.json,
    /// beside the icon set it describes. Local, not roaming: the icon set is per machine.
    /// </summary>
    internal sealed class SetupRecordStore
    {
        private readonly string _path;
        private readonly ILoggerService _logger;

        public SetupRecordStore(string path, ILoggerService logger)
        {
            _path = path;
            _logger = logger;
        }

        public SetupRecord Read()
        {
            try
            {
                return File.Exists(_path) ? SetupRecord.Parse(File.ReadAllText(_path)) : SetupRecord.Missing;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Unreadable reads as Missing, which hands the decision to the legacy rule: an existing
                // install keeps its ribbon, a fresh one is still set up.
                _logger?.LogWarning($"Setup record unreadable ({ex.GetType().Name}) — treating it as missing.", "Setup");
                return SetupRecord.Missing;
            }
        }

        /// <summary>
        /// Write-then-replace, so a crash mid-write leaves the previous record rather than a torn one. A write
        /// that fails costs a resume (setup runs again next start), never a lock-out, so it is logged and absorbed.
        /// </summary>
        public void Write(SetupRecord record)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path));
                string temp = _path + ".tmp";
                File.WriteAllText(temp, record.Serialize());

                if (File.Exists(_path)) File.Replace(temp, _path, null);
                else File.Move(temp, _path);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                _logger?.LogWarning($"Setup record could not be saved ({ex.GetType().Name}: {ex.Message}).", "Setup");
            }
        }
    }
}
