"""Concept v26 beside #1599, at the same size and scale, for the concept check (#1644).

    python -I compose.py <v26 pictures folder> <#1599 captures folder (light)> <#1599 captures folder (dark)> <out folder>
                         [<what the #1599 half is drawn from>]

The last argument names the build and the mock-up the captures come from, as "#1599 at 81cbc734 (mock-up 6c9da473)".
Without it, the label names the check's first captures.

Each image: v26 on the left, #1599 on the right, each under a label naming what it is drawn from.
"""
import pathlib
import sys

from PIL import Image, ImageDraw, ImageFont

FONT = ImageFont.truetype('segoeui.ttf', 26)
PAIRS = [
    ('concept-issues-light-1100x640', 'v26-issues-light-1100x640.png', 'light', 'RebarX-clay-light-issues-1100x640.png', '1100 × 640'),
    ('concept-issues-light-600x400', 'v26-issues-light-600x400.png', 'light', 'RebarX-clay-light-issues-600x400.png', '600 × 400'),
    ('concept-issues-dark-1100x640', 'v26-issues-dark-1100x640.png', 'dark', 'RebarX-clay-dark-issues-1100x640.png', '1100 × 640'),
    # v26 with no checks found beside #1599's empty list, for D3 and D11 (round 8, review A should 4).
    ('concept-empty-light-1100x640', 'v26-empty-light-1100x640.png', 'light', 'RebarX-clay-light-issues-empty-1100x640.png', '1100 × 640'),
]
LEFT = 'Concept v26 (v26.html), Clay {scheme}, {size} at 150 %: the Issues tab open on Pile types{none}'
SOURCE = '#1599 at 2da8bc2c (mock-up e3ab9f27)'
# The right half is the list as #1599 builds it: Q1 A, Q2 B (its count in the sidebar's sign) and Q3 A (round 9: Q2's
# recommendation is now A, no count, which q2a draws).
RIGHT = '{source}, Clay {scheme}, {size} at 150 %: as #1599 builds it{none}'


def labelled(picture, words):
    band = 56
    out = Image.new('RGB', (picture.width, picture.height + band), (236, 236, 236))
    ImageDraw.Draw(out).text((8, 12), words, fill=(20, 20, 19), font=FONT)
    out.paste(picture, (0, band))
    return out


def main():
    v26, light, dark, out = (pathlib.Path(a) for a in sys.argv[1:5])
    source = sys.argv[5] if len(sys.argv) > 5 else SOURCE
    out.mkdir(parents=True, exist_ok=True)
    for name, concept, scheme, mine, size in PAIRS:
        none = ', no issues' if '-empty-' in name else ''
        a = labelled(Image.open(v26 / concept).convert('RGB'), LEFT.format(scheme=scheme, size=size, none=none))
        b = labelled(Image.open((light if scheme == 'light' else dark) / mine).convert('RGB'),
                     RIGHT.format(source=source, scheme=scheme, size=size, none=none))
        gap = 48
        c = Image.new('RGB', (a.width + gap + b.width, max(a.height, b.height)), (222, 222, 222))
        c.paste(a, (0, 0))
        c.paste(b, (a.width + gap, 0))
        c.save(out / (name + '.png'))
        c.resize((c.width * 2 // 3, c.height * 2 // 3), Image.LANCZOS).save(out / (name + '.webp'), quality=88)
        print(name, c.size)


main()
