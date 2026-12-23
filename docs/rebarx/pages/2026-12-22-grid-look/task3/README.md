# #1377 task 3: the pictures before and after, and the concept check

These are the pictures #1665 carries. They show task 3's rows of the reference sheet (`../record/stage5.md`, rows 8, 9 and 13): units in the window's headers, number headers on the right, and columns that fill the grid's width.

Each image in `shots/` is one state in one theme. Its two rows are two builds of the gallery:

- **Before:** main at 2cbdb4b7.
- **After:** #1665 at 7c86fe62, which holds main at 2cbdb4b7. Its code is the gate's fix, 0c0fc9dd. The first after pictures, at 3bdad2d8, showed Windows giving the filling columns the same share of the spare width wherever a grid had first been laid out narrower than its columns, as Cage's tables were. The gate fixed it (the UI lane's read, -7975533284 row 1).

Each row draws the state at two sizes:

- RebarX's pages at 1100 × 640, the window's working size, and at 600 × 400, its least size (`WindowSizes.MinimumWidth` and `MinimumHeight`).
- The TableEditor scenarios at the gallery's two page widths, 720 × 315 and 320 × 315.

Everything was drawn at 150 %, the scale of this machine's one display. As for task 2 (`../task2/README.md`), 100 % and 200 % were not drawn: each needs a display at that scale, and the display's scale is a system setting, which was left alone.

