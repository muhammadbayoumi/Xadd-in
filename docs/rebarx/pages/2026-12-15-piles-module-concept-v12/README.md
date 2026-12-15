# RebarX concept page, v12 (2026-12-15)

The owner's concept page for RebarX is the artifact "Piles module concept"
(https://claude.ai/artifact/9mKjkWyxTwosBxpHWAMGBL, slug `46f961dd-e409-4de5-80fc-ca4c72741fc3`, version
`1797365443-a1b5`). Its plan is #310.

v12 is v11 with the owner's words of 2026-12-15: «فى صفحة Piles اختفى الجدول الادخال الاساسى! ضيف الرسم والوصف لباقي
الجداول».

- **The fix:** in v11 the Piles table shrank to its header row. The window's main area is a flex column, and the sketch
  under the table squeezed the table's scroll box. v12 stops the main area's children from shrinking.
- **A sketch and descriptions under every input table:** Preferences, Pile types, the three zone tables and Piles. The
  descriptions of Preferences follow `Inputs.cs`, and the builder asserts their key phrases. Each zone description
  list matches the columns v1's zone table draws.

v1 to v11 are copied unchanged, with their hashes pinned.

## Rebuild

    python -I docs/rebarx/pages/2026-12-15-piles-module-concept-v12/build.py . docs/rebarx/pages/2026-12-15-piles-module-concept-v12

## Adding a version

Never edit a published version file. A later version goes in a new dated folder with its own builder. That builder
copies every earlier version file unchanged and adds a row at the top of `VERSIONS` in the switcher.
