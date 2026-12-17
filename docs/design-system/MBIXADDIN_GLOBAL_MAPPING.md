# mbiXaddin → MbiX Design System Global Mapping

**Repository:** `C:/Users/User01/source/repos/mbiXaddin`  
**Purpose:** Classify important Add-in UI concepts for the future unified MbiX Design System.  
**Date:** 2026-08-09  

> **Charter:** This is an audit mapping only. It does not create tokens, modify code, or finalize the global Design System.

---

## Classification Legend

| Class | Meaning |
|-------|---------|
| **GLOBAL BRAND** | Concept/value that should exist across Website, mbi-lab, Add-in, and future products. |
| **GLOBAL SEMANTIC** | Meaning/state that is product-agnostic and should be shared globally. |
| **SHARED CONTRACT** | Interaction/layout pattern that can be described globally but implemented per platform. |
| **ADD-IN PROFILE** | Visual/behavioral contract specific to the Add-in (dialogs, task panes, windows, data). |
| **ADD-IN TASKPANE PROFILE** | Contract specific to narrow Office-hosted task panes. |
| **ADD-IN DIALOG PROFILE** | Contract specific to the Add-in's custom Fluent dialogs. |
| **ADD-IN DATA PROFILE** | Contract specific to Add-in data grids/tables. |
| **PRODUCT-SPECIFIC** | Concept/value tied to the Add-in's domain and not reusable across products. |
| **WINDOWS/OFFICE-NATIVE** | Belongs to the host platform; Design System should not replace it. |
| **LEGACY** | Older implementation that should be retired or absorbed into a profile. |
| **PENDING OTHER AUDITS** | Cannot be classified without evidence from Website, mbi-lab, or future audits. |

---

## 1. Brand Foundation

### 1.1 Future Palette Registry Architecture (Cross-Product Clarification)

The future MbiX palette system is an **extensible registry**, not a single fixed color value:

- **`brand`** — the default palette.
- **`alternatives`** — an extensible collection of optional palettes.
  - **`blue`** is currently the first registered alternative entry.
  - Additional alternatives may be registered later.

Implications:

1. `blue` is a mbi-lab-originated palette registered under `alternatives`, not a unique hard-coded global exception.
2. New palettes can be added without changing component contracts.
3. Every palette may provide light and dark schemes.
4. Add-in components must consume **semantic roles**, not palette identifiers.
5. The registry's existence does not require the Add-in to expose palette switching.
6. Office-native surfaces and `SystemColors` remain authoritative where appropriate.
7. Applying any alternative palette to the Add-in requires a future explicit decision.
8. This is documentation-only; the registry is **not** to be implemented during this pass.

### 1.2 Brand / Palette Classification

| Concept | Add-in Evidence | Classification | Notes |
|---------|-----------------|----------------|-------|
| Excel Green (host accent) | `#217346` in `DialogTheme.AccentPrimary` and `ViewerTheme.AccentExcelGreen` | **ADD-IN / EXCEL HOST ACCENT** | Accent tied to the Excel host; used in custom dialogs and the Log Viewer window. **Not the confirmed global MbiX brand color.** |
| Semantic success value | `#107C10` in `EtlStyles.css` | **ADD-IN SEMANTIC SUCCESS** | Used for success status in the HTML ETL Inspector. Not a brand color. |
| Fluent blue | `#0078D4` in `EtlStyles.css` and `DialogTheme.AccentQuestion` | **WINDOWS/OFFICE-NATIVE REFERENCE** | Microsoft Fluent reference color; not a MbiX brand color. |
| Future global `brand` palette | *preferred direction: mbi-lab green* | **GLOBAL BRAND (PENDING OTHER AUDITS)** | Exact global value is not finalized and must not be forced onto Office-native surfaces. |
| Optional `blue` palette | *mbi-lab product option* | **PRODUCT OPTION (PENDING OTHER AUDITS)** | Currently a mbi-lab product option; do not apply to the Add-in without a future explicit decision. |
| Neutral white surfaces | `Color.White`, `#FAFAFA` | **GLOBAL SEMANTIC** | Concept of surface layers is global; exact values may vary by platform. |
| Light gray borders | `#D8D8D8`, `#E5E5E5`, `#E1E1E1` | **ADD-IN PROFILE** / **GLOBAL SEMANTIC** | Semantic "subtle border" is global; WinForms values are add-in-specific. |
| Soft shadows | DWM shadows, HTML `box-shadow: 0 1px 2px ...` | **PENDING OTHER AUDITS** | Add-in shadows are subtle; compare with Website/mbi-lab. |

