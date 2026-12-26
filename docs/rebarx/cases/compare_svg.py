"""Compare each case's sheets as SVG, the form the web window shows, with their PDFs, and say where the two differ.

usage: python -X utf8 docs/rebarx/cases/compare_svg.py [case ...]        no case compares them all

Edge draws the SVG in the colours of the print and PyMuPDF draws the PDF, both in grey at 6 pixels a millimetre. A pixel
differs when it is far darker or far lighter than everything around its place in the other picture, so the soft edges of the
two programs do not count. A sheet's number is how many pixels differ in the worst of its squares of 10 mm; over LIMIT, the
sheet differs. One wrong digit in the notes is too small for that, so the words of the two files are compared as well: a
sheet differs when one of them holds a word that the other does not. A fault that is in both files is not seen here.

Everything goes into a new folder, which stays and which the last line names: for each case its sheets' files and pictures
(<sheet>.svg.png, <sheet>.pdf.png), and for a sheet that differs <sheet>.worst.png, its worst square with one square around
it, the SVG above and the PDF below.

Exit code 0 when every sheet is alike, and 1 when one differs or when no sheet was compared.
Needs Windows with Edge, the .NET SDK, and openpyxl, PyMuPDF and Pillow. It opens no window.
"""
import array
import html
import json
import math
import os
import re
import subprocess
import sys
import tempfile
import winreg
from collections import Counter
from pathlib import Path

import pymupdf
from PIL import Image, ImageChops, ImageFilter

from run import HERE, REPO, tables_of

SCALE = 6           # pixels a millimetre
SQUARE = 10 * SCALE
FAR = 128           # of 255 greys: how much darker or lighter a pixel is than all those around its place to differ
# Over the 22 sheets of the 21 cases the worst square held 7 (2026-12-26, Edge 159). Of the faults tried by hand in one
# sheet, the smallest gave 14: a clip left out, or a "7." of 2.2 mm left out. The names of the title block's boxes, 1.7 mm
# and light grey, are too faint for this check, and so is one other digit in the notes or the title block (at most 5).
LIMIT = 10


def edge():
    key = r"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\msedge.exe"
    return winreg.QueryValue(winreg.HKEY_LOCAL_MACHINE, key).strip('"')


def draw_svg(browser, profile, path, colours):
    """The SVG as Edge draws it. The text's style is the page's: the PDF has no kerning and no ligatures."""
    svg = path.read_text(encoding="utf-8")
    width, height = (float(v) * SCALE for v in re.search(r'viewBox="0 0 (\S+) (\S+)"', svg).groups())
    page, picture = Path(str(path) + ".html"), Path(str(path) + ".png")
    page.write_text(
        '<!DOCTYPE html><html><head><meta charset="utf-8"><style>:root { %s }\n'
        "body { margin: 0; background: var(--drawing-paper) }\nsvg { display: block; width: %gpx; height: %gpx }\n"
        "svg text { font-kerning: none; font-variant-ligatures: none }</style></head><body>%s</body></html>"
        % (" ".join("%s: %s;" % v for v in colours.items()), width, height, svg), encoding="utf-8")
    subprocess.run([browser, "--headless=new", "--disable-gpu", "--hide-scrollbars", "--force-device-scale-factor=1",
                    "--user-data-dir=%s" % profile, "--window-size=%d,%d" % (round(width), round(height)),
                    "--screenshot=%s" % picture, page.as_uri()], check=True, capture_output=True, timeout=600)
    return Image.open(picture).convert("L")


def draw_pdf(path):
    picture = str(path) + ".png"
    zoom = SCALE * 25.4 / 72
    with pymupdf.open(path) as doc:
        doc[0].get_pixmap(matrix=pymupdf.Matrix(zoom, zoom)).save(picture)
    return Image.open(picture).convert("L")


def beyond(a, b):
    """How far each pixel of a is darker than the darkest, or lighter than the lightest, of the 3 x 3 at its place in b."""
    return ImageChops.lighter(ImageChops.subtract(b.filter(ImageFilter.MinFilter(3)), a),
                              ImageChops.subtract(a, b.filter(ImageFilter.MaxFilter(3))))


