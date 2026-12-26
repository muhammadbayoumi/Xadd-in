# 14: a cap thinner than the bars' projection

[Case 01](../01-simple-pile/README.md) with one thing changed.

| Input | Case 01 | Here |
|---|---|---|
| Pile cap | 1,500 mm | **600 mm** |

## The schedule by hand

Case 01's, bar for bar: **2,800.0 kg** for the four piles.

The bars reach 40 × 25 = 1,000 above the cut-off. The cap's top is 600 − 75 = **525** above it. So each bar stands **475 out of the top of the cap**. The room for them is less: 600 − 75 − 50 of cover = **475**, which is 19 bar diameters, and a cap of 1,000 + 75 + 50 = **1,125** takes them.

`tools/rebarx/pile_model.py`, the independent model, gives the same bars.

## What the print shows

[before/](before/) was printed on 2026-12-23 with the product code of main `57431699`, and [now/](now/) after #1561's first piece, which moved the first ring and the first turn to 75 mm below the head.

RebarX gives this schedule exactly, with the warning C-05 (#1747): the bars project further than the cap has room for, 19 diameters is the most that fits if the designer confirms the anchorage, or the cap has to be 1,125 mm thick. The elevation draws the bars as typed, through the cap's top.

The problems that case 01's sheet has are here too: #1412 · #1359 · #1411 · #1557 · #1560 · #1734 · #1735.

## Clauses that fail

None: every clause checked is met. None of them compares the projection with the cap.
