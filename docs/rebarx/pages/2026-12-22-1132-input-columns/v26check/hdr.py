"""Header words: dark-ink boxes (luminance under a threshold) inside given boxes.

usage: python -I -X utf8 hdr.py <folder> <file> x0,y0,x1,y1 [...]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import m  # noqa: E402

im, px = m.load(sys.argv[2])
for a in sys.argv[3:]:
    x0, y0, x1, y1 = (int(v) for v in a.split(","))
    xs, ys, dark = [], [], None
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            c = px[x, y]
            if m.lum(c) < 140:
                xs.append(x)
                ys.append(y)
                if dark is None or m.lum(c) < m.lum(dark):
                    dark = c
    if not xs:
        print(a, "no dark ink")
        continue
    print(a, "dark ink x %d-%d y %d-%d, darkest %s" % (min(xs), max(xs), min(ys), max(ys), m.hx(dark)))
