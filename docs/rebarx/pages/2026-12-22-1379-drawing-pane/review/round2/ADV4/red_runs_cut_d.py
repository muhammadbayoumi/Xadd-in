"""ADV4, #1379 round 2: every vertical red run (bar ink) near cut D on P1's elevation in o1a-five-cuts, 1100x640.

F's measure_cut_d.py keeps only columns with more than 150 red rows, so a stock bar 2 m long (about 54 px at
26.78 px/m) cannot appear in it. This lists every red run of 10 rows or more between y 520 and 680, by column, so the
stopped lines' second stock bar (9.50 to 11.50 m by the core at 6b861bbf) is seen or not seen.

Usage: python -I red_runs_cut_d.py <capture.png>
"""
import sys
from PIL import Image

path = sys.argv[1]
im = Image.open(path).convert("RGB")
px = im.load()
X0, X1, Y0, Y1 = 1360, 1510, 520, 680
TOP_Y, PX_PER_M = 315.0, 26.78  # F's scale: 0.00 at y 315, 18.00 at y 797


def is_red(c):
    r, g, b = c
    return r > 150 and g < 110 and b < 110


def level(y):
    return (y - TOP_Y) / PX_PER_M


for x in range(X0, X1):
    runs, start = [], None
    for y in range(Y0, Y1 + 1):
        red = y < Y1 and is_red(px[x, y])
        if red and start is None:
            start = y
        elif not red and start is not None:
            if y - start >= 10:
                runs.append((start, y - 1))
            start = None
    if runs:
        print("x %d: " % x + ", ".join("y %d-%d (%.2f-%.2f m)" % (a, b, level(a), level(b)) for a, b in runs))
