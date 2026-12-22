import sys, glob, os
from PIL import Image
THR = 150
def box(im):
    W, H = im.size; px = im.load()
    pts = [(x, y) for y in range(H) for x in range(W) if px[x, y] < THR]
    xs = [p[0] for p in pts]; ys = [p[1] for p in pts]
    l, t = min(xs), min(ys)
    return {(x - l, y - t) for x, y in pts}, max(xs) - l + 1, max(ys) - t + 1
def iou(m1, m2):
    best = 0
    for dx in range(-3, 4):
        for dy in range(-3, 4):
            s = {(x + dx, y + dy) for x, y in m2}
            best = max(best, len(m1 & s) / len(m1 | s))
    return best
pic = Image.open(sys.argv[1]).convert('L').crop(tuple(map(int, sys.argv[2:6])))
pm, pw, ph = box(pic)
print('picture ink', pw, 'x', ph)
for f in sorted(glob.glob(sys.argv[6])):
    m, w, h = box(Image.open(f).convert('L'))
    print(f'{os.path.basename(f):34s} ink {w} x {h}  IoU {iou(pm, m):.2f}')
