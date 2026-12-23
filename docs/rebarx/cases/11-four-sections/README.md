# 11: four sections, so a sheet 3

[Case 01](../01-simple-pile/README.md) with one thing changed.

| Input | Case 01 | Here |
|---|---|---|
| Main bars | 12 H25 for 9 m | **12 H25 for 4.5 m, then 6 H25 for 4.5 m** |
| Spiral | H12 at 150 for 9 m | **H12 at 100, 150 and 100, for 3 m each** |

## The schedule by hand

- **Main bars:** six of **10,000**, and six that stop at 4.5 m, **5,500**.
- **Spiral at 100, top and bottom:** 30 + 1.5 = 31.5 turns each, 97,823: **8 of 12,000 and one of 6,450**, twice.
- **Spiral at 150, the middle:** 20 turns, no end turns, 62,150: **5 of 12,000 and one of 5,050**.
- **Rings:** case 01's.
- **Mass:** 2,619.9 kg for the four piles.

`tools/rebarx/pile_model.py`, the independent model, gives the same bars.

## What the print shows

[before/](before/) and [now/](now/) are the same print, made on 2026-12-23 with the product code of main `57431699`.

RebarX gives this schedule exactly, with no finding. The sections move to sheet 3, and sheet 2 says «SECTIONS A TO D: SEE SHEET 3». The bars in the four sections are 12, 12, 6 and 6, as they should be.

**Sheet 3 is where the missing section titles hurt most (#1412):** it has four circles and nothing says which is A, B, C or D.

| On the sheet | Issue |
|---|---|
| 03, 04 and 07, 08 are the same spiral bars under two pairs of marks; asked there | #1459 |
| The spirals meet at 3 m and at 6 m with no lap | #1214 |

The problems that case 01's sheet has are here too: #1412 · #1359 · #1411 · #1561 · #1557 · #1560 · #1734 · #1735.

## Clauses that fail

All are the input's own choice:
- **Practical least steel of 0.5 % (GEC 10 6.3, a recommendation):** 0.26 % below 4.5 m.
- **Bars at most 400 mm apart (EN 1536 7.5.2.5, a recommendation):** 498 mm below 4.5 m.
- **Gap between turns at least 100 mm (EN 1536 7.5.3.2) and 127 mm (AASHTO 5.12.9.5.2), requirements:** 88 mm at the 100 pitch, top and bottom (#1522).
