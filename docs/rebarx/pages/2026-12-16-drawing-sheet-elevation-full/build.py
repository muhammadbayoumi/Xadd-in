"""The drawing sheet's elevation, developed in full on the owner's NTS picture (RebarX, study #610, step 2).

    python -I build.py [<repo> [index.html]]

Step 1 (#610) settled the picture: the elevation is not to scale, as the window draws it, the cage 4 x D tall in the
elevation block's 524 mm of drawing room, labelled NTS, with all twelve details. This page puts the five things left
open to the owner, each as options drawn at A1 paper size from tools/rebarx/pile_model.py:

    Q1 text heights, Q2 where the call-outs stand, Q3 the dimension style and the chain's side, Q4 the level markers,
    Q5 how bar marks show.

Every option is the same elevation, drawn by `elevation(style)`, with one setting of the recommended style changed, so
the options differ only in what the question asks. The step-1 builder is the base: it is imported (its `draw_pile`,
`geometry`, `sections`, `piece_marks` and the example's numbers), with its own page written to a scratch file so that
its checks run and its page in the repository is never touched. Every number is put through `S`, as there; `check`
reads the finished page back and stops the build when a number differs from its value or stands with nothing tying it
to the model.

Paper widths of text are estimated at 0.62 of the text height per character (`ADV`), to place the pile in its block;
the page's layout check then measures the real boxes in the browser and reports any label that overlaps another or
runs past its drawing, and each drawing's edge is the block's edge (or the block plus the room an option overruns it
by, drawn red).
"""
import html
import importlib.util
import math
import os
import re
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
ARGS = [a for a in sys.argv[1:] if not a.startswith("--")]
REPO = ARGS[0] if ARGS else os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
OUT = ARGS[1] if len(ARGS) > 1 else os.path.join(HERE, "index.html")
STEP1 = os.path.join(REPO, "docs", "rebarx", "pages", "2026-12-16-drawing-sheet-elevation-drawn")

# ---- step 1's builder, imported ------------------------------------------------------------------------------------

_argv = sys.argv
with tempfile.TemporaryDirectory() as scratch:
    _scratch = os.path.join(scratch, "rebarx-610-step1-index.html")
    sys.argv = [os.path.join(STEP1, "build.py"), REPO, _scratch]
    _spec = importlib.util.spec_from_file_location("step1", os.path.join(STEP1, "build.py"))
    s1 = importlib.util.module_from_spec(_spec)
    sys.modules["step1"] = s1
    _spec.loader.exec_module(s1)
sys.argv = _argv
sk, m = s1.sk, s1.m
EN_DASH, DOT, TIMES, MINUS = s1.EN_DASH, s1.DOT, s1.TIMES, s1.MINUS

# ---- every number through the model (step 1's S, N and check, with this page's own values) ------------------------

V = sk.Values()


def S(key, value, digits=0, tag="tspan"):
    V.put(key, value)
    x = V.get(key)
    text = f"{abs(x):.{digits}f}"
    if x < 0 and float(text) != 0:
        text = MINUS + text
    return f'<{tag} data-key="{key}">{text}</{tag}>'


def N(text, tag="tspan"):
    return f'<{tag} data-name="">{html.escape(str(text))}</{tag}>'


def check(page):
    reader = s1.Numbers()
    reader.feed(page)
    reader.close()
    wrong = []
    for key, text in reader.found:
        if key is None:
            wrong.append(f"{text!r} stands on the page with nothing tying it to the model")
        elif key not in V:
            wrong.append(f"{text!r} names {key}, which the model never gave")
        else:
            shown = float(text.replace(",", "").replace(MINUS, "-"))
            value = V.get(key)
            if abs(shown - value) > 0.5 * 10 ** -len(text.partition(".")[2]) + 1e-9 * max(1, abs(value)):
                wrong.append(f"{text!r} stands for {key}, and the model gives {value!r}")
    if not reader.found:
        wrong.append("the page shows no number")
    if wrong:
        raise sk.BuildError("the page does not match the model:\n  " + "\n  ".join(wrong))
    return reader.found


def plain(markup):
    return html.unescape(re.sub(r"<[^>]+>", "", markup))


def f(x):
    return f"{x:.2f}"


# ---- the model's numbers, as step 1 read them ----------------------------------------------------------------------

G = s1.P1
PREF = s1.PREF
CUT_OFF, TOE = s1.CUT_OFF, s1.TOE
LAP_A, LAP_B, LAP_LEN = s1.LAP_A, s1.LAP_B, s1.LAP_LEN
END_TURNS = s1.END_TURNS
CUTS = s1.CUTS1
BARS = {b["mark"]: b for b in G["bars"]}
PIECE_MARK = {(a, b, d): mk for a, b, d, mk in s1.MARKS1}
LONG_Z, SP_Z, RING_Z = G["zones"]["longitudinal"], G["zones"]["spiral"], G["zones"]["ring"]
assert [b["perPile"] for b in G["bars"] if b["role"] == "longitudinal"] == [10, 10, 10]
assert [(z["from"], z["to"]) for z in SP_Z] == [(0.0, 3000.0), (3000.0, 18000.0)]
assert (CUT_OFF, TOE, LAP_A, LAP_B) == (-2.5, -20.5, 10500.0, 12000.0)

# ---- the sheet: the elevation block, as step 1 settled it ----------------------------------------------------------

