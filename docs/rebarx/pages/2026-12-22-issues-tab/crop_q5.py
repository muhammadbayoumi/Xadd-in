"""Q5's focused row at the capture's own pixels (100 %), A beside B (round 5, A optional 1).

Round 7 (round 6, A optional 1): both captures draw the window's marker alone, so no marker lies on the pane's edge
where the dotted rectangle's left side is; and both halves show the same finding, Z-02, as the current row.

    python -I crop_q5.py <capture folder> <out.png> <the capture's MBI_MOCK_LOG>

It finds B's dotted focus rectangle in native-focused (the grid draws it on the current cell): the longest run of pixels
that alternate between two colours along a row, inside the list. It prints the rectangle's width in device and logical px
(the capture runs at 150 %), and crops the same region from A's focused row (keys, where the list holds the focus) and
B's, one above the other, with a label each.
"""
import json
import pathlib
import sys

from PIL import Image, ImageDraw, ImageFont

SCALE = 1.5   # the gallery's 150 % (capture.json gives it per shot; checked below)


def shot(folder, state, size='1100x640'):
    meta = json.loads((folder / 'capture.json').read_text(encoding='utf-8'))
    for entry in meta['scenarios']:
        if entry['state'] == 'clay-light-issues-' + state and entry['size'] == size:
            assert entry['result'] == 'captured' and entry['settled'], entry['file'] + ' not settled'
            return Image.open(folder / entry['file']).convert('RGB'), entry
    raise SystemExit('no shot of ' + state)


def dotted_runs(img, box):
    """The longest horizontal run of strictly alternating two colours inside box: (y, x0, x1)."""
    px = img.load()
    best = (0, 0, 0, 0)
    for y in range(box[1], box[3]):
        x = box[0]
        while x < box[2] - 2:
            a, b = px[x, y], px[x + 1, y]
            if a == b:
                x += 1
                continue
            end = x + 1
            while end + 1 < box[2] and px[end + 1, y] == (a if (end + 1 - x) % 2 == 0 else b):
                end += 1
            if end - x > best[0]:
                best = (end - x, y, x, end)
            x = end
    return best


def draw_width(font, text):
    return font.getbbox(text)[2]


def main():
    folder, out = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2])
    b, b_meta = shot(folder, 'native-focused')
    a, a_meta = shot(folder, 'keys')
    w, h = b.size
    global SCALE
    SCALE = b_meta['windowDpi'] / 96.0
    assert abs(SCALE - 1.5) < 0.01 and a_meta['windowDpi'] == b_meta['windowDpi'], 'the captures are not both at 150 per cent'
    # The side pane is the right part of the window; search it below the pane's header.
    length, y, x0, x1 = dotted_runs(b, (int(w * 0.55), int(h * 0.15), w - 2, h - int(h * 0.1)))
    assert length >= 20, 'no dotted rectangle found in native-focused'
    print('B\'s dotted rectangle: a run of %d device px at y=%d, x=%d to %d: %.1f logical px' % (length + 1, y, x0, x1, (length + 1) / SCALE))
    # A's ring: the first two dark horizontal runs of 300 device px or more inside the list, its top and bottom edges.
    px = a.load()
    edges = []
    for yy in range(int(h * 0.15), h - int(h * 0.1)):
        run = best = 0
        for xx in range(x0, w - 30):
            r, g, bl = px[xx, yy]
            run = run + 1 if (r * 299 + g * 587 + bl * 114) / 1000 < 110 else 0
            best = max(best, run)
        if best >= 300 and (not edges or yy - edges[-1] > 4):
            edges.append(yy)
        if len(edges) == 2:
            break
    assert len(edges) == 2, 'no ring found in keys: %r' % edges
    right = w - 92
    # B's rectangle: its left side is the dotted column at x0, and its ends are the rectangle's top and bottom. Its top edge
    # lies on the row's top line, so only the bottom edge reads as a dotted row (round 7: the crop once started at that
    # bottom edge, and showed the next row).
    bpx = b.load()
    def dotted_at(yy):
        return bpx[x0, yy] != bpx[x0, yy - 1] and bpx[x0, yy] != bpx[x0, yy + 1]
    top = bottom = y
    while dotted_at(top - 1):
        top -= 1
    while dotted_at(bottom + 1):
        bottom += 1
    assert bottom - top > 20, 'no dotted side at x=%d' % x0
    print("B's dotted rectangle: its left side from y=%d to %d" % (top, bottom))
    a_box = (x0 - 3, edges[0] - 6, right, edges[1] + 8)
    b_box = (x0 - 3, top - 6, right, bottom + 8)
    rect = (length + 1) / SCALE
    # The rows' width is the grid's, as the list measures its rows at it: the log's first measuring at 1100 x 640.
    import re
    row = int(re.search(r'rows measured at (\d+) px', pathlib.Path(sys.argv[3]).read_text(encoding='utf-8')).group(1)) / SCALE
    print("A's ring: edges at y=%d and %d" % tuple(edges))
    crops = [(["A: the window's ring on the current row", "(keys: Z-02 is current)"], a.crop(a_box)),
             (["B: the grid's dotted rectangle on the current cell, the sign's:",
               "%.1f of the row's %d px (native-focused: Z-02 is current)" % (rect, round(row))], b.crop(b_box))]
    # The marker once stood on the pane's edge and cut the run short (63 device px): the rectangle is the sign's cell, 44 px.
    assert 43 <= rect <= 45, 'the dotted rectangle measures %.1f px, not the sign cell\'s 44' % rect
    font = ImageFont.truetype('segoeui.ttf', 18)
    pad, label = 12, 54
    cw = max([c[1].size[0] for c in crops] + [int(draw_width(font, line)) for c in crops for line in c[0]])
    total = pad + sum(label + c[1].size[1] + pad for c in crops)
    sheet = Image.new('RGB', (cw + 2 * pad, total), (222, 222, 222))
    draw = ImageDraw.Draw(sheet)
    top_y = pad
    for words, crop in crops:
        for i, line in enumerate(words):
            draw.text((pad, top_y + i * 24), line, fill=(20, 20, 20), font=font)
        sheet.paste(crop, (pad, top_y + label))
        top_y += label + crop.size[1] + pad
    sheet.save(out)
    print('wrote %s, %d x %d, at the capture\'s own pixels' % (out, sheet.size[0], sheet.size[1]))


main()
