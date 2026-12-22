"""J (round 3): at the scroll's end (o1a-keyboard-pagedown), how far the last caption's ink sits above the pane's bottom edge.
Usage: python -I bottom_gap.py <picture> <x0> <x1>; prints, from the bottom up, each row's count of dark pixels in x0..x1."""
import sys
from PIL import Image
im = Image.open(sys.argv[1]).convert("RGB"); x0, x1 = int(sys.argv[2]), int(sys.argv[3])
W, H = im.size
print("size", W, H)
px = im.load()
def dark(p): return sum(p) < 300
rows = []
for y in range(H - 1, H - 140, -1):
    n = sum(1 for x in range(x0, x1) if dark(px[x, y]))
    rows.append((y, n))
for y, n in rows: print(y, n)
