# mbiXaddin UI / Design System Audit

**Repository audited:** `C:/Users/User01/source/repos/mbiXaddin`  
**Scope:** Read-only discovery of existing Add-in UI for the future unified MbiX Design System.  
**Date:** 2026-08-09  
**Auditor:** Kimi Code CLI  

> **Audit charter:** This document records what exists. It does **not** redesign the Add-in, copy the Website or mbi-lab visual system into it, normalize native Windows/Office controls, or recommend production changes.

---

## 1. Executive Summary

The mbiXaddin is a VSTO Excel Add-in targeting **.NET Framework 4.8**. Its UI layer is built entirely on **WinForms** and the **VSTO Ribbon Designer API**; there is **no WPF/XAML** and **no WebView2**. A single legacy `WebBrowser` control (IE/Trident) is used inside one developer-only task pane to render inline-generated HTML/CSS.

The codebase already shows evidence of a maturing, intentionally-consolidated **Add-in Dialog Profile**: a shared `FluentDialog` base, `DialogTheme` token file, and `FluentButton` control. However, that profile stops at the dialog boundary. Task panes, the full-window log viewer, the ETL Inspector HTML surface, and the Ribbon each carry their own visual systems, producing parallel palettes and several duplicated constants.

Key findings:

| Area | Finding |
|------|---------|
| **Stack** | VSTO 4.0 / Excel, .NET 4.8, WinForms, VSTO Ribbon Designer, legacy `WebBrowser`. |
| **Surfaces** | 1 Ribbon, **4 top-level task-pane destinations** (Data Explorer, ETL Inspector, User Guide hosting Schema Guide, Required Update), 1 full-window log viewer, 3 custom Fluent dialogs, Excel worksheet tables, status bar, notification menu. |
| **Dialog contract** | Partially formed (`FluentDialog` + `DialogTheme` + `FluentButton`) but subclasses still diverge in title typography, border color, button sizing, and focus handling. An independent **Success** dialog role is not yet fully established; positive messages currently route through the **Information** path. |
| **Task pane profile** | Not yet justified as unified; hosted views use three different theme systems (`SystemColors`, `DialogTheme`, `EtlStyles.css`). The Log Viewer is not a hosted task-pane view; it is an **ADD-IN WINDOW PROFILE** surface launched in a standalone Form. |
| **Data grids** | All native WinForms `DataGridView` or `ListView`; no third-party grid library. Each grid duplicates configuration. |
| **Visual foundation** | `#217346` is the **Excel host accent**, not the confirmed global MbiX brand color. The future global `brand` palette is pending finalization (preferred direction based on mbi-lab green). Three neutral/semantic scales coexist; custom owner-drawn surfaces lack full high-contrast support, while native task-pane grids inherit partial Windows high-contrast behavior through `SystemColors`. |
| **Accessibility** | Major gaps: no `AccessibleName` on custom owner-drawn controls, custom close button is not keyboard-focusable, tab order is implicit, color-only status dots in HTML. |
| **Global candidates** | State-machine semantics across axes (health: `ready`/`warning`/`error`; activity: `checking`/`syncing`/`downloading`/`loading`; availability: `enabled`/`disabled`), dialog layout contract, and icon-state mapping are the strongest cross-product concepts. |

---

## 2. Technology Stack

### 2.1 .NET / Project Versions

| Source | Value |
|--------|-------|
| `Directory.Build.props` | `addinVersion = 1.0.1.76` |
| `version.json` | `1.0.1.74` (client-facing update manifest) |
| Main add-in `.csproj` | `TargetFrameworkVersion = v4.8` |
| Test projects | 9 × `net8.0`, 1 × `net48` |

### 2.2 VSTO / Office

| Aspect | Detail |
|--------|--------|
| Host | Microsoft Excel |
| Runtime | VSTO 4.0 (`VSTO40` constant, `Microsoft.VSTORuntime.4.0` bootstrapper) |
| Add-in entry | `ThisAddIn.cs` / `ThisAddIn.Designer.cs` / `ThisAddIn.Designer.xml` |
| Ribbon | `mbiXRibbon.cs` / `mbiXRibbon.Designer.cs` / `mbiXRibbon.resx` |
| Office interop | `Microsoft.Office.Core` + `Microsoft.Office.Interop.Excel` via COM reference |
| Office version | `OfficeVersion="15.0"` in project flavor; debugs against Office 16.0 (`excel.exe`) |
| Load behavior | `LoadBehavior = 3` |

### 2.3 UI Technologies Discovered

| Technology | Used? | Where |
|------------|-------|-------|
| C# / .NET 4.8 | Yes | Entire add-in |
| VSTO Ribbon Designer API | Yes | `mbiXRibbon.Designer.cs` |
| WinForms | Yes | All dialogs, task panes, custom controls |
| WPF / XAML | **No** | No `.xaml` files found |
| Custom Task Panes | Yes | `TaskPaneManager` + `HostControl` |
| WebView2 | **No** | |
| Legacy `WebBrowser` (IE/Trident) | Yes | `EtlInspectorView` only |
| Embedded HTML/CSS/JS | Yes | Inline C# strings only (`EtlStyles.cs`, `EtlConsoleBuilder.cs`, `EtlInfoBuilder.cs`) |
| Custom controls | Yes | `FluentDialog`, `ModernDialog`, `FluentButton`, `LicenseActivationDialog`, `FileListDialog` |
| Third-party UI libraries | **No** | No DevExpress, Telerik, Infragistics, etc. |
| Third-party icon rendering | Yes | `Svg` NuGet package for SVG→Bitmap |
| Installer | ClickOnce / VSTO | `.vsto` manifest + `setup.exe` + GitHub Release zip |

### 2.4 Notable Package References

| Package | UI Relevance |
|---------|--------------|
| `Svg 3.4.7` | Ribbon icon rendering from SVG |
| `ExCSS 4.2.3` | CSS parsing (not rendering) |
| `Newtonsoft.Json 13.0.4` | Manifest / state serialization |
| `System.Data.SQLite` / `Stub.System.Data.SQLite.Core.NetFramework` | Local SQLite data store |
| Microsoft.Extensions DI / Logging / Options | Infrastructure (not UI) |

---

## 3. UI Surface Map

### 3.1 Excel Ribbon (`mbiXRibbon`)

| Attribute | Value |
|-----------|-------|
| Surface name | `mbiXRibbon` |
| Purpose | Primary command surface for the add-in |
| Technology | VSTO Ribbon Designer (`RibbonBase`) |
| Entry file/class | `mbiXRibbon.Designer.cs` / `mbiXRibbon.cs` |
| Parent host | Microsoft Excel |
| Modal/non-modal | Non-modal |
| Reusable? | Singleton per Excel instance |
| Native/custom? | Custom VSTO ribbon using Office Fluent UI conventions |
| Main controls | 4 tabs, 12+ groups, ~35 buttons/menus/dropdowns |

**Tabs:**

| Tab | Purpose |
|-----|---------|
| `tabRateX` | Operational commands (Profile, Region, BOQ, Resources, Procurement, Third Parties, Hydrocarbon/Energy) |
| `tabRepository` | Document/code libraries (Eurocode, country groups) |
| `tabEgypt` | Egypt-specific content |
| `tabGCC` | GCC country content |

### 3.2 Custom Task Pane Destinations

Hosted inside a VSTO `CustomTaskPane` via `HostControl` + `TaskPaneManager`. The Add-in exposes **four top-level destinations**; `SchemaGuidePanel` is nested inside `UserGuideView` rather than being a separate top-level destination.

| Surface | Purpose | Entry Class | Modal? | Reusable? | Native/Custom | Main Controls |
|---------|---------|-------------|--------|-----------|---------------|---------------|
| Data Explorer | Browse SQLite tables, preview rows, export | `DataExplorerPanel` | Non-modal | Cached per window | Custom UserControl | `ComboBox`, `DataGridView`, `Button`, `Label` |
| ETL Inspector | Developer ETL diagnostics (fleet console + entity info) | `EtlInspectorView` | Non-modal | Cached | Custom UserControl | Custom tab bar, `ComboBox`, `WebBrowser` |
| User Guide (hosts Schema Guide) | System table documentation | `UserGuideView` + `SchemaGuidePanel` | Non-modal | Cached | Custom UserControl | `ComboBox`, `TabControl`, `DataGridView`, `SplitContainer`, `TextBox` |
| Required Update | Mandatory update prompt | `SimpleUpdateView` (`UpdateRequiredView.cs`) | Non-modal | Cached | Custom UserControl | `Button`, `Label`s, `TableLayoutPanel` |

