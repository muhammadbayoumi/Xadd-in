# Design: StationX phase 1

Status: COMPLETE (2026-12-03). Written section by section in one run; sections 1 to 9 were revised once the shell
design's sections 6, 7, 18 and 19 appeared (see the progress log).

Scope: the detailed design of StationX phase 1 (bridge geometry), the first module of Xadd-in's module system: the data
model in the workbook, the data flow, the calculation core, the checks, the results, LandXML, the tests, the delivery
plan, and the owner's decisions found while designing. Interface work stops at stage 1 (intake) of the
design-the-experience skill, because Xadd-in has no design profile yet.

Conventions: code is cited as path:line at Xadd-in commit b3a4b11 (C:/Users/Muham/Desktop/mbi/Xadd-in). Web sources are
cited by URL and section. Anything not verified is marked (unverified); anything reasoned rather than read is marked
(inference). Every effort figure is an estimate. Binding inputs: the owner's 15 rulings
(docs/stationx/STATIONX-DECISIONS.md, cited here as R1 to R15) and the owner's standing rules.

## Progress log

- 2026-12-03: skeleton created; reading inputs.
- 2026-12-03: inputs read: the decisions file; facts-excel.md (complete); facts-geometry.md (complete) and the 10
  vector files; the concept page (template.html, data.json); design-shell.md (sections 0-2, in progress) and
  design-module-system.md (sections 0-1, in progress); facts-ui-build.md (sections 0, 5, 6); facts-host.md (summary,
  6.2-6.4); harness-study.md (10, 11); the design-the-experience skill; Supabase's copywriting guide at the pin.
  Code re-checked at b3a4b11 (Repository toggle, WorksheetRenderer, ExportNaming, HashUtility, Validation,
  CommandDialogCopy). Open PRs listed with gh: #99 adds Xadd-in's design profile. Web sources fetched (section 13).
- Sections are appended below in order; each heading appears only when its section is complete.
- 2026-12-03: sections 1 to 4 written. Next: 5 checks, 6 results, 7 LandXML, 8 tests, 9 plan, 10 intake,
  11 decisions, 12 risks, 13 sources, then 0 summary.
- 2026-12-03: sections 5 to 9 written. Next: 10 intake, 11 decisions, 12 risks, 13 sources, then 0 summary.
- 2026-12-03: design-shell.md reached its sections 6, 7, 18 and 19 meanwhile. Sections 1.2, 2.4, 2.7, 3, 4.2,
  4.3.12, 5.1, 6.3, 8 and 9 were revised to build on its editing infrastructure (requests SR-a to SR-l to the shell;
  the busy, read-only and undo questions left to its D-S3 to D-S5). Section 10 written. Next: 11, 12, 13, 0.
- 2026-12-03: sections 11, 12, 13 and 0 written; rule ids, decision ids and requests cross-checked by script;
  status set to COMPLETE.

## Contents

0. Summary
1. Inputs, boundaries and assumptions
2. The data model in the workbook
3. The data flow
4. mbi.stationx.core
5. The checks catalogue
6. Results: the Report and Points sheets
7. LandXML
8. Tests
9. The delivery plan
10. Interface intake (stage 1 of design-the-experience)
11. The owner's decisions
12. Risks and spike questions
13. Sources

## 0. Summary

**What StationX phase 1 is.** A module of Xadd-in for bridge geometry: a road axis of straights, arcs and clothoids
carrying the stations and a profile of symmetric, unsymmetric and circular vertical curves; a bridge axis as a
secondary axis at a constant or varying offset; crossfall and surfacing by station; sections as points in loops or
from templates; placements and supports by road station; the level comparison as information; the Report and Points
sheets. Inputs live in the user's workbook, edited in one StationX window built on the mbi.platform shell.

**The data model (2).** Eight Excel tables, `StationX_Project` (settings, the alignment's start, the table layout
version), `StationX_Alignment`, `StationX_Offsets`, `StationX_Profile`, `StationX_RoadSurface`,
`StationX_SectionPoints`, `StationX_SectionTemplates` and `StationX_Placements`, each column with its unit, type,
blank meaning and rule. Inputs only, no derived values; order from keys or a "No." column, never from row position,
so a sort changes nothing; sides as words beside signed offsets (R13). Everything that matters is visible: no hidden
store carries data, the layout version sits in a cell, and a renamed table is found again by its headers. One schema
in code, version 1; older files are read through in-memory migrations and upgraded by one confirmed, idempotent
action; newer files open read-only. Where the tables sit (one sheet per table, recommended, or one sheet) is D1.

**The flow (3).** The shell reads, writes at once, notices manual edits and undoes the window's own edits
(`design-shell.md` 7); StationX supplies the schemas, the rules, the fixes and the result writer. Every accepted
change, from the window or the sheet, is re-read, checked and calculated off Excel's thread; there is no Calculate
step. Nothing is written on open. Writing the results is explicit, keeps the sheets and their tables (so references
into them survive), and never activates a sheet. Busy edits, files that cannot keep a write and Excel's lost undo
history are the shell's decisions D-S3 to D-S5; twelve requests to the shell (SR-a to SR-l) cover what StationX needs
beyond its current contracts, among them keys of several columns, fixes that are not cell edits and a fingerprint
from the exact bits of each number.

**The core (4).** `mbi.stationx.core`, BCL only, C# 7.3, targeting `net48` and `net8.0`: pure, invariant,
immutable, no extrapolation, data problems as issues. Doubles in a local frame; clothoids by the chained local
series; exact circles; a safeguarded inverse; signatures for every module, from `HorizontalAlignment` to
`ProjectCalculator`. An availability graph makes ruling 4 exact: an Error blocks only its outputs, so levels still
compute when the road axis is broken, and R13's conflict on SEC06 blocks that section's points and nothing else.

**Checks and results (5, 6).** 81 rules in 13 families, each with what it reads, its severity, what an Error blocks,
its fix control and draft wording: S-01 is the side-against-offset Error; L-01, a level that differs from the
drawing, is Info and never an error. The Report and Points sheets carry a stamp (time as ISO 8601 text, input and
output fingerprints, versions), are rewritten whole, and print one page wide with the calculation time as literal
text.

