# Reviewer D: axes 9 (cost), 10 (collisions), 11 (the profile's checks)

**Mock:** d1e40ee0.

**How it was measured:** a windowless harness built against the gallery's Release DLLs, in `review/D/` (`measure/Program.cs`, `measure/Sweep.cs`, `run-*.txt`). Its guard reported «window handles made: 0». Timings swing about 8× between runs, because other sessions share the machine, so O1 A and today are compared within one run only.

### MUST-1 (axis 10, the collision with #1415; a wrong output too): in O1 A, «Export PDF ▾ / CAD» on Pile types, Cage and Piles writes the first drawn type while D2 and the pane name another

- **Code:**
  - FillO1A sets `_picker = null` (`MockO1A.cs:106`).
  - `HasSheet()` and `Run` use `ChosenMark()` (`RebarXDrawingTab.cs:461, 505`).
  - `ChosenMark()` falls back to `Current(...)?.FirstDrawn` with no picker (`:464-469`).
  - The Sheet 2 view already uses `_shownMark` (`:336, :360`).
  - `RebarXContent.cs:1194` promises «the sheet of the type it shows».
- **Measured** (`run-switch.txt`): D2 «· P2» → «Export writes P1»; D2 «· P3» → «Export writes P1».
- **Picture:** `final/RebarX-clay-light-o1a-types-p2-1100x640.png`. The split is in A2.3 at x 1163-1278, y 60-88. Its text ink is (20,20,19), the active colour (crop `review/D/export-split-types-p2-1100.png`).
- **The gap:**
  - `MockO1A.cs:22` says Export is «left out of O1 A's picture»; it is not.
  - #1379's build removes the picker (the sheet's «today's 3 and 4»).
  - #1415 removes Export from the input pages (its body, line 22) and waits on #1379 stage 6 (line 27).
  - So by design there is a release with O1 A and Export on the input pages, and nothing draws it.
