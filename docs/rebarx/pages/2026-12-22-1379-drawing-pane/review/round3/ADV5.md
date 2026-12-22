# Adversary 5, round 3: #1379 stage 5, closing the round

**Read:** the brief (`round3/brief.md`), `mbi-review`'s adversary rules, `mbi-design` stage 5, the profile, `sheet-v3.md`, `fix-plan-r2.md`, and the four inputs: `H.md`, `I.md`, `J.md` and `peer-1574.md`.

**What I checked against:**
- **The mock:** `72fee667`, this worktree's HEAD, over main `6c42ab85`.
- **Today's main:** `origin/main` at `33c58b82`.
- **Supabase:** checked out at the pin, `~/.cache/oxygen/upstream/supabase-86c813ec03e3`, `86c813ec03e3…`.
- **The log:** `tmp-final5/mbix-1379-o1a.jsonl` (94 lines) and `tmp-try21/`.
- **The record:** read-only `gh`. That covers #1603, #1605, #1615, #1592, #1551, #1432, #139 and its comments -7749940666 and -7750020576, #1169, #1253, #999 and #998, and the states of #1597, #1599, #1607, #1582, #1519 and #1562.

**What I did not do:**
- I opened no picture: the code, the log and the scripts answered every question here.
- I changed nothing in the worktree, wrote no ref, and posted nothing.

**My files, in `review/round3/ADV5/`:**
- `logsum.py` and `logsum.txt`: the log, one block per line.
- `remake.py` and `remake.txt`: the must's demonstration.
- `merge-tree-main.txt`: a dry run of merging today's main into the mock. It uses the old three-argument `git merge-tree`, which writes nothing.
- `pr1605.diff`.

## Counts after this pass
- **Must:** 1 (P-M1, peer-1574, which carries I-S3).
- **Should:** 6, in fix order:
  - I-S2;
  - J-S1, which carries I-S5;
  - H-S4, which carries I-S4's sheet part, I-O1 and H-O2's first part;
  - H-S3;
  - J-S2;
  - I-S6, which carries I-S7's PR parts and four PRs no reviewer named.
