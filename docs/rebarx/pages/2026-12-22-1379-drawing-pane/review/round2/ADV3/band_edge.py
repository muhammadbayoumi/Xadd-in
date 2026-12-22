# B-MUST-2 (a) and E-S3: the band's outline beside the outer bar, and every line on the concrete, per pack, read
# across the cage at three heights of types-p1 at 1100x640 (ADV3's own read, not E's or G's).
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
    # the concrete is the colour just right of the cage's left outline; the band outline and the bar follow
    row = [im.getpixel((x, 340)) for x in range(1360, 1510)]
