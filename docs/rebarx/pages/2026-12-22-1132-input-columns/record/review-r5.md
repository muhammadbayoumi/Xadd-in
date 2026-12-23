## #1132 step 3, stage 5 round 5: independent review of the mock-up at `0a81c0a5`

I did not draw this mock-up. What I read:
- the brief, the skill `mbi-design` (stage 5, the eleven axes) and the profile `.claude/mbi-design-profile.md`;
- in `page-1132/record/`: stage4-r5.md, dispositions-r4.md and review-r4.md, and the earlier reviews for their measured contrasts;
- the mock's diff against the main it holds (`git diff 258718ad 0a81c0a5`, tests left out: 12 files) and the files it changes;
- `build.py`, `measure.py`, `measure.json`, `shots.json`, each capture folder's `capture.json`, and the dry page's `question.json`.

I looked at the pictures named below and measured the raw captures with my own scripts: gridlines, ink extents and colours.

Git and GitHub were only read: `log`, `show`, `diff`, `merge-tree` in its three-tree form (which writes nothing), `ls-remote`, `gh pr view`, `gh pr list` and `gh issue view`. I ran no build, no test and no gallery, and posted nothing. While looking I wrote two crops and a file list to the scratchpad; I have deleted them, and this report is the only file left.

Pixel numbers are raw capture pixels at 150 %. At 1100 the four columns run from x 530 to 1674; at 600, from 51 to 924.

**In short**

- **Round 4:** R4-1 to R4-7 are fixed as dispositions-r4.md says. R4-3 leaves a small residue (R5-4), and one line R4-7 fixed still holds round 4's number (R5-7). The earlier rounds still hold.
- **Q1's costs** are true as written. I checked each number and line count against the pictures, and B's "three Sources" against every row of Settings.
- **New:** no must fix, 2 should fix and 5 optional.
  - **R5-1.** The CSL tube count is drawn as an inherited value. #1562 merged on main 87 seconds after the mock's head. It applies the owner's #1377 Q1 A answer: a count that is worked out looks derived. The page asks the owner to confirm the count as drawn.
  - **R5-2.** Main has moved past the mock since it was drawn, and a new draft touches the mock's files:
    - #1562 conflicts with the mock as text, and adds a legend line above the pages drawn;
    - #1602 gives Bar shape reference a second edition, so every Settings picture of that row is out of date;
    - #1626 (a draft) replaces Cut length rounding with a check box, and changes `TableRecord.cs`.

    The sheet's collisions predate all three.
- Each should fix sends the proposal back to stage 4.

### 1. Round 4, finding by finding

