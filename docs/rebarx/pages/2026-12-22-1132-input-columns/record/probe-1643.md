**Round 3 of #1607's gate (the anchor fix, 68b9d25f..86b5a718): requirements's optional findings** (#1607 -7970713481). Copied from the verdict as written; none is fixed in #1607.

### requirements-r3 OPTIONAL-1
A Pile types row copied from Excel no longer pastes into the window, and nothing on the PR tells the owner

With Mass per pile, Mass and Checks between Pile count and Bottom cover, any pasted block that spans those two columns is refused whole (`TableEditor.Input.cs:164-176`). That includes a whole row of Excel's Pile types table, Type to Bottom cover, which is how a type is copied in from another workbook. On main, where Pile types has no derived column, and in the PR's first build, where the results sat after Bottom cover, the same pastes are taken.

The probe on the real page, at 86b5a718 and with the old anchor:

| Paste | 86b5a718 | Old anchor (last column) |
|---|---|---|
| `30⇥80` at P1's Pile count | Refused at Mass per pile: «Error: [words pending #296]». Nothing written | Applied |
| Diameter to Bottom cover, 5 values, at P1's Diameter | Refused, same cell and words. Nothing written | Applied |
| Type to Bottom cover, 6 values, on the «*» row | Refused, same cell and words. The table keeps 1 row | Applied. The table has 2 rows |
| `31` at Pile count alone | Applied | Applied |

**Why it is only OPTIONAL.** It breaks no source:
- #147's stage 3 row 28 (the owner's A) refuses a paste over a derived column;
- ruling A puts Bottom cover after Checks, which brings this case about;
- the zone tables already work this way around From–to.

**What the PR still owes the owner.**
- Neither the ruling's words nor the PR body mentions this, although the brief assumes the body does.
- The refusal shows #296's placeholder, so the window does not say why.
- #1631 will add two more inputs after Checks, which widens the case.

**Suggested.**
- One line under the body's "Departures and choices": «On Pile types, a pasted block can no longer span Pile count and Bottom cover, as one cannot span From–to; paste Bottom cover on its own.»
- If the merging session agrees, the same in the `## Unreleased` line.
- The coordinator decides whether the owner should hear it before #1631's page goes to him.

