**#1438's design study (mbi-design), stage 5: the review's result and the questions for the owner** (data entry 8, 2026-12-23), on `claude/1438-issues-tab` at 68bc3920 (PR #1599, draft).

## The questions

- **Q1. How does a row show what was found?** Rows 6, 6a and 8 are this question: the title in full, then the Detail and the place line. Concept v26's table is option C, and the question takes in the concept checklist's IS-13, IS-17, IS-18 and IS-22 (#1644). IS-17 is a miss in A and B: v26's rule cell has the id in bold over the kind's word, with no coloured sign (v26.html:695), where A and B draw the kind's sign, its shape and colour, and the id inside the title at the title's weight. Their claim is shape and colour together (WCAG 1.4.1). C draws v26's cell.
  - **A, recommended. Full rows.** The full title, then the Detail and the place line, each wrapped (list). Its reason: every row shows in full what was found and where, at the smallest size, with nothing behind a press (axis 8: nothing that identifies a row is cut at the smallest size).
    - At 600 × 400 the pane shows 2 rows and part of a third, where B shows 4 rows and part of a fifth (list and q1b).
    - Each row's words are measured to find its height. At 1,007 rows the open's fill takes 11.4 to 34.0 ms and measures no row, as the grid has no window yet. Its first slice runs as a task of its own before the first paint, and measures from the first row for up to 30 ms, so the rows on screen show at their heights. The rest come on the grid's timer, 29 to 53 slices in all; the longest took 51.0 ms, on a test machine shared with other sessions. A process's first open, as the product's first open is, is slower: its fill takes 22.9 to 32.0 ms, and its longest slice 34.1 to 46.8 ms. A new width measures them again (Measured).
    - Your note 6 asks each row for five parts (v26.html:919): the rule's number as in the code, what it found, what the rule checks, its effect if it stands, and its source. A's rows give what was found and where, in full. The rule's number shows only where the core's title begins with it (Q4 A). What the rule checks waits for words the checks don't have (#1289 -7973712664). The effect is D8, and the source D9.
    - Once #1595 lands, one K-04 row may be taller than the list at 600 × 400, and its end can't be scrolled to (#1663).
    - It departs from Supabase's row in rows 4b, 4c, 6, 6a and 8.
  - **B. Supabase's cut rows.** One line a row, with a badge on Error rows and a detail view opened from a row (q1b, q1b-detail). Nothing is measured.
    - A title or a place longer than the line shows in full only in the detail.
    - The detail repeats the title under Issue. Supabase's header is the rule's title, its Issue the instance's words, and its Description the rule's (`LintDetail.tsx@86c813ec:63-70`; `AdvisorPanel.utils.ts@86c813ec:110-139`). RebarX's checks have no rule-level title or description.
    - The badges and the Entity chip are drawn, so choosing B approves drawn exceptions.
    - At 600 × 400 the detail scrolls to reach Description and Go to cell (q1b-detail).
    - The mock draws the back and close as pictures. The build would make them buttons: Escape closes the detail, and the focus goes back to the row. That is not drawn.
  - **C. Concept v26's table,** drawn as v26 draws it (`.ct`, v26.html:140-141, 695): the rule's id in bold over its kind; "What it found · what the rule checks", the row's mark and the finding over its Detail in small words; "If it stands"; Source; and a "Go to …" button on each row at v26's small size (`.btn.sm`, :42). No cell wraps (:73), the headers are in Semibold on a band (:74, 141), and no line runs under the last row (:73) (q1c, q1c-wide).
    - No cell wraps, so the table is wider than the pane, and it scrolls sideways, as v26's pane does (:57). At 1100 × 640 it is 2,399 device px wide in the pane's 479, and 2,399 in the widened pane's 1,169 (the gallery's log, at 150 %; q1c, q1c-wide).
    - The band takes the skeleton's colour, the nearest the window holds to v26's --side: #efeeea where v26 has #f3f1ea in Clay light (#1644's G3). The headers take the muted colour, #3d3d3a, where v26 has --fg2, #5e5d59: the window holds no colour for it (#1644's G1).
    - The small line is the finding's Detail. The checks have no words for what a rule checks (#1289 -7973712664).
    - Source holds v26's source where v26 gives one, as D9 A would (D9).
    - Where the core's title begins with its rule and kind (Q4 A), they are said twice: "Z-02" and "Error" in the Rule column, and again in the finding.
    - Its buttons are v26's (D10). It leaves out v26's Accept, as RebarX's checks carry no fixes (IS-22).
  - B and C need rule-level words, which #296's paused plan would write.
