"""Set the gallery's captures side by side: compose.py <folder with one folder per capture, NAME-SIZE> ."""
import glob
import os
import sys

from PIL import Image, ImageDraw, ImageFont

root, here = sys.argv[1], os.path.dirname(os.path.abspath(__file__))
font = ImageFont.truetype("C:/Windows/Fonts/segoeui.ttf", 26)
STEPS = [("typing", "1  The first type being typed, Cage length still blank"), ("left", "2  The row left with Cage length blank")]
SHEETS = {
    "new-row.png": [("clay-light-first-pile-%s-0" % s, t) for s, t in STEPS],
    "new-row-smallest.png": [("clay-light-first-pile-%s-1" % s, t) for s, t in STEPS],
    "dark.png": [("clay-dark-first-pile-left-0", STEPS[1][1])],
}
for name, row in SHEETS.items():
    row = [(Image.open(glob.glob(os.path.join(root, d, "*.png"))[0]).convert("RGB"), t) for d, t in row]
    sheet = Image.new("RGB", (sum(im.width + 20 for im, _ in row), max(im.height for im, _ in row) + 60), (222, 222, 222))
    draw, x = ImageDraw.Draw(sheet), 0
    for im, text in row:
        draw.text((x + 40, 12), text, (0, 0, 0), font)
        sheet.paste(im, (x, 60))
        x += im.width + 20
    sheet.save(os.path.join(here, name))
