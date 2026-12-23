# 08: no pile cap

[Case 01](../01-simple-pile/README.md) with one thing changed.

| Input | Case 01 | Here |
|---|---|---|
| Pile cap | PC1, 1,500 mm | **None** |

## The schedule by hand

Case 01's, bar for bar. The bars still project 1,000 above the cut-off, because the projection is a project setting and does not ask for a cap. **2,807.6 kg** for the four piles.

`tools/rebarx/pile_model.py`, the independent model, gives the same bars.

## What the print shows

[now/](now/) was printed on 2026-12-23 with the product code of main `57431699`.

RebarX gives this schedule exactly, with no finding. The cap, its levels and «SEE DETAIL 1» are gone from the elevation, as they should be. What is left shows depths only, 0.00 and 9.00: the cut-off −2.00 that all four piles share is not on the sheet (#1412). #1544 gave the schedule that level for a type with no cap, and today only a lap's TOP uses it.

No new problem.

The problems that case 01's sheet has are here too: #1412 · #1411 · #1561 · #1557 · #1560 · #1734 · #1735.

## Clauses that fail

None: every clause checked is met.
