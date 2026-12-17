# RebarX drawing sheet, step 4: the bar schedule (2026-12-17)

This is the owner's page for study #610, step 4: https://claude.ai/artifact/9jtDDWDaFFKmNEAvgd85wE (slug `46c5e843-9eae-4aa0-b5cc-7078c75e9251`,
version `1797485685-5c09`). It is built from `tools/rebarx/pile_model.py` and draws P1, the model's `example-p1`.

It puts four questions on part 3, the 340 × 444 mm bar-schedule block of step 1's sheet: the columns on a sheet of one type, where the
schedule stands, the mass tables, and totals and rounding. Step 2's answers carry over (text 3.5 and 5 mm), and the elevation's
`10T25-P1-01` is read from the schedule's No. in each, Type and size and Bar mark. The owner chose the recommended option in all four,
recorded word for word on #610 (issuecomment-7799089586). Q4's answer needs a code change, filed as #659; the free room in the block is
#660.

## Rebuild

    python -I docs/rebarx/pages/2026-12-17-drawing-sheet-schedule/build.py

The builder imports step 3's builder (`../2026-12-16-drawing-sheet-sections/build.py`), which imports steps 2 and 1 in turn. It uses
their `S`, `N`, `check`, `Out` and the example's schedule, and writes their pages to temporary files only. It checks 768 numbers and asserts
the rounding finding (41039.6 printed today against 41039.5 and 41039.7 added up). The page's layout check reported it clean in 10 drawings.
