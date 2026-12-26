# mbiXaddin — Conventions & Coding Rules

> **القواعد الإلزامية للمشروع.**
> أي مخالفة لهذه القواعد ستُعيد إدخال باغ تم إصلاحه.
> اقرأ هذا الملف **قبل** كتابة أي كود في المشروع.

---

## Table of Contents

1. [Why These Rules Exist](#1-why-these-rules-exist)
2. [Rule 1: No Manual UI Thread Posting](#2-rule-1-no-manual-ui-thread-posting)
3. [Rule 2: SHA256 Goes Through HashUtility](#3-rule-2-sha256-goes-through-hashutility)
4. [Rule 3: HTTP Goes Through IHttpClientService](#4-rule-3-http-goes-through-ihttpclientservice)
5. [Rule 4: Sanitize Paths Before Logging](#5-rule-4-sanitize-paths-before-logging)
6. [Rule 5: Release COM Objects in finally](#6-rule-5-release-com-objects-in-finally)
7. [Rule 6: Global Exception Handlers Stay](#7-rule-6-global-exception-handlers-stay)
8. [Rule 7: CacheService Is Deleted — Don't Recreate](#8-rule-7-cacheservice-is-deleted)
9. [Rule 8: Use IRibbonItemDescriptor for Buttons](#9-rule-8-use-iribbonitemdescriptor)
10. [Rule 9: Use ConfigureAwait Wisely](#10-rule-9-configureawait)
11. [Rule 10: Volatile for Cross-Thread bool Flags](#11-rule-10-volatile-bool)
12. [Code Review Checklist](#12-code-review-checklist)

---

## 1. Why These Rules Exist

These conventions emerged from **9 real bugs** found during a comprehensive code review:

| Bug Fixed | Rule That Prevents It |
|-----------|----------------------|
| Race condition in `HashSet.Contains` | Rule 7 (use ConcurrentDictionary patterns) |
| Double UI Thread posting (5 subscribers) | **Rule 1** (no manual Post) |
| Excel ghost processes (COM leak) | **Rule 5** (Marshal.ReleaseComObject) |
| Socket exhaustion from `new HttpClient()` | **Rule 3** (use IHttpClientService) |
| Race in `_pendingOrchestrationApp` static | (use local variables) |
| Silent directory creation failure | (use PathsInitResult) |
| PII leakage in logs (`_dbPath`) | **Rule 4** (SanitizePath) |
| Dispose race condition | **Rule 10** (volatile bool) |
| Stuck state on `IconSyncStatus.Syncing` | (cover all transient states) |

**Each rule below points to a specific bug it prevents.**

---

## 2. Rule 1: No Manual UI Thread Posting

### ❌ DON'T

```csharp
private readonly SynchronizationContext _uiContext;

public MyCommand(...)
{
    _uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
    _state.Changed += OnStateChanged;
}

private void OnStateChanged(AddinSnapshot snap)
{
    _uiContext.Post(s => RefreshUi((AddinSnapshot)s), snap);  // ❌ DOUBLE POST!
}
```

### ✅ DO

```csharp
public MyCommand(...)
{
    _state.Changed += OnStateChanged;
}

private void OnStateChanged(AddinSnapshot snap)
{
    // No Post needed — AddinState.Notify guarantees UI Thread
    RefreshUi(snap);
}
```

### Why

`AddinStateService.Notify()` already captures `SynchronizationContext` in its constructor and posts
events to it. If a subscriber posts again, the event is queued **twice** on the UI thread —
visible flicker, doubled telemetry events, and race conditions.

### Where This Was Fixed

5 subscribers had this duplicate code:
- `DataCommand.cs`
- `IconCommand.cs`
- `UpdateCommand.cs`
- `SubscriptionCommand.cs`
- `mbiXRibbon.cs`

All cleaned up. **Don't reintroduce it.**

### Exception

If you write **non-UI** code (background processing, file I/O) that doesn't touch
controls, you don't need any context handling at all. Just write your async code naturally.

---

## 3. Rule 2: SHA256 Goes Through HashUtility

### ❌ DON'T

```csharp
using (var sha = SHA256.Create())
{
    byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(input));
    return BitConverter.ToString(bytes).Replace("-", "").ToLower();
}
```

### ✅ DO

```csharp
using mbiXaddin.Core;

string hash = HashUtility.Sha256Hex(input);  // ← string overload
string hash = HashUtility.Sha256Hex(byteArray);  // ← byte[] overload
string hash = HashUtility.Sha256Hex(fileStream);  // ← Stream overload (large files)
byte[] raw = HashUtility.Sha256(byteArray);  // ← the 32 bytes themselves, for a signature check
```

### Why

Before: 4 different files implemented their own SHA256 with **inconsistent formatting**
(some used `ToLower()`, some `ToLowerInvariant()`, some `ToUpper()`). Hashes from one
service couldn't be compared with hashes from another.

`HashUtility` is the **single source of truth** — always lowercase hex.

### Where This Was Fixed

- `DeviceFingerprintService.ComputeHash`
- `SqlBuilderService.BuildSchemaHash`
- `UpdateService.VerifyHash`

### Exception

None. Always use `HashUtility`.

---

## 4. Rule 3: HTTP Goes Through IHttpClientService

### ❌ DON'T

```csharp
private readonly HttpClient _http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };

// OR worse:
using (var response = await new HttpClient().GetAsync(url))
{
    // ...
}
```

### ✅ DO

```csharp
private readonly IHttpClientService _http;

public MyService(IHttpClientService http)
{
    _http = http;
}

// String response
var response = await _http.GetAsync(url, scope: null, bypassCache: true);
if (response.Success) { /* use response.Data */ }

// Byte response (downloads)
var response = await _http.GetBytesAsync(url, bypassCache: true);
```

### Why

`new HttpClient()` causes **socket exhaustion** — each instance reserves OS sockets that aren't
released for 4 minutes after disposal. In a long-running Excel session, this exhausts available
sockets and breaks all network calls.

`IHttpClientService` is a singleton with:
- Connection pooling (one socket pool for the entire add-in)
- TLS 1.2 explicit
- Compression (gzip/deflate)
- Proxy + default credentials (for corporate environments)
- Built-in retry logic

### Where This Was Fixed

- `NetworkMonitor.cs` — had its own `HttpClient`
- `UpdateService.DownloadAsync` — used `new HttpClient()` per call

### Exception

None. If you need HTTP, inject `IHttpClientService`.

---

## 5. Rule 4: Sanitize Paths Before Logging

### ❌ DON'T

```csharp
_logger.LogInfo($"Connected → {_dbPath}", "LocalDb");
// Output: "Connected → C:\Users\محمد_البيومي\AppData\Roaming\..."
//                              ^^^^^^^^^^^^^^^ PII LEAK
```

### ✅ DO

```csharp
using mbiXaddin.Core;

_logger.LogInfo($"Connected → {Paths.SanitizePath(_dbPath)}", "LocalDb");
// Output: "Connected → %USERPROFILE%\AppData\Roaming\..."
```

### Why

Windows user profile paths contain the **full user name** (often the real name in Arabic
or English). Log files may be:
- Shared with support for troubleshooting
- Uploaded to crash reporting services
- Stored on shared drives in corporate environments

This is a privacy violation under GDPR and similar regulations.

### What SanitizePath Does

```csharp
public static string SanitizePath(string path)
{
    string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    if (!string.IsNullOrEmpty(userProfile) &&
        path.StartsWith(userProfile, StringComparison.OrdinalIgnoreCase))
    {
        return "%USERPROFILE%" + path.Substring(userProfile.Length);
    }
    return path;
}
```

### When to Use

**Always** when logging:
- File paths
- Database paths
- Cache directory paths
- Download destinations
- Workbook paths (if user opened them from their profile)

### When NOT to Use

- Application install path (typically `C:\Program Files\...` — no PII)
- Public paths (like `C:\Temp`)
- Hardcoded constants

---

## 6. Rule 5: Release COM Objects in finally

### ❌ DON'T

```csharp
private int GetActiveWindowHwnd()
{
    var win = Globals.ThisAddIn.Application.ActiveWindow;
    return win?.Hwnd ?? 0;
    // ❌ COM RCW leaks — Excel.exe stays in memory after close
}
```

### ✅ DO

```csharp
private int GetActiveWindowHwnd()
{
    object win = null;
    try
    {
        win = Globals.ThisAddIn.Application.ActiveWindow;
        return ((dynamic)win)?.Hwnd ?? 0;
    }
    catch { return 0; }
    finally
    {
        if (win != null && Marshal.IsComObject(win))
            Marshal.ReleaseComObject(win);
    }
}
```

### Why

VSTO uses **Runtime Callable Wrappers (RCW)** to bridge .NET and Excel's COM. Each call to
`Application.ActiveWindow` creates a **new RCW** even if it returns the same logical window.
Without explicit release, RCWs accumulate until you close Excel — at which point Excel may
**hang as a ghost process** (not visible but holds locks).

### Rules

1. **`Marshal.ReleaseComObject` in finally** — even if exception occurs
2. **Check `IsComObject`** — protects against fake/null inputs
3. **One Release per Get** — calling Release twice causes COM corruption
4. **Don't release `Globals.ThisAddIn.Application`** — VSTO owns it

### Where This Was Fixed

- `TaskPaneManager.GetActiveWindowHwnd`
- `TaskPaneManager.GetOrCreateTaskPaneForActiveWindow`

### Common COM Methods That Need Release

| Excel Property | Returns | Release Needed? |
|----------------|---------|----------------|
| `Application.ActiveWindow` | Window | ✅ Yes |
| `Application.ActiveWorkbook` | Workbook | ✅ Yes (if you stored it) |
| `Application.Workbooks` | Workbooks | ✅ Yes |
| `Workbook.Worksheets` | Sheets | ✅ Yes |
| `Worksheet.Cells` | Range | ✅ Yes |
| `Globals.ThisAddIn.Application` | Application | ❌ No (VSTO owns it) |

---

## 7. Rule 6: Global Exception Handlers Stay

### ✅ ALREADY DONE — DON'T REMOVE

In `ThisAddIn_Startup`:
```csharp
AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
```

In `ThisAddIn_Shutdown`:
```csharp
AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;
TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;
```

### Why

Without these handlers, **any uncaught exception in any thread** propagates to Excel.
Excel's response: **disable the Add-in permanently** (hard-disable).

The user must:
1. Open Excel Options → Add-ins → COM Add-ins → manage
2. Re-enable the disabled add-in
3. Restart Excel

This is **catastrophic UX** — users blame the product, not the dev who forgot a try/catch
in a `Task.Run`.

### Critical Detail: SetObserved()

```csharp
private static void OnUnobservedTaskException(object sender, UnobservedTaskExceptionEventArgs args)
{
    args.SetObserved();  // ← MUST BE CALLED
    // ... logging
}
```

In .NET 4.x, an unobserved Task exception **crashes the process** during garbage collection
unless `SetObserved()` is called. Without it, the handler logs the error then Excel still dies.

### When NOT to Touch

These handlers are **safety nets**, not error handling. Don't:
- Show dialogs from inside them (might re-enter)
- Throw new exceptions from inside them
- Call services that might be disposed (use try/catch around `AddinServices.Get`)

---

## 8. Rule 7: CacheService Is Deleted — Don't Recreate

### Why

`CacheService.cs` was **dead code** — defined but never used. The only "user" was a registration
in `AddinServices` that resolved nothing. It's been:

1. Excluded from the project in Visual Studio
2. The DI registration removed
3. The `using mbiXaddin.Infrastructure.Caching` removed from `AddinServices.cs`

### If You Need Caching

Don't recreate `CacheService`. Instead:

**Option 1 — In-memory dictionary** (most cases):
```csharp
private readonly ConcurrentDictionary<string, MyData> _cache = new(StringComparer.OrdinalIgnoreCase);

public MyData Get(string key) =>
    _cache.GetOrAdd(key, k => LoadFromSource(k));
```

**Option 2 — File cache** (use existing `IStorageService`):
```csharp
string cachePath = _storage.GetCacheFilePath("my-key", "json");
if (_storage.FileExists(cachePath))
{
    var json = await _storage.ReadTextAsync(cachePath);
    return JsonConvert.DeserializeObject<T>(json);
}
```

**Option 3 — HTTP cache** (built into `IHttpClientService`):
```csharp
var response = await _http.GetAsync(url);  // Uses cache if not expired
var fresh = await _http.GetAsync(url, bypassCache: true);  // Force refresh
```

---

## 9. Rule 8: Use IRibbonItemDescriptor for Buttons

### ❌ DON'T

If you need a new type of button, don't copy-paste a Create method:

```csharp
private static RibbonButton CreateMyNewButton(  // ❌ DRY violation
    RibbonFactory factory, MyNewModel item, ...)
{
    var btn = factory.CreateRibbonButton();
    btn.Label = item.Label ?? item.Key;
    // ... 20 more lines, identical to CreateRibbonItem
}
```

### ✅ DO

Make your model implement `IRibbonItemDescriptor`:

```csharp
public sealed class MyNewModel : IRibbonItemDescriptor
{
    public string Key { get; set; }
    public string Label { get; set; }
    public string ScreenTip { get; set; }
    public string SuperTip { get; set; }
    public string Action { get; set; }
    public string Icon { get; set; }
    public bool Enabled { get; set; } = true;

    // Custom properties on top:
    public int Priority { get; set; }
    public string Category { get; set; }
}
```

Then `CreateRibbonItem` works automatically — **zero code changes** in `RibbonContentBuilder`.

### Where This Was Fixed

- `CreateQueryButton` + `CreateCustomButton` (100% identical) → unified into `CreateRibbonItem`
- `CustomMenuItem` and `QueryItem` both implement `IRibbonItemDescriptor`

See `_Guide__RibbonContentBuilder.md` for full details.

---

## 10. Rule 9: Use ConfigureAwait Wisely

### Background Services (Network, DB, File I/O)

```csharp
// ✅ ConfigureAwait(false) — don't capture UI context
public async Task<string> ReadFileAsync(string path)
{
    using (var reader = new StreamReader(path))
    {
        return await reader.ReadToEndAsync().ConfigureAwait(false);
    }
}
```

### UI Code (Commands, State Subscribers)

```csharp
// ✅ ConfigureAwait(true) or omit — needs UI context to update controls
public async Task ExecuteAsync()
{
    var data = await _service.GetDataAsync().ConfigureAwait(true);
    _button.Label = data.Label;  // Must be on UI thread
}
```

### Inside SafeExecuteAsync (mbiXRibbon)

```csharp
private async void SafeExecuteAsync(Func<Task> command, ...)
{
    try
    {
        await command().ConfigureAwait(true);  // ✅ stay on UI thread for error dialog
    }
    catch (Exception ex)
    {
        DialogHelper.ShowError(...);  // UI call — needs context
    }
}
```

### Why

`ConfigureAwait(false)` releases the thread to the pool — faster, but loses access to
`SynchronizationContext.Current`. UI calls after `ConfigureAwait(false)` will **crash or
silently fail**.

In services that don't touch UI: always `ConfigureAwait(false)` for performance.

In commands: `ConfigureAwait(true)` (or omit it) so dialogs and ribbon updates work.

---

## 11. Rule 10: Volatile for Cross-Thread bool Flags

### ❌ DON'T

```csharp
public class MyService : IDisposable
{
    private bool _disposed;  // ❌ Not thread-safe

    public void DoWork()
    {
        if (_disposed) return;  // Reads stale value
        // ...
    }

    public void Dispose() { _disposed = true; }  // Write may not be visible
}
```

### ✅ DO

```csharp
public class MyService : IDisposable
{
    private volatile bool _disposed;  // ✅ Cross-thread visibility

    public void DoWork()
    {
        if (_disposed) return;
        // ...
    }

    public void Dispose() { _disposed = true; }
}
```

### Why

Without `volatile`, the JIT compiler may **cache the value in a CPU register**. If thread A
writes `_disposed = true` and thread B reads it later, thread B may see the cached `false`.

In short-lived methods this rarely matters. But in `Dispose` patterns it's critical:
- Background task reads `_disposed` (stale `false`)
- Main thread sets `_disposed = true` and disposes connection
- Background task uses disposed connection → `ObjectDisposedException`

### Alternative: Interlocked

For more complex scenarios, use `Interlocked`:

```csharp
private int _disposed;  // 0 = active, 1 = disposed

public void Dispose()
{
    if (Interlocked.Exchange(ref _disposed, 1) == 1) return;  // already disposed
    // ... cleanup
}
```

### Where This Was Fixed

- `LocalDbManager._disposed` made volatile

---

## 12. Code Review Checklist

Before merging any code, verify:

### Network & I/O
- [ ] No `new HttpClient()` — uses `IHttpClientService`
- [ ] No `SHA256.Create()` — uses `HashUtility`
- [ ] All file paths use `Paths.*` constants (not hardcoded)
- [ ] No `using System.Net.Http` unless really needed

### State & UI
- [ ] No `_uiContext.Post` in `OnStateChanged` handlers
- [ ] No `SynchronizationContext.Current` capture in command constructors
- [ ] UI updates happen inside `RefreshUi(snap)` directly

### Logging
- [ ] Paths in logs use `Paths.SanitizePath()`
- [ ] No emails, passwords, license keys in logs
- [ ] No full SQL with parameter values (use parameterized queries)
- [ ] Level, source and code follow `[GUIDE] Log.md` §2.3–§2.6: one `Severity` scale; the level rule by build (§2.4); `private const string LogSource = nameof(ClassName);` on every call; a finding's code once at the end as `(AREA_PROBLEM)`

### COM (VSTO-specific)
- [ ] Every `ActiveWindow` / `Workbooks` access uses `Marshal.ReleaseComObject` in finally
- [ ] `Globals.ThisAddIn.Application` is NOT released (VSTO owns it)
- [ ] No COM calls in `Dispose` after services are torn down

### Threading
- [ ] Cross-thread bool flags marked `volatile`
- [ ] Lazy initialization uses double-check pattern with lock
- [ ] No long-running operations on UI thread (use `Task.Run`)
- [ ] `ConfigureAwait(false)` in services, `(true)` or omitted in commands

### Disposal
- [ ] Every IDisposable used in `using` block or has explicit `Dispose()`
- [ ] Subscribers unhook events in `Dispose` (e.g., `_state.Changed -= OnStateChanged`)
- [ ] CancellationTokenSource cancelled before disposed

### Error Handling
- [ ] Top-level command handlers wrap in try/catch (use `SafeExecuteAsync`)
- [ ] Background tasks have try/catch — never let exception propagate to TaskScheduler
- [ ] Dispose methods never throw (catch and log instead)

### Architecture
- [ ] No `AddinServices.Get<T>()` inside services — use constructor injection
- [ ] New service registered in `AddinServices.Initialize` *(exception: module types (`mbi.*`), `ModuleSession`, and `PlatformBridge/` types are never registered — modules compose their own objects in `Initialize(IModuleHost)`, rule L2 / guard G1c)*
- [ ] No circular dependencies (A → B → A) in DI

### Modules and optional tabs (M1, design 2.5)
- [ ] A module's group and button are written only by its `ModuleCommand`; `HasOwner` asks `ModuleCatalog.OwnsControl` (G4)
- [ ] A tab's `Visible` is written only through `SetTabShown`, which asks `OptionalTabRule`; a toggle that shows a tab goes through `ApplyOptionalTabToggle` (G5)
- [ ] The first-run reduction skips the tab `ShouldReduceTab` keeps, the Module tab (G15)
- [ ] A module press decides again at the press: `ModuleButtonView.PressBlocked(latch, raw flag)`, then `ClickActionFor`; only Ready and a pending retry open the module
- [ ] Nothing on the start-up path loads an `mbi.*` assembly before a press (G1a), and no type carries `[SQLiteFunction]` (#291)

### Documentation
- [ ] Public API has XML doc comments
- [ ] Magic strings in `SystemConstants`
- [ ] Complex logic has inline comments explaining "why" (not "what")

---

## Quick Reference

| Need | Use This |
|------|----------|
| Compute SHA256 | `HashUtility.Sha256Hex()` |
| Make HTTP request | inject `IHttpClientService` |
| Log a path | wrap in `Paths.SanitizePath()` |
| Subscribe to state | `_state.Changed += OnStateChanged;` (no Post needed) |
| Build a Ribbon button | implement `IRibbonItemDescriptor` |
| Cache data | `ConcurrentDictionary` or `IStorageService` |
| Cross-thread bool | `volatile bool` |
| Catch all exceptions | already done in `ThisAddIn` global handlers |
| Release Excel COM object | `Marshal.ReleaseComObject` in finally |

---

## When Rules Conflict with Existing Code

If you find code that violates these rules **outside** the files reviewed in the audit
(see `_Guide__StartupLifecycle.md` and `_Guide__AddinState.md` for the audited list):

1. **Don't fix it in the same PR as your feature** — separate concerns
2. **Open a refactor task** with a link back to this guide
3. **Add a TODO comment** pointing to the relevant rule:
   ```csharp
   // TODO: Conventions Rule 3 — replace with IHttpClientService
   var client = new HttpClient();
   ```

This keeps PRs reviewable and prevents scope creep.