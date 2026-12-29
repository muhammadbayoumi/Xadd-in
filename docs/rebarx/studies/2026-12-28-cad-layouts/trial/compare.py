"""Lay an AutoCAD plot over RebarX's own PDF of the sheet: python -X utf8 compare.py <plot.pdf> <rebarx.pdf> <out.png> [dpi]

Prints the share of each one's inked pixels that has no ink of the other within 0.5 mm. In the picture RebarX's PDF is red,
the plot is cyan, and what both print is dark.
"""
import sys
import numpy as np
import pymupdf
from PIL import Image


def grey(path, dpi):
    page = pymupdf.open(path)[0]
    p = page.get_pixmap(dpi=dpi, colorspace=pymupdf.csGRAY)
    mm = 25.4 / 72
    print(path.replace("\\", "/").split("/")[-1], "%.1f x %.1f mm" % (page.rect.width * mm, page.rect.height * mm))
    return np.frombuffer(p.samples, np.uint8).reshape(p.height, p.stride)[:, :p.width]


def near(ink, r):
    out = ink.copy()
    for _ in range(r):
        g = out.copy()
        g[1:] |= out[:-1]; g[:-1] |= out[1:]; g[:, 1:] |= out[:, :-1]; g[:, :-1] |= out[:, 1:]
        out = g
    return out


dpi = int(sys.argv[4]) if len(sys.argv) > 4 else 100
a, b = grey(sys.argv[1], dpi), grey(sys.argv[2], dpi)
h, w = min(a.shape[0], b.shape[0]), min(a.shape[1], b.shape[1])
a, b = a[:h, :w], b[:h, :w]
r = max(1, round(0.5 / 25.4 * dpi))
ia, ib = a < 200, b < 200
print("plot only %.2f %%, RebarX only %.2f %%" % (100 * (ia & ~near(ib, r)).sum() / ia.sum(), 100 * (ib & ~near(ia, r)).sum() / ib.sum()))
Image.fromarray(np.dstack([a, b, b])).save(sys.argv[3])
