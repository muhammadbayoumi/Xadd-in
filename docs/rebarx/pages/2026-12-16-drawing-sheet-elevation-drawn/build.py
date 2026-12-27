"""The drawing sheet's parts and the elevation's details, drawn for the owner (RebarX).

    python -I build.py [<repo> [index.html]]

Every number the page shows is put through `S`, which keeps it in mbi-ask's `Values` (builder/build.py) and writes it in
an element that names its key; `check` reads the finished page back, as mbi-ask's `check` does, and stops the build when
a number on the page differs from its value or stands with nothing tying it to the model. Names that hold digits (a bar
mark such as P1-01, the paper name A1, a question's name Q1, the "1:" of a scale) are written through `N`, which marks
them as names; every mark is asserted against the model's schedule before it is written.

The model is tools/rebarx/pile_model.py, imported as the R2 drawing page imports it. The R2 page's builder
(docs/rebarx/pages/2026-12-14-r2-drawing-drawn/build.py) reads sys.argv at import and still reads the cases' old
"settings" key (the model now calls it "preferences"), so its functions are copied here, each with its line range, and
that one key renamed.
"""
import copy
import html
import importlib.util
import math
import os
import re
import sys
from html.parser import HTMLParser

HERE = os.path.dirname(os.path.abspath(__file__))
ARGS = [a for a in sys.argv[1:] if not a.startswith("--")]
REPO = ARGS[0] if ARGS else os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", ".."))
OUT = ARGS[1] if len(ARGS) > 1 else os.path.join(HERE, "index.html")
SKEL = HERE  # mbi-ask's builder skeleton, copied beside this file: mbi_ask_builder.py and overlap.js

# The model as the owner answered on (#774): the model moves on after each answer (#670 rounded the cut lengths up to
# 25 mm, #669 gave the ring BS 8666's shape 75), and a page records what the owner saw. So the model is read from the
# commit below, through git; the case is example-p1-whole-mm, the lengths to the whole mm as before #670.
MODEL_AT = "03cb6caf406b209f89686ed5b00d0e4d3be6d54e"


def _model_at(sha):
    import subprocess
    import tempfile
    src = subprocess.run(["git", "-C", REPO, "show", f"{sha}:tools/rebarx/pile_model.py"],
                         capture_output=True, check=True).stdout
    with tempfile.TemporaryDirectory() as scratch:
        path = os.path.join(scratch, f"pile_model-{sha[:12]}.py")
        with open(path, "wb") as fh:
            fh.write(src)
        spec = importlib.util.spec_from_file_location("pile_model", path)
        mod = importlib.util.module_from_spec(spec)
        sys.modules["pile_model"] = mod
        spec.loader.exec_module(mod)
    return mod


m = _model_at(MODEL_AT)

_spec = importlib.util.spec_from_file_location("mbi_ask_builder", os.path.join(SKEL, "mbi_ask_builder.py"))
sk = importlib.util.module_from_spec(_spec)
sys.modules["mbi_ask_builder"] = sk          # its dataclasses look their module up there
_spec.loader.exec_module(sk)

EN_DASH, DOT, TIMES, MINUS = chr(0x2013), chr(0x00B7), chr(0x00D7), chr(0x2212)
EM_DASH = chr(0x2014)


def esc(text):
    return html.escape(str(text), quote=True)


# ---- every number through the model -------------------------------------------------------------------------------

V = sk.Values()


def S(key, value, digits=0, tag="span"):
    """The value, kept under `key`, written to `digits` places in an element that names the key."""
    V.put(key, value)
    x = V.get(key)
    text = f"{abs(x):.{digits}f}"
    if x < 0 and float(text) != 0:
        text = MINUS + text
    return f'<{tag} data-key="{key}">{text}</{tag}>'


def N(text, tag="span"):
    """A name that holds digits: a bar mark, a paper size, a question's name."""
    return f'<{tag} data-name="">{esc(text)}</{tag}>'


class Numbers(HTMLParser):
    """mbi-ask's reader (builder/build.py:198-227), with an element marked data-name read as a name; this page carries
    no data-warning element (P3's warnings are written as numbers, each with its key)."""

    def __init__(self):
        super().__init__(convert_charrefs=True)
        self.open, self.found = [], []

    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        self.open.append((tag, attrs.get("data-key"), "data-name" in attrs))

    def handle_endtag(self, tag):
        for i in range(len(self.open) - 1, -1, -1):
            if self.open[i][0] == tag:
                del self.open[i:]
                return

    def handle_data(self, data):
        if any(tag in sk.NOT_READ or name for tag, _, name in self.open):
            return
        key = next((key for _, key, _ in reversed(self.open) if key), None)
        self.found += [(key, x.group()) for x in sk.NUMBER.finditer(data)]


def check(page):
    """mbi-ask's check (builder/build.py:230-262), with names read as names."""
    reader = Numbers()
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


# ---- the model, as the R2 page reads it ---------------------------------------------------------------------------

EXAMPLE = next(c for c in m.cases() if c["id"] == "example-p1-whole-mm")["input"]


def project(spiral_to=12000.0):
    """Copied from the R2 page's build.py:33-41. The example P1, and the BBS page's P2."""
    c = copy.deepcopy(EXAMPLE)
    c["types"].append(dict(mark="P2", diameter=900.0, cover=75.0, cageLength=12000.0, piles=12))
    c["longitudinal"].append({"type": "P2", "from": 0.0, "to": 12000.0, "count": 12, "bar": 20.0})
    c["spiral"].append({"type": "P2", "from": 0.0, "to": spiral_to, "bar": 10.0, "pitch": 150.0})
    c["ring"].append({"type": "P2", "from": 0.0, "to": 12000.0, "bar": 16.0, "spacing": 2000.0})
    c["piles"] += m.grid("Q", "P2", 12, x0=1100.0, y0=2100.0)
    return c


def with_p3(c):
    """The long type of the spec, added in memory: D 800, a 30 m cage, 16T20 to 12 m then 8T20, T10 @100 to 3 m then
    @200, T16 rings @2000. Six piles whose levels hold the cage (cut-off -2.5, toe -32.5)."""
    c["types"].append(dict(mark="P3", diameter=800.0, cover=75.0, cageLength=30000.0, piles=6))
    c["longitudinal"] += [{"type": "P3", "from": 0.0, "to": 12000.0, "count": 16, "bar": 20.0},
                          {"type": "P3", "from": 12000.0, "to": 30000.0, "count": 8, "bar": 20.0}]
    c["spiral"] += [{"type": "P3", "from": 0.0, "to": 3000.0, "bar": 10.0, "pitch": 100.0},
                    {"type": "P3", "from": 3000.0, "to": 30000.0, "bar": 10.0, "pitch": 200.0}]
    c["ring"].append({"type": "P3", "from": 0.0, "to": 30000.0, "bar": 16.0, "spacing": 2000.0})
    c["piles"] += m.grid("T", "P3", 6, x0=1100.0, y0=2200.0, toe=-32.5)
    return c


def geometry(c, mark):
    """Copied from the R2 page's build.py:44-80, c["settings"] read as c["preferences"]."""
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
    for chain in chains:
        parts = []
        for a, b, d in chain:
            n = m.pieces(b - a, stock, k * d)[0]
            step = stock - k * d
            parts += [(a + j * step, b if j == n - 1 else a + j * step + stock, d) for j in range(n)]
        lines.append(tuple(parts))
    laps = sorted({(q[0], p[1]) for parts in lines for p, q in zip(parts, parts[1:]) if q[0] < p[1] - m.TOL})
    sizes_vary = len({z["bar"] for z in zones["longitudinal"]}) > 1
    sizes = m.stretches(groups) if sizes_vary else [[-math.inf, math.inf, zones["longitudinal"][0]["bar"]]]
    rings, last = [], None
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
    return dict(mark=mark, D=D, cage=cage, Di=Di, zones=zones, computed=computed, cover=row["cover"],
                lines=lines if computed["longitudinal"] else [], laps=laps if computed["longitudinal"] else [],
                rings=rings if computed["ring"] else [], spiral=zones["spiral"] if computed["spiral"] else [],
                bars=t["bars"])


