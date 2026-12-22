# Design: the reusable window shell in mbi.platform

Status: COMPLETE (2026-12-03). Started 2026-12-01; the first run left only the skeleton, and the second run wrote
every section.

Scope: part A is the architecture of the one window shell that every Xadd-in module and Xadd-in's own tools will
use, complete; StationX is the first user and the worked example throughout. Part B is the interface intake, stage 1
of the design-the-experience skill, and stops there: no reference classes, no colours or sizes, no mock-ups.

Conventions:

- Code: `path:line` relative to `C:/Users/Muham/Desktop/mbi/Xadd-in` at commit `b3a4b11`, every file read with
  `git show b3a4b11:<path>`. Local `main` has since moved to `a7c70a9` and `origin/main` to `9478696`; section 1.3
  lists the cited files that changed. The working tree's `mbiXaddin.csproj` change is ignored.
- Supabase: `path@86c813ec:line`, relative to the sparse checkout `<cache>/supabase-86c813ec03e3`
  (HEAD `86c813ec03e340ffbe4aeb97cd0c5bee7a0ead94`).
- Study files beside this one: `facts-ui-build.md`, `facts-excel.md`, `facts-host.md`, `harness-study.md`, by section.
  The rulings: `STATIONX-DECISIONS.md` row n. The Oxygen blueprint: `OXYGEN-BLUEPRINT.md` section n. The design
  reference draft: `XADDIN-DESIGN-REFERENCE.md`, decision Dn.
- Web sources by URL and section; read on 2026-12-01 through the facts files, or on 2026-12-03 by this run (section 20).
- "(unverified)" marks what no source or test settled; each such point has a spike question in section 17.
- Every effort figure is an estimate for one developer who knows the code, in working days (d).
- C# below is C# 7.3, the add-in's language version (`facts-ui-build.md` 5.1), and is a design sketch, not code.

## Progress log

- 2026-12-01: skeleton created; reading inputs.
- 2026-12-01: inputs read (facts-ui-build, facts-excel, facts-host, harness-study, decisions, concept page, Oxygen
  blueprint 3-5, facts-runtime 1, design reference 0-1, 4, D7-D9, Supabase checkout). Next: web sources for DPI,
  printing text, window placement, UIA; then part A.
- 2026-12-03: resumed by a new run (the earlier run left only this skeleton). Inputs re-read: facts-ui-build,
  facts-excel, facts-host (sections 2, 6-9), harness-study (0-1), decisions, concept page (template.html in full),
  Oxygen blueprint (rulings, 3.1-3.5, 4.6, 5.1-5.3), design reference (0, 2.3, D7-D9, D13-D16, D19, D24-D25),
  design-the-experience SKILL.md and profile-template.md. Code citations re-checked at b3a4b11; open PRs and issues
  listed with `gh`; web sources fetched (section 20).
- 2026-12-03: part A written section by section (sections 1 to 17), then part B (18), the owner's decisions (19),
  the sources (20) and the summary (0). Every cited line re-checked at b3a4b11 or at the Supabase pin; tables checked
  for column counts. Nothing was written inside any repository.

## Contents

0. Summary
1. Inputs, rules and boundaries
2. Assemblies and the dependency rule
3. The window: one per workbook, ownership, activation, closing, several workbooks, Excel exiting, keyboard
4. DPI strategy
5. The regions and their responsibilities
6. The module-facing API
7. The editing infrastructure
8. The drawing host
9. Theming
10. Keyboard and UI Automation
11. Size and position memory
12. Threading
13. Failure behaviour
14. Testing the shell
15. Estimates for part A
16. Risks
17. Spike questions
18. Part B: interface intake (stage 1 of design-the-experience)
19. The owner's decisions
20. Sources

## 0. Summary

- **The window** (section 3). One modeless `Form` per module and workbook, owned by the workbook window it was opened
  from: Windows keeps it above that workbook, hides it with it and destroys it with it, so nothing has to be
  re-owned (the two Microsoft pages on re-owning contradict each other). Each window has one data source, one undo
  history and one set of workbook events. Cleanup runs when the window's handle dies, because a native owner's
  destruction may skip `FormClosing`. Excel's message loop may not deliver Tab, Enter and Escape to a modeless form,
  and Xadd-in's own message filter probably hides Office's component manager from WinForms; forwarding through that
  filter is the first fix to try, a thread-scoped hook the fallback. Decision D-S1.
- **DPI** (section 4). Per Monitor v2 through a context block at creation; the shell scales everything from logical
  units at the window's own DPI, creates fonts by pixel size and handles `WM_DPICHANGED` itself; System aware
  automatically where that is unavailable. The rule that is easy to miss: every change to shell controls goes through
  one dispatcher into the window's own message handling, because Excel events, and probably `await` continuations,
  run in System aware context. Decision D-S2.
- **Regions** (section 5) are native controls: Windows' frame, a `ListView` with groups for the sidebar, native
  buttons, a `DataGridView` table editor, a `SplitContainer` and `TabControl` for the pane, a `StatusStrip`.
  Owner-drawn: the list items, badges, tab text and the canvas. Decision D-S6 (the tab strip in a dark theme).
- **The module API** (section 6): one factory, immutable descriptors and small view interfaces, in C# 7.3. It is
  reconciled with the finished module-system design (1.4): `IModuleHost.Shell` is this design's `IShellHost`, and
  this design asks that design for two changes: Oxygen's role names for its `ITheme`, and the shell's own dispatcher
  for anything that touches shell controls.