| Round 4 | What the disposition says | Verdict | Evidence |
|---|---|---|---|
| R4-1 (should fix) | Unit's width comes from the table's columns. A choice that does not fit wraps at its spaces. Value counts a choice as its first, with #1519's «↓». Picked, refused and loading states are drawn and asserted. | Fixed. | **Code:** `TableRecord.cs:804-826` sets Unit from the schema; `:827` is the cap; `:828-838` holds a choice whole where it fits, except while loading; `:791-803` with `FirstChoice` (`:935-944`) sets Value; `:856-859` wraps choice and text rows. **After a resize,** `:1018-1022` fits again. Unit does not depend on the width, so one pass settles. **Pixels:** my own gridline search on every capture, Clay light (217,216,213) and Clay dark (65,65,62). Under A and C, in every state (picked, refused, editing and loading included), the columns are at x 530, 754, 963, 1131 and 1674 at 1100 (Value 209, Unit 168, Source 543), and at 51, 274, 483, 651 and 924 at 600 (209, 168, 273). Under B, in its four states and in `cap5-1132-Btop` and `cap5-1132-Bdesign`, they are 237, 168, 515 and 237, 168, 245. Dark matches light for each option and size. Loading equals loaded; round 4 measured Value at 155 while loading. **`build.py`** asserts three things: A = C = a named project at each size; B moves only Value and Source, by the same 28 px at both sizes; each picked and refused state equals its option. |
| R4-2 (should fix) | A no-break space holds each dot to the choice before it. | Fixed. The page's sentence about it says more than the code does (R5-3). | `TableRecord.cs:52` (`ListEnd`, a no-break space and "·"), `:54`. `settings-problems-sheet`, light and dark, both sizes, reads "Key plan piles ·" then "Project · Type". No Unit line in the pictures I looked at starts with a dot. |
| R4-3 (should fix) | The paste reads the clipboard once, guarded, through the grid's read. The row shows the grid's words in the error's colour until the editor closes. #1610 is filed. | Fixed. A refusal outlives a later paste that works (R5-4, optional). | `PasteReader` (`:973-1015`) calls `ReadClipboard()` inside `catch (ExternalException)` (`:1005`), then `_box.Paste(...)` (`:1010`). `TableEditor.Input.cs:344` is `ReadClipboard`, now internal: `Clipboard.GetText()`, which retries as the grid's paste does. `RefusePaste` is at `:643-651` and `ColourProblems` at `:421-422`. `ClipboardBusy` is pending #296. The refusal takes `_colours.Error`, the colour `settings-refused-sheet` draws a refused title in: (127,44,40) in light and (238,136,132) in dark at 600, measured in round 1 at 8.69:1 and 6.13:1. Only tests listen to the grid's `PasteRefused` event, so nothing is lost when the record does not raise it. #1610 is open. |
| R4-4 (optional) | `TextBox.Paste` keeps the box's undo. | Fixed. | `:1010`. |
| R4-5 (optional) | A one-value paste keeps the block's first row whole, with its tabs, as main's one-line box does. | Fixed, the review's second way. | `Pasted` (`:954-968`): a column without lines takes `string.Join("\t", block[0])`, cut at its first line break. |
| R4-6 (optional) | `UnitOf` finds the shown choice through `FindChoice`. | Fixed. | `UnitOf` (`:185-201`) uses `spec.FindChoice(CellValue.FromText(shown)) ?? shown`. `EndTyping` still commits what was typed (`:653-675`). |
| R4-7 (optional) | The sheet names the rounds it answers, cites the mock's head, and lists current collisions. | Mostly fixed. One line still holds round 4's number (R5-7), and the collisions went stale after the drawing (R5-2). | At `0a81c0a5` the class table's citations point where they say: row 1 (`RebarXTables.cs:230`, `:233`, `:238`), row 5 (`Inputs.cs:885-930`), row 9 (`RebarXTables.cs:306`), row 11 (`:126-127`, `:304-305`) and row 16 (`RebarXSettings.cs:90`). So do the sheet's `TableRecord.cs` lines (`:52`, `:185`, `:191`, `:453`, `:490`, `:492`, `:529`, `:558`, `:643`, `:791`, `:804`, `:828`, `:856`, `:935`, `:954`, `:958`, `:1010`), `TableEditor.Input.cs:344` and `RebarXScenarios.cs:468`. The exception: `stage4-r5.md:58` cites `ShowCellToolTips` at `TableRecord.cs:475`, its line at `df995a2b`; it is now `:489`. The head is right: `0a81c0a5`, holding main `258718ad`, merged as `8cbba13e`. |

**The earlier rounds still hold:**
- S7: Verticality tolerance's Source reads "The engineer; blank = 75, for 1:75" (`RebarXSettings.cs:108-109`, drawn in `settings-new-design`).
- S8: Piling method has no Source (`:105`). Over-casting's and CSL tube projection's read "Blank = 1000 mm" (`:106`, `:112`).
- S9: Coordinate grid has no Source (`:135`).
- S10: the headers read "Maximum spacer level spacing" (`RebarXTables.cs:152`) and "Setting-out piles" (`:256`).
- N4: `EndTyping` turns CRLF back into LF (`TableRecord.cs:660`).
- N7: labels sit in the middle of grown rows. In `settings-refused-sheet` at 1100, under both A and B, a 61 px row has 25 px above its label and 21 px below it; an 81 px row has 35 and 31.
- N8: the page discloses the loading state (`build.py:405-410`).
- N10: Drawing sheet's line keeps today's words (`RebarXSettings.cs:36`).
- N11: Pile types' line says a typed count is 0 (none) to 16 (`RebarXTables.cs:270`).

### 2. New findings

#### Should fix

**R5-1. The CSL tube count is drawn as an inherited value. The owner's #1377 Q1 A answer, as #1562 now applies it on main, gives a worked-out count the derived look, and the page asks the owner to confirm the count as drawn.** Axes 1, 5 and 10.

