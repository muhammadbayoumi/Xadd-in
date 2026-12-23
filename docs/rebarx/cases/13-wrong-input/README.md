# 13: a cage length typed in metres

[Case 01](../01-simple-pile/README.md) with one thing changed.

| Input | Case 01 | Here |
|---|---|---|
| Cage length | 9000 | **9** |
| Zones | 9,000 mm | 9,000 mm, unchanged |

## What the print shows

[before/](before/) and [now/](now/) are the same print, made on 2026-12-23 with the product code of main `57431699`.

The columns are in mm, so a 9 typed for 9 m is a 9 mm cage. RebarX must refuse it, and it does: three errors, no schedule and no sheet, as `expected.json` says.

**The reason is not clear.** The user reads, three times over:

> Z-01 Error (type P1, role longitudinal, problem beyond, from 9, to 9000) and 1 more cell

It never says that the zones run past the end of the cage, that the cage is 9 mm long, or that mm were expected. Only the cutting notices have been put in words; every other rule still shows its number and data, which waits for the messages plan (#296).

| On the sheet | Issue |
|---|---|
| RebarX's findings read as rule numbers and data, not as sentences | #296 |

## Clauses that fail

The two that fail are measured on the 9 mm cage, so they say nothing about the pile.
