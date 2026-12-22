# #1379 stage 5, round 3: reviewer I (axes 4, 5, 6, 7, 10)

Read only. What I read:
- the mock `claude/1379-drawing-pane-mock` at **72fee667** (this worktree's branch `claude/1379-mock-s5` is the same SHA), as `git diff 6c42ab85..72fee667`;
- the sheet `review/sheet-v3.md`;
- the pictures in `final5/` and `comp-final5/`;
- the log `tmp-final5/mbix-1379-o1a.jsonl` (and `tmp-try21/`);
- Supabase at `86c813ec`: `copywriting.mdx`, the writing guide the profile names, and `ui-patterns/empty-states.mdx`.

My notes and scripts are in `review/round3/I/`:
- `logsum.py` and `logsum.txt`: the log, summarised;
- `evidence-log.txt`: the log lines cited here, with their line numbers;
- `excel-grep.txt`: the searches cited in I-S4 and I-O3;
- `pr1597.diff`, `pr1599.diff` and `pr1582-results.txt`: the open PRs read for axis 10.

I wrote the findings below before I opened any earlier round's file (see the last section).

**Counts:** must fix 0 · should fix 7 · optional 3.

There is no must fix. Every finding I could demonstrate is a should fix by its effect. I-S2 may be a must fix by its effect, but no picture holds it, so it is ranked should and its capture is asked for (Q1).

Log lines are cited as `log:N`, line N of `tmp-final5/mbix-1379-o1a.jsonl`. Code is cited at 72fee667 unless a PR is named.

---

## Should fix

### I-S1 · axes 4, 5, 7 · 4d's words cannot tell the «*» row from a row whose Type is blank

**Claim.** The pane gets the same `null` for the «*» row as for a real row whose Type is blank. So under blank, the recommended option, two rows get words written for another row:

- **A Pile types row whose mark was cleared** gets the «*» row's words: «No pile type in this row yet. Fill in the row and add its zones on Cage to draw it.»
  - The words fit a row being begun.
  - They do not fit a type whose mark was cleared. Its zones on Cage still carry the old mark, and Cage lists types by mark, so a row with no mark has no zones to add.
  - What is missing is the mark. Typing it again brings the type back with its zones.
- **Piles' «*» row** gets «This pile has no type yet. Enter one in Type to draw it.», though there is no pile yet.

4d (sheet-v3.md:81) counts "a blank Type" among its rows, but gives words only for the «*» row and for a pile.

The state listed for it never showed these words. "A type's mark cleared in the workbook" ends on P1, because the grid moves to its first row (#1553). #1592's E-O1 notes only that the two pictures are the same, so it is incomplete.

**Evidence.**
- `RebarXContent.cs:1263`: the «*» row publishes `null`.
- `RebarXContent.cs:1268-1280` (`MarkOf`): a row whose Type is blank gives `null` too (`:1280`).
- `RebarXContent.cs:1200`: `Follow(MarkOf(e.Selection), id == PilesPage)`. Only the page tells the cases apart.
- `RebarXDrawingTab.MockO1A.cs:352-355` (`NoTypeWords`): the words come from `(mark, fromPiles)` alone.
- log:41 (types-star-blank): `trace=P1,P1,P2,-`, words «No pile type in this row yet. Fill in the row…».
- log:25 (cleared-blank): `trace=P1,P1,P2,-,P1`. The cleared row sent the same `-` before the grid moved to P1 (`currentAfter "P1"`).
- `final5/RebarX-clay-light-o1a-cleared-blank-1100x640.png`: the current-row marker is on P1 (≈x530-1222, y197-240), and the cleared row is not current.

**Fix I would accept.**
- `Follow` takes the row's kind: no row (the «*» row), a row with a blank Type, or a mark.
- The two missing cases get their own words, for example:
  - a Pile types row with a blank Type: «This row has no type yet. Enter one in Type to draw it.»;
  - Piles' «*» row: «No pile in this row yet. Fill in the row and its Type to draw its pile type.»
- 4d gives the words for all four cases.
- The page draws the cleared row, clicked again after the grid has moved to P1 (#1553).

### I-S2 · axes 4, 5, 7 · With no type drawn, O1 A falls back to today's path and drops its own rules

**Claim.** Wherever the read draws no type, `FillO1ABody` takes main's path (`MockO1A.cs:288`).

(a) **The chosen type is left out and no other type is drawn.** The pane shows:
- D2 «Drawing» (`:299`);
- every left-out type in the list (`:292`);
- then «Nothing to draw yet.» (`:294`).

With another type drawn, the same row shows D2 «Pile type P3» and «Not drawn: P3 (Error)» in place of its drawings (`:306-318`; log:45, log:59).
- Two of the sheet's rules then fail: row 92 (the chosen type left out says so «in place of its drawings») and row 78 (D2 names the type the body shows).
- «yet» says nothing has been entered yet, while the list just above says why nothing is drawn.
- This is the first state the owner met in Excel (#1357, fault 1): P1 with a longitudinal zone only is left out by Z-02.
- With Settings' laps empty, V-01 leaves every type out (#1357). The list is then as long as Pile types, and it is not drawn at 600 × 400.

(b) **The table has no pile type: the first run, one of the profile's states.** The «*» row is current, and under blank `_followedBlank` is set. But `drawings.Types.Count == 0` comes first (`:294`), so the pane shows «Nothing to draw yet.», with no action.
- The «*» row's own words say what to do.
- The guide asks for the action: `copywriting.mdx@86c813ec:156-172`, "Explain what's missing, then how to add it", and "Include the action"; `empty-states.mdx@86c813ec:6`.
- The same happens on the «*» row while every type is left out.

Neither state is among the 47 drawn (sheet-v3.md:3-24), and neither is under "Not drawn" (:26-29).

**Evidence.**
- `RebarXDrawingTab.MockO1A.cs:288-300`, against `:306-318`.
- log:45 and log:59: the other path.
- #1357's diagnosis comment: "types=0 leftOut=P1:Error … the drawing pane reads 'Nothing to draw yet.'".
- No picture holds these states: see Q1.

**Fix.**
- Apply row 92's rule whenever the followed type is left out, whether or not another type is drawn.
- Under blank, an empty table shows the «*» row's words.
- «Nothing to draw yet.» stays only where no row drives the pane.
- Draw both states at both sizes.

### I-S3 · axis 4, a live change through a redraw · Every read makes the pane's canvases again, so zoom and the keyboard's place are lost at any edit

**Claim.** O1 A puts the pane beside the editing grid. Every `ModelChanged` calls `Refill`: a write of the window's, or a change in the sheet, in any table.
- `Refill` makes a new read.
- The canvases are kept only when the read is the same object (`MockO1A.cs:253`), so the body is disposed and made again (`:267`).
- A new canvas opens fitted (`DrawingCanvas.cs:22`). A canvas that is kept and given a new `Scene` keeps a zoomed view in place (`:136`).

What the user loses:
- **The zoom.** Row 85 relies on it: «The true turns show once zoomed». After the next edit anywhere, the elevation is back to the fitted band.
- **The keyboard's place.** A keyboard user in the pane (log:63, focus on «Section C, P1») loses the focused control when a change comes from Excel.

The sheet's Cost (sheet-v3.md:111) says a read remakes the body. It does not say what the user loses, and no state shows it.

**Evidence.**
- log:17 (page-return): `canvasesMadeAfterOpen 8`.
- log:35 (hidden-rebind: the same steps, then B-02's Easting changed in Piles): `11`. An edit that does not change P2's drawing made its three canvases again.
- `RebarXContent.cs:723-767` (`:766`, `_drawing.Refill(_reads)`); `RebarXDrawingTab.cs:189-191`, `:233-237`.

**Fix.**
- A read that keeps the type shown and its number of sections sets the new scenes on the canvases it already has, as a follow does. A zoomed view then keeps its place, and the focus stays where it was.
- Or the sheet records the loss as a decision, and the page draws it: zoom, edit, fitted.

### I-S4 · axes 5, 6: no route that does not exist; a plan is not an approval · The sheet draws Excel's selection driving the pane, but it needs SH-4, which is not built

**Claim.** Row 3 (sheet-v3.md:80) says «Excel's selection on a row of the table drives it as the page's row does; one that maps to no row sends nothing». The row's class is «S. Needs P2 (#1432)», and the P2 additions (:132) route «Excel's selection that maps to no row sends nothing» to #1432.

P2 does not send Excel's selection. Nothing at 72fee667 does:
- The contract leaves it to SH-4: `PageSelection.cs:95`, «SH-4 maps Excel's own».
- #1432 says of the channel «Nothing publishes to it», and it covers only the table's current row.
- SH-4 (#139) is to send it. The owner's answer of 2026-12-16 is on #139 (comments -7749940666 and -7750020576): «Excel ← النافذة دائمًا». SH-4 is not built, and the sheet does not name it.

So the mock has a receiver for a sender that does not exist yet (`RebarXContent.cs:1199`). #1379's build, which needs only P1, P2 and P3, will not have this behaviour.

Once SH-4 sends Excel's selection, the grid will still not follow it: TableView only publishes to the channel. The pane would then name a type whose row the grid does not show, and the sheet does not cover that state. Which part moves the grid is not assigned: outside: file it.

**Evidence.**
- `git grep -n "SelectionSource.Excel" 72fee667 -- '*.cs'` finds:
  - `RebarXContent.cs:1199`: the mock's check;
  - `PageSelection.cs:152`: the contract;
  - the channel's tests;
  - nothing else (`review/round3/I/excel-grep.txt`).
- The only production `Selection.Select(` calls are `RebarXContent.cs:874` and `:1264`. Both send `SelectionSource.Page`.

**Fix.**
- Row 3's class says «Needs P2 (#1432) for the page's row, and SH-4 (#139) for Excel's selection».
- The owner's page says that #1379's build follows the page's row only, and that Excel's selection comes with SH-4.
- The P2 addition about Excel moves to #139.
- File the grid's part: which code moves a page's current row to a selection that came from Excel.

### I-S5 · axis 6, no silent failure · The interim's Export turns off with no reason for a type that is shown but has no sheet

**Claim.** Export gives a reason only where no type is chosen (`RebarXDrawingTab.cs:124`).
- A drawn type whose sheet does not compose turns Export off (`:468`), and the button says nothing.
- `ButtonSlot.cs:160-171`: the window has words of its own only for a use not decided yet and for work still running.
- The cause goes only to the log: «RebarX has no sheet 2 of pile type …» (`:513`).

Where a reason is given, it is not specific. Beside D2 «Pile type P3» it says «The Drawing pane draws no pile type to export». The guide asks: "Be specific about the problem" (`copywriting.mdx@86c813ec:75-80`).

#1597 adds a cause: a sections sheet that does not compose (`Exportable`).

Main's picker has the same silence. That part is outside: file it.

**Evidence.**
- log:47 (five-cuts): `export "chosen=P1 sheet=False"` with D2 «Pile type P1». The interim's split for this type was not captured: see Q3.
- log:59 (interim-left-out): `tip=Export PDF\nThe Drawing pane draws no pile type to export`.
- `final5/RebarX-clay-light-o1a-interim-left-out-1100x640.png`: Export PDF is grey at ≈(1156-1332, 52-95), while D2 shows «Pile type P3» at ≈(1240-1370, 190-225).

**Fix.**
- `whyNot` says each cause, for example «P3 is not drawn, so it has no sheet to export», and «P1's sheet 2 does not fit: …» with the logged reason in words.
- It covers #1597's sheet 3 as well.
- File the picker's case for main.

### I-S6 · axis 10 · #1597 changes the interim's switch and Export, and the O1 A paths would not carry the change

**Claim.** #1597 (open, ready for review, MERGEABLE, head 5af6fb65) was opened at 19:51Z, after the sheet. It rewrites the parts of `RebarXDrawingTab.cs` that the interim keeps:
- a third view, «Sheet 3», while the type has a sections sheet (`SectionsView`, called from `Show`);
- Export's condition, `HasSheet() => Exportable(ChosenMark())`: sheet 2, and sheet 3 where the type needs one;
- sheet 3 written beside the chosen file;
- `keepSections` in `Fill`.

The mock copies `Fill` and `Show` as `FillO1ABody` and `ShowO1A` (`MockO1A.cs:338`, `:400`), and neither calls `SectionsView`. A build that merges both would show no «Sheet 3» in the interim, while Export writes it. Its reason would also miss the new cause (I-S5).

The five-cuts type is such a type.

The sheet's "Other PRs on the same code" (sheet-v3.md:145-148) does not name #1597.

**Evidence.**
- `gh pr diff 1597`: `review/round3/I/pr1597.diff:1321`, `:1460`, `:1475`, `:1479`.
- `gh pr view 1597`: createdAt 2026-12-22T19:51:16Z. The sheet is from 22:42 +03:00, that is 19:42Z.

**Fix.**
- Add #1597 to the list and to the build's spec:
  - the interim's O1 A paths call `SectionsView` and keep `keepSections`;
  - Export's reason covers `Exportable`.
- The coordinator sets the order of the two.

### I-S7 · axis 10 · Open work changes lines the sheet asks the owner to approve, and the sheet does not name it: #1501 and #1582 (the caption), #1599 (the same five files), and #1439

**Claim.**
- **#1501 and #1582: bundled bars (part a open).**
  - A bundle's bars are separate bar lines at one place. #1582: "Bar line i stands at place i mod places".
  - Part b owns "the section and the schedule's words", «13×2T32».
  - The caption counts bar lines (`MockO1A.cs:413-425`). So a 13×2T32 zone would read «26T32», and a staggered lap «26T32, lapped: 39 bars».
  - Row 6, the caption (sheet-v3.md:89), is a new string that the owner closes on the page, and it says nothing of bundles.
- **#1599: #1438's Issues tab (draft, opened after the sheet).**
  - It changes `SideTab.cs`, `SidePaneParts.cs`, `TableView.cs`, `RebarXContent.cs` and `WindowView.cs`: the same five files the mock changes in the platform and the module.
  - It already waits on #1431 (P1).
- **#1439 (open since 10:48Z).** The «Not drawn» line becomes a link that opens the Issues tab on the type it names.
  - Rows 92 and 93 keep those lines «unchanged», as plain labels (`MockO1A.cs:358-362`).
  - The keys row (sheet-v3.md:99) has Tab reach the elevation first. A link takes the focus, so it becomes the pane's first tab stop.
  - #1439's part-6 note (2026-12-22 17:34Z) names only today's `RebarXDrawingTab.cs:256`, and not O1 A's two places. This repeats round 1's D-O2 (see the last section).

**Fix.**
- Name #1501 and #1599 at sheet-v3.md:145-148.
- In row 6, say that a bundle's form belongs to #1501 part b, and that once bundles exist the caption counts places, not lines.
- Do D-O2's #1439 half: a comment on #1439 that names O1 A's chosen-type line and its list of others.

---

## Optional

### I-O1 · axes 4, 5 · Under keep, the first open from a row with no drawn type draws the first type

- Before the pane has a read, keep keeps the row (`MockO1A.cs:123`).
- `Judge` does nothing under keep (`:211`).
- `chosen ?? drawings.Types[0]` (`:333`) then draws P1, with D2 «Pile type P1», beside the «*» row or beside a pile with no Type.
- Row 83 (4e) says «The first drawn type only for an empty table».
- In the interim, Export says «The Drawing pane draws no pile type to export» before the open (`RebarXDrawingTab.cs:482-484`), and is on for P1 after it.

Fix: 4e says this for keep, or keep also opens on the words.

### I-O2 · axes 5, 7 · outside: file it · Sheet 2's view says «Nothing to draw yet.» for a type whose sheet is refused

- `ShowView` gives the sheet canvas a null scene when `SheetOf` is null (`RebarXDrawingTab.cs:363-373`).
- The canvas then shows `EmptyText`. For a type that has data, that is a false cause.
- This is main's code. #1597 keeps it: «A type with no such sheet shows the canvas's empty words» (pr1597.diff:1419).

Fix: file it, with the words of I-S5.

### I-O3 · axis 6 · outside: on #1169 · The failed section's «Open the Log Viewer» opens nothing, and #1169's own rule for the meantime cannot be followed

- `final5/RebarX-clay-light-o1a-section-fails-1100x640.png`: the link is at ≈(1350-1547, 832-855).
- No production code subscribes to `DrawingCanvas.OpenLog` (`excel-grep.txt`). The canvas raises it, and nothing handles it.
- #1169 says «Until it exists, a module must hide the failure link».
- `DrawingCanvas.cs:350` draws the link on every failure, with no switch to hide it.
- Row 96 names #1169. #1169 itself is incomplete.
- This repeats round 1's C-SHOULD-1 on the link, which was closed as #1169's (see the last section). Only the missing switch is new.

Fix: add the switch, or the path, on #1169.

---

## Questions for the session that ordered the review: captures this review could not make

- **Q1 (I-S2):** `o1a-only-type-left-out`, with #1357's input (P1 with a longitudinal zone only), and `o1a-empty` (no pile types, the «*» row current). Each under blank and keep, at both sizes.
- **Q2 (I-S1):** a Pile types row whose Type was cleared, clicked again after the grid moved, under blank; and Piles' «*» row under blank.
- **Q3 (I-S5):** the interim with five-cuts' P1, which is drawn but has no sheet: the split's tooltip and accessible description.
- **Q4 (I-S3):** `o1a-zoom`, then B-02's Easting changed: `cageShown` before and after.

## Repeats of earlier rounds

I checked these after the findings above were written. I read only round 1's `findings-*.md`, `fix-plan.md` and `closure-list.md`, and round 2's `round2/*.md` and `fix-plan-r2.md`, and only for these points. I did not read the other round-3 reports.

| Mine | Earlier | How they relate |
| --- | --- | --- |
| I-S1 | Round 2: F-S3, ruled on by ADV4, with its table of words; E-O1 (the cause is #1553) | **Extends.** The ruling gives words for the «*» row, a pile with a blank Type, a mark that no type has, and keep's «no longer». It has no words for a Pile types row whose Type is blank, nor for Piles' «*» row. E-O1 found that the two cleared pictures are the same, but not which words the cleared row would get. |
| I-S2 | none found | **New.** Round 1's A-finding at findings-A.md:146 is about 4d blank while every type draws. |
| I-S3 | Round 1: B-MUST-3 («Zoom is lost at the next row»), fixed for follows by D-S1 / F12 | **Extends.** D-S1 reuses canvases when the row changes. The loss at a read was not ruled on: the sheet's Cost keeps it as today's. |
| I-S4 | Round 1: D-SHOULD-2 (SH-4 maps Excel's selection; closed as «Excel's selection with no row sends nothing») | **Partly a repeat.** D-SHOULD-2 set how the pane treats Excel's selection, and it is closed. It did not rule on row 3 naming P2 rather than SH-4 as what the behaviour needs, nor on the grid. My first draft said #139 had no selection mapping. D-SHOULD-2's pointer to #139's comments showed that was wrong, and I corrected the claim. |
| I-S5 | Round 2: F-S1 = G-S1 (confirmed should) | **Extends.** F-S1's fix gave a reason where the pane shows no drawn type. The drawn type that has no sheet was not covered. |
| I-S6 | Round 2: F-S5 (the five PRs) | **New.** #1597 opened after round 2 and after the sheet. |
| I-S7 | Round 1: D-OPTIONAL-2 (#1439 and #1464; fix-plan.md:117, «D-O2 → #1439 and #1464») | **#1439's part repeats D-O2,** which was ruled optional. Its fix was done on #1464 (a comment at 17:47Z naming O1 A's place) and not on #1439. **#1501, #1582 and #1599 are new.** |
| I-O1 | Round 2: M-E1 (E-M1 = F-M2) and its check (G: «`Types[0]` is used only when no row was followed») | **What remains of M-E1's fix, under keep.** A row with no drawn type is followed, but judged as nothing under keep, so `Types[0]` is drawn. G's sentence does not hold for that row. |
| I-O2 | none found | **New.** It is main's code: outside: file it. |
| I-O3 | Round 1: C-SHOULD-1 (the link is dead; closed as #1169's) | **A repeat,** except that #1169's rule for the meantime has no switch. |