BLOCK_W, BLOCK_H = s1.ELEV_W, s1.IN_H              # 220 x 574 mm, part 1 of the A1 sheet (#610 answer 1)
TOP = s1.TOP_M                                      # 30 mm above the cage
ROOM = s1.ROOM_A                                    # 524 mm: the cage's drawn length
TALL = s1.TALL                                      # ElevationScene.cs:19: the cage 4 x D tall
PILE_W = ROOM / TALL                                # 131 mm: the pile's drawn width
assert (BLOCK_W, BLOCK_H, TOP, ROOM, PILE_W) == (220.0, 574.0, 30.0, 524.0, 131.0)
SU = ROOM / G["cage"]                               # paper mm per mm of cage, down
SW = PILE_W / G["D"]                                # paper mm per mm of pile, across
A3_FACTOR = 420.0 / 841.0                           # an A1 sheet printed on A3: ISO 216 widths
ISO_SERIES = [1.8, 2.5, 3.5, 5.0, 7.0, 10.0, 14.0, 20.0]   # ISO 3098-0 text heights, mm
ADV = 0.62                                          # estimated advance of a character, x its height (the session's own)
EDGE = 3.0                                          # mm kept clear inside the block's edge
GAP_DIM0, GAP_DIM = 6.0, 6.0                        # first dimension line from the pile, then between rows (the session's own)

# ---- the styles -----------------------------------------------------------------------------------------------------

REC = dict(h=3.5, ht=5.0, place="right", term="tick", chain="left", levels="ends", marks="each")


def style(**kw):
    out = dict(REC)
    out.update(kw)
    return out


def Y(d):
    return TOP + d * SU


def width(markup, h):
    return len(plain(markup)) * ADV * h


# ---- the elevation ---------------------------------------------------------------------------------------------------

class Out:
    """A drawing's elements: graphics, and texts with their anchor and estimated box, so a crop can keep only the texts
    that lie inside it."""

    def __init__(self):
        self.items = []          # (svg, box or None); box = (x0, y0, x1, y1) for a text

    def g(self, svg):
        self.items.append((svg, None))

    def t(self, x, y, markup, h, anchor="start", cls="", rot=False, bold=False):
        w = width(markup, h)
        if rot:      # rotated -90 about (x, y), centred: the box stands upright
            box = (x - h, y - w / 2, x + 0.3 * h, y + w / 2)
            extra = f' transform="rotate(-90 {f(x)} {f(y)})"'
        else:
            x0 = x - (w if anchor == "end" else w / 2 if anchor == "middle" else 0)
            box = (x0, y - 0.8 * h, x0 + w, y + 0.25 * h)
            extra = ""
        a = f' text-anchor="{anchor}"' if anchor != "start" else ""
        c = f' class="{cls}"' if cls else ""
        b = ' font-weight="700"' if bold else ""
        self.items.append((f'<text x="{f(x)}" y="{f(y)}" font-size="{h:g}"{a}{c}{b}{extra}>{markup}</text>', box))
        return box


def callout_items(st, k):
    """What the call-outs say, each (target x from the axis in paper mm, target depth mm, lines, class, group). `k` names
    the option, so each option's keys are its own where they differ."""
    items = []
    patterns = list(dict.fromkeys(G["lines"]))
    Di = G["Di"]
    # The longitudinal bars.
    if st["marks"] in ("each", "tag"):
        seen = set()
        for p, parts in enumerate(patterns):
            for j, (a, b, d) in enumerate(parts):
                mk = PIECE_MARK[(a, b, d)]
                if mk in seen:
                    continue
                seen.add(mk)
                x = (Di - d) / 2 * (1 - p / max(2, len(patterns))) - (j % 2) * d * 1.6      # draw_pile's track
                bar = BARS[mk]
                mid = (a + b) / 2 if p == 0 else a + (b - a) * 0.3
                if st["marks"] == "each":
                    lines = [f'{S(f"bar.{mk}.n", bar["perPile"])}T{S(f"bar.{mk}.d", bar["bar"])}-{N(mk)}']
                else:
                    lines = [N(mk)]
                items.append((x * SW, mid, lines, "", "long"))
    else:
        for i, z in enumerate(LONG_Z):
            mids = (z["from"] + z["to"]) / 2
            marks = s1.ZONE_MARKS[i]
            items.append(((Di - z["bar"]) / 2 * SW, mids,
                          [f'{S(f"zone{i + 1}.n", z["count"])}T{S("long.d", z["bar"])}', N(", ".join(marks))], "", "long"))
    # The spiral, a call-out a stretch, with the end turns at the cage's ends.
    for i, z in enumerate(SP_Z):
        lines = [f'T{S("sp.d", z["bar"])} @{S(f"sp{i + 1}.pitch", z["pitch"])}']
        if st["marks"] == "tag":
            lines = [N(", ".join(s1.SPIRAL_MARKS[i]))]
        else:
            lines.append(N(", ".join(s1.SPIRAL_MARKS[i])))
        if i == 0:
            lines += [f'+{S("endturns", END_TURNS, 1)} TURNS', 'AT TOP']
        if i == len(SP_Z) - 1:
            lines += [f'+{S("endturns", END_TURNS, 1)} TURNS', 'AT TOE']
        at = z["from"] + (z["to"] - z["from"]) * (0.5 if i == 0 else 0.3)
        items.append(((Di + z["bar"]) / 2 * SW, at, lines, "sp-t", "sp"))
    # The lap.
    items.append((Di / 2 * SW, (LAP_A + LAP_B) / 2,
                  [f'LAP {S("lap.len", LAP_LEN)}', f'TOP {S("lap.top", CUT_OFF - LAP_A / 1000, 3)}'], "", "lap"))
    # The rings, once.
    rz = RING_Z[0]
    ring_y, ring_dc = G["rings"][4]
    rb = BARS[s1.RING_MARKS[0]]
    if st["marks"] == "each":
        rl = [f'{S("ring.n", rb["perPile"])}T{S("ring.d", rz["bar"])}-{N(rb["mark"])}', f'@{S("ring.s", rz["spacing"])}']
    elif st["marks"] == "tag":
        rl = [N(rb["mark"])]
    else:
        rl = [f'T{S("ring.d", rz["bar"])} @{S("ring.s", rz["spacing"])}', N(rb["mark"])]
    items.append((ring_dc / 2 * SW * 0.8, ring_y, rl, "ring-t", "ring"))
    # The cover.
    items.append((G["D"] / 2 * SW, G["cage"] - 750.0, [f'COVER {S("cover", G["cover"])}'], "", "cover"))
    return sorted(items, key=lambda it: it[1])


