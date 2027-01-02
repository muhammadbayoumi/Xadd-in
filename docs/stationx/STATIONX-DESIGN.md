# StationX and Xadd-in's module system: the single detailed design

Status: COMPLETE (2026-12-03). Written section by section in two runs; sections 0 to 8 and the sources are all present.
The owner answered 16 of the 23 questions on 2026-12-03; 6.4 records the answers and what they change, and wins over
any line it amends.

**In the repository since 2026-12-05.** On the owner's answer of that day, this design and its sources moved from the
study folder into `docs/stationx/`, so the code and the issues that cite it ("design 4.5", "SX 4.3.8") reach a file that
exists. From that date the record holds what changes: the milestone "StationX phase 1" carries the plan (section 5), an
issue per question with its answer (section 6), and the risks and spikes on the items they belong to (section 7). Those
three sections are kept as written and are not updated; where an issue disagrees with them, the issue wins. Paths
under `out/` name study material that stays outside the repository; `README.md` beside this file lists it.

**Changed since.** The decisions of 25 and 26 December 2026 replaced its parts about the file, the window and the
assemblies. [design-after-26-december.md](design-after-26-december.md) lists them, and wins where the two disagree.

## 0. Status and how to read it

### 0.1 What this document is

This is the one design for Xadd-in's module system, the reusable window shell and StationX phase 1. It merges three
designs written in parallel on 2026-12-03 and resolves the 2 must-fix and 19 should-fix findings that an independent
critique raised against them.

| Short name | File (all in this folder, `docs/stationx/`) | Lines | Holds |
|---|---|---|---|
| **MS** | `design-module-system.md` | 1,881 | the module contract, packaging, loading, the Module tab, safety, access, exits, guard tests G1-G18, the first piece |
| **SH** | `design-shell.md` | 1,928 | the window shell (part A) and its interface intake (part B) |
| **SX** | `design-stationx.md` | 2,271 | StationX's tables, data flow, core signatures, 81 checks, result sheets, LandXML, tests, its pieces and intake |
| **CR** | `critique.md` | 605 | 2 must fix (CR-M1, CR-M2), 19 should fix (CR-S1 to CR-S19), 12 optional (CR-O1 to CR-O12), a kill list (K1-K18) |
| facts | `facts-host.md`, `facts-ui-build.md`, `facts-excel.md`, `facts-geometry.md`, `harness-study.md` | | the evidence the designs cite |

**Precedence.** The owner's 15 rulings (`docs/stationx/STATIONX-DECISIONS.md`, cited R1-R15) bind everything.
Next come the owner's decisions of 2026-12-01 restated in the task (module system, Module tab, one window, GDI+ scene,
design-the-experience). Then this document. Where MS, SH or SX disagree with this document, this document wins. The
three sources stay in the folder as the long form: full C# listings, evidence tables and option studies. This document
cites them as "MS 4.2", "SH 7.6", "SX 4.3.8" and states every change it makes to them.

### 0.2 Who reads what

| Reader | Read |
|---|---|
| The owner | 1 (summary), 5 (the plan), 6 (the questions, one at a time), 7.1 (top risks) |
| A session building a piece | 5 for the piece's scope and definition of done, then the part of 2, 3 or 4 it names, then the cited source sections |
| A reviewer | 8 (how each critique finding was resolved), then the piece's part |

### 0.3 Conventions

- **Code** is cited as `path:line` in `C:/Users/Muham/Desktop/mbi/Xadd-in` at commit `b3a4b11`, read with
  `git show b3a4b11:<path>`. The working tree's uncommitted change to `mbiXaddin/mbiXaddin.csproj` is a local
  artefact and is ignored. `main` has since moved to `a7c70a9` (25 files changed; MS 0.3): in `mbiXRibbon.cs` add 6 to
  every cited line from 582 on; in `mbiXaddin.csproj` add 1 from line 432 on. Whoever builds re-locates each line on
  the `main` they branch from.
- **Supabase** is cited as `path@86c813ec:line` in the local sparse checkout
  `<cache>/supabase-86c813ec03e3`.
- **Web sources** are cited by id and section; the ids W1-W19 and the shell's and StationX's own web ids are listed
  with their URLs in Sources.
- **(unverified)** marks anything no source, test or measurement confirmed. **(estimate)** marks every effort figure:
  working days for one developer on the owner's machine, never measured against a build.
- **Names** follow the owner's rules: assemblies and namespaces lowercase (`mbi.platform`, `mbi.stationx.core`,
  `mbi.stationx.ui`); generic industry terms in code and interface; SOFiSTiK only as a reference in comments and
  documents; StationX built from scratch, the two sample workbooks being test examples only (R5, R7).
- **Interface work** stops at stage 1 (intake) of the design-the-experience skill
  (`C:/Users/Muham/.claude/skills/design-the-experience/SKILL.md`), because Xadd-in has no design profile yet (PR #99
  adds one and is open). Where this design needs a visible state, it names the state and its behaviour and leaves the
  words and looks to stage 2.

### 0.4 Identifiers

The three sources reused the same short ids for different things (CR-S18). This document prefixes them by origin:

