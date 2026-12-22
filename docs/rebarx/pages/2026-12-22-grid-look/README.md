# RebarX's grid: four questions on how its values look (#1377, 2026-12-22)

This page puts stage 6 of #1377's design study to the owner. It holds:
- the four questions on the grid's look: values, units, the row header and the new row;
- the rows the sources settle, shown for review;
- the result tables;
- the reference sheet;
- the review's result;
- every picture, in every theme drawn.

Each option is drawn as the real window, at 1100 × 640 and at the minimum 600 × 400, side by side, at 150 %. The recommended option comes first.

- **Artifact:** https://claude.ai/artifact/1h9E3YbCK5NsqeqUfEUkbT
- **Record:** #1377. The page quotes three of its comments word for word, copied into `record/`:
  - `stage12.md` is -7939565963, stages 1 and 2: the intake, the reference map and the contrast table;
  - `stage4.md` is -7948501815, stage 4: the mock-up and the reference sheet;
  - `stage5.md` is -7952938895, stage 5: the review's result and the questions.

## Where the pictures come from

The model is the window itself: the gallery's captures of the mock-up branch `mock/1377-grid-look-2` at `7c4c036a`, round 3, which holds main at `92da7637`. The re-check's two commits after it, `4aee8770` and `127d0e31`, change no picture: the 54 Clay light states recaptured at `127d0e31` match round 3's pixel for pixel. The branch never merges.

- Its scenarios are the `-1377-` states in `tools/gallery/RebarXScenarios.cs` on that branch.
- They were captured on a hidden desktop at 150 % by `docs/platform/pages/2026-12-18-window-audit/hidden-run.ps1`.
- `compose.py` puts each state's two sizes side by side and writes `shots/` with `shots.json`, which names the capture files each picture was made of.
  - Clay light, the theme the owner chooses from, keeps three quarters of the capture's pixels. The other themes keep half.
  - A capture that is not settled stops it.
- The full-size captures are not in the repository. They are in the RebarX UI lane's notes folder, under `1377-mock-r3`, with the gallery's `capture.json`.

## Rebuilding the page

From this folder:

```
python -I build.py --shots shots --record record --repo <an Xadd-in checkout> --out index.html
```

It also writes `question.json`, the four questions in the question tool's form, with each option's words from the record.

`build.py` writes no page while any of these checks fails:
- every quoted passage stands word for word in the record file it names;
- every number in the page's own words is tied to a value it read:
  - from `shots.json`: the sizes, the scale and the counts;
  - from the code: today's row header width, `TableEditor.cs`'s `RowHeaderWidth`;
- every picture in `shots.json` is on the page, and each is made of both sizes;
- the four questions each have exactly one recommended option, placed first.

Planted errors stop it: a typed number, an altered quote, a value shown wrong and a picture left out.

When the page loads, `checkLayout()` (from `overlap.js`, inlined) reports any of these:
- a picture that did not load;
- a picture wider than its frame;
- a caption over its picture;
- a page wider than the window.

The skill's own check measures SVG labels, and this page has none.

Xadd-in has no `mbi-ask` profile yet (#685), so the page follows the skill's own defaults.
