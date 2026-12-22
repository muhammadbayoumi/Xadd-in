# #1379 stage 5, round 2: adversary 3 (axes 1–4 and 8)

**What I ruled**
- Every finding in `E.md` except Q1, which belongs to the other adversary.
- From `G.md`:
  - the rows it found not closed: A-MUST-2, A-SHOULD-1, A-SHOULD-3, A-SHOULD-5 and B-MUST-2;
  - its optionals G-O1, G-O2 and G-O5, and G-O3 as E-S1's overlap.
- Overlaps, each ruled once:
  - E-M1 = F-M2;
  - E-S7 = G-O1;
  - E-S3 = B-MUST-2 (b);
  - E-S1 = G-O3.

**Commits**
- The mock at **6b861bbf**.
- Main at **e87a8009**, the reviewers' base. `origin/main` is now at **09ad5958**. Since b3b3c55f it changed only `WindowTheme.cs` among the drawing UI files (+14 lines, a `Pack` property). No ruling below depends on it.
- Supabase at **86c813ec**.

**What I left untouched.** Nothing in the worktree was changed, and nothing was posted.

**Scripts and copies** are in `review/round2/ADV3/`:
- `log_table.py` and `.txt`: the pane's state in each picture, from the gallery's log;
- `keyboard_check.py` and `.txt`;
- `band_edge.py` and `.txt`;
- `today_dark.py` and `.txt`;
- `title_width.py` and `.txt`;
- `title_clip.py` and `.txt`;
- `title_overlap.py`, with its `.txt`, `title_p1.png` and `title_overlap.png`;
- `cleared_pair.py` and `.txt`;
- `wcag.py`, the luminance library;
- the code copies at 6b861bbf, named `*-6b.cs`.

---

## Summary, one row per finding

