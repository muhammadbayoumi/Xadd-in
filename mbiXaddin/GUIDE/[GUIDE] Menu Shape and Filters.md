# Menu Shape and Filters

How a data-driven ribbon menu is **drawn**, and how a reader can **switch part of it off**.

Everything here is authored in the sheets. No code change, no release.

---

## The two things you can set

| What | Where | Answers |
|---|---|---|
| `MENU_LAYOUT` | `SYS_RIBBON_CONTROLS`, on the row that supplies the menu's content | How the rows are **arranged** |
| `SEMANTIC_ROLE = MENU_FACET` | `SYS_SCHEMA_RULES`, on a column of the table | Which rows the reader can **switch off** |

They are independent. A menu can have either, both, or neither.

---

## 1 · MENU_LAYOUT — the arrangement

Type **one word** in the cell. Case and spacing do not matter.

| Structure | Regular | Large (32px) |
|---|---|---|
| Folders you click into | `Nested` *(default)* | `NestedLarge` |
| One list, titled separators carrying the full path | `Grouped` | `GroupedLarge` |
| One list, grouping dropped entirely | `Flat` | `FlatLarge` |

A **blank cell means `Nested`** — exactly what the add-in did before this column existed.

`Tiles` still works. It is the old spelling of `GroupedLarge`, from before size became its own axis.

### What each looks like

Using a library grouped `Structural ▸ EN 1992 ▸ file.pdf`:

**Nested** — two clicks before a file:

```
Structural       ▸
Geotechnical     ▸
```

**Grouped** — one list; you read the depth instead of clicking it:

```
──── Structural ▸ EN 1992 ────
   EN 1992-1-1.pdf
   EN 1992-1-2.pdf
──── Structural ▸ EN 1993 ────
   EN 1993-1-1.pdf
```

**Flat** — no headers at all:

```
   EN 1992-1-1.pdf
   EN 1992-1-2.pdf
   EN 1993-1-1.pdf
```

Use `Flat` only when the file names already say what the groups would. Otherwise `Grouped`.

### Three rules worth knowing before you fill a cell

**A layout folds levels — it does not create them.** If the table has no grouping columns, all six values
draw the identical menu. The add-in says so in the log rather than leaving you guessing.

**Levels come from tagged columns, not from this cell.**

| Menu type | Tag | One column gives you |
|---|---|---|
| Library (`ACTION_CLASS=Library`) | `MENU_GROUP` | **two** levels — groups, then the files |
| Export tree (`ACTION_CLASS=ExportTree`) | `EXPORT_GROUP` | **one** level — every value is directly clickable |
| View list (`ACTION_CLASS=ViewList`) | *(none — `GROUP_NAME` in `SYS_EXPORT_VIEWS`)* | **one** level, at most |
| Authored menu (`ACTION_CLASS=Menu`) | *(none — you build it with `PARENT_KEY`)* | one level per nested `Menu` row |

An export tree therefore needs a **second** `EXPORT_GROUP` column before any layout shows a difference.

**Large on a top-level menu applies at startup.** Office fixes the tile size when it loads the ribbon and
never re-reads it. The add-in reads your cell at the earliest possible moment and applies it then, so:

> Change a **size** → sync → **restart Excel**.
> Change a **structure** → sync → **reopen the menu**.

A sub-menu the add-in builds itself is not fixed, so `*Large` applies there immediately.

### Which row carries the cell

The row that supplies the menu's **content**:

- a control whose only top-level row is `Library` / `ExportTree` / `Menu` → that row governs the whole menu
- several top-level rows → each is wrapped in its own folder, and each row governs its own folder
- an `Export` / `Download` row → a single button. It has no list, so the cell does nothing, and the log
  names the row.

---

## 2 · MENU_FACET — letting the reader switch values off

Tag a column in `SYS_SCHEMA_RULES` with `SEMANTIC_ROLE = MENU_FACET`. That is the whole switch.

The menu then opens with a tick row per value, each carrying its count:

```
Showing 50 of 63 — tick everything to see them all
☑ CURRENT (50)
☑ SUPERSEDED (13)
────────────────────────
  … the documents …
```

Untick one and its rows are gone from the list. **Reopen the menu to see the effect** — clicking any item
closes an Office menu, and the content is rebuilt on the next open.

Works under **every** layout and both sizes. `MENU_LAYOUT` does not change.

### Tag a level or a facet? The test that decides

A **level** answers *where a row lives*. A **facet** answers *what it is*. A row has exactly one of the
first and any number of the second.

If one value of a grouping column keeps appearing under many different parents, it is a facet wearing a
level's clothes. In the Eurocode library, `Superseded drafts` spans **eight** different top-level groups
while every other value sits under exactly one — the signature. The `Status` column says the same thing
cleanly, so `Status` is the facet and `UISubGroup` stays a level.

### What it will and will not do

- **A row with no value for the facet is never hidden.** You cannot switch off a claim a row does not make.
- **A single-valued column draws no switch.** Off would empty the menu, on would change nothing.
- **Counts do not move when a value is hidden.** `SUPERSEDED (13)` still reads 13 while it is off.
- **Two facet columns are two questions.** A row must clear both to show.
- **Filters are cleared by a data sync**, and by closing Excel. They are never saved.

### The honest caveat

This is the only thing in the ribbon that can make a document **disappear** from a menu — one that exists,
is licensed, and downloads fine. Three things keep that visible:

1. `Showing 50 of 63` is drawn **first**, above the switches, before anything it qualifies.
2. The unticked box sits at the top of the menu — a visible, clickable explanation.
3. Closing Excel restores everything, without the reader needing to know this feature exists.

