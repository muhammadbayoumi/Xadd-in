# Xadd-in host facts for the module system (StationX design study)

Status: COMPLETE (2026-12-01). Sections 0-9 written; written across two runs, the second continuing from section 6.

Scope: the facts about Xadd-in's host that a module system must fit, verified at Xadd-in commit `b3a4b11`
(`b3a4b11c83c82b5b8cb0dbdd03989548c0c28143`, "Delete mbiXaddin/_Archive/IdentityIntelligence directory"). HEAD of
`C:/Users/Muham/Desktop/mbi/Xadd-in` is that commit; the working tree differs only in `mbiXaddin/mbiXaddin.csproj`,
a local artefact that is ignored here (the `.csproj` is read from the commit with `git show b3a4b11:...`).

Citations: `path:line` is relative to the repository root at `b3a4b11`. Web sources are cited by URL and section.
"(unverified)" marks what could not be checked. Every effort figure is an estimate.

## Contents

0. Method and what was re-verified from the earlier study
1. The data-driven ribbon
2. The Repository tab and its toggle
3. Access and licensing
4. Start-up
5. Remote control and the asset channel
6. Error handling and logging conventions
7. Assembly loading
8. Rules in the guides that a new subsystem must follow
9. Open technical questions a spike must settle

## The facts that constrain the module system most (one screen)

1. **Rows never create controls.** A module's tab, groups and buttons must exist in the Ribbon Designer before the
   ribbon loads; data rows only fill or configure existing controls, and no data-driven action opens a window (1.2, 1.3, W4).
2. **No feature checks the plan today.** The only tier-aware UI is the "Update Table" lock; a module gate would be the
   first feature gate, client-side only, and must follow a tier that changes during the first ~30 s (1.4, 3.5-3.7).
3. **No kill switch, flag or remote configuration exists.** Sheet rows reach only bound buttons and data-driven menus;
   `isRequired` locks the whole ribbon; a new authoring sheet needs one rebuild (5.1, 8.10).
4. **One assembly, nothing loaded dynamically.** No `AssemblyResolve`, no `Assembly.Load*`, one `.dll.config` owned by
   the host (7.1, 7.2).
5. **"Not loaded at start-up" has a precise meaning.** Measured: an assembly loads when a method that names one of its
   types is JIT-compiled, even if that line never runs; a registration `AddSingleton<IFoo, Foo>()` in a start-up method
   is enough (7.3). A loaded assembly cannot be unloaded on its own; it stays until Excel closes (W1, W3).
6. **Start-up is already busy.** Most of the DI container is built before the first click, on the UI thread
   (4.2); the guide's budgets are 50 ms / 200 ms for the UI-thread phases (4.3, 8.2).
7. **Failure is shared.** Module code runs in Xadd-in's domain; an exception escaping on a background thread ends Excel,
   whatever the global handler's comment says (6.1, W1, W5, W8). No `Application.ThreadException` handler exists (6.1).
8. **The window has no precedent.** The only top-level window is the Developer-only log viewer, opened with no owner,
   no guard and no size memory; `DialogHelper.GetExcelOwner()` already wraps Excel's handle (6.4).
9. **Two guide rules pull against lazy modules.** "Register every new service in `AddinServices.Initialize`" and
   "`AddinServices.Get<>()` only in the ribbon and static helpers" (8.10).
10. **Several guides are older than the code.** `[GUIDE] RibbonContentBuilder.md`, Conventions Rule 8, the action names
    in the RibbonControlService guide and `Bugs.md`, and the log and database paths (6.6, 8.9).

## 0. Method and what was re-verified from the earlier study

Read first, then re-checked line by line against the code at `b3a4b11` (not trusted):
`out/geometry-app-study/facts-plugin-loading.md`, `facts-delivery.md`, `judge.md`, `proposal-A.md`. Where a line number
from those files still holds it is cited again here; where it moved or was wrong, this file says so.

Guides read in full, in the order the task gave: `mbiXaddin/GUIDE/[Guide] Claude.md`, `mbiXaddin — Startup Lifecycle
Guide.md`, `mbiXaddin — AddinState & Notify Pattern Guide.md`, `[GUIDE] RibbonContentBuilder.md`, `[GUIDE] ETL &
Data-Driven System (Dual-Perspective).md`, `[GUIDE] Log.md`; then the other guides named in section 8.

Code read for this file (all under `mbiXaddin/`): `ThisAddIn.cs`, `mbiXRibbon.cs`, `mbiXRibbon.Designer.cs`,
`Bootstrap/Bootstrapper.cs`, `Bootstrap/AddinServices.cs`, `Core/AddinState.cs`, `Core/BootLane.cs`,
`Core/UI/BootPresentation.cs`, `Core/UI/RequiredUpdateLock.cs`, `UI/Commands/ActionRouter.cs`,
`UI/Commands/RibbonControlService.cs`, `UI/Commands/RibbonContentBuilder.cs`, `Core/Entities/RibbonControlEntity.cs`,
`Core/Security/SecurityContext.cs`, `Core/Licensing/*.cs`, `Infrastructure/Security/LicenseService.cs`,
`Infrastructure/Services/Sync/SyncPolicies.cs`, `Core/Assets/Assets.cs`, `Infrastructure/Assets/AssetService.cs`,
`Core/endpoints.json`, `Core/EndpointCatalog.cs`, `Infrastructure/Logging/*.cs`, `Core/Logging/*.cs`,
`Infrastructure/UI/DialogHelper.cs`, `UI/TaskPane/*.cs`, `mbiXaddin.csproj` (from the commit), `packages.config`,
`Properties/AssemblyInfo.cs`, and the repository root files `Directory.Build.props`, `plans.json`, `version.json`.
Added in the second run (sections 6-9): `Core/Paths.cs`, `Core/Identity.cs`, `Core/PiiScrubber.cs`,
`Core/UI/CommandDialogCopy.cs`, `Core/UI/RibbonButtonView.cs`, `Core/UI/ClickThrottle.cs`,
`Infrastructure/Telemetry/TelemetryService.cs`, `Infrastructure/UI/StatusBarService.cs`, `Infrastructure/UI/FluentDialog.cs`,
`Infrastructure/UI/ModernDialog.cs`, `UI/TaskPane/Views/LogViewerPanel.cs`, `Infrastructure/Update/UpdateService.cs` (purge),
`Project_Map.md`, `Properties/Settings.settings`, `tests/Core.Tests/Core.Tests.csproj`, `tests/UI.Tests/UI.Tests.csproj`,
and every remaining guide in `mbiXaddin/GUIDE/` (outlined, with the rule-bearing sections read).
Searches were run with `git grep <pattern> b3a4b11`, so every hit is at the commit, not in the working tree.