| Image | State | What changes | Rows |
|---|---|---|---|
| `data-piles` | RebarX, Piles, opened as Excel opens it (the gallery's data state) | Easting, Northing, Cut-off and Toe carry «(m)», with their headers on the right. The columns fill the page's width, and at 600 × 400 they still fit. | 8, 9, 13 |
| `data-pile-types` | RebarX, Pile types, with #1607's results | «Diameter (mm)», «Cover (mm)», «Cage length (mm)» and «Bottom cover (mm)», and the results' «Mass per pile (kg)» and «Mass (kg)». Pile count and Checks have no unit. At 600 × 400 the wider headers no longer fit, so the grid scrolls sideways. | 8, 9, 13 |
| `data-cage` | RebarX, Cage, with #1607's zone results | «Length (mm)», «From–to (mm)», «Bar (mm)», «Pitch (mm)», «Spacing (mm)», «Clear spacing (mm)», «Spiral length (mm)» and «Cut length (mm)». Count, Turns, Bars and Rings have no unit. At 600 × 400 the Spiral table scrolls sideways. | 8, 9, 13 |
| `data-pile-caps` | RebarX, Pile caps | «Thickness (mm)», on the right over its numbers. The table is a key and one number. The key keeps its least width, as every key does (row 6 below), so the number's column takes all the spare width: at 1100 × 640 the numbers stand at the page's right edge, 979 px right of their column's left edge at 150 %. v26 has no Pile caps page. | 8, 9, 13 |
| `data-schedule` | RebarX, Bar schedule (#1097), as Calculate writes it | No. of members, No. in each, Total no., Length, A, B, C and Mass stand on the right over their numbers, as v26's `th.n` do. Before, A, B and C started on the left. The schedule's words carry no unit, as v26's do. The columns fill the page. | 9, 13 |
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
- `concept-schedule.webp`: v26's Bar schedule as drawn, with its table whole below it, beside the window's Bar schedule. For the whole table v26's side pane is closed, since it draws over the right-hand columns. v26 has no Pile caps page (its `PAGES`, v26.html line 297), so Pile caps has no concept image; the UI lane's read asked for both pages (-7975533284 row 3).

`concept-check/capture_v26.py` (Playwright, with Edge) and `concept-check/compose_check.py` are copies of #1607's (`../../2026-12-22-results-on-input-pages/concept-check/`), with Piles and Bar schedule added. The window's side is the after capture above.

### Each difference on task 3's rows, and how it is settled

| # | Where | v26 | Task 3 | Settled |
|---|---|---|---|---|
| 1 | Units in Pile types' and the zone tables' headers | «Diameter (mm)», «Cover (mm)», «Cage (mm)», «Length (mm)», «From–to (mm)», «Ø (mm)», «Pitch (mm)», «Spacing (mm)», «Clear spacing (mm)», «Cut length (mm)», «Steel per pile (kg)». The Bar schedule's headers have no unit | The same units, from `ColumnSpec.Unit` and from a result's own unit. The Bar schedule's columns have no unit either (`BbsTable.cs:27-28`) | **Matched.** |
| 2 | Counts | «Bars», «Turns», «Rings» and «Piles» have no unit | «Count», «Turns», «Rings», «Bars», «Pile count» and «Checks» have no unit | **Matched.** The words differ: items 7 and 8 below. |
| 3 | Piles' units | None in the headers. The page's line says «Easting, Northing, Cut-off and Toe are in metres» | «Easting (m)», «Northing (m)», «Cut-off (m)», «Toe (m)» | **By the owner.** #1377 Q2 A, «Yes, in the window only»: a table's units go in its headers, from `ColumnSpec.Unit` (row 8). On every other table, v26 puts the unit in the header too. No change. |
| 4 | The masses and the spiral's length | «Steel per pile (kg)», «Total (t)», «Length (m)» | «Mass per pile (kg)», «Mass (kg)», «Spiral length (mm)» | **By the owner.** #1378 Q2 A, «BBS words, kg» (#1378 -7945365417), as #1607's check settled them (its items 1 and 3). No change. |
| 5 | Where a number column's header sits | On the right (`th.n`, `v26.html:75`), except No. and From–to, which v26 starts on the left, as their cells. In the Bar schedule: No. of members, No. in each, Total no., Length, A, B, C and Mass on the right; Shape code, a word, on the left | On the right, over its values, No. and From–to included | **Matched** for every column v26 puts on the right. From–to: **by the owner**, one right-aligned column (#1377 Q1 A, -7954919905), with its header over it (row 9). No.: v26 and mock A start it on the left (#1644's CG-A19). The window's No. cells were on the right before task 3, as every number is, and row 9 puts their header over them. Filed on #1289 by this check; the coordinator ruled it goes on the left (#1289 -7974188884), and 1299c sets it there through a column option that follows this PR. |
| 6 | The columns' width | `table{width:100%}` (`v26.html:72`): the columns share the table's width. A narrow window scrolls the table (`.tbl{overflow:auto}`) | The columns fill the grid and share its spare width in proportion to their least widths, whatever size the grid had before (#1665's gate: Windows had given each the same pixels after a narrower layout). No column is narrower than its header or its widest value. At 600 × 400, Pile types and Cage's Spiral table scroll sideways. A key keeps its least width: row 20 freezes the key columns with the ×, and Windows fills no frozen column (`FitColumn`) | **Matched, but for a key's column, which goes to the owner.** At 1100 × 640, v26's Pile types table runs under its open side pane and scrolls. The window draws no pane there: that is #1289's gap 7. In v26 a key's column would share the spare width too. The values stand where v26's would, the key on the left and a number at the right edge, but the line between the two columns sits further left. Pile caps shows it most, with a key and one number: at 1100 × 640, Cap is 29 logical px and Thickness 679, where v26's nearest table, MassBySize, splits 59/41 % (the UI lane's re-read, #1665 -7978273608). v26 has no Pile caps page, and stage 6 did not show it, so it goes to the owner through the coordinator: as built, or the key takes a share. Shown with the pictures. When the vertical bar shows or leaves with no resize, the share misses by up to 1.8 px: filed on #1289 (-7978349345). |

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
| 16 | The Bar schedule with no row header and no × | Windows' row header, and the × after Member and Bar mark | The ×: #1377 row 18, a results table with no ×, no «*» row and no typing (task 5; #1423 b and c). The row header stays, as on every table: row 11 (Q3 B) |
| 17 | Header rows filled in `--side`, #F3F1EA (`v26.html:30, 74`) | Windows' themed header, white in Clay light | #1377 row 15, «The header, as today»; the UI lane's PT-C4 (#1644) |

The UI lane (#1289) gives the independent read of these pictures against v26.

## Measured against #1644's checklist

The UI lane's checklist (#1644 -7973478070) measures a piece on its gallery captures, in Clay light at 150 %. The expected value is v26's CSS px × 1.5, a miss is the measured value minus the expected one, and the tolerance is ±1 px. `concept-check/measure.py` finds each grid's column rules, and in each column the ink edges of the header and of every cell. An ink edge is the first pixel at least half way from the cell's fill to its darkest ink. `concept-check/measured.txt` is its output for the light captures, before and after, at both sizes. It reads the PNG captures that `capture.ps1` writes, not the WebP images in `shots/`.

Task 3 changes three things: a header's words, where a number header stands, and the columns' widths. Its production diff changes no colour, border, font, row height, padding or selection. So the checklist's colour, border, type and state rows, and the row heights (PT-S8, PT-S9: 51 expected, 42 drawn, gap G29), read the same before and after.

Δ is the header's ink edge minus its cells' ink edge: the right edges in a number column, the left edges in a text column. All figures are device px at 150 %, measured at 1100 × 640, and the same at 600 × 400.

**Each header over its cells (PT-A8, CG-A15 to CG-A19).** Before task 3, every header started on the left, so no number header stood over its numbers (gap G27, and G24 on Cage).

| Row | Column in the window | v26's Δ | The window's Δ, each row | Settled |
|---|---|---|---|---|
| PT-A9 | Type (v26's Mark) | 0 | +3 | Gap G30: Windows' header and cell margins differ. The same before task 3 |
| PT-A10 | Diameter (mm) | −0.5 | −1 | **Matched** |
| PT-A11 | Cover (mm): P1 and P2 inherited, P3 typed | 0.1 | −2, −2; P3's typed «100», upright, −1 | The window's inherited value is italic, v26's upright: gap G11 and #1377 Q1 A. See below |
| PT-A12 | Cage length (mm) | −0.5 | −1 | **Matched** |
| PT-A13 | Pile count, derived | 0.2 | −3, −3, −2 | Italic, by #1377 Q1 A. See below. The badge is gap G35 |
| PT-A14 | Mass per pile (kg); Mass (kg) | −0.5 each | −4, −5, −4; −4 | Results are italic, by #1377 Q1 A; v26's are upright, as any of its cells (PT-T2). See below |
| PT-A15 | Checks | 0 | +4 | Gap G30, as Type. The badge is gap G35 |
| (none in v26) | Bottom cover (mm), inherited in every row | | −2, −2, −2 | As Cover |
| PS-A3, on Piles | Easting, Northing, Cut-off and Toe (m) | −0.5, −0.5, +1.0, +0.2 | −1 each | The header's text box ends where its cells' text box ends, as in v26. Against v26's ink figures, Easting and Northing match. Cut-off misses by −2.0 and Toe by −1.2, only because their headers end in the «)» of «(m)» (#1377 Q2 A), where v26's end in «f» and «e» |
| PS-A4, on Piles | Pile key; Type | +1.4; −1.2 | +5; +3 | Windows' header inset, as PS-A4 names it, and as gap G30 on Pile types. The same before task 3 |
| CG-A17 | Length, Count, Bar, Pitch and Spacing, typed | v26 ends the value 13.5 px before its header. Better (Q7): ±1 | −1, 0, +1, −1, −1 | **Better**, as CG-A17 sets it |
| CG-A16 | Clear spacing, Turns, Spiral length, Bars, Rings and Cut length, results | 0 | −4, −5, −4, −3, −4, −4 | Italic, as PT-A14 |
| CG-A18 | From–to (mm), derived | Mock A, the target: the header and the cells on the right | On the right; −4 | **Matched** in place. The −4 is the italic, as PT-A14 |
| CG-A19 | No., page-filled | Mock A and v26 start it on the left | On the right; −3, −4 | Differs. Filed on #1289 by this check: item 5 above |
| CG-A15 | Type, on Cage (v26 has none) | 0 | +3 | Gap G22, as G30 |

**Insets, widths and the frame.**

| Rows | Expected | Measured | Settled |
|---|---|---|---|
| PT-A7, PS-A2, CG-A16 to CG-A18: the last ink from the column's right rule | 12; 12.8 for a number ending in 0 (PS-A2) | Number headers 7–8 (task 3 puts them there); upright values 7, and 9 for Cage's Bar; italic values 3–6 | Gaps G30 and G22: Windows' margins, which no constant of the window sets |
| PT-A6, PT-A9, PS-A1, CG-A15: the first ink from the left rule | 13 (PT-A9), 12 (CG-A15), 12.0 for «A-01» (PS-A1) | Headers 9–10, cells 5–7, as before task 3 | Gaps G30 and G22 |
| PT-S10: a column at its least | The widest ink + 24 | The widest ink + 16 or 17 (600 × 400), as before task 3 | Gap G30 |
| LK-22, PT-09, CG-23: a grid as wide as its block | The block's width | **Matched.** At 1100 × 640 every grid runs from x 531 to 1700. Before task 3, Pile types ended at 1370, Piles at 1208, and Cage's tables at 1128, 1265 and 1142 | |
| CG-A27, LK-46: a table wider than its frame | It scrolls inside its frame in v26, "a v26 flaw". Better: each fits | At 1100 × 640 every table fits, where v26's Pile types and Spiral scroll: **better**. At 600 × 400, Pile types (from Checks on) and Cage's Spiral table (Bars) scroll sideways, as v26's do. Before task 3 both fitted there. The units in their headers (#1377 Q2 A) make them wider, and row 13 keeps every column as wide as its header | **As v26** at 600 × 400. Rows 8 and 13 set the units and the header widths that cause it, but the owner never saw this overflow: it goes to the owner with the pictures, not blocking (the UI lane's read, -7975533284 row 13). Where Pile types' scroll bar sits is filed on #1289 |

**Why the italic values end past their headers.** Windows puts a right-aligned value's text box at the cell's right margin, as CSS's `text-align: end` does. An italic glyph's ink leans past the right of its box. So upright values end within 1 px of their header (Δ −1 to +1), and italic ones end 2 to 5 px past it (Δ −2 to −5). v26's inherited values are upright, grey and followed by « ↓» (PT-T6, gap G11), and its results are upright: Pile types' as any of its cells (PT-T2), Cage's by CG-34. Its derived values are italic (`span.der`, PT-T5): From–to's starts on the left (CG-A18), and Pile types' Piles «2» stands under a right-aligned header with a badge after it (gap G35), so no italic of v26 ends a number cell. The window's italics are the owner's choice (#1377 Q1 A, -7954919905). Gap G11 holds Pile types' inherited and derived look, and CG-34 records Cage's italic results as a departure, not a fail.

No single padding brings every italic value within ±1, because the lean depends on the last glyph. With 3 px of padding on every italic cell, three cells stay at −2: Mass per pile's second row and both of Turns' rows. P3's Cover is typed, so upright and unpadded, and keeps its −1. Task 3 leaves the text boxes aligned. Padding by kind or by glyph is filed on #1289 as an option.
