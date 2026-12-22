import io
src = io.open("sheet-v2.md", encoding="utf-8").read()
R = []

def rep(old, new):
    R.append((old, new))

rep("**Stage 5, round 2: the mock after round 1's fixes, and the reference sheet re-classed.**",
    "**Stage 5, round 3: the mock after round 2's fixes, and the reference sheet re-classed.**")
rep("The mock is `claude/1379-drawing-pane-mock` at **6b861bbf**, which never merges; it holds main up to b3b3c55f, #1507's true helix included.",
    "The mock is `claude/1379-drawing-pane-mock` at **72fee667**, which never merges. It holds main up to 6c42ab85, which includes #1507's true helix, #1545's client size and #1500's stopped bars.")
rep("- **80 pictures:** 40 states,", "- **94 pictures:** 47 states,")
rep("- **Clay light, 28 states:**", "- **Clay light, 35 states:**")
rep("  - a section reached by the keyboard;\n",
    "  - a section reached by the keyboard, Tab to the last section, and Page Down from there;\n"
    "  - the pane's first open after a row was chosen, under keep and under blank;\n"
    "  - a drawn type while another type is left out;\n")
rep("  - the build before #1415 (interim), with today's switch and Export;\n",
    "  - the build before #1415 (interim), with today's switch and Export, in three states: P2; a fresh window with the pane never opened; and from a drawn type to a left-out one;\n")
rep("- **The sections, wide cells (P1, 1100 × 640):**",
    "- **The elevation's height rule** (the body less the sections' first row) **never acts at either size.** The elevation is 606 px, the floor, in every line of the log.\n"
    "  - The first row takes 528 px at 1100 × 640 and 513 px at 600 × 400 (the log's `first=`).\n"
    "  - So the rule acts only in a body over 788 DIP, a window over 921 DIP high at 1,100 wide, or over 778 DIP, 911 DIP high at 600 wide.\n"
    "- **Before a scroll** (round 2, G-O5), 106 px of the sections' first row shows at 1100 × 640, below the 606-px elevation and its 24-px padding and gap. None shows at 600 × 400.\n"
    "  - Wide: 106 of section A's 360-px cell.\n"
    "  - Three to a row: 106 of each of A's, B's and C's 119-px cells.\n"
    "- **The sections, wide cells (P1, 1100 × 640):**")
rep("  - band as an outline: bars 3.74:1, rings 3.33:1;\n  - band filled at α 0.35 (as chosen): bars 2.19:1, rings 1.95:1.\n",
    "  - band as an outline: bars 3.74:1, rings 3.33:1, and the outline itself 3.96:1;\n"
    "  - round 2 (S10) sets the outline three of the page's pixels outside the outer bars. A row scan at 1100 × 640 finds 3 px of concrete between them on each side; they touched before, at 1.06:1;\n"
    "  - band filled at α 0.35 (as chosen): bars 2.19:1, rings 1.95:1;\n"
    "  - in the dark packs every line on the concrete stands at 1.60:1 (Clay dark) and 1.94:1 (Mint dark), with or without the outline. That is main's #1273, not made worse here (reviewer E's scan; adversary 3 agrees).\n")
rep("  - the trace of follows is in each line's `pane` field.\n",
    "  - the trace of follows is in each line's `pane` field;\n"
    "  - **the first open:** with P2 chosen before the pane opens, it draws P2 under both keep and blank (`o1a-first-open-*`);\n"
    "  - **the keyboard:** Tab to the last section scrolls it into view (1310 of 1454 px at 1100 × 640). Page Down then reaches the end: 1454, and 1769 of 1769 at 600 × 400;\n"
    "  - **Export in the interim:** a fresh window, with the pane never opened, exports the row's type (P2, active). A left-out type turns it off, with the reason «The Drawing pane draws no pile type to export» (`o1a-interim-fresh`, `o1a-interim-left-out`).\n")
