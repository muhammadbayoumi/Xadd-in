"""The owner's own pile, drawn from the pile model (2026-12-20, RebarX walkthrough step 2).

    python -I docs/rebarx/pages/2026-12-20-owner-pile-18m/build.py --model tools/rebarx/pile_model.py --out docs/rebarx/pages/2026-12-20-owner-pile-18m/index.html

The owner's words: «عندى خازوق طوله 18 متر والاسياخ الرئيسية قطر 32 والوصلة بين الاسياخ الرئيسية 2 متر. السيخ
الحلزونى مقسم 3 اجزاء 6 متر: الى بالاسفل قطر 12 pitch 150، ال6 متر التاليين قطر 12 pitch 100، اول 6 متر قطر 16
pitch 100. وضحلى هيكون ازاى».

Not given, and assumed on the page as such: the pile's diameter (1000 mm) and cover (75 mm, Settings' start). The
Projection is Settings' start (40 bar diameters). The longitudinal lap is the owner's 2000 mm, as Settings holds it:
in bar diameters (2000 / 32).

The page shows the pile as RebarX cuts it today (the model as it is) and as #1214's recommended rule would (each zone
its own bars, a lap where zones meet; for a size change, Settings' SizeChangeLapBar = Larger and
SizeChangeLapPosition = UpperBarsRunDown, as for the longitudinal bars). Every number comes from the model or an input
named here, through Values; the runs are checked against the model's spiral_bars and longitudinal_bars.
It reuses the drawing helpers of the 2026-12-20-spiral-laps-and-cap page's builder.
"""
from __future__ import annotations

import argparse
import html
import importlib.util
import math
import pathlib
import sys

HERE = pathlib.Path(__file__).resolve().parent
SIB = HERE.parent / "2026-12-20-spiral-laps-and-cap" / "build.py"
spec = importlib.util.spec_from_file_location("spiral_page", SIB)
B = importlib.util.module_from_spec(spec)
sys.modules["spiral_page"] = B
spec.loader.exec_module(B)
Values, Run, Runs, check, helix, turn = B.Values, B.Run, B.Runs, B.check, B.helix, B.turn
STOCK, LAP_PHI, STEP, COLOURS, LAP = B.STOCK, B.LAP_PHI, B.STEP, B.COLOURS, B.LAP

L, DL, LAP_L = 18000.0, 32.0, 2000.0            # the owner's pile: length, main bar, main lap
D, C = 1000.0, 75.0                              # assumed: not given
PROJ_PHI = 40.0                                  # Settings' start (#788 item 3)
ZONES = [dict(**{"from": 0.0, "to": 6000.0}, bar=16.0, pitch=100.0),
         dict(**{"from": 6000.0, "to": 12000.0}, bar=12.0, pitch=100.0),
         dict(**{"from": 12000.0, "to": 18000.0}, bar=12.0, pitch=150.0)]


def unrolled(V, key, runs, title):
    """Each run of the spiral as one row, unrolled to its bar length (all rows to one scale), its pieces in
    alternating colours and each lap in red."""
    Wd, x0, x1 = 680, 150, 660
    longest = max(r.total for r in runs)
    sc = (x1 - x0) / longest
    H = 30 + len(runs) * 46 + 10
    out = [f'<svg viewBox="0 0 {Wd} {H}" role="img" aria-label="{html.escape(title)}">']
    for i, r in enumerate(runs):
        y = 30 + i * 46
        out.append(f'<text class="ar" text-anchor="end" x="4" y="{y + 10}">{r.label}</text>')
        for k, p in enumerate(r.pieces):
            out.append(f'<rect x="{x0 + p["a"] * sc:.1f}" y="{y + (k % 2) * 6}" width="{(p["b"] - p["a"]) * sc:.1f}" '
                       f'height="6" fill="{COLOURS[k % 2]}"/>')
        for k in range(len(r.pieces) - 1):
            a, b = r.pieces[k + 1]["a"], r.pieces[k]["b"]
            out.append(f'<rect x="{x0 + a * sc:.1f}" y="{y - 3}" width="{max((b - a) * sc, 1.5):.1f}" height="18" fill="{LAP}"/>')
        out.append(f'<text class="ar" text-anchor="end" x="{x0}" y="{y + 30}">{V.svg(f"{key}.u{i}", len(r.pieces))} قطعة، '
                   f'طولها مفرودة {V.svg(f"{key}.tot{i}", r.total)} مم</text>')
    out.append(f'<text class="ar" text-anchor="end" x="{x0}" y="16">طول السيخ المفرود، من رأسه إلى آخره ►</text>')
    out.append("</svg>")
    return "".join(out)


