## #1132 step 3, stage 5 round 11: independent review of round 10's change

Scope: round 10's change only. That is the mock-up's merge of main `2cbdb4b7` (#1626) as `b7248398`, the captures in `$S/cap10`, the pictures in `$S/page-1132-r10/shots`, the builder `$S/page-1132-r10/build.py`, the page `$S/dry1132r11`, and the record: -7974162867, -7974170255 (`dispositions-r10.md`), -7974188828 (`stage4-r10.md`) and -7971276235's second note. I read the code at `b7248398`, compared the captures and pictures on pixels, ran the builder on a copy outside the repository, and ran `count_piles_rows.py` and three-way merges on scratch copies. I did not write this page.

### What holds
- **The posts.** -7974162867, -7974170255, -7974188828 and -7971276235 each equal their file in the record.
- **The merge.** `b7248398`'s parents are `614cb499` and `2cbdb4b7`. The mock's own change over main is the same as in round 9: `git diff 30e64033 614cb499` and `git diff 2cbdb4b7 b7248398`, over `modules/`, `platform/`, `tools/` and `tests/`, differ only in context lines. The one conflict is resolved as the sheet says. At `platform/mbi.platform/Window/Table/TableRecord.cs:711-714`, main's `if (line.Cells[ValueName] is RecordBoxCell) return;` comes first, then the mock's CRLF to LF.
- **The mock's code and the box.** I read the mock's `FitColumns` and its helpers (`TableRecord.cs:913-1085`), its `Pasted` and `PasteReader` (`:1095-1159`), and `EndTyping` with the box. I found no interaction.
  - A box has no editing TextBox, so `ShowEditor` never attaches a paste reader to it.
  - `FitColumns` measures the box as a plain cell. It is neither a text, a long text nor a choice, so its Value width is the check box's own, and its blank Unit adds 0.
  - The mock's Unit writes go to choice rows only. Main's `Tick` returns at once for any cell that is not a box.
- **The captures.** Every `cap10` capture was taken from 00:22:00 to 00:24:56Z, after the commit, and each is settled (gallery 1.0.1.90).
  - Against `cap9` on RGB pixels, the changed captures are 53 of A's 118, 10 of B's 20, 12 of C's 20 and 12 of the 16 before #1504, as the record says.
  - No Pile types, Piles or Pile caps capture changed. Six of A's changed captures, `old-top` and `old-design`, have no "settings" in their name; they are the old workbook's Settings.
  - Where a capture changed, it changed only in four places:
    - #1626's row and the rows below it;
    - the 1100 Design and code captures, from Detailing and fabrication's rows down, as that section lost its row (the last row moves from 886 to 905, and Minimum spacers per level comes into view);
    - the row cut at the top of the 1100 Detailing and sheet captures;
    - the scroll thumb (x 936-941 at 600).
  - The model the runs dump changed only in #1626's row. Settings' column Cut length rounding (a choice) became Round as the code says (a Boolean, starting TRUE), placed after Bar shape reference with its Source, and left Detailing. The three tables' descriptions are unchanged (943, 373 and 412 characters).
- **The pictures and the page.**
  - Recomposing `cap10` with `compose.py` and `compose_v26.py` gives all 88 files of `shots` byte for byte: 87 pictures and `shots.json`.
  - 51 of the 87 pictures differ from round 9's, and none changed size.
  - Round 10's builder, run on a copy with `--mock b7248398`, the `cap10` models and the folder's `shots`, `measure.json` and `record`, prints "checks clean". It writes `index.html` and `question.json` byte-equal to `$S/dry1132r11`.
  - `stage5.md` rebuilds byte-equal from its eighteen parts.
  - `question.json` is unchanged from round 9.
- **#1631 at `9e22c8e6`.** Its page folder holds the same 133 files as `$S/docs-1132` had in round 10. Ten differ only in CRLF, under `text=auto`.
- **The measurements.**
  - `measure.json`'s states and titles are unchanged, so every column width is unchanged. That covers Q1's 28 px, B's 237 against 209 for Value.
  - The cuts are as the sheet says:
    - from the top of Design and code, A and C cut `[379, 463]` at 1100 (Round as the code says and Longitudinal lap), 2 of 17;
    - at 600 they cut `[253, 295, 379, 463, 547]`, 5 of 9;
    - B adds Ring lap at 1100 (547) and Spiral lap at 600 (505), and keeps Verticality tolerance at 600 (`B-design`, 371, unchanged since round 9).
  - So Q1's "three that A and C show whole" holds, and the new rows still cut 0 of 16 and 0 of 10.
- **The row counter.** It gives 23 rows in 7 files at `b7248398`, `614cb499`, `2cbdb4b7` and `1d965897`; 25 in 8 at #1651's `e0dae5d1` and at its newer `92f554c6`; and 23 in 7 at #1665's `7f3c4f0e`.
- **Collisions as the sheet states them.**
  - At #1651's `e0dae5d1`, `RebarXDerived.cs` and `RebarXScenarios.cs` each conflict with the mock (1 and 2).
  - #1665 shares `RebarXDerived.cs`, `RebarXTables.cs` and `TableEditor.Input.cs` with the mock and merges clean, at `3bdad2d8` and at `7f3c4f0e`.
  - #1599 still conflicts in `RebarXScenarios.cs`.
- **Main after the mock's merge.**
  - #1674 (`3544089e`) is a progress page.
  - #1673 (`1d965897`) adds 18 lines to `tests/RebarX.Core.Tests/CodeRoundingTests.cs`.
  - Neither touches a file of the mock's or anything the page draws.
- **R10-2 is done.**
  - `ZoneFillOf` (`modules/rebarx/mbi.rebarx.ui/RebarXContent.cs:981` at `b7248398`) makes Type and No. filled, read-only and closed to a paste when a type is chosen, so Q3's "at Type" is right.
  - Q3 and A's source both say "the grid's study". "W-S7" survives only inside quoted record text.
- **R10-4 is done.** The second dated note on -7971276235 is accurate. `8e3f7bae`'s message says main's run on the merge commit failed. `23c2a26b`'s message says the run crashed in Platform.Tests' x86 host.
- **R10-3 is done in three of its four parts** (R11-4).
- **#1626 on the page's questions.**
  - Q1's three wordings and their numbers hold.
  - Q2's 15 and 18 hold for #1132's columns (but see R11-5).
  - To confirm's placements hold: 10 rows under Design and code, 2 under Detailing and fabrication, 3 under Drawing sheet after Key plan piles, and no row there already moves.
  - The v26 Settings comparison stays fair. Its mock half shows Design and code's lower rows and Detailing down to Minimum spacers per level. #1626's box is not in its view, and no v26 item depends on it.
  - Every "Cut length rounding" on the page is inside a quote from the record.

### Findings

**R11-1, optional: round 10's record says #1626 changes, and shows its row in, every Settings picture. It changes 51 of 73, and its row is in 15.**
- **Where.**
  - `record/stage4-r10.md:3`: "main's #1626, which changes every Settings picture".
  - `:14`: "So Design and code has one row more and Detailing and fabrication one fewer, in every Settings picture."
  - `:18`: "Each Settings state shows #1626's row".
  - `:32`: "round 10 the 51 that draw Settings, #1626's row in each".
  - `docs/rebarx/pages/2026-12-22-1132-input-columns/README.md:26` at #1631's `9e22c8e6`: "#1626, whose box row now stands in every Settings picture".
  - The page quotes the sheet word for word under "The mock-up and its reference sheet", so the owner reads them too.
- **What the pictures show.**
  - 73 pictures draw Settings: 72 of the mock's, and v26's whole Settings page.
  - 22 of the 73 are byte-identical to round 9's:
    - in both themes, `blank-sheet` with its q1b and q1c, `refused-sheet` with its q1b, `problems-sheet`, `sheet-filled`, `notes-editing`, `blank-detailing` and `problems-detailing`;
    - `marked-settings-sheet`;
    - v26's whole page.
  - Of the 51 that changed, 15 show #1626's row, all from the top of Design and code. 13 show the box: `new-top` with its q1b and q1c, `problems-top`, `problems-top-before` and `old-top`, in both themes, and `marked-settings-top`. The two `loading` pictures show the row with the skeleton.
  - The other 36 changed only in three places: Detailing and fabrication's rows at the foot of the 1100 Design and code pictures, where that section lost its row; the row cut at the top of the Detailing and sheet pictures; or the scroll bar.
- **"In the pictures, but not #1132's"** (`stage4-r10.md:64`) names #1562's legend and #1602's editions, but not #1626's box, which 13 pictures draw.
- **Fix.**
  - In the next sheet, say: "51 of the 73 Settings pictures changed; #1626's row shows in the 15 that open Design and code from its top, its box in 13; the others changed where Detailing and fabrication lost its row, or only in the scroll bar."
  - Add "#1626's Round as the code says, a box" to "In the pictures, but not #1132's".
  - Word the README's line the same way.
- Axes 5 and 7.

**R11-2, optional: "Main has since merged only #1674" was not true when it was posted.**
- **Where.** `record/stage4-r10.md:5` (-7974188828, created 00:58:26Z) and `record/dispositions-r10.md:13` (-7974170255, created 00:57:41Z).
- **What fails.**
  - #1673 merged as `1d965897` at 00:31:09Z, before both posts.
  - #1631's own head `9e22c8e6` (00:59:20Z) merges `1d965897`.
  - The conclusion still holds: #1673 adds a test of #1626's rounding (`tests/RebarX.Core.Tests/CodeRoundingTests.cs`) and touches none of the mock's files.
- **Fix.** In the next sheet, write "Main has since merged #1673 (a test of #1626's rounding) and #1674 (a progress page), which touch none of the mock's files." Add a dated note to the two posts, or say in the next dispositions that they stay as written.
- Axis 5.

**R11-3, optional: the sheet says its line numbers are at `b7248398`, but 16 of them are still `614cb499`'s, which #1626's merge moved.**
- **Where.**
  - `record/stage4-r10.md:16`: "Line numbers are the mock's at `b7248398`, unless a line names another commit".
  - `record/make_stage4_r10.py:6`: "Every line number is found by its text at <head>". It finds three this way: `RebarXScenarios.cs`'s `pile-types`, `TypeFallbacks` and the box's return. The rest are copied from `stage4-r9.md`.
- **The stale cites, at `614cb499` and where the same text is at `b7248398`.**

| Sheet line | Cited | At `b7248398` |
|---|---|---|
| 70 | `TableRecord.cs:456` (`Tip`), `:492` (`ShowCellToolTips`) | `:463`, `:499` |
| 79 | `TableRecord.cs:532` (`GotFocus`) | `:544` |
| 81 | `TableRecord.cs:495` (`EditMode`), `:561` (`ReadOnly`) | `:502`, `:584` |
| 87 | `TableRecord.cs:982` (`Pasted`) | `:1095` |
| 94 | `TableRecord.cs:493` (`StandardTab`) | `:500` |
| 134 | `RebarXTables.cs:230`, `:233`, `:238` (appended last), `:308` (Platform) | `:234`, `:237`, `:242`, `:312` |
| 138 | `Inputs.cs:934-979` | `:959-1004` |
| 142 | `RebarXTables.cs:309` (On key plan) | `:313` |
| 144 | `RebarXTables.cs:305-306` (Cut-off, Toe) | `:309-310` |
| 149 | `RebarXSettings.cs:90` (Bottom cover's Source) | `:97` |
| 51 | `PileInput.cs:203` (Test pile) | `:205` |

- **What a reader finds.** At `b7248398`, `RebarXTables.cs:308` is `Number(PileTables.Y…)`, not Platform. `TableRecord.cs:982` is inside `FitColumns`, 113 lines above `Pasted`.
- **Still right.** `RebarXTables.cs:126-127`, `TableEditor.Input.cs:344`, and the `RebarXDerived.cs` cites, a file #1626 did not touch.
- **Already wrong before round 10.** `:72`'s `tools/gallery/Capture.cs:83` is a blank line at both commits; `WindowDpi` is read at `:85`.
- Each cite also names what it points at, so a reader can still find it. That is why this is graded optional, as R4-7, R5-7 and R6-4 graded stale cites.
- **Fix.** Have the maker find every cite by its text at the head, as it does for three, and fail when one is not found once. Or keep the inherited ones and mark them "at `614cb499`". Correct `Capture.cs:83` to `:85`.
- Axes 2 and 5.

**R11-4, optional: R10-3's fourth part is not done, and the dispositions say R10-3 is done.**
- **Where.** `$S/page-1132-r10/build.py:628` still ends the v26 item's sentence "…Test pile is out of view, as the Pile types picture shows; a scroll brings them in."
  - R10-3's fix said: "Have the v26 item say 'the picture below'."
  - `record/dispositions-r10.md:18-21` lists the other three parts under "R10-3, done", and `:3` says "Each is done".
- The new captions now tell the pictures apart, so the reader is less lost than in round 9. The sentence still points at one of four light Pile types pictures without naming it.
- **Fix.** Write "as the picture below shows" (the v26 Pile types comparison, whose mock half opens unscrolled), or name the picture. Or say in the next dispositions that the fourth part was left, and why.
- Axes 5 and 7.

**R11-5, optional: the old workbook drawn has #1626's column. The owner's workbooks do not, so they would list 16 warnings, not 15.**
- **Where.**
  - `tools/gallery/RebarXScenarios.cs:256` at `b7248398`: "old drops #1132's 18 columns". It drops them from today's new workbook (`:272`), which holds Round as the code says.
  - So `old-top` shows 15 warnings and the box ticked.
- **What a real old workbook does.**
  - A workbook made before #1626 merged (00:16:54Z today) has Cut length rounding and no Round as the code says.
  - Main reads any missing column with a warning, "The table has no column '…', so its cells are read as empty." (`platform/mbi.platform/Editing/TableReading.cs:89-102`).
  - At `2cbdb4b7`, nothing reads the old column in its place: `git grep` finds no "Cut length rounding" or `CutLengthRounding` left under `modules/rebarx`.
  - So such a workbook already shows main's one warning, and in the Developer build Q2 recommends it would open Settings on 16, 15 of them #1132's.
- **What the page says.**
  - Q2: "Settings then lists a warning for each of its 15 (the first picture…)".
  - The sheet's `old-top` line: "Settings lists 15 warnings, one per missing column".
  - Both are right for #1132's columns. The owner, opening his own workbooks, would count one more.
- **Fix.** Add one sentence to Q2 or to the `old-top` caption: "A workbook made before #1626, as yours are, also lacks Round as the code says, which main already lists: 16 warnings in all." Or say that the old workbook drawn is one made after #1626.
- Axes 4 and 5.

**R11-6, optional: the sheet's #1651 line is out of date, and one of its conflicts was main's.**
- **Where.** `record/stage4-r10.md:175`: "It shares `RebarXDerived.cs` and `tools/gallery/RebarXScenarios.cs`, and `git merge-tree` finds a conflict in each."
- **At `e0dae5d1`, the head the sheet read, it was true.**
  - `RebarXScenarios.cs` had two conflicts with the mock.
  - One was both sides adding scenarios at the same place: the mock's 1132 states and #1651's cage-row states.
  - The other was main's own: #1626's `OpenTakingData(…, CellValue? box = null)` against #1651's version of that method.
- **#1651 has since moved to `92f554c6`** (01:05:22Z) and merged main `2cbdb4b7`. Against the mock, `RebarXScenarios.cs` now merges clean, and only `RebarXDerived.cs` (`TypeFallbacks`) still conflicts.
- **The other heads.**
  - #1599 has moved too, to `81cbc734`, and still conflicts in `RebarXScenarios.cs`, as `:173` implies.
  - #1595's head `e72cda38` conflicts with the mock in `CuttingNoticeTests.cs`, `PileVectorTheories.cs` and `tools/rebarx/pile_model.py`, but each is a conflict with main (`2cbdb4b7` against `e72cda38`), not with #1132's code. The one file it shares with the mock's own change, `PileScheduleBuilder.cs`, merges clean.
- **Fix.** In the next sheet, name the heads read and say that #1651 conflicts in `RebarXDerived.cs` alone. The counts, 25 in 8, stand.
- Axis 10.

**R11-7, optional: the footer types main's SHA.**
- **Where.** `$S/page-1132-r10/build.py:679`: "…which holds main at `<code>2cbdb4b7</code>`…".
- **What fails.** The mock's SHA comes from `--mock`; main's is a literal. Neither the builder nor the number check ties it to anything; code is outside the check. If the mock merges main again, the footer goes stale without a failure. This is the same kind of thing as R10-3's typed size.
- **Fix.** Take main's SHA as an argument, as `--mock` is, or name it in a record file the builder reads.
- Axis 2.

### The eleven axes, on round 10's change
| Axis | Round 10's change |
|---|---|
| 1. References | The merge keeps main's box code as main wrote it. #1626's row follows #1556's design, main's. The mock's own references are unchanged, as is its delta over main. |
| 2. Values | Widths, cuts, capture counts and picture counts check against the captures and `measure.json`; the rebuild is byte-exact and its checks clean. R11-3, R11-7. |
| 3. Accessibility | The box is Windows' own check box. Its cut Source's tooltip cannot be reached by keyboard: main's, filed as #1528. Contrast was not measured again (not checked). |
| 4. States | Every state was captured again and settled. `loading` shows the box's row as the skeleton, and the old workbook draws the box ticked. R11-5. |
| 5. Honesty of the data | R11-1, R11-2, R11-3, R11-4, R11-5. |
| 6. The project's rules | No version and no release; the mock never merges; the record is quoted word for word, and `stage5.md` rebuilds from its parts; #1631 holds the page as built. |
| 7. Words | "Cut length rounding" is on the page only inside quotes. R11-1, R11-4. |
| 8. Smallest size | At 600 × 400, Design and code from its top now ends at Ring lap, and the box's Source is cut at both sizes; the sheet says so. |
| 9. Cost | The merge adds two lines of resolution and no mock code. |
| 10. Collisions | R11-6. #1665 merges clean with the mock; #1673 and #1674 touch none of its files. |
| 11. The profile's own axes | Native first: the box is Windows' own check box. Excel's thread: the merge adds nothing that runs there; a tick commits through the table as typing does, in main's code. |

### Not checked
- **The layout check.** Headless Edge returned empty pages (0 bytes) for all four runs of `layout_run.py`, on a copy of `$S/dry1132r11`: 1280 light, 720 light, 1280 dark, and 390 in an iframe. Round 10 saw the same. `checkLayout()` is left to the session, in the browser pane.
- **No live window or Excel.** I worked from the pictures and the code alone. The mock's code with the box was read, not run. R11-5's 16 warnings come from the code; I did not open an old workbook. Whether its Round as the code says label also takes the warning colour is not checked.
- **What #1626 does not draw here.** The box's other states (cleared, mixed, refused, disabled) and its contrast are #1626's own; I did not review them.
- **The 100 % and 200 % scales** (the gallery has no switch), and #1441's case.
- **Anything after round 10.** While this review ran, `$S/docs-1132` changed (01:14 to 01:20Z: `v26-check-1132.md`, Q3's zone tables, a Long values item). #1631 also moved from `9e22c8e6` to `0a3b5fa4` (01:20:40Z). Both are the session's next change and outside this scope. My rebuild and my #1631 comparison used round 10's state, taken before that change: my copy of the builder equals `$S/page-1132-r10/build.py`, and its record holds no `v26-check-1132.md`.
- **Commands outside the brief's list.** Besides `git show`, `git diff`, `git log`, `git grep` and `gh`, I used read-only `git merge-base`, `rev-parse`, `cat-file`, `ls-tree` and `ls-remote`. I ran `git merge-file` only on scratch copies in `$S/r11`. I also ran one `git fetch` of #1631's head: it can only have added objects and `FETCH_HEAD` to the shared repository. It changed no branch, no file in the worktree and no stash.

### Counts
- Must fix: 0.
- Should fix: 0.
- Optional: 7 (R11-1 to R11-7).
