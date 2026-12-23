**#1438's design study (mbi-design), stages 1 and 2: the intake and the reference map (draft)**, by RebarX data entry 7 (local_38a1fbd8), 2026-12-22, on main `827fd12d`. No picture is drawn yet; stage 3 onwards is next (see "Next").

## Stage 1 · Intake

**The surface.** RebarX's window, side pane (W-S6 part 4, #900):
- D1: a new tab, **Issues**, whose title carries the count;
- D2: its title;
- D3: the list of findings;
- E2: the count item, which opens the tab;
- choosing an issue goes to its cell, row or column;
- part 6 (#1439): the Drawing tab's "Not drawn" lines open the tab.

**The owner's word in force** (#870 -7918982260):
- Q2 «Issues tab, side pane (Recommended)», as concept v26 draws it (`v26.html` 636-658), and the status line's count opens it;
- fixes (`IFixActions`) are out: "an Error shows on its cell and in the list, and the list goes to the cell";
- Q3: the debounce is 300 ms.

**What the code does today:**
- RebarX supplies one side tab, Drawing (`RebarXContent.cs:985`), and two status items, Calculate and Saved (`:986`).
- The findings are `RebarXContent.Findings`, the `Validator` (`Validator.cs:13-25`).
  - It is null without a store, a scheduler, a dispatcher or a log.
  - The gallery's RebarX context gives none of the last three (`tools/gallery/RebarXScenarios.cs:314-345`), so no gallery state shows a finding yet. The mock-up adds a scheduler, a dispatcher and a log there.
- D1 draws each active `SideTab`'s title as a `ToolStripButton` (`SidePaneParts.cs:119-146`). A tab's title is fixed, and it has no count (`SideTab.cs`).
- E2: a `StatusItem` whose `opensTab` is given is a button that opens that tab (`StatusItem.cs`; `StatusLine.cs:96-149`; `WindowView.cs:484-488`). Its tone is drawn as an icon before muted words (`StatusLine.cs:174-204`).
- A content can open one of its tabs (`IShellTabs.ShowTab`, `ShellContracts.cs:185-202`, #1287). It cannot open a page: no such call exists.
- `TableView` has no call that selects a row, cell or column by key. `TableEditor.FindRow(key)` is public (`TableEditor.cs:433`).
- When stage 2 fails, the failure is logged and only stage 1's findings are published (`Validator.cs:168`). The view cannot tell this from "no issues".
- `Finding.Detail` is shown nowhere:
  - a cell's mark shows the title only (`TableEditor.Answers.cs:357`);
  - `RebarXFindings` gives a null Detail and a null SectionId (`RebarXFindings.cs:59`).
- The window draws no link yet. The "Not drawn" lines are one `Label` (`RebarXDrawingTab.cs:253-257`).

**#1432 is not needed for #1438.**
- #1432 sends the table's current row to the page, so the pane can follow it (table → pane).
- Choosing an issue goes the other way, pane → table. It needs a call that opens the subject's page and selects the cell there, and #1432 gives neither.
- That direction is #1426's, for the Drawing tab. #1432 stays with #1379 and #1377.

**Collisions:**
- #1492 (#1447, local_c62982b0) changes `RebarXFindings.cs`, `IssueWords.cs` and `BbsSummary.cs`. This study does not touch them. Its notices K-04..K-06, their second line and the zone-end suggestion are shown in this tab. Their place was proposed to that session on 2026-12-22, and its answer is awaited (see "Next").
- #1495 (#1074) changes `TableEditor*.cs`.
- #1377's session (local_d96868d0) holds `TableView.cs` and `TableEditor*.cs`. The go-to call is agreed with it before the build.
- #1379's session (local_bca28973) holds the Drawing pane. `RebarXDrawingTab.cs` is agreed with it before #1439.

## Stage 2 · The reference map (draft)

Supabase at `86c813ec`. Its own product holds the same surface: the **Advisor panel**, a side panel of a project's issues, opened from a header button that carries the worst severity.

| # | Element | Reference | Class |
|---|---|---|---|
| 1 | The tab in D1, after Drawing | D1 is a native `ToolStrip` (W-S6 part 4, #900). The order is the content's list. Concept v26 puts Issues last. | T, place N (the session's own) |
| 2 | The count on the tab | Supabase gives the count as words under the tab's label, `text-xs` muted (`apps/studio/components/interfaces/Linter/LintPageTabs.tsx@86c813ec:24-53`). B1b's approved count sign follows `SidebarMenuBadge` (`PageTree.cs:31-36`). Concept v26 draws a red pill (`v26.html:118`). | departure → owner |
| 3 | A row: severity icon 16, title, entity line, chevron, a line under each row, padding 12/16 | `apps/studio/components/ui/AdvisorPanel/AdvisorPanelBody.tsx@86c813ec:113-157` | S |
| 4 | The severity icon's sign and colour | The window's kinds, as the status line draws a tone: circle-x, triangle-alert and info, in StopText, WarningText and Info (`PageArea.cs:121-122, 750-751`; `StatusLine.cs:190-204`). Supabase's Info is grey, foreground-light (`AdvisorPanel.utils.ts@86c813ec:159-163`). | M (#940's kinds); Info's colour departs from Supabase, kept for one look per kind in the window |
| 5 | The title in full, wrapping | Supabase cuts it to one line (`AdvisorPanelBody.tsx@86c813ec:131`) because its row opens a detail view. Here a row goes to the cell, so the words must be read in the list. | study-backed departure → owner, with option 1 |
| 6 | `Finding.Detail` under the title, muted | Supabase shows it in the detail view (`AdvisorPanelHeader.tsx@86c813ec:21-67`) | the same departure |
| 7 | The subject line: rule id · page · row · column | Supabase's entity string (`AdvisorPanel.utils.ts@86c813ec:133-151, 178-195`). The words are the module's (`RebarXTables.Words`, the headers). | S, words from the product |
| 8 | Order: Errors, Warnings, Info, each in the set's order | `sortAdvisorItems`: severity, then date, then title (`AdvisorPanel.utils.ts@86c813ec:91-101`). Findings have no date. | S |
| 9 | No category tabs, no severity filter | Supabase has both (`AdvisorFilters.tsx@86c813ec:40-93`). RebarX has one category, and few findings. | departure (left out) → owner, inside option 1 |
| 10 | The empty state: "No issues detected" | `EmptyAdvisor.tsx@86c813ec:13-49`; the window's centred `EmptyState` (#903). Its second line drops "Congrats!" (`copywriting.mdx@86c813ec:242`: no exclamation marks). | S, M |
| 11 | Before the first run | `GenericSkeletonLoader` (`AdvisorPanelBody.tsx@86c813ec:65-71`); the window's skeleton (W-S5, #181) | S, M |
| 12 | The module's checks failed | Supabase shows an error (`AdvisorPanelBody.tsx@86c813ec:73-83`). Here the view cannot know (`Validator.cs:168`). | a capability the platform lacks → owner |
| 13 | Choosing an issue: open its page, select its first subject, move the focus to the table | design-shell.md 7.6 ("goes to its section, focuses its first subject"); `IFixNavigation.GoTo` (`Fixes.cs:20-25`) | N → answered by the study from those, for the owner to review |
| 14 | The status count opens the tab | `StatusItem.opensTab` (#306 -7703762174: an item opens what it reports); the tone as an icon before muted words | M |
| 15 | The count's words: "2 errors · 1 warning" | Supabase's "N errors", "N warnings" (`LintPageTabs.tsx@86c813ec:27-49`) | S |
| 16 | Part 6's link | The window has none yet. A study row is due before #1439. | N |

## Next (stage 3 on)

**Owner questions**, each recommended option first. Each goes on one `mbi-ask` page, drawn from the gallery at 1100 × 640 and 600 × 400, at 150 %, Clay light and dark:
1. **The rows.**
   - A: Supabase's Advisor rows (3-9), the title and Detail wrapping.
   - B: concept v26's table (Rule · What it found · If it stands · Source).
2. **The count on the tab.**
   - A: the count sign after "Issues", as B1b's sign.
   - B: the concept's red pill.
3. **What the counts count.**
   - A: Errors and Warnings. Info notices such as K-04..K-06 are listed, not counted.
   - B: all three.
4. **A failed check run.**
   - A: a line at the list's top, with the words the log already uses.
   - B: as today, the log only.

**The build needs these platform parts:**
- a findings list control made through the context, as tables and canvases are;
- a count on `SideTab`, read at redraw, as `WindowPage.Count` is;
- a call for a content to open a page;
- `TableView`'s go-to;
- the failed-run flag, if Q4 is A.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

