# CAD sheets as layouts over an xref frame: study and trial (#2769)

28 December 2026, at `3313f1ef1`. A study: no product code changes. The owner's answers of that day on #2769 and #2770 are taken as settled.

**Result: it works with the pinned library.** ACadSharp 3.8.67 writes DWG and DXF files with a relative xref, A1 layouts and
viewports at different scales. AutoCAD 2026's console opens them with no recovery, AUDIT finds 0 errors, and a layout prints
the same as today's DWG.

**Open for the owner:** how many sheets one drawing holds ([page](../../pages/2026-12-28-cad-files/)). Recommended: one drawing
for each pile type, with a layout for each sheet.

## What was proved

"Console" is `accoreconsole.exe`, which opens no window. All runs were on copies.

| Question | Answer | Proof |
|---|---|---|
| Relative xref | Yes | The path reads back as `.\Frame A1.dwg`. AutoCAD and DWG TrueView 2027 load it. It still loads after both files move to another folder. |
| Frame file missing | The drawing opens without its frame | AUDIT then reports one text of zero height (counted twice). With the frame present there are none, so it appears to be AutoCAD's own stand-in for the missing file. |
| Paper size | 841 x 594 mm | Read back in every file; the plotted PDFs measure 841.0 x 594.1 mm. |
| Several scales | Yes | AutoCAD lists viewports at `0.0500xp` (1:20) and `0.1000xp` (1:10), all locked. |
| Errors | 0 | AUDIT on eleven files of cases 11, 12 and 16: by type, by sheet, all types, complete, DXF and the frame alone. |
| All sample cases | 25 of 27 written and read back with no reader message | 13 and 18 are inputs the product already refuses to draw. |
| Same print as today | Yes | Case 11, sheets 2 and 4, and case 16, sheet 2: layout plot and today's DWG plot have no ink more than 0.5 mm apart. |

Against RebarX's own PDF, sheets 2 and 3 differ by 0.2 to 0.4 % of their ink. Schedule sheets differ by 6 to 7 %, because
AutoCAD sets large text slightly to one side. Today's DWG does exactly the same, so layouts do not cause it.

**Not proved**
- Neither program was opened in its normal window. Doing so needs the owner's yes.
- The console could not find a PDF printer by name, so whether the stored paper *name* is selected by itself is unknown. The
  paper was named by hand for the plots.
- The per-case checks for the layouts used the library's own reader. AutoCAD opened files from cases 11, 12 and 16 only.

**A trap for the build:** ACadSharp's `SpaceLineTypeScaling.Viewport` writes `PSLTSCALE` 0 and `Normal` writes 1, the reverse of
what the names suggest. With 0, the first layout's dashes would print at 1/20 of their length. Use `Normal`; AutoCAD's prompt confirmed it.

## 1. The elevation

One viewport has one scale, and the elevation has two. The two scales differ in both directions: across the 27 pile types in the
cases, 8 are squeezed to between 0.4 and 0.92 of their height, 16 are within 0.5 % of true, and 3 are *stretched* (1.33 to 2).

The hardest case is 16: a 24.9 m cage, 1000 mm pile, 1:20.9 across, height at 0.4. Drawn at true size at that scale the cage is
1189 mm tall, on paper 594 mm high; today it takes 476 mm.

| Way | What is seen on paper | What is measured in CAD |
|---|---|---|
| **A. Squeezed in the model, vertical dimensions corrected (recommended)** | Same as today, NTS | Widths true. Dimensions give true lengths. The DIST command gives 0.4 of a height. |
| B. Squeezed drawing placed on the layout itself | Same as today | Nothing true: DIST gives paper mm. The elevation is missing from the model. |
| C. True-size block inserted with a smaller Y scale | Same as today | As A, but text must stay outside the block, and arcs become ellipses when exploded. |
| D. True size with break lines | About 60 % of the cage (15 m of 24.9) is cut out; laps and spiral zones in the cut parts need another drawing | All true |
| E. True size in several viewports | 3 strips of 204 mm, 612 of about 670 mm of drawing width; the sections move to another sheet | All true |
| F. True size at one smaller scale | 1:52, so the 1000 mm pile is 19 mm wide instead of 48 | All true |

**A** is what the owner already chose (squeezed, NTS), plus one addition: the vertical dimensions' style carries a length factor of
`1 / exaggeration` (DIMLFAC). To prove it, the typed texts were removed and AutoCAD printed its own figures: **24900, 20900 and
4000**, the true lengths ([picture](pictures/typed-and-measured.png), typed on the left, measured on the right).

Of the figures printed on dimensions in the trial, two kinds do not match their measured length, both drawn that way on purpose
or already so today: a cap cut by a break line (2500 printed, 2207 drawn), and a ring's lap drawn along an arc (960 printed, 969 to 988
drawn; 328 on the 700 mm pile, whose sheet says it is drawn shorter). So **the printed text must stay typed**, as today.

## 2. Text, dimensions, marks and hatches

They go in model space with their drawing. Each viewport already has its own scene, laid out for one scale, so nothing is shown at two scales.

| Item | At 1:n in the model |
|---|---|
| Text and bar marks | Height x n |
| Dimensions | One style for each scale, DIMSCALE = n. After AutoCAD rebuilt all of them (DIMEDIT Home), the plot differed by 0.4 %, so an edited dimension keeps its size. |
| Hatch | Pattern spacing x n |
| Dashes | Unchanged, with `PSLTSCALE` = 1 |
| Line weights | Unchanged: always paper mm |

