"""Pile types: the two new columns, measured on the light 1100 x 640 captures.

usage: python -I -X utf8 pt.py <capture folder>
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import m  # noqa: E402

F = "RebarX-clay-light-1132-pile-types-1100x640.png"
im, px = m.load(F)

# Column lines in a body row (GridLine), header separators, row lines.
print("body row y=290 runs (lines):", [r for r in m.runs_x(px, 290, 520, 1600) if r[1] - r[0] <= 2])
print("header y=240 runs (separators):", [r for r in m.runs_x(px, 240, 520, 1600) if r[1] - r[0] <= 1 and r[2] in ("#E5E5E5", "#A0A0A0", "#D9D8D5")])
print("x=1400 runs:", m.runs_y(px, 1400, 195, 470))

lines = [639, 687, 767, 823, 924, 1008, 1116, 1175, 1243, 1352, 1478, 1552]
names = ["Type", "x", "Diameter", "Cover", "Cage length", "Pile count", "Mass per pile", "Mass", "Checks",
         "Bottom cover", "CSL tube count", "Test pile"]
left = 590
cols = {}
for name, right in zip(names, lines):
    cols[name] = (left + 1, right)  # cell spans left+1 .. right (right border drawn by the cell)
    left = right
print("columns (first px, border px, width):", {k: (v[0], v[1], v[1] - v[0] + 1) for k, v in cols.items()})

rows = {"header": (208, 246), "P1": (248, 288), "P2": (290, 330), "P3": (332, 372), "P4": (374, 414), "new": (416, 456)}

BG = (0xFA, 0xF9, 0xF5)
for col in ["Bottom cover", "CSL tube count", "Test pile", "Pile count", "Cage length"]:
    x0, x1 = cols[col]
    for r, (y0, y1) in rows.items():
        res = m.ink(px, (x0, y0, x1 - 1, y1))
        if res is None:
            print(col, r, "blank; fill", m.hx(m.fill_of(px, (x0, y0, x1 - 1, y1))))
            continue
        (ix0, iy0, ix1, iy1), dark, fill = res
        print(col, r, "ink x %d-%d y %d-%d" % (ix0, ix1, iy0, iy1),
              "| from left line %d, to right line %d" % (ix0 - (x0 - 1), x1 - ix1),
              "| darkest", m.hx(dark[0]), "at", dark[1:], "| fill", m.hx(fill),
              "| exact #141413:", m.exact(px, (x0, y0, x1 - 1, y1), (0x14, 0x14, 0x13)),
              "#3D3D3A:", m.exact(px, (x0, y0, x1 - 1, y1), (0x3D, 0x3D, 0x3A)),
              "#73726C:", m.exact(px, (x0, y0, x1 - 1, y1), (0x73, 0x72, 0x6C)),
              "#000000:", m.exact(px, (x0, y0, x1 - 1, y1), (0, 0, 0)))
