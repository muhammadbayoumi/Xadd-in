"""Measures each grid in a gallery capture of #1665 (Clay light, 150 %): its column rules, and in each column the ink
edges of the header and of every body cell, by the rule of #1644's checklist (-7973478070): an edge is the first pixel at
least half way from the cell's fill to its darkest ink. The gallery's markers (magenta) are left out. It reads the
capture's PNG as `capture.ps1` writes it, not the composed WebP in `../shots`, whose colours are not exact.
Usage: python -I -X utf8 measure.py <capture.png> [--json out.json]

Output, per grid and column: the rules' x; the header's and the cells' ink from left to right; dR and dL, the header's
right and left ink edges minus the cells' outermost; and each edge's inset from its rule. All in device px."""
import sys, json
from PIL import Image

GRID = (0xD9, 0xD8, 0xD5)   # body rules, light (sampled)
EDGE = (0xA0, 0xA0, 0xA0)   # the themed header's top and bottom edges, light (sampled)


def lum(c):
    return 0.2126 * c[0] + 0.7152 * c[1] + 0.0722 * c[2]


def magenta(c):
    return c[0] > c[1] + 60 and c[2] > c[1] + 30


def runs_at(px, W, y, colour):
    out, start = [], None
    for x in range(W + 1):
        hit = x < W and px[x, y] == colour
        if hit and start is None:
            start = x
        elif not hit and start is not None:
            out.append((start, x - 1)); start = None
    return out


def ink(px, xs, ys):
    cols = {}
    pts = []
    for y in ys:
        for x in xs:
            c = px[x, y]
            if magenta(c):
                continue
            cols[c] = cols.get(c, 0) + 1
            pts.append((x, y, c))
    if not pts:
        return None
    fill = max(cols, key=cols.get)
    dark = min(pts, key=lambda p: lum(p[2]))[2]
    if lum(fill) - lum(dark) < 60:
        return None
    thr = (lum(fill) + lum(dark)) / 2
    hit = [(x, y) for x, y, c in pts if lum(c) <= thr]
    return {"l": min(x for x, _ in hit), "r": max(x for x, _ in hit),
            "t": min(y for _, y in hit), "b": max(y for _, y in hit), "fill": "#%02X%02X%02X" % fill}


def grids(path):
    img = Image.open(path).convert("RGB"); px = img.load(); W, H = img.size
    edge_rows = []
    for y in range(H):
        long = [r for r in runs_at(px, W, y, EDGE) if r[1] - r[0] >= 150]
        if long:
            edge_rows.append((y, max(long, key=lambda r: r[1] - r[0])))
    found = []
    i = 0
    while i + 1 < len(edge_rows):
        (yt, rt), (yb, rb) = edge_rows[i], edge_rows[i + 1]
        if 30 <= yb - yt <= 60:
            found.append((yt, yb, rb)); i += 2
        else:
            i += 1
    out = []
    for yt, yb, (x0, x1) in found:
        rules = []
        y = yb + 1
        while y < H:
            long = [r for r in runs_at(px, W, y, GRID) if r[0] <= x0 + 80 and r[1] - r[0] >= (x1 - x0) * 0.5]
            if long:
                rules.append(y)
            if y - (rules[-1] if rules else yb) > 50:
                break
            y += 1
        bounds = [yb] + rules
        rows = [(a + 1, b - 1) for a, b in zip(bounds, bounds[1:]) if b - a > 20]
        interiors = [yy for a, b in rows for yy in range(a + 2, b - 1)]
        vrules = [x for x in range(x0, x1 + 1) if interiors and all(px[x, yy] in (GRID, EDGE) for yy in interiors)]
        cols = []
        for a, b in zip(vrules, vrules[1:]):
            if b - a < 6:
                continue
            xs = range(a + 1, b)
            head = ink(px, xs, range(yt + 1, yb))
            cells = [ink(px, xs, range(r0, r1 + 1)) for r0, r1 in rows]
            cols.append({"rule_l": a, "rule_r": b, "head": head, "cells": cells})
        out.append({"header_y": [yt, yb], "x": [x0, x1], "rows": rows, "cols": cols})
    return out


if __name__ == "__main__":
    res = grids(sys.argv[1])
    if "--json" in sys.argv:
        json.dump(res, open(sys.argv[sys.argv.index("--json") + 1], "w"), indent=1)
    for g in res:
        print(f"grid header y {g['header_y']} x {g['x']} rows {len(g['rows'])}")
        for i, c in enumerate(g["cols"]):
            h = c["head"]
            cl = [k for k in c["cells"] if k]
            cr = max((k["r"] for k in cl), default=None)
            cll = min((k["l"] for k in cl), default=None)
            hs = f"head {h['l']}-{h['r']}" if h else "head -"
            cs = f"cells {cll}-{cr}" if cl else "cells -"
            dr = (h["r"] - cr) if h and cl else None
            dl = (h["l"] - cll) if h and cl else None
            print(f"  col {i} [{c['rule_l']}..{c['rule_r']}] w {c['rule_r'] - c['rule_l']}  {hs}  {cs}  "
                  f"dR {dr}  dL {dl}  insetR(head) {c['rule_r'] - h['r'] if h else None}  insetR(cell) {c['rule_r'] - cr if cl else None}  "
                  f"insetL(head) {h['l'] - c['rule_l'] if h else None}  insetL(cell) {cll - c['rule_l'] if cl else None}")
