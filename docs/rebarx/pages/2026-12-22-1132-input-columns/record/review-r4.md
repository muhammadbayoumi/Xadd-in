## #1132 step 3, stage 5 round 4: independent review of the mock-up at `df995a2b`

I did not draw this mock-up. I read the brief, the skill `mbi-design` (stage 5, eleven axes), the profile `.claude/mbi-design-profile.md`, and the record in `page-1132/record/`: stage123.md, answers.md, review-r1.md to review-r3.md, dispositions-r1.md to dispositions-r3.md (-7964026691) and stage4-r4.md (-7964027656). I read the mock's diff against main (`git diff origin/main...HEAD -- . ':!tests'`) and the files it changes, `build.py`, `measure.py`, `measure.json` and `shots.json`. I looked at the composed pictures and measured the raw captures in `cap4-1132-A`, `-B`, `-C` and `-Abefore` with small read-only scripts. I ran no build, gallery or test, opened no window and posted nothing.

Pixel numbers are raw capture pixels at 150 %. At 1100 the four columns run from x 530 to 1674 (1144 px). At 600 they run from 51 to 924 (873 px).

**In short**

- Round 3: F1 to F5 are fixed as dispositions-r3.md says, for every state the mock draws. F5's line numbers are half fixed: the class table still cites main's lines (R4-7).
- Rounds 1 and 2 still hold.
- New: no must fix, 3 should fix and 4 optional.
  - **R4-1.** Round 4's fit holds only while every list shows its first choice. A pick from Excel's list, Q1 A's other title, or a refused title moves Unit or Value. Sources that the record says stay whole are then cut, #1132's own among them, and Q1's costs leave this out. None of these states is drawn.
  - **R4-2.** A list in Unit can break before its "·", so the next line opens with the dot. This is drawn at both sizes and in both themes, and the code and the page say the opposite.
  - **R4-3.** The editor's paste reads the clipboard twice, with no guard. A busy clipboard makes a paste do nothing and say nothing. The grid refuses the same case with words.
- Each should fix sends the proposal back to stage 4, as round 3's did.

### 1. Round 3, finding by finding

