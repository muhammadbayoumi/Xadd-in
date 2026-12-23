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
