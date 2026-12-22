# #1521's four points: where a pile type's sections and details go (2026-12-22)

This folder holds the owner's page for the four points #1521 left open, the artifact [Sheet 2 sections: four points](https://claude.ai/artifact/RFbYfopjWEtHZGfap3nv7q) (slug `c46507c5-b0d6-4462-9165-2ec75c07f9c8`, version `1797961042-bac4`). It also keeps the probe behind #1541.

The owner chose #1521's option A on 2026-12-22, with two additions: «التفاصيل يجب ان تكون بنفس scale» and «اذا عدد sections زاد عن 3 يتم عمل صفحة فقط مخصصة للسيكشن». The coordinator asked for the points that answer left open to be drawn and put to the owner:
- (a) where the details go, and at which scale;
- (b) the sections sheet's number and title;
- (c) whether any section stays on sheet 2;
- (d) when the sections sheet is made.

## The owner's answers, 2026-12-22

He took the recommended option on all four:
- (a) «بجانب قطاعاتها 1:10 (مُوصى به)»: each section and its details together on the sections sheet, both at 1:10.
- (b) «اللوحة 3 من 4 (مُوصى به)»: the sections sheet is the type's sheet 3, titled `PILE TYPE <mark>: SECTIONS`. When the bar schedule needs a sheet of its own (#788), that sheet comes after it.
- (c) «لا، كلها على لوحة القطاعات (مُوصى به)»: no section stays on sheet 2. Sheet 2 keeps the elevation, the main bars and the head/toe row.
- (d) «دائمًا عند أكثر من 3 (مُوصى به)»: the sections sheet is made whenever a type has more than three cuts. This changes CS-15, which prints today on one sheet.

The answers, and what they ask of the build, are recorded on #1521.

## What the page measured (main `b3b3c55f`)

| Case | What happens to it |
|---|---|
| CS-13 (Ø1250, 3 cuts) | Stays on sheet 2 at 1:20, its details at 1:20: 398.50 of 574 mm (refused today at 586) |
| CS-03 (Ø1800, 3 cuts) | Same rule: 481 mm (refused today at 751) |
| CS-02 | Unchanged |
| CS-14 (Ø850, 4 cuts) | Sections and details on sheet 3 at 1:10: 467 mm |
| CS-15 (Ø800, 4 cuts) | Sections and details on sheet 3 at 1:10: 447 mm |

**The details at 1:20.** `DetailsScene` lays out its offsets in paper mm at 1:10 (`Mm = SectionRatio / 1000`), while its texts are sized in paper mm. Placed as it is at 1:20, its texts collide:
- 2 overlapping bar labels in CS-13, 2 in CS-03, 3 in CS-14 and 4 in CS-15;
- every title still prints `1:10`.

At 1:10, no text overlaps on any sheet. The owner's rule that the details take their sections' scale therefore needs `DetailsScene` to draw at the section's ratio.

## What is here

- `harness/` is a .NET Framework 4.8 console program (`Points1521`).
  - It references `mbi.rebarx.ui` and #1513's case harness.
  - Every scene is main's, placed by main's `Placed`, held by main's `Holding` and checked by main's `Check`.
  - Its places come from a copy of `Layout.Of`. At main's own setting, that copy must reproduce `Of`'s boxes for CS-02 (9 viewports) and CS-15 (11), and the refusal heights for CS-13, CS-03 and CS-14; otherwise the harness stops.
  - It writes `facts.json` and a PDF for every sheet of every option, in `pdf/`, named `<case>-<option>-<sheet>.pdf`.
- `probe/` runs main's `RebarXSheet2.Of` on CS-13's pile at diameters near the width limit, for #1541.
- `model.py` reads the facts back. It also counts, from the PDFs, the texts in each details box that overlap by more than 0.2 mm both ways (#1429's measure).
- `build.py`, `page.html` and `overlap.js` are the mbi-ask skeleton, carrying four questions.
  - `build.py` checked 129 numbers.
  - The page's layout check reported "layout: clean, nothing overlaps in 7 drawings".
- `index.html` is the page; `question.json` holds the questions as they were asked.

## Sources the page cites

- ACI MNL-66(20), ACI 315R-18:
  - §4.3 and Table 4.3: the order of sheets;
  - §4.7: section sheets, and a cut that names the sheet;
  - §4.8: sheet titles;
  - §4.9: detail sheets.
- ISO 7200:2004: §5.1.6 (sheet number), §5.1.7 (number of sheets), Table 2 (title).
- #788 (the bar schedule's sheet 3), #1406, #1541.

## Rebuild

From this folder:

    dotnet build harness/Points1521.csproj -p:REPO=<the repository's root> -o bin
    bin/Points1521.exe work
    python build.py --model model.py --work work --out index.html

PyMuPDF and Pillow must be importable. `bin/`, `work/` and the harness's `obj/` are build output; leave them out of a commit.
