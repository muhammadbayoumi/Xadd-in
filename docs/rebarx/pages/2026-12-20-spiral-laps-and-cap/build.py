"""The owner's three spiral questions, drawn from the pile model (2026-12-20, RebarX walkthrough step 2).

    python -I docs/rebarx/pages/2026-12-20-spiral-laps-and-cap/build.py --model tools/rebarx/pile_model.py --out docs/rebarx/pages/2026-12-20-spiral-laps-and-cap/index.html

A. Where two spiral zones of the same bar meet: each zone its own bars with a lap at the meeting, one continuous
   spiral cut on 12 m stock, or today's (each zone its own bars, nothing at the meeting).
B. Where two spiral zones of different bars meet: a lap whose bar and side Settings' size-change options choose
   (as for the longitudinal bars), always the larger bar, or today's (nothing at the meeting).
C. The spiral into the pile cap: up to the projected bars' top, a typed length, or today's (it stops at the cut-off).

Each option is shown three ways: the bar pieces unrolled around the meeting (the cutting of each 12 m stock bar and
each lap), the helix itself in a close-up elevation with each piece in its own colour, and the bar list.

Every number on the page comes from the model (`spiral_bars`, `pieces`, `kg_per_m`, `ceil_mm`) or from an input
named here, through `Values`. The runs built here are checked against the model's `spiral_bars` for today's case,
piece by piece. `check` reads the finished page back and stops when a digit stands outside a shown value (text in
<cite> and <code> is a source or a name and is not read). The layout check (overlap.js) runs on load.
The standard library only.
"""
from __future__ import annotations

import argparse
import html
import importlib.util
import math
import pathlib
import re
import sys

HERE = pathlib.Path(__file__).resolve().parent
STOCK, LAP_PHI, STEP, END = 12000.0, 60.0, 25, "OneAndAHalf"   # Settings' starting values (pile_model.preferences)
EXTRA = 1.5 if END == "OneAndAHalf" else 0.0


def load(path):
    path = pathlib.Path(path).resolve()
    sys.path.insert(0, str(path.parent))
    spec = importlib.util.spec_from_file_location(path.stem, path)
    mod = importlib.util.module_from_spec(spec)
    sys.modules[path.stem] = mod
    spec.loader.exec_module(mod)
    return mod


# ---- numbers on the page ----------------------------------------------------------------------------------------

class Values:
    def __init__(self):
        self.shown = {}

    def _put(self, key, text):
        if self.shown.setdefault(key, text) != text:
            raise SystemExit(f"{key} shown with two values: {self.shown[key]} and {text}")

    def show(self, key, value, fmt="{:,.0f}", unit=""):
        text = fmt.format(value) + unit
        self._put(key, text)
        return f'<span data-v="{html.escape(key)}">{html.escape(text)}</span>'

    def svg(self, key, value, fmt="{:,.0f}", unit=""):
        text = fmt.format(value) + unit
        self._put(key, text)
        return f'<tspan data-v="{html.escape(key)}">{html.escape(text)}</tspan>'


def check(page, V):
    for m in re.finditer(r'<(t?span) data-v="([^"]+)">([^<]*)</\1>', page):
        key, text = html.unescape(m.group(2)), html.unescape(m.group(3))
        if V.shown.get(key) != text:
            raise SystemExit(f"{key}: page shows {text}, value {V.shown.get(key)}")
    rest = re.sub(r'<(t?span) data-v="[^"]+">[^<]*</\1>', "", page)
    for tag in ("script", "style", "cite", "code"):
        rest = re.sub(rf"<{tag}\b[^>]*>.*?</{tag}>", "", rest, flags=re.S)
    rest = re.sub(r"<[^>]+>", " ", rest)
    stray = re.findall(r"\d[\d.,]*", html.unescape(rest))
    if stray:
        raise SystemExit("numbers on the page with no value behind them: " + ", ".join(stray[:12]))


# ---- runs and pieces --------------------------------------------------------------------------------------------

def turn(Di, ds, pitch):
    """The model's helix turn: sqrt((pi (Di + ds))^2 + pitch^2) (pile_model.spiral_bars)."""
    dc = Di + ds
    return math.sqrt((math.pi * dc) ** 2 + pitch * pitch)


