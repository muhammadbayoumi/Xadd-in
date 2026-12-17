# Project_Map.md — mbiXaddin

> Single document that lets any developer understand the project **without reading the source**.
> Built incrementally by the iterative Senior-Architect review, one file at a time.
> Reviewed files get a full Module Registry entry; unreviewed files appear in the tree only.

**Project type:** VSTO Excel Add-in · .NET Framework 4.8 · 32-bit Office host · COM Interop · SQLite
**Architecture:** Layered — `Core` (pure logic) → `Infrastructure` (external bridges) → `UI` (ribbon & task panes)

---

## Review Status

| # | File | Status |
|---|---|---|
| 1 | `Core\Identity.cs` | ✅ Reviewed & refactored (Tasks A–D complete) |

---

## Directory Tree

```
mbiXaddin/
├── ThisAddIn.cs                 # VSTO entry point (startup/shutdown)
├── mbiXRibbon.cs                # Ribbon UI definition
├── Project_Map.md               # ← this file
├── Core/                        # Pure logic — no UI/Office/Infrastructure dependencies
│   ├── Identity.cs              # ✅ Single source of truth for identity + storage keys + version
│   ├── Paths.cs                 # AppData-based path resolution (consumes Identity storage keys)
│   ├── Endpoints.cs · HashUtility.cs · PiiScrubber.cs · PresetResolver.cs · SecurityContext.cs · AddinState.cs
│   ├── Bootstrap/ · Constants/ · Diagnostics/ · Entities/ · Models/ · Utils/ · Validation/
│   ├── Modules/                 # Pure: ModuleCatalog (what the host knows of each module), ModuleAccessPolicy, ModuleStatus, ModuleActivations, StartupAudit
│   └── UI/                      # Pure UI decisions: ModuleButtonView (incl. PressBlocked), OptionalTabRule, FirstRunSetupView (ShouldReduceTab), …
├── Infrastructure/              # External bridges (DB, network, telemetry, logging, COM, icons)
│   ├── Database/ · Icon/ · Interop/ · Logging/ · Network/ · Pipeline/ · Telemetry/
│   └── UpdateService.cs · LicenseService.cs · StatusBarService.cs · … (consume Identity)
├── PlatformBridge/              # The only folder that names mbi.* types (rule L5, G1c): ModuleBridge, ModuleHostAdapter, ModuleRuntimeMap, shell services
├── UI/                          # Ribbon commands & task panes
│   ├── Commands/ · TaskPane/Views/   # Commands/ModuleCommand.cs: one per catalogue module, draws its group and button, opens it on a press
│   ├── Modules/ModuleSession.cs # The press's one way to a module: records the activation, then calls ModuleBridge
├── System.Data.SQLite.dll.config # No_SQLiteFunctions = 1, shipped by ClickOnce (#291)
├── Properties/AssemblyInfo.cs   # Assembly attributes — consume Identity constants
├── _Archive/                    # Excluded from build (planned feature, not dead code)
├── Country/ · GUIDE/
```

---

## The module system (M1, #127)

Not yet reviewed file by file; this is the map, and `docs/stationx/STATIONX-DESIGN.md` section 2 is the design.

- **Pure decisions** under `Core/Modules/` and `Core/UI/`, linked into `Core.Tests` and `UI.Tests` (see `tests/TESTING.md`).
- **The ribbon** (`mbiXRibbon.cs`): `tglShowTabModule` in `group1` after Repository, `tabModule` (hidden, before Insert), and per module its group and button (StationX: `grpStationX`, `btnStationX`). `SetTabShown` is the one writer of a tab's `Visible`. `ApplyOptionalTabToggle` serves the Repository and Module toggles. `ApplyModuleTabPolicy` shows the toggle only while a module group shows (D-M2), and `CollapseModuleTabIfEmpty` hides the tab once no group is left.
- **A press:** `ModuleCommand` → `ModuleSession.OpenAsync(id, "open", owner window)` → `ModuleBridge` → the module. Two choices the design does not spell out: the press is blocked by the latch **or** the raw update flag (`ModuleButtonView.PressBlocked`), since a click can come before the latch sees the flag; the owner window is the active window's handle, read at the press, else Excel's own handle, else none (logged at Debug).
- **Release stage:** StationX is `Dark`, so its group and the Module toggle show only in Developer builds.

