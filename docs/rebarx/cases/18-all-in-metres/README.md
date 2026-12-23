# 18: every length typed in metres

[Case 13](../13-wrong-input/README.md) with the zones typed in metres too.

| Input | Case 13 | Here |
|---|---|---|
| Cage length | 9 | 9 |
| Longitudinal, spiral and ring zones | 9000 | **9** |

## What the print shows

[before/](before/) is the print of 2026-12-23, with the code of main `10c7fc3d`.

**RebarX says nothing.** The cage and its zones agree at 9 mm, so there is no finding. The schedule lists 12 bars of 1,025 mm: 9 mm and the 40Ø above the cut-off, up to 25 mm. The pile is 9,100 mm from cut-off to toe.

**The spiral and the rings are gone, with no word.** The first turn and the first ring start 75 mm below the pile head (#1561), which is below the end of this cage.

The sheet is refused, because the pile type does not fit it.

## What it must say

Two Warnings, ruled on #1839 and built in PR #1853: the cage is shorter than the pile's diameter, and the spiral and the rings are left out. `expected.json` holds them in words, because their rule ids are not chosen yet. The build puts the ids in, and changes the count if it warns of the spiral and the rings apart. Until then the case fails, as it should.

## Clauses

They judge the values typed in the tables. Those on the spiral say "meets" though no spiral is made, so they say nothing about this pile.
