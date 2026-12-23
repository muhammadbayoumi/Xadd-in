You are an independent reviewer for stage 5 (the critical review), round 7, of a UI design study in the Xadd-in repository: issue #1299, part 1299c, RebarX Cage's pile-type row (a row of pile-type choices above three tables; the chosen type filters the tables, and a line under the row describes the chosen type). Earlier rounds returned:
- round 1: 3 must fix and 14 should fix;
- round 2: 1 must fix, 7 should fix and 7 optional;
- round 3: 0 must fix, 2 should fix and 6 optional;
- round 4: 0 must fix, 2 should fix and 4 optional;
- round 5: 0 must fix, 2 should fix and 6 optional;
- round 6: 0 must fix, 3 should fix and 1 optional.

The study claims each is fixed or answered. The page's section 9 lists rounds 1 to 6, with what changed for each point.

Round 6's points, and what the study did. The full record is <scratchpad>/1299c/round6-record.md, posted on #1299 as comment -7970645622. The owner's answer Q1 A on #1377 (-7954919905), which the line's looks follow, is kept word for word in <notes>/1299c-1377-q1a.md.

(1) Should fix (reviewer 1): a typed value on the line took the line's `muted-foreground`, the colour of «Derived», while Q1 A says "typed: upright, in `foreground`" and the legend draws «Typed» in foreground right above it. What changed, at b8fc3086:
- a typed value keeps the grid's colour, `TableEditorColours.Foreground`, as a typed cell and the legend's «Typed» do;
- the words and separators around the values are no value: they keep the line's colour, upright, as words of no kind (the mark, the separators, «Not drawn» and its reason);
- the dash, where Calculate prints no Mass per pile, is no value either, so it is words now, muted, as Supabase draws its dash;
- section 6 measures a typed value on the line in every pack (`row_contrast_r7.py`, 1299c-row-contrast-r7.json).

(2) Should fix (reviewer 1): following the docs folder's README did not rebuild the page. What changed: `build-r7.sh` runs from its own folder and reads three folders, each an environment variable whose default is the docs folder's layout (`IN`, `REC`, `W`); the README says what each holds, and that `review.md` is the round's record.

