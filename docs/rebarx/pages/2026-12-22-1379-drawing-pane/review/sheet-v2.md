**Stage 5, round 2: the mock after round 1's fixes, and the reference sheet re-classed.** By «#1379: Drawing pane, from hand-over 4» (local_a9ae7526), 2026-12-22. The mock is `claude/1379-drawing-pane-mock` at **6b861bbf**, which never merges; it holds main up to b3b3c55f, #1507's true helix included. Supabase is cited at `86c813ec`, main at `e87a8009`.

### What was captured
- **80 pictures:** 40 states, each at 1100 × 640 and at the window's least size, 600 × 400, captured at 150 % (144 DPI). The client sizes are true: 1650 × 960 and 900 × 600 px (#1526's fix).
- **Clay light, 28 states:**
  - Pile types with P1 and with P2;
  - the «*» row, and a pile with no Type, each under 4d's «blank» and «keep»;
  - Piles with B-02;
  - the chosen type left out;
  - five cuts, Expand, zoomed;
  - Cage with 1299c's row (look A);
  - the page put in front again (page return), and Cage's own choice (cage switch);
  - a type renamed (P2 → P4), and a type's mark cleared in the workbook;
  - a pile's type renamed in the workbook while Piles stays in front, under keep and under blank;
  - a hidden page's grid rebinding while Pile types is in front (hidden rebind);
  - a table that cannot be read (refused), and a section that fails to paint;
  - a mark of 27 characters (long mark);
  - a section reached by the keyboard;
  - the build before #1415 (interim), with today's switch and Export;
  - the band as chosen, and the sections three to a row, each kept beside its recommended form;
  - today's #1315 layout.
