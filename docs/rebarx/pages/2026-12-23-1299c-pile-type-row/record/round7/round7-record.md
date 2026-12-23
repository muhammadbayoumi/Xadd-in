**1299c, stage 5, round 7 at `647069a1` (page at `92f554c6`): two independent reviewers, with 0 must fix, 3 should fix and 6 optional. The proposal goes back to stage 4.** Round 8 also takes the owner's concept rule of 2026-12-23 (#1644 -7968946962), which came after round 6: the row is measured against concept v26 below.

Each finding below was checked against the code and the page before it was recorded. The reviewers' briefs and reports go to the page's folder (`docs/rebarx/pages/2026-12-23-1299c-pile-type-row/record/round7/`) with round 8.

### Reviewer 1 (axes 1, 2, 5, 6, 7, 10)

Round 6's points on these axes are all closed:
- the typed colour: a typed value takes `Foreground`, as the legend's «Typed» does, and breaks T1 to T3 turn red;
- the README: a clone builds the page;
- the spoken words: one place gives each value's words, the cell's and the line's;
- the cost: section 7 matches its run.

The reviewer also checked:
- that the row reads what the Drawing tab reads (`PileDrawings.LeftOutOf`), and the mass what the Mass per pile column reads;
- that the pictures at `e0dae5d1` and at `647069a1` are the same, all 175;
- that main `1d965897` merges with no conflict;
- that #1665 still touches none of this branch's files;
- that the docs folder names no local user or address.

**Should fix 1: section 8 lists two defects the mock no longer has, and leaves out the states that replaced them.**
- **Confirmed.** Section 8 (`r7-text.txt:562`) still counts "the two cases where this mock shows the dash while Calculate prints a mass". Section 4 (`:360`) says both went with the merge of #1654, and the departures table (`:626`) still says "Both listed".
- **Not drawn by any picture:**
  - a refused block table: the mass shows, no type is marked, and the line ends «Not drawn: the table RebarX_Parties could not be read (Busy)», checked only by a test;
  - a drawing that throws: the row marks types by `LeftOutOf`, while the Drawing tab says nothing can be drawn (`RebarXDrawingTab.cs:227-231`).
- **Decision:** section 8 lists those two states, and the departures table loses the two dashes.

**Should fix 2: the merge order is credited to the wrong record.**
- **Confirmed.** The page (`:371`) says "#328's ruling settles the order: if this page is answered before #1665 reaches its gate, …".
  - #328 -7970533460 sets the Window lane's order (#1607, then 1299c, then #1649) and lets #1377's work run where it stays off a lane's files. It has no such rule.
  - The rule is the coordinator's start message for #1377 task 3, quoted on #1377 -7974259966: «If 1299c's stage 6 is approved before task 3 reaches its gate, task 3 yields».
- **Decision:** the page cites that message and keeps its word, approved. An answer that asks for changes is no approval.

**Optional 1: the page and a comment name an Issues tab the window does not have.**
- **Confirmed.** `Tree()` makes one side tab, Drawing (`RebarXContent.cs:1288`). The Issues tab is #1599's draft. Pile types' Checks column counts a type's errors (`RebarXResults.cs:108, 150`).
- **Decision:** «whose Errors Pile types' Checks counts», on the page and in the comment at `RebarXContent.cs:1225`.

**Optional 2: the comment on the nothing-drawn line says the log says the same, which holds in one case of three.**
- **Confirmed.** `LeftOut` returns at line 1134, before its own log line, where the read failed or the host gives no hasher. Its log line is written only where `LeftOutOf` throws. A failed read logs «RebarX could not work out the results (…)» (`RebarXResults.cs:87`), and a missing hasher logs nothing.
- **Decision:** the comment says which case logs what. A test of the line comes if the rig can make the read fail.

