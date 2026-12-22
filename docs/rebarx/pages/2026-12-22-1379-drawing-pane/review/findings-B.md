# Reviewer B: axes 3 (accessibility, measured) and 8 (the smallest size and every script)
Mock d1e40ee0. Scripts and crops are in review/B/: wcag.py, scan.py, frame.py, textcontrast.py, d2-title.ps1. Paths are relative to the worktree.

### MUST-1 (axis 8): the pictures are 30 DIP taller than their labels
- **Claim.** The 600x400 pictures have a 600 × 430 DIP client, and the 1100x640 ones are 1100 × 670. Sheet lines 4, 37 and 38 were therefore measured at the wrong sizes, and line 37 is false at the real size.
- **The log.** `formClient` is [900, 645] px and [1650, 1005] px at 144 DPI in every types-p1 row; `body` is [393, 445] and [479, 805]. frame.py on `final/RebarX-clay-light-o1a-types-p1-600x400.png` finds the window at x 49–952, y 40–686: 904 × 647 px with its edge.
- **The product's least client is 600 × 400 DIP.** See `platform/mbi.window.core/WindowSizes.cs`, `mbiXaddin/PlatformBridge/ModuleBridge.cs:48-49`, and `tests/Platform.Tests/Window/WindowMinimumTests.cs` (about line 83).
- **Cause.** `tools/gallery/ScenarioHost.cs:50-54` sets `ClientSize` as if the window had a caption. `DrawnFrame.TryNcCalcSize` (`platform/mbi.platform/Window/DrawnFrame.cs:72-85`) then moves the client's top up to the window's top, so the client gains the caption's 30 DIP. This is not on record: #754 and #787 only say Logical sizing is PMv2-only.
- **At a true 1100 × 640** the body is 760 px, not 805. The captions' last line ends at y≈1020, plus a 24 px pad. With 45 px less, the third caption line falls under the fold and a scroll bar appears, so line 37 («the whole cage and the first row of sections show without scrolling») fails.
- **At a true 600 × 400** the body is 400 px, not 445. About 76 % of the cage shows, not 87 %. This is an estimate: the elevation stays at its 546 px floor.
- **The sections row** is below the fold in every 600 picture, and none is scrolled to it. The section cells at the least size are never shown.
- **Fix.**
  - Size the gallery's client after the drawn frame applies.
  - Retake the pairs, and add a 600 × 400 picture scrolled to the sections.
  - Re-measure lines 37–38.
  - File the harness bug.

### MUST-2 (axis 3): the band at fit takes bars and rings under 3:1 in every pack
- **What draws it.** The band is the spiral colour at `Polygon.FillOpacity` 0.35 plus its outline (a709fef3, density "c", a `Box` in `PileRoles.Spiral`).
- **How it was measured.** scan.py and wcag.py on crisp-line pixels in `final/RebarX-<pack>-o1a-types-p1-1100x640.png`, along row y=430 and column x=1452.

  | Pack | Band | Bar on band | Ring on band | Lap over band | Bar on lap | Ring on lap |
  |---|---|---|---|---|---|---|
  | Clay light | #CF92A5 | 2.20 | 1.96 | #9280AE | 1.57 | 1.39 |
  | Mint light | #D194A9 | 2.25 | 2.01 | #9381B1 | 1.59 | 1.42 |
  | Clay dark | #833E55 | 1.55 | 1.54 | #624E84 | 1.47 | 1.46 |
  | Contrast | #6C6C6C | 4.00 | 4.00 | #464646 | 2.22 | 2.22 |

