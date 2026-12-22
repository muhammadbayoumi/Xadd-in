# Text lines in a region: pixels whose R, G and B are all under a threshold (dark text; markers are orange and excluded).
# Usage: ink_lines2.py picture x0 y0 x1 y1 [threshold]
import sys
from PIL import Image
path = sys.argv[1]
x0, y0, x1, y1 = map(int, sys.argv[2:6])
thr = int(sys.argv[6]) if len(sys.argv) > 6 else 110
im = Image.open(path).convert('RGB')
px = im.load()
lines, cur = [], None
for y in range(y0, y1):
    xs = [x for x in range(x0, x1) if max(px[x, y]) < thr]
    if xs:
        if cur is None:
            cur = [y, y, min(xs), max(xs), len(xs)]
        else:
            cur[1] = y; cur[2] = min(cur[2], min(xs)); cur[3] = max(cur[3], max(xs)); cur[4] += len(xs)
    elif cur is not None:
        lines.append(cur); cur = None
if cur is not None:
    lines.append(cur)
for t, b, l, r, n in lines:
    print(f"line y {t}-{b} (h {b-t+1}) x {l}-{r} (w {r-l+1}) ink {n}")
