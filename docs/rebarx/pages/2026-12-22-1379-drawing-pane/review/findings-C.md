# Reviewer C: axes 4 (states), 5 (honesty of the data), 6 (the project's rules)
Mock d1e40ee0. Scripts and crops: review/C/. Read: #1379 -7944715267 (the coordinator's ruling), #310 -7736065657, #1432's comments, and the bodies of #1415, #1431, #1432, #1464, #1503, #1454, #1169 and #1426.

### MUST-1 (axes 5, 6): the O1 A pictures still show today's «Export PDF ▾» on the input pages
- **Claim.** O1 A removes Export from the input pages, yet the pictures show it in the title row of Pile types, Cage and Piles. The stage-6 comparison would therefore show Export where it is today.
- **Where.** x 1157–1332, y 52–94 px in `final/RebarX-clay-light-o1a-{types-p2,cage-look-a,piles-b02}-1100x640.png`; crops in `review/C/*-1100-title.png`.
- **Code.**
  - `RebarXDrawingTab.MockO1A.cs:22` says «The view switch and Export are left out of O1 A's picture only», but only the switch is left out.
  - `RebarXContent.cs:1194-1195` still passes `_drawing.Export` to every page that opens with the Drawing tab.
- **Ruling.** #1379 -7944715267:
  - item 1: «The Drawing tab holds the working elevation and section only: no Sheet 2 view and no Export»;
  - item 4: the stage-6 page draws today's #1315 placement beside O1 A.
- **Consequence.** No build looks like these pictures (Export present, switch absent).
- **Fix.** Draw O1 A's input pages without Export, correct line 22, and recapture. Any interim layout is its own labelled state.

### MUST-2 (axes 6, 5): with the picker gone and before #1415, Export writes the first drawn type, not the one shown
- **Code.** `ChosenMark()` (`RebarXDrawingTab.cs:464-469`) returns the picker's item, otherwise `FirstDrawn`, which is `Types[0]` (L728).
  - FillO1A sets `_picker = null` (`MockO1A.cs:106`).
  - `Run` takes `ChosenMark` (L505), and so does `HasSheet` (L461).
- **The code's own comments say otherwise.** «The type the export writes: the one the tab shows» (L463); «exports the sheet of the type it shows (#1315)» (`RebarXContent.cs:1194`).
- **In the mock.** The types-p2 and cage-look-a states show P2 and also show Export, which would write P1.
- **Fix.** The export takes the type the pane shows, with a test. The split is off, with its reason, when the pane is blank or shows a left-out type. The alternative is to keep the picker until #1415.

