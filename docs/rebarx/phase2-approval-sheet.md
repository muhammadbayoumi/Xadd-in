# RebarX phase 2: the approval sheet, its PDF and its CAD file (study, 2026-12-20)

**What the owner asked.** On 2026-12-20 the owner said: «الخطة انه اخر المطاف اللوحة تترسم كاد وتتحول pdf للارسال للاعتماد». The goal is a CAD-quality sheet, exported to PDF (and to CAD) and sent for approval. Later the same day the owner wrote directly to this study's session:

> «انا عاوز انضف طريقة ممكنة حيث ان RebarX هيبقى نواة لبرنامج عملاق مع الوقتت خاص بالتتسليح والبداية هى الخوازيق المنتج عبارة عن مدخلات يدوية والنتيجة لوحات shopdrawing باعلى كفاءة ممكنة تخرج cad , pdf وويمكن ايضا تحويلها الى revit»

In English: the cleanest possible way. RebarX will grow over time into the core of a large reinforcement program, starting with piles. The product takes manual input and gives shop-drawing sheets, as efficiently as possible, as CAD and PDF, and perhaps converted to Revit.

**What this is.** A study only. No product code changes. The owner's page is https://claude.ai/artifact/TGiWT2HqKG644npx6mu8yn (slug `d4bf577d-9f64-4951-949c-935c89d12819`). Its builder is [`pages/2026-12-20-approval-sheet/`](pages/2026-12-20-approval-sheet/). The plan is #310: phase 2 of #328 and D-P2's "later" (#162).

## 1. The principle: one model, one scene, thin writers

The owner asked for the cleanest way, so every output comes out of one pipeline and nothing is built twice. That is the owner's rule of 2026-12-13, «لا اريد بناء شى مرتين».

```
RebarX core model (inputs → schedule, bars, levels)          modules/rebarx/mbi.rebarx.core
   │
   ├─► scenes, renderer-neutral (elevation, sections, cap, plan)  mbi.platform.drawing (#141), RebarX's *Scene.cs
   │      │
   │      └─► sheet composer: scenes placed on A1 paper at a scale or NTS,
   │          with the frame, title block, tables and notes                  (new: SH-11's paper transform)
   │             ├─► screen: the Drawing page's Sheet tab                      (canvas, #149)
   │             ├─► PDF writer  (vector)                                     (new)
   │             └─► CAD writer  (DWG + DXF, via ACadSharp)                   (new)
   │
   └─► 3D/BIM, later: the bars as 3D centre-lines → IFC4, then Revit     (its own study, after phase 2)
```

The sheet is the drawing as the window already draws it. The PDF and the CAD file are written from that same sheet, so what the owner approves on screen is what is sent for approval. Revit comes from the model and not from the sheet: Revit needs bars, and a sheet holds only lines.

## 2. The sheet: settled, with its sources

These are settled, and the study does not ask about them again:

| Item | Settled as | Source |
|---|---|---|
| Paper, sheet per type | A1 landscape, 841 × 594, frame 10 mm | #610 step 1, the owner's «السبعة مؤقتا…» |
| Elevation | NTS, cage 4 × D tall, every length dimensioned | #610 step 1 Q2 «ب: بلا مقياس كالنافذة» |
| Text | 3.5 and 5 mm (ISO 3098 series), labels 2.5 mm | #610 step 2; step 8 |
| Sections | three at 1:10, stacked; the cap section (DETAIL 1) at 1:20 | #660 step 10, #788 |
| Bar schedule | 12 columns, a sketch per row, mass by size; on sheet 3 for P1 | #610 step 4; #660 step 11 Q1 «اعتماد الخيار ب», Q2 A |
| Notes | the model's nine notes and the user's PROJECT NOTES lines, in the same place on every sheet | #610 step 6, #681 |
| Pile key | plan and coordinates table on sheet 1, ISO 5455 scale | #736, #788 |
| Title block | ISO 7200, seven rows; drawing number per type, or automatic `<prefix>-<type>-<sheet>` | #755 |
| Sheets | 1 coordinates, 2 cage, 3 BBS when sheet 2 has no room; `SHEET n OF m` | #788 |

**New on the approval set:**
- The status field reads `FOR APPROVAL`. It is a Settings value under #755, and needs no new input.
- By Q2, the set also carries a revision table above the notes, with no stamp box (§8).

## 3. What the drawing still lacks, and who builds it

The probe (§4) wrote the owner's three sheets as a real vector PDF. Zooming into it shows these gaps:

| Gap | Seen in the probe | Who builds it |
|---|---|---|
| Hatch | concrete and laps are flat tints on screen; on paper they become empty | **#141 phase 2, D1** `FillStyle(Solid \| Hatch45)`. The owner answered «أضف الثلاث» (#141 -7885742378). The session is `drawing-core-phase2` (local_f8ce3289). |
| Halo | the CUT-OFF text is crossed by its level line | **#141 phase 2, D2** `Label.Halo` |
| Dimensions | dimensions are lines plus text, composed by each module | **#141 phase 2, D3** `Dimension`, which a DXF/DWG `DIMENSION` maps to |
| Line weights on paper | the screen palette's widths | **T2, the drawing lane's** (coordinator's ruling, #1106 -7886177562): a print palette mapping each role to black and to an ISO 128-20 weight (group 0.5: thin 0.25, thick 0.5). Which role is thick follows ISO 3766, the standard for drawing concrete reinforcement: **the bars thick, the concrete outline thin** (coordinator's ruling, #1106 -7886184799). The probe (§4) drew the concrete outline thick; that was the probe's own reading, and only its file sizes are used here. `StrokeStyle` already takes `SizeUnit.Paper`. |
| Text style on paper | the screen draws Segoe UI in DIPs | **this plan, T3/T4**: the same face, sized in paper mm (`SizeUnit.Paper` exists) |
| Glyph coverage | the standard PDF font has no U+2212, so every level below datum printed as `?2.500` | **this plan, T3**: embed a subset of the screen font (Q3) |
| Paper transform | no scene can yet be placed on paper at a scale | **#1108**, the drawing lane's (SH-11 in the design, #141 "Not in this piece"); this plan's T1 composes the sheet on it |

**Coordination.** On 2026-12-20 this session asked `drawing-core-phase2` which of these its tasks take. Its scope is fixed by the owner's answer on #141: D1, D2 and D3. This plan takes none of those. It takes only T1 to T7 below, and builds the writers so that they draw hatch, halo and `Dimension` once #141's phase 2 lands. By the coordinator's rulings (#1106 -7886177562, -7886184799), the paper transform (#1108) and the print palette (T2) are the drawing lane's; T1, the sheet composer, stays with this plan.

## 4. The PDF path, measured

`probe.py` turns the owner-arranged sheets (step 11's builder, P1, `example-p1-whole-mm`) into PDF 1.7 and DXF R12. It is a measurement tool, not the product's writer: the product writes from the scene.

| Measured on P1's three A1 sheets | Value |
|---|---|
| Primitives | 647 lines, polygons and circles; 550 texts |
| Vector PDF, Flate-compressed, standard font | **18,624 bytes** (colour: 18,721) |
| Characters used | 72 glyphs. Only U+2212 `−` falls outside WinAnsi. |
| Segoe UI embedded whole (Flate) | 543,632 bytes |
| Segoe UI subset to the 72 glyphs (Flate, upper bound) | **14,778 bytes** |
| Segoe UI, Arial, Calibri `fsType` | 8: editable embedding allowed |

The libraries, measured on nuget.org on 2026-12-20 (the .NET Framework `lib/` folder, from each package's zip directory; licences from each `.nuspec`):

| Library | net48 size | Licence | Note |
|---|---|---|---|
| PDFsharp-gdi 6.2.4 | 784 KiB, plus 137 KiB of dependencies | MIT | **the last MIT version.** 6.5.0 (2026-10-14) and 6.5.1 are AGPL-3.0-only, so this would stay frozen. |
| iText 9.8.2 | over 5 MiB | AGPL | out |
| QuestPDF | 50 MB package with a native SkiaSharp | community licence | out: native x86/x64 inside 32-bit Excel |
| "Microsoft Print to PDF" through GDI+ | 0 | Windows | it depends on a Windows feature being present, and tests cannot run it without touching the printer (#1084) |
| **Own writer (recommended, Q3 A)** | about 600–900 lines, the session's estimate | ours | the scene is a closed set (`Polyline`, `Polygon`, `Arc`, `Marker`, `Label`, `Symbol`, and from #141 `Dimension`), and PDF vector operators map one to one. The font is a TrueType subset (CIDFontType2, Identity-H, with ToUnicode, so the text can be searched). |

With Q3 A, the three sheets come to about **33 KB** (18.6 + 14.8).

## 5. The CAD path: DWG and DXF, layers and units

- **The library: ACadSharp 3.8.67.** It is MIT-licensed and its net48 build is 1,507 KiB, plus System.Memory. It writes both DXF and DWG, AC1014 to AC1032 (from its README), and is active: last pushed 2026-12-18, 964 stars. DWG is a closed binary format and is never written by hand. netDxf, at 750 KiB, writes DXF only, and its last release was published 2025-01-02.
- **What the file holds (Q4 A, recommended):** the sheet as drawn, with 1 unit = 1 mm of paper and `$INSUNITS = 4` (mm). It has one file per sheet, named by the drawing number (#755). Model space holds the sheet, so the CAD file shows the same lines as the PDF. True size (Q4 B) cannot hold the NTS elevation: the 18,000 mm cage is drawn 524 mm long (#610).
- **Layers:** one per scene layer, prefixed `RX-`. The layer ids are read from `modules/rebarx/mbi.rebarx.ui/Drawing/*.cs`: annotation, bar.N, cap, concrete, lap, ring, section-cut, spiral. The sheet adds `RX-DIMENSION`, `RX-SHEET-FRAME`, `RX-TITLE` and `RX-TABLE`. Each layer carries its ISO 128 lineweight, and its colour is ACI 7 for black (Q1 A).
- **Measured as R12 by the probe:** 26.3, 49.4 and 25.6 KB for the three sheets. R2000 and later add their header tables to that.
- **Entities:** `LINE`, `LWPOLYLINE`, `ARC`/`CIRCLE`, `TEXT` with one text style (the screen face), `HATCH` (from D1) and `DIMENSION` (from D3).

## 6. Where Export lives in the window

This is settled by the concept, which the owner approved: Drawing is a page under Output, and its Sheet tab carries the export (concept v15 and v20, recorded on #310). The page asks only how the button looks and what one press writes (Q5):
- **Recommended:** one SplitButton, «Export PDF», with «Export CAD (DWG + DXF)» in its menu. One press writes the open type's sheets to one PDF beside the workbook, named by the drawing number.
- The SplitButton is Fluent's. The design source per pack is Fluent where Claude lacks the control (owner, 2026-12-17). The design stages (`mbi-design`) run before T6 is built.

## 7. Revit, later (Q6)

- Revit needs 3D bars, not lines. The clean road is therefore from the core model:
  - each bar's centre-line;
  - its mark and BS 8666 shape code;
  - its length and its diameter.
- RebarX's core holds almost all of this already (`PileSchedule`, `Results`). What it still lacks is the bars' 3D placement, around the cage at each zone.
- **Recommended (Q6 A):**
  - keep the core ready for 3D now, so that no new inputs are needed later;
  - after the approval sheet ships, open a study on IFC4 (`IfcPile`, `IfcReinforcingBar`, an open standard that Revit, Tekla and Allplan read);
  - measure in Revit whether those bars become native Rebar.
- **The alternatives:**
  - a Revit add-in that writes native Rebar: exact, but a second program tied to each yearly Revit release;
  - linking the DWG into Revit: 2D only, with no rebar schedules.

## 8. The owner's answers (2026-12-20)

The owner was asked in this study's session, with the question tool, on 2026-12-20. The page was open, and each option named its section of the page. The labels the owner picked, word for word, are also on #1106:

| | Question | The owner picked | So |
|---|---|---|---|
| Q1 | paper and colour | «A1 black (Recommended)» | A1, black, ISO 128-20 line group 0.5 (thin 0.25, thick 0.5) |
| Q2 | revision table and stamp box | «Table, no stamp box» | a five-row revision table above the notes on every sheet, with no stamp box. 312 mm stay free on sheet 2. The status reads FOR APPROVAL (#755). |
| Q3 | the PDF writer | «Own writer + font subset (Recommended)» | our own vector PDF writer, with a Segoe UI subset embedded (about 33 KB for P1's three sheets) |
| Q4 | the CAD file | «The sheet, DWG + DXF (Recommended)» | the sheet as drawn, 1 unit = 1 mm of paper, `RX-` layers, DWG and DXF through ACadSharp |
| Q5 | the Export button | «Export PDF ▾ Export CAD (Recommended)» | one SplitButton on the Drawing page's Sheet tab; it writes the open type |
| Q6 | Revit | «Later, IFC4 from the 3D model (Recommended)» | the core is kept 3D-ready now; an IFC4 study follows the approval sheet |

Q1's two weights have one exception since 2026-12-22: the spiral prints at its own width on sheet 2. The elevation's helix prints at 0.35 mm, and the details print the bar's width at their scale. This is the owner's choice D on #1518 (issuecomment-7963469031), built in #1585 (`PrintPalette.PrintedMm`).

## 9. The plan, split for GLM (to be filed only after the owner approves)

These tasks follow the owner's answers in §8. Each is one PR, sized for one builder run. None waits on a temporary piece.

| Task | Builds | Depends on | Size (estimate) |
|---|---|---|---|
| T1 | `mbi.platform.drawing` sheet composer, new files under `platform/mbi.platform/Drawing`: `Sheet` (paper size, frame), `Viewport` (scene, clip, scale 1:n or an NTS factor), paper-space primitives; pure, with tests and SVG pictures | #1108 (`PaperTransform`) | 500–700 |
| T2 | the print palette: role → black, ISO 128-20 weight, the bars thick and the concrete outline thin (ISO 3766); with tests. **The drawing lane's task**, not this plan's | T1 | 150–250 |
| T3a | the PDF writer: page tree, paths, arcs as Béziers, dashes in paper mm, Flate | T1, T2 | 400–600 |
| T3b | the PDF writer's text: TrueType subset (CIDFontType2, Identity-H, ToUnicode), with a test that U+2212 and Ø round-trip | T3a | 400–600 |
| T4 | the CAD writer through ACadSharp: DWG AC1032 and DXF, layers, lineweights, text style, mm; NOTICE line (#625) | T1, T2 | 400–600 |
| T5a–d | RebarX's sheets from the core: 2 (elevation, sections, cap), 1 (key plan, coordinates), 3 (BBS with sketches), then the revision table (no stamp box, Q2) and numbering | T1; the code needs #736, #755, #788 and #681 (#310's RebarX code session) | 4 × 400–800 |
| T6 | the window: the Sheet tab's preview and the Export split button; files beside the workbook; status line | T3, T4, T5; the design stages first | 500–800 |
| T7 | round-trip tests: the PDF reopened (page size, embedded fonts, extractable text); DWG and DXF reopened with ACadSharp's reader (layers, units) | T3, T4 | 200–400 |

Hatch, halo and `Dimension` are #141's (D1–D3). The writers draw them as they land, and no task here builds them.

**Order** (coordinator's ruling, #1106 -7886184799): #1108 → T1 → T3/T4 → T7 → T6. T5a–d are filed once #736, #755, #788 and #681 merge.
