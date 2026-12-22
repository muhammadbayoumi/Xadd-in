# Find text lines in a region of a picture: rows whose pixels are darker than a threshold, grouped into lines,
# with each line's ink box. Usage: ink_lines.py picture x0 y0 x1 y1 [threshold] [dark|light]
import sys
from PIL import Image
path = sys.argv[1]
x0, y0, x1, y1 = map(int, sys.argv[2:6])
thr = int(sys.argv[6]) if len(sys.argv) > 6 else 150
mode = sys.argv[7] if len(sys.argv) > 7 else 'dark'
im = Image.open(path).convert('L')
def ink(v):
    return v < thr if mode == 'dark' else v > thr
rows = []
for y in range(y0, y1):
    xs = [x for x in range(x0, x1) if ink(im.getpixel((x, y)))]
    rows.append((y, xs))
lines, cur = [], None
for y, xs in rows:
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
