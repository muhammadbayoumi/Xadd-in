**Stage 4 of the study (mbi-design): the mock captured, its measurements, and the reference sheet.** By «#1379: Drawing pane, from hand-over 4» (local_a9ae7526), 2026-12-22. The mock is `claude/1379-drawing-pane-mock` at d1e40ee0 (98e6e696 drew the first 38 pictures; d1e40ee0 adds the Cage state), which never merges. Main is merged in at 827fd12d; main has gained no change to the window or RebarX's UI since then.

### What was captured
- **40 pictures** (38, then the Cage state's 2): each state at 1100 × 640 and at the window's least size, 600 × 400, composed side by side. They are captured at 150 % (144 DPI), the only display scale on this machine. 100 % and 200 % need the Virtual Display Driver (#172), as the profile records.
- **Clay light:**
  - Pile types with P1 and with P2;
  - the «*» row, «keep» beside «blank» (4d);
  - Piles with B-02;
  - the chosen type left out (P3 typed twice);
  - five cuts;
  - Expand;
  - zoomed (the true helix);
  - today's #1315 layout beside O1 A.
- **Clay dark, Mint light and contrast:** P1, and left out in O1 A beside today's layout.
- **Drawn last:** the Cage state, with 1299c's row (by the ruling -7948993737); see «Added after the sheet was posted» below.
- **Not drawn yet:** a drawing that fails; loading; the theme or the display's scale changed while the window is open. The stage-5 review checks the list.

### Measurements, by script (the gallery's log, `%TEMP%\mbix-1379-o1a.jsonl`)
- **4e, before any row is chosen.** The grid has a current row when the page opens, before any click: Pile types opens on P1 and Piles on A-01. So the pane follows the page's first row from the open. The fallback, the first drawn type, is needed only for an empty table.
- **9, the elevation's floor: 364 DIP.**
  - **How it was measured.** Each label is laid out as the renderer lays it, and compared on its glyphs' outline (the halo's path), not its line box. The heights run from 100 to 700 DIP in steps of 2, at both pane widths. O1 A's layout is held off during the sweep, so each height is the one asked for.
  - **What sets it:**

    | Labels that overlap | Up to (DIP) | Deepest (DIP) |
    |---|---|---|
    | «P1 · rings H20 @ 2.00 m» / «drawn 4× as tall as wide · vertical 0.27» | 362 | 8.3 |
    | five cuts: «11.00» / «D» | 346 | 6.0 |
    | five cuts: «10.00» / «D» | 344 | 6.0 |
    | five cuts: «20H25» / «H12@150» | 312 | 6.4 |
    | «18.00» / «P1 · rings H20 @ 2.00 m» | 256 | 6.2 |
    | «A» / «H12@100» | 226 | 4.3 |

  - **P1, the sample:** 364 with every label, and 258 without the title lines' pair.
  - **The five-cut P1, the most zones:** 364 with every label, and 348 without that pair.
  - **Width is not the limit.** The fit stops growing at about 575 DIP in the 1100 window's pane, and at about 450 in the 600 window's. Every pair separates below that.
  - **What it gives.**
    - At 1100 × 640, the whole cage and the first row of sections show without scrolling.
    - At 600 × 400, **87 %** of the cage shows before any scroll. Today's layout shows 56 %, by the same script, which is stage 3's figure (-7948907845).
    - A body below the floor would show the whole cage, and its labels would overlap, as the 240-DIP placeholder did.
- **10a, the sections at 72 DIP a cell.**
  - **Cells.** There are three cells to a row at both sizes: 85 DIP in the 1100 window, and 66–71 DIP in the 600 window, where the body's scroll bar takes the rest.
  - **Bar dots.** A dot is 0.7–1.4 DIP across. The least gap between two bars is 5.8 DIP in an 85-DIP cell and 3.7 DIP in a 66-DIP cell, at P1's 20H25. At P2's cut B it is 0.0, a contact lap: the two bars touch, as drawn.
  - **Captions.** Every caption wraps to three lines: «Section A-A» / «20H25 ·» / «H12@100», the «·» left at a line's end.

### The reference sheet
The marker numbers are those each picture carries; the capture's `markers.md` names every one. The rows are stage 2's (-7947332500), with stage 3 part 1's resolutions (-7947494310). S = Supabase at `86c813ec`.

| Marker | Element | As drawn | Reference | Class |
|---|---|---|---|---|
| «Drawing» (2) | D1's tab | Unchanged | The platform's (#181's map, row D1; W-S6 part 4, #900 -7868319099) | as approved |
| «Elevation and sections · P1» (1) | D2's title | Names what the body shows. With no type: «Elevation and sections» (the «*» row, blank) | `apps/design-system/content/docs/components/sheet.mdx@86c813ec:25`; Studio's sheets name the item shown (`ProviderForm.tsx@86c813ec:217`, `EdgeFunctionTesterSheet.tsx@86c813ec:338`, `QueueSettings.tsx@86c813ec:251`). Words: the view's own name (`RebarXDrawingTab.cs:49`) and the O1 page's «·» (`t6-sheet-placement/build.py:466`) | S; needs P1 (#1431) |
| ⌄ beside 1 | D2's ⌄ | Unchanged | `WindowButtons.cs:183`; #181's map, row D2 | as approved |
| «The page's current row» (3) | The type shown follows the page | Pile types: the row's mark. Piles: the pile's Type (B-02 → P3). Cage: 1299c's chosen type (not drawn yet) | `apps/studio/components/interfaces/Storage/StorageExplorer/PreviewPane.tsx@86c813ec:118-122`; Microsoft's list/details: «When an item in the list is selected, the details pane is updated» | S; needs P2 (#1432) |
| 3, on «*» | 4d: a row with no drawn mark | «keep» (P2 stays) beside «blank» («Nothing to draw yet.», the title without a type) | Microsoft's rule for the «*» row; the rest is the study's own | study-backed: the owner chooses |
| — (the log) | 4e: before a row is chosen | The page's current row from the open (measured: P1, A-01) | Microsoft's rule; today's fallback, `TabRead.FirstDrawn` (`RebarXDrawingTab.cs:671`) | study-backed, measured |
| «Elevation, P1» (4) | The elevation's box | The body's height less the sections' first row, down to a floor of 364 DIP; fitted whole | Microsoft's responsive design, «Resize»; `PreviewPane.tsx@86c813ec:78` (`bg-contain`) | 9: study-backed, measured; 9a: S |
| 4 | The spiral at fit | A band at fit; the true turns once zoomed (`o1a-zoom`) | The owner's answer «(c) Band at fit (Recommended)» (-7948907845); its renderer feature is #1454 | O |
| 4 | The elevation's labels | As today (`ElevationScene.cs:393-416`) | Today's drawing | as built |
| «Section A, P1» (5) | The sections row | Square cells, three or more to a row, the least 72 DIP; gaps 16; more wrap | `apps/studio/components/interfaces/Auth/Overview/OverviewLearnMore.tsx@86c813ec:121-140`; Microsoft's «Reflow» | S; 10a: study-backed, measured |
| «Section A-A / 20H25 · H12@100» (6) | A section's caption | A native `Label` 4 DIP under its cell: the section's name, then the bars at the cut | Place: `OverviewLearnMore.tsx@86c813ec:121-140`. Words: the elevation's own (`ElevationScene.cs:407-411`), «Section A-A» from the O1 page (`t6-sheet-placement/build.py:470`). The 4 DIP is the session's own choice of Supabase's `gap-1` | S (place); R (words); the 4: the session's own |
| Its colour | The captions' and words' colour | The pane's foreground, through P3 | Profile §3: a native control takes the theme through what it exposes | T; needs P3 (#1503) |
| «Not drawn: P3 (Error)» | The chosen type left out | Its words in place of its drawings; the title names P3 | `apps/design-system/content/docs/ui-patterns/empty-states.mdx@86c813ec:31, 39`; the owner's R2f2 answer, «يُذكر بجانب الرسم (مُوصى به)» (#310 -7736065657) | S, O |
| (the list) | The other left-out types | After the sections, one to a line, as today | The owner's R2f2 option (#310 -7736065657) | O |
| «Nothing to draw yet.» | Nothing drawn | `DrawingCanvas.EmptyText` | `empty-states.mdx@86c813ec:31` | S |
| today's 3 and 4 | Today's picker and view switch | The picker goes (row 4); the switch goes only in #1415's PR (row 7) | O1 A (#1167 -7888806639); the coordinator's ruling (-7944715267) | O |
| (names) | Names for assistive technology | «Elevation, P1», «Section A, P1»; the captions are native `Label`s | Profile §3 | T |
| (the body) | The body | One scrolling column, padding 16, gaps 16 | `PreviewPane.tsx@86c813ec:140` (`p-4`); `OverviewLearnMore.tsx@86c813ec:121` (`gap-4`) | S |



🤖 Generated with [Claude Code](https://claude.com/claude-code)

### Added after the sheet was posted: the Cage state (row 4a)
- State `clay-light-o1a-cage-look-a`: Cage, with 1299c's row of pile types in look A (an approved mock, #1291 Q1 A; the owner has not chosen between 1299c's looks A, B and C), P2 chosen in the row; the pane shows P2.
- Row 3 of the sheet (the type shown) on Cage: 1299c's chosen type, published to Cage's page selection as the Pile types row that holds it. Reference: #1299's row (1299c); class S via #1299.

### Where things are
- Composed pictures (each state, both sizes side by side; 4d keep beside blank; today beside O1 A): `<scratchpad>/comp-final/`
- Single captures and the marker file naming every numbered marker: `<scratchpad>/final/` (`markers.md`)
- The measurement log, one JSON line a state and size: `<temp>/mbix-1379-o1a.jsonl` (the last full run; the Cage line is at its end)
- The mock's code: worktree `<worktree>`, branch at d1e40ee0; `git diff origin/main...HEAD` shows everything the branch changes, 1299c's merged commits included. The mock's own changes are the commits a709fef3, 7956bedb and 98e6e696 (`git show <sha>`) and the merge d1e40ee0's own hunks (`git show --cc d1e40ee0`). 1299c's 14 commits (`git log 827fd12d..d698659d`) are another study's and are not under review here.
- The design today, for comparison: state `clay-light-today` and the `today-left-out` states.
