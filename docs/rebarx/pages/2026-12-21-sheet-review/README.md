# RebarX: the A1 sheet's review page (#1290, 2026-12-21)

The owner said the sheet's output «يحتاج مراجعة واضافة تفاصيل وتحديد بعض الاجراءات». This page puts the sheet before him with numbered markers, so he can comment per marker on #1290. Artifact: https://claude.ai/artifact/1CNPtDuDU24NHk7AEEh7V2 (slug `01965dc7-4555-4d3e-8852-ae74625dcca1`).

The page has 25 markers:
- 23 on the sheet: frame, grid, the right column's blocks, title block, views, levels, bar marks, lap, sections, dimensions, BBS, text height, scale bar and view titles;
- 2 on the Drawing tab.

Each marker says two things: what main draws today, and what the records still list as open:
- #1106 -7891703007 (T5a blocks);
- #1230 (bar details and detail slots);
- #1214 and #1222 (laps and cage joints);
- #1261 (text height);
- #1265 (Arabic shaping);
- #1267 (logos).

## What is real and what the harness placed

The sample pile is P1 of `tests/RebarX.UI.Tests/Fixtures.cs` (`Example.InCode()`).

These parts are main's own code at c9bf942d:
- `PileDrawings.Draw` (the elevation and the sections);
- `SheetFrame` (the frame and the ISO 5457 grid);
- `Sheet`, `Viewport` and `SheetTable`;
- `Symbol` (the north arrow and the scale bar);
- `SheetPdf` (#1256) and `SheetCad` (#1252).

Main has no composer that lays out a RebarX sheet yet: #1168's PR #1266 and #1263's PR #1269 are open. So `harness/Program.cs` places these parts itself:
- the viewports;
- the BBS, built from the schedule's bars in `SheetTable`;
- a title block, built from `TitleBlock`'s fields;
- the view titles.

Each placed part is said so under its marker. No production code was changed. The renders run off-screen (#879): the screen pictures are bitmaps, and no window opens.

## Rebuild

From this folder:

    dotnet build harness -c Release -p:REPO=<repository root>
    harness/bin/Release/net48/Harness.exe <work>
    python build.py <work> <page folder>

The harness writes these files into `<work>`:
- `facts.json`;
- `sheet.pdf`, `sheet.dxf` and `sheet.dwg`;
- the Drawing tab's PNGs.

`build.py` does the rest:
- It rasterises the PDF with PyMuPDF and cuts the crops.
- It reads every number on the page from `facts.json` or the DXF, or derives it there, and it asserts the derived numbers: the 1:93.75 along-scale, the cap heights, the 0.529 m scale bar and the BBS rows.

The page checks its own layout on load. In the app's browser it reported "layout: clean, no marker overlaps another or leaves its picture", at 1280 px and at 375 px.
