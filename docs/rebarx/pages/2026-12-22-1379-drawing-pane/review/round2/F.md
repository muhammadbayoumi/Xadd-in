# Reviewer F, round 2: #1379 stage 5 (axes 5, 6, 7, 9, 10, 11)

Mock: branch `claude/1379-drawing-pane-mock` at **6b861bbf** (never merges). Line numbers are at 6b861bbf unless another
commit is named. Copies I read from: `review/round2/F/MockO1A-6b861bbf.cs`, `DrawingTab-6b861bbf.cs`,
`Content-6b861bbf.cs`, `Scen-6b861bbf.cs` (all `git show 6b861bbf:<path>`).
Pictures: `scratchpad/final4/`, `scratchpad/comp-final4/`, and my pane crops in `review/round2/F/panes/`.
Log: `tmp-final4/mbix-1379-o1a.jsonl`, dumped by `review/round2/F/dump_log.py` to `log-dump.txt` (`#N` = record
number there), and paired by `review/round2/F/pair_heading.py`. Supabase at the pin: `copywriting.mdx@86c813ec`.
I ran no window and no gallery.

**Counts: must fix 2, should fix 5, optional 4, questions 2.**

---

## Must fix

### F-M1 · axis 5 (honesty) · must fix: Section D's caption counts the zone's 10 bars while the section draws 20 bar positions

**Claim.** In `o1a-five-cuts`, Section D's caption reads «10H25, lapped: 40 bars». The 10 is the zone row that holds the
cut's mid. The 40 is every bar dot the section scene draws. At that cut the section draws the 10 bars that continue and
also the 10 that stop at 10.00 m, because a stopped line runs on a lap past its zone. So «10H25» is false for what is
drawn, and «lapped» names bars that stop, not bars that lap. The same text is the section's accessible description
(MockO1A.cs:340), so a screen reader hears it too.

**Evidence.**
- Log #47 (1650×960) and #48: `caption: 'Section D / 10H25, lapped: 40 bars / H12@200 / Ring H20@2000'`.
- How the count is made: MockO1A.cs:358 takes `section.Cut.Longitudinal.Count`. `Longitudinal` is the zone row at the
  range's mid (PileSections.cs:74-76).
- How the dots are made: MockO1A.cs:360-369 add up the primitives of the `bar.*` layers. MockO1A.cs:371-376 then write
  «, lapped: N bars».
- The section's own rule allows at most three bars per line: «a bar line has two bars there, or three where a stock lap
  overlaps a size-change lap» (SectionScene.cs:31-32). The mock's own comment rests on the same rule (MockO1A.cs:350).
  - 40 dots over 10 lines would be four per line.
  - So at least 14 lines (40/3) hold the cut, not 10.
- The core ends a stopped line a lap past its zone's end: `EndRun(..., Math.Min(cage, end + LapLength(...)))`
  (PileScheduleBuilder.cs:1117).
- Measured on `final4/RebarX-clay-light-o1a-five-cuts-1100x640.png` by `review/round2/F/measure_cut_d.py`:
  - the scale runs from 0.00 at y≈315 to 18.00 at y≈797, so 26.78 px/m;
  - the stopped bars' lines at x 1408 and 1459 end at y=610, which is 11.0 m;
  - cut D's tick is at y≈596, which is 10.49 m;
  - the lap band runs from y 570 to 608, which is 9.5 to 10.9 m.

  The cut therefore falls inside the run-on.