The **Log Viewer** is implemented as a `UserControl` but is launched in a standalone Form via `LogViewerPanel.ShowWindow()`; see §7 (Full Windows / Forms).

### 3.3 Modal Dialogs

| Surface | Purpose | Base Class | Modal? | Main Controls |
|---------|---------|------------|--------|---------------|
| `ModernDialog` | Fluent MessageBox replacement | `FluentDialog` | Yes | Title, severity icon, message, `FluentButton`s |
| `LicenseActivationDialog` | Subscription / device activation | `FluentDialog` | Yes | HWID `TextBox`, plan picker `ListBox`, `LinkLabel`, `FluentButton`s |
| `FileListDialog` | Outcome manifest (files updated/downloaded/failed) | `FluentDialog` | Yes | Owner-drawn header/list, `FluentButton` OK |
| `DialogHelper` (Classic) | Fallback native `MessageBox` | — | Yes | Native Windows message box |

### 3.4 Notification & Status Surfaces

| Surface | Purpose | Technology |
|---------|---------|------------|
| `StatusBarService` | Excel status-bar messages + ASCII progress bars | VSTO / Office interop |
| `NotificationPresenter` | Ribbon dropdown menu listing pending notices | Ribbon `RibbonMenu` |
| `RibbonButtonView` + command classes | Ribbon button labels/tooltips reflecting subscription/data/update/icon/asset state | VSTO Ribbon |

### 3.5 Excel-Specific / Worksheet UI

| Surface | Purpose | Technology |
|---------|---------|------------|
| `WorksheetRenderer` | Renders data tables to Excel worksheets | Excel `Worksheet` + `ListObject` |
| `ExportEngine` | Exports entity data with filtering/views | Excel interop |
| `DownloadEngine` | Downloads files and opens them | System dialogs + Excel/browser |

### 3.6 File / Source Selectors

| Surface | Purpose | Technology |
|---------|---------|------------|
| `SaveFileDialog` | Export filtered log entries | Native `System.Windows.Forms.SaveFileDialog` |
| Plan picker dropdown | Plan selection in license dialog | `ToolStripDropDown` + owner-drawn `ListBox` |

---

## 4. Surface Technology Matrix

| Surface | Technology | Parent Host | Modal? | Reusable? | Native/Custom | Density | Potential Classification |
|---------|------------|-------------|--------|-----------|---------------|---------|--------------------------|
| Excel Ribbon | VSTO Ribbon Designer API | Excel | Non-modal | Singleton | Office-native (custom content) | Comfortable | **OFFICE-NATIVE** |
| Data Explorer | WinForms UserControl | Custom Task Pane | Non-modal | Yes | Custom | Compact/dense | **ADD-IN TASKPANE PROFILE** |
| ETL Inspector | WinForms + `WebBrowser` HTML | Custom Task Pane | Non-modal | Yes | Custom | Compact | **ADD-IN TASKPANE PROFILE** / **PRODUCT-SPECIFIC** |
| Log Viewer | WinForms UserControl in own Form | Standalone Form | Non-modal | Yes | Custom | Dense | **ADD-IN WINDOW PROFILE** |
| User Guide (hosts Schema Guide) | WinForms UserControl | Custom Task Pane | Non-modal | Yes | Custom | Compact | **ADD-IN TASKPANE PROFILE** |
| Required Update | WinForms UserControl | Custom Task Pane | Non-modal | Yes | Custom | Comfortable/compact | **ADD-IN TASKPANE PROFILE** |
| ModernDialog | WinForms `FluentDialog` | Excel (modal) | Modal | Yes | Custom | Comfortable | **ADD-IN DIALOG PROFILE** |
| License Activation | WinForms `FluentDialog` | Excel (modal) | Modal | Yes | Custom | Comfortable | **ADD-IN DIALOG PROFILE** |
| File List Dialog | WinForms `FluentDialog` | Excel (modal) | Modal | Yes | Custom | Compact | **ADD-IN DIALOG PROFILE** |
| Status Bar | Excel status bar | Excel | Non-modal | Service | Office-native | — | **OFFICE-NATIVE** |
| Notification Menu | Ribbon `RibbonMenu` | Excel Ribbon | Non-modal | Yes | Office-native | — | **OFFICE-NATIVE** |
| Exported Excel Tables | Excel `ListObject` | Excel worksheet | Non-modal | Engine | Office-native | Dense | **OFFICE-NATIVE** |
| System MessageBox | Native Win32 | Windows | Modal | System | Windows-native | — | **WINDOWS-NATIVE** |
| SaveFileDialog | Native Win32 | Windows | Modal | System | Windows-native | — | **WINDOWS-NATIVE** |

---

## 5. Dialog Family Audit

### 5.1 Shared Chrome (`FluentDialog`)

All three custom dialogs inherit from a single base class that provides:

| Feature | Implementation |
|---------|----------------|
| Border | `FormBorderStyle.None` |
| Rounded corners | DWM `DWMWCP_ROUNDSMALL` + owner-drawn 6 px radius border |
| Drop shadow | DWM frame extension (`DwmExtendFrameIntoClientArea`) |
| Fade-in | Opacity timer (14 ms tick, +0.14 opacity) |
| Close button | Owner-drawn 28×28 glyph, hover turns red/white |
| Drag | Mouse-down in `DragRegionBottom` drags window |
| Escape | `KeyPreview = true`; Escape → `OnCloseRequested()` |
| Outside-click buzz | Low-level mouse hook + `WM_NCACTIVATE`; shake + beep + red border flash |
| Product signature | Bottom-left muted product mark (`Identity.Product`) in 22 px band |

### 5.2 Per-Dialog Comparison

| Attribute | `ModernDialog` | `FileListDialog` | `LicenseActivationDialog` |
|-----------|----------------|------------------|---------------------------|
| Purpose | MessageBox replacement | File outcome manifest | Subscription activation |
| Title color | Accent (severity-driven) | Body black (`#323232`) | Accent primary green |
| Title font | `Segoe UI Semibold 13f Bold` | `Segoe UI Semibold 13.5f Regular` | `Segoe UI Semibold 13.5f Bold` |
| Icon | 40×40 severity vector icon | None | None |
| Border color/width | Accent / 1.5 px | `WindowBorder` / 1 px | `WindowBorder` / 1 px |
| Body font | `Segoe UI 9.5f` | `Segoe UI 9.5f` | `Segoe UI 9f` captions |
| Buttons | `FluentButton`s 84×28 | Single OK 96×30 | `FluentButton`s 84×28 |
| Button alignment | Right (RTL-aware) | Bottom-right | Right (footer panel) |
| Default button | `AcceptButton` + focus on show | `AcceptButton = OK` | `AcceptButton = Send`; focus on show |
| Cancel behavior | `DialogResult.Cancel` | Just `Close()` | Just `Close()` |
| Start position | `CenterParent` | `CenterScreen` | `CenterParent` |
| Signature band | Reserved | Reserved | **Not reserved** — docked footer may overlap |
| Buzz | Enabled | Disabled (`SuppressBuzz = true`) | Temporarily suppressed during dropdown |
| Sound | `SystemSounds` by severity | None | None |

### 5.3 Implicit Dialog Contract

The Add-in has the **beginnings** of an Add-in Dialog Contract, but it is not fully enforced:

- ✅ Shared base chrome (`FluentDialog`).
- ✅ Shared token file (`DialogTheme`).
- ✅ Shared primary/secondary button (`FluentButton`).
- ✅ DWM rounded corners + shadows.
- ✅ Product signature band (when respected).
- ❌ Title typography not unified across subclasses.
- ❌ Border color/width not unified.
- ❌ Icon treatment inconsistent (only `ModernDialog` has an icon).
- ❌ Button sizing diverges (`FileListDialog` 96×30 vs `DialogTheme` 84×28).
- ❌ Close result behavior inconsistent (`ModernDialog` returns `Cancel`; others do not).
- ❌ Focus initialization inconsistent.

**Verdict:** An implicit contract exists but needs formalization and enforcement.

---

## 6. Task Pane UI Audit

### 6.1 Host Infrastructure