class Run:
    """One spiral bar run, top down, as segments of bar length s mapped onto depth."""

    def __init__(self, ds, label):
        self.ds, self.label, self.segs = ds, label, []      # (length, depth0, depth1, per_turn)

    def add(self, length, d0, d1, per_turn):
        self.segs.append((length, d0, d1, per_turn))
        return self

    def zone(self, Di, z, first, last):
        P = turn(Di, self.ds, z["pitch"])
        if first and EXTRA:
            self.add(EXTRA * P, z["from"], z["from"], P)
        self.add((z["to"] - z["from"]) / z["pitch"] * P, z["from"], z["to"], P)
        if last and EXTRA:
            self.add(EXTRA * P, z["to"], z["to"], P)
        return self

    @property
    def total(self):
        return sum(s[0] for s in self.segs)

    def depth(self, s):
        at = 0.0
        for length, d0, d1, _ in self.segs:
            if s <= at + length or (length, d0, d1, _) == self.segs[-1]:
                f = 0.0 if length == 0 else min(max((s - at) / length, 0.0), 1.0)
                return d0 + (d1 - d0) * f
            at += length
        return self.segs[-1][2]

    def s_at(self, depth):
        """The first bar position at this depth on a helix segment (the meeting of two zones)."""
        at = 0.0
        for length, d0, d1, _ in self.segs:
            if d1 > d0 and d0 - 1e-6 <= depth <= d1 + 1e-6:
                return at + (depth - d0) / (d1 - d0) * length
            at += length
        raise ValueError(depth)

    def cut(self, m):
        lap = LAP_PHI * self.ds
        n, full, last = m.pieces(self.total, STOCK, lap, STEP)
        self.lap, self.pieces = lap, []
        for k in range(n):
            a = k * (STOCK - lap)
            b = self.total if k == n - 1 else a + STOCK
            self.pieces.append(dict(a=a, b=b, length=last if k == n - 1 else m.ceil_mm(STOCK, STEP)))
        self.full, self.last = full, last
        self.length = sum(p["length"] for p in self.pieces)
        self.kg = m.kg_per_m(self.ds) * self.length / 1000.0
        return self


def totals(runs):
    return dict(n=sum(len(r.pieces) for r in runs), length=sum(r.length for r in runs), kg=sum(r.kg for r in runs))


def same_as_model(m, zones, Di, runs):
    """Today's runs, cut here, must be the model's own spiral_bars piece for piece."""
    bars = m.spiral_bars(zones, Di, STOCK, LAP_PHI, END, STEP)
    for z, r in zip(zones, runs):
        own = [(b["length"], b["perPile"]) for b in bars if b["from"] == z["from"]]
        mine = ([(m.ceil_mm(STOCK, STEP), r.full)] if r.full else []) + [(r.last, 1)]
        if own != mine:
            raise SystemExit(f"run {r.label} differs from the model: {mine} vs {own}")


# ---- drawings ---------------------------------------------------------------------------------------------------

COLOURS = ("#1f4fd1", "#0f8f7a")      # piece colours, alternating; dark mode reads them on the panel too
LAP = "var(--measure)"


