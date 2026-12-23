# 07: a cage a little over a stock bar

[Case 01](../01-simple-pile/README.md) with one thing changed.

| Input | Case 01 | Here |
|---|---|---|
| Cage and its zones | 9,000 mm | **11,500 mm** |
| Toe | −11.10 | −13.60 |

## The schedule by hand

- **Main bars:** 11,500 + 1,000 = 12,500, which is 500 over a stock bar. With a lap of 1,500: **12 of 12,000 and 12 of 2,000**.
- **Spiral:** 11,500 / 150 + 3 = 79.67 turns of 3,107.5 = 247,565: **21 of 12,000 and one of 7,675**.
- **Rings:** 0 to 10 m at 2 m, and 11.5 m: **7**.
- **Mass:** 3,777.5 kg for the four piles.

`tools/rebarx/pile_model.py`, the independent model, gives the same bars.

## What the print shows

[now/](now/) was printed on 2026-12-23 with the product code of main `57431699`.

RebarX gives this schedule exactly. The 2,000 bar is 1,500 of lap to gain 500, and RebarX says so: «Bar P1-02 adds only 500 mm: 1,500 of its 2,000 mm is lap.» That notice is what #1447 asked for. It suggests no way out here, because its suggestion is for a lap where the bar size changes; shortening the projection or the cage by 500 is left to the designer.

No new problem.

The problems that case 01's sheet has are here too: #1412 · #1359 · #1411 · #1561 · #1557 · #1560 · #1734 · #1735.

## Clauses that fail

- **At most half of the splices at one level (GEC 10 6.5, a recommendation): 100 %.** This is RebarX's own rule, not the input's: it laps every bar line at one level. It is in #1522's list.
- **Internal bracing at a length of 8 diameters or more:** not modelled, RebarX has no bracing bars.
