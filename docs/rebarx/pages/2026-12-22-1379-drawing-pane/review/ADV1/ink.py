import sys
from PIL import Image
# Print the ink bounding box (pixels darker than a threshold) of a region, and the column/row extents of each text line
src, x0, y0, x1, y1 = sys.argv[1], *map(int, sys.argv[2:6])
thr = int(sys.argv[6]) if len(sys.argv) > 6 else 150
im = Image.open(src).convert('L').crop((x0, y0, x1, y1))
W, H = im.size
px = im.load()
rows = [y for y in range(H) if any(px[x, y] < thr for x in range(W))]
cols = [x for x in range(W) if any(px[x, y] < thr for y in range(H))]
if not rows:
    print('no ink'); sys.exit()
print('ink box abs: x', x0 + cols[0], '-', x0 + cols[-1], ' y', y0 + rows[0], '-', y0 + rows[-1], ' size', cols[-1] - cols[0] + 1, 'x', rows[-1] - rows[0] + 1)
# lines: runs of rows with ink
runs = []
start = prev = rows[0]
for y in rows[1:]:
    if y != prev + 1:
        runs.append((start, prev)); start = y
    prev = y
runs.append((start, prev))
for a, b in runs:
    cs = [x for x in range(W) if any(px[x, y] < thr for y in range(a, b + 1))]
    print('  line y', y0 + a, '-', y0 + b, '(h', b - a + 1, ') x', x0 + cs[0], '-', x0 + cs[-1], '(w', cs[-1] - cs[0] + 1, ')', 'ink px', sum(1 for y in range(a, b + 1) for x in range(W) if px[x, y] < thr))
