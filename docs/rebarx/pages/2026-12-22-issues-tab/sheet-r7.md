**#1438, stage 4 again: the round 7 sheet** (data entry 8, 2026-12-23). It answers stage 5 round 6 (-7975363923) and lands the concept check's two changes (ruling 6, #1644 -7973764542).
- The build is `claude/1438-issues-tab` at 81cbc734 (PR #1599, draft). It holds main at 1d965897.
- The mock-up is `mock/1438-issues` at 6c9da473, and this sheet with its scripts in the commit that adds this file (`docs/rebarx/pages/2026-12-22-issues-tab-wip/`). It never merges. It merges the build and adds only:
  - the options' looks;
  - the states;
  - the logs that time them.
- The gallery took 296 captures in its hidden run, at 1100 × 640 and 600 × 400 logical px, at 150 %: 118 in Clay light and 178 in the other themes. All 296 are settled.
- They make 125 composed images: Clay light at 75 %, the other themes at 50 %. MBI_MOCK_LOG records no fill or measure that failed in any capture.
- **The bars hold still at full colour in every picture,** as the window's gallery holds the page's skeleton. So no picture shows a frame of the pulse. Tests hold the pulse.
- **Not drawn:** 100 % and the 200 % floor (#172: the gallery runs at one scale). q5-crop and q6-supabase are parts of 150 % captures at their own pixels.

## What round 6 asked, and what changed

A is reviewer A and B is reviewer B, as -7975363923 numbers them. "Test" means the test fails with its fix broken on purpose.

| Round 6 | Now | Picture |
|---|---|---|
| A should 1: the list's pulse copied the page's frame and shade, and asked Windows' setting only when the window made the list. The tests held only the timer. | **One pulse in the window.** `PageArea`'s `Skeleton` holds the frame (`FrameMs`, now internal) and the shade (`Shade`, new), and both skeletons draw with them.<br>- The list asks Windows' "Animation effects" each time it makes its bars, as a page asks for its skeleton. The window passes its question, not its answer.<br>- The frame's note gives the true change per 50 ms frame: 2.5 % of full on average, 4.2 % at most.<br>- #941, the plan for the skeleton's one home, is told (-7974945529).<br>Tests:<br>- The bars at 1,000 ms are `Shade`'s colour of that moment, half the skeleton colour over the background.<br>- The setting turned off between two bars of one list stills the second. | checking |
| A should 2: while the tables were never read, the bars pulsed and said "Checking for issues", and no check ran. | **The bars stand still and are named "Waiting to read the tables",** as the status item says. Once the tables are read, the bars are made again. They then pulse where Windows animates, under "Checking for issues". So a pulse always means a check runs (WCAG 2.2, 2.2.2).<br>Test: with Windows' animation on, the never-read bars stand still under that name, then pulse once the tables are read. | never-read |
| A should 3: departures from Supabase's Advisor panel had dropped out of rows 11, 12 and 28, and Q6. | **Rows 11, 12 and 28, and Q6, say them again.**<br>- `ShimmeringLoader` is cited for the bars' count, widths, height and gap.<br>- q6-supabase draws a frame of Supabase's shimmer beside A and B.<br>- Row 11 says why the icon and the second line go. | q6-supabase |
| A should 4: rows 6 and 7 came out wrong from the merge script, which skipped round 2's "6, 7". | **Rows 6 and 6a are restated, and row 7 is folded into row 2.** `full_sheet.py`:<br>- reads a row of several numbers;<br>- stops on a row it can't read;<br>- drops a marker where the element changed. | — |
| B should 1: the sheet left out this round's press holds, 135.9 and 170.6 ms. | **The press is timed apart** (Measured). Cage's first opening is most of it: 132.4 of the press's 137.6 ms at 1100 × 640, and 84.4 of 89.4 ms at 600 × 400.<br>That cost is the window's, filed as #1678. | (log) |
| A optional 1: Q5's crop was measured through the gallery's marker, and its two halves showed different findings. | **q5-crop is taken again.** Both halves show Z-02, and no marker lies on the pane's edge. B's dotted rectangle is 44.7 of the row's 302 px. | q5-crop |
| A optional 2: rows 12 and 29 classed the proposal's words as Supabase's. Row 30 left out the joiner and the grouping, and gave "No errors or warnings" to `Counts`. | Changed below. | — |
| A optional 3: the bars' colours weren't measured. In a contrast theme the pulse blends colours that aren't Windows' own, and the pictures caught frames of the pulse. | **The bars' contrast is measured below.** The blend predates #1599, so it goes to the owner as #1676. The pictures hold the bars at full colour. | (table) |
| A optional 4: Q6 A's reason left out the tables' still blocks. | **Q6 A's reason now says "the pages' loading look",** and names #941 for the tables' blocks. | — |
| A optional 5: small text faults. | **Fixed:**<br>- "ms ms" and the doubled "of the row" are gone (`fill7.py`).<br>- The checking words' note cites `copywriting.mdx@86c813ec:174-184`.<br>- The bars' note names `PageArea`'s `Skeleton`.<br>- The frame's reason is corrected where the frame now lives. | — |
| B optional 1: the cost table said less than the logs in six places. | **The table now:**<br>- says where each fill ran;<br>- keeps every measuring's wait;<br>- marks a measuring that took over the open's;<br>- gives the tab's part of the run.<br>The summary names the tables' long tasks, and the edit and the reload are given together. | (log) |
| B optional 2: the TableView's long call was likely the table's marks, in `TableEdits.Rebind`. | **It is.** Each long hold is one rebind: 940.7 against 941.1 ms; 1,022.6 against 1,022.9 ms; 1,048.8 against 1,049.2 ms; 1,015.1 against 1,015.5 ms.<br>#1669 is folded into #1575 (-7975211277, -7975211843). The sheet says "a call queued on a `TableView`", and that the log covers the settle only. | (log) |
| B optional 3: an emptied list could tick forever after a new width. | **A slice that measures nothing says so,** so the timer stops.<br>Test: two rows, an edit, an empty set and a new width end with the timer stopped. | — |
| B optional 4: a set's own task measured from the old top row, and before the scroll bar came. A window made again posted its first slice twice. | **Fixed:**<br>- The set's own task measures from the row the grid will show first.<br>- It measures the rows on screen again when the set brings the scroll bar or takes it away.<br>- A grid window made again keeps its posted slice counted.<br>Tests, one each. | — |
| B optional 5: the note that rows couldn't be sized, at one row, and after every row was sized. | **At one row it says "The row couldn't be sized, so its words may be cut. It's sized again after your next change to the tables."** The note goes once every row is sized.<br>Test: one row's note, then gone after a new width sizes it. | — |
| B optional 6: the overlaps and main were out of date. | **Main (1d965897) is merged in, with all three usings kept** (8a94375c). The overlaps below are current. thousand-edit is timed again after the merge. | (log) |
| B optional 7: Q1 A didn't say #1663's risk. | **Q1 A's costs now say it.** | — |
| B optional 8: "ms ms", and row 6's round. | **Both fixed:** `fill7.py`, and row 6 is restated. | — |
| The concept check (#1644; ruling 6, -7973764542). | **Fixed:**<br>- The empty state says v26's "No issues." (row 11).<br>- The status item takes the Success tone when nothing is found. The window draws that tone as neutral, words alone (`StatusLine.KindOf`). Test: the counts' test asserts the tone.<br>The other states keep the window's skeleton, banner and empty state. | empty |

Each fix of the build has a test. The fixes were broken on purpose in two batches, and every test failed with its own fix broken: 8 in the first and 3 in the second. Platform passes 3,673 of 3,674 (1 skipped), and RebarX.UI 739 of 739, with main merged in.

## The overlaps, and the order the PRs land in

- **#1431** (issue; `SideTab.cs`, `SidePaneParts.cs`): it has no PR yet. If it lands first, main is merged in again. My change there is only the count, the sign and the tab's name.
- **#1651** (PR, draft; #1299 part c, Cage's pile-type row): at 92f554c6 it conflicts with this build in the same four files (`git merge-tree`, today):
  - `RebarXContent.cs`;
  - `ShellHost.cs`;
  - `WindowView.cs`;
  - the gallery's `RebarXScenarios.cs`.
  
  Whichever lands second merges the other in.
- **#1665** (PR, draft; #1377 task 3): it changes `TableView.cs`, where this build adds `GoTo`. It merges with this build without a conflict (`git merge-tree`, 7f3c4f0e). Whichever lands second merges main in and runs CI and its tests again.
- **#1595** (PR, draft; #1447, K-04's suggestion): no file in common with this build. Its longest words are #1663's.
- **#941** (issue): the skeleton's one home. This build adds `Skeleton.Shade` and makes `Skeleton.FrameMs` internal. The tables' still blocks stay #941's.
- **#1676, #1678** (issues, filed this round): the pulse's blend in a contrast theme, and a page's first opening. Both are the window's, and both predate #1599.
- **#1607 and #1626** have merged, and are in the build through main. On main, each change of the tables recomputes the result columns, and this round's edits are timed with that.
- **#1646** (issue): the Checks cell words its counts with `Counts`, after Q3.
- **#1516** (issue; #887, `SidePaneParts.cs`): it lands after #1438. Its session is told when #1438 merges.
- **Main** is 1d965897, merged in at 8a94375c. Nothing has landed on main since. It is merged again at stage 7.

## The reference sheet

These rows stand as before:
- **As in round 1** (-7957193458): 21.
- **As in round 2** (-7960308231): 18.
- **As in round 3** (-7964060466): 4, 4a, 4b, 8, 9, 10 and 23.
- **As in round 4** (-7967021155): 4c, 5a, 5b, 14, 19a, 19b, 20a, 20b and 22.
- **As in round 5** (-7970158212): 1, 3, 13, 15, 17, 24, 25, 26 and 27.

These rows change, and row 6a is new:

| # | Element | Reference | Class |
|---|---|---|---|
| 2 | **The tab's count**: the errors and the warnings after "Issues", in the sidebar's count sign. It has none before the first run, and none at 0. Its box is as wide as the count, 24 px at least. The tab's spoken name says what it counts: "Issues, 1 error, 2 warnings". | The sidebar's approved sign (B1b, `PageTree.cs:31-36`, #1027; profile §7). Each look on the strip is a new exception the owner approves (profile §3). Supabase writes its counts as words (`LintPageTabs.tsx@86c813ec:24-53`). The concept draws a red pill (`v26.html:118`). | Q (Q2, Q3) |
| 6 | **The title in full**, wrapping, 12 px, in the foreground colour. | Supabase cuts it to one line (`AdvisorPanelBody.tsx@86c813ec:131`), because its row opens a detail view. Here a row goes to its cell, so the list is the only place the words can be read. | Q (Q1) |
| 6a | **The Detail and the place**, under the title, wrapping, 12 px, in the muted colour. | Supabase shows the detail only in its detail view (`AdvisorPanelHeader.tsx@86c813ec:21-67`). The window has no detail view. | Q (Q1) |
| 7 | **The tab's count**, as row 2 has it. | Row 2. | folded into row 2 |
| 11 | **The empty state**: "No issues.", centred, in the window's empty state, with no icon and no second line. | The words are concept v26's (`v26.html:698`), which ruling 6 (#1644 -7973764542) puts in the window's empty state. Supabase's empty Advisor panel has three parts (`EmptyAdvisor.tsx@86c813ec`):<br>- an icon, TextSearch (`:45`);<br>- the heading "No issues detected" (`:24`, `:47`);<br>- a second line, "Congrats! There are no issues detected" (`:39`, `:48`).<br>The icon and the second line go, as v26 shows the words alone, in plain type with no tone (IS-27). v26 is the content's floor (#1644). | v26 (the words; #1644), the window's (the state). It departs from S: no icon and no second line. |
| 12 | **Before the first run**: three bars named "Checking for issues". The status item says "Checking for issues...". The bars pulse as the page's skeleton does (row 28).<br>- They stand 16 px in from the pane's edges.<br>- They are 24 px tall and 8 px apart.<br>- The first is full width, the second 3/4 and the third 1/2. | Where: `AdvisorPanelBody.tsx@86c813ec:65-71` (`GenericSkeletonLoader`, p-4: the 16 px). How many, how wide, how tall and how far apart: `ShimmeringLoader/index.tsx@86c813ec:16` (py-3: 24 px) and `:32-38` (three bars, full, 3/4 and 1/2, space-y-2: 8 px). The words follow the writing guide: say what's happening (`copywriting.mdx@86c813ec:174-184`). | S (the place, the count, the widths and the sizes), own (the words, to the writing guide's rules: S), Q6 (the look) |
| 16 | **The count's words**: "1 error · 2 warnings". A count of none is left out ("2 warnings"). When both are none, the tab shows no count, and the status item says "No errors or warnings". | `Counts` (row 30). The status item's own words at none (`RebarXIssuesTab.cs:44`). | as row 30; own (the status item's words at none) |
| 28 | **The skeleton's look**: the window's `SkeletonBlock`, in the pages' skeleton colour (bg-muted), with their 6 px corners.<br>- The bars pulse by the pages' own curve, from full to half and back over 2 s (Tailwind's animate-pulse), a frame each 50 ms. One `Skeleton.Opacity`, `Skeleton.Shade` and `Skeleton.FrameMs` serve both skeletons.<br>- They stand still while Windows' "Animation effects" is off, asked each time the bars are made, as a page asks for its skeleton. They also stand still while the tables were never read (row 29).<br>- They are 24 px tall, as Supabase's loader is (row 12), where the page's six are 16.<br>- They take no focus.<br>Supabase's Advisor bars shimmer instead. A lighter band, from border-default to background-surface-200, slides across each bar every 2 s (border-control in dark). Their corners are rounded-sm (`ShimmeringLoader/index.css@86c813ec:2-31`; `index.tsx:16`). A takes the pages' colour, corners and pulse instead (q6-supabase).<br>The state's least height, 48 px, is the session's own. | The window's own part (`PageArea.Skeleton`), against Windows' own progress bar (Q6 B), with Supabase's shimmer shown beside them | Q6. A: the window's own drawn part, which joins the profile's approved list at stage 7. It departs from S: the pages' pulse, colour and corners in place of the Advisor's shimmer. B: T, Windows' ProgressBar. |
| 29 | **The tables never read**: "The checks start once the tables are read. They're read again at your next change, and a table that couldn't be read says so on its page." It sits in an Info note with a ×, over still bars named "Waiting to read the tables". The status item says "Waiting to read the tables...". The 10-second wait starts once the tables are read. | The words follow the writing guide:<br>- say what's happening (`copywriting.mdx@86c813ec:174-184`);<br>- say what went wrong, then how to fix it, here what reads the tables again (`:64-73`).<br>The pages' own line under a table's headers: "The table … could not be read" (`RebarXContent.Unread`). The bars stand still because nothing is under way: WCAG 2.2, 2.2.2, lets a loading animation run only while work is. | own (the words, to the writing guide's rules: S); own (the note); own (the still bars, after WCAG 2.2.2) |
| 30 | **The counts' words** (`Counts`): "N errors" and "N warnings", joined by " · ".<br>- Grouped in one culture ("1,234").<br>- A count of none is left out ("2 warnings"). When both are none, it gives no words.<br>One helper serves the tab's sign, its spoken name and the status line. | The plural words as Supabase's linter tabs write them (`LintPageTabs.tsx@86c813ec:29, 34, 48`). The joiner as Supabase's Advisor panel writes one (`AdvisorPanel.utils.ts@86c813ec:142`). The grouping as the rows' own numbers are ("12,000 mm", `IssueWords.cs:116`). | S (the plural words, the joiner); own (the singular, a count of none left out, the grouping) |
| 31 | **A tick of the measuring that throws**, in the list's note:<br>- at many rows: "Some rows couldn't be sized, and their words may be cut. They're sized again after your next change to the tables.";<br>- at one row: "The row couldn't be sized, so its words may be cut. It's sized again after your next change to the tables."<br>The note goes once a later measuring sizes every row, as a new width does. The rows stand as the set made them, and the error is logged. | The writing guide: what went wrong, then what comes next (`copywriting.mdx@86c813ec:64-73`). | own (the note and the words, to the writing guide's rules: S). Not drawn: a test throws it. |

## The questions for the owner (draft, for this round's review)

Q2, Q3 and Q4 stand as on sheet 6. The owner's page also carries the concept check's differences 3, 8, 9 and 10, and v26's table as Q1 C (state 3, -7973731594). These parts change:

1. **Q1, the rows.** A's costs now read:
   - Each row's words are measured to find its height. At 1,007 rows:
     - the open's own task measures only the rows on screen, from the first row shown, in 6.1 to 6.7 ms;
     - the rest are measured on 16 to 18 ticks of the grid's timer, none longer than 32.3 ms;
     - a new width measures them again. In this capture the open's measuring was still running when the pane widened, so it measured 1,127 to 1,147 rows on 23 to 27 ticks (Measured).
   - Once #1595 lands, one K-04 row may be taller than the list at 600 × 400, and its end can't be scrolled to (#1663).
5. **Q5, how the rows are drawn.**
   - **A:** at 1,007 rows its fill takes 6.1 to 6.7 ms, and its measuring runs on the grid's ticks (Q1 A).
   - **B:** the focused row shows its focus only once Windows shows focus cues, after Tab or Alt. Then the grid draws its dotted rectangle on the current cell, here the sign's: 44.7 of the row's 302 px (native-focused; q5-crop, Z-02 in both halves).
     - After a click on the words, a key press would put the rectangle around the words' cell. That case isn't captured.
     - Before the cues show, only the selection's fill marks the row, at 1.09 to 1.18:1 on the page (sheet 5). So B doesn't meet the owner's ring rule.
     - The grid sizes every row itself: at 1,007 rows its fill takes 1,117.9 to 1,211.3 ms in one task (thousand-native). That is a freeze the review profile doesn't allow (`mbi-review-profile.md:73-86`). So B would have to measure its rows itself, a tick at a time, as A does.
6. **Q6, while the checks run.** (Round 4, A must 2; round 5, A should 1; round 6, A should 3 and optional 4.)
   - **A, recommended:** the pages' skeleton colour, corners and pulse, in the three bars of Supabase's Advisor panel, where a page shows six (checking).
     - The bars are 24 px tall and 8 px apart, and full, 3/4 and 1/2 wide (`ShimmeringLoader/index.tsx@86c813ec:16`, `:32-38`).
     - They stand 16 px in from the edges (`AdvisorPanelBody.tsx@86c813ec:65-71`).
     - **Its reason:** the pages' loading look. The list's bars pulse as the pages' do, by the same curve, frame and shade. Both stand still while Windows' "Animation effects" is off. The tables' own blocks stand still while they load, and #941 plans to make them pulse.
     - **Its departure:** Supabase's Advisor bars shimmer. A lighter band slides across each bar every 2 s, in the border colours, and their corners are smaller (`ShimmeringLoader/index.css@86c813ec:2-31`). A takes the pages' colour, corners and pulse instead (q6-supabase, beside A and B).
     - **Its cost:** the bars say only that something loads. The status line's "Checking for issues..." says what.
   - **B:** Windows' own progress bar in its marquee style, a band that moves while the checks run (q6b, every pack). Its height is the control's own: 23 px at 100 %. Its costs:
     - Windows draws it in its own colours in every pack (q6b in Clay dark, Mint dark and the contrast stand-in).
     - It is a second loading look beside the pages' pulsing bars.

## Measured

**Contrast as drawn:** for the rows, the table stands as on sheet 5 (-7970158212). The loading bars are measured now (`bars-contrast.py`). They are read from the checking captures in the packs, and from Windows' `.theme` files in its contrast themes. They are given at full colour, and at the pulse's lightest point, half over the background:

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

The bars carry no words, and the status item says what is happening, so WCAG's 3:1 for graphics doesn't clearly bind them. In a contrast theme, the pulse's in-between colours are blends of GrayText into Window, which aren't Windows' own. The page's skeleton draws the same blend today, so it goes to the owner as #1676.

**The cost,** at 150 % on a hidden desktop shared with other sessions, so the ranges are wide. Every cell is the range across this round's runs. The mock-up's log gives each line (`MockLook`).

| When | Rows | The list's fill, and where it ran | How the set came in | The measuring on the timer: ticks, the longest tick, all of it, on the clock | The longest wait between two ticks | The tab's part of the run: its handler, and with the list's fill | The whole posted run (`Validator.Finish`) | Of which: the table's marks (#1575) |
|---|---|---|---|---|---|---|---|---|
| The open, 307 rows | 307 | 3.5 to 7.9 ms, at the show: the list was hidden when the run came | made the rows again | 5 to 8 ticks, the longest 31.0 to 31.8 ms, 121.9 to 203.4 ms in all, over 203.2 to 351.2 ms | 26.0 to 40.6 ms | 5.8 to 14.6 ms; 5.8 to 14.6 ms | 39.2 to 96.6 ms | 31.4 to 82.1 ms |
| The open, 1,007 rows | 1,007 | 6.1 to 6.7 ms, at the show: the list was hidden when the run came | made the rows again | 16 to 18 ticks, the longest 32.0 to 32.3 ms, 459.9 to 512.1 ms in all, over 763.6 to 809.9 ms | 26.8 to 31.0 ms | 7.1 to 7.7 ms; 7.1 to 7.7 ms | 758.6 to 844.5 ms | 749.6 to 834.7 ms |
| An edit of 2 rows, at 307 | 305 | 1.9 to 2.0 ms, inside the validator's run | touched only its rows | none: the set measured its 2 rows in its own task | none; the measuring before it in the same run: 124.2 to 151.9 ms | 7.3 to 11.5 ms; 9.2 to 13.5 ms | 37.2 to 41.1 ms | 23.9 to 24.6 ms |
| An edit of 2 rows, at 1,007, as the open still measures | 1,005 | 12.0 to 13.3 ms, inside the validator's run | made the rows again, the measuring before it unfinished | 15 to 17 ticks, the longest 31.5 to 31.7 ms, 427.2 to 482.0 ms in all, over 2,532.6 to 2,631.8 ms | 1,048.8 to 1,119.3 ms | 5.6 to 10.5 ms; 18.9 to 22.5 ms | 773.2 to 797.4 ms | 746.5 to 767.7 ms |
| A set that takes 1,000 rows away | 10 | 5.8 to 7.8 ms, inside the validator's run | made the rows again, the measuring before it unfinished | 4 ticks, the longest 31.1 ms, 92.5 to 92.8 ms in all, over 1,248.9 to 1,336.9 ms (the open's measuring unfinished: 232 to 243 rows measured) | 1,085.7 to 1,138.0 ms | 7.5 to 16.5 ms; 15.3 to 22.3 ms | 22.4 to 27.5 ms | 0.5 to 0.7 ms |
| A set that brings 1,000 rows back | 1,007 | 18.9 to 22.5 ms, inside the validator's run | made the rows again | 16 ticks, the longest 31.3 to 31.5 ms, 439.0 to 456.6 ms in all, over 707.3 to 744.2 ms | 25.4 to 26.0 ms; the measuring before it in the same run: 104.6 to 115.9 ms | 6.2 to 11.5 ms; 25.1 to 34.0 ms | 870.0 to 1,036.7 ms | 832.4 to 1,005.9 ms |
| A DPI change at 1,007 rows | 1,007 | 12.6 to 15.6 ms, in the DPI step's own task | made the rows again, the measuring before it unfinished | 18 to 19 ticks, the longest 31.9 to 32.5 ms, 525.0 to 549.7 ms in all, over 893.3 to 900.6 ms (the open's measuring unfinished: 1,114 to 1,142 rows measured) | 38.3 to 40.8 ms | 9.0 to 11.0 ms; 9.0 to 11.0 ms | 772.6 to 847.9 ms | 760.6 to 834.5 ms |
| The pane widened at 1,007 rows | 1,007 | 5.9 to 7.9 ms, at the show: the list was hidden when the run came | made the rows again | 23 to 27 ticks, the longest 32.5 to 32.6 ms, 675.3 to 817.0 ms in all, over 1,113.3 to 1,344.0 ms (the open's measuring unfinished: 1,127 to 1,147 rows measured) | 34.9 to 47.6 ms | 4.9 to 6.9 ms; 4.9 to 6.9 ms | 787.4 to 834.3 ms | 780.7 to 825.6 ms |
| Q5 B's open, 1,007 rows (the grid sizes each row) | 1,007 | 1,117.9 to 1,211.3 ms, at the show: the list was hidden when the run came | filled every cell, and the grid sized each row itself | none: the grid sizes each row in the fill | none | 7.3 to 10.9 ms; 7.3 to 10.9 ms | 861.2 to 888.9 ms | 848.5 to 871.7 ms |

Across all 26 timed runs (Clay light in all nine states, and the 307-row open in the other 4 packs, two sizes each, from cap1438r7e.log, cap1438r7f.log):
- The longest tasks are the tables': a call queued on a `TableView` after an edit, up to 1,049.2 ms, and the validator's posted run, up to 1,036.7 ms, in which the table's marks take up to 1,005.9 ms (#1575).
- The list's longest task of its own is a tick of its measuring, 32.6 ms (the pane widened at 1,007 rows).
- Its longest fill is 22.5 ms (a set that brings 1,000 rows back). A set's fill runs inside the validator's run.
- Q5 B's fill reaches 1,211.3 ms.

**The press,** timed apart this round (B should 1). `RebarXContent.GoTo` switches the pile type, opens the cell's page, and selects the cell. The mock logs each part, and the whole of the list's `Choose`:

| State | The pile type's switch | The page's opening | The cell's selection | The press in all | The thread held 100 ms or more |
|---|---|---|---|---|---|
| A press on the page already open (press) | 0.0 to 2.4 ms | 0.0 to 0.6 ms | 0.7 to 12.3 ms | not timed in all | no |
| The same, with the pane expanded (press-expanded) | 0.0 ms | 18.5 to 19.4 ms | 0.4 to 0.6 ms | not timed in all | no |
| V-04 after P3's type is deleted: Cage's first opening, three tables (note-hidden-real) | 0.0 to 0.8 ms | 84.4 to 132.4 ms | 0.0 to 0.2 ms | 89.4 to 137.6 ms | 140.5 ms |
| V-04 with every type deleted: Cage's first opening, the Pile types table alone (cage-note) | 0.0 ms | 33.3 to 49.8 ms | 0.0 ms | 38.9 to 57.1 ms | no |
| A row that names no key: Piles' first opening (press-keyless) | 0.0 ms | 31.4 to 38.9 ms | 0.5 to 0.9 ms | 32.4 to 40.2 ms | no |
| Enter or Space on a row: Piles' first opening (keys-enter, keys-space) | 0.0 ms | 33.4 to 49.3 ms | 0.9 to 2.6 ms | not timed in all | no |

The page's first opening makes its body, which for Cage is its three tables (`WindowView.cs:586-596`, `RebarXContent.cs:382-386`). That is the window's, so it is filed as #1678. The rest of the press, the list's own work with the log's lines, is 0.4 to 7.3 ms.

**What the waits between two ticks hold.** It is the window's other work on the same thread, not the list's. A log the mock-up adds names what held the thread longest while each run settled, and each posted action of 100 ms or more. It covers the settle only: the capture builds, covers and shows the form before that, so the opens' own runs aren't in it.
- The validator's posted run takes 758.0 to 1,036.7 ms at 1,007 rows. Most of it is the table's marks (#1575). At 307 rows it stays under 100 ms.
- After an edit at 1,007 findings, a call queued on a `TableView` takes 941.1 to 1,049.2 ms. It is `TableEdits.Rebind`, which binds the table again and runs its marks with the findings of the run before. It takes 940.7 to 1,048.8 ms at 1,007 findings, 54.3 to 54.6 ms at 307 and 11.4 to 21.6 ms at 10. So an edit at 1,007 findings runs the marks twice (#1575; #1669 folded into it).
- The mock's edit and the edit service's reload take 30.8 to 89.5 ms together, and the reload alone 30.7 to 88.2 ms. The checks run on a background task.
- No key press held the thread for 100 ms or more in the keys walks. Enter and Space on a row open Piles for the first time, in 33.4 to 49.3 ms (the press, above).

1,007 rows is more than any project the repo holds. The largest real project is not in the repo.

## What the pictures cannot claim

- **gone**, **note-edit** and **note-hidden** force the press's result, so the row is still in its table. The words are the product's (`RebarXIssuesTab.WordsOf`). **note-hidden-real** and **cage-note** are real: the types are deleted through the store, and the checks run again.
- **no-answer** and **keys-no-answer-x** wait 0.4 s, not the product's 10 s, so the capture can draw them.
- **never-read** stands a store that refuses every read in for Excel refusing them, the content's reads included. The tables are never read, as at an open while a cell is being edited. Its status line says "Calculate · inputs changed", as it does at every open: the stamp of a sheet written before is not read back (`RebarXContent.cs:212`).
- These states change the tables through the store and read them again: **tick-fixed**, **tick-none**, **many-edit**, **thousand-edit**, **thousand-cut**, **thousand-grow**, **note-hidden-real** and **cage-note**. That stands in for Excel's live follow, because the gallery's store does not watch.
- **thousand-dpi** calls the list's own DPI step at the gallery's DPI, 144, as a change of screen would. The list makes its rows again and measures them again, at the same width.
- **The keys walks** post each key to the focused control on a hidden desktop, with the cues shown as a key press shows them, and log where the focus goes. They cannot say what Narrator speaks. The words the list announces are checked by tests (`LastAnnouncement`), and so are the bars' names.
- **hover** sets the grid's hot row: a capture has no pointer to move.
- **checking** and **never-read** hold the bars at full colour, and **q6b** is one frame of a moving band. **q6-supabase**'s Supabase panel is drawn by `q6_supabase.py` from Supabase's own CSS, in Clay light's tokens, one frame 1 s into the shimmer. It is not a capture of Supabase.
- **The contrast pictures** are drawn with this machine's system colours, the stand-in. Windows' four contrast themes are measured, not drawn.
- **q1b-detail**'s back and close are pictures, not buttons.
- **q2c**'s second line is drawn a size smaller than the product's tab names.
- **q4b**'s words are this session's example of B, not #296's.
- **native** and **native-focused** keep the grid's current row selected without the focus. That is the mock's choice. Their current cell is the first column, as Tab and the arrows leave it.
- **The mock-up's settle bound is 6 s,** where the gallery's is 3. Its 1,007-row edits run about 3 s on the clock, most of it the waits above, and 3 s cut one of them short.

**Next:** stage 5 round 7, with two reviewers. Then the owner's page, once a round comes back clean.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
