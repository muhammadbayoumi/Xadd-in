# #1379 stage 5, round 2: the fix plan

**The rulings:**
- adversary 4: `round2/ADV4.md`, covering F and G's items on axes 5–7 and 9–11;
- adversary 3: `round2/ADV3.md`, covering E and G's items on axes 1–4 and 8. Added when it reports.

**Order of work:**
1. Merge today's main into the mock: origin/main 94a59b69 or later, which holds #1545, #1534, #1563 and #1515.
   - `ScenarioHost.cs`: main's version whole; the mock's #1526 correction goes.
   - `Native.cs`: keep the mock's `tooltips_class32`.
   - `PageBodyTests.cs`: keep the stub's `CreateChoiceRow`.
2. Make every fix below.
3. Retake every state, five-cuts on main included, plus the new states.
4. Run round 3: fresh reviewers, a closure check, then an adversary.

## From adversary 4

### Must
- **M1 (F-M1 + E-Q1): the caption counts what the section draws.**
  - The count is the lines held at the cut, then the bars: «20H25, lapped: 40 bars».
  - «lapped» appears only where a held line has two or more bars.
  - At the mock's head, Section D reads «10H25, lapped: 40 bars» for 20 lines.
  - On main the caption stays false under OneLap and under typed lengths from 800 mm. At 5,000 mm it says «lapped» with no lap.

### Should
- **S1 (F-S1 = G-S1) and N1 (new): the interim's Export split.**
  - Redraw the split after every follow that changes the type on show, as today's `Choose` does (`RebarXDrawingTab.cs:336-338`).
  - On a fresh window, before the pane has a body, Export writes the current row's type. This needs the follow's raw mark kept, as M-E1's fix keeps it. Main exports the first drawn type there.
  - Where Export is off, its reason reads «The Drawing pane draws no pile type to export», in place of «Not available yet».
  - Add a gallery state: a fresh window in the interim, with the pane never opened.
- **S2 (F-S3): the words.** Adversary 4's table, under `copywriting.mdx@86c813ec:156-172`:

  | Where | New words |
  |---|---|
  | Pile types, «*» row | «No pile type in this row yet. Fill in the row and add its zones on Cage to draw it.» |
  | Piles, blank Type | «This pile has no type yet. Enter one in Type to draw it.» |
  | Piles, a mark Pile types does not hold (blank) | «Pile types has no type P3. Add it there, or enter another type in this pile's Type.» |
  | Keep: the type on show is gone after an edit | «P3 is no longer in Pile types. Add it back there to draw it again.» |

  The follow must say which page sent it.
- **S3 (F-S5): the sheet names the five PRs.**
  - #1534 and #1515: merged; the mock takes them.
  - #1546: paper only.
  - #1519 and #1562: open; they meet the mock's hooks in `Bind` and `CreatePageBody`. Tell the coordinator for the build's order.
- **S4 (D-S3): the band.**
  - `sheet-v2:72`: #1507 draws the true helix, not the band.
  - Record the order between #1379's build and #1454. If the pane's build lands first, it draws main's true helix at fit until #1454 lands. This goes to the coordinator on the page's routing list.
  - Record that the build drops `MockDensity`; the band at fit is #1454's work.

### Optional: each becomes a recorded issue, labelled `rebarx-ui` and opening with a `Track:` line
- F-S2 with G-O4: the refused and failed reads' words, in three places (page, Cage's row, pane):
  - «Spiral zones could not be read while Excel was busy. Choose Recognize again.»
  - «… could not be read. Choose Recognize again.»
  - «RebarX could not draw the pile types. The log has the cause.»
- F-S4: the stage-6 page's keep sentence: «keep: the type shown stays, also beside a row with no type or with a type that is not drawn; nothing on the pane names the row it came from.»
- G-O6: the interim loses the Sheet 2 choice after a left-out type, the words, or a blank, and the switch is missing in those states.
- F-O1: a ring is written two ways on one pane, «Ring H20@2000» and «rings H20 @ 2.00 m», and the spiral line has no name.
- F-O2: the pane works while it is closed: every row move refills it.
- F-O3: changes that do not come from a follow go unannounced. This goes with E-S4 if adversary 3 confirms it.
- F-O4: stale comments at MockO1A.cs:90 and :443.

## From adversary 3 (`round2/ADV3.md`)