def sections(g, per_zone=False):
    """Copied from the R2 page's build.py:83-103: the cross-sections, by the concept page's rule."""
    L, S_, R = ([z for z in g["zones"][k] if g["computed"][k]] for k in ("longitudinal", "spiral", "ring"))
    cage = g["cage"]

    def at(zs, mid):
        return next((z for z in zs if z["from"] <= mid < z["to"]), None)

    if per_zone:
        mids = [(z["from"] + min(z["to"], cage)) / 2 for z in L]
        return [dict(mid=x, l=at(L, x), s=at(S_, x), r=at(R, x)) for x in mids]
    cuts = sorted(x for x in {0.0, *(z["to"] for z in L + S_ + R)} if x < cage)
    out = []
    for i, y in enumerate(cuts):
        mid = (y + (cuts[i + 1] if i + 1 < len(cuts) else cage)) / 2
        l, sp, r = at(L, mid), at(S_, mid), at(R, mid)
        key = (l and l["count"], l and l["bar"], sp and sp["bar"], sp and sp["pitch"], r and r["bar"])
        if not out or out[-1]["key"] != key:
            out.append(dict(key=key, mid=mid, l=l, s=sp, r=r))
    return out


def letter(i):
    return chr(ord("A") + i)


def piece_marks(c, g):
    """Each longitudinal piece (from, to, bar) with its mark in the schedule. longitudinal_bars (pile_model.py:236-245)
    writes a run's full stock bars first and its last bar after, so a piece before a run's last is the first row of
    its run, and the last piece the run's last row."""
    s = c["preferences"]
    zones = g["zones"]["longitudinal"]
    _, chains = m.runs(zones, g["cage"], s)
    rows = [b for b in g["bars"] if b["role"] == "longitudinal"]
    out = []
    for chain in chains:
        for a, b, d in chain:
            mine = [r for r in rows if abs(r["from"] - a) < m.TOL and abs(r["to"] - b) < m.TOL and r["bar"] == d]
            n = m.pieces(b - a, s["stockLength"], s["lapLongitudinal"] * d)[0]
            step = s["stockLength"] - s["lapLongitudinal"] * d
            for j in range(n):
                pa, pb = a + j * step, (b if j == n - 1 else a + j * step + s["stockLength"])
                out.append((pa, pb, d, (mine[0] if j < n - 1 else mine[-1])["mark"]))
    return out


# ---- the numbers ---------------------------------------------------------------------------------------------------

C = with_p3(project())
RESULT = m.schedule(C)
ERRORS = [i for i in RESULT["issues"] if i["severity"] == "Error"]
assert not ERRORS, ERRORS
PREF = C["preferences"]
P1, P2, P3 = (geometry(C, k) for k in ("P1", "P2", "P3"))

# The R2 page's own asserts on P1 (its build.py:221-228), still true.
assert P1["lines"].count(((0.0, 12000.0, 25.0), (10500.0, 18000.0, 25.0))) == 10, P1["lines"]
assert P1["lines"].count(((0.0, 11500.0, 25.0),)) == 10, P1["lines"]
assert P1["laps"] == [(10500.0, 12000.0)], P1["laps"]
assert [y for y, _ in P1["rings"]] == [2000.0 * i for i in range(10)], P1["rings"]
assert P1["Di"] == 1026.0, P1["Di"]
CUTS1 = sections(P1)
assert [x["mid"] for x in CUTS1] == [1500.0, 6500.0, 14000.0], CUTS1
assert (P1["D"], P1["cage"], P2["D"], P2["cage"], P3["D"], P3["cage"]) == (1200, 18000, 900, 12000, 800, 30000)

# Marks, from the schedule.
MARKS1 = piece_marks(C, P1)
ZONE_MARKS = []
for z in P1["zones"]["longitudinal"]:
    mid = (z["from"] + z["to"]) / 2
    ZONE_MARKS.append(sorted({mk for a, b, _, mk in MARKS1 if a < mid < b}))
assert ZONE_MARKS == [["P1-01", "P1-03"], ["P1-02"]], ZONE_MARKS
SPIRAL_MARKS = [[b["mark"] for b in P1["bars"] if b["role"] == "spiral" and b["from"] == z["from"] and b["to"] == z["to"]]
                for z in P1["zones"]["spiral"]]
assert SPIRAL_MARKS == [["P1-04", "P1-05"], ["P1-06", "P1-07"]], SPIRAL_MARKS
RING_MARKS = [b["mark"] for b in P1["bars"] if b["role"] == "ring"]
assert RING_MARKS == ["P1-08"], RING_MARKS
END_TURNS = 1.5 if PREF["spiralEndTurns"] == "OneAndAHalf" else 0.0      # spiral_bars, pile_model.py:270
assert END_TURNS == 1.5

# Levels: every P1 pile's, one value each; the cage hangs from the cut-off.
CUT_OFF = {p["cutOff"] for p in C["piles"] if p["type"] == "P1"}
TOE = {p["toe"] for p in C["piles"] if p["type"] == "P1"}
assert len(CUT_OFF) == 1 and len(TOE) == 1, (CUT_OFF, TOE)
CUT_OFF, TOE = CUT_OFF.pop(), TOE.pop()
assert abs(CUT_OFF - P1["cage"] / 1000 - TOE) < 1e-9, (CUT_OFF, TOE)
LAP_A, LAP_B = P1["laps"][0]
LAP_LEN = LAP_B - LAP_A
assert LAP_LEN == PREF["lapLongitudinal"] * 25.0 == 1500.0, LAP_LEN
N_P1_PILES = sum(1 for p in C["piles"] if p["type"] == "P1")
P3_WARN = [i for i in RESULT["issues"] if i["data"].get("type") == "P3"]
assert [i["rule"] for i in P3_WARN] == ["S-01", "S-01"], P3_WARN
assert not [i for i in RESULT["issues"] if i["data"].get("type") in ("P1", "P2")], RESULT["issues"]

# ---- the sheet: inputs, the session's proposal ---------------------------------------------------------------------

PAPER_W, PAPER_H, BORDER = 841.0, 594.0, 10.0           # A1 landscape, ISO 216
IN_W, IN_H = PAPER_W - 2 * BORDER, PAPER_H - 2 * BORDER
ELEV_W, MID_W = 220.0, 340.0
RIGHT_W = IN_W - ELEV_W - MID_W
TOP_M, BOT_M = 30.0, 20.0                               # mm kept in the elevation block for levels and the scale label
SCALE, SEC_SCALE = 50.0, 20.0                           # concept v20: Elevation 1:50, Sections 1:20
ROOM_A = IN_H - TOP_M - BOT_M                           # the elevation's drawing room, down the block
GAP = 6.0                                               # mm of paper between the two break lines
KEEP_TURNS = 2                                          # spiral turns kept each side of a break
C_W, C_H, C_M = ELEV_W + MID_W, 120.0, 20.0             # option C: the elevation laid along the sheet's width
ROOM_C = C_W - 2 * C_M
TALL = 4.0                                              # ElevationScene.cs:19, the window's picture
assert RIGHT_W == 261.0 and ROOM_A == 524.0 and C_W == 560.0 and ROOM_C == 520.0

