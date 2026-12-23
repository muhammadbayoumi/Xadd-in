# 02: a cage longer than a stock bar

[Case 01](../01-simple-pile/README.md) with one thing changed.

| Input | Case 01 | Here |
|---|---|---|
| Cage and its zones | 9,000 mm | **18,000 mm** |
| Toe | −11.10 | −20.10 |

## The schedule by hand

- **Main bars:** 18,000 + 40 × 25 = 19,000. The lap is 60 × 25 = 1,500, so 12,000 + 8,500 − 1,500 = 19,000: **12 of 12,000 and 12 of 8,500**. The lap runs from 9,500 to 11,000.
- **Spiral:** 18,000 / 150 + 3 = 123 turns of 3,107.5 = 382,224. With laps of 576: **33 of 12,000 and one of 5,250**.
- **Rings:** 0 to 18 m at 2 m: **10**, each 3,850.
- **Mass:** 5,596.4 kg for the four piles.

`tools/rebarx/pile_model.py`, the independent model, gives the same bars.

## What the print shows

[now/](now/) was printed on 2026-12-23 with the product code of main `57431699`.

RebarX gives this schedule exactly, with one notice, K-06, that says where the two bars lap. The sheet agrees with it: 01 is 12,000, 02 is 8,500, and the lap is «LAP 1500 mm (60d), TOP −11.500», which is −2.00 − 9.50. Section A is at 9.0 m, clear of the lap.

No new problem.

The problems that case 01's sheet has are here too: #1412 · #1359 · #1411 · #1561 · #1557 · #1560 · #1734 · #1735.

## Clauses that fail

- **At most half of the splices at one level (GEC 10 6.5, a recommendation): 100 %.** This is RebarX's own rule, not the input's: it laps every bar line at one level. It is in #1522's list.
- **Internal bracing at a length of 8 diameters or more:** not modelled, RebarX has no bracing bars.
