# CAD sheets as layouts over an xref frame: study and trial (#2769)

28 December 2026, at `3313f1ef1`. A study: no product code changes. The owner's answers of that day on #2769 and #2770 are taken as settled.

**Result: it works with the pinned library.** ACadSharp 3.8.67 writes DWG and DXF files with a relative xref, A1 layouts and
viewports at different scales. AutoCAD 2026's console opens them with no recovery, AUDIT finds 0 errors, and a layout prints
the same as today's DWG.

**The owner's answer on how many sheets one drawing holds**, 29 December 2026 ([page](../../pages/2026-12-28-cad-files/)): «أ افتراضى و ب
أختيارى فى settings». **One drawing for each pile type is the default. One drawing for the whole project is a choice in Settings.**
Either way each sheet is a layout. One drawing for each sheet (C) is not offered.

## What was proved

"Console" is `accoreconsole.exe`. It opens no window, but a crash in it does: see *The AutoCAD crash*. All runs were on copies.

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
- The per-case checks for the layouts used the library's own reader. AutoCAD opened files from cases 11, 12 and 16, the tank and the road only.

### The AutoCAD crash

AutoCAD's console crashed five times on 28 December (19:27:41, and four at 19:28:52), and Autodesk's error report window opened on the
owner's desktop. **The cause was the plot script, not a drawing.** The script named the plotter without its folder. The console answered
`<DWG To PDF.pc3> not found` and asked again, took each later line as a plotter's name, and aborted when the script had no more
answers ("AutoCAD cannot continue", `ucrtbase.dll`, 0xc0000409).

- The logs of two of the five show that sequence. The other three ran the same script at the same moment; their logs were overwritten.
- The same drawings then plotted with the plotter's full path, and AUDIT found 0 errors in them.
- **Autodesk's reporter uploads by itself.** Its log shows three small crash dumps and graphics-card data sent, with nobody pressing Send.
- The consoles write to AutoCAD's own profile in the registry: "previous plot" now holds DWG To PDF, A1.
- `plot.sh` now stops when the plotter's file is missing or another console is running. Run one console at a time, and check that a new
  script answers every question AutoCAD can ask, a wrong answer's repeat included.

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

The owner, 28 December 2026, on #2769: StationX will write DWG and PDF too, «فنفس الفكرة الاساس يكون مستقل بحيث يبنى مرة واحدة
ويستخدمه التطبيقين», so that either program can move to another host without touching the other.

### Tried on products that do not exist

