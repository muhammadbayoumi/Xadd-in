"""Rasterise each option's print PDF (written by the real SheetPdf) to PNG with PyMuPDF and sample the points the
harness gave in paper millimetres (from the lower-left corner)."""
import json, sys, pathlib
import pymupdf
out = pathlib.Path(sys.argv[1]); dpi = 300
facts = json.loads((out / "facts.json").read_text())
H = facts["print.sheet_h_mm"]
res = {}
for opt in "ABC":
    doc = pymupdf.open(out / f"print-{opt}.pdf")
    pix = doc[0].get_pixmap(dpi=dpi, colorspace=pymupdf.csRGB, alpha=False)
    pix.save(out / f"print-{opt}.png")
    def at(mm):
        x = round(mm[0] / 25.4 * dpi); y = round((H - mm[1]) / 25.4 * dpi)
        return "#%02X%02X%02X" % pix.pixel(x, y)
    for k in ("section_concrete", "section_bar", "elevation_concrete"):
        res[f"print.{opt}.{k}"] = at(facts[f"print.{k}_mm"])
(out / "print-samples.json").write_text(json.dumps(res, indent=1))
print(json.dumps(res, indent=1))
