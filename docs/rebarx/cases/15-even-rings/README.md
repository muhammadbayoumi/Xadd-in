# 15: rings spread evenly

[Case 01](../01-simple-pile/README.md) with one thing changed.

| Input | Case 01 | Here |
|---|---|---|
| Ring distribution | From top with bottom ring | **Even with both ends** |

## The schedule by hand

Case 01's, bar for bar: **2,800.0 kg** for the four piles.

The rings are as few as keep the spacing at 2,000 or less: from 75 to 9,000, 8,925 / 2,000 = 4.46, so 5 spaces of **1,785**, and **6 rings** at 75, 1,860, 3,645, 5,430, 7,215 and 9,000.

`tools/rebarx/pile_model.py`, the independent model, gives the same bars.

## What the print shows

[before/](before/) was printed on 2026-12-23 with the product code of main `57431699`, and [now/](now/) after #1561's first piece, which moved the first ring and the first turn to 75 mm below the head.

RebarX gives this schedule exactly, with one Warning: the rings are 1,785 apart, not 2,000 (Z-09, #2532). The elevation draws the rings 1,785 apart. In [before/](before/) they are labelled @2000, the spacing typed (#1746). That is fixed: they are «(04) · 6 H20 @1785».

The problem that case 01's sheet has is here too: #1560.

## Clauses that fail

None: every clause checked is met.
