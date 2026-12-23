"""Set a warnings page's print before and after side by side: compose.py <folder of NAME-before.pdf and NAME-after.pdf> NAME ..."""
import os
import sys

import pymupdf
from PIL import Image, ImageDraw, ImageFont

folder, names = sys.argv[1], sys.argv[2:]
here = os.path.dirname(os.path.abspath(__file__))
font = ImageFont.truetype("C:/Windows/Fonts/segoeui.ttf", 34)
for name in names:
    shots = []
    for state in ("before", "after"):
        for page in pymupdf.open(os.path.join(folder, "%s-%s.pdf" % (name, state))):
            foot = max(b[3] for b in page.get_text("blocks") if b[3] < page.rect.height * 0.93) + 15
            pix = page.get_pixmap(dpi=170, clip=pymupdf.Rect(0, 0, page.rect.width, foot))
            shots.append((state, Image.frombytes("RGB", (pix.width, pix.height), pix.samples)))
    columns = {s: [im for t, im in shots if t == s] for s in ("before", "after")}
    width = shots[0][1].width
    sheet = Image.new("RGB", (2 * width + 30, 60 + max(sum(i.height + 12 for i in c) for c in columns.values())), (225, 225, 225))
    draw = ImageDraw.Draw(sheet)
    for at, (state, pages) in enumerate(columns.items()):
        x, y = at * (width + 30), 60
        draw.text((x + 20, 8), state.capitalize(), (0, 0, 0), font)
        for im in pages:
            sheet.paste(im, (x, y))
            y += im.height + 12
    sheet.save(os.path.join(here, "warnings-%s.png" % name))
