"""Measuring helpers for the v26 check of #1132 step 3 (read-only on the captures).

usage: python -I -X utf8 m.py <capture folder> <command> ...
"""
import sys
from collections import Counter

from PIL import Image

FOLDER = sys.argv[1]


def load(name):
    im = Image.open(FOLDER + "/" + name).convert("RGB")
    return im, im.load()


def hx(c):
    return "#%02X%02X%02X" % c


def lum(c):
    return 0.2126 * c[0] + 0.7152 * c[1] + 0.0722 * c[2]


def fill_of(px, box):
    """The most common colour in a box (x0, y0, x1, y1), inclusive."""
    x0, y0, x1, y1 = box
    cnt = Counter(px[x, y] for x in range(x0, x1 + 1) for y in range(y0, y1 + 1))
    return cnt.most_common(1)[0][0]


def ink(px, box, fill=None, tol=40):
    """The ink box of what differs from the fill by more than tol (sum of channel differences), and the darkest pixel."""
    x0, y0, x1, y1 = box
    if fill is None:
        fill = fill_of(px, box)
    xs, ys = [], []
    dark = None
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            c = px[x, y]
            d = sum(abs(c[i] - fill[i]) for i in range(3))
            if d > tol:
                xs.append(x)
                ys.append(y)
                if dark is None or lum(c) < lum(dark[0]):
                    dark = (c, x, y)
    if not xs:
        return None
    return (min(xs), min(ys), max(xs), max(ys)), dark, fill


def half_ink(px, box, fill, inkc):
    """The ink box by the checklist's rule: pixels at least half way from the fill to the ink colour (by luminance)."""
    x0, y0, x1, y1 = box
    lf, li = lum(fill), lum(inkc)
    mid = (lf + li) / 2
    xs, ys = [], []
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            c = px[x, y]
            if (li < lf and lum(c) <= mid) or (li > lf and lum(c) >= mid):
                xs.append(x)
                ys.append(y)
    if not xs:
        return None
    return (min(xs), min(ys), max(xs), max(ys))


def exact(px, box, colour):
    """How many pixels in the box equal the colour exactly."""
    x0, y0, x1, y1 = box
    return sum(1 for x in range(x0, x1 + 1) for y in range(y0, y1 + 1) if px[x, y] == colour)


def runs_x(px, y, x0, x1):
    out, prev, start = [], None, x0
    for x in range(x0, x1 + 1):
        c = px[x, y]
        if c != prev:
            if prev is not None:
                out.append((start, x - 1, hx(prev)))
            prev, start = c, x
    out.append((start, x1, hx(prev)))
    return out


def runs_y(px, x, y0, y1):
    out, prev, start = [], None, y0
    for y in range(y0, y1 + 1):
        c = px[x, y]
        if c != prev:
            if prev is not None:
                out.append((start, y - 1, hx(prev)))
            prev, start = c, y
    out.append((start, y1, hx(prev)))
    return out


def colour_count(px, box, colours):
    x0, y0, x1, y1 = box
    cnt = Counter(px[x, y] for x in range(x0, x1 + 1) for y in range(y0, y1 + 1))
    return {hx(c): cnt.get(c, 0) for c in colours}


if __name__ == "__main__":
    pass
