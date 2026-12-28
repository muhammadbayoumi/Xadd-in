# 01: a simple pile

The plainest pile RebarX covers. Every other case is this one with something changed.

| Input | Value |
|---|---|
| Pile | Ø1200, 4 piles under a 1500 mm cap, cut-off −2.00, toe −11.10 |
| Cage | 9,000 mm; cover 100 mm at the side and the bottom |
| Main bars | 12 H25 |
| Spiral | H12 at 150 |
| Rings | H20 at 2,000 |
| Settings | A new project's, but for the two covers and the title block's texts |

## The schedule by hand

- **Main bars:** 9,000 + 40 × 25 into the cap = **10,000**. This is under the 12,000 stock length, so there is no lap.
- **Spiral:**
  - A = 1200 − 2 × 100 = 1,000, and the centre line is 988.
  - One turn is √((π × 988)² + 150²) = 3,107.5, and the first turn is 75 below the head: 8,925 / 150 + 3 end turns = 62.5 turns, 194,220 in all.
  - With laps of 48 × 12 = 576, that is **16 bars of 12,000 and one of 11,450**.
- **Rings:**
  - A = 1200 − 200 − 24 − 50 = 926, rounded down to 925.
  - The length is π × 905 + 960 lap + 25 = 3,828, rounded up to **3,850**.
  - They stand 75 below the head, then at 2,075, 4,075, 6,075, 8,075 and 9,000: **6 rings**.
- **Mass:** 1,849.6 + 681.8 + 40.7 + 227.9 = **2,800.0 kg** for the four piles.

## What the print shows

[before/](before/) was printed at main `1a54ad34` and [now/](now/) after #1561's first piece, both on 2026-12-23. In `now/`, RebarX gives this schedule exactly, with one Warning: the last two rings are 925 apart, not 2,000 (Z-09, #2532), and the pile meets all 21 clauses checked.

**Fixed since `before/`:**

- The spiral and the first ring started at the pile head. They now start 75 mm below it (#1561). `before/` gives the schedule of that time: 17 spiral bars of 12,000 and one of 1,575, 2,807.6 kg.
- The «MAIN BARS» heading and its note were cut off, and now print in full (#1707, found by this case, fixed by #1715). The note takes two lines, and the elevation, the section and the details stand a little further right to make room.
- The bar mark stood in a circle beside the main bars and again in their label. The circle is gone, and every bar label now gives the mark in brackets: «(01) · 12 H25 · L = 10000» (#1734, fixed by #1743). The elevation's callouts start 2.2 mm nearer the pile, so that the longer words fit.
- The title said «AND BAR SCHEDULE» on a sheet that has none. It now says «ELEVATION AND SECTIONS», the bar schedule has its own sheet 3, and the notes say so (#2548, #2549).

The sheet's sections have their titles and scales, the pile's head and toe have their details, and the elevation has its real levels and each zone's length (#1412, #1359, #1411). It still has this problem, visible in [now/](now/):

| On the sheet | Issue |
|---|---|
| There is no legend | #1560 |
