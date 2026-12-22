# #1379: RebarX's Drawing pane, the study's working record

This folder keeps the study's working record on GitHub, under the owner's rule of 2026-12-22 (#328 -7965361801). The mock's code is on `claude/1379-drawing-pane-mock` at 72fee667. That branch never merges.

- `review/`: stage 5's record.
  - The reference sheet: `sheet-v3.md` is current, and `sheet-v2.md` was round 2's.
  - Each round's reports and its adversaries': round 2 in `round2/`, round 3 in `round3/` as they land.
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

## Waits
- Waits on muhammadbayoumi/Xadd-in#1379: round 3 of stage 5, then its adversary. Round 3 is two fresh reviewers and a check that round 2's fixes held, running in the study's session.
- Waits on muhammadbayoumi/Xadd-in#1379: the owner's answers on the stage-6 page, sent through the coordinator once the review is clean.

## Not done yet
- Round 3's reports and its adversary, and any fixes they ask for, with the pictures taken again.
- The stage-6 page:
  - built from `builder/` with the real review counts;
  - looked at once, then published;
  - asked through the coordinator;
  - the answers recorded word for word on #1379.
- The page itself, `index.html` and its pictures, lands in this folder. This PR then leaves draft.
- The build after the answers: P1 (#1431) first, then the pane's PR. The coordinator gets each merge SHA.