## Module Registry

### `Core\Identity.cs`

**Role:** The single source of truth for the Add-in's identity. A `Core` root abstraction (no
project dependencies) read across every layer and mirrored into the assembly attributes by
`AssemblyInfo.cs`. Holds three deliberately separated concerns: (1) **stable storage keys**,
(2) **branding/assembly metadata**, (3) the **resolved version**.

**Members:**

| Member | Kind | Value | Purpose / consumers |
|---|---|---|---|
| `VendorKey` | `const string` | `"MBI"` | Storage key — `%AppData%` vendor folder. ⚠️ Stable. |
| `StorageKey` | `const string` | `"mbiXaddin"` | Storage key — AppData subfolder, DB/log file prefix, registry key, User-Agent, AssemblyTitle. ⚠️ Stable. |
| `Product` | `const string` | `"mbiX add-in"` | AssemblyProduct + user-facing name (dialogs, status bar, pane title). |
| `Description` | `const string` | `"MBI Excel add-in"` | AssemblyDescription. |
| `Company` | `const string` | `"MBI"` | AssemblyCompany (displayed company). |
| `Trademark` | `const string` | `""` | AssemblyTrademark. |
| `Copyright` | `const string` | `"© 2025 MBI…"` | AssemblyCopyright. |
| `ComVisible` | `const bool` | `false` | [ComVisible] attribute. |
| `TypeLibGuid` | `const string` | `"3eec…"` | [Guid] type-library id. Stable identity. |
| `UnknownVersion` | `private const string` | `"0.0.0.0"` | Sentinel for unresolved version. |
| `Version` | `static readonly string` | resolved | Display, telemetry, update check, User-Agent. |

**Functions Inventory:**

| Function | Signature | Purpose | Returns | Side effects | Edge cases |
|---|---|---|---|---|---|
| `ResolveVersion` | `private static string ResolveVersion()` | Read `AssemblyFileVersion` of the declaring assembly via reflection | Version string, or `UnknownVersion` on failure/empty | `Debug.WriteLine` trace on failure only | Returns sentinel if attribute missing/empty or on any exception (guards against `TypeInitializationException` cascade) |

**Dependency Links:**
- **Imports:** `System`, `System.Diagnostics`, `System.Reflection`. No project dependencies (graph root).
- **Imported by:** `Properties\AssemblyInfo.cs` (all assembly attributes), `Core\Paths.cs` (Vendor/Storage),
  `Infrastructure\Logging\LoggerService.cs`, `Infrastructure\UpdateService.cs`, `Infrastructure\StatusBarService.cs`,
  `Infrastructure\LicenseService.cs`, `Infrastructure\Network\HttpClientService.cs`,
  `Infrastructure\Telemetry\{Usage,Error,Identity}Telemetry.cs`, `UI\Commands\UpdateCommand.cs`,
  `UI\TaskPane\TaskPaneManager.cs`, `ThisAddIn.cs`.

**Critical Notes:**
- 🔒 `VendorKey` / `StorageKey` are **storage contracts** — changing them after release orphans existing
  users' AppData, database (`mbiXaddin_Local.db`), logs, and registry keys. They are kept separate from the
  branding values (which share the same string today) precisely so the brand can change without moving data.
- `Version` reads **AssemblyFileVersion** (the release version), not AssemblyVersion (the CLR binding identity).
  It must equal the version the update server publishes in its manifest, or the update check compares wrongly.
- `Version` resolves at type-initialization time, when `LoggerService` is unavailable (it depends on
  `Paths` → `Identity`); failures are traced via `Debug.WriteLine`, not logged.

**Design Decisions:**
- Storage keys separated from branding metadata to remove a latent footgun (a rebrand silently breaking data paths).
- Reflection (not a code `const`) resolves the version, so the number stays in its conventional home
  (AssemblyInfo / project) where ClickOnce/build tooling manages it — avoiding two sources of truth.
- `AssemblyFileVersion` chosen over `AssemblyVersion` for update-check robustness.
- Member named `TypeLibGuid` (not `Guid`) to avoid shadowing `System.Guid`.
