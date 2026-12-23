"""Piles: Platform and its neighbours, measured on a light 1100 x 640 capture.

usage: python -I -X utf8 pl.py <capture folder> <file> <header top> <header bottom line> <first row line>
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import m  # noqa: E402

F = sys.argv[2]
im, px = m.load(F)
W, H = im.size
htop, hline, r1line = int(sys.argv[3]), int(sys.argv[4]), int(sys.argv[5])
pitch = r1line - hline

# Column lines: GridLine pixels in a body row, below the text.
y = r1line - 3
lines = [x for x in range(0, W) if m.hx(px[x, y]) in ("#D9D8D5", "#A0A0A0")]
# keep only those that run the whole row height
lines = [x for x in lines if all(m.hx(px[x, yy]) in ("#D9D8D5", "#A0A0A0") for yy in range(hline + 2, r1line))]
print("column lines:", lines)

header = m.runs_x(px, (htop + hline) // 2, 0, W - 1)
print("header separators:", [r for r in header if r[1] - r[0] <= 1 and r[2] in ("#E5E5E5", "#A0A0A0")])

rows = [("header", htop + 2, hline - 1)]
for i in range(6):
    rows.append(("row%d" % (i + 1), hline + 1 + i * pitch, hline + (i + 1) * pitch - 1))

for left, right in zip(lines, lines[1:]):
    x0, x1 = left + 1, right - 1
    if x1 < x0:
        continue
    out = []
    for name, y0, y1 in rows:
        res = m.ink(px, (x0, y0, x1, y1))
        if res is None:
            out.append("%s: blank (%s)" % (name, m.hx(m.fill_of(px, (x0, y0, x1, y1)))))
            continue
        (ix0, iy0, ix1, iy1), dark, fill = res
        out.append("%s: ink x %d-%d y %d-%d, L+%d, R-%d, dark %s, fill %s" % (
            name, ix0, ix1, iy0, iy1, ix0 - left, right - ix1, m.hx(dark[0]), m.hx(fill)))
    print("column %d-%d:" % (left, right))
    for o in out:
        print("   ", o)
