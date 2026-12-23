## #1132 step 3, stage 5 round 10: what was done with each finding

Round 10's review is -7974162867: no must fix, one should fix (R10-1) and three optional (R10-2 to R10-4). Each is done. Round 10's sheet draws the result, and stage 5's eleventh round reviews it.

**Should fix**
- **R10-1, done.** The page now draws main with #1626.
  - The mock merged main `2cbdb4b7` as `b7248398`, pushed. The one conflict was in `TableRecord.cs`'s `EndTyping`: main's early return for a box and the mock's CRLF to LF both stay, the box's return first.
  - Every state was captured again at `b7248398`, and every capture settled. Against round 9's, compared on RGB pixels, only Settings captures changed: 53 of run A's 118, 10 of B's 20, 12 of C's 20 and 12 of the 16 before #1504. Composed, 51 of the page's 87 pictures changed, every one a Settings picture.
  - Each changed picture was looked at again: on contact sheets, and #1626's row at full size. Its box shows ticked, its Source is cut with "…", and Detailing and fabrication now starts at Stock length.
  - The model the runs dump changed only in #1626's row: Round as the code says, a Boolean, after Bar shape reference.
  - `measure.py` measured the new runs. Every column width is unchanged, so Q1's numbers are too. Only the cut Sources at the top of Design and code moved: A and C now cut 2 of 17 rows at 1100, the new one being #1626's own row, and B cuts 3. The sheet's line on the cut Sources says so.
  - The page's footer names the main the mock holds, `2cbdb4b7`, with #1626's box. Round 10's sheet says #1626 merged, and lists it with #1671 among main's gains.
  - Main has since merged only #1674, a progress page, which touches none of the mock's files.
  - The positional Piles rows are unchanged: 23 in 7 files at `b7248398`, and 25 in 8 with #1651, whose head has moved to `e0dae5d1`.

**Optional**
- **R10-2, done.** Q3 now says a zone row copied whole is refused "at Type, which the page fills for the chosen type, or, with no type to choose, at From–to, which sits after Length" (`RebarXContent.cs`, `ZoneFillOf`, at `b7248398`). A's source and Q3's text name the study the same way, "the grid's study".
- **R10-3, done.**
  - The concept item takes the minimum size from the builder's `narrow`, not typed.
  - `pile-types`' caption says the table opens as the window does, and what the minimum size cuts.
  - The three scrolled Pile types pictures' captions say they are scrolled to Test pile.
- **R10-4, done.** Round 7's dispositions (-7971276235) carry a second dated note. It gives the cause of #1607's revert from the record: `8e3f7bae`'s message says main's run on the merge commit failed, and the reapply's (`23c2a26b`) that the run had crashed in Platform.Tests' x86 test host (#1622's flake).
