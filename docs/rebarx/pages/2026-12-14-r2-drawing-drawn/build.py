"""Builds the R2 drawing page from the RebarX model.

    python -I build.py <repo> index.html

The page draws what R2's scene builder would draw. Everything comes from tools/rebarx/pile_model.py:
- the study's example P1 (its case example-p1) and the BBS page's P2;
- each bar line's stock bars where S-01 cuts them (pile_model.lap_spacing), and the laps between them;
- the ring levels and sizes (ring_bars), and the spiral zones.

The cross-sections follow two rules: the concept page's (docs/rebarx/pages/2026-12-07-piles-module-concept/index.html:184-185)
and the other option on the page. The asserts stop the build if the model ever gives other numbers than the page says.
"""
import copy
import html
import math
import os
import sys

# Run as a script, the repo comes from the command line; imported by another page, from where this file lies.
HERE = os.path.dirname(os.path.abspath(__file__))
REPO = sys.argv[1] if __name__ == "__main__" else os.path.normpath(os.path.join(HERE, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(REPO, "tools", "rebarx"))
import pile_model as m  # noqa: E402

EXAMPLE = next(c for c in m.cases() if c["id"] == "example-p1")["input"]
TALL = 4.0    # the elevation is drawn 4 times as tall as the pile is wide: the concept page's cage is 400 px by 96 px
W, TOP = 110.0, 34.0
EN_DASH, DOT = chr(0x2013), chr(0x00B7)


def esc(text):
    return html.escape(str(text), quote=True)


def project(spiral_to=12000.0):
    """The example P1, and the BBS page's P2: D 900, a 12 m cage, 12T20, T10 at 150, T16 rings at 2 m."""
    c = copy.deepcopy(EXAMPLE)
    c["types"].append(dict(mark="P2", diameter=900.0, cover=75.0, cageLength=12000.0, piles=12))
    c["longitudinal"].append({"type": "P2", "from": 0.0, "to": 12000.0, "count": 12, "bar": 20.0})
    c["spiral"].append({"type": "P2", "from": 0.0, "to": spiral_to, "bar": 10.0, "pitch": 150.0})
    c["ring"].append({"type": "P2", "from": 0.0, "to": 12000.0, "bar": 16.0, "spacing": 2000.0})
    c["piles"] += m.grid("Q", "P2", 12, x0=1100.0, y0=2100.0)
    return c


def geometry(c, mark):
    """What the core computes for one type, and what R2 would draw: mm, with depths measured down from the cage's top."""
    s = c["preferences"]
    result = m.schedule(c)
    t = next(x for x in result["types"] if x["type"] == mark)
    row = next(x for x in c["types"] if x["mark"] == mark)
    zones = {k: sorted((z for z in c[k] if z["type"] == mark), key=lambda z: z["from"])
             for k in ("longitudinal", "spiral", "ring")}
    D, cage, Di = row["diameter"], row["cageLength"], t["spiralInsideDiameter"]
    stock, k = s["stockLength"], s["lapLongitudinal"]
    groups, chains = m.runs(zones["longitudinal"], cage, s)
    lines = []
    for chain in chains:                      # as lap_spacing cuts them: full stock bars from each run's top
        parts = []
        for a, b, d in chain:
            n = m.pieces(b - a, stock, k * d)[0]
            step = stock - k * d
            parts += [(a + j * step, b if j == n - 1 else a + j * step + stock, d) for j in range(n)]
        lines.append(tuple(parts))
    laps = sorted({(q[0], p[1]) for parts in lines for p, q in zip(parts, parts[1:]) if q[0] < p[1] - m.TOL})
    sizes_vary = len({z["bar"] for z in zones["longitudinal"]}) > 1
    sizes = m.stretches(groups) if sizes_vary else [[-math.inf, math.inf, zones["longitudinal"][0]["bar"]]]
    rings, last = [], None                    # (depth, centre diameter), as ring_bars places and sizes them
    for z in zones["ring"]:
        at = m.ring_positions(z, s["ringDistribution"])
        end = at[-1]
        if last is not None and abs(z["from"] - last) < m.TOL:
            at = at[1:]
        last = end
        for y in at:
            here = [st for st in sizes if st[0] - m.TOL <= y <= st[1] + m.TOL]
            if here:
                rings.append((y, Di - 2 * max(h[2] for h in here) - z["bar"]))
    computed = t["computed"]
    return dict(mark=mark, D=D, cage=cage, Di=Di, zones=zones, computed=computed,
                lines=lines if computed["longitudinal"] else [], laps=laps if computed["longitudinal"] else [],
                rings=rings if computed["ring"] else [], spiral=zones["spiral"] if computed["spiral"] else [])


def sections(g, per_zone=False):
    """The cross-sections: by the concept page's rule, or one at each longitudinal zone's middle. A bar type an Error
    stopped is not drawn, so its zones cut nothing."""
    L, S, R = ([z for z in g["zones"][k] if g["computed"][k]] for k in ("longitudinal", "spiral", "ring"))
    cage = g["cage"]

    def at(zs, mid):
        return next((z for z in zs if z["from"] <= mid < z["to"]), None)

    if per_zone:
        mids = [(z["from"] + min(z["to"], cage)) / 2 for z in L]
        return [dict(mid=x, l=at(L, x), s=at(S, x), r=at(R, x)) for x in mids]
    cuts = sorted(x for x in {0.0, *(z["to"] for z in L + S + R)} if x < cage)
    out = []
    for i, y in enumerate(cuts):
        mid = (y + (cuts[i + 1] if i + 1 < len(cuts) else cage)) / 2
        l, sp, r = at(L, mid), at(S, mid), at(R, mid)
        key = (l and l["count"], l and l["bar"], sp and sp["bar"], sp and sp["pitch"], r and r["bar"])
        if not out or out[-1]["key"] != key:
            out.append(dict(key=key, mid=mid, l=l, s=sp, r=r))
    return out


def letter(i):
    return chr(ord("A") + i)


def num(x):
    return f"{x:g}"


def elevation(g, cuts, label, bars="core", spiral="true"):
    """One type's elevation. bars: "core" draws each line's stock bars and laps, "concept" the concept page's five lines
    and rings at their zones' spacing. spiral: "true" draws every turn at its pitch, "concept" the concept's zigzag."""
    D, cage = g["D"], g["cage"]
    sx, sy = W / D, TALL * W / cage
    x0 = 92 + W / 2

    def X(mm):
        return x0 + mm * sx

    def Y(mm):
        return TOP + mm * sy

    o = [f'<svg viewBox="0 0 340 {TOP + TALL * W + 52:.0f}" role="img" aria-label="{esc(label)}">',
         f'<rect x="{X(-D / 2):.1f}" y="{Y(0):.1f}" width="{W:.1f}" height="{TALL * W:.1f}" class="conc"/>']
    smallest = min((z["pitch"] for z in g["spiral"]), default=1.0)
    for z in g["spiral"]:
        rs = (g["Di"] + z["bar"]) / 2
        a, b = Y(z["from"]), Y(min(z["to"], cage))
        half = z["pitch"] / 2 * sy if spiral == "true" else max(10, 14 * z["pitch"] / smallest) / 2
        y, side = a, -1
        while y + half <= b + 1e-9:
            cls = "sp" if side < 0 else "spb"
            o.append(f'<line x1="{X(side * rs):.2f}" y1="{y:.2f}" x2="{X(-side * rs):.2f}" y2="{y + half:.2f}" class="{cls}"/>')
            y, side = y + half, -side
    if bars == "core":
        for a, b in g["laps"]:
            o.append(f'<rect x="{X(-g["Di"] / 2):.1f}" y="{Y(a):.1f}" width="{g["Di"] * sx:.1f}" height="{(b - a) * sy:.1f}" class="lap"/>')
        for depth, dc in g["rings"]:
            o.append(f'<line x1="{X(-dc / 2):.1f}" y1="{Y(depth):.1f}" x2="{X(dc / 2):.1f}" y2="{Y(depth):.1f}" class="ring"/>')
        patterns = list(dict.fromkeys(g["lines"]))
        for p, parts in enumerate(patterns):
            for side in (-1, 1):
                for j, (a, b, d) in enumerate(parts):
                    x = side * ((g["Di"] - d) / 2 * (1 - p / max(2, len(patterns))) - (j % 2) * d * 1.6)
                    o.append(f'<line x1="{X(x):.1f}" y1="{Y(a):.1f}" x2="{X(x):.1f}" y2="{Y(b):.1f}" class="bar"/>')
    else:
        runs = sorted({b - a for parts in g["lines"] for a, b, _ in parts}, reverse=True) or [cage]
        for dx, k in ((-38, 0), (38, 0), (0, 0), (-19, 1), (19, 1)):
            run = runs[min(k, len(runs) - 1)]
            o.append(f'<line x1="{x0 + dx * W / 96:.1f}" y1="{Y(0):.1f}" x2="{x0 + dx * W / 96:.1f}" y2="{Y(min(run, cage)):.1f}" class="bar"/>')
        for z in g["zones"]["ring"]:
            for k in range(int(math.floor((z["to"] - z["from"]) / z["spacing"] + 1e-9)) + 1):
                y = Y(z["from"] + k * z["spacing"])
                o.append(f'<line x1="{x0 - 36 * W / 96:.1f}" y1="{y:.1f}" x2="{x0 + 36 * W / 96:.1f}" y2="{y:.1f}" class="ring"/>')
    levels = sorted({0.0, cage, *(v for k, zs in g["zones"].items() if g["computed"][k]
                                   for z in zs for v in (z["from"], min(z["to"], cage)))})
    for mm in levels:
        o.append(f'<line x1="{X(-D / 2) - 14:.1f}" y1="{Y(mm):.1f}" x2="{X(-D / 2):.1f}" y2="{Y(mm):.1f}" class="tick"/>'
                 f'<text x="{X(-D / 2) - 17:.1f}" y="{Y(mm) + 4:.1f}" class="lb" text-anchor="end">{mm / 1000:.2f}</text>')
    for i, cut in enumerate(cuts):
        y = Y(cut["mid"])
        o.append(f'<path d="M{X(-D / 2) - 12:.1f} {y:.1f}h8M{X(D / 2) + 4:.1f} {y:.1f}h8" class="cut"/>'
                 f'<text x="{X(-D / 2) - 15:.1f}" y="{y + 4:.1f}" class="lb" text-anchor="end">{letter(i)}</text>'
                 f'<text x="{X(D / 2) + 15:.1f}" y="{y + 4:.1f}" class="lb">{letter(i)}</text>')
    for z in g["zones"]["longitudinal"] if g["computed"]["longitudinal"] else []:
        mid = (z["from"] + min(z["to"], g["cage"])) / 2
        o.append(f'<text x="{X(D / 2) + 30:.1f}" y="{Y(mid) + 4:.1f}" class="lb">{int(z["count"])}T{num(z["bar"])}</text>')
    for z in g["spiral"]:
        mid = (z["from"] + min(z["to"], g["cage"])) / 2
        o.append(f'<text x="{X(D / 2) + 30:.1f}" y="{Y(mid) + 18:.1f}" class="lb sp-t">T{num(z["bar"])}@{num(z["pitch"])}</text>')
    rings = ", ".join(f'T{num(z["bar"])} @ {z["spacing"] / 1000:.2f} m' for z in g["zones"]["ring"]) if g["computed"]["ring"] else ""
    o.append(f'<text x="{x0:.1f}" y="{Y(cage) + 22:.1f}" class="lb" text-anchor="middle">{esc(g["mark"])}{(" " + DOT + " rings " + rings) if rings else ""}</text>'
             f'<text x="{x0:.1f}" y="{Y(cage) + 38:.1f}" class="lb mut" text-anchor="middle">drawn {TALL:g}{chr(0xD7)} as tall as wide {DOT} vertical {sy / sx:.2f}</text>')
    o.append("</svg>")
    return "".join(o)


def section(g, cut, i):
    """One cross-section: the pile, the spiral and the ring as circles, each longitudinal bar as a dot at its size."""
    R0, cx, cy = 62.0, 80.0, 94.0
    sc = R0 / (g["D"] / 2)
    l, sp, r = cut["l"], cut["s"], cut["r"]
    name = f"{letter(i)}{EN_DASH}{letter(i)}"
    o = [f'<svg viewBox="0 0 160 196" role="img" aria-label="Section {esc(name)}">',
         f'<text x="{cx}" y="18" class="lb" text-anchor="middle">{esc(name)}</text>',
         f'<circle cx="{cx}" cy="{cy}" r="{R0}" class="conc"/>']
    if sp and g["computed"]["spiral"]:
        o.append(f'<circle cx="{cx}" cy="{cy}" r="{(g["Di"] + sp["bar"]) / 2 * sc:.2f}" class="spc"/>')
    if l and g["computed"]["longitudinal"]:
        d, n = l["bar"], int(l["count"])
        if r and g["computed"]["ring"]:
            o.append(f'<circle cx="{cx}" cy="{cy}" r="{(g["Di"] - 2 * d - r["bar"]) / 2 * sc:.2f}" class="ringc"/>')
        for k in range(n):
            a = math.radians(-90 + 360 * k / n)
            rr = (g["Di"] - d) / 2 * sc
            o.append(f'<circle cx="{cx + rr * math.cos(a):.2f}" cy="{cy + rr * math.sin(a):.2f}" r="{max(1.4, d / 2 * sc):.2f}" class="dot"/>')
    words = []
    if l and g["computed"]["longitudinal"]:
        words.append(f'{int(l["count"])}T{num(l["bar"])}')
    if sp and g["computed"]["spiral"]:
        words.append(f'T{num(sp["bar"])}@{num(sp["pitch"])}')
    o.append(f'<text x="{cx}" y="182" class="lb" text-anchor="middle">{esc(f" {DOT} ".join(words))}</text></svg>')
    return "".join(o)


def figure(g, cuts, label, **kw):
    secs = "".join(section(g, c, i) for i, c in enumerate(cuts))
    return f'<div class="fig"><div class="el">{elevation(g, cuts, label, **kw)}</div><div class="secs">{secs}</div></div>'


c = project()
P1, P2 = geometry(c, "P1"), geometry(c, "P2")
broken = project(spiral_to=11000.0)
P2z = geometry(broken, "P2")

# The numbers the page's words cite.
assert P1["lines"].count(((0.0, 12000.0, 25.0), (10500.0, 18000.0, 25.0))) == 10, P1["lines"]
assert P1["lines"].count(((0.0, 11500.0, 25.0),)) == 10, P1["lines"]
assert P1["laps"] == [(10500.0, 12000.0)], P1["laps"]
assert [y for y, _ in P1["rings"]] == [2000.0 * i for i in range(10)], P1["rings"]
assert P1["Di"] == 1026.0 and P2["Di"] == 730.0, (P1["Di"], P2["Di"])
CUTS1, CUTS1Z = sections(P1), sections(P1, per_zone=True)
assert [x["mid"] for x in CUTS1] == [1500.0, 6500.0, 14000.0], CUTS1
assert [x["mid"] for x in CUTS1Z] == [5000.0, 14000.0], CUTS1Z
assert P2z["computed"] == {"longitudinal": True, "spiral": False, "ring": True}, P2z["computed"]
assert [x["mid"] for x in sections(P2z)] == [6000.0], sections(P2z)
Z01 = [i for i in m.schedule(broken)["issues"] if i["rule"] == "Z-01"]
assert len(Z01) == 1, Z01

DRAW = {
    "q1a": figure(P1, CUTS1, "P1, from the core"),
    "q1b": figure(P1, CUTS1, "P1, as the concept page", bars="concept", spiral="concept"),
    "q2a": f'<div class="fig"><div class="el">{elevation(P2, sections(P2), "P2, the spiral at its pitch")}</div></div>',
    "q2b": f'<div class="fig"><div class="el">{elevation(P2, sections(P2), "P2, the spiral schematic", spiral="concept")}</div></div>',
    "q3a": figure(P1, CUTS1, "P1, cut where a section changes"),
    "q3b": figure(P1, CUTS1Z, "P1, cut once per longitudinal zone"),
    "q4a": '<div class="fig empty"><p>P2 لا يُرسم.<br>يظهر خطأ Z-01 في قائمة الأخطاء، ويعود الرسم حين يُصلَح.<br>ويُرسم P1 كاملًا.</p></div>',
    "q4b": figure(P2z, sections(P2z), "P2 with Z-01: what the core computed"),
}



def build():
    """The page: the template with each drawing in its place."""
    page = open(os.path.join(HERE, "template.html"), encoding="utf-8").read()
    for key, svg in DRAW.items():
        page = page.replace("{{" + key + "}}", svg)
    assert "{{" not in page, page[page.index("{{"):page.index("{{") + 40]
    return page


if __name__ == "__main__":
    OUT = sys.argv[2]
    page = build()
    open(OUT, "w", encoding="utf-8", newline="\n").write(page)
    print("written", OUT, len(page))