---

## 2. Semantic Colors

| Concept | Add-in Evidence | Classification | Notes |
|---------|-----------------|----------------|-------|
| Health: positive / ready evidence | `#217346` (host accent) / `#107C10` | **GLOBAL SEMANTIC** | Concept is global; exact value pending reconciliation. The Add-in does not yet have a fully independent **Success** role; positive evidence often routes through **Information**. |
| Health: warning | `#F0A400` / `#FFB900` | **GLOBAL SEMANTIC** | Concept is global; exact value pending reconciliation. |
| Health: error | `#DA3232` / `#D13438` | **GLOBAL SEMANTIC** | Concept is global; exact value pending reconciliation. |
| Information | `#0078D4` / `#217346` | **GLOBAL SEMANTIC** | Concept is global; Add-in uses both Fluent blue and Excel green for info accents. |
| Disabled / muted | `#787878`, `#696969`, `#A0A0A0` | **GLOBAL SEMANTIC** | Concept is global. |
| Offline | Ribbon state labels + icons | **PRODUCT-SPECIFIC** | Tied to Add-in connectivity model. |
| Expired / suspended / grace | License state labels | **PRODUCT-SPECIFIC** | Tied to Add-in licensing domain. |
| Teaser | Paywall state in ETL status | **PRODUCT-SPECIFIC** | Tied to Add-in tiering model. |

**Important:** `#217346` is the **Excel host accent**, not the global `brand` color. `#107C10` is a semantic success value, not a brand color.

---

## 3. Typography

| Concept | Add-in Evidence | Classification | Notes |
|---------|-----------------|----------------|-------|
| UI sans-serif font | `Segoe UI` / `Segoe UI Semibold` | **WINDOWS/OFFICE-NATIVE** | Windows platform font; Website/mbi-lab likely use different families. |
| Monospace font | `Consolas` / `Cascadia Code` | **GLOBAL SEMANTIC** | Concept of monospace for code/data is global; platform-specific faces. |
| Title type size | 13.5 pt Semibold | **ADD-IN DIALOG PROFILE** | Platform-specific sizing. |
| Body type size | 9.5 pt Regular | **ADD-IN DIALOG PROFILE** | Dense dialog body size. |
| Label type size | 9 pt Regular | **ADD-IN PROFILE** | Compact label size. |
| Section header | 8.25 pt Bold uppercase | **ADD-IN DIALOG PROFILE** | Add-in convention. |
| Type scale system | `DialogTheme.FontTitle/Body/Label/Section` | **ADD-IN PROFILE** / **SHARED CONTRACT** | The contract (hierarchy) is shareable; values are add-in-specific. |

---

## 4. Actions / Buttons

| Concept | Add-in Evidence | Classification | Notes |
|---------|-----------------|----------------|-------|
| Primary action | `FluentButton.IsPrimary = true` (filled accent) | **SHARED CONTRACT** | Global concept; Add-in implementation is WinForms-specific. |
| Secondary action | `FluentButton` non-primary (white + border) | **SHARED CONTRACT** | Global concept. |
| Destructive action | Not explicit | **PENDING OTHER AUDITS** | No evidence yet. |
| Toolbar action | WinForms `Button` in task panes | **ADD-IN TASKPANE PROFILE** | Platform-specific control. |
| Icon action | Ribbon buttons with state icons | **OFFICE-NATIVE** / **PRODUCT-SPECIFIC** | Office owns rendering; icon assets are add-in-specific. |
| Dialog action | `FluentButton` in dialog footer | **ADD-IN DIALOG PROFILE** | Implementation contract. |
| Button height | 28 px (scaled) | **ADD-IN DIALOG PROFILE** | Platform-specific metric. |
| Button radius | 5 px | **ADD-IN DIALOG PROFILE** | Could inform global radius family. |
| Focus ring | White dotted (primary), accent border (secondary) | **ADD-IN DIALOG PROFILE** | Accessibility pattern, platform-specific. |

