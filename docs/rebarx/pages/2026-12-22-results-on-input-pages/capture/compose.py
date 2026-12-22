"""Composes the PR's before and after pictures: for each page and theme, one image with the working size (1100 x 640)
on top and the window's minimum (600 x 400) below, before on the left and after on the right.

python compose.py <before folder> <after folder> <out folder> <before label> <after label>
"""
import os
import sys

from PIL import Image, ImageDraw, ImageFont

before_dir, after_dir, out_dir, before_label, after_label = sys.argv[1:6]
os.makedirs(out_dir, exist_ok=True)
font = ImageFont.truetype("C:/Windows/Fonts/segoeui.ttf", 30)
GAP, HEAD = 24, 56

for page in ("pile-types", "cage"):
    for theme in ("light", "dark"):
        rows = []
        for size in ("1100x640", "600x400"):
            name = "RebarX-clay-%s-data-%s-%s.png" % (theme, page, size)
            rows.append((Image.open(os.path.join(before_dir, name)), Image.open(os.path.join(after_dir, name))))
        width = max(b.width + GAP + a.width for b, a in rows)
        height = HEAD + sum(max(b.height, a.height) + GAP for b, a in rows)
        sheet = Image.new("RGB", (width, height), "#FFFFFF")
        draw = ImageDraw.Draw(sheet)
        left_width = max(b.width for b, a in rows)
        draw.text((8, 10), "Before: " + before_label, fill="#1F1F1F", font=font)
        draw.text((left_width + GAP + 8, 10), "After: " + after_label, fill="#1F1F1F", font=font)
        y = HEAD
        for before, after in rows:
            sheet.paste(before, (0, y))
            sheet.paste(after, (left_width + GAP, y))
            y += max(before.height, after.height) + GAP
        out = os.path.join(out_dir, "%s-%s.webp" % (page, theme))
        sheet.save(out, "WEBP", quality=90, method=6)
        print(out, sheet.size, os.path.getsize(out))
