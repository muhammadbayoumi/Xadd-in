# mbiXaddin — Startup Lifecycle Guide

> **The complete journey from "user opens Excel" to "Add-in fully operational".**
> Understanding this lifecycle is critical — wrong ordering causes silent failures,
> race conditions, and Excel hard-disable.

---

## Table of Contents

1. [The Big Picture](#1-the-big-picture)
2. [Phase 0: Excel Loads the DLL](#2-phase-0-excel-loads-the-dll)
3. [Phase 1: ThisAddIn_Startup](#3-phase-1-thisaddin_startup)
4. [Phase 2: Bootstrapper.Initialize](#4-phase-2-bootstrapperinitialize)
5. [Phase 3: AddinServices DI Container](#5-phase-3-addinservices-di-container)
6. [Phase 4: Engine Pipeline](#6-phase-4-engine-pipeline)
7. [Phase 5: FinalizeStartup](#7-phase-5-finalizestartup)
8. [Phase 6: Shutdown](#8-phase-6-shutdown)
9. [Common Failures and How to Diagnose](#9-common-failures)
10. [Adding a New Service](#10-adding-a-new-service)
11. [Adding a New Pipeline Stage](#11-adding-a-new-pipeline-stage)
12. [Lifecycle Diagram](#12-lifecycle-diagram)

---

## 1. The Big Picture

```
                      ┌─────────────────────────────┐
                      │  USER OPENS EXCEL FILE      │
                      └──────────────┬──────────────┘
                                     │
                                     ▼
                      ┌─────────────────────────────┐
                      │  Excel loads VSTO Add-in    │  ← Phase 0 (Excel-controlled)
                      │  Calls ThisAddIn_Startup()  │
                      └──────────────┬──────────────┘
                                     │
                                     ▼
            ┌────────────────────────────────────────────────┐
            │  Phase 1: ThisAddIn_Startup (UI Thread)        │
            │  ─────────────────────────────────────────     │
            │  1. Register Global Exception Handlers (FIRST) │
            │  2. Register MessageFilter (COM)               │
            │  3. Bootstrapper.Initialize(excelApp)          │
            └────────────────────┬───────────────────────────┘
                                 │
                                 ▼
            ┌────────────────────────────────────────────────┐
            │  Phase 2: Bootstrapper.Initialize (UI Thread)  │
            │  ─────────────────────────────────────────     │
            │  1. Capture SynchronizationContext             │
            │  2. AddinServices.Initialize(excelApp)         │
            │  3. Resolve core services + ResetStuckStates   │
            │  4. Start Network monitor                       │
            │  5. Task.Run(RunEnginePipelineAsync)           │  ← background!
            │     .ContinueWith(FinalizeStartup, uiScheduler)│
            └────────────────────┬───────────────────────────┘
                                 │
                  ┌──────────────┴──────────────┐
                  │                             │
                  ▼ (UI Thread returns to Excel) ▼ (Background)
            ┌──────────────────┐         ┌────────────────────────┐
            │ Excel shows the  │         │ Phase 4: Pipeline       │
            │ Ribbon and is    │         │ ─────────────────       │
            │ usable           │         │ Lane A: License → Sync  │
            │                  │         │ Lane B: Update          │
            │                  │         │ Lane C: Icons           │
            │                  │         │ (3 lanes, parallel,     │
            │                  │         │  fault-tolerant)        │
            │                  │         └────────────┬───────────┘
            │                  │                      │
            │                  │                      ▼
            │                  │         ┌────────────────────────┐
            │                  │         │ Phase 5: FinalizeStartup│
            │                  │         │ (back on UI Thread via  │
            │                  │         │ uiScheduler)            │
            │                  │         │ - Set BootStatus.Ready  │
            │                  │         │ - Telemetry (if pipeline│
            │                  │         │   succeeded)            │
            │                  │         │ - Show update prompt    │
            └──────────────────┘         └────────────────────────┘
```

### The Two Critical Properties

1. **UI Thread is freed quickly** — Excel doesn't appear frozen during startup
2. **Pipeline failure doesn't block UX** — even if network is down, user can use cached data

---

## 2. Phase 0: Excel Loads the DLL

This phase is **outside our control** — Excel manages it.

### What Happens

1. User opens Excel (or any workbook)
2. Excel reads the registry: `HKCU\Software\Microsoft\Office\Excel\Addins\mbiXaddin`
3. Excel checks `LoadBehavior` — if `3` (load on startup), proceeds
4. Excel calls `VSTOInstaller` to verify the manifest
5. ClickOnce loads the actual DLL from `%LOCALAPPDATA%\apps\2.0\...`
6. Excel calls our entry point: `ThisAddIn_Startup`

### What We Control

Almost nothing. But we MUST:
- **Not crash in static field initializers** — Excel can't recover
- **Not call Application** before `ThisAddIn_Startup` runs
- **Keep the DLL small** — large DLLs slow Excel startup

### Hard-Disable Triggers

If Excel sees these, the Add-in is **permanently disabled** (user must re-enable manually):
1. Exception thrown during static initialization
2. Exception escapes `ThisAddIn_Startup` and propagates beyond our handlers
3. `ThisAddIn_Startup` takes too long (Excel's threshold ≈ 60s)

This is why **Phase 1** registers global handlers FIRST.

---

## 3. Phase 1: ThisAddIn_Startup

**File:** `ThisAddIn.cs`
**Thread:** UI Thread (Excel's main thread)
**Goal:** Set up safety nets and hand off to Bootstrapper as fast as possible

### Code Order (CRITICAL)

```csharp
private void ThisAddIn_Startup(object sender, EventArgs e)
{
    // 1. SAFETY NETS — must be FIRST, before any other code
    AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
    TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

    try
    {
        // 2. COM message filter — handles "Excel is busy" rejections
        MessageFilter.Register();

        // 3. Bootstrapper — does the rest
        Bootstrapper.Initialize(this.Application);
    }
    catch (Exception ex)
    {
        // Last-resort fallback (should never reach here)
        Debug.WriteLine($"Critical startup error: {ex.Message}");
        try { MessageBox.Show(...); } catch { }
    }
}
```

### Why This Order

| Step | If Skipped | Result |
|------|-----------|--------|
| Global handlers FIRST | Any later exception escapes to Excel | **Hard-disable** |
| MessageFilter BEFORE COM calls | Excel rejects calls during dialogs | "Server busy" errors |
| Bootstrapper LAST | — | Normal flow |

### What `OnUnhandledException` and `OnUnobservedTaskException` Do

```csharp
private static void OnUnobservedTaskException(object sender, UnobservedTaskExceptionEventArgs args)
{
    args.SetObserved();  // ← .NET 4.x crashes without this
    try
    {
        if (AddinServices.IsInitialized)
            AddinServices.Get<ILoggerService>()
                ?.LogError("Unobserved task exception", args.Exception);
    }
    catch { /* logger may be dead — swallow to protect Excel */ }
}
```

**Critical:** `SetObserved()` is what prevents process crash. Logging is best-effort — never
throw inside these handlers.

### What MessageFilter Does

When Excel is busy (showing a dialog, recalculating, etc.), COM calls return error
`RPC_E_CALL_REJECTED` (0x80010001). Without a filter, this is an unhandled exception.
`MessageFilter.Register()` retries calls automatically — invisible to your code.

---

## 4. Phase 2: Bootstrapper.Initialize

**File:** `Bootstrapper.cs`
**Thread:** UI Thread initially → kicks off background task → returns to UI quickly
**Goal:** Set up DI container, start background pipeline, return to Excel

### The Method

```csharp
public static void Initialize(Excel.Application app)
{
    if (Interlocked.Exchange(ref _isInitialized, 1) == 1) return;

    try
    {
        // 1. Capture SynchronizationContext for UI continuation
        CaptureContext();

        // 2. Build DI container
        AddinServices.Initialize(app);

        // 3. Resolve core services + reset any stuck state from previous session
        ResolveCoreServices();
        ResetStuckStates();

        // 4. Start the network monitor (lightweight — just registers a probe)
        _network?.Start();

        // 5. Background pipeline + UI continuation
        var token = _cts.Token;
        // 3-A: if the captured context is missing we cannot marshal FinalizeStartup to the
        // UI thread; log it (LogCritical) and fall back to Default rather than fail silently.
        TaskScheduler uiScheduler = _capturedContext != null
            ? TaskScheduler.FromCurrentSynchronizationContext()
            : TaskScheduler.Default;
        Task.Run(async () => await RunEnginePipelineAsync(token), token)
            .ContinueWith(task =>
            {
                if (task.IsFaulted)
                    _logger?.LogError("Pipeline failed — degraded mode.", ...);
                FinalizeStartup(pipelineOk: !task.IsFaulted && !task.IsCanceled);
            }, uiScheduler);

        // ← UI Thread returns here. Excel becomes responsive.
    }
    catch (Exception ex)
    {
        _logger?.LogCritical("Initialize crashed", ex);
        // Don't rethrow — global handlers don't help here (we're inside try)
    }
}
```

### What `CaptureContext` Does

```csharp
private static void CaptureContext()
{
    if (SynchronizationContext.Current == null)
    {
        // VSTO sometimes starts without a SyncContext — install one
        SynchronizationContext.SetSynchronizationContext(
            new System.Windows.Forms.WindowsFormsSynchronizationContext());
    }
}
```

This is a **VSTO quirk** — sometimes `Initialize` runs before any Form/Control creates a
default context. Without this, `TaskScheduler.FromCurrentSynchronizationContext()` would fail.

### What `ResetStuckStates` Does

If the previous Excel session crashed mid-sync, the database may have rows like:
- `LicenseSyncStatus.Running` — but no thread is actually checking
- `IconSyncStatus.Syncing` — but no download is happening

`ResetStuckStates` resets all transient states to `Idle`:
```csharp
if (_state?.Snapshot.LicenseCheck.Status == LicenseSyncStatus.Running)
    _state.SetLicense(LicenseSyncStatus.Idle);
// ...

var iconState = _state?.Snapshot.IconState;
if (iconState == IconSyncStatus.Checking || iconState == IconSyncStatus.Syncing)
    _state.SetIconSyncStatus(IconSyncStatus.Idle);
```

**Coverage critical:** include `Syncing` (the long-running phase), not just `Checking`.

### Why `Task.Run` + `ContinueWith`

| Approach | Effect |
|----------|--------|
| `await RunEnginePipelineAsync()` directly | UI thread blocked → Excel appears frozen → hard-disable risk |
| `Task.Run(...)` without continuation | Pipeline runs but `BootStatus.Ready` never fires |
| `Task.Run(...).ContinueWith(..., uiScheduler)` ✅ | Pipeline runs in background, continuation runs on UI thread |

`uiScheduler` is `TaskScheduler.FromCurrentSynchronizationContext()` — it forces the
continuation to run on the **same thread** that registered it (the UI thread).

### Why `task.IsFaulted` Check

```csharp
.ContinueWith(task =>
{
    if (task.IsFaulted)
        _logger?.LogError("Pipeline failed", task.Exception?.InnerException);
    FinalizeStartup(pipelineOk: !task.IsFaulted && !task.IsCanceled);
}, uiScheduler);
```

Without this check, `FinalizeStartup` would:
- Send telemetry even when the system is broken (pollutes analytics)
- Show update prompt when the user can't even sync (frustrating UX)
- Set `BootStatus.Ready` falsely (the system is in degraded mode)

Now `FinalizeStartup(pipelineOk: false)` runs in **degraded mode** — UI is responsive but
sensitive operations are skipped.

---

## 5. Phase 3: AddinServices DI Container

**File:** `AddinServices.cs`
**Thread:** UI Thread (called from `Bootstrapper.Initialize`)
**Goal:** Build the DI container with all services in correct dependency order

### Registration Order

The order in `Initialize` matters because:
1. `ServiceCollection.AddSingleton` doesn't validate dependencies until resolution
2. Some services have side effects in their constructors

```csharp
public static void Initialize(Excel.Application excelApp)
{
    if (Interlocked.Exchange(ref _isInitialized, 1) == 1) return;

    var services = new ServiceCollection();

    // 1. Excel itself (always first)
    services.AddSingleton(excelApp);

    // 2. State management (no dependencies)
    services.AddSingleton<IAddinState, AddinStateService>();
    services.AddSingleton<ISecurityContext, SecurityContextService>();

    // 3. Core infrastructure
    services.AddSingleton<ILoggerService, LoggerService>();
    services.AddSingleton<IStorageService, StorageService>();
    services.AddSingleton<IHttpClientService, HttpClientService>();
    services.AddSingleton<INetworkMonitor, NetworkMonitor>();
    services.AddSingleton<IIconService, IconService>();

    // 4. Identity & security (depend on logger + http)
    services.AddSingleton<IDeviceFingerprintService, DeviceFingerprintService>();
    services.AddSingleton<ILicenseService, LicenseService>();
    services.AddSingleton<IUpdateService, UpdateService>();

    // 5. Database & validation (depend on logger)
    services.AddSingleton<SqlBuilderService>();
    services.AddSingleton<LocalDbManager>();
    services.AddSingleton<ValidationOrchestrator>();
    services.AddSingleton<IMetadataRegistry, MetadataRegistry>();
    services.AddSingleton<MetadataOrchestrator>();
    services.AddSingleton<DataIngestionService>();
    services.AddSingleton<SyncManager>();

    // 6. Pipeline logger (must come AFTER LocalDbManager)
    services.AddSingleton<PipelineLogger>();

    // 7. UI services
    services.AddSingleton<ITaskPaneManager, TaskPaneManager>();
    services.AddSingleton<ExportService>();
    services.AddSingleton<DownloadEngine>();

    // 8. COM cleanup (must wrap excelApp)
    services.AddSingleton<IComCleanupService, ComCleanupService>();

    // 9. Telemetry (last — needs everything)
    services.AddSingleton<IIdentityIntelligence, IdentityIntelligence>();
    services.AddSingleton<ITelemetryService, TelemetryService>();

    // 10. StatusBar — needs Excel + State + Logger
    services.AddSingleton<IStatusBarService>(sp =>
        new StatusBarService(
            excelApp,
            sp.GetRequiredService<IAddinState>(),
            sp.GetRequiredService<ILoggerService>()));

    _provider = services.BuildServiceProvider(...);
    _isInitialized = true;
}
```

### What Happens After `BuildServiceProvider`

```csharp
PerformOrchestration(excelApp);
```

This runs **outside the lock** — see `_Guide__AddinState.md` for why. Quick summary:
- `Paths.Initialize()` — creates folders, classifies critical/optional
- `storage.Initialize(pathsResult)` — verifies write access
- `cleanup.Track(excelApp)` — registers Excel for COM cleanup on shutdown
- `network.Start()` — begins network monitoring
- Verifies critical services exist (logs CRITICAL if any are null)

---

## 6. Phase 4: Engine Pipeline

**Method:** `Bootstrapper.RunEnginePipelineAsync`
**Thread:** Background (Task.Run)
**Goal:** Sync data, install icons, check for updates — **in parallel, fault-tolerant**

### The Architecture: 3 Parallel Lanes

```
                    ┌──────────────────────────────────────┐
                    │  Pre-stages (sequential)             │
                    │  Stage 1: Local icon manifest load   │
                    │  Stage 2: Network probe              │
                    │  Stage 2.5: Prime Registry (cache)   │
                    └─────────────────┬────────────────────┘
                                      │
                                      ▼
            ┌─────────────────────────────────────────────────┐
            │  Cloud stages — 3 parallel lanes                │
            ├─────────────────────────────────────────────────┤
            │                                                  │
            │  Lane A: License ──→ Sync                        │
            │           (LocalLoad moved to Stage 2.5)         │
            │                                                  │
            │  Lane B: Update Check                            │
            │           (independent)                          │
            │                                                  │
            │  Lane C: Icon Sync                               │
            │           (independent)                          │
            │                                                  │
            │  All 3 lanes start simultaneously.               │
            │  Each lane catches its own exceptions.           │
            │  Failure of one lane does NOT affect others.     │
            │                                                  │
            │  Task.WhenAll waits for all 3 with global timeout│
            │                                                  │
            └─────────────────────────────────────────────────┘
                                      │
                                      ▼
                        Route update result → FinalizeStartup
```

### Why Parallel Lanes

The previous design ran stages **sequentially**:
```
License → Update → Icons → Sync   (~18s total)
```

But these dependencies don't actually exist:
- **Update Check** doesn't need License tier or synced data
- **Icon Sync** doesn't need License tier or synced data
- Only **Data Sync** depends on **License** (for tier-based access)

By making lanes parallel, total startup time drops from ~18s to ~11s (the longest lane).
And critically, fault-tolerance improves: if License fails, Update and Icons still complete.

### The Code

```csharp
private static async Task RunEnginePipelineAsync(CancellationToken ct)
{
    try
    {
        // ── Pre-stages (must complete first) ──
        // Stage 1: Local icon manifest (fast — needed before Ribbon shows)
        if (_icons != null) {
            var iconInitTask = _icons.LoadFromDiskAsync();
            await Task.WhenAny(iconInitTask, Task.Delay(IconManifestTimeoutMs, ct));
        }
        if (ct.IsCancellationRequested) return;

        // Stage 2: Network probe (must know if we're online)
        if (_network != null) {
            var probeTask = _network.RequestProbeAsync();
            await Task.WhenAny(probeTask, Task.Delay(NetworkProbeTimeoutMs, ct));
        }
        if (ct.IsCancellationRequested) return;

        // Stage 2.5: Prime the metadata Registry from the local SQLite cache BEFORE the
        // connectivity branch, so the dynamic ribbon/menus work on "frozen" data even when
        // offline. Raises IMetadataRegistry.OnRegistryRebuilt → the Ribbon repopulates.
        var metaOrchPrime = Get<MetadataOrchestrator>();
        if (metaOrchPrime != null)
            await metaOrchPrime.LoadFromSqliteAsync().ConfigureAwait(false);
        if (ct.IsCancellationRequested) return;

        // ── Cloud stages — 3 parallel lanes ──
        if (_state.Snapshot.IsOnline)
        {
            UpdateCheckResult updateCheckResult = null;

            // Lane A: License → Sync (sequential, internally)
            var licenseAndSyncTask = Task.Run(async () =>
            {
                try
                {
                    if (_license != null)
                    {
                        var licenseTask = _license.CheckLicenseAsync();
                        await Task.WhenAny(licenseTask, Task.Delay(LicenseCheckTimeoutMs, ct));
                    }
                    if (ct.IsCancellationRequested) return;

                    // NOTE: local metadata is primed earlier in Stage 2.5, not here, to avoid
                    // rebuilding the registry twice. This lane only runs the network sync.
                    if (!ct.IsCancellationRequested)
                    {
                        var syncManager = Get<SyncManager>();
                        if (syncManager != null)
                            await syncManager.RunAsync(false, false, ct).ConfigureAwait(false);
                    }
                }
                catch (OperationCanceledException) { throw; }  // ← rethrow cancellation
                catch (Exception ex)
                {
                    // Lane A failed — DON'T propagate; let other lanes finish
                    _logger?.LogError("[Lane A] License/Sync failed.", ex, SourceName);
                }
            }, ct);

            // Lane B: Update Check (independent)
            var updateTask = Task.Run(async () =>
            {
                try
                {
                    if (_updateService != null)
                    {
                        var result = await _updateService.CheckForUpdatesAsync().ConfigureAwait(false);
                        if (result != null) updateCheckResult = result;
                    }
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    _logger?.LogError("[Lane B] Update check failed.", ex, SourceName);
                }
            }, ct);

            // Lane C: Icon Sync (independent)
            var iconSyncTask = Task.Run(async () =>
            {
                try
                {
                    if (_icons != null)
                        await _icons.SyncIconsInBackgroundAsync(ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    _logger?.LogError("[Lane C] Icon sync failed.", ex, SourceName);
                }
            }, ct);

            // Wait for all 3 lanes (with global timeout)
            var allLanes = Task.WhenAll(licenseAndSyncTask, updateTask, iconSyncTask);
            await Task.WhenAny(allLanes, Task.Delay(CloudSyncTimeoutMs, ct));

            // Route update result (classify only — UI happens in FinalizeStartup)
            if (!ct.IsCancellationRequested)
                _updatePrompt?.RouteUpdateResult(updateCheckResult);
        }
    }
    catch (OperationCanceledException)
    {
        _logger?.LogInfo("Pipeline cancelled by shutdown.", SourceName);
        ResetStuckStates();
    }
    catch (Exception ex)
    {
        _logger?.LogError("Pipeline failed.", ex, SourceName);
        ResetStuckStates();
    }
}
```

### Lane Dependency Map

| Lane | Stages | Why Sequential Internally |
|------|--------|--------------------------|
| **A** | License → Sync | Sync queries respect license tier (local cache primed in Stage 2.5) |
| **B** | Update Check | Self-contained — version comparison only |
| **C** | Icon Sync | Self-contained — manifest fetch + downloads |

### Failure Matrix

This is the critical property of fault-tolerance:

| Scenario | Lane A | Lane B | Lane C | User Experience |
|----------|:------:|:------:|:------:|----------------|
| Everything works | ✅ | ✅ | ✅ | Full functionality |
| License server down | ❌ | ✅ | ✅ | Update + Icons still install (cached data only) |
| Slow network during Sync | ⏱️ | ✅ | ✅ | Update + Icons finish first, sync continues |
| Update server unreachable | ✅ | ❌ | ✅ | License + Sync + Icons work, no update check this session |
| Icon CDN down | ✅ | ✅ | ❌ | License + Sync + Update work, ribbon uses cached icons |
| User cancels (close Excel) | 🛑 | 🛑 | 🛑 | All lanes cancel cleanly via shared CancellationToken |

### Critical Detail: Exception Handling Per Lane

```csharp
catch (OperationCanceledException) { throw; }  // ← MUST rethrow
catch (Exception ex)
{
    _logger?.LogError("[Lane X] Failed.", ex, SourceName);
    // Don't rethrow — let other lanes finish
}
```

This pattern is **non-negotiable**:
- `OperationCanceledException` MUST propagate — cancellation is a global signal
- All other exceptions MUST be swallowed at lane level — otherwise `Task.WhenAll` propagates
  the first failure, but other lanes are already running and will trigger `UnobservedTaskException`
  which is logged as an unrelated warning

### Cancellation Token Behavior

`ct` is the same token from `Bootstrapper._cts.Token`. Cancelled when:
- User closes Excel mid-startup (`Shutdown` calls `_cts.Cancel()`)
- Add-in is forcibly disabled

When cancelled:
1. All 3 lanes receive cancellation signal simultaneously
2. Each lane's `OperationCanceledException` propagates up to `Task.WhenAll`
3. `Task.WhenAll` itself throws `OperationCanceledException`
4. Outer `catch (OperationCanceledException)` runs `ResetStuckStates()`
5. `task.IsCanceled == true` in `ContinueWith` → `FinalizeStartup(pipelineOk: false)`

### ConfigureAwait(false) Throughout

All lanes run on background thread. `ConfigureAwait(false)` keeps them on the
ThreadPool — faster than capturing/restoring the UI context.

The continuation (`FinalizeStartup`) is what brings us back to UI thread — set explicitly
via `uiScheduler` in the `ContinueWith`.

---

## 7. Phase 5: FinalizeStartup

**Method:** `Bootstrapper.FinalizeStartup(bool pipelineOk)`
**Thread:** UI Thread (via uiScheduler from ContinueWith)
**Goal:** Mark system ready, optionally send telemetry, optionally show update prompt

### The Method

```csharp
private static void FinalizeStartup(bool pipelineOk = true)
{
    try
    {
        // 1. Status bar — always
        if (_statusBar != null)
        {
            _statusBar.IsSilent = false;
            _statusBar.Clear();
        }

        // 2. Boot status — ALWAYS Ready (user can use the Add-in)
        if (_state != null)
        {
            _state.SetBootStatus(BootStatus.Ready);
            _state.SetExtra("Boot.Phase", pipelineOk ? "Ready" : "Degraded");
        }

        // 3. Telemetry + Update prompt — ONLY if pipeline succeeded
        if (pipelineOk)
        {
            var telemetry = Get<ITelemetryService>();
            telemetry?.TrackIdentity();
            telemetry?.TrackEvent("Addin_Startup_Complete", "System", "Success");

            var taskPaneManager = Get<ITaskPaneManager>();
            _updatePrompt?.ShowUpdatePromptIfNeeded(taskPaneManager);
        }

        _logger?.LogInfo(pipelineOk
            ? "Add-in is now fully operational."
            : "Add-in started in degraded mode.", SourceName);
    }
    catch (Exception ex)
    {
        _logger?.LogError("Error during startup finalization.", ex, SourceName);
    }
}
```

### The Start-up Audit (guard G1a)

The snippet above is abridged. As its step 4, `FinalizeStartup` asks the pure `StartupAudit.Unexpected` which `mbi.*`
assemblies are loaded although no module was pressed, from `AppDomain.CurrentDomain.GetAssemblies()` and
`ModuleSession.ActivatedIds`. If it names any, it logs one Error, `Unexpected module assemblies loaded at start-up: …`,
which reaches telemetry. A module and the platform load on the first press only (design 2.4.1, D-M7), and this line is
how a start-up path that loads them early gets seen. `StartupAuditWiringGuardTests` (Sync.Tests) holds the call.

- **What it found first (#291):** System.Data.SQLite's first connection ran `SQLiteFunction`'s static scan, which calls
  `GetTypes()` on every loaded assembly. Typing `mbiXaddin.dll` resolves the interfaces of the `PlatformBridge/`
  classes, so `mbi.platform` loaded and the Error came at every start. The add-in ships
  `System.Data.SQLite.dll.config` with `No_SQLiteFunctions` = `1` beside the DLL, which only our copy of SQLite reads,
  so the scan never runs.
- **What that rules out:** a `[SQLiteFunction]` type is never registered. Register a function with
  `SQLiteFunction.RegisterFunction` instead. `SqliteFunctionScanGuardTests` (Sync.Tests) fails on the attribute, and
  holds the file and its ClickOnce item.

### Why `BootStatus.Ready` Is Always Set

Subscribers (Ribbon, Commands) wait for `BootStatus.Ready` to enable themselves. If we
left it at `Initializing`:
- All Ribbon buttons stay disabled forever
- User sees a broken Add-in even though most things work
- Only fix is to restart Excel

By setting `Ready` even in degraded mode, the user gets:
- Working buttons (with cached data)
- Visual feedback that something failed (via `Boot.Phase = "Degraded"`)
- Ability to retry manually (e.g., click sync button)

### Why Telemetry Is Conditional

`telemetry.TrackIdentity()` sends:
- `work_email_hint` (email)
- `machine_host` (computer name)
- `location_data` (region)

If the pipeline failed:
- We don't know if the user is licensed → may report wrong tier
- Network is likely down → telemetry will fail anyway
- Sending bad data pollutes analytics

Better to skip and re-send next session.

---

## 8. Phase 6: Shutdown

**File:** `ThisAddIn.cs` and `Bootstrapper.cs`
**Thread:** UI Thread
**Goal:** Cleanly cancel background tasks, dispose services, release COM objects

### Shutdown Triggers

1. User closes Excel
2. User disables the Add-in via Excel Options
3. Excel crashes (in this case, Shutdown may not run)
4. Add-in updates (handled separately by `VSTOInstaller`)

### Shutdown Sequence

```csharp
// ThisAddIn.cs
private void ThisAddIn_Shutdown(object sender, EventArgs e)
{
    if (Interlocked.Exchange(ref _isShutdownProcessed, 1) == 1) return;

    try
    {
        // 1. Ribbon first — disconnects events, cleans commands
        ShutdownRibbon();

        // 2. Bootstrapper — cancels tasks, disposes services
        Bootstrapper.Shutdown();

        // 3. COM message filter — last
        MessageFilter.Revoke();

        // 4. Unhook global handlers
        AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;
        TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;
    }
    catch (Exception ex)
    {
        Debug.WriteLine("Shutdown Error: " + ex.Message);
    }
}
```

Since #582, a step 0 runs before the block above, in its own `try`: `ModuleSession.ShutdownIfActivated()` stops the
modules and their shell windows while Excel's windows still exist (design 3.2.6). It touches nothing when no module was
pressed this session (rule L7). `ThisAddInShutdownGuardTests` (Sync.Tests) holds it there.

### Bootstrapper.Shutdown

```csharp
public static void Shutdown()
{
    try
    {
        _logger?.LogInfo("Initiating Bootstrapper shutdown...", SourceName);

        if (_cts != null)
        {
            _cts.Cancel();
            _cts.Dispose();
            _cts = null;
        }

        _network?.Stop();

        // AddinServices.Shutdown disposes everything in the DI container
        AddinServices.Shutdown();
    }
    catch (Exception ex)
    {
        Debug.WriteLine($"Bootstrapper.Shutdown error: {ex.Message}");
    }
}
```

### Why This Order

| Step | Reason |
|------|--------|
| Ribbon FIRST | Stops new clicks from triggering services |
| Cancel CTS | Signals running tasks to stop |
| Stop network | No more probes |
| AddinServices.Shutdown | Disposes everything (DB closes, logger flushes) |
| MessageFilter.Revoke | Last — no more COM calls expected |

### Shutdown Constraints

- **Excel waits ~5 seconds** for `ThisAddIn_Shutdown` to return
- After timeout: process killed forcefully → background tasks die mid-write
- After teardown: services are disposed, accessing them throws `ObjectDisposedException`

This is why `OnGlobalStateChanged` and command handlers must check `_isUIReady` flag.

---

## 9. Common Failures and How to Diagnose

### Symptom: Add-in disappears from Ribbon after restart

**Cause:** Hard-disable due to unhandled exception
**Diagnose:**
1. Open Excel Options → Add-ins → Disabled Items
2. Look for "mbiXaddin" — re-enable it
3. Check `%LocalAppData%\Microsoft\Office\AddinErrors.txt`
4. Check our logs: `%LocalAppData%\MBI Corp\mbiXaddin\Logs\`

**Fix:** Find the exception in logs, ensure it's caught.

### Symptom: Excel freezes for 30 seconds at startup

**Cause:** Pipeline running on UI thread (regression of Phase 2)
**Diagnose:**
1. Check `Bootstrapper.Initialize` — is it `await`ing instead of `Task.Run`?
2. Check pipeline stages — any synchronous I/O calls?

**Fix:** All I/O must use `await` with proper async methods.

### Symptom: Buttons stay grayed out forever

**Cause:** `BootStatus` stuck on `Initializing`
**Diagnose:**
1. Check logs for `"FinalizeStartup error"`
2. Check if `_state.SetBootStatus(BootStatus.Ready)` was called
3. Check if `OnStateChanged` handlers throw (would silently break propagation)

**Fix:** `FinalizeStartup` MUST set `BootStatus.Ready` always — even in error paths.

### Symptom: Telemetry sent twice

**Cause:** Pipeline ran twice (re-entry into `Initialize`)
**Diagnose:**
1. Check `_isInitialized` guard in `Bootstrapper.Initialize`
2. Should be `Interlocked.Exchange` (atomic)

**Fix:** First-call wins pattern with Interlocked.

### Symptom: "ObjectDisposedException" during sync

**Cause:** Service used after Shutdown
**Diagnose:**
1. Stack trace points to which service
2. Check if user clicked button as Excel was closing

**Fix:** Subscribers must check `_isUIReady` flag before processing events.

---

## 10. Adding a New Service

To add a new service `IMyService`:

### Step 1: Define Interface and Implementation

```csharp
// In appropriate namespace (e.g., mbiXaddin.Features.MyFeature)
public interface IMyService { ... }
public sealed class MyService : IMyService { ... }
```

### Step 2: Register in `AddinServices.Initialize`

Add to the appropriate section based on dependencies:

```csharp
// If it depends on logger and storage:
services.AddSingleton<IMyService, MyService>();
```

**Place it AFTER** its dependencies (e.g., after `ILoggerService` if you depend on logger).

> **Exception — Module types:** Never register an `mbi.*` type, `ModuleSession`, or any type under `PlatformBridge/` in `AddinServices.Initialize` (rule L2, guard G1c). A module composes its own objects in `Initialize(IModuleHost)`.
>
> **A module's ribbon command is not a service either.** The ribbon makes one `ModuleCommand` per entry of `ModuleCatalog.All`, in `CreateModuleCommands`, with the other commands, through `ActivatorUtilities.CreateInstance` and the group and button the descriptor names. Adding a module means a catalogue entry and its designer items (design 2.5.1), never a registration here.

### Step 3: Use Constructor Injection

```csharp
public sealed class MyService : IMyService
{
    private readonly ILoggerService _logger;
    private readonly IStorageService _storage;

    public MyService(ILoggerService logger, IStorageService storage)
    {
        _logger = logger;
        _storage = storage;
    }
}
```

**Don't** use `AddinServices.Get<>()` inside services — that's an anti-pattern that hides
dependencies. Use it ONLY in:
- VSTO Ribbon class (no constructor injection support)
- Static helper methods (including `PlatformBridge/ModuleBridge`, which resolves host services on demand for `ModuleHostAdapter`)

### Step 4: Verify Lifecycle

If your service has background work or holds resources:

```csharp
public sealed class MyService : IMyService, IDisposable
{
    private CancellationTokenSource _cts = new();
    private volatile bool _disposed;

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _cts.Cancel();
        _cts.Dispose();
    }
}
```

`AddinServices.Shutdown()` will call `Dispose` automatically through the DI container.

---

## 11. Adding a New Pipeline Stage

To add a new stage, decide first: **does it depend on License, Sync, or neither?**

### Decision Tree

```
Does my stage need license tier (e.g., reads tier-gated data)?
├── YES → Add to Lane A (after License, after/before LocalLoad/Sync as needed)
└── NO → Does it need synced data?
    ├── YES → Add to Lane A (after Sync)
    └── NO → Create a new independent lane (Lane D, E, ...)
```

### Case 1: Add to Lane A (depends on License or Sync)

If the stage needs license tier or synced data, extend Lane A:

```csharp
var licenseAndSyncTask = Task.Run(async () =>
{
    try
    {
        // ... existing License + LocalLoad + Sync ...

        // ── NEW STAGE — runs after Sync ──
        if (!ct.IsCancellationRequested)
        {
            var myService = Get<IMyService>();
            if (myService != null)
                await myService.DoStartupWorkAsync(ct).ConfigureAwait(false);
        }
    }
    catch (OperationCanceledException) { throw; }
    catch (Exception ex) { _logger?.LogError("[Lane A] Failed.", ex, SourceName); }
}, ct);
```

### Case 2: New Independent Lane

If your stage is truly independent, add a new lane:

```csharp
// Lane D: My new independent service
var myServiceTask = Task.Run(async () =>
{
    try
    {
        if (_myService != null)
        {
            _logger?.LogDebug("[Lane D] Starting my service...", SourceName);
            await _myService.DoStartupWorkAsync(ct).ConfigureAwait(false);
        }
    }
    catch (OperationCanceledException) { throw; }
    catch (Exception ex)
    {
        _logger?.LogError("[Lane D] Failed.", ex, SourceName);
    }
}, ct);

// Update Task.WhenAll to include the new lane
var allLanes = Task.WhenAll(licenseAndSyncTask, updateTask, iconSyncTask, myServiceTask);
```

### Case 3: Add to Pre-Stages (must run before any lane)

If your stage **must** complete before lanes start (e.g., loads config that all lanes need):

```csharp
// In RunEnginePipelineAsync, before the lanes:

// Stage 1: Local icon manifest ...
// Stage 2: Network probe ...

// ── NEW PRE-STAGE ──
if (_myConfig != null)
{
    var configTask = _myConfig.LoadAsync();
    if (await Task.WhenAny(configTask, Task.Delay(MyConfigTimeoutMs, ct)) != configTask)
        _logger?.LogWarning("Config load timed out. Using defaults.", SourceName);
}
if (ct.IsCancellationRequested) return;

// Then lanes start...
```

### Required Boilerplate for ANY New Lane/Stage

Every new lane MUST follow this pattern:

```csharp
catch (OperationCanceledException) { throw; }   // ✅ rethrow cancellation
catch (Exception ex)
{
    _logger?.LogError("[Lane X] Description.", ex, SourceName);
    // Don't rethrow — fault tolerance
}
```

Every new lane SHOULD:
- Use `ConfigureAwait(false)` on all awaits
- Check `ct.IsCancellationRequested` between sub-stages
- Use a unique `[Lane X]` prefix in logs for debuggability

### Resolve in `ResolveCoreServices`

If you're adding a new injected service:

```csharp
private static void ResolveCoreServices()
{
    _state    = Get<IAddinState>();
    _logger   = Get<ILoggerService>();
    // ... existing ...
    _myService = Get<IMyService>();  // ← ADD
}
```

### Test Cancellation

Set `_cts.Cancel()` mid-stage and verify:
- The lane that's running catches `OperationCanceledException`
- It rethrows (doesn't suppress)
- `task.IsCanceled` is true (not `task.IsFaulted`)
- Other lanes also cancel cleanly
- `ResetStuckStates()` runs in the outer catch

---

## 12. Lifecycle Diagram

```
TIME ──▶
        Phase 0          Phase 1            Phase 2                Phase 4 (background, parallel)        Phase 5
        ────────        ──────────         ───────────           ──────────────────────────────────    ──────────
         Excel    →    ThisAddIn      →   Bootstrapper      →   Pre-stages  +  3 Parallel Lanes    →  Finalize
         loads        _Startup           .Initialize             ┌──────────┐  ┌─────────────────┐    - Status
         the DLL                                                 │ Stage 1: │  │ Lane A:          │      bar Clear
                       1. Globals        1. CaptureContext       │   Icons  │  │ License → Sync   │    - BootStatus
                          handlers       2. AddinServices         │  manifest│  ├─────────────────┤      Ready
                       2. Message           .Initialize          │ Stage 2: │  │ Lane B: Update   │    - Telemetry
                          filter         3. ResolveCoreServices  │  Network │  ├─────────────────┤      (if ok)
                       3. Bootstrapper   4. ResetStuckStates     │   probe  │  │ Lane C: Icons    │    - Update
                          .Initialize    5. Network.Start         └────┬─────┘  └─────────────────┘      prompt
                                         6. Task.Run pipeline         │       All 3 lanes parallel       (if ok)
                                            ↓                         ▼       Each lane fault-tolerant
                                         RETURNS to Excel        Pre-stages   Task.WhenAll waits
                                         (UI is responsive)      sequential   for all
                                                                  ────────────────────────────

UI THREAD:    ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
              [Excel calls Startup]      [Initialize returns]                                  [Finalize]
                                          ▲                                                      ▲
                                          │ (Excel is now usable)                                │
                                          ▼                                                      │
BACKGROUND:                                ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━┘
                                         [Pre-stages → 3 Lanes in parallel]
```

### Time Budget

| Phase | Target | Hard Limit |
|-------|--------|-----------|
| Phase 1 (UI thread) | < 50ms | < 5s (Excel timeout) |
| Phase 2 (UI thread) | < 200ms | < 5s |
| Phase 4 — Pre-stages (background) | < 3s | 5s (with timeout) |
| Phase 4 — Lanes (background, parallel) | < 12s | `CloudSyncTimeoutMs` |
| Phase 5 (UI thread) | < 100ms | < 1s (user-visible) |

**Lane time analysis:**
- Lane A (License → Sync): ~10–12s (the bottleneck)
- Lane B (Update Check): ~2–3s
- Lane C (Icon Sync): ~3–5s

Total Phase 4 time = `max(Lane A, Lane B, Lane C)` ≈ Lane A duration.

If Phase 1 + 2 exceed 5 seconds, Excel may show "Add-in is not responding" dialog.

### Key Insight

**Phase 4 is the long phase, but it's invisible.** The user sees the Ribbon as soon as
Phase 2 returns. Pipeline runs in background, then Phase 5 quietly enables features.

This is the most important property of the lifecycle: **never block the UI thread**.

The parallel lanes architecture adds two more critical properties:
- **Time efficiency:** total time = slowest lane, not sum of all lanes (~40% faster startup)
- **Fault tolerance:** failure of one lane does not block others — degraded mode is real