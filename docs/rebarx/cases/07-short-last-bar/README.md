# 07: a cage a little over a stock bar

[Case 01](../01-simple-pile/README.md) with one thing changed.

| Input | Case 01 | Here |
|---|---|---|
| Cage and its zones | 9,000 mm | **11,500 mm** |
| Toe | −11.10 | −13.60 |

## The schedule by hand

- **Main bars:** 11,500 + 1,000 = 12,500, which is 500 over a stock bar. With a lap of 1,500: **12 of 12,000 and 12 of 2,000**.
- **Cages:** Maximum lifted cage length is blank, so a cage is no longer than a stock bar: **two, of 12,000 and 2,000** (#1222).
- **Spiral:** each cage has its own, and the upper one runs one lap of 576 past the foot of its bars, at 11,000. A turn is 3,107.5.
  - Upper cage, 75 to 11,000: 72.83 + 1.5 turns, and the lap = 231,568: **20 of 12,000 and one of 3,100**.
  - Lower cage, 11,000 to 11,500: 3.33 + 1.5 turns = 15,020: **one of 12,000 and one of 3,600**.
- **Rings:** 75 to 10,075 at 2 m, and 11.5 m: **7**.
- **Mass:** 3,774.0 kg for the four piles.

`tools/rebarx/pile_model.py`, the independent model, gives the same bars.

The 21 full spiral bars of 12,000 share mark 03 across both cages.

## What the print shows

[now/](now/) was printed on 2026-12-23, after the first part of #1222.

RebarX gives this schedule exactly. The 2,000 bar is 1,500 of lap to gain 500, and RebarX says so: «Bar P1-02 adds only 500 mm: 1,500 of its 2,000 mm is lap.» That notice is what #1447 asked for. It suggests no way out here, because its suggestion is for a lap where the bar size changes; shortening the projection or the cage by 500 is left to the designer. A second notice, K-11, says that the cage is made in two, and that one cage would be 12,500 mm long: with that as the longest cage the crane lifts, this pile is one cage, with the 3,772.0 kg it had before.

**Printed again on 2026-12-27, with the five sheet changes of #2236 to #2241:** the toe detail says that 01 ends at −13.000 and shades its lap (#2239).

**Printed again on 2026-12-27, at main `3ca06d73`:** under the lap the toe detail has one line for each 02 (#2277), and the lower cage's one ring is named with its level (#2275).

The problems that case 01's sheet has are here too: #1412 · #1359 · #1411 · #1557 · #1560 · #1734 · #1735.

## Clauses that fail

- **At most half of the splices at one level (GEC 10 6.5, a recommendation): 100 %.** This is RebarX's own rule, not the input's: it laps every bar line at one level. It is in #1522's list.
- **Internal bracing at a length of 8 diameters or more:** not modelled, RebarX has no bracing bars.
