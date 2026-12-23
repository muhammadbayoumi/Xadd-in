# Text size on sheet 2, before and after (#1261, #1458)

`before-after-01.png` and `before-after-16.png` show the whole sheet 2 of study cases 01 and 16, before and after a text's size became the height of its capitals.

- `cases.py <repo> <work> mainbin newbin` prints every study case with two builds of `docs/rebarx/cases/harness`, main's in `<work>/mainbin` and the branch's in `<work>/newbin`, and says which sheets' refusals changed.
- `pair.py <work>` draws the two pictures from what `cases.py` left.
- `overlay.py <sheet.pdf> <plot.pdf> <out.png> x0,y0,x1,y1:zoom` lays a TrueView plot of the DWG over the PDF.

The scripts need PyMuPDF and Pillow.
