## #1132 step 3, stage 4 again: the mock-up after round 15

This is mbi-design's stage 4, drawn again after stage 5's fifteenth round (-7980536171: no must fix, one should fix and five optional, answered in -7981118821). Round 14's drawing is -7978386464. Round 14 followed stage 5's fourteenth round (-7978301588: no must fix, one should fix and three optional, answered in -7978361277). Round 13 followed stage 5's thirteenth round (-7977066861, answered in -7977118443), and round 12 its twelfth (-7976069629, answered in -7976075921). Round 11 followed stage 5's eleventh round (-7975160843, answered in -7975258874), the check against RebarX UI quality's v26 checklist (#1644 -7973478070; #1132 -7974516739) and the coordinator's word on the zone tables (#1658 -7974463452). The earlier rounds' reviews are -7958190804, -7961105501, -7963381028, -7965342838, -7968035777, -7969841129, -7971248995, -7972543149, -7973125756 and -7974162867, with their dispositions -7958658008, -7961218563, -7964026691, -7966465997, -7968717133, -7969940328, -7971276235, -7972702364, -7973127462 and -7974170255. Stages 1 to 3 are -7955014568. Stage 4's earlier drawings are -7956352109, -7959289881, -7961738822, -7964027656, -7966497959, -7968733231, -7969992619, -7971294513, -7972711836, -7974188828, -7975283389, -7976084706 and -7977141694. Every open PR was read at its head as this sheet was written; those below are the ones that share a file with the mock.

**The mock: `mock/1132-step3-columns` at `1868febd`.** It never merges. It holds main `1a54ad34`, and with it #1607's columns, #1626's box, #1665's grid headers and #1697's lap words. Main merged #1607 as `11ae363e`, reverted it as `8e3f7bae` when main's run crashed in Platform.Tests' x86 test host (#1622's flake), and reapplied it as #1654 (`4f2c125b`). The mock held the same code first by merging #1607's head `86b5a718` (`9f3293a9`), then by reverting main's revert (`987809a9`); merging #1654 changed none of its code. Since `258718ad`, main has gained:
- #1562 (`33c58b82`): #1377's second part. A value worked out takes the derived look, Pile count's among them, and a legend line, «Typed · Inherited ↓ · Derived», stands above a page whose values take those looks.
- #1602 (`46dcc895`): Bar shape reference holds BS 8666:2020, now a new project's choice, beside 2005.
- #1630 (`919c1127`): the legend also counts a page's other parts. No page drawn here has one.
- #1582 (`0e05b212`): #1501's bundles in the core. Its two columns are not read by the window yet (`TableDefinitionTests`' list of them).
- #1546 and #1585, sheet 2's drawings; #1588, the dialogs' card; documentation pages (#1601).
- #1606 (#788's schedule page), #1620 (#1521 part 1, sheet 2's sections sheet) and #1605 (#1574, the Drawing tab's first press), merged in round 7. None touches the mock's files, and no captured page draws the Drawing tab.
- #1607, merged as `11ae363e` and reverted as `8e3f7bae`, #1653 (#1557's title block page), and #1654, #1607 reapplied, in round 8.
- #1597 (#1521 part 2, the sections sheet wired in), merged as `fc858ea8`, reverted and reapplied as #1668, and #1662 (RebarX's progress page), in round 9. They change the drawing sheets and the Drawing tab, which no captured page draws.
- #1626 (#1556, round as BS 8666 says), merged as `2cbdb4b7`, and #1671 (a progress page), in round 10. #1626 turns Cut length rounding, a two-choice list in Detailing and fabrication, into Round as the code says, a box after Bar shape reference in Design and code, ticked by default. So Design and code has one row more and Detailing and fabrication one fewer. Of the 73 pictures that draw Settings, 51 changed: the 15 that open Design and code from its top show #1626's row, 13 with its box and the two `loading` pictures as the skeleton; the other 36 changed where Detailing and fabrication lost its row, or only in the scroll bar. The other 22 did not change. The mock merged it with one conflict, in `TableRecord.cs`'s `EndTyping` (`:712`): main's early return for a box and the mock's CRLF to LF (round 2, N4) both stay, the box's return first.
- #1665 (`88b5c4cb`, #1377 task 3): units in the grid headers, number headers on the right, and columns that fill the width. #1694 (`4f13986f`): a table definition can set a column's side; no column drawn here sets one. #1697 (`6d438186`): a bar diameter is written d, no longer Ø, in Settings' Unit and Source. #1595 (`90e4eb43`): a K-04 suggestion, on no page drawn here. The rest are tests and pages. All in round 15.

The vectors are main's; the mock never changed them. Line numbers are the mock's at `1868febd`, unless a line names another commit.
- **Round 15 changes** (round 15's review, -7980536171, answered in -7981118821):
  - All 174 captures were taken again at `1868febd`. 32 of the page's 87 pictures changed: the 14 of Pile types and Piles, and 18 of Settings (R15-1).
  - The page says what 600 × 400 and 1100 × 640 cut in Pile types, and that main shows units in the headers (R15-1).
  - Q3's zone outcome with no type chosen names its state: a zone table is read (R15-3).
- **Round 14 changes** (round 14's review, -7978301588: no must fix, one should fix and three optional, answered in -7978361277):
  - Q3 says, in the window's own words, that no type is chosen only while Pile types is not in the workbook or could not be read, and that while Pile types is read and holds no type, Cage shows the Pile types table and no zone table (R14-1).
  - This sheet's maker checks that #1651 changes `TypeFallbacks`' own lines, and reads every open PR, stopping if one the sheet does not name shares a file with the mock (R14-2).
  - #1631's body says which record files copy which comments, and its `Waits on` lines take the owner's form (R14-3).
  - The #1132 record gives #1658's reading as the session's, and its update times in UTC (R14-4).
- **Round 13 changes** (round 13's review, -7977066861: no must fix, one should fix and four optional, answered in -7977118443):
  - Q3's zone paragraph says that a zone table shows with no type chosen only while Pile types is not in the workbook or could not be read: while Pile types is read and holds no type, Cage shows the Pile types table and no zone table (R13-1, in round 14's words).
  - The zone counts name their state: as drawn, the same whether a type is chosen or not; with From–to after the inputs, where one is. The table's two outcome columns say they are the chosen type's (R13-2).
  - The builder's comment and stop messages give the state as the session's own reading, not #1658's (R13-3).
  - This sheet reads main and each open PR's head again as it is written, and checks their conflicts, shared files and counts (R13-4).
  - #1631's title and body describe this round (R13-5).
- **Round 12 changes** (round 12's review, -7976069629: no must fix, one should fix and three optional, answered in -7976075921):
  - Long values names what "better" rests on, row 24's sources, and marks the weighing as the session's own (R12-1).
  - The checklist sentence says it was this page that had said #1377 holds the grids' look (R12-2).
  - The grids' look names #1644's open questions on the ground, the type size, the header's type and the row height; #1289 and #1644's pointer carry dated notes (R12-3).
  - Q3's zone tables give #1658's reading where no type is chosen, with its numbers; A gives a zone two copies, as a type; B's reason is the filled Type and No.; the builder names the session's own reading (R12-4).
- **Round 11 changes** (the page, and round 11's optional findings):
  - **The check against RebarX UI quality's v26 checklist** (#1644 -7973478070; #1132 -7974516739): 100 lines for the 18 inputs, 25 matched, 69 held elsewhere, 4 not applicable and 2 missed, from one cause. That cause is Long values: the record's rows wrap where v26 keeps one line, and the page puts it to the owner as better. Four grid gaps that no issue held are filed on #1289 (-7974525279); #1644's checklist asks the owner about three of them, and about the row height again.
  - **Q3 for both places** (the coordinator, after #1658 -7974463452): the builder works out six pastes from Excel's zone tables as it does Pile types' ten, from the columns in the code (`RebarXTables.cs:499`, `RebarXDerived.cs:43`, `RebarXContent.cs:981`). Three are taken as drawn, and four with From–to after the inputs. Each option gives its cost in both places.
  - **Round 11's review** (-7975160843), answered in -7975258874:
    - the Settings pictures #1626 changed, counted (R11-1);
    - main's merges since `2cbdb4b7`, read at main's head (R11-2);
    - every line number found by its text at `b7248398` (R11-3);
    - the v26 item points at the Pile types comparison below it (R11-4);
    - a workbook made before #1626 shows one warning more (R11-5);
    - the open PRs' conflicts, read at their heads (R11-6);
    - main's SHA given to the builder (R11-7).
  - The earlier rounds' changes stay: round 10's #1626, drawn; round 9's `pile-types` as it opens (`tools/gallery/RebarXScenarios.cs:143`) and Q3; round 8's Pile types order; and round 7's Platform with the levels.
- **Switches:** as before.
  - MBIX_Q1 draws Q1's three wordings (A by default).
  - MBIX_1504=before keeps today's fit.
  - MBIX_DUMP writes the page's words, read from the code, to `model-1132.json`.
  - MBIX_ONLY keeps the states that hold it, or one of its parts between "|".

**The pictures.** The gallery ran at 150 %, in Clay light and Clay dark, on the host path. Each image shows 1100 × 640 and 600 × 400 side by side: the profile's typical and minimum sizes. There were 174 captures, each one settled, composed into 83 images, and each image was looked at once. Round 7 changed five of them, all of Piles, round 8 the seven of Pile types, round 9 the two of `pile-types` and v26's Pile types comparison, and round 10 51 of the 73 that draw Settings, #1626's row in 15 of them. Each changed image was looked at again: round 10's on contact sheets, and #1626's row at full size.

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
| `settings-new-top` | A new project's row: Design and code from its top, under every option, so each option's cut Sources show. |
| `settings-filled-design` | Design and code with the Drawing sheet's texts filled in, from #1534's first row: its two rows, then #1132's ten. Its columns are those of a blank name (measured above). |
| `pile-types` | P1 is Ø1200 with a blank CSL tube count: 4, in the derived look, as Pile count's. P2 types 0. P3 types 6 and Test pile Yes. P4 is Ø1500 with a blank count: 5, the same. P4 is made for this state, to show the rule above its minimum. #1607's results follow Pile count: P1 to P3 show their masses; P4, made with only a diameter and a cage length, shows the dash for both and «3 errors» in Checks. The table opens as the window does. At 600 × 400 Bottom cover is cut, and CSL tube count and Test pile are out of view, to the right of the results; at 1100 × 640 CSL tube count is whole and only Test pile's edge shows (R8-1, R15-1). |
| `pile-types-problems` | P1's Diameter is typed "1200 mm"; P2's CSL tube count is 20, where the most is 16; P3's Test pile is "Yse". P4's Diameter is blank and P5's is 12000 mm, above V-01's 10000: neither shows a count. Checks shows «1 error» on P1 and P2 and «4 errors» on P4 and P5. P3's is blank: the mock passes Test pile to the core as Yes or No (`PileInput.cs:205`), so the core never sees "Yse". The core PR gives the core the option and V-01 to refuse a value outside it (stage 3, point 1), so there P3 shows «1 error», as P2 does (R8-3). P1, P4 and P5 show the dash for their masses: P1 for its refused diameter, and P4 and P5, made with only a Diameter and a Cage length, as `pile-types`' P4 is, which shows the dash with a valid diameter (R8-5). P2 and P3 show theirs (#1607). |
| `piles` | Platform comes after Toe, with the levels: 0.50 on A-01 to A-03, blank on B-01 and B-02. |
| Q1's B and C | `settings-blank-sheet`, `settings-new-design`, `settings-new-top`, `settings-picked-sheet` and `settings-refused-sheet` with the other two wordings |
| Before #1504 | `settings-problems-top` and `-design` with today's fit: at 1100 Source is gone; at 600 the numbers are pushed past the edge. |
| `marked-…`, seven states | Clay light only: the markers below |

All four runs are at `1868febd`: A, B, C and #1504's before, made by `capture.ps1` beside the page. `measure.py` measured them again: every width and line count below is round 6's, unchanged, and the cut Sources below are #1626's. Against round 14's runs, compared on RGB pixels, 48 of A's 118 captures changed, 4 of B's 20, 4 of C's 20 and 2 of the 16 before #1504. The model the runs dump changed only where #1697 writes d.

**Measured** (`measure.py` on the Clay light captures, in their own pixels at 150 %):
- **The columns.** In Design and code, options A and C and a named project agree. Value, Unit and Source are 209, 168 and 543 px at 1100, and 209, 168 and 273 px at 600. Under B they are 237, 168 and 515, and 237, 168 and 245. Each option's Drawing sheet with its other title picked, with a title it refuses, and its Design and code from the top, has the same columns as its Design and code, and so has Detailing with Ring distribution on its second choice: no pick and no refused value moves a column. These are round 5's widths: no merge moved one.
- **The Test pile title's row**, its lines of text as Value/Unit, the same at both sizes: under A, 1/2 blank, 2/2 picked, 1/3 refused; under B, 1/2, 1/2, 1/3; under C, 1/1, 1/1, 1/2.
- **The cut Sources** (a Source that ends in DataGridView's “…”). From the top of Design and code, A and C cut 2 of 17 rows in view at 1100 and 5 of 9 at 600; at the new rows, 0 of 16 and 0 of 10. One of them, at both sizes, is #1626's Round as the code says, whose Source is longer than either size; its tooltip shows it whole. #1132's own rows in view are whole under A and C at both sizes. Under B, three more are cut: Spiral lap's at 600 and Ring lap's at 1100 (`settings-new-top`), and Verticality tolerance's at 600 (`settings-new-design`), the last one of #1132's own.

**In the pictures, but not #1132's:**
- **#1626's Round as the code says**, main's box after Bar shape reference, ticked as a new project starts: in the 13 pictures that open Design and code from its top, and as the skeleton in the two `loading` ones.
- **The legend line** above Settings and Pile types (#1562), and **Bar shape reference's two editions** (#1602): Value shows BS 8666:2020, Unit BS 8666:2005.
- **The sidebar's count.** It shows 4 pile types where P4 is in (the Pile types states), 5 with P5, and 3 elsewhere.
- **P4 and P5's other marks.** They are made for the Diameter cases and have no zones and no piles, so the core also marks their Type (Z-02, a type with no zones) and their Pile count (P-03, a type with no piles).

**Not drawn, and why:**
- **Tooltips.** A scripted hover does not open them reliably, so their words come from the code. A text value no longer needs one, as it wraps. A value with a problem shows the problem (`Tip`, `TableRecord.cs:463`). A cut Source shows its whole text in DataGridView's own tooltip (`ShowCellToolTips`, `TableRecord.cs:499`). The keyboard cannot reach that tooltip; this is on main today and is filed as #1528.
- **Excel's tables.** Only the coordinator loads a build into the owner's Excel, and no test opens a window on the owner's desktop. Their headers, lists and description lines are the page's words, read from the code.
- **100 % and 200 %.** The hidden desktop takes the monitor's 150 %. The gallery reads the window's DPI (`tools/gallery/Capture.cs:85`) and has no switch to set it.
- **A right-to-left value.** By the owner's deferral of Arabic work on 2026-12-21 (#1265, #1325).
- **Editing Test pile in the window's grid.** It is an option column like Piles' On key plan, and it is edited the same way, with no new control.
- **A failed read, the backend down.** These states show no record and no grid, so #1132 changes nothing in them.
- **The profile's platform states** (`.claude/mbi-design-profile.md:287-301`): Excel busy, a read-only workbook, a display at another scale, and the rest. #1132 changes none of them, apart from the wait the keyboard walk names.

**The keyboard walk,** from the code and DataGridView's own keys:
- Tab enters a section's grid at its first row's Value (`TableRecord.cs:544`).
- Up and Down move between rows; Left and Right move between cells.
- Typing, or F2, opens the editor on a value that takes typing (`TableRecord.cs:502`, `:584`).
  - F2 puts the caret at the end.
  - A text value's editor wraps within the Value cell, and no column moves (`settings-editing`).
- Enter keeps the value, and so does Shift+Enter. The editor takes no Return, so no value takes a typed line break in the window; main's one-line editor took none either.
  - Notes are typed in Excel, one per line.
  - A value that holds line breaks keeps them (`settings-notes-editing`).
- Ctrl+V, Shift+Insert and the editor's own menu paste through `Pasted` (`TableRecord.cs:1095`), with one read of the clipboard (`TableEditor.Input.cs:344`).
  - A row of cells copied from Excel comes in unquoted, its cells apart by a tab, as main's one-line box kept them, without the line break Excel ends it with. Only Project notes keep a pasted text's lines; any other value stops at the first line break, as main's one-line box did.
  - Ctrl+Z takes a paste back.
  - When another program holds the clipboard, the paste changes nothing, and the row shows the grid's words for it (`ClipboardBusy`, pending #296) in the error's colour until the editor closes, a paste reads the clipboard, or a typed value is refused. A screen reader hears it no more than a refused value (#1610).
- Up and Down leave the editor and keep the value. In a value that holds a line break, they move between its lines.
- Escape drops the value.
- After Enter, the record fits again at once, so the row takes the typed value's height. The write to Excel and the read-back follow, and they wait while Excel is busy.
- Tab leaves for the next section's grid (`StandardTab`, `TableRecord.cs:500`).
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
| marked-pile-types | 1 | CSL tube count's header; Test pile's beside it | 1 to 3 | N (owner); S |
| | 2 | A blank CSL tube count: the rule's count for Ø1200, derived | 18 | N (precedent) |
| | 3 | The rule's count for Ø1500 | 18 | N (precedent) |
| | 4 | A typed 0: none | 10 | N (owner) |
| | 5 | Test pile Yes | 9 | N (owner) |
| | 6 | A blank Test pile shows nothing | 19 | N (precedent) |
| marked-piles | 1 | Platform, with the levels, after Toe | 1, 20 | N (owner) |
| | 2 | A level, m, to two decimals | 11 | N (owner) |
| | 3 | A blank Platform: none | 11 | N (owner) |

Every row of the reference map, classed again:

| Row | Class | What settles it |
|---|---|---|
| 1 | N (owner; the coordinator's rulings under #1644) | #310 answer 4; precedent `RebarXTables.cs:239`, `:242`, `:247` (appended last). Piles' Platform goes with the levels, after Toe (`:312`), as concept v26 keeps them: the coordinator's ruling under the owner's rule (#1644; #1132 -7969869990). Pile types' two inputs after Checks, with #1607's results right after Pile count: the coordinator's ruling (#1132 -7970605970) |
| 2 | N (owner) | #310 answer 2 (-7584260191) |
| 3 | S | `copywriting.mdx@86c813ec:40-47`, `:140-145`, `:231` |
| 4 | N (owner) | «±75 mm, 1:75» (#1132 -7888654155); precedent `Inputs.cs` ("the N of 1:N") |
| 5 | N (owner) | #278 item 11; precedent the core's `...OrDefault` (`Inputs.cs:959-1004`, from #1488) |
| 6 | N (owner) | #1132 -7888654155 |
| 7 | N (owner) | #310 answer 3; #669 |
| 8 | N (proposal), Q1 | the two titles the owner kept (#1132 -7953441146; «Keep the two (Rec.)», #1488) |
| 9 | N (owner) | #1132 -7888654155; precedent On key plan (`RebarXTables.cs:318`) |
| 10 | N (owner) | «A» (#1132 -7888654155); precedent `CslTubes.Count` |
| 11 | N (owner) | «Per pile, in Piles (Recommended)»; precedent Cut-off and Toe (`RebarXTables.cs:131-132`, `:314-315`) |
| 12 | S | `copywriting.mdx@86c813ec:49-62` |
| 13 | S | `page-section.mdx@86c813ec:16-31`, through #1022's record |
| 14 | N (owner); N (proposal) | the rule is the owner's «By who decides (Recommended)» (#1291 -7904100550); the places of Piling method, Over-casting and CSL tube projection are the session's (S8) |
| 15 | N (proposal) | a change to approved copy (#1022 -7883720469), in `copywriting.mdx@86c813ec:49-55`'s terms |
| 16 | N (precedent) | Bottom cover's Source (`RebarXSettings.cs:97`); S8's three rows say only what a blank takes; Coordinate grid has none (S9) |
| 17 | N (precedent) | #1022 (`RebarXDerived.cs:104-107`); the look, italics and «↓», is #1377's (#1519) |
| 18 | N (precedent) | #986, #1304 (`RebarXDerived.cs:49-99`); the look is derived, as #1562 gives Pile count (#1377 Q1 A) |
| 19 | N (precedent) | a blank On key plan in Piles |
| 20 | N (owner) | as row 11 |
| 21 | N (precedent) | #870 part 4 (PR #1484); #335's one finding per cell |
| 22 | N (proposal), with Q2 | the line changes when the sheet prints the section's new rows |
| 23 | T | Where the cap is narrower than a number, DataGridView cuts it with "…" and its tooltip shows it whole (D16, `.claude/mbi-design-profile.md:175-180`). A choice wider than Value or Unit wraps at its spaces, and its row grows. At the two sizes nothing in Value or Unit is cut. |
| 24 | S; N (proposal) | Value takes the width of every number and text as typed, and of every choice as its first, typed or as a blank shows it (italics and «↓»), except the long texts (Project, Pile tests and Project notes, `ColumnSpec.LongText`), each measured on one line, up to half of what Column and Unit leave. A text or a choice wider than that wraps. Unit takes its width from the table's columns: every unit on one line; in a list of three or more choices, its other choices whole; every word. A two-choice list's other choice counts by its words and wraps when it is wider, and no line in Unit starts with a “·”. So no pick and no refused value moves a column. Sources: Supabase `table.mdx@86c813ec:57-61`, and Windows typography ("Clip text, and wrap if multiple lines are enabled"). The half cap, the long-text mark, the first choice as Value's measure and Unit's rule are the session's own. |

**Collisions (S12),** added to stage 1's #1111, PR #1492 and #1377:
- **#755** (open): title-block values in Settings' Drawing sheet section, where this change adds three rows; and the title "SHOP DRAWING: PILE TYPE <type> REINFORCEMENT", whose words Q1's option A takes.
- **#1270** (open): a title-block generator inside the tool.
- **#1323** (closed): Settings columns for the title block's remaining fields.
- PR #1492 merged as `56112f8b` today; the mock holds it.
- PR #1497 merged as `7952dc88`; the mock holds it.
- **#1534** merged as `0009a1c4`, and the mock holds it. Its two Design and code rows stay after Embedment, and #1132's ten follow them; its two Settings columns stay before #1132's.
- **#1515** merged as `09ad5958`; **#1584** as `9bdb27cf`. The mock holds both.
- **#1519** merged as `258718ad`, and the mock holds it. It gives each kind of value its own look; in the record a blank option's first choice shows in italics with its «↓», and Value counts that mark (`FirstChoice`). The UI PR builds on it.
- **#1562** merged as `33c58b82`, and the mock holds it: Pile count and the mock's CSL tube count take the derived look, and the legend line stands above the pages drawn here.
- **#1602** merged as `46dcc895`, and the mock holds it. Bar shape reference's second choice is a two-choice list's, so Unit counts it by its words: no width moved. It also changed `Inputs.cs` and `PileScheduleBuilder.cs`, which the core PR changes; they merged as text.
- **#1582** merged as `0e05b212`, and the mock holds it. Its hunks in `Inputs.cs` and `PileScheduleBuilder.cs` sit apart from the core PR's. Its two columns, Bars per bundle and the bundle's lap stagger, are not read by the window yet; #1501's second part adds their column and setting. Whichever of it and the UI PR lands second places its rows among the other's.
- **#1630** merged as `919c1127`, and the mock holds it.
- **#1626** merged as `2cbdb4b7` (#1556), and the mock holds it (above). The UI PR fits its rows and its `FitColumns` to #1626's record, as the mock's pictures now show them.
- **#1595** merged as `90e4eb43`, and the mock holds it. **#1599** (a draft, at `6d74d71f`) conflicts with the mock in `tools/gallery/RebarXScenarios.cs`, where the UI PR adds its samples.
- **#1607** (merged as `11ae363e`, reverted as `8e3f7bae` when main's run crashed in Platform.Tests' x86 test host, #1622's flake, and reapplied as #1654, `4f2c125b`): Pile types' results, Mass per pile, Mass and Checks, right after Pile count, and the zone tables' results after their last column. The mock holds it with main, and shares no file with it. The UI PR keeps CSL tube count and Test pile after Bottom cover, so after Checks, by the coordinator's ruling (-7970605970). #1607 also changes `DrawingTabTests.cs` and `PageBodyTests.cs`, two of the files where the UI PR puts Platform's blank: the UI PR comes after it, and counts the rows again on the main it is built on (`count_piles_rows.py`: 23 in 7 files at `1868febd`, #1597's two among them; #1651 adds 2 more at `16acc133`, 25 in 8 files).
- **#1651** (a draft): Cage's pile-type row (#1299 part c). At `16acc133`, which holds main `88b5c4cb`, it shares `RebarXDerived.cs` and `tools/gallery/RebarXScenarios.cs`, and `git merge-tree` finds a conflict in `RebarXDerived.cs` alone; at `e0dae5d1`, one of its two in `RebarXScenarios.cs` was with main's #1626, not the mock. It rewrites `TypeFallbacks` (`RebarXDerived.cs:57`), where the mock adds the CSL count: whichever lands second takes the other's lines.
- **#1665** merged as `88b5c4cb`, and the mock holds it. Its units widen Pile types' headers, which moves the two inputs further out: the `pile-types` row above says what each size cuts.
- **#1697** merged as `6d438186`, and the mock holds it.
- **#1705** (a draft, at `fe9bed41`, #1698): concept v26's font, header band, row lines and taller rows on the input tables. It shares `TableEditor.Input.cs` and `TableRecord.cs` with the mock: no conflict. When it merges, every grid and record here takes that look, and what each size cuts will move. It changes no order, no word and no question of the page.
- **#1704** (at `60e5fecf`, #1557 part b): the title block's legal owner, built hidden, so no page drawn here shows it. No conflict.
- **#1709** (a draft, at `2166bcc5`, #1624): a bundle's bar, in `PileScheduleBuilder.cs`. No conflict.
- **#1702** (a draft, at `430034a1`, #1635): a new project's Embedment starts at 100 mm, and its Source names the clauses. It shares `Inputs.cs`, `RebarXSettings.cs` and `RebarXTables.cs` with the mock, with no conflict. When it merges, Embedment's row will differ from these pictures; it is not one of #1132's inputs.

**Findings while drawing:** all filed and not fixed:
- #1527: the blank laps against B500B, the review's S6;
- #1528: a cut Source and the keyboard;
- #1531: a grid page shows no mark for a missing optional column;
- #1548: the missing-column warnings' words and the list's height;
- #1610: a refused value, typed or pasted, says nothing to a screen reader.

**Next:** round 15's reviewer re-reads R15-1's fix (the owner's gate, #328 -7980477336).