---

## 5. Form Controls

| Concept | Add-in Evidence | Classification | Notes |
|---------|-----------------|----------------|-------|
| Text field | WinForms `TextBox` | **WINDOWS/OFFICE-NATIVE** | Standard control; contract for label/validation/error could be shared. |
| Search field | `TextBox` in Log Viewer | **ADD-IN WINDOW PROFILE** | Global search pattern; WinForms implementation. |
| Select / dropdown | WinForms `ComboBox` | **WINDOWS/OFFICE-NATIVE** | Standard control. |
| Checkbox | WinForms `CheckBox` | **WINDOWS/OFFICE-NATIVE** | Standard control. |
| Toggle | Ribbon `RibbonToggleButton` | **OFFICE-NATIVE** | Office control. |
| File picker | `SaveFileDialog` | **WINDOWS-NATIVE** | System dialog. |
| Validation message | `_lblInfo`, `EtlStyles` alerts | **SHARED CONTRACT** | Concept global; implementation add-in-specific. |

---

## 6. Navigation

| Concept | Add-in Evidence | Classification | Notes |
|---------|-----------------|----------------|-------|
| Ribbon tabs/groups | VSTO Ribbon | **OFFICE-NATIVE** | Excel owns this pattern. |
| Ribbon dynamic menus | `RibbonMenu` populated from DB | **OFFICE-NATIVE** / **PRODUCT-SPECIFIC** | Office pattern; content is add-in-specific. |
| Task-pane view switching | `HostControl` caches views | **ADD-IN TASKPANE PROFILE** | Add-in-specific chrome. |
| Tabs | `TabControl`, custom label tabs, `ComboBox` selector | **PENDING** | Three inconsistent implementations; needs consolidation before global mapping. |
| Accordion / disclosure | `FileListDialog` collapsible header | **SHARED CONTRACT** | Global pattern; add-in implementation. |
| Menus | Ribbon `RibbonMenu` | **OFFICE-NATIVE** | Office pattern. |

---

## 7. Containers / Layout

| Concept | Add-in Evidence | Classification | Notes |
|---------|-----------------|----------------|-------|
| Panel | `Panel` everywhere | **WINDOWS-NATIVE** | Standard container. |
| Card-like panel | `BufferedPanel` in `FileListDialog`, facts card in `SimpleUpdateView` | **SHARED CONTRACT** | Global card concept; WinForms implementation. |
| Section / settings group | Dialog content sections | **ADD-IN DIALOG PROFILE** | Could become shared section contract. |
| Footer panel | `LicenseActivationDialog` footer | **ADD-IN DIALOG PROFILE** | Dialog footer pattern. |
| Dialog signature band | `FluentDialog.DrawSignature` | **ADD-IN DIALOG PROFILE** | Product-mark pattern, possibly product-specific. |

---

## 8. Feedback / Status

Statuses should be treated as separate semantic axes, not one flat enum.

### 8.1 Connectivity

| Concept | Add-in Evidence | Classification | Notes |
|---------|-----------------|----------------|-------|
| `connected` | Network monitor healthy state | **GLOBAL SEMANTIC** | |
| `disconnected` / `offline` | Ribbon connectivity state | **GLOBAL SEMANTIC** / **PRODUCT-SPECIFIC** | Concept global; Excel-specific presentation is add-in-specific. |

### 8.2 Health

| Concept | Add-in Evidence | Classification | Notes |
|---------|-----------------|----------------|-------|
| `healthy` / positive evidence | ETL `SYNCED`, up-to-date states | **GLOBAL SEMANTIC** | |
| `warning` | `ModernDialog` Warning, ETL `PARTIAL`, ribbon warning | **GLOBAL SEMANTIC** | |
| `error` | `ModernDialog` Error, ETL `FAILED`, Log Viewer ERROR | **GLOBAL SEMANTIC** | |

### 8.3 Activity

| Concept | Add-in Evidence | Classification | Notes |
|---------|-----------------|----------------|-------|
| `idle` | Default ribbon labels | **GLOBAL SEMANTIC** | |
| `checking` | Ribbon "Checking..." | **GLOBAL SEMANTIC** | |
| `syncing` | Ribbon "Syncing..." | **GLOBAL SEMANTIC** | |
| `downloading` | Ribbon "Downloading...", icon/asset sync | **GLOBAL SEMANTIC** | |
| `loading` | Spinner label, table loads | **GLOBAL SEMANTIC** | |

