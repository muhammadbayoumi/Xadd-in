# RebarX sheet 2: how wide does the spiral print? (#1518, 2026-12-22)

This page asks the owner one question: how wide should sheet 2 print the pile's spiral? Two of the owner's decisions
disagree on paper.

- **Decision 1** (#1313 -7905884133): the spiral is a helix seen from the side. Its front half is solid, its back half
  dashed, and the bar's width is at scale. This holds everywhere: the elevation, the head and toe details, and the
  spiral detail.
- **#1106 Q1** (-7886138002), as `platform/mbi.platform/Drawing/PrintPalette.cs` records it: every line prints at one
  of ISO 128-20 line group 0.5's two weights, and the reinforcement prints thick, at 0.5 mm.

Today every output of sheet 2 prints the spiral at 0.50 mm, front and back alike. That covers the PDF, the DWG and DXF
(lineweight 50) and the window's sheet view. Only the Drawing tab's elevation draws the bar's width.

The page draws three choices from sheet 2's own scenes, the recommended one first. Each choice shows crops of the
elevation and the spiral detail redrawn at its widths, with ×4 close-ups. Two tables give the printed widths: one for
each place under each choice, with its CAD lineweight, and one for each bar at each scale.

- **Artifact:** https://claude.ai/artifact/Rx77kXwpL6hmL5TPj3mLEw
- **Record:** #1518. The claim is -7959675845, and the findings the page is built on are -7960607375.

## The choices

- **A, recommended: rev 7 as drawn.** The elevation's helix prints 0.12 / 0.084 mm in every type. The details print the
  bar's width at their scale: 1.20 / 0.84 mm for the H12 spiral detail at 1:10, and, once drawn, 0.60 / 0.42 mm for the
  head and toe details at 1:20. Rev 7 is the page decision 1 was built into
  (`docs/rebarx/pages/2026-12-21-sheet-2-content/build.py:563`, `:717`, `:431`). Taking its drawing in the elevation,
  where decision 1's words differ, is the session's own recommendation.
- **B: the bar's width at scale everywhere.** The elevation prints 0.60 / 0.42 mm for P1 at 1:20, down to 0.27 / 0.19 mm
  for a capped D1800 at 1:44.48.
- **C: two weights, as today.** Every spiral line prints 0.50 mm.

The page also says what is not asked. The sections' cut spiral is a screen-width stroke, and prints 0.50 mm under every
choice. The Drawing tab keeps the bar's width.

## Where the numbers come from

Every number is sheet 2's, as RebarX builds it at main `f02cb5a5`. No writer or scene changed between that commit and
`b3b3c55f`.

- **The dump.** `DumpSpiralWidths1518.cs` is the throwaway xunit test that wrote `dump.json`. It builds 17 sheets with
  `RebarXSheet2.Of`. The first is P1, the pile the sheet tests use (`RebarXSheet2Tests.P1()`). The other 16 cover each
  spiral bar, H8, H10, H12 and H16, on four types: P1's cage, and a D1200, D1500 and D1800 pile under a cap 1,500 mm
  thick. For each viewport it records:
  - the spiral strokes the scene draws, with each one's own width on paper and the CAD lineweight nearest it
    (`SheetCad.Nearest`, read by reflection);
  - the width the window's sheet view prints each one at (`SheetScene.Of`);
  - the DXF and DWG files `SheetCad` writes, read back, with each spiral entity's lineweight and linetype.
- **How it ran.** It ran in `tests/RebarX.UI.Tests/Drawing/` and passed (1 test). `DUMP_1518` names the output file.
  The UI tests refuse the interactive desktop, so it ran on a hidden desktop. From the repository root, in PowerShell,
  after building the test project with the file in place:

  ```
  $env:DUMP_1518 = "<path to dump.json>"
  powershell -NoProfile -ExecutionPolicy Bypass -File docs\platform\pages\2026-12-18-window-audit\hidden-run.ps1 -Exe "C:\Program Files\dotnet\dotnet.exe" -Arguments "test tests\RebarX.UI.Tests\RebarX.UI.Tests.csproj --no-build --filter FullyQualifiedName~DumpSpiralWidths1518"
  ```

- **Typed inputs.** Some values are not the model's:
  - rev 7's elevation width, 0.12 mm (rev 7's `build.py:563`), typed into the dump test;
  - the head and toe details' scale, 1:20 (rev 7's `build.py:368` and `:636`), because sheet 2's slots for them are
    still empty;
  - ISO 128-20's thinnest width, 0.13 mm (§4.1);
  - the crop windows and magnifications of the drawings.

## Rebuilding the page

From this folder, run `python -I build.py --dump dump.json --out index.html --question question.json`. It rebuilds
byte for byte.

`build.py` writes no page when a check fails. It checks that:

- every number on the page matches the dump or a typed input (258 numbers);
- today's outputs print 0.50 mm, CAD lineweight 50, for every spiral line of all 17 sheets;
- its own nearest CAD lineweight agrees with `SheetCad`'s, for every width the dump holds;
- each back half is 0.7 of its front, and each width at scale is the bar over the scale;
- the turns it draws are a pitch apart on paper;
- exactly one option is recommended, it comes first, and it carries its reason and its source.

`python -I -B planted.py` plants seven errors and confirms that each one stops the build:

- a thick weight that the writers do not print;
- an elevation helix a tenth wider than the bar at scale;
- a spiral detail whose back half is as wide as its front;
- a sheet view that prints one spiral line at 0.35 mm;
- a DWG that holds one spiral entity at lineweight 35;
- the same in the DXF of a sheet the page does not draw;
- a number typed into the page.

When the page loads, `checkLayout()` runs. It comes from `overlap.js`, inlined into the page, and reports any label that
overlaps another or runs past the edge of its drawing. On 2026-12-22 it reported "layout: clean, nothing overlaps in 9
drawings", at widths of 1,024 and 375 pixels in the app's browser pane.

The project has no `.claude/mbi-ask-profile.md`. The page follows the skill's own skeleton, and its model is sheet 2's
scenes and writers.

`question.json` holds the question in the question tool's form, with each option's numbers.