Outside the repository (read only): the local Debug build output `Xadd-in/mbiXaddin/bin/Debug/` (2026-11-29; artefact,
not the commit), the `HKCU\Software\Microsoft\Office\Excel\Addins` registration, the add-in's own logs under
`%LOCALAPPDATA%\MBI\mbiXaddin\Logs\`, and the Windows Application event log. Fifteen Microsoft pages were read on
2026-12-01 (list W1-W15 in 7.4). One experiment was run: `out/stationx-design/spike-jit/` (when the CLR loads a referenced
assembly; 7.3).

Re-verification ledger (claims of the earlier study, checked again at `b3a4b11`):

| Earlier claim | Where | Result |
|---|---|---|
| `CanOpenTable` is the live table rule (`SecurityContext.cs:187-191`) | judge.md A10; facts-plugin-loading.md | Same rule shape, but the method has no production caller; the live gate is the pinned `RunEntitlement.Allows` (3.3) |
| The ribbon can be declared in advance and shown or hidden at run time; boot reveal, lock and ownership handled | judge.md A3 | Confirmed, with two interactions a module group must handle (1.4, consequences 2-3) |
| A remove-only kill switch as one sheet row; the loader keeps only `IS_ACTIVE = 1` rows | judge.md A7 | Confirmed (`RibbonControlService.cs:488-489`); such a row reaches only bound buttons and data-driven menus, not a group or tab (5.1) |
| `grpConsole` is Developer-only through a build-time constant | judge.md A8 | Confirmed (`mbiXRibbon.cs:116-125`; `LogSinks.cs:47`) |
| A locked item with a teaser is house style | judge.md A9 | Confirmed (`RibbonContentBuilder.cs:372-386`) |
| Shared fate: a crash in built-in code can disable all of Xadd-in | judge.md A11 | Confirmed (W1, W5); also, the global handler cannot stop the process from terminating (6.1, W8), which the earlier study did not state |
| `ITaskPaneManager` exposes only Show, Toggle, Hide, Attach | judge.md A6 | Confirmed (`UI/TaskPane/TaskPaneManager.cs:36-43`); moot for StationX, which uses no task pane |
| `mbiXaddin.dll` is 1,335,296 bytes (Debug) | judge.md A12 | Same size in today's Debug output (artefact of 2026-11-29) |
| The build emits `mbiXaddin.dll.config` with one redirect | facts-plugin-loading.md S25 | Confirmed (artefact; 7.1) |
| Asset channel: no hash, size or signature; trust root is GitHub write access | facts-plugin-loading.md 1.2 | Confirmed (5.2) |
| "An assembly is loaded only when required" | judge.md A4 | Confirmed (W15) and made precise by measurement (7.3) |
| Nothing in Xadd-in loads assemblies at run time | judge.md A1; facts-delivery.md 2.2 | Confirmed (7.2) |

## 1. The data-driven ribbon

### 1.1 Where the rows come from

| Fact | Evidence |
|---|---|
| The rows are authored in the owner's Google Sheet tab `SYS_RIBBON_CONTROLS` and mirrored into SQLite as `_SYS_RIBBON_CONTROLS` (leading underscore); the guide lists it as an active authoring table whose `ACTION_CLASS` decides node behaviour | `mbiXaddin/GUIDE/[GUIDE] ETL & Data-Driven System (Dual-Perspective).md:20-22`, `:33` |
| Columns of a row: `ITEM_KEY`, `CONTROL_KEY` (default `mnuDynamic`), `PARENT_KEY`, `ORDER`, `REGION` (default `GLOBAL`), `ACTION_CLASS` (default `Export`), `MENU_LAYOUT`, `ACTION_TAG`, `LABEL`, `SCREEN_TIP`, `SUPER_TIP`, `ICON`, `IS_ACTIVE` (default true). There is **no tier column and no visibility column** | `mbiXaddin/Core/Entities/RibbonControlEntity.cs:92-93`, `:109-110`, `:123-132`, `:148-149`, `:176-177`, `:197-198`, `:216-217`, `:229-253`, `:265-266` (the column list in the header, `:50-56`, omits `MENU_LAYOUT`) |
| `CONTROL_KEY` must equal the `Name` of a control that already exists in the Ribbon Designer (case-insensitive) | `RibbonControlEntity.cs:95-110` |
| The ribbon service loads only active rows, once, and caches them: `SELECT * FROM [_SYS_RIBBON_CONTROLS] WHERE IS_ACTIVE = 1 ORDER BY [ORDER];`. A column the hand-written parser does not list is dropped | `mbiXaddin/UI/Commands/RibbonControlService.cs:466-503`, `:505-531` (warning comment `:523-524`) |
| The cache is cleared and the ribbon re-read whenever the metadata registry is rebuilt (after an online sync or the offline cache prime); the rebuild event arrives on a background thread and is posted to the UI thread | `mbiXaddin/mbiXRibbon.cs:586`, `:670-677`, `:683-727`; `RibbonControlService.cs:428-436` |
| The registry is primed from SQLite at boot (Stage 0, bounded at 15 s, on the thread pool), before any network stage, so data-driven menus work offline on cached rows | `mbiXaddin/Bootstrap/Bootstrapper.cs:33`, `:244-284` |
| One ribbon property is read even earlier, at phase 0: `CreateRibbonObjects` opens SQLite read-only to decide which menus get `ItemSize = Large` ("Tiles"), because `ItemSize` is frozen before `Load` | `mbiXaddin/ThisAddIn.cs:19-85`, `:164-212` |

### 1.2 How rows become controls (rows never create a control)

| Binding | How | Evidence |
|---|---|---|
| Menus | 21 designer menus have `ItemsLoading` wired to the one shared handler `mnuDynamic_ItemsLoading`, which calls `FillMenu(menu, menu.Name)` | `mbiXaddin/mbiXRibbon.Designer.cs:147`, `:156`, `:165`, `:251`, `:270`, `:277`, `:290`, `:321`, `:450`, `:465`, `:480`, `:497`, `:510`, `:525`, `:540`, `:555`, `:570`, `:585`, `:601`, `:610`, `:625`; `mbiXRibbon.cs:1085-1101` |
| `FillMenu` | Clears the menu, keeps rows with `IS_ACTIVE` and `CONTROL_KEY == menu.Name`, filters by region, then dispatches each top-level row by `ACTION_CLASS`: a sole `Library` / `ExportTree` / `ViewList` row is drawn flat into the control; `Menu` rows become sub-menus; anything else becomes a button. No rows gives a disabled "No items configured." item. It runs on the UI thread inside Office's callback and logs a Warning above 150 ms | `RibbonControlService.cs:158-314` (filters `:182-202`, dispatch `:219-287`, timing `:70-74`, `:300-313`) |
| Menu-producing classes | `Menu`, `Library`, `ExportTree`, `ViewList`: read when the menu is built, never routed on click | `RibbonControlEntity.cs:337`; `mbiXaddin/UI/Commands/ActionRouter.cs:150-153` |
| In-menu buttons | `BuildButton` writes `Tag = "{ACTION_CLASS}\|{ACTION_TAG}"` and attaches `OnDynamicButtonClick` | `RibbonControlService.cs:907-930` |
| Single buttons | Only buttons registered by `BindButton` take rows; the list is hard-coded in the ribbon: `btnDiesel`, `btnLiquidBitumen`. A bound button with no active row, or no row for the current region (nor `GLOBAL`), is disabled; a match writes label, tips, icon, `Tag` and `Enabled = true` | `mbiXRibbon.cs:257-263`; `RibbonControlService.cs:329-367`, `:1136-1215` |
| Region | `REGION` is `GLOBAL` or ISO codes; the region `ALL` shows every row | `RibbonControlEntity.cs:402-412` |

### 1.3 How a press is routed

| Step | Evidence |
|---|---|
| A data-driven button's click parses its `Tag` and calls `IActionRouter.Execute(actionClass, actionTag)`; an empty tag shows "No action configured for this button." | `RibbonControlService.cs:1369-1399` |
| `ActionRouter` is a DI singleton with constructor dependencies (export engine, download engine, state, logger, registry, sync manager) | `ActionRouter.cs:38-61`, `:63-95`; `mbiXaddin/Bootstrap/AddinServices.cs:109` |
| Readiness gate: every `Execute` is dropped, with a Warning, until the metadata registry has rows (`_registry.Count > 0`). It deliberately does not wait for `BootStatus.Ready` (the comment quotes measured boots of 14.3 s and 35.6 s) | `ActionRouter.cs:15-31`, `:104-117`, `:230-244` |
| The only clickable actions are `Download`, `Stream`, `Export`, `UpdateTable` (case-insensitive). Anything else logs a Warning and shows an "Unknown Action" dialog that lists both vocabularies | `ActionRouter.cs:97-102`, `:129-168` |
| Each action runs fire-and-forget (`_ = ExecuteXAsync(key)`) inside `using (_state.BeginUserAction())`, with its own `try/catch` that logs and (except Download) shows a `DialogHelper` error | `ActionRouter.cs:131-145`, `:250-289`, `:388-417`, `:428-454` |
| Library leaves, export-tree nodes and view lists route through their own builders, then into the same router (`ExecuteExportFilteredAsync`, or `Execute("Export", "ENTITY\|VIEW")`) | `mbiXaddin/UI/Commands/LibraryMenuBuilder.cs:390-391`; `RibbonControlService.cs:938-967`; `ActionRouter.cs:355-386` |
| Designer-declared buttons do not use the router: their click handlers call a command through `SafeExecuteAsync` (telemetry, `LogError`, optional dialog) or open a task-pane view directly | `mbiXRibbon.cs:1107-1166`, `:1235-1250`, `:1290-1294`, `:1316-1319` |
| There is **no data-driven action that opens a view, a pane or a window**. The entity comments and the validation message still list `ExportEntity`, `DownloadService` and `OpenView`, which the router does not accept (stale documentation; the code wins) | `RibbonControlEntity.cs:155-177`, `:470-476`, `:632`; `ActionRouter.cs:102`, `:124-128` |

### 1.4 How a control is enabled, hidden or locked, and who owns its state

Hidden:
- Designer `Visible = false` on the three optional tabs (`tabRepository`, `tabEgypt`, `tabGCC`): `mbiXRibbon.Designer.cs:435`, `:635`, `:648`.
- `grpConsole` is shown only in a Developer build (`LogMode.Current == RuntimeMode.Developer`): `mbiXRibbon.cs:116-125`.
- The country tabs follow the selected region, change-guarded, leaving a tab before hiding it: `mbiXRibbon.cs:992-1040`.
- First-run boot presentation: when no local icon manifest exists, every visible group of every tab is hidden except the icon button's group, and all of them are set back to `Visible = true` on a terminal icon state or after a 30 s backstop timer: `mbiXRibbon.cs:318-388`, `:425-467`; `mbiXaddin/Core/UI/BootPresentation.cs:38`, `:66`, `:76-78`. It walks groups, not tabs, and skips a group that is already hidden (`mbiXRibbon.cs:341-353`).
- A data row with `IS_ACTIVE = 0` is absent from its menu, and a bound button without an active row is disabled: `RibbonControlService.cs:182-185`, `:1143-1156`.

Enabled:
- Each command button's `Enabled` is owned by its command, built in `InitializeCommands` from the designer control and subscribed to `IAddinState.Changed` before the ribbon subscribes: `mbiXRibbon.cs:220-264`; example `mbiXaddin/UI/Commands/AssetCommand.cs:81-105`, `:324-367`.
- Each button gates on its own boot lane, never on the global boot flag (`IsBusy` is "for GLOBAL indicators only"): `mbiXaddin/Core/AddinState.cs:301-355`; `mbiXaddin/GUIDE/mbiXaddin — AddinState & Notify Pattern Guide.md:377-387`.
- A required update hard-locks the ribbon. A latch (`RequiredUpdateLock`, released only by `UpToDate`) drives a sweep that disables every enabled top-level item of every group of every tab (hidden tabs included) except `btnCheckUpdates`, and records them. On release it re-enables only the recorded controls that are not in the explicit `HasOwner` list and leaves owned controls to their owners: `mbiXaddin/Core/UI/RequiredUpdateLock.cs:8-25`, `:50-56`; `mbiXRibbon.cs:729-745`, `:772-831`. The sweep walks `group.Items` only, so it does not reach items nested inside menus or split buttons (`mbiXRibbon.cs:790-798`).
- `RefreshDynamicRibbon` re-asserts the lock after a rebind, because `RebindAllButtons` writes `Enabled` with no knowledge of the lock: `mbiXRibbon.cs:705-717`.

Locked (plan): the only tier-aware ribbon UI is the "Update Table" menu. It marks a table above the user's tier with a lock, and a click opens the render-time teaser: `mbiXaddin/UI/Commands/RibbonContentBuilder.cs:372-386`; `mbiXRibbon.cs:1265-1280`. No command, button, view or `SYS_RIBBON_CONTROLS` row checks the tier. A search for `GetCurrentTier()` and `.Verification` outside the kernel finds only the ingestion, sync and export data path, the Bootstrapper's ingestion re-check and that menu fill (`git grep` at `b3a4b11`: `ExportEngine.cs:1188`, `:1231`; `DataIngestionService.cs:1283`; `IngestionResult.cs:86`; `SyncManager.cs:290`, `:293`, `:300`, `:432`, `:504`; `LicenseService.cs:427`, `:490`; `Bootstrapper.cs:409`; `mbiXRibbon.cs:1278`).

Owner of each control's state today:

| Control(s) | Owner of `Enabled` / content | Evidence |
|---|---|---|
| `btnSubscription`, `splitbtnData`, `btnCheckUpdates`, `btnSyncIcons`, `btnSyncAssets` | Their commands (`SubscriptionCommand`, `DataCommand`, `UpdateCommand`, `IconCommand`, `AssetCommand`), through pure "button view" decisions | `mbiXRibbon.cs:220-238`, `:755-764` |
| `mnuNotifications` | `NotificationPresenter`, which reads the same lock latch | `mbiXRibbon.cs:588-600` |
| `btnDiesel`, `btnLiquidBitumen` | `RibbonControlService.BindButton` / `RebindAllButtons` | `mbiXRibbon.cs:257-263`, `:766-770` |
| The items of the 21 data-driven menus | `RibbonControlService.FillMenu`, rebuilt on every open | `RibbonControlService.cs:158-167` |
| Visibility of `tabEgypt`, `tabGCC` | `ApplyRegionTabPolicy` | `mbiXRibbon.cs:1016-1040` |
| Visibility of `tabRepository` | `tglShowTabRepository_Click` | `mbiXRibbon.cs:1296-1314` |
| Visibility of `grpConsole` | `mbiXRibbon_Load` | `mbiXRibbon.cs:125` |
| Group visibility during a first run | The boot presentation (hide, then restore) | `mbiXRibbon.cs:318-467` |
| `Enabled` of every other control | Nobody, except the required-update sweep, which disables and blind-restores it | `mbiXRibbon.cs:788-831` |
| Icons | `IconService` bulk audit by `ControlName` from `Icons/icons_map.json`, unless a data row claims the icon (`SetIconOwnedByData`) | `RibbonControlService.cs:1342-1353`; `Icons/icons_map.json:144-147` |

Consequences for a module group (facts, not design):
1. A module's tab, groups and controls must be declared in the designer before the ribbon loads; rows can only fill or configure existing controls (`RibbonControlEntity.cs:95-110`). Microsoft says the same for the ribbon object model (section 7.4, source W4).
2. A module control whose `Enabled` is decided by the module (per-user enablement, plan) must be in `HasOwner`, or the release of a required-update lock force-enables it (`mbiXRibbon.cs:819-824`).
3. A module group hidden by policy before the boot presentation runs is skipped by it, but one hidden by policy while the presentation is active is re-shown by the restore (`mbiXRibbon.cs:350-352`, `:457-458`). The policy has to be re-applied after `RestoreTheReducedRibbon`, or the presentation has to skip the Module tab.
4. A per-user switch read from `_SYS_RIBBON_CONTROLS` cannot see `IS_ACTIVE = 0` rows through `RibbonControlService`, because they are filtered out at load; a three-state "on / off / no row" must query the table itself (`RibbonControlService.cs:488-489`; the earlier study's judge.md row A7 says the same).

## 2. The Repository tab and its toggle

| Fact | Evidence |
|---|---|
| The toggle is a `RibbonToggleButton` named `tglShowTabRepository`, label "Repository", the third item of `group1` (label "Profile") on `tabRateX`. No initial `Checked` value is set, so it starts unpressed | `mbiXRibbon.Designer.cs:48`, `:192-198`, `:226-230` |
| The tab is `tabRepository`, label "Repository", groups `group8` and `grpCodesLibrary`, placed before Office's Insert tab, `Visible = false` in the designer | `mbiXRibbon.Designer.cs:77`, `:428-435`, `:655` |
| The exact handler | `mbiXRibbon.cs:1296-1314` |
| Leaving before hiding: `if (!btn.Checked && this.tabRepository.Visible) ActivateTabSafely(this.tabRateX);` then `this.tabRepository.Visible = btn.Checked;` | `mbiXRibbon.cs:1301-1306` |
| Activating when shown: `if (btn.Checked) ActivateTabSafely(this.tabRepository);` | `mbiXRibbon.cs:1308-1313` |
| `ActivateTabSafely` activates by the tab's own `Name`, null-guards `RibbonUI` (null on the deferred-init path, up to about 30 s after load) and logs a failure at Warning, because Debug is stripped from the shipped log | `mbiXRibbon.cs:1042-1065`; deferred init `:935-983` |
| The same "leave before hiding" rule is written a second time, inline, in the country-tab policy | `mbiXRibbon.cs:1024-1026` |
| Nothing is persisted. No setting, registry value or table stores the toggle or the tab state, so both reset to the designer defaults at every Excel start. A search for the two control names finds only the designer, the handler, an icon binding and documents; the only `Settings`/registry users in the add-in are the fingerprint and the updater | `git grep "tglShowTabRepository\|tabRepository" b3a4b11`; `git grep "Settings.Default\|Registry.CurrentUser\|RegistryKey" b3a4b11 -- 'mbiXaddin/*.cs'` (hits only in `DeviceFingerprintService.cs:190` and `UpdateService.cs:383`, `:404`, `:419`, `:451`, `:566`) |
| The toggle's icon comes from the icon manifest by control name | `Icons/icons_map.json:144-147` |
| The toggle is not in `HasOwner`, so a required update disables it and the release re-enables it. The tab's visibility is untouched by the lock and by the boot presentation, which walk groups and items, not tabs | `mbiXRibbon.cs:738-745`, `:788-831`, `:341-353` |
| The design-system audit classifies the toggle as Office-native | `docs/design-system/MBIXADDIN_UI_AUDIT.md:423` |

What a second tab with the same behaviour needs, so that one helper serves both (facts that constrain the helper):
- The handler hard-codes `this.tabRepository` and casts `sender`; the only shared part today is `ActivateTabSafely`. A helper that takes `(RibbonToggleButton toggle, RibbonTab tab)` and performs the three steps at `:1301-1313` lets both `Click` handlers become one-line calls; the designer wires each control to a handler by name (`mbiXRibbon.Designer.cs:230`).
- Designer additions: a `RibbonToggleButton` in `group1` beside `tglShowTabRepository` (`mbiXRibbon.Designer.cs:194-196`); a `RibbonTab` with `Visible = false`, a `Position` and `this.Tabs.Add(...)` (`:428-435`, `:654-657`); and the two fields (pattern `:736-737`).
- An icon entry keyed by the new control name in `Icons/icons_map.json` (pattern `:144-147`), or the control renders without one.
- The Module tab will hold groups whose visibility is decided by module policy, while the toggle decides only the tab's visibility. The two must not write the same property, or one state gets two owners (the "split-ownership hazard" named at `mbiXRibbon.cs:755-764`).
- The region policy and the Repository toggle both hand focus to `tabRateX`; a Module toggle makes a third call site of the same rule unless the country policy also uses the helper (`mbiXRibbon.cs:1024-1026`, `:1303-1304`).

## 3. Access and licensing

### 3.1 Tiers and plans

| Fact | Evidence |
|---|---|
| Tiers: `Free = 0`, `Standard = 1`, `Premium = 2`, `Admin = 99` | `mbiXaddin/Core/Licensing/UserProfile.cs:35-41` |
| `plans.json` is a price list of four records (`standard_monthly`, `standard_yearly`, `premium_monthly`, `premium_yearly`), each `id, name, period, price, currency, description`. It is read live each time the activation dialog opens, never cached, and grants nothing | `plans.json:1-8`; `mbiXaddin/Core/Licensing/LicensePlan.cs:1-22`, `:38-46`; published path `mbiXaddin/Core/endpoints.json:42`; publisher `.github/workflows/publish-assets.yml:1-8` |
| "Per plan" therefore means per tier. The server's `plan` string becomes a tier through `Enum.TryParse` plus `Enum.IsDefined`; an unknown non-empty plan falls back to Free and is logged at Warning | `mbiXaddin/Core/Licensing/LicenseProfileMapper.cs:48-56`; `mbiXaddin/Infrastructure/Security/LicenseService.cs:650-679` |
| A server answer of "active" with an expiry date already passed is overridden to Expired on the client | `LicenseProfileMapper.cs:58-84` |

### 3.2 Verification

| Fact | Evidence |
|---|---|
| `CheckLicenseAsync` POSTs to the Apps Script endpoint with `action`, a constant `token`, `hwid`, `mac`, machine and user names, version and a timestamp | `LicenseService.cs:156-250` (request `:191-202`); endpoint `endpoints.json:22`, `mbiXaddin/Core/Endpoints.cs:38` |
| The answer is verified with RSA-2048 `SHA-256withRSA` (BouncyCastle) over `hwid\|status\|plan\|expiry\|region\|timestamp`, using a PEM public key embedded in the assembly; the private key lives only in the Apps Script's Script Properties; rotating it means "Push a mandatory update to users" | `LicenseService.cs:81-110`, `:304-351`, `:353-368`, `:380-403` |
| Replay window: answers more than 5 minutes off the client clock are refused | `LicenseService.cs:78-79`, `:278-291` |
| A verified answer sets the kernel (`SetUserContext`), publishes the licence state, and persists the raw signed JSON as the offline proof | `LicenseService.cs:405-420` |
| The repository's copy of the server script signs the same six fields and reads the plan from one sheet column; it has no feature or module field | `mbiXaddin/Apps Script/ServerAppScript.txt:44`, `:258`, `:276`, `:295-299` (whether this copy equals the deployed script: unverified) |

### 3.3 The security kernel (`SecurityContext`)

| Fact | Evidence |
|---|---|
| `TierVerification`: `Unverified` (Free safe default), `CachedGrace` (restored from the signed offline proof, read access only, never the deletion gate), `Verified` (a signed live answer this session, including a signed "expired") | `mbiXaddin/Core/Security/SecurityContext.cs:33-41` |
| The interface exposes `GetCurrentTier()`, `Verification`, `IsTierVerified`, `IsUserActive`, `GetCurrentRegion()` and three gate methods | `SecurityContext.cs:43-58` |
| It starts Free, inactive and Unverified (fail-closed) | `SecurityContext.cs:104-105` |
| `SetOfflineContext` never overwrites a Verified snapshot | `SecurityContext.cs:151-179` |
| The three gate methods (`CanOpenTable`, `IsColumnAllowed`, `CanSyncSource`) have **no production caller** at `b3a4b11`: `git grep` finds only their declarations, a header comment, help text and unit tests. The live table gate is a per-ingest pinned copy of the same rule, `RunEntitlement.Allows(required) => IsActive && (int)Tier >= (int)required`. (The earlier study called `CanOpenTable` the live rule; the rule's shape is the same, the method is unused.) | `SecurityContext.cs:186-209`; `mbiXaddin/Infrastructure/Services/Ingestion/IngestionResult.cs:64-90`; `mbiXaddin/Infrastructure/Services/Ingestion/DataIngestionService.cs:6`, `:148-167`; tests `tests/Core.Tests/SecurityContextRegionTests.cs:77-134` |

### 3.4 The table gate and downgrades

| Fact | Evidence |
|---|---|
| GATE 1: a Free table needs only `IS_ACTIVE`; any other needs `ent.Allows(LICENSE_TIER)` as well. A blocked table is not synced at all and is rendered as a teaser when opened | `DataIngestionService.cs:148-167` |
| Columns above the tier are masked at ingest with the same pinned entitlement | `mbiXaddin/Infrastructure/Services/Ingestion/DataIngestionService.Mapping.cs:72` |
| A downgrade drops every table above the new tier, clears its sync state and deletes its downloaded library files | `mbiXaddin/Infrastructure/Services/Sync/ReconciliationExecutor.cs:262-293` |

### 3.5 Offline grace

| Fact | Evidence |
|---|---|
| Stage 0a of the boot seeds the kernel from the signed offline proof, bounded at 10 s, before the registry prime and before any network stage | `mbiXaddin/Bootstrap/Bootstrapper.cs:219-242`; `LicenseService.cs:470-482` |
| The proof is the server's original signed JSON, `license.cache` under `Paths.CacheDir`, written atomically after each live verification | `LicenseService.cs:112-117`, `:468`, `:569-589` |
| Restore re-verifies the RSA signature over a payload rebuilt with this machine's HWID (a copied file fails), then asks the pure `OfflineEntitlementPolicy`: verdicts `Grant`, `SignatureInvalid`, `ClockRollback`, `StaleReplay`, `LicenseInactive`, `LicenseExpired`, `GraceExpired`. `GraceDays = 7`, counted from the signed timestamp, so blocking the network cannot renew it | `LicenseService.cs:488-567`; `mbiXaddin/Infrastructure/Services/Sync/SyncPolicies.cs:93-159` (`:117`) |
| An anti-rollback watermark (the newest signed timestamp ever verified) is kept in `_SYS_SYNC_STATE` under `_LICENSE_PROOF` | `LicenseService.cs:604-648` |
| When grace is refused the session stays at the Free default; a first run offline has no proof and is Free | `LicenseService.cs:538-546`; `SecurityContext.cs:104-105` |
| The tier can change mid-session: Free at start, the cached tier a few seconds later (Stage 0a), the live tier when Lane A's licence check lands (bounded at 30 s) | `Bootstrapper.cs:36`, `:219-242`, `:357-370` |

### 3.6 What a capability gate per plan would have to work with (facts, not design)

- No feature, command, view or window checks the tier today (section 1.4). A module gate would be the first feature gate.
- The rule to mirror is `IsActive && (int)Tier >= (int)required` (`IngestionResult.cs:89`), read from `ISecurityContext` (`SecurityContext.cs:43-58`), and re-evaluated on every `IAddinState.Changed` snapshot, because the tier changes mid-session (3.5). The snapshot carries `User` (tier, status, expiry) and the licence status including `CachedGrace` (`mbiXaddin/Core/AddinState.cs:269`, `:319`; `LicenseService.cs:427-429`, `:554`).
- Where a minimum tier could live: a code constant; a new column on `SYS_RIBBON_CONTROLS`, which has none (`RibbonControlEntity.cs:50-56`); `SYS_DEFINITIONS.LICENSE_TIER`, which gates tables, not features (`DataIngestionService.cs:152-154`); or a new field in the signed payload, which must change on the server and the client in lockstep ("Any change here must be synchronized with the server or all verifications will fail", `LicenseService.cs:353-356`).
- The existing "locked" experience is a lock mark plus a teaser on click (`RibbonContentBuilder.cs:372-386`).
- The owner deferred licensing tiers ("who may use what") to before release (`docs/stationx/STATIONX-DECISIONS.md:54`).

### 3.7 What is client-side only

- Every access decision runs inside the add-in (kernel, pinned ingest entitlement, ribbon locks); the code ships to every user, so a patched `mbiXaddin.dll` bypasses any client gate (inference from the above; the earlier study's facts-plugin-loading.md (A) reached the same verdict).
- The request token is a constant in the assembly and is described as "a first protection layer", "no longer the last barrier" (`LicenseService.cs:30-32`, `:75-76`).
- The Apps Script URL is embedded in plain text; the repository itself says real protection must be server-side authentication and rate limiting (`mbiXaddin/Core/Endpoints.cs:23-28`; `endpoints.json:15-16`).
- Synced data sits in plaintext SQLite; the grace window "protects fresh downloads and UX — not data at rest" (`SyncPolicies.cs:104-112`).
- Server-side only: the status, plan, expiry and region decision, and the RSA private key (`LicenseService.cs:84-87`).

## 4. Start-up

### 4.1 The boot sequence, in order

| # | Step | Thread | Evidence |
|---|---|---|---|
| 0 | Excel loads the add-in from the HKCU registration; `LoadBehavior` is 3 (load at start) | Excel | `mbiXaddin/mbiXaddin.csproj:49` (from the commit); guide `mbiXaddin/GUIDE/mbiXaddin — Startup Lifecycle Guide.md:92-104` |
| 1 | `CreateRibbonObjects` constructs the ribbon (the designer's `InitializeComponent`) and reads SQLite read-only to apply "Tiles" sizes. Every line is guarded because an exception here "costs the ENTIRE ribbon"; notes are held until a logger exists | UI (inside Office's ribbon query) | `mbiXaddin/ThisAddIn.cs:19-85`, `:164-212`; `mbiXaddin/mbiXRibbon.Designer.cs:10-14` |
| 2 | `ThisAddIn_Startup`: global `UnhandledException` and `UnobservedTaskException` handlers first, then `MessageFilter.Register`, `Bootstrapper.Initialize`, `ITaskPaneManager.Attach(CustomTaskPanes)`, flush of the phase-0 notes; one catch-all that never lets an exception reach Excel | UI | `ThisAddIn.cs:239-281` |
| 3 | `Bootstrapper.Initialize`: run-once guard, capture the UI context (forcing a handle if needed), build the DI container (`AddinServices.Initialize`), resolve eight services, silence the status bar, wire network events, start the pipeline with `Task.Run` and schedule `FinalizeStartup` on the UI scheduler | UI, returns at once | `mbiXaddin/Bootstrap/Bootstrapper.cs:85-166`, `:877-890` |
| 3a | `AddinServices.Initialize`: registers 28 singletons (the Excel application object included; a 29th, `IdentityIntelligence`, is commented out), builds the provider, then `PerformOrchestration`: `Paths.Initialize`, storage check, `network.Start`, fingerprint prewarm on the pool, a telemetry event, critical-service verification, duration logged | UI | `mbiXaddin/Bootstrap/AddinServices.cs:52-130` (`:111`), `:135-228` |
| 4 | Ribbon `Load` → `InitializeRibbonCore`: resolve ten services (and `LocalDbManager`), build five commands and the ribbon control service, fill the region dropdown, bind two buttons, paint icons, first-run presentation, subscribe to state and registry, apply the region tab policy, initial state push. If the container is not ready, a 300 ms timer retries up to 100 times (about 30 s) | UI | `mbiXaddin/mbiXRibbon.cs:106-183`, `:195-264`, `:935-983` |
| 5 | Pipeline: Stage 1 (local icons) and the local asset manifest start without being awaited; Stage 0a licence seed (10 s); Stage 0 registry prime from SQLite (15 s, on the pool); Stage 1 join (10 s); Stage 2 network probe (10 s) | Background | `Bootstrapper.cs:172-321`; limits `:32-41` |
| 6 | Online only: four parallel lanes under one 50 s timeout: A licence (30 s) then data sync with live metadata (plus a 15 s grace for a late verdict); B update check; C icon sync; D data assets. Each lane catches its own errors, rethrows cancellation and marks its button lane ready in `finally`; a timeout cancels the stragglers and resets stuck states | Background | `Bootstrapper.cs:323-543` |
| 7 | `FinalizeStartup`: status bar on, `BootStatus.Ready`, every lane marked ready as a backstop, `Boot.Phase` extra; only if the pipeline succeeded, telemetry and the required-update pane | UI | `Bootstrapper.cs:618-706` |
| — | Reconnect: licence, update, icons, assets and sync again, 3 s debounce, 15 s bound, only after boot is Ready | Background | `Bootstrapper.cs:782-867` |
| — | Shutdown: ribbon first, then cancel and a bounded join (3 s pipeline, 2 s reconnect), then dispose the container, then revoke the message filter and unhook the handlers | UI | `ThisAddIn.cs:283-310`; `mbiXRibbon.cs:1172-1229`; `Bootstrapper.cs:708-764` |

The guide's lifecycle diagram is older than the code: it shows three lanes and the registry prime after the probe; the code has four lanes and starts the icon stage first (`mbiXaddin — Startup Lifecycle Guide.md:406-440` versus `Bootstrapper.cs:188-217`, `:489-518`). Its `AddinServices` listing names services that no longer exist (`IIdentityIntelligence`, `IComCleanupService`) and omits current ones (`INotificationCenter`, `IAssetService`, `IActionRouter`) (guide `:323-383` versus `AddinServices.cs:67-120`). The code wins.

### 4.2 What loads at start-up

- **Services constructed on the UI thread at start-up.** Microsoft.Extensions.DependencyInjection builds a singleton when it is first resolved (see 7.4, source W7). In start-up order: `PerformOrchestration` resolves eleven (logger, storage, network monitor, security context, fingerprint, telemetry, then state, licence, icons, update and status bar for its null check) (`AddinServices.cs:137-204`); `Bootstrapper.Initialize` then resolves eight, only the asset service being new (`Bootstrapper.cs:101-109`); the ribbon's `InitializeServices` resolves eleven, adding the task-pane manager, metadata registry, notification centre, `ExportEngine`, `IActionRouter` and `LocalDbManager` (`mbiXRibbon.cs:195-218`). `IActionRouter` brings everything it depends on, including the download engine and the sync manager (`ActionRouter.cs:81-95`). In practice most of the container is built before the user clicks anything.
- **Data read at start-up:** the SQLite database twice (phase-0 tile read, Stage 0 prime including `EnsureTier1Tables`), the local icon manifest and render cache, the local asset manifest, `license.cache` (`ThisAddIn.cs:164-212`; `Bootstrapper.cs:201-284`).
- **Network at start-up (background, online only):** licence POST, live metadata and data sync, `version.json`, `icons_map.json`, `assets_map.json` (`Bootstrapper.cs:349-515`).
- **Assemblies:** every managed reference is in the one output folder (section 7.1). Which ones are loaded before the first click was not measured; from the code paths above it is at least `mbiXaddin`, the DI pair, `System.Data.SQLite` with its native `SQLite.Interop.dll`, and (for the endpoint catalog and manifests) `Newtonsoft.Json` (inference, unverified; a spike can list `AppDomain.CurrentDomain.GetAssemblies()` at the end of `FinalizeStartup`).

### 4.3 Logged timings

In the code (constants and measured values written into comments):

| What | Value | Evidence |
|---|---|---|
| Per-stage limits | licence seed 10 s, registry prime 15 s, probe 10 s, icon manifest 10 s, licence check 30 s, late-verdict grace 15 s, all cloud lanes 50 s, reconnect 3 s debounce + 15 s | `Bootstrapper.cs:31-41` |
| Phase-0 tile read | 145 ms and 158 ms (measured before shipping) | `ThisAddIn.cs:44-45` |
| Icons after the ribbon appeared | 5.5-6.9 s before the icon stage was moved first; about 3.5 s saved, about 2.8 s left | `Bootstrapper.cs:188-199` |
| Registry primed | about 3.5 s in ("UI usable immediately") | `ActionRouter.cs:24-28`; log line `Bootstrapper.cs:271-274` |
| Whole pipeline | 14.3 s and 35.6 s on two consecutive starts; `BootStatus.Ready` at 14 s and 36 s | `ActionRouter.cs:24-26`; `mbiXRibbon.cs:1069-1073` |
| Logged durations | "Core Orchestration: Completed successfully in N ms", "Background Pipeline: Completed in N ms", "Icons applied N ms after ribbon load" (Warning at 1 s or more), "Slow menu build" (Warning at 150 ms or more) | `AddinServices.cs:216-221`; `Bootstrapper.cs:553-554`; `mbiXRibbon.cs:95-99`, `:559-569`; `RibbonControlService.cs:70-74`, `:300-313` |
| Guide's budget | Phase 1 under 50 ms (hard 5 s), Phase 2 under 200 ms, pre-stages under 3 s, lanes under 12 s, `FinalizeStartup` under 100 ms | `mbiXaddin — Startup Lifecycle Guide.md:1086-1103` |

Observed on this machine, in the add-in's own log files under `C:/Users/Muham/AppData/Local/MBI/mbiXaddin/Logs/` (a build that writes Info lines, i.e. a Debug or diagnostic build; the public build writes Error and above only, `mbiXaddin/Infrastructure/Logging/LogSinks.cs:47-67`):

| What | Observed | Where |
|---|---|---|
| Core orchestration | 62-84 ms (four starts) | `mbiXaddin_20261129.log`, `mbiXaddin_20261130.log`, `mbiXaddin_20261201.log:6` |
| Phase-0 tile read | 87-334 ms (twelve starts) | same files; `mbiXaddin_20261201.log:12` |
| Registry primed | 0.47 s after the Bootstrapper launched (08:46:00.051 → 08:46:00.520) | `mbiXaddin_20261201.log:8`, `:209` |
| Ribbon deferred-init path taken (ribbon loaded before the container) | completed at 08:46:00.678 | `mbiXaddin_20261201.log:246` |
| Icons applied after ribbon load | 821-4,543 ms from cache; one 127,033 ms when a new icon version was downloading | `mbiXaddin_20261201.log:306`; `mbiXaddin_20261130.log`; `mbiXaddin_20261129.log` |
| Connectivity resolved Online | 10.6 s after launch (08:46:10.657) | `mbiXaddin_20261201.log:331` and the line before it |
| Pipeline complete | 22,217 ms | `mbiXaddin_20261201.log:2242`, `:2246` |

### 4.4 What a module must never add to start-up (derived from the facts above)

1. Nothing in `CreateRibbonObjects` beyond designer declarations: it runs inside Office's ribbon query, before any logger, and a throw loses the whole ribbon (`ThisAddIn.cs:41-46`).
2. No work in `ThisAddIn_Startup`, `Bootstrapper.Initialize` or `AddinServices.Initialize` beyond registering types: they run on the UI thread with a 50 ms / 200 ms budget, and an exception or a slow start is a disable trigger (guide `:108-121`, `:1086-1103`; Microsoft on soft and hard disabling, source W5; the slow-start part rests on the guide and on an Outlook article only, see the note under the 7.4 table). "Beyond registering types" excludes module types: registering one loads its assembly (7.3).
3. No eager resolution of module services: not in the `Get<T>` lists of `Bootstrapper.Initialize` (`:101-109`), `PerformOrchestration` (`AddinServices.cs:197-204`) or the ribbon's `InitializeServices` (`mbiXRibbon.cs:195-218`), and not as a constructor dependency of anything resolved there (for example `ActionRouter`, `ActionRouter.cs:81-95`).
4. If a module is its own assembly, no start-up method may name a module type, because compiling that method can load the assembly (see 7.3 and 7.4). That includes `services.AddSingleton<IModuleService, ModuleService>()` written inside `AddinServices.Initialize`.
5. No new boot lane or pre-stage. The guide's decision tree is for work that must happen at boot (`mbiXaddin — Startup Lifecycle Guide.md:926-1054`); a module with no boot work needs none, and every lane shares the 50 s budget (`Bootstrapper.cs:517-532`).
6. No static initializer that can throw (guide `:108-116`).
7. No slow or throwing `IAddinState.Changed` handler: handlers run on the UI thread, and the guide says a throw "breaks downstream subscribers" of that notification (the handlers are invoked as one multicast call inside one `try`) (`mbiXaddin/Core/AddinState.cs:682-717`; `mbiXaddin — AddinState & Notify Pattern Guide.md:439-470`).
8. No I/O in a module command's constructor: commands are built in `InitializeCommands` on the UI thread while the ribbon loads (`mbiXRibbon.cs:220-264`).
9. No second phase-0 SQLite read: `LocalDbManager` must not be used that early, because it would create and write a database in a folder that does not exist yet (`ThisAddIn.cs:156-162`).

## 5. Remote control and the asset channel

### 5.1 Levers that act without a release

There is **no kill switch, feature flag or remote configuration** in the add-in. A search for kill switch, feature flag, remote config and `IsFeatureEnabled` finds only an unused gate parameter, a build-time HTTP constant and a local variable in the icon service (`git grep -i "kill.switch|feature.flag|remote.config|IsFeatureEnabled|FEATURE_" b3a4b11 -- 'mbiXaddin/*.cs'`: `SecurityContext.cs:54`, `:187-190`; `HttpClientService.cs:128`; `IconService.cs:399-669`).

What can change behaviour without a release:

| Lever | What it can do | When it reaches users | Evidence |
|---|---|---|---|
| `SYS_RIBBON_CONTROLS` rows | Add, remove (`IS_ACTIVE = 0`), relabel, re-icon, re-route items of the 21 data-driven menus; enable or disable the two bound buttons. It cannot show, hide or disable a designer control that is not bound, a group or a tab | Next sync; metadata is fetched live at every online start | `RibbonControlService.cs:158-314`, `:486-489`, `:1136-1215`; `Bootstrapper.cs:385-392` |
| `SYS_DEFINITIONS` (`IS_ACTIVE`, `LICENSE_TIER`), `SYS_DATA_SOURCES` (`IS_ACTIVE`, `MIN_LICENSE_REQ`, `SOURCE_REGION`) | Stop or tier-gate a table or a source; a verified downgrade drops tables and library files | Next sync | `DataIngestionService.cs:148-167`; `ReconciliationExecutor.cs:262-293`; ETL guide `:28-30`, `:89-95` |
| `version.json` `isRequired: true` | Latches a lock on the whole ribbon except the update button, and opens the required-update pane; released only by a check that finds the client up to date. All or nothing: no per-feature scope. It has never been used in production ("isRequired has been false in every manifest ever published") | Next update check (start-up Lane B or reconnect) | `mbiXaddin/Infrastructure/Update/UpdateService.cs:87-121`, `:632-663`; `RequiredUpdateLock.cs:8-25`, `:50-56`; `mbiXRibbon.cs:786-831`; `mbiXaddin/Core/UI/RibbonButtonView.cs:480-483`; live file `version.json:6` |
| `icons_map.json` and icon files | Change any control's icon by control name | Next icon sync | `.github/workflows/publish-assets.yml:1-8`; `Icons/icons_map.json` |
| `assets_map.json` and asset files | Replace data files (5.2) | Next asset check | `.github/workflows/publish-data-assets.yml:1-4`, `:17-21` |
| `plans.json` | Change the price list | Next time the activation dialog opens | `LicensePlan.cs:5-15` |

Needs a release (compile-time): the diagnostic-logging switch (`LogSinks.cs:40-47`), the Happy-Eyeballs switch (`mbiXaddin/Infrastructure/Network/HttpClientService.cs:128-131`), every endpoint URL (embedded `endpoints.json`, "Changing any value here requires a rebuild", `endpoints.json:2-9`; `Endpoints.cs:9-16`), the Developer-only `grpConsole` (`mbiXRibbon.cs:125`), and every designer control.

### 5.2 The asset channel: what it downloads and how it is verified

| Fact | Evidence |
|---|---|
| Purpose: data files the add-in "does not ship inside the installer"; "delivery only. Whatever reads a downloaded file is a separate feature" | `mbiXaddin/Core/Assets/Assets.cs:5-10`, `:26-28` |
| Manifest at `{githubRaw}/Xadd-in/json/assets_map.json`, files under `{githubRaw}/Xadd-in/assets/`, where `githubRaw` is the public `mbiX-hub` repository's `main` branch on `raw.githubusercontent.com` | `endpoints.json:20`, `:40-41`; `mbiXaddin/Infrastructure/Assets/AssetService.cs:204`, `:349-350` |
| Today it carries one file: key `countries` → `countries/countriesV4.json`, manifest version `2026-08-06` | `Assets/assets_map.json:17-26` |
| Manifest model: `Version` plus `Assets[]` of `{Key, FileName, ForceRefresh, Description}`. **No hash, size or signature field** | `Assets.cs:85-114` |
| Versions are one free-form string compared for equality, "no ordering to appeal to" | `Assets.cs:116-131`; `AssetService.cs:247` |
| A version change downloads every listed file, not only the changed ones | `AssetService.cs:270-283` |
| The only check on a file is "the request succeeded and the bytes are not empty"; then an atomic write to the final path | `AssetService.cs:343-363` (`:352`, `:363`) |
| Manifest paths are confined to the assets folder by a path guard; a path that escapes is skipped | `AssetService.cs:257-268`, `:478` |
| The local manifest is replaced only when every file succeeded, so a partial download never claims the version; an empty or malformed manifest is refused | `AssetService.cs:229-244`, `:310-322` |
| Offline is a normal outcome: no answer keeps the local copies; a server error is reported with its HTTP code | `AssetService.cs:14-16`, `:204-227` |
| Single-flight inside the service; the button adds an atomic gate and a debounce | `AssetService.cs:50-56`, `:141-170`; `AssetCommand.cs:52-67`, `:136-157` |
| No entitlement: the service depends only on HTTP, storage, state and logger; every install downloads every listed file anonymously from a public repository | `AssetService.cs:58-65`; `.github/workflows/publish-assets.yml:3` |
| When it runs: local manifest at start (fire-and-forget), Lane D when online, on reconnect, and on the Assets button | `Bootstrapper.cs:214-217`, `:489-515`, `:834-837`; `AssetCommand.cs:107`, `:117-256` |
| Consumer API: `TryGetAssetPath(key, out path)`; false is the normal offline first-run case. It still has **no caller** in the code base | `Assets.cs:249-253`; `AssetService.cs:465-483`; `git grep TryGetAssetPath b3a4b11` (declaration, implementation and comments only) |
| Publishing: a workflow copies `Assets/` to `mbiX-hub` after a green CI run on `main`, with a fine-grained token (`DELIVERY_REPO_TOKEN`) | `.github/workflows/publish-data-assets.yml:1-36` |
| Trust root of the channel: whoever can push to `Xadd-in` `main` or holds the hub token, plus TLS to GitHub (inference from the rows above; the earlier study reached the same conclusion) | as above |

## 6. Error handling and logging conventions

### 6.1 The global safety nets

| Fact | Evidence |
|---|---|
| `ThisAddIn_Startup` hooks `AppDomain.CurrentDomain.UnhandledException` and `TaskScheduler.UnobservedTaskException` before any other code, then wraps the whole start in one catch-all that writes only to `Debug.WriteLine` (plus a `MessageBox` in a DEBUG build): "The golden rule: this method must never throw any exception" | `mbiXaddin/ThisAddIn.cs:239-281` |
| The unhandled-exception handler logs Critical (source `GlobalHandler`) and writes a FATAL telemetry row synchronously to the outbox, because "the funnel bridge is async and would not survive the imminent process termination" | `ThisAddIn.cs:316-339` |
| The comment at the hook says the nets prevent Excel from hard-disabling the add-in "on any uncaught exception". Microsoft says the event only notifies: it lets the application log "before the system default handler reports the exception to the user and terminates the application" (W8), and Microsoft's own WinForms sample says the event "cannot prevent an application from terminating" (W9, Examples). The handler's own comment at `:331-333` agrees with Microsoft, not with `:248-249`. An unhandled exception on a background thread in a module therefore still ends Excel, which is the hard-disable trigger (W5) | `ThisAddIn.cs:247-251`, `:331-333`; W5, W8, W9 |
| The unobserved-task handler calls `SetObserved()` (the only one of the two nets that really keeps the process alive), logs Error and writes telemetry | `ThisAddIn.cs:341-363` |
| There is **no** `Application.ThreadException` handler and no `Application.SetUnhandledExceptionMode` call in the add-in. Microsoft: `ThreadException` handles "otherwise unhandled exceptions that occur in Windows Forms threads"; only one handler can be attached (the last one added wins); it is static and must be detached on dispose (W9). WinForms has its own dialog "displayed when an unhandled exception occurs in a thread" (W10). Which of the two a user gets when a click handler in a modeless form shown inside Excel throws (Excel owns the message loop; `Application.Run` is never called), that dialog or a crash, is (unverified) | `git grep "ThreadException\|SetUnhandledExceptionMode" b3a4b11 -- 'mbiXaddin/*.cs'` (no hit); W9, W10 |
| Shutdown runs once (interlocked guard): ribbon, then `Bootstrapper.Shutdown`, then the message filter, then the handlers are unhooked | `ThisAddIn.cs:283-310` |

### 6.2 How a command failure is caught, logged and shown

| Path | Pattern | Evidence |
|---|---|---|
| Designer buttons | `SafeExecuteAsync(command, telemetryName, detail, errorContext, userErrorMessage = null)`: an `async void` that sends a telemetry event first, awaits the command on the UI context, and on any exception calls `LogError("{context} failed.", ex, "Ribbon")` and, only when a user message was passed, `DialogHelper.ShowError(message, context)`. Four buttons use it; only the update check passes a user message. The assets button's command attaches its own `Click` handler instead | `mbiXaddin/mbiXRibbon.cs:1107-1166`; `mbiXaddin/UI/Commands/AssetCommand.cs:96` |
| Command construction | Commands are not registered in the container: the ribbon builds each with `ActivatorUtilities.CreateInstance<TCommand>(AddinServices.Provider, button)`, which injects services from the provider plus the designer control. This runs in `InitializeCommands`, i.e. at ribbon load | `mbiXRibbon.cs:220-234` |
| Data-driven items | `ActionRouter`: fire-and-forget per action inside `BeginUserAction()`, each with its own `try/catch` that logs and (except Download) shows a `DialogHelper` error | `mbiXaddin/UI/Commands/ActionRouter.cs:131-145`, `:250-289`, `:388-417`, `:428-454` |
| Commands' own messages | The words live in `Core/UI/CommandDialogCopy.cs` (the owner's voice rules of 2026-08-08 are in its header: sentence-case titles that state the outcome, second person, no apology, the product name from `Identity.Product`); `DialogTone` picks the icon and `DialogHelper.Say(copy)` shows it. It lives in `Core/UI` because that folder is file-linked into the net8 `UI.Tests` project | `mbiXaddin/Core/UI/CommandDialogCopy.cs:1-40`; `mbiXaddin/Infrastructure/UI/DialogHelper.cs:91-109` |
| Unguarded handlers | `tglShowTabRepository_Click`, `btnLog_Click` and the task-pane toggles have no `try/catch`. What the VSTO runtime does with an exception thrown from a Ribbon Designer `Click` handler is (unverified) | `mbiXRibbon.cs:1235-1250`, `:1290-1319` |
| User-action scope | User work runs inside `using (_state.BeginUserAction(lane))`; a service asks `snap.IsUserActionFor(lane)` before it interrupts with a dialog, and the status bar refuses scopes opened with a background origin | `mbiXaddin/Core/AddinState.cs:240`, `:609-672`; `mbiXaddin/Infrastructure/UI/StatusBarService.cs:100-112` |

### 6.3 The diagnostic log

| Fact | Evidence |
|---|---|
| Contract `ILoggerService : IDisposable`: `LogTrace/Debug/Info/Warning(message, source)`, `LogError/LogCritical(message, ex, source)`, `AddSink`, `RemoveSink`, `GetBreadcrumbs()` | `mbiXaddin/Core/Logging/ILoggerService.cs:9-29` |
| `LoggerService`: processing gate Debug and above in every build; `LogTrace` compiled only in DEBUG/TRACE builds; a 25-entry breadcrumb ring attached to error reports; every record fanned out to each sink, a failing sink isolated | `mbiXaddin/Infrastructure/Logging/LoggerService.cs:27-45`, `:92-141` |
| File: `{Paths.LogsDir}\{Identity.StorageKey}_yyyyMMdd.log`, i.e. `%LOCALAPPDATA%\MBI\mbiXaddin\Logs\mbiXaddin_yyyyMMdd.log`; line format `[HH:mm:ss.fff] [LEVEL] [Source] message`; files older than 7 days purged at start | `LoggerService.cs:47-56`; `mbiXaddin/Core/Paths.cs:25-36`; `mbiXaddin/Core/Identity.cs:28`, `:34`; `mbiXaddin/Infrastructure/Logging/LogSinks.cs:113-128`, `:190-204`, `:248-281` |
| Writer: one long-running task, a 5,000-record queue (a Critical record evicts an older one when full), batches of up to 31 records, three retries on `IOException`; text passes the PII scrubber, which replaces the user-profile path with `%USERPROFILE%` | `LogSinks.cs:89-153`, `:155-180`, `:221-246`; `LoggerService.cs:56`; `mbiXaddin/Core/PiiScrubber.cs:9-33` |
| Mode: `LogMode.EnableDiagnosticLogging` is a compile-time `const false`; a DEBUG build or the switch gives Developer (the file gets Debug and above), the public build gives User (the file gets Error and above only). `LogInfo` and `LogWarning` from a module never reach a user's file in the public build; they survive only as breadcrumbs | `LogSinks.cs:24-80` |
| Telemetry funnel: `TelemetryService` registers a `TelemetryLogSink` on the logger; it forwards only Error and Critical, skips the sources `Telemetry` and `GlobalHandler`, and dedups and debounces per fingerprint. The ribbon relies on it ("Single funnel: LogError auto-forwards to telemetry via the TelemetryLogSink"). Every `LogError` a module writes leaves the machine (scrubbed) | `mbiXaddin/Infrastructure/Telemetry/TelemetryService.cs:87-94`, `:118-150`; `LogSinks.cs:314-328`; `mbiXRibbon.cs:1207` |
| Source convention: each file declares `private const string SourceName = "..."` and passes it on every call; the guide lists 21 registered names | Log guide `mbiXaddin/GUIDE/[GUIDE] Log.md:109-145`; example `mbiXRibbon.cs:1116`, `:1123` |

### 6.4 Dialogs, the status bar, and the one existing top-level window

| Fact | Evidence |
|---|---|
| `DialogHelper` is static. Modern mode (the custom `ModernDialog : FluentDialog : Form`) is the default and falls back to `MessageBox` on any failure; right-to-left reading switches on when the text contains Arabic; every dialog is parented to Excel by `GetExcelOwner()`, which wraps `Globals.ThisAddIn.Application.Hwnd` as an `IWin32Window` and is public "so custom dialogs ... can parent to Excel the same way". It does no thread marshalling: callers must be on the UI thread | `DialogHelper.cs:53-58`, `:64-152`, `:277-299`; `mbiXaddin/Infrastructure/UI/ModernDialog.cs:24`; `mbiXaddin/Infrastructure/UI/FluentDialog.cs:31` |
| `FluentDialog` is the shared chrome of every custom modal dialog: borderless, double-buffered, colours and DPI scaling from `DialogTheme`, painted close button, drag region, Escape closes, a low-level mouse hook that "buzzes" when the user clicks outside the modal | `FluentDialog.cs:1-57` |
| `IStatusBarService`: `IsSilent`, `SetMessage`, `SetProgress`, `Clear`, `BeginScope(buttonName)` returning `IStatusScope` (`Update`, `ReportProgress`, `Complete`). A scope opened with a background origin is a silent no-op by design ("Background (non-user) operations must NEVER show the status bar"); writes are throttled to 50 ms and marshalled to the UI thread | `StatusBarService.cs:23-37`, `:62`, `:100-112`, `:278` |
| The only top-level window the add-in opens is the Developer-only log viewer: `LogViewerPanel.ShowWindow()` builds a plain `Form` and calls `form.Show()` with **no owner**, `ShowInTaskbar = true`, centred on the screen, with no error guard and no size or position memory. It is reached only from `btnLog` in `grpConsole`, which is shown only in a Developer build. No shipped feature opens a modeless window owned by Excel today | `mbiXaddin/UI/TaskPane/Views/LogViewerPanel.cs:1602-1619`; `mbiXRibbon.Designer.cs:349-353`, `:369-379`; `mbiXRibbon.cs:116-125`, `:1316-1319` |

### 6.5 `AddinState` and the Notify pattern (what a module subscribes to)

| Fact | Evidence |
|---|---|
| One source of truth. Every mutation goes through `Update`: mutate under a lock, build a new immutable snapshot, swap it, then `Notify` outside the lock | `AddinState.cs:483-494` |
| The UI `SynchronizationContext` is captured once, in the constructor, which runs on the UI thread during `AddinServices.Initialize` | `AddinState.cs:472-481` |
| `Notify` posts to that context and reads the subscriber list at delivery time, so a subscriber that attaches during start-up still receives a state raised a moment earlier; the multicast runs inside one `try/catch` that logs "UI Notify Failure". One throwing subscriber therefore stops the subscribers after it for that notification (inference from one `Invoke` in one `try`; the guide says the same) | `AddinState.cs:674-717`; guide `mbiXaddin — AddinState & Notify Pattern Guide.md:455-470` |
| `IAddinState`: `Snapshot`, `Changed`, one setter per domain, `SetExtra(key, value)` (free-form string pairs, case-insensitive keys), `BeginUserAction()` and `BeginUserAction(BootLane)`, ref-counted and lane-tagged so that a nested scope cannot silence an outer one | `AddinState.cs:164-165`, `:415-454`, `:604-672` |
| `BootLane` is `License, Data, Update, Icon, Asset`: "one button, one service, one lane"; each member's position is a bit index, so new lanes are appended at the end | `mbiXaddin/Core/BootLane.cs:5-6`, `:17-30` |
| A control gates on its own lane, never on `IsBusy` ("for GLOBAL indicators only — never for a button") | guide `:377-387`; `AddinState.cs:301-355` |
| Subscriber rules: no manual context capture and no second `Post`; unsubscribe in `Dispose`; do not block; do not throw; do not mutate state inside a handler (break the cycle with `Task.Run`); do not keep a snapshot as a long-lived field | guide `:185-276`, `:405-470`, `:619-710`, quick reference `:848-865` |
| `AddinStateService.Dispose()` drops every subscriber | `AddinState.cs:721` |

### 6.6 Where the logging and state guides are older than the code (the code wins)

| Guide says | Code at `b3a4b11` |
|---|---|
| Log file `%LocalAppData%\mbiXaddin\Logs\MBI_YYYYMMDD.log` (Log guide `:56-57`, `:149`, `:1103`) | `%LOCALAPPDATA%\MBI\mbiXaddin\Logs\mbiXaddin_yyyyMMdd.log` (6.3) |
| Database `%LocalAppData%\mbiXaddin\Database\mbiX.db` (`:59`) | `%APPDATA%\MBI\mbiXaddin\Data\mbiXaddin_Local.db`, roaming (`Paths.cs:28-34`, `:71-72`) |
| Line format `[2026-05-08 14:23:17.123] [INFO ] [SyncManager        ]` (`:151-157`) | `[HH:mm:ss.fff] [INFO ] [Source]`, no date in the line (`LogSinks.cs:190-195`) |
| `ILoggerService` has six methods (`:86-96`) | it also has `AddSink`, `RemoveSink`, `GetBreadcrumbs`, and it is `IDisposable` (`ILoggerService.cs:9-29`) |
| `DialogHelper` shows a "modal WPF-style window"; from a background thread call `addinState.UIDispatcher.Invoke(...)` (`:604-612`) | WinForms (`FluentDialog : Form`); `git grep UIDispatcher b3a4b11` finds nothing |
| `BeginScope(string service)` returns `IProgressScope` (`:636-645`) | `BeginScope(string buttonName)` returns `IStatusScope` (`StatusBarService.cs:29-37`) |
| Notify reads the handler before posting (state guide `:116-135`) | it reads it inside the posted callback (`AddinState.cs:688-705`) |

## 7. Assembly loading

### 7.1 Today: one add-in assembly, one folder

| Fact | Evidence |
|---|---|
| One project, one output assembly `mbiXaddin.dll`: `OutputType Library`, `TargetFrameworkVersion v4.8`, `Platform AnyCPU`, no `ProjectReference` | `mbiXaddin/mbiXaddin.csproj:20-29` (from the commit); `git show b3a4b11:mbiXaddin/mbiXaddin.csproj \| grep ProjectReference` (no hit) |
| Version `1.0.1.78` in both assembly attributes, equal to `addinVersion` in `Directory.Build.props`, kept in step by `VersionConsistencyTests` | `mbiXaddin/Properties/AssemblyInfo.cs:36-37`; `Directory.Build.props:31-34`, `:41` |
| The assembly is **not** strong-named (no `SignAssembly`, `AssemblyOriginatorKeyFile` or key attribute); the ClickOnce manifests are signed with `mbiXaddin_Key.pfx` | `mbiXaddin.csproj:528-536`; `AssemblyInfo.cs:1-37` |
| NuGet packages: BouncyCastle.Cryptography 2.6.2, ExCSS 4.2.3, Microsoft.Bcl.AsyncInterfaces 10.0.1, Microsoft.Extensions.DependencyInjection (+ Abstractions) 10.0.1, Newtonsoft.Json 13.0.4, Svg 3.4.7, System.Data.SQLite 1.0.119 (stub package), System.Buffers 4.5.1, System.IO.Compression 4.3.0, System.Memory 4.5.5, System.Numerics.Vectors 4.5.0, System.Runtime.CompilerServices.Unsafe 6.1.2 (assembly 6.0.3.0), System.Security.Cryptography.ProtectedData 10.0.1, System.Threading.Tasks.Extensions 4.6.3 | `mbiXaddin/packages.config:3-18`; `mbiXaddin.csproj:127-195` |
| The VSTO runtime assemblies are referenced with `Private=False` (they come from the installed runtime) except `Microsoft.Office.Tools.Common.v4.0.Utilities` (`Private=True`); the Office interop types are embedded (`EmbedInteropTypes`) | `mbiXaddin.csproj:196-258` |
| Native code: `SQLite.Interop.dll` is shipped twice, as content in `x86\` and `x64\` with `PublishState Include`. That is the existing way to put a file into the package that the code does not reference | `mbiXaddin.csproj:269-279` |
| No `app.config` is committed. The local build output holds a generated `mbiXaddin.dll.config` with one binding redirect, `System.Runtime.CompilerServices.Unsafe` `0.0.0.0-6.0.3.0` to `6.0.3.0`. Microsoft: an Office solution's configuration file is named after the assembly (`ExcelWorkbook1.dll.config`) and carries settings "such as assembly binding policy" (W11). The add-in has one such file, owned by the host | `git ls-tree -r --name-only b3a4b11` (no `*.config` but `packages.config`); `mbiXaddin/bin/Debug/mbiXaddin.dll.config:1-11` (local build output of 2026-11-29, not in the commit); W11 |
| The local VSTO application manifest lists every referenced assembly as a dependency and three plain files (`mbiXaddin.dll.config`, `x64\SQLite.Interop.dll`, `x86\SQLite.Interop.dll`); entry point `mbiXaddin.ThisAddIn`; update check every 7 days | `mbiXaddin/bin/Debug/mbiXaddin.dll.manifest` (local build output, not in the commit); `mbiXaddin.csproj:41-43` |
| Registration on this machine: `HKCU\Software\Microsoft\Office\Excel\Addins\mbiXaddin`, `LoadBehavior 3`, `Manifest file:///C:/Users/Muham/Desktop/mbi/Xadd-in/mbiXaddin/bin/Debug/mbiXaddin.vsto\|vstolocal` (the development registration). Microsoft: Visual Studio appends `\|vstolocal` on the development computer, which loads the solution "from the installation folder, rather than the ClickOnce cache"; `LoadBehavior 3` loads at start, and an error while loading turns it into 2; a ClickOnce install can register only under `HKEY_CURRENT_USER` (W6). Users install by the updater's `VSTOInstaller /Install` of the release package | registry read on 2026-12-01; `mbiXaddin.csproj:49`; W6; `mbiXaddin/Infrastructure/Update/UpdateService.cs:155-227`, `:522-530` |