### 8.4 Freshness

| Concept | Add-in Evidence | Classification | Notes |
|---------|-----------------|----------------|-------|
| `current` / `up-to-date` | Ribbon data/update state | **GLOBAL SEMANTIC** | |
| `stale` | `StaleDataNotifier` | **GLOBAL SEMANTIC** | |
| `never-synced` | ETL `NEVER_SYNCED` | **GLOBAL SEMANTIC** / **PRODUCT-SPECIFIC** | **Not equivalent to `pending`**; freshness state, not activity state. |
| `cached` | Icon/asset sync state | **GLOBAL SEMANTIC** / **PRODUCT-SPECIFIC** | |

### 8.5 Availability

| Concept | Add-in Evidence | Classification | Notes |
|---------|-----------------|----------------|-------|
| `enabled` / `disabled` | Disabled buttons, gray states | **GLOBAL SEMANTIC** | |
| `blocked` | Protected workbook blocks export | **GLOBAL SEMANTIC** / **PRODUCT-SPECIFIC** | |

### 8.6 Readiness

| Concept | Add-in Evidence | Classification | Notes |
|---------|-----------------|----------------|-------|
| `ready` | Positive ribbon/ETL states | **GLOBAL SEMANTIC** | **Do not assume `up-to-date` always means `ready`;** readiness depends on license, connectivity, required updates, etc. |
| `not-ready` | Update required, license issues | **GLOBAL SEMANTIC** | |

### 8.7 Alert / Feedback Presentation

| Concept | Add-in Evidence | Classification | Notes |
|---------|-----------------|----------------|-------|
| Information alert | `ModernDialog` Information, blue/green accents | **GLOBAL SEMANTIC** | |
| Positive / ready alert | Green accents, ETL success badges | **GLOBAL SEMANTIC** | Independent **Success** dialog role not yet fully established. |
| Warning alert | `ModernDialog` Warning, amber badges | **GLOBAL SEMANTIC** | |
| Error alert | `ModernDialog` Error, red badges | **GLOBAL SEMANTIC** | |
| Progress | ASCII progress bar, spinner label | **SHARED CONTRACT** | Global concept; platform-specific rendering. |
| Loading state | Spinner, "Loading..." ribbon labels | **SHARED CONTRACT** | |
| Empty state | Labels in task panes | **SHARED CONTRACT** | |
| Error state | Error dialogs + labels | **SHARED CONTRACT** | |

### 8.8 Product-Specific Status Concepts

| Concept | Add-in Evidence | Classification | Notes |
|---------|-----------------|----------------|-------|
| Subscription status | Ribbon + `LicenseActivationDialog` | **PRODUCT-SPECIFIC** | Licensing domain. |
| Update status | Ribbon + `SimpleUpdateView` | **PRODUCT-SPECIFIC** | Add-in update domain. |
| Sync status terminology | `cached`, `synced`, `deferred` | **PRODUCT-SPECIFIC** | Add-in sync domain. |
| Paywall status | `teaser` | **PRODUCT-SPECIFIC** | Tiering domain. |
| License states | `expired`, `suspended`, `grace`, `unverified` | **PRODUCT-SPECIFIC** | Licensing domain. |

---

## 9. Data / Grids / Tables