| Component | Finding |
|-----------|---------|
| `TaskPaneManager` | One `CustomTaskPane` per Excel HWND; default width **420 px**, docked right |
| `HostControl` | Root `UserControl` inside each pane; caches views and switches them |
| Host design size | `400×700` (slight mismatch with 420 px default width) |

### 6.2 Per-View Audit

`SchemaGuidePanel` is nested inside `UserGuideView`; together they form one top-level destination. `LogViewerPanel` is not a hosted task-pane view (see §7).

| View | Header Height | Width Assumption | Scrolling | Theme System |
|------|---------------|------------------|-----------|--------------|
| `DataExplorerPanel` | Toolbar 62 px | ~400–420 px | Grid scrolls; root no `AutoScroll` | `SystemColors` |
| `EtlInspectorView` | Tab bar 34 px + entity bar 36 px | ~350–420 px | Browser scrolls | Inline `EtlStyles.css` |
| `UserGuideView` (hosts `SchemaGuidePanel`) | Header 56 px + workflow banner 80 px | ~360+ px | Depends on child; grids scroll | `SystemColors` + hard-coded priority colors |
| `SimpleUpdateView` | Auto-sized header | Responsive down to 350 px | Root `AutoScroll = true` | `DialogTheme` |

### 6.3 Task Pane Family Comparison

