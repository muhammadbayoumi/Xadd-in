# RebarX drawing sheet, step 5: the bar shapes (2026-12-17)

This is the owner's page for study #610, step 5: https://claude.ai/artifact/BRYGUevGLDfG6CnYdEbakf (slug `54688186-4b27-4112-b83e-5e7549aa9c68`,
version `1797495137-34eb`). It is built from `tools/rebarx/pile_model.py` and draws P1, the model's `example-p1`.

It puts two questions on part 4, the 261 × 160 mm bar-shapes block at the top of step 1's right-hand column:
- Q1: what the block draws. The options are one sketch per shape code with the letters A, B and C, one sketch per bar mark with its values, or the bent shapes only.
- Q2: the ring, whose shape code waits for #231. The options are to draw it with its own values, or not to draw it yet.

The owner chose the recommended option in both, recorded word for word on #610 (issuecomment-7799703376). With those answers, the block draws three sketches, `00`, `77` and the ring (`RING · CODE PENDING`), and keeps 85 mm free. That free room is noted on #660.

## Rebuild

    python -I docs/rebarx/pages/2026-12-17-drawing-sheet-shapes/build.py

The builder imports step 4's builder (`../2026-12-17-drawing-sheet-schedule/build.py`), which imports steps 3, 2 and 1 in turn. It uses
their `S`, `N`, `check`, `Out` and the example's schedule, and writes their pages to temporary files only.

It checks 60 numbers. It asserts that the ring's 956 mm centre-line and its 1200 mm lap give the schedule's 4204 mm, and that twenty sketches, one per mark, would run past the block's foot. The page's layout check reported it clean in 5 drawings.
