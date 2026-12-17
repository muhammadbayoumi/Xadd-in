# #623, the canvas's selection against RebarX's bars, and the dark margin (2026-12-17)

This page puts #623's two questions to the owner, before #149's stage 5 closes. The study record is #149; the finding is #623. It was built from the #149 stage-3 page's builder (`docs/platform/pages/2026-12-16-canvas-149-choices/`), with its QUESTION part rewritten and a #623 section added to the model.

The questions:
- Q1, the selection's second cue: A, a halo (the selection over a background-coloured knockout), recommended; B, move bar.1's colour away from the brand; C, both.
- Q2, the dark roles' margin: A, a 3.10:1 target, recommended (the session's own, from #623); B, keep 3.00:1 and pin the hex in Oxygen with a test.

The owner's answers, 2026-12-17, recorded on #623 issuecomment-7799821637 and #149 issuecomment-7799822625:
- Q1, the selection's second cue: «هالة حول التحديد (مُوصى به)»;
- Q2, the dark margin: «هامش 3.10:1 (مُوصى به)».

The page was created privately as the artifact "#623 · The canvas's selection against RebarX's bars, and the dark margin"; the committed `index.html` carries the `claude:search` meta line added then.

**Rebuilding it:** run this from this folder, or give the paths in full. `--repo` is the Xadd-in repository root; leave it out when the folder sits at `docs/platform/pages/<page>/` in the repository.

    python -I build.py --repo <the Xadd-in repository root> --model model.py --out index.html > question.json

**What the model reads:**
- the role colours, from `tests/Platform.Tests/Drawing/SvgPicture.cs`;
- the side pane's sizes, from `platform/mbi.window.core/WindowSizes.cs`;
- a bar's DIP width, from `modules/rebarx/mbi.rebarx.ui/Drawing/ElevationScene.cs` (`BarWidth`);
- RebarX's size-change elevation (bar.1 lapping bar.2), from `tests/RebarX.UI.Tests/Drawing/Pictures/rebarx-elevation-size-change.svg`.

Its named inputs, with their sources, are at the top of the model's #623 section: the 2 DIP selection extra (#623), the 2 DIP halo each side, the 3.10 target and the crop (the session's own), and Clay's values.

The builder asserts every number the page shows. `overlap.js` is the `mbi-ask` skill's layout check, inlined into the page. It reported "layout: clean, nothing overlaps in 6 drawings".
