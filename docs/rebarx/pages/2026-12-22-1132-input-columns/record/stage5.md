## #1132 step 3, stage 5: the review

**Round 1** (-7958190804): two must fix and thirteen should fix. Its findings and what the session did with each are below, word for word as -7958658008 records them; the review itself is on #1132.

**#1132 step 3, stage 5 round 1: what the session does with each finding (2026-12-22).**

The review is -7958190804. Each must fix and should fix goes back to the stage it came from; a second independent review follows. Owner of step 3: session local_c18fc26b (worktree hungry-kalam-719081, mock branch `mock/1132-step3-columns`, which never merges).

**Must fix**
- **M1, accepted.** The profile's rule (`.claude/mbi-design-profile.md:87`, #1375) is checked: a state for the owner builds `RebarXContent` as the host does. Every #1132 state is now built on the host path (`Open1132`, as `RebarXScenarios.OpenTakingData`), with the study's rows in an `InMemoryTableStore`. Every picture is captured again.
- **M2, accepted as a question for the owner.** The repository has no way to hide one table column: a search of `modules/rebarx/mbi.rebarx.ui`, `platform/mbi.platform/Editing` and `platform/mbi.platform/Window/Table` finds none. A Developer build is `LogMode.Current == RuntimeMode.Developer` (`mbiXaddin/Infrastructure/Logging/LogSinks.cs:57`), as the ribbon's Developer-only buttons use it. The page asks Q2, "When do the 18 inputs show?":
  - A (recommended; CLAUDE.md, "an unfinished feature merges hidden (Developer-only or unwired)"): they show in a Developer build only, and reach a release when the first output that reads them lands.
  - B: they show to everyone now, as an exception to that rule. An engineer can type values that change nothing on a sheet yet.
  - C: the UI PR waits until the first output lands. The core PR still merges.

  The Drawing sheet line keeps today's words until its three new rows are printed.

**Should fix**
- **S1 to S3, #1504's design changes.** Value's width comes from the values of a bounded length (numbers, choices, fixed rows), capped at half of what Column and Unit leave. A text value wraps within that width, and its row grows. Unit's width comes from the units and the widest single choice; an option's other choices wrap between them.
  - Sources: Supabase `table.mdx@86c813ec:57-61`, class S, which allows wrapping. Windows typography (learn.microsoft.com, "Clipping and ellipses"): "Clip text, and wrap if multiple lines are enabled". Fluent 2's table page could not be read (it returned a 404 page).
  - With nothing cut, a keyboard user reads every value. Source's cut is on main today: filed as #1528, not fixed here.
  - The page draws the cut, today's fit (`MBIX_1504=before`), against the wrap.
- **S4.** 100 % and 200 % go under "Not drawn". The hidden desktop takes the monitor's 150 %, and the gallery has no switch to set its DPI. Arabic stays out by the owner's deferral of 2026-12-21 (#1265, #1325).
- **S5, the missing states:**
  - (a) A workbook made before #1132, drawn: `old-top`, `old-design`, `old-pile-types`. Each missing column gives the warning "The table has no column '…', so its cells are read as empty." (`TableReading.cs:99-100`). The owner's rule of 2026-12-20 (the only user; no old-version compatibility) means nothing adds the columns. The page shows the count.
  - (b) The editor open on Pile tests, drawn: `settings-editing`.
  - (c) A type with a blank Diameter (P4) and one over V-01's 10000 mm (P5), drawn in `pile-types-problems`. The CSL tube count shows nothing for either.
  - (d) Excel goes under "Not drawn": only the coordinator loads a build into the owner's Excel.
  - (e) The keyboard walk is written in the stage-4 record.
- **S6.** Filed as #1527, with the numbers and the review's three options. Both values are on main already, so it is outside step 3 (the coordinator's rule 3, #328 -7955856100). The page names it.
- **S7.** Verticality tolerance's Source becomes "The engineer; blank = 75, for 1:75". The units sentence reads "1:N for the verticality tolerance, typed as N: 75 for 1:75".
- **S8.** "The engineer" leaves the Sources of Piling method, Over-casting and CSL tube projection. Over-casting and CSL tube projection keep "Blank = … mm"; Piling method has no Source. The page asks who decides them.
- **S9.** Coordinate grid's Source is blank, as Key plan piles' is, and the EPSG code leaves the window.
- **S10.** "Maximum spacer level spacing" and "Setting-out piles".
- **S11.** Q1's A becomes "TEST PILE TYPE <type>" and "PILE TYPE <type> (TEST PILE)", #755's notation. Each option gets its reason, its source and its cost (glyph, typing, length, wording).
- **S12.** #755 (open), #1270 (open) and #1323 (closed) join the collisions. The mock now holds main e0b1119a.
- **S13.** The rows are classed again: a session's proposal is N with its gap source, a code precedent is named as one, and row 24 becomes S.

**Optional:** O1's first three wordings are taken: "Yes marks a type whose piles are test piles.", "CSL tube count". O2 is taken: the mock's own sample has no P-05 (#1509 stays open for the gallery). O6 is taken: the loading state is drawn on the host path (`settings-loading`). O3 is left: a badge sits on its element's top-left corner, as every gallery capture draws it (`tools/gallery/Capture.cs:190`), and the dashed outline shows the element. O4, O5 and O7 to O9 are left as they are.

**Next:** recapture is running. Then compose the pictures and look at each composed image once. Then the stage-4 record, round 2's review, and the page.

**Round 2** (-7961105501), word for word:

**#1132 step 3, stage 5 round 2: the independent review of the mock-up at `f88795ac` (2026-12-22)**

This review was read only. I read:
- the diff (`git diff origin/main...HEAD -- . ':!tests'`) and the code it touches;
- the record: stage123, stage4, review-r1, dispositions-r1, stage4-r2 and answers;
- the round-2 page builder `build.py`, where the dispositions put Q1's costs, Q2 and S8's question;
- the 114 captures and the composed images.

I built nothing, ran nothing, changed nothing and posted nothing. The only files I wrote are this one and some pixel crops in `scratchpad/review1132-r2/`.

**Where things are:**
- Repository paths are relative to `C:/Users/sapac/Desktop/Claude/Xadd-in/.claude/worktrees/hungry-kalam-719081`.
- `build.py` is `C:/Users/sapac/AppData/Local/Temp/claude/s/136300653526/scratchpad/page-1132/build.py`.
- A picture called `<state>-1100` or `<state>-600` is the light-theme capture `RebarX-clay-light-1132-<state>-1100x640.png` or `-600x400.png` in `C:/Users/sapac/AppData/Local/Temp/claude/s/136300653526/scratchpad/cap4-1132-A/`, unless I name another folder (`cap4-1132-B/` or `cap4-1132-Abefore/`).
- Pixel figures are in the captures' own pixels, at 150 %.

**In short:**
- M1 is fixed.
- M2 is now Q2, a fair question, but option A's costs are incomplete (N5).
- S2's fix brings one must fix (N1) and one regression (N2).
- New findings: 1 must fix, 5 should fix and 7 optional. Each must fix and should fix sends the proposal back to stage 4.

## 1. Round 1, finding by finding

| Finding | Verdict | Evidence |
|---|---|---|
| M1, the host path | Fixed | `Open1132` (`tools/gallery/RebarXScenarios.cs:210-232`) builds `RebarXContent` the way `OpenTakingData` (`:638-643`) does: a store, result sheets, a hasher and a workbook. `pile-types-1100` shows Add pile type, the «*» row, × on each row and Export PDF. Calculate's ink is (61,61,58) on (250,249,245), 10.34:1. Round 1's capture had the inactive (115,114,108). |
| M2, now Q2 | Fair in shape; option A's costs are incomplete | `build.py:226-257` gives three options, each with a cost, and shows the three old-workbook pictures. See N5. |
| S1 | Fixed for Supabase; Fluent is still missing | Row 24 cites `table.mdx@86c813ec:57-61`. Those lines hold both of its points: `:57`, fixed widths control layout shift; `:59`, a cell may wrap or truncate. The Fluent comparison failed (its table page returned a 404), so the study still has no Fluent side on its one technical question. It is optional to try another Fluent page. |
| S2 | Fixed, but with a new defect and a regression | A long text no longer moves the columns. At 1100, Value is 754-944 (190 px), Unit 944-1139 (195 px) and Source 1139-1674 (535 px). With today's fit (`cap4-1132-Abefore/…problems-top-1100`), Value runs to x 1566 and Source is gone. See N1 and N2. |
| S3 | Fixed for Value | Every text value wraps, and nothing in Value is cut at either size. A cut Source is on main and filed as #1528. |
| S4 | Fixed as stated | 100 % and 200 % are under Not drawn, and the reason holds: the gallery reads the DPI and cannot set it (`Capture.cs:83`). The profile lists `--check` at 150 % and 200 % as not built yet (profile `:87`). |
| S5 | (a), (b) and (c) fixed; (d) half fixed; (e) incomplete | (a) `old-top`, `old-design` and `old-pile-types` are drawn. (b) `settings-editing`: the editor opens in the Value cell, wraps the same way, and the row scrolls into view at both sizes. (c) `pile-types` shows P4 at Ø1500 with a count of 5. `pile-types-problems` shows no count for P4 (blank Diameter) or P5 (12000). (d) The sheet names Excel under Not drawn (`stage4-r2.md:41`), but the page still gives round 1's rejected reason (N6). (e) The walk is written but misses the multi-line editor (N4). |
| S6 | Fixed | #1527 is filed, and the page names it (`build.py:341`). |
| S7 | The words are fixed; the Excel trap is half fixed | The Source is "The engineer; blank = 75, for 1:75". The units sentence ends "typed as N: 75 for 1:75" (`RebarXTables.cs:175`). For the trap of typing "1:75" in Excel, see N12. |
| S8 | Fixed | Piling method has no Source. Over-casting and CSL tube projection say "Blank = 1000 mm" (`old-design-1100`). The page asks who decides them ("Where each value goes" in `build.py`). |
| S9 | Fixed | Coordinate grid's Source is blank (`marked-settings-sheet`, marker 5). |
| S10 | Fixed | "Maximum spacer level spacing" fits Column at 1100: its ink ends at x 748, and the column ends at 754. The other label now reads "Setting-out piles". |
| S11 | The reasons, sources and costs are on the page, but A's cost is wrong | `build.py:191-201`. A's cost, "the other choice wraps onto two lines under Unit", is N1's defect, not a cost of A's words. A's typing cost is missing: "<type>" reads as a field to fill in, and a typed "TEST PILE TYPE P1" is refused, just as B's straight quotes are. |
| S12 | Fixed | #755, #1270 and #1323 are among the collisions. Main has moved again since, to b3b3c55f. #1497's gate fix 621d2590 changes `RebarXSettings.cs` with no visible text change: MassSource is now built from DensityValue. #1535 (`BbsMasses.cs`), #1539, #1507, #1530 and #1529 touch no file the mock draws. |
| S13 | Fixed as the disposition says | Every row has a class, row 24 is S, and each precedent names its line. Row 23's "at the two sizes none is cut" is untrue for Unit (N1). One more note: the skill's stage 3 still needs a gap source or the owner's choice for every N row, the precedent rows included. The page's "To confirm" section could carry the precedent rows too. |
| O1 | Taken | "CSL tube count", and "Test pile Yes marks a type whose piles are test piles." (`RebarXTables.cs:256-261`). |
| O2 | Taken | The mock has its own toes, −21.00 and −17.00 m on P1's and P2's piles (`marked-piles-600`). No picture of a problem state shows a P-05 mark. |
| O6 | Drawn, but it is not a state the product reaches | `settings-loading`. See N8. |

## 2. New findings

### Must fix

**N1. In Q1's recommended option, a single choice in Unit wraps mid-phrase, and its row does not grow.** Axes 1, 4, 5 and 8.

- **Where:**
  - `platform/mbi.platform/Window/Table/TableRecord.cs:711-718`, `:733-741` and `:622`.
  - Option A: `settings-new-sheet`, `settings-blank-sheet` and `settings-problems-sheet`, at both sizes and in both themes.
  - Option B: `cap4-1132-B/RebarX-clay-light-1132-settings-blank-sheet-600x400.png`.
  - Crop: `C:/Users/sapac/AppData/Local/Temp/claude/s/136300653526/scratchpad/review1132-r2/zoom-testpile-unit-1100.png`.
  - The page's Q1 cost line, `build.py:194`.
- **What is wrong:**
  - Test pile title's other choice shows under Unit as "PILE TYPE <type> (TEST" on one line and "PILE)" on the next, at 1100 and at 600.
  - Option B at 600 shows "“(TEST PILE)” after the" and "title". Option C fits on one line.
  - The row keeps its one-line height, and the two lines are squeezed into it, top-aligned.
  - The page tells the owner this is a cost of option A's words. It is a defect of the fit: at 1100, Source has 535 px to give. So Q1 is weighted against the recommended option, and against B.
  - It contradicts the dispositions ("Unit's width comes from the units and the widest single choice") and stage4-r2's row 23 ("at the two sizes none is cut").
- **Evidence:**
  - **Option A at 1100:**
    - Unit is 944-1139 (195 px).
    - Line 1's ink runs 950-1130; line 2's runs 950-988. On one line the text needs about 225 px of ink, plus the cell's padding.
    - The row's gridlines are at y 648 and 690: 42 px, the template's height. The second line's ink ends at 688, 2 px above the bottom gridline.
  - **Option B at 600:** Value is 274-492, Unit 492-671 (179 px), Source 671-924.
  - **The cause, from the code:**
    - `:737` sets the Unit cell's WrapMode to True whenever the cell holds " · ". Nothing sets it back. `ShowValue` (`:622`) replaces only the Value cell's style.
    - The Unit held the whole list at an earlier fit. A fill with no row shows every choice (`:626-631`). `TableView.ShowAsRecord` fills before the first read (`TableView.cs:330`), and the grid fits when its handle is made (`:498-501`).
    - After the read, the Unit holds one choice, and `:717` measures it with `cell.PreferredSize.Width`. For a wrapping cell, DataGridView returns a wrapped size, narrower than one line.
    - A row grows only when its Value wraps or its Unit holds " · " (`:738`). This row does neither, so it stays 42 px.
    - The text wraps and ends in no "…", so the cell's WrapMode must be True. The record's grids default to False (`TableEditorColours.cs:228`, applied at `TableRecord.cs:202`), and a cell that does not wrap ends a cut text in "…".
  - 100 % and 200 % are not drawn. With only 2 px to spare at 150 %, nobody knows whether the second line is clipped at the other scales.
- **Fix:**
  - In FitColumns, set the Unit cell's WrapMode from what it holds now: True with " · ", the default otherwise.
  - Measure a single choice on one line, the way `Widest` does (`TextRenderer.MeasureText`).
  - Grow the row whenever its Unit wraps.
  - When a list wraps, keep each choice whole: put U+00A0 between a choice's own words, or break only at " · ".
  - Capture all three wordings again at both sizes, since a wider Unit narrows Value's cap.
  - Correct the page: drop the wrap from A's cost (`build.py:194`) and add A's typing cost (see S11).
  - Correct row 23.

### Should fix

**N2. The default Bar sizes list now wraps, leaving "40" alone on its second line.** Axes 4 and 8.

- **Where:** `TableRecord.cs:704-707` and `:748-752`. Every Settings state that shows the top: `settings-problems-top`, `settings-editing`, `settings-new-design` and `old-top`, at both sizes and in both themes.
- **What is wrong:**
  - Bar sizes is a Text column, so its value is left out of Value's width (`Wraps`).
  - Main's starting value, "8, 10, 12, 16, 20, 25, 32, 40", now takes two lines: "8, 10, 12, 16, 20, 25, 32," and then "40".
  - Any short text a little over 190 px will do the same, for example Project, the three names, Concrete grade or Slump.
  - The record does not mention this.
- **Evidence:**
  - `problems-top-1100`: the row grows from 42 to 43 px (y 464-507), and the ink takes two lines (x 759-926, y 470-501).
  - `cap4-1132-Abefore/…problems-top-1100`: the same value is one line (x 759-949, y 479-493).
  - Value is 190 px, set by "From top with bottom ring". The half cap at 1100 is about 360 px ((1143 − 223 − 195) / 2), so the list would fit.
- **Fix:** choose one, state it, and draw it.
  - (a) Count Bar sizes, and short texts such as the names, among the bounded rows.
  - (b) Count every value toward Value's width, but no more than the cap. A long text then still moves Value, up to the cap, which S2 asked to avoid.

**N3. No state shows the Drawing sheet's own texts filled in, and these are the rows the wrap changes most.** Axis 4.

- **Where:** `tools/gallery/TableEditorSamples.cs:35-40`. Every Settings state starts from the starting row, so Project, Drawn by, Checked by, Approved by and Project notes are blank in every picture (for example `cap4-1132-B/…settings-blank-sheet-600x400.png`).
- **What is wrong:**
  - The wrap (`TableRecord.cs:624`) applies to these existing rows too.
  - Project notes holds one note per line. Settings' description says each line "prints as one note under the sheet's own notes", and `ProjectNotes.cs:21-41` splits on line breaks.
  - With the wrap, every line shows and the row grows by a line per note. On main the cell shows one line.
  - No picture shows a real project name, the names, or a notes cell of several lines. The longest real text of this record is not drawn.
- **Evidence:** `RebarXTables.cs:70-73` and `:188-189`.
- **Fix:** add a state with the sheet's texts filled in at real lengths (a long project name, three names, and five to ten notes), at both sizes.

**N4. The keyboard walk misses what the wrapping editor does.** Axes 3 and 4.

- **Where:**
  - `stage4-r2.md`, "The keyboard walk".
  - `TableRecord.cs:624` (a Text value wraps) and `:593-611` (EndTyping).
  - `TableEditor.Input.cs:234`.
  - `settings-editing`.
- **What is wrong:**
  - A wrapping cell's editor is a multi-line TextBox that accepts Return: DataGridView's `DataGridViewTextBoxCell.InitializeEditingControl` sets Multiline and AcceptsReturn from the cell's WrapMode. Main's record never wraps (`origin/main`'s `TableRecord.cs` has no WrapMode), so this is new with #1504.
  - Shift+Enter types a line break into any Text value: Concrete grade, Slump, Steel grade, Piling method, Bar sizes, Project and the names. The value is kept as typed (`TableEditor.Input.cs:234`). Only Project notes wants a line break.
  - Up and Down leave the editor and commit, even inside a five-line value, unless the text already holds a line break (`DataGridViewTextBoxEditingControl.EditingControlWantsInputKey`).
  - After Enter, the row keeps its old height until the value is read back. EndTyping (`:593-611`) shows the new value but does not refit; FitColumns runs in Fill (`:169`). While Excel is busy or in cell-edit mode, the write waits, and so does the read-back. Meanwhile a long value typed into a short row is clipped at the row's bottom, with no "…".
  - F2 in this edit mode (EditOnKeystrokeOrF2) opens the editor with the caret at the end, not with the text selected. The picture's selected text is the gallery's way to show the editor's extent: `BeginEdit(true)` and `HideSelection` (`RebarXScenarios.cs:248-251`). The state's line and the page say "its text selected" without explaining that.
- **Evidence:** the walk says only "Enter keeps the value; Escape drops it" and "Up and Down move between rows".
- **Fix:**
  - Add these keys to the walk.
  - Decide for each Text column whether it takes a line break, then draw or state it. For Project notes, yes: it gives the window a new way to type notes. For the others, refuse it or turn it into a space.
  - Fit the edited row at the end of EndTyping.
  - Say in the state's line that the selection is a device of the picture.

**N5. Q2's option A leaves out most of its cost.** Axes 6 and 9 (M2's disposition).

- **Where:** `build.py:226-240` (the options) and `:252-257` (the introduction); `dispositions-r1.md:7-12`.
- **What is wrong:**
  - A's cost reads "A switch the host sets at start, tested both ways."
  - The dispositions found no way to hide a single table column. A needs one on every surface where the inputs show:
    - the columns a new workbook's tables are created with. Unless creation hides them too, Excel's Settings table gets the 15 columns in every build, and its description line names them;
    - the record's 15 rows and the grids' three columns;
    - the 15 missing-column warnings an old workbook raises.
  - None of this is stated.
  - A Developer build is any Debug build (`mbiXaddin/Infrastructure/Logging/LogSinks.cs:45`, `:57`). If the owner's Excel runs the Visual Studio build (`tools/use-addin.ps1 -Dev`, which tries Debug first, `:37`), A shows him exactly what B shows. The page says A and B "look the same in a Developer build", but not that this is the owner's own build.
  - Under A, a workbook made by a release build before the inputs reach a release lacks the columns. It becomes an old workbook with 15 warnings on the day they reach one.
- **Fix:** state these costs under A, and say which build the owner's Excel runs, so he can see that A and B differ only in a release.

**N6. The page still says Excel's tables need no picture.** Axes 4 and 5 (S5 (d)).

- **Where:** `build.py:337` ("Excel draws the tables, so they need no picture"); `stage4-r2.md:41`.
- **What is wrong:**
  - Round 1 rejected that reason against the profile, which names Excel running the development build as the place to check the tables a module creates (`.claude/mbi-design-profile.md:88`).
  - The sheet now gives the real reason: only the coordinator loads a build into the owner's Excel. The page still gives the old one.
- **Evidence:** the two lines above.
- **Fix:**
  - Use the sheet's reason on the page.
  - Say who will capture the tables and when, for example the coordinator's Excel pass on the UI PR.
  - Keep the length of each description line in view: Settings' is 943 characters.

### Optional

**N7. Wrapped rows are cramped and top-aligned.**
- **Where:** `TableRecord.cs:738-739`; `settings-problems-design-1100`, `settings-editing-1100`, `problems-top-1100`.
- **What is wrong:** a grown row's text starts 6 px below the row's top and ends 2 px above its bottom, aligned to the top. Its label sits in the middle of the row.
- **Evidence:**
  - Pile tests: row 413-516, ink 419-514 (`problems-design-1100`).
  - Bar sizes: row 464-507, ink 470-501 (`problems-top-1100`).
  - A one-line row: 464-506, ink 479-493 (`cap4-1132-Abefore/…problems-top-1100`), so about 14 px above and 12 px below.
  - The row's height comes from `GetPreferredHeight`, which keeps none of the template's spacing.
- **Fix:**
  - Add the template's spare height to a grown row: the template's height less one line's preferred height.
  - In a grown row, align the label and the value to the same edge: both to the top, or both to the middle.

**N8. No product path reaches the loading state.**
- **Where:** `TableView.cs:404-412`; `RebarXScenarios.cs:491`; `build.py:328-330`; `settings-loading-1100`.
- **What is wrong:**
  - Outside the gallery, nothing calls `TableView.BeginLoading`, so the record never shows this state today.
  - The page captions it "While the workbook is read".
  - If a caller is ever added, Source jumps 110 px to the right when the read lands.
- **Evidence:**
  - `git grep BeginLoading` outside the tests finds only the methods themselves (`TableView.cs:404-406` and `TableEditor.cs:338-341`) and the gallery (`RebarXScenarios.cs:491` and `TableEditorScenarios.cs:122`).
  - `settings-loading-1100`: Value 754-909, Unit 909-1029, Source from 1029. Once loaded, Source starts at 1139.
  - `table.mdx@86c813ec:57` names layout shift as what fixed widths control.
- **Fix:**
  - Say on the sheet and on the page that this is the platform's state and the host does not use it today.
  - If a caller is ever added, size Unit while loading from the lists' choices and the units, which the schema knows before the read.

**N9. A workbook made before #1132.**
- **Where:** `old-top-600`, `old-top-1100`, `old-design-1100`; `TableReading.cs:99-100`; `build.py:252-257`.
- **What is wrong:**
  - Every workbook the owner has opens Settings on 15 warnings. At 600 × 400 they fill the first screen.
  - The warnings say what is missing but not what to do.
  - The warning list is taller than its lines.
  - An old Piles table, with no Platform column, is not drawn.
- **Evidence:**
  - `old-top-600`: the warnings run from y 111 to 379, and Design and code's title starts at y 461. Above the status bar only its column headers and its first row show.
  - Supabase's guide says to state what went wrong, then how to fix it (`copywriting.mdx@86c813ec:66`).
  - The gap under the list is 82 px under 15 lines (379 to 461) and 57 px under 2 lines (`problems-top-1100`, 144 to 201): about 1.9 px too much per line.
  - The words and the list are both on main already.
- **Fix:**
  - On the page, put this to the owner as a decision with the cost of each way, under his rule of 2026-12-20 that the dispositions cite:
    - keep 15 lines;
    - show one line that names the 15 columns;
    - say what to do: add the column to set the value, or leave it out and the blank default applies.
  - File the list's height as a platform finding.
  - Draw an old Piles table, or name it under Not drawn.

**N10. The Drawing sheet section's line is drawn in its later words.**
- **Where:**
  - `RebarXSettings.cs:35` and every `settings-*-sheet` picture.
  - `marked-settings-sheet`, marker 1 ("Drawing sheet's line (new)").
  - `build.py:306-309`; `dispositions-r1.md:12`.
- **What is wrong:** the pictures show "What every drawing sheet prints.". The dispositions and the page both say today's line, "What every drawing sheet prints in its title block and notes.", stays until the sheet prints the section's new rows.
- **Evidence:** `origin/main`'s `RebarXSettings.cs:33` holds today's line; the mock's `:35` holds the later one.
- **Fix:** draw the line the UI PR will ship, or caption the sheet pictures as the line it will become.

**N11. Pile types' description gives the rule's limits but not the typed ones.**
- **Where:** `RebarXTables.cs:256-261`; `pile-types-problems`.
- **What is wrong:** the description says "at least 4 and at most 8; 0 is none", the rule's limits. A typed count may be 0 to 16. P2's 20 is refused, and the description does not tell the user the limit.
- **Evidence:**
  - `CslTubes.Most = 8` (`CslTubes.cs:23`); `MaxCslTubes = 16` (`PileScheduleBuilder.cs:33`).
  - Supabase's guide says descriptions explain constraints (`copywriting.mdx@86c813ec:49-55`).
- **Fix:** add "a typed count is 0 (none) to 16."

**N12. Verticality typed in Excel.**
- **Where:** `RebarXTables.cs:175`; `PileScheduleBuilder.cs:35`.
- **What is wrong:** typed into an Excel cell, "1:75" becomes a time: 2:15, stored as 0.09375. V-01 refuses it as under 10, but its words do not say why.
- **Evidence:** `MinVerticality = 10` and `MaxVerticality = 1000` (`PileScheduleBuilder.cs:35`).
- **Fix:** when V-01 refuses a verticality under 1, add "type N, not 1:N". Leaving it is also acceptable, since no wrong value gets through.

**N13. The profile's platform states are neither drawn nor named.**
- **Where:** `stage4-r2.md`, "Not drawn"; `.claude/mbi-design-profile.md:287-301`.
- **What is wrong:** the profile's platform states are not on the Not drawn list: Excel busy, a read-only workbook, a display at another scale, and the rest.
- **Evidence:** the list names tooltips, Excel's tables, 100 % and 200 %, right-to-left text, editing Test pile in the grid, and a failed read with the backend down. #1132 changes none of the platform states, apart from the wait N4 describes.
- **Fix:** name them under Not drawn, with "unchanged by #1132".

## 3. Checked and found fine

- **The host path:** every #1132 state opens through `Open1132`.
- **A new project's row:** built the way creation writes it (`NewProjectRow`, which calls `RebarXTables.StartingSettingsRow`).
- **Value:**
  - The 122-character Pile tests text wraps onto five lines at 1100, and its row grows.
  - No value is cut in Value at either size.
  - At 600 the cap (about 227 px) is wider than Value's 190 px, so Value is not capped.
- **Lists in Unit:** they wrap at the separator, and their row grows. In `old-design-1100`, Ring distribution shows "Even with both ends ·" then "From top".
- **The editor:** it opens in the Value cell, wraps the same way the cell does, and its row scrolls into view at both sizes.
- **The italic CSL counts:**
  - P1 at Ø1200 shows 4; P4 at Ø1500 shows 5.
  - No count shows for a blank Diameter, the text "1200 mm", or 12000.
- **`pile-types-problems`:** it marks "1200 mm", 20 (over 16) and "Yse".
- **Piles:**
  - Platform comes after Cap.
  - It shows 0.50, to two decimals, and is blank on B-01 and B-02.
  - The table fits at 600.
- **The new Sources:** they fit at 600. "The engineer; blank = 75, for 1:75" ends at x 900 of 925.
- **Labels:** Column takes the widest label, so no label is cut at either size.
- **Resize:** checked from the code; not drawn, since each size is a new window.
  - `OnClientSizeChanged` refits (`:764-768`).
  - FitColumns sets every row's height again from the template, so rows shrink as well as grow.
  - The vertical scrollbar cannot make the fit oscillate, because Value stays under its cap at both sizes.
  - The only part that depends on history is N1's leftover WrapMode.
- **Contrast:** measured from drawn pixels. No colour is new in round 2. These are the colours the new states show for the first time in this study:

| Element | Light | Dark |
|---|---|---|
| Calculate, active (host path) | (61,61,58) on (250,249,245): 10.34:1 | (194,192,182) on (38,38,36): 8.31:1 |
| Old workbook: the warning lines and the 15 labels | (90,72,21): 8.40:1 | (209,160,65): 6.36:1 |
| A refused value and its label ("1:75") | (127,44,40): 8.69:1 | (238,136,132): 6.13:1 |
| The editor's selected text | white on (0,120,215): 4.4989:1 | the same |
| The skeleton block (no text) | (217,216,213) on (239,238,234): 1.23:1 | (65,65,62) on (50,50,48): 1.25:1 |

  - The selection is Windows' own Highlight: the native TextBox's colours, and the grid's `SelectionBackColor` (`TableEditorColours.cs:226-227`). It is the same on main, so it is not #1132's to fix. Its ratio rounds to 4.50 but is just under the 4.5:1 line unrounded.
  - The skeleton is main's. It carries no text and has not changed.
- **Words:**
  - The new labels, units and Sources use sentence case and the present tense (`copywriting.mdx@86c813ec:40-62`).
  - The warnings read right at 1 and at 15: one line per column.
- **The keyboard walk's cited lines:** they are right. `:469` is StandardTab, `:471` is EditOnKeystrokeOrF2, and `:506` puts focus on the first Value.
- **Classes:**
  - No row is R, as the profile's `:71-73` requires when no rules document decides a row.
  - Row 24's S matches `table.mdx:57` and `:59`.
  - Row 13's `page-section.mdx:16-31` holds the section title and description parts.

## 4. Not checked

- These are not drawn (`stage4-r2.md:39-44`), so I could not check them: 100 % and 200 %, Excel's tables, right-to-left text and tooltips.
- I had no web access, so I could not check the quotation from Windows typography or Fluent's page.
- A live resize is not drawn; I checked the resize from the code only.

**What was done with round 2's findings** (-7961218563), word for word:

## #1132 step 3, stage 5 round 2: what is done with each finding

Round 2 (-7961105501) found 1 must fix, 5 should fix and 7 optional. Each must fix and each should fix sends the proposal back to stage 4. The mock-up is drawn again and a new reviewer reads it.

**Must fix**

- **N1. A single choice wraps in Unit, and its row does not grow.** Fixed as the review says:
  - FitColumns sets each Unit cell's wrap from what the cell holds now: it wraps a list (" · ") and leaves a single choice on one line.
  - A single choice is measured on one line, as `Widest` measures a list's choices.
  - A row grows whenever one of its cells wraps.
  - In a list, a choice's own spaces are no-break spaces, so a list breaks only after a " ·".
  - All three wordings are captured again at both sizes.
  - On the page, Q1's option A no longer counts the wrap as a cost. Its typing cost takes the wrap's place: in Excel a choice is typed exactly as written, "<type>" included, so a typed "TEST PILE TYPE P1" is refused, as any value that is none of the choices is.
  - Row 23 is corrected.

**Should fix**

- **N2. Bar sizes' starting list wraps.** Fixed with the review's (a), made exact:
  - Every value counts toward Value's width, up to the cap, except the values of two columns that hold sentences or lines: Pile tests and Project notes. The column spec marks those two as long text.
  - Any text wider than Value wraps, so nothing in Value is cut (S3).
  - A long sentence still never moves the columns (S2).
  - A short text can move Value, but never past the cap.
- **N3. The Drawing sheet's own texts.** A new state, `settings-sheet-filled`, fills in Project, the three names and six notes, at both sizes. Its texts are samples made for the state. A second new state, `settings-notes-editing`, opens the editor on those notes.
- **N4. The wrapping editor.** Decided and fixed:
  - **No value takes a typed line break in the window.** Main's record editor is one line, so this keeps main's behaviour.
    - The record's editor does not accept Return, so Enter and Shift+Enter both keep the value.
    - Notes are still typed in Excel, one per line, as today.
    - A value that already holds line breaks keeps them.
  - EndTyping fits the record again, so the row takes the typed value's height at once.
  - The keyboard walk adds:
    - Shift+Enter;
    - Up and Down, which leave the editor unless the value holds a line break;
    - F2, which opens the editor with the caret at the end.
  - The selected text in `settings-editing` is the picture's device for showing the editor's extent, and its caption says so.
- **N5. Q2's option A.** Its whole cost goes on the page:
  - one switch, set at start from the build, where RebarXTables defines the tables. A release build defines the three tables without the 18 columns, so a new workbook, the window and the warnings all leave them out;
  - tested both ways, and taken out when the first output reads the inputs;
  - your Excel runs the Developer build (`use-addin -Dev`), where A looks exactly like B: the two differ only in a release build;
  - a workbook made by a release build before then lacks the columns, and lists the missing-column warnings once the columns reach a release.
- **N6. Excel's tables.** The page now gives the sheet's reason: only the coordinator loads a build into your Excel. The tables are checked in the coordinator's Excel pass on the UI PR. The page also gives each table's description line length, read from the code.

**Optional**

- **N7. Taken.** A grown row gets the template's spare height, so its label and its value both sit in the middle.
- **N8. Taken.** The loading state is captioned as the platform's state, which the host does not use today.
- **N9.** An old Piles table is drawn (`old-piles`).
  - The warning words and the list's height are on main, so they are filed as a platform finding, not decided here.
  - You are the only user, and you ruled on 2026-12-20 that no old-version compatibility is built. So the page shows the old workbook as a fact, not as a question.
- **N10. Taken.** The mock draws the line the UI PR ships: today's "What every drawing sheet prints in its title block and notes." The later words are on the page as the line it becomes once the sheet prints the three new rows.
- **N11. Taken.** Pile types' description adds that a typed count is 0 (none) to 16.
- **N12. Left.** V-01 refuses the value, so no wrong verticality gets through. The units sentence says "typed as N: 75 for 1:75".
- **N13. Taken.** The sheet names the profile's platform states under Not drawn, as unchanged by #1132.

**From round 1's table:**
- **S11.** Fixed with N1.
- **S13's note.** The page's "To confirm" section lists the rows that follow code already shipped (16 to 19 and 21), so "As drawn" covers them.

**Round 3** (-7963381028), word for word:

**#1132 step 3, stage 5 round 3: the independent review of the mock-up at `e0c5d236` (2026-12-22)**

This review was read only. I read:
- the skill (`mbi-design`, stage 5 above all) and the project's design profile;
- the diff (`git diff origin/main...HEAD -- . ':!tests'`), round 3's own commits (`git diff f88795ac e0c5d236`) and the code they touch;
- the record: stage123, stage4, stage4-r2, stage4-r3, review-r1, dispositions-r1, review-r2, dispositions-r2, answers and the session's state note;
- the page builder `build.py`;
- the 126 captures, their marker sheets and the 59 composed images;
- Supabase's docs at the pin, and one public page, Microsoft's "Typography in Windows", to check row 24's quotation.

I built nothing, ran nothing, changed nothing and posted nothing. The only files I wrote are this one and some pixel helpers and crops in `scratchpad/review1132-r3/`.

**Where things are:**
- Repository paths are relative to `C:/Users/sapac/Desktop/Claude/Xadd-in/.claude/worktrees/hungry-kalam-719081`. Line numbers are the mock's, at `e0c5d236`, unless I name another commit.
- `build.py` is `C:/Users/sapac/AppData/Local/Temp/claude/s/136300653526/scratchpad/page-1132/build.py`.
- A picture called `<state>-1100` or `<state>-600` is the light-theme capture `RebarX-clay-light-1132-<state>-1100x640.png` or `-600x400.png` in `C:/Users/sapac/AppData/Local/Temp/claude/s/136300653526/scratchpad/cap4-1132-A/`, unless I name `cap4-1132-B/` or `cap4-1132-C/`.
- Pixel figures are in the captures' own pixels, at 150 %. A column's figures are the x of its gridlines.

**In short:**
- Round 2's thirteen findings, S11 and S13's note are fixed, or left as the dispositions say. Round 1's fixes hold.
- N1's fix has a price that the page does not count. Source gives Unit its width under Q1's A and B, and gives Value its width once a project has a name (F1).
- The editor takes no Return, but it takes the line break that a paste brings (F2).
- #1534 merged after the mock was drawn, into the place where #1132's Design rows go (F3).
- New findings: no must fix, 3 should fix and 2 optional. Each should fix sends the proposal back to stage 4.

## 1. Round 2, finding by finding

| Finding | Verdict | Evidence |
|---|---|---|
| N1 | Fixed | Each fit sets every Value and Unit cell's wrap from what the cell holds now, both ways (`TableRecord.cs:757-759`), so nothing is left from an earlier fill. A single choice is measured on one line (`:737`, `OneLine` at `:793-798`), and a list by its widest choice (`Widest`, `:801-807`). A choice's own spaces are no-break spaces (`:184`). A row grows when any of its cells wraps (`:761-772`). Test pile title's other choice is on one line under A, B and C, at both sizes and in both themes. Under A at 1100 its ink runs 968-1191 in a Unit of 962-1204. Under B at 600 the italic first choice ends 4 px before Value's gridline, and the other choice is whole in Unit. In every light capture of the record, under A, B and C at both sizes, no Value or Unit text is cut: the tightest ends 4 px before its gridline. `build.py:203-206` drops the wrap from A's cost and gives its typing cost. Row 23 is corrected (`stage4-r3.md:134`). What the fix costs Source is F1. |
| N2 | Fixed | "8, 10, 12, 16, 20, 25, 32, 40" is one line at both sizes: its ink runs 759-949 in a Value of 754-962 (`settings-problems-top-1100`), and 279-469 in 274-478 (`-600`). Pile tests and Project notes carry `longText: true` (`RebarXTables.cs:227`, `:246`). In every light `settings-*-600` capture, read row by row, the only values that wrap are those two and Project. |
| N3 | Fixed | `settings-sheet-filled` and `settings-notes-editing` are drawn at both sizes in both themes (`RebarXScenarios.cs:151-156`). At 1100 the six notes take eleven lines, and their row is 241 px. |
| N4 | Fixed for typing; a paste is F2 | `ShowEditor` sets `AcceptsReturn = false` (`TableRecord.cs:579`). DataGridView sets AcceptsReturn and Multiline from the cell's wrap in `InitializeEditingControl`, before `EditingControlShowing`, and nothing sets it back. So Enter and Shift+Enter reach the grid, which keeps the value. EndTyping fits the record again (`:625`). F2 opens the editor with the caret at the end. The editor's lines now end in CRLF, so Up and Down move between a note's lines, as the walk says. The walk adds Shift+Enter, Up and Down, F2 and the fit after Enter (`stage4-r3.md:63-71`). The selection is called the picture's device (`stage4-r3.md:35`; `build.py:56`, `:345-346`). |
| N5 | Fixed | `build.py:246-251` names the switch on every surface (a new workbook, the window and the warnings), the tests both ways, and your Developer build (`use-addin -Dev`), where A looks like B. It also names the workbooks a release build makes before then. |
| N6 | Fixed | `build.py:365-368` gives the coordinator's Excel pass on the UI PR, and each description line with its length: Settings 943 characters, Pile types 373, Piles 412. |
| N7 | Fixed | `TableRecord.cs:768`. In `settings-sheet-filled-1100` the Project row is 61 px, against 42. Its two lines start 15 px below the top gridline and end 11 px above the bottom one, as the text of a one-line row does (16 and 11). Its label sits 25 and 21 px from the edges. Pile tests in `settings-problems-design-1100`: the row is 121 px, its value 15 and 11 px from the edges, its label 55 and 55. |
| N8 | Fixed | `stage4-r3.md:36`; `build.py:60` and `:354-357`. |
| N9 | Done as the dispositions say | `old-piles` is drawn: Platform blank, with no mark (#1531). #1548 is named (`build.py:373-374`). Q2's text states the old workbook as a fact (`build.py:271-276`). |
| N10 | Fixed | `RebarXSettings.cs:36` holds main's line (`:33` at `0009a1c4`), and marker 1 of `marked-settings-sheet` says so. The page itself calls that line untrue of Key plan piles and of the new Setting-out piles (`build.py:326-327`). The later words wait until the sheet prints the rows, so that gap belongs on #755 or in an issue of its own, where it cannot be lost. |
| N11 | Fixed | `RebarXTables.cs:263`. Its 16 is typed, where the rule's other numbers are read from the core. The comment and the session's state note say the core PR moves `MaxCslTubes` (`PileScheduleBuilder.cs:33`) to PileTables; the UI PR should then read it from there. |
| N12 | Left, as the dispositions say | V-01 refuses a time, and the units sentence says "typed as N" (`RebarXTables.cs:175-176`). |
| N13 | Fixed | `stage4-r3.md:58`. |
| S11 | Fixed with N1 | A's cost is its typing cost, and B's its quotes (`build.py:203-211`). What both say about Source is F1. |
| S13's note | Fixed | `build.py:377-380`. |
| Round 1's fixes | Hold | M1: every #1132 state opens through `Open1132` (`RebarXScenarios.cs:111-157`), and `old-piles` shows Add pile and Export PDF. S3: nothing in Value is cut (N1's row). S7: "The engineer; blank = 75, for 1:75" is whole at 1100 (`settings-editing-1100`). S8: Piling method has no Source, and Over-casting and CSL tube projection say "Blank = 1000 mm" (`old-design-600`). S9: marker 5 of `marked-settings-sheet`. S10: "Maximum spacer level spacing" is whole in Column at both sizes. O2: the toes −21.00 and −17.00 (`old-piles`). S6: #1527 is on the page (`build.py:370`). S12: see F3. |

## 2. New findings

### Should fix

**F1. Source pays for Q1's long words and for a project's name, and neither the page nor a picture shows how much.** Axes 3, 4, 5 and 7.

- **Where:**
  - `platform/mbi.platform/Window/Table/TableRecord.cs:720-741`:
    - Unit takes each single choice on one line, however long it is.
    - Value takes every value except the two long texts, up to half of what Column and Unit leave.
    - Source takes the rest.
  - Q1's costs (`build.py:203-211`), and the sheet's account of them (`stage4-r3.md:11`).
  - The long-text section of the page (`build.py:338-349`).
  - Pictures:
    - `settings-editing-1100` and `-600`;
    - `settings-new-detailing-600`;
    - `settings-sheet-filled-1100`;
    - Q1's three pictures: `clay-light-settings-blank-sheet.webp`, `-q1b` and `-q1c`.
- **What is wrong:**
  - **Q1's words.** Unit is 242 px under A, for "PILE TYPE <type> (TEST PILE)", 211 under B and 168 under C.
    - At 600, Source is 204 px under A, 221 under B and 274 under C. Round 2 had 253.
    - Of the record's 21 Sources, 13 are cut under A, about 9 under B, and 6 under C.
    - Four of A's 13 are #1132's own: Position tolerance, Verticality tolerance, CSL tube diameter and Maximum spacer level spacing. Each loses the end of what a blank takes: "The engineer; blank = 75 …" and "The engineer; blank = 75, …" (`settings-editing-600`), and "The detailer; blank = 2400…" (`settings-new-detailing-600`).
    - At 1100, Source is 470 px under A, 491 under B and 544 under C. Round 2 had 535. So Ring lap's Source is cut under A and B, and whole under C (it is cut in `settings-editing-1100`). The page and the sheet say the cut happens "at the smallest size".
    - The keyboard cannot reach a cut Source (#1528). Under the recommended option, it loses 7 more Sources at 600 than under C.
  - **A project's name.** Project is not long text, so its name counts toward Value, up to the cap. The state's 65-character name puts Value at its cap in every section.
    - Under A at 1100, Value and Source are then 339 px each (`settings-sheet-filled-1100`: 754, 1093, 1335, 1674), against 208 and 470 with a blank name.
    - So four Sources are cut at 1100 under every Q1 option: Bar mass, Longitudinal lap, Ring lap and Bottom cover. With a blank name, 2 are cut under A and B, and 1 under C.
    - A workbook in use has a name, but every Design and Detailing picture has a blank one. So no picture shows the Source that a real workbook gets.
    - The page says "a sentence never moves a column" (`build.py:343-344`). A title does, and the page does not say so.
  - **What the owner sees.** Q1's three pictures show the Drawing sheet section, whose rows have no Source, and the short Sources at the end of Detailing. Not one Source differs between the three pictures. The page gives no count.
  - How wide Unit and Value may grow is a question of how the interface behaves. By the skill's stage 6, the study answers it and the owner reviews the answer. Here the answer is left inside Q1's costs, as N1 found in round 2.
- **Evidence:**
  - Gridlines in the light captures:
    - A at 1100: 754, 962, 1204, 1674; A at 600: 274, 478, 720, 924.
    - B at 1100: 972, 1183; B at 600: 492, 703.
    - C at 1100: 962, 1130; C at 600: 482, 650.
  - A's dark captures give the same gridlines, in every state I measured.
  - I measured each Source's width from its ink where it is drawn whole, and set the rest in the same font (Microsoft Sans Serif at 16.5 px). The two agree within 1 %: Bar mass is 435 px set and 439 drawn, and Cover is 294 and 291.
  - A Source has its column less 6.5 px for its text, calibrated on the drawn cuts.
  - Cut at 600 under A, with 197.5 px of room:
    - Steel density's "Nominal density of steel bars", 202 px;
    - Bar mass, 435; Minimum lap, 285;
    - Longitudinal lap, 666; Spiral lap, 242; Ring lap, 509;
    - Cover, 294; Bottom cover, 404; Minimum clear spacing, 234;
    - Position tolerance, 204; Verticality tolerance, 234; CSL tube diameter, 204; Maximum spacer level spacing, 212.
  - Cut at 600 under C, with 267.5 px of room: Bar mass, Minimum lap, Longitudinal lap, Ring lap, Cover and Bottom cover.
- **Fix:**
  - The study settles Source's share and draws it, before Q1 is asked. There are two ways:
    - (a) Bound Unit as Value is bounded: no wider than its units and its lists' widest choice. A single choice wider than that wraps at its own spaces, and its row grows. Rows now grow, so round 2's N1 does not come back; but check where each wording breaks. Q1's A then costs one row of two lines, and no Source.
    - (b) Keep a single choice on one line, and put the counts on the page.
  - Decide whether Project counts toward Value: mark it as long text, or keep it and say so.
  - On Q1, give each option's Source in numbers: the Sources cut at 600 and at 1100, with a blank name and with a named project. Draw Design or Detailing at 600 for each option.
  - Draw Design and Detailing at 1100 with the Drawing sheet's texts filled in.
  - Correct "at the smallest size" (`build.py:205-206`, `:210-211`; `stage4-r3.md:11`) and "a sentence never moves a column" (`build.py:343-344`).

**F2. Through the clipboard, the record's editor now takes characters that nobody sees.** Axes 3, 5 and 6.

- **(a) A paste brings its line break.**
  - **Where:**
    - `TableRecord.cs:577-583` (ShowEditor); `:611` and `:616` (EndTyping).
    - `:639` and `:757`: every text value wraps, so its editor is DataGridView's multi-line box.
    - `TableEditor.Input.cs:234`: a text column keeps its text as typed.
  - **What is wrong:**
    - `AcceptsReturn = false` stops the Return key only. A multi-line Windows edit box takes every line break that a paste brings.
    - Excel puts a copied cell on the clipboard with a line break at its end, and it quotes a cell that holds a line break. The platform's own reading of Excel's clipboard deals with both (`ClipboardBlock`, `TableEditor.Input.cs:245-250`). The record's editor takes the clipboard as it is: `TableRecord.cs` has no paste of its own.
    - So F2, Ctrl+V of a copied "C40", then Enter writes "C40" and a line feed to Excel. EndTyping turns the CRLF into LF (`:611`), and `Typed` keeps it.
    - This reaches every text value: Concrete grade, Slump, Steel grade, Piling method, Pile tests, Bar sizes, Project, the three names and the notes.
      - A two-line text pasted into Project keeps its break. The core trims only the ends (`PileInput.cs:271`), so the title block gets it.
      - A copied Project notes cell comes in whole, inside Excel's quotes. On main it comes in as its first line, with Excel's opening quote. That is wrong too, so the fix belongs to the record's paste.
    - A trailing line feed shows nowhere, in the record or in Excel, so nothing tells the user.
    - Main's editor is one line, because the record's cells do not wrap there (`TableEditorColours.cs:228`, applied at `TableRecord.cs:204`). A one-line Windows edit box pastes up to the first line break, so a copied "C40" arrives as "C40".
    - So two claims hold for typing, and not for paste: the dispositions' "this keeps main's behaviour", and the page's "No value takes a typed line break in the window … as today" (`build.py:346-347`).
  - **Fix:**
    - Read a paste into the record's editor as the grid reads one (`ClipboardBlock`): one cell, unquoted, without its final line break.
    - In a column that is not long text, keep no line break: stop at the first, as main's box did.
    - Add the paste to the keyboard walk, and a test that pastes "C40" with Excel's line break.
- **(b) A choice copied from Unit is refused.**
  - **Where:**
    - `TableRecord.cs:184`: UnitOf puts U+00A0 into the cell's value.
    - `ColumnSpec.cs:154-157`: FindChoice.
    - The record's grid copies a cell with Ctrl+C: CellSelect at `TableRecord.cs:467`, and no ClipboardCopyMode is set.
  - **What is wrong:**
    - Unit shows the other choices so that the user knows them, and Ctrl+C copies one with its no-break spaces.
    - Pasted into Value's editor or into Excel, it is none of the choices. FindChoice trims the ends and compares by ordinal, so a U+00A0 inside a choice does not match its space.
    - The refusal then quotes a text that looks exactly like the choice.
    - In round 2, the Unit cell held plain spaces, so this is new.
  - **Fix:** either of these:
    - keep U+00A0 out of the copied text, by overriding `RecordGrid`'s clipboard content;
    - or let FindChoice read U+00A0 as a space. FindChoice is the one rule for choices, and a text pasted from a web page brings the same character.
- **Evidence:**
  - From the code and DataGridView's reference source. Nothing was run, as the brief asks.
  - That a one-line edit box cuts a paste at its first line break is the Windows edit control's known behaviour. I have not tried it here.

**F3. #1534 merged after the mock was drawn, into the place where #1132's Design rows go.** Axes 10 and 5.

- **Where:**
  - `modules/rebarx/mbi.rebarx.ui/RebarXSettings.cs:93-105`: the mock's ten Design rows, after Embedment.
  - On main at `0009a1c4`, `RebarXSettings.cs:92-96`:
    - Embedment;
    - then "Bars past zone change", whose Source is "Default: the design drawing's zone end";
    - then "Length past zone change".
  - `stage4-r3.md:143`, which says #1534 is "open; the coordinator holds its merge".
  - Every Design picture.
- **What is wrong:**
  - #1534 merged as `0009a1c4` at 21:09 (+03:00). That is 17 minutes after the mock's head `e0c5d236` (20:52), and after its captures.
  - Its two rows take the place where the mock puts #1132's Design rows. Both changes also add Settings columns at the end of the table (main's `RebarXTables.cs:207-212`).
  - So every Design picture shows a section that main no longer has. Nothing decides the order of the twelve rows after Embedment.
  - The merge changes five of the mock's files: `Inputs.cs`, `PileScheduleBuilder.cs`, `PileInput.cs`, `RebarXSettings.cs` and `RebarXTables.cs`. The core PR and the UI PR will meet them.
  - Its Source is about 271 px wide. At 600 it is cut under A and B, and under C by about 3 px. F1's counts must include it.
- **Evidence:**
  - `git log --first-parent origin/main`: `0009a1c4`, "Merge pull request #1534".
  - `git diff --stat 0009a1c4^1 0009a1c4` on the mock's files.
  - `git show origin/main:modules/rebarx/mbi.rebarx.ui/RebarXSettings.cs`.
- **Fix:**
  - Rebase the mock on today's main.
  - Place #1132's ten Design rows against #1534's two, and say why under "Where each value goes".
  - Capture the Design states again.
  - Update the collisions:
    - #1534 has merged.
    - #1519 and #1515 are still open.
    - Main has changed nothing in `platform/mbi.platform/Window/Table/` or `platform/mbi.platform/Editing/` since the mock's base.

### Optional

**F4. A section whose rows all wrap does not grow.**
- **Where:** `TableRecord.cs:762-768`.
- **What is wrong:**
  - The height of one line is taken as the section's shortest row (`preferred.Min()`), and a row grows only when it is taller than that.
  - In a section of one row that holds a wrapped text, or in one whose every row wraps, no row is taller than the shortest.
  - So each row keeps the template's 42 px, and its text is clipped with no "…".
- **Evidence:**
  - This is from the code. Each of RebarX's three sections holds a row of one line, so no picture can show it.
  - The record is the platform's, so the next module that calls ShowAsRecord with a short section can show it.
- **Fix:** take the height of one line from the font and the cell's padding, not from the section's rows.

**F5. Small inaccuracies on the sheet and the page.**
- **The editor does not wrap exactly as its cell does.**
  - At 1100, the cell breaks the first note after "levels", and the editor breaks it after "levels in" (`settings-sheet-filled-1100` against `settings-notes-editing-1100`). At 600 they agree.
  - "wraps as its cell does" (`stage4-r3.md:65`) and "wrapped as the cell is" (`:39`) could say "wraps within the Value cell".
- **Cited lines.**
  - The walk cites `TableRecord.cs:506`, `:471`, `:535`, `:469`, `:432` and `:468`. Those are main's lines at `56112f8b`. In the mock they are `:508`, `:473`, `:537`, `:471`, `:434` and `:470`.
  - The classes' precedent lines, such as row 16's `RebarXSettings.cs:69-71`, are right at `56112f8b`, but not on today's main, where Bottom cover's row is at `:87`.
  - Name the commit the lines are read at.
- **One picture twice.**
  - `piles-platform` is `piles` byte for byte, at both sizes and in both themes: the table fits, so the scroll moves nothing.
  - Drop it, or say so in its caption (`build.py:52`).

## 3. Checked and found fine

- **The fit after a resize.** I checked this from the code. It is not drawn, since each size is a new window.
  - `OnClientSizeChanged` refits (`TableRecord.cs:810-814`).
  - Each fit sets every cell's wrap and every row's height again, from what the cells hold and from the template. So a window resized to a size looks like one opened at that size.
  - Nothing depends on an earlier fill: round 2's leftover WrapMode is gone.
  - Value is now at its cap at 600 under A, and at 1100 once a project has a name, so a change in the client's width moves Value. But Settings is taller than its viewport at both sizes. So the page's scrollbar never comes and goes, and the fit cannot oscillate.
- **Lists in Unit.**
  - Under C at 1100, Ring distribution's Unit wraps to "Even with both ends ·" and "From top". It breaks only after the "·". Its row grows to 61 px, and its value sits in the middle (`cap4-1132-C/RebarX-clay-light-1132-settings-blank-sheet-1100x640.png`, rows 324-385).
  - Under A and B, Unit is wide enough to keep every list on one line.
- **Both themes.** In A's dark captures, the gridlines are those of the light ones at both sizes. I checked new-design, sheet-filled, problems-design, notes-editing, editing, old-top and loading.
- **The long-text mark.**
  - `ColumnSpec`'s new `longText` is false unless a module sets it, so no other table changes. Only Pile tests and Project notes set it.
  - Nothing else decides a record cell's wrap. `WrapMode` is set only in the grids' default (`TableEditorColours.cs:228-229`) and in `TableRecord.cs`.
- **The editor.**
  - An unchanged value commits nothing. ShowEditor turns Excel's LF into the box's CRLF, EndTyping turns it back, and `:616` compares the result with the text the cell showed.
  - `ProjectNotes.Lines` splits on LF, CR and CRLF (`ProjectNotes.cs:21-41`), so the sheet prints the same notes whichever the cell holds.
  - The editor opens inside the Value cell at both sizes, and no column moves (`settings-editing`, `settings-notes-editing`).
- **The new states.**
  - `settings-sheet-filled`, `settings-notes-editing` and `old-piles` are drawn at both sizes in both themes, and each capture was settled.
  - `old-piles` shows Platform blank with no mark, as #1531 says.
  - The sample texts are called samples.
- **Q1's B and C runs** were captured at `e6175f94`. Round 3's last commit changes only the editor's line breaks and the filled state's row, and neither is in `settings-blank-sheet`. So the runs stand for `e0c5d236`.
- **Contrast.**
  - Round 3 changes no colour, brush or theme (`git diff f88795ac e0c5d236`).
  - The one colour pair the new states show is the notes editor's selection: Windows' Highlight, white on (0,120,215), 4.4989:1 in both themes. It is main's, as round 2 measured on `settings-editing`.
  - A grown row draws the same colours as a row of one line.
- **Classes.**
  - Each marker sheet matches the table (`markers.md` against `stage4-r3.md:80-106`). No row is R.
  - The S rows' Supabase lines hold what they are cited for: `copywriting.mdx` `:40-47`, `:49-62`, `:140-145` and `:231`; `page-section.mdx:16-31`; `table.mdx:57-61`.
  - Row 23's `.claude/mbi-design-profile.md:175-180` is D16.
  - Round 2 could not check row 24's Windows quotation. It is on Microsoft's "Typography in Windows" (updated 2026-07-14), under "Clipping and ellipses": "Clip text, and wrap if multiple lines are enabled." The same page prefers ellipses where a container is not well defined. A record cell, with its gridlines, is well defined.
- **Native-first.** The fit uses DataGridView's own wrap, row heights and editing box, and draws nothing of its own.
- **Collisions other than #1534.**
  - #1519 and #1515 are still open.
  - #1497's `621d2590` builds Bar mass's Source from the density, in the same words, as the sheet says.
- **Not #1132's.** The italic first choice of a blank option and the rule's italic count are main's (rows 17 and 18). The Windows page above leaves italic out of the type ramp. That is a question for the platform, not for this change.

## 4. Not checked

- These are not drawn (`stage4-r3.md:51-58`), so I could not check them: 100 % and 200 %, Excel's tables, tooltips and right-to-left text.
- I checked the keys, the paste and the resize from the code and DataGridView's reference source only. Nothing was run, as the brief asks.
- The Design and Detailing sections have no pictures under B and C, or with a named project. F1's Source widths for them are computed from the measured columns.
- Fluent's table page (round 1's S1) is still not compared.

**What was done with round 3's findings** (-7964026691), word for word:

**#1132 step 3: what was done with stage 5's round 3 (-7963381028), 2026-12-22**

Each should fix returned the proposal to stage 4. The mock is now at `df995a2b`; stage 4's sheet, drawn again, follows this comment.

**F1, should fix: fixed, by the review's way (a). The study settles Source's share, and the page shows the result.**
- **Unit.** Unit is as wide as its widest piece that may not break:
  - a unit, on one line;
  - a list's widest choice;
  - a single choice's widest word.
- **A single choice** keeps its own spaces, wraps at them, and its row grows. A list's choices keep their no-break spaces, so a list still wraps only after a " ·".
- **Project** is a long text, as Pile tests and Project notes are, so a project's name moves no column.
- **Measured** by `measure.py` on the Clay light captures, at 150 %:

  | | Value at 1100 | Unit at 1100 | Source at 1100 | Value at 600 | Unit at 600 | Source at 600 |
  |---|---|---|---|---|---|---|
  | A, C and a named project | 208 | 168 | 544 | 208 | 168 | 274 |
  | B | 218 | 168 | 534 | 218 | 168 | 264 |

  - Round 3 had Unit at 242 under A and 211 under B.
  - B's first choice is the widest value, so Value is 10 px wider under B, and Source 10 px narrower.
- **Q1's other choice:**
  - under A, two lines in Unit: "PILE TYPE <type>" over "(TEST PILE)";
  - under B, two lines;
  - under C, one line.
- **Cut Sources**, by round 3's text widths:
  - **At 600, under every option:**
    - the six round 3 found under C: Bar mass, Minimum lap, Longitudinal lap, Ring lap, Cover and Bottom cover;
    - #1534's Bars past zone change, which is whole at 1100.
  - **At 1100:** Longitudinal lap.
  - **#1132's own Sources** are whole at both sizes, Position tolerance, Verticality tolerance, CSL tube diameter and Maximum spacer level spacing included.
- **The page:**
  - Q1's costs say this. B's 10 px is computed by the builder from the measurement, which it checks: A, C and a named project must agree, and B may move only Value against Source.
  - Each option shows its Drawing sheet and its Design and code.
  - "At the smallest size" and "a sentence never moves a column" are corrected.
- **A named project:** `settings-filled-design` draws Design and code with the Drawing sheet's texts filled in, at both sizes. Its columns are those of a blank name. Detailing shares the record's columns, so it needs no state of its own.

**F2, should fix: fixed.**
- **(a) A paste.** The record's editor reads a paste as the grid reads Excel's clipboard (`Pasted`, through `TableEditor.ClipboardBlock`): one cell, unquoted, without the line break Excel ends it with.
  - A new `ColumnSpec.Lines` marks a text of lines. Only Project notes set it, and only they keep a pasted text's lines.
  - Any other value stops at the first line break, as main's one-line box did. So Project, now a long text, still takes no line break.
  - `PasteReader` takes WM_PASTE (Ctrl+V and the box's menu) and Shift+Insert.
  - The keyboard walk adds the paste.
  - The UI PR's tests will paste:
    - "C40" with Excel's line break;
    - a quoted cell;
    - a plain text of several lines, into Project notes and into Project.
- **(b) A copied choice.**
  - A single choice in Unit keeps plain spaces now (F1), so a copied one is the choice.
  - `FindChoice` reads a no-break space as a space. So a choice copied from a list in Unit, or from a web page, is read as the choice. `FindChoice` is the one rule for choices, so this covers the record, the grid and the core's reading alike.

**F3, should fix: fixed.**
- **The merge.** Today's main is merged into the mock (`2f4f4258`; main at `09ad5958`).
- **Design and code.** #1534's Bars past zone change and Length past zone change keep their places after Embedment, and #1132's ten rows follow them. So no row that is there already moves, and the specification's values, from the materials to the testing, follow the code's bar rules as one block. The Settings table's columns go the same way: #1534's two, then #1132's.
- **The vectors** are main's: the mock never changed them.
- **Every state is captured again.**
- **Collisions:**
  - #1534 has merged as `0009a1c4`, and #1515 as `09ad5958`.
  - #1519 is still open, as a draft, on `TableRecord.cs`.
  - #1377's part 2 (commit `0932fddc` on `claude/1377-rebarx-looks`, not pushed when it told me) changes `RebarXDerived.cs`. The UI PR adds Pile types' CSL tube count fallback there, and builds on that change once it merges.

**F4, optional: fixed.** Each row is measured on one line against itself, every cell unwrapped, and then with its wraps. It grows only when a wrap makes it taller.

**F5, optional: fixed.**
- The sheet says "wraps within the Value cell".
- The sheet's line numbers are the mock's, at its head.
- `piles-platform` is dropped: it was `piles` byte for byte.

**Filed:** nothing new.

**Round 4** (-7965342838), word for word:

## #1132 step 3, stage 5 round 4: independent review of the mock-up at `df995a2b`

I did not draw this mock-up. I read the brief, the skill `mbi-design` (stage 5, eleven axes), the profile `.claude/mbi-design-profile.md`, and the record in `page-1132/record/`: stage123.md, answers.md, review-r1.md to review-r3.md, dispositions-r1.md to dispositions-r3.md (-7964026691) and stage4-r4.md (-7964027656). I read the mock's diff against main (`git diff origin/main...HEAD -- . ':!tests'`) and the files it changes, `build.py`, `measure.py`, `measure.json` and `shots.json`. I looked at the composed pictures and measured the raw captures in `cap4-1132-A`, `-B`, `-C` and `-Abefore` with small read-only scripts. I ran no build, gallery or test, opened no window and posted nothing.

Pixel numbers are raw capture pixels at 150 %. At 1100 the four columns run from x 530 to 1674 (1144 px). At 600 they run from 51 to 924 (873 px).

**In short**

- Round 3: F1 to F5 are fixed as dispositions-r3.md says, for every state the mock draws. F5's line numbers are half fixed: the class table still cites main's lines (R4-7).
- Rounds 1 and 2 still hold.
- New: no must fix, 3 should fix and 4 optional.
  - **R4-1.** Round 4's fit holds only while every list shows its first choice. A pick from Excel's list, Q1 A's other title, or a refused title moves Unit or Value. Sources that the record says stay whole are then cut, #1132's own among them, and Q1's costs leave this out. None of these states is drawn.
  - **R4-2.** A list in Unit can break before its "·", so the next line opens with the dot. This is drawn at both sizes and in both themes, and the code and the page say the opposite.
  - **R4-3.** The editor's paste reads the clipboard twice, with no guard. A busy clipboard makes a paste do nothing and say nothing. The grid refuses the same case with words.
- Each should fix sends the proposal back to stage 4, as round 3's did.

### 1. Round 3, finding by finding

| Round 3 | What the disposition says | Verdict | Evidence |
|---|---|---|---|
| F1 (should fix) | Unit is as wide as its widest piece that may not break. A single choice wraps at its spaces. Project is a long text. The widths are measured. | Fixed for every drawn state. It does not hold for states the mock does not draw (R4-1). | `measure.json`, and my own gridline search on the raw captures, give Column 224 (223 at 600), Value 208, Unit 168 and Source 544 / 274 under A, under C and with a project named. Under B they give Value 218, Unit 168 and Source 534 / 264. The gridlines are the same in Clay light and Clay dark (filled-design, sheet-filled, problems-sheet). Q1's other choice takes two lines under A ("PILE TYPE <type>", ink 130 px; "(TEST PILE)", 87 px; row 61 px), two under B (137 px and 52 px) and one under C (117 px). Project wraps within Value, three lines at 1100 (`settings-sheet-filled`), and no column moves. The cut Sources are the ones disclosed: at 600, Bar mass, Minimum lap, Longitudinal lap, Ring lap, Cover, Bottom cover, and Bars past zone change (ink 272 px in a 274 px column, drawn with "…"); at 1100, Longitudinal lap. #1132's own Sources are whole at both sizes; the widest is Verticality tolerance's, ink 236 px. |
| F2 (should fix) | A paste is read through `ClipboardBlock`. Only Project notes keep lines. `PasteReader` takes WM_PASTE and Shift+Insert. A single choice keeps plain spaces. `FindChoice` reads U+00A0 as a space. | Fixed as described. The new code has gaps: R4-3 (should fix), and R4-4, R4-5 and R4-6 (optional). | `TableRecord.cs:857-869` (`Pasted`), `:874-900` (`PasteReader`), `:189` (a single choice keeps its spaces), `ColumnSpec.cs:135` (`Lines`), `:164` (`FindChoice`), and RebarXTables' Notes column, which sets `lines: true`. |
| F3 (should fix) | Today's main is merged in, and #1534's rows and columns come first. | Fixed | `2f4f4258` (parents `e0c5d236` and `09ad5958`). `RebarXSettings.cs:98-99` (#1534's rows), then `:102-112` (#1132's). `RebarXTables.cs:240-241`, then #1132's from `:242`. `PileInput.cs` passes named arguments, so no value lands in the wrong place, and `PileScheduleBuilder.cs` keeps main's `MaxBarsPastZoneChange` beside the new `MaxDiameter`. Since the merge, main has moved to `6c42ab85` through #1566 and #1577, both docs only. `git diff 09ad5958 origin/main` on the mock's paths is empty. #1515 changed nothing under `Window/Table` or `Editing`. |
| F4 (optional) | Each row is measured against itself. | Fixed | `TableRecord.cs:772-792`. In `settings-problems-sheet`, the rows whose Unit takes two lines are 61 px tall (42 + 19) at both sizes. Pile tests' row grows, and the labels sit in the middle of their rows. |
| F5 (optional) | The page's words, the mock's line numbers, and `piles-platform` dropped | Mostly fixed. The class table still cites main's lines (R4-7). | `build.py:374` says the editor "wraps within it". The round 4 list's lines are right: `:745`, `:818`, `:180`, `:857`, `:874`, `ColumnSpec.cs:135` and `:164`. The keyboard walk's lines are right. `shots.json` holds 63 pictures and no `piles-platform`. |

**Rounds 1 and 2 still hold:**
- S7: Verticality tolerance's Source reads "The engineer; blank = 75, for 1:75".
- S8: Piling method has no Source; Over-casting and CSL tube projection read "Blank = 1000 mm".
- S9: Coordinate grid has no Source.
- S10: the headers read "Maximum spacer level spacing" and "Setting-out piles".
- N4: CRLF goes back to LF in `EndTyping`.
- N7: labels sit in the middle of grown rows.
- N8: the loading state is disclosed on the page (`build.py:385-388`).
- N10: the Drawing sheet line keeps today's words.
- N11: the Pile types line ends "0 (none) to 16".

### 2. New findings

#### Should fix

**R4-1. The widths hold only while every list shows its first choice. A pick from Excel's list, Q1 A's other title, or a refused title moves Unit or Value, and cuts Sources that the record says stay whole.** Axes 4, 5, 8 and 9.
- **Where:**
  - `TableRecord.cs:742`: Value counts a choice on one line (`cell.PreferredSize.Width`), and a choice in Value never wraps (`:778-780`).
  - `TableRecord.cs:188` and `:755-756`: a list in Unit joins its choices with no-break spaces, and Unit takes the widest whole choice (`Widest`, `:842-848`). The cap is at `:760`.
  - `TableRecord.cs:747-748` promises: "So a long choice costs its own row a line and no row its Source".
  - The sheet says, at `stage4-r4.md:12`: "No option moves Unit or Source".
  - The page states Q1's costs:
    - A's (`build.py:226`): "no column changes width".
    - B's (`:230-232`): 10 px "on every row".
    - The long-text section (`:370-371`): "a sentence or a title never moves a column".
  - dispositions-r3.md's F1 table says #1132's own Sources are whole at both sizes.
  - Every picture that shows Ring distribution shows it on "From top with bottom ring", and every picture shows Test pile title blank or on its first choice. No state draws another choice, A's other title, or a refused title.
- **What is wrong:**
  - Unit's 168 px comes from the lists' other choices as drawn: "Even with both ends ·" (ink 149 px) sets it.
  - When a pick moves a list's longer first choice into Unit, Unit takes that whole choice. A refused value makes Unit list every choice, with the same effect.
  - Under A, the other title shown in Value widens Value.
  - Either way Source pays on every row, as in round 3's F1, and neither the page nor a picture shows it.
  - Ring distribution is main's list. Picking from it moved nothing in round 3 only because round 3's Unit was 242 px.
- **Evidence:** worked out from drawn ink; the states themselves are not drawn.
  - *Calibration.* A cell needs its ink plus about 18 px. That is the fit's own measure: Bar sizes, ink 190 px, sets Value at 208, and "Even with both ends ·", ink 149 px, sets Unit at 168. A text is drawn whole while its ink is at most about the column's width less 12: in Value, ink runs from x 760 to 956 in a column from 754 to 962.
  - *Source inks,* from the A captures at 1100 (`settings-problems-top`, `-new-design`, `-filled-design`, `-new-detailing`):

    | Row | Ink, px |
    |---|---|
    | Bar mass | 437 |
    | Minimum lap | 286 |
    | Spiral lap | 244 |
    | Ring lap | 511 |
    | Cover | 289 |
    | Bottom cover | 400 |
    | Minimum clear spacing | 231 |
    | Bars past zone change | 272 |
    | Position tolerance | 203 |
    | Verticality tolerance | 236 |
    | CSL tube diameter | 203 |
    | Maximum spacer level spacing | 211 |

    At 600 the cap is (873 − 223 − Unit) / 2.
  - *What each state does:*

    | State (none of them drawn) | Value | Unit | Source at 1100 / 600 | Sources newly cut |
    |---|---|---|---|---|
    | As drawn: every list on its first choice | 208 | 168 | 544 / 274 | None. Longitudinal lap is cut at 1100 and seven are cut at 600, all disclosed |
    | Any option: Ring distribution set to Even with both ends or From top. Unit then shows "From top with bottom ring ·" (ink 178 + 7) | 208 | about 204 | about 508 / 238 | At 1100: Ring lap. At 600: Spiral lap, Minimum clear spacing and Verticality tolerance |
    | A: Test pile title set to its other title, one line in Value (ink 130 + 5 + 87) | about 240 at 1100; 241, the cap, at 600 | 168 | about 512 / 241 | At 1100: Ring lap. At 600: Spiral lap and Verticality tolerance; Minimum clear spacing within 2 px |
    | A: a refused title, such as one typed with the type's own name, the typing A's cost names. Unit shows both titles; "PILE TYPE <type> (TEST PILE) ·" is about 229 px of ink | 208; at 600, 201 (the cap), and Bar sizes wraps to two lines | about 248 | about 464 / 201 | At 1100: Ring lap. At 600: Spiral lap, Minimum clear spacing, Verticality tolerance, Position tolerance, CSL tube diameter and Maximum spacer level spacing: 13 cut, against 7 |
    | B: a refused title, such as one typed with straight quotes, the typing B's cost names | 208 | about 226 | about 486 / 216 | At 1100: Ring lap. At 600: Spiral lap, Minimum clear spacing, Verticality tolerance and Maximum spacer level spacing; Position tolerance and CSL tube diameter at the edge |
    | C: any title, picked or refused | unchanged | unchanged | unchanged | none |

  - Of the Sources newly cut, these are #1132's own: Verticality tolerance (in every state above), Position tolerance, CSL tube diameter and Maximum spacer level spacing.
  - B's other title picked is about 212 px on one line: Value goes from 218 to 212 and nothing is cut. Under C nothing moves.
  - So on Q1's page, only C's cost holds for every title the user can set.
- **Fix:**
  - Make the record keep the promise at `:747-748`: no pick moves a column.
    - In Unit, hold a choice together only when "choice ·" fits the width that the units, the words and the shorter choices set. A longer choice keeps its spaces and wraps at them, its row growing, as a single choice does now (`UnitOf`, `:189`).
    - In Value, let a choice wrap at its spaces as a text does, counted by its widest word.
  - Or, if the owner wants lists unbroken, size Unit from every choice of every list: about 248 under A, 226 under B and 168 under C. Then put that cost on the page; at 600 under A, it is round 3's F1.
  - Either way, draw these at both sizes: Ring distribution on Even with both ends, A's other title, and a refused title under A and under B. Then state Q1's costs from those pictures.

**R4-2. A list in Unit can break before its "·", so the next line opens with the dot. This is drawn at both sizes and in both themes.** Axes 2, 5 and 7.
- **Where:**
  - `TableRecord.cs:47` (`ChoiceSeparator = " · "`).
  - `:185-188` (`UnitOf`: "a list wraps only after a ' ·'") and `:746` (the same rule in `FitColumns`).
  - `:847` (`Widest` measures each choice with " ·" as one piece).
  - `stage4-r4.md:11`, and `build.py:372-374` ("a list's choices wrap after a '·'").
  - Pictures: `clay-light-settings-problems-sheet.webp` and its Clay dark twin, Setting-out piles' row.
- **What is wrong:**
  - The space before the dot is a plain space, so Windows may break the line there. `Widest` measures "choice ·" as one piece, but the drawn text does not keep it whole.
  - With the refused "All piles", Unit reads "Key plan piles · Project", and on the next line "· Type".
  - Ring distribution's "Even with both ends ·" / "From top" breaks after its dot only because that line happens to fill there.
- **Evidence:**
  - At 1100, in `cap4-1132-A/RebarX-clay-light-1132-settings-problems-sheet-1100x640.png`, the row runs from y 626 to 687. The first line's ink runs from x 968 to 1123. The second line opens with the dot at x 968-969, y 667, and "T" starts at x 975.
  - At 600, in `…-600x400.png`, the dot is at x 488-489, y 307.
  - Both Clay dark captures show the same dot in the same places.
- **Fix:** join a list's choices with a no-break space before the dot: U+00A0, then "·", then a space. A list then breaks only after a dot. `Widest` needs no change. Draw `settings-problems-sheet` again.

**R4-3. The editor's paste reads the clipboard twice, with no guard. A busy clipboard makes a paste do nothing and say nothing, and a clipboard emptied between the two reads deletes the selection.** Axes 6 and 11.
- **Where:**
  - The record: `TableRecord.cs:895`, inside `PasteReader.WndProc` (`:890-899`).
  - The grid's own paste:
    - `TableEditor.Input.cs:316-337`: `PasteFromClipboard` catches `ExternalException` and refuses on the cell with `_words.ClipboardBusy`. Its comment reads "never thrown on Excel's UI thread (Rule 6, #932 gate)".
    - `:339-347`: `ReadClipboard` reads once, because "a check first and a read after could find the text gone between them" (#979).
- **What is wrong:**
  - *A busy clipboard.* `Clipboard.ContainsText` and `Clipboard.GetText` throw `ExternalException` when another program holds the clipboard; that is the documented exception of the clipboard's reads.
    - `PasteReader` is a `NativeWindow`. WinForms' window callback catches an exception from its `WndProc` and hands it to `NativeWindow.OnThreadException`, which does nothing unless overridden ("When overridden in a derived class, manages an unhandled thread exception").
    - So the paste does nothing and says nothing, where the grid says why. Under a debugger, the callback lets the exception through on Excel's thread.
  - *The race.* The code checks, then reads. If the text goes between the two, `GetText` returns an empty string, and `SelectedText = ""` deletes what the user had selected.
  - Neither case has a state, words, or a line in the keyboard walk.
- **Evidence:** read from the code, from WinForms' documented clipboard exceptions, and from its reference source for `NativeWindow`. Not run.
- **Fix:**
  - Read once, through the grid's `ReadClipboard` (made internal), inside `try`/`catch (ExternalException)`.
  - On a refusal, leave the box as it is, and show the grid's `ClipboardBusy` words on the row, as `CheckTyping` shows a refusal (`TableRecord.cs:604-618`).
  - Add a busy clipboard to the UI PR's paste tests and to the walk.

#### Optional

**R4-4. Undo cannot take a paste back.** Axes 3 and 11.
- **Where:** `TableRecord.cs:895` (`_box.SelectedText = …`).
- **What is wrong:** WinForms' `TextBoxBase.SelectedText` setter replaces the selection and clears the box's undo buffer (`SetSelectedTextInternal(text, clearUndo: true)`: EM_REPLACESEL, EM_SETMODIFY 0, `ClearUndo`). Neither Ctrl+Z nor Undo on the box's menu can then take the paste back, as they can after a paste in main's box. Escape still drops the whole edit.
- **Evidence:** read from the code and the WinForms source; not run.
- **Fix:** `_box.Paste(text)`. `TextBox.Paste(String)` "sets the selected text to the specified text without clearing the undo buffer".

**R4-5. A tab cuts a one-value paste, and nothing says so.** Axis 6.
- **Where:** `TableRecord.cs:861` (`: block[0][0]`).
- **What is wrong:**
  - A paste into any value but Project notes keeps the block's first cell only. Two cells copied from Excel (C40, a tab, B500B) paste "C40", and the rest goes with no word. A text with a tab, from another program, loses everything after the tab.
  - The grid's editor pastes natively and keeps the tab. Outside its editor, the grid refuses a block that does not fit, with words (`PastePastLastColumn`).
- **Evidence:** read from the code; not run.
- **Fix:** refuse a block of more than one cell in a one-value editor, with words as the grid does past its last column, or keep the text with its tab. Add a test.

**R4-6. F2b's no-break space stops at `FindChoice`.** Axes 5 and 6.
- **Where:**
  - `TableRecord.cs:184`: `UnitOf` compares the shown text with each choice by plain equality.
  - `TableEditor.Record.cs:55-73`: `CommitTyped` writes `Typed(text)` as typed.
  - `TableRecord.cs:665-672`: the record shows the cell through `FormatCell`, as typed.
- **What is wrong:**
  - A choice pasted with no-break spaces passes the check (`ColumnSpec.cs:164`) and is written to Excel with its no-break spaces. This is F2b's own case: a choice copied from a list in Unit, or from a web page.
  - The record then shows the choice, and `UnitOf` finds no choice equal to it, so Unit lists every choice, the shown one too.
  - On Test pile title under A, that puts both titles in Unit: R4-1's refused-title widths.
- **Evidence:** read from the code; not run.
- **Fix:** let `UnitOf` find the shown choice through `spec.FindChoice`, or let the commit write a found choice in the list's own words.

**R4-7. Lines in the record that are out of date.** Axis 5.
- `stage4-r4.md:3` still names stage 5's second round (-7961105501) and its dispositions (-7961218563) as what this drawing answers. Line 1 says "after round 3's review". Round 3's review, its dispositions (-7964026691) and stage 4's third drawing are not named.
- `stage4-r4.md:5` says the line numbers are the mock's at `df995a2b`, but six class-table cites are main's from before the merge:

  | Row | The sheet cites | At `df995a2b` |
  |---|---|---|
  | 1 | `RebarXTables.cs:217` | Now the "40 bar diameters" comment. The "appended last" precedents are at `:230`, `:233` and `:238` |
  | 5 | `Inputs.cs:830-899` | The `…OrDefault` precedent is at `:746`; #1132's are at `:885-930` |
  | 9 | `RebarXTables.cs:241` | Now Length past zone change. On key plan is at `:306` |
  | 11 | `:239-240` | Now #1534's comment and Bars past zone change. Cut-off and Toe are at `:304-305` |
  | 16 | `RebarXSettings.cs:69-71` | Now the Sections doc comment. Bottom cover's Source is at `:90` |
  | 17 | `RebarXDerived.cs:88-91` | Now #1132's own CSL fallback. #1022's `SettingsFallbacks` is at `:95-98` |

- `stage4-r4.md:47` says the before run is at `df995a2b`. Its capture time, 21:59:38, falls before `df995a2b`'s commit at 22:00:25. That commit changes only the filled state's scroll target, which the before run does not draw, so no picture differs.
- `stage4-r4.md:151` and dispositions-r3.md:59 say #1377's part 2 is an unpushed commit.
  - It is now PR #1562: ready, not a draft, and stacked on #1519's branch.
  - It adds `FallbackKind.Derived` on main's `RebarXDerived.cs:80`, the line just before the CSL tube count fallback that the mock adds (`:82-90`). So the two conflict as text, and the CSL fallback will need a kind of its own.
  - The page's "in italics" (`build.py:359`) may change with #1377's looks.
- #1582 (opened 22:09, ready) is not in the collision list. It changes `Inputs.cs` and `PileScheduleBuilder.cs`.
  - Its hunks sit at least 6 lines from the mock's.
  - It adds a `PilePreferences` parameter that main's `PileInput.cs` does not pass, so the parameter is optional and the mock's named arguments are untouched.

### 3. Checked and found fine

- **The fit as drawn:**
  - `measure.json` agrees with my own gridline search on the raw captures.
  - `build.py:208-217` asserts that A, C and a named project match, and that B moves only Value and Source, by 10 px at both sizes.
  - The sizes are the same in Clay light and Clay dark for `settings-filled-design`, `settings-sheet-filled` and `settings-problems-sheet`.
- **The new state `settings-filled-design`:** #1534's first row is at the top. Its columns are the blank state's at both sizes. "One lap · Typed length" fits on one line in a 168 px Unit (ink to x 1123).
- **Q1's runs B and C:** they hold `settings-new-design` and `settings-blank-sheet`, light and dark. They were captured after `6060f12c`. The later commits, `1e702b8b` (Notes' lines flag and a rename) and `df995a2b`, change nothing those runs draw.
- **After a resize:** `OnClientSizeChanged` runs `FitColumns` (`:903-907`). A narrower record only wraps more and grows rows, so it cannot loop.
- **The editor's keys:**
  - Ctrl+V and the box's menu reach WM_PASTE, and Shift+Insert reaches WM_KEYDOWN; Insert is not a key the grid takes.
  - Enter, Shift+Enter and Ctrl+Enter add no line break. The box does not accept returns, and `DataGridViewTextBoxEditingControl` takes Shift+Enter only when the box is multiline and accepts returns.
- **The paste's reading:**
  - `ClipboardBlock` unquotes only an Excel-style quoted cell, and drops the line break that ends a copy.
  - Only Project notes set `Lines`. Project and Pile tests are long texts without lines, as the page says.
- **The no-break-space read:** `FindChoice` serves `TableReading.cs:226` and `:298` and the options' reading in `RebarXTables.cs`, as the disposition says.
- **The merge:**
  - Main merged in cleanly, as F3 above shows.
  - Open PRs on the mock's files are #1519 (draft, `TableRecord.cs`), #1562 and #1582; see R4-7.
- **Markers:** the seven marked states' markers match the sheet's marker table, element for element.
- **Contrast:** no colour is new in round 4. The wraps, the narrower Unit and the filled states use colours that round 2 measured, so there is nothing to measure again.
- **The loading state:** its columns differ from the loaded ones. Round 2 raised this as N8, and the page discloses it (`build.py:385-388`).

### 4. Not checked

- No window, gallery, build or test was run, by the brief.
- Paste, undo and key behaviour come from the code and from documented WinForms and Windows behaviour. None of it was tried.
- R4-1's numbers are worked out from drawn ink (about ±3 px). The states themselves are not drawn.
- Excel's own tables: they are checked in the coordinator's Excel pass.
- The built page's HTML: I read `build.py`, not its output.
- A screen reader.

**What was done with round 4's findings** (-7966465997), word for word:

**#1132 step 3: what was done with stage 5's round 4 (-7965342838), 2026-12-22**

Each should fix sent the proposal back to stage 4. The mock is now at `0a81c0a5`. Stage 4's sheet, drawn again, follows this comment.

**Main merged again.** While this round was drawn, #1519 merged as `258718ad`.
- The record's values now take their kinds' looks: a blank option shows its first choice in italics with «↓».
- The mock holds it (`8cbba13e`), and Value counts the mark.
- Main also brings #1584 (the core's zone marks) and documentation pages.
- Every state was captured again at `0a81c0a5`.

**R4-1, should fix: fixed, the review's first way. No pick moves a column.**
- **Unit's width** comes from the table's columns, never from the values shown:
  - every unit, on one line;
  - every list's other choices whole, as a new project shows them (the choices after the first);
  - every word of every choice.
- **A choice that does not fit Unit** keeps its spaces and wraps at them, and its row grows. Such a choice is, for example, a list's first, which Unit shows only after a pick or a refused value. A choice that fits stays whole.
- **Value** counts a choice as its first, the value a new project shows: upright as typed, or in italics with its «↓» as a blank shows it since #1519. A pick wider than Value wraps at its spaces, and its row grows.
- **Measured**, by `measure.py` on the Clay light captures:
  - Unit is 168 px under every option.
  - Under A and C, Value is 209 px, and Source is 543 px at 1100 and 273 px at 600.
  - Under B, Value is 237 px and Source 515 and 245 px. B's first title, in italics with its «↓» as a blank shows it, is the widest value. So B now costs 28 px at both sizes, where round 4 measured 10.
  - Those 28 px cut three Sources under B that A and C show whole. At 600 they are Spiral lap's and Verticality tolerance's, which is one of #1132's own. At 1100 it is Ring lap's. B's own captures show each cut beside A's.
  - The column no longer changes between a blank title and a typed one.
- **Drawn** at both sizes, in both themes:
  - `settings-picked-detailing`: Ring distribution on Even with both ends. Unit lists the two other choices on two lines, the first wrapping at its spaces.
  - `settings-picked-sheet`, under each option, with the other title picked:
    - under A it takes two lines in Value, broken inside (TEST PILE);
    - under B and C it fits on one line.
  - `settings-refused-sheet`, under each option, with a title typed as the option lets a user mistype it: under A with P3 in place of <type>, under B with straight quotes, under C as "Test pile". Unit lists both titles: on three lines under A and B, on two under C.
- **Checked:** each of these states has the columns of its option's Design and code at both sizes. `build.py` asserts it and writes no page otherwise.
- **The page:** Q1's costs now say what each option costs when its other title is picked and when a title is refused.
- **The loading state:** its columns are now as wide as once the values are read (209, 168 and 543 px at 1100). Unit counts the table's columns, and here Value's widest value is a choice, which loading counts too. In round 4, Value was 155 px while loading.

**R4-2, should fix: fixed.** A no-break space holds each list's dot to the choice before it (`ListEnd`), so a list breaks only after a dot. In `settings-problems-sheet`, Setting-out piles now reads "Key plan piles ·" on its first line and "Project · Type" on its second, at both sizes.

**R4-3, should fix: fixed.**
- The paste reads the clipboard once, through the grid's own read (`TableEditor.ReadClipboard`, made internal), inside a catch of `ExternalException`.
- When another program holds the clipboard, the box stays as it was. The row shows the grid's words for it in the error's colour (`ClipboardBusy`, pending #296), as CheckTyping shows a refusal, until the editor closes. The keyboard walk says so.
- The UI PR's tests will paste with a busy clipboard.
- The record announces neither a typed refusal nor this one. Main's CheckTyping is included in that, so it is filed as #1610.

**R4-4, optional: fixed.** The paste goes in through `TextBox.Paste`, which keeps the box's undo, so Ctrl+Z takes it back.

**R4-5, optional: fixed, the review's second way.** A one-value paste keeps the block's first row whole, its cells apart by a tab. That is what main's one-line box did with them: a single-line edit keeps the tabs and stops at the first line break. Within that row nothing is dropped unseen: the tabs stay in the value, and the check then says what is wrong with it. Rows after the first are left out, as a one-line box leaves them.

**R4-6, optional: fixed.** `UnitOf` finds the shown choice through `FindChoice`. The commit still writes what was typed, as the grid's does.

**R4-7, optional: fixed in stage 4's sheet:**
- its third line names the rounds this drawing answers;
- the class table's citations are the mock's at its head (rows 1, 5, 9, 11, 16 and 17);
- the runs' head is right;
- the collisions are current: #1519 and #1584 merged, #1562 now on main, #1582, #1595, #1599 and #1601.

**Filed:** #1610.

**Round 5** (-7968035777), word for word:

## #1132 step 3, stage 5 round 5: independent review of the mock-up at `0a81c0a5`

I did not draw this mock-up. What I read:
- the brief, the skill `mbi-design` (stage 5, the eleven axes) and the profile `.claude/mbi-design-profile.md`;
- in `page-1132/record/`: stage4-r5.md, dispositions-r4.md and review-r4.md, and the earlier reviews for their measured contrasts;
- the mock's diff against the main it holds (`git diff 258718ad 0a81c0a5`, tests left out: 12 files) and the files it changes;
- `build.py`, `measure.py`, `measure.json`, `shots.json`, each capture folder's `capture.json`, and the dry page's `question.json`.

I looked at the pictures named below and measured the raw captures with my own scripts: gridlines, ink extents and colours.

Git and GitHub were only read: `log`, `show`, `diff`, `merge-tree` in its three-tree form (which writes nothing), `ls-remote`, `gh pr view`, `gh pr list` and `gh issue view`. I ran no build, no test and no gallery, and posted nothing. While looking I wrote two crops and a file list to the scratchpad; I have deleted them, and this report is the only file left.

Pixel numbers are raw capture pixels at 150 %. At 1100 the four columns run from x 530 to 1674; at 600, from 51 to 924.

**In short**

- **Round 4:** R4-1 to R4-7 are fixed as dispositions-r4.md says. R4-3 leaves a small residue (R5-4), and one line R4-7 fixed still holds round 4's number (R5-7). The earlier rounds still hold.
- **Q1's costs** are true as written. I checked each number and line count against the pictures, and B's "three Sources" against every row of Settings.
- **New:** no must fix, 2 should fix and 5 optional.
  - **R5-1.** The CSL tube count is drawn as an inherited value. #1562 merged on main 87 seconds after the mock's head. It applies the owner's #1377 Q1 A answer: a count that is worked out looks derived. The page asks the owner to confirm the count as drawn.
  - **R5-2.** Main has moved past the mock since it was drawn, and a new draft touches the mock's files:
    - #1562 conflicts with the mock as text, and adds a legend line above the pages drawn;
    - #1602 gives Bar shape reference a second edition, so every Settings picture of that row is out of date;
    - #1626 (a draft) replaces Cut length rounding with a check box, and changes `TableRecord.cs`.

    The sheet's collisions predate all three.
- Each should fix sends the proposal back to stage 4.

### 1. Round 4, finding by finding

| Round 4 | What the disposition says | Verdict | Evidence |
|---|---|---|---|
| R4-1 (should fix) | Unit's width comes from the table's columns. A choice that does not fit wraps at its spaces. Value counts a choice as its first, with #1519's «↓». Picked, refused and loading states are drawn and asserted. | Fixed. | **Code:** `TableRecord.cs:804-826` sets Unit from the schema; `:827` is the cap; `:828-838` holds a choice whole where it fits, except while loading; `:791-803` with `FirstChoice` (`:935-944`) sets Value; `:856-859` wraps choice and text rows. **After a resize,** `:1018-1022` fits again. Unit does not depend on the width, so one pass settles. **Pixels:** my own gridline search on every capture, Clay light (217,216,213) and Clay dark (65,65,62). Under A and C, in every state (picked, refused, editing and loading included), the columns are at x 530, 754, 963, 1131 and 1674 at 1100 (Value 209, Unit 168, Source 543), and at 51, 274, 483, 651 and 924 at 600 (209, 168, 273). Under B, in its four states and in `cap5-1132-Btop` and `cap5-1132-Bdesign`, they are 237, 168, 515 and 237, 168, 245. Dark matches light for each option and size. Loading equals loaded; round 4 measured Value at 155 while loading. **`build.py`** asserts three things: A = C = a named project at each size; B moves only Value and Source, by the same 28 px at both sizes; each picked and refused state equals its option. |
| R4-2 (should fix) | A no-break space holds each dot to the choice before it. | Fixed. The page's sentence about it says more than the code does (R5-3). | `TableRecord.cs:52` (`ListEnd`, a no-break space and "·"), `:54`. `settings-problems-sheet`, light and dark, both sizes, reads "Key plan piles ·" then "Project · Type". No Unit line in the pictures I looked at starts with a dot. |
| R4-3 (should fix) | The paste reads the clipboard once, guarded, through the grid's read. The row shows the grid's words in the error's colour until the editor closes. #1610 is filed. | Fixed. A refusal outlives a later paste that works (R5-4, optional). | `PasteReader` (`:973-1015`) calls `ReadClipboard()` inside `catch (ExternalException)` (`:1005`), then `_box.Paste(...)` (`:1010`). `TableEditor.Input.cs:344` is `ReadClipboard`, now internal: `Clipboard.GetText()`, which retries as the grid's paste does. `RefusePaste` is at `:643-651` and `ColourProblems` at `:421-422`. `ClipboardBusy` is pending #296. The refusal takes `_colours.Error`, the colour `settings-refused-sheet` draws a refused title in: (127,44,40) in light and (238,136,132) in dark at 600, measured in round 1 at 8.69:1 and 6.13:1. Only tests listen to the grid's `PasteRefused` event, so nothing is lost when the record does not raise it. #1610 is open. |
| R4-4 (optional) | `TextBox.Paste` keeps the box's undo. | Fixed. | `:1010`. |
| R4-5 (optional) | A one-value paste keeps the block's first row whole, with its tabs, as main's one-line box does. | Fixed, the review's second way. | `Pasted` (`:954-968`): a column without lines takes `string.Join("\t", block[0])`, cut at its first line break. |
| R4-6 (optional) | `UnitOf` finds the shown choice through `FindChoice`. | Fixed. | `UnitOf` (`:185-201`) uses `spec.FindChoice(CellValue.FromText(shown)) ?? shown`. `EndTyping` still commits what was typed (`:653-675`). |
| R4-7 (optional) | The sheet names the rounds it answers, cites the mock's head, and lists current collisions. | Mostly fixed. One line still holds round 4's number (R5-7), and the collisions went stale after the drawing (R5-2). | At `0a81c0a5` the class table's citations point where they say: row 1 (`RebarXTables.cs:230`, `:233`, `:238`), row 5 (`Inputs.cs:885-930`), row 9 (`RebarXTables.cs:306`), row 11 (`:126-127`, `:304-305`) and row 16 (`RebarXSettings.cs:90`). So do the sheet's `TableRecord.cs` lines (`:52`, `:185`, `:191`, `:453`, `:490`, `:492`, `:529`, `:558`, `:643`, `:791`, `:804`, `:828`, `:856`, `:935`, `:954`, `:958`, `:1010`), `TableEditor.Input.cs:344` and `RebarXScenarios.cs:468`. The exception: `stage4-r5.md:58` cites `ShowCellToolTips` at `TableRecord.cs:475`, its line at `df995a2b`; it is now `:489`. The head is right: `0a81c0a5`, holding main `258718ad`, merged as `8cbba13e`. |

**The earlier rounds still hold:**
- S7: Verticality tolerance's Source reads "The engineer; blank = 75, for 1:75" (`RebarXSettings.cs:108-109`, drawn in `settings-new-design`).
- S8: Piling method has no Source (`:105`). Over-casting's and CSL tube projection's read "Blank = 1000 mm" (`:106`, `:112`).
- S9: Coordinate grid has no Source (`:135`).
- S10: the headers read "Maximum spacer level spacing" (`RebarXTables.cs:152`) and "Setting-out piles" (`:256`).
- N4: `EndTyping` turns CRLF back into LF (`TableRecord.cs:660`).
- N7: labels sit in the middle of grown rows. In `settings-refused-sheet` at 1100, under both A and B, a 61 px row has 25 px above its label and 21 px below it; an 81 px row has 35 and 31.
- N8: the page discloses the loading state (`build.py:405-410`).
- N10: Drawing sheet's line keeps today's words (`RebarXSettings.cs:36`).
- N11: Pile types' line says a typed count is 0 (none) to 16 (`RebarXTables.cs:270`).

### 2. New findings

#### Should fix

**R5-1. The CSL tube count is drawn as an inherited value. The owner's #1377 Q1 A answer, as #1562 now applies it on main, gives a worked-out count the derived look, and the page asks the owner to confirm the count as drawn.** Axes 1, 5 and 10.

- **Where:**
  - `modules/rebarx/mbi.rebarx.ui/RebarXDerived.cs:82-90`, the mock's CSL fallback;
  - the states `pile-types` and `marked-pile-types`, and marker 2 of `marked-pile-types`;
  - `stage4-r5.md:139` (row 18) and `:156`;
  - the page's third question ("the italic CSL count").
- **What is wrong:**
  - **The default.** The fallback passes no kind, so it takes `BlankFallback`'s default, `FallbackKind.Inherited` (`platform/mbi.platform/Window/Table/TableEditorParts.cs:183`). That look is italic, in tertiary-foreground, with «↓».
  - **The definitions.** The platform defines the two kinds at `TableEditorParts.cs:212-219`: Inherited is "Another table's value, taken as it is"; Derived is "A value worked out from another table". The CSL count is not another table's value taken as it is. The core works it out from the row's Diameter (`CslTubes.Count(diameter.Number, null)`, `:88`).
  - **#1562's ruling.** #1562 (merged as `33c58b82`) settles the same question for the count beside it. On main, `RebarXDerived.cs:50-51` reads: "The covers are Settings' values as they are, so they look inherited; the count is worked out, so it looks derived (#1377 Q1 A)". Line `:86` gives Pile count `FallbackKind.Derived`.
  - **Two looks side by side.** Once the mock holds today's main, Pile types shows two worked-out counts in two looks: Pile count in muted-foreground without «↓», and CSL tubes in tertiary-foreground with «↓».
  - **The record leaves it open.** Row 18 says "the look is #1377's", and the collisions line (`stage4-r5.md:156`) says the UI PR's fallback "takes a kind of its own". Neither says which kind. The pictures, and marker 2 ("… inherited (row 18)"), show inherited.
- **Evidence:**
  - `pile-types` and `marked-pile-types` (Clay light) draw the CSL counts "4 ↓" (P1) and "5 ↓" (P4) in the inherited look, beside the Pile counts "2 ↓", "2 ↓" and "1 ↓". #1562 now draws the Pile counts as derived.
  - Main's lines: `git show origin/main:modules/rebarx/mbi.rebarx.ui/RebarXDerived.cs`, lines 50-51 and 86.
- **Fix:**
  - Give the CSL fallback `FallbackKind.Derived` and draw the Pile types states again. If the study holds that the count is inherited, put the two looks side by side to the owner as a choice instead, since that decides against #1377 Q1 A as #1562 reads it.
  - Measure the derived look's contrast from the drawn pixels (italic, muted-foreground).
  - Update marker 2, row 18, the collisions line, and the page's words on the count.

**R5-2. Main has moved past the mock since it was drawn, and a new draft touches the mock's files. The pictures, the measured columns and the collisions describe a main that no longer exists.** Axes 4, 5 and 10.

- **Where:**
  - the mock at `0a81c0a5`, committed at 23:15:38 +0300, holding main `258718ad`;
  - the captures (A's `capture.json`: 20:18:08Z, 23:18 +0300);
  - `stage4-r5.md:150-158`, the collisions;
  - every picture of Settings and of Pile types.
- **What is wrong.** Since the mock's head, three PRs have merged and main is at `a22f9d24` (`git ls-remote`). One draft has opened:
  - **#1562** (`33c58b82`, 23:17:05 +0300):
    - **A text conflict.** `git merge-tree 258718ad origin/main HEAD` gives one conflict, in `RebarXDerived.cs`. #1562 changes the last line of the Pile count fallback to add `FallbackKind.Derived`, and the mock inserts its CSL fallback right after that line.
    - **A legend line.** It puts «Typed · Inherited ↓ · Derived» above every RebarX page whose grids or records show inherited or derived values (`RebarXContent.cs:342-348` and `TableView.cs:139-164` on main). That is above Settings wherever blank options show, and above Pile types. No picture has it, and at 600 × 400 it takes about a line from the rows that show.
    - **Pile count derived** (R5-1).
  - **#1602** (`46dcc895`, 23:33:39 +0300), BS 8666:2020 beside 2005:
    - **A second choice.** Bar shape reference gains a second choice, and 2020 becomes the choice of a new project and of a blank (`Inputs.cs`, `BarShapeReference`; on main the names are "BS 8666:2020" and "BS 8666:2005", `Results.cs:45-53`).
    - **Out-of-date pictures.** Every Settings picture with that row shows "BS 8666:2005" alone. Once main is merged, Value will show "BS 8666:2020" (in italics with «↓» where blank) and Unit "BS 8666:2005".
    - **The widths.** By the mock's rule, a two-choice list counts only its words in Unit (`TableRecord.cs:821-822`), and the edition is narrower than Value. So no width should move, but that needs measuring.
    - **The core files.** #1602 also changes `Inputs.cs` and `PileScheduleBuilder.cs`, which the mock changes. They merge as text; I did not build them.
  - **#1601** (`a22f9d24`): documentation only.
  - **#1626** (a draft, opened at 20:32Z), "round as BS 8666 says, a box beside the code" (#1556):
    - **Shared files.** It changes 7 of the mock's 12 files, among them `TableRecord.cs`, `RebarXSettings.cs` and `RebarXTables.cs`.
    - **A drawn row replaced.** It replaces Cut length rounding, a two-choice list the mock draws in Detailing and fabrication, with a TRUE or FALSE row placed right after Bar shape reference.
    - **A new kind of value.** It teaches the record a Boolean value, drawn as a `DataGridViewCheckBoxCell`. The mock's `FitColumns` measures Value by choice, text or `PreferredSize`, and Unit by the schema's lists. A check box row is a new case for both, whichever PR merges second.
  - **The sheet's collisions** (`stage4-r5.md:156`) still call #1562 open, and name neither #1602 nor #1626. #1582 (ready) and the drafts #1595 and #1599 are still open, as the sheet says.
- **Evidence:**
  - `git log --first-parent 258718ad..origin/main` lists `33c58b82`, `46dcc895` and `a22f9d24`.
  - `gh pr view` shows #1562 merged at 20:17:05Z and #1602 at 20:33:39Z.
  - `gh pr list --state open`, matched against the mock's files, finds #1626 touching `Inputs.cs`, `PileScheduleBuilder.cs`, `PileInput.cs`, `RebarXSettings.cs`, `RebarXTables.cs`, `TableRecord.cs` and `RebarXScenarios.cs`.
- **Fix:**
  - **Merge main.** Merge today's main into the mock. Keep #1562's `FallbackKind.Derived` on Pile count, and give the CSL fallback its kind (R5-1).
  - **Capture again.** Capture every state again, with the legend line and the two editions.
  - **Measure and assert.** Measure the columns again with `measure.py`, and keep `build.py`'s asserts. Assert Q1's line counts and B's three cut Sources the same way, since they are typed on the page today and a new capture can move them.
  - **Update the collisions.** #1562 and #1602 are merged, and #1626 is open.
  - **Agree an order with #1626's session.** Whichever PR merges second fits its rows to the other's record, and draws Detailing and Design and code again.

#### Optional

**R5-3. Two sentences on the page, and the same lines in the code and the record, claim more than the fit does.** Axes 5 and 7.

- **Where:**
  - `build.py:389-392`, the paragraph on long texts;
  - the comment at `TableRecord.cs:804-809`;
  - `stage4-r5.md:8`, `:12` and `:145` (row 24);
  - dispositions-r4.md, under R4-1 and R4-2.
- **What is wrong:**
  - **"Every list's other choices whole."** The page says: "Unit takes its width from the table's columns: every unit, every list's other choices whole, and every word." The code holds a list's other choices whole only when there are two or more of them: `if (others.Count > 1)` (`TableRecord.cs:822`). A two-choice list's other choice counts only by its words, and wraps when it is wider. Q1 A's cost on the same page says exactly that: "Its other choice takes two lines in Unit". As written, the paragraph says A has no such cost.
  - **"Only after a “·”."** The page says: "a list wraps only after a “·” (the last picture: Ring distribution on Even with both ends)". The picture it cites shows Unit as "From top with bottom" over "ring · From top", so the list breaks inside its first choice. What `ListEnd` guarantees is narrower: no line starts with a "·".
- **Evidence:**
  - `TableRecord.cs:821-823`.
  - `settings-picked-detailing` (A, both sizes).
  - `settings-blank-sheet`: the Test pile title's row is 61 px (two lines in Unit) under A and B, against 42 px under C, at both sizes.
- **Fix:** in the page, the comment and the sheet, write "every list's other choices whole where the list has three or more choices; a two-choice list's other choice by its words" and "no line in Unit starts with a “·”".

**R5-4. A refused paste's words outlive a later paste that works.** Axes 5 and 6.

- **Where:** `TableRecord.cs:643-651` (`RefusePaste`), `:655` (the only place that clears it) and `:1010`.
- **What is wrong:**
  - After a refusal, the other program may let go of the clipboard. A second Ctrl+V then succeeds and goes into the box, but the row stays in the error's colour, with the busy-clipboard words on its tooltips, until the editor closes. By then the words describe a paste that worked.
  - The grid clears its refusal at the start of every paste (`TableEditor.Input.cs:152`, `ClearRefusal()` in `PasteText`).
  - `stage4-r5.md:78` says "until the editor closes", so the record behaves as designed. The design differs from the grid's.
- **Evidence:** the code above. This cannot be drawn: no capture can hold the clipboard.
- **Fix:** when a read succeeds, clear `_pasteRefused`, give the row back its tooltips as `ShowValue` sets them, and call `ColourProblems`, as the grid does.

**R5-5. Two of B's three cut Sources are named on the page but not shown.** Axes 4 and 8.

- **Where:** Q1 B's cost (`question.json`, and `build.py`'s Q1), and `cap5-1132-Btop`.
- **What is wrong:** the cost names three cut Sources: Spiral lap's and Verticality tolerance's at 600, and Ring lap's at 1100. The page shows only Verticality tolerance's, in B's second picture. The other two are drawn only in `cap5-1132-Btop`, a loading state the sheet keeps for measurement.
- **Evidence:** I compared each row's Source ink under A and under B.
  - **Spiral lap at 600:** under A, 244 px of ink, ending 25 px before the edge. Under B, 234 px, ending 7 px before it with "…".
  - **Ring lap at 1100:** whole under A ("… takes its weld", 27 px to spare); cut under B ("… takes its w…").
  - **Verticality tolerance at 600:** under A, 236 px with 33 px to spare; under B, 229 px with "…".
  - **Longitudinal lap:** cut under both, so it is rightly not counted.
  - **The rows not drawn under B.** Detailing and fabrication's longest Source, "The detailer; blank = 2400 mm", is about 212 px by a Segoe UI measure scaled to the drawn rows. B's cut Sources at 600 keep 227 to 234 px of ink, so it stays whole. Drawing sheet's rows have no Source.
  - So "three" is exact for all of Settings.
- **Fix:** put a loaded picture of the top of Design and code under B on Q1 B, or crop the two rows beside A's.

**R5-6. Where the cap meets a first choice, the «↓» can wrap onto a line of its own.** Axes 5 and 8.

- **Where:**
  - `TableRecord.cs:827`: Value is the smaller of its widest value and half of what Column and Unit leave;
  - `:856`: choice rows wrap;
  - `TableEditor.cs:540`: `InheritedMark` is a plain space followed by "↓";
  - `RecordValueCell` (`:1028-1036`): where the record shows the mark.
- **What is wrong:** `FirstChoice` counts a blank's mark, but the cap can be narrower than that. Then the mark, after its plain space, wraps alone onto a second line, and the row grows by a line for one arrow. Choice rows wrap in Value only since this round.
- **Evidence:** not drawn, so this is a margin, not a fault seen. At 600 the cap is about 241 px, half of what Column (223) and Unit (168) leave of the 873 px drawn. Under A, Value is 209 px, with 32 to spare. Under B it is 237, with 4 to spare at 150 %. The profile cannot draw 100 % or 200 %, and text does not scale exactly with the screen.
- **Fix:** where the record shows the mark, join it to its choice with a no-break space.

**R5-7. Small lines in the record.** Axis 5.

- `stage4-r5.md:58` cites `ShowCellToolTips` at `TableRecord.cs:475`. At `0a81c0a5` it is `:489`.
- The page's "Found and filed" list (`build.py:422-428`) leaves out #1610, which `stage4-r5.md:165` lists and dispositions-r4.md filed.
- `cap5-1132-Bdesign` and `cap5-1132-Cdesign` (four `settings-blank-design` captures each) are named nowhere in the record. The sheet names only `Btop`, as kept for measurement.
- **Fix:** the line number, the missing item, and one line naming the two folders.

### 3. Checked and found fine

- **Q1's costs,** each against the pictures:
  - **A.** The other title takes two lines in Unit, and its row grows to 61 px. Picked, it takes two lines in Value, broken inside "(TEST PILE)". Refused, "TEST PILE TYPE P3" shows in the error's colour and Unit holds both titles on three lines (81 px). No column moves.
  - **B.** Value is 28 px wider and Source 28 px narrower at both sizes: 237 against 209, and 515 and 245 against 543 and 273. The three cut Sources are exact (R5-5). Picked, the other title fits one line. A title refused for its straight quotes shows both titles in Unit on three lines.
  - **C.** No column moves. Refused, "Test pile" shows both titles in Unit on two lines.
- **The checks behind them.** `measure.py`'s gridlines and `measure.json` agree with my own search, and `build.py` asserts the widths it states. The line counts and "three Sources" are typed, not asserted, but true today (see R5-2's fix).
- **The loading state.** Its columns equal the loaded ones at both sizes and in both themes. While loading, Unit's text is blank (`ShowValue`, `:682-721`) and its width is the schema's. The page's "Here no column changes width" is right as worded. A typed one-line text wider than the widest first choice, such as a long Piling method, would still widen Value when it arrives, as the same page says Value takes every value's width.
- **#1519 against the fit.** A blank option shows its first choice in italics with «↓» (`settings-blank-sheet`), and `FirstChoice` counts it. `OneLine` measures without the mark. That is right, because Settings' fallbacks cover only options (`RebarXDerived.cs:98-101`).
- **Contrast from drawn pixels,** where a colour is new to this study's pictures:
  - **The inherited look (#1519).** (115,114,108) on (250,249,245) gives 4.58:1 in Clay light; (156,154,146) on (38,38,36) gives 5.38:1 in Clay dark. Both pass 4.5:1, the light one narrowly.
  - **Typed values:** 17.50:1 and 14.39:1.
  - **The refusal** uses the existing error colour (see R4-3).
  - No other colour is new.
- **The new states.** `settings-picked-detailing`, `settings-picked-sheet` and `settings-refused-sheet` are drawn under A, and the last two under B and C, at both sizes and in both themes. There are 114 captures under A and 16 each under B, C and Abefore, 162 in all, from version 1.0.1.90, all settled. Their rows come from `Picked` (`RebarXScenarios.cs:468`): P3 in place of <type> under A, straight quotes under B, "Test pile" under C, and Ring distribution on Even with both ends.
- **The CSL fallback's limits.** It shows nothing where the Diameter is text, blank or past V-01's range. `pile-types-problems` shows this for P1 ("1200 mm"), P4 (blank) and P5 (12000).
- **#1584, and the merge `8cbba13e`.** The merge is clean. The mock moves `MaxDiameter` to `PileTables` (`Inputs.cs:23`), where `PileScheduleBuilder.cs:25` and the CSL fallback (`RebarXDerived.cs:87`) read it. #1584's hunks lie elsewhere in the builder.
- **The paste.** It reads the clipboard once, guarded, and goes in through `TextBox.Paste`. A one-value paste keeps its tabs, only Project notes keep lines, and `UnitOf` goes through `FindChoice`.
- **The labels.** No line in a Unit starts with a dot, and labels sit in the middle of grown rows (N7).
- **Supabase's citation** in row 24 (`table.mdx@86c813ec:57-61`) says what the row cites: columns take their content's width unless one is set, and a cell may wrap or truncate.

### 4. Not checked

- **Tooltips:** a script cannot open them, so I read the refusal's words (pending #296) and a cut Source's tooltip from the code only.
- **100 % and 200 %:** the profile cannot draw them. R5-6 is the one place a scale could matter.
- **The build and the tests:** not run, as the brief says. I checked the merge with today's main (`a22f9d24`) as text only.
- **A clipboard held by another program, and a screen reader (#1610):** from the code only.
- **A high-contrast theme:** not drawn for the new states. By the code the record colours no problem there (`TableRecord.cs:447`), the refusal included (`:422`), so the two agree.
- **Excel's tables:** these belong to the coordinator's pass, as the page says.
- **The dry page `dry1132r5/index.html`:** I read only `question.json`'s words, and read the page itself through `build.py`.

**What was done with round 5's findings** (-7968717133), word for word:

**#1132 step 3: what was done with stage 5's round 5 (-7968035777), 2026-12-23**

Both should fixes sent the proposal back to stage 4. The five optional findings are done too. The mock is now at `e5b61b50`. Stage 4's sheet, drawn again, follows this comment.

**R5-1, should fix: fixed, the review's first way. A blank CSL tube count looks derived.**
- **The code.** The mock's CSL fallback now takes `FallbackKind.Derived`, as #1562 gives Pile count beside it. The count is worked out from the row's Diameter by the core's rule, so by the platform's own definitions (`TableEditorParts.cs`, "A value worked out from another table") it is derived, not inherited. The summary note in `RebarXDerived.cs` says so.
- **Drawn.** `pile-types` and `marked-pile-types` show P1's 4 and P4's 5 in italics and muted-foreground, with no «↓», the same as the Pile counts beside them. Marker 2 now reads "derived". Row 18 cites #1562's ruling.
- **Contrast,** from the drawn pixels of P1's cells at 1100 (`contrast.py`; the core of a stem, since text is drawn with ClearType):
  - derived, the counts: (61, 61, 58) on (250, 249, 245), **10.34:1** in Clay light; (194, 192, 182) on (38, 38, 36), **8.31:1** in Clay dark;
  - inherited, Cover's 75 «↓»: 4.58:1 and 5.38:1, as round 5 measured;
  - typed: 17.50:1 and 14.39:1.
- **The page.** Its words on the count say "in the look of a value worked out, as Pile count's beside it (#1562): in italics and the muted colour, with no «↓»". The third question no longer says "the italic CSL count" alone.

**R5-2, should fix: fixed.**
- **Main merged, twice.**
  - First `85eb62cd` (`da3735ef`). The one text conflict, in `RebarXDerived.cs`, kept #1562's `FallbackKind.Derived` on Pile count and gave the CSL fallback the same (R5-1).
  - While this round was drawn, main gained #1630 (`919c1127`, the legend counts a page's other parts) and #1582 (`0e05b212`, #1501's bundles in the core). They merged cleanly (`e5b61b50`).
  - #1582's two new columns are not read by the window yet. `TableDefinitionTests`' list of unread columns now holds them beside #1132's. The UI PR takes out only #1132's.
- **Captured again.** Every state was captured again at `e5b61b50`: A 118, B 20, C 20 and #1504's before 16, each one settled, composed into 83 images. The pictures now show what main draws:
  - the legend line «Typed · Inherited ↓ · Derived» above Settings and Pile types;
  - Bar shape reference with BS 8666:2020 in Value and BS 8666:2005 in Unit.
- **Measured again.** No width moved.
  - Under A and C, Value, Unit and Source are 209, 168 and 543 px at 1100, and 209, 168 and 273 px at 600.
  - Under B they are 237, 168 and 515, and 237, 168 and 245.
  - Bar shape reference's list has two choices, so Unit counts the other one by its words. "BS 8666:2005" fits in 168 px.
- **Asserted.** `measure.py` now finds the record's rows between its horizontal gridlines, and `build.py` writes no page unless what it measures matches what the page says.
  - **The Test pile title's row.** `measure.py` counts its lines of text in Value and in Unit, for each option blank, picked and refused, at both sizes. In each Drawing sheet state, the tallest row of the last section is the title's.
  - **Q1's costs** check those counts as they state them:
    - A: one and two lines blank, two and two picked, one and three refused;
    - B: one and two, one and two, one and three;
    - C: one and one, one and one, one and two.
  - **The cut Sources.** A Source is cut when its last 9 px of ink stand no taller than 4 px: DataGridView's "…", where a letter stands taller. `measure.py` finds them in `settings-new-top` and `settings-new-design`.
  - **B against A and C.** `build.py` checks four things:
    - the three options have the same rows;
    - A and C cut the same Sources;
    - B cuts every Source A cuts;
    - B cuts exactly three more: one at the top at 600, one at the top at 1100, and one at the new rows at 600.
- **Collisions, updated.**
  - #1562, #1602, #1630 and #1582 are merged, and the mock holds them.
  - #1626 is open as a draft. It shares 7 of the mock's files and replaces Cut length rounding with a check box row. #1626 goes first, as I told the coordinator under the freeze. The UI PR then fits its rows and `FitColumns` to #1626's record, and draws Design and code and Detailing again.
  - #1595 and #1599 are still open drafts.

**R5-3, optional: fixed.** The fit's words now say what the code does, in three places:
- the comment above Unit's width in `TableRecord.cs`;
- the page's long-text paragraph;
- rows 24 and R4-1's lines in the sheet.

They say: "in a list of three or more choices, its other choices whole … a two-choice list's other one … wraps at its spaces" and "no line in Unit starts with a “·”". Q1 A's own cost ("Its other choice takes two lines in Unit") now agrees with the paragraph.

**R5-4, optional: fixed.** A paste that reads the clipboard now ends a refused one, as the grid's `ClearRefusal` does at the start of every paste:
- The paste reader tells the record whether its read worked.
- On a read that works, `ClearPasteRefusal` gives the row back the tooltips `RefusePaste` saved, clears the refusal and colours the row's problems again.
- A typed refusal and the editor's close clear it too.
- This cannot be drawn, since no capture can hold the clipboard. The UI PR's tests will paste once with a busy clipboard and then again with a free one.

**R5-5, optional: fixed.** A new state, `settings-new-top`, shows a new project's Design and code from its top, under A, B and C.
- Q1 B's pictures now show all three Sources B cuts. B's third picture shows Spiral lap's at 600 and Ring lap's at 1100, and its second shows Verticality tolerance's.
- In the first capture of this round, the state opened on the problems row, with two error lines above the table. `9cfe4a68` gave it a new project's row, as the other "new" states have. Only the last capture is used.

**R5-6, optional: fixed.** The record joins «↓» to its value with a no-break space (`HeldMark`):
- in what `RecordValueCell` shows;
- in what `FirstChoice` measures.

So a cap narrower than a choice and its mark wraps the choice at its own spaces, never the arrow alone.

**R5-7, optional: fixed.**
- The sheet's tooltip line cites `ShowCellToolTips` at its line, found by its text.
- The page's "Found and filed" list adds #1610.
- The sheet names the four runs and the folder each is in. It says that round 5's `cap5-1132-Bdesign`, `-Cdesign` and `-Btop` were made only to check a claim, and are on no page.

**Found while drawing:** nothing new to file.

**Round 6** (-7969841129), word for word:

## #1132 step 3, stage 5 round 6: independent review of the mock-up at `e5b61b50`

Code paths are relative to the worktree at `e5b61b50`. The record, the page's builder and the captures are in the session's scratchpad.

I did not draw this mock-up. What I read:
- the brief, the skill `mbi-design` (stage 5, the eleven axes) and the profile `.claude/mbi-design-profile.md`;
- in `page-1132/record/`: stage4-r6.md, dispositions-r5.md and review-r5.md, and the earlier reviews where I followed a finding back;
- the mock's diff against the main it holds (`git diff 0e05b212...e5b61b50`: 12 files), round 6's two commits (`0bbb656d`, `9cfe4a68`), its two merges (`da3735ef`, `e5b61b50`, read with `git show --cc`), and the files they change;
- `build.py`, `measure.py`, `measure.json`, `contrast.py`, `shots.json`, each capture folder's `capture.json`, the gallery's `cap6/A/markers.md`, and the dry page `dry1132r6/`: `index.html` as text, and `question.json`, which I compared with `dry1132r5/question.json`;
- the open PRs: `gh pr list`, `gh pr view`, `gh pr diff`, and #1607's `RebarXResults.cs` at its head (`9b36067b`) through a `gh api` read.

I looked at the pictures named below. I measured the raw captures in `cap6/A`, `cap6/B` and `cap6/C` with my own scripts: gridlines, ink extents and colours.

Git and GitHub were only read: `log`, `show`, `diff`, `ls-remote`, `gh pr list`, `gh pr view`, `gh pr diff` and a `gh api` GET. I ran no build, no test and no gallery, and posted nothing. My crops and scripts went to a scratch folder of my own. I have deleted it, and this report is the only file left.

Pixel numbers are raw capture pixels at 150 %. At 1100 the four columns run from x 530 to 1674; at 600, from 51 to 924. At 2026-12-22 22:01Z, `git ls-remote` gave main at `0e05b212`, the main the mock holds, and the mock's branch at `e5b61b50`.

**In short**

- **Round 5:** R5-1 to R5-7 are fixed in the code and the pictures, as dispositions-r5.md says. Three of its sentences say more than was done:
  - marker 2 "now reads derived", and the third question "no longer says the italic CSL count" (R6-1);
  - R5-4's "as the grid's does" (R6-5).

  The earlier rounds still hold.
- **Round 6's own changes are right:**
  - the CSL count's derived look, measured from the pixels in both themes, and the legend line;
  - the three ways a refused paste now clears;
  - «↓» held to its value by a no-break space;
  - the two merges of main;
  - `settings-new-top` under A, B and C;
  - Q1's line counts and B's cut Sources, now asserted.
- **New:** no must fix, no should fix, 5 optional.
  - **R6-1.** Marker 2's words in the code, the third question and two lines of the disposition still describe round 5.
  - **R6-2.** B's "three" cut Sources is true, but its check sees only the rows in view. One row out of view stays whole under B at 600 by a pixel or two.
  - **R6-3.** #1607 puts three result columns after Pile types' last column, which is the mock's Test pile. It is not on the collisions line.
  - **R6-4.** Row 5 cites `Inputs.cs:885-930`, round 5's line range. The merges moved those lines to `:934-979`.
  - **R6-5.** Small words: marker 1 names two headers and boxes one; one marker leaves out «↓»; the record's paste clears where the grid's does not.
- Nothing sends the proposal back to stage 4.

### 1. Round 5, finding by finding

| Finding | Verdict | Evidence |
|---|---|---|
| R5-1 (should fix) | Fixed in the code and the pictures. Some of its words are not changed (R6-1). | `RebarXDerived.cs:89-98`: the CSL fallback takes `FallbackKind.Derived`, as Pile count does at `:83-88` (#1562). The method's summary says why (`:50-52`). `pile-types`, `marked-pile-types` and `pile-types-problems` draw P1's 4 and P4's 5 in italics with no «↓», in the Pile counts' ink. My own reading of P1's row at 1100: derived (61, 61, 58) on (250, 249, 245), **10.34:1**, in Clay light; (194, 192, 182) on (38, 38, 36), **8.31:1**, in Clay dark. These are Clay's mutedForeground tokens, 3D3D3A and C2C0B6. Inherited (Cover's 75 «↓») is 4.58:1 and 5.38:1, and typed is 17.50:1 and 14.39:1. All agree with `contrast.py`. The page's words (`build.py:397-404`) and its marker table say "derived". |
| R5-2 (should fix) | Fixed. | The mock holds today's main, `0e05b212`, still main at 22:01Z. `da3735ef` merged `85eb62cd`. Its one conflict, in `RebarXDerived.cs`, keeps `Derived` on both counts. `e5b61b50` merged #1630 and #1582 with no conflict. Every capture is from version 1.0.1.90 at 150 % (144 DPI), settled, taken 21:35:54Z to 21:36:49Z, after `e5b61b50` (21:33:14Z): A 118, B 20, C 20, Abefore 16. Bar shape reference shows BS 8666:2020 in Value and BS 8666:2005 in Unit. Widths are unchanged: under A and C, 209, 168 and 543 px at 1100, and 209, 168 and 273 at 600; under B, 237, 168 and 515, and 237, 168 and 245. `build.py:231-238` asserts the title row's lines, and `build.py` asserts B's cuts (R6-2 says what that covers). #1626, #1595 and #1599 are still open drafts on the files the sheet names: #1626 on 7 of the mock's 12, #1599 on `RebarXScenarios.cs`, #1595 on `PileScheduleBuilder.cs`. `TableDefinitionTests.cs:243-252` lists #1132's unread columns and #1582's. One open PR is missing (R6-3). |
| R5-3 (optional) | Fixed. | The comment at `TableRecord.cs:831-836` says what `:849` does: only a list of three or more choices has its other choices counted whole. The page (`build.py:414-417`) and the sheet's row 24 say the same. In `settings-picked-detailing`, Ring distribution's Unit reads "Even with both ends ·" over "From top": no line starts with "·". |
| R5-4 (optional) | Fixed. Its words claim more than the code does (R6-5). | The paste reader reports each read: refused at `:1035`, worked at `:1039`. The record's callback (`:615`) calls `RefusePaste` or `ClearPasteRefusal`. `RefusePaste` (`:651-665`) saves the row's two tooltips the first time it refuses that row. `ClearPasteRefusal` (`:669-678`) gives them back and colours the rows again. A typed refusal clears it first (`:635`), and so does the editor closing (`:682`). No path leaves a refusal behind, since the editor cannot reach another row or grid without closing. This cannot be drawn. |
| R5-5 (optional) | Fixed. | `RebarXScenarios.cs:171` opens a new project's row (`NewProjectRow()`, `9cfe4a68`), drawn under A, B and C at both sizes. My scan of the Source ink: Spiral lap's at 600 is 244 px, whole under A and cut under B, its "…" ending at x 917. Ring lap's at 1100 is 511 px, whole under A and cut under B (502 px, ending at x 1666). Verticality tolerance's at 600 (in `settings-new-design`) is 236 px, whole under A and cut under B. The page names the right pictures: B's third, then B's second. |
| R5-6 (optional) | Fixed. | `HeldMark` (`:57`) is U+00A0 followed by "↓". `RecordValueCell.GetFormattedValue` (`:1058-1074`) puts it in place of a trailing " ↓". `TableCellWords.Shown` (`TableEditorCells.cs:78`) adds the mark only to what is drawn and what is measured (Display and PreferredSize). So a copy, the formatting and the screen reader get no mark, and the swap never reaches them. `FirstChoice` measures the first choice with `HeldMark` (`:969`). A no-break space is as wide as a space, so no width moved. |
| R5-7 (optional) | Fixed. | `stage4-r6.md:66` cites `TableRecord.cs:492`, which is `ShowCellToolTips`. The page's "Found and filed" list holds #1610 (`build.py:448-456`). `stage4-r6.md:53` names the four runs and says what round 5's three check folders were for. |

**The earlier rounds still hold:**
- **S7:** Verticality tolerance's Source reads "The engineer; blank = 75, for 1:75" (`RebarXSettings.cs:108-109`).
- **S8:** Piling method has no Source (`:105`). Over-casting's and CSL tube projection's say only what a blank takes (`:106`, `:112`).
- **S9:** Coordinate grid has no Source (`:135`).
- **S10:** the headers "Maximum spacer level spacing" (`RebarXTables.cs:152`) and "Setting-out piles" (`:256`).
- **N4:** the editor's CRLF goes back to LF, and the row takes its height at once (`TableRecord.cs:686-687`, `:700-701`).
- **N10:** Drawing sheet's line is main's (`RebarXSettings.cs:36`).
- **N11:** "a typed count is 0 (none) to 16" (`RebarXTables.cs:270`) matches V-01's limit (`PileScheduleBuilder.cs:37`, `:245-247`).
- **R4-1, R4-3 and R4-4:** Unit's rule; one guarded read of the clipboard; a paste that goes in through `TextBox.Paste` (`:1040`), so Ctrl+Z takes it back.
- **The CSL fallback's limits:** nothing for a Diameter that is blank, text, 0 or less, or above 10000 mm (`RebarXDerived.cs:95`), as V-01 checks it (`PileScheduleBuilder.cs:210-211`).

### 2. New findings

#### Optional

**R6-1. Marker 2's words in the code, the third question and two lines of the disposition still describe round 5.** Axes 5 and 7.

- **Where:**
  - `tools/gallery/RebarXScenarios.cs:218`, marker 2 of `marked-pile-types`, and the run's marker list, `cap6/A/markers.md:300` and `:311`;
  - `build.py:520`, the third question, and `dry1132r6/question.json`;
  - dispositions-r5.md:7 and `:12`, and its R5-2 line "Captured again", which the page shows;
  - `RebarXDerived.cs:12-13`, the class summary.
- **What is wrong:**
  - dispositions-r5.md:7 says "Marker 2 now reads 'derived'". The code still reads "A blank CSL tube count: the rule's count for Ø1200, inherited (row 18)", and the gallery's list for this run repeats it. The page's marker table comes from the sheet (`stage4-r6.md:117`) and says "derived", so the owner reads the right word.
  - dispositions-r5.md:12 says "The third question no longer says 'the italic CSL count' alone." Round 6's third question is round 5's, word for word. "Italic" is true of the derived look too, so the question is not wrong; the disposition is.
  - The disposition says the pictures show «Typed · Inherited ↓ · Derived» above Settings and Pile types. Settings shows «Typed · Inherited ↓» (`settings-blank-design`, `settings-blank-sheet`, 1100), as it should, since no Settings value is derived.
  - The class summary lists "a pile type's blank Cover, Bottom cover and Pile count". It leaves out the CSL count, which the method's summary (`:50-52`) adds.
- **Evidence:** the lines above. The two `question.json` files' third questions compare equal, options included.
- **Fix:**
  - Marker 2 says "derived".
  - The third question says "the CSL count worked out", or the disposition says the question is unchanged.
  - The legend line reads «Typed · Inherited ↓» above Settings.
  - The class summary adds the CSL count.

**R6-2. B's "three" cut Sources is true, but its check sees only the rows in view. One row out of view stays whole under B at 600 by a pixel or two.** Axes 5 and 9.

- **Where:** Q1 B's cost (`build.py`'s Q1, `question.json`); `build.py`'s check that B cuts exactly three more; `measure.py`'s `cuts`, made from `settings-new-top` and `settings-new-design` only.
- **What is wrong:** at 600, eight rows of Design and code lie between the two views: new-top ends at Cover, and new-design starts at Concrete grade. Three of the eight have a Source:
  - Bottom cover's (400 px of ink) and Bars past zone change's (272 px) are cut under every option.
  - Minimum clear spacing's, "Default: MNL-66 drilled pier detail", is 231 px of ink. It is drawn whole at 1100 under A and B.
  - Under B at 600 a Source's ink starts at x 684 or 685, and the cut Sources' "…" end at x 917 at most. That leaves room for about 235 px with the side bearings, and the whole text needs about 233.

  So it stays whole, but by only a pixel or two, which is within what pixels can tell. Nothing draws it or asserts it. If it is cut, B cuts four Sources, not three. Round 5 called "three" exact for all of Settings, but it weighed Detailing and fabrication's rows, not this one.
- **Evidence:** my scan of `cap6/A` and `cap6/B`, `settings-new-top`. At 600 under B, the "…" of Bar mass's Source ends at x 914, Minimum lap's at 914, Spiral lap's at 917 and Cover's at 915. Verticality tolerance's 236 px are cut under B (`settings-new-design`).
- **Fix:** do one of these:
  - draw Design and code at 600 from Bottom cover, under B at least, and let `measure.py` search it, so the count covers every row;
  - have the gallery write each Source's measured width beside its cell's, for every option;
  - say "three of the Sources drawn".

**R6-3. #1607 puts three result columns after Pile types' last column, which is the mock's Test pile. It is not on the collisions line.** Axis 10.

- **Where:** `stage4-r6.md:163-169`, the collisions.
- **What is wrong:**
  - #1607 is open and mergeable. It is not a draft, and it waits on #1644. It adds Mass per pile, Mass and Checks to Pile types after the table's last column: `RebarXResults.cs` at its head takes `schema.Columns[schema.Columns.Count - 1].Header`.
  - Its description says the results come after Bottom cover. The mock appends CSL tube count and Test pile last (`RebarXTables.cs:238`). So once both land, the results follow Test pile wherever the 18 columns show. In a build that leaves them out (Q2's recommended option), they follow Bottom cover.
  - It shares no file with the mock, but it changes the page the mock draws: `pile-types`, `marked-pile-types` and `pile-types-problems`. Its three derived columns sit beside the CSL count, and its Checks will count V-01's errors on CSL tube count.
- **Evidence:** `gh pr view 1607` lists 22 files, none of them the mock's. `RebarXResults.cs` at `9b36067b`, `Column`.
- **Fix:** add #1607 to the collisions line. It shares no file. Its results follow the last column, which is Test pile once the UI PR lands. Whichever lands second draws Pile types again.

**R6-4. Row 5 cites `Inputs.cs:885-930`, round 5's line range.** Axis 1.

- **Where:** `stage4-r6.md:134`.
- **What is wrong:** those were the lines at `0a81c0a5`, and #1602 and #1582 moved them. At `e5b61b50`, #1132's `…OrDefault` block is `:934-979`: its comment at `:934`, `CslTubeDiameterOrDefault` at `:943`, `VerticalityToleranceOrDefault` at `:979`. Lines 885 to 930 now hold `LapLength` to `BottomCover`. `stage4-r6.md:12` says the line numbers are the mock's at `e5b61b50`.
- **Evidence:** `Inputs.cs` at `0a81c0a5` against the file at `e5b61b50`. Every other line the sheet cites holds what it says (§3).
- **Fix:** `Inputs.cs:934-979`.

**R6-5. Small words.** Axes 5 and 7.

- **Marker 1** of `marked-pile-types` (`RebarXScenarios.cs:217`, and `stage4-r6.md:116`) reads "The two new columns' headers", but its box holds only CSL tube count's header. Test pile's header, beside it, has no box (`clay-light-marked-pile-types`, 1100). **Fix:** box both, or say "CSL tube count's header; Test pile's beside it".
- **`RebarXScenarios.cs:198`** reads "A blank option: its first choice, in italics (rows 8, 17)". The sheet (`stage4-r6.md:109`) adds "with its «↓»", and the picture shows the mark. **Fix:** add "with its «↓»" to the code's words.
- **The record's paste clears where the grid's does not.** `TableRecord.cs:667-668` and dispositions-r5.md say a read after a refusal clears it "as the grid's does".
  - The grid clears only when the clipboard holds text: `PasteFromClipboard` returns at `TableEditor.Input.cs:336` before `PasteText` reaches `ClearRefusal` (`:152`).
  - The record clears on every read that works, empty or not (`TableRecord.cs:1039`).

  The record's way is the better one, since the busy words are no longer true. Only the words claim the two are the same. **Fix:** say "on any read that works; the grid's waits for text".

### 3. Checked and found fine

- **The legend line,** from the pixels of `pile-types` at 1100:
  - "Typed" is 17.50:1 and 14.39:1, "Inherited ↓" 4.58:1 and 5.38:1, and "Derived" 10.34:1 and 8.31:1, the same inks as the cells. The dots between them are 9.89:1 and 8.20:1.
  - It names all three kinds above Pile types and «Typed · Inherited ↓» above Settings' blank states.
  - It is absent above a new project's states, which show only typed values: `TableView` shows it only where an inherited or derived value shows.
- **The derived count beside Pile count** (`marked-pile-types`, 1100): P1's 4 and P4's 5 share the ink and italics of the Pile counts 2, 2 and 1. The typed 0 (P2) and 6 (P3) stand upright, and the inherited covers are lighter, with «↓».
- **The merges, as text:** `da3735ef` resolved `RebarXDerived.cs` with `Derived` on both counts, and kept #1555's and #1602's words in `Inputs.cs`. `e5b61b50` has no conflict hunk.
- **#1602 against the fit:** Bar shape reference's list has two choices, and "BS 8666:2005" fits Unit's 168 px on one line. No width moved.
- **`settings-new-top`:** a new project's row, captured after `9cfe4a68`. It has no problem lines above the table, and no legend, since nothing shows inherited or derived.
- **Q1's costs,** against the pictures and `measure.json`:
  - Lines in Value and Unit, for blank, picked and refused: A 1 and 2, 2 and 2, 1 and 3; B 1 and 2, 1 and 2, 1 and 3; C 1 and 1, 1 and 1, 1 and 2. `build.py:231-238` asserts them.
  - Under B, Value is 28 px wider and Source 28 px narrower at both sizes.
  - The cut Sources, by row top. A and C cut Longitudinal lap's at 1100 (421). At 600 they cut Bar mass's, Minimum lap's, Longitudinal lap's, Ring lap's and Cover's (253, 295, 421, 505, 547).
  - B adds Ring lap's at 1100 (505), Spiral lap's at 600 (463), and Verticality tolerance's in new-design at 600 (371). Nothing else is cut in new-design. My own scan agrees.
- **`measure.py`'s rules:**
  - The cut rule (the last 9 px of ink no taller than 4 px) fits every Source drawn: none ends in a low character.
  - The title-row rule rests on no other Drawing sheet row being taller than one line. In the nine sheet states at 1100, every other row there is 42 px, and the title's is 42, 61 or 81.
- **The sheet's other citations,** at `e5b61b50`:
  - `TableRecord.cs:57`, `:456`, `:492`, `:493`, `:495`, `:532`, `:561`, `:669`, `:831`, `:849` and `:981`; `TableEditor.Input.cs:344`; `RebarXScenarios.cs:171`;
  - `RebarXTables.cs:126-127`, `:230`, `:233`, `:238`, `:304-305` and `:306`; `RebarXSettings.cs:90`; `RebarXDerived.cs:48-98`, `:52`, `:98` and `:103-106`;
  - Supabase at `86c813ec`: `copywriting.mdx:40-47`, `:49-55`, `:49-62`, `:140-145` and `:231`; `page-section.mdx:16-31`; `table.mdx:57-61`.
- **Classes:** row 18's words now say "derived, as #1562 gives Pile count (#1377 Q1 A)", which is what the code does. No other class changed, and none needed to.
- **Project rules:** the mock never merges, takes no version and adds no release note.
- **The profile's own axes:**
  - No control is drawn by hand this round (D16).
  - The paste reader stays on Excel's thread and catches Windows' refusal there (Rule 6).
  - Every RebarX state is built through `Open1132` with the host (#1375).

### 4. Not checked

- **Tooltips:** a script cannot open them. I read from the code only the tooltips a cleared refusal gives back.
- **The clipboard:** a busy clipboard, then a free one, then an empty one, from the code only. No capture can hold the clipboard, so the UI PR's tests are where this shows.
- **A wrap at the mark:** no drawn row puts «↓» where a line breaks. The mark is held by construction, since U+00A0 does not break, not as seen.
- **100 % and 200 %:** the profile cannot draw them. R6-2's margin is the one place a scale could change a count.
- **The build and the tests:** not run, as the brief says. I checked the merges as text.
- **A screen reader (#1610) and a high-contrast theme:** from the code only.
- **Excel's tables:** the coordinator's pass, as the page says.
- **The dry page `dry1132r6/index.html`:** read as text (To confirm, the marker table, and the review record it shows) and through `build.py`. I did not open it in a browser.

**What was done with round 6's findings** (-7969940328), word for word:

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

**Round 7** (-7971248995), word for word:

## #1132 step 3, stage 5 round 7: independent review of round 7's change at `9952c953`

Code paths are relative to the worktree at `9952c953`. The record, the page's builder, the dry page and the captures are in the session's scratchpad.

I did not draw this mock-up. I reviewed only what round 7 changed: its own commit `57ed668a`, and `9952c953`, which merges main `ee298ae9`. The worktree moved on to `9f3293a9` and `413f0f4c` while I worked. As the coordinator asked, that merge of #1607's head, and the Pile types redraw it brings, are round 8's. I read every file at `9952c953` with `git show`. The coordinator also asked me to review the page as rebuilt at 22:36Z, once the rule for Pile types was settled (section 2).

What I read:
- the brief, the skill `mbi-design` (stage 5, the eleven axes) and the profile `.claude/mbi-design-profile.md`;
- in `page-1132/record/`: stage4-r7.md against stage4-r6.md, dispositions-r6.md and review-r6.md. The copies posted on #1132 (-7969992619, -7969940328) equal the files;
- the code:
  - round 7's diff (`git diff e5b61b50 57ed668a`: 5 files, +17 −14);
  - the merge (`git diff 57ed668a 9952c953`: 23 files);
  - the mock's 12 files (`git diff --name-only 0e05b212 57ed668a`);
  - the files these name;
- `build.py` against `build-r7-before-rule.py` and `build-r6.py`;
- the dry page `dry1132r7/`: `index.html` as text, and `question.json`, which I compared with `dry1132r6/`;
- concept v26 as text (`docs/rebarx/pages/2026-12-16-piles-module-concept-v26/v26.html`);
- on GitHub:
  - #1132 -7969869990, -7969736447, -7970605970 and -7970847792;
  - #1607: -7969865190, its body, its commits, and `RebarXResults.cs` at its head and on main;
  - #1289 -7903853962, -7969596623, -7969846887, -7970079392 and -7970104138;
  - #1644 -7970010243, #1643 -7970715628 and #1291 -7904100550;
  - #1395 and #1377;
  - `gh pr list`, then `gh pr view` and `gh pr diff` for every open PR on the mock's files or Pile types.

I looked at the pictures named below. I compared every capture and every composed picture with a script of my own, which compares all four channels of each pixel.

Git and GitHub were only read: `log`, `show`, `diff`, `ls-remote`, `gh pr list`, `gh pr view`, `gh pr diff` and `gh api` GETs. I ran the session's `count_piles_rows.py`, which only reads git. I ran no build, no test and no gallery, and posted nothing. My copies and scripts went to a scratch folder of my own, deleted once this report was written. This report is the only file I leave.

`git ls-remote` gave these heads:
- 22:35Z: main at `ee298ae9`, the mock at `9952c953`;
- 22:59Z: main at `11ae363e` (#1607 merged at 22:56:51Z), the mock at `413f0f4c`.

**In short**

- **Round 7's change is right where it touches the mock:**
  - Platform follows Toe (`RebarXTables.cs:305-308`).
  - Its sentence sits in its column's place (`:294-295`).
  - The gallery fills it by name (`TableEditorSamples.cs:153-154`).
  - Nothing else assumes Platform last.
  - The code reads Piles by name. "21 rows in 7 UI test files" is right at `9952c953`, and already was at `57ed668a`.
  - The merge of main shares no file with the mock. Every capture at `9952c953` equals its twin at `57ed668a`, pixel for pixel (174 of 174).
  - Against round 6, only the five Piles pictures and v26's Piles picture changed. The measurements are the same bytes.
  - The code's words for R6-1 and R6-5 are done, and true.
  - The concept section's seven items and its mapping hold against v26 and UI quality's read, but for R7-3's small words.
- **Round 6's five optional points are all answered.** R6-3's answer was stale by the time it was posted (R7-1).
- **New:** no must fix, 1 should fix, 5 optional.
  - **R7-1 (should fix).** The collisions line and R6-3's disposition still put #1607's results after Pile types' last column, and call their place open. Since `e2d2559d`, #1607 has put them after Pile count, and it has now merged. The rebuilt page shows both texts, and item 7 on the same page says the opposite.
  - **R7-2.** Item 7 and the mapping row cite #1607's use of rule A. The ruling itself is now on the record (#1132 -7970605970).
  - **R7-3.** Small words:
    - the section's "three ways";
    - "the results per pile";
    - a code comment that puts the Platform ruling on #1644.
  - **R7-4.** #1651 shares `RebarXDerived.cs` with the mock. It rewrites `TypeFallbacks`, the method the mock adds the CSL count to. It is not on the collisions line.
  - **R7-5.** Two open PRs, #1597 and #1651, add four more Piles rows written by position past Toe.
  - **R7-6.** The page does not name rule A's paste cost. #1643 records it and names #1631. It was filed after the rebuild.
- **R7-1 sends the sheet and the page's words back to stage 4.** The mock's code and pictures need no change.

### 1. Round 6, finding by finding

| Finding | Verdict | Evidence |
|---|---|---|
| R6-1 (optional) | Done. | Marker 2 now reads "the rule's count for Ø1200, derived (row 18)" (`tools/gallery/RebarXScenarios.cs:218`). `RebarXDerived.cs:12-13` names CSL tube count among the values worked out. The third question reads "the derived CSL count" (`dry1132r7/question.json`). `cap7b/A/markers.md` differs from `cap6/A/markers.md` only in round 7's marker words. |
| R6-2 (optional) | Done. | Q1 B's cost reads "Of the Sources these pictures draw, that cuts three…". Besides it, `question.json` changes only in the third question. |
| R6-3 (optional) | Done as asked, but stale by the time it was posted (R7-1). | `stage4-r7.md:170` names #1607. |
| R6-4 (optional) | Done. | Row 5 cites `Inputs.cs:934-979` (`stage4-r7.md:134`). At `9952c953`, `modules/rebarx/mbi.rebarx.core/Inputs.cs` holds the `…OrDefault` block there, from its comment (`:934`) to `VerticalityToleranceOrDefault` (`:979`). The merge does not touch the file. |
| R6-5 (optional) | Done, and true. | Marker 1 names both headers (`RebarXScenarios.cs:217`). The blank option's marker names its «↓» (`:198`). `TableRecord.cs:667-669` says the grid's paste clears a refusal only when the clipboard holds text. The code bears it out: `TableEditor.Input.cs:336` calls `PasteText` only when the text is not null, and `PasteText` calls `ClearRefusal()` at `:152`. |

### 2. The rebuilt page: rule A, against #1607 -7969865190 and #1289 -7969846887

Against `build-r7-before-rule.py`, the page rebuilt at 22:36Z changes three things in "Against concept v26":
- the mapping's Pile types row;
- item 7, "Pile types' two inputs";
- the section's intro.

I read them against the two comments, against #1607's code, and against the ruling as recorded after the rebuild.

**What holds:**
- "#1607 now draws Mass per pile, Mass and Checks right after Pile count, ahead of Bottom cover".
  - #1607 -7969865190 gives the same order at `54985aa4`.
  - On main (`11ae363e`), `RebarXResults.cs:169-171` anchors Pile types' results after Pile count. Zone tables keep theirs after their last column.
- "two of its tests pin that order": true, and -7969865190 names two. At #1607's merged head a third test pins it too: `86b5a718` moved `PageBodyTests`' anchor to Pile count. "Two of" understates, but it is not false.
- "results after Pile count and later inputs after Checks":
  - #1289 -7969846887 says a typed column added at the table's end "comes after the results, as v26 draws them".
  - The ruling, as later recorded (#1132 -7970605970), says "CSL tube count, Test pile, and any other new input with no place in v26 go after Checks, not before the results".
- "The two inputs follow Bottom cover, so they sit after Checks once #1607 lands" and "Main has no results yet, so the mock draws them after Bottom cover alone": both true at `9952c953`.
  - In `shots-r7/clay-light-v26-pile-types.webp`, the mock ends with Pile count, Bottom cover, CSL tube count and Test pile, and draws no results.
- The mapping row's "Last, after Bottom cover, so after Checks once #1607's results land … (the last item below)": item 7 is the last item.
- The intro no longer says that an item waits on the rule.

**What does not hold:**
- The same page still gives the old account of #1607, twice (R7-1).
- Item 7 cites the rule's application, not the ruling (R7-2).
- The intro still lists "three ways" (R7-3).
- The page does not name #1643's cost (R7-6).

### 3. New findings

#### Should fix

**R7-1. The collisions line and R6-3's disposition still put #1607's results after Pile types' last column, and call their place open. The rebuilt page shows both texts, and item 7 on the same page says the opposite.** Axes 5, 7 and 10.

- **Where:**
  - `page-1132/record/stage4-r7.md:170`, the collisions. It says:
    - "#1607 (open, waits on #1644)";
    - its results are "added after the table's last column (`RebarXResults.cs` at its head)";
    - "its results follow Test pile once the UI PR lands, or Bottom cover before it";
    - "Where they sit beside CSL tube count and Test pile follows the coordinator's one rule for results and later inputs".
  - `page-1132/record/dispositions-r6.md:15-16`, under R6-3: "#1607 adds result columns after Pile types' last column", and their place "follows the coordinator's single rule for results and later inputs". Line 17 is still true.
  - The page repeats both word for word: the first in "The mock-up and its reference sheet", the second in the stage-5 record it shows.
- **What is wrong:**
  - #1607 put Pile types' results after Pile count in `e2d2559d`, at 22:17Z. #1289 -7969846887 (22:18:56Z) and #1607 -7969865190 (22:19:35Z) said so. That was before both record texts:
    - the dispositions were posted at 22:22:11Z and edited at 22:33:30Z;
    - the sheet was posted at 22:24:01Z and edited at 22:33:57Z.
  - "Waits on #1644" was stale too: -7969865190 ends "The merge waits only on green CI". #1607 merged at 22:56:51Z as `11ae363e`.
  - The rule is no longer open. The page's own item 7 says "Settled", and the ruling is recorded (#1132 -7970605970).
  - So the owner's page gives two places for the results:
    - in the sheet, after the last column: Test pile, or Bottom cover in a build without the 18 columns;
    - in item 7, after Pile count.

    Q3 asks him to confirm "the placements".
  - Since 22:56Z, item 7's "once #1607 lands" and "Main has no results yet" are out of date too. Round 8's redraw is where they change.
- **Evidence:**
  - `RebarXResults.cs:169-171` on main (`11ae363e`), as at #1607's head `86b5a718`.
  - The page's text.
  - The times of the two comments.
- **Fix:**
  - Rewrite the collision line for main as it now stands:
    - #1607 merged as `11ae363e`;
    - on Pile types, its results sit right after Pile count, ahead of Bottom cover;
    - CSL tube count and Test pile follow Bottom cover, so they sit after Checks, by the coordinator's ruling (#1132 -7970605970);
    - it shares no file with the mock.
  - Under R6-3, add a dated correction, or put one in round 7's dispositions, so the page does not show the old place as current.
  - -7970847792's plan (Next, step 3) rewrites the collision line. It does not name R6-3's disposition, which the page also shows.

#### Optional

**R7-2. Item 7 and the mapping row cite #1607's use of rule A. The ruling is now on the record, word for word.** Axis 1.

- **Where:** the page, "Against concept v26":
  - item 7's "Source: #1607 -7969865190, the rule as #1607 applies it";
  - the mapping row's "the coordinator's rule A".
- **What is wrong:**
  - At the rebuild (22:36Z), the ruling was on no issue. Only #1607's body said "the coordinator ruled the same (A)". It was recorded at 22:45:30Z, on #1132 -7970605970.
  - Item 3 cites its ruling word for word (-7969869990). Item 7 should too.
  - The ruling does not say "A": that is the label in UI quality's read (-7969736447). The page explains A where it uses it, so the label itself is fine.
- **Fix:** cite -7970605970 in item 7 and in the mapping row. -7970847792's plan (Next, step 4) does.

**R7-3. Small words.** Axes 1 and 7.

- **The section's intro.** It reads "each settled one of three ways: matched, held for you to judge, or filed on #1289".
  - No item is held for the owner.
  - Two items are settled a way the list leaves out: The sections by his answer (#1291 -7904100550), and Pile types' two inputs by the coordinator's ruling.
  - The next sentence has it right: "main's own, bigger than step 3, or settled already".
  - Fix: "each settled one of three ways: matched, settled by an answer or a ruling, or filed on #1289".
- **The mapping row's v26 column.** It reads "Mark, Diameter, Cover, Cage, Piles, then the results per pile and Checks".
  - v26's results are "Steel per pile (kg)" and "Total (t)" (v26's Pile types table, and `shots-r7/clay-light-v26-pile-types.webp` at 600).
  - Total is the type's, not a pile's: P1's 24 piles make 40.80 t (#1289 -7969463785).
  - Fix: "then Steel per pile, Total and Checks".
- **`modules/rebarx/mbi.rebarx.ui/RebarXTables.cs:307`.** The comment says "(the coordinator's ruling on #1644)".
  - The ruling is on #1132 (-7969869990), under the owner's rule on #1644. The sheet's row 1 says so (`stage4-r7.md:130`).
  - #1644's comments since 21:00Z hold no ruling on Platform.
  - Fix: "(the coordinator's ruling, #1132 -7969869990, under #1644's rule)".

**R7-4. #1651 shares `RebarXDerived.cs` with the mock and rewrites `TypeFallbacks`. It is not on the collisions line.** Axis 10.

- **What it is:** #1651, "RebarX: Cage's pile-type row, the stage-6 mock (#1299 part c)". It is open and a draft ("Draft: do not merge"), with head `b8fc3086` at 23:00Z. Its build is still to come, as its checklist's "Stage 7, the build".
- **What it changes:**
  - It moves `TypeFallbacks`' Settings Cover and Pile count into two helpers, `SettingsCover` and `TypeCount`, for Cage's type line.
  - It rewrites the Pile count entry of the array the method returns.
- **Where it meets the mock:** the mock adds `diameterColumn` and a fourth `BlankFallback`, the CSL count, in the same lines (`RebarXDerived.cs:76`, `:89-98`). Whichever lands second fits the method again.
- **When:** #1651 opened at 22:25:20Z, after the sheet was first posted and before it was edited.
- **Why optional:** round 6 rated #1607's absence from the line optional (R6-3). #1651 sits closer than #1607 did, since it shares a file.
- **Fix:** add #1651 to the collisions line, with the order the two land in.

**R7-5. Two open PRs add four Piles rows written by position past Toe, so the count of 21 would grow.** Axis 9.

- **The count at `9952c953`** (as at `57ed668a`) is right, 21 rows:

  | File | Rows |
  |---|---|
  | CalculateTests | 1 |
  | DrawingTabTests | 2 |
  | ExportTests | 6 |
  | Fixtures | 1 |
  | InputReadingTests | 7 |
  | PageBodyTests | 1 |
  | RebarXFindingsTests | 3 |

  - My own scan of every `.cs` file finds the same 21 in the tests.
  - It finds two more outside the tests, in review builders that no project builds: `docs/rebarx/pages/2026-12-22-1379-drawing-pane/review/ADV2/measure/Program.cs:316` and `…/review/D/measure/Program.cs:316`.
  - No production code writes Piles by position.
- **#1597** (open, ready, head `231b00f3`) adds two rows to `tests/RebarX.UI.Tests/ExportTests.cs`: `Sheet.Row("T1", "P5", 1400, 2400, -2.5, -20.5, null, null)` and T2.
- **#1651** adds two rows to `tests/RebarX.UI.Tests/RebarXEditingTests.CageLine.cs`: `Sheet.Row("K1", "P2", 1000, 2000, -2.5, -20.5, null, "PC1")` and K2.
  - In a build that shows the 18 columns, Platform follows Toe, so their "PC1" lands in On key plan.
  - On key plan refuses it, as it refuses "maybe" (`InputReadingTests.cs:183`), and the piles lose their cap.
- **If both PRs land first,** the UI PR changes 25 rows in 8 files.
- **Fix:** name the two PRs in the cost line, and count again on the main the UI PR is built from.

**R7-6. The page does not name rule A's paste cost, though #1643 names #1631.** Axes 5 and 9.

- **Where it comes from:** #1607's round-3 requirements review, copied to #1643 (-7970715628) at 22:49:18Z, after the rebuild.
- **What it found:** with the results between Pile count and Bottom cover, a pasted block that spans them is refused whole. That includes "a whole row of Excel's Pile types table, Type to Bottom cover". The review says "#1631 will add two more inputs after Checks, which widens the case". It leaves "whether the owner should hear it before #1631's page goes to him" to the coordinator.
- **What the page says:** item 7 says "Settled" and names no cost. With the mock's two inputs, the part of a row that comes after the results is three columns, not one.
- **Fix:** the coordinator's call, as #1643 says. If the owner should hear it, add one line under item 7: a pasted block cannot span Pile count and Bottom cover, so Bottom cover, CSL tube count and Test pile are pasted on their own.

### 4. Checked and found fine

- **Round 7's diff is the brief's list** (5 files, +17 −14):
  - **`RebarXTables.cs`:**
    - Platform is at `:308`, after Toe (`:306`), with the Level format and its MOCK comment at `:307`.
    - Platform's sentence in the Piles line is at `:295`, before On key plan's and Cap's, so the line follows the columns.
    - The headers are at `:126-127` (Cut-off, Toe) and `:162` (Platform).
  - **`TableEditorSamples.cs:148-156`:** `Pile(...)` writes six cells and pads the row to the table's width. It finds Platform's place by looking up `PileTables.Platform` in `CoreColumns(PileTables.Piles)`, never by a fixed number.
  - **`RebarXScenarios.cs`:** the markers' new words, at `:198`, `:217`, `:218` and `:227`.
  - **The other two files:** `TableRecord.cs:667-669` and `RebarXDerived.cs:12-13`.
- **Nothing else assumes Platform last** at `9952c953`.
  - `git grep PileTables.Platform` finds only:
    - the table: `:162`, `:295`, `:308`;
    - the sample: `TableEditorSamples.cs:154`;
    - the markers;
    - the tests' list of what is not read yet: `TableDefinitionTests.cs:245-252`.
  - `PileInput.cs:210-213` reads Piles through `Cell` (`:451`), by header.
  - Two tests pin Piles' column list and its line (`TableDefinitionTests.cs:113-118`, `:188-193`). They change for the new column wherever it goes.
- **The merge `9952c953`:**
  - Its 23 files equal main's own change, `0e05b212..ee298ae9`. None of them is one of the mock's 12.
  - Its three PRs are the ones the sheet names: #1606 `1ef0d147`, #1620 `6602d233` and #1605 `ee298ae9`.
- **The pictures,** compared on all four channels of every pixel:
  - **`cap7` against `cap7b`** (`57ed668a` against `9952c953`): all 174 captures are equal. So the merge changed no captured page, the Drawing tab's change included. -7970847792 reports that the session's own comparison first looked at alpha only. Mine compares every channel, and agrees.
  - **`cap6` against `cap7b`:** 164 are equal. The 10 that differ are `piles` (light, dark), `old-piles` (light, dark) and `marked-piles` (light), each at both sizes.
  - **`shots-r6` against `shots-r7`:** 81 of 87 are equal. The 6 that differ are the five Piles pictures and `clay-light-v26-piles`.
  - **What did not change:** `shots.json`, and `measure-r7.json`, which equals `measure-r6.json` byte for byte.
  - **Every run** is version 1.0.1.90 at 150 % (144 DPI), with every scenario settled: A 118, B 20, C 20 and Abefore 16. The models in `page-1132/models` equal `cap7b`'s.
  - **The pictures I looked at,** round 7's, in `shots-r7`: `clay-light-piles`, `clay-dark-piles`, `clay-light-marked-piles`, `clay-light-old-piles`, `clay-dark-old-piles`, `clay-light-v26-piles` and `clay-light-v26-pile-types`. In them:
    - Platform follows Toe, with 0.50 on A-01 to A-03 and blank on B-01 and B-02.
    - Markers 1 to 3 sit on its header, on A-01 and on B-01.
    - The old workbook shows it after Toe, empty and unmarked.
    - v26's Piles, drawn above the mock, keeps Cut-off, Toe and Cap top together.
- **The sheet's changed lines hold at `9952c953`.** They are lines 5, 11, 15-16, 20, 28, 48, 53, 83, 116, 122, 130, 134, 138 and 140 of `stage4-r7.md`; line 170 is R7-1. They cite:
  - `RebarXTables.cs:126-127`, `:295`, `:305-306`, `:308` and `:309`, and row 1's precedent `:230`, `:233` and `:238`, each "Appended last";
  - `TableEditorSamples.cs:154` and `PileInput.cs:211-213`;
  - `Fixtures.cs:167` and `RebarXScenarios.cs:198`, `:217` and `:218`;
  - `RebarXDerived.cs:12-13`, and `TableRecord.cs:667-669` and `:982`;
  - the 174 captures and the 87 composed files.
- **The concept section, against v26 and UI quality's read** (#1132 -7969736447):
  - **The mapping:**
    - v26 groups Settings as From the code, Bars ("stock, laps, and how the bars are cut and placed") and Project specs ("the project's own values; a pile type may override them") (`v26.html:842`).
    - Project specs holds Cover (`:836`).
    - The drawing's notes say "Steel grade: from the project, not set here" (`:816`).
    - The title block is on the Drawing page (`:330`, `:634`).
    - Piles' headers are Pile, Type, Easting, Northing, Cut-off, Toe and Cap top (`:419`).
    - The rows count 10 + 2 + 3 + 2 + 1 = 18 inputs.
  - **Item 1:**
    - v26 draws «Later · #344» (`:440`), «decided» (`:487`) and «fixed» (`:843`).
    - Main draws no badge: `git grep -i badge` finds none in `platform/mbi.platform/Window/Table` or `modules/rebarx/mbi.rebarx.ui`.
    - It is filed as #1289 -7969596623, item 1.
  - **Item 2:** #1291 -7904100550 (2026-12-21) is the owner's «By who decides (Recommended)».
  - **Item 3:** matched. #1132 -7969869990 holds the ruling.
  - **Item 4:** v26's third header is "Unit or other choices" (`:840`) and main's is "Unit" (`TableRecord.cs:37`). It is filed as -7969596623, item 2.
  - **Item 5:**
    - v26's chip on Settings reads SETTINGS: the chip's `<b>Settings</b>` (`:848`), set in capitals by its style (`:160`).
    - The reference card says "Each option below then shows its source in grey" (`:445`).
    - The chip, the card and the sketch are gap 12 of #1289 -7903853962.
    - The type, the line and the grey Source are item 3 of -7969596623.
  - **Item 6:**
    - v26 writes thousands separators (`toLocaleString('en-US')`, `:272`, `:440`), a true minus (`:512`) and grouped coordinates, "512 340.200" (`:419`).
    - #1395 (open) holds the separators, and #1377 (open) the grid's look and units. -7969596623's item 4 holds the minus and the grouping.
  - **"its two corrections are the last two items":** the read's verdict is "two differences to settle and one fix to the record".
    - Its fix to the record is item 6.
    - The difference it calls "settled the wrong way" is item 7.
    - The other difference, Platform, it called "rightly held for the owner", and the coordinator ruled on it.
  - **The owner's split:** under #1644 -7970010243 and the coordinator's four rulings (#1289 -7970104138), all seven items are content, measured against v26. None of them is shell.
- **`question.json`:** Q1 B's words and the third question's are its only changes from round 6.
- **The project's rules:** the mock never merges, takes no version and adds no release note.
- **The profile's own axes:**
  - No control is drawn by hand this round.
  - Nothing new runs on Excel's thread.
  - Every RebarX state is still built through `Open1132`.

### 5. Not checked

- **Round 8:**
  - the merge of #1607's head (`9f3293a9`);
  - the scroll (`413f0f4c`);
  - `cap8` and `cap8b`;
  - the pictures now in `page-1132/shots`. Eight of them, all Pile types, now differ from `shots-r7`. I reviewed round 7's pictures from `shots-r7` and the captures.
- **Earlier rounds' "pixel for pixel" claims.** -7970847792 reports a comparison that looked at alpha only. Any claim made with it was never tested for colour. I checked round 7's claims only.
- **The build and the tests:** not run, as the brief says. I read the 21 rows and #1651's rows as text, and ran none of them against the new column order.
- **A build without the 18 columns** (Q2's A): from the sheet only.
- **The dry page in a browser:** I read it as text and through `build.py` only.
- **Tooltips, a screen reader, 100 % and 200 %:** not checked, as in round 6.

**Summary:** must fix 0, should fix 1 (R7-1), optional 5 (R7-2 to R7-6).

**What was done with round 7's findings** (-7971276235), word for word:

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

**Round 8** (-7972543149), word for word:

## #1132 step 3, stage 5 round 8: independent review of round 8's change at `0e8f6afc`

I did not draw this mock-up. This review covers only what round 8 changed:
- the six commits from `9952c953` to `0e8f6afc`;
- the captures and pictures that changed;
- the page's changed words;
- the record: `stage4-r8.md`, `dispositions-r7.md`, the R6-3 correction and `stage5.md`;
- the row counter.

I read the brief, stage 5 of the `mbi-design` skill and `.claude/mbi-design-profile.md`. I used git and gh as the brief allows, and Python on the captures in the scratchpad to compare pixels and measure columns. I ran no build, no test and no gallery, and posted nothing. Two `git fetch` calls went beyond the brief's list: I used them to see main's and #1665's new heads. They changed no branch and no file, and I deleted the one ref they made.

**Verdict: no must fix, three should fix, nine optional.** The code, the runs and the drawn order hold. The three should-fix findings are about what the page and the sheet say, and about a collision that opened after the sheet was posted.

### What holds

**The code**
- `git diff 413f0f4c 0e8f6afc -- modules platform tools tests` changes one line: the comment at `modules/rebarx/mbi.rebarx.ui/RebarXTables.cs:307`.
- `git diff 24a0fd53 0e8f6afc` is empty, so the two trees are identical.
- `413f0f4c`'s scroll (`tools/gallery/RebarXScenarios.cs:138-141`) is the same call as the one in `pile-types` (`:124-125`), `pile-types-problems` (`:126-131`) and `marked-pile-types` (`:217-218`). The call is `ShowColumn(form, RebarXTables.HeaderOf(PileTables.Types, PileTables.TestPile))`.
  - It scrolls only when Test pile is not wholly in view (`:342`).
  - `old-pile-types` at 1100 × 640 is pixel-equal in `cap8` and `cap8b`.
- `987809a9` is the exact inverse of `8e3f7bae`: its diff equals `git diff 8e3f7bae 11ae363e`.
- #1654 (`23c2a26b`) equals #1607's last head, `1caf0a4a`, on all 13 of #1607's code files. `git diff 9f3293a9 1caf0a4a` is empty on those files.
- `86b5a718` differs from #1654 on five files: `RebarXDrawingTab.cs`, `TableView.cs`, `TableRecordTests.Kinds.cs`, `DrawingTabTests.cs` and `PageBodyTests.cs`.
  - Each difference is main's own: #1605, #1630 and #1602, which reached #1607 through `ee298ae9`.
  - The mock already held all of them.
- `413f0f4c` differs from `4f2c125b` only in the mock's 12 files, so the captures ran on exactly #1654's code.
- #1607's 27 files share none of the mock's 12.

**The ruling, drawn.** I read -7970605970 and looked at all 8 changed pictures.
- At 1100 × 640, every Pile types picture, light and dark, reads: Type, ×, Diameter, Cover, Cage length, Pile count, Mass per pile, Mass, Checks, Bottom cover, CSL tube count, Test pile.
  - The results sit right after Pile count, and both new inputs sit after Checks.
  - #1607's own record of its order, -7969865190, reads the same.
- #1607 adds results to Pile types and to the zone tables only.
  - The mock adds no input to a zone table, and Piles has no results.
  - So no new #1132 input stands before #1607's results anywhere.
- Platform follows Toe (`RebarXTables.cs:308`).
- Tab passes over the three results (`platform/mbi.platform/Window/Table/TableEditor.Input.cs:530-566`). The order therefore adds no key press between Pile count and Bottom cover.

**The pictures and the runs**
- Captures, `cap7b` against `cap8b`, compared on all four channels: 174 compared, 160 equal and 14 different.
  - The 14 are exactly the seven Pile types states, each at both sizes.
  - Alpha differs nowhere.
- `cap8` against `cap8b`: only `old-pile-types` at 600 × 400 differs, light and dark.
- Every run in `cap7b`, `cap8` and `cap8b` is version 1.0.1.90, at 144 DPI and PerMonitorV2, and every scenario was captured and settled: A 118, B 20, C 20, Abefore 16.
  - `cap8b` ran from 22:55:43Z to 22:57:08Z, after `413f0f4c` and before `aaa2d602`.
  - `markers.md` and `model-1132.json` are byte-equal to round 7's in every run, and `models/` equals `cap8b`'s.
- Pictures, `shots-r7` against `shots`: 79 of 87 are equal and 8 differ, as claimed.
  - The eighth is v26's Pile types comparison.
  - Its concept half moved by at most 27 levels, with no pixel over 32: that is re-encoding.
- `measure-r8.json` equals `measure.json`.
- `docs-1132` equals the built page. #1631 at `b5f8f49c` holds the same 125 files; nine text files differ only in line endings.

**The page's words**
- The intro matches how each item settles.
  - Two items are matched in the mock: 3, Platform, and 7, the two inputs.
  - The others are filed on #1289, #1377 or #1395, or settled by an answer (#1291).
- The mapping row names v26's columns as they are drawn in `docs/rebarx/pages/2026-12-16-piles-module-concept-v26/v26.html`.
  - That file's Pile types table has Mark, Diameter, Cover, Cage, Piles, Steel per pile, Total and Checks.
  - #344's later inputs come after Checks.
  - v26 has no Bottom cover.
- The page says nothing reads CSL tube count or Test pile yet. That holds: in `modules`, nothing reads `PileTypeRow.CslTubes` or `.TestPile` beyond V-01 (`PileScheduleBuilder.cs:244-247`).
- The paste rule is where the page says it is, `TableEditor.Input.cs:137-176`. How far it reaches is in R8-4.

**The record**
- Every claim on `stage4-r8.md`'s changed lines holds at `0e8f6afc`, except where a finding below says otherwise. The changed lines are 1, 3, 5, 11-12, 14-25, 32, 50, 51, 57, 134, 174-175, 184 and 186.
- The posted comments equal their files, apart from a trailing newline. They are -7971294513 (edited at 23:20:30Z), -7971276235 and -7969940328.
- `stage5.md` carries round 7's review word for word.

**The counter**
- It reproduces every claimed count:
  - 21 rows in 7 files at `0e8f6afc`;
  - 23 in 7 at `ce826907`, and also at #1597's last head, `c3a4ad61`;
  - 23 in 8 at #1651's `b8fc3086`;
  - 25 in 8 on the merge `bbdb6d02`.
- My own search found no positional Piles row that it misses:
  - **Tests:** `Sheet.Read`, `ReadNamed` and `ReadUnder`, `Store` dictionaries, `object[]` literals and index writes.
  - **The gallery:** `TableEditorSamples.Pile()` fills Platform by name, and `RebarXScenarios.cs:510-511` index Pile types, not Piles.
  - **Production:** `PileInput` reads Piles by name and writes none.
  - **The core's tests:** they read JObjects by name, and `PileRow`'s `platform` is its last optional parameter (`Inputs.cs:1241-1242`).
- The docs pages' measuring programs have 8-value rows, but no project builds them, as round 7 found.

**The other axes, on round 8's changes**
- **Values and contrast:** round 8 types no value and adds no colour. The results' derived look is main's (#1562, #1607).
- **Native-first and Excel's thread:** nothing new is drawn.
- **Cost:** no request is added. The scroll runs in the gallery only.
- **Smallest size:** Type stays frozen at 600 × 400 in every picture, so nothing that identifies a row is cut. R8-1 covers what else that size hides.

### Findings

**R8-1, should fix: the page names one cost of the ruling. At the minimum size there is a second, and no picture shows it any more.**
- The ruling itself is not in question; the page's account of its cost is. Item 7 says "The rule has one cost", meaning the paste.
- **Round 7.** Every Pile types picture at 600 × 400 showed the table as it opens. CSL tube count and Test pile were in view.
  - The rows' lines end at x = 836 in `cap7b`, where the last column ends.
  - The view runs to x = 950: the lines run that far in `cap8`.
- **Round 8, before the scroll.** With the three results in front of them, the inputs open past the edge. The capture is `cap8/A/RebarX-clay-light-1132-old-pile-types-600x400.png` in the scratchpad, taken at `9f3293a9`.
  - Bottom cover ends at x = 872.
  - CSL tube count is 126 px wide and shows 78 px: its header is cut, and its right-aligned values are out of view.
  - Test pile, 74 px wide at x = 998-1072, is wholly out of view.
  - `stage4-r8.md:17` records this, but as the reason for the scroll, not as a cost.
- **Round 8, after the scroll.** In round 7, `ShowColumn` did nothing at 600, because Test pile always fit. It now scrolls all four Pile types states, and `413f0f4c` added the fourth.
  - No picture shows how Pile types opens at the minimum size.
  - In v26's comparison, v26's table appears as it opens, beside the mock's table scrolled: Diameter is out of view and Cover is cut to 14 px (x = 207-221).
- Q3 asks the owner to confirm "the placements … as drawn".
- **Fix:**
  - Name the second cost in item 7. At 600 × 400 the two new inputs open past the edge and need a scroll. Placed before the results, they would end at x = 836, as round 7's captures show: 114 px inside the view.
  - Let one picture show the table as it opens. `cap8`'s capture is already taken.
- Axes 5, 7 and 8.

**R8-2, should fix: #1665 is not on the collisions line. It changes how every grid in the mock is drawn, and it shares three of the mock's files.**
- #1665 is a draft for #1377's task 3.
  - It opened at 23:35:55Z, after the sheet's last edit at 23:20:30Z.
  - Its RebarX part was committed at 23:47:48Z, as `728bcb5b`.
- The three files it shares with the mock:
  - `platform/mbi.platform/Window/Table/TableEditor.Input.cs`: its `Widen`, near `:841-870`, away from the paste rule;
  - `modules/rebarx/mbi.rebarx.ui/RebarXTables.cs`: `Millimetres` becomes internal;
  - `modules/rebarx/mbi.rebarx.ui/RebarXDerived.cs`: From–to's unit.
- `git merge-tree` of `0e8f6afc` with `728bcb5b` is clean.
- What it changes in every picture:
  - a header shows its unit;
  - a number header stands on the right;
  - the columns fill the width.
- In Pile types, six headers before CSL tube count gain a unit:
  - Diameter, Cover, Cage length and Bottom cover take "mm" (`RebarXTables.cs:112-115`);
  - the two masses take "kg" (#1665's `RebarXResults.cs`).
  - The wider headers push the two inputs further past the 600 × 400 view (R8-1).
- Item 6 on the page leaves units in the headers to #1377, and #1665 is that work, in flight.
- **Fix:**
  - Add #1665 to the collisions line: which lands second, and what each then draws again.
  - Link it from item 6.
- Axis 10.

**R8-3, should fix: in `pile-types-problems`, P3's Checks is drawn blank, but the build will count «1 error» there.**
- `stage4-r8.md:51` lists Checks on P1, P2, P4 and P5, and says nothing of P3. P3's Test pile is "Yse", and the cell is marked.
- The mock passes Test pile to the core as Yes or No:
  - `PileInput.cs:203` compares the option with Yes;
  - `Inputs.cs:1045` takes a `bool testPile`.
- So the core never sees "Yse". Checks counts only the core's issues that name the type (`RebarXResults.cs:406-426`).
- Stage 3 settled otherwise (`stage123.md`, Stage 3, point 1): the core takes a `TestPile` option, and V-01 refuses a value outside it.
  - V-01's issue names the type (`PileScheduleBuilder.cs:1971`).
  - So under the core PR, P3 shows «1 error», just as P2 does for its CSL tube count of 20.
- Round 8 is the first round to draw Checks, so it is the first time the mock's stand-in for the core shows in a picture.
- **Fix, either of:**
  - one sentence on line 51: P3's Checks is blank because the mock passes Test pile as Yes or No, and the core PR makes it «1 error»;
  - make the mock pass the option, and capture again.
- Axis 5.

**R8-4, optional: the page states the paste cost more narrowly than the probe found it. It never states it more widely.**
- Item 7 leaves out what the refusal says: «Error: [words pending #296]». So the window does not say why, which is the probe's own point (#1643 -7970715628).
- Item 7 says "a block pasted from Excel". The rule refuses any pasted tab-separated block, wherever it was copied from (`TableEditor.Input.cs:137-176`).
- Item 7 says a block that "spans the results". A block that only reaches into them is refused too. The probe's `30⇥80` at P1's Pile count is refused at Mass per pile.

**R8-5, optional: the dash sentence in `stage4-r8.md:51` blames P4's and P5's diameters, which are not the whole cause.**
- P4 and P5 are made with only a Diameter and a Cage length (`RebarXScenarios.cs:513-519`), as `pile-types`' P4 is (`:294-302`).
- That P4 shows the dash with a valid Ø1500 (`stage4-r8.md:50`).
- Only P1's dash is its diameter's doing.

**R8-6, optional: the record gives the wrong reason for the revert.**
- It is worded three ways:
  - "when its tests failed on main" (`stage4-r8.md:5`);
  - "when main's tests failed" (`:174`);
  - "when main's tests failed on the merge commit" (`dispositions-r7.md:28`).
- `23c2a26b`'s message says main's run "had crashed in Platform.Tests' x86 test host (#1622's flake)". The same tree had passed as the PR's own run.
- "Its tests failed" blames #1607's tests.

**R8-7, optional: the footer names the wrong commit for the captures.**
- It says the pictures are captures of the mock "at 0e8f6afc, which holds today's main".
- They were taken at `413f0f4c`, as `stage4-r8.md:57` says: the same code apart from one comment.
- Main is now `fc858ea8`.

**R8-8, optional: `dispositions-r7.md:28-29` went out of date three minutes after it was posted.**
- Posted at 23:09:31Z, it says two things:
  - #1378 part 2 "comes back as a new PR";
  - the mock "merged today's main (`ff542c42`)".
- #1654 merged at 23:12:38Z.
- The page embeds those lines word for word with no dated note. The R6-3 correction does carry one.

**R8-9, optional: the R6-3 correction says too much.**
- `dispositions-r6.md:18` says "these lines were stale when posted".
- Line 15 was: `e2d2559d` moved #1607's results at 22:17:00Z, before the post at 22:22:11Z.
- Line 17, "Main has no result columns yet", stayed true until #1607 merged at 22:56:51Z.

**R8-10, optional: when a Piles entry has no braces, the counter's dictionary form reads the next entry.**
- `docs/rebarx/pages/2026-12-22-1132-input-columns/count_piles_rows.py:91` (on #1631) takes the first "{" after `[PileTables.Piles] =`, wherever it is.
- At `tests/RebarX.UI.Tests/Fixtures.cs:110`, the entry is `[PileTables.Piles] = PileCells().ToArray(),`, so the brace it takes is Caps' entry, on `:111`.
- No count changes today.

**R8-11, optional: "if they merge first", at `stage4-r8.md:174`, no longer holds for #1597.**
- #1597 merged at 23:39:07Z as `fc858ea8`, whose tree is its head `c3a4ad61`'s.
- Main now holds 23 positional Piles rows in 7 files, and will hold 25 in 8 if #1651 lands before the UI PR.
- Main still shares no file with the mock, and `git merge-tree` of `0e8f6afc` with `fc858ea8` is clean.

**R8-12, optional: row 1's class does not say who decided.**
- `stage4-r8.md:134` keeps the class "N (owner)", but the row now cites two coordinator's rulings: round 7's on Platform, and this round's on Pile types (-7970605970).
- Neither is the owner's answer.
- "N (owner; the coordinator's rulings)" would say who decided.

### Not checked
- How #1665's grids would look on these pages: nothing draws them yet.
- What only a live window shows, such as a tooltip or a scroll made with the keyboard. I read these from the code only.

### Summary
- Must fix: 0.
- Should fix: 3 (R8-1, R8-2, R8-3).
- Optional: 9 (R8-4 to R8-12).

**What was done with round 8's findings** (-7972702364), word for word:

## #1132 step 3, stage 5 round 8: what was done with each finding

Round 8's review is -7972543149: no must fix, three should fix (R8-1 to R8-3) and nine optional (R8-4 to R8-12). Each is answered in round 9. Round 9 also adds the page's Q3, the paste question, by the coordinator's ruling (-7971711132; #1658). Stage 5's ninth round reviews Q3 alone, and its tenth reviews this.

**Should fix**
- **R8-1, done.** One picture now shows Pile types as it opens.
  - `pile-types` opens as the window does, unscrolled (`tools/gallery/RebarXScenarios.cs:126`, at `614cb499`). At 600 × 400, CSL tube count is cut and Test pile is out of view.
  - The other three Pile types states still scroll to Test pile.
  - v26's comparison takes `pile-types`, so it now sets both tables as they open.
  - The concept section's Pile types item names this as the order's second cost, beside the paste.
  - Every state was captured again at `614cb499`. Only `pile-types`' two captures at 600 × 400 changed, compared on RGB. The page's pictures that changed are the two of `pile-types` and v26's Pile types comparison.
- **R8-2, done.** #1665 (#1377 task 3, a draft) is on the collisions line:
  - it shares three of the mock's files;
  - `git merge-tree` finds no conflict outside `RELEASE_NOTES.md`;
  - its units in the headers push the two inputs further out at 600 × 400.

  The concept section's grids item names it too.
- **R8-3, done.** The `pile-types-problems` row now says why P3's Checks is blank: the mock passes Test pile to the core as Yes or No (`PileInput.cs:203`). The core PR gives the core the option and V-01 to refuse a value outside it (stage 3, point 1), so there P3 shows «1 error», as P2 does. The mock does not change for it: that is the core PR's work.

**Optional**
- **R8-4, done.** The concept item says a block pasted across the results is refused "from Excel or not". Q3's option A quotes the refusal's placeholder words.
- **R8-5, done.** The dash sentence gives each cause: P1's refused diameter, and P4's and P5's being made with only a Diameter and a Cage length, as `pile-types`' P4 is.
- **R8-6, done.** The sheet says #1607 was reverted when main's run crashed in Platform.Tests' x86 test host (#1622's flake). The page gives no cause.
- **R8-7, done.** The runs are at `614cb499`, the head the page and the sheet name.
- **R8-8, done.** Round 7's dispositions (-7971276235) carry a dated note that #1654 overtook them three minutes after posting.
- **R8-9, done.** Round 6's R6-3 correction (-7969940328) now says that only the first of its three lines was stale when posted. The last held until #1607 merged at 22:56Z.
- **R8-10, done.** `count_piles_rows.py` takes a brace only when it opens the entry's own value. No count changes.
- **R8-11, done.** The counts are given at the new head:
  - 23 rows in 7 files at `614cb499`, which holds #1597 through #1668;
  - 25 in 8 with #1651.
- **R8-12, done.** Row 1's class reads "N (owner; the coordinator's rulings under #1644)".

**The mock** is at `614cb499`. It holds main `30e64033` and the scenario change; nothing else changed.

**Round 9** (-7973125756), word for word:

## #1132 step 3, stage 5 round 9: independent review of the page's Q3 (pasting from Excel across Pile types' results)

I did not write this page. This review covers only Q3 and what it changed:
- the diff from round 8's builder, `page-1132/build.py` in the scratchpad, to `page-1132-r9/build.py`: Q3, the lead, the title, the v26 item's new sentence and question.json's fourth question;
- the page and the questions it writes, `dry1132r9/index.html` and `dry1132r9/question.json` in the scratchpad.

The rest of round 8's change is the other reviewer's. Below, `build.py` is `page-1132-r9/build.py` and `question.json` is `dry1132r9/question.json`, both in the scratchpad.

I read the brief, the `mbi-ask` skill, stage 5 of the `mbi-design` skill and `.claude/mbi-design-profile.md`. I used git and gh as the brief allows. I ran the builder once, on a copy of `page-1132-r9/` in a folder of my own outside the repository; the folder is now deleted. I ran no build, no test and no gallery, and posted nothing.

**Verdict: no must fix, five should fix, seven optional.** The ten outcomes, the counts and the four probes hold, and nothing about pasting is built. The should-fix findings are about what Q3 tells the owner:
- who decided the rule;
- which ways out it offers;
- the numbers its options carry;
- what else the rule reaches.

### What holds

**The outcomes.** I applied `PasteText` (`platform/mbi.platform/Window/Table/TableEditor.Input.cs:148-224`) by hand to each of the ten pastes, in both orders.
- As drawn, 5 are taken and 5 are refused. With the results after the inputs, all 10 are taken. Each cell of the table, the counts in Q3's text and #1643's four probes (-7970715628) agree.
- Every refusal falls on Mass per pile, the first read-only column the block reaches (`:167-176`). It shows in the block's first line, before the past-the-last-column check (`:177-181`). "Where Bottom cover's value would land" is right in all five.
- No case runs past the last column. The builder's `paste()` checks the two in the code's order (`build.py:484-489`).
- The paste skips the × (`:163-164`), so it changes no outcome.
- Pile types has no hidden column and no filled one. Only the zone tables call `SetFilled` (`modules/rebarx/mbi.rebarx.ui/RebarXContent.cs:977-985`).
- On the new row, the block's first line fills the «*» row and later lines become inserted rows (`:188-189`, `:213-219`). So three rows pasted there are taken, with the results after the inputs.
- A's second paste goes into a new type whose insert may still wait. It is kept and sent when the insert ends (`platform/mbi.platform/Window/TableEdits.cs:188`, `:376-418`).
- In a release build under Q2's A, the two new inputs are absent. A whole row is then the older workbook's 6 values, and every outcome stays the same.
- A's cost is true. The refusal reads «Error: [words pending #296]», word for word as #1643's probe found it. That is `ErrorPrefix` and `PasteOverDerived`, which is `Pending` (`platform/mbi.platform/Window/Table/TableEditorParts.cs:15`, `:18`, `:33`; `TableProblemWords.cs:21`). RebarX gives its results no refusal of their own (`modules/rebarx/mbi.rebarx.ui/RebarXResults.cs:173`).

**The ruling's other points.**
- The set of pastes is a row copied whole, the common partial blocks, and whole rows of several types. The row copied whole has 8 values, or 6 from an older workbook. None of the ten is a block nobody would copy.
- "Both answers to To confirm keep this one order" is true. Neither "As drawn" nor "Keep today's two lines" touches Pile types' order (question.json's third question). R9-2 is about what the sentence leaves unsaid.
- A comes first and is marked recommended, on the page and in question.json, and the builder checks this.
  - A names its reason and its sources.
  - It marks as the session's own the weighing of a second paste against a study.
- B promises no design: the study "decides how such a block lands".
- The place is right:
  - Q3 follows To confirm in the nav (Q1, Q2, To confirm, Q3, Against v26, …), in the sections, and in question.json (Q1, Q2, The rest, Q3).
  - To confirm is the only question that holds Pile types' columns: their words, and the look of a blank CSL tube count.
- Nothing about pasting is built. The mock's only change to `TableEditor.Input.cs` makes `ReadClipboard` internal, for the record's editor (`git diff 4f2c125b 0e8f6afc`).

**The rest of the page.**
- The lead and the title say three questions.
- The v26 item's new sentence points at Q3 and agrees with it.
- No other text duplicates Q3. The page's other sentences on pasting are about the record's own editor, in the reference sheet and the review record.

**The builder.**
- Built from a copy, it writes a page and a question.json that are byte for byte the same as `dry1132r9`'s, and its checks pass.
- Q3's digits come from the model's Pile types columns (`build.py:470`) and from the cases' own rows (`:492-515`).
- A typed 7 or 11 in Q3 stops the build. A typed 4 would not, because the model allows 4 elsewhere. The code writes every count in Q3, so none is wrong today.

**Collisions.**
- Open PRs on the grid's files:
  - #1665 changes `TableEditor.Input.cs` only in `RoomForColumn`, in two hunks from line 841.
  - #1626 changes `TableEditor.cs` and `TableRecord.cs`.
  - #1599 changes `TableView.cs`.
  - None of them changes the paste rule.
- Open issues on pasting:
  - #1658 is Q3's own record.
  - #1664 is R9-5.
  - #1610 is on the page's list of filed issues.
  - #1441 and #1442 are about batches that wait. #1441 says no page reaches its case today.

**The other axes, on Q3.** Q3 draws nothing. So values, contrast, Native-first, Excel's thread and the smallest size do not arise. A costs nothing to build. B's cost is the subject of R9-3.

### Findings

**R9-1, should fix: Q3 tells the owner that he chose A on #147's row 28. The record shows that the study answered row 28 from the sources, and that he reviewed the answer.**
- Q3 says "your A on #147's row 28" twice: in its first paragraph and in A's source (`build.py:550`, `:524`). It also says "Your two decisions meet here" (`:555`).
- What the record on #147 holds:
  - **Stage 2's map** (-7747853481) gives row 28 class N, with options A and B, and says "Recommend A". That is the session's recommendation.
  - **Stage 3's answers** (-7748702806) hold three choices by the owner: the row mark, the row height and the loading state. The map's other N rows, 28 among them, "are answered from the sources".
  - **-7761004514** answers row 28 as class R, from design 3.6.4 step 1, 3.9 and SP-E2, and says "The owner reviews these answers".
  - **Stage 6** (-7768873517) records the owner's three choices: the row marks, the ×'s place and the ×'s look. Paste is not among them. The stage-6 page drew "paste refused over From" (`docs/platform/pages/2026-12-16-ws7-stage6/SHEET.md:16`).
- The label began in #1643 -7970715628, as "#147's stage 3 row 28 (the owner's A)". From there it went into:
  - the coordinator's ruling (-7971711132);
  - #1658;
  - #1378's merge note (-7971580293);
  - this round's brief.
- `mbi-ask` cites each recommendation's source as it is, and a source and an earlier answer are not the same thing. Told that he chose it, the owner weighs as his own a choice he did not make.
- **Fix:**
  - Cite the rule as it is. For example: "#147's row 28, which W-S7's study settled from the sources (design 3.6.4 and 3.9) and you reviewed with its pictures (#147 -7768873517)".
  - Write "Two settled rules meet here" in place of "Your two decisions meet here".
  - Tell the coordinator, so that #1658 says the same.
- Axes 1 and 5.

**R9-2, should fix: Q3 asks which rule gives way, and shows Pile types' order giving way, with its numbers. Yet it offers no option for that, and does not say why.**
- Q3 says "No source says which gives way" (`build.py:556`).
  - A keeps both rules. B changes the paste rule.
  - Moving the results is shown in the table's last column ("10 of the 10 would be taken"). No option offers it.
- "Both answers to To confirm keep this one order" (`:547-548`) is true. But it points at a question that never names Pile types' order: "The rest" asks about "the placements, the words, the two section lines, the derived CSL count and the long-text wrap".
- The ruling speaks of "each column order it offers" and of "the order question" (-7971711132). The page has one order and no question on order. The owner meets the other order only as a column to compare.
- **Fix, either of:**
  - **Say why the order is not on offer,** in place of the To confirm sentence. The order is the coordinator's ruling, from v26 (#1132 -7970605970). The last column shows #1607's first order only for comparison.
  - **Or, with the coordinator's word, offer it as C:** the results after the inputs, and all 10 pastes taken. Its cost:
    - a departure from v26's order, which the owner judges under #1644;
    - one anchor in `RebarXResults.cs:169-171`, which places all three results;
    - the Pile types pictures, drawn again.

    At 600 × 400 the eight inputs would then open in view and the results would need the scroll. Round 8's R8-1 measured the inputs ending at x = 836 with nothing after them, 114 px inside the view.
- Axes 5 and 6.

**R9-3, should fix: option B gives no number, and the options in question.json give none of the table's counts.**
- By `mbi-ask`, each option says with numbers what the output becomes, and the options in the question tool carry their numbers.
- On the page, B (`build.py:528-533`) says what a study does and what it costs, but it gives no count.
- In question.json (`:684-687`):
  - A says "two pastes", but not that 5 of the 10 are refused.
  - B says nothing that can be counted.
  - Q1's options carry their numbers; Q1's B, for example, gives "28 px".
- **Fix:**
  - A: "5 of the 10 pastes in the table are refused. A type, or many, goes in as two copies and two pastes."
  - B: "Once the study lands, all 10 are taken. Until then, as A." Also name what B reaches (R9-4).
- Axis 7, and `mbi-ask`.

**R9-4, should fix: the zone tables are left out. Their rows are already refused in the same way, and B would change them too.**
- Each zone table's From–to sits after Length (`modules/rebarx/mbi.rebarx.ui/RebarXDerived.cs:25`, `:42`). That puts it between Length and the table's last two inputs (`RebarXTables.cs:488-490`).
- Where a type is chosen (#1299 part b), Type and No. are "read-only and closed to a paste" (`RebarXContent.cs:977-985`).
- So all three zone tables already refuse a zone row copied whole from Excel.
- #1643 -7970715628 gives this as a reason that A breaks no source: "the zone tables already work this way around From–to". #1378's merge note says the same.
- Q3 narrows the rule to "a paste over a result" (`build.py:555`). The code refuses a paste at any read-only column (`TableEditor.Input.cs:169-176`).
- B says the rule "changes for every page" (`build.py:530`), without saying which pages.
- **Fix:**
  - In Q3, one sentence: the zone tables already refuse a zone row copied whole, at From–to.
  - The same fact beside A's source, as its precedent.
  - B's reach: Pile types and the three zone tables, including Type and No. where a type is chosen.
- Axes 5 and 10.

**R9-5, should fix: A's cost leaves out the window's own copy. Once #1664 lands, a row copied in the window cannot be pasted back whole.**
- #1664 (open, filed 2026-12-22 23:35Z) is done when "A copy of whole rows holds only the table's own columns, in Excel's order". It says it did not check what the window's own paste does with that copy.
- Under A, that copy pasted back on Pile types' new row is the "whole row" case, refused at Mass per pile.
- On a zone table it is refused at From–to, or at Type where a type is chosen.
- Today's copy is refused too. It begins with a blank field, and holds the ×'s text and the results' values.
- So under A, starting a new type from a copy of another takes two pastes, as one from another workbook does. With the results after the inputs, or after B's study, the copy would paste back whole.
- **Fix:** one sentence in A's cost, and #1664 named on the page as a collision.
- Axes 9 and 10.

**R9-6, optional: two details of the table.**
- **The ×.** The order sentence leaves out the × after Type (`TableEditor.cs:1157-1168`). The paste skips it (`TableEditor.Input.cs:163-164`). Saying so would stop a reader asking whether the × breaks a paste too.
- **A type's values without its name.** That row reads "Diameter to Bottom cover" (`build.py:499`), which is an older workbook's block, as probed on #1643. In a #1132 workbook, a type's values without its name are Diameter to Test pile, 7 values. The outcome is the same.

**R9-7, optional: what "Taken" rests on.**
- "Taken" means that the block reaches no read-only column. But:
  - each value is still checked against its column (`TableEditor.Input.cs:194-203`);
  - a new row's Type is judged with the whole batch (#555).

  One clause would say so.
- The window's order is typed (`build.py:474`), and the outcomes come from a Python copy of `PasteText` (`:479-490`).
  - Six of the ten pastes were never run in the window.
  - #1643's probe ran at #1607's head, which had six inputs.
  - I checked all ten by hand, and they agree.
- The gallery could dump the window's column order with the model, as it dumps the Excel columns. The table would then rest on the code.

**R9-8, optional: the builder does not check Q3's quoted words or its probe.**
- These are typed: «Error: [words pending #296]» and "Each did as the table says" (`build.py:526-527`, `:553-554`).
- #1643 is not in `RECORD` (`:35-36`), so no `page.quote` checks either one.
- The probe's count, "four", is written as a word, which the number check cannot see.
- The footer says two things that do not hold for Q3 (`:644-650`):
  - that the page's words are read from the code or quoted from the record;
  - that build.py checks every quote.

  Q3's words are right today (see What holds).
- **Fix:** read the prefix and `Pending` from `TableEditorParts.cs` at the mock, or copy #1643's comment into `record/` and quote it.

**R9-9, optional: words, against Supabase's copywriting guide (`apps/design-system/content/docs/copywriting.mdx@86c813ec`).**
- **"Both answers to To confirm"** uses a section's name as a noun. R9-2's fix replaces the sentence.
- **"10 of the 10 would be taken"** reads better as "all 10 would be taken".
- **"3 values, one a row"** (`build.py:513`) reads better as "3 rows of 1 value", as the row "3 rows of 8" does.
- **"#1643 probed four of them … Pile count and Bottom cover, and one value"** reads as five items. Write "Pile count to Bottom cover".
- **"on the cell where it stopped"** is vague. Write "on Mass per pile, in the paste's first row".
- **"outside the four lanes"** is not explained, and the guide's Voice and tone asks that a precise term be explained when needed. Say what it means for the owner: another session builds it, beside step 3.
- **"#1631 and the UI PR"**, in B's cost: #1631 is this page's docs PR. Q2 calls the two builds "the core PR" and "the UI PR".
- **The count sentence breaks at 1:** "1 of these 10 pastes … are taken". No case reaches it today, but axis 7 asks for 0, 1 and many.
- **The active voice** reads more plainly, as the guide prefers: "As drawn, the window takes 5 of these 10 pastes and refuses 5."

**R9-10, optional: A's cost could name three more facts.**
- The refusal says nothing to a screen reader. #1610, already on the page's list of filed issues, covers a pasted value.
- #296, whose words would say why a paste is refused, is paused by the owner (#1658). So "Until #296's words land" has no date.
- No picture shows the refusal on Pile types. W-S7's stage 6 drew one over From, and the gallery could draw this one too.

**R9-11, optional: some text around Q3 is out of date.**
- The page's `claude:search` description (`build.py:652-655`) does not mention Q3.
- The builder's docstring (`:1-2`) and the title of `page-1132-r9/README.md` in the scratchpad ("two questions and what to confirm") predate Q3. They go to the repository with the page.

**R9-12, optional: one sentence outside Q3 now contradicts it.**
- To confirm's CSL item says that a blank CSL tube count shows its count "as Pile count's beside it" (`build.py:404`).
- In Q3's order, Mass per pile, Mass, Checks and Bottom cover sit between Pile count and CSL tube count.
- The sentence predates round 9, so it belongs to the other reviewer. It is named here because Q3 now states the order outright.

### Not checked
- Whether a read that binds A's new row between its two pastes could drop the second one: the case #1441 describes. #1441 says no page reaches that case today, and I did not trace it further.
- What Excel itself does with a block pasted across a table's calculated column, which B's study would weigh. I did not open Excel.
- Anything outside Q3 and what it changed.

### Summary
- Must fix: 0.
- Should fix: 5 (R9-1 to R9-5).
- Optional: 7 (R9-6 to R9-12).

**What was done with round 9's findings** (-7973127462), word for word:

## #1132 step 3, stage 5 round 9: what was done with each finding on Q3

Round 9's review of Q3 is -7973125756: no must fix, five should fix (R9-1 to R9-5) and seven optional (R9-6 to R9-12). The review confirmed Q3's ten outcomes by hand. Each finding is answered below; ten are done, one in part, and one is declined in part. The page's builder takes them as `patch_build_r9d.py`, after r9 (Q3), r9b (round 8's concept items) and r9c (the record's ids). Stage 5's tenth round reviews round 9's change and these answers.

**Should fix**
- **R9-1, done.** Q3 no longer says the owner chose A on #147's row 28. The record says otherwise:
  - stage 3's answers name row 28 among the N rows "answered from the sources" (#147 -7748702806);
  - -7761004514 settles it as class R;
  - the owner reviewed that answer with the stage-6 pictures, and his three choices there are elsewhere (-7768873517).

  So Q3 cites it as it is: "#147's row 28, which the grid's study settled from the sources and you reviewed with its pictures (#147 -7761004514, -7768873517)". "Two settled rules meet here" replaces "Your two decisions meet here".

  The label began in #1643 -7970715628, and went into the coordinator's ruling (-7971711132), #1658, #1378's merge note (-7971580293) and round 9's brief. A comment on #1658 says so (-7973126641), and the coordinator is told with the page.
- **R9-2, done the first way.** Q3 now says why the order is not on offer: "This order is not asked here: the coordinator ruled it, to match v26 under your rule (#1644; #1132 -7970605970)." The table's last column "shows that order only to compare". The sentence about To confirm's two answers is gone.

  Offering the other order as C needs the coordinator's word. The ruling (-7971711132) sets Q3's question as whether such a paste should be taken, so the page does not add C. The message that sends the page offers C to the coordinator.
- **R9-3, done.** Each option carries its counts, on the page and in question.json, which takes the same words:
  - A: "As today, 5 of the table's 10 pastes are refused, each whole, with nothing written";
  - B: "Once the study lands, the window takes all 10 of the table's pastes, each value still checked against its column; until then, as A".

  Both counts are computed from the cases.
- **R9-4, done.**
  - Q3's first paragraph says the zone tables already refuse a zone row copied whole, at From–to, after Length.
  - A's source gives them as its precedent (#1643 -7970715628).
  - B names its reach: Pile types and the three zone tables, for the longitudinal bars, the spiral and the rings; their From–to, and their Type and No. where a type is chosen.
  - The rule reads "a column that takes no input, such as a result", as the code refuses any read-only column.
- **R9-5, done.** A's cost names the window's own copy. Today's copy starts with a blank field and holds the × and the results (#1664, open). Once #1664 lands, the copy holds Excel's columns in Excel's order, so under A it too goes back in two pastes.

**Optional**
- **R9-6, done.**
  - The × gets one sentence: it takes no value, and a paste passes over it.
  - The seventh row is now "A type's values without its name, from a workbook made before #1132". It keeps Diameter to Bottom cover, the block #1643 probed, so each of the probe's four maps onto one row. In a #1132 workbook the block runs to Test pile, and the outcome is the same.
- **R9-7, done in part.**
  - Q3 says what Taken rests on: "Taken means the block reaches no column that takes no input: each value is still checked against its column, as a typed one is."
  - It says the table applies the grid's paste rule to the order the Pile types pictures draw.
  - It says #1643 ran 4 of the 10 in the window, at #1607's head, before #1132's two inputs.
  - Not done: a gallery dump of the window's column order. It would cost a mock change and a fifth capture run, and change no outcome. The review's own check of all ten, by hand against `PasteText`, agrees with the table.
- **R9-8, done.**
  - #1643's comment is in the page's record, as `probe-1643.md` (#1643 -7970715628). The refusal's words, «Error: [words pending #296]», are a quote the builder checks word for word against it.
  - The builder checks the four probed cases against what the probe saw, and writes no page if one differs.
  - The probe's count is a digit now, so the number check sees it.
  - The footer says "quoted from the record".
- **R9-9, done.** Every wording point is taken:
  - "all 10";
  - "3 rows of 1 value", beside "3 rows of 8 values";
  - "Pile count to Bottom cover";
  - "on Mass per pile, in the paste's first row";
  - B's place explained: "in the platform's grid, which every module's tables share: its own piece of work, outside RebarX's four tracks";
  - "the core PR and the UI PR";
  - the count sentence in the active voice, "As drawn, the window takes 5 of these 10 pastes from Excel and refuses 5", which reads at 0, 1 and many.
- **R9-10, done in part.**
  - Done: A's cost says that #296 is paused, so its words have no date (#1658).
  - Declined: that the refusal says nothing to a screen reader. #1610 itself says the grid's own refusals are announced. A refused paste goes through `RefusePaste` to `ShowRefusal` (`platform/mbi.platform/Window/Table/TableEditor.Input.cs`, at the mock), and that is the announced path #1610 names. #1610 is about the record's refused value.
  - Declined: a picture of the refusal. It would need a gallery state and another capture run, for words Q3 quotes and the builder checks. W-S7's stage-6 page drew the same refusal over From (`docs/platform/pages/2026-12-16-ws7-stage6/SHEET.md:16`).
- **R9-11, done.** The builder's docstring and the page's search line name Q3. The README's title says three questions.
- **R9-12, done.** To confirm's CSL item reads "as Pile count's (#1562)", without "beside it".

**The page** builds clean at 429 KB, with 87 pictures and 7 checked quotes. The layout check is clean at 1024, 720 and 375 px. At 375 px, Q3's table scrolls inside its box. Q3 was looked at once as drawn.

**Round 10** (-7974162867), word for word:

## #1132 step 3, stage 5 round 10: independent review of round 9's change

What was reviewed:
- the mock-up, from `0e8f6afc` to `614cb499`;
- the captures in `$S/cap9`, against `$S/cap8b`;
- the page that `$S/page-1132-final/build.py` writes to `$S/dry1132r10/`;
- its record, in `$S/page-1132-final/record/`;
- the comments the brief names on #1132 and #1658;
- the counter, `count_piles_rows.py`.

`build.py`, `count_piles_rows.py`, `index.html`, `question.json` and the record files are equal, line for line, to those in #1631's head `094573a5`, under `docs/rebarx/pages/2026-12-22-1132-input-columns/`. So the line numbers below hold in both. Code lines are at `614cb499` unless a commit is named.

### What holds

**The change is what the record says.**
- The mock-up changes one thing of its own. `-1132-pile-types` no longer scrolls to Test pile (`tools/gallery/RebarXScenarios.cs:124-127`). The rest of `0e8f6afc..614cb499` is main's merge, which brings #1597 and #1668.
- **The captures.**
  - Run A: 116 of 118 files equal round 8's. The two that differ are `pile-types-600x400`, light and dark, and only in colour.
  - Runs B, C and Abefore are equal.
  - `markers.md` and `model-1132.json` are byte-equal to round 8's.
  - Run A was taken after `614cb499` was committed.
- **The pictures.**
  - I composed `$S/cap9` again with `compose.py` and `compose_v26.py`. That gives all 87 of the page's pictures, byte for byte.
  - 85 are equal to round 8's, and only the 3 named differ.
- **The builder,** run on a copy, prints "465 KB, 87 pictures, 7 quotes, checks clean". Its `index.html` and `question.json` are byte-equal to `$S/dry1132r10/`.
  - `dispositions-r9.md:58` says 429 KB. Nothing rests on that number.
- **The comments.** These equal their files: -7972543149, -7972702364, -7973125756, -7973127462 and -7972711836, and the edited -7969940328 and -7971276235.

**Q3's facts.**
- **The ten outcomes.** I worked them by hand through `PasteText` (`platform/mbi.platform/Window/Table/TableEditor.Input.cs:148-224`).
  - As drawn, rows 4, 5, 6, 9 and 10 are taken.
  - Rows 1, 2, 3, 7 and 8 are refused. Each is refused at Mass per pile, where Bottom cover's value would land.
  - With the results after the inputs, all ten are taken.
  - The counts on the page and in `question.json` agree. Both come from the same computed values (`build.py:522-526`, `:536-552`, `:719-722`).
- **The refusal.**
  - It reads «Error: [words pending #296]»: `PasteOverDerived` is `Pending` (`TableEditorParts.cs:15`, `:33`).
  - It shows on the closed column's cell, in the paste's first row (`TableEditor.Input.cs:169-176`).
  - It is announced: `RefusePaste` calls `ShowRefusal`, which calls `Announce` (`:746`, `:763`, `:772`).
- **The probe.**
  - Its four cases are the table's rows 2, 7, 8 and 9. They agree with `probe-1643.md`, which equals #1643 -7970715628.
  - It ran at `86b5a718`. That commit has the same `PasteText` and `RebarXResults.cs` as `614cb499`. The one difference is the mock-up's `ReadClipboard` made internal (`TableEditor.Input.cs:338-344`). So the probe holds for the order drawn.
- **#1664** is open. Its done line matches what A's cost says about a copy made in the window.
- **The `pile-types` picture** now opens unscrolled.
  - At 1100 × 640, every column is in view.
  - At 600 × 400, CSL tube count is cut, Test pile is out of view, and a scroll bar shows.
  - So the v26 item's sentence holds.
- **R8-3's sentence** on the sheet holds. The mock-up passes Test pile to the core as Yes or No (`modules/rebarx/mbi.rebarx.ui/PileInput.cs:203`), so P3's Checks is blank.

**mbi-ask on Q3.**
- A comes first and is marked. It gives its reason and three sources, and marks the session's own weighing as such (`build.py:539-542`).
- Each option gives its numbers, on the page and in `question.json`.
- The refusal is quoted, and `page.quote` checks it against `probe-1643.md`.
- **An interface question goes to the owner as a question.** `mbi-ask`'s "What is not put to the owner" would send it to To confirm. The coordinator's ruling (-7971711132) gives the reason it does not go there: two of the owner's decisions conflict, and no source settles which gives way. The page says so.
- **The layout check.** I served a copy of the page locally, opened it in the browser pane, and ran `checkLayout()`.
  - At 1024, 720 and 375 px wide it reports "layout: clean, nothing overlaps in 87 pictures", and the page is never wider than the window.
  - At 375 px, Q3's table scrolls inside its box (371 px in 343).
  - `layout_run.py`'s headless Edge returned empty pages on this machine, so the browser pane stood in for it.

**Against v26.** Both tables are set as they open, at both sizes. At 1100, v26's own Drawing pane cuts v26's table, which is how v26 opens. The comparison is fair.

**Round 8's and round 9's findings.**
- R8-1 to R8-12 and R9-1 to R9-12 are done as their dispositions say, except R8-6 (R10-4).
- Two answers are partial: R9-7's and R9-10's. The points they decline hold:
  - the refusal is announced, as shown above;
  - W-S7's stage-6 page drew the same refusal over From (`docs/platform/pages/2026-12-16-ws7-stage6/SHEET.md:16`).

**The eleven axes,** for round 9's change:

| Axis | Result |
|---|---|
| 1. References | Q3's citations hold (#147 -7761004514 and -7768873517; -7971711132; #1664). The zone tables' precedent is worded loosely (R10-2). |
| 2. Values | Round 9 changes no drawn value. |
| 3. Accessibility | The refusal is announced. Its words are #296's placeholder, as A's cost says. #1610 is filed. |
| 4. States | The unscrolled Pile types state is added. The refusal is not drawn on Pile types; that is declined, with a reason that holds. |
| 5. Honesty of the data | R10-1, R10-2 and R10-3. |
| 6. The project's rules | Nothing is built for B, as the ruling says. |
| 7. Words | R10-2. Q3's counts read right at 1 and at many: "1 value", "3 rows of 1 value", "5 values". |
| 8. The smallest size | Type stays in view in every Pile types picture at 600 × 400. R10-3 covers the captions. |
| 9. Cost | A's and B's costs are stated. B's study sits outside the lanes, as the ruling says. |
| 10. Collisions | R10-1 (#1626). #1665's head `3bdad2d8` already holds #1626, and its own three files merge clean with the mock-up. #1651 conflicts in `RebarXDerived.cs` and #1599 in `RebarXScenarios.cs`; the sheet names both. #1595 merges clean. |
| 11. The profile's own axes | Round 9 touches neither: native first, and Excel's thread. |

On collisions, the counter matches the sheet:
- 23 rows in 7 files at `614cb499`, at `30e64033` and at `3544089e`;
- 25 rows in 8 files at #1651's `e0dae5d1`.

### Findings

**R10-1, should fix: #1626 merged 96 seconds before the page was built. The page still draws main without it, and says it is open.**
- **The timeline.**
  - #1626 merged at 00:16:54Z as main `2cbdb4b7`.
  - `$S/dry1132r10/index.html` was built at 00:18:30Z.
  - #1631's head `094573a5`, at 00:20:28Z, merges `2cbdb4b7` into the page's own branch.
- **What the page says:**
  - the footer: the mock-up "at `614cb499`, which holds today's main" (`build.py:679`);
  - the sheet: "It holds today's main, `30e64033`" (`record/stage4-r9.md:5`);
  - the sheet again: "**#1626** (open, a draft) … **Order:** #1626 merges first …, and the UI PR fits its rows and its FitColumns to #1626's record, then draws Design and code and Detailing again" (`record/stage4-r9.md:167`). That redraw is now due, and the page does not have it.
- **The pictures show a Settings page that main no longer has.**
  - At `614cb499`, Detailing and fabrication has `Row(PileTables.CutLengthRounding)` (`modules/rebarx/mbi.rebarx.ui/RebarXSettings.cs:118`).
  - Main drops that row. It adds `Row(PileTables.RoundAsCode, RoundAsCodeSource)`, a check box headed "Round as the code says", after Bar shape reference (`RebarXSettings.cs:85` at `2cbdb4b7`).
  - "Marked: Detailing and fabrication's new rows" shows Cut length rounding at its top at 1100, with Twenty five mm under Value and One mm under Unit.
  - "Design and code from its top" ends at Cover at 600 × 400. With the new row, it would end one row sooner, at Ring lap, if the box's row is as tall as the others.
- **The owner is asked to confirm these pictures.**
  - To confirm asks for "As drawn": "Build the core PR and the UI PR as the page shows" (`question.json`).
  - Q2 tells the owner that his Excel runs the Developer build. Once that build holds #1626, his Settings page will not match these pictures.
- **Q1's numbers have not been measured with the new row.** These are option B's 28 px and its "three" cut Sources. The new row's header and its long BS 8666 Source may or may not change Column's width.
- **Fix.**
  - Capture again from the mock-up's merge of main.
    - The branch is already at `b7248398` (pushed at 00:21:42Z). It merges `2cbdb4b7` and keeps both sides of `EndTyping` (`platform/mbi.platform/Window/Table/TableRecord.cs:705-716` there). It leaves no `CutLengthRounding` reference in modules, platform, tools or tests. I reviewed it no further than that.
    - Then run `measure.py`, compose again and build again.
  - Correct the footer and the sheet's lines 5 and 167. #1626 merged as `2cbdb4b7`, and the redraw it asked for is done.
  - If the page must go before a new capture, at least correct those words, and name the pictures that still show Cut length rounding.
- This finding returns the page to stage 4. Axes 5 and 10.

**R10-2, optional: Q3 says the zone tables refuse a whole row "at From–to", and it calls #147's study by two names.**
- **What the page says.** `build.py:580` says: "The zone tables already refuse a zone row copied whole, at From–to, which sits after Length."
- **What the code does.**
  - Where a type is chosen, the page fills Type and No. They are read-only and closed to a paste (`modules/rebarx/mbi.rebarx.ui/RebarXContent.cs:978-986`; `platform/mbi.platform/Window/Table/TableEditor.cs:313-327`).
  - A type is chosen whenever Pile types holds one (`KeepCageType`, `RebarXContent.cs:949-958`).
  - A paste is refused at the first closed column it reaches (`TableEditor.Input.cs:169-176`).
  - So a zone row copied whole from Excel, which starts with Type, is refused at Type, with the same words. A paste reaches From–to first only when Pile types holds no type, or when it starts at Length.
- **B already says it right:** "their From–to, and their Type and No. where a type is chosen" (`build.py:551-552`).
- **Two names for one study.** `build.py:578` calls it "the grid's study". A's source, at `build.py:539`, calls it "W-S7's study". The writing guide gives one thing one name.
- **Fix.**
  - Reword the sentence: "The zone tables already refuse a zone row copied whole: at Type, which the page fills where a type is chosen, or else at From–to, after Length."
  - Use one name for the study in both places.
- Axes 1, 5 and 7.

**R10-3, optional: round 9's new 600 × 400 sentence types its size, and the captions do not say which Pile types picture shows the table as it opens.**
- **The size is typed.**
  - `build.py:628` types "at 600 × 400". Other size sentences use `narrow` (`build.py:198`, used at `:431` and `:677`).
  - The number check lets it pass only because 600 and 400 appear somewhere in `shots.json` (`build.py:724-729`).
  - `build.py:273`, from an earlier round, types "600" and "1100" the same way.
- **One caption names columns its picture does not show.**
  - `build.py:49` still captions the picture "Pile types: CSL tube count and Test pile".
  - Since `614cb499`, that picture opens unscrolled. At 600 × 400, it shows CSL tube count cut and Test pile out of view.
- **Three pictures are scrolled, and their captions do not say so.**
  - They are "Pile types with mistakes", "A workbook made before #1132: Pile types" and "Marked: Pile types" (`build.py:50`, `:54`, `:70`). Their scenarios scroll to Test pile (`tools/gallery/RebarXScenarios.cs:132`, `:143`, `:220`).
  - At 600, they show both columns, with Diameter and Cover scrolled out.
  - A reader who meets them first, in Q2 and To confirm, sees the opposite of the v26 item's sentence.
  - That sentence says "as the Pile types picture shows". It points at one of four light Pile types pictures without naming it. The right one is in its own section.
- **Fix.**
  - Use `narrow` at `build.py:628`.
  - Caption the unscrolled picture "Pile types as it opens".
  - Add "scrolled to Test pile" to the other three captions.
  - Have the v26 item say "the picture below".
- Axes 5 and 8.

**R10-4, optional: R8-6 is done in two of the three places it named.**
- R8-6 named three places: `stage4-r8.md:5`, `stage4-r8.md:174` and `dispositions-r7.md:28`.
- Two are done. The sheet now gives the real cause (`stage4-r9.md:5`, `:169`), and the page gives no cause in its own words.
- **The third is not.**
  - `record/dispositions-r7.md:28` still says "reverted as `8e3f7bae` when main's tests failed on the merge commit". That line was posted as -7971276235.
  - That comment was edited this round, at 00:02:21Z, to add R8-8's note.
  - The page quotes it word for word under "The review".
  - Even so, `dispositions-r8.md:23` says "R8-6, done."
- **Fix.** Add a dated correction to -7971276235 and to `dispositions-r7.md`, as was done for R8-8 and R8-9. Or say in the disposition that the posted record stays as written.

### Not checked

- **No live window, and no Excel.** The pictures are the gallery's. Excel's tables have no picture, as the page says.
- **The branch after round 9.** The mock-up's branch has moved to `b7248398`. I looked only at `EndTyping` and searched for `CutLengthRounding` (R10-1). The page under review does not come from it.
- **Q1's widths with #1626's row.** Not measured.
- **The zone tables' refusal at Type.** Read from the code, not run.
- **Contrast.** Round 9 changed only a scroll position, so I did not measure it again.
- **The layout check** ran in the browser pane's own colour scheme only. The geometry it measures does not depend on the scheme.
- **#1441's case.**
- **#1673.** It merged into main at 00:31:09Z, after `3544089e`, and adds one test file under `tests/RebarX.Core.Tests`. I did not run the counter on it.

### Counts

- Must fix: 0
- Should fix: 1 (R10-1)
- Optional: 3 (R10-2, R10-3, R10-4)

**What was done with round 10's findings** (-7974170255), word for word:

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

**Round 11** (-7975160843), word for word:

## #1132 step 3, stage 5 round 11: independent review of round 10's change

Scope: round 10's change only. That is the mock-up's merge of main `2cbdb4b7` (#1626) as `b7248398`, the captures in `$S/cap10`, the pictures in `$S/page-1132-r10/shots`, the builder `$S/page-1132-r10/build.py`, the page `$S/dry1132r11`, and the record: -7974162867, -7974170255 (`dispositions-r10.md`), -7974188828 (`stage4-r10.md`) and -7971276235's second note. I read the code at `b7248398`, compared the captures and pictures on pixels, ran the builder on a copy outside the repository, and ran `count_piles_rows.py` and three-way merges on scratch copies. I did not write this page.

### What holds
- **The posts.** -7974162867, -7974170255, -7974188828 and -7971276235 each equal their file in the record.
- **The merge.** `b7248398`'s parents are `614cb499` and `2cbdb4b7`. The mock's own change over main is the same as in round 9: `git diff 30e64033 614cb499` and `git diff 2cbdb4b7 b7248398`, over `modules/`, `platform/`, `tools/` and `tests/`, differ only in context lines. The one conflict is resolved as the sheet says. At `platform/mbi.platform/Window/Table/TableRecord.cs:711-714`, main's `if (line.Cells[ValueName] is RecordBoxCell) return;` comes first, then the mock's CRLF to LF.
- **The mock's code and the box.** I read the mock's `FitColumns` and its helpers (`TableRecord.cs:913-1085`), its `Pasted` and `PasteReader` (`:1095-1159`), and `EndTyping` with the box. I found no interaction.
  - A box has no editing TextBox, so `ShowEditor` never attaches a paste reader to it.
  - `FitColumns` measures the box as a plain cell. It is neither a text, a long text nor a choice, so its Value width is the check box's own, and its blank Unit adds 0.
  - The mock's Unit writes go to choice rows only. Main's `Tick` returns at once for any cell that is not a box.
- **The captures.** Every `cap10` capture was taken from 00:22:00 to 00:24:56Z, after the commit, and each is settled (gallery 1.0.1.90).
  - Against `cap9` on RGB pixels, the changed captures are 53 of A's 118, 10 of B's 20, 12 of C's 20 and 12 of the 16 before #1504, as the record says.
  - No Pile types, Piles or Pile caps capture changed. Six of A's changed captures, `old-top` and `old-design`, have no "settings" in their name; they are the old workbook's Settings.
  - Where a capture changed, it changed only in four places:
    - #1626's row and the rows below it;
    - the 1100 Design and code captures, from Detailing and fabrication's rows down, as that section lost its row (the last row moves from 886 to 905, and Minimum spacers per level comes into view);
    - the row cut at the top of the 1100 Detailing and sheet captures;
    - the scroll thumb (x 936-941 at 600).
  - The model the runs dump changed only in #1626's row. Settings' column Cut length rounding (a choice) became Round as the code says (a Boolean, starting TRUE), placed after Bar shape reference with its Source, and left Detailing. The three tables' descriptions are unchanged (943, 373 and 412 characters).
- **The pictures and the page.**
  - Recomposing `cap10` with `compose.py` and `compose_v26.py` gives all 88 files of `shots` byte for byte: 87 pictures and `shots.json`.
  - 51 of the 87 pictures differ from round 9's, and none changed size.
  - Round 10's builder, run on a copy with `--mock b7248398`, the `cap10` models and the folder's `shots`, `measure.json` and `record`, prints "checks clean". It writes `index.html` and `question.json` byte-equal to `$S/dry1132r11`.
  - `stage5.md` rebuilds byte-equal from its eighteen parts.
  - `question.json` is unchanged from round 9.
- **#1631 at `9e22c8e6`.** Its page folder holds the same 133 files as `$S/docs-1132` had in round 10. Ten differ only in CRLF, under `text=auto`.
- **The measurements.**
  - `measure.json`'s states and titles are unchanged, so every column width is unchanged. That covers Q1's 28 px, B's 237 against 209 for Value.
  - The cuts are as the sheet says:
    - from the top of Design and code, A and C cut `[379, 463]` at 1100 (Round as the code says and Longitudinal lap), 2 of 17;
    - at 600 they cut `[253, 295, 379, 463, 547]`, 5 of 9;
    - B adds Ring lap at 1100 (547) and Spiral lap at 600 (505), and keeps Verticality tolerance at 600 (`B-design`, 371, unchanged since round 9).
  - So Q1's "three that A and C show whole" holds, and the new rows still cut 0 of 16 and 0 of 10.
- **The row counter.** It gives 23 rows in 7 files at `b7248398`, `614cb499`, `2cbdb4b7` and `1d965897`; 25 in 8 at #1651's `e0dae5d1` and at its newer `92f554c6`; and 23 in 7 at #1665's `7f3c4f0e`.
- **Collisions as the sheet states them.**
  - At #1651's `e0dae5d1`, `RebarXDerived.cs` and `RebarXScenarios.cs` each conflict with the mock (1 and 2).
  - #1665 shares `RebarXDerived.cs`, `RebarXTables.cs` and `TableEditor.Input.cs` with the mock and merges clean, at `3bdad2d8` and at `7f3c4f0e`.
  - #1599 still conflicts in `RebarXScenarios.cs`.
- **Main after the mock's merge.**
  - #1674 (`3544089e`) is a progress page.
  - #1673 (`1d965897`) adds 18 lines to `tests/RebarX.Core.Tests/CodeRoundingTests.cs`.
  - Neither touches a file of the mock's or anything the page draws.
- **R10-2 is done.**
  - `ZoneFillOf` (`modules/rebarx/mbi.rebarx.ui/RebarXContent.cs:981` at `b7248398`) makes Type and No. filled, read-only and closed to a paste when a type is chosen, so Q3's "at Type" is right.
  - Q3 and A's source both say "the grid's study". "W-S7" survives only inside quoted record text.
- **R10-4 is done.** The second dated note on -7971276235 is accurate. `8e3f7bae`'s message says main's run on the merge commit failed. `23c2a26b`'s message says the run crashed in Platform.Tests' x86 host.
- **R10-3 is done in three of its four parts** (R11-4).
- **#1626 on the page's questions.**
  - Q1's three wordings and their numbers hold.
  - Q2's 15 and 18 hold for #1132's columns (but see R11-5).
  - To confirm's placements hold: 10 rows under Design and code, 2 under Detailing and fabrication, 3 under Drawing sheet after Key plan piles, and no row there already moves.
  - The v26 Settings comparison stays fair. Its mock half shows Design and code's lower rows and Detailing down to Minimum spacers per level. #1626's box is not in its view, and no v26 item depends on it.
  - Every "Cut length rounding" on the page is inside a quote from the record.

### Findings

**R11-1, optional: round 10's record says #1626 changes, and shows its row in, every Settings picture. It changes 51 of 73, and its row is in 15.**
- **Where.**
  - `record/stage4-r10.md:3`: "main's #1626, which changes every Settings picture".
  - `:14`: "So Design and code has one row more and Detailing and fabrication one fewer, in every Settings picture."
  - `:18`: "Each Settings state shows #1626's row".
  - `:32`: "round 10 the 51 that draw Settings, #1626's row in each".
  - `docs/rebarx/pages/2026-12-22-1132-input-columns/README.md:26` at #1631's `9e22c8e6`: "#1626, whose box row now stands in every Settings picture".
  - The page quotes the sheet word for word under "The mock-up and its reference sheet", so the owner reads them too.
- **What the pictures show.**
  - 73 pictures draw Settings: 72 of the mock's, and v26's whole Settings page.
  - 22 of the 73 are byte-identical to round 9's:
    - in both themes, `blank-sheet` with its q1b and q1c, `refused-sheet` with its q1b, `problems-sheet`, `sheet-filled`, `notes-editing`, `blank-detailing` and `problems-detailing`;
    - `marked-settings-sheet`;
    - v26's whole page.
  - Of the 51 that changed, 15 show #1626's row, all from the top of Design and code. 13 show the box: `new-top` with its q1b and q1c, `problems-top`, `problems-top-before` and `old-top`, in both themes, and `marked-settings-top`. The two `loading` pictures show the row with the skeleton.
  - The other 36 changed only in three places: Detailing and fabrication's rows at the foot of the 1100 Design and code pictures, where that section lost its row; the row cut at the top of the Detailing and sheet pictures; or the scroll bar.
- **"In the pictures, but not #1132's"** (`stage4-r10.md:64`) names #1562's legend and #1602's editions, but not #1626's box, which 13 pictures draw.
- **Fix.**
  - In the next sheet, say: "51 of the 73 Settings pictures changed; #1626's row shows in the 15 that open Design and code from its top, its box in 13; the others changed where Detailing and fabrication lost its row, or only in the scroll bar."
  - Add "#1626's Round as the code says, a box" to "In the pictures, but not #1132's".
  - Word the README's line the same way.
- Axes 5 and 7.

**R11-2, optional: "Main has since merged only #1674" was not true when it was posted.**
- **Where.** `record/stage4-r10.md:5` (-7974188828, created 00:58:26Z) and `record/dispositions-r10.md:13` (-7974170255, created 00:57:41Z).
- **What fails.**
  - #1673 merged as `1d965897` at 00:31:09Z, before both posts.
  - #1631's own head `9e22c8e6` (00:59:20Z) merges `1d965897`.
  - The conclusion still holds: #1673 adds a test of #1626's rounding (`tests/RebarX.Core.Tests/CodeRoundingTests.cs`) and touches none of the mock's files.
- **Fix.** In the next sheet, write "Main has since merged #1673 (a test of #1626's rounding) and #1674 (a progress page), which touch none of the mock's files." Add a dated note to the two posts, or say in the next dispositions that they stay as written.
- Axis 5.

**R11-3, optional: the sheet says its line numbers are at `b7248398`, but 16 of them are still `614cb499`'s, which #1626's merge moved.**
- **Where.**
  - `record/stage4-r10.md:16`: "Line numbers are the mock's at `b7248398`, unless a line names another commit".
  - `record/make_stage4_r10.py:6`: "Every line number is found by its text at <head>". It finds three this way: `RebarXScenarios.cs`'s `pile-types`, `TypeFallbacks` and the box's return. The rest are copied from `stage4-r9.md`.
- **The stale cites, at `614cb499` and where the same text is at `b7248398`.**

| Sheet line | Cited | At `b7248398` |
|---|---|---|
| 70 | `TableRecord.cs:456` (`Tip`), `:492` (`ShowCellToolTips`) | `:463`, `:499` |
| 79 | `TableRecord.cs:532` (`GotFocus`) | `:544` |
| 81 | `TableRecord.cs:495` (`EditMode`), `:561` (`ReadOnly`) | `:502`, `:584` |
| 87 | `TableRecord.cs:982` (`Pasted`) | `:1095` |
| 94 | `TableRecord.cs:493` (`StandardTab`) | `:500` |
| 134 | `RebarXTables.cs:230`, `:233`, `:238` (appended last), `:308` (Platform) | `:234`, `:237`, `:242`, `:312` |
| 138 | `Inputs.cs:934-979` | `:959-1004` |
| 142 | `RebarXTables.cs:309` (On key plan) | `:313` |
| 144 | `RebarXTables.cs:305-306` (Cut-off, Toe) | `:309-310` |
| 149 | `RebarXSettings.cs:90` (Bottom cover's Source) | `:97` |
| 51 | `PileInput.cs:203` (Test pile) | `:205` |

- **What a reader finds.** At `b7248398`, `RebarXTables.cs:308` is `Number(PileTables.Y…)`, not Platform. `TableRecord.cs:982` is inside `FitColumns`, 113 lines above `Pasted`.
- **Still right.** `RebarXTables.cs:126-127`, `TableEditor.Input.cs:344`, and the `RebarXDerived.cs` cites, a file #1626 did not touch.
- **Already wrong before round 10.** `:72`'s `tools/gallery/Capture.cs:83` is a blank line at both commits; `WindowDpi` is read at `:85`.
- Each cite also names what it points at, so a reader can still find it. That is why this is graded optional, as R4-7, R5-7 and R6-4 graded stale cites.
- **Fix.** Have the maker find every cite by its text at the head, as it does for three, and fail when one is not found once. Or keep the inherited ones and mark them "at `614cb499`". Correct `Capture.cs:83` to `:85`.
- Axes 2 and 5.

**R11-4, optional: R10-3's fourth part is not done, and the dispositions say R10-3 is done.**
- **Where.** `$S/page-1132-r10/build.py:628` still ends the v26 item's sentence "…Test pile is out of view, as the Pile types picture shows; a scroll brings them in."
  - R10-3's fix said: "Have the v26 item say 'the picture below'."
  - `record/dispositions-r10.md:18-21` lists the other three parts under "R10-3, done", and `:3` says "Each is done".
- The new captions now tell the pictures apart, so the reader is less lost than in round 9. The sentence still points at one of four light Pile types pictures without naming it.
- **Fix.** Write "as the picture below shows" (the v26 Pile types comparison, whose mock half opens unscrolled), or name the picture. Or say in the next dispositions that the fourth part was left, and why.
- Axes 5 and 7.

**R11-5, optional: the old workbook drawn has #1626's column. The owner's workbooks do not, so they would list 16 warnings, not 15.**
- **Where.**
  - `tools/gallery/RebarXScenarios.cs:256` at `b7248398`: "old drops #1132's 18 columns". It drops them from today's new workbook (`:272`), which holds Round as the code says.
  - So `old-top` shows 15 warnings and the box ticked.
- **What a real old workbook does.**
  - A workbook made before #1626 merged (00:16:54Z today) has Cut length rounding and no Round as the code says.
  - Main reads any missing column with a warning, "The table has no column '…', so its cells are read as empty." (`platform/mbi.platform/Editing/TableReading.cs:89-102`).
  - At `2cbdb4b7`, nothing reads the old column in its place: `git grep` finds no "Cut length rounding" or `CutLengthRounding` left under `modules/rebarx`.
  - So such a workbook already shows main's one warning, and in the Developer build Q2 recommends it would open Settings on 16, 15 of them #1132's.
- **What the page says.**
  - Q2: "Settings then lists a warning for each of its 15 (the first picture…)".
  - The sheet's `old-top` line: "Settings lists 15 warnings, one per missing column".
  - Both are right for #1132's columns. The owner, opening his own workbooks, would count one more.
- **Fix.** Add one sentence to Q2 or to the `old-top` caption: "A workbook made before #1626, as yours are, also lacks Round as the code says, which main already lists: 16 warnings in all." Or say that the old workbook drawn is one made after #1626.
- Axes 4 and 5.

**R11-6, optional: the sheet's #1651 line is out of date, and one of its conflicts was main's.**
- **Where.** `record/stage4-r10.md:175`: "It shares `RebarXDerived.cs` and `tools/gallery/RebarXScenarios.cs`, and `git merge-tree` finds a conflict in each."
- **At `e0dae5d1`, the head the sheet read, it was true.**
  - `RebarXScenarios.cs` had two conflicts with the mock.
  - One was both sides adding scenarios at the same place: the mock's 1132 states and #1651's cage-row states.
  - The other was main's own: #1626's `OpenTakingData(…, CellValue? box = null)` against #1651's version of that method.
- **#1651 has since moved to `92f554c6`** (01:05:22Z) and merged main `2cbdb4b7`. Against the mock, `RebarXScenarios.cs` now merges clean, and only `RebarXDerived.cs` (`TypeFallbacks`) still conflicts.
- **The other heads.**
  - #1599 has moved too, to `81cbc734`, and still conflicts in `RebarXScenarios.cs`, as `:173` implies.
  - #1595's head `e72cda38` conflicts with the mock in `CuttingNoticeTests.cs`, `PileVectorTheories.cs` and `tools/rebarx/pile_model.py`, but each is a conflict with main (`2cbdb4b7` against `e72cda38`), not with #1132's code. The one file it shares with the mock's own change, `PileScheduleBuilder.cs`, merges clean.
- **Fix.** In the next sheet, name the heads read and say that #1651 conflicts in `RebarXDerived.cs` alone. The counts, 25 in 8, stand.
- Axis 10.

**R11-7, optional: the footer types main's SHA.**
- **Where.** `$S/page-1132-r10/build.py:679`: "…which holds main at `<code>2cbdb4b7</code>`…".
- **What fails.** The mock's SHA comes from `--mock`; main's is a literal. Neither the builder nor the number check ties it to anything; code is outside the check. If the mock merges main again, the footer goes stale without a failure. This is the same kind of thing as R10-3's typed size.
- **Fix.** Take main's SHA as an argument, as `--mock` is, or name it in a record file the builder reads.
- Axis 2.

### The eleven axes, on round 10's change
| Axis | Round 10's change |
|---|---|
| 1. References | The merge keeps main's box code as main wrote it. #1626's row follows #1556's design, main's. The mock's own references are unchanged, as is its delta over main. |
| 2. Values | Widths, cuts, capture counts and picture counts check against the captures and `measure.json`; the rebuild is byte-exact and its checks clean. R11-3, R11-7. |
| 3. Accessibility | The box is Windows' own check box. Its cut Source's tooltip cannot be reached by keyboard: main's, filed as #1528. Contrast was not measured again (not checked). |
| 4. States | Every state was captured again and settled. `loading` shows the box's row as the skeleton, and the old workbook draws the box ticked. R11-5. |
| 5. Honesty of the data | R11-1, R11-2, R11-3, R11-4, R11-5. |
| 6. The project's rules | No version and no release; the mock never merges; the record is quoted word for word, and `stage5.md` rebuilds from its parts; #1631 holds the page as built. |
| 7. Words | "Cut length rounding" is on the page only inside quotes. R11-1, R11-4. |
| 8. Smallest size | At 600 × 400, Design and code from its top now ends at Ring lap, and the box's Source is cut at both sizes; the sheet says so. |
| 9. Cost | The merge adds two lines of resolution and no mock code. |
| 10. Collisions | R11-6. #1665 merges clean with the mock; #1673 and #1674 touch none of its files. |
| 11. The profile's own axes | Native first: the box is Windows' own check box. Excel's thread: the merge adds nothing that runs there; a tick commits through the table as typing does, in main's code. |

### Not checked
- **The layout check.** Headless Edge returned empty pages (0 bytes) for all four runs of `layout_run.py`, on a copy of `$S/dry1132r11`: 1280 light, 720 light, 1280 dark, and 390 in an iframe. Round 10 saw the same. `checkLayout()` is left to the session, in the browser pane.
- **No live window or Excel.** I worked from the pictures and the code alone. The mock's code with the box was read, not run. R11-5's 16 warnings come from the code; I did not open an old workbook. Whether its Round as the code says label also takes the warning colour is not checked.
- **What #1626 does not draw here.** The box's other states (cleared, mixed, refused, disabled) and its contrast are #1626's own; I did not review them.
- **The 100 % and 200 % scales** (the gallery has no switch), and #1441's case.
- **Anything after round 10.** While this review ran, `$S/docs-1132` changed (01:14 to 01:20Z: `v26-check-1132.md`, Q3's zone tables, a Long values item). #1631 also moved from `9e22c8e6` to `0a3b5fa4` (01:20:40Z). Both are the session's next change and outside this scope. My rebuild and my #1631 comparison used round 10's state, taken before that change: my copy of the builder equals `$S/page-1132-r10/build.py`, and its record holds no `v26-check-1132.md`.
- **Commands outside the brief's list.** Besides `git show`, `git diff`, `git log`, `git grep` and `gh`, I used read-only `git merge-base`, `rev-parse`, `cat-file`, `ls-tree` and `ls-remote`. I ran `git merge-file` only on scratch copies in `$S/r11`. I also ran one `git fetch` of #1631's head: it can only have added objects and `FETCH_HEAD` to the shared repository. It changed no branch, no file in the worktree and no stash.

### Counts
- Must fix: 0.
- Should fix: 0.
- Optional: 7 (R11-1 to R11-7).

**What was done with round 11's findings** (-7975258874), word for word:

## #1132 step 3, stage 5 round 11: what was done with each finding

Round 11's review is -7975160843. It found no must fix and no should fix, and seven optional findings. Each is done here. Round 11's sheet draws the result, and stage 5's twelfth round reviews it, with the two page changes made after round 11 began: the check against RebarX UI quality's v26 checklist (#1132 -7974516739) and Q3 for the zone tables (the coordinator, after #1658 -7974463452).

- **R11-1, done.** Round 11's sheet counts what #1626 changed, from the pictures:
  - 51 of the 73 pictures that draw Settings changed, and 22 did not. I checked both counts against round 9's pictures, byte for byte.
  - Of those 51:
    - 13 show #1626's box: the 15 that open Design and code from its top show its row, and two of them are the `loading` pictures, which draw it as the skeleton. These counts are the review's.
    - The other 36 changed where Detailing and fabrication lost its row, or only in the scroll bar.
  - "In the pictures, but not #1132's" now names #1626's box, and the README's line says the same.
- **R11-2, done.**
  - Round 11's sheet reads main's merges since `2cbdb4b7` at main's head when it is made. It names each one, and stops if any touches the mock's files.
  - Today that is #1673, a test of #1626's rounding, merged before round 10's posts; and #1674, a progress page.
  - Round 10's two posts (-7974188828 and -7974170255) stay as written: their conclusion holds, and round 11's sheet corrects the line.
- **R11-3, done.**
  - Round 11's maker finds every line number the sheet cites by its text at `b7248398`, and stops if a text is not found exactly once. That covers the sixteen stale ones and `Capture.cs`'s `WindowDpi`, now `:85`.
  - I checked the review's table against the code at `b7248398`, line by line.
- **R11-4, done.** The v26 item says "as the Pile types comparison below shows". That picture's mock half opens unscrolled at the minimum size.
- **R11-5, done.**
  - Q2 now says that a workbook made before #1626 also lacks Round as the code says, which main already lists, so it shows one warning more.
  - The old workbook drawn is made from today's new one, so it holds #1626's column, as the review says (`tools/gallery/RebarXScenarios.cs`).
- **R11-6, done.** Round 11's maker reads each open PR's conflicts at its head with `git merge-tree`, and stops if they differ from what the sheet says:
  - **#1651**, at `92f554c6`: conflicts with the mock in `RebarXDerived.cs` alone. At `e0dae5d1`, one of its two `RebarXScenarios.cs` conflicts was with main's #1626, not with the mock.
  - **#1599**, at `81cbc734`: conflicts in `tools/gallery/RebarXScenarios.cs`.
  - **#1595**, at `e72cda38`: its three conflicts are the same against main, so none is #1132's.
  - **#1665**, at `7f3c4f0e`: merges clean.
  - The positional Piles rows stand: 23 in 7 files at `b7248398`, and 25 in 8 with #1651 at `92f554c6`.
- **R11-7, done.** The builder takes main's SHA as `--main`, as it takes the mock's as `--mock`, and the README's command gives it.

**Round 12** (-7976069629), word for word:

## #1132 step 3, stage 5 round 12: independent review of round 11's change

Scope: round 11's change only. That is the builder's three patches (`$S/page-1132/patch_build_r11v.py`, `patch_build_r11z.py` and `patch_build_r11.py`, giving `$S/page-1132-r11/build.py`), the page `$S/dry1132r12` with its `question.json`, and the record: the check against v26 (-7974516739, `record/v26-check-1132.md`), the gaps filed on #1289 (-7974525279) with the pointer on #1644 (-7974525784), round 11's review and answers (-7975160843, -7975258874) and round 11's sheet (-7975283389, `record/stage4-r11.md`), and #1631 at `22c19c97`. I read the code at `b7248398`, the checklist's comments on #1644, #1377's sheet, #1658 -7974463452 and the owner's #147 answer; measured the captures in `$S/cap10/A`; replayed the patches and ran the builder on copies outside the repository; and merged the open PRs' shared files three-way on scratch copies. I did not write this page.

### What holds

- **The posts.** -7974516739, -7974525279, -7974525784, -7975160843, -7975258874 and -7975283389 each equal their file in the record. The check was posted at 01:11:12Z, after the last edit of the checklist comments it measured (01:08:47Z to 01:09:14Z); the sheet, at 01:41:48Z, is the last post.
- **The builder.** Round 10's `build.py` with the three patches, in order (the last given 7975283389 and 7975258874), gives `build-r11v.py`, `build-r11z.py` and `$S/page-1132-r11/build.py`, each byte for byte. `$S/docs-1132/build.py` is the same file.
- **The page.** A copy of `$S/page-1132-r11`, run with the brief's command and `--out` in my own folder, prints "542 KB, 87 pictures, 13 quotes, checks clean". Its `index.html` and `question.json` are byte-equal to `$S/dry1132r12`. Round 11's `shots` and `measure.json` equal round 10's, so no picture changed.
- **#1631 at `22c19c97`** (a draft; `a4d2133d`, `0a3b5fa4` and `22c19c97` are round 11's). Its page folder holds the same 142 files as `$S/docs-1132`: 131 are byte-equal and 11 differ only in CRLF, under the repository's `* text=auto`. `$S/docs-1132`'s builder, `page.html`, `overlap.js`, `measure.json`, `shots`, models and shared record files equal round 11's folder and `cap10`'s models, and its `index.html` and `question.json` equal `$S/dry1132r12`. So #1631 rebuilds to the page reviewed here. Its README names round 11's record files with their comment ids and gives `--main 2cbdb4b7`.
- **Main.** GitHub's main is still `1d965897` (#1673), after `3544089e` (#1674), as the sheet says.
- **The open PRs**, at the heads the sheet names (#1651 `92f554c6`, #1599 `81cbc734`, #1595 `e72cda38`, #1665 `7f3c4f0e`). I merged three-way the files each shares with the mock's change over `2cbdb4b7`. #1651 conflicts in `RebarXDerived.cs` and merges `RebarXScenarios.cs` clean. #1599 conflicts in `RebarXScenarios.cs`. #1595's one shared file, `PileScheduleBuilder.cs`, merges clean. #1665's three shared files merge clean. All as R11-6's answer says.
- **The zone tables, where a type is chosen.**
  - `PasteText` leaves out the × (`TableEditor.Input.cs:164`). It refuses the whole block at the first target column that takes no input (`:169`, with `IsTyped` = not `ReadOnly`, `:645`), before it looks at any row, so the «*» row too.
  - `SetFilled` makes the whole column read-only (`TableEditor.cs:321-327`; `TableView.cs:280`). `ZoneFillOf` does it for Type and No. whenever a type is chosen (`RebarXContent.cs:981`).
  - `KeepCageType` (`:951`, called at `:252`, `:444` and `:739`) chooses Pile types' first mark whenever Pile types is read and holds one.
  - From–to is derived and sits right after Length (`RebarXDerived.cs:42`). The results follow the last column (`RebarXResults.ZoneColumns`).
  - Excel's columns are Type, No., Length and the two inputs (`RebarXTables.cs:494`, with the tables at `:287-294`). Their header words (`:111-122`) are the ones the builder types.
  - No other zone column takes no input. So the six outcomes as drawn and with From–to moved hold, and so do A's "3 of their 6" and B's "only 1 more of their 6" (but see R12-4 for where no type is chosen).
- **Long values' numbers**, on `$S/cap10/A` with `rows.py`'s rule, read at x 1500 and 1600 where no marker crosses:
  - Ring distribution is 260 → 321 = 61 and the Test pile title 584 → 645 = 61 (the two `settings-new` 1100 captures). Pile tests is 413 → 534 = 121, on five lines, and every one-line row is 42.
  - The Pile tests line is 122 characters (`model-1132.json`'s `longTests`).
  - Unit's ink: "Even with both ends ·" 969–1117 and "From top" 969–1031. The Test pile title's choice runs 969–1098 and 969–1055. Unit's inner width is 964–1130, 167 (`measure.json`: 963 → 1131). 236 to 241 is the two lines' ink with a space, plus Unit's insets.
  - At 600 × 400, `measure.json` gives Source 651 → 924, 273. "The engineer; blank = 75, for 1:75" has ink 656–890, 235.
  - v26's 34 is `th,td{height:34px;…;white-space:nowrap}` (`docs/rebarx/pages/2026-12-16-piles-module-concept-v26/v26.html:73`), 51 at 150 %.
  - One nuance, not a finding: Value's half cap (`TableRecord.cs:968`) would take about 3 px back from a Unit 70 px wider at 600 × 400, so Source would keep about 206, not 203. "About" covers it, and 235 is still cut.
- **The check's counts.** Its table has 100 lines: 25 match, 69 covered, 4 not applicable and 2 missed, as the sheet says. Its dated correction says what changed from the agent's draft: 60 → 61, and 162 → 121 rule to rule.
- **The grid gaps.**
  - #1377's sheet (-7952938895) and tasks (-7955937015) have no row for G4, G20, G21/G23 or G30. Row 15, "The header, as today", keeps Windows' header and names no type.
  - G29's 42 is the owner's #147 answer (-7748702806): «28 بكسل (D19 وSupabase)», over the recommended 34; 28 at 150 % is 42.
  - See R12-3 for what the checklist adds.
- **Round 11's answers.**
  - R11-1: `stage4-r11.md:14` gives 51 of 73, 15, 13, the two `loading` pictures, 36 and 22.
  - R11-2: main's two merges are named, read at main's head.
  - R11-3: every line `stage4-r11.md` cites points at what it names at `b7248398`. That covers `RebarXTables.cs:494`, `:126-127`, `:234`, `:237`, `:242`, `:309-310`, `:312` and `:313`; `RebarXDerived.cs:42`, `:48-98`, `:56` and `:103-106`; `RebarXContent.cs:981`; `RebarXScenarios.cs:143`; `PileInput.cs:205`; `RebarXSettings.cs:97`; `Capture.cs:85`; `TableEditor.Input.cs:344`; and `TableRecord.cs:463`, `:499`, `:500`, `:502`, `:544`, `:584`, `:710-715` and `:1095`.
  - R11-4: the v26 item now says "as the Pile types comparison below shows".
  - R11-5: Q2's new sentence holds. Round as the code says is an optional `Flag` (`RebarXTables.cs:581-582`). An optional column's absence is a warning (`TableReading.cs:99-100`; `TableProblem.cs:127`), and nothing adds the column to an old workbook.
  - R11-6: as the open PRs above.
  - R11-7: `--main` feeds the footer and the allowed numbers, and the README's command gives it.

### Findings

**R12-1, should fix: Long values puts the wrap to the owner as better, but cites only the measurement. It names no source for "better", and does not mark the weighing as the session's own.**
- **Where.**
  - `$S/page-1132-r11/build.py:709-713`, the item's second half: "For you to judge as better, as To confirm's «A long text wraps» asks: wrapping cuts nothing in Value or Unit, and no pick moves a column."
  - `:719`, its one cite: "#1132 -7974516739, miss 1 of the check".
  - To confirm's «A long text wraps» (`:412-428`), which the item points to, names no source either.
  - The sources sit on the page only inside the sheet's quoted row 24 (`record/stage4-r11.md:161`): Supabase `table.mdx@86c813ec:57-61` and Windows typography. That row also says "The half cap, the long-text mark, the first choice as Value's measure and Unit's rule are the session's own".
- **What fails.**
  - `mbi-ask`: "The source of each recommendation is cited … A recommendation that no source settles is marked as the session's own."
  - The item recommends: Against concept v26 "puts this to you as better", and The rest's recommended "As drawn" includes the wrap. It gives the page's reasons and the cost of one line, but cites only the check, a measurement.
  - The check itself says the reason "is the page's own, its row 24 (S; N, a proposal)" (`record/v26-check-1132.md`, miss 1).
  - Row 24's sources allow a cell to wrap. None of them weighs a taller row against v26's one line and a cut Source at 600 × 400. That weighing is the session's own. The same page marks such a weighing for Q3's A (`build.py:619`: "No source weighs a second paste against a study: that weighing is the session's own"), but not here.
  - Under the owner's rule (#1644), "better" is his to judge, so the page has to show him what "better" rests on.
- **Fix.**
  - After "no pick moves a column", add: "Supabase's table (`table.mdx@86c813ec:57-61`) and Windows typography let a cell wrap (the sheet's row 24). No source weighs a taller row against v26's one line and a cut Source at 600 × 400: that weighing is the session's own."
  - Point To confirm's wrap item at the same sentence, or at row 24.

**R12-2, optional: the new sentence on the checklist blames #1644's checklist for the page's own earlier claim.**
- **Where.** `build.py:737-740`: "Its checklist (#1644 -7973478070) was then measured … and four gaps of the grids' look that it counted as held by #1377 were held by no record".
- **What fails.**
  - "It" is the checklist. The checklist's comments (-7973456546, -7973458096, -7973459433, -7973464321, -7973465530) never name #1377, and have no "covered" column.
  - "covered: #1377" is the check's own mark (for example PT-C2, PT-T3, PS-C2 and PS-T3 in `record/v26-check-1132.md`). Its note 1 says those lines "rest only on the page's claim".
  - The #1289 post says it rightly: "#1132's page had said that #1377 holds the grids' look". The page tells the owner the opposite of the record it cites, about another lane's work.
- **Fix.** "…and four gaps of the grids' look that this page had said #1377 holds were held by no record".

**R12-3, optional: "The grids' look" says the four gaps "were held by no record", and gives the row height as settled "as the checklist says". The checklist asks the owner about three of the four, and about the row height again.**
- **Where.**
  - `build.py:715`: "The white ground, the type sizes and the cell inset were held by no record: they are filed on #1289 now. The row height is your answer on #147, as the checklist says."
  - `:720`, its cite.
  - The #1289 post says the same (`$S/page-1132/record/c1289-grid-gaps.md`): "four differences … that no record holds", and "G29, the row height, is already held".
- **What fails.**
  - #1644's Settings checklist (-7973465530, "Open questions (16)") asks:
    - 1, "Row height: v26's 34 (51 px), or the owner's #147 choice of 28 (42 px)?";
    - 2, the cell fill (G4);
    - 3, the headers' fill and type (G21, G23);
    - 7, the table's font (G20).
  - The Pile types checklist (-7973459433) asks 1 (G20) and 13, "Row height: v26's 34 or the window's 28? (G29)".
  - Only G30, the cell inset, has no question.
  - So three of the four gaps were held, as open questions to the owner, though by no issue that builds them. The row height is the owner's #147 answer, made against concept v12 before his rule of 2026-12-23, and the checklist puts it to him again.
  - Classing it as "settled by your answer" hides that question. #1289 now holds G4, G20 and G21/G23 a second time, beside #1644's questions.
- **Fix.**
  - "No issue held them: #1644's checklist asks you about the ground, the header's type and the table's font (its open questions 2, 3 and 7), and about no cell inset. All four are filed on #1289 now. The row height is your answer on #147, 28 (42 px here); the checklist asks you again whether v26's 34 should replace it (its open question 1)."
  - Add a line to #1289 -7974525279 that points at #1644's questions, so that the two records do not drift apart.

**R12-4, optional: Q3's zone tables cite #1658 for outcomes #1658 reads differently, and give one state only. B's reason does not explain its number.**
- **Where.**
  - `build.py:597-605`, the paragraph.
  - `:611-614`, A, and `:628-632`, B. Both also appear in `question.json`'s Q3.
  - The comments at `:534` and `:570-571`, and the message at `:581`.
  - `:2` and `:784`, the docstring and the page's search line.
- **What fails.**
  - **#1658 reads the whole row differently.** #1658 -7974463452's table reads a whole zone row as "Refused at From–to, nothing written". The page cites #1658 "read from the code" and says "Refused at Type, which the page fills".
    - The page is right where a type is chosen.
    - #1658's reading is what happens where none is: Pile types not read (`RebarXContent.cs:900`). There every zone shows, and Type and No. "stay the user's to type" (`:980`).
    - The page names neither the difference nor that state. Round 10's text named both: "or, with no type to choose, at From–to".
  - **Where no type is chosen,** A's "3 of their 6" still holds, but From–to after the inputs takes all six: 3 more, not "only 1 more", and a whole row is not "still refused, at Type".
  - **The builder credits #1658 with the session's reading.**
    - The comment at `:570-571` says #1658 read that "a whole row is refused wherever From–to sits, as the page fills Type", and `:581` stops the build "against #1658".
    - #1658 says neither. Its "whatever order the results take" is about the results, and it never mentions Type being filled. That reading is the session's own, R10-2's.
    - `:534` says #1658 read "the code at the mock's head", but #1658 names #1665's `7f3c4f0e`. The rule is the same at `b7248398`.
  - **B's reason.** B gives "Excel's zone table has no From–to" as a reason that the move gains only one paste. With From–to after the inputs, Excel's five columns line up with the window's (the × is left out). Only the filled Type and No. refuse the whole row.
  - **A's pastes.** A says a zone "goes in as two pastes". Excel's Length, Count and Bar sit side by side, so a zone also takes two copies, as A says of Pile types.
  - **The search line.** The docstring and the page's search line still name only Pile types' results.
- **Fix.**
  - After "closes them to a paste", add: "#1658 reads a whole row as refused at From–to. That is where no type is chosen, when Pile types is not read, and there From–to after the inputs would take all six."
  - B: "…would take only 1 more of their 6 where a type is chosen: the page fills Type and No., so a whole zone row is taken only if the paste skips the columns the page fills…". Drop "Excel's zone table has no From–to" from the reason.
  - A: "two copies and two pastes".
  - Make the comments and `:581`'s message name the session's reading.
  - Bring `:2` and `:784` up to both places.

### The eleven axes, on round 11's change

| Axis | Result |
|---|---|
| 1. References | R12-1: Long values cites only a measurement. R12-4: the zone outcomes cite #1658, which reads them differently. The other new cites hold: #1132 -7974516739 note 1, #1289 -7974525279, #1665 and #1377's task 3, #1395, and #1289's item 4. |
| 2. Values | Nothing new is drawn. Every number Long values quotes holds on the captures (What holds). The zone counts come from the builder's own pass over the columns, and each is tied to `paste_numbers`. |
| 3. Accessibility | The page only gains text, and a zone table built like Pile types' (`<th>` headers in `.scroll`). No product surface changed. |
| 4. States | R12-4: where no type is chosen, the zone tables are left out. |
| 5. Honesty of the data | R12-2 and R12-3: the page says what the checklist did or holds, and the checklist does not say it. R12-4: #1658 is credited with a reading that is not its own. |
| 6. Project rules | The mock never merges and takes no version. #1631 is a docs draft. R12-3: G4, G20 and G21/G23 now sit both on #1644 and on #1289. |
| 7. Words | R12-4: B's reason, and A's "two pastes". The counts read right at 1 and at many ("1 more", "3 of their 6", "1 value", "3 rows of 1 value"). |
| 8. Smallest size | Not re-run (Not checked). Nothing new is drawn at 600 × 400. |
| 9. Cost | None: the change is to a page and the record. |
| 10. Collisions | As the sheet says (What holds). #1631 is the page reviewed. |
| 11. The profile's own axes | No control is drawn, and nothing on Excel's thread changes. Native-first and the keyboard walk are untouched. |

### Not checked

- **The layout check.** Headless Edge (`--headless=new --dump-dom`, 1024 and 720 wide, on a copy of the page in my folder) wrote empty pages and exited 0. I left it there, as the brief says. I did not try 375 or the Browser pane, so the session's "clean at 1024, 720 and 375" is its own.
- **The pastes in the window.** I ran no gallery, build or test, and no probe. The zone pastes, in both states, are read from the code at `b7248398` only, as the page's are.
- **The rest of the check.** I did not measure its other 98 lines again. I measured Long values' rows and every number the page quotes, and read the checklist rows the four gaps rest on.
- **The conflicts.** I checked them with three-way merges of the shared files (`git merge-file` on scratch copies), not with `git merge-tree`. That covers only the files both sides change.
- **#1631 beyond its page folder,** and its CI.
- **The pictures.** Round 11 changed none (`shots` and `measure.json` equal round 10's), so I did not look at them again. I looked only at the three crops Long values rests on.
- **The writing guide.** I read only the sentences round 11 changed against it.

### Counts

- Must fix: 0
- Should fix: 1 (R12-1)
- Optional: 3 (R12-2, R12-3, R12-4)

**What was done with round 12's findings** (-7976075921), word for word:

## #1132 step 3, stage 5 round 12: what was done with each finding

Round 12's review is -7976069629. It found no must fix, one should fix (R12-1) and three optional findings (R12-2 to R12-4). Each is done here. Round 12's sheet draws the result, and stage 5's thirteenth round reviews it.

**Should fix**
- **R12-1, done.** Long values now says what "better" rests on, after "no pick moves a column": "Supabase's table (`table.mdx@86c813ec:57-61`) and Windows' typography let a cell's text wrap (the sheet's row 24); no source weighs a taller row against v26's one line and a cut Source at 600 × 400: that weighing is the session's own." To confirm's «A long text wraps» now points at it: Against concept v26 puts the wrap to the owner as better, "with its sources and the session's own weighing".

**Optional**
- **R12-2, done.** The checklist sentence now says that the four gaps were ones "this page had said #1377 holds". #1644's pointer (-7974525784) has a dated note: the checklist never names #1377, and it was the check that counted the four as held by it.
- **R12-3, done.**
  - I read #1644's open questions myself:
    - On the Settings checklist (-7973465530): 1, the row height; 2, the cell fill (G4); 3, the headers (G21, G23); 7, the table's font (G20).
    - On the Pile types checklist (-7973459433): 1, the font (G20); 13, the row height (G29).
    - The cell padding (G30) is only in the gaps list, never asked.
  - The grids' look now says: no issue held the white ground, the type size, the header's type or the cell inset. #1644's checklist asks the owner about the first three, and not about the inset; all four are filed on #1289. The row height is his answer on #147, and the checklist asks him again whether v26's taller rows should replace it. The item cites those questions.
  - #1289's comment (-7974525279) has a dated note saying the same, so the two records agree. The owner's answers stay #1644's.
- **R12-4, done.**
  - **The no-type reading.** The zone paragraph now gives #1658's reading as where no type is chosen, as when Pile types holds no type or is not read: a whole row is refused at From–to, and From–to after the inputs would take all 6. The builder works out that state too. It stops unless:
    - #1658's four outcomes hold where no type is chosen;
    - a whole row there is refused at From–to;
    - moving From–to takes every paste there.
  - **B** now reads "There, moving From–to after the zone's inputs would take only 1 more of their 6 pastes: the page fills Type and No., …". Excel's missing From–to is no longer given as the reason.
  - **A** gives a zone two copies and two pastes, as it does a type.
  - **The builder's comments and stop messages** name #1658's reading (of #1665's code at `7f3c4f0e`, whose paste rule and zone columns are the mock's) apart from the session's own (R10-2).
  - **The docstring, Q3's comment and the page's search line** name both places.

**Round 13** (-7977066861), word for word:

## #1132 step 3, stage 5 round 13: independent review of round 12's change

Scope: round 12's change only. That covers:
- the builder's patch (`$S/page-1132/patch_build_r12.py`, which gives `$S/page-1132-r12/build.py`);
- the page `$S/dry1132r13` and its `question.json`;
- the record: round 12's review and answers (-7976069629, -7976075921), round 12's sheet (-7976084706, `record/stage4-r12.md`, and its maker `make_stage4_r12.py`), the dated notes on #1289 (-7974525279) and #1644 (-7974525784), and #1631's head.

I did only reads in the worktree, at `b7248398`. Every build and replay ran on copies in `$S/rev13`. Main and the PR heads were read at 02:36:55Z.

### What holds

- **The posts.** Nine posts each equal their file in the record: -7976069629, -7976075921, -7976084706, -7974525279, -7974525784, -7974516739, -7975283389, -7975258874 and -7975160843.
  - The review was posted at 02:13:50Z, the answers at 02:14:05Z and the sheet at 02:14:25Z.
  - The two notes were edited at 02:13:51Z and 02:13:52Z.
- **The builder.** Round 11's `build.py` with `patch_build_r12.py` (given 7976084706 and 7976075921) gives `$S/page-1132-r12/build.py` byte for byte. `$S/docs-1132/build.py` is the same file.
- **The page.**
  - A copy of `$S/page-1132-r12`, run with the brief's command and `--out` in my own folder, prints "574 KB, 87 pictures, 13 quotes, checks clean" and exits 0. Its `index.html` and `question.json` are byte-equal to `$S/dry1132r13`.
  - A copy of `$S/docs-1132`, built with its README's command and its `models/`, gives the same two files.
  - `shots` and `measure.json` equal round 11's, so no picture changed.
- **#1631 at `92aa5cb2`** (a draft). Its page folder holds 146 files:
  - 135 are byte-equal to `$S/docs-1132`, and 11 differ only in CRLF, under the repository's `* text=auto`.
  - Its README keeps both sheet makers and their inputs.
  - Its three checks pass.
- **The sheet and the review section.** `make_stage4_r12.py`, replayed on a copy, gives `stage4-r12.md` byte for byte. `make_stage5.py` with the 22 round files and their ids gives `stage5.md` byte for byte.
  - The sheet's opening paragraph names each review, answer and earlier drawing once, against #1132's comment list: 12 reviews, 12 answers and 11 earlier drawings.
  - Its new lines say what round 12 did (but see R13-3 and R13-4).
  - Round 11's cites still stand at `b7248398`. I checked `RebarXDerived.cs:42`, `RebarXTables.cs:494` and `:111-122`, `TableEditor.Input.cs:344` and `RebarXContent.cs:981`.
- **R12-1, done.** Long values now names its sources and says the weighing is the session's own. To confirm's «A long text wraps» points at it ("with its sources and the session's own weighing").
  - Supabase's `table.mdx@86c813ec:59` allows both wrapping and truncated text in a cell. `:57` and `:61` are about column widths and a sideways scroll on small screens.
  - Windows' typography ("Typography in Windows", updated 2026-07-14) says how to cut text that runs out of room. Its "Clipping and ellipses" section wraps text where multiple lines are enabled, which is the Do line the sheet's row 24 quotes.
  - Neither source weighs allowing more lines against keeping one. So "let a cell's text wrap" and "no source weighs a taller row …" are both true.
- **R12-2, done.** The page says the four gaps were ones "this page had said #1377 holds" (`build.py:755-756`). #1644's pointer carries the dated note.
- **R12-3, done.**
  - The question numbers hold:
    - Settings (-7973465530): 1 is the row height, 2 the cell fill (G4), 3 the headers (G21/G23) and 7 the table font (G20).
    - Pile types (-7973459433): 1 is the font (G20) and 13 the row height (G29).
  - None of these is marked settled by a ruling.
  - No open question on any of the five checklist comments asks about the cell inset (G30):
    - -7973465530 and -7973459433, as above. Pile types' 12 is the page body's padding and card (G13/G26).
    - -7973456546 and -7973464321 have none.
    - -7973458096 has no question section.
  - The page (`build.py:729-730`, cite `:736`), #1289's note, #1644's pointer and the answers say the same, and match the checklist.
- **R12-4: the numbers.** I worked the six zone pastes by hand from `PasteText`. It leaves out the ×, refuses the whole block at the first target column that takes no input (`TableEditor.Input.cs:169-176`, with `IsTyped` at `:645`), then refuses one that runs past the last column (`:177-181`). The columns are Excel's (`RebarXTables.cs:494`), with From–to after Length (`RebarXDerived.cs:42`):

  | Paste | As drawn, a type chosen | As drawn, Pile types not read | From–to moved, a type chosen | From–to moved, not read |
  |---|---|---|---|---|
  | A whole zone row, Type to Bar | refused at Type | refused at From–to | refused at Type | taken |
  | Whole rows of a type's three zones | refused at Type | refused at From–to | refused at Type | taken |
  | A zone's sizes, Length to Bar | refused at From–to | refused at From–to | taken | taken |
  | The zone's two inputs | taken | taken | taken | taken |
  | One value, Length | taken | taken | taken | taken |
  | One column of three zones | taken | taken | taken | taken |
  | **Taken** | **3** | **3** | **4** | **6** |

  - #1658's four outcomes are the "not read" column. A's "3 of their 6", B's "only 1 more of their 6" (where a type is chosen) and the paragraph's "all 6" hold.
  - The builder's new checks fit the code. I ran four mutants of the change on copies, and each stops the build with its own message:
    - From–to drawn after the inputs;
    - the no-type state given filled Type and No.;
    - From–to "moved" before Length;
    - the moved no-type state given filled columns.
- **R12-4: the words.**
  - B is now scoped ("There, … only 1 more"), and Excel's missing From–to is no longer its reason.
  - A gives a zone two copies and two pastes.
  - The docstring (`build.py:1-2`) and the search line (`:799-803`) name both places.
  - `question.json`'s Q3 carries A and B as the page does.
- **Main** is still `1d965897`. Since `2cbdb4b7` it has changed only two progress-page docs and `tests/RebarX.Core.Tests/CodeRoundingTests.cs`, none of them a mock file.
- **The open PRs.**
  - #1599 (`81cbc734`) and #1595 (`e72cda38`) are where the sheet says.
  - #1651 is now at `0980c1f6` and #1665 at `cd3985e8`. Both still have merge base `2cbdb4b7` with the mock, and they share the same mock files as before.
    - #1651's two shared files did not change between its heads.
    - #1665's `RebarXTables.cs` and `RebarXDerived.cs` did not change. Its `TableEditor.Input.cs` changed outside `PasteText`, and a three-way `git merge-file` of it on scratch copies (base `2cbdb4b7`, mock, `cd3985e8`) is clean.
  - So the sheet's conflict claims still hold (but see R13-4).

### Weighed and not filed

- **Windows' preference for an ellipsis.** Its best-practices table prefers an ellipsis to a plain clip, and its default cuts text that runs out of room. That is about how a cut looks, and when wrapping applies. It does not say whether a cell should get more lines, so it does not weigh against the page's sentence (see R12-1 above).
- **"#1644's checklist asks you".** The checklists name no one as the person who answers. Part 1 says the owner judges "better" side by side, and no ruling settles the six questions cited (ruling 6 settled Settings' 11). So "asks you" holds.
- **"whose … zone columns are the mock's"** (`build.py:534`). `SpanHeader` is "From–to" at `b7248398`, `7f3c4f0e` and `cd3985e8` (`RebarXDerived.cs:22`), and the column sits in the same place. #1658 says #1665 adds the unit to the header, which is display only. For the paste, the claim holds.
- **The checklist's 01:57Z edits** (rulings 7 to 9), made after the check's 01:11Z post.
  - Of the rows the check cites (85 distinct rows), only PS-X16 changed. Its new text moves the added and deleted roles to PS-X28/X29, and the check's verdict on it, error = `destructive600` #7F2C28, still matches.
  - PT-T1 on -7973458096, and PS-X28/X29 and PT-X7/X22/X23, are not cited.
  - No cited question number or gap row changed.

### Findings

**R13-1, should fix: the page says #1658's state comes "as when Pile types holds no type or is not read". Where Pile types is read and holds no type, Cage shows no zone table at all.**
- **Where.** There are three places:
  - `build.py:609-611`, the zone paragraph: "that is where no type is chosen, as when Pile types holds no type or is not read, and there From–to after the inputs would take all 6".
  - `dispositions-r12.md`'s R12-4 (posted -7976075921) says the same.
  - Round 10's review said "A paste reaches From–to first only when Pile types holds no type, or when it starts at Length" (`review-r10.md:121`).

  The last two are quoted word for word in `stage5.md`, and so on the page.
- **What the code does at `b7248398`.**
  - **Pile types read and empty.**
    - `CageShowsTypes()` is `_reads[RebarXTables.PileTypes].Found && CageTypes().Count == 0` (`modules/rebarx/mbi.rebarx.ui/RebarXContent.cs:484`).
    - `BodyTables` then gives Cage the Pile types table alone (`:480-481`; the class doc at `:33`: "While Pile types holds no type, Cage's body is the Pile types table itself").
    - Tests: `Cage_NoTypes_ShowsPileTypesEmpty` (`tests/RebarX.UI.Tests/RebarXEditingTests.Cage.cs:196-216`) and `Cage_LastTypeGoes_CageShowsPileTypes` (`:291-311`). A blank mark counts as none (`CageTypes`, `:906`; `Cage_BlankType_IsLeftOut`).
    - No zone table is shown, so no zone paste happens there.
  - **Pile types not read.**
    - `Found` is `Snapshot != null` (`platform/mbi.platform/Editing/TableStore.cs:131`), so it is false when the read is busy, missing or failed (`:127`).
    - `CageTypes()` then returns none (`RebarXContent.cs:900`), `CageShowsTypes()` is false, and `KeepCageType` leaves no type chosen (`:951-958`).
    - Every zone row shows (`ZonesOf`, `:969-973`), and Type and No. stay the user's to type (`ZoneFillOf`, `:983`).
    - Tests: `Cage_PileTypesNotRead_ShowsTheZoneTablesAsToday` (`:313-329`) and `Cage_PileTypesGoesFromTheWorkbook_ShowsTheZoneTablesAsToday` (`:368-392`). Both assert that Type and No. are not read-only.
  - So the state #1658's outcomes belong to exists only while Pile types is not read.
  - Round 12's review proposed the right words: "when Pile types is not read" (`review-r12.md:106`). The answer widened them.
  - #1651 at `0980c1f6` keeps the same rules (`RebarXContent.cs:496`, `:919`, `:1015`), so this holds whichever PR lands first.
- **What it costs.** No number changes, because the table above holds in the not-read state. But the page tells you a state exists that the window never shows. The two quoted records repeat it.
- **Fix.**
  - Replace the clause with: "That is where no type is chosen, which happens only while Pile types is not read (gone from the workbook, or its read busy or failed): Cage then shows every zone row, with Type and No. yours to type, and there From–to after the inputs would take all 6. While Pile types is read and holds no type, Cage shows the Pile types table and no zone table."
  - In round 13's answers, add a dated correction of R12-4's sentence and of round 10's R10-2 sentence. The quoted records stay word for word.
- Axes 4 and 5.

**R13-2, optional: the paragraph gives two counts for the same move, and names the state of only one.**
- **Where.** `build.py:610-614`. The paragraph says "there From–to after the inputs would take all 6", then a new paragraph says "As drawn, the zone tables take 3 of these 6 pastes and refuse 3; with From–to after the inputs, they would take 4."
- **What fails.**
  - The 4 is the type-chosen state's count: `z_taken_moved` uses the filled Type and No., `:579`.
  - Both of the table's outcome columns are in that state too (`:601-602`; the first row reads "Refused at Type, which the page fills").
  - Only the sentence before, "Where a type is chosen, the last column moves From–to …", names the state, and it names it for the last column only. So "all 6" and "4" for the same move sit two sentences apart, and only the first is qualified.
- **Fix.**
  - Reword it as: "Where a type is chosen, as the table shows, the zone tables take 3 of these 6 pastes as drawn and refuse 3; with From–to after the inputs, they would take 4."
  - Or put the state in the table's two headers.
  - A's "while the page fills Type and No. itself" needs no change once R13-1 is fixed: whenever Pile types is read, Cage is in that state.
- Axes 5 and 7.

**R13-3, optional: the builder still credits #1658 with the state.**
- **Where.**
  - The comment at `build.py:571-573`: "#1658 -7974463452 read four of these where no type is chosen: …".
  - The stop message at `:583`: "Q3: %r does not do what #1658 -7974463452 read, where no type is chosen".
- **What fails.**
  - #1658 -7974463452 reads the four outcomes from #1665's code and names no state. It never mentions a chosen type, a filled Type and No., or Pile types' read.
  - Mapping its outcomes to the no-type state is the session's reading of `ZoneFillOf` (`RebarXContent.cs:981-987`). That is the kind of reading R12-4 asked the builder to name as the session's own.
  - So two claims are half true: the answer's "name #1658's reading … apart from the session's own", and the sheet's "the builder names the session's own reading" (`stage4-r12.md:21`).
- **Fix.**
  - `:571`: "#1658 -7974463452 read four of these, naming no state: … They are the outcomes where no type is chosen (the session's reading of ZoneFillOf)".
  - `:583`: "Q3: with no type chosen, %r no longer does what #1658 -7974463452 read".
- Axes 1 and 5.

**R13-4, optional: the sheet names two PR heads that had moved.**
- **Where.** `stage4-r12.md:184-185`: #1651 "At `92f554c6`" and #1665 "a draft at `7f3c4f0e`".
- **What fails.**
  - #1651 had moved to `0980c1f6` at about 02:00Z, before the sheet was posted at 02:14:25Z.
  - #1665 moved to `cd3985e8` at about 02:25Z.
  - The claims still hold at the new heads (What holds), but the sheet does not know that.
  - `make_stage4_r12.py` checks only the worktree's head (its docstring). Round 11's maker checked hard-coded heads (`make_stage4_r11.py:71`).
- **Fix.** Have the next maker read each open PR's head when it runs (`gh pr view --json headRefOid`) and stop on one the sheet does not name. Or say in the sheet when its heads were read.
- Axis 10.

**R13-5, optional: #1631's title and body still describe round 6.**
- **Where.** #1631's title ends "(draft, round 5)". Its body was last edited 2026-12-22T22:09:49Z. It says:
  - the folder holds "round 6's draft";
  - the mock is "at `e5b61b50`" holding main "`0e05b212`";
  - "Waits on … stage 5's sixth review round of the mock-up, which is running";
  - "Not done yet: Round 6's review".
- **What fails.**
  - Its head `92aa5cb2` holds round 12's page, the mock is `b7248398` holding `2cbdb4b7`, and round 13 is running.
  - The owner's rule (#328 -7965361801) asks for `Waits on` lines and a "Not done yet" list on the draft PR before every wait. The lines are there, but seven rounds old, so anyone who reads #1631 for the state gets the wrong one.
- **Fix.** Bring the title and the body's state lines up to date at each round. Or word them without a round number ("stage 5's review rounds; the latest is on #1132").
- Axis 6.

### The eleven axes, on round 12's change

| Axis | Result |
|---|---|
| 1. References | Supabase `table.mdx@86c813ec:57-61` and Windows' typography say what Long values says (What holds). #1644's question numbers hold. R13-3: the builder credits #1658 with the state. |
| 2. Values | The six pastes, worked by hand, give 3, 3, 4 and 6 taken across the two states; each is tied to `paste_numbers`. The new checks fit the code, and four mutants each stop the build. The page rebuilds byte for byte from both folders. |
| 3. Accessibility | The page only changes text. No product surface changed. |
| 4. States | R13-1: one of the two named no-type states shows no zone table. R13-2: the type-chosen count is not named as such. |
| 5. Honesty of the data | R13-1, R13-2 and R13-3. |
| 6. Project rules | The mock never merges and takes no version. #1631 is a docs-only draft, and its three checks pass. The record files are word for word. R13-5: #1631's waiting lines are stale. |
| 7. Words | R13-2. The new sentences read right at 1 and at many ("1 more of their 6", "all 6", "3 of their 6"). |
| 8. Smallest size | Not run (Not checked). Nothing new is drawn. |
| 9. Cost | None: the change is to a page and the record. |
| 10. Collisions | Main is still `1d965897`. #1599 and #1595 have not moved. #1651 and #1665 moved, with the same conflicts. R13-4. |
| 11. The profile's own axes | No control is drawn, and nothing on Excel's thread changes. Native-first and the keyboard walk are untouched. |

### Not checked

- **The layout check.** Headless Edge returned at once with nothing: on a copy of the page (`--headless=new --dump-dom`, 1024 wide), and on a one-line `data:` page (0.04 s). I left it there, as the brief says. So the session's "clean at 1024, 720 and 375" is its own.
- **The pastes in the window.** I ran no probe, gallery, build or test. The zone pastes are read from the code only: at `b7248398`, and at `0980c1f6` for R13-1's rules.
- **The rest of the check.** I did not measure its rows again. I read PS-X16's edit and the rows R12-3 rests on.
- **The conflicts.** I checked them with three-way merges of the shared files on scratch copies, not with `git merge-tree`. That covers only the files both sides change.
- **#1631 beyond its page folder.**
- **The pictures.** Round 12 changed none, so I did not look at them again.
- **The writing guide.** I read only the sentences round 12 changed against it.

### Counts

- Must fix: 0
- Should fix: 1 (R13-1)
- Optional: 4 (R13-2, R13-3, R13-4, R13-5)

**What was done with round 13's findings** (-7977118443), word for word:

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

**Round 14** (-7978301588), word for word:

## #1132 step 3, stage 5 round 14: independent review of round 13's change

Scope: round 13's change only. That covers:
- the builder's patch (`$S/page-1132/patch_build_r13.py`, which gives `$S/page-1132-r13/build.py`);
- the page `$S/dry1132r14` and its `question.json`;
- the record: round 13's review, answers and sheet (-7977066861, -7977118443, -7977141694), the sheet's maker `make_stage4_r13.py`, and the #1132 record comment as round 13 edited it (-7970847792);
- #1631 at `1444daf1`, with its title and body.

I did only reads in the worktree, at `b7248398`. Every build, mutant and replay ran on copies in `$S/rev14`. The sheet's maker ran against a `--shared` clone there, which fetched from GitHub into itself. Main and the PR heads were last read at 03:32:25Z.

### What holds

- **The posts.** -7977066861, -7977118443 and -7977141694 each equal their record file.
  - The review was posted at 02:54:17Z and the sheet at 02:57:22Z.
  - The answers were posted at 02:56:25Z naming #1651 "at `0980c1f6`". They were edited once, at 02:57:35Z, after the sheet: to `b37ac19e`, with the sentence that says #1651 moved. `dispositions-r13.md` is the edited text.
  - The other record files the builder quotes equal their comments too. `answers.md` and `stage123.md` differ only in line ends and a trailing blank line.
  - `make_stage5.py`, given the 24 round files and their ids, gives `stage5.md` byte for byte.
- **The builder.** `$S/page-1132/build-r12.py` (the same file as `$S/page-1132-r12/build.py`) with `patch_build_r13.py`, given 7977141694 and 7977118443, gives `$S/page-1132-r13/build.py` byte for byte. `$S/docs-1132/build.py` is the same file.
- **The page.**
  - I copied `$S/page-1132-r13` and ran the copy with the brief's command and `--out` in my own folder. It prints "609 KB, 87 pictures, 13 quotes, checks clean" and exits 0. Its `index.html` and `question.json` are byte-equal to `$S/dry1132r14`.
  - A copy of `$S/docs-1132`, built with its README's command and its `models/`, gives the same two files. So do the two files stored there.
  - The inputs did not change. The `cap10` models equal `models/`, and `shots` and `measure.json` equal round 12's.
  - Against `$S/dry1132r13`, the page changes in four places:
    - the zone paragraph;
    - the two headers;
    - the stage-4 label and sheet, whose quotes now carry `data-src="stage4-r13.md"`;
    - the new review round.
- **R13-1, the part that holds.**
  - At `b7248398`, a Pile types table that is read and holds no type makes Cage's body the Pile types table alone (`CageShowsTypes`, `modules/rebarx/mbi.rebarx.ui/RebarXContent.cs:484`; `BodyTables`, `:480-481`). So "A Pile types read with no type shows Pile types itself on Cage, with no zone table" is true.
  - The answers' "`Found` is false then, because the read was busy, missing or failed" is true too (`platform/mbi.platform/Editing/TableStore.cs:127-131`).
  - The dated correction quotes both earlier sentences rightly (`review-r10.md:121`; `dispositions-r12.md:18`). No other record file says "holds no type", apart from round 13's review and answers, which quote those two.
  - The record's in-place note quotes its line's first text rightly: "holds no Type mark or is not read", as edited at 02:17:17Z.
  - But see R14-1 for how the page names the state.
- **R13-2.**
  - I worked the counts again from the builder's six pastes: 3 taken as drawn in both states, 4 moved with a type chosen, and 6 moved with none (`z_taken`, `z_free_drawn`, `z_taken_moved`, `z_free_moved`).
  - Both outcome columns use the filled Type and No. (`build.py:579-580`, `z_filled` at `:546`). So the headers "As drawn, a type chosen" and "Had From–to come after the inputs, a type chosen" are right, and so is "The table gives each paste where a type is chosen".
  - The new check (`:601-602`) stops the build. I ran three mutants on copies:
    - A seventh paste, Type and No. alone: the build stops with the check's message and exits 1.
    - "Whole rows of three zones" worked with From–to moved, in the no-type state only: the build stops and exits 1. The `:583` check pins only the builder's pastes 0, 2, 3 and 4, so in that state this check is the only guard on pastes 1 and 5.
    - The first mutant with the new check taken out: the build passes "checks clean" and exits 0. So the new check is what stops it.
- **R13-3, in the builder.**
  - The comment at `:571-574` says "#1658 -7974463452 read four of these, naming no state", and it marks the placement as the session's own reading.
  - The stop messages at `:584` and `:586` name no state.
  - #1658 still has two comments, -7973126641 and -7974463452, and has not changed since 01:09:09Z.
  - But see R14-4 for the record.
- **R13-4.**
  - I replayed `make_stage4_r13.py` on a copy, against the clone. It exits 0 in about 50 s.
    - It first gave `stage4-r13.md` byte for byte: main `1d965897`, #1595 at `e72cda38`, #1599 at `c25d2949`, #1651 at `b37ac19e` holding `1d965897`, and #1665 at `cd3985e8`.
    - Replayed at 03:23Z, it changes only #1665's head (Weighed and not filed).
  - Most of its tests test what they say:
    - each PR is still an open draft;
    - its conflicts with the mock, and for #1595 that they equal its three with main;
    - the files it shares with the mock;
    - the row counts at the mock (23 in 7) and at #1651's head (25 in 8).

    The `TypeFallbacks` test is the exception (R14-2).
  - `git merge-tree`, run by hand, agrees:
    - #1595's three conflicts are the same with the mock, with `2cbdb4b7` and with `1d965897`. It shares only `PileScheduleBuilder.cs`, which merges clean.
    - #1599 conflicts only in `RebarXScenarios.cs`.
    - #1651 conflicts only in `RebarXDerived.cs`, with its markers at lines 75-140 of the merged file, inside `TypeFallbacks`.
    - #1665 has no conflict.
  - Since `2cbdb4b7`, main holds only #1673 and #1674. They change two progress-page docs and `CodeRoundingTests.cs`, none of them a mock file.
  - The other open PRs, #207 and #1667, share no file with the mock's 12.
- **R13-5.**
  - #1631's title ends "(draft, round 13)".
  - Its body describes round 13:
    - the mock at `b7248398`, holding `2cbdb4b7`;
    - the branch at today's main `1d965897`, which is its merge base;
    - the `Waits on` lines and a "Not done yet" list.
  - The live body equals `$S/pr1631-body.md`.
  - But see R14-3.
- **#1631 at `1444daf1`** (a draft).
  - Its page folder holds 150 files, the same list as `$S/docs-1132`. 139 are byte-equal, and 11 differ only in CRLF.
  - Its three checks pass: the test suite and the two Oxygen checks.
- **The sheet's opening paragraph.** Checked against #1132's comment list, it names 42 ids, none twice:
  - every review (13), every answer (13) and every earlier drawing (12);
  - stages 1 to 3;
  - #1644 -7973478070, the v26 check -7974516739 and #1658 -7974463452.

  The progress note -7955783847 ("stage 4 in progress") is not a drawing, and round 13 left it out too.

### Weighed and not filed

- **Types that come or go while Cage is open.**
  - When the last type goes, `OnModelChanged` shows every zone row in the views it keeps, whose Type and No. are still filled (`RebarXContent.cs:739`, `ShowChosenType` at `:961-964`). It then posts the refill (`:740`, `:1038`).
  - When a type comes back after Pile types was gone, the kept views show that type's rows with Type and No. open.
  - Both last only until the posted refill, which goes through `BeginInvoke` (`platform/mbi.platform/Hosting/ShellWindow.cs:198-205`). Windows hands a thread its posted messages before its keyboard input (the order `PeekMessage` documents), so no paste reaches those views in between. I read this and did not probe it.
- **The first read and a Recognize.** Both read synchronously and choose the type before the body is made (`:237-253`, `:433-445`). So the zone tables are always made after the type is chosen, or found to be none.
- **Pile types read again after a failed read.** A read that is found again is a change (`platform/mbi.platform/Editing/EditService.cs:987-1008`). So `OnModelChanged` chooses the first type and refills Cage (`RebarXContent.cs:737-740`), and the zone tables reach the type-chosen state.
- **#1665 moved after the sheet.**
  - It moved to `a6f94c79`, committed at 03:12:50Z, after the sheet at 02:57:22Z.
  - Its two new commits remove two lines of `TableEditor.cs` (the open editor on a resize) and add a header test. Neither is a mock file, and neither touches the paste rule.
  - It still shares the same three files, still has no conflict, and still has merge base `2cbdb4b7`.
  - The sheet says its heads were read "as this sheet was written", so it is not wrong, and the next sheet writes the new head.
- **"the main it holds"** (`dispositions-r13.md:27`). The maker writes it from the merge base (`make_stage4_r13.py:90-93`) and does not stop on it. So the sheet's sentence is true by construction.
- **Round 12's history lines.** "Q3's zone tables give #1658's reading where no type is chosen" (`stage4-r13.md:27`, `README.md:28`) describes round 12's page, which puts #1658's reading in that state. It does not say #1658 named the state.
- **The page's own placement.** "#1658 reads a whole row as refused at From–to: that is where no type is chosen" cites #1658 for the outcome and puts the state in a clause of its own. The builder's comment marks that reading as the session's own. Rounds 12 and 13 accepted this form.
- **The README's count method.**
  - The README counts on a `git merge-tree` merge of the branch with #1651. The maker counts at #1651's head.
  - The mock changes no test file, and `count_piles_rows.py` reads only `tests/**/*.cs`, so the two give the same rows.
  - I counted 23 in 7 at `b7248398`, `2cbdb4b7` and `1d965897`, and 25 in 8 at `b37ac19e`. The 2 more are in `RebarXEditingTests.CageLine.cs`.

### Findings

**R14-1, should fix: the page says #1658's state lasts "only while Pile types could not be read". The window says "could not be read" only of a busy or failed read. The state's main case is Pile types gone from the workbook, which the window calls "not in this workbook".**
- **Where.** The words are in five places:
  - the zone paragraph, `build.py:615`: "that is where no type is chosen, which is only while Pile types could not be read";
  - the builder's comment at `:573`;
  - the sheet's round 13 block, `stage4-r13.md:18`;
  - the README's state line, `README.md:29`;
  - the #1132 record's R12-4 line (-7970847792).
- **What the code does at `b7248398`.**
  - **The window's own words.** `Unread` says "The table Pile types is not in this workbook." for Missing. For any other outcome it says "The table Pile types could not be read (Busy)" or "(Failed)" (`RebarXContent.cs:611-614`).
  - **What each outcome is.** The host maps each read (`mbiXaddin/PlatformBridge/TableReadMap.cs`):
    - Missing: no table of that name (`:31`), or the workbook closed (`:14`).
    - Failed: the header row is switched off (`:27-29`), or a refusal Excel gives with any code not named below (`platform/mbi.platform/Editing/ExcelRefusals.cs:40-41`).
    - Busy: Excel is in edit mode or refuses the call (`ExcelRefusals.cs:34-39`).
  - **Live, only Missing reaches the state.**
    - A re-read that is busy or failed keeps the last snapshot and raises no change (`EditService.cs:84-87`, `:1018-1021`).
    - A table that is gone leaves `Current` and is a change (`:1011-1017`). `OnModelChanged` reads that as Missing (`RebarXContent.cs:731`).
  - **Busy or Failed reach it only at the open or a Recognize.** There `ReadsOfService` keeps a read that was not found (`:287-301`, at `:294`; Recognize at `:433-439`).
    - A Failed Pile types read then gives the state, with the zone tables read.
    - A busy Excel answers Busy at once (`:274-275`, #963). The ten reads run in one synchronous pass on Excel's thread, so the zone tables are normally busy too. An unread table is not attached and takes no paste (`View`, `:668-677`).
  - **The tests.** Both tests of the state remove Pile types from the workbook, which is Missing:
    - `Cage_PileTypesNotRead_ShowsTheZoneTablesAsToday`, whose comment says "Pile types is gone from the workbook" (`tests/RebarX.UI.Tests/RebarXEditingTests.Cage.cs:316-319`);
    - `Cage_PileTypesGoesFromTheWorkbook_ShowsTheZoneTablesAsToday` (`:369-379`).
  - So the page leaves out the state's main case. In the window's words, "could not be read" covers only its rarer cases.
- **What it costs.**
  - No number changes.
  - The page's one statement of when #1658's reading applies points you to a note the window shows only for a busy or failed read.
  - A workbook without Pile types is named nowhere on the page. Such a workbook shows the zone tables with every row, and Type and No. open.
  - R13-1's fix named that case: "gone from the workbook, or its read busy or failed" (`review-r13.md:109`). So do the answers: "busy, missing or failed" (`dispositions-r13.md:8`). The page, the sheet and the README dropped it, so R13-1 is done only in part.
  - Two smaller points:
    - "A Pile types read with no type shows Pile types itself on Cage" is harder to read than R13-1's "While Pile types is read and holds no type, Cage shows the Pile types table and no zone table". The writing guide asks for precise terms, explained when necessary (Supabase `copywriting.mdx@86c813ec:14`).
    - "as one is once Pile types holds a type" (`build.py:613-614`, and the comment at `:538`) is exact only with "is read and".
- **Fix.**
  - Make `build.py:613-616` read: "Where a type is chosen, as one is whenever Pile types is read and holds a type, the page fills Type and No. and closes them to a paste. #1658 reads a whole row as refused at From–to: that is where no type is chosen, which is only while Pile types is not in the workbook or could not be read. While Pile types is read and holds no type, Cage shows the Pile types table and no zone table."
  - These are the window's own words for the two cases (`RebarXContent.cs:613-614`).
  - Use the same words in:
    - the comment at `:571-574`;
    - the next sheet's round block;
    - the README's state line;
    - the record's R12-4 line.
  - The quoted records stay word for word. The answers' "busy, missing or failed" already holds.
- Axes 4, 5 and 7.

**R14-2, optional: the sheet's maker checks less than the sheet, the README and the answers say it does.**
- **Where.** `make_stage4_r13.py:94-95`:
  `if "TypeFallbacks" not in git("diff", holds["1651"], heads["1651"], "--", "*RebarXDerived.cs"): raise SystemExit("#1651 no longer rewrites TypeFallbacks")`.

  Four texts claim more:
  - its docstring, "checks every claim the sheet makes of them" (`:5-6`);
  - the sheet, "checks what it says of them" (`stage4-r13.md:21`);
  - the README, "checking everything the sheet says of them" (`README.md:37`);
  - the answers, "It stops unless each PR is still an open draft and everything the sheet says of it holds" (`dispositions-r13.md:24-27`).
- **What fails.**
  - The test passes whenever the name appears anywhere in the diff, a context line included. So any change within three lines of the signature passes it.
    - In #1651's real diff, the name appears only on a context line: the hunk `@@ -54,10 +54,7 @@` shows the unchanged signature.
    - I tried a mutant commit in the clone (`219f1279`). It changes one doc line beside the signature and leaves the body untouched. I ran the check's test on it, and it passes.
  - Today's claim is still true. At `b37ac19e`, #1651 adds 50 lines and removes 17 in `RebarXDerived.cs`, all inside `TypeFallbacks` (main's `:55-88`). Only the check is weak.
  - One claim of the sheet is not checked at all: #1665's "Pile types' headers that gain a unit grow …". That is round 8's reading, and it needs a build.
  - The maker reads only the four PRs it names, so a new open PR on the mock's files would not stop it. None exists today.
- **Fix.**
  - Test the method's body. Read `TypeFallbacks` from its signature to its closing brace at the merge base and at the head, and stop unless the two differ. Or stop unless a `+` or `-` line falls inside that range.
  - List the open PRs (`gh pr list --json number,files`), and stop on one that touches a mock file the maker does not name.
  - In the docstring, the README and the next answers, say what is checked: each PR's draft state, conflicts, shared files and row counts, and the `TypeFallbacks` hunk. Say that the header claim is round 8's.
- Axes 5 and 10.

**R14-3, optional: #1631's body overstates what the record holds, and two of its three `Waits on` lines are not in the owner's form.**
- **Where.** #1631's body:
  - "The record files are word-for-word copies of #1132's comments."
  - "Waits on the coordinator: when the page goes to the owner. …"
  - "Waits on Xadd-in#1644: the owner's word on Long values. …"
- **What fails.**
  - Five of the 39 record files are not copies of a #1132 comment:
    - the four makers, `make_stage4_r11.py` to `make_stage4_r13.py` and `make_stage5.py`;
    - `probe-1643.md`, which is #1643 -7970715628.

    And `stage5.md` is made from the round comments by `make_stage5.py`. The README gives each file's source rightly (`README.md:37-43`). So only the body's one-line summary is wrong.
  - The owner's forms are `Waits on <repo>#N: <what>` and `Waits on the owner: <what>` (mbi-skills#142 -7710859317). The coordinator collects the open lines with one search.
    - The first line keeps the first form, with `muhammadbayoumi/Xadd-in#1132`.
    - "the coordinator" is neither an issue nor the owner.
    - "Xadd-in#1644" lacks its owner, so GitHub does not link it.
  - The README's list of dated corrections (`README.md:38`) names round 6's and round 7's. It leaves out the one round 13's answers carry under R13-1.
- **Fix.**
  - Reword the record sentence: "The record files are #1132's comments word for word, except the makers, `stage5.md` (made from the round comments) and `probe-1643.md` (#1643's)."
  - Reword the waiting lines:
    - "Waits on muhammadbayoumi/Xadd-in#328: the coordinator's word on when the page goes to the owner …" (or whichever issue that word will land on), or "Waits on the owner: the answers to Q1, Q2 and Q3, through the coordinator";
    - "Waits on muhammadbayoumi/Xadd-in#1644: …".
  - Add round 13's correction under R13-1 to `README.md:38`.
- Axis 6.

**R14-4, optional: the #1132 record comment, as round 13 left it, still credits #1658 with the state. Its "local" times also run up to three hours ahead.**
- **Where.** -7970847792, last edited at 03:00:11Z:
  - Its R12-4 line says "#1658 read the zone rows where no type is chosen, which is only while Pile types could not be read." Round 13 corrected this line in place for R13-1, but kept "#1658 read … where no type is chosen".
  - Its update headings say "about 02:35 local", "05:15", "06:40", "07:40", "08:30" and "09:10".
  - The answers repeat one of them: "The #1132 record's update of about 08:30" (`dispositions-r13.md:13`).
- **What fails.**
  - #1658 -7974463452 names no state (R13-3). The record's line credits it with one. It also contradicts the record's own next update, which says the builder now gives the state "as the session's own reading, not #1658's".
  - The comment's edit history dates each update:

    | Label | Added (UTC) | At UTC+3 |
    |---|---|---|
    | about 02:35 local | 23:22Z | 02:22 |
    | about 05:15 local | 00:32Z | 03:32 |
    | about 06:40 local | 01:15Z | 04:15 |
    | about 07:40 local | 01:43Z | 04:43 |
    | about 08:30 local | 02:17Z | 05:17 |
    | about 09:10 local | 03:00:11Z | 06:00 |

    The session's commits are at +03:00. #1631's own commits agree with the history: round 12's page `92aa5cb2` at 05:16:57+03:00, and round 13's `1444daf1` at 05:59:15+03:00. The updates that report those two heads are labelled 08:30 and 09:10.
- **Fix.**
  - Reword the R12-4 line: "#1658 read four outcomes and named no state. By the session's reading, they are the outcomes where no type is chosen, which is only while …", ending with R14-1's words.
  - Give the updates' times in UTC, as the posts' own times are, or correct the labels.
  - In the next answers, cite the update by its UTC time.
- Axis 5.

### The eleven axes, on round 13's change

| Axis | Result |
|---|---|
| 1. References | The new cites hold at `b7248398`: `CageShowsTypes` (`:484`), `BodyTables` (`:480-481`) and `TableStore.cs:127-131`. The dated correction quotes `review-r10.md:121` and `dispositions-r12.md:18` rightly. R14-1: "could not be read" is the window's word for a busy or failed read only (`RebarXContent.cs:611-614`). R14-4: the record still credits #1658 with the state. |
| 2. Values | 3, 3, 4 and 6 hold. The new check stops the build on two mutants, and a third mutant shows it is what stops them. The page rebuilds byte for byte from both folders. |
| 3. Accessibility | The page only changes text. No product surface changed. |
| 4. States | R14-1: the page names the state #1658's reading belongs to by its rarer cases only. The one-turn states when types come or go are weighed above. |
| 5. Honesty of the data | R14-1, R14-2 and R14-4. |
| 6. Project rules | The mock never merges and takes no version. #1631 is a docs-only draft at today's main, and its three checks pass. The record files equal their comments. R14-3: #1631's body, and two of its `Waits on` lines. |
| 7. Words | R14-1: "could not be read" against the window's "not in this workbook", and "A Pile types read with no type". The new count sentence and the headers read right. |
| 8. Smallest size | Not run (Not checked). Each header grew by 15 characters. |
| 9. Cost | None: the change is to a page and the record. |
| 10. Collisions | Main is still `1d965897`. #1595, #1599 and #1651 have not moved since the sheet. #1665 moved to `a6f94c79`, and every claim the maker checks holds there. R14-2. |
| 11. The profile's own axes | No control is drawn, and nothing on Excel's thread changes. Native-first and the keyboard walk are untouched. |

### Not checked

- **The layout check.** Headless Edge (`--headless=new --dump-dom`, 1024 wide, on a copy of the page) exited 0 with an empty page. I left it there, as the brief says. So the session's "clean at 1024, 720 and 375" is its own. The two longer headers are what that check would test.
- **The pastes and the read states in the window.** I ran no probe, gallery, build or test. The read states, the posted refill and the order of messages come from reading the code at `b7248398`.
- **The TypeFallbacks mutant.** I ran the check's own test on it, not the whole maker.
- **#1665's header claim**, round 8's reading. It needs a build.
- **The pictures.** Round 13 changed none.
- **The writing guide.** I read only the sentences round 13 changed against it.
- **The sheet beyond its round 13 block, its opening paragraph and its PR lines.** Its row and marker cites are round 11's and unchanged, and round 13's review checked a sample of them at `b7248398`.
- **#1631 beyond its page folder, title, body and checks.**

### Counts

- Must fix: 0
- Should fix: 1 (R14-1)
- Optional: 3 (R14-2, R14-3, R14-4)

**What was done with round 14's findings** (-7978361277), word for word:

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

**Round 15** (-7980536171), word for word:

## #1132 step 3, stage 5 round 15: independent review of round 14's change

Scope: round 14's change only. That is the builder that `$S/page-1132/patch_build_r14.py` makes from round 13's, with the renderer's new line form; the page `$S/dry1132r15`; round 14's answers -7978361277 and sheet -7978386464; #1631's title and body; the #1132 record -7970847792; and #1631 at `f5297fc4`. The code is read at the mock's `b7248398`, which holds main `2cbdb4b7`. GitHub was read live at 04:17 UTC, and again at 05:01 UTC. I wrote nothing in the worktree, posted nothing, and ran no gallery, build or test there. The builder ran on a copy outside the repository. Every fetch, diff and `git merge-tree` ran in my own clone of the worktree. A copy of the page folder was served on 127.0.0.1 and read in the app's browser pane.

`build.py` is round 14's builder, `$S/page-1132-r14/build.py`. It is the same file as #1631's `docs/rebarx/pages/2026-12-22-1132-input-columns/build.py`.

**Grading.** The coordinator asked this round to grade by the owner's interim gate (#328 -7979226307, posted at 04:23 UTC, after the brief). Must fix and should fix are kept for a fault the reader meets on the page, where the page shows the owner what users would meet: a wrong number or picture, a wrong claim about the window that would change his choice, a page part not like v26 or better, or a page that fails to build or render. Every internal finding is optional and starts no new round. Each finding says which side of that line it falls on, and why.

### Findings

#### Should fix

- **R15-1. The page draws Pile types and Piles as main drew them before #1665, which merged after the sheet.**
  - **Where.**
    - The 14 pictures of Pile types and Piles (`$S/page-1132-r14/shots/shots.json`):
      - pile-types, pile-types-problems, piles, old-pile-types and old-piles, in both themes;
      - marked-pile-types, marked-piles, v26-pile-types and v26-piles, in Clay light.
    - `build.py:742`, The grids' look: "main shows the sheet's own headers".
    - `build.py:743`: "#1377's task 3 is #1665, a draft".
    - `build.py:745`, Pile types' two inputs: "#1665's units in the headers would push them further out". The caption is at `build.py:49`.
  - **What fails.**
    - #1665 left draft at 03:58:50Z and merged 4 seconds later, as `88b5c4cb`. That was 10 minutes after the sheet (03:48:30Z) and 6 minutes after the record's last edit (03:52:24Z), so round 14 could not have drawn it. Main has since merged #1691, #1667 and #1693, which change docs only, up to `b9111c66`.
    - The mock merges with `e0f7a3d4` and with `b9111c66` with no conflict. The code below is read in the merge with `e0f7a3d4` (`git merge-tree`, tree `6f90ae85`). In that merge, a grid header is its words, then its unit:
    - `column.HeaderText = string.IsNullOrWhiteSpace(unit) ? column.Name : column.Name + " (" + unit + ")";` (`platform/mbi.platform/Window/Table/TableEditor.cs:1152` in the merged tree)
    - So the new Platform column reads "Platform (m)", and its neighbours "Cut-off (m)" and "Toe (m)". Pile types' Diameter reads "Diameter (mm)" (`modules/rebarx/mbi.rebarx.ui/RebarXTables.cs:117`, `:131-132` and `:169` in the merged tree).
    - The number headers stand on the right. The columns that are not frozen share the grid's width in proportion to their least widths, and never go below them. Where those widths leave room, the columns spread to the grid's edge (`FitColumn`, `TableEditor.cs:1346-1363` in the merged tree).
    - The pictures show none of this. They are true captures of `b7248398`, but not of the screen #1132's columns will be built on. This is R10-1's case again: there, #1626 merged 96 seconds before the page was built.
    - The v26 line still lists units in the headers as a difference from main, and #1665 as a draft. On main, that difference is gone.
    - What 600 × 400 cuts in Pile types is not measured on main. The least widths now take the units in, so "further out" is a guess the redraw can measure.
    - The 73 Settings pictures stand. `TableRecord` draws Settings (`platform/mbi.platform/Window/TableView.cs:462`), and none of main's merges since the mock touch it (`git diff b7248398...e0f7a3d4` lists 7 code files, none of them `platform/mbi.platform/Window/Table/TableRecord.cs`). So Q1's measured widths stand.
  - **Fix.**
    - Merge today's main into the mock. Capture, measure and compose the 14 pictures again, and rebuild. Read #1694 (R15-2) first, since it sets a column's side.
    - Say what 600 × 400 cuts in Pile types on main, at `build.py:745` and in the caption at `build.py:49`.
    - Reword The grids' look (`build.py:742-743`): main shows units in the headers since #1665 (`88b5c4cb`), and say which of v26's grid differences remain.
    - Then fix R15-2's texts.
  - **Grade: should fix.** Axes 5 and 10. It sends the page back to stage 4.
  - **Side of the line: blocking.** The reader meets 14 pictures, the new Platform column among them, with headers and widths the window will not draw, and a v26 line that calls a settled difference open.

#### Optional

- **R15-2. The sheet and #1631's body still describe main as it was before #1665.**
  - **Where.**
    - `stage4-r14.md:5`: "Main has since merged #1673 … and #1674 …, up to `1d965897`, which touch none of the mock's files."
    - `stage4-r14.md:196`: "#1665 (a draft at `a6f94c79` …)".
    - `stage4-r14.md:195`: #1651 is "At `b37ac19e`, which holds main `1d965897`". `:193` puts #1599 at `c25d2949`.
    - #1631's body, line 23: "This branch holds today's main, `1d965897`."
  - **What fails.**
    - Main merged #1665 (`88b5c4cb`), which changes three of the mock's files (`RebarXDerived.cs`, `RebarXTables.cs`, `TableEditor.Input.cs`). It then merged #1691, #1667 and #1693, all docs, up to `b9111c66`.
    - #1694 is a new draft, opened at 04:26 UTC: "#1377's alignment piece: a table definition can set a column's side". At `7484c765`, which holds `88b5c4cb`, it shares `ColumnSpec.cs` and `TableEditor.Input.cs` with the mock, and `git merge-tree` finds a conflict in `ColumnSpec.cs`. The sheet does not name it, and the maker would stop on it.
    - #1651 is now at `256a3729` and holds `88b5c4cb`. Its own new commit, `a35309a7`, is "Cage draws no row with no type to choose, and says why in a Warning where Pile types was not read".
    - What the sheet says of #1651 still holds there:
      - it shares `RebarXDerived.cs` and `RebarXScenarios.cs`, and conflicts in `RebarXDerived.cs` alone;
      - it changes lines inside `TypeFallbacks`: hunks at 58, 69, 78 and 82, and the method spans `RebarXDerived.cs:56-89` at `88b5c4cb`;
      - it gives 25 rows in 8 files.
    - #1599 is now at `d16105bb`. It still holds `1d965897`, and still shares and conflicts in `RebarXScenarios.cs` alone.
    - #1595 is now at `398493c1` and holds `e0f7a3d4`. It still shares `PileScheduleBuilder.cs`, but now has no conflict with the mock, where the sheet gives the three it had with main.
    - #1631 and #207 share no file with the mock. Main at `e0f7a3d4` gives 23 rows in 7 files.
    - `make_stage4_r14.py` stops on today's main, as it was built to. #1665 is not in `KNOWN` (`:94-98`), and main's merges now touch the mock's files (`:99-101`).
  - **Fix.** The next sheet's maker names main's new merges, reads the new heads, and names #1694. It adds #1651's Warning to #1651's line, and says #1595 no longer conflicts. #1631's body names the main its branch holds.
  - **Grade: optional.**
  - **Side of the line: internal.** These are a record's words and a PR body's, and R15-1's redraw rewrites them anyway.

- **R15-3. Q3's zone counts hold where a zone table is read. When Excel is busy, none is read.**
  - **Where.** Q3's zone paragraph, `build.py:616-627`:
    - "only while Pile types is not in the workbook or could not be read";
    - "Where no type is chosen, From–to after the inputs would take all %d";
    - "As drawn, the zone tables take %d of these %d pastes and refuse %d, whether a type is chosen or not".
    - The #1132 record -7970847792, line 113, says the same: "There, From–to after the inputs takes all 6 pastes."
  - **What fails.**
    - Where only Pile types could not be read, the zone tables are read and the counts hold. A header row switched off is Failed (`mbiXaddin/PlatformBridge/TableReadMap.cs:18-31`). The zone tables then show with Type and No. open, as #1658 reads them.
    - Where Excel was busy, for example while a cell is being edited, every table is refused (0x800A03EC, VBA_E_IGNORE, CallRejected or RetryLater; `platform/mbi.platform/Editing/ExcelRefusals.cs:30-43`). The open and Recognize read all ten tables in one pass (`Reload`, `platform/mbi.platform/Editing/EditService.cs:84-92`), so the zone tables are normally busy too.
    - An unread table shows "could not be read (Busy)" under its headers (`Unread`, `modules/rebarx/mbi.rebarx.ui/RebarXContent.cs:611-614`; `:676`) and takes no data (`takesData`, `:668`). So it takes none of the six pastes, not 3 or 6.
  - **Fix.** Write "Where no type is chosen and a zone table is read, …", or add one sentence on the busy case.
  - **Grade: optional.**
  - **Side of the line: internal.** It is about a state where no option takes any paste, so no option's numbers change.

- **R15-4. The renderer's new line form takes, as text, lines that used to stop the build.**
  - **Where.** `build.py:122-125`.
  - **What fails.** A line under an item, indented at least as deep as the item's words, joins that item as `<br>` text. My probes on round 14's `render()` found:
    - **Taken as text, wrongly:**
      - table rows, a code fence, ordered items, a `>` quote, a `*` item or a `##` heading under an item;
      - before round 14, each of these stopped the build with "a list line the renderer does not know".
    - **Refused, rightly:** a line under a nested item at the outer depth, a paragraph after a list with no blank line, and a line indented 1.
    - **Taken, rightly:** a line under a nested item at its own depth, and round 14's one use, R14-2's code line in `stage5.md`.
    - No record on the page uses the forms taken wrongly, so the page renders as it did.
  - **Fix.** Take a continuation line only if it does not start with `|`, a fence, `1.`, `>`, `*`, `+` or `#`, so those stop the build again.
  - **Grade: optional.**
  - **Side of the line: internal.** It is the builder's code, and no line on today's page renders differently.

- **R15-5. The renderer flattens an indented block after a blank line inside an item. Four such blocks are in round 14's review.**
  - **Where.** `review-r14.md:56`, `:151`, `:179` and `:202`, as the page's review section renders them.
  - **What fails.**
    - Each such block renders as one paragraph. Its list lines run on with " - ", and its table rows with "|".
    - The four in round 14's review:
      - in What holds, `:56`: the list after "The `TypeFallbacks` test is the exception (R14-2)", from "`git merge-tree`, run by hand, agrees" on;
      - in R14-2, `:151`: the "Four texts claim more" list;
      - in R14-3, `:179`: "And `stage5.md` is made …", which runs on into the next items (the owner's `Waits on` forms and the README's list);
      - in R14-4, `:202`: the table, which shows raw pipes: "| Label | Added (UTC) | At UTC+3 | |---|---|---| …".
    - The page had 13 such places before round 14 (rounds 2, 3, 4, 7 and 13) and has 17 now. Every word is there, but its form is lost.
  - **Fix.** Render an indented block after a blank line as a paragraph of its item, with its list lines and table rows as a nested list and table. The records are posted comments, so the renderer must carry their forms; their authors cannot change them.
  - **Grade: optional.**
  - **Side of the line: internal.** The reader meets it only in the review record, which shows nothing users would meet, and no word is lost.

- **R15-6. Three record texts are wrong in a detail.**
  - **The #1132 record -7970847792.**
    - **Where.** Line 1.
    - **What fails.** Its title keeps local time, "(2026-12-23, ~02:10)", while its updates have been in UTC since R14-4. The first update is "2026-12-22, 23:22 UTC" (line 51), so it reads as a day older than the record. The comment was made at 22:54:02Z.
    - **Fix.** Make the title "(2026-12-22, 22:54 UTC)".
  - **#1631's body.**
    - **Where.** Line 19: "`make_stage5.py` puts the reviews and their dispositions together in it, each word for word".
    - **What fails.** Round 1's review is named, not copied: `stage5.md:3` says "the review itself is on #1132", and `make_stage5.py:1` says "round 1 named".
    - **Fix.** Write "each later round word for word; round 1's review is named".
  - **The answers -7978361277, R14-1.**
    - **Where.** `dispositions-r14.md:16-19`: "The same words are now in: … the README's round 13 line".
    - **What fails.** The README's round 13 line (#1631's `docs/rebarx/pages/2026-12-22-1132-input-columns/README.md:29`) no longer states the state: "Q3 now says when a zone table shows with no type chosen". The words are in its round 14 line (`:30`).
    - **Fix.** Add a dated note under R14-1, and add it to the README's list of dated corrections.
  - **Grade: optional.**
  - **Side of the line: internal.** These are the words of the record, the PR body and the answers.

### What holds

- **R14-1 is done, and it is true at `b7248398`.**
  - Q3's words are the window's own: "is not in this workbook" and "could not be read" (`Unread`, `modules/rebarx/mbi.rebarx.ui/RebarXContent.cs:611-614`).
  - Pile types going missing while Cage is open:
    - `ReadAgain` drops the table, which is a change (`platform/mbi.platform/Editing/EditService.cs:1011-1017`);
    - `KeepCageType` then gives no type (`RebarXContent.cs:951-958`), and `RebarXContent.cs:740` calls `RefillCageSoon`;
    - the new zone views have no fill (`ZoneFillOf`, `RebarXContent.cs:981-987`), so a whole row is refused at From–to.
  - A busy or failed read while Cage is open keeps the last snapshot, with no change, so only a missing Pile types takes the chosen type away (`EditService.cs:84-87`, `:1018-1021`).
  - "While Pile types is read and holds no type, Cage shows the Pile types table and no zone table" holds (`BodyTables`, `RebarXContent.cs:480-481`; `CageShowsTypes`, `RebarXContent.cs:484`).
  - "whenever Pile types is read and holds a type" also holds: `KeepCageType` takes the table's first type.
  - The builder's comment, the sheet's round 13 line and the record's R12-4 line carry the new words. The README's round 13 line is covered in R15-6.
- **R14-2 is done.**
  - The maker checks `TypeFallbacks`' own hunks, and reads every open PR's files through git.
  - Round 14's doc-line mutant `219f1279` stops it.
  - I made five more mutants on `1d965897`. Each is placed rightly:
    - a body line changed is inside the method;
    - a line added before its closing brace is inside;
    - its closing brace deleted is inside;
    - a line added after its closing brace is outside;
    - a doc line added above it is outside.
  - #1651's hunks fall inside at `b37ac19e`, `418f5909` and `256a3729`.
  - `gh` lists 100 of #1651's 180 files (181 at `418f5909`), so the reason for reading the files through git is true.
- **R14-3 is done, except R15-6's sentence.**
  - Each record `.md` file equals its comment: 36 comments on #1132, plus #1643 -7970715628 for `probe-1643.md`.
  - The README's id for each file matches.
  - `stage5.md` is the one `.md` file that is not a comment, and `make_stage5.py` remakes it byte for byte.
  - The three `Waits on` lines take the owner's form, `Waits on <repo>#N: <what>`, each with the repository's full name.
- **R14-4 is done, except R15-6's title.**
  - The comment's edit history holds 8 versions. Each UTC heading matches the edit that added it: 23:22:10, 00:32:07, 01:15:23, 01:43:41, 02:17:17 and 03:00:11. The 03:52:24 edit added "03:52 UTC".
  - The R12-4 line is true. #1658 -7974463452, unchanged since 01:09:09Z, reads four outcomes and names no state, and nothing in the record credits it with one.
- **The builder and the page.**
  - Round 14's patch on `build-r13.py` gives `build.py` byte for byte.
  - A copy built with the brief's command printed "652 KB, 87 pictures, 13 quotes, checks clean". Its `index.html` and `question.json` equal `$S/dry1132r15`'s.
  - A copy of `$S/docs-1132`, built with the README's command, equals `$S/dry1132r15`. Its models equal `$S/cap10`'s, and its shots and `measure.json` equal round 14's.
- **Round 14 changed only what it says.**
  - From `$S/dry1132r14` to `$S/dry1132r15`, the page changed in these places only:
    - Q3's zone paragraph;
    - the sheet's label and record;
    - the new round 14 review and its answers;
    - the footer's list.
  - The v26, Q1 and Q2 sections are unchanged, and so is `question.json`. Every earlier record renders as before.
  - The new line form is used once, and renders under its item as `<br><code>…</code>`.
- **The posts.**
  - -7978301588, -7978361277 and -7978386464 equal their record files, and none was edited after it was posted.
  - The sheet's opening paragraph names 45 ids, none twice:
    - the 14 reviews;
    - the 14 sets of answers;
    - the 13 earlier drawings;
    - stages 1 to 3, #1644 -7973478070, -7974516739 and #1658 -7974463452.
- **#1631 at `f5297fc4`.**
  - Its folder holds the same 154 files as `$S/docs-1132`: 143 equal byte for byte, and 11 differ only in line endings.
  - Its three checks pass, and its title says round 14.

### Weighed and not filed

- **`method_lines` counts braces.**
  - That is safe at every commit it reads, which is the main #1651 holds. `TypeFallbacks` has no brace in a string or a comment, and a block body: `:55-88` at `1d965897`, and `:56-89` at `88b5c4cb`.
  - It would misread an expression body or a brace in a string. Its docstring names the block-body assumption, and the next round's maker replaces it.
- **`--limit 200`.** Six PRs are open. Past 200, `gh` would cut the list without a word. Not filed.
- **The #1132 record's 04:25 UTC edit** adds the interim gate and changes the next steps. It changes none of the lines this review cites (1, 51 and 113).

### The eleven axes, on round 14's change

| Axis | What I found |
|---|---|
| 1 References | #1658 -7974463452 holds as cited. The grids' v26 line cites #1665 as a draft (R15-1). |
| 2 Values | Q3's counts hold where the zone tables are read. #1665's change to `TableEditor.Input.cs` is alignment and widening, so the paste rule and Q3's counts hold on main. The busy case is R15-3. |
| 3 Accessibility | Round 14 changed words only. The new line joins its item, so a screen reader reads it as part of that item. |
| 4 States | R14-1's states hold as traced. The busy case is R15-3. |
| 5 Honesty of the data | R15-1 and R15-2. The records equal their comments. |
| 6 Project rules | Stage 4 draws the screen that will be built: R15-1. The `Waits on` forms are right. #1631 is a docs-only draft. |
| 7 Words | The changed sentences use the window's own words and read plainly against the writing guide (`copywriting.mdx@86c813ec`). |
| 8 Smallest size and every script | Clean at 1024, 720 and 375 in my run once the pictures had loaded (see Not checked). R14-2's code line wraps inside its column at 375 (56 to 355 px). The page is English only. |
| 9 Cost | No count changed in round 14. |
| 10 Collisions | #1665 merged: R15-1 and R15-2. #1694 is new and conflicts in `ColumnSpec.cs`. #1651, #1599 and #1595 are as R15-2 says. The mock merges clean with `b9111c66`. |
| 11 The profile's axes | Native-first: no change. Excel's thread: the busy reads (R15-3). The review controls: unchanged, real-harness captures. |

The `mbi-ask` rules hold where round 14 touched them. The options, their order, their numbers and the session's weighing are unchanged, `question.json` included. The builder checks every number and all 13 quotes.

### Not checked

- **The layout in a visible browser.**
  - The app's browser pane was hidden, and no lazy picture loads in a hidden pane. So the page's own check, run there at load, reported all 87 pictures as not loaded.
  - Once the pictures were made to load, it was clean at 1024 (at once and after 1.5 s), at 720 and at 375. Nothing was wider than the window. The 88th image is the zoom dialog's, which has no source.
  - All 87 pictures load lazily (`build.py:170`), and the check runs once, at load (`overlap.js:40-41`). I did not check whether a fresh open in a visible browser shows the check's line for pictures not yet near the screen.
  - Headless Edge returned an empty page, so I left it there.
- **Pastes in the window.** No probe ran on the zone tables, as the page says. The busy case is read from the code.
- **#1665's pictures.** I did not draw or measure them. That Settings' pictures stand is read from the diff, not from a capture.
- **The writing guide** beyond the changed sentences.
- **The sheet** beyond its round 14 lines and its collisions lines.
- **#1651's Warning** against v26.

### Counts

No must fix, one should fix (R15-1) and five optional (R15-2 to R15-6). By the interim gate, R15-1 is the one blocking finding. The five optional findings start no round.

**What was done with round 15's findings** (-7981118821), word for word:

## #1132 step 3, stage 5 round 15: what was done with each finding

Round 15's review is -7980536171: no must fix, one should fix (R15-1, blocking) and five optional. Under the owner's gate of 2026-12-23 (#328 -7980477336), round 15's reviewer alone re-reads R15-1's fix.

**Blocking**
- **R15-1, done.**
  - The mock now holds main `1a54ad34`, at `1868febd`: #1665 (`88b5c4cb`), #1694 (`4f13986f`, a column's side), #1697 (`6d438186`) and #1595 (`90e4eb43`). #1694 gave the one conflict, in `ColumnSpec.cs`: both sets of optional parameters stay.
  - The mock's gallery looked a column up by its drawn header, which now carries the unit, so `marked-piles` failed. It now looks it up by name (`70d1328d`).
  - All 174 captures were taken again, and each settled. 32 of the 87 pictures changed:
    - the 14 of Pile types and Piles;
    - 18 of Settings, where #1697 writes a bar diameter as d and no longer as Ø, or where only the caret differs. The review said the Settings pictures stand; they did, until #1697 merged.
  - `measure.py` gives the same numbers as before, so Q1's widths, line counts and cut Sources stand.
  - **What the sizes cut in Pile types, as it opens:**
    - at 600 × 400, Bottom cover is cut, and CSL tube count and Test pile are both out of view. Before #1665, CSL tube count was cut and only Test pile was out of view;
    - at 1100 × 640, CSL tube count is whole and only Test pile's edge shows. The page had said nothing of 1100.
  - The caption, "The grids' look" and "Pile types' two inputs" now say this. Units in the headers are no longer a difference from v26 in Pile types (corrected for Piles below).

**Optional**
- **R15-2, done.** Round 15's sheet and #1631's body name today's main and the open PRs at their heads. Four PRs that share the mock's files are new since round 14: #1702, #1704, #1705 and #1709. The sheet names each. #1705 gives the input tables concept v26's font, header band and taller rows, so the pictures will differ in look once it merges. It changes no question of the page, so the page says so and is not held for it.
- **R15-3, done.** Q3 says "Where no type is chosen and a zone table is read", and that no table is read while Excel is busy.
- **R15-4, done.** A table row, a fence, an ordered item, a quote, a heading or a `*` or `+` item under a list item stops the build again.
- **R15-5, done.** An indented block after a blank line keeps its form as a list or a table. It stands after its item, not nested in it. The page's text was compared before and after: no word was lost.
- **R15-6, done.** The record's title is in UTC. #1631's body says round 1's review is named, not copied. A correction of round 14's answers: under R14-1, the words are in the README's round 14 line, not its round 13 line.

**The re-read of R15-1's fix, 2026-12-23** (round 15's reviewer, on #1631 at `7d252648`). It found one blocker and four optional points:
- **Blocker, done.** "The grids' look" said that v26 has units in its headers. That is true of its Pile types only. In v26's Piles no header has a unit, and the line above the table names the metres (`v26.html:419`, `:522`). R15-1 itself had asked for the wording. The page now says so, and names what settles main's units: the owner's answer to #1377's Q2 (-7954101384).
- **The caption, done.** At 1100 × 640 it now says that only Test pile's edge shows, as the text does.
- **Main moved.** #1702 merged as `3eed3654`, so Embedment now starts at 100 mm with a Source. The page's opening says that its pictures show the row before that. #1704 merged as `c8050c96`, hidden, so it changes nothing drawn here.
- **No change needed:** Q3's sentence on a busy Excel is true for the state it names, and the renderer lost no word.
- The reviewer composed every picture again from the captures, byte for byte, and measured Q1's widths again with the same result.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