rep("An element this study does not change keeps the class its own study gave it, and says which study.",
    "An element this study does not change keeps the class its own study gave it, and names that study. An owner's answer on the record is cited by its comment id. Where its row in the record of departures is still to land, the row says so (adversary 3's accepted fix, round 2).")
rep("The page put in front sends its row again, and a rename is followed.",
    "The page put in front sends its row again, and a rename is followed. The pane's first open follows the page in front first (round 2, M-E1).")
rep("| 3, on «*» | 4d: a row with no drawn type (the «*» row, a blank Type, a mark that no type has) | **blank** (recommended): «This row has no pile type yet. Enter one in Type to draw it.», and D2 «Drawing». **keep:** the type shown stays | blank: `apps/design-system/content/docs/ui-patterns/empty-states.mdx@86c813ec:31` (an empty state says what to do next). keep: the study's own, so that moving through new rows redraws nothing | blank: S. keep: a study-backed departure, drawn beside blank for the owner |",
    "| 3, on «*» | 4d: a row with no drawn type (the «*» row, a blank Type, a mark that no type has) | **blank** (recommended): words that say what to do, and D2 «Drawing». The «*» row: «No pile type in this row yet. Fill in the row and add its zones on Cage to draw it.» A pile with no Type: «This pile has no type yet. Enter one in Type to draw it.» **keep:** the type shown stays, also beside a row with no type or a type that is not drawn. Nothing on the pane names the row it came from | Words: `apps/docs/content/guides/.../copywriting.mdx@86c813ec:156-172`, and an empty state says what to do next (`apps/design-system/content/docs/ui-patterns/empty-states.mdx@86c813ec:3`, `:6`). The pane stays with words, where Supabase's preview pane leaves when nothing is selected (`PreviewPane.tsx@86c813ec:130`, `if (!file) return null`): the study's own. keep: the study's own, so that moving through new rows redraws nothing | Words: S. The pane that stays, and keep: N, closed as study-backed proposals drawn side by side for the owner (`4d-blank-vs-keep`, `4d-piles-blank-vs-keep`) |")
rep("| (words) | A type the pane cannot draw | Under blank, a mark no type has: «Pile types has no type P3. Add it there to draw it.» Under keep, a type gone from the read: «P3 is no longer in Pile types.» (`o1a-piles-type-renamed-*`) | `empty-states.mdx@86c813ec:31` | S |",
    "| (words) | A type the pane cannot draw | Under blank, a mark no type has: «Pile types has no type P3. Add it there, or enter another type in this pile's Type.» Under keep, a type gone from the read: «P3 is no longer in Pile types. Add it back there to draw it again.» (`o1a-piles-type-renamed-*`). Each is said once when it appears (round 2, S11) | `copywriting.mdx@86c813ec:156-172`; `empty-states.mdx@86c813ec:3`, `:6`. The sentences are adversary 4's (round 2) | S |")
rep("| «Elevation, P1» (4) | The elevation's box | The body's height less the first row of sections, never under 404 DIP. The cage is fitted whole | `PreviewPane.tsx@86c813ec:78` (`bg-contain`). The floor is measured, as above | S (the fit). The floor: a study-backed value, put to the owner for review |",
    "| «Elevation, P1» (4) | The elevation's box | The body's height less the first row of sections, never under 404 DIP. The cage is fitted whole. At both sizes the floor decides: the rule acts only in a window over 911 to 921 DIP high (measured above) | `PreviewPane.tsx@86c813ec:78` (`bg-contain`). The floor is measured, as above | S (the fit). The floor and the rule: N, closed as study-backed values put to the owner |")
