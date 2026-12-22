## #1132 step 3, stage 4 again: the mock-up after round 4's review

This is mbi-design's stage 4, drawn again after stage 5's fourth round (-7965342838). Its dispositions are -7966465997. The earlier rounds' reviews are -7958190804, -7961105501 and -7963381028, with their dispositions -7958658008, -7961218563 and -7964026691. Stages 1 to 3 are -7955014568. Stage 4's earlier drawings are -7956352109, -7959289881, -7961738822 and -7964027656.

**The mock: `mock/1132-step3-columns` at `0a81c0a5`.** It never merges. It holds today's main, `258718ad`, merged in as `8cbba13e`. Since `09ad5958`, main has gained #1519 (each kind of value in its own look, in the grid and the record: a blank option's first choice shows in italics with its «↓»), #1584 (the core's zone marks, in `PileScheduleBuilder.cs` and `Results.cs`) and documentation pages. The vectors are main's; the mock never changed them. Line numbers are the mock's at `0a81c0a5`, unless a line names another commit.
- **Round 5 changes** (round 4's dispositions):
  - **R4-1:** no pick and no refused value moves a column.
    - Unit's width comes from the table's columns, never from the values shown (`TableRecord.cs:804`): every unit on one line, every list's other choices whole as a new project shows them, and every word of every choice.
    - A list's choice wider than that, such as its first, which Unit shows only after a pick or a refusal, keeps its spaces and wraps at them, and its row grows (`UnitOf`, `:185`; `:828`).
    - In Value, a choice counts as its first: upright as a new project types it, or in italics with its «↓» as a blank shows it since #1519 (`:791`, `FirstChoice` at `:935`), and a choice wraps at its spaces when it is wider (`:856`).
    - New states draw it: `settings-picked-detailing`, `settings-picked-sheet` and `settings-refused-sheet` (rows made by `Picked`, `tools/gallery/RebarXScenarios.cs:468`), under every option, at both sizes.
  - **R4-2:** a no-break space holds each list's dot to the choice before it (`ListEnd`, `TableRecord.cs:52`), so a list breaks only after a dot.
  - **R4-3:** the paste reads the clipboard once, through the grid's own read (`TableEditor.ReadClipboard`, `TableEditor.Input.cs:344`, now internal). A clipboard another program holds refuses the paste on the row, with the grid's words, and is never thrown (`RefusePaste`, `TableRecord.cs:643`).
  - **R4-4:** the paste goes in through `TextBox.Paste` (`:1010`), so the box's undo takes it back.
  - **R4-5:** a one-value paste keeps the block's first row whole, its cells apart by a tab, as main's one-line box did (`:958`).
  - **R4-6:** Unit finds the shown choice as the core does, through `FindChoice` (`:191`).
  - **R4-7:** the record's lines are brought up to date: this sheet's head, the class table's citations, the collisions.
  - The earlier rounds' changes stay.
- **Switches:** as before.
  - MBIX_Q1 draws Q1's three wordings (A by default).
  - MBIX_1504=before keeps today's fit.
  - MBIX_DUMP writes the page's words, read from the code, to `model-1132.json`.
  - MBIX_ONLY keeps the states that hold it, or one of its parts between "|".

**The pictures.** The gallery ran at 150 %, in Clay light and Clay dark, on the host path. Each image shows 1100 × 640 and 600 × 400 side by side: the profile's typical and minimum sizes. There were 162 captures, each one settled, composed into 77 images, and each image was looked at once.

| State | What it shows |
|---|---|
| `settings-new-design`, `-detailing`, `-sheet` | A new project's row, each starting value written in (row 6) |
| `settings-blank-…`, three states | Every new value blank. A number shows nothing, and its Source says what a blank takes. An option shows its first choice in italics, with its «↓» since #1519 (row 17). |
| `settings-problems-top` | The platform's list above the sections: "1:75" is typed as text in Verticality tolerance, and "All piles" is a value Setting-out piles' list does not hold. |
| `settings-problems-design`, `-detailing`, `-sheet` | V-01 refuses a CSL tube diameter of 5 mm (its range is 10 to 200). The longest text, a Pile tests line of 122 characters made for this state, wraps in Value, and its row grows. |
| `settings-editing` | The editor open on that Pile tests line, wrapped in the Value cell. Its text is selected only so that the picture shows the editor's extent; F2 puts the caret at the end. Opening it scrolls the row into view. |
| `settings-loading` | The platform's loading state, which the host does not use today. The values and units show as the skeleton, the new rows with the rest, and the Sources show. |
| `old-top`, `old-design`, `old-pile-types`, `old-piles` | A workbook made before #1132. Settings lists 15 warnings, one per missing column (their words are filed as #1548), and labels its 15 new rows in the warning colour. Pile types and Piles show their missing columns with no mark (#1531). A blank CSL tube count shows the rule's count. |
| `settings-sheet-filled` | The Drawing sheet's own texts filled in at real lengths, on a new project's row. The texts are samples made for the state: a project name of 65 characters, three names, and six notes, one per line as Excel keeps them. The notes wrap, and their row grows by a line per note. Project is a long text, so its name wraps within Value and moves no column. |
| `settings-notes-editing` | The editor open on those notes, one note per line, wrapped within the Value cell. |
| `settings-picked-detailing` | A new project's row with Ring distribution on Even with both ends: Unit lists From top with bottom ring, wider than Unit, which wraps at its spaces, and From top. |
| `settings-picked-sheet` | The same row's Drawing sheet: the Test pile title on its other choice, which wraps in Value where it is wider than Value. |
| `settings-refused-sheet` | The title typed as Q1's option says a user may type it, which the list refuses: the first title with the type's own name, P3, under A; with straight quotes under B; its first two words under C. Unit lists both titles. |
| `settings-filled-design` | Design and code with the Drawing sheet's texts filled in, from #1534's first row: its two rows, then #1132's ten. Its columns are those of a blank name (measured above). |
| `pile-types` | P1 is Ø1200 with a blank CSL tube count: 4, in italics. P2 types 0. P3 types 6 and Test pile Yes. P4 is Ø1500 with a blank count: 5, in italics. P4 is made for this state, to show the rule above its minimum. |
| `pile-types-problems` | P1's Diameter is typed "1200 mm"; P2's CSL tube count is 20, where the most is 16; P3's Test pile is "Yse". P4's Diameter is blank and P5's is 12000 mm, above V-01's 10000: neither shows a count. |
| `piles` | Platform comes after Cap: 0.50 on A-01 to A-03, blank on B-01 and B-02. |
| Q1's B and C | `settings-blank-sheet`, `settings-new-design`, `settings-picked-sheet` and `settings-refused-sheet` with the other two wordings |
| Before #1504 | `settings-problems-top` and `-design` with today's fit: at 1100 Source is gone; at 600 the numbers are pushed past the edge. |
| `marked-…`, seven states | Clay light only: the markers below |

All four runs are at `0a81c0a5`, after the merge of main.

**Measured** (`measure.py` on the Clay light captures, in their own pixels at 150 %): in Design and code, options A and C and a named project agree. Value, Unit and Source are 209, 168 and 543 px at 1100, and 209, 168 and 273 px at 600. Under B they are 237, 168 and 515, and 237, 168 and 245. Each option's Drawing sheet with its other title picked, and with a title it refuses, has the same columns as its Design and code, and so has Detailing with Ring distribution on its second choice: no pick and no refused value moves a column. Under A and C, by round 3's text widths (-7963381028), the Sources cut at 600 are the six round 3 found under C (Bar mass, Minimum lap, Longitudinal lap, Ring lap, Cover, Bottom cover) and #1534's Bars past zone change; at 1100, Longitudinal lap; #1132's own are whole at both sizes. Under B, three more are cut, as its pictures show beside A's: Spiral lap's and Verticality tolerance's at 600 (`settings-loading`, `settings-new-design`), the latter one of #1132's own; and Ring lap's at 1100 (`settings-loading`). These two loading captures under B are measurement only and go on no page.

**In the pictures, but not #1132's:**
- **The sidebar's count.** It shows 4 pile types where P4 is in (the Pile types states), 5 with P5, and 3 elsewhere.
- **P4 and P5's other marks.** They are made for the Diameter cases and have no zones and no piles, so the core also marks their Type (Z-02, a type with no zones) and their Pile count (P-03, a type with no piles).

**Not drawn, and why:**
- **Tooltips.** A scripted hover does not open them reliably, so their words come from the code. A text value no longer needs one, as it wraps. A value with a problem shows the problem (`Tip`, `TableRecord.cs:453`). A cut Source shows its whole text in DataGridView's own tooltip (`ShowCellToolTips`, `TableRecord.cs:475`). The keyboard cannot reach that tooltip; this is on main today and is filed as #1528.
- **Excel's tables.** Only the coordinator loads a build into the owner's Excel, and no test opens a window on the owner's desktop. Their headers, lists and description lines are the page's words, read from the code.
- **100 % and 200 %.** The hidden desktop takes the monitor's 150 %. The gallery reads the window's DPI (`tools/gallery/Capture.cs:83`) and has no switch to set it.
- **A right-to-left value.** By the owner's deferral of Arabic work on 2026-12-21 (#1265, #1325).
- **Editing Test pile in the window's grid.** It is an option column like Piles' On key plan, and it is edited the same way, with no new control.
- **A failed read, the backend down.** These states show no record and no grid, so #1132 changes nothing in them.
- **The profile's platform states** (`.claude/mbi-design-profile.md:287-301`): Excel busy, a read-only workbook, a display at another scale, and the rest. #1132 changes none of them, apart from the wait the keyboard walk names.

**The keyboard walk,** from the code and DataGridView's own keys:
- Tab enters a section's grid at its first row's Value (`TableRecord.cs:529`).
- Up and Down move between rows; Left and Right move between cells.
- Typing, or F2, opens the editor on a value that takes typing (`TableRecord.cs:492`, `:558`).
  - F2 puts the caret at the end.
  - A text value's editor wraps within the Value cell, and no column moves (`settings-editing`).
- Enter keeps the value, and so does Shift+Enter. The editor takes no Return, so no value takes a typed line break in the window; main's one-line editor took none either.
  - Notes are typed in Excel, one per line.
  - A value that holds line breaks keeps them (`settings-notes-editing`).
- Ctrl+V, Shift+Insert and the editor's own menu paste through `Pasted` (`TableRecord.cs:954`), with one read of the clipboard (`TableEditor.Input.cs:344`).
  - A row of cells copied from Excel comes in unquoted, its cells apart by a tab, as main's one-line box kept them, without the line break Excel ends it with. Only Project notes keep a pasted text's lines; any other value stops at the first line break, as main's one-line box did.
  - Ctrl+Z takes a paste back.
  - When another program holds the clipboard, the paste changes nothing, and the row shows the grid's words for it (`ClipboardBusy`, pending #296) in the error's colour until the editor closes. A screen reader hears it no more than a refused value (#1610).
- Up and Down leave the editor and keep the value. In a value that holds a line break, they move between its lines.
- Escape drops the value.
- After Enter, the record fits again at once, so the row takes the typed value's height. The write to Excel and the read-back follow, and they wait while Excel is busy.
- Tab leaves for the next section's grid (`StandardTab`, `TableRecord.cs:490`).
- Unit and Source take no typing.

**The classes, again (S13).** The skill's classes are S, T, M, R, G and N. R needs one of the two rules documents the profile names (`.claude/mbi-design-profile.md:71-73`), and no row here rests on one, so no row is R. The design system is silent on most of these points:
- **N (owner):** the owner's answer on a study settles it.
- **N (precedent):** the session follows code that already ships; the line is named.
- **N (proposal):** the session's own, for the owner on this page.

| Picture | Marker | Element | Row | Class |
|---|---|---|---|---|
| marked-settings-top | 1 | Design and code's line | 15 | N (proposal) |
| marked-settings-design | 1 | A new row of the record, in its section | 13, 14 | S; N (owner) |
| | 2 | A text value's Source: who decides | 16 | N (precedent) |
| | 3 | A new project's starting value, written in | 6 | N (owner) |
| | 4 | A number's Source: who decides, and what a blank takes | 16 | N (precedent) |
| | 5 | The unit 1:N | 4 | N (owner) |
| marked-settings-detailing | 1 | The spacers' rows, in Detailing and fabrication | 14 | N (owner) |
| | 2 | The detailer's Source | 16 | N (precedent) |
| marked-settings-sheet | 1 | Drawing sheet's line: today's words, kept until the sheet prints its three new rows | 22 | N (proposal) |
| | 2 | A blank option: its first choice, in italics, with its «↓» | 8, 17 | N (proposal, Q1); N (precedent) |
| | 3 | The option's other choice | 8 | N (proposal, Q1) |
| | 4 | Setting-out piles' choices | 7 | N (owner) |
| | 5 | Coordinate grid's Source: none, as Key plan piles' | 16 | N (precedent) |
| marked-settings-problems | 1 | Text in a number cell: the platform's mark | 21 | N (precedent) |
| | 2 | The longest text, wrapped in Value, its row grown | 24 | S; N (proposal) |
| | 3 | A value V-01 refuses: the core's mark | 21 | N (precedent) |
| marked-pile-types | 1 | The two new columns' headers | 1 to 3 | N (owner); S |
| | 2 | A blank CSL tube count: the rule's count for Ø1200, inherited | 18 | N (precedent) |
| | 3 | The rule's count for Ø1500 | 18 | N (precedent) |
| | 4 | A typed 0: none | 10 | N (owner) |
| | 5 | Test pile Yes | 9 | N (owner) |
| | 6 | A blank Test pile shows nothing | 19 | N (precedent) |
| marked-piles | 1 | Platform, after Cap | 1, 20 | N (owner) |
| | 2 | A level, m, to two decimals | 11 | N (owner) |
| | 3 | A blank Platform: none | 11 | N (owner) |

Every row of the reference map, classed again:

| Row | Class | What settles it |
|---|---|---|
| 1 | N (owner) | #310 answer 4; precedent `RebarXTables.cs:230`, `:233`, `:238` (appended last) |
| 2 | N (owner) | #310 answer 2 (-7584260191) |
| 3 | S | `copywriting.mdx@86c813ec:40-47`, `:140-145`, `:231` |
| 4 | N (owner) | «±75 mm, 1:75» (#1132 -7888654155); precedent `Inputs.cs` ("the N of 1:N") |
| 5 | N (owner) | #278 item 11; precedent the core's `...OrDefault` (`Inputs.cs:885-930`, from #1488) |
| 6 | N (owner) | #1132 -7888654155 |
| 7 | N (owner) | #310 answer 3; #669 |
| 8 | N (proposal), Q1 | the two titles the owner kept (#1132 -7953441146; «Keep the two (Rec.)», #1488) |
| 9 | N (owner) | #1132 -7888654155; precedent On key plan (`RebarXTables.cs:306`) |
| 10 | N (owner) | «A» (#1132 -7888654155); precedent `CslTubes.Count` |
| 11 | N (owner) | «Per pile, in Piles (Recommended)»; precedent Cut-off and Toe (`RebarXTables.cs:126-127`, `:304-305`) |
| 12 | S | `copywriting.mdx@86c813ec:49-62` |
| 13 | S | `page-section.mdx@86c813ec:16-31`, through #1022's record |
| 14 | N (owner); N (proposal) | the rule is the owner's «By who decides (Recommended)» (#1291 -7904100550); the places of Piling method, Over-casting and CSL tube projection are the session's (S8) |
| 15 | N (proposal) | a change to approved copy (#1022 -7883720469), in `copywriting.mdx@86c813ec:49-55`'s terms |
| 16 | N (precedent) | Bottom cover's Source (`RebarXSettings.cs:90`); S8's three rows say only what a blank takes; Coordinate grid has none (S9) |
| 17 | N (precedent) | #1022 (`RebarXDerived.cs:95-98`); the look, italics and «↓», is #1377's (#1519) |
| 18 | N (precedent) | #986, #1304 (`RebarXDerived.cs:49-82`); the look is #1377's |
| 19 | N (precedent) | a blank On key plan in Piles |
| 20 | N (owner) | as row 11 |
| 21 | N (precedent) | #870 part 4 (PR #1484); #335's one finding per cell |
| 22 | N (proposal), with Q2 | the line changes when the sheet prints the section's new rows |
| 23 | T | Where the cap is narrower than a number, DataGridView cuts it with "…" and its tooltip shows it whole (D16, `.claude/mbi-design-profile.md:175-180`). A choice wider than Value or Unit wraps at its spaces, and its row grows. At the two sizes nothing in Value or Unit is cut. |
| 24 | S; N (proposal) | Value takes the width of every number and text as typed, and of every choice as its first, typed or as a blank shows it (italics and «↓»), except the long texts (Project, Pile tests and Project notes, `ColumnSpec.LongText`), each measured on one line, up to half of what Column and Unit leave. A text or a choice wider than that wraps. Unit takes its width from the table's columns: every unit on one line, every list's other choices whole, every word. So no pick and no refused value moves a column. Sources: Supabase `table.mdx@86c813ec:57-61`, and Windows typography ("Clip text, and wrap if multiple lines are enabled"). The half cap, the long-text mark, the first choice as Value's measure and Unit's rule are the session's own. |

**Collisions (S12),** added to stage 1's #1111, PR #1492 and #1377:
- **#755** (open): title-block values in Settings' Drawing sheet section, where this change adds three rows; and the title "SHOP DRAWING: PILE TYPE <type> REINFORCEMENT", whose words Q1's option A takes.
- **#1270** (open): a title-block generator inside the tool.
- **#1323** (closed): Settings columns for the title block's remaining fields.
- PR #1492 merged as `56112f8b` today; the mock holds it.
- PR #1497 merged as `7952dc88`; the mock holds it.
- **#1534** merged as `0009a1c4`, and the mock holds it. Its two Design and code rows stay after Embedment, and #1132's ten follow them; its two Settings columns stay before #1132's.
- **#1515** merged as `09ad5958`; **#1584** as `9bdb27cf`. The mock holds both.
- **#1519** merged as `258718ad`, and the mock holds it. It gives each kind of value its own look; in the record a blank option's first choice shows in italics with its «↓», and Value counts that mark (`FirstChoice`). The UI PR builds on it.
- **#1562** (open, ready; its base is now main): #1377's part 2. It adds `FallbackKind.Derived` in `RebarXDerived.cs`, on the line before the CSL tube count fallback the mock adds, so the two meet as text; the UI PR's CSL fallback takes a kind of its own on top of it.
- **#1582** (open, ready). It touches `Inputs.cs` and `PileScheduleBuilder.cs`, which the core PR changes. Its hunks sit apart from the mock's, and its new parameter is optional, so `PileInput.cs`'s named arguments stand.
- **#1595** (open, a draft) touches `PileScheduleBuilder.cs`; **#1599** (a draft) touches `tools/gallery/RebarXScenarios.cs`, where the UI PR adds its samples; **#1601** (a draft) keeps copies of `PileScheduleBuilder.cs` among its pages, not the file.

**Findings while drawing:** all filed and not fixed:
- #1527: the blank laps against B500B, the review's S6;
- #1528: a cut Source and the keyboard;
- #1531: a grid page shows no mark for a missing optional column;
- #1548: the missing-column warnings' words and the list's height;
- #1610: a refused value, typed or pasted, says nothing to a screen reader.

**Next:** stage 5's fifth round, a new independent reviewer.