def chain_spans():
    pts = sorted({0.0, G["cage"], *(z["to"] for z in LONG_Z + SP_Z), *(z["from"] for z in LONG_Z + SP_Z)})
    return [(a, b) for a, b in zip(pts, pts[1:])]


SPANS = chain_spans()
assert SPANS == [(0.0, 3000.0), (3000.0, 10000.0), (10000.0, 18000.0)], SPANS


def level_rows(st):
    """The levels: (depth mm, name, value, digits)."""
    if st["levels"] == "ends":
        return [(0.0, "CUT-OFF", CUT_OFF, 3), (G["cage"], "TOE", TOE, 3)]
    pts = sorted({a for a, _ in SPANS} | {G["cage"]})
    if st["levels"] == "all":
        names = {0.0: "CUT-OFF", G["cage"]: "TOE"}
        return [(d, names.get(d, ""), CUT_OFF - d / 1000, 3) for d in pts]
    return [(d, "", d / 1000, 2) for d in pts]      # the window: the depth below the cage's top, two decimals


def lvl_key(st, d):
    return f'lvl.{"depth" if st["levels"] == "window" else "rl"}.{d:g}'


def callout_width(st, items):
    h = st["h"]
    if st["place"] == "key":
        return 4.0 + 1.6 * h + 2
    return 6.0 + max(width(l, h) for it in items for l in it[2])


def levels_width(st):
    h = st["h"]
    rows = level_rows(st)
    if st["levels"] == "window":
        return 4.0 + max(width(S(lvl_key(st, d), v, dg), h) for d, _, v, dg in rows) + 3
    return 4.0 + max(max(width(n, h), width(S(lvl_key(st, d), v, dg), h)) + 1.2 * h for d, n, v, dg in rows)


def chain_width(st):
    return GAP_DIM0 + GAP_DIM + 1.2 * st["h"]


def layout(st):
    """The bands on each side of the pile, from its face outward, and the pile's place in the block."""
    items = callout_items(st, "")
    left_items = right_items = []
    dim_side = st["chain"]
    co_side = "right" if dim_side == "left" else "left"
    if st["place"] == "both":
        left_items = [it for it in items if it[4] == "long"]
        right_items = [it for it in items if it[4] != "long"]
    elif co_side == "right":
        right_items = items
    else:
        left_items = items
    cut = 3.0 + ADV * st["h"]
    bands = {"left": [("cut", cut)], "right": [("cut", cut)]}
    other = "right" if dim_side == "left" else "left"
    if left_items and dim_side == "left":
        bands["left"].append(("callouts", callout_width(st, left_items)))
    if right_items and dim_side == "right":
        bands["right"].append(("callouts", callout_width(st, right_items)))
    bands[dim_side] += [("chain", chain_width(st)), ("levels", levels_width(st))]
    side_items = {"left": left_items, "right": right_items}
    if side_items[other]:
        bands[other].append(("callouts", callout_width(st, side_items[other])))
    need = {s: sum(w for _, w in bands[s]) for s in ("left", "right")}
    slack = BLOCK_W - 2 * EDGE - PILE_W - need["left"] - need["right"]
    left_face = EDGE + need["left"] + max(0.0, slack) / 2
    return dict(bands=bands, items=side_items, need=need, slack=slack, L=left_face, R=left_face + PILE_W)


