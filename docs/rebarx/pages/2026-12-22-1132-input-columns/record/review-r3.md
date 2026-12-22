**#1132 step 3, stage 5 round 3: the independent review of the mock-up at `e0c5d236` (2026-12-22)**

This review was read only. I read:
- the skill (`mbi-design`, stage 5 above all) and the project's design profile;
- the diff (`git diff origin/main...HEAD -- . ':!tests'`), round 3's own commits (`git diff f88795ac e0c5d236`) and the code they touch;
- the record: stage123, stage4, stage4-r2, stage4-r3, review-r1, dispositions-r1, review-r2, dispositions-r2, answers and the session's state note;
- the page builder `build.py`;
- the 126 captures, their marker sheets and the 59 composed images;
- Supabase's docs at the pin, and one public page, Microsoft's "Typography in Windows", to check row 24's quotation.

I built nothing, ran nothing, changed nothing and posted nothing. The only files I wrote are this one and some pixel helpers and crops in `scratchpad/review1132-r3/`.

**Where things are:**
- Repository paths are relative to `C:/Users/sapac/Desktop/Claude/Xadd-in/.claude/worktrees/hungry-kalam-719081`. Line numbers are the mock's, at `e0c5d236`, unless I name another commit.
- `build.py` is `C:/Users/sapac/AppData/Local/Temp/claude/s/136300653526/scratchpad/page-1132/build.py`.
- A picture called `<state>-1100` or `<state>-600` is the light-theme capture `RebarX-clay-light-1132-<state>-1100x640.png` or `-600x400.png` in `C:/Users/sapac/AppData/Local/Temp/claude/s/136300653526/scratchpad/cap4-1132-A/`, unless I name `cap4-1132-B/` or `cap4-1132-C/`.
- Pixel figures are in the captures' own pixels, at 150 %. A column's figures are the x of its gridlines.

**In short:**
- Round 2's thirteen findings, S11 and S13's note are fixed, or left as the dispositions say. Round 1's fixes hold.
- N1's fix has a price that the page does not count. Source gives Unit its width under Q1's A and B, and gives Value its width once a project has a name (F1).
- The editor takes no Return, but it takes the line break that a paste brings (F2).
- #1534 merged after the mock was drawn, into the place where #1132's Design rows go (F3).
- New findings: no must fix, 3 should fix and 2 optional. Each should fix sends the proposal back to stage 4.

## 1. Round 2, finding by finding

