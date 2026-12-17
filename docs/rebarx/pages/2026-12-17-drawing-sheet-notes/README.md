# RebarX drawing sheet, step 6: the notes (2026-12-17)

This is the owner's page for study #610, step 6: https://claude.ai/artifact/55FwRcTYeoMwRNs6hYpKNn (slug `20fcbc5d-c170-4389-92cd-8650c90b5dff`,
version `1797498393-5689`). It is built from `tools/rebarx/pile_model.py` and draws P1, the model's `example-p1`.

It puts two questions on part 5, the 261 × 194 mm notes block in step 1's right-hand column, under the bar shapes:
- Q1: what the block holds. The options are the model's notes with lines for the user's own notes, the model's notes alone, or the user's lines alone.
- Q2: how a lap is written. The options are in bar diameters and in mm, in mm only, or in bar diameters only.

The owner chose the recommended option in both, recorded word for word on #610 (issuecomment-7802761087). With those answers, the block holds nine notes from the model's inputs: cover, laps as `60d = 1500 (H25)`, stock length, the spiral's end turns, and the rounding step. Under them come four `PROJECT NOTES` lines the user types in Settings, filed for the code as #681. The block keeps 80 mm free, noted on #660.

The block is drawn as two answers set it, though neither is built yet: BS 8666:2005 and its letter H (#669), and rounding to 25 mm (#670). The compliance line's source is BS 8666:2000 clause 5.4, from the owner's copy.

## Rebuild

    python -I docs/rebarx/pages/2026-12-17-drawing-sheet-notes/build.py

The builder imports step 5's builder (`../2026-12-17-drawing-sheet-shapes/build.py`), which imports steps 4 to 1 in turn, and writes their pages to temporary files only. It checks 99 numbers, and asserts that each lap is the model's preference times the bar, and that the longitudinal and ring laps match what the elevation and the shapes drew. The page's layout check reported it clean in 6 drawings.
