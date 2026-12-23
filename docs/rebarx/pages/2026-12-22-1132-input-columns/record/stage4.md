## #1132 step 3, stage 4: the mock-up

This is mbi-design's stage 4. Stages 1 to 3 are -7955014568. The mock-up is drawn in the gallery from the real parts, on a branch that never merges.

**The mock: `mock/1132-step3-columns` at `8145c09b`.** It holds main `decc90d9` and #1497's head `48b51619`, so Settings shows #1497's two fixed rows, which land before the UI PR.
- **Built as the UI PR will build it:**
  - the 18 columns and their words;
  - the readers;
  - the record's rows and Sources;
  - the italic CSL count;
  - #1504's fit, in `TableRecord.FitColumns`.
- **A mock of the core PR:**
  - `enum TestPile { No, Yes }`, which the reader compares with Yes;
  - `PileTables.MaxDiameter`.
- **Switches:**
  - MBIX_Q1 draws Q1's three wordings (A by default);
  - MBIX_1504=before keeps today's fit;
  - MBIX_DUMP writes the page's words, read from the code, to `model-1132.json`.

**The pictures.** The gallery ran at 150 %, in Clay light and Clay dark. Each image shows 1100 × 640 and 600 × 400 side by side: the profile's typical and minimum sizes. There were 94 captures, all settled, composed into 43 images.

| State | What it shows |
|---|---|
| `settings-new-design`, `-detailing`, `-sheet` | A new project's row, each starting value written in (row 6) |
| `settings-blank-…`, three states | Every new value blank. A number shows nothing, and its Source says what a blank takes. An option shows its first choice in italics (row 17). |
| `settings-problems-top` | The platform's list above the sections. "1:75" is typed as text in Verticality tolerance, and "All piles" is a value Setting out piles' list does not hold. |
| `settings-problems-design`, `-detailing`, `-sheet` | The marks: V-01 refuses a CSL tube diameter of 5 mm (its range is 10 to 200). It also shows the longest text, a Pile tests line of 122 characters made for this state. |
| `pile-types` | P1 is Ø1200 with a blank CSL tubes: 4, in italics. P2 types 0. P3 types 6 and Test pile Yes. P4 is Ø1500 with a blank CSL tubes: 5, in italics. P4 is made for this state, to show the rule above its minimum. |
| `pile-types-problems` | P1's Diameter is typed "1200 mm"; P2's CSL tubes is 20, where the most is 16; P3's Test pile is "Yse". |
| `piles`, `piles-platform` | Platform comes after Cap: 0.50 on A-01 to A-03, blank on B-01 and B-02. |
| Q1's B and C | `settings-blank-sheet` with the other two wordings |
| Before #1504 | `settings-problems-top` and `-design` with today's fit. At 1100 Source is gone; at 600 the numbers are pushed past the edge. |
| `marked-…`, seven states | Clay light only: the markers below |

**In the pictures, but not #1132's:**
- **P-05's warning on the gallery's own sample (#1509).** In the problem states, Settings' Bottom cover label is amber, and the Cage length of P1 and P2 is marked. It shows because the mock runs the core's findings.
- **The sidebar's count.** It shows 4 pile types where P4 is in (the Pile types states) and 3 elsewhere.

**Not drawn, and why:**
- **Tooltips.** A scripted hover does not open them reliably, so their words come from the code:
  - A cut value with no problem shows its whole text. This is DataGridView's own tooltip for a cut cell (`ShowCellToolTips`, `TableRecord.cs:468`).
  - A value with a problem shows the problem (`Tip`, `TableRecord.cs:432`).
  - The UI PR adds the whole text as the first line of a cut value's tooltip when that tooltip also holds a problem.
- **Excel's tables.** Excel draws them. Their headers, lists and description lines are the page's words, read from the code.
- **Editing Test pile in the window's grid.** It is an option column like Piles' On key plan, and it is edited the same way, with no new control.
- **Loading, a failed read, the backend down.** #1132 adds rows to the record and columns to two grids. Those states belong to the record and the grid and do not change: the loading skeleton covers the new rows with the rest.

**The reference sheet.** Rows 1 to 21 are stage 2's; rows 22 to 24 are new, below.

| Picture | Marker | Element | Row | Class |
|---|---|---|---|---|
| marked-settings-top | 1 | Design and code's line | 15 | owner (confirm) |
| marked-settings-design | 1 | A new row of the record, in its section | 13, 14 | S; owner (confirm) |
| | 2 | A text value's Source: who decides | 16 | R |
| | 3 | A new project's starting value, written in | 6 | R |
| | 4 | A number's Source: who decides, and what a blank takes | 16 | R |
| | 5 | The unit 1:N | 4 | R |
| marked-settings-detailing | 1 | The spacers' rows, in Detailing and fabrication | 14 | owner (confirm) |
| | 2 | The detailer's Source | 16 | R |
| marked-settings-sheet | 1 | Drawing sheet's line | 22 | owner (confirm) |
| | 2 | A blank option: its first choice, in italics | 8, 17 | owner (Q1); R |
| | 3 | The option's other choice | 8 | owner (Q1) |
| | 4 | Setting out piles' choices | 7 | R |
| | 5 | Coordinate grid's Source, its EPSG code | 16 | R |
| marked-settings-problems | 1 | Text in a number cell: the platform's mark | 21 | R |
| | 2 | The longest text, cut with an ellipsis | 23, 24 | T; owner (confirm) |
| | 3 | A value V-01 refuses: the core's mark | 21 | R |
| marked-pile-types | 1 | The two new columns' headers | 1 to 3 | R; S |
| | 2 | A blank CSL tubes: the rule's count for Ø1200, inherited | 18 | R |
| | 3 | The rule's count for Ø1500 | 18 | R |
| | 4 | A typed 0: none | 10 | R |
| | 5 | Test pile Yes | 9 | R |
| | 6 | A blank Test pile shows nothing | 19 | R |
| marked-piles | 1 | Platform, after Cap | 1, 20 | R |
| | 2 | A level, m, to two decimals | 11 | R |
| | 3 | A blank Platform: none | 11 | R |

| Row | Element | Reference | Class |
|---|---|---|---|
| 22 | Drawing sheet's line becomes "What every drawing sheet prints." Today's line, "What every drawing sheet prints in its title block and notes.", is untrue of Key plan piles, already there, and of the new Setting out piles: both choose what the sheet draws. | Honesty (mbi-design review axis 5), as row 15 | owner (confirm) |
| 23 | A value longer than its column is cut with "…", and its tooltip shows it whole. | DataGridView's own cut and cell tooltip; the profile's native-first rule, D16 (`.claude/mbi-design-profile.md:175-180`) | T |
| 24 | Value takes its longest text, but at most half of what Column and Unit leave. It fits again when the width changes. | None: the half is the session's own. Supabase is silent on cutting a cell (searched at 86c813ec). | owner (confirm) |

**Findings while drawing:**
- #1504 is filed. Its fix is built in the UI PR, as answered (-7955839136).
- #1509 is filed and not fixed.

**Next:** stage 5, one independent reviewer.
