# Review profile — mbiXaddin

The project's half of the `mbi-review` skill. The skill is the same file in every project and
carries the dimensions, the ranks, the gate and the budget. This carries what it cannot
know, and nothing else.

## 1. The rules document

`mbiXaddin/GUIDE/mbiXaddin — Conventions & Coding Rules.md` is the file that decides close
calls. It holds ten numbered rules, each with a ❌ DON'T, a ✅ DO, a *Why*, and a *Where
This Was Fixed* naming the files the rule was extracted from — so a reviewer can tell a
rule written from experience from one written from taste. Every rule also has an
**Exception** section; a finding that ignores it is wrong.

`mbiXaddin/GUIDE/[Guide] Claude.md` carries the owner's standing engineering preferences,
and they decide every recommendation's ranking: DRY matters and repetition is flagged
aggressively; well-tested code is non-negotiable and too many tests beats too few;
"engineered enough" — neither fragile nor prematurely abstract; more edge cases rather
than fewer; explicit over clever; never an empty `catch`; every comment in English.

**What DRY means here** is set out in `mbiXaddin/GUIDE/DRY.md`, and it is narrower than
"fewer repeated lines" — that reading is explicitly rejected. The test is:

> every important piece of knowledge has a clear single source of truth

so duplication is a finding only where removing it improves maintainability, consistency,
correctness, single-source-of-truth ownership, future change safety, or the risk of
implementation drift. Five copies of a shape that cannot drift is not a finding; one
value decided in two places is, even if each is a single line.

Neither GUIDE file is generated; both are edited directly.

## 2. The controls whose lines a reviewer opens

The architecture dimension says which of these it opened.

- **UI-thread affinity (Rule 1, Rule 9).** Every WinForms dialog, every `RibbonButton`
  property write and every status-bar write must happen on Excel's UI thread. Open the
  `await`s on the path and check what each resumes on: commands and state subscribers take
  `ConfigureAwait(true)` or omit it, background services take `false`. Rule 1's own concern
  is the opposite error — a subscriber to `AddinState.Changed` posting again when `Notify`
  has already marshalled, which queues the event twice.
- **`Application.StatusBar` has exactly one writer**, `StatusBarService`. A second writer
  anywhere is a finding on sight.
- **COM release (Rule 5).** An Excel COM object taken and not released in a `finally`
  leaves a ghost Excel process after the user closes the workbook.
- **Global exception handlers stay (Rule 6).** An unhandled exception on a UI thread, in a
  timer tick or in a fire-and-forget task is how Excel disables an add-in. Open any new
  timer, `async void`, or un-awaited task for this.
- **`volatile` on cross-thread `bool` flags (Rule 10).** A plain `bool _disposed` written
  by `Dispose` and read from a thread-pool thread is the rule's own ❌ example.
- **HTTP goes through `IHttpClientService` (Rule 3); SHA256 through `HashUtility`
  (Rule 2); paths are sanitised before logging (Rule 4).** Each exists because a bypass
  shipped once.
- **COM call retry belongs to `MessageFilter`**, registered once in `ThisAddIn_Startup`.
  It already retries a rejected call for up to 3 s with an escalating delay. A second
  retry layer around a COM call is duplicated knowledge *and* an unbounded wait on top of
  a bounded one.
- **`LogDebug` is not lost in the shipped build.** `LoggerService` captures Debug+ in both
  runtime modes and keeps the last 25 entries in a breadcrumb ring that rides along with
  error reports; only the local *file* log is filtered to errors in the user build. A
  finding of the form "logged at Debug, therefore invisible in production" is wrong.
  `System.Diagnostics.Debug.WriteLine` **is** compiled out of Release, and that one is
  genuinely lost.
- **An elapsed interval is measured with `Stopwatch`, never a wall clock.** The project has
  shipped this defect three times. A backwards clock step makes the gap negative, so every
  "is the window still open?" test says yes and the thing stays blocked until wall-clock
  time catches up. `DateTime.UtcNow` is not a fix — it survives DST but not an NTP step.
  `Environment.TickCount64` does not exist on .NET Framework 4.8.
- **The five ribbon commands must speak one vocabulary.** Dialog words come from
  `CommandDialogCopy`; the guards in `tests/Sync.Tests/DialogVocabularyGuardTests.cs` hold
  that, plus the click-throttle wiring and the single gate release.
