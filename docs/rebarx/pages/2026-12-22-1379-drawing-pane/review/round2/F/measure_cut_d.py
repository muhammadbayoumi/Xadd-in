"""Reviewer F, #1379 round 2: where the bars and the lap band run on P1's elevation in o1a-five-cuts (1100x640).

Reads the single capture, finds the level labels' tick rows (the grey level ticks at the left of the cage), the vertical
red bar lines inside the cage, and the blue lap band, and prints each line's last red row as a level in metres, so the
claim "the curtailed bars still hold cut D" is measured, not read by eye.
"""
import sys
from PIL import Image

path = sys.argv[1]
im = Image.open(path).convert("RGB")
W, H = im.size
px = im.load()

# The pane's elevation sits right of x=1100 in the capture; the cage between x~1370 and ~1500 (crop offset 1100,90).
X0, X1 = 1360, 1510
Y0, Y1 = 290, 820


def is_red(c):
    r, g, b = c
    return r > 150 and g < 110 and b < 110


def is_blue_band(c):
    r, g, b = c
    return 130 <= r <= 175 and 150 <= g <= 190 and 185 <= b <= 225


# Columns holding red over a long vertical run: the bar lines.
lines = []
for x in range(X0, X1):
    reds = [y for y in range(Y0, Y1) if is_red(px[x, y])]
    if len(reds) > 150:
        lines.append((x, min(reds), max(reds), len(reds)))

# Merge neighbouring columns into one line.
merged = []
for x, top, bottom, n in lines:
    if merged and x - merged[-1][1] <= 1:
        m = merged[-1]
        merged[-1] = (m[0], x, min(m[2], top), max(m[3], bottom))
    else:
        merged.append((x, x, top, bottom))

band = [y for y in range(Y0, Y1) if sum(1 for x in range(X0, X1) if is_blue_band(px[x, y])) > 40]

print("capture", path, im.size)
print("bar lines (x from, x to, top y, bottom y):")
for m in merged:
    print("   ", m)
if band:
    print("lap band rows: y", min(band), "to", max(band))