def elevation(V, key, runs, lon, title, junctions):
    """The whole pile: the cut-off, the main bars' two pieces and their lap, the spiral zones and where they meet."""
    Wd, H, top = 540, 560, 50
    d0 = lon[0]["a"]
    sc = (H - top - 20) / (L - d0)
    Y = lambda d: top + (d - d0) * sc
    cx, R = 220, 55
    out = [f'<svg viewBox="0 0 {Wd} {H}" role="img" aria-label="{html.escape(title)}">']
    out.append(f'<rect class="concrete" x="{cx - R - 20}" y="{Y(0):.1f}" width="{2 * R + 40}" height="{Y(L) - Y(0):.1f}"/>')
    out.append(f'<line class="dim" x1="40" y1="{Y(0):.1f}" x2="{cx + R + 30}" y2="{Y(0):.1f}" stroke-dasharray="5 4"/>')
    out.append(f'<text class="measure" x="20" y="{Y(0) - 4:.1f}">Cut-off</text>')
    # the main bars: piece 1 on the left line, piece 2 on the right, the lap in red on both
    for k, p in enumerate(lon):
        x = cx - R - 8 + k * 4
        out.append(f'<line x1="{x}" y1="{Y(p["a"]):.1f}" x2="{x}" y2="{Y(p["b"]):.1f}" stroke="{COLOURS[k]}" stroke-width="3"/>')
    la, lb = lon[1]["a"], lon[0]["b"]
    out.append(f'<rect x="{cx - R - 13}" y="{Y(la):.1f}" width="14" height="{Y(lb) - Y(la):.1f}" fill="{LAP}" opacity=".45"/>')
    out.append(f'<text class="ar measure" text-anchor="start" x="{cx - R - 20}" y="{(Y(la) + Y(lb)) / 2 + 4:.1f}">'
               f'وصلة Ø{V.svg("e.dl", DL)}: {V.svg("e.lonlap", lb - la)}</text>')
    for z in ZONES:
        y0, y1 = Y(z["from"]), Y(z["to"])
        step = z["pitch"] * sc * 4
        y = y0
        while y < y1 - 0.5:
            yn = min(y + step, y1)
            out.append(f'<line class="link" x1="{cx - R}" y1="{y:.1f}" x2="{cx + R}" y2="{yn:.1f}" stroke-width="{z["bar"] / 8:.1f}"/>')
            y = yn
        out.append(f'<text x="{cx + R + 28}" y="{(y0 + y1) / 2 - 6:.1f}">Ø{V.svg(f"e.z{z['from']:.0f}d", z["bar"])} @ '
                   f'{V.svg(f"e.z{z['from']:.0f}p", z["pitch"])}</text>')
        out.append(f'<text x="{cx + R + 28}" y="{(y0 + y1) / 2 + 10:.1f}">{V.svg(f"e.z{z['from']:.0f}a", z["from"])} – '
                   f'{V.svg(f"e.z{z['from']:.0f}b", z["to"])}</text>')
    for d, dd, words in junctions:
        out.append(f'<rect x="{cx + R + 2}" y="{Y(min(d, dd)) - 2:.1f}" width="14" height="{abs(Y(dd) - Y(d)) + 4:.1f}" fill="{LAP}"/>')
        out.append(f'<line class="dim" x1="{cx - R}" y1="{Y(d):.1f}" x2="{Wd - 10}" y2="{Y(d):.1f}" stroke-dasharray="2 3"/>')
        out.append(f'<text class="ar measure" text-anchor="end" x="{cx + R + 20}" y="{Y(d) + 16:.1f}">{words}</text>')
    out.append(f'<text class="ar" text-anchor="start" x="{cx - R - 24}" y="{Y(L) - 4:.1f}">أسفل الخازوق</text>')
    out.append("</svg>")
    return "".join(out)