| Concept | Add-in Evidence | Classification | Notes |
|---------|-----------------|----------------|-------|
| DataGridView grid | Native WinForms | **WINDOWS-NATIVE** | Do not replace with web-style grid. |
| ListView details | Native WinForms (owner-drawn) | **WINDOWS-NATIVE** | |
| HTML table | ETL Inspector generated tables | **PRODUCT-SPECIFIC** | Diagnostic-only. |
| Excel ListObject table | `WorksheetRenderer` / `ExportEngine` | **OFFICE-NATIVE** | Excel platform output. |
| Header styling | `SystemColors.ControlLight`, `#F3F3F3` | **ADD-IN DATA PROFILE** | Could share header intent. |
| Row selection color | `SystemColors.Highlight`, green tint | **ADD-IN DATA PROFILE** | |
| Alternating rows | `SystemColors.ControlLightLight` | **ADD-IN DATA PROFILE** | |
| Row height (compact) | 22–24 px | **ADD-IN DATA PROFILE** | |
| Column sorting | Not implemented | **PENDING** | |
| Column filtering | In-memory in Log Viewer; table selector in Data Explorer | **ADD-IN DATA PROFILE** | |
| Empty grid state | "Table is empty", "No entries match" | **SHARED CONTRACT** | |
| Loading grid state | Spinner overlay | **SHARED CONTRACT** | |
| Export action | "Export to Sheet", `.txt` export | **ADD-IN DATA PROFILE** | |
| Status column / pill | Priority colors, level pills, count badges | **ADD-IN DATA PROFILE** | Global "status column" concept. |

---

## 10. Iconography

| Concept | Add-in Evidence | Classification | Notes |
|---------|-----------------|----------------|-------|
| Semantic info icon | `ModernDialog` circle-"i" | **GLOBAL SEMANTIC** | Concept global; asset platform-specific. |
| Semantic warning icon | `ModernDialog` triangle-"!" | **GLOBAL SEMANTIC** | |
| Semantic error icon | `ModernDialog` circle-X | **GLOBAL SEMANTIC** | |
| Semantic question icon | `ModernDialog` circle-"?" | **GLOBAL SEMANTIC** | |
| Ribbon icon assets | ~322 PNG/SVG files in `Icons/` | **ADD-IN PROFILE** / **PRODUCT-SPECIFIC** | Assets are add-in-specific; icon-state mapping concept is shared. |
| Office Mso icons | `Mso:<OfficeImageId>` | **OFFICE-NATIVE** | |
| ETL status bullets | Colored Unicode `&#9679;` | **PRODUCT-SPECIFIC** | |
| Ribbon menu emoji | `✅`, `⚠`, `⏳`, `🔒` | **ADD-IN PROFILE** | Text-based status icons. |
| DPI-aware icon rendering | `IconService` | **ADD-IN PROFILE** | Platform-specific implementation. |

---

## 11. Accessibility

| Concept | Add-in Evidence | Classification | Notes |
|---------|-----------------|----------------|-------|
| AccessibleName on custom controls | Missing | **ADD-IN PROFILE** (debt) | Must be added. |
| Keyboard close button | Missing | **ADD-IN DIALOG PROFILE** (debt) | Escape works; visible focusable close does not. |
| Tab order management | Implicit | **ADD-IN PROFILE** (debt) | Needs explicit management. |
| Focus visibility | Weak on secondary buttons and custom lists | **ADD-IN PROFILE** (debt) | |
| High contrast support | Partial (`SystemColors` in some panes) | **WINDOWS-NATIVE** / **ADD-IN PROFILE** | Dialogs use fixed colors. |
| Color-only status | HTML status dots | **ADD-IN PROFILE** (debt) | Add text alternatives. |
| Per-monitor DPI | Not implemented | **WINDOWS-NATIVE** / **ADD-IN PROFILE** | |

---

## 12. Density

| Concept | Add-in Evidence | Classification | Notes |
|---------|-----------------|----------------|-------|
| Comfortable density | Dialogs with 24 px padding | **ADD-IN DIALOG PROFILE** | |
| Compact density | Task panes ~22–24 px row heights | **ADD-IN TASKPANE PROFILE** | |
| Dense density | Log Viewer 24 px rows, packed UI | **ADD-IN WINDOW PROFILE** | |
| Control height (button) | 28 px | **ADD-IN DIALOG PROFILE** | |
| Row height (grid) | 22–24 px | **ADD-IN DATA PROFILE** | |
| Header height (grid) | 26–28 px | **ADD-IN DATA PROFILE** | |
| Toolbar height | 48–82 px depending on view | **ADD-IN PROFILE** | Needs standardization. |

---

## 13. Motion / Transitions

| Concept | Add-in Evidence | Classification | Notes |
|---------|-----------------|----------------|-------|
| Dialog fade-in | Opacity timer | **ADD-IN DIALOG PROFILE** | Platform-specific. |
| Outside-click buzz | Shake + beep + red flash | **ADD-IN DIALOG PROFILE** | Accessibility feedback. |
| Hover states | `FluentButton`, list hover | **ADD-IN PROFILE** | Global hover concept. |
| No other motion | — | **PENDING OTHER AUDITS** | Website/mbi-lab may have richer motion. |

