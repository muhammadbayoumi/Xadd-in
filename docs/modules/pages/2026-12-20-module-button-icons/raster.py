"""Rasterise a 24-unit stroke shape to an RGBA PNG at a pixel size, by 8x supersampling (round caps and joins)."""
from PIL import Image, ImageDraw

SS = 8


def render(shape, size, stroke, colour=(0, 0, 0)):
    big = size * SS
    k = big / 24.0
    mask = Image.new("L", (big, big), 0)
    d = ImageDraw.Draw(mask)
    w = stroke * k
    r = w / 2
    for pts, closed in shape:
        seq = [(x * k, y * k) for x, y in pts]
        if closed:
            seq = seq + [seq[0]]
        for a, b in zip(seq, seq[1:]):
            d.line([a, b], fill=255, width=max(1, round(w)))
        for x, y in seq:
            d.ellipse([x - r, y - r, x + r, y + r], fill=255)
    mask = mask.resize((size, size), Image.BOX)
    img = Image.new("RGBA", (size, size), colour + (0,))
    img.putalpha(mask)
    return img