def strip(V, key, runs, meet, title, window=26000.0):
    """The pieces unrolled around the meeting: x is bar length from the meeting point of each run (mm, along the
    bar), one row pair per run, a red band at each lap. `meet` is each run's s at the meeting."""
    Wd, x0, x1 = 640, 20, 620
    sc = (x1 - x0) / (2 * window)
    X = lambda v: x0 + (v + window) * sc
    rows = 2 * len(runs)
    H = 46 + rows * 26 + 34
    out = [f'<svg viewBox="0 0 {Wd} {H}" role="img" aria-label="{html.escape(title)}">']
    out.append(f'<line class="dim" x1="{X(0):.1f}" y1="14" x2="{X(0):.1f}" y2="{H - 24}" stroke-dasharray="5 4"/>')
    out.append(f'<text class="ar" text-anchor="end" x="{X(0) + 4:.1f}" y="26">الحد</text>')
    lap_marks = []
    for i, (r, sj) in enumerate(zip(runs, meet)):
        for k, p in enumerate(r.pieces):
            a, b = p["a"] - sj, p["b"] - sj
            if b < -window or a > window:
                continue
            y = 40 + (2 * i + k % 2) * 26
            xa, xb = X(max(a, -window)), X(min(b, window))
            out.append(f'<rect x="{xa:.1f}" y="{y}" width="{xb - xa:.1f}" height="9" fill="{COLOURS[k % 2]}"/>')
            if xb - xa > 70:
                out.append(f'<text x="{(xa + xb) / 2 - 26:.1f}" y="{y + 21}">Ø{V.svg(f"{key}.ds{i}", r.ds)} · '
                           f'{V.svg(f"{key}.r{i}p{k}", p["length"])}</text>')
            if k + 1 < len(r.pieces):
                la, lb = r.pieces[k + 1]["a"] - sj, p["b"] - sj
                if -window < la < window:
                    lap_marks.append((X(la), X(min(lb, window)), r.lap, f"{key}.lap{i}"))
    for xa, xb, lap, lk in getattr(runs, "jband", ()):
        lap_marks.append((X(xa), X(xb), lap, lk))
    for xa, xb, lap, lk in lap_marks:
        out.append(f'<rect x="{xa:.1f}" y="36" width="{max(xb - xa, 2):.1f}" height="{rows * 26 + 2}" fill="{LAP}" opacity=".25"/>')
    seen = []
    for xa, xb, lap, lk in lap_marks:
        if all(abs(xa - s) > 46 for s in seen):
            out.append(f'<text class="measure" x="{xa - 12:.1f}" y="{H - 8}">{V.svg(lk, lap)}</text>')
            seen.append(xa)
    out.append(f'<text class="ar" text-anchor="end" x="{x0}" y="26">◄ نحو رأس الخازوق</text>')
    out.append("</svg>")
    return "".join(out)