def elevation(st, k):
    """The elevation block at paper size, in a list of elements; and how far it overruns the block, mm."""
    lay = layout(st)
    L, R = lay["L"], lay["R"]
    cx = (L + R) / 2
    h = st["h"]
    o = Out()
    o.g(f'<rect x="0" y="0" width="{BLOCK_W:g}" height="{BLOCK_H:g}" class="blk"/>')
    body, _ = s1.draw_pile(G, lambda u, v: (cx + v, u + TOP), SU, SW, spiral=True, bar_w=0.5, sp_w=0.12)
    o.g(body)

    def place(side):
        """Each band's inner and outer x on one side."""
        x, out = (L if side == "left" else R), {}
        sgn = -1 if side == "left" else 1
        for name, w in lay["bands"][side]:
            out[name] = (x, x + sgn * w)
            x += sgn * w
        return out

    pos = {s: place(s) for s in ("left", "right")}
    # Section cuts, both sides.
    for i, cut in enumerate(CUTS):
        y = Y(cut["mid"])
        o.g(f'<path d="M{f(L - 3)} {f(y)}H{f(L)}M{f(R)} {f(y)}H{f(R + 3)}" class="cut" stroke-width="1.4"/>')
        o.t(L - 3.6, y + 0.35 * h, s1.letter(i), h, "end", bold=True)
        o.t(R + 3.6, y + 0.35 * h, s1.letter(i), h, bold=True)
    # The chain and the levels.
    ds = st["chain"]
    sgn = -1 if ds == "left" else 1
    face = L if ds == "left" else R
    x_in, _ = pos[ds]["chain"]
    row1, row2 = x_in + sgn * GAP_DIM0, x_in + sgn * (GAP_DIM0 + GAP_DIM)
    lv_in, lv_out = pos[ds]["levels"]
    for d in sorted({a for a, _ in SPANS} | {G["cage"]}):
        o.g(f'<line x1="{f(face + sgn * 1)}" y1="{f(Y(d))}" x2="{f(row2 + sgn * 2)}" y2="{f(Y(d))}" class="tick" stroke-width="0.25"/>')

    def term(x, y):
        if st["term"] == "tick":
            return f'<path d="M{f(x - 1.2)} {f(y + 1.2)}L{f(x + 1.2)} {f(y - 1.2)}" class="dim" stroke-width="0.5"/>'
        return ""

    def arrows(x, y0, y1):
        if st["term"] != "arrow":
            return ""
        a = 2.5
        return (f'<path d="M{f(x)} {f(y0)}l-0.45 {a}h0.9zM{f(x)} {f(y1)}l-0.45 -{a}h0.9z" class="dimf"/>')

    for xd, spans, kind in ((row1, SPANS, "zone"), (row2, [(0.0, G["cage"])], "cage")):
        for i, (a, b) in enumerate(spans):
            o.g(f'<line x1="{f(xd)}" y1="{f(Y(a))}" x2="{f(xd)}" y2="{f(Y(b))}" class="dim" stroke-width="0.3"/>'
                + term(xd, Y(a)) + term(xd, Y(b)) + arrows(xd, Y(a), Y(b)))
            key = f"span{i + 1}" if kind == "zone" else "cage"
            o.t(xd - 0.8 if ds == "left" else xd + 0.8 + h, (Y(a) + Y(b)) / 2, S(key, b - a), h, "middle", "dimt", rot=True)
    # The levels.
    for d, name, value, dg in level_rows(st):
        y = Y(d)
        key = lvl_key(st, d)
        if st["levels"] == "window":
            o.g(f'<line x1="{f(face + sgn * 0)}" y1="{f(y)}" x2="{f(lv_in + sgn * 3)}" y2="{f(y)}" class="tick" stroke-width="0.35"/>')
            o.t(lv_in + sgn * 4, y + 0.35 * h, S(key, value, dg), h, "end" if ds == "left" else "start")
            continue
        o.g(f'<line x1="{f(row2)}" y1="{f(y)}" x2="{f(lv_out)}" y2="{f(y)}" class="tick" stroke-width="0.35"/>')
        tx = lv_out + (-sgn) * 1.0 if False else (lv_out if ds == "left" else lv_out)
        xm = (lv_in + lv_out) / 2 + sgn * 0
        tri = 1.6
        mx = lv_in + sgn * (1.2 * h)
        o.g(f'<path d="M{f(mx)} {f(y)}l-{tri:g} -{tri * 1.4:g}h{2 * tri:g}z" class="lvl"/>')
        anchor = "end" if ds == "left" else "start"
        txx = mx + sgn * (tri + 1.0)
        if name:
            o.t(txx, y - 0.3 * h - 0.6, name, h, anchor)
        o.t(txx, y + 1.1 * h + 0.6, S(key, value, dg), h, anchor)
    # The width, above the pile.
    yw = TOP - 8.0
    o.g(f'<path d="M{f(L)} {f(yw)}H{f(R)}M{f(L)} {f(yw + 1.5)}V{f(TOP - 1)}M{f(R)} {f(yw + 1.5)}V{f(TOP - 1)}" class="dim" stroke-width="0.3"/>'
        + (term(L, yw) + term(R, yw) if st["term"] == "tick" else
           f'<path d="M{f(L)} {f(yw)}l2.5 -0.45v0.9zM{f(R)} {f(yw)}l-2.5 -0.45v0.9z" class="dimf"/>'))
    o.t(cx, yw - 1.2, S("D", G["D"]), h, "middle", "dimt")
    # The call-outs.
    key_rows = []
    for side in ("left", "right"):
        items = lay["items"][side]
        if not items:
            continue
        sg = -1 if side == "left" else 1
        x_in, x_out = pos[side]["callouts"]
        tx = x_in + sg * 6.0
        anchor = "end" if side == "left" else "start"
        line_h = 1.45 * h
        bottom = -1e9
        for n, (xt, depth, lines, cls, group) in enumerate(items, 1):
            ty = Y(depth)
            target = (cx + sg * xt, ty)
            if st["place"] == "key":
                y0 = max(ty, bottom + 1.0 + 1.6 * h)
                r = 0.8 * h
                ccx = x_in + sg * (4.0 + r)
                o.g(f'<path d="M{f(target[0])} {f(target[1])}L{f(ccx - sg * r)} {f(y0)}" class="lead" stroke-width="0.25"/>'
                    f'<circle cx="{f(target[0])}" cy="{f(target[1])}" r="0.6" class="dotk"/>'
                    f'<circle cx="{f(ccx)}" cy="{f(y0)}" r="{r:g}" class="num" stroke-width="0.3"/>')
                o.t(ccx, y0 + 0.35 * h, S(f"{k}.key.{n}", n), h * 0.9, "middle", "numt")
                bottom = y0 + r
                key_rows.append((n, lines, cls))
                continue
            first = max(ty + 0.35 * h, bottom + line_h)
            for li, l in enumerate(lines):
                o.t(tx, first + li * line_h, l, h, anchor, cls)
            bottom = first + (len(lines) - 1) * line_h + 0.3 * h
            ly = first - 0.35 * h
            o.g(f'<path d="M{f(target[0])} {f(target[1])}L{f(x_in + sg * 3.0)} {f(ly)}H{f(tx - sg * 0.8)}" class="lead" stroke-width="0.25"/>'
                f'<circle cx="{f(target[0])}" cy="{f(target[1])}" r="0.6" class="dotk"/>')
            if group == "cover":
                yc = target[1]
                o.g(f'<path d="M{f(cx + sg * (G["D"] / 2 - G["cover"]) * SW)} {f(yc)}H{f(cx + sg * G["D"] / 2 * SW)}" class="dim" stroke-width="0.3"/>')
    # The title.
    o.t(BLOCK_W / 2, BLOCK_H - 7.0, f'ELEVATION {N("P1")} {DOT} NTS', st["ht"], "middle", bold=True)
    over = max(0.0, -lay["slack"])
    return o, lay, over, key_rows


