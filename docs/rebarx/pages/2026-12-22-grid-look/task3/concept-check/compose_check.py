"""Composes #1377 task 3's concept check (#1644): concept v26 on the left, the window as task 3 builds it on the right.

python compose_check.py <v26 shots> <window capture> <out folder>

A copy of #1607's (../../../2026-12-22-results-on-input-pages/concept-check/compose_check.py), with Piles and Bar
schedule added (the UI lane's read, -7975533284 row 3). Piles, Pile types and Bar schedule: v26's window as drawn, and
its table whole below it, beside the window's page at 1100 x 640. Cage: v26 shows one zone table at a time, under its
Longitudinal, Spiral and Rings tabs, so its three zone tables are stacked on the left, each whole, beside the window's
Cage at 1100 x 640. The window's pages are the gallery's data states, which open a page as Excel does, with the results
the core works out. Both sides are Clay, light, at 150 %.
"""
import os
import sys

from PIL import Image, ImageDraw, ImageFont

v26_dir, window_dir, out_dir = sys.argv[1:4]
os.makedirs(out_dir, exist_ok=True)
font = ImageFont.truetype("C:/Windows/Fonts/segoeui.ttf", 30)
small = ImageFont.truetype("C:/Windows/Fonts/segoeui.ttf", 24)
GAP, HEAD, LABEL = 32, 60, 40
INK = "#1F1F1F"


def stack(images, labels):
    width = max(i.width for i in images)
    height = sum(i.height + LABEL + GAP for i in images) - GAP
    sheet = Image.new("RGB", (width, height), "#FFFFFF")
    draw = ImageDraw.Draw(sheet)
    y = 0
    for image, label in zip(images, labels):
        draw.text((4, y + 4), label, fill=INK, font=small)
        sheet.paste(image, (0, y + LABEL))
        y += image.height + LABEL + GAP
    return sheet


def side_by_side(left, right, left_label, right_label, out):
    width = left.width + GAP + right.width
    height = HEAD + max(left.height, right.height)
    sheet = Image.new("RGB", (width, height), "#FFFFFF")
    draw = ImageDraw.Draw(sheet)
    draw.text((8, 12), left_label, fill=INK, font=font)
    draw.text((left.width + GAP + 8, 12), right_label, fill=INK, font=font)
    sheet.paste(left, (0, HEAD))
    sheet.paste(right, (left.width + GAP, HEAD))
    sheet.save(out, "WEBP", quality=90, method=6)
    print(out, sheet.size, os.path.getsize(out))


window = lambda page: Image.open(os.path.join(window_dir, "RebarX-clay-light-data-%s-1100x640.png" % page)).convert("RGB")
for page, title in (("piles", "Piles"), ("pile-types", "Pile types"), ("schedule", "Bar schedule")):
    v26 = [Image.open(os.path.join(v26_dir, name % page)).convert("RGB") for name in ("v26-%s.png", "v26-%s-table.png")]
    side_by_side(stack(v26, ["v26's window, as drawn", "v26's table whole"]), window(page),
                 "Concept v26: " + title, "#1377 task 3: " + title + " in the window",
                 os.path.join(out_dir, "concept-%s.webp" % page))
tabs = ("longitudinal", "spiral", "rings")
zones = [Image.open(os.path.join(v26_dir, "v26-cage-%s-table.png" % t)).convert("RGB") for t in tabs]
side_by_side(stack(zones, ["v26's %s tab, its table whole" % t.capitalize() for t in tabs]), window("cage"),
             "Concept v26: Cage's zone tables", "#1377 task 3: Cage in the window",
             os.path.join(out_dir, "concept-cage.webp"))