- **Optional:** 15.
- **Outside, to record:** one new issue (O-1, the window's heading weight) and four comments: O-2 on #139, O-3 on #1615, O-4 on #1169 and O-5 on #1439. Main's Export words are already #1615, so nothing more is filed for them.
- **Kills:** 7 sub-claims or ranks, each with its reason below.
- **Round 2's items:** J's closure stands. I spot-checked M1 (log #47/#48), M-E1 (#53–#56), M-E3 (#63–#66), S2 (#29–#34, #41/#42) and S5 (#61/#62), and each holds.

---

## Verdicts, finding by finding

| Id | Verdict | What I opened, and the reason |
|---|---|---|
| **peer-1574** | **Must: P-M1.** It carries I-S3. | **The path:** `RebarXContent.cs:723` `OnModelChanged` → `:766` `_drawing.Refill(_reads)` → `RebarXDrawingTab.cs:191` `_readOf = null` → `:258-262`, where the MockO1A branch returns before main's `Fill` → `MockO1A.cs:251-253`, where a new read is never `ReferenceEquals(drawn, _drawings)` → `:267`, which disposes every control → `:338-342`, which makes the views (interim), the elevation and the sections again. <br>**Where the press is:** `EditService.cs:1026-1039` raises `ModelChanged` synchronously, and `DrawingCanvas.cs:114-116` makes the canvas `Selectable` and a `TabStop`. So a press on a canvas moves the focus, confirms the grid's open value, and refills the pane inside the press. <br>**Demonstrated:** see the must below. |
| **I-S3** | **Folded into P-M1.** | The same cause, seen as zoom and focus. Its focus part is P-M1's. Its zoom part is #1603's open A or B, which is the owner's (see P-M1). |
| **I-S2** | **Should.** | `MockO1A.cs:288` takes `Types.Count == 0 \|\| _followedBlank` before row 92's rule (`:306-318`). So a lone left-out type shows D2 «Drawing», the list, and then «Nothing to draw yet.» (`:292-299`). Under blank, an empty table shows `EmptyText` and not the «*» row's words (`:293-295`). Neither state is among the 47 (sheet-v3:3-29). `mbi-design` stage 4 lists «empty». This is not round 2's E-S6, which ADV3 dropped because «nothing shows that O1 A changes these states»: O1 A changes both. |
| **J-S1** | **Should.** It carries I-S5. | The split is redrawn only when `HasSheet()` flips (`MockO1A.cs:124, 132, 193-195`). The reason also turns on `ChosenMark() == null` (`RebarXDrawingTab.cs:124`). `SlotLook.PutState` writes the tip and the description only when the window draws the split (`SlotLook.cs:66-75`; its only callers are the Draw passes; the export split's is `TopRow.cs:425`). Neither a heading change (`RebarXContent.cs:228-231`) nor a follow (`:1196-1201`) redraws the window. So a move from a left-out type to a drawn type with no sheet (five-cuts' P1, log #47 `sheet=False`) keeps the old reason, and the reverse move does the same. |
| **I-S5** | **Folded into J-S1.** One claim is killed (K1). | Its true part: a drawn type with no sheet gets no specific reason (`RebarXDrawingTab.cs:124, 468, 513`). The «draws no pile type» words beside D2 «Pile type P3» are not specific either. Its outside part is already #1615 (K2). |
| **H-S4** | **Should.** It carries I-S4's sheet part, I-O1 and H-O2's first part. | **Row 3:** `PreviewPane.tsx@86c813ec:117-125` reads one explorer's single `selectedFilePreview`. It has no page in front, no re-send, no first-open rule and no Excel. Those are round 2's own fixes (`RebarXContent.cs:353-361, 400-402, 1196-1201`), classed S. <br>**Row 83 (4e):** S cites `TabRead.FirstDrawn` (`RebarXDrawingTab.cs@e87a8009:678`), which is Xadd-in's code, not Supabase's product. Supabase does the opposite (`PreviewPane.tsx:130`, `if (!file) return null`). <br>**Row 89:** the notation's S cites `ElevationScene.cs@e87a8009:395-398`, RebarX's own drawing. `copywriting.mdx` has no rule on bar notation (grep: none). <br>**Precedent:** round 2's S7 and S8 made class honesty a should. |
| **I-S4** | **Folded into H-S4**, with its outside part filed (O-2). | Row 3 says «Needs P2 (#1432)». The sender of Excel's selection is SH-4 (#139), and it is not built: `PageSelection.cs:95`, «SH-4 maps Excel's own». The only production `Select` calls are `RebarXContent.cs:874` and `:1264`, both `Page`. #1432's comment item 5 names SH-4, but the sheet does not. The owner's answer (#139 -7750020576), «Excel ← النافذة دائمًا، والعكس بزر», agrees with row 3's direction. So there is no conflict, only a missing dependency. |
| **I-O1** | **Folded into H-S4 (row 83).** | Under keep, the first open from a row with no drawn type draws `Types[0]` (`MockO1A.cs:123, 211, 333`). 4e says «only for an empty table». Its text is the sheet's to fix in the same pass. |
| **H-S3** | **Should.** Its outside part is filed (O-1). | D2's title is `new Font(from, FontStyle.Bold)` of P1's Segoe UI 14 (`SidePaneParts.cs:261, 409-411`; `PutFont` at `:205-215`). The weight is main's, from #900 (9916f449). The family is the mock's, through P1. D9 says headings are Semibold (`.claude/mbi-design-profile.md:211-214`). SheetTitle is `text-lg` with no weight (`sheet.tsx@86c813ec:226`). Row 91 claims M (D9) for «the pane's text», and no row states the title's face or size. #1551 covers the family only. |
| **J-S2** | **Should**, by `mbi-review`'s twin rule. | `MockO1A.cs:413-415` repeats `SectionScene.cs:80-81` and `:115-118` (`from <= at && at <= to`) word for word. They agree today and can drift apart. That is how M1's fault came. The fix is one line in the build's spec. |
| **I-S6** | **Should.** It carries I-S7's #1501/#1582 and #1599 parts, and #1605, #1607, #1519 and #1562, which no reviewer named. | **#1597:** open, not a draft, MERGEABLE, head now 3443c12b. It adds `SectionsView` in `Show` and `keepSections` in `Fill`, and makes `HasSheet` `Exportable` (`I/pr1597.diff:1321, 1460, 1475-1479`). The mock's copies (`MockO1A.cs:338-342, 364-401`) carry none of these. <br>**#1519 and #1562:** both merged after the sheet (20:09Z and 20:17Z), and the mock holds neither. sheet-v3:148 still calls them open. A dry merge of 33c58b82 into the mock conflicts in `RebarXContent.cs` (3 blocks) and `RebarXDerived.cs` (1 block) (`ADV5/merge-tree-main.txt`). <br>**#1605** (draft, 19:59Z): rewrites `Refill` and `Fill` (HoldForPress, the list and the views kept). <br>**#1607** (draft, 20:01Z): `RebarXContent.cs`, `RebarXDrawingTab.cs`, `TableView.cs`. <br>**#1599** (draft): eight of the mock's platform and module files. <br>**#1582 for #1501:** a bundle's bars become bar lines, so the caption would count lines, not bundles. #1501 part b owns those words. |
| **I-S7** | **Its PR parts are folded into I-S6.** The #1439 part is optional, a comment on #1439 (O-5). | The #1439 part repeats round 1's D-O2. That fix went to #1464 and not to #1439. |
| **I-S1** | **Re-ranked: optional.** The Piles part is killed (K3). | The code holds: a blank Type and «*» both arrive as `null` (`RebarXContent.cs:1263, 1280`; `MockO1A.cs:352-355`). For a Pile types row whose Type is blank, the «*» words are imprecise but not false: «Fill in the row» is what it needs. The cleared case is reached only after a second click (#1553 moves the grid). This is a words refinement for the stage-6 page, not a should. |
| **H-S1** | **Optional.** H's own re-rank stands (K4). | Log #9: scroll `[254,2166,760]`, cell 654–1014, caption from 1038. The should part repeats E-M3, which ADV3 ruled. New: at 1100 × 640 the cell and its caption (about 504 px) fit in 760, so they can scroll in together. |
| **H-S2** | **Optional.** H's own re-rank stands (K4). | Log #19/#20 confirm the cuts. This repeats E-S8, which ADV3 ruled. New: keep the mark's end, or drop «Pile type » first. |
| **H-O1** | **Optional, confirmed.** | `_bodyHooked` is per tab (`MockO1A.cs:86, 278-284`), but `CreateBody` makes a new body each time (`RebarXDrawingTab.cs:152-153`). The window disposes a tab's body only when the tab leaves the content (`WindowView.cs:407-411`) and makes it again on the next open (`:259-262`). `NoElement()` holds no tabs (`RebarXContent.cs:328`). So the path is rare: every table Missing, then created. |
| **H-O2** | **First part folded into H-S4. Second part killed (K5).** | — |
| **H-O3** | **Optional, confirmed.** | The profile names 100, 150 and 200 % and puts the floor at 200 % (`profile:224-225, 236-239`). sheet-v3's «Not drawn» list (:26-29) leaves 100 % and 200 % out. |
| **H-O4** | **Optional.** | Axis 9 asks for the longest task. The log counts only canvases. O1 A adds little cost of its own: a follow sets scenes from the cached read, and the read's cost is today's. |
| **H-O5** | **Optional: an addition to #1592.** | `Say` drops the bool (`MockO1A.cs:235-236`). Whether .NET 4.8 raises the notification inside `EXCEL.EXE` is the open Q11, so this is for the owner's Excel or Narrator check. |
| **I-O2** | **Optional, outside.** A comment on #1615. | `RebarXDrawingTab.cs:363-373` gives the sheet canvas a null scene, so it shows «Nothing to draw yet.» for a type whose Sheet 2 is refused. #1597 keeps this. Neither #1615, which holds the Export's words, nor #1253 holds the view's words. The cause is the same as #1615's. |
| **I-O3** | **Optional, outside.** A comment on #1169. | #1169 says «Until it exists, a module must hide the failure link», but `DrawingCanvas.cs:896` sets the link on every failure, and the canvas has no switch to hide it. Only the missing switch is new; C-SHOULD-1 was closed as #1169's. |
| **J-O1** | **Optional, confirmed.** | `J/bottom_gap_1100.txt`: ink at y 998, the border at 1000. `_600`: ink at 638, the border at 640. The 16-DIP bottom padding lies outside the scroll extent. |
| **J-O2** | **Optional.** | `MockO1A.cs:419-427`: no fixture reaches it. |
| **J-O3** | **Optional (records), confirmed.** | #1592's «F-O3 and E-S4's parts» lists «not announced» and «Say from a shut pane» as open. Both were fixed at 798cfaf2 (`SayChange` at :217, called at :240; `!_body.Visible` at :230). |
| **J-O4** | **Optional, confirmed.** | `MockO1A.cs:28` («come after them»), `:171-173` (the doc comment displaced), `:96` and `:473` («Elevation and sections · P1», «middle dot»). |
| **J-O5** | **Already filed as #1615.** Nothing to do. | — |

### Overlaps, each ruled once
- **I-S3 with peer-1574:** P-M1 carries it.
  - Focus lost on a read: P-M1.
  - Zoom lost on a read: #1603's open choice, A or B (owner's).
- **J-S1 with I-S5 and #1615:** J-S1 carries the mock's interim. I-S5's specific words go into J-S1's `whyNot`. Main's «Not available yet» is #1615, with I-O2 added to it as a comment.
- **H-S4 with I-S4:** H-S4 carries row 3's class and its dependency on SH-4. I-S4's grid part is outside (O-2).
- **H-S4 with I-O1 and H-O2's first part:** one pass over every row whose S cites Xadd-in's own code (rows 3, 83 and 89), carried by H-S4.
- **I-S6 with I-S7:** I-S6 carries the collision list.

---

## The must

### P-M1 (peer-1574, carrying I-S3): a read makes the pane's controls again, so the first press after an open edit is lost
**Axes:** 4 (a live change through a redraw), 3 (focus), 6 (no silent failure). **Rank: must.**

**The claim.** Every model change refills the pane with a new read, and `FillO1ABody` then disposes every control and makes it again.
- Model changes include a write of the window's own, and an edit in Excel to any table.
- The controls made again are the elevation, each section, each caption, the left-out labels and, in the interim, today's view switch.

So:
- **A press on a drawing after a value is left open in the grid** confirms the value and refills the pane inside the press. The pressed canvas is disposed during its own `WM_LBUTTONDOWN`, and the press is lost.
- **In the interim, a press on «Sheet 2» or «Elevation and sections»** throws `ObjectDisposedException` from `WmMouseDown`. That is #1574's fault, and the MockO1A branch (`RebarXDrawingTab.cs:258-262`) bypasses #1605's fix for it.
- **A keyboard user in the pane** (log #63, focus on «Section C, P1») loses the focused control at any edit made in Excel.

**The demonstration (run read-only):**
- **The log, counted by `ADV5/remake.py` (output in `remake.txt`):**

  ```
  clay-light-o1a-page-return    trace=P1,P1,P2,P1,P3,P2     follows make  8, log counts  8, made by other than a follow: 0
  clay-light-o1a-hidden-rebind  trace=P1,P1,P2,P1,P3,P2,P2  follows make  8, log counts 11, made by other than a follow: 3
  ```

  This holds at both sizes. The only step hidden-rebind adds is B-02's Easting changed in Piles (`RebarXScenarios.Mock1379.cs:90-94`), a value P2's drawing does not use. That read made P2's elevation and both its sections again.
- **The code:** the path in the table above. `EditService.cs:1039` raises `ModelChanged` inside the commit, and `DrawingCanvas.cs:114-116` makes a press focus the canvas.
- **The consequence, measured on main by the same mechanism:**
  - #1605's body: `RebarXFirstPressTests`, 3 of 9 fail on main, with `ObjectDisposedException('RadioButton')` from `WmMouseDown`.
  - #1603: «the pressed elevation canvas was disposed during the down»; `GetCapture()` was none.
  - The mock adds nothing that protects it. Inside Excel, nothing is known to catch the exception (#1603: no `Application.ThreadException` handler, facts-host 6.1).

**Why must, and not should:**
- sheet-v3:111, the build's cost spec, says «A read remakes the body, as today's Refill does».
- On #1603 the #1379 session answered the opposite: the build «will keep the canvases on a read».
- So the spec the owner would approve contradicts the session's own answer, and it would build back a fault that #1605 fixes on main.

**Fix:**
1. **In `FillO1ABody`:** where the new read still draws the type to show and no canvas failed, keep the elevation, the sections, the captions and, in the interim, the views with the view chosen. Set the new scenes, as the same-read path at `:253-264` does for a follow. Make or dispose only the difference in count, and make only a failed canvas again (`Remade`).
   - The left-out labels take the new text in place.
   - Where the type to show is no longer drawn, the controls go, as #1605's edge does.
2. **Merge #1605 when it lands:** take its `Refill`/`Fill`, with `HoldForPress` in `Refill`, and put the MockO1A branch back inside `Fill`, below `HoldForPress`.
3. **sheet-v3:111 becomes:** «A read keeps the canvases and, in the interim, the view switch: it sets their scenes, makes or removes only the difference in count, and makes a failed canvas again (#1574's rule, #1605; #1603).»
4. **The zoom and the selection after an edit:** the sheet names #1603's open choice. A refits and clears, as today. B keeps the user's view. Put it beside round 1's B-MUST-3, where zoom survives a row change, so that the two rules agree or the owner chooses the difference.

**How it shows fixed:**
- `remake.py` on the retaken log prints «made by other than a follow: 0» for hidden-rebind at both sizes.
- A new state, `o1a-keyboard-edit` (`o1a-keyboard-last`, then an edit from the workbook), logs `focused` still «Section C, P1».
- The build's tests follow `RebarXFirstPressTests`: one press after an open edit reaches the elevation, a section, and in the interim «Sheet 2».

---

## The shoulds
They are listed in the order I would fix them; the fix plan below gives each change and its check.

1. **I-S2 (axes 4, 5, 7). Two states drop O1 A's rules, and neither is drawn.**
   - A lone type left out shows D2 «Drawing», the list, and then «Nothing to draw yet.». With another type drawn, it shows D2 «Pile type P3» and its words in place of the drawings (row 92). This is the state the owner met first in Excel (#1357 fault 1).
   - An empty Pile types table, the first run, shows «Nothing to draw yet.» with no action under both options, even where blank gives the «*» row its words.
2. **J-S1 (axes 4, 5), carrying I-S5. The interim's Export reason goes stale, and then it is false.**
   - It is redrawn only when `HasSheet` flips.
   - For a drawn type with no sheet, it says «Not available yet» (`SlotLook.cs:79`), not the cause.
3. **H-S4 (axis 1), carrying I-S4's sheet part, I-O1 and H-O2's first part. Rows 3, 83 and 89 class as S behaviour that Supabase lacks, or that cites Xadd-in's own code.**
   - Row 3 needs SH-4 (#139) for Excel's selection, not only P2.
   - Row 4e omits what keep does at the first open.
4. **H-S3 (axes 2, 11). D2's title is Segoe UI Bold 14.** D9 gives headings Semibold, and SheetTitle is `text-lg`. Row 91 claims D9 for the pane's text, and no row states the title's face or size.
5. **J-S2 (axis 6, the twin rule). The caption and `SectionScene` each decide which bars hold a cut** (`MockO1A.cs:413-415`; `SectionScene.cs:80-81, 115-118`).
6. **I-S6 (axis 10), carrying I-S7's PR parts. The sheet's collision list (sheet-v3:145-148) is stale.**
   - #1597 changes the interim's views and Export.
   - #1605, #1607, #1599 and #1582/#1501 are unnamed.
   - #1519 and #1562 have merged: a dry merge conflicts in four blocks.

---

## Kills, with their reasons
- **K1. I-S5's «the button says nothing».** False. With `whyNot` null, `ButtonSlot.ReasonText` is null (`ButtonSlot.cs:165-172`), and `SlotLook.Reason` falls back to «Not available yet» (`SlotLook.cs:79`, `WindowWords.cs:17`), as J-O5 says. The words are not specific, and that part survives in J-S1.
- **K2. I-S5's «outside: file main's picker case».** It is already filed: #1615, 20:14Z, «Export says «Not available yet» for a drawn type whose Sheet 2 cannot be made». Filing it again would duplicate it.
- **K3. I-S1's Piles «*» part.** «This pile has no type yet. Enter one in Type to draw it.» fits a pile row being begun. Entering a Type in the «*» row makes the pile, and the pane draws its type. The proposed «No pile in this row yet…» is no truer.
- **K4. H-S1's and H-S2's should ranks.** Both are repeats of round 2's E-M3 and E-S8, which ADV3 ruled (`round2/ADV3.md:118-133, 257-275`). H re-ranked them itself. Only their new parts survive, as optional.
- **K5. H-O2's second part (the card's two text levels).** Answered: sheet-v3:89 now cites `OverviewLearnMore.tsx@86c813ec:137` for the place alone, as J confirmed at the pin.
- **K6. I-S3 as a should of its own.** Its cause is P-M1's. Its zoom part is an open owner's choice on #1603, A or B, and not a separate defect of this study. Round 1's B-MUST-3 is the precedent the owner sees beside it.
- **K7. peer-1574's «the «Open the Log Viewer» link» as a control a press can land on.** Moot. The link opens nothing (#1169): no production code subscribes to `OpenLog`, so a press lost on it loses nothing that P-M1 does not already cover.

## Outside this study: checked against the record

| Id | What | Filed already? | To do |
|---|---|---|---|
| **O-1** (from H-S3) | The window's heading weight has two deciders that disagree. **Bold**, through `BoldFont.Swap` or `FontStyle.Bold`, in six places: D2 `SidePaneParts.cs:261`, D5 `:501`, the table caption `TableView.cs:626`, `Table/TableRecord.cs:241`, #1224's C1 heading `EmptyState.cs:192`, and `TopRow.cs:293`. **Semibold**, D9's, in two: `SettingsSheet.cs:79-80` and `AlertCard.cs:112-113`. | No. I searched «Semibold», «BoldFont», «heading weight», «D9 bold» and «LookCaption bold». #998 OPTIONAL-4 notes only TableView's comment («semibold» against `FontStyle.Bold`), and #1551 covers the family. | **File one platform issue**: which weight the window's headings take, with both lists. P1 (#1431) follows its answer. |
| **O-2** (from I-S4) | The page's grid does not follow a selection that came from Excel. The channel's contract says «each listens to Changed and shows what the others sent» (`PageSelection.cs:126-127`), but at 72fee667 only the mock's `RebarXContent.cs:1196-1201` subscribes (`git grep "Selection.Changed"`). | No. I searched «Excel selection grid follows», «listens to Changed» and «SH-4 TableView». #1432 publishes, and #139 maps Excel in. | **A comment on #139 (SH-4)**: when SH-4 sends Excel's selection, the page's grid must move its current row to it, or the pane names a row that the grid does not show. Name who builds the listener. |
| **O-3** (I-O2) | Sheet 2's view shows «Nothing to draw yet.» for a type whose sheet is refused (`RebarXDrawingTab.cs:363-373`). #1597 keeps it. | No. #1615 holds only the Export's words, and #1253 does not cover it. | **A comment on #1615**: the same cause, a type with no Sheet 2, says a false cause in the view too. |
| **O-4** (I-O3) | #1169's rule for the meantime («a module must hide the failure link») cannot be followed: `DrawingCanvas.cs:896` sets the link on every failure, with no switch. | No. #1169's body and its one comment do not mention it. | **A comment on #1169.** |
| **O-5** (I-S7's #1439 part, D-O2's half) | O1 A's two «Not drawn» places: the list (`MockO1A.cs:292, 313, 327, 336`) and the chosen type's line (`:314`). A link there becomes the pane's first tab stop, and #1603's refill rule applies to it. | Half. D-O2 went to #1464 (comment at 17:47Z), not to #1439. | **A comment on #1439.** |
| — (I-S5, J-O5) | Main's Export reason for a type with no sheet. | **Yes: #1615.** | Nothing. |

---

## The round's fix plan

**Order of work:**
0. **Merge today's main into the mock**: `origin/main` 33c58b82 or later.
   - It holds #1519 and #1562. The dry run conflicts in `RebarXContent.cs` (3 blocks) and `RebarXDerived.cs` (1 block). Keep the mock's hooks in `Bind` and `CreatePageBody` on main's new bodies.
   - If #1605 has landed by then, take its `Refill`/`Fill`, `HoldForPress` included, and put the MockO1A branch back below `HoldForPress`. The coordinator holds the order of #1605 and #1597.
1. **Make the fixes in the order below.**
2. **Retake** every state the fixes touch, plus the new states.
3. **Run round 4:** a closure check of this plan, then an adversary. The skill closes stage 5 only when a review returns no must and no should.

| # | Item | The change, in the mock or the sheet | How a retake or a script shows it fixed |
|---|---|---|---|
| 1 | **P-M1 (must)** | **The mock:** `FillO1ABody` keeps the elevation, the sections, the captions and the interim's views across a read that still draws the type to show. It sets their scenes, makes or disposes only the difference in count, and makes only a failed canvas again. The left-out labels take the new text in place. <br>**The sheet:** :111 says so, citing #1574/#1605 and #1603. The zoom after an edit is #1603's A or B, put to the owner beside B-MUST-3. | `python -I ADV5/remake.py tmp-<new>/mbix-1379-o1a.jsonl` prints 0 for hidden-rebind at both sizes. A new state, `o1a-keyboard-edit` (`FocusLastSection`, then a `ChangeCell` in Piles), logs `focused: Section C, P1`. For the build: `RebarXFirstPressTests` extended to the elevation, a section and the interim's «Sheet 2». |
| 2 | **I-S2** | **The mock:** row 92's rule acts wherever the followed type is left out, whether or not another type is drawn. Under blank, an empty table shows the «*» row's words. Settle the first run's words under keep too, with an action (`empty-states.mdx@86c813ec:6`; `copywriting.mdx@86c813ec:156-172`). «Nothing to draw yet.» stays only where no row drives the pane. <br>**The sheet:** rows 92 and 94 name both states. | New states `o1a-only-left-out` (#1357's input: P1 with a longitudinal zone only) and `o1a-empty` (no pile types, «*» current), each under keep and blank, at both sizes. The log shows `heading «Pile type P1»` with `words «Not drawn: P1 (Error)»` and no «Nothing to draw yet.» for the first. The second shows the settled words. |
| 3 | **J-S1**, with I-S5 | **The mock:** `whyNot` gives each cause: <br>• no type shown: «The Drawing pane draws no pile type to export»; <br>• the type shown left out: «P3 is not drawn, so it has no sheet to export»; <br>• a drawn type whose Sheet 2 does not compose: the cause `RebarXSheet2.Of` refuses it for, in #1615's words, shared with main. <br>Redraw the split whenever that reason or `HasSheet()` changes: in `Apply`, and in `Follow`'s path before the pane has a body. It covers #1597's `Exportable` once merged. | A new interim state that moves left-out P3 → a drawn type with no sheet → P3. It needs a fixture that joins `LeftOutRows` and `FiveCutRows`. The log line gives the `tip` and `desc` after each move, and they change with each move. |
| 4 | **H-S4**, with I-S4, I-O1 and H-O2 part 1 | **The sheet only:** <br>• **Row 3:** S for «the pane shows the page's current row» (`PreviewPane.tsx:117-125`). The shared channel, Excel included, is R or the owner's answer: W-S6 part 4 (#900), #306 -7749705805, #139 -7750020576. «Needs SH-4 (#139) for Excel's selection.» The front-page rules are N, closed on the stage-6 page. <br>• **The P2 additions (:132):** «Excel's selection that maps to no row sends nothing» moves to #139's spec. <br>• **Row 83 (4e):** the class is «today's, kept» (`TabRead.FirstDrawn`), with `PreviewPane.tsx:130` named as the departure. Its text gains «and under keep, the first open from a row with no drawn type» (I-O1). <br>• **Row 89:** the notation is «unchanged: the drawing's (#310, ElevationScene)», not S. | `grep` the new sheet: no row classed S cites `RebarX…` or `ElevationScene` as its S source. Row 3 names #139. The stage-6 page says the build follows the page's row only, and that Excel's selection comes with SH-4. |
| 5 | **H-S3** | **The sheet:** a row for D2's title face. It is Segoe UI Bold 14 px: #900's weight, unchanged, on P1's family. It departs from D9's Semibold and from SheetTitle's `text-lg` (18 px, Regular), and points to O-1. Row 91 limits its D9 claim to the pane's body text. <br>**P1 (#1431):** follows O-1's answer. If the owner picks Semibold, P1 builds it from the «Segoe UI Semibold» family, as `SettingsSheet.cs:80` does. | The sheet names the face. P1's PR shows D2's title in the face O-1 decides, or keeps Bold with the departure recorded. |
| 6 | **J-S2** | **The build's spec:** a line at Cost or row 89: «the caption takes `SectionScene`'s held lines: one decider, an internal static both call». The mock may call it now. | `git grep -n "From <= .*At"` in `modules/rebarx` finds one decider. five-cuts' captions are unchanged (log #47/#48). |
| 7 | **I-S6**, with I-S7's PR parts | **The sheet:** the collision list (:145-148) becomes: <br>• #1597: the interim's O1 A paths call `SectionsView` and keep `keepSections`, and Export's condition is `Exportable`; <br>• #1605: `Refill` and `Fill` (step 0, P-M1); <br>• #1607: the same three files; <br>• #1599: eight of the mock's platform and module files, waiting on #1431; <br>• #1582 for #1501: row 89 says a bundle's form belongs to #1501 part b, and that once bundles land the caption counts places; <br>• #1519 and #1562: merged, and taken at step 0. <br>The coordinator orders them. | The sheet names each PR with its state at the retake. Step 0's merge is clean. A gallery state of the interim with a five-cut type shows «Sheet 3» once #1597 is merged into the mock. |

**Sheet lines to make in the same pass (optional, no retake needed):**
- **H-O3:** the «Not drawn» list says that 100 % and 200 % wait for the Virtual Display Driver (#172), and that the 192-DPI sweep is the only 200 % measure.
- **J-O4:** correct `MockO1A.cs:28`, `:96` and `:473`, and move `:171` above `:175`. This costs a minute in the mock.

## Optionals: where each goes
**Into #1592's checklist** (edit #1592; J-O3 also asks for that edit):
- **H-S1's new part:** a focused section scrolls its caption in too, where both fit (at 1100 × 640, 504 ≤ 760 px). A cut letter is drawn in the section.
- **H-S2's new part:** D2's cut keeps the mark's end (an ellipsis in the middle), or drops «Pile type » first. It lands in P1's `FitTitle` (#1431).
- **H-O1:** hook `Resize` and `ClientSizeChanged` for each body in `CreateBody`, not once per tab. Test: drop the tab, open it again, resize.
- **H-O4:** the build logs the milliseconds of each follow and each read at the largest real workbook. Compare them with the review profile's click budget (`.claude/mbi-review-profile.md:108-110`).
- **H-O5, added to the «inside Excel» item:** keep `RaiseAutomationNotification`'s bool for a test, and make Q11's answer the condition of row 98's T.
- **I-S1 (Pile types' blank-Type part):** the follow carries the row's kind, and 4d's words table gains a sentence for a Pile types row whose Type is blank. Put it to the owner on the stage-6 page.
- **J-O1:** keep the bottom padding inside the scroll extent, in `PaneCells.Lay` (P1), with `AutoScrollMargin` or a spacer.
- **J-O2:** the two-size caption form, with a fixture where the bar size changes at a cut.
- **J-O3:** strike the two fixed parts, and name the stale comment lines.

**Comments and issues:**
- O-1: a new issue.
- O-2: on #139.
- O-3: on #1615.
- O-4: on #1169.
- O-5: on #1439.
- J-O5: already #1615.

## Questions for the ordering session: captures this review could not make
- **Q1 (P-M1):** after the fix, retake hidden-rebind and the new `o1a-keyboard-edit`. If the gallery can post a press as `RebarXFirstPressTests` does, also take a first press on the elevation, and on the interim's «Sheet 2», with a value left open.
- **Q2 (I-S2):** `o1a-only-left-out` and `o1a-empty`, under keep and blank, at both sizes.
- **Q3 (J-S1):** the interim moving left-out → drawn with no sheet → left-out, with `tip` and `desc` in the log.
- **Q4 (#1603's choice, for the stage-6 page):** `o1a-zoom`, then an edit. Log `cageShown` after it under A and under B.

end of ruling