**Optional 3: the coordinator's ruling on Cage's No. column (#1289 -7974188884) is missing from section 4.**
- **Confirmed.** It came at 00:58Z, after the page's check: the No. column goes on the left, as v26 and mock A draw it, built by 1299c.
- **What this session found:** the alignment is the shared grid's, not Cage's. `TableEditor.AlignmentOf` puts every number on the right (`TableEditor.cs:486-489`, applied at `:524`), and a table has no way to set a column's. 1299c's brief keeps it out of `TableEditor*.cs`, and the ruling says to tell the coordinator before the grid changes, so the coordinator is told with this record.
- **Decision:** section 4 records the ruling and where the alignment comes from.

**Optional 4: the README's list of `record/` is wrong.**
- **Confirmed.** README line 36 lists `record/round7/` and `review.md`, which `92f554c6` does not hold. `stage5r5-comment.md` holds an unfilled `{{VERDICT}}`: the comment posted for round 5 is `round5-record.md`.
- **Decision:** the README lists what the folder holds.

### Reviewer 2 (axes 3, 4, 8, 9, 11)

Round 6's points on these axes are all closed:
- the spoken source: each value nobody typed says what its cell says, checked against the cells at run time;
- the cost of the row's own update;
- the line's values with no tooltip: judged acceptable, though the page's reason is half right (optional 1).

The reviewer also checked:
- one decider for left-out types, with breaks R1 to R3 red;
- that #1626's rounding reaches the line and the column through one read;
- the split between the pictures' commit and the tests' commit;
- that nothing leaves Excel's thread;
- the cost at 100 types.

**Should fix 1: at the page floor, a «Not drawn: …» reason is cut, and nothing shows it whole.**
- **Confirmed at the code.** The line breaks only between parts (`ChoiceRow.cs:806`). A part wider than the room is clipped to it (`:816`) and drawn on one line with an ellipsis (`:699-700`). The line has no tooltip (`:966-980`).
- **What a user sees.** At `WindowSizes.PageFloor`, 320 DIP (WCAG 2.2's reflow width), the line starts at 66 DIP and has 254 of room. «Not drawn: the table RebarX_PileCaps could not be read (Busy)» needs 383 DIP at 14 px, so it shows as «Not drawn: the table RebarX_PileCaps c…». The part cut off is the one that tells the user to finish the cell's edit.
- **Missed until now.** The page says "nothing is cut" (`:359`), and the least-page test lays out only P1's normal line (`PageBodyTests.cs:294-322`).
- **Decision:** a part wider than the line wraps at the line's left, word by word, and keeps its value after its words. A least-page test on the refused state checks that every piece is as wide as its words.

**Optional 1: the tooltip reason.** The legend names a value's kind, not the source a screen reader hears, and Mass per pile is typed nowhere. **Decision:** the page says so, and #296 records that the choice is judged again once its words replace the placeholder.

**Optional 2: section 8's list is stale.** It is the same point as reviewer 1's should fix 1, and is decided there.

### Against concept v26 (#1644)

The owner's rule (#1644 -7968946962): every RebarX window piece is like concept v26 or better before it merges. The row is content (the owner's split, -7970010243), so v26 is its floor, with mock A where the owner chose it (#1291 Q1 A).

**How it was measured.** v26's Cage was drawn in Edge from `v26.html`, Clay light, at 1100 × 640 and 600 × 400 at 150 %. Look A was taken in the gallery's three-types state at `647069a1`, at the same sizes and scale. Both were read by #1644's checklist rule (-7973478070): device px, v26's CSS px × 1.5, ±1.

| Rows | v26 (mock A where it governs) | Look A at `647069a1` | Round 8 |
|---|---|---|---|
| CG-T1, CG-C2: the label | 12.5 px, `--fg2`: ink 68 wide, cap 13 | 14 DIP: ink 76 wide, cap 15; `mutedForeground` | **Match:** 12.5 DIP. The colour is G1, held with Q12 |
| CG-S3, CG-A4: label to group, centred | 15 px; centred | 16 px; centred | Matched |
| CG-B1: the group's edge | 1 px `border`, #D9D8D5 (1.33:1) | 1 DIP `input`, raised to 3:1 by Oxygen 0018 and 0023: #8C8B89 (3.23:1) | **Better, for the owner:** a control's edge at 3:1 (WCAG 1.4.11; mbi-design's axis 3). Drawn beside v26's on the stage-6 page |
| CG-B1: the corner | 8 → 12 px | 6 DIP → 9 px | G19, held with Q12, which asks whether Oxygen gains radius tokens |
| CG-S4, CG-A5: the choices | padding 12; group 42 high, 173 wide | padding 8; 42 high, 132 wide | **Match:** A's padding 12 DIP |
| CG-A5: words centred | 20 and 20 px from P1's ends | 12 and 15: the words are centred on a box that holds the group's edge | **Match:** the first and last choices centre their words on their fill |
| CG-T2: the choices' words | 12.5 px, cap 13 | 12 DIP, cap 13 | Matched (±1) |
| CG-C3, CG-C4, CG-X7, CG-B2 | rest `--fg2`; chosen #141413 with #FAF9F5, inside the group's edge | the same, rest in `mutedForeground` | Matched; the rest colour is G1 |
| CG-09, CG-A1: the line's place | mock A: under the row, from the content's left, as every block | from the choices' left | **Match:** it starts, and wraps, at the label's left |
| CG-09: the line's look | v26's sub line: 12.5 px, `--fg2` | 14 DIP; values by #1377 Q1 A | **Match:** 12.5 DIP. Values keep Q1 A, the owner's |
| CG-09: the line's words | mock A: «P1 · Ø1,200 · cover 75 mm · cage 18,000 mm · 24 piles» | «P1 · Ø1200 mm · cover 75 mm ↓ · cage length 18000 mm · 2 piles · mass per pile 1728.3 kg» | **Match** «Ø1200» and «cage 18000 mm». The separators are #1395. «↓» is #1377 Q1 A, the mass #1378 Q2 A, both the owner's. The count is the workbook's |
| CG-01, CG-02: the title | v26 «Cage · P1 Ø1200»; mock A has no type | «Cage» | As mock A. The title row is the shell's (ruling 4) |

B and C are not measured. They are the owner's alternatives to v26's group, and choosing one is the owner judging it better (-7970010243). The stage-6 page sets each of them beside v26.

### Next step

1. Tests first, at the mock:
   - a part wider than the line wraps at the least page, and every piece shows whole;
   - the line starts at the label's left, on every line it takes;
   - the label and the line are 12.5 DIP, and A's choices take padding 12;
   - the first and last choices centre their words on their fill;
   - the words «Ø1200» and «cage 18000 mm»;
   - the nothing-drawn line when the read fails, if the rig reaches it.
2. The change in `ChoiceRow.cs` and `RebarXContent.cs`; then break it and watch the tests fail.
3. Everything again: the row's tests, every RebarX window test, the repeated runs and all the pictures.
4. The page: an "Against concept v26" section, with v26 and each look side by side at both sizes and the table above; the decisions above.
5. Round 8, with two new reviewers.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
