**#1377, stage 4 closed (2026-12-22): mock round 2, the reference sheet, and two code checks.** Nothing has been asked of the owner yet, and nothing is built for merging.

**The mock.**
- Branch `mock/1377-grid-look-2` at `daf948c4`. It never merges and has no PR.
- It is main `8ed741ec` (#1376, #1396, #1401, #1416) plus five mock commits: `9153281f`, `04165afc`, `7f717007`, `99eee7a0` and `daf948c4`.

**The pictures.**
- 188 pictures, every one captured on a hidden desktop and settled.
- Every state is drawn at the profile's two sizes, 1100×640 and the minimum 600×400, side by side. Only 150 % is drawn: this machine has one monitor, at 150 %. 100 % and 200 % need the virtual display (#172).
- Themes:
  - Clay light and dark: every option and state.
  - Mint light and dark: today, the recommendation, the results and stage 3's two candidates. The grid's code is the same in every pack, so the options are compared in Clay.
  - The simulated contrast theme.
- The comparison pictures carry no marker, so no outline covers a line they compare. Five marked pictures carry the markers, numbered as the sheet below numbers its rows.
- The pictures are in the RebarX UI lane's notes folder, under `1377-mock-r2*`. `1377-mock-r2-README.md` there says which folder holds which picture.

**Round 2's fixes, each checked on the pictures:**
- The frozen Type column's header is whole. The «Ty…» came from `GetPreferredWidth`, which leaves out the first column's extra header border when there is no row header.
- No column line crosses «* New zone».
- The legend has its 8 px gap above.
- The legend names Derived when Pile types shows its result columns.

**Two faults in the capture itself, now fixed.** The row menu, and a current cell on the «*» row, were set while the window was still hidden. So the focus went nowhere, and showing the window closed the menu. Round 1's menu and «*» pictures, and round 2's first ones, showed neither. Both are now set after the window is shown, and a scenario settles only once they are. The 26 pictures they touch were taken again.

**The two inputs:**
- **#1378's (-7942108870).** Pile types shows the core's results for each type:
  - Mass per pile: 1845.5, 649.0 and 177.1 kg;
  - Mass: 3691.0, 1298.0 and 177.0 kg;
  - Checks: «3 warnings» on P2.
  
  These are the values on #1378's own page. The Checks column still fits at 600×400.
  
  With one pile, P3's Mass (177.0) differs from its Mass per pile (177.1) by 0.1 kg, as the BBS sheet prints them. That is the core's #659 rule. It is filed as #1449, for #1378 or the core lane to settle.
- **#1423 b and c.** Bar schedule is drawn as a results table: no ×, no «*» row, and no typing.

**The two code checks.** Both passed: 2 of 2 in `tests/Platform.Tests`, on a hidden desktop, on the mock branch (`NativeKeyRouteTests.Probe1377_*`).
- With no row header, Shift+Space selects the row, and the window takes the key.
- While the row menu is open, the grid keeps the focus and still shows its selection.

**Overlap with the open findings PRs, for stage 7:**
- **#1418** has merged. It touches neither `TableView.cs` nor `TableEditor*.cs`.
- **#1419** (#870 part 2) is open. In `RebarXContent.cs` it changes only `ValidateAsync`, right after `MakeTables`. That is beside the mock's `WithLegend`, so stage 7 rebases there. It also touches `BbsSummary.cs` and `RebarXFindings.cs`.
- #1419's findings are drawn on cells and rows. With no row header (Q3 A), a row's finding goes on its first cell (row 11).

**The reference sheet.** Each marker number is the row's number. The markers are drawn on five marked pictures (Clay light, both sizes): `marked-cage`, `marked-results-types`, `marked-cage-menu`, `marked-piles-marks` and `marked-schedule`. Rows 1–13 are stage 2's rows, as the record has them. Rows 14 and 15 are stage 3's two items. Rows 16–19 are round 2's two inputs, and row 20 is the ruling of -7917094237 (a).

**Classes:**
- **S:** Supabase, pinned at `86c813ec`.
- **T:** native or translated (profile §3, D16).
- **R:** an owner ruling or a project rule.
- **Q:** a question for the owner, with its pictures.

Every row not marked Q goes to the owner for review, not as a question.

| # | Element | Reference | Class | Marked on |
|---|---|---|---|---|
| 1 | **Typed values:** regular, in `foreground`. **Page-filled values** (Cage's Type and No.), which the table holds and the page writes: regular, in `muted-foreground`, read-only. Rule: **italic means Excel's table holds no such value.** | W-S7 row 1. Mock A draws the page-filled No. in its muted colour, not italic (`docs/rebarx/pages/2026-12-21-data-entry/template.html:42`, `build.py:292`). | T + Q1. The rule is the proposal's own. | cage: Length r0 (typed), No. r1 (page-filled) |
| 2 | **Derived value** (window only, read-only): italic, in `muted-foreground`, under an italic header. | The owner's italics for window-only values (#508, #147 -7748984215). Concept v26 `.der` and `th.lh` (`v26.html:151, 157`); mock A `.d` (`template.html:41`). | Q1 | cage: From–to r0 |
| 3 | **Inherited value** (a blank showing what it takes): italic, in `tertiary-foreground`, under a regular header. It can still be typed over. | Italics per W-S7 (#147 -7750990055). Colour per v26 `.inh` (`v26.html:151`). Option B adds v26's drawn «↓». | Q1 | results-types: P1's blank Cover |
| 4 | **The legend:** one line, «Typed · Inherited · Derived», each word in its own look. It names only the kinds the page's tables hold; a page of typed values only (Piles) has none. A native label. | v26 `.key` (`v26.html:153, 485`). Supabase is silent. | Q1 | cage; results-types |
| 5 | **From–to:** From and To become one derived column, «From–to (mm)», showing "0–10000", right-aligned. | v26's column and its words (`v26.html:535`); mock A (`build.py:285, 294`). | Q1 | cage: its header (5), its value (2) |
| 6 | **One platform place:** the value looks are defined there, and the grid, the record view and 1299c's type line share them. | 1299c's request; one feature in one place (review axis 6). | R | none (code) |
| 7 | **Marks win over the value looks:** role colours (W-S7 answer 1, #147 -7768873517), the waiting fill, 1301c's off-list mark and #870's findings. Italics stay as the non-colour cue. | Data entry 4 (2026-12-22); W-S7 stage 6. | R | piles-marks: Easting typed as text |
| 8 | **Units in the window's headers only**, «Length (mm)», from `ColumnSpec.Unit` (and a unit on `DerivedColumn`). Excel's headers stay words, so existing workbooks are unchanged. | v26's headers; mock A `hdr()` (`build.py:277-278`); `ColumnSpec.Unit`'s contract. W-S7 had closed this as "no unit" (#147 -7748702806); v26 has since moved the units into the headers. | Q2 | cage: Length's header |
| 9 | **Number headers on the right**, over their right-aligned values. | `apps/design-system/registry/default/example/table-demo.tsx@86c813ec:76, 88` (`text-right` on Amount's head and cells); v26 `th.n` (`v26.html:75`). | S | cage: Count's header |
| 10 | **Selection:** Windows' `Highlight` while the grid holds the focus (W-S7 row 2). While it does not, the selection is not drawn, except while the grid's row menu is open. The current cell is kept. | `apps/studio/styles/grid.css@86c813ec:38-45` (`.rdg:not(:focus-within):not(.rdg-context-menu-open) … box-shadow: none`); Windows' `HideSelection` default for TextBox, ListView and TreeView. **Code check, passed:** the grid keeps the focus and shows its selection while the row menu is open. | S + T | cage-menu: the current cell |
| 11 | **No row header.** The row's mark goes into its first cell in display order (the key cell), as Windows' own cell glyph. A whole-row finding lands there too, #1419's included. Rows are still selected with Shift+Space and through the row menu. | Studio's grid has no row header (`apps/studio/components/grid/components/grid/SelectColumn.tsx@86c813ec:29, 37, 50`, W-S7 row 15); the Windows Community Toolkit DataGrid hides row headers by default (W-S7 row 15); the DataGridView cell glyph (W-S7 row 19). This changes W-S7's confirmed design, the glyph in the row header (#147 -7748702806, -7768873517). **Code check, passed:** Shift+Space selects the row with no row header. | Q3 | cage: P1 r1's first cell; piles-marks: the key typed twice (A-01, r3); cage-menu: the row menu |
| 12 | **The «*» row:** «* New zone» across the blank row, in `tertiary-foreground`, while no cell of the row is current. The noun comes from the page's Add button ("Add zone" gives "New zone"). No × on the row. | Mock A (`build.py:301`). The placeholder role is Supabase's `placeholder:text-foreground-muted` (`packages/ui/src/components/shadcn/ui/input.tsx@86c813ec:14`), with Oxygen's passing role. Words drawn across cells need `RowPostPaint`, an owner-drawn exception (profile §3). | Q4 | cage: Longitudinal's «*» row |
| 13 | **Columns fill the grid's width.** No column is narrower than its header or its widest value. The × stays fixed. | Supabase Table `w-full` (`packages/ui/src/components/shadcn/ui/table.tsx@86c813ec:18`; `apps/design-system/content/docs/components/table.mdx@86c813ec:57`); the Data Grid demo's auto columns, with minimum widths, fill the grid (`apps/design-system/registry/default/example/data-grid-demo.tsx@86c813ec:24-73, 139-141`); DataGridView Fill mode. | S + T | cage: Bar's header, the last column |
| 14 | **Grid lines between rows and between columns, as today.** | W-S7 row 1, confirmed by the owner at W-S7 stage 6, on Studio's grid (`apps/studio/styles/grid.css@86c813ec:13-16`). Studio's grid is Supabase's own grid for typing into a table. Supabase's Table, v26 and mock A draw row lines only. The Table is Supabase's static table, and the concept pages govern nothing (profile §2). #1291's questions did not ask about lines, so mock A departs from W-S7 here rather than replacing it, as with the × (-7917094237 (a)). The candidate is drawn as `lines-rows-cage`. | R + S | cage: row 0's cells |
| 15 | **The header, as today:** a light pack keeps Windows' themed header; a dark pack draws it flat in `secondary`, with an `input` edge under it. | D16, the owner's native-first rule: Windows draws a native control's parts (profile §3). W-S7 item 29 for dark, since Windows' themed headers are light only. Supabase's Table gives the header a `bg-200` fill and `foreground-lighter` text (`table.tsx@86c813ec:31, 72`); D16 keeps the light header native instead. The candidate, a light header drawn flat as a dark one is, is drawn as `header-flat-cage`. | T + R | cage: the header row |
| 16 | **Result columns** (#1378's input), read-only, in the derived look: italic, in `muted-foreground`, right-aligned, under an italic header with the unit: «Mass per pile (kg)», «Mass (kg)». The values are RebarX core's (`BbsMasses.ByType`). | Rows 2, 8 and 9; #1378's input (-7942108870). #1378 chooses the columns and their words; this study chooses only their look. | follows Q1 and Q2 | results-types: Mass per pile's header and P1's value |
| 17 | **The type's checks** in words, «3 warnings», in the derived look, with no badge. | Supabase's table demo shows a status as plain text, in a lighter tone (`table-demo.tsx@86c813ec:83`, `text-foreground-lighter`). A badge would be drawn by the owner's hand: that is #1378's Q3 B. The words are #1378's, pending its answers. | S | results-types: P2's «3 warnings» |
| 18 | **A results table** (Bar schedule): no ×, no «*» row, no typing (read-only). Values regular, in `foreground`, with no legend. Tab keeps today's read-only path (#1401). | #1423 (from #1416's gate): today the grid draws the × and takes typing, though nothing is written. Supabase's table demo draws its key and its numbers in `foreground` (`table-demo.tsx@86c813ec:82, 88`). Whether this needs a public read-only switch on `TableView` is for stage 7. | S + R | schedule: the whole grid |
| 19 | **Bar schedule's units** come from the sheet's own line: «Length (mm)», «A (mm)», «B (mm)», «Mass (kg)». C has no unit: for shape 77 it counts turns. | `RebarXBbs.Units`: "Lengths and dimensions in mm; masses in kg. For shape 77, A is the outside diameter, B the pitch and C the turns." Row 8. | follows Q2 | schedule: Length's header and C's |
| 20 | **The × after the key columns, frozen.** No change. | The owner's answer 2 on W-S7 (#147 -7768873517), `DeletePlace.AfterKey`; this record, -7917094237 (a). | R | cage: P1 r0's × |

**Contrast:**
- Every value look passes 4.5:1 in Clay and Mint, light and dark (stage 2's table).
- Inherited and derived values differ from each other by only 1.50 to 2.26:1. The derived column's italic header is the cue that does not rest on colour (WCAG 1.4.1).
- Result columns and Checks use the derived colour, so the same numbers hold.

**Not drawn:**
- Tab between input cells (-7917094237 (b), built by #1401). It is a behaviour.
- Row 6, which is code.
- A row warning. Nothing produces one today; #870 part 4 brings them.

**What the pictures could not show:**
- 100 % and 200 % (#172).
- The row menu's shadow. The capture on a hidden desktop composes the gallery's own windows, and draws no shadow (#648).
- Arabic text. There is no Arabic work until the owner asks for it.

**Next:**
- Stage 5: an independent review by three reviewers, given only the pictures, this sheet, the skill and the profile.
- Stage 6: one drawn page for the owner, through the coordinator.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

