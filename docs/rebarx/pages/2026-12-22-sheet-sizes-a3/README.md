# RebarX sheet 2 at A3: a half-size copy, or an A3 layout of its own (2026-12-22)

This is the owner's page for #1429: https://claude.ai/artifact/S1eF9guZhy53LhToL5eUXG (slug
`ca8b6b3d-79ed-4918-8652-3f5633530f0f`, version `1797938828-f88a`). The owner asked on 2026-12-22: «الان اللوحة طالعة
a1 عاوز امكانية لاضافة فى الاداة بحيث اقدر اطلعها بمقايس مختلفة والاولووية a3».

The page draws the sample pile type P1 through main's code at `8c1770f6`: 1200 mm, an 18 m cage, 24 piles, cap PC1
1500 mm. It asks one question:

- **A (recommended):** the A1 sheet itself on an A3 page at one half (ISO 216), from the Export menu.
- **B:** an A3 layout of its own. The drawings are at 1:40 and 1:20, sheet 2 takes two A3 sheets, and the blocks column
  is designed again.

**The owner chose B on 2026-12-22: «B · لوحة A3 بترتيبها».** The answer and what B needs before a build are recorded on
#1429. The trial sheets here (`a3-b1.pdf`, `a3-b2.pdf`) and the facts are the starting point. The 12 blocks need
326.5 mm in a 277 mm column. 7 texts overlap at A3's scales: 5 in the main bars, 2 in the details.

## What is here

- `harness/` is a .NET Framework 4.8 console program. It references `mbi.rebarx.ui` and `mbi.cad` from the repository
  and writes these files:
  - `a1.pdf`: sheet 2 as `RebarXSheet2.Of` composes it and `SheetPdf.Write` writes it.
  - `a3-b1.pdf` and `a3-b2.pdf`: option B's trial. The harness places main's own scenes on A3 sheets at A3's scales:
    the main bars, the elevation, the sections, and the spiral and ring details. It writes every place it picks to the
    facts.
  - `facts.json`: every size, box and count the page uses, read from the sheets the code composed.

  It calls `MainBarsScene.Draw`, `PileSections.CutsOf`, `RebarXSheet2.Assign` and `DetailsScene.Draw` by reflection,
  because they are internal.
- `model.py` reads the facts and writes option A's copy (`a3-copy.pdf`) with PyMuPDF. It then measures every PDF: the
  text sizes, the line widths, and the texts that overlap.
- `build.py`, `page.html` and `overlap.js` are the mbi-ask skeleton's builder, page and layout check, carrying this
  page's question. The builder checks every number the page shows against the value the model gave.
- `index.html` is the page. `a1.pdf`, `a3-copy.pdf`, `a3-b1.pdf` and `a3-b2.pdf` are the files the page links to.
  Print them at 100% on A3.

## Rebuild

From this folder:

    dotnet build harness -c Release -p:REPO=<the repository's root>
    harness/bin/Release/net48/Harness.exe work
    python build.py --model model.py --work work --out index.html
    cp work/a1.pdf work/a3-copy.pdf work/a3-b1.pdf work/a3-b2.pdf .

PyMuPDF must be importable (`pip install pymupdf`). Run Python without `-I` when PyMuPDF is in the user's
site-packages. `work/` and the harness's `bin/` and `obj/` are build output: leave them out of a commit.

The builder checked 159 numbers. The page's layout check, run in the app's browser pane, reported "layout: clean,
nothing overlaps in 5 drawings".
