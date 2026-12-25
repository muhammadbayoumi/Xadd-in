# 13: a cage length typed in metres

[Case 01](../01-simple-pile/README.md) with one thing changed.

| Input | Case 01 | Here |
|---|---|---|
| Cage length | 9000 | **9** |
| Zones | 9,000 mm | 9,000 mm, unchanged |

## Expected result

RebarX keeps the 9,000 mm zones for all three types of steel. The schedule matches [case 01](../01-simple-pile/README.md), including the 1,000 mm projection on each H25 bar.

- V-06 flags the 9 mm cage as shorter than the 1,200 mm diameter and suggests checking the units.
- Z-01 reports the 8,991 mm difference. The window combines the three zone warnings into one finding with links to all four cells.
- The spiral and rings have enough length for the first turn and ring, so Z-02 does not apply. [Case 18](../18-all-in-metres/README.md) covers zones entered as 9 mm too.

Sheet 2 still has too little room for the labels of a 9 mm cage. The warnings page lists this pile type before those with sheets. The bar schedule remains available.

## Earlier prints

[before/](before/) shows the original refusal. [now/](now/) at `6febfa19` shows the earlier behaviour that cut each zone at 9 mm.