| Finding | Verdict | Evidence |
|---|---|---|
| N1 | Fixed | Each fit sets every Value and Unit cell's wrap from what the cell holds now, both ways (`TableRecord.cs:757-759`), so nothing is left from an earlier fill. A single choice is measured on one line (`:737`, `OneLine` at `:793-798`), and a list by its widest choice (`Widest`, `:801-807`). A choice's own spaces are no-break spaces (`:184`). A row grows when any of its cells wraps (`:761-772`). Test pile title's other choice is on one line under A, B and C, at both sizes and in both themes. Under A at 1100 its ink runs 968-1191 in a Unit of 962-1204. Under B at 600 the italic first choice ends 4 px before Value's gridline, and the other choice is whole in Unit. In every light capture of the record, under A, B and C at both sizes, no Value or Unit text is cut: the tightest ends 4 px before its gridline. `build.py:203-206` drops the wrap from A's cost and gives its typing cost. Row 23 is corrected (`stage4-r3.md:134`). What the fix costs Source is F1. |
| N2 | Fixed | "8, 10, 12, 16, 20, 25, 32, 40" is one line at both sizes: its ink runs 759-949 in a Value of 754-962 (`settings-problems-top-1100`), and 279-469 in 274-478 (`-600`). Pile tests and Project notes carry `longText: true` (`RebarXTables.cs:227`, `:246`). In every light `settings-*-600` capture, read row by row, the only values that wrap are those two and Project. |
| N3 | Fixed | `settings-sheet-filled` and `settings-notes-editing` are drawn at both sizes in both themes (`RebarXScenarios.cs:151-156`). At 1100 the six notes take eleven lines, and their row is 241 px. |
| N4 | Fixed for typing; a paste is F2 | `ShowEditor` sets `AcceptsReturn = false` (`TableRecord.cs:579`). DataGridView sets AcceptsReturn and Multiline from the cell's wrap in `InitializeEditingControl`, before `EditingControlShowing`, and nothing sets it back. So Enter and Shift+Enter reach the grid, which keeps the value. EndTyping fits the record again (`:625`). F2 opens the editor with the caret at the end. The editor's lines now end in CRLF, so Up and Down move between a note's lines, as the walk says. The walk adds Shift+Enter, Up and Down, F2 and the fit after Enter (`stage4-r3.md:63-71`). The selection is called the picture's device (`stage4-r3.md:35`; `build.py:56`, `:345-346`). |
| N5 | Fixed | `build.py:246-251` names the switch on every surface (a new workbook, the window and the warnings), the tests both ways, and your Developer build (`use-addin -Dev`), where A looks like B. It also names the workbooks a release build makes before then. |
| N6 | Fixed | `build.py:365-368` gives the coordinator's Excel pass on the UI PR, and each description line with its length: Settings 943 characters, Pile types 373, Piles 412. |
| N7 | Fixed | `TableRecord.cs:768`. In `settings-sheet-filled-1100` the Project row is 61 px, against 42. Its two lines start 15 px below the top gridline and end 11 px above the bottom one, as the text of a one-line row does (16 and 11). Its label sits 25 and 21 px from the edges. Pile tests in `settings-problems-design-1100`: the row is 121 px, its value 15 and 11 px from the edges, its label 55 and 55. |
| N8 | Fixed | `stage4-r3.md:36`; `build.py:60` and `:354-357`. |
| N9 | Done as the dispositions say | `old-piles` is drawn: Platform blank, with no mark (#1531). #1548 is named (`build.py:373-374`). Q2's text states the old workbook as a fact (`build.py:271-276`). |
| N10 | Fixed | `RebarXSettings.cs:36` holds main's line (`:33` at `0009a1c4`), and marker 1 of `marked-settings-sheet` says so. The page itself calls that line untrue of Key plan piles and of the new Setting-out piles (`build.py:326-327`). The later words wait until the sheet prints the rows, so that gap belongs on #755 or in an issue of its own, where it cannot be lost. |
| N11 | Fixed | `RebarXTables.cs:263`. Its 16 is typed, where the rule's other numbers are read from the core. The comment and the session's state note say the core PR moves `MaxCslTubes` (`PileScheduleBuilder.cs:33`) to PileTables; the UI PR should then read it from there. |
| N12 | Left, as the dispositions say | V-01 refuses a time, and the units sentence says "typed as N" (`RebarXTables.cs:175-176`). |
| N13 | Fixed | `stage4-r3.md:58`. |
| S11 | Fixed with N1 | A's cost is its typing cost, and B's its quotes (`build.py:203-211`). What both say about Source is F1. |
| S13's note | Fixed | `build.py:377-380`. |
| Round 1's fixes | Hold | M1: every #1132 state opens through `Open1132` (`RebarXScenarios.cs:111-157`), and `old-piles` shows Add pile and Export PDF. S3: nothing in Value is cut (N1's row). S7: "The engineer; blank = 75, for 1:75" is whole at 1100 (`settings-editing-1100`). S8: Piling method has no Source, and Over-casting and CSL tube projection say "Blank = 1000 mm" (`old-design-600`). S9: marker 5 of `marked-settings-sheet`. S10: "Maximum spacer level spacing" is whole in Column at both sizes. O2: the toes −21.00 and −17.00 (`old-piles`). S6: #1527 is on the page (`build.py:370`). S12: see F3. |

## 2. New findings

### Should fix

**F1. Source pays for Q1's long words and for a project's name, and neither the page nor a picture shows how much.** Axes 3, 4, 5 and 7.

- **Where:**
  - `platform/mbi.platform/Window/Table/TableRecord.cs:720-741`:
    - Unit takes each single choice on one line, however long it is.
    - Value takes every value except the two long texts, up to half of what Column and Unit leave.
    - Source takes the rest.
  - Q1's costs (`build.py:203-211`), and the sheet's account of them (`stage4-r3.md:11`).
  - The long-text section of the page (`build.py:338-349`).
  - Pictures:
    - `settings-editing-1100` and `-600`;
    - `settings-new-detailing-600`;
    - `settings-sheet-filled-1100`;
    - Q1's three pictures: `clay-light-settings-blank-sheet.webp`, `-q1b` and `-q1c`.
