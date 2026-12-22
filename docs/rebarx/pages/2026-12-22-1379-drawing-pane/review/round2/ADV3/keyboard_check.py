# E-M3: in o1a-keyboard, where does the focused section end, where does the window end, and is any caption ink
# inside the window below the focused canvas? Window bounds from capture.json: PNG margin 49 px left, 40 px top.
import json, sys
from PIL import Image
base = sys.argv[1]  # the final4 folder
cap = json.load(open(base + '/capture.json', encoding='utf-8'))
for sc in cap['scenarios']:
    if sc['state'] != 'clay-light-o1a-keyboard': continue
    im = Image.open(base + '/' + sc['file']).convert('RGB')
    W, H = im.size
    win_w, win_h = sc['bounds']['width'], sc['bounds']['height']
    left = (W - win_w) // 2; top = 40
    bottom = top + win_h - 1
    print(sc['size'], 'png', im.size, 'window x', left, '..', left + win_w - 1, 'y', top, '..', bottom)
    # find the focus frame colour (89,88,86) rows in the pane's right half
    rows = {}
    for y in range(top, min(H, bottom + 60)):
        for x in range(left + win_w // 2, left + win_w - 30):
            if im.getpixel((x, y)) == (89, 88, 86):
                rows.setdefault(y, 0); rows[y] += 1
    fr = sorted(y for y, n in rows.items() if n > 100)
    print('  rows with a long (89,88,86) run (the focus frame\'s horizontal edges):', fr)
    # any dark text ink (lum < 0.2) inside the window between the frame's last row and the window's bottom?
    if fr:
        y0 = fr[-1] + 1
        ink = 0
        for y in range(y0, bottom + 1):
            for x in range(left + win_w // 2, left + win_w - 30):
                c = im.getpixel((x, y))
                if sum(c) < 300: ink += 1
        print('  dark pixels between the frame\'s last row', y0, 'and the window bottom', bottom, ':', ink)