- **The outer bar against the band's outline** (#C2185B) is 1.06:1 in clay light and 1.00:1 in clay dark (`review/B/fivecut-1100-lap-x6.png`).
- **Nobody put this departure to the owner.** #1454 says nothing about the contrast of bars over the band. The owner's answer (-7948907845) chose «(c) Band at fit» and nothing about its fill.
- **The contrast pack.** It shows the band and the lap as greys, although `Contrast()`'s summary says «no area fill showing» (`DrawingPalettes.cs:95-99`). These pictures use this machine's ordinary system colours. Under High Contrast Black the same rule gives about 1.96:1 for bars on the lap over the band.
- **The rule broken.** Profile §2 and Oxygen 0008 require every pack to meet WCAG 2.2 AA, and 1.4.11 asks 3:1. The palette's roles are held to 3.10:1 on paper (#623 Q2).
- **Fix.** Keep the band, but give it a look that leaves bars and rings at 3:1 or more. Re-measure all four packs, the lap zone included. Any of these works:
  - a fill of 0.07 or less over the concrete area;
  - no fill, with an outline or edge ticks set off from the outer bars;
  - a paper-coloured casing under bars and rings where they cross a fill.

  In the contrast pack, draw no fill.

### MUST-3 (axes 3, 8): in O1 A's section cells a bar is a dot 0.7–1.4 DIP across, lost against the spiral at fit
- **The log and the sheet.** The log has `dotDiameterDip` 0.99–1.4 in 72–85 DIP cells, against 4.33 DIP in today's full-width sections (log line 30). Sheet line 42 records 0.7–1.4.
- **The pixels.** Section A's cell in `final/RebarX-clay-light-o1a-types-p1-1100x640.png`, box 1262–1358 × 850–944 (crop `review/B/section-a-1100-x8.png`). P1 has 20 bars there, but only 15 pixels lie within 45 of the bar colour, each a single pixel at 1.01–1.27:1 against the spiral stroke #C2185B under it.
- **P2 cut B's contact lap** shows only in the dots.
- **Nothing reaches the dots.**
  - Expand keeps the cells at 79 DIP.
  - Zoom is lost at the next row, because `FillO1A` disposes and rebuilds every canvas on each row change (`MockO1A.cs:105`, `147-153`). The body's scroll is likely lost too.
