# 04: smaller main bars lower down

[Case 01](../01-simple-pile/README.md) with one thing changed.

| Input | Case 01 | Here |
|---|---|---|
| Main bars | 12 H25 for 9 m | **12 H25 for 5 m, then 12 H20 for 4 m** |

## The schedule by hand

- **Main bars:** the H25 run down past the change by the larger bar's lap: 1,000 + 5,000 + 60 × 25 = **7,500**. The H20 are **4,000**.
- **Spiral:** case 01's.
- **Rings:** they stand where case 01's do, inside the largest bar there. The H25 reach 6.5 m.
  - Four stand inside the H25: A = 976 − 50 = 926, down to 925, and **3,850** long.
  - Two stand inside the H20: A = 976 − 40 = 936, down to 935, and π × 915 + 960 + 25 = 3,859.6, up to **3,875** long.
- **Mass:** 2,811.6 kg for the four piles.

`tools/rebarx/pile_model.py`, the independent model, gives the same bars.

## What the print shows

[before/](before/) was printed on 2026-12-23 with the product code of main `57431699`, and [now/](now/) after #1561's first piece, which moved the first ring and the first turn to 75 mm below the head.

RebarX gives this schedule exactly, with no finding. In [before/](before/) ring 05 has no detail (#1744), and the lap where the bars change size is not named (#1583). Both are fixed.

**Printed again on 2026-12-27, with the five sheet changes of #2236 to #2241:** each ring size is named on its own rings, «(05) · 4 H20 @2000» and «(06) · 2 H20 @2000, LAST 925», and the ring detail gives both with their A.

| On the sheet | Issue |
|---|---|
| «(06) · 2 H20 @2000»: the 2,000 is the gap from the last 05, and the two 06 stand 925 apart. **New, found by this case** | #2276 |
| Note 5 gives H20 a lap of 1,200, where the only lap is 1,500 | #2243 |

The problems that case 01's sheet has are here too: #1412 · #1359 · #1411 · #1557 · #1560 · #1734 · #1735.

## Clauses that fail

- **At most half of the splices at one level (GEC 10 6.5, a recommendation): 100 %.** This is RebarX's own rule, not the input's: it laps every bar line at one level. It is in #1522's list.
- **Practical least steel of 0.5 % (GEC 10 6.3, a recommendation):** 0.33 % in the H20 zone. The input's own choice.
