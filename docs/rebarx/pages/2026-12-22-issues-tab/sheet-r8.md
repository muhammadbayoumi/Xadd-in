**#1438, stage 4 again: the round 8 sheet** (data entry 8, 2026-12-23). It answers stage 5 round 7 (-7976795722) and the UI lane's v26 read of #1599 (#1599 -7975100398).
- The build is `claude/1438-issues-tab` at c25d2949 (PR #1599, draft). It holds main at 1d965897, which is still main's head.
- The mock-up is `mock/1438-issues` at 3ff958f8, and this sheet with its scripts in the commit that adds this file (`docs/rebarx/pages/2026-12-22-issues-tab-wip/`). It never merges. It merges the build and adds only:
  - the options' looks;
  - the states;
  - the logs that time them.
- The gallery took 316 captures in its hidden run, at 1100 × 640 and 600 × 400 logical px, at 150 %: 122 in Clay light and 194 in the other themes. All 316 are settled. 3 more runs of the 1,007-row states took 42 more, all settled, to time the open again (Measured).
- They make 127 composed images: Clay light at 75 %, the other themes at 50 %. MBI_MOCK_LOG records no fill or measure that failed in any capture.
- **The bars hold still at full colour in every picture,** as the window's gallery holds the page's skeleton. So no picture shows a frame of the pulse. Tests hold the pulse.
- **Not drawn:** 100 % and the 200 % floor (#172: the gallery runs at one scale). q5-crop and q6-supabase are parts of 150 % captures at their own pixels.

## What round 7 asked, and what changed

A is reviewer A and B is reviewer B, as -7976795722 numbers them. "Test" means the test fails with its fix broken on purpose.

| Round 7 | Now | Picture |
|---|---|---|
| A should 1: the Success tone draws nothing. `StatusLine.KindOf` gives it no mark (`StatusLine.cs:191-203`), so "No errors or warnings" shows as the Neutral tone would. Sheet 7 listed the tone under "Fixed". | **The tone is carried, and not drawn until #1683 lands.** The tab sets Success when nothing is found (`RebarXIssuesTab.cs:277-279`).<br>- Row 16 now records the item's tone at none: Success, drawn as its words alone (the window's, #1683). It departs from v26's dot in the good colour before "No errors" (`v26.html:362`).<br>- D3 shows the pair at none.<br>- The coordinator is told. | empty |
| A should 2: q6-supabase drew Supabase's corners at 2 px and its band at half its pace. Q6 A didn't say that Supabase's bars are the darker ones. | **q6-supabase is drawn again with 4 px corners.** The pin builds with Tailwind ^4.2.4 (`packages/config/package.json@86c813ec:15`), whose --radius-sm is 0.25rem (`packages/tailwindcss/theme.css@v4.2.4:398`). Row 28 and Q6 A now say:<br>- a lighter band crosses each point of a bar once a second: the 1,000 px tile moves 2,000 px every 2 s (`ShimmeringLoader/index.css@86c813ec:3, 10, 24-31`);<br>- Supabase's bars are the border colour, 1.35:1 on Clay light's background, where A's are muted, 1.10:1;<br>- Supabase's corners are 4 px, where A's are 6 px. | q6-supabase |
| A should 3: row 6a cited the detail view's header, which draws no detail. The place line had two rows with two classes. | **Row 6a is the Detail alone.** Supabase shows it only in its detail view, through `LintDetail` (`AdvisorDetail.tsx@86c813ec:23-29`).<br>**Row 8 is the place line's whole drawing:**<br>- 12 px, as Supabase's metadata line is (`AdvisorPanelBody.tsx@86c813ec:133`);<br>- wrapping, where Supabase cuts it (`:135`);<br>- its words, the module's own.<br>Both lines take v26's --fg3 this round (FR-C21, below). | list |
| A optional 1: row 29, the answers and the code's note called the still bars WCAG 2.2.2's rule. | **The still bars are the session's own choice.** 2.2.2 asks that motion which starts by itself, lasts more than 5 s and sits beside other content can be paused, stopped or hidden. Here another tab or the closed pane hides the bars, and Windows' "Animation effects" stops them the next time they are made. The code's note says so (`FindingsList.cs:1561-1565`), and so does row 29. | never-read |
| A optional 2: small faults in the code's notes, rows 2, 22 and 24, and the merge script. | **Fixed:**<br>- The bars' note says "the pages' loading look" (`FindingsList.cs:1544`). It cites p-4 as the panel's own (`AdvisorPanelBody.tsx@86c813ec:68`, `:1549-1551`).<br>- Rows 22 and 24 take "own (the words, to the writing guide's rules: S)". Their banners take "the window's", as their references already said.<br>- Row 2 drops "profile §7".<br>- `full_sheet.py` compares each row's latest element with stage 4's once, after every round. So row 6 keeps "list 3" (B optional 4 too). | — |
| B should 1: Q1 A said that the open's own task measures the rows on screen. At the open it measures none. | **Q1 A's account is rewritten.** The open's fill takes 6.9 to 12.2 ms and measures no row, as the grid has no window yet. Its first slice runs as a task of its own when the grid gets its window, before the first paint. It measures from the first row for up to 30 ms (`SliceBudgetMs`), so the rows on screen show at their heights. The rest come on the grid's timer: 16 to 24 slices in all, the posted one counted. | list |
| B optional 1: the sheet said that the waits' log covers the settle only. Its "posted action" lines cover the whole capture. | **Both are said.** The "held longest" lines cover the settle only. The "posted action" lines cover the whole capture, the opens' runs included: 15 of the 19 runs of 100 ms or more are the opens' (12 of 16 in Clay light's log, 3 of 3 in the other packs'). | (log) |
| B optional 2: the press table read Clay light's log alone. | **`presses()` reads both logs.** The press and press-expanded rows take the other 4 packs' runs too. The other states run in Clay light only. | (log) |
| B optional 3: a set that takes away the first row shown might lose the reader's place. | **It did: a real defect.** A new test takes away "B 040", the first row shown at row 40, and adds 20 rows where it was. On 81cbc734 the grid showed row 0. `KeepPlace` now keeps the first row shown at its index when its finding goes, as it already kept the current row.<br>Test: the grid shows row 40, "B 039 x00", and the set's own task measured the rows there. | — |
| B optional 4: the merge script dropped row 6's marker for good. | With A optional 2. | — |
| B optional 5: the sheet cited main's `RebarXContent.cs:212`. Row 29's wait started "once the tables are read". | **Both fixed:** `:217` below, and "once the tables are read and the list is shown" (`FindingsList.cs:67-68`). | — |

## The UI lane's v26 read

The UI lane read #1599 against the v26 checklist at c57bc4af (#1599 -7975100398). Each item is answered on #1599 with its commit. These change the build or the pictures:

| The read's item | Now | Picture |
|---|---|---|
| FR-B19: a line under the last row, where v26 draws none. | **No line under the last row.** v26's `tbody tr:last-child td{border-bottom:0}` (`v26.html:73`) outranks the table's own line (`:140`). When a set moves the last row, the row that was last and the row that is last now are painted again.<br>Test: the last row's bottom pixel is the background and the others' is the line, and a set that moves the last row paints both rows again. | list |
| FR-C21: the Detail and the place in `MutedForeground`, where v26 has --fg3. | **They take `InactiveForeground`, v26's --fg3** (`.ct small`, `v26.html:141`).<br>- On a hovered row the Ink rule keeps it where it holds 4.5:1 on the hover fill, and else gives the hover foreground (row 5b).<br>- A contrast theme gives it WindowText, as GrayText is Windows' colour for disabled text.<br>Measured below.<br>Test: the colour in a pack, the hovered fallback, and the contrast theme. | list, hover |
| v26's voice writes "…" (ruling 6), and the waiting words ended in three dots. | **"Checking for issues…" and "Waiting to read the tables…".**<br>Test. | checking, never-read |
| `RebarXIssuesTab.cs:18` cited v15's cards. `RebarXContent.cs:1071` placed the tab "as concept v26 puts it", but IS-02 makes the place shell. | **Fixed:** v26.html:648 for the tab, and 695-698 and 903-908 for the rows. The tab's place is the owner's «Issues tab, side pane» (#870 -7918982260), as the side pane is shell (IS-02). | — |
| Q1's option C was not drawn as v26's table. | **Drawn again as v26's table** (`.ct`, `v26.html:140-141, 695`):<br>- cells padded 5 by 6;<br>- bold headers in the muted colour, over a line;<br>- the rule's id in bold over its kind in small words;<br>- the row's mark, then the finding, over its Detail in small words;<br>- a "Go to …" button on each row at v26's small size (`.btn.sm`, `:42`).<br>The rows are measured as they are drawn. | q1c, q1c-wide |
| IS-15/-20: note 6 asks each row for its effect, and the build gives none. | **D8's two looks are drawn:** the phrase in the sign's tooltip (d8a), and on every row (d8b). D8 now recommends the phrase on every row, as note 6 asks (the questions, below). | d8a, d8b |

The read's other items:
- **Recorded:**
  - IS-35: D3 shows the tone beside v26's dot.
  - IS-14 and IS-23/-24: they rest on Q1, D10 and #870 -7918982260 ("the list goes to the cell"), not on "better".
  - IS-06: the pane keeps Issues when a row opens a page (`OpenPage` leaves the tab). The focus moves to D1 only when the focused row goes (`FocusOpenTab`).
  - IS-19: row 8.
- **Filed** (rebarx-ui): IS-08 as #1682, FR-X20 (the Success tone's mark) as #1683, and FR-X21 (the first open's status line) as #1684.
- **To the owner:** Q1 to Q4, and the differences D3 and D8 to D10.

Each fix of the build this round has a test, and each was broken on purpose: 6 mutants, every one killed (Measured). CI's test suite passes on c25d2949 (run 51230511445): every one of its 23 test runs, Platform 3,676 of 3,677 (1 skipped) and RebarX.UI 740 of 740, with main merged in.

## The overlaps, and the order the PRs land in

- **#1431** (issue; `SideTab.cs`, `SidePaneParts.cs`): it has no PR yet. If it lands first, main is merged in again. My change there is only the count, the sign and the tab's name.
- **#1651** (PR, draft; #1299 part c): at 0980c1f6 it still conflicts with this build in the same four files (`git merge-tree`, today):
  - `RebarXContent.cs`;
  - `ShellHost.cs`;
  - `WindowView.cs`;
  - the gallery's `RebarXScenarios.cs`.

  Whichever lands second merges the other in.
- **#1665** (PR, draft; #1377 task 3): at cd3985e8 it still shares only `TableView.cs`, where this build adds `GoTo`, and merges with it without a conflict (`git merge-tree`). Whichever lands second merges main in and runs CI and its tests again.
- **#1595** (PR, draft; #1447): no file in common. Its longest words are #1663's.
- **#941, #1575, #1646, #1516, #1663, #1676 and #1678** (issues): open, as sheet 7 says.
- **#1682, #1683 and #1684** (issues, filed from the UI lane's read): none is #1599's to fix.
- No other open PR shares a file with the build.
- **Main** is 1d965897, as in sheet 7. It is merged again at stage 7.

## The reference sheet

These rows stand as before:
- **As in round 1** (-7957193458): 21.
- **As in round 2** (-7960308231): 18.
- **As in round 3** (-7964060466): 4a, 4b, 9, 10 and 23.
- **As in round 4** (-7967021155): 4c, 5a, 5b, 14, 19a, 19b, 20a and 20b.
- **As in round 5** (-7970158212): 1, 3, 13, 15, 17, 25, 26 and 27.
- **As in round 7** (-7975546755): 6, 11, 30 and 31.

These rows change:

| # | Element | Reference | Class |
|---|---|---|---|
| 2 | **The tab's count**: the errors and the warnings after "Issues", in the sidebar's count sign. It has none before the first run, and none at 0. Its box is as wide as the count, 24 px at least. The tab's spoken name says what it counts: "Issues, 1 error, 2 warnings". | The sidebar's approved sign (B1b, `PageTree.cs:31-36`, #1027). Each look on the strip is a new exception the owner approves (profile §3). Supabase writes its counts as words (`LintPageTabs.tsx@86c813ec:24-53`). The concept draws a red pill (`v26.html:118`). | Q (Q2, Q3) |
| 4 | **A row**: the sign 16 px, 12 px from the words, padding 12 by 16, the words 12 px, 8 px before the chevron, the chevron 16 px in foreground-lighter, and a line under each row but the last. On hover: the hover fill, and the title in the hover foreground. | `AdvisorPanelBody.tsx@86c813ec:113-157`; `Button.tsx@86c813ec:73-79, 192`. Supabase draws the line under every row (`border-b`, `AdvisorPanelBody.tsx@86c813ec:114`). Concept v26 draws none under its last row (`v26.html:73`), and v26 is the content's floor (#1644). | S; v26 (no line under the last row) |
| 6a | **The Detail**, under the title, wrapping, 12 px, in v26's --fg3 (`InactiveForeground`). On a hovered row it keeps that colour where it holds 4.5:1 on the hover fill, and else takes the hover foreground (row 5b). A contrast theme gives it WindowText. | Supabase shows the detail only in its detail view, through `LintDetail` (`AdvisorDetail.tsx@86c813ec:23-29`). The window has no detail view. The colour is v26's small words (`.ct small`, `v26.html:141`), and v26 is the content's floor (#1644). GrayText, a contrast theme's nearest colour, is Windows' colour for disabled text. | Q (Q1); v26 (the colour) |
| 8 | **The place line**, "Pile types · P4 · Spiral zones": the table, the row's key and the column, 12 px, wrapping, in the Detail's colour (row 6a). | Supabase's metadata line is the nearest: 12 px (`text-xs`, `AdvisorPanelBody.tsx@86c813ec:133`), cut to one line (`:135`). Its words are the module's: the core names a subject, not a sentence. IS-19 asks for «sheet, row, column: …» (#1644). The line gives the same three parts, with the table where IS-19 has the sheet. | S (the size); Q (Q1: the wrapping); v26 (the colour); own (the words) |
| 12 | **Before the first run**: three bars named "Checking for issues". The status item says "Checking for issues…". The bars pulse as the page's skeleton does (row 28).<br>- They stand 16 px in from the pane's edges.<br>- They are 24 px tall and 8 px apart.<br>- The first is full width, the second 3/4 and the third 1/2. | Where: `AdvisorPanelBody.tsx@86c813ec:65-71` (`GenericSkeletonLoader`, p-4: the 16 px, `:68`). How many, how wide, how tall and how far apart: `ShimmeringLoader/index.tsx@86c813ec:16` (py-3: 24 px) and `:32-38` (three bars, full, 3/4 and 1/2, space-y-2: 8 px). The words follow the writing guide: say what's happening (`copywriting.mdx@86c813ec:174-184`). The ellipsis is v26's ("Copy zones from…", `v26.html:501`; ruling 6, #1644 -7973764542). | S (the place, the count, the widths and the sizes); own (the words, to the writing guide's rules: S); v26 (the ellipsis); Q6 (the look) |
| 16 | **The count's words**: "1 error · 2 warnings". A count of none is left out ("2 warnings"). When both are none, the tab shows no count, and the status item says "No errors or warnings" in the Success tone. The window draws that tone as its words alone, with no mark (#1683). | `Counts` (row 30). The status item's own words at none (`RebarXIssuesTab.cs:47`) and its tone (`:277-279`). `StatusLine.KindOf` gives Success no mark (`StatusLine.cs:191-203`). Concept v26 draws a dot in the good colour, then "No errors" (`v26.html:362`): D3. | as row 30; own (the words at none); the window's (the tone's look, which departs from v26's good dot: D3) |
| 22 | **The notes a press leaves**: what went wrong, then what to do, in a closable Warning banner, said once and cleared at the next fill. | Words: `copywriting.mdx@86c813ec:64-73`. The banner: the window's part (W-S6 part 3, #940). | own (the words, to the writing guide's rules: S); the window's (the banner) |
| 24 | **Waiting for the first answer**: after 10 seconds, a note that the checks are taking long. Its × closes it until the list's state changes. The skeleton stays under it, and nothing is offered to press (row 25). | Words: `copywriting.mdx@86c813ec:174-184`. The 10 seconds: the session's own, from Nielsen 1993. The note: the window's banner (ruling 6, #1644 -7973764542). | own (the words, to the writing guide's rules: S); own (10 s); the window's (the note) |
| 28 | **The skeleton's look**: the window's `SkeletonBlock`, in the pages' skeleton colour (bg-muted), with their 6 px corners.<br>- The bars pulse by the pages' own curve, from full to half and back over 2 s (Tailwind's animate-pulse), a frame each 50 ms. One `Skeleton.Opacity`, `Skeleton.Shade` and `Skeleton.FrameMs` serve both skeletons.<br>- They stand still while Windows' "Animation effects" is off, asked each time the bars are made, as a page asks for its skeleton. They also stand still while the tables were never read (row 29).<br>- They are 24 px tall, as Supabase's loader is (row 12), where the page's six are 16.<br>- They take no focus.<br>Supabase's Advisor bars shimmer instead. Each bar is the border colour, 1.35:1 on Clay light's background. A lighter band, from border-default to background-surface-200, crosses each point of it once a second: the 1,000 px tile moves 2,000 px every 2 s (border-control in dark). Their corners are rounded-sm, 4 px in Tailwind 4.2.4 (`ShimmeringLoader/index.css@86c813ec:2-31`; `index.tsx:16`). A takes the pages' muted colour (1.10:1), their 6 px corners and their pulse instead (q6-supabase).<br>The state's least height, 48 px, is the session's own. | The window's own part (`PageArea.Skeleton`), against Windows' own progress bar (Q6 B), with Supabase's shimmer shown beside them | Q6. A: the window's own drawn part, which joins the profile's approved list at stage 7. It departs from S: the pages' pulse, colour and corners in place of the Advisor's shimmer. B: T, Windows' ProgressBar. |
| 29 | **The tables never read**: "The checks start once the tables are read. They're read again at your next change, and a table that couldn't be read says so on its page." It sits in an Info note with a ×, over still bars named "Waiting to read the tables". The status item says "Waiting to read the tables…". The 10-second wait starts once the tables are read and the list is shown. | The words follow the writing guide:<br>- say what's happening (`copywriting.mdx@86c813ec:174-184`);<br>- say what went wrong, then how to fix it, here what reads the tables again (`:64-73`).<br>The pages' own line under a table's headers: "The table … could not be read" (`RebarXContent.Unread`). The ellipsis is v26's (row 12). The note is the window's banner (ruling 6, #1644 -7973764542). The bars stand still because nothing is under way: the session's own choice. WCAG 2.2's 2.2.2 is met another way: another tab or the closed pane hides the bars, and Windows' "Animation effects" stops them. The wait starts at the list's first showing with the tables read (`FindingsList.cs:67-68`). | own (the words, to the writing guide's rules: S); the window's (the note); own (the still bars) |

## The questions for the owner (draft, for this round's review)

Q2, Q3 and Q4 stand as on sheet 6, and D10 as in round 7's draft. These parts change:

1. **Q1, the rows.**
   - A's costs now read:
     - The open's fill takes 6.9 to 12.2 ms at 1,007 rows and measures no row, as the grid has no window yet. Its first slice runs as a task of its own before the first paint, and measures from the first row for up to 30 ms, so the rows on screen show at their heights. The rest come on the grid's timer, 16 to 24 slices in all. In this capture the longest took 51.5 ms, once (24 ticks, the longest 51.5 ms, the open at 600 × 400). In 3 more runs of the 1,007-row states, the open's longest was 31.6 to 32.9 ms, and no tick took longer than 36.5 ms (Measured).
     - A new width measures them again. In this capture the open's measuring was still running when the pane widened, so it measured 1,099 to 1,118 rows on 24 to 33 ticks.
     - Note 6 asks each row for five parts (`v26.html:919`): the rule's number as in the code, what it found, what the rule checks, its effect if it stands, and its source. A's rows give what was found, the title, and where, the place line, in full. The rule's number shows only where the core's title begins with it (Q4 A). What the rule checks waits for words the checks don't have (#1289 -7973712664). The effect is D8, and the source D9.
     - Once #1595 lands, one K-04 row may be taller than the list at 600 × 400, and its end can't be scrolled to (#1663).
   - C now reads: **C. Concept v26's table,** drawn as v26 draws it (`.ct`, `v26.html:140-141, 695`): the rule's id in bold over its kind; "What it found · what the rule checks", the row's mark and the finding over its Detail in small words; "If it stands"; Source; and a "Go to …" button on each row at v26's small size (`.btn.sm`, `:42`) (q1c, q1c-wide).
     - It needs the widened pane to read. There the rows get 762 logical px at 1100 × 640, where the pane gives them 302: the grid's widths in the log, 1,143 and 453 device px at 150 % (thousand-wide, thousand). In the pane's own width the finding wraps a word or less to a line, and "If it stands" and Source are cut (q1c).
     - Widened, it shows the six rows at 1100 × 640, and two and part of a third at 600 × 400 (q1c-wide).
     - The small line is the finding's Detail. The checks have no words for what a rule checks (#1289 -7973712664).
     - Source stays empty: the checks carry none (D9).
     - Where the core's title begins with its rule and kind (Q4 A), they are said twice: "Z-02" and "Error" in the Rule column, and again in the finding.
     - Its buttons are v26's (D10). It leaves out v26's Accept, as RebarX's checks carry no fixes (IS-22).
2. **Q5 A**: at 1,007 rows its fill takes 6.9 to 12.2 ms and measures no row. The rows are measured in slices (Q1 A).
3. **Q6, while the checks run.**
   - A's departure: Supabase's Advisor bars shimmer. Each bar is the border colour, 1.35:1 on Clay light's background, and a lighter band, the muted colour of A's own bars (1.10:1), crosses each point of it once a second. Their corners are 4 px, where A's are 6 px (`ShimmeringLoader/index.css@86c813ec:2-31`; `index.tsx:16`; Tailwind 4.2.4). A takes the pages' colour, corners and pulse instead (q6-supabase).
   - A's cost: the bars say only that something loads. The status line's "Checking for issues…" says what.
4. **The concept check's introduction.** One difference is matched in the build: the empty words are v26's "No issues.". The status item takes the Success tone when nothing is found, but the window draws that tone as its words alone until #1683 lands, so v26's good dot is not matched (D3). Round 8 matches three more, from the UI lane's read: no line under the last row, the second lines in v26's --fg3, and v26's ellipsis. Q1 and Q2 take in three more: v26's table is Q1 C, v26's type and spacing come with Q1's form, and v26's red pill is Q2 B.
5. **D3, the status line's count.**
   - A, #1599: at none it says "No errors or warnings" with no mark. The item takes the Success tone, which the window draws as its words alone until #1683 lands (empty).
   - B, v26: a dot in the bad colour, then "N error"; at none, a dot in the good colour, then "No errors" (`v26.html:362`).
6. **D8, the effect.** Note 6 asks each row for it: «وأثرها إن بقيت (Error يوقف المخرجات التي يغذيها، وWarning يُبلَّغ وتُصنع المخرجات)» (`v26.html:919`). So v26's way now comes first, and #1599's way is B.
   - **A, recommended. v26: the phrase on every row.** A line under the place, one phrase per kind: "Stops the outputs it feeds", "Reported; the outputs are still made" and "For information" (`SEV`, `v26.html:663`) (d8b). Its reason: note 6 asks for it on each row.
     - The mock names, after an Error's phrase, the outputs it stops, from the finding's Blocks as the core names them: "Stops the outputs it feeds: LongitudinalBars/P4, RingBars/P4, SpiralBars/P4". v26's phrase stops at "feeds".
     - Its cost: a line or two on every row. At 600 × 400 the pane shows one row and most of a second, where the list shows two and part of a third (d8b, list).
     - The build has no phrase today. A adds it at stage 7.
   - **B. #1599, with the phrase in the sign's tooltip.** The same words, in the sign's tooltip and in the row's spoken description, not on the row (d8a). Its reason: the phrase repeats for every row of a kind, and each line costs a row at 600 × 400.
     - Its cost: the tooltip opens only under the pointer, so the phrase isn't on the row, where note 6 asks for it.
7. **D9, the source.** Note 6 asks each row for its source: «ومصدرها» (`v26.html:919`). So v26's way now comes first, and #1599's way is B.
   - **A, recommended. v26: a source for each rule.** v26 gives "Issues.cs" for 11 of its 19 rules, and issue links for the other 8, one of them with ACI 318-19's clauses (`RULES`, `v26.html:663`; the column, `:695`). Its reason: note 6 asks for it.
     - Its cost: the checks carry no source today. A takes v26's for the 19 rules v26 has, and writes one for each of the 8 it lacks: C-01 to C-04, K-04 to K-06 and Z-03. A line on each row, or Q1 C's column, carries it.
   - **B. #1599: no source.** Its reason: a code file's name is nothing the engineer acts on.

## Measured

**Contrast as drawn.** The rows' other colours stand as on sheet 5 (-7970158212). The Detail and the place take their colour this round (`colours.ps1`, from the window's theme objects):

| Look | On the background | On a hovered row |
|---|---|---|
| Clay light | #73726c on #faf9f5, 4.58:1 | #141413 on #efeeea, 15.88:1 |
| Clay dark | #9c9a92 on #262624, 5.38:1 | #9c9a92 on #323230, 4.56:1 |
| Mint light | #696969 on #fdfdfd, 5.40:1 | #696969 on #f3f3f3, 4.95:1 |
| Mint dark | #989a99 on #131413, 6.52:1 | #989a99 on #1e1f1e, 5.84:1 |
| The contrast stand-in | #000000 on #ffffff, 21.00:1 | #ffffff on #0078d7, 4.498:1 |

Clay light's --fg3 holds 4.58:1 on the background. On a hovered row it would be 4.16:1, so it falls to the hover foreground. In a contrast theme the lines take the title's pair: WindowText on Window, and HighlightText on Highlight on a hovered row. The stand-in's 4.498:1 is this machine's default Highlight and HighlightText, the hovered title's pair too, not one of Windows' contrast themes.

The loading bars, read from the checking captures in the packs and from Windows' `.theme` files in its contrast themes (`bars-contrast.py`). They are given at full colour, and at the pulse's lightest point, half over the background:

| Look | The bars on the background | At full colour | At the lightest point |
|---|---|---|---|
| Clay light | #efeeea on #faf9f5 | 1.10:1 | #f4f3ef, 1.05:1 |
| Clay dark | #323230 on #262624 | 1.18:1 | #2c2c2a, 1.08:1 |
| Mint light | #f6f6f6 on #fdfdfd | 1.06:1 | #f9f9f9, 1.04:1 |
| Mint dark | #1a1b1a on #131413 | 1.07:1 | #171817, 1.04:1 |
| this machine's system colours (the stand-in) | #6d6d6d on #ffffff | 5.17:1 | #b6b6b6, 2.03:1 |
| Dusk | #a6a6a6 on #2d3236 | 5.32:1 | #6a6c6e, 2.46:1 |
| Night sky | #a6a6a6 on #000000 | 8.63:1 | #535353, 2.73:1 |
| Aquatic | #a6a6a6 on #202020 | 6.69:1 | #636363, 2.71:1 |
| Desert | #676767 on #fffaef | 5.43:1 | #b3b0ab, 2.08:1 |

The bars carry no words, and the status item says what is happening, so WCAG's 3:1 for graphics doesn't clearly bind them. In a contrast theme, the pulse's in-between colours are blends of GrayText into Window, which aren't Windows' own: #1676.

**The cost,** at 150 % on a hidden desktop shared with other sessions, so the ranges are wide. Every cell is the range across this round's runs. The mock-up's log gives each line (`MockLook`).

| When | Rows | The list's fill, and where it ran | How the set came in | The measuring on the timer: ticks, the longest tick, all of it, on the clock | The longest wait between two ticks | The tab's part of the run: its handler, and with the list's fill | The whole posted run (`Validator.Finish`) | Of which: the table's marks (#1575) |
|---|---|---|---|---|---|---|---|---|
| The open, 307 rows | 307 | 4.9 to 26.1 ms, at the show: the list was hidden when the run came | made the rows again | 5 to 14 ticks, the longest 31.0 to 38.6 ms, 123.1 to 409.4 ms in all, over 207.4 to 836.1 ms | 26.3 to 160.2 ms | 4.9 to 51.5 ms; 4.9 to 51.5 ms | 51.1 to 141.8 ms | 44.3 to 89.5 ms |
| The open, 1,007 rows | 1,007 | 6.9 to 12.2 ms, at the show: the list was hidden when the run came | made the rows again | 16 to 24 ticks, the longest 33.0 to 51.5 ms, 457.2 to 753.3 ms in all, over 743.4 to 1,245.3 ms | 36.7 to 43.6 ms | 6.5 to 8.0 ms; 6.5 to 8.0 ms | 673.4 to 868.4 ms | 665.0 to 858.7 ms |
| An edit of 2 rows, at 307 | 305 | 2.0 to 2.2 ms, inside the validator's run | touched only its rows | none: the set measured its 2 rows in its own task | none; the measuring before it in the same run: 143.3 to 187.2 ms | 9.4 to 15.2 ms; 11.4 to 17.4 ms | 40.4 to 52.1 ms | 25.9 to 33.2 ms |
| An edit of 2 rows, at 1,007, as the open still measures | 1,005 | 12.1 to 21.1 ms, inside the validator's run | made the rows again, the measuring before it unfinished | 16 ticks, the longest 32.3 to 32.6 ms, 454.2 to 467.6 ms in all, over 2,533.3 to 2,535.6 ms | 993.9 to 1,078.6 ms | 8.1 to 20.0 ms; 20.2 to 41.1 ms | 716.5 to 796.0 ms | 688.4 to 746.0 ms |
| A set that takes 1,000 rows away | 10 | 5.3 to 12.0 ms, inside the validator's run | made the rows again, the measuring before it unfinished | 4 to 5 ticks, the longest 31.5 to 32.2 ms, 93.6 to 125.9 ms in all, over 1,309.8 to 1,400.7 ms (the open's measuring unfinished: 149 to 262 rows measured) | 1,125.1 to 1,126.7 ms | 11.6 to 14.6 ms; 16.9 to 26.6 ms | 23.3 to 33.9 ms | 0.5 to 0.8 ms |
| A set that brings 1,000 rows back | 1,007 | 15.0 to 15.9 ms, inside the validator's run | made the rows again | 16 to 19 ticks, the longest 31.7 to 31.9 ms, 441.8 to 559.5 ms in all, over 715.7 to 885.3 ms | 26.7 to 27.3 ms; the measuring before it in the same run: 103.8 to 138.2 ms | 11.5 to 12.9 ms; 27.4 to 27.9 ms | 821.5 to 823.5 ms | 790.3 to 793.3 ms |
| A DPI change at 1,007 rows | 1,007 | 14.4 to 15.5 ms, in the DPI step's own task | made the rows again, the measuring before it unfinished | 17 to 23 ticks, the longest 31.6 to 39.3 ms, 487.6 to 691.2 ms in all, over 824.4 to 1,162.6 ms (the open's measuring unfinished: 1,109 to 1,140 rows measured) | 41.4 to 46.9 ms | 10.7 to 19.5 ms; 10.7 to 19.5 ms | 760.6 to 808.6 ms | 738.6 to 795.3 ms |
| The pane widened at 1,007 rows | 1,007 | 8.6 to 14.2 ms, at the show: the list was hidden when the run came | made the rows again | 24 to 33 ticks, the longest 32.3 to 33.2 ms, 693.2 to 993.8 ms in all, over 1,143.1 to 1,636.6 ms (the open's measuring unfinished: 1,099 to 1,118 rows measured) | 40.1 to 50.0 ms | 7.8 to 17.4 ms; 7.8 to 17.4 ms | 787.8 to 987.1 ms | 768.4 to 976.6 ms |
| Q5 B's open, 1,007 rows (the grid sizes each row) | 1,007 | 1,602.7 to 2,748.1 ms, at the show: the list was hidden when the run came | filled every cell, and the grid sized each row itself | none: the grid sizes each row in the fill | none | 5.0 to 44.5 ms; 5.0 to 44.5 ms | 804.7 to 931.4 ms | 798.1 to 884.4 ms |

Across all 26 timed runs (Clay light in all nine states, and the 307-row open in the other 4 packs, two sizes each, from cap1438r8e.log, cap1438r8f.log):
- The longest tasks are the tables': a call queued on a `TableView` after an edit, up to 1,046.5 ms, and the validator's posted run, up to 1,011.8 ms, in which the table's marks take up to 976.6 ms (#1575).
- The list's longest task of its own is a tick of its measuring, 51.5 ms (the open, 1,007 rows).
- Its longest fill is 26.1 ms (the open, 307 rows). A set's fill runs inside the validator's run.
- Q5 B's fill reaches 2,748.1 ms.

**The open's longest tick, timed again.** In this capture the 1,007-row open at 600 × 400 took 24 ticks, the longest 51.5 ms, over the 50 ms long-task line that the 30 ms budget keeps the slices under. 3 more runs of the 1,007-row states (42 captures) put the open's longest tick at 31.6 to 32.9 ms, and no tick of any of their measurings passed 36.5 ms. It came once in four runs, so it is most likely the shared machine's.

**The press.** `RebarXContent.GoTo` switches the pile type, opens the cell's page, and selects the cell. The mock logs each part, and the whole of the list's `Choose`. Clay light's log holds every state, and the other packs' log holds the press and press-expanded (B optional 2):

| State | Runs | The pile type's switch | The page's opening | The cell's selection | The press in all | The thread held 100 ms or more |
|---|---|---|---|---|---|---|
| A press on the page already open (press), every pack | 10 | 0.0 to 1.5 ms | 0.0 to 0.4 ms | 0.4 to 8.6 ms | not timed in all | no |
| The same, with the pane expanded (press-expanded), every pack | 10 | 0.0 ms | 18.1 to 34.2 ms | 0.4 to 1.9 ms | not timed in all | no |
| V-04 after P3's type is deleted: Cage's first opening, three tables (note-hidden-real) | 2 | 0.0 to 1.2 ms | 111.8 to 370.7 ms | 0.0 to 0.3 ms | 117.0 to 390.0 ms | 118.0 to 394.1 ms |
| V-04 with every type deleted: Cage's first opening, the Pile types table alone (cage-note) | 2 | 0.0 ms | 38.8 to 64.2 ms | 0.0 ms | 45.6 to 71.5 ms | no |
| A row that names no key: Piles' first opening (press-keyless) | 2 | 0.0 ms | 31.5 to 38.2 ms | 0.4 to 0.7 ms | 32.5 to 39.3 ms | no |
| Enter or Space on a row: Piles' first opening (keys-enter, keys-space) | 4 | 0.0 ms | 38.5 to 71.5 ms | 1.4 to 4.6 ms | not timed in all | no |

The page's first opening makes its body, which for Cage is its three tables (`WindowView.cs:586-596`, `RebarXContent.cs:382-386`). That is the window's, filed as #1678. Cage's first opening is 370.7 of the press's 390.0 ms at 1100 × 640, and 111.8 of 117.0 ms at 600 × 400. The rest of the press, the list's own work with the log's lines, is 0.4 to 17.8 ms.

**What the waits between two ticks hold.** It is the window's other work on the same thread, not the list's. The mock-up logs two things. The "held longest" lines name what held the thread longest while each run settled, so they cover the settle only. The "posted action" lines time every posted action of 100 ms or more, so they cover the whole capture: 15 of the 19 runs of 100 ms or more are the opens' (12 of 16 in Clay light's log, 3 of 3 in the other packs').
- The validator's posted run takes 116.1 to 1,011.8 ms. Most of it is the table's marks (#1575). At 307 rows it stays under 100 ms in Clay light's runs. In the other packs it takes 116.1 to 141.8 ms in 3 of their 8 307-row opens.
- After an edit at 1,007 findings, a call queued on a `TableView` takes 845.3 to 1,046.5 ms. It is `TableEdits.Rebind`, which binds the table again and runs its marks with the findings of the run before: 844.9 against 845.3 ms; 960.2 against 960.6 ms; 993.6 against 994.0 ms; 1,046.1 against 1,046.5 ms. It takes 844.9 to 1,046.1 ms at 1,007 findings, 40.5 to 71.6 ms at 307 and 14.1 to 16.3 ms at 10. So an edit at 1,007 findings runs the marks twice (#1575).
- The mock's edit and the edit service's reload take 32.2 to 118.4 ms together, and the reload alone 32.1 to 111.7 ms. The checks run on a background task.
- No key press held the thread for 100 ms or more in the keys walks. Enter and Space on a row open Piles for the first time, in 38.5 to 71.5 ms (the press, above).

1,007 rows is more than any project the repo holds. The largest real project is not in the repo.

**The fixes broken on purpose** (`mutants.py`, from the mbi-review skill, on the committed build; each test run on a hidden desktop):

| The fix broken | What the break does | The test that fails |
|---|---|---|
| `last-row-line-always` (`FindingsList.cs`) | The last row draws its line again. | `FindingsListTests.The_last_row_draws_no_line_under_it_and_a_set_that_moves_the_last_row_paints_both_rows_again` |
| `last-rows-not-painted-again` (`FindingsList.cs`) | A set that moves the last row paints neither row again. | `FindingsListTests.The_last_row_draws_no_line_under_it_and_a_set_that_moves_the_last_row_paints_both_rows_again` |
| `lines-muted-again` (`FindingsList.cs`) | The Detail and the place take `MutedForeground` again. | `FindingsListTests.The_lines_under_a_title_take_concept_v26_s_fg3_and_keep_4_5_to_1_on_a_hovered_row` |
| `lines-graytext-in-contrast` (`FindingsList.cs`) | A contrast theme gives the two lines GrayText. | `FindingsListTests.The_lines_under_a_title_take_concept_v26_s_fg3_and_keep_4_5_to_1_on_a_hovered_row` |
| `three-dots-again` (`RebarXIssuesTab.cs`) | The waiting words end in three dots again. | `IssuesCountTests.The_status_words_for_a_wait_end_in_concept_v26_s_ellipsis` |
| `top-not-kept-at-index` (`FindingsList.cs`) | A set that takes away the first row shown sends the grid back to row 0. | `FindingsListTests.A_set_that_takes_away_the_first_row_shown_keeps_its_index_and_measures_the_rows_there` |

## What the pictures cannot claim

- **gone**, **note-edit** and **note-hidden** force the press's result, so the row is still in its table. The words are the product's (`RebarXIssuesTab.WordsOf`). **note-hidden-real** and **cage-note** are real: the types are deleted through the store, and the checks run again.
- **no-answer** and **keys-no-answer-x** wait 0.4 s, not the product's 10 s, so the capture can draw them.
- **never-read** stands a store that refuses every read in for Excel refusing them, the content's reads included. The tables are never read, as at an open while a cell is being edited. Its status line says "Calculate · inputs changed", as it does at every open: the stamp of a sheet written before is not read back (`RebarXContent.cs:217`).
- These states change the tables through the store and read them again: **tick-fixed**, **tick-none**, **many-edit**, **thousand-edit**, **thousand-cut**, **thousand-grow**, **note-hidden-real** and **cage-note**. That stands in for Excel's live follow, because the gallery's store does not watch.
- **thousand-dpi** calls the list's own DPI step at the gallery's DPI, 144, as a change of screen would. The list makes its rows again and measures them again, at the same width.
- **The keys walks** post each key to the focused control on a hidden desktop, with the cues shown as a key press shows them, and log where the focus goes. They cannot say what Narrator speaks. The words the list announces are checked by tests (`LastAnnouncement`), and so are the bars' names.
- **hover** sets the grid's hot row: a capture has no pointer to move.
- **checking** and **never-read** hold the bars at full colour, and **q6b** is one frame of a moving band. **q6-supabase**'s Supabase panel is drawn by `q6_supabase.py` from Supabase's own CSS, in Clay light's tokens, one frame 1 s into the shimmer. It is not a capture of Supabase.
- **The contrast pictures** are drawn with this machine's system colours, the stand-in. Windows' four contrast themes are measured, not drawn.
- **q1b-detail**'s back and close are pictures, not buttons.
- **q1c**'s "Go to …" buttons are painted by the mock in Windows' button look, and take no press. Its Source column is empty (D9).
- **d8a**'s tooltip is painted by the mock in Windows' tooltip look, on the form under the first row's sign. A real tooltip is a window of its own, which a capture of the form leaves out. **d8b**'s line is the mock's: the build has no effect line (D8).
- **q2c**'s second line is drawn a size smaller than the product's tab names.
- **q4b**'s words are this session's example of B, not #296's.
- **native** and **native-focused** keep the grid's current row selected without the focus. That is the mock's choice. Their current cell is the first column, as Tab and the arrows leave it.
- **The mock-up's settle bound is 6 s,** where the gallery's is 3. Its 1,007-row edits run about 3 s on the clock, most of it the waits above, and 3 s cut one of them short.

**Next:** stage 5 round 8, with two reviewers. Then the owner's page, once a round comes back clean.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
