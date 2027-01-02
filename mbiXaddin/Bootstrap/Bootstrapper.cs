// Bootstrapper.cs — Core startup/shutdown orchestrator: resolves services from the DI container
// and runs the add-in boot sequence in order.

using mbiXaddin.Core;
using mbiXaddin.Core.Assets;
using mbiXaddin.Infrastructure.Icon;
using mbiXaddin.Core.Logging;
using mbiXaddin.Core.Modules;
using mbiXaddin.Core.Security;
using mbiXaddin.Core.Setup;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Security;
using mbiXaddin.Infrastructure.Services;
using mbiXaddin.Infrastructure.Setup;
using mbiXaddin.Infrastructure.Telemetry;
using mbiXaddin.Infrastructure.UI;
using mbiXaddin.Infrastructure.Update;
using mbiXaddin.UI.Commands;
using mbiXaddin.UI.Modules;
using mbiXaddin.UI.TaskPane;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.Bootstrap
{

    public static class Bootstrapper
    {
        private const string SourceName = "Bootstrapper";

        // ─── Strict per-stage time limits (in milliseconds) ───
        private const int LicenseCacheSeedTimeoutMs = 10_000;
        private const int RegistryPrimeTimeoutMs = 15_000;
        private const int NetworkProbeTimeoutMs = 10_000;
        private const int IconManifestTimeoutMs = 10_000;
        private const int LicenseCheckTimeoutMs = BootLimits.LicenseCheckMs;
        /// <summary>Extra wait for a late licence verdict AFTER a sync was withheld for an unknown tier.</summary>
        private const int LicenseVerdictGraceMs = 15_000;
        private const int CloudSyncTimeoutMs = 50_000;
        private const int ReconnectDebounceMs = 3_000;
        private const int ReconnectSyncTimeoutMs = 15_000;


        // ─── Run guards (Atomic Guards) ───
        private static int _isRunning = 0;
        private static int _isPipelineRunning = 0;
        private static int _isReconnecting = 0;
        private static CancellationTokenSource _cts;

        // 4-A: background work tracked so Shutdown can JOIN it (bounded) after cancelling, instead
        // of letting AddinServices.Shutdown dispose IconService & friends underneath still-running
        // sync code (ObjectDisposedException / disposed-image races).
        private static Task _pipelineTask;
        private static Task _reconnectTask;

        // ─── User interface context ───
        private static SynchronizationContext _capturedContext;
        /// <summary>
        /// The UI context <see cref="CaptureContext"/> captured at start-up; null when none could be captured, and
        /// after shutdown. The module bridge hands it to each module, so a module's posts reach Excel's UI thread
        /// whatever context is current at a press (design 2.2.3).
        /// </summary>
        internal static SynchronizationContext UiContext => _capturedContext;

        // ─── Service references ───
        private static INetworkMonitor _network;
        private static ILoggerService _logger;
        private static IAddinState _state;
        private static IStatusBarService _statusBar;
        private static ILicenseService _license;
        private static IUpdateService _updateService;
        private static IIconService _icons;
        private static IAssetService _assets;
        private static UpdatePromptService _updatePrompt;

        // The one owner of the first-run setup session (issue #30, ruling 5A). Resolved in Initialize, on the
        // UI thread, so the coordinator captures the UI context its ribbon event is posted to.
        private static IFirstRunSetup _setup;

        /// <summary>
        /// Bridges the required-update pane to the ribbon's update command. Returns a completed task
        /// when the ribbon is not up yet, so the pane simply does nothing rather than throwing at the
        /// user during a startup race.
        /// </summary>
        private static Task RunUpdateFromRibbon()
        {
            var ribbon = Globals.Ribbons?.mbiXRibbon;
            return ribbon != null ? ribbon.RunUpdateAsync() : Task.CompletedTask;
        }

        /// <summary>
        /// The main entry point when the add-in starts.
        /// Designed to be very lightweight to ensure a fast Excel startup.
        /// </summary>
        public static void Initialize(Excel.Application excelApp)
        {
            if (excelApp == null) throw new ArgumentNullException(nameof(excelApp));

            // Prevent repeated startup within the same session
            if (Interlocked.Exchange(ref _isRunning, 1) == 1) return;

            try
            {
                // 1. Save the original Excel context (without creating a new one that could conflict with it)
                CaptureContext();
                _cts = new CancellationTokenSource();

                // 2. Build the service container (fast — no I/O and no Task.Wait)
                AddinServices.Initialize(excelApp);

                // 3. Extract references to the core services
                _state = Get<IAddinState>();
                _logger = Get<ILoggerService>();
                _statusBar = Get<IStatusBarService>();
                _network = Get<INetworkMonitor>();
                _license = Get<ILicenseService>();
                _updateService = Get<IUpdateService>();
                _icons = Get<IIconService>();
                _assets = Get<IAssetService>();
                _setup = Get<IFirstRunSetup>();

                _updatePrompt = new UpdatePromptService(_state, _logger);

                _logger?.LogInfo("Starting Bootstrapper Initialization...", SourceName);

                // 4. Configure the initial settings
                if (_state != null) _state.SetOrigin(AddinOrigin.Background);
                if (_statusBar != null) _statusBar.IsSilent = true;

                // 5. Wire up the network events
                WireEvents();

                // 6. Run the Pipeline in the background — UI Thread completely free
                var token = _cts.Token;

                // 3-A: FinalizeStartup touches Excel COM (StatusBar) and the TaskPane, so it
                // MUST resume on the UI thread. CaptureContext() above forces the VSTO UI
                // SynchronizationContext to exist; if it is STILL missing we cannot marshal
                // safely. Instead of silently scheduling UI/COM work on a thread-pool thread
                // (a cross-thread call with no trace), log it loudly and fall back to Default
                // so startup at least completes in degraded mode.
                TaskScheduler uiScheduler;
                if (_capturedContext != null)
                {
                    uiScheduler = TaskScheduler.FromCurrentSynchronizationContext();
                }
                else
                {
                    uiScheduler = TaskScheduler.Default;
                    _logger?.LogCritical(
                        "UI SynchronizationContext unavailable after CaptureContext(). Startup " +
                        "finalization will run off the UI thread; Excel COM/UI updates may fail. " +
                        "This usually means the add-in loaded before Excel's UI thread was ready.",
                        null, SourceName);
                }

                // 4-A: keep a handle on the INNER pipeline task (not the UI continuation, which
                // needs the UI thread and must never be joined from it) for the bounded shutdown join.
                _pipelineTask = Task.Run(async () => await RunEnginePipelineAsync(token), token);
                _pipelineTask.ContinueWith(task =>
                    {
                        if (task.IsFaulted)
                        {
                            _logger?.LogError("Pipeline failed — starting in degraded mode.",
                                task.Exception?.InnerException, SourceName);
                        }
                        FinalizeStartup(pipelineOk: !task.IsFaulted && !task.IsCanceled);
                    }, uiScheduler);

                _logger?.LogInfo("Bootstrapper sequence launched in background successfully.", SourceName);
            }
            catch (Exception ex)
            {
                Debug.WriteLine("CRITICAL BOOT FAILURE: " + ex.Message);
                _logger?.LogCritical("Critical boot failure during Initialize", ex, SourceName);
            }
        }

        /// <summary>
        /// The core engine — manages the service startup order based on dependencies.
        /// Each stage has a strict time limit to ensure startup never freezes.
        /// </summary>
        private static async Task RunEnginePipelineAsync(CancellationToken ct)
        {
            if (Interlocked.Exchange(ref _isPipelineRunning, 1) == 1) return;

            if (_state == null || ct.IsCancellationRequested)
            {
                _logger?.LogWarning("Pipeline cancelled before starting.", SourceName);
                _isPipelineRunning = 0;
                return;
            }

            var watch = Stopwatch.StartNew();
            _logger?.LogDebug("Background Pipeline: Initiating...", SourceName);

            // Decided from disk (the setup record, ruling 1A) — the same answer the ribbon reads at load.
            bool firstRun = _setup?.IsSetupNeeded == true;

            try
            {
                // ── Stage 1: Apply Local Icons — STARTED FIRST, JOINED AFTER STAGE 0 ──
                // The ribbon is already on screen by now, with unstyled buttons, and stays that way
                // until this finishes. Measured: 5.5-6.9 s after the ribbon appeared. Started before
                // EVERYTHING else because it shares nothing with them — IconService takes http,
                // storage, logger, state and the status bar, and touches neither the licence, the
                // registry, nor the database.
                //
                // Moving it above the metadata prime cut ~3.5 s and left ~2.8 s of the gap still ahead
                // of it, which turned out to be the licence seed below opening SQLite. Hence "first"
                // rather than "before the prime": every await between the pipeline starting and this
                // starting is time the user spends looking at a blank ribbon, whatever it is waiting on.
                //
                // Nothing is awaited yet — InitializeAsync runs while the stages below do their work.
                CancellationTokenSource stage1Cts = null;
                Task iconInitTask = null;
                if (_icons != null)
                {
                    _logger?.LogDebug($"Stage 1: Applying cached local icons ({IconManifestTimeoutMs}ms timeout)...", SourceName);

                    // 4-A: the timeout CANCELS the init instead of leaving it running detached.
                    // The stage CTS is disposed only once the task actually finishes (continuation),
                    // never while the cancelled work might still touch its token.
                    stage1Cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    iconInitTask = _icons.InitializeAsync(stage1Cts.Token);
                }

                // Load the local asset manifest so TryGetAssetPath can answer immediately. Local only,
                // no network — the remote check is Lane D, later. Fire-and-forget alongside the icon
                // init for the same reason: nothing below depends on it, so nothing should wait for it.
                Task assetInitTask = _assets?.InitializeAsync(ct) ?? Task.CompletedTask;

                // ── Stage 0a: Seed entitlement from the signed offline proof ──
                // Before the registry prime, the probe and the lanes. The fully-offline boot never
                // reaches CheckLicenseAsync (Stages 3-4 are gated on IsOnline), so without this seed a
                // paying user would silently run at the Free safe-default. Idempotent: a later live
                // verification simply upgrades the snapshot.
                //
                // No longer literally first — the icon stage above only STARTS, it does not await, so
                // this still runs before anything that reads entitlement. Icons do not read it.
                if (_license != null)
                {
                    // BOUNDED. This used to be a bare await with no timeout and no cancellation token,
                    // in a method whose header promises "a strict time limit to ensure startup never
                    // freezes". If it never returned, no lane latched, FinalizeStartup (a continuation
                    // on the whole pipeline) never ran, BootStatus stayed Initializing, and every gate
                    // stayed closed for good — four grey buttons and "Starting services..." with
                    // nothing to explain it and no way out but restarting Excel.
                    // Timing out only means the entitlement seed is missing, and the ingestion trust
                    // gate already refuses to write on an unknown tier — so continuing is safe.
                    if (!await RunBoundedAsync(
                            _license.InitializeFromCacheAsync(), LicenseCacheSeedTimeoutMs, ct).ConfigureAwait(false))
                        _logger?.LogWarning(
                            $"Entitlement seed from the offline proof exceeded {LicenseCacheSeedTimeoutMs}ms — " +
                            "continuing; the tier stays unknown until the live check lands.", SourceName);
                }

                // ── Stage 0: Prime metadata Registry from local cache (5-A) ──
                // Before the NETWORK stages — this is a fast LOCAL operation that needs no network:
                // it creates the TIER-1 tables (via EnsureTier1Tables) and loads the registry from
                // the SQLite cache, so the tables exist and the dynamic ribbon works within the first
                // second, even if the user interacts (or closes Excel) before the slower network
                // stages finish. It no longer precedes the icon stage: the two are independent and now
                // run concurrently, since making icons wait on this was costing ~3.5 s of unstyled
                // ribbon. When online, the sync pipeline below refreshes the registry on this baseline.
                // LoadFromSqlite also raises IMetadataRegistry.OnRegistryRebuilt, which the
                // Ribbon listens to in order to repopulate its dynamic content.
                var metaOrchPrime = Get<MetadataOrchestrator>();
                if (metaOrchPrime != null)
                {
                    // BOUNDED, for the same reason as Stage 0a — and this one is the likelier hang: it
                    // opens SQLite, and that file can be held by another Excel instance, OneDrive or an
                    // antivirus scanner. A blocked open froze the entire boot with no timeout, no
                    // message and no recovery.
                    //
                    // Task.Run IS the bound here, and it is not decoration. LoadFromSqlite is synchronous
                    // — it used to be named ...Async and declared async with no await inside, so calling
                    // it ran the whole SQLite read on THIS thread and handed RunBoundedAsync a Task that
                    // had already finished. The timeout below was inert for exactly the failure the
                    // paragraph above describes. Handing the work to the pool is what gives the bound
                    // something still running to time out.
                    var primeTask = Task.Run(() => metaOrchPrime.LoadFromSqlite());
                    if (await RunBoundedAsync(primeTask, RegistryPrimeTimeoutMs, ct).ConfigureAwait(false))
                    {
                        _logger?.LogInfo(primeTask.Result
                            ? "Registry primed from local cache — UI usable immediately."
                            : "No local cache to prime — registry will populate after first sync.",
                            SourceName);
                    }
                    else
                    {
                        _logger?.LogWarning(
                            $"Registry prime from the local cache exceeded {RegistryPrimeTimeoutMs}ms — " +
                            "continuing without it. The ribbon stays sparse until the network sync " +
                            "rebuilds the registry. Usual cause: the SQLite file is held by another " +
                            "process (a second Excel, a sync client, or antivirus).", SourceName);
                    }
                }

                // ── Stage 1 (join) ──
                // Awaited only now, so the icon render overlapped the prime above. Whatever it still
                // needs is what the user actually waits for; usually it has already finished.
                // Joined BEFORE the cancellation check so the token source cannot be left undisposed
                // on an early return.
                if (iconInitTask != null)
                {
                    if (await Task.WhenAny(iconInitTask, Task.Delay(IconManifestTimeoutMs, ct)).ConfigureAwait(false) != iconInitTask)
                    {
                        stage1Cts.Cancel();
                        _logger?.LogWarning("Local icon load timed out — cancelled. Ribbon will use fallback icons.", SourceName);
                    }
                    var _ = iconInitTask.ContinueWith(
                        t => { var observed = t.Exception; stage1Cts.Dispose(); },
                        TaskScheduler.Default);
                }

                // Observe the asset manifest load so a failure cannot surface as an unobserved task
                // exception. It already logs its own problems and startup does not depend on it.
                var assetInitObserved = assetInitTask.ContinueWith(
                    t => { var observed = t.Exception; }, TaskScheduler.Default);

                if (ct.IsCancellationRequested) return;

                // How long Stage 2 actually waited for the probe, for the first-run line below; null when there is no probe.
                TimeSpan? verdictWaited = null;

                // ── Stage 2: Network Probe ──
                if (_network != null)
                {
                    // A first run waits for the probe's verdict, not the 10 s gate (#66; the owner's ruling of
                    // 2026-12-03). It has nothing local to run on, and the download services skip their work unless
                    // the state is Online, so a slow but working connection declared offline here only cost the user
                    // a Retry. It joins the probe already running: a background request steps aside and returns at
                    // once. An ordinary boot keeps its gate and runs on its cache meanwhile; #66 stays open for it.
                    var probeWait = SetupConnectivity.BootProbeWait(firstRun, TimeSpan.FromMilliseconds(NetworkProbeTimeoutMs));
                    _logger?.LogDebug($"Stage 2: Probing Network ({probeWait.TotalMilliseconds:F0}ms timeout)...", SourceName);
                    var waitClock = Stopwatch.StartNew();
                    var probeTask = _network.RequestProbeAsync(userInvoked: firstRun);
                    if (await Task.WhenAny(probeTask, Task.Delay(probeWait, ct)).ConfigureAwait(false) != probeTask)
                    {
                        _logger?.LogWarning("Network probe timed out. Proceeding with current connectivity state.", SourceName);
                    }
                    verdictWaited = waitClock.Elapsed;
                }

                if (ct.IsCancellationRequested) return;

                // ── Stages 3–4: Cloud Services (require network) ──
                if (_state.Snapshot.IsOnline)
                {
                    _logger?.LogInfo("System is Online. Starting cloud services in parallel...", SourceName);

                    // From here the setup watchdog also applies its no-progress limit: the downloads begin.
                    if (firstRun) _setup.Begin();

                    // ──────────────────────────────────────────────────────────────────
                    // PARALLEL EXECUTION — fault-tolerant
                    // ──────────────────────────────────────────────────────────────────
                    // Lane A (sequential):  License → Data Sync (Sync needs License tier)
                    // Lane B (independent): Update Check
                    // Lane C (independent): Icon Sync
                    //
                    // Each lane catches its own errors — one failure does not stop the rest.
                    // The result: shorter startup time + a real degraded mode.
                    // ──────────────────────────────────────────────────────────────────

                    UpdateCheckResult updateCheckResult = null;

                    // 4-A: all three lanes run on a token LINKED to the boot token, so the global
                    // timeout below can actually CANCEL the stragglers (previously they kept running
                    // detached after "Cloud pipeline timed out"). Disposed only when every lane has
                    // truly finished (continuation on allLanes).
                    var lanesCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    var laneCt = lanesCts.Token;

                    // ── Lane A: License → Data Sync (sequential, internally) ──
                    var licenseAndSyncTask = Task.Run(async () =>
                    {
                        try
                        {
                            // 3a: License Check (must complete before data sync)
                            // Hoisted out of the if-block: when the bounded wait below gives up, the check
                            // is NOT cancelled and keeps running. 3c needs the handle so a verdict that
                            // lands late can still be waited on before the lane gives up on ingesting.
                            Task licenseTask = null;
                            if (_license != null)
                            {
                                _logger?.LogDebug($"[Lane A] License check ({LicenseCheckTimeoutMs}ms timeout)...", SourceName);
                                licenseTask = _license.CheckLicenseAsync();
                                if (await Task.WhenAny(licenseTask, Task.Delay(LicenseCheckTimeoutMs, laneCt)).ConfigureAwait(false) != licenseTask)
                                {
                                    _logger?.LogWarning("[Lane A] License check timed out. Continuing with cached state.", SourceName);
                                }
                            }

                            // License lane's first pass is done (verified / failed / offline-skip / timeout)
                            // — enable the Subscription button now, before the (slower) data sync runs.
                            _state?.SetLaneReady(BootLane.License);

                            if (laneCt.IsCancellationRequested) return;

                            // 3b: Local metadata was already primed in Stage 0. We deliberately
                            //     do NOT reload from SQLite here — that would clear and rebuild the
                            //     registry a second time. The network sync below refreshes it.

                            // 3c: Network sync (updates metadata + ingests data)
                            if (!laneCt.IsCancellationRequested)
                            {
                                _logger?.LogInfo("[Lane A] Starting data sync...", SourceName);
                                var syncManager = Get<SyncManager>();
                                if (syncManager != null)
                                {
                                    // Defect #5: always fetch metadata LIVE at startup so any change to
                                    // the system sheets (columns/order/format/mappings/transforms) is
                                    // seen immediately and the v2 fingerprint can act on it. The 24h TTL
                                    // cache stays as the offline fallback (SyncMetadataAsync catches a
                                    // failed live fetch and loads it).
                                    var syncReport = await syncManager
                                        .RunAsync(forceMetaRefresh: true, isUserAction: false, ct: laneCt)
                                        .ConfigureAwait(false);

                                    // The licence wait above is BOUNDED but does not cancel the check, so
                                    // on a slow endpoint the sync starts while the verdict is still in
                                    // flight and the trust gate correctly withholds ingestion. Nothing
                                    // else would retry it: the reconnect handler fires on a CONNECTIVITY
                                    // transition, not a licence one, and the boot sync suppresses the
                                    // coordinator's own licence pre-check. Without this, a slow-but-online
                                    // first boot ends with an empty add-in until the user clicks Sync.
                                    if (syncReport != null && syncReport.SyncWithheld
                                        && licenseTask != null && !laneCt.IsCancellationRequested)
                                    {
                                        await Task.WhenAny(licenseTask, Task.Delay(LicenseVerdictGraceMs, laneCt))
                                                  .ConfigureAwait(false);

                                        var security = Get<ISecurityContext>();
                                        if (security != null
                                            && IngestionTrustPolicy.AllowsIngestion((int)security.Verification)
                                            && !laneCt.IsCancellationRequested)
                                        {
                                            _logger?.LogInfo(
                                                "[Lane A] Licence verdict landed after the withheld sync — ingesting now.",
                                                SourceName);
                                            // LIVE metadata (issue #30, 7A). The first pass just marked the
                                            // cache fresh, so a non-forced run reloaded the registry from
                                            // SQLite — which never stores source links — deferred every
                                            // source, downloaded nothing and still reported Succeeded.
                                            await syncManager
                                                .RunAsync(forceMetaRefresh: true, isUserAction: false, ct: laneCt)
                                                .ConfigureAwait(false);
                                        }
                                        else
                                        {
                                            _logger?.LogWarning(
                                                "[Lane A] Sync was withheld and the licence still has no verdict — " +
                                                "cached data only until the licence verifies or the user syncs.",
                                                SourceName);
                                        }
                                    }
                                }
                            }
                        }
                        catch (OperationCanceledException) { throw; }
                        catch (Exception ex)
                        {
                            // Lane A failed — it must not stop Lane B or C
                            _logger?.LogError("[Lane A] License/Sync failed.", ex, SourceName);
                        }
                        finally
                        {
                            // Unstick both Lane-A buttons even on early return / exception / cancel.
                            _state?.SetLaneReady(BootLane.License);
                            _state?.SetLaneReady(BootLane.Data);
                        }
                    }, laneCt);

                    // ── Lane B: Update Check (independent) ──
                    var updateTask = Task.Run(async () =>
                    {
                        try
                        {
                            if (_updateService != null)
                            {
                                _logger?.LogDebug("[Lane B] Checking for updates...", SourceName);
                                var result = await _updateService.CheckForUpdatesAsync().ConfigureAwait(false);
                                if (result != null) updateCheckResult = result;
                            }
                        }
                        catch (OperationCanceledException) { throw; }
                        catch (Exception ex)
                        {
                            _logger?.LogError("[Lane B] Update check failed.", ex, SourceName);
                        }
                        finally
                        {
                            _state?.SetLaneReady(BootLane.Update);
                        }
                    }, laneCt);

                    // ── Lane C: Icon Sync (independent) ──
                    var iconSyncTask = Task.Run(async () =>
                    {
                        try
                        {
                            if (_icons != null)
                            {
                                _logger?.LogDebug("[Lane C] Syncing icons...", SourceName);
                                await _icons.SyncIconsInBackgroundAsync(laneCt).ConfigureAwait(false);
                            }
                        }
                        catch (OperationCanceledException) { throw; }
                        catch (Exception ex)
                        {
                            _logger?.LogError("[Lane C] Icon sync failed.", ex, SourceName);
                        }
                        finally
                        {
                            _state?.SetLaneReady(BootLane.Icon);
                        }
                    }, laneCt);

                    // ── Lane D: Managed data assets (independent) ──
                    // Same shape as Lane C and equally optional: a failure here leaves whatever was
                    // downloaded before in place, and the feature that reads an asset handles "not
                    // provisioned yet" as a normal state. No lane flag — nothing gates a button on it.
                    //
                    // Not during a first-run setup (issue #30, ruling 2B): assets are not a setup step, and
                    // on a weak link they would compete with the steps that are, while their bytes counted
                    // as setup progress on the shared meter (ruling 6B). The coordinator fetches them the
                    // moment setup succeeds; FinalizeStartup's backstop still releases the button.
                    var assetSyncTask = firstRun ? Task.CompletedTask : Task.Run(async () =>
                    {
                        try
                        {
                            if (_assets != null)
                            {
                                _logger?.LogDebug("[Lane D] Checking data assets...", SourceName);
                                await _assets.CheckAndDownloadAsync(force: false, ct: laneCt).ConfigureAwait(false);
                            }
                        }
                        catch (OperationCanceledException) { throw; }
                        catch (Exception ex)
                        {
                            _logger?.LogError("[Lane D] Asset check failed.", ex, SourceName);
                        }
                        finally
                        {
                            // Unstick the button on EVERY exit — success, failure, early return, cancel.
                            // Same shape as the other three lanes, and for the same reason: a lane that
                            // can disable a control must be unable to leave it disabled.
                            _state?.SetLaneReady(BootLane.Asset);
                        }
                    }, laneCt);

                    // ── Wait for all 4 lanes — shared policy (2-B) ──
                    // A first run is supervised by the setup watchdog instead of the fixed timeout (issue
                    // #30, ruling 3): it stops the lanes when progress stops — no byte and no finished file
                    // for 30 s — or at the 3-minute ceiling, and never while a slow download is still moving.
                    var allLanes = Task.WhenAll(licenseAndSyncTask, updateTask, iconSyncTask, assetSyncTask);
                    bool lanesFinished = firstRun
                        ? await _setup.SuperviseAsync(allLanes, CloudSyncTimeoutMs, ct).ConfigureAwait(false)
                        : await AwaitAllOrTimeoutAsync(allLanes, CloudSyncTimeoutMs, ct).ConfigureAwait(false);

                    if (!lanesFinished)
                    {
                        // 4-A: actually stop the stragglers instead of leaving them running detached.
                        lanesCts.Cancel();
                        _logger?.LogWarning(firstRun
                            ? "First-run setup stopped by its watchdog — remaining lanes cancelled."
                            : "Cloud pipeline timed out — remaining lanes cancelled.", SourceName);

                        // ...and clear what they left mid-flight. Cancelling here raises no exception
                        // that escapes this try, so neither catch below runs and the two ResetStuckStates
                        // calls there never fire on THIS path. A lane cancelled at CloudSyncTimeoutMs
                        // therefore stayed on its running status forever: IconState = Checking keeps
                        // btnSyncIcons disabled through IconButtonPolicy (isIconBusy), and the asset
                        // status added above would do the same to btnSyncAssets.
                        //
                        // During a first run that is still unfinished, a cancelled lane is a FAILED lane,
                        // not an idle one: Idle reads as "nothing happened" (the log of 2026-11-29).
                        ResetStuckStates(firstRun: firstRun && _setup.IsActive);
                    }

                    // Observe any post-timeout cancellation faults and dispose the linked CTS only
                    // once every lane has genuinely finished.
                    var __ = allLanes.ContinueWith(
                        t => { var observed = t.Exception; lanesCts.Dispose(); },
                        TaskScheduler.Default);

                    // ── Route update result (classify only — no UI here) ──
                    if (!ct.IsCancellationRequested)
                        _updatePrompt?.RouteUpdateResult(updateCheckResult);
                }
                else if (firstRun)
                {
                    // A first run has no cache to fall back on: nothing local means nothing to run on. Stage 2 waited
                    // for the probe's verdict, so this is a concluded Offline or no verdict within that wait - either
                    // way, no confirmed connection. Say so now, with the time Stage 2 really waited, which ends with the
                    // probe and is often shorter than the configured wait (#194, item 4); the coordinator retries when
                    // a connection is confirmed.
                    _logger?.LogWarning(SetupConnectivity.FirstRunNoConnectionLine(_state.Snapshot.Connectivity, verdictWaited), SourceName);
                    _setup.ReportOffline();
                }
                else
                {
                    // The local publication can still require an update. Restore its gate
                    // before FinalizeStartup enables cached data and routes the prompt.
                    _logger?.LogWarning(
                        "System is Offline. Running on locally cached data until the network returns.",
                        SourceName);
                    if (_updateService != null)
                        await _updateService.CheckForUpdatesAsync().ConfigureAwait(false);
                }

                watch.Stop();
                _logger?.LogInfo($"Background Pipeline: Completed in {watch.ElapsedMilliseconds}ms.", SourceName);
            }
            catch (OperationCanceledException)
            {
                _logger?.LogInfo("Pipeline cancelled by shutdown request.", SourceName);
                ResetStuckStates();
            }
            catch (Exception ex)
            {
                _logger?.LogError("Background pipeline encountered a failure.", ex, SourceName);
                ResetStuckStates(firstRun: firstRun && _setup.IsActive);
            }
            finally
            {
                _isPipelineRunning = 0;
            }
        }

        /// <summary>
        /// Resets lanes left mid-flight by ABANDONED BOOT WORK back to Idle, so a cancelled or failed
        /// pipeline does not leave a button disabled on "Checking..." for the session.
        ///
        /// It deliberately does nothing while a USER action is in flight. This routine is fired by the
        /// single global cloud timeout and by the two pipeline catches — none of which knows which lane
        /// actually got stuck — and the boot timeout cancels only the Bootstrapper's own lane tasks. A
        /// check the user started goes through a command with its own token and is NOT cancelled, so
        /// clearing its status told the user "Assets Ready" while their download was still running, and
        /// re-enabled the button so the next click hit the service's single-flight and did nothing.
        ///
        /// A command that owns a lane publishes its own terminal status in its finally, so nothing is
        /// left stuck by deferring here — the only cost is that a genuinely abandoned boot lane waits
        /// for the next cleanup instead of this one.
        /// </summary>
        /// <param name="firstRun">
        /// The lanes belonged to a first-run setup that has not finished. Their running statuses then become
        /// failures (icons Error, data Failed) instead of Idle: on a first run Idle reads as "nothing
        /// happened", which is how the log of 2026-11-29 hid a setup that never finished (issue #30).
        /// </param>
        private static void ResetStuckStates(bool firstRun = false)
        {
            if (_state?.Snapshot.Origin == AddinOrigin.UserAction)
            {
                _logger?.LogInfo(
                    "Stuck-state cleanup skipped — a user-initiated operation is in flight and owns its " +
                    "lane's status. Clearing it here would report work as finished while it is still running.",
                    SourceName);
                return;
            }

            if (_state?.Snapshot.LicenseCheck.Status == LicenseSyncStatus.Running)
                _state.SetLicense(LicenseSyncStatus.Idle);
            if (_state?.Snapshot.DataSync.Status == DataSyncStatus.Running)
                _state.SetDataSync(firstRun ? DataSyncStatus.Failed : DataSyncStatus.Idle);
            if (_state?.Snapshot.UpdateState == UpdateStatus.Checking)
                _state.SetUpdateStatus(UpdateStatus.Idle);

            // Syncing is the longest stage (downloading files) — the most likely to be cancelled
            var iconState = _state?.Snapshot.IconState;
            if (iconState == IconSyncStatus.Checking || iconState == IconSyncStatus.Syncing)
                _state.SetIconSyncStatus(firstRun ? IconSyncStatus.Error : IconSyncStatus.Idle);

            // Assets: the service publishes Checking on entry and rethrows cancellation WITHOUT a
            // terminal publish, so a cancelled Lane D would otherwise leave the button disabled on
            // "Checking Assets..." for the rest of the session. Idle falls back to the version, which
            // is sticky — the caption returns to Ready/Get rather than inventing an outcome.
            if (_state?.Snapshot.AssetSync?.Status == AssetSyncStatus.Checking)
                _state.SetAssetSync(AssetSyncStatus.Idle);
        }

        /// <summary>
        /// Finalize the startup process and activate the user interface.
        /// Always executed — even if the Pipeline failed — because the user must be able to use the Add-in.
        /// The difference: Telemetry and Update Prompt are not executed in degraded mode.
        /// </summary>
        private static void FinalizeStartup(bool pipelineOk = true)
        {
            // 3-B: when CaptureContext() failed, this method runs on a thread-pool thread
            // (uiScheduler fell back to TaskScheduler.Default). StatusBar and the TaskPane are
            // Excel COM / WinForms objects with UI-thread affinity, so touching them here would
            // be an unsafe cross-thread call. State updates are safe — AddinStateService marshals
            // its own notifications — so we ALWAYS announce readiness, but gate the UI/COM work on
            // having a real UI context and log loudly when we must skip it.
            bool onUiThread = _capturedContext != null;

            try
            {
                // One decision for the boot's outcome, read by Boot.Phase, the startup event and the log line (#68;
                // the owner's ruling of 2026-12-03). "Fully operational" is a claim about the add-in, not about the
                // pipeline task: a first run whose downloads were cancelled finished the task cleanly and still had
                // nothing to run on (the log of 2026-11-29, issue #30).
                bool setupFinished = _setup == null || !_setup.IsActive;
                var outcome = StartupOutcomes.Of(pipelineOk, setupFinished);

                // 1. Activate the status bar — UI/COM, only when we are on the UI thread.
                if (onUiThread && _statusBar != null)
                {
                    _statusBar.IsSilent = false;
                    _statusBar.Clear();
                }

                // 2. Announce readiness — ALWAYS (state marshals to the UI thread internally,
                //    so the user is never blocked, even in a degraded startup).
                if (_state != null)
                {
                    _state.SetBootStatus(BootStatus.Ready);
                    // Backstop: guarantee every lane's button is enabled by boot end — covers the OFFLINE
                    // path (cloud lanes are skipped entirely) and any lane that never reported ready.
                    _state.SetLaneReady(BootLane.License);
                    _state.SetLaneReady(BootLane.Data);
                    _state.SetLaneReady(BootLane.Update);
                    _state.SetLaneReady(BootLane.Icon);
                    _state.SetLaneReady(BootLane.Asset);
                    _state.SetExtra("Boot.Phase", outcome.ToString());
                }

                // 3. Telemetry + Update Prompt — only if the pipeline succeeded.
                if (pipelineOk)
                {
                    // These two calls run ON the UI thread — FinalizeStartup is the continuation
                    // scheduled onto uiScheduler above, so "safe off the UI thread" (what this comment
                    // used to say) was the opposite of true. The SEND is off-thread, but the payload used
                    // to be built right here, and it contained the WMI hardware fingerprint.
                    //
                    // It is safe now because TelemetryClient.Post takes a factory evaluated on the
                    // sending thread. Anything added to a payload later is therefore also off-thread by
                    // construction — which is why the fix was the signature and not a cached field.
                    var telemetry = Get<ITelemetryService>();
                    if (telemetry != null)
                    {
                        telemetry.TrackIdentity();
                        telemetry.TrackEvent("Addin_Startup_Complete", "System", StartupOutcomes.TelemetryDetail(outcome));
                    }

                    // The update prompt builds a TaskPane (UI/COM) — only safe on the UI thread.
                    if (onUiThread)
                    {
                        var taskPaneManager = Get<ITaskPaneManager>();

                        // The install is driven by IUpdateCommand, which the ribbon owns and binds to
                        // its own button, so it is not resolvable from the container. Bootstrapper is
                        // the add-in-level seam that can see both, and it hands the pane a way to run
                        // the update instead of only telling the user where to click.
                        _updatePrompt?.ShowUpdatePromptIfNeeded(taskPaneManager, RunUpdateFromRibbon);
                    }
                    else
                    {
                        _logger?.LogWarning(
                            "Update prompt skipped — no UI context (degraded startup). " +
                            "It will surface on the next network reconnect or manual check.",
                            SourceName);
                    }
                }

                _logger?.LogInfo(outcome == StartupOutcome.Ready
                    ? (onUiThread
                        ? "Add-in is now fully operational."
                        : "Add-in is operational, but UI finalization was skipped (no UI context).")
                    : outcome == StartupOutcome.SetupPending
                        ? "Add-in started, but first-run setup has not finished (" + _setup.Snapshot + "). " +
                          "The setup group offers Retry; the full ribbon stays hidden until setup succeeds."
                        : "Add-in started in degraded mode (pipeline failed). Local data may be available.",
                    SourceName);

                // 4. Start-up audit (guard G1a, design 2.4.1 and 2.4.2): no mbi.* assembly may be loaded
                //    before a module is pressed, except the platform when a dialog showed the card (#995).
                //    Logs one Error (which reaches telemetry) if any is.
                var loadedNames = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetName().Name);
                var unexpectedModules = StartupAudit.Unexpected(
                    loadedNames, ModuleSession.ActivatedIds, ModuleSession.PlatformLoadedForDialogs);
                if (unexpectedModules.Count > 0)
                {
                    _logger?.LogError(
                        "Unexpected module assemblies loaded at start-up: " + string.Join(", ", unexpectedModules) + ".",
                        null,
                        SourceName);
                }
            }
            catch (Exception ex)
            {
                _logger?.LogError("Error during startup finalization.", ex, SourceName);
            }
        }

        /// <summary>
        /// Clean up resources when the add-in or Excel is closed.
        /// </summary>
        public static void Shutdown()
        {
            try
            {
                _logger?.LogInfo("Initiating Bootstrapper shutdown...", SourceName);

                // 4-A ordering: unwire network events FIRST so no NEW reconnect work can start
                // mid-shutdown, then cancel, then JOIN (bounded) before disposing anything.
                if (_network != null)
                {
                    _network.Changed -= OnNetworkChanged;
                    _network.Reconnected -= OnNetworkReconnected;
                }

                // Cancel all background tasks
                _cts?.Cancel();
                WaitBounded(_updateService?.StopBackgroundAsync(), 2000, "background update");

                // 4-A: bounded join — give the cancelled background work a moment to actually exit
                // BEFORE AddinServices.Shutdown disposes IconService & friends underneath it. The
                // pipeline/reconnect bodies use ConfigureAwait(false) (no UI-thread dependency), so
                // a short wait here cannot deadlock; anything slower is abandoned as before.
                WaitBounded(_pipelineTask, 3000, "pipeline");
                WaitBounded(_reconnectTask, 2000, "reconnect");

                // ...and the first-run setup's own work - a retry, its lanes, the asset fetch after success - which
                // runs outside the pipeline task, on the same services (merge gate on #79, should fix).
                WaitBounded(_setup?.StopAsync(), 2000, "first-run setup");
                _pipelineTask = null;
                _reconnectTask = null;

                if (_cts != null)
                {
                    _cts.Dispose();
                    _cts = null;
                }

                // Shut down the service container
                AddinServices.Shutdown();
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Shutdown error: " + ex.Message);
            }
            finally
            {
                _network = null;
                _logger = null;
                _statusBar = null;
                _license = null;
                _updateService = null;
                _state = null;
                _icons = null;
                _setup = null;
                _updatePrompt = null;
                _capturedContext = null;
                _isRunning = 0;

            }
        }

        // ═══════════════════════════════════════════════════════════
        // Network events
        // ═══════════════════════════════════════════════════════════

        private static void WireEvents()
        {
            if (_network == null) return;
            _network.Changed += OnNetworkChanged;
            _network.Reconnected += OnNetworkReconnected;
        }

        private static void OnNetworkChanged(NetworkSnapshot snap)
        {
            _logger?.LogDebug($"Network event: {snap.Level}", SourceName);
        }

        private static void OnNetworkReconnected(NetworkSnapshot snap)
        {
            // 1. Verify the services
            if (_state == null || _license == null || _updateService == null || _icons == null) return;

            // 2. Do not interfere if the main Pipeline is running
            if (_isPipelineRunning == 1) return;

            // 2b. Nor with a first-run setup: its coordinator retries exactly the steps that are missing when
            // the connection returns, under its own watchdog. Running this fan-out too would download
            // everything twice and race the coordinator for the same single-flight services.
            if (_setup?.IsActive == true)
            {
                _logger?.LogInfo("Network recovered during first-run setup — the setup coordinator retries it.", SourceName);
                return;
            }

            // 3. Only if the system is fully ready
            if (_state.Snapshot.SystemBootState != BootStatus.Ready) return;

            // 4. Guard against re-entry
            if (Interlocked.Exchange(ref _isReconnecting, 1) == 1) return;

            _logger?.LogInfo("Network recovered. Starting background sync...", SourceName);

            _state.SetNetworkRecovery(true);
            // Capture the token before entering Task.Run
            // 4-A: the null-check → .Token pair used to race Shutdown's _cts.Dispose() and throw an
            // unhandled ObjectDisposedException inside the event handler. A disposed CTS here simply
            // means we are shutting down — skip the reconnect sync.
            CancellationToken token;
            try
            {
                token = _cts?.Token ?? CancellationToken.None;
            }
            catch (ObjectDisposedException)
            {
                _state.SetNetworkRecovery(false);
                Interlocked.Exchange(ref _isReconnecting, 0);
                return;
            }

            // 4-A: tracked for the bounded shutdown join.
            _reconnectTask = Task.Run(async () =>
            {
                try
                {
                    // Debounce: wait for the network to stabilize
                    await Task.Delay(ReconnectDebounceMs, token).ConfigureAwait(false);

                    // 1. Check the license first (a critical step before data sync)
                    _logger?.LogDebug("Reconnect: Validating license tier...", SourceName);
                    await _license.CheckLicenseAsync(forceRefresh: true).ConfigureAwait(false);

                    // 2. Run the sync, updates, and icons in parallel
                    _logger?.LogDebug("Reconnect: Triggering background updates and data sync...", SourceName);

                    var syncManager = Get<SyncManager>();
                    var syncTasks = Task.WhenAll(
                        _updateService.CheckForUpdatesAsync(),
                        _icons.SyncIconsInBackgroundAsync(token),   // ← pass the reconnect token
                        // Assets were the one delivery channel missing here: a boot that started offline
                        // left them unchecked, and nothing re-checked them when the network returned, so
                        // the button kept reporting "Assets Offline" until the next Excel restart.
                        _assets != null ? _assets.CheckAndDownloadAsync(force: false, ct: token) : Task.FromResult<AssetSyncResult>(null),
                        // Defect #5: network just returned — fetch metadata LIVE (never the stale TTL
                        // cache) so freshly-published sheet changes are detected on reconnect.
                        syncManager != null ? syncManager.RunAsync(forceMetaRefresh: true, isUserAction: false, token) : Task.CompletedTask
                    );
                    // Shared wait-all-or-timeout policy (2-B).
                    if (await AwaitAllOrTimeoutAsync(syncTasks, ReconnectSyncTimeoutMs, token).ConfigureAwait(false))
                    {
                        _logger?.LogInfo("Background sync after reconnect completed.", SourceName);
                    }
                    else
                    {
                        _logger?.LogWarning("Reconnect sync timed out. Some tasks may still be running.", SourceName);
                    }
                }
                catch (OperationCanceledException)
                {
                    ResetStuckStates();
                }
                catch (Exception ex)
                {
                    _logger?.LogError("Background sync after reconnect failed.", ex, SourceName);
                    ResetStuckStates();
                }
                finally
                {
                    _state.SetNetworkRecovery(false);
                    Interlocked.Exchange(ref _isReconnecting, 0);
                }
            }, token);
        }

        // ═══════════════════════════════════════════════════════════
        // Helper utilities
        // ═══════════════════════════════════════════════════════════

        /// <summary>
        /// Save Excel's original UI context.
        /// Includes a VSTO trick to force the Context to be created if Excel is still starting up.
        /// </summary>
        private static void CaptureContext()
        {
            // VSTO trick: if the context is missing (often happens during Add-in startup), we force the system to create it
            if (SynchronizationContext.Current == null)
            {
                using (var dummyControl = new System.Windows.Forms.Control())
                {
                    // Accessing Handle forces Windows to initialize the UI path (UI Thread)
                    var forceHandleCreation = dummyControl.Handle;
                }
            }

            _capturedContext = SynchronizationContext.Current;
        }


        /// <summary>
        /// 2-B: Awaits a group of fault-tolerant background tasks with a single global
        /// timeout. Shared by the startup pipeline and the network-reconnect handler so the
        /// "wait-all-or-timeout" policy lives in exactly one place. Returns true if the work
        /// completed before the timeout elapsed, false otherwise.
        /// </summary>
        private static async Task<bool> AwaitAllOrTimeoutAsync(Task work, int timeoutMs, CancellationToken ct)
        {
            return await Task.WhenAny(work, Task.Delay(timeoutMs, ct)).ConfigureAwait(false) == work;
        }

        /// <summary>
        /// 4-A: bounded, exception-tolerant join of a background task during shutdown. Cancellation
        /// faults from the just-cancelled work are expected and observed here; a task slower than
        /// the cap is abandoned (same behavior as before, but only after a real chance to exit).
        /// </summary>
        private static void WaitBounded(Task task, int timeoutMs, string name)
        {
            if (task == null || task.IsCompleted) return;
            try
            {
                if (!task.Wait(timeoutMs))
                    _logger?.LogWarning($"Shutdown: {name} task did not finish within {timeoutMs}ms — abandoning.", SourceName);
            }
            catch (AggregateException)
            {
                // Expected: OperationCanceledException surfacing from the cancelled work.
            }
        }

        /// <summary>
        /// Runs a boot stage under a time limit it cannot enforce for itself. Returns true if the stage
        /// finished, false if the limit elapsed first.
        ///
        /// The stages this wraps take no CancellationToken (their interfaces do not offer one), so a
        /// straggler CANNOT be cancelled — it is left running and its exception is observed so it cannot
        /// surface later as an unobserved-task crash. That is the whole trade: the boot stops waiting,
        /// the work does not stop. It is still strictly better than the bare await it replaces, where
        /// one blocked call froze every lane, every button and the status bar for the session.
        ///
        /// A stage that COMPLETES with an exception rethrows here, so the caller's own catch sees it
        /// exactly as it did before.
        /// </summary>
        private static async Task<bool> RunBoundedAsync(Task work, int timeoutMs, CancellationToken ct)
        {
            if (work == null) return true;

            if (await Task.WhenAny(work, Task.Delay(timeoutMs, ct)).ConfigureAwait(false) == work)
            {
                await work.ConfigureAwait(false);   // observe / rethrow, same as the bare await did
                return true;
            }

            var _ = work.ContinueWith(
                t => { var observed = t.Exception; },
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);

            return false;
        }

        private static T Get<T>() where T : class
        {
            try
            {
                return AddinServices.Get<T>();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Service Discovery Error [{typeof(T).Name}]: {ex.Message}");
                return null;
            }
        }
    }
}