| Kind | Ids here | Origin |
|---|---|---|
| Owner decisions | D-M1 to D-M12 (module system: MS's D1 to D6, then D7a to D7c as D-M7 to D-M9, D8 as D-M10, D9 split into D-M11 and D-M12), D-S1 to D-S7 (shell; D-S6 withdrawn), D-X1 to D-X8 (StationX: SX's D1 to D8), D-P1 to D-P5 (programme: CR's Q1 and Q2, the walking skeleton, the harness study's two) | MS 10, SH 19, SX 11, CR 6, `harness-study.md` 13 and this document |
| Spikes | SP-M1 to SP-M8 (MS's S1 to S8), SP-S1 to SP-S9 (SH's S1 to S8; S9 added here), SP-X1 to SP-X7 (SX's SQ1 to SQ7), SP-E1 and SP-E2 (the Excel spike in two parts) | MS 13, SH 17, SX 12.2, `facts-excel.md` 7.2; listed in 7.3 |
| Guard tests | G1a to G18 | MS 8.2 (kept) |
| Shell requests from StationX | SR-a to SR-l | SX 1.2 (all resolved in section 3) |
| Critique findings | CR-M1, CR-M2, CR-S1 to CR-S19, CR-O1 to CR-O12 | CR 1-3 |
| Risks | RK1 to RK27 (RK, so a risk never reads as one of the owner's rulings R1-R15) | section 7, merged from MS 12, SH 16, SX 12.1 |
| Programme items | R-0; SX-1 to SX-9 and SX-W; M1 to M3; U-1, U-2; SH-1 to SH-11; G-1; ST; the spikes SP-E1, SP-E2, SP-S | section 5 |

### 0.5 How this document was made

Read in full: the decisions file, MS, SH, SX and CR. Read by section where a claim rests on them: the facts files and
`harness-study.md`. Code citations are carried over from the sources, which CR re-opened at `b3a4b11` (about 70
ranges; one pair wrong, corrected in 3.2.7); the full paths of files cited by name were looked up with `git ls-tree` at
`b3a4b11`. Three web pages were read for this document on 2026-12-03 (W20, W21 and Autodesk's Civil 3D help for D-X3).
Written in two runs on 2026-12-03, section by section. Nothing was written inside any repository; the only file
written in the study folder is this one. On review the same day, the risks were renamed RK1 to RK27, because R1 to R15
already named the owner's rulings and "R4" could be read either way.

## 1. Summary

**What is built.** One programme with three parts: Xadd-in's module system, which turns calculation sheets into optional
modules that cost nothing to users who never open them; one window shell in `mbi.platform` for every module and for
Xadd-in's own tools; and StationX phase 1, the first module, for bridge geometry.

**The module system (2).** A module is a descriptor the host knows at start-up plus an assembly loaded by name at the
first press of its button, so nothing of it loads before (rules L1 to L7, proved by a start-up audit, a source guard and
a spike inside Excel). Each module is a group in a hidden "Module" tab, toggled beside "Repository" through one shared
helper. The host guards every call in three rings; a remote switch row turns a module off without a release and never
grants anything; one pure access policy mirrors the table gate, with every StationX capability Free until tiers are
decided. A signed catalogue and a separate add-in stay open as exits.

**The window shell (3).** One modeless window per module and workbook, owned by the workbook window it came from
(D-S1), built from native controls, sharp on every monitor through a per-monitor context block. The shell owns all
workbook data: it reads the module's tables, writes every edit at once, notices manual edits by events plus a
fingerprint check, undoes the window's own edits but never over a manual change, and carries one findings model whose
fixes are edits, actions or navigation. An edit Excel refuses waits and is retried on the user's next action; every
close path writes it or asks. Drawings are one renderer-neutral scene in local double coordinates, drawn by GDI+.
Interface work stops at intake: 54 elements with their states, waiting for the design profile (#99).

**StationX (4).** Eight visible Excel tables are the project (R1, R2), with the layout version in a cell and no hidden
store; a renamed table is found again by its headers. A pure core (`net48;net8.0`) computes in doubles relative to a
local origin, never extrapolates, and turns every data problem into an issue; an availability graph makes "an Error
blocks only what it feeds" exact (R4). 81 checks in 13 families: S-01 is R13's side-against-offset Error; L-01, a level
that differs from the drawing, is Info and never an error (R14). Results go to two stamped sheets rewritten in place,
so references into them survive (R3). Tests come first: 105 vector cases on three runtimes, both bridges as golden
projects, 13 properties.

**The plan (5).** 31 items for one developer: 146.5 to 209.5 working days with every recommended option (estimate). The
owner sees StationX's numbers in CI after 4.5-6.5 days, the Report and Points sheets of both bridges inside Excel after
27-37.5 days (a walking skeleton), the shell's mock-ups for choice after 90-125 days, and the StationX window editing a
project after 127.5-181 days. The largest lever is D-P2: leaving the drawings out of phase 1 saves 21-30 days.

**What the owner decides (6).** 23 questions, asked one at a time in Arabic in the order the work needs them, starting
with D-P1 (how the bridges' real coordinates enter the repository, before the first piece commits them); 8 defaults the
owner may change.

**What could go wrong (7).** The size of the work; Excel's undo list, which a plain read might clear; shared fate with
Excel; keys reaching a modeless window; the design profile arriving late. Each has a spike or a decision before the
code that depends on it.

**The critique (8).** Both must-fix and all 19 should-fix findings are resolved here; 8.2 says where this document
departs from a proposed fix, and why.

## 2. The module system

### 2.1 What the owner decided, and the shape that follows

The owner's decisions of 2026-12-01: many calculation sheets become optional modules inside Xadd-in that never weigh
down users who do not need them; one host, one module contract, nothing loaded at start-up, per-user enablement
through the data-driven ribbon, size and start-up budgets, a guarded host and a kill switch; a signed module catalogue
and a separate add-in stay open as later exits. A "Module" ribbon tab, hidden by default, is toggled from RateX >
Profile beside "Repository" through one shared helper; each module is a group in it.

Two facts decide the shape (MS 1.1):

1. **Rows never create controls.** A tab, group or button must be declared in the Ribbon Designer before Office loads
   the ribbon; data rows only configure existing controls (`facts-host.md` 1.2;
   `mbiXaddin/Core/Entities/RibbonControlEntity.cs:95-110`; W4, introduction).
2. **Naming a module type in a start-up path loads the module.** Measured on this machine (`facts-host.md` 7.3) and
   extended for this design (`spike-jit2/results.txt`, MS 0.4): an instance field typed with a module type loads its
   assembly as soon as the method naming the holder class is compiled; a static field, an uncalled method's
   signature and an uninvoked delegate do not. Console process only; Excel is confirmed by spike SP-M4.

So a module has two halves:

| Half | Lives in | Known when | Holds |
|---|---|---|---|
| Descriptor | the host: `mbiXaddin/Core/Modules/ModuleCatalog.cs` (new, pure C# 7.3) | at start-up, as static data | id, display name, assembly and entry type names, contract major, designer control names, capabilities with their default minimum tier, release stage, size budget |
| Module | its own assembly (`mbi.stationx.ui` for StationX) | after the first press | `IModule`: identity, initialisation, entry commands, the window content, shutdown |

The id (`"stationx"`) is the one key both halves share; it also keys the switch row, the settings folder, the
unclean-exit marker and telemetry (seam X8). Guard G6 proves the halves agree.

### 2.2 The contract

#### 2.2.1 The descriptor (host side)

A C# catalogue in the host was chosen over attributes read by reflection (reading them loads the assembly), a JSON
manifest read at start-up (start-up I/O and a parser for no gain; its JSON-shaped fields stay the catalogue exit's
format) and rows in `SYS_RIBBON_CONTROLS` (rows cannot create the group) (MS 1.1). The full listing is MS 1.2. The
StationX entry:

| Field | Value |
|---|---|
| `Id`, `DisplayName` | `"stationx"`, `"StationX"` |
| `AssemblyName`, `EntryTypeName` | `"mbi.stationx.ui"`, `"mbi.stationx.ui.StationXModule"` |
| `Assemblies` | `"mbi.stationx.ui"`, `"mbi.stationx.core"`: the module's own DLLs; the start-up audit allows them once the module is activated, and G12 finds them in the package (the owner, #127, 2026-12-09). The entry assembly comes first (#290) |
| `ContractMajor` | 1 |
| `GroupControl`, `Commands` | `"grpStationX"`; one command `"open"` on button `"btnStationX"`, needing capability `"stationx.core"` |
| `Capabilities` | `"stationx.core"`, default minimum tier `LicenseTier.Free` (the host's enum, `mbiXaddin/Core/Licensing/UserProfile.cs:35-41`) |
| `Stage` | `ModuleReleaseStage.Dark` (Developer builds only, the Console group's rule, `mbiXRibbon.cs:125`) |
| `SizeBudgetBytes` | 1,500,000 (default D-M9) |

`ModuleCatalog.OwnsControl(name)` answers for the group and every button (it feeds `HasOwner`, 2.5.5).

#### 2.2.2 The module side (`mbi.platform`, namespace `mbi.platform.modules`)

From MS 1.3, with the comments on `Initialize` and `Shutdown` as #276 decided:

```csharp
namespace mbi.platform.modules
{
    public static class ModuleContract
    {
        public const int Major = 1;
        public const int Minor = 0;
        public static bool IsCompatible(int moduleMajor, int moduleMinor)
            => moduleMajor == Major && moduleMinor <= Minor;
    }

    public sealed class ModuleIdentity
    {
        public ModuleIdentity(string id, string displayName, Version version,
                              int contractMajor, int contractMinor, IReadOnlyList<string> capabilityIds) { ... }
        public string Id { get; }
        public string DisplayName { get; }
        public Version Version { get; }                       // the assembly version (= addinVersion, 2.3)
        public int ContractMajor { get; }
        public int ContractMinor { get; }
        public IReadOnlyList<string> CapabilityIds { get; }   // phase 1: the entry capability only (2.2.5)
    }

    public sealed class WorkbookRef { public string Key { get; } public string DisplayName { get; } }  // opaque: no COM object, no path

    public sealed class EntryContext
    {
        public EntryContext(string commandId, WorkbookRef workbook, IntPtr ownerWindow) { ... }
        public string CommandId { get; }
        public WorkbookRef Workbook { get; }     // behind the window the press came from; null if none
        public IntPtr OwnerWindow { get; }       // that window's handle (3.2.1)
    }

    /// Public, non-abstract, with a public parameterless constructor that does no work.
    public interface IModule
    {
        ModuleIdentity Identity { get; }
        void Initialize(IModuleHost host);       // once per instance, UI thread, inside the guard; a throw marks it Failed
                                                 // and that instance gets no Shutdown, so it undoes its own work before
                                                 // throwing: the next press may build one new instance (2.4.4; #276)
        Task RunEntryAsync(EntryContext context, CancellationToken cancellationToken);
        void Shutdown();                         // once, on an instance whose Initialize returned; must not throw and
                                                 // must not wait (2.6.2)
    }
}
```

Entry commands rather than a fixed `Open()`, so a later button ("Write results") is a new command id and no contract
change; `Initialize` rather than constructor injection, because the host constructs the entry type by name (MS 1.3).

#### 2.2.3 What the host gives a module (`IModuleHost`), as amended

```csharp
namespace mbi.platform.modules
{
    public interface IModuleHost
    {
        IModuleLog Log { get; }                  // piece M1
        IDialogs Dialogs { get; }                // piece M1; Excel-owned (inside the window: IShellContext.Dialogs, window-owned)
        IUiDispatcher Ui { get; }                // piece M1; only for work that touches no shell control (3.3)
        CancellationToken ShutdownToken { get; } // piece M1; cancelled when Excel closes or the module is switched off
        Version HostVersion { get; }             // piece M1
        bool TryGetService<T>(out T service) where T : class;   // piece M1; optional extensions
        IModuleSettings Settings { get; }        // piece SH-1
        IBackgroundRunner Background { get; }    // piece SH-1; the only sanctioned way off the UI thread
        IShell Shell { get; }                    // piece SH-1; module-facing: OpenOrActivate only (3.5.1)
    }

    public interface IModuleLog { void Info(string m); void Warning(string m); void Error(string m, Exception e); }
    public interface IModuleSettings { string Get(string key, string defaultValue); void Set(string key, string value); }
    public interface IUiDispatcher { bool IsUiThread { get; } void Post(Action action); }
    public interface IBackgroundRunner
    {
        Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> work, string operationName, CancellationToken cancellationToken);
    }
}

namespace mbi.platform
{
    /// One dialog interface for the module and the shell (replaces MS's IModuleDialogs and SH's IShellDialogs).
    public interface IDialogs
    {
        void Inform(string title, string message);
        void Warn(string title, string message);
        void Error(string title, string message);
        bool Confirm(string title, string message, string confirmLabel);
    }
}
```

| Service | Host adapter over | Rules it carries |
|---|---|---|
| `Log` | `ILoggerService`, source `Module.<id>` | one source name per file (Log guide `:109-120`); every `LogError` leaves the machine as telemetry (`facts-host.md` 6.3), so messages carry no path, name or cell value; paths through `Paths.SanitizePath()` |
| `Dialogs` | `DialogHelper` (`mbiXaddin/Infrastructure/UI/DialogHelper.cs`), Excel-owned through `GetExcelOwner()` (`:288-299`); the window's instance uses a new overload that takes an owner (3.4.6) | the voice rules of `CommandDialogCopy` (`mbiXaddin/Core/UI/CommandDialogCopy.cs:13-17`); on `main` the helper marshals to the UI context (MS 0.3) |
| `Ui` | the UI `SynchronizationContext` the bootstrapper captures (`facts-ui-build.md` 2.5) | that context is System aware; shell controls are touched only through the shell's dispatcher (3.3) |
| `Settings` | a JSON file `Paths.LocalRoot\Modules\<id>\settings.json`, written atomically as `StorageService` does (`mbiXaddin/Infrastructure/Storage/StorageService.cs:236-274`) | per Windows user and machine (`mbiXaddin/Core/Paths.cs:31-32`); project settings live in the workbook (R1), never here |
| `Background` | `Task.Run` in `try/catch`, cancellation linked to `ShutdownToken`, the result observed | no fire-and-forget, no unobserved fault (2.6.3) |
| `Shell` | a per-module facade over the shell host (3.5.1) | a module can open or activate its own windows, nothing else |

Removed from MS 1.5, with the reason:

- **`IWorkbookGateway Workbooks`** (CR-M1). The shell is the one owner of workbook data: every read and write of a
  module's tables goes through the window's `IWorkbookSession` and `IEditService` (3.6), and result sheets through the
  shell's `IResultSheetWriter`, serialised with the edit queue (3.6.9). A second path would bypass the own-write guard,
  the undo barrier and the pending queue. `WorkbookRef` stays as the opaque type the press and `OpenOrActivate` carry;
  `WorkbookAccess` is replaced by the anchor source's refusals and `WorkbookState` (3.2.2, 3.6.1).
- **`ITheme Theme`**. Modules paint only their canvas, inside the window, so they take the theme from
  `IShellContext.Theme`, whose role names are Oxygen's (3.8). One theme API instead of two settles SH 1.4's request.
- **`IModuleAccess Access`** (CR-O9). In phase 1 the only capability is the entry capability, which the host checks
  before the module runs (2.7). Per-action and per-pane-tab capability ids, and the access interface that answers
  them, arrive with the first capability that is not Free.

#### 2.2.4 The window boundary

The types a module supplies to its window (sections, pane tabs, actions, status items, findings with fixes) are owned
by the shell and specified in 3.5. MS 1.4's `IWindowContent`, `ISection`, `IPaneTab`, `IModuleAction`, `ICheck` and
its `Finding` are superseded by SH's `IShellContentFactory`, `IShellContent`, `SectionDescriptor`, `ActionDescriptor`,
`PaneTabDescriptor`, `StatusItemDescriptor`, `Finding` and `FixCommand` as amended there. "One window per module" in
MS 1.4 is read as "one window per module and workbook", which is owner decision D-S1 (CR-S7).

Checks are calculation, so `mbi.stationx.core` returns plain issues and `mbi.stationx.ui` maps them to findings with
words and fixes (MS 1.4; SH 2.2). The core references nothing of `mbi.platform`.

#### 2.2.5 Capabilities

A capability is a string id owned by one module (`"stationx.core"`), with its default minimum tier in the descriptor,
so the ribbon can lock a button without loading the module. The module lists the ids it will ask about in
`ModuleIdentity.CapabilityIds`; at activation the runtime compares them with the descriptor and answers an undeclared
id `Off`, logged (fail closed). In phase 1 that list is the entry capability alone (CR-O9).

#### 2.2.6 How the contract grows

While every module ships inside Xadd-in's release, members are added to `IModuleHost` as their pieces land (the
listing above says which piece); that is safe because host and module are built together. The contract freezes at 1.x
when the first module ships outside the release train; from then on a minor version only adds optional services
through `TryGetService<T>` and new members on new interfaces, because C# 7.3 on .NET Framework has no default interface
members (CR-O10; MS 5.6).

### 2.3 Packaging

#### 2.3.1 The assemblies and their rules

| Assembly | Project | References | Holds |
|---|---|---|---|
| `mbi.platform` | SDK-style, `net48`, C# 7.3 | BCL, `System.Windows.Forms`, `System.Drawing`, `Accessibility`, `mbi.window.core`, `mbi.project.core`, `mbi.drawing.core`, `mbi.window.pages`; **no Office** | the module contract and runtime (2.2, 2.4, 2.6); the window shell, what paints a drawing, theming contracts, placement, keyboard and threading helpers (section 3) |
| `mbi.project.core` | SDK-style, `net48;net8.0`, C# 7.3 | BCL only | the editing core and the findings, moved out of `mbi.platform` with their namespaces unchanged, so that a project needs no window (#1956, task 1) |
| `mbi.project.file` | SDK-style, `net48;net8.0`, C# 7.3 | BCL, `mbi.project.core` | a project's one `.xlsx` file, read and written with no Excel; which tables are a product's own, the product says (#1956, task 3) |
| `mbi.drawing.core` | SDK-style, `net48;net8.0`, C# 7.3 | BCL, `mbi.project.core`, and `System.Drawing` for its value types only | the drawings' shapes, sheet, picking and PDF writer, moved out of `mbi.platform` with their namespaces unchanged; what paints stays there (#1956, task 11) |
| `mbi.window.pages` | SDK-style, `net48;net8.0`, C# 7.3 | BCL, `mbi.window.core`, `mbi.project.core`, `mbi.drawing.core` | what a product gives a window, as data: its pages and the six kinds of body, with the table's column parts and words moved out of `mbi.platform` (#1956) |
| `mbi.window.web` | SDK-style, `net48;net8.0`, C# 7.3 | BCL, `mbi.window.core`, `mbi.project.core`, `mbi.drawing.core`, `mbi.window.pages` | the web window's messages, and its page as embedded files (#1969) |
| `mbi.stationx.core` | SDK-style, `net48;net8.0`, C# 7.3 | BCL only | the engineering model, geometry, sections and templates, level comparison, StationX's table layout and its migrations, the reader, the checks, the availability graph, the LandXML reader (4.4) |
| `mbi.stationx.ui` | SDK-style, `net48`, C# 7.3 | `mbi.platform`, `mbi.stationx.core` | `StationXModule : IModule`; the window content; mapping the core's layout to the shell's table schemas and its issues to findings; scene building; the result-sheet writer |
| `mbiXaddin` (exists) | legacy VSTO csproj, `net48` | all three as Copy Local `ProjectReference`s, each listed because references are not transitive in .NET Framework (`facts-ui-build.md` 5.4) | the host; under `mbiXaddin/PlatformBridge/` only, the bridge and the Excel layer (2.4.2, 3.1) |

- **`net48;net8.0` for the core**: the add-in needs `net48`, and the `net8.0` test projects can reference the core
  as a project instead of linking files (`facts-ui-build.md` 5.4). StationX's table layout and reader live in the core
  too, because both are pure, decide correctness and are a contract with every saved file (SX 1.2; CR-S7 corrects
  SH 2.2, which put them in the UI assembly with a `net48` or `netstandard2.0` core).
- **`<LangVersion>7.3</LangVersion>`** in every new production project, because the legacy csproj compiles at 7.3 and
  CI never builds it (`facts-ui-build.md` 5.1); tests keep `latest`.
- **`<Version>$(addinVersion)</Version>`**: `Directory.Build.props:40-42` reaches every project, so one release has one
  number; guard G10 extends `tests/Core.Tests/VersionConsistencyTests.cs:62-95`.
- **Folders**: `platform/mbi.platform/`, `modules/stationx/mbi.stationx.core/`, `modules/stationx/mbi.stationx.ui/`;
  tests `tests/Modules.Tests` (`net48`, piece M1), `tests/Platform.Tests` (`net48`, piece SX-W),
  `tests/StationX.Core.Tests` (`net8.0` and `net48`, the latter run x86 and x64; CR-S7 aligns MS 8.1 with SX 8.2),
  `tests/StationX.Ui.Tests` (`net48`). One line each in `mbiXaddin.slnx` (`mbiXaddin.slnx:1-13`). The source guards
  that scan only `mbiXaddin/` are widened to the new folders (`tests/Core.Tests/FakeAsyncGuardTests.cs:135-140`).

Dependency rules, enforced by G7 (reflection over the built assemblies) and G1c (source guard):

| From \ To | BCL | WinForms, Drawing | Office, VSTO | `mbi.platform` | `mbi.stationx.core` | `mbi.stationx.ui` | `mbiXaddin` |
|---|---|---|---|---|---|---|---|
| `mbi.stationx.core` | yes | no | no | no | | no | no |
| `mbi.stationx.ui` | yes | yes | no | yes | yes | | no |
| `mbi.platform` | yes | yes | no | | no | no | no |
| `mbiXaddin` | yes | yes | yes | under `PlatformBridge/` only | packaging; under `PlatformBridge/` only | packaging only; no type named | |

`mbi.project.core` may reference the BCL only. `mbi.platform`, `mbi.window.web` and each module's `ui` may reference it, and `mbiXaddin`
under `PlatformBridge/` only, as `mbi.platform` (#1956, task 1). `mbi.project.file` may reference the BCL and `mbi.project.core`; no
assembly references it yet (#1956, task 3). `mbi.drawing.core` may reference the BCL, `System.Drawing` and
`mbi.project.core`; `mbi.platform`, `mbi.cad`, `mbi.window.web` and each module's `ui` may reference it (#1956, task 11). `mbi.window.pages` may reference the BCL and
the three cores; `mbi.platform`, `mbi.window.web` and each module's `ui` may reference it (#1956). `mbi.window.web` may
reference the BCL, the three cores and `mbi.window.pages`: it writes a product's pages as messages (#1969).

#### 2.3.2 How they ship (question R16)

Answered by Microsoft's documentation and the shipped manifests: a Copy Local reference is published, listed as
`dependencyType="install"` with a per-file digest, and needs no strong name; the release packages the whole publish
folder (`facts-ui-build.md` 5.4-5.6; `release.yml:212-237`). Spike **SP-M1** (1 d, estimate) settles five build points:
a `ProjectReference` output treated like a `HintPath` reference in the legacy VSTO publish; the legacy csproj building
against SDK-style `net48` projects on the self-hosted runner; `nuget restore mbiXaddin.slnx` (`release.yml:132-134`)
restoring them; an assembly the host's IL never names (`mbi.stationx.ui`) still published (inference, unverified);
and, added by CR-O12, the multi-targeted core, where MSBuild must pick the `net48` output for the legacy project and the
manifest must list it. Pass: the three DLLs in `mbiXaddin.dll.manifest` with digests; install, update and uninstall on
a clean profile; purge-then-install (`UpdateService.cs:303-312`) leaves the new version complete; both bitnesses load
the module by name. Fallbacks: the DLLs as `Content` items, as `SQLite.Interop.dll` ships (`mbiXaddin.csproj:269-279`);
if only the fourth point fails, one `NoInlining` host factory names the entry type.

Guard **G12**, a new step in `.github/workflows/release.yml` after publish (CR-S17 adds it to piece M1's scope), fails
the release when a catalogue assembly is missing from the manifest or over its budget (warning at 80 %). Since 2026-12-26
the platform's row only warns, above its budget too: the package's cap is what stops a release, because the download is
the only size a user feels (the owner, #2012). Its check is
`tools/release-g12.ps1`, which CI runs on manifests it builds (`G12Tests`). The package may grow at most 15 % over the
1.0.1.78 release zip's 6,006,604 bytes (MS 2.5); the owner moved the baseline to 1.0.1.89's 6,447,911 bytes, keeping 15 %,
to make room for ACadSharp (#1182). M1 part (b2) reads that growth as the package's budget, so its warning
comes at 12 %: 80 % of the whole limit would be below 1.0.1.78's own package. The owner is asked to confirm that
reading (#179).

A module binds to the package versions the host ships (one default load context, one `mbiXaddin.dll.config`); a new
package or a different version is a host release and an owner decision, and a clash is a trigger for the separate
add-in (MS 2.4). No native code in modules in phases 1 and 2.

### 2.4 Loading

#### 2.4.1 What "nothing loaded at start-up" means

1. At the end of `FinalizeStartup` (`mbiXaddin/Bootstrap/Bootstrapper.cs:618-706`), unless the user has already
   pressed a module control, no assembly whose simple name starts with `mbi.` is loaded.
2. No module type is constructed and no module code runs before that module's first press.
3. Modules add no network call, file read, boot lane or stage to start-up (`facts-host.md` 4.4). The host adds only
   designer declarations, the static catalogue and pure decisions on each state notification; piece M2's switch read
   runs off the UI thread on the registry rebuild that already happens.

#### 2.4.2 Rules that keep the JIT from loading a module early

| # | Rule | Evidence |
|---|---|---|
| L1 | No method that runs at start-up names an `mbi.*` type, not even in a branch never taken | measured, `facts-host.md` 7.3 |
| L2 | No `mbi.*` type is registered in `AddinServices.Initialize` (`mbiXaddin/Bootstrap/AddinServices.cs:52-130`) | measured for `AddSingleton<IFoo, Foo>()` |
| L3 | No host class that loads at start-up has an instance field typed with an `mbi.*` type, or with a type declared under `PlatformBridge/` | measured for the direct case (MS 0.4); the second clause is this design's caution, since the transitive case was not measured |
| L4 | An event handler may name `mbi.*` types in its body; wiring it does not load anything | measured (MS 0.4) |
| **L5** | **Folder rule (CR-M2).** Every host type that names an `mbi.*` type lives under `mbiXaddin/PlatformBridge/`: the static `ModuleBridge` (loader and runtime calls), `ModuleHostAdapter` (implements `IModuleHost` and `IModuleFailureReporter`) and the Excel layer of 3.1. Outside that folder, only `mbiXaddin/UI/Modules/ModuleSession.cs` calls into it, through `ModuleBridge`'s static members, whose signatures name host and BCL types only. `ModuleBridge` has no static field initializer and creates its state lazily | design rule; replaces MS's two-file rule, which could not hold once the Excel layer lives in the host |
| L6 | Bridge entry points carry `[MethodImpl(MethodImplOptions.NoInlining)]` | inlining could carry a reference into a caller (general knowledge, unverified) |
| L7 | Shutdown and the kill switch reach `ModuleBridge` only when `ModuleSession` recorded an activation this session | otherwise closing Excel would load `mbi.platform` to stop nothing |

The rules are proved three ways: G1a, a runtime audit at the end of `FinalizeStartup` that calls a pure
`StartupAudit.Unexpected(loadedNames, activatedIds)` and logs one Error (which reaches telemetry), allowing an activated
module's own assemblies (2.2.1, `Assemblies`) and, once any module is activated, `mbi.platform`; G1c, the source
guard for L1, L2 and L5; and spike SP-M4 inside Excel, 32-bit and 64-bit. MS's child-domain test G1b is dropped: it
runs only the pure host files, whose stray reference the compiler and G1c already catch, and never the ribbon or the
bootstrapper where a real early load would come from (CR-O2).

#### 2.4.3 How the module is loaded

By name from the descriptor: `Type.GetType(entryTypeName + ", " + assemblyName, throwOnError: true)`, then
`Activator.CreateInstance`, then a cast to `IModule`. The assembly sits in the add-in's folder, so probing finds it
with no custom loader (W14, "Locating the Assembly through Probing"; `facts-host.md` 7.3, "byname"), and the host names
no module type. Rejected (MS 3.3): a direct `new StationXModule()` (fallback only; the host would name module types),
`LoadFrom` with `AssemblyResolve` (reserved for the catalogue exit; W2, W12), MEF (loads every assembly to find parts),
a second application domain (every call becomes remoting, W3; a crash still ends the process).

```csharp
namespace mbi.platform.modules
{
    public enum ModuleFailureReason { None, AssemblyMissing, AssemblyInvalid, TypeMissing, NotAModule,
                                      ConstructorFailed, IdentityMismatch, ContractMismatch, InitializeFailed }
    public sealed class ModuleLoadResult { public IModule Module { get; } public ModuleFailureReason Failure { get; }
                                           public string ExceptionType { get; } }   // never the message text
    public interface IModuleLoader { ModuleLoadResult Load(string assemblyName, string entryTypeName); }   // never throws
    public sealed class ProbingPathLoader : IModuleLoader { ... }   // today's loader; the catalogue exit swaps it
}
```

The first press (MS 3.4): `ModuleCommand` (the house command pattern, `mbiXaddin/UI/Commands/AssetCommand.cs:96`,
`:107`) checks the required-update block and the current decision, because a click can race a state change. It
takes no click throttle (the owner, 2026-12-13, #180 row 47). "Blocked" is read in two places: the button's drawing
takes it from the update latch once the latch has seen the notification, and is drawn after `Observe`; a press takes
it from the flag or the latch (as `AssetCommand.cs:123-124`), so the words hold through the install until the update
lands (#180 row 25). Then `ModuleSession.OpenAsync` inside the `SafeExecuteAsync` shape
(`mbiXaddin/mbiXRibbon.cs:1109-1129`); `ModuleBridge` publishes `Loading`; the runtime loads by name, checks `IModule`,
the identity and `ModuleContract.IsCompatible`, builds `ModuleHostAdapter` from services `ModuleBridge` resolves with
`AddinServices.Get<>()` (allowed in static helpers, Startup guide `:897-900`), calls `Initialize` in the guard,
publishes `Ready`, then calls `RunEntryAsync`. Load, initialise and window-shown times are measured with `Stopwatch`
(`.claude/review-profile.md:65-69` at `a7c70a9`) and logged. A second press goes straight to `RunEntryAsync`.

#### 2.4.4 Failures

| What fails | State after | Why that long (CR-O3) | What the user sees |
|---|---|---|---|
| Assembly missing (`FileNotFoundException`) or damaged (`BadImageFormatException`, `FileLoadException`) | `Failed` for the session | the runtime caches a failed bind: "subsequent requests for the assembly are failed immediately" (W14, "Step 2") | the button disabled, its tip naming the fix (restart Excel; reinstall if it persists); one dialog per session |
| Type missing, not an `IModule`, constructor throws | `Failed` for the session | the loaded code cannot change within a session | the same |
| Identity or contract mismatch | `Failed` for the session | the same | the same |
| `Initialize` throws | `Failed`; the next press tries once more with a new instance, then `Failed` for the session | the cause can be transient (a locked settings file) | the same, after the second failure |
| `RunEntryAsync` throws, before or after an `await` | stays `Ready` | an operation failed, not the module | one error dialog for every failed press (the owner, 2026-12-13, #180 row 37) |

Each failure logs one Error with module id, version, reason and exception type; a failed module never blocks another
module or the rest of Xadd-in, since each descriptor has its own runtime.

Module services are never registered in the host's container: the module composes its own objects in
`Initialize(IModuleHost)` (MS 3.6 option a). Two guide rules gain one exception each, in the same pull request as the
code: Startup guide section 10 step 2 and the Conventions checklist line on `AddinServices.Initialize` (module types
are never registered); Startup guide `:897-900` names `ModuleBridge` as the static helper that resolves host services
(MS 3.7).

#### 2.4.5 Start-up and first-open budgets

Default D-M7: no module assembly before the first press (binary, tested by G1a, G1c and SP-M4), and the module work in
each state notification within 2 ms on the owner's machine, logged at Debug in Developer builds and at Warning above
50 ms, as the "Slow menu build" warning does (`mbiXaddin/UI/Commands/RibbonControlService.cs:70-74`); no timing
assertion in CI, whose runners are noisy. "Core Orchestration" (62-84 ms observed) and the phase-0 tile read
(87-334 ms observed) stay within their spread (`facts-host.md` 4.3). Default D-M8: the window visible within 1.5 s
cold and 0.3 s warm, replaced by SP-M4's measurements; the button shows its busy state while loading.

### 2.5 The Module tab

#### 2.5.1 The designer changes

Made in Visual Studio's Ribbon Designer, because the generated method must not be edited by hand
(`mbiXaddin/mbiXRibbon.Designer.cs:31-34`):

| New item | Properties | Pattern at `b3a4b11` |
|---|---|---|
| `tglShowTabModule` (`RibbonToggleButton`) | in `group1` right after `tglShowTabRepository`; `Click` wired to `tglShowTabModule_Click` | `mbiXRibbon.Designer.cs:48`, `:194-196`, `:226-230` |
| `tabModule` (`RibbonTab`) | holds `grpStationX`; `Position = BeforeOfficeId("TabInsert")`; `Visible = false`; added right after `tabRepository` | `:77`, `:428-435`, `:654-655` |
| `grpStationX` (`RibbonGroup`) | holds `btnStationX`; `Visible = false` | `group8`, `:437-441` |
| `btnStationX` (`RibbonButton`) | large, with image; no designer `Click`: the command attaches its own | `btnSyncAssets`, `:343-347`; `AssetCommand.cs:96` |

Labels, tips, icons and the tab's place among the custom tabs are interface items (Part B, 3.15). Two custom tabs
with the same `Position`: their relative order is unverified and checked in SP-M3.

#### 2.5.2 One shared toggle helper

The rule "leave a tab before hiding it" exists twice today, in the country-tab policy (`mbiXRibbon.cs:1024-1026`) and
the Repository handler (`:1303-1304`); a Module handler would be the third copy. The decision becomes one pure type;
the COM writes stay in the ribbon (MS 4.2; the critique found it reproduces `:1303-1313` and `:1024-1030` exactly, K11):

```csharp
// mbiXaddin/Core/UI/OptionalTabRule.cs: pure, linked into UI.Tests.
public static class OptionalTabRule
{
    public static OptionalTabSteps Decide(bool show, bool isVisible, bool activateOnShow)
        => new OptionalTabSteps(leaveFirst: !show && isVisible, newVisible: show, activateAfter: show && activateOnShow);
}

// mbiXRibbon.cs: the only code that writes an optional tab's Visible.
private void SetTabShown(RibbonTab tab, bool show, bool activateOnShow)
{
    var steps = OptionalTabRule.Decide(show, tab.Visible, activateOnShow);
    if (steps.LeaveFirst) ActivateTabSafely(this.tabRateX);
    if (tab.Visible != steps.NewVisible) tab.Visible = steps.NewVisible;
    if (steps.ActivateAfter) ActivateTabSafely(tab);
}
private void ApplyOptionalTabToggle(RibbonToggleButton toggle, RibbonTab tab)
{
    try { SetTabShown(tab, toggle.Checked, activateOnShow: true); }
    catch (COMException ex) when (InteropConstants.IsExcelBusy(ex)) { _logger?.LogWarning($"'{tab.Name}' toggle deferred: Excel busy.", SourceName); }
    catch (Exception ex) { _logger?.LogWarning($"'{tab.Name}' toggle failed: {ex.Message}", SourceName); }
}
private void tglShowTabRepository_Click(object s, RibbonControlEventArgs e) => ApplyOptionalTabToggle(this.tglShowTabRepository, this.tabRepository);
private void tglShowTabModule_Click(object s, RibbonControlEventArgs e)     => ApplyOptionalTabToggle(this.tglShowTabModule, this.tabModule);
// ApplyRegionTabPolicy (:1016-1040) keeps its own choice of WHICH country tab, and writes through
// SetTabShown(tab, show, activateOnShow: false): a country tab is never activated (:1011-1014).
```

Unchanged behaviour: Repository leaves before hiding, follows `Checked` and activates what it shows; country tabs
never activate; nothing is stored, so no toggle is remembered across restarts (`facts-host.md` 2). New: the handlers
are guarded (rule E8).

#### 2.5.3 Office does not display a tab without a visible group

"To display a RibbonTab, there must be at least one visible group" (W16, Remarks). So the toggle follows the groups
(default D-M2): it is visible only while at least one module group is visible, and when the last visible group
disappears while the tab is shown (a switch row arriving on reconnect), the ribbon unchecks the toggle and calls
`SetTabShown(tabModule, false, false)` (`CollapseModuleTabIfEmpty`). W16 also says a custom tab's `Visible` "can be
set at design time, or at run time before the Ribbon is loaded", while the shipped Repository toggle and the country
policy set it after load (W4, "Common tasks"); SP-M3 (2-3 hours) confirms it for the new tab, with `ActivateTab` and
the empty-tab case.

#### 2.5.4 The switch row (enablement without a release)

One row per module in `SYS_RIBBON_CONTROLS`, read by the host itself, never by the ribbon loader (MS 4.4):

| Column | Value | Why |
|---|---|---|
| `ITEM_KEY` | `MODULE_STATIONX` | a key no menu row uses |
| `CONTROL_KEY` | `grpStationX` | inert for the loader: no menu and no registered button has that name |
| `REGION` | `GLOBAL` or ISO codes (`EG,SA`) | matched with the row's own rule (`RibbonControlEntity.cs:402-412`) against the **licence** region (`SecurityContext.cs:47`), not the data-region drop-down |
| `ACTION_CLASS`, `ACTION_TAG` | `Module`, `stationx` | non-empty, so validation passes (`RibbonControlEntity.cs:470-485`); the router never sees the row |
| `IS_ACTIVE` | `0` off; `1` counts only under remote release (D-M3) | |
| `SCREEN_TIP` | optional reason shown on the disabled button, written in English in phase 1 | clamped by `RibbonText.Clamp` (`RibbonButtonView.cs:66-85`); the guard that replaces an Arabic reason comes in phase 2, with #321 (#180 row 52) |

`ModuleSwitchRule.Resolve(rows, licenceRegion)` (pure, `Core/Modules`): no applying row gives `None`; any applying
`IS_ACTIVE = 0` gives `Off` (off always wins: remove-only); an applying `1` with no `0` gives `On`, treated as `None`
unless D-M3 is remote release; before the first registry rebuild, `Unknown`, treated as `None`. `Off` is combined by
AND with the plan gate, so no row grants anything (G2). The reader (`ModuleSwitchReader`, piece M2) subscribes to
`IMetadataRegistry.OnRegistryRebuilt` (background thread, after the offline prime and every sync; `mbiXRibbon.cs:582-586`),
runs its own query because the loader drops off rows, and publishes into `IAddinState`:

```sql
SELECT ITEM_KEY, CONTROL_KEY, REGION, IS_ACTIVE, SCREEN_TIP
FROM [_SYS_RIBBON_CONTROLS] WHERE ITEM_KEY LIKE 'MODULE\_%' ESCAPE '\';
```

Installed builds: an `IS_ACTIVE = 0` row is dropped by their loader (`RibbonControlService.cs:488-489`) and passes
their validation, so it is invisible to them. An `IS_ACTIVE = 1` row is not entirely invisible: their `LoadRegions`
adds its region codes to the data-region drop-down (`RibbonControlService.cs:538-555`). Under default D-M3 no such row
is ever published; remote release would have to use only region codes that data rows already use (CR-O4).

Rows reach users at the next metadata sync, at every online start and reconnect; offline users keep the cached rows
(`facts-host.md` 5.1; `MetadataOrchestrator.cs:315-330`). What "per user" means is decision D-M1.

#### 2.5.5 One owner per control

`ModuleCommand` (host, `mbiXaddin/UI/Commands/ModuleCommand.cs`), one per descriptor, built in `InitializeCommands`
with `ActivatorUtilities.CreateInstance` (the pattern at `mbiXRibbon.cs:222-234`), owns the group's `Visible`, the
button's `Enabled`, `Label`, `ScreenTip`, `SuperTip` through `RibbonButtonApplier` (`AssetCommand.cs:94`) and the click.
It names no `mbi.*` type. Its decision is pure, `ModuleButtonView.From(module, developerBuild, blocked, status,
entryAccess)` (`mbiXaddin/Core/UI/ModuleButtonView.cs`), first match wins:

| # | Condition | Group | Button |
|---|---|---|---|
| 1 | Dark stage and not a Developer build (`LogSinks.cs:50`), unless remote release under D-M3 | hidden | |
| 2 | switch `Off` and D-M4 chose "hide" (not the default) | hidden | |
| 3 | blocked by a required update (`AddinState.cs:335`) | visible | disabled, "update the add-in first" (`RequiredUpdateCopy.ButtonTip`, the words the License, Data and Icons buttons show when the update disables them; the Assets button's own words are #297) |
| 4 | switch `Off` (default D-M4) | visible | disabled; the row's reason or a default |
| 5 | runtime `Failed` and no retry pending | visible | disabled; "restart Excel" |
| 6 | runtime `Loading` | visible | disabled; busy |
| 7 | access `Pending` (a paid capability before the licence lane is ready) | visible | disabled; "checking your plan" |
| 8 | access `Locked` | visible | enabled; a click shows a short dialog of its own: the module's name as the title and `ModuleButtonCopy.Locked` as the text (`mbiXaddin/UI/Commands/ModuleCommand.cs:143-145`); a ribbon button has no plan teaser to call, since the house's teaser is a menu item's lock icon (`RibbonContentBuilder.cs:372-386`); owner's choice, #127, 2026-12-17 |
| 8a | runtime `Failed` with its retry pending | visible | enabled; the retry's own words (`ModuleButtonCopy.RetryPending`) |
| 9 | otherwise | visible | enabled |

Row 5 takes the one `Initialize` retry of 2.4.4 into account: it does not hold while the retry is pending, so the button
stays enabled for the press that retries, unless another row holds, and only the second failure disables it (the owner
kept the retry on 2026-12-09, #274). `ModuleStatus.RetryPending` (2.5.6) carries the fact from `ModuleRuntime.RetryPending`.
Row 8a gives that press its own words (#180 rows 22 and 28).

Owners: the toggle's `Visible` by `ApplyModuleTabPolicy` (new, called from `ApplyStateToControls`); its `Checked` by the
user, reset only by `CollapseModuleTabIfEmpty`; `tabModule.Visible` only by `SetTabShown`; the group and button by
`ModuleCommand`; the button image by `IconService`. Two changes keep this true: `HasOwner` (`mbiXRibbon.cs:738-745`)
gains `|| ModuleCatalog.OwnsControl(item.Name)`, so the required-update release skips the module's controls
(`:788-798`, `:818-824`); and the first-run reduction, which hides every visible group and later restores all of them
(`:341-353`, `:457-458`), skips the Module tab through a pure `ShouldReduceTab(tabName)`. PR #80 (merged) deleted
`BootPresentation.cs` and brought the setup presentation with the same loop, so the decision lives beside that loop's
own pure view: `FirstRunSetupView.ShouldReduceTab` (`mbiXaddin/Core/UI/FirstRunSetupView.cs`, #393; MS 0.3, 4.5).

#### 2.5.6 Module status in the state model

All state goes through `IAddinState` (rule T1), added by the state guide's six steps (rule T3):

```csharp
// mbiXaddin/Core/Modules/ModuleStatus.cs: immutable, host-only.
public enum ModuleRuntimeStatus { NotLoaded, Loading, Ready, Failed, Stopped }
public enum ModuleSwitchState { Unknown, None, On, Off }
public sealed class ModuleStatus
{
    public ModuleRuntimeStatus Runtime { get; }  public string FailureReason { get; }   // "assembly-missing" ...
    public bool RetryPending { get; }            // Failed, and the next press tries once more (2.4.4; #274)
    public ModuleSwitchState Switch { get; }     public string SwitchReason { get; }
    public bool UncleanExit { get; }             // piece M2, the marker of 2.6.4 (renamed from CrashSuspected)
}
// AddinSnapshot: IReadOnlyDictionary<string, ModuleStatus> Modules { get; }
// IAddinState:   void SetModuleStatus(string moduleId, ModuleStatus status);
```

Writers: `ModuleBridge` through `ModuleSession` (runtime), `ModuleSwitchReader` and the marker check (piece M2).
Readers: `ModuleCommand` and `ApplyModuleTabPolicy`.

### 2.6 Safety

#### 2.6.1 Three guard rings

| Ring | Where | Catches | Reports |
|---|---|---|---|
| 1. Host into module | `ModuleRuntime` (`mbi.platform`): constructor, `Initialize`, `RunEntryAsync`, `Shutdown` | anything thrown at once or by the awaited task | one Error per distinct failure (reaches telemetry); a load or initialise failure shows its dialog once per session, then the button's tip carries it; every failed operation shows its dialog (#180 row 37); `Failed` for load and initialise, `Ready` for an operation |
| 2. Shell into module | `ShellGuard` (3.12): actions, view factories, pane tabs, status items, validation, refresh | the same | the failed area shows an in-window error state; Error logged |
| 3. WinForms events inside module controls | `ModuleGuard.Run`/`Fire` around every module event handler (mandatory by G13), plus a host `Application.ThreadException` handler only if spike SP-M5 shows it fires for a modeless form on Excel's loop | a throw from a module control's handler | Error attributed to the module; no modal WinForms dialog |

```csharp
namespace mbi.platform.modules
{
    public sealed class ModuleRuntime          // owns one module's lifecycle; never lets an exception out
    {
        public ModuleRuntime(string moduleId, string assemblyName, string entryTypeName,
                             IModuleLoader loader, IModuleFailureReporter reporter) { ... }
        public ModuleRuntimeState State { get; }  public ModuleFailureReason Failure { get; }
        public event EventHandler StateChanged;
        public bool EnsureReady(Func<IModuleHost> hostFactory);
        public Task<bool> RunEntryAsync(EntryContext context);
        public void Stop(string reasonCode);      // no new calls; windows closed through the shell host; Shutdown in the guard
    }
    public static class ModuleGuard
    {
        public static void Run(IModuleLog log, string operation, Action body) { ... }
        public static void Fire(IModuleLog log, string operation, Func<Task> body) { ... }   // the module's only "async void"
    }
}
```

Why the `ThreadException` handler waits: Xadd-in attaches none today (`facts-host.md` 6.1); "You cannot set the
exception mode after the application has created its first window" (W17), and the add-in creates one early; the
handler would also catch today's task panes and log viewer, so it is a host-wide change and ships only after SP-M5
shows that it fires and what users see without it (MS 5.3).

#### 2.6.2 Shutdown

The ribbon shuts down first, then the services (`mbiXaddin/ThisAddIn.cs:286-310`; `mbiXRibbon.cs:1172-1229`).
`ModuleSession.ShutdownIfActivated()` runs inside the ribbon's shutdown, before any service is disposed: it cancels
each active module's `ShutdownToken`, calls `IShellHost.Shutdown()` (3.2.6), then each module's `Shutdown` inside the
guard. Nothing waits: a synchronous wait with a timeout on Excel's UI thread deadlocks against code that posts back to
it, so "at most 1 s" (MS 5.1) and "bounded time" (SH 3.6) are replaced by what can be built (CR-S8): each `Shutdown`
is timed with `Stopwatch` and logged at Warning above 1 s, module shutdown code must not wait or sleep (guard G13 forbids
`Thread.Sleep(` and `.Wait(` in module projects; `.Result` on a task is a review rule, because a text guard cannot tell a
task from another type), and the host never waits for module background work. Spike SP-M7 checks the order with a window
open.

#### 2.6.3 What cannot be caught

| Fault | Why it escapes | Source | Mitigation |
|---|---|---|---|
| Stack overflow | "You can't catch a `StackOverflowException` object with a `try`/`catch` block" | W19, Remarks | bounded recursion and iteration in the core (a review rule) |
| Native access violation (GDI+ under `System.Drawing`) | not handled by `catch` outside the runtime's memory | W18 | no `unsafe`, no P/Invoke in modules; GDI+ objects disposed; bitmap sizes capped for 32-bit |
| An exception escaping on a thread WinForms did not create | the unhandled-exception event "cannot prevent an application from terminating" | W17, W8; `facts-host.md` 6.1 | modules leave the UI thread only through `IBackgroundRunner`; G13 forbids the other shapes |
| A hang on the UI thread | no exception | | long work off the thread; COM calls are single reads or block writes (3.11) |
| Out of memory in 32-bit Excel | state afterwards unreliable | `facts-ui-build.md` 7 | capped buffers (3.7) |
| `Environment.FailFast` | ends the process | general knowledge | forbidden in module projects (G13) |

The consequence is shared fate: a crash in module code ends Excel and can make Office hard-disable all of Xadd-in (W5).
Only the separate add-in confines that, because each VSTO add-in gets its own application domain (W1).

#### 2.6.4 The unclean-exit marker (CR-S9)

- `Paths.LocalRoot\Modules\<id>\session.marker` holds the Excel process id and start time, **the machine's boot time**
  (now minus `GetTickCount64`, which "Retrieves the number of milliseconds that have elapsed since the system was
  started", W21) and the module version. `ModuleRuntime` writes it when the module becomes `Ready` and deletes it in
  `Stop`.
- Checked off the UI thread during the Stage 0 prime, beside the switch read:
  - the process is alive with the same start time: a second Excel instance, not an exit;
  - the marker's boot time is earlier than the current one (by more than a minute): the machine restarted or lost
    power. The marker is deleted and an Info line logged; no notice. This is the common case on the owner's machine,
    which loses power without warning;
  - otherwise (same boot, process gone, no clean stop): `ModuleStatus.UncleanExit`. Default D-M5: the next press opens
    the module after a one-time notice, worded so that it does not blame the module ("Excel closed unexpectedly while
    StationX was open", draft), offering to keep it off for this session; telemetry `Module_UncleanExit` (id, version).
- What it can and cannot tell: a Task Manager kill and a crash in another add-in still count, so the telemetry count
  is an upper bound on module crashes; the separate-add-in trigger reads it that way (2.8). Whether Windows' fast
  start-up keeps the tick count across a shutdown is unverified; a clean shutdown stops the module first anyway.

#### 2.6.5 The kill switch

- **One story** (CR-S8): the remote switch row only (2.5.4). No local automatic disable: SH 13's sentence "the module
  host may disable it at the next start" is withdrawn.
- **Effect.** After publishing `Off`, the reader posts `ModuleSession.StopIfActivated(id)` to the UI thread (a state
  handler must not change state, rule T1). That calls `ModuleRuntime.Stop("switched-off")`, which calls
  `IShellHost.CloseAll(id, reason)`: for each window the shell first tries to write its pending edits; if any remain
  it asks once, retry or discard (3.2.4, 3.6.4); then it disposes the module's content inside its own guard and closes the
  window. Then the module's `Shutdown` runs inside the guard and the state becomes `Stopped`; no new call reaches the
  module this session; the assembly stays loaded until Excel closes (W3).
- **Nothing typed is lost without a question.** This replaces MS 5.5's "Closing loses no user data", which did not
  hold while edits wait for Excel (CR-S2).
- **It never grants**: `Off` is ANDed with the plan gate (G2). `isRequired` in `version.json` stays the lever for the
  whole add-in.
- Rejected levers (MS 5.5): `isRequired` (locks the whole ribbon), a new authoring sheet (a rebuild, then the guide rule "ship the reader first", `facts-host.md` 8 rule R3), a field
  in the signed licence (kept for per-account grants), a file in `assets_map.json` (no hash, no signature).
- Reach: the next metadata sync, at every online start and reconnect; an offline machine keeps the last value from the
  SQLite cache, so a module switched off stays off offline until a sync (accepted, risk RK14).

#### 2.6.6 Versions and workbook layouts

- **Contract versions.** "There is no version checking for assemblies without strong names" (W14, "Initiating the
  Bind", note under step 4), and none of these assemblies is strong-named, so the contract check is ours: load only
  when `ModuleContract.IsCompatible(...)` holds and the descriptor's major equals `ModuleContract.Major`. For built-in
  modules it passes by construction; it still catches a stale DLL in a development folder (`|vstolocal`,
  `facts-host.md` 7.1). The module version is logged, sent with telemetry and written into the result stamp.
- **Workbook layout versions** (CR-S4). The platform holds no `SchemaGate`: the core of a module cannot see the
  platform, and two deciders already disagreed. Each module owns its gate in its own core; the platform-wide rule is
  only this: a module never writes a workbook whose layout is newer than it knows, reads older layouts through
  migrations in memory, and upgrades only on the user's word (D-M6). StationX's gate is 4.2.6, tested in
  `StationX.Core.Tests` (G11).

#### 2.6.7 Logs and telemetry

Sources `Module.<id>`, `ModuleHost`, `ModuleCmd` (rule E3). Usage events through the existing telemetry service, with
no personal data: `Module_Open` (id), `Module_Ready` (id, version, load ms, initialise ms), `Module_Failed` (id,
version, reason, exception type), `Module_SwitchedOff` (id), `Module_UncleanExit` (id, version). The public build
writes Error and above to its local file; lower lines ride in the 25-entry breadcrumb ring attached to error reports
(`.claude/review-profile.md:59-64` at `a7c70a9`).

### 2.7 Access

One pure host function decides, called from `ModuleCommand` (the ribbon state) and from `ModuleSession` (again at the
press, because a press can race a plan change). The module never reads a tier, a licence status or a switch. It is
Xadd-in's first feature gate (`facts-host.md` 1.4, 3.6).

```csharp
// mbiXaddin/Core/Modules/ModuleAccessPolicy.cs: pure, linked into Core.Tests.
public enum ModuleAccess { Pending, Enabled, Locked, Off }
public static class TierRule { public static bool Meets(LicenseTier tier, LicenseTier required) => (int)tier >= (int)required; }
public static class ModuleAccessPolicy
{
    public static ModuleAccessDecision Decide(LicenseTier minTier, AccessFacts facts)
    {
        if (facts.Switch == ModuleSwitchState.Off)  return new ModuleAccessDecision(ModuleAccess.Off, "switched-off");
        if (minTier == LicenseTier.Free)            return new ModuleAccessDecision(ModuleAccess.Enabled, null);  // Free never locks
        if (!facts.LicenseLaneReady)                return new ModuleAccessDecision(ModuleAccess.Pending, "checking-plan");
        return facts.IsActive && TierRule.Meets(facts.Tier, minTier)
            ? new ModuleAccessDecision(ModuleAccess.Enabled, null)
            : new ModuleAccessDecision(ModuleAccess.Locked, "plan");
    }
}
```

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

It mirrors the table gate's Free branch (`mbiXaddin/Infrastructure/Services/Ingestion/DataIngestionService.cs:152-155`)
and the pinned entitlement `Allows(required) => IsActive && (int)Tier >= (int)required`
(`mbiXaddin/Infrastructure/Services/Ingestion/IngestionResult.cs:89`); the critique checked both (K9). The facts come
from the security kernel (`SecurityContext.cs:60-66`), re-read on every `IAddinState` notification because the kernel
raises no event (`:43-58`). Offline, a paid capability keeps working for the 7-day grace (`facts-host.md` 3.5;
`CachedGrace` is trusted for read access only, `SecurityContext.cs:33-41`). Pending replaces a Locked-then-Enabled
flash while the kernel starts Free and unverified (`SecurityContext.cs:104-105`); the licence lane is marked ready on
every path, so Pending always ends (`AddinState.cs:246`; `facts-host.md` 4.1 step 7). `CanOpenTable` is not reused: it
has no production caller and locks Free when inactive (`facts-host.md` 3.3).

Tiers are deferred to before release (decisions file); every StationX capability is Free until then, so the gate is
tested and locks nothing. When tiers come, they can sit in the catalogue's defaults (a release), a `MIN_TIER` column on
the module row (reader first: DDL, entity, parser and reader in one host release, `SqlBuilderService.cs:435`,
`RibbonControlService.cs:505-532`), or a feature list in the signed licence answer. Like every gate in Xadd-in it runs
on the client, so a patched assembly bypasses it (`facts-host.md` 3.7). Only the switch closes a module's windows; a
plan change re-renders the ribbon and, once capabilities exist inside the window, locks parts in place.

### 2.8 Exits kept open

| # | Seam | Rule | Enforced by |
|---|---|---|---|
| X1 | The core is pure | no interface, Office or platform reference | G7 |
| X2 | Modules see only `mbi.platform` | no `mbiXaddin` or Office reference in modules or the platform | G7 |
| X3 | One descriptor shape | strings, integers and enums, so a signed JSON manifest can carry the same fields | G6, review |
| X4 | Loading behind `IModuleLoader` | `ProbingPathLoader` now, a verified-folder loader later | design |
| X5 | One access policy keyed by capability id | a pure file another add-in can compile in | G2, G3 |
| X6 | Host services behind `IModuleHost` | no host type crosses the contract | G7 |
| X7 | A contract version | `ModuleContract`, growth rule 2.2.6 | G10 |
| X8 | One key everywhere | the module id keys switch, marker, settings and telemetry | design |
| X9 | The workbook is the document, with a visible layout version | projects move between delivery models unchanged | 4.2.6, G11 |
| X10 | Naming rules for a second product | no name, display name or feed URL containing `mbiXaddin` or `mbiX add-in` (`Identity.cs:34`, `:39`; `UpdateService.cs:419-445`, `:447-465` delete registry keys matching those names), and its own folder rather than `Paths.LocalRoot` (one product, one folder; the purge itself deletes no file there, `UpdateService.cs:303-312`, CR-O5) | written rule |

- **Exit A, a signed module catalogue**: a verified-folder loader (signature through the RSA verifier lifted out of
  `LicenseService`, SHA-256, `LoadFrom` with an `AssemblyResolve` handler that hands back the loaded `mbi.platform`,
  W2, W12), descriptors from a signed manifest of the same shape, ribbon presence through reserved hidden groups or a
  dynamic menu (W4), and permanent offline key custody. The contract, runtime, guards, policy, switch, marker and layout
  rules do not change. About 10-15 d after this design's contract and runtime exist (estimate; judge.md 2 put the
  whole signed-plugin cut at 19-23 d). Only under judge.md 7.1 step 4's preconditions.
- **Exit B, a separate add-in**: a new VSTO project with its own release line hosts `mbi.platform` and the module
  unchanged and implements `IModuleHost` itself; the Excel layer under `mbiXaddin/PlatformBridge/` moves into a shared
  assembly (SH option C, D-S7 B), it verifies the licence through a shared kernel, gets its own domain and
  configuration (W1), and Xadd-in hides its own StationX group while it is installed (detection unverified). About
  12-18 d (estimate; judge.md 5 C12 put it at 20-28 d before `mbi.platform` existed). Triggers (judge.md 7.1 step 3):
  sold to people without Xadd-in; a release cadence faster than the host's; a package clash or a payload of tens of
  megabytes; same-boot unclean exits (2.6.4) that point at the module. Its unknowns are spike SP-M8 (D-M10).

### 2.9 Guard tests

Each is written first and watched failing, with the failure kept in the pull request (`tests/TESTING.md:9-33`); every
decision is a pure type and source guards remain only for wiring, each anchored on a full signature with a self-test
(`.claude/review-profile.md:164-179` at `a7c70a9`; `tests/TESTING.md:60-72`). Changes from MS 8.2 are marked in bold.

| Id | Proves | Kind, place | Fails first by |
|---|---|---|---|
| G1a | the start-up audit flags any `mbi.*` assembly loaded before a press and ignores activated modules | pure `StartupAudit`, `Core.Tests`; called at the end of `FinalizeStartup` | an empty-list implementation; then one ignoring activations |
| G1b | **dropped** (CR-O2) | | |
| G1c | **folder rule**: no file outside `mbiXaddin/PlatformBridge/` names an `mbi.*` type or a type declared in that folder, except `ModuleSession.cs` calling `ModuleBridge`; `ThisAddIn.cs`, `Bootstrapper.cs`, `AddinServices.cs` name neither | source guard, `Sync.Tests`, over `mbiXaddin/**/*.cs` scrubbed of comments and literals; self-test on synthetic text | a `using mbi.platform.modules;` in `mbiXRibbon.cs`; a field of a bridge type in the ribbon |
| G2 | the switch never grants | exhaustive pure test of `ModuleAccessPolicy` and `ModuleButtonView` | a policy that lets `On` lift `Locked` |
| G3 | Free never locks, in any licence state | the same | a policy applying `IsActive` to Free |
| G4 | one owner per control | pure: owned names unique across descriptors; guard: `HasOwner` calls `ModuleCatalog.OwnsControl(`; only `ModuleCommand.cs` writes owned controls; `tabModule.Visible =` only in `SetTabShown`; every owned name declared in the designer | a direct `this.grpStationX.Visible = true;` |
| G5 | the toggle rule and the one helper | truth table of `OptionalTabRule` in `UI.Tests`; guard on the two handlers and `ApplyRegionTabPolicy` | a rule that activates on hide; a copied handler |
| G6 | every descriptor resolves by name, implements `IModule`, has the constructor, reports the id, contract major and only declared capability ids | `Modules.Tests` | a misspelt type name |
| G7 | the dependency table of 2.3.1 | `Modules.Tests`, `GetReferencedAssemblies()` | an Office reference added to `mbi.stationx.ui` |
| G8 | host and platform runtime enums agree, and the adapter maps every value (**access enums deferred** with CR-O9) | `Modules.Tests` | a value added to one enum only |
| G9 | the runtime contains failures (each row of 2.4.4, **including the one `Initialize` retry**) and a healthy module in a second runtime still opens | `Modules.Tests` with fake modules | the runtime's `try/catch` removed |
| G10 | versions: `IsCompatible` truth table; every new project maps its version to `$(addinVersion)` | `Modules.Tests`, `Core.Tests` | a higher minor accepted; a literal version |
| G11 | **StationX's own layout gate** (4.2.6) and each migration step against its fixture (no platform `SchemaGate`, CR-S4) | `StationX.Core.Tests` | a gate that writes a newer layout |
| G12 | the package carries every catalogue assembly within budget | step in `release.yml` after publish | a dry run with `mbi.stationx.ui.dll` removed |
| G13 | module code rules: no `new Thread(`, `ThreadPool.QueueUserWorkItem`, `System.Threading.Timer`, `async void` outside `ModuleGuard`, `Environment.FailFast`, `unsafe`, `DllImport`, `extern`, **`Thread.Sleep(`, `.Wait(`** in `platform/` and `modules/`; the async-without-await guard widened | source guards with self-tests | an `async void` handler in a module view |
| G14 | the button precedence of 2.5.5 | pure, table-driven, `UI.Tests` | a view that checks Failed before Blocked |
| G15 | the first-run reduction skips the Module tab | pure `ShouldReduceTab` beside the setup presentation; guard that the loop calls it | the loop without the call |
| G16 | switch rows resolve as 2.5.4 says (piece M2) | `ModuleSwitchRule` truth table in `Core.Tests`; the reader against real SQLite in `SyncDb.Tests` | a reader using the loader's `IS_ACTIVE = 1` query |
| G17 | **the marker tells a second instance, a restart or power loss, and an unclean exit apart** (piece M2) | pure decision plus file tests in temporary folders | a marker check that ignores the boot time |
| G18 | the catalogue is consistent: lowercase unique ids, declared capabilities, `mbi.` assembly names | pure, `Core.Tests` | a duplicate id |

CI discovers every `tests/**/*.csproj` (`.github/workflows/ci.yml:56-77`), and each project must prove it ran tests
(MS 0.3). Whether the hosted `windows-2022` image builds `net48` SDK projects with WinForms is spike SP-M2.

### 2.10 What this section changes in MS

L5 becomes a folder rule; `IWorkbookGateway`, `ITheme` and `IModuleAccess` leave `IModuleHost`; `IModuleDialogs`
becomes the shared `IDialogs`; the window boundary of MS 1.4 is superseded by 3.5; `SchemaGate` leaves the platform;
the marker records the boot time and its event is renamed `Module_UncleanExit`; the kill switch flushes or asks before
closing; shutdown is timed, not bounded; G1b is dropped and G1c, G8, G9, G11, G13, G17 change; `Failed` lasts the
session with one retry for `InitializeFailed`; `StationX.Core.Tests` runs on three runtimes; X10's reason is corrected;
MS's D9 is split (D-M11, D-M12) and seven of MS's questions become defaults (6.2).

## 3. The window shell

One window shell in `mbi.platform`, built once for every module and for Xadd-in's own tools. The shell owns window
behaviour, sidebar and collapse, side pane and tabs, status bar, theme, size and position memory and keyboard access;
a module supplies its sections, pane tabs, actions, status items and checks (the owner, 2026-12-01). StationX is the
first user and the worked example. The concept page (`out/stationx-concept/template.html`, with `data.json`) is an
HTML approximation of the window, not a mock-up: its anatomy (template.html:360-380) is an input, its layout values
are not.

**Part A. Architecture** (3.1 to 3.13)

### 3.1 What binds the shell, and where the Excel code lives

| Source | What it fixes for the shell |
|---|---|
| R1 | inputs live in tables inside the user's workbook; the shell edits workbook tables and has no file of its own |
| R2 | **Replaced on 2 January 2027 ([what replaced it](design-after-26-december.md)): edits move when the user switches between the window and Excel.** It was: no private copy; each edit written to its table at once; tables re-read at once when one changes while the window is open; manual edits through the same checks; sheets not locked; the window's undo for its edits, Excel's for manual ones. Section 3.6 is this ruling built once |
| R3 | result sheets as values with a stamp and an input fingerprint; the shell gives the write path and serialises it with the edits (3.6.9) |
| R4 | calculate what can be calculated; an Error blocks only what it feeds; every finding carries its fix (3.6.8) |
| R5, R7 | no importer, no legacy layout; the two bridges are test data only |
| R11, R13, R14 | polygons with holes in the scene; a blocking Error in the findings model; `Info` for a level difference, never a failure |
| Standing rules | native-first (3.4); lowercase names; generic terms in code and interface; Supabase at the pin, tokens from Oxygen later (3.8) |

**Where the code that talks to Excel lives** is owner decision D-S7, asked again with the cost CR-M2 found:

| Option | What | Cost and consequence |
|---|---|---|
| **A. In the host, under `mbiXaddin/PlatformBridge/` (recommended)** | `mbi.platform` defines the workbook interfaces; the host implements them with Excel interop, beside the helpers it reuses (`WorksheetRenderer`, `ComInterop`, `InteropConstants`) | `mbi.platform` loads with no Excel, which the gallery needs, and builds with `dotnet` on the hosted runner, while interop needs Office installed to build (`COMReference` through `tlbimp`, `mbiXaddin/mbiXaddin.csproj:218-253`; `facts-ui-build.md` 5.1, 5.4). The loading rule becomes the folder rule L5 with its guard G1c (2.4.2): no extra assembly, one folder to audit. The Excel half cannot be unit-tested (the legacy project is unreferenceable by tests, `facts-ui-build.md` 5.4); its pure halves live in `mbi.platform` and are |
| B. A fourth assembly for the Excel layer | a new lowercase name in the owner's set | the host names only the bridge; reusable by a separate add-in; about 1 d more to set up (estimate) and one more assembly to package and audit, for an exit that is not planned |

The pure halves of the Excel layer (header mapping, coercion, row identity and re-keying, fingerprint, diff) are in
`mbi.platform` and unit-tested; only `Locate`, `Read`, `Write`, `InsertRows`, `DeleteRows`, `EnsureTables`,
`ApplyLayoutStep`, `ReplaceBody` and the result-sheet helpers touch COM, following Rule 5 (release in `finally`, one
release per get, `facts-excel.md` 5.1) through `ComInterop.Release` (`mbiXaddin/Infrastructure/Interop/ComInterop.cs:18-47`).

Namespaces, lowercase: `mbi.platform.modules`, `.shell`, `.hosting`, `.editing`, `.validation`, `.drawing`, `.theme`,
`.input`, `.diagnostics`. Rules (SH 2.3): no platform type in a start-up path (L1-L5); C# 7.3 in every new project
(no default interface members, records, `init` or switch expressions); shared packages at the host's versions; no
platform code calls the host directly, everything comes through interfaces it is given, which is what lets the gallery
run the shell with fakes.

### 3.2 The window

#### 3.2.1 One window per module and workbook (D-S1)

> **Changed for RebarX's web window** (the owner approved the design on 2026-12-26, #1956): one window in each host lists the open
> projects, has no owner, and does not belong to a workbook. A press shows the project of the workbook in front, or what the window
> showed last ([4.5 and 4.6](../rebarx/pages/2026-12-25-project-file/README.md)). What follows still holds for StationX, until its own turn, and for
> RebarX's native window, until its button opens the new one.

| | **A. Per module and workbook (recommended)** | B. Per module, following the active workbook | C. One unowned window per module |
|---|---|---|---|
| Owner | the workbook window it was opened from, for its whole life | re-owned at every workbook switch | none (the Log Viewer's model, `LogViewerPanel.cs:1603-1619`) |
| Behaviour | "An owned window is always above its owner in the z-order ... is hidden when its owner is minimized" (Window Features, "Owned Windows") | the same after each re-own | a taskbar button; falls behind Excel |
| Data source | one workbook: one snapshot, one set of events, one undo stack | rebinds at every activation | as A or B |
| Basis | Window Features; task panes "are now attached to a particular workbook's window in SDI" (SDI page; `facts-ui-build.md` 2.4); precedent `TaskPaneManager.cs:5-18`, `:278-317` | contradictory documentation on re-owning (Window Features says it "cannot" be transferred, `SetWindowLongPtr` says `GWLP_HWNDPARENT` "Sets a new owner"; Raymond Chen calls it "not a normal operation"); an MVP workaround for VBA forms (jkp-ads.com, page 2) | none |
| Extra cost | baseline | +2-3 d plus spike risk (estimate) | baseline |

Rules under A (SH 3.1): a window is keyed by (module id, workbook); the workbook key is the session's held `Workbook`
reference, which reference equality identifies within one domain (`facts-excel.md` 2.5), and `FullName` is only for
display (it changes on Save As, so the title refreshes on `WorkbookAfterSave`); a second press activates the existing
window; the anchor is `Application.ActiveWindow` at the press, its `Hwnd` passed as an `int` turned into an `IntPtr`,
safe in 64-bit Excel because only the lower 32 bits of an HWND are significant (`facts-ui-build.md` 2.2). Recorded
limitation: with View > New Window, closing the first window of a workbook destroys the StationX window with it;
reopening is one click and loses nothing.

#### 3.2.2 Creating and showing

1. The ribbon press arrives on Excel's thread in System aware context (Office DPI page, "Custom ribbon
   extensibility"; `facts-ui-build.md` 3.3). The module's "open" command calls `IShell.OpenOrActivate(factory, workbook)`.
2. The host's anchor source resolves the workbook to its window and refuses, with the reason and the way out: no
   workbook; a Protected View window (outside `Workbooks`, `facts-excel.md` 3.3); a legacy shared workbook (cannot hold
   tables, `facts-excel.md` 3.5).
3. An existing window for the key is activated.
4. Inside the DPI context block (3.3): construct `ShellWindow`, let the factory create the content in the same block,
   apply the remembered placement (3.10), `Show(owner)` with the anchor wrapped as an `IWin32Window` (the idea of
   `DialogHelper.cs:53-58`), leave the block. `Form.Show(IWin32Window)` throws if the form is already visible, so the
   owner is set once (`facts-ui-build.md` 2.2).
5. Bind: hold the workbook, subscribe its events (3.6.6), read the tables, validate, render.

`ShellWindow` derives from `Form`, not `FluentDialog`, which is borderless, fades in, closes on Escape and installs a
global low-level mouse hook that buzzes on every click outside it (`mbiXaddin/Infrastructure/UI/FluentDialog.cs:44-57`,
`:256-322`): the model of a modal dialog. The shell has Windows' sizable frame (resize, snap, maximise, system menu,
Alt+Space), no taskbar button (it is owned), no minimise box (it hides with its owner; stage 2 may revisit), and a
minimum size from the regions' minimum widths at the window's DPI.

#### 3.2.3 Activation and focus

- The shell never takes activation by itself; refreshes caused by Excel events never move focus.
- On activation: re-check the tables by fingerprint (3.6.6), retry waiting edits (3.6.4); WinForms restores focus.
- On deactivation: commit an open editor, as Excel commits a cell when focus leaves it.
- No "active" lookups for the shell's own data: the session holds its workbook and every write names workbook and
  sheet. The export path's `ActiveWorkbook` plus `sheet.Activate()` habit (`ExportEngine.cs:1313-1320`,
  `WorksheetRenderer.cs:459-509`) is not reused.
- "Show in sheet" is the one place the shell moves Excel's selection, on the user's request.
- On close the shell activates its owner window explicitly (whether Windows does it for a native owner is unverified,
  SP-S3).

#### 3.2.4 Closing, and edits still waiting for Excel (CR-S2)

The window closes in five ways. Write-through means the tables hold every accepted edit; what can remain is an open
editor and edits Excel refused (3.6.4). Each path now says what happens to them:

| Path | What the shell does |
|---|---|
| The user closes the window | commit the editor; try every waiting edit once; if any is still refused, ask once: retry now, discard, or keep the window open |
| The workbook closes | in `WorkbookBeforeClose`: the workbook's own event "occurs before the user is asked to save changes" when it has changed, and setting `Cancel` to true means "the close operation stops and the workbook is left open" (W20): commit the editor and try every waiting edit; a write accepted there reaches Excel's own save prompt. If an edit is still refused (a locked cell), ask from that handler: keep the workbook open (`Cancel = true`) or discard. Whether a write inside that event is accepted is unverified (SP-S3) |
| The module is switched off | `CloseAll`: try, ask, then dispose the content in the shell's guard (2.6.5) |
| Excel exits | Excel raises `WorkbookBeforeClose` for each open workbook first, so the row above applies. Whatever is still waiting when `IShellHost.Shutdown()` runs is discarded and logged with its count: the one path that loses typed edits without a question, and only when Excel ends without closing its workbooks |
| The shell faults | the window offers Close; waiting edits are offered for retry first while the edit service still works |

Cleanup runs in `OnHandleDestroyed`, which runs whenever the handle dies; whether WinForms raises `FormClosing` when a
native owner destroys the window is unverified (`facts-ui-build.md` 9 Q1; SP-S3). Cleanup: cancel background work,
unsubscribe workbook events, release the held `Workbook` reference once, dispose the content, remove the registry
entry. Placement is saved as it changes, so a power cut loses nothing (3.10).

#### 3.2.5 Several workbooks

One window per workbook that has the module open, each with its own data, events, undo and findings. Each window has
one canvas back buffer, 14.7 MB at 2560 x 1440 and 32 bits per pixel, released while the window is hidden
(`facts-ui-build.md` 3.4); 32-bit Excel on 64-bit Windows has 4 GB with Large Address Aware (`facts-ui-build.md` 7).
A workbook with no StationX tables opens in the empty state with "New project" (4.2.7).

#### 3.2.6 Excel exiting

`ThisAddIn_Shutdown` runs ribbon, then `Bootstrapper.Shutdown`, then the message filter, then the handlers
(`mbiXaddin/ThisAddIn.cs:283-310`). `ModuleSession.ShutdownIfActivated()` (2.6.2) calls `IShellHost.Shutdown()`
first: it closes any remaining window without prompts, logs discarded waiting edits, and never throws. The shell
subscribes to no static `SystemEvents` event, whose handlers must be detached or they leak (SystemEvents, Remarks;
`UserPreferenceChanged`, Remarks).

#### 3.2.7 Keyboard on Excel's message loop

Facts:

- In an add-in, "the main window (the Office window) still owns the message pump, so, all the keystroke messages are
  taken by the host application and not dispatched to the modeless dialog box" (Andrew Whitechapel, "Message Hooks in
  Add-ins", 2009-02-24).
- WinForms finds Office's component manager through the thread's COM message filter. SH left this unverified for
  .NET Framework 4.8; the critique verified it from the IL of `Application+ThreadContext.ComponentManager` in this
  machine's `System.Windows.Forms.dll` 4.0.0.0: `CoRegisterMessageFilter`, `QueryService` with SID
  `000C060B-0000-0000-C000-000000000046`, then `ComponentManagerBroker.GetComponentManager` (a cross-domain broker),
  falling back to its own manager (CR K12).
- Xadd-in replaces the thread's filter at start-up (`mbiXaddin/ThisAddIn.cs:255`) with one that implements only
  `IOleMessageFilter` (`mbiXaddin/Infrastructure/UI/IOleMessageFilter.cs:39`), keeping the previous filter in the field
  `_oldFilter` (`:54`, set by `CoRegisterMessageFilter(..., out _oldFilter)` at `:80`; SH's `:55` and `:77` were wrong,
  CR-O5). If WinForms looks for the manager after that, it does not find Office's.

| Option | What | For | Against |
|---|---|---|---|
| **A. Forward (preferred)** | the host's filter also implements COM `IServiceProvider` and forwards `QueryService` to `_oldFilter` | restores the integration WinForms was built for; one host file; now rests on verified code | whether Office's filter answers in this Excel, and how the cross-domain broker behaves, are unverified |
| B. Route (fallback) | a thread-scoped `WH_GETMESSAGE` hook, installed only while a shell window is active, passes key messages for shell controls through `Control.PreProcessControlMessage` | works whatever the filter does | a hook in Excel's message path ("slows down the whole system slightly", same post) |
| C. Nothing | | | Tab, Enter, Escape, arrows and mnemonics are the core of editing |

The keyboard model (3.9) is written against WinForms' ordinary pre-processing, which A and B both deliver; SP-S1 tests
the Log Viewer as it is, then with A, then with B. B's hook is thread-scoped, unlike `FluentDialog`'s global
`WH_MOUSE_LL` hook (`FluentDialog.cs:268-280`).

### 3.3 DPI

Facts (SH 4.1): Office lets a solution create top-level windows in any awareness mode, while calls from Office arrive
in System aware context and child windows parented to Office windows get no DPI notifications (Office DPI page;
`facts-ui-build.md` 3.3); a window's awareness is the creating thread's, and its window procedure runs in that context;
Per Monitor v2 (Windows 10 1703+) adds notifications for the whole tree and scales the non-client area
(DPI_AWARENESS_CONTEXT page); with the default hosting behaviour a window "cannot create or re-parent child windows with
a different DPI_AWARENESS_CONTEXT" (DPI_HOSTING_BEHAVIOR page); `WM_DPICHANGED` carries "a suggested size and position"
that must be applied with `SetWindowPos` (WM_DPICHANGED page); GDI+ does no DPI scaling and its `Matrix` is single
precision (`facts-ui-build.md` 7); Xadd-in caches one factor per process from the desktop DC
(`mbiXaddin/Infrastructure/UI/DialogTheme.cs:33-43`; `mbiXaddin/Infrastructure/Icon/IconService.cs:141-157`) and does
not scale point-sized fonts by rule (`DialogTheme.cs:77-78`).

New evidence for the choice (CR-S10): the harness study's capture experiment (`harness-study.md` 2.3;
`harness-capture-test/`) found that a form created inside a Per Monitor v2 context block is a Per Monitor v2 window
(awareness 2) in Excel's System aware process, and that WinForms' `DpiAwareness = PerMonitorV2` configuration key
changed neither the thread's nor the window's awareness there. Measured at 96 DPI only.

| Option | What | Verdict |
|---|---|---|
| A. System aware | create the window straight from the press | bitmap-stretched, so blurry, wherever a monitor's scale differs from the system's |
| B. WinForms' own Per Monitor v2 | the configuration key, then WinForms rescales | did not take effect in the experiment above; domain-wide, so it would touch every dialog and pane |
| **C. A context block, scaled by the shell (chosen)** | create the window inside a `PER_MONITOR_AWARE_V2` block; lay out from logical units at the window's DPI; handle `WM_DPICHANGED` | sharp on every monitor; contained in the shell; falls back to A automatically |

Whether to accept A for the first version if C costs more than estimated is D-S2. Rules C imposes (SH 4.3):

1. **Context block at creation**: `using (DpiContext.Enter(DpiAwareness.PerMonitorV2)) { create; show; }`;
   `SetThreadDpiAwarenessContext` returns NULL and changes nothing when the context is invalid (its page, Return
   value), and the block always restores the old context.
2. **One dispatcher.** Any change to shell controls that starts outside the window's own message handling (an Excel
   event, a background result, a timer) goes through `IShellDispatcher.Post`, which is `BeginInvoke` on the shell form,
   so it runs inside the form's window procedure in the form's context. Excel event handlers run System aware, and
   `await` continuations resume through the context Xadd-in creates at start-up from a throw-away control
   (`mbiXaddin/Bootstrap/Bootstrapper.cs:877-890`), probably System aware too (inference; SP-S2). Shell code never
   touches controls directly after an `await`.
3. **Logical units everywhere**: pixels = `round(dip x dpi / 96)` with `dpi` from `GetDpiForWindow`, recomputed on
   every `WM_DPICHANGED`.
4. **Fonts by pixel size**: `pt x dpi / 72` with `GraphicsUnit.Pixel`, cached per (role, DPI).
5. **On `WM_DPICHANGED`**: suspend layout; fonts, row heights, column widths, minimums, splitter and sidebar widths from
   their logical values; `SetWindowPos` to the suggested rectangle; resume; re-render the canvas buffer and icons.
6. **Icons from vectors per DPI**, as `IconService` renders ribbon icons (`IconService.cs:137-141`), at the window's
   DPI; image lists rebuilt per DPI.
7. **No process-wide factor** in shell code (`DialogTheme.Scale` and `IconService`'s factor are not used).
8. **The canvas** converts widths and text sizes from millimetres or DIPs at the window's DPI, never from
   `Graphics.DpiX`.
9. The non-client area is scaled by Windows; native controls get comctl32's scaling, while some WinForms internals may
   stay at system metrics (SP-S6); an owner in Office's other mode is ownership, not parenting, and its z-order and
   activation are unverified (`facts-ui-build.md` 9 Q8); "Optimize for compatibility" is covered by SP-S2.

Fallback: System aware, same layout engine, when the context API is missing (before Windows 10 1607), when Per Monitor
v2 is refused (before 1703), or when a hidden support setting forces it; logged once per session.

### 3.4 Regions (native-first)

Every region is a native control, customised (standing rule 1); the owner-drawn parts are listed in 3.4.7.

| Region | The shell owns | The module supplies | Native control | Precedent in Xadd-in |
|---|---|---|---|---|
| Frame and title | behaviour, title composition | its name, the project title | Windows' frame | `LogViewerPanel.cs:1603-1619` |
| Sidebar | list, groups, current item, counts from findings, collapse, project card, keyboard | sections | `ListView`, details view, groups, owner-drawn items | `LogViewerPanel.cs:908-934`, `:1459-1534` |
| Centre header | title, subtitle, action row and its states | actions, live subtitle | `Label`s, a `FlowLayoutPanel` of `Button`s | `FluentButton.cs:22-121` |
| Centre body | scrolling, building blocks, banners, empty and loading states | the section's content | a scrolling `Panel` | none for an editor |
| Side pane | open, close, width, tabs, caption line | pane tabs | `SplitContainer` and `TabControl` | `SchemaGuidePanel.cs:51-69` |
| Status bar | layout, built-in items, live announcements | status items | `StatusStrip` with `ToolStripStatusLabel`s | `LogViewerPanel.cs:1120-1141` |
| Overlays | confirmations, tooltips, banners | the words | the host's dialog family; native `ToolTip` | `DialogHelper.cs:79-152` |

Layout by docking; one `ListView` for all sections keeps the handle count flat, because USER and GDI handle quotas are
per process and shared with Excel and every add-in (`facts-ui-build.md` 4.1).

#### 3.4.1 Frame and title

Windows draws the frame. The title is composed from the module's name, the project title and the workbook name (the
order is stage 2's). A dark title bar (`DWMWA_USE_IMMERSIVE_DARK_MODE`, Windows 11 build 22000 and later,
`OXYGEN-BLUEPRINT.md` 3.5) comes with the dark appearance, which waits for Oxygen's packs (3.8).

#### 3.4.2 Sidebar

A `ListView` with `ListViewGroup`s and owner-drawn two-line items: Windows draws the group headers (ListView.Groups,
Remarks), items are selectable, keyboard-navigable and exposed to UI Automation; groups need visual styles, which VSTO
turns on (`mbiXaddin/ThisAddIn.Designer.cs:46`); the row height for two lines comes from the image list (SP-S5). Rejected:
a `TreeView` (tree semantics the flat groups lack), an owner-drawn `ListBox` (group headers would be selectable rows).
Collapsed, the panel shows icons only; groups, project card and footer hide; each item's tooltip carries its label and
count. Counts come from the findings model, never from the module (3.6.8). The collapse button is a native `Button`.

#### 3.4.3 Centre header, action buttons and body blocks

- The header shows the section title and either its generic term or a live subtitle; the action row holds one
  `Button` per `ActionDescriptor`: a primary, secondaries, a destructive kind that confirms first, disabled actions
  with their reason as tooltip and accessible description, a running state. "Show drawings" appears only while the
  pane is closed (template.html:313, :616).
- **The button control (CR-S11).** The default is the shared `FluentButton`, with its typed font and radius
  (`FluentButton.cs:41`, `:59`) replaced by token values and its corners and focus ring scaled at the window's DPI: a
  shared-component change made once, for the dialogs and the shell together, and reviewed with pictures through the
  design stages. Where stage 2 prefers the platform's look, a `FlatStyle.System` button. A new painted button would be
  a departure, shown side by side at stage 3, because PR #99 says "a button is `FluentButton`" and its review counts a
  native control redrawn as a Supabase component as a must fix.
- **Body blocks** the shell provides, so every module draws the same way: `TableEditor` (an editable `DataGridView`
  bound to one table snapshot: typed columns, two-line headers with units, tints from findings, waiting-for-Excel
  markers, insert and delete rows, "Show in sheet", virtual mode for large read-only results; no editable grid exists
  today, `DataExplorerPanel.cs:134-178`, `SchemaGuidePanel.cs:154-181`); `Field` (label, term, input, unit, error line,
  waiting marker, inside the one field shell decision D16 allows); `FindingCard` (real `Label`s and `Button`s, so a
  screen reader reaches every word, unlike `ModernDialog`'s painted body, `ModernDialog.cs:181-199`); `Badge`; `Banner`;
  `EmptyState`; `LoadingState`.

#### 3.4.4 Side pane

`SplitContainer.Panel2Collapsed` opens and closes it; each section names the pane tab it opens with, or none, which
closes the pane (template.html:595-602, :626). The splitter is native and keyboard-movable; its position is kept as a
fraction in logical units. Tabs are a native `TabControl` with owner-drawn tab text (design reference D24 option A;
PR #99: "tabs are a themed `TabControl`"); the close control is a native `Button` at the right of the tab row; a
caption line sits under the tabs. Whether the native tab strip's light chrome is acceptable in a dark theme was SH's
D-S6; it is withdrawn from the owner's questions and returns at stage 3 with its pictures (CR-S12).

#### 3.4.5 Status bar

A `StatusStrip`, whose `ToolStripStatusLabel.LiveSetting` makes a label a UI Automation live region (.NET Framework
4.8). Built-in items: the workbook with its state; counts from the findings model (Errors, and StationX's "differs"
information count); background progress with cancel; the write state ("waiting for Excel", with "Retry now"); module
items through `StatusItemDescriptor`. Colours through a `ToolStripProfessionalRenderer` colour table from tokens.

#### 3.4.6 Overlays

Confirmations go through `IDialogs`, implemented by the host with `DialogHelper` and owned by the shell window, so the
dialog sits on the window that asked; `DialogHelper` always takes Excel's handle today (`DialogHelper.cs:283-299`) and
gains an overload that accepts an owner. Tooltips are the native `ToolTip`; banners live in the window, never a toast.

#### 3.4.7 What is owner-drawn

Only the sidebar items (two lines, icon and count in one row), badges, the tab text colours and the canvas. Everything
else is a native control with tokens on the properties it exposes, the boundary decision D16 set
(`XADDIN-DESIGN-REFERENCE.md` D16) and PR #99 repeats.

### 3.5 The module-facing API

C# 7.3, in `mbi.platform`. Descriptors are immutable classes the module builds; views are interfaces the module
implements; services are interfaces the shell implements. The full listing is SH 6; this section gives the amended
host boundary and context, and the changes to the rest.

#### 3.5.1 Host and shell (amended for CR-S8 and CR-M1)

```csharp
namespace mbi.platform.hosting
{
    /// What a module receives as IModuleHost.Shell: a per-module facade. It is not an IShellHost, so no cast reaches
    /// CloseAll or Shutdown, and it checks that factory.ContentId equals its module id.
    public interface IShell
    {
        void OpenOrActivate(IShellContentFactory factory, WorkbookRef workbook);   // UI thread
    }

    /// Host only.
    public interface IShellHost
    {
        IShell ForModule(string moduleId);
        void CloseAll(string moduleId, string reason);   // the switch: try waiting edits, ask, dispose content in the guard
        void Shutdown();                                 // first step of Excel's shutdown; no prompts; never throws
    }

    public interface IShellContentFactory
    {
        string ContentId { get; }                        // equals the module id
        IShellContent Create(IShellContext context);     // UI thread, inside the window's DPI context
    }

    /// Everything the shell needs from the host, given once when the shell host is created.
    public interface IHostServices
    {
        IModuleLog CreateLog(string sourceName);
        IContentHasher Hasher { get; }                   // SHA-256 through HashUtility (Conventions Rule 2)
        IAnchorSource Anchors { get; }                   // WorkbookRef to owner window and session; refuses Protected View and shared
        IShellSettingsStore Settings { get; }            // window.json beside settings.json (3.10)
        ITokenProvider Tokens { get; }                   // 3.8
        IDialogs DialogsFor(IntPtr owner);               // the host's dialog family, owned by that window
    }
}
```

`ShellScope.Application` and `IThemeSignalSource` are left out of phase 1 (CR-S16 d): no phase-1 tool needs an
application-scoped window, and the Office-theme signal has no visible effect until Oxygen's packs exist (3.8). Both
come back as additive members while the contract is not frozen (2.2.6).

#### 3.5.2 What the shell gives a module

```csharp
namespace mbi.platform.shell
{
    public interface IShellContext
    {
        IWorkbookInfo Workbook { get; }      // display name and state flags only; never the session or a COM object
        IEditService Edits { get; }          // the only way to change the module's tables (3.6.4)
        IResultSheets Results { get; }       // the only way to write result sheets (3.6.9)
        IFindingsView Findings { get; }
        IThemeService Theme { get; }
        IShellDispatcher Dispatcher { get; } // post onto the window's own message handling (3.3 rule 2)
        IBackgroundRunner Background { get; }
        IShellNavigation Navigation { get; } // section, entity, pane tab; Select keeps centre, pane and findings in step
        IDialogs Dialogs { get; }            // owned by the window
        IModuleLog Log { get; }
        void Refresh(ShellParts parts);      // re-query title, subtitles, action states, status items, counts
    }
}
```

The change from SH 6.2: SH gave modules `IWorkbookSession`, whose `ITableStore` can write; the context now exposes
only `IWorkbookInfo`, so the edit service and the result writer are the only writers (CR-M1). The session and its
table store are the shell's internals, implemented by the host.

#### 3.5.3 What a module supplies

As SH 6.3 (`IShellContent` with `Info`, `Groups`, `Sections`, `PaneTabs`, `StatusItems`, `Tables`,
`GetProjectTitle()`, `ValidateAsync(snapshot, cancellation)`, `OnModelChanged(change)`; `SectionDescriptor`,
`ISectionView`, `ActionDescriptor`, `PaneTabDescriptor`, `IPaneTabView`, `StatusItemDescriptor`, `ProjectTitle`), with
two changes: `ActionDescriptor` and `PaneTabDescriptor` lose their `capabilityId` parameter until the first non-Free
capability (CR-O9); and the findings' `FixCommand` has three kinds (3.6.8). Lifecycle (SH 6.4): `OpenOrActivate`
creates the window and calls `Create` in the DPI block; the shell reads the descriptors, locates and reads the tables,
validates and shows the first section; other views are created on first use; every model change from either origin
reaches `OnModelChanged` and schedules `ValidateAsync`; closing disposes views, then the content. Every callback runs
on the UI thread in the shell's guard, except `ValidateAsync`, which runs off it on a snapshot with no COM object.

#### 3.5.4 StationX through this API

SX 10.1's proposal supersedes SH 6.5's illustration (CR-O11); both are inputs to stage 2, not a layout:

| Slot | StationX supplies |
|---|---|
| Groups and sections | Inputs: Project (T1), Road axis (T2), Bridge axis (T3), Profile (T4), Road surface (T5), Sections (T6, T7), Placements (T8). Review: Checks, Levels (R14), Points |
| Pane tabs | Plan, Longitudinal section, Cross-section (if drawings are in phase 1, D-P2) |
| Actions | New project (empty state), Write result sheets, Upgrade tables (older layout), Import LandXML (only if D-X2 A). No Calculate: results follow every accepted change (CR-S7; SR-k). No export action in phase 1, and no label names another product (CR-S13; a later export says "DXF", a format) |
| Status items | results up to date, out of date or not written (R-01, R-03); last calculated |
| Tables | the eight layout tables (4.2) |
| Checks | the core's 81 rules mapped to findings (4.5) |

### 3.6 The editing infrastructure

Ruling 2 in one sentence: the workbook tables are the only copy of the inputs; the window shows them, writes each edit
into them at once, notices when anyone else changes them, and checks every change the same way. The shell's view of
the tables is a cache refreshed from them, never a second truth. This section also answers StationX's twelve requests
SR-a to SR-l (SX 1.2); the table at 3.6.10 says where.

#### 3.6.1 Schemas, snapshots and the session

```csharp
namespace mbi.platform.editing
{
    public enum ColumnType { Text, Number, Integer, Boolean, Choice }
    public sealed class ValueProblem { public string RuleId { get; } public string Message { get; } }      // SR-d

    public sealed class ColumnSpec
    {
        public ColumnSpec(string header, ColumnType type, bool required, string unit = null, IReadOnlyList<string> choices = null,
                          string numberFormat = null, Func<CellValue, ValueProblem> check = null) { ... }
        public string Header { get; }                  // matched trimmed and case-insensitively
        public Func<CellValue, ValueProblem> Check { get; }   // null when the value is fine; the module's rule id travels with it
        // Type, Required, Unit (shown in the window, never stored), Choices, NumberFormat (set at creation, SR-b)
    }

    public sealed class TableSchema
    {
        public TableSchema(string tableId, string defaultName, IReadOnlyList<string> keyHeaders,
                           IReadOnlyList<ColumnSpec> columns, TableSheetLayout layout) { ... }
        public string TableId { get; }                 // stable inside the module, e.g. "profile"
        public string DefaultName { get; }             // the Excel table name, e.g. "StationX_Profile"
        public IReadOnlyList<string> KeyHeaders { get; }   // one or more (SR-a); no per-table version (CR-S5)
        public TableSheetLayout Layout { get; }        // sheet name, title line, description line (SR-b; D-X1)
    }

    public struct CellValue { public CellKind Kind { get; } public double Number { get; } public string Text { get; }
                              public bool Boolean { get; } public int ErrorCode { get; } }   // as Value2 gave it; never parsed with a culture

    public sealed class RowSnapshot { public string Key { get; } public int SheetRow { get; } public CellValue this[string header] { get; } }

    public sealed class TableSnapshot
    {
        public string TableId { get; }  public string ExcelName { get; }
        public IReadOnlyList<string> Headers { get; }      // sheet order, extra user columns included
        public IReadOnlyList<RowSnapshot> Rows { get; }
        public IReadOnlyList<TableProblem> Problems { get; }   // missing header, duplicate key, text in a number column ...
        public bool HasFormulas { get; }                   // any formula in the body (SR-l)
        public string Fingerprint { get; }                 // 3.6.6
    }

    public sealed class WorkbookSnapshot { public IReadOnlyDictionary<string, TableSnapshot> Tables { get; }
                                           public string Fingerprint { get; } public long Version { get; } }

    public interface IWorkbookInfo { string DisplayName { get; } WorkbookState State { get; } }   // ReadOnly, AutoSave flags

    /// Shell-internal; implemented by the host's Excel layer; every member asserts Excel's thread.
    public interface IWorkbookSession : IWorkbookInfo
    {
        ITableStore Tables { get; }
        IResultSheetWriter ResultSheets { get; }   // used only by the shell's IResultSheets (3.6.9)
        event EventHandler<ChangeSignal> Changed;   // a signal, never its details
    }

    public interface ITableStore
    {
        TableLocation Locate(TableSchema schema);                      // by name, then by header signature (SR-g)
        TableSnapshot Read(TableSchema schema);                        // one header read, one body read, one formula flag
        WriteResult Write(TableSchema schema, IReadOnlyList<CellWrite> writes);    // with the proof of 3.6.4
        WriteResult InsertRows(TableSchema schema, int position, IReadOnlyList<IReadOnlyDictionary<string, CellValue>> rows);
        WriteResult DeleteRows(TableSchema schema, IReadOnlyList<string> keys);
        WriteResult ReplaceBody(TableSchema schema, IReadOnlyList<IReadOnlyDictionary<string, CellValue>> rows);  // SR-i
        CreateResult EnsureTables(IReadOnlyList<TableSchema> schemas);  // formats, titles, a sheet per table as the layout says (SR-b)
        WriteResult ApplyLayoutStep(LayoutStep step);                  // add a column with a default, rename a header, add a table; idempotent (SR-h)
    }

    public enum WriteOutcome { Written, Busy, Locked, Conflict, Missing, Failed }
}
```

#### 3.6.2 Finding a table (CR-S5, SR-g)

1. By its exact name.
2. By its header signature: every table in the workbook whose header row holds all the schema's required headers is
   a candidate. One candidate gives the fix "Rename table 'Table3' to StationX_Profile"; several give one fix per
   candidate; none gives "Restore the table" (an empty table with its headers). A copy beside a table that has the
   right name is reported, never chosen (StationX's T-08; K14).

There is no hidden marker. SH's `ListObject.Comment` marker (`stationx:<tableId>;v=<version>`) is dropped: it repeated
the layout version on every table, so after an upgrade or a copied table the two versions disagreed (CR-S5); the
Document Inspector removes it (`facts-excel.md` 4.5); and with the header signature its loss costs nothing (SX 2.7). The
layout version lives only in the module's visible cell (StationX: T1). A table renamed and given new headers at once
falls through to "choose the table".

#### 3.6.3 Reading

One `HeaderRowRange.Value2`, one `DataBodyRange.Value2` and one `DataBodyRange.HasFormula` read per table, on Excel's
thread, into a snapshot that holds no COM object (`facts-excel.md` 1.5). Then, in pure code: headers matched trimmed and
case-insensitive, a missing header a finding, never a guess (an error for a required or key column; for an optional one,
a warning that names it, its cells read as empty, #339), extra columns kept and never touched; numbers as `double`
(Value2 page, Remarks), text in a number column a finding and never parsed with the thread's culture (`facts-excel.md`
3.8), an error cell a finding; the shapes `Value2` returns (a scalar, a 1-based array, `null`) normalised in one place,
unverified until the Excel spike (`facts-excel.md` 7.2 Q8). Rows are identified by their key, never by position, because
sorting and inserting move them (`facts-excel.md` 2.3); a missing or duplicate key is a finding, and rows that share a
key are addressed by key and sheet row together until it is resolved.

#### 3.6.4 Writing every edit at once

```csharp
namespace mbi.platform.editing
{
    public interface IEditService
    {
        WorkbookSnapshot Current { get; }
        EditTicket Submit(EditBatch batch);            // returns at once: Written, Waiting or Refused, with the reason
        bool CanUndo { get; }  bool CanRedo { get; }  EditTicket Undo();  EditTicket Redo();
        IReadOnlyList<PendingEdit> Pending { get; }    // edits Excel has not accepted yet
        int RetryPending();                            // tries each once now; returns how many still wait
        void DiscardPending();
        event EventHandler<ModelChange> ModelChanged;  // Origin: Window, Manual, Remote, Reload; Rekeyed list (3.6.5)
    }
    public sealed class EditBatch                      // one user gesture: one undo step
    {
        public EditBatch(string description) { ... }
        public EditBatch Set(string tableId, string rowKey, string header, CellValue value) { ... }
        public EditBatch InsertRow(string tableId, int position, IReadOnlyDictionary<string, CellValue> values) { ... }
        public EditBatch DeleteRow(string tableId, string rowKey) { ... }
    }
}
```

One committed edit (a field or cell, a paste, a fix, an undo or redo):

1. **Value rules first** (stage 1, 3.6.8), the same function the read path uses; a failing value keeps the editor open
   with its message and nothing is written.
2. **Expect the write** (the own-write guard, 3.6.6).
3. **Prove and write** through `ITableStore` on Excel's thread. The proof: the row's key is still at the sheet row the
   snapshot saw, and the edited cells still hold the snapshot's values (SR-e). If the key moved (a sort), re-read once
   and retry; if a cell changed (a manual edit inside the debounce), do not overwrite it: re-read and report a conflict.
   Values are written as `double`, text or empty, one `Value2` assignment per contiguous block; number formats are set
   once at creation (636 values took 2 ms, their formats 118 ms, `facts-excel.md` 1.5).
4. **Written**: update the snapshot, push the undo step, recompute the fingerprint, raise `ModelChanged` (Window),
   schedule validation.
5. **Not written**:
   - **Busy** (Excel refusing object-model calls, for example while a cell is being edited, with the HRESULTs
     `mbiXaddin/Infrastructure/Interop/InteropConstants.cs:30-58` recognises; no call site retries today,
     `facts-excel.md` 5.3): the edit waits, its cell is marked, the status bar says "waiting for Excel" with "Retry
     now". **No timer (CR-S3).** Waiting edits are tried again at the window's next activation, at the user's next
     committed edit, on "Retry now", and in the close paths of 3.2.4. These are re-submissions driven by the user, not a
     retry loop around a COM call, so they add no second retry layer to the one `MessageFilter` owns
     (`.claude/review-profile.md` section 2 at `a7c70a9`), and nothing ever sleeps on the UI thread.
   - **Locked** (a locked cell on a protected sheet; HRESULT probably `0x800A03EC`, unverified, `facts-excel.md` 3.6): a
     finding with "Unprotect sheet" when the sheet has no password (the attempt `WorksheetRenderer.cs:228-230` makes);
     the edit waits until then or until discarded.
   - **Conflict or missing**: re-read, then a conflict finding.
   - **Read-only file**: the write succeeds in memory and is lost on close unless saved under another name
     (`facts-excel.md` 3.4, inference); the window shows its standing notice (D-S4).
6. **Order**: writes apply in commit order; a newer edit to a waiting cell replaces it.

The shell never turns `EnableEvents` off for input edits: it belongs to the whole application and silences every
other add-in and macro (`facts-excel.md` 2.5). Spike question **SP-S9** (run in the Excel spike): does
`MessageFilter.RetryRejectedCall` see an in-process call refused with `0x800AC472`? An in-process call is not
marshalled, so probably not (inference); if it does, a refused write can block the UI thread for up to 3 s inside the
filter (`IOleMessageFilter.cs:111-132`), and the store must check Excel's readiness before writing.

#### 3.6.5 When the user edits a key (CR-S1)

In four of StationX's tables the key is the value users change most (a PVI's station, a crossfall row's station, an
offset row's station, a placement's name). A key edit keeps the row's identity:

- **From the window**: stage 1 refuses a key that would duplicate another row's key, with its message. Otherwise the
  write goes through, the snapshot re-keys the row (old key to new), the undo step records both keys and addresses the
  row by the key it has now, and `ModelChange.Rekeyed` lists each (old, new) pair, so selection, an open editor and
  every finding's subjects are re-pointed instead of flashing away.
- **By hand in the sheet**: the diff matches rows by key first, then pairs each vanished key with a new key found at
  the same sheet row as a re-key; only what is left are deletes and inserts. A manual duplicate becomes a finding (it
  is already in the table).
- Accepted residue: a sort and a key edit made between two reads show as a delete and an insert. The data stays right;
  the selection is lost.

#### 3.6.6 Noticing manual edits

An event is only a trigger; a re-read compared with the snapshot is the guarantee (`facts-excel.md` risk R2).

| Trigger | Why |
|---|---|
| `Workbook.SheetChange` of the session's workbook | the main signal (`facts-excel.md` 2.2); per workbook, so a workbook without the module costs nothing |
| `Workbook.AfterRemoteChange` | the only signal for a co-author's edit; it carries no range |
| `SheetBeforeDelete`, `NewSheet` | a table's sheet deleted or copied: locate again |
| Window activation | a fingerprint check catches what raised nothing: sort and filter (unverified), the resize handle, renames, writes made with events off (`facts-excel.md` 2.3) |
| Window open | the full read, which shows changes made while the window was closed or on another machine (`facts-excel.md` 2.4) |

Pipeline: (1) a minimal handler on Excel's thread consumes expected own writes and otherwise marks the tables on that
sheet dirty and arms a debounce; (2) about 150 ms later (estimate) it re-reads the dirty tables and diffs by key,
re-keys included; a formatting-only change ends there; otherwise it raises `ModelChanged` (Manual), schedules
validation and refreshes the views, keeping the user's selection, focus and typed text; (3) a manual change to a cell
that an undo step would restore is noted, so that undo refuses rather than overwrites it.

**Own-write guard**: each write first records its expected effect (table, key, header, value); the handler consumes
matching changes. This works whether `SheetChange` arrives inside the `Value2` assignment or after it (unverified,
`facts-excel.md` 7.2 Q4; K13) and leaves `EnableEvents` alone. Expected writes expire after a few seconds.
*Built otherwise (SH-2 t6, #805; lane call on #137):* SP-E2 (#130) showed that `SheetChange` arrives inside the `Value2`
assignment. So the handler only marks the table (`EditService.MarkChanged`). The debounced read
(`EditService.ReadChanged`) compares the read with the snapshot, which already holds the window's write, and raises
nothing for it. There is no ledger of expected writes, and nothing expires. SH-4 builds no ledger.

**Fingerprint (SR-f adopted)**: per table, the table id, the headers the schema knows in schema order (a user's own
columns left out), the rows sorted by key, each value as a type tag plus, for a number, the IEEE 754 binary64 bit
pattern in hexadecimal with -0 turned into +0, and for text its characters escaped; SHA-256 through
`HashUtility.Sha256Hex` (`mbiXaddin/Core/HashUtility.cs:24-33`) behind `IContentHasher` (Conventions Rule 2). The
workbook fingerprint hashes the table fingerprints in table id order. Bits need no formatting, so the fingerprint cannot
depend on culture, on the .NET Framework's G15 default or on "R" failing to round-trip in 64-bit processes
(`facts-excel.md` 2.4); G17 with the invariant culture stays the rule wherever a number must be read by a person. The
layout version is a cell of the module's tables, so the fingerprint covers it. A sort, a column move or a user's extra
column changes nothing; any value moved by one unit in the last place changes it.

**Held reference**: the session holds one `Workbook` reference for its events for the window's whole life, released
once at cleanup; a collected or doubly released RCW would stop the events silently (`facts-excel.md` 2.5, risk R10).

#### 3.6.7 Undo and redo

- One `EditBatch` is one step; it keeps the before and after value of every cell it touched (the whole row for a
  delete, both keys for a re-key). Undo writes the before values through the same path, at once, waiting when Excel is
  busy; redo writes the after values.
- **No silent overwrite**: before undoing, the shell checks that the cells still hold the step's after values; if a
  manual edit changed one, undo is refused with a notice. This is R2's split: the window undoes its own edits, Excel
  undoes manual ones.
- Depth 100, Excel's own default (`facts-excel.md` 3.1); not persisted (no private copy). Ctrl+Z, Ctrl+Y and
  Ctrl+Shift+Z act on the window's stack when focus is not inside an open text editor.
- Structural actions (rename or restore a table, upgrade the layout, finish creating a project, unprotect a sheet,
  import) are not undoable in the window except the import's single restore step (4.7); their confirmation says so.
- **The known cost**: every write through the object model clears Excel's own undo stack (Microsoft for VBA; reported
  for interop; `facts-excel.md` 3.1). How users meet it is D-S5. Whether a plain read clears it too is the Excel spike's
  first question (`facts-excel.md` 7.2 Q2): if it does, the re-read after every manual edit would take Ctrl+Z from
  every manual edit while a window is open, and D-S5 is asked again with that fact (risk RK4). Whether a VSTO add-in can
  add its own entry to Excel's undo list through `Application.OnUndo` is unverified (Q3).

#### 3.6.8 One validation pipeline and one findings model

| Stage | Where | On a window edit | On a manual edit |
|---|---|---|---|
| 1. Value rules: type, required, choice, `ColumnSpec.Check` (returning the module's rule id, SR-d) | pure, UI thread, microseconds | blocks the write; the editor shows the message | a finding on that cell, with the same rule id |
| 2. Model rules: the module's checks over the whole snapshot | `IShellContent.ValidateAsync`, off the UI thread, on a snapshot with no COM object | after the write is accepted | after the re-read |

Any accepted change schedules stage 2 after a short debounce; a newer change cancels the run in progress; a result
whose fingerprint is no longer current is dropped. The output is an immutable `FindingSet`, compared with the previous
one by each finding's key (rule id and subjects, re-pointed on a re-key), so the views keep what the user selected,
typed or focused. `Finding` is SH 7.6's (rule id, severity `Error`, `Warning` or `Info`, title, detail, section,
subjects as `EntityRef`s, fixes, `Blocks`), with three kinds of fix (CR-S6, SR-c):

```csharp
namespace mbi.platform.validation
{
    public enum FixKind { Edit, Action, Navigate }

    public sealed class FixCommand
    {
        public static FixCommand Edit(string label, bool isPrimary, Func<WorkbookSnapshot, EditBatch> build) { ... }
        public static FixCommand Action(string label, bool isPrimary, string actionId,
                                        IReadOnlyDictionary<string, string> arguments) { ... }
        public static FixCommand Navigate(string label, bool isPrimary, EntityRef target) { ... }
        public FixKind Kind { get; }  public string Label { get; }  public bool IsPrimary { get; }
        // Edit: Build; Action: ActionId, Arguments; Navigate: Target
    }
}
```

An `Edit` fix is submitted like any edit: written at once, one undo step, waiting when Excel is busy. An `Action` fix
runs a module action through the action plumbing, with its confirmation; it joins the undo stack only when the action
submits edit batches (renumbering, converting formulas to values), and a structural action says in its confirmation
that it cannot be undone in the window. A `Navigate` fix goes to a cell or field and changes nothing. One model, shown
in several places, never copied: the sidebar's counts, the review section's finding cards with the passed count, row
tints and badges in tables, highlighted shapes in drawings, and the status bar's counts, announced politely.

A missing optional column (`table.missing-optional-header`, 3.6.3) is a `Warning`: the read goes on, and that column's
cells read as empty (#339).

#### 3.6.9 Result sheets (CR-M1, SR-j)

Result sheets are written only through `IShellContext.Results`, which the shell implements on top of the host's
writer:

```csharp
namespace mbi.platform.editing
{
    public interface IResultSheets
    {
        /// UI thread. Tries waiting edits first and refuses while any still waits ("N edits are waiting for Excel");
        /// refuses unless inputFingerprint equals Edits.Current.Fingerprint (the results describe what the tables hold
        /// now); then writes every sheet in one run and reads the values back for the output fingerprint.
        ResultWriteOutcome Write(ResultSheetSet sheets, string inputFingerprint);
        ResultSheetState Inspect(string sheetName);    // exists, stamp readable, stamp values, owned or a user's sheet
    }
}
```

Because the edit service also writes only on the UI thread, no input edit can interleave with a result write, and the
stamped input fingerprint always describes the inputs the tables hold. The host's writer (under `PlatformBridge/`)
follows the facts the old export path does not (SH 7.7; `facts-excel.md` 6.1-6.5): find a sheet by name and stamp;
never overwrite a sheet without a readable stamp (the results go to a new name instead); rewrite in place, resizing each
table and overwriting its body in blocks (`WorksheetRenderer.cs:299-343`), never delete and re-add a sheet (it breaks
every formula pointing into it) nor clear it with `ClearSheet` (it deletes every table on it, `facts-excel.md` 6.3);
page setup between `PrintCommunication = False` and `True` (`facts-excel.md` 6.4); the stamp as literal text, since the
footer codes `&D` and `&T` print the print time; never `Activate` or `Select` (`WorksheetRenderer.cs:459-509` does both
today). The write runs inside the renderer's fast-write scope (`WorksheetRenderer.cs:58-98`), which turns `EnableEvents`
off for the whole application until disposed (`:58-63`); that is accepted for this one bounded bulk write on sheets the
module owns, never for an input edit (K10). Before the shell's editing session exists, StationX's walking skeleton (piece SX-W)
reaches the same host reader and writer through `IModuleHost.TryGetService<T>`, in Developer builds only; piece SX-5
moves it onto `IShellContext.Results` and removes that path, and piece SX-6 replaces its developer command with the
window's Write action, so one reader and one writer remain.

#### 3.6.10 StationX's requests, resolved

| Id | Request (SX 1.2) | Resolution |
|---|---|---|
| SR-a | keys of several columns | `TableSchema.KeyHeaders` (3.6.1) |
| SR-b | number formats, title lines, a sheet per table at creation | `ColumnSpec.NumberFormat`, `TableSheetLayout`, `EnsureTables` (3.6.1); the layout itself is D-X1 |
| SR-c | fixes that run an action or navigate | `FixKind.Action`, `FixKind.Navigate` (3.6.8) |
| SR-d | a value check that returns a rule id | `ValueProblem` (3.6.1) |
| SR-e | the proof also compares the edited cells' values | step 3 of 3.6.4 |
| SR-f | the fingerprint from the exact bits | adopted (3.6.6) |
| SR-g | the header-signature locator | adopted, and the marker dropped (3.6.2) |
| SR-h | physical layout steps | `ApplyLayoutStep`, idempotent (3.6.1) |
| SR-i | replacing a table body in one block | `ReplaceBody` (3.6.1) |
| SR-j | result-sheet helpers | `IResultSheets` over the host's writer (3.6.9) |
| SR-k | no "Calculate" action | adopted (3.5.4) |
| SR-l | a formula flag on the snapshot | `TableSnapshot.HasFormulas` (3.6.1) |

### 3.7 The drawing host

The owner's decision: built-in GDI+ over one renderer-neutral scene for screen, print and later DXF, with coordinates
relative to a local origin in double precision before drawing. Xadd-in has no canvas today (`facts-ui-build.md` 4.1);
GDI+ painting is a house skill (`LogViewerPanel.cs:122-175`, `FluentButton.cs:79-121`). Whether the drawings are in
phase 1 at all is D-P2 (CR-S15); until it is answered, the drawing host is its own pieces behind the editing pieces,
with printing separable (5).

- **The scene** (`mbi.platform.drawing`; SH 8.1 has the listing): `Point2` in double; `StrokeStyle` naming a colour
  role, a line kind and a width in device, paper or world units; primitives `Polyline`, `Polygon` (outer loop and
  holes, R11), `Arc`, `Marker`, `Label`, `Symbol` (north arrow, scale bar), each with an `EntityRef` and world bounds;
  `Layer` with a hit priority; `Scene(localOrigin, layers, verticalExaggeration, version)`, whose version is the input
  fingerprint it was built from. Grid coordinates near 2.7 million metres lose up to 0.125 m as 32-bit floats
  (`facts-ui-build.md` 7), so the module subtracts the local origin in double when it builds the scene, as the concept
  page does (template.html:646-647); floats appear only as final device coordinates. Scenes are built off the UI thread
  as plain data and cached by fingerprint.
- **Colours by role, never by value.** The drawing roles the concept uses (alignment, structure, pier, footing, grid
  minor and major, muted annotation, conflict, differs: template.html:33-40) are not among Oxygen v0.1's 47 colour
  roles (`OXYGEN-BLUEPRINT.md` 3.2); by Oxygen's rule a role enters when a product consumes it, so StationX's drawing
  piece raises them as an Oxygen need.
- **The view transform** is double throughout (`ViewTransform`: scale, vertical exaggeration, centre, device size,
  DPI; `ToDevice` is the only place a float appears). GDI+'s `Graphics.Transform` never carries grid coordinates,
  because `Matrix` elements are single precision (Matrix.Elements; `facts-ui-build.md` 7). Culling and clipping happen
  in world space before conversion, so device coordinates stay small at any zoom.
- **Interaction**: zoom about the cursor, pan, fit to extents; hit-testing in world coordinates with a tolerance of a
  few device pixels turned into metres, candidates by bounds then exact distance, a linear scan for phase-1 scenes of a
  few thousand primitives (estimate); selection is one `EntityRef` shared with the table row and the findings through
  `IShellNavigation.Select`; keyboard selection moves through selectable entities.
- **Rendering**: `DrawingCanvas : Control` with `OptimizedDoubleBuffer` and `AllPaintingInWmPaint`; one window-sized back
  buffer reused and released while hidden; static layers cached per (scene version, view, theme, DPI); labels drawn
  with `Graphics.DrawString` because they rotate with the alignment, a recorded exception to decision D9's single
  `TextRenderer` path; a failure draws a placeholder and is logged once per scene version; parts blocked by an Error are
  drawn as the module builds them (the concept dashes the two candidate positions of point 38, template.html:752-757).
- **Printing** (only if D-P2 B; otherwise later): `PrintDocument` with the native page setup and preview; the printer's
  `Graphics` measures in `GraphicsUnit.Display`, "1/100 inch for printers" (GraphicsUnit, Fields), and `MarginBounds`
  in hundredths of an inch (PrintPageEventArgs.MarginBounds); a paper transform at a chosen scale in double; a light
  print palette whatever the screen theme; the title block's stamp as literal text; one page per drawing.
- **DXF later** walks the same scene (layers, roles to colours and line types through an export map, the local origin
  added back in double); a library comes in only then; Arabic text in drawings waits for phase 3 (decisions file).

### 3.8 Theming

```csharp
namespace mbi.platform.theme
{
    public enum ThemeAppearance { Light, Dark }
    public sealed class ThemeTokens                    // one complete, immutable pack (OXYGEN-BLUEPRINT.md 3.1)
    {
        public string PackId { get; }                  // "interim.dialogtheme" until Oxygen lands; then e.g. "supabase.light"
        public ThemeAppearance Appearance { get; }
        public Color ColorOf(string role) { ... }      // Oxygen's contract names: "background", "muted-foreground" ...
        public float FontPoints(string typeRole) { ... }   public bool FontSemibold(string typeRole) { ... }
        public double Dip(string sizeRole) { ... }
    }
    public interface ITokenProvider { ThemeTokens Get(ThemeAppearance a); IReadOnlyList<ThemeAppearance> Offered { get; } }  // host
    public interface IThemeService { ThemeTokens Current { get; } event EventHandler ThemeChanged; }                        // shell
}
```

- The shape is Oxygen's: one current pack, a change event, "build and validate the new pack, then swap"
  (`OXYGEN-BLUEPRINT.md` 3.5). Role names are Oxygen's, which are Supabase's semantic names (`OXYGEN-BLUEPRINT.md` 3.2);
  components ask for roles, never a value or a pack id. The pack id is data, not an identifier, so naming a Supabase
  pack does not break standing rule 3 (K1).
- **Interim provider** until Oxygen's generated C# exists: the host reads `DialogTheme`'s own fields at run time, so no
  value is typed twice; light only. `background` and `card` from `Surface` (`DialogTheme.cs:50`); `muted` from
  `FieldFill` (`:62`); `border` from `HairLine` (`:52`); `input` from `FieldBorder` (`:61`); `foreground`,
  `muted-foreground`, `tertiary-foreground` from `Body`, `Label`, `TextMuted` (`:56-58`); `primary` from
  `AccentPrimary` (`:117`, the Excel host accent); `warning`, `destructive`, `info` from `AccentWarn`, `AccentError`,
  `AccentQuestion` (`:118-120`); type roles from `FontTitle` to `FontSection` (`:89-101`); button height, width and
  spacing from `:104-106`. It is scaffolding, retired when Oxygen lands. Known tension: design reference D6 puts
  Supabase's brand roles on every custom surface, while the interim `primary` is today's Excel green; D6 arrives with
  Oxygen's packs for the shell and the dialogs at once.
- **Oxygen provider**: `OxygenTokens.g.cs` and a thin WinForms adapter (`OXYGEN-BLUEPRINT.md` 4.6, 5.1); v0.1 carries 47
  colour roles only, so type, size and radius roles come from the interim source until Oxygen has them, each an Oxygen
  need. Oxygen v0.1 had merged two of its four steps when SH was written; no generated C# exists yet. Switching the
  provider is about 1 d (estimate).
- **Following the Office theme** (design reference D7: light family to light, dark family to dark, "use system
  setting" to Windows' app mode) is deferred with the dark pack (CR-S16 d). No documented way exists for a VSTO add-in
  to read Office's theme (`facts-ui-build.md` 2.6); the registry value `HKCU\Software\Microsoft\Office\16.0\Common\UI
  Theme` is undocumented and roams ("The Case of the Reverting Office Theme"); Windows' app mode is read through
  `UISettings` ("Support Dark and Light themes in Win32 apps"). The signal source, the pure resolver, the dark title bar
  and spike SP-S4 come with the first dark pack; until then the interim light pack paints, and nothing visible is lost.
- **Contrast themes** follow design reference D8, still open; native controls follow Windows either way; the shell reads
  `SystemInformation.HighContrast`.
- **Native controls** get `BackColor`, `ForeColor` and `Font` from tokens where they expose them; scroll bars, drop-down
  lists, the tab strip's chrome and the list's group headers stay Windows' (D16), the named cost of native-first.

### 3.9 Keyboard and UI Automation

Today no `AccessibleName`, `AccessibleRole`, `TabIndex` or key pre-processing override is set anywhere in the add-in
(`facts-ui-build.md` 4.2); the shell sets them from its first version.

- **Tab order**: sidebar, collapse button, header actions, body, pane tabs, pane close, pane content. **F6** and
  **Shift+F6** move between regions (Windows keyboard shortcuts, support.microsoft.com/help/12445). One `ShortcutMap`
  refuses a clash when registered. **Escape** cancels an editor or a drag and never closes the window (unlike
  `FluentDialog.cs:55`); **Enter** commits; Alt and a letter reach an action's mnemonic; the grid keeps the
  `DataGridView`'s own keys, and a pasted block is one edit batch. The exact keys are stage 2's.
- **UI Automation**: native controls expose themselves; .NET Framework 4.7.2 and 4.8 improvements are on by default only
  for applications targeting 4.7.1 or later, and which defaults apply inside `EXCEL.EXE` is unverified; if the spike
  finds the legacy behaviour, `Switch.UseLegacyAccessibilityFeatures`, `.2` and `.3` set to `false` go into
  `<AppContextSwitchOverrides>` in the add-in's configuration file ("What's new in accessibility in .NET Framework",
  "Accessibility switches"). Every region is a named pane; owner-drawn items keep a full accessible text ("Checks, 1
  error"); counts, write state and calculation time are live regions (`LiveSetting = Polite`); a banner's label too;
  `RaiseAutomationNotification` for events no visible control carries (4.8, Windows 10 Fall Creators Update+), used
  sparingly; findings are real labels and buttons; the canvas has its own `AccessibleObject` (a diagram named by its
  caption, one child per selectable entity, default action "go to row"); focus cues follow design reference D13.

### 3.10 Size and position memory

The window's `WINDOWPLACEMENT`, the DPI it was saved at, the sidebar's state, the pane's state, width and tab, and the
last section, per module and per monitor layout, in `Paths.LocalRoot\Modules\<id>\window.json` (local, because
positions depend on this machine's monitors; `mbiXaddin/Core/Paths.cs:31-32`), beside `settings.json`, through
`IShellSettingsStore`. Never in the workbook: it would mark the file changed, clear Excel's undo (`facts-excel.md` 3.1)
and mail one user's layout to the next. Restored with `SetWindowPlacement` inside the DPI block before the window shows;
Windows moves a window that would be "completely off the screen" back into view (SetWindowPlacement, Remarks), and
placement coordinates are never passed to `SetWindowPos`, or the window creeps (WINDOWPLACEMENT, Remarks). First open:
centred on the owner's monitor, sized from a fraction of its work area. Saved after each move or resize ends
(`WM_EXITSIZEMOVE`) and on each pane or sidebar change, through a temporary file swapped in; a damaged file is ignored
and logged. The Module tab toggle is never remembered (the owner's rule).

### 3.11 Threading

One thread for the window and Excel: modeless forms belong on Office's main thread (VSTO threading page;
`facts-ui-build.md` 2.3). Every session and table-store member checks the calling thread and throws otherwise, in every
build; modules never receive a COM object. Long work runs through `IBackgroundRunner` on immutable inputs, and its
result returns through `IShellDispatcher.Post`, never a bare `await` continuation; a result for an older fingerprint is
dropped. Background exceptions are caught in the runner; one that escaped on a background thread would end Excel
(`facts-host.md` 6.1). GDI+ objects stay on the UI thread. Every COM call the shell makes is one read or one block
write, with no sleep and no synchronous wait on a task on the UI thread, matching issue #56's inventory of paths that
can block Excel's UI thread; the shell's calls are listed in that inventory.

### 3.12 Failure behaviour

Every entry point (event handlers, actions, timer ticks, dispatcher callbacks, paint) runs inside
`ShellGuard.Run(area, action)`: the exception is logged at Error with the module's source name (scrubbed, since every
`LogError` leaves the machine, `facts-host.md` 6.3) and the area shows an in-window error state with Retry where it
makes sense. Three failures within a minute in one area disable that area for the session; repeated failures across the
content mark the module faulted for the session and the window offers Close. There is no local automatic disable at the
next start: the kill switch is the remote row only (CR-S8). The shell installs no process-wide handler; that is the
host's decision (2.6.1). Window-level fallbacks (System aware DPI, default placement, light theme, text without an icon)
are each logged once.

### 3.13 Testing the shell

- **Pure parts, in CI**, in `tests/Platform.Tests` (`net48`; a `net48` test project already runs in CI,
  `tests/SyncDb.Tests`, `facts-ui-build.md` 6.1): view transform, clipping, hit-testing, coercion, header mapping, keys
  and re-keying, fingerprints, the manual-edit diff, undo refusals, the findings diff, the shortcut map, placement
  validation, logical-to-device arithmetic. TESTING.md's rules apply (`tests/TESTING.md:9-56`).
- **Controls, in CI**: STA tests create the window off screen with fake content and a fake session and lay it out at
  96, 144 and 192 DPI through the injected DPI value.
- **Pictures, in the gallery**: the harness study is complete (`harness-study.md` 9-10 recommends option (d3), gallery
  scenarios that double as CI tests plus a short list of Excel-only checks); the gallery renders the real window with
  fake content and an in-memory table store, at every size, theme and state Part B lists.
- **Excel, by a written script**: no Excel test harness exists (`facts-excel.md` risk R11); the Excel layer is covered
  by the spike matrices and the pure tests of its halves.
- **Guards**: the source guards are widened to the new folders (`tests/Core.Tests/FakeAsyncGuardTests.cs:136-140`);
  new: `LangVersion` 7.3 in every new production project; no control created outside the dispatcher (a Debug check
  comparing the thread's DPI context with the window's).

**Part B. Interface intake, stage 1, pending the design profile** (3.14 to 3.18)

Stage 1 of design-the-experience: name the surface or flow, read its study record and what it links, list the open
PRs and studies that touch its files or decision, and write down how the code draws it today
(`C:/Users/Muham/.claude/skills/design-the-experience/SKILL.md:70-77`). Nothing here assigns a reference class, a colour
or a size, and nothing is drawn.

### 3.14 The intake record

- **Surfaces**: the Module tab's toggle and StationX's group (MS 4.7); the module window of `mbi.platform` as StationX
  first uses it; StationX's content inside it; the eight input sheets and the two result sheets StationX writes in
  Excel; the notices (the module failure dialog, the switched-off reason, the unclean-exit notice, the layout notices).
  Users: bridge engineers working in Excel, the colleagues who receive the file and read it without the tool (R1), and
  later every module's users.
- **Flows**: open the window; move between sections; create a project; type the road axis, profile, surface, bridge
  axis, sections and placements; edit a value and see it written; see a manual edit arrive and be checked; read a
  finding and apply its fix; read the level comparison; upgrade an older project; write and rewrite the result sheets;
  look at, zoom and pick in a drawing; import a LandXML axis (D-X2 A); collapse the sidebar; open and close the pane;
  close the window.
- **Study record**: none yet. There is no design profile on `main`. **PR #99** adds it and is open (read with
  `gh pr diff 99`, 2026-12-03): Supabase at the pin; the gallery as the harness for WinForms surfaces and Excel's
  development build as the harness for the ribbon and for sheets Xadd-in writes (its section 3, which answers SX 10.6);
  the native boundary, "a button is `FluentButton`, tabs are a themed `TabControl`, a table is a themed `DataGridView`,
  a dialog is the `ModernDialog` family"; and a study recorded as one issue titled `Study: <surface>` in a plan's
  milestone (its section 6). SH 18.4's "building that profile is the next step" is withdrawn: #99 is that step, and this
  intake waits for it to merge (CR-S10).
- **Open PRs** (`gh pr list`, read 2026-12-03 by this run): #99 (the design profile); #98 (the record-it profile, where
  the study and the plan are recorded); #33 with its split #79 and #80 (the first-run setup group: `mbiXRibbon.cs`,
  `mbiXRibbon.Designer.cs`, `Icons/icons_map.json`, `AddinState.cs`, `Bootstrapper.cs`, the csproj; #80 deletes
  `BootPresentation.cs`), on which the Module-tab work waits; #64, #58 and #52 touch none of these files. `origin/main`
  is `9478696` (parts 1 to 3 of the split merged).
- **Open studies**: `harness-study.md` (complete, 2026-12-03); Oxygen v0.1 (no generated C# yet); the design
  reference's open decisions that the window's elements depend on: D8 (contrast), D10 (type roles), D11 (warning hue),
  D12 and D13 (focus ring), D14 (depth), D15 (icons), D17 and D18 (sizes), D19 (grid density), D20 to D22 (dialogs),
  D24 (tabs), D25 (text a screen reader reaches), D26 (access keys), D27 (transient feedback), D30 (row-by-row
  problems), D35 to D42 (motion); decided ones it follows: D6, D7, D9, D16 (SH 18.1).
- **Open issues**: #56 (paths that block Excel's UI thread; 3.11 follows it), #43 (the FluentDialog buzz; the shell does
  not use FluentDialog), #38 (Excel's status bar, not the shell's), #11 (task-pane views; the shell is not a pane).
- **Verdict**: nothing collides with the shell's own files, which are all new. The Module tab collides with #33, #79 and
  #80 and is sequenced after them. Stage 2 waits for #99.

### 3.15 The elements

SH 18.2 lists 54 elements of the window, each with the states it needs, the existing code that draws something similar
(with `file:line` at `b3a4b11`) and a Supabase component marked "candidate, pending the design profile" at
`path@86c813ec:line`. Stage 2 derives each row through #99's source ranking; no candidate is a decision (K16). Note
that a blank line in SH 18.2 ends the table after row 33, so rows 34 to 54 render as plain text there (CR-O6). In
short:

| Region | Elements (SH 18.2 numbers) | States that matter most |
|---|---|---|
| Frame and title | 1 frame, 2 title | active and inactive; hidden with its minimised owner; a DPI change; the longest real title; an Arabic workbook name; renamed by Save As while open |
| Sidebar | 3 sidebar, 4 header, 5 collapse button, 6 project card, 7 group header, 8 section item, 9 icon, 10 count badge, 11 footer | expanded and collapsed (state announced); more sections than fit; current, focus, disabled; counts 0, 1, many |
| Centre header | 12 header, 13 action row, 14 primary, 15 secondary, 16 disabled with its reason, 17 destructive with confirmation, 18 "Show drawings" | one action running; more actions than fit; the reason on hover, on focus and as accessible description |
| Body | 19 field, 20 computed field, 21 editable table, 22 two-line header with unit, 23 row tints, 24 table footer, 25 add row and row actions, 26 lookup row, 27 inline error, 28 finding card, 29 rule id, 30 badge, 31 passed checks, 32 results table, 33 sub-heading | invalid with its message; waiting for Excel; read-only workbook; a cell being edited; a row flagged or in conflict; a header or table missing; 0, 1 or 2 fixes; a fix running or waiting; many rows; stale |
| Side pane and drawings | 34 pane, 35 splitter, 36 tab strip, 37 pane close, 38 caption line, 39 canvas, 40 drawing toolbar, 41 legend | open, closed, resized; building, nothing to draw, partly blocked, failed; zoomed; selection and hover; light and dark; a DPI change; keyboard focus |
| Status bar | 42 bar, 43 workbook, 44 last calculated, 45 counts, 46 theme note, 47 progress, 48 write state | read-only, AutoSave; never, just now, stale; announced changes; waiting for Excel (n edits) |
| Window-wide | 49 banner, 50 empty states, 51 loading states, 52 tooltips, 53 focus indicator, 54 shortcut labels | each banner kind with its action; no project, empty table, no findings; reading, validating, calculating, writing |

StationX adds (SX 10.1, 10.4): its sections and grids (one per table, with the columns of 4.2.2, their units and choice
lists, and computed columns such as an element's start station); its actions (3.5.4); its status items; the words,
subjects and fixes of every rule (4.5); what each drawing shows (axes, stations, supports, sections, the level
difference as information, conflicts) and its legend roles; the input sheets (names, title and description lines,
headers, formats, choice lists, one tab colour); the result sheets (stamp block, blocks, columns, formats, print setup).
The nearest precedents in code: the export engine's banners, footers, formats and list validation
(`mbiXaddin/Infrastructure/Engines/ExportEngine.cs:1025-1156`, `:821-835`, `:909-994`), the renderer's table creation
(`WorksheetRenderer.cs:349-410`), `ValidationSeverity` (`mbiXaddin/Core/Validation/Validation.cs:32-45`), the voice
rules (`CommandDialogCopy.cs:13-17`) and the Repository toggle (`mbiXRibbon.cs:1296-1314`; `mbiXRibbon.Designer.cs:226-230`,
`:428-435`).

### 3.16 States that cut across the elements

The skill's list read for this window (SH 18.3), plus the platform states #99 adds and StationX's own:

- **The skill's**: the normal list with real data; no filtering in phase 1; a menu open (row actions); a dialog
  (confirmations); loading and refresh (the first read; the re-read after a manual edit); a failed read or press (a
  table missing or renamed; Excel busy; an action failing; a write waiting for Excel); empty (no project, an empty
  table, no findings); "the backend down", here a workbook that cannot take or keep a write; the longest real text; each
  transitional status; the limit case (many rows; more sections than fit; coordinates near 2.7 million metres); a live
  tick (a manual edit re-read while a row is selected or an editor is open, including a key edit: selection, focus and
  typed text survive); the shortest height; every optional block absent at once; words that change while open; an
  answer after the page stopped waiting (a result for an older fingerprint, dropped; a waiting write that lands later,
  announced).
- **#99's platform states** (its section 4): the window moved to a display at another scale; Excel busy or in cell-edit
  mode, refusing a call; Protected View, a read-only workbook, the workbook closed or switched while a window is open;
  Office's theme changed while a window is open; **a module switched off remotely while its window is open**; **the
  first run, before setup has finished**; **offline, inside the licence's grace period and after it** (the last three
  were missing from SH 18.3, CR-S10).
- **StationX's** (SX 10.5): both sample bridges as real data, subject to D-P1 for anything posted as an image (bridge 1:
  SEC06 blocked by S-01 at point 38, A1 and A2 differing from the drawing by about +0.600 m; bridge 2: a left arc, five
  explicit skews, an angle point, A1 and A2 differing by +0.872 and +0.614 m); a new project with nothing typed; one
  finding of every rule; an older layout and a newer layout; results not written, up to date, out of date, changed by
  hand; a result-sheet name taken by a user's sheet; an edit waiting for Excel; a read-only file and AutoSave; the
  longest names and Arabic text in names; one display rule for stations everywhere (`1+200.000` or `1200.000`, decided
  at stage 2 for tables, messages and the Report alike, CR-O7); the budget-size project; in Excel, the input sheets just
  created, a renamed table found again, the result sheets printed.

### 3.17 Where intake stops, and what stage 2 needs

Stage 2 needs #99 merged, the gallery's first PR (`harness-study.md` 11) for WinForms surfaces, Excel's development
build for the ribbon and sheets (as #99 names it), and this document's API. Real tokens wait for Oxygen's generated C#;
until then the interim provider paints. Interface pieces start building only after stages 2 to 6 for their surface
(reference map, gaps closed, mock-up in the real harness, critical review, the owner's choice from the picture); the
non-visual pieces may start after the spikes (CR-S12; section 5). Every word in this document is a draft for stage 2.
The study is recorded as `Study: <surface>` issues in the "StationX phase 1" milestone once #98 and #99 have merged
(CR-S18).

### 3.18 What this section changes in SH

The Excel layer lives under `mbiXaddin/PlatformBridge/` with the folder rule, and D-S7 is asked with that cost; edits
waiting for Excel are tried and asked about on every close path, including `WorkbookBeforeClose`; the retry timer is
removed and SP-S9 added; key edits re-key rows; `TableSchema` has several key headers and no version; the marker is
dropped for the header signature; the write proof compares cell values; the fingerprint uses the exact bits; fixes have
three kinds; result sheets go through `IResultSheets`, serialised with the edits; `IShellContext` exposes
`IWorkbookInfo` instead of the session; `IShell` (module) and `IShellHost` (host) are split; capability ids on actions
and pane tabs, `ShellScope.Application`, the Office-theme signal and its spike are deferred; StationX's schema and
reader belong to its core (not to `mbi.stationx.ui`), which targets `net48;net8.0`; there is no Calculate action and no
product name in labels; the button defaults to the shared `FluentButton`; D-S6 is withdrawn to stage 3; the local
automatic disable at the next start is withdrawn; the intake is redone against today's PRs, #99's three states are added,
"build the profile" gives way to #99, the harness experiment is cited, and `IOleMessageFilter.cs` lines are corrected.
The shell's work is cut into pieces with a definition of done each (section 5).

## 4. StationX

StationX phase 1 is bridge geometry: a road axis of straights, arcs and clothoids that carries the stations (R8, R9);
a profile of symmetric parabolas, unsymmetric parabolas and circular curves (R10); crossfall and surfacing by station
(R12); a bridge axis as a secondary axis at a constant or varying offset (R8); sections as points in loops or from
templates (R11); placements and supports by road station; the level comparison as information (R14); the Report and
Points sheets (R3). Check Clearance is not in phase 1 (R6). It is built from scratch: no importer, no legacy layout,
no parity goal (R5); the two sample bridges are test examples only (R7). The long form is SX; this section states
the design and every change to SX (4.9).

### 4.1 Boundaries and the two frames

| Assembly | StationX holds there | Never there |
|---|---|---|
| `mbi.stationx.core` (BCL only; `net48;net8.0`; C# 7.3) | the model; road axis, profile, road surface, secondary axes; sections, templates, placement; the level comparison; the table layout and its migrations; the value rules and the reader; the checks and the availability graph; the project calculation; the result grids as plain data; the LandXML reader | Excel, WinForms, `mbi.platform`, files, network, clock, culture-dependent text |
| `mbi.stationx.ui` (`net48`; references `mbi.platform` and the core) | `StationXModule : IModule`; the shell content (sections, actions, status items, pane tabs); the layout mapped to the shell's `TableSchema`, snapshots to raw grids, issues to findings with words and fixes; `ValidateAsync`; scene building; result grids to `ResultSheetSet`; the stamp's clock | COM calls; calculation rules |
| host, under `mbiXaddin/PlatformBridge/` | the Excel layer behind the shell's interfaces and the result-sheet writer (3.1, 3.6.9) | StationX rules or names |

The core computes in the math frame of `facts-geometry.md` 1.1: plan E, N in metres relative to a local origin;
heading counter-clockwise from +E; curvature and lateral offsets positive to the **left**; slopes outward from the
crown, positive rising away. The tables use the frame a reader expects. One pure class, `TableFrame`, converts both
ways; nothing else converts:

| Quantity | In the tables | In the core |
|---|---|---|
| Signed lateral offset (a point's dX, a secondary axis's offset, a crown offset) | positive to the **right** looking toward increasing stations (D-X3), beside a Side column (R13; for axis offsets D-X6) | v = -offset |
| Horizontal radius | unsigned, with Turn (Left or Right); blank means infinite | κ = +1/R left, -1/R right, 0 blank |
| Start direction | azimuth in decimal degrees, clockwise from north | φ = π/2 - azimuth |
| Crossfall | Left and Right slope as fractions shown as %, each outward from the crown, + rising away | unchanged |
| Skew | decimal degrees, + counter-clockwise seen from above, 0 orthogonal to the road axis | radians |
| Level difference | current minus drawing (D-X4) | the same |

If the owner chooses "positive left" under D-X3, only `TableFrame` and the line above each affected table change.

### 4.2 The data model

#### 4.2.1 Principles

1. **The tables are the project** (R1, R2): everything that feeds a result is a cell in a StationX table. No hidden
   store, no file beside the workbook; the window keeps only what it derives from the last read.
2. **StationX's own model** in generic industry terms; nothing is shaped after the sample workbooks (R5).
3. **A reader without the tool understands every table**: plain headers with units, a title and one line above each
   table, sides and choices written as words.
4. **Manual editing is first class** (R2): order comes from keys or a "No." column, never from row position, so a sort
   changes nothing; each column has one blank meaning; a column StationX does not know is kept and ignored.
5. **Inputs only**: no computed value in an input table, so an input table cannot contradict itself.
6. **One layout in code** (4.2.6) is the source for creating, reading, checking, fingerprinting and documenting.

#### 4.2.2 The eight tables, layout version 1

Where they sit is D-X1; recommended, one sheet per table, eight tabs sharing one colour, because only that layout
lets a filter or a deleted sheet row touch nothing but its own table (SX 2.2). Under it each sheet holds a title in A1,
one line in A2 saying what the table holds and its units, the header in row 4, panes frozen below it, filter buttons,
and no protection (R2). Every header and choice below is draft wording until stage 2; from the first release the
header text is the contract (4.2.6). Required cells, blank meanings and each column's rule ids are SX 2.3.

| Table (sheet, draft) | Key | Columns: header (type, unit) | Notes |
|---|---|---|---|
| T1 `StationX_Project` (StationX Project) | Setting | Setting (text); Value; Unit (written by StationX, never read). Rows: Project name; Coordinate system; Matching tolerance (m, default 0.030, 0 < t ≤ 1); Alignment name; Alignment start station, E, N (m); Alignment start azimuth (°); Table layout version (integer, written by StationX) | settings matched trimmed, ignoring case; an unknown setting is kept (T-04), a repeated one is T-03 |
| T2 `StationX_Alignment` (StationX Alignment) | No. | No. (number); Type (Straight, Arc, Clothoid); Length (m, > 0); Start radius (m); End radius (m); Turn (Left, Right) | elements chain tangentially, so start stations are computed, never stored; a blank radius is infinite; a reverse clothoid is two rows meeting at an infinite radius; "No." may take decimals to insert between rows |
| T3 `StationX_Offsets` (StationX Offsets) | (Axis, Station) | Axis (text); Station (m); Side (Left, Right; only under D-X6 A or B); Offset (m, signed) | one row: a constant offset; several: linear between their stations, no extrapolation (A-04) |
| T4 `StationX_Profile` (StationX Profile) | Station | Station (m); Elevation (m); Vertical curve (None, Parabola, Unsymmetric parabola, Circular); Curve length (m, horizontal); Length before PVI; Length after PVI (m); Radius (m) | first and last rows carry None; a curve stays on its two grade lines (V-03, V-04); an interior None is an angle point (V-08, Info); the circle is exact, never a parabola |
| T5 `StationX_RoadSurface` (StationX Surface) | Station | Station (m); Shape (One slope, Two slopes); Left slope, Right slope (fraction shown as %); Crown offset (m, signed); Surfacing (m, ≥ 0) | all values linear between rows, no extrapolation (X-03); on a one-slope row a blank side is the negative of the other; the structure reference level at a secondary axis is the road surface there minus the surfacing |
| T6 `StationX_SectionPoints` (StationX Section points) | (Section, Loop, No.) | Section (text); Loop (integer ≥ 1); Role (Outer, Void; Point set only under D-X7 A); No. (number); Name (text); Side (Left, Right); dX (m, signed); dY (m, + up) | Outer and Void loops close implicitly; origin (0, 0) is the secondary-axis point at the structure reference level; dX horizontal along the section line, dY vertical (shear, `facts-geometry.md` 4.2-4.3) |
| T7 `StationX_SectionTemplates` (StationX Section templates) | (Section, Parameter) | Section (text); Template (catalogue id); Parameter (text); Value (number); Unit (written, never read) | key and value rows, so a new template brings parameters without a new column (R11); a section in both T6 and T7 is S-07 |
| T8 `StationX_Placements` (StationX Placements) | Name | Name; Station (m, road); Axis (a T3 name; blank when there is one); Skew (°, blank 0); Section (a T6 or T7 id; blank: no points); Support (Abutment, Pier; blank: not a support); Connection (Bearings, Monolithic); Superstructure depth; Bearing height; Founding level; Foundation thickness; Height in drawing (m) | the direction comes from the road axis and only a skew is typed (decisions file, defaults); missing level data blocks that support's comparison only (P-07) |

One project per workbook is D-X8 (recommended A: no table needs a project key, and a later layout version can add one
with a default).

#### 4.2.3 Types, formats and choices

- Numbers are read as `double` from `Value2` and stored at full precision; formats change only what is shown, set once
  at creation (`0.000` for stations, lengths, levels, dX, dY, E, N and radii; `0.00%` for slopes; `0.000000` for the
  azimuth; `0.0000` for skews; `0` for integers). Excel keeps 15 significant digits (`facts-excel.md` 3.9), enough for a
  10-digit northing and an 11-digit station.
- A choice is matched trimmed and ignoring case and written back in its canonical spelling; its in-cell list follows
  the export engine's inline lists (`mbiXaddin/Infrastructure/Engines/ExportEngine.cs:909-994`). The list is a typing
  aid only: whether a paste bypasses it is spike SP-X3, and the checks are the guard either way.
- Text in a number column ("12,5" pasted from another locale) is never parsed with the thread's culture: it is C-01,
  with a fix only when exactly one reading exists (`facts-excel.md` 3.8). An error value is C-03. A formula is read
  through its value. In manual calculation that value can be stale, so there, and only there, it is C-05 (Warning; the
  owner's answer of 2026-12-29, #3063); its recalculation raises no `Change` (`facts-excel.md` 3.7). A fully blank row is
  skipped without a finding.

#### 4.2.4 Names, and finding a table

Table names begin with a letter, underscore or backslash, contain no spaces, are not a cell reference, are unique
ignoring case and share one name space with every defined name (rename-an-excel-table page, "Important notes for
names"; `facts-excel.md` 4.1). Sheet names are at most 31 characters, avoid `/ \ ? * : [ ]` and the apostrophe at
either end, and are never "History" (rename-a-worksheet page). So: `StationX_` plus a PascalCase noun (the longest is
25 characters, never a cell reference in A1 or R1C1 notation), following the brand's spelling, since the lowercase rule
binds assemblies and namespaces only; sheet names of at most 26 characters. Before anything is created, every name is
checked against the workbook's names, tables and sheets (4.2.7). StationX never keeps Excel's automatic name as the
renderer does when naming fails (`WorksheetRenderer.cs:372-376` for tables, `:201-203` for sheets), and does not use
`ExportNaming.SanitizeTableName`, which rejects neither cell-reference look-alikes nor existing names
(`mbiXaddin/Core/Utils/ExportNaming.cs:36-50`).

A table is found by its exact name, then by its header signature (3.6.2): one candidate gives T-01's fix "Rename table
'Table3' to StationX_Profile", several give one fix each, none gives "Restore the table". A copy beside a correctly
named table is T-08 (Info), never chosen. There is no marker in `ListObject.Comment` (CR-S5).

#### 4.2.5 Everything visible

| What | Where |
|---|---|
| Table identity | the table name, then its headers: visible, carried by a copied sheet, kept by Save As and by the Document Inspector |
| Table layout version | T1, "Table layout version": the one place it is stored |
| The fingerprints the results were written from | the stamp on the result sheets (4.6) |
| The last read | memory only, per open window: opening or reading never writes |

No StationX data depends on defined names, custom XML parts, very hidden sheets, document properties,
`Worksheet.CustomProperties` or table comments: each can vanish without notice (the Document Inspector removes custom
XML parts, document properties and table comments; CSV and `.xls` lose others; `facts-excel.md` 4.5), and R1 asks that
the project read without the tool.

#### 4.2.6 The layout version, migrations and StationX's gate (CR-S4, D-M6)

- **One integer** in T1, starting at 1. `StationXLayout` (4.4.4) defines, per version, every table, header, type,
  unit, default and rule.
- **Header text is the contract.** Columns are found by header, so users may reorder columns and add their own; a
  released header never gets a new meaning. Adding a column with a default, adding a table and renaming a header are
  steps to the next version; a change of meaning (a unit, a sign) is only ever a new column plus a conversion.
- **StationX owns its gate** in its core (2.6.6), tested in `StationX.Core.Tests` (G11). The platform-wide rule is
  only that no module writes a layout newer than it knows.

| T1's version | Read | Calculate | Edit, upgrade, write results | Finding |
|---|---|---|---|---|
| missing or unreadable | yes | no | no | T-05 (Error): "Finish creating the project" when version 1's headers are present (a creation cut off), otherwise "Go to" the setting |
| older than this build's | yes, migrated in memory | yes | no, until "Upgrade tables" is confirmed (D-M6 A) | T-06 (Warning) |
| this build's | yes | yes | yes | none |
| newer than this build's | located and shown read-only, not interpreted | no | no | T-07 (Error); the fix is updating Xadd-in, so no fix control in the window |

- **Upgrade tables** (confirmed; the confirmation says older builds cannot edit the file afterwards): applies each
  physical step through `ITableStore.ApplyLayoutStep`, each idempotent (it checks before it acts), and writes the new
  version number last. A power cut in the middle leaves the old number and steps that can safely run again; this
  machine loses power without warning, so this is a requirement. Steps are not undoable in the window (3.6.7).
- **No downgrade.** Colleagues converge on one build because the add-in's own update lane runs at every online start
  (`facts-host.md` 4.1, step 6). SX 2.8 cited `mbiXaddin.csproj:41-43` for a 7-day check; those lines are ClickOnce's
  interval, not the add-in's lane (CR-O5).
- SX 2.8 depends on D-M6 (CR-S18); under D-M6 B or C only the "Edit" cell of the older row changes.

#### 4.2.7 Creating a project

From the window's empty state, "New project" (confirmed):

1. Pre-checks before anything is written: the workbook is editable (not Protected View, not a legacy shared workbook,
   which cannot hold tables, `facts-excel.md` 3.3, 3.5); its structure is not protected (the renderer's
   `IsStructureProtected`, `WorksheetRenderer.cs:50-52`, with StationX's own words, since `:44-48` speaks of exports);
   no table, defined name or sheet uses one of StationX's names. A failure stops here with a finding and its fix.
2. `EnsureTables` creates the sheets (D-X1) and the tables with headers only, formats, choice lists, column widths,
   frozen panes and title lines (3.6.1). Creating activates the new sheets, which is acceptable because the user just
   asked for them (the renderer's freeze helpers activate and select, `facts-excel.md` 6.3).
3. T1's rows with their defaults; the table layout version last.
4. The normal read (4.3): the new project opens with its expected findings, each with its fix.

If a step fails, the sheets this run created are deleted (best effort) and the user is told; nothing else is touched.
A run cut off by a power loss leaves no version row, which T-05 reports with "Finish creating the project" (steps 2 and
3 again, idempotent). The sample bridges are never offered as projects (R7).

### 4.3 Data flow

R2's mechanism is the shell's (3.6); StationX supplies what only it knows:

| Step | The shell | StationX |
|---|---|---|
| Find and read | locate by name and header signature; one header, body and formula read per table; snapshot (3.6.2, 3.6.3) | the eight layouts, mapped to `TableSchema` with their keys (SR-a) |
| Check a typed value | stage 1 refuses the write and keeps the editor open (3.6.8) | the value function per column, shared with the reader, returning its rule id (SR-d) |
| Write an edit | `IEditService.Submit`, the proof, waiting edits (3.6.4) | what each gesture writes (below) |
| Notice a manual edit | events, activation check, re-read, diff, own-write guard (3.6.6) | nothing: a new snapshot arrives like any other |
| Check and calculate | `ValidateAsync` off Excel's thread after every accepted change, latest wins (3.6.8) | reader, rules, availability and calculation in one pass |
| Findings and fixes | `FindingSet`, cards, counts, tints, `FixCommand` (3.6.8) | the words, subjects, blocks and fixes of every rule (4.5) |
| Undo | the window's stack, refused over a manual change (3.6.7) | nothing |
| Result sheets | `IResultSheets`, serialised with the edits (3.6.9) | the grids, the stamp and the sheet rules (4.6) |

**Open.** The press reaches `RunEntryAsync("open")` with the workbook behind its window (2.4.3); the anchor source
refuses Protected View and legacy shared workbooks before any window opens (3.2.2); the shell reads the tables or shows
the empty state with "New project"; `ValidateAsync` migrates in memory, reads, checks and calculates; StationX inspects
the result sheets' stamps (R-01 to R-05); the window shows sections, counts, findings and the status bar. **Nothing is
written on open**, so opening never marks the workbook changed.

**Editing in the window.** One gesture is one `EditBatch` and one undo step:

| Gesture | The batch |
|---|---|
| a field or grid cell committed | that cell |
| a row added | the row, with the next "No." where the table has one; inserting between two rows offers "Renumber" |
| the one-slope helper ("5.75 % rising to the right", draft) | both slope cells, written consistent (X-02) |
| a side picked for a point or an offset | the Side cell only: the signed value never changes silently (R13) |
| a fix | exactly the writes its label shows (4.5) |
| rows deleted | the rows, by key |

Only the kind of a value is refused at the field (text in a number field, an unknown choice, a blank required cell). A
value that breaks a rule (a curve that now passes a PVI) is written, because edits pass through such states, and the
checks report it at once. Key edits (a PVI's station, a placement's name) keep the row's identity (3.6.5). An edit that
waits for Excel is not in the results until written, and the window says so (D-S3).

**Checking and calculating.** After every accepted change from the window or the sheet, the shell runs
`ValidateAsync` on a snapshot with no COM object: raw grids, `Migrations.ToCurrent`, `ProjectReader.Read`,
`ProjectCalculator.Calculate`, issues mapped to findings. A result whose fingerprint is no longer current is dropped.
There is no Calculate step (SR-k; the owner's rule to automate the obvious). A blocked value shows as "not calculated"
with the Errors that block it (4.4.5). Budget: the largest fixture re-read, parsed, checked and calculated in 100 ms on
the owner's machine (estimate; the budget test of 4.8).

**Writing the results.** The user presses "Write result sheets" (draft). `IResultSheets.Write` first tries waiting
edits and refuses while any still waits, and refuses unless the grids were computed from the snapshot the tables hold
now (3.6.9); T-07 refuses too. Each sheet then follows 4.6; values that could not be calculated are written as empty
cells with the blocking rule ids, never as zeros (R4). The values are read back and hashed into the stamp; R-01 clears.

**Several workbooks.** One window and one derived state per workbook (D-S1); Save As keeps the window and refreshes its
title; two StationX workbooks share only code. A project copied into another workbook keeps its table names when they
are free (SP-X1); otherwise the header signature finds Excel's renamed copies.

**Files that cannot take or keep a write** are the shell's (D-S4): Protected View (W-01) and legacy shared workbooks
(W-04) never reach a window; a read-only file opens with a standing notice (W-02); AutoSave works normally and says once
that the window's undo is the way back (W-03); a protected sheet keeps the edit waiting with "Unprotect sheet" when it
has no password (W-05); a protected structure refuses creating a project or a new result sheet (W-06). StationX adds
only the layout gate (4.2.6). Trusting a mailed file is the user's decision in Excel's own bar; StationX never calls
`ProtectedViewWindow.Edit`.

**Excel's undo list.** Every write through the object model clears it (`facts-excel.md` 3.1); how users meet that is
D-S5. StationX writes only on the user's edits, Write, Upgrade, Import and project creation, never on open or on a read.
Whether a plain read clears the list too is the Excel spike's first question; if it does, the re-read after a manual
edit would take Ctrl+Z from every manual edit while a window is open, and D-S5 is asked again with that fact (risk RK4).

### 4.4 The core: `mbi.stationx.core`

#### 4.4.1 Rules

1. **Pure**: no Excel, WinForms, `mbi.platform`, file or network access (the LandXML reader takes a `TextReader` the
   caller opened), no clock (the stamp's time is passed in), no randomness.
2. **Invariant**: every number that becomes text uses `CultureInfo.InvariantCulture`; the tests run the pipeline under
   `de-DE` and `ar-EG` as well.
3. **Immutable and thread-safe**: inputs and results are immutable classes, so the calculation runs on any thread.
4. **Data problems are issues, never exceptions** (R4); exceptions are for programming errors (a null argument). Every
   builder returns what it could build, or the issues that stopped it.
5. **No extrapolation**: a station outside a range is the outcome `OutsideRange`, never a clamped value.
6. **C# 7.3**: no records, `init`, switch expressions or default interface members.
7. **Generic terms**: straight, arc, clothoid, PVI, parabola, crossfall, crown, secondary axis, placement, section,
   template, support. SOFiSTiK, Civil 3D and IFC appear only in comments that cite them.

#### 4.4.2 One namespace, and names that cannot collide (CR-O1)

SX split the core into sub-namespaces named like common locals (`profile`, `surface`, `levels`, `sections`) and
qualified types with a bare segment (`issues.SourceRef`); the critique compiled the failure: inside
`mbi.stationx.core.levels`, a parameter named `profile` shadows the namespace (CS1061). So the core is **one namespace,
`mbi.stationx.core`**, with the LandXML reader alone in `mbi.stationx.core.landxml`. Because `mbi.stationx.ui` imports
both the core and `mbi.platform.editing`, the core's types never reuse a platform type's name: StationX's layout is
`LayoutTable` and `LayoutColumn` (not `TableSchema`), its severity `IssueSeverity`, its fix data `FixSuggestion` with
`SuggestionKind`, its written cell `CellChange`. Code rule, checked in review: import a namespace with `using`, never
qualify with a bare segment.

#### 4.4.3 Precision

- **Doubles everywhere, relative to a local origin**, the road axis's start point (x = E - E0, y = N - N0); the origin
  is added back only when a value leaves the core. A clothoid end at UTM size came out within 6.8e-11 m of the 60-digit
  value (`facts-geometry.md` 1.4). The scene does the same before any `float` (3.7).
- **Clothoids** by the chained local series in each element's own frame, never through a parent clothoid (worst
  2.6e-14 m; no division by the curvature rate, so R 5000 to R 4999 is safe; `facts-geometry.md` 1.3); **arcs** by the
  chord form; **circular vertical curves** exactly, by `h² / (R + sqrt(R² - h²))` (`facts-geometry.md` 2.2).
- **The inverse** (a point to station and offset) by bracketing and safeguarded Newton, stopping at |g| < 1e-10 m; no
  root is `OutsideRange`, two equal roots `Ambiguous` (`facts-geometry.md` 1.6).
- **Range ends**: a station within 1e-9 m of an end belongs to the range; an element boundary belongs to the element
  ahead, and curvature there is reported from it.
- **Targets**: 1e-9 m on element ends; the vectors' tolerances (1e-6 m, 1e-9 rad, relative 1e-9 for grades and
  curvatures; `facts-geometry.md` 9.3) on `net8.0`, `net48` x64 and `net48` x86.
- **Fingerprints** are the shell's, from the exact bits of each double (3.6.6); the core computes none.

#### 4.4.4 The public surface

The full sketches are SX 4.3 (4.3.1 to 4.3.14), with this section's names and namespace. The entry points, C# 7.3:

```csharp
namespace mbi.stationx.core
{
    // Common
    public readonly struct PlanPoint { public PlanPoint(double e, double n) { ... } public double E { get; } public double N { get; } }
    public enum EvaluationStatus { Ok = 0, OutsideRange = 1, Ambiguous = 2 }
    public readonly struct Evaluation<T> { /* Of, Outside, AmbiguousAt; Status, IsOk, Value, Requested, RangeFrom, RangeTo */ }
    public sealed class Built<T> where T : class { public T Value { get; } public IReadOnlyList<Issue> Issues { get; } public bool IsAvailable { get; } }

    // Road axis, profile, road surface, secondary axes (math frame)
    public sealed class HorizontalAlignment
    {
        public static Built<HorizontalAlignment> Build(AlignmentStart start, IReadOnlyList<HorizontalElement> elements);  // H-02 to H-04
        public Evaluation<AxisState> At(double station);
        public Evaluation<PlanPoint> PointAt(double station, double offset);       // offset + left
        public Evaluation<StationOffset> Locate(PlanPoint point);                  // the inverse
        public IReadOnlyList<AxisState> ElementEnds { get; }
    }
    public sealed class VerticalProfile
    {
        public static Built<VerticalProfile> Build(IReadOnlyList<Pvi> pvis);       // V-01 to V-08
        public Evaluation<ProfilePoint> At(double station);                         // elevation, grade behind and ahead
        public IReadOnlyList<VerticalCurveInfo> Curves { get; }                      // ends, turning point, K, tangent and arc length
    }
    public sealed class RoadSurface
    {
        public static Built<RoadSurface> Build(IReadOnlyList<SurfaceRow> rows);    // X-01, X-04
        public Evaluation<SurfaceAt> At(double station);
        public Evaluation<double> Rise(double station, double offset);              // above the road axis's elevation
    }
    public sealed class SecondaryAxis
    {
        public static Built<SecondaryAxis> Build(string name, IReadOnlyList<OffsetRow> rows);   // A-03; needs no plan geometry
        public Evaluation<double> OffsetAt(double station);                         // A-04 outside a varying offset's rows
        public Evaluation<SecondaryAxisState> At(HorizontalAlignment road, double station);     // A-05 when 1 - κd <= 0
    }

    // Sections, templates, placement, levels
    public enum LoopRole { Outer = 0, Void = 1, PointSet = 2 }                       // PointSet: D-X7
    public sealed class SectionShape { public string SectionId { get; } public IReadOnlyList<SectionLoop> Loops { get; } }
    public static class ShapeRules { public static IReadOnlyList<Issue> Check(SectionShape s); public static double Area(SectionShape s); }  // S-02 to S-05
    public interface ISectionTemplate                                                // R11: a new template is a new class, nothing else changes
    {
        string Id { get; }  int Version { get; }  string Title { get; }  IReadOnlyList<TemplateParameter> Parameters { get; }
        TemplateOutcome Generate(string sectionId, IReadOnlyDictionary<string, double> values);   // S-08
    }
    public sealed class SectionCatalog { public static SectionCatalog BuiltIn { get; } public bool TryGet(string id, out ISectionTemplate t); }  // D-X5
    public sealed class SectionPlacer
    {
        public SectionPlacer(Built<HorizontalAlignment> road, Built<VerticalProfile> profile, Built<RoadSurface> surface);
        public Evaluation<double> ReferenceElevation(SecondaryAxis axis, double station);   // profile + rise - surfacing
        public Evaluation<PlacementFrame> Frame(SecondaryAxis axis, double station, double skew);
        public PlacedPoint Place(SecondaryAxis axis, double station, double skew, double dX, double dY);   // shear
    }
    public enum LevelReading { NoDrawingValue = 0, Matches = 1, Differs = 2 }        // never pass or fail (R14)
    public static class LevelComparer
    {
        public static Evaluation<LevelComparison> Compare(SupportLevels support, SecondaryAxis axis,
            VerticalProfile verticalProfile, RoadSurface roadSurface, double tolerance);
    }

    // The table layout, the reader and the migrations (tables as Value2 gave them)
    public sealed class InputTable { public InputTable(string name, IReadOnlyList<string> headers, object[,] body, bool[,] formulas) { ... } }
    public static class StationXLayout { public const int CurrentVersion = 1; public static IReadOnlyList<LayoutTable> Tables(int version); }
    public static class ValueRules { public static Issue Check(LayoutColumn column, object raw, SourceRef cell); }   // null when fine; shared with stage 1 (SR-d)
    public sealed class TableFrame { public static readonly TableFrame Default = new TableFrame(offsetPositiveRight: true); /* 4.1 */ }
    public static class ProjectReader { public static ReadOutcome Read(IReadOnlyDictionary<string, InputTable> tables, TableFrame frame, bool formulaValuesMayBeStale); }
    public static class Migrations
    {
        public static IReadOnlyDictionary<string, InputTable> ToCurrent(IReadOnlyDictionary<string, InputTable> tables, int fromVersion);
        public static IReadOnlyList<LayoutStep> StepsFrom(int fromVersion);         // applied through ITableStore.ApplyLayoutStep
    }

    // The project calculation and its results
    public static class ProjectCalculator
    {
        public const int CalculationVersion = 1;                                    // raised when a result for the same inputs may change; in the stamp
        public static ProjectResult Calculate(ProjectInput input, IReadOnlyList<Issue> readIssues, CalculationOptions options);
    }
    public static class ResultGrids { public static ResultGridSet Build(ProjectResult result, ResultStamp stamp); }   // the Report and Points as plain grids (4.6)

    // Issues and fixes, as data
    public enum IssueSeverity { Info = 0, Warning = 1, Error = 2 }                   // ValidationSeverity's order, without Critical
    public enum SuggestionKind { SetCells, Renumber, ConvertToValues, RenameTable, RenameHeader, RestoreTable, UpgradeLayout, FinishCreating, GoToCell }
    public sealed class FixSuggestion { public SuggestionKind Kind { get; } public IReadOnlyList<CellChange> Changes { get; } public IReadOnlyDictionary<string, string> Data { get; } }
    public sealed class Issue
    {
        public string RuleId { get; }  public IssueSeverity Severity { get; }  public IReadOnlyList<SourceRef> Cells { get; }
        public IReadOnlyList<OutputKey> Blocks { get; }                             // what an Error stops directly (4.4.5)
        public IReadOnlyDictionary<string, string> Data { get; }  public IReadOnlyList<FixSuggestion> Fixes { get; }
    }
}

namespace mbi.stationx.core.landxml
{
    public static class LandXmlReader { public static LandXmlFile Read(System.IO.TextReader reader, LandXmlReadOptions options); }  // no DTD, no resolver
}
```

`mbi.stationx.ui` turns each `FixSuggestion` into one of the shell's three fix kinds (3.6.8; CR-S7): `SetCells`,
`Renumber` and `ConvertToValues` become an `Edit` fix whose batch holds exactly the listed changes; `RenameTable`,
`RenameHeader`, `RestoreTable`, `UpgradeLayout` and `FinishCreating` become an `Action` fix running StationX's action
of that id, with its confirmation; `GoToCell` becomes a `Navigate` fix. Fixes as data are testable in the core:
applying a fix's changes to the raw grid and reading again must clear its issue (4.8).

The core produces the result grids as plain data (sheet, blocks, headers, rows, formats), so the golden Report and
Points grids are asserted on all three runtimes; `mbi.stationx.ui` maps them to the shell's `ResultSheetSet` and adds
the time.

#### 4.4.5 Availability: what an Error blocks (R4)

Every output is a node; an Error names the nodes it blocks directly; a node is available when nothing blocks it and
everything it needs is available. The window and the result sheets show, for each value not calculated, the Errors
that block it directly or through what it needs.

| Output (`OutputKind`, subject) | Needs | Blocked directly by |
|---|---|---|
| RoadAxis | T1's road axis start, T2 | T-01, T-02 or C rules on those cells; H-01 to H-03, H-05, H-06; C-04 on an element's turn |
| Profile | T4 | V-01 to V-05, V-07 |
| RoadSurface | T5 | X-01, X-02 (Error forms), X-04 |
| AxisOffsets (axis) | that axis's T3 rows | A-03; A-02 under D-X6 A or B |
| AxisPlan (axis) | AxisOffsets, RoadAxis | A-05 |
| Section (id) | its T6 or T7 rows | S-01 (R13), S-06 to S-09, template issues |
| SectionOutline (id) | Section | S-02 to S-05 |
| PlacementPlan (name) | RoadAxis, its axis's AxisPlan, its station inside the road axis | P-01, P-02, P-05, A-01, A-04, A-06 |
| PlacementElevation (name) | Profile, RoadSurface and AxisOffsets at its station | P-01, P-04, A-01, A-04, A-06 |
| PlacementPoints (name) | Section; E and N need PlacementPlan; Z needs PlacementElevation, and PlacementPlan too when skewed | P-06; per point P-03 and X-03 |
| SupportLevels (name) | Profile, RoadSurface, AxisOffsets at its station, its level data | P-01, P-04, P-07, A-01, A-04, A-06 |
| Editing | an editable workbook at this build's layout | T-05, T-06, T-07 |
| Calculation | a layout this build knows | T-05, T-07 |

Two consequences the owner will see: with the road axis start missing, every support's levels still compute and only
coordinates are blocked; and R13 at work, where SEC06's S-01 at point 38 blocks that section and the points of every
placement that uses it, while every other section, all coordinates and every level comparison still compute
(`facts-geometry.md` 8.4). On an orthogonal section a point's road station is the placement's and its offset d + dX,
so its elevation needs no plan geometry; a skewed point's station comes from the inverse, so its elevation needs the
road axis too.

#### 4.4.6 Performance

Phase-1 projects are small: tens of elements, PVIs and crossfall rows, up to about a hundred placements and a few
thousand placed points (an estimate from the samples: 33 and 11 coordinate axes, sections of 8 to 34 points). The
calculation is linear in placed points; the inverse runs only for skewed sections. If the 100 ms budget fails, only the
calculation moves; reads stay on Excel's thread.

### 4.5 Checks

81 rules in 13 families. The full catalogue, with what each reads, its fix control and its draft words, is SX 5.3;
this section fixes the semantics, the families and the changes.

| Severity | Meaning | Counted as |
|---|---|---|
| **Error** | the outputs it blocks are not computed, nor anything that needs them (4.4.5); the rest of the project is (R4) | an error |
| **Warning** | computed, but probably a mistake or a risk | a warning |
| **Info** | information to act on, or a state | never an error |

| Family | Ids | Covers | Raised by |
|---|---|---|---|
| T tables and layout | T-01 to T-08 | a missing table (fixes from the header signature), a missing column (a rename fix when it differs only in case, spaces or punctuation), a repeated setting, an unknown column or setting (Info), the layout gate (4.2.6), a copied table (Info) | the shell's generic table problems, carrying StationX's ids through its layouts (T-01, T-02); the core |
| C cell values | C-01 to C-06 | text for a number, a blank required value, an error value, an impossible value, formulas in manual calculation (Warning, "Convert to values"), an unknown choice | the shell's stage 1 through `ValueRules` (C-01 to C-03, C-06); the core (C-04, C-05) |
| G settings | G-01 | tolerance missing or outside 0 < t ≤ 1 m: Warning, 0.030 m used | core |
| H road axis | H-01 to H-06 | start incomplete; fields that do not fit the type; length ≤ 0; a clothoid joint's radius against its neighbour (Warning); "No." blank or shared; no elements | core; H-05 also as the shell's duplicate-key problem |
| V profile | V-01 to V-08 | shared station; a curve on the first or last PVI; a curve passing a PVI; overlapping curves; a missing curve value; an unused value (Warning); fewer than two PVIs; an angle point (Info) | core |
| X road surface | X-01 to X-05 | shared station; slopes that do not fit the shape; a needed station outside the rows (blocks that consumer only); surfacing; a slope over 12 % (Warning, draft threshold) | core |
| A secondary axes | A-01 to A-06 | no axis; side against offset (only under D-X6 A or B); shared station; a station outside a varying offset; an offset reaching the centre of curvature; an unknown axis | core |
| P placements | P-01 to P-08 | name blank or shared; a station outside the road axis (plan only) or the profile (elevation and levels); a skewed point beyond the axis's ends; skew of 90° or more (Error) or over 45° (Warning, draft); an unknown section; missing level data (that support's levels only); a monolithic support with a bearing height (Warning) | core |
| S sections | S-01 to S-10 | **S-01, a point's side against the sign of its dX (R13)**; loops under three points, crossing, voids outside or overlapping (outline only, never the points); coincident points (Warning); "No." blank or shared; a section defined twice; template parameters; a mixed role or template; an unused section (Info) | core |
| L levels | L-01 | **a height that differs from the drawing beyond the tolerance: Info, never an error (R14)** | core |
| R results | R-01 to R-05 | out of date (Warning); changed by hand (Warning, rewrite confirmed); none yet (Info); stamp unreadable (Warning); a user's sheet with the name (Info, results go to a new name) | `mbi.stationx.ui`, through `IResultSheets.Inspect` |
| W workbook | W-01 to W-06 | Protected View, read-only, AutoSave, legacy shared, protected sheet, protected structure | the shell (D-S4) |
| I LandXML | I-01 to I-11 | file, units, alignment, curve type, element type, gap, kink, printed end point, station equations, no profile (Info), a circular curve's length (Warning) | the reader (4.7) |

The two rules the owner's rulings name:

| Id | Rule | Sev. | Blocks | Fixes | Draft wording |
|---|---|---|---|---|---|
| S-01 | a point's side and the sign of its dX disagree; dX = 0 agrees with either side | Error | the section, and the points of every placement that uses it | "Set side to Left"; "Change dX to +0.250" (each clears it; neither changes the other field silently) | "Point 38 of SEC06 is set to Right, but its dX of -0.250 is to the left." |
| L-01 | the height from current levels differs from the height in drawing by more than the matching tolerance | Info | nothing | "Go to" the support | "A1 differs from the drawing by +0.600 m: 7.900 m from current levels, 7.300 m in the drawing." |

A difference within the tolerance is shown as "Matches" and is not a finding.

- **Every finding carries the control that fixes it** (R4). A fix that writes says what it writes. Where only the user
  knows the value, the fix goes to the field, focused. Where no fix exists on purpose, the rule says why (W-01, W-04,
  T-07).
- **Rule ids are stable**: they are printed on the result sheets, so a retired id is never reused.
- **Wording** is draft, for stage 2, under the writing guide #99 names (Supabase's `copywriting.mdx` at the pin: what
  went wrong, then how to fix it; verbs on buttons; sentence case; no apology), which agrees with Xadd-in's voice rules
  (`mbiXaddin/Core/UI/CommandDialogCopy.cs:13-17`). Stations appear as `1+200.000` in SX's draft messages and as
  `1200.000` in its tables: stage 2 picks one display rule for tables, messages and the Report alike (CR-O7).
- **When they run**: the project's rules (T, C, G, H, V, X, A, P, S, L) on every read, pure, on the snapshot; R on open,
  after Write and, for R-01, in memory after every input change; W on open, on activation and before every write; I when
  a file is chosen, before anything is written.

### 4.6 Results: the Report and Points sheets

Two sheets, "StationX Report" and "StationX Points" (draft), named with the product because plain "Report" and
"Points" are common sheet names, and a user's sheet is never overwritten. Both open with the same stamp block in rows
1 to 9, then their tables; every table on them is an Excel table (`StationX_ReportLevels`, `StationX_Points` ...), so
a user can filter it and refer to it by name.

**The Report**, blocks in order, each with a title row (columns in SX 6.2): 1 summary (counts by severity; one line per
output not calculated, with the rule ids that block it); 2 levels at supports; 3 heights at supports (R14: pier top,
founding level, foundation thickness, top of foundation, height from current levels, height in drawing, difference
current minus drawing, reading "Matches" or "Differs"); 4 placements (station, axis, offset in the table sign, skew,
section, E, N, section-line azimuth, reference elevation); 5 the road axis per element; 6 the profile per PVI; 7 the
findings as worded at calculation time. Blocks 2 and 3 split the level comparison so each prints one page wide; stage
2 may arrange them otherwise.

**The Points sheet**, one table: placement, its station, section, loop, role, No., name, side, dX (table sign), dY, E,
N, Z, the point's own road station and offset, and "Not calculated". Order: placements by station, then name, then
loop, then No.; deterministic, so two writes of the same inputs give the same sheet.

Values are doubles at full precision, shown through a handful of number formats (a workbook holds only 200 to 250
custom formats, `facts-excel.md` 6.3). A value not calculated is an empty cell with the blocking rule ids under "Not
calculated", never a zero (R4).

| Stamp row | Label (draft) | Value |
|---|---|---|
| 1 | StationX results | the sheet's identity marker, visible |
| 2 | Project | the project name |
| 3 | Calculated | local time with its UTC offset, ISO 8601 text (`2026-12-03T14:05:12+03:00`), so no date format or regional order changes it (`facts-excel.md` 6.5); from the UI layer, since the core has no clock |
| 4 | Input fingerprint | 64 hex digits: the shell's workbook fingerprint of the StationX tables the grids were computed from (3.6.6) |
| 5 | Output fingerprint | 64 hex digits: SHA-256 of the canonical text of this sheet's table values as read back after writing |
| 6 | Versions | module version, calculation version, table layout version, each template's id and version |
| 7 | Matching tolerance | the tolerance used for "Matches" and "Differs" |
| 8 | Workbook | the workbook's name when written |
| 9 | (note) | "Written by StationX and rewritten whole by Write result sheets. Edits here are lost." (draft) |

- **Out of date** (R-01): the current input fingerprint or calculation version differs from rows 4 or 6.
- **Changed by hand** (R-02): the values read now hash to another output fingerprint than row 5. It is computed from
  what Excel returns after the write, so it holds even if Excel stores a value differently from the double sent
  (`facts-excel.md` 3.9; SP-X5 measures it).
- **Limit**: the sheets are not locked (R2), so the stamp reveals an accidental edit, not a deliberate one.

Rewrite rules, all inside `IResultSheets.Write` (3.6.9):

1. Write is explicit and rewrites both sheets whole (R3); it never activates or selects a sheet and, like any write,
   clears Excel's undo list.
2. A result sheet is StationX's when its name matches and its stamp is readable. It is rewritten without a question
   unless R-02 holds, which asks first. A same-named sheet without a stamp is never touched: the results go to
   "StationX Report (2)" and the user is told (R-05).
3. **The sheet and its tables are kept**: each table is resized and its body overwritten in blocks
   (`WorksheetRenderer.cs:299-343`), so the tab order, page setup and every reference into a table
   (`StationX_Points[Z]`) survive. Deleting and re-adding the sheet would break every reference into it, and the
   renderer's `ClearSheet` deletes every table on it (`facts-excel.md` 6.3). On the Report, a block that grows or
   shrinks first inserts or deletes whole sheet rows in the gap below its table, so the blocks under it move intact
   (inference; SP-X2 checks it). Only when a newer StationX changes a result table's columns is that table cleared in
   place and created again, and the user is told.
4. Page setup on every write, between `PrintCommunication = False` and `True` (`facts-excel.md` 6.4): landscape; one
   page wide and as many tall as needed; each Report block on a new page; the Points header row as print title; the
   project name and `&A` in the header; in the footer the calculation time and a short input fingerprint as literal
   text, because `&D` and `&T` print the time of printing, then "Page &P of &N". The paper size stays the user's.
5. The bulk write runs inside the renderer's fast-write scope (`WorksheetRenderer.cs:58-98`), whose `EnableEvents = False`
   is accepted for this one bounded write on StationX's own sheets, never for an input edit (3.6.9; K10).

A user's formula into a result table keeps working after a rewrite, but its row may then hold another point (risk RK21); the
note in row 9 and the deterministic order are the mitigation.

### 4.7 LandXML (D-X2)

D-X2's recommended option A puts the reader in phase 1 (R15's Civil 3D test needs it) and the import action as the last
piece of phase 1, so nothing waits for it. LandXML 1.2's facts are `facts-geometry.md` 6, from J-LandXML 1.8 and the
InfraModel subset, because the official schema host refused every connection. The mapping (SX 7.2 in full):

- Metres only (`Units/Metric`, `linearUnit` and `elevationUnit` "meter"); anything else is I-02 and nothing is imported.
- One `Alignment` chosen by the user; `staStart` gives T1's start station; the first element's `Start` ("northing
  easting", north first, so swapped) gives T1's E and N; the start azimuth is **computed from coordinates**, never read
  from `dir`, whose sense of rotation is not stated.
- `Line` gives Straight; `Curve` with `crvType` "arc" or absent gives Arc (`radius`, Turn from `rot`, `length` as arc
  length); `Spiral spiType="clothoid"` gives Clothoid ("INF" as a blank radius). Chord-defined curves (I-04), the other
  spiral types, irregular lines and chains (I-05) and station equations (I-09; StationX stations are measured
  distances) refuse that alignment.
- `ProfAlign`: `PVI`, `ParaCurve`, `UnsymParaCurve` and `CircCurve` map to T4; a circular curve is defined by its radius,
  its `length` only checked under both readings (I-11). `ProfSurf` and `Superelevation` are not imported (crossfall from
  Civil 3D is R12's future direction).
- Every printed coordinate is a check, never a definition: a gap over 1 mm (I-06), a kink (I-07), or a printed end
  point 1-10 mm off (Warning) or more (Error, I-08), all draft thresholds.

The reader parses with `DtdProcessing.Prohibit`, no resolver and a size limit, because the file is untrusted (I-01).
The import (SX 7.4): file dialog; the user chooses an alignment and a profile; a preview says what will be replaced,
with every I finding, and an Error stops there; confirmed, it replaces T2's body, T1's four start rows and T4's body
through `ReplaceBody` as one edit batch, so one undo step restores the three tables (3.6.7); offsets, sections and
placements are untouched, and the checks say what moved stations do to the placements.

### 4.8 Tests

Written first, watched failing, output kept (`tests/TESTING.md:9-11`); every decision extracted into a pure class and
tested there (`:37-40`); one failure test per external resource, here Excel saying no, against the shell's fake
session (`:76-80`).

| Project | Target | Holds |
|---|---|---|
| `tests/StationX.Core.Tests` | `net8.0`, and `net48` run as x86 and as x64 | vectors, properties, edge cases, golden projects and grids, the reader, every rule, migrations and the gate (G11), the LandXML reader, the budget test |
| `tests/StationX.Ui.Tests` | `net48` | every rule id mapped to words, subjects, blocks and a fix kind; `ValidateAsync` on snapshots; the writer's grids and project creation against the shell's fake session (conflict, busy, refused write, a hand-edited result sheet) |

Both use the repository's xUnit set (xunit 2.9.2, `tests/Core.Tests/Core.Tests.csproj:13`). Three runtimes because the
add-in runs in 32-bit and 64-bit Excel on .NET Framework, whose 32-bit JIT is not `net8.0`'s, and the size of any
difference was never measured (`facts-geometry.md` 9.4). Whether the hosted runner can run the x86 leg is SP-X7.

- **Vectors.** The ten files of `out/stationx-design/geometry/vectors/` (105 cases, 1,906 comparisons; schema
  `stationx-geometry-vectors/1`; `facts-geometry.md` 9) move into `tests/StationX.Core.Tests/vectors/`, the two
  sample-bridge files after the transform D-P1 decides (recommended: a rigid motion to a synthetic origin applied by
  the study's generator, which recomputes the expected values). One data-driven theory per file; every expected field
  compared with its tolerance kind; a case that expects an error passes only when the core reports that outcome. The
  generator scripts stay in the study folder, because they read the owner's workbooks, which never enter the
  repository.
- **Golden projects.** Each bridge typed as the eight tables (raw grids in a JSON fixture, sides as words, offsets in the
  table sign, skews explicit), with neutral names ("Sample bridge 1"), run through reader, calculation and result grids.
  Expected values are the vector files' model values; the workbooks' own numbers are information, never asserted. SEC06
  must end blocked by S-01 with every other output computed.
- **Properties** (13; seeded generators written in the test project, 200 cases each, the seed printed on failure):
  forward then inverse; continuity at element ends; heading change equals the integral of curvature; a rigid motion
  moves every point rigidly; mirroring the curvatures mirrors the plan; a reverse clothoid as two rows equals the single
  element; elevation continuous and grade continuous except at angle points; crossfall rise linear on each side of the
  crown; an orthogonal section's stations and offsets; shear; the level identities; the fingerprint's invariances (the
  shell's function, tested in `Platform.Tests`); fixes clear their issue. FsCheck.Xunit 3.6.0 (BSD-3-Clause, fits xunit
  2.9.2) is the step up only if shrinking proves needed.
- **Edge cases**, each a named test (SX 8.6): stations at and 0.5e-9 m or 2e-9 m beyond element ends; a zero-length and a
  1e-6 m element; the egg-shaped and nearly circular clothoids and a spiral angle of π/2; voids touching, outside,
  overlapping or orphaned; dX = 0 with each side; SEC06's point 38 with each of its fixes; a curve ending exactly at the
  next PVI; an angle point; a one-slope row beside a two-slope row; an offset reaching the centre of curvature; a skewed
  section across an element end; points before, after and at a centre of curvature; blank rows, extra and reordered
  columns, sorted rows (identical fingerprint and results); "12,5", an error cell, a formula; the version missing, older,
  newer; a name clash at creation.
- **Golden results**: the Report and Points grids of each golden project and of one synthetic project that uses every
  element, curve, shape and section kind, stored as JSON, regenerated only by an explicit tool, every change read in its
  pull request.
- **Budget**: a synthetic project at phase 1's upper size (50 elements, 30 PVIs, 100 placements of 40 points, a third
  skewed) read, checked and calculated; the time reported in CI and asserted (100 ms, an estimate) only on the owner's
  machine.
- **What code cannot test**: the Excel layer, by a written script run by hand in 32-bit and 64-bit Excel before each
  release (create, edit in the window, edit by hand in every way of `facts-excel.md` 2.3, Protected View, read-only,
  AutoSave, a protected sheet, Write, rewrite, print preview); the window, through the gallery, state by state
  (3.13); and the six mutations of `facts-geometry.md` 9.4, applied once by hand to the C# core on a scratch branch,
  each recorded turning the vectors red.

### 4.9 What this section changes in SX

The core is one namespace with names that cannot collide with the platform's, and a code rule against bare-segment
qualification (CR-O1); the marker is gone, tables are found by name then header signature, and 2.7's marker row is
deleted (CR-S5); the fingerprint is the exact-bits one (SR-f); fix suggestions map to the shell's three fix kinds,
not `IModuleAction` (CR-S7); the layout gate is StationX's own, aligned with T-05 to T-07, and the availability rows
for Editing and Calculation now include T-05, which SX's own T-05 row already blocked (CR-S4); SX 2.8's update-cadence
claim is corrected (CR-O5) and 2.8 depends on D-M6 (CR-S18); result sheets go through `IResultSheets`, which refuses
while edits wait or the grids are stale (CR-M1); the result grids are plain data in the core, so the golden grids run
on three runtimes; the sample bridges enter the repository only through D-P1 (CR-S19); SX's D1 to D8 are D-X1 to D-X8
and the reasons of D-X3, D-X4, D-X5 and D-X7 are restated without the old workbooks (CR-S14, 6.1); one station display
rule is stage 2's (CR-O7); SX-R12 and SX-R13 are closed (3.6.10, CR-M1); SX 10's intake is merged into 3.14 to 3.17; and
SX-5 is split into the walking skeleton SX-W and SX-5 (section 5).

## 5. The delivery plan

> Kept as written; not updated after 2026-12-05. The live plan is the milestone "StationX phase 1", one issue per item.

### 5.1 How the work is cut, built and recorded

- **A piece** is one change that merges on its own. It starts with failing tests whose output is kept
  (`tests/TESTING.md:9-33`), is split before review when it passes 1,000 changed lines outside tests and fixtures (the
  review skill), says what the owner sees when it lands (or that nothing is visible), passes the review gate of Xadd-in's
  review profile, and **the owner merges** (CR-S17). Every line cited at `b3a4b11` is re-located on the `main` the piece
  branches from (0.3).
- **Interface pieces** pass design-the-experience's stages 2 to 6 for their surface (reference map, gaps closed, mock-up
  in the real harness, critical review, the owner's choice from the picture) before their code is written. Non-visual
  pieces start after their spike (CR-S12).
- **Before the window exists**, the shell host keeps one editing session per module and workbook (3.6). Until SH-6
  lands, `IShell.OpenOrActivate` opens that session without a window in Developer builds, and StationX's developer
  commands drive it and write its findings to the log. The public build never reaches it, because StationX is Dark
  (D-M3). No throw-away API is added for this.
- **Recording** (CR-S18): once #98 and #99 have merged, piece R-0 opens the milestone "StationX phase 1" with one issue
  per piece, spike and owner question, and `Study: <surface>` issues for the interface surfaces (#99 section 6). Each
  question is asked on its own, in Arabic, with the recommended option first (the owner's rule), and its answer is
  recorded on its issue.
- **Estimates** are working days for one developer who knows the code, on the owner's machine; all are estimates.

### 5.2 What the plan waits for

| Waits for | Owner of it | Holds up |
|---|---|---|
| #33, #79 and #80 merged (the same ribbon, state, boot and csproj files; #80 deletes `BootPresentation.cs`) | their PRs | M1, and every piece touching `mbiXRibbon.cs`, its designer, `AddinState.cs` or `Bootstrapper.cs` |
| #98 and #99 merged (the record and design profiles) | their PRs | R-0; stage 2 of every interface piece (ST, SX-6, SX-7, SX-8) |
| the owner's answers (6.1), each before the piece it blocks | the owner | the pieces named in 6.1 |
| the owner's Civil 3D LandXML export with a coordinate table (R15; the decisions file's to-do list) | the owner | SX-4's second test (0.5 d when it arrives) |
| Oxygen's generated C# | Oxygen | nothing: the interim provider paints (3.8); switching is about 1 d later |

If #33, #79 and #80 have not merged when SX-3 ends, SX-4 and the spikes move ahead of M1, and the first results in Excel
move by the same amount.

### 5.3 The programme

One developer, in this order, so the order is the critical path. "Owner sees" names what the owner can look at when
the item lands; bold rows are the points where the owner sees StationX work for the first time in a new form.

| # | Item | Days (estimate) | Cumulative | Owner sees |
|---|---|---|---|---|
| 1 | R-0 Record the plan | 0.5 | 0.5 | the milestone, its issues, the questions as issues |
| 2 | SX-1 Core geometry | 4-6 | 4.5-6.5 | **the CI log: 105 vector cases on three runtimes; both bridges' support tables regenerated by the C# core** |
| 3 | SX-2 Sections and templates | 3.5-5 | 8-11.5 | outline pictures of SEC06 and of each template |
| 4 | SX-3 Project model | 5-7 | 13-18.5 | **for each sample bridge typed as the eight tables: the Report and Points grids and the findings list, as files** |
| 5 | M1 Module system, first piece | 8-10 | 21-28.5 | **a Developer build: the Module toggle, the tab, the StationX group and its placeholder; the public build unchanged** |
| 6 | SP-E1 Excel spike, part 1 | 1.5-2.5 | 22.5-31 | the spike's record |
| 7 | SX-W Walking skeleton | 4.5-6.5 | 27-37.5 | **in Excel: both bridges typed into tables, the Report and Points sheets written with their stamp** |
| 8 | SP-E2 Excel spike, part 2 | 4-5.5 | 31-43 | the spike's record |
| 9 | SP-S Shell spike | 7-9 | 38-52 | the spike's record; keyboard and DPI answers |
| 10 | ~~SX-4 LandXML reader~~ not in phase 1 (D-X2, 6.4) | 2.5-3.5 | 40.5-55.5 | the published clothoid example reproduced to 1 µm |
| 11 | M2 Module system, second piece | 3-4 | 43.5-59.5 | a switch row turning StationX off in a test build |
| 12 | M3 Separate-add-in spike (D-M10 A) | 2-3 | 45.5-62.5 | the spike's record |
| 13 | U-1 Updater purge rules under test (D-M11 A) | 1.5-2 | 47-64.5 | tests where none existed |
| 14 | U-2 RSA verifier lifted (D-M12 A) | 1 | 48-65.5 | nothing visible |
| 15 | SH-1 Platform runtime | 5-7 | 53-72.5 | nothing visible; `Platform.Tests` in CI |
| 16 | SH-2 Edit model | 6.5-9 | 59.5-81.5 | nothing visible; tests |
| 17 | SH-3 Validation and findings | 3-4 | 62.5-85.5 | nothing visible; tests |
| 18 | SH-4 Excel layer | 7-9.5 | 69.5-95 | the layer's Excel script, recorded |
| 19 | SX-5 StationX on the editing session | 3-4 | 72.5-99 | **in Excel: a project created, a hand edit noticed and checked, an upgrade, the result sheets rewritten** |
| 20 | SH-5 Drawing core (D-P2 A or B) | 6-8.5 | 78.5-107.5 | nothing visible; tests |
| 21 | G-1 Gallery | 5.5-7.5 | 84-115 | the gallery with the add-in's dialogs |
| 22 | ST Design stages for the shell's surfaces | 6-10 | 90-125 | **the window's mock-ups in the gallery, for the owner's choice** |
| 23 | SH-6 The window | 6-10 | 96-135 | the window with fake content in the gallery and, empty, in Excel |
| 24 | SH-7 Per-monitor DPI (D-S2 A) | 4.5-6.5 | 100.5-141.5 | the window sharp across monitors at 100 %, 150 % and 200 % |
| 25 | SH-8 Regions | 7-10.5 | 107.5-152 | sidebar, header, actions and status bar with fake content |
| 26 | SH-9 Body blocks | 8-11 | 115.5-163 | the editable table, fields and finding cards with fake content |
| 27 | SX-6 The StationX window | 12-18 | 127.5-181 | **the StationX window editing a sample project in Excel** |
| 28 | SH-10 Side pane and canvas (D-P2 A or B) | 7-9.5 | 134.5-190.5 | the pane and canvas with fake scenes |
| 29 | SX-7 Drawings (D-P2 A or B) | 7-11 | 141.5-201.5 | **plan, longitudinal section and cross-section of both bridges, following edits** |
| 30 | ~~SX-8 LandXML import (D-X2 A)~~ not in phase 1 (D-X2, 6.4) | 3-5 | 144.5-206.5 | the owner's Civil 3D file imported into a project |
| 31 | SX-9 Release readiness | 2-3 | 146.5-209.5 | the release candidate's record |
| | **Total, with every recommended option** | **146.5-209.5** | | |
| | **Total after the owner's answers (6.4): items 10 and 30 removed** | **141-201** | | |
| | SH-11 Printing, only under D-P2 B | 2.5-3.5 | | |

By group: StationX 46.5-69 d; the module system 15.5-20 d; the shell 60-85.5 d; the spikes 12.5-17 d; the gallery and the
shell's design stages 11.5-17.5 d; recording 0.5 d (estimates). The critique's sum was 137-195 d (CR-S16); this plan adds
the shell's design stages, which nobody had estimated, and the work the critique's own fixes need, and removes printing
and the Office-theme signal from phase 1.

What other answers change (estimates): D-P2 C removes items 20, 28 and 29 and SP-S7, 21-30 d; D-P2 B adds SH-11; D-X2 B
removes SX-8 (3-5 d), D-X2 C removes SX-4 and SX-8 (5.5-8.5 d); D-S2 B saves 3-5 d now; D-M10 B or C removes M3 now
(2-3 d); D-M11 and D-M12 B or C remove U-1 (1.5-2 d) and U-2 (1 d); D-P3 B saves about 2 d in total but moves the first
results in Excel from 27-37.5 d to about 75-100 d. The other options' costs are in 6.

The critique estimated a walking skeleton after about 15-22 d (CR-S16 c), as a command with no module system. Here it
lands at 27-37.5 d, because a host command naming StationX types would break loading rules L1 and L5 (2.4.2) and need
the packaging M1 proves; so the skeleton is the module's own Developer-build command, after M1 (disposition in 8).

### 5.4 The pieces

Each piece names its scope, what the owner sees, when it is done, its estimate and what it waits for. Guard ids are
2.9's; spike ids are 7.3's.

**R-0 Record the plan** (0.5 d; waits for #98 and #99). The milestone "StationX phase 1"; one issue per item of 5.3, per
spike and per question of 6.1, each linking the section of this document it rests on; `Study: <surface>` issues for
the Module tab, the window and StationX's surfaces. Done when every item and question has its issue. SX-1 does not wait
for it.

**SX-1 Core geometry** (4-6 d; D-P1 answered: the bridges' coordinates are committed as they are, 6.4). The `mbi.stationx.core` project
(BCL only, `net48;net8.0`, C# 7.3, `<Version>$(addinVersion)</Version>`); road axis with the inverse, profile, road
surface, secondary axes, placement, level comparison (4.4.4); `tests/StationX.Core.Tests` with its x86 leg. Owner sees: the
CI log with 105 cases and 1,906 comparisons passing on `net8.0`, `net48` x64 and `net48` x86, and both bridges' support
tables (`facts-geometry.md` 8.2-8.3) regenerated by the C# core in the pull request. Done when every vector file passes
on the three runtimes, the geometry properties and edge cases of 4.8 pass, the six mutations are recorded, and CI shows a
non-zero test count. Before M1 exists the project is in the solution but not referenced by the add-in.

**SX-2 Sections and templates** (3.5-5 d with two templates; waits for D-X5 and D-X7). Loops and roles, `ShapeRules`
(S-02 to S-05), `ISectionTemplate`, `SectionCatalog` and the first templates. Owner sees: outline pictures written by the
tests as SVG, of SEC06 typed as points and of each template at its default and extreme values, attached to the pull
request for the owner's engineering review (risk RK24). Done when shape properties, void edge cases, each template against a
hand-typed equivalent and each template at its parameter limits pass.

**SX-3 Project model** (5-7 d; waits for D-X3, D-X4, D-X6, D-X8, D-M6). `StationXLayout` version 1, `TableFrame`,
`ValueRules`, `ProjectReader`, the checks of families T, C, G, H, V, X, A, P, S and L, the availability graph,
`ProjectCalculator`, `ResultGrids`, the migration mechanism with a test-only step, and the gate (G11). Owner sees: for
each bridge typed as the eight tables, the Report and Points grids as files and the findings list (S-01 on SEC06 with
its blocks; L-01 at both abutments of each bridge; V-08 at bridge 2's angle point). Done when the golden projects and
grids match, every rule has a positive and a negative case, fixes clear their issue, and the pipeline gives identical
results under `en-US`, `de-DE` and `ar-EG`.

**M1 Module system, first piece** (8-10 d; waits for #33, #79, #80, D-S7, and the defaults D-M2, D-M3, D-M7 to D-M9).
MS 9.1 as amended by section 2:

- New: `platform/mbi.platform` with the contract (2.2.2), `IModuleHost` with `Log`, `Dialogs`, `Ui`, `ShutdownToken`,
  `HostVersion` and `TryGetService` (2.2.3), `ModuleRuntime`, `IModuleLoader`, `ProbingPathLoader`, `ModuleGuard`,
  `ModuleFailureReason`, `IModuleFailureReporter`; `mbi.stationx.ui` with `StationXModule`, whose "open" shows a host
  dialog saying the module loaded and is not built yet; the core gains nothing new (SX-1 made it); `tests/Modules.Tests`.
- Host: the pure files (`Core/Modules/ModuleCatalog.cs`, `ModuleAccessPolicy.cs`, `ModuleStatus.cs`, `StartupAudit.cs`;
  `Core/UI/ModuleButtonView.cs`, `OptionalTabRule.cs`; `ShouldReduceTab` beside the setup presentation), each linked into
  its test project; `IAddinState.Modules` by the state guide's six steps; `ModuleCommand`, `ModuleSession`; under
  `mbiXaddin/PlatformBridge/` (D-S7 A) `ModuleBridge` and `ModuleHostAdapter`; the designer items; the shared toggle
  helper; `HasOwner`; the start-up audit; three `ProjectReference`s; guides (Startup guide section 10, the Conventions
  checklist, `Project_Map.md`, `tests/TESTING.md`).
- Spikes inside: SP-M1 (with the multi-targeted core, CR-O12), SP-M2 with SP-X7 (the x86 test leg), SP-M3, SP-M4, SP-M6.
- The release step G12 in `.github/workflows/release.yml` (CR-S17).

Owner sees: a Developer build with "Module" beside "Repository", the tab, the StationX group and its placeholder dialog;
the public build unchanged. Done when (MS 9.2 as amended): the add-in compiles with Visual Studio's MSBuild `/t:Compile`
with no error; the release dry run lists the three DLLs with digests and G12 passes; every test project passes with a
non-zero count, G1a, G1c, G2 to G10, G13, G14, G15 and G18 green, each failing first run kept in the pull request; no
`mbi.` assembly is loaded at the end of `FinalizeStartup` in 32-bit and 64-bit Excel, and all three after the first press,
with their times logged; the renamed-DLL failure path shows one dialog and one Error; MS 9.3's manual script passes in
both bitnesses; guides updated in the same pull request; **the owner merges**. Sized before review: if it passes 1,000
changed lines it is split into (a) the platform contract, runtime and loader with `Modules.Tests` and (b) the host wiring,
ribbon and guides.

**SP-E1 Excel spike, part 1** (1.5-2.5 d; on a branch that never merges). `facts-excel.md` 7.2 questions 2 (which
operations clear Excel's undo list, a plain read first), 8 (`Value2` shapes), 14 (result sheets), the rewrite's cost
from question 11, SP-X2 and SP-X5. Done when each answer is recorded on its issue, with D-S5 re-asked if a read clears
the undo list (risk RK4).

**SX-W Walking skeleton** (4.5-6.5 d; waits for SX-3, M1, SP-E1, D-X1). The first part of the editing and Excel layers,
built in their final places so nothing is thrown away but one command:

- `mbi.platform.editing`: `CellValue`, `ColumnSpec`, `TableSchema`, `RowSnapshot`, `TableSnapshot`, `WorkbookSnapshot`,
  header mapping, coercion and the exact-bits fingerprint (3.6.1, 3.6.3, 3.6.6), tested in `Platform.Tests`, which this
  piece creates.
- `mbiXaddin/PlatformBridge/`: `ITableStore.Locate` by name and `Read` (3.6.3), and the result-sheet writer (3.6.9).
- `mbi.stationx.ui`: the layouts mapped to `TableSchema`; a Developer-build-only command "Write result sheets
  (developer)" that reads the eight tables once, runs the core and writes the Report and Points sheets with their stamp.
  The host offers the reader and the writer to it through `IModuleHost.TryGetService<T>` in Developer builds only.

Owner sees: in Excel, both bridges typed into StationX tables and the two result sheets written, rewritten and printed
to preview. Done when the Excel script's read and write rows pass in 32-bit and 64-bit Excel, the stamp's fingerprints
match a second run, and a hand edit to a result sheet is reported as R-02.

**SP-E2 Excel spike, part 2** (4-5.5 d). `facts-excel.md` 7.2 questions 1, 3, 4, 5 (co-authoring, about 1 d, needs a
Microsoft 365 account), 6, 7 with SP-S9, 9, 10 (now the hashing cost only), the rest of 11, 12 with SP-X1, 15 and 16;
SP-X3 and SP-X6; SP-X4 only under D-X1 B or C. Questions 13 and 17 are dropped: no hidden store is used (4.2.5) and no
result sheet is protected (R2). Done when each answer is recorded and the editing pieces' open points are closed or
re-planned.

**SP-S Shell spike** (7-9 d). SP-S1 keyboard (1-1.5), SP-S2 DPI contexts (0.5-1), SP-S3 lifecycle, with whether a write
inside `WorkbookBeforeClose` is accepted (0.5), SP-S5 the sidebar list (1), SP-S6 native controls in a Per Monitor v2
window (1-1.5), SP-S7 drawing cost (1, under D-P2 A or B), SP-M5 the `ThreadException` handler (0.5), and
`facts-ui-build.md` 9 questions 3 (focus after a write, 0.5), 4 (Excel busy, 0.25), the rest of 11 (accessibility
defaults in Excel's domain and a screen-reader pass, 0.5-1) and 14 (hand-written configuration keys beside generated
redirects, 0.25). SH's 10-11 d less SP-S4 (deferred with the dark pack), SP-S8 (only under D-P2 B), the build questions
M1 settles and question 16, which the harness study settled. Done when keyboard option A or B is chosen (3.2.7), the DPI
route is confirmed or D-S2 is asked again, and the lifecycle facts are recorded.

**SX-4 LandXML reader** (not in phase 1: the owner answered D-X2 "no", 6.4; kept here for a later phase) (2.5-3.5 d, plus 0.5 d when the owner's export arrives; waits for D-X2 A or B). 4.7's reader in
`mbi.stationx.core.landxml`. Owner sees: the J-LandXML p.63 example reproduced to 1 µm from a fixture recreated from its
published values; later the owner's export against its coordinate table (R15). Done when the published example, a
write-then-read round trip of `alignment.json`'s axis, every I rule and the refusal of a file with a DTD pass.

**M2 Module system, second piece** (3-4 d; waits for D-M1 and the defaults D-M4, D-M5). `ModuleSwitchRule` and
`ModuleSwitchReader` (2.5.4), their state wiring, the stop path (`StopIfActivated`, `ModuleRuntime.Stop`, `CloseAll`,
which closes nothing until windows exist), the unclean-exit marker with the boot time (2.6.4), the telemetry events
(2.6.7). Owner sees: in a test build, a switch row with `IS_ACTIVE = 0` disables the StationX button with its reason
after a sync; after a forced end of Excel the next press shows the one-time notice, and after a restart of Windows it
does not. Done when G16 and G17 pass with their failing first runs kept, the reader runs against real SQLite in
`SyncDb.Tests`, an installed build ignores the row (checked with the previous release), and **the owner merges**.

**M3 Separate-add-in spike** (2-3 d; D-M10 A). SP-M8: MS 7.3's unknowns (C9a-e), on a branch that never merges,
including whether every Xadd-in update raises a new trust prompt. Done when Exit B's cost (2.8) is confirmed or
re-estimated.

**U-1 Updater purge rules under test** (1.5-2 d; D-M11 A). The rules of the updater's purge
(`UpdateService.cs:303-312`, `:419-465`) lifted into a pure class with tests, behaviour unchanged. Done when the tests
fail against a deliberately wrong rule and pass against today's.

**U-2 RSA verifier lifted** (1 d; D-M12 A). The signature check moved out of `LicenseService` into a reusable pure class
with its own tests, the licence path unchanged. Done when the licence tests pass unchanged and the verifier has its own.

**SH-1 Platform runtime** (5-7 d; waits for SP-S, D-S1). `mbi.platform.hosting` and the shell host: `IShellHost`,
`IShell`, `IHostServices`, the session registry keyed by module and workbook, `CloseAll` and `Shutdown` without windows
(3.5.1); the non-visual part of the module-facing API (`IShellContentFactory`, `IShellContent.Tables`, `ValidateAsync`,
`OnModelChanged`, `IShellContext` without its visual members); `IShellDispatcher`, `IBackgroundRunner` and the thread
checks (3.11); `ShellGuard` and the area and faulted states (3.12); `IModuleHost.Settings`, `Background` and `Shell` in the
host adapter, with the settings store (2.2.3); its tests in `tests/Platform.Tests`. Owner sees nothing in Excel. Done when the pure
tests and guards pass and a fake module's session opens and closes in the tests.

**SH-2 Edit model** (6.5-9 d; waits for SH-1, SP-E2, D-S3, D-S5). The rest of the table adapter's pure half (keys of
several columns, re-keying, problems, cell writes), `IEditService` with batches, order, waiting edits and their
re-submission triggers, the close-path rules of 3.2.4, undo and redo with the refusal over manual changes (3.6.4 to
3.6.7), all against an in-memory table store. Owner sees nothing in Excel. Done when the pure tests cover every outcome of
3.6.4, every row of 3.6.5 and every refusal of 3.6.7, and the guards pass.

**SH-3 Validation and findings** (3-4 d; waits for SH-2). The two-stage pipeline with debounce, cancellation and
stale-result dropping; `Finding`, `FindingSet` and its diff; `FixCommand` with its three kinds; counts (3.6.8). Done when
the pure tests pass, including a fix of each kind applied through the edit service.

**SH-4 Excel layer** (7-9.5 d; waits for SH-2, SP-E2, D-S4). Under `mbiXaddin/PlatformBridge/`: the header-signature
`Locate` (3.6.2), `Write` with the proof by key and value, `InsertRows`, `DeleteRows`, `ReplaceBody`, `EnsureTables` and
`ApplyLayoutStep` (3.6.1); the per-workbook events, the own-write guard, the debounce and the activation check (3.6.6);
the anchor source and its refusals (3.2.2); the held-reference rules. Owner sees: the layer's Excel script recorded in
both bitnesses. Done when every row of that script passes, including a write refused while a cell is edited and retried
on the next activation.

**SX-5 StationX on the editing session** (3-4 d; waits for SH-3, SH-4). `ValidateAsync` wired to the core (4.3);
creating a project (4.2.7) and "Upgrade tables" (4.2.6) as actions with their fixes; the skeleton command moved onto
`IShellContext.Results` and the `TryGetService` path removed; developer commands that drive the session until the window
exists. Owner sees: in Excel, a project created, a hand edit noticed and checked with its findings in the log, an older
layout upgraded, the result sheets rewritten. Done when `StationX.Ui.Tests` pass against the shell's fake session
(conflict, busy, a refused write, a hand-edited result sheet) and the Excel script's StationX rows pass in both
bitnesses.

**SH-5 Drawing core** (6-8.5 d; D-P2 A or B). The scene, the double-precision view transform with clipping and culling in
world space, hit-testing and selection (3.7), pure, in `Platform.Tests`. Done when transform, clipping and hit-test
properties pass at grid coordinates near 2.7 million metres.

**G-1 Gallery** (5.5-7.5 d; the harness study's option (d1) and (d3)). Its one-day spike (`harness-study.md` 13), its first
PR with the dialog scenarios (`harness-study.md` 11) and, beside SH-6, the harness parts of its second PR (theme
selector, text snapshots, layout invariants, contrast tests, the state guard, `--check`). Owner sees: `mbi.gallery.exe`
with the add-in's dialogs, and the capture folder. Done when the gallery's tests run in CI and the 150 % and 200 %
equivalence question is answered.

**ST Design stages for the shell's surfaces** (6-10 d; waits for #99, G-1). Stages 2 to 6 of design-the-experience for the
window's 54 elements (3.15) and the states of 3.16: the reference map through #99's source ranking, the gaps closed, the
mock-up built on a branch that never merges and captured in the gallery, the critical review, the owner's choice from
the pictures. D-S6 (the tab strip in a dark theme) returns here with its pictures. Done when the owner has chosen.

**SH-6 The window** (6-10 d; waits for ST, SP-S, D-S1). `ShellWindow` (3.2): creation in the DPI block, ownership by the
anchor, activation and focus rules, the five close paths with waiting edits (3.2.4), cleanup in `OnHandleDestroyed`,
Excel exiting (SP-M7 inside); the keyboard option SP-S1 chose (3.2.7); size and position memory (3.10); the shell's
gallery scenarios. Owner sees: the window with fake content in the gallery and, empty, in Excel. Done when the control
tests at 96, 144 and 192 DPI, the gallery scenarios and the Excel host checks (owner window, minimise, close, switch,
keyboard) pass.

**SH-7 Per-monitor DPI** (4.5-6.5 d; D-S2 A). Rules 1 to 9 of 3.3 and the System aware fallback. Owner sees: the window
moved between monitors at different scales, sharp. Done when the layout and font checks pass at each scale locally
(`--check`) and the fallback is logged once on a forced fallback.

**SH-8 Regions** (7-10.5 d; waits for SH-6). Sidebar, centre header and action row, status bar (3.4.2, 3.4.3, 3.4.5), the
visual part of the module-facing API (sections, actions, status items, navigation, refresh, the shortcut map, 3.5.3), the
theme service and the interim provider (3.8), UI Automation names and live regions (3.9). Done when the gallery scenarios
for every state of these regions pass, with contrast tests, and a screen-reader pass is recorded.

**SH-9 Body blocks** (8-11 d; waits for SH-8). `TableEditor` on `DataGridView`, `Field`, `FindingCard`, `Badge`, `Banner`,
`EmptyState` and `LoadingState` (3.4.3), wired to the edit service and the findings model. Done when the gallery scenarios
for every state of these blocks pass and a paste of a block is one edit batch in the tests.

**SX-6 The StationX window** (stages 4-6 d, build 8-12 d; waits for SX-5, SH-9). Stages 2 to 6 for StationX's surfaces
(3.15), then its sections, grids, actions, status items and every finding with its fix wired, the empty state and New
project, Write, Upgrade tables; the developer command of SX-W removed. Owner sees: at stage 4 the mock-up of every state
with the sample bridges' data (as D-P1 allows); after the build, the window editing a sample project in Excel. Done when
the harness scenarios for every state, the contrast of every state colour, every action's command and the Excel script
pass.

**SH-10 Side pane and canvas** (7-9.5 d; D-P2 A or B). The side pane (3.4.4), `DrawingCanvas` with its buffer and layer
caches, zoom and pan, the canvas's accessible object (3.7, 3.9). Done when gallery scenarios with fake scenes pass and SP-S7's
budgets hold.

**SX-7 Drawings** (stages 2-3 d, build 5-8 d; D-P2 A or B). Plan, longitudinal section and cross-section as scene builders
from the results, in `mbi.stationx.ui`; the drawing roles raised as an Oxygen need (3.7). Owner sees: the three drawings of
both bridges, following edits. Done when the scenes are tested as data (counts, extents, the local origin applied before any
`float`) and the gallery pictures pass review.

**SX-8 LandXML import** (not in phase 1: D-X2, 6.4) (stages 1-2 d, build 2-3 d; D-X2 A). The import of 4.7. Owner sees: at stage 4 the preview with the
published file and with a file that has an Error; after the build, the owner's Civil 3D file imported. Done when the
replace path passes against the fake session and one undo restores the three tables.

**SX-9 Release readiness** (2-3 d). The Excel script run in 32-bit and 64-bit Excel; the module's size and start-up
budgets (D-M7 to D-M9); its kill-switch row prepared; the layout description generated from the code into the repository's
documentation; the release note. Done when the release candidate's record holds the script results, sizes and start-up
times, and the owner decides the release stage (D-M3).

**SH-11 Printing** (2.5-3.5 d; only under D-P2 B). `PrintDocument` with the paper transform and the print palette (3.7),
with SP-S8. Done when a plan prints at 1:200 and 1:500 to a PDF printer with line widths and text sizes in millimetres as
designed.

## 6. The owner's decisions

> Kept as written; not updated after 2026-12-05. Each question has its issue in the milestone "StationX phase 1", and
> its answer, in the owner's words with the date, is recorded there.

Each question is one decision. It is asked on its own, in Arabic, with the recommended option first and marked and
its reason in a line (the owner's rule of 2026-12-01), and its answer is recorded on its issue (R-0). The order below
is the order of the programme item each one blocks, so the owner is never asked something long before it matters.
Effort is in working days (estimate); "Blocks" names the items of 5.3 that wait for the answer.

| # | Id | Question | Blocks |
|---|---|---|---|
| 1 | D-P1 | the two bridges' real coordinates in the repository | SX-1 |
| 2 | D-X5 | the first section templates | SX-2 |
| 3 | D-X7 | loose point sets in sections | SX-2 |
| 4 | D-X3 | the sign of a lateral offset in the tables | SX-3 |
| 5 | D-X4 | the sign of the level difference | SX-3 |
| 6 | D-X6 | R13's rule for other offsets | SX-3 |
| 7 | D-X8 | projects per workbook | SX-3 |
| 8 | D-M6 | upgrading an older project | SX-3, SX-5 |
| 9 | D-S7 | where the Excel code lives | M1, SX-W |
| 10 | D-X1 | where the input tables sit | SX-W, SX-5 |
| 11 | D-P2 | the drawings in phase 1 | SP-S, SH-5, SH-10, SX-7 |
| 12 | D-S1 | one window per module and workbook | SP-S, SH-1, SH-6 |
| 13 | D-X2 | LandXML in phase 1 | SX-4, SX-8 |
| 14 | D-M1 | what per-user enablement means | M2 |
| 15 | D-M10 | when the separate-add-in spike runs | M3 |
| 16 | D-M11 | the updater's purge rules under test | U-1 |
| 17 | D-M12 | the RSA verifier lifted | U-2 |
| 18 | D-S3 | edits Excel refuses | SH-2 |
| 19 | D-S5 | Excel's own undo history | SH-2 (asked after SP-E1) |
| 20 | D-S4 | files that cannot keep a write | SH-4 |
| 21 | D-P4 | displays at 150 % and 200 % for the gallery | G-1 |
| 22 | D-P5 | where the gallery lives | G-1 |
| 23 | D-S2 | per-monitor sharpness if it costs more | SH-7 (asked after SP-S) |

Eight more are defaults (6.2): built as recommended unless the owner says otherwise, and listed with the same fields
so the owner can change any of them.

### 6.1 The questions

#### D-P1. How do the two bridges' real coordinates enter the repository? (CR-S19)

| Option | Effort | Risk | Impact | Maintenance |
|---|---|---|---|---|
| **A. Moved to a synthetic origin (recommended)**: before they are committed, the study's generator moves both bridges by one rigid motion (a translation to a synthetic origin of the same size, six-digit eastings and seven-digit northings, and a rotation) and recomputes every expected value; the sites become "Sample bridge 1" and "Sample bridge 2" | 0.5 | none for the tests: every relation they check survives a rigid motion (a property test of 4.8), and the precision test still runs at grid size | neither site can be located from the repository, its history or a mock-up image | the motion is fixed in the generator |
| B. As they are | 0 | the repository is private today (SX 8.3), but the files stay in its history and the images on its issues if it is ever opened or shared | real coordinates everywhere | none |
| C. Kept out of the repository, run only on the owner's machine | 0.5 (a local-only test category) | CI never runs the golden projects, so they can drift | the sites stay on one machine | a local run before each release |

Why A: it keeps every test and removes the exposure, for half a day. The bridges' numbers stay test examples only (R7).
Blocks: SX-1 (the vectors), SX-3 (the golden projects), every mock-up with real data.

#### D-X5. Which section templates come first? (SX D5; reason restated, CR-S14)

| Option | Effort | Risk | Impact | Maintenance |
|---|---|---|---|---|
| **A. Slab deck and box girder (recommended)**: a solid deck slab with cantilevers, and a box girder of one or more cells | 2-3 | each template's parameters, and which of its points follow the crown, need the owner's engineering review (`facts-geometry.md` 4.3; risk RK24) | the two standard concrete deck shapes that are each a single outer loop (with a void per cell), so a few dimensions generate them and every check applies unchanged | two templates with their tests and versions |
| B. Box girder alone | 1-1.5 | the same, once | slab decks typed as points | one template |
| C. Precast girders under a slab first | 1.5-2 | a section has one outer loop, so girders and slab must form one outline with joints: the hardest shape to start the mechanism with | precast decks first | one template |

Why A: these two exercise the template mechanism fully with the simplest geometry, and any shape no template covers
can always be typed as points (R11). The samples are checked against the choice, not the other way round: bridge 2's
eight-point section is a slab with cantilevers, and bridge 1's SEC06 can be typed as points either way. Blocks: SX-2.

#### D-X7. May a section carry loose points beside its outer loop and voids? (SX D7; reason restated, CR-S14)

| Option | Effort | Risk | Impact | Maintenance |
|---|---|---|---|---|
| **A. Yes, a "Point set" role (recommended)**: points placed like section points but not an outline, with no outline checks: bearing positions, kerb and barrier lines, drainage outlets, setting-out points | 0.5 | outline points typed as a point set lose the outline checks; the drawing shows them as dots, which reveals it | bearing and setting-out points on the Points sheet with E, N and Z | small |
| B. Loops only, as R11 says | 0 | such points typed as false loops that fail the outline checks, or as one-point sections | none | none |

Why A: engineers set out bearings, kerbs and drainage from coordinates, and those are positions, not outlines; without
the role they cannot be typed honestly. The samples are then checked: the six points after the outline of bridge 1's
SECA list can be typed as a point set (a test case, nothing more). Blocks: SX-2.

#### D-X3. In the tables, is a signed lateral offset positive to the right or to the left? (`facts-geometry.md` 10.1; reason restated, CR-S14)

| Option | Effort | Risk | Impact | Maintenance |
|---|---|---|---|---|
| **A. Positive right, looking up-station (recommended)** | 0: `TableFrame` converts either way | a sign conversion to keep right, held by the vectors and properties | offsets read the way a cross-section is drawn, looking toward increasing stations with the right side on the right, and the way Civil 3D takes a station and offset ("a positive offset sets it to the right", Autodesk Civil 3D help, "To Create a Point by Station Offset from a Survey Centerline", Command Syntax) | none |
| B. Positive left, as the core computes and as IFC 4.3 signs curvature | 0 | a positive dX on the left of every drawing | no conversion | none |

Why A: the tables are read against drawings and against Civil 3D's offsets, and both put positive on the right. It
applies to a point's dX, a secondary axis's offset and a crown offset. Blocks: SX-3.

#### D-X4. Is the level difference "current minus drawing" or "drawing minus current"? (`facts-geometry.md` 10.1; reason restated, CR-S14)

| Option | Effort | Risk | Impact | Maintenance |
|---|---|---|---|---|
| **A. Current minus drawing (recommended)** | 0 | a reader who expects the other order reads it backwards; the column header names the order | a positive number is how much taller the pier must be than drawn | none |
| B. Drawing minus current | 0 | the same, mirrored | a positive number is how much the drawing exceeds the current levels | none |

Why A: R14 makes the difference "information to act on", and the action is on the pier; with A the sign says the
action directly. Blocks: SX-3 (the Report's difference column and L-01's words).

#### D-X6. Does R13's rule apply to other offsets too? (SX D6)

R13: the side and the signed offset are both kept, and their disagreement is an Error that stops what depends on it.

| Option | Effort | Risk | Impact | Maintenance |
|---|---|---|---|---|
| **A. Also to secondary-axis offsets, not to the crown offset (recommended)** | 0.5 (A-02 and T3's Side column) | one more Error when side and sign disagree; its two fixes make it one press | "Right 4.250" reads at a glance | small |
| B. To every lateral offset, the crown included | 1 | the same on every crossfall row | the same for crowns | small |
| C. Only to section points, as R13 says | 0 | a sign typo in the bridge axis's offset stays silent until someone compares the drawings | none | none |

Why A: the bridge axis's offset places every support, so a sign typo there puts the whole bridge on the wrong side of
the road; crown offsets are usually 0 and repeat on every row. Blocks: SX-3.

#### D-X8. One StationX project per workbook, or several? (SX D8)

| Option | Effort | Risk | Impact | Maintenance |
|---|---|---|---|---|
| **A. One (recommended)** | 0 | an engineer with many bridges keeps many files | the simplest tables and window; mailing a bridge is mailing its file (R1) | none |
| B. Several, every table keyed by project | 3-5 | rows of two projects mixed by a sort or a paste | one file per interchange | the key in every rule |

Why A: R1 makes the file the project, and a later layout version can add a project key with a default (4.2.6).
Blocks: SX-3.

#### D-M6. How is an older StationX project upgraded to a newer layout? (MS D6)

| Option | Effort | Risk | Impact | Maintenance |
|---|---|---|---|---|
| **A. Read and calculated; edited after a confirmed "Upgrade tables" (recommended)** | inside SX-3 and SX-5 | one extra click | nothing is rewritten without the user's word; until then a colleague on an older Xadd-in can still work with the file | none |
| B. Upgraded silently on the first edit | the same | a colleague on an older Xadd-in finds the file locked without warning | no click | none |
| C. Upgraded silently on open | the same | the file changes by being opened, against "nothing is written on open" (4.3) | no click | none |

Why A: the user decides when the file changes, and the confirmation says who can no longer edit it. Blocks: SX-3
(T-06), SX-5 (the Upgrade action).

#### D-S7. Where does the code that talks to Excel live? (SH D-S7, asked with CR-M2's cost)

| Option | Effort | Risk | Impact | Maintenance |
|---|---|---|---|---|
| **A. In the add-in, under `mbiXaddin/PlatformBridge/` (recommended)** | none extra | the folder rule L5 and its guard G1c must hold (2.4.2); the Excel half is testable only by script, its pure halves in `mbi.platform` | `mbi.platform` builds with `dotnet` on hosted CI and loads with no Excel, which the gallery needs; no new assembly name | one folder to audit |
| B. A fourth assembly for the Excel layer | about 1 more | one more assembly to package, budget and audit (G7, G12) | the host names only the bridge; reusable by a separate add-in | a fourth project |

Why A: it keeps `mbi.platform` free of Office for CI and the gallery, at the cost of one folder rule that M1 builds
anyway; B pays now for an exit that is not planned. Blocks: M1 (L5 and G1c), SX-W (where the reader and writer go).

#### D-X1. Where do the input tables sit in the workbook? (SX D1)

| Option | Effort | Risk | Impact | Maintenance |
|---|---|---|---|---|
| **A. One sheet per table (recommended)**, eight tabs sharing one colour | none extra | eight tabs; copying a project selects eight sheets | every Excel action stays inside its table; each table prints alone | none |
| B. All on one sheet, side by side: R1's "on a sheet" taken literally | 0.5-1 (a warning when one change alters several tables) plus SP-X4 | a filter hides the rows of every table on those sheet rows (community report, SX 2.2); a whole-row delete or insert changes every table crossing it, possibly off screen (inference) | one input tab | the warning |
| C. All on one sheet, stacked | 1-2 (an order in which inserts never split a wider table) | Excel refuses an insert that would move part of a wider table below (community report, SX 2.2) | one input tab | the order rechecked with every layout version |

Why A: R2 makes manual edits first class, and only A lets a filter or a row deletion touch nothing but the table it
was made on. Blocks: SX-W (the test workbook), SX-5 (project creation).

#### D-P2. Are the drawings part of phase 1? (CR-S15)

| Option | Effort | Risk | Impact | Maintenance |
|---|---|---|---|---|
| **A. Yes, on screen; printing and exports later (recommended)** | 21-30 (SH-5, SH-10, SX-7, SP-S7) | GDI+ cost and memory in 32-bit Excel (SP-S7; risk RK9) | the window as the owner decided it, with plan, longitudinal section and cross-section | the scene and the canvas |
| B. Yes, on screen and printed | A plus 2.5-3.5 (SH-11) | the same, plus printer differences | paper drawings from the window | the print path |
| C. No: phase 1 ends with tables, checks and result sheets | saves 21-30 | the side pane the owner described waits for phase 2 | the earliest finished phase 1 | none now |

Why A: the window decision of 2026-12-01 has a side pane with the drawings, while the decisions file says "later
drawings and exports"; A keeps the window as decided and leaves printing and exports later, which both texts allow.
Blocks: SP-S (SP-S7), SH-5, SH-10, SX-7.

#### D-S1. One window per module and workbook, or one per module? (SH D-S1; CR-S7)

> **Since 2026-12-26 the answer stands for StationX only** (#1956). RebarX's web window is one in each host and lists the open projects;
> see the note at 3.2.1.

MS 1.4 read the owner's words as one window per module; SH and SX build on one per module and workbook. This settles it.

| Option | Effort | Risk | Impact | Maintenance |
|---|---|---|---|---|
| **A. One per module and workbook, owned by that workbook's window (recommended)** | baseline | with View > New Window, closing a workbook's first window closes StationX's with it (one click to reopen, nothing lost) | one data source, one undo history and one set of events per window; ownership as Windows documents it | none |
| B. One per module, following the active workbook | 2-3 more, plus spike risk | re-owning rests on documentation that contradicts itself (3.2.1) | one window to find | re-binding on every switch |
| C. One unowned window per module | baseline | a taskbar button; it falls behind Excel | none | none |

Why A: it uses ownership as documented and gives each window one workbook, which the editing design depends on (3.6).
Blocks: SP-S (lifecycle), SH-1 (the session registry), SH-6.

#### D-X2. Is LandXML import of the road axis and profile in phase 1? (SX D2)

| Option | Effort | Risk | Impact | Maintenance |
|---|---|---|---|---|
| **A. The reader first, the import as the last piece (recommended)** | reader 2.5-3.5; import 3-5 with its design stages | Civil 3D files with what phase 1 refuses, each refused with a finding (risk RK23) | the axis arrives at full precision, as the highway designer drew it | one LandXML 1.2 mapping |
| B. The reader only, for R15's test | 2.5-3.5 | none for users | axes typed by hand in phase 1 | the same mapping |
| C. No LandXML in phase 1 | 0 | R15's second test waits for phase 2 | clothoids tested by published examples only | none |

Why A: R15 needs the reader anyway, the axis has the most digits to type, and with the import last nothing waits for
it. Blocks: SX-4, SX-8.

#### D-M1. What does "per-user enablement" mean? (MS D1)

| Option | Effort | Risk | Impact | Maintenance |
|---|---|---|---|---|
| **A. Per plan and per region now (recommended)**: the plan gate with code defaults, plus region-scoped switch rows; grants to individual accounts later, through a field in the signed licence answer | inside M1 and M2 | low | no new screen; the switch reaches users at the next sync | none |
| B. Per Windows user: each user opts in to each module | 2-3 more, plus intake | it does not control licensing | a local store and a small management screen | the screen |
| C. Per account now: a list of users in the authoring sheet | small | the sheet reaches every client, so the list of users sits on every machine | per-person control | the list |

Why A: no personal data goes into a sheet every client downloads, and the signed answer is the only per-account
channel that cannot be forged. Blocks: M2.

#### D-M10. When does the separate-add-in spike run? (MS D8)

| Option | Effort | Risk | Impact | Maintenance |
|---|---|---|---|---|
| **A. During phase 1, after the first module pieces (recommended)** | 2-3 (M3) | low: a lab exercise; nothing ships | shows whether Exit B is real before the module grows, and whether every Xadd-in update raises a new trust prompt | none |
| B. Only when a trigger fires | 2-3, later | the exit is unknown exactly when it is needed | none now | none |
| C. Never | 0 | growth with no known way out | none | none |

Why A: two or three days now turn the exit kept open (2.8) into a known one. Blocks: M3.

#### D-M11. Are the updater's purge rules extracted and tested in phase 1? (MS D9, first half; CR-O8)

| Option | Effort | Risk | Impact | Maintenance |
|---|---|---|---|---|
| **A. Yes, now (recommended)** | 1.5-2 (U-1) | low: behaviour unchanged | tests where none exist, on the path every update takes (purge, then install), which every module release now rides | the tests |
| B. When an exit starts | the same, later | an untested purge under every module release until then | none now | none |
| C. Not planned | 0 | the same, indefinitely | none | none |

Why A: every StationX fix is a full Xadd-in release through that path (risk RK13). Blocks: U-1.

#### D-M12. Is the RSA signature verifier lifted out of `LicenseService` in phase 1? (MS D9, second half; CR-O8)

| Option | Effort | Risk | Impact | Maintenance |
|---|---|---|---|---|
| **A. Yes, now (recommended)** | 1 (U-2) | low: the licence path is unchanged and its tests prove it | a reusable verifier with its own tests, which both exits need (Exit A checks a signed catalogue with it; Exit B shares the licence kernel) | one class with tests |
| B. When an exit starts | 1, later | none now | none now | none |

Why A: it is a day now and gives the licence check tests of its own. The other half of MS D9 is deferred with its
triggers (6.3). Blocks: U-2.

#### D-S3. When Excel refuses an edit from the window (busy, or a cell being edited), what happens to it? (SH D-S3, amended by CR-S2 and CR-S3)

| Option | Effort | Risk | Impact | Maintenance |
|---|---|---|---|---|
| **A. It waits as "waiting for Excel" and is written when Excel accepts (recommended)** | baseline | edits still waiting when Excel ends without closing its workbooks are discarded and logged with their count, the one residue (3.2.4) | nothing typed is lost without a question on a close the user drives, a workbook close or the switch; "written at once" becomes "written as soon as Excel allows" | the waiting queue |
| B. Undone in the window; the user tries again | about 1 less | typing is lost | simpler | none |

Why A: R2 asks that edits reach the tables; A keeps that promise on every path but one. There is no retry timer:
waiting edits are re-submitted at the window's next activation, the next committed edit, "Retry now" and the close paths
(3.6.4); SP-S9 asks whether the message filter retries in-process refusals. Blocks: SH-2.

#### D-S5. Every write from the window clears Excel's own undo history. How is that handled? (SH D-S5)

Asked after SP-E1: if a plain read clears it too, the question is asked with that fact (risk RK4).

| Option | Effort | Risk | Impact | Maintenance |
|---|---|---|---|---|
| **A. Accept it in the first version, say so once in the window, and test in the spike whether window edits can join Excel's own list (recommended)** | baseline | users lose Ctrl+Z for their manual edits after a window edit | the window's own undo covers its edits (3.6.7) | none |
| B. Hold back editing from the window until that integration is proven | an unknown delay | it may prove impossible from a VSTO add-in (`facts-excel.md` 7.2 Q3) | no editing in the window meanwhile | none |
| C. Write edits later, when the user leaves the window | less now | it contradicts R2 | fewer writes | none |

Why A: R2 requires writing each edit at once, and A says plainly what that costs. Blocks: SH-2.

#### D-S4. Workbooks that cannot keep a write: what does the window do? (SH D-S4)

| Option | Effort | Risk | Impact | Maintenance |
|---|---|---|---|---|
| **A. Each as the file allows (recommended)**: Protected View and legacy shared workbooks refused before the window opens, with the reason and the way out; a read-only file opens with a standing notice; AutoSave works normally and says once that the window's undo is the way back | baseline | none beyond what the file allows | it matches what each kind of file can do (`facts-excel.md` 3.3-3.5) | none |
| B. Read-only files open for viewing only; the rest as A | about the same | a read-only project cannot be edited even to save it under another name | stricter | none |
| C. Refuse the window for all of them | less | a read-only project cannot even be read | simplest | none |

Why A: no case is refused that the file could handle. Blocks: SH-4.

#### D-P4. How does the gallery get displays at 150 % and 200 %? (`harness-study.md` 13)

| Option | Effort | Risk | Impact | Maintenance |
|---|---|---|---|---|
| **A. The Virtual Display Driver on this machine (recommended)** | an install the owner makes (MIT, signed) | a display driver on the owner's machine | displays at both scales without new hardware | driver updates |
| B. A laptop with a high-DPI screen | a second machine | the pictures come from another machine | real hardware | a second setup |
| C. A monitor's scale changed by hand for each run | none | 200 % leaves 960 x 540 on these monitors, too small for the shell | none | a manual step per run |

Why A: 150 % and 200 % need displays at those scales wherever the harness runs (`harness-study.md` 10). Blocks: G-1
(its equivalence question), SH-7's checks.

#### D-P5. Where does the gallery live? (`harness-study.md` 13)

| Option | Effort | Risk | Impact | Maintenance |
|---|---|---|---|---|
| **A. `tools/gallery` in Xadd-in (recommended)** | none extra | none | it renders Xadd-in's parts and runs in Xadd-in's CI | one solution |
| B. A separate repository | 0.5-1 (a second CI) | the scenarios drift from the code they render | reusable across products | two repositories |

Why A: a second repository pays off only once `mbi.platform` serves more than one product. Blocks: G-1.

#### D-S2. If sharpness on every monitor costs more than estimated after the spike, keep it in the first version? (SH D-S2)

| Option | Effort | Risk | Impact | Maintenance |
|---|---|---|---|---|
| **A. Keep it: per-monitor from the first version, with the automatic fallback (recommended)** | 4.5-6.5 (SH-7) | some WinForms internals may stay at system metrics inside Excel (SP-S6; risk RK5) | a window sharp on every monitor, the work contained in the shell | the DPI rules |
| B. System aware first, per-monitor later | saves 3-5 now | blurry on a monitor whose scale differs from the main one | none | the rework later |

Why A: the concept asks for a window that stays sharp on any monitor, and the fallback already covers systems that
cannot do it (3.3). Blocks: SH-7. Asked after SP-S.

### 6.2 Defaults the owner may change

Built as shown unless the owner says otherwise; each was an owner question in MS 10 or comes from the critique, and
each has one clearly better option on the evidence. They are told to the owner with the plan, one line each, and any
of them becomes a question on request.

| Id | Question | Default, then the alternatives | Effort | Risk | Impact | Maintenance | Blocks |
|---|---|---|---|---|---|---|---|
| D-M2 | When no module is available to a user, what happens to the Module toggle? (MS D2) | **A. Hidden until at least one module group is visible**; B. always visible, with an information group (0.5 d plus intake); C. visible but disabled, with a tip | inside M1 | A: users do not learn that modules exist until one reaches them; B and C: a control that does nothing on every user's ribbon | users who need no module see no change | none | M1 |
| D-M3 | How does a module go from dark to released? (MS D3) | **A. A build constant per module, the descriptor's stage**: Dark shows only in Developer builds, as the Console group does; B. a switch row releases it remotely (0.5 d once the reader exists); C. both | inside M1 | A: rollout follows the release cadence; B: a mistaken row shows an unfinished module, and installed builds add its region codes to the data-region list (2.5.4, CR-O4) | the simplest lever, nothing remote | none | M1, SX-9 |
| D-M4 | What does a module show while it is switched off? (MS D4) | **A. The group stays; the button is disabled and its tip gives the reason**; B. the group disappears; C. each switch row chooses (0.5 d) | inside M2 | B: users may think the add-in broke, and under D-M2 the toggle may vanish too | the user sees where the module went and why | none | M2 |
| D-M5 | What happens after Excel closed unexpectedly while a module was open? (MS D5, with CR-S9) | **A. The next press opens it after a one-time notice that offers to keep it off for the session, and a telemetry event is sent**, only for an unclean exit in the same boot (2.6.4); B. telemetry only; C. the module stays off until the user turns it back on (1 d more plus a control) | inside M2 | B: a crash loop stays possible; C: a false alarm switches a module off | the cheapest guard against crash loops; the counts feed Exit B's triggers as an upper bound | none | M2 |
| D-M7 | The start-up budget (MS D7a) | **A. No module assembly before the first press, and the module work in each state notification within 2 ms, logged as a warning above 50 ms**; B. the no-assembly rule only; C. 10 ms | inside M1 | B: a slow ribbon decision goes unnoticed; C: more room for drift | the binary rule is exact and tested (G1a, G1c, SP-M4); the time is logged, not asserted on noisy CI | none | M1 |
| D-M8 | The first-open budget (MS D7b) | **A. The window visible within 1.5 s cold and 0.3 s warm on the owner's machine, replaced by SP-M4's measurements**; B. 3 s cold; C. measure only | inside M1 and SX-9 | A: the measurement may move the numbers; B: a slow first open feels broken; C: nothing stops it growing | says when the button must show its busy state | none | M1, SX-9 |
| D-M9 | The size budget (MS D7c) | **A. StationX's own DLLs at most 1.5 MB in phase 1, `mbi.platform` at most 0.75 MB, the package at most 15 % larger; the release warns at 80 % and fails above 100 %** (since 2026-12-26 `mbi.platform` only warns: the owner, #2012); B. 3 MB per module, no package limit; C. sizes reported only | inside M1 (G12) | A: SP-M1's first real sizes may call for new numbers; B and C: the package grows for every user, module or not | users who never open a module still download it with every update; the budget keeps that visible | the numbers, per release | M1 |
| D-P3 | Is a walking skeleton built first? (CR-S16 c) | **A. Yes**: after the core, a Developer-build command writes real Report and Points sheets from typed tables before the shell exists (SX-W); B. no: the first results in Excel come with SX-5 | A: about 2 more in total | A: a temporary command, removed in SX-6 | A: first results in Excel at 27-37.5 d instead of about 75-100 d (5.3) | none after SX-6 | SX-W |

### 6.3 Withdrawn, deferred and the owner's to-do

- **Withdrawn**: D-S6 (the drawings' tab strip in a dark theme, native or drawn) returns at stage 3 with its pictures,
  because the owner chooses from the picture, not from a description (CR-S12; ST).
- **Deferred, not asked now**: licensing tiers, before release, with every capability Free until then (2.7; the
  decisions file); following Office's theme, with Oxygen's first dark pack (3.8); per-file SHA-256 and size in
  `assets_map.json`, before any module data asset ships, and the signed envelope, once an offline key has a backup plan
  (MS D9's other half, `GEOMETRY-APP-VISION.md` decision 10); from the decisions file, what happens between two
  placements (with 3D and IFC), export order, target programs and Arabic text in drawings (phase 3), editing inside the
  drawings (later).
- **The owner's to-do** (decisions file): export one road alignment with clothoids from Civil 3D as LandXML with a
  coordinate table at stations (SX-4's second test); send the workbook version that has the Check Clearance sheet when
  it exists (R6).

### 6.4 The owner's answers of 2026-12-03

The owner answered 16 questions on 2026-12-03, in four rounds, each with the recommended option first. The record of
each answer, with the owner's words where the owner answered outside the options, is
`docs/stationx/STATIONX-DECISIONS.md`, section "Answers to the detailed design's questions". This section states
what the answers change here, and wins over any line above it amends.

| Id | Answer | What it changes here |
|---|---|---|
| D-P1 | B, as they are (not the recommended A) | SX-1 commits both bridges' coordinates as they are; no synthetic origin; RK27 is accepted |
| D-X5 | A | SX-2 builds the slab deck and the box girder |
| D-X7 | A | the Point set role is in T6 (SX-2, SX-3) |
| D-X3 | A | offsets positive to the right in the tables; `TableFrame` converts |
| D-X4 | A | the level difference is current minus drawing |
| D-X6 | A | T3 carries a Side column; A-02 checks it against the sign |
| D-X8 | A | one project per workbook |
| D-M6 | A | read and calculated; edits after a confirmed "Upgrade tables" |
| D-S7 | A | the Excel layer lives under `mbiXaddin/PlatformBridge/` |
| D-X1 | A | one sheet per table |
| D-P2 | A | the drawings are on screen in phase 1; printing (SH-11) and exports later |
| D-S1 | A | one window per module and workbook (RebarX's web window: one in each host, #1956) |
| D-X2 | **No LandXML in phase 1**, outside the options | SX-4 and SX-8 leave phase 1 (5.5-8.5 d); see below |
| D-M1 | A | per plan and per region now (M2) |
| D-M10 | A | M3 runs during phase 1 |
| D-M11 | A | U-1 is in phase 1 |

**The owner's rule, from D-X2.** Phase 1 builds what the sheet provides; anything beyond it is added afterwards, and
only once the owner agrees. A piece that would add a feature the owner has not agreed to is a question first.

**Ruling R15 without a reader in the product.** R15's second test, against the owner's Civil 3D export, stays in phase
1 with no LandXML code in Xadd-in: the study's generator (`geometry/`) converts the export and its coordinate table into
a vector file that `StationX.Core.Tests` reads like the others (about 0.5 d when the export arrives). Risk RK23 (Civil
3D files carrying what phase 1 refuses) and the LandXML findings (family I) leave phase 1 with SX-4.

**The plan after the answers.** 29 items, 141-201 working days with the answers above and every remaining recommended
option (estimate). The owner's points of sight before item 10 do not move: the core's numbers in CI after 4.5-6.5 d, the
Report and Points sheets of both bridges in Excel after 27-37.5 d. Every later point moves 2.5-3.5 d earlier: the
shell's mock-ups after about 87.5-121.5 d, the StationX window editing a project after about 125-177.5 d.

**Still to ask**, each before the piece it blocks: D-M12 (U-2), D-S3 (SH-2), D-S4 (SH-4), D-P4 and D-P5 (G-1); after
their spikes, D-S5 (SP-E1) and D-S2 (SP-S). The defaults of 6.2 stand.

## 7. Risks and spikes

> Kept as written; not updated after 2026-12-05. Each spike, and each risk that belongs to an item, is carried on that
> item's issue in the milestone "StationX phase 1".

### 7.1 The five that matter most

1. **RK19, the size.** 146.5-209.5 working days for one developer, every figure an estimate. Held by small pieces with a
   point the owner can see (5.3), a re-estimate after M1 and after SH-4, and D-P2 C as the largest single lever.
2. **RK4, Excel's undo list.** Every window write clears it, and a plain read might too, which would take Ctrl+Z from
   manual edits whenever a window is open. The spike answers it before any re-read-on-change code is written.
3. **RK1, shared fate.** A fault no `catch` can stop ends Excel and can get all of Xadd-in disabled. Held by the guard
   rings and code rules; only the separate add-in confines it.
4. **RK3, keys on Excel's loop.** Editing by keyboard depends on keys reaching a modeless window. SP-S1 tests two routes
   before the window is built.
5. **RK20, the profile and the gallery.** Every interface piece waits for #99 and G-1; the first twenty items of the
   programme do not.

### 7.2 The register

Merged from MS 12, SH 16 and SX 12.1; the source column keeps their ids.

| # | Risk | Likelihood / impact | What holds it | Source |
|---|---|---|---|---|
| RK1 | Shared fate: an uncatchable fault in module code (stack overflow, native access violation, an exception on a thread WinForms did not create) ends Excel, and Office may hard-disable all of Xadd-in | medium / high | three guard rings (2.6.1), G13's code rules, bounded recursion, the unclean-exit marker; Exit B as the only cure (2.8) | MS R1; W1, W5, W18, W19 |
| RK2 | An early load creeps in: a later edit names a module type in a start-up path | medium / medium | L1 to L7, G1a in every build (it reaches telemetry), G1c, SP-M4 | MS R2 |
| RK3 | Keys do not reach the modeless window on Excel's loop | unknown / high | SP-S1 first; forwarding or the thread hook (3.2.7); the keyboard model does not depend on which | SH R-S1 |
| RK4 | Excel's undo list: every window write clears it (certain); a plain read may clear it too (unverified) | certain / medium; unknown / high | D-S5; SP-E1 question 2 before the re-read is built; D-S5 asked again with the answer | SH R-S5, SX-R1, `facts-excel.md` R1 |
| RK5 | Per Monitor v2 inside Excel misbehaves (WinForms internals at system metrics, an owner in another mode), or code touches controls outside the dispatcher | medium / medium | the System aware fallback (3.3); SP-S2, SP-S6; the dispatcher as the only door, with its Debug check | SH R-S2, R-S3 |
| RK6 | The window's lifecycle with a native owner: `FormClosing` may be skipped when Windows destroys the window, and a write inside `WorkbookBeforeClose` may be refused | medium / medium | cleanup in `OnHandleDestroyed`; SP-S3; a refused write there asks keep-open or discard (3.2.4) | SH R-S4; CR-S2 |
| RK7 | Excel refuses calls while busy or while a cell is edited; a refused write might block the UI thread up to 3 s inside the message filter | likely / medium | waiting edits re-submitted on the user's actions, no timer (3.6.4); SP-S9; if the filter does retry, the store checks Excel's readiness first | MS R15, SH R-S7, `facts-excel.md` R7 |
| RK8 | The snapshot can be stale: some manual changes raise no event (sort, filter, renames, writes with events off), and formulas in input cells can hold stale values in manual calculation | certain / medium | the activation fingerprint check and the open read (3.6.6); C-05 with "Convert to values" | SH R-S6, SX-R9, `facts-excel.md` R2 |
| RK9 | Resources nobody has measured: 32-bit memory with several windows, USER and GDI handle quotas shared with Excel, the 100 ms calculation budget | low / medium | one back buffer per window, released when hidden; one control per list, never per row; SP-S7; the budget test (4.8) | SH R-S8, R-S9, SX-R11 |
| RK10 | The WinForms handler net may not fire inside Excel | unknown / medium | SP-M5; `ModuleGuard` mandatory by G13 | MS R3 |
| RK11 | Ribbon state races (first-run presentation, update lock, toggle, switch) in a file no test compiles | medium / medium | one owner per property, pure decisions, G4, G14, G15, the manual script | MS R4 |
| RK12 | Packaging: question R16's build points fail | low / medium | SP-M1; the content-item fallback; G12 | MS R5 |
| RK13 | Release coupling: every module fix is a full Xadd-in release through purge-then-install, with no rollback | certain / medium | the switch hides a bad module at the next sync; D-M11 puts the purge under test; a rollback for the updater as its own item | MS R6 |
| RK14 | The switch is slow and sticky: off reaches users at the next sync, and an offline machine stays off until it syncs | certain / low | accepted, and written into the switch row's procedure | MS R7 |
| RK15 | `RibbonTab.Visible` is documented as settable only before the ribbon loads | low / medium | SP-M3; the shipped Repository toggle is the precedent | MS R9; W16 |
| RK16 | Build and CI: hosted CI may not build `net48` SDK projects with WinForms or run the x86 leg; newer C# syntax may slip into a library CI builds while the release compiles at 7.3 | low / medium | SP-M2 with SP-X7 (fallback: build those projects in the release workflow only); `LangVersion` 7.3 in every new production project, with its guard | MS R10, SH R-S17, SX SQ7 |
| RK17 | The base moves: #33, #79 and #80 rewrite the ribbon, state and boot files; `main` is 25 files past `b3a4b11`; guides lag the code | certain / medium | M1 starts after that stack merges and is cut from that `main`; every cited line re-located; the code wins over a stale guide | MS R11, R12, R16; SH R-S15 |
| RK18 | Personal data reaches telemetry through module error messages | medium / medium | the `IModuleLog` rules, the scrubber, review | MS R13 |
| RK19 | The programme's size, one maintainer, every estimate unverified | certain / high | 7.1 item 1 | MS R14, SH R-S18, CR-S16 |
| RK20 | #99 or the gallery is late, so every interface piece waits | medium / medium | items 1 to 20 of 5.3 need neither; ST is the first item that waits | this document |
| RK21 | A user's formula into a result table keeps working after a rewrite, but its row may then hold another point | likely / low | deterministic row order; the stamp's note; tables kept, never re-created (4.6) | SX-R7 |
| RK22 | The 32-bit .NET Framework JIT may round differently from `net8.0` | unknown / medium | the vectors on three runtimes (4.8) | SX-R5 |
| RK23 | Civil 3D files carry what phase 1 refuses (other spirals, station equations, other units) | likely / low | each refused with a finding that names it (4.7); typing stays possible | SX-R4 |
| RK24 | A template's outline may not match how the owner's offices draw that deck | medium / medium | the owner reviews each template's outline pictures before SX-2 merges | SX-R8 |
| RK25 | Header text is the lookup key, so translating headers later would break files | low / medium | headers stay English in phase 1; a later layout version may add aliases | SX-R10 |
| RK26 | Light only until Oxygen's packs land; native chrome stays light in a dark theme | certain / low | the interim provider (3.8); the named cost of native-first; D-S6 at stage 3 | SH R-S10 to R-S12 |
| RK27 | The owner's real coordinates leave the owner's control | low; accepted by the owner (D-P1, 6.4) | the repository stays private; the coordinates are committed as they are | SX-R6, CR-S19 |

Closed by this document: MS R8 (the window boundary types drifting: 3.5 owns them); SH R-S13 (drawing labels through
`DrawString`: a recorded exception in 3.7, not a risk); SH R-S14 (the designs disagreeing: merged here); SH R-S16 (a
marker removed: there is no marker); SX-R2 and SX-R3 (now inside D-X1's and D-X6's options); SX-R12 (a request
declined: all resolved, 3.6.10); SX-R13 (the seam's names: CR-M1).

### 7.3 Spikes

Every spike runs on a branch that never merges and records its answers on its issue.

| Id | Question | Settles | Days (estimate) | Runs in |
|---|---|---|---|---|
| SP-M1 | question R16 end to end: a `ProjectReference` output published like a `HintPath` reference; the legacy csproj against SDK-style `net48` projects on the self-hosted runner; `nuget restore`; an assembly the host's IL never names still published; the multi-targeted core's `net48` output picked and listed (CR-O12); install, update, uninstall and purge-then-install on a clean profile | 2.3.2 | 1 | M1 |
| SP-M2 | hosted CI builds the `net48` SDK projects with WinForms and the `net48` test project; a `net8.0` test references the core's `net8.0` target | 2.9 | 0.5 | M1 |
| SP-M3 | the Module tab at run time: `Visible` after load, `ActivateTab`, an empty tab, its order beside Repository | 2.5.3 | 2-3 hours | M1 |
| SP-M4 | lazy load inside Excel, 32-bit and 64-bit: the assemblies at the end of `FinalizeStartup` and after the first press; first-open cost cold and warm | 2.4.1, 2.4.5 | 1 | M1 |
| SP-M5 | does `Application.ThreadException` fire for a modeless form on Excel's loop, and what do users see without it | 2.6.1 | 0.5 | SP-S |
| SP-M6 | the first-run presentation and the update lock with module controls | 2.5.5 | 0.5 | M1's manual script |
| SP-M7 | shutdown with a module window open: the order, no disposed service touched, the timings | 2.6.2 | 0.5 | SH-6 |
| SP-M8 | the separate add-in, C9a-e (MS 7.3) | 2.8 | 2-3 | M3 (D-M10) |
| SP-S1 | keyboard: the Log Viewer as it is, with forwarding, with the thread hook; Tab, Enter, Escape, mnemonics, F6, arrows, F2, copy and paste in a grid, Ctrl+Z | 3.2.7 | 1-1.5 | SP-S |
| SP-S2 | the thread's DPI context at each entry point (ribbon click, `BeginInvoke`, an `await` continuation, a timer, `SheetChange`); child controls created in each; "Optimize for compatibility" | 3.3 | 0.5-1 | SP-S |
| SP-S3 | lifecycle: the owning workbook closed with the window open, the save prompt cancelled, Excel exiting; which events run and in what order; whether a write inside `WorkbookBeforeClose` is accepted; which window is active after the shell closes | 3.2.3, 3.2.4 | 0.5 | SP-S |
| SP-S4 | the Office theme signal | 3.8 | 0.5 | deferred with the dark pack |
| SP-S5 | the sidebar's `ListView` with groups and two-line owner-drawn items: keyboard, the UI Automation tree, 150 % | 3.4.2 | 1 | SP-S |
| SP-S6 | native controls in a Per Monitor v2 window at 150 % and back | 3.3 | 1-1.5 | SP-S |
| SP-S7 | drawing cost at 4K; memory and handles after an hour with three windows in 32-bit Excel | 3.7 | 1 | SP-S, under D-P2 A or B |
| SP-S8 | a plan printed at 1:200 and 1:500 to a PDF printer; the print palette with a dark screen theme | 3.7 | 0.5 | SH-11, under D-P2 B |
| SP-S9 | does `MessageFilter.RetryRejectedCall` see an in-process call refused with `0x800AC472` | 3.6.4 | inside question 7 | SP-E2 |
| SP-X1 | all StationX sheets copied into another workbook, with and without a project there: names and headers | 4.2.4 | inside question 12 | SP-E2 |
| SP-X2 | a formula into a result table after a resize and overwrite, growing and shrinking; whole sheet rows between stacked tables | 4.6 | 0.5 | SP-E1 |
| SP-X3 | list validation on rows added by `ListRows.Add`, by typing below the table and by a paste | 4.2.3 | 0.25 | SP-E2 |
| SP-X4 | only under D-X1 B or C: a whole-row delete, insert and filter against tables side by side | D-X1 | 0.25 | SP-E2 |
| SP-X5 | 10,000 random doubles written through `Value2` come back bit-identical | 3.6.6, 4.6 | 0.25 | SP-E1 |
| SP-X6 | the time to create the eight tables with formats, lists, widths and frozen panes, in both bitnesses | 4.2.7 | 0.25 | SP-E2 |
| SP-X7 | the hosted `windows-2022` runner runs the `net48` tests as x86 | 4.8 | inside SP-M2 | M1 |
| SP-E1 | `facts-excel.md` 7.2 questions 2, 8, 14 and the rewrite cost of 11, with SP-X2 and SP-X5 | 3.6, 4.6 | 1.5-2.5 | item 6 of 5.3 |
| SP-E2 | `facts-excel.md` 7.2 questions 1, 3, 4, 5, 6, 7 (with SP-S9), 9, 10, the rest of 11, 12 (with SP-X1), 15 and 16; SP-X3, SP-X6, and SP-X4 under D-X1 B or C | 3.6 | 4-5.5 | item 8 of 5.3 |
| G-1's spike | `harness-study.md` 13: the gallery's pictures at 150 % and 200 % against Excel's; WinForms' scaling in a context block; the hosted runner's desktop; the test stack; text snapshots; states without a person; contrast themes | 3.13 | about 1 | G-1 |

## 8. Critique dispositions

Every finding of `critique.md` (2 must fix, 19 should fix, 12 optional), where it is resolved, and how. "As proposed"
means the critique's own fix; "differently" and "in part" are explained in 8.2.

### 8.1 Each finding

| Finding | Disposition | Where |
|---|---|---|
| CR-M1 two read-write paths into the same tables | as proposed: `IWorkbookGateway` deleted; the shell owns all workbook data; result sheets through `IResultSheets`, serialised with the edit queue; modules see `IWorkbookInfo` only | 2.2.3, 3.5.2, 3.6.9 |
| CR-M2 the two-file rule cannot hold with the Excel layer in the host | as proposed: the folder rule L5 with G1c on `mbiXaddin/PlatformBridge/`; D-S7 asked with that cost | 2.4.2, 2.9, 3.1, D-S7 |
| CR-S1 row keys the user edits | as proposed, first option: key edits re-key rows in the snapshot, the undo step and the findings; the manual diff pairs a vanished and a new key on the same sheet row | 3.6.5; 8.2 |
| CR-S2 waiting edits lost on closes the user does not drive | as proposed: flush in `WorkbookBeforeClose` and ask from there; `CloseAll` and `Shutdown` flush or ask; the one residue (Excel ending without closing its workbooks) stated in D-S3 and 2.6.5 | 3.2.4, 2.6.5, D-S3 |
| CR-S3 a second COM retry layer | in part: the timer is removed and SP-S9 added; no amendment of the review-profile control is asked for | 3.6.4, 7.3; 8.2 |
| CR-S4 two deciders for layout versions | as proposed, first option: no `SchemaGate` in the platform; StationX owns its gate, aligned with T-05 to T-07 | 2.6.6, 4.2.6 |
| CR-S5 the layout version stored twice | as proposed, the further step too: the marker is dropped; name, then header signature | 3.6.2, 4.2.4 |
| CR-S6 `FixCommand` cannot express the prescribed fixes | as proposed: three kinds, `Edit`, `Action`, `Navigate`, and which join the undo stack | 3.6.8, 4.4.4 |
| CR-S7 five contract disagreements | as proposed, all five: schema and reader in the core with `net48;net8.0`; no Calculate; the shell's names for fixes; D-S1 cited and asked; `StationX.Core.Tests` on three runtimes | 2.3.1, 3.5.4, 4.4.4, D-S1, 4.8 |
| CR-S8 kill switch and shutdown | as proposed: one kill-switch story (the remote row); content disposed in the shell's guard; "bounded" replaced by timing and logging; `IShell` and `IShellHost` split | 2.6.2, 2.6.5, 3.5.1, 3.12 |
| CR-S9 the sentinel counts power cuts as crashes | differently: the marker records the machine's boot time, so a restart or power loss is told apart; the event is named for what it detects; the notice does not blame the module | 2.6.4, D-M5; 8.2 |
| CR-S10 the intake missed #98 and #99 | as proposed: intake redone against today's PRs; #99's three states added; "build the profile" withdrawn for #99; the harness experiment cited | 3.3, 3.14, 3.16, 3.17 |
| CR-S11 a new painted button against native-first | as proposed: the shared `FluentButton`, fixed in place, or `FlatStyle.System`; a painted button only as a stage-3 departure | 3.4.3 |
| CR-S12 interface work asked and scheduled ahead of its stages | as proposed: D-S6 withdrawn to stage 3; non-visual pieces after the spikes, visual pieces after ST | 3.4.4, 5.1, 5.3, 6.3 |
| CR-S13 an interface label names another product | as proposed: no export action in phase 1; a later one says "DXF" | 3.5.4 |
| CR-S14 four StationX decisions argue from the old workbooks | as proposed: D-X3, D-X4, D-X5 and D-X7 restated from engineering need and a published convention (Civil 3D's offset sign); the samples only checked against each choice | 6.1 |
| CR-S15 drawings put in phase 1 without asking | as proposed: D-P2, recommended A (on screen; printing later); the drawing pieces separable | 3.7, 5.3, D-P2 |
| CR-S16 no programme, no shell pieces, late first result | as proposed for (a), (b) and (d); (c) the walking skeleton adopted, landing later than the critique estimated | 5.3, 5.4, 3.5.1, 3.8; 8.2 |
| CR-S17 the first piece's scope misses its definition of done | as proposed: the G12 release step, SP-M2 and SP-M4 inside M1, a size check and a planned split, "the owner merges" | 2.3.2, M1 in 5.4 |
| CR-S18 no home in the tracker; colliding ids | as proposed: prefixed ids (0.4); R-0 opens the milestone with an issue per item and question after #98 and #99; asked one at a time; SX 2.8 marked as depending on D-M6 | 0.4, 5.1, 6, 4.2.6 |
| CR-S19 the owner's real coordinates | as proposed: D-P1, recommended A (a rigid motion to a synthetic origin) | 4.8, D-P1 |
| CR-O1 sub-namespaces shadowed by locals | as proposed, the stronger option: one core namespace, names distinct from the platform's, a code rule | 4.4.2 |
| CR-O2 G1b cannot see the start-up path | as proposed: G1b dropped | 2.4.2, 2.9 |
| CR-O3 "Failed lasts the session" | as proposed: the reason per row, one retry for `InitializeFailed` | 2.4.4 |
| CR-O4 a released switch row is visible to installed builds | as proposed: stated, harmless under D-M3 A | 2.5.4, D-M3 |
| CR-O5 one wrong citation, two over-claims | as proposed: `IOleMessageFilter.cs:54` and `:80`; the update lane runs at every online start; X10's reason corrected | 3.2.7, 4.2.6, 2.8 |
| CR-O6 a broken table in SH 18.2 | noted for readers; SH is kept unchanged as its run's record | 3.15 |
| CR-O7 two ways to write a station | as proposed: one display rule at stage 2 | 3.16, 4.5 |
| CR-O8 asking rules | as proposed: MS D9 split into D-M11 and D-M12, the rest deferred with triggers; every question in Arabic, one at a time | 6, 6.3 |
| CR-O9 capability plumbing ahead of any capability | as proposed: per-action and per-tab ids and the access interface wait for the first non-Free capability | 2.2.3, 2.2.5, 3.5.3 |
| CR-O10 the contract-growth rule against the first pieces | as proposed: the rule written as it is applied | 2.2.6 |
| CR-O11 two lists of StationX's sections | as proposed: SX 10.1 supersedes SH 6.5, both inputs to stage 2 | 3.5.4 |
| CR-O12 SP-M1 did not test the multi-targeted core | as proposed: a fifth build point | 2.3.2, 7.3 |
| CR Q1 and Q2, and D-S7 again | asked as D-P1, D-P2 and D-S7 with CR-M2's cost | 6.1 |
| K1 to K18 (examined and kept) | kept: nothing here changes them. K12's verification is cited in 3.2.7; K10's exception is restated in 3.6.9 and 4.6 | 3.2.7, 3.6.9 |

### 8.2 Where this document departs from the critique's fix, and why

- **CR-S1, a stable row id instead of re-keying.** Not taken. A synthetic id is one more visible column in each table
  that a reader without the tool must ignore and must never edit (R1; 4.2.1 principle 3), and it would make every row
  insert in Excel by hand need a new unique value. Re-keying keeps the stations and names engineers already read as
  the keys. Its accepted residue: a sort and a key edit between two reads show as a delete and an insert; the data
  stays right and only the selection is lost (3.6.5).
- **CR-S3, the review-profile control.** The critique says that if the message filter does not retry in-process calls,
  the waiting queue needs the owner's amendment of the control. This document disagrees: the control forbids "a second
  retry layer around a COM call". The waiting queue is not a loop around a call: each re-submission comes from a user
  action (activation, the next committed edit, "Retry now", a close path), makes one call and never waits or sleeps
  (3.6.4). The control applies as written; SP-S9 is added as proposed.
- **CR-S9, a marker only while module code runs a call.** Not taken. In a modeless window most module code runs in
  WinForms event handlers and paint between entry calls, so a marker scoped to calls would miss most of the code it is
  meant to watch. Recording the boot time removes the case the critique demonstrated (a power cut or restart, the
  common case on this machine); the notice's wording and reading the telemetry as an upper bound cover the rest
  (2.6.4).
- **CR-S16 (c), the skeleton after 15-22 days.** The skeleton is adopted, but it lands at 27-37.5 days (estimate). A
  command in the host that named StationX types would break loading rules L1 and L5 and need the packaging that M1
  proves, so the skeleton is the module's own Developer-build command after M1 (5.3).
- **CR-S2, "Excel is not busy inside its own event".** Adopted as the plan, but kept unverified: whether a write inside
  `WorkbookBeforeClose` is accepted is SP-S3's question, and a refused write there still asks before the workbook closes
  (3.2.4).
- **CR-M2, the folder's name.** The critique's example was `mbiXaddin/Modules/`; the folder is `mbiXaddin/PlatformBridge/`,
  because it holds the shell's Excel layer as well as the module bridge. The rule is the critique's.

## Sources

### Code

Xadd-in at `b3a4b11` (`C:/Users/Muham/Desktop/mbi/Xadd-in`, read only, with `git show b3a4b11:<path>`); each line range
is given where it is cited. The files:

- Ribbon and commands: `mbiXaddin/mbiXRibbon.cs`, `mbiXaddin/mbiXRibbon.Designer.cs`,
  `mbiXaddin/UI/Commands/AssetCommand.cs`, `mbiXaddin/UI/Commands/RibbonControlService.cs`,
  `mbiXaddin/UI/Commands/RibbonContentBuilder.cs`, `mbiXaddin/Core/UI/RibbonButtonView.cs`,
  `mbiXaddin/Core/UI/CommandDialogCopy.cs`, `mbiXaddin/Core/Entities/RibbonControlEntity.cs`.
- Start-up, state and services: `mbiXaddin/ThisAddIn.cs`, `mbiXaddin/ThisAddIn.Designer.cs`,
  `mbiXaddin/Bootstrap/Bootstrapper.cs`, `mbiXaddin/Bootstrap/AddinServices.cs`, `mbiXaddin/Core/AddinState.cs`,
  `mbiXaddin/Core/Paths.cs`, `mbiXaddin/Core/Identity.cs`, `mbiXaddin/Core/HashUtility.cs`,
  `mbiXaddin/Core/Validation/Validation.cs`, `mbiXaddin/Core/Utils/ExportNaming.cs`,
  `mbiXaddin/Infrastructure/Logging/LogSinks.cs`, `mbiXaddin/Infrastructure/Storage/StorageService.cs`,
  `mbiXaddin/Infrastructure/Database/SqlBuilderService.cs`,
  `mbiXaddin/Infrastructure/Services/Sync/Metadata/MetadataOrchestrator.cs`,
  `mbiXaddin/Infrastructure/Update/UpdateService.cs`, `mbiXaddin/Infrastructure/Security/LicenseService.cs`.
- Licensing and access: `mbiXaddin/Core/Licensing/UserProfile.cs`, `mbiXaddin/Core/Security/SecurityContext.cs`,
  `mbiXaddin/Infrastructure/Services/Ingestion/DataIngestionService.cs`,
  `mbiXaddin/Infrastructure/Services/Ingestion/IngestionResult.cs`.
- Excel and COM: `mbiXaddin/Infrastructure/Engines/WorksheetRenderer.cs`, `mbiXaddin/Infrastructure/Engines/ExportEngine.cs`,
  `mbiXaddin/Infrastructure/Interop/ComInterop.cs`, `mbiXaddin/Infrastructure/Interop/InteropConstants.cs`,
  `mbiXaddin/Infrastructure/UI/IOleMessageFilter.cs`.
- User interface: `mbiXaddin/Infrastructure/UI/DialogHelper.cs`, `DialogTheme.cs`, `FluentDialog.cs`, `FluentButton.cs`,
  `ModernDialog.cs` (same folder), `mbiXaddin/Infrastructure/Icon/IconService.cs`,
  `mbiXaddin/UI/TaskPane/TaskPaneManager.cs`, `mbiXaddin/UI/TaskPane/Views/LogViewerPanel.cs`, `SchemaGuidePanel.cs`,
  `DataExplorerPanel.cs` (same folder).
- Build, CI and tests: `mbiXaddin/mbiXaddin.csproj`, `Directory.Build.props`, `mbiXaddin.slnx`,
  `.github/workflows/ci.yml`, `.github/workflows/release.yml`, `tests/TESTING.md`, `tests/Core.Tests/Core.Tests.csproj`,
  `tests/Core.Tests/FakeAsyncGuardTests.cs`, `tests/Core.Tests/VersionConsistencyTests.cs`.
- At `a7c70a9` (`main` when MS was written): `.claude/review-profile.md`.

### Web

W1 to W15 were read on 2026-12-01 and are listed with their sections in `facts-host.md` 7.4; W16 to W19 on 2026-12-03
(MS 14); W20 and W21 by this run on 2026-12-03. Those this document cites:

| Id | Source | Sections used |
|---|---|---|
| W1 | Architecture of VSTO Add-ins, https://learn.microsoft.com/en-us/visualstudio/vsto/architecture-of-vsto-add-ins?view=visualstudio | "Understand VSTO Add-ins"; "Loading process" |
| W2 | Best Practices for Assembly Loading, https://learn.microsoft.com/en-us/dotnet/framework/deployment/best-practices-for-assembly-loading | load contexts |
| W3 | Application domains, https://learn.microsoft.com/en-us/dotnet/framework/app-domains/application-domains | "The benefits of isolating applications" |
| W4 | Ribbon object model overview, https://learn.microsoft.com/en-us/visualstudio/vsto/ribbon-object-model-overview?view=visualstudio | introduction; "Common tasks"; "Set properties that become read-only" |
| W5 | Re-enable a VSTO Add-in that has been disabled, https://learn.microsoft.com/en-us/visualstudio/vsto/how-to-re-enable-a-vsto-add-in-that-has-been-disabled?view=visualstudio | "Hard-disabled VSTO Add-ins" |
| W8 | AppDomain.UnhandledException Event, https://learn.microsoft.com/en-us/dotnet/api/system.appdomain.unhandledexception?view=netframework-4.8 | Remarks |
| W12 | Resolve assembly loads, https://learn.microsoft.com/en-us/dotnet/standard/assembly/resolve-loads | "How the AssemblyResolve event works" |
| W14 | How the Runtime Locates Assemblies, https://learn.microsoft.com/en-us/dotnet/framework/deployment/how-the-runtime-locates-assemblies | "Initiating the Bind" (note under step 4); "Step 2"; "Locating the Assembly through Probing" |
| W16 | RibbonTab.Visible Property, https://learn.microsoft.com/en-us/dotnet/api/microsoft.office.tools.ribbon.ribbontab.visible | Remarks |
| W17 | Application.SetUnhandledExceptionMode, https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.application.setunhandledexceptionmode?view=netframework-4.8 | Exceptions; Remarks; Examples |
| W18 | AccessViolationException, https://learn.microsoft.com/en-us/dotnet/api/system.accessviolationexception?view=netframework-4.8 | "AccessViolationException and try/catch blocks" |
| W19 | StackOverflowException, https://learn.microsoft.com/en-us/dotnet/api/system.stackoverflowexception?view=netframework-4.8 | Remarks |
| W20 | Workbook.BeforeClose event (Excel), https://learn.microsoft.com/en-us/office/vba/api/excel.workbook.beforeclose; Application.WorkbookBeforeClose event, https://learn.microsoft.com/en-us/office/vba/api/excel.application.workbookbeforeclose | the description; the Cancel parameter |
| W21 | GetTickCount64 function, https://learn.microsoft.com/en-us/windows/win32/api/sysinfoapi/nf-sysinfoapi-gettickcount64 | the description |

Cited by name in section 3 (read by SH on 2026-12-03, or through `facts-ui-build.md` 8 on 2026-12-01):

- Window Features, "Owned Windows": https://learn.microsoft.com/en-us/windows/win32/winmsg/window-features
- Programming for the Single Document Interface in Excel (the SDI page):
  https://learn.microsoft.com/en-us/office/vba/excel/concepts/programming-for-the-single-document-interface-in-excel
- Handle high DPI and DPI scaling in your Office solution (the Office DPI page), "Custom ribbon extensibility":
  https://learn.microsoft.com/en-us/office/client-developer/ddpi/handle-high-dpi-and-dpi-scaling-in-your-office-solution
- SetWindowLongPtr: https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwindowlongptrw
- Raymond Chen, "A window can have a parent or an owner but not both":
  https://devblogs.microsoft.com/oldnewthing/20100315-00/?p=14613
- jkp-ads.com, "Keeping Userforms on top of SDI windows", page 2 (an MVP article): https://jkp-ads.com/articles/keepuserformontop02.aspx
- Andrew Whitechapel, "Message Hooks in Add-ins": https://learn.microsoft.com/en-us/archive/blogs/andreww/message-hooks-in-add-ins
- DPI_AWARENESS_CONTEXT: https://learn.microsoft.com/en-us/windows/win32/hidpi/dpi-awareness-context
- SetThreadDpiAwarenessContext, Return value: https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setthreaddpiawarenesscontext
- DPI_HOSTING_BEHAVIOR: https://learn.microsoft.com/en-us/windows/win32/api/windef/ne-windef-dpi_hosting_behavior
- WM_DPICHANGED: https://learn.microsoft.com/en-us/windows/win32/hidpi/wm-dpichanged
- SetWindowPlacement, Remarks: https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwindowplacement
- WINDOWPLACEMENT, Remarks: https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-windowplacement
- Support Dark and Light themes in Win32 apps: https://learn.microsoft.com/en-us/windows/apps/desktop/modernize/ui/apply-windows-themes
- Aaron Margosis, "The Case of the Reverting Office Theme":
  https://learn.microsoft.com/en-us/archive/blogs/aaron_margosis/the-case-of-the-reverting-office-theme-resolved-with-a-long-running-procmon-trace
- SystemEvents and SystemEvents.UserPreferenceChanged, Remarks:
  https://learn.microsoft.com/en-us/dotnet/api/microsoft.win32.systemevents?view=netframework-4.8,
  https://learn.microsoft.com/en-us/dotnet/api/microsoft.win32.systemevents.userpreferencechanged?view=netframework-4.8
- What's new in accessibility in .NET Framework, "Accessibility switches":
  https://learn.microsoft.com/en-us/dotnet/framework/whats-new/whats-new-in-accessibility
- ToolStripStatusLabel.LiveSetting:
  https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.toolstripstatuslabel.livesetting?view=netframework-4.8
- ListView.Groups, Remarks: https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.listview.groups?view=netframework-4.8
- GraphicsUnit, Fields: https://learn.microsoft.com/en-us/dotnet/api/system.drawing.graphicsunit?view=netframework-4.8
- PrintPageEventArgs.MarginBounds:
  https://learn.microsoft.com/en-us/dotnet/api/system.drawing.printing.printpageeventargs.marginbounds?view=netframework-4.8
- Matrix.Elements: https://learn.microsoft.com/en-us/dotnet/api/system.drawing.drawing2d.matrix.elements?view=netframework-4.8
- Threading support in Office (the VSTO threading page): https://learn.microsoft.com/en-us/visualstudio/vsto/threading-support-in-office
- Windows keyboard shortcuts (F6): https://support.microsoft.com/en-us/help/12445/windows-keyboard-shortcuts
- Range.Value2 (the Value2 page), Remarks: https://learn.microsoft.com/en-us/office/vba/api/excel.range.value2

Cited in section 4 (read by SX on 2026-12-03, except the last, read by this run):

- Rename an Excel table, "Important notes for names": https://support.microsoft.com/en-us/excel/rename-an-excel-table
- Rename a worksheet, the note under "3 ways to rename a worksheet": https://support.microsoft.com/en-us/excel/rename-a-worksheet
- Workbook.AutoSaveOn, Remarks: https://learn.microsoft.com/en-us/office/vba/api/excel.workbook.autosaveon
- ProtectedViewWindow.Edit: https://learn.microsoft.com/en-us/office/vba/api/excel.protectedviewwindow.edit
- A filter on one table hiding rows of a table beside it (community report):
  https://techcommunity.microsoft.com/t5/excel/need-help-with-tables-and-filters/m-p/1145610
- "This won't work because it would move cells in a table on your worksheet" (community report):
  https://techcommunity.microsoft.com/t5/Excel/Getting-this-message-quot-This-won-t-work-because-it-would-move/m-p/309739
- FsCheck.Xunit 3.6.0: https://www.nuget.org/packages/FsCheck.Xunit
- InfraModel schema (a LandXML 1.2 subset): https://raw.githubusercontent.com/buildingSMART-Finland/InfraModel/main/schema/inframodel-raw.xsd
- Autodesk Civil 3D 2023 help, "To Create a Point by Station Offset from a Survey Centerline", Command Syntax ("A
  negative offset sets the point to left of the centerline, and a positive offset sets it to the right"):
  https://help.autodesk.com/cloudhelp/2023/ENU/Civil3D-UserGuide/files/GUID-37A42663-DAA2-4E1F-AA76-5F2302D85130.htm

Sources inherited through the facts files (Microsoft's Excel object-model pages, DLMF, J-LandXML, buildingSMART,
SOFiSTiK's documentation, Autodesk's pages) are cited there by URL and section.

### Local records

- The owner's rulings: `docs/stationx/STATIONX-DECISIONS.md`; the concept page
  `template.html` with `data.json` beside it.
- The designs, critique and facts in `docs/stationx/`: `design-module-system.md`,
  `design-shell.md`, `design-stationx.md`, `critique.md`, `facts-host.md`, `facts-ui-build.md`, `facts-excel.md`,
  `facts-geometry.md` with `geometry/vectors/`, `harness-study.md` with `harness-capture-test/`, `spike-jit2/results.txt`.
- Earlier studies: `C:/Users/Muham/Desktop/mbi/out/oxygen-design/OXYGEN-BLUEPRINT.md`;
  `C:/Users/Muham/Desktop/mbi/out/design-reference-drafts/XADDIN-DESIGN-REFERENCE.md`;
  `C:/Users/Muham/Desktop/mbi/out/geometry-app-study/judge.md` and `GEOMETRY-APP-VISION.md`.
- The skill: `C:/Users/Muham/.claude/skills/design-the-experience/SKILL.md`. Supabase at the pin:
  `apps/design-system/content/docs/copywriting.mdx@86c813ec` in `<cache>/supabase-86c813ec03e3`.
- The record, as read by the sources on 2026-12-03: `gh pr list` (#99, #98, #33, #79, #80, #64, #58, #52), `gh pr diff 99`,
  `gh repo view` (private), `gh issue list` (#56, #43, #38, #11).
