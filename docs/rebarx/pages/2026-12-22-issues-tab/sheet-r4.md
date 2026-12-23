**#1438, stage 4 again: the round 4 sheet** (data entry 8, 2026-12-22). It answers stage 5 round 3 (-7965521862).
- The build is `claude/1438-issues-tab` at 9e3f4734 (PR #1599, draft).
- The mock-up is `mock/1438-issues` at 224b4629. It never merges; it merges the build and adds only the options' looks and the states.
- The gallery took 122 new captures in its hidden run, at 1100 × 640 and 600 × 400 logical px, at 150 %. 118 settled. Two failed: `keys-enter-none`, because no sample has a row without a place. Two were taken before their run ended: the 1,006-row edit at 600 × 400. Those four are not used. Round 3's captures stand for every state this round didn't change.
- They make 111 composed images: Clay light at 75 %, the other themes at 50 %.
- **Not drawn:** 100 % and the 200 % floor (#172: the gallery runs at one scale).

## What round 3 asked, and what changed

A is reviewer A and B is reviewer B, as -7965521862 numbers them. "Test" means the test failed on the code before the fix.

| Round 3 | Now | Picture |
|---|---|---|
| B must 1: the failed banners claim the values are fine | They name the checks that ran and claim nothing about what only RebarX's checks look at. With rows: "RebarX's checks failed, so this lists only what the tables' own checks found: headers, keys, required cells and kinds of value." With none: "RebarX's checks failed. The tables' own checks found nothing wrong with headers, keys, required cells or kinds of value." The tab's spoken name adds "issue checks failed", also with no count (B optional 3). Tests. | failed-values, failed-none (every look) |
| A must 1: the skeleton takes the focus | It takes none (`TabStop = false`, not Selectable), as the page's skeleton does. Test. | checking |
| A must 2: no ring while Windows hides focus cues | The current row's ring shows whenever the list has the keyboard's focus (row 27; the owner's ring rule, #149 -7800403240). Test. The ring is Focus on the row's fill. It is 4.67:1 or more in every pack (Mint light), 4.28:1 on a hovered row, and in a contrast theme the hovered row's ring takes HighlightText (Measured). | tick, tick-fixed (Clay light and contrast) |
| B should 1: Check again can end in a false "didn't answer" | Check again starts no timer. Its button stays unpressable until the set that answers it, however long that takes, and the failed words stay meanwhile. Test. **New, found by this round's keys walk:** the press turns its own button unpressable, and a disabled button can't keep the focus. Windows gave it to the pane's header (D2). The focus now goes first to the rows the failed set still lists, else to the Issues tab's button. "The checks are running again." is said. Two tests (9e3f4734). The same fault in the window's other banners is filed as #1623. | keys-check-again |
| B should 2: the no-answer banner's Check again | Before the first set, after 10 s, a note says "The checks are taking longer than 10 seconds. The list fills when they finish." It is the Info kind, with no button, and the skeleton stays under it. The status no longer turns Error. A theme or DPI remake keeps the note, and the first set replaces it. Test. | no-answer |
| B should 3, A should 6: "It tries again" isn't true, and only one caller has a catch | Every fill goes through one catch: the first fill, a set's, a remake's, and the wait's tick. A fill that throws is logged and said, and leaves the list stale, so the next set fills it again even when it changes nothing the rows show. Test. | (code) |
| B should 4: the longest task at the largest list | Measured with the tab open and an edit, so the list's fill runs inside the posted run. See "The cost of a run". | many-edit, thousand-edit |
| B should 5, A should 3: Q3's source | Q3 is restated. A is the proposal's own, with its reason. B carries `LintPageTabs.tsx` (S). C, "Errors only", is added from `AdvisorButton.tsx` (S), with its cost drawn: a workbook with only Warnings shows no count. | q3c, q3c-stock |
| B should 6: Q1's reasons and costs | Q1 is rewritten: A's reason and cost, B's repeated title and drawn parts, C's header, cut cell and doubled kind. | list, q1b-detail, q1c |
| B should 7: Q4 A's cost | Stated with three of the rows' raw words. #1508 is cited as a fix that doesn't wait for Q4. | list, counts |
| B should 8: "Also on row 11" | Filed as #1611. | press-keyless |
| B should 9: the default note sends the user to the page they are on | When Cage shows Pile types in place of its zones, a zone row's press says why and what to do: "Cage shows its zones once Pile types holds a type. Add one, then choose the issue again." Test. Not drawn: no sample leaves Pile types empty while zones remain (B optional 7). | (code) |
| B should 10: the keyboard walk | Drawn. The gallery shows the cues as a key press does, posts each key to the focused control, and logs the focus after each. From P-05's row: Down → P-07; Up → P-05; End → the last row (P-03); Home → the first (Z-02); a letter → nothing moves; Tab → the pane's header (D2); Shift+Tab from D2 → back to the list. From P-05's row, Shift+Tab → the status line. Enter and Space → the table, at the cell. Space on Check again → the Issues tab's button (above). The pane's Tab order runs against its drawing: #1612, with these steps added there. No sample has a row without a place, so Enter on such a row is stage 7's test, not a picture. | keys, keys-shift-tab, keys-enter, keys-space, keys-check-again |
| A should 1: class R on six rows | Reclassed: rows 5, 7, 14, 15, 22 and 24 below. | — |
| A should 2: rows 19 and 20 claim T | Split into what the grid keeps (T) and what the build replaces (the proposal's own). Q5 A says what the exception covers beyond B1b's. | — |
| A should 4: a fail reported as a pass; the stand-in | Measured in Windows' own four contrast themes (Dusk, Night sky, Aquatic and Desert), unrounded. The stand-in's 4.4989 is reported as a fail, and #1564 holds the pair. | Measured |
| A should 5: the pane's Tab order | Filed as #1612. When the last row goes from under the focus, the list now gives the focus to the Issues tab's button (`FindingsList.FocusLeft` → `WindowView.FocusOpenTab`), not to "the next control", and says the empty state. Test. | tick-none |
| A should 7: Q5 is not put fairly | (a) The untrue cost is gone. The grid hands the selected row's sign and chevron over in the hover foreground as it paints them (`CellFormatting`), with no drawing of ours. (b) B is drawn at row 4's 12 by 16. (c) B's marks are measured in every look and the four themes. (d) The kept selection is B's benefit, and the mock's choice. (e) A's costs are stated. | native, native-focused (every look) |
| A should 8: Q1 B's detail | It scrolls: at 600 × 400, Description and Go to cell are reached by scrolling. Its keyboard use and how it closes, the repeated title, and the drawn exceptions are B's costs in Q1. | q1b-detail |
| A should 9: Q1 C has no place, and the tables' ids | The place is under the title, without the rule. The Rule column shows a rule as A's place line does: none of the tables' own ids, and none where the title begins with it. | q1c, q1c-wide |
| B optionals | 1: the overlaps below are current. 2: Q2 says #1431 redraws the strip first. 3: done (B must 1's row). 4: counts are grouped ("1,004"; thousand). 5: a record line no column names is Shown, never Gone (test). 6: the CountWords doc uses commas. 7: not drawn (B should 9's row). 8: the moment after the last row goes (A should 5's row). 9: a banner is said only by a list a tab shows. | thousand |
| A optionals | 1: row 4c is S from `alert.tsx`. 2: the panel and the grid are both named "Issues"; stage 7 leaves the panel unnamed, so it is said once. 3: the APG comment is gone. 4: TabButton's 6 px, typed twice, becomes one constant in stage 7. 5: the strip's "semibold 12" against FontStyle.Bold is #881's mismatch, and #1431 redraws the strip's fonts. 6: done. 7: 48 px is marked as the session's own, and the skeleton's corners are the window's `SkeletonBlock` (row 28). 8: r3b's runs are in the cost table. 9: Q2 C's own title colour in a contrast theme is stated in Q2. | — |

## The overlaps, and the order the PRs land in

- #1519 (`TableView.cs`), #1562 (`RebarXContent.cs`) and #1515 (`WindowView.cs`, 09ad5958) have merged. Main is merged into the build before the gate. #1562's one conflict, in `View()`, is resolved as agreed with #1377: this branch's two `_views` lines, then #1562's two comment lines.
- #1431 (`SideTab.cs`, `SidePaneParts.cs`): it lands first, then I merge main in again. My change there is only the count, the sign and the tab's name.
- #1516 (#887, `SidePaneParts.cs`): it lands after #1438. Its session is told when #1438 merges.

## The reference sheet

Rows 1 to 3, 11, 16, 17 and 21 stand as in round 1 (-7957193458). Rows 6, 12, 13 and 18 stand as in round 2 (-7960308231). Rows 4, 4a, 4b, 8, 9, 10 and 23 stand as in round 3 (-7964060466). These rows change (A should 1, A should 2, A optional 1), and rows 25 to 27 are new:

| # | Element | Reference | Class |
|---|---|---|---|
| 4c | **The sign on the title's first line**, not centred. | Supabase's Alert puts its icon on the first line, at left-4 top-4 in a p-4 box (`alert.tsx@86c813ec:9-11`) | S |
| 5a | **The sign's shapes and colours**: the kind's own shape (circle-x, triangle-alert, info) in the window's banner colours (`PageArea.Icon(kind)`). Supabase's row sign is the area's icon, tinted by severity, with Info in foreground-light (`AdvisorPanelBody.tsx@86c813ec:99-100, 125-129`; `AdvisorPanel.utils.ts@86c813ec:153-163`). Here one kind has one shape and colour across the window's banners and rows. The table's own glyph draws every kind in red: #1540. | The proposal's own | own |
| 5b | **The Ink rule**: on a hovered row a mark keeps its colour only where it still reads on the hover fill (4.5:1 for words, 3:1 for signs and the ring). Elsewhere, and in a contrast theme always, it takes the hovered title's colour. | WCAG 2.2 1.4.3, 1.4.11 and 1.4.1 | G, once its gap row lands in stage 7 |
| 7 | **The tab's count.** Each look on the strip is a new exception the owner approves (profile §3); B1b's mandate covers only a sidebar row's sign. | Q2 | pending Q2 |
| 14 | **Choosing a row**: the page opens, the cell is selected, and the focus goes to the table, through one route, `TableView.GoTo`. Only the content's `ShowPage` gives a widened pane's place back. The status announcement is #1439's (-7961001061). | The proposal's own: one route moves the cursor (-7955662418, route -7962161797) | own |
| 15 | **The tab's spoken name**: "Issues, 1 error, 2 warnings", and "issue checks failed" when they failed (`SideTab.CountWords`). | WCAG 2.2 4.1.2 | G, once its gap row lands in stage 7 |
| 19a | **Keys the grid keeps**: one tab stop, Up, Down, Page Up and Page Down, its selection and its scrolling. | The grid's own keyboard | T |
| 19b | **Keys the build replaces**: Enter and Space choose the row; Home and End go to the first and last row. | The proposal's own: the grid's own Enter moves down a row, and its Home and End move along a row of one cell | own |
| 20a | **UI Automation the grid keeps**: its table, with rows the platform names "Row N". | The grid's own UI Automation | T |
| 20b | **What the build gives each cell**: its name is the title with its kind said once (`FindingsList.NameOf`), its description is its lines, and its action is "Go to". | The proposal's own | own |
| 22 | **The notes a press leaves**: what went wrong, then what to do, in a closable Warning banner, said once and cleared at the next fill. | Words: `copywriting.mdx@86c813ec:64-73`. The banner: the window's part (W-S6 part 3, #940) | S (words), own (the banner) |
| 24 | **Waiting for the first answer**: after 10 seconds, a note that the checks are taking long. The skeleton stays under it and nothing is offered to press (row 25). | Words: `copywriting.mdx@86c813ec:64-73`. The 10 seconds: the session's own, from Nielsen 1993 | S (words), own (10 s) |
| 25 | **The note, not a failure**: the Info kind, no button. The run goes on, and a press would only start it again from nothing. Check again starts no timer: its button stays unpressable until the answer comes. | The proposal's own (round 3, B should 1 and 2) | own |
| 26 | **The focus when the last row goes**: to the banner's button where there is one, else to the Issues tab's button in D1, which names where the focus was. The empty state is said. | The proposal's own: the pane's Tab order runs D3, D2, D1 (#1612), so "the next control" is the pane's header | own |
| 27 | **The ring on the current row** whenever the list has the keyboard's focus, whether or not Windows shows focus cues. | The owner's ring rule (#149 -7800403240), as the strips and the canvas draw it | owner |
| 28 | **The skeleton**: the window's `SkeletonBlock` (rounded-md), as the page's skeleton; it takes no focus. Supabase's ShimmeringLoader is rounded-sm (`ShimmeringLoader/index.tsx@86c813ec:16`). The state's least height, 48 px, is the session's own. | The window's part; the session's own (48 px) | own |

## The questions for the owner (draft, for this round's review)

1. **Q1, the rows.**
   - **A, recommended:** the full title, then the Detail and the place line, each wrapped (list). Its reason: every row shows in full what was found and where, at the smallest size, with nothing behind a press (axis 8: nothing that identifies a row is cut at the smallest size). Its cost: at 600 × 400, three rows fill the pane (list at 600). It departs from Supabase's row in rows 4b and 4c.
   - **B:** Supabase's cut rows, with a badge on Error rows and a detail view opened from a row (q1b, q1b-detail). Its costs:
     - A title or a place longer than the line shows in full only in the detail.
     - The detail repeats the title under Issue. Supabase's header is the rule's title, its Issue the instance's words, and its Description the rule's (`LintDetail.tsx@86c813ec:63-70`; `AdvisorPanel.utils.ts@86c813ec:110-139`). RebarX's checks have no rule-level title or description.
     - The badges and the Entity chip are drawn, so choosing B approves drawn exceptions.
     - At 600 × 400 the detail scrolls to reach Description and Go to cell (q1b-detail).
     - The mock draws the back and close as pictures. The build would make them buttons: Escape closes the detail, and the focus goes back to the row. That is not drawn.
   - **C:** concept v26's table (q1c, q1c-wide). Its costs:
     - The checks carry no source, so Source stays empty.
     - The header says "What it found": the checks have no rule-level words. A rule is described only in the core's comments (`Issues.cs:172`: "Z-02, Error: a pile type has no longitudinal or no spiral zones").
     - In the pane's own width, "If it stands" is cut: Z-02's reads "Stops the outputs it feeds:" without the outputs.
     - Where the core's title begins with its rule and kind (Q4 A), the kind is said twice.
     - It needs the widened pane to read.
     - It drops v26's fifth column of fixes, as RebarX's checks carry none.
     - Like A's place line, the Rule column leaves out the tables' own check ids, and any rule the title already begins with.
   - B and C need rule-level words, which #296's paused plan would write.
2. **Q2, the tab's count.** Every look but D is drawn by the window on the strip's native button, so choosing A, B or C approves a drawn exception (profile §3). The pictures are on today's strip. #1431 redraws the strip's fonts first, and the looks are drawn again after it lands.
   - **A, recommended:** the sidebar's sign, extending B1b's approved sign (#1027) to the strip (list).
   - **B:** the concept's red pill (q2b). In dark it measures 2.39:1 (Clay) and 2.36:1 (Mint), under 4.5:1.
   - **C:** Supabase's count in words under the name (q2c). On the open tab its words measure 4.16:1 in Clay light, under 4.5:1. At 600 × 400 it pushes Drawing into the » overflow. In a contrast theme C's mock draws its own title in the hover foreground on the open tab, so it escapes #1564's fault, which A's and D's titles still show.
   - **D:** the count in the button's own text, drawn by the strip like any title (q2d).
3. **Q3, what the tab counts.**
   - **A, recommended:** Errors and Warnings (list). This is the proposal's own. Its reason: these are the kinds that ask the engineer to act. An Error stops the outputs it feeds; a Warning is reported, and the outputs are still made (the product's own kinds, as concept v26's words put them). Info asks nothing.
   - **B:** all three kinds, as Supabase's lint page counts errors, warnings and suggestions (`LintPageTabs.tsx@86c813ec:20-40`), called "info" as the rows call it (q3b). Its costs: the tab's number then counts rows that ask nothing. Its longest status, "23 errors · 27 warnings · 4 info", cuts Calculate's start at 600 × 400 (#1576).
   - **C:** Errors only, as Supabase's entry point marks only ERROR lints and critical signals (`AdvisorButton.tsx@86c813ec:33-37, 78-90`) (q3c). Its cost: a workbook with only Warnings shows no count on the tab, and the status's tone is neutral (q3c-stock: 0 errors and 2 warnings). Warnings are then said only in the status's words and in the list.
4. **Q4, the titles' words.**
   - **A, recommended:** the checks' words as they are, until #296's word plan resumes (#296 -7689945061). Its cost: the rows show the core's raw item words, with field names and raw data. Examples: "problem cage, cutOff -2.5, toe -14.5, ... bottomCover 75) and 3 more cells", "length2 14100.000000000002", and "field PileCount, value empty, min 0, max 100000, whole true" (list, native, q1c, counts). The raw double is #1508, a fix that doesn't wait for Q4.
   - **B:** words written for the window now, rule by rule. q4b shows three of them: Z-02, P-05 and P-07. Its cost: B reopens the word plan the owner paused, for every rule in RebarX and later in every module.
5. **Q5, how the rows are drawn.**
   - **A, recommended:** drawn by the window inside the native grid (list). The exception goes beyond B1b's: B1b's drawing, plus four keys (Enter, Space, Home and End) and the cell's accessible object (its name, description and action). Its costs: the window owns the rows' painting and measuring, the ring, and the contrast rule (Ink). Its benefits: one look with the window's banners, a hover, and the ring on the current row whenever the list has the focus (row 27).
   - **B:** the grid's own drawing, one colour per cell, at row 4's spacing of 12 by 16 (native, native-focused). The grid hands the selected row's sign and chevron over in the hover foreground as it paints them (`CellFormatting`), with no drawing of ours, and they pass in every look (Measured). Its costs: the same four keys and the same accessible object are replaced as in A; there is no hover; the words are one colour per cell. Its benefit: the selection shows the current row with or without the focus. That is the mock's choice: handlers on the grid's Enter and Leave could clear it instead.

## Measured

**Contrast as drawn.** The packs' colours are read from the theme objects (`colours.ps1`), and Windows' four contrast themes from their `.theme` files (`hc-contrast.py`). The WCAG 2.2 ratio is not rounded, and a **bold** value fails. The stand-in is the contrast theme drawn on this machine, whose system colours are Windows' default ones, not a contrast theme's. In a contrast theme the window's Focus is WindowText, its Hover is Highlight, and its HoverForeground is HighlightText.

| What | Clay light | Clay dark | Mint light | Mint dark | Dusk | Night sky | Aquatic | Desert | Stand-in | Needs |
|---|---|---|---|---|---|---|---|---|---|---|
| The ring on the current row (Focus on Background) | 6.75 | 7.81 | 4.67 | 8.12 | 12.95 | 21.00 | 16.29 | 10.43 | 21.00 | 3 |
| The ring on a hovered row (A's Ink: Focus where it reads, else the hover foreground) | 6.12 | 6.62 | 4.28 | 7.27 | 7.33 | 7.96 | 7.89 | 7.00 | 4.67 | 3 |
| A hovered or selected row's words, and the count on the open tab (HoverForeground on Hover) | 15.88 | 12.20 | 18.59 | 14.32 | 7.33 | 7.96 | 7.89 | 7.00 | **4.4989** (#1564) | 4.5 |
| Q5 B's Warning sign on its selected row, kept as drawn (WarningText on Hover) | 7.62 | 5.39 | **2.80** | 6.21 | **1.91** | **1.78** | **1.46** | **1.44** | 4.67 | 3 |
| Q5 B's chevron on its selected row, kept as drawn (InactiveForeground on Hover) | 4.16 | 4.56 | 4.95 | 5.84 | **1.28** | **1.37** | **1.67** | **1.34** | **1.15** | 3 |
| Q5 B's sign and chevron handed over on its selected row (HoverForeground on Hover) | 15.88 | 12.20 | 18.59 | 14.32 | 7.33 | 7.96 | 7.89 | 7.00 | 4.4989 | 3 |

In the contrast themes, the Warning sign row reads WindowText on Highlight, and the chevron row GrayText on Highlight. The packs' Error and Info signs on the hover fill pass in every pack: 4.76 to 7.89 and 4.79 to 5.97. B's handover is drawn in native-focused, in every look. A's Ink makes the same swap on a hovered row. The rows round 2 and round 3 measured stand. Q2 C's words on the open tab are still 4.16:1 in Clay light.

**The cost of a run**, at 150 % on a hidden desktop. The machine was shared with other sessions' builds and tests, so the ranges are wide.

Each cell gives its own number of runs. The round 3 logs (r3, r3b, r3c) and this round's (r4, r4c) are all included.

| When | Rows | The whole posted run on the window's thread (`Validator.Finish`, the longest task) | Of which: the table's marks | The list's fill | Of which: the Issues tab |
|---|---|---|---|---|---|
| The open: the first run lands before the tab opens, and the list fills when it opens, outside the run | 308 | 55.7 to 74.0 ms (4 runs) | 45.0 and 61.9 ms (2) | 33.3 to 127.8 ms, when the tab opens (14) | 11.6 and 21.8 ms (2) |
| The open | 1,008 | 718.8 to 1,055.0 ms (6) | 849.5 to 1,022.6 ms (4) | 106.6 to 815.5 ms, when the tab opens (8) | 7.2 to 22.7 ms (4) |
| An edit with the tab open: the list's fill runs inside the run | 306 | 221.1 and 230.0 ms (2) | 36.2 and 63.8 ms (2) | 146.0 and 152.2 ms, inside the run (2) | 12.2 and 32.9 ms (2) |
| An edit with the tab open | 1,006 | **1,326.1 and 2,895.3 ms** (2) | 789.3 and 810.6 ms (2) | **500.1 and 2,052.7 ms**, inside the run (2) | 21.3 and 28.3 ms (2) |

The edit's runs at 1,006 rows are the 1100 × 640 ones. At 600 × 400 the harness took the picture before the run had ended, so those two runs are left out and not drawn.

So the longest task is an edit with the tab open, at the largest list. At 1,006 rows it held the window's thread for 1.3 to 2.9 s in two runs. Of that, the table's marks took 0.8 s (#1575) and the list's fill 0.5 to 2.1 s. At 306 rows it is under a quarter of a second. 1,008 rows is more than any project the repo holds; the largest real project is not in the repo. Stage 1 runs before the run is posted, in under 7 ms. A run that changes nothing the rows show doesn't fill the list.

## What the pictures cannot claim

- **gone**, **note-edit** and **note-hidden** force the press's result, so the row is still in its table. The words are the product's (`RebarXIssuesTab.WordsOf`). The Cage note has no picture, only a test (B should 9).
- **no-answer** waits 0.4 s, not the product's 10 s, so the capture can draw it.
- **tick-fixed**, **tick-none**, **many-edit** and the 1,006-row edit change the table through the store and read it again. That stands in for Excel's live follow, because the gallery's store does not watch.
- **The keys walk** posts each key to the focused control on a hidden desktop, with the cues shown as a key press shows them. It logs where the focus goes. It cannot say what Narrator speaks; the words the list announces are checked by tests (`LastAnnouncement`).
- **The contrast pictures** are drawn with this machine's system colours, the stand-in. Windows' four contrast themes are measured, not drawn.
- **q1b-detail**'s back and close are pictures, not buttons.
- **q2c**'s second line is drawn a size smaller than the product's tab names.
- **q4b**'s words are this session's example of B, not #296's.
- **native** and **native-focused** keep the grid's current row selected without the focus. That is the mock's choice.
