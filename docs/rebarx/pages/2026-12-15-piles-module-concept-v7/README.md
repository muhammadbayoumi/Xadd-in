# RebarX concept page, v7 (2026-12-15)

The owner's concept page for RebarX is the artifact "Piles module concept"
(https://claude.ai/artifact/9mKjkWyxTwosBxpHWAMGBL, slug `46f961dd-e409-4de5-80fc-ca4c72741fc3`, version
`1797362887-ba57`). Its plan is #310.

The owner asked on 2026-12-15: «فى دراسة مسجلة عن بعض المعلومات الغير مسجلة موجودة فى دراسة منفصلة زى مثلا depth pile
cap شوفها بحيث نشوف الشكل النهائى حتى لو هيتم بنائها فى مراحل متقدمة».

The study is #344, pile head and toe detailing (2026-12-13, commit a581a2b). Plan #310 never names it. v7 is v6 with
its inputs drawn where they would sit. Each is marked **Later · #344** in a dashed frame:

- **Head and toe**, a new Input page after Piles. It holds, for each pile type:
  - cap depth;
  - embedment;
  - clear space below the cap top;
  - required Ld;
  - critical section;
  - projection P;
  - toe setback.
  Under them sit the check `Ld ≤ P − a ≤ available − a` and the change it makes to the schedule.
- **Settings:** the project's reference (ACI 318-19 as the example, selectable per project), the bar-mass formula
  μ = ρπd²/4, and a grey source beside each option.
- **Bar schedule:** the label **Cage only** when a type has no head and toe detail.

The numbers are the study's example D1, recomputed by `build.py` and asserted against the figures #344 states: 11,925 →
12,825 mm, 14,025 mm, 25.2 m and 62.15 kg. Where the detail is kept, a new table or columns in PileTypes, is still open
in the study.

v1 to v6 are copied unchanged, with their hashes pinned.

## Rebuild

    python -I docs/rebarx/pages/2026-12-15-piles-module-concept-v7/build.py . docs/rebarx/pages/2026-12-15-piles-module-concept-v7

## Adding a version

Never edit a published version file. A later version goes in a new dated folder with its own builder. That builder
copies every earlier version file unchanged and adds a row at the top of `VERSIONS` in the switcher.
