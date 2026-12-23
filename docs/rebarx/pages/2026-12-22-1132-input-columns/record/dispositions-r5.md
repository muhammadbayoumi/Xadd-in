**#1132 step 3: what was done with stage 5's round 5 (-7968035777), 2026-12-23**

Both should fixes sent the proposal back to stage 4. The five optional findings are done too. The mock is now at `e5b61b50`. Stage 4's sheet, drawn again, follows this comment.

**R5-1, should fix: fixed, the review's first way. A blank CSL tube count looks derived.**
- **The code.** The mock's CSL fallback now takes `FallbackKind.Derived`, as #1562 gives Pile count beside it. The count is worked out from the row's Diameter by the core's rule, so by the platform's own definitions (`TableEditorParts.cs`, "A value worked out from another table") it is derived, not inherited. The summary note in `RebarXDerived.cs` says so.
- **Drawn.** `pile-types` and `marked-pile-types` show P1's 4 and P4's 5 in italics and muted-foreground, with no «↓», the same as the Pile counts beside them. Marker 2 now reads "derived". Row 18 cites #1562's ruling.
- **Contrast,** from the drawn pixels of P1's cells at 1100 (`contrast.py`; the core of a stem, since text is drawn with ClearType):
  - derived, the counts: (61, 61, 58) on (250, 249, 245), **10.34:1** in Clay light; (194, 192, 182) on (38, 38, 36), **8.31:1** in Clay dark;
  - inherited, Cover's 75 «↓»: 4.58:1 and 5.38:1, as round 5 measured;
  - typed: 17.50:1 and 14.39:1.
- **The page.** Its words on the count say "in the look of a value worked out, as Pile count's beside it (#1562): in italics and the muted colour, with no «↓»". The third question no longer says "the italic CSL count" alone.

**R5-2, should fix: fixed.**
- **Main merged, twice.**
  - First `85eb62cd` (`da3735ef`). The one text conflict, in `RebarXDerived.cs`, kept #1562's `FallbackKind.Derived` on Pile count and gave the CSL fallback the same (R5-1).
  - While this round was drawn, main gained #1630 (`919c1127`, the legend counts a page's other parts) and #1582 (`0e05b212`, #1501's bundles in the core). They merged cleanly (`e5b61b50`).
  - #1582's two new columns are not read by the window yet. `TableDefinitionTests`' list of unread columns now holds them beside #1132's. The UI PR takes out only #1132's.
- **Captured again.** Every state was captured again at `e5b61b50`: A 118, B 20, C 20 and #1504's before 16, each one settled, composed into 83 images. The pictures now show what main draws:
  - the legend line «Typed · Inherited ↓ · Derived» above Settings and Pile types;
  - Bar shape reference with BS 8666:2020 in Value and BS 8666:2005 in Unit.
- **Measured again.** No width moved.
  - Under A and C, Value, Unit and Source are 209, 168 and 543 px at 1100, and 209, 168 and 273 px at 600.
  - Under B they are 237, 168 and 515, and 237, 168 and 245.
  - Bar shape reference's list has two choices, so Unit counts the other one by its words. "BS 8666:2005" fits in 168 px.
- **Asserted.** `measure.py` now finds the record's rows between its horizontal gridlines, and `build.py` writes no page unless what it measures matches what the page says.
  - **The Test pile title's row.** `measure.py` counts its lines of text in Value and in Unit, for each option blank, picked and refused, at both sizes. In each Drawing sheet state, the tallest row of the last section is the title's.
  - **Q1's costs** check those counts as they state them:
    - A: one and two lines blank, two and two picked, one and three refused;
    - B: one and two, one and two, one and three;
    - C: one and one, one and one, one and two.
  - **The cut Sources.** A Source is cut when its last 9 px of ink stand no taller than 4 px: DataGridView's "…", where a letter stands taller. `measure.py` finds them in `settings-new-top` and `settings-new-design`.
  - **B against A and C.** `build.py` checks four things:
    - the three options have the same rows;
    - A and C cut the same Sources;
    - B cuts every Source A cuts;
    - B cuts exactly three more: one at the top at 600, one at the top at 1100, and one at the new rows at 600.
- **Collisions, updated.**
  - #1562, #1602, #1630 and #1582 are merged, and the mock holds them.
  - #1626 is open as a draft. It shares 7 of the mock's files and replaces Cut length rounding with a check box row. #1626 goes first, as I told the coordinator under the freeze. The UI PR then fits its rows and `FitColumns` to #1626's record, and draws Design and code and Detailing again.
  - #1595 and #1599 are still open drafts.

**R5-3, optional: fixed.** The fit's words now say what the code does, in three places:
- the comment above Unit's width in `TableRecord.cs`;
- the page's long-text paragraph;
- rows 24 and R4-1's lines in the sheet.

They say: "in a list of three or more choices, its other choices whole … a two-choice list's other one … wraps at its spaces" and "no line in Unit starts with a “·”". Q1 A's own cost ("Its other choice takes two lines in Unit") now agrees with the paragraph.

**R5-4, optional: fixed.** A paste that reads the clipboard now ends a refused one, as the grid's `ClearRefusal` does at the start of every paste:
- The paste reader tells the record whether its read worked.
- On a read that works, `ClearPasteRefusal` gives the row back the tooltips `RefusePaste` saved, clears the refusal and colours the row's problems again.
- A typed refusal and the editor's close clear it too.
- This cannot be drawn, since no capture can hold the clipboard. The UI PR's tests will paste once with a busy clipboard and then again with a free one.

**R5-5, optional: fixed.** A new state, `settings-new-top`, shows a new project's Design and code from its top, under A, B and C.
- Q1 B's pictures now show all three Sources B cuts. B's third picture shows Spiral lap's at 600 and Ring lap's at 1100, and its second shows Verticality tolerance's.
- In the first capture of this round, the state opened on the problems row, with two error lines above the table. `9cfe4a68` gave it a new project's row, as the other "new" states have. Only the last capture is used.

**R5-6, optional: fixed.** The record joins «↓» to its value with a no-break space (`HeldMark`):
- in what `RecordValueCell` shows;
- in what `FirstChoice` measures.

So a cap narrower than a choice and its mark wraps the choice at its own spaces, never the arrow alone.

**R5-7, optional: fixed.**
- The sheet's tooltip line cites `ShowCellToolTips` at its line, found by its text.
- The page's "Found and filed" list adds #1610.
- The sheet names the four runs and the folder each is in. It says that round 5's `cap5-1132-Bdesign`, `-Cdesign` and `-Btop` were made only to check a claim, and are on no page.

**Found while drawing:** nothing new to file.