- **What is wrong:**
  - **Q1's words.** Unit is 242 px under A, for "PILE TYPE <type> (TEST PILE)", 211 under B and 168 under C.
    - At 600, Source is 204 px under A, 221 under B and 274 under C. Round 2 had 253.
    - Of the record's 21 Sources, 13 are cut under A, about 9 under B, and 6 under C.
    - Four of A's 13 are #1132's own: Position tolerance, Verticality tolerance, CSL tube diameter and Maximum spacer level spacing. Each loses the end of what a blank takes: "The engineer; blank = 75 …" and "The engineer; blank = 75, …" (`settings-editing-600`), and "The detailer; blank = 2400…" (`settings-new-detailing-600`).
    - At 1100, Source is 470 px under A, 491 under B and 544 under C. Round 2 had 535. So Ring lap's Source is cut under A and B, and whole under C (it is cut in `settings-editing-1100`). The page and the sheet say the cut happens "at the smallest size".
    - The keyboard cannot reach a cut Source (#1528). Under the recommended option, it loses 7 more Sources at 600 than under C.
  - **A project's name.** Project is not long text, so its name counts toward Value, up to the cap. The state's 65-character name puts Value at its cap in every section.
    - Under A at 1100, Value and Source are then 339 px each (`settings-sheet-filled-1100`: 754, 1093, 1335, 1674), against 208 and 470 with a blank name.
    - So four Sources are cut at 1100 under every Q1 option: Bar mass, Longitudinal lap, Ring lap and Bottom cover. With a blank name, 2 are cut under A and B, and 1 under C.
    - A workbook in use has a name, but every Design and Detailing picture has a blank one. So no picture shows the Source that a real workbook gets.
    - The page says "a sentence never moves a column" (`build.py:343-344`). A title does, and the page does not say so.
  - **What the owner sees.** Q1's three pictures show the Drawing sheet section, whose rows have no Source, and the short Sources at the end of Detailing. Not one Source differs between the three pictures. The page gives no count.
  - How wide Unit and Value may grow is a question of how the interface behaves. By the skill's stage 6, the study answers it and the owner reviews the answer. Here the answer is left inside Q1's costs, as N1 found in round 2.
- **Evidence:**
  - Gridlines in the light captures:
    - A at 1100: 754, 962, 1204, 1674; A at 600: 274, 478, 720, 924.
    - B at 1100: 972, 1183; B at 600: 492, 703.
    - C at 1100: 962, 1130; C at 600: 482, 650.
  - A's dark captures give the same gridlines, in every state I measured.
  - I measured each Source's width from its ink where it is drawn whole, and set the rest in the same font (Microsoft Sans Serif at 16.5 px). The two agree within 1 %: Bar mass is 435 px set and 439 drawn, and Cover is 294 and 291.
  - A Source has its column less 6.5 px for its text, calibrated on the drawn cuts.
  - Cut at 600 under A, with 197.5 px of room:
    - Steel density's "Nominal density of steel bars", 202 px;
    - Bar mass, 435; Minimum lap, 285;
    - Longitudinal lap, 666; Spiral lap, 242; Ring lap, 509;
    - Cover, 294; Bottom cover, 404; Minimum clear spacing, 234;
    - Position tolerance, 204; Verticality tolerance, 234; CSL tube diameter, 204; Maximum spacer level spacing, 212.
  - Cut at 600 under C, with 267.5 px of room: Bar mass, Minimum lap, Longitudinal lap, Ring lap, Cover and Bottom cover.
- **Fix:**
  - The study settles Source's share and draws it, before Q1 is asked. There are two ways:
    - (a) Bound Unit as Value is bounded: no wider than its units and its lists' widest choice. A single choice wider than that wraps at its own spaces, and its row grows. Rows now grow, so round 2's N1 does not come back; but check where each wording breaks. Q1's A then costs one row of two lines, and no Source.
    - (b) Keep a single choice on one line, and put the counts on the page.
  - Decide whether Project counts toward Value: mark it as long text, or keep it and say so.
  - On Q1, give each option's Source in numbers: the Sources cut at 600 and at 1100, with a blank name and with a named project. Draw Design or Detailing at 600 for each option.
  - Draw Design and Detailing at 1100 with the Drawing sheet's texts filled in.
  - Correct "at the smallest size" (`build.py:205-206`, `:210-211`; `stage4-r3.md:11`) and "a sentence never moves a column" (`build.py:343-344`).

**F2. Through the clipboard, the record's editor now takes characters that nobody sees.** Axes 3, 5 and 6.

- **(a) A paste brings its line break.**
  - **Where:**
    - `TableRecord.cs:577-583` (ShowEditor); `:611` and `:616` (EndTyping).
    - `:639` and `:757`: every text value wraps, so its editor is DataGridView's multi-line box.
    - `TableEditor.Input.cs:234`: a text column keeps its text as typed.
  - **What is wrong:**
    - `AcceptsReturn = false` stops the Return key only. A multi-line Windows edit box takes every line break that a paste brings.
    - Excel puts a copied cell on the clipboard with a line break at its end, and it quotes a cell that holds a line break. The platform's own reading of Excel's clipboard deals with both (`ClipboardBlock`, `TableEditor.Input.cs:245-250`). The record's editor takes the clipboard as it is: `TableRecord.cs` has no paste of its own.
    - So F2, Ctrl+V of a copied "C40", then Enter writes "C40" and a line feed to Excel. EndTyping turns the CRLF into LF (`:611`), and `Typed` keeps it.
    - This reaches every text value: Concrete grade, Slump, Steel grade, Piling method, Pile tests, Bar sizes, Project, the three names and the notes.
      - A two-line text pasted into Project keeps its break. The core trims only the ends (`PileInput.cs:271`), so the title block gets it.
      - A copied Project notes cell comes in whole, inside Excel's quotes. On main it comes in as its first line, with Excel's opening quote. That is wrong too, so the fix belongs to the record's paste.
    - A trailing line feed shows nowhere, in the record or in Excel, so nothing tells the user.
    - Main's editor is one line, because the record's cells do not wrap there (`TableEditorColours.cs:228`, applied at `TableRecord.cs:204`). A one-line Windows edit box pastes up to the first line break, so a copied "C40" arrives as "C40".
    - So two claims hold for typing, and not for paste: the dispositions' "this keeps main's behaviour", and the page's "No value takes a typed line break in the window … as today" (`build.py:346-347`).
  - **Fix:**
    - Read a paste into the record's editor as the grid reads one (`ClipboardBlock`): one cell, unquoted, without its final line break.
    - In a column that is not long text, keep no line break: stop at the first, as main's box did.
    - Add the paste to the keyboard walk, and a test that pastes "C40" with Excel's line break.
- **(b) A choice copied from Unit is refused.**
  - **Where:**
    - `TableRecord.cs:184`: UnitOf puts U+00A0 into the cell's value.
    - `ColumnSpec.cs:154-157`: FindChoice.
    - The record's grid copies a cell with Ctrl+C: CellSelect at `TableRecord.cs:467`, and no ClipboardCopyMode is set.
  - **What is wrong:**
    - Unit shows the other choices so that the user knows them, and Ctrl+C copies one with its no-break spaces.
    - Pasted into Value's editor or into Excel, it is none of the choices. FindChoice trims the ends and compares by ordinal, so a U+00A0 inside a choice does not match its space.
    - The refusal then quotes a text that looks exactly like the choice.
    - In round 2, the Unit cell held plain spaces, so this is new.
  - **Fix:** either of these:
    - keep U+00A0 out of the copied text, by overriding `RecordGrid`'s clipboard content;
    - or let FindChoice read U+00A0 as a space. FindChoice is the one rule for choices, and a text pasted from a web page brings the same character.
- **Evidence:**
  - From the code and DataGridView's reference source. Nothing was run, as the brief asks.
  - That a one-line edit box cuts a paste at its first line break is the Windows edit control's known behaviour. I have not tried it here.

**F3. #1534 merged after the mock was drawn, into the place where #1132's Design rows go.** Axes 10 and 5.

- **Where:**
  - `modules/rebarx/mbi.rebarx.ui/RebarXSettings.cs:93-105`: the mock's ten Design rows, after Embedment.
  - On main at `0009a1c4`, `RebarXSettings.cs:92-96`:
    - Embedment;
    - then "Bars past zone change", whose Source is "Default: the design drawing's zone end";
    - then "Length past zone change".
  - `stage4-r3.md:143`, which says #1534 is "open; the coordinator holds its merge".
  - Every Design picture.
- **What is wrong:**
  - #1534 merged as `0009a1c4` at 21:09 (+03:00). That is 17 minutes after the mock's head `e0c5d236` (20:52), and after its captures.
  - Its two rows take the place where the mock puts #1132's Design rows. Both changes also add Settings columns at the end of the table (main's `RebarXTables.cs:207-212`).
  - So every Design picture shows a section that main no longer has. Nothing decides the order of the twelve rows after Embedment.
  - The merge changes five of the mock's files: `Inputs.cs`, `PileScheduleBuilder.cs`, `PileInput.cs`, `RebarXSettings.cs` and `RebarXTables.cs`. The core PR and the UI PR will meet them.
  - Its Source is about 271 px wide. At 600 it is cut under A and B, and under C by about 3 px. F1's counts must include it.
- **Evidence:**
  - `git log --first-parent origin/main`: `0009a1c4`, "Merge pull request #1534".
  - `git diff --stat 0009a1c4^1 0009a1c4` on the mock's files.
  - `git show origin/main:modules/rebarx/mbi.rebarx.ui/RebarXSettings.cs`.
- **Fix:**
  - Rebase the mock on today's main.
  - Place #1132's ten Design rows against #1534's two, and say why under "Where each value goes".
  - Capture the Design states again.
  - Update the collisions:
    - #1534 has merged.
    - #1519 and #1515 are still open.
    - Main has changed nothing in `platform/mbi.platform/Window/Table/` or `platform/mbi.platform/Editing/` since the mock's base.

### Optional

**F4. A section whose rows all wrap does not grow.**
- **Where:** `TableRecord.cs:762-768`.
- **What is wrong:**
  - The height of one line is taken as the section's shortest row (`preferred.Min()`), and a row grows only when it is taller than that.
  - In a section of one row that holds a wrapped text, or in one whose every row wraps, no row is taller than the shortest.
  - So each row keeps the template's 42 px, and its text is clipped with no "…".
- **Evidence:**
  - This is from the code. Each of RebarX's three sections holds a row of one line, so no picture can show it.
  - The record is the platform's, so the next module that calls ShowAsRecord with a short section can show it.
- **Fix:** take the height of one line from the font and the cell's padding, not from the section's rows.

**F5. Small inaccuracies on the sheet and the page.**
- **The editor does not wrap exactly as its cell does.**
  - At 1100, the cell breaks the first note after "levels", and the editor breaks it after "levels in" (`settings-sheet-filled-1100` against `settings-notes-editing-1100`). At 600 they agree.
  - "wraps as its cell does" (`stage4-r3.md:65`) and "wrapped as the cell is" (`:39`) could say "wraps within the Value cell".
- **Cited lines.**
  - The walk cites `TableRecord.cs:506`, `:471`, `:535`, `:469`, `:432` and `:468`. Those are main's lines at `56112f8b`. In the mock they are `:508`, `:473`, `:537`, `:471`, `:434` and `:470`.
  - The classes' precedent lines, such as row 16's `RebarXSettings.cs:69-71`, are right at `56112f8b`, but not on today's main, where Bottom cover's row is at `:87`.
  - Name the commit the lines are read at.
- **One picture twice.**
  - `piles-platform` is `piles` byte for byte, at both sizes and in both themes: the table fits, so the scroll moves nothing.
  - Drop it, or say so in its caption (`build.py:52`).

## 3. Checked and found fine

- **The fit after a resize.** I checked this from the code. It is not drawn, since each size is a new window.
  - `OnClientSizeChanged` refits (`TableRecord.cs:810-814`).
  - Each fit sets every cell's wrap and every row's height again, from what the cells hold and from the template. So a window resized to a size looks like one opened at that size.
  - Nothing depends on an earlier fill: round 2's leftover WrapMode is gone.
  - Value is now at its cap at 600 under A, and at 1100 once a project has a name, so a change in the client's width moves Value. But Settings is taller than its viewport at both sizes. So the page's scrollbar never comes and goes, and the fit cannot oscillate.
- **Lists in Unit.**
  - Under C at 1100, Ring distribution's Unit wraps to "Even with both ends ·" and "From top". It breaks only after the "·". Its row grows to 61 px, and its value sits in the middle (`cap4-1132-C/RebarX-clay-light-1132-settings-blank-sheet-1100x640.png`, rows 324-385).
  - Under A and B, Unit is wide enough to keep every list on one line.
- **Both themes.** In A's dark captures, the gridlines are those of the light ones at both sizes. I checked new-design, sheet-filled, problems-design, notes-editing, editing, old-top and loading.
- **The long-text mark.**
  - `ColumnSpec`'s new `longText` is false unless a module sets it, so no other table changes. Only Pile tests and Project notes set it.
  - Nothing else decides a record cell's wrap. `WrapMode` is set only in the grids' default (`TableEditorColours.cs:228-229`) and in `TableRecord.cs`.
- **The editor.**
  - An unchanged value commits nothing. ShowEditor turns Excel's LF into the box's CRLF, EndTyping turns it back, and `:616` compares the result with the text the cell showed.
  - `ProjectNotes.Lines` splits on LF, CR and CRLF (`ProjectNotes.cs:21-41`), so the sheet prints the same notes whichever the cell holds.
  - The editor opens inside the Value cell at both sizes, and no column moves (`settings-editing`, `settings-notes-editing`).
- **The new states.**
  - `settings-sheet-filled`, `settings-notes-editing` and `old-piles` are drawn at both sizes in both themes, and each capture was settled.
  - `old-piles` shows Platform blank with no mark, as #1531 says.
  - The sample texts are called samples.
- **Q1's B and C runs** were captured at `e6175f94`. Round 3's last commit changes only the editor's line breaks and the filled state's row, and neither is in `settings-blank-sheet`. So the runs stand for `e0c5d236`.
- **Contrast.**
  - Round 3 changes no colour, brush or theme (`git diff f88795ac e0c5d236`).
  - The one colour pair the new states show is the notes editor's selection: Windows' Highlight, white on (0,120,215), 4.4989:1 in both themes. It is main's, as round 2 measured on `settings-editing`.
  - A grown row draws the same colours as a row of one line.
- **Classes.**
  - Each marker sheet matches the table (`markers.md` against `stage4-r3.md:80-106`). No row is R.
  - The S rows' Supabase lines hold what they are cited for: `copywriting.mdx` `:40-47`, `:49-62`, `:140-145` and `:231`; `page-section.mdx:16-31`; `table.mdx:57-61`.
  - Row 23's `.claude/mbi-design-profile.md:175-180` is D16.
  - Round 2 could not check row 24's Windows quotation. It is on Microsoft's "Typography in Windows" (updated 2026-07-14), under "Clipping and ellipses": "Clip text, and wrap if multiple lines are enabled." The same page prefers ellipses where a container is not well defined. A record cell, with its gridlines, is well defined.
- **Native-first.** The fit uses DataGridView's own wrap, row heights and editing box, and draws nothing of its own.
- **Collisions other than #1534.**
  - #1519 and #1515 are still open.
  - #1497's `621d2590` builds Bar mass's Source from the density, in the same words, as the sheet says.
- **Not #1132's.** The italic first choice of a blank option and the rule's italic count are main's (rows 17 and 18). The Windows page above leaves italic out of the type ramp. That is a question for the platform, not for this change.

## 4. Not checked

- These are not drawn (`stage4-r3.md:51-58`), so I could not check them: 100 % and 200 %, Excel's tables, tooltips and right-to-left text.
- I checked the keys, the paste and the resize from the code and DataGridView's reference source only. Nothing was run, as the brief asks.
- The Design and Detailing sections have no pictures under B and C, or with a named project. F1's Source widths for them are computed from the measured columns.
- Fluent's table page (round 1's S1) is still not compared.
