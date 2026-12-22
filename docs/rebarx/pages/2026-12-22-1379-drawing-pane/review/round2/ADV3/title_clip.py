# E-S7 / G-O1: where the long mark's title ink starts and ends in the 1100x640 capture, against the elevation canvas's
# columns, and the canvas's bounds (its 3-px left/right paper edges). Rows 676-706 hold the title's line (G's box).
import sys
from PIL import Image
im = Image.open(sys.argv[1] + '/RebarX-clay-light-o1a-long-mark-1100x640.png').convert('RGB')
paper = (250, 249, 245)
def dark(c): return sum(c) < 450
# the title's band: rows where the elevation's text sits under the cage; find ink columns per row band
cols = set()
for y in range(684, 700):
    for x in range(1200, 1700):
        if dark(im.getpixel((x, y))): cols.add(x)
xs = sorted(cols)
print('ink columns in rows 684-699 (title line):', xs[0], '..', xs[-1], 'count', len(xs))
# canvas bounds: scan row 690 for the pane body's paper run edges
row = [im.getpixel((x, 690)) for x in range(1200, 1720)]
runs, prev, start = [], None, 1200
for i, c in enumerate(row):
    x = 1200 + i
    if c != prev:
        if prev is not None: runs.append((start, x - start, prev))
        prev, start = c, x
runs.append((start, 1720 - start, prev))
print('row 690 runs >= 3 px:', [r for r in runs if r[1] >= 3])
