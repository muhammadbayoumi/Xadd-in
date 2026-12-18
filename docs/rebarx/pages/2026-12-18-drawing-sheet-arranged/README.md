# RebarX drawing sheet, step 11: the sheets as the owner arranged them (2026-12-18)

This is the owner's page for #660 (study #610, step 11): https://claude.ai/artifact/FXy6wqXUBkB27aQF8wauLJ (slug `75b2d428-39dd-4e15-a5a7-2a74d4a9d197`, version `1797583166-9737`). It draws P1 (`example-p1-whole-mm`) on A1 sheets as step 10's answers set them out:
- sheet 1: the plan with its coordinates table under it;
- sheet 2: the elevation with the pile cap, the three sections at 1:10, and a section through the cap at 1:20;
- the bar shapes inside the BBS.

The page asks two questions:
- **Q1, where the BBS stands.** The options: (A) on sheet 2, in the right column; (B) on a sheet 3 of its own.
- **Q2, how a bar's shape shows in the BBS.** The options: (A) a sketch in each row; (B) one sketch per shape code in a band at the table's foot.

## The owner's answers

The answers are on #660, word for word, with the date 2026-12-18.

**The two questions:**
- **Q1:** «اعتماد الخيار ب». The BBS goes on sheet 3, and sheet 2's right column carries `BAR SCHEDULE: SEE SHEET 3`.
- **Q2:** «A: Sketch in each row (Recommended)».

**Eleven comments on the page,** each one drawn into the page before the next came:
- **The notes:** they stand in the same place on every sheet, at the foot of the right column on the title block. The rest of that column stays empty on sheet 1 and sheet 3.
- **Sheet 1:** the coordinates table is its own part under the plan, enlarged so its text is 5 mm. The two are centred in the room left of the title block's column.
- **The elevation's width:** the pile is drawn at the cap section's width, D at 1:20, which is 60 mm. Its length stays not to scale.
- **The cap in the elevation:**
  - it is an outline, ended by break lines on both sides, not drawn to its true width;
  - the bars run 40Ø up into it;
  - it shows CAP TOP and SOFFIT, and a `SEE DETAIL 1` tag;
  - it has no surrounding box.
- **The cap section:** it is DETAIL 1. It stands whole over the three sections in sheet 2's middle column, centred. It shows 300 mm of pile under the cut-off, so that both fit the column's 574 mm.
- **The MASS BY SIZE table** is as wide as the BAR SCHEDULE.
- **Sheet 3:** the BBS fills the room left of the title block's column, at ×2.46. The text is then 8.6 mm. The owner was told this is not an ISO 3098 size, and that ×2 would give 7 mm; the size was not changed.

Each of these is also recorded on the code need, #788.

## Rebuild

    python -I docs/rebarx/pages/2026-12-18-drawing-sheet-arranged/build.py

The builder imports step 10's builder (`../2026-12-18-drawing-sheet-by-sheet/build.py`), which reads the model pinned in step 1's builder (#774, #768). It checks 760 numbers. It also asserts:
- every part stays inside its room;
- the cap section and the sections share the middle column.

The page's layout check reported it clean in 29 drawings.
