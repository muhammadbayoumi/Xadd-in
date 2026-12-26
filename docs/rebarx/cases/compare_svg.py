"""Compare each case's sheets as the web window draws them, in SVG, with their PDFs.

usage: python -X utf8 compare_svg.py [case ...]        no case compares them all

Both are drawn at 6 pixels a millimetre, the SVG by Microsoft Edge with no window and the PDF by PyMuPDF. A pixel differs when
no pixel beside it in the other picture is within half the scale of it, so the soft edges of the two programs do not count. Each
sheet's number is the most such pixels in one square of 10 mm. The pictures stay in a new folder, which is printed.
Exit code 1 when a sheet differs, or when no sheet was compared.
It needs what run.py needs, and Pillow.
"""
import array
import json
import os
import re
import subprocess
import sys
import tempfile
import winreg

import pymupdf
from PIL import Image, ImageChops, ImageFilter

import run

SCALE = 6           # pixels a millimetre
SQUARE = 10 * SCALE
# Over the 22 sheets of the 21 cases the worst square held 7 (2026-12-26, Edge 159). Of the faults tried by hand in one sheet, the
# smallest gave 14: a clip left out, or a "7." of 2.2 mm left out. The names of the title block's boxes, 1.7 mm and light grey, are
# too faint for this check.
LIMIT = 10


def edge():
    with winreg.OpenKey(winreg.HKEY_LOCAL_MACHINE, r"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\msedge.exe") as key:
        return winreg.QueryValue(key, None)


def svg_picture(svg_path, colours, profile):
    """The SVG as Edge draws it, in the print's colours."""
    with open(svg_path, encoding="utf-8") as fh:
        svg = fh.read()
    width, height = (round(float(x) * SCALE) for x in re.search(r'viewBox="0 0 (\S+) (\S+)"', svg).groups())
    page, png = svg_path[:-4] + ".html", svg_path[:-4] + ".svg.png"
    with open(page, "w", encoding="utf-8") as fh:
        # The page's own drawing.css gives the text no kerning, as the PDF has none.
        fh.write('<!doctype html><meta charset="utf-8"><style>:root{%s}body{margin:0;background:var(--drawing-paper)}'
                 'svg{display:block;width:%dpx;height:%dpx}svg text{font-kerning:none}</style>%s'
                 % ("".join("%s:%s;" % c for c in colours.items()), width, height, svg))
    subprocess.run([edge(), "--headless=new", "--disable-gpu", "--hide-scrollbars", "--force-device-scale-factor=1",
                    "--user-data-dir=" + profile, "--window-size=%d,%d" % (width, height), "--screenshot=" + png,
                    "file:///" + page.replace("\\", "/").replace(" ", "%20")], check=True, capture_output=True)
    return Image.open(png).convert("L")


def pdf_picture(pdf_path):
    zoom = SCALE * 25.4 / 72
    with pymupdf.open(pdf_path) as doc:
        p = doc[0].get_pixmap(matrix=pymupdf.Matrix(zoom, zoom))
    picture = Image.frombytes("RGB", (p.width, p.height), p.samples).convert("L")
    picture.save(pdf_path + ".png")
    return picture


def worst_square(a, b):
    """The most differing pixels in one square, and the square's place."""
    def beyond(x, y):       # how far x is outside the range of y's pixels around it
        return ImageChops.lighter(ImageChops.subtract(x, y.filter(ImageFilter.MaxFilter(3))), ImageChops.subtract(y.filter(ImageFilter.MinFilter(3)), x))
    differ = ImageChops.lighter(beyond(a, b), beyond(b, a)).point(lambda v: 1 if v > 128 else 0).convert("F")
    share = differ.reduce(SQUARE)       # each square's mean
    counts = [round(v * SQUARE * SQUARE) for v in array.array("f", share.tobytes())]
    at = counts.index(max(counts))
    return counts[at], (at % share.width * SQUARE, at // share.width * SQUARE)


def compare(svg_path, colours, profile):
    """One sheet's number; where it differs, the worst square is saved from both, the SVG's above the PDF's."""
    a, b = svg_picture(svg_path, colours, profile), pdf_picture(svg_path[:-4] + ".pdf")
    if abs(a.width - b.width) > 1 or abs(a.height - b.height) > 1:
        return "the SVG is %d x %d pixels and the PDF %d x %d" % (a.size + b.size)
    b = b.crop((0, 0) + a.size)
    count, (x, y) = worst_square(a, b)
    if count > LIMIT:
        box = (x - SQUARE, y - SQUARE, x + 2 * SQUARE, y + 2 * SQUARE)
        both = Image.new("L", (3 * SQUARE, 6 * SQUARE + 10), 128)
        both.paste(a.crop(box), (0, 0))
        both.paste(b.crop(box), (0, 3 * SQUARE + 10))
        both.resize((both.width * 3, both.height * 3), Image.NEAREST).save(svg_path[:-4] + ".worst.png")
    return count


def main():
    names = [n.strip("/\\") for n in sys.argv[1:]] or sorted(d for d in os.listdir(run.HERE) if d[:2].isdigit())
    out = tempfile.mkdtemp(prefix="rebarx-svg-")
    subprocess.run(["dotnet", "build", os.path.join(run.HERE, "harness", "Cases.csproj"), "-p:REPO=" + run.REPO, "-o", os.path.join(out, "harness"),
                    "-v", "q", "-nologo", "-clp:ErrorsOnly"], check=True)
    sheets = bad = 0
    for name in names:
        case = os.path.join(run.HERE, name)
        book, = [f for f in os.listdir(case) if f.endswith(".xlsx") and not f.startswith("~$")]
        tables, folder = os.path.join(out, "tables.json"), os.path.join(out, name)
        with open(tables, "w", encoding="utf-8") as fh:
            json.dump(run.tables_of(os.path.join(case, book)), fh)
        subprocess.run([os.path.join(out, "harness", "Cases.exe"), "run", tables, folder], check=True)
        with open(os.path.join(folder, "facts.json"), encoding="utf-8") as fh:
            made = [s for t in json.load(fh)["types"] for s in t["sheets"]]
        with open(os.path.join(folder, "print.json"), encoding="utf-8") as fh:
            colours = json.load(fh)
        for sheet in made:
            if sheet["refused"]:
                print("%s, %s: RebarX makes no such sheet" % (name, sheet["name"]))
                continue
            result = compare(os.path.join(folder, sheet["name"] + ".svg"), colours, os.path.join(out, "edge"))
            differs = isinstance(result, str) or result > LIMIT
            sheets, bad = sheets + 1, bad + differs
            print("%s, %s: %s%s" % (name, sheet["name"], result, "  DIFFERS" if differs else ""), flush=True)
    print("%d sheets of %d cases, %d differ (at most %d is alike). Pictures: %s" % (sheets, len(names), bad, LIMIT, out))
    sys.exit(1 if bad or not sheets else 0)


if __name__ == "__main__":
    main()
