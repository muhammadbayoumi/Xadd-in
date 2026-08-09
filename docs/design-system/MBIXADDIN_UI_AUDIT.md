# mbiXaddin UI / Design System Audit

**Repository audited:** `C:/Users/User01/source/repos/mbiXaddin`  
**Scope:** Read-only discovery of existing Add-in UI for the future unified MbiX Design System.  
**Date:** 2026-08-09  
**Auditor:** Kimi Code CLI  

> **Audit charter:** This document records what exists. It does **not** redesign the Add-in, copy the Website or ScrapeX visual system into it, normalize native Windows/Office controls, or recommend production changes.

---

## 1. Executive Summary

The mbiXaddin is a VSTO Excel Add-in targeting **.NET Framework 4.8**. Its UI layer is built entirely on **WinForms** and the **VSTO Ribbon Designer API**; there is **no WPF/XAML** and **no WebView2**. A single legacy `WebBrowser` control (IE/Trident) is used inside one developer-only task pane to render inline-generated HTML/CSS.

The codebase already shows evidence of a maturing, intentionally-consolidated **Add-in Dialog Profile**: a shared `FluentDialog` base, `DialogTheme` token file, and `FluentButton` control. However, that profile stops at the dialog boundary. Task panes, a full-window log viewer, the ETL Inspector HTML surface, and the Ribbon each carry their own visual systems, producing four parallel palettes and several duplicated constants.

Key findings:

| Area | Finding |
|------|---------|
| **Stack** | VSTO 4.0 / Excel, .NET 4.8, WinForms, VSTO Ribbon Designer, legacy `WebBrowser`. |
| **Surfaces** | 1 Ribbon, 5 task-pane views, 3 custom Fluent dialogs, 1 full-window log viewer, Excel worksheet tables, status bar, notification menu. |
| **Dialog contract** | Partially formed (`FluentDialog` + `DialogTheme` + `FluentButton`) but subclasses still diverge in title typography, border color, button sizing, and focus handling. |
| **Task pane profile** | Not yet justified as unified; views use three different theme systems (`SystemColors`, `DialogTheme`, `EtlStyles.css`, `ViewerTheme`). |
| **Data grids** | All native WinForms `DataGridView` or `ListView`; no third-party grid library. Each grid duplicates configuration. |
| **Visual foundation** | Competing brand greens (`#217346` vs `#107C10`), three neutral scales, no high-contrast/dark-mode support. |
| **Accessibility** | Major gaps: no `AccessibleName` on custom owner-drawn controls, custom close button is not keyboard-focusable, tab order is implicit, color-only status dots in HTML. |
| **Global candidates** | State-machine semantics (`ready`, `warning`, `error`, `pending`, `loading`), dialog layout contract, and icon-state mapping are the strongest cross-product concepts. |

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

### 3.2 Custom Task Pane Views

Hosted inside a VSTO `CustomTaskPane` via `HostControl` + `TaskPaneManager`.

| Surface | Purpose | Entry Class | Modal? | Reusable? | Native/Custom | Main Controls |
|---------|---------|-------------|--------|-----------|---------------|---------------|
| Data Explorer | Browse SQLite tables, preview rows, export | `DataExplorerPanel` | Non-modal | Cached per window | Custom UserControl | `ComboBox`, `DataGridView`, `Button`, `Label` |
| ETL Inspector | Developer ETL diagnostics (fleet console + entity info) | `EtlInspectorView` | Non-modal | Cached | Custom UserControl | Custom tab bar, `ComboBox`, `WebBrowser` |
| Log Viewer | Development log file explorer | `LogViewerPanel` | Non-modal (own Form) | New instance | Custom UserControl | `ComboBox`, `Button`s, owner-drawn `ListView`, `ListBox`, `TextBox` |
| Schema / User Guide | System table documentation | `UserGuideView` + `SchemaGuidePanel` | Non-modal | Cached | Custom UserControl | `ComboBox`, `TabControl`, `DataGridView`, `SplitContainer`, `TextBox` |
| Required Update | Mandatory update prompt | `SimpleUpdateView` (`UpdateRequiredView.cs`) | Non-modal | Cached | Custom UserControl | `Button`, `Label`s, `TableLayoutPanel` |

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
| Schema/User Guide | WinForms UserControl | Custom Task Pane | Non-modal | Yes | Custom | Compact | **ADD-IN TASKPANE PROFILE** |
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

| View | Header Height | Width Assumption | Scrolling | Theme System |
|------|---------------|------------------|-----------|--------------|
| `DataExplorerPanel` | Toolbar 62 px | ~400–420 px | Grid scrolls; root no `AutoScroll` | `SystemColors` |
| `EtlInspectorView` | Tab bar 34 px + entity bar 36 px | ~350–420 px | Browser scrolls | Inline `EtlStyles.css` |
| `SchemaGuidePanel` | Workflow banner 80 px | ~360+ px | Grids scroll; root no `AutoScroll` | `SystemColors` + hard-coded priority colors |
| `UserGuideView` | Header 56 px | ~300+ px | Depends on child | `SystemColors` |
| `SimpleUpdateView` | Auto-sized header | Responsive down to 350 px | Root `AutoScroll = true` | `DialogTheme` |
| `LogViewerPanel` | Top 48 + stats 60 + filters 82 px | **~800+ px** (standalone window) | List/detail scroll; root no `AutoScroll` | Own `ViewerTheme` |

### 6.3 Task Pane Family Comparison

| Issue | Evidence |
|-------|----------|
| **No shared task-pane theme** | `SystemColors`, `DialogTheme`, `ViewerTheme`, `EtlStyles.css` each define surfaces/accents independently. |
| **Scrolling inconsistent** | Only `SimpleUpdateView` sets root `AutoScroll`; others rely on child controls. |
| **Width assumptions vary** | `SimpleUpdateView` is responsive; `LogViewerPanel` needs a full window. |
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

