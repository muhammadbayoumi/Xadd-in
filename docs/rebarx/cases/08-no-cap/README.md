# 08: no pile cap

[Case 01](../01-simple-pile/README.md) with one thing changed.

| Input | Case 01 | Here |
|---|---|---|
| Pile cap | PC1, 1,500 mm | **None** |

## The schedule by hand

Case 01's, bar for bar. The bars still project 1,000 above the cut-off, because the projection is a project setting and does not ask for a cap. **2,800.0 kg** for the four piles.

`tools/rebarx/pile_model.py`, the independent model, gives the same bars.

## What the print shows

[now/](now/) was printed on 2026-12-23, after #1561's first piece.

RebarX gives this schedule exactly, with one Warning: the last two rings are 925 apart, not 2,000 (Z-09, #2532). The cap, its levels and «SEE DETAIL 1» are gone from the elevation, as they should be. The sheet gives the cut-off −2.000 that all four piles share, and the toe −11.100 (#1412).

No new problem.

The problem that case 01's sheet has is here too: #1560.

## Clauses that fail

None: every clause checked is met.
