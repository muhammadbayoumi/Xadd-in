# E-S7 / G-O1: does the long mark's overlap come from the 404-DIP floor or from the title's length?
# Both pictures are O1 A at 1100x640 in Clay light, with the elevation at the same 606-px floor (log_table.txt).
# For each: the toe (the last concrete pixel down the column x=1440, inside the pile in both), then the rows under it that
# hold dark ink across the canvas (x 1250..1645): each band of such rows is a text line, or several lines run together.
# Also writes the two crops looked at: title_p1.png (types-p1) and title_overlap.png (types-p1 band above, long-mark below).
import sys
from PIL import Image
base = sys.argv[1] + '/RebarX-clay-light-o1a-'
CONCRETE = (214, 212, 204)
def near(c, ref, tol=8): return all(abs(a - b) <= tol for a, b in zip(c, ref))
def dark(c): return sum(c) < 450
for name in ('types-p1', 'long-mark'):
    im = Image.open(base + name + '-1100x640.png').convert('RGB')
    # The toe: the last row holding concrete across the pile (>= 20 px of it in x 1300..1600) before ten rows with none.
    toe, gap = None, 0
    for y in range(620, 1000):  # below the lap zone's fill, which is not concrete-coloured (types-p1 ends it near y 610)
        n = sum(1 for x in range(1300, 1601) if near(im.getpixel((x, y)), CONCRETE))
        if n >= 20: toe, gap = y, 0
        elif toe is not None:
            gap += 1
            if gap >= 10: break
    bands, start = [], None
    for y in range(toe + 1, toe + 90):
        ink = any(dark(im.getpixel((x, y))) for x in range(1250, 1646))
        if ink and start is None: start = y
        if not ink and start is not None: bands.append((start - toe, y - 1 - toe)); start = None
    if start is not None: bands.append((start - toe, toe + 89 - toe))
    xs = [x for x in range(1300, 1601) if near(im.getpixel((x, toe - 20)), CONCRETE)]
    print(name, 'toe at y', toe, '| concrete at the toe less 20 px: x', xs[0], '..', xs[-1], '(', xs[-1] - xs[0] + 1, 'px )',
          '| ink bands under the toe (px from the toe):', bands)
p1 = Image.open(base + 'types-p1-1100x640.png').convert('RGB')
lm = Image.open(base + 'long-mark-1100x640.png').convert('RGB')
c = p1.crop((1236, 640, 1662, 1000)); c.resize((c.width * 2, c.height * 2)).save('title_p1.png')
a, b = p1.crop((1236, 600, 1662, 740)), lm.crop((1236, 600, 1662, 740))
out = Image.new('RGB', (a.width * 2, a.height * 4 + 8), (255, 255, 255))
out.paste(a.resize((a.width * 2, a.height * 2)), (0, 0)); out.paste(b.resize((b.width * 2, b.height * 2)), (0, a.height * 2 + 8))
out.save('title_overlap.png')