rep("| 4 | The spiral at fit | **The band's outline, with no fill** (recommended). The true turns show once zoomed (`o1a-zoom`) | The owner's answer «(c) Band at fit (Recommended)» (-7948907845). The fill drawn on that page fails WCAG 1.4.11. The outline keeps every value the system's and passes (mbi-design stage 3: «look for a composition that keeps the system's values»). #1454 and #1507 draw the band too | G: Supabase draws no reinforcement, and the owner chose the source. Its row lands with the build. The outline is for the owner to confirm |",
    "| 4 | The spiral at fit | **The band's outline, with no fill** (recommended), set three of the page's pixels outside the outer bars. The true turns show once zoomed (`o1a-zoom`) | The owner's answer «(c) Band at fit (Recommended)» (-7948907845). The fill drawn on that page fails WCAG 1.4.11. The outline keeps every value the system's: bars 3.74:1, rings 3.33:1 and the outline 3.96:1 in light, and main's #1273 in dark (mbi-design stage 3: «look for a composition that keeps the system's values»). Main draws #1507's true helix at fit. The band at fit is #1454's work, and #1379's build drops `MockDensity` | M: the owner's answer (-7948907845). Its row in the record of departures lands with #1454's build, which draws the band. The outline is for the owner to confirm |")
rep("| 4 | The elevation's labels and title | Unchanged (`ElevationScene.cs@e87a8009:378-414`) | RebarX's drawing (#310, R2) | not this study's |",
    "| 4 | The elevation's labels and title | Unchanged (`ElevationScene.cs@e87a8009:378-414`). A long mark's title is cut, and runs into the levels: #1593 | RebarX's drawing (#310, R2), as the owner decided it on #1313 (-7905884133) and #1328 | M: the owner's decisions, unchanged here |")
rep("| «Section A, P1» (5) | The sections | **wide** (recommended): one column while two 230-DIP cells do not fit, more where they do. Each cell is as tall as it is wide, at most 240 DIP. Gaps 16 | `apps/studio/components/interfaces/Auth/Overview/OverviewLearnMore.tsx@86c813ec:121` (`grid-cols-1 lg:grid-cols-3 gap-4`: one column when narrow). 230 DIP is the body's width inside its padding at the least window, the session's translation of `lg:`. 240 DIP is today's section height (`RebarXDrawingTab.cs@e87a8009:43`) | S |",
    "| «Section A, P1» (5) | The sections | **wide** (recommended): one column while two 230-DIP cells do not fit, more where they do. Each cell is as tall as it is wide, at most 240 DIP. Gaps 16. The layout and its 230 are the platform's (`PaneCells`, `PaneSpacing.WideCellDip`, in P1's PR) | `apps/studio/components/interfaces/Auth/Overview/OverviewLearnMore.tsx@86c813ec:121` (`grid-cols-1 lg:grid-cols-3 gap-4`: one column when narrow). The study's own: the 230-DIP threshold (the body's width inside its padding at the least window, for `lg:`), the square cell, and the 240-DIP cap (today's section height, `RebarXDrawingTab.cs@e87a8009:43`) | S (one column when narrow; gap-4). The 230, the square cell and the 240 cap: N, closed as study-backed values on the page |")
rep("| 5 | The sections, three to a row | Stage 4's rule, cells down to 72 DIP: 0.99-DIP dots, 5.19 DIP apart | Stage 3 part 1 (-7947494310). Round 1's must (B-M3) | drawn beside wide; not recommended |",
    "| 5 | The sections, three to a row | Stage 4's rule, cells down to 72 DIP: 0.99-DIP dots, 5.19 DIP apart | Stage 3 part 1 (-7947494310). Round 1's must (B-M3) | N: the study's own, drawn beside wide; not recommended |")
