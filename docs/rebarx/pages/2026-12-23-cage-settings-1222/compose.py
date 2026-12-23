"""Composes cage-rows-before-after.png from the gallery's captures: python compose.py <the shots before> <the shots after>."""
import os
import sys

from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
FONT = ImageFont.truetype("segoeuib.ttf", 22)
SIDES = [("Before", sys.argv[1]), ("After", sys.argv[2])]
BOX = (468, 118, 1412, 420)
WIDE, TALL = BOX[2] - BOX[0], BOX[3] - BOX[1]

out = Image.new("RGB", (2 * (WIDE + 24) + 24, 2 * (TALL + 60) + 16), "white")
draw = ImageDraw.Draw(out)
for column, (side, folder) in enumerate(SIDES):
    for row, theme in enumerate(("light", "dark")):
        x, y = 24 + column * (WIDE + 24), 16 + row * (TALL + 60)
        shot = Image.open(os.path.join(folder, "RebarX-clay-%s-settings-cages.png" % theme)).convert("RGB").crop(BOX)
        draw.text((x, y), "%s, %s: Detailing and fabrication" % (side, theme), fill="black", font=FONT)
        out.paste(shot, (x, y + 36))
        draw.rectangle((x - 1, y + 35, x + WIDE, y + 36 + TALL), outline="#999999")
out.save(os.path.join(HERE, "cage-rows-before-after.png"), optimize=True)
