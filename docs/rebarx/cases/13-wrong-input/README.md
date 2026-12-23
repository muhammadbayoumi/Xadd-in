# 13: a cage length typed in metres

[Case 01](../01-simple-pile/README.md) with one thing changed.

| Input | Case 01 | Here |
|---|---|---|
| Cage length | 9000 | **9** |
| Zones | 9,000 mm | 9,000 mm, unchanged |

## What the print shows

[before/](before/) and [now/](now/) are the same print, made on 2026-12-23 with the product code of main `57431699`.

The columns are in mm, so a 9 typed for 9 m is a 9 mm cage. Up to #1839 RebarX refused it: three errors, no schedule and no sheet.

Since #1839 a finding warns and the bars are still made. The zones are cut at the cage's end, 9 mm, with three warnings, two more say that no spiral and no ring is made, and one that the cage is shorter than the pile is wide, so the schedule lists 12 bars of 1,025 mm: 9 mm and the 40Ø above the cut-off, up to 25 mm. The first spiral turn and ring would start below that. The sheet cannot hold such a cage and is still refused. `expected.json` says so.

**The reason is not clear.** The user reads, three times over:

> Z-01 Error (type P1, role longitudinal, problem beyond, from 9, to 9000) and 1 more cell

It never says that the zones run past the end of the cage, that the cage is 9 mm long, or that mm were expected. Only the cutting notices have been put in words; every other rule still shows its number and data, which waits for the messages plan (#296).

| On the sheet | Issue |
|---|---|
| RebarX's findings read as rule numbers and data, not as sentences | #296 |

## Clauses that fail

The two that fail are measured on the 9 mm cage, so they say nothing about the pile.