- **Where:**
  - `modules/rebarx/mbi.rebarx.ui/RebarXDerived.cs:82-90`, the mock's CSL fallback;
  - the states `pile-types` and `marked-pile-types`, and marker 2 of `marked-pile-types`;
  - `stage4-r5.md:139` (row 18) and `:156`;
  - the page's third question ("the italic CSL count").
- **What is wrong:**
  - **The default.** The fallback passes no kind, so it takes `BlankFallback`'s default, `FallbackKind.Inherited` (`platform/mbi.platform/Window/Table/TableEditorParts.cs:183`). That look is italic, in tertiary-foreground, with «↓».
  - **The definitions.** The platform defines the two kinds at `TableEditorParts.cs:212-219`: Inherited is "Another table's value, taken as it is"; Derived is "A value worked out from another table". The CSL count is not another table's value taken as it is. The core works it out from the row's Diameter (`CslTubes.Count(diameter.Number, null)`, `:88`).
  - **#1562's ruling.** #1562 (merged as `33c58b82`) settles the same question for the count beside it. On main, `RebarXDerived.cs:50-51` reads: "The covers are Settings' values as they are, so they look inherited; the count is worked out, so it looks derived (#1377 Q1 A)". Line `:86` gives Pile count `FallbackKind.Derived`.
  - **Two looks side by side.** Once the mock holds today's main, Pile types shows two worked-out counts in two looks: Pile count in muted-foreground without «↓», and CSL tubes in tertiary-foreground with «↓».
  - **The record leaves it open.** Row 18 says "the look is #1377's", and the collisions line (`stage4-r5.md:156`) says the UI PR's fallback "takes a kind of its own". Neither says which kind. The pictures, and marker 2 ("… inherited (row 18)"), show inherited.
- **Evidence:**
  - `pile-types` and `marked-pile-types` (Clay light) draw the CSL counts "4 ↓" (P1) and "5 ↓" (P4) in the inherited look, beside the Pile counts "2 ↓", "2 ↓" and "1 ↓". #1562 now draws the Pile counts as derived.
  - Main's lines: `git show origin/main:modules/rebarx/mbi.rebarx.ui/RebarXDerived.cs`, lines 50-51 and 86.
- **Fix:**
  - Give the CSL fallback `FallbackKind.Derived` and draw the Pile types states again. If the study holds that the count is inherited, put the two looks side by side to the owner as a choice instead, since that decides against #1377 Q1 A as #1562 reads it.
  - Measure the derived look's contrast from the drawn pixels (italic, muted-foreground).
  - Update marker 2, row 18, the collisions line, and the page's words on the count.

**R5-2. Main has moved past the mock since it was drawn, and a new draft touches the mock's files. The pictures, the measured columns and the collisions describe a main that no longer exists.** Axes 4, 5 and 10.