---

## 14. Product-Specific Concepts

These should remain outside the global Design System:

| Concept | Why Product-Specific |
|---------|----------------------|
| Excel Ribbon tab structure | Excel-only command organization. |
| Region selector (Egypt/GCC) | Domain-specific geography model. |
| BOQ / Resources / Procurement menus | Construction-cost domain. |
| Hydrocarbon/Energy Hub buttons | Domain-specific data sets. |
| HWID activation flow | Licensing mechanism. |
| Plan tiers (Free/Pro/etc.) | Business model. |
| ETL Inspector | Developer-only diagnostic tool. |
| Log Viewer | Developer-only diagnostic tool. |
| Sync terminology (`cached`, `deferred`, `teaser`) | Add-in data-sync domain. |
| License terminology (`expired`, `suspended`, `grace`) | Add-in licensing domain. |

---

## 15. Windows / Office-Native Concepts

These should remain native and not be replaced by custom web-style controls:

| Concept | Platform |
|---------|----------|
| Excel Ribbon | Office Fluent UI |
| VSTO Ribbon controls | Office |
| WinForms `ComboBox` | Windows |
| WinForms `TextBox` | Windows |
| WinForms `CheckBox` | Windows |
| WinForms `Button` (standard) | Windows |
| `DataGridView` | Windows |
| `ListView` | Windows |
| `TabControl` | Windows |
| `SplitContainer` | Windows |
| `SaveFileDialog` | Windows |
| `MessageBox` (Classic fallback) | Windows — **WINDOWS-NATIVE SAFETY FALLBACK**; intentional compatibility path when the custom Fluent renderer cannot be used. |
| Excel `ListObject` | Excel |
| Excel status bar | Excel |

---

## 16. Legacy / Debt

| Concept | Evidence | Recommendation |
|---------|----------|----------------|
| Legacy `WebBrowser` (IE) | `EtlInspectorView` | Evaluate WebView2 migration for ETL Inspector only if strategic. |
| Classic `MessageBox` fallback | `DialogHelper.Mode.Classic` | **WINDOWS-NATIVE SAFETY FALLBACK**. Do not deprecate; retain for cases where the custom Fluent renderer cannot be used. |
| Hard-coded fonts in `ModernDialog` | `ModernDialog.cs:130-131` | Consume `DialogTheme` fonts. |
| Hard-coded fonts in `FluentButton` | `FluentButton.cs:41` | Consume `DialogTheme` fonts. |
| Three parallel custom neutral palettes | `DialogTheme`, `ViewerTheme`, `EtlStyles` | Reconcile into a shared Add-in neutral scale where appropriate. Do not treat `SystemColors` usage in native task panes as duplication to replace. |
| Duplicated Excel host accent | `DialogTheme.AccentPrimary`, `ViewerTheme.AccentExcelGreen` | Single source of truth for the Add-in/Excel host accent. This is **not** the global `brand` color. |
| Implicit tab order | All UI files | Add explicit `TabIndex`. |
| Missing accessible names | Custom controls | Add `AccessibleName`/`Description`/`Role`. |

---

## 17. Pending Other Audits

The following cannot be finalized without evidence from the Website and mbi-lab audits:

| Concept | Why Pending |
|---------|-------------|
| Exact global `brand` palette | Add-in uses `#217346` as Excel host accent and `#107C10` as semantic success; Website/mbi-lab values unknown. `#217346` is **not** the confirmed global brand color. |
| Global semantic color values | Need to compare exact reds/oranges/blues across products. |
| Global type scale | Website/mbi-lab likely use different families/sizes. |
| Global radius scale | Add-in uses 4–6 px; compare with other products. |
| Global shadow/elevation system | Add-in shadows are minimal; compare with Website. |
| Global spacing scale | Need cross-product comparison. |
| Motion/transition vocabulary | Add-in has minimal motion; compare with Website/mbi-lab. |
| Card/panel pattern | Concept supported, but exact contract needs cross-product alignment. |
| Empty/loading/error state contracts | Supported, but need Website/mbi-lab evidence. |
| Destructive action pattern | No Add-in evidence; check other products. |

