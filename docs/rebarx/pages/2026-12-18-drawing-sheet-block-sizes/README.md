# RebarX drawing sheet, step 9: the block sizes and the continuation sheet (2026-12-18)

This is the owner's page for #660 (study #610, step 9): https://claude.ai/artifact/WTCkbRXq9FSprJbz5VFuqz (slug `ee8199f1-f025-4992-b3e8-cd95a1be4119`, version `1797580336-6d62`). It draws P1, the model's `example-p1-whole-mm` (24 piles), as whole A1 sheets, assembled from the parts that steps 2 to 8 draw with the owner's answers.

The page asks two questions:
- **Q1, how tall each block is.** The options: blocks sized to what they hold (one sheet for P1); step 1's fixed blocks (the key goes to a second sheet); or a new fixed template with the key under the schedule.
- **Q2, how a part that does not fit continues.** The options: it moves whole; or it splits at its seam. The case drawn is P1 with 84 piles, laid out in memory by the model's `grid`.

The owner's answers are on #660 (issuecomment-7834246682), word for word. The output is laid out by sheet:
- sheet 1, the coordinates;
- sheet 2, the elevation, which must show the pile cap, and the sections;
- sheet 3, the BBS, when sheet 2 has no room for it.

Q2 was settled by that answer. Step 10 (`../2026-12-18-drawing-sheet-by-sheet/`) asks what it left open.

## Rebuild

    python -I docs/rebarx/pages/2026-12-18-drawing-sheet-block-sizes/build.py

The builder imports step 8's builder (`../2026-12-18-drawing-sheet-title-block/build.py`), which imports steps 7 to 1. It checks 1,793 numbers. It also asserts:
- the sheet count of each option;
- the key fits sheet 1 under A for P1 and not for 84 piles;
- every block stays inside the frame.

The page's layout check reported it clean in 43 drawings.

Step 1's builder now reads the model from commit `03cb6ca` through `git show`, and takes the case `example-p1-whole-mm` (#774).
- #670 made the cut lengths round up to 25 mm.
- #669 gave the ring BS 8666's shape 75.

Either change stopped steps 4 to 8 from rebuilding. The pages record what the owner answered on, so they keep that model.
