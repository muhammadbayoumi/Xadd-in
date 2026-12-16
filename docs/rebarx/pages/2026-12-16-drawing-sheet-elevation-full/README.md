# RebarX drawing sheet, step 2: the elevation in full, NTS (2026-12-16)

This is the owner's page for study #610, step 2: https://claude.ai/artifact/TEiEc7DzEhBbY7fP2HwpdG (slug `d477af95-c296-486e-8b0d-98c3e6b19963`,
version `1797423683-5168`). It is built from `tools/rebarx/pile_model.py` and draws P1, the model's `example-p1`.

Step 1 settled the picture: not to scale, as the window draws it, with the cage 4 × D tall in the elevation block's 524 mm of room. This page puts
five questions. Each option is the whole 220 × 574 mm block at paper size, next to an enlarged part of it, with only the asked setting changed:

1. Text heights on A1.
2. Where the call-outs stand.
3. The dimension style and which side the chain is on.
4. The level markers.
5. How bar marks show.

The owner chose the recommended option in all five, recorded word for word on #610 (issuecomment-7771150293).

## Rebuild

    python -I docs/rebarx/pages/2026-12-16-drawing-sheet-elevation-full/build.py

The builder imports step 1's builder (`../2026-12-16-drawing-sheet-elevation-drawn/build.py`). It uses that builder's `draw_pile`, `geometry`,
`sections`, `piece_marks` and the example's numbers, and writes step 1's page to a temporary file, so that page's checks still run. It checks
every number it writes against the value it came from: 535 numbers against 72 values. Each option's fit (slack or overrun, in mm) is printed
for the question. Text widths are estimated to place the pile; the page's layout check (step 1's `overlap.js`) measures the real boxes, and
reported the page clean in 30 drawings.
