# #1379 stage 5, round 2: reviewer E

**Axes:** 1 (references), 2 (values), 3 (accessibility, measured), 4 (states) and 8 (the least size, 600 × 400).

**What was reviewed**
- The mock: `claude/1379-drawing-pane-mock` at **6b861bbf**. I read `git diff b3b3c55f..6b861bbf` and left out 1299c's commits.
- Main at **e87a8009**.
- Supabase at **86c813ec**.
- The reference sheet: `review/sheet-v2.md`, cited below as `sheet:line`.

**How it was measured**
- Scripts and their outputs are in `review/round2/E/`. They run Python 3 with PIL.
- Contrast is WCAG 2.x relative luminance (`contrast_lib.py`).
- The pictures are the single captures in `final4/`. In each PNG the window sits at x 49, y 40 (`capture.json`). Two crops are named where used.

I did not read round 1's files.

**Counts:**
- 3 must fix;
- 8 should fix;
- 4 optional;
- 2 questions.

---

## Must fix

### E-M1. At the first open, keep shows the wrong type and blank shows false words
**Axes 4 and 3, and 1 (the sheet's 4e row). Rank: must fix.**

**Claim**
- The page sends its current row when it is put in front. At that moment the Drawing tab's body does not exist yet, because the pane starts shut.
- A follow that arrives then is judged against drawings the tab has not read:
  - **Under keep,** the follow is thrown away. The first open then draws the first drawn type, whatever the row is.
  - **Under blank,** the recommended option, the mark is recorded as one no type has. The first open draws «Pile types has no type P1. Add it there to draw it.», and D2 says «Drawing». In fact P1 is in Pile types and is drawn.
- No picture shows the open, because the gallery opens the tab before every choice.

**Evidence**
- **The mock's code**, `RebarXDrawingTab.MockO1A.cs@6b861bbf`:
  - `Known` needs `_drawings` (:162-163). Only FillO1A sets it (:247, :251), and FillO1A runs only once a body exists.
  - With no body, a follow is applied at once (:119-122).
  - Under keep, an unknown mark returns at :114.
  - Under blank, an unknown mark sets `_followedBlank = true; _followedRaw = mark` (:170-174). Then :183 returns, because there is no body.
- **The open**
  - When the tab opens, `CreateBody` calls `Fill(reads, null)` (`RebarXDrawingTab.cs@6b861bbf:146-153`). Nothing asks for the row again.
  - Blank then draws `NoTypeWords(_followedRaw)` with no heading (:237-248).
  - Keep, which has no follow kept, draws `drawings.Types[0]` (:254, :281).
- **When the row is sent, and when the body is made**
  - The row is sent when the page's body gets its parent (`RebarXContent.cs@6b861bbf:356-361`).
  - The tab's body is made at the first `OpenTab` (`WindowView.cs@6b861bbf:249-253`). That call comes from D1.5 (`:374-379`) or from a click on the tab.
  - The gallery's own comment says a page that opens with the tab «leaves the pane closed» (`RebarXScenarios.cs@6b861bbf:359-360`).
- **The gallery never draws it**
  - Each scenario opens the tab in `Arrange` (`RebarXScenarios.Mock1379.cs@6b861bbf:177-178`).
  - `ScenarioHost.Build` runs `Arrange` before the first step (`ScenarioHost.cs@6b861bbf:38`).
  - The choice is step 1 (`Mock1379.cs:153`).
- **The log** (`log_evidence.py`, output in `log_evidence.txt`):
  - **types-p1:** `followed=` is empty and `trace=P1`. The open's follow was dropped; P1 shows only because it is Types[0].
  - **types-star-blank:** `shown=` is empty and `blank=True`, with `currentBeforeChoice` P1.
    - In O1 A, `_shownMark` is set only at :259 and :310, and nothing clears it.
    - Main's `Show`, which also sets it (`RebarXDrawingTab.cs@6b861bbf:379`), runs only in today's layout, from :294 and from the picker at :337.
    - So no type was ever drawn in that pane, the open included: the open took the blank branch.
  - **Canvases made after the open, keep against blank, in the same flow:** piles-notype 1 against 2, piles-type-renamed 1 against 2, cleared 6 against 7. Each blank flow makes the elevation that its keep flow kept from the open.
- **Two lines of the sheet are therefore false for the open:**
  - 4e, «The page's current row from the open (P1; A-01)» (sheet:70). Stage 4 said the same at -7955815804: «So the pane follows the page's first row from the open».
  - «every follow state ends on the row the grid shows» (sheet:47).
- **What the owner will meet.** The usual first use is to choose a row with the pane shut, then open the pane. With the grid on P2, keep shows P1 and blank shows false words.

**Fix**
- Judge no mark while `_drawings` is null. Keep the raw mark under both options.
- When the body is made, and FillO1A has read the drawings, follow the current row of the page in front, as `FollowFront` does after a read.
- Draw two states at both sizes, under keep and under blank: the first open with no click, and «P2 chosen with the pane shut, then the pane opened».
- Correct the 4e row.

### E-M2. The left-out list moved, the sheet says it is unchanged, and no picture shows it
**Axes 1, 4 and 8. Rank: must fix.**

**Claim**
- sheet:80 says the other left-out types are «Unchanged: after the sections … as R2f2 gave it».
- Main puts that list at the top of the body, under the picker and above the drawings. O1 A moves it below the last section.
- No picture shows a drawn type with another type left out.
- At 600 × 400 the list would start about 2,180 px down the body: more than five views of 400 px.

**Evidence**
- **Main**, `RebarXDrawingTab.cs@e87a8009:236-242`, stacks the picker, then `LeftOutList`, then the views. Each is docked to the top «so it lies under those added before it». With no drawn type, the list sits above the words (:228-231).
- **Main's pictures agree.** `RebarX-clay-dark-today-left-out-1100x640.png` shows «Not drawn: P3 (Error)» at about (1230..1430, 282..310), between the picker and the view switch (crop `crop-today-leftout-claydark.png`). The same holds in Mint light, Mint dark and contrast.
- **The mock**, `RebarXDrawingTab.MockO1A.cs@6b861bbf:284-287`, stacks the elevation, then the sections' row, then the list. Its own summary says so: «The types left out come after them (row 6)» (:28).
- **The record has said «as today» since stage 2:**
  - row 6 of -7947332500: «Listed after the drawings, one per line, as today»;
  - stage 4, -7955815804: «After the sections, one to a line, as today».
- **What R2f2 asked.** The answer is «يُذكر بجانب الرسم (مُوصى به)» (#310 -7736065657). Stage 2 reads it as the window's issues list beside the drawing. The end of a long scroll is not «beside the drawing».
- **No picture shows the case:**
  - `LeftOutRows` repeats P3 alone (`Mock1379.cs@6b861bbf:316-322`).
  - Both states that use it choose P3 (:48, :101). So the list holds only the chosen type, and its words fill the body.
  - The default rows leave nothing out: P1, P2 and P3 are all drawn (types-p1, types-p2, piles-b02).
- **Where the list would land at 600 × 400** (an estimate):
  - the padding, 24 px;
  - the elevation, 606 px;
  - a 24-px gap;
  - three sections, each 345 + 24 + about 115 px of caption, with two 24-px gaps between them. The caption height is measured from marker 6 in section-fails at 1100 × 640;
  - the list's own 24-px gap.

  That comes to about 2,180 px, in a 400-px view. E-M3 covers the keyboard.

**Fix**
- Keep main's place: the list first, under D2 and above the elevation. It can then be seen at 600 × 400 and reached at once, as R2f2 asked.
- Otherwise, draw the move (a drawn type with another left out, at both sizes) and put it to the owner as a departure.
- Either way, correct sheet:80.

### E-M3. The keyboard cannot bring a section's caption, or anything after the last section, into view
**Axis 3. Rank: must fix (WCAG 2.2, 2.1.1 Keyboard).**

**Claim**
- Tab scrolls the body only until the bottom of the focused canvas meets the bottom of the view. The focused section's caption, under it, stays out of view.
- Nothing after the last section can be scrolled into view by keyboard at all: not its caption, and not the left-out list that E-M2 puts there.
- This is new in O1 A. Main draws no visible captions and puts the list at the top.

**Evidence**
- **The o1a-keyboard pictures**, read by `keyboard_edge.py` (output in `keyboard_edge.txt`):
  - At 1100 × 640, the focused canvas's 3-px focus frame (89, 88, 86) ends at y 997–999. The window's edge is at 1000–1001. Marker 6, the caption «Section A / 20H25 / H12@100 / Ring H20@2000», is drawn at y 1021–1024, on the backdrop outside the window.
  - At 600 × 400 it is the same: the frame ends at 637–639, the edge is at 640–641, and marker 6 is at 661–664.
- **The code at 6b861bbf:**
  - Focus that comes from the keyboard goes to `base.ScrollToControl` (`PlaceKeepingPanel.cs:23-27`). That scrolls the least distance, so a control below the view ends at the view's bottom edge.
  - The captions and the list are Labels (`MockO1A.cs:302-306`, `:326`), which take no focus. The body is a Panel.
  - The canvas keeps the arrows, Home, Enter, Esc, + and − for itself (`DrawingCanvas.cs:391-409`).
  - No code in `platform/` or `modules/` handles Page Up or Page Down (I searched the whole tree), so no key scrolls the body.
  - Nothing that takes focus follows the last section (`MockO1A.cs:284-287`).
- **Who is affected.** Screen-reader users get each section's bars from the canvas's description (`MockO1A.cs:340`). A sighted person who uses only the keyboard does not.

**Fix**
- When a section takes focus, scroll its cell and its caption into view together. For example, on the canvas's `GotFocus`, scroll to the rectangle the two span.
- Put the left-out list before the drawings (E-M2).
- Or let the keyboard scroll the body: Page Up and Page Down while the focus is inside it.
- Draw the state «Tab to the last section» at 600 × 400.

---

## Should fix

### E-S1. 4d's citation says something else, and Supabase's own preview pane answers 4d differently
**Axis 1. Rank: should fix.**

- **The cited line says something else.**
  - `empty-states.mdx@86c813ec:31` is the «Informational» initial state. It shows «the initial state in the same presentation as the list when there is data».
  - It does not say that an empty state tells the user what to do next. The sheet cites it for that at sheet:68, and for the words of rows 69, 79, 81 and 82.
- **Where the sheet's point is made.**
  - «What to do next» is at `:3` («provide clear instruction for what to do about it») and `:6` («Ideally, they also provide a clear action for the user to take»).
  - The rule for the words is `copywriting.mdx@86c813ec:156-172`: «Explain what's missing, then how to add it» and «Include the action». The mock's own comment cites it (`MockO1A.cs@6b861bbf:295`).
- **Supabase's own preview pane leaves instead.**
  - For row 3, the sheet's S source is that preview pane (`PreviewPane.tsx@86c813ec:118-122`). It answers «nothing to show» with `if (!file) return null` (`:130`).
  - `FileExplorerRow.tsx@86c813ec:113` also clears the preview when several items are checked.
  - The sheet cites neither line. So «blank: S» holds for blank's words, but not for keeping the pane open to show them.
- **Fix**
  - Correct the cited lines.
  - Put `PreviewPane.tsx:130` beside 4d's two options, with the reason the pane stays open, or draw «the pane closes» as a third option.

### E-S2. Classes claimed S hold the session's own values, so «No row is N» does not hold
**Axes 1 and 2. Rank: should fix.**

- **The sections (sheet:74, classed S)**
  - `OverviewLearnMore.tsx@86c813ec:121` changes the number of columns at Tailwind's `lg`, a viewport 1,024 px wide. Supabase adds only `--breakpoint-xs: 480px` (`packages/config/css/theme.css@86c813ec:370`).
  - The mock changes columns when two 230-DIP cells fit the body (`MockO1A.cs@6b861bbf:65`, `:411`). That number is the session's own.
  - Nothing sources «as tall as it is wide».
  - The 240-DIP cap is main's `SectionHeightDip`, whose own comment reads «The session's own values (no design gives them)» (`RebarXDrawingTab.cs@e87a8009:40-43`).
- **The elevation's box (sheet:71)**
  - «The body's height less the first row of sections» has no source and no class.
  - It never acts in any drawn state. All 48 O1 A lines of the log give 606 px, which is the 404-DIP floor, at both sizes and in Expand (`log_evidence.txt`).
  - At 1100 × 640, Section A shows 106 of its 360 px before any scroll, and none of its caption.
- **The caption's place (sheet:76, classed S)**
  - `OverviewLearnMore.tsx:137-138` sets the title and the description `gap-1` apart, with the title an h4 and the description `text-sm text-foreground-lighter`.
  - The mock draws every line in one Label, in one size and one colour, with no gap (`MockO1A.cs:326`, `:338`; section-fails at 1100 × 640, marker 6).
- **Fix**
  - Class these as values the study stands behind, for the owner to review, as the floor already is.
  - Draw the caption's two levels, or say on the sheet that they are dropped.
  - Remove «No row is N» (sheet:89).

### E-S3. In the dark packs every line on the concrete is under 3:1, the band's outline included
**Axis 3. Rank: should fix.**

- **The measurements.** Colours were sampled across y 340 and down x 1435 of `RebarX-<pack>-o1a-types-p1-1100x640.png` (`scan_packs.txt`, `graphics_contrast.txt`):

  | Pack | Concrete | Band's outline | Bars | Rings |
  |---|---|---|---|---|
  | Clay dark | (84, 82, 76) | (217, 27, 102): 1.60:1 | (195, 74, 29): 1.61:1 | (14, 125, 135): 1.60:1 |
  | Mint dark | (71, 70, 65) | 1.94:1 | 1.94:1 | 1.94:1 |
  | Clay light | (214, 212, 204) | 3.96:1 | 3.74:1 | 3.33:1 |
  | Mint light | (216, 215, 210) | 4.08:1 | 3.85:1 | 3.43:1 |

- **What the sheet says.** It measures the light packs only (sheet:41-45), and at sheet:72 and sheet:99 it says the outline «passes».
- **The cause** is main's concrete wash in dark, #1273, which is still open. WCAG 1.4.11 asks 3:1 in every pack (profile §4).
- **Fix**
  - On the stage-6 page, say that the outline passes in the light packs.
  - Say that in the dark packs every line on the concrete stays at 1.60:1 (Clay) and 1.94:1 (Mint) until #1273 is fixed.
  - Link #1273 from row 4.

### E-S4. Only a followed change is said: read changes are silent, a shut pane speaks, and Excel is untested
**Axis 3. Rank: should fix (WCAG 4.1.3 is at stake).**

- **Read changes are silent.**
  - `Say` has one caller, `Apply` (`MockO1A.cs@6b861bbf:185`).
  - FillO1A also runs after a read, through `Refill` and then `FollowFront` (`RebarXContent.cs@6b861bbf:443-444`, `:761-762`), and at the open (`RebarXDrawingTab.cs@6b861bbf:152`). There it says nothing.
  - So these changes reach the pane in silence:
    - under keep, «P3 is no longer in Pile types.» The log's piles-type-renamed-keep line shows those words, and its last follow, P3, returned at :114;
    - under either option, the refused words, and a type that an edit leaves out.
  - Each of these is either the result of the user's own action or an error, which makes it a status message under 4.1.3.
- **A shut pane speaks.** `Say` checks only the handle (`:192`), never that the pane is shown. After a first open, with the pane shut again, each row move redraws the pane and raises «Pile type …» from a hidden pane. This follows from the code; no picture draws it.
- **Excel is untested.**
  - Whether the notification reaches Narrator inside Excel is still open. Which accessibility defaults the add-in's application domain gets is item 11 of `docs/stationx/facts-ui-build.md@6b861bbf:840-842`; `:502-505` explains why it matters.
  - No config in the whole tree sets `AppContextSwitchOverrides`.
  - `Say` also throws away the bool that `TableEditor.Access.cs@6b861bbf:102` keeps as `LastAnnouncementRaised` for its tests.
- **Fix**
  - Say each change of what the pane shows (its heading and its words) from the end of FillO1A, and only while the pane is shown.
  - Keep the bool for a test.
  - Make item 11's answer the condition of this row's T class.

### E-S5. The keyboard walk that the profile asks for is not drawn
**Axis 4 (and 3). Rank: should fix.**

- sheet:86 covers Tab alone. The profile's state (`mbi-design-profile.md:298-301`) asks what Tab, Shift+Tab, Enter and the arrows do on each control, and where a key typed next lands.
- None of these is described:
  - Shift+Tab from the elevation.
  - The canvas's own keys on main: the arrows select a bar, Enter goes to its row, Esc clears, Home fits, + and − zoom, and Ctrl+arrows pan (`DrawingCanvas.cs@6b861bbf:391-460`).
  - Where Tab goes after the last section.
  - How the keyboard gets back to the page's grid. O1 A drops the picker, so the grid is now the only way to change the type.
  - What the pane shows after Enter on a bar moves the grid's row (GoToRow), since the pane follows that row.
- **Fix.** Walk these keys and write the results into the keys row. Draw the two that move the pane: Enter on a bar, and Tab after the last section.

### E-S6. Profile states that are neither drawn nor given a reason
**Axis 4. Rank: should fix.**

- **States the sheet leaves out.** The profile's list (`mbi-design-profile.md:288-293`) has four states that neither the «What was captured» list nor the «Not drawn» list (sheet:3-27) mentions:
  - Protected View;
  - a read-only workbook;
  - the workbook closed or switched while the window is open;
  - a module switched off remotely.
- **A state with no reason.** «The theme or the scale changed while the window is open» is listed as not drawn, but no reason is given.
- **A state this study adds, not drawn: rows moved while the pane is shut after a first open.**
  - Follow then redraws a hidden body and says the change (E-S4).
  - The follow state, `_followed` and `_shownMark`, outlives a read (:254, :270-279).
  - If the content survives a workbook switch, a new workbook without that mark would get «P2 is no longer in Pile types.». That needs drawing to check.
- **Fix.** Draw what the gallery can: the workbook switched (through the workbook that `OpenTakingData` builds), and rows moved with the pane shut. Give each of the others its reason on the sheet.

### E-S7. A long mark: the elevation's title is cut at both edges, misnames the type, and overlaps at the floor
**Axis 8. Rank: should fix.**

- **What the picture shows.** In `RebarX-clay-light-o1a-long-mark-1100x640.png`, at about (1243..1655, 676..705) (crop `zoom-longmark-title.png`):
  - The title reads «4-NORTH-ABUTMENT-TEMPORARY · rings H20 @ 2.00 r». The canvas cuts off the «P» and half of the «m», so the drawing names a type that does not exist.
  - The title runs into «18.00» and into the line «drawn 4× as tall as wide · vertical 0.27».
- **It happens at the 404-DIP floor.** The floor's sweep ran only on types-p1 and five-cuts (`Mock1379.cs@6b861bbf:44`, `:102`), so it never measured a long mark.
- **O1 A makes the canvas narrower.** Its padding takes 48 px off today's canvas: 405 against 453 px at 1100 × 640, and 345 against 393 px at 600 × 400 (log).
- **The code is main's.** The title comes from `ElevationScene.cs@e87a8009:410`, which sheet:73 calls «not this study's».
- **No issue records it.** I searched «elevation title clipped», «long mark title», «title wider than the canvas» and «mark too long elevation».
- **Fix**
  - File it for #1328's label work, as #1554 was filed.
  - Name it on the stage-6 page beside the floor.
  - On the sheet, give the long-mark state as the place it is seen.

### E-S8. D2's cut heading: its tooltip hides after five seconds, and the keyboard never opens it
**Axes 3 and 8. Rank: should fix (WCAG 1.4.13, persistent).**

- **The tooltip hides.**
  - D2's strip shows its items' tooltips (`SidePaneParts.cs@6b861bbf:68`). The mock puts the cut heading's tooltip on that strip at `:309`.
  - The strip's ToolTip keeps the Windows Forms default `AutoPopDelay` of 5,000 ms. So the whole mark disappears while the pointer still rests on it.
  - In the same branch, ChoiceRow keeps its tooltips up for WCAG 1.4.13 (`ChoiceRow.cs@6b861bbf:314-316`, «stage 5 round 2, should fix 1»).
- **The keyboard never opens it.**
  - The title is a `ToolStripLabel` (`:70`), which takes no focus, so no key opens the tooltip.
  - Supabase's tooltip opens «when the element receives keyboard focus or the mouse hovers over it» (`tooltip.mdx@86c813ec:3`).
- **At 600 × 400** two marks that differ only at the end read the same in D2.
  - Assistive technology gets the whole mark from the accessible name (`:310`).
  - On screen, the grid's Type cell shows it for the current row.
- **Fix**
  - Give D2's strip the same `AutoPopDelay` as ChoiceRow.
  - In the 1-long row, say that the keyboard reaches the whole mark through the grid's cell, and assistive technology through the accessible name.

---

## Optional

### E-O1. The «cleared» pair shows the same picture twice
**Axis 4.**
- The keep and blank captures are identical, pixel for pixel, at both sizes (`cleared_pair.py`: the difference's bounding box is None).
- When the row's key is cleared, the grid moves to P1 (main's `TableEditor.Restore`). So the cleared row never reaches 4d: the trace is P1,P2,-,P1.
- Drop the pair from 4d's comparison, or caption it with what it does show.

### E-O2. Stale comments and one partial citation
**Axes 1 and 2.**
- **Stale comments in the mock:**
  - `MockO1A.cs@6b861bbf:26` still says «three to a row from 280 to 320 DIP».
  - `:90`, and `SideTab.cs@6b861bbf:101-102`, still say «Elevation and sections · P1».
  - `:443` still says «the view's name, then the type shown after a middle dot».
  - `:349` cites `ElevationScene.cs:405-411`; on main that code is now at `:393-398`.
- **A partial citation.** sheet:76 cites `ElevationScene.cs@e87a8009:397-398`, which covers «H10@150» only. «14H20» is at `:393-395`.

### E-O3. Typed values that should be derived
**Axis 2.**
- `LeastWideCellDip = 230` and `LeastCellDip = 72` (`MockO1A.cs@6b861bbf:65`) are typed although they are derived. 230 is the body's width inside its padding at the least window, at 150 %, with the scroll bar showing.
- `HeadingWords = "Pile type "` (`:75`) repeats main's `PickerName` (`RebarXDrawingTab.cs@e87a8009:38`).
- In the build, derive the cell width from `WindowSizes` and the pane's width, and take the heading's words from that one constant.

### E-O4. Markers for parts out of view are drawn on the backdrop
**Axis 3, for the owner's pages.**
- In o1a-keyboard, marker 6 sits at y 1021–1024, below the window's edge at 1000.
- In every theme, marker 4's box runs past the window.
- On the stage-6 page this can read as «shown». Mark such markers «out of view».

---

## Questions (outside these axes, or not demonstrable here)

- **Q1, for the words reviewer.**
  - In five-cuts, Section D's caption reads «10H25, lapped: 40 bars» (log). Ten bars lapped with the twenty above give at most 30 dots.
  - `CaptionOf` counts the primitives of each bar layer (`MockO1A.cs@6b861bbf:363-366`).
- **Q2.**
  - Calculate opens the Drawing tab (#1287). Whether its read's `FollowFront` runs before or after the tab's body exists decides whether E-M1 shows right after Calculate.
  - Only Excel can show it.

---

## Checked and holding

### References (axis 1)
- **D2's title, S.**
  - `sheet.mdx@86c813ec:15-27`.
  - Studio names the item shown: `ProviderForm.tsx:217`, `EdgeFunctionTesterSheet.tsx:338`, `QueueSettings.tsx:251`.
  - The cut: `CreateHookSheet.tsx:308` (`<SheetTitle className="truncate">`).
  - #181's map (-7741051762) holds: D1 is T (`TabControl`), and D2 is S (`sheet.mdx:15-27`).
- **Other Supabase lines.**
  - `PreviewPane.tsx@86c813ec:78` (`bg-contain`), `:118-122` (the selected file) and `:140` (`p-4`).
  - `OverviewLearnMore.tsx:121` (`grid grid-cols-1 lg:grid-cols-3 gap-4`) and `:137-138` (`p-4`, `gap-1`).
  - `tooltip.mdx:3`.
- **Main's code (e87a8009).**
  - `RebarXTables.cs:208`: the Pile types table. «Pile type» is also main's picker name, at `RebarXDrawingTab.cs:38`.
  - `ElevationScene.cs:378-414` (the labels and the title) and `:552` («@ 2.00 m»).
  - `DrawingCanvas.cs:78` (the failure words) and `:84` (the empty words).
  - `RebarXContent.cs:583` («could not be read (Busy)»).
  - `RebarXDrawingTab.cs:43` (240), `:158-168` (Refill) and `:678` (FirstDrawn).
- **Comments.** Each cited comment exists where the sheet says:
  - -7948907845, on #1379: the owner's «(c) Band at fit (Recommended)»;
  - -7947494310 and -7944715267, on #1379;
  - -7888806639, on #1167;
  - -7955083108, on #1432;
  - -7736065657, on #310.

  #1273, #1552 and #1554 are open.

### Values (axis 2)
- **Fonts.** The mock's Labels draw through `TextRenderer` with `UseCompatibleTextRendering = false` (`MockO1A.cs:293`, `:305`, `:326`), in `PageArea.NewFont`.
- **Colours.** They come from the theme: the body's `ForeColor` (P3), and D2's title at `SidePaneParts.cs:262`.
- **No colour literals.** The study's own diff has none. The `SystemColors` and fonts in the diff are ChoiceRow's, which is 1299c's work.
- **Spacing.** `PaneSpacing` 16/16 (`SidePaneParts.cs:325-332`), mapped to `p-4` and `gap-4`.

### Accessibility (axis 3), measured (`text_contrast_all.txt`, `graphics_contrast.txt`)
- **D2's heading:** 17.50, 14.39, 20.28, 15.99 and 21.00 to 1, in Clay light, Clay dark, Mint light, Mint dark and contrast.
- **The left-out words, at both sizes:** 17.50, 15.16, 20.28, 18.47 and 21.00 to 1.
- **Clay light:**
  - captions 17.50:1;
  - the failure words 17.50:1;
  - the link «Open the Log Viewer» 4.78:1;
  - the refused, blank and «no longer» words 17.50:1 at both sizes.
- **Focus.**
  - The focused section draws a 3-px frame (89, 88, 86), at 6.75:1 on the paper. The frame is absent when the section is not focused (types-p1, same place).
  - The focused canvas is wholly in view at both sizes, so 2.4.7 and 2.4.11 hold.
- **Graphics in the light packs.**
  - On the concrete: bars 3.74:1 (Clay) and 3.85:1 (Mint), rings 3.33:1 and 3.43:1, the band's outline 3.96:1 and 4.08:1. The sheet's 3.74 and 3.33 hold.
  - The pile's outline is 3.10:1 and 3.21:1 on the paper.
  - In the contrast pack every line is black on (166, 166, 166), at 8.63:1.
- **The ⌄.**
  - It draws at 1.62, 1.93, 1.71, 1.93 and 3.11 to 1 in the five packs.
  - It is inactive: `new ButtonPart("D2", id => null)` (`WindowView.cs@6b861bbf:101`). That makes it exempt under 1.4.11, and it is unchanged from main.
- **Targets.**
  - The ⌄ is 28 × 28 DIP (`SidePaneParts.cs:22`, `:263`).
  - The canvases are at least 230 DIP in the recommended wide cells.
  - The failure link stands alone in its cell, so 2.5.8's spacing exception applies.
- **Tab order:** the elevation, then the sections in order (`MockO1A.cs:284-287`, `:327-328`).
- **Names.**
  - «Elevation, P1» and «Section A, P1» (`markers.md`).
  - The bars are in each canvas's description (`:340`).
  - Followed changes are raised as ActionCompleted with MostRecent (`:193-194`).
- **The scroll bar on the dark panes** is light: (240, 240, 240) with a (133, 133, 133) thumb, at 3.24:1. It is the system's, and today's layout shows it the same at x 1675–1700. It is main's.

### States (axis 4)
- **Captures.** All 80 are settled, at 144 DPI, with clients of 1650 × 960 and 900 × 600 px (`capture.json` and the log).
- **Following.** In every state drawn after the open:
  - D2 names the type the body shows;
  - the last follow matches the page's row (`currentAfter`), or 4d's option where the row has no drawn type.
  - For Cage, the follow matches Cage's chosen type. Cage's `currentAfter` is a zone row's key («P11», «P21»).
- **Stage 4's «not drawn yet» list.**
  - The Cage state and a drawing that fails are now drawn.
  - Loading and High Contrast are given reasons.

### The least size (axis 8)
- **D2's heading.**
  - It shows short marks whole.
  - The long mark ends in «…» before the ⌄: «Pile type P4-NORTH-ABUTMENT-TEM…» at 1100 × 640, and «…ABUTMEN…» at 600 × 400. The whole mark is in the accessible name.
- **The grid's current row** shows its Type whole (long-mark, piles-b02, page-return).
- **The refused words** wrap inside the body.
- **The cage** shows 68 % before any scroll, against 45 % today, as the sheet says.
- **The cells** are 345 × 345 px (230 DIP). In the keyboard state, P1's dots are 4.13 DIP, with a least gap of 21.71 DIP.
- **Left-to-right text holds** in every picture at both sizes:
  - D2's «…» ends the heading on the right;
  - the captions and the words read left to right;
  - no part is mirrored.

### The sheet's measurements (sheet:29-49) that hold
- **The floor.** 404 DIP, which is 606 px, in every O1 A line.
- **Wide cells.** 405 × 360 px at 1100 × 640, with dots of 4.33 DIP and a least gap of 22.81 DIP.
- **Three to a row.** 119-px cells, dots of 0.99 DIP, a gap of 5.19 DIP.
- **The cage before any scroll.** 1.0 at 1100 × 640 and 0.68 at 600 × 400. Today's layout shows 0.45 (0.40 in today-left-out).
