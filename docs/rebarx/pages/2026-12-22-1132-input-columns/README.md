# RebarX's #1132 inputs: two questions and what to confirm (#1132, 2026-12-22)

This page puts stage 6 of #1132 step 3's design study to the owner. #1132 adds 18 inputs to RebarX:
- 15 in Settings;
- two in Pile types: CSL tube count and Test pile;
- one in Piles: Platform.

It also changes how the Settings record sizes its columns, which fixes #1504.

The page holds:
- Q1: the words of Settings' Test pile title list, as three options;
- Q2: when the new inputs show, as three options;
- the rest, for the owner to confirm: where each input goes, its words, the two section lines that change, the italic CSL tube count, how a long text wraps, the read in progress, and a workbook made before #1132;
- the reference sheet;
- the review's result;
- every picture, in both themes.

Each picture is the real window, at 1100 × 640 and at the minimum 600 × 400, side by side, at 150 %. In each question the recommended option comes first.

**State:**
- `index.html` is round 5's draft.
- Stage 5's fifth review round is under way.
- The page goes to the owner, through the coordinator, only after a round finds no must fix and no should fix.

**Artifact:** not published yet. It is published after a clean round, and its link is added here.

**Record:** #1132. The page quotes these comments word for word. Each one is copied into `record/`:
- `stage123.md` is -7955014568: stages 1 to 3, which are the intake, the reference map and the gaps.
- `stage4.md` is -7956352109: stage 4, the first drawing.
- `stage4-r5.md` is -7966497959: stage 4 drawn again after round 4's review. This is the drawing the pictures show.
- `dispositions-r1.md` to `dispositions-r4.md` are -7958658008, -7961218563, -7964026691 and -7966465997: what was done with each finding of rounds 1 to 4.
- `review-r2.md`, `review-r3.md` and `review-r4.md` are -7961105501, -7963381028 and -7965342838: rounds 2 to 4 of the review. Round 1's review is -7958190804.
- `stage5.md` is the review section. `record/make_stage5.py` writes it from those files:
  `python -I make_stage5.py review-r2.md:-7961105501 dispositions-r2.md:-7961218563 review-r3.md:-7963381028 dispositions-r3.md:-7964026691 review-r4.md:-7965342838 dispositions-r4.md:-7966465997`
- `answers.md` is -7955839136: the owner's earlier answers on these inputs.

## Where the pictures come from

The model is the window itself and its code.
- **The branch.** Both come from the mock-up branch `mock/1132-step3-columns` at `0a81c0a5`. That branch holds main at `258718ad`, merged in as `8cbba13e`, and it never merges.
- **The states** are the `-1132-` scenarios in `tools/gallery/RebarXScenarios.cs` on that branch. Each one opens `RebarXContent` the way the host does.

**The captures.** `capture.ps1` took them on a hidden desktop at 150 %, through `docs/platform/pages/2026-12-18-window-audit/hidden-run.ps1`. Build the gallery on that branch first:
```
dotnet build tools/gallery/mbi.gallery.csproj -c Release
pwsh -File capture.ps1 -Repo <checkout of the branch> -Out <a folder outside the repository>
```
It makes five runs:
- **A:** every `-1132-` state, with Q1's option A.
- **B and C:** Q1's states with options B and C (`MBIX_Q1`). These are the Drawing sheet blank, picked and refused, and a new project's Design and code.
- **Abefore:** the Settings problems states with today's column fit (`MBIX_1504=before`).
- **Btop:** the loading state under B. It is taken only to see which Sources B's wider Value cuts, and it is on no page.

Runs A, B and C also wrote `model-1132.json` (`MBIX_DUMP`). It holds the words the mock-up's code gives, as the page shows them, and is kept in `models/`.

**Measuring.** `measure.py` finds the record's column lines on the Clay light captures, and writes `measure.json`. `build.py` reads it and checks it.
```
python -I measure.py --capture <Out>/A --capture-b <Out>/B --capture-c <Out>/C --out measure.json
```

**Composing.** `compose.py` puts each state's two sizes side by side, and writes `shots/` with `shots.json`.
```
python -I compose.py --capture <Out>/A --capture-b <Out>/B --capture-c <Out>/C --capture-before <Out>/Abefore --out shots
```
- `shots.json` names the capture files each picture was made of.
- Clay light, the theme the owner chooses from, keeps three quarters of the capture's pixels. Clay dark keeps half.
- A capture that is not settled stops the run.

The full-size captures are not in the repository. They are in the coordinator's notes folder, under `1132-step3-mock-r5`, with the gallery's `capture.json` and `markers.md`.

## Rebuilding the page

From this folder:

```
python -I build.py --shots shots --model models/model-1132-A.json --model-b models/model-1132-B.json --model-c models/model-1132-C.json --measure measure.json --record record --mock 0a81c0a5 --out index.html
```

It also writes `question.json`: the questions in the question tool's form, with each option's words taken from the same values the page shows.

`build.py` writes no page while any of these checks fails:
- every quoted passage stands word for word in the record file it names;
- every number in the page's own words is tied to a value it read: from the models, from `shots.json`, from `measure.json`, or from the counts computed from them;
- each Q1 option's Drawing sheet, picked and refused, has the columns of its Design and code, at both sizes, and so has Detailing with a list on its second choice;
- every picture in `shots.json` is on the page, once;
- each question has exactly one recommended option, and it comes first.

When the page loads, `checkLayout()` (from `overlap.js`, inlined) reports any of these:
- a picture that did not load;
- a picture wider than its frame;
- a caption over its picture;
- a page wider than the window.

The template (`page.html`) and the layout check (`overlap.js`) are grid-look's (`docs/rebarx/pages/2026-12-22-grid-look`). Xadd-in has no `mbi-ask` profile yet (#685), so the page follows the skill's own defaults.
