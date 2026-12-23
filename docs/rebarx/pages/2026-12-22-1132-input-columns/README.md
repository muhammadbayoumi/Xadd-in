# RebarX's #1132 inputs: three questions and what to confirm (#1132, 2026-12-22)

This page puts stage 6 of #1132 step 3's design study to the owner. #1132 adds 18 inputs to RebarX:
- 15 in Settings;
- two in Pile types: CSL tube count and Test pile;
- one in Piles: Platform.

It also changes how the Settings record sizes its columns, which fixes #1504.

The page holds:
- Q1: the words of Settings' Test pile title list, as three options;
- Q2: when the new inputs show, as three options;
- the rest, for the owner to confirm: where each input goes, its words, the two section lines that change, the italic CSL tube count, how a long text wraps, the read in progress, and a workbook made before #1132;
- the concept check: each new input mapped to concept v26's screen, v26 above the mock, and each difference settled (the owner's rule of 2026-12-23, #1644);
- the reference sheet;
- the review's result;
- every picture, in both themes.

Each picture is the real window, at 1100 × 640 and at the minimum 600 × 400, side by side, at 150 %. In each question the recommended option comes first.

**State:**
- `index.html` is round 14's draft, with the check against RebarX UI quality's v26 checklist. Q3 now gives each option's cost in Pile types and in the zone tables, as the coordinator asked after #1658 -7974463452. Stage 5's sixth round was clean: no must fix and no should fix.
- Round 7 moved Platform to sit with the levels, as concept v26 does (the coordinator's ruling, #1132 -7969869990). Stage 5's seventh round found no must fix and one should fix.
- Round 8 drew Pile types by the coordinator's ruling (#1132 -7970605970): its results right after Pile count, and the two new inputs after Checks. Stage 5's eighth round found no must fix and three should fix.
- Round 9 answers round 8's review: Pile types opens unscrolled, to show what 600 × 400 cuts. It adds Q3, whether a row copied from Excel pastes across Pile types' results, by the coordinator's ruling (#1132 -7971711132; #1658). Stage 5's ninth round reviewed Q3 alone and found no must fix and five should fix, all answered. Stage 5's tenth round found no must fix and one should fix: draw main's #1626, which had merged as the page was built.
- Round 10 draws main with #1626 and answers round 10's review. 51 of the 73 Settings pictures changed; #1626's row shows in the 15 that open Design and code from its top, its box in 13.
- Stage 5's eleventh round found no must fix and no should fix, and seven optional findings, each done in round 11.
- Stage 5's twelfth round found no must fix, one should fix and three optional findings, each done in round 12. Long values now names what "better" rests on and marks the weighing as the session's own; the grids' look names #1644's open questions; Q3's zone tables give #1658's reading where no type is chosen.
- Stage 5's thirteenth round found no must fix, one should fix and four optional findings, each done in round 13. Q3 now says when a zone table shows with no type chosen, and names the state of each zone count; round 13's sheet reads main and each open PR's head again as it is written.
- Stage 5's fourteenth round found no must fix, one should fix and three optional findings, each done in round 14. Q3 now says, in the window's own words, that no type is chosen only while Pile types is not in the workbook or could not be read. Round 14's sheet reads every open PR and checks that #1651 changes `TypeFallbacks`' own lines; the #1132 record gives its update times in UTC. 
- Stage 5's fifteenth round found one should fix, which blocked, and five optional findings, each done in round 15. Main had merged #1665 (units in the grid headers), so every picture was captured again on main `1a54ad34`, which holds #1694 and #1697 too: 32 of the 87 changed. Under the owner's gate of 2026-12-23 (#328 -7980477336), round 15's reviewer alone re-read that fix. The re-read found one false sentence, on v26's units, and the next one found no blocker, which closed stage 5.
- The page goes to the owner, through the coordinator, only after a round finds no must fix and no should fix.

**Artifact:** https://claude.ai/artifact/57CQ57T3WH2b68mxZxdTR3, private to the owner's account, made on 2026-12-23 from round 15's page.

**The owner's answers, 2026-12-23:** `record/owner-answers.md`, which is #1132 -7983077358. The recommended choice each time: the titles' words, Developer build first, as drawn, and refuse the paste as today.

**Record:** #1132. The page quotes these comments word for word. Each one is copied into `record/`:
- `stage123.md` is -7955014568: stages 1 to 3, which are the intake, the reference map and the gaps.
- `stage4.md` is -7956352109: stage 4, the first drawing.
- `stage4-r15.md` is -7981167302: stage 4 drawn again after round 15. This is the drawing the pictures show. `record/make_stage4_r15.py` wrote it from round 14's.
- `stage4-r14.md` is -7978386464: stage 4 drawn again after round 14. `record/make_stage4_r14.py` wrote it from round 13's drawing, `stage4-r13.md` (-7977141694). It stops unless the worktree is still at the mock's head. It reads main and every open PR at its head, and compares each PR's files with the mock's through git. It checks each named PR's conflicts and shared files, and #1651's main, its `TypeFallbacks` lines and its row count; its docstring lists each check. #1665's header widths are round 8's review's count, which it does not count again. `record/make_stage4_r13.py` wrote round 13's drawing from round 12's, `stage4-r12.md` (-7976084706), reading the four named PRs through `gh pr view`. `record/make_stage4_r12.py` wrote round 12's drawing from round 11's, `stage4-r11.md` (-7975283389), editing its text only. `record/make_stage4_r11.py` wrote round 11's drawing from round 10's, `stage4-r10.md` (-7974188828): it finds every line number it cites by its text at the mock's head. Stage 4's earlier drawings are -7959289881, -7961738822, -7964027656, -7966497959, -7968733231, -7969992619, -7971294513 and -7972711836.
- `dispositions-r1.md` to `dispositions-r15.md` are -7958658008, -7961218563, -7964026691, -7966465997, -7968717133, -7969940328, -7971276235, -7972702364, -7973127462, -7974170255, -7975258874, -7976075921, -7977118443, -7978361277 and -7981118821: what was done with each finding of rounds 1 to 15. Round 15's corrects one line of round 14's R14-1. Round 6's carries a dated correction under R6-3, round 7's two dated notes at its end, round 13's a dated correction of R10-2 and R12-4 under R13-1, and round 14's dated corrections of round 13's answers under R14-2 and R14-4.
- `review-r2.md` to `review-r15.md` are -7961105501, -7963381028, -7965342838, -7968035777, -7969841129, -7971248995, -7972543149, -7973125756, -7974162867, -7975160843, -7976069629, -7977066861, -7978301588 and -7980536171: rounds 2 to 15 of the review. Round 9 reviewed Q3 alone. Round 1's review is -7958190804.
- `stage5.md` is the review section. `record/make_stage5.py` writes it from those files:
  `python -I make_stage5.py review-r2.md:-7961105501 dispositions-r2.md:-7961218563 review-r3.md:-7963381028 dispositions-r3.md:-7964026691 review-r4.md:-7965342838 dispositions-r4.md:-7966465997 review-r5.md:-7968035777 dispositions-r5.md:-7968717133 review-r6.md:-7969841129 dispositions-r6.md:-7969940328 review-r7.md:-7971248995 dispositions-r7.md:-7971276235 review-r8.md:-7972543149 dispositions-r8.md:-7972702364 review-r9.md:-7973125756 dispositions-r9.md:-7973127462 review-r10.md:-7974162867 dispositions-r10.md:-7974170255 review-r11.md:-7975160843 dispositions-r11.md:-7975258874 review-r12.md:-7976069629 dispositions-r12.md:-7976075921 review-r13.md:-7977066861 dispositions-r13.md:-7977118443 review-r14.md:-7978301588 dispositions-r14.md:-7978361277`
- `v26-check-1132.md` is -7974516739: the mock checked, row by row for the 18 inputs, against RebarX UI quality's v26 checklist (#1644 -7973478070). Its one difference, Long values, is on the page for the owner to judge. Four grid gaps that no issue held are filed on #1289 (-7974525279); #1644's checklist asks the owner about three of them, and about the row height again, as dated notes on #1289 and on #1644 (-7974525784) now say. The session corrected its row heights before posting, and says so at the end of its misses. Its scripts are in `v26check/`: `m.py` holds the shared helpers, and `rows.py` is the session's own correction.
- `probe-1643.md` is #1643 -7970715628: the probe in the window that Q3 quotes, and whose four cases the builder checks.
- `answers.md` is -7955839136: the owner's earlier answers on these inputs.

## Where the pictures come from

The model is the window itself and its code.
- **The branch.** Both come from the mock-up branch `mock/1132-step3-columns` at `1868febd`, which never merges. It holds main at `1a54ad34`, and with it #1607's result columns and #1626's box: main merged #1607 as `11ae363e`, reverted it as `8e3f7bae`, and reapplied it as #1654. The captures were taken at `1868febd`.
- **The states** are the `-1132-` scenarios in `tools/gallery/RebarXScenarios.cs` on that branch. Each one opens `RebarXContent` the way the host does.

**The captures.** `capture.ps1` took them on a hidden desktop at 150 %, through `docs/platform/pages/2026-12-18-window-audit/hidden-run.ps1`. Build the gallery on that branch first:
```
dotnet build tools/gallery/mbi.gallery.csproj -c Release
pwsh -File capture.ps1 -Repo <checkout of the branch> -Out <a folder outside the repository>
```
It makes four runs:
- **A:** every `-1132-` state, with Q1's option A.
- **B and C:** Q1's states with options B and C (`MBIX_Q1`). These are the Drawing sheet blank, picked and refused, and a new project's Design and code, at its new rows and from its top.
- **Abefore:** the Settings problems states with today's column fit (`MBIX_1504=before`).

Runs A, B and C also wrote `model-1132.json` (`MBIX_DUMP`). It holds the words the mock-up's code gives, as the page shows them, and is kept in `models/`.

**Measuring.** `measure.py` finds the record's column lines on the Clay light captures, and writes `measure.json`. It also counts the lines of the Test pile title's row in each Drawing sheet state, and finds the rows whose Source DataGridView cuts with its “…”. `build.py` reads it and checks it. `contrast.py` measures the contrast of the values' looks in Pile types, from the drawn pixels.
```
python -I measure.py --capture <Out>/A --capture-b <Out>/B --capture-c <Out>/C --out measure.json
python -I contrast.py <Out>/A
```

**Composing.** `compose.py` puts each state's two sizes side by side, and writes `shots/` with `shots.json`.
```
python -I compose.py --capture <Out>/A --capture-b <Out>/B --capture-c <Out>/C --capture-before <Out>/Abefore --out shots
```
- `shots.json` names the capture files each picture was made of.
- Clay light, the theme the owner chooses from, keeps three quarters of the capture's pixels. Clay dark keeps half.
- A capture that is not settled stops the run.

**Concept v26.** `v26/render.py` draws concept v26 (`docs/rebarx/pages/2026-12-16-piles-module-concept-v26/v26.html`) by headless Edge at 150 %, in light: its Settings, Pile types and Piles at the mock's two sizes, and its Settings whole at 1100 wide. Each copy of v26 gets one line at the end of its script, which opens the page as v26's own review pins do, and a style that hides the demo's header and the review layer. `compose_v26.py` then puts each v26 screen above the mock's run-A capture of the same page (for Settings, a new project's Design and code rows), and adds the four pictures to `shots.json`.
```
python -I v26/render.py <v26.html> <a folder outside the repository>
python -I compose_v26.py --v26 <that folder> --capture <Out>/A --shots shots
```

The full-size captures are not in the repository. They are in the coordinator's notes folder, under `1132-step3-mock-r15`, with the gallery's `capture.json` and `markers.md`.

**The cost of Platform's place.** `count_piles_rows.py` lists each test row that writes Piles by position past Toe, and so takes a blank in Platform's place:
```
python -I count_piles_rows.py <checkout> 1868febd
```
At `1868febd` it lists 23 rows in 7 files, #1597's two among them. #1651 adds 2 more; counted on a merge of the branch with it, made by `git merge-tree`, it lists 25 rows in 8 files.

## Rebuilding the page

From this folder:

```
python -I build.py --shots shots --model models/model-1132-A.json --model-b models/model-1132-B.json --model-c models/model-1132-C.json --measure measure.json --record record --mock 1868febd --main 1a54ad34 --out index.html
```

It also writes `question.json`: the questions in the question tool's form, with each option's words taken from the same values the page shows.

`build.py` writes no page while any of these checks fails:
- every quoted passage stands word for word in the record file it names;
- every number in the page's own words is tied to a value it read: from the models, from `shots.json`, from `measure.json`, or from the counts computed from them;
- each Q1 option's Drawing sheet, picked and refused, and its Design and code from the top, has the columns of its Design and code, at both sizes, and so has Detailing with a list on its second choice;
- the Test pile title's row has the lines Q1's costs state, under each option, blank, picked and refused, at both sizes;
- B cuts the Sources its cost names, and A and C show them whole: one at the top at each size, and one at the new rows at 600;
- every picture in `shots.json` is on the page, once;
- each question has exactly one recommended option, and it comes first.

When the page loads, `checkLayout()` (from `overlap.js`, inlined) reports any of these:
- a picture that did not load;
- a picture wider than its frame;
- a caption over its picture;
- a page wider than the window.

The template (`page.html`) and the layout check (`overlap.js`) are grid-look's (`docs/rebarx/pages/2026-12-22-grid-look`). Xadd-in has no `mbi-ask` profile yet (#685), so the page follows the skill's own defaults.
