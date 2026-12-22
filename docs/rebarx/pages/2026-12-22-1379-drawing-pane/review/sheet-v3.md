**Stage 5, round 3: the mock after round 2's fixes, and the reference sheet re-classed.** By «#1379: Drawing pane, from hand-over 4» (local_a9ae7526), 2026-12-22. The mock is `claude/1379-drawing-pane-mock` at **72fee667**, which never merges. It holds main up to 6c42ab85, which includes #1507's true helix, #1545's client size and #1500's stopped bars. Supabase is cited at `86c813ec`, main at `e87a8009`.

### What was captured
- **94 pictures:** 47 states, each at 1100 × 640 and at the window's least size, 600 × 400, captured at 150 % (144 DPI). The client sizes are true: 1650 × 960 and 900 × 600 px (#1526's fix).
- **Clay light, 35 states:**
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
  - a section reached by the keyboard, Tab to the last section, and Page Down from there;
  - the pane's first open after a row was chosen, under keep and under blank;
  - a drawn type while another type is left out;
  - the build before #1415 (interim), with today's switch and Export, in three states: P2; a fresh window with the pane never opened; and from a drawn type to a left-out one;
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
- **The elevation's height rule** (the body less the sections' first row) **never acts at either size.** The elevation is 606 px, the floor, in every line of the log.
  - The first row takes 528 px at 1100 × 640 and 513 px at 600 × 400 (the log's `first=`).
  - So the rule acts only in a body over 788 DIP, a window over 921 DIP high at 1,100 wide, or over 778 DIP, 911 DIP high at 600 wide.
- **Before a scroll** (round 2, G-O5), 106 px of the sections' first row shows at 1100 × 640, below the 606-px elevation and its 24-px padding and gap. None shows at 600 × 400.
  - Wide: 106 of section A's 360-px cell.
  - Three to a row: 106 of each of A's, B's and C's 119-px cells.
- **The sections, wide cells (P1, 1100 × 640):**
  - cells of 405 × 360 px;
  - bar dots of 4.33 DIP;
  - a least gap of 22.81 DIP between bars.
  
  Three to a row: 119-px cells, 0.99-DIP dots and a 5.19-DIP gap.
- **Contrast on the concrete (#D6D4CC, light):**
  - band as an outline: bars 3.74:1, rings 3.33:1, and the outline itself 3.96:1;
  - round 2 (S10) sets the outline three of the page's pixels outside the outer bars. A row scan at 1100 × 640 finds 3 px of concrete between them on each side; they touched before, at 1.06:1;
  - band filled at α 0.35 (as chosen): bars 2.19:1, rings 1.95:1;
  - in the dark packs every line on the concrete stands at 1.60:1 (Clay dark) and 1.94:1 (Mint dark), with or without the outline. That is main's #1273, not made worse here (reviewer E's scan; adversary 3 agrees).
  
  WCAG 1.4.11 asks 3:1.
- **Following:**
  - every follow state ends on the row the grid shows (`currentAfter`);
  - D2 names the type the body shows;
  - the trace of follows is in each line's `pane` field;
  - **the first open:** with P2 chosen before the pane opens, it draws P2 under both keep and blank (`o1a-first-open-*`);
  - **the keyboard:** Tab to the last section scrolls it into view (1310 of 1454 px at 1100 × 640). Page Down then reaches the end: 1454, and 1769 of 1769 at 600 × 400;
  - **Export in the interim:** a fresh window, with the pane never opened, exports the row's type (P2, active). A left-out type turns it off, with the reason «The Drawing pane draws no pile type to export» (`o1a-interim-fresh`, `o1a-interim-left-out`).

### The reference sheet
Classes are the six of mbi-design stage 2:
- S: Supabase;
- T: kept native or translated;
- M: a mandate row;
- R: a rule;
- G: a gap row;
- N: no source.

An element this study does not change keeps the class its own study gave it, and names that study. An owner's answer on the record is cited by its comment id. Where its row in the record of departures is still to land, the row says so (adversary 3's accepted fix, round 2). Markers are the numbers each picture carries; `markers.md` names every one.

