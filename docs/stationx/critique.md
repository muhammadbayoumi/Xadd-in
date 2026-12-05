# Adversarial critique of the three StationX designs

Status: COMPLETE (2026-12-03). Written section by section; sections 0 to 6 and the verdict are all present.

Reviewer: an independent agent, 2026-12-03. Documents reviewed: `design-module-system.md` (cited here as **MS**),
`design-shell.md` (**SH**) and `design-stationx.md` (**SX**), all in `docs/stationx/`.
Also read: the facts files beside them (by section, where a claim rested on them), `harness-study.md`,
`STATIONX-DECISIONS.md` (the owner's 15 rulings, cited as R1-R15), and the skills `design-the-experience`, `record-it`
and `review`. Code is cited as `path:line` in the Xadd-in repository at commit `b3a4b11`, read with `git show`.
Nothing was written inside any repository.

## The verdict on one screen

**Counts: 2 must fix, 19 should fix, 12 optional.** Eighteen further candidates were examined and kept as sound or
dropped, with the reason (section 4).

The three designs are careful and unusually well sourced. Of about 70 code citations opened at `b3a4b11`, one line
pair is wrong and two claims say more than their lines; every web quote re-read is accurate; one claim the shell left
unverified is now verified (K12). None contradicts an owner ruling outright, but four StationX decisions argue from
the old workbooks (S14) and one interface label names another product (S13). The real defects sit at the seams
between the documents, in how rows keep their identity, on the paths where typed edits can vanish, and in the size and
order of the programme.

The five most serious:

1. **M1.** Two read-write paths into the same tables, MS's `IWorkbookGateway` and SH's session, table store and edit
   service: a second writer that bypasses the shell's own-write guard, undo barrier and pending queue.
2. **M2.** MS's rule that only two host files name `mbi.*` types, enforced by G1c in the first piece's definition of
   done, cannot coexist with SH's host-side Excel layer (D-S7 A, `IHostServices`). Restate it as a folder rule, or take
   a fourth assembly, and tell the owner before D-S7 is asked.
3. **S1.** The keys of StationX's tables are stations and names that users edit; nothing defines what a key edit does
   to selection, undo, the own-write guard and the findings' keys.
4. **S2.** Edits waiting for Excel are lost when the workbook closes, Excel exits or the kill switch closes the window,
   while D-S3 A and MS 5.5 promise that nothing is lost.
5. **S16.** About 137 to 195 working days in all (estimate, summed from the documents' own figures); the shell's 60 to
   87 days have no pieces and no definition of done; the first StationX result inside Excel comes about 50 to 70 days
   in. A walking skeleton could show real results after about 15 to 22 days (estimate).

When to fix what: before the first module piece, M2 and S17; before module piece 2, S9; before the shell and workbook
pieces, M1, S1 to S3, S5 to S8 and S10 to S13; before StationX's own pieces, S4, S14, S15 and S19; now, S16 and S18.

## 0. Method, levels and what was checked

### 0.1 Levels

The review skill's ranks: **must fix** (the designs as written produce a wrong system or two binding rules that
cannot both hold; resolve before the piece that depends on it starts), **should fix** (a real defect or gap with a
quoted demonstration; resolve before building the affected piece), **optional** (worth doing, filed rather than
blocking), **not an issue** (examined and kept, recorded in section 4 so nobody "fixes" it later). A finding is kept
only with a demonstration: a quoted line whose own text shows the defect, a count, a compile or a measurement. The
skill says a project with no profile is reviewed "on what is here" and the report says so: Xadd-in has no
design-the-experience profile yet (PR #99 is open, not merged), so the interface axes are judged against the skill
itself and against #99's text where it is relevant; the review profile exists on `main` (`a7c70a9`) and its controls
were applied (section 2, S3).

### 0.2 What was checked, and how

- **All three documents read in full** (MS 1,881 lines, SH 1,928, SX 2,270).
- **Code citations: about 70 distinct `path:line` ranges opened at `b3a4b11`** (the list is section 5). One range is
  wrong, two claims say more than their lines do; everything else says what the designs say it says.
- **Web claims re-read on 2026-12-03:** RibbonTab.Visible remarks (W16), "How the Runtime Locates Assemblies" (W14,
  both quotes), Andrew Whitechapel's "Message Hooks in Add-ins" (both quotes). All accurate.
- **One claim the shell left unverified is now verified** (section 4, K12): .NET Framework 4.8's WinForms finds
  Office's component manager through the thread's COM message filter. Checked by reading the IL of
  `Application+ThreadContext.ComponentManager` in this machine's `System.Windows.Forms.dll` 4.0.0.0 (GAC_MSIL).
- **Experiments run for this review**, in the scratchpad only: the IL read above; a compile with the in-box `csc.exe`
  showing that the lowercase sub-namespaces collide with same-named parameters (O1); a count of the geometry vectors
  and of the real grid coordinates in them (S19); the JIT experiment `spike-jit2/results.txt` re-read against MS 0.4.
- **Record and collisions, read only:** `gh pr list` (8 open PRs), `gh pr view`/`gh pr diff` for #99 and the files of
  #33, #79 and #80.

## 1. Must fix

### M1. Two data paths into the same workbook tables: a second writer to a single-writer resource

- **Axis:** consistency between the documents; architecture (the review skill names "a second writer to a
  single-writer resource" as a control that holds everywhere).
- **Where:** MS 1.5 (the workbook seam); SH 1.4 (reconciliation row 11), 7.1-7.4; SX 1.2 (contract table rows 3-4),
  12.1 SX-R13.
- **Evidence.** MS 1.5 gives every module a full read-write path through the host:
  `Task<TableRead> ReadTableAsync(...)`, `Task<WriteOutcome> WriteTableRowsAsync(...) // ruling 2`,
  `Task<WriteOutcome> WriteResultSheetAsync(...) // ruling 3` and `event EventHandler<WorkbookChangedEventArgs>
  Changed`. SH 7.1-7.2 builds a second, complete path for the same tables: `ITableStore.Read/Write/InsertRows/
  DeleteRows`, `IEditService.Submit`, its own `Changed` signal, an own-write guard, a pending queue and an undo barrier
  that all assume they see every write. SH 1.4 does not remove the first path; it re-describes it ("the gateway says
  which workbook and in what state"), while MS 9.1 still plans it as an `IModuleHost` service: "the others in 1.5
  (`Settings`, `Workbooks`, `Background`, `Shell`, `Theme`) arrive with their pieces as minor versions". SX 1.2 calls
  the two "the same seam" and SX-R13 leaves the names to "one reconciliation pass".
- **Failure scenario.** A module (StationX, or the next one) writes through `IModuleHost.Workbooks.WriteTableRowsAsync`.
  The shell's own-write guard expects nothing, so the write arrives as a manual edit; the undo barrier then marks the
  window's earlier edit to that cell as manually changed and refuses to undo it; the gateway's `Changed` and the
  session's `Changed` both fire and both re-read. A result-sheet write through `WriteResultSheetAsync` can also run
  while `IEditService` still holds pending edits, so the stamped input fingerprint describes inputs the tables do not
  yet hold.
- **Fix.** One owner for workbook data: the shell. In MS 1.5, cut `IWorkbookGateway` down to what the shell does not
  give (`GetActiveWorkbook`, `GetAccess`), or delete it and let the shell's anchor source answer both; delete its
  `Changed`; route result sheets through one host-helper interface owned by SH (SX's SR-j) that the edit service
  serialises with its queue. Make MS 1.5, MS 9.1's service list and SX 1.2 cite SH 7 as the only read-write path.

### M2. "Only two host files name mbi.* types" cannot hold once the shell's Excel layer lives in the host

- **Axis:** consistency between the documents; feasibility of the first piece's guard.
- **Where:** MS 3.2 rule L5, 8.2 guard G1c, 9.1-9.2 (G1c is in the first piece's definition of done); SH 2.1-2.2,
  6.1 (`IHostServices`), 19 D-S7; SX 1.3 (host row), 9.2 X6.
- **Evidence.** MS L5: "Every `mbi.*` name in the host lives in two files: `UI/Modules/ModuleBridge.cs` ... and
  `Infrastructure/Modules/ModuleHostAdapter.cs`". G1c enforces "only the two bridge files name `mbi.*` types". SH 2.2
  puts in the host "the Excel implementations of mbi.platform's workbook interfaces; the token provider bridge (9.1);
  the settings store bridge (11)", and SH 6.1 makes the host implement seven platform interfaces through
  `IHostServices` (`IShellLog`, `IContentHasher`, `IAnchorSource`, `IShellSettingsStore`, `ITokenProvider`,
  `IThemeSignalSource`, `IShellDialogs`), plus `IWorkbookSession` and `ITableStore` (the table adapter's Excel half
  alone is 2-3 days by SH 15). SX 1.3 adds the result-sheet helpers. D-S7 recommends this placement to the owner
  without mentioning L5 or G1c.
- **Failure scenario.** The first piece ships G1c as a two-file rule. The shell piece then either breaks G1c in
  a dozen places, or obeys it by putting the whole Excel layer into `ModuleHostAdapter.cs`. The owner answers D-S7
  without the cost that decides it.
- **Fix.** Before the first piece starts, restate L5 as a folder rule: every host type that names an `mbi.*` type
  lives under one folder (for example `mbiXaddin/Modules/`), reached only through `ModuleSession`. G1c then checks the
  folder boundary and the call edge. Loading stays guarded by G1a (the runtime audit) and spike S4. Or take SH's
  option C, a fourth assembly for the Excel layer, so the host names only the bridge. Either way, add this cost to
  D-S7's options before the owner is asked.

## 2. Should fix

### S1. StationX's row keys are data the user edits, and no design says what a key edit does to row identity

- **Axis:** completeness; under-engineering that will force a rewrite of the editing core.
- **Where:** SH 7.1 ("Rows are identified by the key column"), 7.2 ("Each write names the row by key"), 7.4 (undo
  steps), 7.6 (`EntityRef` keys such as `"supports/A1"`, `Finding.Key` = "rule id and subjects: stable across runs"),
  18.3 (the "live tick": "selection, focus and typed text survive"); SX 2.3 and 2.6 (keys: Station in T4 and T5,
  (Axis, Station) in T3, Name in T8, (Section, Loop, No.) in T6).
- **Evidence.** In four of StationX's eight tables the key is the value users change most: a PVI's station, a
  crossfall row's station, an offset row's station, a support's name. SH treats the key as identity everywhere and
  never mentions a key edit; SX asks for keys of several columns (SR-a) but not for key edits.
- **Failure scenario.** The user selects the profile row at station 1200 and types 1205 into its Station cell. The
  write proof finds key 1200 and writes; the re-read now has no row 1200 and a new row 1205, so the diff reports a
  delete and an insert; the selection (`EntityRef "profile/1200"`) points at nothing, the findings for that row change
  key and flash, and the undo step must find its row by a key that no longer exists. The same edit made by hand in the
  sheet looks like a deleted row and an added one. The design-the-experience state "a live tick" fails on the most
  common edit.
- **Fix.** Specify key edits in SH 7.2-7.4 and 7.6: an edit to a key column re-keys the row in the snapshot; the undo
  step records both keys and addresses the row by the key it now has; selection and finding subjects are re-pointed
  from the old key to the new one; the manual-edit diff pairs a vanished key and a new key on the same sheet row as a
  re-key, not a delete and an insert. Or give every StationX table a stable visible row id (SX-R12 already prices "a
  synthetic single key column") and keep stations as plain data.

### S2. Edits waiting for Excel are lost on every close the user does not drive, while two documents promise they are not

- **Axis:** completeness (error paths); honesty of an owner decision's option text.
- **Where:** SH 3.4, 3.6, 7.2, 19 D-S3; MS 5.5.
- **Evidence.** SH 3.4: "If refused edits remain when the user closes, the shell asks once: retry now, or discard",
  but "`WorkbookBeforeClose` is not the close ... the shell only commits editors there", and Windows destroys the owned
  window with its workbook, so the question can never be asked on that path. SH 3.6: `IShellHost.Shutdown()` "closes
  every shell window without prompts". D-S3's recommended option says "Nothing the user typed is lost". MS 5.5 says of
  the kill switch: "Closing loses no user data: the window keeps no private copy". Under D-S3 A the pending queue is
  exactly such a copy.
- **Failure scenario.** An edit is refused as Locked (a protected StationX sheet; SH 7.2 keeps it pending "until the
  user unprotects or discards") or as Busy and not yet retried. The user closes the workbook, Excel exits, or the
  switch row closes the module's windows. The typed values vanish, and nothing asks.
- **Fix.** Flush the pending queue in `WorkbookBeforeClose` (Excel is not busy inside its own event; the writes then
  reach the save prompt), and if anything is still pending there, ask from that handler, which can cancel the close.
  Give `CloseAll` and `Shutdown` the same flush-then-ask rule, or say in D-S3's option text and in MS 5.5 exactly which
  paths lose pending edits.

### S3. The shell adds a second COM retry layer against a review-profile control that the module design obeys

- **Axis:** consistency with a project control (the review profile at `a7c70a9`).
- **Where:** SH 7.2 and D-S3; MS 1.5; `.claude/review-profile.md` section 2 at `a7c70a9`.
- **Evidence.** The profile: "COM call retry belongs to `MessageFilter` ... A second retry layer around a COM call is
  duplicated knowledge *and* an unbounded wait on top of a bounded one." MS 1.5 obeys it ("the gateway adds no second
  retry layer and reports a final refusal as `Busy`"). SH 7.2 retries refused writes "on a UI timer with growing
  intervals (for example 0.25, 0.5, 1 and 2 s, then every 2 s while the window is open)" and never mentions the
  control. Whether `MessageFilter.RetryRejectedCall` even sees an in-process call refused while a cell is edited is
  unverified (`facts-excel.md` summary 7).
- **Failure scenario.** The first shell pull request meets a review that ranks the timer a finding on sight; or it
  passes and the project carries two retry policies that drift apart.
- **Fix.** Add a spike question: does `RetryRejectedCall` run for an in-process call refused with `0x800AC472`? If it
  does not, the pending queue is the only retry and the control needs the owner's amendment for it (say so in D-S3).
  If it does, drop the timer and retry only on the user's next action or on activation.

### S4. "Which layout versions may be read, written and calculated" is decided in two places, and they already disagree

- **Axis:** consistency; DRY as the project defines it ("one value decided in two places is [a finding]").
- **Where:** MS 5.7 (`SchemaGate.Decide(found, current)` in `mbi.platform`, test G11 in `Modules.Tests`); SX 2.8 and
  rules T-05 to T-07 in the core, with the availability graph's `Editing` and `Calculation` nodes (SX 4.4).
- **Evidence.** For a newer layout MS 5.7 says "read-only"; SX T-07 says "Error | Calculation, Editing" (no
  calculation). For a missing or non-numeric version MS says "read-only, plus a finding" (whose fix "sets the marker");
  SX T-05 says "Error | Calculation, Editing" with the fix "Finish creating the project". SX never mentions
  `SchemaGate`, and cannot call it: the core references nothing of `mbi.platform` (MS 2.2, SX 1.3).
- **Fix.** One decider. Since the core cannot see the platform, either drop `SchemaGate` from MS (each module owns its
  gate; MS keeps only the rule that a newer layout is never written) or move the T-05 to T-07 decision into
  `mbi.stationx.ui`, which can call it. Then align the rows of the two tables.

### S5. The table layout version is stored twice in the workbook

- **Axis:** consistency; simplicity.
- **Where:** SH 7.1 (marker `stationx:<tableId>;v=<version>` in `ListObject.Comment`); SX 2.7-2.8 (the version in T1,
  "written only after the last step"); MS 5.7 (one integer in a visible cell).
- **Evidence.** SH's marker repeats a version on every table. SX's upgrade "applies the physical steps ... and writes
  the new version number last" in T1 and never updates a marker; SR-h asks only for column steps. A table copied in
  from another project keeps its old `v=`.
- **Failure scenario.** After "Upgrade tables", T1 says 2 and every marker says 1; after a power cut mid-upgrade they
  disagree the other way; any code that reads `v=` decides against the visible version.
- **Fix.** Drop `v=` from the marker, so T1's cell is the only version. With SX's header signature (SR-g) as the third
  locating step, also consider dropping the marker itself: it is the one hidden store left (SX 2.7), and by SX's own
  account its loss "costs nothing".

### S6. `FixCommand` cannot express fixes that the three designs themselves prescribe

- **Axis:** consistency inside SH and between SH, MS and SX; under-engineering.
- **Where:** SH 7.6 (`FixCommand(label, isPrimary, Func<WorkbookSnapshot, EditBatch> build)`), SH 7.1, MS 5.7,
  SX 4.3.13 (`FixKind`) and SR-c.
- **Evidence.** `EditBatch` offers only `Set`, `InsertRow` and `DeleteRow`. Yet SH 7.1 itself says a missing table
  "becomes a finding with two fixes: create the table, or choose the table"; MS 5.7 needs "a finding whose fix sets the
  marker"; SX needs RenameTable, RenameHeader, RestoreTable, UpgradeLayout, FinishCreating and GoToCell, none of which
  is a cell edit on a snapshot. SX raised this as SR-c; SH's own text already contradicts its type.
- **Fix.** In SH 7.6 make a fix one of three kinds: an `EditBatch` (undoable, as now), a module action id (run through
  the action plumbing, with its confirmation), or a navigation target. State which kinds join the window's undo stack.

### S7. Smaller contract disagreements that will each cost a rework

- **Axis:** consistency between the documents.
- **Evidence and fix, one per line:**
  - SH 2.2 puts StationX's "table schemas; the mapping from table snapshots to core inputs" in `mbi.stationx.ui` and
    gives the core the target "`net48` or `netstandard2.0`". MS 2.1, SX 1.3 and SX 4.3.10 put the schema and the parser
    in the core and target `net48;net8.0`. SX's reasons hold (pure code that the `net8.0` tests reach; the schema is a
    contract with saved files). Fix: SH 2.2 adopts MS 2.1 and SX 1.3.
  - SH 6.5 gives StationX a primary "Calculate" action; SX 3.5 has none (SR-k). Fix: drop it from SH 6.5.
  - SX 4.3.13 says the UI "turns [a fix] into an `IModuleAction`", MS 1.4's type, which SH 1.4 replaced with
    `ActionDescriptor` and `FixCommand`. Fix: SX uses SH's names.
  - MS 1.4 still says "The owner decided one modeless window per module"; SH and SX build on one window per module and
    workbook, which is D-S1 and not yet answered. SX 3.2 and 3.7 (one snapshot, undo stack and set of events per
    workbook window) and SH 7 depend on D-S1 A. Fix: MS 1.4 cites D-S1; SX 9.2 lists D-S1 as a prerequisite.
  - MS 8.1 has `StationX.Core.Tests` on `net8.0` only; SX 8.2 runs it on `net8.0` and on `net48` x86 and x64, which
    SX-R5 needs. Fix: MS adopts SX's targets.

### S8. Kill switch and shutdown: two disagreements, one exposed host-only call, and two claims with no mechanism

- **Axis:** consistency; feasibility; the owner's "guarded host".
- **Where:** MS 1.5, 5.1, 5.5, D5; SH 1.2, 1.4, 3.4, 3.6, 6.1, 13.
- **Evidence.**
  - SH 13: "the module host may disable it at the next start (its kill switch)". MS has no local automatic disable:
    the kill switch is a remote row (5.5), and D5 recommends against keeping a module off automatically.
  - MS 5.5: the shell closes the module's windows "without calling module code". SH 3.4's cleanup disposes "the
    content", which is the module's `IShellContent` and its views.
  - MS 5.1 gives each module's `Shutdown` "at most 1 s"; SH 3.6 says `Shutdown()` ends "in bounded time". Both are
    synchronous calls on Excel's UI thread; neither says how a call that does not return is bounded, and a wait with a
    timeout on that thread deadlocks against code that posts back to it.
  - SH 6.1 puts `CloseAll` and `Shutdown`, marked "host only", on `IShellHost`, and SH 1.4 makes `IShellHost` the very
    object a module receives as `IModuleHost.Shell`. Any module can then close every module's windows.
- **Fix.** One kill-switch story: the remote row only, as MS 5.5 and D5 say; delete SH 13's sentence. `CloseAll`
  disposes module content inside the shell's guard; correct MS 5.5's wording. Replace "bounded" with what can be
  built: measure and log any `Shutdown` that takes longer than 1 s, and keep waits out of module shutdown. Split
  `IShellHost` into a module-facing interface (`OpenOrActivate`) and a host-only one (`CloseAll`, `Shutdown`).

### S9. The crash sentinel will count power cuts and forced closes as module crashes

- **Axis:** completeness; feasibility of an exit trigger.
- **Where:** MS 5.4, D5, 7.3 (crash reports as a trigger for the separate add-in).
- **Evidence.** MS 5.4: the marker is written when the module becomes `Ready`, deleted only on a clean stop, and "A
  marker whose process is gone sets `ModuleStatus.CrashSuspected`". A power cut, a Task Manager kill, a restart for a
  Windows update and a crash in another add-in all leave such a marker, and once opened the module stays `Ready` for
  the whole session. SX 2.8 states the condition itself: "this machine loses power without warning".
- **Failure scenario.** After every power cut the next press shows the crash notice, and the `Module_CrashSuspected`
  telemetry that MS uses as a trigger for the separate add-in measures power cuts.
- **Fix.** Write the marker only while module code is running a call (the runtime already wraps each one), or keep a
  host-level session marker too and blame the module only when a module call was in flight. Name the event for what
  it detects ("unclean exit while StationX was open").

### S10. The shell's intake missed the two pull requests that decide its next stage

- **Axis:** process (design-the-experience stage 1: "List the open PRs, and the open studies, that touch its files or
  its decision").
- **Where:** SH 18.1, 18.4, 14; also 1.1 and 4.
- **Evidence.** SH 18.1 lists the open PRs as #33, #79, #80, #64, #58 and #52 and says of a design profile PR "no such
  PR is open". `gh pr list` shows #98 (the record-it profile, opened 2026-12-03 06:24 UTC) and #99 (the
  design-the-experience profile, opened 06:33 UTC) open; MS 0.3 lists #99 and SX 10.3 lists both. SH 18.4 then
  proposes "Building that profile is the next step", which #99 already does. #99 also says things SH contradicts or
  lacks: "a button is `FluentButton`" (S11); studies are recorded as one issue per surface in a plan milestone (its
  section 6, S18); its states add "a module switched off remotely while its window is open", "the first run, before
  setup has finished" and "offline, inside the licence's grace period and after it", none of which is in SH 18.3.
  SH 14 and 18.1 call `harness-study.md` "still in progress"; its status line says complete (2026-12-03), and its
  capture experiment (`harness-capture-test/`, `harness-study.md` 2.3) found that "a form created inside a PMv2
  context block is a PMv2 window (awareness 2) in that System-aware process" and that the WinForms
  `DpiAwareness = PerMonitorV2` key "did not change the thread or window awareness" there: evidence for SH 4.3 rule 1
  and against SH 4.2 option B that SH does not use (at 96 DPI only).
- **Fix.** Redo SH 18.1 against today's open PRs; withdraw 18.4's "build the profile" step in favour of #99; add #99's
  three platform states to 18.3; cite the harness experiment in SH 4.

### S11. Native-first: the shell proposes a new painted button that its own boundary and the pending profile rule out

- **Axis:** the owner's standing rule 1 (native-first).
- **Where:** SH 5.4 ("The button control"), 5.8; PR #99 section 3 and its review checks.
- **Evidence.** SH 5.4: "FluentButton itself is not reused as is ... The shell's button keeps the same idea, a `Button`
  subclass, painted from tokens at the window's DPI". SH 5.8: "Only these [are owner-drawn]: the sidebar items; badges;
  the tab text colours; the canvas. Everything else is a native control with tokens on the properties it exposes". #99:
  "WinForms controls are the base, customised to Supabase's values, never redrawn as Supabase's components ... a button
  is `FluentButton`", with the added review check "a native control redrawn to look like a Supabase component is a
  must fix, unless a gap row records why".
- **Fix.** Default to the shared `FluentButton` and fix its typed font and radius (`FluentButton.cs:41`, `:59`) and its
  scaling in place, as a shared-component change, or use `FlatStyle.System`. A new painted button, if wanted, is a
  departure for stage 3 with its picture.

### S12. Interface work is asked and scheduled ahead of the stages that gate it

- **Axis:** process (design-the-experience: "The owner chooses from the picture, not from a description"; stage 6:
  "Nothing is built before it").
- **Where:** SH 19 D-S6; SH 15 ("Order of work").
- **Evidence.** D-S6 asks the owner, in words, whether the drawings' tab strip is native or drawn by Xadd-in, citing
  D24's option B as "a recorded exception": a departure question, posed before a profile exists and without the
  side-by-side images stage 3 requires. SH 15's order of work puts "the window, regions, DPI and theme with fake
  content in the gallery" right after the spike, while its estimates "exclude ... the design-the-experience stages 2 to
  8"; nothing in the order places stages 2 to 6 (which need #99 and the gallery) before visual code that will merge.
- **Fix.** Withdraw D-S6 from section 19; it returns at stage 3 with its pictures. Split SH 15's order into non-visual
  work that may start after the spike (editing core, scene, transforms, threading, dispatcher) and visual work that
  waits for the profile, the gallery and stages 2 to 6, as SX 9.1 already does for StationX's own pieces.

### S13. An interface label names another product

- **Axis:** the owner's standing rule 3 (generic industry terms in code and interface).
- **Where:** SH 6.5, the Actions row.
- **Evidence.** "Export to AutoCAD shown disabled with its reason until phase 3". The concept page is the source, but
  the rule binds this design's interface.
- **Fix.** "Export to DXF" (a format, which is what SH 8.6 writes), or drop the action from the phase-1 illustration.

### S14. Four StationX decisions argue from the old workbooks

- **Axis:** the owner's rulings R5 ("do not take it into account in anything ... no parity goal, no findings about the
  old data") and R7 ("The design never depends on them").
- **Where:** SX 11 D3, D4, D5, D7.
- **Evidence.** D3's reason: "A cross-section is drawn looking toward increasing stations with the right side on the
  right, and the second sample workbook works that way"; `facts-geometry.md` 10.1, where the question comes from, gives
  only the drawing convention, so the workbook clause was added here. D4 describes option B as "the sign the sample
  workbooks show" and option A's risk as "users of the old workbooks see the opposite sign" (a parity concern). D5
  recommends the first templates because "Together they cover the shapes of both test bridges". D7 justifies a new
  loop role by "the first sample's SECA list ... continues with six points inside it that form no plausible loop" (a
  finding about the old data).
- **Fix.** Restate each reason from engineering need and published conventions; keep the samples only as test cases
  (R7). For D5 and D7 that means naming the deck types and the setting-out points engineers need, then checking that
  the samples can be typed, not the other way round.

### S15. Drawings, and printing them, are put in phase 1 without asking, against the decisions file's own wording

- **Axis:** the owner's rulings; simplicity (about 20 to 28 working days, estimate, ride on the answer).
- **Where:** `STATIONX-DECISIONS.md` lines 7-8; SX 9.3 SX-7, SX 9.4; SH 8 and 15 (drawing 12-17 d, of which printing
  2-3 d), SH 17 S7-S8.
- **Evidence.** The decisions file: "StationX is the first module ... bridge geometry (profile, axis, supports,
  sections, level comparison, points), later drawings and exports." The owner's window decision of the same day has a
  side pane "with tabs for the drawings" and a scene for "screen, print, later DXF", which can be read either way. SX
  9.4 lists exports and drawing edits as not in phase 1 but never cites "later drawings"; SH builds the full drawing
  host, printing included.
- **Fix.** Ask the owner one question (section 6, Q2). Until answered, plan the drawing host as its own piece behind
  the editing pieces, with printing separable.

### S16. Nobody adds the programme up, the shell has no pieces and no definition of done, and the first real result comes late

- **Axis:** completeness; simplicity.
- **Where:** SH 15 (one table, no pieces, no definition of done); MS 9.4 (piece 2: "about 3-4 days", no definition of
  done); SX 9.3 ("excluding the prerequisites X1 to X6"); MS 10 D8, D9.
- **Evidence, counted from the documents' own estimates:** module system 6.5-8.5 d (piece 1) + 3-4 d (piece 2) +
  2-3 d (S8, D8 recommends it in phase 1) + 2.5-3 d (D9 a, now); shell spike 10-11 d + shell 60-87 d; Excel spike 4-6 d
  plus about 1 d (`facts-excel.md` 7.2, via SX 12.2); gallery 5-7 d (`harness-study.md`, option d1); StationX 43-64.5 d.
  Total **about 137 to 195 working days for one developer (estimate)**, before the shell's own design stages, which
  nobody estimates, and before owner review time. The first StationX result the owner can see inside Excel is SX-5,
  which waits for the Excel spike, the first module piece and the shell's editing layer (SX 9.2 X3-X6): **about 50 to
  70 working days in (estimate)**. SH's 60-87 days are 18 work items with no piece boundaries, no definition of done
  and no "what the owner sees", against the review skill's rule to split before review at 1,000 changed lines.
- **Fix.** (a) One programme table across the three documents, with the critical path and the owner-visible point of
  each piece. (b) Cut the shell into pieces with a definition of done each, as SX 9.3 does; give MS piece 2 one.
  (c) A walking skeleton first: SX-1 to SX-3, then a Developer-build command that reads the eight tables once and writes
  the Report and Points sheets through the existing renderer, with no shell; real results from the sample bridges after
  about 15 to 22 days (estimate). (d) Defer what phase 1 does not use: the Office-theme signal source and resolver,
  which "has no visible effect until Oxygen's packs exist" (SH 9.2); `ShellScope.Application` (SH 3.1, 6.1), which has
  no phase-1 user; printing, pending Q2.

### S17. The first module piece's scope does not contain what its definition of done requires

- **Axis:** completeness; process.
- **Where:** MS 9.1, 9.2, 9.4, 8.1, 13.
- **Evidence.**
  - DoD 1 requires "G12 green", and G12 is "release step after publish" in "the release workflow" (8.1, 8.2); the
    scope list in 9.1 never mentions `.github/workflows/release.yml`.
  - DoD 2 requires every test project to pass, which includes the new `net48` WinForms `Modules.Tests` on hosted CI,
    the question of spike S2; 9.4 puts only "Spikes S1 and S3 inside the piece".
  - DoD 9: "One coherent commit for the piece", never sized against the review skill's rule ("Over 1,000 changed lines
    outside the tests and fixtures, split first"); the piece adds three projects, about a dozen host files, designer
    changes and guide edits.
  - MS never says who merges; SX 9.1 does ("before the owner merges").
- **Fix.** Add the `release.yml` step and S2 to 9.1 and 9.4; size the piece and plan its split (for example contract
  and runtime, then host wiring and ribbon) if it passes 1,000 lines; add "the owner merges" to the definition of done.

### S18. The plan and 26 owner questions have no home in the tracker, and decision ids collide

- **Axis:** process (record-it: "a plan and its progress | a milestone"; "Work is never recorded in a repository
  markdown file"); the owner's rule on asking.
- **Where:** MS 9-10, SH 15 and 19, SX 9 and 11.
- **Evidence.** None of the three says the plan becomes a milestone, its pieces and spikes issues, and each owner
  question an issue whose answer is recorded there; PR #99 section 6 spells exactly that out ("A plan is a milestone,
  for example 'StationX phase 1'. A surface's study is one issue in that plan's milestone, titled `Study: <surface>`").
  The questions number 26 (MS 11: D1-D6, D7a-c, D8, D9; SH 7; SX 8), and MS and SX both use bare D1 to D8: D1 is
  per-user enablement in MS and the tables' layout in SX; D6 is the schema upgrade in MS and the reach of R13 in SX.
  MS D6 and SX 2.8 decide the same upgrade behaviour, and SX treats it as settled.
- **Fix.** Prefix the ids by document (for example D-M1, D-S1, D-X1); once #98 and #99 have merged, open the
  milestone with one issue per piece, spike and question; ask the questions one at a time and record each answer on
  its issue; mark SX 2.8 as depending on MS D6.

### S19. The owner's real site coordinates go into the repository and into published mock-ups as a risk, not as a decision

- **Axis:** the owner's decisions (R7 allows the numbers "as test examples only"); privacy of the owner's clients.
- **Where:** SX 8.3, 8.4, 9.3 SX-6, 12.1 SX-R6; SH 1.1 (ruling 7 row: the bridges are "the real data for tests, the
  gallery and the mock-ups later").
- **Evidence, counted:** 48 of the 105 vector cases are the two bridges (`sample_bridge1.json` 35,
  `sample_bridge2.json` 13); between them they hold 300 numbers above 100,000, the bridges' projected grid coordinates
  (six-digit eastings, seven-digit northings). SX 8.3 moves the files into `tests/StationX.Core.Tests/vectors/`
  "unchanged"; SX 8.4's golden projects and SX-6's mock-ups "with the sample bridges' real data" carry the same values
  into fixtures and into images that #99's section 6 posts on GitHub issues. SX-R6 settles for "the owner knows before
  they are committed".
- **Fix.** Ask the owner one question (section 6, Q1), with a third option the designs do not offer: translate and
  rotate both bridges to a synthetic large origin before they enter the repository. SX 8.5's rigid-motion property
  already says every relation the tests check survives that.

## 3. Optional

### O1. Lowercase sub-namespaces named like common locals are shadowed by them (demonstrated)

- **Where:** SX 4.3 (`mbi.stationx.core.profile`, `.surface`, `.levels`, `.sections`, `.issues`, `.model`,
  `.placement`, `.alignment`, `.tables`), used qualified in the design's own signatures (`profile.Pvi`,
  `issues.SourceRef`); `LevelComparer.Compare(..., VerticalProfile profile, RoadSurface surface, ...)` (SX 4.3.8).
- **Demonstration.** Compiled with the in-box `csc.exe` (C# 5; C# 7.3 has the same simple-name rule): inside
  `namespace mbi.stationx.core.levels`, a method with a parameter named `profile` that writes
  `profile.VerticalCurveKind.Circular` fails with CS1061 ("'mbi.stationx.core.profile.VerticalProfile' does not
  contain a definition for 'VerticalCurveKind'"); the same line compiles once the parameter is renamed.
- **Fix.** Keep the owner's lowercase rule, but use few sub-namespaces with names nobody gives a local (or flatten the
  core to `mbi.stationx.core`), and add a code rule: import sub-namespaces with `using`, never qualify with a bare
  segment.

### O2. Guard G1b cannot see the start-up path it is named for

- **Where:** MS 8.2 G1b and 3.8.
- **Evidence.** G1b runs "the catalogue, the access policy and the button views" in a child domain of
  `Modules.Tests`, which links the host's pure files. Its own failing case, a reference to `ModuleContract.Major`
  added to `ModuleButtonView.From`, is caught earlier by the compiler (`UI.Tests` links `ModuleButtonView.cs` and does
  not reference `mbi.platform`) and by G1c. A real early load would come from `mbiXRibbon.cs` or the bootstrapper,
  which G1b never runs.
- **Fix.** Drop G1b and keep G1a (the in-Excel audit), G1c and spike S4, or keep it and say in its row what it cannot
  see.

### O3. "Failed lasts the session" is justified by a rule that covers only two of its eight reasons

- **Where:** MS 3.5.
- **Evidence.** The quoted reason, "If a previous request for the assembly failed, subsequent requests ... are failed
  immediately" (W14, "Step 2"), applies to assembly binds (`AssemblyMissing`, `AssemblyInvalid`). `InitializeFailed`
  can be transient (a locked settings file). The same page documents `<disableCachingBindingFailures>`.
- **Fix.** Keep the decision, state the reason per row, and consider one retry path for `InitializeFailed`.

### O4. A released switch row is not entirely invisible to installed builds

- **Where:** MS 4.4 ("Publishing a switch row therefore never disturbs a user on an older version").
- **Evidence.** Installed builds load every `IS_ACTIVE = 1` row (`RibbonControlService.cs:486-489`) and `LoadRegions`
  adds each row's region codes to the data-region drop-down (`RibbonControlService.cs:538-555`). A module row with a
  region code no data row uses would add an entry there.
- **Fix.** Harmless under D3 (a), which publishes no `IS_ACTIVE = 1` row; say so under D3 (b) and (c).

### O5. One wrong citation and two claims that say more than their lines

- SH 3.7 cites `IOleMessageFilter.cs` `:55` and `:77` for `_oldFilter`; at `b3a4b11` the field is `:54` and the
  `CoRegisterMessageFilter(..., out _oldFilter)` call is `:80` (`:55` is `_logger`, `:77` is the `_isRegistered`
  check).
- SX 2.8: "Xadd-in checks for updates every 7 days (`UpdateEnabled`, `UpdateInterval`, `mbiXaddin.csproj:41-43`)".
  Those lines are ClickOnce's interval; the add-in's own update lane runs at every online start (`facts-host.md` 4.1,
  step 6). The conclusion (colleagues converge on one build) holds more strongly than stated.
- MS 7.1 X10: "no install under `Paths.LocalRoot`, because the updater's purge deletes what matches
  (`UpdateService.cs:419-445`, `:447-465`)". Those lines delete registry keys whose names match; the purge
  (`:303-312`) deletes no file under `LocalRoot`. The rule may still be wise (one product, one folder), but not for the
  reason given.

### O6. A broken table in SH 18.2

A blank line between rows 33 and 34 ends the Markdown table, so rows 34 to 54 render as plain text. Delete the blank
line.

### O7. Two ways to write a station

SX's draft messages write stations as `1+200.000` (5.3, 7.4, 10.5), while the tables and the Report format them
`0.000` (2.5, 6.2). Pick one display rule at stage 2 and use it in tables, messages and the Report alike.

### O8. Asking rules

MS D9's recommended option folds four decisions into one (test the purge rules now, lift the RSA verifier now, hash
assets later, the signed envelope later), against the owner's rule "never several decisions folded into one". MS 10
does not say the questions go to the owner in Arabic (SH 19 and SX 11 do). Split D9; add the language line.

### O9. Capability plumbing ahead of any capability

- **Where:** MS 1.4, 6; SH 1.4 (row 5), 6.3 (`CapabilityId` on `ActionDescriptor` and `PaneTabDescriptor`).
- **Evidence.** The owner deferred tiers, every StationX capability is Free, and MS 6.5 says the gate "locks nothing".
  Yet the shell must ask `IModuleAccess` for every action and pane tab and re-render on `Changed`.
- **Fix.** Keep the policy function, the switch and the entry capability; add per-action and per-tab capability ids
  when the tier decision creates the first non-Free one.

### O10. MS's contract-growth rule contradicts its own first pieces

MS 5.6: "a minor version is additive only (new optional services through `TryGetService<T>`, new members only on new
interfaces ...)"; MS 9.1: `Settings`, `Workbooks`, `Background`, `Shell` and `Theme` "arrive with their pieces as
minor versions", that is, as new members of `IModuleHost`. MS itself says this is safe while every module ships with
the host. Write the rule as it will be applied (members are added to `IModuleHost` until the contract freezes at the
first module shipped outside the release train).

### O11. Two lists of StationX's sections and actions

SH 6.5, labelled an illustration "from the concept page", lists the sections Axis, Profile, Supports, Sections,
Checks and Results and a Calculate action; SX 10.1 proposes Project, Road axis, Bridge axis, Profile, Road surface,
Sections and Placements, then Checks, Levels and Points, and no Calculate. Mark SH 6.5 as superseded by SX 10.1 (both
remain proposals for stage 2) so the two lists cannot drift.

### O12. Spike S1 does not test the one reference shape that is new

MS 2.3's open build points speak of "SDK-style `net48` projects", but `mbi.stationx.core` targets `net48;net8.0`
(MS 2.1). A legacy VSTO csproj referencing a multi-targeted project depends on MSBuild picking the `net48` output, and
the ClickOnce manifest must then list that output (inference; not checked here). Add the multi-targeted core to S1's
pass criteria, so a failure surfaces in the spike rather than in the first release.

## 4. Examined and sound, and candidates dropped (the kill list)

Recorded so that nobody "fixes" these later (the review profile asks for both).

| # | What | Verdict and reason |
|---|---|---|
| K1 | `ThemeTokens.PackId` example `"supabase.light"` (SH 9.1) against standing rule 3 | **not an issue**: it is Oxygen's own pack name (`out/oxygen-design/OXYGEN-BLUEPRINT.md:1323`, `packs/supabase.light.tokens.json`), data rather than an identifier, and SH 9.1 forbids components to name a pack id, as the blueprint does (`:270`) |
| K2 | R14, the level difference | **sound** in all three: L-01 is Info "never an error" (SX 5.3), `LevelReading { NoDrawingValue, Matches, Differs }` "never pass or fail" (SX 4.3.8), the Report's "reading" column and summary counts, SH 1.1 and 7.6. SH 18.2 row 30 lists the badge's four states, but the concept draws "Differs" as `badge info` (`template.html:580`) and nothing maps it to "fail" |
| K3 | R13, both side fields kept | **sound**: T6 keeps Side and the signed dX; S-01 blocks the section and the points of the placements that use it, nothing else; dX = 0 agrees with either side; both fixes offered; a side pick never changes the signed value (SX 2.3, 3.4, 5.3) |
| K4 | Lowercase assembly and namespace names | **sound**: every new namespace in the three documents is lowercase (`mbi.platform.*`, `mbi.stationx.core.*`); host namespaces keep their existing `mbiXaddin.*` form |
| K5 | Native-first, apart from S11 | **sound**: Windows' frame, `ListView` with groups, `DataGridView`, `SplitContainer` and `TabControl`, `StatusStrip`, `ToolTip`; the owner-drawn list is short and reasoned (SH 5.8) |
| K6 | Built from scratch, apart from S14 | **sound**: no importer, no legacy layout, no parity goal, no N/S sides, no typed θ (SX 2.10) |
| K7 | Loading rules L1-L7 | **sound**: `spike-jit2/results.txt` shows exactly MS 0.4's table on x64 and x86 (instance field loads at class load; static field, unused signature and uncalled delegate do not); MS marks the Excel confirmation as spike S4 |
| K8 | The web claims MS relies on most | **accurate**: W16 Remarks ("can be set at design time, or at run time before the Ribbon is loaded. To display a RibbonTab, there must be at least one visible group"); W14 (the version-check note under "Initiating the Bind", the failed-bind cache under "Step 2"); SH 3.7's two Whitechapel quotes |
| K9 | The access policy | **sound**: "Free never locks" and "the switch never grants" mirror `DataIngestionService.cs:152-155` and `IngestionResult.cs:89` exactly |
| K10 | `EnableEvents` off during the result write (SX 3.6 step 5) against SH 7.2 ("never turns `EnableEvents` off") | **not an issue**: SH's rule is about input edits; SX limits the fast-write scope (`WorksheetRenderer.cs:58-63`) to one bounded write on StationX-owned sheets and says so |
| K11 | MS 4.2's shared toggle rule | **sound**: `OptionalTabRule` reproduces `mbiXRibbon.cs:1303-1313` and `:1024-1030` exactly, including the change guard and "a country tab is never activated" |
| K12 | SH 3.7: WinForms finds Office's component manager through the thread's COM message filter, "that .NET Framework 4.8 does the same is unverified" | **verified by this review**: the IL of `Application+ThreadContext.ComponentManager` in `System.Windows.Forms.dll` 4.0.0.0 (this machine's GAC) calls `CoRegisterMessageFilter`, `Marshal.GetObjectForIUnknown`, `IOleServiceProvider.QueryService` with SID `000C060B-0000-0000-C000-000000000046` and IID `{000C0601-0000-0000-C000-000000000046}`, then `ComponentManagerBroker.GetComponentManager`, and falls back to `new Application.ComponentManager()`. SH's option A (forward `QueryService` to the old filter) rests on real code; SH 3.7 may drop "(unverified)" for this sentence, and should note the cross-domain broker |
| K13 | `SheetChange` raised inside the window's own `Value2` write | **dropped**: SH 7.3's own-write guard is written for both orders |
| K14 | The header signature matching an unrelated table (SX 2.4, SR-g) | **dropped**: T-08 reports a copy beside a named table, and several candidates give one fix each; nothing is chosen silently |
| K15 | The updater's purge deleting module settings under `LocalRoot` | **dropped**: `UpdateService.cs:303-465` removes registry keys and the ClickOnce online cache only |
| K16 | SH Part B's Supabase candidates as a breach of "stop at intake" | **dropped**: every row is marked "candidate, pending the design profile" and no class is assigned; stage 2 must still derive each row through #99's source ranking |
| K17 | Activating sheets while writing | **dropped**: SH 3.3 and SX 3.6 forbid `Activate` and `Select` for StationX writes; SX 2.9 accepts activation only when the user creates a project |
| K18 | 32-bit memory | **dropped**: one back buffer per window (14.7 MB at 2560 x 1440), released while hidden; phase-1 scenes are small (SX 4.5); SH spike S7 measures an hour with three windows |

## 5. The citations checked

About 70 distinct ranges, opened with `git show b3a4b11:<path>`. **Correct as cited** unless marked.

- **MS:** `mbiXRibbon.Designer.cs:31-34`, `:48`, `:77`, `:194-196`, `:226-230`, `:343-347`, `:428-435`, `:437-441`,
  `:654-655`, `:736-737`; `mbiXRibbon.cs:125`, `:222-234`, `:262-263`, `:341-353`, `:457-458`, `:582-586`, `:729-745`,
  `:788-798`, `:818-824`, `:1016-1040`, `:1109-1129`, `:1296-1314`; `UI/Commands/AssetCommand.cs:94`, `:96`,
  `:98-104`, `:107`, `:123-124`, `:130-134`; `UI/Commands/RibbonControlService.cs:70-74`, `:486-489`, `:505-532`;
  `Core/Entities/RibbonControlEntity.cs:50-56`, `:95-110`, `:402-412`, `:470-476`, `:478-485`;
  `Core/Licensing/UserProfile.cs:35-41`; `Infrastructure/Services/Ingestion/IngestionResult.cs:89`;
  `Infrastructure/Services/Ingestion/DataIngestionService.cs:152-155`; `Core/Security/SecurityContext.cs:33-41`,
  `:43-58`, `:47`, `:60-66`, `:104-105`; `Core/AddinState.cs:246`, `:322`; `Infrastructure/Logging/LogSinks.cs:50`;
  `Core/UI/RibbonButtonView.cs:236`; `Core/Paths.cs:31-32`; `Infrastructure/Update/UpdateService.cs:303-312`
  (`:419-445` and `:447-465` say what MS says, but not the reason X10 draws from them: O5);
  `Infrastructure/UI/DialogHelper.cs:288-299`; `ThisAddIn.cs:250-251`, `:286-310`;
  `tests/Core.Tests/FakeAsyncGuardTests.cs:135-140`; `tests/Core.Tests/Core.Tests.csproj:43`;
  `Directory.Build.props:40-42`; `mbiXaddin.csproj:269-279`; `.github/workflows/ci.yml:56-77`;
  `tests/TESTING.md:9-33` and `:37-56` (opening lines).
- **SH:** `UI/TaskPane/Views/LogViewerPanel.cs:1603-1619`; `Infrastructure/UI/FluentDialog.cs:44-57`, `:55`,
  `:268-280`; `Infrastructure/UI/FluentButton.cs:41`, `:59`; `Infrastructure/UI/IOleMessageFilter.cs:39`, `:111-132`
  (**`:55` and `:77` wrong**: O5); `ThisAddIn.cs:255`, `:283-310`; `Bootstrap/Bootstrapper.cs:877-890`;
  `Infrastructure/UI/DialogHelper.cs:53-58`, `:283-299`; `Infrastructure/UI/DialogTheme.cs:33-43`, `:50`, `:52`,
  `:56-58`, `:61-62`, `:77-78`, `:89-101`, `:104-106`, `:117-120`; `ThisAddIn.Designer.cs:46`;
  `UI/TaskPane/TaskPaneManager.cs:5-18`; `Core/HashUtility.cs:24-33`; `Infrastructure/Engines/ExportEngine.cs:1313-1320`;
  `Infrastructure/Engines/WorksheetRenderer.cs:44-52`, `:459-470`; `Core/Utils/ExportNaming.cs:36-50`.
- **SX:** `Infrastructure/Engines/WorksheetRenderer.cs:44-48`, `:50-52`, `:58-63`, `:201-203`, `:228-230`, `:372-376`;
  `Infrastructure/Engines/ExportEngine.cs:909-994` (opening lines); `Core/Utils/ExportNaming.cs:36-50`;
  `Core/HashUtility.cs:24-33`; `Core/Validation/Validation.cs:32-45`; `Core/UI/CommandDialogCopy.cs:13-17`;
  `mbiXaddin.csproj:41-43` (the lines are right, the claim about cadence is not: O5); `tests/TESTING.md:9-11`,
  `:37-40`, `:76-80`; `tests/Core.Tests/Core.Tests.csproj:13`; the ribbon lines it shares with MS.
- **Record:** MS 0.3's account of #33, #79 and #80 (the same ribbon, state, boot and csproj files; #33 and #80 delete
  `Core/UI/BootPresentation.cs`) matches `gh pr view`. SX's account of #99 (Supabase at the pin, the gallery as the
  WinForms harness, studies as milestones and issues) matches `gh pr diff 99`.

## 6. Questions for the owner that this review adds

Each is one decision, recommended option first. They are proposals for the session that talks to the owner, to be
asked one at a time in Arabic.

**Q1. The two bridges' real coordinates: how do they enter the repository? (S19)**

- **A. Translated and rotated to a synthetic large origin before they are committed (recommended).** Every relation
  the tests check survives a rigid motion (SX 8.5 tests exactly that), the precision test still runs at grid size,
  and neither site can be located from the repository, its history or a mock-up image. The study's generator applies
  the motion, so expected values are recomputed, never edited by hand.
- B. As they are. The repository is private today, but the files stay in its history and the images on its issues.
- C. Kept out of the repository: run only on the owner's machine.

**Q2. Are the drawings part of phase 1? (S15)**

- **A. Yes, on screen (plan, longitudinal section, cross-section, as the window decision shows); printing and exports
  later (recommended).** It keeps the owner's window as designed and moves printing (about 2-3 days plus its spike,
  estimate) out of phase 1.
- B. Yes, on screen and printed.
- C. No: phase 1 ends with the tables, the checks and the result sheets; the drawing pane comes in phase 2 (about
  20-28 days less in phase 1, estimate).

D-S7 (where the Excel code lives) also needs asking again, with the cost M2 adds to option A.