rep("| «Section A / 14H20 …» (6) | A section's caption | 16 DIP under its cell: «Section A», then one line for each set of bars: «14H20», «H10@150», «Ring H16@2000». Laps are counted: «8H20, lapped: 16 bars». The bars are the canvas's accessible description too | Place: a card's `p-4` and its lines' `gap-1`, `OverviewLearnMore.tsx@86c813ec:137-138`. Words: the drawing's own notation (`ElevationScene.cs@e87a8009:397-398`; the title's «@ 2.00 m», `:552`, is #674's), read against `copywriting.mdx@86c813ec` | S (place). Words: the product's own |",
    "| «Section A / 20H25 …» (6) | A section's caption | 16 DIP under its cell: «Section A», then one line for each set of bars: «20H25», «H12@100», «Ring H20@2000». It counts the lines the cut holds, then their bars: «10H25, lapped: 20 bars» where each of 10 lines holds two (`o1a-five-cuts`, D, on main's #1500). The bars are the canvas's accessible description too | Place: a card's `p-4`, `OverviewLearnMore.tsx@86c813ec:137`. Notation: the drawing's (`ElevationScene.cs@e87a8009:397-398`), read against `copywriting.mdx@86c813ec`. «, lapped: N bars» and the «Ring» line are new strings | S (place; notation). The new strings: N, closed as the study's proposal on the page |")
rep("| «Not drawn: P3 (Error)» | The chosen type left out | Unchanged words, in place of its drawings | `empty-states.mdx@86c813ec:31, 39`; R2f2's answer (#310 -7736065657); «(Error)» is #1464's | S, as R2f2 gave it |",
    "| «Not drawn: P3 (Error)» | The chosen type left out | Unchanged words, in place of its drawings | `empty-states.mdx@86c813ec:31, 39`; R2f2's answer (#310 -7736065657); «(Error)» is #1464's | S |")
rep("| (the list) | The other left-out types | Unchanged: after the sections, one to a line | R2f2 (#310 -7736065657) | as R2f2 gave it |",
    "| (the list) | The other left-out types | Unchanged: first, above the drawings, one to a line, as main has it (`RebarXDrawingTab.cs@e87a8009:236-242`; `o1a-left-out-other`) | R2f2's answer (#310 -7736065657) | M: the owner's answer |")
rep("| (refused) | A table that cannot be read | «Not drawn: the table RebarX_SpiralZones could not be read (Busy)», as Cage's row and the page say it | `empty-states.mdx@86c813ec:31`; the words are main's (`RebarXContent.cs@e87a8009:583`) | S |",
    "| (refused) | A table that cannot be read | «Not drawn: the table RebarX_SpiralZones could not be read (Busy)», as Cage's row and the page say it. #1591 proposes words with a next step, for all three places | `empty-states.mdx@86c813ec:31`; the words are main's (`RebarXContent.cs@6c42ab85:586`) | S |")
rep("| The canvas's own failure state (`DrawingCanvas.cs@e87a8009:78`; #141). The link opens nothing in the window yet: #1169's | as #141 gave it |",
    "| The canvas's own failure state (`DrawingCanvas.cs@e87a8009:78`): #149's stage 2, row 12 (-7769047417), `copywriting.mdx@86c813ec`. The link opens nothing in the window yet: #1169's | S (#149) |")
rep("| O1 A (#1167 -7888806639); the ruling (-7944715267, items 1 and 3) | placement on record |",
    "| O1 A (#1167 -7888806639). The coordinator's ruling «O1 A stands» (-7944715267) sets the order in items 1 and 3; its item 4 leaves the placement to the owner | N, closed on the stage-6 page: the owner confirms the placement |")
rep("A followed change is said through UI Automation's notification (ActionCompleted, MostRecent)",
    "A change of heading or words is said once, followed or not (round 2, S11), through UI Automation's notification (ActionCompleted, MostRecent)")
rep("| (keys) | The keyboard | Tab reaches the elevation, then each section in order. The body scrolls to the one focused (`o1a-keyboard`) | Profile §3 | T |",
    "| (keys) | The keyboard | Tab reaches the elevation, then each section in order. The body scrolls to the one focused (`o1a-keyboard`, `o1a-keyboard-last`). Page Up, Page Down, Ctrl+Home and Ctrl+End scroll the body from any part of it (`o1a-keyboard-pagedown`; round 2, M-E3) | Profile §3; WCAG 2.1.1 | T |")
rep("| One scrolling column; padding 16, gaps 16 (`PaneSpacing`, in P1's PR) |",
    "| One scrolling column; padding 16, gaps 16 (`PaneSpacing`), the cells laid out by `PaneCells`; both in P1's PR |")