---

## 18. Cross-Product Evidence Alignment

### 18.1 Concepts Supported by Add-in Evidence

| Known Concept (from mbi-lab/Website) | Add-in Evidence | Alignment |
|--------------------------------------|-----------------|-----------|
| Status: `ready` (readiness) | Ribbon "Up-to-date", ETL `SYNCED` | ✅ Supported. Note: `up-to-date` does not always mean `ready`; readiness also depends on license/connectivity/updates. |
| Status: `warning` (health) | `ModernDialog` Warning, ETL `PARTIAL` | ✅ Supported |
| Status: `error` (health) | `ModernDialog` Error, ETL `FAILED` | ✅ Supported |
| Status: `pending` / activity states | Ribbon "Syncing...", "Checking...", "Downloading..." | ✅ Supported. `NEVER_SYNCED` is a **freshness** state, not `pending`. |
| Status: `disabled` (availability) | Disabled buttons, gray states | ✅ Supported |
| Status: `running` / `loading` (activity) | Spinner, "Loading..." labels | ✅ Supported |
| Reusable card/panel | `FileListDialog`, `SimpleUpdateView` | ✅ Supported |
| Empty state | Task-pane labels | ✅ Supported |
| Loading state | Spinner, progress bar | ✅ Supported |
| Error state | Error dialogs + labels | ✅ Supported |

**Caveat:** An independent **Success** dialog/alert role is not yet fully established. Positive evidence in `ModernDialog` routes through **Information**.

### 18.2 Concepts Not Yet Supported by Add-in Evidence

| Known Concept (from mbi-lab/Website) | Add-in Evidence | Alignment |
|--------------------------------------|-----------------|-----------|
| Comfortable/editorial density | Dialogs are compact; no editorial surfaces | ⚠️ Not supported |
| Monospace website profile | Only code/data uses monospace | ⚠️ Limited |
| Cream/mint surfaces | Add-in uses white/gray/green accents | ⚠️ Different palette |
| Technical grid (website style) | Native `DataGridView` only | ⚠️ Different |
| Pill CTAs | `FluentButton` is rounded but not pill-shaped | ⚠️ Different |
| Token-driven CSS | Only ETL HTML has inline CSS | ⚠️ Different architecture |
| Chrome side panel (mbi-lab) | Custom Task Pane is similar but Office-hosted | ⚠️ Platform difference |

---

## 19. Summary Matrix

| Category | GLOBAL BRAND | GLOBAL SEMANTIC | SHARED CONTRACT | ADD-IN PROFILE | WINDOWS/OFFICE-NATIVE | PRODUCT-SPECIFIC | PENDING |
|----------|:------------:|:---------------:|:---------------:|:--------------:|:---------------------:|:----------------:|:-------:|
| Excel Green host accent | | | | ✅ | | | |
| Future global `brand` palette | ✅ | | | | | | ✅ |
| Success/warning/error/info semantics | | ✅ | | | | | ✅ |
| Type hierarchy | | | ✅ | ✅ | | | |
| Primary/secondary actions | | | ✅ | ✅ | | | |
| Text/select/checkbox controls | | | | | ✅ | | |
| Ribbon tabs/menus | | | | | ✅ | | |
| `MessageBox` safety fallback | | | | | ✅ | | |
| Dialog chrome | | | | ✅ | | | |
| Task-pane chrome | | | | ✅ | | | |
| Window layout (Log Viewer) | | | | ✅ | | | |
| DataGridView behavior | | | | | ✅ | | |
| DataGridView styling | | | | ✅ | | | |
| Status semantics (axes) | | ✅ | ✅ | | | | |
| Progress/loading/empty/error states | | | ✅ | | | | |
| Card/panel | | | ✅ | ✅ | | | |
| Icon-state mapping | | | ✅ | ✅ | | | |
| Accessibility metadata | | | | ✅ | | | |
| Density profiles | | | | ✅ | | | | |
| Product/domain states | | | | | | ✅ | |
| ETL/Log diagnostics | | | | | | ✅ | |
| Exact token values | | | | | | | ✅ |

---

*End of mapping. No production code was modified.*
