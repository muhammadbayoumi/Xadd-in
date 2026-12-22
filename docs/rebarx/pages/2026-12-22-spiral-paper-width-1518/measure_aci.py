"""Measure the line widths ACI's own typical details print with, for #1518's revision 2.

    python -I measure_aci.py <path to MNL-66(20) ACI Detailing Manual PDF> --out aci.json

Needs PyMuPDF (pip install pymupdf). The manual is the owner's copy and stays out of the repository.

Each scan crosses lines at right angles, in points from the page's top left. Along a scan, a small window around it is
rendered at 2,400 dpi in grey, and each dark run's ink is summed: the sum of (1 - grey) across the run, in pixels, is the
line's width however its edges were smoothed. A sloped line's width is that sum times the cosine of its slope.
"""
import argparse
import json
import math
import pathlib
import sys

import pymupdf

DPI = 2400
PT = 72 / DPI  # one render pixel, in points

# (key, figure, page, what, x0, y0, x1, y1, slope of the lines crossed in degrees)
SCANS = [
    ("fnd150.across", "FND-150", 265, "elevation across the shaft: outline, bar, centre line, bar, outline",
     219.3, 425.5, 294.5, 425.5, 0),
    ("fnd150.ties", "FND-150", 265, "elevation down the shaft: its ties", 248.7, 262.0, 248.7, 484.0, 0),
    ("fnd150.pier", "FND-150", 265, "pier tie detail across the tie", 392.7, 314.2, 471.3, 314.2, 0),
    ("fnd150.circular", "FND-150", 265, "circular tie detail across the tie", 392.7, 441.8, 471.3, 441.8, 0),
    ("col201.across", "COL-201", 153, "elevation across the column: outline, bar, spiral crossed along, bar, outline",
     258.5, 327.3, 350.2, 327.3, 0),
    ("col201.spiral", "COL-201", 153, "elevation down the column: the spiral's lines", 314.2, 62.2, 314.2, 166.9, 8.5),
]


def runs(doc, page_number, x0, y0, x1, y1):
    page = doc[page_number - 1]
    pad = 2.0
    clip = pymupdf.Rect(min(x0, x1) - pad, min(y0, y1) - pad, max(x0, x1) + pad, max(y0, y1) + pad)
    pix = page.get_pixmap(dpi=DPI, colorspace=pymupdf.csGRAY, clip=clip)
    k = DPI / 72

    def ink(x, y):
        xi, yi = int((x - clip.x0) * k), int((y - clip.y0) * k)
        if not (0 <= xi < pix.width and 0 <= yi < pix.height):
            return 0.0
        return 1 - pix.samples[yi * pix.stride + xi] / 255

    steps = int(math.hypot(x1 - x0, y1 - y0) * k)
    found, current = [], None
    for i in range(steps + 1):
        t = i / steps
        x, y = x0 + (x1 - x0) * t, y0 + (y1 - y0) * t
        value = ink(x, y)
        if value > 0.05:
            if current is None:
                current = [x, y, 0.0]
            current[2] += value
        elif current is not None:
            found.append(current)
            current = None
    if current is not None:
        found.append(current)
    return found


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("manual", type=pathlib.Path, help="the owner's copy of ACI MNL-66(20)")
    parser.add_argument("--out", type=pathlib.Path, help="where to write the widths, as JSON")
    args = parser.parse_args()
    doc = pymupdf.open(args.manual)
    scans = []
    for key, figure, page_number, what, x0, y0, x1, y1, slope in SCANS:
        found = runs(doc, page_number, x0, y0, x1, y1)
        widths = [round(s * PT * math.cos(math.radians(slope)), 4) for _, _, s in found]
        widths = [w for w in widths if w > 0.05]
        scans.append({"key": key, "figure": figure, "pdfPage": page_number, "what": what, "widthsPt": widths})
        print(f"{figure} p{page_number}, {what}: {', '.join(f'{w:.3f}' for w in widths)} pt")
    if args.out:
        args.out.write_text(json.dumps({"source": "ACI MNL-66(20), ACI Detailing Manual", "dpi": DPI, "scans": scans},
                                       indent=1) + "\n", encoding="utf-8", newline="\n")
    return 0


if __name__ == "__main__":
    sys.exit(main())