def svg_full(st, k, label):
    o, lay, over, key_rows = elevation(st, k)
    extra_h = 0.0
    parts = [svg for svg, _ in o.items]
    if key_rows:      # the key, under the block, standing for the notes part
        h = st["h"]
        y = BLOCK_H + 10.0
        parts.append(f'<text x="2" y="{f(y)}" font-size="{h:g}" class="mut">KEY {EN_DASH} IN PART {N("5")} (NOTES)</text>')
        for n, lines, cls in key_rows:
            y += 1.6 * h
            parts.append(f'<text x="2" y="{f(y)}" font-size="{h:g}"{" class=" + chr(34) + cls + chr(34) if cls else ""}>'
                         f'{S(f"{k}.key.{n}", n)}  {"  ".join(lines)}</text>')
        extra_h = y - BLOCK_H + 4
    if over:
        parts.insert(1, f'<rect x="{BLOCK_W:g}" y="0" width="{over:.2f}" height="{BLOCK_H:g}" class="over"/>')
        parts.append(f'<text x="{BLOCK_W - 2:g}" y="{BLOCK_H + 8:g}" text-anchor="end" font-size="6" class="warnt">'
                     f'+{S(f"{k}.over", math.ceil(over))} mm</text>')
        extra_h = max(extra_h, 12)
    vb = f"-2 -2 {BLOCK_W + over + 4:.2f} {BLOCK_H + extra_h + 4:.2f}"
    return (f'<svg viewBox="{vb}" role="img" aria-label="{html.escape(label)}, the whole block">' + "".join(parts) + "</svg>"), lay, over


def svg_crop(st, k, label, box):
    """A part of the block, enlarged: the texts that lie wholly inside it, and every graphic (the view clips them)."""
    o, _, _, _ = elevation(st, k)
    x0, y0, x1, y1 = box
    keep = []
    for svg, b in o.items:
        if b is None or (b[0] >= x0 + 0.3 and b[2] <= x1 - 0.3 and b[1] >= y0 + 0.3 and b[3] <= y1 - 0.3):
            keep.append(svg)
    cap = 900.0 * (x1 - x0) / (y1 - y0)      # px: the view's height capped at 900 px, its width kept in proportion
    return (f'<svg viewBox="{x0:g} {y0:g} {x1 - x0:g} {y1 - y0:g}" style="max-width:{cap:.0f}px;margin-inline:auto" role="img" aria-label="{html.escape(label)}, enlarged">'
            + "".join(keep) + "</svg>")


# ---- the questions ---------------------------------------------------------------------------------------------------

CROP_TOP = (0.0, 0.0, 220.0, 200.0)
CROP_LEFT = (0.0, 0.0, 120.0, 340.0)
CROP_RIGHT = (90.0, 100.0, 220.0, 300.0)

QUESTIONS = [
    dict(q="Q1", title="ارتفاعات النص على لوحة A-one", crop=CROP_TOP, options=[
        ("A", style(), True),
        ("B", style(h=2.5, ht=5.0), False),
        ("C", style(h=5.0, ht=7.0), False),
    ]),
    dict(q="Q2", title="أين تقف النصوص (call-outs)", crop=CROP_TOP, options=[
        ("A", style(), True),
        ("B", style(place="both"), False),
        ("C", style(place="key"), False),
    ]),
    dict(q="Q3", title="شكل الأبعاد وجانب سلسلة الأبعاد", crop=CROP_TOP, options=[
        ("A", style(), True),
        ("B", style(term="arrow"), False),
        ("C", style(chain="right"), False),
    ]),
    dict(q="Q4", title="علامات المناسيب", crop=CROP_LEFT, options=[
        ("A", style(), True),
        ("B", style(levels="all"), False),
        ("C", style(levels="window"), False),
    ]),
    dict(q="Q5", title="كيف تظهر علامات الأسياخ", crop=CROP_RIGHT, options=[
        ("A", style(), True),
        ("B", style(marks="zone"), False),
        ("C", style(marks="tag"), False),
    ]),
]


