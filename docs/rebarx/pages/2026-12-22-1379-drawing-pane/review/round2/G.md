# #1379 stage 5, round 2: G, closure check of round 1

Read-only. Checked at the mock's head 6b861bbf (main b3b3c55f merged in), against `closure-list.md`, `findings-A..D.md`, `sheet-v2.md`, the 80 pictures in `final4/` and `comp-final4/`, and the log `tmp-final4/mbix-1379-o1a.jsonl` (80 lines, all strict JSON). Pictures are 144 DPI, so 16 DIP = 24 px. Scripts and crops are in `review/round2/G/`. Nothing in the repo or on GitHub was changed.

## Must and should

| Id | Verdict | Evidence |
|---|---|---|
| A-MUST-1 | closed | The pane's font is set in `SidePaneParts.cs:205-216` (`PageArea.NewFont`). O1 A's Labels use `UseCompatibleTextRendering = false` (`MockO1A.cs:293, 305, 326`). Measured on `final4/…-o1a-refused-1100x640`: «Not drawn: the table RebarX_SpiralZones» has 375 px of ink (y 598-618), against 379 for Segoe UI at 21 px and 309 for MS Sans Serif. «could not be read (Busy)» is 222, against 225 and 184. D1 «Drawing» is 73 px wide; in round 1 it was 55. Main's own GDI+ text is #1551 (open), which includes the interim's RadioButtons. |
| A-MUST-2 (→ should) | not closed, in part | The «O» class is gone, and #1464 is commented (17:47:57Z). Two problems remain. (1) `sheet-v2.md:80` «(the list)» has the class «as R2f2 gave it», which is not one of the six. (2) `:79` reads «S, as R2f2 gave it», but R2f2's chosen option (#310 -7736065657) puts the left-out list in R4's issues list beside the drawing, with its value («P3 لم يُرسم: قفص طوله 0.03 مم»). It does not put «(Error)» in place of the drawings. The S cites `empty-states.mdx:31, 39`, which cover how an initial state and zero results are presented (the doc's `:3` is about absence of data). **Remains:** give :80 one of the six classes; give :79 S for the place only, call the words main's (#1464), and state how the placement differs from R2f2, or put it to the owner. |
| A-SHOULD-1 | not closed | `sheet-v2.md:74` still classes the whole «wide» rule S. `OverviewLearnMore.tsx@86c813ec:121` is `grid-cols-1 lg:grid-cols-3`: one column or three, with 620×324 landscape cards (`:132-133`). The mock's rule differs: square cells capped at 240 DIP (`MockO1A.cs:414`), and two columns at 600 Expand (log: two cells of 400×360). 230 DIP is, in the sheet's own words, «the session's translation of `lg:`». The side-by-side exists (`cells-wide-vs-three.png`). **Remains:** class the row honestly. S covers gap-4 and one column when narrow. The 230 threshold, the square cell and the 240 cap are the study's own, a proposal shown side by side. |
| A-SHOULD-2 | closed | The layout runs in two passes (`MockO1A.cs:389-400`) and also on `ClientSizeChanged` (`:232`). Every normal 1100 cell is 405×360 and every normal 600 cell is 345×345. In `final4/…keyboard-600x400` at y 450 the body starts at x 532, the cell runs 556–900 and the scroll bar starts at 925, so the padding is 24 px on each side. Columns are now min(sections, those that fit) (`:411`). Observation only: at 1100 Expand the cells are still 3 % smaller than without Expand (349 px against 360; dots 4.18 DIP against 4.33). |
| A-SHOULD-3 | not closed, in part | Fixed: the padding and gap now come from `PaneSpacing` (`SidePaneParts.cs:320-332`, with citations), and `CaptionGapDip = PaneSpacing.PaddingDip` (`MockO1A.cs:68`). **Remains:** the row layout that allows for the scroll bar is still RebarX's (`MockO1A.cs:389-441`); A's fix asked to move it into `PlaceKeepingPanel` or D3. There is also a new literal in the module, `LeastWideCellDip = 230` (`:65`), a platform-derived width (the body's width inside its padding at the least window, `:63-64`). The P1 additions (`sheet-v2.md:116-121`) carry `PaneSpacing` but no layout. |
| A-SHOULD-4 | closed, with a new problem (G-O3) | `sheet-v2.md:68`: blank is S, and keep is a departure drawn beside it (`4d-blank-vs-keep.png`, `4d-piles-blank-vs-keep.png`). |
| A-SHOULD-5 | not closed, in part | Fixed: the caption gap. The marker boxes are drawn 2 px outside each element (`Capture.cs:187`, `Inflate(element, 2, 2)`). In `final4/…section-fails-1100x640` the canvas box ends at y 474 and the caption box starts at y 494, so the canvas ends at 472 and the caption starts at 496: 24 px, or 16 DIP. `keyboard-1100` gives 618 and 638, the same. **Remains: rows outside S/T/M/R/G/N:**<br>• :71, the floor: «a study-backed value»<br>• :73: «not this study's»<br>• :75: «drawn beside wide; not recommended»<br>• :76, the words: «the product's own», though «, lapped: N bars» and «Ring …» are new strings<br>• :79-:80: «as R2f2 gave it»<br>• :83: «as #141 gave it»<br>• :84: «placement on record». It also calls -7944715267 «the ruling» without saying it is the coordinator's, and that ruling's item 4 leaves the placement to the owner.<br>• :72 is classed G although its row «lands with the build». G needs a gap row already on record (`SKILL.md:128`).<br>• :89 says «No row is N», but `:33` calls the floor's 2 DIP «the session's own margin» and `:74` calls 230 DIP the session's. |
| A-SHOULD-6 | closed | The caption «Section A» matches the accessible name «Section A, P1» (`RebarXDrawingTab.cs:739`). The bars go one to a line (log `captionLines` 4: «Section A / 20H25 / H12@100 / Ring H20@2000»), and they are also the canvas's description (`MockO1A.cs:340`). The class of the words is left to A-S5. |
| A-SHOULD-7 | closed, with a new problem (G-O2) | Log headings: «Pile type P1/P2/P3». «Pile type P3» stands over «Not drawn: P3 (Error)», and over one section in piles-b02. The blank words follow `copywriting.mdx:156-172` (`MockO1A.cs:295-299`). |
| B-MUST-1 | closed | `formClient` is [1650, 960] or [900, 600] in all 80 log lines (`sheet-v2.md:4`). |
| B-MUST-2 | not closed, in part | Fixed: the default band is outline only (`ElevationScene.cs:352-354`, «co»). Bars and rings on the light concrete measure 3.74 and 3.33 (Clay) and 3.85 and 3.43 (Mint). The fill is drawn beside it (`band-outline-vs-fill.png`). **Remains:** (a) B's fix asked for an outline «set off from the outer bars», but the outline still touches them. In `types-p1-1100` at y 450 the outline is at x 1381-1382 and the bar at 1383-1384, 0 px apart, at 1.06:1 in light and 1.00:1 in dark (`band-edge-1100-x6.png`). (b) B asked for all four packs to be measured again. The sheet gives light only, and its spiral row says the outline «passes» (`:42`, `:72`). In the dark packs the outline itself is 1.60:1 (Clay) and 1.94:1 (Mint) on the concrete, and so are the bars. That is main's dark concrete (#1273), but the sheet should say so. |
| B-MUST-3 | closed, with a new problem (G-O5) | Dots are 4.33 DIP with a least gap of 22.81 at 1100 (types-p1), and 4.13 and 21.71 at 600 (keyboard). Three to a row gives 0.99 and 5.19. At x 1448 in `keyboard-1100` the spiral is at y 684-685, the dot at 687-692 and the ring at 695-696 (`dot-top-1100-x12.png`). |
| B-SHOULD-1 | closed | `Say` (`MockO1A.cs:185, 190-195`) raises ActionCompleted with MostRecent. |
| B-SHOULD-2 | closed | `FitTitle` (`SidePaneParts.cs:272-311`). The long-mark pictures show «…» before the ⌄ at both sizes (log: «Pile type P4-NORTH-ABUTMENT-TEM…» and «…ABUTMEN…»). The tooltip and the accessible name hold the whole mark (`:309-310`), but no picture shows the tooltip open. G-O1 was found in this state; it is main's. |
| Adv1 SHOULD-1 | closed | `UseCompatibleTextRendering = false` at `MockO1A.cs:293, 305, 326`; `LayOnce` measures with `TextRenderer` (`:426-427`). |
| C-MUST-1 | closed, with a new problem (G-O6) | `RebarXContent.cs:1221-1224`. types-p1 has no Export in A2. `interim-types-p2` keeps «Export PDF ⌄» and the switch at both sizes. At 600, «Sheet 2»'s ink ends at x 900, the body's padding edge, so it is not clipped. |
| D-MUST-1, with C-MUST-2 | closed, with a new problem (G-S1) | `ChosenMark` returns `_shownMark` while an elevation exists, and null otherwise (`RebarXDrawingTab.cs:469-476`). The order is in `sheet-v2.md:84` and `:122`. |
| C-MUST-4 | closed | `CreatePageBody` handles ParentChanged (`RebarXContent.cs:353-361`). page-return's trace is P1,P2,P1,P3,P2, and it ends on «Pile type P2». |
| C-MUST-3 (→ should) | closed, with a new problem (G-O4) | `MockNothingDrawn` (`RebarXContent.cs:225`, `MockO1A.cs:242`). The refused pictures at both sizes read «Not drawn: the table RebarX_SpiralZones could not be read (Busy)», under D2 «Drawing». |
| C-SHOULD-1 | closed | `section-fails`: at 600, «Couldn't show this drawing.» is one line, x 601–853 (253 px), centred in the cell at 556–900. At 1100 it sits inside the 405-px cell. The link is recorded as #1169's (`sheet-v2.md:83`). |
| C-SHOULD-2 | closed | #1432 -7961475856, item 4. |
| C-SHOULD-4 | closed | Log captions: «8H20, lapped: 16 bars» (P2's Section B, gap 0.0 with 16 dots), «10H25, lapped: 40 bars» (five cuts), and «Ring H20@2000». |
| D-SHOULD-1 | closed | `canvasesMadeAfterOpen` is 2 for P1 → P2. The reuse path is `MockO1A.cs:203-214`, the coalescing `:117-129`. D2 is retitled alone (`RebarXContent.cs:228-231`; `SidePaneParts.cs:155-159`). Removing that redraw is what G-S1 depends on. |
| D-SHOULD-2 | closed | `PublishCageType` once Cage's page exists (`RebarXContent.cs:326-332, 859-870`). Excel's null selection is filtered out (`:1194`). The cage-switch and cage-look-a states are drawn, and the rule is in #1432 items 5-6. |
| D-SHOULD-3 | not closed | Done: main is merged and #1454 is commented (-7961467967, which says main now draws the true helix). **Remains:** (a) `sheet-v2.md:72` says «#1454 and #1507 draw the band too», but #1507 draws the true helix (`ElevationScene.cs@b3b3c55f:290-319`; #1379's own record at 16:40Z). (b) No order between #1379's build and #1454 is recorded. If the build lands first, the pane draws the true helix at fit, against the owner's (c). (c) Dropping the mock's scene hook from the build (`MockDensity`, `ElevationScene.cs@6b861bbf:289-297, 342-380`) is not recorded. |
| Adv2 SHOULD-1 | closed | `IsFront` (`RebarXContent.cs:1193, 1237`). `Types[0]` is used only when no row was followed (`MockO1A.cs:281`). hidden-rebind stays on P2. cleared-* end on P1 because the grid moves to its first row, which is #1553 (open). |

## Optionals: recorded where the list says?

| Id | Where | Found |
|---|---|---|
| A-O1 | #674 | Yes: comment at 17:47:43Z. |
| A-O2 | #1483 | Yes: comment at 17:47:47Z (the pane's light scroll bar in dark packs). |
| B-O1 (in D-S4) | #1554 | Yes, open. |
| B-O2 | #1377 | Yes: comment at 17:49:36Z (4.4989:1 and 4.48:1). |
| Adv1 O-1 | the gallery | Fixed: `RebarXScenarios.Mock1379.cs:626` escapes every character below U+0020, and all 80 lines parse as strict JSON. |
| Adv1 O-2 | #1431 | Fixed in `SidePaneParts.cs:306-307`, and listed in #1431's comment at 17:48:01Z. |
| C-O1 | not filed | As the list says. `gh search` finds no issue. The owner's rule still asks for it to be filed. |
| C-O5 / D-O1 | the pictures and the sheet | Yes: mint-dark types-p1, left-out and today; o1a-keyboard; High Contrast Black recorded as not drawable (`sheet-v2.md:27`). |
| D-O2 | #1464 | Yes: comment at 17:47:57Z. |

## New problems

### G-S1 (should): in the interim, the Export split is drawn for the type the window last drew, not the one the pane now shows
- **Why it is stale.**
  - Export acts only when `HasSheet()` is true (`RebarXDrawingTab.cs:123-125, 466`). Its mark is `_shownMark` only while an elevation exists (`:469-476`), so a left-out type has no sheet.
  - The split's enabled state is written only when the top row draws (`TopRow.cs:400, 416-433` → `SlotLook.cs:66-75`).
  - Today's picker redraws the window when `HasSheet()` changes (`RebarXDrawingTab.cs:333-339`).
  - O1 A's follow path never redraws (`MockO1A.cs:109-289`). Since D-S1's fix, D2's retitle does not either (`RebarXContent.cs:228-231`). No window part redraws on a selection change.
- **What the user meets.**
  - From P1 to the left-out P3, the split stays drawn active. A press checks the state again (`ButtonSlot.cs:213, 235`), does nothing and says nothing.
  - From P3 back to P1, the split stays drawn inactive, with its reason, until a read or a page change redraws the window.
- **Not pictured:** no interim state follows a row.
- **Fix.** In the interim, redraw when `HasSheet()` changes across a follow, as `Choose` does.

### G-O1 (optional, main's drawing): a long mark's elevation title is cut at both edges and overlaps
- **What.** The title «P4-NORTH-ABUTMENT-TEMPORARY · rings H20 @ 2.00 m» is cut at both canvas edges. It overlaps «18.00» and its own second line.
- **Where.** `final4/…long-mark-1100x640`, box (1246,678)–(1650,706); crop `long-mark-title-1100-x3.png`.
- **The long title also shrinks the cage:** at 600, `cageShown` is 0.83, against 0.68 for P1.
- **Whose.** The scene's title, which the study leaves as it is (`sheet-v2.md:73`).
- **Fix.** File it for #1328's label work, or on #674.

### G-O2 (optional): with no type shown, D2 repeats D1's «Drawing»
- **Where.** The heading is «Drawing» in refused, star-blank, piles-notype-blank and piles-type-renamed-*.
- **Why it matters.** #1431's own «Why» is «"Drawing" shows twice in the side pane». A-S7's fix text says «since D1 already says «Drawing»».
- **Fix.** Hide D2's title when no type is shown, or give it words of its own.

### G-O3 (optional): two sheet rows cite the wrong line for their words
- **The citation.** `sheet-v2.md:68-69` cite `empty-states.mdx:31` as «an empty state says what to do next». Line :31 is about how an informational initial state is presented.
- **The right source.** The words follow `copywriting.mdx:156-172`, which the mock's own comment cites (`MockO1A.cs:295`).
- **Under that rule,** keep's «P3 is no longer in Pile types.» says what is missing but not how to fix it (`:158`).

### G-O4 (optional, main's words in a new place): the refused line ends in an enum name
- **What.** The words end in WriteOutcome's enum name, «(Busy)» (`RebarXContent.cs:612-615`, `read.Outcome`).
- **Where it now shows.** The pane is a third place for it, after the page and Cage's row.
- **Not covered.** #1464 covers `PileLeftOutReason` only.
- **Fix.** File it, or widen #1464.

### G-O5 (optional): the sheet does not say how much of the sections shows before a scroll
This number decides wide against three.
- **At 1100 × 640.** The body is 760 px and the elevation sits at its 606-px floor, so the sections start 654 px down.
  - Wide shows 106 of Section A's 360 px (29 %).
  - Three to a row shows 106 of 119 px of all three.
- **At 600 × 400.** The body is 400 px, so neither shows any section.
- **Source.** The log's `body`, `elevationPx` and `cellPx` for types-p1 and cells-three.
- **Fix.** Add the line beside «the cage before any scroll» (`:30`).

### G-O6 (optional, the interim): the Sheet 2 choice is lost after the pane shows a left-out type, words or a blank
- **How.**
  1. `FillO1A` reads the choice (`MockO1A.cs:215`), then sets `_sheetChoice` to null (`:219`).
  2. The words, left-out and no-longer branches return before the switch is made again (`:237-280`).
  3. The next drawn type therefore gets `Views(false)` (`:283`).
- **Also:** the switch is missing in those states.

## Counts
- **Must and should, 26 rows:**
  - closed: 20, of which 6 are closed with a new problem (A-S4, A-S7, B-M3, C-M1, D-M1/C-M2, C-M3);
  - not closed: 6 (A-M2 → should, A-S1, A-S3, A-S5, B-M2, D-S3).
- **New problems:**
  - must: 0;
  - should: 1 (G-S1);
  - optional: 6 (G-O1 to G-O6).
- **Optionals:** all 9 are recorded where the list says. C-O1 is unfiled, as the list says.
