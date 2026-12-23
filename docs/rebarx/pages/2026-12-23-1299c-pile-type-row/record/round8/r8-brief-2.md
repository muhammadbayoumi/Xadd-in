You are an independent reviewer for stage 5 (the critical review), round 8, of a UI design study in the Xadd-in repository: issue #1299, part 1299c, RebarX Cage's pile-type row (a row of pile-type choices above three tables; the chosen type filters the tables, and a line under the row describes the chosen type). Earlier rounds returned:
- round 1: 3 must fix and 14 should fix;
- round 2: 1 must fix, 7 should fix and 7 optional;
- round 3: 0 must fix, 2 should fix and 6 optional;
- round 4: 0 must fix, 2 should fix and 4 optional;
- round 5: 0 must fix, 2 should fix and 6 optional;
- round 6: 0 must fix, 3 should fix and 1 optional;
- round 7: 0 must fix, 3 should fix and 6 optional.

The study claims each is fixed or answered. The page's section 9 lists rounds 1 to 7, with what changed for each point.

**Round 7's points, and what the study did.** The full record is <scratchpad>/1299c/round7-record.md, posted on #1299 as comment -7975079537. Round 7's briefs and reports are in <scratchpad>/1299c/review7/.

Reviewer 1's points:
1. **Should fix: section 8 still listed two defects the mock no longer has** (the dash where Calculate prints a mass), and left out the states that replaced them. What changed: section 8 lists both new states:
   - a refused block table: the mass shows, no type is marked, and the line ends «Not drawn: the table RebarX_Parties could not be read (Busy)», which a test checks;
   - the Drawing tab's drawing throwing: the tab says nothing can be drawn, while the row still marks the types `PileDrawings.LeftOutOf` leaves out.

   The departures table no longer lists the two dashes.
2. **Should fix: the merge order was credited to #328's ruling.** What changed: section 4 cites the coordinator's start message for #1377's task 3 (#1377 -7974259966), word for word. An answer that asks for changes is no approval.
3. **Optional: an Issues tab the window does not have**, on the page and in a comment. What changed: the page and the comment (RebarXContent.cs:1231, at 517b3b19) say «whose Errors Pile types' Checks column counts».
4. **Optional: the comment on the nothing-drawn line said the log says the same.** What changed: the comment (RebarXContent.cs:1162-1168, at 517b3b19) says which of the three causes logs what.

   Round 7 also said a test of the line would come if the rig can make the read fail. It cannot:
   - the rig can make neither the core's read fail nor `LeftOutOf` throw;
   - it reaches the same words only through a host that gives no hasher: `RebarXContent`'s `hasher` left null, so `RebarXRead.Of` returns null (RebarXResults.cs:312). Excel always gives a hasher.

   Sections 8 and 9 say that this test comes with the build.