def h_line(k, st):
    a3 = st["h"] * A3_FACTOR
    return (f'النص {S(f"{k}.h", st["h"], 1)} مم، والعنوان {S(f"{k}.ht", st["ht"], 1)} مم؛ '
            f'إذا طُبعت اللوحة على <bdi class="en">{N("A3", "span")}</bdi> يصير النص {S(f"{k}.a3", a3, 2)} مم')


WORDS = {
    ("Q1", "A"): lambda k, st, lay, over: (
        f'<p>{h_line(k, st)}، وهو قرب أصغر ارتفاع في سلسلة <cite>ISO 3098</cite> ({S("iso.min", ISO_SERIES[0], 1)} مم).</p>'
        f'<p class="pro"><b>السبب:</b> اللوحة تُطبع في الموقع غالبًا على <bdi class="en">{N("A3", "span")}</bdi> بنصف الطول، فنص {S(f"{k}.h", st["h"], 1)} يبقى مقروءًا، '
        f'ويدخل مع ذلك في الكتلة بلا تجاوز (يبقى {S(f"{k}.slack", lay["slack"], 0)} مم).</p>'
        f'<p class="spec">المصدر: سلسلة الارتفاعات <cite>ISO 3098-0</cite> ({", ".join(S(f"iso.{i}", v, 1, "span") for i, v in enumerate(ISO_SERIES[:5]))} مم)؛ '
        f'وتوزيعها على الأبعاد والعنوان توصية هذه الجلسة.</p>'),
    ("Q1", "B"): lambda k, st, lay, over: (
        f'<p>{h_line(k, st)}، أصغر من أصغر ارتفاع في السلسلة ({S("iso.min", ISO_SERIES[0], 1)} مم).</p>'
        f'<p class="con">ضد: مقروء على <bdi class="en">{N("A1", "span")}</bdi> فقط. يترك في الكتلة {S(f"{k}.slack", lay["slack"], 0)} مم فارغة.</p>'),
    ("Q1", "C"): lambda k, st, lay, over: (
        f'<p>{h_line(k, st)}.</p>'
        f'<p class="con">ضد: لا يدخل في كتلة الواجهة ({S("block.w", BLOCK_W)} مم): يزيد {S(f"{k}.over", math.ceil(over))} مم (الأحمر)، '
        f'فإما تُعرَّض الكتلة على حساب الجدول، وإما تُكسر النصوص سطورًا أكثر.</p>'),
    ("Q2", "A"): lambda k, st, lay, over: (
        f'<p>المناسيب والأبعاد يسارًا، وكل النصوص يمينًا في عمود واحد، كل نص بخط إشارة (leader) إلى سيخه، مرتبةً من أعلى إلى أسفل، '
        f'ولا يتداخل نص مع نص. عرض عمود النصوص {S(f"{k}.co", dict(lay["bands"]["right"])["callouts"], 0)} مم.</p>'
        f'<p class="pro"><b>السبب:</b> كما ترسمها النافذة (النصوص يمين الخازوق والمناسيب يساره)، فالنافذة واللوحة صورة واحدة كما اخترت في الخطوة الأولى؛ '
        f'وعين القارئ تجد الأبعاد في جهة والأسياخ في جهة.</p>'
        f'<p class="spec">المصدر: <cite>ElevationScene.cs Texts(): النصوص 30 بكسل خارج الوجه الأيمن، والمناسيب يسارًا</cite>؛ '
        f'وإجابتك <cite>#610: «ب: بلا مقياس كالنافذة»</cite>.</p>'),
    ("Q2", "B"): lambda k, st, lay, over: (
        f'<p>الأسياخ الطولية يسار الخازوق، والحلزون والحلقات والوصلة والغطاء يمينه. '
        f'يدفع الأبعاد والمناسيب إلى الخارج: اليسار يحتاج {S(f"{k}.left", lay["need"]["left"], 0)} مم.</p>'
        f'<p class="con">ضد: النصوص في جهتين، والأبعاد بعيدة عن الخازوق خلف عمود النصوص.</p>'),
    ("Q2", "C"): lambda k, st, lay, over: (
        f'<p>على الرسم أرقام في دوائر فقط، والنصوص في مفتاح في جزء الملاحظات ({N("5", "span")}).</p>'
        f'<p class="con">ضد: القارئ يذهب ويعود بين الرسم والمفتاح لكل سيخ؛ والكتلة تترك {S(f"{k}.slack", lay["slack"], 0)} مم فارغة.</p>'),
    ("Q3", "A"): lambda k, st, lay, over: (
        f'<p>سلسلة يسارًا بشرطات مائلة: صف أول بكل حدود المناطق ({", ".join(S(f"span{i + 1}", b - a, 0, "span") for i, (a, b) in enumerate(SPANS))} مم) '
        f'على {S("gap.dim0", GAP_DIM0)} مم من الخازوق، وصف ثانٍ بالطول الكلي ({S("cage", G["cage"], 0, "span")}) بعده بـ {S("gap.dim", GAP_DIM)} مم؛ '
        f'الرقم موازٍ لخط البُعد ويُقرأ من اليمين.</p>'
        f'<p class="pro"><b>السبب:</b> الشرطة المائلة هي العادة في لوحات الخرسانة وتبقى واضحة وهي صغيرة؛ واليسار جهة المناسيب، فالأبعاد والمناسيب معًا.</p>'
        f'<p class="spec">المصدر: نهايات الأبعاد <cite>ISO 129-1:2018</cite> (السهم والشرطة المائلة كلاهما مسموح)؛ اختيار الشرطة والمسافات توصية هذه الجلسة.</p>'),
    ("Q3", "B"): lambda k, st, lay, over: (
        f'<p>نفس السلسلة يسارًا بأسهم مملوءة.</p>'
        f'<p class="con">ضد: الأسهم في المسافات القصيرة تزدحم؛ وهي عادة اللوحات الميكانيكية أكثر.</p>'),
    ("Q3", "C"): lambda k, st, lay, over: (
        f'<p>السلسلة والمناسيب يمينًا، والنصوص يسارًا.</p>'
        f'<p class="con">ضد: عكس النافذة (مناسيبها يسارًا ونصوصها يمينًا)، فتختلف الصورتان.</p>'),
    ("Q4", "A"): lambda k, st, lay, over: (
        f'<p>منسوبان فقط بالمتر وثلاث خانات: CUT-OFF {S(lvl_key(st, 0.0), CUT_OFF, 3, "span")} وTOE {S(lvl_key(st, G["cage"]), TOE, 3, "span")}، '
        f'بمثلث على خط، الاسم فوق الخط والمنسوب تحته. ما بينهما بالأبعاد، ومنسوب أعلى الوصلة في نصها.</p>'
        f'<p class="pro"><b>السبب:</b> المنسوبان هما ما يُقاس في الموقع؛ وكل منسوب آخر يُحسب من بُعد مكتوب، فلا يُكتب الرقم مرتين.</p>'
        f'<p class="spec">المصدر: ثلاث خانات كما في الخطوة الأولى <cite>#310 issuecomment-7747486697</cite>؛ الاقتصار على اثنين توصية هذه الجلسة.</p>'),
    ("Q4", "B"): lambda k, st, lay, over: (
        f'<p>منسوب عند كل حد منطقة ({S(f"{k}.n", len(level_rows(st)), 0, "span")} مناسيب).</p>'
        f'<p class="con">ضد: يكرر ما تقوله الأبعاد؛ وفي قفص كثير المناطق يزدحم اليسار.</p>'),
    ("Q4", "C"): lambda k, st, lay, over: (
        f'<p>كما ترسم النافذة اليوم: عمق من أعلى القفص بالمتر وخانتين عند كل حد ({S(f"{k}.n", len(level_rows(st)), 0, "span")} أرقام)، بلا مثلث ولا اسم.</p>'
        f'<p class="con">ضد: عمق وليس منسوبًا، فلا يُقارن بمنسوب الموقع؛ وليس فيه CUT-OFF ولا TOE.</p>'
        f'<p class="spec">المصدر: <cite>ElevationScene.cs Levels() وTwoDecimals()</cite>.</p>'),
    ("Q5", "A"): lambda k, st, lay, over: (
        f'<p>كل علامة مرة واحدة على سيخها بترتيب: العدد، النوع والقطر، العلامة، مثل '
        f'<bdi class="en">{S("bar.P1-01.n", BARS["P1-01"]["perPile"], 0, "span")}T{S("bar.P1-01.d", BARS["P1-01"]["bar"], 0, "span")}-{N("P1-01", "span")}</bdi>؛ '
        f'الحلزون والحلقات بخطوتها.</p>'
        f'<p class="pro"><b>السبب:</b> كل نص يطابق سطرًا في جدول الأسياخ (نفس العلامة ونفس العدد في الخازوق)، فلا لبس في أي سيخ هو.</p>'
        f'<p class="spec">المصدر: ترتيب العدد ثم النوع والقطر ثم العلامة كعادة لوحات التسليح البريطانية '
        f'(<cite>IStructE, Standard Method of Detailing Structural Concrete</cite>، لم أراجع رقم البند هنا)؛ التطبيق هنا توصية هذه الجلسة.</p>'),
    ("Q5", "B"): lambda k, st, lay, over: (
        f'<p>نص لكل منطقة كما في النافذة والخطوة الأولى: عدد المنطقة كله ثم العلامات، مثل '
        f'<bdi class="en">{S("zone1.n", LONG_Z[0]["count"], 0, "span")}T{S("long.d", LONG_Z[0]["bar"], 0, "span")}</bdi> و{N(", ".join(s1.ZONE_MARKS[0]), "span")}.</p>'
        f'<p class="con">ضد: لا يقول أيّ العشرين سيخًا هو {N("P1-01", "span")} وأيها {N("P1-03", "span")}.</p>'),
    ("Q5", "C"): lambda k, st, lay, over: (
        f'<p>العلامة وحدها في النص، والعدد والقطر من الجدول.</p>'
        f'<p class="con">ضد: لا يُقرأ الرسم وحده؛ يحتاج القارئ الجدول لكل سيخ.</p>'),
}

