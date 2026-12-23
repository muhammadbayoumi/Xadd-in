"""Checks that each captured RebarX window drew its body: the share of pixels in the lower half of the window that differ
from that region's most common colour, and the count of distinct colours there. A blank body (#1420) is one flat colour."""
import json
import pathlib
import sys
from collections import Counter

from PIL import Image

folder = pathlib.Path(sys.argv[1])
cap = json.loads((folder / "capture.json").read_text(encoding="utf-8"))
bad = []
for s in cap["scenarios"]:
    img = Image.open(folder / s["file"]).convert("RGB")
    b = s["bounds"]
    # The capture is cropped to the window plus a margin; find the window by the bounds' size, centred.
    w, h = img.size
    ww, wh = b["width"], b["height"]
    left = max(0, (w - ww) // 2)
    top = max(0, (h - wh) // 2)
    # The lower half of the page area, right of the tree (a third of the width in).
    region = img.crop((left + ww // 3, top + wh // 2, left + ww - 20, top + wh - 40))
    px = list(region.getdata())
    common, n = Counter(px).most_common(1)[0]
    share = 1 - n / len(px)
    colours = len(set(px))
    flag = share < 0.01 or colours < 8
    if flag:
        bad.append(s["file"])
    print(f"{'BLANK? ' if flag else 'ok     '}{share:6.3f} {colours:5d}  {s['file']}")
print(f"\n{len(cap['scenarios'])} pictures, {len(bad)} possibly blank")
