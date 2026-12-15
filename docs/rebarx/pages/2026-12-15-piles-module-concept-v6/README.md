# RebarX concept page, v6 (2026-12-15)

The owner's concept page for RebarX is the artifact "Piles module concept"
(https://claude.ai/artifact/9mKjkWyxTwosBxpHWAMGBL, slug `46f961dd-e409-4de5-80fc-ca4c72741fc3`, version
`1797362423-159b`). Its plan is #310.

The owner wrote on the artifact, 2026-12-15: «لانك ابلغتنى ان الجدول موجود ولكن لا يظهر هنا لذلك اظهره حتى اارى
الترتيب فى ادخال واستخراج المعلومات ... ما اريده انك تعمل v6 فى كل حاجة». In the same message they withdrew an earlier
comment, which had asked to turn Pile types into a list of piles.

v6 is v5 with each of the six RebarX tables shown on a page.
- **Settings and Piles had no page in v1 to v5. Each has one now.** Their columns, units, options and defaults are read
  from `RebarXTables.cs` and `Inputs.cs`, and asserted.
- **The sidebar lists Input, then Output.**
  - Input: Settings, Pile types, Cage, Piles.
  - Output: Bar schedule, Drawing, Checks.
- **Each page names the tables it writes,** or says that Calculate produces it.
- **A row under the window lists the order,** and opens each page.
- **The order is a proposal waiting for the owner's word.** The Piles rows are example values.

v1 to v5 are copied unchanged, with their hashes pinned in `build.py`.

## Rebuild

    python -I docs/rebarx/pages/2026-12-15-piles-module-concept-v6/build.py . docs/rebarx/pages/2026-12-15-piles-module-concept-v6

## Adding a version

Never edit a published version file. A later version goes in a new dated folder with its own builder. That builder
copies every earlier version file unchanged and adds a row at the top of `VERSIONS` in the switcher.