LETTER_AR = {"A": "أ", "B": "ب", "C": "ج"}
TITLES = {
    ("Q1", "A"): "نص 3.5 وعنوان 5", ("Q1", "B"): "نص 2.5 وعنوان 5", ("Q1", "C"): "نص 5 وعنوان 7",
    ("Q2", "A"): "يمينًا كلها بخطوط إشارة", ("Q2", "B"): "في الجهتين", ("Q2", "C"): "أرقام ومفتاح",
    ("Q3", "A"): "يسارًا بشرطات مائلة", ("Q3", "B"): "يسارًا بأسهم", ("Q3", "C"): "يمينًا بشرطات",
    ("Q4", "A"): "CUT-OFF وTOE فقط", ("Q4", "B"): "عند كل حد منطقة", ("Q4", "C"): "كالنافذة: أعماق",
    ("Q5", "A"): "لكل علامة: 10T25-P1-01", ("Q5", "B"): "لكل منطقة", ("Q5", "C"): "العلامة وحدها",
}


def title_markup(q, letter):
    t = html.escape(TITLES[(q, letter)])
    # The digits in a title are the option's own values or a mark, each tied to its key or named.
    if q == "Q1":
        st = dict(QUESTIONS[0]["options"][" ABC".index(letter) - 1][1])
        t = f'نص {S(f"Q1{letter}.h", st["h"], 1, "span")} وعنوان {S(f"Q1{letter}.ht", st["ht"], 1, "span")}'
    if (q, letter) == ("Q5", "A"):
        t = (f'لكل علامة: <bdi class="en">{S("bar.P1-01.n", BARS["P1-01"]["perPile"], 0, "span")}T'
             f'{S("bar.P1-01.d", BARS["P1-01"]["bar"], 0, "span")}-{N("P1-01", "span")}</bdi>')
    return t