| Round 3 | What the disposition says | Verdict | Evidence |
|---|---|---|---|
| F1 (should fix) | Unit is as wide as its widest piece that may not break. A single choice wraps at its spaces. Project is a long text. The widths are measured. | Fixed for every drawn state. It does not hold for states the mock does not draw (R4-1). | `measure.json`, and my own gridline search on the raw captures, give Column 224 (223 at 600), Value 208, Unit 168 and Source 544 / 274 under A, under C and with a project named. Under B they give Value 218, Unit 168 and Source 534 / 264. The gridlines are the same in Clay light and Clay dark (filled-design, sheet-filled, problems-sheet). Q1's other choice takes two lines under A ("PILE TYPE <type>", ink 130 px; "(TEST PILE)", 87 px; row 61 px), two under B (137 px and 52 px) and one under C (117 px). Project wraps within Value, three lines at 1100 (`settings-sheet-filled`), and no column moves. The cut Sources are the ones disclosed: at 600, Bar mass, Minimum lap, Longitudinal lap, Ring lap, Cover, Bottom cover, and Bars past zone change (ink 272 px in a 274 px column, drawn with "…"); at 1100, Longitudinal lap. #1132's own Sources are whole at both sizes; the widest is Verticality tolerance's, ink 236 px. |
| F2 (should fix) | A paste is read through `ClipboardBlock`. Only Project notes keep lines. `PasteReader` takes WM_PASTE and Shift+Insert. A single choice keeps plain spaces. `FindChoice` reads U+00A0 as a space. | Fixed as described. The new code has gaps: R4-3 (should fix), and R4-4, R4-5 and R4-6 (optional). | `TableRecord.cs:857-869` (`Pasted`), `:874-900` (`PasteReader`), `:189` (a single choice keeps its spaces), `ColumnSpec.cs:135` (`Lines`), `:164` (`FindChoice`), and RebarXTables' Notes column, which sets `lines: true`. |
| F3 (should fix) | Today's main is merged in, and #1534's rows and columns come first. | Fixed | `2f4f4258` (parents `e0c5d236` and `09ad5958`). `RebarXSettings.cs:98-99` (#1534's rows), then `:102-112` (#1132's). `RebarXTables.cs:240-241`, then #1132's from `:242`. `PileInput.cs` passes named arguments, so no value lands in the wrong place, and `PileScheduleBuilder.cs` keeps main's `MaxBarsPastZoneChange` beside the new `MaxDiameter`. Since the merge, main has moved to `6c42ab85` through #1566 and #1577, both docs only. `git diff 09ad5958 origin/main` on the mock's paths is empty. #1515 changed nothing under `Window/Table` or `Editing`. |
| F4 (optional) | Each row is measured against itself. | Fixed | `TableRecord.cs:772-792`. In `settings-problems-sheet`, the rows whose Unit takes two lines are 61 px tall (42 + 19) at both sizes. Pile tests' row grows, and the labels sit in the middle of their rows. |
| F5 (optional) | The page's words, the mock's line numbers, and `piles-platform` dropped | Mostly fixed. The class table still cites main's lines (R4-7). | `build.py:374` says the editor "wraps within it". The round 4 list's lines are right: `:745`, `:818`, `:180`, `:857`, `:874`, `ColumnSpec.cs:135` and `:164`. The keyboard walk's lines are right. `shots.json` holds 63 pictures and no `piles-platform`. |

**Rounds 1 and 2 still hold:**
- S7: Verticality tolerance's Source reads "The engineer; blank = 75, for 1:75".
- S8: Piling method has no Source; Over-casting and CSL tube projection read "Blank = 1000 mm".
- S9: Coordinate grid has no Source.
- S10: the headers read "Maximum spacer level spacing" and "Setting-out piles".
- N4: CRLF goes back to LF in `EndTyping`.
- N7: labels sit in the middle of grown rows.
- N8: the loading state is disclosed on the page (`build.py:385-388`).
- N10: the Drawing sheet line keeps today's words.
- N11: the Pile types line ends "0 (none) to 16".

### 2. New findings

#### Should fix

**R4-1. The widths hold only while every list shows its first choice. A pick from Excel's list, Q1 A's other title, or a refused title moves Unit or Value, and cuts Sources that the record says stay whole.** Axes 4, 5, 8 and 9.
- **Where:**
  - `TableRecord.cs:742`: Value counts a choice on one line (`cell.PreferredSize.Width`), and a choice in Value never wraps (`:778-780`).
  - `TableRecord.cs:188` and `:755-756`: a list in Unit joins its choices with no-break spaces, and Unit takes the widest whole choice (`Widest`, `:842-848`). The cap is at `:760`.
  - `TableRecord.cs:747-748` promises: "So a long choice costs its own row a line and no row its Source".
  - The sheet says, at `stage4-r4.md:12`: "No option moves Unit or Source".
  - The page states Q1's costs:
    - A's (`build.py:226`): "no column changes width".
    - B's (`:230-232`): 10 px "on every row".
    - The long-text section (`:370-371`): "a sentence or a title never moves a column".
  - dispositions-r3.md's F1 table says #1132's own Sources are whole at both sizes.
  - Every picture that shows Ring distribution shows it on "From top with bottom ring", and every picture shows Test pile title blank or on its first choice. No state draws another choice, A's other title, or a refused title.
- **What is wrong:**
  - Unit's 168 px comes from the lists' other choices as drawn: "Even with both ends ·" (ink 149 px) sets it.
  - When a pick moves a list's longer first choice into Unit, Unit takes that whole choice. A refused value makes Unit list every choice, with the same effect.
  - Under A, the other title shown in Value widens Value.
  - Either way Source pays on every row, as in round 3's F1, and neither the page nor a picture shows it.
  - Ring distribution is main's list. Picking from it moved nothing in round 3 only because round 3's Unit was 242 px.
- **Evidence:** worked out from drawn ink; the states themselves are not drawn.
  - *Calibration.* A cell needs its ink plus about 18 px. That is the fit's own measure: Bar sizes, ink 190 px, sets Value at 208, and "Even with both ends ·", ink 149 px, sets Unit at 168. A text is drawn whole while its ink is at most about the column's width less 12: in Value, ink runs from x 760 to 956 in a column from 754 to 962.
  - *Source inks,* from the A captures at 1100 (`settings-problems-top`, `-new-design`, `-filled-design`, `-new-detailing`):

    | Row | Ink, px |
    |---|---|
    | Bar mass | 437 |
    | Minimum lap | 286 |
    | Spiral lap | 244 |
    | Ring lap | 511 |
    | Cover | 289 |
    | Bottom cover | 400 |
    | Minimum clear spacing | 231 |
    | Bars past zone change | 272 |
    | Position tolerance | 203 |
    | Verticality tolerance | 236 |
    | CSL tube diameter | 203 |
    | Maximum spacer level spacing | 211 |

    At 600 the cap is (873 − 223 − Unit) / 2.
  - *What each state does:*

    | State (none of them drawn) | Value | Unit | Source at 1100 / 600 | Sources newly cut |
    |---|---|---|---|---|
    | As drawn: every list on its first choice | 208 | 168 | 544 / 274 | None. Longitudinal lap is cut at 1100 and seven are cut at 600, all disclosed |
    | Any option: Ring distribution set to Even with both ends or From top. Unit then shows "From top with bottom ring ·" (ink 178 + 7) | 208 | about 204 | about 508 / 238 | At 1100: Ring lap. At 600: Spiral lap, Minimum clear spacing and Verticality tolerance |
    | A: Test pile title set to its other title, one line in Value (ink 130 + 5 + 87) | about 240 at 1100; 241, the cap, at 600 | 168 | about 512 / 241 | At 1100: Ring lap. At 600: Spiral lap and Verticality tolerance; Minimum clear spacing within 2 px |
    | A: a refused title, such as one typed with the type's own name, the typing A's cost names. Unit shows both titles; "PILE TYPE <type> (TEST PILE) ·" is about 229 px of ink | 208; at 600, 201 (the cap), and Bar sizes wraps to two lines | about 248 | about 464 / 201 | At 1100: Ring lap. At 600: Spiral lap, Minimum clear spacing, Verticality tolerance, Position tolerance, CSL tube diameter and Maximum spacer level spacing: 13 cut, against 7 |
    | B: a refused title, such as one typed with straight quotes, the typing B's cost names | 208 | about 226 | about 486 / 216 | At 1100: Ring lap. At 600: Spiral lap, Minimum clear spacing, Verticality tolerance and Maximum spacer level spacing; Position tolerance and CSL tube diameter at the edge |
    | C: any title, picked or refused | unchanged | unchanged | unchanged | none |

  - Of the Sources newly cut, these are #1132's own: Verticality tolerance (in every state above), Position tolerance, CSL tube diameter and Maximum spacer level spacing.
  - B's other title picked is about 212 px on one line: Value goes from 218 to 212 and nothing is cut. Under C nothing moves.
  - So on Q1's page, only C's cost holds for every title the user can set.
- **Fix:**
  - Make the record keep the promise at `:747-748`: no pick moves a column.
    - In Unit, hold a choice together only when "choice ·" fits the width that the units, the words and the shorter choices set. A longer choice keeps its spaces and wraps at them, its row growing, as a single choice does now (`UnitOf`, `:189`).
    - In Value, let a choice wrap at its spaces as a text does, counted by its widest word.
  - Or, if the owner wants lists unbroken, size Unit from every choice of every list: about 248 under A, 226 under B and 168 under C. Then put that cost on the page; at 600 under A, it is round 3's F1.
  - Either way, draw these at both sizes: Ring distribution on Even with both ends, A's other title, and a refused title under A and under B. Then state Q1's costs from those pictures.

**R4-2. A list in Unit can break before its "·", so the next line opens with the dot. This is drawn at both sizes and in both themes.** Axes 2, 5 and 7.
- **Where:**
  - `TableRecord.cs:47` (`ChoiceSeparator = " · "`).
  - `:185-188` (`UnitOf`: "a list wraps only after a ' ·'") and `:746` (the same rule in `FitColumns`).
  - `:847` (`Widest` measures each choice with " ·" as one piece).
  - `stage4-r4.md:11`, and `build.py:372-374` ("a list's choices wrap after a '·'").
  - Pictures: `clay-light-settings-problems-sheet.webp` and its Clay dark twin, Setting-out piles' row.
- **What is wrong:**
  - The space before the dot is a plain space, so Windows may break the line there. `Widest` measures "choice ·" as one piece, but the drawn text does not keep it whole.
  - With the refused "All piles", Unit reads "Key plan piles · Project", and on the next line "· Type".
  - Ring distribution's "Even with both ends ·" / "From top" breaks after its dot only because that line happens to fill there.
- **Evidence:**
  - At 1100, in `cap4-1132-A/RebarX-clay-light-1132-settings-problems-sheet-1100x640.png`, the row runs from y 626 to 687. The first line's ink runs from x 968 to 1123. The second line opens with the dot at x 968-969, y 667, and "T" starts at x 975.
  - At 600, in `…-600x400.png`, the dot is at x 488-489, y 307.
  - Both Clay dark captures show the same dot in the same places.
- **Fix:** join a list's choices with a no-break space before the dot: U+00A0, then "·", then a space. A list then breaks only after a dot. `Widest` needs no change. Draw `settings-problems-sheet` again.

**R4-3. The editor's paste reads the clipboard twice, with no guard. A busy clipboard makes a paste do nothing and say nothing, and a clipboard emptied between the two reads deletes the selection.** Axes 6 and 11.
- **Where:**
  - The record: `TableRecord.cs:895`, inside `PasteReader.WndProc` (`:890-899`).
  - The grid's own paste:
    - `TableEditor.Input.cs:316-337`: `PasteFromClipboard` catches `ExternalException` and refuses on the cell with `_words.ClipboardBusy`. Its comment reads "never thrown on Excel's UI thread (Rule 6, #932 gate)".
    - `:339-347`: `ReadClipboard` reads once, because "a check first and a read after could find the text gone between them" (#979).
- **What is wrong:**
  - *A busy clipboard.* `Clipboard.ContainsText` and `Clipboard.GetText` throw `ExternalException` when another program holds the clipboard; that is the documented exception of the clipboard's reads.
    - `PasteReader` is a `NativeWindow`. WinForms' window callback catches an exception from its `WndProc` and hands it to `NativeWindow.OnThreadException`, which does nothing unless overridden ("When overridden in a derived class, manages an unhandled thread exception").
    - So the paste does nothing and says nothing, where the grid says why. Under a debugger, the callback lets the exception through on Excel's thread.
  - *The race.* The code checks, then reads. If the text goes between the two, `GetText` returns an empty string, and `SelectedText = ""` deletes what the user had selected.
  - Neither case has a state, words, or a line in the keyboard walk.
- **Evidence:** read from the code, from WinForms' documented clipboard exceptions, and from its reference source for `NativeWindow`. Not run.
- **Fix:**
  - Read once, through the grid's `ReadClipboard` (made internal), inside `try`/`catch (ExternalException)`.
  - On a refusal, leave the box as it is, and show the grid's `ClipboardBusy` words on the row, as `CheckTyping` shows a refusal (`TableRecord.cs:604-618`).
  - Add a busy clipboard to the UI PR's paste tests and to the walk.

#### Optional

**R4-4. Undo cannot take a paste back.** Axes 3 and 11.
- **Where:** `TableRecord.cs:895` (`_box.SelectedText = …`).
- **What is wrong:** WinForms' `TextBoxBase.SelectedText` setter replaces the selection and clears the box's undo buffer (`SetSelectedTextInternal(text, clearUndo: true)`: EM_REPLACESEL, EM_SETMODIFY 0, `ClearUndo`). Neither Ctrl+Z nor Undo on the box's menu can then take the paste back, as they can after a paste in main's box. Escape still drops the whole edit.
- **Evidence:** read from the code and the WinForms source; not run.
- **Fix:** `_box.Paste(text)`. `TextBox.Paste(String)` "sets the selected text to the specified text without clearing the undo buffer".

**R4-5. A tab cuts a one-value paste, and nothing says so.** Axis 6.
- **Where:** `TableRecord.cs:861` (`: block[0][0]`).
- **What is wrong:**
  - A paste into any value but Project notes keeps the block's first cell only. Two cells copied from Excel (C40, a tab, B500B) paste "C40", and the rest goes with no word. A text with a tab, from another program, loses everything after the tab.
  - The grid's editor pastes natively and keeps the tab. Outside its editor, the grid refuses a block that does not fit, with words (`PastePastLastColumn`).
- **Evidence:** read from the code; not run.
- **Fix:** refuse a block of more than one cell in a one-value editor, with words as the grid does past its last column, or keep the text with its tab. Add a test.

**R4-6. F2b's no-break space stops at `FindChoice`.** Axes 5 and 6.
- **Where:**
  - `TableRecord.cs:184`: `UnitOf` compares the shown text with each choice by plain equality.
  - `TableEditor.Record.cs:55-73`: `CommitTyped` writes `Typed(text)` as typed.
  - `TableRecord.cs:665-672`: the record shows the cell through `FormatCell`, as typed.
- **What is wrong:**
  - A choice pasted with no-break spaces passes the check (`ColumnSpec.cs:164`) and is written to Excel with its no-break spaces. This is F2b's own case: a choice copied from a list in Unit, or from a web page.
  - The record then shows the choice, and `UnitOf` finds no choice equal to it, so Unit lists every choice, the shown one too.
  - On Test pile title under A, that puts both titles in Unit: R4-1's refused-title widths.
- **Evidence:** read from the code; not run.
- **Fix:** let `UnitOf` find the shown choice through `spec.FindChoice`, or let the commit write a found choice in the list's own words.

**R4-7. Lines in the record that are out of date.** Axis 5.
- `stage4-r4.md:3` still names stage 5's second round (-7961105501) and its dispositions (-7961218563) as what this drawing answers. Line 1 says "after round 3's review". Round 3's review, its dispositions (-7964026691) and stage 4's third drawing are not named.
- `stage4-r4.md:5` says the line numbers are the mock's at `df995a2b`, but six class-table cites are main's from before the merge:

  | Row | The sheet cites | At `df995a2b` |
  |---|---|---|
  | 1 | `RebarXTables.cs:217` | Now the "40 bar diameters" comment. The "appended last" precedents are at `:230`, `:233` and `:238` |
  | 5 | `Inputs.cs:830-899` | The `…OrDefault` precedent is at `:746`; #1132's are at `:885-930` |
  | 9 | `RebarXTables.cs:241` | Now Length past zone change. On key plan is at `:306` |
  | 11 | `:239-240` | Now #1534's comment and Bars past zone change. Cut-off and Toe are at `:304-305` |
  | 16 | `RebarXSettings.cs:69-71` | Now the Sections doc comment. Bottom cover's Source is at `:90` |
  | 17 | `RebarXDerived.cs:88-91` | Now #1132's own CSL fallback. #1022's `SettingsFallbacks` is at `:95-98` |

- `stage4-r4.md:47` says the before run is at `df995a2b`. Its capture time, 21:59:38, falls before `df995a2b`'s commit at 22:00:25. That commit changes only the filled state's scroll target, which the before run does not draw, so no picture differs.
- `stage4-r4.md:151` and dispositions-r3.md:59 say #1377's part 2 is an unpushed commit.
  - It is now PR #1562: ready, not a draft, and stacked on #1519's branch.
  - It adds `FallbackKind.Derived` on main's `RebarXDerived.cs:80`, the line just before the CSL tube count fallback that the mock adds (`:82-90`). So the two conflict as text, and the CSL fallback will need a kind of its own.
  - The page's "in italics" (`build.py:359`) may change with #1377's looks.
- #1582 (opened 22:09, ready) is not in the collision list. It changes `Inputs.cs` and `PileScheduleBuilder.cs`.
  - Its hunks sit at least 6 lines from the mock's.
  - It adds a `PilePreferences` parameter that main's `PileInput.cs` does not pass, so the parameter is optional and the mock's named arguments are untouched.

### 3. Checked and found fine

- **The fit as drawn:**
  - `measure.json` agrees with my own gridline search on the raw captures.
  - `build.py:208-217` asserts that A, C and a named project match, and that B moves only Value and Source, by 10 px at both sizes.
  - The sizes are the same in Clay light and Clay dark for `settings-filled-design`, `settings-sheet-filled` and `settings-problems-sheet`.
- **The new state `settings-filled-design`:** #1534's first row is at the top. Its columns are the blank state's at both sizes. "One lap · Typed length" fits on one line in a 168 px Unit (ink to x 1123).
- **Q1's runs B and C:** they hold `settings-new-design` and `settings-blank-sheet`, light and dark. They were captured after `6060f12c`. The later commits, `1e702b8b` (Notes' lines flag and a rename) and `df995a2b`, change nothing those runs draw.
- **After a resize:** `OnClientSizeChanged` runs `FitColumns` (`:903-907`). A narrower record only wraps more and grows rows, so it cannot loop.
- **The editor's keys:**
  - Ctrl+V and the box's menu reach WM_PASTE, and Shift+Insert reaches WM_KEYDOWN; Insert is not a key the grid takes.
  - Enter, Shift+Enter and Ctrl+Enter add no line break. The box does not accept returns, and `DataGridViewTextBoxEditingControl` takes Shift+Enter only when the box is multiline and accepts returns.
- **The paste's reading:**
  - `ClipboardBlock` unquotes only an Excel-style quoted cell, and drops the line break that ends a copy.
  - Only Project notes set `Lines`. Project and Pile tests are long texts without lines, as the page says.
- **The no-break-space read:** `FindChoice` serves `TableReading.cs:226` and `:298` and the options' reading in `RebarXTables.cs`, as the disposition says.
- **The merge:**
  - Main merged in cleanly, as F3 above shows.
  - Open PRs on the mock's files are #1519 (draft, `TableRecord.cs`), #1562 and #1582; see R4-7.
- **Markers:** the seven marked states' markers match the sheet's marker table, element for element.
- **Contrast:** no colour is new in round 4. The wraps, the narrower Unit and the filled states use colours that round 2 measured, so there is nothing to measure again.
- **The loading state:** its columns differ from the loaded ones. Round 2 raised this as N8, and the page discloses it (`build.py:385-388`).

### 4. Not checked

- No window, gallery, build or test was run, by the brief.
- Paste, undo and key behaviour come from the code and from documented WinForms and Windows behaviour. None of it was tried.
- R4-1's numbers are worked out from drawn ink (about ±3 px). The states themselves are not drawn.
- Excel's own tables: they are checked in the coordinator's Excel pass.
- The built page's HTML: I read `build.py`, not its output.
- A screen reader.
