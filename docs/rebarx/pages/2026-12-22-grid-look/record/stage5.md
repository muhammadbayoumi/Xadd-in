**#1377, stage 5: the critical review, closed.** Three independent reviewers reviewed round 2. Round 3 of the mock fixes every must and should they found, and the same reviewers re-checked it. Below are the review's result, the questions for you (Q1 to Q4, the recommended option first), and round 3's reference sheet. The page with every picture comes to you through the coordinator at stage 6.

## The review's result

Three independent reviewers each read only the mock-up, the sheet, `mbi-design` and the profile. Usage was over 75 %, so the review ran with three reviewers, each on its own axes (the lighter-review rule, #328):
- **A** (references, values, the project's rules, words): 3 must, 12 should, 4 optional.
- **B** (accessibility measured, states, the smallest size): 4 must, 5 should, 4 optional.
- **C** (data honesty, cost, collisions, risk to your decision): 4 must, 4 should, 3 optional.

Several findings overlap. Every must and should is fixed, in one of three places: the mock (round 3: `8165dd12` and `7c4c036a`, then `4aee8770` and `127d0e31` at the re-check, on `mock/1377-grid-look-2`), this sheet, or the build's requirements below.

**What changed:**
1. **Q3 and Q4 now recommend B: today's row header, with Windows' own «*» in it.** Round 2 recommended no row header. The review measured what that costs:
   - the pointer can no longer select rows;
   - a mark in another cell no longer shows at the row's start;
   - the row's own mark hides behind the key cell's;
   - the new row is drawn by our code, whichever Q4 option.
   A also reverses your W-S7 answer. It stays an option, with those costs drawn (`q3a-*`).
2. **Page-filled values are italic again,** in the derived look (#1299 rule 3). Upright and muted, they differed from a typed value by colour only, at 1.63 to 2.19:1.
3. **Pile count's blank is derived, not inherited.** The core counts the piles and uses that count; a typed count feeds only check P-06.
4. **Inherited values carry the «↓» under A too.** The italic header that was to set derived values apart was never drawn: the headers are upright, and the sheet no longer claims otherwise. Without the «↓», inherited and derived values differed by colour only.
5. **The legend** is built from what the grids show. `TableView` owns it, and makes it again at each read and fallback, and when the theme or the DPI changes.
6. **The new row's ×** is off, with a reason. UI Automation and the row menu had offered to delete a row that is not there. The × cell shows the focus when current, and UI Automation names the row as the new row. Main has the same fault: #1482.
7. **The result columns:**
   - read-only through `SetReadOnly`, with its reason;
   - no exception swallowed;
   - the core's «Not calculated» for a type it leaves out.
   Rows 16 and 17 now cite your answers on #1378 (-7945365417).
8. **Selection without the focus:** rows selected whole keep Windows' highlight, as DataGridView draws them; only the current cell's selection hides, as in Supabase's grid. Supabase keeps `bg-200` on such rows, but that is its `card`, 1.02 to 1.15:1 on the background, under the 3:1 a state needs, so it does not ship.
9. **The contrast theme:** inherited values and the new row's words take `GrayText`.
10. **The sheet's citations,** corrected:
    - rows 2 and 5: v26's lines;
    - row 7: a session's request, not a ruling;
    - row 8: #310's answer 2;
    - row 11: Supabase selects rows by a check-box column;
    - row 19: C holds turns;
    - rows 10, 12, 14, 15, 17 and 18.
11. **Main moved under the mock:** #1448 (1301c) made three columns drop-downs. Rows 21 and 22 are new, and so are their states, `today-cage-list` and `rec-cage-list`.
12. **New states drawn,** with and without the row header:
    - a refused value in its editor;
    - a selected row;
    - a row waiting to be deleted.
    The row marks are drawn in the contrast theme too.
13. **The keyboard walk** is now in the sheet.

**Filed:**
- #1471: column minimum widths are not scaled with the DPI;
- #1472: menu items are under 24 px;
- #1482: in main, the new row's × is live, and a selected row's × cell keeps no highlight;
- #1486: in main, a page-filled value's italics say nothing to UI Automation or in a tooltip;
- a misplaced thousands separator taken as another number, already #979 OPTIONAL-4, with this review's example added (-7951886740);
- the results' build points, on #1378 (-7950263903).

**Left for the build (stage 7), not for the look:**
- one place for the value looks, shared by the grid, the record view and the legend;
- units only from `ColumnSpec.Unit`;
- the masses from `BbsMasses`;
- one schedule per change, shared with the Drawing tab;
- the new row's noun from `RebarXWords`, not cut from the Add button's words;
- the two reasons the mock leaves as «[words pending #296]», which a screen reader reads aloud: why the new row's × is off, and why a results table takes no typing;
- main's comment that Windows' editor covers a refused cell's mark, corrected (`TableEditor.Input.cs@92da7637:767-768`);
- the «↓» kept in the text Windows draws, with copying and UI Automation's value giving the value alone;
- «Not calculated» found in `BbsMasses` by its column, not by its place.

**Re-check:** the same three reviewers read round 3, each against its own findings. Every one accepts the decisions that touch its findings.
- **A:**
  - All 3 must are fixed.
  - Of the 12 should, 7 are fixed and 2 partly fixed; 2 are left for #1378's build, which A accepts, and 1 is withdrawn.
  - A found two new should, both now fixed:
    - a blank Pile count still takes a typed count (row 2);
    - the «↓» stays in the text Windows draws, so it asks you for no new owner-drawn exception (row 3, Q1 A).
  - The legend's spacing now shares the caption's one named gap (`4aee8770`).
- **B:**
  - 3 must are fixed. The fourth rested on a wrong premise: a refused value keeps Windows' mark beside its open editor under both Q3 options. That cost is gone from Q3 A.
  - The keyboard walk now says Space presses the ×.
  - The new row's × now says why it is off when pressed.
  - Without the focus, only the current cell's own selection hides (`127d0e31`).
  - #1486 is filed.
  - The contrast pictures use this PC's colours, not a contrast theme. The sheet gives Windows' four contrast themes, measured.
- **C:**
  - All 8 must and should are fixed.
  - C found one new should, now fixed: the two code checks behind Q3 A's costs turn the row header off again, and both pass (`4aee8770`).
  - Its optional points are in:
    - the citations are pinned to a commit;
    - «Not calculated» is listed as not drawn;
    - Q1 A says what a typed Pile count that differs does to the masses.
- **Confirmation:** each reviewer then read its own fixes once more. All are in, and none broke anything. A and C both found that row 3 and Q1 A gave the build's copying and UI Automation as the mock's: in the mock both still carry the «↓», and the description reads «[words pending #296]». Both now say what the build does. A confirmed the new words, and this last review found nothing.

Neither change after round 3 alters a picture: the 54 Clay light states, recaptured at `127d0e31`, match round 3's pixel for pixel.

## What the result pictures show

**The masses in the result pictures.** They are RebarX core's, as the BBS sheet prints them. With one pile, P3's Mass per pile (177.1 kg) and its Mass (177.0 kg) differ by 0.1 kg. That is #1449's open question, which #1378 part 2 puts to you (#1378 -7948605751). It is not part of this look.

## The questions for the owner

- **Q1. How should the grid tell typed, inherited and derived values apart?**
  - **A, recommended. Each kind in its own look, with a legend.** A typed value is upright, in the foreground colour (17.50:1 on Clay light). A derived value (From–to, a result) and a value the page fills (Cage's Type and No.) are italic, in the muted colour (10.34:1). An inherited value (Cover's blank, showing Settings' cover) is italic, in the tertiary colour (4.58:1), with a «↓» after it, and can still be typed over. No two kinds differ by colour alone: the italics or the «↓» set each pair apart. Pile count's blank shows the number of piles that name the type, in the derived look, because the core uses that count; a count you type feeds only check P-06, and the cell shows it upright, as today. If it differs from the counted one, the row keeps it while its masses use the counted one, and only P-06's warning on the cell says so. A legend line names the kinds the grids show. From and To become one column, «From–to (mm)», so each of Cage's three tables has one column fewer. Every look passes 4.5:1 in Clay and Mint, light and dark. Sources: your italics for values only the window holds (#508, #147 -7748984215) and for inherited ones (#147 -7750990055); today's italics for page-filled values (#1299 rule 3). The legend and the «↓» are the proposal's own. The «↓» is part of the cell's text, which Windows draws; the build makes copying the cell give the value alone.
  - **B. Concept v26's looks.** As A, but an inherited value is upright, in the tertiary colour, with the «↓» (`v26.html:151`), which alone then sets it apart from a typed value. It still differs from v26 in four details: From–to is right-aligned as a number column, where v26 starts it at the left; numbers have no thousands separator (#1395); the «↓» is at the text's size, not 10 px; and the legend's words are capitalised. v26's «typed N» badge, for a typed count that differs from the counted one, is not drawn. Source: concept v26.
  - **C. Today's look.** Derived, page-filled and inherited values are all italic, and every value is in the foreground colour (17.50:1 on Clay light). There is no legend and no «↓», and From and To stay two columns. Source: today's code (`TableEditor.cs@92da7637:494-521`).
- **Q2. Should the window's headers carry the units?**
  - **A, recommended. Yes, in the window only.** «Length (mm)», «From–to (mm)», «Mass (kg)», «Bar (mm)». Today the window shows no unit anywhere: the units sentence is written only to the sheet's description line (`RebarXTables.cs@92da7637:397-399`), while the window's tables hold metres (Piles' Easting) and millimetres (Cage's Length). Excel's headers stay words and the unit keeps its one source, `ColumnSpec.Unit`, as your answer 2 on #310 says (-7584260191), so no workbook column is renamed. A reverses your W-S7 answer, «no unit» in the window (#147 -7748702806). Sources: `ColumnSpec.Unit`, which RebarX fills for every column; concept v26's headers and mock A.
  - **B. No units, as today.** A header is the table's column name, as you chose at W-S7 (#147 -7748702806).
- **Q3. Should the grid keep its row header?**
  - **B, recommended. Today's row header.** It is 40 logical px wide, and holds the current row's ▸, the row's mark, and the new row's «*». A row's mark is its first finding from any of its cells, so a warning in a column scrolled out of view still shows at the row's start. The pointer selects rows on it. Sources: your W-S7 answers, which put the mark in the row header (#147 -7748702806, -7768873517); D16, native first.
  - **A. No row header.** The columns gain 40 logical px (60 px at 150 %), and the grid looks like Supabase's and the concept's. Each cost is drawn: the row's mark moves into its key cell, where a mark of the cell's own hides it; a mark in another cell no longer shows at the row's start; the pointer can no longer select a row, so selecting rows takes Shift+Space; and the new row is drawn by our code, whichever Q4 option. A reverses your W-S7 answer. Sources: Supabase's grid has no row numbers, but selects rows by a 65-px check-box column (`SelectColumn.tsx@86c813ec:25-29`); the Windows Community Toolkit's DataGrid hides its row headers by default.
- **Q4. How should the new row look?**
  - **B, recommended. Windows' own «*» in the row header.** The row stays blank, and has no × under either option: today's live × there is a fault (#1482). The «*» is Windows' own only with Q3 B's row header; with Q3 A, our code would draw a lone «*» in the row's first cell. Sources: your W-S7 row header (#147 -7768873517); D16, native first.
  - **A. «* New zone» across the blank row.** The words come from the page's Add button: «Add zone» gives «New zone», «Add pile type» gives «New pile type». They are in the tertiary colour (4.58:1 on Clay light), and go while a cell of the row is current. Our code draws them, so they need your approval as a new owner-drawn exception (profile §3). Sources: mock A; Supabase's placeholder colour (`input.tsx@86c813ec:14`).

## The reference sheet, round 3

**The reference sheet, round 3.** Stage 5's review corrected round 2's sheet; the review's result above says what changed. Each marker number is the row's number. The markers are drawn on six marked pictures (Clay light, both sizes): `marked-cage`, `marked-results-types`, `marked-cage-menu`, `marked-piles-marks`, `marked-schedule` and `marked-cage-list`. Rows 1–13 are stage 2's rows. Rows 14 and 15 are stage 3's two items. Rows 16–19 are round 2's two inputs, row 20 is the ruling of -7917094237 (a), and rows 21 and 22 are 1301c's (#1448), which main gained under the mock.

**Classes:**
- **S:** Supabase, pinned at `86c813ec`.
- **T:** native or translated (profile §3, D16).
- **R:** an owner ruling or a project rule.
- **Q:** a question for the owner, with its pictures.

A row says so where a point is the proposal's own, with no source that settles it. Every row not marked Q goes to the owner for review, not as a question.

**Paths.** The concept page is `v26.html`, in `docs/rebarx/pages/2026-12-16-piles-module-concept-v26/`. Mock A's `template.html` and `build.py` are in `docs/rebarx/pages/2026-12-21-data-entry/`. Neither governs anything (profile §2); each is cited only for what it draws.

| # | Element | Reference | Class | Marked on |
|---|---|---|---|---|
| 1 | **Typed values:** upright, in `foreground`. **Page-filled values** (Cage's Type and No.), which Excel's table holds and the page writes: read-only, in row 2's look, italic as they are today. Rule: **in a table you type into, upright means you typed it.** | W-S7 row 1. Today's italics for page-filled values (`TableEditor.cs@92da7637:503-504`) and #1299 rule 3, "derived look as today". Mock A draws the page-filled No. upright in its muted colour (`template.html:42`, `build.py:292`); that is not followed, since colour alone would then set it apart from a typed value, at 1.63 to 2.19:1 (WCAG 1.4.1). | T + Q1. The rule is the proposal's own. | cage: Length r0 (typed), No. r1 (page-filled) |
| 2 | **Derived values** (the window computes them: From–to, a blank Pile count, the results), and page-filled values: italic, in `muted-foreground`. They are read-only, except a blank Pile count, which still takes a count typed for check P-06 (row 3). Their headers stay upright. | The owner's italics for window-only values (#508, #147 -7748984215). The colour per concept v26 `.der` (`v26.html:151`) and mock A `.d` (`template.html:41`). | Q1 | cage: From–to r0; results-types: P1's blank Pile count |
| 3 | **A blank shows what it takes.** Cover's blank takes Settings' cover: an **inherited value**, italic, in `tertiary-foreground`, followed by a «↓»; it can still be typed over. Pile count's blank takes the number of Piles rows that name the type. Where Piles names the type, the core uses that count whatever is typed, and a typed count feeds only check P-06; a typed count that differs stays on the row while its masses use the counted one, and P-06's warning on the cell says so. Where Piles names none, the blank shows nothing and a typed count is the count. So the blank is a **derived value**, in row 2's look, with no «↓». | Italics per W-S7 (#147 -7750990055). The colour and the «↓» per v26 `.inh` (`v26.html:151`); v26 draws the count derived (`v26.html:493`). The count: `RebarXDerived.cs@7c4c036a:71-78`, `PileScheduleBuilder.cs@92da7637:229-246, 619-624`. Under A the «↓» is the proposal's own: without it, an inherited value and a derived one would differ by colour only, at 1.50 to 2.26:1 (WCAG 1.4.1). It is part of the cell's text, which Windows draws, so it is no owner-drawn exception (profile §3, D16). The build makes copying the cell and UI Automation's value give the value alone: in the mock both still carry the «↓» (`TableEditor.cs@127d0e31:555`). UI Automation's description says where a blank's value comes from (`ItalicDescription`, `TableEditor.cs@7c4c036a:986-995`), in words RebarX gets from #296: today it reads «[words pending #296]» (`RebarXDerived.cs@7c4c036a:70, 78`). | Q1 | results-types: P1's blank Cover |
| 4 | **The legend:** one line naming the kinds the shown grids hold, each word in its own look: «Typed», then «Inherited ↓» when an inherited value is shown (in `tertiary-foreground`, italic under Q1 A, upright under Q1 B), then «Derived» when a derived, page-filled or result value is shown. A page whose values are all typed has none. Native labels, which `TableView` owns and makes again at each read and fallback of the page's grids and when the theme or the DPI changes (`TableView.MakeLegend`, `LookLegend`). Cage shows «Typed · Derived», Pile types «Typed · Inherited ↓ · Derived»; Piles and Bar schedule show none. | The proposal's own. Concept v26 has a key (`v26.html:153, 485`); its order and its inherited and derived colours are kept. v26 draws «typed» in `--fg2` at 12 px and nothing in italics (`.key i{font-style:normal}`), and its words are lowercase, with no separators. Supabase is silent. | Q1 | cage; results-types |
| 5 | **From–to:** From and To become one derived column, «From–to (mm)». It shows «0–10000», right-aligned as a number column (row 9). | v26's column (`v26.html:318-319, 761`) and mock A (`build.py:285, 294`). v26 starts it at the left and writes «0–10,000»; the grid writes numbers with no grouping, as Length does, and #1395 asks about the separator for every mm value. | Q1 | cage: its header (5), its value (2) |
| 6 | **One platform place:** the value looks are defined once, and the grid, the record view, the legend and 1299c's type line take them from there. | 1299c's request; one feature in one place (review axis 6). The mock decides them in two places, and its record view takes the italics without the colour (`TableRecord.cs@92da7637:629-632`): the build (stage 7) must join them. | R | none (code) |
| 7 | **Marks win over the value looks:** role colours, the waiting fill, 1301c's off-list warning (row 22) and #870's findings. The italics and the «↓» stay as the cues that do not rest on colour. | The role colours are W-S7 answer 1 (#147 -7768873517). Which wins is the proposal's own; data entry 4 asked to keep `SetFinding`, `ClearFindings` and their first-finding rule (its hand-over, 2026-12-22). | R; the order is the proposal's own | piles-marks: Easting typed as text |
| 8 | **Units in the window's headers only**, «Length (mm)», from `ColumnSpec.Unit` (and a unit on `DerivedColumn`). Excel's headers stay words, so no workbook column is renamed. | The owner's answer 2 on #310 (-7584260191): Excel's headers are words, and the unit has one source, `ColumnSpec.Unit`. v26's headers; mock A `hdr()` (`build.py:277-278`). W-S7 closed the window's units as "no unit" (#147 -7748702806): A reverses that. | Q2 | cage: Length's header |
| 9 | **Number headers on the right**, over their right-aligned values. | `apps/design-system/registry/default/example/table-demo.tsx@86c813ec:76, 88` (`text-right` on Amount's head and cells); v26 `th.n` (`v26.html:75`). | S | cage: Count's header |
| 10 | **Selection:** Windows' `Highlight` while the grid holds the focus (W-S7 row 2). Without the focus, the current cell's own selection is hidden, except while the row menu is open. Any other selected cell, such as the rest of a Shift+arrow block, keeps Windows' `Highlight`, where Studio is silent (D16), and so do rows selected whole, as DataGridView draws them with or without the focus. Studio keeps `bg-200` there, which is Supabase's `card` (`compat.css@86c813ec:23`): 1.02 to 1.15:1 on the background in the four packs, under WCAG 1.4.11's 3:1, so it does not ship (Oxygen `decisions/0008`). Windows' own pair keeps a system value and passes. | `apps/studio/styles/grid.css@86c813ec:42-45` (a selected cell's ring is hidden without the focus) and `:190-192` (a selected row keeps `bg-200`); Windows' `HideSelection` default for TextBox, ListView and TreeView, which hides a whole selection without the focus, cited only as the precedent for hiding the current cell's. **Code check, passed:** the grid keeps the focus and shows its selection while the row menu is open. | S + T | cage-menu: the current cell; selected: a row selected whole (without the focus it looks the same) |
| 11 | **The row header, as today** (Q3 B): Windows' row header, 40 logical px wide. It holds the current row's ▸, the row's mark (its first finding, from any of its cells), and the new row's «*». The pointer selects rows on it; so does Shift+Space. | W-S7's confirmed design, the glyph in the row header (#147 -7748702806, -7768873517); D16, native first. Option A drops it: Supabase's grid has no row numbers, but selects rows by a frozen 65-px select column (`apps/studio/components/grid/components/grid/SelectColumn.tsx@86c813ec:25-29, 37, 50`), and the Windows Community Toolkit's DataGrid hides row headers by default (W-S7 row 15, #147 -7747853481). | Q3 | cage: P1 r1's row header; piles-marks: the key typed twice (A-01, r3); cage-menu: the row menu |
| 12 | **The «*» row, as today** (Q4 B): Windows' «*» in its row header, the row blank, with no × on it. Its × cell is off, with a reason, so UI Automation and the row menu no longer offer to delete it, and it shows the focus when current. | W-S7's row header (#147 -7768873517); D16. Option A, «* New zone» across the row, follows mock A (`build.py:301`) in Supabase's placeholder role (`packages/ui/src/components/shadcn/ui/input.tsx@86c813ec:14`). Our code draws it (`RowPostPaint`), which needs a new owner-drawn exception (profile §3). With Q3 A, both options are drawn by our code. | Q4 | cage: Longitudinal's «*» row |
| 13 | **Columns fill the grid's width.** No column is narrower than its header or its widest value. The × stays fixed. | Supabase Table `w-full` (`packages/ui/src/components/shadcn/ui/table.tsx@86c813ec:18`; `apps/design-system/content/docs/components/table.mdx@86c813ec:57`); the Data Grid demo's auto columns, with minimum widths, fill the grid (`apps/design-system/registry/default/example/data-grid-demo.tsx@86c813ec:24-73, 139-141`); DataGridView Fill mode. | S + T | cage: Bar's header, the last column |
| 14 | **Grid lines between rows and between columns, as today.** Shown here, not asked: the candidate with row lines only is drawn as `lines-rows-cage`. | W-S7 row 1, confirmed by the owner at W-S7 stage 6, on Studio's grid (`apps/studio/styles/grid.css@86c813ec:13-16`). Studio's grid is Supabase's own grid for typing into a table. Supabase's Table, v26 and mock A draw row lines only. The Table is Supabase's static table, and the concept pages govern nothing (profile §2). #1291's questions did not ask about lines, so mock A departs from W-S7 here rather than replacing it, as with the × (-7917094237 (a)). | R + S | cage: row 0's cells |
| 15 | **The header, as today:** a light pack keeps Windows' themed header; a dark pack draws it flat in `secondary`, with an `input` edge under it. Shown here, not asked: the candidate, a light header drawn flat, is drawn as `header-flat-cage`, and would need a new owner-drawn exception (profile §3), since W-S7 item 29 covers dark headers only. | D16, the owner's native-first rule: Windows draws a native control's parts (profile §3). W-S7 item 29 for dark, since Windows' themed headers are light only. Supabase's Table gives the header a `bg-200` fill and `foreground-lighter` text (`table.tsx@86c813ec:31, 72`); D16 keeps the light header native instead. | T + R | cage: the header row |
| 16 | **Result columns** (#1378), read-only, in the derived look: italic, in `muted-foreground`, right-aligned, with the unit in the header: «Mass per pile (kg)», «Mass (kg)». The values are RebarX core's (`BbsMasses.ByType`); a type the core leaves out shows the core's «Not calculated». | The owner's answers on #1378 (-7945365417): Q2, "Mass per pile" and "Mass", in kg. Rows 2, 8 and 9. When they update, and one schedule per change, belong to #1378's build (-7950263903). | R; the look follows Q1 and Q2 | results-types: Mass per pile's header and P1's value |
| 17 | **The type's checks** in words, «3 warnings», in the derived look; a type with no issues stays empty. | The owner's answer to #1378's Q3 (-7945365417), "Counts in words". | R; the look follows Q1 | results-types: P2's «3 warnings» |
| 18 | **A results table** (Bar schedule): no ×, no «*» row, no typing, through `SetReadOnly` with its reason. Values upright, in `foreground`, with no legend, since the table holds one kind only. Tab keeps Windows' cell-by-cell path, and Ctrl+Tab leaves (#1401). | #1423 (from #1416's gate), and its optional 1: typing in the Bar schedule is written nowhere. One look for one kind is the proposal's own; Supabase's demo draws its key and its amount in `foreground` and its other columns lighter (`table-demo.tsx@86c813ec:82-88`). | R + the proposal's own, drawn beside today's | schedule: the whole grid |
| 19 | **Bar schedule's units** come from the sheet's own line: «Length (mm)», «A (mm)», «B (mm)», «Mass (kg)». C has no unit: it holds the turns of shape 77, and is blank for shapes 00 and 75. | `RebarXBbs.Units`: "Lengths and dimensions in mm; masses in kg. For shape 77, A is the outside diameter, B the pitch and C the turns." The shapes: `Results.cs`, `BarShapes.Code`. Row 8. | follows Q2 | schedule: Length's header and C's |
| 20 | **The × after the key columns, frozen.** No change. | The owner's answer 2 on W-S7 (#147 -7768873517), `DeletePlace.AfterKey`; this record, -7917094237 (a). | R | cage: P1 r0's × |
| 21 | **A list column** (1301c): Piles' Type and Cap, and each zone table's Bar, are Windows drop-downs. The arrow shows on the current cell only, and F4 or Alt+Down opens the list. Under Q2 A the header carries the unit, «Bar (mm)», right-aligned over its numbers. | #1448 (1301c, merged as b7373000): `SetList` and `ChoiceColumn`, Windows' combo box cell (`DataGridViewComboBoxColumn`, `DisplayStyleForCurrentCellOnly`). | T | cage-list: Bar's current cell |
| 22 | **An off-list value** keeps its text and takes an ordinary cell warning; the row header shows it as the row's first finding. Its mark is Windows' cell error glyph, as every mark's is; its words start «Warning:». | #1448 (1301c): `MarkOffList`; row 7. The glyph: #147 rows 19 and 21 (`Cell.ErrorText`, Windows' one glyph). The words: `TableEditorParts.cs@92da7637:39`. | R | cage-list: a Bar of 17 |

**The keyboard walk.** Today's keys, which the proposal keeps. #1401 built Tab; the rest is Windows' grid, with the keys `TableEditor.Input.cs` adds.

| Cell | Tab and Shift+Tab | The arrows | A typed key | Other keys |
|---|---|---|---|---|
| A cell you type into: typed, or a blank that inherits or counts | Stop here | Stop here | Starts editing with the key | F2 edits; Enter commits and moves down; Delete or Ctrl+0 clears |
| A list cell (row 21) | Stop here | Stop here | Starts its drop-down editor | F4 or Alt+Down opens the list |
| A read-only cell: page-filled or derived | Pass over it | Stop here | Nothing: Windows' grid ignores it, and the cell's look says why | Enter moves down |
| The × | Pass over it | Stop here | Nothing | Space presses it: Excel is asked to delete the row, or the × says why it is off |
| A results table's cell (row 18) | Every cell, then Ctrl+Tab leaves | Stop here | Nothing | Enter moves down |
| Any row of a table with a key | — | — | — | Shift+Space selects it, and Delete then asks Excel to delete it; the Apps key or Shift+F10 opens the row menu |

**Contrast:**
- Every value look passes 4.5:1 in Clay and Mint, light and dark (stage 2's table). Under the contrast theme, inherited values and the «*» words take `GrayText`; typed, page-filled and derived values take `WindowText`.
- No two kinds differ by colour alone. Typed against page-filled or derived: the italics (1.63 to 2.19:1 by colour). Derived against inherited: the «↓» (1.50 to 2.26:1 by colour).
- Result columns and Checks use the derived colour, so the same numbers hold.
- Windows' `Highlight` against `HighlightText` measures 4.4988:1, 0.0012 under 4.5:1. It is Windows' own pair, which W-S7 row 2 keeps.
- The contrast pictures take the contrast theme's path, with this PC's own system colours: no contrast theme was on. Read from Windows' four contrast themes (`C:\Windows\Resources\Ease of Access Themes`), `GrayText` on `Window` measures 5.32 to 8.63:1, `Highlight` on `Window` 6.80 to 11.81:1, and `HighlightText` on `Highlight` 7.00 to 7.96:1. `GrayText` against `WindowText` is only 1.92 to 2.43:1, so under the contrast theme too the «↓», and under Q1 A the italics, set inherited values apart from typed ones, not their colours.
- A row selected whole keeps `Highlight` with or without the focus: 3.37 to 4.42:1 against the four packs' backgrounds, over the 3:1 a state needs (WCAG 1.4.11). Studio's `bg-200`, Supabase's `card`, would measure 1.02 to 1.15:1.

**Not drawn:**
- Row 6, which is code.
- «Not calculated» (row 16): the core leaves out no type of the fixture, so no picture shows it.
- The contrast theme's marks under Q3 A: they are drawn under B only (`contrast-1377-rec-piles-marks`). Under A they are the same Windows glyph, in the key cell.
- A row's own warning from the core: none reaches a row today (`RebarXFindings.cs@92da7637:83-86`), and #870 part 4 brings them. `piles-marks` draws the platform's own row problem, a key typed twice.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
