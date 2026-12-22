import sys, glob, os
from PIL import Image
THR = 150
def lines_of(im):
    W, H = im.size; px = im.load()
    rows = [y for y in range(H) if any(px[x, y] < THR for x in range(W))]
    runs = []
    if not rows: return runs
    s = p = rows[0]
    for y in rows[1:]:
        if y != p + 1: runs.append((s, p)); s = y
        p = y
    runs.append((s, p))
    out = []
    for a, b in runs:
        cs = [x for x in range(W) if any(px[x, y] < THR for y in range(a, b + 1))]
        out.append((a, b, cs[0], cs[-1]))
    return out
def mask(im, box):
    a, b, l, r = box
    px = im.load()
    return {(x - l, y - a) for y in range(a, b + 1) for x in range(l, r + 1) if px[x, y] < THR}
def iou(m1, m2):
    best = 0
    for dx in range(-3, 4):
        for dy in range(-3, 4):
            s = {(x + dx, y + dy) for x, y in m2}
            u = len(m1 | s)
            if u: best = max(best, len(m1 & s) / u)
    return best
pic = Image.open(sys.argv[1]).convert('L').crop(tuple(map(int, sys.argv[2:6])))
pl = lines_of(pic)
print('picture lines (top,bottom,left,right):', pl, 'pitch', [pl[i+1][0]-pl[i][0] for i in range(len(pl)-1)], 'widths', [l[3]-l[2]+1 for l in pl])
pm = [mask(pic, l) for l in pl]
for f in sorted(glob.glob(os.path.join(sys.argv[6], '*.png'))):
    im = Image.open(f).convert('L')
    cl = lines_of(im)
    if len(cl) < 3: print(os.path.basename(f), 'lines', cl); continue
    cm = [mask(im, l) for l in cl]
    ious = [round(iou(pm[i], cm[i]), 2) for i in range(3)]
    print(f'{os.path.basename(f):42s} widths', [l[3]-l[2]+1 for l in cl], 'pitch', [cl[i+1][0]-cl[i][0] for i in range(2)], 'IoU per line', ious)
