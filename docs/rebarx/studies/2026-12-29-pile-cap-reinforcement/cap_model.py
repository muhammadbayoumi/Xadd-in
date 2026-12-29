"""The numbers of the pile cap pages. The pile and its steel come from case 01 and tools/rebarx/pile_model.py; the cap's
own size and bars are an example, typed here once. It is the study's model, not RebarX's: no product code reads it."""
import math, pathlib, sys
sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[4] / "tools" / "rebarx"))
import pile_model as pm

PILE = dict(dia=1200., cover=100., bars=12, bar=25., spiral=12., spacing=3600., project=40 * 25.)  # case 01
CAP = dict(h=1500., embed=100., over=150., cover=50.)   # h: case 01; embed: Settings' default; the rest: the example
STOCK, TOLERANCE = 12000., 75.                          # Settings' defaults
BOT, TOP, SIDE = (25., 150., 450.), (16., 200., 300.), (16., 200.)   # bar, spacing, leg
SIZE = PILE["spacing"] + PILE["dia"] + 2 * CAP["over"]


def radius(d):                      # BS 8666:2020 Table 2: 2d to 16 mm, 3.5d from 20 mm
    return 2 * d if d <= 16 else 3.5 * d


def bent_both(b, leg, d):           # shape 21: A + B + C - r - 2d
    return pm.ceil_mm(2 * leg + b - radius(d) - 2 * d, 25)


def bent_one(a, leg, d):            # shape 11: A + B - 0.5r - d
    return pm.ceil_mm(a + leg - 0.5 * radius(d) - d, 25)


def places(width, d, s, cover):     # the centres across a width, the spacing never over s
    run = width - 2 * cover - d
    n = math.ceil(run / s - 1e-9) + 1
    return [-run / 2 + i * run / (n - 1) for i in range(n)]


def kg(n, length, d):
    return n * length / 1000 * pm.kg_per_m(d)


def cage_radius():                  # the centres of the pile's main bars
    return PILE["dia"] / 2 - PILE["cover"] - PILE["spiral"] - PILE["bar"] / 2


def pile_bars(cx, cy):
    r, n = cage_radius(), PILE["bars"]
    return [(cx + r * math.sin(2 * math.pi * i / n), cy + r * math.cos(2 * math.pi * i / n)) for i in range(n)]


def piles():
    a = PILE["spacing"] / 2
    return [(x, y) for y in (-a, a) for x in (-a, a)]


def clashes():
    d, s, _ = BOT
    at, bars = places(SIZE, d, s, CAP["cover"]), [b for p in piles() for b in pile_bars(*p)]
    touch = d / 2 + PILE["bar"] / 2
    met = [[p for p in at if any(abs(p - b[axis]) < touch - 1e-6 for b in bars)] for axis in (0, 1)]
    hit = [b for b in bars if any(abs(p - b[0]) < touch - 1e-6 or abs(p - b[1]) < touch - 1e-6 for p in at)]
    shift = max((touch - abs(p - b[axis]) for axis in (0, 1) for p in at for b in bars if abs(p - b[axis]) < touch), default=0.)
    return dict(mat=2 * len(at), met=sum(map(len, met)), bars=len(bars), hit=len(hit), shift=shift,
                gap=at[1] - at[0], at=at, met_at=met, hit_at=hit)


def clashing_spacings():            # of the mat's usual spacings, how many meet a pile bar in this cap
    global BOT
    kept, tried, met = BOT, (100., 125., 150., 175., 200., 250.), 0
    for s in tried:
        BOT = (kept[0], s, kept[2])
        met += clashes()["met"] > 0
    BOT = kept
    return met, len(tried)


