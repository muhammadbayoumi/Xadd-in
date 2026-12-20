"""Writes RebarX's ribbon picture, Icons/btnRebarX/rebarx.png: the #1027 mark, black, 512 px, stroke 2, the size and
style of the set's other Tabler-style PNGs. The paths are read from the window's own copy of the mark,
platform/mbi.platform/Window/LucideIcons.cs ("rebarx"), so the ribbon and the window keep one source. Run from the
repository root: python docs/modules/pages/2026-12-20-module-button-icons/make_ribbon_png.py
"""
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from raster import render  # noqa: E402
from shapes import quad  # noqa: E402

LUCIDE = os.path.join("platform", "mbi.platform", "Window", "LucideIcons.cs")


def lucide_paths(name):
    src = open(LUCIDE, encoding="utf-8").read()
    m = re.search(r'\{\s*"' + re.escape(name) + r'",\s*new\[\]\s*\{([^}]*)\}', src)
    if not m:
        raise SystemExit(f"{name} not found in {LUCIDE}")
    items = re.findall(r'"path ([^"]*)"', m.group(1))
    if len(items) != len(re.findall(r'"[^"]*"', m.group(1))):
        raise SystemExit(f"{name}: only path elements are read here")
    return items


def parse(d):
    """The commands the mark uses: M, H, V, h, v, Q, Z (absolute Q only). Anything else stops the script."""
    toks = re.findall(r"[A-Za-z]|-?\d*\.?\d+", d)
    i, cur, pts, closed = 0, (0.0, 0.0), [], False

    def num():
        nonlocal i
        i += 1
        return float(toks[i - 1])

    while i < len(toks):
        c = toks[i]
        i += 1
        if c == "M":
            cur = (num(), num()); pts.append(cur)
        elif c == "H":
            cur = (num(), cur[1]); pts.append(cur)
        elif c == "V":
            cur = (cur[0], num()); pts.append(cur)
        elif c == "h":
            cur = (cur[0] + num(), cur[1]); pts.append(cur)
        elif c == "v":
            cur = (cur[0], cur[1] + num()); pts.append(cur)
        elif c == "Q":
            ctrl = (num(), num()); end = (num(), num())
            pts += quad(cur, ctrl, end); cur = end
        elif c in "Zz":
            closed = True
        else:
            raise SystemExit(f"unsupported path command {c!r} in {d!r}")
    return pts, closed


if __name__ == "__main__":
    shape = [parse(d) for d in lucide_paths("rebarx")]
    render(shape, 512, 2).save(os.path.join("Icons", "btnRebarX", "rebarx.png"), optimize=True)