- **Nothing on a user-reachable path may block the UI thread.** The owner's standing
  requirement is that no part of the code may freeze the user's machine.
  - On a path a ribbon click or a state-change notification can reach, these are
    forbidden: a lock, a `SynchronizationContext.Send`, or any synchronous I/O, COM or
    network call. The one exception is a call whose bound is named at the line and is
    short enough that a user does not notice.
  - An `async` method runs its body synchronously up to its first real await, and the
    caller's thread pays for that prefix. That is how a ribbon click came to sit in
    `Monitor.Enter` behind a system-proxy resolution.
  - #56 lists the paths that legitimately block, with their bounds.
  - Tell a freeze apart from a button that does nothing for a long time. In a freeze the
    UI thread is blocked, and that is never acceptable. In the other case the thread is
    free and the command is awaiting. They look the same to a user and need different
    fixes.
- **Confirm which build is running before trusting any symptom, and before concluding a
  fix worked.** On 2026-12-01, three symptom reports each came from a build that predated
  its own fix, so they could not be attributed.
  - Read the session's startup log line that names the build: commit, version and
    configuration (#57).
  - Compare it with the commit you expect.
  - Say in the verdict which build the observation came from. Where no such line exists,
    say the build is unknown.

## 3. The real scale the performance dimension judges against

This is a desktop add-in inside Excel: there is no server tier and no request rate. What
the slow paths are measured in:

- **Startup**, the dominant cost and the one with an open issue. The ribbon has shown
  unstyled buttons for about 4.8 s, and roughly 55 icons are rendered on every session.
  Re-count from a session log's boot phase timings and the icon prewarm line.
- **Boot stage bounds**, which are the budget the pipeline is written against: entitlement
  seed 10 s, registry prime 15 s, network probe 10 s, icon manifest 10 s, licence check
  30 s, cloud sync 50 s, reconnect 15 s. Re-read them from the constants at the top of
  `Bootstrap/Bootstrapper.cs`.
- **A click**, where the user is watching: an asset pass is about 400 ms and an unchanged
  metadata sync well under a second, which is why the shared click window is 3 s. A path
  that makes a click wait on a network timeout is a finding whatever its average.
- **Local data**, counted in SQLite tables rather than rows for ribbon purposes. Re-count
  with `GetDataTableCount` in `DataCommand`.
- **The test suite**, 1700-plus tests across ten projects in about two minutes on CI.

Memory matters more than throughput: Office may be 32-bit, so a path that loads a whole
file rather than streaming it is judged against that, not against available RAM.

## 4. Proving the environment, before any fan-out

- **The add-in project cannot be built by the dotnet CLI at all** — it fails MSB4019
  looking for the Office targets. Use Visual Studio's MSBuild, and
  **`/t:Compile`, never `/t:Build`**: a full build rewrites the add-in's registration in
  HKCU and can disturb an open Excel. Prove the change compiled by grepping the build
  output for `: error` and for a symbol the change itself added.
- **The test projects are separate and net8** (`SyncDb.Tests` is net48), and they reach
  the pure types by `<Compile Include="..\..\mbiXaddin\...">` links. A new file under
  `Core/` that a test needs must be added to **both** `mbiXaddin.csproj` and the test
  project — a missing link compiles cleanly and tests nothing.
- **Measured 2026-12-22:** `tests/Platform.Tests`, `tests/RebarX.UI.Tests` and `tests/Gallery.Tests` are SDK-style
  net48 projects that `dotnet test` builds and runs; the bullet above holds for the older projects that link `Core/`.
  Their window tests show forms, so they run on a desktop of their own:
  `docs/platform/pages/2026-12-18-window-audit/hidden-test.ps1 -Spec <project>::<filter>` prints `dotnet test`'s output.
  The same script is `mutants.py`'s `--cmd` (`... hidden-test.ps1 -Spec {test}`, each mutant's `test` being
  `<project>::<filter>`), so a UI mutant raises no window on the owner's screen.
- **`dotnet test` exits 0 when it discovers ZERO tests.** Never read the exit code alone.
  CI writes a TRX per project and fails on a zero total for exactly this reason; locally,
  require the printed count. This has happened here: an assembly failed to load, none of
  its 435 tests ran, and the command reported success.
- **What neither catches:** a running Excel still hosting the previously registered build.
  The add-in is loaded by Excel, so a compile proves the source is good and says nothing
  about what the open Excel is executing. Close Excel before a manual check.

