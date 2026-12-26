# Close-ups for the sheet tasks of 2026-12-26

Each picture shows what a build task asks for, printed from a local trial on main `699aef8d`. The trial is `rings-and-small-piles.patch`: a drawing aid, not code to copy, and it is not merged.

| Picture | Task |
|---|---|
| `ring-details.png` | One ring detail with a line for each mark (#1744) |
| `ring-spacing.png` | The spacing the rings are drawn at (#1746) |
| `small-piles.png` | Ring and spiral details of small piles (#1456, #1608, #1927) |
| `close-laps.png` | Each lap's length beside its own bracket (#1954); its trial is `close-laps.patch` |
| `clear-dots.png` | Each callout's dot in a clear place (#1735); its trial, with #1746's, is `clear-dots.patch` |
| `bundles.png` | The bars of a bundle side by side, and named (#1808); its trial, with #1746's and #1735's, is `bundles.patch` |

In the trial the head's and the toe's details also said LAST. That is not wanted: the extra line made the head's detail smaller, 1:50 in place of 1:20 on one tested pile.

`bundle-note.patch` is the trial of the note on a bundle's laps (#1809).

## S7, the bars named on the sections: in progress

`section-names.patch` is its trial, on #2116 (`785bbeff`), and `section-names-sweep.txt` the 240 random piles it is tried on.
What it settled: one callout for each main mark at the cut, for the one spiral bar cut and for the ring; the places of a section's callouts are chosen together, from the real gaps between the bars; each leader is level and crosses no other bar; the words end at the unit's right edge, over a halo, since the diameter's line passes there. A unit under 1200 mm at 1:10 gets more room at its right, never wider than a 1200 mm one.
**Not done yet:** `section-names-task.md` is the issue to file, with one line open (CHANGED): which tests of `SectionsSheetTests` change with rule 5 at 1:10 only. The sweep found no pile refused. A cut with no bar needs its callouts without a place taken out, or the search never ends. S8 and S11 have no trial yet.
