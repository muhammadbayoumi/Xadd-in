# RebarX: how the pile section draws its concrete (#1258, 2026-12-21)

The owner asked to see the options as real output before answering: «عاوز اشوف الامثلة دى حقيقية حتى استطيع الاجبة ولا اطلب تعديل». Artifact: https://claude.ai/artifact/6VQbKjKNzzU8sKHRJFefYm

Every picture is the project's own output: `SectionScene` and `ElevationScene` (through `PileDrawings.Draw` on the sample pile P1 of `tests/RebarX.UI.Tests/Fixtures.cs`), the real palettes, the real `SceneRenderer` drawing to an in-memory bitmap (no window), and the real `SheetPdf` rasterised with PyMuPDF. Only the section's concrete layer differs between the options. The harness patches that layer in memory. Option B's print also needs `option-b-print.patch`, applied for the run only and never committed.

- A (recommended): a filled `Polygon` circle in `drawing.concrete`, the elevation's own role and 35 % wash.
- B: the opaque `Dot` in a role of its own (dark #A8A398, contrast the window colour, print a fixed #A6A6A6).
- C: today's opaque `Dot` in `drawing.concrete`.

Rebuild (from this folder, the repository's root as `REPO`):

    git apply option-b-print.patch        # from the repository root
    dotnet build harness -c Release
    harness/bin/Release/net48/Harness.exe <work>
    git checkout -- platform/mbi.platform/Drawing/PrintPalette.cs
    python raster.py <work>
    python build.py <work> .

`build.py` checks that every number on the page comes from `data/facts.json` (the model, the palettes and pixels sampled in the pictures) or `data/print-samples.json`. `overlap.js` checks on load that no picture or caption runs past its figure.
