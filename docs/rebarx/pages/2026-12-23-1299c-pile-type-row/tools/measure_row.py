"""Measures Cage's «Pile type» row in concept v26 and in the window's look A, both at 150 %, by the rule of #1644's
checklist (-7973478070): an ink edge is the first pixel at least half way from the fill to the darkest ink, lengths in
device px, ±1 px. The gallery's markers (magenta) are left out, and the label is looked for only right of a marker left
of it, with its dark rim: at 600 x 400 the gallery puts marker 1 just left of the label, and round 7's measure took its
rim, darker than the magenta test catches, into the label's ink there (85 px wide, cap 41).

python -I -X utf8 measure_row.py <v26 folder> <capture folder> [--json out.json]

v26: its row's boxes come from v26-cage-row.json (CSS px, the window's coordinates) times 1.5; the pixels are read from
v26-cage-light-<size>.png. The window: the gallery's look-A pictures of three types (RebarX-clay-light-row-a-three-
types-<size>.png), where the row is found by its colours: the group's edge (the edge token the capture's edges record
names, #8C8B89 in Clay light), the chosen choice's fill (foreground, #141413), and the label's ink to the group's left.
"""
import json
import os
import sys

from PIL import Image

v26_dir, cap_dir = sys.argv[1], sys.argv[2]
SIZES = ("1100x640", "600x400")
FILL_FG = (0x14, 0x14, 0x13)


def lum(c):
    return 0.2126 * c[0] + 0.7152 * c[1] + 0.0722 * c[2]


def magenta(c):
    return c[0] > c[1] + 60 and c[2] > c[1] + 30


def hexc(c):
    return "#%02X%02X%02X" % tuple(c[:3])


def ink_box(px, x0, x1, y0, y1, light=False):
    """The ink in a box: its edges by the half-way rule, the fill (the commonest colour) and the ink's extreme colour."""
    cols, pts = {}, []
    for y in range(y0, y1):
        for x in range(x0, x1):
            c = px[x, y][:3]
            if magenta(c):
                continue
            cols[c] = cols.get(c, 0) + 1
            pts.append((x, y, c))
    fill = max(cols, key=cols.get)
    pick = max if light else min
    extreme = pick(pts, key=lambda p: lum(p[2]))[2]
    thr = (lum(fill) + lum(extreme)) / 2
    hit = [(x, y) for x, y, c in pts if (lum(c) >= thr if light else lum(c) <= thr)]
    if not hit:
        return None
    return {"l": min(x for x, _ in hit), "r": max(x for x, _ in hit), "t": min(y for _, y in hit), "b": max(y for _, y in hit),
            "fill": hexc(fill), "ink": hexc(extreme), "thr": round(thr, 1), "hit": hit}


def first_glyph(box):
    """The first glyph's ink («P»): the columns from the leftmost ink up to the first ink-free column."""
    xs = sorted(set(x for x, _ in box["hit"]))
    end = xs[0]
    for x in xs[1:]:
        if x != end + 1:
            break
        end = x
    ys = [y for x, y in box["hit"] if x <= end]
    return {"l": xs[0], "r": end, "t": min(ys), "b": max(ys), "cap": max(ys) - min(ys) + 1}


def summary(name, label, group, segs, px):
    g = first_glyph(label)
    out = {
        "label ink": [label["l"], label["r"], label["t"], label["b"]],
        "label ink width": label["r"] - label["l"] + 1,
        "label cap (P)": g["cap"],
        "label ink colour": label["ink"],
        "label mid (cap) y": round((g["t"] + g["b"]) / 2, 1),
        "group box": group["box"],
        "group height": group["box"][3] - group["box"][1] + 1,
        "group width": group["box"][2] - group["box"][0] + 1,
        "group mid y": round((group["box"][1] + group["box"][3]) / 2, 1),
        "edge colour": group["edge"],
        "edge px at top middle": group["edge_px"],
        "corner run": group["corner"],
        "label ink end to group's left line": group["box"][0] - label["r"] - 1,
        "segments": segs,
    }
    return out


def v26_measure(size):
    rows = json.load(open(os.path.join(v26_dir, "v26-cage-row.json"), encoding="utf-8"))
    r = rows["v26-cage-light-" + size]
    img = Image.open(os.path.join(v26_dir, "v26-cage-light-%s.png" % size)).convert("RGB")
    px = img.load()
    k = 1.5
    S = lambda v: int(round(v * k))
    lb, gb = r["label"]["textBox"], r["group"]
    label = ink_box(px, S(lb["x"]) - 2, S(lb["x"] + lb["w"]) + 2, S(gb["y"]), S(gb["y"] + gb["h"]))
    gx0, gy0, gx1, gy1 = S(gb["x"]), S(gb["y"]), S(gb["x"] + gb["w"]) - 1, S(gb["y"] + gb["h"]) - 1
    # The edge: walk in from the box's outside at the top middle until the colour leaves the page's.
    mid = (gx0 + gx1) // 2
    page = px[mid, gy0 - 3]
    ys = [y for y in range(gy0 - 2, gy0 + 4) if px[mid, y] != page and lum(px[mid, y]) < lum(page)]
    edge = px[mid, ys[0]] if ys else None
    top = ys[0] if ys else gy0
    corner = next((x - gx0 for x in range(gx0, gx0 + 20) if px[x, top] == edge), None)
    segs = []
    for b in r["buttons"]:
        bx0, bx1 = S(b["x"]), S(b["x"] + b["w"])
        light = b["pressed"] == "true"
        ink = ink_box(px, bx0 + 1, bx1 - 1, gy0 + 10, gy1 - 9, light=light)
        segs.append({"text": b["text"], "box": [bx0, bx1 - 1], "width": bx1 - bx0, "fill": ink["fill"], "ink": ink["ink"],
                     "ink lr": [ink["l"], ink["r"]], "pad l": ink["l"] - bx0, "pad r": bx1 - 1 - ink["r"],
                     "ink tb": [ink["t"], ink["b"]], "cap": first_glyph(ink)["cap"]})
    group = {"box": [gx0, top, gx1, gy1], "edge": hexc(edge) if edge else None, "edge_px": len(ys), "corner": corner}
    return summary("v26", label, group, segs, px), r


