# Xadd-in's module system: the detailed design

Status: COMPLETE (created 2026-12-01; written 2026-12-03). Written section by section so that an interrupted run
could continue; the resume notes below record the order.

## Resume notes

- Sections planned: 0 conventions and inputs; 1 the module contract; 2 packaging; 3 loading; 4 the Module tab;
  5 safety; 6 access; 7 exits kept open; 8 tests; 9 the first piece; 10 the owner's decisions; 11 what the facts
  settle; 12 risks; 13 spikes; 14 sources.
- 2026-12-03: inputs read; code lines re-checked at `b3a4b11`; one new experiment run (`spike-jit2/`, section 3.2).
- Sections done: 0-14 (all).

## The design on one screen

1. **Two halves.** What the ribbon needs before the first press (id, group, buttons, capabilities, where the code
   lives) is a descriptor in the host, `ModuleCatalog`. Everything else is the module, an `IModule` in its own assembly,
   loaded on the first press. Office cannot create controls after load, and naming a module type at start-up loads it
   (1.1).
2. **One contract** in `mbi.platform`: `IModule` (identity, `Initialize`, entry commands, `Shutdown`) and `IModuleHost`
   (log, settings, access, workbook gateway, dialogs, UI dispatch, background work, shell, theme). No Office, VSTO or
   Xadd-in type crosses it (1.3, 1.5).
3. **Three assemblies**: `mbi.platform` (contract, runtime, shell), `mbi.stationx.core` (pure, `net48;net8.0`),
   `mbi.stationx.ui` (screens). The host references all three for packaging and names no StationX type. ClickOnce
   carries them as copy-local references; four build points of R16 are left for spike S1 (2).
4. **Loading by name** from the add-in folder (`Type.GetType`, probing), never at start-up; the host's `mbi.*` names
   live in two bridge files; a runtime audit, a child-domain test and a source guard prove it (3).
5. **The Module tab**: a toggle beside Repository, one shared helper for every optional tab, one group per module, one
   owner per control. Office hides a tab without a visible group, so the toggle follows the groups (4).
6. **Enablement**: the plan gate in code (Free never locks), plus one switch row per module in `SYS_RIBBON_CONTROLS`,
   read by the host, remove-only, harmless to installed builds; per-account grants later through the signed licence
   (4.4, 6).
7. **Safety**: three guard rings, a crash sentinel, a kill switch without a release, an own contract-version check
   (nothing else checks versions here), and a schema marker per module in the workbook. A stack overflow or a native
   fault still ends Excel; only the separate add-in confines that (5).
8. **Exits**: a signed catalogue swaps the loader and the descriptor source; a separate add-in re-implements
   `IModuleHost`. Neither touches the module (7).
9. **First piece**, about 7.5 days (estimate): the contract, the runtime, the Module tab and an empty StationX group,
   dark in public builds, with its definition of done and a manual script. It starts after the open setup-group stack
   (#33, #79, #80), which rewrites the same ribbon files, has merged (9).
10. **Owner decisions**: D1-D9 in section 10; everything else is settled by the facts (11).

## 0. Conventions, inputs and what changed since the facts were gathered

### 0.1 Conventions

- Code is cited as `path:line` relative to `C:/Users/Muham/Desktop/mbi/Xadd-in` at commit `b3a4b11`, read with
  `git show b3a4b11:<path>` and `git grep <pattern> b3a4b11`. The uncommitted change to `mbiXaddin/mbiXaddin.csproj`
  in the working tree is a local artefact and is ignored.
- Web sources are cited by URL and section. W1-W15 are the Microsoft pages listed in `facts-host.md` 7.4 (W4 and W14
  were re-read on 2026-12-03); W16-W19 are new in this document (section 14). "(unverified)" marks what no source or
  test confirmed. Every effort figure is an estimate for one developer on the owner's machine.
- Interface work (labels, icons, words, placement details) stops at stage 1 (intake) of the design-the-experience
  skill, because Xadd-in has no design profile yet. Where this design needs a user-visible state, it names the state
  and its behaviour, and hands the words and looks to that intake (section 4.7).
- Names follow the owner's rules: assemblies and namespaces lowercase (`mbi.platform`, `mbi.stationx.core`,
  `mbi.stationx.ui`); generic industry terms in code; StationX is built from scratch (the two sample workbooks are test
  data only).

### 0.2 Inputs read

| Input | Used for |
|---|---|
| `docs/stationx/facts-host.md` (complete) | ribbon, Repository toggle, access, start-up, remote levers, errors, assembly loading, guide rules, spike questions |
| `docs/stationx/facts-ui-build.md` (complete) | windows, DPI, controls, build, R16, tests, CI |
| `docs/stationx/facts-excel.md` (summary and headings) | the workbook gateway's constraints (section 1.5) |
| `docs/stationx/STATIONX-DECISIONS.md` | the 15 rulings and the deferred items |
| `out/geometry-app-study/GEOMETRY-APP-VISION.md` sections 2, 6 and 7 | the delivery models, the 12 seams, decisions 9 and 10, the risks |
| `out/geometry-app-study/judge.md` | the scores, the exits (C9a-e spike), the grafts |
| `Xadd-in/.claude/review-profile.md` at `a7c70a9` (added after `b3a4b11`) | the review gate a piece must pass (section 9) |
| Open pull requests on the Xadd-in repository (`gh pr list`, `gh pr view`, `gh pr diff`; read only, 2026-12-03) | collisions with the first piece (0.3) |

### 0.3 The repository moved on after b3a4b11

`main` is now `a7c70a9` ("Merge pull request #48", 2026-12-01 23:00 +0300); `git diff --stat b3a4b11 HEAD` shows 25
files changed. Files this design cites that changed after `b3a4b11`:

| File | Change | Effect on this design |
|---|---|---|
| `mbiXaddin/mbiXRibbon.cs` | six lines inserted between old lines 581 and 582 (`DialogHelper.Initialize(_uiContext, _logger)`) | lines 1-581 cited here are unchanged on `main`; from old line 582 on, add 6 |
| `mbiXaddin/Infrastructure/UI/DialogHelper.cs` | dialogs marshalled to the captured UI context | the module dialog adapter (1.5) goes through `DialogHelper` and inherits it |
| `mbiXaddin/Core/UI/ClickThrottle.cs` | rewritten (stamp where the run proceeds; no wall clock) | the module command uses the shared throttle as it is on `main` |
| `.github/workflows/ci.yml` | each test project must prove it ran tests | new test projects (section 8) must report a non-zero count |
| `mbiXaddin/mbiXaddin.csproj` | one `Compile` line (`BuzzPolicy.cs`) inserted after old line 431 | csproj lines from old line 432 on move down by 1 |

Whoever builds from this design re-locates each cited line on `main` first.

Open pull requests that touch the files the first piece changes (read with `gh pr list` and `gh pr view`, 2026-12-03):

| Pull request | Touches | Effect on this design |
|---|---|---|
| #33, split as #79 and #80 ("First-run setup group", issue #30) | `mbiXRibbon.cs`, `mbiXRibbon.Designer.cs`, `Core/AddinState.cs`, `Bootstrap/Bootstrapper.cs`, `mbiXaddin.csproj`, `Icons/icons_map.json`; it **deletes** `Core/UI/BootPresentation.cs` and removes `IsFirstRunSetup` from the state | the first piece starts after this stack merges (or is closed) and builds on it. The first-run hazard of 4.5 survives in the new code: at #80's head the setup presentation still hides every visible group of every tab except `grpFirstRunSetup` and later sets all of them back to `Visible = true`, so the Module-tab skip moves into that loop |
| #99 ("add the design-the-experience profile") | `.claude/design-the-experience-profile.md` | once merged, Xadd-in has a design profile, and the interface work of 4.7 can go past stage 1 |

The design skill's intake rule says a page someone else is changing is not started; this table is that check for the
first piece.

### 0.4 A new measurement made for this design

`facts-host.md` 7.3 measured that a method naming a type of another assembly loads that assembly when the method is
JIT-compiled. Four shapes the host bridge needs were not measured, so a second console experiment was run in
`out/stationx-design/spike-jit2/` (`host2.cs`, `modlib2.cs`, `results.txt`; .NET Framework 4.8 on this machine, in-box
`csc.exe` with `-optimize+`, x64 and x86, each case in its own `NoInlining` method so that compiling `Main` touches
nothing). Results, identical on both bitnesses:

| Shape in the host | Referenced assembly loaded? |
|---|---|
| A class with an **instance field** typed with a module type, constructed | **yes**, as soon as the method that names the holder class is compiled (before the constructor runs) |
| A static class with a **static field** typed with a module type, touched through another member | no |
| A loaded class with a **method signature** that names a module type, that method never called | no |
| A **delegate** to an event handler whose body names a module type, created but not invoked | no; it loads when the handler runs |

As in `facts-host.md` 7.3, this ran in a console process, not inside Excel's VSTO domain; that Excel behaves the same is
an inference that spike S4 confirms (section 13).

## 1. The module contract

### 1.1 Two halves, because of two facts

Two facts decide the shape of the contract:

1. **Rows never create controls.** A module's tab, group and buttons must be declared in the Ribbon Designer before
   Office loads the ribbon; data rows only fill or configure existing controls (`facts-host.md` 1.2;
   `mbiXaddin/Core/Entities/RibbonControlEntity.cs:95-110`; W4 introduction).
2. **Naming a module type in a start-up path loads the module.** Measured (`facts-host.md` 7.3; section 0.4).

So the part of a module that the ribbon needs before the first press (its identity, its group, its buttons, its
capabilities, where its code lives) must be known **without loading the module**. That part is a **descriptor** held
by the host. Everything else (behaviour, windows, checks) is the **module**, loaded on the first press.

| Half | Lives in | Known when | Holds |
|---|---|---|---|
| Descriptor | the host, `mbiXaddin/Core/Modules/ModuleCatalog.cs` (new, pure) | at start-up, as static data | id, display name, assembly and entry type names, expected contract major, designer control names, capabilities with default minimum tier, release stage, size budget |
| Module | its own assembly (`mbi.stationx.ui` for StationX) | after the first press | `IModule`: identity, version, initialisation, entry commands, the window contributions, the checks, shutdown |

The id (`"stationx"`) is the one key shared by both halves; test G6 (section 8) proves they agree.

Options considered for where the descriptor lives:

| Option | Verdict | Why |
|---|---|---|
| **a. A C# catalogue in the host (pure file)** | **chosen** | No I/O, no parser, checked by the compiler and by tests; the ribbon is the host's anyway, so the ribbon-facing facts belong to it |
| b. Attributes on the module assembly, read by reflection at start-up | rejected | reading them loads the assembly, which is what must not happen |
| c. A JSON manifest beside each module, read at start-up | rejected now, kept as the catalogue exit's shape | adds start-up I/O and a parser for no gain while modules are built in; the descriptor's fields are kept JSON-shaped so a signed manifest can feed the same type later (section 7.2) |
| d. Module rows in `SYS_RIBBON_CONTROLS` | used only for the switch (section 4.4) | rows cannot create the designer group, so they cannot describe a module on their own |

### 1.2 The descriptor (host side)

Pure C# 7.3, no Office, VSTO or WinForms type, so it is linkable into the net8 test projects
(`tests/TESTING.md:37-56`). `LicenseTier` is the host's own enum (`mbiXaddin/Core/Licensing/UserProfile.cs:35-41`).

```csharp
// mbiXaddin/Core/Modules/ModuleCatalog.cs — what the host must know about each module WITHOUT loading it.
namespace mbiXaddin.Core.Modules
{
    public enum ModuleReleaseStage { Dark = 0, Released = 1 }   // Dark = Developer builds only (the grpConsole rule)

    public sealed class CapabilityDescriptor
    {
        public CapabilityDescriptor(string id, LicenseTier defaultMinTier) { Id = id; DefaultMinTier = defaultMinTier; }
        public string Id { get; }                      // "stationx.core", later "stationx.drawings", "stationx.export.dxf"
        public LicenseTier DefaultMinTier { get; }     // every StationX capability is Free until the owner decides tiers
    }

    public sealed class EntryCommandDescriptor
    {
        public EntryCommandDescriptor(string commandId, string buttonControl, string capabilityId) { ... }
        public string CommandId { get; }               // "open"
        public string ButtonControl { get; }           // "btnStationX" — a designer control name
        public string CapabilityId { get; }            // the capability this press needs
    }

    public sealed class ModuleDescriptor
    {
        public string Id { get; }                      // "stationx": lowercase, stable; also the switch key and the settings folder
        public string DisplayName { get; }             // "StationX"
        public string AssemblyName { get; }            // "mbi.stationx.ui"
        public string EntryTypeName { get; }           // "mbi.stationx.ui.StationXModule"
        public int ContractMajor { get; }              // the module contract major this host expects
        public string GroupControl { get; }            // "grpStationX"
        public IReadOnlyList<EntryCommandDescriptor> Commands { get; }
        public IReadOnlyList<CapabilityDescriptor> Capabilities { get; }
        public ModuleReleaseStage Stage { get; }
        public long SizeBudgetBytes { get; }           // all of the module's own DLLs, uncompressed (section 2.5)
        public IEnumerable<string> OwnedControls { get; }   // GroupControl + every ButtonControl (feeds HasOwner, 4.5)
    }

    public static class ModuleCatalog
    {
        public static readonly ModuleDescriptor StationX = new ModuleDescriptor(
            id: "stationx", displayName: "StationX",
            assemblyName: "mbi.stationx.ui", entryTypeName: "mbi.stationx.ui.StationXModule",
            contractMajor: 1, groupControl: "grpStationX",
            commands: new[] { new EntryCommandDescriptor("open", "btnStationX", "stationx.core") },
            capabilities: new[] { new CapabilityDescriptor("stationx.core", LicenseTier.Free) },
            stage: ModuleReleaseStage.Dark, sizeBudgetBytes: 1500000);

        public static readonly IReadOnlyList<ModuleDescriptor> All = new[] { StationX };

        public static bool OwnsControl(string controlName) { ... }   // true for any OwnedControls entry
        public static ModuleDescriptor Find(string moduleId) { ... }
    }
}
```

### 1.3 The module side (`mbi.platform`, namespace `mbi.platform.modules`)

```csharp
namespace mbi.platform.modules
{
    /// The contract this platform build implements. Major: breaking. Minor: additive only.
    public static class ModuleContract
    {
        public const int Major = 1;
        public const int Minor = 0;
        public static bool IsCompatible(int moduleMajor, int moduleMinor)
            => moduleMajor == Major && moduleMinor <= Minor;
    }

    /// What a loaded module says about itself. The host compares Id with its descriptor.
    public sealed class ModuleIdentity
    {
        public ModuleIdentity(string id, string displayName, Version version,
                              int contractMajor, int contractMinor, IReadOnlyList<string> capabilityIds) { ... }
        public string Id { get; }
        public string DisplayName { get; }
        public Version Version { get; }        // the module assembly's version (addinVersion for built-in modules, 2.1)
        public int ContractMajor { get; }      // the contract the module was compiled against
        public int ContractMinor { get; }
        public IReadOnlyList<string> CapabilityIds { get; }   // every capability the module will ask about (1.6)
    }

    /// Where an entry command came from. Plain data: no Office, VSTO or COM type crosses the contract.
    public sealed class EntryContext
    {
        public EntryContext(string commandId, WorkbookRef workbook, IntPtr ownerWindow) { ... }
        public string CommandId { get; }
        public WorkbookRef Workbook { get; }   // the workbook behind the window the press came from; null if none
        public IntPtr OwnerWindow { get; }     // that window's handle, for the shell's owner rules (design-shell.md)
    }

    /// The one entry type of a module assembly.
    /// Rules: public, non-abstract, a public parameterless constructor that does no work (no I/O, no host call).
    public interface IModule
    {
        ModuleIdentity Identity { get; }

        /// Once per session, on Excel's UI thread, after the host checked identity and contract.
        /// The module builds its own object graph here from the host's services. A throw marks the module
        /// Failed for the session (5.1).
        void Initialize(IModuleHost host);

        /// Runs one entry command named in the host's descriptor ("open"). UI thread, inside the host's guard.
        Task RunEntryAsync(EntryContext context, CancellationToken cancellationToken);

        /// Once, when Excel closes or the module is switched off. Must not throw; the host bounds it (5.1).
        void Shutdown();
    }
}
```

Why entry commands and not a fixed `Open()`: StationX needs only "open" now, but a later ribbon button such as
"Write results" or "Check project" is another command id in the descriptor and another branch in `RunEntryAsync`,
with no contract change.

Why `Initialize` and not constructor injection: the host constructs the entry type by name (section 3.3), so the
constructor cannot take services; a constructor that did work would also run before the host had checked identity and
contract.

### 1.4 What the module contributes to the window (the boundary only)