### MUST-3 (axes 4, 5, 6): a refused read (Excel Busy in cell edit, Protected View) is neither drawn nor listed, and the pane's words for it are false
- **Code path.**
  - `RebarXCalculate.Usable` (`RebarXCalculate.cs:91-92`) holds only when every read is Found or Missing. Busy is answered at once (`RebarXContent.cs:280`, #963).
  - So `RebarXDrawingTab.cs:212/223` returns null, and `MockO1A.cs:123-131` shows «Nothing to draw yet.» (`DrawingCanvas.cs:84`).
- **The same fact, three sentences.** The pane's is the false one:
  - the page: «The table … could not be read (Busy).» (`RebarXContent.cs:602`);
  - 1299c's Cage row: «Not drawn: the table Pile caps could not be read (Busy)» (`RebarXContent.cs:1088-1095`);
  - the pane: «Nothing to draw yet.»
- **Effect.** One refused table blanks the pane beside a Pile types grid that holds P1–P3.
- **Fix.** Draw the state at both sizes, light and dark. The pane takes the Cage row's sentence from one shared source (`NothingDrawn`), with Recognize again where the page offers it.

### MUST-4 (axes 4, 6): returning to a page does not re-send its current row, so the pane shows the type of the page left
- **The claim.** Row 3 says «The type shown follows the page» (`sheet.md:53`), and the picker goes (`sheet.md:65`).
- **Why it fails.** Nothing re-sends a page's current row on its return:
  - `SelectionChannel` drops a repeat of Current (`PageSelection.cs:127, 144-148`);
  - the table raises an event only on a change of row (`TableView.cs:95-101`);
  - `PageOpener` gives no signal (#1432 -7955083108);
  - #1432's body tests only a change of row.
- **The path that fails:**
  1. Pile types with P2 current.
  2. Piles, B-02: the pane shows P3.
  3. Back to Pile types: the pane shows «· P3» beside the P2 row.
  4. With no picker, the only cure is to click another row and then P2.
- **Fix.** A page-shown signal re-sends the current row, in #1432 or a new P item, with the return drawn. Otherwise the sheet says the pane follows rows only and draws what happens on return.

### SHOULD-1 (axis 4, also 6): a failing drawing's message cannot be read in an O1 A section cell, and its link opens nothing
- **Layout.** `Say()` (`DrawingCanvas.cs:872-903`): 14 DIP text, wrapped to the cell less 8 DIP each side, centred.
- **Measured.** `review/C/measure_failure_text.py`, with Pillow's segoeui.ttf at 21 px; a lower bound. «Couldn't show this drawing.» is 171 DIP and «Open the Log Viewer» 130 DIP.

  | Cell | Message + link | Text height | Cell height | Text starts at |
  |---|---|---|---|---|
  | 85 DIP | 3 + 2 lines | 157 px | 128 px | −15 px |
  | 71 DIP | 4 + 3 lines | 215 px | 106 px | −54 px |
  | 66 DIP | 5 + 3 lines | 244 px | 99 px | −72 px, «Couldn't» broken mid-word |
- **The link.** `OpenLog` has no subscriber in product code (#1169).
- **Fix.** Draw a failing section at 600×400: a short word in the cell, the full sentence in the left-out list, and the link only once #1169 wires it.

### SHOULD-2 (axes 6, 4): 4d is put as the owner's choice, but #1432 as filed already decides «keep»
- **#1432 decides it.** #1432's body: «The «*» new row sends nothing: it is not a row yet»; its test 3: «The «*» row sends nothing».
- **The mock does otherwise.** It sends null for «*» (`RebarXContent.cs:1211`, `row.SheetRow <= 0 ? null`), and «blank» depends on that (`MockO1A.cs:84-90`). Row 4d doesn't name #1432.
- **A case not drawn.** A Piles row whose Type is blank, or names no type, takes the same branch.
- **Fix.** The stage-6 page says «blank» changes #1432's rule 3, and #1432 is held until 4d is answered. Draw the Piles row with no type under both options.

### SHOULD-3 (axes 4, 5): editing the shown row in place (renaming or clearing its mark) jumps the pane to the first drawn type
- **No event.** The row object stays the same, so `TableView.cs:99` raises nothing; `TableEditorRow.Key` is set in place (`TableEditorParts.cs:206`).
- **The refill.** It goes through `RebarXContent.cs:748`. FillO1A takes `_followed ?? _shownMark` (`MockO1A.cs:135`) and falls back to `drawings.Types[0]` (`MockO1A.cs:148`).
- **The result.** Rename P2 to P4 and the pane shows «· P1» beside the P4 row.
- **Fix.** Draw a rename and a cleared mark. Refill by 4d's rule («keep» follows the new mark, «blank» shows nothing), never `Types[0]`.

### SHOULD-4 (axes 4, 5): the captions do not describe everything the cell draws
- **At a lap.** The types-p2 log shows Section B with 16 dots and a least gap of 0.0, captioned «Section B-B / 8H20 · H10@150». `SectionScene.cs:32` draws a lap's bars side by side and touching.
- **The ring.** A cut is made where only the ring bar changes (`PileSections.cs:79-86`; `SectionKey._ringBar`, L175-199), and `SectionScene` draws the ring (L63-71). `CaptionOf` names only the longitudinal and spiral bars (`MockO1A.cs:190-193`), so two cuts can share a caption.
- **Fix.** At a lap, say so («8H20, lapped: 16 bars»), and name the ring where it differs.

### OPTIONAL-1 (axis 5): on Piles, every field drawn is the type's, and the heading names only the type
- piles-b02 is headed «· P3» and draws P3's 10 m cage; B-02 reads −3.00/−25.00, a 22 m pile (`TableEditorSamples.cs:70`).
- **Fix.** Name both («· P3, type of B-02»), or have row 3 say nothing of the pile itself is drawn.

### OPTIONAL-2 (axis 5): a left-out type is headed «Elevation and sections · P3» above «Not drawn: P3 (Error)»
- The heading is set by `SetHeading(chosenOut.Mark)` (`MockO1A.cs:136-146`).

### OPTIONAL-3 (axis 5): «(Error)» is the enum's name, a placeholder for #1464, and not marked as one
- The enum name is shown at `MockO1A.cs:157` and `RebarXContent.cs:1075`.

### OPTIONAL-4 (axis 5): a section has two names, «Section A-A» on screen and «Section A, P1» for assistive technology
- The caption comes from `MockO1A.cs:194` and the accessible name from `RebarXDrawingTab.cs:731`.

### OPTIONAL-5 (axis 4): three of the profile's §4 states are neither drawn nor listed
- Mint dark: SupabaseDark exists (`RebarXScenarios.cs:228`).
- A dark contrast theme.
- A keyboard walk through the section canvases: O1 A adds one tab stop per canvas, and the gallery has a focus state only for the RebarX row (L88-90).

### States checked (axis 4)
- **Drawn:**
  - the normal views (types-p1, types-p2, piles-b02, cage-look-a);
  - empty (star-blank);
  - many cuts (five-cuts);
  - the least size;
  - no left-out list;
  - left-out in four themes;
  - Expand and zoom.
- **Cannot occur:**
  - loading, refresh, late answers: the reads and the drawing are synchronous (`RebarXContent.cs:276-283`);
  - a dialog, or a backend that is down.
- **Checked, no finding:**
  - the theme changed while open (`MockO1A.cs:128, 157, 174`; `WindowView.cs:314-315`);
  - the scale changed while open (`MockO1A.cs:119, 250`);
  - 100 % and 200 %, already declared pending #172.
- **Excluded:**
  - RTL, by the owner's rule;
  - module off, first run and offline: the shell's states.

**Count:** 4 MUST, 4 SHOULD, 5 OPTIONAL.