- **Fix:**
  - `ChosenMark()` returns `_shownMark`, in the mock and in the build's spec.
  - Redraw types-p2 and piles-b02.
  - Either add the interim state (O1 A before #1415) to the sheet, or record that #1379's build and #1415 ship in one release.

### SHOULD-1 (axis 9): each change of the type shown rebuilds every control in the pane and redraws the whole window, synchronously, on Excel's thread, uncoalesced

Today a grid row move costs the pane nothing, and today's picker reuses its canvases.

- **The chain, read from the code:**
  1. `TableView.cs:96-101` (`CurrentCellChanged`).
  2. `RebarXContent.cs:616` and `PublishRow` at `:1205-1211`.
  3. `SelectionChannel.Select` (`PageSelection.cs:149-172`).
  4. The listener at `:1170-1171`.
  5. `MarkOf` at `:1214-1229`, a linear scan.
  6. `Follow` (`MockO1A.cs:79-99`).
  7. `FillO1A` (`:102-154`): it disposes every body control, then makes the elevation canvas, one canvas per section, a Panel and the Labels.
  8. `LayoutO1A` (`:202-239`): `TextRenderer.MeasureText` per caption.
  9. `SetHeading` (`:242-248`).
  10. `HeadingChanged` (`RebarXContent.cs:227-231`).
  11. `ShellHost.Redraw` (`ShellHost.cs:295-309`).
  12. `WindowView.Redraw` (`:193-235`): `PageTree.Fill` clears and re-adds every B1b node, and C, A2, D and D5 are shown again.
- **No suspend of layout or drawing.** `Stack` (`RebarXDrawingTab.cs:448-452`) adds and re-orders one control at a time.
- **What the chain does not do:** no Excel read, no COM call, no scene build (scenes are cached per read, `RebarXContent.cs:218`).
- **Measured, windowless:** 20 types, 600 piles, five cuts, 600×400 pane at 144 DPI, each canvas painted, 120 steps (`run-20x600-5cuts-rr.txt`):

  | Path | Handler + paint | Canvases made per step | Redraws per step |
  |---|---|---|---|
  | O1 A, Pile types | median 9.2 ms, p95 77.7, max 109.3 | 6 | 1 |
  | O1 A, Piles | median 8.3 ms, max 18.5 | 6 | 1 |
  | Today's picker | median 15.2 ms | 0 | 0 |

  - No leak: 12 controls throughout, memory 2611 → 2663 KB.
  - Under load (`run-…-b.txt`): O1 A medians 74.4 and 96.7 ms, max 195; today's picker 127 ms.
  - Not measured: handle creation, the Redraw itself, and the flash of new canvases.
- **How it scales.** The cost per change is about today's picker change. The frequency grows: every row in Pile types, and every Piles row whose type differs. KeyboardSpeed is 31, about 30 repeats a second (SPI_GETKEYBOARDSPEED), so each step has about 33 ms. The p95, the max and the loaded medians don't fit, so a held key slows the grid and holds Excel's thread.
- **At the open,** `SetHeading` asks for a Redraw inside `WindowView.OpenTab`'s `CreateTabBody` (`WindowView.cs:249-252`), before `_openTab` is set. The harness counts 1 Redraw. No gallery picture ran this path.
- **No backend change.** It ships in an add-in release with P1, P2, P3 and the module change.
- **Fix:**
  - Reuse the canvases on a type change, as today's `Show` does (`RebarXDrawingTab.cs:376-397`).
  - Give D2 a narrow repaint in #1431's spec. #1431's line 8 says the heading is read «again at each redraw».
  - Post Follow's last mark through the window's dispatcher, so a held key builds once.

### SHOULD-2 (axes 10 and 4): the pane does not follow the page in front, and P2's spec contradicts the mock in two places

- **The page switch.**
  - Bodies are made once and kept (`WindowView.cs:53-54, 548-557`).
  - The channel drops a repeat of `Current` (`PageSelection.cs:154-155`).
  - Measured (`run-switch.txt`): Pile types at P2, then a P3 pile on Piles, then back to Pile types. D2 stays «· P3», and sending P2 again returns false.
  - Row 3 says «The type shown follows the page».
- **Cage's open.** `KeepCageType()` (`RebarXContent.cs:257`) runs before `BuildContent()` (`:258`), while `Content` is null (it is set at `:328`). The comment at `:923` says otherwise. Measured: «chosen P1; Cage page's selection none».
- **#1432's spec.**
  - Its line 8 sends the column; the mock sends none.
  - Its lines 10 and 22 say «*» sends nothing. The mock clears on «*» (`:1208`), and option «blank» needs that clear.
- **SH-4.** The listener at `:1171` accepts `SelectionSource.Excel`. SH-4's answer (#139 -7749940666, -7750020576) maps Excel's selection into the window always. The pane would then rebuild inside Excel's SelectionChange, possibly outside the window's DPI context, which `ShellHost.cs:303-304` enters on purpose (#545).
- **Fix.**
  - Before P2 is built, #1432's spec gets two things:
    - a page's `Current` raised again, or a «page in front» signal, when a page that opens with the tab comes to the front;
    - «*» clears, if the owner may pick «blank».
  - Publish Cage's choice after `BuildContent`.
  - Add a map row for Excel's selection: follow it through the dispatcher, or filter it out.
  - Draw the page-switch state.

### SHOULD-3 (axis 10, the collision with #1507 and #1454): until #1454 lands, the pane draws the true helix at fit, against the owner's (c), and #1507 rewrites a709fef3's files

- **#1507:**
  - It is open at 9b1f8162.
  - It changes `ElevationScene.cs` and `DetailsScene.cs`, and adds `Helix.cs`, which takes BackShare.
  - Its release line says the helix is drawn «in the window and on sheet 2».
- **#1454** waits on #1328 b2, which is #1507.
- **The sheet** doesn't state this order, and `MockDensity` «c» is mock-only.
- **Fix:**
  - Record in the sheet what the pane draws between #1507 and #1454.
  - Then either #1379's build follows #1454, or #1507 keeps the screen's present spiral until #1454.
  - Drop a709fef3's scene hooks from the build.

### SHOULD-4 (axes 11 and 8): the 364 floor holds only for the sample's P1 at 100–175 %

O1 A lays out at exactly the floor at both sizes, down from today's 480 DIP (`RebarXDrawingTab.cs:42`).

- **The sheet's table reproduces.** Rerunning the gallery's own rule windowless gives 362, 346, 344 and 256 at 144 DPI.
- **At 192 DPI** (`run-sweep-dpi-2.txt`, `run-shapes*.txt`):
  - P1 needs 366 DIP; at 364 the title pair overlaps by 228.9 × 0.6 px.
  - P2 needs 368 DIP.
- **Other shapes:**

  | Pile | Pair that overlaps | Needs at 144 DPI | Needs at 192 DPI | At 364 DIP |
  |---|---|---|---|---|
  | P4: 600 mm × 30 m, 1.5 m head zone | «1.50» / «A» | 372 DIP | 402 DIP | 0.5 DIP deep |
  | P5: 1500 mm × 12 m | the title pair | 378 DIP | 382 DIP | 0.8 DIP deep |

  All of these clear today's 480, so they are new with O1 A.
- **A collision no floor fixes.** On a 600 mm × 40 m pile with a 1.0 m head zone, «A» sits over «0.00» and «1.00», 4.2 DIP deep, at every height up to 900. It is in today's scene already.
- **Labels about to change.** #1507's body says #1328 b3/b4, #1458 and #1460 change these labels.
- **Fix.**
  - Take the floor over a set of shapes at 96, 144 and 192 DPI, or compute it from the scene's labels at layout.
  - Restate the 87 % at the new floor.
  - File the short-zone «A» collision for #1328's label work.

### OPTIONAL-1 (axis 11, themes): Mint dark is neither drawn nor listed

- PackRegistry has four packs (`OxygenTokens.g.cs:405`).
- The gallery draws mint-dark elsewhere (`RebarXScenarios.cs:228`, `WindowScenarios.cs:149`).

### OPTIONAL-2 (axis 10): #1439 (the «Not drawn» line becomes a link) and #1464 (its words) change words O1 A shows in new places

- `MockO1A.cs:141, 143, 152, 157-160`.
- **Fix:** name both places in #1439 and #1464.

### Axis 11, the profile's checks answered

- **Native-first: clean.**
  - D2 is the platform's title (`SidePaneParts.cs:153`).
  - The captions are native Labels, the sections row is a Panel, and the canvases are the existing DrawingCanvas.
- **Excel's thread: clean.**
  - Everything runs on the window's UI thread (`ShellHost.cs:120-185`), and nothing writes to Excel.
  - The one caveat is SH-4, in SHOULD-2.
- **The review profile's controls: clean.**
  - No lock, Send, I/O, COM or network.
  - No new StatusBar writer, MessageFilter, volatile flag or ribbon change.
  - The handlers have no try/catch, but no path was found that throws.
- **§4 sizes:** 150 % only, with #172 cited.
- **Data:** the sample's, plus the windowless 600-pile and shape runs.
- **The platform's states:**
  - A scale or theme change while open is not drawn, and is unverified without a window.
  - Excel busy has no effect, since the path makes no COM call.
  - RTL is out of scope.
  - The keyboard walk is not done.

**Count:** 1 MUST, 4 SHOULD, 2 OPTIONAL.
