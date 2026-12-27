# 11: four sections, so a sheet 3

[Case 01](../01-simple-pile/README.md) with one thing changed.

| Input | Case 01 | Here |
|---|---|---|
| Main bars | 12 H25 for 9 m | **12 H25 for 4.5 m, then 6 H25 for 4.5 m** |
| Spiral | H12 at 150 for 9 m | **H12 at 100, 150 and 100, for 3 m each** |

## The schedule by hand

- **Main bars:** six of **10,000**, and six that stop at 4.5 m, **5,500**.
- **Spiral at 100, the top:** from 75 below the head, 29.25 + 1.5 = 30.75 turns, 95,494: **8 of 12,000 and one of 4,125**.
- **Spiral at 100, the bottom:** 30 + 1.5 = 31.5 turns, 97,823, and its lap with the spiral above, 48 × 12 = 576 (#1214): 98,399, **8 of 12,000 and one of 7,025**.
- **Spiral at 150, the middle:** 20 turns, no end turns, 62,150, and its lap, 576: 62,726, **5 of 12,000 and one of 5,625**.
- **Rings:** case 01's.
- **Mass:** 2,615.7 kg for the four piles.

`tools/rebarx/pile_model.py`, the independent model, gives the same bars.

## What the print shows

[before/](before/) was printed on 2026-12-23 with the product code of main `57431699`, and [now/](now/) after #1561's first piece, which moved the first ring and the first turn to 75 mm below the head, and the laps where the spirals meet (#1214).

RebarX gives this schedule exactly, with no finding. Mark 03 covers 16 full spiral bars, eight at the top and eight at the bottom. The five at the middle pitch have mark 05. The sections move to sheet 3, and sheet 2 says «SECTIONS A TO D: SEE SHEET 3». The bars in the four sections are 12, 12, 6 and 6, as they should be.

**Sheet 3 is where the missing section titles hurt most (#1412):** it has four circles and nothing says which is A, B, C or D.

| On the sheet | Issue |
|---|---|
| The schedule holds the laps of the spirals at 3 m and 6 m, but the sheets do not show them | #1214 |

The problems that case 01's sheet has are here too: #1412 · #1359 · #1411 · #1557 · #1560 · #1734 · #1735.

## Clauses that fail

All are the input's own choice:
- **Practical least steel of 0.5 % (GEC 10 6.3, a recommendation):** 0.26 % below 4.5 m.
- **Bars at most 400 mm apart (EN 1536 7.5.2.5, a recommendation):** 498 mm below 4.5 m.
- **Gap between turns at least 100 mm (EN 1536 7.5.3.2) and 127 mm (AASHTO 5.12.9.5.2), requirements:** 88 mm at the 100 pitch, top and bottom (#1522).
