## #1132 step 3, stage 5 round 8: what was done with each finding

Round 8's review is -7972543149: no must fix, three should fix (R8-1 to R8-3) and nine optional (R8-4 to R8-12). Each is answered in round 9. Round 9 also adds the page's Q3, the paste question, by the coordinator's ruling (-7971711132; #1658). Stage 5's ninth round reviews Q3 alone, and its tenth reviews this.

**Should fix**
- **R8-1, done.** One picture now shows Pile types as it opens.
  - `pile-types` opens as the window does, unscrolled (`tools/gallery/RebarXScenarios.cs:126`, at `614cb499`). At 600 × 400, CSL tube count is cut and Test pile is out of view.
  - The other three Pile types states still scroll to Test pile.
  - v26's comparison takes `pile-types`, so it now sets both tables as they open.
  - The concept section's Pile types item names this as the order's second cost, beside the paste.
  - Every state was captured again at `614cb499`. Only `pile-types`' two captures at 600 × 400 changed, compared on RGB. The page's pictures that changed are the two of `pile-types` and v26's Pile types comparison.
- **R8-2, done.** #1665 (#1377 task 3, a draft) is on the collisions line:
  - it shares three of the mock's files;
  - `git merge-tree` finds no conflict outside `RELEASE_NOTES.md`;
  - its units in the headers push the two inputs further out at 600 × 400.

  The concept section's grids item names it too.
- **R8-3, done.** The `pile-types-problems` row now says why P3's Checks is blank: the mock passes Test pile to the core as Yes or No (`PileInput.cs:203`). The core PR gives the core the option and V-01 to refuse a value outside it (stage 3, point 1), so there P3 shows «1 error», as P2 does. The mock does not change for it: that is the core PR's work.

**Optional**
- **R8-4, done.** The concept item says a block pasted across the results is refused "from Excel or not". Q3's option A quotes the refusal's placeholder words.
- **R8-5, done.** The dash sentence gives each cause: P1's refused diameter, and P4's and P5's being made with only a Diameter and a Cage length, as `pile-types`' P4 is.
- **R8-6, done.** The sheet says #1607 was reverted when main's run crashed in Platform.Tests' x86 test host (#1622's flake). The page gives no cause.
- **R8-7, done.** The runs are at `614cb499`, the head the page and the sheet name.
- **R8-8, done.** Round 7's dispositions (-7971276235) carry a dated note that #1654 overtook them three minutes after posting.
- **R8-9, done.** Round 6's R6-3 correction (-7969940328) now says that only the first of its three lines was stale when posted. The last held until #1607 merged at 22:56Z.
- **R8-10, done.** `count_piles_rows.py` takes a brace only when it opens the entry's own value. No count changes.
- **R8-11, done.** The counts are given at the new head:
  - 23 rows in 7 files at `614cb499`, which holds #1597 through #1668;
  - 25 in 8 with #1651.
- **R8-12, done.** Row 1's class reads "N (owner; the coordinator's rulings under #1644)".

**The mock** is at `614cb499`. It holds main `30e64033` and the scenario change; nothing else changed.