rep("No row is N.\n",
    "**The N rows**, each closed on the stage-6 page as a study-backed proposal or value:\n"
    "- 4d's pane that stays with words, and keep;\n"
    "- the floor and the height rule;\n"
    "- the 230-DIP threshold, the square cell and the 240 cap;\n"
    "- three to a row;\n"
    "- the caption's new strings;\n"
    "- the interim's placement, which the ruling's item 4 leaves to the owner.\n")
rep("1. **4d:** blank (recommended, S) beside keep (`4d-blank-vs-keep`, `4d-piles-blank-vs-keep`).",
    "1. **4d:** blank (recommended) beside keep (`4d-blank-vs-keep`, `4d-piles-blank-vs-keep`). keep: the type shown stays, also beside a row with no type or with a type that is not drawn; nothing on the pane names the row it came from.")
rep("2. **The spiral at fit:** the band's outline (recommended; 3.74:1 and 3.33:1) beside the fill as chosen (2.19:1 and 1.95:1) (`band-outline-vs-fill`).",
    "2. **The spiral at fit:** the band's outline (recommended; bars 3.74:1, rings 3.33:1, the outline 3.96:1, 3 px off the bars) beside the fill as chosen (2.19:1 and 1.95:1) (`band-outline-vs-fill`).")
rep("3. **The sections:** wide (recommended, S) beside three to a row (`cells-wide-vs-three`).",
    "3. **The sections:** wide (recommended) beside three to a row (`cells-wide-vs-three`). Before a scroll at 1100 × 640, wide shows 106 of section A's 360 px, and three shows 106 of each of three 119-px cells.")
rep("   - the floor, 404 DIP;\n",
    "   - the floor, 404 DIP, and the height rule, which acts only above about 911 to 921 DIP;\n"
    "   - the N values above;\n")
rep("- **The order (round 1's D-M1):** #1379's build keeps the switch and Export until #1415's PR lands.\n",
    "- **The order (round 1's D-M1):** #1379's build keeps the switch and Export until #1415's PR lands.\n"
    "- **Other PRs on the same code (round 2, S3):**\n"
    "  - #1534 and #1515 are merged, and the mock takes them;\n"
    "  - #1546 changes paper only;\n"
    "  - #1519 and #1562 are open and meet the mock's hooks in `Bind` and `CreatePageBody`. The build's order against them is the coordinator's call.\n"
    "- **#1379's build and #1454 (round 2, S4):** if the pane's build lands first, it draws main's true helix at fit until #1454 draws the band. The build drops `MockDensity`.\n"
    "- **Filed from round 2:** #1591 (words for a table that cannot be read), #1592 (the build's optional items), #1593 (a long mark's title, for #1328), and a comment on #1517 (ToolStrip tooltips).\n")
rep("  - P3 (#1503), with `PageArea`'s same gap.\n",
    "  - P3 (#1503), with `PageArea`'s same gap;\n"
    "  - `PaneCells`, the cells' layout, and `PaneSpacing.WideCellDip`;\n"
    "  - `PlaceKeepingPanel`'s Page Up, Page Down, Ctrl+Home and Ctrl+End.\n")
rep("comp-final4/`", "comp-final5/`")
rep("scratchpad/final4/`", "scratchpad/final5/`")
rep("tmp-final4/mbix-1379-o1a.jsonl`", "tmp-final5/mbix-1379-o1a.jsonl` (the `first=` field: `tmp-try21/`, three states)")
rep("`git diff b3b3c55f..6b861bbf` (main as merged in)", "`git diff 6c42ab85..72fee667` (main as merged in)")

out = src
for old, new in R:
    n = out.count(old)
    if n != 1:
        raise SystemExit("not once (%d): %s" % (n, old[:90]))
    out = out.replace(old, new)
io.open("sheet-v3.md", "w", encoding="utf-8", newline="").write(out)
print("ok", len(R), "edits")
