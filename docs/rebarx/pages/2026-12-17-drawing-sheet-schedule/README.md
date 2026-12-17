# RebarX drawing sheet, step 4: the bar schedule, second page (2026-12-17)

**Kept for the record only; not for merge.** Two sessions ran #610 step 4 from the same hand-over note. PR #661 holds the owning
session's page in this same folder name. This branch keeps the other page, which the owner also answered:
https://claude.ai/artifact/1rKyJrnYuoN3gezAqcByQ4 (slug `06e322cb-726e-4a3e-91ed-ce4b64abbb99`, version `1797485603-c359`).

The owner chose the recommended option in all four questions. On Q4 this page recommended the exact total, as Excel writes it
(41039.6), while #661's page recommended the sum of the printed rows (41039.5), so the two answers conflict. See #610.

## Rebuild

    python -I docs/rebarx/pages/2026-12-17-drawing-sheet-schedule/build.py

It imports step 3's builder, reads the columns from BbsSchedule.cs and BbsMasses.cs, and checks 748 numbers. The page's layout check reported
it clean in 10 drawings.
