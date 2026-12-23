## #1132 step 3, stage 5 round 7: what was done with each finding

Round 7's review is -7971248995. It found no must fix, one should fix (R7-1) and five optional (R7-2 to R7-6). Each is answered in round 8, together with the coordinator's ruling on Pile types (-7970605970).

- **R7-1, done.** The page now says one thing about #1607:
  - Round 8's sheet rewrites the collisions line: #1607's results sit right after Pile count, and the two inputs after Checks.
  - Round 6's dispositions carry a dated correction under R6-3 (-7969940328, edited).
- **R7-2, done.** The Pile types item cites:
  - the ruling, word for word (#1132 -7970605970);
  - #1607's own order (#1607 -7969865190).
- **R7-3, done.**
  - **The section's intro** names how each item is settled: matched in the mock, settled by an answer, or filed on #1289 or held by #1377 and #1395. No item is held for the owner.
  - **The mapping row** names v26's Steel per pile and Total: one per pile, one per type.
  - **The mock's comment** on Platform cites the ruling where it is recorded (`RebarXTables.cs:307`, #1132 -7969869990), at `24a0fd53`.
- **R7-4, done.** #1651 (a draft) is on the collisions line. It shares `RebarXDerived.cs`, and rewrites `TypeFallbacks`, where the mock adds the CSL count.
- **R7-5, done.** The cost line gives three numbers:
  - 21 rows on today's main, with #1607 held;
  - #1597 and #1651, if they merge first, add 2 rows each: 25 in 8 files;
  - the UI PR counts again on the main it is built on.
- **R7-6, on the page and to the coordinator.** The page's Pile types item names the paste cost that rule A brings, as #1643 -7970715628 probed it:
  - a block pasted from Excel can no longer span the results, so a whole Pile types row copied from another workbook is refused;
  - the two inputs after Checks widen that.

  Whether the owner should hear it before the page goes to him is the coordinator's to decide, as #1643 says. The page shows it rather than leave it out.
- **Not checked, as the review says:** the equality claims of rounds before round 7. Round 7's own claims were checked again on every colour channel, and they hold.

**Also this round:**
- **#1607** merged as `11ae363e`, and was reverted as `8e3f7bae` when main's tests failed on the merge commit. #1378 part 2 comes back as a new PR that reverts the revert.
- **The mock** merged today's main (`ff542c42`), then reverted the revert (`987809a9`), so it still holds #1607's columns, as that PR will.
- **The captures stand.** The mock's code at `24a0fd53` is the same as at `413f0f4c`, where every state was captured, except for the one comment (`git diff 413f0f4c 24a0fd53 -- modules platform tools tests`).

*Overtaken three minutes after posting (round 8's review, R8-8, -7972543149): main reapplied #1607 as #1654 (`4f2c125b`), and the mock merged main as `0e8f6afc`, which changed none of its code.*

*Corrected 2026-12-23, after round 10's review (R10-4, -7974162867): #1607 was reverted (`8e3f7bae`) when main's run on the merge commit failed, as that commit's message says. The reapply's message (`23c2a26b`) gives the cause: the run had crashed in Platform.Tests' x86 test host (#1622's flake), and the same tree had passed as the PR's own run.*
