# #1379: RebarX's Drawing pane, the study's working record

This folder keeps the study's working record on GitHub, under the owner's rule of 2026-12-22 (#328 -7965361801). The mock's code is on `claude/1379-drawing-pane-mock` at 72fee667. That branch never merges.

- `review/`: stage 5's record.
  - The reference sheet: `sheet-v3.md` is current, and `sheet-v2.md` was round 2's.
  - Each round's reports and its adversaries':
    - round 2 in `round2/`;
    - round 3 in `round3/`: reviewers H and I, the closure check J, #1574's rule (`peer-1574.md`), and adversary 5 when it lands.
  - The fix plans: `closure-list.md` for round 1, `fix-plan-r2.md` for round 2.
  - The reviewers' scripts and measurements.
- `builder/`: stage 6's page builder, `build6.py`, built on mbi-ask's skeleton (`ask.py`, `overlap.js`, `page.html`).
  - It reads the gallery's log and the palette's source.
  - It checks every number the page shows.
- `logs/`: the gallery's log of the real window.
  - `final5/mbix-1379-o1a.jsonl`: 47 states at two sizes, for the current pictures.
  - `try21/`: the `first=` measure.

Local folders are written as `<scratchpad>` (the session's scratch folder) and `<worktree>` (its worktree).

The pictures are not here:
- The 94 captures and 52 composed images are made again from the mock's head. Run the gallery with `MBIX_ONLY='o1a-|-today'` through `docs/platform/pages/2026-12-18-window-audit/hidden-run.ps1`.
- The stage-6 page carries the pictures it shows.

## Where it stands
- **Round 3 is closed** by adversary 5 (`review/round3/ADV5.md`).
  - Every item of round 2 held (J).
  - Round 3 leaves 1 must, 6 should, 15 optional and 7 kills.
- **The must, P-M1:** every read disposes and remakes the pane's controls. That breaks #1574's rule (a refill keeps every control a press can land on, #1603 and #1605).
- **The shoulds, in fix order:**
  - I-S2: the states with every type left out, or an empty table;
  - J-S1: the interim's Export reason;
  - H-S4: three sheet rows wrongly classed S;
  - H-S3: D2's heading face, which waits on #1633;
  - J-S2: one rule for which bars hold a cut;
  - I-S6: the list of PRs that meet the mock.
- **Filed from round 3:**
  - issues #1615 and #1633;
  - comments on #139, #1615, #1169 and #1439;
  - #1592's checklist, updated.

## Waits
- Waits on muhammadbayoumi/Xadd-in#328: the owner's freeze of new work (-7965587087). Round 3's fixes, round 4, stage 6 and the build start when it lifts.
- Waits on muhammadbayoumi/Xadd-in#1605: #1574's `Refill` and `Fill`. The fix plan's step 0 takes them if they have landed.
- Waits on muhammadbayoumi/Xadd-in#1633: the window's heading weight, for D2's title (H-S3).

## Not done yet: the exact next step, from `review/round3/ADV5.md` («The round's fix plan»)
0. Merge today's main into the mock: 33c58b82 or later, with #1519 and #1562. It conflicts in `RebarXContent.cs` (3 blocks) and `RebarXDerived.cs` (1 block); keep the mock's hooks in `Bind` and `CreatePageBody`.
1. Fix in this order:
   - P-M1: keep the canvases, captions and views across a read;
   - I-S2;
   - J-S1;
   - H-S4;
   - H-S3;
   - J-S2;
   - I-S6.
2. Retake the states the fixes touch, plus the new states: `o1a-keyboard-edit`, `o1a-only-left-out`, `o1a-empty`, and the interim's left-out → no sheet → left-out move.
3. Round 4: a closure check of ADV5's plan, then an adversary, until a round returns no must and no should.
4. The stage-6 page:
   - built from `builder/` with the real review counts;
   - published, then asked through the coordinator;
   - the answers recorded word for word on #1379;
   - the page and its pictures added here in a new PR.
5. The build after the answers: P1 (#1431) first, then the pane's PR.
