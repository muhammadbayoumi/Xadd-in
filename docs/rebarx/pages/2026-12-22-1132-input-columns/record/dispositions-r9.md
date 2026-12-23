## #1132 step 3, stage 5 round 9: what was done with each finding on Q3

Round 9's review of Q3 is -7973125756: no must fix, five should fix (R9-1 to R9-5) and seven optional (R9-6 to R9-12). The review confirmed Q3's ten outcomes by hand. Each finding is answered below; ten are done, one in part, and one is declined in part. The page's builder takes them as `patch_build_r9d.py`, after r9 (Q3), r9b (round 8's concept items) and r9c (the record's ids). Stage 5's tenth round reviews round 9's change and these answers.

**Should fix**
- **R9-1, done.** Q3 no longer says the owner chose A on #147's row 28. The record says otherwise:
  - stage 3's answers name row 28 among the N rows "answered from the sources" (#147 -7748702806);
  - -7761004514 settles it as class R;
  - the owner reviewed that answer with the stage-6 pictures, and his three choices there are elsewhere (-7768873517).

  So Q3 cites it as it is: "#147's row 28, which the grid's study settled from the sources and you reviewed with its pictures (#147 -7761004514, -7768873517)". "Two settled rules meet here" replaces "Your two decisions meet here".

  The label began in #1643 -7970715628, and went into the coordinator's ruling (-7971711132), #1658, #1378's merge note (-7971580293) and round 9's brief. A comment on #1658 says so (-7973126641), and the coordinator is told with the page.
- **R9-2, done the first way.** Q3 now says why the order is not on offer: "This order is not asked here: the coordinator ruled it, to match v26 under your rule (#1644; #1132 -7970605970)." The table's last column "shows that order only to compare". The sentence about To confirm's two answers is gone.

  Offering the other order as C needs the coordinator's word. The ruling (-7971711132) sets Q3's question as whether such a paste should be taken, so the page does not add C. The message that sends the page offers C to the coordinator.
- **R9-3, done.** Each option carries its counts, on the page and in question.json, which takes the same words:
  - A: "As today, 5 of the table's 10 pastes are refused, each whole, with nothing written";
  - B: "Once the study lands, the window takes all 10 of the table's pastes, each value still checked against its column; until then, as A".

  Both counts are computed from the cases.
- **R9-4, done.**
  - Q3's first paragraph says the zone tables already refuse a zone row copied whole, at From–to, after Length.
  - A's source gives them as its precedent (#1643 -7970715628).
  - B names its reach: Pile types and the three zone tables, for the longitudinal bars, the spiral and the rings; their From–to, and their Type and No. where a type is chosen.
  - The rule reads "a column that takes no input, such as a result", as the code refuses any read-only column.
- **R9-5, done.** A's cost names the window's own copy. Today's copy starts with a blank field and holds the × and the results (#1664, open). Once #1664 lands, the copy holds Excel's columns in Excel's order, so under A it too goes back in two pastes.

**Optional**
- **R9-6, done.**
  - The × gets one sentence: it takes no value, and a paste passes over it.
  - The seventh row is now "A type's values without its name, from a workbook made before #1132". It keeps Diameter to Bottom cover, the block #1643 probed, so each of the probe's four maps onto one row. In a #1132 workbook the block runs to Test pile, and the outcome is the same.
- **R9-7, done in part.**
  - Q3 says what Taken rests on: "Taken means the block reaches no column that takes no input: each value is still checked against its column, as a typed one is."
  - It says the table applies the grid's paste rule to the order the Pile types pictures draw.
  - It says #1643 ran 4 of the 10 in the window, at #1607's head, before #1132's two inputs.
  - Not done: a gallery dump of the window's column order. It would cost a mock change and a fifth capture run, and change no outcome. The review's own check of all ten, by hand against `PasteText`, agrees with the table.
- **R9-8, done.**
  - #1643's comment is in the page's record, as `probe-1643.md` (#1643 -7970715628). The refusal's words, «Error: [words pending #296]», are a quote the builder checks word for word against it.
  - The builder checks the four probed cases against what the probe saw, and writes no page if one differs.
  - The probe's count is a digit now, so the number check sees it.
  - The footer says "quoted from the record".
- **R9-9, done.** Every wording point is taken:
  - "all 10";
  - "3 rows of 1 value", beside "3 rows of 8 values";
  - "Pile count to Bottom cover";
  - "on Mass per pile, in the paste's first row";
  - B's place explained: "in the platform's grid, which every module's tables share: its own piece of work, outside RebarX's four tracks";
  - "the core PR and the UI PR";
  - the count sentence in the active voice, "As drawn, the window takes 5 of these 10 pastes from Excel and refuses 5", which reads at 0, 1 and many.
- **R9-10, done in part.**
  - Done: A's cost says that #296 is paused, so its words have no date (#1658).
  - Declined: that the refusal says nothing to a screen reader. #1610 itself says the grid's own refusals are announced. A refused paste goes through `RefusePaste` to `ShowRefusal` (`platform/mbi.platform/Window/Table/TableEditor.Input.cs`, at the mock), and that is the announced path #1610 names. #1610 is about the record's refused value.
  - Declined: a picture of the refusal. It would need a gallery state and another capture run, for words Q3 quotes and the builder checks. W-S7's stage-6 page drew the same refusal over From (`docs/platform/pages/2026-12-16-ws7-stage6/SHEET.md:16`).
- **R9-11, done.** The builder's docstring and the page's search line name Q3. The README's title says three questions.
- **R9-12, done.** To confirm's CSL item reads "as Pile count's (#1562)", without "beside it".

**The page** builds clean at 429 KB, with 87 pictures and 7 checked quotes. The layout check is clean at 1024, 720 and 375 px. At 375 px, Q3's table scrolls inside its box. Q3 was looked at once as drawn.
