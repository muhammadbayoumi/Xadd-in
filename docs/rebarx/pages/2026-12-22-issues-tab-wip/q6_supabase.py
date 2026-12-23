"""Q6 side by side: Supabase's Advisor bars as its shimmer draws them, beside A and B (round 6, review A should 3;
round 7, review A should 2: the corners and the band's pace).

    python -I q6_supabase.py <capture e> <out.png>

- **Supabase:** `GenericSkeletonLoader`, three `ShimmeringLoader` bars (`ShimmeringLoader/index.tsx@86c813ec:16`, `:32-38`).
  Each is `shimmering-loader rounded-sm py-3`, and its fill is a gradient on a 1,000 px tile
  (`ShimmeringLoader/index.css@86c813ec:2-31`): border-default at 4 %, background-surface-200 at 25 %, border-default at
  36 %. Each 2 s round moves the tile from -1,000 px to 1,000 px, two tiles, so a lighter band crosses each point of a bar
  once a second. At the pin, border-default is --border and background-surface-200 is --muted
  (`packages/ui/build/css/source/compat.css@86c813ec:30`, `:42`). So the frame is drawn in Clay light's own border and
  muted (OxygenTokens.g.cs: border 0x261F1E1D, muted 0x0D1F1E1D, over background 0xFFFAF9F5): Supabase's bars are the
  border colour, 1.35:1 on the background, and the band lightens them to muted, A's own bars' colour, 1.10:1. Its corners
  are rounded-sm, 4 px: the pin builds with Tailwind ^4.2.4 (`packages/config/package.json@86c813ec:15`), whose
  --radius-sm is 0.25rem (`packages/tailwindcss/theme.css@v4.2.4:398`); A's are 6 px. It is one frame, 1 s into the 2 s:
  the tile's position is 0.
- **A:** the same part of the checking capture, whose bars round 7's mock-up holds at full colour.
- **B:** the same part of the q6b capture: Windows' progress bar in its marquee style.

The bars' places are read from A's capture: Supabase's geometry is A's (16 px in, 24 px tall, 8 px apart, full, 3/4
and 1/2 wide), so only the corners and the fill differ.
"""
import json
import pathlib
import sys

from PIL import Image, ImageDraw, ImageFont

SCALE = 1.5


def over(back, argb):
    a = ((argb >> 24) & 0xFF) / 255.0
    rgb = ((argb >> 16) & 0xFF, (argb >> 8) & 0xFF, argb & 0xFF)
    return tuple(int(round(a * f + (1 - a) * k)) for f, k in zip(rgb, back))


BACK = (0xFA, 0xF9, 0xF5)
BORDER = over(BACK, 0x261F1E1D)   # #D9D8D5
MUTED = over(BACK, 0x0D1F1E1D)    # #EFEEEA: A's bars, as the capture shows them


def shot(folder, state):
    meta = json.loads((folder / 'capture.json').read_text(encoding='utf-8'))
    for e in meta['scenarios']:
        if e['state'] == 'clay-light-issues-' + state and e['size'] == '1100x640':
            assert e['result'] == 'captured' and e['settled'], e['file']
            assert abs(e['windowDpi'] / 96.0 - SCALE) < 0.01, e['file']
            return Image.open(folder / e['file']).convert('RGB')
    raise SystemExit('no shot of ' + state)


def bars_of(img):
    """The three bars' boxes in device px: runs of rows whose pane part holds MUTED, grouped."""
    w, h = img.size
    px = img.load()
    rows = []
    for y in range(int(h * 0.2), int(h * 0.6)):
        xs = [x for x in range(int(w * 0.6), w - 4) if px[x, y] == MUTED]
        if len(xs) > 60:
            rows.append((y, min(xs), max(xs)))
    boxes, start = [], None
    for i, (y, x0, x1) in enumerate(rows):
        if start is None:
            start = (y, x0, x1)
        last = rows[i + 1][0] if i + 1 < len(rows) else None
        if last != y + 1:
            ys = [r for r in rows if start[0] <= r[0] <= y]
            boxes.append((min(r[1] for r in ys), start[0], max(r[2] for r in ys), y))
            start = None
    assert len(boxes) == 3, 'not three bars: %r' % boxes
    return boxes


def shimmer(css_x):
    u = (css_x % 1000) / 1000.0

    def mix(a, b, f):
        return tuple(int(round(p + (q - p) * f)) for p, q in zip(a, b))
    if u <= 0.04 or u >= 0.36:
        return BORDER
    if u <= 0.25:
        return mix(BORDER, MUTED, (u - 0.04) / 0.21)
    return mix(MUTED, BORDER, (u - 0.25) / 0.11)


def main():
    folder, out = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2])
    a, b = shot(folder, 'checking'), shot(folder, 'q6b')
    boxes = bars_of(a)
    # The gallery's marker around the table runs down the pane's left edge (x 1222-1224 device px): the crop starts past it,
    # 21 device px left of the bars, not 24.
    left = boxes[0][0] - int(16 * SCALE) + 3
    right = boxes[0][2] + int(16 * SCALE) + 1
    top, bottom = boxes[0][1] - int(16 * SCALE), boxes[2][3] + int(24 * SCALE)
    region = (left, top, right, bottom)
    s = a.crop(region)
    draw = ImageDraw.Draw(s)
    for x0, y0, x1, y1 in boxes:
        box = (x0 - left, y0 - top, x1 - left, y1 - top)
        draw.rectangle(box, fill=BACK)
        bar = Image.new('RGB', (box[2] - box[0] + 1, box[3] - box[1] + 1))
        bp = bar.load()
        for x in range(bar.size[0]):
            c = shimmer(x / SCALE)
            for y in range(bar.size[1]):
                bp[x, y] = c
        mask = Image.new('L', bar.size, 0)
        ImageDraw.Draw(mask).rounded_rectangle((0, 0, bar.size[0] - 1, bar.size[1] - 1), radius=int(4 * SCALE), fill=255)
        s.paste(bar, box[:2], mask)
    panels = [(["Supabase's Advisor bars: one frame of their shimmer,", "1 s into its 2 s, in Clay light's border and muted"], s),
              (["A: the pages' skeleton look, its pulse held at full", "colour for the picture (checking)"], a.crop(region)),
              (["B: Windows' progress bar, marquee style (q6b)", ""], b.crop(region))]
    font = ImageFont.truetype('segoeui.ttf', 18)
    pad, label = 12, 54
    pw, ph = s.size
    sheet = Image.new('RGB', (pad + len(panels) * (pw + pad), pad + label + ph + pad), (222, 222, 222))
    d = ImageDraw.Draw(sheet)
    for i, (words, img) in enumerate(panels):
        x = pad + i * (pw + pad)
        for j, line in enumerate(words):
            d.text((x, pad + j * 24), line, fill=(20, 20, 20), font=font)
        sheet.paste(img, (x, pad + label))
    sheet.save(out)
    print('bars at', boxes, '; border', '#%02x%02x%02x' % BORDER, 'muted', '#%02x%02x%02x' % MUTED)
    print('wrote %s, %d x %d' % (out, sheet.size[0], sheet.size[1]))


main()