- **Where:**
  - the mock at `0a81c0a5`, committed at 23:15:38 +0300, holding main `258718ad`;
  - the captures (A's `capture.json`: 20:18:08Z, 23:18 +0300);
  - `stage4-r5.md:150-158`, the collisions;
  - every picture of Settings and of Pile types.
- **What is wrong.** Since the mock's head, three PRs have merged and main is at `a22f9d24` (`git ls-remote`). One draft has opened:
  - **#1562** (`33c58b82`, 23:17:05 +0300):
    - **A text conflict.** `git merge-tree 258718ad origin/main HEAD` gives one conflict, in `RebarXDerived.cs`. #1562 changes the last line of the Pile count fallback to add `FallbackKind.Derived`, and the mock inserts its CSL fallback right after that line.
    - **A legend line.** It puts «Typed · Inherited ↓ · Derived» above every RebarX page whose grids or records show inherited or derived values (`RebarXContent.cs:342-348` and `TableView.cs:139-164` on main). That is above Settings wherever blank options show, and above Pile types. No picture has it, and at 600 × 400 it takes about a line from the rows that show.
    - **Pile count derived** (R5-1).
  - **#1602** (`46dcc895`, 23:33:39 +0300), BS 8666:2020 beside 2005:
    - **A second choice.** Bar shape reference gains a second choice, and 2020 becomes the choice of a new project and of a blank (`Inputs.cs`, `BarShapeReference`; on main the names are "BS 8666:2020" and "BS 8666:2005", `Results.cs:45-53`).
    - **Out-of-date pictures.** Every Settings picture with that row shows "BS 8666:2005" alone. Once main is merged, Value will show "BS 8666:2020" (in italics with «↓» where blank) and Unit "BS 8666:2005".
    - **The widths.** By the mock's rule, a two-choice list counts only its words in Unit (`TableRecord.cs:821-822`), and the edition is narrower than Value. So no width should move, but that needs measuring.
    - **The core files.** #1602 also changes `Inputs.cs` and `PileScheduleBuilder.cs`, which the mock changes. They merge as text; I did not build them.
  - **#1601** (`a22f9d24`): documentation only.
  - **#1626** (a draft, opened at 20:32Z), "round as BS 8666 says, a box beside the code" (#1556):
    - **Shared files.** It changes 7 of the mock's 12 files, among them `TableRecord.cs`, `RebarXSettings.cs` and `RebarXTables.cs`.
    - **A drawn row replaced.** It replaces Cut length rounding, a two-choice list the mock draws in Detailing and fabrication, with a TRUE or FALSE row placed right after Bar shape reference.
    - **A new kind of value.** It teaches the record a Boolean value, drawn as a `DataGridViewCheckBoxCell`. The mock's `FitColumns` measures Value by choice, text or `PreferredSize`, and Unit by the schema's lists. A check box row is a new case for both, whichever PR merges second.
  - **The sheet's collisions** (`stage4-r5.md:156`) still call #1562 open, and name neither #1602 nor #1626. #1582 (ready) and the drafts #1595 and #1599 are still open, as the sheet says.
- **Evidence:**
  - `git log --first-parent 258718ad..origin/main` lists `33c58b82`, `46dcc895` and `a22f9d24`.
  - `gh pr view` shows #1562 merged at 20:17:05Z and #1602 at 20:33:39Z.
  - `gh pr list --state open`, matched against the mock's files, finds #1626 touching `Inputs.cs`, `PileScheduleBuilder.cs`, `PileInput.cs`, `RebarXSettings.cs`, `RebarXTables.cs`, `TableRecord.cs` and `RebarXScenarios.cs`.
- **Fix:**
  - **Merge main.** Merge today's main into the mock. Keep #1562's `FallbackKind.Derived` on Pile count, and give the CSL fallback its kind (R5-1).
  - **Capture again.** Capture every state again, with the legend line and the two editions.
  - **Measure and assert.** Measure the columns again with `measure.py`, and keep `build.py`'s asserts. Assert Q1's line counts and B's three cut Sources the same way, since they are typed on the page today and a new capture can move them.
  - **Update the collisions.** #1562 and #1602 are merged, and #1626 is open.
  - **Agree an order with #1626's session.** Whichever PR merges second fits its rows to the other's record, and draws Detailing and Design and code again.

#### Optional

**R5-3. Two sentences on the page, and the same lines in the code and the record, claim more than the fit does.** Axes 5 and 7.

- **Where:**
  - `build.py:389-392`, the paragraph on long texts;
  - the comment at `TableRecord.cs:804-809`;
  - `stage4-r5.md:8`, `:12` and `:145` (row 24);
  - dispositions-r4.md, under R4-1 and R4-2.
- **What is wrong:**
  - **"Every list's other choices whole."** The page says: "Unit takes its width from the table's columns: every unit, every list's other choices whole, and every word." The code holds a list's other choices whole only when there are two or more of them: `if (others.Count > 1)` (`TableRecord.cs:822`). A two-choice list's other choice counts only by its words, and wraps when it is wider. Q1 A's cost on the same page says exactly that: "Its other choice takes two lines in Unit". As written, the paragraph says A has no such cost.
  - **"Only after a “·”."** The page says: "a list wraps only after a “·” (the last picture: Ring distribution on Even with both ends)". The picture it cites shows Unit as "From top with bottom" over "ring · From top", so the list breaks inside its first choice. What `ListEnd` guarantees is narrower: no line starts with a "·".
- **Evidence:**
  - `TableRecord.cs:821-823`.
  - `settings-picked-detailing` (A, both sizes).
  - `settings-blank-sheet`: the Test pile title's row is 61 px (two lines in Unit) under A and B, against 42 px under C, at both sizes.
- **Fix:** in the page, the comment and the sheet, write "every list's other choices whole where the list has three or more choices; a two-choice list's other choice by its words" and "no line in Unit starts with a “·”".

**R5-4. A refused paste's words outlive a later paste that works.** Axes 5 and 6.

- **Where:** `TableRecord.cs:643-651` (`RefusePaste`), `:655` (the only place that clears it) and `:1010`.
- **What is wrong:**
  - After a refusal, the other program may let go of the clipboard. A second Ctrl+V then succeeds and goes into the box, but the row stays in the error's colour, with the busy-clipboard words on its tooltips, until the editor closes. By then the words describe a paste that worked.
  - The grid clears its refusal at the start of every paste (`TableEditor.Input.cs:152`, `ClearRefusal()` in `PasteText`).
  - `stage4-r5.md:78` says "until the editor closes", so the record behaves as designed. The design differs from the grid's.
- **Evidence:** the code above. This cannot be drawn: no capture can hold the clipboard.
- **Fix:** when a read succeeds, clear `_pasteRefused`, give the row back its tooltips as `ShowValue` sets them, and call `ColourProblems`, as the grid does.

**R5-5. Two of B's three cut Sources are named on the page but not shown.** Axes 4 and 8.

- **Where:** Q1 B's cost (`question.json`, and `build.py`'s Q1), and `cap5-1132-Btop`.
- **What is wrong:** the cost names three cut Sources: Spiral lap's and Verticality tolerance's at 600, and Ring lap's at 1100. The page shows only Verticality tolerance's, in B's second picture. The other two are drawn only in `cap5-1132-Btop`, a loading state the sheet keeps for measurement.
- **Evidence:** I compared each row's Source ink under A and under B.
  - **Spiral lap at 600:** under A, 244 px of ink, ending 25 px before the edge. Under B, 234 px, ending 7 px before it with "…".
  - **Ring lap at 1100:** whole under A ("… takes its weld", 27 px to spare); cut under B ("… takes its w…").
  - **Verticality tolerance at 600:** under A, 236 px with 33 px to spare; under B, 229 px with "…".
  - **Longitudinal lap:** cut under both, so it is rightly not counted.
  - **The rows not drawn under B.** Detailing and fabrication's longest Source, "The detailer; blank = 2400 mm", is about 212 px by a Segoe UI measure scaled to the drawn rows. B's cut Sources at 600 keep 227 to 234 px of ink, so it stays whole. Drawing sheet's rows have no Source.
  - So "three" is exact for all of Settings.
