# RebarX: Cage's pile-type row, three looks (#1299, 1299c, round 6, 2026-12-23)

This page puts 1299c's design study to the owner (mbi-design stage 6): how the row above Cage's three tables marks the chosen pile type, and what the line under it says. A is concept v26's group, B is Claude's segmented control, and C is Windows' own push-like radio buttons. The real window draws each look in every state, side by side, with its measured contrast. A is recommended.

- **Artifact:** not published yet: the page goes to the owner when stage 5's round 6 returns no must or should fix
- **Record:** #1299: the stage 2 and 3 comment (-7939210696; `stage23-comment.md` is a copy, quoted word for word), stage 5's rounds (round 5: -7965373214; round 6: under review), and the owner's answer, when given.
- **The mock-up:** branch `claude/vibrant-bardeen-840594` at `b8ca0f4c` (main `0e05b212` merged in, with #1630). The pictures, the tests and the timings all come from that commit.

## Where the pictures and numbers come from

- **Pictures:** the gallery (`tools/gallery`, `RebarXScenarios.TypeRowStates`), captured on a hidden desktop by `docs/platform/pages/2026-12-18-window-audit/hidden-run.ps1`, with `MBI_GALLERY_ONLY='-row-[abc]-'`, at 150 % (144 DPI). Each picture is drawn at its scenario's size, 1100 × 640 or 600 × 400. The capture's `capture.json` records every picture as composed and settled.
- **Looks A and B, the contrast theme and the tooltip:** `1299c-row-contrast.py` composes the packs' colours (`OxygenTokens.g.cs`) the way the row draws them, and writes `1299c-row-contrast.json`. `row_contrast_r6.py` adds the line's derived and inherited values, composed as `TableEditorColours.From` composes them, after checking that it gets the line's own pair just as the first script did, and writes `1299c-row-contrast-r6.json`.
- **Look C:** Windows draws it, so `1299c-c-pixels.py` reads its colours from the pictures' pixels.
- **A's and B's edges:** `1299c-edges.py` reads them from the pictures' pixels.
- **Tests:** the row's tests (`tests/Platform.Tests/Window/ChoiceRow*Tests.cs`), Cage's line and legend tests (`tests/RebarX.UI.Tests/RebarXEditingTests.CageLine.cs`) and every RebarX window test, run on hidden desktops by `hidden-test.ps1`, their reports kept as they came. The break runs change one line each on purpose, and keep the diff with the report.
- **Cost:** `1299c-cost10.txt` comes from a throwaway xunit probe, never committed: a choice, its three tables and its line each alone, the line again with the page's legend unhooked from the row, the drawings' left-out list, and the line's mass, at 3 to 100 types, timed in a Release build, the median of 9 runs. `1299c-cost8.txt` is round 5's own run of the same probe, before the line's kinds, for a choice then and now; `1299c-cost8-ab.txt` is round 5's six alternating runs, with the line's mass and without it.
- **Other work on the same files:** `1299c-open-prs-r8.txt` lists the open PRs that change a file this branch changes, made by `open_prs.py` beside the builder: each PR's own change (its head against its merge-base with main) is laid on the main this branch holds with `git merge-tree`, and it meets this branch where one of its hunks, with three lines of context, reaches a line this branch changes (`git diff -U0 0e05b212 b8ca0f4c`); hunks that reach the same change of this branch count as one place. Its header names main as GitHub had it then; from it the builder checks, with `git`, which merges main gained after the main this branch holds, and that merging that main into this branch conflicts at one place alone (`git merge-tree`), the one the page names.
- **Sizes:** `ChoiceRow.cs`'s constants, `DrawingCanvas.cs`'s ring and halo, and `WindowSizes.cs` for the least page.
- **The owner's words:** `1299c-1377-q1a.md` keeps #1377's answer Q1 A, which the page quotes word for word.

## Rebuilding the page

The round-6 builder is `build.py` (round 5's) with the edit files `r6-*.txt` applied in order by `apply_edits.py`; each edit replaces whole lines, and fails unless its old lines occur exactly once:

```
cp build.py build-r6.py
for e in r6-page.txt r6-page2.txt r6-page3.txt r6-page4.txt r6-round5.txt r6-page5.txt r6-page6.txt r6-page7.txt r6-page8.txt r6-page9.txt r6-page10.txt r6-page11.txt r6-page12.txt r6-page13.txt r6-page14.txt r6-page15.txt; do python -I apply_edits.py build-r6.py $e; done
```

`build-r6.sh` runs it with every input:

```
sh build-r6.sh cap17 1299c-c-contrast-cap17.json 1299c-edges17.json 1299c-runs-r7.txt b8ca0f4c out b8ca0f4c review.md
```

`build-r6.py` checks its work, and writes no page when a check fails:
- every ratio, time, size and scale on the page (`n:1`, `n ms`, `n DIP`, `n px`, `n %`) must be one it put from those files;
- every one of the capture's pictures must be on the page, captured whole, and every row crop must hold the row's whole marker box;
- every quote must stand word for word in its source: the study's map rows in `stage23-comment.md`, the owner's Q1 A in `1299c-1377-q1a.md`;
- every test the page names must be in the test files, and every run's report must say what the page says of it.

When the page loads, `checkLayout()` (`check.js`, inlined) checks that every picture loaded, that no caption lies over its picture, that no two figures overlap, and that the page does not scroll sideways, at 1009 and 375 px wide.

`question.json` holds the question in the question tool's form, with each option's numbers.

Xadd-in has no `mbi-ask` profile. This page was built from the gallery as its model, as the skill allows.

## Files here

This folder keeps the page on GitHub, under the owner's rule of 2026-12-09 (#299). Local folders are written as `<scratchpad>` (the session's scratch folder; this study's is `<scratchpad>/1299c`), `<notes>` (its notes folder), `<parent-notes>` and `<worktree>` (its worktree).

- `index.html` and `question.json`: the page as published, and its question.
- `builder/`: `build.py`, the edit files `r6-*.txt`, `apply_edits.py`, `build-r6.sh`, `open_prs.py`, `check.js` and the template `page.html`.
- `inputs/`: every file `build-r6.sh` reads, as they were when the page was built. `cap17-markers.md` is the capture's `markers.md`.
- `tools/`: the scripts that made those files:
  - `r7-all.ps1` runs the chain at the head: the row's tests, every break, the twin runs, the capture, every RebarX window test, the 18 runs and the cost;
  - `r7-breaks.ps1` and `r7_break.py` make the legend's four breaks, and `r6-breaks.ps1`, `r6_break.py` and `keys-and-break-r6.ps1` the line's eleven and the six before them;
  - `twin-runs-r6.ps1` runs the twins, and `run-set.ps1` the 18 runs;
  - `cost-run10.ps1` puts the probe `CostProbe10.cs.txt` into the RebarX window tests for one run and deletes it after;
  - `1299c-row-contrast.py` (`row_contrast_r6.py` is its round-6 copy), `1299c-c-pixels.py`, `1299c-edges.py`, `1299c-body-check.py` and `1299c-compose-check.py` read the colours, edges and pictures.
- `record/`: stage 2 and 3's comment (`stage23-comment.md`), stage 5's rounds 1 to 5 as posted on #1299, and `round6/`: the reviewers' brief (`r6-common.md` with `r6-tail-1.md` or `r6-tail-2.md`), their reports and the round's record.

The pictures are not here. They are made again from the mock's head, `b8ca0f4c`: run the gallery there with `MBI_GALLERY_ONLY` as the capture's line in `tools/r7-all.ps1` gives it, through `docs/platform/pages/2026-12-18-window-audit/hidden-run.ps1`, then `builder/build-r6.sh` with the capture's folder. The published page carries the pictures it shows.

To build the page from this folder, set the three folders at the top of `builder/build-r6.sh`: `N` to `inputs/`, `S` to a folder that holds the capture as `cap17/` (its `markers.md` is `inputs/cap17-markers.md`) and `record/stage23-comment.md`, and `W` to a checkout of `b8ca0f4c`; then run it from `builder/` as above.
