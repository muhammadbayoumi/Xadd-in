# RebarX approval sheet: PDF, CAD and the Export action (2026-12-20)

This is the owner's page for RebarX's phase-2 output: https://claude.ai/artifact/TGiWT2HqKG644npx6mu8yn (slug `d4bf577d-9f64-4951-949c-935c89d12819`, version `1797766532-7260`). The study it belongs to is [`../../phase2-approval-sheet.md`](../../phase2-approval-sheet.md), and the plan is #310.

The page draws P1 (`example-p1-whole-mm`) on the three A1 sheets the owner arranged on #660 (step 11, Q1 B). The sheets come from step 11's builder. The page shows them as the approval set would print them, and asks six questions:
- Q1: paper and colour;
- Q2: the revision table and the stamp box;
- Q3: the PDF writer;
- Q4: the CAD file;
- Q5: the Export button;
- Q6: the road to Revit.

## Rebuild

    python -I docs/rebarx/pages/2026-12-20-approval-sheet/build.py

The builder imports step 11's builder (`../2026-12-18-drawing-sheet-arranged/build.py`), which imports steps 10 to 1. It also imports `probe.py`, which writes the three sheets for real into a temporary folder:
- a vector PDF in black and in colour;
- one DXF R12 file per sheet.

It measures those files, and the cost of embedding Segoe UI, both whole and as a subset of the glyphs the sheets use. Every size on the page comes from that run.

The library sizes were measured on nuget.org on 2026-12-20, from each package's zip directory and `.nuspec`. They are the page's typed inputs (`MEASURED`), each with its source.

The builder checks 792 numbers. It also asserts:
- the minus sign U+2212 is the only character outside the standard PDF font's WinAnsi;
- the revision table and the stamp box fit the right column's free room on all three sheets;
- the CAD layer ids are the ones `modules/rebarx/mbi.rebarx.ui/Drawing/*.cs` declares.

The page's layout check, run in the app's browser pane, reported "layout: clean, nothing overlaps in 54 drawings".

`probe.py` is a measurement tool that reads the page's SVG. The product writes from the scene (`mbi.platform.drawing`), not from SVG.
