# 26: a pitch made smaller than typed, and a zone with no turn

[Case 01](../01-simple-pile/README.md) with one thing changed.

| Input | Case 01 | Here |
|---|---|---|
| Spiral | H12 at 150 for 9 m | **H12 at 150 for 60 mm, then at 148 for 8,940** |

## The schedule by hand

- **Main bars and rings:** case 01's.
- **The first spiral zone, 0 to 60:** the first turn stands 75 below the head, under this zone's end. So the zone makes **no turn** (Z-08).
- **The second, 60 to 9,000:** dimensions go down to a multiple of 5, so 148 is made at **145** (Z-07).
  - One turn is √((π × 988)² + 145²) = 3,107.3. From 75 below the head, 8,925 / 145 + 3 end turns = 64.55 turns, 200,580 in all.
  - With laps of 48 × 12 = 576, that is **17 bars of 12,000 and one of 6,375**.
- **Mass:** 1,849.6 + 724.5 + 22.6 + 227.9 = **2,824.6 kg** for the four piles.

`tools/rebarx/pile_model.py`, the independent model, gives the same bars and the same three Warnings.

## What the print shows

[before/](before/) was printed with the product code of main `20d53425`, and [now/](now/) on 2026-12-27, after #2484 and #2485 (#2470).

RebarX gives this schedule exactly, with its two Warnings and a third, Z-09: the last two rings are 925 apart, not 2,000 (#2532). The spiral is @145 at every place on the sheet: beside the pile, in the section, on the elevation and in the details.

**Fixed since `before/`:** the zone beside the pile and the section said @148 while the elevation said @145, and no finding said why.

![before and now](close-up.png)

| On the sheet | Issue |
|---|---|
| Beside the pile, the spiral's 8940 stands in line with LONGITUDINAL 12 H25 and reads as the main bars' length | #2520 |
