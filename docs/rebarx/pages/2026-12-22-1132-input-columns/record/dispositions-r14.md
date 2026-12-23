## #1132 step 3, stage 5 round 14: what was done with each finding

Round 14's review is -7978301588. It found no must fix, one should fix (R14-1) and three optional findings (R14-2 to R14-4). Each is done here. Round 14's sheet draws the result, and stage 5's fifteenth round reviews it.

**Should fix**
- **R14-1, done.**
  - I read it again at `b7248398`. The window has its own words for a table it holds no read of (`Unread`, `RebarXContent.cs:611-614`):
    - "is not in this workbook" for a missing one;
    - "could not be read" for a busy or failed one.
  - While Cage is open, only a missing Pile types takes the chosen type away. A table that is gone leaves the edit service's tables, while one Excel would not read now keeps its last read (`EditService.cs:84-87`).
  - The page then makes Cage's body again (`RefillCageSoon`, `RebarXContent.cs:740`). The new zone views have no fill, so a whole row is refused at From–to.
  - Q3 now uses the review's words:
    - "only while Pile types is not in the workbook or could not be read";
    - "While Pile types is read and holds no type, Cage shows the Pile types table and no zone table".
    - "as one is once Pile types holds a type" now reads "as one is whenever Pile types is read and holds a type".
  - The same words are now in:
    - the builder's comment;
    - round 14's sheet, in its round 13 line;
    - the README's round 13 line;
    - the #1132 record's R12-4 line.
  - No count changes.

**Optional**
- **R14-2, done.**
  - `make_stage4_r14.py` now checks that #1651 changes lines inside `TypeFallbacks`. It finds the method's lines at the main #1651 holds, and stops unless a hunk of #1651's diff falls inside them. A changed doc line beside the method no longer passes.
  - It now reads every open PR, not only the four the sheet names. It compares each PR's files with the mock's through git, and stops if a PR the sheet does not name shares a file with the mock. The file lists come from git because `gh pr list` lists at most 100 files a PR, and #1651 changes 180.
  - Its docstring, the sheet and the README now say what it checks:
    - each PR's conflicts;
    - the files each PR shares with the mock;
    - for #1651: the main it holds, its `TypeFallbacks` lines and its row count.
  - #1665's header widths are round 8's review's count, which no maker counts again. The sheet now says so.
  - *Dated correction, 2026-12-23:* round 13's answers (-7977118443, R13-4) said the maker stops unless "everything the sheet says of it holds". It checked only the items listed there; #1665's header widths were not among them.
- **R14-3, done.**
  - #1631's body now says the record's `.md` files are word-for-word copies of GitHub comments, all of them #1132's except `probe-1643.md`, which is #1643 -7970715628. The `make_*.py` files are the scripts that wrote the sheets.
  - Its `Waits on` lines take the owner's form (mbi-skills#142): `Waits on muhammadbayoumi/Xadd-in#N: …`.
  - The README's list of dated corrections now names round 13's and round 14's.
- **R14-4, done.**
  - The #1132 record's R12-4 line now says that #1658 read four zone outcomes and named no state, and that placing them where no type is chosen is the session's own reading.
  - Its update headings now give the time in UTC. Each is matched to the edit of the comment that added it: 23:22 on 2026-12-22, then 00:32, 01:15, 01:43, 02:17 and 03:00 on 2026-12-23. The local times I had written ran up to about three hours ahead.
  - *Dated correction, 2026-12-23:* round 13's answers say "The #1132 record's update of about 08:30". That update was made at 02:17 UTC.
