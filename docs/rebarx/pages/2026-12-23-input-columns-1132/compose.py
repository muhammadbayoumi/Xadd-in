"""Composes this folder's two pictures from the gallery's captures: python compose.py <main's shots> <release's> <Developer's>."""
import os
import sys

from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
MAIN, RELEASE, DEVELOPER = sys.argv[1:4]
FONT = ImageFont.truetype("segoeuib.ttf", 22)


def crop(folder, state, top, bottom):
    return Image.open(os.path.join(folder, "RebarX-clay-light-%s.png" % state)).convert("RGB").crop((468, top, 1412, bottom))


def sheet(name, rows):
    """rows: lists of (words, picture), one list per row, each row's pictures side by side."""
    width = max(sum(p.width + 24 for _, p in row) for row in rows) + 24
    height = sum(max(p.height for _, p in row) + 64 for row in rows) + 16
    out = Image.new("RGB", (width, height), "white")
    draw, y = ImageDraw.Draw(out), 16
    for row in rows:
        x = 24
        for words, picture in row:
            draw.text((x, y), words, fill="black", font=FONT)
            out.paste(picture, (x, y + 36))
            draw.rectangle((x - 1, y + 35, x + picture.width, y + 36 + picture.height), outline="#999999")
            x += picture.width + 24
        y += max(p.height for _, p in row) + 64
    out.save(os.path.join(HERE, name), optimize=True)


GRADES = (118, 330)
sheet("grades-before-after.png", [
    [("Before: a new project's laps", crop(MAIN, "settings-new-project", 475, 605)),
     ("After: the ring's Source follows the new B500B", crop(RELEASE, "settings-new-project", 475, 605))],
    [("Before: the end of Design and code", crop(MAIN, "settings-grades", *GRADES)),
     ("After, in a release: the two grades", crop(RELEASE, "settings-grades", *GRADES))],
])
sheet("developer-build.png", [
    [("Developer build: Design and code", crop(DEVELOPER, "settings-grades", 118, 560)),
     ("Developer build: Detailing's end and Drawing sheet", crop(DEVELOPER, "settings-end", 118, 780))],
    [("Developer build: Pile types", crop(DEVELOPER, "pile-types", 160, 360)),
     ("Developer build: Piles", crop(DEVELOPER, "piles", 115, 375))],
])