BLOCKS = [  # (part, name, x, y, w, h)
    (1, "Elevation", BORDER, BORDER, ELEV_W, IN_H),
    (2, "Sections", BORDER + ELEV_W, BORDER, MID_W, 130.0),
    (3, "Bar schedule", BORDER + ELEV_W, BORDER + 130.0, MID_W, IN_H - 130.0),
    (4, "Bar shapes", BORDER + ELEV_W + MID_W, BORDER, RIGHT_W, 160.0),
    (5, "Notes", BORDER + ELEV_W + MID_W, BORDER + 160.0, RIGHT_W, 194.0),
    (6, "Pile box / key plan", BORDER + ELEV_W + MID_W, BORDER + 354.0, RIGHT_W, 140.0),
    (7, "Title block", BORDER + ELEV_W + MID_W, BORDER + 494.0, RIGHT_W, IN_H - 494.0),
]
for p, _, x, y, w, h in BLOCKS:
    assert x + w <= BORDER + IN_W + 1e-9 and y + h <= BORDER + IN_H + 1e-9, p


def fit_a(g):
    """Option A: 1:50, broken in the longest stretch of uniform bars when the cage is longer than the room."""
    length = g["cage"] / SCALE
    if length <= ROOM_A:
        return dict(width=g["D"] / SCALE, length=length, drawn=length, brk=None, fits=True)
    cuts = sorted({0.0, g["cage"]} | {v for k in ("longitudinal", "spiral") for z in g["zones"][k] for v in (z["from"], z["to"])}
                  | {v for parts in g["lines"] for p in parts for v in p[:2]})
    best = None
    for a, b in zip(cuts, cuts[1:]):
        mid = (a + b) / 2
        lapped = any(sum(1 for p in parts if p[0] < mid < p[1]) > 1 for parts in g["lines"])
        if not lapped and (best is None or b - a > best[1] - best[0]):
            best = (a, b)
    a, b = best
    pitch = next(z["pitch"] for z in g["zones"]["spiral"] if z["from"] <= (a + b) / 2 < z["to"])
    need = g["cage"] - SCALE * (ROOM_A - GAP)
    remove = math.ceil(need / pitch - 1e-9) * pitch
    keep = KEEP_TURNS * pitch
    assert remove <= (b - a) - 2 * keep, (remove, a, b)
    r0 = (a + b) / 2 - remove / 2
    drawn = (g["cage"] - remove) / SCALE + GAP
    assert drawn <= ROOM_A
    return dict(width=g["D"] / SCALE, length=length, drawn=drawn, brk=(r0, r0 + remove, GAP), fits=False,
                stretch=(a, b), remove=remove, pitch=pitch)


FA = {k: fit_a(g) for k, g in (("P1", P1), ("P3", P3))}
assert FA["P1"]["fits"] and FA["P1"]["length"] == 360.0
assert not FA["P3"]["fits"] and FA["P3"]["length"] == 600.0
assert FA["P3"]["stretch"] == (13200.0, 21600.0) and FA["P3"]["remove"] == 4200.0, FA["P3"]
FB = {k: dict(width=ROOM_A / TALL, length=ROOM_A, ex=TALL * g["D"] / g["cage"]) for k, g in (("P1", P1), ("P3", P3))}
FC = {k: dict(width=g["D"] / SCALE, length=g["cage"] / SCALE, fits=g["cage"] / SCALE <= ROOM_C,
              over=max(0.0, g["cage"] / SCALE - ROOM_C)) for k, g in (("P1", P1), ("P3", P3))}
assert FC["P1"]["fits"] and not FC["P3"]["fits"] and FC["P3"]["over"] == 80.0


# ---- drawing a pile ------------------------------------------------------------------------------------------------

def f(x):
    return f"{x:.2f}"


def draw_pile(g, T, su, sw, brk=None, spiral=False, bar_w=0.8, sp_w=0.4, project=False, setback=False):
    """One type's elevation in paper mm: the R2 page's elevation (its build.py:114-149: concrete, spiral at its pitch,
    laps, rings, each bar line's pieces with the next piece moved in by 1.6 bar diameters) drawn at a true scale `su`
    along the cage and `sw` across it, through the transform T(along, across) -> (x, y), with an optional break
    (r0, r1, gap)."""
    D, cage, Di = g["D"], g["cage"], g["Di"]

    def U(d):
        if brk and d >= brk[1] - 1e-9:
            return (d - (brk[1] - brk[0])) * su + brk[2]
        return d * su

    def clip(a, b):
        if not brk:
            return [(a, b)]
        out = []
        if a < brk[0]:
            out.append((a, min(b, brk[0])))
        if b > brk[1]:
            out.append((max(a, brk[1]), b))
        return [(x, y) for x, y in out if y > x]

    def gone(a, b=None):
        b = a if b is None else b
        return bool(brk) and b > brk[0] + 1e-9 and a < brk[1] - 1e-9

    def line(u1, w1, u2, w2, cls, w, extra=""):
        (x1, y1), (x2, y2) = T(u1, w1), T(u2, w2)
        return f'<line x1="{f(x1)}" y1="{f(y1)}" x2="{f(x2)}" y2="{f(y2)}" class="{cls}" stroke-width="{w}"{extra}/>'

    def rect(u1, w1, u2, w2, cls, extra=""):
        (x1, y1), (x2, y2) = T(u1, w1), T(u2, w2)
        return (f'<rect x="{f(min(x1, x2))}" y="{f(min(y1, y2))}" width="{f(abs(x2 - x1))}" height="{f(abs(y2 - y1))}"'
                f' class="{cls}"{extra}/>')

    o = []
    for a, b in clip(0.0, cage):
        o.append(rect(U(a), -D / 2 * sw, U(b), D / 2 * sw, "conc"))
    if setback:
        o.append(rect(U(cage), -D / 2 * sw, U(cage) + 6, D / 2 * sw, "later", ' stroke-dasharray="3 2" stroke-width="1"'))
    if spiral:
        for z in g["spiral"]:
            rs = (Di + z["bar"]) / 2
            y, side, half = z["from"], -1, z["pitch"] / 2
            while y + half <= min(z["to"], cage) + 1e-9:
                if not gone(y, y + half):
                    o.append(line(U(y), side * rs * sw, U(y + half), -side * rs * sw, "sp" if side < 0 else "spb", sp_w))
                y, side = y + half, -side
    for a, b in g["laps"]:
        for x, y in clip(a, b):
            o.append(rect(U(x), -Di / 2 * sw, U(y), Di / 2 * sw, "lap"))
    for depth, dc in g["rings"]:
        if not gone(depth):
            o.append(line(U(depth), -dc / 2 * sw, U(depth), dc / 2 * sw, "ring", bar_w))
    patterns = list(dict.fromkeys(g["lines"]))
    for p, parts in enumerate(patterns):
        for side in (-1, 1):
            for j, (a, b, d) in enumerate(parts):
                x = side * ((Di - d) / 2 * (1 - p / max(2, len(patterns))) - (j % 2) * d * 1.6)
                for u, v in clip(a, b):
                    o.append(line(U(u), x * sw, U(v), x * sw, "bar", bar_w))
                if project and j == 0 and a == 0.0:
                    o.append(line(U(0) - 10, x * sw, U(0), x * sw, "later", bar_w, ' stroke-dasharray="3 2"'))
    if brk:
        h = D / 2 * sw + 3
        for u in (U(brk[0]), U(brk[0]) + brk[2]):
            pts = [T(u, -h), T(u, -h * 0.25), T(u - 1.6, -h * 0.1), T(u + 1.6, h * 0.1), T(u, h * 0.25), T(u, h)]
            o.append('<polyline points="' + " ".join(f"{f(x)},{f(y)}" for x, y in pts) + '" class="brk" stroke-width="1.2" fill="none"/>')
    return "".join(o), U


