**#1377, mbi-design stages 1 and 2: the intake and the reference map (2026-12-22, main a592f485).** This session stops here: its context passed the 300k line (mbi-skills#198). Stages 3 to 8 go to a fresh session, which writes its own Owner line here. Nothing has been asked of the owner yet, and nothing has been built.

## Stage 1 · Intake

**Records read.**
- W-S7 on #147: the map (-7747853481), stage 3 (-7748702806, -7748984215, -7750990055, -7761004514) and stage 6 (-7768873517).
- #1291 (mock A). The owner's answers there covered Q1 to Q4 only (-7904100550). The mock's units, its «From–to», its «* New zone» row and its full width were drawn but never asked.
- The comparison's revision 3 (#1357 -7916936700).

**Collisions.** No open PR touches `TableEditor*.cs` or `TableView.cs`.
- **1301c and #870 part 4** (data entry 4): neither has a branch yet; build on main. 1301c is filed after #1376 and #1368 merge. #870 part 4 waits on #1390 and #1391.
  - Data entry 4 asks that `SetFinding(row, header, severity, message)`, `ClearFindings()` and the rule "a cell or row keeps its first finding" stay as they are. A whole-row finding (`header == null`) goes wherever this design puts the row's mark.
  - It agrees that the warning and error colours win over the inherited and derived look, for both the off-list mark and the finding mark.
- **#1389** (Tab): files `TableEditor.Input.cs` and `NativeKeyRouteTests.cs`; it waits on 1301c.
- **1299c** (the type row): a new platform control in `Window/`, plus `RebarXContent.cs` and the gallery; it never touches `TableView.cs` or `TableEditor*.cs`.
  - Its type line shows a blank Cover and Pile count in the tables' italics (`RebarXDerived.TypeFallbacks`), so it asks that the value looks live in one place it can use too.
  - A legend goes after its row, above the first table. Its stages 4 to 8 moved to a fresh session.
- **PR #1376** (`RebarXContent.cs`, Cage one type): in a GLM fix round.

**Today, in the code.**
1. **Values.** Derived, page-filled and fallback values are all in italics; typed values are regular. All take `foreground` (`TableEditor.cs:421-449`, `:837-865`). There is no legend. From and To are two derived columns (`RebarXDerived.cs:22-40`).
2. **Units.** A header is the table's column name (`TableEditor.cs:880-914`).
   - `ColumnSpec.Unit` already exists, documented as "The unit shown in the window, or null. Never stored in the sheet." (`ColumnSpec.cs:108-109`). RebarX fills it for every column (`RebarXTables.cs:102-140`).
   - Only the record view shows it, in its Unit column (`TableRecord.cs:171-181`).
3. **Selection.** `SelectionBackColor` is `Highlight` at all times (`TableEditor.cs:844-845`, `TableEditorColours.ApplyTo`), and a DataGridView keeps painting its selection without the focus. Each read leaves the first cell current, so Cage shows three blue cells.
4. **Row header.** It is 40 px, on every keyed table (`TableEditor.cs:44, 106, 875`). It carries five things:
   - the current-row ▸;
   - the row's mark: the row's own refusal or finding, else its first cell's (`TableEditor.Answers.cs:668`);
   - the «*» (`TableEditor.NewRowLine.cs:17, 68, 77`);
   - row selection by a click (`:102`; `TableEditor.Input.cs:521-525`);
   - the row's name for a screen reader (`TableEditorCells.cs:84-124`).
5. **The «*» row.** The «*» sits in the row header, the row is blank, and a × is drawn on it.
6. **Width.** Each column is fitted to its content (`FitColumns`, `TableEditor.cs:1031-1040`). The grid is docked to fill its view (`TableView.cs:73`), so the space past the last column is bare background.

## Stage 2 · The reference map

Supabase is at `86c813ec`, checked out with Oxygen's `upstream-checkout`. Every citation below was read on 2026-12-22.

**Classes:** S = Supabase; T = native, per profile §3; R = an owner ruling or a project rule; "owner" = a change to an approved design, a departure, or an exception, which goes to the owner with pictures.

