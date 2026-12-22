# #1607's concept check: the result columns beside concept v26 (#1644)

The owner's rule of 2026-12-23 (#1644 -7968946962): before a window piece merges, it is set beside concept v26 and is
like it or better. The owner judges "better".

Concept v26 is `docs/rebarx/pages/2026-12-16-piles-module-concept-v26/v26.html`. The window's pictures are the PR's own
«after» pictures, taken by `../capture/` (Clay, light, 1100 × 640, 150 %).

**The pictures.** v26 is on the left and the window on the right.
- **`concept-pile-types.webp`:** v26's Pile types as v26 draws it. Below it is v26's table whole, up to its Checks
  column. In v26's own window the middle is narrow, so the table scrolls and its results sit past the edge. Past Checks,
  #344's later columns run under v26's side pane.
- **`concept-cage.webp`:** v26's three zone tables, each whole, and the card v26 draws under them. v26 shows one zone
  table at a time, under its Longitudinal, Spiral and Rings tabs.

v26's review pins are hidden in both pictures.

## Each difference, and how it is settled

| # | Where | v26 | #1607 | Settled |
|---|---|---|---|---|
| 1 | Pile types: the masses' words and unit | «Steel per pile (kg)» 1,700.0, and «Total (t)» 40.80 | «Mass per pile» and «Mass», both in kg: the BBS sheet's words | **By the owner.** #1378 Q2 A, «BBS words, kg» (#1378 -7945365417). He chose it with v26's words drawn beside it as B. No change. |
| 2 | Pile types: Checks | A badge: «OK» in green, or the count with one word in red, «1 error» | The counts by severity, in words: «2 warnings». Empty when the core found none | **By the owner.** #1378 Q3 A, «Counts in words», chosen over v26's badge (B). Whether an Info counts is #1438's Q3, and #1639 follows the answer. No change. |
| 3 | Cage: the spiral's length | «Length (m)», 97.88 | «Spiral length», in mm: 102769 | **By the owner.** #1378 Q2 A. No change. |
| 4 | Every result's look | Upright, in the text colour, like a typed value without its box | Italic and muted: the window's derived look, named in the legend | **By the owner.** #1377 Q1 A (#1377 -7954919905): each kind of value in its own look. He chose it over v26's looks (B). No change. |
| 5 | Every result's number | v26 does its own sums: turns 30.0 and 100.0, P1's second clear spacing 289, P1's mass 1,700.0 | The core's numbers: turns 31.5 and 101.5 (with the end turns), clear spacing 284 (along the chord), mass 1727.7 | **By the source.** Every number comes from the core (#147 -7748984215). v26 says «Example values». No change. |
| 6 | Units in the headers | Every header has one: «Clear spacing (mm)», «Cut length (mm)», «Steel per pile (kg)» | None. No header in the window has a unit today | **Window-wide.** #1377 Q2 A puts units in the headers, from `ColumnSpec.Unit` (its task 3). A result column has no `ColumnSpec`, so `DerivedColumn` needs a unit too. Noted on #1377 with each result's unit. Not in #1607. |
| 7 | Where a number column's header sits | On the right, over its right-aligned numbers | On the left, as every header in the window | **Window-wide.** #1377 stage 4, row 9. Not in #1607. |
| 8 | Thousands separators | 1,700.0; 4,204; «9 (last 7,636)» | 1727.7; 4225; «10 (last 1250)» | **Window-wide.** #1395 is open. The whole-number results write with `TableEditor.WholeNumberFormat`, so they follow #1395's fix. The masses take the BBS sheet's own format, which #1395's fix must reach as well; that is noted on #1395. Not in #1607. |
| 9 | Cage: a summary under the zone tables | A card: «Steel per pile 1,700.0 kg», «24 piles of P1 40.80 t», «Bar marks 8» | None. A type's masses are on Pile types | **Part moved, part filed.** The card's kg per pile is the end of Cage's type line, which 1299c builds: row 4 of #1378's map moved there (#1378 -7960577236). What stays is «24 piles of P1 · 40.80 t» and «Bar marks». That is a new element on Cage, with its own place and its own words, so it is filed on #1289 (-7969463785, -7969665055). |
| 10 | Where the results sit | On Pile types right after Piles, ahead of #344's later columns. On a zone table after its typed columns | After each table's last column; on Pile types after Bottom cover | **Fixed in #1607.** The study's map, row 11 (#1378 -7943814720), puts Pile types' results right after Pile count, as v26 does. #1607 had put them after the table's last column, Bottom cover, which v26 lacks. The independent read found it (#1607 -7969664209). The results now sit after Pile count, ahead of Bottom cover, and a zone table's stay after its last column. A block pasted from Pile count into Bottom cover now meets the read-only results and is refused, as one across From–to already is. |

**The same in both:**
- the six zone results and their order (Clear spacing; Turns, the spiral's length, Bars; Rings, Cut length);
- «Turns» to one place;
- the spiral's bars written «N (last L)»;
- the legend's words;
- the numbers set right in their cells.

**Not results, so not #1607's:** v26 draws Cage's zones as three tabs, where the window stacks three tables. It also
puts the × at each row's end, sets typed values in boxes, and gives each zone heading a «Copy zones from…» command.
These belong to #1289 and #1377.

**The outcome:** #1607 changed in one place, point 10, to match v26 and its own study.
- Points 1 to 4 are the owner's own choices, each made with v26's form drawn beside it.
- Point 5 is the core's rule.
- Points 6 to 8 are window-wide, and #1377 and #1395 hold them.
- Point 9 is part 1299c's type line and part filed on #1289.
- Point 10 is fixed.

The independent read is the RebarX UI quality session's (#1607 -7969664209). It agrees with points 1 to 8, and it found points 9 and 10 as corrected here.

## Rebuild

```
python capture_v26.py <repo>/docs/rebarx/pages/2026-12-16-piles-module-concept-v26/v26.html <v26 shots>
python compose_check.py <v26 shots> <the window's pictures from ../capture> <out folder>
```

`capture_v26.py` drives v26 in Microsoft Edge through Playwright: it presses «Recognize this workbook», then each page.
`compose_check.py` takes the window's 1100 × 640 light pictures by their gallery names.
