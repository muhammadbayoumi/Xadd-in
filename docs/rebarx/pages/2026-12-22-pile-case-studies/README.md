# RebarX pile case studies (#1513)

Sixteen bored-pile cases went through RebarX's own Export on main `e0b1119a`. Each sheet was read against EN 1536, ACI 318M-25, FHWA GEC 10 and AASHTO LRFD, and every finding is filed as an issue: #1521 to #1525, plus evidence on #1340, #1407, #1460, #1421 and #1132. The record is #1513.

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

The standards are the owner's copies. The page and the checks cite them by clause and paraphrase them, and none is in the repository. The standards not in the owner's library are listed on the page and on #1513. Until they arrive, the sheet's drawing conventions (BS 8666, ISO 3766, ISO 128 and the others) are not checked against a source.
