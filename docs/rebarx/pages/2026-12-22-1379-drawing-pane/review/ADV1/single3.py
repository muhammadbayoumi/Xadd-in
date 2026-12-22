import sys, glob, os
from PIL import Image
# Like single.py, but ink is a dark pixel that is not the markers' orange, and the comparison skips the first glyph
# columns given by argv[7] (pixels from the left of the picture's ink) in both images.
THR = 150
def ink(im):
    W, H = im.size; px = im.load()
    pts = []
    for y in range(H):
        for x in range(W):
            r, g, b = px[x, y][:3]
            l = 0.299 * r + 0.587 * g + 0.114 * b
            orange = r > 180 and g < 140 and b < 100
            if l < THR and not orange: pts.append((x, y))
    return pts
def norm(pts, skip):
    xs = [p[0] for p in pts]; ys = [p[1] for p in pts]
    l, t = min(xs), min(ys)
    r = max(xs); m = {(r - x, y - t) for x, y in pts if r - x <= skip}
    return m, max(xs) - l + 1, max(ys) - t + 1
def iou(m1, m2):
    best = 0
    for dx in range(-3, 4):
        for dy in range(-3, 4):
            s = {(x + dx, y + dy) for x, y in m2}
            best = max(best, len(m1 & s) / len(m1 | s))
    return best
skip = int(sys.argv[7])
pic = Image.open(sys.argv[1]).convert('RGB').crop(tuple(map(int, sys.argv[2:6])))
pm, pw, ph = norm(ink(pic), skip)
print('picture ink', pw, 'x', ph)
for f in sorted(glob.glob(sys.argv[6])):
    m, w, h = norm(ink(Image.open(f).convert('RGB')), skip)
    print(f'{os.path.basename(f):40s} ink {w} x {h}  IoU (skipping {skip} px) {iou(pm, m):.2f}')
