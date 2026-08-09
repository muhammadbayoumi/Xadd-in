# mbiXaddin → MbiX Design System Global Mapping

**Repository:** `C:/Users/User01/source/repos/mbiXaddin`  
**Purpose:** Classify important Add-in UI concepts for the future unified MbiX Design System.  
**Date:** 2026-08-09  

> **Charter:** This is an audit mapping only. It does not create tokens, modify code, or finalize the global Design System.

---

## Classification Legend

| Class | Meaning |
|-------|---------|
| **GLOBAL BRAND** | Concept/value that should exist across Website, ScrapeX, Add-in, and future products. |
| **GLOBAL SEMANTIC** | Meaning/state that is product-agnostic and should be shared globally. |
| **SHARED CONTRACT** | Interaction/layout pattern that can be described globally but implemented per platform. |
| **ADD-IN PROFILE** | Visual/behavioral contract specific to the Add-in (dialogs, task panes, windows, data). |
| **ADD-IN TASKPANE PROFILE** | Contract specific to narrow Office-hosted task panes. |
| **ADD-IN DIALOG PROFILE** | Contract specific to the Add-in's custom Fluent dialogs. |
| **ADD-IN DATA PROFILE** | Contract specific to Add-in data grids/tables. |
| **PRODUCT-SPECIFIC** | Concept/value tied to the Add-in's domain and not reusable across products. |
| **WINDOWS/OFFICE-NATIVE** | Belongs to the host platform; Design System should not replace it. |
| **LEGACY** | Older implementation that should be retired or absorbed into a profile. |
| **PENDING OTHER AUDITS** | Cannot be classified without evidence from Website, ScrapeX, or future audits. |

---

## 1. Brand Foundation

| Concept | Add-in Evidence | Classification | Notes |
|---------|-----------------|----------------|-------|
| Brand green | `#217346` (Excel Green) in `DialogTheme.AccentPrimary` and `ViewerTheme.AccentExcelGreen` | **GLOBAL BRAND** / **PENDING OTHER AUDITS** | Strong candidate, but must be reconciled with Website/ScrapeX brand greens. |
| Success green | `#107C10` in `EtlStyles.css` | **PENDING OTHER AUDITS** | Differs from Add-in brand green; needs reconciliation. |
| Fluent blue | `#0078D4` in `EtlStyles.css` and `DialogTheme.AccentQuestion` | **WINDOWS/OFFICE-NATIVE** | Microsoft Fluent reference color; not a MbiX brand color. |
| Neutral white surfaces | `Color.White`, `#FAFAFA` | **GLOBAL SEMANTIC** | Concept of surface layers is global; exact values may vary by platform. |
| Light gray borders | `#D8D8D8`, `#E5E5E5`, `#E1E1E1` | **ADD-IN PROFILE** / **GLOBAL SEMANTIC** | Semantic "subtle border" is global; WinForms values are add-in-specific. |
| Soft shadows | DWM shadows, HTML `box-shadow: 0 1px 2px ...` | **PENDING OTHER AUDITS** | Add-in shadows are subtle; compare with Website/ScrapeX. |

---

## 2. Semantic Colors

| Concept | Add-in Evidence | Classification | Notes |
|---------|-----------------|----------------|-------|
| Success | `#217346` / `#107C10` | **GLOBAL SEMANTIC** | Concept is global; exact value pending reconciliation. |
| Warning | `#F0A400` / `#FFB900` | **GLOBAL SEMANTIC** | Concept is global; exact value pending reconciliation. |
| Error | `#DA3232` / `#D13438` | **GLOBAL SEMANTIC** | Concept is global; exact value pending reconciliation. |
| Information | `#0078D4` / `#217346` | **GLOBAL SEMANTIC** | Concept is global; Add-in uses both blue and green for info. |
| Disabled / muted | `#787878`, `#696969`, `#A0A0A0` | **GLOBAL SEMANTIC** | Concept is global. |
| Offline | Ribbon state labels + icons | **PRODUCT-SPECIFIC** | Tied to Add-in connectivity model. |
| Expired / suspended / grace | License state labels | **PRODUCT-SPECIFIC** | Tied to Add-in licensing domain. |
| Teaser | Paywall state in ETL status | **PRODUCT-SPECIFIC** | Tied to Add-in tiering model. |

---

## 3. Typography

| Concept | Add-in Evidence | Classification | Notes |
|---------|-----------------|----------------|-------|
| UI sans-serif font | `Segoe UI` / `Segoe UI Semibold` | **WINDOWS/OFFICE-NATIVE** | Windows platform font; Website/ScrapeX likely use different families. |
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

| Concept | Add-in Evidence | Classification | Notes |
|---------|-----------------|----------------|-------|
| Success alert | `ModernDialog` Information, green badges | **GLOBAL SEMANTIC** | Cross-product concept. |
| Warning alert | `ModernDialog` Warning, amber badges | **GLOBAL SEMANTIC** | Cross-product concept. |
| Error alert | `ModernDialog` Error, red badges | **GLOBAL SEMANTIC** | Cross-product concept. |
| Info alert | `ModernDialog` Information, blue badges | **GLOBAL SEMANTIC** | Cross-product concept. |
| Offline status | Ribbon label + icon | **PRODUCT-SPECIFIC** | |
| Subscription status | Ribbon + `LicenseActivationDialog` | **PRODUCT-SPECIFIC** | |
| Update status | Ribbon + `SimpleUpdateView` | **PRODUCT-SPECIFIC** | |
| Sync status | Ribbon labels + `EtlStyles` badges | **PRODUCT-SPECIFIC** | Domain concept. |
| Progress | ASCII progress bar, spinner label | **SHARED CONTRACT** | Global progress concept; platform-specific rendering. |
| Loading state | Spinner, "Loading..." ribbon labels | **SHARED CONTRACT** | Global concept. |
| Empty state | Labels in task panes | **SHARED CONTRACT** | Global concept. |
| Error state | Error dialogs + labels | **SHARED CONTRACT** | Global concept. |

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
| No other motion | — | **PENDING OTHER AUDITS** | Website/ScrapeX may have richer motion. |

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
| `MessageBox` | Windows |
| Excel `ListObject` | Excel |
| Excel status bar | Excel |

