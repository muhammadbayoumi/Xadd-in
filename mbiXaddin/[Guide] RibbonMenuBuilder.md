# RibbonMenuBuilder — Complete Guide

> **Universal menu factory** that builds dynamic Ribbon menus from **any** data source:  
> MetadataRegistry entities, SQLite tables, raw SQL queries, or in-memory lists.

---

## Table of Contents

1. [Overview](#1-overview)
2. [Entity Menus — Fill()](#2-entity-menus)
3. [Source Menus — FillSources()](#3-source-menus)
4. [Entity + Source — FillWithSources()](#4-entity--source-menus)
5. [Database Table — FillFromTable()](#5-database-table-menus)
6. [Raw SQL — FillFromQuery()](#6-raw-sql-menus)
7. [Custom Lists — FillCustom()](#7-custom-list-menus)
8. [EntityFilter — Complete Reference](#8-entityfilter)
9. [QueryMenuConfig — Complete Reference](#9-querymenuconfig)
10. [ExportViews — ExpandViews & IncludeLinked](#10-exportviews)
11. [Action Routing Pattern](#11-action-routing)
12. [Rich ScreenTips](#12-rich-screentips)
13. [Real-World Examples](#13-real-world-examples)
14. [Troubleshooting](#14-troubleshooting)

---

## 1. Overview

### What it does

`RibbonMenuBuilder` is a **static class** with 6 public methods, each filling a `RibbonMenu` from a different data source:

| Method | Data Source | Action Signature | Use Case |
|--------|-----------|-----------------|----------|
| `Fill` | MetadataRegistry | `Action<string>` | Entity export menus |
| `FillSources` | Single entity's sources | `Action<string>` | Source-level sync |
| `FillWithSources` | Entities + nested sources | `Action<string, string>` | Entity→Source drill-down |
| `FillFromTable` | Any SQLite table | `Action<string>` or `Action<string, string>` | Sheet library, custom tables |
| `FillFromQuery` | Raw SQL query | `Action<string>` or `Action<string, string>` | Complex filtered data |
| `FillCustom` | `List<CustomMenuItem>` | `Action<string>` or `Action<string, string>` | In-memory computed lists |

### Where to call it

In your Ribbon's `ItemsLoading` event handler:

```csharp
private void mnuExport_ItemsLoading(object sender, RibbonControlEventArgs e)
{
    var menu = (RibbonMenu)sender;
    var registry = AddinServices.Get<IMetadataRegistry>();
    var db = AddinServices.Get<LocalDbManager>();
    
    RibbonMenuBuilder.Fill(menu, registry, db, ExportEntity);
}
```

---

## 2. Entity Menus

### Basic — all entities

```csharp
RibbonMenuBuilder.Fill(menu, registry, db, entityKey => 
{
    var export = AddinServices.Get<ExportService>();
    export.RenderToSheet(entityKey);
});
```

**Result:**
```
mnuExport ▼
├── ✅ Material Prices
├── ✅ Labor Rates
├── ⏳ Exchange Rates
└── 🔒 Premium Data
```

### Filtered — cost tables only

```csharp
RibbonMenuBuilder.Fill(menu, registry, db, ExportEntity, EntityFilter.CostTables);
```

### Grouped — by business domain

```csharp
RibbonMenuBuilder.Fill(menu, registry, db, ExportEntity, EntityFilter.GroupedByDomain);
```

**Result:**
```
mnuExport ▼
├── 📁 EQUIPMENT (3)
│   ├── ✅ Equipment Rates
│   ├── ✅ Equipment Specs
│   └── ⏳ Equipment Availability
├── 📁 MATERIAL (5)
│   ├── ✅ Material Prices
│   └── ...
└── 📁 LABOR (2)
    └── ...
```

### Custom filter — lambda

```csharp
RibbonMenuBuilder.Fill(menu, registry, db, ExportEntity, new EntityFilter
{
    Title = "Egyptian Tables",
    Domain = BusinessDomain.GARB,
    Tier = LicenseTier.Free,
    RequireSources = true,
    MaxItems = 20
});
```

---

## 3. Source Menus

Shows all sources for **one specific entity**:

```csharp
RibbonMenuBuilder.FillSources(menu, registry, db, "T_MATERIAL_PRICES", sourceKey =>
{
    // Sync a specific source
    SyncManager.SyncSource("T_MATERIAL_PRICES", sourceKey);
});
```

**Result:**
```
mnuSources ▼
├── ● KSA Material Prices Q1 2025
├── ✅ UAE Material Prices 2024
└── ○ Egypt Prices (INACTIVE)
```

---

## 4. Entity + Source Menus

Each entity becomes a sub-menu containing its sources:

```csharp
RibbonMenuBuilder.FillWithSources(menu, registry, db, (entityKey, sourceKey) =>
{
    SyncManager.SyncSource(entityKey, sourceKey);
});
```

**Result:**
```
mnuSync ▼
├── 📁 Material Prices
│   ├── ● KSA Q1 2025
│   ├── ✅ UAE 2024
│   └── ● Egypt 2025
├── 📁 Labor Rates
│   └── ✅ Default Source
└── 📁 Exchange Rates
    └── ⏳ Never synced
```

---

## 5. Database Table Menus

### How QueryMenuConfig works

Each property is a **column name** in your table. You map YOUR columns to menu properties:

```
YOUR TABLE COLUMNS          →  QueryMenuConfig Properties
─────────────────────────────────────────────────────────
SheetKey (or ID, الكود)     →  KeyColumn        (required)
label (or Title, الاسم)     →  LabelColumn      (display text)
screentip                   →  ScreenTipCol     (tooltip header)
supertip                    →  SuperTipCol      (tooltip body)
UI_GROUP (or Category)      →  GroupCol         (sub-menu grouping)
UI_ORDER (or SortIndex)     →  OrderCol         (sort within group)
onAction (or ActionClass)   →  ActionCol        (action routing)
ICON_KEY (or IconId)        →  IconCol          (Office icon)
IsActive (or Enabled)       →  EnabledCol       (grayed out if false)
Description                 →  DescriptionCol   (text below label)
DownloadURL                 →  UrlCol           (external link)
IsVisible                   →  VisibleCol       (hide completely)
ControlSize                 →  SizeCol          (Large/Regular)
```

### Example — Sheet Library

```csharp
RibbonMenuBuilder.FillFromTable(menu, db, "MBI_Sheet_Library",
    QueryMenuConfig.SheetLibrary,    // ← built-in preset
    (actionName, key) => ActionRouter.Execute(actionName, key));
```

### Example — Custom HR table

```csharp
RibbonMenuBuilder.FillFromTable(menu, db, "HR_REPORTS", new QueryMenuConfig
{
    KeyColumn    = "ReportID",
    LabelColumn  = "ReportTitle",
    ScreenTipCol = "Description",
    GroupCol     = "Department",
    OrderCol     = "Priority",
    EnabledCol   = "IsPublished",
    WhereClause  = "IsPublished = 1 AND Department != 'INTERNAL'"
}, reportId => OpenReport(reportId));
```

**Result:**
```
mnuReports ▼
├── 📁 Finance
│   ├── Monthly P&L Report
│   └── Cash Flow Summary
├── 📁 HR
│   ├── Headcount by Region
│   └── Salary Benchmark
└── 📁 Operations
    └── Equipment Utilization
```

### Example — Arabic table

```csharp
RibbonMenuBuilder.FillFromTable(menu, db, "GARB_ITEMS", new QueryMenuConfig
{
    KeyColumn    = "ITEM_CODE",
    LabelColumn  = "ITEM_NAME_AR",
    ScreenTipCol = "ITEM_NAME_EN",
    GroupCol     = "CATEGORY",
    OrderCol     = "SORT_NUM"
}, itemCode => ShowItemDetails(itemCode));
```

### Preset: SheetLibrary

The built-in `QueryMenuConfig.SheetLibrary` preset maps to:

```csharp
public static QueryMenuConfig SheetLibrary => new QueryMenuConfig
{
    KeyColumn    = "SheetKey",
    LabelColumn  = "label",
    ScreenTipCol = "screentip",
    SuperTipCol  = "supertip",
    GroupCol     = "UI_GROUP",
    OrderCol     = "UI_ORDER",
    ActionCol    = "onAction",
    IconCol      = "ICON_KEY",
    EnabledCol   = "IsActive",
    WhereClause  = "IsActive = 1"
};
```

> **These are column names in the `MBI_Sheet_Library` table — NOT system constants.**  
> Your tables can use completely different column names.

---

## 6. Raw SQL Menus

For complex queries with JOINs, subqueries, or computed columns:

```csharp
string sql = @"
    SELECT 
        s.SOURCE_KEY as Key,
        s.DISPLAY_LABEL as Label,
        d.DISPLAY_NAME as GroupName,
        s.VERSION_TAG as Tip
    FROM _SYS_DATA_SOURCES s
    JOIN _SYS_DEFINITIONS d ON s.TARGET_ENTITY_KEY = d.ENTITY_KEY
    WHERE s.IS_ACTIVE = 1
    ORDER BY d.DISPLAY_NAME, s.DISPLAY_LABEL";

RibbonMenuBuilder.FillFromQuery(menu, db, sql, new QueryMenuConfig
{
    KeyColumn    = "Key",
    LabelColumn  = "Label",
    GroupCol     = "GroupName",
    ScreenTipCol = "Tip"
}, sourceKey => SyncSource(sourceKey));
```

---

## 7. Custom List Menus

### Simple list

```csharp
var items = new List<CustomMenuItem>
{
    new CustomMenuItem("USD", "US Dollar") { Group = "Major", Icon = "CurrencyDollar" },
    new CustomMenuItem("EUR", "Euro")      { Group = "Major", Icon = "CurrencyEuro" },
    new CustomMenuItem("SAR", "Saudi Riyal"){ Group = "Regional" },
    new CustomMenuItem("EGP", "Egyptian Pound") { Group = "Regional" },
};

RibbonMenuBuilder.FillCustom(menu, items, 
    currencyCode => SetCurrency(currencyCode), 
    groupByGroup: true);
```

**Result:**
```
mnuCurrency ▼
├── 📁 Major
│   ├── 💲 US Dollar
│   └── 💶 Euro
└── 📁 Regional
    ├── Saudi Riyal
    └── Egyptian Pound
```

### Dynamic computed list

```csharp
var recentFiles = GetRecentFiles().Select(f => new CustomMenuItem
{
    Key = f.Path,
    Label = f.Name,
    ScreenTip = f.LastOpened.ToString("yyyy-MM-dd"),
    Group = f.Category,
    Enabled = File.Exists(f.Path)
});

RibbonMenuBuilder.FillCustom(menu, recentFiles, path => OpenFile(path));
```

### Routed action

```csharp
var tools = new List<CustomMenuItem>
{
    new CustomMenuItem("validate", "Validate All") { Action = "ValidationService" },
    new CustomMenuItem("export", "Export Report")   { Action = "ExportService" },
    new CustomMenuItem("clear", "Clear Cache")      { Action = "CacheService" },
};

RibbonMenuBuilder.FillCustom(menu, tools, 
    (serviceName, command) => ActionRouter.Execute(serviceName, command));
```

---

## 8. EntityFilter — Complete Reference

### All Properties

| Property | Type | Default | Description |
|----------|------|---------|-------------|
| `Title` | string | null | Display name for the filter (diagnostic) |
| `Tier` | LicenseTier? | null | Filter by license tier |
| `Type` | EntityType? | null | Filter by entity type (COST, REF, etc.) |
| `Domain` | BusinessDomain? | null | Filter by business domain |
| `ActiveOnly` | bool? | true | true=active only, false=inactive only, null=both |
| `EntityKey` | string | null | Filter to a single entity |
| `EntityKeys` | HashSet | null | Filter to specific entities |
| `RequireSources` | bool | false | Must have at least one active source |
| `RequireData` | bool | false | Must have synced data (rows > 0) |
| `OnlyWithIssues` | bool | false | Only entities with sync issues |
| `OnlyNeverSynced` | bool | false | Only entities that never synced |
| `GroupBy` | GroupBy | None | Group into sub-menus |
| `ShowSources` | bool | false | Show source drill-down |
| `ExpandViews` | bool | false | Expand ExportViews into sub-menus |
| `IncludeLinked` | bool | false | Open linked entities on export |
| `Custom` | Func | null | Custom lambda filter |
| `MaxItems` | int | 0 | Max items (0 = unlimited) |

### Built-in Presets

```csharp
EntityFilter.All              // everything active
EntityFilter.CostTables       // ENTITY_TYPE = COST
EntityFilter.RefTables        // ENTITY_TYPE = REF
EntityFilter.FreeTables       // LICENSE_TIER = Free
EntityFilter.PremiumTables    // LICENSE_TIER != Free
EntityFilter.MyTables         // user's tier can access
EntityFilter.WithData         // has synced rows
EntityFilter.Empty            // no data yet
EntityFilter.NeverSynced      // never synced
EntityFilter.WithIssues       // sync errors
EntityFilter.NoSources        // no active sources configured
EntityFilter.Materials        // BUSINESS_DOMAIN = MATERIAL
EntityFilter.GroupedByType    // grouped by ENTITY_TYPE
EntityFilter.GroupedByDomain  // grouped by BUSINESS_DOMAIN
EntityFilter.GroupedByTier    // grouped by LICENSE_TIER
EntityFilter.Detailed         // with source sub-menus
EntityFilter.WithViews        // expand ExportViews
EntityFilter.FullExport       // ExportViews + LinkedEntities
EntityFilter.ByKey("T_X")     // single entity
EntityFilter.ByKeys("A","B")  // multiple specific entities
```

### Combining Filters

All criteria are **ANDed** — every condition must be true:

```csharp
// Cost tables that are free and have data
new EntityFilter
{
    Type = EntityType.COST,
    Tier = LicenseTier.Free,
    RequireData = true,
    GroupBy = GroupBy.Domain
}

// Custom lambda + standard filters
new EntityFilter
{
    Domain = BusinessDomain.MATERIAL,
    Custom = ctx => ctx.Columns.Count > 5 && ctx.HasActiveSources,
    ExpandViews = true,
    MaxItems = 10
}
```

### GroupBy Options

| Value | Groups by | Example sub-menu labels |
|-------|----------|------------------------|
| `None` | No grouping (flat list) | — |
| `Type` | ENTITY_TYPE | "COST (5)", "REF (3)" |
| `Domain` | BUSINESS_DOMAIN | "MATERIAL (4)", "LABOR (2)" |
| `Tier` | LICENSE_TIER | "Free (3)", "Premium (5)" |
| `Region` | First source's SOURCE_REGION | "SA (4)", "EG (2)", "GLOBAL (1)" |

---

## 9. QueryMenuConfig — Complete Reference

### All Properties

| Property | Type | Required | Default | Maps to |
|----------|------|----------|---------|---------|
| `KeyColumn` | string | ✅ | "Key" | Unique ID passed to action |
| `LabelColumn` | string | | null | Button text (falls back to Key) |
| `ScreenTipCol` | string | | null | Tooltip header |
| `SuperTipCol` | string | | null | Tooltip body |
| `DescriptionCol` | string | | null | Small text below label |
| `IconCol` | string | | null | Office icon ID |
| `GroupCol` | string | | null | Sub-menu grouping |
| `OrderCol` | string | | null | Sort order |
| `ActionCol` | string | | null | Action class for routing |
| `EnabledCol` | string | | null | Enabled state (1/true) |
| `VisibleCol` | string | | null | Visibility (1/true) |
| `UrlCol` | string | | null | Download/external URL |
| `SizeCol` | string | | null | Control size (Large/Regular) |
| `WhereClause` | string | | null | SQL WHERE filter |
| `ExtraColumns` | List | | null | Extra SELECT columns |

### Typical Column Names

These are **suggestions** — use whatever your table has:

| Purpose | Typical Names | Arabic Names |
|---------|--------------|-------------|
| Key | `ID`, `Key`, `Code`, `ItemCode` | `الكود`, `المعرف` |
| Label | `Name`, `Title`, `Label`, `DisplayName` | `الاسم`, `العنوان` |
| Tip | `Description`, `Tooltip`, `Notes` | `الوصف`, `ملاحظات` |
| Group | `Category`, `Group`, `Section`, `Department` | `التصنيف`, `القسم` |
| Order | `SortOrder`, `Priority`, `Sequence`, `Rank` | `الترتيب` |
| Icon | `Icon`, `IconId`, `ImageKey` | `الايقونة` |
| Action | `Action`, `Command`, `Handler`, `OnClick` | `الاجراء` |
| Enabled | `IsActive`, `Enabled`, `IsPublished` | `مفعل` |

### Creating Your Own Preset

```csharp
// In QueryMenuConfig class:
public static QueryMenuConfig ProjectReports => new QueryMenuConfig
{
    KeyColumn    = "ReportID",
    LabelColumn  = "ReportName",
    ScreenTipCol = "Summary",
    SuperTipCol  = "DetailedDescription",
    GroupCol     = "Phase",
    OrderCol     = "ReportOrder",
    IconCol      = "OfficeIcon",
    EnabledCol   = "IsReady",
    WhereClause  = "IsReady = 1 AND ProjectID = @CURRENT_PROJECT"
};
```

---

## 10. ExportViews

### What are ExportViews?

One entity can have **multiple views** — each showing different columns:

```
T_GARB_BOQ (entity with 6 columns):
  ITEM_NAME | UNIT | RATE_2018 | RATE_2019 | RATE_2020 | RATE_2021

ExportViews (defined in SYS_EXPORT_VIEWS):
  GARB_2018 → ITEM_NAME, UNIT, RATE_2018 (renamed to "الفئة")
  GARB_2021 → ITEM_NAME, UNIT, RATE_2021 (renamed to "الفئة")
  GARB_ALL  → all columns
```

### ExpandViews = false (default)

```csharp
RibbonMenuBuilder.Fill(menu, registry, db, ExportEntity);
```

```
mnuExport ▼
├── ✅ Material Prices
├── ✅ بنود الهيئة          ← single button, all columns
└── ✅ Labor Rates
```

### ExpandViews = true

```csharp
RibbonMenuBuilder.Fill(menu, registry, db, ExportEntity, EntityFilter.WithViews);
```

```
mnuExport ▼
├── ✅ Material Prices
├── 📁 بنود الهيئة ▼        ← sub-menu with views
│   ├── 📁 فئات سنوية
│   │   ├── أسعار 2018
│   │   ├── أسعار 2019
│   │   ├── أسعار 2020
│   │   └── أسعار 2021
│   ├── 📁 تحليلات
│   │   └── بنود غالية
│   ├── ─────────────
│   └── كل الفئات
└── ✅ Labor Rates
```

### IncludeLinked = true

When a view has `LinkedEntities`, clicking it opens multiple sheets:

```csharp
RibbonMenuBuilder.Fill(menu, registry, db, ExportEntity, EntityFilter.FullExport);
// FullExport = ExpandViews: true + IncludeLinked: true
```

Clicking "أسعار 2021" (which has `LinkedEntities: [T_UNITS, T_RATES]`) opens:
```
[أسعار 2021] + [Units] + [Rates]  ← 3 sheets
```

### Tag Format

```
Entity without view:  Tag = "T_MATERIALS"
Entity with view:     Tag = "T_GARB_BOQ|GARB_2021"
                             ↑ entityKey  ↑ viewKey
```

Parse in your action:
```csharp
void HandleExport(string tag)
{
    int sep = tag.IndexOf('|');
    if (sep > 0)
    {
        string entityKey = tag.Substring(0, sep);
        string viewKey = tag.Substring(sep + 1);
        exportService.RenderToSheet(entityKey, viewKey: viewKey);
    }
    else
    {
        exportService.RenderToSheet(tag);
    }
}
```

---

## 11. Action Routing Pattern

### Simple action (key only)

```csharp
// FillFromTable with simple action
RibbonMenuBuilder.FillFromTable(menu, db, "MY_TABLE", config, 
    key => DoSomething(key));
```

### Routed action (action + key)

When your table has an `ActionCol`, each row can specify its own handler:

```
MY_TABLE:
  Key        | Label           | onAction
  FILE_001   | Project BOQ     | DownloadService
  REPORT_01  | Monthly Report  | ExportService
  LINK_01    | External Doc    | OpenUrl
```

```csharp
RibbonMenuBuilder.FillFromTable(menu, db, "MY_TABLE", 
    new QueryMenuConfig { KeyColumn = "Key", LabelColumn = "Label", ActionCol = "onAction" },
    (actionName, key) => ActionRouter.Execute(actionName, key));
```

### ActionRouter pattern

```csharp
public static class ActionRouter
{
    public static void Execute(string action, string key)
    {
        // Parse viewKey if present
        int sep = key.IndexOf('|');
        string entityKey = sep > 0 ? key.Substring(0, sep) : key;
        string viewKey = sep > 0 ? key.Substring(sep + 1) : null;

        switch (action?.ToUpperInvariant())
        {
            case "EXPORT":
            case "EXPORTSERVICE":
                var export = AddinServices.Get<ExportService>();
                export.RenderToSheet(entityKey, viewKey: viewKey);
                break;

            case "DOWNLOAD":
            case "DOWNLOADSERVICE":
                var dl = AddinServices.Get<DownloadEngine>();
                dl.DownloadAndOpenAsync(entityKey);
                break;

            case "OPENURL":
                System.Diagnostics.Process.Start(key);
                break;

            default:
                MessageBox.Show($"Unknown action: {action}");
                break;
        }
    }
}
```

---

## 12. Rich ScreenTips

Every entity button automatically gets a rich tooltip showing:

```
┌─────────────────────────────────┐
│ T_MATERIAL_PRICES               │  ← ScreenTip (EntityKey)
├─────────────────────────────────┤
│ Strategy: MergeUpsert           │  ← SuperTip (auto-generated)
│ License: Free                   │
│ Type: COST                      │
│ Domain: MATERIAL                │
│ Columns: 12                     │
│ Sources: 3                      │
│ PK: ITEM_CODE (TEXT)            │
│ ──────────────────              │
│ Status: SYNCED                  │
│ Rows: 450                       │
│ Last Sync: 2026-03-31 14:30    │
│ UX: Tab=#4472C4, Dir=RTL       │
└─────────────────────────────────┘
```

Source tooltips show:
```
┌─────────────────────────────────┐
│ Profile: KSA_2025               │
│ Region: SA                      │
│ Version: 2025-03                │
│ License: Standard               │
│ Status: SYNCED                  │
│ Rows: 150                       │
│ Last: 2026-03-31 14:30         │
└─────────────────────────────────┘
```

---

## 13. Real-World Examples

### Example 1: Export Menu (main use case)

```csharp
private void mnuExport_ItemsLoading(object sender, RibbonControlEventArgs e)
{
    RibbonMenuBuilder.Fill(
        (RibbonMenu)sender,
        AddinServices.Get<IMetadataRegistry>(),
        AddinServices.Get<LocalDbManager>(),
        tag => ActionRouter.Execute("EXPORT", tag),
        EntityFilter.WithViews);
}
```

### Example 2: Sheet Library (download files)

```csharp
private void mnuSheets_ItemsLoading(object sender, RibbonControlEventArgs e)
{
    RibbonMenuBuilder.FillFromTable(
        (RibbonMenu)sender,
        AddinServices.Get<LocalDbManager>(),
        "MBI_Sheet_Library",
        QueryMenuConfig.SheetLibrary,
        (action, key) => ActionRouter.Execute(action, key));
}
```

### Example 3: Sync menu with source drill-down

```csharp
private void mnuSync_ItemsLoading(object sender, RibbonControlEventArgs e)
{
    RibbonMenuBuilder.FillWithSources(
        (RibbonMenu)sender,
        AddinServices.Get<IMetadataRegistry>(),
        AddinServices.Get<LocalDbManager>(),
        (entityKey, sourceKey) => SyncManager.SyncSource(entityKey, sourceKey),
        new EntityFilter { RequireSources = true, GroupBy = GroupBy.Domain });
}
```

### Example 4: Admin diagnostic menu

```csharp
private void mnuDiag_ItemsLoading(object sender, RibbonControlEventArgs e)
{
    RibbonMenuBuilder.Fill(
        (RibbonMenu)sender,
        AddinServices.Get<IMetadataRegistry>(),
        AddinServices.Get<LocalDbManager>(),
        key => ShowEntityDiagnostics(key),
        new EntityFilter
        {
            ActiveOnly = null,           // show active AND inactive
            GroupBy = GroupBy.Type,
            OnlyWithIssues = true
        });
}
```

### Example 5: Dynamic currency switcher

```csharp
private void mnuCurrency_ItemsLoading(object sender, RibbonControlEventArgs e)
{
    var currencies = LoadAvailableCurrencies();
    RibbonMenuBuilder.FillCustom(
        (RibbonMenu)sender,
        currencies.Select(c => new CustomMenuItem(c.Code, $"{c.Symbol} {c.Name}")
        {
            Group = c.IsCommon ? "Common" : "Other",
            ScreenTip = $"1 {c.Code} = {c.RateToUSD:F4} USD",
            Enabled = c.IsActive
        }),
        code => SetActiveCurrency(code),
        groupByGroup: true);
}
```

---

## 14. Troubleshooting

### "No tables found. Run a sync first."
- MetadataRegistry is empty — SyncManager hasn't run yet
- Check: is `Bootstrapper.Initialize()` completing?

### Menu shows only some entities
- `IsVisibleInMenu` filters by: `IS_ACTIVE && IS_VISIBLE && RIBBON_CONFIG.IsVisible`
- Check SYS_DEFINITIONS: IS_ACTIVE, IS_VISIBLE columns
- Check RIBBON_CONFIG JSON: `"IsVisible": false` hides from menu

### Items not grouped
- Set `GroupBy` in EntityFilter, or
- Ensure `GroupCol` is set in QueryMenuConfig, or
- Entity's `RIBBON_CONFIG.Group` is populated

### ExportViews not expanding
- Set `ExpandViews = true` in EntityFilter
- Check `SYS_EXPORT_VIEWS` has rows for this ENTITY_KEY with IS_ACTIVE = 1
- Verify `Endpoints.SysExportViewsUri` is configured

### Wrong sort order
- Entity menus: set `RIBBON_CONFIG.Order` in SYS_DEFINITIONS
- Table menus: set `OrderCol` in QueryMenuConfig
- ExportViews: set `SORT_ORDER` in SYS_EXPORT_VIEWS

### Action not routing
- Check `ActionCol` in QueryMenuConfig points to correct column
- Verify your `ActionRouter.Execute()` handles the action name
- Tag format: `"actionName|key"` — parse with `IndexOf('|')`