def helix(V, key, runs, d_top, d_bot, title, R=70, marks=(), cap=None, bars_top=None):
    """A close-up elevation, depth d_top..d_bot (mm, down from the cage top), each piece of each run drawn as its
    helix seen from the front in its own colour, with a red bracket at each lap. `marks` are (depth, words)."""
    Wd, H, top = 420, 470, 20
    sc = (H - 40) / (d_bot - d_top)
    Y = lambda d: top + (d - d_top) * sc
    cx = 180
    out = [f'<svg viewBox="0 0 {Wd} {H}" role="img" aria-label="{html.escape(title)}">']
    if cap:
        out.append(f'<rect class="concrete" x="40" y="{top}" width="280" height="{Y(cap) - top:.1f}"/>')
        out.append(f'<text x="46" y="{top + 16}">Pile cap</text>')
    out.append(f'<rect class="concrete" x="{cx - R - 18}" y="{Y(max(d_top, 0.0)):.1f}" width="{2 * R + 36}" '
               f'height="{Y(d_bot) - Y(max(d_top, 0.0)):.1f}"/>')
    bt = d_top if bars_top is None else bars_top
    for x in (cx - R - 6, cx + R + 6):
        out.append(f'<line x1="{x}" y1="{Y(max(bt, d_top)):.1f}" x2="{x}" y2="{Y(d_bot):.1f}" stroke="var(--mute)" stroke-width="3"/>')
    for d, words, cls in marks:
        out.append(f'<line class="dim" x1="20" y1="{Y(d):.1f}" x2="{cx + R + 30}" y2="{Y(d):.1f}" stroke-dasharray="5 4"/>')
        out.append(f'<text class="ar {cls}" text-anchor="end" x="{cx + R + 34}" y="{Y(d) + 4:.1f}">{words}</text>')
    def arc(r, sa, sb, colour, width, shift):
        """The bar from sa to sb along run r, seen from the front."""
        pts, s = [], sa
        P = r.segs[0][3]
        while s <= sb + 1e-6:
            d = r.depth(s)
            if d_top - 1 <= d <= d_bot + 1:
                pts.append(f"{cx + R * math.sin(2 * math.pi * s / P) + shift:.1f},{Y(d):.1f}")
            elif pts:
                break
            s += P / 72
        if len(pts) > 1:
            out.append(f'<polyline fill="none" stroke="{colour}" stroke-width="{width}" stroke-opacity=".8" points="{" ".join(pts)}"/>')
        return pts

    for i, r in enumerate(runs):
        for k, p in enumerate(r.pieces):
            arc(r, p["a"], p["b"], COLOURS[(k + i) % 2], f"{1 + r.ds / 12:.1f}", 2.5 if (k + i) % 2 else -2.5)
    for r in runs:                                       # each lap inside a run: where piece k and k+1 overlap
        for k in range(len(r.pieces) - 1):
            arc(r, r.pieces[k + 1]["a"], r.pieces[k]["b"], LAP, 7, 0)
    for i, sa, sb, lap, lk in getattr(runs, "jarc", ()):   # the lap at the meeting
        pts = arc(runs[i], sa, sb, LAP, 7, 0)
        if pts:
            y = float(pts[len(pts) // 2].split(",")[1])
            out.append(f'<text class="ar measure" text-anchor="end" x="{cx - R - 26}" y="{y - 8:.1f}">وصلة الحد {V.svg(lk, lap)}</text>')
    out.append("</svg>")
    return "".join(out)


class Runs(list):
    junction = ()
    jband = ()
    jarc = ()


# ---- the page ---------------------------------------------------------------------------------------------------

def table(V, key, runs, rows_extra):
    head = "<tr><th>القطعة</th><th>Ø</th><th>الطول، مم</th><th>العدد لكل خازوق</th></tr>"
    body = []
    for i, r in enumerate(runs):
        if r.full:
            body.append(f"<tr><td>{r.label}</td><td>{V.show(f'{key}.t{i}d', r.ds)}</td>"
                        f"<td>{V.show(f'{key}.t{i}f', STOCK)}</td><td>{V.show(f'{key}.t{i}n', r.full)}</td></tr>")
        body.append(f"<tr><td>{r.label}، آخر قطعة</td><td>{V.show(f'{key}.t{i}d2', r.ds)}</td>"
                    f"<td>{V.show(f'{key}.t{i}l', r.last)}</td><td>{V.show(f'{key}.t{i}one', 1)}</td></tr>")
    extra = "".join(f"<tr><th colspan='3'>{k}</th><td>{v}</td></tr>" for k, v in rows_extra)
    return f"<table>{head}{''.join(body)}{extra}</table>"


def option(title, parts, recommended=False, words=""):
    cls = "option recommended" if recommended else "option"
    badge = '<p class="badge">مُوصى به</p>' if recommended else ""
    figs = "".join(f"<figure>{p}<figcaption>{c}</figcaption></figure>" for p, c in parts[:-1])
    return f'<section class="{cls}">{badge}<h3>{title}</h3><p>{words}</p><div class="figs">{figs}</div>{parts[-1]}</section>'


def build(m):
    V = Values()
    S = V.show
    mm = lambda k, v: S(k, v, unit=" مم")
    kg = lambda k, v: S(k, v, "{:,.1f}", " كجم")
    sections = []

    def outcome(key, runs, piles, base=None):
        t = totals(runs)
        rows = [("أسياخ لكل خازوق", S(key + ".n", t["n"])), ("طول الأسياخ لكل خازوق، مم", S(key + ".len", t["length"])),
                ("الوزن لكل خازوق", kg(key + ".kg", t["kg"]))]
        if base is not None:
            rows.append(("الزيادة على اليوم، مم", S(key + ".plus", t["length"] - base)))
        if piles > 1:
            rows.append(("الوزن لـ " + S(key + ".piles", piles) + " خازوق", kg(key + ".kgall", t["kg"] * piles)))
        return t, rows

    # ---------------- A: same bar --------------------------------------------------------------------------------
    D, c, dmax, piles = 1200.0, 75.0, 25.0, 24
    Di = D - 2 * c - 2 * dmax
    z1 = dict(**{"from": 0.0, "to": 3000.0}, bar=12.0, pitch=100.0)
    z2 = dict(**{"from": 3000.0, "to": 18000.0}, bar=12.0, pitch=150.0)
    J = z1["to"]
    lapA = LAP_PHI * 12.0
    P1 = turn(Di, 12.0, z1["pitch"])

    today_A = Runs([Run(12.0, "الـ zone العليا").zone(Di, z1, True, False).cut(m),
                    Run(12.0, "الـ zone السفلى").zone(Di, z2, False, True).cut(m)])
    same_as_model(m, [z1, z2], Di, today_A)
    lower = Run(12.0, "الـ zone السفلى")
    lower.add(lapA, J - lapA / P1 * z1["pitch"], J, P1)          # its first piece starts one lap above the meeting
    sep_A = Runs([Run(12.0, "الـ zone العليا").zone(Di, z1, True, False).cut(m), lower.zone(Di, z2, False, True).cut(m)])
    sep_A.junction = [(J - lapA / P1 * z1["pitch"], J, lapA, "a1.jlap")]
    sep_A.jband = [(-lapA, 0.0, lapA, "a1.jlap")]
    sep_A.jarc = [(1, 0.0, lapA, lapA, "a1.jlap")]
    cont_A = Runs([Run(12.0, "الحلزون كله").zone(Di, z1, True, False).zone(Di, z2, False, True).cut(m)])
    tA = totals(today_A)["length"]

    def partsA(key, runs, meet, recommended_rows):
        marks = [(J, "الحد", "")]
        return [(strip(V, key, runs, meet, key + " strip"), "تفريدة الأسياخ حول الحد: كل شريط سيخ، والأحمر وصلة (طول على السيخ، مم)."),
                (helix(V, key, runs, J - 700, J + 700, key + " helix", marks=marks),
                 "الحلزون نفسه حول الحد (عمق " + mm(key + ".w", 1400) + "): كل لون سيخ، والأحمر حيث يتراكب سيخان (وصلة)."),
                table(V, key, runs, recommended_rows)]

    t1, r1 = outcome("a1", sep_A, piles, tA)
    t2, r2 = outcome("a2", cont_A, piles, tA)
    t0, r0 = outcome("a0", today_A, piles)
    optsA = [
        option("الخيار الأول: كل zone أسياخها + وصلة عند الحد",
               partsA("a1", sep_A, [sep_A[0].total, sep_A[1].s_at(J)], r1), True,
               "أول سيخ في الـ zone السفلى يبدأ قبل الحد بطول وصلة " + mm("a1.l", lapA) + " (" + S("a1.phi", LAP_PHI)
               + "Ø)، ملفوفاً بجانب آخر سيخ في الـ zone العليا، فيترابط الحلزونان. كل سيخ بـ pitch واحد، فيبقى "
               "<code>shape 77</code> القياسي، كما قرّرت في <cite>#231 Q2</cite>."),
        option("الخيار الثاني: حلزون واحد مستمر",
               partsA("a2", cont_A, [cont_A[0].s_at(J)], r2), False,
               "الحلزون كله سيخ واحد يُقطع على " + mm("a2.s", STOCK) + " بوصلات " + mm("a2.l", lapA)
               + " أينما وقعت، والحد لا يغيّر شيئاً في القص. السيخ الذي يعبر الحد له pitchان، فلا يكون "
               "<code>shape 77</code> القياسي في BBS."),
        option("اليوم: كل zone أسياخها، ولا شيء عند الحد",
               partsA("a0", today_A, [today_A[0].total, 0.0], r0), False,
               "ما يحسبه القلب الآن: آخر سيخ في الـ zone العليا ينتهي عند الحد، وأول سيخ في السفلى يبدأ منه، "
               "بلا وصلة بينهما. الحلزونان غير مربوطين."),
    ]
    sections.append(("أ. نفس القطر عند التقاء zoneين",
                     "مثال الخازوق <code>P1</code>: القطر " + mm("a.D", D) + "، الغطاء " + mm("a.c", c) + "، طول القفص "
                     + mm("a.L", z2["to"]) + "، و" + S("a.piles", piles) + " خازوق. الحلزون Ø" + S("a.ds", 12) + " كل "
                     + mm("a.p1", z1["pitch"]) + " لأول " + mm("a.z1", J) + "، ثم كل " + mm("a.p2", z2["pitch"])
                     + " حتى أسفل القفص. لفّة السيخ حول القفص " + mm("a.turn", P1) + "، فسيخ " + mm("a.stock", STOCK)
                     + " يغطي نحو " + S("a.turns", STOCK / P1, "{:,.1f}") + " لفّات.", optsA))

    # ---------------- B: different bars --------------------------------------------------------------------------
    D2, c2, dmax2 = 1000.0, 75.0, 25.0
    Di2 = D2 - 2 * c2 - 2 * dmax2
    y1 = dict(**{"from": 0.0, "to": 15000.0}, bar=20.0, pitch=100.0)
    y2 = dict(**{"from": 15000.0, "to": 25000.0}, bar=16.0, pitch=150.0)
    JB = y1["to"]
    big, small = LAP_PHI * 20.0, LAP_PHI * 16.0
    Q2 = turn(Di2, 20.0, y2["pitch"])
    today_B = Runs([Run(20.0, "الـ zone العليا").zone(Di2, y1, True, False).cut(m),
                    Run(16.0, "الـ zone السفلى").zone(Di2, y2, False, True).cut(m)])
    same_as_model(m, [y1, y2], Di2, today_B)
    upper = Run(20.0, "الـ zone العليا").zone(Di2, y1, True, False)
    upper.add(big, JB, JB + big / Q2 * y2["pitch"], Q2)           # Ø20 runs on, one lap below the meeting
    lap_B = Runs([upper.cut(m), Run(16.0, "الـ zone السفلى").zone(Di2, y2, False, True).cut(m)])
    lap_B.junction = [(JB, JB + big / Q2 * y2["pitch"], big, "b1.jlap")]
    lap_B.jband = [(0.0, big, big, "b1.jlap")]
    lap_B.jarc = [(0, upper.total - big, upper.total, big, "b1.jlap")]
    Q1 = turn(Di2, 16.0, y1["pitch"])
    low_s = Run(16.0, "الـ zone السفلى")
    low_s.add(small, JB - small / Q1 * y1["pitch"], JB, Q1)
    small_B = Runs([Run(20.0, "الـ zone العليا").zone(Di2, y1, True, False).cut(m), low_s.zone(Di2, y2, False, True).cut(m)])
    tB = totals(today_B)["length"]

    def partsB(key, runs, meet, rows):
        marks = [(JB, "الحد", "")]
        return [(strip(V, key, runs, meet, key + " strip"), "تفريدة الأسياخ حول الحد: الأزرق والأخضر قطع متتالية، والأحمر وصلة."),
                (helix(V, key, runs, JB - 700, JB + 700, key + " helix", R=60, marks=marks),
                 "الحلزون نفسه حول الحد: الأسمك فوق والأنحف تحت، والأحمر حيث يتراكب سيخان (وصلة)."),
                table(V, key, runs, rows)]

    b1, rb1 = outcome("b1", lap_B, 1, tB)
    bs = totals(small_B)
    b2, rb2 = outcome("b2", lap_B, 1, tB)
    b0, rb0 = outcome("b0", today_B, 1)
    optsB = [
        option("الخيار الأول: بإعدادَي تغيّر القطر في Settings",
               partsB("b1", lap_B, [lap_B[0].s_at(JB), 0.0], rb1), True,
               "نفس الإعدادين اللذين يحكمان الأسياخ الطولية اليوم. Size change lap bar يختار قطر الوصلة، وSize change lap "
               "position يختار أي zone تمتد. بالقيم الحالية (Larger وUpper bars run down)، يكمل Ø" + S("b1.d", 20)
               + " تحت الحد بطول " + mm("b1.big", big) + " ملفوفاً بجانب أول Ø" + S("b1.d2", 16) + ". لو اخترت Smaller "
               "وLower bars run up: يصعد Ø" + S("b1.d3", 16) + " فوق الحد " + mm("b1.small", small) + "، والوزن "
               + kg("b1.kgs", bs["kg"]) + " لكل خازوق."),
        option("الخيار الثاني: دائماً بالقطر الأكبر",
               partsB("b2", lap_B, [lap_B[0].s_at(JB), 0.0], rb2), False,
               "بلا إعداد: الوصلة دائماً " + S("b2.phi", LAP_PHI) + " × القطر الأكبر = " + mm("b2.big", big)
               + ". نفس الأرقام في هذا المثال، لكن لا تقدر تغيّرها لمشروع آخر."),
        option("اليوم: لا شيء عند الحد",
               partsB("b0", today_B, [today_B[0].total, 0.0], rb0), False,
               "القلب الآن لا يربط Ø" + S("b0.d1", 20) + " بـ Ø" + S("b0.d2", 16) + " إطلاقاً."),
    ]
    sections.append(("ب. قطران مختلفان عند التقاء zoneين",
                     "مثال الاسكتش الخارجي <cite>(#1132)</cite>: خازوق قطره " + mm("b.D", D2) + "، حلزون Ø" + S("b.ds1", 20)
                     + " كل " + mm("b.pt1", y1["pitch"]) + " لأول " + mm("b.z1", JB) + "، ثم Ø" + S("b.ds2", 16) + " كل "
                     + mm("b.pt2", y2["pitch"]) + " حتى " + mm("b.L", y2["to"]) + ". خازوق واحد.", optsB))

    # ---------------- C: into the cap ----------------------------------------------------------------------------
    proj = 40.0 * dmax                    # Settings' Projection, 40 bar diameters, on P1's T25 (case example-p1-projection)
    emb = 75.0                            # Settings' Embedment, the approved starting value (pile_model, #788 item 3)
    typed = 500.0
    tC = totals(today_A)["length"]

    def cap_runs(up):
        z = dict(z1, **{"from": -up})
        return Runs([Run(12.0, "الـ zone العليا").zone(Di, z, True, False).cut(m),
                     Run(12.0, "الـ zone السفلى").zone(Di, z2, False, True).cut(m)])

    def partsC(key, up, rows):
        runs = cap_runs(up)
        marks = [(0.0, "Cut-off", "measure")]
        if up == proj:
            marks.append((-proj, "رأس الأسياخ والحلزون", "measure"))
        else:
            marks.append((-proj, "رأس الأسياخ الطولية", ""))
            if up:
                marks.append((-up, "رأس الحلزون", "measure"))
        fig = helix(V, key, runs, -1300.0, 900.0, key + " head", marks=marks, cap=emb, bars_top=-proj)
        return [(fig, "رأس الخازوق: القاعدة فوق، الـ cut-off، الأسياخ الطولية الرمادية ممتدة " + mm(key + ".pr", proj)
                 + "، والحلزون بالأزرق والأخضر."), table(V, key, runs, rows)], runs

    pc1, rc1 = None, None
    runs_c1 = cap_runs(proj)
    _, rc1 = outcome("c1", runs_c1, piles, tC)
    runs_c2 = cap_runs(typed)
    _, rc2 = outcome("c2", runs_c2, piles, tC)
    _, rc0 = outcome("c0", cap_runs(0.0), piles)
    optsC = [
        option("الخيار الأول: toggle مفتوح، حتى رأس الأسياخ الممتدة", partsC("c1", proj, rc1)[0], True,
               "الحلزون يكمل فوق الـ cut-off بـ pitch الـ zone العليا (" + mm("c1.p", z1["pitch"]) + ") حتى رأس الأسياخ "
               "الطولية: " + S("c1.phi", 40) + "Ø × " + S("c1.dl", dmax) + " = " + mm("c1.up", proj) + "، لأنه ملفوف عليها، "
               "ولفّة ونصف القفل تنتقل إلى هناك. الـ toggle يبدأ مغلقاً، أي السلوك الحالي."),
        option("الخيار الثاني: toggle مفتوح، بطول تكتبه أنت", partsC("c2", typed, rc2)[0], False,
               "عمود طول بجانب الـ toggle، لا يزيد عن الـ Projection. مثال: " + mm("c2.up", typed) + "."),
        option("اليوم (toggle مغلق): يقف عند الـ cut-off", partsC("c0", 0.0, rc0)[0], False,
               "الأسياخ الطولية وحدها تدخل القاعدة، والحلزون يقفل بلفّة ونصف عند الـ cut-off. الخازوق يدخل القاعدة "
               + mm("c0.emb", emb) + " (Embedment)."),
    ]
    sections.append(("ج. الحلزون داخل الـ pile cap (toggle جديد في Settings)",
                     "نفس الخازوق <code>P1</code>، والأسياخ الطولية Ø" + S("c.dl", dmax) + " ممتدة " + S("c.phi", 40)
                     + "Ø فوق الـ cut-off (قيمة Projection الحالية).", optsC))

    body = ["<p class='lead'>القيم: سيخ مخزون " + mm("h.stock", STOCK) + "، وصلة الحلزون " + S("h.lap", LAP_PHI)
            + " قطر، لفّة ونصف عند طرفي الحلزون، وطول القص يُقرَّب لأعلى " + mm("h.step", STEP) + ".</p>"]
    for title, lead, opts in sections:
        body.append(f"<h2>{title}</h2><p class='lead'>{lead}</p><div class='options'>{''.join(opts)}</div>")
    return V, "".join(body)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--model", required=True)
    ap.add_argument("--out", required=True)
    a = ap.parse_args()
    m = load(a.model)
    V, body = build(m)
    template = (HERE / "page.html").read_text(encoding="utf-8")
    page = template.replace("{{BODY}}", body).replace("{{LAYOUT_CHECK}}", (HERE / "overlap.js").read_text(encoding="utf-8"))
    check(page, V)
    pathlib.Path(a.out).write_text(page, encoding="utf-8")
    for k, v in V.shown.items():
        print(ascii(k), ascii(v))


if __name__ == "__main__":
    main()
