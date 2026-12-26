# 09: a Ø700 pile

[Case 01](../01-simple-pile/README.md) with one thing changed.

| Input | Case 01 | Here |
|---|---|---|
| Diameter | 1,200 | **700** |

## The schedule by hand

- **Main bars:** case 01's.
- **Spiral:** A = 700 − 200 = 500, and one turn is √((π × 488)² + 150²) = 1,540.4. 62.5 turns are 96,276: **8 of 12,000 and one of 4,900**.
- **Rings:** A = 426, down to 425, and π × 405 + 960 + 25 = 2,257.3, up to **2,275**.
- **Clear spacing:** (476 − 25) × sin 15° − 25 = 91.7, under the 100 minimum, so S-01 must warn.
- **Mass:** 2,342.6 kg for the four piles.

`tools/rebarx/pile_model.py`, the independent model, gives the same bars.

## What the print shows

[before/](before/) was printed on 2026-12-23 with the product code of main `57431699`, and [now/](now/) after #1561's first piece, which moved the first ring and the first turn to 75 mm below the head.

RebarX gives this schedule exactly, and S-01 warns. In [before/](before/) there is no sheet: sheet 2 was refused for piles of Ø630 to Ø740, as the ring detail passed its box (#1608), and the window did not say why (#1748). Both are fixed. The print of 2026-12-27 has its sheet, and every number on it is right.

## Clauses that fail

Both are the input's own choice, 12 H25 in a Ø700 pile, which leaves 92 mm between bars. S-01 warns of the first.
- **Bars at least 100 mm apart (EN 1536 7.5.2.6, a requirement).**
- **Bars at least 127 mm apart (AASHTO 5.12.9.5.2, a requirement).**
- **Internal bracing at a length of 8 diameters or more:** not modelled, RebarX has no bracing bars.
