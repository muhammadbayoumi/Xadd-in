"""Text contrast from drawn pixels.

For each region: the background is the region's most common colour; the ink is the colour, among those
that occur at least MIN times (so antialiased edges, which vary, are left out), with the highest contrast
against the background. Also prints the single most contrasting pixel, for transparency.
Usage: python -I textcontrast.py <picture> <name> <x0> <y0> <x1> <y1> [<name> <x0> ...]
"""
import sys
from collections import Counter
from PIL import Image

import os  # noqa: E402
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from wcag import ratio, hexs  # noqa: E402

MIN = 4


def measure(im, box):
    px = [im.getpixel((x, y)) for x in range(box[0], box[2]) for y in range(box[1], box[3])]
    cnt = Counter(px)
    bg = cnt.most_common(1)[0][0]
    steady = [c for c, n in cnt.items() if n >= MIN and c != bg]
    ink = max(steady, key=lambda c: ratio(c, bg)) if steady else None
    extreme = max(cnt, key=lambda c: ratio(c, bg))
    return bg, ink, cnt[ink] if ink else 0, extreme


def main(argv):
    im = Image.open(argv[0]).convert('RGB')
    rest = argv[1:]
    for i in range(0, len(rest), 5):
        name = rest[i]
        box = tuple(int(v) for v in rest[i + 1:i + 5])
        bg, ink, n, extreme = measure(im, box)
        if ink is None:
            print('%-28s %s  no steady ink' % (name, box))
            continue
        print('%-28s %-22s bg %s ink %s (x%d) %.2f:1 | extreme %s %.2f:1' % (
            name, str(box), hexs(bg), hexs(ink), n, ratio(ink, bg), hexs(extreme), ratio(extreme, bg)))


if __name__ == '__main__':
    main(sys.argv[1:])
