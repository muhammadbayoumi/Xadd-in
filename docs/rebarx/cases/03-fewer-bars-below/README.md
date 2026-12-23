# 03: fewer main bars lower down

[Case 01](../01-simple-pile/README.md) with one thing changed.

| Input | Case 01 | Here |
|---|---|---|
| Main bars | 12 H25 for 9 m | **12 H25 for 5 m, then 6 H25 for 4 m** |

## The schedule by hand

- **Main bars:** six run the whole cage, 9,000 + 1,000 = **10,000**. Six stop at the zone's end, 5,000 + 1,000 = **6,000**. No lap.
- **Spiral and rings:** case 01's.
- **Mass:** 2,437.7 kg for the four piles.

`tools/rebarx/pile_model.py`, the independent model, gives the same bars.

## What the print shows

[now/](now/) was printed on 2026-12-23 with the product code of main `57431699`.

RebarX gives this schedule exactly, with no finding. The sheet agrees with it: section A has 12 bars and section B has 6, which are every second bar of A, and bar 02 ends at 5.00.

No new problem.

The problems that case 01's sheet has are here too: #1412 · #1359 · #1411 · #1561 · #1557 · #1560 · #1734 · #1735.

## Clauses that fail

Both are the input's own choice, 6 H25 in a Ø1200 pile:
- **Practical least steel of 0.5 % (GEC 10 6.3, a recommendation):** 0.26 % below 5 m.
- **Bars at most 400 mm apart (EN 1536 7.5.2.5, a recommendation):** 498 mm below 5 m.
