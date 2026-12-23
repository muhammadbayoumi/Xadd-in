# RebarX: Cage's pile-type row, three looks (#1299, 1299c, round 7, 2026-12-23)

This page puts 1299c's design study to the owner (mbi-design stage 6): how the row above Cage's three tables marks the chosen pile type, and what the line under it says. A is concept v26's group, B is Claude's segmented control, and C is Windows' own push-like radio buttons. The real window draws each look in every state, side by side, with its measured contrast. A is recommended.

- **Artifact:** {{ARTIFACT}}
- **Record:** #1299: the stage 2 and 3 comment (-7939210696; `record/stage23-comment.md` is a copy, quoted word for word), stage 5's rounds (round 5: -7965373214; round 6: -7970645622; round 7: {{ROUND7}}), and the owner's answer, when given.
- **The mock-up:** branch `claude/vibrant-bardeen-840594`. The pictures come from `647069a1`, which merges main `2cbdb4b7` (#1626) into `e0dae5d1`; every RebarX window test and the row's own tests ran again there. The row's tests, its breaks, its twins, the 18 runs and the timings come from `e0dae5d1` (main `699381c1` merged in, with #1654 and #1668). The merge between them changes none of the files this branch changes in the platform or in RebarX's module, none of the row's tests and none of the files the page reads, which the builder checks each time.

## Where the pictures and numbers come from

- **Pictures:** the gallery (`tools/gallery`, `RebarXScenarios.TypeRowStates`), captured on a hidden desktop by `docs/platform/pages/2026-12-18-window-audit/hidden-run.ps1`, with `MBI_GALLERY_ONLY='-row-[abc]-'`, at 150 % (144 DPI). Each picture is drawn at its scenario's size, 1100 × 640 or 600 × 400. The capture's `capture.json` records every picture as composed and settled.
- **Looks A and B, the contrast theme and the tooltip:** `1299c-row-contrast.py` composes the packs' colours (`OxygenTokens.g.cs`) the way the row draws them, and writes `1299c-row-contrast.json`. `row_contrast_r6.py` adds the line's derived and inherited values, composed as `TableEditorColours.From` composes them, and `row_contrast_r7.py` adds a typed value on the line, in `foreground`; each first checks that it gets the line's own pair just as the first script did, and they write `1299c-row-contrast-r6.json` and then `1299c-row-contrast-r7.json`. `1299c-line-contrast.py` computes the line's pieces again on their own, as a check, into `1299c-line-contrast.txt`.
- **Look C:** Windows draws it, so `1299c-c-pixels.py` reads its colours from the pictures' pixels.
- **A's and B's edges:** `1299c-edges.py` reads them from the pictures' pixels.
- **Tests:** the row's tests (`tests/Platform.Tests/Window/ChoiceRow*Tests.cs`), Cage's line, legend and row-mark tests (`tests/RebarX.UI.Tests/RebarXEditingTests.CageLine.cs`) and every RebarX window test, run on hidden desktops by `hidden-test.ps1`, their reports kept as they came. The break runs change one line each on purpose, and keep the diff with the report. Round 6's new tests ran first on the code before its fix (`1299c-red9.txt`) and again after it (`1299c-green9.txt`); the merge of main `4f2c125b`'s test ran first before the merge (`1299c-red10.txt`) and again after it (`1299c-green10.txt`). `1299c-break10.txt` breaks the row's marks three ways. `1299c-rebarx-r10.txt` and `1299c-row-merge.txt` are the runs at the pictures' commit, and `1299c-cap19-cap20.txt` compares the capture taken before main's `2cbdb4b7` was merged in with the one the page shows, picture by picture.
- **Cost:** `1299c-cost12.txt` comes from a throwaway xunit probe, never committed: a choice, its three tables and its line each alone, the line again with the page's legend unhooked from the row; on a change, the content's one read, the row's left-out list, every drawing and the line's mass each alone, then the row's whole update and its own share; at 3 to 100 types, timed in a Release build, the median of 9 runs. `1299c-cost8.txt` is round 5's own run of the same probe, before the line's kinds, for a choice then and now; `1299c-cost8-ab.txt` is round 5's six alternating runs, with the line's mass and without it.
- **Other work on the same files:** `1299c-open-prs-r11.txt` lists the open PRs that change a file this branch changes, made by `open_prs.py` beside the builder: each PR's own change (its head against its merge-base with main) is laid on the main this branch holds with `git merge-tree`, and it meets this branch where one of its hunks, with three lines of context, reaches a line this branch changes (`git diff -U0 2cbdb4b7 647069a1`); hunks that reach the same change of this branch count as one place. Its header names main as GitHub had it then; from it the builder checks, with `git`, main's merges since round 6's main (`0e05b212`) and which of them change the platform, Cage's content or the core, and, where GitHub's main had moved on, that it merges into this branch with no conflict (`git merge-tree`). Where a PR's own change conflicts with the main this branch holds, its line says so; the builder lays that change on that main again with `git merge-tree` and checks where the conflict is before the page says it.
- **Sizes:** `ChoiceRow.cs`'s constants, `DrawingCanvas.cs`'s ring and halo, and `WindowSizes.cs` for the least page.
- **The owner's words:** `1299c-1377-q1a.md` keeps #1377's answer Q1 A, which the page quotes word for word.

## Files here

This folder keeps the page on GitHub, under the owner's rule of 2026-12-09 (#299). Local folders are written as `<scratchpad>` (the session's scratch folder; this study's is `<scratchpad>/1299c`), `<notes>` (its notes folder), `<parent-notes>` and `<worktree>` (its worktree).

- `index.html` and `question.json`: the page as published, and its question.
- `builder/`: `build.py` (round 5's builder), the edit files `r6-*.txt` and `r7-*.txt`, `apply_edits.py`, `build-r7.sh`, `open_prs.py`, `check.js` and the template `page.html`.
- `inputs/`: every file `build-r7.sh` reads, as they were when the page was built. `cap20-markers.md` is the capture's `markers.md`.
- `tools/`: the scripts that made those files:
  - `r10-all.ps1` runs the chain at `e0dae5d1`: the cost, the row's tests and every break, the twin runs, a capture with its pixel reads, every RebarX window test and the 18 runs; `r11-runs.ps1`, after the merge of main `2cbdb4b7`, runs every RebarX window test and the row's own tests again, takes the capture the page shows with its pixel reads, and measures the open PRs; `cap_compare.py` compares two captures picture by picture;
  - `r10-red.ps1` ran the merge of main `4f2c125b`'s test before the merge, and `r10-green.ps1` after it; `merge-suites.ps1` ran the three projects main and this branch both touch, whole, after that merge; `r10-rowmark.ps1` ran Cage's tests with the row-mark test before it was committed;
  - `r10-breaks.ps1` and `r10_break.py` make the row's marks' three breaks; `r9-breaks.ps1` and `r9_break.py` round 6's ten; `r8-breaks.ps1` and `r8_break.py` the line's eleven; `r7-breaks.ps1` and `r7_break.py` the legend's four; `keys-and-break-r6.ps1` the six before them; `r9-red.ps1` and `r9-green.ps1` ran round 6's new tests before its fix and after it;
  - `twin-runs-r6.ps1` runs the twins, and `run-set.ps1` the 18 runs;
  - `cost-run12.ps1` puts the probe `CostProbe12.cs.txt` into the RebarX window tests for one run and deletes it after; `cost12-header.txt` is the header it writes;
  - `cost-run8.ps1` put round 5's probe, `CostProbe8.cs.txt`, there the same way, and `cost-ab.ps1` ran it six times, alternately with the line's mass and without it;
  - `1299c-row-contrast.py`, `row_contrast_r6.py`, `row_contrast_r7.py`, `1299c-line-contrast.py` (with its `1299c-line-contrast.txt`), `1299c-c-pixels.py`, `1299c-edges.py`, `1299c-body-check.py` and `1299c-compose-check.py` read the colours, edges and pictures.
- `record/`: stage 2 and 3's comment (`stage23-comment.md`), stage 5's rounds 1 to 5 as posted on #1299, `round6/`: the reviewers' brief (`r6-common.md` with `r6-tail-1.md` or `r6-tail-2.md`), their reports and the round's record, `round7/`: round 7's brief and reports, and `review.md`, round 7's record, which section 9 ends with.

## Rebuilding the page

The round-7 builder is `build.py` with the edit files applied in order by `apply_edits.py`, round 6's and then round 7's; each edit replaces whole lines, and fails unless its old lines occur exactly once. From `builder/`:

```
cp build.py build-r7.py
for e in r6-page.txt r6-page2.txt r6-page3.txt r6-page4.txt r6-round5.txt r6-page5.txt r6-page6.txt r6-page7.txt r6-page8.txt r6-page9.txt r6-page10.txt r6-page11.txt r6-page12.txt r6-page13.txt r6-page14.txt r6-page15.txt r7-page.txt r7-page2.txt r7-page3.txt r7-page4.txt r7-page5.txt r7-page6.txt r7-page7.txt r7-page8.txt r7-page9.txt r7-page10.txt r7-page11.txt r7-page12.txt r7-page13.txt; do python -I apply_edits.py build-r7.py $e || break; done
```

`build-r7.sh` runs it with every input. It runs from its own folder, wherever it is called from, and reads three folders, each an environment variable whose default is this folder's layout: `IN`, the measured files (`../inputs`); `REC`, the record (`../record`: `stage23-comment.md`, and `review.md`, read when it is there); and `W`, a checkout of the pictures' commit, `647069a1` (by default the checkout this folder sits in, five folders up, which is that commit only on the study's branch: elsewhere, point `W` at a worktree of it). The files it reads from `W` are as `e0dae5d1` has them, which the builder checks.

The pictures are not here. Make them again at `647069a1`: run the gallery there with `MBI_GALLERY_ONLY` as the capture's line in `tools/r11-runs.ps1` gives it, through `docs/platform/pages/2026-12-18-window-audit/hidden-run.ps1`. Then, with the capture's folder:

```
sh build-r7.sh <capture folder> 1299c-c-contrast-cap20.json 1299c-edges20.json 1299c-runs-r9.txt 647069a1 out e0dae5d1
```

`build-r7.py` checks its work, and writes no page when a check fails:
- every ratio, time, size and scale on the page (`n:1`, `n ms`, `n DIP`, `n px`, `n %`) must be one it put from those files;
- every one of the capture's pictures must be on the page, captured whole, and every row crop must hold the row's whole marker box;
- every quote must stand word for word in its source: the study's map rows in `stage23-comment.md`, the owner's Q1 A in `1299c-1377-q1a.md`;
- every test the page names must be in the test files, and every run's report must say what the page says of it;
- the pictures' commit must merge main into the tests' commit and bring main's files alone, none of them a file this branch changes in the platform or in RebarX's module, one of the row's tests, or a file the page reads.

When the page loads, `checkLayout()` (`check.js`, inlined) checks that every picture loaded, that no caption lies over its picture, that no two figures overlap, and that the page does not scroll sideways, at 1009 and 375 px wide.

`question.json` holds the question in the question tool's form, with each option's numbers.

Xadd-in has no `mbi-ask` profile. This page was built from the gallery as its model, as the skill allows.
