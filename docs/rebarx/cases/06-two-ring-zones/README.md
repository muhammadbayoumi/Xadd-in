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

RebarX gives this schedule exactly, with one Warning: the upper zone's last two rings are 925 apart, not 1,000 (Z-09, #2532). All seven rings share mark 04. The elevation names four at 1,000 in the upper zone and three at 2,000 in the lower zone.

The problem that case 01's sheet has is here too: #1560.

## Clauses that fail

None: every clause checked is met.
