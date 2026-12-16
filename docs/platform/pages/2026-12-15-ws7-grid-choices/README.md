# W-S7, the editable grid: the stage-3 choices page (2026-12-15)

The page put the editable grid's (`TableEditor`) row height to the owner. It is built on the RebarX concept v12's
Piles page (`docs/rebarx/pages/2026-12-15-piles-module-concept-v12/v12.html`), as the owner asked: «راجع الاول جلسة
concept». Artifact: "W-S7: الجدول القابل للتحرير" (slug `d91a1a09-68c7-40a9-b234-1fb375f714a8`), version
`1797366170-8ca0`. The study record is #147, and the plan is #306 (W-S7).

The page lists what the concept and earlier answers settle without a question:
- **Headers:** words only, with the units in the description line (the owner's answer 2, #310 -7584260191).
- **A row with an error or a warning:** the owner chose «دائرة Windows للاثنين (أصلي)» earlier the same day.
- **Adding a row:** an "Add pile" button.

The owner's answers are in #147 issuecomment-7748702806:
- **Row height:** «28 بكسل (D19 وSupabase)».
- **The skeleton while loading:** «نعم، نفس الهيكل (مُوصى به)».

## Rebuild

    python -I docs/platform/pages/2026-12-15-ws7-grid-choices/build.py . docs/platform/pages/2026-12-15-ws7-grid-choices/index.html

The builder reads:
- the concept's Piles data and cell height;
- `platform/mbi.window.core/WindowSizes.cs`.

It asserts every number the page shows. `overlap.js` is the `mbi-ask` layout check, which the page runs on load.
