"""Writes RebarX's ribbon picture, Icons/btnRebarX/rebarx.png: the #1027 mark (shapes.rebarx), black, 512 px, stroke 2,
the size and style of the set's other Tabler-style PNGs. Run from the repository root:
python docs/modules/pages/2026-12-20-module-button-icons/make_ribbon_png.py
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from raster import render  # noqa: E402
from shapes import rebarx  # noqa: E402

render(rebarx(), 512, 2).save(os.path.join("Icons", "btnRebarX", "rebarx.png"), optimize=True)
