# 15: rings spread evenly

[Case 01](../01-simple-pile/README.md) with one thing changed.

| Input | Case 01 | Here |
|---|---|---|
| Ring distribution | From top with bottom ring | **Even with both ends** |

## The schedule by hand

Case 01's, bar for bar: **2,807.6 kg** for the four piles.

The rings are as few as keep the spacing at 2,000 or less: 9,000 / 2,000 = 4.5, so 5 spaces of **1,800**, and **6 rings** at 0, 1.8, 3.6, 5.4, 7.2 and 9 m.

`tools/rebarx/pile_model.py`, the independent model, gives the same bars.

## What the print shows

[before/](before/) and [now/](now/) are the same print, made on 2026-12-23 with the product code of main `57431699`.

RebarX gives this schedule exactly, with no finding. The elevation draws the rings 1,800 apart, and the callout and the ring detail both write «04 · 6 H20 **@2000**».

| On the sheet | Issue |
|---|---|
| The rings' label gives the typed spacing, not the one drawn. **New, found by this case** | #1746 |

The problems that case 01's sheet has are here too: #1412 · #1359 · #1411 · #1561 · #1557 · #1560 · #1734 · #1735.

## Clauses that fail

None: every clause checked is met.
