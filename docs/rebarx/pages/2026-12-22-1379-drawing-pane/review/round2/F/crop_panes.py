"""Reviewer F, #1379 round 2: the side pane cropped from each named state, both sizes side by side, one PNG per state.

Usage: python -I crop_panes.py <final4 folder> <out folder> <state> [<state> ...]
The 1100x640 capture's pane starts right of x=1100 and the 600x400 one's right of x=640 (window at 150 %).
"""
import os
import sys
from PIL import Image

src, out = sys.argv[1], sys.argv[2]
os.makedirs(out, exist_ok=True)
for state in sys.argv[3:]:
    big = Image.open(os.path.join(src, f"RebarX-{state}-1100x640.png")).convert("RGB")
    small = Image.open(os.path.join(src, f"RebarX-{state}-600x400.png")).convert("RGB")
    a = big.crop((1080, 60, big.size[0], big.size[1]))
    b = small.crop((600, 60, small.size[0], small.size[1]))
    sheet = Image.new("RGB", (a.size[0] + b.size[0] + 20, max(a.size[1], b.size[1])), "white")
    sheet.paste(a, (0, 0))
    sheet.paste(b, (a.size[0] + 20, 0))
    sheet.save(os.path.join(out, f"pane-{state}.png"))
    print(state, big.size, small.size, "->", sheet.size)
