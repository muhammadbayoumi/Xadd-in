**1299c, stage 5, round 6 at `b8ca0f4c`: two independent reviewers, with 0 must fix, 3 should fix and 1 optional. The proposal goes back to stage 4.**

Each finding below was checked against the code before it was recorded. The reviewers' briefs and reports are kept with the page's folder (`docs/rebarx/pages/2026-12-23-1299c-pile-type-row/record/round6/`), on the study's branch until it merges.

### Reviewer 1 (axes 1, 2, 5, 6, 7, 10)

All of round 5's points on these axes are closed:
- should fix 1, the line's looks: each part takes its look from `LookOf`, except the typed colour (below), and breaks K1–K6, L1–L5 and M1–M4 each turned red;
- optionals 1 to 4.

The reviewer also checked:
- the Q1 A quote and the 14 Supabase references at the pin;
- every cost number;
- the runs;
- that main `ee298ae9` conflicts with this branch only in `Refill` and changes no platform file, no `RebarXContent.cs` and no core;
- that the docs folder names no local user, path, address, client or lab.

**Should fix 1: a typed value on the line is not in `foreground`.**
- **Confirmed at the code.**
  - `LookOf` gives a typed value no colour of its own. `ChoiceRow.ColourOf` gives it the line's colour, `muted-foreground` (`ChoiceRow.cs@b8ca0f4c:690-694`).
  - The legend gives «Typed» `Foreground` (`TableView.cs@b8ca0f4c:198`).
  - The line's words and separators are placed as typed (`ChoiceRow.cs:793, 795`).
- **Against the owner's Q1 A, task 2 (-7954919905).** It reads "typed: upright, in `foreground` (17.50:1 on Clay light)" and "One place decides a value's look … The grid, the record view and the legend all read it".
- **The look on Cage.** The line's typed values were muted, the colour of «Derived», right above a legend whose «Typed» is `foreground`, so only the slant told them apart. "In the line's colour" was this session's own reading in round 5, and it was never put to the owner.
- **Decision: back to stage 4, as Q1 A says.** It is no departure, so there is nothing to put to the owner.
  - A typed value takes `foreground`, as the legend's «Typed» does.
  - The words around the values keep the line's colour, `muted-foreground` (map row 15), as words of no kind: the mark, the separators, «Not drawn» and its reason.
  - The dash is no value, so it becomes words of no kind too. It stays muted, as Supabase's is (`QueryPerformanceGrid.tsx@86c813ec:255`).
  - "So the line decides none of its own" goes from the page and from the test's summary.

**Should fix 2: following the folder's README does not rebuild the page.**
- **Confirmed.** `build-r6.sh` runs `cd "$S/page"`, reads `$S/stage23-comment.md`, and reads the review from `$S/page`. The README says to run it from `builder/`, with S holding `record/stage23-comment.md`.
- **Fix.** The script runs from its own folder. The README says what S holds, and that `review.md` is the round's record.

### Reviewer 2 (axes 3, 4, 8, 9, 11)

All of round 5's points on these axes are closed: the P-06 state, the wrap's heights, and the Narrator wording.

The reviewer also checked:
- that the legend follows every line, after a choice, a change and a Recognize;
- the contrast, computed again: an inherited value is 4.58:1 in Clay light, and the lowest pack passes by 0.08;
- that italics, not colour alone, tell typed from derived;
- the least page, 320 × 315 DIP;
- that everything stays on Excel's thread.

**Should fix 1: a screen reader hears none of the line's kinds.**
- **Confirmed at the code.**
  - The line's description is each part's words and value (`ChoiceRow.cs@b8ca0f4c:97, 570-571`), and the announcement after a keyboard choice says the same (`:551-560`).
  - A cell says where its italic value comes from: `DescribeCell` adds its fallback's or its derived column's description (`TableEditor.Access.cs:69-90`, `TableEditor.cs:913-920`). The cell's tooltip shows the same words (`:662`).
  - Cover's and Pile count's descriptions are #296's placeholder (`RebarXDerived.cs:69-74`). So is #1607's Mass per pile column's (`description: TableEditorWords.Pending`, at `86b5a718`).
- **What a user hits.** Narrator reads a blank Cover's «cover 65 mm» on the line as it reads a typed 65 mm (WCAG 2.2 SC 1.3.1), while the cell adds its description. Q1 A's task 2 keeps that description: "UI Automation's description keeps saying where a blank's value comes from (`ItalicDescription`), in the words RebarX gets from #296."
- **Decision: back to stage 4.**
  - Each part of the line carries the words its cell says of the same value, from the same place:
    - Cover's and Pile count's from their fallbacks' one description;
    - the mass's from the Mass per pile column's: #1607's at the build, the same placeholder in the mock.
  - The line's description says them after the value, as `DescribeCell` does. A typed value and the dash say nothing more. Until #296's words come, the placeholder is read aloud, as a cell's is.
  - The tests pin it, and sections 5 and 8 say what is heard.
  - The line's values take no tooltip. The legend names each look, and the cells, where the values are typed, keep theirs. Round 7 judges this.

**Optional 1: a new line lays out the whole row again, and the page's change column leaves the row's own update out.**
- **Confirmed.**
  - `SetLine` ends in `Lay()` (`ChoiceRow.cs:562`).
  - A change of the tables runs `ShowTypeRow`, which sets the choices and the line again (`RebarXContent.cs:761, 1059-1060`).
  - Section 7 times only `LeftOutOf` for a change, and says "the row asks only which types the drawings leave out".
- **Decision.**
  - The page times the row's own update on a change, its choices and its line as `ShowTypeRow` sets them, and that sentence goes.
  - Laying out only the line when the choices are the same is left to the build, as the reviewer says, under the build's gate.

**Other work on the same files:** #1607 (`86b5a718`) and #1597 (`231b00f3`) have moved since the measure, so they are measured again for round 7. #1607's `TableView.RecomputeDerived` calls `LegendChanged()`, which the row follows as a part of the legend.

### Next step

1. Tests first, at the mock:
   - a typed value in `foreground`, and words, separators and the dash in the line's colour;
   - the line's description with each part's words, from the same place as its cell's.
2. The change, in `ChoiceRow.cs`, `RebarXContent.cs` and `RebarXDerived.cs`; then break it and watch the tests fail.
3. Everything again:
   - the row's tests, every RebarX window test, and the 18 repeated runs;
   - the cost, with the row's own update on a change;
   - the pictures, since the line's typed values change colour in every state that shows a line;
   - the contrast of a typed value on the line.
4. The page: the kinds table, sections 5, 7 and 8, the open PRs measured again, the README and the build script.
5. Review round 7.
