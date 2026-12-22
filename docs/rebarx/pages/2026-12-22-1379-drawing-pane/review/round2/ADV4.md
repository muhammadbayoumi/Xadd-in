# Adversary 4, round 2: #1379 stage 5, axes 5–7 and 9–11

**Share:** reviewer F's findings and questions except F-M2 (`F.md`), E's Q1 (`E.md`), and from G (`G.md`) the open
row D-S3, G-S1, the words half of G-O3, G-O4 and G-O6. Read cold at the mock's head **6b861bbf**, which is the worktree's
HEAD and `origin/claude/1379-drawing-pane-mock`. Main was checked at **origin/main 94a59b69**. It holds 0009a1c4 (#1534)
and 09ad5958 (#1515); the mock holds neither (`git merge-base --is-ancestor`). The mock holds b4da88f1 (#1507).
Everything was read-only: no window was opened, nothing was posted or committed. The scripts and their outputs are in
`review/round2/ADV4/`.

**Counts after this pass: must 1, should 5 (one of them new), optional 8, questions 2 (not ranked).**
- No whole finding is killed. Six sub-claims are killed (listed below).
- Re-ranked: F-S2 from should to optional (merged with G-O4), and F-S4 from should to optional.

---

## Verdicts

| Id | Verdict | Evidence I checked | Fix I'd accept |
| --- | --- | --- | --- |
| **F-M1** (with **E-Q1**) | **Confirmed, must** (axis 5). E-Q1 is the same fault and is counted here. E's reasoning («at most 30 dots») is killed. | **The caption.** Log #47/#48 reads «Section D / 10H25, lapped: 40 bars». The same lines are the canvas's AccessibleDescription (`RebarXDrawingTab.MockO1A.cs@6b861bbf:340`).<br>**The rule.** The count is the zone row at the cut's mid (`MockO1A.cs:358`; `PileSections.cs@6b861bbf:71-87`). The bars are the primitives of the `bar.*` layers (359-369). The words are written at 370-376.<br>**The scene.** `SectionScene.cs@6b861bbf:80-83` draws every bar of a line that holds `cut.At`. `SectionScene.cs` and `PileSections.cs` are the same on origin/main; only the core changed (#1534).<br>**Windowless run.** `cut_d_counts.py` runs the project's own model (`tools/rebarx/pile_model.py`, copied at both commits into `ADV4/model/`); its output is `cut_d_counts.txt`. At 6b861bbf, a line that stops runs -1000→11500, cut into (-1000, 11000) and (9500, 11500). A line that continues runs -1000→18000, cut into (-1000, 11000) and (9500, 18000). At D (10,500 mm) **all 20 lines hold the cut, with 40 bars**.<br>**The picture.** `red_runs_cut_d.py` on `final4/…five-cuts-1100x640.png` (output in `red_runs_cut_d.txt`): the stopping lines' first bars end at 11.02 m (x 1408, 1459). Their second stock bars run 9.52–11.46 m (x 1412, 1455). The continuing lines lap from 9.52 to 11.02 m. Cut D's tick is at 10.49 m. Every line holds two bars there.<br>**Main after #1534** (`StoppingRunOn`, `PileScheduleBuilder.cs@origin/main:1078-1087, 1138`), same run:<br>• None, the default: D holds 10 lines and 20 bars, and the mock's caption «10H25, lapped: 20 bars» is true.<br>• OneLap: as at 6b861bbf, false.<br>• Typed 800 mm: 20 lines and 30 bars, captioned «10H25, lapped: 30 bars», false.<br>• Typed 1,200, 3,000 and 5,000 mm: D is false.<br>• Typed 5,000 mm: E holds 20 lines with one bar each, and its caption reads «10H25, lapped: 20 bars», which names a lap that does not exist.<br>**The answer to the brief:** the miscount is **the mock's caption rule alone**. Main's section scene draws what the core holds, and main writes no bar count under a section. | **Count what the section holds, per size:** the lines with a bar at the cut (the scene's `held` lines, or the core's lines at `cut.At`). Then add «, lapped: N bars» only where a held line has two or more bars.<br>• D at OneLap: «20H25, lapped: 40 bars».<br>• Typed 800: «20H25, lapped: 30 bars».<br>• E at 5,000: «20H25».<br>• D at None: «10H25, lapped: 20 bars», unchanged.<br>F's bullets 1 and 3 stand. Its example «10 stop at 10.00» is false: those bars end at 11.50. Any words about where bars stop must come from the core's line ends.<br>Merge origin/main into the mock. Retake five-cuts at None and at OneLap, plus one typed length that reaches a later cut (5,000 mm reaches E). Add a gallery check that each caption's count equals the held lines. |
| **F-S1** = **G-S1** | **Confirmed, should** (axes 6, 5). Counted once. | `MockO1A.cs` has no `Redraw` and no `HasSheet` (grep). Today's picker redraws when HasSheet changes (`RebarXDrawingTab.cs@6b861bbf:333-339`). `HeadingChanged` only retitles D2 (`RebarXContent.cs@6b861bbf:228-231`).<br>The split's `Enabled` is written only by `SlotLook.PutState` (66-75), from TopRow's DrawButtons. That runs on a page, panel, theme or DPI change, or after a press, never on a row move. The slot's state itself is live (`ButtonSlot.cs:139-149`).<br>Refill's Redraw (`RebarXContent.cs:447, 766`) runs before the posted follow (444, 762).<br>A press on a stale active split: `ButtonSlot.Press` returns false (211-214), then DrawButtons greys the split. Nothing runs and nothing is said.<br>Neither action has a `whyNot` (`RebarXDrawingTab.cs:123-126`), so the reason is «Not available yet» (`SlotLook.cs:79`, `WindowWords.cs:17`).<br>**This holds on main after #1515.** `TopRow.cs@origin/main:176` calls `SlotPress.Press`. For a place that does not ask first, that calls `slot.Press()` (`SlotPress.cs:40-45`), and `ButtonSlot.Press` is unchanged (211-219).<br>No wrong file is written: Run checks again (`RebarXDrawingTab.cs:510-515`).<br>Main's Export has no `whyNot` either (`RebarXDrawingTab.cs@origin/main:120-122`). O1 A makes the inactive state frequent, and makes it go stale. | F's three bullets:<br>1. Compare HasSheet before and after each FillO1A or ShowO1A, and call `_context?.Redraw()` when it changes, as `Choose` does.<br>2. Give both actions the whyNot drafted under «Words» below.<br>3. Add interim states P2 → «*» → P2, and a press on the stale split. |
| **F-S2** + **G-O4** | **F-S2 re-ranked to optional**, merged with **G-O4 (confirmed, optional)** as one recorded issue. | **(b)'s words are main's.** `Unread` («The table X could not be read (Busy).») is at `RebarXContent.cs@origin/main:586`, on the page since b1a7e48d (2026-12-20). The pane gets it through `NothingDrawn` (`RebarXContent.cs@6b861bbf:1105-1112`). That function came from 71f8cc4e («wip(1299c) … mock; not for merge») and is not on main. O1 A shows the same words in a third place; it does not make them worse.<br>**(a) is reached only on a bug.** The branch runs when ReadOf throws, which is logged at `RebarXDrawingTab.cs:246`, or when the host has no hasher (209-212). The host passes its hasher service (`RebarXModule.cs@6b861bbf:77, 88`). So in the product only a thrown exception reaches it.<br>#1464 covers `PileLeftOutReason` alone (its comment 7961471102). No issue covers the read words (`gh search issues`: «could not be read», «Busy WriteOutcome», «Unread», none). | File one issue, and fix the shared source once: the page's empty state, Cage's row (1299c) and the pane. Map each read outcome to words, and name Recognize again. For (a), say what the log says. Sentences are under «Words». |
| **F-S3** (and the words half of **G-O3**) | **Confirmed, should**, for the «*» row and for «no longer». The sub-claim «the fix is to choose P9» is **killed**. «Name both ways out» for a mark no type holds is an optional part of the same pass. G-O3's words half is the same as F-S3's third bullet (optional on its own: keep only). | `NoTypeWords` (`MockO1A.cs:297-299`) shows «This row has no pile type yet. Enter one in Type to draw it.» on Pile types' «*» row (log #41/#42; F's crop).<br>**A row with only a mark is not drawn:**<br>• a blank Diameter, Cage length or count blocks every role (`PileScheduleBuilder.cs@6b861bbf:236-258`, blocked at 257);<br>• a type with no longitudinal or spiral zone is a NoZones Error and is blocked (668-683);<br>• Drawable needs nothing blocked (`PileScenes.cs@6b861bbf:32-35`). So the pane shows «Not drawn: P5 (Error)». The log's analogue is rename #21/#22, «Not drawn: P4 (Error)».<br>**The P9 case.** The scenario renames P3 to P9 in Pile types (`RebarXScenarios.Mock1379.cs@6b861bbf:84-89`). P9 has no zones, and both renamed crops show «Not drawn: P9 (Error)». Choosing P9 draws nothing. Adding P3 back draws, because P3's zones remain. So today's sentence gives the fix that works here.<br>**«P3 is no longer in Pile types.»** (276; reached under keep only, 269-280) gives no next step (`copywriting.mdx@86c813ec:158-172`). | Words for each page and cause, under «Words» below: Pile types' new row (its row and its zones), Piles (its Type), a mark no type holds (both ways out), and «no longer» (add it back). |
| **F-S4** | **Re-ranked to optional.** | The claim is true:<br>• log #27/#28: C-01 is current and D2 reads «Pile type P3»;<br>• #39/#40: the new row is current and D2 reads «Pile type P2»;<br>• `ADV4/crop-4d-keep-right.png` (from `comp-final4/4d-piles-blank-vs-keep.png`): C-01 is current with its error marks, beside «Pile type P3».<br>**Why it is lower.** The heading is true about what is drawn. The behaviour is what the non-recommended option is, and the sheet states it (`sheet-v2.md:68` «keep: the type shown stays») and draws it beside blank. The recommended rule shows no such case. | On the stage-6 page's 4d row, add: «keep: the type shown stays, also beside a row with no type or with a type that is not drawn; nothing on the pane names the row it came from.» If the owner picks keep, record with the answer that D2, or a line under it, names that row. |
| **F-S5** | **Confirmed, should** (axis 10), with the PR states brought up to date. | `gh pr view`, about 19:00Z:<br>• **#1534 MERGED** 18:09:19Z as 0009a1c4;<br>• **#1515 MERGED** 18:47:51Z as 09ad5958;<br>• #1546 open, on main;<br>• #1519 open draft, on main;<br>• #1562 open, stacked on #1519 (base `claude/1377-value-looks`).<br>Both merges came after F's check and after the mock's last main merge. `sheet-v2.md` names none of the five, nor #1500 (grep: only #1507 at :1 and #1454/#1507 at :72).<br>**#1546** (`gh pr diff`): the callouts are added only inside `if (paperRatio.HasValue)`, and the screen keeps its zone texts and title («The window keeps its short zone texts»). **So it does not change the pane's working elevation.** It meets the mock only in text: both add a method right after `Turns` (#1546's `Halves`; the mock's `MockTurns`, 342-380).<br>**#1562** rewrites `CreatePageBody` (`MakeTables` → its own `MakeBody`, `AddRange` with a legend) and `Refill`. The mock's ParentChanged follow is there (`RebarXContent.cs@6b861bbf:344-361`), next to 1299c's `MakeBody(pageId)` (484-485, from dacea977, not on main).<br>**#1519** adds `LegendChanged()` in `TableView.Bind`, where the mock wraps Bind and raises the row (P2, #1432; #1432's title says it is shared with #1377). | Merge origin/main (94a59b69 or later) into the mock, and retake five-cuts (F-M1) and the interim. Add a collisions row to the sheet:<br>• #1534, merged: None is the default, so five-cuts is shown at None and at OneLap;<br>• #1515, merged: the press path is SlotPress, and F-S1's fix is unchanged;<br>• #1546, open: paper only, the pane is unchanged;<br>• #1519 and #1562, open and stacked: P2 #1432's Bind hook and the page-front follow land in an order recorded against them. |
| **D-S3** (G: not closed) | **Confirmed not closed, should.** | **(a) A false sentence.** `sheet-v2.md:72` says «#1454 and #1507 draw the band too». #1507 draws the true helix on screen at every zoom (`ElevationScene.cs@b3b3c55f:289-330`, `Turns`: `Helix.Of` polylines and no band). #1454 is an open issue, not a PR (`gh pr view 1454` finds no PR). Its own comment -7961467967 says main draws the true helix at fit since #1507.<br>**(b) No order is recorded.** #1379's comments that name #1454 (7948907845, 7959187937, 7961395556) say nothing about whether #1379's build or #1454 lands first.<br>**(c) The hook's drop is not recorded.** The sheet never names `MockDensity`. The hook is at `ElevationScene.cs@6b861bbf:289-297, 315, 342-380`; the gallery sets it at `RebarXScenarios.Mock1379.cs:126, 339` and `RebarXScenarios.cs:110`.<br>**On the rank.** The helix at fit is main's state today, and #1454 records it. What remains is a sheet that promises row 72 for a build that can land before #1454. | Rewrite :72: #1507 draws the true helix at every zoom, and the band is #1454's (open, drawing lane). Record the order: either the build follows #1454, or the stage-6 page says the pane draws the true helix at fit until #1454 lands. Record that the build copies neither `MockDensity` nor `MockTurns`. |
| **G-O6** | **Confirmed, optional.** | `MockO1A.cs:215` reads the choice, and 219 clears it. The words (237-249), left-out (254-266) and «no longer» (269-280) branches return before `Stack(Views(keepSheet))` at 283, so the next drawn type gets `Views(false)`. Main loses the choice only after a fill with nothing drawn (`RebarXDrawingTab.cs@origin/main:216-233, 243`). O1 A reaches it on any row move. | Keep the choice in a field that FillO1A does not clear. The switch sets it; 283 reads it. |
| **F-O1** | **Confirmed, optional.** | The caption reads «Ring H20@2000» (`MockO1A.cs:381`; log). On the same pane, the elevation's screen title reads «P1 · rings H20 @ 2.00 m» (`ElevationScene.cs@6b861bbf:605-610`; #1546 keeps it on screen). The spiral line «H12@200» has no name (379). The title is main's (#674); the caption is new. | Use one notation on the pane, and name both lines or neither. |
| **F-O2** | **Confirmed, optional** (axis 9). | The body is kept when the pane closes (`WindowView.cs@6b861bbf:249-252`) and disposed only when the window ends (358-359). Follow, Apply and FillO1A never check visibility (`MockO1A.cs:109-186, 199-289`). Say also notifies UI Automation while the pane is closed (183-195). Whether a screen reader speaks that is axis 3's to show, and it is not shown here. | F's fix: while `!_body.Visible`, keep the follow pending and apply it on VisibleChanged. No Say while the pane is hidden. |
| **F-O3** | **Confirmed, optional**, for axis 3 to rank. | Say's only caller is Apply (`MockO1A.cs:185`). A refill changes the body with no notification. Main's tab announces no refill either, so O1 A does not make this worse. | If axis 3 asks for it, Say after a refill that changes the heading or the words. |
| **F-O4** | **Confirmed, optional.** | `MockO1A.cs:90` («Elevation and sections · P1») and 443 («the view's name, then the type shown after a middle dot») are both stale. The heading is `HeadingWords + mark` (446, 75), which the log gives as «Pile type P1». | Correct both comments before the build copies them. |
| **F-Q1** | **Stays a question; not raised.** | Partial answer: the content and its tab exist once per window (`RebarXModule.cs@6b861bbf:146`, `Create(IShellContext)`), so a stuck flag cannot outlive its window. Inside a window, the body is disposed only at the window's end. Whether WinForms recreates the body's handle while a post is pending, and posts it again, is not shown. | A HandleDestroyed guard would be cheap hardening in the build. |
| **F-Q2** | **Stays a question; not raised.** | It needs a timed run at #1513's largest case. A window is not allowed here, so nothing was run. | Measure it in the build's cost check. |

---

## The surviving must and should items

**Must (1)**
1. **F-M1, with E-Q1:** Section D's caption takes its count from the zone row, not from the lines the section draws.
   - At the mock's head it reads «10H25, lapped: 40 bars» for 20 lines.
   - On main it stays false under OneLap and under typed lengths from 800 mm. At 5,000 mm it says «lapped» where no bar laps.
   - Count the held lines.

**Should (5)**
1. **F-S1 = G-S1:** in the interim, the Export split is not redrawn after a follow.
   - A press on a stale active split runs nothing and says nothing.
   - A stale inactive split blocks the type on show.
   - The reason reads «Not available yet».
2. **F-S3:** on Pile types' «*» row, the blank rule's words promise a drawing that a mark alone does not give. «P3 is no longer in Pile types.» gives no next step.
3. **F-S5:** the sheet names none of the five PRs.
   - #1534 and #1515 have merged since, and the mock holds neither.
   - Five-cuts shows the pre-#1534 default.
4. **D-S3:** `sheet-v2.md:72` wrongly says #1507 draws the band.
   - No order between #1379's build and #1454 is recorded.
   - The drop of `MockDensity` is not recorded.
5. **N1 (new):** in the interim, Export is off on a fresh window until the pane is first opened, and its reason reads «Not available yet». On main it exports the first drawn type there.

**Optional (8)**, each a recorded issue or a sheet line:
- F-S2 with G-O4;
- F-S4;
- the words half of G-O3 (carried in F-S3's pass);
- G-O6;
- F-O1, F-O2, F-O3 and F-O4.

---

## New, demonstrated

### N1 · axes 6 and 5 · should: the interim's Export is off on a fresh window until the pane is first opened

**What happens.** The window opens with its side pane closed. Until the pane opens once, the Export split on Pile
types, Piles and Cage is drawn inactive. Its tooltip and accessible description say «Not available yet». On main, the
same split is active there and exports the first drawn type.

**The code path at 6b861bbf, line by line:**
1. **The pane starts closed.** `WidthShare.cs:37` leaves `_sidePaneOpen` false; only `OpenSidePane` (201-206) sets it.
2. **The pane opens only through `WindowView.OpenTab`** (243-258). OpenTab is reached from three places:
   - D1.5's toggle (374-379);
   - a menu item (509);
   - `ShellHost.ShowTab` (312-319), which RebarX calls only after Calculate writes (`RebarXContent.cs:512`).
   A page's `OpensWithTab` only chooses which tab D1.5 opens (`WindowView.cs:377, 417`).
3. **The Drawing tab's body, and with it `_elevation`, is made only there.** The path is CreateTabBody, then CreateBody
   (`RebarXDrawingTab.cs:146-154`), then FillO1A (`MockO1A.cs:284`).
4. **Until then, Export has nothing to write.** ChosenMark's O1 A branch returns null (`RebarXDrawingTab.cs:475`), and
   HasSheet is false (466).
5. **The interim shows the split on the input pages anyway** (`RebarXContent.cs:1221-1224`). TopRow draws it inactive
   when the page shows. The reason falls back to «Not available yet» (`SlotLook.cs:79`).
6. **Main is active here.** ChosenMark falls back to the first drawn type before the tab is made
   (`RebarXDrawingTab.cs@origin/main:413-419`).

**Why it counts.** The mock's own comment chooses «a pane that shows none … the split is off» (473-474). A pane never
opened falls under that rule, but the sheet does not say so: `sheet-v2.md:84` says only «Export writes the type shown».
Item 3 of the ruling says the path never breaks.

**The rank.** It is a should, not a must:
- no wrong file is written;
- one press on D1.5, or a Calculate, restores the split;
- but a capability main has is hidden behind a false reason, in the interim that ships until #1415.

**The fix.** It shares the whyNot with F-S1. Then one of two:
- **Export writes the current row's type** until the pane has a body. This needs the follow's raw mark kept, as F-M2's
  fix keeps it.
- **Export stays off,** with the reason «The Drawing pane draws no pile type to export», and the sheet records that.

Either way, add a fresh-window interim state to the gallery.

---

## Words proposed

Each sentence follows `copywriting.mdx@86c813ec`:
- an error says what went wrong, then how to fix it (64-73), specifically (75-80), and without blame (82-87);
- an empty state says what is missing, then how to add it, and includes the action (156-172);
- a tooltip says why, in one sentence at most (110-124).

Each uses only what the product knows:
- the page in front;
- the row: the «*» row, a blank Type, or a mark Pile types does not hold;
- the read's outcome;
- that a type needs its row's values (`PileScheduleBuilder.cs:236-258`) and its longitudinal and spiral zones (668-683);
- that the zones are on Cage (`RebarXContent.cs@6b861bbf:122-127`).

| Where | Today | Proposed |
| --- | --- | --- |
| Pile types, «*» row (F-S3) | «This row has no pile type yet. Enter one in Type to draw it.» | «No pile type in this row yet. Fill in the row and add its zones on Cage to draw it.» |
| Piles, blank Type (F-S3) | same as above | «This pile has no type yet. Enter one in Type to draw it.» |
| Piles, a mark Pile types does not hold, under blank (F-S3) | «Pile types has no type P3. Add it there to draw it.» | «Pile types has no type P3. Add it there, or enter another type in this pile's Type.» |
| A shown type gone after an edit, under keep (F-S3, G-O3) | «P3 is no longer in Pile types.» | «P3 is no longer in Pile types. Add it back there to draw it again.» |
| Export's reason, both actions (F-S1, N1) | «Not available yet» | «The Drawing pane draws no pile type to export» |
| A read Excel refused as Busy: page, Cage's row and pane (F-S2, G-O4) | «The table RebarX_SpiralZones could not be read (Busy).» and, in the pane, «Not drawn: the table RebarX_SpiralZones could not be read (Busy)» | «Spiral zones could not be read while Excel was busy. Choose Recognize again.» (Busy means Excel refused the call: a cell being edited, a calculation, or a modal dialog, `TableStore.cs@origin/main:56-60`. The table is named in words, as the window names tables, `RebarXTables.Words`.) |
| A read that failed otherwise (F-S2, G-O4) | «… could not be read (Failed).» | «Spiral zones could not be read. Choose Recognize again.» |
| ReadOf threw (F-S2 (a)) | «Not drawn: RebarX could not read which pile types it draws» | «RebarX could not draw the pile types. The log has the cause.» It matches the log line (`RebarXDrawingTab.cs:246`), and becomes a link once #1169 gives it a path. |
| Section caption (F-M1) | «10H25, lapped: 40 bars» | «20H25, lapped: 40 bars»: the lines held, then the bars, and «lapped» only where a held line has two or more. |
| The 4d row on the stage-6 page (F-S4) | «keep: the type shown stays» | «keep: the type shown stays, also beside a row with no type or with a type that is not drawn; nothing on the pane names the row it came from.» |

---

## Killed, with the reason

**F-M1's sub-claims**
1. **«"lapped" names bars that stop, not bars that lap».** At 6b861bbf's cut D every one of the 20 lines laps: a stock
   lap, 9.50–11.00 m, with the stopping lines' second bar running to 11.50 (model and picture above). The claim is true
   only of main's typed 5,000 mm at E, which F did not show.
2. **«the stopped bars' lines … end at y=610, which is 11.0 m».** This is an artifact of `measure_cut_d.py`, which keeps
   only columns with more than 150 red rows. The stopping lines' second stock bars run 9.52–11.46 m at x 1412 and 1455
   (`red_runs_cut_d.txt`).
3. **The example «10 stop at 10.00».** At 6b861bbf, and under OneLap, those bars end at 11.50. Under None they are not
   at the cut at all.

**E-Q1's reasoning**
4. **«Ten bars lapped with the twenty above give at most 30 dots».** The 40 dots are right: 20 lines with two bars each.
   The 10 is what is wrong.

**F-S3's sub-claim**
5. **«There the fix is to choose P9».** P9 has no zones («Not drawn: P9 (Error)» in both renamed crops). Adding P3 back
   draws, because P3's zones remain.

**F-S5's status**
6. **#1534 and #1515 «open».** Both merged since: #1534 at 18:09:19Z, #1515 at 18:47:51Z. The collision stands as
   «the mock is not retaken on main».

---

## Files (all in `review/round2/ADV4/`)

**Scripts and their output**
- `cut_d_counts.py`, with output in `cut_d_counts.txt`, using `model/pile_model_6b861bbf.py` and
  `model/pile_model_main.py`: the windowless run for F-M1.
- `red_runs_cut_d.py`, with output in `red_runs_cut_d.txt`: the picture measurement for F-M1.
- `log_fields.py`, with output in `log_fields.txt`, and `dump_states.py`: the gallery log's fields for each state.

**Pictures**
- `crop-4d-keep-right.png`: the crop for F-S4.

**Read-only copies**
- `pr1519.diff`, `pr1546.diff` and `pr1562.diff`: from `gh pr diff`.
- `*-6b861bbf.cs` and `PileScheduleBuilder-main.cs`: the files read, at those commits.
