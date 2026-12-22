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
- **Round 3's checks:**
  - H: 0 must, 2 should, 7 optional;
  - I: 0 must, 7 should, 3 optional;
  - J: every item of round 2 closed, with 2 new should items and 5 optional.
- **#1574's rule** for the build: a refill keeps every control a press can land on.
- Adversary 5 rules on all of them and writes round 3's fix plan.
- **Filed from round 3:** #1615.

## Waits
- Waits on muhammadbayoumi/Xadd-in#1379: adversary 5's ruling on round 3, which closes the round.
- Waits on muhammadbayoumi/Xadd-in#328: the owner's freeze of new work (-7965587087). Round 3's fixes, stage 6 and the build start when it lifts.

## Not done yet
- Round 3's fixes, with every state taken again. The fixes include keeping the canvases on a refill (#1574's rule).
- Round 4: fresh reviewers until a round returns no must or should.
- The stage-6 page:
  - built from `builder/` with the real review counts;
  - published, then asked through the coordinator;
  - the answers recorded word for word on #1379;
  - the page and its pictures added here.
- The build after the answers: P1 (#1431) first, then the pane's PR.