If anyone ever asks *"where did that file go?"*, the developer log answers at **INFO** level:

```
[INFO] [RibbonCtrl] Facet 'Status=SUPERSEDED' on 'mnuEurocode' is now HIDDEN.
                    1 value(s) hidden in this session; restarting Excel clears them all.
```

---

## 3 · `ACTION_CLASS = ViewList` — one row instead of one row per view

Set `ACTION_CLASS = ViewList` and `ACTION_TAG = ENTITY_KEY`. The menu is then built from that entity's
**`SYS_EXPORT_VIEWS` rows** — one item per view. Clicking one exports it.

That is the whole configuration. **One ribbon row replaces a container plus one button per view.**

| Entity | Views | Hand-written ribbon rows it replaces |
|---|---|---|
| `T_EG_GARB_BOQ` | 17 | 18 |
| `T_SIKAEGSHOP` | 14 | 15 |

Each item takes its `LABEL`, `SCREEN_TIP`, `SUPER_TIP` and `ICON` from the view row itself, ordered by
`SORT_ORDER` then label. `IS_ACTIVE = 0` removes a view from the menu entirely — a retired view is not
something the user can switch back on, so it is absent rather than greyed.

### ViewList or ExportTree?

| | Items come from |
|---|---|
| `ExportTree` | **The data** — one per distinct value of an `EXPORT_GROUP` column. New category in the source → new item, automatically. |
| `ViewList` | **Your decision** — one per view row, with the label, icon, columns and filter you chose. |

Neither can be written as the other. A tree cannot know a view's chosen columns; a view list cannot
invent a category nobody wrote down.

An export tree's items take their images from the row's `CONTROL_CONFIG` cell: `ItemIcon` on each
value, `AllIcon` on each item that exports a whole group or the whole table, for example
`{"ItemIcon":"TableExcelSpreadsheetInsert","AllIcon":"MicrosoftExcel"}`. Each takes what `ICON` takes.
An empty key leaves its items without an image.

### Grouping a view list

`GROUP_NAME` in `SYS_EXPORT_VIEWS` is the single grouping level, and `MENU_LAYOUT` decides what happens
to it:

| `MENU_LAYOUT` | Result |
|---|---|
| `Nested` | one folder per `GROUP_NAME` |
| `Grouped` | one titled separator per `GROUP_NAME`, all in one list |
| `Flat` | `GROUP_NAME` ignored entirely — one plain list |

`GROUP_NAME` is **empty on every view today**, so all layouts currently draw the same list. The log says
so rather than leaving you to conclude the cell is broken.

**Fill it on all your views, or on none.** A partly-grouped list has to put the ungrouped ones somewhere,
and every option misleads: they are placed last and together, and the log warns you — because the menu
reads perfectly well either way, so nothing else would tell you.

### Running it beside the rows it replaces

A `ViewList` leaf fires exactly what a hand-written per-view button fires — `Export` with
`ENTITY_KEY|VIEW_KEY`. The items move; what a click does does not. So you can point one new control at
an entity, compare it against the existing buttons, and delete the old rows only once you are satisfied.

---

## Reading the log when something looks wrong

Every menu build records what it **drew**, not just what it decided:

```
Library 'T_EUROCODE_LIB': layout=Flat, tree depth=3, top-level nodes=10, groups=yes
  → drew 64 items: 0 sub-menus, 0 separators, 64 buttons.
```

- `sub-menus=0` **is** the definition of a flattened render.
- `tree depth=1` means there was nothing to fold — the cell is fine, the data has one level.
- When a size was applied at startup:
  `[INFO] [RibbonStartup] Tiles applied at startup to mnuEurocode (read in 148 ms).`
  Missing that line while a cell says `*Large`? The value has not reached the database yet — sync, then
  restart.

---

## A library menu's name and footer (#707)

The row that fills a menu (its sole top-level Library row) also names it and writes its footer. Each book
(a top-level folder: the first `MENU_GROUP` column) writes its own latest edition at its foot:

| Cell | Where | What it does |
|---|---|---|
| `LABEL` | the row | The menu button's name. Blank: the view's `LABEL` (`SYS_EXPORT_VIEWS`, `ACTION_TAG`'s second half); blank too: the name typed in the Designer |
| `CONTROL_CONFIG` | the row | JSON. `{"Source":"…"}` draws a grey line under the count: `Source: …`. Empty on rows that need nothing; an unknown key is reported in the ETL console, not fatal |
| `SEMANTIC_ROLE = MENU_LATEST_EDITION`, `MENU_LATEST_YEAR` | `SYS_SCHEMA_RULES`, the library table's two columns (CodeLibrary's `LatestEdition`, `LatestYear`) | The book's sub-menu ends with a separator and a grey line: `Latest edition: <name> (<year>)`. The book takes the row with the newest year |
| `SEMANTIC_ROLE = MENU_EDITION_YEAR` | `SYS_SCHEMA_RULES`, the table's year column | The newest year among the book's rows. When the book's latest year is newer, its line ends ` · not in this library` |

A book with nothing written gets no line. With no `MENU_EDITION_YEAR` column the line is never marked. The
book line is drawn in the Nested shape only: Grouped, Tiles and Flat have no book sub-menu.

---

## Rollout rule

**Ship the reader first, fill the cell second.** A value the installed build does not recognise is dropped,
and for `SEMANTIC_ROLE` it takes the whole column rule with it. Do not tag `MENU_FACET` on the live sheet
until the build carrying it has reached everyone. The same holds for `MENU_EDITION_YEAR`,
`MENU_LATEST_EDITION`, `MENU_LATEST_YEAR` and the `CONTROL_CONFIG` column.
