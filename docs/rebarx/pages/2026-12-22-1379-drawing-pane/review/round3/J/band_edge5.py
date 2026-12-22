# J (round 3), S10: the band's outline against the outer bars in final5's types-p1, read across the cage at three
# heights at 1100x640 (as adversary 3's band_edge.py did on final4), then the gap of concrete between them.
import sys
from PIL import Image
from wcag import ratio
base = sys.argv[1] + '/RebarX-{}-o1a-types-p1-1100x640.png'
for pack in ['clay-light', 'clay-dark', 'mint-light', 'mint-dark', 'contrast']:
    im = Image.open(base.format(pack)).convert('RGB')
    print('==', pack)
    for y in (340, 450, 560):
        runs, prev = [], None
        for x in range(1360, 1510):
            c = im.getpixel((x, y))
            if c != prev:
                runs.append((x, c)); prev = c
        print('  y', y, runs)
