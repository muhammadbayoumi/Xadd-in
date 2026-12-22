# RebarX: results on the input pages, three questions (#1378, 2026-12-22)

This page puts the three questions of stage 3 of #1378's design study to the owner: which results the Cage page's zone tables show, in which words and units, and what a pile type's Checks cell says. Each option is drawn on P1's zone tables or on the Pile types table, side by side, with the numbers it would show. The recommended option comes first.

- **Artifact:** https://claude.ai/artifact/HJ4VJEW1NVDY88f6JPAwD6
- **Record:** #1378, the stage 2 comment (the reference map) and the stage 3 comment (the questions corrected by the core's numbers). The page quotes `stage3.md`, a copy of that comment, word for word.

## Where the numbers come from

Every number is RebarX's core's, run on the gallery's sample data as the window runs it: `RebarXCalculate.SnapshotOf`, then `PileInput.Read`, then `PileSchedule.Build` (`RebarXDrawingTab.ReadOf`).

- **Model:** main at `c46d264a` plus `probe.patch`. The patch adds `PileScheduleProbe`, called where the core keeps three values local: the clear spacing (`PileScheduleBuilder.cs:873`) and the spiral's turns and length (`:1156-1157`). It was applied on a local branch that was never merged or pushed.
- **Inputs:** the gallery's samples, typed into `DumpResults.cs` from `tools/gallery/TableEditorSamples.cs:35-71, 145-150` and `tools/gallery/RebarXScenarios.cs:172-185`. No input was changed.
- **The dump:** `DumpResults.cs` is the throwaway xunit test that wrote `dump.json`. It ran in `tests/RebarX.UI.Tests` with the patch applied, through `docs/platform/pages/2026-12-18-window-audit/hidden-test.ps1 -Spec "tests/RebarX.UI.Tests::FullyQualifiedName~DumpResults1378"`, and printed "Passed: 1". In this copy, its output path comes from the `DUMP_1378` environment variable, in place of the session's own scratch folder.

## Rebuilding the page

From this folder: `python -I build.py --dump dump.json --study stage3.md --out index.html`.

`build.py` checks its work, and writes no page when a check fails:
- It asserts every number on the page against `dump.json`: 174 numbers.
- Every name (marks, rule ids, bar marks) must read as the core gave it.
- Every question and option must stand word for word in the study.
- Every finding the core gave must be on the page: 3 findings.

Planted errors stop it: a wrong value, a typed number, a dropped finding, an altered quote and an altered name.

When the page loads, `checkLayout()` (from `overlap.js`, inlined) reports any label that overlaps another or runs past its drawing's edge. On 2026-12-22 it reported "layout: clean, nothing overlaps in 5 drawings".

`question.json` holds the three questions in the question tool's form, with each option's numbers.
