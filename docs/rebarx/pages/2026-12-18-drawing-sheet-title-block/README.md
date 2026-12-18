# RebarX drawing sheet, step 8: the title block (2026-12-18)

This is the owner's page for study #610, step 8: https://claude.ai/artifact/8ua21cftfDyuuJT9g8UDnw (slug `4006fe8f-116e-4362-bbd2-e1284ecc3d20`, version `1797575730-0371`). It is built from `tools/rebarx/pile_model.py` and draws P1, the model's `example-p1` (24 piles, two sheets).

The page covers part 7, the 261 × 80 mm "Title block" at the foot of step 1's right-hand column. It asks two questions:
- **Q1, what the block holds.** The options: the fields ISO 7200 names, with RebarX filling what the model knows; step 1's six fields; or the firm's own block from a DXF file.
- **Q2, each sheet's drawing number.** The options: a Settings prefix + the type + the sheet; or one number per type, typed in the pile types table.

The owner's answers are recorded word for word on #610 (issuecomment-7832718381):
- **Q1:** the ISO 7200 fields, in seven rows that fill the block.
- **Q2:** «المستخدم ولو مش متاح يكتب تلقائيا»: the number the user types for the type, and where none is typed, the automatic `<prefix>-<type>-<sheet>`.

The code need is filed as #755.

Three things are settled by sources rather than asked:
- The date is written as ISO 8601 (ISO 7200).
- The scale field says AS SHOWN, because ISO 5455 puts the other scales beside their views.
- Field labels are 2.5 mm, from ISO 3098's series.

## Rebuild

    python -I docs/rebarx/pages/2026-12-18-drawing-sheet-title-block/build.py

The builder imports step 7's builder (`../2026-12-17-drawing-sheet-pile-key/build.py`), which imports steps 6 to 1 in turn, and writes their pages to temporary files only. It checks 40 numbers. It also asserts:
- every value fits its cell;
- option A carries more fields than B;
- the automatic numbers differ sheet by sheet, and a typed number repeats.

The page's layout check reported it clean in 5 drawings.