**LandXML (7)** is D2: recommended, the reader first (R15's tests need it) and the import of the road axis and profile
as the last piece of phase 1; clothoids only, metres only, no station equations, every printed coordinate a check.

**Tests (8)** are written first: the 105 vector cases on `net8.0`, `net48` x64 and `net48` x86; the two bridges
typed as golden projects; 13 properties; every edge case the task names; golden Report and Points grids; a budget
test; the Excel layer by a written test script.

**The plan (9).** Nine pieces: core geometry, sections and templates, the project model, the LandXML reader, StationX
in the workbook, the window, the drawings, the LandXML import and release readiness: 43 to 64.5 working days with
D2 A (estimate), after the prerequisites owned elsewhere (the design profile in PR #99, the gallery, the Excel spike,
the module system's first piece, the shell, the workbook layer). Interface pieces pass design-the-experience's stages
first; this study stops at stage 1 (10).

**Owner decisions (11):** D1 where the tables sit; D2 LandXML in phase 1; D3 the offset sign and D4 the
level-difference sign (carried from `facts-geometry.md`); D5 the first templates; D6 R13's rule for the bridge axis's
offset; D7 loose point sets in sections; D8 one project per workbook. Largest risk (12): whether a plain read clears
Excel's undo list, which the spike must answer before R2's "re-read at once" is built.

## 1. Inputs, boundaries and assumptions

### 1.1 What binds this design

| Source | What it fixes here | Where |
|---|---|---|
| R1 inputs in the workbook | every input lives in StationX tables inside the user's workbook; mailing the file mails the project; it reads without the tool | 2 |
| R2 the window is the editor, the tables are the single truth | no private copy; each window edit written to its table at once; re-read at once when a table changes while the window is open; manual edits through the same checks; sheets not locked; the window's undo for its edits, Excel's for manual ones | 2, 3 |
| R3 results | StationX-owned sheets written as values with a calculation stamp and an input fingerprint, rewritten whole on Write, also shown in the window | 3.6, 6 |
| R4 data errors | calculate what can be calculated; an Error blocks only the results it feeds; every finding carries the control that fixes it | 4.4, 5 |
| R5 from scratch | no importer, no legacy layout, no parity goal, no findings about old data | 2.10 |
| R6 Check Clearance | not in phase 1 | 9 (out of scope) |
| R7 sample bridges | test examples only, typed into StationX's own tables; never a layout; never shipped | 2.10, 8 |
| R8 main axis | the road alignment carries stations and profile; the bridge axis is a secondary axis at a constant or varying offset; supports placed by road stations | 2.3, 4 |
| R9, R10 elements and curves | straight, arc, clothoid; symmetric parabola, unsymmetric parabola, circular arc, all in phase 1 | 2.3, 4 |
| R11 sections | points in ordered loops (an outer loop and voids) and parametric templates that generate them; new templates without changing the core; which templates first is decided with that piece | 2.3, 4.3.6, 11 (D5) |
| R12 crossfall | values at stations, linear between; one slope or two slopes about a crown | 2.3, 4.3.4 |
| R13 side of a point | both the side and the signed offset kept; a disagreement is an Error that stops that section and everything depending on it | 2.3, 5 (S-01) |
| R14 level comparison | information, never pass or fail: the designer's height, the height from current levels, their difference | 4.3.8, 5 (L-01), 6 |
| R15 clothoid tests | published examples first, then the owner's Civil 3D LandXML export with a coordinate table | 7, 8 |
| Defaults (decisions file) | side judged looking toward increasing stations; support direction computed, an explicit skew when needed; "matches the drawing" tolerance one project setting, default 0.030 m, "differs" never "fail"; coordinate system a text setting | 2.3, 5 |
| Owner, 2026-12-01 | the module system, the hidden Module tab, one modeless window from the mbi.platform shell, GDI+ drawings over one renderer-neutral scene in local double coordinates, design-the-experience for interface work | 1.2, 9, 10 |
| Standing rules | native-first; lowercase assembly and namespace names; generic industry terms (SOFiSTiK in comments and documents only); built from scratch; Supabase at pin 86c813ec, tokens later from Oxygen | throughout |

### 1.2 The two designs written in parallel, and what this design takes from them

`design-module-system.md` and `design-shell.md` were written at the same time as this design. When this section was
revised (2026-12-03, 09:46), the module-system design had its sections 0-2 and the shell design its sections 0-19
(part A, the intake and its decisions). StationX is built on four of their contracts:

| Contract | From | What StationX does with it |
|---|---|---|
| The module entry | `design-module-system.md` 1.3: `IModule.Initialize(IModuleHost)`, `RunEntryAsync(EntryContext, ...)`, `Shutdown()` | StationX's entry type lives in `mbi.stationx.ui`; its one entry command is "open"; it opens one window per workbook (`design-shell.md` decision D-S1, recommended A) |
| The window content | `design-shell.md` 6.1-6.3: `IShellContentFactory`, `IShellContent` (groups, sections, pane tabs, status items, `Tables`, `ValidateAsync`, `OnModelChanged`), `ActionDescriptor`; `design-module-system.md` 1.4 sketches the same seam as `IWindowContent` | StationX supplies its sections, actions, pane tabs, status items, table schemas and validation; the shell owns the window |
| The editing infrastructure | `design-shell.md` 7.1-7.6: `IWorkbookSession`, `ITableStore`, `IEditService`, change detection, undo, the validation pipeline, `FindingSet`, `Finding`, `FixCommand`; `design-module-system.md` 1.5 sketches the same seam as `IWorkbookGateway` | the shell reads, writes, detects and undoes; StationX supplies the schemas (section 2), the rules (sections 4-5) and the fixes. Section 3 says which step is whose |
| The host services | `design-module-system.md` 1.5 (log, settings per Windows user and never project data, access, dialogs, UI dispatcher, background runner, theme, shutdown token); `design-shell.md` 6.1 (`IContentHasher` through `HashUtility`) | used as given |

Where this design needs more than those contracts give, it says so as a **request to the shell design** (SR-a to SR-l
below). None is an owner decision, and none changes a shell decision:

| Id | Request | Why StationX needs it |
|---|---|---|
| SR-a | Row keys of several columns: `TableSchema` has one `KeyHeader` | `StationX_Offsets` is keyed by (Axis, Station), `StationX_SectionPoints` by (Section, Loop, No.), `StationX_SectionTemplates` by (Section, Parameter) (2.6) |
| SR-b | Number formats, the sheet's title lines, and a sheet per table in `EnsureTables(schemas, sheetName)` | formats are set once at creation (`design-shell.md` 7.1); the layout is owner decision D1, whose recommended option puts each table on its own sheet |
| SR-c | `FixCommand` forms besides building an `EditBatch`: an action (rename or restore a table, finish creating a project, upgrade the tables, unprotect a sheet) and a navigation (go to a field) | many StationX fixes are not cell edits (5.3) |
| SR-d | A module's value check returns a rule id with its message | so the shell's stage-1 finding and the core's issue for the same cell are one finding with one key, not two (3.4, 5.1) |
| SR-e | The write proof also compares the edited cells' current values with the snapshot | a manual edit to the same cell inside the debounce period would otherwise be overwritten without notice (3.4) |
| SR-f | The fingerprint from the exact IEEE 754 bit pattern of each number instead of G17 text | no formatting at all, so no dependence on culture or runtime, while still meeting `facts-excel.md` 2.4 (4.2) |
| SR-g | The table locator tries the header signature after the name and the marker | the marker (`ListObject.Comment`) is removed by the Document Inspector (`facts-excel.md` 4.5); the headers are not, and they turn "choose the table" into one obvious fix (2.4) |
| SR-h | Physical layout steps for a schema version: add a column with a default, rename a header | the migration rule (2.8) |
| SR-i | Replacing a table's whole body in one block | the LandXML import (7.4) |
| SR-j | Result-sheet helpers: find a sheet by name and stamp, resize a table and overwrite its body, page setup, read the values back, never activate or select | the result sheets (section 6; `design-shell.md` 7.7 leaves the writer to the module "through host helpers") |
| SR-k | `design-shell.md` 6.5 lists a primary "Calculate" action from the concept page | this design calculates after every accepted change (3.5); whether any refresh action remains is for StationX's interface stages |
| SR-l | `TableSnapshot` says whether any body cell holds a formula | C-05: a formula's value can be stale in manual calculation, and its recalculation raises no `Change` (`facts-excel.md` 3.7) |

One boundary differs from `design-shell.md` 2.2, which puts "table schemas; the mapping from table snapshots to core
inputs" in `mbi.stationx.ui`. This design puts StationX's schema (as data) and the parser in `mbi.stationx.core`
(4.3.10), because both are pure and decide correctness (the side-against-offset rule, units, signs, blanks), so they
belong where the `net8.0` and `net48` test runs reach them without WinForms (`facts-ui-build.md` 5.4, 6.1), and
because the schema is a contract with every saved file, versioned with the calculation rather than with the screens.
`mbi.stationx.ui` maps the core's schema to the shell's `TableSchema` and `ColumnSpec`, the shell's `TableSnapshot`
to the core's plain grid, and the core's issues to `Finding`s with their words and fixes.

### 1.3 What lives where

| Assembly | StationX holds there | Never there |
|---|---|---|
| `mbi.stationx.core` (BCL only; `net48` and `net8.0`, 9.3) | the model; geometry; sections and templates; level comparison; the schema v1 and its migrations; the snapshot parser; the checks; the availability graph; the LandXML reader | Excel, WinForms, `mbi.platform`, file or clock access, culture-dependent formatting |
| `mbi.stationx.ui` (`net48`, C# 7.3; references `mbi.platform` and the core) | the `IModule` entry; the `IShellContent` (sections, pane tabs, actions, status items); the schema and snapshot mapping to the shell's types; `ValidateAsync` calling the core; core issues mapped to `Finding`s with words and fixes; the derived results per window (3.2); scene building for the drawings; the result-sheet writer | COM calls (they go through the shell's session and the host's helpers) |
| `mbiXaddin` (host) | the Excel implementation of the shell's workbook interfaces and the result-sheet helpers, reusing `WorksheetRenderer` and `ComInterop` (`design-shell.md` 2.1, decision D-S7) | StationX rules |
| test projects | the vectors, properties, golden projects (section 8) | shipped data |

### 1.4 Two frames: what the core computes in, and what the user types

The core and every vector use the math frame of `facts-geometry.md` 1.1: plan E, N in metres, computed relative to a
local origin; heading counter-clockwise from +E; curvature and lateral offsets positive to the **left**; crossfall
slopes measured outward from the crown, positive rising away from it; a section's dX positive left at zero skew;
skew counter-clockwise seen from above.

The tables use the frame a reader expects, and one pure class in the core, `TableFrame` (4.3.10), converts in both
directions. Nothing else converts.

| Quantity | In the tables (v1) | In the core | Note |
|---|---|---|---|
| Signed lateral offset (section dX, secondary-axis offset) | positive to the **right**, looking toward increasing stations, beside a Side column (R13) | v = -offset | working assumption: the owner's open question `facts-geometry.md` 10.1 item 1, recommended there; carried as D3 (section 11). If the owner chooses "positive left", only `TableFrame` changes |
| Horizontal radius | unsigned radius in metres plus Turn (Left or Right); blank radius = infinite | κ = +1/R for Left, -1/R for Right, 0 for blank | one Turn per element, as LandXML's single `rot` per element (`facts-geometry.md` 6); a reverse clothoid is typed as two clothoids meeting at an infinite radius |
| Start direction | azimuth in decimal degrees, clockwise from north | φ = π/2 - azimuth | surveyors' convention; facts-geometry 1.1 |
| Crossfall | Left slope and Right slope as fractions shown as percent, each outward from the crown, + rising away (Civil 3D's sign, `facts-geometry.md` 3.1); crown offset signed like every other offset | qL, qR unchanged; crown offset c = -offset | |
| Skew | decimal degrees, + counter-clockwise seen from above, 0 = orthogonal to the road axis | σ in radians | `facts-geometry.md` 4.1 ("our choice"); stated in the line above the Placements table (2.2) |
| Level difference | current minus designer | the same | working assumption: `facts-geometry.md` 10.1 item 2, recommended there; carried as D4 |

## 2. The data model in the workbook

### 2.1 Principles

1. **The tables are the project** (R1, R2). Everything that feeds a result is a cell in a StationX table. There is no
   hidden store (2.7), no file beside the workbook, and the window keeps only what it derives from the last read
   (3.2).
2. **StationX's own model** (R5). Tables follow StationX's concepts (road axis, secondary axis, profile, road
   surface, sections, placements), named in generic industry terms; nothing is shaped after the sample workbooks.
3. **A reader without the tool understands every table.** Plain headers with units, a title and one line above each
   table, sides written as words, choices written as words.
4. **Manual editing is first-class** (R2). Meaning never depends on row position: order comes from keys (a station,
   or a "No." column), so a sort changes nothing; blanks have one defined meaning per column; a column StationX does
   not know is kept and ignored.
5. **Inputs only.** No computed value is stored in an input table (no end stations, no grades, no coordinates of
   supports), so an input table can never contradict itself. Computed values appear in the window and on the result
   sheets.
6. **One schema in code** (2.8), the single source for creating, reading, checking, fingerprinting and documenting
   the tables.

### 2.2 Where the tables sit

R1 says "in StationX tables on a sheet". Three layouts are possible, and Excel's own behaviour separates them:

| Layout | Growth (rows added by the window or by hand) | A filter on one table | Deleting or inserting a whole sheet row | Copy the project to another workbook |
|---|---|---|---|---|
| **A. One sheet per table** | free | hides only its own rows | touches only that table | select the StationX sheets, Move or Copy (one operation) |
| B. All tables on one sheet, side by side | free (nothing below a table) | hides whole sheet rows, so rows of every other table on those rows vanish too (community report: https://techcommunity.microsoft.com/t5/excel/need-help-with-tables-and-filters/m-p/1145610) | removes or splits the cells of every table crossing that row, including tables far off screen (inference from row deletion; spike) | one sheet |
| C. All tables on one sheet, stacked | "This won't work because it would move cells in a table on your worksheet" when an insert would shift part of a wider table below (community report: https://techcommunity.microsoft.com/t5/Excel/Getting-this-message-quot-This-won-t-work-because-it-would-move/m-p/309739) | hides only its own rows | touches only that table | one sheet |

This is owner decision **D1** (section 11). Recommended: **A**, because R2 makes manual edits first-class and the
tables the single truth, and only A lets an ordinary Excel action (a filter, a row deletion) touch nothing but the
table it was made on. Its cost is eight input tabs. Everything else in this design is the same under any layout:
tables are found by name, never by position (2.4), and only the creation step (2.9) and the sheet titles differ.

Under A, each input sheet holds: in A1 a title (for example "StationX · Profile"), in A2 one line saying what the
table holds and its units, the table's header in row 4, panes frozen below row 4 (set once, at creation), filter
buttons on, one tab colour shared by every StationX sheet, and no protection (R2). Titles and lines are draft wording
(section 10).

| Table (Excel table name) | Sheet (draft) | Holds |
|---|---|---|
| `StationX_Project` | StationX Project | project settings, the alignment's start, the table layout version |
| `StationX_Alignment` | StationX Alignment | the alignment's horizontal elements |
| `StationX_Offsets` | StationX Offsets | secondary axes (the bridge axis) as offsets from the road axis by station |
| `StationX_Profile` | StationX Profile | the vertical alignment as PVIs with their curves |
| `StationX_RoadSurface` | StationX Surface | crossfall and surfacing by station |
| `StationX_SectionPoints` | StationX Section points | sections defined by points in loops |
| `StationX_SectionTemplates` | StationX Section templates | sections defined by a template and its values |
| `StationX_Placements` | StationX Placements | where sections are placed, and which placements are supports with their level data |

The result sheets are section 6.

### 2.3 The tables, version 1

Notation: **Req.** "yes" means a blank is an Error (C-02) for the outputs the row feeds; a condition names when it
is required. **Blank** gives the meaning of an empty cell where it has one. Units are SI; a fraction "shown as %" is
stored as a decimal (0.025) under a percent number format, so it reads 2.50 % and keeps full precision. Header text
is the contract (2.8): it is the lookup key, so it is exact. Every header and choice below is draft wording,
subject to the writing guide (section 10); the meaning and the rules are the design.

#### T1 `StationX_Project` (key and value)

Columns: **Setting** (text, the key), **Value** (by setting), **Unit** (written by StationX; information only, never
read). One row per setting:

| Setting | Value | Unit | Req. | Default | Rule |
|---|---|---|---|---|---|
| Project name | text | | no | blank | shown in the window title and on the Report |
| Coordinate system | text | | no | blank | free text for later exports; no transformation (decisions file, defaults) |
| Matching tolerance | number | m | no | 0.030 | 0 < t ≤ 1; otherwise G-01 and the default is used (decisions file, defaults) |
| Alignment name | text | | no | blank | label on the Report and the drawings |
| Alignment start station | number | m | yes | | finite |
| Alignment start E | number | m | yes | | finite |
| Alignment start N | number | m | yes | | finite |
| Alignment start azimuth | number | ° clockwise from north | yes | | finite; normalised to [0, 360) |
| Table layout version | integer | | yes | written by StationX | a version StationX knows (T-05 to T-07) |

Settings are matched by their text, trimmed, ignoring case. An unknown setting is kept (T-04, Info); a setting
written twice is T-03 (Error for what it feeds).

#### T2 `StationX_Alignment`

| Column | Type | Unit | Req. | Blank | Rule |
|---|---|---|---|---|---|
| No. | number | | yes | | unique; elements are taken in ascending No.; gaps and decimals allowed (type 2.5 to insert between 2 and 3) |
| Type | Straight, Arc, Clothoid | | yes | | |
| Length | number | m | yes | | > 0 (a zero-length element is H-03, Error) |
| Start radius | number | m | Arc; Clothoid unless End radius is given | infinite | > 0 |
| End radius | number | m | Clothoid unless Start radius is given | Arc: equal to Start radius; Clothoid: infinite | > 0; an Arc's End radius, when given, equals its Start radius (H-02) |
| Turn | Left, Right | | Arc, Clothoid | none (Straight) | the way the axis turns looking toward increasing stations |

Each element starts where the previous one ends, with its heading (G1 continuity by construction,
`facts-geometry.md` 1.2). Start stations of elements are computed, never stored. A clothoid from radius A to radius
B (both finite, same Turn) is one row; a clothoid through an inflection is two rows meeting at an infinite radius.

#### T3 `StationX_Offsets` (secondary axes)

| Column | Type | Unit | Req. | Blank | Rule |
|---|---|---|---|---|---|
| Axis | text | | yes | | the secondary axis's name (for example "Bridge axis") |
| Station | number | m | yes | | strictly increasing within one axis |
| Side | Left, Right | | yes unless Offset is 0 | agrees with any side when Offset is 0 | must agree with the sign of Offset (A-02), if D6 extends R13 here |
| Offset | number | m | yes | | signed, + right (1.4); never as far as the road axis's centre of curvature (A-05) |

Key: (Axis, Station). One row for an axis means a constant offset along the whole road axis. Several rows mean an
offset linear between their stations (R8), with no extrapolation beyond the first and last (A-04). Smooth
transitions can be added later as a new column with a default, without changing the model (`facts-geometry.md`
1.5).

#### T4 `StationX_Profile`

| Column | Type | Unit | Req. | Blank | Rule |
|---|---|---|---|---|---|
| Station | number | m | yes | | strictly increasing (V-01); the key |
| Elevation | number | m | yes | | |
| Vertical curve | None, Parabola, Unsymmetric parabola, Circular | | no | None | the first and last rows carry None (V-02) |
| Curve length | number | m | Parabola | | > 0, horizontal (`facts-geometry.md` 2.1) |
| Length before PVI | number | m | Unsymmetric parabola | | > 0 |
| Length after PVI | number | m | Unsymmetric parabola | | > 0 |
| Radius | number | m | Circular | | > 0; computed as an exact circle, never replaced by a parabola (`facts-geometry.md` 2.3) |

A curve lies on its own two grade lines: it may end at a neighbouring PVI but never pass it (V-03), and two curves
never overlap (V-04). An interior row with None is an angle point (V-08, Info). Row order is free: the profile is
ordered by station.

#### T5 `StationX_RoadSurface`

| Column | Type | Unit | Req. | Blank | Rule |
|---|---|---|---|---|---|
| Station | number | m | yes | | strictly increasing (X-01); the key |
| Shape | One slope, Two slopes | | yes | | |
| Left slope | fraction shown as % | % | Two slopes; One slope unless Right slope is given | One slope: the negative of Right slope | outward from the crown, + rising away (1.4) |
| Right slope | fraction shown as % | % | Two slopes; One slope unless Left slope is given | One slope: the negative of Left slope | for One slope, when both are given, Right = -Left (X-02) |
| Crown offset | number | m | no | 0: the crown on the road axis | signed, + right; ignored for One slope (X-02 Warning if not blank or 0) |
| Surfacing | number | m | yes | | ≥ 0: the surfacing's thickness over the structure |

All four values are linear in station between consecutive rows (R12); a One slope row next to a Two slopes row
interpolates as two slopes (`facts-geometry.md` 3.1); no extrapolation outside the first and last rows (X-03).
Surfacing sits here because it is a property of the road surface along the stations, like the crossfall; the
structure reference level at a secondary axis is the road surface there minus the surfacing (`facts-geometry.md`
4.2, 5).

#### T6 `StationX_SectionPoints`

| Column | Type | Unit | Req. | Blank | Rule |
|---|---|---|---|---|---|
| Section | text | | yes | | the section's id, referred to by placements |
| Loop | integer ≥ 1 | | yes | | the loops of one section |
| Role | Outer, Void, Point set | | yes | | the same on every row of one loop (S-09); at most one Outer loop per section; a Void needs an Outer. "Point set" is owner decision D7 |
| No. | number | | yes | | unique within (Section, Loop); the order of the points along the loop |
| Name | text | | no | none | a label carried to the Points sheet (for example "B1") |
| Side | Left, Right | | yes unless dX is 0 | agrees with any side when dX is 0 | must agree with the sign of dX (S-01, R13) |
| dX | number | m | yes | | signed, + right (1.4), along the section line, from the secondary axis |
| dY | number | m | yes | | vertical, + up, from the structure reference level at the secondary axis |

Key: (Section, Loop, No.). An Outer or Void loop is closed implicitly (the last point joins the first). The origin
(dX = 0, dY = 0) is the secondary-axis point at the structure reference level, which is how both test bridges define
their points (`facts-geometry.md` 8.1); dY is vertical and dX horizontal (shear, `facts-geometry.md` 4.2-4.3).

#### T7 `StationX_SectionTemplates`

| Column | Type | Unit | Req. | Rule |
|---|---|---|---|---|
| Section | text | | yes | the section's id |
| Template | a template id from the catalogue (4.3.6) | | yes | the same on every row of one section (S-09) |
| Parameter | text | | yes | one of the template's parameter names (S-08) |
| Value | number | the parameter's | yes, unless the template gives a default | inside the parameter's range |
| Unit | text | | written by StationX | information only, never read |

Key: (Section, Parameter). A section id that appears in both T6 and T7 is S-07 (Error): one section, one
definition. Key and value rows let a new template bring new parameters without a new column, so templates are added
without changing the schema or the core (R11).

#### T8 `StationX_Placements`

| Column | Type | Unit | Req. | Blank | Rule |
|---|---|---|---|---|---|
| Name | text | | yes | | unique (P-01); for example A1, P1, S1 |
| Station | number | m | yes | | a road station (R8) |
| Axis | text | | when there is more than one secondary axis | the only secondary axis | a name from T3 (A-06) |
| Skew | number | ° | no | 0 (orthogonal to the road axis) | + counter-clockwise seen from above; \|σ\| < 90° (P-05) |
| Section | text | | no | no points at this placement | a section id from T6 or T7 (P-06) |
| Support | Abutment, Pier | | no | not a support | |
| Connection | Bearings, Monolithic | | supports | | a monolithic support has no bearing height (P-08, Warning) |
| Superstructure depth | number | m | supports | | > 0: from the structure reference level to the underside at the bearing seat, at the secondary axis |
| Bearing height | number | m | supports | | ≥ 0 |
| Founding level | number | m | supports | | the elevation of the foundation's underside |
| Foundation thickness | number | m | supports | | > 0 |
| Height in drawing | number | m | no | no comparison, only the computed height | the designer's height (R14) |

Placements are the stations where a section is placed (supports and other section stations alike); a placement
with a Support value also gets the level comparison (R14, 4.3.8). Its direction is computed from the road axis and
only a skew is typed (decisions file, defaults). Missing level data on a support blocks that support's level
comparison only, never its points (P-07).

### 2.4 Names

Excel's rules for table names ("Important notes for names", https://support.microsoft.com/en-us/excel/rename-an-excel-table):
begin with a letter, an underscore or a backslash; no spaces; "Names can't be the same as a cell reference, such as
Z$100 or R1C1"; up to 255 characters; "Duplicate names aren't allowed"; case is ignored. Table names share one name
space with every defined name in the workbook (`facts-excel.md` 4.1). Sheet names ("Rename a worksheet",
https://support.microsoft.com/en-us/excel/rename-a-worksheet): not blank, at most 31 characters, none of
`/ \ ? * : [ ]`, not beginning or ending with an apostrophe, and not "History", "a reserved word Excel uses
internally".

- Table names are `StationX_` plus a PascalCase noun: letters and one underscore, so never a cell reference in A1 or
  R1C1 notation; the longest, `StationX_SectionTemplates`, has 25 characters. They follow the brand's spelling
  (StationX); the lowercase rule binds assembly and namespace names only.
- Sheet names are at most 26 characters ("StationX Section templates") and use no forbidden character.
- Before creating anything, every table name is checked against every existing name and table in the workbook, and
  every sheet name against existing sheets (2.9). Xadd-in's renderer keeps Excel's automatic name when naming fails
  (`mbiXaddin/Infrastructure/Engines/WorksheetRenderer.cs:372-376` for tables, `:201-203` for sheets); StationX
  must never do that, because a StationX table that silently became `Table3` is a lost table (`facts-excel.md` 1.4).
  `ExportNaming.SanitizeTableName` does not reject cell-reference look-alikes or existing names
  (`mbiXaddin/Core/Utils/ExportNaming.cs:36-50`), so StationX uses its own fixed names and checks for collisions
  instead of sanitising.
- **Finding a table**: the shell's locator tries the exact name, then its marker in `ListObject.Comment`
  (`stationx:<tableId>;v=<version>`, `design-shell.md` 7.1). This design adds a third step (request SR-g): every table
  in the workbook whose header row contains all the required headers of the missing table is a candidate (a header
  signature). One candidate gives T-01's fix "Rename table 'Table3' to StationX_Profile"; several candidates give one
  fix per candidate; none gives "Restore the table". The marker can be removed by the Document Inspector
  (`facts-excel.md` 4.5) and the headers cannot, so a renamed or copied table is still found again, in the open.

### 2.5 Column types, formats and choice lists

| Kind | Read as | Written as | Number format (draft) |
|---|---|---|---|
| Text | string, trimmed; whitespace only is blank | string | General |
| Number | double from `Value2` | double | stations, lengths, levels, dX, dY: `0.000`; E, N: `0.000`; radii: `0.000` |
| Integer | double with no fraction | double | `0` |
| Fraction shown as % | double | double | `0.00%` |
| Angle | double, decimal degrees | double | azimuth `0.000000`; skew `0.0000` |
| Choice | string, trimmed, matched ignoring case | the canonical spelling | General, with a list validation |

- Values are stored at full double precision; formats change only what is shown. Excel holds numbers to "15 digits
  of precision" (`facts-excel.md` 3.9); a projected northing of 10 significant digits and a station of 11 fit.
- Choice columns get an in-cell list validation as a typing aid, following the export engine's inline-list pattern
  (`mbiXaddin/Infrastructure/Engines/ExportEngine.cs:909-994`, `facts-excel.md` 1.3). Validation is advisory:
  whether a paste bypasses it is (unverified); the checks are the guard either way.
- A number that arrives as text (for example "12,5" pasted from another locale, `facts-excel.md` 3.8) is never
  parsed with the thread's culture: it is C-01, with a fix only when exactly one reading exists, and the fix shows the
  value it will write.
- An Excel error value (#REF!, #N/A ...) is C-03. A formula in an input cell is allowed and read through its value,
  and gives no issue while Excel calculates automatically. In manual calculation its value can be stale, so there it is
  C-05 (Warning; the owner's answer of 2026-12-29, #3063). Its recalculation raises no `Change` (`facts-excel.md` 3.7,
  2.3). The core does not ask Excel: its caller says whether formula values may be stale, which is true for
  `xlCalculationManual` only. "Automatic except for data tables" holds back What-If data tables, and a formula in an
  Excel table is not one; no Microsoft page says so outright, so it is checked with `facts-excel.md`'s question 16.
- A fully blank row is skipped without a finding (a whole-row insert by hand produces one).

### 2.6 Keys, order and references

| Table | Key | Order taken from | Referenced by |
|---|---|---|---|
| T1 Project | Setting | none | |
| T2 Alignment | No. | No. ascending | |
| T3 Offsets | (Axis, Station) | Station within an axis | T8.Axis |
| T4 Profile | Station | Station | |
| T5 RoadSurface | Station | Station | |
| T6 SectionPoints | (Section, Loop, No.) | No. within a loop | T8.Section |
| T7 SectionTemplates | (Section, Parameter) | none | T8.Section |
| T8 Placements | Name | Station (display only) | |

- Row position never carries meaning. It is only how the window addresses a cell when it writes, and every write
  first proves that the row still holds what the window read (3.4; `design-shell.md` 7.1).
- A duplicate key is an Error on every row that shares it (it blocks what those rows feed; the other rows still
  compute).
- A reference to an unknown key is an Error on the referring row (A-06, P-06).

### 2.7 Metadata: everything visible, nothing hidden

| What | Where | Why there |
|---|---|---|
| Table identity | the table name; then the shell's marker; then the header signature (2.4) | the name and headers are visible, travel with a copied sheet and survive Save As and the Document Inspector; the marker is a locator aid whose loss costs nothing |
| Table layout version | T1, "Table layout version" | same; a reader sees which layout the file uses |
| Input fingerprint of the written results | the stamp on the result sheets (6.3) | ties results to their inputs (R3) |
| Output fingerprint | the same stamp | reveals a hand edit of a result value (R-02) |
| Last-read fingerprint | memory only, per open window | opening or reading never writes, so it never marks the workbook changed and never touches Excel's undo list (`facts-excel.md` 3.1) |

No StationX data, setting or result depends on a hidden store: no defined names, custom XML parts, very hidden
sheets, document properties or `Worksheet.CustomProperties`. `facts-excel.md` 4.5 shows each can vanish without
notice (the Document Inspector removes custom XML parts, document properties and table comments; CSV and `.xls` lose
others), while visible cells survive every case it compares; and R1 asks that the project read without the tool. The
shell's table marker in `ListObject.Comment` (`design-shell.md` 7.1) is the one hidden item, and it only helps find a
renamed table: if it is gone, the header signature finds the table in the open (SR-g).

### 2.8 The table layout version and the migration rule

- **One integer**, the table layout version, starts at 1 and lives in T1. The schema in code
  (`StationXSchema`, 4.3.10) defines, per version, every table, header, type, unit, default and rule.
- **Header text is the contract.** Columns are found by header text, so users may reorder columns or add their own;
  a released header is never given a new meaning. Renaming a header, adding a column or adding a table is a
  migration step to the next version.
- **Additive by preference.** A step adds a column with a default, adds a table, or renames a header; a step that
  changes a meaning (a unit, a sign) is allowed only as a new column plus a conversion, never in place.
- **Reading older files**: migrations are pure functions on the snapshot (version k grid to version k+1 grid), so a
  file of any older version opens, is checked and is calculated without writing (T-06, Warning). **Writing** needs
  the file at the current version: the user upgrades it with one action ("Upgrade tables", confirmed), which applies
  the physical steps (insert a column with its default, rename a header, add a table) and writes the new version
  number last.
- **Every physical step is idempotent** (it checks before it acts: the column is already there, the header already
  renamed), and the version number is written only after the last step. A power cut in the middle leaves the old
  number and steps that can run again safely; this machine loses power without warning, so this is a requirement.
- **Newer files** (version above StationX's): read-only, no calculation, no write (T-07, Error), because a newer
  layout's meaning is unknown to this build.
- **No downgrade.** Xadd-in checks for updates every 7 days (`UpdateEnabled`, `UpdateInterval`,
  `mbiXaddin/mbiXaddin.csproj:41-43`), so colleagues converge on one build; an upgrade still locks out an older build
  for that file, which the confirmation says.
- **Tests**: each step has a fixture of version k and the expected grid of version k+1 (8.2, 8.6).

### 2.9 Creating a new project

Started from the window's empty state, on a workbook with no StationX tables ("New project", confirmed):

1. Pre-checks, before anything is written: the workbook is editable (not Protected View, not a legacy shared
   workbook, which cannot hold tables at all, `facts-excel.md` 3.5); its structure is not protected (the renderer's
   check `IsStructureProtected`, `WorksheetRenderer.cs:50-52`, is reused with StationX's own words, since its message
   at `:44-48` speaks of exports); no table, defined name or sheet already uses one of StationX's names. Any failure
   stops here with a finding and its fix, and nothing is created.
2. Create the input sheets (D1) and their tables with headers only, in schema order, through the shell's
   `EnsureTables` (`design-shell.md` 7.1, with SR-b); set formats, choice lists, column widths and frozen panes.
   Creating activates the new sheets, which is acceptable here because the user just asked for them (the renderer's
   freeze helpers activate and select, `facts-excel.md` 6.3).
3. Write T1's rows with their defaults, the table layout version last.
4. Re-read everything through the normal path (3.3): the new project opens with the expected findings (the road axis
   start is missing, and so on), each with its fix.

If a step fails, the sheets created by this run are deleted (best effort) and the user is told what failed; nothing
else in the workbook is touched. A run cut off by a power loss leaves a project without its version row, which T-05
reports with the fix "Finish creating the project" (step 2 and 3 again, idempotent). The two test bridges are never
offered as projects in the product: they are the owner's real projects, kept in the tests only (R7).

### 2.10 Independent of any old workbook

- No importer, no mapping from an old layout, no parity goal (R5). The two sample workbooks are read only by the
  study scripts and become test fixtures typed into StationX's own tables (R7; 8.4).
- Nothing borrows their vocabulary: no N/S sides (left and right looking toward increasing stations), no typed θ (the
  direction is computed, a skew is explicit), no "IFC DWG" (the designer's height is "Height in drawing"), no
  section-property sheet (sections are points in loops or templates).
- The schema is code versioned with the module, not rows in Xadd-in's data-driven metadata: a schema fed from remote
  rows could change under a saved file. Xadd-in's export tables (`T_*` entity keys, `facts-excel.md` 1.4) and
  StationX tables never share a name space prefix.

## 3. The data flow

### 3.1 Who does what

R2's mechanism (read, write at once, notice every other change, check everything the same way, undo the window's own
edits) is built once in the shell for every module (`design-shell.md` section 7). StationX supplies what only it
knows:

| Step | The shell (`design-shell.md`) | StationX |
|---|---|---|
| Find and read the tables | locate by name and marker, read one header and one body per table, keep a `WorkbookSnapshot` (7.1) | the eight schemas (2.3), mapped to `TableSchema`; the header-signature step (SR-g) |
| Check a value typed in the window | stage 1 refuses the write and keeps the editor open (7.5) | the value rules, one function per column in the core, used by stage 1 and by the reader alike (SR-d) |
| Write an edit | `IEditService.Submit(EditBatch)`, the write proof, pending writes when Excel is busy (7.2) | what each edit writes (3.4) |
| Notice a manual edit | workbook events, activation, re-read, diff, own-write guard (7.3) | nothing: StationX sees a new snapshot like any other |
| Check and calculate | runs `IShellContent.ValidateAsync` off Excel's thread on every accepted change, latest wins (7.5) | the reader, the rules, the availability graph and the calculation in one pass (3.5) |
| Show findings and fixes | `FindingSet`, cards, counts, tints, fix commands (7.6) | the words, the subjects, the blocks and the fixes of every rule (section 5) |
| Undo | the window's stack, refused over a manual change, depth 100 (7.4) | nothing |
| Result sheets | the action, its confirmation and progress (7.7) | the writer, through the host's helpers (SR-j; section 6) |

### 3.2 What StationX keeps per window

Per window (one per workbook, `design-shell.md` decision D-S1), StationX keeps only what it derives from the shell's
latest snapshot: the parsed `ProjectInput` and its issues, the `ProjectResult` (4.3.11), the `FindingSet` it
returned, and the result sheets' stamped fingerprints (6.3). All of it is recomputed from each new snapshot and
never written back, so the window holds no private copy (R2). Nothing of StationX runs, and no Excel event is
subscribed, unless a StationX window is open (the module system loads nothing at start-up), so a user with no
StationX project pays nothing.

### 3.3 Open

1. The user presses StationX in the Module tab. The host loads the module on the first press and calls
   `RunEntryAsync("open")` with the workbook behind the window the press came from (`design-module-system.md` 1.3).
2. The host's anchor source turns the workbook into an anchor; Protected View and legacy shared workbooks are refused
   here, before any window opens (`design-shell.md` 6.1, decision D-S4; 3.8 below).
3. The shell opens or activates the window, locates and reads the StationX tables (2.4) and calls `ValidateAsync`.
   No StationX table: the window shows its empty state with "New project" (2.9).
4. `ValidateAsync` (3.5) migrates an older layout in memory (2.8), reads, checks and calculates.
5. StationX reads the result sheets' stamps and values and compares them with the current inputs (R-01 to R-04).
6. The window shows the sections and their counts, the findings with their fixes, the drawings and the status bar.

**Nothing is written on open**, so opening the window never marks the workbook changed and never touches Excel's
undo list through a write.

### 3.4 Editing in the window

What StationX puts in an `EditBatch` (one user gesture, one undo step, `design-shell.md` 7.2):

| Gesture | The batch |
|---|---|
| A field or grid cell committed | one cell |
| A row added | the row, with the next "No." where the table has one; with "Renumber" when inserted between two rows |
| The one-slope helper ("5.75 % rising to the right") | both slope cells, written consistent (X-02) |
| A side picked for a point or an offset | the Side cell only; the signed value is never changed silently (R13) |
| A fix | exactly the writes its label shows (5.1) |
| Rows deleted | the rows, by key |

- **Value check first.** A value of the wrong kind (text in a number field, a choice not in the list, a blank in a
  required column) is refused at the field with its message, and nothing is written. Only the kind is checked here:
  a value that breaks a rule (a curve that now passes a PVI) is written, because an edit often passes through such
  states, and the checks report it at once. The function is the core's, so a manual edit with the same value gets the
  same rule id (SR-d).
- **The proof.** The shell checks that the row's key is still where the snapshot saw it (`design-shell.md` 7.1);
  this design asks that the edited cells' current values be compared too (SR-e).
- **Busy.** Excel refuses a write while a cell is being edited (`facts-excel.md` 5.3). What happens to the edit is
  the shell's decision D-S3 (recommended: kept as "waiting for Excel" and written as soon as Excel accepts). StationX
  calculates from the snapshot, so a waiting edit is not in the results until it is written; the window says so.
- **Undo** is the shell's (`design-shell.md` 7.4): the window undoes its own edits, refusing one that a manual edit
  has since changed; Excel undoes manual edits (R2).
- **Own writes** are recognised by the shell's expected-write guard, never by turning `EnableEvents` off, which is
  application-wide (`facts-excel.md` 2.5, 3.2; `design-shell.md` 7.3).
- Every write clears Excel's own undo list (`facts-excel.md` 3.1); 3.10 covers what that means.

### 3.5 Checking and calculating

- **After every accepted change** (open, window edit, manual edit), the shell runs `ValidateAsync` off Excel's
  thread with a snapshot that holds no COM object, and drops a result whose fingerprint is no longer current
  (`design-shell.md` 7.5). StationX's implementation, in one pass: snapshot to plain grids, `Migrations.ToCurrent`,
  `ProjectReader.Read`, `ProjectCalculator.Calculate`, issues to `Finding`s. It returns the `FindingSet` and hands
  the `ProjectResult` to its views on the window's thread.
- There is no "Calculate" step for the user: the concept page shows one, and this design needs none (the owner's rule
  to automate the obvious; request SR-k). Whether a refresh action stays is for the interface stages (section 10).
- The window shows the results at once (R3), and a blocked value as "not calculated" with the findings that block it
  (4.4).
- Budget: reading, checking and calculating the largest fixture in 100 ms on the owner's machine (estimate; 4.5,
  8.8).

### 3.6 Writing the results

1. The user presses "Write result sheets" (draft).
2. The shell re-reads if anything changed; StationX takes the latest `ProjectResult`.
3. Refused, with the finding, on a newer table layout (T-07); a read-only file is written in memory under the shell's
   standing notice (D-S4).
4. For each result sheet (section 6): if it exists, carries a StationX stamp and its values still match the stamped
   output fingerprint, rewrite it without asking. If its values were changed by hand, confirm first ("Replace the
   StationX Report? It was changed by hand after it was written, and those changes will be lost.", draft). If a sheet
   of that name exists without a StationX stamp, it is never overwritten: the results go to a new sheet ("StationX
   Report (2)") and the user is told.
5. Write through the host's helpers (SR-j): keep each table and resize it, overwrite its body in blocks, write the stamp,
   formats and page setup (6.4), without activating or selecting anything, inside the renderer's fast-write scope
   (`WorksheetRenderer.cs:58-98`). That scope also turns `EnableEvents` off for the whole application until it is
   disposed (`:58-63`), as every export does today; it is accepted for this one bounded bulk write on StationX-owned
   sheets and never used for an input edit.
6. Read the written values back, hash them, write the output fingerprint into the stamp.
7. R-01 clears. Blocked outputs are written as empty cells with the blocking rule ids beside them, never as zeros.

### 3.7 Several workbooks

- One window per workbook (`design-shell.md` D-S1): a press opens the window of the workbook it came from, and each
  window has its own snapshot, undo stack and workbook events.
- When a workbook closes, the shell closes its window and releases its one held `Workbook` reference
  (`design-shell.md` 7.3); StationX's derived state goes with the window.
- Save As keeps the window: the shell follows the new name (`design-shell.md` 18.3).
- Two StationX workbooks are independent; they share only the module's code.
- A project copied to another workbook (its StationX sheets moved or copied): its tables keep their names when free
  (unverified, spike question 12); otherwise the marker or the header signature finds Excel's renamed copies (2.4).

### 3.8 Files that cannot take or keep a write

The behaviour is the shell's decision D-S4 (recommended A); StationX adds only what is specific to its tables.

| State | Detected by | Behaviour | Owner |
|---|---|---|---|
| Protected View | not in the `Workbooks` collection (`facts-excel.md` 3.3) | refused before the window opens, with the reason and the way out (W-01) | shell, D-S4 |
| Legacy shared workbook | `Workbook.MultiUserEditing`; such a workbook cannot hold tables at all (`facts-excel.md` 3.5) | refused before the window opens (W-04) | shell, D-S4 |
| Read-only file | `Workbook.ReadOnly` (`facts-excel.md` 3.4) | opens with a standing notice that edits are not saved to this file unless it is saved under another name (W-02) | shell, D-S4 |
| AutoSave on | `Workbook.AutoSaveOn`, a read/write Boolean that defaults to True for workbooks in OneDrive or SharePoint (https://learn.microsoft.com/en-us/office/vba/api/excel.workbook.autosaveon, Remarks) | works normally and says once that every edit is saved immediately and that the window's own undo is the way back (W-03) | shell, D-S4 |
| A StationX sheet protected | a write refused as Locked (`design-shell.md` 7.2) | the edit stays pending; the finding offers "Unprotect sheet" when the sheet has no password, as `WorksheetRenderer.cs:228-230` tries (W-05) | shell; the fix needs SR-c |
| Workbook structure protected | `Workbook.ProtectStructure` (`WorksheetRenderer.cs:50-52`) | creating a project or a new result sheet refused with the reason (W-06) | shell (creation), StationX (result sheets) |
| Newer table layout | T1's version | read-only, no calculation (T-07) | StationX |
| Older table layout | T1's version | calculated from the in-memory migration; editing waits for "Upgrade tables" (T-06) | StationX |

Trusting a mailed file is the user's decision in Excel's own bar: the object model has `ProtectedViewWindow.Edit`
(https://learn.microsoft.com/en-us/office/vba/api/excel.protectedviewwindow.edit), and StationX does not call it.

### 3.9 What StationX needs from the shell's workbook interfaces

| Need | Shell member (`design-shell.md` 7.1-7.3) | Status |
|---|---|---|
| A workbook identity that survives Save As, and its display name | `IWorkbookSession.DisplayName`; one session per window | given |
| Read-only and AutoSave flags | `WorkbookState` | given |
| Find the tables, including renamed ones | `ITableStore.Locate` (name, marker) | header signature requested (SR-g) |
| Read a table: headers in sheet order, rows by key, cell kinds as `Value2` gave them, problems, fingerprint | `ITableStore.Read`, `TableSnapshot` | given; keys of several columns requested (SR-a); a flag saying whether any body cell holds a formula requested (SR-l) |
| Write cells, insert rows, delete rows, with proof | `Write`, `InsertRows`, `DeleteRows`; `IEditService` | given; edited-cell proof requested (SR-e) |
| Create a project's tables with formats and titles | `EnsureTables` | formats, titles and a sheet per table requested (SR-b) |
| Upgrade a layout | none | requested (SR-h) |
| Replace a table's body in one block | none (possible as one batch of deletes and inserts) | requested for efficiency (SR-i) |
| Result sheets | none in the shell: the module's writer through host helpers (7.7) | helpers requested (SR-j) |
| Change signals and own-write recognition | 7.3 | given |
| Fix commands that run an action or navigate | `FixCommand` builds an `EditBatch` only | requested (SR-c) |
| A value check that returns a rule id | `ColumnSpec.Check` returns a message | requested (SR-d) |

### 3.10 Excel's undo list

- Writing through the object model clears Excel's undo stack (Microsoft, for VBA; reported for interop;
  `facts-excel.md` 3.1). Whether a read clears it is undocumented (spike question 2). Whether a VSTO add-in can put
  its own entry in Excel's undo list through `Application.OnUndo` is unverified (question 3).
- How users meet this is the shell's decision D-S5 (recommended: accept it in the first version, say so once, test
  the undo integration in the spike).
- StationX writes only on the user's edits, on Write, on Upgrade and on Import; never on open and never on a read.
- If spike question 2 shows that a plain read also clears the undo list, the shell's re-read after a manual edit
  (`design-shell.md` 7.3) would take Ctrl+Z away from every manual edit while a window is open. The shell design
  already marks that 7.3 "would need rethinking" then (its 7.4); D-S5 would be asked again with that fact. StationX
  adds no decision of its own here (section 12, risk SX-R1).

## 4. mbi.stationx.core

### 4.1 The rules of the core

1. **Pure.** No Excel, no WinForms, no `mbi.platform`, no file or network access (the LandXML reader takes a
   `TextReader` the caller opened), no clock (the stamp's time is passed in), no randomness.
2. **Invariant.** Every number that becomes text uses `CultureInfo.InvariantCulture`; the tests run the whole
   pipeline under `de-DE` and `ar-EG` as well (8.5).
3. **Immutable and thread-safe.** Inputs and results are immutable classes; the calculation can run on any thread
   (3.5).
4. **Data problems are issues, never exceptions** (R4). Exceptions are for programming errors only (a null argument).
   Every builder returns the object it could build or the issues that stopped it.
5. **No extrapolation.** A station outside a definition range is an outcome (`OutsideRange`), never a clamped or
   extended value (`facts-geometry.md` 3.1, 9.2).
6. **C# 7.3** (the add-in's language version, `facts-ui-build.md` 5.1): no records, no `init`, no switch expressions,
   no default interface members. Namespaces are lowercase (`mbi.stationx.core.*`); type names are PascalCase.
7. **Generic terms.** Straight, arc, clothoid, PVI, parabola, crossfall, crown, secondary axis, placement, section,
   template, support. SOFiSTiK, Civil 3D and IFC appear only in comments that cite them as references.

### 4.2 Precision

- **Doubles everywhere**, computed relative to a **local origin**, the road axis's start point: x = E - E0,
  y = N - N0; the origin is added back only when a value leaves the core (`facts-geometry.md` 1.4: a clothoid end at
  UTM size came out within 6.8e-11 m of the 60-digit value). The drawings' scene uses the same rule before any
  conversion to `float` (owner, 2026-12-01; `facts-geometry.md` 1.4: 19 and 27 mm off without it, 1.5e-6 m with it).
- **Clothoids** by the chained local series in each element's own frame, never through a parent clothoid
  (`facts-geometry.md` 1.3: worst 2.6e-14 m on the end point, no division by the curvature rate, so a nearly circular
  transition such as R 5000 to R 4999 is safe). **Arcs** by the chord form (no 1 - cos cancellation).
  **Circular vertical curves** exactly, with the cancellation-free form `h² / (R + sqrt(R² - h²))`
  (`facts-geometry.md` 2.2).
- **Inverse** (point to station and offset) by bracketing and safeguarded Newton, stopping at |g| < 1e-10 m; no root
  is `OutsideRange`, two equal roots `Ambiguous` (`facts-geometry.md` 1.6).
- **Range ends**: a station within 1e-9 m of a range end belongs to the range (the sum of element lengths may end at
  2649.9999999999995 when 2650 was meant). An element boundary belongs to the element ahead, the last end to the last
  element; position and heading agree there by construction, and curvature is reported from the element ahead.
- **Targets**: 1e-9 m on element ends; the vectors' tolerances (1e-6 m, 1e-9 rad, relative 1e-9 for grades and
  curvatures, `facts-geometry.md` 9.3) on every runtime the add-in runs on (8.2).
- **Fingerprints** are the shell's (`design-shell.md` 7.3: numbers as G17 with the invariant culture, which meets
  `facts-excel.md` 2.4). This design asks for the exact bits instead (SR-f): the IEEE 754 binary64 pattern of each
  double in hexadecimal, with -0 turned into +0 first. It needs no format at all, so it cannot depend on culture, on
  the .NET Framework's G15 default, on "R" failing to round-trip on 64-bit, or on any runtime's formatting code; G17
  stays the rule wherever a number must be human-readable.

### 4.3 The modules and their signatures

The sketches below are C# 7.3 and show the public surface only; bodies, private helpers and argument checks are
left out. `SourceRef` (4.3.13) ties every input object to the cell it came from, so an issue can point at it; tests
pass `SourceRef.None`.

#### 4.3.1 Common types

```csharp
namespace mbi.stationx.core
{
    /// World plan coordinates in metres.
    public readonly struct PlanPoint
    {
        public PlanPoint(double e, double n) { E = e; N = n; }
        public double E { get; }
        public double N { get; }
    }

    public enum EvaluationStatus { Ok = 0, OutsideRange = 1, Ambiguous = 2 }

    /// A value at a station or point, or the reason there is none. Never an extrapolation.
    public readonly struct Evaluation<T>
    {
        public static Evaluation<T> Of(T value) { ... }
        public static Evaluation<T> Outside(double requested, double from, double to) { ... }
        public static Evaluation<T> AmbiguousAt(double requested) { ... }
        public EvaluationStatus Status { get; }
        public bool IsOk { get; }
        public T Value { get; }                     // default(T) unless IsOk
        public double Requested { get; }            // for the issue's words
        public double RangeFrom { get; }
        public double RangeTo { get; }
    }

    /// An object built from inputs, or the issues that stopped it (R4).
    public sealed class Built<T> where T : class
    {
        public T Value { get; }                     // null when an Error stopped it
        public IReadOnlyList<issues.Issue> Issues { get; }
        public bool IsAvailable { get { return Value != null; } }
    }

    public static class Precision
    {
        public const double StationSlack = 1e-9;    // m (4.2)
        public const double InverseStop = 1e-10;    // m (facts-geometry 1.6)
    }
}
```

#### 4.3.2 Horizontal alignment (the road axis)

```csharp
namespace mbi.stationx.core.alignment
{
    public enum ElementKind { Straight = 0, Arc = 1, Clothoid = 2 }

    /// One element in the math frame: curvature 1/m, positive to the left (facts-geometry 1.1).
    public sealed class HorizontalElement
    {
        public HorizontalElement(ElementKind kind, double length, double startCurvature, double endCurvature,
                                 issues.SourceRef source) { ... }
        public ElementKind Kind { get; }
        public double Length { get; }               // m, > 0
        public double StartCurvature { get; }
        public double EndCurvature { get; }         // equals StartCurvature for Straight (0) and Arc
        public issues.SourceRef Source { get; }
    }

    public sealed class AlignmentStart
    {
        public AlignmentStart(double station, PlanPoint point, double heading, issues.SourceRef source) { ... }
        public double Station { get; }
        public PlanPoint Point { get; }             // also the local origin (4.2)
        public double Heading { get; }              // rad, counter-clockwise from +E
    }

    public sealed class AxisState
    {
        public double Station { get; }
        public PlanPoint Point { get; }
        public double Heading { get; }              // rad, counter-clockwise from +E
        public double Curvature { get; }            // 1/m, + left; at an element end, the element ahead's
        public int ElementIndex { get; }
    }

    public sealed class StationOffset
    {
        public double Station { get; }
        public double Offset { get; }               // m, + left
        public int ElementIndex { get; }
    }

    public sealed class HorizontalAlignment
    {
        /// Element issues: H-02 (fields), H-03 (length), H-04 (clothoid radius against its neighbour, Warning).
        public static Built<HorizontalAlignment> Build(AlignmentStart start, IReadOnlyList<HorizontalElement> elements) { ... }

        public double StartStation { get; }
        public double EndStation { get; }
        public IReadOnlyList<AxisState> ElementEnds { get; }        // elements + 1 states
        public Evaluation<AxisState> At(double station) { ... }
        public Evaluation<PlanPoint> PointAt(double station, double offset) { ... }   // offset + left
        public Evaluation<StationOffset> Locate(PlanPoint point) { ... }              // the inverse (facts-geometry 1.6)
    }
}
```

#### 4.3.3 Vertical alignment (the profile)

```csharp
namespace mbi.stationx.core.profile
{
    public enum VerticalCurveKind { None = 0, SymmetricParabola = 1, UnsymmetricParabola = 2, Circular = 3 }

    public sealed class VerticalCurve
    {
        public static readonly VerticalCurve None = ...;
        public static VerticalCurve Parabola(double length) { ... }                          // horizontal length
        public static VerticalCurve Unsymmetric(double lengthBefore, double lengthAfter) { ... }
        public static VerticalCurve Circular(double radius) { ... }                          // exact circle
        public VerticalCurveKind Kind { get; }
        public double Length { get; }
        public double LengthBefore { get; }
        public double LengthAfter { get; }
        public double Radius { get; }
    }

    public sealed class Pvi
    {
        public Pvi(double station, double elevation, VerticalCurve curve, issues.SourceRef source) { ... }
        public double Station { get; }
        public double Elevation { get; }
        public VerticalCurve Curve { get; }
        public issues.SourceRef Source { get; }
    }

    public readonly struct ProfilePoint
    {
        public double Elevation { get; }
        public double GradeBehind { get; }          // dz/ds just before the station
        public double GradeAhead { get; }           // just after; differs from GradeBehind only at an angle point
        public bool IsAnglePoint { get; }
    }

    /// For the Report and the longitudinal-section drawing.
    public sealed class VerticalCurveInfo
    {
        public int PviIndex { get; }
        public VerticalCurveKind Kind { get; }
        public double StartStation { get; }
        public double StartElevation { get; }
        public double EndStation { get; }
        public double EndElevation { get; }
        public double? TurningStation { get; }      // the high or low point, when it lies inside the curve
        public double? TurningElevation { get; }
        public double? K { get; }                   // parabolas: L / |A|, A in percent
        public double? TangentLength { get; }       // circular: along the grade lines
        public double? ArcLength { get; }           // circular
    }

    public sealed class VerticalProfile
    {
        /// Profile issues: V-01 to V-05 and V-07 (Errors), V-06 (Warning), V-08 (Info).
        public static Built<VerticalProfile> Build(IReadOnlyList<Pvi> pvis) { ... }
        public double StartStation { get; }
        public double EndStation { get; }
        public Evaluation<ProfilePoint> At(double station) { ... }
        public IReadOnlyList<VerticalCurveInfo> Curves { get; }
    }
}
```

#### 4.3.4 Road surface (crossfall and surfacing)

```csharp
namespace mbi.stationx.core.surface
{
    /// Slopes outward from the crown, + rising away; crown offset m, + left (math frame, facts-geometry 3.1).
    public sealed class SurfaceRow
    {
        public SurfaceRow(double station, double leftSlope, double rightSlope, double crownOffset, double surfacing,
                          issues.SourceRef source) { ... }
        public double Station { get; }
        public double LeftSlope { get; }
        public double RightSlope { get; }
        public double CrownOffset { get; }
        public double Surfacing { get; }
        public issues.SourceRef Source { get; }
    }

    public readonly struct SurfaceAt
    {
        public double LeftSlope { get; }
        public double RightSlope { get; }
        public double CrownOffset { get; }
        public double Surfacing { get; }
    }

    public sealed class RoadSurface
    {
        /// Issues: X-01 (stations), X-04 (surfacing); X-02 is decided when the rows are read (4.3.10).
        public static Built<RoadSurface> Build(IReadOnlyList<SurfaceRow> rows) { ... }
        public double StartStation { get; }
        public double EndStation { get; }
        public Evaluation<SurfaceAt> At(double station) { ... }
        /// The surface's rise above the road axis's elevation at a lateral offset (+ left).
        public Evaluation<double> Rise(double station, double offset) { ... }
    }
}
```

#### 4.3.5 Secondary axes (the bridge axis)

```csharp
namespace mbi.stationx.core.alignment
{
    public sealed class OffsetRow
    {
        public OffsetRow(double station, double offset, issues.SourceRef source) { ... }   // offset + left
        public double Station { get; }
        public double Offset { get; }
        public issues.SourceRef Source { get; }
    }

    public sealed class SecondaryAxisState
    {
        public double Station { get; }              // the road station
        public double Offset { get; }               // d, + left
        public double OffsetRate { get; }           // d' = dd/ds (0 for a constant offset)
        public PlanPoint Point { get; }             // B(s) = C(s) + d N(s)
        public double TurnFromRoadNormal { get; }   // ψB = atan2(d', 1 - κd), information (facts-geometry 1.5, 4.1)
        public AxisState Road { get; }
    }

    public sealed class SecondaryAxis
    {
        /// The offset function alone (A-03; A-04 for a station outside its rows): it needs no plan geometry, so levels can use it
        /// while the road axis is blocked (4.4).
        public static Built<SecondaryAxis> Build(string name, IReadOnlyList<OffsetRow> rows) { ... }
        public string Name { get; }
        public Evaluation<double> OffsetAt(double station) { ... }
        /// The axis in plan; outcome OutsideRange also when 1 - κd <= 0 (A-05).
        public Evaluation<SecondaryAxisState> At(HorizontalAlignment road, double station) { ... }
    }
}
```

#### 4.3.6 Sections and the template catalogue

```csharp
namespace mbi.stationx.core.sections
{
    public enum LoopRole { Outer = 0, Void = 1, PointSet = 2 }     // PointSet: owner decision D7

    public sealed class SectionPoint
    {
        public SectionPoint(double number, string name, double dX, double dY, issues.SourceRef source) { ... }
        public double Number { get; }
        public string Name { get; }
        public double DX { get; }                   // m, + left (math frame); the table's sign is mapped in 4.3.10
        public double DY { get; }                   // m, + up
        public issues.SourceRef Source { get; }
    }

    public sealed class SectionLoop
    {
        public SectionLoop(int number, LoopRole role, IReadOnlyList<SectionPoint> points) { ... }  // points in order
        public int Number { get; }
        public LoopRole Role { get; }
        public IReadOnlyList<SectionPoint> Points { get; }
    }

    public sealed class SectionShape
    {
        public SectionShape(string sectionId, IReadOnlyList<SectionLoop> loops) { ... }
        public string SectionId { get; }
        public IReadOnlyList<SectionLoop> Loops { get; }
    }

    public static class ShapeRules
    {
        /// Outline rules for Outer and Void loops (S-02 to S-05): at least three distinct points, a simple polygon,
        /// voids inside the outer loop and apart from each other. They block the outline only, never the points.
        public static IReadOnlyList<issues.Issue> Check(SectionShape shape) { ... }
        /// Outer minus voids, m²; only for a shape with no outline Error.
        public static double Area(SectionShape shape) { ... }
    }

    public sealed class TemplateParameter
    {
        public TemplateParameter(string name, string unit, double? defaultValue, double minimum, double maximum,
                                 string description) { ... }
        public string Name { get; }                 // as stored in StationX_SectionTemplates.Parameter
        public string Unit { get; }
        public double? DefaultValue { get; }        // null: required
        public double Minimum { get; }
        public double Maximum { get; }
        public string Description { get; }
    }

    /// A parametric section (R11). Pure and stateless; it generates the same loops a user could type.
    /// A new template is a new class added to the catalogue: no change to placement, checks, schema or results.
    public interface ISectionTemplate
    {
        string Id { get; }                          // stable, stored in the table, generic ("box-girder")
        int Version { get; }                        // raised when the generated points change (part of the stamp)
        string Title { get; }                       // generic industry term
        IReadOnlyList<TemplateParameter> Parameters { get; }
        TemplateOutcome Generate(string sectionId, IReadOnlyDictionary<string, double> values);
    }

    public sealed class TemplateOutcome
    {
        public SectionShape Shape { get; }          // null when an Error stopped it
        public IReadOnlyList<issues.Issue> Issues { get; }   // S-08: values out of range, dimensions that cannot close
    }

    public sealed class SectionCatalog
    {
        public SectionCatalog(IEnumerable<ISectionTemplate> templates) { ... }   // duplicate ids refused
        public static SectionCatalog BuiltIn { get; }                            // the first templates: owner decision D5
        public IReadOnlyList<ISectionTemplate> Templates { get; }
        public bool TryGet(string id, out ISectionTemplate template) { ... }
    }
}
```

Templates generate points in the same frame as typed points (dX horizontal along the section line, dY vertical from
the structure reference level at the secondary axis), so placement, checks and results never know how a section
was defined. Which points of a crowned deck follow the crown and which the axis level (a box's flat bottom slab under
a crowned deck) is a property of each template, as `facts-geometry.md` 4.3 leaves it.

#### 4.3.7 Placements (a section placed at a station)

```csharp
namespace mbi.stationx.core.placement
{
    public sealed class PlacementFrame
    {
        public double Station { get; }              // road station
        public double Skew { get; }                 // rad, + counter-clockwise seen from above
        public PlanPoint Origin { get; }            // B(s) on the secondary axis
        public double Direction { get; }            // ψ = φ + π/2 + σ, the direction of +dX (facts-geometry 4.1)
        public SecondaryAxisState Axis { get; }
    }

    public sealed class PlacedPoint
    {
        public double DX { get; }                   // math frame
        public double DY { get; }
        public double? E { get; }                   // null when the plan is blocked
        public double? N { get; }
        public double? Z { get; }                   // null when the elevation is blocked
        public double? RoadStation { get; }         // the point's own station and offset on the road axis
        public double? RoadOffset { get; }
    }

    /// Shear: dX horizontal along the section line, dY vertical; the section plane is vertical (facts-geometry 4.2-4.3).
    public sealed class SectionPlacer
    {
        public SectionPlacer(Built<HorizontalAlignment> road, Built<VerticalProfile> profile,
                             Built<RoadSurface> surface) { ... }

        /// Z_ref = profile(s) + rise(s, d) - surfacing(s); needs no plan geometry.
        public Evaluation<double> ReferenceElevation(SecondaryAxis axis, double station) { ... }

        public Evaluation<PlacementFrame> Frame(SecondaryAxis axis, double station, double skew) { ... }

        /// E, N = B + dX u; Z = Z_ref + dY + [surface(P) - surface(B)], the surface taken at the point's own station
        /// and offset: exactly (s, d + dX) on an orthogonal section, from the inverse on a skewed one
        /// (facts-geometry 4.2, 8.4).
        public PlacedPoint Place(SecondaryAxis axis, double station, double skew, double dX, double dY) { ... }
    }
}
```

On an orthogonal section a point's road station is the placement's and its offset is d + dX, so its elevation needs
the profile, the surface and the offset function but not the plan geometry; on a skewed section the point's station
comes from the inverse, so its elevation needs the road axis too (4.4).

#### 4.3.8 Level comparison at supports (R14)

```csharp
namespace mbi.stationx.core.levels
{
    public enum LevelReading { NoDrawingValue = 0, Matches = 1, Differs = 2 }    // never pass or fail

    public sealed class SupportLevels                // a support's inputs (T8)
    {
        public SupportLevels(string support, double station, double superstructureDepth, double bearingHeight,
                             double foundingLevel, double foundationThickness, double? heightInDrawing,
                             issues.SourceRef source) { ... }
        public string Support { get; }
        public double Station { get; }
        public double SuperstructureDepth { get; }
        public double BearingHeight { get; }
        public double FoundingLevel { get; }
        public double FoundationThickness { get; }
        public double? HeightInDrawing { get; }
        public issues.SourceRef Source { get; }
    }

    public sealed class LevelComparison
    {
        public string Support { get; }
        public double Station { get; }
        public double RoadElevation { get; }          // profile at the support station, on the road axis
        public double GradeBehind { get; }
        public double GradeAhead { get; }
        public double OffsetToAxis { get; }           // d of the support's secondary axis (+ left)
        public double RiseAtAxis { get; }             // rise(s, d)
        public double Surfacing { get; }
        public double StructureElevation { get; }     // road + rise - surfacing
        public double PierTopElevation { get; }       // structure - depth - bearing height
        public double FoundationTopElevation { get; } // founding level + thickness
        public double CurrentHeight { get; }          // pier top - foundation top
        public double? HeightInDrawing { get; }
        public double? Difference { get; }            // current - drawing (D4)
        public LevelReading Reading { get; }          // |Difference| <= tolerance: Matches; otherwise Differs
    }

    public static class LevelComparer
    {
        public static Evaluation<LevelComparison> Compare(SupportLevels support, SecondaryAxis axis,
            VerticalProfile profile, RoadSurface surface, double tolerance) { ... }
    }
}
```

The definitions are `facts-geometry.md` 5 and the vector file `level_comparison.json`. A "Differs" reading is L-01,
an Info finding that is never counted as an error (decisions file, defaults).

#### 4.3.9 3D points

The calculator places every point of a placement's section (4.3.7) and lists them per placement in station order,
then by loop and point number: section, loop, role, number, name, side, table dX, dY, E, N, Z, the point's road
station and offset. A point whose plan or elevation is blocked keeps its row with the blocked values empty and the
blocking rule ids beside them (R4); the Points sheet shows the same rows (section 6).

#### 4.3.10 The schema, the table frame and the reader

```csharp
namespace mbi.stationx.core.tables
{
    /// One table as read: header texts and the body exactly as Value2 returned it, 0-based [row, column].
    public sealed class InputTable
    {
        public InputTable(string name, IReadOnlyList<string> headers, object[,] body, bool[,] formulas) { ... }
        public string Name { get; }
        public IReadOnlyList<string> Headers { get; }
        public object[,] Body { get; }              // double, string, bool, null, or an Int32 error code; a copy the core never changes
        public bool HasFormulas { get; }            // C-05 (SR-l)
    }

    public enum ColumnKind { Text = 0, Number = 1, Integer = 2, Fraction = 3, Angle = 4, Choice = 5 }

    /// StationX's own schema, as data. Not the shell's TableSchema: mbi.stationx.ui maps this one to it (1.2).
    public sealed class ColumnSchema
    {
        public string Header { get; }               // the contract (2.8)
        public ColumnKind Kind { get; }
        public bool Required { get; }               // unconditional only; "required for an arc" is a rule of the reader
        public string Unit { get; }
        public IReadOnlyList<string> Choices { get; }   // canonical spellings
        public string NumberFormat { get; }
        public bool IsKeyPart { get; }
        public int SinceVersion { get; }
    }

    public sealed class TableSchema
    {
        public string Name { get; }                 // "StationX_Profile"
        public string SheetName { get; }            // draft (2.2)
        public string Title { get; }                // draft
        public IReadOnlyList<ColumnSchema> Columns { get; }
        public int SinceVersion { get; }
    }

    public static class StationXSchema
    {
        public const int CurrentVersion = 1;
        public static IReadOnlyList<TableSchema> Tables(int version) { ... }
    }

    public enum Turn { None = 0, Left = 1, Right = 2 }   // an element's turn (T2)
    public enum Side { None = 0, Left = 1, Right = 2 }   // a point's or an offset's side (T3, T6; R13)

    /// The only conversion between the table frame and the math frame (1.4).
    public sealed class TableFrame
    {
        public static readonly TableFrame Default = new TableFrame(offsetPositiveRight: true);   // D3
        public TableFrame(bool offsetPositiveRight) { ... }
        public double OffsetToCore(double tableOffset) { ... }
        public double OffsetToTable(double coreOffset) { ... }
        public double Curvature(double? radius, Turn turn) { ... }      // blank radius: 0 (infinite)
        public double HeadingFromAzimuth(double degrees) { ... }
        public double AzimuthFromHeading(double radians) { ... }
        public double SkewToCore(double degrees) { ... }
        public bool SideAgrees(Side side, double tableOffset) { ... }  // 0 agrees with either side (R13)
    }

    public sealed class ReadOutcome
    {
        public model.ProjectInput Input { get; }
        public IReadOnlyList<issues.Issue> Issues { get; }   // T, C and G rules, and the row-level H, V, X, A, S, P rules
    }

    public static class ProjectReader
    {
        /// tables: the StationX tables found, by schema name (a missing table is absent). Pure.
        public static ReadOutcome Read(IReadOnlyDictionary<string, InputTable> tables, TableFrame frame,
                                       bool formulaValuesMayBeStale) { ... }   // true in manual calculation: C-05
    }

    public sealed class LayoutStep { ... }          // AddColumn, RenameHeader, AddTable; applied through the shell (SR-h)

    public static class Migrations
    {
        public static IReadOnlyDictionary<string, InputTable> ToCurrent(IReadOnlyDictionary<string, InputTable> tables,
                                                                      int fromVersion) { ... }   // in memory (2.8)
        public static IReadOnlyList<LayoutStep> StepsFrom(int fromVersion) { ... }
    }
}

namespace mbi.stationx.core.model
{
    public sealed class ProjectInput
    {
        public ProjectSettings Settings { get; }                 // name, coordinate system, tolerance, alignment name
        public alignment.AlignmentStart RoadStart { get; }       // null when missing (H-01)
        public IReadOnlyList<alignment.HorizontalElement> Elements { get; }
        public IReadOnlyList<SecondaryAxisInput> SecondaryAxes { get; }      // name and offset rows
        public IReadOnlyList<profile.Pvi> Pvis { get; }
        public IReadOnlyList<surface.SurfaceRow> SurfaceRows { get; }
        public IReadOnlyList<SectionDefinition> Sections { get; }           // points (loops) or template and values
        public IReadOnlyList<Placement> Placements { get; }                 // station, axis, skew, section, support data
        public int LayoutVersion { get; }
    }
}
```

The reader maps each row through `TableFrame` and leaves out a row that carries a row-level Error (the issue says
which outputs that removes, 4.4); everything else reaches the model. The schema is also the source for the shell's
`TableSchema` (mapped in `mbi.stationx.ui`), for creating the tables (2.9) and for a generated description of the
tables in the repository's documentation.

#### 4.3.11 The project calculation

```csharp
namespace mbi.stationx.core.calculation
{
    public sealed class CalculationOptions
    {
        public CalculationOptions(double tolerance, sections.SectionCatalog catalog) { ... }
        public double Tolerance { get; }
        public sections.SectionCatalog Catalog { get; }
    }

    public static class ProjectCalculator
    {
        /// Raised whenever a result for the same inputs may change (a fix, a new method). Part of the stamp (6.3).
        public const int CalculationVersion = 1;

        public static ProjectResult Calculate(model.ProjectInput input, IReadOnlyList<issues.Issue> readIssues,
                                              CalculationOptions options) { ... }
    }

    public sealed class ProjectResult
    {
        public IReadOnlyList<issues.Issue> Issues { get; }             // read issues and rule issues together
        public Availability Availability { get; }                      // per output: available, or blocked and by what (4.4)
        public IReadOnlyList<alignment.AxisState> ElementEnds { get; } // empty when the road axis is blocked
        public IReadOnlyList<profile.VerticalCurveInfo> VerticalCurves { get; }
        public IReadOnlyList<PlacementResult> Placements { get; }      // frame, reference elevation, points (each or blocked)
        public IReadOnlyList<levels.LevelComparison> Levels { get; }
        public int CalculationVersion { get; }
    }
}
```

#### 4.3.12 Fingerprints

The core computes no fingerprint. The input fingerprint is the shell's workbook fingerprint over StationX's tables
(`design-shell.md` 7.3): per table, the headers the schema knows in schema order (a user's own columns left out),
rows sorted by key (so a sort or a column move changes nothing), each value typed and written invariantly, hashed
with SHA-256 through `IContentHasher`, which in Xadd-in is `HashUtility.Sha256Hex(string)`: UTF-8, lowercase hex
(`mbiXaddin/Core/HashUtility.cs:24-33`), the add-in's one SHA-256 entry point by its conventions
(`facts-excel.md` 2.4). StationX stamps that fingerprint on its result sheets, with its calculation version beside it
(6.3), and computes the output fingerprint of the written values with the same canonical function. Request SR-f asks
for the bit pattern instead of G17 text inside that function (4.2).

#### 4.3.13 Issues and fixes, as data

```csharp
namespace mbi.stationx.core.issues
{
    /// The order and values of Xadd-in's ValidationSeverity (mbiXaddin/Core/Validation/Validation.cs:32-45),
    /// without Critical: under R4 nothing stops the whole project except a file StationX cannot read.
    public enum Severity { Info = 0, Warning = 1, Error = 2 }

    public readonly struct SourceRef
    {
        public SourceRef(string table, int row, string column) { ... }   // row: 0-based in the read; -1 for a table
        public static readonly SourceRef None = ...;
        public string Table { get; }
        public int Row { get; }
        public string Column { get; }
    }

    public enum OutputKind
    {
        RoadAxis, Profile, RoadSurface, AxisOffsets, AxisPlan, Section, SectionOutline,
        PlacementPlan, PlacementElevation, PlacementPoints, SupportLevels, Editing, Calculation
    }

    public readonly struct OutputKey
    {
        public OutputKey(OutputKind kind, string subject) { ... }   // subject: "Bridge axis", "SEC06", "P1"; null for a singleton
        public OutputKind Kind { get; }
        public string Subject { get; }
    }

    public sealed class CellWrite
    {
        public SourceRef Cell { get; }
        public object OldValue { get; }
        public object NewValue { get; }
    }

    public enum FixKind { SetCells, RenameTable, RenameHeader, RestoreTable, Renumber, UpgradeLayout, FinishCreating, GoToCell, ConvertToValues }

    /// What a fix does, as data; mbi.stationx.ui turns it into an IModuleAction with its words.
    public sealed class FixSuggestion
    {
        public FixKind Kind { get; }
        public IReadOnlyList<CellWrite> Writes { get; }   // SetCells, Renumber, ConvertToValues: exactly what will be written
        public IReadOnlyDictionary<string, string> Data { get; }   // e.g. "from" = "Table3", "to" = "StationX_Profile"
    }

    public sealed class Issue
    {
        public string RuleId { get; }                     // "S-01" (section 5)
        public Severity Severity { get; }
        public IReadOnlyList<SourceRef> Cells { get; }    // where; the window selects them
        public IReadOnlyList<OutputKey> Blocks { get; }   // Errors: what it stops directly (4.4); empty otherwise
        public IReadOnlyDictionary<string, string> Data { get; }  // values for the words, formatted invariantly
        public IReadOnlyList<FixSuggestion> Fixes { get; }
    }
}
```

Fixes as data make them testable in the core: applying a fix's writes to the raw grid and reading again must clear
its issue (8.5).

#### 4.3.14 The LandXML reader

```csharp
namespace mbi.stationx.core.landxml
{
    public sealed class LandXmlReadOptions
    {
        public long MaxCharacters { get; set; } = 50000000;    // refuse larger files before parsing
    }

    public sealed class LandXmlProfile
    {
        public string Name { get; }
        public IReadOnlyList<profile.Pvi> Pvis { get; }
    }

    public sealed class LandXmlAlignment
    {
        public string Name { get; }
        public alignment.AlignmentStart Start { get; }
        public IReadOnlyList<alignment.HorizontalElement> Elements { get; }
        public IReadOnlyList<LandXmlProfile> Profiles { get; }
        public IReadOnlyList<issues.Issue> Issues { get; }   // I rules (section 7), per alignment
    }

    public sealed class LandXmlFile
    {
        public IReadOnlyList<LandXmlAlignment> Alignments { get; }
        public IReadOnlyList<issues.Issue> Issues { get; }   // file-level: units, size, not LandXML
    }

    public static class LandXmlReader
    {
        /// XmlReader with DtdProcessing.Prohibit and no XmlResolver: the file is untrusted input.
        public static LandXmlFile Read(System.IO.TextReader reader, LandXmlReadOptions options) { ... }
    }
}
```

### 4.4 Availability: what an Error blocks

Every output is a node; an Error names the nodes it blocks directly; a node is available when nothing blocks it and
everything it needs is available. The window and the result sheets show, for each unavailable value, the Errors that
block it, directly or through what it needs (R4).

| Output (`OutputKind`, subject) | Needs | Blocked directly by |
|---|---|---|
| RoadAxis | T1 road axis start, T2 | T-01, T-02 or C rules on those cells; H-01 to H-03, H-05, H-06; C-04 on an element's turn |
| Profile | T4 | V-01 to V-05, V-07 |
| RoadSurface | T5 | X-01, X-02 (Error forms), X-04 |
| AxisOffsets (axis) | T3 rows of the axis | A-03 (and A-02 if D6 extends R13 to these offsets) |
| AxisPlan (axis) | AxisOffsets, RoadAxis | A-05 |
| Section (id) | its T6 or T7 rows | S-01 (R13), S-06 to S-09, template issues |
| SectionOutline (id) | Section | S-02 to S-05 |
| PlacementPlan (name) | RoadAxis, AxisPlan of its axis, its station inside the road axis | P-01, P-02, P-05, A-01, A-04 (station outside a varying offset), A-06 |
| PlacementElevation (name) | Profile, RoadSurface and AxisOffsets at its station | P-01, P-04, A-01, A-04, A-06 |
| PlacementPoints (name) | Section; E, N need PlacementPlan; Z needs PlacementElevation, and also PlacementPlan when skewed | P-06; per point: P-03 (a skewed point beyond the road axis's ends), X-03 (a point's station outside the surface rows) |
| SupportLevels (name) | Profile, RoadSurface, AxisOffsets at its station; its level data | P-01, P-04, P-07, A-01, A-04, A-06 |
| Editing | an editable workbook at this build's layout | T-05, T-06, T-07 (Protected View and legacy shared workbooks never reach a window: D-S4) |
| Calculation | a layout this build knows | T-05, T-07 |

Two consequences the owner can see in the samples:

- The level comparison needs no plan geometry: with the road axis start missing, every support's levels are still
  computed; only coordinates are blocked.
- R13 at work: the SEC06 case of `sample_bridge1.json` blocks section SEC06 (S-01, point 38) and the points of every
  placement that uses it; every other section, all coordinates and every level comparison still compute
  (`facts-geometry.md` 8.4).

### 4.5 Performance

Phase-1 projects are small: tens of elements, PVIs and crossfall rows, up to about a hundred placements and a few
thousand placed points (an estimate from the two samples: 33 and 11 coordinate axes, sections of 8 to 34 points).
The calculation is linear in the number of placed points; an inverse is needed only on skewed sections. Budget:
re-read, parse, check and calculate the largest fixture in 100 ms on the owner's machine (estimate; measured by a
budget test that reports in CI and asserts only on the owner's machine, 8.8). If the budget fails, only the
calculation moves; reads stay on Excel's thread.

## 5. The checks catalogue

### 5.1 Severity, blocking and fixes

| Severity | Meaning | Counted as |
|---|---|---|
| **Error** | the outputs in its row are not computed, nor anything that needs them (4.4); the rest of the project is (R4) | an error |
| **Warning** | computed, but probably a mistake or a risk the user should see | a warning |
| **Info** | information to act on, or a state; a level that differs from the drawing is Info (R14) | never an error |

- **Every finding carries the control that fixes it** (R4). A fix that writes shows what it will write ("Set side to
  Left", "Change dX to +0.250"). Where only the user knows the value, the fix is "Go to" the field in the window,
  focused. Where no in-window fix exists on purpose, the row says why (W-01, W-04, T-07).
- Rule ids are stable: they are printed on the result sheets, so a retired id is never reused.
- **Who raises what.** The shell's table layer reads every table generically (`design-shell.md` 7.1, 7.5): a missing
  table or header, a duplicate key, text in a number column, an error cell, a blank required cell, a choice not in the
  list. StationX gives it the inputs (its schemas, SR-a) and the value function (SR-d), so those findings carry
  StationX's ids (T-01, T-02, C-01 to C-03, C-06, H-05, V-01, X-01, A-03, P-01, S-06) and words; the conditional,
  cross-field and domain rules are the core's alone. Until the shell names its generic ids, the ids here are the
  ones the result sheets print.
- Wording: every message below is **draft, subject to the writing guide**. The writing guide Xadd-in's open profile
  names is Supabase's `copywriting.mdx` at the pin (`apps/design-system/content/docs/copywriting.mdx@86c813ec`; PR
  #99): state what went wrong, then how to fix it; verbs on buttons, specific about the outcome; sentence case; no
  apology. Xadd-in's own voice rules agree (short sentence-case titles that state the outcome, second person, no
  apology: `mbiXaddin/Core/UI/CommandDialogCopy.cs:13-17`). Counts are written for 0, 1 and many by the interface
  stage.

### 5.2 When checks run

| Family | Runs | Cost |
|---|---|---|
| T, C, G, H, V, X, A, P, S, L (the project's rules) | on every read: open, after each window write, after each detected manual change, before every action | pure, in the core, on the snapshot |
| R (results) | on open and after Write (reading the result sheets); R-01 again in memory after every input change | one read per result sheet |
| W (workbook state) | on open, on window activation, before every write | a few property reads |
| I (LandXML) | when a file is chosen for import, before anything is written | pure, in the core |

### 5.3 The rules

#### T: tables and layout

| Id | Rule | Reads | Sev. | An Error blocks | Fix control | Draft wording |
|---|---|---|---|---|---|---|
| T-01 | A StationX table is missing | the workbook's tables and headers | Error | everything the table feeds (T1: the road axis start and the settings; T2: RoadAxis; T3: AxisOffsets; T4: Profile; T5: RoadSurface; T6, T7: their sections; T8: no placements) | "Rename table 'Table3' to StationX_Profile", one per header-signature candidate (2.4); otherwise "Restore the table" (empty, with its headers) | "The profile table is missing. Rename the table that holds the profile, or restore an empty one." |
| T-02 | A required column is missing | headers | Error | the table's outputs | "Rename 'Elevation(m)' to 'Elevation'" when a header differs only in case, spaces or punctuation; otherwise "Add the column" | "The Profile table has no Elevation column." |
| T-03 | A setting written twice in T1 | T1 | Error | what the setting feeds | "Go to" both rows | "Alignment start E is set twice. Keep one value." |
| T-04 | A column or setting StationX does not know | headers, T1 | Info | | none needed: it is kept and ignored | "Column Notes isn't used by StationX. It's kept as it is." |
| T-05 | The table layout version is missing or unreadable | T1 | Error | Calculation, Editing | "Finish creating the project" when the tables carry version 1's headers (a creation cut off, 2.9); otherwise "Go to" the setting | "The project's table layout version is missing." |
| T-06 | The layout is older than this build's | T1 | Warning | Editing, until upgraded | "Upgrade tables" (confirmed) | "This project uses an older table layout. Upgrade the tables to edit it; older versions of StationX can't edit it after that." |
| T-07 | The layout is newer than this build's | T1 | Error | Calculation, Editing | none in the window: updating Xadd-in is the fix | "This project was saved by a newer StationX. Update Xadd-in to open it." |
| T-08 | Another table has the same headers as a StationX table whose name exists (a copied sheet) | tables and headers | Info | | "Go to" the copy | "Table StationX_Profile2 has the profile's columns. StationX uses StationX_Profile." |

#### C: cell values (every column)

| Id | Rule | Reads | Sev. | An Error blocks | Fix control | Draft wording |
|---|---|---|---|---|---|---|
| C-01 | Text where a number is expected | the cell | Error | what the row feeds | "Change to 12.5" when exactly one reading exists (shown in the label); otherwise "Go to" | "Elevation in row 7 is text, not a number." |
| C-02 | A required value is blank | the cell | Error | what the row feeds | "Go to"; or a derived value where one exists ("Set side to Right", from the sign of dX) | "Element 3 has no length." |
| C-03 | An Excel error value | the cell | Error | what the row feeds | "Go to" | "Radius in row 4 shows #REF!. Enter a number." |
| C-04 | A value outside what is possible (radius ≤ 0, an element turning more than a full circle, thickness or depth ≤ 0, bearing height < 0); a length ≤ 0 is H-03 | the cell | Error | what the row feeds | "Go to" | "Radius must be greater than 0." |
| C-05 | Formulas in an input table, only while Excel's calculation is manual | which cells hold a formula, and the caller's word that their values may be stale | Warning | | "Convert to values" (confirmed; writes the current values over the formulas) | "The profile has formulas, and Excel's calculation is manual. StationX uses their last calculated values, which can be out of date." |
| C-06 | A choice StationX does not recognise | the cell | Error | what the row feeds | "Change to Straight" when the text is one letter away from a choice; otherwise "Go to" | "Type 'Straigt' isn't a choice. Use Straight, Arc or Clothoid." |

#### G: project settings

| Id | Rule | Reads | Sev. | Fix control | Draft wording |
|---|---|---|---|---|---|
| G-01 | The matching tolerance is missing or outside 0 < t ≤ 1 m | T1 | Warning | "Set to 0.030 m" | "The matching tolerance is missing, so 0.030 m is used." |

#### H: the road axis

| Id | Rule | Reads | Sev. | An Error blocks | Fix control | Draft wording |
|---|---|---|---|---|---|---|
| H-01 | The road axis start is incomplete (start station, E, N, azimuth) | T1 | Error | RoadAxis, so every plan value | "Go to" | "The road axis has no start azimuth." |
| H-02 | An element's fields do not fit its type: an arc without a start radius or a turn, an arc whose end radius differs, a clothoid with both radii blank or equal, a straight with a radius or turn (Warning: ignored) | T2 row | Error (Warning when ignored) | RoadAxis | "Clear End radius"; "Change type to Arc" for a clothoid with equal radii; otherwise "Go to" | "Element 4 is a clothoid with equal radii. Make it an arc, or give it two radii." |
| H-03 | A length of zero or less | T2 | Error | RoadAxis | "Go to" | "Element 5 has no length. Enter a length greater than 0, or delete the element." |
| H-04 | A clothoid's radius at a joint differs from its neighbour's | T2, adjacent rows | Warning | | "Set start radius to 350.000" (the neighbour's) | "Element 3 starts at R 300.000, but element 2 ends at R 350.000." |
| H-05 | "No." blank or shared | T2 | Error | RoadAxis | "Renumber in row order" (the label shows the new numbers) | "Elements 3 and 4 share No. 3." |
| H-06 | The alignment has no elements | T2 | Error | RoadAxis | "Go to" | "The alignment has no elements. Add at least one element." |

#### V: the profile

| Id | Rule | Reads | Sev. | An Error blocks | Fix control | Draft wording |
|---|---|---|---|---|---|---|
| V-01 | Two PVIs share a station | T4 | Error | Profile | "Go to" both | "Two PVIs share station 1+200.000." |
| V-02 | The first or last PVI carries a curve | T4 | Error | Profile | "Set Vertical curve to None" | "The first PVI can't carry a vertical curve." |
| V-03 | A curve passes a neighbouring PVI | T4 | Error | Profile | "Set Curve length to 200.000", the longest that fits on its grade lines | "The curve at 1+200.000 passes the PVI at 1+300.000." |
| V-04 | Two curves overlap | T4 | Error | Profile | "Go to" both | "The curves at 1+200.000 and 1+500.000 overlap by 20.000 m." |
| V-05 | A curve's value is missing for its type | T4 | Error | Profile | "Go to" | "The circular curve at 1+800.000 has no radius." |
| V-06 | A value the curve type does not use is filled | T4 | Warning | | "Clear Radius" | "Radius at 1+200.000 is ignored: the curve is a parabola." |
| V-07 | Fewer than two PVIs | T4 | Error | Profile | "Go to" the table | "The profile needs at least two PVIs." |
| V-08 | An interior PVI with no curve (an angle point) | T4 | Info | | "Go to" | "The grade changes by 0.00045 % at 1+194.982 with no curve." |

#### X: the road surface

| Id | Rule | Reads | Sev. | An Error blocks | Fix control | Draft wording |
|---|---|---|---|---|---|---|
| X-01 | Two rows share a station | T5 | Error | RoadSurface | "Go to" both | "Two crossfall rows share station 1+100.000." |
| X-02 | A row's slopes do not fit its shape: one slope with Right ≠ -Left (Error); two slopes with a slope missing (Error); a crown offset on a one-slope row (Warning: ignored) | T5 row | Error (Warning when ignored) | RoadSurface | "Set Right slope to -2.50 %"; "Clear Crown offset"; otherwise "Go to" | "Row 1+100.000 is one slope, so its right slope must be -2.50 %." |
| X-03 | A station needed by a placement, a support or a point lies outside the rows | T5 and the consumer | Error | that consumer only (PlacementElevation, SupportLevels, or the point's Z) | "Go to" the table | "P1 at 1+156.270 is outside the crossfall rows (1+160.000 to 1+260.000)." |
| X-04 | Surfacing blank or negative | T5 row | Error | RoadSurface | "Go to" | "Row 1+100.000 has no surfacing." |
| X-05 | A slope steeper than 12 % (draft threshold) | T5 row | Warning | | "Go to" | "The left slope at 1+100.000 is 15.00 %. Check its sign and value." |

#### A: secondary axes

| Id | Rule | Reads | Sev. | An Error blocks | Fix control | Draft wording |
|---|---|---|---|---|---|---|
| A-01 | No secondary axis exists | T3 | Error | every placement's plan, elevation, points and levels | "Add the bridge axis" (a row in T3) | "The project has no bridge axis. Add its offset from the road axis." |
| A-02 | A side and its signed offset disagree (only if D6 extends R13 here) | T3 row | Error | AxisOffsets of that axis, so every placement on it | "Set side to Left"; "Change offset to -4.250" | "The bridge axis is set to Right, but its offset -4.250 is to the left." |
| A-03 | Two rows of one axis share a station | T3 | Error | AxisOffsets | "Go to" both | "Two offsets of the bridge axis share station 1+100.000." |
| A-04 | A station outside a varying offset's rows | T3 and the consumer | Error | that consumer only | "Go to" the table | "S4 at 1+225.290 is beyond the bridge axis's offsets (to 1+200.000)." |
| A-05 | The offset reaches the centre of curvature (1 - κ·v ≤ 0) | T3, T2 | Error | AxisPlan where it happens | "Go to" | "The bridge axis's offset of 310.000 m reaches the centre of the 300.000 m curve." |
| A-06 | A placement names an unknown axis, or none while there are several | T8, T3 | Error | that placement | "Set axis to Bridge axis", one per axis | "P1 names the axis 'Brige axis', which doesn't exist." |

#### P: placements and supports

| Id | Rule | Reads | Sev. | An Error blocks | Fix control | Draft wording |
|---|---|---|---|---|---|---|
| P-01 | A name blank or shared | T8 | Error | the rows sharing it | "Go to" | "Two placements are named P1." |
| P-02 | A station outside the road axis | T8, RoadAxis | Error | that placement's plan (its levels still compute) | "Go to" | "A2 at 2+700.000 is beyond the road axis's end (2+650.000)." |
| P-03 | A point of a skewed section lies beyond the road axis's ends | T8, T6 or T7, RoadAxis | Error | that point's Z | "Go to" | "Point 1 of S4 lies beyond the road axis's end, so its level can't be found." |
| P-04 | A station outside the profile | T8, Profile | Error | that placement's elevation and levels | "Go to" | "A1 at 1+050.000 is before the profile's start (1+100.000)." |
| P-05 | A skew of 90° or more (Error); more than 45° (Warning, draft threshold) | T8 | Error (Warning) | that placement's plan | "Go to" | "The skew of S1 is 95°. A skew must be less than 90°." |
| P-06 | A section StationX cannot find | T8, T6, T7 | Error | that placement's points | "Set section to Abutment" when one section name is one letter away; otherwise "Go to" | "P1 uses section 'Bearng pier', which doesn't exist." |
| P-07 | A support without its level data (depth, bearing height, founding level, foundation thickness) | T8 | Error | that support's level comparison only | "Go to" the first missing field | "P2 has no founding level, so its height can't be compared." |
| P-08 | A monolithic support with a bearing height other than 0 | T8 | Warning | | "Set bearing height to 0" | "P2 is monolithic but has a bearing height of 0.400 m." |

#### S: sections

| Id | Rule | Reads | Sev. | An Error blocks | Fix control | Draft wording |
|---|---|---|---|---|---|---|
| S-01 | A point's side and the sign of its dX disagree (R13); dX = 0 agrees with either side | T6 row | Error | the section, and the points of every placement that uses it (R13) | "Set side to Left"; "Change dX to +0.250" | "Point 38 of SEC06 is set to Right, but its dX of -0.250 is to the left." |
| S-02 | An Outer or Void loop with fewer than three distinct points | T6 or the template's shape | Error | the section's outline (drawing, area), never its points | "Go to" | "Loop 2 of SEC06 has two points. A loop needs at least three." |
| S-03 | A loop crosses itself | the shape | Error | the outline | "Go to" the crossing edges | "Loop 1 of SEC06 crosses itself between points 12 and 13." |
| S-04 | A void outside the outer loop, two voids overlapping, or a void with no outer loop | the shape | Error | the outline | "Go to" | "Void 3 of SEC06 lies partly outside the outer loop." |
| S-05 | Two consecutive points coincide | the shape | Warning | | "Go to" | "Points 4 and 5 of SEC06 are at the same place." |
| S-06 | "No." blank or shared within a loop | T6 | Error | the section | "Renumber loop in row order" | "Points 7 and 8 of loop 1 share No. 7." |
| S-07 | A section defined both by points and by a template | T6, T7 | Error | the section | "Go to" each | "Section SECA is defined twice: by points and by a template. Keep one." |
| S-08 | A template StationX does not know; a parameter missing with no default, or outside its range (Error); a parameter the template does not have (Warning: ignored) | T7, the catalogue | Error (Warning) | the section | "Set Top width to 11.900" (the default) when one exists; otherwise "Go to" | "Box girder SECB needs a web thickness." |
| S-09 | Role differs within one loop, or Template within one section | T6, T7 | Error | the section | "Set role to Void" for the minority rows | "Loop 2 of SEC06 mixes Outer and Void." |
| S-10 | A section no placement uses | T6, T7, T8 | Info | | "Go to" | "Section SECX isn't placed anywhere." |

#### L: the level comparison (R14)

| Id | Rule | Reads | Sev. | Fix control | Draft wording |
|---|---|---|---|---|---|
| L-01 | The height from current levels differs from the height in drawing by more than the matching tolerance | T8, Profile, RoadSurface, T3 | Info, never an error (R14; decisions file, defaults) | "Go to" the support | "A1 differs from the drawing by +0.600 m: 7.900 m from current levels, 7.300 m in the drawing." |

A difference within the tolerance is shown as "Matches" in the comparison and is not a finding.

#### R: results

| Id | Rule | Reads | Sev. | Fix control | Draft wording |
|---|---|---|---|---|---|
| R-01 | The result sheets are out of date: the inputs or the calculation version differ from their stamp | the stamp; the current inputs | Warning | "Write result sheets" | "The result sheets are out of date. Write them to match the current tables." |
| R-02 | A result sheet was changed by hand: its values differ from its output fingerprint | the sheet's values | Warning | "Rewrite result sheets" (confirmed) | "StationX Points was changed after it was written." |
| R-03 | No result sheets yet | the workbook's sheets | Info | "Write result sheets" | "No result sheets yet." |
| R-04 | A result sheet's stamp cannot be read | the stamp | Warning | "Rewrite result sheets" | "StationX Report has no readable stamp." |
| R-05 | A sheet with a result sheet's name exists without a StationX stamp | the workbook's sheets | Info | "Go to" the sheet | "A sheet named StationX Report isn't StationX's. Results will go to StationX Report (2)." |

#### W: the workbook's state

W-01 to W-06 are in 3.8 (Protected View, read-only, AutoSave, legacy shared, protected sheet, protected structure).
The shell shows them under its decision D-S4 (`design-shell.md` 19); StationX adds none of its own.

#### I: LandXML import

I-01 to I-09 are in 7.3.

## 6. Results: the Report and Points sheets

### 6.1 Two sheets

R3 names them Report and Points. Their sheet names carry the product's name, "StationX Report" and "StationX
Points" (draft), because plain "Report" and "Points" are common sheet names in engineers' workbooks (the second sample
workbook has a "Points" sheet itself, `facts-geometry.md` 8), and a user's own sheet is never overwritten (6.4).

### 6.2 What each sheet holds

Both sheets open with the same **stamp block** (6.3) in rows 1-9, then their tables. Every table on them is an Excel
table, so a user can filter it and refer to it by name (`StationX_ReportLevels`, `StationX_Points` ...).

**StationX Report**, blocks in this order, each with a title row:

| Block | Columns |
|---|---|
| 1. Summary | counts of errors, warnings and information; one line per output not calculated, with the rule ids that block it |
| 2. Levels at supports | support, station, support type, connection, road elevation, grade behind, grade ahead, offset to the axis, rise at the axis, surfacing, structure elevation, superstructure depth, bearing height, pier top elevation, not calculated |
| 3. Heights at supports (R14) | support, pier top elevation, founding level, foundation thickness, top of foundation, height from current levels, height in drawing, difference (current minus drawing, D4), reading ("Matches" or "Differs"), not calculated |
| 4. Placements | name, station, axis, offset (table sign), skew, section, E, N, section-line azimuth, reference elevation, not calculated |
| 5. Road axis | per element: No., type, start and end station, length, start and end radius, turn, start E, N and azimuth, end E, N and azimuth |
| 6. Profile | per PVI: station, elevation, curve, curve start and end (station, elevation), high or low point, K, grade in, grade out |
| 7. Findings | id, severity, the message as worded at calculation time, table and row |

Blocks 2 and 3 split the level comparison so that each stays legible when printed one page wide; the interface
stages may arrange them otherwise (section 10).

**StationX Points**, one table: placement, placement station, section, loop, role, No., name, side, dX (table sign),
dY, E, N, Z, the point's road station and road offset, not calculated. Order: placements by station (then name), then
loop, then No.; deterministic, so two writes of the same inputs give the same sheet.

Values are written as doubles at full precision and shown through number formats (E, N, Z and levels `0.000`;
grades `0.000%`; azimuths `0.000000`; a handful of formats, since a workbook holds only 200 to 250 custom number
formats, `facts-excel.md` 6.3). A value that could not be calculated is an empty cell with the blocking rule ids in
"Not calculated", never a zero (R4).

### 6.3 The stamp and the two fingerprints

| Row | Label (draft) | Value |
|---|---|---|
| 1 | StationX results | the sheet's identity marker |
| 2 | Project | the project name |
| 3 | Calculated | local time with its UTC offset as text, ISO 8601: `2026-12-03T14:05:12+03:00`, so neither the date format nor the regional date order changes it (`facts-excel.md` 6.5); supplied by the UI layer, since the core has no clock |
| 4 | Input fingerprint | 64 hex digits: the shell's workbook fingerprint of the StationX tables (`design-shell.md` 7.3; 4.3.12) |
| 5 | Output fingerprint | 64 hex digits: SHA-256 of the canonical text of the values on this sheet's tables as read back after writing |
| 6 | Versions | the module version, the calculation version (4.3.11), the table layout version, each template's id and version |
| 7 | Matching tolerance | the tolerance used for "Matches" and "Differs" |
| 8 | Workbook | the workbook's name when written |
| 9 | (note) | "Written by StationX and rewritten whole by Write result sheets. Edits here are lost." (draft) |

- **Out of date** (R-01): the current input fingerprint, or the calculation version, differs from row 4 or row 6.
- **Changed by hand** (R-02): the values read now give another output fingerprint than row 5. The output fingerprint
  is computed from what Excel returns after the write, not from what was sent, so it holds even if Excel stores a
  value differently from the double sent (`facts-excel.md` 3.9).
- **Limit**: the sheets are not locked (R2), so the stamp reveals an accidental edit, not a deliberate one; a stamp
  proves nothing on its own (`facts-excel.md` 6.5).

### 6.4 Rewrite rules

1. Write is explicit and rewrites both sheets whole (R3). It never activates or selects a sheet (`facts-excel.md`
   6.3); it clears Excel's undo list like any write (3.10).
2. A result sheet is StationX's when its name matches and its stamp is readable. It is rewritten without a question
   unless R-02 holds (confirm first). A same-named sheet without a stamp is never touched: the results go to
   "StationX Report (2)" (R-05).
3. **The sheet and its tables are kept**: each table is resized to its new row count and its body overwritten, so the
   sheet's place in the tab order, its page setup and every reference into its tables (`StationX_Points[Z]`) survive.
   Deleting and re-adding the sheet would break every reference into it and lose its page setup, and clearing it with
   the renderer's `ClearSheet` deletes every table on it (`facts-excel.md` 6.3). On the Report, whose blocks are
   stacked, a block that grows or shrinks first inserts or deletes whole sheet rows in the gap below its table, so the
   blocks under it move intact: a whole-row change never splits a table, while inserting cells in only some columns
   does (2.2) (inference; SQ2 checks it). Only when a newer StationX changes a result table's columns is that table
   cleared in place and created again, and the user is told. What a reference into a resized table does is spike
   question SQ2 (12.2), which extends `facts-excel.md` 7.2 question 14.
4. Page setup is applied on every write, between `PrintCommunication = False` and `True` (`facts-excel.md` 6.4).
5. A table's rows are written in blocks (the renderer's block writes, `WorksheetRenderer.cs:299-343`).

### 6.5 Printing

| Setting | Report | Points |
|---|---|---|
| Orientation | landscape | landscape |
| Scaling | one page wide, as many tall as needed (`FitToPagesWide = 1`, `FitToPagesTall = False`, `facts-excel.md` 6.4) | the same |
| Breaks | each block starts on a new page | |
| Print titles | none (several blocks) | the table's header row |
| Header | the project name; the sheet name (`&A`) | the same |
| Footer | literal text written at calculation time, "Calculated 2026-12-03 14:05 · inputs 3f2a9c1b", and "Page &P of &N" | the same |

The calculation time in the footer is literal text, because `&D` and `&T` print the time of printing
(`facts-excel.md` 6.4). The paper size stays the user's.

## 7. LandXML

### 7.1 In phase 1 or not: owner decision D2

| Option | What it means | Effort (estimate) | Risk | Impact | Maintenance |
|---|---|---|---|---|---|
| **A. Reader in phase 1, import as the last piece of phase 1** (recommended) | the reader in the core is built first and used by the tests (R15's Civil 3D export); an "Import LandXML" action that replaces the road axis and the profile comes last, after the editor works | reader and its tests 2.5-3.5 d; the import action 2-3 d plus its design stages | Civil 3D files may carry what phase 1 refuses (other spiral types, station equations, other units); each is refused with a finding, never guessed (7.3) | the road axis arrives exactly as the highway designer drew it, with full precision, instead of dozens of elements typed by hand | one mapping for LandXML 1.2 |
| B. Reader in phase 1 for the tests only; import in phase 2 | R15's test runs in phase 1; users type the axis in phase 1 | 2.5-3.5 d | none for users | typing errors in the axis stay possible in phase 1 | the same mapping, unused by users |
| C. No LandXML in phase 1 | the clothoid is tested by the published examples only (`facts-geometry.md` 7) until phase 2 | 0 d | R15's second test waits | lowest | none |

Why A: R15 needs the reader in any case; the road axis is the input with the most digits and the most room for a
typing error; the concept page already shows "Import LandXML" in the window's action row; and placing the import last
means no editor piece waits for it.

### 7.2 The mapping (if D2 is A or B)

LandXML 1.2 facts are `facts-geometry.md` 6, taken from J-LandXML 1.8 and the InfraModel subset because the official
schema host refused every connection.

| LandXML | StationX | Rule |
|---|---|---|
| `Units/Metric`, `linearUnit` and `elevationUnit` | metres | "meter" only in phase 1; any other unit (the InfraModel schema's `metLinear` enumeration also has millimeter, centimeter, kilometer; Imperial files have their own element) is I-02, nothing imported |
| `Alignments/Alignment` (name, `staStart`) | the road axis | the user chooses one when there are several |
| `Alignment@staStart` | T1 Alignment start station | the measured station of the first point |
| the first element's `Start` ("northing easting") | T1 Alignment start E, N | north first in LandXML: swapped (`facts-geometry.md` 6) |
| start direction | T1 Alignment start azimuth | **computed from coordinates**, never read from `dir`, whose sense of rotation is not stated (`facts-geometry.md` 6): a line from Start to End; a curve perpendicular to Start-Center, turned by `rot`; a spiral from Start to its PI, which lies on the start tangent |
| `Line` | Straight | length from `length`, else from Start and End |
| `Curve` (`crvType` "arc" or absent) | Arc | `radius`; Turn from `rot` ("ccw" Left, "cw" Right); `length` as the arc length; "chord" is I-04 |
| `Spiral spiType="clothoid"` | Clothoid | `radiusStart`, `radiusEnd`, "INF" as blank (infinite); Turn from `rot`; `length`. Any other `spiType` (16 values exist, `facts-geometry.md` 6) is I-05, naming the type |
| `IrregularLine`, `Chain` | none | I-05 |
| `StaEquation` | none | I-09: phase 1 uses measured stations ("the actual measured distance along the geometry ... where no station equations are applied", `facts-geometry.md` 6; the InfraModel schema's `staInternal` is "the station value with no equations applied (staStart + dist)", https://raw.githubusercontent.com/buildingSMART-Finland/InfraModel/main/schema/inframodel-raw.xsd), so drawings with equated stations would not match |
| `Profile/ProfAlign` | T4 | the user chooses one when there are several; `ProfSurf` (ground) is ignored |
| `PVI` | a row with Vertical curve None | "station elevation" |
| `ParaCurve length` | Parabola, Curve length | |
| `UnsymParaCurve lengthIn, lengthOut` | Unsymmetric parabola, Length before PVI, Length after PVI | |
| `CircCurve radius` (and `length`) | Circular, Radius | the radius defines the curve; `length` is only a check, because whether it is horizontal or along the arc is not stated (`facts-geometry.md` 2.3) |
| `Superelevation` | none | not imported in phase 1: LandXML holds critical stations and a full rate, which need attainment rules to become crossfall rows (`facts-geometry.md` 3.2); reading the crossfall from Civil 3D is R12's future direction |

Every printed coordinate is a check, never a definition: radii and lengths define the geometry
(`facts-geometry.md` 6; the AL22 dataset shows that a published file can carry a wrong column, 7.2).

### 7.3 Import rules

| Id | Rule | Sev. | Effect |
|---|---|---|---|
| I-01 | Not LandXML, unreadable, larger than the limit (4.3.14), or carrying a DTD | Error | nothing imported |
| I-02 | Linear or elevation units other than metres | Error | nothing imported |
| I-03 | No alignment, or an alignment without plan geometry | Error | nothing imported |
| I-04 | A curve with `crvType` other than "arc" | Error | that alignment not imported |
| I-05 | An element StationX does not have (a spiral type other than clothoid, an irregular line, a chain) | Error | that alignment not imported |
| I-06 | A gap between consecutive elements larger than 1 mm | Error | that alignment not imported |
| I-07 | A change of direction between consecutive elements (a kink): StationX's elements join tangentially by construction | Error | that alignment not imported |
| I-08 | A printed end point differs from the computed one: 1 to 10 mm Warning, more than 10 mm Error (draft thresholds: published files reproduce to their printing precision, `facts-geometry.md` 7) | Warning or Error | Error: not imported |
| I-09 | Station equations present | Error | that alignment not imported |
| I-10 | No profile in the chosen alignment | Info | the axis alone is imported |
| I-11 | A circular vertical curve's `length` disagrees with its radius beyond 1 mm under both readings (horizontal and along the arc) | Warning | imported from the radius |

### 7.4 The import action

1. "Import LandXML" (draft) opens a file dialog; the file is read by the core (no DTD, no external resolver).
2. With several alignments or profiles, the user chooses one.
3. A preview says what will be replaced ("Road axis: 11 elements, 1+000.000 to 1+970.000. Profile: 6 PVIs.", draft)
   with every I finding; an Error stops here and nothing is written.
4. Confirmed, the import replaces T2's body, the four road-axis start rows of T1 and T4's body (SR-i), then the normal
   read path runs (3.1, 3.5). Offsets, sections and placements are not touched; if the stations move, the checks say what
   that does to the placements.
5. One undo entry in the window restores the three tables as they were.

## 8. Tests

### 8.1 Rules (the repository's, applied to StationX)

- **Written first, watched failing, output kept** (`tests/TESTING.md:9-11`): every piece in section 9 starts with
  its failing tests; for the core that is the vector theories, which fail because the code does not exist yet.
- **Extract the decision, then test the decision** (`tests/TESTING.md:37-40`): every StationX rule lives in the
  pure core or in the UI layer's pure classes; only the host's COM calls are untested by code.
- **One failure test per external resource** (`tests/TESTING.md:76-80`): Excel saying no (busy, conflict, refused,
  protected) is tested against the shell's fake workbook session in the UI tests, and by hand in Excel (8.9).

### 8.2 Test projects

| Project | Target | References | Holds |
|---|---|---|---|
| `tests/StationX.Core.Tests` | `net8.0` and `net48`; the `net48` run in x86 and in x64 | `mbi.stationx.core` by `ProjectReference`, the first production library a test project can reference instead of linking files (`facts-ui-build.md` 5.4) | vectors, properties, edge cases, golden projects, reader, checks, migrations, LandXML |
| `tests/StationX.Ui.Tests` | `net48` | `mbi.stationx.ui`, `mbi.platform` | issue-to-finding mapping (every rule id has words, subjects, blocks and a fix); `ValidateAsync` on snapshots; the result-sheet writer and the project creation against the shell's fake workbook session (conflict, busy, a refused write, a hand-edited result sheet) |

Both use the repository's xUnit set (xunit 2.9.2, `tests/Core.Tests/Core.Tests.csproj:13`; `facts-ui-build.md` 6.1).
CI runs every `tests/**/*.csproj` with `dotnet test` (`facts-ui-build.md` 6.3) and, on `main` since `b3a4b11`, each
project must prove it ran tests (`design-module-system.md` 0.3). The x86 run of the `net48` target needs one more
invocation with an x86 test platform; how the hosted runner takes it is checked by the first piece (unverified). Why
three runtimes: the add-in runs in 32-bit and 64-bit Excel on .NET Framework, whose 32-bit JIT is not the one `net8.0`
uses (`facts-geometry.md` 9.4); the size of any difference was not measured, so it is measured, not assumed.

### 8.3 Test vectors

The ten files of `out/stationx-design/geometry/vectors/` (105 cases, 1906 comparisons; `facts-geometry.md` 9) move
into `tests/StationX.Core.Tests/vectors/` unchanged, with their schema `stationx-geometry-vectors/1`.

- One data-driven theory per file; each case runs from its inputs only and every expected field is compared with
  its tolerance kind (length 1e-6 m, angle 1e-9 rad, grade and curvature relative 1e-9 with floors, coefficient
  relative 1e-9; `facts-geometry.md` 9.3). A case whose expected value is an error passes only when the core reports
  that outcome, never by extrapolating.
- Sources: analytic (60-digit references), published (J-LandXML p.63, AL22 alignment 1, WSDOT as a loose check), and
  the two sample bridges as test examples (R7).
- The generator scripts stay in the study folder: they read the owner's sample workbooks, which never enter the
  repository. The repository is private (checked with `gh repo view`, 2026-12-03); the two sample files hold the
  owner's real project numbers, which R7 allows as test data, and they would go with the repository's history if it
  were ever made public (section 12).

### 8.4 The two sample bridges as golden projects

Each bridge is typed as StationX's eight tables (raw grids in a JSON fixture, the way a user would type them:
sides as words, offsets with the table sign, skews explicit), built from the `model` block of its vector file. The
whole pipeline runs on it: reader, calculation, the Report and Points grids. Expected values are the vector files'
model values; the workbooks' own numbers are carried as information, never asserted (`facts-geometry.md` 8 explains
each residual). The SEC06 case must end blocked by S-01 with every other output computed.

### 8.5 Property tests

Seeded generators written in the test project (a fixed list of seeds, 200 cases per property, the seed printed on
failure), so no new package is needed. FsCheck.Xunit 3.6.0 (BSD-3-Clause; .NET Framework 4.6.2 and .NET Standard
2.0; it brings FSharp.Core and depends on `xunit.extensibility.execution` 2.4.1 to below 3.0, so it fits xunit 2.9.2;
https://www.nuget.org/packages/FsCheck.Xunit) is the step up if shrinking a failing case to its smallest form proves
needed.

| Property | Generator | Catches |
|---|---|---|
| Forward then inverse returns (s, v) within 1e-6 m | random alignments of 1-12 elements of every kind; random s in range; v with \|κv\| < 0.9 | inverse and element-lookup errors |
| Position and heading are continuous at every element end | the same alignments; s = end ± 1e-7 m | a wrong start state carried into the next element |
| Heading changes by ∫κ ds; the chord length from fine steps converges to the station difference | the same | curvature or length mistakes, a clothoid's rate |
| A rigid motion of the start moves every point rigidly | translations up to 1e7 m, rotations of the start heading | dependence on absolute coordinates (the local origin) |
| Mirroring every curvature mirrors the plan about the start tangent | the same | a sign mistake on one turn direction |
| A reverse clothoid typed as two rows meeting at an infinite radius equals the single element of the core | random κ1 < 0 < κ2 | the table's one-turn mapping (1.4) |
| Elevation continuous everywhere; grade continuous except at angle points | random valid profiles of every curve type | a curve's end not on its grade line |
| Crossfall rise linear in offset on each side of the crown and continuous at it; rows reproduced at their stations | random rows of both shapes | the crown's position, the side mapping |
| Orthogonal section: each point's road station equals s and its offset d + dX exactly | random placements | the placement frame |
| Shear: Z - Z_ref - dY equals surface(P) - surface(B) | random placements and skews | the method (`facts-geometry.md` 4.2) |
| Level identities: height from current levels = structure - depth - bearing - (founding + thickness) | random support data | the level comparison |
| The input fingerprint (the shell's function, tested in the platform's tests and listed here because the stamp rests on it): unchanged by row order, column order and extra columns; changed by any one value moved by one unit in the last place; equal under `en-US`, `de-DE`, `ar-EG` | random grids | a stamp that says "out of date" for nothing, or misses a change |
| Fixes clear their issue: applying a fix's writes to the grid and reading again removes it | random broken rows of every fixable rule | a fix control that does not fix |

### 8.6 Edge cases (each a named test, written before the code it tests)

| Case | Expected |
|---|---|
| A station exactly at an element end, at the alignment's start and end; 0.5e-9 m beyond the end; 2e-9 m beyond | both sides agree in position and heading; curvature from the element ahead; inside the slack accepted; beyond it `OutsideRange` (4.2) |
| A zero-length element; an element of 1e-6 m | H-03 blocks the road axis; the tiny element computes without a division by zero |
| A clothoid from radius A to radius B: egg-shaped both ways, R 5000 to R 4999, a spiral angle of π/2 | the vectors `H-CLO-L300-L250`, `H-CLO-L250-L300`, `H-CLO-L5000-L4999`, `H-CLO-0-L50-90DEG` |
| A section with voids: one outer loop and two voids; a void touching the outer loop; a void outside; a void with no outer loop; two voids overlapping | area = outer minus voids; S-04 in the broken cases, blocking the outline but never the points |
| A point on the axis: dX = 0 with side Left, Right or blank | no S-01; E, N = the axis point; Z = Z_ref + dY |
| A mismatched side and offset (SEC06 point 38) | S-01 blocks SEC06 and its placements' points; everything else computes; each of its two fixes clears it |
| A curve ending exactly at the neighbouring PVI; an angle point | allowed (`V-PROFILE-C`); at the angle point the grade behind and ahead differ, the elevation is single |
| A station exactly at a profile or crossfall row, at a curve's start or end | the row's values; continuity |
| A one-slope row next to a two-slope row | interpolated as two slopes (`facts-geometry.md` 3.1) |
| An offset reaching the centre of curvature | A-05 |
| A skewed section across an element end | the vector `section_placement.json` case with -15° |
| A point before the start, after the end, at a centre of curvature | `OutsideRange`, `OutsideRange`, `Ambiguous` (`AL-INVERSE-OUTSIDE`) |
| An empty table; blank rows; a user's extra column; columns reordered; rows sorted | no finding for blank rows; T-04 Info for the column; identical fingerprint and results after reordering and sorting |
| "12,5" as text; an error cell; a formula, in automatic and in manual calculation | C-01 with its single-reading fix; C-03; no issue, then C-05 |
| Layout version missing, older, newer | T-05, T-06 with in-memory migration, T-07 |
| A name already used in the workbook at creation | nothing created; the finding names the clash |

### 8.7 Golden results

The Report and Points grids produced for each golden project (8.4) and for one synthetic project that uses every
element, curve, shape and section kind are stored as JSON beside the tests. A test compares the full pipeline's
grids with them. They are regenerated only by an explicit tool, never by the tests, and every change to them is read
in its pull request.

### 8.8 Budget test

A synthetic project at phase 1's upper size (50 elements, 30 PVIs, 100 placements of 40 points, a third of them
skewed) is read, checked and calculated; the time is reported in CI and asserted (100 ms, an estimate to be
confirmed) only on the owner's machine, where the number means something.

### 8.9 What code cannot test, and how it is tested

- **The Excel layer**: the spike (section 12) turns into a written test script, run by hand in 32-bit and 64-bit
  Excel before each StationX release: create a project, edit in the window, edit by hand in every way of
  `facts-excel.md` 2.3, Protected View, read-only, AutoSave, a protected sheet, Write, rewrite, print preview.
- **The window**: through the gallery harness the profile names (PR #99; `harness-study.md` 10-11), state by state,
  with the sample bridges as real data (section 10).
- **The six mutations** of `facts-geometry.md` 9.4 (crossfall side flipped, clothoid ordinate scaled, skew sign
  flipped, unsymmetric made symmetric, circle replaced by parabola, the workbooks' skew rule) are applied once by
  hand to the C# core in a scratch branch when the core lands; the pull request records that each turns the vectors
  red, as the Python check did.

## 9. The delivery plan

### 9.1 How the pieces are cut

The owner builds piece by piece. Each piece below is one change that merges on its own (split further when it
passes the review skill's split threshold), starts with failing tests whose output is kept (`tests/TESTING.md:9-11`),
shows the owner something real when it lands, and passes the review gate of Xadd-in's review profile before the
owner merges. Interface pieces go through design-the-experience's stages 1 to 6 (profile, reference map, gaps closed,
mock-up in the real harness, critical review, the owner's confirmation) before any of their code is written.
Check Clearance is not in phase 1 (R6).

### 9.2 What StationX waits for (owned by other designs)

| Id | Prerequisite | Owner | Needed by |
|---|---|---|---|
| X1 | Xadd-in's design-the-experience profile (open as PR #99) | the profile's PR | every interface piece beyond stage 1 |
| X2 | The gallery harness, its first PR (`harness-study.md` 11) | the harness | SX-6, SX-7, SX-9 mock-ups |
| X3 | The Excel spike: `facts-excel.md` 7.2, with this design's additions (section 12) | the spike | SX-5 |
| X4 | The module system's first piece: the Module tab and toggle, the descriptor, loading on first press, the guard | `design-module-system.md` | SX-5 onward |
| X5 | The shell in `mbi.platform`: window, regions, editing infrastructure, drawing host | `design-shell.md` | SX-6, SX-7 |
| X6 | The Excel implementation of the shell's workbook interfaces and the result-sheet helpers, with requests SR-a to SR-l (3.9) | `design-shell.md` 7 and D-S7; `design-module-system.md` 1.5 | SX-5 |

### 9.3 The pieces

Estimates are working days for one developer who knows the code, and every one is an estimate.

| Piece | Scope | What the owner sees when it lands | Tests and definition of done | Depends on | Estimate |
|---|---|---|---|---|---|
| **SX-1 Core geometry** | the `mbi.stationx.core` project (BCL only; targets `net48` and `net8.0`, C# 7.3, so the add-in uses the first and the `net8.0` tests the second without the unverified `net8.0`-references-`net48` path, `facts-ui-build.md` 5.4); horizontal alignment with the inverse, profile, road surface, secondary axes, placement, level comparison (4.3.1-4.3.5, 4.3.7, 4.3.8); `tests/StationX.Core.Tests`; the x86 run in CI | the CI log: 105 cases and 1906 comparisons passing on `net8.0`, `net48` x64 and `net48` x86; the two bridges' support tables of `facts-geometry.md` 8.2-8.3 regenerated by the C# core in the pull request | every vector file; the geometry properties and edge cases of 8.5-8.6; the six mutations recorded (8.9); CI green with a non-zero count | none: it can start now | 4-6 d (the port, 3-5 d by `facts-geometry.md` 9.5, plus the projects and CI) |
| **SX-2 Sections and templates** | points in loops, the shape rules (S-02 to S-05), the template interface and catalogue, the first templates (D5) | outline pictures (written by the tests as SVG) of SEC06 typed as loops and of each template at its default and extreme values, attached to the pull request | shape properties; voids edge cases; each template's points against a hand-typed equivalent; templates at their parameter limits | SX-1 | 3.5-5 d with two templates (shapes and rules 1.5-2 d, each template 1-1.5 d) |
| **SX-3 Project model** | schema v1, `TableFrame`, the reader, the checks of section 5 (T, C, G, H, V, X, A, P, S, L), the availability graph, the project calculation, migrations (the mechanism, tested with a test-only step) | for each sample bridge, typed as the eight tables: the Report and Points grids as files and the findings list (S-01 on SEC06 and its blocks; L-01 at A1 and A2; V-08 at bridge 2's angle point) | golden projects (8.4, 8.7); every rule's positive and negative case; fixes clear their issue; cultures | SX-1, SX-2 | 5-7 d |
| **SX-4 LandXML reader** | 4.3.14 and 7.2-7.3 (if D2 is A or B) | the J-LandXML p.63 example reproduced to 1 µm from a fixture recreated from its published values; later the owner's Civil 3D export compared with its coordinate table (R15) | the published example; a write-then-read round trip of `alignment.json`'s axis; each I rule; a file with a DTD refused | SX-1 | 2.5-3.5 d, plus 0.5 d when the owner's export arrives |
| **SX-5 StationX in the workbook** | in `mbi.stationx.ui`: the schemas mapped to the shell's `TableSchema`, `ValidateAsync` wired to the core (3.5), creating a project (2.9), "Upgrade tables" (2.8), the result-sheet writer with stamp, resize-and-overwrite and page setup (section 6); exercised from a Debug-only developer command until the window exists, following the existing Developer-build-only console group (`facts-host.md` 6.4) | a recorded run of the Excel test script (8.9) in 32-bit and 64-bit Excel: the tables created, a hand edit detected and checked, both result sheets written and rewritten, the stamp, a print preview | `ValidateAsync` and the writer against the shell's fake workbook session (UI tests): conflicts, busy, a refused write, a hand-edited result sheet; the written Excel test script and its first record | X3, X4, X5 (its editing part), X6, SX-3 | 4-6 d |
| **SX-6 The StationX window** (interface) | the window content: sections, editing grids, action row, status items, the checks list with every fix wired, the empty state and New project, Write, Upgrade tables | at stage 4: the mock-up of every state at every size and theme, in the gallery, with the sample bridges' real data; after the build: the window editing the sample project in Excel | stages 1-6 first; then harness scenarios for every state, the contrast of every state colour, every action's command, the UI tests of SX-5 | X1, X2, X5, SX-5 | stages 4-6 d; build 8-12 d |
| **SX-7 Drawings** (interface) | plan, longitudinal section and cross-section as scene builders from the results (pure, in `mbi.stationx.ui`), drawn by the shell's GDI+ renderer in local double coordinates | at stage 4: the three drawings of both sample bridges in the gallery; after the build: the same in the window, following edits | the scenes as data (element counts, extents, the local origin applied before `float`); harness pictures | SX-3, SX-6, X5's drawing host | stages 2-3 d; build 5-8 d |
| **SX-8 LandXML import** (interface; only if D2 is A) | 7.4: file choice, alignment and profile choice, preview, confirm, replace, one undo entry | at stage 4: the preview with the J-LandXML file and with a file that has an Error; after the build: the owner's Civil 3D file imported into a project | stages 1-6; the replace path against the shell's fake workbook session; one undo restores the three tables | SX-4, SX-6 | stages 1-2 d; build 2-3 d |
| **SX-9 Release readiness** | the Excel test script run in 32-bit and 64-bit Excel; the module's size and start-up budgets; its kill-switch row; the schema description generated from the code into the repository's documentation; the release note | the release candidate's record: script results, sizes, start-up times | the module system's budget checks; the script fully passed | all above | 2-3 d |

Order: SX-1; then SX-2 and SX-4 in parallel; SX-3 after SX-2; SX-5 once X3 to X6 exist; SX-6 once X1, X2 and X5 exist;
then SX-7, SX-8 and SX-9. StationX's own total, excluding the prerequisites X1 to X6 (estimate): 43 to 64.5 working
days with D2 A (SX-4 and SX-8), 40 to 59.5 with D2 B (SX-4 only), 37.5 to 56 with D2 C (neither).

### 9.4 Not in phase 1

Check Clearance (R6); exports (DXF, IFC) and the export-order decisions (decisions file, "Deferred"); editing inside
the drawings; what happens between two placements (a step or a linear transition, decided with 3D and IFC); reading
the crossfall from Civil 3D (R12's future direction); licensing tiers (before release, decisions file).

## 10. Interface intake (stage 1 of design-the-experience)

Xadd-in has no design-the-experience profile at `b3a4b11` or on `main`; one is open as PR #99 (2026-12-03). The
skill stops before stage 2 without a profile ("A project with no profile has no design system on record",
`C:/Users/Muham/.claude/skills/design-the-experience/SKILL.md`, introduction), so StationX's interface work stops
here. The window itself (frame, sidebar, pane, status bar, finding cards, the editing grid as a component) is the
shell's surface, whose intake is `design-shell.md` 18; this intake covers what StationX adds.

### 10.1 The surfaces and flows

| # | Surface | What StationX contributes | Owner of the surface |
|---|---|---|---|
| 1 | The StationX group in the hidden Module tab | its group, its "StationX" button and icon | the module-system design (the tab, its toggle beside "Repository", the group) |
| 2 | The StationX window's content | sections derived from the data model (proposal for stage 2, not a layout): Project (T1), Road axis (T2), Bridge axis (T3), Profile (T4), Road surface (T5), Sections (T6, T7), Placements (T8); then Review: Checks, Levels (R14), Points. Pane tabs: Plan, Longitudinal section, Cross-section | StationX inside the shell |
| 3 | The editing grids | one per table, with the columns of 2.3, their units, choice lists and computed columns (for example an element's start station) | StationX's columns on the shell's grid |
| 4 | Actions | New project (empty state), Write result sheets, Upgrade tables (older layout), Import LandXML (only if D2 is A); no Calculate (3.5, SR-k) | StationX |
| 5 | Status items | results up to date, out of date or not written (R-01, R-03); last calculated | StationX inside the shell's status bar |
| 6 | Findings | every rule of section 5 with its words, subjects and fixes | StationX on the shell's cards |
| 7 | The drawings' content | what each drawing shows (axes, stations, supports, sections, the level difference as information, conflicts) and its legend roles; the canvas, zoom and print are the shell's | StationX on the shell's drawing host |
| 8 | The input sheets | sheet names, titles, the line under each title, headers, number formats, choice lists, tab colour (2.2-2.5) | StationX, in Excel |
| 9 | The result sheets | the stamp block, the blocks and columns, formats, print setup (section 6) | StationX, in Excel |

Flows: create a project; type the road axis, profile, surface, bridge axis, sections and placements; edit a value;
apply a fix; see a manual edit arrive and be checked; read the level comparison; upgrade an older project; write and
rewrite the result sheets (and the confirmation for a hand-edited one); print them; import a LandXML axis and profile
(D2 A). Users: bridge engineers designing or checking in Excel, and colleagues who receive the file and read it
without the tool (R1).

### 10.2 The study record and what it links

No study record exists in the repository yet; the open profile (PR #99, its section 6) puts studies in "one milestone
per plan, in this repository". Read for this intake: the decisions file and the concept page with its data
(`out/stationx-concept/`); `facts-excel.md`, `facts-geometry.md`, `facts-host.md`, `facts-ui-build.md`,
`harness-study.md`, `design-shell.md`, `design-module-system.md` (`docs/stationx/`); the skill and its profile
template; Supabase's copywriting guide at the pin.

### 10.3 Open PRs and studies that touch it

Listed with `gh pr list` on 2026-12-03:

| PR or study | Touches | Effect on StationX's interface |
|---|---|---|
| #99 design-the-experience profile | the base of every stage after 1: Supabase at the pin, the source ranking, the gallery as the harness, sizes, themes, the writing guide | StationX waits for it |
| #98 record-it profile | where the study is recorded | the study record follows it |
| #33, #79, #80 first-run setup group | `mbiXRibbon.cs`, `mbiXRibbon.Designer.cs`, where the Module tab and StationX's group will go | surface 1 waits for them (the module-system design sequences it) |
| #64, #58, #52 | none of StationX's files | none |
| `design-shell.md` (in progress) | the window, the editing grid, findings, drawing host; decisions D-S1 to D-S7 | StationX's states follow D-S1 (one window per workbook), D-S3 (busy), D-S4 (files that cannot keep a write), D-S5 (Excel's undo) |
| `design-module-system.md` (in progress) | the Module tab and group, loading, access | surface 1 |
| `harness-study.md` (complete) | the gallery, stage 4's harness for WinForms surfaces | surfaces 2-7 |
| Oxygen v0.1 (steps 3-4 to come) | tokens as generated C# | colours and sizes at stage 4 |

Verdict: StationX's surfaces collide with nothing being built today, but they cannot leave stage 1 until PR #99
merges and the shell's API is settled (requests SR-a to SR-l).

### 10.4 What draws it today

StationX has no code at `b3a4b11`. The nearest precedents:

- Worksheets written with titles, tables and formats: the export engine's banners and footers
  (`mbiXaddin/Infrastructure/Engines/ExportEngine.cs:1025-1156`), its number formats by data type (`:821-835`), its
  list validation (`:909-994`), and the renderer's table creation (`WorksheetRenderer.cs:349-410`).
- Severity: Xadd-in's `ValidationSeverity` Info, Warning, Error, Critical (`mbiXaddin/Core/Validation/Validation.cs:32-45`).
- Words: the commands' voice rules (`mbiXaddin/Core/UI/CommandDialogCopy.cs:13-17`).
- Surface 1's pattern: the Repository toggle in RateX > Profile, which leaves the tab before hiding it and activates
  it when shown (`mbiXaddin/mbiXRibbon.cs:1296-1314`; the toggle and the hidden tab in
  `mbiXaddin/mbiXRibbon.Designer.cs:226-230` and `:428-435`). The Module toggle follows it through one shared helper,
  which is the module-system design's work.
- The window's elements: `design-shell.md` 18.2, element by element.
- The concept page (`out/stationx-concept/template.html`) is an HTML approximation for discussion, not a mock-up; its
  sections (Axis, Profile, Supports, Sections; Checks, Results), its "Calculate" action and its single "Road surface"
  table are inputs to stage 2, not decisions.

### 10.5 The states StationX adds to the shell's list

- Real data (R7): bridge 1 (a straight; SEC06 blocked by S-01 at point 38; A1 and A2 differ from the drawing by
  about +0.600 m, P1 and P2 match) and bridge 2 (a left arc; five explicit skews; an angle point, V-08; A1 and A2
  differ by +0.872 and +0.614 m) (`facts-geometry.md` 8).
- A new project with nothing typed (every input finding at once, each with its fix); a project with one finding of
  every rule; an older layout (read-only, "Upgrade tables"); a newer layout (read-only, no calculation).
- Results not written, up to date, out of date, changed by hand; a result sheet name taken by a user's sheet.
- An edit waiting for Excel (D-S3); a read-only file and AutoSave on (D-S4).
- The longest names (a project name, an axis name, section ids), Arabic text in project and axis names inside the
  English window, stations shown as kilometre and metre (`2+429.020`).
- The budget-size project (8.8): a hundred placements, thousands of points.
- In Excel: the eight input sheets just created; a table renamed by hand and found again (T-01 with its fix); the
  result sheets printed.

### 10.6 Where intake stops, and what stage 2 needs first

Stage 2 maps every element to the design system at the pin through the profile; it needs PR #99 merged, the shell's
components (`design-shell.md` 18.2 lists candidate Supabase components, all pending the profile) and, for surfaces 8
and 9, a harness for worksheets: the gallery cannot draw an Excel sheet, so the profile must name Excel's development
build and say how each state is reached there (the skill allows the host application as a harness when the profile
says so). Every word in this design is a draft for that stage.

## 11. The owner's decisions

One question each, to be asked one at a time in the owner's language; the options are listed with the recommended
one first and marked, with the reason in a line, then their effort (estimate), risk, impact and maintenance. D3 and
D4 were found by `facts-geometry.md` (10.1) and are carried here so that every StationX decision is in one place.
Decisions that belong to the shell (D-S1 to D-S7: one window per workbook, sharpness, busy edits, files that cannot
keep a write, Excel's undo, the tab strip, where Excel code lives) are asked by `design-shell.md` and not repeated.

### D1. Where do the StationX input tables sit in the workbook?

- **A. One sheet per table, eight tabs sharing one colour (recommended).** Only this layout lets a filter or a deleted
  row touch nothing but its own table, and R2 makes manual edits first-class (2.2).
- B. All tables on one sheet, side by side: R1's wording, "on a sheet", taken literally.
- C. All tables on one sheet, stacked.

| Option | Effort (estimate) | Risk | Impact | Maintenance |
|---|---|---|---|---|
| A | none extra: creation is the same size | eight tabs in the user's workbook; copying a project selects eight sheets | every Excel action stays inside its table; each table prints alone | none |
| B | 0.5-1 d for a warning when one change alters several tables | a filter hides the rows of every other table on those sheet rows (community report, 2.2); deleting or inserting a sheet row changes every table crossing it, possibly off screen (inference; spike) | one input tab; the project copies as one sheet | that warning |
| C | 1-2 d to order the tables so that inserts never split a wider table | Excel refuses an insert that would move part of a wider table below (community report, 2.2); typing below a table cannot grow it once the gap is used | one input tab | the order to recheck whenever a layout version changes a table's width |

### D2. Is LandXML import of the road axis and profile in phase 1?

- **A. Yes: the reader first, used by the tests, and the import action as the last piece of phase 1 (recommended).**
  R15 needs the reader anyway, the axis is the input with the most digits to type, and placing the action last means
  nothing waits for it (7.1).
- B. The reader only, for R15's test; the import action in phase 2.
- C. No LandXML in phase 1.

| Option | Effort (estimate) | Risk | Impact | Maintenance |
|---|---|---|---|---|
| A | reader 2.5-3.5 d; action 3-5 d with its design stages | Civil 3D files with features phase 1 refuses (spiral types other than clothoid, station equations, units other than metres), each refused with a finding | the axis arrives as the highway designer drew it, at full precision | one LandXML 1.2 mapping |
| B | 2.5-3.5 d | none for users | axes are typed by hand in phase 1 | the same mapping |
| C | 0 d | R15's second test waits for phase 2 | clothoids tested by published examples only | none |

### D3. In the StationX tables, is a signed lateral offset positive to the right or to the left?

Carried from `facts-geometry.md` 10.1 item 1. It applies to a section point's dX and to a secondary axis's offset.

- **A. Positive to the right, looking toward increasing stations (recommended).** A cross-section is drawn looking
  toward increasing stations with the right side on the right, and the second sample workbook works that way.
- B. Positive to the left, as the core computes (and as IFC 4.3 signs curvature), with no conversion.

| Option | Effort (estimate) | Risk | Impact | Maintenance |
|---|---|---|---|---|
| A | the same: one class converts (`TableFrame`, 4.3.10) | a sign conversion to keep right, held by the vectors and properties (8.5) | offsets read like the drawing | none |
| B | the same | a positive dX on the left side of every drawing | no conversion | none |

### D4. Is the level difference shown as "current minus drawing" or "drawing minus current"?

Carried from `facts-geometry.md` 10.1 item 2.

- **A. Current minus drawing (recommended).** A positive number means the pier must be taller than drawn, which is
  how "the difference from the designer's height" reads.
- B. Drawing minus current, the sign the sample workbooks show (A1 -0.872 m in the decisions file).

| Option | Effort (estimate) | Risk | Impact | Maintenance |
|---|---|---|---|---|
| A | 0 d | users of the old workbooks see the opposite sign | the Report's difference column | none |
| B | 0 d | none for those users | the same | none |

### D5. Which section templates come first?

R11 left this to the piece's design.

- **A. A deck slab with cantilevers and a box girder of one or more cells (recommended).** Together they cover the
  shapes of both test bridges: the second sample's sections are a solid core with cantilevers (8 points:
  `sample_bridge2.json`, case BRIDGE2-SECTION-A1), and the first sample's SEC06 (34 points, `facts-geometry.md` 8.4)
  reads as an outer loop with two voids in the concept page's table (`out/stationx-concept/template.html:544`;
  unverified against the workbook).
- B. The box girder alone.
- C. An I-girder deck (precast girders under a slab) first.

| Option | Effort (estimate) | Risk | Impact | Maintenance |
|---|---|---|---|---|
| A | 2-3 d | each template's parameters, and which of its points follow the crown, need the owner's engineering review (`facts-geometry.md` 4.3) | the two common deck shapes without typing points | two templates with their tests and versions |
| B | 1-1.5 d | the same, once | slabs typed as points | one |
| C | 1.5-2 d | several girders and a slab make several loops; the samples do not test it | precast decks first | one |

Any shape no template covers can always be typed as points (R11).

### D6. Does R13's rule (the side and the signed offset both kept, and an Error when they disagree) apply to other offsets too?

- **A. Also to secondary-axis offsets (the bridge axis), not to the crown offset (recommended).** The bridge axis's
  offset places every support; a sign typo there puts the bridge axis on the wrong side of the road (8.50 m away in the
  second sample), and only a Side column turns that into an Error. Crown offsets are usually 0 and repeat on every
  crossfall row.
- B. To every lateral offset, the crown offset included.
- C. Only to section points, as R13 says.

| Option | Effort (estimate) | Risk | Impact | Maintenance |
|---|---|---|---|---|
| A | 0.5 d (A-02 and its column) | one more Error to resolve when side and sign disagree; its two fixes make it one press | "Right 4.250" reads at a glance | small |
| B | 1 d | the same, on every crossfall row | the same for crowns | small |
| C | 0 d | a sign typo in the bridge axis's offset stays silent until someone compares with the drawings | none | none |

### D7. May a section carry loose points beside its outer loop and voids?

- **A. Yes: a third role, "Point set", for points placed like section points that are not an outline (bearings, kerb
  lines, setting-out points), with no outline checks on them (recommended).** Such lists exist: the first sample's
  SECA list closes its outline at point 16 and continues with six points inside it that form no plausible loop
  (`sample_bridge1.json`, case BRIDGE1-SECTION-A1; inference from their coordinates), and without the role they would
  have to be typed as false loops that fail the outline checks.
- B. Loops only, as R11 says.

| Option | Effort (estimate) | Risk | Impact | Maintenance |
|---|---|---|---|---|
| A | 0.5 d | outline points typed as a point set lose the outline checks (the drawing shows them as dots, which reveals it) | bearing and setting-out points on the Points sheet | small |
| B | 0 d | loose points typed as fake loops, or as one-point sections | none | none |

### D8. One StationX project per workbook, or several?

- **A. One (recommended).** Mailing a bridge is mailing its file (R1); no table needs a project key; a later layout
  version can add a project key with a default (2.8), so the way to several stays open.
- B. Several projects in one workbook, every table keyed by project.

| Option | Effort (estimate) | Risk | Impact | Maintenance |
|---|---|---|---|---|
| A | 0 d | an engineer with many bridges keeps many files | simplest tables and window | none |
| B | 3-5 d (a key column in every table, a project picker, results per project) | rows of two projects mixed by a sort or a paste | one file per interchange | the key in every rule |

## 12. Risks and spike questions

### 12.1 Risks

| # | Risk | At stake | What holds it |
|---|---|---|---|
| SX-R1 | A plain read may clear Excel's undo list (undocumented; `facts-excel.md` 3.1, spike question 2). Then the shell's re-read after every manual edit would take Ctrl+Z away from every manual edit while a window is open | R2 (re-read at once; Excel's undo for manual edits) | the spike first; then D-S5 asked again with the fact (`design-shell.md` 7.4) |
| SX-R2 | Under D1 B, a filter or a whole-row edit on the input sheet changes or hides other tables, possibly off screen | R2 (the tables are the single truth) | D1 A; under B a warning when one change alters several tables |
| SX-R3 | A bridge-axis offset typed with the wrong sign mirrors every support | coordinates | D6 A |
| SX-R4 | Civil 3D files carry what phase 1 refuses (other spiral types, station equations, other units) | D2's value | every refusal names what it found (I rules); typing stays possible |
| SX-R5 | The 32-bit .NET Framework JIT may round differently from `net8.0`; the size was never measured (`facts-geometry.md` 9.4) | precision on 32-bit Excel | the vectors on `net48` x86 and x64 as well as `net8.0` (8.2) |
| SX-R6 | The sample-bridge fixtures hold the owner's real project numbers; the repository is private today, and the files would go with its history if it were made public | the owner's clients' data | R7 allows them as test data; they are never shipped (2.9); the owner knows before they are committed |
| SX-R7 | A user's formula pointing into a result table keeps working after a rewrite (6.4), but its row may then be another point | downstream sheets | rows written in a deterministic order (6.2); the Report's note says rows move when inputs change |
| SX-R8 | A template's points may not match how the owner's offices draw that deck (which points follow the crown, cantilever ends) | templates' trust | the owner reviews each template's outline pictures (SX-2) before it merges |
| SX-R9 | Formulas in input cells give stale values in manual calculation and raise no `Change` when they recalculate (`facts-excel.md` 3.7, 2.3) | the snapshot's truth | C-05 Warning in manual calculation, with "Convert to values"; the activation re-read |
| SX-R10 | Header text is the lookup key (2.8); translating headers later would break lookup | file compatibility | a later layout version may add aliases per header; headers stay English in phase 1 |
| SX-R11 | The 100 ms budget is an estimate, unmeasured on large projects or slow machines | responsiveness | the budget test (8.8); only the calculation moves if it fails |
| SX-R12 | The shell design declines a request (SR-a to SR-l) | StationX's schedule | each has a workaround with a cost: a synthetic single key column for SR-a (one more visible column per table), fixes as plain navigation for SR-c, duplicated findings filtered by StationX for SR-d |
| SX-R13 | The two parallel designs and this one name the workbook seam differently (`IWorkbookGateway`, `IWorkbookSession` and `ITableStore`) | the build of X6 | 1.2: this design uses the shell's names; one reconciliation pass picks the final ones |

### 12.2 Spike questions StationX adds

The Excel spike is `facts-excel.md` 7.2 (17 questions, 4 to 6 working days plus about 1 for co-authoring, an
estimate there). StationX depends most on questions 2 (what clears the undo list), 4 (when `SheetChange` arrives),
8 (`Value2` shapes), 10 (the fingerprint on both bitnesses), 11 (cost per change and per re-read), 12 (table identity
across copies) and 14 (result sheets). It adds:

| # | Question | Test | Decides |
|---|---|---|---|
| SQ1 | Copying all eight StationX sheets at once into another workbook (D1 A): do table names, markers and headers survive, with and without StationX tables already there? | copy into an empty workbook and into one with a StationX project; list names, comments and headers | 2.4, 3.7 |
| SQ2 | A formula on another sheet pointing into a result table: what does it show after the table is resized and overwritten (growing and shrinking), and after a delete and re-create? Do whole sheet rows inserted or deleted between two stacked tables move the lower one intact? | `=INDEX(StationX_Points[Z],5)` and `=SUM(StationX_Points[Z])` before and after each; two stacked tables with a gap | 6.4 |
| SQ3 | Does a column's list validation extend to rows added by `ListRows.Add`, by typing below the table and by a paste? Does a paste bypass it? | each way, in 32-bit and 64-bit Excel | 2.5 |
| SQ4 | Only if D1 B: what exactly happens to each side-by-side table on a whole-row delete, a whole-row insert and a filter? | three tables side by side | D1 |
| SQ5 | Does a double written through `Value2` come back bit-identical, including values with 17 significant digits? | write and read 10,000 random doubles | 3.4 (the read-back after a write), 6.3 (output fingerprint) |
| SQ6 | How long does creating the eight tables with formats, lists, widths and frozen panes take? | time it, in both bitnesses | 2.9 (a creation budget) |
| SQ7 | Can GitHub's `windows-2022` runner run the `net48` tests as x86? | one CI run with an x86 test platform | 8.2 |

## 13. Sources

### 13.1 Code (Xadd-in at `b3a4b11`, read with `git show b3a4b11:<path>`)

- `mbiXaddin/mbiXRibbon.cs:1296-1314`; `mbiXaddin/mbiXRibbon.Designer.cs:226-230`, `:428-435`
- `mbiXaddin/Infrastructure/Engines/WorksheetRenderer.cs:44-48`, `:50-52`, `:58-98` (`:58-63`), `:201-203`,
  `:228-230`, `:299-343`, `:349-410`, `:372-376`
- `mbiXaddin/Infrastructure/Engines/ExportEngine.cs:821-835`, `:909-994`, `:1025-1156`
- `mbiXaddin/Core/Utils/ExportNaming.cs:36-50`
- `mbiXaddin/Core/HashUtility.cs:24-33`
- `mbiXaddin/Core/Validation/Validation.cs:32-45`
- `mbiXaddin/Core/UI/CommandDialogCopy.cs:13-17`
- `mbiXaddin/mbiXaddin.csproj:29`, `:41-43`
- `tests/TESTING.md:9-11`, `:37-40`, `:76-80`; `tests/Core.Tests/Core.Tests.csproj:13`

Other code lines are cited through `facts-excel.md`, `facts-host.md`, `facts-ui-build.md` and the two parallel
designs, at the sections named where they are used.

### 13.2 Web (read on 2026-12-03)

- Rename an Excel table, "Important notes for names": https://support.microsoft.com/en-us/excel/rename-an-excel-table
- Rename a worksheet, the "Important" note under "3 ways to rename a worksheet":
  https://support.microsoft.com/en-us/excel/rename-a-worksheet
- Workbook.AutoSaveOn property, Remarks: https://learn.microsoft.com/en-us/office/vba/api/excel.workbook.autosaveon
- ProtectedViewWindow.Edit method: https://learn.microsoft.com/en-us/office/vba/api/excel.protectedviewwindow.edit
- A filter on one table hiding rows of a table beside it (community report, Microsoft Tech Community):
  https://techcommunity.microsoft.com/t5/excel/need-help-with-tables-and-filters/m-p/1145610
- "This won't work because it would move cells in a table on your worksheet" (community report, Microsoft Tech
  Community): https://techcommunity.microsoft.com/t5/Excel/Getting-this-message-quot-This-won-t-work-because-it-would-move/m-p/309739
- FsCheck.Xunit 3.6.0: version, licence, frameworks, dependencies: https://www.nuget.org/packages/FsCheck.Xunit
- InfraModel schema (a LandXML 1.2 subset): `Units/Metric` attributes and enumerations, `StaEquation` annotation:
  https://raw.githubusercontent.com/buildingSMART-Finland/InfraModel/main/schema/inframodel-raw.xsd

Sources inherited through `facts-excel.md` and `facts-geometry.md` (Microsoft's Excel object-model pages, DLMF,
INDOT, J-LandXML, buildingSMART, SOFiSTiK's documentation, Autodesk's pages) are cited there by URL and section.

### 13.3 Local and repository records (read on 2026-12-03)

- Supabase's copywriting guide at the pin: `apps/design-system/content/docs/copywriting.mdx@86c813ec` in
  `<cache>/supabase-86c813ec03e3`.
- `gh pr list --repo muhammadbayoumi/Xadd-in --state open`; `gh pr view 99` (its title, files and body);
  `gh repo view muhammadbayoumi/Xadd-in --json visibility` (private).
- `C:/Users/Muham/.claude/skills/design-the-experience/SKILL.md`.
- The study files beside this one and `out/stationx-concept/` (STATIONX-DECISIONS.md, template.html, data.json).

