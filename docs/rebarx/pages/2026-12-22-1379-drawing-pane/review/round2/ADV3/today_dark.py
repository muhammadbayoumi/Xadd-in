# E-S3: is O1 A's dark-pack figure newly worse than today's? Colours across today's elevation (main's layout, #1315) in
# clay-dark-today-left-out at 1100x640, against the same pack's o1a-types-p1. Runs of 2 px or more only.
import sys
from PIL import Image
from wcag import ratio
for name in ['clay-dark-today-left-out', 'clay-dark-o1a-types-p1', 'mint-dark-today-left-out']:
    im = Image.open(sys.argv[1] + '/RebarX-' + name + '-1100x640.png').convert('RGB')
    print('==', name)
    for y in (420, 520, 620, 720):
        runs, prev, start = [], None, None
        for x in range(1240, 1700):
            c = im.getpixel((x, y))
            if c != prev:
                if prev is not None and x - start >= 2: runs.append((start, x - start, prev))
                prev, start = c, x
        print('  y', y, [r for r in runs if r[2] not in ((38,38,36),(19,20,19))][:14])
