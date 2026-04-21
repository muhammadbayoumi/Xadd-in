# ExportService — Complete Reference Guide

> **Renders entity data to Excel** with full metadata-driven formatting.  
> Every aspect of the output — columns, headers, colors, validation, protection — is controlled by configuration, not code.

---

## Table of Contents

1. [How It Works](#1-how-it-works)
2. [Render Pipeline](#2-render-pipeline)
3. [Public API](#3-public-api)
4. [Table-Level Properties](#4-table-level-properties)
5. [Column-Level Properties](#5-column-level-properties)
6. [List Dropdowns](#6-list-dropdowns)
7. [ExportViews](#7-exportviews)
8. [Linked Entities](#8-linked-entities)
9. [Footer](#9-footer)
10. [Presets Quick Reference](#10-presets-quick-reference)
11. [Data Entry Cheat Sheet](#11-data-entry-cheat-sheet)
12. [Developer Examples](#12-developer-examples)
13. [Troubleshooting](#13-troubleshooting)

---

## 1. How It Works

```
┌─────────────────────┐     ┌──────────────────┐     ┌─────────────────────┐
│   Google Sheet      │     │   SQLite DB       │     │   Excel Output      │
│   (5 system tables) │────▶│   (local data)    │────▶│   (ListObject)      │
└─────────────────────┘     └──────────────────┘     └─────────────────────┘
                                     │
                           ExportService reads:
                           ├── SYS_DEFINITIONS    → sheet name, tab color, direction, protection
                           ├── SYS_SCHEMA_RULES   → columns, headers, formats, validation
                           ├── SYS_EXPORT_VIEWS   → filtered views, aliases, linked sheets
                           ├── SYS_CONFIG_PRESETS  → reusable config blocks
                           └── SQLite data rows    → the actual data
```

**Key Principle:** ExportService never hardcodes formatting. Everything comes from metadata.  
Change a color in Google Sheet → next export reflects it automatically.

---

## 2. Render Pipeline

Steps execute in this exact order. **Order matters.**

| Step | Method | What It Does |
|------|--------|-------------|
| 1 | `ClearSheet` | Remove old tables, filters, protection, content |
| 2 | `ApplyTableUxConfig` | Tab color, direction (RTL/LTR), zoom, gridlines |
| 3 | `WriteHeaders` | Column header text + alignment only |
| 4 | `WriteDataRows` | Bulk write all data via single interop call |
| 5 | `ApplyListObject` | Create Excel Table with TableStyle (handles header colors, banding) |
| 6 | `ApplyColumnFormats` | Width, number format, alignment, wrap text |
| 7 | `ApplyValidation` | Min/Max constraints + List dropdowns |
| 8 | `ApplyTableSysConfig` | Sheet protection (if AllowEdit = false) |
| 9 | `ApplyFreezePanes` | Freeze rows/columns (must be last — zoom resets it) |
| 10 | `ApplyFooter` | Footer text below the table |
| 11 | `SelectFirstCell` | Cursor to A1 for clean presentation |

### Why This Order?

- **ListObject before ColumnFormats** → user's format settings override table defaults
- **ListObject before Validation** → validation applies to the table's data range
- **FreezePanes last** → Excel resets freeze when zoom changes
- **HeaderColor overrides after ListObject** → per-column colors win over TableStyle

---

## 3. Public API

### Basic — render from SQLite

```csharp
var export = AddinServices.Get<ExportService>();

// All columns, default settings
export.RenderToSheet("T_MATERIAL_PRICES");

// With a specific view
export.RenderToSheet("T_GARB_BOQ", viewKey: "GARB_2021");

// With linked entities
export.RenderToSheet("T_GARB_BOQ", viewKey: "GARB_2021", includeLinked: true);
```

### Render to existing sheet

```csharp
Worksheet sheet = Globals.ThisAddIn.Application.ActiveSheet;
export.RenderToSheet("T_MATERIAL_PRICES", sheet);
```

### Render external data

```csharp
// From DataTable
DataTable dt = RunCustomQuery();
export.RenderToSheet("T_MATERIAL_PRICES", dt);

// From dictionary list
var rows = new List<Dictionary<string, object>> { ... };
export.RenderToSheet("T_MATERIAL_PRICES", rows);
```

---

## 4. Table-Level Properties

### 4.1 UX_CONFIG (TableUxConfig)

Controls how the **sheet** looks. Set in `SYS_DEFINITIONS.UX_CONFIG`.

| Property | Type | Default | Effect in Excel |
|----------|------|---------|----------------|
| `TabColor` | string | — | Sheet tab color. Hex: `"#4472C4"` |
| `Direction` | string | `"LTR"` | `"RTL"` for Arabic sheets, `"LTR"` for English |
| `FreezePanes` | string | — | Cell address to freeze at. `"B2"` = freeze row 1 + col A |
| `ZoomLevel` | int | 100 | Sheet zoom: 10–400. Recommended: 80–100 |
| `ShowGridlines` | bool | true | Show/hide cell gridlines |

#### Examples in Google Sheet

**Direct JSON:**
```json
{"TabColor": "#4472C4", "Direction": "RTL", "FreezePanes": "B2", "ZoomLevel": 85}
```

**Using preset:**
```json
{"$preset": "SHEET_COST"}
```

**Preset with override:**
```json
{"$preset": "SHEET_COST", "ZoomLevel": 90}
```

#### Visual Result

```
┌──────────────────────────────────────────────────┐
│ [Tab: ████ #4472C4]  Sheet: "أسعار المواد"       │
│                                                    │
│ Direction: RTL ◄──────────────────────────────     │
│ Zoom: 85%                                          │
│ Gridlines: ON                                      │
│ Frozen: Row 1 (headers) + Column A (item codes)   │
└──────────────────────────────────────────────────┘
```

---

### 4.2 SYS_CONFIG (TableSysConfig)

Controls **system behavior**. Set in `SYS_DEFINITIONS.SYS_CONFIG`.

| Property | Type | Default | Effect |
|----------|------|---------|--------|
| `AllowEdit` | bool | false | `false` = sheet is protected (read-only). Sort/filter still work. |
| `ExportMode` | bool | false | Reserved for future use |

#### Example

```json
{"AllowEdit": false}
```

**Protection details when AllowEdit = false:**
- Content is locked (cannot edit cells)
- Sorting is allowed
- Filtering is allowed
- Pivot tables are allowed
- VBA/programmatic access works (`UserInterfaceOnly = true`)

---

## 5. Column-Level Properties

### 5.1 UX_CONFIG (ColumnUxConfig)

Controls how a **column** looks. Set in `SYS_SCHEMA_RULES.UX_CONFIG`.

| Property | Type | Default | Effect in Excel |
|----------|------|---------|----------------|
| `Width` | int | by type* | Column width in characters |
| `Format` | string | by type* | Excel number format string |
| `Align` | string | by type* | `"Left"` / `"Center"` / `"Right"` |
| `HeaderColor` | string | TableStyle | Header cell background. Hex: `"#4472C4"` |
| `WrapText` | bool | false | Wrap long text in cells |

*Default by DATA_TYPE:

| DATA_TYPE | Default Width | Default Format | Default Align |
|-----------|--------------|----------------|--------------|
| TEXT | 16 | `@` | Left |
| DECIMAL | 14 | `#,##0.00` | Right |
| INT | 10 | `#,##0` | Right |
| PERCENTAGE | 14 | `0.00%` | Right |
| DATE | 12 | `dd/MM/yyyy` | Left |
| BOOL | 8 | — | Center |

#### Examples

**Price column:**
```json
{"$preset": "COL_PRICE"}
```
Resolves to: Width=15, Format="#,##0.00", Align=Right, HeaderColor=#4472C4

**Item code column:**
```json
{"Width": 12, "Format": "@", "Align": "Left", "HeaderColor": "#70AD47"}
```

**Arabic name column with wrap:**
```json
{"Width": 30, "Align": "Right", "WrapText": true}
```

**Custom header color only:**
```json
{"HeaderColor": "#FF6600"}
```

#### HeaderColor Behavior

- If `HeaderColor` is set → overrides the TableStyle header color for that column
- Auto text color: white on dark backgrounds, black on light
- If not set → TableStyle default applies

```
Without HeaderColor:          With HeaderColor "#FF6600":
┌──────┬──────┬──────┐       ┌──────┬──────┬──────┐
│ Code │Price │ Unit │       │ Code │Price │ Unit │
│ gray │ gray │ gray │       │ gray │██████│ gray │
└──────┴──────┴──────┘       └──────┴──────┴──────┘
                                      orange
```

---

### 5.2 LOGIC_CONFIG (ColumnLogicConfig)

Controls **validation and behavior**. Set in `SYS_SCHEMA_RULES.LOGIC_CONFIG`.

| Property | Type | Default | Effect |
|----------|------|---------|--------|
| `Min` | decimal | — | Minimum allowed value (warning on violation) |
| `Max` | decimal | — | Maximum allowed value (warning on violation) |
| `Formula` | string | — | Calculation formula for IS_DERIVED columns |
| `LookupRef` | string | — | FK reference for future dropdown (not yet active) |
| `DefaultVal` | string | — | Default value during data ingestion |
| `ListSource` | string | — | `"Static"` or `"Distinct"` — enables dropdown list |
| `ListItems` | string | — | Comma-separated values for Static lists |
| `ListStrict` | bool | false | `true` = reject invalid values, `false` = warn only |

#### Min/Max Example

```json
{"Min": 0, "Max": 999999}
```

Effect: Excel shows a warning if user enters a value outside 0–999999.

#### List Dropdown Examples — see [Section 6](#6-list-dropdowns)

---

## 6. List Dropdowns

### 6.1 Static List — User-Defined Values

The data entry person writes the allowed values directly.

**In Google Sheet (LOGIC_CONFIG column):**
```json
{"ListSource": "Static", "ListItems": "Approved,Pending,Rejected", "ListStrict": true}
```

**Result in Excel:**
```
┌──────────────┐
│ Status    ▼  │
├──────────────┤
│ Approved     │
│ Pending      │  ← dropdown with 3 options
│ Rejected     │
└──────────────┘
  ListStrict=true → error if user types "Done"
```

#### More Static Examples

**Currency selector (warning only):**
```json
{"ListSource": "Static", "ListItems": "SAR,USD,EUR,EGP,AED", "ListStrict": false}
```

**Yes/No dropdown:**
```json
{"ListSource": "Static", "ListItems": "Yes,No", "ListStrict": true}
```

**Priority levels:**
```json
{"ListSource": "Static", "ListItems": "Critical,High,Medium,Low", "ListStrict": true}
```

**Using preset:**
```json
{"$preset": "LIST_STATUS"}
```
Where preset LIST_STATUS in SYS_CONFIG_PRESETS:

| PRESET_KEY | PROP_KEY | PROP_VALUE | VAL_TYPE | TARGET_BAG |
|------------|----------|------------|----------|------------|
| LIST_STATUS | ListSource | Static | TEXT | LOGIC_CONFIG |
| LIST_STATUS | ListItems | Approved,Pending,Rejected | TEXT | LOGIC_CONFIG |
| LIST_STATUS | ListStrict | true | BOOL | LOGIC_CONFIG |

---

### 6.2 Distinct List — Auto-Extracted from Data

The dropdown is automatically populated from unique values in the column data.

**In Google Sheet (LOGIC_CONFIG column):**
```json
{"ListSource": "Distinct"}
```

**How it works:**

```
SQLite Data:                    Excel Dropdown:
┌────────────┐                  ┌────────────┐
│ UNIT       │                  │ UNIT    ▼  │
├────────────┤                  ├────────────┤
│ m²         │    extract       │ hr         │
│ kg         │  ──────────▶     │ kg         │
│ m²         │   unique +      │ m          │
│ hr         │    sort          │ m²         │
│ m          │                  │ ton        │
│ ton        │                  └────────────┘
│ kg         │                   5 unique values
└────────────┘
```

**Distinct with strict validation:**
```json
{"ListSource": "Distinct", "ListStrict": true}
```

---

### 6.3 Long Lists (> 255 characters)

Excel validation has a 255-character limit for inline formulas.  
ExportService handles this automatically:

- **Short lists (≤ 255 chars):** inline comma-separated formula
- **Long lists (> 255 chars):** values written to a hidden helper column, validation references that range

```
Visible columns:          Hidden column:
A    B    C    D    ...   M (hidden)
Code Name Unit Price      ┌──────────┐
                          │ Value 1  │
                          │ Value 2  │
                          │ ...      │
                          │ Value N  │
                          └──────────┘
                          Validation: =$M$1:$M$N
```

No action needed from the user — this is fully automatic.

---

### 6.4 ListStrict Behavior

| ListStrict | Excel Alert | User Types Invalid Value |
|-----------|-------------|------------------------|
| `true` | **Stop** (red ✕) | Entry is rejected — cannot proceed |
| `false` | **Warning** (yellow ⚠) | Warning shown but value is accepted |
| not set | **Warning** | Same as false |

---

## 7. ExportViews

One entity can have **multiple views** — each showing different columns, aliases, and filters.  
Configured in `SYS_EXPORT_VIEWS`.

### Basic View Example

**Entity:** T_GARB_BOQ with columns: ITEM_NAME, UNIT, RATE_2018, RATE_2019, RATE_2020, RATE_2021

**Views in SYS_EXPORT_VIEWS:**

| VIEW_KEY | ENTITY_KEY | LABEL | COLUMNS | ALIASES |
|----------|-----------|-------|---------|---------|
| GARB_2018 | T_GARB_BOQ | أسعار 2018 | ITEM_NAME,UNIT,RATE_2018 | {"RATE_2018":"الفئة"} |
| GARB_2021 | T_GARB_BOQ | أسعار 2021 | ITEM_NAME,UNIT,RATE_2021 | {"RATE_2021":"الفئة"} |
| GARB_ALL | T_GARB_BOQ | كل الفئات | | |

**Result for GARB_2021:**
```
┌───────────────┬──────┬─────────┐
│ ITEM_NAME     │ UNIT │ الفئة   │  ← "RATE_2021" renamed to "الفئة"
├───────────────┼──────┼─────────┤
│ أعمال حفر     │ م³   │ 45.00   │
│ خرسانة مسلحة  │ م³   │ 1200.00 │
└───────────────┴──────┴─────────┘
  Only 3 columns shown (not all 6)
```

### View Properties

| Property | Type | Effect |
|----------|------|--------|
| `VIEW_KEY` | string | Unique identifier |
| `ENTITY_KEY` | string | Parent entity |
| `LABEL` | string | Button text in menu |
| `COLUMNS` | string | Comma-separated ATTRIBUTE_KEYs (empty = all) |
| `ALIASES` | JSON | `{"COL_KEY": "Display Name"}` |
| `WHERE_FILTER` | string | SQL WHERE clause: `"RATE_2021 > 0"` |
| `SORT_BY` | string | SQL ORDER BY: `"ITEM_NAME ASC"` |
| `FOOTER_TEXT` | string | Overrides entity footer for this view |
| `GROUP_NAME` | string | Sub-menu grouping |
| `SORT_ORDER` | int | Order within group |
| `IS_ACTIVE` | bool | Show/hide this view |
| `LINKED_VIEWS` | JSON | Entities to open alongside |

### Calling a View

```csharp
// From code
export.RenderToSheet("T_GARB_BOQ", viewKey: "GARB_2021");

// From Ribbon button (tag format)
void HandleExport(string tag)
{
    int sep = tag.IndexOf('|');
    if (sep > 0)
    {
        string entityKey = tag.Substring(0, sep);
        string viewKey = tag.Substring(sep + 1);
        export.RenderToSheet(entityKey, viewKey: viewKey);
    }
    else
    {
        export.RenderToSheet(tag);
    }
}
```

---

## 8. Linked Entities

When one view should open **multiple sheets** together.

### Configuration

**In SYS_DEFINITIONS.EXPORT_CONFIG:**
```json
{
  "LinkedEntities": [
    {"EntityKey": "T_UNITS", "ViewKey": "METRIC_ONLY"},
    {"EntityKey": "T_CURRENCY_RATES"}
  ],
  "FooterText": "Source: GARB 2024"
}
```

**Or in SYS_EXPORT_VIEWS.LINKED_VIEWS:**
```json
[{"EntityKey": "T_UNITS"}, {"EntityKey": "T_RATES", "ViewKey": "USD_ONLY"}]
```

### Result

```
Workbook:
├── [أسعار 2021]       ← main entity
├── [Units]             ← linked entity 1
└── [Currency Rates]    ← linked entity 2
```

### Calling with Linked

```csharp
export.RenderToSheet("T_GARB_BOQ", viewKey: "GARB_2021", includeLinked: true);
```

---

## 9. Footer

Text displayed below the data table.

### Configuration

**Entity-level** (SYS_DEFINITIONS.EXPORT_CONFIG):
```json
{"FooterText": "Source: GARB 2024 | Valid until Dec 2026", "FooterStyle": "Source"}
```

**View-level** (SYS_EXPORT_VIEWS.FOOTER_TEXT) — overrides entity:
```
المصدر: الهيئة العامة للطرق والكباري 2021
```

### Footer Styles

| Style | Appearance |
|-------|-----------|
| `Note` | Gray italic, size 9 |
| `Source` | Small gray text, size 8 |
| `Warning` | Bold orange |
| `Marketing` | Bold teal (#006699) |

```
Data rows...
Row 450  │ ...

          ← one blank row

Source: GARB 2024 | Valid until Dec 2026    ← footer (gray, size 8)
```

---

## 10. Presets Quick Reference

### Column Presets (ColumnUxConfig)

| Preset | Width | Format | Align | HeaderColor |
|--------|-------|--------|-------|-------------|
| `COL_PRICE` | 15 | #,##0.00 | Right | #4472C4 |
| `COL_CODE` | 12 | @ | Left | #70AD47 |
| `COL_DATE` | 12 | dd/MM/yyyy | Center | #ED7D31 |
| `COL_BOOL` | 8 | @ | Center | #FFC000 |
| `COL_NAME` | 25 | @ | Left | — |
| `COL_QTY` | 10 | #,##0 | Right | — |
| `COL_PERCENTAGE` | 10 | 0.00% | Right | — |

### Table Presets (TableUxConfig)

| Preset | TabColor | Direction | FreezePanes | ZoomLevel |
|--------|----------|-----------|-------------|-----------|
| `SHEET_COST` | #4472C4 | RTL | B2 | 85 |
| `SHEET_REF` | #70AD47 | LTR | — | 100 |
| `SHEET_SYSTEM` | #808080 | LTR | — | 100 |

### Logic Presets (ColumnLogicConfig)

| Preset | Min | Max |
|--------|-----|-----|
| `LOGIC_POSITIVE` | 0 | 999999999 |
| `LOGIC_PERCENTAGE` | 0 | 100 |

### Mapping Presets (MapProcessConfig)

| Preset | NullStrategy | DefaultValue | ErrorStrategy |
|--------|-------------|-------------|--------------|
| `MAP_DECIMAL` | UseDefault | 0 | Skip |
| `MAP_TEXT` | Skip | — | Skip |

---

## 11. Data Entry Cheat Sheet

### SYS_DEFINITIONS — What to Fill

| Column | What to Write | Example |
|--------|-------------|---------|
| ENTITY_KEY | Unique table ID (UPPER_SNAKE) | `T_DIESEL_PRICES` |
| DISPLAY_NAME | Human name (any language) | `أسعار السولار` |
| ENTITY_TYPE | COST / REF / PERF / ... | `COST` |
| LICENSE_TIER | Free / Standard / Premium | `Free` |
| IS_ACTIVE | true / false | `true` |
| IS_VISIBLE | true / false | `true` |
| UX_CONFIG | JSON or preset | `{"$preset":"SHEET_COST"}` |
| SYS_CONFIG | JSON or preset | `{"AllowEdit": false}` |
| EXPORT_CONFIG | JSON | `{"FooterText":"..."}` |

### SYS_SCHEMA_RULES — What to Fill

| Column | What to Write | Example |
|--------|-------------|---------|
| ENTITY_KEY | Must match SYS_DEFINITIONS | `T_DIESEL_PRICES` |
| ATTRIBUTE_KEY | Column ID (UPPER_SNAKE) | `PRICE_PER_LITER` |
| DISPLAY_HEADER | Column header text | `سعر اللتر` |
| DATA_TYPE | TEXT / DECIMAL / INT / ... | `DECIMAL` |
| ORDINAL_POS | Sort order (use gaps) | `30` |
| IS_PK | true for primary key column | `false` |
| IS_VISIBLE | true / false | `true` |
| UX_CONFIG | JSON or preset | `{"$preset":"COL_PRICE"}` |
| LOGIC_CONFIG | JSON or preset | `{"Min":0,"Max":100}` |

### Common UX_CONFIG Patterns

```
Price column:     {"$preset": "COL_PRICE"}
Code column:      {"$preset": "COL_CODE"}
Date column:      {"$preset": "COL_DATE"}
Custom width:     {"Width": 25}
Custom color:     {"HeaderColor": "#FF6600"}
Arabic text:      {"Width": 30, "Align": "Right", "WrapText": true}
Percentage:       {"Format": "0.0%", "Align": "Center"}
Currency:         {"Format": "#,##0.00 \"SAR\"", "Align": "Right"}
```

### Common LOGIC_CONFIG Patterns

```
Positive only:    {"Min": 0}
Percentage:       {"Min": 0, "Max": 100}
Status dropdown:  {"ListSource": "Static", "ListItems": "Active,Inactive", "ListStrict": true}
Unit dropdown:    {"ListSource": "Distinct"}
With default:     {"Min": 0, "DefaultVal": "0"}
```

---

## 12. Developer Examples

### Example 1: Simple Export Button

```csharp
private void btnExport_Click(object sender, RibbonControlEventArgs e)
{
    var export = AddinServices.Get<ExportService>();
    export.RenderToSheet("T_MATERIAL_PRICES");
}
```

### Example 2: Export with View Selection

```csharp
private void mnuExport_ItemsLoading(object sender, RibbonControlEventArgs e)
{
    RibbonContentBuilder.Fill(
        (RibbonMenu)sender,
        AddinServices.Get<IMetadataRegistry>(),
        AddinServices.Get<LocalDbManager>(),
        tag => {
            var export = AddinServices.Get<ExportService>();
            int sep = tag.IndexOf('|');
            if (sep > 0)
                export.RenderToSheet(tag.Substring(0, sep), viewKey: tag.Substring(sep + 1));
            else
                export.RenderToSheet(tag);
        },
        EntityFilter.WithViews);
}
```

### Example 3: Export CostEngine Results

```csharp
var results = costEngine.Calculate(boqItems);
var export = AddinServices.Get<ExportService>();

// Use T_COST_OUTPUT metadata for formatting, but render calculated data
export.RenderToSheet("T_COST_OUTPUT", results);
```

### Example 4: Export to Specific Sheet

```csharp
// Render to the active sheet (replaces content)
var sheet = Globals.ThisAddIn.Application.ActiveSheet as Worksheet;
var export = AddinServices.Get<ExportService>();
export.RenderToSheet("T_EXCHANGE_RATES", sheet);
```

### Example 5: Full Export with Everything

```csharp
var export = AddinServices.Get<ExportService>();
export.RenderToSheet(
    entityKey: "T_GARB_BOQ",
    viewKey: "GARB_2021",
    includeLinked: true);  // opens T_UNITS + T_RATES alongside
```

---

## 13. Troubleshooting

### Sheet is empty
- **Check:** Is the entity synced? Run sync first.
- **Check:** `IS_ACTIVE = true` in SYS_DEFINITIONS
- **Check:** SQLite table has data: `SELECT COUNT(*) FROM [T_ENTITY_KEY]`

### No columns appear
- **Check:** `IS_VISIBLE = true` in SYS_SCHEMA_RULES
- **Check:** `IS_VIRTUAL = false` (virtual columns are never exported)
- **Check:** User's license tier can see the columns

### Header colors are wrong (black/no color)
- **Cause:** HeaderColor override applied before ListObject
- **Fix:** ExportService applies HeaderColor AFTER creating the table (fixed in latest version)

### Dropdown not showing
- **Check:** `LOGIC_CONFIG` has `ListSource` set to `"Static"` or `"Distinct"`
- **Check:** For Static: `ListItems` is not empty
- **Check:** For Distinct: column has actual data (not all null)
- **Check:** Column `IsLogicResolved` = true (LOGIC_CONFIG_RAW is valid JSON)

### Protection blocks everything
- **Check:** `AllowEdit` in SYS_CONFIG should be `false` (not missing)
- **Note:** Sort and filter always work even when protected
- **Note:** VBA access works (`UserInterfaceOnly = true`)

### FreezePanes not working
- **Check:** `FreezePanes` value is a valid cell address: `"B2"`, `"A2"`, `"C3"`
- **Note:** Must be set in UX_CONFIG, not SYS_CONFIG
- **Note:** Zoom changes can reset freeze — that's why it's applied last

### ExportView shows wrong columns
- **Check:** `COLUMNS` in SYS_EXPORT_VIEWS matches ATTRIBUTE_KEYs exactly (case-insensitive)
- **Check:** `IS_ACTIVE = true` on the view
- **Check:** Empty COLUMNS field = show all columns

### Wrong sort order
- **Table columns:** Set `ORDINAL_POS` in SYS_SCHEMA_RULES (lower = leftmost)
- **View columns:** Column order follows ORDINAL_POS, filtered by COLUMNS list

### Preset not applying
- **Check:** JSON format: `{"$preset": "COL_PRICE"}` (note the `$`)
- **Check:** PRESET_KEY exists in SYS_CONFIG_PRESETS
- **Check:** PROP_KEY matches the exact C# property name (case-insensitive)
- **Check:** TARGET_BAG matches: `UX_CONFIG` / `SYS_CONFIG` / `LOGIC_CONFIG`

### Header colors are wrong (black/no color)
- **Cause:** ClearSheet sets explicit formatting after Clear()
- **Fix:** ClearSheet should only call sheet.Cells.Clear() — 
  no Interior.ColorIndex or Font.Color after it.
  Clear() already resets everything.

---

## Property Map — Complete Overview

```
SYS_DEFINITIONS (Table Level)
├── UX_CONFIG
│   ├── TabColor .............. "#4472C4"
│   ├── Direction ............. "RTL" | "LTR"
│   ├── FreezePanes ........... "B2"
│   ├── ZoomLevel ............. 85
│   └── ShowGridlines ......... true | false
├── SYS_CONFIG
│   ├── AllowEdit ............. true | false
│   └── ExportMode ............ (future)
├── EXPORT_CONFIG
│   ├── FooterText ............ "Source: ..."
│   ├── FooterStyle ........... "Note" | "Source" | "Warning" | "Marketing"
│   └── LinkedEntities[] ...... [{"EntityKey":"...", "ViewKey":"..."}]
└── RIBBON_CONFIG
    ├── Label, ScreenTip, SuperTip, Icon
    ├── Group, Order
    └── IsVisible, IsEnabled

SYS_SCHEMA_RULES (Column Level)
├── UX_CONFIG
│   ├── Width ................. 15
│   ├── Format ................ "#,##0.00"
│   ├── Align ................. "Left" | "Center" | "Right"
│   ├── HeaderColor ........... "#4472C4"
│   └── WrapText .............. true | false
└── LOGIC_CONFIG
    ├── Min ................... 0
    ├── Max ................... 999999
    ├── Formula ............... "PRICE * QTY"
    ├── LookupRef ............. "REF_UNITS.CODE" (future)
    ├── DefaultVal ............ "0"
    ├── ListSource ............ "Static" | "Distinct"
    ├── ListItems ............. "A,B,C"
    └── ListStrict ............ true | false

SYS_EXPORT_VIEWS (View Level)
├── COLUMNS ................... "COL1,COL2,COL3"
├── ALIASES ................... {"COL1": "Display Name"}
├── WHERE_FILTER .............. "PRICE > 0"
├── SORT_BY ................... "NAME ASC"
├── FOOTER_TEXT ............... overrides entity footer
├── GROUP_NAME ................ sub-menu grouping
├── SORT_ORDER ................ order within group
└── LINKED_VIEWS[] ........... [{"EntityKey":"..."}]
```