# ---- section 1: the sheet's parts ----------------------------------------------------------------------------------

def sheet_svg():
    o = [f'<svg viewBox="0 0 {PAPER_W:g} {PAPER_H + 30:g}" role="img" aria-label="A1 sheet, the parts" font-size="10">',
         f'<rect x="0" y="0" width="{PAPER_W:g}" height="{PAPER_H:g}" class="frame" stroke-width="1"/>',
         f'<rect x="{BORDER:g}" y="{BORDER:g}" width="{IN_W:g}" height="{IN_H:g}" class="frame" stroke-width="1.6"/>']
    for p, name, x, y, w, h in BLOCKS:
        o.append(f'<rect x="{x:g}" y="{y:g}" width="{w:g}" height="{h:g}" class="blk{" rec" if p == 1 else ""}"/>')
        o.append(f'<text x="{x + 6:g}" y="{y + 14:g}" font-weight="700">({S(f"part.{p}", p, tag="tspan")}) {esc(name)}</text>')
        o.append(f'<text x="{x + w - 6:g}" y="{y + 14:g}" text-anchor="end" font-size="8" class="mut">'
                 f'{S(f"blk.{p}.w", w, tag="tspan")} {TIMES} {S(f"blk.{p}.h", h, tag="tspan")}</text>')
    # (1) P1 at 1:50, its cuts.
    _, _, x, y, w, h = BLOCKS[0]
    cx, top = x + w / 2, y + TOP_M
    body, U = draw_pile(P1, lambda u, v: (cx + v, top + u), 1 / SCALE, 1 / SCALE, bar_w=0.5)
    o.append(body)
    for i, cut in enumerate(CUTS1):
        yy = top + cut["mid"] / SCALE
        o.append(f'<path d="M{f(cx - 22)} {f(yy)}h7M{f(cx + 15)} {f(yy)}h7" class="cut" stroke-width="1.4"/>')
    o.append(f'<rect x="{x + 4:g}" y="{top:g}" width="{w - 8:g}" height="{ROOM_A:g}" class="room"/>')
    # (2) the sections at 1:20.
    _, _, x, y, w, h = BLOCKS[1]
    for i, cut in enumerate(CUTS1):
        sx, sy = x + 60 + i * 110, y + 76
        R = P1["D"] / 2 / SEC_SCALE
        o.append(f'<circle cx="{f(sx)}" cy="{f(sy)}" r="{f(R)}" class="conc"/>')
        d, n = cut["l"]["bar"], int(cut["l"]["count"])
        rr = (P1["Di"] - d) / 2 / SEC_SCALE
        for k in range(n):
            a = math.radians(-90 + 360 * k / n)
            o.append(f'<circle cx="{f(sx + rr * math.cos(a))}" cy="{f(sy + rr * math.sin(a))}" r="0.9" class="dot"/>')
        o.append(f'<text x="{f(sx)}" y="{f(y + h - 4)}" text-anchor="middle" font-size="9">{letter(i)}{EN_DASH}{letter(i)}</text>')
    # (3) the schedule's columns, a row per bar of P1.
    _, _, x, y, w, h = BLOCKS[2]
    cols = [("Mark", 0), ("Bar", 50), ("Shape", 90), ("Length", 140), ("No. each", 210), ("Total", 275)]
    for name, dx in cols:
        o.append(f'<text x="{x + 6 + dx:g}" y="{y + 44:g}" font-size="8" font-weight="700">{name}</text>')
    for r in range(len(P1["bars"]) + 1):
        o.append(f'<line x1="{x + 4:g}" y1="{y + 50 + 14 * r:g}" x2="{x + w - 4:g}" y2="{y + 50 + 14 * r:g}" class="faint" stroke-width="1"/>')
    # (4) the shapes: 00, 77, the ring.
    _, _, x, y, w, h = BLOCKS[3]
    o.append(f'<line x1="{x + 16:g}" y1="{y + 80:g}" x2="{x + 76:g}" y2="{y + 80:g}" class="bar" stroke-width="2"/>')
    for k in range(6):
        o.append(f'<line x1="{x + 104:g}" y1="{y + 50 + 10 * k:g}" x2="{x + 154:g}" y2="{y + 55 + 10 * k:g}" class="sp" stroke-width="1.2"/>')
    o.append(f'<circle cx="{x + 210:g}" cy="{y + 80:g}" r="26" fill="none" class="ring" stroke-width="2"/>')
    for label, dx in ((N("00", "tspan") + " straight", 46), (N("77", "tspan") + " helix", 129), ("ring", 210)):
        o.append(f'<text x="{x + dx:g}" y="{y + h - 14:g}" text-anchor="middle" font-size="8">{label}</text>')
    # (5) notes: lines.
    _, _, x, y, w, h = BLOCKS[4]
    for r in range(6):
        o.append(f'<line x1="{x + 8:g}" y1="{y + 40 + 22 * r:g}" x2="{x + w - 8:g}" y2="{y + 40 + 22 * r:g}" class="faint" stroke-width="1"/>')
    # (6) the key plan: P1's piles from the piles table.
    _, _, x, y, w, h = BLOCKS[5]
    ps = [p for p in C["piles"] if p["type"] == "P1"]
    xs, ys = [p["x"] for p in ps], [p["y"] for p in ps]
    k = min((w - 40) / (max(xs) - min(xs)), (h - 50) / (max(ys) - min(ys)))
    for p in ps:
        o.append(f'<circle cx="{f(x + 20 + (p["x"] - min(xs)) * k)}" cy="{f(y + h - 14 - (p["y"] - min(ys)) * k)}" r="3" class="dot"/>')
    # (7) the title block's fields.
    _, _, x, y, w, h = BLOCKS[6]
    fields = ["Project", "Drawing", "Scale", "Paper", "Date", "No."]
    cw, rh = w / 3, (h - 22) / 2
    for i, name in enumerate(fields):
        fx, fy = x + (i % 3) * cw, y + 22 + (i // 3) * rh
        o.append(f'<rect x="{f(fx)}" y="{f(fy)}" width="{f(cw)}" height="{f(rh)}" fill="none" class="faint" stroke="currentColor" stroke-width="1"/>')
        o.append(f'<text x="{f(fx + 4)}" y="{f(fy + 10)}" font-size="7" class="mut">{name}</text>')
    o.append(f'<text x="{PAPER_W:g}" y="{PAPER_H + 20:g}" text-anchor="end" font-size="10" class="mut">{N("A1", "tspan")} {DOT} '
             f'{S("paper.w", PAPER_W, tag="tspan")} {TIMES} {S("paper.h", PAPER_H, tag="tspan")} {DOT} border '
             f'{S("paper.border", BORDER, tag="tspan")}</text>')
    o.append(f'<text x="0" y="{PAPER_H + 20:g}" font-size="10" class="mut">{N("P1", "tspan")} at {N("1:", "tspan")}{S("scale.elev", SCALE, tag="tspan")}, '
             f'sections at {N("1:", "tspan")}{S("scale.sec", SEC_SCALE, tag="tspan")}</text>')
    o.append("</svg>")
    return "".join(o)


PART_WORDS = {
    1: "الواجهة (Elevation) بارتفاع اللوحة كله، على اليسار، وعليها علامات القطاعات.",
    2: "القطاعات العرضية صفًّا بجانب الواجهة.",
    3: "جدول الأسياخ: Mark وBar وShape وLength وNo. each وTotal.",
    4: "أشكال الأسياخ: المستقيم (00) والحلزون (77) والحلقة.",
    5: "الملاحظات: الغطاء، والوصلات، ولفات الطرفين، والخرسانة.",
    6: "صندوق الخوازيق / المسقط المفتاحي: أيّ الخوازيق من هذا النوع، من جدول الخوازيق.",
    7: "جدول العنوان أسفل اليمين: Project وDrawing وScale وPaper وDate وNo.",
}


def parts_list():
    out = []
    for p, name, x, y, w, h in BLOCKS:
        words = esc(PART_WORDS[p]).replace("(00)", f'({N("00")})').replace("(77)", f'({N("77")})')
        out.append(f'<li><span class="n">{S(f"part.{p}", p)}</span><b><bdi class="en">{esc(name)}</bdi></b> '
                   f'(<bdi class="en">{S(f"blk.{p}.w", w)} {TIMES} {S(f"blk.{p}.h", h)}</bdi> مم): {words}</li>')
    return "".join(out)


# ---- section 2: the long cage --------------------------------------------------------------------------------------

def block_v(o, bx, by, g, mark, fit, kind):
    """One elevation block, upright, with a pile drawn in it."""
    o.append(f'<rect x="{bx:g}" y="{by:g}" width="{ELEV_W:g}" height="{IN_H:g}" class="blk"/>')
    o.append(f'<rect x="{bx + 4:g}" y="{by + TOP_M:g}" width="{ELEV_W - 8:g}" height="{ROOM_A:g}" class="room"/>')
    cx, top = bx + ELEV_W / 2, by + TOP_M
    if kind == "A":
        su = sw = 1 / SCALE
        brk = fit["brk"]
    else:
        su, sw, brk = ROOM_A / g["cage"], fit["width"] / g["D"], None
    body, U = draw_pile(g, lambda u, v: (cx + v, top + u), su, sw, brk=brk, bar_w=0.6)
    o.append(body)
    scale = (N("1:", "tspan") + S(f"{kind}.scale", SCALE, tag="tspan")) if kind == "A" else "NTS"
    o.append(f'<text x="{bx:g}" y="{by - 10:g}" font-size="18" font-weight="700">{N(mark, "tspan")}</text>')
    o.append(f'<text x="{bx + ELEV_W:g}" y="{by - 10:g}" font-size="16" text-anchor="end">{scale}</text>')
    end = U(g["cage"])
    xd = cx + g["D"] / 2 * sw + 10
    o.append(f'<path d="M{f(xd)} {f(top)}V{f(top + end)}M{f(xd - 4)} {f(top)}h8M{f(xd - 4)} {f(top + end)}h8" class="dim" stroke-width="1"/>')
    o.append(f'<text x="{f(xd + 16)}" y="{f(top + end / 2)}" font-size="16" class="dimt" text-anchor="middle" '
             f'transform="rotate(-90 {f(xd + 16)} {f(top + end / 2)})">{S(f"cage.{mark}", g["cage"], tag="tspan")}</text>')


def fit_svg_v(kind):
    o = [f'<svg viewBox="0 0 {2 * ELEV_W + 30:g} {IN_H + 50:g}" role="img" aria-label="Option {kind}: P1 and P3 in the elevation block">']
    for i, (mark, g) in enumerate((("P1", P1), ("P3", P3))):
        block_v(o, 10 + i * (ELEV_W + 10), 40, g, mark, (FA if kind == "A" else FB)[mark], kind)
    o.append("</svg>")
    return "".join(o)


def fit_svg_c():
    W = 30 + FC["P3"]["length"] + 40
    o = [f'<svg viewBox="0 0 {W:g} {2 * C_H + 100:g}" role="img" aria-label="Option C: P1 and P3 laid along the sheet">']
    for i, (mark, g) in enumerate((("P1", P1), ("P3", P3))):
        bx, by = 10.0, 40 + i * (C_H + 50)
        o.append(f'<rect x="{bx:g}" y="{by:g}" width="{C_W:g}" height="{C_H:g}" class="blk"/>')
        o.append(f'<rect x="{bx + C_M:g}" y="{by + 4:g}" width="{ROOM_C:g}" height="{C_H - 8:g}" class="room"/>')
        x0, cy = bx + C_M, by + C_H / 2 - 10
        if FC[mark]["over"]:
            o.append(f'<rect x="{bx + C_W:g}" y="{by:g}" width="{f(x0 + FC[mark]["length"] - bx - C_W + 6)}" height="{C_H:g}" class="over"/>')
        body, U = draw_pile(g, lambda u, v: (x0 + u, cy + v), 1 / SCALE, 1 / SCALE, bar_w=0.6)
        o.append(body)
        o.append(f'<text x="{bx:g}" y="{by - 10:g}" font-size="18" font-weight="700">{N(mark, "tspan")}</text>')
        o.append(f'<text x="{bx + C_W:g}" y="{by - 10:g}" font-size="16" text-anchor="end">{N("1:", "tspan")}{S("C.scale", SCALE, tag="tspan")}</text>')
        yd = cy + g["D"] / 2 / SCALE + 12
        end = x0 + U(g["cage"])
        o.append(f'<path d="M{f(x0)} {f(yd)}H{f(end)}M{f(x0)} {f(yd - 4)}v8M{f(end)} {f(yd - 4)}v8" class="dim" stroke-width="1"/>')
        o.append(f'<text x="{f((x0 + end) / 2)}" y="{f(yd + 20)}" font-size="16" class="dimt" text-anchor="middle">'
                 f'{S(f"cage.{mark}", g["cage"], tag="tspan")}</text>')
        if FC[mark]["over"]:
            o.append(f'<text x="{f(bx + C_W + 4)}" y="{f(by + C_H - 8)}" font-size="13" class="warnt">+{S("C.P3.over", FC[mark]["over"], tag="tspan")}</text>')
    o.append("</svg>")
    return "".join(o)


def yes(ok, broken=False):
    if broken:
        return '<span class="no">لا، يُقطع</span>'
    return '<span class="yes">نعم</span>' if ok else '<span class="no">لا</span>'


def fit_table(kind):
    rows = []
    for mark in ("P1", "P3"):
        if kind == "A":
            a = FA[mark]
            length = S(f"A.{mark}.length", a["length"])
            if a["brk"]:
                length += f"، بعد القطع {S('A.P3.drawn', a['drawn'])}"
            cells = [S(f"A.{mark}.width", a["width"]), length, S("A.room", ROOM_A) + f" من {S('A.block', IN_H)}",
                     yes(a["fits"], broken=not a["fits"]), f'{N("1:")}{S("A.scale", SCALE)}']
        elif kind == "B":
            b = FB[mark]
            cells = [S(f"B.{mark}.width", b["width"]), S(f"B.{mark}.length", b["length"]),
                     S("B.room", ROOM_A) + f" من {S('B.block', IN_H)}", yes(True),
                     f'NTS، الرأسي {S(f"B.{mark}.ex", b["ex"], 2)}']
        else:
            c_ = FC[mark]
            cells = [S(f"C.{mark}.width", c_["width"]), S(f"C.{mark}.length", c_["length"]),
                     S("C.room", ROOM_C) + f" من {S('C.block', C_W)}", yes(c_["fits"]), f'{N("1:")}{S("C.scale", SCALE)}']
        rows.append(f"<tr><td>{N(mark)}</td>" + "".join(f"<td>{x}</td>" for x in cells) + "</tr>")
    head = ("<tr><th>النوع</th><th>العرض المرسوم (مم)</th><th>الطول المرسوم (مم)</th><th>مكان الرسم من الكتلة (مم)</th>"
            "<th>يدخل؟</th><th>المقياس</th></tr>")
    return f'<div style="overflow-x:auto"><table class="t">{head}{"".join(rows)}</table></div>'


def fit_options():
    a3 = FA["P3"]
    r0, r1, _ = a3["brk"]
    A = (f'<div class="recd"><h4>أ. بمقياس <bdi class="en">{N("1:")}{S("A.scale", SCALE)}</bdi>، ويُقطع القفص حيث يلزم <span class="rec">(موصى به)</span></h4>'
         f'<p>العرض والطول بمقياس <bdi class="en">{N("1:")}{S("A.scale", SCALE)}</bdi>. إن كان القفص أطول من مكان الرسم يُقطع بخطَّي قطع قياسيين داخل أطول جزء '
         f'أسياخه متماثلة (بلا وصلة ولا تغيّر)، وتبقى لفتان من الحلزون على كل جانب، ويكتب البُعد الطول الحقيقي.</p>'
         f'<p>في {N("P3")} أطول جزء متماثل من {S("A.P3.s0", a3["stretch"][0])} إلى {S("A.P3.s1", a3["stretch"][1])} مم، '
         f'ويُحذف منه {S("A.P3.remove", a3["remove"])} مم (من {S("A.P3.r0", r0)} إلى {S("A.P3.r1", r1)})، '
         f'مضاعف خطوة الحلزون هناك ({S("A.P3.pitch", a3["pitch"])})، وبين خطَّي القطع {S("A.gap", GAP)} مم على الورق.</p>'
         f'<p class="pro"><b>السبب:</b> اللوحة التنفيذية تُقرأ بالمقياس، فالأسياخ والوصلات في مواضعها. وقطع جزء متماثل لا يُضيّع شيئًا لأن البُعد يحمل الطول.</p>'
         f'<p class="spec">المصدر: توصية هذه الجلسة، متسقة مع <cite>concept v20: «Elevation 1:50, Sections 1:20»</cite>.</p>'
         f'<div class="fig">{fit_svg_v("A")}</div>{fit_table("A")}</div>')
    B = (f'<div><h4>ب. بلا مقياس (NTS)، صورة النافذة</h4>'
         f'<p>العرض مكبَّر كما في <code>ElevationScene.Exaggeration</code>: القفص يُرسم بطول {S("B.tall", TALL)} أمثال عرضه أيًّا كان طوله، '
         f'فيملأ مكان الرسم ({S("B.room", ROOM_A)} مم) والعرض {S("B.P1.width", FB["P1"]["width"])} مم. يدخل أي طول، ولا يُقرأ طول إلا من البُعد، ويُكتب "NTS".</p>'
         f'<p class="con">ضد: لا يُقاس على الرسم؛ مقياسه الرأسي يتغير من نوع لآخر ({S("B.P1.ex", FB["P1"]["ex"], 2)} في {N("P1")} و{S("B.P3.ex", FB["P3"]["ex"], 2)} في {N("P3")}).</p>'
         f'<p class="spec">المصدر: الكود اليوم <cite><code>modules/rebarx/mbi.rebarx.ui/Drawing/ElevationScene.cs</code>، #310 issuecomment-7690083367</cite>. يعيد استعمال مشهد النافذة كما هو.</p>'
         f'<div class="fig">{fit_svg_v("B")}</div>{fit_table("B")}</div>')
    C_ = (f'<div><h4>ج. بمقياس <bdi class="en">{N("1:")}{S("C.scale", SCALE)}</bdi>، أفقيًا بعرض اللوحة</h4>'
          f'<p>الواجهة ممدودة على عرض اللوحة في كتلة {S("C.block", C_W)} {TIMES} {S("C.h", C_H)} مم، ومكان الرسم {S("C.room", ROOM_C)} مم. '
          f'{N("P1")} ({S("C.P1.length", FC["P1"]["length"])}) يدخل، و{N("P3")} ({S("C.P3.length", FC["P3"]["length"])}) يزيد {S("C.P3.over", FC["P3"]["over"])} مم فلا يدخل إلا مقطوعًا.</p>'
          f'<p class="con">ضد: لا يكسب طولًا عن «أ» ({S("C.room", ROOM_C)} مقابل {S("A.room", ROOM_A)})، ويأخذ عرض الجدول والقطاعات.</p>'
          f'<div class="fig">{fit_svg_c()}</div>{fit_table("C")}</div>')
    return A + B + C_


# ---- section 3: the elevation's details ----------------------------------------------------------------------------

DETAILS = [  # (n, Arabic words, status, source)
    (1, "حدود خرسانة الخازوق بعرضها المرسوم", "go", "نوع الخازوق في النموذج"),
    (2, "المناسيب بعلامات منسوب: Cut-off وToe، من خوازيق P1 بالمتر وثلاث خانات عشرية", "go", "جدول الخوازيق، #310 issuecomment-7747486697"),
    (3, "بطن الهامة وأعلاها، متقطعان", "wait", "#344"),
    (4, "سلسلة أبعاد مناطق الأسياخ الطولية (مم) والطول الكلي للقفص", "go", "مناطق الأسياخ الطولية في النموذج"),
    (5, "الوصلات: كل وصلة سيخان متجاوران، وطولها ومنسوبها", "go", "pile_model.lap_spacing، lapLongitudinal"),
    (6, "اسم الأسياخ الطولية في كل منطقة مع علامة السيخ", "go", "جدول الثني (schedule)"),
    (7, "الحلزون في كل منطقة بقطره وخطوته ومداه، ولفات الطرفين", "go", "spiralEndTurns؛ ACI 318-19 §25.7.3.4"),
    (8, "الحلقات: كل حلقة خطًّا، واسمها مرة واحدة مع علامتها", "go", "pile_model.ring_positions"),
    (9, "علامات القطاعات A–A وB–B… عند قطوع النموذج", "go", "sections() في صفحة R2، قاعدة صفحة المفهوم"),
    (10, "بُعد الغطاء على وجه واحد", "go", "غطاء النوع في النموذج"),
    (11, "بروز الأسياخ فوق Cut-off (P) وارتداد الطرف السفلي، متقطعان", "wait", "#344"),
    (12, "اسم المقياس تحت الرسم: ELEVATION · 1:50", "go", "concept v20"),
]


def marker(n, x, y):
    return (f'<circle cx="{f(x)}" cy="{f(y - 1.2)}" r="2.3" class="num" stroke-width="1"/>'
            f'<text x="{f(x)}" y="{f(y)}" font-size="2.8" text-anchor="middle" class="numt">{S(f"detail.{n}", n, tag="tspan")}</text>')


def detail_svg():
    g = P1
    X0, Y0 = 100.0, 50.0
    s = 1 / SCALE

    def Y(d):
        return Y0 + d * s

    half = g["D"] / 2 * s
    L, R = X0 - half, X0 + half
    o = ['<svg viewBox="0 0 220 452" role="img" aria-label="P1 elevation at 1:50, details numbered" font-size="3.4">']
    # (3) the cap, later.
    o.append(f'<rect x="{X0 - 30:g}" y="30" width="60" height="14" class="later" stroke-dasharray="4 3" stroke-width="1"/>')
    body, _ = draw_pile(g, lambda u, v: (X0 + v, Y0 + u), s, s, spiral=True, bar_w=1.1, sp_w=0.45, project=True, setback=True)
    o.append(body)
    # (2) levels.
    for key, d, word, lvl in (("lvl.cut", 0.0, "CUT-OFF", CUT_OFF), ("lvl.toe", g["cage"], "TOE", TOE)):
        y = Y(d)
        o.append(f'<line x1="28" y1="{f(y)}" x2="{f(L)}" y2="{f(y)}" class="tick" stroke-width="1"/>'
                 f'<path d="M{f(L - 4)} {f(y - 2.4)}h4l-2 2.4z" fill="currentColor" class="tick"/>'
                 f'<text x="36" y="{f(y - 1.2)}">{word} {S(key, lvl, 3, tag="tspan")}</text>')
        o.append(marker(2, 31, y - 1.2))
    # (4) the dimension chains: zones at x 70, the cage at x 58.
    zs = g["zones"]["longitudinal"]
    for xd, spans, keyp in ((70.0, [(z["from"], z["to"]) for z in zs], "zone"), (58.0, [(0.0, g["cage"])], "cage")):
        for i, (a, b) in enumerate(spans):
            o.append(f'<path d="M{xd:g} {f(Y(a))}V{f(Y(b))}M{xd - 1.5:g} {f(Y(a) + 1.5)}l3 -3M{xd - 1.5:g} {f(Y(b) + 1.5)}l3 -3" class="dim" stroke-width="0.9"/>')
            key = f"P1.zone{i + 1}.len" if keyp == "zone" else "cage.P1"
            ym = (Y(a) + Y(b)) / 2
            o.append(f'<text x="{xd - 1.2:g}" y="{f(ym)}" class="dimt" text-anchor="middle" transform="rotate(-90 {xd - 1.2:g} {f(ym)})">'
                     f'{S(key, b - a, tag="tspan")}</text>')
    for d in sorted({0.0, g["cage"], *(z["to"] for z in zs)}):
        o.append(f'<line x1="56" y1="{f(Y(d))}" x2="{f(L - 1)}" y2="{f(Y(d))}" class="tick" stroke-width="0.5"/>')
    o.append(marker(4, 63, Y((zs[0]["from"] + zs[0]["to"]) / 2) + 1))
    # (5) the lap: its dimension at x 80, its words on the right.
    o.append(f'<path d="M80 {f(Y(LAP_A))}V{f(Y(LAP_B))}M78.5 {f(Y(LAP_A) + 1.5)}l3 -3M78.5 {f(Y(LAP_B) + 1.5)}l3 -3" class="dim" stroke-width="0.9"/>')
    ym = (Y(LAP_A) + Y(LAP_B)) / 2
    o.append(f'<text x="78.8" y="{f(ym)}" class="dimt" text-anchor="middle" transform="rotate(-90 78.8 {f(ym)})">{S("P1.lap.len", LAP_LEN, tag="tspan")}</text>')
    RX, MX = 132.0, 128.0

    def label(n, y, text, cls="", lead=None):
        out = marker(n, MX, y)
        out += f'<text x="{RX:g}" y="{f(y)}"{(" class=" + chr(34) + cls + chr(34)) if cls else ""}>{text}</text>'
        if lead is not None:
            out += f'<path d="M{f(lead[0])} {f(lead[1])}L{MX - 2.6:g} {f(y - 1.2)}" class="tick" stroke-width="0.6" fill="none"/>'
        return out

    o.append(label(5, ym + 1, f'LAP {S("P1.lap.len", LAP_LEN, tag="tspan")} {DOT} '
                   f'{S("P1.lap.top", CUT_OFF - LAP_A / 1000, 3, tag="tspan")} to {S("P1.lap.bot", CUT_OFF - LAP_B / 1000, 3, tag="tspan")}',
                   lead=(R, ym)))
    # (6) the longitudinal bars, a call-out per zone.
    for i, z in enumerate(zs):
        mid = (z["from"] + z["to"]) / 2
        o.append(label(6, Y(mid) + 1, f'{S(f"P1.zone{i + 1}.count", z["count"], tag="tspan")} T{S("P1.long.bar", z["bar"], tag="tspan")} '
                       f'{EM_DASH} {N(", ".join(ZONE_MARKS[i]), "tspan")}', lead=(R - 1, Y(mid))))
    # (7) the spiral, a call-out per zone, and the end turns.
    for i, z in enumerate(g["zones"]["spiral"]):
        mid = (z["from"] + z["to"]) / 2
        o.append(label(7, Y(mid) + 1, f'T{S("P1.sp.bar", z["bar"], tag="tspan")} @ {S(f"P1.sp{i + 1}.pitch", z["pitch"], tag="tspan")} '
                       f'{DOT} {S(f"P1.sp{i + 1}.from", z["from"], tag="tspan")}{EN_DASH}{S(f"P1.sp{i + 1}.to", z["to"], tag="tspan")} '
                       f'{DOT} {N(", ".join(SPIRAL_MARKS[i]), "tspan")}', cls="sp-t", lead=(R - 1, Y(mid))))
    top_sp = (g["zones"]["spiral"][0]["from"] + g["zones"]["spiral"][0]["to"]) / 2
    o.append(f'<text x="{RX:g}" y="{f(Y(top_sp) + 5.6)}" class="sp-t">+{S("P1.endturns", END_TURNS, 1, tag="tspan")} end turns at top</text>')
    o.append(f'<text x="{RX:g}" y="{f(Y(g["cage"]) - 6)}" class="sp-t">+{S("P1.endturns", END_TURNS, 1, tag="tspan")} end turns at bottom</text>')
    # (8) the rings, labelled once.
    rz = g["zones"]["ring"][0]
    ring_at = g["rings"][4][0]
    o.append(label(8, Y(ring_at) - 10, f'T{S("P1.ring.bar", rz["bar"], tag="tspan")} @ {S("P1.ring.spacing", rz["spacing"], tag="tspan")} '
                   f'{DOT} {N(", ".join(RING_MARKS), "tspan")}', cls="ring-t", lead=(R - 1, Y(ring_at))))
    # (9) the section cuts.
    for i, cut in enumerate(CUTS1):
        y = Y(cut["mid"])
        o.append(f'<path d="M{f(L - 5)} {f(y)}h4M{f(R + 1)} {f(y)}h4" class="cut" stroke-width="1.6"/>'
                 f'<text x="{f(L - 6)}" y="{f(y + 1.2)}" text-anchor="end" font-weight="700">{letter(i)}</text>'
                 f'<text x="{f(R + 6)}" y="{f(y + 1.2)}" font-weight="700">{letter(i)}</text>')
    o.append(marker(9, L - 12, Y(CUTS1[0]["mid"]) + 1.2))
    # (10) the cover, at the left face, near the bottom.
    yc = Y(g["cage"] - 750)
    sp_out = (g["Di"] / 2 + g["zones"]["spiral"][-1]["bar"]) * s
    o.append(f'<path d="M{f(L)} {f(yc)}H{f(X0 - sp_out)}M{f(L - 4)} {f(yc)}H{f(L)}" class="dim" stroke-width="0.9"/>'
             f'<text x="{f(L - 3)}" y="{f(yc + 1.2)}" class="dimt" text-anchor="end">{S("P1.cover", g["cover"], tag="tspan")}</text>')
    o.append(marker(10, L - 10, yc + 1.2))
    # (11) the projection and the toe setback, later; (3)'s words.
    o.append(label(3, 38, "PILE CAP, soffit and top (later)", cls="mut"))
    o.append(label(11, 47.5, "P, bars above cut-off (later)", cls="mut"))
    o.append(f'<text x="{RX:g}" y="{f(Y(g["cage"]) + 5)}" class="mut">toe setback (later)</text>')
    # (1) the width, under the toe.
    yw = Y(g["cage"]) + 12
    o.append(f'<path d="M{f(L)} {f(yw)}H{f(R)}M{f(L)} {f(yw - 2)}v4M{f(R)} {f(yw - 2)}v4" class="dim" stroke-width="0.9"/>'
             f'<text x="{X0:g}" y="{f(yw + 5)}" class="dimt" text-anchor="middle">{S("D.P1", g["D"], tag="tspan")}</text>')
    o.append(marker(1, L - 6, yw + 5))
    # (12) the scale label.
    o.append(f'<text x="{X0:g}" y="444" text-anchor="middle" font-weight="700">ELEVATION {DOT} {N("1:", "tspan")}{S("scale.elev", SCALE, tag="tspan")}</text>')
    o.append(marker(12, X0 - 22, 444))
    o.append("</svg>")
    return "".join(o)


def detail_list():
    out = []
    for n, words, status, source in DETAILS:
        tag = '<span class="tag go">مقترح</span>' if status == "go" else '<span class="tag wait">لاحقًا</span>'
        w = esc(words)
        w = w.replace("ELEVATION · 1:50", f'<bdi class="en">ELEVATION {DOT} {N("1:")}{S("scale.elev", SCALE)}</bdi>')
        w = w.replace("P1", f'{N("P1")}')
        extra = ""
        if n == 1:
            extra = f': D {S("D.P1", P1["D"])} مم، مرسومًا {S("P1.drawn.w", P1["D"] / SCALE, 0)} مم.'
        elif n == 2:
            extra = f': Cut-off {S("lvl.cut", CUT_OFF, 3)}، Toe {S("lvl.toe", TOE, 3)}.'
        elif n == 4:
            zl = P1["zones"]["longitudinal"]
            extra = (f': {S("P1.zone1.len", zl[0]["to"] - zl[0]["from"])} و{S("P1.zone2.len", zl[1]["to"] - zl[1]["from"])}، والطول الكلي {S("cage.P1", P1["cage"])}.')
        elif n == 5:
            extra = (f': {S("P1.lap.len", LAP_LEN)} مم، من {S("P1.lap.top", CUT_OFF - LAP_A / 1000, 3)} إلى {S("P1.lap.bot", CUT_OFF - LAP_B / 1000, 3)}.')
        elif n == 7:
            extra = f': +{S("P1.endturns", END_TURNS, 1)} لفة عند كل طرف.'
        elif n == 8:
            extra = f': {S("P1.rings.n", len(P1["rings"]))} حلقة.'
        elif n == 10:
            extra = f': {S("P1.cover", P1["cover"])} مم.'
        out.append(f'<li><span class="n">{S(f"detail.{n}", n)}</span>{tag}{w}{extra} <cite>{esc(source)}</cite></li>')
    return "".join(out)


assert [z["to"] - z["from"] for z in P1["zones"]["longitudinal"]] == [10000.0, 8000.0]


def questions():
    return "".join(f'<li><span class="tag go">{N(q)}</span>{w}</li>' for q, w in (
        ("Q1", "أجزاء اللوحة (القسم الأول): أقبلها كما هي، أم أغيّر فيها؟"),
        ("Q2", "كيف يدخل القفص الطويل: أ (بالمقياس ويُقطع، موصى به)، أم ب (NTS)، أم ج (أفقيًا)؟"),
        ("Q3", "أيّ تفاصيل الواجهة تُرسم (اختيار متعدد من القسم الثالث)؟"),
    ))


def warn_line(n, i):
    d = i["data"]
    where = "عند وصلة" if d.get("lap") else "في منطقة"
    return (f'{where} من {S(f"P3.w{n}.from", d["from"])} إلى {S(f"P3.w{n}.to", d["to"])} مم: '
            f'المسافة الصافية {S(f"P3.w{n}.clear", d["clear"], 1)} مم أقل من {S("pref.min", d["minimum"])}')


def intro():
    t = {x["mark"]: x for x in C["types"]}
    p1, p3 = t["P1"], t["P3"]
    zl = P3["zones"]["longitudinal"]
    zs = P3["zones"]["spiral"]
    return (f'المثالان: {N("P1")} (D {S("D.P1", p1["diameter"])}، غطاء {S("P1.cover", p1["cover"])}، قفص {S("cage.P1", p1["cageLength"])} مم، '
            f'{S("P1.piles", N_P1_PILES)} خازوقًا) من حالة النموذج <code>example-p1</code>؛ و{N("P3")} نوع طويل أُضيف في الذاكرة فقط لاختبار القفص الطويل: '
            f'D {S("D.P3", p3["diameter"])}، قفص {S("cage.P3", p3["cageLength"])}، {S("P3.z1.count", zl[0]["count"])}T{S("P3.bar", zl[0]["bar"])} '
            f'إلى {S("P3.z1.to", zl[0]["to"] / 1000)} م ثم {S("P3.z2.count", zl[1]["count"])}T{S("P3.bar", zl[1]["bar"])}، '
            f'T{S("P3.sp.bar", zs[0]["bar"])} @{S("P3.sp1.pitch", zs[0]["pitch"])} إلى {S("P3.sp1.to", zs[0]["to"] / 1000)} م ثم @{S("P3.sp2.pitch", zs[1]["pitch"])}. '
            f'لا يعطي النموذج خطأ (Error) لأيّ منهما. ويحذّر في {N("P3")} بقاعدة <code>S-01</code> مرتين: '
            + "؛ ".join(warn_line(n, i) for n, i in enumerate(P3_WARN, 1)) + ".")


SHEET_LEAD = (f'لوحة {N("A1")} أفقية بالمقياس ({S("paper.w", PAPER_W)} {TIMES} {S("paper.h", PAPER_H)} مم، وإطار {S("paper.border", BORDER)} مم)، '
              f'مقسومة سبعة أجزاء، ومقاس كل جزء بالمليمتر. الواجهة على اليسار بارتفاع اللوحة، وفيها {N("P1")} مرسومًا بمقياس '
              f'<bdi class="en">{N("1:")}{S("scale.elev", SCALE)}</bdi> ومكان الرسم المتقطع ({S("A.room", ROOM_A)} مم)، والقطاعات بمقياس '
              f'<bdi class="en">{N("1:")}{S("scale.sec", SEC_SCALE)}</bdi>.')
FIT_LEAD = (f'كل خيار مرسوم في نسخة من كتلة الواجهة بمقياسه، {N("P1")} ({S("cage.P1", P1["cage"])} مم) و{N("P3")} ({S("cage.P3", P3["cage"])} مم). '
            f'مكان الرسم في الكتلة: ارتفاعها {S("A.block", IN_H)} مم ناقص {S("m.top", TOP_M)} أعلاها للمناسيب و{S("m.bot", BOT_M)} أسفلها لاسم المقياس.')
DETAIL_LEAD = (f'واجهة {N("P1")} بالخيار «أ» كما تُطبع بمقياس <bdi class="en">{N("1:")}{S("scale.elev", SCALE)}</bdi>، مكبّرة لعرض الصفحة. '
               f'كل تفصيل عليه رقم في دائرة، وتحتها قائمته: «مقترح» يُرسم الآن، و«لاحقًا» مرسوم متقطعًا ينتظر <cite>#344</cite>.')

page = open(os.path.join(HERE, "template.html"), encoding="utf-8").read()
FILL = {
    "intro_piles": intro(),
    "sheet_lead": SHEET_LEAD,
    "sheet_svg": sheet_svg(),
    "parts_list": parts_list(),
    "fit_lead": FIT_LEAD,
    "fit_options": fit_options(),
    "detail_lead": DETAIL_LEAD,
    "detail_svg": detail_svg(),
    "detail_list": detail_list(),
    "questions": questions(),
    "LAYOUT_CHECK": open(os.path.join(SKEL, "overlap.js"), encoding="utf-8").read(),
}
for k, v in FILL.items():
    page = page.replace("{{" + k + "}}", v)
assert "{{" not in page, page[page.index("{{"):page.index("{{") + 40]
found = check(page)
open(OUT, "w", encoding="utf-8", newline="\n").write(page)
print("written", OUT, len(page), "bytes;", len(found), "numbers checked against", len(V._values), "values")
if "--table" in sys.argv:
    for key in sorted(V._values):
        print(f"{key}\t{V._values[key]!r}")