### 7.2 No dynamic loading anywhere

| Fact | Evidence |
|---|---|
| No `AppDomain.AssemblyResolve` handler, no `Assembly.Load`, `LoadFrom`, `LoadFile` or `ReflectionOnly*` call, no second `AppDomain`, no MEF reference. The only hits of the search are the method name `LoadFromSqlite` and `Activator.CreateInstance(entityType)` in the schema guard, which instantiates the add-in's own entity types | `git grep "AssemblyResolve\|Assembly\.Load\|LoadFrom\|LoadFile\|AppDomain.CreateDomain\|ReflectionOnly\|Activator.CreateInstance" b3a4b11`; `mbiXaddin/Core/Configuration/SchemaGuard.cs:96`; reference list `mbiXaddin.csproj:127-195` |
| No `InternalsVisibleTo`: the net8 test projects compile linked copies of the add-in's source files instead of referencing the assembly (Core.Tests links 55 files, UI.Tests 25). A file that pulls in `Infrastructure` or Office usings cannot be linked, which is why pure types such as `BootLane` live in their own files | `AssemblyInfo.cs:1-37`; `tests/Core.Tests/Core.Tests.csproj:4`, `:25-33`; `tests/UI.Tests/UI.Tests.csproj:4`, `:24-31`; `mbiXaddin/Core/BootLane.cs:8-12` |