| # | Element of the proposal | Reference | Class |
|---|---|---|---|
| 1 | Typed values: regular, in `foreground`. Page-filled values, which the table holds and the page writes (Cage's Type and No.): regular, in `muted-foreground`, read-only. Rule: **italic means Excel's table holds no such value** | W-S7 row 1; mock A draws the page-filled No. in its muted colour, not italic (`.grid .auto`, `docs/rebarx/pages/2026-12-21-data-entry/template.html:42`, `build.py:292`) | T + owner (Q1); the rule is the proposal's own |
| 2 | Derived value (window only, read-only): italic, in `muted-foreground`, under an italic header | the owner's italics for window-only values (#508, closing W-S7 row 10, #147 -7748984215); the colour and italic header follow concept v26 `.der` and `th.lh` (`v26.html:151, 157`) and mock A `.d` (`template.html:41`) | owner (Q1) |
| 3 | Inherited value (a blank that shows what it takes): italic, in `tertiary-foreground`, under a regular header, still editable | italics per W-S7 (#147 -7750990055); colour per v26 `.inh` (`v26.html:151`). v26's extra «↓» would be drawn by the window: that is option B | owner (Q1) |
| 4 | One legend line, "Typed · Inherited · Derived", each word in its look, naming only the kinds the page shows. It is a native label, placed after 1299c's row | v26 `.key` (`v26.html:153, 485`); Supabase is silent | owner (Q1) |
| 5 | From and To become one derived column, «From–to (mm)», showing "0–10000", right-aligned | v26's column and its words (`v26.html:535`); mock A (`build.py:285, 294`) | owner (Q1) |
| 6 | The value looks are defined in one platform place, shared by the grid, the record view and 1299c's type line | 1299c's request; one feature in one place (review axis 6) | R |
| 7 | Marks win over the value looks: role colours (W-S7 answer 1, #147 -7768873517), the waiting fill, 1301c's off-list mark and #870's findings. Italics stay as the non-colour cue | data entry 4 (2026-12-22); W-S7 stage 6 | R |
| 8 | Units in the window's headers only, «Length (mm)», from `ColumnSpec.Unit` (and a unit on `DerivedColumn`). Excel's headers stay words, so existing workbooks are unchanged | v26's headers; mock A `hdr()` (`build.py:277-278`); `ColumnSpec.Unit`'s own contract. W-S7 stage 3 closed row 12 as "no unit" (#147 -7748702806), reading answer 2 (#310 -7584260191) and concept v12; v26 has since moved the units into the headers | owner (Q2) |
| 9 | A number column's header sits right, over its right-aligned values | `apps/design-system/registry/default/example/table-demo.tsx@86c813ec:76, 88` (`text-right` on Amount's head and cells); v26 `th.n` (`v26.html:75`) | S |
| 10 | Selection is Windows' `Highlight` while the grid holds the focus (W-S7 row 2, unchanged). While it does not, the selection is not drawn, except while the grid's row menu is open. The current cell is kept | `apps/studio/styles/grid.css@86c813ec:38-45` (`.rdg:not(:focus-within):not(.rdg-context-menu-open) .rdg-cell[aria-selected='true'] { box-shadow: none }`); Windows' own `HideSelection` default for TextBox, ListView and TreeView | S + T, answered from the sources; the owner reviews |
| 11 | No row header. The row's mark goes into its first cell in display order (the key cell), as Windows' own cell glyph; a whole-row finding lands there too. Rows are still selected with Shift+Space and through the row menu | Studio's grid has no row header (`grid/components/grid/SelectColumn.tsx@86c813ec:29, 37, 50`, W-S7 row 15); WCT hides row headers by default (W-S7 row 15); the DGV cell glyph (W-S7 row 19, T). This changes W-S7's confirmed design: the glyph in the row header (#147 -7748702806, -7768873517) | owner (Q3) |
| 12 | The «*» row: «* New zone» across the blank row, in `tertiary-foreground`, shown while no cell of the row is current. The noun comes from the page's Add ("Add zone" gives "New zone"). No × on the row | mock A (`build.py:301`); the placeholder role is Supabase's `placeholder:text-foreground-muted` (`packages/ui/src/components/shadcn/ui/input.tsx@86c813ec:14`), with Oxygen's passing role. Words drawn across cells need `RowPostPaint`, an owner-drawn exception (profile §3) | owner (Q4) |
| 13 | The columns fill the grid's width, each never narrower than its header and its widest value; the × stays fixed | Supabase Table `w-full` (`packages/ui/src/components/shadcn/ui/table.tsx@86c813ec:18`; `apps/design-system/content/docs/components/table.mdx@86c813ec:57`); the Data Grid demo's auto columns, with minimum widths, fill the grid (`apps/design-system/registry/default/example/data-grid-demo.tsx@86c813ec:24-73, 139-141`); DGV Fill mode | S + T, answered from the sources; the owner reviews |

**Contrast against each pack's background, computed from the pinned values:**

| Pack | `foreground` | `muted-foreground` | `tertiary-foreground` | muted vs tertiary |
|---|---|---|---|---|
| clay.light | 17.50 | 10.34 | 4.58 | 2.26 |
| clay.dark | 14.39 | 8.31 | 5.38 | 1.54 |
| supabase.light | 20.28 | 9.28 | 5.40 | 1.72 |
| supabase.dark | 15.99 | 9.80 | 6.52 | 1.50 |

Every value passes 4.5:1. Inherited and derived differ from each other by 1.50 to 2.26:1 only, so colour alone cannot tell them apart (WCAG 1.4.1). The cue that does is the derived column's italic header, which the inherited value's column does not have.

## The questions drafted for the owner

None is asked yet. Recommended first. Stage 4's pictures come first, and the questions go through the coordinator as one page.

- **Q1, values.**
  - **A:** rows 1 to 5 above.
  - **B:** v26 exactly. Inherited values are not italic but carry a drawn «↓» (an owner-drawn adornment).
  - **C:** today, italics for all three, with no legend.
- **Q2, units.**
  - **A:** in the window's headers only.
  - **B:** today, with no units.
  - Not offered: units in Excel's headers, which would rename every table column.
- **Q3, row header.**
  - **A:** none (row 11).
  - **B:** today's 40 px.
- **Q4, the «*» row.**
  - **A:** «* New zone» drawn across the row (row 12).
  - **B:** native, with the «*» in the row's first cell.
- **For review, not as questions:** rows 9, 10 and 13.

## Seen at intake, outside the body's list

- **Thousand separators:** mm values show «10000» where v26 and mock A show «10,000». Filed as its own issue, since a format change reaches Excel's tables.
- **Grid lines:** mock A draws row lines only, while Studio's grid draws both (`grid.css@86c813ec:13-16`, W-S7 row 1's basis).
- **Header look:** light packs keep Windows' raised header, where Supabase's Table header has a `bg-200` fill and `foreground-lighter` text (`table.tsx@86c813ec:31, 72`). Either point may join this study at stage 3 if the coordinator agrees.
- **Cage's Type column:** after #1376 it shows the same type in every row; mock A has none. That is 1299's.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