def spiral_runs(m, Di, rule):
    z1, z2, z3 = ZONES
    if rule == "today":
        runs = Runs([Run(16.0, "الـ zone الأولى").zone(Di, z1, True, False), Run(12.0, "الـ zone الثانية").zone(Di, z2, False, False),
                     Run(12.0, "الـ zone الثالثة").zone(Di, z3, False, True)])
        for r in runs:
            r.cut(m)
        return runs
    big = LAP_PHI * max(z1["bar"], z2["bar"])            # SizeChangeLapBar = Larger
    Q = turn(Di, z1["bar"], z2["pitch"])
    r1 = Run(16.0, "الـ zone الأولى").zone(Di, z1, True, False)
    r1.add(big, z1["to"], z1["to"] + big / Q * z2["pitch"], Q)   # UpperBarsRunDown: Ø16 runs on below 6 m
    r2 = Run(12.0, "الـ zone الثانية").zone(Di, z2, False, False)
    lap = LAP_PHI * z3["bar"]
    P2 = turn(Di, z3["bar"], z2["pitch"])
    r3 = Run(12.0, "الـ zone الثالثة")
    r3.add(lap, z3["from"] - lap / P2 * z2["pitch"], z3["from"], P2)   # same bar: the lower zone starts one lap above
    r3.zone(Di, z3, False, True)
    runs = Runs([r1.cut(m), r2.cut(m), r3.cut(m)])
    runs.jarc = [(0, r1.total - big, r1.total, big, "j1.lap"), (2, 0.0, lap, lap, "j2.lap")]
    runs.big, runs.lap = big, lap
    return runs


def table(V, key, runs, lon):
    S = V.show
    rows = ["<tr><th>السيخ</th><th>Ø</th><th>الطول، مم</th><th>العدد لكل خط/خازوق</th></tr>"]
    for k, p in enumerate(lon):
        rows.append(f"<tr><td>رئيسي، القطعة {'العليا' if k == 0 else 'السفلى'}</td><td>{S(f'{key}.ld{k}', DL)}</td>"
                    f"<td>{S(f'{key}.ll{k}', p['length'])}</td><td>{S(f'{key}.lc{k}', 1)}</td></tr>")
    for i, r in enumerate(runs):
        if r.full:
            rows.append(f"<tr><td>حلزون {r.label}</td><td>{S(f'{key}.bd{i}', r.ds)}</td><td>{S(f'{key}.f{i}', STOCK)}</td>"
                        f"<td>{S(f'{key}.n{i}', r.full)}</td></tr>")
        rows.append(f"<tr><td>حلزون {r.label}، آخر قطعة</td><td>{S(f'{key}.be{i}', r.ds)}</td><td>{S(f'{key}.l{i}', r.last)}</td>"
                    f"<td>{S(f'{key}.o{i}', 1)}</td></tr>")
    return "<table>" + "".join(rows) + "</table>"