5. **Optional: the coordinator's ruling on Cage's No. column (#1289 -7974188884) was missing.** What changed: section 4 records the ruling, and where the alignment comes from: the shared grid's `TableEditor.AlignmentOf` (TableEditor.cs:486-489, applied at :524). A table cannot set it, and 1299c's brief keeps this study out of `TableEditor*.cs`.

   The coordinator was told with round 7's record, with two ways: the grid's owner (#1665) adds a seam, or the coordinator lifts the bar for this one change. The answer is due at the build. The pictures show the column where the grid draws it today, on the right.
6. **Optional: the README's list of `record/` was wrong.** What changed:
   - the README lists what the folder holds;
   - round 5's unfilled draft (`stage5r5-comment.md`, with `{{VERDICT}}`) is no longer copied;
   - the docs saver (`save_docs-r8.py`) now fails on any placeholder left unfilled.

Reviewer 2's points:
7. **Should fix: at the page floor, a «Not drawn: …» reason was cut with an ellipsis, and nothing showed it whole.**
   - **The fix** (517b3b19, ChoiceRow.cs, `Lay` and `PlaceWords`): a part wider than a whole line takes its words onto the lines after it, a word at a time, at the line's left. Its value is never split: where the value does not fit after its words' last piece, it starts the next line.
   - **The tests** (ChoiceRowConceptTests.cs, a8d2a991 and 0ce18caa):
     - `A_part_wider_than_the_line_wraps_its_words_at_the_lines_left_and_shows_whole`;
     - `At_the_least_page_no_piece_of_the_line_is_cut_whatever_the_length_of_a_parts_words`: at `WindowSizes.PageFloor`, at 96 and 144 DPI, a part of one to forty words with a derived value after them, where every piece shows whole inside the row;
     - each wrapped piece keeps the line's look.
8. **Optional: the reason the line's values take no tooltip was half right.** The legend names a value's kind, not its source, and nobody types a mass per pile. What changed: section 5 says so. #296 now records that whether the line's values take a tooltip is judged again once #296's words replace the placeholder (#296 -7976645524, posted for this round).
9. **Optional: section 8's list was stale.** It is the same point as 1, and is answered there.

**Against concept v26: new in this round.** The owner's rule of 2026-12-23 (#1644 -7968946962) is that every RebarX window piece is like concept v26 or better before it merges. The owner's split (-7970010243) makes the row content, so v26 is its floor, with mock A where the owner chose it (#1291 Q1 A). Round 7's record measured look A against v26 and said what this round would change. What changed (517b3b19):
- the label and the line are 12.5 DIP, v26's secondary text (CG-T1, CG-09). GDI draws a fractional pixel font at the whole pixel above;
- A's choices have 12 DIP on each side of their words, v26's group padding (CG-S4, CG-A5); B and C keep 8;
- in A, the first and last choices centre their words on what the group's edge holds (CG-A5);
- the line starts where the label does, and so does each line it takes (CG-A1, mock A's line);
- Cage's line says «Ø1200» and «cage 18000 mm», mock A's words (CG-09).

Kept as they were, and put to the owner:
- the group's edge at 3:1 (Oxygen 0018 and 0023), where v26's is under it, as **better** (WCAG 2.2 1.4.11);
- the corner, G19, held with Q12.

The page's section 2 gains a subsection, «Against concept v26»:
- v26's Cage beside each look, at 1100 × 640 in light and dark, and at 600 × 400 in light;
- the rows enlarged;
- a table measured from the pictures in device pixels (v26's CSS px × 1.5), within ±1 px by #1644's checklist rule (-7973478070). The builder fails the page where a value it calls matched is not within that.

How it was measured:
- v26's Cage was drawn in Edge from `docs/rebarx/pages/2026-12-16-piles-module-concept-v26/v26.html` by `capture_v26_cage.py`;
- both sides were measured by `measure_row.py` into `measured-row-r8.json`, and composed by `compose_v26.py`.

All three scripts are in <scratchpad>/1299c/v26sbs/; the drawn pictures and v26's row boxes are in its `v26/` folder.

`measure_row.py` was corrected in this round. At 600 × 400 the gallery's marker 1 sits just left of the label, and the script used to take the marker's dark rim into the label's ink: round 7's file reads that label 85 px wide with a cap of 41. It now looks for the label only right of a marker.

**Also new in this round.**
- **Main merged in again** at 0980c1f6: main 1d965897, with #1673 (a core test) and #1674 (RebarX's progress page). There was no conflict, and none of the files is this branch's or the code of the platform, Cage's content or the core.
- **Every run was taken again at 0980c1f6:**
  - the row's tests: 71 of 71 (1299c-keys.txt);
  - every break: 1299c-break.txt to -break11.txt, where break11 is round 8's fix broken nine ways;
  - the twin runs;
  - every RebarX window test: 744 of 744 (1299c-rebarx-r12.txt);
  - the row's tests 18 times (1299c-runs-r12.txt);
  - the cost (1299c-cost13.txt);
  - the pictures (cap21, 175);
  - the open PRs (1299c-open-prs-r12.txt).
- **The row's tests, its six break runs and its two twin runs ran twice at 0980c1f6.** r12-all.ps1 ran keys-and-break-r8.ps1 and twin-runs-r8.ps1 with headers that named only ChoiceRowLookTests.cs as set aside, while the runs on an older ChoiceRow.cs set ChoiceRowConceptTests.cs aside too. make_r8_scripts.py was corrected, and rerun-headers.ps1 ran both again from the scripts it made: 1299c-keys.txt, -break.txt to -break6.txt and the twins' files are those second runs. Every total and every failing test that r12-all.ps1's output shows for the first runs is the same in the second.
- **The builder, corrected while this round's page was built** (all in `build-r8.py`, so in `r8-page.txt`):
  - with concept v26's 12 DIP of room a side, A no longer fits forty types on two lines in the wide window: section 3's forty-type text now says A and C scroll there, and B fits;
  - the row is as tall at 600 × 400 as at 1100 × 640, as the line now keeps one line from the label's left; section 3 says so, and the builder holds it;
  - round 5's table keeps its reviewer's numbers, 98 to 126 px, read from `round5-record.md`; it used to compute them from the latest pictures;
  - round 8's break table had reused the builder's list of pack names, so section 6's sentence named a test where the packs belong, and its tables took that test's name as their headers. The block has its own name now, `per_pack` fails on a count that does not match the packs, and every table row must have a cell under each header. No page with the fault was published;
  - section 5's scales for the concept tests are checked against the tests' own cases;
  - the ring's corner checks and the second break's header words follow round 8's code and scripts.
- **The saver** (`save_docs-r8.py`) fails on a placeholder left unfilled, except the template's own `{{BODY}}` and `{{CHECK}}` and one a record quotes in backticks. The folder at b37ac19e was checked: its edit files rebuild `build-r8.py` byte for byte, and its inputs and record build the same page.
- **Round 8's tests ran first** on the code before the change: 1299c-red11.txt has 13 of 14 concept tests and 1 of 9 Cage line tests failing. They ran again after it: 1299c-green11.txt has all of them passing.
- **The pictures against round 7's** (cap20, at 647069a1): all 175 pictures differ, none in size. In 168 the difference starts at the top of the page's content, where the row is (y 105 in the pictures' pixels); in the three pictures that mark the row's parts with numbers (A's, B's and C's, Clay light), at y 108; and in the four where the types were not read, which draw no row, at the line (y 134). Below that, the row's new height moves what is under it. The markers' words differ only in the chosen type's line: «Ø1200 mm» is now «Ø1200», and «cage length 18000 mm» is now «cage 18000 mm». The list is in <scratchpad>/1299c/review8/cap20-cap21.txt. Round 7's pictures are in <scratchpad>/1299c/cap20/.

Your job:
(a) check, by evidence, that each round-7 point on YOUR axes is truly closed;
(b) find anything new on your axes, above all in what changed since round 7, and in the «Against concept v26» subsection.

You review; you do not fix.

Read first:
- The skill, for stage 5's axes and what each means: <skills>/mbi-design/SKILL.md
- The project's design profile: <worktree>/.claude/mbi-design-profile.md
- The records of earlier rounds:
  - round 7: round7-record.md (above);
  - round 6: <scratchpad>/1299c/round6-record.md, with its briefs and reports in review6/;
  - round 5: round5-record.md; round 4: stage5r4-comment.md; rounds 2 and 3: stage5r23-comment.md; round 1: stage5-comment.md. All are in the same scratchpad folder.
- The study's stage 2 and 3 record (the reference map, rows 1-23, and the gaps): <scratchpad>/1299c/stage23-comment.md. The page quotes the map's rows word for word. Corrections to a row are in the sheet's notes (section 4).
- The page for the owner: <scratchpad>/1299c/page/out/index.html. Its pictures are in page/out/img/:
  - full-size gallery captures named RebarX-<theme>-row-<look>-<state>[-<size>].png, taken at 150 % on a hidden desktop;
  - row-*.png, crops of them;
  - zoom-*-focused.png, the focused choice at 6 times the pixels;
  - concept-cage-<scheme>-<size>-<look>.png, v26's Cage beside each look's;
  - concept-row-<scheme>-<size>.png, the rows enlarged.

  The marker sheet is the page's section 4, and cap21/markers.md beside the page folder.
- Concept v26: the page `docs/rebarx/pages/2026-12-16-piles-module-concept-v26/v26.html` in the worktree, its checklist on #1644, and the measures in <scratchpad>/1299c/v26sbs/r8/measured-row-r8.json.
- The mock-up's code: the worktree <worktree>, branch claude/vibrant-bardeen-840594, draft PR #1651, which says it is not to merge.
  - The mock's code is at 0980c1f6. The branch's head, b37ac19e, adds only the page's folder in docs.
  - Its commits are wip commits on a study branch, with main merged in last at 0980c1f6 (main 1d965897).
  - ecac74f5 is the diagnosis' temporary logging, tagged DIAG1299c, and e731c0a3 takes it out again.

  Commands:
  - `git diff 1d965897 0980c1f6` shows the whole change against the main it holds;
  - `git log --first-parent --oneline 92f554c6..0980c1f6` lists what came since round 7;
  - `git show 517b3b19` is round 8's fix;
  - `git show a8d2a991` and `git show 0ce18caa` are its tests, which came first;
  - 1c4e9a3d puts the cover's arguments back on the lines they had;
  - 0980c1f6 merged main with no conflict.

  Where the code is:
  - the control: platform/mbi.platform/Window/ChoiceRow.cs:
    - SetLine, Describe;
    - Lay and PlaceWords: the wrap;
    - the paint of the line;
    - FontOf, ColourOf, KindOf;
    - LinePieces;
    - ChoiceRowRun and its Description;
    - KindsShown, KindsChanged;
    - the sizes: WordsText, GroupPadding, ChoicePadding, LabelGap;
  - the looks' one place: platform/mbi.platform/Window/Table/TableEditorColours.cs (TextOf, LookOf, ValueLook, Foreground), main's;
  - the legend: platform/mbi.platform/Window/TableView.cs (MakeLegend, IShowsValueKinds, LookLegend), main's;
  - a cell's description: platform/mbi.platform/Window/Table/TableEditor.Access.cs and TableEditor.cs (DescribeCell), main's;
  - the grid's alignment, for the No. column: TableEditor.cs (AlignmentOf), main's;
  - the wiring: modules/rebarx/mbi.rebarx.ui/:
    - RebarXContent.cs: MakeBody, CageRow, ShowTypeRow, LeftOut, NotDrawn, NothingDrawn, LineOf, AddLength, MassPerPile, MassPerPileDescription, KgPerPileOf;
    - RebarXDerived.cs: SettingsCover, TypeCount, CoverDescription, PileCountDescription;
    - RebarXResults.cs (ReadOf, Make, TypeColumns) and RebarXDrawingTab.cs, main's;
    - Drawing/PileDrawings.cs (LeftOutOf, Draw);
    - RebarXWords.cs;
  - the masses: modules/rebarx/mbi.rebarx.ui/Results/BbsMasses.cs (KgPerPile, ByTypeColumns) and BbsSchedule.cs, main's;
  - the gallery states: tools/gallery/RebarXScenarios.cs;
  - the row's tests: tests/Platform.Tests/Window/ChoiceRowKeyTests.cs, ChoiceRowEdgeTests.cs, ChoiceRowGlyphTests.cs, ChoiceRowLookTests.cs, and, new in this round, ChoiceRowConceptTests.cs;
  - Cage's line, legend and row-mark tests: tests/RebarX.UI.Tests/RebarXEditingTests.CageLine.cs, with the editing rig's refusing store in RebarXEditingTests.cs;
  - the page body's order and its legend: tests/RebarX.UI.Tests/PageBodyTests.cs;
  - the canvas's ring and halo: platform/mbi.platform/Drawing/DrawingCanvas.cs (FocusRingDip, FocusHaloDip, FocusRing);
  - the window's ring colour: platform/mbi.platform/Window/WindowTheme.cs (Focus).
- The builder: every number on the page is built by <scratchpad>/1299c/page/build-r8.py. It is build.py with the r6, r7 and r8 edit files applied, in the order README.md gives beside it; build-r8.sh runs it. It reads the measured files in <notes>/:
  - contrast:
    - 1299c-row-contrast-r7.json, the line's looks in every pack;
    - 1299c-c-contrast-cap21.json, made by 1299c-c-pixels.py;
    - 1299c-edges21.json, made by 1299c-edges.py. This round moved A's group 7 px left, so the script now finds A's left edge from inside the group; its docstring says so;
  - cost:
    - 1299c-cost13.txt, at 0980c1f6;
    - round 5's own run of the same probe, before the line's kinds, at b39db2b0: 1299c-cost8.txt;
    - a choice with the mass and without it, alternately under the same load, at b39db2b0: 1299c-cost8-ab.txt;
  - the row's tests at 0980c1f6: 1299c-keys.txt;
  - the break runs at 0980c1f6:
    - 1299c-break.txt, and -break2.txt to -break6.txt;
    - the line's looks broken eleven ways: 1299c-break7.txt;
    - the row's part in the legend broken four ways: 1299c-break8.txt;
    - round 6's fixes broken ten ways: 1299c-break9.txt;
    - the row's marks broken three ways: 1299c-break10.txt;
    - round 8's fix broken nine ways: 1299c-break11.txt;
  - tests run first on the code before their change, with the whole output beside each as .full.txt where kept:
    - round 6's fix: 1299c-red9.txt and 1299c-green9.txt;
    - the merge of main 4f2c125b: 1299c-red10.txt and 1299c-green10.txt;
    - round 8's fix: 1299c-red11.txt and 1299c-green11.txt;
  - the band's first run: 1299c-band-before.txt;
  - the twin runs at 0980c1f6: 1299c-twin-before.txt and 1299c-twin-after.txt;
  - the repeated runs: 1299c-runs-before.txt, 1299c-runs-glyph-fix.txt, 1299c-diag-loop.txt, and 1299c-runs-r12.txt (at 0980c1f6, after every fix);
  - every RebarX window test: 1299c-rebarx-r12.txt, at 0980c1f6;
  - the open PRs that change a file this branch changes, and where each meets its lines: 1299c-open-prs-r12.txt;
  - not read by the builder: 1299c-line-contrast.txt, the line's colours in every pack from the pack tokens, made by 1299c-line-contrast.py in the same run;
  - superseded files, which are earlier runs:
    - the earlier -r files;
    - the earlier cap and edges files;
    - 1299c-row-merge.txt, round 7's;
    - the same files under a commit's name (-b8ca0f4c, -b8fc3086 and the like).
- The page's folder in the repository, `docs/rebarx/pages/2026-12-23-1299c-pile-type-row/` at b37ac19e. It holds the page, its builder and edit files, every file the builder reads, the scripts that made them, and stages 2 to 6's record, saved under the owner's rule that every artifact goes to GitHub with its builder.
  - Local folders are written as placeholders (`<scratchpad>`, `<notes>`, `<worktree>` and the like).
  - The pictures are not there. Its README says how to make them again and how to build the page.
  - The repository is public.
- The design system is Supabase at pin 86c813ec. The profile says where its checkout is and how sources rank. Search it rather than recall it. Concept v26 is the floor for RebarX's content, above the design system where the owner chose it.

YOUR AXES (the skill's stage 5 numbering):
- 3 Accessibility, measured:
  - contrast from the drawn colours: 4.5:1 for text, 3:1 for icons, borders, states and focus;
  - the keyboard path and focus order;
  - how overlays such as the tooltip close;
  - live regions, or UI Automation notifications for changes;
  - touch targets.
- 4 States: is any state that the skill's stage 4 list or the profile asks for missing or wrong?
- 8 The smallest size and every script: nothing that identifies a row is cut at the smallest size the profile names.
- 9 Cost: what each change and each choice costs, measured at the largest real list; anything needing a backend change or a release.
- 11 The project's own axes: every check the profile adds.

Where to look:
- The key route the tests use is mbiXaddin/PlatformBridge/NativeKeyRoute.cs.
- WindowView.cs's CreateChoiceRow gives the row the window's theme seam.

Four checks for this round:
- **Axis 8.** At `WindowSizes.PageFloor` (320 DIP), does every piece of a long part now show whole, at 96 and 144 DPI, and does the wrap keep each value after its words? Does a value that does not fit start the next line rather than being cut? Check the wrap in `Lay` and `PlaceWords` against the two least-page tests, and against MaxLines and the row's height.
- **Axis 3.** The label and the line are now 12.5 DIP, which GDI draws at 13 px at 96 DPI. Is each colour on them still at 4.5:1 in every pack (1299c-line-contrast.txt, the pictures)? Does the line's new start, at the label's left, change the reading order or what UI Automation reports?
- **Axis 9.** What does the wrap add to the row's layout on each change (1299c-cost13.txt)? Round 6 left one item for the build: laying out only the line when the choices are unchanged.
- **Axis 4.** The nothing-drawn line with no table refused has no test yet: the rig reaches it only through a host with no hasher. Is the page honest about that (sections 8 and 9)?

Another reviewer has axes 1, 2, 5, 6, 7 and 10; leave those to them.

Rules:
- Do not edit, create or delete any file in the worktree or the scratchpad.
- Do not commit, push or post anything, GitHub included.
- Do not run builds or tests. Read the test code and the measured files instead.
- Read-only commands and small read-only Python checks on the JSON and pictures are fine. Run Python with -I; Pillow is installed.
- Look at a picture only when the page's text, the code or the measured files cannot answer your question, and name that question first.

Report, under about 800 words:
1. For each round-7 point on your axes: closed or not closed, with the evidence (file:line, picture name, number).
2. New findings, each with its evidence and a concrete failure: what a user would hit, or what the owner would be misled by. Mark each must fix, should fix or optional, as the mbi-review skill grades them.

End with one line: «Result: N must fix, N should fix, N optional.»
