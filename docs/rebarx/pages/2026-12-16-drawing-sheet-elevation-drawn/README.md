# RebarX drawing sheet, step 1: the parts and the elevation (2026-12-16)

This is the owner's page for study #610: https://claude.ai/artifact/RU2dz8byrr2PQHpmvKp7Pf (slug `c6216b3b-d00f-4ff2-a568-f91fca3e5d12`,
version `1797419331-6523`). It is built from `tools/rebarx/pile_model.py`. P1 is the model's `example-p1`. P3, D 800 with a 30 m
cage, is added in memory to test a long cage.

The page draws:
1. **The sheet's seven parts:** an A1 landscape sheet per pile type.
2. **Three ways to fit a long cage:** A, 1:50 broken where needed; B, not to scale, as the window; C, 1:50 laid horizontally.
3. **Twelve numbered details** on P1's elevation.

The owner's answers, recorded on #610: «السبعة مؤقتا الان نبدا فى Elevation», «ب: بلا مقياس كالنافذة» and «الـ 12 كلها (مُوصى به)».

## Rebuild

    python -I docs/rebarx/pages/2026-12-16-drawing-sheet-elevation-drawn/build.py

The builder checks every number it writes against the model value it came from: 216 numbers against 116 values. `--table`
prints each one. `mbi_ask_builder.py` and `overlap.js` are mbi-ask's builder skeleton, copied here so that the page rebuilds
from the repository alone.
