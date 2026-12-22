# #1379 stage 5, round 1: what survived the adversaries, and the fix each claims

The reviewers' own words are in `findings-A.md` to `findings-D.md`, beside this file. Two adversaries read them cold:
- adversary 1 read A and B: 4 must, 11 should and 7 optional survived;
- adversary 2 read C and D: 3 must, 8 should and 5 optional, each counted once.

The fixes are in the mock, `claude/1379-drawing-pane-mock`:
- 7853cf8b: A and B's, and C and D's so far;
- 51612d3b: adversary 2's;
- dcd61c89: round 2's states and counts;
- 6b861bbf: today's main merged in.

**Killed or re-ranked: do not reopen these unless the mock brings them back.**
- A-MUST-2: re-ranked to should. The words are main's, on record as #1464, and the sheet's «O» class was to be fixed.
- B-SHOULD-3: re-ranked to optional, on main; filed as #1552.
- C-MUST-3: re-ranked to should.
- D-SHOULD-4: re-ranked to optional; filed as #1554.
- C-SHOULD-3 as stated: killed.
- D-SHOULD-1's sentence «a held key slows the grid»: killed; the finding stands on its counts.
- D's line «Excel busy has no effect»: killed.

## Must and should, with the fix each claims

| Id | Finding, short | The fix claimed | Where to check |
|---|---|---|---|
| A-MUST-1 | The pane's text drew in Microsoft Sans Serif 8 pt through GDI+ | The side pane takes Segoe UI 14 (`PageArea.NewFont`); O1 A's Labels draw through `TextRenderer` | `SidePaneParts.cs` (PutFont), `RebarXDrawingTab.MockO1A.cs`, pictures; #1551 |
| A-MUST-2 (→ should) | «(Error)», and the sheet's «O» class | The sheet is re-classed with the six classes; #1464 is commented | `sheet-v2.md` |
| A-SHOULD-1 to A-SHOULD-7 | See `findings-A.md` | A-S2: the layout runs again when a scroll bar changes the width inside (ClientSizeChanged, two passes). A-S3: the padding and gap are `PaneSpacing`. A-S5: a caption sits p-4, 16 DIP, under its cell. A-S6: the bars go one to a line and into the canvas's description. A-S7: D2 reads «Pile type P1», or «Drawing» | `findings-A.md`; the mock; pictures |
| B-MUST-1 | The pictures came out 30 DIP taller than asked (#1526) | The gallery corrects the client once the frame is drawn | the log's `formClient`: 1650 × 960 or 900 × 600 |
| B-MUST-2 | The band at fit put bars and rings under 3:1 | The band is outlined only. The fill goes to the owner beside it | the band's pictures; `band-outline-vs-fill.png` |
| B-MUST-3 | Bar dots of 0.7 to 1.4 DIP in the sections | Wide cells | the log's `dotDiameterDip` and `leastGapDip`; `cells-wide-vs-three.png` |
| B-SHOULD-1 | No screen-reader notice of a change | UI Automation's notification after a follow | `Say()` in `RebarXDrawingTab.MockO1A.cs` |
| B-SHOULD-2 | A long mark hid the ⌄, then the heading | «…» before the ⌄; a tooltip and the accessible name hold the whole | `FitTitle` in `SidePaneParts.cs`; `o1a-long-mark` |
| Adv1 SHOULD-1 | Labels painted through GDI+ but were measured through `TextRenderer` | `UseCompatibleTextRendering = false` on O1 A's Labels | the mock; #1551 |
| C-MUST-1 | Export was on O1 A's pages | No Export on O1 A's pages; the interim keeps today's switch and Export | `RebarXContent.cs` (export:); `o1a-interim-types-p2` |
| D-MUST-1, with C-MUST-2 | Export wrote a type the pane did not show, and nothing orders #1379's build after #1415 | Export writes the type shown, and is off where none is shown; the sheet's order rule | the mock; `sheet-v2.md` |
| C-MUST-4 | The page put in front sent nothing | The page's body, once in front, sends its current row again | `CreatePageBody` (ParentChanged) in `RebarXContent.cs`; `o1a-page-return` |
| C-MUST-3 (→ should) | A refused read was drawn as nothing to draw | The pane says what Cage's row says | `o1a-refused` |
| C-SHOULD-1 | The failure's words did not fit a cell, and the link is dead | Wide cells; the state `o1a-section-fails`; the link is #1169's | `o1a-section-fails` |
| C-SHOULD-2 | «*» sends null, but #1432's test 3 says nothing | Added to #1432's spec (comment -7961475856) | #1432 |
| C-SHOULD-4 | Captions hid the lap and the ring | Laps are counted («8H20, lapped: 16 bars») and the ring is named | the log's captions |
| D-SHOULD-1 | Cost: 6 canvases and 1 window redraw a step | Canvases reused; follows coalesced; D2 retitled alone | the log's `canvasesMadeAfterOpen`; `SideTab.HeadingChanged` |
| D-SHOULD-2 | Cage's open choice was lost; Excel's selection; «*»; the switch | `PublishCageType` once Cage's page exists; Excel's selection with no row sends nothing | `RebarXContent.cs` |
| D-SHOULD-3 | Collision with #1507 and #1454 | Main merged in (#1507); #1454 commented (-7961467967) | the merge 6b861bbf |
| Adv2 SHOULD-1 | The pane followed every page, not the page in front, and reads re-sent rows | `IsFront`; the hook raises after a bind, only for another row; no `Types[0]` fallback | `RebarXContent.cs`, `TableView.cs`; `o1a-hidden-rebind`, `o1a-rename`, `o1a-cleared-*` |

## Optional (they become recorded issues)
- A-O1 → #674.
- A-O2 → #1483.
- B-O1 is in D-S4 → #1554.
- B-O2 → #1377.
- Adversary 1's OPTIONAL-1 (the log's JSON): fixed in the gallery.
- Adversary 1's OPTIONAL-2 («&»): fixed, and in #1431.
- C-O1: the Piles heading names only the type: not filed yet.
- C-O5 / D-O1: Mint dark drawn; the keyboard drawn; High Contrast Black not drawable on the capture desktop.
- D-O2 → #1464.