- The same rule gives a true caption elsewhere: P2's Section B «8H20, lapped: 16 bars» is 8 lines with two bars each.
  The caption is at log-dump.txt lines 40 and 52 (types-p2); `dots: 16` is at lines 178 and 190 (section-fails, #15 and
  #16).
- Collision: open PR #1534 (issue #1500) makes the run-on a Settings choice:
  - None is the default;
  - OneLap is today's behaviour;
  - a typed length can go up to 5,000 mm (`StoppingRunOn` and `MaxBarsPastZoneChange = 5000` in its
    PileScheduleBuilder hunk).

  Under None this sample's cut D may stop showing the fault. Under OneLap or a typed length it stays, and a long run-on
  can cross more than one cut.

**Fix.**
- Build the caption from the lines the section draws (SectionScene's held lines), not from the zone row.
- Name the bars that stop separately from the bars that lap. For example, «20H25 at the cut, 10 stop at 10.00»; the
  wording is for the stage-6 page.
- Say «lapped» only for lines that hold two or three bars.
- Retake five-cuts D after #1534 lands, both at None and at OneLap.

### F-M2 · axis 5 (honesty) · must fix: when the pane first opens, it drops the current row's type

**Claim.** The pane decides whether a row's type is known by checking the drawings of its last fill. A follow that
arrives before the pane's body exists has no fill to check, so every mark looks unknown.
- **Under keep** (the code's default), the follow is dropped. The pane then shows the first drawn type, whatever the row
  holds.
- **Under blank** (the recommended rule), the follow is stored as "no such type". The pane's first view then says «Pile
  types has no type P2. Add it there to draw it.» for a P2 row, though P2 is in Pile types.

The normal path hits this:
1. The window opens on a page.
2. The user moves to a P2 row.
3. The user opens the pane (D1.5).

The pane then shows a false message under blank, or a false heading «Pile type P1» under keep.

**Evidence.**
- **How the follow arrives.** A page that opens with the tab sends its current row when it comes to the front
  (RebarXContent.cs:356-361), and on each change of selection (1191-1195).
- **What Follow does without a body.** If there is no body yet, Follow calls Apply at once (MockO1A.cs:119-123).
- **Why every mark looks unknown.** `Known` reads `_drawings` (MockO1A.cs:162-163). Only FillO1A sets `_drawings`
  (MockO1A.cs:226, 247, 251). So before the first fill, `Known` is false for every mark.
  - Under keep, Follow returns at 114 and nothing is stored.
  - Under blank, Apply stores `_followed = null; _followedBlank = true; _followedRaw = mark` (170-174), then returns at
    183.
- **When the body is made.** The window makes a tab's body only at the first OpenTab (WindowView.cs:243-253). OpenTab is
  called from D1.5's toggle (378) and from a menu item (509). The path is CreateTabBody (RebarXContent.cs:397-398), then
  CreateBody (RebarXDrawingTab.cs:146-154), then FillO1A.
  - Under blank, FillO1A takes the path at 237-244: it shows `NoTypeWords(mark)`, and the heading reads «Drawing».
  - Under keep, `mark` is null, so line 281 falls back to `chosen ?? drawings.Types[0]`.
- **The log shows the drop.** In all 12 O1 A states with no row move, the pane field reads `followed=` (empty), with
  `shown=` set to the first type, while the trace holds the row's mark:
  - types-p1 in five packs;
  - band-as-chosen, cells-three, keyboard, five-cuts, expand, zoom and long-mark.

  For example, #47 reads `pane: 'followed= shown=P1 blank=False ... trace=P1'`. P1 shows only because it is the first
  type and the row happens to be P1 (`pair_heading.py`).
- **The gallery never captures the blank case.**
  - Its setup is `Pick(form, page); OpenDrawing(form);` (RebarXScenarios.Mock1379.cs:177-178), so the page's follow
    always comes before the body exists.
  - Every blank state moves a row before its capture (153), and that move hides the false message.

**Fix.**
- When there is no body or no fill yet, keep the raw mark and decide known or blank in FillO1A, against the drawings it
  reads.
- Do not compute drawings at Follow time while the tab is shut. 1299c's rule is that a change made while the tab is shut
  costs no drawing (RebarXDrawingTab.cs:157-162).
- Add gallery states that open the pane after the page with no row move: under both rules, and on a row whose type is
  not the first.

---

## Should fix

### F-S1 · axes 6 and 5 · should fix: in the interim, the Export split does not follow the pane, and says «Not available yet»

**Claim.** The interim is the build before #1415. Item 3 of the ruling makes it the shipping state until Output ›
Drawing lands. In the interim, Export writes the type the pane shows (`ChosenMark`, RebarXDrawingTab.cs:469-477, the
O1 A branch at 475). A follow changes that type, but nothing redraws the split:
- **From a drawn type to a blank row or a left-out type**, the split stays drawn active. A press runs nothing and then
  greys the split, a silent failure.
- **From a blank row to a drawn type**, the split stays disabled until something else redraws the window, so the type on
  show cannot be exported.
- **While inactive**, its tooltip and accessible description say «Not available yet». That cause is false here: the
  feature exists, and the pane just shows no type.

**Evidence.**
- **The picker redraws; O1 A does not.** Today's picker redraws when HasSheet changes (`Choose`,
  RebarXDrawingTab.cs:336-338). RebarXDrawingTab.MockO1A.cs has no Redraw and no HasSheet anywhere (grep); Apply is
  165-186.
- **When the window draws the split's state.** Only in TopRow's DrawButtons (TopRow.cs:370-400; DrawExport 416-433),
  which runs on a Redraw or a press (TopRow.cs:164, 176). SlotLook.PutState sets `Enabled` (SlotLook.cs:70).
- **What can trigger a redraw.** The selection channel only raises `Changed` (PageSelection.cs:150-183). The content's
  listener only calls Follow. Its Redraw calls (RebarXContent.cs:223, 447, 507, 766, 820) are none of them on a row
  move. On a model change, `FollowFront` at 444 and 762 posts the follow, and the Redraw that comes next (447, 766) runs
  before the follow is applied.
- **A press on a stale split.** TopRow.cs:176 calls ButtonSlot.Press, which returns false when the slot is not active
  (ButtonSlot.cs:211-214). DrawButtons then greys the split.
- **Where the reason words come from.** Neither action gives a `whyNot` (RebarXDrawingTab.cs:123-125). The reason
  therefore falls back to `WindowWords.NotDecided`, «Not available yet» (SlotLook.cs:79, WindowWords.cs:17).
- **Not captured.** The interim has a single state, `interim-types-p2` (log #11, #12), with no follow after it.
- **Collision.** #1515 rewrites this press and state path: a new SlotPress.cs, plus changes to ButtonAction, ButtonSlot,
  SlotLook and TopRow.

**Fix.**
- Wherever the shown type changes, compare HasSheet before and after and call `_context?.Redraw()`, as `Choose` does.
- Give both actions a `whyNot` that names the real cause (that the pane shows no drawn type), drafted under the guide.
- Add an interim state that follows from P2 to the «*» row and back.

### F-S2 · axes 5 and 7 · should fix: the "nothing drawn" message claims a read failure, and the refused message gives no next step

**Claim.**
- **(a) A false cause.** When no table was refused and there are still no drawings, the pane says «Not drawn: RebarX
  could not read which pile types it draws». That branch is reached when ReadOf throws while scheduling or drawing, or
  when the host gives no hasher. In the throw case the read succeeded and the log says "could not draw", so the stated
  cause is false.
- **(b) No next step.** The refused state reads «Not drawn: the table RebarX_SpiralZones could not be read (Busy)».
  - It shows the Excel table's raw name and the enum's name «(Busy)».
  - It has no period.
  - It gives no way out, though one exists: Recognize again, in ⋯ More.

**Evidence.**
- **Where the words come from.** RebarXContent.cs:1105-1112 is 1299c's `NothingDrawn`, which the mock wires to the pane
  through `MockNothingDrawn`.
  - The words in (a) are at 1109.
  - `TrimEnd('.')` at 1110 removes the period.
  - Unread is at 612-615.
- **What happens when ReadOf throws.** RebarXDrawingTab.cs:239-247 logs «RebarX could not draw the pile types (X).» and
  leaves the drawings null. MockO1A.cs:242 then takes the `MockNothingDrawn` words.
- **The picture.** `review/round2/F/panes/pane-clay-light-o1a-refused.png`, cropped from final4's 1100×640 capture, shows
  the message centred in the body. Log #13 and #14 give the heading «Drawing».
- **The command exists.** «Recognize again» is RebarXContent.cs:90-91.
- **What the guide asks.** Say what went wrong, then how to fix it (copywriting.mdx:64-73), and be specific (75-80).
- **Not filed.** #1464 covers only the enum names of the left-out reasons; no open issue covers these two messages.

**Fix.**
- For (a), say only what is known: RebarX couldn't draw the pile types. Point to the log once #1169 gives the link a
  path.
- For (b), name the table in the user's words and say what to do: finish editing in Excel, then Recognize again. End
  with a period.
- 1299c's row uses the same words, so change them once for both.

### F-S3 · axis 7 (with 5) · should fix: the blank rule's messages promise a drawing that a mark alone does not give, and name one fix where there are two

**Claim.**
- **The «*» row.** On Pile types' «*» row the pane says «This row has no pile type yet. Enter one in Type to draw it.»
  - A type that has only its mark is not drawn. The rename state shows «Not drawn: P4 (Error)» for a row with a mark and
    no zones, and a blank count is refused (PileScheduleBuilder.cs:236-258).
  - On Pile types, the row is itself a pile type; it does not "have" one.
- **A mark no type holds.** «Pile types has no type P3. Add it there to draw it.» names one cause and one fix.
  `piles-type-renamed-blank` shows these same words after P3 was renamed to P9 in Pile types. There the fix is to choose
  P9 in the row's Type, not to add P3.
- **Under keep.** «P3 is no longer in Pile types.» says what went wrong but not what to do.

**Evidence.**
- Code: MockO1A.cs:297-299 (`NoTypeWords`) and 276 («no longer»).
- Log states:
  - `types-star-blank`, #41 and #42: current `(new row)`, heading «Drawing», `blank=True`;
  - `rename`, #21 and #22: «Not drawn: P4 (Error)»;
  - `piles-type-renamed-blank`, #33 and #34: «Pile types has no type P3. Add it there to draw it.»;
  - `piles-type-renamed-keep`, #31 and #32: «Not drawn: P9 (Error)» above «P3 is no longer in Pile types.» (my crop
    `panes/pane-clay-light-o1a-piles-type-renamed-keep.png`).
- What the guide asks of empty states: explain what is missing, then how to add it, and include the action
  (copywriting.mdx:156-172).

**Fix.** Write the message per page and per cause, drafted under the guide:
- **On Pile types' new row:** that a pile type needs its mark and its zones to be drawn.
- **On Piles:** that the row has no type, and to choose one in Type.
- **For a mark no type holds:** both ways out, choosing a type that Pile types holds or adding P3 there.
- **For «no longer»:** where to go next.

### F-S4 · axis 5 · should fix: under keep, the pane names a type that is not the current row's, and nothing says so

**Claim.** Under keep, moving to a row with no type keeps the previous type on show. The same happens on a row whose mark
no type holds, and on the «*» row. D2 then says «Pile type P3» beside a current row C-01 that has no type. The 4d choice
is the owner's, but the page that asks him must say that keep shows another row's type with no sign of it. If keep is
chosen, it must carry a sign. F-M2 adds a second case: at first open, keep shows the first type whatever the row.

**Evidence.**
- `piles-notype-keep`, log #27 and #28: currentAfter `C-01`, heading «Pile type P3», `followed=P3`.
- `types-star-keep`: current `(new row)`, heading «Pile type P2» (`pair_heading.py`).
- `comp-final4/4d-piles-blank-vs-keep.png` (3560×2032), right-hand pair at 1100×640:
  - grid row C-01 is current at about x 2315-3000, y 490-530;
  - D2 shows «Pile type P3» at about x 3015-3150, y 260-320;
  - nothing in the body names B-02 or says that C-01 has no type.

**Fix.** On the 4d page, put this sentence beside the two pictures. If keep is chosen, name the row the drawing comes
from, either in D2 or under it, in words to be drafted.

### F-S5 · axis 10 · should fix: five open PRs touch the mock's files or decision, and the sheet names none of them

**Evidence** (`gh pr list --state open` and `gh pr diff`, read-only, 2026-12-22 about 18:05Z):

| PR | Branch | What it changes | Where it meets #1379 |
| --- | --- | --- | --- |
| #1534 (issue #1500) | `claude/1500-zone-end` | Stopped bars end at their zone by default; the run-on becomes a Settings choice | The five-cuts pictures, F-M1, and the elevation's lap bands all depend on it |
| #1546 | `claude/1328-b3-levels-labels` | ElevationScene.cs +262/-28 and BarLabels.cs: the elevation's call-outs | The mock changes the same file (`MockDensity`, and `Helix.BackShare` in the 6b861bbf merge). Not checked here: whether its call-outs reach the pane's working elevation |
| #1562 | `claude/1377-rebarx-looks` | RebarXContent.cs: `CreatePageBody` (`MakeTables` → `MakeBody`, `AddRange`, a legend docked first), `Refill` and `View` | The mock hooks `ParentChanged` (356-361) and `PublishRow` there, and `IsFront` reads the container's parent |
| #1519 (draft) | `claude/1377-value-looks` | TableView.cs +111/-2, including a hunk in `Bind` | The mock wraps `Bind` there and raises the current row (P2, #1432) |
| #1515 | `claude/994-alert-card` | TopRow, WindowView, ButtonAction, ButtonSlot, SlotLook, and a new SlotPress | The Export split's state and press path (F-S1) |

`sheet-v2.md` (128 lines) mentions none of #1534, #1546, #1562, #1519, #1515 or #1500.

**Fix.** Add a collisions row to the sheet that says:
- in which order #1379's build and P1, P2 and P3 land against #1519 and #1562;
- that five-cuts is retaken after #1534;
- whether #1546 changes the pane's elevation.

---

## Optional

### F-O1 · axis 7 · optional: one ring is written two ways on one pane, and the spiral has no name

- The section caption says «Ring H20@2000» (MockO1A.cs:381), with the spacing in mm.
- The elevation's title, on the same pane, says «P1 · rings H20 @ 2.00 m» (ElevationScene's title, #674). It is visible
  in `panes/pane-clay-light-o1a-cleared-blank.png`; the interim crop shows «P2 · rings H16 @ 2.00 m».
- The spiral line «H12@100» carries no name, while the ring line carries «Ring».

**Fix.** Use one notation on the pane, and name the spiral, or name neither.

### F-O2 · axis 9 · optional: the pane keeps working while it is closed

- The window keeps a tab's body after the pane closes (WindowView.cs:249-252) and disposes it only when the window ends
  (359).
- Follow and Apply never check whether the body is visible (MockO1A.cs:109-186). So with the pane closed:
  - every row move runs FillO1A: ShowO1A sets the scenes, and makes the section canvases again when their count differs;
  - every model change makes all the canvases again (the slow path, 216-226).
- Today, only model changes did this work; doing it on row moves is new.

**Fix.** While `!_body.Visible`, keep the follow pending and apply it on VisibleChanged.

### F-O3 · axis 3 (noted from axis 5) · optional: changes that do not come from a follow are not announced

`Say` runs only in Apply (MockO1A.cs:185). A model change can turn the pane into «P3 is no longer in Pile types.» or
«Not drawn: P3 (Error)» through Refill, and no notification is raised. Axis 3 should rank this.

### F-O4 · axis 7 · optional: two stale comments

MockO1A.cs:90 says D2's heading is «Elevation and sections · P1». MockO1A.cs:443 says it is "the view's name, then the
type shown after a middle dot". The heading is actually built at 446 as `HeadingWords + mark`, which gives «Pile type
P1» (75). These are mock-only, but fix them before the build copies them.

---

## Questions (not findings: not demonstrated)

- **Q1 · axes 9 and 6.** `_followPosted` is cleared only inside the posted delegate (MockO1A.cs:124-129). If the body's
  handle were destroyed while a post is pending, the delegate would not run, and every later Follow would return at 118.
  Can the pane body's handle be destroyed and made again while the window lives, for example on handle recreation or
  reparenting? A guard that clears the flag on HandleDestroyed would close it.
- **Q2 · axis 9.** What is the longest task on Excel's UI thread at the largest real list?
  - **A follow** never reads again (the reads are cached by reference, RebarXDrawingTab.cs:234) and never builds scenes
    again. Its work is:
    - setting one type's scenes (the fast path, 204-214);
    - making up to C+1 canvases where the section count changes;
    - one `MeasureText` per caption per layout pass, at most two passes (LayOnce).
  - **A model change** costs what it costs today, then one follow on top:
    - ReadOf builds the schedule and every type's drawings, O(P + T·(Z + C)) scenes;
    - the slow path makes 1 + C canvases;
    - FollowFront applies one follow.
  - **New terms from O1 A** are MarkOf's row scan, O(rows) per row move, and PublishCageType's scan of the types.
  - The time at the largest workbook (#1513's biggest case) needs a measurement, and I ran nothing.

---

## Checked and holding

1. **The heading matches what is on show.** Across all 40 logged states (`pair_heading.py`), D2 reads «Pile type X»
   whenever a drawn or left-out type X is on show, and «Drawing» whenever none is: refused, piles-notype-blank, both
   piles-type-renamed states, and types-star-blank. The «Pile type X» headings are true to what is on show; F-M2 and
   F-S4 are about which type is chosen, not about the heading.
2. **P2's Section B caption is true.** «8H20, lapped: 16 bars» matches 16 dots (log-dump.txt lines 178 and 190), with
   the cut at 11.0 m inside the lap band.
3. **«P3 is no longer in Pile types.» is true wherever it is reached.** It shows only when the followed mark is in
   neither Types nor LeftOut (MockO1A.cs:269-276). The one exception is a mark over 32,759 characters, which the core
   schedules under no type (V-05, Inputs.cs:329); that is not a real case.
4. **Export is off when no type is on show.** `ChosenMark` returns null once the elevation is gone
   (RebarXDrawingTab.cs:475). HasSheet is then false, and Run returns at once (510-515). The stale drawn state is F-S1.
5. **The interim order follows the ruling.** The ruling (#1379 -7944715267, items 1 and 3) says Export and Sheet 2 stay
   in the build until #1415's PR moves them. The sheet says the same (sheet-v2.md:19, 84, 122). The input pages lose
   Export only when MockInterim is false (RebarXContent.cs:1223).
6. **No polling, no requests, no backend change, no release.** No added line in the mock's diff (b3b3c55f..6b861bbf,
   without the gallery and tests) matches Timer, HttpClient, WebRequest, Task.Run, Thread, ThreadPool or Poll. The build
   needs only P1 #1431, P2 #1432 and P3 #1503.
7. **Excel's thread (rules 1 and 9).**
   - ModelChanged is raised on the host's thread (EditService.cs:15, 1039), so Refill and FollowFront run there.
   - Follow's BeginInvoke posts to that same thread to merge a burst of follows into one (MockO1A.cs:117-129). It does
     not marshal an event from another thread, so rule 1's double post does not arise.
   - No Excel write is added. A whole-tree grep finds nothing that sends `SelectionSource.Excel`, and no listener of
     page selections other than RebarXContent.cs:1191.
8. **Native-first.** The mock adds Labels (Words at 292-293, the left-out lists, the captions), Panels, and the existing
   DrawingCanvas (#149). D2's title stays a ToolStrip item with its tooltip and AccessibleName (SidePaneParts.FitTitle).
   No new self-drawn control.
9. **Counts at 0, 1 and many.**
   - «lapped: N bars» appears only where dots > count ≥ 1, so N is always at least 2 (MockO1A.cs:371-376).
   - The left-out list appears only for one or more types (241, 275, 287).
   - The D2 heading holds no count.
10. **Already filed, so not raised again.**
    - The «Not drawn: X (Error)» enum words: #1464.
    - «Open the Log Viewer» has no host path: #1169, open. A whole-tree search finds only tests subscribing to
      `DrawingCanvas.OpenLog` (DrawingCanvasAccessibilityTests.cs:91, DrawingCanvasTests.cs:595), and the sheet says the
      link opens nothing yet.
    - The pane's GDI+ font: #1551.
11. **A follow costs no read.** Reads are cached by reference (RebarXDrawingTab.cs:234). Canvases made after the open,
    from the log's `canvasesMadeAfterOpen`:

    | State | Canvases |
    | --- | --- |
    | types-p2 | 2 |
    | rename | 2 |
    | piles-notype-blank | 2 |
    | piles-type-renamed-blank | 2 |
    | cage-switch | 4 |
    | cleared-keep | 6 |
    | cleared-blank | 7 |
    | page-return | 8 |
    | hidden-rebind | 11 |