def worst_square(a, b):
    """The most pixels that differ in one square of 10 mm, and that square's column and row."""
    differ = ImageChops.lighter(beyond(a, b), beyond(b, a)).point(lambda v: 1 if v > FAR else 0)
    # Whole squares, so that one cut by the sheet's edge counts its pixels like the others.
    columns, rows = math.ceil(a.width / SQUARE), math.ceil(a.height / SQUARE)
    means = differ.crop((0, 0, columns * SQUARE, rows * SQUARE)).convert("F").reduce(SQUARE)
    squares = array.array("f", means.tobytes())
    at = max(range(len(squares)), key=squares.__getitem__)
    return round(squares[at] * SQUARE * SQUARE), at % columns, at // columns


def words_apart(sheet):
    """The words only one of the two files holds, "" when none. Arabic is left out: the PDF holds it shaped and turned round."""
    svg = re.findall(r"<text[^>]*>([^<]*)</text>", Path(sheet + ".svg").read_text(encoding="utf-8"))
    with pymupdf.open(sheet + ".pdf") as doc:
        texts = (html.unescape(" ".join(svg)), doc[0].get_text())
    a, b = (Counter(w for w in text.split() if not re.search("[\u0600-\u06ff\ufb50-\ufeff]", w)) for text in texts)
    return "".join("; only in the %s: %s" % (kind, " ".join(sorted(words))) for kind, words in (("SVG", a - b), ("PDF", b - a)) if words)


def save_worst(a, b, column, row, path):
    box = (max(0, column - 1) * SQUARE, max(0, row - 1) * SQUARE,
           min(a.width, (column + 2) * SQUARE), min(a.height, (row + 2) * SQUARE))
    parts = [p.crop(box).resize((3 * (box[2] - box[0]), 3 * (box[3] - box[1])), Image.Resampling.NEAREST) for p in (a, b)]
    both = Image.new("L", (parts[0].width, 2 * parts[0].height + SCALE), 128)
    both.paste(parts[0], (0, 0))
    both.paste(parts[1], (0, parts[0].height + SCALE))
    both.save(path)


def compare(browser, profile, sheet, colours):
    """The sheet's number and the words apart, or its two sizes, and whether it differs. sheet is its path without an ending."""
    a = draw_svg(browser, profile, Path(sheet + ".svg"), colours)
    b = draw_pdf(Path(sheet + ".pdf"))
    if abs(a.width - b.width) > 1 or abs(a.height - b.height) > 1:
        return "the SVG is %d x %d pixels and the PDF %d x %d" % (*a.size, *b.size), True
    common = (0, 0, min(a.width, b.width), min(a.height, b.height))
    a, b = a.crop(common), b.crop(common)
    count, column, row = worst_square(a, b)
    if count > LIMIT:
        save_worst(a, b, column, row, sheet + ".worst.png")
    words = words_apart(sheet)
    return str(count) + words, count > LIMIT or words != ""


def main():
    names = [n.strip("/\\") for n in sys.argv[1:]] or sorted(p.name for p in Path(HERE).glob("[0-9][0-9]-*") if p.is_dir())
    folder = Path(tempfile.mkdtemp(prefix="rebarx-svg-"))
    subprocess.run(["dotnet", "build", os.path.join(HERE, "harness", "Cases.csproj"), "-p:REPO=" + REPO, "-o", str(folder / "bin"),
                    "-v", "q", "-nologo", "-clp:ErrorsOnly"], check=True)
    browser, compared, differ = edge(), 0, 0
    for name in names:
        books = [p for p in Path(HERE, name).glob("*.xlsx") if not p.name.startswith("~$")]
        if len(books) != 1:
            sys.exit("%s holds %d workbooks, not one." % (name, len(books)))
        out = folder / name
        out.mkdir()
        tables = out / "tables.json"
        tables.write_text(json.dumps(tables_of(books[0])), encoding="utf-8")
        subprocess.run([str(folder / "bin" / "Cases.exe"), "run", str(tables), str(out)], check=True)
        facts, colours = (json.loads((out / f).read_text(encoding="utf-8")) for f in ("facts.json", "print.json"))
        for sheet in (s for t in facts["types"] for s in t["sheets"]):
            if sheet["refused"] is not None:
                print("%s, %s: RebarX makes no such sheet" % (name, sheet["name"]), flush=True)
                continue
            words, differs = compare(browser, folder / "edge", str(out / sheet["name"]), colours)
            compared, differ = compared + 1, differ + differs
            print("%s, %s: %s%s" % (name, sheet["name"], words, "  DIFFERS" if differs else ""), flush=True)
    print("%d sheets of %d cases, %d differ (at most %d is alike). Pictures: %s" % (compared, len(names), differ, LIMIT, folder))
    sys.exit(0 if compared and not differ else 1)


if __name__ == "__main__":
    main()
