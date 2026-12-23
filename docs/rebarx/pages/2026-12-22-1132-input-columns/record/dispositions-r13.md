## #1132 step 3, stage 5 round 13: what was done with each finding

Round 13's review is -7977066861. It found no must fix, one should fix (R13-1) and four optional findings (R13-2 to R13-5). Each is done here. Round 13's sheet draws the result, and stage 5's fourteenth round reviews it.

**Should fix**
- **R13-1, done.**
  - I read the code again at `b7248398`. When Pile types is read and holds no type, `CageShowsTypes()` (`RebarXContent.cs:484`) makes Cage's body the Pile types table alone, so no zone table shows.
  - So a zone table is on screen with no type chosen only while Pile types could not be read. `Found` is false then, because the read was busy, missing or failed (`TableStore.cs:127-131`).
  - The zone paragraph now says so. No count changes.
  - *Dated correction, 2026-12-23:* two posted sentences are wrong in their "holds no type" half:
    - round 10's review (`review-r10.md`, R10-2): "A paste reaches From–to first only when Pile types holds no type, …";
    - round 12's answer (-7976075921, R12-4): "as when Pile types holds no type or is not read".
  - Both stay word for word as posted, and this note corrects them. The #1132 record's update of about 08:30 said the same, and its next update corrects it.

**Optional**
- **R13-2, done.**
  - The paragraph now says the zone tables take as many pastes as drawn whether a type is chosen or not. With From–to after the inputs, they would take 4 where a type is chosen.
  - The table's two outcome columns are now headed "As drawn, a type chosen" and "Had From–to come after the inputs, a type chosen".
  - The builder also counts the pastes taken as drawn with no type chosen, and stops unless they equal those with one.
- **R13-3, done.**
  - The builder's comment says #1658 read four outcomes and named no state. Placing them where no type is chosen is the session's own reading of `ZoneFillOf` and `CageShowsTypes`.
  - Its stop message names no state.
- **R13-4, done.** `make_stage4_r13.py` reads main and each open PR's head as it runs, through `gh pr view`.
  - It stops unless each PR is still an open draft and everything the sheet says of it holds:
    - its conflicts with the mock, or, for #1595, that its three conflicts are main's;
    - the files it shares with the mock;
    - for #1651: the main it holds, that it still rewrites `TypeFallbacks`, and `count_piles_rows.py`'s 25 rows in 8 files at its head, against 23 in 7 at the mock's.
  - It writes the heads it read, all checked at round 13's sheet (-7977141694): #1651 at `b37ac19e`, #1599 at `c25d2949`, #1665 at `cd3985e8`, and #1595 still at `e72cda38`. #1651 moved from `0980c1f6` while this round was answered.
- **R13-5, done.** #1631's title and body now describe round 13:
  - the mock at `b7248398`;
  - the folder as it stands;
  - its `Waits on` lines;
  - a "Not done yet" list.