- **Editing** (section 7) implements ruling 2 once: a table adapter by header names and row keys; write-through with a
  waiting queue when Excel is busy, never by switching `EnableEvents` off; change detection by per-workbook events
  plus a fingerprint re-read on activation (G17, invariant culture, the host's SHA-256); an undo stack for window
  edits that refuses to overwrite a manual change; one validation pipeline for both origins; one findings model whose
  fixes are ordinary undoable edits. Every window edit clears Excel's own Undo history. Decisions D-S3, D-S4, D-S5.
- **Drawings** (section 8): a renderer-neutral scene relative to a local origin in double, colour roles instead of
  values, a double-precision view transform with culling in world space, hit-testing through entity references shared
  with rows and findings, one back buffer per window, printing at a paper scale. The drawing colour roles are an
  Oxygen need.
- **Theming** (section 9) goes through one provider: today's DialogTheme values, light only, until Oxygen's generated
  C# exists (Oxygen v0.1 has merged two of its four steps); Office's theme read from an undocumented registry value at
  open and on activation; contrast themes wait for the open decision D8.
- **Accessibility and memory** (sections 10, 11): names on every region, live status items, real text in findings, an
  accessible canvas, F6 between regions; placement in a local file per module and monitor layout, restored with
  `SetWindowPlacement`.
- **Where the Excel code lives** (section 2): in the host, so mbi.platform loads without Excel for the gallery and
  builds in hosted CI. Decision D-S7.
- **Effort** (sections 15, 17): about 60 to 87 working days for part A, after a spike of about 10 to 11 days for the
  window, DPI and build questions, plus the Excel spike already estimated in `facts-excel.md` (all estimates).
- **Part B** (section 18): 54 elements with their states, the code that draws something similar today and a Supabase
  candidate for each, pending the design profile. Xadd-in has no design profile, so the study stops at intake;
  nothing collides with the shell's files, and the Module tab work waits for open PRs #33, #79 and #80.
- **Seven decisions** for the owner, each on its own (section 19).

# Part A. Architecture

## 1. Inputs, rules and boundaries

### 1.1 What binds this design

| Source | What it fixes for the shell |
|---|---|
| Ruling 1 | Inputs live in StationX tables inside the user's workbook. The shell edits workbook tables; it has no file of its own |
| Ruling 2 | The window is the editor and the tables are the single truth: no private copy, each edit written to its table at once, tables re-read at once when one changes while the window is open, manual edits through the same checks, sheet not locked, undo is the window's own for its edits and Excel's for manual ones. Section 7 is this ruling turned into infrastructure |
| Ruling 3 | Results go to StationX-owned sheets as values with a calculation stamp and an input fingerprint, and are shown in the window. The shell offers the action and progress plumbing; the sheet writer is module work on host helpers (7.7) |
| Ruling 4 | Calculate what can be calculated; an Error blocks only the results it feeds; every finding carries the control that fixes it. The findings model has `Blocks` and `Fixes` (7.6) |
| Ruling 5 | Built from scratch: no importer, no legacy layout. The shell has no import path and copies nothing from the sample workbooks |
| Ruling 7 | The two bridges are test data only. They are the real data for tests, the gallery and the mock-ups later |
| Ruling 11, 13 | Point loops with voids; side and signed offset both kept, a disagreement an Error. The scene model holds polygons with holes (8.1) and the findings model holds a blocking Error (7.6) |
| Ruling 14 | A level difference is information, never a failure. Severity `Info` exists for exactly this, with a "differs" reading, never counted as an error (7.6) |
| Owner, 2026-12-01: module system | One host, one module contract, nothing loaded at start-up, per-user enablement through the data-driven ribbon, size and start-up budgets, a guarded host and a kill switch. The shell is loaded on the first module click, never at start-up, and is guarded (13) |
| Owner, 2026-12-01: the Module tab | A hidden "Module" tab toggled beside "Repository" in RateX > Profile, one group per module, one shared toggle helper. This is the module system's design; the shell starts where a group's button is pressed |
| Owner, 2026-12-01: one window | One modeless top-level window owned by Excel, no task pane: a collapsible left sidebar, the selected section in the centre with its action row, a right side pane with drawing tabs that opens and closes, and a status bar. Built once in mbi.platform for every module and for Xadd-in's own tools; the shell owns window behaviour, sidebar and collapse, side pane and tabs, status bar, theme, size and position memory and keyboard access; a module supplies only its sections, pane tabs, actions, status items and checks |
| Owner, 2026-12-01: drawings | Built-in GDI+ over one renderer-neutral scene (screen, print, later DXF), coordinates relative to a local origin in double precision before drawing; libraries only for exports, later |
| Owner, 2026-12-01: interface work | design-the-experience; Xadd-in has no design profile yet, so interface work stops at stage 1 (part B) |
| Standing rule 1 | Native-first: native controls customised to look like the design system, never rebuilt. Every region in section 5 is a native control; owner-drawn parts are named and kept small |
| Standing rule 2 | Lowercase assembly and namespace names: `mbi.platform`, `mbi.stationx.core`, `mbi.stationx.ui` |
| Standing rule 3 | Generic industry terms in code and interface; another product may be named only in comments and documents |
| Standing rule 5 | Supabase at pin 86c813ec is the design system; its tokens come from Oxygen as generated C#, not built yet. Until then the shell takes today's DialogTheme values through one provider (9.1) |

The concept page (`out/stationx-concept/template.html`) is an HTML approximation of the window, not a mock-up. Its
regions and slots are the anatomy section 5 implements (template.html:360-380); its layout values are not inputs.

### 1.2 The boundary with the module-system design

`design-module-system.md` was written in parallel and finished on 2026-12-03, after most of this file. It defines the
module contract (`IModule`: identity, `Initialize(IModuleHost)`, `RunEntryAsync`, `Shutdown`) and the services the
host gives a module (`IModuleHost`, with `Shell`, `Ui`, `Background`, `Theme`, `Workbooks`, `Dialogs`, `Settings`), and
it says of the window boundary that "its final shape is owned by `design-shell.md`" (`design-module-system.md` 1.4).
What this design takes from it:

- A module opens its window from its "open" entry command, through `IModuleHost.Shell`, which is this design's
  `IShellHost` (6.1); the module hands the shell an `IShellContentFactory` and the workbook it works on.
- When a module is switched off during a session (kill switch, plan change), the host calls
  `IShellHost.CloseAll(contentId, reason)`; the shell keeps every window under its content id for that
  (`design-module-system.md` 1.4, 5.5).
- Shutdown: the host calls `IShellHost.Shutdown()` before it tears down services (3.6).

The names the two documents use for the same things, and the points where this design asks the module design to
change, are in 1.4.

### 1.3 What changed in Xadd-in since b3a4b11

Read with `git log` and `git diff --stat b3a4b11 a7c70a9` on 2026-12-03. Citations stay at `b3a4b11` as instructed;
line numbers in these files may differ on `main`:

- `mbiXaddin/Infrastructure/UI/DialogHelper.cs` (90 lines changed) and `FluentDialog.cs` (83; the buzz on close,
  PR #46, issue #43). The shell reuses neither as its base (3.2), but confirmations go through DialogHelper (5.7).
- `mbiXaddin/Infrastructure/UI/StatusBarService.cs` (390; PR #47). That is Excel's status bar, not the shell's.
- `mbiXaddin/mbiXRibbon.cs` (+6). The Module tab and toggle will be added here by the module-system work.
- New `.claude/review-profile.md` (the review skill's profile). There is still no design-the-experience profile.
- `origin/main` (9478696) adds parts 1 to 3 of the first-run setup split; open PRs #33, #79 and #80 change
  `mbiXRibbon.cs` and `mbiXRibbon.Designer.cs` (part B, 18.1).

### 1.4 Reconciliation with design-module-system.md

| That design (1.4, 1.5) | This design | Resolution |
|---|---|---|
| "The owner decided one modeless window per module" (1.4) | one window per module **and workbook** (3.1) | the owner's words were "ONE modeless top-level window", against several windows or a task pane; whether that also means one window for all workbooks is decision D-S1. Under D-S1 B the shell's key drops the workbook and adds re-owning (3.1) |
| `IShell` on `IModuleHost` | `IShellHost` (6.1) | one type; the module design left `IShell` without members, so 6.1 gives them. `CloseAll` and `Shutdown` are called by the host only |
| `IWindowContent` (title, sections, pane tabs, status items, checks, `ContentChanged`, `Close`) | `IShellContentFactory` and `IShellContent` (6.1, 6.3) | this design's shape; `ContentChanged` becomes `IShellContext.Refresh(parts)` (pull, so the shell decides when to redraw), `Close` becomes `Dispose` |
| `SectionGroup` with `ISection` items (`Count`, `Actions`, `CreateView`) | `SectionGroup`, `SectionDescriptor`, `ISectionView` (6.3) | this design's shape; counts come from the findings model, not from each section (5.3, 7.6) |
| `IPaneTab` and `IModuleAction`, each with a `CapabilityId` | `PaneTabDescriptor`, `ActionDescriptor` (6.3) | both gain the capability id; the shell asks `IModuleAccess` and shows a locked action as disabled with its reason |
| `ICheck.RunAsync` and `Finding { Severity, Code, Message, TargetSectionId, Fix }` | `IShellContent.ValidateAsync` and `Finding` (7.5, 7.6) | this design's `Finding`: subjects (rows and drawn shapes to highlight), several fixes (the concept shows two buttons on one finding, template.html:565) and `Blocks` (ruling 4) are needed; a module may still implement its checks as a list of `ICheck` behind `ValidateAsync` |
| `IUiDispatcher` over the bootstrapper's captured synchronization context (1.5) | `IShellDispatcher` posting to the shell window (4.3 rule 2) | both stay: the module's dispatcher for work that touches no shell control; the shell's dispatcher for anything that does, because the captured context runs in System aware DPI context (4.3) |
| `ITheme` in `mbi.platform.theme`, roles "surface, text, border, accent, warning, danger, success, focus" | `IThemeService` and `ITokenProvider` (9.1) | the namespace is `mbi.platform.theme` in both; the role names must be Oxygen's contract names (`background`, `foreground`, `muted-foreground`, `destructive` ...), because Oxygen fixes them (`OXYGEN-BLUEPRINT.md` 3.2) |
| `IModuleDialogs`, owned by Excel through `GetExcelOwner()` | `IShellDialogs`, owned by the shell window (5.7) | a dialog raised from the window is owned by the window; one raised before the window exists stays Excel-owned |
| `IModuleSettings` in `Paths.LocalRoot\Modules\<id>\settings.json` | `IShellSettingsStore` (11) | the window's state file sits beside it, `Paths.LocalRoot\Modules\<id>\window.json` |
| `IWorkbookGateway` with `WorkbookRef` and `WorkbookAccess` | `IWorkbookSession` and `ITableStore` (7.1) | the gateway says which workbook and in what state; the shell opens one session per window from a `WorkbookRef` (6.1) |
| `IBackgroundRunner.RunAsync<T>(work, operationName, cancellation)` | `IBackgroundRunner` (12) | the module design's signature |

## 2. Assemblies and the dependency rule

### 2.1 Where the Excel layer lives

| Option | What it means | For | Against |
|---|---|---|---|
| **A. Office-free mbi.platform; the Excel layer in the host (chosen)** | mbi.platform defines the workbook interfaces (`IWorkbookSession`, `ITableStore`, 6.2 and 7.1); `mbiXaddin` implements them with Excel interop | mbi.platform loads with no Excel, which the gallery harness needs (the owner chose "a gallery app for the shell", `harness-study.md` intro); it builds and tests with `dotnet` on the hosted runner, while anything with Excel interop needs Office installed to build (`COMReference` through `tlbimp`, `mbiXaddin/mbiXaddin.csproj:218-253`; `facts-ui-build.md` 5.1, 5.4); the COM code sits next to the helpers it reuses (`WorksheetRenderer`, `ComInterop`, `InteropConstants`) and under one "one Release per Get" rule (`facts-excel.md` 5.1); no new assembly name | the Excel implementation is in the legacy VSTO project, which tests cannot reference (`facts-ui-build.md` 5.4); it could not be tested without Excel in any case, and its pure parts are in mbi.platform |
| B. Excel layer inside mbi.platform | one library, interop types embedded | one place | mbi.platform then needs Office to build and loses hosted CI; the gallery loads interop-bearing code |
| C. A fourth assembly for the Excel layer | `mbi.platform` stays clean, the layer is reusable by a later separate add-in | the cleanest boundary | a new assembly name outside the owner's set; not needed until the "separate add-in" exit is taken (decision D-S7) |

The pure halves of the Excel layer (header mapping, value coercion, row identity, fingerprint text, change diff) are
in mbi.platform and unit-tested; only the COM calls are in the host.

### 2.2 The assemblies

| Assembly | Target | References | Holds |
|---|---|---|---|
| `mbi.platform` | `net48`, SDK-style, C# 7.3 | BCL, `System.Windows.Forms`, `System.Drawing`, `Accessibility` | the shell window and regions; the module-facing contracts; editing core (pure) and the edit service; validation and findings; drawing (scene, view, GDI+ renderer, canvas, printing); theming contracts; placement; keyboard; threading helpers |
| `mbi.stationx.core` | `net48` or `netstandard2.0` (`facts-ui-build.md` spike 13) | BCL only | the engineering model, geometry, calculation and StationX's own rule checks, on typed inputs; no WinForms, no Excel, no mbi.platform |
| `mbi.stationx.ui` | `net48`, C# 7.3 | `mbi.platform`, `mbi.stationx.core` | StationX's shell content: sections, pane tabs, actions, status items; table schemas; the mapping from table snapshots to core inputs and from core issues to platform findings with their fixes; scene building from results |
| `mbiXaddin` (host) | existing | all three, each listed: project references are not transitive in .NET Framework (`facts-ui-build.md` 5.4) | the module host; the Excel implementations of mbi.platform's workbook interfaces; the token provider bridge (9.1); the settings store bridge (11) |

Namespaces, lowercase by the owner's rule: `mbi.platform.shell`, `mbi.platform.hosting`, `mbi.platform.editing`,
`mbi.platform.validation`, `mbi.platform.drawing`, `mbi.platform.theme`, `mbi.platform.input`,
`mbi.platform.diagnostics`. Type names stay PascalCase, as C# names types.

Why StationX's checks do not implement a platform interface directly: `mbi.stationx.core` must stay free of WinForms
so its geometry can be tested anywhere, and every platform contract lives in an assembly that references WinForms.
So the core returns its own issues (rule id, severity, subjects, data), and `mbi.stationx.ui` maps them to platform
findings with words and fix commands. The words and fixes belong to the interface layer anyway.

### 2.3 Rules that follow

1. **No mbi.platform type in a start-up path.** An assembly loads when a method naming one of its types is
   JIT-compiled, even if that line never runs (`facts-host.md` 7.3, 7.5 item 2). The host names shell types only in
   code that first runs on a module click. The guard proposed in `facts-host.md` 9.1 question 5 covers mbi.platform
   too.
2. **C# 7.3 in every new project.** The add-in compiles at 7.3 and CI never builds it, so newer syntax would pass CI
   and fail at release (`facts-ui-build.md` 5.1). No default interface members (the .NET Framework runtime does not
   support them), no records, no `init`, no switch expressions. Optional members are expressed as small interfaces
   or as delegates on descriptor classes (section 6).
3. **Shared packages at the host's versions.** Every library loads into one domain with one binding-redirect file
   (`facts-ui-build.md` 5.3, 5.5). mbi.platform needs no package beyond the framework.
4. **No mbi.platform code calls into the host directly.** Everything the shell needs from the host comes through
   interfaces it is given: the workbook session, the logger, the hasher, the settings store, the token provider,
   the dialogs. That is what lets the gallery run the shell with fakes.

## 3. The window

### 3.1 One window per workbook, or one per module

| | **A. One window per module and workbook (chosen)** | B. One window per module that follows the active workbook | C. One unowned window per module |
|---|---|---|---|
| Owner | the workbook window it was opened from, for its whole life | re-owned to each newly active workbook window | none (the Log Viewer's model, `LogViewerPanel.cs:1603-1619`) |
| Above its workbook, hidden with it when minimised | yes: "An owned window is always above its owner in the z-order ... An owned window is hidden when its owner is minimized" (Window Features, "Owned Windows") | yes, after each re-own | no: it gets a taskbar button and can fall behind Excel |
| Another workbook activated | covers it, like that workbook's own task pane | the window jumps onto the new workbook | n/a |
| Data source | fixed: one workbook's tables, one set of event subscriptions, one undo stack | rebinds at every activation: unsubscribe, re-read, re-fingerprint, swap undo stacks, show "no project here" for other workbooks | as A or B |
| Documented basis | Window Features; and Microsoft's own answer for add-in UI under SDI is per window: task panes "are now attached to a particular workbook's window in SDI" (SDI page, "Custom Task Panes"; `facts-ui-build.md` 2.4) | contradicted: Window Features says ownership "cannot" be transferred, the `SetWindowLongPtr` page says `GWLP_HWNDPARENT` "Sets a new owner for a top-level window" (`facts-ui-build.md` 2.2); Raymond Chen calls changing an owner "not a normal operation" (Old New Thing, 2010-03-15); the known workaround is an MVP article for VBA userforms that re-owns on `WindowActivate` (jkp-ads.com, "Keeping Userforms on top of SDI windows in Excel 2013 and up", page 2) | none |
| Precedent in Xadd-in | `TaskPaneManager` keeps one pane per window handle (`mbiXaddin/UI/TaskPane/TaskPaneManager.cs:5-18`, `:278-317`) | no re-owning code anywhere (`facts-ui-build.md` 2.2) | the Log Viewer |
| Extra cost (estimate) | baseline | +2 to 3 d (re-own, rebind, the "no project" state) plus spike risk | baseline, worse behaviour |

**Choice: A.** It uses ownership as Windows defines it, needs no re-owning, and gives every window one data source,
which is what ruling 2's "no private copy" and per-workbook change detection need (`facts-excel.md` 2.5:
`AfterRemoteChange` exists only per workbook). The concept page says the window "works on the active workbook" and
updates or asks when the workbook changes (template.html:353); under A, opening StationX from another workbook opens
that workbook's window instead, and the title names the workbook. Because the concept page leaned the other way,
this is the owner's decision D-S1 (section 19).

Rules under A:

- **Identity.** A window is keyed by (content id, workbook). The workbook key is the session's held `Workbook`
  reference, which the session keeps anyway for `AfterRemoteChange` (`facts-excel.md` 2.5); within one domain one COM
  identity has one RCW (the `ReleaseComObject` remarks quoted in `facts-excel.md` 2.5), so reference equality holds.
  `FullName` is only for display and logs; it changes on Save As, so the title refreshes on `WorkbookAfterSave`.
- **One instance per key.** A second click activates the existing window.
- **The anchor.** The anchor window is `Application.ActiveWindow` at the click. Its `Hwnd` travels as an `int`
  turned into an `IntPtr`, which is safe in 64-bit Excel because only the lower 32 bits of an HWND are significant
  (`facts-ui-build.md` 2.2).
- **Application-scoped tools** (a later Data Explorer in the shell) follow the same ownership: owned by the window
  they were opened from. Their content is not tied to that workbook, so when the owner closes, the tool closes and
  reopens from the ribbon with its state restored from settings.

### 3.2 Creating and showing the window

1. The ribbon click arrives on Excel's thread in System DPI aware context (Office DPI page, "Custom ribbon
   extensibility"; `facts-ui-build.md` 3.3). The module host checks enablement and plan and runs the module's "open"
   entry command, which calls `IShellHost.OpenOrActivate(factory, workbook)` (1.2).
2. The host's anchor source resolves the workbook to its window and `Hwnd` (at the click, `ActiveWindow`), and
   refuses three cases with a message:
   no workbook, a Protected View window (its workbook is outside `Workbooks` and not editable, `facts-excel.md` 3.3),
   and a legacy shared workbook (it cannot contain tables at all, `facts-excel.md` 3.5).
3. Registry lookup by key; if found, activate that window and return.
4. Enter the DPI context block (section 4), construct `ShellWindow`, let the factory create the module's content
   inside the same block (child controls must be created in the window's context, 4.3 rule 1), apply the remembered
   placement (section 11), then `Show(owner)` with the anchor wrapped as an `IWin32Window`, and leave the block.
5. Bind: hold the workbook, subscribe its events (7.3), read the tables (7.1), run validation (7.5), render.

`ShellWindow` derives from `Form`, not from `FluentDialog`. FluentDialog is borderless, centred on its parent, fades
in, closes on Escape and installs a global low-level mouse hook that "buzzes" on every click outside it
(`mbiXaddin/Infrastructure/UI/FluentDialog.cs:44-57`, `:256-322`): the model of a modal dialog, and the opposite of a
long-lived editor. Window settings: Windows' own sizable frame (resize, snap, maximise, the system menu and
Alt+Space, none of which a borderless form has, `facts-ui-build.md` 1.1); no taskbar button (it is owned); no
minimise box, because it already hides with its owner (stage 2 may revisit); a minimum size from the regions'
minimum widths at the window's DPI.

`Form.Show(IWin32Window)` is how a native handle becomes the owner; it throws if the form is already visible
(`facts-ui-build.md` 2.2), so the owner is set once, at the first show, which option A needs anyway. The shell has its
own small `IWin32Window` wrapper in mbi.platform, the same idea as the host's `ExcelWindow`
(`mbiXaddin/Infrastructure/UI/DialogHelper.cs:53-58`).

### 3.3 Activation and focus with Excel

The shell and the workbook windows are top-level windows of one process, so moving between them is an activation
inside the application (`WM_ACTIVATE`), not between applications (`facts-ui-build.md` 2.3). Rules:

- **The shell never takes activation by itself.** Refreshes caused by Excel events update content without
  activating the window or moving focus.
- **On activation:** re-read the Office theme (9.2); check the tables by fingerprint (7.3), which also catches what
  no event announced; WinForms restores focus to the last focused control.
- **On deactivation:** commit an open cell or field editor, so a value typed before clicking into Excel is written,
  as Excel itself commits a cell when focus leaves it.
- **No "active" lookups for the shell's own data.** What `ActiveWindow` returns while the shell has focus is
  unverified (`facts-ui-build.md` 2.4, spike 3). The session holds its workbook, and every write names its workbook
  and sheet explicitly. The export path's habit of `ActiveWorkbook` plus `sheet.Activate()`
  (`mbiXaddin/Infrastructure/Engines/ExportEngine.cs:1313-1320`, `WorksheetRenderer.cs:459-509`) is not reused for
  StationX writes.
- **"Show in sheet"** is the one place the shell moves Excel's selection, on the user's request: activate the anchor
  window and select the row's cell. Selecting and activating are costly and move the user (`facts-excel.md` 6.3).
- **On close,** the shell activates its owner window. Whether Windows does this by itself for a native owner is
  unverified (spike S3), so the shell does it explicitly.

### 3.4 Closing

The window closes in five ways: the user closes it; its workbook closes and Windows destroys it with its owner
("The system automatically destroys an owned window when its owner is destroyed", Window Features); the module is
switched off (`CloseAll`); Excel exits (3.6); the shell faults (section 13).

- **Nothing to save.** Write-through (ruling 2) means the tables hold every committed edit. What can remain is an open
  editor (committed on deactivation and on close) and edits Excel refused (7.2). If refused edits remain when the user
  closes, the shell asks once: retry now, or discard.
- **Cleanup runs in `OnHandleDestroyed`,** which runs whenever the window handle dies. Whether WinForms raises
  `FormClosing` or `FormClosed` when a native owner destroys the window is unverified (`facts-ui-build.md` 9 Q1,
  spike S3), so nothing that must happen is put there. Cleanup: cancel background work, unsubscribe workbook events,
  release the held `Workbook` reference once, dispose the content, remove the registry entry.
- **`WorkbookBeforeClose` is not the close.** It is commonly reported to fire before the save prompt, and the user can
  still cancel (`facts-excel.md` 7.2 Q15, unverified); the shell only commits editors there.
- **Placement is saved as it changes,** not at close (section 11), so an abrupt destruction or a power cut loses
  nothing.

### 3.5 Several workbooks and windows

- One window per workbook that has StationX open; each with its own data, events, undo and findings.
- **A second window of one workbook** (View > New Window): StationX opened from it activates the workbook's existing
  window, still owned by the first workbook window. If the user closes that first window while the workbook stays
  open in the second, Windows destroys the StationX window with it; reopening is one click and loses nothing. A
  recorded limitation of A; re-owning (option B) is what would avoid it.
- **Memory.** Each window has one canvas back buffer, 14.7 MB at 2560 x 1440 and 32 bits per pixel
  (`facts-ui-build.md` 3.4). A window hidden with its minimised owner releases its buffer. 32-bit Excel on 64-bit
  Windows has the full 4 GB with Large Address Aware (`facts-ui-build.md` 7).
- **A workbook with no StationX tables** opens the window in its empty state with the module's "create the project
  tables" action (7.1).

### 3.6 Excel exiting

`ThisAddIn_Shutdown` runs once: ribbon, then `Bootstrapper.Shutdown`, then the message filter, then the handlers
(`mbiXaddin/ThisAddIn.cs:283-310`). The host adds one first step: `IShellHost.Shutdown()`, which closes every shell
window without prompts, in bounded time, and never throws. Normally the windows are already gone, destroyed with
their workbooks as Excel closed them (the exact order is unverified, spike S3). The shell subscribes to no static
`SystemEvents` event, so nothing outlives it: those handlers run on the thread that monitors system events and must
be detached or they leak (SystemEvents class remarks; `UserPreferenceChanged` caution).

### 3.7 Keyboard on Excel's message loop

Facts:

- In an Office add-in, "the main window (the Office window) still owns the message pump, so, all the keystroke
  messages are taken by the host application and not dispatched to the modeless dialog box", which "doesn't happen
  with modal dialogs, because these get their own message pump" (Andrew Whitechapel, "Message Hooks in Add-ins",
  archived Microsoft blog, 2009-02-24).
- WinForms integrates with Office by finding Office's component manager: it reads the thread's COM message filter,
  asks it as an `IServiceProvider` for `SID_SMsoComponentManager`, and installs its own manager if none is found; on
  form activation it calls `FOnComponentActivate`, and Office's loop then calls WinForms' `FPreTranslateMessage`
  (dotnet/winforms `Application.ComponentThreadContext.cs`, `GetExternalComponentManager` and `FormActivated`, read on
  source.dot.net on 2026-12-03). That is the .NET port; that .NET Framework 4.8 does the same is unverified.
- Xadd-in replaces the thread's filter first thing at start-up (`mbiXaddin/ThisAddIn.cs:255`) with one that implements
  only `IOleMessageFilter` (`mbiXaddin/Infrastructure/UI/IOleMessageFilter.cs:39`), keeping the previous filter in
  `_oldFilter` (`:55`, `:77`). If WinForms first looks for the manager after that, it will not find Office's.

| Option | What | For | Against |
|---|---|---|---|
| A. Forward (ruled out, see below) | the host's `MessageFilter` also implements the COM `IServiceProvider` and forwards `QueryService` to `_oldFilter` | restores the integration WinForms was designed for; a small change in one host file; no hook | unverified that Office's filter answers it in this Excel; COM interop details |
| **B. Route (chosen)** | a thread-scoped `WH_GETMESSAGE` hook, installed only while a shell window is active, passes key messages aimed at shell controls through `Control.PreProcessControlMessage` and swallows the ones it handled | works whatever the host's filter does; the pattern the same post describes | a hook in the message path of Excel's thread ("inserting a hook obviously slows down the whole system slightly", same post); careful unhooking |
| C. Nothing | rely on what happens to work | none | Tab, Enter, Escape, arrows and mnemonics are the core of editing |

**Choice: B (#1332, PR #1337, 2026-12-21).** The design first chose "A, with B ready". A probe on a hidden desktop then
ruled A out on .NET Framework 4.8, for two reasons. First, a modeless form shown and activated outside `Application.Run`
never asks the thread's message filter for a component manager: a filter that implemented COM `IServiceProvider` saw
`QueryService` called 0 times, and WinForms' `ThreadContext.componentManager` stayed null. Second, even if WinForms did
ask, `Marshal.GetObjectForIUnknown` on Xadd-in's managed filter returns the managed object itself, so WinForms' cast to
its internal `IOleServiceProvider` would fail. B is built as `NativeKeyRoute`
(`mbiXaddin/PlatformBridge/NativeKeyRoute.cs`), behind `IShellWindowApi.RouteKeys`. The shell window holds the route
only while it is active, and the route is unhooked on deactivation, on destruction and on the AppDomain's unload. Tests
pin it on a loop that keeps keys as Excel's does (`NativeKeyRouteTests`). The proof in Excel itself is the owner's check
on #1332. The shell's keyboard model (section 10) is written against WinForms' ordinary pre-processing
(`ProcessCmdKey`, `ProcessDialogKey`, `IsInputKey`), which B delivers. B's hook is thread-scoped, unlike FluentDialog's
global `WH_MOUSE_LL` hook (`FluentDialog.cs:268-280`).

## 4. DPI strategy

### 4.1 The facts that decide it

- **Office allows it.** "Your Office solution can create top-level windows that are in any DPI awareness mode"; calls
  from Office arrive in System DPI aware context, ribbon callbacks included; "You can't rely on the Process DPI
  Awareness"; child windows parented to Office windows get no DPI change notifications, and "Office does not support
  Per Monitor v2" there (Office DPI page; `facts-ui-build.md` 3.3).
- **Windows fixes a window's mode at creation.** A window's awareness is the calling thread's at creation, and its
  window procedure runs in that context ("The DPI Awareness Context"; `facts-ui-build.md` 3.3). Per Monitor v2
  (Windows 10 1703 and later) adds DPI change notifications for the whole window tree, automatic scaling of the
  non-client area, per-monitor menus and dialogs, better comctl32 scaling and theme parts at the window's DPI
  (DPI_AWARENESS_CONTEXT page, "DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2", read 2026-12-03).
- **A window cannot host children of another mode by default.** With the default hosting behaviour a window "cannot
  create or re-parent child windows with a different DPI_AWARENESS_CONTEXT" (DPI_HOSTING_BEHAVIOR page, Constants,
  Windows 10 1803 and later, read 2026-12-03).
- **`WM_DPICHANGED` must be handled.** Its `lParam` is "a suggested size and position of the current window scaled
  for the new DPI"; without `SetWindowPos` to it, the window "will grow or shrink with respect to everything else on
  the new monitor" (WM_DPICHANGED page, Parameters and Remarks, read 2026-12-03).
- **WinForms' own per-monitor support is limited** and needs a manifest entry, a configuration key and visual styles;
  whether it can be switched on inside Excel is unverified (`facts-ui-build.md` 3.3).
- **GDI+ does no DPI scaling**; `Graphics.DpiX` is not a per-monitor source; GDI+ `Matrix` is single precision
  (`facts-ui-build.md` 7).
- **Xadd-in caches one factor per process** from the desktop DC, which is the system DPI on every monitor
  (`mbiXaddin/Infrastructure/UI/DialogTheme.cs:33-43`; `mbiXaddin/Infrastructure/Icon/IconService.cs:141-157`), and
  does not scale point-sized fonts by rule (`DialogTheme.cs:77-78`).

### 4.2 Options

| Option | What | For | Against |
|---|---|---|---|
| A. System aware | create the window straight from the click, no context block | no code; `DialogTheme.Scale` works as it is | bitmap-stretched, so blurry, on any monitor whose scale differs from the system's (DPI_AWARENESS_CONTEXT page, SYSTEM_AWARE) |
| B. Per Monitor v2 with WinForms' support | the configuration key `DpiAwareness=PerMonitorV2` in `mbiXaddin.dll.config`, then WinForms rescales | least shell code, if it works | unverified inside Excel; the key applies to the add-in's whole domain, so it may change every existing dialog and task pane (`facts-ui-build.md` 9 Q6) |
| **C. Per Monitor v2 by context block, scaled by the shell (chosen)** | create the window inside a `PER_MONITOR_AWARE_V2` context block; the shell lays out from logical units at the window's DPI and handles `WM_DPICHANGED` itself | sharp on every monitor; contained in the shell, which computes its layout from logical units anyway; independent of an unverified, domain-wide switch | more shell code (4.3); some WinForms internals may still use system metrics (spike S6) |

**Choice: C, falling back to A automatically** where Per Monitor v2 is not available. The concept requires the window
to stay sharp on any monitor (template.html:302, :363). C gives that without touching anything outside the shell, and
the same layout engine runs A when the context cannot be set. Whether to accept A for the first version if C costs
more than estimated is decision D-S2.

### 4.3 The rules C imposes

1. **Context block at creation.** `using (DpiContext.Enter(DpiAwareness.PerMonitorV2)) { create; show; }`.
   `SetThreadDpiAwarenessContext` returns the old context and returns NULL, changing nothing, when the context is
   invalid (SetThreadDpiAwarenessContext page, Return value; Windows 10 1607 and later). The block always restores
   the old context. Child controls are created inside the block or inside the window's own message handling.
2. **One dispatcher.** Any change to the shell's controls that starts outside the window's own message handling (an
   Excel event, a background result, a timer) goes through `IShellDispatcher.Post`, which is `BeginInvoke` on the
   shell form: the callback then runs inside the form's window procedure, where Windows has switched the thread to
   the form's context. Two consequences:
   - an Excel event handler runs in System aware context (Office's context block), so building or measuring shell
     controls straight from it would create them in the wrong mode, which the default hosting behaviour forbids;
   - `await` continuations resume through WinForms' synchronization context, which posts to the thread's marshalling
     control; Xadd-in creates that context at start-up from a throw-away control (`mbiXaddin/Bootstrap/Bootstrapper.cs:877-890`),
     so continuations would run in that control's System aware context (inference from the Win32 rule above; spike S2
     measures it). Shell code therefore never touches controls directly after an `await`; it posts.
3. **Logical units everywhere.** Every shell size is in device-independent units of 1/96 inch, turned into pixels as
   `round(dip x dpi / 96)`, with `dpi` from `GetDpiForWindow` (or the system DPI in fallback mode), recomputed on each
   `WM_DPICHANGED`, as the WM_DPICHANGED page's own example scales with `MulDiv(value, dpi, 96)`.
4. **Fonts by pixel size.** The theme's type ramp is in points; the shell creates fonts with `GraphicsUnit.Pixel` at
   `pt x dpi / 72`, cached per (role, DPI) and disposed when the DPI changes. A point-sized font resolves against
   the system DPI, so DialogTheme's "points need no scaling" (`DialogTheme.cs:77-78`) holds only at the system DPI
   (`facts-ui-build.md` 3.4).
5. **On `WM_DPICHANGED`:** suspend layout; give every control its font for the new DPI; recompute row heights, column
   widths, button minimums, splitter and sidebar widths from their logical values; `SetWindowPos` to the suggested
   rectangle; resume layout; re-render the canvas buffer; re-render icons.
6. **Icons from vectors per DPI.** Icons are rendered at logical size times the window's scale through the house SVG
   renderer, as `IconService` already renders ribbon icons at logical size times scale (`IconService.cs:137-141`), but
   with the window's DPI instead of its cached factor. Image lists are rebuilt per DPI.
7. **No process-wide factor in shell code.** `DialogTheme.Scale` and `IconService`'s factor are not used by the shell.
8. **The canvas** converts pen widths and text sizes from millimetres or logical units at the window's DPI, never
   from `Graphics.DpiX` (section 8).
9. **The non-client area** is scaled by Windows in Per Monitor v2; no `EnableNonClientDpiScaling` call.
10. **Native controls** get comctl32's improved scaling in Per Monitor v2; WinForms internals that read system metrics
    at the system DPI (scroll bar width, for example) may stay at system size (spike S6).
11. **Owner of another mode.** The shell (Per Monitor v2) is owned by a workbook window in Office's Per Monitor (v1)
    context. Ownership is not parenting, so the hosting rule does not apply; z-order and activation across modes are
    unverified (`facts-ui-build.md` 9 Q8).
12. **"Optimize for compatibility"** puts Office in System aware mode by the user's choice (`facts-ui-build.md` 3.3);
    whether a Per Monitor v2 top-level window still behaves then is part of spike S2.

### 4.4 Fallback mode

The shell runs in System aware mode, with the same layout engine and the system DPI, when the context API is missing
(before Windows 10 1607), when `SetThreadDpiAwarenessContext` returns NULL for Per Monitor v2 (before 1703), or when
a hidden support setting forces it. The mode is logged once per session. Nothing else changes.

## 5. The regions and their responsibilities

The anatomy is the concept page's (template.html:362-379): title bar, sidebar, centre, side pane, status bar, each
with a slot. Every region is a native control, customised (standing rule 1); the owner-drawn parts are listed in 5.8.

### 5.1 The regions at a glance

| Region | The shell owns | The module supplies (slot) | Native control | Precedent in Xadd-in |
|---|---|---|---|---|
| Frame and title bar | window behaviour, title composition, dark title bar | its name, the project title (6.3) | Windows' frame (`FormBorderStyle.Sizable`) | the Log Viewer's plain form (`LogViewerPanel.cs:1603-1619`) |
| Sidebar | the list, groups, current item, counts from findings, collapse to icons, the project card, keyboard | sections: label, generic term, icon, group (6.3) | `ListView`, Details view, one column, groups, owner-drawn items | the Log Viewer's owner-drawn list (`LogViewerPanel.cs:908-934`, `:930-931`) and session sidebar (`:1459-1534`) |
| Centre header | title, subtitle, the action row and its states | actions; a live subtitle | `Label`s and a `FlowLayoutPanel` of `Button`s | `FluentButton` (`mbiXaddin/Infrastructure/UI/FluentButton.cs:22-121`) |
| Centre body | scrolling, the building blocks (5.4), banners, empty and loading states | the section's content | a scrolling `Panel` hosting the module's controls | none for an editor |
| Side pane | open, close, width, tabs, caption line, which tab goes with which section | pane tabs (6.3) | `SplitContainer` and `TabControl` | `SchemaGuidePanel`'s split and tabs (`mbiXaddin/UI/TaskPane/Views/SchemaGuidePanel.cs:51-69`) |
| Status bar | layout, built-in items, live announcements | status items (6.3) | `StatusStrip` with `ToolStripStatusLabel`s | the Log Viewer's status panel (`LogViewerPanel.cs:1120-1141`) |
| Overlays | confirmations, tooltips, banners | the words | the host's dialog family; native `ToolTip` | `DialogHelper` (`DialogHelper.cs:79-152`) |

Layout by docking: the status strip docks bottom, the sidebar panel left, and a `SplitContainer` fills the rest with
the centre in its first panel (header, banner strip and body docked top, top and fill) and the side pane in its
second. One `ListView` for all sections keeps the window's handle count flat: Windows keeps per-process USER and GDI
handle quotas shared with Excel and every add-in (`facts-ui-build.md` 4.1).

### 5.2 Frame and title bar

- Windows draws the frame: resize, snap, maximise, system menu and keyboard access come with it.
- The title is composed by the shell from the module's name, the project title and the workbook name. The order is
  stage 2's; Supabase writes page titles most specific first (`apps/design-system/content/docs/ui-patterns/navigation.mdx@86c813ec:18-27`),
  a candidate reference.
- Dark title bar: `DwmSetWindowAttribute(DWMWA_USE_IMMERSIVE_DARK_MODE = 20, TRUE)` when the resolved theme is dark,
  FALSE when light ("Support Dark and Light themes in Win32 apps", "Enable a Dark mode title bar for Win32
  applications"); the attribute "is supported starting with Windows 11 Build 22000" (`OXYGEN-BLUEPRINT.md` 3.5
  table), so older systems keep the light bar.
- The window's accessible name is its title (section 10).

### 5.3 Sidebar

Responsibilities: list the module's sections under their groups; show which one is current; show each section's
count of Errors (and, if stage 2 asks, Warnings) from the findings model, never from the module directly; collapse
to icons and expand; show the project card above the list and an optional footer.

| Control option | For | Against |
|---|---|---|
| **`ListView` with `ListViewGroup`s, owner-drawn items (chosen)** | Windows draws the group headers, "a textual header followed by a horizontal line" (ListView.Groups remarks); items are selectable, keyboard-navigable and exposed to UI Automation by the native control; owner-drawn items carry the two-line label, icon and count; `ShowItemToolTips` covers the collapsed state; Xadd-in already owner-draws a `ListView` (`LogViewerPanel.cs:930-931`) | groups need visual styles, which VSTO turns on (`mbiXaddin/ThisAddIn.Designer.cs:46`; the remarks say groups appear only after `EnableVisualStyles`); group headers keep Windows' colours in a dark theme; row height for two lines is set through the image list height (spike S5) |
| `TreeView` | the Windows navigation-pane control, full keyboard and UIA | tree semantics and expand/collapse glyphs the flat groups do not have; non-selectable group nodes need custom code |
| Owner-drawn `ListBox` (the Log Viewer's sidebar, `LogViewerPanel.cs:1490-1499`) | simplest drawing | no group headers: they would be selectable rows, with custom keyboard skipping and custom accessibility |

Collapse: the panel toggles between its expanded and icon widths (logical units); collapsed, the groups are hidden
(`ShowGroups = false`), the project card and footer are hidden, labels are not drawn, and each item's tooltip carries
its label and count, which matches the concept (template.html:151-153). The collapse button is a native `Button`
with an icon, reachable by Tab; its accessible name says what it does and its state (expanded or collapsed).

### 5.4 Centre header and body

- **Header.** The section title, and under it either the section's generic term or a live subtitle the section
  supplies (the concept's "1 error · 2 differences", template.html:600). The action row is a `FlowLayoutPanel` of
  native `Button`s, one per `ActionDescriptor` (6.3): a primary, secondaries, a destructive kind that confirms first,
  disabled actions with their reason as tooltip and accessible description, a running state while an action works.
  "Show drawings" appears in the row only while the pane is closed (template.html:313, :616).
- **The button control.** Stage 2 decides the look. The architecture fixes only that each action is a real `Button`
  (focus, `AcceptButton` semantics, the button role), as `FluentButton` already is (`FluentButton.cs:22`). FluentButton
  itself is not reused as is: its font and radius are typed literals (`:41`, `:59`) and its corners and focus ring do
  not scale. The shell's button keeps the same idea, a `Button` subclass, painted from tokens at the window's DPI, or
  a `FlatStyle.System` button where stage 2 prefers the platform's look.
- **Body building blocks** the shell provides, so every module draws the same way:

| Block | What | Native base |
|---|---|---|
| `TableEditor` | an editable grid bound to one table snapshot: typed columns, two-line headers (label and generic term), units, row tints from findings, pending-write markers, insert and delete rows, "Show in sheet", virtual mode for large read-only results | `DataGridView` (no editable grid exists today; both grids are read-only, `mbiXaddin/UI/TaskPane/Views/DataExplorerPanel.cs:134-178`, `SchemaGuidePanel.cs:154-181`) |
| `Field` | label, generic term, input, unit, error line, pending marker; the computed variant is read-only | `TextBox` inside the one field shell decision D16 allows (`XADDIN-DESIGN-REFERENCE.md` D16; today's painted host, `mbiXaddin/Infrastructure/UI/LicenseActivationDialog.cs:172-212`) |
| `FindingCard` | severity icon, title, rule id, detail, fix buttons | real `Label`s and `Button`s in a panel, so a screen reader reaches every word (unlike `ModernDialog`'s painted body, `mbiXaddin/Infrastructure/UI/ModernDialog.cs:181-199`) |
| `Badge` | a short status word ("Matches", "Differs", "S-01") | painted, small; its text is also the owning cell's or label's accessible text |
| `Banner` | a window-level message with one or two actions (read-only file, Excel busy, faulted area) | `Label`s and `Button`s in a panel docked under the header |
| `EmptyState`, `LoadingState` | what a section shows with no data, or while reading | `Label`s, a `Button`, a progress indicator |

### 5.5 Side pane

- Open and close: `SplitContainer.Panel2Collapsed`. Closing returns the space to the centre; "Show drawings"
  reopens it. Each section names the pane tab it opens with, or none, which closes the pane, as the concept's
  sections do (template.html:595-602, :626).
- Width: the splitter is the native one, keyboard-movable when focused; its position is kept as a fraction of the
  window in logical units and remembered (section 11).
- Tabs: a native `TabControl`, decision D24's option A (`XADDIN-DESIGN-REFERENCE.md` D24), with owner-drawn tab
  text for the token colours. The close control is a native `Button` placed at the right end of the tab row, reachable
  by Tab. A native tab strip keeps Windows' chrome in a dark theme (the design reference marks this "to verify");
  whether that is acceptable is decision D-S6.
- Caption line: under the tabs, the tab's title, generic term and the view's caption (the concept's "Grid 5 m ·
  bearing ...", template.html:687).

### 5.6 Status bar

- A `StatusStrip`: Windows lays out its items and gives them the status-bar role; `ToolStripStatusLabel.LiveSetting`
  makes a label a UI Automation live region (.NET Framework 4.8; ToolStripStatusLabel.LiveSetting page).
- Built-in items: the workbook (with read-only or other state); counts from the findings model (Errors, and the
  "differs" information count for StationX); background progress (a `ToolStripProgressBar` with cancel); the write
  state ("waiting for Excel", 7.2); the theme note the concept shows ("Theme follows Office", template.html:310, :493).
- Module items: through `StatusItemDescriptor` (6.3), for example StationX's "Calculated just now".
- Colours: a `ToolStripProfessionalRenderer` with a colour table from tokens, the platform's own customisation point.

### 5.7 Overlays

- **Confirmations** ("Replace the result sheets?", "N edits are waiting for Excel") go through `IShellDialogs`,
  which the host implements with `DialogHelper`, so dialogs stay one family; the owner is the shell window, not
  `Application.Hwnd` (`DialogHelper.cs:283-299`), so the dialog sits on the window that asked. DialogHelper always
  takes Excel's handle today, so it gains an overload that accepts an owner (a small host change).
- **Tooltips** are the native `ToolTip`; with .NET Framework 4.8 they can also show on keyboard focus behind one more
  switch (`facts-ui-build.md` 4.2).
- **Banners** are in the window (5.4), never a separate window or a toast.

### 5.8 What is owner-drawn, and why

Only these, each with a reason a native control cannot meet: the sidebar items (two lines, icon and count in one
row); badges; the tab text colours; the canvas (section 8). Everything else is a native control with tokens on the
properties it exposes (`BackColor`, `ForeColor`, `Font`), the boundary decision D16 set
(`XADDIN-DESIGN-REFERENCE.md` D16, decided 2026-11-30).

## 6. The module-facing API

C# 7.3, in `mbi.platform`. Descriptors are immutable classes built by the module; views are interfaces the module
implements; services are interfaces the shell implements and hands to the module. The editing types used here
(`IWorkbookSession`, `IEditService`, `WorkbookSnapshot`, `EntityRef`) are specified in section 7. XML comments are cut
to one line each.

### 6.1 Between the host and the shell

```csharp
namespace mbi.platform.hosting
{
    /// Implemented by the shell. A module reaches it as IModuleHost.Shell (design-module-system.md 1.5).
    public interface IShellHost
    {
        void OpenOrActivate(IShellContentFactory factory, WorkbookRef workbook); // UI thread; workbook null for Application scope
        void CloseAll(string contentId, string reason);                          // host only: module switched off mid-session
        void Shutdown();                                                         // host only: first step of shutdown; never throws
    }

    /// What the module contract returns. One per module or tool.
    public interface IShellContentFactory
    {
        string ContentId { get; }                     // stable key, e.g. "stationx"; names settings and logs
        ShellScope Scope { get; }
        IShellContent Create(IShellContext context);  // UI thread, inside the window's DPI context
    }

    public enum ShellScope { Workbook, Application }

    /// Built by the host's anchor source from a WorkbookRef (at the click, ActiveWindow) (3.1, 3.2).
    public sealed class HostAnchor
    {
        public HostAnchor(IntPtr ownerWindow, IWorkbookSession session, string displayName) { /* ... */ }
        public IntPtr OwnerWindow { get; }            // the workbook window that owns the shell
        public IWorkbookSession Session { get; }      // null for ShellScope.Application
        public string DisplayName { get; }            // workbook name for the title and status bar
    }

    /// Everything the shell needs from the host, given once when the shell host is created.
    public interface IHostServices
    {
        IShellLog CreateLog(string sourceName);       // the host logger; one source name per module (Log guide rule E3)
        IContentHasher Hasher { get; }                // SHA-256 through the host's HashUtility (Conventions Rule 2)
        IAnchorSource Anchors { get; }                // WorkbookRef to HostAnchor; refuses Protected View and shared workbooks (3.2)
        IShellSettingsStore Settings { get; }         // per-user local settings (section 11)
        ITokenProvider Tokens { get; }                // section 9.1
        IThemeSignalSource ThemeSignals { get; }      // Office theme and Windows signals (section 9.2)
        IShellDialogs Dialogs { get; }                // confirmations in the host's dialog family (5.7)
    }
}
```

### 6.2 What the shell gives a module

```csharp
namespace mbi.platform.shell
{
    public interface IShellContext
    {
        IWorkbookSession Workbook { get; }      // null for Application scope; never exposes a COM object (7.1)
        IEditService Edits { get; }             // write-through edits, undo and redo (7.2, 7.4)
        IFindingsView Findings { get; }         // the current FindingSet and its change event (7.6)
        IThemeService Theme { get; }            // current tokens and ThemeChanged (9.1)
        IShellDispatcher Dispatcher { get; }    // post onto the window's own message handling (4.3 rule 2)
        IBackgroundRunner Background { get; }   // pure work off the UI thread (section 12)
        IShellNavigation Navigation { get; }    // go to a section, an entity, a pane tab
        IShellDialogs Dialogs { get; }
        IShellLog Log { get; }
        void Refresh(ShellParts parts);         // re-query title, subtitles, action states, status items, counts
    }

    [Flags]
    public enum ShellParts { None = 0, Title = 1, Subtitle = 2, Actions = 4, StatusItems = 8, Sections = 16, All = 31 }

    public interface IShellDispatcher
    {
        void Post(Action action);               // always asynchronous, runs guarded (section 13)
        bool IsOnWindowThread { get; }
    }

    public interface IShellNavigation
    {
        void ShowSection(string sectionId, EntityRef target = default(EntityRef));
        void ShowPaneTab(string paneTabId);
        void SetPaneOpen(bool open);
        void Select(EntityRef entity);          // keeps centre, pane and findings in step
    }
}
```

### 6.3 What a module supplies

```csharp
namespace mbi.platform.shell
{
    public interface IShellContent : IDisposable
    {
        ShellContentInfo Info { get; }
        IReadOnlyList<SectionGroup> Groups { get; }            // in order, e.g. Inputs, Review
        IReadOnlyList<SectionDescriptor> Sections { get; }     // in order within groups
        IReadOnlyList<PaneTabDescriptor> PaneTabs { get; }     // may be empty: no side pane
        IReadOnlyList<StatusItemDescriptor> StatusItems { get; }
        IReadOnlyList<TableSchema> Tables { get; }             // the workbook tables it edits (7.1)
        ProjectTitle GetProjectTitle();                        // re-queried on Refresh(ShellParts.Title)
        Task<FindingSet> ValidateAsync(WorkbookSnapshot snapshot, CancellationToken cancellation); // pure: no COM, no UI
        void OnModelChanged(ModelChange change);               // after a window edit or a detected manual edit
    }

    public sealed class ShellContentInfo
    {
        public ShellContentInfo(string name, string iconKey) { /* ... */ }
        public string Name { get; }                            // "StationX"
        public string IconKey { get; }
    }

    public sealed class ProjectTitle
    {
        public ProjectTitle(string title, string subtitle) { /* ... */ }
        public string Title { get; }                           // e.g. the bridge's name
        public string Subtitle { get; }                        // e.g. the station range
    }

    public sealed class SectionGroup
    {
        public SectionGroup(string id, string label) { /* ... */ }
        public string Id { get; }
        public string Label { get; }
    }

    public sealed class SectionDescriptor
    {
        public SectionDescriptor(string id, string groupId, string label, string term, string iconKey,
                                 Func<ISectionView> createView, string paneTabId) { /* ... */ }
        public string Id { get; }
        public string GroupId { get; }
        public string Label { get; }          // "Axis"
        public string Term { get; }           // the generic term under it, "Horizontal Alignment"
        public string IconKey { get; }
        public Func<ISectionView> CreateView { get; }   // called on first navigation, inside the window's context
        public string PaneTabId { get; }      // the pane tab shown with this section; null closes the pane
    }

    public interface ISectionView : IDisposable
    {
        Control Content { get; }                         // built from the shell's blocks (5.4)
        string Subtitle { get; }                         // null shows the descriptor's Term
        IReadOnlyList<ActionDescriptor> Actions { get; }
        void OnShown(EntityRef focusTarget);             // default(EntityRef) = no target
        void OnHidden();
    }

    public enum ActionEmphasis { Primary, Secondary, Destructive }

    public sealed class ActionDescriptor
    {
        public ActionDescriptor(string id, string label, ActionEmphasis emphasis,
                                Func<ActionContext, Task> run, Func<ActionState> getState = null,
                                Keys shortcut = Keys.None, ConfirmRequest confirm = null,
                                string capabilityId = null) { /* ... */ }
        public string Id { get; }
        public string Label { get; }
        public ActionEmphasis Emphasis { get; }
        public Func<ActionContext, Task> Run { get; }    // runs on the UI thread, guarded; long work goes to Background
        public Func<ActionState> GetState { get; }       // null: always visible and enabled
        public Keys Shortcut { get; }                    // registered in the shortcut map (10.1)
        public ConfirmRequest Confirm { get; }           // Title, message, label: asked on the window's confirm card (#887, #994)
        public string CapabilityId { get; }              // null: always available; else gated through IModuleAccess
    }

    public struct ActionState
    {
        public ActionState(bool visible, bool enabled, string disabledReason) { /* ... */ }
        public bool Visible { get; }
        public bool Enabled { get; }
        public string DisabledReason { get; }            // shown as tooltip and accessible description
    }

    public sealed class ActionContext
    {
        public CancellationToken Cancellation { get; }
        public IProgress<ProgressInfo> Progress { get; } // drives the status bar progress item
        public EntityRef Selection { get; }              // what was selected when the action started
    }

    public sealed class PaneTabDescriptor
    {
        public PaneTabDescriptor(string id, string label, string term, Func<IPaneTabView> createView,
                                 string capabilityId = null) { /* ... */ }
        public string Id { get; }
        public string Label { get; }                     // "Plan"
        public string Term { get; }                      // "Plan View"
        public Func<IPaneTabView> CreateView { get; }
        public string CapabilityId { get; }              // as on ActionDescriptor
    }

    public interface IPaneTabView : IDisposable
    {
        Control Content { get; }                         // usually a DrawingCanvas (section 8)
        string Caption { get; }                          // the caption line under the tabs
        void OnSelectionChanged(EntityRef selected);
    }

    public enum StatusTone { Neutral, Info, Warning, Error, Success }

    public sealed class StatusItemDescriptor
    {
        public StatusItemDescriptor(string id, Func<StatusItemState> getState, string actionId = null) { /* ... */ }
        public string Id { get; }
        public Func<StatusItemState> GetState { get; }
        public string ActionId { get; }                  // optional: clicking the item runs this action
    }

    public struct StatusItemState
    {
        public StatusItemState(string text, StatusTone tone, string tooltip, bool announce) { /* ... */ }
        public string Text { get; }
        public StatusTone Tone { get; }
        public string Tooltip { get; }
        public bool Announce { get; }                    // a live-region announcement when the text changes (10.2)
    }
}
```

### 6.4 Lifecycle, in order

1. `IShellHost.OpenOrActivate` creates the window and calls `factory.Create(context)` inside the DPI block.
2. The shell reads `Info`, `Groups`, `Sections`, `PaneTabs`, `StatusItems` and `Tables`; locates and reads the tables
   (7.1); calls `ValidateAsync` with the first snapshot (7.5); shows the first section, creating only its view.
3. Navigation creates other section views on first use; `OnShown` and `OnHidden` bracket visibility.
4. Every model change, from either origin, reaches `OnModelChanged` and schedules `ValidateAsync`; the shell redraws
   counts, badges and highlights from the new `FindingSet`; the module calls `Refresh` for anything else it derives.
5. Closing disposes views, then the content, inside the cleanup of 3.4.

All module callbacks run on the UI thread, inside the window's context, wrapped by the shell's guard (section 13),
except `ValidateAsync`, which the shell runs off the UI thread with a snapshot that holds no COM object.

### 6.5 StationX through this API (illustration, from the concept page)

| Slot | StationX supplies |
|---|---|
| Groups | Inputs; Review (template.html:596-601) |
| Sections | Axis (Horizontal Alignment), Profile (Vertical Alignment), Supports (Placements), Sections (Variables); Checks, Results |
| Pane tabs | Plan; Longitudinal section; Cross-section. Axis and Supports open Plan, Profile opens the longitudinal section, Sections opens the cross-section, Checks and Results close the pane (template.html:595-602) |
| Actions | Calculate (primary); Write result sheets (confirms when it replaces sheets); Import LandXML; Export to AutoCAD shown disabled with its reason until phase 3 (template.html:313) |
| Status items | "Calculated just now" style; the shell adds the workbook, counts and theme note |
| Tables | one schema per input table (axis segments, secondary axes, profile segments, supports, sections, point loops, crossfall rows) |
| Checks | the core's rules, mapped to findings: S-01 side against signed offset, an Error that blocks the points of the sections it names (ruling 13); L-01 level differences, Info (ruling 14) |

## 7. The editing infrastructure

Ruling 2 in one sentence: the workbook tables are the only copy of the inputs; the window shows them, writes each
edit into them at once, notices when anyone else changes them, and checks every change the same way. The shell
provides that once for every module. Its view of the tables is a cache refreshed from them, never a second truth.

### 7.1 The table adapter

**Schemas.** A module declares each table it edits; the shell finds, reads and writes it by header names.

```csharp
namespace mbi.platform.editing
{
    public enum ColumnType { Text, Number, Integer, Boolean, Choice }

    public sealed class ColumnSpec
    {
        public ColumnSpec(string header, ColumnType type, bool required, string unit = null,
                          IReadOnlyList<string> choices = null, Func<CellValue, string> check = null) { /* ... */ }
        public string Header { get; }                  // matched trimmed and case-insensitively
        public ColumnType Type { get; }
        public bool Required { get; }
        public string Unit { get; }                    // shown in the window's column header, never stored in the table
        public IReadOnlyList<string> Choices { get; }  // for Choice columns
        public Func<CellValue, string> Check { get; }  // value rule: a message, or null when the value is fine (7.5)
    }

    public sealed class TableSchema
    {
        public TableSchema(string tableId, string defaultName, string keyHeader, int version,
                           IReadOnlyList<ColumnSpec> columns) { /* ... */ }
        public string TableId { get; }                 // stable id inside the module, e.g. "supports"
        public string DefaultName { get; }             // the Excel table name it is created with
        public string KeyHeader { get; }               // identifies a row; rows move on sort and insert
        public int Version { get; }
        public IReadOnlyList<ColumnSpec> Columns { get; }
    }

    public enum CellKind { Empty, Number, Text, Boolean, Error }

    public struct CellValue                            // one cell as Value2 delivered it; never parsed with a culture
    {
        public CellKind Kind { get; }
        public double Number { get; }
        public string Text { get; }
        public bool Boolean { get; }
        public int ErrorCode { get; }                  // Excel's cell error number when Kind == Error
    }

    public sealed class RowSnapshot
    {
        public string Key { get; }
        public int SheetRow { get; }                   // position at read time: for writes and "Show in sheet"
        public CellValue this[string header] { get { /* ... */ return default(CellValue); } }
    }

    public sealed class TableSnapshot
    {
        public string TableId { get; }
        public string ExcelName { get; }               // the name it was found under
        public IReadOnlyList<string> Headers { get; }  // sheet order, extra user columns included
        public IReadOnlyList<RowSnapshot> Rows { get; }
        public IReadOnlyList<TableProblem> Problems { get; }  // missing header, duplicate key, text in a number column ...
        public string Fingerprint { get; }             // 7.3
    }

    public sealed class WorkbookSnapshot
    {
        public IReadOnlyDictionary<string, TableSnapshot> Tables { get; }
        public string Fingerprint { get; }             // over all tables in table id order
        public long Version { get; }                   // grows with every accepted change, from either origin
    }

    /// The workbook as the shell sees it. Implemented by the host's Excel layer; every member asserts Excel's thread.
    public interface IWorkbookSession
    {
        string DisplayName { get; }
        WorkbookState State { get; }                   // flags: ReadOnly, AutoSave (Protected View and shared never get a session, 3.2)
        ITableStore Tables { get; }
        event EventHandler<ChangeSignal> Changed;      // a change signal, never its details (7.3)
    }

    public interface ITableStore
    {
        TableLocation Locate(TableSchema schema);                          // by name, then by marker
        TableSnapshot Read(TableSchema schema);                            // one header read, one body read
        WriteResult Write(TableSchema schema, IReadOnlyList<CellWrite> writes);
        WriteResult InsertRows(TableSchema schema, int position, IReadOnlyList<IReadOnlyDictionary<string, CellValue>> rows);
        WriteResult DeleteRows(TableSchema schema, IReadOnlyList<string> keys);
        CreateResult EnsureTables(IReadOnlyList<TableSchema> schemas, string sheetName);
    }

    public enum WriteOutcome { Written, Busy, Locked, Conflict, Missing, Failed }
}
```

**Locating a table.** By its name first. A user can rename a table and no event says so (`facts-excel.md` 2.3), and
Excel's automatic names are a known trap (`WorksheetRenderer.cs:372-376` keeps Excel's name silently when naming
fails), so each table also carries a short marker that survives a rename: `stationx:<tableId>;v=<version>` in
`ListObject.Comment`, which belongs to the table, travels with it, holds 255 characters, and is removed by the
Document Inspector (`facts-excel.md` 4.4, 4.5). Which store survives copies and Save As is spike work
(`facts-excel.md` 7.2 Q12, Q13); the locator is one interface, so the store can change without touching modules.
A table found by neither name nor marker becomes a finding with two fixes: create the table, or choose the table.

**Reading.** One `HeaderRowRange.Value2` and one `DataBodyRange.Value2` call per table (`facts-excel.md` 1.5), on
Excel's thread, into a `TableSnapshot` that holds no COM object. Then, in pure code:

- Headers are matched by text, trimmed, case-insensitive. A required header that is missing is a finding, never a
  guess (`facts-excel.md` 2.3: a renamed header must be reported). Extra columns are kept and never touched.
- Values: `Value2` gives numbers and dates as `double` (Value2 page, Remarks; `facts-excel.md` 1.5). Text in a number
  column is a finding ("a number stored as text") and is never parsed with the thread's culture (`facts-excel.md`
  3.8). An error cell is a finding naming the error. The shapes `Value2` returns (a scalar for one cell, a 1-based
  array for several, `null` for empty) are normalised in one place; they are unverified until spike work
  (`facts-excel.md` 7.2 Q8).
- Rows are identified by the key column, never by position, because sorting and inserting move them
  (`facts-excel.md` 2.3). A missing or duplicate key is a finding.

**Writing.** Each write names the row by key and carries the sheet row the snapshot last saw it at. Before writing,
the store checks that the key is still at that row; if not (a sort since the last read), it re-reads once and
retries, and otherwise reports a conflict. Values are written as `double`, text or empty, one `Value2` assignment per
contiguous block, never as formatted strings. Number formats are set once when a table is created: in the one
timing sample on this machine, writing 636 values took 2 ms and formats 118 ms (`facts-excel.md` 1.5).

**Creating tables.** `EnsureTables` creates missing tables on the module's sheet. Names are checked against Excel's
naming rules (`facts-excel.md` 4.1), which `ExportNaming.SanitizeTableName` does not fully check
(`mbiXaddin/Core/Utils/ExportNaming.cs:36-50`); a name Excel refuses is an error shown to the user, never a silent
`Table3`. A structure-protected workbook is refused up front with the existing message pattern
(`WorksheetRenderer.cs:44-52`).

**Split.** Snapshots, header mapping, coercion, row identity, problems and fingerprint text are pure code in
mbi.platform and unit-tested. Only `Locate`, `Read`, `Write`, `InsertRows`, `DeleteRows` and `EnsureTables` touch
COM, in the host, following Rule 5 (release in `finally`, one release per get; `facts-excel.md` 5.1) through
`ComInterop.Release` (`mbiXaddin/Infrastructure/Interop/ComInterop.cs:18-47`).

### 7.2 Write-through on every edit

```csharp
namespace mbi.platform.editing
{
    public interface IEditService
    {
        WorkbookSnapshot Current { get; }
        EditTicket Submit(EditBatch batch);            // returns at once: Written, Pending or Refused, with the reason
        bool CanUndo { get; }
        bool CanRedo { get; }
        EditTicket Undo();
        EditTicket Redo();
        IReadOnlyList<PendingEdit> Pending { get; }    // edits Excel has not accepted yet
        void RetryPending();
        void DiscardPending();
        event EventHandler<ModelChange> ModelChanged;  // Origin: Window, Manual, Remote, Reload
    }

    public sealed class EditBatch                      // one user gesture: one undo step
    {
        public EditBatch(string description) { /* ... */ }
        public EditBatch Set(string tableId, string rowKey, string header, CellValue value) { /* ... */ return this; }
        public EditBatch InsertRow(string tableId, int position, IReadOnlyDictionary<string, CellValue> values) { /* ... */ return this; }
        public EditBatch DeleteRow(string tableId, string rowKey) { /* ... */ return this; }
    }
}
```

One committed edit (a cell or field editor, a paste into the grid, a fix, an undo or redo) goes through these steps:

1. **Value rules first** (7.5 stage 1), with the same function the read path uses. A value that fails keeps the editor
   open with its message, and nothing is written.
2. **Expect the write** (7.3, own-write guard).
3. **Write** through `ITableStore` on Excel's thread.
4. **Written:** update the snapshot, push the undo step, recompute the fingerprint, raise `ModelChanged` (origin
   Window), schedule validation (7.5).
5. **Not written:**
   - *Busy.* Excel refuses object-model calls while it is busy, for example while a cell is being edited, with the
     HRESULTs Xadd-in already recognises (`mbiXaddin/Infrastructure/Interop/InteropConstants.cs:30-58`). No call site
     retries today (`facts-excel.md` 5.3). The shell keeps the edit as pending, marks the cell and shows "waiting for
     Excel" in the status bar, and retries on a UI timer with growing intervals (for example 0.25, 0.5, 1 and 2 s,
     then every 2 s while the window is open; to be tuned by `facts-excel.md` 7.2 Q7) and at once when the shell is
     activated. It never sleeps on the UI thread, as the message filter's in-call retry does for up to 3 s
     (`IOleMessageFilter.cs:111-132`). Whether to keep or revert is decision D-S3.
   - *Locked.* A locked cell on a protected sheet fails (the HRESULT is unverified, probably `0x800A03EC`,
     `facts-excel.md` 3.6): a finding that says so; the edit stays pending until the user unprotects or discards.
   - *Conflict or missing.* The row or table moved or vanished since the read: re-read, then a conflict finding.
   - *Read-only file.* The write succeeds in memory and is lost on close unless saved as a copy (`facts-excel.md` 3.4,
     inference): the session's state carries the flag and the window shows its banner (decision D-S4).
6. **Order.** Writes apply in commit order. A newer edit to a cell with a pending write replaces it in the queue.

The shell never turns `EnableEvents` off for its writes: that switch belongs to the whole application and silences
every other add-in and macro too (`facts-excel.md` 2.5, risk R3).

### 7.3 Change detection for manual edits

An event is only a trigger; a re-read compared with the snapshot is the guarantee (`facts-excel.md` risk R2).

| Trigger | Why |
|---|---|
| `Workbook.SheetChange` of the session's workbook | the main signal for a manual edit (`facts-excel.md` 2.2); subscribed per workbook, not on `Application`, so a workbook without StationX costs nothing (`facts-excel.md` 7.2 Q11) |
| `Workbook.AfterRemoteChange` | the only signal for a co-author's edit; it carries no range (`facts-excel.md` 2.2, 2.3) |
| `SheetBeforeDelete` and `NewSheet` (the workbook's events; `WorkbookNewSheet` is the application's) | a table's sheet deleted or a copy made: locate again |
| Shell activation | a fingerprint check catches what raised nothing: sort and filter (unverified), the resize handle, table and sheet renames, writes made with events off (`facts-excel.md` 2.3) |
| Window open | the full read; changes made while the window was closed or on another machine show here (`facts-excel.md` 2.4) |

Pipeline:

1. **Handler, minimal.** On Excel's thread: if the change matches expected own writes, consume it and stop; else mark
   the tables on that sheet dirty (a sheet comparison first; one `Intersect` per table only when needed) and arm a
   debounce timer. Nothing else runs inside Excel's event.
2. **Tick** (about 150 ms later, an estimate to measure): re-read the dirty tables, diff by row key and header. No
   difference (a formatting-only change) ends there. Otherwise apply the change with origin Manual, raise
   `ModelChanged`, schedule validation, refresh the views while keeping the user's selection and focus.
3. **Undo barrier.** A manual change to a cell an undo step would restore is noted, so that undo refuses rather than
   overwrites it (7.4).

**Own-write guard.** Each write first records its expected effect (table, key, header, value). The handler compares
the changed cells and their current values with the expected ones and consumes matches. This works whether Excel
raises `SheetChange` inside the `Value2` assignment or afterwards (unverified, `facts-excel.md` 7.2 Q4), and leaves
`EnableEvents` alone. Expected writes expire after a few seconds.

**Fingerprint.** Per table: the table id and schema version, the headers the schema knows in schema order, the rows
sorted by key, each value as a type tag and invariant text, numbers as `G17` with `CultureInfo.InvariantCulture`,
because the .NET Framework default is G15 and "R" can fail to round-trip, notably in 64-bit processes
(`facts-excel.md` 2.4). Then SHA-256 through the host's `HashUtility.Sha256Hex` (`mbiXaddin/Core/HashUtility.cs:24-33`)
behind `IContentHasher`, which keeps Conventions Rule 2. The workbook fingerprint hashes the table fingerprints in
table id order. The module stamps this same fingerprint on its result sheets (ruling 3), so "results older than the
inputs" is a comparison of two strings.

**Held references.** The session holds one `Workbook` reference for its events, released once when the window's
handle is destroyed (3.4). If the RCW were collected or released twice the events would stop silently
(`facts-excel.md` 2.5, risk R10), so the reference lives in the session object for the window's whole life.

### 7.4 Undo and redo for the window's own edits

- **Steps.** One `EditBatch` is one step: a cell, a paste, a fix, an inserted or deleted row. Each step keeps the
  before and after value of every cell it touched (and the whole row for a delete).
- **Undo writes.** Undo writes the before values through the same path as any edit: at once, guarded, retried when
  Excel is busy. Redo writes the after values.
- **No silent overwrite.** Before undoing, the shell checks that the cells still hold the step's after values in the
  latest snapshot. If a manual edit changed any of them, undo is refused with a notice. This is ruling 2's split:
  the window undoes its own edits, Excel undoes manual ones.
- **Depth 100,** Excel's own default undo depth (`facts-excel.md` 3.1). The stack lives with the window and is not
  persisted: no private copy.
- **Keys.** Ctrl+Z, Ctrl+Y and Ctrl+Shift+Z act on the window's stack when focus is not inside an open text editor;
  inside one, the editor's own undo applies.
- **The known cost.** Every write through the object model clears Excel's own undo stack: Microsoft documents it for
  VBA and developers report it for interop (`facts-excel.md` 3.1, risk R1). After a window edit, Ctrl+Z in the sheet
  has nothing to undo until the next manual edit. Whether a plain read clears it too is the first spike question
  (`facts-excel.md` 7.2 Q2); if it did, the re-read of 7.3 would need rethinking. Giving window edits an entry in
  Excel's own Undo through `Application.OnUndo` is unverified for VSTO (`facts-excel.md` 7.2 Q3). How to handle this
  with users is decision D-S5.

### 7.5 One validation pipeline

The same rules run on window edits and on manual edits (ruling 2), in two stages:

| Stage | Where it runs | On a window edit | On a manual edit |
|---|---|---|---|
| 1. Value rules: type, required, choice, `ColumnSpec.Check` | pure, on the UI thread, microseconds per cell | blocks the write; the editor shows the message | becomes a finding on that cell (it is already in the table and cannot be refused) |
| 2. Model rules: the module's checks over the whole snapshot | `IShellContent.ValidateAsync`, off the UI thread, on a snapshot with no COM object | runs after the write is accepted | runs after the re-read |

- **Scheduling.** Any accepted change, from either origin, schedules stage 2 after a short debounce; a newer change
  cancels the run in progress. Each run carries the snapshot's fingerprint, and a result whose fingerprint is no
  longer current is dropped.
- **Ruling 4 in stage 2.** The checks report what they can; an Error names the results it blocks (`Blocks`), and the
  calculator skips exactly those.
- **Output.** An immutable `FindingSet`, compared with the previous one by each finding's key, so the views update
  without losing what the user selected, typed or focused (the "live tick" state of design-the-experience).
- **Cost.** Checks are pure and are expected to run in milliseconds for phase-1 projects (an estimate, measured on
  the two sample bridges, ruling 7).

### 7.6 The findings model

```csharp
namespace mbi.platform
{
    public struct EntityRef                            // what a finding, a row or a drawn shape is about
    {
        public EntityRef(string kind, string key) { /* ... */ }
        public string Kind { get; }                    // e.g. "row", "point", "support"
        public string Key { get; }                     // e.g. "supports/A1", "SEC06/38"
        public bool IsEmpty { get; }
    }
}

namespace mbi.platform.validation
{
    public enum Severity { Error, Warning, Info }      // Info: a difference to act on, never a failure (ruling 14)

    public sealed class FixCommand
    {
        public FixCommand(string label, bool isPrimary, Func<WorkbookSnapshot, EditBatch> build) { /* ... */ }
        public string Label { get; }                   // "Set side to Left"
        public bool IsPrimary { get; }
        public Func<WorkbookSnapshot, EditBatch> Build { get; }   // pure; the shell submits it: written at once, one undo step
    }

    public sealed class Finding
    {
        public Finding(string ruleId, Severity severity, string title, string detail, string sectionId,
                       IReadOnlyList<EntityRef> subjects, IReadOnlyList<FixCommand> fixes,
                       IReadOnlyList<string> blocks) { /* ... */ }
        public string RuleId { get; }                  // shown, e.g. "S-01"
        public Severity Severity { get; }
        public string Title { get; }
        public string Detail { get; }
        public string SectionId { get; }               // where its count shows in the sidebar
        public IReadOnlyList<EntityRef> Subjects { get; }
        public IReadOnlyList<FixCommand> Fixes { get; }    // ruling 4: the control that fixes it
        public IReadOnlyList<string> Blocks { get; }   // result ids it blocks, e.g. "points/SEC01"
        public string Key { get; }                     // rule id and subjects: stable across runs
    }

    public sealed class FindingSet
    {
        public FindingSet(IReadOnlyList<Finding> findings, int passedCount, string inputFingerprint) { /* ... */ }
        public IReadOnlyList<Finding> Findings { get; }
        public int PassedCount { get; }                // "9 checks passed"
        public string InputFingerprint { get; }
        public int Count(Severity severity) { /* ... */ return 0; }
        public IEnumerable<Finding> ForSection(string sectionId) { /* ... */ return null; }
        public IEnumerable<Finding> About(EntityRef subject) { /* ... */ return null; }
        public bool IsBlocked(string resultId) { /* ... */ return false; }
    }

    public interface IFindingsView
    {
        FindingSet Current { get; }
        event EventHandler<FindingsChanged> Changed;   // raised on the UI thread
    }
}
```

One model, shown in several places, never copied:

| Where | What it shows |
|---|---|
| Sidebar | the Error count per section (5.3) |
| A review section (StationX's Checks) | one `FindingCard` per finding, then the passed count (template.html:562-574) |
| Tables | row tints and badges on the subjects; a pending-write marker is separate (7.2) |
| Drawings | the subjects drawn as highlighted or conflicting shapes (8.1) |
| Status bar | the counts, announced politely when they change (10.2) |

Activating a finding goes to its section, focuses its first subject and selects it in the drawing. A fix runs its
`Build` on the current snapshot and submits the batch; if Excel is busy the fix waits like any edit.

### 7.7 Result sheets

Ruling 3's Report and Points sheets are written by the module's writer through host helpers, not by the shell:
`WorksheetRenderer` already has the bulk writes, tables and the fast-write scope (`facts-excel.md` 6.1). Facts that
writer must respect, listed here because the shell's action plumbing carries them: rewrite in place, because deleting
and re-adding a sheet breaks every formula that pointed into it, while clearing in place deletes every table on the
sheet (`facts-excel.md` 6.3); no `Activate` or `Select` of the result sheet, so the user is not pulled away
(`WorksheetRenderer.cs:459-509` does both today); the stamp as literal text, because the footer codes &D and &T print
the print time (`facts-excel.md` 6.4). The shell's part is the action (with its confirmation and progress), the
busy policy of 7.2, and the status item that says when results are older than the inputs (fingerprint comparison,
7.3).

## 8. The drawing host

The owner's decision: built-in GDI+ over one renderer-neutral scene for screen, print and later DXF, with coordinates
taken relative to a local origin in double precision before drawing. Xadd-in has no drawing canvas today
(`facts-ui-build.md` 4.1); GDI+ painting is a house skill (`LogViewerPanel.cs:122-175`, `FluentButton.cs:79-121`).

### 8.1 The scene

```csharp
namespace mbi.platform.drawing
{
    public struct Point2 { public Point2(double x, double y) { /* ... */ } public double X { get; } public double Y { get; } }

    public enum SizeUnit { Device, Paper, World }      // DIPs on screen; millimetres on paper; metres in the world

    public struct StrokeStyle
    {
        public StrokeStyle(string role, LineKind kind, double width, SizeUnit unit) { /* ... */ }
        public string Role { get; }                    // "drawing.alignment", "drawing.structure", "drawing.conflict" ...
        public LineKind Kind { get; }                  // Solid, Dashed, DashDot
        public double Width { get; }
        public SizeUnit Unit { get; }
    }

    public abstract class Primitive
    {
        public EntityRef Entity { get; }               // what this shape is: links rows, findings and selection
        public Bounds Bounds { get; }                  // world bounds, computed once
    }
    public sealed class Polyline : Primitive { /* IReadOnlyList<Point2> Points; bool Closed; StrokeStyle Stroke */ }
    public sealed class Polygon : Primitive { /* outer loop, holes (voids, ruling 11); fill role; stroke; pattern (Solid, Hatch45) */ }
    public sealed class Arc : Primitive { /* centre, radius, start and sweep in radians; stroke */ }
    public sealed class Marker : Primitive { /* point, kind (dot, cross, ring), size and unit, role */ }
    public sealed class Label : Primitive { /* anchor, text, size and unit, alignment, angle, role; halo */ }
    public sealed class Symbol : Primitive { /* NorthArrow or ScaleBar, anchor, size in DIPs */ }
    public sealed class Dimension : Primitive { /* from, to, signed offset in metres, text, size and unit, textAt, role; Parts(view) */ }

    public sealed class Layer
    {
        public Layer(string id, string role, IReadOnlyList<Primitive> primitives, int hitPriority) { /* ... */ }
    }

    public sealed class Scene
    {
        public Scene(Point2 localOrigin, IReadOnlyList<Layer> layers, double verticalExaggeration, string version) { /* ... */ }
        public Point2 LocalOrigin { get; }             // world coordinates of (0, 0); every primitive is relative to it
        public IReadOnlyList<Layer> Layers { get; }
        public double VerticalExaggeration { get; }    // 2 for the concept's longitudinal section (template.html:326, :694)
        public string Version { get; }                 // the input fingerprint it was built from
        public Bounds Extents { get; }
    }
}
```

- **Local origin.** A project's grid coordinates reach about 2.7 million metres; as 32-bit floats they lose up to
  0.125 m (`facts-ui-build.md` 7, checked by arithmetic). The module subtracts the scene's local origin (for example
  the first axis point, rounded) in double when it builds the scene, as the concept page does in its own drawing
  code (template.html:646-647). Primitives hold small double values; floats appear only as final device coordinates.
- **Colours by role, not value.** Primitives name roles; the renderer resolves them through the theme on screen,
  through a print palette on paper, and through an export map for DXF later. The roles the concept uses (alignment,
  structure, pier, footing, grid minor and major, muted annotation, conflict, differs: template.html:33-40) are not
  among Oxygen v0.1's 47 colour roles (`OXYGEN-BLUEPRINT.md` 3.2). By Oxygen's rule a role enters only when a product
  consumes it, so StationX's drawing design raises them as an Oxygen need then; the shell never types a colour.
- **Built off the UI thread** from results, as pure data, cached by the input fingerprint.
- **Phase 2's additions (#141, owner «أضف الثلاث», 2026-12-20).** Sizes are in DIPs, from the additions page
  (`docs/platform/pages/2026-12-10-drawing-additions/build.py`). A label's halo is a band of the background colour,
  2 DIP each side, under the text (#1121). `Hatch45` draws lines rising at 45° on the device, 6 DIP apart and 1 DIP
  wide, in the fill role's colour, in phase with the scene's origin (#1152). A dimension is drawn, picked and
  pictured through its parts, which `DimensionLayout.Parts` lays out for each view: extension lines, the line, 45°
  ticks, and the module's text over a halo, on the line or over a leader at `textAt` (#1150, #1208). A highlight
  draws neither halo nor hatch.

### 8.2 The view transform

```csharp
namespace mbi.platform.drawing
{
    public sealed class ViewTransform                  // immutable; double throughout
    {
        public ViewTransform(double scale, double verticalExaggeration, Point2 worldCentre, Size device, double dpi) { /* ... */ }
        public double Scale { get; }                   // device pixels per world metre (horizontal)
        public PointF ToDevice(Point2 world) { /* ... */ return PointF.Empty; }   // the only place a float appears
        public Point2 ToWorld(PointF device) { /* ... */ return default(Point2); }
        public double DeviceToWorldLength(double devicePixels) { /* ... */ return 0; }
        public ViewTransform ZoomAt(PointF device, double factor) { /* ... */ return this; }
        public ViewTransform PanBy(SizeF deviceDelta) { /* ... */ return this; }
        public static ViewTransform Fit(Bounds extents, Size device, double dpi, double marginDip, double verticalExaggeration) { /* ... */ return null; }
    }
}
```

- The world-to-device transform is computed in double and applied to each point; GDI+'s `Graphics.Transform` never
  carries grid coordinates, because its `Matrix` elements are single precision (Matrix.Elements, "Gets an array of
  floating-point values"; `facts-ui-build.md` 7).
- Culling and clipping in world space before conversion: primitives whose bounds miss the view (plus a margin) are
  skipped, and lines are clipped to it, so device coordinates stay small at any zoom. GDI+ draws nothing of a line with
  a point more than about 2^23 device pixels right of or below the device's origin, and throws past about 2^30 either
  way (measured, #357). Clipping to the view grown by at most 2^22 pixels keeps lines and areas inside that, and the
  canvas's zoom limit keeps the unclipped anchors of labels, markers and symbols inside it.
- Sizes on screen: a width in DIPs becomes `dip x dpi / 96` device pixels, in millimetres `mm x dpi / 25.4`, at the
  window's DPI (4.3 rule 8). The longitudinal section uses a vertical exaggeration (scale y = factor x scale x).

### 8.3 Interaction: zoom, pan, hit-testing, selection

- **Zoom** about the cursor with the wheel, with keys when the canvas has focus, and "fit to extents"; limits keep
  the scale within sensible bounds for the scene's extents.
- **Pan** by dragging empty space or with the middle button, and with arrow keys when the canvas has focus.
- **Hit-testing** in world coordinates: the pick tolerance is a few device pixels turned into metres with
  `DeviceToWorldLength`; candidates by bounds, then exact distance; the higher layer priority wins. A linear scan is
  enough for phase-1 scenes of a few thousand primitives (estimate); a grid index is added only if measurement asks.
- **Selection** is one `EntityRef`, shared with the centre (the row) and the findings through
  `IShellNavigation.Select`, so picking a support in the plan selects its row, and activating a finding highlights its
  shape. Hover shows a native tooltip with the entity's label and key values.
- **Keyboard selection** (section 10): Tab into the canvas, then the arrow keys or Tab move through selectable
  entities in a defined order, Enter goes to the row.

### 8.4 Rendering on screen

- `DrawingCanvas : Control` with `OptimizedDoubleBuffer`, `AllPaintingInWmPaint`, `UserPaint`, `ResizeRedraw` and
  `Selectable`; one window-sized back buffer, reused; released while the window is hidden (3.5).
- Two levels: the static layers render into the buffer once per (scene version, view, theme, DPI); selection and
  hover draw on top at each paint.
- Geometry with anti-aliasing. Labels in drawings are geometry: they rotate with the alignment, which `TextRenderer`
  cannot do, so drawing labels use `Graphics.DrawString`. That is a recorded exception to decision D9's one
  `TextRenderer` path for interface text (`XADDIN-DESIGN-REFERENCE.md` D9, decided).
- A failure while drawing a frame draws a placeholder message instead, and is logged once per scene version
  (section 13).
- A theme change invalidates the buffer and re-resolves roles.
- Parts blocked by an Error (ruling 4) are left out or drawn as the module chooses (the concept draws point 38 dashed
  at both candidate positions, template.html:752-757); the scene simply contains what the module built.

### 8.5 Printing

- `PrintDocument` with the native page setup and print preview dialogs. The printer's `Graphics` measures in
  `GraphicsUnit.Display`, "1/100 inch for printers" (GraphicsUnit, Fields), and `MarginBounds` is "measured in
  hundredths of an inch" (PrintPageEventArgs.MarginBounds, Property Value).
- A paper transform maps world metres to paper millimetres at a chosen scale (for example 1:200, 1:500 or fit), in
  double, then to printer units; stroke widths are in millimetres.
- A print palette, light with strong strokes, whatever the screen theme: a dark theme never prints dark.
- The title block's stamp (project, calculation time, a short input fingerprint) is literal text from the module,
  for the same reason as the result sheets' stamp (7.7).
- One page per drawing in phase 1; tiling later.

### 8.6 DXF later

A DXF writer walks the same scene: layers become DXF layers, roles become colours and line types through an export
map, labels become text entities, polygons with holes become closed polylines or hatch boundaries, and the local
origin is added back in double. A library comes in only then (the owner's decision). Arabic text in drawings is
deferred to phase 3 (`STATIONX-DECISIONS.md`, "Deferred to their phase").

## 9. Theming

### 9.1 The token provider

```csharp
namespace mbi.platform.theme
{
    public enum ThemeAppearance { Light, Dark }

    /// One complete, immutable set of values: what Oxygen calls a pack (OXYGEN-BLUEPRINT.md 3.1).
    public sealed class ThemeTokens
    {
        public string PackId { get; }                  // e.g. "supabase.light"; "interim.dialogtheme" until Oxygen lands
        public ThemeAppearance Appearance { get; }
        public Color ColorOf(string role) { /* ... */ return Color.Empty; }    // "background", "muted-foreground" ...
        public float FontPoints(string typeRole) { /* ... */ return 0f; }   // "title", "body", "label" ...
        public bool FontSemibold(string typeRole) { /* ... */ return false; }
        public double Dip(string sizeRole) { /* ... */ return 0; }          // spacing, control heights, radii, in DIPs
    }

    public interface ITokenProvider                    // implemented by the host
    {
        ThemeTokens Get(ThemeAppearance appearance);   // a complete set or an exception: never a partial one
        IReadOnlyList<ThemeAppearance> Offered { get; }
    }

    public interface IThemeService                     // implemented by the shell
    {
        ThemeTokens Current { get; }
        event EventHandler ThemeChanged;               // UI thread; the new tokens are already Current
    }
}
```

- The shape is Oxygen's: one `ThemeService.Current` holding an immutable pack, a `ThemeChanged` event, and "build and
  validate the new pack, then swap, so a failure leaves the old one painting" (`OXYGEN-BLUEPRINT.md` 3.5,
  "The mechanism per platform").
- Role names are Oxygen's contract names, which are Supabase's semantic names (`OXYGEN-BLUEPRINT.md` 3.2). Components
  ask for roles only, never a value and never a pack id.
- **Interim provider, until Oxygen's generated C# lands.** The host implements `ITokenProvider` by reading
  `DialogTheme`'s own fields at run time, so no value is typed twice. Light only:

| Role | DialogTheme member today | Line |
|---|---|---|
| `background`, `card` | `Surface` (white) | `DialogTheme.cs:50` |
| `muted` | `FieldFill` (247, 247, 247; `FooterSurface` stays unmapped, a dialog-footer detail) | `:62` |
| `border` | `HairLine` | `:52` |
| `input` | `FieldBorder` | `:61` |
| `foreground` | `Body` | `:56` |
| `muted-foreground` | `Label` | `:57` |
| `tertiary-foreground` | `TextMuted` | `:58` |
| `primary` | `AccentPrimary` (#217346, the Excel host accent, "Not the confirmed global MbiX brand color", `facts-ui-build.md` 1.4) | `:117` |
| `warning`, `destructive`, `info` | `AccentWarn`, `AccentError`, `AccentQuestion` | `:118-120` |
| type roles title, body, body-strong, label, section | `FontTitle` 13.5 pt Semibold, `FontBody` 9.5, `FontBodyStrong` 9.5 Semibold, `FontLabel` 9, `FontSection` 8.25 Bold | `:89-101` |
| button height, width, spacing | 28, 84, 8 (as DIPs) | `:104-106` |

  The interim mapping is temporary scaffolding: it makes the shell paint consistently with today's dialogs and proves
  the provider seam. It is retired, not extended, when Oxygen arrives. One known tension: decision D6, decided on
  2026-11-30, puts Supabase's brand roles on every custom surface (`XADDIN-DESIGN-REFERENCE.md` D6), while the
  interim `primary` is today's Excel green. The interim follows today's dialogs, as this study was asked to; D6's brand
  arrives with Oxygen's packs, for the shell and the dialogs at once.
- **Oxygen provider.** Oxygen v0.1 emits `OxygenTokens.g.cs` (pure data, ARGB as `uint`, a `Pack` per offered pack) and
  a thin WinForms adapter to `System.Drawing.Color` (`OXYGEN-BLUEPRINT.md` 4.6); its illustrative Xadd-in declaration
  puts them in the host (`OXYGEN-BLUEPRINT.md` 5.1). The host's provider then reads those packs; the shell does not
  change. v0.1 carries 47 colour roles only (`OXYGEN-BLUEPRINT.md` 3.2): until type, size and radius roles exist, the
  provider takes those from the interim source, and each such gap is an Oxygen need.
- **No product values.** Products share every value and keep no variant, even a slight one (Oxygen ruling 4). So the
  shell never defines a colour or size literal, and in the interim it has no dark values: dark appears with Oxygen's
  packs.

### 9.2 Following the Office theme

- **The ruling.** Follow Office's theme: the light family to light, the dark family to dark, "use system setting" to
  Windows' app mode (`XADDIN-DESIGN-REFERENCE.md` D7, decided 2026-11-30; Oxygen Decision 7 A).
- **The signal.** No documented way exists for a VSTO add-in to read the Office theme (`facts-ui-build.md` 2.6). The
  documented `Office.OfficeTheme` belongs to the JavaScript API for web add-ins; it does confirm the families D7 maps,
  since its `isDarkTheme` "Returns `true` if the Office theme that's currently selected is **Black** (dark mode) or
  **Dark Gray**" (Office.OfficeTheme interface, Properties). The registry value `HKCU\Software\Microsoft\Office\16.0\Common\UI Theme`
  is undocumented; a Microsoft engineer's trace shows Office writing it and a `PendingUITheme` value beside it, and the
  setting roams with the Office account ("The Case of the Reverting Office Theme", archived Microsoft blog,
  2017-08-14). The values reported for each theme differ between sources (unverified; spike S4). "Use system setting"
  needs Windows' app mode, whose documented test reads the foreground colour through `UISettings` ("Support Dark and
  Light themes in Win32 apps", "Know when Dark mode is enabled"); calling that WinRT API from .NET Framework 4.8 has an
  unmeasured cost, and the registry value often used instead is undocumented.
- **One signal source.** `IThemeSignalSource` (host) returns Office's theme, Windows' app mode and the contrast flag,
  with one test per stored value. The resolver that turns signals into an appearance is pure and tested.
- **When it is read.** At open and at every activation of the shell window: the theme is changed in Excel's own
  options, which takes focus away from the shell, so the next activation sees it. Also on `WM_SETTINGCHANGE` and
  `WM_SYSCOLORCHANGE`, which the shell's top-level window receives in its own window procedure; no static
  `SystemEvents` subscription (3.6).
- **Interim behaviour.** The interim provider offers light only, so the resolver's answer has no visible effect until
  Oxygen's packs exist; the machinery ships first and is tested with fake packs.
- **Contrast themes.** What Xadd-in paints under a Windows contrast theme is decision D8, still open
  (`XADDIN-DESIGN-REFERENCE.md` D8); Oxygen's declaration for Xadd-in leaves `contrast` out until it is ruled, so the
  packs keep painting (`OXYGEN-BLUEPRINT.md` 5.1). Native controls follow Windows' colours either way. The shell
  reads `SystemInformation.HighContrast` and is ready for D8's option A, the design reference's recommendation.
- **Title bar:** dark when the appearance is dark (5.2).
- **Native controls** get `BackColor`, `ForeColor` and `Font` from tokens where they expose them; scroll bars,
  drop-down lists, the tab strip's chrome and the list's group headers stay Windows' (decision D16, decided;
  `OXYGEN-BLUEPRINT.md` 3.5, "What a switch may change"). A partly light window in a dark theme is the named cost of
  native-first.
- **Applying a change:** build the new tokens, swap, raise `ThemeChanged` on the UI thread; the shell re-applies
  colours and fonts to its regions, owner-drawn parts invalidate, the canvas re-resolves its roles.

## 10. Keyboard and UI Automation

Today no `AccessibleName`, `AccessibleRole`, `TabIndex` or key pre-processing override is set anywhere in the add-in
(`facts-ui-build.md` 4.2). The shell sets them from its first version; delivery of keys depends on 3.7.

### 10.1 Keyboard model

- **Tab order:** sidebar list, collapse button, centre header actions, centre body, pane tabs, pane close, pane
  content (the canvas). The status bar is not a tab stop; it announces instead (10.2).
- **F6 and Shift+F6** move between regions, the Windows convention ("F6: Cycle through screen elements in a window or
  on the desktop", Windows keyboard shortcuts, support.microsoft.com/help/12445).
- **One shortcut map.** Shell commands (collapse the sidebar, open and close the pane, next and previous pane tab,
  go to the findings, undo and redo) and module action shortcuts register in one `ShortcutMap`; a clash is refused
  when registered, not discovered by a user. The exact keys are stage 2's.
- **Escape** cancels an open editor or a drag; it never closes the window. This is an editor, not a dialog, unlike
  FluentDialog, where Escape closes (`FluentDialog.cs:55`).
- **Enter** commits a grid or field edit (the native behaviour); Alt and a letter reach an action through its
  mnemonic.
- **The grid:** the `DataGridView`'s own keys (arrows, F2, Enter, Escape, Ctrl+C and Ctrl+V); paste of a block goes
  through the edit service as one step (7.4).
- **The canvas:** 8.3.

### 10.2 UI Automation

- **Native first.** The window (named by its title), the list with its groups, buttons, text boxes, the grid with its
  cells, the tab control and the status strip expose themselves through their native accessibility. .NET Framework
  4.7.2 and 4.8 improved several of them (grid sorting and the current column, live regions, notifications;
  "What's new in accessibility in .NET Framework"). Those improvements are on by default only for applications that
  target 4.7.1 or later; which defaults apply inside `EXCEL.EXE` is unverified (`facts-ui-build.md` 9 Q11). If the
  spike finds the legacy behaviour, the switches `Switch.UseLegacyAccessibilityFeatures`, `.2` and `.3` set to
  `false` go into `<AppContextSwitchOverrides>` in the add-in's configuration file (same page, "Accessibility
  switches"), the file the build already ships (`facts-ui-build.md` 5.5).
- **Names.** Every region is a named pane ("Sections", the section's name, "Drawings", "Status"). Owner-drawn list
  items keep a full text for assistive technology (label, term and count, for example "Checks, 1 error") while the
  painting lays them out in two lines with a badge.
- **Live regions.** The counts, the write state and the calculation time are `ToolStripStatusLabel`s with
  `LiveSetting = Polite` (.NET Framework 4.8; ToolStripStatusLabel.LiveSetting); a banner's text is a `Label` with
  `LiveSetting` set (Label.LiveSetting, 4.8).
- **Notifications.** `AccessibleObject.RaiseAutomationNotification` (.NET Framework 4.8, for Windows 10 Fall Creators
  Update and later; same page, "UIA notification events") for events no visible control carries, such as "edit
  written" after a pending write finally lands; used sparingly.
- **Findings** are real `Label`s and `Button`s (5.4), so title, detail and fix are all reachable, which decision D25's
  option A asks of the dialogs too (`XADDIN-DESIGN-REFERENCE.md` D25).
- **The canvas** gets its own `AccessibleObject`: a diagram named by the pane tab's caption, described by a summary the
  module supplies (for example the axes and supports drawn), with one child per selectable entity (name, bounds,
  selected state, default action "go to row"). Keyboard selection (8.3) moves through the same children and
  announces the selected one.
- **Focus visibility** follows decision D13 (`XADDIN-DESIGN-REFERENCE.md` D13): owner-drawn parts draw focus only while
  `ShowFocusCues` is true; native controls draw their own.

## 11. Size and position memory

- **What is remembered:** the window's placement (`WINDOWPLACEMENT`: normal rectangle and show state), the DPI it was
  saved at, the sidebar's collapsed state, whether the pane is open, its width as a fraction, the selected pane tab and
  the last section; per content id, and per monitor layout (the monitors' count and work areas), so a laptop docked
  and undocked keeps a placement for each.
- **Where:** one small JSON file per content id under the local, not roaming, root, `Paths.LocalRoot`
  (`%LOCALAPPDATA%\MBI\mbiXaddin`, `mbiXaddin/Core/Paths.cs:31-32`), beside the module's own settings:
  `Modules\<id>\window.json` (`design-module-system.md` 1.5 puts `settings.json` there); local because positions
  depend on this machine's monitors. The updater's purge removes ClickOnce caches and registrations
  (`mbiXaddin/Infrastructure/Update/UpdateService.cs:303-312`), not this folder (`facts-host.md` 9.4 Q15). The shell
  reaches it through `IShellSettingsStore`, because mbi.platform cannot reference the host's `Paths`.
- **Never in the workbook.** Writing window state into the file would mark it changed and clear Excel's undo stack
  (`facts-excel.md` 3.1), and would mail one user's screen layout to the next.
- **Restore:** `SetWindowPlacement`, inside the DPI context block, before the window shows. Windows itself moves a
  window that "would result in a window that is completely off the screen" back into view, "taking into account
  changes in screen resolution and multiple monitor configuration" (SetWindowPlacement, Remarks). Placement
  coordinates are workspace coordinates and must never be passed to `SetWindowPos`, or the window "creeps" (WINDOWPLACEMENT,
  Remarks). After the restore the shell checks that the title bar is reachable and nudges it if not.
- **First open:** centred on the owner window's monitor, sized from a fraction of that monitor's work area, clamped to
  the minimum size.
- **Save:** after each move or resize ends (`WM_EXITSIZEMOVE`), and when the sidebar, pane or tab changes; written to
  a temporary file and swapped in; a damaged file is ignored and logged.
- **Not the shell's:** the Module tab toggle is never remembered across restarts (the owner's rule for the toggle).

## 12. Threading

- **One thread for the window and for Excel.** Modeless forms belong on Office's main thread ("they should not be used
  on a background thread", VSTO threading page; `facts-ui-build.md` 2.3), so the shell's UI thread is Excel's.
- **COM only there.** Every `IWorkbookSession` and `ITableStore` member checks the calling thread against the thread
  captured when the host started and throws `InvalidOperationException` otherwise, in every build. Modules never
  receive a COM object, only snapshots and the session's methods.
- **Long work off the thread.** `IBackgroundRunner` runs pure work with `Task.Run`, a cancellation token and progress;
  the work receives immutable inputs (snapshots, scene inputs), and its result returns through `IShellDispatcher.Post`
  (4.3 rule 2), not through a bare `await` continuation.
- **Stale results are dropped.** Each run carries its input fingerprint; a result for an older fingerprint is
  discarded and the run queued again after a short debounce.
- **Cancellation:** closing the window, a newer change, or the user's cancel on the progress item.
- **Exceptions in background work** are caught inside the runner and reported as in section 13. An exception that
  escapes on a background thread ends Excel whatever the global handler does (`facts-host.md` 6.1). No `async void`
  except UI event handlers, which the guard wraps.
- **GDI+ objects** (graphics, fonts, pens, bitmaps) stay on the UI thread; the background builds scenes as plain data.
- **Bounded work on Excel's thread.** Every COM call the shell makes is one read or one block write; no sleep and no
  synchronous wait on a task (`.Result`, `.Wait()`) on the UI thread. That matches the standing control Xadd-in has
  opened for its UI thread (issue #56: inventory every path that can block Excel's UI thread, and forbid new ones);
  the shell's calls are listed in that inventory.
- **Result sheets** are written on Excel's thread in blocks with progress (7.7); formatting, the costly part, is
  applied once.

## 13. Failure behaviour

Principles: no silent failure; the window stays usable when one part fails; a module's failure never takes Excel
down; every message says what to do (`facts-host.md` 8.4, rules E1, E2, E6).

- **Every entry point is guarded.** Event handlers, actions, timer ticks, dispatcher callbacks and paint run inside
  `ShellGuard.Run(area, action)`: the exception is logged at Error through the host logger with the module's source
  name, and the area shows an in-window error state ("this part failed; the rest works; details are in the log")
  with Retry where a retry makes sense. Every `LogError` leaves the machine as telemetry, scrubbed, so messages carry
  no personal data (`facts-host.md` 6.3; rule E4).
- **Repeated failures.** Three failures within a minute in one area disable that area for the session (the pane shows
  a placeholder with Retry, for example). Repeated failures across the content mark the module faulted for the
  session: the window offers Close, and the module host may disable it at the next start (its kill switch).
- **No process-wide handlers.** `Application.ThreadException` has one owner per domain and none today
  (`facts-host.md` 6.1); that is the host's decision, not the shell's.
- **Excel-side failures:** busy, locked, conflict, missing table and read-only file as in 7.2; Protected View and
  legacy shared workbooks are refused at open (3.2); a structure-protected workbook when tables must be created is
  refused with the existing message pattern (`WorksheetRenderer.cs:44-52`).
- **Window-level fallbacks:** the DPI context fails, so System aware (4.4); the placement file is unreadable, so
  defaults; the theme signals are unreadable, so light; an icon fails to render, so the item shows text only. Each is
  logged once.
- **Shutdown** never throws and ends in bounded time (3.6).
- **Words** are English and say exactly what to do (rule E6); the actual sentences are stage 2's.

## 14. Testing the shell

- **Pure parts, in CI.** View transform, culling and clipping, hit-testing, scene helpers, coercion, header mapping,
  row identity, fingerprint text (G17, invariant culture), undo rules (refuse over a manual change), the findings
  diff, the shortcut map's clash check, placement validation, logical-to-device arithmetic, and the theme resolver
  from signals. They live in mbi.platform, which a test project can reference as a project: the first production code
  that allows it (`facts-ui-build.md` 5.4). A `net48` test project runs in CI today (`tests/SyncDb.Tests`, `facts-ui-build.md`
  6.1), so mbi.platform's tests can too. TESTING.md's rules apply: watch each test fail first, extract the decision,
  then test it (`tests/TESTING.md:9-56`).
- **Controls, in CI.** STA tests in the same project create the window off screen with fake content and a fake
  workbook session, and drive the layout at 96, 144 and 192 DPI through the injected DPI value: the layout engine
  takes the DPI as an input, so no monitor is needed.
- **Pictures, in the gallery.** The owner chose a gallery app for the shell (`harness-study.md` intro; that study is
  still in progress). The gallery renders the real window with fake content and an in-memory table store, at every
  size, theme and state part B lists. It needs exactly what section 2 gives: an mbi.platform that loads without Excel.
- **Excel, by hand or by a separate harness.** No Excel test harness exists (`facts-excel.md` risk R11); the Excel
  layer is covered by the spike matrices (`facts-excel.md` 7.2, `facts-ui-build.md` 9) and by the pure tests of its
  halves.
- **Guards.** The source-text guards scan only the `mbiXaddin/` folder today (`tests/Core.Tests/FakeAsyncGuardTests.cs:136-140`;
  `facts-ui-build.md` 6.2) and must be widened to the new projects. New guards: no mbi.platform type in a start-up
  method (2.3 rule 1); `LangVersion` 7.3 set in every new project file; no control created outside the dispatcher
  in shell code (4.3 rule 2), checked in Debug builds by comparing the thread's DPI context with the window's.

## 15. Estimates for part A

Estimates, not measurements, for one developer who knows the code; they exclude the spikes (section 17), StationX's
own content (its sections, checks, geometry and scenes) and the design-the-experience stages 2 to 8.

| Piece | Estimate |
|---|---|
| Window core: window, registry, anchor and ownership, activation rules, cleanup, shutdown, `CloseAll` | 3 to 4 d |
| Keyboard delivery: forwarding in the host's filter, or the thread hook | 1 to 2 d |
| DPI: context block, logical layout engine, pixel fonts, `WM_DPICHANGED`, icons per DPI, fallback | 4 to 6 d |
| Regions: sidebar (2 to 3), header and actions (1 to 1.5), side pane (1.5 to 2), status bar (1 to 1.5), banners and states (1) | 6.5 to 9 d |
| Module-facing API: descriptors, context, navigation, refresh, shortcut map | 2 to 3 d |
| Theming: theme service, interim provider in the host, signal source and resolver, dark title bar, applying | 2.5 to 3.5 d |
| Table adapter: pure half (2 to 3) and Excel half (2 to 3) | 4 to 6 d |
| Edit service: write-through, pending queue, busy retry, ordering | 2 to 3 d |
| Change detection: per-workbook events, own-write guard, debounce, diff, activation check | 2.5 to 3.5 d |
| Undo and redo | 1.5 to 2 d |
| Validation pipeline, findings model, fix commands, cards, badges, counts | 3 to 4 d |
| Table editor on `DataGridView` | 4 to 6 d |
| Field block (the one field shell) | 1.5 to 2 d |
| Drawing: scene (1.5 to 2), view and clipping (2 to 3), renderer (3 to 4), hit-testing and selection (1.5 to 2), zoom and pan (1 to 1.5), canvas accessibility (1 to 1.5), printing (2 to 3) | 12 to 17 d |
| Size and position memory | 1 to 1.5 d |
| Threading helpers: dispatcher, background runner, thread checks | 1 to 1.5 d |
| Failure behaviour: guard, area states, faulted state | 1.5 to 2 d |
| Tests: pure (4 to 6), controls (2 to 3), gallery wiring (1 to 2) | 7 to 11 d |
| **Total** | **about 60 to 87 d** |
| Later: switching the provider to Oxygen's generated C# | about 1 d |

Order of work that lets the owner see and stop early: the spike (section 17); the window, regions, DPI and theme
with fake content in the gallery; reading tables and showing findings; editing (write-through, change detection,
undo); the drawing host; printing.

## 16. Risks

| # | Risk | Impact | Mitigation |
|---|---|---|---|
| R-S1 | Keys do not reach the modeless window on Excel's loop (3.7) | editing by keyboard broken | it happened (#1332); option B is built and runs while a window is active (PR #1337), and A is ruled out on .NET Framework 4.8 (3.7); proof in Excel is the owner's check on #1332 |
| R-S2 | Per Monitor v2 inside Excel misbehaves: WinForms internals at system metrics, an owner in another mode | blurry or mis-sized parts | the System aware fallback (4.4); spikes S2, S6 and `facts-ui-build.md` 9 Q8 |
| R-S3 | Code touches controls outside the dispatcher (after an `await`, from an Excel event) | controls in the wrong DPI mode, or refused creation (4.3 rule 2) | the dispatcher as the only door; the Debug check of 14 |
| R-S4 | A native owner's destruction skips `FormClosing` | leaked subscriptions and held references | cleanup in `OnHandleDestroyed` (3.4); spike S3 |
| R-S5 | Each window edit clears Excel's undo history (`facts-excel.md` R1) | users lose Ctrl+Z for their manual edits | decision D-S5; `OnUndo` spike |
| R-S6 | A manual change raises no event | the window shows stale values until a check | the activation and open checks (7.3) |
| R-S7 | Excel refuses writes while the user edits a cell | edits wait | the pending queue and retry (7.2); decision D-S3 |
| R-S8 | 32-bit Excel memory with several windows | out of memory in long sessions | one buffer per window, released when hidden; spike S7 |
| R-S9 | USER and GDI handle quotas shared with Excel | failures far from the cause | one control per list, never a control per row (the per-row panels of `mbiXaddin/Infrastructure/UI/FileListDialog.cs:195-216` are the pattern to avoid) |
| R-S10 | The Office theme value is undocumented, roams and varies | wrong appearance | one signal source with a test per value; light when unreadable; spike S4 |
| R-S11 | Native chrome stays light in a dark theme | a partly light window | the accepted cost of native-first (9.2); decision D-S6 for the tab strip |
| R-S12 | Light only until Oxygen's packs land | "follow Office" has no visible effect at first | sequencing with Oxygen v0.1; the machinery tested with fake packs |
| R-S13 | Drawing labels use `DrawString`, outside decision D9's single text path | text in drawings measured differently | a recorded exception limited to the canvas (8.4) |
| R-S14 | The module-system design and this one disagree on the boundary | rework | reconciled in one table (1.4); its two asks (role names, dispatcher) go to that design |
| R-S15 | Open PRs #33, #79 and #80 change `mbiXRibbon.cs` and its designer | merge conflicts for the Module tab work | that work waits for them; the shell's own files are all new (18.1) |
| R-S16 | A table's marker removed by the Document Inspector or lost in a copy | a table found only by name, or not at all | name first, marker second, then a finding with "choose the table" (7.1); `facts-excel.md` 7.2 Q12-Q13 |
| R-S17 | Newer C# syntax slips into a library CI builds but the release compiles at 7.3 | release fails | `LangVersion` 7.3 set explicitly in each new project; the guard of 14 |
| R-S18 | The size of the work (about 60 to 87 d) | late feedback | the order of work in 15; the gallery shows the shell before StationX's content exists |

## 17. Spike questions

New questions this design adds; each extends questions already in the facts files.

| # | Question and test | Extends | Estimate |
|---|---|---|---|
| S1 | **Keyboard delivery.** In the Log Viewer as it is, then with the host's filter forwarding `QueryService` to the previous filter, then with a thread `WH_GETMESSAGE` router: Tab and Shift+Tab, Enter and Escape as accept and cancel, Alt mnemonics, F6 in `ProcessCmdKey`, arrows, F2, Ctrl+C and Ctrl+V in a `DataGridView`, Ctrl+Z in a `TextBox`; 32- and 64-bit Excel | `facts-ui-build.md` 9 Q2 | 1 to 1.5 d |
| S2 | **Thread DPI context at each entry point.** Record `GetThreadDpiAwarenessContext` and the window's context in: the ribbon click, `BeginInvoke` into a Per Monitor v2 form, a continuation after `await Task.Run`, a WinForms timer tick (timer created inside and outside the block), an Excel `SheetChange` handler; create a child control in each and see whether it is created and how it scales; repeat under "Optimize for compatibility" | `facts-ui-build.md` 9 Q5, Q8 | 0.5 to 1 d |
| S3 | **Lifecycle.** Close the owning workbook with the window open, with and without unsaved changes, and cancel at the save prompt: which of `FormClosing`, `FormClosed` and `HandleDestroyed` run, in what order against `WorkbookBeforeClose`; Excel exiting with the window open; which window is active after the shell closes | `facts-ui-build.md` 9 Q1; `facts-excel.md` 7.2 Q15 | 0.5 d |
| S4 | **Office theme signal.** The `UI Theme` and `PendingUITheme` values for each Office theme on this machine, signed in and not; how soon a change shows; Windows' app mode through `UISettings` from .NET Framework 4.8 and what that reference costs | `facts-ui-build.md` 9 Q10 | 0.5 d |
| S5 | **The sidebar control.** A `ListView` with groups and owner-drawn two-line items: keyboard across groups, the UIA tree under Narrator and Accessibility Insights, group headers at 150 % in Per Monitor v2, collapse with groups hidden and tooltips; the `TreeView` as the fallback if it fails | `facts-ui-build.md` 9 Q11 | 1 d |
| S6 | **Native controls in a Per Monitor v2 window** at 150 % on a 100 % system and back: `DataGridView`, `TabControl` with owner-drawn tabs, `ListView`, `StatusStrip`, `SplitContainer`; pixel fonts applied, scroll bar sizes, splitter width, frame scaling, moving between monitors | `facts-ui-build.md` 9 Q6, Q7 | 1 to 1.5 d |
| S7 | **Drawing cost.** Redraw time of the sample bridges' plan and longitudinal section at 4K; buffer memory and handle counts after an hour with three windows in 32-bit Excel | `facts-ui-build.md` 9 Q9 | 1 d |
| S8 | **Printing.** A plan at 1:200 and 1:500 to a PDF printer: line widths and text sizes in millimetres as designed; the print palette with a dark screen theme | none | 0.5 d |

S1 to S8 together are about 6 to 7.5 d. With the facts file's questions they do not already cover (`facts-ui-build.md`
9 Q3, Q4, the rest of Q11, Q16) and the build questions the new assemblies need (Q12 to Q14), the shell's spike is
about 10 to 11 d (estimate). The Excel questions the editing layer depends on
(`facts-excel.md` 7.2 Q1-Q4, Q7, Q8, Q11, Q12, Q15) are part of that file's own estimate of 4 to 6 d plus about 1 d
for co-authoring.

# Part B. Interface intake (stage 1 of design-the-experience)

## 18. Intake

The skill's stage 1: name the page or flow, read its study record and everything it links; list the open PRs and
open studies that touch its files or its decision; read the code that draws it today, with `file:line`. It closes
when nothing collides and the current behaviour is written down (`C:/Users/Muham/.claude/skills/design-the-experience/SKILL.md:70-77`).
Nothing below assigns a reference class, a colour or a size, and nothing is drawn.

### 18.1 The intake record

- **The surface.** The module window of mbi.platform, as StationX first uses it: opened from StationX's group in the
  Module tab; sections in a collapsible sidebar; the selected section with its actions in the centre; drawings in a
  side pane that opens and closes; a status bar. Users: engineers working in Excel with a StationX workbook, and later
  the users of every module and of Xadd-in's own tools in the same shell.
- **The flows it carries.** Open the window; move between sections; edit a value and see it written to its table;
  see a manual edit in the sheet arrive and be checked; read a finding and apply its fix; calculate; write the result
  sheets; look at, zoom, pick in and print a drawing; collapse the sidebar; open and close the pane; close the window.
- **Study record.** None in the repository. Xadd-in has no design-the-experience profile: commit `b3a4b11` has no
  `.claude/` folder (`harness-study.md` 1), and `main` (`a7c70a9`) has only `.claude/review-profile.md`. The skill
  says "A project with no profile has no design system on record", and the session offers to build the profile and
  stops before stage 2 (`SKILL.md:12-14`). What was read instead: the concept page and its data, the decisions file,
  the design reference drafts (status, 2.3, decisions D6-D9, D13-D16, D19, D24, D25), the Oxygen blueprint, and the
  study files beside this one. The closed handover issue #34 says a design-the-experience profile PR will change the
  same `.gitignore` lines as the record-it profile PR; no such PR is open.
- **Open PRs that touch its files or decision** (`gh pr list`, 2026-12-03):
  - No open PR touches a shell file: every shell file is new.
  - #33, #79 and #80 (the first-run setup group and its split) change `mbiXaddin/mbiXRibbon.cs`,
    `mbiXaddin/mbiXRibbon.Designer.cs` and `Icons/icons_map.json`, where the Module tab, its toggle and StationX's
    group button will be added. That work belongs to the module-system design and waits for these PRs.
  - #64, #58 and #52 touch neither.
  - Merged since `b3a4b11` in files the shell reuses: `DialogHelper.cs` and `FluentDialog.cs` (#46), `StatusBarService.cs`
    (#47) (1.3).
- **Open studies on the same decision:** `design-module-system.md` (complete on 2026-12-03; reconciled in 1.4, and
  its "one window per module" reading is decision D-S1);
  `harness-study.md` (in progress; the gallery is stage 4's harness); Oxygen v0.1 (steps 1 and 2 merged in the Oxygen repository,
  #2 and #4 on 2026-12-01; steps 3 and 4 still to come; no generated C# yet; tokens, section 9); the design reference's open decisions that the
  window's elements depend on: D8 (contrast), D10 (type roles), D11 (warning hue), D12 and D13 (focus ring), D14
  (depth), D15 (icons), D17 and D18 (sizes), D19 (grid density), D20 to D22 (dialogs), D24 (tabs), D25 (text a
  screen reader reaches), D26 (access keys), D27 (transient feedback), D30 (row-by-row problems), D35 to D42 (motion).
  Decided ones it follows: D6, D7, D9, D16.
- **Open issues that touch it:** #56 (every path that can block Excel's UI thread; section 12 follows it); #43 (the
  FluentDialog buzz; the shell does not use FluentDialog); #38 (Excel's status bar, not the shell's); #11 (task-pane
  views, from April; the shell is not a task pane).
- **Verdict.** Nothing collides with the shell's own files. The Module tab work collides with #33, #79 and #80 and is
  sequenced after them. The current behaviour is written down element by element in 18.2.

### 18.2 Elements, their states, what draws something similar today, and the likely Supabase component

"From" cites the concept page (`template.html:line`) or part A (section). Code is at `b3a4b11`. Supabase paths are
at `86c813ec`, relative to the checkout; every mapping is a **candidate, pending the design profile**; stage 2 decides
the reference and its class.

| # | Element | From | States it needs | Existing Xadd-in code that draws something similar | Supabase component (candidate, pending the design profile) |
|---|---|---|---|---|---|
| 1 | Window frame | 304; 3.2 | active, inactive, maximised, hidden with its minimised owner, dark title bar, a DPI change, minimum size | the Log Viewer's plain form, `mbiXaddin/UI/TaskPane/Views/LogViewerPanel.cs:1603-1619`; the borderless dialog frame, not reused, `mbiXaddin/Infrastructure/UI/FluentDialog.cs:44-57` | none: Windows draws the frame |
| 2 | Window title | 304, 492; 5.2 | short; the longest real (project and workbook); an Arabic workbook name; renamed by Save As while open | `LogViewerPanel.cs:1607`; `ModernDialog` sets no title (`mbiXaddin/Infrastructure/UI/ModernDialog.cs:64-85`) | page-title order, `apps/design-system/content/docs/ui-patterns/navigation.mdx@86c813ec:18-27` |
| 3 | Sidebar | 306-311; 5.3 | expanded, collapsed, more sections than fit, narrow window, focus inside | the Log Viewer's session sidebar, fixed 230 px, `LogViewerPanel.cs:1459-1534`, `:111` | Sidebar, `packages/ui/src/components/shadcn/ui/sidebar.tsx@86c813ec:20-22`, `:155` (collapsible to icons); in the design system's own product, `apps/studio/components/interfaces/Sidebar.tsx@86c813ec:84` |
| 4 | Sidebar header | 307 | expanded, collapsed | none; nearest: the clickable header strip, mouse-only, `mbiXaddin/Infrastructure/UI/FileListDialog.cs:105-117` | SidebarHeader, `sidebar.tsx@86c813ec:350` |
| 5 | Collapse button | 307, 620; 5.3 | expanded or collapsed (its state announced), hover, focus, pressed | none; the painted close glyph is mouse-only, `FluentDialog.cs:190-209`, `:326-332` | SidebarTrigger, `sidebar.tsx@86c813ec:261` |
| 6 | Project card | 308, 604-605 | title and subtitle; the longest title; Arabic title; no project yet; hidden when collapsed | the update pane's facts card, `mbiXaddin/UI/TaskPane/Views/UpdateRequiredView.cs:126-169` | Card, `packages/ui/src/components/shadcn/ui/card.tsx@86c813ec:5` |
| 7 | Group header | 141, 607 | normal; hidden when collapsed; a content with one group | no list groups anywhere; the section-header font, `mbiXaddin/Infrastructure/UI/DialogTheme.cs:100-101` | SidebarGroupLabel, `sidebar.tsx@86c813ec:424` |
| 8 | Section item | 142-148, 608-611 | default, hover, current, focus, disabled, with a count, collapsed (icon and tooltip), the longest label and term | the Log Viewer's owner-drawn session items, `LogViewerPanel.cs:1490-1499`, `:1534` | SidebarMenuButton, `sidebar.tsx@86c813ec:543` |
| 9 | Section icon | 497-504 | normal, current, disabled, each DPI | ribbon icons rendered from SVG at the display scale, `mbiXaddin/Infrastructure/Icon/IconService.cs:137-157`, `:736` | Lucide, `apps/design-system/content/docs/icons.mdx@86c813ec:22-24` |
| 10 | Count badge | 204-205, 609 | hidden at 0, 1, many, the largest count, Error and Warning tones | the Log Viewer's pills and chips, `LogViewerPanel.cs:151-175`; its count chip, `:1006` | SidebarMenuBadge, `sidebar.tsx@86c813ec:646`; Badge, `packages/ui/src/components/shadcn/ui/badge.tsx@86c813ec:10-21` |
| 11 | Sidebar footer | 310 | shown; hidden when collapsed; empty | the Log Viewer's status label, `LogViewerPanel.cs:1130-1139` | SidebarFooter, `sidebar.tsx@86c813ec:364` |
| 12 | Section header (title, term or live subtitle) | 155, 624; 5.4 | term; live subtitle; the longest | the dialog's painted title, `ModernDialog.cs:181-199`; the update pane's heading label, `UpdateRequiredView.cs:115-123` | PageHeader, `apps/design-system/content/docs/fragments/page-header.mdx@86c813ec:3`; where actions go, `apps/design-system/content/docs/ui-patterns/layout.mdx@86c813ec:37-47` |
| 13 | Action row | 313; 5.4 | all enabled; some disabled; one running; more actions than fit at the narrowest width; focus order | the dialog's button row, right-aligned and mirrored for RTL, `ModernDialog.cs:233-278` | the header's action area, `layout.mdx@86c813ec:41-47` |
| 14 | Primary action | 185, 313 | default, hover, pressed, focus, disabled, running, mnemonic | the primary dialog button, `mbiXaddin/Infrastructure/UI/FluentButton.cs:88-105` | Button `primary`, `packages/ui/src/components/Button/Button.tsx@86c813ec:30`; its loading variant, `:151` |
| 15 | Secondary action | 183-184 | as 14 | the secondary dialog button, `FluentButton.cs:106-120`; the native button the update pane chose, `UpdateRequiredView.cs:188-217` | Button `default`, `Button.tsx@86c813ec:38` |
| 16 | Disabled action with its reason | 186, 313 | disabled with its reason on hover and on focus, and as accessible description | a tooltip on the copy icon, `mbiXaddin/Infrastructure/UI/LicenseActivationDialog.cs:208-209`; no disabled-reason precedent | Tooltip, `packages/ui/src/components/shadcn/ui/tooltip.tsx@86c813ec:8` |
| 17 | Destructive action and its confirmation | 355; 6.3, 7.7 | confirm, cancel, the default button, Escape, the dialog sitting on the shell window | the dialog family, `mbiXaddin/Infrastructure/UI/DialogHelper.cs:79-152` | Button `danger`, `Button.tsx@86c813ec:80`; AlertDialog, `packages/ui/src/components/shadcn/ui/alert-dialog.tsx@86c813ec:23` |
| 18 | "Show drawings" | 313, 616 | shown only while the pane is closed | none | Button `default`, `Button.tsx@86c813ec:38` |
| 19 | Field (label, term, input, unit) | 175-181, 505-508; 5.4 | default, hover, focus, invalid with its message, waiting for Excel, read-only workbook, the longest value, no unit | the painted field host, `LicenseActivationDialog.cs:172-212`; its caption, `:169` | Field, `apps/design-system/content/docs/components/field.mdx@86c813ec:3`; InputGroup, `packages/ui/src/components/shadcn/ui/input-group.tsx@86c813ec:35`, invalid `:64` |
| 20 | Computed field | 182, 519 | a value; stale; blocked by an Error; empty | the read-only HWID text box, `LicenseActivationDialog.cs:187-197` | Input, read-only, `apps/design-system/content/docs/components/input.mdx@86c813ec:3` (the concept's dashed look is its own idea) |
| 21 | Editable table | 188-196, 509-510; 5.4, 7 | normal; empty with "Add row"; loading; a cell being edited; a cell invalid; a row waiting for Excel; a row flagged; a row in conflict; selected; many rows; the longest text; read-only; a header missing; the table missing | the read-only grids, `mbiXaddin/UI/TaskPane/Views/DataExplorerPanel.cs:134-178`, `mbiXaddin/UI/TaskPane/Views/SchemaGuidePanel.cs:154-181` | the Data Grid pattern, `apps/design-system/content/docs/ui-patterns/tables.mdx@86c813ec:28-32`, `:64-68`; Table, `packages/ui/src/components/shadcn/ui/table.tsx@86c813ec:12-67` |
| 22 | Two-line column header with unit | 190-191, 510 | normal; a narrow column | the grid header style, `DataExplorerPanel.cs:151-161` | TableHead, `table.tsx@86c813ec:65` |
| 23 | Row tints (flagged, conflict) | 196, 202 | warning, error, selected and tinted | the Log Viewer's row tints, `LogViewerPanel.cs:90-93`, drawn in `:960-963` | none found at the pin |
| 24 | Table footer note | 194, 509 | present; absent | none | TableFooter, `table.tsx@86c813ec:43` |
| 25 | Add row and row actions (insert, delete, show in sheet) | 522, 541; 7.1 | enabled; disabled when read-only; delete confirmed or not; focus | none: no context menu exists at `b3a4b11` | ContextMenu, `packages/ui/src/components/shadcn/ui/context-menu.tsx@86c813ec:9`; DropdownMenu, `dropdown-menu.tsx@86c813ec:10` |
| 26 | Lookup row with its result or inline error | 530-536 | empty; a value; outside the range | none | Field with its error text, `field.mdx@86c813ec:3`; InputGroup invalid, `input-group.tsx@86c813ec:64` |
| 27 | Inline error text | 219, 532 | present; the longest; mixed scripts | none: no error label or error provider at `b3a4b11` | Field's error message, `field.mdx@86c813ec:3` |
| 28 | Finding card | 206-216, 562-574; 7.6 | Error, Warning, Info, Success; 0, 1 or 2 fixes; a fix running; a fix waiting for Excel; the longest detail; focus | the dialog's icon, title and body, `ModernDialog.cs:181-227`; severity cards in the inspector's HTML, `mbiXaddin/UI/TaskPane/EtlStyles.cs:76-88` | Admonition, `packages/ui-patterns/src/Admonition/Admonition.tsx@86c813ec:23`, `AdmonitionIcons.tsx@86c813ec:13`, `:24-26`, `apps/design-system/content/docs/fragments/admonition.mdx@86c813ec:47`, `:79`, `:111`; the product's own levels, `apps/studio/components/interfaces/Linter/Linter.constants.ts@86c813ec:6-9` |
| 29 | Rule id | 217, 571 | present | monospaced text in the HWID field, `LicenseActivationDialog.cs:192`, and the Log Viewer, `LogViewerPanel.cs:102` | none found at the pin |
| 30 | Badge ("Matches", "Differs", "S-01") | 197-201, 580, 586 | pass, fail, warn, info | the level pill, `LogViewerPanel.cs:151-166`, `:1019-1023` | Badge, `badge.tsx@86c813ec:10-21` |
| 31 | Passed checks | 568 | collapsed; expanded; none passed | none | Collapsible, `apps/design-system/content/docs/components/collapsible.mdx@86c813ec:3`; the product's "no issues" state, `apps/studio/components/interfaces/Linter/Linter.utils.tsx@86c813ec:454-455` |
| 32 | Results table (read-only, large) | 575-593 | not yet calculated; rows blocked; stale; many rows; selection in step with the drawing | the Log Viewer's owner-drawn list, `LogViewerPanel.cs:908-934` | the Data Grid pattern, `tables.mdx@86c813ec:28-32` |
| 33 | Sub-heading inside a section | 173-174, 588-590 | present | the section-header font, `DialogTheme.cs:100-101` | PageSection's title, `layout.mdx@86c813ec:49-52` |

| 34 | Side pane | 316-328; 5.5 | open; closed; being resized; at its minimum and maximum width; a narrow window | the native split, `SchemaGuidePanel.cs:51-57` | Resizable, `packages/ui/src/components/shadcn/ui/resizable.tsx@86c813ec:81-104`; in the design system's own product, `apps/studio/components/layouts/ProjectLayout/LayoutSidebar/index.tsx@86c813ec:47-60` |
| 35 | Splitter | 159, 317 | hover, drag, keyboard resize, focus | the native splitter, `SchemaGuidePanel.cs:51-57` | ResizableHandle, `resizable.tsx@86c813ec:85-104`, "with keyboard support" (`apps/design-system/content/docs/components/resizable.mdx@86c813ec:3`) |
| 36 | Pane tab strip and tabs | 160-162, 318-321 | selected, hover, focus, a disabled tab, more tabs than fit | the native tab control, `SchemaGuidePanel.cs:59-69`; label tabs, mouse-only, `mbiXaddin/UI/TaskPane/Views/EtlInspectorView.cs:158-194`, `:250-275` | Tabs, `packages/ui/src/components/shadcn/ui/tabs.tsx@86c813ec:8-23` |
| 37 | Pane close | 323 | hover, focus, pressed | the painted close glyph, mouse-only, `FluentDialog.cs:190-209` | Button, icon only, `Button.tsx@86c813ec:73` (`text` type) |
| 38 | Drawing caption line | 166, 325-327 | normal; the longest | none | none found at the pin |
| 39 | Drawing canvas | 325-327, 641-765; 8 | building; nothing to draw yet; normal; partly blocked; drawing failed; zoomed and panned; a selection; a hover tooltip; conflict and difference markers; light and dark; print; a DPI change; keyboard focus; stale | no canvas exists; the house GDI+ helpers, `LogViewerPanel.cs:122-175`; vector icons drawn once into a bitmap, `ModernDialog.cs:205-227` | none found at the pin (Supabase has charts, `packages/ui/src/components/shadcn/ui/chart.tsx`, not a drawing canvas) |
| 40 | Drawing toolbar (fit, zoom, print) | 8.3, 8.5 | enabled, disabled, focus | none | ButtonGroup, `packages/ui/src/components/shadcn/ui/button-group.tsx@86c813ec:18` |
| 41 | Drawing legend | 332-340 | shown; hidden; only the roles present | none | ChartLegend, `chart.tsx@86c813ec:244` |
| 42 | Status bar | 170, 330; 5.6 | normal; the narrowest width; not a tab stop | the Log Viewer's status panel, `LogViewerPanel.cs:1120-1141` | none found at the pin (no status bar component among the checkout's sources) |
| 43 | Status: workbook | 493 | name; the longest name; read-only; AutoSave on | Excel's own status bar text, `mbiXaddin/Infrastructure/UI/StatusBarService.cs:23-37` (a different surface) | none found at the pin |
| 44 | Status: last calculated | 493 | never; just now; a time; stale | none | TimestampInfo, `packages/ui-patterns/src/TimestampInfo` |
| 45 | Status: counts (errors, differences) | 493 | 0, 1, many; tone; announced when it changes | the Log Viewer's stats bar, `LogViewerPanel.cs:681` | Badge, `badge.tsx@86c813ec:10-21`; the product's counts per level, `apps/studio/components/interfaces/Linter/LintPageTabs.tsx@86c813ec:20-22` |
| 46 | Status: theme note | 310, 493 | follows Office, light; follows Office, dark; contrast theme | none | none found at the pin (the concept shows text only) |
| 47 | Status: background progress | 5.6, 12 | indeterminate, determinate, cancel, done, failed | Excel's status bar progress, `StatusBarService.cs:27` (a different surface) | Progress, `packages/ui/src/components/shadcn/ui/progress.tsx@86c813ec:8`; LoadingLine, `packages/ui/src/components/LoadingLine` |
| 48 | Status: write state | 7.2 | idle; writing; waiting for Excel (n edits); failed | none | none found at the pin |
| 49 | Banner (read-only file, Excel busy, a failed area) | 5.4, 7.2, 13 | each kind with its action; announced | none in a window | Admonition, `admonition.mdx@86c813ec:79`, `:111` |
| 50 | Empty states | 3.5, 5.4 | no project in the workbook; an empty table; no findings; no drawing yet | the Log Viewer's empty texts, `LogViewerPanel.cs:1275`, `:568` | EmptyStatePresentational, `packages/ui-patterns/src/EmptyStatePresentational/index.tsx@86c813ec:52`; the pattern, `apps/design-system/content/docs/ui-patterns/empty-states.mdx@86c813ec:3` |
| 51 | Loading states | 5.4, 7.1 | reading tables; validating; calculating; writing result sheets | the Log Viewer's "Parsing" text, `LogViewerPanel.cs:1166` | Skeleton, `packages/ui/src/components/shadcn/ui/skeleton.tsx@86c813ec:3`; ShimmeringLoader, `packages/ui-patterns/src/ShimmeringLoader` |
| 52 | Tooltips | 5.3, 5.4, 8.3 | on hover; on keyboard focus | `LicenseActivationDialog.cs:208-209` | Tooltip, `tooltip.tsx@86c813ec:8` |
| 53 | Focus indicator | 10.2 | shown only after keyboard moves; on every focusable part | the dialog buttons' focus cues, `FluentButton.cs:97-101`, `:106-112` | the focus ring recipe, `apps/design-system/content/docs/accessibility.mdx@86c813ec:28-40` |
| 54 | Shortcut labels | 10.1 | in tooltips and menus | none | KeyboardShortcut, `packages/ui/src/components/KeyboardShortcut/KeyboardShortcut.tsx@86c813ec:49` |

### 18.3 States that cut across elements

The skill's state list (`SKILL.md:147-172`), read for this window:

| Skill state | In this window |
|---|---|
| the normal list | a project with the sample bridges' data (ruling 7) |
| filtered, and filtered to nothing | none in phase 1: the window does not filter (a later results filter would add it) |
| a menu open | row actions (25) |
| a dialog | the confirmations (17) |
| loading; refresh in progress | the first read; the re-read after a manual edit (7.3) |
| a failed read; a press that fails or gets no answer | a table missing or renamed; Excel busy at read; an action failing; a write waiting for Excel (7.2) |
| empty | no project in the workbook; an empty table; no findings (50) |
| the backend down | here the workbook cannot take or keep a write: read-only file, AutoSave on, Excel busy; Protected View and shared workbooks are refused before the window opens (3.2) |
| the longest real text | the longest project and workbook names, Arabic text in workbook names and table values inside the English left-to-right window |
| each transitional status | writing, waiting for Excel, validating, calculating, writing result sheets |
| the limit or paging case | many rows in a points table; more sections than fit; coordinates near 2.7 million metres (8.1) |
| a live tick | a manual edit re-read while the user has a row selected or an editor open: selection, focus and typed text survive (7.5) |
| the shortest height | the smallest window the profile names: the last row and the status bar still reachable |
| every optional block absent at once | content with no pane tabs, no status items, one group, no actions |
| a change of when, not what | none identified |
| words that change while open | the workbook renamed by Save As (title, status); counts after an edit; "calculated" time |
| an answer after the page stopped waiting | a calculation result for an older fingerprint (dropped, 12); a waiting write that lands after the user moved on (announced, 10.2) |
| the profile's platform states | to be named by the profile; candidates from part A: a DPI change between monitors, the Office theme changed while open, a Windows contrast theme, the owner minimised and restored, the owning workbook closing with the window open, a cell in edit mode in Excel |

### 18.4 Where intake stops, and what stage 2 needs first

Stage 2, the reference map, needs Xadd-in's profile (`profile-template.md`, sections 1-7), and the profile records the
owner's decisions; it does not make them. From the material read, the profile would record:

1. The design system and pin: Supabase at `86c813ec03e340ffbe4aeb97cd0c5bee7a0ead94` (standing rule 5), with tokens
   from Oxygen's generated C# once it exists.
2. Its sources in order, and where departures are recorded: the drafts' source ranking (`XADDIN-DESIGN-SYSTEM-SOURCES.md`),
   which the owner ruled move into Oxygen as drafts, with a product's design record living in Oxygen
   (`OXYGEN-BLUEPRINT.md`, ruling 11); they now sit in the Oxygen repository under `drafts/design-reference/`
   (Oxygen #1, merged).
3. The surfaces and the harness: this window, the gallery app (`harness-study.md`, still in progress).
4. Sizes, themes, data, states: 100, 150 and 200 percent display scale and the narrowest width at the largest scale
   (`harness-study.md` 0, H4); Office's light and dark through Oxygen's packs; Windows' contrast themes per D8; the two
   sample bridges as real data (ruling 7); the platform states of 18.3.
5. The writing guide: Supabase's copywriting page (`apps/design-system/content/docs/copywriting.mdx@86c813ec`) with the
   owner's voice rules already in code (`mbiXaddin/Core/UI/CommandDialogCopy.cs:1-40`, `facts-host.md` 6.2).
6. Where a study is recorded: the repository's issues, per the record-it profile that issue #34 handed over (not
   written yet).
7. Gap sources for WinForms: the platform's own guidance (Microsoft Learn), as the drafts already use.

Building that profile is the next step, as its own change the owner approves. This study stops here.

# Decisions and sources

## 19. The owner's decisions

Each is one question, with its options, the recommended one first and marked, and the reason in a line. They are
for the owner to answer one at a time, in Arabic.

### D-S1. One window per workbook, or one window per module?

- **A. One window per module and workbook, owned by that workbook's window (recommended).** It uses ownership as
  Windows documents it, gives each window one data source, one undo history and one set of workbook events, and needs
  no re-owning (3.1).
- B. One window per module that follows the active workbook: re-owned and re-read at every workbook switch. About 2 to
  3 d more (estimate), and it rests on documentation that contradicts itself.
- C. One unowned window per module with its own taskbar button. It falls behind Excel.

### D-S2. If sharpness on every monitor costs more than estimated after the spike, keep it in the first version?

- **A. Keep it: per-monitor from the first version, with the automatic fallback (recommended).** The concept asks for
  a window that stays sharp on any monitor, the work stays inside the shell, and the fallback already covers the
  systems that cannot do it (section 4).
- B. Ship the System aware window first (blurry on a monitor whose scale differs from the main one) and add per-monitor
  later; saves about 3 to 5 d now (estimate).

### D-S3. When Excel refuses an edit from the window (busy, or a cell being edited), what happens to it?

- **A. Keep it in the window as "waiting for Excel", write it automatically as soon as Excel accepts, and ask on close
  if it is still waiting (recommended).** Nothing the user typed is lost; "written at once" becomes "written as soon
  as Excel allows" (7.2).
- B. Undo it in the window and ask the user to try again. About 1 d simpler (estimate), but typing is lost.

### D-S4. Workbooks that cannot keep a write: what does the window do?

- **A. Each case as the file allows (recommended):** Protected View and legacy shared workbooks are refused before the
  window opens, with the reason and the way out; a read-only file opens with a standing notice that edits are not
  saved to this file unless it is saved under another name; with AutoSave on, the window works normally and says once
  that every edit is saved immediately and that its own Undo is the way back. It matches what each kind of file can
  really do (`facts-excel.md` 3.3 to 3.5).
- B. Open read-only files for viewing only, no editing; the rest as A.
- C. Refuse to open the window for any of them. Simplest, but a read-only project cannot even be read.

### D-S5. Every edit written from the window clears Excel's own Undo history. How is that handled?

- **A. Accept it in the first version, say so once in the window, and test in the spike whether window edits can get
  an entry in Excel's own Undo list (recommended).** Ruling 2 requires writing each edit at once, and the window's own
  Undo covers its edits (7.4).
- B. Hold back editing from the window until that Undo integration is proven. It delays editing and may prove
  impossible from a VSTO add-in.
- C. Write edits later, when the user leaves the window. Not recommended: it contradicts ruling 2.

### D-S6. The drawings' tab strip in a dark theme: native, or drawn by Xadd-in?

This applies the design reference's open decision D24 to the shell.

- **A. The native tab control with tab text in the design system's colours; its frame stays Windows' light colour in
  a dark theme, recorded as a cost of native-first (recommended).** Keyboard and screen-reader support come with the
  native control, as the owner's native-first rule asks (5.5).
- B. A tab strip drawn by Xadd-in, as a recorded exception (D24's option B, which the design reference says "becomes
  right when a Release surface needs tabs"). About 2 to 3 d more (estimate), with its own keyboard and accessibility
  work.

### D-S7. Where does the code that talks to Excel live?

- **A. In the add-in project itself, behind interfaces defined in mbi.platform; no new assembly (recommended).**
  mbi.platform stays free of Office, so the gallery and the hosted CI can build and run it, and no name is added to
  the owner's set of assemblies (2.1).
- B. A fourth assembly for it now (a lowercase name to choose). Needed only when a product is sold as a separate
  add-in, which is a kept-open exit, not a current plan.

## 20. Sources

Read by this run on 2026-12-03:

- WM_DPICHANGED, Parameters and Remarks: https://learn.microsoft.com/en-us/windows/win32/hidpi/wm-dpichanged
- DPI_AWARENESS_CONTEXT, Constants: https://learn.microsoft.com/en-us/windows/win32/hidpi/dpi-awareness-context
- SetThreadDpiAwarenessContext, Return value and Requirements: https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setthreaddpiawarenesscontext
- DPI_HOSTING_BEHAVIOR, Constants and Remarks: https://learn.microsoft.com/en-us/windows/win32/api/windef/ne-windef-dpi_hosting_behavior
- SetWindowPlacement, Remarks: https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwindowplacement
- WINDOWPLACEMENT, Remarks: https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-windowplacement
- Support Dark and Light themes in Win32 apps, "Know when Dark mode is enabled" and "Enable a Dark mode title bar for
  Win32 applications": https://learn.microsoft.com/en-us/windows/apps/desktop/modernize/ui/apply-windows-themes
- What's new in accessibility in .NET Framework, "Accessibility switches" and the 4.8 Windows Forms items:
  https://learn.microsoft.com/en-us/dotnet/framework/whats-new/whats-new-in-accessibility
- ToolStripStatusLabel.LiveSetting: https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.toolstripstatuslabel.livesetting?view=netframework-4.8
- Label.LiveSetting: https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.label.livesetting?view=netframework-4.8
- ListView.Groups, Remarks: https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.listview.groups?view=netframework-4.8
- GraphicsUnit, Fields: https://learn.microsoft.com/en-us/dotnet/api/system.drawing.graphicsunit?view=netframework-4.8
- PrintPageEventArgs.MarginBounds, Property Value: https://learn.microsoft.com/en-us/dotnet/api/system.drawing.printing.printpageeventargs.marginbounds?view=netframework-4.8
- SystemEvents, Remarks: https://learn.microsoft.com/en-us/dotnet/api/microsoft.win32.systemevents?view=netframework-4.8
- SystemEvents.UserPreferenceChanged, Remarks: https://learn.microsoft.com/en-us/dotnet/api/microsoft.win32.systemevents.userpreferencechanged?view=netframework-4.8
- Andrew Whitechapel, "Message Hooks in Add-ins", archived Microsoft blog, 2009-02-24:
  https://learn.microsoft.com/en-us/archive/blogs/andreww/message-hooks-in-add-ins
- Aaron Margosis, "The Case of the Reverting Office Theme", archived Microsoft blog, 2017-08-14:
  https://learn.microsoft.com/en-us/archive/blogs/aaron_margosis/the-case-of-the-reverting-office-theme-resolved-with-a-long-running-procmon-trace
- Raymond Chen, "A window can have a parent or an owner but not both", 2010-03-15:
  https://devblogs.microsoft.com/oldnewthing/20100315-00/?p=14613
- jkp-ads.com, "Keeping Userforms on top of SDI windows in Excel 2013 and up", page 2 (an MVP article, not a Microsoft
  source): https://jkp-ads.com/articles/keepuserformontop02.aspx
- dotnet/winforms, `Application.ComponentThreadContext.cs` (the .NET port, MIT; not .NET Framework 4.8):
  https://source.dot.net/System.Windows.Forms/System/Windows/Forms/Application.ComponentThreadContext.cs.html
- Windows keyboard shortcuts (F6): https://support.microsoft.com/en-us/help/12445/windows-keyboard-shortcuts
- Office.OfficeTheme interface (Office Add-ins JavaScript API), Properties: https://learn.microsoft.com/en-us/javascript/api/office/office.officetheme

Read on 2026-12-01 and cited through the facts files (each listed with its section there): the Office DPI page, the
SDI page, Window Features, `SetWindowLongPtr`, the High DPI pages, `GetDeviceCaps`, `Form.Owner` and `Form.Show`, the
VSTO threading page, Windows Forms high DPI, `Matrix.Elements`, the Large Address Aware page (`facts-ui-build.md` 8);
the Excel object model, events, undo, co-authoring, AutoSave, metadata stores and number formatting pages
(`facts-excel.md`, by section).

Local reads: the Xadd-in repository at `b3a4b11` (`git show`, `git grep`), and `git log`, `git diff --stat` up to
`a7c70a9`; `gh pr list` and `gh issue list` on 2026-12-03; the Supabase checkout at `86c813ec`; the study files and
drafts named in the conventions.

