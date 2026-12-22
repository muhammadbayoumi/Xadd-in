# RebarX pile case studies (#1513)

Sixteen bored-pile cases went through RebarX's own Export on main `e0b1119a`. Each sheet was read against EN 1536, ACI 318M-25, FHWA GEC 10 and AASHTO LRFD, and every finding is filed as an issue: #1521 to #1525, plus evidence on #1340, #1407, #1460, #1421 and #1132. The record is #1513.

**Second pass, 2026-12-22: drawing conventions.** The owner added BS 8666:2020, ACI MNL-66(20) with ACI 315R-18, and ISO 7200:2004 to the library. The same sheets were read against them, and five more findings are filed: #1555 (the BS 8666 edition), #1556 (5 mm dimensions and the 1 mm step), #1557 (the title block against ISO 7200), #1560 (legend and notation) and #1561 (the first spiral turn at the head). The BBS's form is noted on #788. The page's Conventions section shows them, and the artifact keeps the first page as rev-1.

The page is [index.html](index.html), also kept as the artifact [RebarX pile case studies](https://claude.ai/artifact/3fp7KByQ8EWXk5NRw577mv).

## What is here

| Path | What it is |
|---|---|
| `harness/` | A net48 console program that builds each case through the export path: `PileSchedule.Build`, `SheetNotes.Lines`, `RebarXSheet2.Of`, then `SheetPdf.Write` and `SheetCad.WriteDwg` / `WriteDxf`. It writes `<case>/<case>-<type>.pdf`, `.dwg` and `.dxf`, and a `facts.json` that holds every case's inputs, RebarX's own findings and the composed sheet. The cases and their purposes are in `Program.cs`. |
| `review.py` | It reads `facts.json` and checks each type against the clauses read, then writes `review.json`. Each check names its source, clause, kind (RQ requirement or RC recommendation, as the source states it), the value and the verdict, and says whether a RebarX rule flags it. |
| `build.py` | It writes `index.html`, `img/` and `pdf/` from `review.json` and the sheets. |
| `review.json`, `index.html`, `img/`, `pdf/` | This run's output. The DWG and DXF files are not kept. |

## Run it again

From the repository root, with PyMuPDF and Pillow installed:

```
dotnet build docs/rebarx/pages/2026-12-22-pile-case-studies/harness/Harness.csproj -p:REPO=<repository root> -o <bin>
<bin>/Harness.exe <out>
python docs/rebarx/pages/2026-12-22-pile-case-studies/review.py <out>/facts.json docs/rebarx/pages/2026-12-22-pile-case-studies/review.json
python docs/rebarx/pages/2026-12-22-pile-case-studies/build.py <out>
```

## Sources

The standards are the owner's copies. The page and the checks cite them by clause and paraphrase them, and none is in the repository. BS 8666:2020 is a scan: it was read by OCR and checked against its page images. The standards still missing from the owner's library are listed on the page and on #1513. Until they arrive, the conventions they hold (ISO 3766's bar symbols, ISO 128's lines, IStructE's detailing and the others) are not checked against a source.
