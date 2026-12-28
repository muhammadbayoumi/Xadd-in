# 27: a Ø2500 pile with three sections

[Case 01](../01-simple-pile/README.md) with these changed. The coordinates give the wider piles room on the key plan.

| Input | Case 01 | Here |
|---|---|---|
| Diameter | 1,200 | **2,500** |
| Main bars | 12 H25 for 9 m | **40 H32 for 4.5 m, then 20 H32 for 4.5 m** |
| Spiral | H12 at 150 for 9 m | **H12 at 100 for 3 m, then at 150 for 6 m** |
| Piles | 3.6 m apart | **7.5 m apart** |

## The schedule by hand

- **Main bars:** 20 run the whole cage, 9,000 + 40 × 32 = 10,280, up to **10,300**. 20 stop at the zone's end, 4,500 + 1,280 = 5,780, up to **5,800**. No lap.
- **Spiral:** A = 2500 − 200 = 2,300, and the centre line is 2,288.
  - **At 100:** one turn is √((π × 2,288)² + 100²) = 7,188.7. 29.25 + 1.5 = 30.75 turns are 221,051: **19 of 12,000 and one of 4,000**.
  - **At 150:** 40 + 1.5 = 41.5 turns of 7,189.5, and the lap with the spiral above, 576 (#1214): 298,941, **26 of 12,000 and one of 1,925**.
- **Rings:** A = 2500 − 200 − 24 − 64 = 2,212, down to 2,210. The length is π × 2,190 + 960 + 25 = 7,865, up to **7,875**. **6 rings**, where case 01's stand.
- **Mass:** 5,202.2 + 2,929.4 + 809.7 + 14.2 + 1,108.0 + 6.8 + 466.1 = **10,536.4 kg** for the four piles.

`tools/rebarx/pile_model.py`, the independent model, gives the same bars and the one Warning (Z-09) below.

## What the print shows

[before/](before/) was printed with the product code of main `20d53425`, and [now/](now/) on 2026-12-27, after #2471 (#1670).

RebarX gives this schedule exactly, with one Warning: the last two rings are 925 apart, not 2,000 (Z-09, #2532).

**Fixed since `before/`:** RebarX refused this sheet. At 1:20 the three sections need 586 mm of the middle column's 574. Now they are drawn at 1:25 and say so, and the two spirals' details and the ring's are beside them, at 1:25 too. Sections A and B have 40 bars and C has 20, which are every second bar.

| On the sheet | Issue |
|---|---|
| Beside the pile, the spiral's 3000 and 6000 stand in line with the main bars' names and read as their lengths | #2520 |

## Clauses that fail

All are the input's own choice:
- **Practical least steel of 0.5 % (GEC 10 6.3, a recommendation):** 0.33 % below 4.5 m.
- **Gap between turns at least 100 mm (EN 1536 7.5.3.2) and 127 mm (AASHTO 5.12.9.5.2), requirements:** 88 mm at the 100 pitch.
- **Cover of 150 mm at this diameter (GEC 10 6.9, a requirement):** 100 mm.
