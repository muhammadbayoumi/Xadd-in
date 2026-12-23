**#1438, stage 4 again: the round 5 sheet** (data entry 8, 2026-12-23). It answers stage 5 round 4 (-7968548309).
- The build is `claude/1438-issues-tab` at 2da8bc2c (PR #1599, draft).
- The mock-up is `mock/1438-issues` at b4e01f99, and this sheet with its scripts in the commit that adds this file (`docs/rebarx/pages/2026-12-22-issues-tab-wip/`). It never merges. It merges the build and adds only the options' looks and the states.
- The gallery took 290 new captures in its hidden run, at 1100 × 640 and 600 × 400 logical px, at 150 %: 112 in Clay light and 178 in the other themes, on the final build. All 290 are settled.
- They make 125 composed images: Clay light at 75 %, the other themes at 50 %. MBI_MOCK_LOG records no fill or measure that failed in any capture.
- **Not drawn:** 100 % and the 200 % floor (#172: the gallery runs at one scale).

## What round 4 asked, and what changed

A is reviewer A and B is reviewer B, as -7968548309 numbers them. "Test" means the test failed on the code before the fix (be3b3691); "test, passing" means it passed there too.

| Round 4 | Now | Picture |
|---|---|---|
| A must 1, B must 1: the no-answer note's × does nothing | The × closes the note until the list's state changes: the first set, a Check again, or the tables read. A theme or DPI remake keeps it closed. The skeleton stays under it, and the focus the × held goes to the rows, else to the Issues tab's button (`FocusLeft`). Test. | no-answer, keys-no-answer-x |
| A must 2: the skeleton's look lacks the owner's approval | It is put to the owner as Q6, beside Windows' own progress bar. Row 12 no longer claims Supabase's shimmer: the bars sit where `GenericSkeletonLoader` puts its three, and the window draws them still (rows 12 and 28). | checking, q6b (every pack) |
| A should 1: Q5 B's focus | native-focused is drawn with the focus cues shown, as a key press shows them: the grid's own dotted rectangle on the current cell. Without the cues, B shows the focused row only by its selection fill, at 1.09 to 1.18:1 on the page (Measured), so it doesn't meet the owner's ring rule. The kept selection is open to both options: A could draw it too. Q5 says both. | native-focused (every pack) |
| A should 2: q1b-detail shows "The list couldn't be updated" | The mock's detail set AutoScroll before Go to cell existed, and the layout that set off threw. Go to cell is now made first. The gallery writes any fill or measure that fails to MBI_MOCK_LOG, and this round's log has none. | q1b-detail |
| A should 3: rows 1, 3, 11, 13 and 17 | Reclassed in the reference sheet below. | — |
| B should 1: Version 0 looks like the checks running | Told apart at once. While the tables were never read, the list says "The checks start once the tables are read. A table that couldn't be read says so on its page." in a closable Info note over the skeleton, and the status item says "Waiting to read the tables...". The 10-second wait starts only once they are read: the tab follows the edit service's first read (`ModelChanged`). Tests: the list's, and RebarX's over a real `EditService` whose store refuses every read, then reads. | never-read |
| B should 2: the cost of the posted measure and a tick | A set touches only the rows that came, went or changed height, while the rows kept stay in order and 16 rows or fewer are touched; any other set makes the rows again in one pass (`Rows.AddRange`), each row's height set before it joins the grid. The rows are measured once the grid has its window, at its width, never before, and a slice at a time: each slice is a message of its own, starts at the rows on screen, and stops once it has spent 30 ms measuring words (under the 50 ms from which the W3C's Long Tasks API counts a task as long; the 30 is the session's own). The rows on screen take their heights as they are measured; once every row is, the rows take theirs in one more message. An update or a remake uses only heights already measured. A measure that throws is logged and said. Tests: one finding added to 300 keeps the 300 row objects; the rows are measured after the handle and once; 300 rows with no time to spend are measured one a slice, each once at each width. Timed below. | thousand, thousand-wide, thousand-edit, thousand-native (log) |
| B should 3: one count helper | `Counts`: grouped in the invariant culture ("1,234" on every machine), a count of none left out ("2 warnings", not "0 errors · 2 warnings"), and "No errors or warnings" when both are none. The tab's sign, its spoken name and the status line call it. Tests, under four cultures. The sidebar's ungrouped sign (`PageTree.cs:278`) and #1607's Checks cell are filed as #1646. | counts, thousand |
| B should 4: Q3 A's cost | Stated: on the samples the tab counts 3 of the list's 6 rows. | list |
| A optional 1: the fallback focus | When the control that held the focus goes, the focus goes to the rows first, then to the Issues tab's button. Test, passing: Windows already gave the focus to the rows when the banner went. | keys-check-again (log) |
| A optional 2: MockSelectedMarks | It takes Ink's test: a mark keeps its colour where it reads 3:1 on the selection, else takes the hover foreground. The stale comment is gone. | native-focused |
| A optional 3: the stand-in's hovered ring | It reads **4.4989** (#1564), as the cell below the ring's row does. | Measured |
| A optional 4: row 24's source | `copywriting.mdx@86c813ec:174-184`, the guide's loading states. | — |
| A optional 5: row 27's class | M, once its mandate row lands in stage 7. | — |
| A optional 6: a test of `FocusOpenTab` | Left for stage 7's UI Automation tests: it needs a shown window. The keys walks log it now: Space on Check again, and Space on the note's ×. | keys-check-again, keys-no-answer-x (log) |
| A optional 7: a hovered row in Mint light and the contrast theme | Drawn in every pack. | hover |
| B optional 1: the failed words list checks they can't vouch for | They list no checks: "RebarX's checks failed, so this lists only what reading the tables found." and "RebarX's checks failed. Reading the tables found nothing wrong." Bar sizes' V-01, run as the table is read, is part of what reading found. Tests. | failed-values, failed-none |
| B optional 2: the spoken name says the failure last | First: "Issues, checks failed, 1 error listed". Test. | (log) |
| B optional 3: the Cage note names no type | Left: the note is said when Pile types holds no type, so there is no type it could name. The hidden-row note names the row. | cage-note |
| B optional 4: the overlaps | Current below. | — |
| B optional 5: the dropped runs | Included in the cost table. The thousand-edit picture is no longer cited. | — |
| B optional 6: numbers in Q1, Q2, Q4 and Q5 | Added to each. | — |
| B optional 7 (round 3's 7): note-hidden from a real state | Drawn from real edits. P3 deleted from Pile types: its zones get V-04, and choosing one says the hidden-row note. Every type deleted: Cage shows Pile types in place of its zones, and choosing a zone says the Cage note. | note-hidden-real, cage-note |

## The overlaps, and the order the PRs land in

- #1431 (`SideTab.cs`, `SidePaneParts.cs`): it lands first, then main is merged in again. My change there is only the count, the sign and the tab's name.
- #1607 (#1378 part 2, `RebarXContent.cs`, `RebarXResults.cs`): it changes what runs on a model change, and I don't touch `OnModelChanged`. Q3's answer applies to its Checks column too. #1646 then has its cell call `Counts`.
- #1630: merged 2026-12-22 and merged into the build (e5518069) with no conflict. It changed `TableView.cs`, whose `GoTo` the Issues tab calls; the tab's tests pass on it.
- #1516 (#887, `SidePaneParts.cs`): it lands after #1438. Its session is told when #1438 merges.
- #1519, #1562 and #1515 have merged and are in the build.

## The reference sheet

Rows 2, 5 to 10, 14, 16, 18 to 23 stand as in round 4 (-7967021155) or before. These rows change, and rows 29 and 30 are new. "The window's" marks a part the window already has, whose own study holds its classes:

| # | Element | Reference | Class |
|---|---|---|---|
| 1 | **The Issues tab** in D1, after Drawing. | D1 is a native `ToolStrip` (W-S6 part 4, #900). Its place is the owner's choice, «Issues tab, side pane (Recommended)» (#870 -7918982260), and concept v26 puts Issues after Drawing. | T (the strip), owner (its place) |
| 3 | **The pane's header** (D2): the open tab's name and its menu, unchanged. | W-S6 part 4 (#900) | the window's |
| 11 | **The empty state**: "No issues detected", centred. | Supabase's heading (`EmptyAdvisor.tsx@86c813ec:23`), in the window's empty state (#903) | S (the words), the window's (the state) |
| 12 | **Before the first run**: three bars where Supabase's `GenericSkeletonLoader` puts its three (p-4, space-y-2; the second 3/4 wide, the third 1/2), named "Checking for issues". The status item says "Checking for issues...". The window draws the bars still: Supabase's `ShimmeringLoader` moves. | Where and how many: `AdvisorPanelBody.tsx@86c813ec:65-71`. The words: `copywriting.mdx@86c813ec:174-184`. | S (the place, the count and the words), Q6 (the look) |
| 13 | **The checks failed**: a StopsWork banner at the top of the list, with Check again: "RebarX's checks failed, so this lists only what reading the tables found." With nothing listed: "RebarX's checks failed. Reading the tables found nothing wrong." The status item says "Issue checks failed". | Supabase shows an error there, not an empty list (`AdvisorPanelBody.tsx@86c813ec:73-83`). | S (an error shown), own (its words, its banner and Check again) |
| 15 | **The tab's spoken name** (`SideTab.CountWords`): "Issues, 1 error, 2 warnings"; a count of none left out, as in "Issues, 2 warnings"; when the checks failed, the failure first: "Issues, checks failed, 1 error listed", or "Issues, checks failed" with nothing listed. | WCAG 2.2 4.1.2 | G, once its gap row lands in stage 7 |
| 17 | **#1447's notices**, K-04 to K-06: Info rows, each with its Detail. | Agreed with #1447's session (-7954962310, -7955409977) | own |
| 24 | **Waiting for the first answer**: after 10 seconds, a note that the checks are taking long. Its × closes it until the list's state changes. The skeleton stays under it, and nothing is offered to press (row 25). | Words: `copywriting.mdx@86c813ec:174-184`. The 10 seconds: the session's own, from Nielsen 1993. | S (words), own (10 s) |
| 25 | **The note, not a failure**: the Info kind and no button, as the run goes on and a press would only start it again from nothing. Check again starts no timer: its button stays unpressable until the answer comes. The focus the × held goes to the rows, else to the Issues tab's button. | The proposal's own (round 3, B should 1 and 2; round 4, both musts) | own |
| 26 | **The focus when what held it goes** (the last row, a banner's button, the note's ×): to the rows the list still shows, else to the Issues tab's button in D1, which names where the focus was. The empty state is said. | The proposal's own: the pane's Tab order runs D3, D2, D1 (#1612), so "the next control" is the pane's header. | own |
| 27 | **The ring on the current row** whenever the list has the keyboard's focus, whether or not Windows shows focus cues. | The owner's ring rule (#149 -7800403240), as the strips and the canvas draw it | M, once its mandate row lands in stage 7 |
| 28 | **The skeleton's look**: the window's `SkeletonBlock` (rounded-md), drawn still, as the page's skeleton is; it takes no focus. Supabase's `ShimmeringLoader` is rounded-sm and moves (`ShimmeringLoader/index.tsx@86c813ec:16`). The state's least height, 48 px, is the session's own. | The window's part, against Windows' own progress bar | Q6 |
| 29 | **The tables never read**: "The checks start once the tables are read. A table that couldn't be read says so on its page." in an Info note with a ×, over the skeleton. The status item says "Waiting to read the tables...". The 10-second wait starts once the tables are read. | Words: `copywriting.mdx@86c813ec:174-184` (say what's happening) and `:64-73` (what went wrong, then what to do). The pages' own line under a table's headers: "The table … could not be read" (`RebarXContent.Unread`). | S (words), own (the note) |
| 30 | **The counts' words** (`Counts`): "N errors" and "N warnings" joined by " · ", grouped in one culture ("1,234"), a count of none left out ("2 warnings"), and "No errors or warnings" when both are none. One helper for the tab's sign, its spoken name and the status line. | Each count's words as Supabase's linter tabs say them (`LintPageTabs.tsx@86c813ec:20-48`); the grouping as the rows' own numbers are ("12,000 mm", `IssueWords.cs:116`). Leaving a count of none out is the proposal's own. | S (the words), own (a count of none left out) |

## The questions for the owner (draft, for this round's review)

1. **Q1, the rows.**
   - **A, recommended:** the full title, then the Detail and the place line, each wrapped (list). Its reason: every row shows in full what was found and where, at the smallest size, with nothing behind a press (axis 8: nothing that identifies a row is cut at the smallest size). Its costs:
     - At 600 × 400 the pane shows 2 rows and part of a third, where B shows 4 rows and part of a fifth (list and q1b).
     - Each row's words are measured to find its height. At 1,007 rows the open measures them in 16 slices at 1100 × 640 and 20 at 600 × 400, none longer than 33.5 ms, and a new width measures them again (Measured).
     - It departs from Supabase's row in rows 4b and 4c.
   - **B:** Supabase's cut rows, with a badge on Error rows and a detail view opened from a row (q1b, q1b-detail). One line a row, so nothing is measured. Its costs:
     - A title or a place longer than the line shows in full only in the detail.
     - The detail repeats the title under Issue. Supabase's header is the rule's title, its Issue the instance's words, and its Description the rule's (`LintDetail.tsx@86c813ec:63-70`; `AdvisorPanel.utils.ts@86c813ec:110-139`). RebarX's checks have no rule-level title or description.
     - The badges and the Entity chip are drawn, so choosing B approves drawn exceptions.
     - At 600 × 400 the detail scrolls to reach Description and Go to cell (q1b-detail).
     - The mock draws the back and close as pictures. The build would make them buttons: Escape closes the detail, and the focus goes back to the row. That is not drawn.
   - **C:** concept v26's table (q1c, q1c-wide). Its costs:
     - It needs the widened pane to read: there the rows get 762 logical px at 1100 × 640, where the pane gives them 302: the grid's width in the log, 1,143 and 453 device px at 150 % (thousand-wide, thousand).
     - The checks carry no source, so Source stays empty.
     - The header says "What it found": the checks have no rule-level words. A rule is described only in the core's comments (`Issues.cs:172`: "Z-02, Error: a pile type has no longitudinal or no spiral zones").
     - In the pane's own width, "If it stands" is cut: Z-02's reads "Stops the outputs it feeds:" without the outputs.
     - Where the core's title begins with its rule and kind (Q4 A), the kind is said twice.
     - It drops v26's fifth column of fixes, as RebarX's checks carry none.
     - Like A's place line, the Rule column leaves out the tables' own check ids, and any rule the title already begins with.
   - B and C need rule-level words, which #296's paused plan would write.
2. **Q2, the tab's count.** Every look but D is drawn by the window on the strip's native button, so choosing A, B or C approves a drawn exception (profile §3). The pictures are on today's strip. #1431 redraws the strip's fonts first, and the looks are drawn again after it lands.
   - **A, recommended:** the sidebar's sign, extending B1b's approved sign (#1027) to the strip (list). Its cost: the drawn exception goes beyond B1b's to the strip. A four-digit count widens its box past B1b's 24 px, to "1,004"'s own width (thousand).
   - **B:** the concept's red pill (q2b). In dark it measures 2.39:1 (Clay) and 2.36:1 (Mint), under 4.5:1.
   - **C:** Supabase's count in words under the name (q2c). On the open tab its words measure 4.16:1 in Clay light, under 4.5:1. At 600 × 400 it pushes Drawing into the » overflow. In a contrast theme C's mock draws its own title in the hover foreground on the open tab, so it escapes #1564's fault, which A's and D's titles still show.
   - **D:** the count in the button's own text, drawn by the strip like any title (q2d). Its benefit: nothing on the strip is drawn by the window, so it needs no exception. Its cost: the count reads as part of the name, "Issues 3", in the strip's one colour.
3. **Q3, what the tab counts.** The same answer applies to the Checks column on Pile types (#1378 part 2, PR #1607), which counts Errors and Warnings as built: one answer, two places.
   - **A, recommended:** Errors and Warnings (list). This is the proposal's own. Its reason: these are the kinds that ask the engineer to act. An Error stops the outputs it feeds; a Warning is reported, and the outputs are still made (the product's own kinds, as concept v26's words put them). Info asks nothing. Its cost: on the samples the tab counts 3 of the list's 6 rows; the 3 Info rows are listed and not counted.
   - **B:** all three kinds, as Supabase's lint page counts errors, warnings and suggestions (`LintPageTabs.tsx@86c813ec:20-48`), called "info" as the rows call it (q3b). Its costs: the tab's number then counts rows that ask nothing. Its longest status, "1 error · 2 warnings · 3 info", cuts Calculate's start at 600 × 400 (#1576).
   - **C:** Errors only, as Supabase's entry point marks only ERROR lints and critical signals (`AdvisorButton.tsx@86c813ec:33-37, 78-90`) (q3c). Its cost: a workbook with only Warnings shows no count on the tab, and the status's tone is neutral (q3c-stock: 0 errors and 2 warnings). Warnings are then said only in the status's words and in the list.
4. **Q4, the titles' words.**
   - **A, recommended:** the checks' words as they are, until #296's word plan resumes (#296 -7689945061). Its cost: the rows show the core's raw item words, with field names and raw data. Examples: "problem cage, cutOff -2.5, toe -14.5, ... bottomCover 75) and 3 more cells", "length2 14100.000000000002", and "field PileCount, value empty, min 0, max 100000, whole true" (list, native, q1c, counts). The raw double is #1508, a fix that doesn't wait for Q4.
   - **B:** words written for the window now, rule by rule. q4b shows three of them: Z-02, P-05 and P-07. Its cost: B reopens the word plan the owner paused. RebarX alone has 26 rules to word: C-01 to C-04, F-01, K-01 to K-06, P-01 to P-07, S-01, V-01 to V-05, Z-01 and Z-02. Every later module adds its own.
5. **Q5, how the rows are drawn.**
   - **A, recommended:** drawn by the window inside the native grid (list). The exception goes beyond B1b's: B1b's drawing, plus four keys (Enter, Space, Home and End) and the cell's accessible object (its name, description and action). Its costs: the window owns the rows' painting and measuring, the ring, and the contrast rule (Ink). Its benefits: one look with the window's banners, a hover, and the ring on the current row whenever the list has the focus (row 27). At 1,007 rows its fill takes 34.9 and 37.9 ms, and its measuring runs in slices (Q1 A).
   - **B:** the grid's own drawing, one colour per cell, at row 4's spacing of 12 by 16 (native, native-focused). The grid hands the selected row's sign and chevron over as A's Ink draws them (`CellFormatting`), with no drawing of ours. Its costs:
     - The same four keys and the same accessible object are replaced as in A.
     - There is no hover, and the words are one colour per cell.
     - The focused row shows its focus only once Windows shows focus cues, after Tab or Alt, as the grid's dotted rectangle (native-focused). Before that, only the selection's fill marks it, at 1.09 to 1.18:1 on the page (Measured), so B doesn't meet the owner's ring rule.
     - The grid sizes every row itself: at 1,007 rows its fill takes 1,706.3 and 1,465.5 ms in one task (thousand-native). That is a freeze the review profile doesn't allow (`mbi-review-profile.md:73-86`), so B would have to measure its rows itself, a slice at a time, as A does.
     The kept selection, which shows the current row with or without the focus, is the mock's choice in B; A could draw it too.
6. **Q6, while the checks run.** (Round 4, A must 2.)
   - **A, recommended:** the window's skeleton bars, drawn still (checking): three bars of 24 px, 8 px apart, 16 px in from the edges, where Supabase's Advisor panel shows its loader (`AdvisorPanelBody.tsx@86c813ec:65-71`). Its reason: one loading look across the window, as the pages show the same bars while a table loads. Its cost: nothing moves while the checks run. The status line's "Checking for issues..." is what says they run.
   - **B:** Windows' own progress bar in its marquee style, a band that moves while the checks run (q6b, every pack). Its height is the control's own: 23 px at 100 %. Its costs: Windows draws it in its own colours in every pack (q6b in Clay dark, Mint dark and the contrast stand-in), and it is a second loading look beside the pages' bars.

## Measured

**Contrast as drawn.** The packs' colours are read from the theme objects (`colours.ps1`), and Windows' four contrast themes from their `.theme` files (`hc-contrast.py`). The WCAG 2.2 ratio is not rounded, and a **bold** value fails. The stand-in is the contrast theme drawn on this machine, whose system colours are Windows' default ones, not a contrast theme's. In a contrast theme the window's Focus is WindowText, its Hover is Highlight, and its HoverForeground is HighlightText.

| What | Clay light | Clay dark | Mint light | Mint dark | Dusk | Night sky | Aquatic | Desert | Stand-in | Needs |
|---|---|---|---|---|---|---|---|---|---|---|
| The ring on the current row (Focus on Background) | 6.75 | 7.81 | 4.67 | 8.12 | 12.95 | 21.00 | 16.29 | 10.43 | 21.00 | 3 |
| The ring on a hovered row (A's Ink: Focus where it reads, else the hover foreground) | 6.12 | 6.62 | 4.28 | 7.27 | 7.33 | 7.96 | 7.89 | 7.00 | 4.4989 | 3 |
| A hovered or selected row's words, and the count on the open tab (HoverForeground on Hover) | 15.88 | 12.20 | 18.59 | 14.32 | 7.33 | 7.96 | 7.89 | 7.00 | **4.4989** (#1564) | 4.5 |
| Q5 B's focused row without the cues: its selection fill on the page (Hover on Background) | **1.1020** | **1.1801** | **1.0909** | **1.1168** | 6.80 | 11.81 | 11.17 | 7.27 | 4.4989 | 3 |
| Q5 B's Warning sign on its selected row, kept as drawn (WarningText on Hover) | 7.62 | 5.39 | **2.80** | 6.21 | **1.91** | **1.78** | **1.46** | **1.44** | 4.67 | 3 |
| Q5 B's chevron on its selected row, kept as drawn (InactiveForeground on Hover) | 4.16 | 4.56 | 4.95 | 5.84 | **1.28** | **1.37** | **1.67** | **1.34** | **1.15** | 3 |

With Ink's test (A optional 2), each of Q5 B's marks on the selected row keeps the value in its row above where that passes, and takes the hover foreground's where it fails, so every one is 3:1 or more in every look. In round 4 the stand-in's cell for the hovered ring read 4.67, the ring's colour before Ink's swap; in a contrast theme Ink always takes the hover foreground, so it is 4.4989, which passes 3:1. Q5 B's focus fill is a 3:1 measure of a focus indicator, WCAG 2.2 1.4.11: with the cues shown, the grid draws its dotted rectangle instead, which Windows draws in the cell's own colours. The rows round 2, round 3 and round 4 measured stand. Q2 C's words on the open tab are still 4.16:1 in Clay light.

**The cost**, at 150 % on a hidden desktop; the machine was shared with other sessions, so the ranges are wide. Each round 5 cell gives two runs, 1100 × 640 first, then 600 × 400. Round 4's row is kept for comparison, with the two runs round 4 left out (B optional 5).

| When | Rows | The whole posted run (`Validator.Finish`) | Of which: the table's marks (#1575) | The list's fill | The list's measuring, posted after the fill in messages of its own |
|---|---|---|---|---|---|
| Round 4: an edit with the tab open | 1,006 | 1,326.1 and 2,895.3 ms (1100 × 640); 1,126.1 and 1,408.9 ms (600 × 400) | 789.3 and 810.6 ms | 500.1 and 2,052.7 ms; 332.8 and 607.3 ms | (inside the fill) |
| The open (thousand) | 1,007 | 869.8 and 615.3 ms | 857.1 and 602.3 ms | 34.9 and 37.9 ms | 16 and 20 slices, the longest 33.5 and 31.0 ms (472.9 and 596.6 ms in all); then the rows took their heights in 26.5 and 47.4 ms |
| A new width: the pane widened by Expand (thousand-wide) | 1,007 | — | — | — | 30 and 21 slices, the longest 32.7 and 31.4 ms (916.9 and 608.6 ms in all); then the rows took their heights in 33.1 and 23.3 ms, at 1,143 and 873 device px (762 and 582 logical px) |
| An edit with the tab open (thousand-edit) | 1,005 | 700.7 and 752.4 ms | 659.2 and 716.0 ms | 9.9 and 13.1 ms | none: the open's heights are kept |
| The open (many) | 307 | 73.6 and 89.1 ms | 60.2 and 70.6 ms | 12.7 and 14.2 ms | 6 and 5 slices, the longest 34.5 and 31.9 ms (178.0 and 126.4 ms in all); then the rows took their heights in 8.9 and 7.9 ms |
| An edit with the tab open (many-edit) | 305 | 55.4 and 51.5 ms | 31.0 and 35.7 ms | 2.0 and 3.8 ms | none: the open's heights are kept |
| Q5 B, the open (thousand-native) | 1,007 | 689.7 and 649.5 ms | 679.2 and 635.8 ms | **1,706.3 and 1,465.5 ms**, in one task: the grid sizes each row | none |

So the list's own longest task is now 47.4 ms, the step that sets the rows' heights: an edit touches only its rows, and the measuring runs in posted slices, each stopping once it has spent 30 ms measuring words; and once every row is measured, the rows take their heights in one more message. The longest task left is the table's marks at 1,007 rows, 602.3 to 1,108.4 ms, which is #1575's, not this tab's. 1,007 rows is more than any project the repo holds; the largest real project is not in the repo. The round 5 captures before the sliced measure timed one posted measure of 1,007 rows at 510.5 to 1,081.8 ms at the open and 892.8 and 1,201.5 ms at a new width (#1438 -7969608381); that is what the slices replace.

## What the pictures cannot claim

- **gone**, **note-edit** and **note-hidden** force the press's result, so the row is still in its table. The words are the product's (`RebarXIssuesTab.WordsOf`). **note-hidden-real** and **cage-note** are real: the types are deleted through the store, and the checks run again.
- **no-answer** and **keys-no-answer-x** wait 0.4 s, not the product's 10 s, so the capture can draw them.
- **never-read** stands a store that refuses every read in for Excel refusing them; the tables are never read, as at an open while a cell is being edited.
- **tick-fixed**, **tick-none**, **many-edit**, **thousand-edit**, **note-hidden-real** and **cage-note** change the tables through the store and read them again. That stands in for Excel's live follow, because the gallery's store does not watch.
- **The keys walks** post each key to the focused control on a hidden desktop, with the cues shown as a key press shows them, and log where the focus goes. They cannot say what Narrator speaks; the words the list announces are checked by tests (`LastAnnouncement`).
- **hover** sets the grid's hot row: a capture has no pointer to move.
- **q6b** is one frame of a moving band.
- **The contrast pictures** are drawn with this machine's system colours, the stand-in. Windows' four contrast themes are measured, not drawn.
- **q1b-detail**'s back and close are pictures, not buttons.
- **q2c**'s second line is drawn a size smaller than the product's tab names.
- **q4b**'s words are this session's example of B, not #296's.
- **native** and **native-focused** keep the grid's current row selected without the focus. That is the mock's choice.

**Next:** stage 5 round 5, with two reviewers. Then the owner's page, once a round comes back clean.
