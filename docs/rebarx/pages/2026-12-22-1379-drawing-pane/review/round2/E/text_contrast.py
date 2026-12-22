# Text contrast in the pane, per pack: the background is the region's most common colour, the text colour the
# commonest of the pixels within 5 % of the greatest contrast (a glyph's stem), as ClearType fringes lie between.
from collections import Counter
from PIL import Image
from contrast_lib import ratio
F = '../../../final4/RebarX-{}-{}-{}.png'

def measure(path, box):
    im = Image.open(path).convert('RGB').crop(box)
    px = list(im.getdata())
    bg = Counter(px).most_common(1)[0][0]
    best = max(ratio(c, bg) for c in px)
    ink = Counter(c for c in px if ratio(c, bg) >= 0.95 * best).most_common(1)[0][0]
    return bg, ink, ratio(ink, bg), best

def find_text_box(path, region):
    """The bounding box of pixels unlike the region's background, inside region (x0,y0,x1,y1)."""
    im = Image.open(path).convert('RGB')
    sub = im.crop(region)
    px = sub.load()
    bg = Counter(sub.getdata()).most_common(1)[0][0]
    xs, ys = [], []
    for y in range(sub.size[1]):
        for x in range(sub.size[0]):
            if ratio(px[x, y], bg) > 1.3:
                xs.append(x); ys.append(y)
    if not xs: return None
    return (region[0] + min(xs), region[1] + min(ys), region[0] + max(xs) + 1, region[1] + max(ys) + 1)

if __name__ == '__main__':
    import sys
    for pack in ['clay-light', 'clay-dark', 'mint-light', 'mint-dark', 'contrast']:
        # D2's heading at 1100x640: the band right of D1, under the tabs (y 190-235), left of the chevron.
        p = F.format(pack, 'o1a-types-p1', '1100x640')
        box = find_text_box(p, (1240, 192, 1385, 232))
        print(pack, 'D2 heading box', box, measure(p, box) if box else None)
