# #149, the drawing canvas: four choices (2026-12-16)

This is the page that put the canvas's four stage-3 questions to the owner. The study record is #149, and the owner's answers are on #149 issuecomment-7769594435. The page was published privately as the artifact "#149 · DrawingCanvas: four choices".

The owner's answers:
- the wheel: «عجلة تكبّر (مُوصى به)»;
- the dark theme: «يتبع الثيم (مُوصى به)»;
- Fit and zoom: «زر في D2 + مفاتيح (مُوصى به)»;
- the background: «سادة (مُوصى به)».

**Rebuilding it:** run this from the repository root.

    python -I docs/platform/pages/2026-12-16-canvas-149-choices/build.py --model docs/platform/pages/2026-12-16-canvas-149-choices/model.py --out docs/platform/pages/2026-12-16-canvas-149-choices/index.html

**What the model reads:**
- the role colours, from `tests/Platform.Tests/Drawing/SvgPicture.cs`;
- the side pane's sizes, from `platform/mbi.window.core/WindowSizes.cs`;
- RebarX's elevation and section, from `tests/RebarX.UI.Tests/Drawing/Pictures/`.

The builder asserts every number the page shows. `overlap.js` is the `mbi-ask` skill's layout check, inlined into the page. It reported "clean" over 9 drawings.

**Rebuilding at this commit** gives the committed page byte for byte, except for the `claude:search` meta line, which was added when the page was published. Once #149's production palette lands, the model's sources change, so a later rebuild will differ.