| Marker | Element | As drawn | Reference | Class |
|---|---|---|---|---|
| «Drawing» (2) | D1's tab | Unchanged | #181's map, row D1 (-7741051762): `TabControl` | T (#181) |
| «Pile type P1» (1) | D2's title | Names the type the body shows, the mark as typed, «&» included. «Drawing», the tab's own name, while no type is shown | `apps/design-system/content/docs/components/sheet.mdx@86c813ec:15-27` (#181 row D2: S). Studio's sheets name the item shown: `ProviderForm.tsx@86c813ec:217`, `EdgeFunctionTesterSheet.tsx@86c813ec:338`, `QueueSettings.tsx@86c813ec:251`. «Pile type» is the table's own name (`RebarXTables.cs@e87a8009:208`) | S. Needs P1 (#1431) |
| 1, long | D2's title, cut | A mark too long for the room ends in «…» before the ⌄. The whole mark is in its tooltip and its accessible name | `apps/studio/components/interfaces/Auth/Hooks/CreateHookSheet.tsx@86c813ec:308` (`<SheetTitle className="truncate">`). The tooltip: `apps/design-system/content/docs/components/tooltip.mdx@86c813ec`, drawn as WinForms' `ToolTip` (profile §3) | S (the cut); T (the tooltip) |
| «The page's current row» (3) | The type shown | Pile types: the row's Type. Piles: the pile's Type (B-02 → P3). Cage: 1299c's chosen type. **Only the page in front drives it.** The page put in front sends its row again, and a rename is followed. The pane's first open follows the page in front first (round 2, M-E1). Excel's selection on a row of the table drives it as the page's row does; one that maps to no row sends nothing | `apps/studio/components/interfaces/Storage/StorageExplorer/PreviewPane.tsx@86c813ec:118-122`: the pane shows the selected file | S. Needs P2 (#1432), with the additions below |
| 3, on «*» | 4d: a row with no drawn type (the «*» row, a blank Type, a mark that no type has) | **blank** (recommended): words that say what to do, and D2 «Drawing». The «*» row: «No pile type in this row yet. Fill in the row and add its zones on Cage to draw it.» A pile with no Type: «This pile has no type yet. Enter one in Type to draw it.» **keep:** the type shown stays, also beside a row with no type or a type that is not drawn. Nothing on the pane names the row it came from | Words: `apps/design-system/content/docs/copywriting.mdx@86c813ec:156-172`, and an empty state says what to do next (`apps/design-system/content/docs/ui-patterns/empty-states.mdx@86c813ec:3`, `:6`). The pane stays with words, where Supabase's preview pane leaves when nothing is selected (`PreviewPane.tsx@86c813ec:130`, `if (!file) return null`): the study's own. keep: the study's own, so that moving through new rows redraws nothing | Words: S. The pane that stays, and keep: N, closed as study-backed proposals drawn side by side for the owner (`4d-blank-vs-keep`, `4d-piles-blank-vs-keep`) |
| (words) | A type the pane cannot draw | Under blank, a mark no type has: «Pile types has no type P3. Add it there, or enter another type in this pile's Type.» Under keep, a type gone from the read: «P3 is no longer in Pile types. Add it back there to draw it again.» (`o1a-piles-type-renamed-*`). Each is said once when it appears (round 2, S11) | `copywriting.mdx@86c813ec:156-172`; `empty-states.mdx@86c813ec:3`, `:6`. The sentences are adversary 4's (round 2) | S |
| — (the log) | 4e: before a row is chosen | The page's current row from the open (P1; A-01). The first drawn type only for an empty table | Row 3. `TabRead.FirstDrawn`, `RebarXDrawingTab.cs@e87a8009:678` | S |
| «Elevation, P1» (4) | The elevation's box | The body's height less the first row of sections, never under 404 DIP. The cage is fitted whole. At both sizes the floor decides: the rule acts only in a window over 911 to 921 DIP high (measured above) | `PreviewPane.tsx@86c813ec:78` (`bg-contain`). The floor is measured, as above | S (the fit). The floor and the rule: N, closed as study-backed values put to the owner |
| 4 | The spiral at fit | **The band's outline, with no fill** (recommended), set three of the page's pixels outside the outer bars. The true turns show once zoomed (`o1a-zoom`) | The owner's answer «(c) Band at fit (Recommended)» (-7948907845). The fill drawn on that page fails WCAG 1.4.11. The outline keeps every value the system's: bars 3.74:1, rings 3.33:1 and the outline 3.96:1 in light, and main's #1273 in dark (mbi-design stage 3: «look for a composition that keeps the system's values»). Main draws #1507's true helix at fit. The band at fit is #1454's work, and #1379's build drops `MockDensity` | M: the owner's answer (-7948907845). Its row in the record of departures lands with #1454's build, which draws the band. The outline is for the owner to confirm |
| 4 | The elevation's labels and title | Unchanged (`ElevationScene.cs@e87a8009:378-414`). A long mark's title is cut, and runs into the levels: #1593 | RebarX's drawing (#310, R2), as the owner decided it on #1313 (-7905884133) and #1328 | M: the owner's decisions, unchanged here |
| «Section A, P1» (5) | The sections | **wide** (recommended): one column while two 230-DIP cells do not fit, more where they do. Each cell is as tall as it is wide, at most 240 DIP. Gaps 16. The layout and its 230 are the platform's (`PaneCells`, `PaneSpacing.WideCellDip`, in P1's PR) | `apps/studio/components/interfaces/Auth/Overview/OverviewLearnMore.tsx@86c813ec:121` (`grid-cols-1 lg:grid-cols-3 gap-4`: one column when narrow). The study's own: the 230-DIP threshold (the body's width inside its padding at the least window, for `lg:`), the square cell, and the 240-DIP cap (today's section height, `RebarXDrawingTab.cs@e87a8009:43`) | S (one column when narrow; gap-4). The 230, the square cell and the 240 cap: N, closed as study-backed values on the page |
| 5 | The sections, three to a row | Stage 4's rule, cells down to 72 DIP: 0.99-DIP dots, 5.19 DIP apart | Stage 3 part 1 (-7947494310). Round 1's must (B-M3) | N: the study's own, drawn beside wide; not recommended |
| «Section A / 20H25 …» (6) | A section's caption | 16 DIP under its cell: «Section A», then one line for each set of bars: «20H25», «H12@100», «Ring H20@2000». It counts the lines the cut holds, then their bars: «10H25, lapped: 20 bars» where each of 10 lines holds two (`o1a-five-cuts`, D, on main's #1500). The bars are the canvas's accessible description too | Place: a card's `p-4`, `OverviewLearnMore.tsx@86c813ec:137`. Notation: the drawing's (`ElevationScene.cs@e87a8009:397-398`), read against `copywriting.mdx@86c813ec`. «, lapped: N bars» and the «Ring» line are new strings | S (place; notation). The new strings: N, closed as the study's proposal on the page |
| Its colour | Captions and words | The pane's foreground, through P3 (#1503) | Profile §3: a native control takes the theme through what it exposes | T |
| (type) | The pane's text | Segoe UI 14 (`PageArea.NewFont`), measured and drawn through `TextRenderer`. Main's D1, D2 and D3 draw in Microsoft Sans Serif 8 pt through GDI+ (#1551) | Profile §3: D9, the owner's departure of 2026-11-30 | M (D9; its row is not in Oxygen's mandates yet). Needs P1 |
| «Not drawn: P3 (Error)» | The chosen type left out | Unchanged words, in place of its drawings | `empty-states.mdx@86c813ec:31, 39`; R2f2's answer (#310 -7736065657); «(Error)» is #1464's | S |
| (the list) | The other left-out types | Unchanged: first, above the drawings, one to a line, as main has it (`RebarXDrawingTab.cs@e87a8009:236-242`; `o1a-left-out-other`) | R2f2's answer (#310 -7736065657) | M: the owner's answer |
| «Nothing to draw yet.» | Nothing drawn | `DrawingCanvas.EmptyText` (`DrawingCanvas.cs@e87a8009:84`) | `empty-states.mdx@86c813ec:31` | S |
| (refused) | A table that cannot be read | «Not drawn: the table RebarX_SpiralZones could not be read (Busy)», as Cage's row and the page say it. #1591 proposes words with a next step, for all three places | `empty-states.mdx@86c813ec:31`; the words are main's (`RebarXContent.cs@6c42ab85:586`) | S |
| (failed) | A section that fails to paint | «Couldn't show this drawing.» and «Open the Log Viewer», inside the cell | The canvas's own failure state (`DrawingCanvas.cs@e87a8009:78`): #149's stage 2, row 12 (-7769047417), `copywriting.mdx@86c813ec`. The link opens nothing in the window yet: #1169's | S (#149) |
| today's 3 and 4 | Today's picker, switch and Export | O1 A drops the picker. **The build keeps today's switch and Export until #1415's PR** moves them to Output › Drawing (`o1a-interim-types-p2`). Export writes the type shown | O1 A (#1167 -7888806639). The coordinator's ruling «O1 A stands» (-7944715267) sets the order in items 1 and 3; its item 4 leaves the placement to the owner | N, closed on the stage-6 page: the owner confirms the placement |
| (names) | Assistive technology | «Elevation, P1», «Section A, P1». A change of heading or words is said once, followed or not (round 2, S11), through UI Automation's notification (ActionCompleted, MostRecent) | Profile §3. A live region's platform equivalent is `RaiseAutomationNotification` (.NET Framework 4.8) | T |
| (keys) | The keyboard | Tab reaches the elevation, then each section in order. The body scrolls to the one focused (`o1a-keyboard`, `o1a-keyboard-last`). Page Up, Page Down, Ctrl+Home and Ctrl+End scroll the body from any part of it (`o1a-keyboard-pagedown`; round 2, M-E3) | Profile §3; WCAG 2.1.1 | T |
| (the body) | The body | One scrolling column; padding 16, gaps 16 (`PaneSpacing`), the cells laid out by `PaneCells`; both in P1's PR | `PreviewPane.tsx@86c813ec:140` (`p-4`); `OverviewLearnMore.tsx@86c813ec:121` (`gap-4`) | S |

**The N rows**, each closed on the stage-6 page as a study-backed proposal or value:
- 4d's pane that stays with words, and keep;
- the floor and the height rule;
- the 230-DIP threshold, the square cell and the 240 cap;
- three to a row;
- the caption's new strings;
- the interim's placement, which the ruling's item 4 leaves to the owner.

### Cost: the build's spec (round 1's D-S1)
- **Canvases are reused.** A follow to another type of the same read sets the existing canvases' scenes, as today's `Show` does. Sections are made again only when their count differs, a canvas failed, or the read changed. Measured (`canvasesMadeAfterOpen`): P1 to P2, 2 canvases (three sections to two). A read remakes the body, as today's `Refill` does (`RebarXDrawingTab.cs@e87a8009:158-168`).
- **Follows coalesce.** One posted call draws the last follow. Under «keep», a row with no drawn type replaces no follow still to be drawn.
- **D2's title is redrawn alone.** `SideTab.HeadingChanged` makes the pane fit its title again, and the window is not redrawn.
- **The grid raises its row once its rebind ends**, and only when the row is another row, by sheet row and key. A rebind that keeps the row sends nothing (#1432 test 2).

### Departures and choices, side by side, for the owner (stage 6)
1. **4d:** blank (recommended) beside keep (`4d-blank-vs-keep`, `4d-piles-blank-vs-keep`). keep: the type shown stays, also beside a row with no type or with a type that is not drawn; nothing on the pane names the row it came from.
2. **The spiral at fit:** the band's outline (recommended; bars 3.74:1, rings 3.33:1, the outline 3.96:1, 3 px off the bars) beside the fill as chosen (2.19:1 and 1.95:1) (`band-outline-vs-fill`).
3. **The sections:** wide (recommended) beside three to a row (`cells-wide-vs-three`). Before a scroll at 1100 × 640, wide shows 106 of section A's 360 px, and three shows 106 of each of three 119-px cells.
4. **For review:**
   - the floor, 404 DIP, and the height rule, which acts only above about 911 to 921 DIP;
   - the N values above;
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
  - P3 (#1503), with `PageArea`'s same gap;
  - `PaneCells`, the cells' layout, and `PaneSpacing.WideCellDip`;
  - `PlaceKeepingPanel`'s Page Up, Page Down, Ctrl+Home and Ctrl+End.
- **The order (round 1's D-M1):** #1379's build keeps the switch and Export until #1415's PR lands.
- **Other PRs on the same code (round 2, S3):**
  - #1534 and #1515 are merged, and the mock takes them;
  - #1546 changes paper only;
  - #1519 and #1562 are open and meet the mock's hooks in `Bind` and `CreatePageBody`. The build's order against them is the coordinator's call.
- **#1379's build and #1454 (round 2, S4):** if the pane's build lands first, it draws main's true helix at fit until #1454 draws the band. The build drops `MockDensity`.
- **Filed from round 2:** #1591 (words for a table that cannot be read), #1592 (the build's optional items), #1593 (a long mark's title, for #1328), and a comment on #1517 (ToolStrip tooltips).

### Where things are
- The composed pictures: `<scratchpad>/comp-final5/`
- The single captures and `markers.md`: `<scratchpad>/final5/`
- The log: `<scratchpad>/tmp-final5/mbix-1379-o1a.jsonl` (the `first=` field: `tmp-try21/`, three states)
- The mock's code: `git diff 6c42ab85..72fee667` (main as merged in) in the worktree `<worktree>`. 1299c's 14 commits (`git log 827fd12d..d698659d`) are another study's.