def spans(outline, at, axis):       # the stretches of a line inside a polygon; axis 0 runs along x at y = at
    cut = []
    for (x1, y1), (x2, y2) in zip(outline, outline[1:] + outline[:1]):
        (u1, v1), (u2, v2) = ((x1, y1), (x2, y2)) if axis == 0 else ((y1, x1), (y2, x2))
        if (v1 > at) != (v2 > at):
            cut.append(u1 + (at - v1) * (u2 - u1) / (v2 - v1))
    cut.sort()
    return list(zip(cut[::2], cut[1::2]))


def triangle():                     # three piles, equal sides, the corners cut square to their bisectors
    s, off = PILE["spacing"], PILE["dia"] / 2 + CAP["over"]
    R = s / math.sqrt(3)
    centres = [(R * math.sin(t), R * math.cos(t)) for t in (0, 2 * math.pi / 3, 4 * math.pi / 3)]
    planes = [(math.sin(t), math.cos(t), R + off) for t in (0, 2 * math.pi / 3, 4 * math.pi / 3)]
    planes += [(-a, -b, R / 2 + off) for a, b, _ in planes]
    planes.sort(key=lambda p: math.atan2(p[1], p[0]))
    pts = []
    for (a, b, c), (e, f, g) in zip(planes, planes[1:] + planes[:1]):
        det = a * f - b * e
        pts.append(((c * f - b * g) / det, (a * g - c * e) / det))
    return pts, centres


def elbow():                        # five piles in an L
    s, off = PILE["spacing"], PILE["dia"] / 2 + CAP["over"]
    e = 2 * s + off
    return ([(-off, -off), (e, -off), (e, off), (off, off), (off, e), (-off, e)],
            [(0, 0), (s, 0), (2 * s, 0), (0, s), (0, 2 * s)])


def square():
    a = SIZE / 2
    return [(-a, -a), (a, -a), (a, a), (-a, a)], piles()


def mat(outline):                   # the bottom mat in any outline: its lines and its bar lengths
    d, s, leg = BOT
    lines = []
    for axis in (0, 1):
        v = [p[1 - axis] for p in outline]
        mid, width = (max(v) + min(v)) / 2, max(v) - min(v)
        for p in places(width, d, s, CAP["cover"]):
            for a, b in spans(outline, mid + p, axis):
                if b - a > 2 * CAP["cover"] + 2 * leg / 3:
                    lines.append((axis, mid + p, a + CAP["cover"], b - CAP["cover"]))
    lengths = {bent_both(b - a, leg, d) for _, _, a, b in lines}
    return lines, lengths


def steel():
    inner = SIZE - 2 * CAP["cover"]
    out = {}
    for name, (d, s, leg) in (("bottom", BOT), ("top", TOP)):
        n, L = 2 * len(places(SIZE, d, s, CAP["cover"])), bent_both(inner, leg, d)
        out[name] = dict(n=n, L=L, kg=kg(n, L, d))
    d, s = SIDE
    low, high = CAP["embed"] + 2 * BOT[0], CAP["h"] - CAP["cover"] - 2 * TOP[0]
    levels = math.ceil((high - low) / s) - 1
    leg = (inner + 40 * d) / 2                      # two U bars a level, lapped 40 diameters
    L = bent_both(inner, leg, d)
    out["side"] = dict(n=2 * levels, L=L, kg=kg(2 * levels, L, d), levels=levels)
    L = bent_one(CAP["h"] - low + 40 * 25., 400., 25.)
    out["starters"] = dict(n=16, L=L, kg=kg(16, L, 25.))
    n = math.ceil((inner - 600) / 1000) ** 2        # a chair a metre each way
    L = pm.ceil_mm(2 * (high - low) + 3 * 300, 25)
    out["chairs"] = dict(n=n, L=L, kg=kg(n, L, 16.), height=high - low)
    return out


if __name__ == "__main__":
    c = clashes()
    print({k: v for k, v in c.items() if not k.endswith("_at") and k != "at"}, SIZE, steel())
    for f in (square, triangle, elbow):
        o, p = f(); l, L = mat(o); print(f.__name__, len(p), len(l), sorted(L))
