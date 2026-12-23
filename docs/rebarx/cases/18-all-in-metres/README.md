# 18: every length typed in metres

[Case 13](../13-wrong-input/README.md) with the zones typed in metres too.

| Input | Case 13 | Here |
|---|---|---|
| Cage length | 9 | 9 |
| Longitudinal, spiral and ring zones | 9000 | **9** |

## What the print shows

[before/](before/) is the print of 2026-12-23, with the code of main `10c7fc3d`.

**RebarX said nothing.** The cage and its zones agree at 9 mm, so there was no finding. The schedule lists 12 bars of 1,025 mm: 9 mm and the 40Ø above the cut-off, up to 25 mm. The pile is 9,100 mm from cut-off to toe.

**The spiral and the rings were gone, with no word.** The first turn and the first ring start 75 mm below the pile head (#1561), which is below the end of this cage.

The sheet is refused, because the pile type does not fit it.

## What it says since #1839

[now/](now/) has the same 12 bars and two Warnings:

- V-06: "P1's cage is 9 mm long, shorter than the pile is wide, 1,200 mm. Lengths are in mm, and this one may be in metres. Its bars are made for the length typed. Correct Cage length in Pile types."
- Z-02: "P1 has no spiral: its cage, 9 mm long, ends before the first turn, 75 mm down. The cage is too short to hold one. Correct Cage length in Pile types." and the same for the rings. Both are on the Cage length cell, so the window shows them as one.

The sheet is still refused, for the reason [case 13](../13-wrong-input/README.md) gives.

## Clauses

They judge the values typed in the tables. Those on the spiral say "meets" though no spiral is made, so they say nothing about this pile.
