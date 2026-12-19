# RibbonControlService — Complete Guide

> **Data-driven Ribbon configuration** that binds Google Sheet rows to any VSTO Ribbon control:  
> dynamic menus, single buttons, and region-aware buttons — all from one table.

---

## Table of Contents

1. [Overview](#1-overview)
2. [Architecture — How It Works](#2-architecture)
3. [CONTROL_KEY — The Binding Mechanism](#3-control_key)
4. [Three Binding Patterns](#4-three-binding-patterns)
5. [Menu Filling — FillMenu()](#5-menu-filling)
6. [Button Binding — BindButton()](#6-button-binding)
7. [Region-Aware Buttons](#7-region-aware-buttons)
8. [Region Dropdown — PopulateRegionDropdown()](#8-region-dropdown)
9. [Display Resolution — 3-Layer Inheritance](#9-display-resolution)
10. [Google Sheet Layout](#10-google-sheet-layout)
11. [Integration with mbiXRibbon](#11-integration-with-mbixribbon)
12. [Integration with RibbonContentBuilder](#12-integration-with-RibbonContentBuilder)
13. [Action Routing](#13-action-routing)
14. [Real-World Examples](#14-real-world-examples)
15. [Troubleshooting](#15-troubleshooting)
16. [Migration from DynamicRibbonService](#16-migration)

---

## 1. Overview

### What it does

`RibbonControlService` reads rows from `SYS_RIBBON_CONTROLS` (Google Sheet → SQLite) and applies
them to VSTO Ribbon controls at runtime. One table controls your entire Ribbon:

| API Method | Target Control | Use Case |
|---|---|---|
| `FillMenu(menu, controlKey)` | `RibbonMenu` | Dynamic dropdown with hierarchical items |
| `BindButton(button)` | `RibbonButton` | Single button configured from the table |
| `RebindAllButtons()` | All registered buttons | Refresh after region change |
| `PopulateRegionDropdown(dd, factory)` | `RibbonDropDown` | Region selector |

### What changed from DynamicRibbonService (v1)

| Feature | v1 (DynamicRibbonService) | v2 (RibbonControlService) |
|---|---|---|
| Supports menus | ✅ | ✅ |
| Supports single buttons | ❌ | ✅ |
| Region-aware buttons | ❌ | ✅ (label/action changes per region) |
| Multiple menus | ❌ (all rows → one menu) | ✅ (CONTROL_KEY filters per menu) |
| Region dropdown duplicates | ⚠️ Bug after sync | ✅ Fixed (Clear() built-in) |
| Entity class | `RibbonMenuEntity` | `RibbonControlEntity` |
| DB table | `_SYS_RIBBON_MENU` | `_SYS_RIBBON_CONTROLS` |

### Relationship to RibbonContentBuilder

`RibbonControlService` and `RibbonContentBuilder` serve **different purposes**:

| Aspect | RibbonControlService | RibbonContentBuilder |
|---|---|---|
| **Data source** | `SYS_RIBBON_CONTROLS` table | MetadataRegistry, SQLite, SQL, in-memory |
| **Purpose** | Config-driven (what appears where) | Code-driven (build menus from data) |
| **Hierarchy** | PARENT_KEY in the table | Automatic (GroupBy, ExpandViews) |
| **Region filter** | Built-in (REGION column) | Not built-in (use EntityFilter) |
| **Button support** | ✅ Single buttons | ❌ Menus only |
| **When to use** | "I want to control Ribbon layout from Google Sheet" | "I want to build a menu from entity metadata" |

They can coexist — use `RibbonControlService` for region-aware menus and standalone buttons,
and `RibbonContentBuilder` for complex entity/source/query-based menus.

---

## 2. Architecture

### Data Flow

```
Google Sheet (SYS_RIBBON_CONTROLS)
    ↓ sync
SQLite (_SYS_RIBBON_CONTROLS)
    ↓ LoadMenuItems()
List<RibbonControlEntity> (cached in memory)
    ↓ Group by CONTROL_KEY
    ├── "mnuDynamic" (5 rows) → FillMenu() → RibbonMenu items
    ├── "menu2" (3 rows)      → FillMenu() → RibbonMenu items
    ├── "btnDiesel" (1 row)   → BindButton() → RibbonButton config
    └── "btnBitumen" (3 rows) → BindButton() → region-aware RibbonButton
```

### Lazy Loading

Data is loaded **once** on first access and cached until `Refresh()` is called:

```csharp
// First call → loads from SQLite
_ribbon.FillMenu(menu, "mnuDynamic");

// Subsequent calls → uses cached data (fast)
_ribbon.FillMenu(menu2, "menu2");
_ribbon.BindButton(btnDiesel);

// After sync → clear cache, next call reloads
_ribbon.Refresh();
```

### Thread Safety

- Region switching is thread-safe (simple string assignment)
- Data loading uses `lock` for double-check pattern
- Button rebinding iterates a private dictionary (safe from UI thread)

---

## 3. CONTROL_KEY — The Binding Mechanism

### What is CONTROL_KEY?

Every VSTO Ribbon control has a `Name` property (set in the Ribbon Designer XML).
`CONTROL_KEY` in `SYS_RIBBON_CONTROLS` **must match** this name exactly.

### Examples

```
Ribbon Designer (XML):                    SYS_RIBBON_CONTROLS:
┌──────────────────────────┐             ┌─────────────────────┐
│ mnuDynamic  (RibbonMenu) │ ←── match → │ CONTROL_KEY = "mnuDynamic" │
│ menu2       (RibbonMenu) │ ←── match → │ CONTROL_KEY = "menu2"      │
│ btnDiesel   (RibbonButton)│ ←── match → │ CONTROL_KEY = "btnDiesel"  │
│ btnBitumen  (RibbonButton)│ ←── match → │ CONTROL_KEY = "btnBitumen" │
└──────────────────────────┘             └─────────────────────┘
```

### Default Value

If `CONTROL_KEY` is null or empty, it defaults to `"mnuDynamic"`.
This ensures **backward compatibility** with existing rows that had no `CONTROL_KEY` column.

### Case Sensitivity

Comparison is **case-insensitive**: `"mnuDynamic"` matches `"MNUDYNAMIC"`.

---

## 4. Three Binding Patterns

### Pattern A: Menu with Multiple Items

Multiple rows share the same `CONTROL_KEY` pointing to a `RibbonMenu`:

```
ITEM_KEY   | CONTROL_KEY | PARENT_KEY | REGION | ACTION_CLASS | ACTION_TAG    | LABEL
mnu_mats   | mnuDynamic  |            | GLOBAL | Menu         |               | Materials
btn_bit_eg | mnuDynamic  | mnu_mats   | EG     | ExportEntity | T_BITUMEN|EG  |
btn_bit_sa | mnuDynamic  | mnu_mats   | SA     | ExportEntity | T_BITUMEN|SA  |
btn_diesel | mnuDynamic  | mnu_mats   | GLOBAL | ExportEntity | T_DIESEL      |
mnu_boq    | mnuDynamic  |            | GLOBAL | Menu         |               | BOQ
btn_garb   | mnuDynamic  | mnu_boq    | EG     | ExportEntity | T_GARB_BOQ    |
```

**Result when region = Egypt:**
```
mnuDynamic ▼
├── 📁 Materials
│   ├── بيتومين مصر
│   └── Diesel
└── 📁 BOQ
    └── بنود الهيئة
```

**Result when region = Saudi:**
```
mnuDynamic ▼
├── 📁 Materials
│   ├── بيتومين السعودية
│   └── Diesel
└── 📁 BOQ
    └── (empty — hidden automatically)
```

### Pattern B: Single Button, Single Config

One row with a unique `CONTROL_KEY` pointing to a `RibbonButton`:

```
ITEM_KEY    | CONTROL_KEY | REGION | ACTION_CLASS | ACTION_TAG | LABEL  | ICON
btn_diesel  | btnDiesel   | GLOBAL | ExportEntity | T_DIESEL   | Diesel | fuel.svg
```

**Result:** Button `btnDiesel` shows "Diesel" with fuel.svg icon, always active.

### Pattern C: Single Button, Region-Aware Config

Multiple rows with the same `CONTROL_KEY` but different `REGION`:

```
ITEM_KEY     | CONTROL_KEY | REGION | ACTION_CLASS | ACTION_TAG    | LABEL
btn_bit_eg   | btnBitumen  | EG     | ExportEntity | T_BITUMEN|EG  | بيتومين مصر
btn_bit_sa   | btnBitumen  | SA     | ExportEntity | T_BITUMEN|SA  | بيتومين السعودية
btn_bit_gl   | btnBitumen  | GLOBAL | ExportEntity | T_BITUMEN     | Bitumen
```

**Result:**
- Region = Egypt → Button shows "بيتومين مصر", exports `T_BITUMEN|EG`
- Region = Saudi → Button shows "بيتومين السعودية", exports `T_BITUMEN|SA`
- Region = All → Button shows "Bitumen", exports `T_BITUMEN`
- Region = Iraq → Button **disabled** (no matching row, no GLOBAL fallback used because region-specific rows exist)

### Priority Logic for Pattern C

```
1. Search for rows matching current region exactly (e.g., REGION="EG")
2. If found → prefer region-specific over GLOBAL
3. If not found → fall back to GLOBAL row (if exists)
4. If nothing → button disabled

Multiple rows for same region → use first by ORDER, log warning
```

---

## 5. Menu Filling — FillMenu()

### Basic Usage

```csharp
// In ItemsLoading handler (shared by all menus)
private void mnuDynamic_ItemsLoading(object sender, RibbonControlEventArgs e)
{
    var menu = sender as RibbonMenu;
    if (menu == null || _ribbon == null) return;
    _ribbon.FillMenu(menu, menu.Name);  // ← menu.Name = CONTROL_KEY
}
```

### How It Works

1. **Filter**: only rows where `CONTROL_KEY == menu.Name` and `IS_ACTIVE = true`
2. **Region filter**: only rows visible in current region (GLOBAL always included)
3. **Build hierarchy**: PARENT_KEY creates sub-menus
4. **Empty menus**: automatically hidden (no visible children → not shown)
5. **Display**: Label/ScreenTip/SuperTip/Icon resolved via 3-layer inheritance
6. **Click routing**: `ActionRouter.Execute(ACTION_CLASS, ACTION_TAG)`

### Multiple Menus, One Handler

Since all menus use the same `ItemsLoading` handler, the `menu.Name` parameter
automatically routes each menu to its own rows:

```csharp
// In Ribbon Designer: all menus point to same handler
this.mnuDynamic.ItemsLoading += mnuDynamic_ItemsLoading;
this.menu2.ItemsLoading += mnuDynamic_ItemsLoading;
this.menu3.ItemsLoading += mnuDynamic_ItemsLoading;
this.menu4.ItemsLoading += mnuDynamic_ItemsLoading;

// One handler serves all:
private void mnuDynamic_ItemsLoading(object sender, RibbonControlEventArgs e)
{
    var menu = sender as RibbonMenu;
    if (menu == null || _ribbon == null) return;
    _ribbon.FillMenu(menu, menu.Name);
}
```

### Empty State

If no rows match the CONTROL_KEY or the current region, the menu shows:
```
mnuDynamic ▼
└── (disabled) "No items configured."
```

---

## 6. Button Binding — BindButton()

### Basic Usage

```csharp
// In InitializeCommands (called once at startup)
private void InitializeCommands()
{
    // ... other commands ...

    _ribbon = new RibbonControlService(GetDb, GetRegistry, _iconService, _actionRouter, _logger,
        AddinServices.Get<ExportRegion>(), _countries.Get);   // _countries: a CountryCatalogSource
    _ribbon.PopulateRegionDropdown(ddRegion, this.Factory);

    // Bind buttons to SYS_RIBBON_CONTROLS rows
    _ribbon.BindButton(this.btnDiesel);
    _ribbon.BindButton(this.btnBitumen);
    _ribbon.BindButton(this.btnSheetLib);
}
```

### What BindButton Does

1. Searches `SYS_RIBBON_CONTROLS` for rows where `CONTROL_KEY == button.Name`
2. Picks the best row for the current region (see [Priority Logic](#priority-logic-for-pattern-c))
3. Applies: `Label`, `ScreenTip`, `SuperTip`, `Icon`, `ACTION_CLASS|ACTION_TAG` (as Tag)
4. Attaches `Click` handler → routes to `ActionRouter.Execute()`
5. If no matching row → button becomes **disabled** (greyed)
6. **Remembers** the button for `RebindAllButtons()` later

### Button Requirements

- Must be defined in the Ribbon Designer XML (RibbonButton control)
- `button.Name` must match a `CONTROL_KEY` in the Google Sheet
- Button's click handler is managed by the service — don't add your own

### Error Handling

| Scenario | Behavior |
|---|---|
| No rows for this CONTROL_KEY | Button disabled, keeps XML label |
| Multiple rows, same region | First by ORDER used, warning logged |
| ACTION_CLASS = "Menu" on a button | Warning logged, row ignored |
| Row has no ACTION_TAG | Warning logged, button shows "No action" on click |

---

## 7. Region-Aware Buttons

### The Concept

A single `RibbonButton` in the XML can display **different content** based on the
selected region. This is achieved by having multiple rows with the same `CONTROL_KEY`
but different `REGION` values.

### Setup

**Google Sheet:**
```
ITEM_KEY     | CONTROL_KEY | REGION | ACTION_CLASS | ACTION_TAG    | LABEL            | ICON
btn_bit_eg   | btnBitumen  | EG     | ExportEntity | T_BITUMEN|EG  | بيتومين مصر       | eg_flag.svg
btn_bit_sa   | btnBitumen  | SA     | ExportEntity | T_BITUMEN|SA  | بيتومين السعودية   | sa_flag.svg
btn_bit_gl   | btnBitumen  | GLOBAL | ExportEntity | T_BITUMEN     | Bitumen (Global)  | fuel.svg
```

**Code:**
```csharp
_ribbon.BindButton(this.btnBitumen);
```

### Behavior Matrix

| User selects | Button Label | Button Action | Button State |
|---|---|---|---|
| Egypt | بيتومين مصر | T_BITUMEN\|EG | ✅ Enabled |
| Saudi Arabia | بيتومين السعودية | T_BITUMEN\|SA | ✅ Enabled |
| All Regions | Bitumen (Global) | T_BITUMEN | ✅ Enabled |
| Iraq | *(no match, no GLOBAL)* | — | ❌ Disabled |
| UAE | Bitumen (Global) | T_BITUMEN | ✅ Enabled (GLOBAL fallback) |

### Refreshing After Region Change

Buttons don't auto-refresh when the region changes. Call `RebindAllButtons()`:

```csharp
private void ddRegion_SelectionChanged(object sender, RibbonControlEventArgs e)
{
    var selected = ddRegion.SelectedItem;
    if (selected == null || _ribbon == null) return;
    _ribbon.CurrentRegion = selected.Tag?.ToString() ?? "ALL";
    _ribbon.RebindAllButtons();  // ← refreshes all registered buttons
}
```

---

## 8. Region Dropdown — PopulateRegionDropdown()

### Basic Usage

```csharp
_ribbon.PopulateRegionDropdown(ddRegion, this.Factory);
```

### Where Regions Come From

`RegionList.Build` decides the list (#854). **Global** (`ALL`) is always first.

1. **The Regions tab**: the config sheet's `Regions` tab, saved to `_SYS_REGIONS` by every metadata
   sync. One row per country: `CountryKey` (ISO three-letter key, `SAU`, `ARE`), `ORDER`, `IS_ACTIVE`.
   When the tab has any row, its active rows alone make the list, by `ORDER` (rows with one `ORDER`
   keep their place in the tab). A key the countries asset does not know is left out, and a warning
   names it. A tab whose rows are all inactive offers Global alone.
2. **Without rows in that tab**, the list is every ribbon row's `REGION` codes plus the active data
   sources' `SOURCE_REGION`, A to Z, as before #854.

### Display Labels

Names come from the countries asset (`countries` in `Assets/assets_map.json`), read by
`CountryCatalogSource`: the English name is the label, the Arabic name the item's tip, and the ISO
three-letter key (`ARE`) goes to the export with the chosen Region. In the list built without the
Regions tab, a code the asset does not know shows as its code, and a warning names it. Before the
asset is downloaded and read, the Regions tab's countries cannot be named, so the list offers Global
alone. The asset (about 2 MB) is read off the UI thread; when the read ends, `CountryCatalogSource.Changed`
refreshes the dynamic ribbon the way a registry rebuild does, and the list gains its countries.
An asset download does not rebuild the registry, so the ribbon tells the source each asset-sync
state (`CountryCatalogSource.AssetsSynced`); one that downloaded files reads the file again, and the
reload writes the kept region back to the shared `ExportRegion` with its new name and key.

### Duplicate Fix (v2)

The old `DynamicRibbonService` had a bug where regions would duplicate after sync.

**Root cause**: `PopulateRegionDropdown` checked `if (Items.Count > 0) return;` but
after `Refresh()`, the internal cache was cleared while the UI items remained.

**Fix in v2**: `PopulateRegionDropdown` now **always calls `dropdown.Items.Clear()`**
before populating. Safe to call multiple times.

---

## 9. Display Resolution — 3-Layer Inheritance

When a row's `LABEL`, `SCREEN_TIP`, `SUPER_TIP`, or `ICON` is **null**,
the service resolves it through a 3-layer inheritance chain:

### Layer 1: SYS_RIBBON_CONTROLS (explicit)

```
LABEL = "بيتومين مصر"  →  used directly
LABEL = null            →  search Layer 2
```

### Layer 2: SYS_EXPORT_VIEWS (if ACTION_TAG contains "|")

If `ACTION_TAG = "T_BITUMEN|EG"`, the service looks up ExportView with
`ENTITY_KEY = "T_BITUMEN"` and `VIEW_KEY = "EG"` and reads its LABEL.

### Layer 3: SYS_DEFINITIONS (fallback)

If still null, reads from `RIBBON_CONFIG.Label` or `DISPLAY_NAME` of the entity.

### Resolution Order Summary

```
LABEL = explicit value from SYS_RIBBON_CONTROLS
  ?? ExportView.LABEL (if ACTION_TAG has "|")
  ?? Definition.RIBBON_CONFIG.Label
  ?? Definition.DISPLAY_NAME
  ?? ITEM_KEY (last resort)
```

Same chain applies to SCREEN_TIP, SUPER_TIP, and ICON.

---

## 10. Google Sheet Layout

### Column Reference (12 columns)

| Column | Priority | Default | Description |
|---|---|---|---|
| `ITEM_KEY` | 🔴 Required | — | Unique row ID (btn_ or mnu_ prefix) |
| `CONTROL_KEY` | 🟡 Recommended | `"mnuDynamic"` | Target VSTO control name |
| `REGION` | 🔴 Required | `"GLOBAL"` | GLOBAL \| EG \| SA \| EG,SA \| ... |
| `PARENT_KEY` | 🟢 Optional | null | null = top-level, or ITEM_KEY of parent |
| `ORDER` | 🟡 Recommended | 0 | Sort within parent. Gaps: 10, 20, 30 |
| `ACTION_CLASS` | 🔴 Required | `"ExportEntity"` | Menu \| ExportEntity \| DownloadService \| OpenView |
| `ACTION_TAG` | 🟡 Conditional | null | Required for non-Menu items |
| `LABEL` | 🟢 Optional | (inherited) | Explicit label or null to inherit |
| `SCREEN_TIP` | 🟢 Optional | (inherited) | Tooltip header |
| `SUPER_TIP` | 🟢 Optional | (inherited) | Tooltip body |
| `ICON` | 🟢 Optional | (inherited) | Icon filename or "Mso:OfficeName" |
| `IS_ACTIVE` | 🟢 Optional | true (1) | false (0) = hidden/disabled |

### Example Sheet

```
ITEM_KEY      CONTROL_KEY  PARENT_KEY  ORDER  REGION  ACTION_CLASS   ACTION_TAG      LABEL             ICON       IS_ACTIVE
───────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────
mnu_materials mnuDynamic                10     GLOBAL  Menu                           Materials         folder.svg 1
btn_bit_eg    mnuDynamic   mnu_materials 10    EG      ExportEntity   T_BITUMEN|EG                                1
btn_bit_sa    mnuDynamic   mnu_materials 10    SA      ExportEntity   T_BITUMEN|SA                                1
btn_diesel    mnuDynamic   mnu_materials 20    GLOBAL  ExportEntity   T_DIESEL                                    1
mnu_boq       mnuDynamic                20     GLOBAL  Menu                           BOQ                         1
btn_garb      mnuDynamic   mnu_boq      10     EG      ExportEntity   T_GARB_BOQ                                  1
btn_sboq      mnuDynamic   mnu_boq      10     SA      ExportEntity   T_SAUDI_BOQ                                 1
btn_dsl_solo  btnDiesel                 0      GLOBAL  ExportEntity   T_DIESEL        Diesel            fuel.svg  1
btn_bit_btn1  btnBitumen                0      EG      ExportEntity   T_BITUMEN|EG    بيتومين مصر                   1
btn_bit_btn2  btnBitumen                0      SA      ExportEntity   T_BITUMEN|SA    بيتومين السعودية               1
btn_sheets    btnSheets                 0      GLOBAL  DownloadService MBI_Sheet_Lib  Sheet Library               1
```

---

## 11. Integration with mbiXRibbon

### Full Setup Example

```csharp
public partial class mbiXRibbon
{
    private RibbonControlService _ribbon;

    private void InitializeCommands()
    {
        // ... ActivatorUtilities commands ...

        // Create service (names and keys from the countries asset, #854)
        _countries = new CountryCatalogSource(AddinServices.Get<IAssetService>(), _logger);
        _countries.Changed += HandleRegistryRebuilt;   // the asset is read off the UI thread
        _ribbon = new RibbonControlService(GetDb, GetRegistry, _iconService, _actionRouter, _logger,
            AddinServices.Get<ExportRegion>(), _countries.Get);

        // Populate region dropdown
        try { _ribbon.PopulateRegionDropdown(ddRegion, this.Factory); } catch { }

        // Bind standalone buttons
        _ribbon.BindButton(this.btnDiesel);
        _ribbon.BindButton(this.btnBitumen);
    }

    // ── Region change → refresh buttons ──
    private void ddRegion_SelectionChanged(object sender, RibbonControlEventArgs e)
    {
        var selected = ddRegion.SelectedItem;
        if (selected == null || _ribbon == null) return;
        _ribbon.CurrentRegion = selected.Tag?.ToString() ?? "ALL";
        _ribbon.RebindAllButtons();
    }

    // ── Menu loading (shared handler for ALL menus) ──
    private void mnuDynamic_ItemsLoading(object sender, RibbonControlEventArgs e)
    {
        var menu = sender as RibbonMenu;
        if (menu == null || _ribbon == null) return;
        _ribbon.FillMenu(menu, menu.Name);
    }

    // ── After data sync → refresh everything ──
    // Note: No _uiContext.Post needed — AddinState.Notify guarantees UI Thread.
    private void OnGlobalStateChanged(AddinSnapshot snap)
    {
        // HandleStateChange detects transitions and refreshes accordingly
        HandleStateChange(snap);
    }


    // ── Shutdown ──
    // In finally block:
    _ribbon = null;
}
```

---

## 12. Integration with RibbonContentBuilder

`RibbonControlService` and `RibbonContentBuilder` can work **side by side**.
Use the right tool for each menu:

```csharp
// Menu 1: Region-aware dynamic menu (from SYS_RIBBON_CONTROLS)
private void mnuDynamic_ItemsLoading(object sender, RibbonControlEventArgs e)
{
    _ribbon.FillMenu((RibbonMenu)sender, ((RibbonMenu)sender).Name);
}

// Menu 2: Entity export menu (from MetadataRegistry)
private void mnuExport_ItemsLoading(object sender, RibbonControlEventArgs e)
{
    RibbonContentBuilder.Fill((RibbonMenu)sender, _registry, _db,
        tag => ActionRouter.Execute("EXPORT", tag),
        EntityFilter.WithViews);
}

// Menu 3: Sheet library (from custom SQLite table)
private void MyDynamicMenu_ItemsLoading(object sender, RibbonControlEventArgs e)
{
    RibbonContentBuilder.FillFromTable((RibbonMenu)sender, _db,
        "mbiXaddin_Sheet_Library", QueryMenuConfig.SheetLibrary,
        ActionRouter.Execute, _iconService);
}
```

### When to Use Which

| Need | Tool |
|---|---|
| Buttons controlled from Google Sheet | `RibbonControlService.BindButton()` |
| Menu controlled from Google Sheet with regions | `RibbonControlService.FillMenu()` |
| Menu showing all entities from MetadataRegistry | `RibbonContentBuilder.Fill()` |
| Menu from a custom SQLite table | `RibbonContentBuilder.FillFromTable()` |
| Menu from raw SQL query | `RibbonContentBuilder.FillFromQuery()` |
| Menu from in-memory list | `RibbonContentBuilder.FillCustom()` |

---

## 13. Action Routing

### How Clicks Are Handled

When a user clicks a button (in a menu or standalone), the service:

1. Reads `button.Tag` (format: `"ACTION_CLASS|ACTION_TAG"`)
2. Splits at the first `|`
3. Calls `ActionRouter.Execute(actionClass, actionTag)`

### Tag Format

```
"ExportEntity|T_BITUMEN"      → ActionRouter.Execute("ExportEntity", "T_BITUMEN")
"ExportEntity|T_BITUMEN|EG"   → ActionRouter.Execute("ExportEntity", "T_BITUMEN|EG")
"DownloadService|MBI_Sheets"  → ActionRouter.Execute("DownloadService", "MBI_Sheets")
"Menu|"                       → (not clickable — menu container)
```

### Supported ACTION_CLASS Values

| ACTION_CLASS | What It Does | ACTION_TAG Format |
|---|---|---|
| `ExportEntity` | Exports entity to Excel sheet | `ENTITY_KEY` or `ENTITY_KEY\|VIEW_KEY` |
| `DownloadService` | Downloads file via DownloadEngine | Download key |
| `OpenView` | Opens a TaskPane view | View identifier |
| `Menu` | Container only (not clickable) | null or empty |
| *(custom)* | Any class in ActionRouter | Any string |

---

## 14. Real-World Examples

### Example 1: Multi-Region Material Menu

**Google Sheet:**
```
ITEM_KEY       CONTROL_KEY  PARENT_KEY   ORDER  REGION  ACTION_CLASS  ACTION_TAG      LABEL
mnu_materials  mnuDynamic                10     GLOBAL  Menu                          مواد البناء
btn_cement_eg  mnuDynamic   mnu_materials 10    EG      ExportEntity  T_CEMENT|EG     أسمنت مصري
btn_cement_sa  mnuDynamic   mnu_materials 10    SA      ExportEntity  T_CEMENT|SA     أسمنت سعودي
btn_steel      mnuDynamic   mnu_materials 20    GLOBAL  ExportEntity  T_STEEL         حديد تسليح
btn_timber     mnuDynamic   mnu_materials 30    GLOBAL  ExportEntity  T_TIMBER        أخشاب
```

**When user selects Egypt:**
```
mnuDynamic ▼
└── 📁 مواد البناء
    ├── أسمنت مصري
    ├── حديد تسليح
    └── أخشاب
```

### Example 2: Standalone Fuel Button

**Google Sheet:**
```
ITEM_KEY    CONTROL_KEY  REGION  ACTION_CLASS  ACTION_TAG  LABEL   ICON
btn_fuel    btnFuel      GLOBAL  ExportEntity  T_FUEL      Fuel    fuel.svg
```

**Code:**
```csharp
_ribbon.BindButton(this.btnFuel);
```

**Result:** Single button "Fuel" with fuel.svg icon, always active.

### Example 3: Country-Specific BOQ Button

**Google Sheet:**
```
ITEM_KEY    CONTROL_KEY  REGION  ACTION_CLASS  ACTION_TAG    LABEL
btn_boq_eg  btnBOQ       EG      ExportEntity  T_GARB_BOQ    بنود هيئة المجتمعات
btn_boq_sa  btnBOQ       SA      ExportEntity  T_SAUDI_BOQ   بنود وزارة الإسكان
btn_boq_ae  btnBOQ       AE      ExportEntity  T_UAE_BOQ     UAE BOQ
```

**Code:**
```csharp
_ribbon.BindButton(this.btnBOQ);
```

**Behavior:**
- Egypt → "بنود هيئة المجتمعات" (exports T_GARB_BOQ)
- Saudi → "بنود وزارة الإسكان" (exports T_SAUDI_BOQ)
- UAE → "UAE BOQ" (exports T_UAE_BOQ)
- Iraq → Button **disabled** (no row, no GLOBAL fallback)

### Example 4: Two Independent Menus

**Google Sheet:**
```
ITEM_KEY     CONTROL_KEY  PARENT_KEY  REGION  ACTION_CLASS  ACTION_TAG    LABEL
mnu_costs    mnuDynamic                GLOBAL  Menu                       التكاليف
btn_mat      mnuDynamic   mnu_costs    GLOBAL  ExportEntity  T_MATERIALS  المواد
btn_labor    mnuDynamic   mnu_costs    GLOBAL  ExportEntity  T_LABOR      العمالة
mnu_reports  menu2                     GLOBAL  Menu                       التقارير
btn_monthly  menu2        mnu_reports  GLOBAL  ExportEntity  T_MONTHLY    شهري
btn_annual   menu2        mnu_reports  GLOBAL  ExportEntity  T_ANNUAL     سنوي
```

**Result:**
```
mnuDynamic ▼                    menu2 ▼
└── 📁 التكاليف                  └── 📁 التقارير
    ├── المواد                       ├── شهري
    └── العمالة                      └── سنوي
```

---

## 15. Troubleshooting

### "No items configured." in menu

- Check `SYS_RIBBON_CONTROLS` has rows with matching `CONTROL_KEY`
- Check `IS_ACTIVE = 1` for those rows
- Check the tab in Google Sheet is named `SYS_RIBBON_CONTROLS` (not the old `SYS_RIBBON_MENU`)
- Sync and check SQLite table exists: `_SYS_RIBBON_CONTROLS`

### Button stays disabled after BindButton

- Verify `button.Name` matches a `CONTROL_KEY` in the table
- Check if the row's `REGION` matches the current region (or is GLOBAL)
- Check `ACTION_CLASS` is NOT "Menu" (menus can't bind to buttons)
- Check logs for: `"No SYS_RIBBON_CONTROLS rows for button 'btnName'"`

### Regions duplicating in dropdown

- This was a v1 bug — **fixed in v2**
- If still happening: check you're using `RibbonControlService`, not `DynamicRibbonService`
- Ensure you're NOT calling `PopulateRegionDropdown` from `mnuDynamic_ItemsLoading`

### Button label doesn't change when switching region

- Verify `RebindAllButtons()` is called in `ddRegion_SelectionChanged`
- Verify the button was registered via `BindButton()` (not manually configured)
- Check you have rows with the specific region code (not just GLOBAL)

### Menu shows items from wrong CONTROL_KEY

- Verify handler passes `menu.Name`: `_ribbon.FillMenu(menu, menu.Name);`
- NOT: `_ribbon.FillMenu(menu, "mnuDynamic");` (hardcoded — wrong for other menus)

### "Menu containers require a RibbonMenu" warning

- You have a row with `ACTION_CLASS = "Menu"` and `CONTROL_KEY` pointing to a RibbonButton
- Fix: change `ACTION_CLASS` to `ExportEntity` or another action, OR
- Fix: change `CONTROL_KEY` to point to a RibbonMenu control

### After sync, menu is empty until reopened

- This is normal — menus rebuild on each `ItemsLoading` event
- The menu will show new data next time it's opened
- For buttons: call `_ribbon.RebindAllButtons()` after sync (already done in `OnGlobalStateChanged`)

---

## 16. Migration from DynamicRibbonService

See `MIGRATION_RIBBON_CONTROLS.md` for step-by-step migration instructions including:
- Files to delete, add, and replace
- Google Sheet changes
- Schema version auto-migration
- Rollback instructions