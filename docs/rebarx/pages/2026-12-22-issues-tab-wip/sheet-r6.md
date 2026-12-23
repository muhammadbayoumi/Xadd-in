**#1438, stage 4 again: the round 6 sheet** (data entry 8, 2026-12-23). It answers stage 5 round 5 (-7971398817).
- The build is `claude/1438-issues-tab` at c57bc4af (PR #1599, draft).
- The mock-up is `mock/1438-issues` at fbfa68c8, and this sheet with its scripts at in the commit that adds this file (`docs/rebarx/pages/2026-12-22-issues-tab-wip/`). It never merges. It merges the build and adds only:
  - the options' looks;
  - the states;
  - the logs that time them.
- The gallery took 296 captures in its hidden run, at 1100 × 640 and 600 × 400 logical px, at 150 %: 118 in Clay light and 178 in the other themes. All 296 are settled.
- They make 125 composed images: Clay light at 75 %, the other themes at 50 %. MBI_MOCK_LOG records no fill or measure that failed in any capture.
- **Not drawn:** 100 % and the 200 % floor (#172: the gallery runs at one scale). Q5's crop is a part of a 150 % capture at its own pixels.

## What round 5 asked, and what changed

A is reviewer A and B is reviewer B, as -7971398817 numbers them. "Test" means the test fails with its fix broken on purpose.

| Round 5 | Now | Picture |
|---|---|---|
| A must 1: the slices still held the window's thread. Each was posted from inside the one before, and WinForms runs a control's posted calls until none is left. | **The slices after the first run on ticks of a timer the grid owns.** Windows hands a timer's message on only once no other message waits. The first slice after the grid gets its window is still posted, so the rows on screen are drawn at their heights from the first paint. Test: a call posted to the form after the measuring begins runs before it ends. With the slices posted again, it sees all 300 rows measured. | thousand, many (log) |
| A should 1: Q6 A's "one loading look" was false: the page's skeleton pulses, and the list's bars stood still. | **The list's three bars pulse by the page skeleton's own curve and frame** (`Skeleton.Opacity`, a frame each 50 ms). They stand still, as the page's do, while Windows' "Animation effects" is off. Q6's words and row 28's class change to match. Tests: the list's, and the window's. | checking (one frame of the pulse) |
| A optional 1: Q5 B's dotted rectangle marks the current cell, not the row. | **Q5 B says so:** the rectangle is the sign's cell, 42 of the row's 302 px of the row. q5-crop shows A's and B's focused row at the capture's own pixels. | q5-crop |
| A optional 2: row 30's class; row 11's cite. | Changed below. | — |
| B should 1: the costs left out logs of the same build. | **The cost table gives every log of this round's capture:** Clay light in nine timed states, and the 307-row open in the other four packs. Each cell is the range across them. | (log) |
| B should 2: a fill ran a measuring slice and a remake of every row in one task, 60 to 120 ms at 1,007 rows. | **The grid runs in virtual mode.** Its rows are the grid's shared rows, and each row's height comes from `RowHeightInfoNeeded` (Microsoft Learn, "Best practices for scaling the Windows Forms DataGridView control").<br>- A remake is a count of rows.<br>- The heights step is one pass with one layout.<br>- A set's own task measures only the rows on screen, 16 at most, and the ticks measure the rest.<br>B's three paths are timed: a set that takes the 1,000 rows away or brings them back, a set that comes while the open still measures, and a DPI change.<br>Tests:<br>- 300 rows stay shared however their heights change. With a row made for each finding, it fails: "0 of 300 rows are shared".<br>- A set's own task measures 16 rows at most. With the cap broken, it measures 299. | thousand-cut, thousand-grow, thousand-edit, thousand-dpi (log) |
| B optional 1: Q4 B's count. | **24 of the 27 rules need words.** Z-03 came with #1501, and K-04 to K-06 already have theirs. | — |
| B optional 2: the overlaps. | **Current below.** #1651, #1626 and #1595 are added, and #1431 and #1516 are named as issues. | — |
| B optional 3: the longest real text, #1595's K-04 suggestion, could make a row taller than the list at 600 × 400. | **Filed as #1663, not drawn.** #1595 is open, so its words are not on the build's base. The row is drawn once #1595 merges. | — |
| B optional 4: the never-read words cite a fix they don't give; the picture shows what the product wouldn't; two wording leftovers. | **The note says what reads the tables again:** "The checks start once the tables are read. They're read again at your next change, and a table that couldn't be read says so on its page."<br>- The mock-up refuses the content's own reads too. So the picture shows each table as could not be read, and no counts.<br>- `SideTab.CountWords`' example is now "checks failed".<br>- A tick of the measuring that throws says "Some rows couldn't be sized, and their words may be cut. They're sized again after your next change to the tables." The rows stand updated, so it says only their heights. A fill's own throw still says the list couldn't be updated.<br>Test: a tick that throws says only the heights, and keeps the rows. | never-read |
| Round 6's own capture: one tick held the last slice and the heights' pass together, 51.2 ms at 1,005 rows, over the 50 ms the slice's 30 stays under. | **The heights take a tick of their own,** after the last slice, and that tick measures nothing. Test: no tick both measures rows and gives every row its height. With the fix broken, one tick measured 300 rows and gave the heights. | (log) |
| B optional 5: edge cases, and the posted slice's flag when the grid's window goes. | **On the loss of the grid's window, the flag is cleared and the timer stops.**<br>Tests:<br>- A set or a new width that comes while the rows are measured ends with every row at its height, at the width shown.<br>- A list closed while its rows are measured stops, with nothing thrown. | — |

## The overlaps, and the order the PRs land in

- **#1431** (issue; `SideTab.cs`, `SidePaneParts.cs`): it lands first, then main is merged in again. My change there is only the count, the sign and the tab's name.
- **#1651** (PR, draft; #1299 part c, Cage's pile-type row): its mock-up becomes its build at its stage 7. It conflicts with this build in four files (`git merge-tree`, today):
  - `RebarXContent.cs`;
  - `ShellHost.cs`;
  - `WindowView.cs`;
  - the gallery's `RebarXScenarios.cs`.
  
  Whichever lands second merges the other in.
- **#1626** (PR, draft; #1556): it conflicts in the gallery's `RebarXScenarios.cs` only.
- **#1595** (PR, draft; #1447, K-04's suggestion): no file in common. Its longest words are #1663's.
- **#1607** (merged): Q3's answer applies to its Checks column too. #1646 (issue) then has its cell call `Counts`.
- **#1516** (issue; #887, `SidePaneParts.cs`): it lands after #1438. Its session is told when #1438 merges.
- **#1630, #1519, #1562 and #1515** have merged and are in the build.
- **Main** has moved 76 commits since the build last merged it. It merges in with no conflict (`git merge-tree`, today), and is merged again at stage 7.

## The reference sheet

These rows stand as before:
- **As in round 1** (-7957193458): 2 and 21.
- **As in round 2** (-7960308231): 6 and 18.
- **As in round 3** (-7964060466): 4, 4a, 4b, 8, 9, 10 and 23.
- **As in round 4** (-7967021155): 4c, 5a, 5b, 7, 14, 19a, 19b, 20a, 20b and 22.
- **As in round 5** (-7970158212): 1, 3, 13, 15, 17, and 24 to 27.

These rows change, and row 31 is new:

| # | Element | Reference | Class |
|---|---|---|---|
| 11 | **The empty state**: "No issues detected", centred. | Supabase's heading (`EmptyAdvisor.tsx@86c813ec:24`), in the window's empty state (#903) | S (the words), the window's (the state) |
| 12 | **Before the first run**: three bars named "Checking for issues", where Supabase's `GenericSkeletonLoader` puts its three: p-4, space-y-2, the second 3/4 wide, the third 1/2. The status item says "Checking for issues...". The bars pulse as the page's skeleton does (row 28). | Where and how many: `AdvisorPanelBody.tsx@86c813ec:65-71`. The words: `copywriting.mdx@86c813ec:174-184`. | S (the place, the count and the words), Q6 (the look) |
| 16 | **The count's words**: "1 error · 2 warnings". A count of none is left out ("2 warnings"), and both at none say "No errors or warnings". | `Counts` (row 30) | as row 30 |
| 28 | **The skeleton's look**: the window's `SkeletonBlock` in the pages' skeleton colour.<br>- The bars pulse by the pages' own curve, from full to half and back over 2 s (Tailwind's animate-pulse), a frame each 50 ms.<br>- They stand still while Windows' "Animation effects" is off, as the pages' do.<br>- They are 24 px tall, as Supabase's loader (py-3), where the page's six are 16.<br>- They take no focus.<br>The state's least height, 48 px, is the session's own. | The window's own part (`PageArea.Skeleton`, `Skeleton.Opacity`), against Windows' own progress bar (Q6 B) | Q6. A: the window's own drawn part, which joins the profile's approved list at stage 7. B: T, Windows' ProgressBar. |
| 29 | **The tables never read**: "The checks start once the tables are read. They're read again at your next change, and a table that couldn't be read says so on its page." It sits in an Info note with a ×, over the skeleton. The status item says "Waiting to read the tables...". The 10-second wait starts once the tables are read. | The words:<br>- `copywriting.mdx@86c813ec:174-184`: say what's happening.<br>- `:64-73`: what went wrong, then how to fix it, here what reads the tables again.<br>The pages' own line under a table's headers: "The table … could not be read" (`RebarXContent.Unread`). | S (the words), own (the note) |
| 30 | **The counts' words** (`Counts`): "N errors" and "N warnings", joined by " · ".<br>- Grouped in one culture ("1,234").<br>- A count of none is left out ("2 warnings").<br>- Both at none say "No errors or warnings".<br>One helper serves the tab's sign, its spoken name and the status line. | The plural words as Supabase's linter tabs write them (`LintPageTabs.tsx@86c813ec:29, 34, 48`). The grouping as the rows' own numbers are ("12,000 mm", `IssueWords.cs:116`). | S (the plural words); own (the singular, a count of none left out, and "No errors or warnings") |
| 31 | **A tick of the measuring that throws**: "Some rows couldn't be sized, and their words may be cut. They're sized again after your next change to the tables.", in the list's note. The rows stand as the set made them. The error is logged. | `copywriting.mdx@86c813ec:64-73`: what went wrong, then what comes next. | own (the note), S (the words' order). Not drawn: a test throws it. |

## The questions for the owner (draft, for this round's review)

Q2 and Q3 stand as on sheet 5. These parts change:

1. **Q1, the rows.** A's second cost now reads:
   - Each row's words are measured to find its height. At 1,007 rows:
     - the open's own task measures only the rows on screen, 6.4 to 11.7 ms ms;
     - the rest are measured on 16 to 17 ticks of the grid's timer, none longer than 31.7 ms;
     - a new width measures them again, on 22 to 27 ticks (Measured).
4. **Q4, the titles' words.** B's cost now reads: B reopens the word plan the owner paused. RebarX alone has 24 rules to word:
   - C-01 to C-04;
   - F-01;
   - K-01 to K-03;
   - P-01 to P-07;
   - S-01;
   - V-01 to V-05;
   - Z-01 to Z-03.
   
   K-04 to K-06 have their words (#1447). Every later module adds its own.
5. **Q5, how the rows are drawn.**
   - **A:** at 1,007 rows its fill takes 6.4 to 11.7 ms ms, and its measuring runs on the grid's ticks (Q1 A).
   - **B:** the focused row shows its focus only once Windows shows focus cues, after Tab or Alt. Then the grid draws its dotted rectangle on the current cell, which is the sign's cell, 42 of the row's 302 px of the row (native-focused; q5-crop at the capture's own pixels).
     - Before that, only the selection's fill marks the row, at 1.09 to 1.18:1 on the page (Measured). So B doesn't meet the owner's ring rule.
     - The grid sizes every row itself: at 1,007 rows its fill takes 1,243.1 to 1,295.9 ms ms in one task (thousand-native). That is a freeze the review profile doesn't allow (`mbi-review-profile.md:73-86`). So B would have to measure its rows itself, a tick at a time, as A does.
6. **Q6, while the checks run.** (Round 4, A must 2; round 5, A should 1.)
   - **A, recommended:** the pages' skeleton colour, radius and pulse, in the three bars of Supabase's Advisor panel, where a page shows six (checking). The bars are 24 px, 8 px apart and 16 px in from the edges (`AdvisorPanelBody.tsx@86c813ec:65-71`).
     - **Its reason:** one loading look across the window. The list's bars pulse as the pages' do, by the same curve and frame, and both stand still while Windows' "Animation effects" is off.
     - **Its cost:** the bars say only that something loads. The status line's "Checking for issues..." says what.
   - **B:** Windows' own progress bar in its marquee style, a band that moves while the checks run (q6b, every pack). Its height is the control's own: 23 px at 100 %. Its costs:
     - Windows draws it in its own colours in every pack (q6b in Clay dark, Mint dark and the contrast stand-in).
     - It is a second loading look beside the pages' pulsing bars.

## Measured

**Contrast as drawn:** the table stands as on sheet 5 (-7970158212). No colour changed this round. The bars' pulse is a fill over the page, and no words are drawn on it.

**The cost,** at 150 % on a hidden desktop shared with other sessions, so the ranges are wide. Every cell is the range across this round's runs. The mock-up's log gives each line (`MockLook`).

| When | Rows | The list's fill, its own task | How the set came in | The measuring on the timer: ticks, the longest tick, all of it, on the clock | The longest wait between two ticks | The whole posted run (`Validator.Finish`) | Of which: the table's marks (#1575) |
|---|---|---|---|---|---|---|---|
| The open, 307 rows | 307 | 3.9 to 8.7 ms | made the rows again | 5 to 7 ticks, the longest 31.0 to 32.3 ms, 123.0 to 161.0 ms in all, over 196.9 to 315.6 ms | 20.9 to 51.3 ms | 37.8 to 77.5 ms | 30.1 to 64.8 ms |
| The open, 1,007 rows | 1,007 | 6.4 to 11.7 ms | made the rows again | 16 to 17 ticks, the longest 31.5 to 31.7 ms, 439.6 to 492.1 ms in all, over 716.4 to 849.5 ms | 25.1 to 50.5 ms | 655.4 to 677.6 ms | 637.6 to 661.6 ms |
| An edit of 2 rows, at 307 | 305 | 2.2 to 2.4 ms | touched only its rows | none: the set measured its 2 rows in its own task | none | 41.6 to 59.9 ms | 26.5 to 47.7 ms |
| An edit of 2 rows, at 1,007, as the open still measures | 1,005 | 10.8 to 18.2 ms | made the rows again, the measuring before it unfinished | 15 ticks, the longest 31.4 ms, 413.8 to 428.4 ms in all, over 2,191.2 to 2,352.5 ms | 919.1 to 988.6 ms | 609.3 to 688.6 ms | 578.3 to 657.0 ms |
| A set that takes 1,000 rows away | 10 | 5.5 to 8.1 ms | made the rows again, the measuring before it unfinished | 4 ticks, the longest 31.0 to 31.6 ms, 92.7 to 93.7 ms in all, over 1,107.7 to 1,145.7 ms | 928.0 to 973.9 ms | 24.8 to 28.6 ms | 0.5 to 0.7 ms |
| A set that brings 1,000 rows back | 1,007 | 19.8 to 19.9 ms | made the rows again | 16 ticks, the longest 31.3 to 32.5 ms, 440.4 to 462.1 ms in all, over 743.9 to 783.3 ms | 31.0 to 45.6 ms | 772.6 to 821.0 ms | 741.4 to 777.5 ms |
| A DPI change at 1,007 rows | 1,007 | 11.9 to 18.6 ms | made the rows again, the measuring before it unfinished | 18 to 19 ticks, the longest 31.4 to 32.3 ms, 518.2 to 552.6 ms in all, over 871.3 to 970.9 ms | 38.2 to 38.6 ms | 747.8 to 778.0 ms | 740.6 to 762.0 ms |
| The pane widened at 1,007 rows | 1,007 | 7.7 to 8.8 ms | made the rows again | 22 to 27 ticks, the longest 32.0 to 32.3 ms, 644.1 to 783.5 ms in all, over 1,042.1 to 1,270.5 ms | 32.7 to 34.7 ms | 670.4 to 849.0 ms | 658.9 to 831.0 ms |
| Q5 B's open, 1,007 rows (the grid sizes each row) | 1,007 | 1,243.1 to 1,295.9 ms | filled every cell, and the grid sized each row itself | none: the grid sizes each row in the fill | none | 691.5 to 747.1 ms | 680.5 to 734.5 ms |

Across all 26 timed runs (Clay light in all nine states, and the 307-row open in the other 4 packs, two sizes each, from cap1438r6e.log, cap1438r6f.log), the list's longest task is a fill of 19.9 ms (a set that brings 1,000 rows back), and its longest tick 32.5 ms (a set that brings 1,000 rows back). Q5 B's fill reaches 1,295.9 ms. The longest task in the same runs is the table's marks, 831.0 ms (#1575).

**Before this round's two fixes.**
- **The cap (27c8dbbe).** A run at ef9a4d77 gave a set's own task 35 to 42 ms at 1,007 rows, with a whole 30 ms slice in it. Now the set's own task measures only the rows on screen, and the ticks have the slice's time.
- **The heights' tick (c57bc4af).** A run at 1f0c201e had one tick of 51.2 ms that held the last slice and the heights' pass. Now the heights come on a tick of their own.

**What the waits between two ticks hold.** It is the window's other work on the same thread, not the list's. A log the mock-up adds (1f0c201e) names what held the thread longest in each run, and each posted action of 100 ms or more:
- The validator's posted run takes 609.3 to 849.0 ms at 1,007 rows. Most of it is the table's marks (#1575). At 307 rows it stays under the log's 100 ms.
- In the cut and the edit, a call a `TableView` posts to itself takes 828.7 to 897.6 ms. That is filed as #1669.
- The mock's edit and the edit service's reload take 35.3 to 72.7 ms. The checks run on a background task.
- No key press held the thread for 100 ms or more in the keys walks. In the run before, at 1f0c201e, Enter on a row held it once for 121.1 ms. Enter goes to the row's place, so the page switches to Piles and its cell is selected (keys-enter). This round doesn't time the page's switch apart.

1,007 rows is more than any project the repo holds. The largest real project is not in the repo.

## What the pictures cannot claim

- **gone**, **note-edit** and **note-hidden** force the press's result, so the row is still in its table. The words are the product's (`RebarXIssuesTab.WordsOf`). **note-hidden-real** and **cage-note** are real: the types are deleted through the store, and the checks run again.
- **no-answer** and **keys-no-answer-x** wait 0.4 s, not the product's 10 s, so the capture can draw them.
- **never-read** stands a store that refuses every read in for Excel refusing them, the content's reads included. The tables are never read, as at an open while a cell is being edited. Its status line says "Calculate · inputs changed", as it does at every open: the stamp of a sheet written before is not read back (`RebarXContent.cs:212`).
- These states change the tables through the store and read them again: **tick-fixed**, **tick-none**, **many-edit**, **thousand-edit**, **thousand-cut**, **thousand-grow**, **note-hidden-real** and **cage-note**. That stands in for Excel's live follow, because the gallery's store does not watch.
- **thousand-dpi** calls the list's own DPI step at the gallery's DPI, 144, as a change of screen would. The list makes its rows again and measures them again, at the same width.
- **The keys walks** post each key to the focused control on a hidden desktop, with the cues shown as a key press shows them, and log where the focus goes. They cannot say what Narrator speaks. The words the list announces are checked by tests (`LastAnnouncement`).
- **hover** sets the grid's hot row: a capture has no pointer to move.
- **checking** is one frame of the bars' pulse, and **q6b** one frame of a moving band.
- **The contrast pictures** are drawn with this machine's system colours, the stand-in. Windows' four contrast themes are measured, not drawn.
- **q1b-detail**'s back and close are pictures, not buttons.
- **q2c**'s second line is drawn a size smaller than the product's tab names.
- **q4b**'s words are this session's example of B, not #296's.
- **native** and **native-focused** keep the grid's current row selected without the focus. That is the mock's choice.
- **The mock-up's settle bound is 6 s,** where the gallery's is 3. Its 1,007-row edits run about 3 s on the clock, most of it the waits above, and 3 s cut one of them short.

**Next:** stage 5 round 6, with two reviewers. Then the owner's page, once a round comes back clean.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