The owner decided one modeless window per module, built from a reusable shell in `mbi.platform`; the shell owns window
behaviour, sidebar and collapse, side pane and tabs, status bar, theme, size and position memory and keyboard access,
and a module supplies only its sections, pane tabs, actions, status items and checks. The shell's internals are
`design-shell.md`'s subject. This is the boundary the module system needs, in namespace `mbi.platform.shell`; its
final shape is owned by `design-shell.md`, and it lands with the shell piece, not with the first piece (section 9).

```csharp
namespace mbi.platform.shell
{
    /// What one module window shows. The module supplies it; the shell renders and owns the window.
    public interface IWindowContent
    {
        string Title { get; }
        IReadOnlyList<SectionGroup> Sections { get; }     // sidebar: the project first, then grouped sections with counts
        IReadOnlyList<IPaneTab> PaneTabs { get; }         // side pane tabs: plan, longitudinal section, cross-section
        IReadOnlyList<IStatusItem> StatusItems { get; }
        IReadOnlyList<ICheck> Checks { get; }
        event EventHandler ContentChanged;                // counts, titles or lists changed
        void Close();                                     // the shell is closing this window: release, never throw
    }

    public sealed class SectionGroup { public string Id { get; } public string Title { get; } public IReadOnlyList<ISection> Items { get; } }

    public interface ISection
    {
        string Id { get; }
        string Title { get; }
        int? Count { get; }                               // shown beside the title; null shows none
        IReadOnlyList<IModuleAction> Actions { get; }     // the action row above the centre
        Control CreateView(IViewContext context);         // the centre view, created on first selection
    }

    public interface IPaneTab
    {
        string Id { get; }
        string Title { get; }
        string CapabilityId { get; }                      // null: always available; otherwise gated through IModuleAccess
        Control CreateView(IViewContext context);
    }

    public interface IModuleAction
    {
        string Id { get; }
        string Label { get; }
        string CapabilityId { get; }
        bool CanExecute { get; }
        event EventHandler CanExecuteChanged;
        Task ExecuteAsync(IActionContext context, CancellationToken cancellationToken);
    }

    public interface IStatusItem { string Id { get; } string Text { get; } StatusTone Tone { get; } event EventHandler Changed; }

    /// Ruling 4: calculate what can be calculated; every finding carries the control that fixes it.
    public interface ICheck
    {
        string Id { get; }
        string Title { get; }
        Task<IReadOnlyList<Finding>> RunAsync(ICheckContext context, CancellationToken cancellationToken);
    }

    public sealed class Finding
    {
        public FindingSeverity Severity { get; }          // Error blocks only the results it feeds (ruling 4)
        public string Code { get; }
        public string Message { get; }
        public string TargetSectionId { get; }
        public IModuleAction Fix { get; }                 // the control that fixes it; null only when no fix exists
    }
}
```

The module opens its window through the host's shell (`IModuleHost.Shell`, 1.5). The shell keeps every window it
opened under the module's id, so the host can close a module's windows without calling module code (the kill switch,
5.5).

Checks are calculation, so `mbi.stationx.core` produces its own pure findings (no platform type) and
`mbi.stationx.ui` maps them to `Finding` with the fix action attached. That keeps the core free of `mbi.platform`
(section 2.2).

### 1.5 What the host gives a module (`IModuleHost`)

Nothing below exposes an Office, VSTO or Xadd-in type, so another host (a separate add-in, section 7.3) can implement
the same interface. Each service is implemented in Xadd-in by an adapter over a service that already exists.

```csharp
namespace mbi.platform.modules
{
    public interface IModuleHost
    {
        IModuleLog Log { get; }
        IModuleSettings Settings { get; }
        IModuleAccess Access { get; }
        IWorkbookGateway Workbooks { get; }
        IModuleDialogs Dialogs { get; }
        IUiDispatcher Ui { get; }
        IBackgroundRunner Background { get; }
        IShell Shell { get; }
        ITheme Theme { get; }
        CancellationToken ShutdownToken { get; }   // cancelled when Excel closes or the module is switched off
        Version HostVersion { get; }
        bool TryGetService<T>(out T service) where T : class;   // optional extensions; additive contract growth (5.6)
    }

    public interface IModuleLog
    {
        void Info(string message);
        void Warning(string message);
        void Error(string message, Exception exception);   // leaves the machine as telemetry: no paths, names or data values
    }

    public interface IModuleSettings                      // per Windows user, per module; never project data
    {
        string Get(string key, string defaultValue);
        void Set(string key, string value);
    }

    public enum AccessState { Pending = 0, Enabled = 1, Locked = 2, Off = 3 }

    public struct AccessDecision
    {
        public AccessDecision(AccessState state, string reasonCode) { State = state; ReasonCode = reasonCode; }
        public AccessState State { get; }
        public string ReasonCode { get; }                 // stable codes: "checking-plan", "plan", "switched-off", "undeclared"
    }

    public interface IModuleAccess
    {
        AccessDecision Decide(string capabilityId);
        event EventHandler Changed;                       // raised when an answer for one of this module's capabilities changes
    }

    public interface IModuleDialogs                       // the host's dialogs: owned by Excel, one voice
    {
        void Inform(string title, string message);
        void Warn(string title, string message);
        void Error(string title, string message);
        bool Confirm(string title, string message, string confirmLabel);
    }

    public interface IUiDispatcher
    {
        bool IsUiThread { get; }
        void Post(Action action);                         // exceptions are caught and logged against the module
    }

    public interface IBackgroundRunner                    // the only sanctioned way off the UI thread (5.2)
    {
        Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> work, string operationName, CancellationToken cancellationToken);
    }
}
```

| Service | Xadd-in adapter over | Rules it carries |
|---|---|---|
| `Log` | `ILoggerService` with source `Module.<id>` | the source convention, one `SourceName` per file (Log guide `:109-120`); every `LogError` is forwarded off the machine by the telemetry sink (`facts-host.md` 6.3), so module messages carry no path, name or cell value; paths through `Paths.SanitizePath()` (Log guide `:791-802`) |
| `Settings` | a JSON file `Paths.LocalRoot\Modules\<id>\settings.json`, written atomically as `StorageService` does (`mbiXaddin/Infrastructure/Storage/StorageService.cs:236-274`: temp file, then `File.Replace`) | per Windows user and per machine (window positions are per machine), under `LocalRoot` (`mbiXaddin/Core/Paths.cs:31-32`), which the updater's purge does not touch (it deletes registry keys, the ClickOnce cache and the old install: `mbiXaddin/Infrastructure/Update/UpdateService.cs:303-312`; judge.md B13). Project settings (tolerance, coordinate system) live in the workbook (rulings 1 and the defaults), never here |
| `Access` | the host's `ModuleAccessPolicy` (section 6) over the `IAddinState` snapshot | `Changed` is raised only when a decision for one of this module's capabilities changes |
| `Workbooks` | a host adapter over the Excel object model and `WorksheetRenderer` | see the seam below |
| `Dialogs` | `DialogHelper` (`mbiXaddin/Infrastructure/UI/DialogHelper.cs`), owned by Excel through `GetExcelOwner()` (`:288-299`) | the voice rules of `CommandDialogCopy` (sentence-case titles that state the outcome, second person, no apology; `facts-host.md` 6.2); on `main` the helper marshals to the UI context (0.3) |
| `Ui` | the UI `SynchronizationContext` the bootstrapper captures (`facts-ui-build.md` 2.5) | modeless forms run on Excel's main thread (VSTO threading page, `facts-ui-build.md` 2.3) |
| `Background` | `Task.Run` wrapped in `try/catch`, cancellation linked to `ShutdownToken`, the result observed | no fire-and-forget; no unobserved fault (5.2) |
| `Shell` | the `mbi.platform` shell, configured by the host with the Excel owner source, the settings store, the theme and the log | `design-shell.md` |
| `Theme` | semantic roles (surface, text, border, accent, warning, danger, success, focus; a spacing and type scale), mapped in phase 1 to `DialogTheme` values, later to the C# tokens generated from the Oxygen repository | modules use it only for what they paint themselves (the drawing canvas); native controls get their look from the shell (native-first) |

The workbook seam, given here only as far as the module system needs it (its detailed design belongs with the workbook
data model; the constraints are `facts-excel.md` sections 2-6):

```csharp
namespace mbi.platform.modules
{
    public sealed class WorkbookRef { public string Key { get; } public string DisplayName { get; } }   // opaque; no COM object, no path

    public enum WorkbookAccess { Editable, ReadOnly, ProtectedView, Busy, Closed }

    public interface IWorkbookGateway
    {
        WorkbookRef GetActiveWorkbook();
        WorkbookAccess GetAccess(WorkbookRef workbook);
        Task<TableRead> ReadTableAsync(WorkbookRef workbook, string tableName, CancellationToken cancellationToken);
        Task<WriteOutcome> WriteTableRowsAsync(WorkbookRef workbook, TableEdit edit, CancellationToken cancellationToken);       // ruling 2
        Task<WriteOutcome> WriteResultSheetAsync(WorkbookRef workbook, ResultSheet sheet, CancellationToken cancellationToken);  // ruling 3
        event EventHandler<WorkbookChangedEventArgs> Changed;   // a debounced hint; the module re-reads and compares fingerprints
    }
}
```

The facts that shape it: Xadd-in has never read a cell nor subscribed to an Excel event (`facts-excel.md` summary 1);
writes through the object model clear Excel's undo stack (summary 2); `Change` does not cover every edit, so a re-read
compared against a stored fingerprint is the only complete check (summary 3); Protected View and read-only files change
what "written at once" means (summary 5); fingerprints must format numbers with the `"G17"` format string and the
invariant culture (summary 9). One rule from the
project's review profile also binds the adapter: COM retry belongs to `MessageFilter`, so the gateway adds no second
retry layer and reports a final refusal as `Busy` (`.claude/review-profile.md:55-58` at `a7c70a9`); whether the filter
covers in-process calls at all is (unverified) (`facts-excel.md` summary 7).

### 1.6 Capabilities

A capability is a string id owned by one module (`"stationx.core"`). Its default minimum tier sits in the host's
descriptor (1.2), so the ribbon can lock a button without loading the module. The module refers to capability ids only
as constants and asks `IModuleAccess.Decide(id)` before it runs anything gated; it never reads a tier. The module lists
the ids it will ask about in `ModuleIdentity.CapabilityIds`; at activation the runtime compares them with the
descriptor, and an id the descriptor does not declare is answered `Off` and logged (fail closed). Test G6 proves the two
lists match. The rule itself is section 6.

### 1.7 Where this contract differs from the earlier study

| Earlier study (`GEOMETRY-APP-VISION.md` 2.3) | Now | Why |
|---|---|---|
| Seam 12: the UI sees four small interfaces it owns (`IGeometryLog`, `IThemeTokens`, `IPaneHost`, `IWorkbookGateway`) | One `IModuleHost` in `mbi.platform`, shared by every module, with settings, access, dialogs, UI dispatch, background work, the shell and a shutdown token as well | the owner chose a module system with one contract for many modules; a per-module set of interfaces would be copied per module |
| `IPaneHost` and `RemoveView(key)` on `ITaskPaneManager` (seams 9, 12) | `IShell`; the shell closes a module's windows by module id | the owner chose one modeless window and no task pane |
| Seam 4: "services registered in the container" | module services are never registered in the host container; the module builds its own graph in `Initialize` | registering a module type in `AddinServices.Initialize` loads its assembly at start-up (measured, `facts-host.md` 7.3) |
| Seam 2: one `GeometryCommand` owns the group | one generic `ModuleCommand` per descriptor (section 4.5) | DRY across modules |
| Seams 1, 3, 5, 6, 8, 10, 11 | kept: a pure core project, one access policy with the Free rule, a dark launch, a remove-only switch row, a crash sentinel, the workbook as the document, data by key | still true at `b3a4b11` (`facts-host.md` 0, ledger) |

## 2. Packaging

### 2.1 The assemblies

| Assembly | Role | Project and target | References |
|---|---|---|---|
| `mbi.platform` | the module contract (`mbi.platform.modules`), the module runtime and loader (5.1), the window shell (`mbi.platform.shell`, `design-shell.md`), the theme roles (`mbi.platform.theme`), small guard helpers for module UI code | SDK-style, `net48` (WinForms) | BCL, `System.Windows.Forms`, `System.Drawing`; no package at first |
| `mbi.stationx.core` | pure calculation: alignment, profile, supports, sections, level comparison, points, the schema version and its migrations, findings as plain types | SDK-style, multi-target `net48;net8.0` | BCL only |
| `mbi.stationx.ui` | `StationXModule : IModule`, the window content, section views, pane tabs (drawings later), the mapping of core findings to `Finding` | SDK-style, `net48` | `mbi.platform`, `mbi.stationx.core`, WinForms, `System.Drawing` |
| `mbiXaddin` (exists) | the host | legacy VSTO csproj, `net48` | adds a `ProjectReference` (Copy Local) to all three |

Choices inside the table, with the reason:

- **`net48;net8.0` for the core**: the add-in needs `net48`; the net8 test projects can then reference the core as a
  project instead of linking files (`facts-ui-build.md` 5.4: tests cannot reference the VSTO project today, and whether
  a `net8.0` project may reference a `net48` library is unverified). It also avoids the open question whether a
  `netstandard2.0` library drags facade assemblies into the VSTO publish (`facts-ui-build.md` 5.4, unverified). The
  earlier study made the same choice (`GEOMETRY-APP-VISION.md` 2.3 seam 1).
- **`<LangVersion>7.3</LangVersion>` in all three**: the host compiles at C# 7.3 because the legacy csproj sets no
  language version (`facts-ui-build.md` 5.1); one language level for all production code keeps a construct that builds
  in CI from failing in the release build. Tests keep `latest` (`tests/*/*.csproj:8`).
- **`<Version>$(addinVersion)</Version>`** (and the matching assembly and file versions) in each new project:
  `Directory.Build.props` reaches every project below the root (`facts-ui-build.md` 5.2; `Directory.Build.props:40-42`),
  so every assembly carries the host's version and one release has one number. Test G10 extends
  `VersionConsistencyTests` (`tests/Core.Tests/VersionConsistencyTests.cs:62-95`) to the new projects.
- **Folders** (recommended): `platform/mbi.platform/`, `modules/stationx/mbi.stationx.core/`,
  `modules/stationx/mbi.stationx.ui/`; tests `tests/Modules.Tests/` (`net48`) and `tests/StationX.Core.Tests/`
  (`net8.0`). One `<Project Path="..." />` line each in `mbiXaddin.slnx` (`mbiXaddin.slnx:1-13`). The source guards that
  scan only `mbiXaddin/` are widened to the new folders (`tests/Core.Tests/FakeAsyncGuardTests.cs:135-140`).

Options considered for the split:

| Option | Verdict | Why |
|---|---|---|
| **a. Three assemblies: platform, core, ui** | **chosen** (the owner's decision) | the core stays pure and testable; the screens stay out of the host; the platform is shared by every module and by Xadd-in's own tools |
| b. Split `mbi.platform` into a contract assembly and a shell assembly | not now | the host never loads `mbi.platform` at start-up (3.1), so a separate contract assembly saves no start-up time; it would help only a signed catalogue whose modules compile against a frozen contract, and splitting then is a move (7.2) |
| c. Module code as folders inside `mbiXaddin.dll` | rejected | it would load and grow with the host ("Keep the DLL small", Startup guide `:110`) and close both exits |

### 2.2 The dependency rules

| From \ To | BCL | WinForms, `System.Drawing` | Office interop, VSTO | `mbi.platform` | `mbi.stationx.core` | `mbi.stationx.ui` | `mbiXaddin` |
|---|---|---|---|---|---|---|---|
| `mbi.stationx.core` | yes | **no** | **no** | **no** | | **no** | **no** |
| `mbi.stationx.ui` | yes | yes | **no** | yes | yes | | **no** |
| `mbi.platform` | yes | yes | **no** | | **no** | **no** | **no** |
| `mbiXaddin` | yes | yes | yes | yes, in the bridge files only (3.2) | packaging only; no type named | packaging only; no type named | |

Why each "no" matters:

- The core references nothing of the interface or the host, so it runs under any host (Xadd-in, a separate add-in, a
  test, a future out-of-process tool), and the net8 tests exercise the real calculation. Findings cross as its own
  plain types (1.4).
- No module touches Office interop: Excel is reached only through `IWorkbookGateway` (1.5), so the COM release rule
  (Conventions Rule 5) and the busy handling live in one adapter, and another host can implement the gateway.
- Nothing references `mbiXaddin` (it would be circular anyway), so the platform and the modules can move to another
  add-in unchanged (7.3).
- The host never names a `mbi.stationx.*` type: it loads the module by name (3.3). Adding a module therefore changes
  the host's designer, its catalogue and its package references, but no host logic.

Test G7 enforces the table: reflection over the built assemblies (`Assembly.GetReferencedAssemblies()`), plus source
guards for the host side (section 8).

### 2.3 How they ship inside the add-in today, and question R16

The facts (`facts-ui-build.md` 5.4-5.6):

- A `ProjectReference` becomes a `Reference` item; `Private` is Copy Local; project references are **not transitive**
  in .NET Framework, so `mbiXaddin.csproj` references all three new projects, not only `mbi.stationx.ui`.
- ClickOnce marks a Copy Local reference "Include (Auto)" and copies it into the application folder at installation;
  the shipped 1.0.1.1 manifest lists every copy-local reference as `dependencyType="install"` with a per-file digest.
- The release packages the whole publish folder recursively and drops only `.exe` files (`release.yml:212-237`), so no
  workflow step changes for extra DLLs.
- The host is not strong-named, so the new libraries need no strong name; their integrity at install comes from the
  digests in the signed application manifest.

**R16 answered**: by Microsoft's documentation and by the shipped pattern, a copy-local referenced class library is
published and listed with its digest. Four points are still unverified and make spike S1 (about 1 day, estimate):

1. that MSBuild treats a `ProjectReference` output like a `HintPath` reference in this legacy VSTO publish;
2. that the legacy csproj builds against SDK-style `net48` projects with the self-hosted runner's MSBuild;
3. that `nuget restore mbiXaddin.slnx` (`release.yml:132-134`) restores the new SDK-style projects;
4. that an assembly the host's IL never names (`mbi.stationx.ui`, loaded by name) is still published: the C# compiler
   leaves an unused reference out of the assembly's metadata, while the ClickOnce manifest is built from MSBuild's
   resolved references (inference, unverified).

Pass criteria: the three DLLs appear as `dependencyType="install"` with a digest in
`bin\Release\app.publish\Application Files\mbiXaddin_<version>\mbiXaddin.dll.manifest`; `VSTOInstaller` installs,
updates and removes them on a clean user profile; the updater's purge-then-install (`UpdateService.cs:303-312`) leaves
the new version complete; 32-bit and 64-bit Excel load the module by name.

Fallbacks: if points 1-3 fail, ship the three DLLs as `Content` with `PublishState Include`, the way
`SQLite.Interop.dll` ships (`mbiXaddin.csproj:269-279`); probing still finds them by name in the application folder
(W14). If only point 4 fails, one host method names the entry type (a `NoInlining` factory reached only after a press,
3.2) so that the compiler records the reference.

New release guard G12: after MSBuild publishes, a step reads the application manifest and fails the release when an
assembly named in the module catalogue is missing from it.

### 2.4 Shared packages and native code

- A module binds to the package versions the host ships: one default load context and one `mbiXaddin.dll.config` with
  its binding redirects (W2, W11, W14; `facts-host.md` 7.3). A module that needs a new package, or another version of one
  the host has, is a host release and an owner decision. A clash, such as a future DWG library needing `System.Memory`
  4.6.3 while the host ships 4.5.5 (`mbiXaddin/packages.config:14`), is a trigger for the separate add-in exit
  (judge.md 7.1 step 3; section 7.3).
- No native code in modules in phases 1 and 2. If one ever needs it, the per-architecture folders that SQLite uses
  (`x86\`, `x64\`) are the pattern. GDI+ itself is native code under `System.Drawing`, which matters for the faults that
  cannot be caught (5.2).

### 2.5 The size budget

Baselines: the 1.0.1.78 release zip is 6,006,604 bytes (`facts-ui-build.md` 5.2); `mbiXaddin.dll` is 1,335,296 bytes in
a Debug build (judge.md A12). Proposed budget, for the owner to set (decision D7c, section 10):

| Item | Budget (uncompressed DLL bytes in the publish output) |
|---|---|
| StationX's own assemblies (`mbi.stationx.core` + `mbi.stationx.ui`), phase 1 | 1.5 MB (the descriptor's `SizeBudgetBytes`) |
| `mbi.platform` | 0.75 MB |
| The release package after the first module | at most 15 % larger than 6,006,604 bytes; rebaselined by the owner at 1.0.1.89's 6,447,911 bytes, still 15 % (#1182) |
| `mbi.cad` + `ACadSharp`, RebarX's DWG and DXF export (#1181) | 2,000,000 bytes (the owner's choice on #1182) |

The release step of G12 warns at 80 % of a budget and fails above it. All figures are estimates; spike S1 gives the first
real sizes. A user who never presses StationX pays disk space only, because an assembly is loaded only when required
(W15) and nothing at start-up names a module type (3.1).

## 3. Loading

### 3.1 What "nothing loaded at start-up" means, precisely

1. At the end of `FinalizeStartup` (`mbiXaddin/Bootstrap/Bootstrapper.cs:618-706`), unless the user has already pressed
   a module control, no assembly whose simple name starts with `mbi.` is in `AppDomain.CurrentDomain.GetAssemblies()`.
2. No module type is constructed and no module code runs before the first press of that module's control.
3. Modules add no network call, no file read, no boot lane and no stage to start-up (`facts-host.md` 4.4, items 1-9).
   What the host does add is limited to: the designer declarations (one toggle, one tab, one group per module and its
   buttons), the static catalogue, and pure decisions run on each state notification (4.5). Piece 2's switch read runs
   off the UI thread, on the registry rebuild that already happens at Stage 0 (`facts-host.md` 1.1).

### 3.2 Rules that stop the JIT from loading a module early

| # | Rule | Evidence |
|---|---|---|
| L1 | No method that runs at start-up names an `mbi.*` type, not even in a branch that is never taken | measured, `facts-host.md` 7.3 |
| L2 | No `mbi.*` type is registered in `AddinServices.Initialize` (`mbiXaddin/Bootstrap/AddinServices.cs:52-130`) | measured for the `AddSingleton<IFoo, Foo>()` shape, `facts-host.md` 7.3 |
| L3 | No host class that loads at start-up has an instance field typed with an `mbi.*` type | measured, section 0.4 (the assembly loads when the holding class loads) |
| L4 | An event handler may name `mbi.*` types in its body; wiring it in the designer does not load anything | measured, section 0.4 |
| L5 | Every `mbi.*` name in the host lives in two files: `UI/Modules/ModuleBridge.cs` (static class: loader, runtime calls) and `Infrastructure/Modules/ModuleHostAdapter.cs` (implements `IModuleHost`, its services and `IModuleFailureReporter`). The rest of the host calls a host-only facade, `UI/Modules/ModuleSession.cs`, whose members name no `mbi.*` type. `ModuleBridge` has no static field initializer (a type initializer may run before the first call); it creates its state lazily | design rule; keeps the audit to two files |
| L6 | Bridge entry points carry `[MethodImpl(MethodImplOptions.NoInlining)]` | the JIT may inline a small method into its caller and carry the reference with it (`facts-host.md` 7.3; general knowledge, unverified) |
| L7 | Shutdown and the kill switch reach `ModuleBridge` only when `ModuleSession` recorded that a module was activated this session | otherwise closing Excel would load `mbi.platform` just to stop nothing |

Test G1 (section 8) enforces L1-L7 three ways: a runtime audit inside Excel, a child-domain test, and a source guard.

### 3.3 How the module assembly is loaded

| Option | Verdict | Why |
|---|---|---|
| a. Direct reference with lazy first use: one host method does `new StationXModule()` | fallback only (2.3 point 4) | type-safe, but the host then names a module type, and one careless call from a start-up path loads the module; every module adds host logic |
| **b. By name from the descriptor: `Type.GetType(entryTypeName + ", " + assemblyName, throwOnError: true)`, then `Activator.CreateInstance`, then a cast to `IModule`** | **chosen** | the assembly sits in the add-in's folder, so probing finds it by name and loads it into the default context with no custom loader (W14 "Locating the Assembly through Probing"; `facts-host.md` 7.3); measured to load only when the line runs (`facts-host.md` 7.3, "byname"); the host names no module type, so it cannot load one early by accident; test G6 replaces the compiler's check |
| c. `Assembly.LoadFrom` or `LoadFile` with an `AssemblyResolve` handler | reserved for the catalogue exit (7.2) | needed only outside the probing path; brings the type-identity and dependency hazards Microsoft describes (W2 "Load-From Context", "No Context"; W12) |
| d. MEF directory catalogue | rejected | reads every assembly in the folder to find its parts, which loads them; a new dependency |
| e. A second application domain per module | rejected now | unloading becomes possible, but every call becomes a remoting call (W3), hosting WinForms across domains is unproven, and a crash still ends the process; nothing in Xadd-in uses a second domain (`facts-host.md` 7.2) |

The loader is behind an interface, so the catalogue exit swaps the implementation, not the runtime:

```csharp
namespace mbi.platform.modules
{
    public enum ModuleFailureReason
    {
        None, AssemblyMissing, AssemblyInvalid, TypeMissing, NotAModule,
        ConstructorFailed, IdentityMismatch, ContractMismatch, InitializeFailed
    }

    public sealed class ModuleLoadResult
    {
        public IModule Module { get; }                    // null on failure
        public ModuleFailureReason Failure { get; }
        public string ExceptionType { get; }              // for the log and telemetry; never the message text
    }

    public interface IModuleLoader
    {
        /// Resolves and constructs the module's entry type. Never throws.
        ModuleLoadResult Load(string assemblyName, string entryTypeName);
    }

    /// Today's loader: the default load context and the add-in's own folder (W14 probing).
    public sealed class ProbingPathLoader : IModuleLoader { ... }
}
```

### 3.4 The first press, step by step

1. Office raises `Click` on `btnStationX`; the handler belongs to `ModuleCommand` (house pattern: the command attaches
   its own handler, `mbiXaddin/UI/Commands/AssetCommand.cs:96`, `:107`).
2. `ModuleCommand` checks, in order: the shared click throttle (`ClickThrottle`, R7); the required-update block (as
   `AssetCommand.cs:123-124`); the current decision (4.5), because a click can race a state change. A Locked decision
   shows the module's own Locked dialog (4.5, row 8); Pending, Off or Failed do nothing visible (the button is already disabled) and log a Warning,
   as `AssetCommand.cs:130-134` does for its own race.
3. `ModuleCommand` calls `ModuleSession.OpenAsync(descriptor, "open", contextData)` with host-only data (the window
   handle and a workbook key), inside the `SafeExecuteAsync` shape (`mbiXaddin/mbiXRibbon.cs:1109-1129`: a telemetry
   event, then the command, then `LogError` on failure). Telemetry carries the module id only.
4. `ModuleSession` calls `ModuleBridge` (the first touch of `mbi.platform`), which publishes `Loading` for the module
   into `IAddinState`, so the button shows its busy state (4.5).
5. The runtime loads the entry type by name (3.3); `mbi.stationx.ui` and its references load from the add-in folder; it
   checks `IModule`, constructs it, compares `Identity.Id` with the descriptor and calls
   `ModuleContract.IsCompatible(...)`; it builds `ModuleHostAdapter` from host services that `ModuleBridge` resolves once
   with `AddinServices.Get<>()` (allowed in static helpers, Startup guide `:897-900`); it calls `Initialize` inside the
   guard (5.1).
6. The runtime publishes `Ready`, or `Failed` with a reason (3.5).
7. The runtime calls `RunEntryAsync` inside the guard; StationX asks `host.Shell` to show its window for that workbook,
   or to bring the existing one forward.
8. Timings are measured with `Stopwatch` (the project's rule for intervals, `.claude/review-profile.md:65-69` at
   `a7c70a9`) and logged: load, initialise, window shown.

A second press runs steps 1-3 and then step 7 directly.

### 3.5 Failure handling

| What fails | Caught by | State after | What the user sees | Log |
|---|---|---|---|---|
| The assembly file is missing (`FileNotFoundException`) | loader | `Failed` (AssemblyMissing) | the button is disabled with a tip that names the fix (restart Excel; if it persists, reinstall); one dialog, once per session | `LogError` once, which reaches telemetry: module id, version, reason, exception type |
| The file is damaged (`BadImageFormatException`, `FileLoadException`) | loader | `Failed` (AssemblyInvalid) | same | same |
| The type is missing (`TypeLoadException`) | loader | `Failed` (TypeMissing) | same | same |
| The type is not an `IModule`, or has no public parameterless constructor | loader | `Failed` (NotAModule) | same | same |
| The constructor throws | loader | `Failed` (ConstructorFailed) | same | same |
| `Identity.Id` differs from the descriptor | runtime | `Failed` (IdentityMismatch) | same | same |
| The contract versions are incompatible (5.6) | runtime | `Failed` (ContractMismatch) | same | same |
| `Initialize` throws | runtime guard | `Failed` (InitializeFailed) | same | same |
| `RunEntryAsync` throws, before or after an `await` | runtime guard | stays `Ready` (an operation failed, not the module) | one error dialog per distinct reason per session | `LogError` every time |

Why `Failed` lasts for the session: the runtime caches a failed bind. "If a previous request for the assembly failed,
subsequent requests for the assembly are failed immediately without attempting to load the assembly" (W14, "Step 2:
Checking for Previously Referenced Assemblies"). A retry button would fail the same way, so the honest fix is a
restart. A failed module never blocks another module or the rest of Xadd-in: each descriptor has its own runtime.

### 3.6 How module services are created without a start-up registration

This settles `facts-host.md` 9.1 question 3.

| Option | Verdict | Why |
|---|---|---|
| **a. The module composes its own objects in `Initialize(IModuleHost)`** (constructor injection inside the module, no container) | **chosen** | no dependency-injection library in modules; testable with a fake host; nothing module-typed is ever registered in the host |
| b. A second container built on first use, seeded with the host's services | not now | works, but brings `Microsoft.Extensions.DependencyInjection` into every module and gives two containers to reason about; reconsider if a module's object graph outgrows hand-wiring |
| c. A host factory registered at start-up that names no module type | rejected | the same isolation rules as (a), plus a registration that does nothing until a press |
| d. `ActivatorUtilities.CreateInstance<T>(AddinServices.Provider, ...)` in the click path, as the commands are built (`mbiXRibbon.cs:222-234`) | rejected | the module would receive host types (`ILoggerService` and others) and so reference `mbiXaddin`, breaking rule 2.2 |

### 3.7 Guide rules the module system amends

The two rules `facts-host.md` 8.10 found pulling against lazy modules are amended, not broken:

- Startup guide §10 step 2, "Register in `AddinServices.Initialize`" (`mbiXaddin — Startup Lifecycle Guide.md:870-879`),
  and the Conventions checklist line "New service registered in `AddinServices.Initialize`"
  (`mbiXaddin — Conventions & Coding Rules.md:632`) gain one exception: module types are never registered; a module
  composes its services in `Initialize`, because registering one loads its assembly at start-up (measured).
- Startup guide `:897-900` ("`AddinServices.Get<>()` only in the ribbon class and static helpers") names
  `ModuleBridge` as the static helper that resolves host services for modules.
- "Keep the DLL small" (`:110`) is met: module code lives outside `mbiXaddin.dll`.

### 3.8 The start-up budget, and how a test measures it

Proposed budget (decision D7a, section 10):

1. **Binary**: no `mbi.*` assembly loaded at the end of `FinalizeStartup` when no module was pressed. Measured three ways
   (test G1): a runtime audit at the end of `FinalizeStartup` that calls a pure
   `StartupAudit.Unexpected(loadedAssemblyNames, activatedModuleIds)` and writes `LogError` once if the list is not
   empty (so telemetry tells the owner); a `net48` test that runs the host's start-up module path (catalogue, access
   policy, ribbon decisions) in a fresh child application domain and lists that domain's assemblies; and a source guard.
   The audit takes the activated modules as input because the ribbon is usable long before `FinalizeStartup` (boot
   reaches `Ready` after 14-36 s, `facts-host.md` 4.3), so a user may legitimately press StationX first.
2. **Time**: the module work in each state notification on the UI thread (the module commands' render and the toggle
   policy) stays within 2 ms on the owner's machine (estimate). It is measured with `Stopwatch` in Developer builds,
   logged at Debug, and logged at Warning above 50 ms, in the style of the "Slow menu build" warning
   (`RibbonControlService.cs:70-74`, `facts-host.md` 4.3). No timing assertion runs in CI: shared runners are noisy.
3. **Unchanged baselines**: "Core Orchestration" (62-84 ms observed) and the phase-0 tile read (87-334 ms observed,
   `facts-host.md` 4.3) stay within their observed spread, compared in spike S4's logs before and after the first piece.
4. **First open** (proposal, decision D7b): the window visible within 1.5 s cold and 0.3 s warm on the owner's machine
   (estimates, to be replaced by spike S4's numbers). While loading, the button shows its busy state.

## 4. The Module tab

### 4.1 The designer changes

Made in Visual Studio's Ribbon Designer, because the generated method says it must not be edited by hand
(`mbiXaddin/mbiXRibbon.Designer.cs:31-34`). What the designer will produce, by analogy with the Repository lines:

| New item | Properties | Pattern at `b3a4b11` |
|---|---|---|
| `tglShowTabModule` (`RibbonToggleButton`) | added to `group1` right after `tglShowTabRepository`; `Label = "Module"`; `Click` wired to `tglShowTabModule_Click` | created `:48`; added `:194-196`; properties `:226-230` |
| `tabModule` (`RibbonTab`) | `Groups.Add(grpStationX)`; `Label = "Module"`; `Position = BeforeOfficeId("TabInsert")`; `Visible = false`; `Tabs.Add` right after `tabRepository` | `:77`, `:428-435`, `:654-655` |
| `grpStationX` (`RibbonGroup`) | `Items.Add(btnStationX)`; `Label = "StationX"`; `Visible = false` | `group8`, `:437-441` |
| `btnStationX` (`RibbonButton`) | `Label = "StationX"`; `ControlSize = Large`; `ShowImage = true`; **no** `Click` in the designer: the command attaches its own handler | `btnSyncAssets`, `:343-347`, whose command attaches `Click` itself (`AssetCommand.cs:96`) |
| fields | four `internal` fields | `:736-737` |

Two custom tabs with the same `Position` (`BeforeOfficeId("TabInsert")`): their relative order is (unverified) and is
checked in spike S3; where the tab should sit is an intake item (4.7). Icons come from `Icons/icons_map.json` by control
name (`facts-host.md` 2); without an entry a control renders without an icon.

### 4.2 One shared toggle helper

The rule "leave a tab before hiding it" is written twice today, in the country-tab policy
(`mbiXaddin/mbiXRibbon.cs:1024-1026`) and in the Repository handler (`:1303-1304`); a Module handler would be the third
copy (`facts-host.md` 8.10 item 5). By `DRY.md`'s test ("would they normally change for the same reason?") it is one piece
of knowledge. The decision moves to a pure file, so it is tested; the COM writes stay in the ribbon.

```csharp
// mbiXaddin/Core/UI/OptionalTabRule.cs — pure; linked into UI.Tests.
namespace mbiXaddin.Core.UI
{
    public readonly struct OptionalTabSteps
    {
        public OptionalTabSteps(bool leaveFirst, bool newVisible, bool activateAfter) { ... }
        public bool LeaveFirst { get; }      // hand focus to the home tab BEFORE hiding a tab the user may be standing on
        public bool NewVisible { get; }
        public bool ActivateAfter { get; }   // move the user to the tab just shown
    }

    public static class OptionalTabRule
    {
        public static OptionalTabSteps Decide(bool show, bool isVisible, bool activateOnShow)
            => new OptionalTabSteps(
                   leaveFirst: !show && isVisible,
                   newVisible: show,
                   activateAfter: show && activateOnShow);
    }
}
```

```csharp
// mbiXRibbon.cs — the only code that writes an optional tab's Visible.
private void SetTabShown(RibbonTab tab, bool show, bool activateOnShow)
{
    var steps = OptionalTabRule.Decide(show, tab.Visible, activateOnShow);
    if (steps.LeaveFirst) ActivateTabSafely(this.tabRateX);
    if (tab.Visible != steps.NewVisible) tab.Visible = steps.NewVisible;   // change-guarded, as the region policy is
    if (steps.ActivateAfter) ActivateTabSafely(tab);
}

private void ApplyOptionalTabToggle(RibbonToggleButton toggle, RibbonTab tab)
{
    try { SetTabShown(tab, toggle.Checked, activateOnShow: true); }
    catch (COMException ex) when (InteropConstants.IsExcelBusy(ex))
    { _logger?.LogWarning($"'{tab.Name}' toggle deferred — Excel busy.", SourceName); }
    catch (Exception ex)
    { _logger?.LogWarning($"'{tab.Name}' toggle failed: {ex.Message}", SourceName); }
}

private void tglShowTabRepository_Click(object sender, RibbonControlEventArgs e)
    => ApplyOptionalTabToggle(this.tglShowTabRepository, this.tabRepository);

private void tglShowTabModule_Click(object sender, RibbonControlEventArgs e)
    => ApplyOptionalTabToggle(this.tglShowTabModule, this.tabModule);

// ApplyRegionTabPolicy (:1016-1040) keeps its own decision of WHICH tab to show, and writes through the helper:
//     SetTabShown(this.tabEgypt, showEgypt, activateOnShow: false);
//     SetTabShown(this.tabGCC,   showGcc,   activateOnShow: false);
// (a country tab is never activated when it appears, :1011-1014)
```

What stays the same: the Repository toggle still leaves before hiding (`:1303-1304`), follows `Checked` (`:1306`) and
activates the tab it shows (`:1312-1313`); the country tabs still leave before hiding, write only on change
(`:1029-1030`) and never activate; nothing is stored, so neither toggle is remembered across restarts (`facts-host.md` 2).
What is new: the toggle handlers are guarded (today they are not, `facts-host.md` 6.2; rule E8 asks for it).

| Option | Verdict |
|---|---|
| **a. One helper for the two toggles and the country policy** | **chosen**: one copy of the rule, three call sites |
| b. A helper for the two toggles only | leaves the country policy as a second copy of the same rule |
| c. Copy the Repository handler | ruled out by the owner ("not a copied handler") |

### 4.3 Office does not display a tab with no visible group

Microsoft: "To display a RibbonTab, there must be at least one visible group" (W16, Remarks). So while every module
group is hidden (a Dark module in a public build, or a user who has no module), a visible Module toggle would show
nothing when pressed. The toggle's own visibility therefore has to follow the module groups. This is decision D2
(section 10); the recommendation is that the toggle is visible only while at least one module group is visible, and
that, if the last visible group disappears while the tab is shown (a switch row arriving on reconnect), the ribbon
unchecks the toggle and calls `SetTabShown(tabModule, false, false)` (`CollapseModuleTabIfEmpty`).

The same page says a custom tab's `Visible` "can be set at design time, or at run time before the Ribbon is loaded"
(W16), while the ribbon object model overview lists "Hide or show a control. Use the Visible property" among run-time
tasks and does not list `Visible` among the properties that become read-only (W4, "Common tasks", "Properties that
become read-only"). The shipped Repository toggle and the country policy set `RibbonTab.Visible` after load. Spike S3
(2-3 hours) confirms it for the new tab, together with the empty-tab behaviour and `ActivateTab` on it.

### 4.4 Enablement per user and per plan, through the data-driven rows

What the rows can and cannot do (facts):

- There is no tier column and no user column (`mbiXaddin/Core/Entities/RibbonControlEntity.cs:50-56`;
  `facts-host.md` 1.1).
- The ribbon loader reads only `IS_ACTIVE = 1` rows (`mbiXaddin/UI/Commands/RibbonControlService.cs:486-489`) and binds
  them only to menus with the same name and to the two registered buttons (`mbiXRibbon.cs:262-263`). A row cannot show,
  hide or disable a group or a tab (`facts-host.md` 5.1).
- Validation only raises alerts: `ACTION_CLASS` must be non-empty but is not checked against a list
  (`RibbonControlEntity.cs:470-476`), `ACTION_TAG` is required for a non-menu row (`:478-485`), and `CONTROL_KEY` is
  not checked against the designer (`:436-448`); the sync validates, then persists the fetched rows
  (`mbiXaddin/Infrastructure/Services/Sync/Metadata/MetadataOrchestrator.cs:346`, `:352-355`).
- `SYS_RIBBON_CONTROLS` is an optional sheet: when its fetch fails, the cached rows are kept
  (`MetadataOrchestrator.cs:315-330`).
- Rows reach users at the next metadata sync, at every online start and every reconnect (`facts-host.md` 5.1); offline
  users keep the cached rows, which the Stage 0 prime loads from SQLite (`facts-host.md` 1.1).

The design: **one switch row per module**, read by the host itself, never by the ribbon loader.

| Column | Value | Why |
|---|---|---|
| `ITEM_KEY` | `MODULE_STATIONX` (prefix `MODULE_` plus the id in capitals; one row per region set) | a key no menu row uses |
| `CONTROL_KEY` | `grpStationX` | names the module's group; inert for the loader, because no menu and no registered button has that name |
| `REGION` | `GLOBAL`, or ISO codes such as `EG,SA` | matched with the row's own rule (`RibbonControlEntity.cs:402-412`) against the user's **licence** region (`ISecurityContext.GetCurrentRegion()`, `SecurityContext.cs:47`), not against the data-region drop-down, which is a reader's filter |
| `ACTION_CLASS` | `Module` | non-empty, so validation passes; the loader never binds this row, so the router never sees it |
| `ACTION_TAG` | `stationx` | required for a non-menu row; the module id |
| `IS_ACTIVE` | `0` = off; `1` = on (on counts only if decision D3 chooses remote release) | |
| `SCREEN_TIP` | optional: the reason shown on the disabled button while off, clamped by `RibbonText.Clamp` (`RibbonButtonView.cs:66-85`) | lets the owner explain a pause without a release |

Its meaning, decided by a pure `ModuleSwitchRule.Resolve(rows, licenceRegion)` in `Core/Modules`:

- no row applies: `None`, and the descriptor's stage applies;
- any applying row has `IS_ACTIVE = 0`: `Off`; off always wins over on (remove-only);
- an applying row has `IS_ACTIVE = 1` and none is off: `On` (treated as `None` unless D3 is remote release);
- before the session's first registry rebuild: `Unknown`, treated as `None`.

`Off` can only take away: it is combined by AND with the plan gate (section 6), so no row, however written, grants a
capability that the plan does not grant (test G2).

Installed builds are safe: an `IS_ACTIVE = 0` row is dropped by their loader (`RibbonControlService.cs:488-489`), and an
`IS_ACTIVE = 1` row named `grpStationX` binds to nothing in them; both pass their validation. Publishing a switch row
therefore never disturbs a user on an older version (read at `b3a4b11`).

The reader (piece 2): `ModuleSwitchReader` in the host's Infrastructure subscribes to
`IMetadataRegistry.OnRegistryRebuilt`, which fires on a background thread after the offline prime and after every
online sync (`mbiXRibbon.cs:582-586`; `facts-host.md` 1.1). On that thread it runs a query of its own, because the loader
drops off rows (`facts-host.md` 1.4 consequence 4):

```sql
SELECT ITEM_KEY, CONTROL_KEY, REGION, IS_ACTIVE, SCREEN_TIP
FROM [_SYS_RIBBON_CONTROLS] WHERE ITEM_KEY LIKE 'MODULE\_%' ESCAPE '\';
```

It resolves each module and publishes the result into `IAddinState` (4.6), whose notification is delivered on the UI
thread, where the module commands render. A missing table reads as `None`.

What "per user" can mean, and what the design does with each meaning (decision D1):

- **Per plan**: the capability's minimum tier (a code default in the descriptor, 1.2) checked against the user's tier
  (section 6). If the owner later wants to price without a release, a `MIN_TIER` column on the module row needs the
  table's DDL (`mbiXaddin/Infrastructure/Database/SqlBuilderService.cs:435`), the entity, the hand-written parser
  (`RibbonControlService.cs:505-532`) and the reader in one host release first ("ship the reader first, fill the cell
  second", Menu Shape guide `:225-229`).
- **Per region**: the row's `REGION`.
- **Per individual account** (a pilot, a module sold on its own): not through rows. The sheet is published to every
  client, so a list of users would put personal data on every machine. Through a new field in the signed licence answer
  instead, which changes server and client together (`LicenseService.cs:353-356`; `facts-host.md` 3.2), behind a host
  seam `IModuleGrantSource` that answers "no specific grants" until then.
- **Per Windows user, by the user's own choice**: not built. The Module tab is already hidden by default and not
  remembered (the owner's decision), so a user who needs no module sees nothing.

### 4.5 How a module's controls get their state: one owner per control

The house pattern: a command owns its button. It is built in `InitializeCommands` and subscribes to
`IAddinState.Changed` there, before the ribbon subscribes, and renders the snapshot through a pure view
(`AssetCommand.cs:98-104`, `:324-367`; `RibbonButtonView.cs:22-53`). While the required-update latch is engaged, the
ribbon's sweep disables every enabled item, owned or not (`mbiXRibbon.cs:788-798`); on release it skips the owned ones
(`:818-824`), whose render earlier in the same notification stands. The module command follows the pattern exactly.

`ModuleCommand` (host, `mbiXaddin/UI/Commands/ModuleCommand.cs`) has one instance per descriptor, built with
`ActivatorUtilities.CreateInstance<ModuleCommand>(AddinServices.Provider, descriptor, group, button)` (the pattern at
`mbiXRibbon.cs:222-234`). It owns the group's `Visible`; the button's `Enabled`, `Label`, `ScreenTip` and `SuperTip`,
through the same `RibbonButtonApplier` the other commands use (`AssetCommand.cs:94`); and the click (3.4). It names no
`mbi.*` type, so it is safe to build at ribbon load.

The decision is pure:

```csharp
// mbiXaddin/Core/UI/ModuleButtonView.cs — pure; linked into UI.Tests.
namespace mbiXaddin.Core.UI
{
    public enum ModuleButtonState { Hidden, Blocked, SwitchedOff, Failed, Opening, CheckingPlan, Locked, Ready }

    public readonly struct ModuleRibbonView
    {
        public bool GroupVisible { get; }
        public ModuleButtonState State { get; }
        public RibbonButtonView Button { get; }        // label, screen tip, enabled: the existing struct
    }

    public static class ModuleButtonView
    {
        public static ModuleRibbonView From(
            ModuleDescriptor module,
            bool developerBuild,                       // LogMode.Current == RuntimeMode.Developer (LogSinks.cs:50)
            bool blocked,                              // snapshot.IsBlockedByRequiredUpdate (AddinState.cs:322)
            ModuleStatus status,                       // runtime state and switch state (4.6)
            ModuleAccessDecision entryAccess);         // the host policy's answer for the entry capability (section 6)
    }
}
```

Precedence, first match wins:

| # | Condition | Group | Button |
|---|---|---|---|
| 1 | Dark stage, not a Developer build, and the switch is not `On` with remote release (D3) | hidden | |
| 2 | switch `Off`, and D4 chose "hide" | hidden | |
| 3 | blocked by a required update | visible | disabled, the same words as the other buttons ("update the add-in first", `RibbonButtonView.cs:236`) |
| 4 | switch `Off` (D4 = "show disabled") | visible | disabled; the row's reason, or a default |
| 5 | runtime `Failed` | visible | disabled; "restart Excel" |
| 6 | runtime `Loading` | visible | disabled; busy |
| 7 | access `Pending` (a paid capability while the licence lane is not ready) | visible | disabled; "checking your plan" |
| 8 | access `Locked` | visible | enabled; a click shows a short dialog of its own: the module's name as the title and `ModuleButtonCopy.Locked` as the text (`mbiXaddin/UI/Commands/ModuleCommand.cs:143-145`); a ribbon button has no plan teaser to call, since the house's teaser is a menu item's lock icon (`RibbonContentBuilder.cs:372-386`); owner's choice, #127, 2026-12-17 |
| 9 | otherwise | visible | enabled |

Owners, one per property:

| Control | Property | Owner | Notes |
|---|---|---|---|
| `tglShowTabModule` | `Visible` | `ApplyModuleTabPolicy` (new, in the ribbon, called from `ApplyStateToControls`), from `ModuleButtonView` over every descriptor (D2) | its `Enabled` stays unowned, swept by the required-update lock like the Repository toggle (`facts-host.md` 2) |
| `tglShowTabModule` | `Checked` | the user; reset to false only by `CollapseModuleTabIfEmpty` | |
| `tabModule` | `Visible` | `SetTabShown` only | called by the toggle and by `CollapseModuleTabIfEmpty`; the toggle never writes it directly |
| `grpStationX` | `Visible` | `ModuleCommand` (stationx) | skipped by the boot presentation (below) |
| `btnStationX` | `Enabled`, `Label`, `ScreenTip`, `SuperTip`, `Click` | `ModuleCommand` (stationx) | owned, so listed by `HasOwner` (below) |
| `btnStationX` | `Image` | `IconService`, by control name or by label as a state-icon key (labels double as icon keys, `RibbonButtonView.cs:134-140`) | the intake decides (4.7) |

Two small changes keep the table true:

1. `HasOwner` (`mbiXRibbon.cs:738-745`) gains `|| ModuleCatalog.OwnsControl(item.Name)`. A module's controls are owned
   as soon as its descriptor lists them; nobody has to remember to extend the list, whose own comment explains why a
   mistake either way is silent (`:729-737`).
2. The first-run boot presentation hides every visible group of every tab and later sets all of them back to
   `Visible = true` (`mbiXRibbon.cs:341-353`, `:457-458`), so a module group that policy hides during that window would
   come back (`facts-host.md` 1.4 consequence 3). The loop skips the Module tab through a pure decision,
   `ShouldReduceTab(string tabName)`, tested like the rest of that class. At `b3a4b11` it belongs in
   `BootPresentation`; open pull request #33 (split as #79 and #80) deletes that class and brings a setup presentation
   whose loop has the same shape (0.3), so the decision lands beside that loop's own pure view instead. Nothing is lost
   either way: the Module tab is hidden at start.

### 4.6 Module status in the state model

All state goes through `IAddinState` (rule T1, state guide `:185-276`), and `AssetCommand`'s header explains why a
button must render central state rather than a private event (`AssetCommand.cs:7-15`). So the runtime state and the
switch state are one new snapshot property, added by the state guide's six steps (rule T3, `:764-845`):

```csharp
// mbiXaddin/Core/Modules/ModuleStatus.cs — immutable, host-only types.
namespace mbiXaddin.Core.Modules
{
    public enum ModuleRuntimeStatus { NotLoaded, Loading, Ready, Failed, Stopped }
    public enum ModuleSwitchState { Unknown, None, On, Off }

    public sealed class ModuleStatus
    {
        public ModuleRuntimeStatus Runtime { get; }
        public string FailureReason { get; }       // a stable code such as "assembly-missing"
        public ModuleSwitchState Switch { get; }
        public string SwitchReason { get; }
        public bool CrashSuspected { get; }        // piece 2, the sentinel (5.4)
    }
}
// AddinSnapshot: IReadOnlyDictionary<string, ModuleStatus> Modules { get; }   keyed by module id
// IAddinState:   void SetModuleStatus(string moduleId, ModuleStatus status);
```

Writers: `ModuleBridge` (the runtime state, through `ModuleSession`) and, from piece 2, `ModuleSwitchReader` (the switch)
and the sentinel. Readers: `ModuleCommand`, `ApplyModuleTabPolicy` and the `IModuleAccess` adapter.

### 4.7 What goes to the design-the-experience intake

Not decided here, because Xadd-in has no design profile yet and interface work stops at stage 1:

- where the Module tab sits among the custom tabs;
- the label, screen tip and super tip of the toggle, the tab, the group and the button in each state of 4.5;
- the icons of the toggle and the button;
- the words of the Locked dialog (`ModuleButtonCopy.Locked`, a draft until the copy study) once tiers exist;
- the words of the failure dialog, of the default switched-off reason, of the crash notice (5.4) and of the schema
  notices (5.7);
- whether a module group later holds more than one control (for example "Write results" beside "Open").

Open pull request #99 adds Xadd-in's design profile (0.3). Once it merges, these items can go through the skill's later
stages; until then they stay at intake. The intake's other duty, listing the open work that collides, is done in 0.3:
the setup-group stack (#33, #79, #80) changes the same ribbon files.

## 5. Safety

### 5.1 The guarded host: three rings

| Ring | Where | What it catches | How it reports |
|---|---|---|---|
| 1. Host into module | `ModuleRuntime` in `mbi.platform`: every call into module code (the constructor through the loader, `Initialize`, `RunEntryAsync`, `Shutdown`) | any exception thrown at once or by the awaited task | `LogError` once per distinct failure (module id, version, operation, exception type), which reaches telemetry; one dialog per reason per session through `IModuleDialogs`; the state becomes `Failed` for load and initialise, stays `Ready` for an operation |
| 2. Shell into module | the shell in `mbi.platform.shell`: action `ExecuteAsync`, view factories (`CreateView`), pane-tab views, status-item reads, check runs, `ContentChanged` handlers | the same; async work is awaited and observed | the failed part shows an error state in the window (a section shows an error panel instead of its view; an action reports its failure); `LogError` |
| 3. WinForms events inside module controls | a module code rule (handlers run through `ModuleGuard`), plus one host-owned `Application.ThreadException` handler if spike S5 shows that WinForms routes such exceptions there inside Excel (5.3) | a throw from an event handler inside a module's own control, such as a grid's cell-changed handler | `LogError` attributed to the module; the module's runtime is told it faulted; no modal WinForms dialog |

```csharp
namespace mbi.platform.modules
{
    public enum ModuleRuntimeState { NotLoaded, Loading, Ready, Failed, Stopped }

    public interface IModuleFailureReporter          // implemented by the host: log, telemetry, the one-time dialog
    {
        void Report(string moduleId, string operation, ModuleFailureReason reason, Exception exception);
    }

    /// Owns one module's lifecycle and every call into it. Never lets an exception out.
    public sealed class ModuleRuntime
    {
        public ModuleRuntime(string moduleId, string assemblyName, string entryTypeName,
                             IModuleLoader loader, IModuleFailureReporter reporter) { ... }

        public ModuleRuntimeState State { get; }
        public ModuleFailureReason Failure { get; }
        public event EventHandler StateChanged;

        /// NotLoaded -> Loading -> Ready or Failed. Ready answers true at once; Failed and Stopped answer false.
        public bool EnsureReady(Func<IModuleHost> hostFactory);

        /// Runs one entry command inside the guard. False when it failed; the failure is already reported.
        public Task<bool> RunEntryAsync(EntryContext context);

        /// The switch or Excel's shutdown: no new calls; the shell closes the module's windows; Shutdown runs inside
        /// the guard within the bound. The assembly stays loaded until Excel closes (W3).
        public void Stop(string reasonCode, TimeSpan bound);
    }

    /// For module UI code. Every event handler in a module runs its body through one of these.
    public static class ModuleGuard
    {
        public static void Run(IModuleLog log, string operation, Action body) { ... }
        public static void Fire(IModuleLog log, string operation, Func<Task> body) { ... }   // the module's only "async void"
    }
}
```

Shutdown order: the ribbon shuts down first, then the services (`mbiXaddin/ThisAddIn.cs:286-310`;
`mbiXRibbon.cs:1172-1229`). `ModuleSession.ShutdownIfActivated()` runs inside the ribbon's shutdown, before any service
is disposed, and gives each active module's `Shutdown` at most 1 s (estimate; the Startup guide says Excel waits about
5 s, a figure marked unverified in `facts-host.md` 8.2 S6).

### 5.2 What cannot be caught

| Fault | Why it escapes every guard | Source | Mitigation |
|---|---|---|---|
| Stack overflow | "You can't catch a `StackOverflowException` object with a `try`/`catch` block, and the corresponding process is terminated by default" | W19, Remarks | bounded recursion and iteration counts in the core (a review rule for geometry code) |
| An access violation in native code (GDI+ under `System.Drawing`) | access violations "aren't handled by the `catch` statement in a structured exception handler if the exception occurs outside of the memory reserved by the runtime" | W18, "AccessViolationException and try/catch blocks" | no unsafe code and no P/Invoke in modules; GDI+ objects disposed; bitmap sizes capped for 32-bit Excel (the drawing design) |
| An exception escaping on a thread WinForms did not create (`async void` on the pool, `new Thread`, `ThreadPool.QueueUserWorkItem`, `System.Threading.Timer`) | the domain's unhandled-exception event only reports; it "cannot prevent an application from terminating" | W17, example comment; W8; `facts-host.md` 6.1 | modules leave the UI thread only through `IBackgroundRunner`, which catches and observes; guard G13 forbids the other shapes in module projects |
| A hang or deadlock on the UI thread | no exception is raised; Excel stops responding | | long work goes through `IBackgroundRunner`; COM calls only through the gateway, which answers `Busy` rather than waiting |
| Out of memory in 32-bit Excel | catchable in principle, but state afterwards is unreliable | `facts-ui-build.md` 7 (at most 4 GB of address space, shared with Excel) | streaming and capped buffers (the drawing design) |
| `Environment.FailFast` | ends the process | general knowledge | forbidden in module projects (G13) |

The consequence is **shared fate**: a crash in module code ends Excel and can make Office hard-disable the whole of
Xadd-in (W5; judge.md 8 risk 1). The rings make crashes rarer; only the separate add-in exit (7.3) confines Office's
decision to the module, because each VSTO add-in gets its own application domain (W1).

### 5.3 The WinForms handler net (ring 3) waits for spike S5

Facts: Xadd-in attaches no `Application.ThreadException` handler (`facts-host.md` 6.1). The event handles otherwise
unhandled exceptions on Windows Forms threads, and it is static (W9). "You cannot set the exception mode after the
application has created its first window" (W17, Exceptions), and the add-in creates a control handle early to capture
the UI context (`facts-ui-build.md` 2.5), so the mode stays at its default. Which a user gets today when a handler in a
modeless form throws inside Excel, the WinForms error dialog or a crash, is (unverified) (`facts-host.md` 6.1).

Design: one host-owned handler, attached in `ThisAddIn_Startup` beside the two existing nets (`ThisAddIn.cs:250-251`)
and detached beside them at shutdown (`:303-304`). It logs at Error, attributes the exception to a module when the
throwing frame's assembly is one in the catalogue, tells that module's runtime it faulted (the shell shows the error in
the window) and shows no modal dialog. Because it would also catch exceptions from today's task panes and the log
viewer, it is a host-wide change and ships only after spike S5 shows (a) that the event fires for a handler in a modeless
form running on Excel's message loop and (b) what users see without it. If it does not fire, ring 3 rests on
`ModuleGuard` alone, which guard G13 makes mandatory in module code.

### 5.4 The crash sentinel

- A marker file `Paths.LocalRoot\Modules\<id>\session.marker` holds the Excel process id, the process start time and
  the module version. `ModuleRuntime` writes it when the module becomes `Ready` and deletes it in `Stop` (clean
  shutdown or the switch).
- It is checked off the UI thread during the Stage 0 prime, beside the switch read. A marker whose process is gone sets
  `ModuleStatus.CrashSuspected`; a marker whose process is alive with the same start time is a second Excel instance,
  not a crash.
- Effect (decision D5): the next press opens the module after a one-time notice that offers to keep it off for this
  session, and a telemetry event `Module_CrashSuspected` (module id, version) is sent. The owner then sees crash rates
  per module, which is one of the exit triggers (judge.md 7.1 step 3).
- Why: it is the cheapest answer to a shared-fate crash loop (judge.md 7.3 graft 4; `GEOMETRY-APP-VISION.md` 2.3
  seam 8). Nothing reopens by itself anyway, since the window is not remembered.

### 5.5 The kill switch

- Lever: the module's switch row (4.4) with `IS_ACTIVE = 0`. No release; the owner edits a row in the authoring sheet.
- Reach: the next metadata sync, at every online start and every reconnect (`facts-host.md` 5.1). Offline machines keep
  the last known value from the SQLite cache (4.4), so a module switched off stays off offline until a sync brings the
  row back on or removes it.
- Effect: `ModuleCommand` renders the switched-off state (D4). If the module is active, the switch reader, after
  publishing `Off`, posts `ModuleSession.StopIfActivated(id)` to the UI thread; it is not called from inside a state
  handler, because a handler must not change state (rule T1). That calls `ModuleRuntime.Stop("switched-off", ...)`: the
  shell closes the module's windows by module id, without calling module code; the module's `Shutdown` runs inside the
  guard; the state becomes `Stopped`; no new call reaches the module in this session. The assembly stays loaded until
  Excel closes (W3).
- Closing loses no user data: the window keeps no private copy and writes each edit to its table at once (ruling 2).
- It can never grant: `Off` is combined by AND with the plan gate, and a missing or "on" row never lifts a lock (G2).
- `isRequired` in `version.json` stays the all-or-nothing lever for the whole add-in (`facts-host.md` 5.1).

Options considered (`facts-host.md` 9.3 question 10):

| Option | Verdict | Why |
|---|---|---|
| **a. A switch row in `SYS_RIBBON_CONTROLS`, read by the host** | **chosen** | existing authoring sheet and sync; cached offline; harmless to installed builds (4.4); no rebuild |
| b. `version.json` `isRequired` | rejected for a module | it locks the whole ribbon (`facts-host.md` 5.1) |
| c. A new authoring sheet for modules | rejected now | a new tab id in the embedded `endpoints.json` means a rebuild, then rule R3 (`facts-host.md` 8.10 item 4) |
| d. A field in the signed licence answer | later, for per-account grants (4.4) | server and client change together; not needed to switch a module off for everyone |
| e. A file in `assets_map.json` | rejected | no hash and no signature; the channel is for data (`facts-host.md` 5.2) |

### 5.6 Versioning between host and module

- The runtime checks no version for these assemblies: "There is no version checking for assemblies without strong
  names" (W14, "Initiating the Bind", note under step 4), and none of them is strong-named (`facts-ui-build.md` 5.6).
  Whatever `mbi.stationx.ui.dll` sits in the folder is bound, so the contract check is ours alone.
- The rule: load only when `ModuleContract.IsCompatible(module.ContractMajor, module.ContractMinor)` (1.3) and the
  descriptor's `ContractMajor` equals `ModuleContract.Major`.
- Built-in modules (now): every assembly is built and shipped together with one version (`addinVersion`, 2.1), so the
  check passes by construction. It still catches a stale DLL in a development folder: the development registration
  loads straight from `bin\Debug` (`|vstolocal`, `facts-host.md` 7.1).
- Evolution: a minor version is additive only (new optional services through `TryGetService<T>`, new members only on new
  interfaces; C# 7.3 on .NET Framework has no default interface members). A major version is a breaking change; for
  built-in modules every module is rebuilt in the same release, so it matters only for the exits (7).
- `IModuleHost` grows during the first pieces (settings, workbooks, shell, theme and background work arrive with their
  pieces). That is safe while every module ships with the host; the contract freezes at 1.x only when the first module
  ships outside the release train.
- The module's own version (`Identity.Version`) is logged, sent with telemetry and written into the result sheets'
  stamp (ruling 3), so a report says which StationX produced it.

### 5.7 The schema version of a module's workbook tables

Ruling 1 keeps the inputs in StationX tables inside the workbook; ruling 3 writes results with a stamp and an input
fingerprint; ruling 5 means there is no legacy import, so schema 1 is StationX's first layout.

- Where: one integer schema version in a visible cell the module owns (for example a field of the project table),
  read before any other table. Not a hidden store: every hidden store has a way to vanish (Document Inspector, CSV,
  `.xls`, sheet copies; `facts-excel.md` section 4), and a visible value "reads without the tool" (ruling 1).
- The decision is pure, `SchemaGate.Decide(found, current)` in `mbi.platform`, so every module behaves the same; each
  module supplies its own current version and migrations.

| Found in the workbook | Mode | What happens |
|---|---|---|
| equal to the current version | read and write | normal work |
| older | read, through the migrations in memory; writing waits for the user's upgrade (D6) | the window offers the upgrade; nothing is rewritten silently |
| newer | read-only | the window says a newer StationX wrote this project and that updating Xadd-in allows editing; never write (data loss) |
| missing, but StationX tables exist | read-only, plus a finding whose fix sets the marker | the marker was deleted, or the tables were copied without it |
| missing, and no StationX tables | a new project | the first write creates the tables and the marker |
| not a number | read-only, plus a finding | |

- Migrations are pure functions in `mbi.stationx.core`, one per step (n to n+1), each tested against a fixture table of
  version n; columns a user added are carried through untouched.
- The input fingerprint includes the schema version, so a stamp written under schema 1 never matches inputs read as
  schema 2.
- The upgrade is explicit (D6), with a confirmation that names what changes, because after it a colleague on an older
  Xadd-in can only read the project.

### 5.8 Logs and telemetry for modules

- Source names: `Module.<id>` for module messages, `ModuleHost` for the runtime, `ModuleCmd` for the command (rule E3).
- Usage events, through the existing telemetry service, with no personal data: `Module_Open` (id), `Module_Ready` (id,
  version, load ms, initialise ms), `Module_Failed` (id, version, reason, exception type), `Module_SwitchedOff` (id),
  `Module_CrashSuspected` (id, version).
- Every `LogError` leaves the machine (`facts-host.md` 6.3), so module messages carry no path, workbook name, user name
  or cell value; paths go through `Paths.SanitizePath()` (rule E4).
- The public build writes only Error and above to the local file (`facts-host.md` 6.3); Debug, Info and Warning lines
  still ride along in the 25-entry breadcrumb ring attached to error reports (`.claude/review-profile.md:59-64` at
  `a7c70a9`).

## 6. Access

### 6.1 Where the capability gate sits

One pure host function, `ModuleAccessPolicy.Decide` in `mbiXaddin/Core/Modules/ModuleAccessPolicy.cs`, called from
exactly three places:

1. `ModuleCommand`, for the entry capability (the ribbon state, 4.5);
2. `ModuleSession`, again at the press and before activation, because a press can race a change of plan;
3. the `IModuleAccess` adapter, for every capability inside the window (pane tabs and actions carry a capability id,
   1.4); it raises `Changed` when an answer changes.

The module never reads a tier, a licence status or a switch. This will be Xadd-in's first feature gate: today only the
data path and the "Update Table" menu look at the tier (`facts-host.md` 1.4, 3.6).

### 6.2 The rule

```csharp
// mbiXaddin/Core/Modules/ModuleAccessPolicy.cs — pure; linked into Core.Tests.
namespace mbiXaddin.Core.Modules
{
    public enum ModuleAccess { Pending, Enabled, Locked, Off }      // one-to-one with mbi.platform's AccessState (test G8)

    public struct ModuleAccessDecision
    {
        public ModuleAccessDecision(ModuleAccess access, string reasonCode) { Access = access; ReasonCode = reasonCode; }
        public ModuleAccess Access { get; }
        public string ReasonCode { get; }
    }

    public struct AccessFacts
    {
        public LicenseTier Tier { get; set; }              // ISecurityContext.GetCurrentTier()
        public bool IsActive { get; set; }                 // ISecurityContext.IsUserActive
        public bool LicenseLaneReady { get; set; }         // AddinSnapshot.IsLicenseReady (AddinState.cs:246)
        public ModuleSwitchState Switch { get; set; }      // 4.4
    }

    public static class TierRule
    {
        /// The one weight comparison: a tier meets a requirement when its weight is at least the requirement's.
        public static bool Meets(LicenseTier tier, LicenseTier required) => (int)tier >= (int)required;
    }

    public static class ModuleAccessPolicy
    {
        public static ModuleAccessDecision Decide(LicenseTier minTier, AccessFacts facts)
        {
            if (facts.Switch == ModuleSwitchState.Off)
                return new ModuleAccessDecision(ModuleAccess.Off, "switched-off");
            if (minTier == LicenseTier.Free)                    // Free never locks, offline and unverified included
                return new ModuleAccessDecision(ModuleAccess.Enabled, null);
            if (!facts.LicenseLaneReady)
                return new ModuleAccessDecision(ModuleAccess.Pending, "checking-plan");
            return facts.IsActive && TierRule.Meets(facts.Tier, minTier)
                ? new ModuleAccessDecision(ModuleAccess.Enabled, null)
                : new ModuleAccessDecision(ModuleAccess.Locked, "plan");
        }
    }
}
```

The tier and the active flag come from the security kernel, the single owner of the add-in's authorization decision
(`SecurityContext.cs:60-66`). The kernel raises no event of its own (its interface, `:43-58`), so the facts are read
again on every `IAddinState` notification, as `facts-host.md` 3.6 says they must be.

What it mirrors, and why:

- **The table gate's Free branch**: a Free table needs only its own `IS_ACTIVE`; any other table needs
  `ent.Allows(tier)` as well (`mbiXaddin/Infrastructure/Services/Ingestion/DataIngestionService.cs:152-155`). A Free
  capability likewise needs only its switch.
- **The pinned entitlement**: `Allows(required) => IsActive && (int)Tier >= (int)required`
  (`mbiXaddin/Infrastructure/Services/Ingestion/IngestionResult.cs:89`). A paid capability needs the same two facts.
- **Offline grace**: within the 7-day grace the kernel holds the cached tier as active (`facts-host.md` 3.5), so a
  paid capability keeps working offline for up to 7 days after the last verification. `CachedGrace` is trusted for
  read access only, never for the deletion gate (`mbiXaddin/Core/Security/SecurityContext.cs:33-41`); module
  capabilities never delete user data, so read trust fits.
- **Pending instead of a flash**: the kernel starts Free, inactive and unverified (`SecurityContext.cs:104-105`), moves to
  the cached tier at Stage 0a and to the live tier when the licence lane lands, within about 30 s (`facts-host.md` 3.5).
  A paid control shows "checking your plan" until the licence lane's first pass instead of flashing Locked and then
  Enabled; each button gates on its own lane, never on the global boot flag (`AddinState.cs:301-316`). The lane is
  marked ready on every path, with a backstop in `FinalizeStartup` (`facts-host.md` 4.1 step 7), so Pending always ends.

Why not reuse an existing gate: `CanOpenTable` has no production caller and requires the user to be active even for
Free (`facts-host.md` 3.3); the earlier study showed such a rule would lock a free calculator at start, after a signed
"expired" answer, after the grace and on an offline first run (`GEOMETRY-APP-VISION.md` 2.3 seam 3). `RunEntitlement`
is internal to ingestion and pinned per run. The knowledge they share is the weight comparison; `TierRule.Meets` holds
it once for modules. Making `RunEntitlement.Allows` call it too is a follow-up outside the module pieces (rule P16:
a convention fix outside the audited files gets its own task).

### 6.3 The truth table behind tests G2 and G3

| Switch | Minimum tier | Licence lane ready | Active | Tier | Decision |
|---|---|---|---|---|---|
| Off | any | any | any | any | Off |
| None, On or Unknown | Free | any | any | any | Enabled |
| None, On or Unknown | Standard | no | any | any | Pending |
| None, On or Unknown | Standard | yes | no | any | Locked |
| None, On or Unknown | Standard | yes | yes | Free | Locked |
| None, On or Unknown | Standard | yes | yes | Standard, Premium or Admin | Enabled |
| None, On or Unknown | Premium | yes | yes | Standard | Locked |
| None, On or Unknown | Premium | yes | yes | Premium or Admin | Enabled |

Properties tested over every combination: `Off` always wins; changing the switch between `None`, `On` and `Unknown`
never changes a decision (the switch never grants); a Free capability is Enabled in every licence state; a paid Enabled
implies `IsActive` and `TierRule.Meets`.

### 6.4 When the plan changes during a session

- The tier moves during the first seconds, and a downgrade or expiry can arrive later on a reconnect.
- On the ribbon, `ModuleCommand` re-renders on every notification.
- In the window, the `IModuleAccess` adapter raises `Changed`; the shell asks again for each pane tab's and action's
  decision; a capability that becomes Locked shows its lock in place; the window stays open and the Free parts keep
  working; nothing is deleted, because the data is in the workbook. StationX's entry capability is Free, so the window
  itself never locks.
- Only the switch (`Off`) closes a module's windows (5.5).

### 6.5 What stays deferred, and the seam that waits for it

- The owner deferred licensing tiers to before release (`STATIONX-DECISIONS.md`, "Deferred to their phase"). Until then
  every StationX capability's default minimum tier in the catalogue is Free: the gate exists and is tested, and locks
  nothing.
- When tiers are decided, three places can carry them, from simplest: the catalogue's defaults (a release); a
  `MIN_TIER` column on the module row (4.4, reader first); a feature list in the signed licence answer (4.4).
- Like every gate in Xadd-in, it runs on the client, so a patched assembly bypasses it (`facts-host.md` 3.7). The
  earlier study accepted that for licensing and upsell, because a separate add-in's gate would be checked on the client
  too (judge.md 7.1).

## 7. Exits kept open

### 7.1 The seams that make an exit a move, not a rewrite

| # | Seam | Rule | Enforced by | Serves |
|---|---|---|---|---|
| X1 | The core is pure | no interface, Office or platform reference | G7 | both exits |
| X2 | Modules see only `mbi.platform` | no `mbiXaddin` or Office reference in modules or the platform | G7 | both |
| X3 | One descriptor shape | strings, integers and enums only, so a signed JSON manifest can carry the same fields | review rule; G6 | the catalogue |
| X4 | Loading behind `IModuleLoader` | `ProbingPathLoader` now, a verified-folder loader later | design | the catalogue |
| X5 | One access policy, keyed by capability id | a pure file another add-in can compile in | G2, G3 | both |
| X6 | Host services behind `IModuleHost` | no host type crosses the contract, so another host implements it | G7 | the separate add-in |
| X7 | A contract version with additive growth | `ModuleContract` | G10 | both |
| X8 | One key everywhere | the module id keys the switch row, the sentinel, the settings folder and telemetry | design | both |
| X9 | The workbook is the document, with a schema marker | projects move between delivery models unchanged | 5.7, G11 | both |
| X10 | Naming rules for a second product | no name, display name or feed URL containing `mbiXaddin` or `mbiX add-in`, and no install under `Paths.LocalRoot`, because the updater's purge deletes what matches (`UpdateService.cs:419-445`, `:447-465`; `Identity.cs:34`, `:39`; `Paths.cs:31-32`) | written rule now; the purge's rules extracted and tested under D9 | the separate add-in |

### 7.2 Exit A: a signed module catalogue

What changes:

- **A verified-folder loader**: the module is downloaded into its own folder outside the probing path; its signature
  (the RSA verifier lifted out of `LicenseService`, judge.md 7.3 graft 1) and SHA-256 are checked; it is loaded with
  `LoadFrom`, and an `AssemblyResolve` handler hands back the `mbi.platform` already loaded, so the domain holds one copy
  of the contract types (W2, "Avoid Loading an Assembly into Multiple Contexts"; the handler never calls
  `Assembly.Load`, W12).
- **Descriptors from a signed JSON manifest** instead of the C# catalogue, in the same shape (X3).
- **Ribbon presence**: rows cannot create controls, so a downloaded module needs controls the host declared in advance:
  either a few reserved generic groups in the Module tab, hidden until a manifest claims one, or a dynamic "More
  modules" menu filled when it opens (dynamic menus are the one place controls can be added after the ribbon loads,
  W4, "Set properties that become read-only"). Either needs a host release first.
- **Security exposure**: the Office executable-content rule targets exactly Office writing and loading code (judge.md
  B9), and the signing key needs offline custody with a backup plan (decision D9).

What does not change: the contract, `ModuleRuntime`, the guards, the access policy, the switch, the sentinel, the
settings and the schema rules.

Cost: the judge estimated a minimal safe cut of the signed-plugin model at 19-23 days, contracts assembly, loader and
runtime included (judge.md 2). This design builds the contract and the runtime anyway, so perhaps 10-15 days would
remain, plus permanent key custody (estimate, not checked against a build). When: only under the judge's
preconditions, that is several modules exist, the separate add-in route has failed, and the signed catalogue with an
offline key comes first (judge.md 7.1 step 4).

### 7.3 Exit B: a separate add-in for a product sold alone

What changes:

- A new VSTO project with its own release line and feed, installed by Xadd-in's app manager or by the user
  (`GEOMETRY-APP-VISION.md` 2.6).
- It hosts `mbi.platform` and the module unchanged and implements `IModuleHost` itself. Xadd-in's adapters are the
  template; the ones that depend only on Excel interop (the workbook gateway) can then move into a shared
  `mbi.platform.excel` assembly so that they exist once.
- It verifies the signed licence proof itself, through a shared kernel, and never trusts an answer from Xadd-in over
  COM (`GEOMETRY-APP-VISION.md` 2.6); two callers must then compute the same hardware id forever (judge.md C10).
- Its own application domain and configuration file keep its libraries and binding redirects away from the host's
  (judge.md C9), and Office's disable decision falls on it alone (W1).
- Xadd-in hides its own StationX group while the separate add-in is installed, so there is one entry point (detecting
  the other add-in through the COM add-ins collection is an unverified detail of the exit).
- The naming rules X10 apply, and the unknowns of the C9a-e spike (judge.md 7.1 step 2; decision D8), among them load on
  demand (`LoadBehavior` 16, W6).

What does not change: the module's assemblies, the contract, the runtime, the policy function, the schema rules and the
switch key.

Cost: the judge estimated the separate add-in at 20-28 days, including the lift of the logger, the design tokens and the
task-pane manager into a shared platform (judge.md 5 C12). `mbi.platform` exists from day one here, so that lift is
already paid; perhaps 12-18 days would remain (estimate, not checked against a build). Triggers (judge.md 7.1 step 3):
the module is sold to people without Xadd-in; its release cadence outruns the host's; a library clashes with the host's
packages, or the payload for non-users reaches tens of megabytes; crash reports show the module disabling Xadd-in.

### 7.4 Where this design differs from the earlier study

| Topic | Earlier study | This design | Reason |
|---|---|---|---|
| Where the module lives in Excel | a task pane for inputs, plus a viewer window (decision 2a) | one modeless window from a reusable shell; no task pane | the owner's decision |
| The tab | an "mbiX Apps" tab with a group per app | a "Module" tab, hidden by default, toggled from RateX > Profile; a group per module | the owner's decision |
| Host interfaces | four interfaces owned by the geometry UI, `IPaneHost`, `RemoveView(key)` (seams 9, 12) | `IModuleHost` and `IShell` in `mbi.platform`, shared by every module | the owner's module system and window decisions |
| Module services | registered in the container (seam 4) | never registered; composed in `Initialize` | registering a type loads its assembly (measured, `facts-host.md` 7.3) |
| The live table gate | `CanOpenTable` | `RunEntitlement.Allows` and the table gate's Free branch; `CanOpenTable` has no production caller | `facts-host.md` 3.3 |
| The global exception handler | treated as a safety net | cannot prevent termination; ring 3 needs a `ThreadException` handler, after spike S5 | `facts-host.md` 6.1; W8, W9, W17 |
| R16 | unverified until a first build | answered by documentation and the shipped manifests; four points left for spike S1 | `facts-ui-build.md` 5.5 |
| The switch row | one row `APP_GEOMETRY` whose `CONTROL_KEY` names no designer control | one row per module, `MODULE_<ID>`, whose `CONTROL_KEY` names the module's group (inert for the loader) and whose region is matched against the licence region | same mechanism, tied to the module and to the signed region |
| The toggle | | hidden while no module group is visible (D2) | Office does not display a tab without a visible group (W16) |
| Parity and an importer | phase 1 as workbook parity, with a legacy importer | none | ruling 5 |
| Delivery verdict | built in and ready to move out; a separate add-in on a trigger; a downloaded plugin rejected for now | kept, with the catalogue exit written out as well | the judge's analysis still holds; the owner's decision names both exits |

## 8. Tests

### 8.1 How the tests are chosen

Three house rules shape the list:

- "Write the test first, watch it fail, and keep the failure output" (`tests/TESTING.md:9-33`). Every test below says
  how it is made to fail first; the house way to prove it for a fix written together with its test is
  `git stash push -q -- <file> && dotnet test --filter <Test> ; git stash pop -q` (`tests/TESTING.md:27-29`).
- "Extract the decision, then test the decision" (`tests/TESTING.md:37-56`), and "A guard is the weaker answer": when
  a decision sits in a file no test compiles, the first choice is to move it into a pure type
  (`.claude/review-profile.md:175-179` at `a7c70a9`). So every module decision is a pure type (`ModuleButtonView`,
  `ModuleAccessPolicy`, `OptionalTabRule`, `ModuleSwitchRule`, `StartupAudit`, `SchemaGate`, `ModuleContract`), and
  source guards remain only for wiring, each anchored on a full signature and bounded to the span that matters
  (`.claude/review-profile.md:164-174`), each with a self-test that it still recognises its shape
  (`tests/TESTING.md:60-72`).
- Nothing in the repository can click a ribbon button (`.claude/review-profile.md:161-163`), so the wiring also gets a
  manual script (section 9.3).

Where the tests live:

| Project | Target | New or existing | Holds |
|---|---|---|---|
| `UI.Tests` | `net8.0` | existing; links the new pure files under `Core/UI` and `Core/Modules`, plus `Core/Licensing/UserProfile.cs` for `LicenseTier` (it already references Newtonsoft.Json; `Core.Tests` links that file already, `tests/Core.Tests/Core.Tests.csproj:43`) | G5, G14, G15, the pure half of G4 |
| `Core.Tests` | `net8.0` | existing; links the new pure files under `Core/Modules` | G2, G3, G18, the pure half of G16, the version half of G10 |
| `Sync.Tests` | `net8.0` | existing; the source guards built on `SourceTextGuard` (`tests/Sync.Tests/SourceTextGuard.cs:19-48`) | G1c, the wiring half of G4 and G5, G13 |
| `Modules.Tests` | `net48` | new; references the three new projects and links the host's pure `Core/Modules` files | G1b, G6, G7, G8, G9, the contract half of G10, G11's gate |
| `StationX.Core.Tests` | `net8.0` | new; references the core's `net8.0` target | the calculation's own tests and G11's migrations |
| `SyncDb.Tests` | `net48` | existing; real SQLite (`facts-ui-build.md` 6.1) | the reader half of G16 (piece 2) |
| the release workflow | | existing | G12 |

CI discovers every `tests/**/*.csproj` on its own (`.github/workflows/ci.yml:56-77`), and on `main` each project must
prove that it ran tests (0.3). Whether CI's `windows-2022` image builds `net48` SDK projects that use WinForms is checked
in spike S2.

### 8.2 The guard tests

| Id | Proves | Kind, place | Fails first by |
|---|---|---|---|
| G1a | the start-up audit flags any `mbi.*` assembly loaded before a press, and ignores the assemblies of a module the user activated | pure `StartupAudit.Unexpected(...)`, `Core.Tests`; called at the end of `FinalizeStartup`, which logs Error once | an implementation that returns an empty list; then one that forgets the activated modules |
| G1b | the host's start-up module path loads no module assembly | `Modules.Tests` (`net48`): a `MarshalByRefObject` probe that names only host types runs the catalogue, the access policy and the button views for every descriptor and every licence state inside a fresh `AppDomain`, then lists that domain's assemblies; asserts no name starts with `mbi.` | a line naming `ModuleContract.Major` added inside `ModuleButtonView.From` (the list then holds `mbi.platform`) |
| G1c | only the two bridge files name `mbi.*` types, only `ModuleSession` calls `ModuleBridge`, and `ThisAddIn.cs`, `Bootstrapper.cs` and `AddinServices.cs` name neither | source guard, `Sync.Tests`, over `mbiXaddin/**/*.cs` scrubbed of comments and literals; plus its self-test on synthetic text | a `using mbi.platform.modules;` added to `mbiXRibbon.cs` |
| G2 | the switch never grants | exhaustive pure test of `ModuleAccessPolicy` (6.3) and `ModuleButtonView`: for every combination, the switch moving between `None`, `On` and `Unknown` never changes a decision, and `Off` never yields `Enabled` | a policy that lets `On` lift `Locked` |
| G3 | a Free capability is never locked, in any licence state (inactive, unverified, expired, grace refused, offline first run) | the same exhaustive test | a policy that applies `IsActive` to Free |
| G4 | one owner per control | pure: owned control names are unique across descriptors (`Core.Tests`); guard: `HasOwner`'s body (anchored on `private bool HasOwner(RibbonComponent item)`) calls `ModuleCatalog.OwnsControl(`; no file but `ModuleCommand.cs` writes `Visible` or `Enabled` of an owned control; `tabModule.Visible =` appears only inside `SetTabShown`; every owned name is declared in `mbiXRibbon.Designer.cs` as `Name = "<name>"` | a direct `this.grpStationX.Visible = true;` added to `mbiXRibbon.cs`, then `HasOwner` without the catalogue call |
| G5 | the toggle rule, and that both toggles use the one helper | pure truth table of `OptionalTabRule` (all eight combinations) in `UI.Tests`; guard: each toggle handler's body is one call to `ApplyOptionalTabToggle(` with its own pair, and `ApplyRegionTabPolicy` writes tab visibility only through `SetTabShown` | a rule that activates a tab on hide; a copied handler body |
| G6 | every descriptor resolves: the entry type loads by name, implements `IModule`, has a public parameterless constructor, reports the descriptor's id and contract major, and uses only capability ids its descriptor declares | `Modules.Tests` | a descriptor whose type name is misspelt |
| G7 | the dependency rules of 2.2 | `Modules.Tests`, reflection over the built assemblies (`GetReferencedAssemblies()`): the core names no WinForms, `System.Drawing`, Office, `mbi.platform` or `mbiXaddin`; the platform and the module name no Office and no `mbiXaddin`; the platform names no module | an Office interop reference added to `mbi.stationx.ui` (a WinForms reference in the core is refused earlier, by its `net8.0` target's compile) |
| G8 | the host's enums and the platform's agree (`ModuleAccess` with `AccessState`; `ModuleRuntimeStatus` with `ModuleRuntimeState`) and the adapter maps every value | `Modules.Tests` | a value added to one enum only |
| G9 | the runtime contains failures | `Modules.Tests` with fake modules in the test assembly: missing assembly, missing type, not a module, constructor throws, wrong id, newer contract, `Initialize` throws, `RunEntryAsync` throws before and after an `await`. For each: no exception escapes, the state and reason are as in 3.5, the reporter is called once per distinct failure, and a healthy module in a second runtime still opens | a runtime with its `try/catch` removed (stashed) |
| G10 | versions | pure truth table of `ModuleContract.IsCompatible`; `VersionConsistencyTests` extended so each new project maps its version to `$(addinVersion)` | a module with a higher minor accepted; a project with a literal version |
| G11 | schema rules | pure truth table of `SchemaGate.Decide` (5.7) in `Modules.Tests`; each migration step against its fixture in `StationX.Core.Tests` | a gate that writes on a newer schema |
| G12 | the package carries every catalogue assembly within its budget | release step after publish: reads the application manifest, finds each catalogue assembly as `dependencyType="install"` with a digest, compares sizes with 2.5 (warning at 80 %, failure above 100 %) | a dry run against a publish folder with `mbi.stationx.ui.dll` removed |
| G13 | module code rules: no `new Thread(`, `ThreadPool.QueueUserWorkItem`, `System.Threading.Timer`, `async void` outside `ModuleGuard`, `Environment.FailFast`, `unsafe`, `DllImport` or `extern` in `platform/` and `modules/`; the async-without-await guard widened to those folders (`FakeAsyncGuardTests.cs:135-140` scans only `mbiXaddin/`) | source guards, `Sync.Tests` and `Core.Tests`, each with its self-test | an `async void` handler added to a module view |
| G14 | the button's precedence (4.5, rows 1-9): blocked always disabled; a Dark module hidden in a public build; `Off` never enabled; `Failed` never enabled | pure, table-driven, `UI.Tests` | a view that checks Failed before Blocked |
| G15 | the first-run reduction skips the Module tab | pure `ShouldReduceTab` in `UI.Tests` (in `BootPresentation` at `b3a4b11`, beside the setup presentation after #80); guard that the hide loop calls it | the loop without the call |
| G16 | switch rows resolve as 4.4 says (piece 2) | pure `ModuleSwitchRule.Resolve` truth table in `Core.Tests`; the reader against a real SQLite file in `SyncDb.Tests`: no table reads `None`; off and on rows; regions; only the `MODULE_` prefix; a malformed region ignores that row with a Warning | a reader using the loader's `IS_ACTIVE = 1` query |
| G17 | the sentinel tells a crash from a second Excel (piece 2) | pure decision plus file tests in temporary folders | a sentinel that ignores the start time |
| G18 | the catalogue is consistent: ids unique and lowercase, every command's capability declared, every assembly name starts with `mbi.` | pure, `Core.Tests` | a duplicate id |

## 9. The first piece

### 9.0 Before it starts

- The setup-group stack (#33, split as #79 and #80) has merged or been closed, and the piece is cut from the `main` that
  results: both change `mbiXRibbon.cs`, the designer, `AddinState.cs`, `Bootstrapper.cs`, the csproj and
  `icons_map.json`, and #80 deletes `BootPresentation.cs` (0.3).
- The owner has answered D2 (the toggle) and D3 (dark to released); the other decisions are not needed for this piece.
- Every line cited here is re-located on that `main` (0.3).

### 9.1 Scope: the contract, the Module tab and an empty StationX group

New projects:

- `platform/mbi.platform`: the contract types of 1.3 (`IModule`, `ModuleIdentity`, `ModuleContract`, `EntryContext`,
  `WorkbookRef` as a type only); `IModuleHost` with the services piece 1 needs (`Log`, `Dialogs`, `Ui`, `Access`,
  `ShutdownToken`, `HostVersion`, `TryGetService`); the others in 1.5 (`Settings`, `Workbooks`, `Background`, `Shell`,
  `Theme`) arrive with their pieces as minor versions (5.6). Also `ModuleRuntime`, `IModuleLoader` and
  `ProbingPathLoader`, `ModuleFailureReason`, `IModuleFailureReporter`, `ModuleGuard`, `AccessState` and
  `AccessDecision`. No shell yet.
- `modules/stationx/mbi.stationx.core`: one pure type (`StationXSchema.Current = 1`), so that the ui-to-core reference
  and the packaging of three assemblies are proven in the first release instead of a later one.
- `modules/stationx/mbi.stationx.ui`: `StationXModule : IModule`. Its identity is `stationx`, "StationX", the assembly
  version and contract 1.0; `Initialize` keeps the host; `RunEntryAsync` for "open" shows a host dialog saying the module
  loaded and is not built yet (only Developer builds see the group, because StationX is Dark); `Shutdown` does nothing.
- `tests/Modules.Tests` (`net48`).

Host changes (`mbiXaddin`):

- Pure files: `Core/Modules/ModuleCatalog.cs` (the StationX descriptor, Dark), `ModuleAccessPolicy.cs` (with
  `TierRule`), `ModuleStatus.cs`, `StartupAudit.cs`; `Core/UI/ModuleButtonView.cs`, `Core/UI/OptionalTabRule.cs`; the
  first-run reduction's `ShouldReduceTab` (in `BootPresentation`, or beside the setup presentation if #80 has merged,
  4.5). Each is added to `mbiXaddin.csproj` and to the test project that links it (a missing link compiles and tests
  nothing, `.claude/review-profile.md:103-106`).
- `AddinState`: the `Modules` snapshot property and `SetModuleStatus`, by the six steps (4.6).
- `UI/Commands/ModuleCommand.cs`, `UI/Modules/ModuleSession.cs`, `UI/Modules/ModuleBridge.cs`,
  `Infrastructure/Modules/ModuleHostAdapter.cs` (log, dialogs, UI dispatch and access only).
- The Ribbon Designer: the toggle, the tab, the group and the button (4.1).
- `mbiXRibbon.cs`: `SetTabShown`, `ApplyOptionalTabToggle`, the two toggle handlers, the country policy through the
  helper (4.2); `HasOwner` with the catalogue; the boot presentation's tab filter (4.5); one `ModuleCommand` per descriptor
  in `InitializeCommands`; `ApplyModuleTabPolicy` and `CollapseModuleTabIfEmpty`; `ModuleSession.ShutdownIfActivated()`
  in `Shutdown`.
- `Bootstrapper.FinalizeStartup`: the `StartupAudit` call (G1a).
- `mbiXaddin.csproj`: three `ProjectReference` items and the new `Compile` items (the project lists files by hand,
  `facts-ui-build.md` 5.1). `mbiXaddin.slnx`: four project lines.
- `Icons/icons_map.json`: entries for the toggle and the button once the intake gives the icons.
- Guides: the exception in Startup guide §10 and in the Conventions checklist (3.7); `Project_Map.md` entries for the
  new files; `tests/TESTING.md` rows for the new extracted decisions and guards.

Left to later pieces: the switch row and its reader, the stop path and the sentinel (piece 2); the settings, workbook,
background, shell and theme services (with the shell and workbook pieces); the `ThreadException` handler (after spike
S5); `SchemaGate` (with the workbook piece).

### 9.2 Definition of done

1. **Build.** The add-in compiles with Visual Studio's MSBuild and `/t:Compile`, never `/t:Build`, which rewrites the
   add-in's registration (`.claude/review-profile.md:98-102`), with no `: error` in the output. The release workflow's
   dry run (`workflow_dispatch`) succeeds, and its application manifest lists `mbi.platform`, `mbi.stationx.core` and
   `mbi.stationx.ui` as `dependencyType="install"` with digests: spike S1 closed, G12 green.
2. **Tests.** Every test project prints a non-zero count and passes (`dotnet test` exits 0 when it finds no test,
   `.claude/review-profile.md:107-110`). G1, G2, G3, G4, G5, G6, G7, G8, G9, G10, G13, G14, G15 and G18 are green, each
   with its failing first run recorded in the pull request.
3. **Start-up.** In a Developer build, the module work per notification stays within 2 ms (estimate target), the log
   holds no `StartupAudit` error, and "Core Orchestration" stays within its observed 62-84 ms spread.
4. **Lazy load inside Excel**, 32-bit and 64-bit (spike S4): no `mbi.` assembly is loaded at the end of
   `FinalizeStartup`; after the first press all three are loaded, and the log shows the load and initialise times.
5. **Failure path.** With `mbi.stationx.ui.dll` renamed in a development build folder, a press shows one dialog, the
   button turns disabled with its restart tip, Excel and every other Xadd-in feature keep working, and the log holds one
   Error with the reason `assembly-missing`.
6. **Public build.** No visible change: the Module toggle is hidden (D2, while StationX is Dark), the tab and the group
   stay hidden, and the Repository toggle behaves exactly as before.
7. **Ribbon rules** pass the manual script (9.3) in 32-bit and 64-bit Excel.
8. **Guides** are updated in the same pull request, because a rule changed in code has a twin in prose
   (`.claude/review-profile.md:131-136`).
9. **One coherent commit for the piece** (rule P15), through the review gate before it merges.

### 9.3 The manual script

Run in a Developer build (StationX visible) and in a public build (StationX Dark), in 32-bit and 64-bit Excel. Close
Excel before each check, because a running Excel keeps the build it loaded (`.claude/review-profile.md:111-113`).

1. Start Excel. RateX > Profile shows "Module" beside "Repository" in the Developer build, and nothing new in the
   public build.
2. Press Module: the Module tab appears and is selected; the StationX group is visible.
3. While standing on the Module tab, release Module: focus moves to RateX before the tab disappears.
4. Press Repository, then Module, then release each: each behaves as before; both tabs can be shown together.
5. Restart Excel: both toggles are released and both tabs hidden (nothing remembered).
6. Choose the region EG, open the Egypt tab, then choose ALL: focus returns to RateX before the Egypt tab disappears.
7. Press StationX: the module loads (log lines) and its placeholder dialog appears. Press again: no second load.
8. With a test build and a test `version.json` carrying `isRequired: true`: the StationX button is disabled with the
   "update first" words; once the check finds the build up to date, the button is enabled again by its owner.
9. On a first run (the reduced ribbon at `b3a4b11`, or the setup presentation once #80 has merged): the reduction
   leaves the Module tab alone; after the reveal, the StationX group shows as its command decides.
10. Rename `mbi.stationx.ui.dll` in the development build folder and press StationX: item 5 of 9.2.

### 9.4 Effort

| Work | Days (estimate) |
|---|---|
| New projects, references, solution lines, version mapping, CI discovery | 0.5 |
| Contract types, runtime, loader, guard helpers | 1 |
| Host: catalogue, policy, views, status property, command, session, bridge, adapter | 2 |
| Ribbon: designer, helper, country policy, `HasOwner`, boot presentation filter, toggle policy, start-up audit | 1 |
| Tests: pure tests, the `net48` runtime and child-domain tests, guards, version tests | 1.5 |
| Spikes S1 and S3 inside the piece, and the manual script in both bitnesses | 1 |
| Guides and `Project_Map.md` | 0.5 |
| **Total** | **about 7.5 (range 6.5-8.5)** |

Next: piece 2 (the switch row and reader, its state wiring, the stop path, the sentinel and the telemetry events), about
3-4 days (estimate). The shell, the settings store and the theme roles come with `design-shell.md`'s pieces; the
workbook gateway with the workbook design.

## 10. The owner's decisions

Each question stands on its own. The recommended option comes first and is marked; the line under each table says why.
Effort figures are estimates. Two of these (D8, D9) were deferred to this design by `STATIONX-DECISIONS.md` ("Deferred
to their phase": "The separate-add-in spike and the hardening of delivery channels: with the module system's detailed
design").

### D1. What does "per-user enablement" mean?

| Option | Effort | Risk |
|---|---|---|
| **a. Per plan and per region now (recommended)**: the plan gate with code defaults, plus region-scoped switch rows; grants to individual accounts later, through a field in the signed licence answer | inside pieces 1-2 | low |
| b. Per Windows user: each user opts in to each module (a local store and a small management screen) | about 2-3 days more, plus intake | low; it does not control licensing |
| c. Per individual account now: a list of users in the authoring sheet | small | high: the sheet reaches every client, so the list would sit on every machine |

Why (a): no personal data goes into a sheet every client downloads, and the signed answer is the only per-account
channel that cannot be forged.

### D2. When no module is available to a user, what happens to the Module toggle?

| Option | Effort | Risk |
|---|---|---|
| **a. Hidden until at least one module group is visible (recommended)** | inside piece 1 | low: a user does not learn that modules exist until one is released to them |
| b. Always visible, with a permanent information group in the Module tab | about 0.5 day, plus intake | a new control on every user's ribbon |
| c. Always visible but disabled, with a tip | small | a dead control on every user's ribbon |

Why (a): Office does not display a tab that has no visible group (W16), so a visible toggle would do nothing, and users
who need no module see no change.

### D3. How does a module go from dark to released?

| Option | Effort | Risk |
|---|---|---|
| **a. A build constant per module, the descriptor's stage (recommended)**: a Dark module shows only in Developer builds, as the Console group does (`mbiXRibbon.cs:125`); a release flips it | inside piece 1 | low: rollout follows the release cadence |
| b. A switch row releases it remotely (`IS_ACTIVE = 1`), per region | about 0.5 day once the reader exists | a mistaken row shows an unfinished module (it still cannot grant a paid capability) |
| c. Both: Dark by constant, and a row may release it early | about 0.5 day | two levers to reason about |

Why (a): it is the simplest lever and adds nothing remote; every StationX fix is a release anyway while the module is
built in.

### D4. What does a module show while it is switched off?

| Option | Effort | Risk |
|---|---|---|
| **a. The group stays; the button is disabled and its tip gives the reason, from the row or a default (recommended)** | inside piece 2 | low |
| b. The group disappears | same | users may think the add-in broke, and with D2 the toggle may vanish too |
| c. Each switch row chooses | about 0.5 day | more states to test |

Why (a): the user sees where the module went and why, which saves a support question.

### D5. What happens after Excel closed unexpectedly while a module was open?

| Option | Effort | Risk |
|---|---|---|
| **a. The next press opens it after a one-time notice that offers to keep it off for this session, and a telemetry event is sent (recommended)** | inside piece 2 | low |
| b. A telemetry event only | smaller | a user can fall into a crash loop |
| c. The module stays off until the user turns it back on | about 1 day more, plus a re-enable control | a false alarm switches a module off |

Why (a): it is the cheapest guard against crash loops, and per-module crash counts are one of the triggers for the
separate add-in.

### D6. How is an older StationX project upgraded to a newer schema?

| Option | Effort | Risk |
|---|---|---|
| **a. It opens read-only with an Upgrade action that confirms what will change (recommended)** | with the workbook piece | one extra click |
| b. Silently, on the first edit | same | a colleague on an older Xadd-in finds the project read-only without warning |
| c. Silently, on open | same | the file changes just by being opened |

Why (a): nothing is rewritten without the user's word, and until the upgrade a colleague on an older Xadd-in can still
work with the file.

### D7a. The start-up budget

| Option | Risk |
|---|---|
| **a. No module assembly before the first press, and the module work in each state notification within 2 ms, with a warning above 50 ms (recommended)** | low |
| b. The no-assembly rule only | a slow ribbon decision goes unnoticed |
| c. A looser time target, 10 ms | more room for drift |

Why (a): the binary rule is exact and testable; the time is measured in Developer logs, not asserted on noisy CI.

### D7b. The first-open budget

| Option | Risk |
|---|---|
| **a. The window visible within 1.5 s cold and 0.3 s warm on your machine, confirmed by spike S4 (recommended)** | the measurement may move the numbers |
| b. 3 s cold | a slow first open feels broken |
| c. Measure only, no budget | nothing stops it growing |

Why (a): a press that takes longer than a moment needs a busy state; the budget says when that state must appear.

### D7c. The size budget

| Option | Risk |
|---|---|
| **a. StationX's own DLLs at most 1.5 MB in phase 1, `mbi.platform` at most 0.75 MB, the package at most 15 % larger; the release warns at 80 % and fails above 100 % (recommended)** | the first real sizes (spike S1) may call for new numbers |
| b. 3 MB per module, no package limit | the package grows for every user, module or not |
| c. No budget; sizes reported only | the same, unnoticed |

Why (a): users who never open a module still download it with every update; a budget keeps that cost visible.

### D8. When does the separate-add-in spike (C9a-e) run?

| Option | Effort | Risk |
|---|---|---|
| **a. During StationX phase 1, right after the first piece (recommended)** | 2-3 days | low: a lab exercise; nothing ships |
| b. Only when a trigger fires | 2-3 days, later | the exit is unknown exactly when it is needed |
| c. Never | none | growth with no way out |

Why (a): it shows whether the separate add-in is a real exit before the module grows, and it also tells whether every
Xadd-in update raises a new trust prompt (judge.md 7.1 step 2).

### D9. How are the delivery channels hardened?

| Option | Effort | Risk |
|---|---|---|
| **a. Staged (recommended)**: extract and test the updater's purge rules and lift the RSA verifier now; a per-file SHA-256 and size in `assets_map.json` before any module data asset ships; the signed envelope as its own project once an offline key has a backup plan | about 2.5-3 days now, 1.5-2 later, the envelope separate (`GEOMETRY-APP-VISION.md` decision 10) | low |
| b. Everything now, the envelope included | the same, plus the envelope | a signing key on a machine that loses power, before a backup plan exists |
| c. Defer until an exit starts | none now | the hub-compromise gap and the untested purge stay |

Why (a): it brings tests where none exist and builds what both exits need, without putting a signing key on a machine
that loses power without warning before a backup plan exists.

### Deferred, not asked now

Licensing tiers: the owner deferred them to before release. The gate exists, and every StationX capability defaults to
Free until then (6.5).

## 11. What the facts settle (no decision needed)

1. A module's group and buttons are declared in the Ribbon Designer; rows only configure them
   (`RibbonControlEntity.cs:95-110`; W4). Hence the host's descriptor (1.1).
2. Naming a module type in a start-up path loads its assembly; so does an instance field of a module type in a class
   that loads at start-up; delegates and unused signatures do not (`facts-host.md` 7.3; 0.4). Hence loading by name and
   rules L1-L7 (3.2, 3.3).
3. An assembly in the add-in's folder is found by name, with no custom loader (W14, probing). Hence no
   `AssemblyResolve` now.
4. Assemblies without strong names are bound with no version check (W14, "Initiating the Bind"). Hence the contract
   check is ours (5.6).
5. A failed bind is cached for the domain (W14, "Step 2"). Hence `Failed` lasts the session, with no retry button
   (3.5).
6. A loaded assembly cannot be unloaded on its own (W3). Hence the switch stops new use and the assembly stays until
   Excel closes (5.5).
7. Office does not display a tab without a visible group (W16). Hence the toggle has to follow the groups; D2 chooses
   how.
8. The unhandled-exception event cannot keep the process alive (W8, W9, W17); stack overflows and native access
   violations escape every `catch` (W18, W19). Hence shared fate, the three rings, the sentinel, and the separate add-in
   as the only real cure (5.1-5.4).
9. WinForms' exception mode cannot change after the first window (W17), and the add-in creates one early. Hence only a
   `ThreadException` handler is possible, after spike S5 (5.3).
10. A switch row cannot disturb an installed build: its loader drops off rows and binds no row named after a group, and
    its validation fails none (4.4).
11. The ribbon sheet keeps its cached rows when a fetch fails (`MetadataOrchestrator.cs:315-330`). Hence the switch
    holds offline.
12. A Free table needs only its own active flag, and a paid one needs `IsActive && (int)Tier >= (int)required`
    (`DataIngestionService.cs:152-155`; `IngestionResult.cs:89`). Hence the module policy, and Free never locks (6.2).
13. Copy-local references are published with digests, and no strong name is needed (`facts-ui-build.md` 5.5, 5.6).
    Hence R16 is answered except four build points (spike S1).
14. Project references are not transitive in .NET Framework (`facts-ui-build.md` 5.4). Hence the host references all
    three projects.
15. The host compiles at C# 7.3 and `Directory.Build.props` reaches every project (`facts-ui-build.md` 5.1, 5.2). Hence
    the language pin and the one version (2.1).
16. While latched, the update sweep disables owned and unowned items alike, and on release it hands owned ones back
    (`mbiXRibbon.cs:788-798`, `:818-824`). Hence the module command follows the house command pattern and is owned
    (4.5).
17. The first-run presentation restores every group it hid (`mbiXRibbon.cs:457-458`), and the setup presentation of
    open pull request #80 keeps that shape (0.3). Hence the Module tab is skipped (4.5).
18. The updater's purge leaves `Paths.LocalRoot` alone (`UpdateService.cs:303-312`; judge.md B13). Hence module
    settings and markers live there (1.5, 5.4).
19. Every `LogError` reaches telemetry (`facts-host.md` 6.3). Hence module messages carry no personal data (5.8).

## 12. Risks

| # | Risk | Likelihood / impact | Mitigation | Evidence |
|---|---|---|---|---|
| R1 | Shared fate: an uncatchable fault in module code ends Excel, and Office may hard-disable all of Xadd-in | medium / high | the three rings, code rules (G13), bounded recursion, the sentinel; the separate add-in exit | W1, W5, W18, W19; judge.md 8 risk 1 |
| R2 | An early load creeps in: a later edit names a module type in a start-up path and start-up grows silently | medium / medium | rules L1-L7; G1a in every build (it reaches telemetry), G1b, G1c | `facts-host.md` 7.3; 0.4 |
| R3 | The WinForms handler net may not fire inside Excel | unknown / medium | spike S5; `ModuleGuard` made mandatory by G13 | `facts-host.md` 6.1; W17 |
| R4 | Ribbon state races (first-run presentation, update lock, toggle, switch) in a file no test compiles | medium / medium | one owner per property; pure decisions; G4, G14, G15; the manual script | judge.md 8 risk 6; `mbiXRibbon.cs:341-353`, `:788-831` |
| R5 | R16's build points fail | low / medium | spike S1; the content-item fallback; G12 | `facts-ui-build.md` 5.5 |
| R6 | Release coupling: every module fix is a full Xadd-in release through purge-then-install, with no rollback | certain / medium | the switch hides a bad module at the next sync; a rollback for the updater as its own item | judge.md 8 risk 2 |
| R7 | The switch is slow and sticky: off reaches users at the next sync, and an offline machine stays off until it syncs | certain / low | accepted and written into the switch row's procedure | `facts-host.md` 5.1 |
| R8 | The window boundary types (1.4) drift from `design-shell.md`, which owns them | medium / medium | align them before the shell piece; the first piece does not include them | 1.4 |
| R9 | `RibbonTab.Visible` is documented as settable only before load | low / medium | spike S3; the shipped Repository toggle is the precedent | W16; W4 |
| R10 | CI may not build `net48` SDK projects that use WinForms | low / medium | spike S2; fallback: build them in the release workflow only | `facts-ui-build.md` 6.3 |
| R11 | `main` moved past `b3a4b11` (25 files) | certain / low | re-locate cited lines on `main` first (0.3) | `git diff --stat b3a4b11 HEAD` |
| R12 | Guides older than the code mislead the builder | likely / low | the code wins; module rules updated in the piece; stale statements filed separately | `facts-host.md` 8.9 |
| R13 | Personal data leaks into telemetry through module error messages | medium / medium | the `IModuleLog` rules; the scrubber; review | `facts-host.md` 6.3 |
| R14 | One maintainer, and every estimate unverified | certain / medium | small sequential pieces; re-estimate after the first piece | judge.md 8 risk 11 |
| R15 | Excel refuses calls while busy, and a modeless window invites presses at such moments | likely / medium | the gateway answers `Busy`; no second retry layer | `facts-ui-build.md` 2.3; `facts-excel.md` summary 7 |
| R16 | The open setup-group stack (#33, #79, #80) rewrites the same ribbon, state and boot code, and deletes `BootPresentation.cs` | certain / medium | the first piece starts after it merges and is cut from that `main` (9.0); the Module-tab skip moves into the setup presentation's loop | 0.3 |

## 13. Spikes

Only those the module system needs; the window, keyboard, DPI and theme spikes belong to `design-shell.md`
(`facts-ui-build.md` 9, groups A-C).

| Id | Question | Settles | Effort (estimate) | Origin |
|---|---|---|---|---|
| S1 | R16 end to end: the four build points; the manifest; install, update and uninstall on a clean profile; purge-then-install | 2.3 | 1 day | `facts-ui-build.md` 9 D12; `facts-host.md` 9.1 Q4 |
| S2 | CI builds the new `net48` SDK projects and the `net48` test project on `windows-2022`; a `net8.0` test references the core's `net8.0` target | 8.1 | 0.5 day | `facts-ui-build.md` 9 D13 |
| S3 | The Module tab at run time: `Visible` after load; `ActivateTab`; an empty tab; its order beside Repository | 4.1, 4.3 | 2-3 hours | `facts-host.md` 9.2 Q8 |
| S4 | Lazy load inside Excel, 32-bit and 64-bit: assemblies at the end of `FinalizeStartup` and after the first press; the host's own list before any click; first-open cost cold and warm | 3.1, 3.8 | 1 day | `facts-host.md` 9.1 Q1, Q2 |
| S5 | Exceptions in WinForms handlers inside Excel: does `ThreadException` fire for a modeless form on Excel's loop, what do users see without it, attach and detach | 5.3 | 0.5 day | `facts-host.md` 9.4 Q13 |
| S6 | The first-run presentation and the update lock with module controls | 4.5 | 0.5 day | `facts-host.md` 9.2 Q7 |
| S7 | Shutdown with a module window open: order, bound, no disposed service touched | 5.1 | 0.5 day, with the shell piece | `facts-host.md` 9.4 Q14 |
| S8 | The separate add-in, C9a-e | 7.3 | 2-3 days | judge.md 7.1 step 2; D8 |

## 14. Sources

Code, at `b3a4b11` unless stated (repository `C:/Users/Muham/Desktop/mbi/Xadd-in`, read only):
`mbiXaddin/mbiXRibbon.cs`, `mbiXaddin/mbiXRibbon.Designer.cs`, `mbiXaddin/ThisAddIn.cs`,
`mbiXaddin/Bootstrap/AddinServices.cs`, `mbiXaddin/Core/AddinState.cs`, `mbiXaddin/Core/Paths.cs`,
`mbiXaddin/Core/Identity.cs`, `mbiXaddin/Core/Licensing/UserProfile.cs`, `mbiXaddin/Core/Security/SecurityContext.cs`,
`mbiXaddin/Core/Entities/RibbonControlEntity.cs`, `mbiXaddin/Core/UI/BootPresentation.cs`,
`mbiXaddin/Core/UI/RequiredUpdateLock.cs`, `mbiXaddin/Core/UI/RibbonButtonView.cs`,
`mbiXaddin/UI/Commands/AssetCommand.cs`, `mbiXaddin/UI/Commands/RibbonControlService.cs`,
`mbiXaddin/UI/Notifications/NotificationUi.cs`, `mbiXaddin/Infrastructure/Logging/LogSinks.cs`,
`mbiXaddin/Infrastructure/UI/DialogHelper.cs`, `mbiXaddin/Infrastructure/Storage/StorageService.cs`,
`mbiXaddin/Infrastructure/Update/UpdateService.cs`,
`mbiXaddin/Infrastructure/Services/Ingestion/IngestionResult.cs`,
`mbiXaddin/Infrastructure/Services/Ingestion/DataIngestionService.cs`,
`mbiXaddin/Infrastructure/Services/Sync/Metadata/MetadataOrchestrator.cs`, `mbiXaddin/GUIDE/mbiXaddin — Startup Lifecycle
Guide.md`, `mbiXaddin/GUIDE/mbiXaddin — Conventions & Coding Rules.md`, `Directory.Build.props`, `mbiXaddin.slnx`,
`tests/TESTING.md`, `tests/Sync.Tests/SourceTextGuard.cs`, `tests/Core.Tests/FakeAsyncGuardTests.cs`,
`tests/Core.Tests/VersionConsistencyTests.cs`, `.github/workflows/ci.yml`; and `.claude/review-profile.md` at `a7c70a9`.
Line numbers for everything else are those of the fact files cited beside them.

Fact files and earlier study (read only): `docs/stationx/facts-host.md`, `facts-ui-build.md`, `facts-excel.md`;
`docs/stationx/STATIONX-DECISIONS.md`; `out/geometry-app-study/GEOMETRY-APP-VISION.md` (sections 2, 6, 7),
`judge.md`.

Experiments: `out/stationx-design/spike-jit/` (`facts-host.md` 7.3, 2026-12-01) and `out/stationx-design/spike-jit2/`
(this design, 2026-12-03: `host2.cs`, `modlib2.cs`, `results.txt`).

Web: W1-W15 as listed in `facts-host.md` 7.4 (used here: W1, W2, W3, W4, W5, W6, W8, W9, W11, W12, W14, W15). W4 and W14
were re-read on 2026-12-03 (W4: "Common tasks" and "Properties that become read-only"; W14: the note under step 4 of
"Initiating the Bind", and "Step 2: Checking for Previously Referenced Assemblies"). New, all read on 2026-12-03:

| Id | Source | Sections used |
|---|---|---|
| W16 | RibbonTab.Visible Property, https://learn.microsoft.com/en-us/dotnet/api/microsoft.office.tools.ribbon.ribbontab.visible | Remarks ("there must be at least one visible group"; "at run time before the Ribbon is loaded") |
| W17 | Application.SetUnhandledExceptionMode Method, https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.application.setunhandledexceptionmode?view=netframework-4.8 | Exceptions; Remarks; Examples (the comment that the unhandled-exception event cannot prevent termination) |
| W18 | AccessViolationException Class, https://learn.microsoft.com/en-us/dotnet/api/system.accessviolationexception?view=netframework-4.8 | "AccessViolationException and try/catch blocks" |
| W19 | StackOverflowException Class, https://learn.microsoft.com/en-us/dotnet/api/system.stackoverflowexception?view=netframework-4.8 | Remarks |

