"""Set the gallery's captures side by side: compose.py <folder with one folder per capture, NAME-SIZE> ."""
import glob
import os
import sys

from PIL import Image, ImageDraw, ImageFont

root, here = sys.argv[1], os.path.dirname(os.path.abspath(__file__))
font = ImageFont.truetype("C:/Windows/Fonts/segoeui.ttf", 26)
STEPS = [("cage", "1  Cage, no pile type yet"), ("type", "2  Pile types, the first type typed"), ("zones", "3  Cage on P1, ready for its first zone")]
SHEETS = {
    "before-after.png": [[("clay-light-main-cage-0", "Before: Cage with no pile type"), ("clay-light-first-pile-cage-0", "After: Cage with no pile type")]],
    "first-pile.png": [[("clay-light-first-pile-%s-0" % s, t) for s, t in STEPS]],
    "first-pile-smallest.png": [[("clay-light-first-pile-%s-1" % s, t) for s, t in STEPS]],
    "first-pile-dark.png": [[("clay-dark-first-pile-%s-0" % s, t) for s, t in STEPS], [("clay-dark-first-pile-%s-1" % s, t) for s, t in STEPS]],
}
for name, rows in SHEETS.items():
    rows = [[(Image.open(glob.glob(os.path.join(root, d, "*.png"))[0]).convert("RGB"), t) for d, t in row] for row in rows]
    width = max(sum(im.width + 20 for im, _ in row) for row in rows)
    sheet = Image.new("RGB", (width, sum(max(im.height for im, _ in row) + 60 for row in rows)), (222, 222, 222))
    draw, y = ImageDraw.Draw(sheet), 0
    for row in rows:
        x = 0
        for im, text in row:
            draw.text((x + 40, y + 12), text, (0, 0, 0), font)
            sheet.paste(im, (x, y + 60))
            x += im.width + 20
        y += max(im.height for im, _ in row) + 60
    sheet.save(os.path.join(here, name))
