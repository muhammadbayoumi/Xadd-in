## #1132 step 3, stage 5 round 6: what was done with each finding

Round 6's review is -7969841129. It found no must fix and no should fix, so the sixth round is clean. It found five optional points. All five are answered in round 7's mock, `mock/1132-step3-columns` at `57ed668a`, or in the page. So are three changes from outside the review, listed after them.

**The review's findings:**
- **R6-1, done.**
  - The code and the record now say "derived" for marker 2: `tools/gallery/RebarXScenarios.cs:218`.
  - `RebarXDerived.cs:12-13` names the CSL tube count among Pile types' worked-out values.
  - The page's third question now reads "the derived CSL count".
  - Round 5's dispositions were wrong on two points. They said the third question had changed: it had not. They said Settings shows the three-kind legend: it shows «Typed · Inherited ↓», which is right, because no Settings value is derived.
- **R6-2, done.** Q1 B's cost now counts only the Sources these pictures draw.
  - Minimum clear spacing's Source is not drawn at 600. It stays whole under B with about two pixels to spare, so a scale or font change could cut it.
  - The count stays three: Ring lap's at 1100, Spiral lap's at 600 and Verticality tolerance's at 600.
- **R6-3, done.** #1607 is on round 7's collisions line.
  - #1607 adds result columns after Pile types' last column.
  - Where they sit beside CSL tube count and Test pile follows the coordinator's single rule for results and later inputs, which #1607's concept check raised as its point 10.
  - Main has no result columns yet, so the mock draws the same row under either rule.
  - *Corrected 2026-12-23, after round 7's review (R7-1, -7971248995), and narrowed after round 8's (R8-9, -7972543149): the first of these lines was stale when posted, as #1607 had already moved its results to right after Pile count (`e2d2559d`); the last held until #1607 merged at 22:56Z. The coordinator then ruled that a new input with no place in v26 goes after Checks (-7970605970). Round 8 draws that: the mock holds #1607, and CSL tube count and Test pile follow Bottom cover, after Checks.*
- **R6-4, done.** Row 5 now cites `Inputs.cs:934-979`, found in the file by their text.
- **R6-5, done.**
  - Marker 1 names CSL tube count's header, with Test pile's beside it.
  - The blank option's marker names its ↓.
  - The record's paste comment says that any read that works clears a refusal, while the grid's paste clears only when the clipboard holds text (`TableRecord.cs:667-669`). The record's way stays, as the review advised.

**From outside the review:**
- **Platform goes with the levels, after Toe.**
  - Concept v26's Piles keeps the levels together: Cut-off, Toe, Cap top. The coordinator ruled on 2026-12-23, under the owner's rule on #1644, that Platform matches v26. RebarX UI quality's independent read recommends the same (-7969736447).
  - Its sentence in the Piles line moves to its column's place, and the gallery's sample rows put the value there.
  - The cost, measured: the code reads Piles by name (`PileInput.cs:211-213`), so no reader moves. 21 rows in 7 UI test files write Piles rows by position past Toe, with On key plan 7th and Cap 8th. Each takes a blank in Platform's place in the UI PR. One is the example table's row (`tests/RebarX.UI.Tests/Fixtures.cs:167`), which makes its 24 piles. The others are in CalculateTests (1), DrawingTabTests (2), ExportTests (6), InputReadingTests (7), PageBodyTests (1) and RebarXFindingsTests (3). A row that stops at Toe needs nothing. *Corrected after posting: this said 19 rows in 6 files. `count_piles_rows.py`, beside the page, lists each row.*
  - Old workbooks are no constraint: the owner is the only user (2026-12-20).
- **The concept check, corrected by that read.**
  - Thousands separators are already #1395, which is open. Only the true minus and the grouped coordinate digits are new on #1289, so the #1289 comment is corrected.
  - CSL tube count and Test pile are inputs that nothing reads yet. Concept v26 puts such inputs (#344's six) after Checks, not before the results, and the page's mapping now says so.
- **Captured again** at `57ed668a`: all four runs, and the page rebuilt from them.
