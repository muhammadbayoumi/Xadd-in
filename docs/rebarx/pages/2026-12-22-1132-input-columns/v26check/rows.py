"""The record's row rules, rule to rule, down one column of a capture where no marker crosses.

    python -I rows.py <capture.png> <x> <y0> <y1>

A rule is a pixel darker than both pixels above and below it by more than 20 in R+G+B. The session ran it at x 1500
and 1600 (Source) to correct the check's row heights before posting (#1132 -7974516739).
"""
import sys

from PIL import Image

im = Image.open(sys.argv[1]).convert("RGB")
px = im.load()
x, y0, y1 = (int(a) for a in sys.argv[2:5])
lines = [y for y in range(max(y0, 1), min(y1, im.height - 1))
         if sum(px[x, y]) < sum(px[x, y - 1]) - 20 and sum(px[x, y]) < sum(px[x, y + 1]) - 20]
print("rules at", lines, "rule to rule", [b - a for a, b in zip(lines, lines[1:])])