- **At 600 the cells are 66–71 DIP,** under the design's own least of 72, because `Math.Max(3, …)` (`MockO1A.cs:211`) forces three columns.
- **Fix.** Pick one, then re-measure the dots at both sizes:
  - make the least cell a real floor, so that each dot holds 3:1 against the spiral beside it (today's 4.33 DIP is the reference), by dropping `Math.Max(3, …)` for fewer, larger cells, or by drawing the current cut large and listing the rest;
  - give the renderer a least dot size, as it has device-least strokes.

### SHOULD-1 (axis 3): nothing tells a screen reader when the drawing changes under it
- **Silent paths.** Neither `RebarXDrawingTab.cs` nor `MockO1A.cs` raises `RaiseAutomationNotification`.
  - `Follow` → `FillO1A` → `SetHeading` fires only `HeadingChanged`.
  - D2's title is a ToolStripLabel (`SidePaneParts.cs:69`) and raises no name change.
  - «Not drawn: P3 (Error)» is just as silent.
- **The platform already announces.** See `TableEditor.Access.cs:94-104`, `PageArea.cs:712` and `ChoiceRow.cs:497`. 1299c's stage 5 rated the same case a should fix.
- **O1 A moves the change away from focus.** Today's picker announced it because it held the focus.
- **Why a should fix.** WCAG2ICT scopes 4.1.3 to markup.
- **Fix.** One polite notification for each change `Follow` draws, announcing only the last while the user arrows, and an accessible name on the elevation that holds the mark.

### SHOULD-2 (axis 8): a long mark in D2's heading hides the ⌄, then the heading itself, with no ellipsis or tooltip
- **The strip.** D2 is a ToolStrip with `CanOverflow = false` and `AutoSize = false` (`SidePaneParts.cs:58-68`). `_title` has no width or ellipsis (`SidePaneParts.cs:69`, `Draw` at 207-241).
- **The mark.** It can run to 32,759 characters (`Inputs.cs:329`).
- **Measured.** `review/B/d2-title.ps1` built the strip in memory (Segoe UI 9 bold, padding 12/8, a 32 px ⌄, 96 DPI). The real thresholds are a few characters longer, because the drawn heading's ink is 141 DIP wide against 152 in the script.
  - At 280 DIP, the 600 window's pane, «BP-1200-North-A» (15 characters) leaves the ⌄ at `Placement` None.
  - A 28-character mark leaves the heading itself at None, at 280 DIP and at 320 DIP.
- **Fix.**
  - Bound the heading to the width the ⌄ leaves, ending in an ellipsis.
  - Put the full text in the tooltip and in the accessible name.
  - Set the ⌄ to `Overflow` Never.
  - Draw a long mark at 600 × 400.

### SHOULD-3 (axis 3, on main already, not on record): main's lap fill takes bars and rings under 3:1, and the contrast pack shows area fills
- **The lap.** #1F5FBF at 0.35 over #D6D4CC gives #96ABC7. Against it, bars measure 2.36:1 (clay light) and 2.42:1 (mint light); rings 2.11:1 and 2.16:1.
- **The contrast pack.** The concrete box shows #A6A6A6 because `ElevationScene.cs:128-130` fills it with `PileRoles.Concrete`, not `ConcreteArea` (#1273 records the same cause for dark).
- **Fix.** File it. MUST-2's new look can cover the lap too.

### OPTIONAL-1 (axis 8): the 364 floor holds, with no margin
- **The floor.** `elevationPx` is 546 (364 DIP) at both sizes.
- **At the floor the labels touch.** «10.00», «D» and «11.00» have 0 px between them:
  - at 1100: rows 547–558 / 559–570 / 571–582, x ≈1325–1390;
  - at 600: rows 546–557 / 558–569 / 570–581, x ≈585–660.
- **What the sweep leaves out.** It takes only `Angle == 0` labels and counts an overlap past 0.5 px (`RebarXScenarios.Mock1379.cs:357-418`). The 2 DIP halo (`SceneRenderer.cs:482-489`) reaches 3 px past the glyphs, so the halos already overlap at the floor.
- **Placement.** «C» and «10H25» sit about 6 px apart, as today.
- **Fix.** Count `HaloDip` in the sweep's boxes, or record that 364 is the height at which ink touches.

### OPTIONAL-2 (axis 3, on main already): the grid's current cell is white on Highlight #0078D7, 4.4989:1
- **Measured.** textcontrast.py, box 592–638 × 198–236 (`TableEditor.cs:927-928`).
- **Fix.** #1377 item 3 already plans to change the selection look. When it does, pick a pair at 4.5:1 or more, and keep the current row marked at rest.

### Checked and holding
- **Text contrast.** Every other word passes 4.5:1 in all four packs:
  - D2 heading: 14.39–21:1.
  - D1 tab: 4.67–18.59:1.
  - Captions: 14.39–21:1.
  - Drawing labels: 13.44–21:1.
  - «Not drawn: P3 (Error)»: 14.39–21:1.
  - «Nothing to draw yet.»: 17.50:1.
  - Cage look A: P2 at 18.43:1, its outline at 3.23:1.
- **Keyboard.**
  - F6 and Shift+F6 reach D1, D2 and the body (`WindowView.cs:592-660`).
  - Tab goes to the elevation, then to each section in visual order.
  - A change does not move focus.
- **Focus ring.** Clay light 6.75:1, clay dark 7.81:1, mint 4.67:1.
- **Pointer targets.** Every target is at least 24 DIP.
- **Scripts.**
  - RebarX's own words use Latin letters and « » Ø · §, and render in every pack.
  - A mark is free text, so an RTL mark could reach D2. That is not shown, under the owner's rule.

**Count:** 3 MUST, 3 SHOULD, 2 OPTIONAL.
