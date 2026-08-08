# mbiXaddin — AddinState & Notify Pattern Guide

> **The state engine that drives the entire UI.**
> Understanding the `Notify` pattern is critical — it's the reason 5 files no longer
> have `_uiContext.Post`, and the reason the Add-in updates correctly across threads.

---

## Table of Contents

1. [What Is AddinState](#1-what-is-addinstate)
2. [Why Centralize State](#2-why-centralize-state)
3. [The Notify Pattern](#3-the-notify-pattern)
4. [Subscribers — The Right Way](#4-subscribers)
5. [How State Mutations Work](#5-how-state-mutations-work)
6. [The Snapshot Pattern](#6-the-snapshot-pattern)
7. [Threading Guarantees](#7-threading-guarantees)
8. [The User Action Scope](#8-the-user-action-scope)
9. [Common Patterns](#9-common-patterns)
10. [Anti-Patterns to Avoid](#10-anti-patterns)
11. [Testing State Logic](#11-testing-state-logic)
12. [Adding New State Properties](#12-adding-new-state-properties)

---

## 1. What Is AddinState

`AddinStateService` (implements `IAddinState`) is the **single source of truth** for the
add-in's runtime state. It tracks:

| Domain | Examples |
|--------|----------|
| **Boot** | `SystemBootState`, `Origin` (UserAction vs Background) |
| **Network** | `Connectivity` (Online/Offline/Checking), recovery state |
| **License** | Status, user profile, last check time |
| **Data Sync** | Status, error, last report |
| **Update** | Status, new version, download URL, hash |
| **Icons** | Status, count, version |
| **Extra** | Free-form key/value pairs |

Every UI element (Ribbon buttons, status bar, panels) **subscribes** to state changes and
re-renders when something changes.

### File Layout

```
AddinState.cs
├── enums          (BootStatus, ConnectivityStatus, etc.)
├── MutableState   (internal — only the service touches it)
├── AddinSnapshot  (immutable — what subscribers receive)
├── IAddinState    (the public interface)
└── AddinStateService (the implementation)
```

---

## 2. Why Centralize State

### The Old Way (Bad)

Imagine each component owning its own state:

```csharp
// In RibbonButton:
private bool _isLoading;

// In CommandBase:
private bool _isLoading;

// In StatusBar:
private bool _isLoading;
```

Three sources of truth. They drift. Bugs appear:
- Button shows "Loading..." but status bar shows "Ready"
- Multiple syncs run simultaneously
- Recovery from errors leaves UI in inconsistent state

### The New Way (Good)

```csharp
// Single source:
_state.SetDataSync(DataSyncStatus.Running);

// All subscribers re-render based on snapshot:
private void OnStateChanged(AddinSnapshot snap)
{
    bool busy = snap.DataSync.Status == DataSyncStatus.Running;
    _button.Enabled = !busy;
    // status bar, panels, etc. all see the same snapshot
}
```

**One mutation → many synchronized updates.**

---

## 3. The Notify Pattern

This is the **most important section** in this guide.

### How Notify Works

```csharp
// Inside AddinStateService:
public AddinStateService(ILoggerService logger)
{
    _logger = logger;
    _state = new MutableState();
    _currentSnapshot = _state.ToSnapshot();

    // ★ THE KEY LINE ★
    _uiContext = SynchronizationContext.Current;
}

private void Notify(AddinSnapshot snap)
{
    var handler = Changed;
    if (handler == null) return;

    if (_uiContext != null)
    {
        // Post to UI thread — works from ANY caller thread
        _uiContext.Post(_ =>
        {
            try { handler.Invoke(snap); }
            catch (Exception ex) { _logger?.LogError("UI Notify", ex); }
        }, null);
    }
    else
    {
        // Fallback for unit tests — no UI context available
        try { handler.Invoke(snap); } catch { /* log */ }
    }
}
```

### The Critical Property

**`AddinStateService` is constructed on the UI thread** (during `AddinServices.Initialize`,
which is called from `ThisAddIn_Startup`, which runs on Excel's main thread).

This means `SynchronizationContext.Current` at that moment **IS the UI thread**.
Capturing it once gives the service permanent access to the UI thread.

After that, **anyone** can call `_state.SetX(...)`:
- Background tasks (`Task.Run`)
- Network probes
- Pipeline stages
- Timers

The mutation may happen on any thread, but **subscribers always receive the event on the UI thread**.

### Visual Flow

```
Background Thread                   UI Thread
─────────────────                   ──────────
_syncManager.RunAsync()
   │
   ├── data fetched ──┐
   │                  │
   ├── _state.Set...() ──→ Update mutator ──→ Notify(newSnap)
   │                                              │
   │                                              ▼
   │                                          _uiContext.Post(handler, snap)
   │                                              │
   │                                              ▼
   │                                          (queued on UI thread)
   │                                              │
   ▼                                              ▼
   (continues)                              UI Thread picks up:
                                            ├── DataCommand.OnStateChanged
                                            ├── IconCommand.OnStateChanged
                                            ├── UpdateCommand.OnStateChanged
                                            ├── SubscriptionCommand.OnStateChanged
                                            └── mbiXRibbon.OnGlobalStateChanged
                                                  ↓
                                            All subscribers run with same snapshot
                                            ON THE UI THREAD
```

---

## 4. Subscribers — The Right Way

### ✅ Correct Subscriber Code

```csharp
public sealed class MyCommand : IDisposable
{
    private readonly IAddinState _state;

    public MyCommand(IAddinState state)
    {
        _state = state;
        _state.Changed += OnStateChanged;
        // Initial render with current snapshot
        RefreshUi(_state.Snapshot);
    }

    private void OnStateChanged(AddinSnapshot snap)
    {
        // No Post needed — Notify already put us on UI thread
        RefreshUi(snap);
    }

    private void RefreshUi(AddinSnapshot snap)
    {
        // Safe to touch UI controls here
        _button.Enabled = !snap.IsBusy;
        _button.Label = snap.GetStatusDescription();
    }

    public void Dispose()
    {
        // ALWAYS unsubscribe to avoid leaks
        _state.Changed -= OnStateChanged;
    }
}
```

### ❌ Wrong Subscriber Code (DON'T DO THIS)

```csharp
public sealed class MyCommand : IDisposable
{
    private readonly SynchronizationContext _uiContext;  // ❌ NOT NEEDED
    private readonly IAddinState _state;

    public MyCommand(IAddinState state)
    {
        // ❌ Capturing context manually — Notify already does this
        _uiContext = SynchronizationContext.Current
            ?? new WindowsFormsSynchronizationContext();
        _state = state;
        _state.Changed += OnStateChanged;
    }

    private void OnStateChanged(AddinSnapshot snap)
    {
        // ❌ Double-posting! Event was already on UI thread
        _uiContext.Post(s => RefreshUi((AddinSnapshot)s), snap);
    }
}
```

### Why Double-Posting Is Bad

If 5 subscribers each call `_uiContext.Post`, the UI thread gets **5 extra queued operations**
on top of what `Notify` already posted. Effects:
- Visible flicker (UI updates twice in rapid succession)
- Out-of-order processing (later mutations may arrive before earlier)
- Doubled telemetry/logging
- Tests timing out (waiting for events that already fired)

### What If My Subscriber Does Async Work?

If `OnStateChanged` needs to do async work, it's still safe — the **handler entry**
is on UI thread, and `await` returns to UI thread by default:

```csharp
private async void OnStateChanged(AddinSnapshot snap)
{
    // We're on UI thread here
    if (snap.DataSync.Status != DataSyncStatus.Running)
    {
        var data = await _service.LoadAsync();  // hops to background, comes back
        _label.Text = data.Title;  // back on UI thread — safe
    }
}
```

Note: `async void` is OK here because state event handlers are fire-and-forget.

---

## 5. How State Mutations Work

### The `Update` Pattern

All state changes go through `Update`:

```csharp
// Inside AddinStateService:
private void Update(Action<MutableState> mutator)
{
    AddinSnapshot newSnap;
    lock (_stateLock)
    {
        mutator(_state);                      // 1. apply mutation
        newSnap = _state.ToSnapshot();        // 2. create immutable snapshot
        _currentSnapshot = newSnap;           // 3. atomic swap
    }
    Notify(newSnap);                          // 4. notify outside lock
}

// Public methods are one-liners:
public void SetBootStatus(BootStatus status)
    => Update(s => s.SystemBootState = status);

public void SetDataSync(DataSyncStatus status, string error = null, SyncReport report = null)
    => Update(s => s.DataSync = new DataSyncState(status, error, report));
```

### Why Notify Is Outside the Lock

```csharp
lock (_stateLock)
{
    mutator(_state);
    newSnap = _state.ToSnapshot();
    _currentSnapshot = newSnap;
}
Notify(newSnap);  // ← outside the lock!
```

If `Notify` were inside the lock, and a subscriber tried to read state (e.g., `_state.Snapshot`),
we'd deadlock. By exiting the lock first, subscribers can safely access state during their handlers.

### Why Each Mutation Creates a New Snapshot

`AddinSnapshot` is **immutable** — once created, it never changes. This means:
- Subscribers can hold references safely (won't see partial updates)
- Snapshots can be passed across threads without locks
- State at a point in time is reproducible (helps debugging)

The cost is a small allocation per mutation. For our scale (rare mutations, ~10 properties),
this is negligible.

---

## 6. The Snapshot Pattern

### Anatomy of a Snapshot

```csharp
public sealed class AddinSnapshot
{
    // Raw state
    public BootStatus SystemBootState { get; }
    public ConnectivityStatus Connectivity { get; }
    public DataSyncState DataSync { get; }
    // ... 20+ more

    // Computed properties — derived, no extra storage
    public bool IsBusy =>
        SystemBootState == BootStatus.Initializing ||
        Connectivity == ConnectivityStatus.Checking ||
        IsRecoveringNetwork;

    public bool IsOnline => Connectivity == ConnectivityStatus.Online;
    public bool IsLicenseActive => User != null && User.IsActiveNow;

    // Internal constructor — only built from MutableState
    internal AddinSnapshot(MutableState s) { ... }
}
```

### Computed Properties Save Subscribers Boilerplate

Without `IsBusy`:
```csharp
bool busy = snap.SystemBootState == BootStatus.Initializing
         || snap.Connectivity == ConnectivityStatus.Checking
         || snap.IsRecoveringNetwork;
_statusBar.ShowSpinner(busy);
```

With `IsBusy`:
```csharp
_statusBar.ShowSpinner(snap.IsBusy);
```

Cleaner, harder to forget a case, easier to update logic in one place.

> **`IsBusy` is for GLOBAL indicators only — never for a button.**
> `SystemBootState` stays `Initializing` until *every* lane finishes, so
> `_button.Enabled = !snap.IsBusy` makes a control wait for work it does not depend on.
> That shipped once: three buttons stayed disabled for the whole boot (decision 7-A), and the same
> read later reappeared in their *click* handlers, where it was worse — the button looked alive and
> discarded the click in silence.
>
> A control gates on **its own lane**: `CanUseData`, `CanUseLicense`, `CanUseUpdates`,
> `IconButtonPolicy`. The old `IsUpdateBusy` / `IsLicenseBusy` / `IsIconBusy` conveniences were
> **deleted** for this reason — each one folded the global flag into a single lane and made the
> re-coupling look like the obvious thing to reach for.

### Snapshots Are Read-Only — Always

Never try to modify a snapshot:

```csharp
// ❌ Compile error — properties are getters only
snap.IsBusy = false;

// ❌ Even if you cast, the underlying state is private
((MutableState)snap).IsBusy = false;  // doesn't work
```

The only way to change state is via `IAddinState` methods like `SetBootStatus`.

---

## 7. Threading Guarantees

### What's Guaranteed

| Operation | Thread |
|-----------|--------|
| `_state.SetX(...)` | Any thread (mutation is locked) |
| `_state.Snapshot` | Any thread (volatile read) |
| `_state.Changed` event handler | **Always UI thread** |
| `_state.Changed` event handler exception | Caught and logged — never propagates |

### What's NOT Guaranteed

- **Order of subscriber invocation** — handlers run in subscription order, but don't rely on it
- **Synchronous handling** — `Notify` posts asynchronously; mutation may return before handlers run
- **One mutation = one event** — back-to-back mutations may coalesce in subscriber queue

### Consequences for Subscribers

#### Don't Rely on Mutation-to-Event Timing

```csharp
// ❌ This won't work reliably:
_state.SetIconSyncStatus(IconSyncStatus.Syncing);
Thread.Sleep(100);
Assert.IsTrue(_buttonWasUpdated);  // may not have happened yet!

// ✅ Wait for the event explicitly in tests:
var tcs = new TaskCompletionSource<bool>();
_state.Changed += s => { if (s.IconState == ...) tcs.SetResult(true); };
_state.SetIconSyncStatus(IconSyncStatus.Syncing);
await tcs.Task.WithTimeout(2000);
```

#### Don't Block in Handlers

```csharp
// ❌ Blocks UI for the duration of all handlers:
private void OnStateChanged(AddinSnapshot snap)
{
    LongRunningCalculation();  // freezes UI
}

// ✅ Offload to background:
private void OnStateChanged(AddinSnapshot snap)
{
    Task.Run(() => LongRunningCalculation());
}
```

#### Don't Throw

```csharp
// ❌ Exception is caught by Notify but breaks downstream subscribers
private void OnStateChanged(AddinSnapshot snap)
{
    if (snap.User == null) throw new InvalidOperationException();
}

// ✅ Handle gracefully
private void OnStateChanged(AddinSnapshot snap)
{
    if (snap.User == null) return;  // skip update
    // ...
}
```

---

## 8. The User Action Scope

### What It Is

```csharp
public IDisposable BeginUserAction()
{
    SetOrigin(AddinOrigin.UserAction);
    return new ActionScope(() => SetOrigin(AddinOrigin.Background));
}
```

Used like this:

```csharp
public async Task ExecuteAsync()
{
    using (_state.BeginUserAction())
    {
        // While this scope is active, all background services know
        // the user is actively waiting (Origin = UserAction)
        await _network.RequestProbeAsync(userInvoked: true);
        await _license.CheckLicenseAsync(forceRefresh: true);
    }
    // Scope disposed → Origin reverts to Background
}
```

### Why It Matters

Many services behave differently when origin is UserAction:
- Status bar updates more aggressively (more progress messages)
- Network monitor probes immediately (skips throttle)
- Telemetry includes `userInvoked: true` flag
- UI dialogs are shown for errors (vs. silent log)

Without this scope, a user clicking "Sync" looks identical to an automatic background sync —
same lack of feedback, same silent errors.

### Implementation Note

`ActionScope.Dispose()` uses `Interlocked.Exchange` to ensure it only runs once:

```csharp
private sealed class ActionScope : IDisposable
{
    private readonly Action _onDispose;
    private int _disposed;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
            _onDispose?.Invoke();
    }
}
```

Safe to call `Dispose()` multiple times (e.g., from finally blocks).

---

## 9. Common Patterns

### Pattern 1: Mutation From Background Service

```csharp
// In a service running on background thread:
public async Task RunAsync()
{
    _state.SetDataSync(DataSyncStatus.Running);
    try
    {
        var result = await DoWorkAsync();
        _state.SetDataSync(DataSyncStatus.Succeeded, report: result);
    }
    catch (Exception ex)
    {
        _state.SetDataSync(DataSyncStatus.Failed, error: ex.Message);
    }
}
```

Subscribers automatically see Running → Succeeded/Failed transitions on UI thread.

### Pattern 2: Detecting Transitions

```csharp
private DataSyncStatus _lastSyncStatus = DataSyncStatus.Idle;

private void OnStateChanged(AddinSnapshot snap)
{
    bool justSucceeded =
        snap.DataSync.Status == DataSyncStatus.Succeeded
        && _lastSyncStatus != DataSyncStatus.Succeeded;

    _lastSyncStatus = snap.DataSync.Status;

    if (justSucceeded)
    {
        // One-time action on transition (not on every state change)
        _ribbon?.RefreshAfterSync();
    }
}
```

### Pattern 3: Computed UI State

```csharp
private void RefreshUi(AddinSnapshot snap)
{
    if (snap.IsBlockedByRequiredUpdate)
        ShowOnlyUpdateButton();
    else if (snap.IsBusy)
        DisableAll();
    else if (!snap.IsOnline)
        ShowCachedDataMode();
    else
        ShowNormal(snap);
}
```

State machine logic in one method, easy to test.

### Pattern 4: Multiple State Properties at Once

```csharp
public void SetUpdateResult(string version, string url, string notes, bool isRequired, string sha256)
    => Update(s =>
    {
        s.UpdateState = UpdateStatus.UpdateAvailable;
        s.NewVersion = version;
        s.DownloadUrl = url;
        s.UpdateNotes = notes;
        s.IsUpdateRequired = isRequired;
        s.UpdateSha256 = sha256;
        s.UpdateError = null;
        s.LastUpdateCheck = DateTime.Now;
    });
```

All 7 properties update **atomically** — subscribers see one consistent snapshot, never a
partial update.

---

## 10. Anti-Patterns to Avoid

### ❌ Manual SynchronizationContext Capture

Already covered — see [Section 4](#4-subscribers).

### ❌ Calling Mutation From Inside a Subscriber

```csharp
// ❌ Recursive mutation — easy to cause infinite loop
private void OnStateChanged(AddinSnapshot snap)
{
    if (snap.DataSync.Status == DataSyncStatus.Running)
    {
        _state.SetUpdateStatus(UpdateStatus.Idle);  // triggers another event!
    }
}
```

If you must mutate from inside a handler, use `Task.Run` to break the cycle:

```csharp
private void OnStateChanged(AddinSnapshot snap)
{
    if (snap.DataSync.Status == DataSyncStatus.Running)
    {
        Task.Run(() => _state.SetUpdateStatus(UpdateStatus.Idle));
    }
}
```

### ❌ Storing Snapshots as Long-Lived State

```csharp
// ❌ Stale snapshot
public sealed class MyService
{
    private AddinSnapshot _cachedSnap;  // gets old fast

    public MyService(IAddinState state)
    {
        _cachedSnap = state.Snapshot;
    }
}

// ✅ Always read fresh
public sealed class MyService
{
    private readonly IAddinState _state;

    public MyService(IAddinState state) { _state = state; }

    public void DoWork()
    {
        var snap = _state.Snapshot;  // fresh read
        // use snap
    }
}
```

Snapshots should be local to a method — read at the start, used through the method.

### ❌ Forgetting to Unsubscribe

```csharp
// ❌ Leaks subscriber forever
public MyControl(IAddinState state)
{
    state.Changed += OnStateChanged;
}

// ✅ Implement IDisposable and unhook
public MyControl(IAddinState state) : IDisposable
{
    private readonly IAddinState _state;

    public MyControl(IAddinState state)
    {
        _state = state;
        _state.Changed += OnStateChanged;
    }

    public void Dispose()
    {
        _state.Changed -= OnStateChanged;
    }
}
```

`AddinStateService.Dispose()` clears all subscribers via `Changed = null`, so leaks won't
crash on shutdown — but they prevent the subscriber from being garbage collected during
normal operation.

---

## 11. Testing State Logic

### Unit Test Without UI Context

Since `AddinStateService` falls back to synchronous invocation when `_uiContext == null`,
unit tests work naturally:

```csharp
[Test]
public void SetDataSync_Failed_NotifiesSubscribers()
{
    // No SynchronizationContext.Current in test runners
    var logger = new MockLogger();
    var state = new AddinStateService(logger);

    var receivedSnaps = new List<AddinSnapshot>();
    state.Changed += snap => receivedSnaps.Add(snap);

    state.SetDataSync(DataSyncStatus.Failed, "Network error");

    // Synchronous in tests — no Task.Delay needed
    Assert.AreEqual(1, receivedSnaps.Count);
    Assert.AreEqual(DataSyncStatus.Failed, receivedSnaps[0].DataSync.Status);
}
```

### Integration Test With Captured Context

```csharp
[Test]
public async Task BackgroundMutation_NotifiesOnUIThread()
{
    var uiThreadId = Thread.CurrentThread.ManagedThreadId;
    var notifyThreadId = 0;

    var state = new AddinStateService(logger);
    state.Changed += snap =>
    {
        notifyThreadId = Thread.CurrentThread.ManagedThreadId;
    };

    await Task.Run(() => state.SetBootStatus(BootStatus.Ready));
    await Task.Delay(100);  // wait for Post

    Assert.AreEqual(uiThreadId, notifyThreadId);  // verified UI thread
}
```

---

## 12. Adding New State Properties

To add a new property (e.g., `LicenseExpiryWarning`):

### Step 1: Add to MutableState

```csharp
internal sealed class MutableState
{
    // ... existing
    public bool LicenseExpiryWarning { get; set; } = false;

    // Update Clone()
    public MutableState Clone()
    {
        return new MutableState
        {
            // ... existing
            LicenseExpiryWarning = LicenseExpiryWarning
        };
    }
}
```

### Step 2: Add to AddinSnapshot

```csharp
public sealed class AddinSnapshot
{
    // ... existing
    public bool LicenseExpiryWarning { get; }

    internal AddinSnapshot(MutableState s)
    {
        // ... existing
        LicenseExpiryWarning = s.LicenseExpiryWarning;
    }
}
```

### Step 3: Add to IAddinState

```csharp
public interface IAddinState
{
    // ... existing
    void SetLicenseExpiryWarning(bool warning);
}
```

### Step 4: Implement in AddinStateService

```csharp
public sealed class AddinStateService : IAddinState
{
    // ... existing
    public void SetLicenseExpiryWarning(bool warning)
        => Update(s => s.LicenseExpiryWarning = warning);
}
```

### Step 5: Use From Services

```csharp
// In LicenseService:
if (user.ExpiryDate.HasValue && user.ExpiryDate.Value < DateTime.Now.AddDays(7))
    _state.SetLicenseExpiryWarning(true);
```

### Step 6: React in Subscribers

```csharp
private void RefreshUi(AddinSnapshot snap)
{
    if (snap.LicenseExpiryWarning)
        _expiryBanner.Visible = true;
}
```

That's it. The Notify pattern handles thread switching automatically — you only think about
what state to mutate and what to render.

---

## Quick Reference Card

| Action | Code |
|--------|------|
| Subscribe to changes | `_state.Changed += OnStateChanged;` |
| Read current state | `var snap = _state.Snapshot;` |
| Mutate state | `_state.SetX(...);` (any thread) |
| User action scope | `using (_state.BeginUserAction()) { ... }` |
| Unsubscribe | `_state.Changed -= OnStateChanged;` (in Dispose) |

| Don't | Do |
|-------|-----|
| Capture `SynchronizationContext.Current` | Trust `Notify` to handle it |
| `_uiContext.Post(s => RefreshUi(...))` | `RefreshUi(snap)` directly |
| Mutate `MutableState` from outside | Always go through `IAddinState` |
| Hold a snapshot field for hours | Read fresh each time |
| Throw from a subscriber | Catch and log internally |
| Block UI thread in handler | Move long work to `Task.Run` |