## 5. The surfaces a cold read crosses

- **The add-in assembly and the test assemblies.** Anything that must be tested has to
  live in a file the test projects can link, which rules out any class holding a VSTO
  `RibbonButton`, an `Excel.Application`, or a WinForms `Form`. A change that puts a
  *decision* inside one of those files has crossed this surface and earns a cold read; the
  usual repair is to move the decision into a pure type under `Core/` and leave only
  dispatch behind.
- **The add-in and the Excel host.** COM, the UI thread, the message filter, the ribbon
  object model. A change that touches any of them crosses, and the duty it carries is that
  no test can follow it — the verdict must say what remains unverified and name the manual
  check.
- **The repository and the published release.** `release.yml` and the publish workflows,
  the signing certificate, and `version.json`, which is a mirror that has drifted from
  what was actually published before.

**Where a change's twin can hide:** `mbiXaddin/GUIDE/*.md` describes behaviour the code
also decides, so a rule changed in code has a twin in prose. `Icons/icons_map.json` names
ribbon controls that `RibbonContentBuilder` and `RibbonControlService` also name. A timeout
or window in `Bootstrap/Bootstrapper.cs` often has a partner constant in the service it
bounds. And the five command classes under `UI/Commands/` are each other's twins by
construction: a rule decided in one of them is usually decided in the other four.

## 6. The record

GitHub issues on `muhammadbayoumi/Xadd-in`, and the owner's standing rule is that **every
problem found is filed there as it is found** — a finding left in a session transcript is a
finding lost.

- Before a pass: `gh issue list --state open --limit 50`, and
  `gh issue list --search "<term>"` for the area under review. Several issues are
  deliberately long-lived trackers rather than single defects.
- Title conventions in use: `Study: …` for an open problem needing investigation,
  `Backlog: …` for accepted limitations, `Verify …` for a check the owner owes, and plain
  descriptive titles for defects.
- Filing an optional that survives a pass: `gh issue create --title … --body-file …`.
- **Step 0 also searches by what the diff touches:** each changed file's name and each changed or newly called method's
  name (`gh issue list --state open --search "LookCaption"`). #1099 named `TableView.LookCaption`'s disposed font; #1318
  made it run twice, its gate named no issue, and the owner saw red X headings the next day (mbi-skills#215).
- Record what was examined and found **sound**, not only what was wrong, and record
  candidates that were dropped with the reason. Both exist to stop the next reader
  "fixing" working code.
- A filed claim that turns out to be wrong is retracted in a **visible comment**, never by
  silently editing the body.

No tracker other than the repository, and no token beyond `gh`'s own.

## Also, because the tests dimension acts on it

- **Keyboard input is tested on a model of Excel's loop.** A window control that starts typing (Add, a new row, a cell
  editor, Tab) is tested with `NativeKeyRouteTests`' `PumpLikeExcel`: a posted click, posted keys, and an assertion on
  where the typed value lands. A test that calls the handler and reads `CurrentCell` passed a focus bug, the keys going to
  the Add button (#1357 fault 2, #1367; mbi-skills#216). The model is not Excel: the verdict names the owner's check in
  Excel, as for the ribbon below.
- **Nothing in this repository can click a ribbon button.** Every command class holds a
  VSTO `RibbonButton`, so a tests verdict covers the pure decisions and never the wiring
  or the user-visible behaviour. Say so in the verdict, and name the manual check.
- **The accepted substitute is a source-text guard** in `tests/Sync.Tests`, built on
  `SourceTextGuard`: `ReadScrubbed` blanks comments and string literals, `Dense` removes
  whitespace. Judge a guard on whether it holds what it claims. Two failure modes have
  both happened here:
  - it searches a **method name** where it means a signature, so `"Dispose"` matches a
    `timer.Dispose()` call and the guard passes or fails on unrelated text;
  - it searches the **whole file** for a token that appears in several methods, so two
    unrelated positions get compared — this produced a guard that failed on three files
    whose code was correct.

  Anchor on a full signature, and bound the search to the span that matters.
- **A guard is the weaker answer.** When a decision sits in a file no test compiles, the
  first-choice finding is *move the decision into a pure type*, not *add a guard*. That
  repair has been made four times here (`ClickThrottle`, `DialogRouting`, `BuzzPolicy`,
  `CommandDialogCopy`) and each time the guard that remained was narrower and honest about
  what it could not see.