- **Fix:** put a loaded picture of the top of Design and code under B on Q1 B, or crop the two rows beside A's.

**R5-6. Where the cap meets a first choice, the «↓» can wrap onto a line of its own.** Axes 5 and 8.

- **Where:**
  - `TableRecord.cs:827`: Value is the smaller of its widest value and half of what Column and Unit leave;
  - `:856`: choice rows wrap;
  - `TableEditor.cs:540`: `InheritedMark` is a plain space followed by "↓";
  - `RecordValueCell` (`:1028-1036`): where the record shows the mark.
- **What is wrong:** `FirstChoice` counts a blank's mark, but the cap can be narrower than that. Then the mark, after its plain space, wraps alone onto a second line, and the row grows by a line for one arrow. Choice rows wrap in Value only since this round.
- **Evidence:** not drawn, so this is a margin, not a fault seen. At 600 the cap is about 241 px, half of what Column (223) and Unit (168) leave of the 873 px drawn. Under A, Value is 209 px, with 32 to spare. Under B it is 237, with 4 to spare at 150 %. The profile cannot draw 100 % or 200 %, and text does not scale exactly with the screen.
- **Fix:** where the record shows the mark, join it to its choice with a no-break space.

**R5-7. Small lines in the record.** Axis 5.

- `stage4-r5.md:58` cites `ShowCellToolTips` at `TableRecord.cs:475`. At `0a81c0a5` it is `:489`.
- The page's "Found and filed" list (`build.py:422-428`) leaves out #1610, which `stage4-r5.md:165` lists and dispositions-r4.md filed.
- `cap5-1132-Bdesign` and `cap5-1132-Cdesign` (four `settings-blank-design` captures each) are named nowhere in the record. The sheet names only `Btop`, as kept for measurement.
- **Fix:** the line number, the missing item, and one line naming the two folders.