---

## 16. Legacy / Debt

| Concept | Evidence | Recommendation |
|---------|----------|----------------|
| Legacy `WebBrowser` (IE) | `EtlInspectorView` | Evaluate WebView2 migration for ETL Inspector only if strategic. |
| Classic `MessageBox` fallback | `DialogHelper.Mode.Classic` | Deprecate; always use Fluent family. |
| Hard-coded fonts in `ModernDialog` | `ModernDialog.cs:130-131` | Consume `DialogTheme` fonts. |
| Hard-coded fonts in `FluentButton` | `FluentButton.cs:41` | Consume `DialogTheme` fonts. |
| Three parallel neutral palettes | `DialogTheme`, `ViewerTheme`, `EtlStyles` | Consolidate. |
| Duplicated Excel green | `DialogTheme.AccentPrimary`, `ViewerTheme.AccentExcelGreen` | Single source of truth. |
| Implicit tab order | All UI files | Add explicit `TabIndex`. |
| Missing accessible names | Custom controls | Add `AccessibleName`/`Description`/`Role`. |

---

## 17. Pending Other Audits

The following cannot be finalized without evidence from the Website and ScrapeX audits:

| Concept | Why Pending |
|---------|-------------|
| Exact global brand green | Add-in uses `#217346` / `#107C10`; Website/ScrapeX values unknown. |
| Global semantic color values | Need to compare exact reds/oranges/blues across products. |
| Global type scale | Website/ScrapeX likely use different families/sizes. |
| Global radius scale | Add-in uses 4–6 px; compare with other products. |
| Global shadow/elevation system | Add-in shadows are minimal; compare with Website. |
| Global spacing scale | Need cross-product comparison. |
| Motion/transition vocabulary | Add-in has minimal motion; compare with Website/ScrapeX. |
| Card/panel pattern | Concept supported, but exact contract needs cross-product alignment. |
| Empty/loading/error state contracts | Supported, but need Website/ScrapeX evidence. |
| Destructive action pattern | No Add-in evidence; check other products. |

---

## 18. Cross-Product Evidence Alignment

### 18.1 Concepts Supported by Add-in Evidence

| Known Concept (from ScrapeX/Website) | Add-in Evidence | Alignment |
|--------------------------------------|-----------------|-----------|
| Status: `ready` | Ribbon "Up-to-date", ETL `SYNCED` | ✅ Supported |
| Status: `warning` | `ModernDialog` Warning, ETL `PARTIAL` | ✅ Supported |
| Status: `error` | `ModernDialog` Error, ETL `FAILED` | ✅ Supported |
| Status: `pending` | Ribbon "Syncing...", ETL `NEVER_SYNCED` | ✅ Supported |
| Status: `disabled` | Disabled buttons, gray status | ✅ Supported |
| Status: `running` / `loading` | Spinner, "Loading..." labels | ✅ Supported |
| Reusable card/panel | `FileListDialog`, `SimpleUpdateView` | ✅ Supported |
| Empty state | Task-pane labels | ✅ Supported |
| Loading state | Spinner, progress bar | ✅ Supported |
| Error state | Error dialogs + labels | ✅ Supported |

### 18.2 Concepts Not Yet Supported by Add-in Evidence

| Known Concept (from ScrapeX/Website) | Add-in Evidence | Alignment |
|--------------------------------------|-----------------|-----------|
| Comfortable/editorial density | Dialogs are compact; no editorial surfaces | ⚠️ Not supported |
| Monospace website profile | Only code/data uses monospace | ⚠️ Limited |
| Cream/mint surfaces | Add-in uses white/gray/green accents | ⚠️ Different palette |
| Technical grid (website style) | Native `DataGridView` only | ⚠️ Different |
| Pill CTAs | `FluentButton` is rounded but not pill-shaped | ⚠️ Different |
| Token-driven CSS | Only ETL HTML has inline CSS | ⚠️ Different architecture |
| Chrome side panel (ScrapeX) | Custom Task Pane is similar but Office-hosted | ⚠️ Platform difference |

---

## 19. Summary Matrix

| Category | GLOBAL BRAND | GLOBAL SEMANTIC | SHARED CONTRACT | ADD-IN PROFILE | WINDOWS/OFFICE-NATIVE | PRODUCT-SPECIFIC | PENDING |
|----------|:------------:|:---------------:|:---------------:|:--------------:|:---------------------:|:----------------:|:-------:|
| Brand green | ✅ | | | | | | |
| Success/warning/error/info colors | | ✅ | | | | | |
| Type hierarchy | | | ✅ | ✅ | | | |
| Primary/secondary actions | | | ✅ | ✅ | | | |
| Text/select/checkbox controls | | | | | ✅ | | |
| Ribbon tabs/menus | | | | | ✅ | | |
| Dialog chrome | | | | ✅ | | | |
| Task-pane chrome | | | | ✅ | | | |
| Window layout (Log Viewer) | | | | ✅ | | | |
| DataGridView styling | | | | ✅ | ✅ | | |
| Status semantics | | ✅ | ✅ | | | | |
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
