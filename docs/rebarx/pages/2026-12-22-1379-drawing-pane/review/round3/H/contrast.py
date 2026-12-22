"""Reviewer H, round 3: contrast of the drawn colours, read from the captures (no new capture).

For a region, the background is the most common colour, and the ink is the pixel farthest in luminance from it
(the stroke core of text, which reaches the nominal colour at 150 %). Prints the WCAG 2.2 contrast ratio of each.
Usage: python -I contrast.py <final5 folder>
"""
import sys
from collections import Counter
from PIL import Image


def lum(c):
    def ch(v):
        v = v / 255.0
        return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4
    r, g, b = c[:3]
    return 0.2126 * ch(r) + 0.7152 * ch(g) + 0.0722 * ch(b)


def ratio(a, b):
    la, lb = lum(a), lum(b)
    hi, lo = max(la, lb), min(la, lb)
    return (hi + 0.05) / (lo + 0.05)


def region(img, box):
    px = list(img.crop(box).convert('RGB').getdata())
    bg = Counter(px).most_common(1)[0][0]
    ink = max(px, key=lambda p: abs(lum(p) - lum(bg)))
    return bg, ink


def hexc(c):
    return '#%02X%02X%02X' % c[:3]


def main(folder):
    # (file, label, box) — boxes in the single capture's pixels, found by looking once at each layout
    jobs = []
    for pack in ('clay-light', 'clay-dark', 'mint-light', 'mint-dark', 'contrast'):
        for size, d2, words in (('1100x640', (1245, 195, 1400, 225), (1245, 255, 1460, 285)),
                                ('600x400', (553, 195, 700, 225), (553, 255, 770, 285))):
            jobs.append(('RebarX-%s-o1a-types-p1-%s.png' % (pack, size), pack + ' D2 title ' + size, d2))
            jobs.append(('RebarX-%s-o1a-left-out-%s.png' % (pack, size), pack + ' «Not drawn» words ' + size, words))
    for f, label, box in jobs:
        try:
            img = Image.open(folder + '/' + f)
        except FileNotFoundError:
            print('missing', f)
            continue
        bg, ink = region(img, box)
        print('%-40s bg %s ink %s  %.2f:1' % (label, hexc(bg), hexc(ink), ratio(bg, ink)))


if __name__ == '__main__':
    main(sys.argv[1])
