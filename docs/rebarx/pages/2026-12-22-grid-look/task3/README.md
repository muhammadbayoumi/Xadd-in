# #1377 task 3: the pictures before and after, and the concept check

These are the pictures #1665 carries. They show task 3's rows of the reference sheet (`../record/stage5.md`, rows 8, 9 and 13): units in the window's headers, number headers on the right, and columns that fill the grid's width.

Each image in `shots/` is one state in one theme. Its two rows are two builds of the gallery:

- **Before:** main at 2cbdb4b7.
- **After:** #1665 at 3bdad2d8, which holds main at 2cbdb4b7.

Each row draws the state at two sizes:

- RebarX's pages at 1100 × 640, the window's working size, and at 600 × 400, its least size (`WindowSizes.MinimumWidth` and `MinimumHeight`).
- The TableEditor scenarios at the gallery's two page widths, 720 × 315 and 320 × 315.

Everything was drawn at 150 %, the scale of this machine's one display. As for task 2 (`../task2/README.md`), 100 % and 200 % were not drawn: each needs a display at that scale, and the display's scale is a system setting, which was left alone.

| Image | State | What changes | Rows |
|---|---|---|---|
| `data-piles` | RebarX, Piles, opened as Excel opens it (the gallery's data state) | Easting, Northing, Cut-off and Toe carry «(m)», with their headers on the right. The columns fill the page's width, and at 600 × 400 they still fit. | 8, 9, 13 |
| `data-pile-types` | RebarX, Pile types, with #1607's results | «Diameter (mm)», «Cover (mm)», «Cage length (mm)» and «Bottom cover (mm)», and the results' «Mass per pile (kg)» and «Mass (kg)». Pile count and Checks have no unit. At 600 × 400 the wider headers no longer fit, so the grid scrolls sideways. | 8, 9, 13 |
| `data-cage` | RebarX, Cage, with #1607's zone results | «Length (mm)», «From–to (mm)», «Bar (mm)», «Pitch (mm)», «Spacing (mm)», «Clear spacing (mm)», «Spiral length (mm)» and «Cut length (mm)». Count, Turns, Bars and Rings have no unit. At 600 × 400 the Spiral table scrolls sideways. | 8, 9, 13 |
| `editor-piles` | TableEditor, «Piles, normal list» | The units and the fill, in a TableEditor on its own. At 320 × 315 the grid scrolls, before and after. | 8, 9, 13 |
| `editor-zones` | TableEditor, «Longitudinal zones, From and To derived» | The derived From–to takes Length's unit. | 8, 9, 13 |
| `editor-pile-types` | TableEditor, «Pile types, italic Cover and Pile count» | As on RebarX's Pile types, without the results. | 8, 9, 13 |

## How they were made

1. For each build, its tree (`git archive <commit>`), with `capture_patch.py` applied. The patch makes the gallery take only the states in `states.txt`, and draw RebarX's pages at 600 × 400 too. It is never committed.
2. In that tree, `dotnet build tools/gallery/mbi.gallery.csproj -c Release`. Then this folder's `capture.ps1 -Out <folder>`, run from the tree's root, makes one capture on a desktop of its own (`hidden-run.ps1`).
3. `python -I compose.py --capture <before> --capture <after> --builds builds.json --states states.txt --out shots`.

`capture_patch.py`, `capture.ps1` and `compose.py` are copies of task 2's, with task 3's states. `compose.py` stops on any picture that is not captured and settled, and on captures taken at more than one scale. `shots/shots.json` names, for each image, the capture files it was made of.

## The concept check (#1644)

`concept-check/shots/` puts concept v26 (`../../2026-12-16-piles-module-concept-v26/v26.html`) beside the window as task 3 builds it, both in Clay, light, at 150 %:

- `concept-piles.webp` and `concept-pile-types.webp`: v26's window as drawn at 1100 × 640, with its table whole below it, beside the window's page at 1100 × 640. Pile types' table is cut at Checks, as #1607's was: past it, #344's later columns run under v26's side pane.
- `concept-cage.webp`: v26's three zone tables, each whole, beside the window's Cage.

`concept-check/capture_v26.py` (Playwright, with Edge) and `concept-check/compose_check.py` are copies of #1607's (`../../2026-12-22-results-on-input-pages/concept-check/`), with Piles added. The window's side is the after capture above.

### Each difference on task 3's rows, and how it is settled

| # | Where | v26 | Task 3 | Settled |
|---|---|---|---|---|
| 1 | Units in Pile types' and the zone tables' headers | «Diameter (mm)», «Cover (mm)», «Cage (mm)», «Length (mm)», «From–to (mm)», «Ø (mm)», «Pitch (mm)», «Spacing (mm)», «Clear spacing (mm)», «Cut length (mm)», «Steel per pile (kg)» | The same units, from `ColumnSpec.Unit` and from a result's own unit | **Matched.** |
| 2 | Counts | «Bars», «Turns», «Rings» and «Piles» have no unit | «Count», «Turns», «Rings», «Bars», «Pile count» and «Checks» have no unit | **Matched.** The words differ: items 7 and 8 below. |
| 3 | Piles' units | None in the headers. The page's line says «Easting, Northing, Cut-off and Toe are in metres» | «Easting (m)», «Northing (m)», «Cut-off (m)», «Toe (m)» | **By the owner.** #1377 Q2 A, «Yes, in the window only»: a table's units go in its headers, from `ColumnSpec.Unit` (row 8). On every other table, v26 puts the unit in the header too. No change. |
| 4 | The masses and the spiral's length | «Steel per pile (kg)», «Total (t)», «Length (m)» | «Mass per pile (kg)», «Mass (kg)», «Spiral length (mm)» | **By the owner.** #1378 Q2 A, «BBS words, kg» (#1378 -7945365417), as #1607's check settled them (its items 1 and 3). No change. |
| 5 | Where a number column's header sits | On the right (`th.n`, `v26.html:75`), except No. and From–to, which v26 starts on the left, as their cells | On the right, over its values, No. and From–to included | **Matched.** For No. and From–to, **by the owner**: their cells are right-aligned as numbers (#1377 rows 5 and 9, Q1 A), and their headers follow. No change. |
| 6 | The columns' width | `table{width:100%}`: the columns share the table's width. A narrow window scrolls the table (`.tbl{overflow:auto}`) | The columns fill the grid. No column is narrower than its header or its widest value. At 600 × 400, Pile types and Cage's Spiral table scroll sideways | **Matched.** At 1100 × 640, v26's Pile types table runs under its open side pane and scrolls. The window draws no pane there: that is #1289's gap 7. |

### What else the pictures show, which is not task 3's

| # | v26 | The window | Held by |
|---|---|---|---|
| 7 | The zone headers «Bars» and «Ø (mm)» | «Count» and «Bar (mm)» | #1289 -7969665055, the zone headers' words |
| 8 | Pile types' «Mark», «Cage (mm)» and «Piles» | The table's own «Type», «Cage length (mm)» and «Pile count» | Filed on #1289 by this check |
| 9 | 18,000; −2.50; 512 340.200 | 18000; -2.50; 512340.200 | #1395, and #1289 -7969596623 item 4 |
| 10 | Rows 34 px high, type 13 px (`v26.html:72-73`) | Rows 28 logical px (`TableEditor.RowHeight`, #147) | Filed on #1289 by this check. #1289 -7969596623 item 3 names the same for the record view only |
| 11 | A typed cell in Cage's zone tables is an input box (`td .in`, `v26.html:75`) | A typed value is upright, in the text colour (#1377 row 1, Q1 A) | Filed on #1289 by this check. Q1's option B listed four differences from v26, and not this one |
| 12 | The × at the end of each row | The × after the key columns | #1289 gap 5; #1377 row 20 |
| 13 | Cage shows one type, with no Type column | Every type, with Type and No. on each zone row | #1289 gap 2 (#1291) |
| 14 | Piles' «Cap top», a level for each pile | Piles' own «On key plan» and «Cap», the pile cap it stands under | Filed on #1289 by this check: the table's columns, not a look |
| 15 | The results' numbers and Checks' badge | The core's numbers, and «2 warnings» | #1607's check, items 2 and 5 |

The UI lane (#1289) gives the independent read of these pictures against v26.
