# 13: a cage length typed in metres

[Case 01](../01-simple-pile/README.md) with one thing changed.

| Input | Case 01 | Here |
|---|---|---|
| Cage length | 9000 | **9** |
| Zones | 9,000 mm | 9,000 mm, unchanged |

## What the print shows

[before/](before/) is the print of 2026-12-23, with the code of main `57431699`. [now/](now/) is the print with #1839.

The columns are in mm, so a 9 typed for 9 m is a 9 mm cage. Before #1839 RebarX refused it: three errors, no schedule and no sheet.

Since #1839 a finding warns and the bars are still made. The zones are cut at the cage's end, 9 mm, and the schedule lists 12 bars of 1,025 mm: 9 mm and the 40Ø above the cut-off, up to 25 mm.

**The user now reads what is wrong:**

- V-06: "P1's cage is 9 mm long, shorter than the pile is wide, 1,200 mm. It looks typed in metres. Its bars are made for the length typed. Type it in mm: Cage length in Pile types."
- Z-01, once for the three bar types: "P1's longitudinal, spiral and ring zones add up to 9,000 mm, but its cage is 9 mm long. What is past the cage is left out, as the bars end where it does. Correct Cage length in Pile types, or Length in Longitudinal zones, Spiral zones and Ring zones."
- Z-02: "P1 has no spiral: its cage, 9 mm long, ends before the first turn, 75 mm down. The cage is too short to hold one. Correct Cage length in Pile types." and the same for the rings. Both are on the Cage length cell, so the window shows them as one.

**The sheet is still refused,** and no finding refuses it. The bars stand 1,000 mm above a 9 mm cage, and at the stretch that shows such a cage they pass the space sheet 2 has for the elevation. The window and the export say: "P1 has no Sheet 2: its Cage length, 9 mm, is too short to draw. Lengths are in mm." In a project with other pile types, the warnings page lists this one before those with sheets.

The limit of V-06, a cage shorter than the pile's diameter, is this project's own. No code gives one.

## Clauses that fail

The two that fail are measured on the 9 mm cage, so they say nothing about the pile.