If one drawing is ever shown at two scales, it needs a second set of texts on its own layer, frozen in the other viewport. No
annotative text or dimension support was found in the library.

In the model the drawings keep their sheet arrangement, spread by the largest scale on the sheet, so they cannot overlap. The next
sheet's drawings stand to the right.

## 3. What is in the frame

| Frame file | Sheet's own file |
|---|---|
| Border and grid; boxes and labels in the same place on every sheet; project, owner, contractor and other parties | Title block (number, title, sheet n of m, scale, revision, date, signatures), revision table, notes, references, legend, key plan |

The frame list is explicit, and the trial stops if a listed item differs between two sheets. An automatic "whatever is equal" split was
tried first and rejected: it put the revision table in the frame, because the sample sheets share one revision.

**A consequence:** changing a party's name rewrites the frame, and so changes drawings already issued that read it. For issued
drawings use the complete file, which the Settings choice already gives.

## 4. The shared part

The owner, on #2769: «الاساس يكون مستقل بحيث يبنى مرة واحدة ويستخدمه التطبيقين».

| Where | What | `DependencyRuleTests` |
|---|---|---|
| `mbi.drawing.core` | `SheetPage` (tab name, sheet, which viewport is paper), `SheetSet` (pages, frame scene, frame name) | No change |
| `mbi.cad` | `LayoutCad`: layouts, viewports, frame file, xref or complete | No change: the row has `DrawingCore` and `CadLibrary` |
| `mbi.rebarx.project` | Which layers are frame, tab names, the set for a type | No change: it has `DrawingCore` |
| `mbi.rebarx.ui` | Calls the writer, reads the Settings choice | No change: it has `CadAssembly` |
| `mbi.stationx.ui`, later | The same calls | **Needs `CadAssembly` added**: a loosened row, so the owner's word |

## 5. Tasks for builders (not filed)

In order; 1 to 3 are platform, 4 and 5 are RebarX. Each merges by itself, and nothing changes for users before 5.

**1. A set of sheets, as data.** Files: new `SheetPage.cs` and `SheetSet.cs` in `platform/mbi.drawing.core`, tests in `tests/Platform.Tests`.
- Cases: no pages; two tabs with one name; a name AutoCAD refuses (`<>/\":;?*|=`) or over 255 characters; pages of different sizes; no frame.
- Checks: each bad set is refused with a reason; no product is named; the dependency tests pass unchanged.

**2. Layouts in one complete file.** Files: new `platform/mbi.cad/LayoutCad.cs`; `SheetCad.cs` shares its `Writer`, which draws at a given scale instead of moving entities afterwards as the trial does; tests in `tests/Platform.Tests/Cad`.
- Cases: viewports at 1:10 and 1:20; a non-whole scale (1:20.94); squeezed (0.4) and stretched (2); a sheet with no viewport; two layouts; every entity kind `SheetCad` writes.
- Checks, read back from DWG and DXF: paper 841 x 594; each scale; viewports locked and on a layer that does not print; no two drawings overlap in the model; dimension measure x length factor = the true length; `PSLTSCALE` 1 in the header and on each layout; today's `SheetCad` output unchanged.

**3. The frame as an xref.** Files: `LayoutCad.cs` and its tests.
- Cases: frame file and drawing; complete file; a frame name with spaces; DWG and DXF.
- Checks: the path is `.\<name>.dwg`; no frame item is in the drawing and no sheet item is in the frame; a made-up product writes an export with no RebarX assembly loaded; AUDIT finds 0 errors in both files (`trial/console.sh`).

**4. RebarX's sheets as a set.** Files: new `RebarXSheetSet.cs` in `modules/rebarx/mbi.rebarx.project/Drawing`, tests in `tests/RebarX.UI.Tests/Drawing`.
- Cases: all sample cases; one and three types; two revisions; a missing party.
- Checks: frame plus own items equal today's paper scene, item for item; the frame is equal on every sheet; number, title and revision are never in it.

**5. The export writes them.** Files: `modules/rebarx/mbi.rebarx.ui/RebarXExport.cs`, the Settings page, `ExportTests.cs`, `RELEASE_NOTES.md`. Needs the owner's answer on the page, and #2770's folder and shared `WriteAll` first.
- Cases: xref or complete; the open type or all; the frame already there; a file open in AutoCAD.
- Checks: all files are written or none; the frame is written with the drawings that read it; DXF is always complete (this study's recommendation, since other programs read it); case 16's plots match today's within 0.5 mm.

## The trial

- `trial/`: `Trial.csproj`, `Program.cs` (cases, files, read-back), `LayoutCad.cs` (the layouts), `run.py` (runs cases), `console.sh` and `plot.sh` (AutoCAD's console), `compare.py` (plot against PDF).
- `files/`: cases 12 and 16. `today` is the current export, `complete` has no xref, `measured` has no typed dimension text; `read.json` holds what was read back.
- `pictures/layout-over-pdf.png`: case 16, sheet 2, plot (cyan) over RebarX's PDF (red).

```
dotnet build trial/Trial.csproj -p:REPO=<repo> -o <bin>
python -X utf8 trial/run.py <bin>/Trial.exe <out> 16-bundled-bars
```

`plot.sh` needs a copy of AutoCAD's `DWG To PDF.pc3` beside it. AutoCAD refuses LISP files from folders it does not trust, so the scripts use only its own commands.