`trial-other/` draws a **tank** and a **road** with the same writer. It references `mbi.cad` alone, and it lists what was loaded: no RebarX,
no StationX, no window library, no Excel. AUDIT finds 0 errors in both drawings, and the three layouts that have a PDF print the same as
it to within 0.4 % of their ink ([picture](pictures/tank-and-road.png), AutoCAD's plots).

Four things in the platform are still RebarX's, and a second product would meet them:

| Found | Where | What to do |
|---|---|---|
| The tank's layers are named `RX-tank.wall-wall` | `SheetCad.LayerPrefix`, and the text style, hatch and dimension style names | The product gives the prefix; RebarX gives `RX-`, so its files do not change |
| The tank's wall prints thin, as every role the platform does not know | `PrintPalette.ThickRoles` and `OwnWidthRoles` list RebarX's bars and spiral | The product gives its roles' weights, to the PDF and the CAD writer alike |
| Reading the font for a PDF | `SheetFont` in `mbi.rebarx.project`, `SheetFontFile` in `mbi.rebarx.ui` | Move to the platform with #2770's parts |
| All files are written or none | `RebarXExport.WriteAll` | Moves with #2770, as its record says |

### The types

The arithmetic goes in the core and the writer only translates it, so a second writer repeats no calculation.

| Where | Type | Holds |
|---|---|---|
| `mbi.drawing.core` | `ModelDrawing` | A scene at one scale, drawn **once** in the model, and where it stands: placed for it, or at its own coordinates |
| | `SheetView` | A window on a drawing: its rectangle on paper, the point it centres on, its turn. Several can look at one drawing |
| | `SheetPage` | Tab name, paper size, own paper scene, views |
| | `SheetSet` | Pages, a frame for each paper size, layer prefix, role weights, the model's unit |
| | `LayoutPlan` | Worked out from a set: places, view centres, text and dimension factors |
| `mbi.cad` | `LayoutCad` | Writes a `LayoutPlan` with ACadSharp: layouts, viewports, frame file, xref or complete |
| Product | none of these | Its scenes, scales, file and tab names, words |
| Host | none of these | Where to save, and the message |

### `DependencyRuleTests`

- `mbi.drawing.core`, `mbi.cad`, `mbi.rebarx.project` and `mbi.rebarx.ui`: **no change**.
- `mbi.stationx.ui` **needs `CadAssembly` added** when it exports CAD. The owner has now said StationX will; the row still changes only
  in that PR, with their yes.
- A new test holds the rule: the made-up product's export runs and no product assembly is loaded.

### What a road asks that a pile sheet does not

None of this is work for now. The table says what the types above must leave open.

| A road needs | State | What keeps it possible |
|---|---|---|
| One plan over several sheets | Tried: two layouts look at one drawing | Drawing and view are separate types. The trial's writer cuts each drawing to its viewport, so a drawing must be written whole, or to all its views |
| A turned view | Tried: turned 40 degrees, and it prints level | `SheetView` has a turn, 0 today. Aim with `ViewTarget`, since `ViewCenter` turns with the view. The PDF writer cannot turn a view yet |
| 1:500 across, 1:50 up | Tried: AutoCAD measured 100000 along and 4000 up by itself | The exaggeration already exists. Only level and upright dimensions can be corrected; a sloping one must keep typed text |
| Plan and profile that agree on one sheet | Not tried | Two views on one page; the product gives matching centres |
| Real survey coordinates | Not tried | A drawing may keep its own place instead of being spread out |
| Metres as the model's unit | Not tried | The unit belongs to the set. Check that a frame in millimetres keeps its size in a drawing in metres |
| Long or mixed paper | Not tried | `SheetSize` takes any size; the frame is one for each size. The plotter's paper names cover standard sizes only |
| Texts that stay upright in a turned view | Seen: turned with the view | Labels may belong to a view, on their own layer |

### If the host were AutoCAD

An AutoCAD add-in writes into the open drawing through AutoCAD's own interface, so **`mbi.cad` and ACadSharp are not used there**. A new
host adapter takes their place and reads the same `LayoutPlan`.

| Stays as it is | Changes |
|---|---|
| The product's core, its scenes, `SheetSet`, `LayoutPlan`, the PDF | Layouts, viewports, page setups and xrefs are made by AutoCAD (its `acdbmgd.dll` has `LayoutManager`, `PlotSettingsValidator`, `AttachXref` and `ReloadXrefs`) |
| Frame and sheet content, names, scales | A second export **updates** what it drew, so each drawing and layout needs a lasting id. `SheetPage` and `ModelDrawing` carry one from the start |
| The rule that all is written or none | One AutoCAD transaction and one Undo, in place of temporary files |
| | The user's own edits, layers and text styles are in the same drawing and must survive |

**Versions:** AutoCAD 2026 runs on .NET 8 (`acdbmgd.runtimeconfig.json`). `mbi.drawing.core` and the cores of RebarX and StationX already build for
net48 and net8.0. `mbi.cad` builds for net48 only. That does not matter inside AutoCAD, but a .NET 8 host without AutoCAD would need it to
build for both; the pinned library has a net8.0 build.

## 5. Tasks for builders

Filed as issues under #2769. They start after the window has moved, the owner's word of 28 December: «بعد النافذة».

In order; 1 to 4 are platform, 5 and 6 are RebarX. Each merges by itself, and nothing changes for users before 6.

**1. A set of sheets, as data.** Files: new `ModelDrawing.cs`, `SheetView.cs`, `SheetPage.cs`, `SheetSet.cs` and `LayoutPlan.cs` in `platform/mbi.drawing.core`, tests in `tests/Drawing.Core.Tests`.
- Cases: no pages; two tabs with one name; a name AutoCAD refuses (`<>/\":;?*|=`) or over 255 characters; pages of different sizes; no frame; one drawing seen by two views; a non-whole scale (1:20.94); exaggeration 0.4, 2 and 10; a turn other than 0.
- Checks: each bad set is refused with a reason; a turn is refused with a reason until a writer draws it; placed drawings never overlap; dimension factors are `1 / exaggeration` upright and 1 level; no product is named; the dependency tests pass unchanged.

**2. The product gives its prefix and line weights.** Files: `platform/mbi.cad/SheetCad.cs`, `PrintPalette.cs` and `Pdf/SheetPdf.cs` in `platform/mbi.drawing.core`, their tests (`tests/Platform.Tests/Cad`, `tests/Drawing.Core.Tests`), and RebarX's calls.
- Cases: RebarX's own values; a made-up product's; a role with no weight.
- Checks: RebarX's DWG, DXF and PDF do not change; the made-up product's files hold no `RX-`; its thick roles print thick in all three.

**3. Layouts in one complete file.** Files: new `platform/mbi.cad/LayoutCad.cs`; `SheetCad.cs` shares its `Writer`, which draws at a given scale instead of moving entities afterwards as the trial does; tests in `tests/Platform.Tests/Cad`.
- Cases: viewports at 1:10 and 1:20; squeezed (0.4) and stretched (2); a sheet with no viewport; two layouts; two views of one drawing; every entity kind `SheetCad` writes.
- Checks, read back from DWG and DXF: paper 841 x 594; each scale; viewports locked and on a layer that does not print; a drawing seen twice is written once; dimension measure x length factor = the true length; `PSLTSCALE` 1 in the header and on each layout; today's `SheetCad` output unchanged.

**4. The frame as an xref.** Files: `LayoutCad.cs` and its tests.
- Cases: frame file and drawing; complete file; a frame name with spaces; two paper sizes; DWG and DXF.
- Checks: the path is `.\<name>.dwg`; no frame item is in the drawing and no sheet item is in the frame; a made-up product writes an export with no product assembly loaded; AUDIT finds 0 errors in both files (`trial/console.sh`, on a machine whose owner agreed to it).

**5. RebarX's sheets as a set.** Files: new `RebarXSheetSet.cs` in `modules/rebarx/mbi.rebarx.project/Drawing`, tests in `tests/RebarX.UI.Tests/Drawing`.
- Cases: all sample cases; one and three types; two revisions; a missing party.
- Checks: frame plus own items equal today's paper scene, item for item; the frame is equal on every sheet; number, title and revision are never in it.

**6. The export writes them.** Files: `modules/rebarx/mbi.rebarx.ui/RebarXExport.cs`, the Settings page and where its choices are kept, `ExportTests.cs`, `RELEASE_NOTES.md`. Needs #2770's folder and shared `WriteAll` first.
- Setting: **one drawing for each pile type** (default) or **one drawing for the project**. A project saved without the setting takes the default.
- Cases: each setting with xref and with complete; one type and three; the open type or all; the setting changed after an export; two types whose sheets would get the same tab name; the frame already there; a file open in AutoCAD.
- Checks: on the three-type sample the default writes 4 files and the project choice 2, the frame included; the project's drawing always holds every type, even when only the open type is exported, so no sheet is lost from it; files of the other setting are never deleted, and the message names them; all files are written or none; the frame is written with the drawings that read it; DXF is always complete (this study's recommendation, since other programs read it); case 16's plots match today's within 0.5 mm.

StationX's export is a task of its own later. It repeats none of 1 to 4.

## The trial

- `trial/`: `Trial.csproj`, `Program.cs` (cases, files, read-back), `LayoutCad.cs` (the layouts), `run.py` (runs cases), `console.sh` and `plot.sh` (AutoCAD's console), `compare.py` (plot against PDF).
- `trial-other/`: the tank and the road, with `trial/LayoutCad.cs` and no product. `files/tank-and-road/` holds their drawings.
- `files/`: cases 12 and 16. `today` is the current export, `complete` has no xref, `measured` has no typed dimension text; `read.json` holds what was read back.
- `pictures/layout-over-pdf.png`: case 16, sheet 2, plot (cyan) over RebarX's PDF (red).

```
dotnet build trial/Trial.csproj -p:REPO=<repo> -o <bin>
python -X utf8 trial/run.py <bin>/Trial.exe <out> 16-bundled-bars
dotnet build trial-other/Other.csproj -p:REPO=<repo> -o <bin2>
<bin2>/Other.exe <out2>
```

`plot.sh` needs a copy of AutoCAD's `DWG To PDF.pc3` beside it. AutoCAD refuses LISP files from folders it does not trust, so the scripts use only its own commands.
