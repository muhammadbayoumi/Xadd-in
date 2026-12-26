# 06: two ring zones

[Case 01](../01-simple-pile/README.md) with one thing changed.

| Input | Case 01 | Here |
|---|---|---|
| Rings | H20 at 2,000 for 9 m | **H20 at 1,000 for 3 m, then at 2,000 for 6 m** |

## The schedule by hand

- **Main bars and spiral:** case 01's.
- **Rings:** the first zone's stand at 75, 1,075, 2,075 and 3,000: **4**. The second's stand at 5, 7 and 9 m: **3**, since the ring at 3 m belongs to the first. All are case 01's ring, **3,850** long.
- **Mass:** 2,837.9 kg for the four piles.

`tools/rebarx/pile_model.py`, the independent model, gives the same bars.

## What the print shows

[before/](before/) was printed on 2026-12-23 with the product code of main `57431699`, and [now/](now/) after #1561's first piece, which moved the first ring and the first turn to 75 mm below the head.

RebarX gives this schedule exactly, with no finding. The elevation draws the seven rings where they belong and names both marks. Two things are open:

| On the sheet | Issue |
|---|---|
| Only ring 04 has a detail; mark 05 has none. **New, found by this case and case 04** | #1744 |
| 04 and 05 are the same ring, H20 of 3,850, under two marks. The owner chose one mark for identical main bars; rings and spirals are asked there | #1459 |

The problems that case 01's sheet has are here too: #1412 · #1359 · #1411 · #1557 · #1560 · #1734 · #1735.

## Clauses that fail

None: every clause checked is met.