- **Clay dark, Mint light, Mint dark and contrast:** P1, and the left-out type beside today's layout.
- **Composed:** each state with both sizes side by side. The departures are drawn side by side too: `4d-blank-vs-keep`, `4d-piles-blank-vs-keep`, `band-outline-vs-fill`, `cells-wide-vs-three` and `today-vs-o1a`.
- **Not drawn:**
  - loading, which the pane has none of (the read is the window's);
  - a theme or display scale changed while the window is open;
  - High Contrast Black: the capture desktop runs no system contrast theme, so the contrast pack shows the system's normal colours.

### Measurements, by script (the gallery's log, one JSON line a state and size)
- **The cage before any scroll:** 68 % at 600 × 400, where today's layout shows 45 %. At 1100 × 640 it shows whole in both.
- **The elevation's floor: 404 DIP.**
  - The most any measured shape needs is 402 DIP: a 600 mm × 30 m pile at 192 DPI, swept from 100 to 700 DIP in 2-DIP steps, every label compared on its glyphs' outline.
  - The floor adds one 2-DIP step of the sweep: the session's own margin.
  - A 600 mm × 40 m pile's «A» overlaps «0.00» at every height, so no floor fixes it. Filed as #1554, for #1328's label work.
- **The sections, wide cells (P1, 1100 × 640):**
  - cells of 405 × 360 px;
  - bar dots of 4.33 DIP;
  - a least gap of 22.81 DIP between bars.
  
  Three to a row: 119-px cells, 0.99-DIP dots and a 5.19-DIP gap.
- **Contrast on the concrete (#D6D4CC, light):**
  - band as an outline: bars 3.74:1, rings 3.33:1;
  - band filled at α 0.35 (as chosen): bars 2.19:1, rings 1.95:1.
  
  WCAG 1.4.11 asks 3:1.
- **Following:**
  - every follow state ends on the row the grid shows (`currentAfter`);
  - D2 names the type the body shows;
  - the trace of follows is in each line's `pane` field.

### The reference sheet
Classes are the six of mbi-design stage 2:
- S: Supabase;
- T: kept native or translated;
- M: a mandate row;
- R: a rule;
- G: a gap row;
- N: no source.

An element this study does not change keeps the class its own study gave it, and says which study. Markers are the numbers each picture carries; `markers.md` names every one.

| Marker | Element | As drawn | Reference | Class |
|---|---|---|---|---|
| «Drawing» (2) | D1's tab | Unchanged | #181's map, row D1 (-7741051762): `TabControl` | T (#181) |
| «Pile type P1» (1) | D2's title | Names the type the body shows, the mark as typed, «&» included. «Drawing», the tab's own name, while no type is shown | `apps/design-system/content/docs/components/sheet.mdx@86c813ec:15-27` (#181 row D2: S). Studio's sheets name the item shown: `ProviderForm.tsx@86c813ec:217`, `EdgeFunctionTesterSheet.tsx@86c813ec:338`, `QueueSettings.tsx@86c813ec:251`. «Pile type» is the table's own name (`RebarXTables.cs@e87a8009:208`) | S. Needs P1 (#1431) |
| 1, long | D2's title, cut | A mark too long for the room ends in «…» before the ⌄. The whole mark is in its tooltip and its accessible name | `apps/studio/components/interfaces/Auth/Hooks/CreateHookSheet.tsx@86c813ec:308` (`<SheetTitle className="truncate">`). The tooltip: `apps/design-system/content/docs/components/tooltip.mdx@86c813ec`, drawn as WinForms' `ToolTip` (profile §3) | S (the cut); T (the tooltip) |
| «The page's current row» (3) | The type shown | Pile types: the row's Type. Piles: the pile's Type (B-02 → P3). Cage: 1299c's chosen type. **Only the page in front drives it.** The page put in front sends its row again, and a rename is followed. Excel's selection on a row of the table drives it as the page's row does; one that maps to no row sends nothing | `apps/studio/components/interfaces/Storage/StorageExplorer/PreviewPane.tsx@86c813ec:118-122`: the pane shows the selected file | S. Needs P2 (#1432), with the additions below |
| 3, on «*» | 4d: a row with no drawn type (the «*» row, a blank Type, a mark that no type has) | **blank** (recommended): «This row has no pile type yet. Enter one in Type to draw it.», and D2 «Drawing». **keep:** the type shown stays | blank: `apps/design-system/content/docs/ui-patterns/empty-states.mdx@86c813ec:31` (an empty state says what to do next). keep: the study's own, so that moving through new rows redraws nothing | blank: S. keep: a study-backed departure, drawn beside blank for the owner |
| (words) | A type the pane cannot draw | Under blank, a mark no type has: «Pile types has no type P3. Add it there to draw it.» Under keep, a type gone from the read: «P3 is no longer in Pile types.» (`o1a-piles-type-renamed-*`) | `empty-states.mdx@86c813ec:31` | S |
| — (the log) | 4e: before a row is chosen | The page's current row from the open (P1; A-01). The first drawn type only for an empty table | Row 3. `TabRead.FirstDrawn`, `RebarXDrawingTab.cs@e87a8009:678` | S |
| «Elevation, P1» (4) | The elevation's box | The body's height less the first row of sections, never under 404 DIP. The cage is fitted whole | `PreviewPane.tsx@86c813ec:78` (`bg-contain`). The floor is measured, as above | S (the fit). The floor: a study-backed value, put to the owner for review |
| 4 | The spiral at fit | **The band's outline, with no fill** (recommended). The true turns show once zoomed (`o1a-zoom`) | The owner's answer «(c) Band at fit (Recommended)» (-7948907845). The fill drawn on that page fails WCAG 1.4.11. The outline keeps every value the system's and passes (mbi-design stage 3: «look for a composition that keeps the system's values»). #1454 and #1507 draw the band too | G: Supabase draws no reinforcement, and the owner chose the source. Its row lands with the build. The outline is for the owner to confirm |
| 4 | The elevation's labels and title | Unchanged (`ElevationScene.cs@e87a8009:378-414`) | RebarX's drawing (#310, R2) | not this study's |
| «Section A, P1» (5) | The sections | **wide** (recommended): one column while two 230-DIP cells do not fit, more where they do. Each cell is as tall as it is wide, at most 240 DIP. Gaps 16 | `apps/studio/components/interfaces/Auth/Overview/OverviewLearnMore.tsx@86c813ec:121` (`grid-cols-1 lg:grid-cols-3 gap-4`: one column when narrow). 230 DIP is the body's width inside its padding at the least window, the session's translation of `lg:`. 240 DIP is today's section height (`RebarXDrawingTab.cs@e87a8009:43`) | S |
| 5 | The sections, three to a row | Stage 4's rule, cells down to 72 DIP: 0.99-DIP dots, 5.19 DIP apart | Stage 3 part 1 (-7947494310). Round 1's must (B-M3) | drawn beside wide; not recommended |
| «Section A / 14H20 …» (6) | A section's caption | 16 DIP under its cell: «Section A», then one line for each set of bars: «14H20», «H10@150», «Ring H16@2000». Laps are counted: «8H20, lapped: 16 bars». The bars are the canvas's accessible description too | Place: a card's `p-4` and its lines' `gap-1`, `OverviewLearnMore.tsx@86c813ec:137-138`. Words: the drawing's own notation (`ElevationScene.cs@e87a8009:397-398`; the title's «@ 2.00 m», `:552`, is #674's), read against `copywriting.mdx@86c813ec` | S (place). Words: the product's own |
| Its colour | Captions and words | The pane's foreground, through P3 (#1503) | Profile §3: a native control takes the theme through what it exposes | T |
| (type) | The pane's text | Segoe UI 14 (`PageArea.NewFont`), measured and drawn through `TextRenderer`. Main's D1, D2 and D3 draw in Microsoft Sans Serif 8 pt through GDI+ (#1551) | Profile §3: D9, the owner's departure of 2026-11-30 | M (D9; its row is not in Oxygen's mandates yet). Needs P1 |
| «Not drawn: P3 (Error)» | The chosen type left out | Unchanged words, in place of its drawings | `empty-states.mdx@86c813ec:31, 39`; R2f2's answer (#310 -7736065657); «(Error)» is #1464's | S, as R2f2 gave it |
| (the list) | The other left-out types | Unchanged: after the sections, one to a line | R2f2 (#310 -7736065657) | as R2f2 gave it |
| «Nothing to draw yet.» | Nothing drawn | `DrawingCanvas.EmptyText` (`DrawingCanvas.cs@e87a8009:84`) | `empty-states.mdx@86c813ec:31` | S |
| (refused) | A table that cannot be read | «Not drawn: the table RebarX_SpiralZones could not be read (Busy)», as Cage's row and the page say it | `empty-states.mdx@86c813ec:31`; the words are main's (`RebarXContent.cs@e87a8009:583`) | S |
| (failed) | A section that fails to paint | «Couldn't show this drawing.» and «Open the Log Viewer», inside the cell | The canvas's own failure state (`DrawingCanvas.cs@e87a8009:78`; #141). The link opens nothing in the window yet: #1169's | as #141 gave it |
| today's 3 and 4 | Today's picker, switch and Export | O1 A drops the picker. **The build keeps today's switch and Export until #1415's PR** moves them to Output › Drawing (`o1a-interim-types-p2`). Export writes the type shown | O1 A (#1167 -7888806639); the ruling (-7944715267, items 1 and 3) | placement on record |
| (names) | Assistive technology | «Elevation, P1», «Section A, P1». A followed change is said through UI Automation's notification (ActionCompleted, MostRecent) | Profile §3. A live region's platform equivalent is `RaiseAutomationNotification` (.NET Framework 4.8) | T |
| (keys) | The keyboard | Tab reaches the elevation, then each section in order. The body scrolls to the one focused (`o1a-keyboard`) | Profile §3 | T |
| (the body) | The body | One scrolling column; padding 16, gaps 16 (`PaneSpacing`, in P1's PR) | `PreviewPane.tsx@86c813ec:140` (`p-4`); `OverviewLearnMore.tsx@86c813ec:121` (`gap-4`) | S |

No row is N.

### Cost: the build's spec (round 1's D-S1)
- **Canvases are reused.** A follow to another type of the same read sets the existing canvases' scenes, as today's `Show` does. Sections are made again only when their count differs, a canvas failed, or the read changed. Measured (`canvasesMadeAfterOpen`): P1 to P2, 2 canvases (three sections to two). A read remakes the body, as today's `Refill` does (`RebarXDrawingTab.cs@e87a8009:158-168`).
- **Follows coalesce.** One posted call draws the last follow. Under «keep», a row with no drawn type replaces no follow still to be drawn.
- **D2's title is redrawn alone.** `SideTab.HeadingChanged` makes the pane fit its title again, and the window is not redrawn.
- **The grid raises its row once its rebind ends**, and only when the row is another row, by sheet row and key. A rebind that keeps the row sends nothing (#1432 test 2).

### Departures and choices, side by side, for the owner (stage 6)
1. **4d:** blank (recommended, S) beside keep (`4d-blank-vs-keep`, `4d-piles-blank-vs-keep`).
2. **The spiral at fit:** the band's outline (recommended; 3.74:1 and 3.33:1) beside the fill as chosen (2.19:1 and 1.95:1) (`band-outline-vs-fill`).
3. **The sections:** wide (recommended, S) beside three to a row (`cells-wide-vs-three`).
4. **For review:**
   - the floor, 404 DIP;
   - the words in the rows above;
   - the placement, with today's #1315 beside O1 A (`today-vs-o1a`), item 4 of the ruling.

### For the coordinator (routing, not the owner's)
- **P2 (#1432), additions to its spec:**
  - the page put in front sends its row again;
  - «*» sends a clear under 4d's blank;
  - only the page in front drives the pane;
  - the hook raises after a rebind, and only for another row;
  - Excel's selection that maps to no row sends nothing;
  - Cage publishes its open choice once its page exists.
  
  The page-opened signal (-7955083108) still waits for the coordinator's word.
- **P1 (#1431), additions:**
  - the side pane's font through `TextRenderer`;
  - D2's «…» and tooltip, and «&»;
  - `PaneSpacing`;
  - `SideTab.HeadingChanged`;
  - P3 (#1503), with `PageArea`'s same gap.
- **The order (round 1's D-M1):** #1379's build keeps the switch and Export until #1415's PR lands.

### Where things are
- The composed pictures: `<scratchpad>/comp-final4/`
- The single captures and `markers.md`: `<scratchpad>/final4/`
- The log: `<scratchpad>/tmp-final4/mbix-1379-o1a.jsonl`
- The mock's code: `git diff b3b3c55f..6b861bbf` (main as merged in) in the worktree `<worktree>`. 1299c's 14 commits (`git log 827fd12d..d698659d`) are another study's.
