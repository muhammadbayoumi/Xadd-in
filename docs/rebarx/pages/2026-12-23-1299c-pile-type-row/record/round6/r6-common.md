You are an independent reviewer for stage 5 (the critical review), round 6, of a UI design study in the Xadd-in repository: issue #1299, part 1299c, RebarX Cage's pile-type row (a row of pile-type choices above three tables; the chosen type filters the tables, and a line under the row describes the chosen type). Earlier rounds returned:
- round 1: 3 must fix and 14 should fix;
- round 2: 1 must fix, 7 should fix and 7 optional;
- round 3: 0 must fix, 2 should fix and 6 optional;
- round 4: 0 must fix, 2 should fix and 4 optional;
- round 5: 0 must fix, 2 should fix and 6 optional.

The study claims each is fixed or answered. The page's section 9 lists rounds 1 to 5, with what changed for each point.

Round 5's points, and what the study did. The full record is <scratchpad>/1299c/round5-record.md, posted on #1299 as comment -7965373214.

(1) Should fix: the line's looks clashed with the owner's answer Q1 A on #1377 (-7954919905). The line drew its cover, count and mass in one derived look; Q1 A gives each kind of value its own look: typed upright; derived italic in `muted-foreground`; inherited italic in `tertiary-foreground`, with «↓» after it. Q1 A and its task 2 are kept word for word in <notes>/1299c-1377-q1a.md. What changed:
- #1519 (the tables' value looks, one place for them, `TableEditorColours.LookOf`) and #1562 (the page's legend line; Cage's one From–to column; Pile count's blank derived) both merged into main, and main 33c58b82 was merged into this branch at 583b917e; main 0e05b212, with #1630, at 63d013ef.
- 1a5d3048: `ChoiceRowRun` says each value's kind with #1519's public `FallbackKind`, and `ChoiceRow` takes each kind's look from `LookOf`: its italics, its colour (none for a typed value, which keeps the line's colour), and its mark. The «↓» is measured with its value and drawn after it; the description a screen reader reads gives the value without it.
- Cage's line (`RebarXContent.LineOf`): a blank Cover shows Settings' cover, inherited; a blank Pile count shows the piles that name the type in Piles, derived; the mass per pile is derived; a typed value is upright; the dash has no kind, upright.
- The legend named only its tables' kinds, so Cage's read «Typed · Derived» while the line showed an inherited «↓». Filed as #1596. Its fix, #1630 (another session's), has merged (919c1127): `MakeLegend` also takes a page's other parts (`IShowsValueKinds`) and names the kinds they show. b8ca0f4c makes the row one: `ChoiceRow` reports the kinds its line shows (`KindsShown`) and tells the legend after each line (`KindsChanged`, at the end of `SetLine`), and Cage's `MakeBody` makes the row first and passes it. So Cage's legend reads «Typed · Inherited ↓ · Derived» while the chosen type's Cover is blank, and «Typed · Derived» while it is typed.
- Tests: tests/Platform.Tests/Window/ChoiceRowLookTests.cs (5 tests, 9 cases), and tests/RebarX.UI.Tests/RebarXEditingTests.CageLine.cs (8 tests, 4 of them new, one of them the legend's); PageBodyTests' legend test now expects Cage's legend to name the line's inherited cover. The line's looks broken eleven ways, one line each, at b8ca0f4c, each turned its tests red (1299c-break7.txt); the row's part in the legend broken four ways, each red (1299c-break8.txt).

(2) Should fix: no state showed a typed Pile count that differs from the piles Piles names with the type. The owner's Q1 A answers it: the row keeps the typed count, upright, while its masses use the counted one, and only P-06's warning on the cell says so. The line follows the table. The gallery draws the state (typed-count-differs: P2's count typed 4, Piles names P2 twice), in look A only, and a test pins it.

The six optional points: the page and code say «what Calculate prints, for the tables as they stand»; the page lists the two cases where this mock shows the dash and Calculate prints a mass (a refused RebarX_Parties, RebarX_Revisions or RebarX_References, which is #1598, fixed on #1378's part 2, #1607; and the Drawing tab open with its drawing throwing), each gone at the build; the dash is upright; four slips are corrected; the wrap's heights at 600 × 400 are given in section 3, read from the pictures; section 8's Narrator item names the dash, and section 5 says what is heard of the «↓».

**New since round 5: the line's value looks, and the legend above Cage's first table, which names the line's kinds too.** These are the changes to review most closely.
- **The kinds on the line.** Section 4 has a table of each part of the line, its kind and its look. #1519 gives a typed value no colour of its own: it keeps the colour of what it sits in, which on the line is the line's own `muted-foreground` (map row 15 makes the line a muted description). That is a derived value's colour too, so on the line typed and derived differ by their italics alone. Judge whether that meets Q1 A, and whether the page says it honestly.
- **The legend.** #1562's legend line (`TableView.MakeLegend`, main's code, not this study's) sits above a page's first table. On Cage this row is docked on top, the legend under it, the tables under both (`RebarXContent.MakeBody`, `CageRow`). PageBodyTests checks the order, and that Cage's first zone row still shows at the window's least page, 320 × 315 DIP. Since #1630 (main's code too), `MakeLegend` takes a page's other parts as well, and makes its words again on each part's `KindsChanged`; the row is one (above). Judge whether the row tells the legend what its line shows each time the line changes (a choice, a change of the tables, a Recognize, which makes the body again), and whether the page says it honestly.
- **The P-06 state** in section 3, with Q1 A's sentence quoted.
- **Other work on the same files.** Section 4's last item now names the four open PRs that change a file this branch changes (#1597, #1599, #1607, #1626), and where each meets its lines, from 1299c-open-prs-r8.txt (made by page/open_prs.py, whose header says how it measures); round 5's page named three of them. A fifth, #1605, merged at 22:15Z, after this branch's runs began: main is now ee298ae9, with #1606, #1620 and #1605 after the 0e05b212 this branch holds. Merging that main into this branch conflicts at one place, the Drawing tab's refill, which #1605 splits in two where this study's own read is forgotten (`git merge-tree --write-tree b8ca0f4c ee298ae9`); the page says the build merges main and keeps main's refill, as that read goes at the build. The mock was not merged again: none of the three changes the platform, Cage's content or the core (the builder checks the files with git), and the pictures and runs stay those of b8ca0f4c. Judge whether that is right, and whether the page says it honestly.
- **The cost.** Section 7 times a choice again at b8ca0f4c (1299c-cost10.txt), and each of its two parts alone: the three tables' `TableView.ShowOnly` and the line's `ChoiceRow.SetLine`, which since b8ca0f4c also makes the page's legend line again, as the row tells the legend after each line; and the line again with the legend unhooked from the row, for the legend's share. Against round 5's own run at b39db2b0 (1299c-cost8.txt), a choice's middle time went from 7.1 to 6.0 ms at 3 types, 7.3 to 6.5 ms at 12, 14.8 to 7.2 ms at 40 and 14.9 to 20.4 ms at 100; at 100 types that is above all six of round 5's six alternating runs (10.9 to 17.7 ms). Since round 5, each table's `ShowOnly` binds again and so remakes #1562's legend (main's code; the page cites the lines), and the line gives each value its kind and tells the legend. `SetLine` lays out the whole row, its choices with it, so the line alone grows from 0.6 ms at 3 types to 8.4 ms at 100, and 0.3 and 7.4 ms with the legend unhooked. Judge whether the page reports this honestly, and whether any of it is a cost this study should fix.

**Also new: every run was taken again at b8ca0f4c.** The row's tests (56, 1299c-keys.txt), the six earlier breaks, the twin runs, the line's eleven breaks, the legend's four, every RebarX window test (637 of 637, 1299c-rebarx-r7.txt), the row's tests 18 times (1299c-runs-r7.txt), the cost (1299c-cost10.txt) and the pictures (cap17). Breaks 3 and 4 and the first twin run put ChoiceRow.cs back as at an older commit, so ChoiceRowLookTests.cs was set aside for those three runs: their files' headers say so, and so does the page. Against round 6's first capture at 583b917e (cap16, beside cap17), 159 of the 175 pictures changed, each only in these ways: the legend line names «Inherited ↓» where the line shows an inherited cover (every state but two: in the error state the chosen type, P3, has its cover typed, and in types-not-read no line shows); the line's mass per pile reads 1728.3 kg where it read 1727.7, with main's core changes since 33c58b82 (#1602 and #1582 change PileScheduleBuilder.cs), as the line shows what Calculate prints; and in the filtered-to-nothing state, where the legend line now shows, the tables scroll at 1100 × 640.

Your job:
(a) check, by evidence, that each round-5 point on YOUR axes is truly closed;
(b) find anything new on your axes, above all in what changed since round 5.

You review; you do not fix.

Read first:
- The skill, for stage 5's axes and what each means: <skills>/mbi-design/SKILL.md
- The project's design profile: <worktree>/.claude/mbi-design-profile.md
- The records of earlier rounds:
  - round 5: round5-record.md (above);
  - round 4: <scratchpad>/1299c/stage5r4-comment.md;
  - rounds 2 and 3: <scratchpad>/1299c/stage5r23-comment.md;
  - round 1: <scratchpad>/1299c/stage5-comment.md
- The study's stage 2 and 3 record (the reference map, rows 1-23, and the gaps): <scratchpad>/1299c/stage23-comment.md. The page quotes the map's rows word for word. Corrections to a row are in the sheet's notes (section 4).
- The page for the owner: <scratchpad>/1299c/page/out/index.html. Its pictures are in page/out/img/:
  - full-size gallery captures named RebarX-<theme>-row-<look>-<state>[-<size>].png, taken at 150 % on a hidden desktop;
  - row-*.png, crops of them;
  - zoom-*-focused.png, the focused choice at 6 times the pixels.

  The marker sheet is the page's section 4, and cap17/markers.md beside the page folder.
- The mock-up's code: the worktree <worktree>, branch claude/vibrant-bardeen-840594. The mock's code is at b8ca0f4c; the branch's head, 53106b05, adds only the page's folder in docs (below), and its draft PR is #1651, which says it is not to merge and which GitHub marks as conflicting with main, for the one place above. Its commits are wip commits on a study branch, with main merged in last at 63d013ef (main 0e05b212). ecac74f5 is the diagnosis' temporary logging, tagged DIAG1299c, and e731c0a3 takes it out again.
  - `git diff 0e05b212 b8ca0f4c` shows the whole change against the main it holds.
  - `git log --first-parent --oneline b39db2b0..b8ca0f4c` lists what came since round 5. `git diff 434e514f 1a5d3048` and `git show b8ca0f4c` are this study's own changes in that time; `git show --cc 583b917e` shows how main's first merge in that time was resolved (MakeBody and CageRow in RebarXContent.cs, and the tests that count a page body's parts); main's second, 63d013ef, merged with no conflict.

  Where the code is:
  - the control: platform/mbi.platform/Window/ChoiceRow.cs (SetLine, Describe, Lay, the paint of the line; FontOf, ColourOf, KindOf);
  - the looks' one place: platform/mbi.platform/Window/Table/TableEditorColours.cs (TextOf, LookOf, ValueLook), main's;
  - the legend: platform/mbi.platform/Window/TableView.cs (MakeLegend, IShowsValueKinds, LookLegend), main's;
  - the wiring: modules/rebarx/mbi.rebarx.ui/RebarXContent.cs (MakeBody, CageRow, LineOf, MassPerPile, KgPerPileOf), RebarXDerived.cs (SettingsCover, TypeCount), RebarXDrawingTab.cs, Drawing/PileDrawings.cs and RebarXWords.cs;
  - the masses: modules/rebarx/mbi.rebarx.ui/Results/BbsMasses.cs and BbsSchedule.cs;
  - the gallery states: tools/gallery/RebarXScenarios.cs;
  - the row's tests: tests/Platform.Tests/Window/ChoiceRowKeyTests.cs, ChoiceRowEdgeTests.cs, ChoiceRowGlyphTests.cs and ChoiceRowLookTests.cs;
  - Cage's line and legend tests: tests/RebarX.UI.Tests/RebarXEditingTests.CageLine.cs; the page body's order and its legend: tests/RebarX.UI.Tests/PageBodyTests.cs;
  - the canvas's ring and halo: platform/mbi.platform/Drawing/DrawingCanvas.cs (FocusRingDip, FocusHaloDip, FocusRing);
  - the window's ring colour: platform/mbi.platform/Window/WindowTheme.cs (Focus).
- The builder: every number on the page is built by <scratchpad>/1299c/page/build-r6.py (build.py with r6-page.txt to r6-page15.txt and r6-round5.txt applied, in the order README.md gives, beside it; build-r6.sh runs it). It reads the measured files in <notes>/:
  - contrast: 1299c-row-contrast-r6.json (round 5's with the line's derived and inherited values added); 1299c-c-contrast-cap17.json and 1299c-c-pixels.py; 1299c-edges17.json and 1299c-edges.py;
  - cost: 1299c-cost10.txt, at b8ca0f4c; round 5's own run of the same probe, before the line's kinds, at b39db2b0: 1299c-cost8.txt; a choice with the mass and without it, alternately under the same load, at round 5's b39db2b0: 1299c-cost8-ab.txt;
  - the row's tests at b8ca0f4c: 1299c-keys.txt;
  - the break runs at b8ca0f4c: 1299c-break.txt, and -break2.txt to -break6.txt; the line's looks broken eleven ways: 1299c-break7.txt; the row's part in the legend broken four ways: 1299c-break8.txt;
  - the band's first run: 1299c-band-before.txt;
  - the twin runs at b8ca0f4c: 1299c-twin-before.txt and 1299c-twin-after.txt;
  - the repeated runs: 1299c-runs-before.txt, 1299c-runs-glyph-fix.txt, 1299c-diag-loop.txt, and 1299c-runs-r7.txt (at b8ca0f4c, after every fix);
  - every RebarX window test at b8ca0f4c: 1299c-rebarx-r7.txt;
  - the open PRs that change a file this branch changes, and where each meets its lines (gh and git, 2026-12-22T22:21Z): 1299c-open-prs-r8.txt; the -r7 file (21:54Z, before #1605 merged) is superseded;
  - the same files under -583b917e names: this round's first runs, before main's #1630 and the row's part in the legend (superseded); under -ee9330e9 names: round 5's runs.
- The page's folder in the repository, `docs/rebarx/pages/2026-12-23-1299c-pile-type-row/` at 53106b05: the page, its builder and edit files, every file the builder reads, the scripts that made them, and stages 2 to 5's record, saved under the owner's rule that every artifact goes to GitHub with its builder. Local folders are written as placeholders (`<scratchpad>`, `<notes>`, `<worktree>` and the like); the pictures are not there, and its README says how to make them again and how to build the page. The repository is public.
- The design system is Supabase at pin 86c813ec. The profile says where its checkout is and how sources rank. Search it rather than recall it.
