"""Composes 1299c's concept check (#1644): concept v26's Cage on the left, the window's Cage on the right, at the same
size and scale (both at 150 %), and the two «Pile type» rows enlarged beside each other.

python -I -X utf8 compose_v26.py <v26 folder> <capture folder> <out folder> <the window's caption> [looks]

Based on #1377 task 3's compose_check.py (docs/rebarx/pages/2026-12-22-grid-look/task3/concept-check at 7f3c4f0e).
The window's pictures are the gallery's three-types state, which opens Cage as Excel does with P1 chosen, as v26 opens
it. looks: the looks to set beside v26, a, b and c by default. Out, for each scheme and size v26 was drawn at:
concept-cage-<scheme>-<size>-<look>.png, and concept-row-<scheme>-<size>.png, v26's row over each look's, enlarged 2x
with nearest-neighbour so each picture pixel stays a square of four.
"""
import json
import os
import sys

from PIL import Image, ImageDraw, ImageFont

v26_dir, cap_dir, out_dir, caption = sys.argv[1:5]
looks = sys.argv[5].split(",") if len(sys.argv) > 5 else ["a", "b", "c"]
os.makedirs(out_dir, exist_ok=True)
font = ImageFont.truetype("C:/Windows/Fonts/segoeui.ttf", 30)
small = ImageFont.truetype("C:/Windows/Fonts/segoeui.ttf", 24)
GAP, HEAD = 32, 60
INK = "#1F1F1F"
NAMES = {"a": "A · concept v26's group", "b": "B · Claude's segmented control", "c": "C · Windows' own buttons"}
rows = json.load(open(os.path.join(v26_dir, "v26-cage-row.json"), encoding="utf-8"))


def side_by_side(left, right, left_label, right_label, out):
    # Each picture's column is as wide as its caption too, so no caption is cut at the sheet's edge or runs over the
    # other picture (the window's caption is wider than its 600 x 400 picture).
    measure = ImageDraw.Draw(Image.new("RGB", (1, 1)))
    lw = max(left.width, int(measure.textlength(left_label, font=font)) + 16)
    rw = max(right.width, int(measure.textlength(right_label, font=font)) + 16)
    sheet = Image.new("RGB", (lw + GAP + rw, HEAD + max(left.height, right.height)), "#FFFFFF")
    draw = ImageDraw.Draw(sheet)
    draw.text((8, 12), left_label, fill=INK, font=font)
    draw.text((lw + GAP + 8, 12), right_label, fill=INK, font=font)
    sheet.paste(left, (0, HEAD))
    sheet.paste(right, (lw + GAP, HEAD))
    sheet.save(out)
    print(out, sheet.size)


def v26_row(name):
    # v26's row: from the label's box to the group's end, with 12 px of page around it, in the picture's pixels.
    r = rows[name]
    k = 1.5
    x0 = (r["label"]["x"]) * k - 12
    y0 = r["group"]["y"] * k - 12
    x1 = (r["group"]["x"] + r["group"]["w"]) * k + 12
    y1 = (r["group"]["y"] + r["group"]["h"]) * k + 12
    return tuple(int(round(v)) for v in (x0, y0, x1, y1))


def window_row(path):
    # The window's row: the gallery's marker 2 box holds the label, the choices and the line; the crop is the box's top,
    # down to the line's bottom, read as the last row of ink above the next block's first (the legend), less the marker.
    img = Image.open(path).convert("RGB")
    px = img.load()
    W, H = img.size
    mag = lambda c: c[0] > c[1] + 60 and c[2] > c[1] + 30
    # The marker's top dashes: the second magenta row band from the top (the first is the window's marker 1).
    bands = []
    for y in range(H // 2):
        n = sum(1 for x in range(0, W, 2) if mag(px[x, y]))
        if n > 40:
            if not bands or y > bands[-1][1] + 1:
                bands.append([y, y])
            else:
                bands[-1][1] = y
    top = bands[1][1] + 2
    bottom = bands[2][0] - 2 if len(bands) > 2 else top + 140
    # The marker's left and right: the widest cluster of dashes on its top edge (the window's own marker crosses that row
    # only at its two sides).
    xs = [x for x in range(W) if mag(px[x, bands[1][0]])]
    clusters, start, prev = [], xs[0], xs[0]
    for x in xs[1:]:
        if x - prev > 20:
            clusters.append((start, prev)); start = x
        prev = x
    clusters.append((start, prev))
    left, right = max(clusters, key=lambda c: c[1] - c[0])
    left, right = left + 6, right - 6
    return img, (left, top, right, bottom)


SCALE = 2
for scheme, size in (("light", "1100x640"), ("light", "600x400"), ("dark", "1100x640")):
    v26 = Image.open(os.path.join(v26_dir, "v26-cage-%s-%s.png" % (scheme, size))).convert("RGB")
    crops = [("Concept v26", v26.crop(v26_row("v26-cage-%s-%s" % (scheme, size))))]
    for look in looks:
        path = os.path.join(cap_dir, "RebarX-clay-%s-row-%s-three-types-%s.png" % (scheme, look, size))
        img, box = window_row(path)
        side_by_side(v26, img, "Concept v26 (v26.html), Clay %s, %s at 150 %%" % (scheme, size.replace("x", " × ")),
                     "%s, %s, Clay %s, %s at 150 %%" % (caption, NAMES[look], scheme, size.replace("x", " × ")),
                     os.path.join(out_dir, "concept-cage-%s-%s-%s.png" % (scheme, size, look)))
        crops.append((NAMES[look], img.crop(box)))
    width = max(c.width for _, c in crops) * SCALE
    height = sum(c.height * SCALE + 44 for _, c in crops) + GAP * (len(crops) - 1)
    sheet = Image.new("RGB", (width, height), "#FFFFFF")
    draw = ImageDraw.Draw(sheet)
    y = 0
    for label, crop in crops:
        draw.text((4, y + 6), label, fill=INK, font=small)
        sheet.paste(crop.resize((crop.width * SCALE, crop.height * SCALE), Image.NEAREST), (0, y + 44))
        y += crop.height * SCALE + 44 + GAP
    out = os.path.join(out_dir, "concept-row-%s-%s.png" % (scheme, size))
    sheet.save(out)
    print(out, sheet.size)