### 7.3 How the runtime loads, per Microsoft and measured on this machine

| Fact | Evidence |
|---|---|
| The VSTO runtime "creates a new application domain in which to load the VSTO Add-in assembly", then loads it, then calls `ThisAddIn_Startup`; each VSTO add-in has its own domain, so "one VSTO Add-in that behaves incorrectly cannot cause other VSTO Add-ins to fail", and the domain is unloaded when the application closes. A module inside Xadd-in shares Xadd-in's domain | W1, "Understand VSTO Add-ins" and "Loading process" steps 7, 8, 11 |
| "You cannot unload individual assemblies or types. Only a complete domain can be unloaded." A module assembly, once loaded, stays loaded until Excel closes; a kill switch can stop new use of it, not unload it | W3, "The benefits of isolating applications" |
| Cross-domain calls are "either copied or accessed by proxy" and "use the same remote call infrastructure as calls between two processes" | W3, same section |
| **When an assembly is loaded (measured).** A compile-time reference alone does not load the referenced assembly. A method that names a type of it loads it when that method is JIT-compiled, even when the line that uses the type never runs: shown for a static call and for a generic registration shaped like `services.AddSingleton<IFoo, Foo>()`, on the 64-bit and the 32-bit JIT. Resolving the type by name (`Type.GetType("modlib.Heavy, modlib")`) loads it only when that line runs. The test methods were marked `NoInlining`; without that, the JIT may inline a small method into its caller and move the reference with it (general knowledge, unverified here). Microsoft says assemblies "are only loaded into memory if they're required" (W15) and that binding "begins when the runtime attempts to resolve a reference to another assembly" (W14, "Initiating the Bind"); neither says when the JIT does so, hence the measurement. The test ran in a console process on .NET Framework 4.8 (release key 534296, version 4.8.10008), not inside Excel; that Excel's VSTO domain behaves the same is an inference to confirm in the spike | `out/stationx-design/spike-jit/host.cs`, `modlib.cs`, `results.txt` (run 2026-12-01) |
| Probing: the runtime starts at the application base, then `[base]/[name].dll` and `[base]/[name]/[name].dll`, then the `privatePath` subdirectories, which "must be subdirectories of the application's root directory" and can be set only in the application configuration file (or `AppDomainSetup.PrivateBinPath`). A module DLL inside the add-in's folder is therefore found by name, into the default load context, with no custom loader | W14, "Locating the Assembly through Probing"; W2, "Understand the Advantages and Disadvantages of Load Contexts" |
| Outside the probing path: `LoadFrom` (load-from context) or `LoadFile` / `Load(byte[])` (no context) bring type-identity hazards ("type `MyType` cannot be cast to type `MyType`"); without context, "Dependencies are not loaded automatically" and other assemblies cannot bind to it unless `AssemblyResolve` is handled; Microsoft's advice is to relocate the assembly into the application path and load by full name | W2, "Load-From Context", "No Context", "Avoid Loading an Assembly into Multiple Contexts" |
| `AssemblyResolve` is invoked "whenever the runtime fails to bind to an assembly by name"; a handler returns `null` for names it does not recognise and must not call `Assembly.Load` inside the handler (recursion, stack overflow) | W12, "How the AssemblyResolve event works", "What the event handler should not do" |
| Binding redirects come from the application configuration file (W14, "Step 1"); for the add-in that is the single `mbiXaddin.dll.config` (W11, 7.1). A module that needs a different version of a package the host already loads (for example Newtonsoft.Json) cannot get its own redirect, and two versions in one context is the hazard W2 warns about | W2, "Avoid Loading Multiple Versions of an Assembly into the Same Context"; W11; W14 |
| A crash in module code ends Excel and can hard-disable the whole add-in; an unhandled exception during `Startup` can soft-disable it | W5, "Hard-disabled VSTO Add-ins", "Soft-disabled VSTO Add-ins" |