def build(m):
    V = Values()
    S = V.show
    mm = lambda k, v: S(k, v, unit=" مم")
    kg = lambda k, v: S(k, v, "{:,.1f}", " كجم")
    Di = D - 2 * C - 2 * DL
    lap_phi_long = LAP_L / DL
    proj = PROJ_PHI * DL

    # the main bars, through the model: one run from the projection's top to the toe
    lb = m.longitudinal_bars([(-proj, L, DL, 1)], STOCK, lap_phi_long, STEP)
    n, full, last = m.pieces(L + proj, STOCK, LAP_L, STEP)
    lon = [dict(a=-proj, b=-proj + STOCK, length=m.ceil_mm(STOCK, STEP)), dict(a=-proj + STOCK - LAP_L, b=L, length=last)]
    if n != 2 or [b["length"] for b in lb] != [p["length"] for p in lon]:
        raise SystemExit(f"main bars differ from the model: {lb}")

    today = spiral_runs(m, Di, "today")
    bars = m.spiral_bars(ZONES, Di, STOCK, LAP_PHI, "OneAndAHalf", STEP)
    mine = [(b["length"], b["perPile"]) for b in bars]
    ours = []
    for r in today:
        ours += ([(m.ceil_mm(STOCK, STEP), r.full)] if r.full else []) + [(r.last, 1)]
    if mine != ours:
        raise SystemExit(f"today's spiral differs from the model: {ours} vs {mine}")
    rec = spiral_runs(m, Di, "rec")

    def kgs(runs):
        return sum(r.kg for r in runs)

    j_rec = [(6000.0, rec[0].depth(rec[0].total), "الأسمك تكمل " + V.svg("e.big", rec.big) + " تحت الحد"),
             (12000.0, rec[2].depth(0.0), "السفلى تبدأ " + V.svg("e.lap", rec.lap) + " قبل الحد")]
    j_today = [(6000.0, 6000.0, "الحد: لا وصلة"), (12000.0, 12000.0, "الحد: لا وصلة")]

    head = ("<h1>خازوقك: " + mm("h.L", L) + "، رئيسي Ø" + S("h.dl", DL) + "، وحلزون بثلاث zones</h1>"
            "<p class='lead'>هذا ما سينتجه RebarX من أرقامك. كل رقم محسوب من نموذج المشروع <code>tools/rebarx/pile_model.py</code>. "
            "<b>افترضتُ</b> قطر الخازوق " + mm("h.D", D) + " والغطاء " + mm("h.c", C) + " لأنك لم تذكرهما، فصحّحهما إن اختلفا. "
            "الـ Projection هو القيمة التي يبدأ بها Settings: " + S("h.pphi", PROJ_PHI) + "Ø = " + mm("h.proj", proj)
            + " فوق الـ cut-off، وتقدر تمسحه.</p>")

    body = []
    body.append("<h2>ما تكتبه في الجداول</h2><table>"
                "<tr><th>الجدول</th><th>ما تكتبه</th></tr>"
                "<tr><td>Pile types</td><td>Diameter " + S("in.D", D) + "، Cover " + S("in.c", C) + "، Cage length " + S("in.L", L) + "</td></tr>"
                "<tr><td>Cage › Longitudinal</td><td>zone واحدة: Length " + S("in.LL", L) + "، Bar " + S("in.dl", DL) + "، Count عدد الأسياخ</td></tr>"
                "<tr><td>Cage › Spiral</td><td>" + "، ".join(
                    "zone " + S(f"in.z{i}", i + 1) + ": Length " + S(f"in.zl{i}", z["to"] - z["from"]) + "، Bar " + S(f"in.zb{i}", z["bar"])
                    + "، Pitch " + S(f"in.zp{i}", z["pitch"]) for i, z in enumerate(ZONES)) + "</td></tr>"
                "<tr><td>Settings</td><td>Stock length " + S("in.stock", STOCK) + "، Longitudinal lap " + S("in.llap", lap_phi_long, "{:,.1f}")
                + "Ø (= " + mm("in.llapmm", LAP_L) + ")، Spiral lap " + S("in.slap", LAP_PHI) + "Ø</td></tr></table>"
                "<p>الـ zones تُكتب من أعلى القفص لأسفل: الأولى أعلى " + mm("in.top", 6000) + ". RebarX يحسب From/To وحده.</p>")

    def block(key, runs, junctions, title, words, rec_mark):
        cls = "option recommended" if rec_mark else "option"
        badge = '<p class="badge">مُوصى به <cite>(#1214)</cite></p>' if rec_mark else ""
        figs = [(elevation(V, key, runs, lon, key + " elevation", junctions),
                 "الخازوق كله: الرئيسي بقطعتين ووصلتهما، والحلزون بثلاث zones وما يحدث عند كل حد."),
                (unrolled(V, key, runs, key + " unrolled"),
                 "تفريدة الحلزون: كل zone سيخ مفرود، مقسّم على أسياخ " + mm(key + ".st", STOCK) + "، والأحمر كل وصلة. "
                 "تحت كل صف: عدد القطع وطول الحلزون مفروداً.")]
        if rec_mark:
            figs.append((helix(V, key + "h1", Runs(runs[:2]) if False else runs, 5400, 6700, key + " at 6 m", R=60,
                               marks=[(6000.0, "الحد الأول", "")]), "مكبّر عند الحد الأول (" + mm(key + ".j1", 6000) + "): Ø" + S(key + ".j1a", 16) + " الأسمك تكمل لأسفل ملفوفة بجانب أول Ø" + S(key + ".j1b", 12) + "."))
            figs.append((helix(V, key + "h2", runs, 11400, 12600, key + " at 12 m", R=60,
                               marks=[(12000.0, "الحد الثاني", "")]), "مكبّر عند الحد الثاني (" + mm(key + ".j2", 12000) + "): أول سيخ بـ pitch " + S(key + ".p3", 150)
                         + " يبدأ قبل الحد ملفوفاً بجانب آخر سيخ بـ pitch " + S(key + ".p2", 100) + "."))
        wide = figs.pop(1)
        fig_html = "".join(f"<figure>{f}<figcaption>{c}</figcaption></figure>" for f, c in figs)
        fig_html = f"</div><figure>{wide[0]}<figcaption>{wide[1]}</figcaption></figure><div class='figs'>" + fig_html
        sums = ("<table><tr><th>المجموع لكل خازوق</th><td></td></tr>"
                "<tr><td>قطع الحلزون</td><td>" + S(key + ".pcs", sum(len(r.pieces) for r in runs)) + "</td></tr>"
                "<tr><td>طول الحلزون</td><td>" + mm(key + ".len", sum(r.length for r in runs)) + "</td></tr>"
                "<tr><td>وزن الحلزون</td><td>" + kg(key + ".kg", kgs(runs)) + "</td></tr></table>")
        return (f'<section class="{cls}">{badge}<h3>{title}</h3><p>{words}</p><div class="figs">{fig_html}</div>'
                f'<h3>تفريدة الأسياخ (BBS)</h3>{table(V, key, runs, lon)}{sums}</section>')

    body.append("<h2>كيف يُفرَّد</h2><div class='options'>")
    body.append(block("r", rec, j_rec, "بقاعدة <cite>#1214</cite> المُوصى بها",
                      "كل zone أسياخها الخاصة. عند " + mm("r.j1", 6000) + " يتغيّر القطر، فيكمل Ø" + S("r.d1", 16) + " لأسفل "
                      + mm("r.big", rec.big) + " (" + S("r.phi", LAP_PHI) + " × القطر الأكبر) ملفوفاً بجانب Ø" + S("r.d2", 12)
                      + "، بإعدادَي تغيّر القطر نفسيهما اللذين للرئيسي. عند " + mm("r.j2", 12000) + " القطر نفسه والـ pitch يتغيّر، فيبدأ "
                      "أول سيخ في الـ zone السفلى قبل الحد بـ " + mm("r.lap", rec.lap) + ". الزيادة على اليوم: "
                      + kg("r.plus", kgs(rec) - kgs(today)) + " لكل خازوق.", True))
    body.append(block("t", today, j_today, "ما يحسبه RebarX اليوم",
                      "كل zone تُقطع وحدها، ولا شيء يربطها بالتي تليها عند أي من الحدّين <cite>(#1214)</cite>.", False))
    body.append("</div>")
    return V, head, "".join(body)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--model", required=True)
    ap.add_argument("--out", required=True)
    a = ap.parse_args()
    m = B.load(a.model)
    V, head, body = build(m)
    t = (HERE / "page.html").read_text(encoding="utf-8")
    page = (t.replace("{{HEADER}}", head).replace("{{BODY}}", body)
            .replace("{{LAYOUT_CHECK}}", (HERE / "overlap.js").read_text(encoding="utf-8")))
    check(page, V)
    pathlib.Path(a.out).write_text(page, encoding="utf-8")
    for k, v in V.shown.items():
        print(ascii(k), ascii(v))


if __name__ == "__main__":
    main()
