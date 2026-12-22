# Colour runs across and down the elevation's cage at the same place in each pack's types-p1 capture at 1100x640.
import sys
from PIL import Image
from contrast_lib import ratio, runs
base = '../../../final4/RebarX-{}-o1a-types-p1-1100x640.png'
for pack in ['clay-light', 'clay-dark', 'mint-light', 'mint-dark', 'contrast']:
    im = Image.open(base.format(pack)).convert('RGB')
    print('==', pack)
    print(' across y=340:', runs(im, range(1340, 1520), 340))
    print(' down x=1435:', [r for r in runs(im, 1435, range(300, 870))])