| Id | Verdict | Rank after |
|---|---|---|
| E-M1 = F-M2 | confirmed | **must** |
| E-M2 | re-ranked: must → should, merged with A-MUST-2's rest | **should** |
| E-M3 | confirmed; its fix corrected | **must** |
| E-S1 = G-O3 | confirmed; G-O3 raised from optional | **should** |
| E-S2 (+ A-SHOULD-1) | confirmed | **should** |
| E-S3 | merged into B-MUST-2 (b) | **should** |
| E-S4 | confirmed and narrowed: one claim killed, two parts to optional | **should** |
| E-S5 | re-ranked: should → optional; one item killed | optional |
| E-S6 | re-ranked: should → optional | optional |
| E-S7 = G-O1 | re-ranked: should → optional; one claim killed | optional |
| E-S8 | re-ranked: should → optional (main's, on record); one claim is not an issue | optional |
| E-O1 | confirmed | optional |
| E-O2 | confirmed, one more line added | optional |
| E-O3 | confirmed | optional |
| E-O4 | confirmed | optional |
| E Q2 | answered by trace; moot under E-M1's fix | no rank |
| A-MUST-2 (→ should) | confirmed not closed, in part; with E-M2 | **should** |
| A-SHOULD-1 | confirmed not closed; merged into E-S2 | **should** |
| A-SHOULD-3 | confirmed not closed, in part | **should** |
| A-SHOULD-5 | confirmed not closed | **should** |
| B-MUST-2 (+ E-S3) | rest re-ranked: must → should | **should** |
| G-O2 | confirmed | optional |
| G-O5 | confirmed | optional |

---

## Rulings

### E-M1 = F-M2. At the first open, keep shows the first type and blank shows false words
**Confirmed: must.**

**The code path at 6b861bbf**
1. **The pane starts shut.** `OpenPage` opens no tab (`WindowView.cs:547-567`). The gallery's own comment says such a page «leaves the pane closed» (`RebarXScenarios.cs:359-360`).
2. **The page's row comes before any body.** The row is sent at `ParentChanged` (`RebarXContent.cs:357-361`), while the tab has no body yet.
3. **Under keep**, `Follow` returns at `MockO1A.cs:114`. `Known` (`:162-163`) needs `_drawings`, which stays null until FillO1A sets it (`:247`, `:251`).
4. **Under blank**, `Follow` applies the mark at once (`:119-122`). `Apply` stores the blank (`:172-174`), then returns at `:183` because there is no body.
5. **At the first `OpenTab`** (`WindowView.cs:243-258`), `CreateBody` calls `Fill(reads, null)` (`RebarXDrawingTab.cs:146-154`).
   - Keep then draws `Types[0]` (`MockO1A.cs:254`, `:281`).
   - Blank takes the words branch (`:237-249`). It draws «Pile types has no type P1. Add it there to draw it.», and D2 reads «Drawing».
6. **Nothing follows the row again** until the next selection or read.

**The log agrees** (`log_table.txt`)
- In every keep state with no row move, `followed=` is empty and the trace is P1.
- types-star-blank has `shown=` empty. Yet `_shownMark` is set only at `:259` and `:310`, and is never cleared. So the open took the blank branch.
- Blank makes one canvas more after the open than keep does: piles-notype 2 against 1, renamed 2 against 1, cleared 7 against 6.

**Why no picture shows it.** The gallery opens the tab before the choice (`Mock1379.cs:175-179`, `ScenarioHost.cs:30-44`).

**Calculate's open takes the same path (new, see N1).** The path is `RebarXContent.cs:512` → `ShellHost.cs:312-319` → `View.OpenTab`.

**Fix I'd accept.** E's fix:
- Hold the raw mark under both options while there is no body or no read, and judge it in FillO1A. Or follow the front page's current row in `CreateBody`, which covers D1.5, a click on the tab, and Calculate alike.
- Draw two states under keep and under blank, at both sizes: the first open, and «P2 chosen with the pane shut, then the pane opened».
- Correct sheet:70 (4e) and sheet:47.

### E-M2. The left-out list moved, and the sheet says «Unchanged»
**Re-ranked: must → should. Merged with A-MUST-2's rest.**

**What holds**
- Main stacks the picker, then `LeftOutList`, then the views (`RebarXDrawingTab.cs@e87a8009:236-242`).
- O1 A puts the list after the sections (`MockO1A.cs:283-287`), and sheet:80 says «Unchanged».
- No picture shows a drawn type with another type left out. `LeftOutRows` repeats P3, and both states that use it choose P3 (`Mock1379.cs:48-49`, `:101`, `:316-322`).
- E estimates that the list starts about 2,180 px down at 600 × 400.

**Why should, not must**
1. This is the placement half of round 1's A-MUST-2: «show them where answers 4 and R2f2 put them, or put the placement to the owner». The closure ranked that should.
2. Nothing is lost. A left-out type shows its own words whenever its row is current (`MockO1A.cs:255-266`), on the page where it is fixed.
3. The keyboard half, a list no key can reach, is E-M3's must, and that fix covers it.

**Fix I'd accept**
- Keep main's place: the list under D2, above the elevation.
- Or draw the move at both sizes, a drawn type with another left out, and put it to the owner beside R2f2's «beside the drawing».
- Class sheet:79-80; see A-MUST-2.

### E-M3. No key brings the last caption, or the list after it, into view
**Confirmed: must (WCAG 2.1.1, Level A, new in O1 A). E's fix corrected.**

**The pictures** (`keyboard_check.txt`)
- At 1100 × 640 the focus frame (89, 88, 86) ends at y 997–999, against the window's bottom at 1001.
- At 600 × 400 it ends at 637–639, against 641.
- No caption ink lies inside the window under the frame.

**The code**
- Keyboard focus goes to `base.ScrollToControl` (`PlaceKeepingPanel.cs:23-27`, unchanged from main). That makes the least scroll.
- The captions and the list are Labels (`MockO1A.cs:302-306`, `:326`), which take no focus.
- The canvas claims the arrows, Home, Enter, Esc, + and − (`DrawingCanvas.cs:391-409`, `:413-465`).
- Nothing handles Page Up or Page Down. A git grep for PageDown, PageUp, Keys.Next, Keys.Prior and WM_VSCROLL in platform, modules, tools and mbiXaddin finds nothing.
- Nothing that takes focus follows the last section (`:283-287`).

**What follows**
- At 1100 × 640, no key brings the last section's caption or the left-out list into view.
- At 600 × 400 no caption is ever whole. With section B focused, 400 − 345 − 24 = 31 px of caption A show.
- Main has neither problem: it draws no captions, and its list is at the top.

**E's fix cannot fit at 600 × 400.** «Scroll the cell and its caption together» needs 345 + 24 + about 115 = 484 px, against a 400-px view.

**Fix I'd accept**
- Keyboard scrolling of the body: Page Up and Page Down, and Ctrl+Home and Ctrl+End, in `PlaceKeepingPanel.ProcessCmdKey`. The canvas's `IsInputKey` does not claim those keys.
- E-M2's list first.
- The state «Tab to the last section», drawn at both sizes.

### E-S1 = G-O3. 4d's citation says something else, and Supabase's pane leaves
**Confirmed: should. G-O3 is raised to should through E-S1's added evidence.**

**The cited line says something else**
- `empty-states.mdx@86c813ec:31` is the «Informational» initial state, shown «in the same presentation as the list when there is data».
- «Say what to do next» is at `:3` and `:6`. The rule for the words is `copywriting.mdx:156-172`.
- sheet:68, :69, :81 and :82 cite `:31` for it. sheet:79 cites `:31, 39`.

**Supabase's pane leaves instead**
- Round 1's own source for «blank is S» (A-SHOULD-4) shows Supabase's preview pane leaving when nothing is chosen: `StorageExplorer/PreviewPane.tsx:130`, `if (!file) return null`, and `BucketFilePickerColumn.tsx:372-373`.
- The sheet no longer cites it.
- So S holds for «the old type is not shown». It does not hold for «the pane stays open with words», which is the recommended option.

**The words.** Under `copywriting:158`, keep's «P3 is no longer in Pile types.» says what is missing but not how to fix it. The words are axis 7's to rank.

**Fix I'd accept**
- Cite `PreviewPane.tsx:130` for blank's place, and `copywriting.mdx:156-172` for the words.
- Class «the pane stays open with words» as the study's own, with its reason, or draw «the pane closes» as a third option.
- Name the words that fail `:158`.

### E-S2, with A-SHOULD-1. Classes claimed S hold the study's own values
**Confirmed: should. A-SHOULD-1 is confirmed not closed and merged here.**

**The sections (sheet:74)**
- Supabase's grid is `grid-cols-1 lg:grid-cols-3` (`OverviewLearnMore.tsx@86c813ec:121`), which turns at Tailwind's `lg`, a 1,024-px viewport. `theme.css:370` adds only `xs: 480px`.
- The study's own values are the 230-DIP threshold (`MockO1A.cs:65`, `:411`), the square cell, and the 240-DIP cap (`:414`). The cap is main's `SectionHeightDip`, «The session's own values (no design gives them)» (`RebarXDrawingTab.cs@e87a8009:40-43`).

**The elevation's height rule (sheet:71) never acts**
- Every O1 A line of the log has the elevation at 606 px, the 404-DIP floor (`log_table.txt`).
- So at 1100 × 640, Section A shows 106 of its 360 px before a scroll (760 − 24 − 606 − 24). At 600 × 400 it shows none.

**The caption's place (sheet:76)**
- The sheet claims `:137-138`: an h4 title and a `text-sm text-foreground-lighter` description, `gap-1` apart.
- The mock draws one Label, in one size and one colour (`MockO1A.cs:326`).

**sheet:89, «No row is N», is false.** See sheet:33, «the session's own margin», and sheet:74.

**A-SHOULD-1 against round 1's fix.** That fix was «S for the gap alone; the cell rule N, closed by … a study-backed proposal shown side by side».
- The proposal is drawn (`cells-wide-vs-three.png`).
- sheet:74 still gives S to the whole rule.

**Fix I'd accept**
- S for gap-4, p-4 and one column when narrow.
- The threshold, the square cell, the cap and the height rule classed as the study's own: a proposal, already drawn side by side.
- The caption's two levels drawn, or the sheet saying they are dropped.
- «No row is N» removed.

### E-S4. Changes that come from a read are not said
**Confirmed: should, narrowed.**

**Demonstrated at 6b861bbf.** `Say` has one caller, `Apply` (`MockO1A.cs:185`).
- **A followed type that an edit leaves out is silent under both options.** Refill's FillO1A sets `_shownMark` (`:259`). FollowFront's `Apply` then returns at `:178`.
- **Under keep, the refused words and «P3 is no longer in Pile types.» are silent.** `Follow` returns at `:114`; the log shows piles-type-renamed-keep's last follow, P3.

**Killed: «the refused words are silent under either option».** Under blank, FollowFront's `Apply` stores the blank (`:172-174`), FillO1A draws the refused words (`:242`), and `Say` speaks them (`:185`).

**Re-ranked to optional, as undemonstrated**
- **The shut pane speaking.** The code path holds: `WidthRoot.Put` hides a closed pane with `Visible = false` and leaves its handle alive, and `Say` checks only the handle (`:192`). But nothing shows Narrator speaking it.
- **Excel's accessibility defaults.** This is item 11 of `facts-ui-build`, already an open question.

**Fix I'd accept**
- At the end of FillO1A, say what the pane now shows (its heading and words) when it differs from what was last said, and only while the pane is shown.
- Keep the bool for a test.
- Item 11 stays the condition of this row's T class.

### E-S5. The keyboard walk
**Re-ranked: should → optional. One item killed.**

- **Why optional**
  - The profile's walk (`mbi-design-profile.md:298-301`) is for «every kind of cell or control a table or form holds», and the pane is neither.
  - Round 1 ranked the same gap optional: C-OPTIONAL-5, «a keyboard walk through the section canvases».
  - The real keyboard defect is E-M3's.
- **Killed: what the pane shows after Enter on a bar moves the grid's row.** `GoToRow` has no production subscriber, at 6b861bbf or on origin/main; only tests subscribe. So Enter moves no row.
- **Fix I'd accept.** Write Shift+Tab, Tab after the last section, and the way back to the grid into sheet:86.

### E-S6. Profile states that are neither drawn nor given a reason
**Re-ranked: should → optional.**

- **What is true.** These states are neither drawn nor given a reason (`profile:288-293`):
  - Protected View;
  - a read-only workbook;
  - the workbook closed or switched;
  - a module switched off remotely.

  «Theme or scale changed» has no reason.
- **Why optional**
  - Round 1 ranked the same kind of gap optional (C-OPTIONAL-5, D-OPTIONAL-1).
  - Nothing shows that O1 A changes these states.
  - The workbook-switch case is, in E's own words, «needs drawing to check».
- **Fix I'd accept.** A reason for each state on the sheet. Draw the workbook switch and «rows moved with the pane shut» if the gallery can.

### E-S7 = G-O1. The long mark's elevation title
**Re-ranked: should → optional, as G ranks it, and to be filed. One claim killed.**

**The title is main's** (`ElevationScene.cs@e87a8009:410`, `:544-552`). sheet:73 leaves it as it is.

**The cut is measured** (`title_clip.txt`)
- At 1100 × 640 the title's ink runs from x 1244 to 1653, across the whole 405-px canvas, so it is cut at both edges.
- At about 444 px wide (`title_width.txt`), it is also cut by today's 393-px canvas at 600 × 400. So the cut is main's.

**How much worse O1 A makes it**
- O1 A's p-4 takes 48 px off the canvas at both sizes: 405 against 453, and 345 against 393 (from the log).
- At 1100 × 640 that brings the cut into view, if today's 453 px holds the title. No today state draws the long mark, so this is not shown.

**Killed: «it happens at the 404-DIP floor»** (`title_overlap.txt`, `title_p1.png`, `title_overlap.png`)
- At the same 606-px canvas, P1's title and note stand clear, 16–31 px and 34–44 px under the toe.
- The long mark's title, the note and «18.00» run together 1–26 px under the toe.
- The same type, P1 renamed by `LongMarkRows`, draws its cage 59 px wide against 119. The long title shrinks the scene's scale, and the offsets shrink with it.
- So the length causes the overlap, not the floor.

**The whole mark is still shown elsewhere:** in the grid's current row, in D2's tooltip, and in D2's accessible name.

**Fix I'd accept**
- File it for #1328's label work, or on #674: fit or wrap the title, at a scale the title cannot shrink.
- Name it on the stage-6 page beside p-4's 48 px.
- Give the long-mark state on the sheet.

### E-S8. D2's tooltip hides after five seconds
**Re-ranked: should → optional (main's, already on record). One claim is not an issue.**

**What is true**
- D2's strip shows item tooltips (`SidePaneParts.cs@6b861bbf:68`), and no code sets their `AutoPopDelay`.
- The cut heading's tooltip is the mock's (`:309`).

**Why it is main's.** Every strip on main does the same: `ShowItemToolTips` is on in D1 and D2 (`SidePaneParts.cs@origin/main:56`, `:67`), TopRow (`:97`, `:116`, `:481`), Sidebar (`:70`, `:103`), SettingsSheet (`:101`) and WindowMenus (`:30`). `AutoPopDelay` is set nowhere on main.

**What is on record.** #1517 (open) records the window's tooltips against 1.4.13, but it names only three tooltips set with SetToolTip.

**Nothing is lost.** The whole mark stays on screen in the grid's current row, and it is in the accessible name (`:310`).

**Not an issue: «the keyboard never opens it».** 1.4.13 does not ask hover content to open on focus, and the keyboard reaches the mark as above.

**Fix I'd accept**
- Add the ToolStrip item tooltips to #1517.
- Add E's second bullet to the study's long-mark row: the keyboard reaches the whole mark through the grid, and assistive technology through the accessible name.

### E-O1 to E-O4: all four confirmed, optional

| Id | What I checked | Fix I'd accept |
|---|---|---|
| E-O1 | `cleared_pair.txt`: keep and blank are identical at both sizes (no difference at all). The cause is main's #1553, a cleared key moving the grid to its first row (open). | E's fix |
| E-O2 | Read in `MockO1A.cs@6b861bbf`: `:26` «three to a row from 280 to 320 DIP»; `:90` «Elevation and sections · P1»; `:443` «the view's name, then the type shown after a middle dot»; `:349` cites `ElevationScene.cs:405-411`, but on main the code is at `:393-398`. One more: `:387` «three or more to a row». `SideTab.cs:102` also has «Elevation and sections · P1». sheet:76's `:397-398` covers only «H10@150»; «14H20» is at `:393-395`. | E's fix, plus `:387` |
| E-O3 | `MockO1A.cs:65` types two derived values: `LeastCellDip = 72`, which is (280 − 32 − 32) / 3, and `LeastWideCellDip = 230`. `HeadingWords` repeats main's `PickerName` (`RebarXDrawingTab.cs@e87a8009:38`). | E's fix. The 230 is also A-SHOULD-3's. |
| E-O4 | Marker 6 in o1a-keyboard is drawn at y 1021–1024, below the window's edge at 1000 (E's `keyboard_edge.txt`). My `keyboard_check.txt` finds no caption ink inside the window. At 600 × 400 the 606-px elevation is taller than the 400-px body, so marker 4's box must leave the window. | E's fix |

### E Q2. Calculate and the first open
**Answered by trace. No rank.**
- Calculate opens the tab at `RebarXContent.cs@6b861bbf:512`, through `ShellHost.cs:312-319` and `View.OpenTab`.
- It calls no FollowFront itself. `ReadScheduleAgain` refills Bar schedule only (`:528-533`).
- So when Calculate opens the pane for the first time, the pane shows what E-M1 shows until the next follow. Only Excel can show whether a later read follows.
- The question is moot under E-M1's fix: follow the row in `CreateBody`.

### A-MUST-2 (→ should). The left-out rows' classes and place
**Confirmed not closed, in part: should. It goes with E-M2.**
- **sheet:80** has the class «as R2f2 gave it», which is not one of the six.
- **sheet:79** reads «S, as R2f2 gave it».
  - Its S cites `empty-states:31, 39`, which cover how an initial state and zero results are presented.
  - Its words are main's (#1464, open).
- **What R2f2 chose** (#310 -7736065657): «تعرضها النافذة (R4) في قائمة الأخطاء بجانب الرسم». That is a list beside the drawing, with the value. Neither row draws it.
- **Fix I'd accept.** Round 1's fix:
  - give :79 S for the place only, or class it as the study's own, and call the words main's;
  - class :80;
  - state how both rows differ from R2f2's answer, or put that to the owner.

### A-SHOULD-3. The layout is still RebarX's
**Confirmed not closed, in part: should.**
- **Round 1's fix:** move p-4 and gap-4, with their citations, and the scroll-bar-aware row layout into PlaceKeepingPanel or D3.
- **Done**
  - `PaneSpacing` 16/16, with its citations (`SidePaneParts.cs@6b861bbf:320-332`).
  - `CaptionGapDip = PaneSpacing.PaddingDip` (`MockO1A.cs:68`).
- **Not done**
  - The layout is still RebarX's: `LayoutO1A`, `MockO1A.cs:386-441`.
  - `PlaceKeepingPanel.cs` has no change from b3b3c55f to 6b861bbf.
  - `LeastWideCellDip = 230` (`:65`) is a platform width typed into the module. It is the body's 262 DIP at the least window, with its scroll bar, less 2 × 16.
- **Fix I'd accept.** Round 1's fix:
  - move the layout, or name on the sheet's P1 list (sheet:116-121) the build that takes it;
  - derive 230 from WindowSizes, the pane's width and PaneSpacing.

### A-SHOULD-5. Rows outside the six classes
**Confirmed not closed: should.** I read each line in `sheet-v2.md`:
- `:71` «a study-backed value»;
- `:73` «not this study's»;
- `:75` «drawn beside wide; not recommended»;
- `:76` calls the words «the product's own», though «, lapped: N bars» and «Ring …» are new strings (`CaptionOf`, `MockO1A.cs:352-383`);
- `:79-80` «as R2f2 gave it»;
- `:83` «as #141 gave it»;
- `:84` «placement on record». It calls -7944715267 «the ruling», though it is the coordinator's («O1 A stands»), and its item 4 leaves the placement to the owner;
- `:72` is classed G, though its row «lands with the build» and no gap row is on record;
- `:89` «No row is N».

**Fix I'd accept.** Round 1's fix:
- one of S, T, M, R, G or N for every row, with the owner's answers as M;
- the coordinator's ruling named as the coordinator's;
- `:72` classed N, or G once its gap row is filed.

### B-MUST-2, with E-S3. The band's outline
**The rest is re-ranked: must → should.**

**Closed: the core of the must**
- The band is outline only, with no fill.
- In the light packs, the bars measure 3.74:1 (Clay) and 3.85:1 (Mint) on the concrete, and the rings 3.33:1 and 3.43:1 (E's `graphics_contrast.txt`; G).
- The must was 1.4.11 failing because of the fill, and that is closed.

**Remains (a): the outline touches the outer bar** (`band_edge.txt`)
- At y 340, 450 and 560 of types-p1 at 1100 × 640, the outline is at x 1381–1382 and the bar at 1383–1384.
- Between the two, the contrast is 1.06:1 in light and 1.00:1 in dark.
- B's fix asked for the outline «set off from the outer bars».
- In light each still meets the concrete at 3:1 or more (the bar 3.74:1, the outline 3.96:1), so 1.4.11 holds. They read as one line.

**Remains (b): the dark packs are not reported**
- Every line on the concrete is 1.60–1.61:1 in Clay dark and 1.94:1 in Mint dark (E's `scan_packs.txt`; my `today_dark.txt` agrees).
- The sheet reports light only, and says the outline «passes» (`:72`, `:99`).
- The cause is main's dark concrete, #1273 (open).
- O1 A is not newly worse. Today's true helix draws the same (217, 27, 102) strokes on the same concrete, and bars cross them at 1.00:1.

**Fix I'd accept**
- (a) Set the outline off from the outer bars by at least one stroke, or say on the sheet that it merges with them.
- (b) Report every pack the gallery draws (five) on the sheet and on the stage-6 page, naming #1273 for dark and #1552 for the lap zone. Drop «passes» for dark.

### G-O2. With no type shown, D2 repeats «Drawing»
**Confirmed: optional.**
- In the log, D2 reads «Drawing» in refused, star-blank, piles-notype-blank and piles-type-renamed-*, through `SetHeading(null)` (`MockO1A.cs:248`, `:278`).
- #1431's own «Why» is «"Drawing" shows twice in the side pane».
- **Fix:** G's.

### G-O5. How much of the sections shows before a scroll
**Confirmed: optional.**
- **The numbers** (log): the body is 760 px at 1100 × 640 and 400 px at 600 × 400, the elevation 606 px, and the padding and the gap 24 px each.
  - At 1100 × 640, Section A shows 106 of its 360 px.
  - At 600 × 400, no section shows.
  - With three to a row, 106 of 119 px show.
- **Fix:** G's: one line beside «the cage before any scroll».

---

## What survives

### Must (2)
1. **E-M1 = F-M2.** At the first open the pane ignores the page's row. Keep draws the first type; blank draws «Pile types has no type P1…» under «Drawing». A first open from Calculate does the same (N1).
2. **E-M3.** No key brings the last section's caption, or the left-out list after it, into view. At 600 × 400 no caption is ever whole (WCAG 2.1.1). The fix is body scrolling by keyboard, not E's «cell and caption together».

### Should (7)
1. **E-M2 + A-MUST-2.** The left-out list moved to the end of the body while sheet:80 says «Unchanged». sheet:79-80 use classes outside the six. No picture shows the case. The placement against R2f2 has not gone to the owner.
2. **E-S1 = G-O3.** 4d cites `empty-states:31` for what it does not say. Supabase's own preview pane leaves (`PreviewPane.tsx:130`), so «stays open with words» is the study's own, not S.
3. **E-S2 + A-SHOULD-1.** S is claimed for the study's own values: the sections' 230/square/240 rule, a height rule that never acts, and a caption place that draws neither of the two levels it cites. «No row is N» is false.
4. **A-SHOULD-5.** Nine rows are still outside the six classes, and the coordinator's ruling is called «the ruling».
5. **A-SHOULD-3.** The scroll-bar-aware layout and the 230-DIP literal are still in RebarX.
6. **B-MUST-2 (→ should) + E-S3.** The outline touches the outer bars (1.06:1). The dark packs (1.60:1 and 1.94:1, #1273) are unreported, and the sheet says «passes».
7. **E-S4 (narrowed).** Changes from a read are not said: a type an edit leaves out (both options), and under keep the refused words and «no longer».

### Optional (10, plus two parts of E-S4)
E-S5, E-S6, E-S7 = G-O1, E-S8, E-O1, E-O2, E-O3, E-O4, G-O2 and G-O5; also E-S4's shut-pane part and its Excel part.

### Killed (claims inside findings; no whole finding was killed)
1. **E-S4, «the refused words are silent under either option».** Under blank, they are said: `:172-174`, `:242`, `:185`.
2. **E-S5, «Enter on a bar moves the grid's row».** `GoToRow` has no production subscriber.
3. **E-S7, «it happens at the 404-DIP floor».** At the same floor P1 stands clear. The long title shrinks the scene's scale.
4. **E-S8, «the keyboard never opens it», as a defect.** No criterion asks for it, and the mark is on screen in the grid and in the accessible name.

E-M3's finding stands, but the fix it gave is replaced.

---

## New, demonstrated
- **N1 (part of E-M1, must).** A first open from Calculate (#1287) takes the same path: `RebarXContent.cs@6b861bbf:512` → `ShellHost.cs:312-319` → `View.OpenTab` → `CreateBody` → `Fill(reads, null)`. Calculate calls no FollowFront. E-M1's fix must therefore follow the row in `CreateBody`, not after a read only.
- **N2 (part of E-S7, optional; main's scene, for the filing).** A long title shrinks ElevationScene's scale at the same canvas size: the same type is drawn 59 px wide against 119. The offsets under the toe shrink with it. P1's title and note sit apart, 16–31 px and 34–44 px under the toe; the long mark's title, the note and «18.00» run together in one band 1–26 px under it (`title_overlap.txt`).
- **N3 (part of E-S8, optional).** #1517 leaves out the window's ToolStrip item tooltips: nine `ShowItemToolTips` strips on main, none with a delay set.