def window_measure(size):
    img = Image.open(os.path.join(cap_dir, "RebarX-clay-light-row-a-three-types-%s.png" % size)).convert("RGB")
    px = img.load()
    W, H = img.size
    # The chosen fill: the topmost run of foreground at least 30 px long, in the top fifth of the picture.
    fill = None
    for y in range(40, H // 3):
        x = 0
        while x < W:
            if px[x, y] == FILL_FG:
                s = x
                while x < W and px[x, y] == FILL_FG:
                    x += 1
                if x - s >= 30:
                    fill = (y, s, x - 1)
                    break
            x += 1
        if fill:
            break
    fy, fx0, fx1 = fill
    fill_bottom = max(y for y in range(fy, fy + 80) if px[(fx0 + fx1) // 2, y] == FILL_FG)
    # The group's edge: the colour just outside the fill on its left, at the fill's middle height, where the corners
    # do not shorten the fill; the fill's extent is read on that row too.
    my = (fy + fill_bottom) // 2
    while px[fx0 - 1, my] == FILL_FG:
        fx0 -= 1
    while px[fx1 + 1, my] == FILL_FG:
        fx1 += 1
    page = px[fx0 - 40, my]
    x = fx0 - 1
    while px[x, my] == FILL_FG:
        x -= 1
    edge = px[x, my]
    # The group's box: every pixel of the edge colour around the fill's rows.
    xs, ys = [], []
    for y in range(fy - 12, fill_bottom + 12):
        for xx in range(fx0 - 12, min(W, fx0 + 400)):
            if px[xx, y] == edge:
                xs.append(xx); ys.append(y)
    gx0, gx1, gy0, gy1 = min(xs), max(xs), min(ys), max(ys)
    mid = (gx0 + gx1) // 2
    edge_rows = [y for y in range(gy0, gy0 + 6) if px[mid, y] == edge]
    corner = next((xx - gx0 for xx in range(gx0, gx0 + 20) if px[xx, gy0] == edge), None)
    lo = max(0, gx0 - 110)
    marked = [xx for xx in range(lo, gx0 - 4) for y in range(gy0, gy1 + 1) if magenta(px[xx, y][:3])]
    if marked:
        lo = max(marked) + 3
    label = ink_box(px, lo, gx0 - 4, gy0, gy1 + 1)
    # Segments: P1 is the fill's box; P2 and P3 share the rest, cut half way between their inks.
    segs = []
    p1 = ink_box(px, fx0, fx1 + 1, gy0 + 10, gy1 - 9, light=True)
    segs.append({"text": "P1", "box": [fx0, fx1], "width": fx1 - fx0 + 1, "fill": hexc(FILL_FG), "ink": p1["ink"],
                 "ink lr": [p1["l"], p1["r"]], "pad l": p1["l"] - fx0, "pad r": fx1 - p1["r"], "ink tb": [p1["t"], p1["b"]],
                 "cap": first_glyph(p1)["cap"]})
    inner = gx1 - len(edge_rows)
    rest = ink_box(px, fx1 + 1, inner - 3, gy0 + 10, gy1 - 9)
    # Split the rest's ink into two glyph groups by the widest ink-free gap.
    cols = sorted(set(x for x, _ in rest["hit"]))
    gaps = [(b - a, a, b) for a, b in zip(cols, cols[1:]) if b - a > 1]
    _, a, b = max(gaps)
    cut = (a + b) // 2
    for text, lo, hi in (("P2", fx1 + 1, cut), ("P3", cut + 1, inner)):
        ink = ink_box(px, lo, min(hi + 1, inner - 3), gy0 + 10, gy1 - 9)
        segs.append({"text": text, "box": [lo, hi], "width": hi - lo + 1, "fill": ink["fill"], "ink": ink["ink"],
                     "ink lr": [ink["l"], ink["r"]], "pad l": ink["l"] - lo, "pad r": hi - ink["r"], "ink tb": [ink["t"], ink["b"]],
                     "cap": first_glyph(ink)["cap"]})
    group = {"box": [gx0, gy0, gx1, gy1], "edge": hexc(edge), "edge_px": len(edge_rows), "corner": corner}
    return summary("window", label, group, segs, px)


res = {}
for size in SIZES:
    v, raw = v26_measure(size)
    w = window_measure(size)
    res[size] = {"v26": v, "window": w, "v26 css": {k: raw[k] for k in ("label", "group", "buttons", "row", "winStyle", "title", "next", "cardSubs")}}
    print("==", size)
    for key in v:
        if key == "segments":
            for a, b in zip(v[key], w[key]):
                print("  seg %s  v26 w %s pad %s/%s cap %s fill %s ink %s | window w %s pad %s/%s cap %s fill %s ink %s" % (
                    a["text"], a["width"], a["pad l"], a["pad r"], a["cap"], a["fill"], a["ink"],
                    b["width"], b["pad l"], b["pad r"], b["cap"], b["fill"], b["ink"]))
        else:
            print("  %-36s v26 %-28s window %s" % (key, v[key], w[key]))
if "--json" in sys.argv:
    with open(sys.argv[sys.argv.index("--json") + 1], "w", encoding="utf-8", newline="\n") as f:
        json.dump(res, f, indent=1, ensure_ascii=False)
