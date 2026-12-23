**#1438, stage 4 again: the round 2 sheet** (data entry 8, 2026-12-22). This answers stage 5 round 1 (-7958330322). The build is `claude/1438-issues-tab` at 0832c9c5. The mock-up is `mock/1438-issues` (local; it never merges), which merges the build and adds only the options' looks and the states. The gallery took 166 captures through its hidden run, at 1100 × 640 and 600 × 400 logical px, at 150 %. All 166 settled. They make 68 composed images: Clay light at 75 %, the other themes at 50 %.

## What round 1 asked, and what changed

| Round 1 | Now | Picture |
|---|---|---|
| Must 1: native first | The list is a `DataGridView` with one column. Its cell's `Paint` draws a row as before; the grid keeps selection, focus, scrolling, the keyboard and UI Automation. A row's accessible object is named "Error: " and its title, is described by its lines, and has the default action "Go to". Drawing the rows is an exception the owner approves (profile §3, as B1b's rows on `TreeView`, #1027). It becomes Q5. | list, native |
| Must 2: Q1 B as Supabase draws it | Q1 B shows the cut rows (one line for the title, one for the place) and one row's detail, after `AdvisorPanelHeader.tsx@86c813ec:26-67` and `AdvisorDetail.tsx@86c813ec:23-29`. | q1b, q1b-detail |
| Must 3: Q1 C filled | The table has Rule and kind, What it found, If it stands, and Source. It is drawn in the normal pane and in the widened one. See the notes below for what the product holds. | q1c, q1c-wide |
| Must 4: the pill's colours | Each look's own `--bad` (`v26.html:30-31`) with white words, as `#ptabs .n` writes them. In dark it measures 2.39:1 (Clay) and 2.36:1 (Mint) under 4.5:1. That is the concept's own drawing, given as measured. | q2b |
| Must 5: Q4 closes | A StopsWork banner reads "RebarX's checks didn't finish, so only the tables' own findings are listed.", or, with nothing listed, "RebarX's checks didn't finish. The tables' own checks found no issues.". It has a "Check again" button (`Validator.Start`). The status item says "Issue checks failed" in Error's tone. Today's look is drawn only to compare. | failed, failed-none, today-failed |
| Must 6: a press that goes nowhere | The chevron and "Go to" show only where `RebarXContent.CanGoTo` resolves the subject. A press opens the page and selects the cell (`TableView.GoTo`, agreed with #1377's session, -7955662418). In a widened pane, the pane first returns to its width. Where the cell cannot be reached, a closable Warning banner gives the reason: Reading, EditOpen, Gone, Hidden, or no page. | press, press-expanded, gone |
| Should: redraw on every run | The window is drawn again only when the count, the words or the tone change. The handler catches a failure and logs it. | (code) |
| Should: announce the status item | **Not done.** The status line belongs to #1515, which holds `StatusLine.cs` and `StatusItem.cs`. The coordinator has been told; it goes to its own issue. | — |
| Should: the tab's screen-reader name | **Not done.** `SideTab.cs` and `SidePaneParts.cs` belong to #1431. The coordinator has the question of which lands first. | — |
| Should: the limit, and the longest status | 308 rows (300 short piles) fill in 38.3 to 63.0 ms, measured six times. The tab says "304" and the status "1 error · 303 warnings" at 600 × 400. Two-digit counts: "50" and "23 errors · 27 warnings" fit at 600 × 400. | many, counts |
| Should: a sign on the hover fill | A mark on a hovered row keeps its colour only where it still passes on the hover fill: 4.5:1 for words, 3:1 for signs (WCAG 2.2 1.4.3 and 1.4.11). Otherwise it takes the hovered title's colour, and the sign's shape still tells its kind (1.4.1). In Mint light the Warning sign is 2.80:1 on Hover, so it is drawn at 18.59:1. In a contrast theme every mark takes HighlightText, as Windows pairs Highlight with HighlightText. Before this, the chevron measured 1.15:1 there. | (measure) |
| Should: the references | Ties sort by title (`AdvisorPanel.utils.ts@86c813ec:91-101`). The skeleton is `GenericSkeletonLoader`'s three bars: 24 px, 8 apart, widths full, 3/4 and 1/2. The words are 12 px (the Button's tiny size, text-xs, `constants.ts@86c813ec:47`). The chevron is foreground-lighter (InactiveForeground). On hover, the lines under the title stay muted. | list |
| Should: Q2 C, Q3's word | Q2 C is Supabase's count as words, in a second line under the tab's name, in muted 12 px (`LintPageTabs.tsx@86c813ec:42-49`, `flex-col`, `py-3`). Q3 B calls Info by the rows' word: "1 error · 2 warnings · 4 info", and the tab counts 7. | q2c, q3b |
| Should: filed | The table's red mark for every kind is #1540. The sign's Bold where the profile draws medium as Semibold is #881 -7959719705. A length printed as 14100.000000000002 is #1508. | — |

**Found by this round's capture, and fixed in the build (0832c9c5):** a row's height was set while the grid sized its fill column. That throws (`InvalidOperationException`) and stopped every state with long rows. The rows are now measured on the next message.

## The reference sheet

Rows 1 to 3, 8 to 11, 15 to 17 and 21 stand as in round 1 (-7957193458). These rows change or are new:

| # | Element | Reference | Class |
|---|---|---|---|
| 4 | **A row**: sign 16, 12 from the words, padding 12 by 16, the words 12 px, the chevron 16 in foreground-lighter, a line under the row. On hover: the hover fill, and the title in the hover foreground. | `AdvisorPanelBody.tsx@86c813ec:113-157`; `Button.tsx@86c813ec:73-79, 192` | S |
| 4a | **The rows are drawn by the window inside a native grid**: `DataGridView`, one column, the cell's `Paint`. The grid keeps the rest. | Profile §3 (native base; the owner approves an exception, as B1b's rows on `TreeView` OwnerDrawAll, #1027) | Q5 |
| 5 | **The sign**: the window's kinds (circle-x, triangle-alert, info) in `PageArea.Icon(kind)`. On a hovered row, the rule above. | The window's banners (#940); WCAG 2.2 1.4.3, 1.4.11, 1.4.1; Windows' Highlight and HighlightText | R |
| 6, 7 | **The title in full, then the Detail**, both wrapping. | The proposal's own: a row goes to its cell, and the list is the only place the words can be read. | Q1 |
| 12 | **Before the first run**: three bars, as `GenericSkeletonLoader` draws them, named "Checking for issues". The status item says "Checking for issues...". | `AdvisorPanelBody.tsx@86c813ec:65-71`; `ShimmeringLoader/index.tsx@86c813ec`; `copywriting.mdx@86c813ec:175-190` | S |
| 13 | **The checks failed**: a StopsWork banner, its words, and "Check again". | `AdvisorPanelBody.tsx@86c813ec:73-83` (an error state, not an empty one); `copywriting.mdx@86c813ec:64-90`; the project's rule against a silent failure | S, R |
| 14 | **Choosing a row**: the page, the cell selected, the focus to the table. A widened pane returns to its width first. | design-shell.md 7.6; `TableView.GoTo` (-7955662418) | R |
| 18 | **The titles' words**, as the checks write them (`BbsSummary.Item`). K-04 to K-06 have their own words through #1447. | #296's word plan is paused (#296 -7689945061). | Q4 |
| 19 | **Keys**: the grid is one tab stop. Up, Down, Home and End move. Enter and Space choose. Focus is the window's 2 px ring. | The grid's own keyboard; WAI-ARIA APG listbox | T, R |
| 20 | **A screen reader** hears the grid as "Issues". A row is "Error: " and its title, with its lines as the description and "Go to" as its action. | The grid's own UI Automation; profile §7 | T |
| 22 | **The note a press leaves**, such as "Row P4 is no longer in Pile types.": a Warning banner with its close. It is said once, and cleared at the next fill. | `copywriting.mdx@86c813ec:64-73` (what went wrong, then what to do); the window's banner (W-S6 part 3, #940) | R |
| 23 | **The order of ties**: the title, then the culture's order ("Q1", "Q10", "Q11", ..., as `localeCompare` sorts) | `AdvisorPanel.utils.ts@86c813ec:99` | S |

## The questions for the owner (draft, for this round's review)

1. **Q1, the rows.** **A, recommended:** the full title, then the Detail and the place line, each wrapped (list). **B:** Supabase's cut rows, with a detail view (q1b, q1b-detail). **C:** concept v26's table (q1c, q1c-wide).
2. **Q2, the tab's count.** **A, recommended:** the sidebar's sign (list). **B:** the concept's red pill (q2b). **C:** Supabase's muted words under the name (q2c).
3. **Q3, what the counts hold.** **A, recommended:** Errors and Warnings (list). **B:** Info too (q3b).
4. **Q4, the titles' words.** **A, recommended:** the checks' words as they are, until #296 resumes. **B:** words written for the window now, rule by rule.
5. **Q5, how the rows are drawn.** **A, recommended:** drawn by the window inside the native grid, an exception like B1b's (list). **B:** the grid's own drawing, one colour a cell, its own selection (native).

## Measured

Contrast, as drawn. The last column is Windows' default colours, standing in for a contrast theme.

| What | Clay light | Clay dark | Mint light | Mint dark | Windows' default | Needs |
|---|---|---|---|---|---|---|
| Title | 17.50 | 14.39 | 20.28 | 15.99 | 21 | 4.5 |
| Title, hovered | 15.88 | 12.20 | 18.59 | 14.32 | 4.50 | 4.5 |
| Detail and place | 10.34 | 8.31 | 9.28 | 9.80 | 21 | 4.5 |
| Detail and place, hovered | 9.39 | 7.04 | 8.51 | 8.77 | 4.50 (HighlightText) | 4.5 |
| Chevron | 4.58 | 5.38 | 5.40 | 6.52 | 5.17 | 3 |
| Chevron, hovered | 4.16 | 4.56 | 4.95 | 5.84 | 4.50 (HighlightText) | 3 |
| Error sign / hovered | 8.69 / 7.89 | 6.13 / 5.19 | 5.19 / 4.76 | 6.08 / 5.45 | 21 / 4.50 | 3 |
| Warning sign / hovered | 8.40 / 7.62 | 6.36 / 5.39 | 3.06 / **18.59** (title's colour) | 6.93 / 6.21 | 21 / 4.50 | 3 |
| Info sign / hovered | 5.48 / 4.97 | 6.29 / 5.33 | 5.23 / 4.79 | 6.67 / 5.97 | 21 / 4.50 | 3 |
| Focus ring / hovered | 6.75 / 6.12 | 7.81 / 6.62 | 4.67 / 4.28 | 8.12 / 7.27 | 21 / 4.67 | 3 |
| Q2 C's words | 10.34 | 8.31 | 9.28 | 9.80 | 21 | 4.5 |
| Q2 B's pill, as the concept draws it | 6.54 | **2.39** | 5.90 | **2.36** | — | 4.5 |

The line under a row measures 1.19 to 1.48. It is decorative: the row is told by its words, so 1.4.11 does not ask 3:1 of it. It is Supabase's `border-b`. White on Windows' default Highlight (#0078d7) is 4.499:1. That is the stand-in's pair. A real contrast theme uses the colours the person chose.

## What the pictures cannot claim

- **gone** forces the press's result, so P4 still shows in its table. In the product the row would be gone. The words are the product's (`RebarXIssuesTab.WordsOf`).
- **q1c's Source** column is the concept's, not the product's. The product has no source for a rule. The concept gives a file name ("Issues.cs") or a record id ("#231 issuecomment-…"). Choosing C would need the checks to carry one. **If it stands** shows what the product holds: for an Error, the outputs it stops (`Finding.Blocks`, keys such as "LongitudinalBars/P4"); for the others, the concept's words for the kind.
- **q2c**'s tab name is drawn a size smaller than the product's tab names.
- **native** keeps the grid's current row selected even without focus, as a native grid does.
