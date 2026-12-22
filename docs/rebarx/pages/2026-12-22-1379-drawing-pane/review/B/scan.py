import sys
sys.path.insert(0, 'review/B')
from PIL import Image
from wcag import ratio, hexs
for f in sys.argv[1:]:
    im = Image.open(f).convert('RGB')
    print('==', f.split('/')[-1])
    print(' row y=430:')
    prev = None
    runs = []
    for x in range(1385, 1520):
        p = im.getpixel((x, 430))
        if p != prev:
            runs.append([x, p, 1])
        else:
            runs[-1][2] += 1
        prev = p
    for r in runs: print('   x', r[0], 'w', r[2], r[1], hexs(r[1]))
    print(' col x=1452:')
    prev = None
    runs = []
    for y in range(300, 760):
        p = im.getpixel((1452, y))
        if p != prev:
            runs.append([y, p, 1])
        else:
            runs[-1][2] += 1
        prev = p
    for r in runs: print('   y', r[0], 'h', r[2], r[1], hexs(r[1]))
