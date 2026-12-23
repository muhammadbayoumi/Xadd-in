# 14: a cap thinner than the bars' projection

[Case 01](../01-simple-pile/README.md) with one thing changed.

| Input | Case 01 | Here |
|---|---|---|
| Pile cap | 1,500 mm | **600 mm** |

## The schedule by hand

Case 01's, bar for bar: **2,800.0 kg** for the four piles.

The bars reach 40 × 25 = 1,000 above the cut-off. The cap's top is 600 − 75 = **525** above it. So each bar stands **475 out of the top of the cap**.

`tools/rebarx/pile_model.py`, the independent model, gives the same bars.

## What the print shows

[before/](before/) was printed on 2026-12-23 with the product code of main `57431699`, and [now/](now/) after #1561's first piece, which moved the first ring and the first turn to 75 mm below the head.

RebarX gives this schedule exactly, **with no finding**. The elevation draws the bars through the cap's top, and nothing says that this cannot be built.

`expected.json` holds no finding yet, because the rule and its level are not decided. It takes the new finding when #1747 is.

| On the sheet | Issue |
|---|---|
| Main bars come out of the cap's top with no finding. **New as an issue**: #923 had it among its optional notes | #1747 |

The problems that case 01's sheet has are here too: #1412 · #1359 · #1411 · #1557 · #1560 · #1734 · #1735.

## Clauses that fail

None: every clause checked is met. None of them compares the projection with the cap.
