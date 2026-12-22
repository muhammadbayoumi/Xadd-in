# J: closure check of round 2's fix plan (#1379, stage 5, round 3)

Reviewer J, 2026-12-22. Read only: nothing in the worktree was changed, and nothing was posted.

**What was read:**
- the mock at **72fee667** (`claude/1379-drawing-pane-mock`; round 2's fixes are in 798cfaf2 and 72fee667);
- the pictures in `S/final5/`;
- the log `S/tmp-final5/mbix-1379-o1a.jsonl`, and `S/tmp-try21/` for `first=`;
- the plan `S/review/fix-plan-r2.md`;
- the sheet `S/review/sheet-v3.md`.

**How things are cited:**
- S = `<scratchpad>`.
- «Log #n» is the n-th entry as `J/log_final5.txt` numbers it: each state, at 1650 × 960 and then at 900 × 600.
- Code lines are at 72fee667 unless another SHA is given.
- `MockO1A.cs` is `modules/rebarx/mbi.rebarx.ui/RebarXDrawingTab.MockO1A.cs`, `Tab.cs` is `modules/rebarx/mbi.rebarx.ui/RebarXDrawingTab.cs`, and `Content.cs` is `modules/rebarx/mbi.rebarx.ui/RebarXContent.cs`.

## Counts
- **Round 2's items: all 3 must and all 12 should are closed.** Four of them close with a new problem: M1, M-E3, S1/N1 and S5.
- **New findings:** 0 must, 2 should (J-S1, J-S2) and 5 optional (J-O1 to J-O5). J-O5 is «outside: file it».
- **Round 2's 18 optionals:** all 18 are recorded somewhere. #1592 is partly stale (J-O3).

## Verdicts, item by item

### M1, the caption counts what the section draws: closed, with a new problem (J-S2 should, J-O2 optional)
- **The code:** `CaptionOf` (MockO1A.cs:409-428) takes the bar lines that hold the cut (:413-415), then counts their bars (:418).
  - With one size, the caption is «N lines, H25, lapped: N bars»: `N(held.Count) + steel + size + ", lapped: " + N(bars) + " bars"` (:425).
  - Where every held line has one bar, «lapped» does not appear (:422-423).
- **The log, #47/#48 (five-cuts, both sizes):** A, B and C read «20H25»; D reads «10H25, lapped: 20 bars»; E reads «10H25».
- **A script:** `J/caption_port.py` ports :409-428 onto adversary 4's model of main's bars (`round2/ADV4/model/pile_model_main.py`). Its output, in `J/caption_port.txt`:
  - None (the default): D «10H25, lapped: 20 bars», as in the log;
  - OneLap: D «20H25, lapped: 40 bars»;
  - 800 mm: D «20H25, lapped: 30 bars»;
  - 5,000 mm: E «20H25», with no «lapped».

  The four cases the plan called false now read true.
- **Not shown:** no line of the log gives Section D's dots. The log counts dots only for a section that was painted, and D is never in view. This is question Q2.

### M-E1, the first open follows the page's row: closed
- **The first open follows first.** `CreateTabBody` follows the page in front before it makes the body (Content.cs:400-402). Calculate's first open reaches the same place: `ShowTab` calls `WindowView.OpenTab`, which calls `CreateTabBody` (`platform/mbi.platform/Window/WindowView.cs:253-263`).
- **The row is judged only against a read.**
  - `Follow` keeps the row as it came (MockO1A.cs:125-127).
  - Under keep, an undrawn mark is dropped only once the body holds a read (`_drawings != null`, :123).
  - `Judge` decides at the fill, against that read (:200-218, called at :252).
- **The log, #53 to #56 (first-open-keep and first-open-blank, both sizes):** heading 'Pile type P2', `followed=P2 shown=P2 row=P2`, trace P1,P2,P2.
- **The picture `final5/RebarX-clay-light-o1a-first-open-blank-600x400.png`:** D2 reads «Pile type P2» (marker 1, x≈556-670, y≈196-220), beside the grid's current row P2 (marker 3, y≈259).

### M-E3, the keyboard reaches everything: closed, with a new problem (J-O1 optional)
- **The keys:** `PlaceKeepingPanel.ProcessCmdKey` (`platform/mbi.platform/Drawing/PlaceKeepingPanel.cs:34-48`) takes Page Up and Page Down (:41-42) and Ctrl+Home and Ctrl+End (:43-44).
- **The left-out list comes first:** MockO1A.cs:292, :313, :327 and :336.
- **Tab to the last section works at both sizes.** Log #63/#64: `focused: Section C, P1`, scrollY 1310 and 1625.
- **Page Down reaches the end.**
  - Log #65: scrollY 1454, which is the largest it can be: 2166 + 48 − 760.
  - Log #66: scrollY 1769, which is 2121 + 48 − 400.
  - In `keyboard-pagedown-1100x640` and `keyboard-pagedown-600x400`, Section C's caption shows whole at the bottom.

### S1/N1, the interim's Export split: closed, with a new problem (J-S1 should; J-O5 outside)
- **The redraw:** the split is drawn again where the type on show gains or loses a sheet, in `Apply` (MockO1A.cs:193-195) and in `Follow` before the pane has a body (:124, :132).
- **Before the body:** Export writes the row's drawn type (Tab.cs:480-484).
- **The reason:** where Export is off, the reason is adversary 4's words (Tab.cs:124-128, words at MockO1A.cs:51-55).
- **The log:**
  - #57/#58, interim-fresh: `row=P2`, `export: chosen=P2 sheet=True split active=True`;
  - #59/#60, interim-left-out: `split active=False tip=Export PDF\nThe Drawing pane draws no pile type to export desc=The Drawing pane draws no pile type to export`.
- **The gallery state the plan asked for exists:** `o1a-interim-fresh`.

### S2, the words: closed
- **The code:** `NoTypeWords` (MockO1A.cs:352-355) and «no longer» (:328) are adversary 4's four sentences, word for word. Each follow carries the page that sent it (Content.cs:360, :1200, :1254).
- **The log:**
  - #41/#42: «No pile type in this row yet. Fill in the row and add its zones on Cage to draw it.»
  - #29/#30: «This pile has no type yet. Enter one in Type to draw it.» (`row=-@piles`)
  - #33/#34: «Pile types has no type P3. Add it there, or enter another type in this pile's Type.»
  - #31/#32: «P3 is no longer in Pile types. Add it back there to draw it again.»
- **The pictures:**
  - `types-star-blank-600x400`: the words at x≈568-912, y≈400-480;
  - `piles-type-renamed-blank-600x400`: the words at x≈557-922, y≈430-485.

### S3, the five PRs: closed
- sheet-v3:145-148 names them as the plan asked.
- Read-only `gh` confirms their state:
  - #1534 merged as 0009a1c4, and #1515 merged as 09ad5958. Both are ancestors of 72fee667.
  - #1546 is open and changes paper only.
  - #1519 is open as a draft, and #1562 is open.
- The build's order is on the coordinator's routing list (sheet-v3:126-149). That list goes with the stage-6 page (#1379 -7965516851).

### S4, the band: closed
- Row 85 says three things: main draws #1507's true helix at fit; the band at fit is #1454's work; the build drops `MockDensity`.
- The order against #1454 is on the routing list (:149).

### S5, the left-out list first: closed, with a new problem (J-O4 optional)
- **The code:** MockO1A.cs:292, :313 and :336.
- **The pictures and the log:**
  - `left-out-other-600x400`: «Not drawn: P3 (Error)» (marker 7, x≈555-760, y≈262-292) sits above the elevation (marker 4, from y≈293);
  - `left-out-other-1100x640`: the same order;
  - log #61/#62: `shown=P1`.
- **The sheet:** rows 92 (S) and 93 (M, R2f2's answer) are within the six classes, and row 93's «Unchanged: first» is now true.

### S6, the blank state's sources: closed
- Rows 81-82 cite `copywriting.mdx@86c813ec:156-172` and `empty-states.mdx@86c813ec:3`, `:6`. Read at the pin (`J/empty-states-86c813ec.mdx`), those lines are the page's description and its first line.
- Row 81 cites `PreviewPane.tsx@86c813ec:130`, which reads `if (!file) return null` at the pin. It classes the pane that stays, and keep, as N, closed on the page.

### S7, honest classes: closed
- **The N values:** rows 84 and 87 class the 230, the square cell, the 240 cap, the floor and the height rule as N. Line 35 calls the 2-DIP margin the session's own.
- **The height rule:** lines 37-39 say the rule never acts, and give the height at which it would. The numbers hold, with `first=` 528 and 513 from try21 and 133.3 DIP of window around the body:
  - at 1,100 wide: (606 + 48 + 528) / 1.5 = 788 DIP of body, so a window over 921 DIP;
  - at 600 wide: (606 + 48 + 513) / 1.5 = 778 DIP of body, so a window over 911 DIP.
- **The caption's place:** row 89 now cites only `OverviewLearnMore.tsx@86c813ec:137`, which reads `<div className="p-4 flex flex-col">` at the pin. The two text levels it cited before are dropped.
- **«No row is N»** is gone: grep finds no hit.

### S8, the sheet's classes: closed
- Every row of 77-100 carries S, T, M or N; some rows give one class per part. None sits outside the six.
- The old G row (sheet-v2:72, the band) is now row 85, classed M on the owner's answer (-7948907845). Its row in the record of departures lands with #1454's build.
- Row 97 names «The coordinator's ruling «O1 A stands» (-7944715267)».

### S9, the platform holds the layout: closed
- `PaneSpacing.WideCellDip = 230` (`platform/mbi.platform/Window/SidePaneParts.cs:338`) and `PaneCells.Lay` and `Twice` (:347-389) are in the platform. The mock calls them (MockO1A.cs:446, :460-465).
- sheet-v3:142-143 lists them for P1. The comment on #1431 (7965125944) names `PaneCells`, `WideCellDip` and `PlaceKeepingPanel`'s keys.

### S10, the band's outline: closed
- **The code:** `ElevationScene.cs:358` sets the outline at `Math.Min(radius + 3 * across, Diameter / 2 - across)`.
- **A row scan** (`J/band_edge5.txt`) of final5's types-p1 at 1100 × 640, rows y 340, 450 and 560, every pack:
  - left: the outline at x 1378-1379, concrete at 1380-1382, the bar at 1383-1384;
  - right: the bar at 1484-1485, concrete at 1486-1488, the outline at 1489-1490.

  They touched in final4 (x 1381-1384). At 600 × 400 the gaps are 3 px and 2 px (`J/band_edge5_600.txt`).
- **Contrast** (`J/contrast5.txt`):
  - Clay light: bar 3.74, outline 3.96;
  - Clay dark: bar 1.61, outline 1.60;
  - Mint dark: bar 1.94, outline 1.94.

  These match sheet-v3:50-53, which no longer says «passes».

### S11, read changes are said: closed by code (question Q3)
- `SayChange` (MockO1A.cs:221-227) runs at the end of every fill (:241-245), the refill's included (Content.cs:766). It compares the heading and the words. So each of these is said once:
  - a followed type that an edit leaves out (:315-317);
  - the refused words (:293-299);
  - «no longer» (:328-330).
- `Say` stays quiet while the pane is shut (:234).
- The log has no field for what is said, so no line shows it.

## New findings

### J-S1 (should). Axis 4 (states) and axis 5 (honesty of data): the interim's Export reason can go stale, and then it is false.
- **Claim:**
  - The split is drawn again only when `HasSheet()` flips (MockO1A.cs:124 and :132; :193-195).
  - N1's reason depends on something else as well: whether any type is drawn (`ChosenMark() == null`, Tab.cs:124).
  - The window writes the split's tooltip and accessible description only when it draws the split (`SlotLook.PutState`, `platform/mbi.platform/Window/SlotLook.cs:66-75`, :79, :88).
  - A selection follow does not redraw the window (Content.cs:1196-1201), and neither does a change of D2's heading (sheet-v3:113).

  So two moves leave the wrong reason on the split:
  - from a left-out type to a drawn type with no sheet, `HasSheet` stays false, and the split keeps «The Drawing pane draws no pile type to export» while that type is drawn;
  - the reverse move keeps «Not available yet» where the new words belong.
- **Evidence:**
  - A drawn type with no sheet is in the fixtures: five-cuts' P1, log #47/#48 `export: chosen=P1 sheet=False`.
  - The redraw tests `HasSheet()` alone: MockO1A.cs:193 `bool before = MockInterim && HasSheet();` and :195 `if (MockInterim && HasSheet() != before) _context?.Redraw();`.
  - N1's `whyNot` came in 798cfaf2.
  - No capture holds this path (Q1).
- **Fix I would accept:**
  - Redraw the split when either input changes, `HasSheet()` or `ChosenMark() == null`: in `Apply`, and in `Follow`'s path for a pane with no body.
  - Add an interim state for left-out P3 → five-cuts P1, and its reverse, at both sizes, with the tip and desc in the log.

### J-S2 (should). Axis 6 (project rules: mbi-review's twin rule), guarding axis 5: the caption decides a second time which bars hold the cut.
- **Claim:** two places decide which bars hold a cut, and they can drift apart. That is how M1's fault came about.
  - The caption: `CaptionOf` filters each line's bars with `bar.From <= section.Cut.At && section.Cut.At <= bar.To` (MockO1A.cs:413-415).
  - The scene: `SectionScene` decides the same thing with its private `Holds` (`modules/rebarx/mbi.rebarx.ui/Drawing/SectionScene.cs:80-81`, :115-118).
  - The caption's comment names the copy (MockO1A.cs:406-408).
- **Fix I would accept:** one decider. `SectionScene` exposes the lines held at a cut, for example an internal static that both the scene and the caption call. As the mock never merges, a line in the sheet's build spec is enough (Cost, sheet-v3:110-114, or row 89): the build's caption takes the scene's held lines.

### J-O1 (optional). Axis 2 (values): at the scroll's end, the body's bottom padding is gone.
- **Claim:** after Page Down to the end, the last caption's descenders sit 1 px above the window's bottom border. Row 100 and `PaneSpacing` give the body 16 DIP (24 px) of padding.
- **Evidence** (`J/bottom_gap.py`, output in `J/bottom_gap_1100.txt` and `J/bottom_gap_600.txt`; crop `J/pagedown-1100-bottom.png`):
  - `final5/RebarX-clay-light-o1a-keyboard-pagedown-1100x640.png`, x 1150-1500: ink down to y=998, the border at y=1000-1001;
  - `final5/RebarX-clay-light-o1a-keyboard-pagedown-600x400.png`, x 560-900: ink down to y=638, the border at y=640-641.

  This is not new in round 2: the scroll extent ends at the last control. M-E3's keys now reach that end.
- **Fix I would accept:** the layout keeps the bottom padding inside the scroll extent, in `PaneCells.Lay` (P1, #1431). A 16-DIP spacer under the last row would do, or `AutoScrollMargin`.

### J-O2 (optional). Axis 7 (words): with two sizes at a cut, the caption gives no count of lines.
- **Claim:** where the held bars differ in size, the caption gives each size's bars and then «lapped: N bars» (MockO1A.cs:419-421, :427).
  - N repeats the sum of those counts.
  - The number of lines held is never said, though M1's rule is the lines, then the bars.
  - For example, 10 lines that each hold one H25 and one H20 read «10H25 + 10H20, lapped: 20 bars».
- **Evidence:** the code above. No fixture reaches it, as none has a change of size at a cut.
- **Fix I would accept:** the build settles the two-size form with a size-change fixture, for example «10 lines: 10H25 + 10H20, lapped». Or row 89 puts it to the owner with the caption's other new strings.

### J-O3 (optional). Records: #1592 lists fixed work as open, and names no lines.
- **Claim 1:** its item «F-O3 and E-S4's parts» lists two parts as open:
  - «Changes that do not come from a follow are not announced»;
  - «`Say` runs from a shut pane».

  Both were already fixed at 798cfaf2, the SHA #1592 cites. `SayChange` is at MockO1A.cs@798cfaf2:217 and is called at :240; `Say` skips a hidden pane at :230. Only «Nothing has been checked inside Excel» is still open.
- **Claim 2:** its item «F-O4 and E-O2» says «The mock's comments still describe round 1», and names no lines.
  - The plan named MockO1A.cs@6b861bbf:90 and :443. These are now 72fee667:96 and :473.
  - Both still describe «Elevation and sections · P1» and a middle dot, where the heading is «Pile type P1».
- **Fix I would accept:** edit #1592. Strike the two fixed parts, and name the lines, J-O4's two included.

### J-O4 (optional). Comments that round 2's fixes left stale.
- **The class summary:** MockO1A.cs:28 still says «The types left out come after them (row 6)». S5 put them first (:292, :313, :336).
- **A displaced doc comment:**
  - 72fee667 put `_mockFirstRow` (:172-173) between `MockState`'s doc comment (:171) and `MockState` (:175).
  - The summary «the pane's follow state, for the gallery's log» now documents the field.
- **Fix I would accept:** correct :28, and move :171 to just above :175. Recording both in #1592 (J-O3) also does.

### J-O5 (optional, outside: file it). Axis 7 (words): main's «Not available yet» is the reason given for a drawn type with no sheet.
- **Claim:** in the interim, a drawn type whose sheet does not compose turns Export off with the window's «Not available yet» (`WindowWords.cs:17`, through `SlotLook.cs:79`).
  - This happens because `whyNot` returns null for any drawn type (Tab.cs:124).
  - The words do not give the cause: Sheet 2 cannot be made for this type.
- **Evidence:**
  - Five-cuts' P1 is such a type: log #47 `sheet=False`.
  - Main passes no `whyNot` at all (Tab.cs:124, `: null`).
  - This is main's behaviour (#1315's Export), so it lies outside this study. An issue search for «Not available yet» finds no issue about the Export.
- **Fix I would accept:** an issue. Where the chosen type's Sheet 2 does not compose, Export's reason gives the cause for which `RebarXSheet2.Of` refuses the type.

## The sheet: what the plan asked, and its numbers against the log

### What the plan asked
Each of these says what the plan asked; the verdicts above give the detail:
- S3: :145-148;
- S4: :85, :149;
- S6: :81-82;
- S7: :35, :37-39, :84, :87 and :89, with «No row is N» gone;
- S8: :77-100 and :97;
- S10: :50-53, :85 and :118.

### The numbers
- **:4-5 and :24, the states:** 47 states and 94 lines. 35 are Clay light, and each other pack has 3: 35 + 4 × 3.
- **:32, the cage before a scroll:** 68 % against 45 % at 600 × 400 (cageShown 0.68 in O1 A, 0.45 in today's layout, log #68).
- **:37, the elevation's height:** 606 px holds in every O1 A line with an elevation, 58 of 94.
  - Today's layout's 10 lines draw 720 px.
  - So «every line of the log» means O1 A's lines. This is wording only.
- **:38-39, the height rule:** 528 and 513 px (try21); 788 and 921 DIP, 778 and 911 DIP, worked out under S7.
- **:40-42, the sections before a scroll:** 106 px at 1100 × 640 (760 − 24 − 606 − 24), and none at 600 × 400.
- **:43-48, the cells** (log #7 and #9):
  - wide: 405 × 360 px cells, 4.33-DIP dots, a 22.81-DIP gap;
  - three to a row: 119-px cells, 0.99-DIP dots, a 5.19-DIP gap.
- **:50-53, contrast:** as under S10. Rings, at 3.33, were not measured again, as their colour is unchanged.
- **:61, Tab and Page Down:** 1310 of 1454, and 1769 of 1769.
- **:62, Export in the interim:** interim-fresh and interim-left-out, as quoted under S1/N1.
- **:111, canvases made:** P1 → P2 makes 2 (types-p2, `canvasesMadeAfterOpen` 2).

### Outside S6's ask
Rows 92, 94 and 95 still cite `empty-states.mdx:31` (the informational initial state) for other states. The plan asked for :3 and :6 for 4d only, so this is not a finding.

## Round 2's 18 optionals: where each is recorded

| Plan item | Recorded at |
|---|---|
| F-S2 with G-O4 | #1591 (rebarx-ui, Track: UI) |
| F-S4 | Done in the sheet itself: sheet-v3:81 and :117, on GitHub in draft PR #1601. Not an issue, because its fix is the page's text |
| G-O6 | #1592 |
| F-O1 | #1592 |
| F-O2 | #1592 |
| F-O3 | #1592, with E-S4's parts. Stale: J-O3 |
| F-O4 | #1592, with E-O2. No lines named: J-O3 |
| E-S5 | #1592 |
| E-S6 | #1592 |
| E-S7 = G-O1, with N2 | #1593 (rebarx-output, Track: OUTPUT, for #1328). The plan said rebarx-ui, but the output track matches #1554 and #1328's label work: not an issue |
| E-S8 and N3 | the comment on #1517 (7964933786, Track: UI) |
| E-O1 | #1592 |
| E-O2 | #1592, with F-O4 |
| E-O3 | #1592 |
| E-O4 | #1592 |
| G-O2 | #1592 |
| G-O5 | Done in the sheet: sheet-v3:40-42 and :119 (draft PR #1601) |
| E-S4's parts | #1592, with F-O3 |

**No optional of the plan is left unrecorded.** Two of them, F-S4 and G-O5, are recorded by being done in the sheet, not as issues.

## Questions for the session that ordered the review
- **Q1 (J-S1):** a capture of the interim from a left-out type (P3) to a drawn type with no sheet (five-cuts' P1), and back, at both sizes, with the split's tip and desc in the log.
- **Q2 (M1):** a line of the log that gives Section D's dots beside its caption. Either log the scene's dots for sections that were not painted, or add a state with D in view.
  - States under OneLap and under typed lengths (800 mm and 5,000 mm) would show M1 where adversary 4 found it false.
  - The port expects D «20H25, lapped: 40 bars», D «20H25, lapped: 30 bars» and E «20H25».
- **Q3 (S11):** a `said=` field in the log's `pane` line, so that each state shows what was announced.
- **Q4 (M-E3):** the keys are taken in `ProcessCmdKey`.
  - The gallery runs WinForms' own message loop (`tools/gallery/Program.cs`). Inside Excel, the window's keys pass through Office's loop.
  - If Tab moves through the pane in Excel, Page Down takes the same path.
  - The owner's Excel check settles it, as #1592's «inside Excel» already asks.

## Not reported again
- **#1574's refill rule (#1379 -7965601600):** the canvases are made again on a read, so a first press after an open edit lands on a disposed canvas. It is recorded for round 3's adversary, and it is not a round-2 item.
- **Already in #1592**, and seen again here:
  - E-S4's «inside Excel»;
  - G-O2: D2 «Drawing» in `types-star-blank`;
  - G-O6: the interim's switch, absent in `interim-left-out`.

## Files, in `S/review/round3/J/`

| Files | What they hold |
|---|---|
| `log_dump.py`, `log_final5.txt`, `log_try21.txt` | The logs, numbered |
| `content.cs`, `Mock1379.cs` | `RebarXContent.cs` and the gallery's states at 72fee667 |
| `caption_port.py`, `caption_port.txt` | M1 |
| `band_edge5.py`, `band_edge5.txt`, `band_edge5_600.py`, `band_edge5_600.txt`, `wcag.py`, `contrast5.txt` | S10 |
| `bottom_gap.py`, `bottom_gap_1100.txt`, `bottom_gap_600.txt`, `pagedown-1100-bottom.png`, `pagedown-600.png` | J-O1 |
| `OverviewLearnMore-86c813ec.tsx`, `empty-states-86c813ec.mdx`, `PreviewPane-86c813ec.tsx`, `copywriting-86c813ec.mdx` | Supabase at the pin |
| `pr1601-files.txt` | The files of draft PR #1601 |
