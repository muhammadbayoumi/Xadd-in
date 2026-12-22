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

Revision 2 of the page draws four choices from sheet 2's own scenes, D first and recommended. Each choice shows crops
of the elevation and the spiral detail redrawn at its widths, with ×4 close-ups. Two tables give the printed widths:
one for each place under each choice, with its CAD lineweight, and one for each bar at each scale. A section says what
the drawing standards say about the spiral's line.

- **Artifact:** https://claude.ai/artifact/Rx77kXwpL6hmL5TPj3mLEw
- **Record:** #1518. The claim is -7959675845, and the findings revision 1 is built on are -7960607375.

## Revisions

The artifact holds both: `index.html` is revision 2, and `rev-1.html` is revision 1, kept as it was. Revision 2 links
to it from its first line.

- **The owner's answer, 2026-12-22:** «D · خفيف في الواجهة (موصى به)», recorded on #1518 (-7963469031). #1585 builds
  D.
- **Revision 2, 2026-12-22,** adds D, first and recommended, and what the standards say. The owner chose none of
  revision 1's choices, and asked which is ideal: «اى الحل المثالى ؟» (-7961669482). The coordinating session proposed
  D. The standards check followed (-7962110135, its measurements corrected by -7962227417), and the coordinating session
  then chose D's elevation weight, 0.35 mm (-7962456672). `build_rev2.py` builds it from `page_rev2.html`, and
  `question-rev2.json` is its question.
- **Revision 1, 2026-12-22,** drew A, B and C, A recommended. `build.py` builds it from `page.html`, and
  `question.json` is its question.

## The choices

- **D, recommended in revision 2: light in the elevation, the real bar in the details.** The elevation's helix prints
  0.35 mm in every type, front solid and back dashed, both 0.35, CAD lineweight 35. The details print the bar's width
  at their scale, as decision 1 says: 1.20 / 0.84 mm for the H12 spiral detail at 1:10, and, once drawn, 0.60 / 0.42 mm
  for the head and toe details at 1:20.
  - Its sources. ACI 315R-18 §4.6, in ACI MNL-66(20), says an elevation needs no set scale. ACI MNL-66(20)'s own
    drawings, measured, draw ties and spiral lighter than the main bars, at 0.65 and 0.69 of them, and the tie detail
    heavy. Decision 1's words hold for the details. No source sets the elevation's weight: 0.35 mm is the ISO 128-20
    width nearest 0.50 mm times ACI's ratio, and the coordinating session chose it.
  - What speaks against it, as the page says. It adds a third weight to #1106 Q1's two. ISO 3766:1995, now superseded,
    draws a link as heavy as a bar, which speaks for 0.50 mm, as C prints; its 2003 edition was not checked. 0.25 mm
    keeps two weights, but it is lighter than ACI draws, and no source supports it. A table under D gives the three
    weights with P1's top-zone cover, 30%, 21% and 15%, and their CAD lineweights.
- **A, recommended in revision 1: rev 7 as drawn.** The elevation's helix prints 0.12 / 0.084 mm in every type. The
  details print the bar's width at their scale, as in D. Rev 7 is the page decision 1 was built into
  (`docs/rebarx/pages/2026-12-21-sheet-2-content/build.py:563`, `:717`, `:431`).
- **B: the bar's width at scale everywhere.** The elevation prints 0.60 / 0.42 mm for P1 at 1:20, down to 0.27 / 0.19 mm
  for a capped D1800 at 1:44.48.
- **C: two weights, as today.** Every spiral line prints 0.50 mm.

The page also says what is not asked. The sections' cut spiral is a screen-width stroke, and prints 0.50 mm under every
choice. The Drawing tab keeps the bar's width.

## What the standards say

- **ACI MNL-66(20), the ACI Detailing Manual**, is the owner's copy and stays out of the repository. It sets no line
  widths. Its §4.6, from ACI 315R-18, says an elevation needs no set scale. `measure_aci.py` measured two of its
  drawings into `aci.json`. Across each line it sums the ink of a 2,400 dpi render, so the result does not depend on
  how the line's edges are smoothed.
  - FND-150, a drilled pier, on PDF page 265: outline 0.54 pt, longitudinal bars 0.72 pt, centre line 0.35 pt, ties
    0.47 pt on average, and the circular tie detail 2.09 pt.
  - COL-201, a spiral column, on PDF page 153, a scanned page: bars 1.70 pt, spiral 1.17 pt. It draws one sloped line a
    turn, with no back half.

  To measure again: `python -I measure_aci.py <path to the manual's PDF> --out aci.json`. It needs PyMuPDF.