def question_html(qd):
    q = qd["q"]
    cards = []
    for letter, st, rec in qd["options"]:
        k = f"{q}{letter}"
        full, lay, over = svg_full(st, k, f"{q} option {letter}")
        crop = svg_crop(st, k, f"{q} option {letter}", qd["crop"])
        words = WORDS[(q, letter)](k, st, lay, over)
        tag = ' <span class="rec">(موصى به)</span>' if rec else ""
        cards.append(f'<div class="{"recd" if rec else ""}" id="{q}-{letter}"><h4>{LETTER_AR[letter]}. {title_markup(q, letter)}{tag}</h4>{words}'
                     f'<div class="pair"><div class="fig full">{full}</div><div class="fig crop">{crop}</div></div></div>')
    return (f'<section class="band" id="{q}" style="padding-top:0"><div class="wrap"><h2>{N(q, "span")}: {html.escape(qd["title"]).replace("A-one", N("A1", "span"))}</h2>'
            f'<div class="opt">{"".join(cards)}</div></div></section>')


def option_lines():
    """Each option's line for the question tool, from the same numbers."""
    out = []
    for qd in QUESTIONS:
        for letter, st, rec in qd["options"]:
            k = f"{qd['q']}{letter}"
            _, lay, over = svg_full(st, k, "")
            out.append(f"{qd['q']}{letter}{' (rec)' if rec else ''}: {TITLES[(qd['q'], letter)]}; "
                       f"slack {lay['slack']:.0f} mm, over {over:.0f} mm, left {lay['need']['left']:.0f}, right {lay['need']['right']:.0f}")
    return out


# ---- the page --------------------------------------------------------------------------------------------------------

INTRO = (f'الواجهة كما اخترت في الخطوة الأولى (<cite>#610</cite>): بلا مقياس كالنافذة، القفص {S("tall", TALL, 0, "span")} أمثال عرضه، '
         f'فيُرسم {N("P1")} ({S("D", G["D"], 0, "span")} {TIMES} {S("cage", G["cage"], 0, "span")} مم) '
         f'{S("pile.w", PILE_W, 0, "span")} {TIMES} {S("room", ROOM, 0, "span")} مم في كتلة الواجهة '
         f'({S("block.w", BLOCK_W, 0, "span")} {TIMES} {S("block.h", BLOCK_H, 0, "span")} مم من لوحة {N("A1", "span")}). '
         f'كل خيار مرسوم بمقاس الورق: الكتلة كاملة، وبجانبها جزء منها مكبَّر. كل الخيارات نفس الرسم، ويتغيّر فيها فقط ما يسأل عنه السؤال؛ '
         f'وما لم يُسأل عنه فيها هو الخيار الموصى به في كل سؤال آخر. علامات القطاعات A وB وC من قطوع النموذج، '
         f'والوصلة {S("lap.len", LAP_LEN, 0, "span")} مم من {S("lap.top", CUT_OFF - LAP_A / 1000, 3, "span")} إلى {S("lap.bot", CUT_OFF - LAP_B / 1000, 3, "span")}.')

page = open(os.path.join(HERE, "template.html"), encoding="utf-8").read()
FILL = {
    "intro": INTRO,
    "questions": "".join(question_html(qd) for qd in QUESTIONS),
    "LAYOUT_CHECK": open(os.path.join(STEP1, "overlap.js"), encoding="utf-8").read(),
}
for key, v in FILL.items():
    page = page.replace("{{" + key + "}}", v)
assert "{{" not in page
found = check(page)
open(OUT, "w", encoding="utf-8", newline="\n").write(page)
print("written", OUT, len(page), "bytes;", len(found), "numbers checked against", len(V._values), "values")
sys.stdout.reconfigure(encoding="utf-8")
for line in option_lines():
    print(line)
