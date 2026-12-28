# How this project is tested

Two rules, both adopted after a pre-release audit found six shipped defects in code that had 1,005
passing tests. Neither is about coverage percentage; both are about whether a test can tell you
anything.

---

## 1. A test that does not fail does not work

Write the test first, **watch it fail, and keep the failure output**. Only then write the fix.

This is not ceremony. Two of the defects found in that audit were guarded by green tests:

- `Equal_sort_orders_fall_back_to_the_label` asserted that seventeen dated export views should sort
  alphabetically **by month name** — Apr 2024, Apr 2025, Dec 2016. It passed for as long as it existed,
  documenting nonsense as the specification.
- `Parse_JsonIgnoreProperty_IsNotMapped` fed the parser a sheet whose only column was ignored, and
  asserted it produced one blank row. That is precisely the degenerate case a captive portal exploits
  to overwrite the metadata cache with empty rows.

Both were written *after* the code, so both recorded **what it did** rather than **what it should do**.
Green made them look like guards while they were witnesses for the defence.

When a fix and its test are written together, the test cannot have been seen failing. Prove it anyway:

```bash
git stash push -q -- <the-production-file> && dotnet test --filter <TheTest> ; git stash pop -q
```

That is how the boot-timeout, telemetry, icon-identity and lock-leak guards in this suite were each
confirmed to be real. Twice it exposed a guard that was too narrow to catch its own defect — the
async scanner reported its own doc comment, and the telemetry scanner missed `PostDurable`.

---

## 2. Extract the decision, then test the decision

Six files hold ~6,500 lines and cannot be unit-tested at all: they touch COM, GDI+, SQLite and HTTP,
so they cannot be file-linked into a `net8` test project.

    IconService.cs · mbiXRibbon.cs · HttpClientService.cs
    Bootstrapper.cs · SyncManager.cs · LicenseService.cs

Every defect in the audit lived in one of them. The fix is not a coverage campaign — it is that **each
repair lifts its decision into a pure class first**, and tests that. Done during the audit:

| Extracted | Decides | Tested in |
|---|---|---|
| `IconIdentity` | when two requests are the same icon | `Icon.Tests` |
| `BoundedMonitor` | a lock that refuses instead of waiting | `SyncDb.Tests` |
| `FirstRunSetup` (was `BootPresentation`) | whether a start needs setup, what has arrived, when progress has stopped, and what the "Setup" group shows (issue #30) | `UI.Tests` |
| `TransferMeter` | the byte count the setup watchdog reads, through every way a body is read | `Network.Tests` |
| `AssetManifestPolicy` | when a manifest from disk may be installed | `UI.Tests` |
| `ConnectivityStatus` | *(moved to its own file so it could be linked)* | `UI.Tests` |
| `PurgeRules` | which registry entries the updater's purge deletes before a fresh install (U-1, #134); `UpdatePurgeWiringGuardTests` holds `UpdateService` to it | `Update.Tests`, `Sync.Tests` |
| `RsaSignatureVerifier`, `LicenseSignature` | whether an RSA signature over a text verifies against a PEM public key, and the licence's key and the text its signature covers (U-2, #135); `LicenseSignatureWiringGuardTests` holds `LicenseService` to them. `Licensing.Tests` runs on .NET Framework, 64-bit and 32-bit, as Excel does, and BouncyCastle makes its keys and signatures (#2012) | `Licensing.Tests`, `Sync.Tests` |
| `ModuleCatalog`, `ModuleStatus`, `ModuleAccessPolicy`, `StartupAudit` | what the host knows about each module without loading it, held consistent (G18) and with one owner per control (G4's pure half); a module's status in the state; who may press a module's button, where the switch never grants and Free never locks (G2, G3); which `mbi.` assemblies were loaded before any press asked for them (G1a's pure half). M1 part (b), design 2.2.1, 2.4.1, 2.4.2, 2.5.6 and 2.7 | `Core.Tests` |
| `ModuleButtonView` | what a module's group and button show, first match wins (G14, design 2.5.5, row 5 as #274 amends it), and that the switch never grants there either (G2); `PressBlocked`, the press's block, from the latch or the raw update flag (M1 b4, #636) | `UI.Tests` |
| `OptionalTabRule` | how a tab is shown or hidden: whether to leave it first, its new `Visible`, and whether to activate it after (G5's eight-row truth table, design 2.5.2); `SetTabShown` is its only caller | `UI.Tests` |
| `FirstRunSetupView.ShouldReduceTab` | which tabs the first-run setup hides: every one but the Module tab (G15, design 2.5.5) | `UI.Tests` |
| `ModuleRuntimeMap` | how `mbi.platform.modules` runtime states map onto host `ModuleRuntimeStatus`, each `ModuleFailureReason`'s lowercase code, and the per-session dialog deduplication key (G8, M1 part (b3), design 2.4.4, 2.5.6) | `Modules.Tests` |

Coverage then grows where there is real pain, and never blocks a release.

---

## 3. Guards for shapes a compiler cannot see

Three defects had no compiler diagnostic at all — one of them, an `async` method with no `await`, does
not even produce CS1998 here. Each is now a source-scanning test:

| Test | Rejects |
|---|---|
| `FakeAsyncGuardTests` | `async` with no `await`, in the add-in and in `platform/` and `modules/` — the body runs on the caller's thread and any timeout around it is inert |
| `TelemetryPayloadThreadTests` | a telemetry payload built at the call site, which evaluates it on the UI thread |
| `BootTimeoutGuardTests` | a boot timeout that is declared but never applied, or long enough to read as a hang |
| `ModuleCodeRuleGuardTests` (G13) | in `platform/` and `modules/`, which run inside Excel: a thread, pool work (`ThreadPool`, `Task.Run`, `Task.Factory.StartNew`) or threading timer of the module's own; an `async void` other than `ModuleGuard.Fire`, and an async lambda subscribed to an event; `Thread.Sleep` and the blocking waits (`.Wait`, `WaitAll`, `WaitAny`, `WaitOne`); `Environment.FailFast`; `unsafe`, `DllImport` and `extern` (design 2.9, 2.6.2, 2.6.3) |
| `StartupAuditWiringGuardTests` (G1a wiring) | a `FinalizeStartup` that stops calling `StartupAudit.Unexpected` with `AppDomain.CurrentDomain.GetAssemblies()` and `ModuleSession.ActivatedIds`, or stops logging an Error when unexpected `mbi.*` assemblies are loaded at start-up, or logs it anywhere but in the `if` that tests the audit's answer. Self-tested on planted text (M1 part (b3), design 2.4.1, 2.4.2, 2.9) |
| `PlatformBridgeFolderRuleGuardTests` (G1c) | any file under `mbiXaddin/` outside `PlatformBridge/` that names an `mbi.*` type or a type declared in `PlatformBridge/`, except `UI/Modules/ModuleSession.cs` calling `ModuleBridge`; `ThisAddIn.cs`, `Bootstrapper.cs` and `AddinServices.cs` may name neither. Also a public static member of `ModuleBridge` whose signature names an `mbi.*` type or a type declared under `platform/` or `PlatformBridge/` (rule L5). Self-tested on synthetic text (M1 part (b3), design 2.4.2 rule L5, 2.9) |
| `ModuleTabWiringGuardTests` (G4, G5, G15 wiring) | a host file other than the designer that names a module's own control (`ModuleCommand` reaches them through the catalogue), a `HasOwner` that stops asking `ModuleCatalog.OwnsControl`; a tab `Visible` written outside `SetTabShown`, a toggle handler or the region policy that bypasses the one helper; the first-run loop without `ShouldReduceTab`; module commands made apart from the others, drawn before the latch, a tab policy that ignores `OptionalTabRule`, and a `ModuleCommand` that drops one of its decisions (the Developer-build line, the Click attach, the press's block, the return before `OpenAsync`). Self-tested on planted text (M1 b4, #636) |
| `ThisAddInShutdownGuardTests` | a `ThisAddIn_Shutdown` that stops calling `ModuleSession.ShutdownIfActivated()` as its step 0, in its own `try` (#582, design 3.2.6) |
| `SqliteFunctionScanGuardTests` (#291) | a `System.Data.SQLite.dll.config` without `No_SQLiteFunctions` = `1` in appSettings, a csproj that stops shipping it as ClickOnce Content (`PublishState` Include), and a `[SQLiteFunction]` type anywhere under `mbiXaddin/`, `platform/` or `modules/`, which the setting would silently stop registering. Self-tested on planted files |
| `ThirdPartyNoticesTests` (#625) | a `THIRD-PARTY-NOTICES.txt` that is not what ships: a package (of `packages.config`, or of a module project the add-in references) with no section or one of another version, a section of a package that left, a notice whose text differs from its file in source, a licence cut short, and a csproj that stops shipping the file. The packages that ship no file of their own are listed there with the reason. Self-tested on planted files |
| `ModuleBridgeWiringGuardTests` (G1d) | a `ModuleSession` that opens a module without recording the press first, stops the modules when none was pressed or with a reason `ModuleActivations` did not decide, or calls `ModuleBridge` a third time; a `ModuleBridge` whose `OpenAsync` or `ShutdownAll` loses `NoInlining`, that builds an adapter without the start-up UI context or the service map, or publishes a status without the runtime's retry state; an adapter whose failure report logs under another source, or asks for the next dialog without the runtime's retry state. Self-tested on mutants of the real text (M1 part (b3), design 2.4.2 rules L5, L7, 2.6.2) |

A source scanner has one failure mode — matching nothing and passing forever — so each carries a test
that the scanner still recognises the shape it hunts. The async guard's widening also fails unless its
scan reads `ModuleGuard.cs` and a file under `modules/`. The guards that hold `platform/` and
`modules/`, here and below, read one list of those folders, `tests/Shared/ModuleCodeFolders.cs`,
linked into each test project, so they cannot hold different folders. G13 and the async guard also
read one account of how C# spells an async method's head, `tests/Shared/CSharpSource.cs`, so
`async static void` is found as `static async void` is.

The module projects under `platform/` and `modules/` have more guards of the same kind in `Modules.Tests`.
They read the built assemblies and the project files rather than the C# source:

| Test | Rejects |
|---|---|
| `DependencyRuleTests` (G7) | a module assembly that references what its row of the dependency table forbids (design 2.3.1): Office or VSTO, the add-in, a module assembly its row does not name, a package (one with a framework name, such as System.Memory, too), and a framework assembly outside the base library's and WinForms' lists of names (WPF's System.Xaml, System.Web). It catches a reference, and also interop types embedded in the assembly, which leave no reference behind |
| `ProjectRuleTests` (RK16) | a module project that compiles above C# 7.3. CI would build it at the newer level, but the release compiles the add-in at 7.3, so the new syntax would first fail in a release |
| `ProjectRuleTests` (G10) | a module project that does not map its version to `$(addinVersion)`, as a literal version does even while it equals today's number, and a module assembly whose assembly version or file version is not `addinVersion`, so one release would carry two numbers (design 2.3.1) |

None can pass by finding nothing. G7 fails when a project under those folders has no row; RK16 and
G10 fail unless they find the three projects of the first piece; G13 fails unless its scan reaches
`ModuleGuard.cs` and a file under `modules/`. Each also tests its own reader: the column of every kind
of reference, the embedded-type detector, how MSBuild reads `LangVersion` and `Version`, the search for a
`Directory.Build.targets` that overrides it, how the framework is read, both version attributes, and
every shape G13 hunts, next to code it must let through.

Two module guards, and the test of the guard that wraps a module's handlers, test behaviour rather
than shapes:

| Test | Rejects |
|---|---|
| `ModuleRuntimeTests` (G9) | a failure that gets out of the runtime, or that leaves a state or reason other than the failure table's (design 2.4.4). Every row of the table runs against fake modules loaded by name, and for each one the reporter hears of the failure once, under its operation and with the module's version once its identity was read; a healthy module in a second runtime still opens. A retry is pending only between a first `Initialize` failure and the press that retries, and the state listeners and the reporter already see it when they hear of the failure (#274) |
| `ModuleContractTests` (G10) | a compatibility rule other than the same major and a minor no newer than the host's (design 2.6.6), and operation names that change or collide |
| `ModuleGuardTests` | a handler's throw that gets out of `ModuleGuard.Run` or `ModuleGuard.Fire`, at once or after an await. `Fire` runs under a synchronisation context that keeps what escapes an `async void`, because xUnit's own context drops it in a test that returns a `Task` |

The module system ships through the release, which CI does not run, so the add-in's part in it is held on
every pull request instead (M1 part (b2)):

| Test | Rejects |
|---|---|
| `CoreRuleGuardTests` (StationX.Core.Tests, since SX-1) | an add-in project that names the module outside a project reference into `modules/stationx`: a linked source file, a binary reference or a copied DLL. Until part (b2) it rejected any mention of the module. Its self-test holds the reader to all three shapes, and to a project reference into another folder. Whether those references are copy-local is the next row's |
| `ModuleCatalogTests` (the add-in's references) | an add-in that does not reference the project of each catalogue assembly, of the platform and of the web window (#2674) through one project reference in the plain shape: an item of an `ItemGroup` directly under `<Project>`, under no condition, with no attribute but `Include`, at most one `Name`, `Project` and `Private` each, and `<Private>True</Private>`. It also rejects a project that sets `ProjectReference` defaults, or updates or removes a project reference. Every other shape is one MSBuild could build without the assembly in the Release output, or one the test cannot vouch for. The project is read as XML, and the self-test plants each shape: a reference in a comment, or given twice; a condition on its group, on it or on its `Private`; a reference in a `Choose` or a `Target`; `Private` missing, `False`, or given twice; `ReferenceOutputAssembly`, as an element or an attribute; `ItemDefinitionGroup` defaults; an `Update` and a `Remove`. It reads the add-in's own file, not the files that file imports. CI cannot build the add-in, so without this test such a reference would first show in a release, where G12 fails it. One more test holds WebView2 the same way: its two assemblies and its two loaders, each one item, under no condition, from the version `packages.config` lists |
| `G12Tests` | a G12 that passes a package it should fail, or fails one it should pass. It runs `tools/release-g12.ps1` with Windows PowerShell on publish outputs it builds: each catalogue assembly and the platform missing from the manifest or without a digest, one listed but not installed, an empty digest; the web window's seven files (#2674: its three assemblies, WebView2's two and its two loaders) missing or without a digest, each named, and passing at ten times their size, since they have no budget; each row a byte under 80 % of its budget, at 80 %, at its whole budget and a byte over, where the platform's row warns and passes and every other row fails (#2012); the package a byte either side of 12 % and of 15 % growth; no package; no manifest, and two. It compares the rows G12 reports with `ModuleCatalog`'s assemblies and budgets, and the platform's 0.75 MB (D-M9), so a row left out of the script or a total it does not add up fails it. It reads `release.yml`'s steps with their keys, quoted or not, and fails on a line it cannot read, or on a job besides `release`. Before G12 it allows only the nine steps it has weighed, each once: they check out, read and guard the version, restore, import the signing certificate, build, guard the build and package it, and none of them publishes. So a step added before G12 fails it until it is weighed, whatever its `if:` says, and G12 cannot run before the package is built. It also rejects a G12 step that gives the script other inputs, or that has any key but `name`, `shell` and `run`: an `if:` of its own would leave G12 out of dry runs or releases, and `continue-on-error:` would let a release publish past its failure. And it rejects any step after G12, but the two that clean up, whose `if:` calls a status function (`always()`, `success()`, `failure()` or `cancelled()`, in any letter case), which would run that step after G12 failed. The same check runs on 28 planted workflows, which between them break each rule once and reach each branch of the reader |

G12 itself is the release step that runs `tools/release-g12.ps1` once the package is built, in a dry run
and in a release alike: the publishing steps skip themselves in a dry run, and G12 has no condition of its
own. Every step that publishes runs after it, and its failure stops a release, since no step after it but
the two that clean up runs once a step has failed. It fails when an assembly of the catalogue or the platform is missing from the application manifest,
has no digest, or is over its budget (design 2.3.2, D-M9), and it warns at 80 %. The platform's size only warns, above
its budget too (the owner, #2012). The package may grow at
most 15 % over the 1.0.1.78 release zip (MS 2.5); M1 part (b2) reads that growth as the package's budget,
so it warns at 12 %, and the owner is asked to confirm that reading (#179). Its failing first run is a
release dry run without `mbi.stationx.ui` (design 2.9). None of these tests can pass by finding nothing:
each fails when the step, a row, a line or a reference it looks for is missing. `CoreRuleGuardTests` passes
on a project that names no module, and the references row fails that project.

---

## 4. Every external resource gets a failure test

Not every failure — one per **resource**, because the class is what recurs:

| Resource | Says no by | Covered in |
|---|---|---|
| Disk | storage refusing a write | `StorageWriteResultTests` |
| Lock | a monitor stranded by a throwing logger | `WriteSessionLockLeakTests` |
| Network | a captive portal answering with HTML | `TsvParserMarkupTests` |
| Excel/COM | rejecting a call while a cell is edited | `ExcelBusyRecognitionTests` |

The happy path was thoroughly covered before the audit. Every defect it found was on a branch that was
not.

---

## 5. Tests that open windows run on a hidden desktop

Gallery.Tests, Platform.Tests, RebarX.UI.Tests and Window.WebView.Tests open WinForms windows. On the interactive desktop, the one the
owner sees, every test of those projects fails at once with the reason, and none runs (#879, #1316;
`tests/Shared/HiddenDesktopFramework.cs`). The gallery's `--capture` and `--budget` exit 3 there. Run them on a
desktop of their own with `powershell -NoProfile -ExecutionPolicy Bypass -File docs/platform/pages/2026-12-18-window-audit/hidden-run.ps1
-Exe <full path of dotnet.exe> -Arguments "test tests/Platform.Tests ..."`, from the repository root: the program starts in
`-WorkingDirectory` (the caller's folder by default), and the script exits with its code (99 on a timeout, 1 if it never
started; #1330). A timeout, or the end of the script itself, ends every process the run started and no other (#1672); the
script's own test, `test_hidden_run.py` beside it, runs in CI when that folder changes. The tests' output does not reach
the console: add `--logger trx` to read it. A GitHub-hosted CI runner is let through. A new test project that
references WinForms declares the same framework in its csproj, or Gallery.Tests' `HiddenDesktopGuardTests` fails.