### 3. Checked and found fine

- **Q1's costs,** each against the pictures:
  - **A.** The other title takes two lines in Unit, and its row grows to 61 px. Picked, it takes two lines in Value, broken inside "(TEST PILE)". Refused, "TEST PILE TYPE P3" shows in the error's colour and Unit holds both titles on three lines (81 px). No column moves.
  - **B.** Value is 28 px wider and Source 28 px narrower at both sizes: 237 against 209, and 515 and 245 against 543 and 273. The three cut Sources are exact (R5-5). Picked, the other title fits one line. A title refused for its straight quotes shows both titles in Unit on three lines.
  - **C.** No column moves. Refused, "Test pile" shows both titles in Unit on two lines.
- **The checks behind them.** `measure.py`'s gridlines and `measure.json` agree with my own search, and `build.py` asserts the widths it states. The line counts and "three Sources" are typed, not asserted, but true today (see R5-2's fix).
- **The loading state.** Its columns equal the loaded ones at both sizes and in both themes. While loading, Unit's text is blank (`ShowValue`, `:682-721`) and its width is the schema's. The page's "Here no column changes width" is right as worded. A typed one-line text wider than the widest first choice, such as a long Piling method, would still widen Value when it arrives, as the same page says Value takes every value's width.
- **#1519 against the fit.** A blank option shows its first choice in italics with «↓» (`settings-blank-sheet`), and `FirstChoice` counts it. `OneLine` measures without the mark. That is right, because Settings' fallbacks cover only options (`RebarXDerived.cs:98-101`).
- **Contrast from drawn pixels,** where a colour is new to this study's pictures:
  - **The inherited look (#1519).** (115,114,108) on (250,249,245) gives 4.58:1 in Clay light; (156,154,146) on (38,38,36) gives 5.38:1 in Clay dark. Both pass 4.5:1, the light one narrowly.
  - **Typed values:** 17.50:1 and 14.39:1.
  - **The refusal** uses the existing error colour (see R4-3).
  - No other colour is new.
- **The new states.** `settings-picked-detailing`, `settings-picked-sheet` and `settings-refused-sheet` are drawn under A, and the last two under B and C, at both sizes and in both themes. There are 114 captures under A and 16 each under B, C and Abefore, 162 in all, from version 1.0.1.90, all settled. Their rows come from `Picked` (`RebarXScenarios.cs:468`): P3 in place of <type> under A, straight quotes under B, "Test pile" under C, and Ring distribution on Even with both ends.
- **The CSL fallback's limits.** It shows nothing where the Diameter is text, blank or past V-01's range. `pile-types-problems` shows this for P1 ("1200 mm"), P4 (blank) and P5 (12000).
- **#1584, and the merge `8cbba13e`.** The merge is clean. The mock moves `MaxDiameter` to `PileTables` (`Inputs.cs:23`), where `PileScheduleBuilder.cs:25` and the CSL fallback (`RebarXDerived.cs:87`) read it. #1584's hunks lie elsewhere in the builder.
- **The paste.** It reads the clipboard once, guarded, and goes in through `TextBox.Paste`. A one-value paste keeps its tabs, only Project notes keep lines, and `UnitOf` goes through `FindChoice`.
- **The labels.** No line in a Unit starts with a dot, and labels sit in the middle of grown rows (N7).
- **Supabase's citation** in row 24 (`table.mdx@86c813ec:57-61`) says what the row cites: columns take their content's width unless one is set, and a cell may wrap or truncate.

### 4. Not checked

- **Tooltips:** a script cannot open them, so I read the refusal's words (pending #296) and a cut Source's tooltip from the code only.
- **100 % and 200 %:** the profile cannot draw them. R5-6 is the one place a scale could matter.
- **The build and the tests:** not run, as the brief says. I checked the merge with today's main (`a22f9d24`) as text only.
- **A clipboard held by another program, and a screen reader (#1610):** from the code only.
- **A high-contrast theme:** not drawn for the new states. By the code the record colours no problem there (`TableRecord.cs:447`), the refusal included (`:422`), so the two agree.
- **Excel's tables:** these belong to the coordinator's pass, as the page says.
- **The dry page `dry1132r5/index.html`:** I read only `question.json`'s words, and read the page itself through `build.py`.
