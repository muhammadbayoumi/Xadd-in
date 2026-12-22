import sys
from PIL import Image
src, x0, y0, x1, y1 = sys.argv[1], *map(int, sys.argv[2:6])
target = tuple(int(sys.argv[6].lstrip('#')[i:i+2], 16) for i in (0, 2, 4))
tol = int(sys.argv[7])
im = Image.open(src).convert('RGB'); px = im.load()
hits = []
for y in range(y0, y1 + 1):
    for x in range(x0, x1 + 1):
        c = px[x, y]
        d = max(abs(c[i] - target[i]) for i in range(3))
        if d <= tol: hits.append((x, y, '#%02X%02X%02X' % c))
print(len(hits), 'pixels within', tol, 'of', sys.argv[6])
for h in hits[:40]: print(' ', h)