(3) Should fix (reviewer 2): a screen reader heard none of the line's kinds, while a cell says where its italic value comes from (`TableEditor.DescribeCell`). What changed, at b8fc3086:
- a part of the line carries what its value's cell says of it (`ChoiceRowRun.Description`), said after the value and a comma, as a cell says it;
- Cage's line gives a blank Cover and a counted Pile count the words their fallbacks give their cells, from one place (`RebarXDerived.CoverDescription`, `PileCountDescription`), and its Mass per pile the words Pile types' Mass per pile column gives it (`RebarXResults.TypeColumns`, main's since #1654). All three are #296's placeholder until #296's words come;
- a typed value and the dash say nothing more;
- sections 5 and 8 say what is heard. The line's values take no tooltip; round 6 left that for round 7 to judge.

(4) Optional (reviewer 2): a new line laid out the whole row again, and section 7's change column left the row's own update out. What changed: section 7 times the row's whole update on a change and its own share (1299c-cost12.txt). Laying out only the line when the choices are unchanged is left to the build, under the build's gate.

Round 6 also asked for #1607 and #1597 to be measured again. Both were taken back from main and landed again, as #1654 and #1668, and both are merged into this branch now (below).

**New since round 6.** These are the changes to review most closely.
- **Main's one read of the tables (#1654), merged at 720a4580.** #1654 relands #1607 (#1378's part 2). The content, its result columns and the Drawing tab now share one read of the tables for each change (`RebarXRead.Of`, `RebarXResults.ReadOf`). In it, a block table the reading refuses no longer counts as read (#1598). This study's own second read went in the merge, as round 6's page said it would at the build:
  - `RebarXDrawingTab.cs` and `Results/BbsSchedule.cs` are main's, taken whole;
  - the row's left-out list is worked out from the content's one read, once for each read, with no scene drawn (`PileDrawings.LeftOutOf`, the list `Draw` gives the tab). While the Drawing tab is open it is worked out once more, as main's tab keeps its drawings to itself;
  - the line's mass is read where Pile types' Mass per pile column reads it, from the same read (`RebarXRead.IsWritten`, `BbsMasses.KgPerPile`).

  The test at 7dc2fa55 (the line's mass while RebarX_Parties is refused) failed before the merge and passes after it (1299c-red10.txt, 1299c-green10.txt). Section 4 says how round 6's two dash cases go with the merge. #1654 also puts its result columns, derived and italic, in Cage's three zone tables, which every picture now shows. Judge whether the row's marks and the line read what the Drawing tab and Pile types' column read, and whether the page says it honestly.
- **The row's marks, tested.** Before 36399af4 no test read the marks the row puts on a type the Drawing tab leaves out; the one test of them said that no type is marked while nothing is drawn. Its test:
  - gives P2's spiral no bar size, so the Drawing tab leaves P2 out with an Error and draws P1;
  - checks that the row marks P2 «Not drawn (Error)» and P1 with nothing, and that P2's line ends with the same words;
  - types a size into P2's spiral with the page left open, and checks that the mark comes off.

  The wiring was broken three ways at e0dae5d1, one line each (1299c-break10.txt): two breaks turn the row-mark test red, the third the refused-table test.
- **Main merged in twice more.**
  - 699381c1 at e0dae5d1, with no conflict: #1597, which main took back and merged again as #1668, and the pages #1662 and #1671.
  - 2cbdb4b7 at 647069a1: #1626, BS 8666's rounding. Settings gains «Round as the code says», ticked in a new project and read as ticked when blank; while it is ticked, cut lengths go up to 25 mm and dimensions to 5 mm. The 175 pictures at 647069a1 are the same, pixel for pixel, as those at e0dae5d1 (1299c-cap19-cap20.txt). One conflict, in the gallery's helper `OpenTakingData` (tools/gallery/RebarXScenarios.cs), where both sides were kept. #1626 changes none of the files this branch changes in the platform or in RebarX's module, none of the row's tests and none of the files the page reads; the builder checks this with git. It does change the platform's record (a TRUE or FALSE column drawn as a check box), the core's rounding, and tests and the gallery that this branch changes too.

  The pictures are taken at 647069a1. The row's tests, its breaks, the twins, the 18 runs and the cost are from e0dae5d1. Every RebarX window test and the row's own tests ran again at 647069a1. Judge whether that split is sound, and whether the page says it honestly.
- **The cost**, section 7, at e0dae5d1 (1299c-cost12.txt): a choice and each of its parts; on a change, the content's one read, the row's left-out list, every drawing and the line's mass each alone, then the row's whole update and its own share. Judge whether the page reports this honestly, and whether any of it is a cost this study should fix.
- **Other work on the same files**, section 4's last item, from 1299c-open-prs-r11.txt (made by page/open_prs.py at 647069a1, whose header says how it measures): #1599 and #1665, both drafts. The measure marks one file where #1599's own change conflicts with the main this branch holds, 2cbdb4b7: the gallery's RebarXScenarios.cs, in its using lines, where #1626 adds a using. That conflict is #1599's with main, not with this branch; the builder lays #1599 on 2cbdb4b7 again with `git merge-tree` and checks where it is before the page says it. GitHub's main had moved on to 1d965897 by then (#1674, a page; #1673, a core test), which the builder checks change pages and tests alone and merge into this branch with no conflict. #1665 (#1377's task 3, the window's grid) changes the grid Cage's tables are drawn with. #328's ruling (-7970533460): if this study's stage 6 is approved before #1665 reaches its gate, #1665 yields, and it merges main after this study merges. Judge whether the page says it honestly.

**Also new: every run was taken again.**
- At e0dae5d1: the row's tests (57, 1299c-keys.txt), every break (1299c-break.txt to -break10.txt), the twin runs, every RebarX window test (728 of 728, 1299c-rebarx-r9.txt), the row's tests 18 times (1299c-runs-r9.txt) and the cost (1299c-cost12.txt).
- At 647069a1: every RebarX window test (744 of 744, 1299c-rebarx-r10.txt), the row's own tests (57 of 57, 1299c-row-merge.txt), the pictures (cap20, 175), and the open PRs (1299c-open-prs-r11.txt).
- The pictures against earlier ones (cap_compare.py, beside the page's tools): against e0dae5d1's (cap19), none of the 175 differs (1299c-cap19-cap20.txt). Against round 6's (cap17, at b8ca0f4c), all 175 differ, each from the row down through the tables: round 6's fix draws the line's typed values in foreground, and #1654 adds its result columns to Cage's three zone tables. <scratchpad>/1299c/review7/cap17-cap20.txt lists the first boxes; round 6's pictures are in <scratchpad>/1299c/cap17/.

Your job:
(a) check, by evidence, that each round-6 point on YOUR axes is truly closed;
(b) find anything new on your axes, above all in what changed since round 6.

You review; you do not fix.

Read first:
- The skill, for stage 5's axes and what each means: <skills>/mbi-design/SKILL.md
- The project's design profile: <worktree>/.claude/mbi-design-profile.md
- The records of earlier rounds:
  - round 6: round6-record.md (above), with its briefs and reports in <scratchpad>/1299c/review6/;
  - round 5: <scratchpad>/1299c/round5-record.md;
  - round 4: <scratchpad>/1299c/stage5r4-comment.md;
  - rounds 2 and 3: <scratchpad>/1299c/stage5r23-comment.md;
  - round 1: <scratchpad>/1299c/stage5-comment.md
- The study's stage 2 and 3 record (the reference map, rows 1-23, and the gaps): <scratchpad>/1299c/stage23-comment.md. The page quotes the map's rows word for word. Corrections to a row are in the sheet's notes (section 4).
- The page for the owner: <scratchpad>/1299c/page/out/index.html. Its pictures are in page/out/img/:
  - full-size gallery captures named RebarX-<theme>-row-<look>-<state>[-<size>].png, taken at 150 % on a hidden desktop;
  - row-*.png, crops of them;
  - zoom-*-focused.png, the focused choice at 6 times the pixels.

  The marker sheet is the page's section 4, and cap20/markers.md beside the page folder.
- The mock-up's code: the worktree <worktree>, branch claude/vibrant-bardeen-840594. The mock's code is at 647069a1; the branch's head, 92f554c6, adds only the page's folder in docs (below). Its draft PR is #1651, which says it is not to merge. Its commits are wip commits on a study branch, with main merged in last at 647069a1 (main 2cbdb4b7). ecac74f5 is the diagnosis' temporary logging, tagged DIAG1299c, and e731c0a3 takes it out again.
  - `git diff 2cbdb4b7 647069a1` shows the whole change against the main it holds.
  - `git log --first-parent --oneline b8ca0f4c..647069a1` lists what came since round 6. `git show b8fc3086` is round 6's fix; `git show 7dc2fa55` and `git show 36399af4` are the two tests that came after it; `git show --cc 720a4580` shows how #1654's merge was resolved; e0dae5d1 merged with no conflict; `git show --cc 647069a1` shows the gallery helper's conflict, resolved.

  Where the code is:
  - the control: platform/mbi.platform/Window/ChoiceRow.cs (SetLine, Describe, Lay, the paint of the line; FontOf, ColourOf, KindOf; ChoiceRowRun and its Description; KindsShown, KindsChanged);
  - the looks' one place: platform/mbi.platform/Window/Table/TableEditorColours.cs (TextOf, LookOf, ValueLook, Foreground), main's;
  - the legend: platform/mbi.platform/Window/TableView.cs (MakeLegend, IShowsValueKinds, LookLegend), main's;
  - a cell's description: platform/mbi.platform/Window/Table/TableEditor.Access.cs and TableEditor.cs (DescribeCell), main's;
  - the wiring: modules/rebarx/mbi.rebarx.ui/RebarXContent.cs (MakeBody, CageRow, ShowTypeRow, LeftOut, NotDrawn, NothingDrawn, LineOf, MassPerPile, MassPerPileDescription, KgPerPileOf); RebarXDerived.cs (SettingsCover, TypeCount, CoverDescription, PileCountDescription); RebarXResults.cs (ReadOf, TypeColumns) and RebarXDrawingTab.cs, main's; Drawing/PileDrawings.cs (LeftOutOf, Draw); RebarXWords.cs;
  - the masses: modules/rebarx/mbi.rebarx.ui/Results/BbsMasses.cs (KgPerPile, ByTypeColumns) and BbsSchedule.cs, main's;
  - the gallery states: tools/gallery/RebarXScenarios.cs;
  - the row's tests: tests/Platform.Tests/Window/ChoiceRowKeyTests.cs, ChoiceRowEdgeTests.cs, ChoiceRowGlyphTests.cs and ChoiceRowLookTests.cs;
  - Cage's line, legend and row-mark tests: tests/RebarX.UI.Tests/RebarXEditingTests.CageLine.cs, with the editing rig's refusing store in RebarXEditingTests.cs; the page body's order and its legend: tests/RebarX.UI.Tests/PageBodyTests.cs;
  - the canvas's ring and halo: platform/mbi.platform/Drawing/DrawingCanvas.cs (FocusRingDip, FocusHaloDip, FocusRing);
  - the window's ring colour: platform/mbi.platform/Window/WindowTheme.cs (Focus).
- The builder: every number on the page is built by <scratchpad>/1299c/page/build-r7.py (build.py with the r6 and r7 edit files applied, in the order README.md gives, beside it; build-r7.sh runs it). It reads the measured files in <notes>/:
  - contrast: 1299c-row-contrast-r7.json (round 6's with a typed value on the line added); 1299c-c-contrast-cap20.json and 1299c-c-pixels.py; 1299c-edges20.json and 1299c-edges.py;
  - cost: 1299c-cost12.txt, at e0dae5d1; round 5's own run of the same probe, before the line's kinds, at b39db2b0: 1299c-cost8.txt; a choice with the mass and without it, alternately under the same load, at b39db2b0: 1299c-cost8-ab.txt;
  - the row's tests at e0dae5d1: 1299c-keys.txt; again at 647069a1: 1299c-row-merge.txt;
  - the break runs at e0dae5d1: 1299c-break.txt, and -break2.txt to -break6.txt; the line's looks broken eleven ways: 1299c-break7.txt; the row's part in the legend broken four ways: 1299c-break8.txt; round 6's fixes broken ten ways: 1299c-break9.txt; the row's marks broken three ways: 1299c-break10.txt;
  - tests run first on the code before their change: round 6's fix, 1299c-red9.txt and 1299c-green9.txt; the merge of main 4f2c125b, 1299c-red10.txt and 1299c-green10.txt (each with its whole output beside it, .full.txt, where kept);
  - the band's first run: 1299c-band-before.txt;
  - the twin runs at e0dae5d1: 1299c-twin-before.txt and 1299c-twin-after.txt;
  - the repeated runs: 1299c-runs-before.txt, 1299c-runs-glyph-fix.txt, 1299c-diag-loop.txt, and 1299c-runs-r9.txt (at e0dae5d1, after every fix);
  - every RebarX window test: 1299c-rebarx-r9.txt at e0dae5d1, and 1299c-rebarx-r10.txt at 647069a1;
  - the open PRs that change a file this branch changes, and where each meets its lines: 1299c-open-prs-r11.txt; the earlier -r files are superseded;
  - the same files under a commit's name (-b8ca0f4c, -b8fc3086 and the like) are earlier runs, superseded.
- The page's folder in the repository, `docs/rebarx/pages/2026-12-23-1299c-pile-type-row/` at 92f554c6: the page, its builder and edit files, every file the builder reads, the scripts that made them, and stages 2 to 6's record, saved under the owner's rule that every artifact goes to GitHub with its builder. Local folders are written as placeholders (`<scratchpad>`, `<notes>`, `<worktree>` and the like); the pictures are not there, and its README says how to make them again and how to build the page. The repository is public.
- The design system is Supabase at pin 86c813ec. The profile says where its checkout is and how sources rank. Search it rather than recall it.

YOUR AXES (the skill's stage 5 numbering): 1 References (is each class true; is anything claimed as S or T really the study's own idea), 2 Values (sizes, colours, radii, type from the shared components and tokens, or typed), 5 Honesty of the data (does every sentence and number on the page exist in what the code and the measured files say; does a state claim a cause it cannot know), 6 The project's rules (no control without its capability, one feature in one place, no silent failure, a plan is not an approval), 7 Words (every string against the writing guide the profile names; counts at 0, 1 and many), 10 Collisions (open PRs, studies and issues on the same files or decision; `gh pr list` / `gh issue list` on muhammadbayoumi/Xadd-in, read-only). On axis 6, also the page's folder in docs at 92f554c6: the repository is public, so no file there may name this machine's Windows user (the name in the paths above), an e-mail address, a screenshot of the owner's, or a client's name; and its README, with build-r7.sh, must be enough to make the page again (round 6's should fix 2): follow them on paper, from a clone, and say where they would fail. Another reviewer has axes 3, 4, 8, 9 and 11; leave those to them.

Rules: do not edit, create or delete any file in the worktree or the scratchpad, do not commit, push or post anything (GitHub included), and do not run builds or tests (read the test code and the measured files instead). Read-only commands and small read-only Python checks on the JSON and pictures are fine (run Python with -I; Pillow is installed). Look at a picture only when the page's text, the code or the measured files cannot answer your question, and name that question first.

Report, under about 800 words:
1. For each round-6 point on your axes: closed or not closed, with the evidence (file:line, picture name, number).
2. New findings, each marked must fix, should fix or optional (as the mbi-review skill grades them), each with its evidence and a concrete failure: what the owner or a user would be misled by or would hit.
End with one line: «Result: N must fix, N should fix, N optional.»
