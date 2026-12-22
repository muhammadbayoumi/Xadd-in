import sys
from PIL import Image
p = sys.argv[1]
im = Image.open(p).convert('RGB')
W, H = im.size
px = im.load()
bg = px[5, 5]
print('size', im.size, 'backdrop', bg)
# scan the middle row from left/right; middle column from top/bottom, for first non-backdrop pixel
def first(seq):
    for i, c in seq:
        if c != bg:
            return i, c
    return None
ymid = H // 2
xmid = W // 2
print('left edge', first((x, px[x, ymid]) for x in range(W)))
print('right edge', first((x, px[x, ymid]) for x in range(W - 1, -1, -1)))
# columns: use a column near the left quarter (to avoid the markers that extend below the window)
for xc in (W // 4, xmid):
    print('col', xc, 'top edge', first((y, px[xc, y]) for y in range(H)), 'bottom edge', first((y, px[xc, y]) for y in range(H - 1, -1, -1)))
# print pixels around the edges
l = first((x, px[x, ymid]) for x in range(W))[0]
r = first((x, px[x, ymid]) for x in range(W - 1, -1, -1))[0]
print('row', ymid, [px[x, ymid] for x in range(l - 1, l + 4)], '...', [px[x, ymid] for x in range(r - 3, r + 2)])
xc = W // 4
t = first((y, px[xc, y]) for y in range(H))[0]
b = first((y, px[xc, y]) for y in range(H - 1, -1, -1))[0]
print('col', xc, [px[xc, y] for y in range(t - 1, t + 4)], '...', [px[xc, y] for y in range(b - 3, b + 2)])
print('window outer', r - l + 1, 'x', b - t + 1)
