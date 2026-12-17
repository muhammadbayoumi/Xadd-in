# RebarX: cut lengths rounded up to 25 mm or to 1 mm (2026-12-17)

This is the owner's page for finding #670: https://claude.ai/artifact/WdZYqu1dp4krPsgerRSCJW (slug `eff3db1c-932e-48d6-85ff-4964ca549a4b`,
version `1797497174-b900`). It is built from `tools/rebarx/pile_model.py` and draws P1, the model's `example-p1`.

It asks one question. Should each bar's cut length be rounded up to a multiple of 25 mm, as BS 8666:2000 clause 7.1 asks, or
up to 1 mm, as the model and the core do today? It draws P1's bar schedule once for each option. The schedule has step 4's 12 columns
(#610), each mass to 0.1 kg, and every total is the sum of the printed rows (#610, Q4). Each cell that differs from today is tinted.

- A (recommended): 3 marks of 8 change, in length and mass only. P1-05 goes from 1249 to 1250, P1-07 from 4219 to 4225,
  and P1-08 from 4204 to 4225. T12 gains 0.2 kg and T20 gains 12.4 kg. The total goes from 41039.5 to 41052.1 kg (+12.6, 0.03%).
- B: as today, 41039.5 kg.

The owner answered «ضمن options داخل صفحة settings», then chose «25 مم (مُوصى به)» as the setting's first value
in a new project. Both answers are recorded word for word on #670 (issuecomment-7800459860).

The 25 mm comes from the owner's copy of the 2000 edition. The CADS BS 8666:2005 shapes guide does not reproduce clause 7.1. The
page keeps today's letter `T` and the ring with no shape code. The owner's choice of BS 8666:2005 as the first reference (#669) is
not built yet.

## Rebuild

    python -I docs/rebarx/pages/2026-12-17-length-rounding/build.py

The builder imports step 4's builder (`../2026-12-17-drawing-sheet-schedule/build.py`), which imports steps 3, 2 and 1 in
turn. It uses their `S`, `N`, `check`, `Out`, `rnd` and the example's case, and writes their pages to temporary files only.
Option A is the model run again with `ceil_mm` patched in memory to round up to 25 mm. `pile_model.py` is not changed.

The builder checks 188 numbers. It asserts that option B is step 4's schedule. It asserts that only the lengths move: counts,
sizes, A and B stay the same, and C keeps the same per-turn length. It asserts that no model warning comes or goes, and that the
changed cells are Length and Mass for P1-05, P1-07 and P1-08. Headless Edge printed nothing on this machine, so the page's layout
check ran in the app's browser pane instead. It reported "layout: clean, nothing overlaps in 2 drawings".