- **ISO 3766:1995**, from its public sample: a bar is a continuous extra-thick line (Table 1, item 2.1), and a stirrup
  or link takes the same line; a set of identical links is one link and a thin set line (Table 3). ISO 3766:2003
  superseded it, and its text was not reached.
- **BS 8666:2020** covers scheduling, dimensioning, cutting and bending (clause 1), and says nothing on drawing lines.
- **ISO 7200:2004** sets a title block's data fields, and says nothing on line widths.

## Where the numbers come from

Every number is sheet 2's, as RebarX builds it at main `f02cb5a5`. No writer, scene or sheet-2 file changed between
that commit and `0009a1c4`, revision 2's base. #1534 has since moved where main bars that stop end. The sheet tests'
P1 keeps the old ends (`BarsPastZoneChange.OneLap`), and the spiral's zones are as they were.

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
  - ISO 128-20's widths (§4.1), the thinnest of them 0.13 mm;
  - D's elevation weight, `D_ELEVATION` in `build_rev2.py`. "aci", the coordinating session's choice, takes the
    ISO 128-20 width nearest the thick weight times FND-150's ratio, and checks that COL-201's points to the same.
    "thin" would take the palette's thin weight;
  - the crop windows and magnifications of the drawings;
  - the lines `measure_aci.py` scans ACI's drawings along.

## Rebuilding the pages

From this folder:

- revision 2: `python -I build_rev2.py --dump dump.json --aci aci.json --out index.html --question question-rev2.json`;
- revision 1: `python -I build.py --dump dump.json --out rev-1.html --question question.json`.

Both rebuild byte for byte.

`build.py` writes no page when a check fails. It checks that:

- every number on the page matches the dump or a typed input (258 numbers);
- today's outputs print 0.50 mm, CAD lineweight 50, for every spiral line of all 17 sheets;
- its own nearest CAD lineweight agrees with `SheetCad`'s, for every width the dump holds;
- each back half is 0.7 of its front, and each width at scale is the bar over the scale;
- the turns it draws are a pitch apart on paper;
- exactly one option is recommended, it comes first, and it carries its reason and its source.

`build_rev2.py` runs the same checks over 368 numbers, and also checks that:

- each ACI scan reads what it crosses: FND-150's shaft as outline, bar, centre line, bar, outline; at least ten of its
  ties; two crossings of its tie detail; and COL-201's column as outline, bar, spiral, bar, outline;
- FND-150's ties are lighter than its bars, and its tie detail is the heaviest;
- ACI's two drawings point to the same ISO 128-20 width, and D's weight is an ISO 128-20 width;
- the table under D gives D's and C's own cover;
- the options' words agree with their numbers: D's helix is lighter than P1's main bars and B's heavier, A's back line
  is under ISO 128-20's thinnest, and ACI's weight lies between the palette's two.

`python -I -B planted.py` plants errors in both builders' inputs and confirms that each one stops the build, 17 plants
in all. Both builders get these seven:

- a thick weight that the writers do not print;
- an elevation helix a tenth wider than the bar at scale;
- a spiral detail whose back half is as wide as its front;
- a sheet view that prints one spiral line at 0.35 mm;
- a DWG that holds one spiral entity at lineweight 35;
- the same in the DXF of a sheet the page does not draw;
- a number typed into the page.

`build_rev2.py` also gets three in `aci.json`: ties read twice as wide as they are, so heavier than the bars; a column
spiral read at 0.6 of its width, whose ratio points to another ISO 128-20 width; and a tie detail with one crossing,
not two.

When the page loads, `checkLayout()` runs. It comes from `overlap.js`, inlined into the page, and reports any label that
overlaps another or runs past the edge of its drawing. On 2026-12-22 it reported "layout: clean, nothing overlaps in 12
drawings" for revision 2, and in 9 drawings for revision 1, at widths of 1,024 and 375 pixels in the app's browser
pane.

The project has no `.claude/mbi-ask-profile.md`. The page follows the skill's own skeleton, and its model is sheet 2's
scenes and writers.

`question.json` and `question-rev2.json` hold each revision's question in the question tool's form, with each option's
numbers.