### Must
- **M-E1 (E-M1 = F-M2, with ADV3's N1): the first open follows the page's row.**
  - At the first open, keep draws `Types[0]`, and blank draws «Pile types has no type P1…».
  - A first open from Calculate (#1287) takes the same path, through `RebarXContent.cs:512`, `ShellHost.ShowTab` and `OpenTab`, and Calculate calls no FollowFront.
  - The fix:
    - judge a followed mark only against a read, never before the body has one;
    - in `CreateBody`, take the front page's current row.

    This also feeds S1/N1's Export before the pane has a body.
- **M-E3 (E-M3): the keyboard reaches everything.**
  - At 600 × 400 no caption is ever whole, and nothing after the last section can be brought into view.
  - Add Page Up, Page Down, Ctrl+Home and Ctrl+End in `PlaceKeepingPanel.ProcessCmdKey`.
  - Move the left-out list first.
  - Draw «Tab to the last section» at both sizes.

### Should
- **S5 (E-M2 + A-MUST-2's rest): the left-out list goes back to the top,** as main has it (`RebarXDrawingTab.cs@e87a8009:236-242`).
  - Then sheet:80's «Unchanged» is true.
  - Re-class rows :79-80 within the six classes.
  - Draw a drawn type with another type left out, at both sizes.
- **S6 (E-S1 = G-O3): the blank state's sources.**
  - The words follow `copywriting.mdx:156-172`.
  - The empty state is `empty-states.mdx:3, :6`; cite those lines, not :31.
  - Supabase's preview pane leaves when nothing is selected (`PreviewPane.tsx:130`). So «the pane stays, with words» is the study's own: class N, closed as a study-backed proposal on the page.
- **S7 (E-S2 + A-SHOULD-1): honest classes for the study's own values.**
  - These are N, closed as study-backed proposals shown on the page:
    - the 230-DIP threshold;
    - the square cell;
    - the 240-DIP cap;
    - the 2-DIP margin.
  - The elevation's «body less the first row» rule never acts at either size (606 px in every line). Say so, with the height at which it starts to act.
  - The caption cites two text levels it does not draw: draw them, or drop the citation.
  - Strike «No row is N».
- **S8 (A-SHOULD-5): the sheet's classes.**
  - Nine rows sit outside the six classes; each gets one of them.
  - :72 is classed G with no gap row: give it a gap row, or another class.
  - Name the coordinator's ruling as the coordinator's (#1379 -7944715267).
- **S9 (A-SHOULD-3): the platform holds the layout.**
  - The scroll-bar-aware cell layout (`MockO1A.cs:386-441`) moves into the platform, beside `PlaceKeepingPanel` and `PaneSpacing`.
  - So does the 230 literal.
  - P1's list in #1431 then names it.
- **S10 (B-MUST-2, now should, + E-S3): the band's outline.**
  - Set the outline off from the outer bars; they meet at 1.06:1 today.
  - The sheet reports the dark packs too: 1.60:1 (Clay) and 1.94:1 (Mint), main's #1273, not newly worse. Replace «passes» with the measured numbers.
- **S11 (E-S4, narrowed): read changes are said.**
  - Say these too:
    - a followed type that an edit leaves out, under both options;
    - under keep, the refused words and «no longer».
  - Compare the heading and the words before and after each fill.

### Optional: each becomes a recorded issue or comment, labelled `rebarx-ui`, with a `Track: UI` line
- E-S5: the keyboard walk in full; round 1's C-O5 is the precedent.
- E-S6: the profile states: Protected View, a read-only workbook, the workbook switched or closed, the module off, a theme or scale change, rows moved while the pane is shut.
- E-S7 = G-O1, with N2: the long mark's elevation title.
  - The cut is main's at 600.
  - O1 A's p-4 takes 48 px off the canvas.
  - The long title shrinks the scene, so the lines run together 1–26 px under the toe.
  - File it for #1328 or on #674.
- E-S8 and N3: ToolStrip item tooltips keep the 5-second default on nine of main's strips. Comment on #1517.
- E-O1: the cleared keep and blank pictures are identical.
- E-O2: stale comments; ElevationScene.cs:397-398 does not cover «14H20».
- E-O3: 230, 72 and «Pile type » are typed values; the build derives them.
- E-O4: markers for parts out of view are drawn on the backdrop.
- G-O2: D2 repeats D1's «Drawing» when no type is on show. This is #1431's duplicate.
- G-O5: how much of the sections shows before a scroll, wide against three, goes on the page.
- E-S4's parts: `Say` from a shut pane, and inside Excel.

**Killed by adversary 3:**
1. E-S4's «silent under either option»: blank says the refused words.
2. E-S5's «Enter on a bar moves the row»: `GoToRow` has no subscriber.
3. E-S7's «at the 404 floor»: the cause is the long title's scale (N2).
4. E-S8's «the keyboard never opens it», as a defect.

## Round 2's count, after the adversaries
**3 must** (M1, M-E1, M-E3), **12 should** (S1–S11, with N1 inside S1), **18 optional.**
