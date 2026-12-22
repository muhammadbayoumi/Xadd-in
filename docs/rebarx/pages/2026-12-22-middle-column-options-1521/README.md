# Sheet 2's middle column: four ways to draw the pile types it refuses (#1521, 2026-12-22)

This is the owner's page for #1521: the artifact [Sheet 2 middle column options](https://claude.ai/artifact/RD3weZbFuYdexv9FhKUty8) (slug `c40a10f7-67ef-4ad5-a8aa-c4878042d3bb`, version `1797958083-0bf1`). The owner asked on 2026-12-22, «Draw the options», after #1513's case studies found three pile types refused:
- CS-13: Ø1250, three cuts, 586 mm of 574.
- CS-14: Ø850, four cuts, 583.25 mm.
- CS-03: Ø1800, three cuts, 751 mm. It is also too wide: 413.04 mm of 388.32.

The page draws all three under each option, from main's own code:
- **A (recommended):** the sections at 1:20 where 1:10 does not fit.
- **B:** the sections in two columns, with the details left out.
- **C:** the head/toe row reserved only when a head or toe detail is drawn.
- **D:** what does not fit goes on a further sheet.

## The owner's answer, 2026-12-22

> «الاختيار A الموصى به مع العلم ان التفاصيل يجب ان تكون بنفس scale والاخذ فى عين الاعتبار انه اذا عدد sections زاد عن 3 يتم عمل صفحة فقط مخصصة للسيكشن»

The owner chose A, with two additions:
1. **The details take the same scale as the sections.** Today `DetailsScene` draws at 1:10 only, because its `Mm` is `RebarXSheet2.SectionRatio / 1000`, a constant. The details therefore need to take the sections' scale. The page drew A's details at 1:10, the only scale main has.
2. **More than three sections get a sheet of their own,** holding only the sections.

The record of the answer and what it needs before a build is on #1521.

## What is here

- `harness/` is a .NET Framework 4.8 console program.
  - It references `mbi.rebarx.ui` and #1513's case harness, and takes the cases from that harness by reflection, so the inputs have one source.
  - Every scene is main's: `ElevationScene`, `MainBarsScene`, `SectionScene` and `DetailsScene`. Each is placed by main's `Placed` and checked by main's `Check`, and every constant is read from main's assembly.
  - The harness places only the middle column. It uses a copy of `Layout.Of` that changes three things: the sections' scale, whether the head/toe row is reserved, and the number of columns.
  - It stops unless the copy reproduces main. At main's own setting, the copy must give `RebarXSheet2.Of`'s boxes for CS-02 (9 viewports) and CS-16 (5), and the heights `Of`'s refusal states for the three refused cases.
  - It writes `facts.json` and the PDFs in `pdf/`.
- `model.py` reads the facts and cuts the pictures from the PDFs.
- `build.py`, `page.html` and `overlap.js` are the mbi-ask skeleton, with #1429's reading of names (`data-name`), carrying #1521's question.
- `index.html` is the page and `question.json` is the question as it was asked.

The builder checked 195 numbers. The page's layout check, run in the app's browser pane, reported "layout: clean, nothing overlaps in 4 drawings". The facts were written on main `56112f8b`, then written again on `7952dc88` with no difference.

## Rebuild

From this folder:

    dotnet build harness/Options1521.csproj -p:REPO=<the repository's root> -o bin
    bin/Options1521.exe work
    python build.py --model model.py --work work --out index.html

PyMuPDF and Pillow must be importable. `bin/`, `work/` and the harness's `obj/` are build output; leave them out of a commit.