### 7.4 Web sources (all read on 2026-12-01)

| Id | Source | Sections used |
|---|---|---|
| W1 | Architecture of VSTO Add-ins, https://learn.microsoft.com/en-us/visualstudio/vsto/architecture-of-vsto-add-ins?view=visualstudio | "Understand VSTO Add-ins"; "Loading process" |
| W2 | Best Practices for Assembly Loading (.NET Framework), https://learn.microsoft.com/en-us/dotnet/framework/deployment/best-practices-for-assembly-loading | load contexts; "Avoid Loading an Assembly into Multiple Contexts"; "Avoid Loading Multiple Versions..." |
| W3 | Application domains (.NET Framework), https://learn.microsoft.com/en-us/dotnet/framework/app-domains/application-domains | "The benefits of isolating applications" |
| W4 | Ribbon object model overview, https://learn.microsoft.com/en-us/visualstudio/vsto/ribbon-object-model-overview?view=visualstudio | introduction ("You can also add tabs, groups, and controls to a ribbon, but only before the ribbon is loaded by the Office application"); "Set properties that become read-only" (dynamic menus are the exception; `Groups` of a tab, `Tabs`, `Position`, `Name`, `ItemSize`, `Dynamic` are read-only after load); "Common tasks" (`Visible`, `Enabled`); "Ribbon control events" (`ItemsLoading` cached until a property changes or `InvalidateControl`) |
| W5 | Re-enable a VSTO Add-in that has been disabled, https://learn.microsoft.com/en-us/visualstudio/vsto/how-to-re-enable-a-vsto-add-in-that-has-been-disabled?view=visualstudio | "Hard-disabled VSTO Add-ins"; "Soft-disabled VSTO Add-ins" (neither mentions slowness) |
| W6 | Registry entries for VSTO Add-ins, https://learn.microsoft.com/en-us/visualstudio/vsto/registry-entries-for-vsto-add-ins?view=visualstudio | "Deployment type"; "Registry entries" (`Manifest`, `\|vstolocal`); "LoadBehavior values" (3, 9, 16) |
| W7 | Service lifetimes (dependency injection), https://learn.microsoft.com/en-us/dotnet/core/extensions/dependency-injection/service-lifetimes | "Singleton" ("created either: The first time they're requested. By the developer, when providing an implementation instance directly"; disposed with the provider) |
| W8 | AppDomain.UnhandledException Event, https://learn.microsoft.com/en-us/dotnet/api/system.appdomain.unhandledexception?view=netframework-4.8 | "Remarks"; "Other events for unhandled exceptions" |
| W9 | Application.ThreadException Event, https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.application.threadexception?view=netframework-4.8 | "Examples" (comment: UnhandledException cannot prevent termination); "Remarks" (one handler only; static, detach on dispose) |
| W10 | ThreadExceptionDialog Class, https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.threadexceptiondialog?view=netframework-4.8 | class description |
| W11 | Set up configuration information for an Office solution (archived, VS 2017), https://learn.microsoft.com/en-us/previous-versions/visualstudio/visual-studio-2017/vsto/how-to-set-up-configuration-information-for-an-office-solution?view=vs-2017 | introduction; "To add a configuration file to your Office project" step 4 |
| W12 | Resolve assembly loads, https://learn.microsoft.com/en-us/dotnet/standard/assembly/resolve-loads | "How the AssemblyResolve event works"; "What the event handler should not do" |
| W13 | Add-ins are user re-enabled after being disabled (Outlook), https://learn.microsoft.com/en-us/troubleshoot/outlook/performance/add-ins-are-user-re-enabled-after-being-disabled | "Summary" ("Programs in Office 2013 and later versions provide add-in resiliency in that the apps will disable an add-in if it performs slowly"); "More information" (Event ID 45 load times, Event ID 59 with a threshold, Outlook example) |
| W14 | How the Runtime Locates Assemblies (.NET Framework), https://learn.microsoft.com/en-us/dotnet/framework/deployment/how-the-runtime-locates-assemblies | "Initiating the Bind"; "Step 1"; "Step 2"; "Locating the Assembly through Probing" |
| W15 | Assemblies in .NET, https://learn.microsoft.com/en-us/dotnet/standard/assembly/ | list "Assemblies have the following properties" ("Assemblies are only loaded into memory if they're required. If they aren't used, they aren't loaded."); "Assemblies in the common language runtime" (deployment unit: other assemblies "can be retrieved on demand") |

