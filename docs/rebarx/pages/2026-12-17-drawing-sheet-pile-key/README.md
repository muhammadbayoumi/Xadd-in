# RebarX drawing sheet, step 7: the pile key (2026-12-17)

This is the owner's page for study #610, step 7: https://claude.ai/artifact/MHSbANJ1zhTPyHdzv75wh4 (slug `a442717b-d9a1-4dfb-9f66-1487c4bae60b`,
version `1797517944-1cf2`). It is built from `tools/rebarx/pile_model.py` and draws P1, the model's `example-p1` (24 piles). For one option it also draws the project that step 1 drew (P1, P2 and P3).

The page covers part 6, the 261 × 140 mm "Pile box / key plan" block in step 1's right-hand column, under the notes. It asks three questions:
- **Q1, what the block holds.** The options: a plan of the type's piles with a few lines, a table of the piles (mark, Easting, Northing, cut-off, toe), or both.
- **Q2, which piles the plan shows.** The options: the type's piles only, or every pile of the project.
- **Q3, a follow-up to Q1's answer: where the room comes from.** The options: the notes block's free room, or block 3 under the bar schedule.

The owner's answers are recorded word for word on #610 (issuecomment-7809234872 and -7809349185):
- **Q1:** plan and table together.
- **Q2:** the plan's piles become a setting, with values such as chosen piles, the type, or the project. A new project starts with the type.
- **Q3:** the output may span several sheets, so a part that does not fit its block continues on a further sheet.

The code need is filed as #736.

Two things are settled by sources rather than asked:
- The plan's scale is the largest that fits from ISO 5455's series. For P1 that is 1:100.
- +Y is north, because the piles table's X and Y are Easting and Northing (`RebarXTables.cs:86`).

## Rebuild

    python -I docs/rebarx/pages/2026-12-17-drawing-sheet-pile-key/build.py

The builder imports step 6's builder (`../2026-12-17-drawing-sheet-notes/build.py`), which imports steps 5 to 1 in turn, and writes their pages to temporary files only. It checks 542 numbers. It also asserts what the questions rest on:
- the recommended plan fits at a true scale with every mark written;
- the table alone fits P1;
- plan and table together do not fit the block;
- the whole project's plan drops every mark.

The page's layout check reported it clean in 7 drawings.
