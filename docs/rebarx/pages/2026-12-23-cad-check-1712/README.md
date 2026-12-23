# #1712: the DWG and DXF's drawing content against the PDF

Run on main c8050c96, on case 01's P1 (PR #1710's harness) and CS-09's A, B and C (#1513's harness, BS 8666:2020).
The results are on #1712. **Not finished:** the files have not been opened in a CAD program yet.

Put a sheet's `.pdf`, `.dwg` and `.dxf` in one folder under one short name, add this folder to `PYTHONPATH`, and run there:

- `python -X utf8 render.py -n <name>` draws the DXF, lays it over the PDF without texts, and writes `<name>_lines_diff.png`:
  red is in the PDF alone, blue in the DXF alone. It needs the untouched PDF, and draws a pattern hatch as its outline only.
- `python -X utf8 txt.py <name>` compares the text strings.
- `python -X utf8 dims.py <name>.dxf` prints each dimension's text beside the distance between its points.
- `python -X utf8 sizes.py <name>` lists the texts that overlap, cross a line or leave the sheet at the CAD file's text size, and
  which of them do so at the PDF's size too (#1261).
- `DwgAgainstDxf.csproj` compares the DWG with the DXF through ACadSharp, the library that wrote both.
- `gen.py <root>` writes the AutoCAD console scripts for files in `<root>/acad`: dump, audit, plot as opened, rebuild the
  dimensions, plot again. **They have never run to the end.**

`cs09-C-lines.png` is CS-09 C's line work compared: grey is common to both.

## Running AutoCAD's console on the owner's PC

- Set `__COMPAT_LAYER=~ HIGHDPIAWARE` for the process. At 150 % scaling it otherwise sees 1280 by 720 and refuses to start.
- AutoCAD has to be opened normally once first. Until then the console looks for `acad2026.cfg` in Program Files and stops.
- Do not use `/isolate`: it copied 8.5 GB and then failed.