About slowness: W13 is an Outlook article. It says Office 2013+ programs disable slow add-ins, and its example and threshold are Outlook's. Whether Excel auto-disables a slow-starting add-in, and at what threshold, is (unverified): no Microsoft page found says so, and this machine's Application log has no Event ID 45 entry at all (checked 2026-12-01). Section 4.4 item 2 rests on W5 for exceptions; its "slow start" part rests on the guide and on W13 by analogy only.

Sources from the earlier study that were not re-read in this run (cite them as such): `out/geometry-app-study/facts-plugin-loading.md` S5 (`loadFromRemoteSources`), S6 (strong names are not security), S9 (`UnsafeLoadFrom`), S11 (CAS is not a boundary), S12 (MEF), S13 (Authenticode), S20 (Defender ASR rules), S23 (AMSI scan of assemblies in 4.8).

### 7.5 What a lazily loaded module assembly would need (facts and constraints, not design)

1. **To be found without a custom loader** it must sit in the add-in's application folder or a subfolder named after it, which means it ships inside the VSTO package and appears in the application manifest (W14; 7.1). The package takes a file in two existing ways: as a referenced assembly (listed as a dependency) or as content with `PublishState Include` (`mbiXaddin.csproj:269-279`).
2. **To stay unloaded at start-up** no module type may appear in any method that is JIT-compiled during start-up (measured in 7.3). That covers `CreateRibbonObjects`, `ThisAddIn_Startup`, `Bootstrapper.Initialize`, `AddinServices.Initialize` with its registrations, the ribbon's `InitializeServices` / `InitializeCommands`, `OnGlobalStateChanged`, every constructor of a service resolved there, and any small method the JIT could inline into them (lists in 4.4). A compile-time project reference by itself is harmless (7.3).
3. **Dependency injection**: the one container is built and most of it resolved at start-up (`mbiXaddin/Bootstrap/AddinServices.cs:52-130`; 4.2). A singleton is constructed when first requested (W7), but registering a module type in `AddinServices.Initialize` names the type and loads its assembly (measured). A module's services need a registration point that runs on first use.
4. **Shared packages**: a module must bind to the versions the host already ships (one default context, one `mbiXaddin.dll.config`; W2, W11, W14). A new package brought by a module changes the host's package set, manifest and possibly redirects, i.e. a host release.
5. **32-bit and 64-bit**: an AnyCPU managed module runs in both. Native code needs the per-architecture pattern SQLite uses (`x86\` and `x64\`, `mbiXaddin.csproj:269-279`).
6. **No unloading**: a loaded module stays loaded for the session (W3). A second `AppDomain` would make unloading possible but turns every call into a remoting call (W3), and nothing in Xadd-in uses one today (7.2).
7. **Failure containment** comes only from code: a module's crash is Xadd-in's crash (W1, W5); an exception that escapes to a background thread terminates Excel (6.1, W8).
8. **A downloaded module assembly** (the later "signed module catalogue" exit) would leave the probing path: load-from or no-context loading and an `AssemblyResolve` handler (W2, W12), plus a signature check that the asset channel does not have (5.2; earlier study S5, S9, S13, S23).
9. **Tests**: module logic meant for the net8 test projects must be free of VSTO, Office and WinForms types, as the file-link pattern requires (7.2).

## 8. Rules in the guides that a new subsystem must follow

All guides are under `mbiXaddin/GUIDE/`; line numbers are at `b3a4b11`. A rule that the code at `b3a4b11` contradicts is listed in 8.9, not here. Rules that pull against the owner's module decisions are listed in 8.10.

### 8.1 Process rules (`[Guide] Claude.md` and the review prompts)

| # | Rule | Source |
|---|---|---|
| P1 | Review the plan before any code change; for every issue explain the trade-offs, give an opinionated recommendation, and ask before assuming a direction | `[Guide] Claude.md:1` |
| P2 | The owner's preferences are the yardstick: DRY ("flag repetition aggressively"), "Well-tested code is non-negotiable", "engineered enough" (neither fragile nor premature abstraction), more edge cases rather than fewer, explicit over clever | `[Guide] Claude.md:2-7`; same list `REVIEW.md:27-35`, `MASTER INSTRUCTION.md:17-29` |
| P3 | Review in four sections, Architecture → Code quality → Tests → Performance, each with its listed checks (boundaries, coupling, data flow, single points of failure, security; organisation, DRY, error handling, debt; coverage, assertion strength, failure modes; N+1 access, memory, caching, slow paths) | `[Guide] Claude.md:8-33` |
| P4 | Every issue: concrete, with file and line; 2-3 options including "do nothing"; for each option effort, risk, impact on other code and maintenance burden; the recommendation mapped to the preferences; then ask whether the owner agrees | `[Guide] Claude.md:34-40`, `:52` |
| P5 | Do not assume the owner's priorities on timeline or scale; pause after each section for feedback | `[Guide] Claude.md:41-43` |
| P6 | Before starting, ask BIG CHANGE (up to 4 top issues per section) or SMALL CHANGE (one question per section) | `[Guide] Claude.md:45-48` |
| P7 | Number the issues and letter the options; ask with the question tool; the recommended option always first | `[Guide] Claude.md:50` |
| P8 | Give at least one concrete Before-vs-After scenario in the real VSTO/Office environment | `[Guide] Claude.md:54`, `:70` |
| P9 | The twelve technical points: dispose resources and hooks, stream instead of loading whole files; respect host and UI initialisation order; reuse project utilities, flag reinvention; UI-thread affinity; shutdown with `CancellationToken`, no deadlocks; global catchers, never an empty `catch`, no PII; robust AppData paths and database limits; English comments; release COM objects with `Marshal.ReleaseComObject`, stream for 32-bit Office; Office timing (for example icons before ribbon objects exist) | `[Guide] Claude.md:57-70` |
| P10 | All responses and interactions with the owner in Arabic (code comments stay English, P9) | `[Guide] Claude.md:73` |
| P11 | The review prompts add: no file change before the owner approves a specific issue and option; no new dependency as the default before checking the project and its current packages; an evidence contract (no reference not read in the session; confidence Confirmed / Likely / Hypothesis; a snippet of at most 10 lines; for a plan, cite section and paragraph and never invent line numbers); a cross-cutting checklist X1-X10; a definition of done | `REVIEW.md:39-60`, `:111-128`, `:191-204` |
| P12 | `MASTER INSTRUCTION.md`: never recommend on a superficial reading; label uncertain findings "Requires further investigation"; no quota hunting for issues; per file: refactor, name and location, a 3-5 line header comment, and an update of `Project_Map.md` (the one document that must let a developer understand the project without the source) | `MASTER INSTRUCTION.md:180-249`, `:251-305` |
| P13 | `Files.md`: merge helpers, interfaces and minor components into the file of the logic they serve ("High Cohesion"); keep a file separate only when it is reused elsewhere; plan first and wait for approval | `Files.md:12-20` |
| P14 | `DRY.md`: one source of truth per piece of knowledge, judged by "would they normally change for the same reason?"; also flags false DRY and over-abstraction | `DRY.md:18`, `:72-82`, `:232-258` |
| P15 | Definition of done in the review plan: MSBuild Debug green and `dotnet test tests/Core.Tests` green on every commit; one coherent commit per piece | `vivid-weaving-fairy.md:126-131` |
| P16 | Code that breaks a convention outside the audited files is not fixed in the same change: open a refactor task and leave a TODO naming the rule | `mbiXaddin — Conventions & Coding Rules.md:658-671` |

`Project_Map.md` exists and has one reviewed entry (`Core\Identity.cs`, last changed in `e230ef9`, 2026-06-25); it defines the layers "`Core` (pure logic) → `Infrastructure` (external bridges) → `UI` (ribbon & task panes)" and says `Core/` holds "Pure logic — no UI/Office/Infrastructure dependencies" (`mbiXaddin/Project_Map.md:7-8`, `:27`).

### 8.2 Start-up and lifecycle (`mbiXaddin — Startup Lifecycle Guide.md`)

| # | Rule | Source |
|---|---|---|
| S1 | Free the UI thread quickly; a pipeline failure must not block the user | `:85-88` |
| S2 | No crash in static initialisers; do not call `Application` before `ThisAddIn_Startup`; "Keep the DLL small — large DLLs slow Excel startup" | `:105-110` |
| S3 | Global handlers first, then `MessageFilter.Register()`, then `Bootstrapper.Initialize` | `:129-161` |
| S4 | A lane catches its own errors, rethrows `OperationCanceledException`, and uses `ConfigureAwait(false)`; every new lane or stage follows the boilerplate and is resolved in `ResolveCoreServices` | `:597-635`, `:1013-1054` |
| S5 | `FinalizeStartup` always sets `BootStatus.Ready`, even on error paths | `:686-698`, `:836` |
| S6 | Shutdown: Excel waits about 5 s (unverified figure); services are disposed afterwards, so handlers check `_isUIReady` | `:796-802`, `:854` |
| S7 | New service: interface + implementation, registered in `AddinServices.Initialize` after its dependencies, constructor injection, `AddinServices.Get<>()` only in the ribbon class and static helpers; background work gets a `CancellationTokenSource` and a `volatile` dispose flag; the container disposes it | `:858-922` |
| S8 | Budgets: Phase 1 < 50 ms, Phase 2 < 200 ms, pre-stages < 3 s, lanes < 12 s, Phase 5 < 100 ms; "never block the UI thread" | `:1086-1110` |

### 8.3 State and threading

| # | Rule | Source |
|---|---|---|
| T1 | All state goes through `IAddinState`; subscribers never capture a context or `Post` again; unsubscribe in `Dispose`; never block, throw or mutate state inside a handler; never keep a snapshot as a field | state guide `:185-276`, `:405-470`, `:619-710`, `:848-865`; Conventions Rule 1 `:46-100` |
| T2 | A control gates on its own lane, never on `IsBusy` | state guide `:377-387` |
| T3 | New state property: the six steps (`MutableState` + clone, snapshot, interface, service setter, use, render) | state guide `:764-845` |
| T4 | `ConfigureAwait(false)` in services, `true` or omitted in commands and UI code | Conventions Rule 9 `:468-518` |
| T5 | Cross-thread flags `volatile` (or `Interlocked`) | Conventions Rule 10 `:522-584` |
| T6 | New lanes are appended at the end of `BootLane` (bit index) | `mbiXaddin/Core/BootLane.cs:20-21` |

### 8.4 Errors, logging and user messages

| # | Rule | Source |
|---|---|---|
| E1 | Never an empty `catch`; log with specific context; rethrow or fall back | Log guide `:767-789`, `:1082-1089`; `[Guide] Claude.md:64` |
| E2 | Choose the channel: developer → `ILoggerService` (+ telemetry for errors); user action now → `DialogHelper`; persists until fixed → persistent alert (`AlertCatalog`); progress → `IStatusBarService`; sync run → pipeline session | Log guide `:848-880` |
| E3 | A `private const string SourceName` per file, passed on every call | Log guide `:109-120` |
| E4 | No PII in logs or telemetry; wrap every path in `Paths.SanitizePath()` before logging | Log guide `:791-802`, `:562-564`; Conventions Rule 4 `:202-259` |
| E5 | Severity conversions only through `SeverityMapper`; alert types only through `AlertCatalog` | Log guide `:758-763`, `:1082-1087` |
| E6 | Messages in English; user messages say exactly what to do | Log guide `:820-831`, `:1088` |
| E7 | The global handlers stay; never show a dialog, throw, or call a disposed service from inside them | Conventions Rule 6 `:328-375` |
| E8 | Top-level command handlers are wrapped (`SafeExecuteAsync`); background tasks have their own `try/catch`; `Dispose` never throws | Conventions checklist `:625-628` |

### 8.5 Reuse of the host's infrastructure

| # | Rule | Source |
|---|---|---|
| I1 | SHA-256 only through `HashUtility.Sha256Hex` | Conventions Rule 2 `:104-142`; `mbiXaddin/Core/HashUtility.cs:16` |
| I2 | HTTP only through the injected `IHttpClientService` (one pool, TLS, proxy, retry) | Conventions Rule 3 `:146-198`; `mbiXaddin/Infrastructure/Network/HttpClientService.cs:33` |
| I3 | File paths from `Paths.*`, never hard-coded; caching through `ConcurrentDictionary` or `IStorageService`, never a re-created `CacheService` | Conventions `:379-416`, `:595`; `mbiXaddin/Infrastructure/Storage/StorageService.cs:12` |
| I4 | Release every Excel COM object you obtain in `finally` (`IsComObject`, one release per get); never release `Globals.ThisAddIn.Application` | Conventions Rule 5 `:263-324` |
| I5 | Magic strings in `SystemConstants`; public API with XML doc comments; comments explain why | Conventions checklist `:635-638`; `mbiXaddin/Core/Constants/SystemConstants.cs:31` |
| I6 | No `AddinServices.Get<T>()` inside services; no circular DI dependencies | Conventions checklist `:630-633` |
| I7 | `Core` stays free of UI, Office and Infrastructure dependencies (the layer rule) | `mbiXaddin/Project_Map.md:8`, `:27` |

### 8.6 Ribbon and data-driven content

| # | Rule | Source |
|---|---|---|
| R1 | `CONTROL_KEY` must equal the `Name` of a control declared in the Ribbon Designer; a bound button's click handler belongs to `RibbonControlService` ("don't add your own") | RibbonControlService guide `[Guide] RibbonControlService.md:305-309`; `mbiXaddin/Core/Entities/RibbonControlEntity.cs:95-110` |
| R2 | Ribbon rows are loaded once and cached until a refresh; data-driven menus rebuild on open | RibbonControlService guide `:90-104`; `RibbonControlService.cs:158-167`, `:466-503` |
| R3 | "Ship the reader first, fill the cell second": a value the installed build does not recognise is dropped (for `SEMANTIC_ROLE` the whole column rule with it), so a new column or value goes live only after the build that reads it reached everyone | `[GUIDE] Menu Shape and Filters.md:225-229` |
| R4 | A size change on a top-level menu needs a restart; a structure change needs only a reopen; reader filters are never saved and are cleared by a sync and by closing Excel | Menu Shape guide `:81-87`, `:135` |
| R5 | Runtime tables (`_SYS_SYNC_STATE`, `_SYS_PIPELINE_LOG`, `_SYS_PERSISTENT_ALERTS`, `_SRC`) are written only by the engine; only a live metadata refresh may delete, never an offline or cached run ("never wipe an offline user's data"); adding an alert is one `AlertCatalog` entry | ETL guide `[GUIDE] ETL & Data-Driven System (Dual-Perspective).md:35-42`, `:51`, `:107-109`, `:121-123` |
| R6 | Every string written to a ribbon `Label`, `ScreenTip` or `SuperTip` passes `RibbonText.Clamp` (Office rejects more than 1,024 characters) | `mbiXaddin/Core/UI/RibbonButtonView.cs:56-80` |
| R7 | Command buttons share one click throttle, `ClickThrottle` (3 s) | `mbiXaddin/Core/UI/ClickThrottle.cs:1-39` |
| R8 | A control whose `Enabled` has an owner is listed in `HasOwner`, or the required-update release force-enables it; tabs are activated through `ActivateTabSafely`, and a tab is left before it is hidden | `mbiXRibbon.cs:738-745`, `:819-824`, `:1042-1065`, `:1301-1306` (sections 1.4 and 2) |
| R9 | Words shown by commands come from one shared copy (`CommandDialogCopy`), in the owner's voice | `mbiXaddin/Core/UI/CommandDialogCopy.cs:13-31` |

### 8.7 Tests

| # | Rule | Source |
|---|---|---|
| Q1 | Testing is non-negotiable; prefer too many tests | `[Guide] Claude.md:4`; `MASTER INSTRUCTION.md:22` |
| Q2 | Tests are net8 projects that compile linked copies of pure source files, so testable logic must sit in files with no VSTO, Office or WinForms dependency (`Core/UI` exists for this reason) | `tests/Core.Tests/Core.Tests.csproj:4`, `:25-33`; `tests/UI.Tests/UI.Tests.csproj:4`, `:24-31`; `mbiXaddin/Core/BootLane.cs:8-12`; `CommandDialogCopy.cs:32-33` |
| Q3 | State tests wait for the event explicitly (no sleeps); the service delivers synchronously when there is no UI context | state guide `:424-437`, `:714-760` |

### 8.8 Documentation

| # | Rule | Source |
|---|---|---|
| D1 | Every comment in English | `[Guide] Claude.md:66`, `:69`; `MASTER INSTRUCTION.md:27` |
| D2 | A 3-5 line header comment per file (what, role, why separate) | `MASTER INSTRUCTION.md:277-281` |
| D3 | Update `Project_Map.md` for each reviewed file | `MASTER INSTRUCTION.md:283-300` |

### 8.9 Guide statements the code at `b3a4b11` contradicts (the code wins)

| Guide | Statement | Code |
|---|---|---|
| `[GUIDE] RibbonContentBuilder.md` (whole guide), Conventions Rule 8 (`:420-464`) | Six entry points (`Fill`, `FillSources`, `FillWithSources`, `FillFromTable`, `FillFromQuery`, `FillCustom`), `IRibbonItemDescriptor`, `CustomMenuItem`, `QueryMenuConfig` | Only `Fill` remains; the toolkit "had no callers after the ribbon systems were unified onto RibbonControlService + LibraryMenuBuilder, and were removed"; `IRibbonItemDescriptor` exists in no source file (`RibbonContentBuilder.cs:32-35`, `:113-153`; `git grep IRibbonItemDescriptor b3a4b11` hits guides only) |
| `[Guide] RibbonControlService.md:597-616` | Tags and classes `ExportEntity`, `DownloadService`, `OpenView` | The router accepts `Download`, `Stream`, `Export`, `UpdateTable` only; the aliases were removed (`ActionRouter.cs:102`, `:124-128`) |
| `Bugs.md:1-3` | Removing the aliases is "deferred" until the sheets are updated; the final list includes `OpenView` for opening a task pane | Already done in code (`ActionRouter.cs:124-128`); `OpenView` is not implemented (section 1.3) |
| Startup guide `:406-440`, `:323-383` | Three lanes; a service list naming services that no longer exist | Four lanes; the current list (section 4.1) |
| Startup guide `:815`; Log guide `:56-59`, `:149`; ETL guide `:127` | Logs under `%LocalAppData%\MBI Corp\...` or `%LocalAppData%\mbiXaddin\Logs`; database under `%LOCALAPPDATA%` | Logs `%LOCALAPPDATA%\MBI\mbiXaddin\Logs`; database under roaming `%APPDATA%\MBI\mbiXaddin\Data` (`Paths.cs:28-36`, `:71-72`) |
| Startup guide `:112-117`; Conventions Rule 6 `:344-347`; `ThisAddIn.cs:248-249` | The global handlers stop an uncaught exception from hard-disabling the add-in; Excel's start-up threshold "≈ 60s" | The UnhandledException handler cannot prevent termination (W8, W9); no Microsoft source found for Excel's threshold (W13 is Outlook's), so the figure is (unverified) |
| Log guide `:604-612`, `:636-645` | WPF-style dialog, `UIDispatcher`, `IProgressScope` | Section 6.6 |
| `Project_Map.md:7` | "32-bit Office host" | AnyCPU with x86 and x64 native SQLite; the add-in runs in both (`mbiXaddin.csproj:23`, `:269-279`) |
| `mbiXRibbon.cs:1286-1288` (a code comment) | `btnDiesel` rows use `ACTION_CLASS=ExportService` | `ExportService` is no longer routed (`ActionRouter.cs:124-128`); what the live sheet holds was not checked (unverified) |

### 8.10 Guide rules that pull against the owner's module decisions (facts for the design, not resolutions)

1. **"Register every new service in `AddinServices.Initialize`"** (Startup guide `:870-879`; Conventions checklist `:632`) against **"nothing loaded at start-up"**: registering a module type in that method loads the module's assembly at start-up (measured, 7.3). The guide has no lazy-registration pattern.
2. **"`AddinServices.Get<>()` only in the ribbon class and static helpers"** (Startup guide `:897-900`; Conventions `:631`) against a module host that must create module services on first use: whatever creates them is either the ribbon, a static helper, or a factory injected at start-up.
3. **"Keep the DLL small"** (Startup guide `:110`) against built-in modules: every module compiled into `mbiXaddin.dll` grows the one assembly that loads at start (7.1).
4. **Data-driven first** (ETL guide `:3-6`; Menu Shape guide `:5`) against **per-user enablement**: the authoring sheets are published once for everybody and `SYS_RIBBON_CONTROLS` has no user or tier column (section 1.1, 5.1); a new authoring sheet means a new tab id in the embedded `endpoints.json`, which "requires a rebuild" (`mbiXaddin/Core/endpoints.json:9`, `:25-33`), and then R3 applies.
5. **One shared toggle helper** (owner's decision) meets **P13 / P14**: the helper is reused by two tabs and the region policy, which by `Files.md` justifies a place of its own, and by `DRY.md` is one piece of knowledge ("leave the tab before hiding it", written today at `mbiXRibbon.cs:1024-1026` and `:1303-1304`).

## 9. Open technical questions a spike must settle

Each question names the facts it rests on and what would settle it. Effort figures are estimates.

### 9.1 Loading and start-up

1. **Is the module really absent at start-up inside Excel?** The console test (7.3) says a referenced assembly loads only when a method naming its types is compiled. Confirm it in Excel's VSTO domain, 32-bit and 64-bit: list `AppDomain.CurrentDomain.GetAssemblies()` at the end of `FinalizeStartup` (`Bootstrapper.cs:618-706`) and again after the first module click. Also record which assemblies the host itself loads before the first click (unmeasured, 4.2). Estimate: half a day.
2. **What does the first open cost?** Assembly load, JIT of the shell and the module, and window creation, measured cold on both bitnesses, so that the "start-up budget" in the owner's decision gets a number. Today's logged baselines: core orchestration 62-84 ms, phase-0 tile read 87-334 ms, pipeline 22 s (4.3). Estimate: half a day.
3. **How do module services get created without a start-up registration?** The one container is built at start (`AddinServices.cs:52-130`); registering a module type there loads the module (7.3, 8.10 item 1); `AddinServices.Get<>()` is allowed only in the ribbon and static helpers (8.10 item 2). Options to compare: a second container built on first use, a factory interface registered at start that names no module type, plain construction by the module from host services handed over through a host-owned contract, or the ribbon's existing pattern `ActivatorUtilities.CreateInstance<T>(AddinServices.Provider, ...)` (`mbiXRibbon.cs:220-234`) moved from `InitializeCommands` into a handler that first runs on the module's first click. Settle which one keeps rule S7 and the "no module type at start-up" fact both true. Estimate: 1 day.
4. **How does a module assembly reach the package?** A project reference adds it as a manifest dependency; content with `PublishState Include` is the other way (7.1). Settle which one the release workflow and the updater's purge-and-reinstall (`UpdateService.cs:303-312`) carry correctly, and that `VSTOInstaller` installs it on a clean machine. Estimate: half a day.
5. **Can a guard catch a start-up reference before it ships?** For example a test that inspects which methods reachable from `ThisAddIn_Startup` name module types, or a Debug-build assertion at `FinalizeStartup` that no module assembly is loaded. Estimate: half a day.

### 9.2 The ribbon: the Module tab and its groups

6. **One helper for three call sites.** The Repository toggle, a Module toggle and the country-tab policy all "leave the tab before hiding it" (2; `mbiXRibbon.cs:1024-1026`, `:1301-1313`). Prove the helper on both toggles plus the region policy, including the deferred-init path where `RibbonUI` is null for up to about 30 s (`mbiXRibbon.cs:935-983`, `:1042-1065`). How to test it when the net8 tests cannot reach VSTO types (Q2): extract the decision as pure code, as `RibbonButtonView` does. Estimate: 1 day.
7. **Who owns each group's `Visible` and `Enabled`?** The toggle owns the tab; module policy owns each group (2, last bullets). Prove three interactions: the first-run boot presentation re-shows a group hidden while it runs (1.4 consequence 3); the required-update release force-enables a control not in `HasOwner` (1.4 consequence 2); `RefreshDynamicRibbon` re-asserts the lock after a rebind (`mbiXRibbon.cs:705-717`). Estimate: half a day.
8. **Runtime visibility of a designer tab placed before Insert.** Confirm that toggling `RibbonTab.Visible` and `RibbonGroup.Visible` after load works for the new tab and that `ActivateTabSafely` reaches it (W4 says `Visible` is settable at run time; `Groups`, `Tabs` and `Position` are not). Estimate: 2 hours.

### 9.3 Enablement, plans and the kill switch

9. **Where does "per-user enablement" live?** Facts: `SYS_RIBBON_CONTROLS` has no user or tier column and is published once for everybody (1.1, 8.10 item 4); the signed licence answer carries no module field (3.2); no settings store is in use (`Properties/Settings.settings` is empty; the registry is used only by the fingerprint and the updater, section 2); "not remembered across restarts" is the pattern for the toggle (owner's decision; Menu Shape guide `:135`). Settle what "per user" means (this Windows user, or this licensed account) and therefore the store, and its offline behaviour within the 7-day grace (3.5). Estimate: 1 day, plus an owner decision.
10. **A kill switch without a release.** None exists (5.1). The candidates and their facts: rows of `SYS_RIBBON_CONTROLS` reach only bound buttons and data-driven menus, not groups or tabs (5.1); `version.json` `isRequired` locks the whole ribbon (5.1); a new authoring sheet needs one rebuild to add its tab id (`endpoints.json:9`, `:25-33`) and then R3; a field in the signed licence must change server and client in lockstep (`LicenseService.cs:353-356`); a file in `assets_map.json` has no signature (5.2). Prove the chosen one hides or disables a module's group and refuses to open its window at the next start and on reconnect, and decide what the cached value does offline. Estimate: 1-2 days.
11. **Plan gating while the tier moves.** The tier is Free at start, the cached tier seconds later, the live tier within about 30 s (3.5). Settle what the Module tab shows in those seconds and what happens to an open module window after a mid-session downgrade, mirroring `IsActive && Tier >= required` on every `IAddinState.Changed` (3.6). Estimate: half a day.

### 9.4 The window shell inside Excel

12. **A modeless top-level form owned by Excel.** The only precedent opens a `Form` with no owner (6.4); the parent handle in use is `Application.Hwnd` through `DialogHelper.GetExcelOwner()` (`DialogHelper.cs:288-299`). Prove: stays above Excel and minimises with it; behaviour with several workbook windows; keyboard (Tab, accelerators, Escape) inside a modeless form while Excel runs the message loop; per-monitor DPI; 32-bit and 64-bit. Estimate: 1-2 days.
13. **Exceptions in the shell.** No `Application.ThreadException` handler exists and only one can be attached per domain (6.1, W9); an exception that escapes on a background thread ends Excel (W8). Throw from a click handler in the modeless form and observe (WinForms dialog, crash, or nothing), then settle the containment: a guard per handler in the shell, a single `ThreadException` handler owned by the host, or both. Estimate: half a day.
14. **Shutdown with the window open.** Shutdown tears down the ribbon, then the services (`ThisAddIn.cs:283-310`); a guide figure says Excel waits about 5 s (S6, unverified). Settle the order in which the shell closes its window and its module, so nothing touches a disposed service. Estimate: half a day.
15. **Size and position memory.** No store exists (item 9). Settle where bounds are kept (a file under `Paths.LocalRoot`, which the updater does not purge, `UpdateService.cs:303-312`, `:480-494`; or the registry) and how a position on a monitor that is gone is corrected. Estimate: half a day.

### 9.5 Size, telemetry and the later exits

16. **Size budget.** Measure the Release package (today's Debug output: `mbiXaddin.dll` 1.3 MB; the folder about 15 MB with `.xml` and `.pdb` files, local artefact) and set a module budget against it (S2, 8.10 item 3). Estimate: 2 hours.
17. **Telemetry and logs for modules.** Every `LogError` leaves the machine (6.3); choose module `SourceName` values and usage events with no PII (E3, E4). Estimate: 2 hours.
18. **Later exits.** A downloaded, signed module would need load-from or no-context loading, an `AssemblyResolve` handler, and a signature step the asset channel lacks (7.5 item 8); a separate add-in for a product sold alone would get its own domain and could use `LoadBehavior` 16 (W1, W6). Keep the module contract free of anything that blocks either; nothing to build now.
