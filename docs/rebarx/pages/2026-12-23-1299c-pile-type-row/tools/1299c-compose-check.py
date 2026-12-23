"""Composed check sheets for 1299c's captures: one per state, the looks side by side, the two Clay themes stacked.

    python compose_check.py <capture folder> <out folder>

For 1100x640 the row's band is cropped at full resolution (y from the title bar's foot to under the row), so the ring,
the glyph and the tooltip can be read; for 600x400 the whole window is kept, at half size."""
import pathlib
import sys

from PIL import Image, ImageDraw

cap, out = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2])
out.mkdir(parents=True, exist_ok=True)
LOOKS = "abc"
THEMES = ["clay-light", "clay-dark"]


def label(img, text):
    d = ImageDraw.Draw(img)
    d.rectangle((0, 0, 8 * len(text) + 10, 16), fill=(255, 255, 210))
    d.text((4, 2), text, fill=(0, 0, 0))


def sheet(state, looks, themes, size, crop, scale, name):
    cells = []
    for t in themes:
        row = []
        for look in looks:
            suffix = "" if size is None else "-" + size
            f = cap / f"RebarX-{t}-row-{look}-{state}{suffix}.png"
            if not f.exists():
                row.append(None)
                continue
            im = Image.open(f).convert("RGB")
            if crop:
                im = im.crop(crop)
            if scale != 1:
                im = im.resize((int(im.width * scale), int(im.height * scale)), Image.LANCZOS)
            label(im, f"{t} {look.upper()} {state} {size or ''}")
            row.append(im)
        cells.append(row)
    w = max(c.width for r in cells for c in r if c)
    h = max(c.height for r in cells for c in r if c)
    s = Image.new("RGB", (len(looks) * (w + 8), len(themes) * (h + 8)), (120, 120, 120))
    for i, r in enumerate(cells):
        for j, c in enumerate(r):
            if c:
                s.paste(c, (j * (w + 8), i * (h + 8)))
    s.save(out / name)
    print(name, s.size)


# The row band of a 1100x640 picture: the window sits at x 48..1704, y 40..1047; the row from y 105.
ROW = (520, 100, 1710, 215)
for state in ["three-types", "twelve-types", "error", "focused"]:
    sheet(state, LOOKS, THEMES, "1100x640", (520, 100, 1710, 330 if state == "twelve-types" else 215), 1, f"row-{state}.png")
sheet("long-mark", LOOKS, THEMES, "1100x640", (520, 100, 1710, 300), 1, "row-long-mark.png")
for state in ["three-types", "twelve-types", "error", "focused", "long-mark"]:
    sheet(state, LOOKS, THEMES, "600x400", None, 0.5, f"small-{state}.png")
for state in ["one-type", "types-not-read", "kept-after-recognize-again"]:
    sheet(state, "a", THEMES, "1100x640", (520, 100, 1710, 330), 1, f"row-{state}.png")
    sheet(state, "a", THEMES, "600x400", None, 0.5, f"small-{state}.png")
sheet("three-types", LOOKS, ["mint-light", "mint-dark"], "1100x640", ROW, 1, "row-mint.png")
sheet("three-types", "ac", ["contrast"], "1100x640", ROW, 1, "row-contrast.png")
sheet("parts", LOOKS, ["clay-light"], None, (500, 80, 1710, 215), 1, "row-parts.png")
