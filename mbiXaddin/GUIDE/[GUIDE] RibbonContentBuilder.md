# RibbonContentBuilder — Complete Reference Guide

> **باني محتوى الـ Ribbon الديناميكي** — ينشئ قوائم وأزرار من أي مصدر بيانات:
> MetadataRegistry, SQLite, SQL مباشر, أو قوائم في الذاكرة.
> كل عنصر يُنشأ عبر `IRibbonItemDescriptor` — أضف model جديد وسيعمل تلقائياً.

---

## Table of Contents

1. [Overview](#1-overview)
2. [Architecture](#2-architecture)
3. [IRibbonItemDescriptor — The Core Contract](#3-iribbonitemdescriptor)
4. [Public API — 6 Entry Points](#4-public-api)
5. [EntityFilter — 18+ Presets](#5-entityfilter)
6. [QueryMenuConfig — Column Mapping](#6-querymenuconfig)
7. [CustomMenuItem — In-Memory Data](#7-custommenuitem)
8. [Button Factories — How Items Are Created](#8-button-factories)
9. [Icon Resolution — 3-Layer Strategy](#9-icon-resolution)
10. [Integration with mbiXRibbon](#10-integration-with-mbixribbon)
11. [Integration with RibbonControlService](#11-integration-with-ribboncontrolservice)
12. [Adding a New Model Type](#12-adding-a-new-model-type)
13. [Performance — Preloaded State Snapshots](#13-performance)
14. [Developer Examples](#14-developer-examples)
15. [Troubleshooting](#15-troubleshooting)

---

## 1. Overview

### What It Does

`RibbonContentBuilder` is a **static factory** that fills `RibbonMenu` controls with buttons
built from data. It does NOT own the data or the controls — it just builds menu items.

### What Changed (v2 → v3)

| Feature | v2 (RibbonMenuBuilder) | v3 (RibbonContentBuilder) |
|---|---|---|
| Class name | `RibbonMenuBuilder` | `RibbonContentBuilder` |
| Query/Custom buttons | 2 separate methods (DRY violation) | 1 unified `CreateRibbonItem` |
| Model contract | None (each method knew its own model) | `IRibbonItemDescriptor` interface |
| Extensibility | Copy-paste a new Create method | Implement interface → works automatically |
| Icon support | Added in v2 | Same — `ApplyButtonIcon` with 3-layer resolution |

### What It Does NOT Do

- Does NOT own data (reads from MetadataRegistry, SQLite, or caller-provided lists)
- Does NOT handle region filtering (use `RibbonControlService` for that)
- Does NOT bind standalone buttons (use `RibbonControlService.BindButton()`)
- Does NOT persist state (menus rebuild on every `ItemsLoading` event)

---

## 2. Architecture

### Data Flow

```
Data Source                          RibbonContentBuilder                   Excel Ribbon
─────────────                        ────────────────────                   ───────────
MetadataRegistry ──→ Fill()         ──→ EntityFilter ──→ BuildFlat/Grouped ──→ RibbonMenu
SQLite Table     ──→ FillFromTable() ──→ ParseQuery  ──→ CreateRibbonItem  ──→ RibbonButton
Raw SQL          ──→ FillFromQuery() ──→ ParseQuery  ──→ CreateRibbonItem  ──→ RibbonButton
In-Memory List   ──→ FillCustom()    ─────────────────→ CreateRibbonItem  ──→ RibbonButton
Registry+Sources ──→ FillSources()   ──→ Per-source   ──→ Direct button    ──→ RibbonButton
Registry+Sources ──→ FillWithSources()──→ Entity+Src  ──→ Sub-menu+buttons ──→ RibbonMenu
```

### Internal Structure (Sections in Code)

| Section | Content |
|---------|---------|
| 1 | **Public API** — 6 Fill methods (entry points) |
| 2 | **EntityFilter** — 18+ presets + custom lambda |
| 3 | **QueryMenuConfig** — column mapping for any DB table |
| 4 | **IRibbonItemDescriptor + CustomMenuItem** — the core contract |
| 5 | **Filter Engine** — applies EntityFilter criteria |
| 6 | **Menu Construction** — BuildFlat / BuildGrouped |
| 7 | **Button Factories** — CreateEntityButton, CreateRibbonItem, CreateViewButton |
| 8 | **Rich ScreenTips** — entity + source tooltip builders |
| 9 | **DB Query Parser** — ParseQueryResults from DataTable |
| 10 | **Grouping** — GroupItems by Type/Domain/Tier/Region |
| 11 | **Helpers** — ApplyButtonIcon, ApplySubMenuIcon, GetEntityState |

---

## 3. IRibbonItemDescriptor — The Core Contract

### The Interface

```csharp
public interface IRibbonItemDescriptor
{
    string Key { get; }        // Unique identifier — passed to action delegate
    string Label { get; }      // Button text (falls back to Key if null)
    string ScreenTip { get; }  // Tooltip header
    string SuperTip { get; }   // Tooltip body
    string Action { get; }     // Action name (e.g., "ExportEntity", "DownloadService")
    string Icon { get; }       // Icon filename ("fuel.svg") or MSO ID ("Mso:SaveAs")
    bool Enabled { get; }      // Button enabled state
}
```

### Who Implements It

| Model | Scope | Used By |
|-------|-------|---------|
| `CustomMenuItem` | Public — caller creates instances | `FillCustom()` |
| `QueryItem` | Internal — parsed from DataTable | `FillFromTable()`, `FillFromQuery()` |
| *(your model)* | Public — implement interface | Any Fill method |

### How It's Used

`CreateRibbonItem` accepts **any** `IRibbonItemDescriptor` and builds a button:

```csharp
private static RibbonButton CreateRibbonItem(
    RibbonFactory factory, IRibbonItemDescriptor item,
    Action<string, string> action,
    IIconService iconService = null)
```

The button's `Tag` is set to `"{Action}|{Key}"` and parsed on click:
```
Tag = "ExportEntity|T_MATERIALS"
       ──────────── ────────────
       actionName    key
```

---

## 4. Public API — 6 Entry Points

### 4.1 Fill — Entity Menus from MetadataRegistry

```csharp
// All active entities
RibbonContentBuilder.Fill(menu, registry, db, ExportEntity);

// Filtered
RibbonContentBuilder.Fill(menu, registry, db, ExportEntity, EntityFilter.CostTables);

// Grouped by domain
RibbonContentBuilder.Fill(menu, registry, db, ExportEntity, EntityFilter.GroupedByDomain);

// With ExportViews expanded as sub-menus
RibbonContentBuilder.Fill(menu, registry, db, ExportEntity, EntityFilter.WithViews);
```

**Action signature:** `Action<string>` — receives `ENTITY_KEY`

### 4.2 FillSources — Sources for One Entity

```csharp
RibbonContentBuilder.FillSources(menu, registry, db, "T_MATERIALS", SyncSource);
```

**Action signature:** `Action<string>` — receives `SOURCE_KEY`

### 4.3 FillWithSources — Entities with Source Sub-Menus

```csharp
RibbonContentBuilder.FillWithSources(menu, registry, db, (entityKey, sourceKey) => Sync(entityKey, sourceKey));
```

**Action signature:** `Action<string, string>` — receives `(ENTITY_KEY, SOURCE_KEY)`

### 4.4 FillFromTable — Any SQLite Table

```csharp
RibbonContentBuilder.FillFromTable(menu, db, "MY_TABLE", config, action);
RibbonContentBuilder.FillFromTable(menu, db, "MY_TABLE", config, (actionName, key) => Route(actionName, key));
```

**Action signature:** `Action<string>` or `Action<string, string>`

### 4.5 FillFromQuery — Raw SQL

```csharp
RibbonContentBuilder.FillFromQuery(menu, db, "SELECT * FROM ...", config, action);
```

**Action signature:** `Action<string>` or `Action<string, string>`

### 4.6 FillCustom — In-Memory List

```csharp
var items = new List<CustomMenuItem> {
    new CustomMenuItem("key1", "Label 1") { Action = "ExportEntity", Icon = "file.svg" },
    new CustomMenuItem("key2", "Label 2") { Group = "Group A" }
};
RibbonContentBuilder.FillCustom(menu, items, DoSomething, groupByGroup: true);
```

**Action signature:** `Action<string>` or `Action<string, string>`

---

## 5. EntityFilter — 18+ Presets

### Built-in Presets

| Preset | Filter |
|--------|--------|
| `EntityFilter.All` | All active entities |
| `EntityFilter.CostTables` | ENTITY_TYPE = PRICE_LIST |
| `EntityFilter.RefTables` | ENTITY_TYPE = REFERENCE |
| `EntityFilter.FreeTables` | LICENSE_TIER = Free |
| `EntityFilter.PremiumTables` | LICENSE_TIER != Free |
| `EntityFilter.WithData` | Has rows in SQLite |
| `EntityFilter.NeverSynced` | Never been synced |
| `EntityFilter.WithIssues` | Has sync issues |
| `EntityFilter.NoSources` | No active data sources |
| `EntityFilter.Materials` | BUSINESS_DOMAIN = MATERIAL |
| `EntityFilter.GroupedByType` | Group by ENTITY_TYPE |
| `EntityFilter.GroupedByDomain` | Group by BUSINESS_DOMAIN |
| `EntityFilter.GroupedByTier` | Group by LICENSE_TIER |
| `EntityFilter.Detailed` | Show source sub-menus |
| `EntityFilter.WithViews` | Expand ExportViews |
| `EntityFilter.FullExport` | Views + linked entities |
| `EntityFilter.ByKey("T_X")` | Specific entity |
| `EntityFilter.ByKeys("A","B")` | Multiple entities |

### Custom Filter

```csharp
var filter = new EntityFilter
{
    Title = "Big Cost Tables",
    Type = EntityType.PRICE_LIST,
    RequireData = true,
    Custom = ctx => ctx.Columns.Count > 10,
    GroupBy = GroupBy.Domain,
    MaxItems = 20
};
```

### Filter Properties (all ANDed)

| Property | Type | Effect |
|----------|------|--------|
| `Tier` | `LicenseTier?` | Filter by license |
| `Type` | `EntityType?` | Filter by entity type |
| `Domain` | `BusinessDomain?` | Filter by business domain |
| `ActiveOnly` | `bool?` | true=active, false=inactive, null=all |
| `EntityKey` | `string` | Specific entity |
| `EntityKeys` | `HashSet<string>` | Multiple entities |
| `RequireSources` | `bool` | Must have active sources |
| `RequireData` | `bool` | Must have rows in SQLite |
| `OnlyWithIssues` | `bool` | Has sync problems |
| `OnlyNeverSynced` | `bool` | Never synced |
| `ShowSources` | `bool` | Show source sub-menus |
| `ExpandViews` | `bool` | Expand ExportViews |
| `IncludeLinked` | `bool` | Include linked entities |
| `GroupBy` | `GroupBy` | None/Type/Domain/Tier/Region |
| `Custom` | `Func<TableMetadataContext, bool>` | Custom lambda |
| `MaxItems` | `int` | Limit results (0=no limit) |

---

## 6. QueryMenuConfig — Column Mapping

Maps database columns to menu item properties. Only `KeyColumn` is required.

```csharp
var config = new QueryMenuConfig
{
    KeyColumn    = "SheetKey",      // Required — unique ID
    LabelColumn  = "label",         // Button text
    ScreenTipCol = "screentip",     // Tooltip header
    SuperTipCol  = "supertip",      // Tooltip body
    GroupCol     = "UI_GROUP",      // Sub-menu grouping
    OrderCol     = "UI_ORDER",      // Sort order
    ActionCol    = "onAction",      // Action class name
    IconCol      = "ICON_KEY",      // Icon filename or MSO ID
    EnabledCol   = "IsActive",      // 1/true = enabled
    WhereClause  = "IsActive = 1"   // SQL WHERE filter
};
```

### Built-in Preset

```csharp
QueryMenuConfig.SheetLibrary  // Pre-configured for mbiXaddin_Sheet_Library table
```

---

## 7. CustomMenuItem — In-Memory Data

```csharp
public sealed class CustomMenuItem : IRibbonItemDescriptor
{
    public string Key { get; set; }
    public string Label { get; set; }
    public string ScreenTip { get; set; }
    public string SuperTip { get; set; }
    public string Group { get; set; }     // For groupByGroup=true
    public string Action { get; set; }    // Action name for routing
    public string Icon { get; set; }      // "file.svg" or "Mso:SaveAs"
    public bool Enabled { get; set; } = true;
}
```

**Note:** `Group` is NOT part of `IRibbonItemDescriptor` — it's specific to `CustomMenuItem`
for the `groupByGroup` parameter in `FillCustom`.

---

## 8. Button Factories — How Items Are Created

Three internal factory methods, each for a different use case:

| Factory | Input | Action Type | Used By |
|---------|-------|-------------|---------|
| `CreateEntityButton` | `EntityItem` (internal) | `Action<string>` — entity key | `Fill`, `BuildFlat`, `BuildGrouped` |
| `CreateRibbonItem` | `IRibbonItemDescriptor` | `Action<string, string>` — (action, key) | `FillFromTable`, `FillFromQuery`, `FillCustom` |
| `CreateViewButton` | `ExportViewEntity` | `Action<string>` — "entity\|view" tag | `BuildFlat` (ExpandViews) |

### Why Not One Factory?

`CreateEntityButton` handles **entity-specific** concerns: status emoji in label,
RIBBON_CONFIG icon resolution, ControlSize-based icon sizing. These don't apply
to query-based or custom buttons.

`CreateRibbonItem` is **generic** — works with any `IRibbonItemDescriptor`. This is
the extensible one.

`CreateViewButton` handles **ExportView-specific** concerns: OfficeImageId (MSO icons),
compound tag format `"ENTITY|VIEW"`.

---

## 9. Icon Resolution — 3-Layer Strategy

`ApplyButtonIcon` resolves icons with this priority:

```
1. "Mso:SaveAs"     → btn.OfficeImageId = "SaveAs"     (Office built-in)
2. "fuel.svg"       → btn.Image = iconService.GetIcon() (file from disk)
3. "SaveAs"         → btn.OfficeImageId = "SaveAs"      (bare MSO fallback)
```

**Rule:** if the icon string contains a `.` → it's a file. Otherwise → MSO ID.
Prefix `Mso:` forces MSO even if name contains a dot.

`ApplySubMenuIcon` uses the same logic for `RibbonMenu` controls.

---

## 10. Integration with mbiXRibbon

### Export Menu (entity-based)

```csharp
private void mnuExport_ItemsLoading(object sender, RibbonControlEventArgs e)
{
    var menu = sender as RibbonMenu;
    if (menu == null) return;
    menu.Items.Clear();
    RibbonContentBuilder.Fill(menu, _registry, _db, ExportEntity, iconService: _iconService);
}

private void ExportEntity(string key)
{
    _export?.RenderToSheet(key);
}
```

### Sheet Library Menu (table-based)

```csharp
private void MyDynamicMenu_ItemsLoading(object sender, RibbonControlEventArgs e)
{
    RibbonMenu menu = (RibbonMenu)sender;
    menu.Items.Clear();
    RibbonContentBuilder.FillFromTable(
        menu, _db, "mbiXaddin_Sheet_Library",
        QueryMenuConfig.SheetLibrary,
        ActionRouter.Execute, _iconService);
}
```

---

## 11. Integration with RibbonControlService

They serve **different purposes** and coexist:

| Need | Tool |
|------|------|
| Menu from entity metadata | `RibbonContentBuilder.Fill()` |
| Menu from custom SQLite table | `RibbonContentBuilder.FillFromTable()` |
| Menu from raw SQL | `RibbonContentBuilder.FillFromQuery()` |
| Menu from in-memory list | `RibbonContentBuilder.FillCustom()` |
| Region-aware dynamic menu | `RibbonControlService.FillMenu()` |
| Standalone button from config | `RibbonControlService.BindButton()` |

```csharp
// Same Ribbon, different menus, different tools:

// Menu 1: Entity export (RibbonContentBuilder)
private void mnuExport_ItemsLoading(...)
{
    RibbonContentBuilder.Fill((RibbonMenu)sender, _registry, _db, ExportEntity);
}

// Menu 2: Region-aware (RibbonControlService)
private void mnuDynamic_ItemsLoading(...)
{
    _ribbon.FillMenu((RibbonMenu)sender, ((RibbonMenu)sender).Name);
}
```

---

## 12. Adding a New Model Type

To add a new type of button (e.g., `ReportMenuItem`):

### Step 1: Create your model implementing `IRibbonItemDescriptor`

```csharp
public sealed class ReportMenuItem : IRibbonItemDescriptor
{
    public string Key { get; set; }
    public string Label { get; set; }
    public string ScreenTip { get; set; }
    public string SuperTip { get; set; }
    public string Action { get; set; } = "GenerateReport";
    public string Icon { get; set; } = "report.svg";
    public bool Enabled { get; set; } = true;

    // Custom properties specific to reports
    public string TemplateKey { get; set; }
    public string OutputFormat { get; set; } = "xlsx";
}
```

### Step 2: Use it with FillCustom

```csharp
var reports = new List<ReportMenuItem>
{
    new ReportMenuItem { Key = "RPT_MONTHLY", Label = "Monthly Summary" },
    new ReportMenuItem { Key = "RPT_ANNUAL", Label = "Annual Report", Icon = "annual.svg" }
};

// Works automatically — no code changes in RibbonContentBuilder
RibbonContentBuilder.FillCustom(menu, reports, (action, key) => RunReport(action, key));
```

**Zero code changes needed in RibbonContentBuilder** — the `IRibbonItemDescriptor` interface
ensures `CreateRibbonItem` handles everything.

---

## 13. Performance — Preloaded State Snapshots

### The Problem

Entity menus need sync state for each entity (status emoji, row count, last sync).
Without optimization: **N queries** for N entities × M sources.

### The Solution

`ApplyFilter` and `BuildFlat` call `db.GetAllSyncStates()` **once** and pass the
snapshot dictionary to all inner methods:

```csharp
// One DB query for ALL sync states
var statesSnapshot = db?.GetAllSyncStates();

// Passed to every entity/source state lookup — zero additional queries
foreach (var item in items)
{
    var state = GetEntityState(db, item.Context.EntityKey, statesSnapshot);
    var srcInfo = GetSourceInfo(db, entityKey, src, statesSnapshot);
}
```

**Result:** Menu with 50 entities × 3 sources = 1 query instead of 150.

---

## 14. Developer Examples

### Example 1: Simple Export Menu

```csharp
private void mnuExport_ItemsLoading(object sender, RibbonControlEventArgs e)
{
    var menu = sender as RibbonMenu;
    if (menu == null) return;
    menu.Items.Clear();
    RibbonContentBuilder.Fill(menu, _registry, _db, key => _export?.RenderToSheet(key),
        iconService: _iconService);
}
```

### Example 2: Grouped by Domain with Views

```csharp
RibbonContentBuilder.Fill(menu, _registry, _db,
    tag => {
        int sep = tag.IndexOf('|');
        if (sep > 0)
            _export.RenderToSheet(tag.Substring(0, sep), viewKey: tag.Substring(sep + 1));
        else
            _export.RenderToSheet(tag);
    },
    EntityFilter.FullExport, _iconService);
```

### Example 3: Custom Items with Grouping

```csharp
var items = new List<CustomMenuItem>
{
    new CustomMenuItem("RPT_1", "Daily Report") { Group = "Reports", Icon = "report.svg" },
    new CustomMenuItem("RPT_2", "Weekly Report") { Group = "Reports" },
    new CustomMenuItem("TMP_1", "Invoice Template") { Group = "Templates", Action = "OpenTemplate" },
};

RibbonContentBuilder.FillCustom(menu, items,
    (action, key) => ActionRouter.Execute(action, key),
    groupByGroup: true, iconService: _iconService);
```

### Example 4: From Database Table with Routing

```csharp
RibbonContentBuilder.FillFromTable(menu, _db,
    "mbiXaddin_Sheet_Library",
    QueryMenuConfig.SheetLibrary,
    (actionClass, key) => ActionRouter.Execute(actionClass, key),
    _iconService);
```

---

## 15. Troubleshooting

### Menu is empty

- **Check:** `menu.Items.Clear()` is called before `Fill`
- **Check:** MetadataRegistry has data (sync completed)
- **Check:** EntityFilter is not too restrictive
- **Check:** `IS_ACTIVE = true` and `IsVisibleInMenu = true` in SYS_DEFINITIONS

### Button has no icon

- **Check:** Icon filename exists in Icons folder
- **Check:** IconService manifest is loaded (`_iconService.IsManifestLoaded`)
- **Check:** Icon string format: `"file.svg"` (file) or `"Mso:SaveAs"` (MSO) or `"SaveAs"` (bare MSO)

### FillFromTable shows "No items found"

- **Check:** Table exists in SQLite
- **Check:** `WhereClause` is not filtering everything out
- **Check:** `KeyColumn` name matches actual column name (case-insensitive)

### Action not firing on click

- **Check:** `ACTION_TAG` is not empty
- **Check:** `ActionRouter.Execute` handles the `ACTION_CLASS`
- **Check:** Tag format in button: `"ActionClass|ActionTag"`

### "Error: ..." in menu

- **Check:** SQL query is valid
- **Check:** Table/column names are spelled correctly
- **Check:** Database connection is healthy (`_db.Ping()`)

### Custom model not working with FillCustom

- **Check:** Your model implements `IRibbonItemDescriptor`
- **Check:** `Key` property is not null
- **Check:** If using `Action<string, string>` overload, `Action` property drives the first parameter