# 10: a Ø2000 pile

[Case 01](../01-simple-pile/README.md) with one thing changed.

| Input | Case 01 | Here |
|---|---|---|
| Diameter | 1,200 | **2,000** |

## The schedule by hand

- **Main bars:** case 01's.
- **Spiral:** A = 1,800, and one turn is √((π × 1,788)² + 150²) = 5,619.2. 62.5 turns are 351,198: **30 of 12,000 and one of 8,500**.
- **Rings:** A = 1,726, down to 1,725, and π × 1,705 + 960 + 25 = 6,341.4, up to **6,350**.
- **Mass:** 3,534.1 kg for the four piles.

`tools/rebarx/pile_model.py`, the independent model, gives the same bars.

## What the print shows

[now/](now/) was printed on 2026-12-26, with #1522's detailing checks.

RebarX gives this schedule exactly. It warns that the main bars are 0.19 % of the pile's area, where ACI 318-25 asks for 0.25 % (D-02, #1522). The section and the details step down to 1:20 and say so.

No new problem on the sheet.

The problems that case 01's sheet has are here too: #1412 · #1359 · #1411 · #1557 · #1560 · #1734 · #1735.

## Clauses that fail

All are the input's own choice: 12 H25 and 100 mm of cover suit Ø1200, not Ø2000. RebarX warns of the first by ACI 318-25, the one reference it checks (#1522).
- **Least steel of 0.25 % (EN 1536 7.5.2.2 and ACI 318M-25 13.4.4.1.1(b), requirements):** 0.19 %.
- **Practical least steel of 0.5 % (GEC 10 6.3, a recommendation):** 0.19 %.
- **Bars at most 400 mm apart (EN 1536 7.5.2.5, a recommendation):** 458 mm.
- **Cover of 150 mm at this diameter (GEC 10 6.9, a requirement):** 100 mm.