- **Q2. Does the Issues tab show a count?** The tab strip is the window's (ruling 3, #1289 -7970104138), and Clay takes the window's values from Claude, with Fluent for what Claude lacks (Oxygen 0034). The UI lane's shell read put the four looks side by side (#1599 -7976526504, part 1). Every look but A is drawn by the window on the strip's native button, so choosing B, C or D approves a drawn exception (profile §3) and an Oxygen gap row for a count on a pane tab, a role Oxygen gives B1b and the status line only (oxygen#5 -7507608871). The pictures are on today's strip. #1431 redraws the strip's fonts first, and the looks are drawn again after it lands.
  - **A, recommended. No count: Claude's tabs.** The tab shows its name alone, as Claude's tabs show an icon and a name (oxygen#5 -7492881276) (q2a). Its reason: Oxygen 0034 takes a value Claude gives as it is, and the status line already counts the issues in words and opens the tab (row 30).
    - Its cost: the count is not beside the tab, and concept v26's red pill is not matched. The status line's count stays in view whichever tab is open.
    - It needs no drawn exception and no gap row.
  - **B. The sidebar's sign.** B1b's approved sign (#1027; profile §3), after the tab's name: the count in 12 px Segoe UI Semibold, no fill (list).
    - The owner approved the sign for a sidebar row's end. On the tab it goes beyond that approval.
    - A four-digit count widens its box past B1b's 24 px, to "1,004"'s own width (thousand).
  - **C. Fluent's filled InfoBadge, in red as v26's pill.** WinUI's InfoBadge with its value, in its Critical style: 16 px high, the count in 11 px, 4 px either side, rounded to half its height, at least as wide as it is high (`InfoBadge_themeresources.xaml@1e1fac1a:9-15`, `:137-140`; `InfoBadge.cpp:32-34`, `:90`) (q2c).
    - Its words are white on #C42B1C in light, 5.66:1, and black on #FF99A4 in dark, 10.34:1 (`Common_themeresources_any.xaml@1e1fac1a:12, 81, 222, 291`).
    - Concept v26's own pill puts white on its dark red at 2.39:1 in Clay and 2.36:1 in Mint, under 4.5:1 (v26.html:118).
  - **D. Supabase's count in words.** Under the name, as Supabase's lint tabs show theirs (`LintPageTabs.tsx@86c813ec:42-49`) (q2d). On the open tab its words measure 4.16:1 in Clay light, under 4.5:1.
    - At 600 × 400 it pushes Drawing into the » overflow.
    - In a contrast theme D's mock draws its own title in the hover foreground on the open tab, so it escapes #1564's fault.
- **Q3. What do the counts count?** The status line counts the issues in words and opens the tab (row 30), and the tab counts them too if Q2 keeps a count. The same answer applies to the Checks column on Pile types (#1378 part 2, PR #1607), which counts Errors and Warnings as built: one answer, two places. The review's pin on the tab calls its number the error count (IS-05, #1644 -7973468663); v26's number counts the warnings too.
  - **A, recommended. Errors and Warnings.** (list). This is the proposal's own. Its reason: these are the kinds that ask the engineer to act. An Error stops the outputs it feeds; a Warning is reported, and the outputs are still made (the product's own kinds, as concept v26's words put them). Info asks nothing.
    - Its cost: on the samples the counts take 3 of the list's 6 rows; the 3 Info rows are listed and not counted.
  - **B. All three kinds.** As Supabase's lint page counts errors, warnings and suggestions (`LintPageTabs.tsx@86c813ec:20-48`), called "info" as the rows call it (q3b).
    - The tab's number then counts rows that ask nothing.
    - Its longest status, "1 error · 2 warnings · 3 info", cuts Calculate's start at 600 × 400 (#1576).
  - **C. Errors only.** As Supabase's entry point marks only ERROR lints and critical signals (`AdvisorButton.tsx@86c813ec:33-37, 78-90`) (q3c).
    - A workbook with only Warnings shows no count on the tab where Q2 keeps one, and the status's tone is neutral (q3c-stock: 0 errors and 2 warnings).
    - Warnings are then said only in the status's words and in the list.
- **Q4. Whose words do the titles use?**
  - **A, recommended. The checks' words as they are.** Until #296's word plan resumes (#296 -7689945061). The rows show the core's raw item words, with field names and raw data.
    - Examples: "problem cage, cutOff -2.5, toe -14.5, ... bottomCover 75) and 3 more cells", "length2 14100.000000000002", and "field PileCount, value empty, min 0, max 100000, whole true" (list, native, q1c, counts).
    - The raw double is #1508, a fix that doesn't wait for Q4.
  - **B. Words written for the window now.** Rule by rule. q4b shows three of them: Z-02, P-05 and P-07.
    - B reopens the word plan the owner paused. RebarX alone has 24 rules to word: C-01 to C-04, F-01, K-01 to K-03, P-01 to P-07, S-01, V-01 to V-05, and Z-01 to Z-03.
    - K-04 to K-06 have their words (#1447). Every later module adds its own.
- **Q5. Who draws the rows?**
  - **A, recommended. The window, inside the native grid.** (list). The exception goes beyond B1b's: B1b's drawing, plus four keys (Enter, Space, Home and End) and the cell's accessible object (its name, description and action).
    - Its costs: the window owns the rows' painting and measuring, the ring, and the contrast rule (Ink).
    - Its benefits: one look with the window's banners, a hover, and the ring on the current row whenever the list has the focus (row 27).
    - On a hovered row, a mark keeps its colour where it still reads on the hover fill: 4.5:1 for words, 3:1 for the signs and the ring. Elsewhere it takes the hovered title's colour, and in a contrast theme it always does. The lines under the title take the muted colour where their own falls short and the muted reads: in Clay light, 9.39:1 on the fill, where their own reads 4.16:1 (row 5b; hover).
    - At 1,007 rows its fill takes 11.4 to 34.0 ms and measures no row. The rows are measured in slices (Q1 A).
  - **B. The grid's own drawing.** One colour per cell, at row 4's spacing of 12 by 16 (native, native-focused). The grid hands the selected row's sign and chevron over as A's Ink draws them (`CellFormatting`), with no drawing of ours.
    - The same four keys and the same accessible object are replaced as in A.
    - There is no hover, and the words are one colour per cell.
    - The focused row shows its focus only once Windows shows focus cues, after Tab or Alt. Then the grid draws its dotted rectangle on the current cell, here the sign's: 44.7 of the row's 302 px (native-focused; q5-crop, Z-02 in both halves). After a click on the words, a key press would put the rectangle around the words' cell. That case isn't captured.
    - Before the cues show, only the selection's fill marks the row, at 1.09 to 1.18:1 on the page. So B doesn't meet the owner's ring rule.
    - The grid sizes every row itself: at 1,007 rows its fill takes 1,230.6 to 4,556.2 ms in one task, across all of this round's runs (thousand-native). That is a freeze the review profile doesn't allow (`mbi-review-profile.md:73-86`). So B would have to measure its rows itself, a tick at a time, as A does.
  - The kept selection, which shows the current row with or without the focus, is the mock's choice in B; A could draw it too.
- **Q6. What shows while the checks run?**
  - **A, recommended. The window's skeleton, as a page shows it.** The pages' own skeleton (PageArea's Skeleton): six bars 16 px high and 8 apart, in the skeleton colour, rounded 6, from the page's padding, 16 under a note (checking). Its reason: the coordinator's ruling 6 (#1644 -7973764542) gives the list the window's shared skeleton, and the owner approved it for a page (W-S5, #181 -7741202976; profile §3).
    - It pulses as Supabase's `animate-pulse` does, and stands still while Windows' "Animation effects" is off (`skeleton.tsx@86c813ec:4`; #903 point 6).
    - Its cost: the owner's approval covers pages and the editable grid. The side pane's tabs join that list at the build (profile §3).
    - Its cost: the bars say only that something loads. The status line's "Checking for issues…" says what.
  - **B. Windows' own progress bar.** In its marquee style, a band that moves while the checks run (q6b, every pack). Its height is the control's own: 23 px at 100 %.
    - Windows draws it in its own colours in every pack (q6b in Clay dark, Mint dark and the contrast stand-in).
    - It is a second loading look beside the pages' skeleton.
  - **C. Supabase's Advisor panel's three bars.** Three bars 24 px high and 8 apart, full, 3/4 and 1/2 wide, 16 px in from the edges (`ShimmeringLoader/index.tsx@86c813ec:16`, `:32-38`; `AdvisorPanelBody.tsx@86c813ec:65-71`), in the pages' colour and pulse (q6c).
    - Supabase's Advisor bars shimmer: each bar is the border colour, 1.35:1 on Clay light's background, and a lighter band, the muted colour of C's bars (1.10:1), crosses each point once a second. Their corners are 4 px (q6-supabase).
    - It is a third skeleton beside the two #941 already plans one home for.

## Concept v26's differences

The concept check (#1644) put the tab, its count, the status count that opens it and the list side by side with concept v26 (state 3, -7973731594). One difference is matched in the build: the empty words are v26's "No issues.". The status item takes the Success tone when nothing is found, and the window draws that tone as its words alone, so v26's good dot is not matched: whether the window draws v26's green is D11. Round 8 matches three more, from the UI lane's read: no line under the last row, the second lines in v26's --fg3, and v26's ellipsis. Q1 and Q2 take in three more: v26's table is Q1 C, v26's type and spacing come with Q1's form, and v26's red pill is Q2 C, in Fluent's InfoBadge.

These five are yours to judge the same way. In D3 and D10, #1599's way comes first, as the check holds it better, and v26's way is the other option. In D8 and D9, v26's way comes first, because your note 6 asks for it on each row (v26.html:919). In D11, Fluent's green comes first, because Oxygen 0034 takes from Fluent what Claude lacks.

- **D3. How does the status line count the issues?**
  - **A, recommended. #1599: the same counts as the tab.** The status item's tone sign, then "1 error · 2 warnings": the same counts as the tab, a count of none left out (`Counts`, row 30). Its reason: it agrees with the tab and names both kinds.
    - The sign in place of v26's dot is the window's status line (E2), the shell.
    - At none it says "No errors or warnings", with the Success tone. Whether a mark goes before it is D11 (empty).
    - With Warnings alone its sign is the Warning tone's, amber, and it says "2 warnings" (warnings). v26's dot is the bad colour for any finding, and says "2 error" (v26.html:362; IS-35).
  - **B. v26: a dot, then the errors alone.** A dot in the bad colour, then "N error"; at none, a dot in the good colour, then "No errors" (v26.html:362). It counts the checks alone, so it says "1 error" while its tab says 7.
- **D11. Does the window draw concept v26's green?** v26 draws "No errors" after a green dot (`.dot`, v26.html:59, 362), and 13 more results in green (#1644 -7977237095). Clay has no success role (Oxygen 0036), and the status line draws its Success tone as words alone (StatusLine.KindOf). One answer covers every green mark: the status line's at none (IS-35, LK-35, FR-X20) and the 13 results (PT-18, PT-31, PT-C15, PT-X19, CG-45, CG-C54, CG-X15, LK-26, LK-33, LK-40, LK-41, FR-X26 and FR-X27). Mint takes its values from Supabase (Oxygen 0034); the question is Clay's.
  - **A, recommended. Fluent's success colour.** Clay gets a success role from Fluent, with an Oxygen gap row: #0F7B0F in light and #6CCB5F in dark (`Common_themeresources_any.xaml@1e1fac1a:289, 79`). The status line at none shows a check sign in it before "No errors or warnings" (d11a). Its reason: Oxygen 0034 takes what Claude lacks from Fluent, and v26 draws the mark.
    - The sign measures 5.16:1 on Clay light's background and 7.47:1 on Clay dark's, over the 3:1 a sign needs.
    - Its cost: a new role in Clay, and #1683 draws it in the status line.
  - **B. v26's own green.** Clay gets a success role from the concept, with an Oxygen gap row: #2f7d4f in light and #7fcf9b in dark (`--good`, v26.html:30) (d11b).
    - The sign measures 4.78:1 and 8.16:1.
    - Its cost: a value from the concept, which is no source Oxygen names (Oxygen 0034).
  - **C. Clay's info colour.** No new role: the marks take a tone Clay holds, as Oxygen 0036 gives info to a row waiting to be added (d11c).
    - The sign measures 5.48:1 and 6.29:1.
    - Its cost: "No errors or warnings" carries the sign the list gives an Info row.
  - **D. No mark.** The words alone, as the status line draws Success today (empty).
    - Its cost: nothing marks the good result but its words, and v26's dot is not matched.
- **D8. Does each row say what happens if the issue stands?** Your note 6 asks each row for it: «وأثرها إن بقيت (Error يوقف المخرجات التي يغذيها، وWarning يُبلَّغ وتُصنع المخرجات)» (v26.html:919).
  - **A, recommended. v26: the phrase on every row.** A line under the place, one phrase per kind: "Stops the outputs it feeds", "Reported; the outputs are still made" and "For information" (`SEV`, v26.html:663). It is in the text's colour, as v26's cells are (`.win`, :32) (d8-line). Its reason: note 6 asks for it on each row.
    - v26's phrase alone: it names no outputs. The core names an Error's outputs in code names, such as LongitudinalBars/P4, which the engineer doesn't read.
    - An Error whose value feeds only a check blocks nothing, and the check is not made (`Issues.cs:122-125`): the minimum clear spacing typed out of its range is one. Its line says "Stops no output", the session's own words, where v26 has none (d8-none).
    - Its cost: a line on every row. At 600 × 400 the pane shows two rows, where the list shows two and part of a third (d8-line, list).
    - The build has no phrase today. A adds it at stage 7.
  - **B. The phrase in a tooltip on the sign, and in the row's spoken description.** The same words, not on the row (d8-tip). Its reason: the phrase repeats for every row of a kind, and each line costs a row at 600 × 400.
    - Its cost: the tooltip opens only under the pointer, so the phrase isn't on the row, where note 6 asks for it.
    - The build has neither today. B adds both at stage 7.
- **D9. Does the list say where each rule comes from?** Your note 6 asks each row for its source: «ومصدرها» (v26.html:919).
  - **A, recommended. v26: a source for each rule.** v26 gives "Issues.cs" for 11 of its 19 rules, and issue links for the other 8, one of them with ACI 318-19's clauses (`RULES`, v26.html:663; the column, :695). On each row, a line after D8 A's: "Source:", then the rule's source (d9-source). In Q1 C, its Source column (q1c). Its reason: note 6 asks for it.
    - The tables' own rows, such as a blank key, come from no rule, so they show none.
    - Its cost: the checks carry no source today. The sources would go in the core beside each rule's id, written by the rules' lane (#1289 -7973712664): v26's for the 19 rules v26 has, and one for each of the 8 it lacks: C-01 to C-04, K-04 to K-06 and Z-03.
  - **B. #1599: no source.** Its reason: a code file's name is nothing the engineer acts on.
- **D10. How does a row take you to its cell?**
  - **A, recommended. #1599: the whole row is the press.** Its place line names where it goes, and a chevron marks it, as Supabase's rows. Its reason: one large target per row, and v26's button column is behind the scroll at the pane's width.
  - **B. v26: a button on each row.** A button naming where it goes, "Go to spiral zones" or "Go to the zone" (v26.html:292-293, 695), in the last column.
    - v26's Accept button is not drawn either way: it has no handler, and RebarX's split has no command for it, so drawing it would break the profile's rule against a control without its capability (IS-22).

## The reference sheet as it stands

**Classes:**
- **S:** Supabase, pinned at `86c813ec`.
- **T:** native (profile §3).
- **R:** an owner ruling, a decision already on record, or a project rule.
- **G:** the design system is silent, and a source the skill allows for gaps answers it.
- **Q:** a question for the owner, with its pictures.

Every row not marked Q goes to the owner for review, not as a question.

**The reference sheet.** Each row's latest version across the nine sheets on #1438.

| # | Element | Reference | Class |
|---|---|---|---|
| 1 | **The Issues tab** in D1, after Drawing. | D1 is a native `ToolStrip` (W-S6 part 4, #900). Its place is the owner's choice, «Issues tab, side pane (Recommended)» (#870 -7918982260), and concept v26 puts Issues after Drawing. | T (the strip), owner (its place) |
| 2 | **The tab's count**: the errors and the warnings after "Issues", in the sidebar's count sign. It has none before the first run, and none at 0. Its box is as wide as the count, 24 px at least. The tab's spoken name says what it counts: "Issues, 1 error, 2 warnings". | The sidebar's approved sign (B1b, `PageTree.cs:31-36`, #1027). Each look on the strip is a new exception the owner approves (profile §3). Supabase writes its counts as words (`LintPageTabs.tsx@86c813ec:24-53`). The concept draws a red pill (`v26.html:118`). | Q (Q2, Q3) |
| 3 | **The pane's header** (D2): the open tab's name and its menu, unchanged. | W-S6 part 4 (#900) | the window's |
| 4 | **A row**: the sign 16 px, 12 px from the words, padding 12 by 16, the words 12 px, 8 px before the chevron, the chevron 16 px in foreground-lighter, and a line under each row but the last. On hover: the hover fill, and the title in the hover foreground. | `AdvisorPanelBody.tsx@86c813ec:113-157`; `Button.tsx@86c813ec:73-79, 192`. Supabase draws the line under every row (`border-b`, `AdvisorPanelBody.tsx@86c813ec:114`). Concept v26 draws none under its last row (`v26.html:73`), and v26 is the content's floor (#1644). | S; v26 (no line under the last row) |
| 4a | **The rows are drawn by the window inside a native grid**: `DataGridView`, one column, the cell's `Paint`. The grid keeps selection, scrolling and focus. The build replaces Enter, Space, Home and End, and each cell's accessible object. Q5 B would need both too. | Profile §3 (native base; the owner approves an exception, as B1b's rows on `TreeView` OwnerDrawAll, #1027) | Q5 |
| 4b | **No badge on an Error row.** Supabase badges its critical rows (`AdvisorPanelBody.tsx@86c813ec:142-148`). Here the sign already tells the kind, and the row's spoken name starts with it. At 600 px a badge would take about 50 px from words that must show in full. | The proposal's own (round 2, A12) | own |
| 4c | **The sign on the title's first line**, not centred. | Supabase's Alert puts its icon on the first line, at left-4 top-4 in a p-4 box (`alert.tsx@86c813ec:9-11`) | S |
| 5a | **The sign's shapes and colours**: the kind's own shape (circle-x, triangle-alert, info) in the window's banner colours (`PageArea.Icon(kind)`). Supabase's row sign is the area's icon, tinted by severity, with Info in foreground-light (`AdvisorPanelBody.tsx@86c813ec:99-100, 125-129`; `AdvisorPanel.utils.ts@86c813ec:153-163`). Here one kind has one shape and colour across the window's banners and rows. The table's own glyph draws every kind in red: #1540. | The proposal's own | own |
| 5b | **The Ink rule**: on a hovered row a mark keeps its colour only where it still reads on the hover fill (4.5:1 for words, 3:1 for signs and the ring). Elsewhere, and in a contrast theme always, it takes the hovered title's colour. The lines under the title take the muted colour where their own falls short and the muted reads. | WCAG 2.2 1.4.3, 1.4.11 and 1.4.1. The muted step keeps the title's and the lines' two levels, as v26's rows have at rest. | G, once its gap row lands in stage 7; own (the muted step) |
| 6 | **The title in full**, wrapping, 12 px, in the foreground colour. | Supabase cuts it to one line (`AdvisorPanelBody.tsx@86c813ec:131`), because its row opens a detail view. Here a row goes to its cell, so the list is the only place the words can be read. | Q (Q1) |
| 6a | **The Detail**, under the title, wrapping, 12 px, in v26's --fg3 (`InactiveForeground`). On a hovered row it keeps that colour where it holds 4.5:1 on the hover fill, and else takes the hover foreground (row 5b). A contrast theme gives it WindowText. | Supabase shows the detail only in its detail view, through `LintDetail` (`AdvisorDetail.tsx@86c813ec:23-29`). The window has no detail view. The colour is v26's small words (`.ct small`, `v26.html:141`), and v26 is the content's floor (#1644). GrayText, a contrast theme's nearest colour, is Windows' colour for disabled text. | Q (Q1); v26 (the colour) |
| 8 | **The place line**, "Pile types · P4 · Spiral zones": the table, the row's key and the column, 12 px, wrapping, in the Detail's colour (row 6a). | Supabase's metadata line is the nearest: 12 px (`text-xs`, `AdvisorPanelBody.tsx@86c813ec:133`), cut to one line (`:135`). Its words are the module's: the core names a subject, not a sentence. IS-19 asks for «sheet, row, column: …» (#1644). The line gives the same three parts, with the table where IS-19 has the sheet. | S (the size); Q (Q1: the wrapping); v26 (the colour); own (the words) |
| 9 | **The order**: Errors, then Warnings, then Info; ties by title (row 23). | `AdvisorPanel.utils.ts@86c813ec:91-101` | S |
| 10 | **No filter.** Supabase's panel filters by kind and by area. Here the list is one place and its rows are told apart by their sign. A filter is worth its cost only at a length that `many` (304) and `counts` (50) begin to show. It is left for the owner to ask for. | The proposal's own (round 2, B9 (c)); `AdvisorFilters.tsx@86c813ec` | own |
| 11 | **The empty state**: "No issues.", centred, in the window's empty state, with no icon and no second line. | The words are concept v26's (`v26.html:698`), which ruling 6 (#1644 -7973764542) puts in the window's empty state. Supabase's empty Advisor panel has three parts (`EmptyAdvisor.tsx@86c813ec`):<br>- an icon, TextSearch (`:45`);<br>- the heading "No issues detected" (`:24`, `:47`);<br>- a second line, "Congrats! There are no issues detected" (`:39`, `:48`).<br>The icon and the second line go, as v26 shows the words alone, in plain type with no tone (IS-27). v26 is the content's floor (#1644). | v26 (the words; #1644), the window's (the state). It departs from S: no icon and no second line. |
| 12 | **Before the first run**: the pages' own skeleton, six bars named "Checking for issues". The status item says "Checking for issues…". The bars start 16 px under a note, as a page's do. | The window's part (`PageArea`'s Skeleton; ruling 6, #1644 -7973764542). The words follow the writing guide: say what's happening (`copywriting.mdx@86c813ec:174-184`). The ellipsis is v26's ("Copy zones from…", `v26.html:501`). | the window's (the bars); own (the words, to the writing guide's rules: S); v26 (the ellipsis); Q6 (the look) |
| 13 | **The checks failed**: a StopsWork banner at the top of the list, with Check again: "RebarX's checks failed, so this lists only what reading the tables found." With nothing listed: "RebarX's checks failed. Reading the tables found nothing wrong." The status item says "Issue checks failed". | Supabase shows an error there, not an empty list (`AdvisorPanelBody.tsx@86c813ec:73-83`). | S (an error shown), own (its words, its banner and Check again) |
| 14 | **Choosing a row**: the page opens, the cell is selected, and the focus goes to the table, through one route, `TableView.GoTo`. Only the content's `ShowPage` gives a widened pane's place back. The status announcement is #1439's (-7961001061). | The proposal's own: one route moves the cursor (-7955662418, route -7962161797) | own |
| 15 | **The tab's spoken name** (`SideTab.CountWords`): "Issues, 1 error, 2 warnings"; a count of none left out, as in "Issues, 2 warnings"; when the checks failed, the failure first: "Issues, checks failed, 1 error listed", or "Issues, checks failed" with nothing listed. | WCAG 2.2 4.1.2 | G, once its gap row lands in stage 7 |
| 16 | **The count's words**: "1 error · 2 warnings". A count of none is left out ("2 warnings"). When both are none, the tab shows no count, and the status item says "No errors or warnings" in the Success tone. The window draws that tone as its words alone, with no mark (#1683). | `Counts` (row 30). The status item's own words at none (`RebarXIssuesTab.cs:47`) and its tone (`:277-279`). `StatusLine.KindOf` gives Success no mark (`StatusLine.cs:191-203`). Concept v26 draws a dot in the good colour, then "No errors" (`v26.html:362`): D3. | as row 30; own (the words at none); the window's (the tone's look, which departs from v26's good dot: D3) |
| 17 | **#1447's notices**, K-04 to K-06: Info rows, each with its Detail. | Agreed with #1447's session (-7954962310, -7955409977) | own |
| 18 | **The titles' words**, as the checks write them (`BbsSummary.Item`). K-04 to K-06 have their own words through #1447. | #296's word plan is paused (#296 -7689945061). | Q4 |
| 19a | **Keys the grid keeps**: one tab stop, Up, Down, Page Up and Page Down, its selection and its scrolling. | The grid's own keyboard | T |
| 19b | **Keys the build replaces**: Enter and Space choose the row; Home and End go to the first and last row. | The proposal's own: the grid's own Enter moves down a row, and its Home and End move along a row of one cell | own |
| 20a | **UI Automation the grid keeps**: its table, with rows the platform names "Row N". | The grid's own UI Automation | T |
| 20b | **What the build gives each cell**: its name is the title with its kind said once (`FindingsList.NameOf`), its description is its lines, and its action is "Go to". | The proposal's own | own |
| 21 | **Part 6's link** (#1439): the Drawing tab's "Not drawn" line opens this tab. | The window draws no link yet. Its row comes before #1439's build. | — (#1439) |
| 22 | **The notes a press leaves**: what went wrong, then what to do, in a closable Warning banner, said once and cleared at the next fill. | Words: `copywriting.mdx@86c813ec:64-73`. The banner: the window's part (W-S6 part 3, #940). | own (the words, to the writing guide's rules: S); the window's (the banner) |
| 23 | **The order of ties**: the title, in the culture's order ("Q1", "Q10", "Q11", ..., as `localeCompare` sorts). | `AdvisorPanel.utils.ts@86c813ec:99` | S |
| 24 | **Waiting for the first answer**: after 10 seconds, a note that the checks are taking long. Its × closes it until the list's state changes. The skeleton stays under it, and nothing is offered to press (row 25). | Words: `copywriting.mdx@86c813ec:174-184`. The 10 seconds: the session's own, from Nielsen 1993. The note: the window's banner (ruling 6, #1644 -7973764542). | own (the words, to the writing guide's rules: S); own (10 s); the window's (the note) |
| 25 | **The note, not a failure**: the Info kind and no button, as the run goes on and a press would only start it again from nothing. Check again starts no timer: its button stays unpressable until the answer comes. The focus the × held goes to the rows, else to the Issues tab's button. | The proposal's own (round 3, B should 1 and 2; round 4, both musts) | own |
| 26 | **The focus when what held it goes** (the last row, a banner's button, the note's ×): to the rows the list still shows, else to the Issues tab's button in D1, which names where the focus was. The empty state is said. | The proposal's own: the pane's Tab order runs D3, D2, D1 (#1612), so "the next control" is the pane's header. | own |
| 27 | **The ring on the current row** whenever the list has the keyboard's focus, whether or not Windows shows focus cues. | The owner's ring rule (#149 -7800403240), as the strips and the canvas draw it | M, once its mandate row lands in stage 7 |
| 28 | **The skeleton's look**: six bars 16 px high and 8 apart, in the pages' skeleton colour, with their 6 px corners and their pulse. They stand still while Windows' "Animation effects" is off, and they take no focus. | The window's own part, against Windows' own progress bar (Q6 B) and Supabase's Advisor bars (Q6 C) | Q6. A: the window's own drawn part, which joins the profile's approved list at stage 7. B: T, Windows' ProgressBar. C: S. |
| 29 | **The tables never read**: "The checks start once the tables are read. They're read again at your next change, and a table that couldn't be read says so on its page." The words stand in the window's shared empty state, with no bars, no note and nothing to close, until the tables are read. The status item says "Waiting to read the tables…". | The words follow the writing guide: say what's happening (`copywriting.mdx@86c813ec:174-184`), and what reads the tables again (`:64-73`). The empty state is the window's (ruling 9, #1644 -7974520550). | own (the words, to the writing guide's rules: S); the window's (the empty state) |
| 30 | **The counts' words** (`Counts`): "N errors" and "N warnings", joined by " · ".<br>- Grouped in one culture ("1,234").<br>- A count of none is left out ("2 warnings"). When both are none, it gives no words.<br>One helper serves the tab's sign, its spoken name and the status line. | The plural words as Supabase's linter tabs write them (`LintPageTabs.tsx@86c813ec:29, 34, 48`). The joiner as Supabase's Advisor panel writes one (`AdvisorPanel.utils.ts@86c813ec:142`). The grouping as the rows' own numbers are ("12,000 mm", `IssueWords.cs:116`). | S (the plural words, the joiner); own (the singular, a count of none left out, the grouping) |
| 31 | **A tick of the measuring that throws**, in the list's note:<br>- at many rows: "Some rows couldn't be sized, and their words may be cut. They're sized again after your next change to the tables.";<br>- at one row: "The row couldn't be sized, so its words may be cut. It's sized again after your next change to the tables."<br>The note goes once a later measuring sizes every row, as a new width does. The rows stand as the set made them, and the error is logged. | The writing guide: what went wrong, then what comes next (`copywriting.mdx@86c813ec:64-73`). | own (the note and the words, to the writing guide's rules: S). Not drawn: a test throws it. |

## Measured

**Contrast as drawn.** Text needs 4.5:1. The contrast themes take Windows' own pairs.

| Look | A title | The lines under it | Those lines on a hovered row |
|---|---|---|---|
| Clay light | #141413 on #faf9f5, 17.50:1 | #73726c on #faf9f5, 4.58:1 | #3d3d3a on #efeeea, 9.39:1 |
| Clay dark | #faf9f5 on #262624, 14.39:1 | #9c9a92 on #262624, 5.38:1 | #9c9a92 on #323230, 4.56:1 |
| Mint light | #030303 on #fdfdfd, 20.28:1 | #696969 on #fdfdfd, 5.40:1 | #696969 on #f3f3f3, 4.95:1 |
| Mint dark | #edefee on #131413, 15.99:1 | #989a99 on #131413, 6.52:1 | #989a99 on #1e1f1e, 5.84:1 |

A hovered row's chevron measures 4.16:1 in Clay light, over the 3:1 a sign needs.

**The cost** of the list, at 150 % on a test machine shared with other sessions, so the figures run high. Each cell is the range across this round's runs. The window should not hold its thread for 50 ms or more at a time.

| When | The list's fill | Its measuring, on ticks | The tables' own run around it (#1575) |
|---|---|---|---|
| The open, 307 rows | 6.0 to 19.8 ms | 9 to 16, the longest 32.2 to 81.7 ms | 68.9 to 151.3 ms |
| The open, 1,007 rows | 11.4 to 34.0 ms | 29 to 53, the longest 34.2 to 51.0 ms | 779.0 to 985.8 ms |
| An edit of 2 rows, at 307 | 23.7 to 30.1 ms | 13 to 19, the longest 35.2 to 38.5 ms | 110.7 to 129.9 ms |
| A DPI change at 1,007 rows | 13.0 to 93.4 ms | 19 to 57, the longest 31.9 to 89.2 ms | 747.7 to 1,489.4 ms |
| Q5 B's open, 1,007 rows (the grid sizes each row) | 1,230.6 to 4,556.2 ms | none | 582.2 to 1,123.2 ms |

The list passes 50 ms at a change of screen scaling and, on this busy machine, at the open. The tables' own work around it is far longer (#1575).

## The review's result

Nine rounds. The last ran under the owner's interim gate (#328 -7979226307): two reviewers, and only what a user meets blocks. The UI lane read the window's side and concept v26 as well.

- **The window's side:** the UI lane found a tab that could go blank and a focused row that could leave the screen. Both are fixed, and it reports that nothing blocks (#1599).
- **What the user meets:** one fault, fixed. Edits that cleared rows while a small list stood at its end could stop the list with an error.
- **The tests:** a banner could cover the focused row, now fixed. The press from a row to its cell, the rows' order and the live wiring had no test, and now have.
- **Kept for the build's last stage:** your answers, the tests of the keys, the approved-list and gap rows, and the release note.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
