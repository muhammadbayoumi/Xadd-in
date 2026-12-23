**#1438's design study (mbi-design), stage 4: the mock-up and the reference sheet**, by RebarX data entry 8, 2026-12-22, on main `decc90d9`. It follows stages 1 and 2 (-7954925170) and the place agreed for #1447's notices (-7954962310).

**The mock-up.** Every picture is the real window, drawn by the add-in's own code through the gallery harness on a hidden desktop, at 150 %. Each state is drawn at 1100 × 640 and at the window's minimum, 600 × 400.
- `claude/1438-issues-tab` at `153fc2d8` holds the parts the build keeps.
- `mock/1438-issues` at `5deafca6` holds the same parts, plus #1492's head `beb49cd8` for its notices, the options' looks, the numbered markers and a capture filter. It never merges.

**The states drawn:**
- In Clay light, Clay dark, Mint light, Mint dark and the contrast theme:
  - **the list**: Pile types with one Error (Z-02), two Warnings (P-05, P-07) and four Info notices (three of #1447's, and P-03);
  - **empty**: clean tables, with a 20,000 mm stock length;
  - **the longest text**: two runs that end in one zone, merged into one K-06 with the longest Detail;
  - **before the first run**;
  - **the checks failed**: stage 2 throws, so only the tables' own findings are shown, and here there are none.
- In Clay light and Clay dark, for the questions:
  - **Q1, the rows as Supabase draws them**: the title cut to one line, and no Detail;
  - **Q1, the concept's table**;
  - **Q2, the concept's red pill**;
  - **Q3, the counts with Info**;
  - **Q4, no line when the checks fail**.
- In Clay light, with numbered markers: the list, empty, before the first run, and the checks failed.

**Classes:**
- **S:** Supabase, pinned at `86c813ec`.
- **T:** native (profile §3).
- **R:** an owner ruling, a decision already on record, or a project rule.
- **G:** the design system is silent, and a source the skill allows for gaps answers it.
- **Q:** a question for the owner, with its pictures.

Every row not marked Q goes to the owner for review, not as a question.

**The reference sheet.** "Marked on" gives the row's marker numbers in the four marked pictures: *list*, *empty*, *first run* and *failed*.

| # | Element | Reference | Class | Marked on |
|---|---|---|---|---|
| 1 | **The Issues tab** in D1, after Drawing. | D1 is a native `ToolStrip` (W-S6 part 4, #900). The owner chose «Issues tab, side pane (Recommended)», as concept v26 draws it (#870 -7918982260), and v26 puts Issues after Drawing. | T, R | list 10; empty, first run, failed 4 |
| 2 | **The tab's count**: the errors and the warnings, drawn after "Issues" as the sidebar's count sign (12 px bold, in a 24 px box). There is none before the first run, and none at 0. | The sidebar's approved sign (B1b, `PageTree.cs:31-36`, after `SidebarMenuBadge`). Supabase writes its counts as words (`LintPageTabs.tsx@86c813ec:24-53`). The concept draws a red pill (`v26.html:118`). | Q (Q2, Q3) | list 10 |
| 3 | **The pane's header** (D2): the open tab's name and its menu, unchanged. | W-S6 part 4 (#900) | R | list 9; empty, first run, failed 3 |
| 4 | **A row**: the sign 16 px, 12 px from the words, padding 12 px by 16 px, the chevron 16 px in the muted colour, and a line under each row. A hovered row takes the hover fill and the foreground colour. | `AdvisorPanelBody.tsx@86c813ec:113-157` | S | list 2, 5, 6 |
| 5 | **The sign**: circle-x, triangle-alert and info, in the Error, Warning and Info colours. | The window's kinds (#940), as the status line draws a tone (`PageArea.cs:121-122`; `StatusLine.cs:190-204`). Supabase draws Info in grey (`AdvisorPanel.utils.ts@86c813ec:159-163`); the window keeps one look for each kind. | R | list 2, 8 |
| 6 | **The title in full**, wrapping, 14 px in the foreground colour. | Supabase cuts it to one line (`AdvisorPanelBody.tsx@86c813ec:131`), because its row opens a detail view. Here a row goes to its cell, so the list is the only place the words can be read. | Q (Q1) | list 3 |
| 7 | **The Detail** under the title, 12 px, muted, wrapping. | Supabase shows it only in its detail view (`AdvisorPanelHeader.tsx@86c813ec:21-67`). The window has no detail view. | Q (Q1) | list 7 |
| 8 | **The place line**: the rule, the page, the table where a page holds several, the row and the column, 12 px, muted. | Supabase's entity line (`AdvisorPanel.utils.ts@86c813ec:133-151, 178-195`). Its words are the module's own: page titles, captions and headers. | S | list 4 |
| 9 | **The order**: Errors, then Warnings, then Info, each in the order the checks give them. | `sortAdvisorItems` (`AdvisorPanel.utils.ts@86c813ec:91-101`). A finding has no date. | S | list 8 |
| 10 | **No category tabs and no severity filter.** | Supabase has both (`AdvisorFilters.tsx@86c813ec:40-93`). RebarX has one category and few findings. | Q (Q1) | — |
| 11 | **The empty state**: "No issues detected", centred. | Supabase's heading (`EmptyAdvisor.tsx@86c813ec:23`), in the window's empty state (#903). Supabase's second line, "Congrats! There are no issues detected", would only repeat the heading once its exclamation goes (`copywriting.mdx@86c813ec:242`), so it is left out. | S, R | empty 2 |
| 12 | **Before the first run**: three skeleton rows, and the status item says "Checking for issues". | `GenericSkeletonLoader` (`AdvisorPanelBody.tsx@86c813ec:65-71`); the window's skeleton (W-S5, #181). | S, R | first run 1, 2 |
| 13 | **The checks failed**: a line at the top of the list, with Warning's sign and "The module's checks failed; only the tables' own findings are shown." The status item says "Checks failed". | Supabase shows an error (`AdvisorPanelBody.tsx@86c813ec:73-83`). Today the view cannot know (`Validator.cs:168`), so the build adds `FindingSet.ChecksFailed`. | Q (Q4) | failed 1, 2 |
| 14 | **Choosing a row** opens the page of its first subject, selects that cell, row or column, and moves the focus to the table. | design-shell.md 7.6; `IFixNavigation.GoTo` (`Fixes.cs:20-25`); `TableView.GoTo`, agreed with #1377's session (-7955662418). | R | — |
| 15 | **The status item** opens the tab. Its tone is an icon before muted words. | `StatusItem.opensTab` (#306 -7703762174) | R | list, empty, first run, failed 1 |
| 16 | **The count's words**: "1 error · 2 warnings", "0 errors · 0 warnings". | Supabase's "N errors" and "N warnings" (`LintPageTabs.tsx@86c813ec:27-49`) | S | list 1; empty 1 |
| 17 | **#1447's notices**, K-04 to K-06: Info rows, each with its Detail. Their first subject is the zone's Length cell, and the second is Settings' Stock length. | Agreed with #1447's session (-7954962310, -7955409977). | R | list 7, 8 |
| 18 | **The titles' words**, as the checks write them today (`BbsSummary.Item`), such as "Z-02 Error (type P4, role longitudinal)". | Their wording waits for the messages plan, #296, which the owner keeps paused (#296 -7689945061). A length printed as 14100.000000000002 is #1508. | R | list 3 |
| 19 | **Keys**: the list is one tab stop, its first row. Up, Down, Home and End move between the rows, and Enter or Space chooses one. Focus shows as the window's 2 px ring. | WAI-ARIA APG, the listbox pattern; the window's focus ring (`WindowRenderer.DrawFocus`). | G, R | — |
| 20 | **What a screen reader hears**: the list is "Issues". Each row is a list item named "Error: " and its title, described by its Detail and its place, and its action is "Go to". | Microsoft's UI Automation guidance for Windows desktop apps (profile §7). | G | — |
| 21 | **Part 6's link** (#1439): the Drawing tab's "Not drawn" line opens this tab. | The window draws no link yet. Its row comes before #1439's build. | — (#1439) | — |

**Contrast**, computed from the colours the window draws with (`WindowTheme.From` for each pack, and `WindowTheme.Contrast`):

| What | Clay light | Clay dark | Mint light | Mint dark | Contrast theme | Needs |
|---|---|---|---|---|---|---|
| Title | 17.50:1 | 14.39:1 | 20.28:1 | 15.99:1 | 21:1 | 4.5:1 |
| Detail and place line | 10.34:1 | 8.31:1 | 9.28:1 | 9.80:1 | 21:1 | 4.5:1 |
| A hovered row's words | 15.88:1 | 12.20:1 | 18.59:1 | 14.32:1 | 4.50:1 | 4.5:1 |
| Error sign | 8.69:1 | 6.13:1 | 5.19:1 | 6.08:1 | 21:1 | 3:1 |
| Warning sign | 8.40:1 | 6.36:1 | 3.06:1 | 6.93:1 | 21:1 | 3:1 |
| Info sign | 5.48:1 | 6.29:1 | 5.23:1 | 6.67:1 | 21:1 | 3:1 |
| Chevron | 10.34:1 | 8.31:1 | 9.28:1 | 9.80:1 | 21:1 | 3:1 |
| Focus ring | 6.75:1 | 7.81:1 | 4.67:1 | 8.12:1 | 21:1 | 3:1 |
| Q2 B's pill: white on the concept's red | 5.90:1 | **2.36:1** | — | — | — | 4.5:1 |

- The line under a row and the skeleton carry no meaning of their own: 1.20:1 to 1.48:1 for the line, and 1.06:1 to 1.18:1 for the skeleton in the four packs. The rows are told apart by their padding, and the first run by the status item's words.
- The concept's pill fails in dark: white on `#fa8880` is 2.36:1, under the 4.5:1 its number needs.

**Not drawn:**
- A hovered row, and the focus ring. The capture does not hover, and shows no focus cues. Their colours are in the table above.
- Choosing a row (row 14). It is a behaviour; `TableView.GoTo` is built in stage 7.
- A change while the list is open. Rows are kept by their key, so a focused row keeps its focus (`FindingsList.Fill`). Stage 7 tests it.
- Part 6's link (row 21).

**What the pictures could not show:**
- 100 % and 200 % (#172).
- Arabic text. There is no Arabic work until the owner asks for it.

**Overlap with open PRs:** none. #1492, #1495, #1497, #1502 and #1507 touch none of the build's files. #1377's next part changes `TableView.cs` in another region, and whichever lands second merges main in (-7955662418).

**Next:**
- Stage 5: an independent review, given only the pictures, this sheet, the skill and the profile.
- Stage 6: one drawn page for the owner, through the coordinator.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

