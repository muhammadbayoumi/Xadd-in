# Reviewer C (#1379 stage 5): does the canvas's failure message fit an O1 A section cell?
# DrawingCanvas.Say (DrawingCanvas.cs:872-903): Segoe UI at MessageDip 14, wrapped in (cell - 2 x 8 DIP),
# 8 DIP between message and link, the block centred: top = (h - text - gap - link) / 2.
# Cells from the gallery's log: 127 px (85 DIP) at 1100 x 640, 99-107 px (66-71 DIP) at 600 x 400, 144 DPI.
# Pillow's widths are a lower bound: GDI+ MeasureString with a default StringFormat adds padding, so it wraps sooner.
from PIL import ImageFont

SCALE = 1.5
font = ImageFont.truetype("C:/Windows/Fonts/segoeui.ttf", round(14 * SCALE))
asc, desc = font.getmetrics()
line = asc + desc


def wrap(text, width):
    lines, cur = [], ""
    for word in text.split(" "):
        trial = (cur + " " + word).strip()
        if font.getlength(trial) <= width:
            cur = trial
            continue
        if cur:
            lines.append(cur)
        while font.getlength(word) > width:
            i = len(word)
            while i > 1 and font.getlength(word[:i]) > width:
                i -= 1
            lines.append(word[:i])
            word = word[i:]
        cur = word
    if cur:
        lines.append(cur)
    return lines


for text in ("Couldn't show this drawing.", "Open the Log Viewer"):
    print(repr(text), "%.0f px = %.1f DIP" % (font.getlength(text), font.getlength(text) / SCALE))
for dip in (85, 71, 66):
    cell = dip * SCALE
    width = cell - 2 * 8 * SCALE
    msg = wrap("Couldn't show this drawing.", width)
    link = wrap("Open the Log Viewer", width)
    block = len(msg) * line + 8 * SCALE + len(link) * line
    print("cell %d DIP (%.0f px): message %s, link %s, block %.0f px, top %.0f px"
          % (dip, cell, msg, link, block, (cell - block) / 2))