| Issue | Evidence |
|-------|----------|
| **No shared task-pane theme** | `SystemColors`, `DialogTheme`, and `EtlStyles.css` each define surfaces/accents independently. (The Log Viewer's `ViewerTheme` belongs to the separate ADD-IN WINDOW PROFILE.) |
| **Scrolling inconsistent** | Only `SimpleUpdateView` sets root `AutoScroll`; others rely on child controls. |
| **Width assumptions vary** | `SimpleUpdateView` is responsive; hosted task panes target ~350–420 px. |
| **Tab implementations differ** | `SchemaGuidePanel` uses `TabControl`; `EtlInspectorView` has custom label tabs; `UserGuideView` uses `ComboBox`. |
| **Status sections differ** | Footer label, facts card, stats pills, HTML badges. |
| **Sticky header heights not standardized** | 34, 36, 56, 62, 80 px. |
| **Table behavior inconsistent** | Auto-size vs fixed columns vs owner-draw vs HTML table. |

### 6.4 Is a Dedicated Task Pane Profile Justified?

**Yes**, but only after resolving the theme fragmentation. Evidence:

- Task panes share a narrow (~350–420 px) host.
- They need compact density.
- They share an Office-hosted context where native `SystemColors` are appropriate.
- However, `LogViewerPanel` is architecturally a full window, not a task pane.

**Recommendation:** Define an **ADD-IN TASKPANE PROFILE** for the 350–420 px hosted views, and a separate **ADD-IN WINDOW PROFILE** for the standalone `LogViewerPanel`.

---

## 7. Full Windows / Forms Audit

Only one true full-window form exists beyond dialogs: the **Log Viewer**.

| Attribute | Finding |
|-----------|---------|
| Entry | `LogViewerPanel.ShowWindow()` creates a 1400×820 `Form` |
| Chrome | Standard Windows Form chrome (`FormBorderStyle` default), maximizable, taskbar icon |
| Toolbar/header | Top bar: file `ComboBox` + Open Folder / Refresh / Export buttons |
| Filters/selectors | Level checkboxes, Source/Table combos, search `TextBox`, "Group similar" checkbox |
| Grid region | Owner-drawn `ListView` (Details) |
| Bottom status | Status label + detail `TextBox` (140 px high) |
| Sizing/resizing | `TableLayoutPanel`-based; resizable |
| Keyboard navigation | Standard `ListView`; no custom shortcuts |
| Selection | Single-select; drives detail pane |
| Scrollbars | Native `ListView` vertical scroll; horizontal scroll implicit via column widths |

**Profile classification:** The Log Viewer cannot share a single profile with the narrow task panes. It justifies an **ADD-IN WINDOW PROFILE**.


## 8. Data Grids / Tables

### 8.1 Inventory

| # | Surface | Technology | Purpose |
|---|---------|------------|---------|
| 1 | Data Explorer | `DataGridView` | Browse/preview SQLite tables |
| 2 | Schema Guide (4 tabs) | `DataGridView` | Schema documentation |
| 3 | Log Viewer | `ListView` (Details, owner-drawn) | Development log viewer |
| 4 | ETL Inspector | `WebBrowser` + HTML `<table>` | ETL console / info tables |
| 5 | License Activation plan picker | Owner-drawn `ListBox` | Plan selection |
| 6 | Excel exports | `WorksheetRenderer` / `ExportEngine` → `ListObject` | Exported data tables |

### 8.2 `DataExplorerPanel` Grid

| Attribute | Value |
|-----------|-------|
| Technology | `System.Windows.Forms.DataGridView` bound to `DataTable` |
| Read-only | Yes |
| Selection | `CellSelect`, single-select |
| Row height | 22 px |
| Header height | 28 px |
| Row header width | 40 px |
| Alternating rows | `SystemColors.ControlLightLight` |
| Column sizing | `AutoSizeColumnsMode.AllCells` then cap at 200 px, min 50 px |
| Sorting/filtering | None |
| Editing | None |
| Empty state | `_lblInfo` text turns `IndianRed` |
| Loading state | Overlay spinner label "● Loading..." |
| Pagination/virtualization | None; hard preview cap of 200 rows |
| Export | Full table to Excel `ListObject` via `WorksheetRenderer` |

### 8.3 `SchemaGuidePanel` Grid

| Attribute | Value |
|-----------|-------|
| Technology | `DataGridView` per tab, manually populated |
| Read-only | Yes |
| Selection | `FullRowSelect`, single-select |
| Row height | 22 px |
| Header height | 26 px |
| Row headers | Hidden |
| Columns | Fixed pixel widths (Column 115, Req 35, Type 60, Role 150) |
| Priority colors | Hard-coded R/I/U colors (red/orange/yellow) |
| Sorting/filtering | None |
| Editing | None |

### 8.4 `LogViewerPanel` Grid

| Attribute | Value |
|-----------|-------|
| Technology | `ListView` (Details), `OwnerDraw = true` |
| Columns | Time 76, Level 70, Source 130, Table 140, Message 620, Count 60 |
| Row height | 24 px |
| Selection | `FullRowSelect`, single-select |
| Sorting/filtering | In-memory filtering by level/source/table/search; no sorting |
| Editing | None |
| Empty state | Status label "No entries match the current filter" |
| Loading | Parse on thread-pool, UI updated via `Invoke` |
| Export | Current filtered view to `.txt`/`.log` |
| Visual | Owner-drawn pills/chips, level-colored rows, green-tint selection |

### 8.5 ETL Inspector HTML Tables

| Attribute | Value |
|-----------|-------|
| Technology | Generated HTML `<table>` inside `WebBrowser` |
| CSS | Hand-written IE-compatible CSS from `EtlStyles.cs` |
| Font size | 11.5 px data, 11 px headers |
| Header background | `#F3F3F3` |
| Row hover | `#F5F5F5` (standard), `#EFF6FC` (clickable rows) |
| Clickable rows | Pseudo-URLs `entity:{key}` intercepted in `Navigating` |
| Sorting/filtering | None |
| Editing | None |

### 8.6 Excel-Side Tables (`WorksheetRenderer` / `ExportEngine`)

| Attribute | Value |
|-----------|-------|
| Technology | Excel `ListObject` (Excel Table) via COM interop |
| Default style | `TableStyleMedium2` |
| AutoFilter | Yes |
| Freeze panes | Top row frozen |
| AutoFit guard | Skips AutoFit above 5000 rows |
| Export cap | `MaxExportRows + 1` to detect truncation |

### 8.7 Grid Classification

| Concept | Classification | Rationale |
|---------|----------------|-----------|
| Native `DataGridView` behavior | **NATIVE GRID IMPLEMENTATION** | Should remain platform-native; do not force web-table patterns. |
| Header styling, row styling, selection colors | **ADD-IN DATA PROFILE** | Could share a WinForms-specific data profile without replacing the control. |
| Empty/loading/error states | **ADD-IN DATA PROFILE** / **SHARED CONTRACT** | Concept of empty/loading states is global; WinForms implementation is add-in-specific. |
| Excel `ListObject` output | **OFFICE-NATIVE** | Excel platform convention; do not standardize visually. |
| ETL HTML tables | **PRODUCT-SPECIFIC** | Developer-only diagnostic surface. |

---

## 9. Component Inventory

### 9.1 Actions

| Component | Implementation | Classification |
|-----------|----------------|----------------|
| Standard button | WinForms `Button` (task panes) / `FluentButton` (dialogs) | **ADD-IN DIALOG PROFILE** / **NATIVE PLATFORM** |
| Primary action | `FluentButton.IsPrimary = true` | **ADD-IN DIALOG PROFILE** |
| Secondary action | `FluentButton` non-primary | **ADD-IN DIALOG PROFILE** |
| Destructive action | Not explicit; severity color via `ModernDialog` accent | **PENDING** |
| Toolbar action | WinForms `Button` in task-pane toolbars | **ADD-IN TASKPANE PROFILE** |
| Icon action | Ribbon buttons with PNG/SVG/Mso icons | **OFFICE-NATIVE** |
| Dialog action | `FluentButton` in `ModernDialog`/`LicenseActivationDialog` | **ADD-IN DIALOG PROFILE** |
| Ribbon command | VSTO `RibbonButton`/`RibbonMenu`/`RibbonSplitButton` | **OFFICE-NATIVE** |

### 9.2 Form Controls

| Component | Implementation | Classification |
|-----------|----------------|----------------|
| Text field | WinForms `TextBox` (HWID, search, detail) | **NATIVE PLATFORM** |
| Search | `TextBox` in Log Viewer | **ADD-IN WINDOW PROFILE** |
| Combo/select | WinForms `ComboBox` (DropDownList) | **NATIVE PLATFORM** |
| Checkbox | WinForms `CheckBox` (Log Viewer filters) | **NATIVE PLATFORM** |
| Radio | Not found | — |
| Toggle | Ribbon `RibbonToggleButton` (`tglShowTabRepository`) | **OFFICE-NATIVE** |
| Numeric field | Not explicit | — |
| Date/time control | Not found | — |
| File picker | Native `SaveFileDialog` | **WINDOWS-NATIVE** |
| Validation message | `_lblInfo` / status labels | **ADD-IN PROFILE** |

### 9.3 Navigation

| Component | Implementation | Classification |
|-----------|----------------|----------------|
| Tabs | `TabControl` (Schema Guide), custom label tabs (ETL), `ComboBox` (User Guide) | **PRODUCT-SPECIFIC** / **PENDING** |
| Task-pane navigation | `HostControl` view switching | **ADD-IN TASKPANE PROFILE** |
| Window navigation | N/A | — |
| Tree navigation | Ribbon dynamic menus | **OFFICE-NATIVE** |
| Accordion/disclosure | Collapsible header in `FileListDialog` | **ADD-IN DIALOG PROFILE** |
| Ribbon groups | VSTO Ribbon groups | **OFFICE-NATIVE** |
| Menus | Ribbon `RibbonMenu` | **OFFICE-NATIVE** |

### 9.4 Containers

| Component | Implementation | Classification |
|-----------|----------------|----------------|
| Panel | `Panel` everywhere | **NATIVE PLATFORM** |
| Group box | Not found | — |
| Card-like panel | `BufferedPanel` in `FileListDialog`, `SimpleUpdateView` facts card | **ADD-IN PROFILE** |
| Section | Dialog content sections | **ADD-IN DIALOG PROFILE** |
| Settings group | Not explicit | — |
| Expandable configuration group | Collapsible file list header | **ADD-IN DIALOG PROFILE** |

### 9.5 Feedback

| Component | Implementation | Classification |
|-----------|----------------|----------------|
| Info | `ModernDialog` Information icon; `EtlStyles` alert | **ADD-IN DIALOG PROFILE** / **SHARED CONTRACT** |
| Success / positive evidence | Green accent / `#107C10` status | **GLOBAL SEMANTIC CANDIDATE** — independent **Success** dialog role not yet fully established; positive evidence currently routes through **Information**. |
| Warning | Amber accent / `#F0A400` / `#FFB900` | **GLOBAL SEMANTIC CANDIDATE** |
| Error | Red accent / `#DA3232` / `#D13438` | **GLOBAL SEMANTIC CANDIDATE** |
| Offline | Ribbon state label + icon | **PRODUCT-SPECIFIC** |
| Subscription state | Ribbon state + `LicenseActivationDialog` | **PRODUCT-SPECIFIC** |
| Update state | Ribbon state + `SimpleUpdateView` | **PRODUCT-SPECIFIC** |
| Validation state | `_lblInfo` / `EtlStyles` alerts | **ADD-IN PROFILE** |
| Progress | ASCII progress bar in status bar; spinner label | **ADD-IN PROFILE** |
| Loading | Spinner label; ribbon "Loading..." labels | **SHARED CONTRACT** |
| Empty state | Labels in task panes | **SHARED CONTRACT** |

### 9.6 Data

| Component | Implementation | Classification |
|-----------|----------------|----------------|
| DataGridView / grid | Native WinForms | **NATIVE GRID IMPLEMENTATION** |
| Table | Excel `ListObject`; HTML `<table>` | **OFFICE-NATIVE** / **PRODUCT-SPECIFIC** |
| Row selection | `FullRowSelect` / `CellSelect` | **NATIVE PLATFORM** |
| Column headers | Native / owner-drawn / HTML | **ADD-IN DATA PROFILE** |
| Sorting | None implemented | **PENDING** |
| Filtering | In-memory (Log Viewer); table selector (Data Explorer) | **ADD-IN DATA PROFILE** |
| Status columns | Priority colors in Schema Guide; level pills in Log Viewer | **ADD-IN DATA PROFILE** |
| Toolbar | Task-pane top bars | **ADD-IN TASKPANE PROFILE** |
| Export action | "Export to Sheet" / `.txt` export | **ADD-IN DATA PROFILE** |
| Scroll behavior | Control-dependent | **NATIVE PLATFORM** |
| Row states | Selection, alternating rows, level-colored rows | **ADD-IN DATA PROFILE** |

### 9.7 Overlays / Windows

| Component | Implementation | Classification |
|-----------|----------------|----------------|
| Modal dialog | `FluentDialog` subclasses | **ADD-IN DIALOG PROFILE** |
| Non-modal dialog | `LogViewerPanel` Form | **ADD-IN WINDOW PROFILE** |
| Full form/window | `LogViewerPanel.ShowWindow()` | **ADD-IN WINDOW PROFILE** |
| Confirmation | `ModernDialog` | **ADD-IN DIALOG PROFILE** |
| Prompt | `ModernDialog` with input not found (only MessageBox-style) | **PENDING** |
| Notification | Ribbon `RibbonMenu` + status bar | **OFFICE-NATIVE** |

---

## 10. Forms / Controls

### 10.1 Dialog Form Patterns

| Pattern | Implementation |
|---------|----------------|
| Borderless chrome | `FluentDialog` |
| Owner-drawn content | `PaintContent(Graphics)` override |
| Draggable header | `DragRegionBottom` virtual property |
| Close button | Painted, mouse-only |
| Escape to close | Base class handles |
| Accept/Cancel buttons | Subclasses set `AcceptButton`/`CancelButton` |
| DPI scaling | `DialogTheme.Scale(int)` |

### 10.2 FluentButton

| Attribute | Value |
|-----------|-------|
| Base | `Control` |
| Rendering | GDI+ owner-drawn |
| Height | 28 px (scaled) |
| Width | 84 px default (scaled) |
| Radius | 5 px |
| Primary style | Filled accent background, white text |
| Secondary style | White background, gray border, dark text |
| Focus ring | White dotted outline (primary); 2 px accent border (secondary) |
| Font | Hard-coded `Segoe UI 9.5f` |

### 10.3 Native Controls Used

- `ComboBox` (DropDownList)
- `TextBox`
- `Button` (standard WinForms in task panes)
- `CheckBox`
- `DataGridView`
- `ListView`
- `ListBox`
- `TabControl`
- `SplitContainer`
- `TableLayoutPanel`
- `Panel`
- `Label`
- `LinkLabel`
- `SaveFileDialog`
- `MessageBox`

---

## 11. Navigation

### 11.1 Ribbon Navigation

- 4 top-level tabs.
- Groups within tabs.
- Dynamic hierarchical menus populated from `_SYS_RIBBON_CONTROLS`.
- Region dropdown drives tab visibility.

### 11.2 Task Pane Navigation

| View | Navigation Model |
|------|------------------|
| Data Explorer | Single `ComboBox` selects table |
| ETL Inspector | Custom label tabs (Console / Info) + entity `ComboBox` |
| Log Viewer | Session sidebar `ListBox` + filter controls |
| User Guide (hosts Schema Guide) | `ComboBox` page selector + `TabControl` tabs |
| Required Update | Linear, scrollable content |

### 11.3 Navigation Classification

| Concept | Classification |
|---------|----------------|
| Ribbon tabs/groups/menus | **OFFICE-NATIVE** |
| Task-pane view switching | **ADD-IN TASKPANE PROFILE** |
| Task-pane tabs | **PENDING** — three different implementations |
| Task-pane filters | **ADD-IN TASKPANE PROFILE** |
| Breadcrumb/entity selector | **PRODUCT-SPECIFIC** |

---

## 12. Feedback / Status

### 12.1 Status Taxonomy (Semantic Axes)

Do not treat all statuses as one flat enum. The Add-in evidence maps to independent semantic axes:

#### Connectivity
| Value | Add-in Evidence |
|-------|-----------------|
| `connected` | Network monitor healthy state |
| `disconnected` / `offline` | Ribbon connectivity state, "Offline" labels |

#### Health
| Value | Add-in Evidence |
|-------|-----------------|
| `healthy` | ETL `SYNCED`, data up-to-date |
| `warning` | `ModernDialog` Warning, ETL `PARTIAL`, ribbon warning states |
| `error` | `ModernDialog` Error, ETL `FAILED`, Log Viewer ERROR level |

#### Activity
| Value | Add-in Evidence |
|-------|-----------------|
| `idle` | Default ribbon labels |
| `checking` | Ribbon "Checking..." labels |
| `syncing` | Ribbon "Syncing..." labels |
| `downloading` | Ribbon "Downloading..." labels, icon/asset sync |
| `loading` | Spinner label, table load states |

#### Freshness
| Value | Add-in Evidence |
|-------|-----------------|
| `current` / `up-to-date` | Ribbon data/update state |
| `stale` | `StaleDataNotifier` |
| `never-synced` | ETL status (`NEVER_SYNCED`) — **not** equivalent to `pending` |
| `cached` | Icon/asset sync state |

#### Availability
| Value | Add-in Evidence |
|-------|-----------------|
| `enabled` / `disabled` | Disabled buttons, gray states |
| `blocked` | Protected workbook blocks export |

#### Readiness
| Value | Add-in Evidence |
|-------|-----------------|
| `ready` | Positive/ready evidence in ribbon and ETL status |
| `not-ready` | Update required, license issues |

**Cautions:**
- Do **not** map `NEVER_SYNCED` to `pending`; it is a freshness state, not an activity state.
- Do **not** assume `up-to-date` always means `ready`; readiness depends on additional factors (license, connectivity, required updates).

### 12.2 Status Presentation Layers

| Layer | Mechanism |
|-------|-----------|
| Ribbon | `RibbonButtonView` labels + `icons_map.json` state icons |
| Dialogs | `DialogTheme.AccentFor(MessageBoxIcon)` + severity icons |
| HTML task pane | `EtlStyles.StatusVisuals` (badge + dot color) |
| Status bar | Plain text + ASCII progress bar |
| Task pane labels | `Color.IndianRed`, `SystemColors.Highlight` |
| Log Viewer | Owner-drawn level pills + row backgrounds |

### 12.3 Global Semantic Candidates

The following status concepts are strong **GLOBAL SEMANTIC CANDIDATES** because they appear across Add-in surfaces and align with mbi-lab evidence:

- **Health:** `healthy`, `warning`, `error`
- **Activity:** `idle`, `checking`, `syncing`, `downloading`, `loading`
- **Readiness:** `ready`, `not-ready`
- **Availability:** `enabled`, `disabled`
- **Information** (as a separate semantic intent from success)

**Note:** `success` as an independent dialog/alert role is not yet fully established; positive evidence currently routes through the `Information` path in `ModernDialog`.

### 12.4 Product-Specific Status Concepts

The following remain product-specific and should not be global:

- **Licensing:** `expired`, `suspended`, `grace`, `unverified`
- **Sync domain:** `cached`, `synced`, `deferred`
- **Paywall:** `teaser`
- **Add-in connectivity terms tied to Excel host:** `offline` (concept is global, but Excel-specific presentation is not)

---

## 13. Visual Foundation

### 13.1 Brand Colors

| Token | Value | Location | Classification | Notes |
|-------|-------|----------|----------------|-------|
| Excel Green (host accent) | `#217346` | `DialogTheme.AccentPrimary`, `ViewerTheme.AccentExcelGreen` | **ADD-IN / EXCEL HOST ACCENT** | Accent tied to the Excel host; used in custom dialogs and the Log Viewer window. |
| Semantic success | `#107C10` | `EtlStyles` | **ADD-IN SEMANTIC SUCCESS** | Used for success status in the HTML ETL Inspector. Not a brand color. |
| Fluent Primary | `#0078D4` | `EtlStyles`, `DialogTheme.AccentQuestion` | **WINDOWS/OFFICE-NATIVE REFERENCE** | Microsoft Fluent reference blue; used for info/question accents and ETL links. |
| Future global `brand` | *pending finalization* | — | **GLOBAL BRAND (PENDING)** | Preferred direction is based on the mbi-lab green palette, but the exact global value is not finalized and must not be forced onto Office-native surfaces. |
| Optional `blue` palette | *mbi-lab product option* | — | **PRODUCT OPTION (PENDING)** | Currently a mbi-lab product option; do not apply to the Add-in without a future explicit decision. |

**Observation:** `#217346` and `#107C10` serve different roles. `#217346` is the Add-in/Excel host accent; `#107C10` is a semantic success value used in one HTML surface. Neither is the confirmed global MbiX brand color.

### 13.2 Semantic Colors

The Add-in uses semantic colors across three surfaces. Values are close but not identical, reflecting independent evolution rather than a shared token system.

| Role | DialogTheme | EtlStyles (HTML) | ViewerTheme |
|------|-------------|------------------|-------------|
| Positive / ready evidence | `#217346` (host accent) | `#107C10` | `#217346` (host accent) |
| Warning | `#F0A400` | `#FFB900` | `#F0A400` |
| Error | `#DA3232` | `#D13438` | `#DA3232` |
| Information / question | `#0078D4` | `#0078D4` | `#0078D4` |

**Note:** An independent **Success** semantic role is not yet fully established. Positive messages in `ModernDialog` currently route through `MessageBoxIcon.Information`, and the Information path is presented with the Excel host accent (`#217346`). The HTML layer uses `#107C10` for success/positive status. Global reconciliation is pending.

### 13.3 Neutral / Surface Scales

Multiple neutral/surface scales coexist. This is not automatically duplication to be replaced; some are appropriate native adapters for their host context.

- **DialogTheme:** Custom Fluent dialog tokens — `Surface #FFFFFF`, `FooterSurface #FAFAFA`, `HairLine #ECECEC`, `WindowBorder #D8D8D8`, `Body #323232`, `Label #5A5A5A`, `TextMuted #787878`.
- **ViewerTheme:** Custom tokens for the standalone Log Viewer window — `Background White`, `SurfaceAlt #FAFAFA`, `Border #E1E1E1`, `Text #202020`, `TextMuted #696969`.
- **EtlStyles CSS:** Inline-generated IE-compatible CSS for the ETL Inspector `WebBrowser` — `Background #FAFAFA`, `Card #FFFFFF`, `Border #E5E5E5`, `Text #242424`, `Label #5C5C5C`, `Muted #A0A0A0`.
- **SystemColors:** Used by `DataExplorerPanel`, `SchemaGuidePanel`, and `UserGuideView` as a valid native adapter for Windows/Office-hosted task-pane surfaces.

The Add-in profile may legitimately combine: `SystemColors` for native task panes, Add-in semantic tokens for custom dialogs, generated IE-compatible CSS for ETL HTML, and Window-profile tokens for dense standalone forms.

### 13.4 Typography

**DialogTheme type scale:**

| Token | Face / Size |
|-------|-------------|
| `FontTitle` | Segoe UI Semibold, 13.5 pt |
| `FontBody` | Segoe UI, 9.5 pt |
| `FontBodyStrong` | Segoe UI Semibold, 9.5 pt |
| `FontLabel` | Segoe UI, 9 pt |
| `FontSection` | Segoe UI, 8.25 pt Bold |

**Hard-coded font outliers:** `ModernDialog` title `Segoe UI Semibold 13f Bold`, `FluentButton` font, `LicenseActivationDialog` private fonts, `SchemaGuidePanel`/`DataExplorerPanel` mixed `SystemFonts`.

### 13.5 Spacing / Geometry

| Token | Value |
|-------|-------|
| Dialog content padding | 24 px (scaled) |
| Title top padding | 20 px (scaled) |
| Button panel height | 56 px (scaled) |
| Button width / height / spacing | 84 / 28 / 8 px (scaled) |
| Window corner radius | 6 px (scaled) |
| FluentButton radius | 5 px |
| HTML card radius | 4 px |
| Signature band height | 22 px (scaled) |

### 13.6 Shadows / Elevation

- WinForms: DWM drop shadow only on `FluentDialog`.
- HTML: Subtle box-shadow on cards (`0 1px 2px rgba(0,0,0,0.04)`).

### 13.7 Future Palette Registry Architecture (Cross-Product Clarification)

The future MbiX palette system is intended as an **extensible registry**, not a single fixed color value:

- **`brand`** — the default palette.
- **`alternatives`** — an extensible collection of optional palettes.
  - **`blue`** is currently the first registered alternative entry.
  - Additional alternatives may be registered later without changing component contracts.

Key implications for the Add-in:

1. `blue` is a mbi-lab-originated palette registered under `alternatives`, not a unique hard-coded global exception.
2. New palettes can be added without requiring Add-in component contracts to change.
3. Every palette may provide both light and dark schemes.
4. Add-in components must consume **semantic roles** (e.g., `success`, `warning`, `error`, `information`, `accent`, `border`, `surface`), not palette identifiers.
5. The existence of a global palette registry **does not require** the Add-in to expose palette switching.
6. Office-native surfaces and `SystemColors` remain authoritative where appropriate.
7. Applying any alternative palette (including `blue`) to the Add-in requires a future explicit product decision.
8. This is documentation-only; the registry is **not** to be implemented during this pass.

### 13.8 Hard-Coded vs Centralized

**Centralized:**
- `DialogTheme.cs`
- `EtlStyles.cs` (HTML/CSS)
- `ViewerTheme` (inside `LogViewerPanel.cs`)
- `IconService` / `RibbonControlAccessor` / `IconRef`

**Hard-coded outliers:**
- `ModernDialog` title/body fonts
- `FluentButton` font
- `EtlInspectorView` tab bar colors
- `SchemaGuidePanel` priority colors
- `DataExplorerPanel` `Color.IndianRed`
- `ExportEngine` banner text colors
- `EtlInfoBuilder` syntax-highlighting colors

---

## 14. Density

### 14.1 Density by Surface

| Surface | Profile | Density | Evidence |
|---------|---------|---------|----------|
| ModernDialog | Dialog | Comfortable | 24 px content padding, 56 px button panel, 9.5 pt body |
| LicenseActivationDialog | Dialog | Comfortable | Similar metrics |
| FileListDialog | Dialog | Compact | Tighter list, single OK button |
| Data Explorer | Task pane | Compact/dense | 22 px row height, 28 px header, small padding |
| Schema Guide | Task pane | Compact | 22 px rows, fixed columns |
| ETL Inspector | Task pane | Compact | 11.5 px table text, 5–6 px cell padding |
| Log Viewer | Window | Dense | 24 px rows, packed toolbar/filter bars, monospace detail |
| SimpleUpdateView | Task pane | Comfortable/compact | Responsive wrapping, card layout |

### 14.2 Measured Values

| Control/Surface | Height/Size |
|-----------------|-------------|
| Data Explorer toolbar | 62 px |
| Data Explorer grid row | 22 px |
| Data Explorer grid header | 28 px |
| Schema Guide workflow banner | 80 px |
| Schema Guide grid row | 22 px |
| Schema Guide grid header | 26 px |
| ETL tab bar | 34 px |
| ETL entity bar | 36 px |
| Log Viewer top bar | 48 px |
| Log Viewer stats bar | 60 px |
| Log Viewer filters bar | 82 px |
| Log Viewer row | 24 px |
| FluentButton | 28 px |
| Dialog content padding | 24 px |

### 14.3 Density Classification

| Profile | Suggested Density |
|---------|-------------------|
| ADD-IN DIALOG PROFILE | Comfortable / Compact |
| ADD-IN TASKPANE PROFILE | Compact |
| ADD-IN WINDOW PROFILE | Dense |
| OFFICE-NATIVE (Ribbon) | Follow Office defaults |

---

## 15. Iconography

### 15.1 Ribbon Icons

- **~322 icon files** in `Icons/` (PNG, SVG).
- Manifest-driven via `Icons/icons_map.json`.
- Static controls have default icons + `StateIcons` per label.
- Office built-in icons used via `Mso:<OfficeImageId>` fallback.
- Rendered by `IconService` (DPI-aware, cached, SVG→Bitmap via `Svg` package).

### 15.2 Dialog Icons

- `ModernDialog` renders vector severity icons (info/warning/error/question) at 40×40 px.
- `FileListDialog` and `LicenseActivationDialog` have no icon.

### 15.3 Status Icons

- ETL status: Unicode bullets (`&#9679;`/`&#9675;`) colored by status.
- Ribbon menus: Emoji status icons (`✅`, `⚠`, `⏳`, `🔒`, `●`, `○`) alongside text.
- Log Viewer: Owner-drawn level pills and count badges.

### 15.4 Icon Classification

| Concept | Classification |
|---------|----------------|
| Semantic icon concepts (info/warning/error/success) | **GLOBAL SEMANTIC CANDIDATE** |
| Ribbon icon assets (PNG/SVG) | **ADD-IN PROFILE** / **PRODUCT-SPECIFIC** |
| Office Mso icons | **OFFICE-NATIVE** |
| WinForms severity icons | **ADD-IN DIALOG PROFILE** |
| ETL status bullets | **PRODUCT-SPECIFIC** |

---

## 16. Accessibility

### 16.1 Gaps Found

| # | Issue | Severity | Evidence |
|---|-------|----------|----------|
| 1 | No `AccessibleName`/`AccessibleDescription`/`AccessibleRole` on custom owner-drawn controls | High | `FluentButton`, `CopyIconButton`, plan list, log list, session sidebar, file list |
| 2 | Custom close button is mouse-only | Medium | `FluentDialog` handles click in `OnMouseDown`; no focus rectangle |
| 3 | Tab order is implicit | Medium | No explicit `TabIndex` assignments |
| 4 | Secondary `FluentButton` focus indicator is weak | Medium | Only accent border, no focus rectangle |
| 5 | Custom lists lack focus rectangles | Medium | Owner-drawn `ListBox`/`ListView` |
| 6 | HTML status dots are color-only | Medium | `EtlStyles.EntityStatusDot` |
| 7 | No high-contrast / dark-mode support in custom owner-drawn surfaces | Medium | Fixed light-theme hex values in `DialogTheme`, `ViewerTheme`, and `EtlStyles.css`. `DataExplorerPanel` and `SchemaGuidePanel` inherit partial Windows high-contrast behavior through `SystemColors`. |
| 8 | No Windows text-scaling accommodation | Medium | Fixed point sizes; `Scale()` only for layout |
| 9 | No per-monitor DPI handling | Medium | `DialogTheme.Scale` caches primary-screen DPI once |
| 10 | No keyboard shortcuts for custom task-pane tabs | Low | `EtlInspectorView` tabs are mouse-only |

### 16.2 Strengths

- `DataExplorerPanel` and `SchemaGuidePanel` use `SystemColors` and inherit partial Windows high-contrast behavior, which is a valid native adapter for Office-hosted task-pane surfaces.

- Ribbon menus combine icons + text + screen-tips, reducing color-only reliance.
- `ModernDialog` and `LicenseActivationDialog` set `AcceptButton`/`CancelButton`.

---

## 17. Office / Windows Constraints

### 17.1 Platform References

The Add-in operates inside Microsoft Excel and should be evaluated against:

- Microsoft Office Add-in design guidance
- Microsoft Fluent 2 (as platform reference, not visual identity)
- Windows WinForms conventions

### 17.2 Constraints

| Constraint | Implication |
|------------|-------------|
| VSTO Ribbon Designer API | Ribbon layout is code-generated; theming limited to Office Fluent defaults |
| WinForms on .NET 4.8 | No built-in Fluent styling; custom drawing required for modern look |
| Custom Task Pane width | Narrow (~420 px default); layouts must be compact |
| Excel status bar | Plain text only; no custom controls |
| Legacy `WebBrowser` (IE) | HTML/CSS limited to IE-compatible markup; no CSS variables, no modern layout |
| ClickOnce deployment | No major runtime UI framework changes without deployment risk |

### 17.3 What Should Stay Native

- Excel Ribbon chrome and layout
- DataGridView control behavior
- Standard WinForms controls (ComboBox, TextBox, CheckBox)
- System file dialogs (`SaveFileDialog`)
- Standard `MessageBox` fallback as a **WINDOWS-NATIVE SAFETY FALLBACK** when the custom Fluent renderer cannot be used
- Excel `ListObject` tables
- Native window title bars (for full-window forms)

---

## 18. Global Contract Candidates

Only **semantic intent** may be global. WinForms controls, DWM chrome, `FluentButton` rendering, `DataGridView`/`ListView` behavior, Ribbon rendering, and exact pixel metrics remain Add-in implementations.

| Concept | Assessment | Rationale |
|---------|------------|-----------|
| Action / Button | **ADD-IN DIALOG PROFILE** | `FluentButton` is add-in-specific; semantic intent (primary/secondary/destructive) could be global. |
| Input / Text field | **NATIVE PLATFORM** | WinForms `TextBox`; contract could define labels/validation only. |
| Select / ComboBox | **NATIVE PLATFORM** | WinForms `ComboBox`; global contract for option semantics only. |
| Checkbox | **NATIVE PLATFORM** | Standard WinForms. |
| Dialog layout intent | **ADD-IN DIALOG PROFILE** / **SHARED CONTRACT** | Layout intent (title, body, actions, dismiss) is shareable; the Fluent/DWM chrome, `FluentButton` rendering, and WinForms implementation are Add-in-specific. An independent **Success** dialog role is not yet established. |
| Tabs | **PENDING** | Three different implementations; no shared contract yet. |
| Accordion | **ADD-IN DIALOG PROFILE** | `FileListDialog` collapsible header. |
| Panel / Card | **ADD-IN PROFILE** | Card-like panels appear in dialog and task pane. |
| Status / Alert intent | **GLOBAL SEMANTIC CANDIDATE** | Semantic axes (connectivity, health, activity, freshness, availability, readiness) are global. Only **semantic intent** may be global; WinForms rendering, DWM chrome, DataGridView/ListView behavior, Ribbon rendering, and exact pixel metrics remain Add-in implementations. |
| Progress | **SHARED CONTRACT** | Progress concept is global; ASCII bar / spinner are platform-specific. |
| Table / Grid | **ADD-IN DATA PROFILE** / **NATIVE GRID** | Native grid behavior stays platform; header/row/selection styling could be profiled. |
| Toolbar | **ADD-IN TASKPANE PROFILE** | Task-pane toolbars share compact density. |
| Filter | **ADD-IN DATA PROFILE** | Filtering patterns in Data Explorer / Log Viewer could share intent. |
| Empty State | **SHARED CONTRACT** | Empty-state concept is global; text + icon pattern reusable. |
| Error State | **SHARED CONTRACT** | Error-state concept is global. |
| Loading State | **SHARED CONTRACT** | Loading-state concept is global. |
| Settings Group | **PENDING** | Not explicitly implemented. |
| Navigation | **OFFICE-NATIVE** / **ADD-IN TASKPANE PROFILE** | Ribbon navigation is Office-native; task-pane view switching is add-in-specific. |

---

## 19. Add-in Profile Characteristics

### 19.1 Add-in Dialog Profile

- Borderless, DWM-rounded, shadowed chrome.
- Accent-colored severity borders.
- Title + optional icon + body message hierarchy.
- Right-aligned primary/secondary buttons.
- Bottom-left product signature band.
- Fade-in + outside-click buzz.
- `Segoe UI` typography, light neutrals.
- Comfortable/compact density.
- **Note:** An independent **Success** dialog role is not yet fully established; positive messages currently route through **Information**.

### 19.2 Add-in Task Pane Profile

- Hosted inside 350–420 px `CustomTaskPane`.
- **Four top-level destinations:** Data Explorer, ETL Inspector, User Guide (hosts Schema Guide), Required Update.
- Compact density.
- Top toolbar/header strip.
- Native WinForms controls preferred.
- `SystemColors` or shared `DialogTheme` tokens.
- Root `AutoScroll` for overflow.
- Consistent status/footer area.

### 19.3 Add-in Window Profile

- Standalone WinForms window (e.g., Log Viewer).
- Dense layout.
- Toolbar + filter bar + grid + detail/status areas.
- Can use more screen real estate than task panes.

### 19.4 Add-in Data Profile

- Native `DataGridView` / `ListView` controls.
- Header styling, row selection, alternating rows.
- Empty/loading/error state labels.
- Toolbar + export action.
- Compact/dense row heights.

---

## 20. Product-Specific Characteristics

The following are tightly coupled to the Add-in's domain and should remain product-specific:

- **Licensing states:** `expired`, `suspended`, `grace`, `unverified`, plan tiers.
- **Sync states:** `cached`, `synced`, `deferred`, `teaser`.
- **ETL Inspector:** Developer-only HTML diagnostics; custom `EtlStyles.css` palette.
- **Region/country-specific ribbon tabs:** Egypt, GCC country groups.
- **BOQ / Resources / Procurement ribbon menus:** Domain-specific entity hierarchies.
- **HWID-based activation flow:** `LicenseActivationDialog` content.
- **Log Viewer:** Development-only diagnostic window.

---

## 21. Native Platform Boundaries

The following should remain visually and behaviorally native to the platform:

| Boundary | Rationale |
|----------|-----------|
| Excel Ribbon | Office Fluent UI; host owns rendering. |
| VSTO Ribbon controls | `RibbonButton`, `RibbonMenu`, `RibbonDropDown`, `RibbonSplitButton`, `RibbonToggleButton`. |
| WinForms standard controls | `ComboBox`, `TextBox`, `CheckBox`, `Button` (when not owner-drawn), `TabControl`, `SplitContainer`. |
| `DataGridView` | Native grid behavior, keyboard navigation, accessibility. |
| `ListView` | Native list behavior. |
| System dialogs | `SaveFileDialog`, `MessageBox`. |
| Excel `ListObject` tables | Excel platform convention. |
| Excel status bar | Office-native text-only surface. |
| Window chrome for full windows | Standard Windows title bar for non-Fluent forms. |

The MbiX Design System should define **semantic intent**, **brand accents**, **spacing/density guidance**, and **component contracts** while respecting these boundaries.

---

## 22. Duplication / Technical Debt

### 22.1 Theme Duplication

| Duplication | Locations | Notes |
|-------------|-----------|-------|
| Excel green host accent | `DialogTheme.AccentPrimary`, `ViewerTheme.AccentExcelGreen` | `#217346` is the Add-in/Excel host accent, not the global brand color. |
| Custom neutral/text scales | `DialogTheme`, `ViewerTheme`, `EtlStyles.css` | Three independent custom scales for dialogs, window, and HTML. |
| Semantic colors | `DialogTheme`, `EtlStyles`, `ViewerTheme` | Values are close but not identical; needs reconciliation into a shared Add-in semantic scale. |

**Not duplication:** Use of `SystemColors` in `DataExplorerPanel`, `SchemaGuidePanel`, and `UserGuideView` is a valid native adapter for Windows/Office-hosted task-pane surfaces and should not automatically be replaced.

### 22.2 Typography Duplication

- `ModernDialog` hard-codes title/body fonts that duplicate `DialogTheme`.
- `FluentButton` hard-codes font.
- Older task panes mix `SystemFonts` with hard-coded sizes.

### 22.3 Dialog Layout Duplication

- Title, icon, close button, and signature band logic re-measured in each subclass.
- No shared "dialog header" control.
- `LicenseActivationDialog` adds its own footer, risking signature overlap.

### 22.4 Grid Setup Duplication

- `DataExplorerPanel` and `SchemaGuidePanel` each configure `DataGridView` styling independently.
- No shared WinForms grid style helper.

### 22.5 Status Mapping Duplication

- Ribbon: `RibbonButtonView` + `icons_map.json`.
- HTML: `EtlStyles.StatusVisuals`.
- Dialog: `DialogTheme.AccentFor(icon)`.
- Status bar: Plain text.

No single cross-layer status-to-color/status-to-icon mapping exists.

### 22.6 Width/Scrolling Duplication

- Each task pane invents its own header, scrolling, and width handling.
- No shared task-pane chrome or layout helper.

---

## 23. Risks

| # | Risk | Impact |
|---|------|--------|
| 1 | `LicenseActivationDialog` footer may overlap product signature band. | Visual defect / brand mark hidden. |
| 2 | Three parallel neutral/semantic palettes make global theming impossible without refactoring. | High future Design System integration cost. |
| 3 | Hard-coded pixel layouts in task panes break on high-DPI or narrow panes. | Clipping, unusable UI. |
| 4 | No `AccessibleName` on custom controls blocks screen-reader users. | Accessibility compliance gap. |
| 5 | Custom close button is not keyboard-focusable. | Keyboard-only users cannot close with mouse equivalent. |
| 6 | Legacy `WebBrowser` (IE) limits ETL Inspector modernization. | Security and capability risk. |
| 7 | `LogViewerPanel` is architecturally a task-pane view but requires a full window. | Maintenance confusion. |
| 8 | Classic `MessageBox` fallback may break the Fluent dialog family when invoked. | Inconsistent user experience, but it remains an intentional **WINDOWS-NATIVE SAFETY FALLBACK**. |
| 9 | No shared task-pane theme means each new view re-invents styling. | Design debt accumulation. |
| 10 | Status color/icon mapping is duplicated per presentation layer. | Inconsistent state communication. |

---

## 24. Recommended Future Mapping

### 24.1 Profiles to Formalize

1. **ADD-IN DIALOG PROFILE** — Consolidate `FluentDialog`, `DialogTheme`, `FluentButton` into a documented contract. Enforce title typography, border color/width, button sizing, signature band, and focus behavior.
2. **ADD-IN TASKPANE PROFILE** — Create shared task-pane chrome, theme tokens, and layout helpers for 350–420 px hosted views. Standardize scrolling, headers, and status areas.
3. **ADD-IN WINDOW PROFILE** — Define dense layout conventions for standalone WinForms windows like the Log Viewer.
4. **ADD-IN DATA PROFILE** — Extract shared `DataGridView`/`ListView` styling helpers and empty/loading/error state patterns.

### 24.2 Tokens to Consolidate

- Clarify that `#217346` is the **Excel host accent**, not the global `brand` color. The future global `brand` palette is pending finalization (preferred direction: mbi-lab green).
- Establish whether an independent **Success** semantic role is needed, or whether positive evidence continues to route through **Information**.
- Reconcile semantic color scale (success/warning/error/info) across `DialogTheme`, `EtlStyles`, and `ViewerTheme`.
- Decide neutral-scale strategy: explicit decision to use `SystemColors` for native task panes and custom tokens for dialogs/HTML/window profiles.
- Unified type scale consumed by all custom surfaces (while respecting platform fonts such as `Segoe UI` on Windows).

### 24.3 Global Contracts to Explore

- **Status semantics:** Health (`healthy`, `warning`, `error`), activity (`idle`, `checking`, `syncing`, `downloading`, `loading`), readiness (`ready`, `not-ready`), availability (`enabled`, `disabled`), and `information`.
- **Empty state:** Text + optional icon + action pattern.
- **Loading state:** Spinner/progress pattern.
- **Error state:** Message + recovery action pattern.
- **Dialog layout contract:** Title, body, actions, dismiss (platform-agnostic intent).

### 24.4 Boundaries to Preserve

- Office Ribbon rendering.
- Native WinForms controls.
- Native `DataGridView` / `ListView` behavior.
- System file dialogs.
- Excel `ListObject` output.
- Native `MessageBox` as a **WINDOWS-NATIVE SAFETY FALLBACK** for cases where the custom Fluent renderer cannot be used.

### 24.5 What Should Never Be Standardized Globally

- Excel-specific ribbon layouts.
- Region/country-specific content groups.
- HWID-based activation UI.
- Developer-only ETL diagnostic HTML.
- Domain-specific sync/licensing terminology.
- WinForms owner-drawn control implementations (the contracts can be global; the implementations stay platform-specific).

---

## 25. Final Report Summary

1. **Repository audited:** `C:/Users/User01/source/repos/mbiXaddin`.
2. **Actual technology stack:** .NET Framework 4.8, C#, VSTO 4.0 for Excel, WinForms, VSTO Ribbon Designer API, legacy `WebBrowser` (IE/Trident), Svg NuGet for icon rendering, ClickOnce deployment.
3. **UI technologies discovered:** WinForms dialogs, WinForms task-pane UserControls, VSTO Ribbon, Excel interop/status bar, native system dialogs, inline-generated HTML/CSS for one diagnostic view.
4. **Number/types of UI surfaces:** 1 Ribbon, **4 top-level task-pane destinations** (Data Explorer, ETL Inspector, User Guide hosting Schema Guide, Required Update), 1 full-window log viewer, 3 custom Fluent dialogs, Excel worksheet tables, status bar, notification menu.
5. **Dialog architecture:** Shared `FluentDialog` base + `DialogTheme` + `FluentButton`; subclasses partially diverge.
6. **Task pane architecture:** `TaskPaneManager` + `HostControl` + cached views; no shared task-pane theme.
7. **Full-window architecture:** Single standalone `LogViewerPanel` Form, dense layout, own `ViewerTheme`.
8. **Data-grid architecture:** Native WinForms `DataGridView` and `ListView`; no shared grid helper; Excel output via `ListObject`.
9. **Reusable concepts:** State-machine semantics, dialog layout contract, card-like panels, empty/loading/error states, icon-state mapping.
10. **Density findings:** Dialogs = comfortable/compact; task panes = compact; full window = dense.
11. **Global semantic candidates:** Health (`healthy`, `warning`, `error`), activity (`idle`, `checking`, `syncing`, `downloading`, `loading`), readiness (`ready`, `not-ready`), availability (`enabled`, `disabled`), and `information`. An independent **Success** dialog role is not yet fully established; positive evidence currently routes through **Information**.
12. **Shared contract candidates:** Dialog layout, status semantics, empty/loading/error states, progress.
13. **Add-in-specific contracts:** Add-in Dialog Profile, Add-in Task Pane Profile, Add-in Window Profile, Add-in Data Profile.
14. **Native platform boundaries:** Ribbon, standard WinForms controls, `DataGridView`, `ListView`, system dialogs, Excel `ListObject`, status bar.
15. **Accessibility findings:** Major gaps in screen-reader metadata, keyboard access to custom close button, tab order, and focus visibility on custom owner-drawn surfaces. High-contrast support is partial: `DataExplorerPanel` and `SchemaGuidePanel` inherit Windows high-contrast behavior via `SystemColors`; custom Fluent dialogs, Log Viewer, and ETL HTML do not.
16. **Duplication/technical debt:** Parallel custom palettes (`DialogTheme`, `ViewerTheme`, `EtlStyles.css`), duplicated Excel host accent, hard-coded fonts, duplicated grid setup, duplicated status mapping, inconsistent dialog subclass behavior. Use of `SystemColors` in native task panes is a valid native adapter, not duplication to replace.
17. **What should never be standardized globally:** Excel ribbon layouts, region/country content, activation UI, ETL diagnostics, domain sync/licensing terms.
18. **mbi-lab/Website findings supported by Add-in evidence:**
    - Global status semantics across axes (health, activity, readiness, availability) are supported. Examples include `ready`, `warning`, `error`, `checking`, `syncing`, `downloading`, `loading`, `disabled`.
    - Reusable card/panel concepts are supported.
    - Empty/loading/error state patterns are supported.
19. **What still requires another application audit:**
    - Whether the Website's comfortable/editorial density and cream/mint surfaces map to any Add-in surface (currently they do not).
    - Whether mbi-lab's token-driven CSS architecture can inform a cross-platform token system.
    - Whether the global `brand` palette should adopt the Add-in/Excel host accent (`#217346`), the mbi-lab green direction, or a different value. `#217346` is classified as **ADD-IN / EXCEL HOST ACCENT**, not confirmed global brand color.
    - Global typography scale, radii, shadows, and motion vocabulary across Website, mbi-lab, and Add-in.

---

*End of audit. No production code was modified.*
