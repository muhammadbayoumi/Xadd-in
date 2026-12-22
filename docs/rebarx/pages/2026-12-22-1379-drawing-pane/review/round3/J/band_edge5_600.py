# J (round 3), S10 at 600x400: the band's outline against the outer bars in final5's types-p1, at three heights.
import sys
from PIL import Image
base = sys.argv[1] + '/RebarX-{}-o1a-types-p1-600x400.png'
for pack in ['clay-light', 'mint-light']:
    im = Image.open(base.format(pack)).convert('RGB')
    print('==', pack, im.size)
    for y in (330, 420, 520, 600):
        runs, prev = [], None
        for x in range(540, 930):
            c = im.getpixel((x, y))
            if c != prev:
                runs.append((x, c)); prev = c
        print('  y', y, runs)
