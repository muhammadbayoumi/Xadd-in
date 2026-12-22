"""#1329, round 2: several ways to draw a pile against its cap in sheet 2's elevation, for the owner to choose
(«اعمل اكتر من طريقة للعرض وانا هختار», 2026-12-21, after «يجب وضع نسبة اكثر منطقية بحيث شكل الخازوق كعرض لا يتعدى سمك
الpilecap»).

Every model number comes from probe1329.json, written by ProbeCapWidthTests (not committed) from RebarXSheet2.Of and
ElevationScene.Draw on main ad27c09a (main f82191eb differs only by the release commit). The inputs are the probe's: an
18 m cage, a 1500 mm cap, embedment 75 mm. Each option's numbers are computed here from those values, and asserted.

    python -I build2.py <probe1329.json> <out.html> <repository root>
"""
import html, json, pathlib, sys

HERE = pathlib.Path(__file__).resolve().parent
rows = json.loads(pathlib.Path(sys.argv[1]).read_text(encoding="utf-8"))
R = {(r["d"], r["cap"]): r for r in rows}

# inputs (the probe's)
CAGE, CAP_T, EMBED, ACROSS = 18000.0, 1500.0, 75.0, 20.0     # mm, mm, mm, 1:20 across (RebarXSheet2.ElevationRatio)
PILES = (600, 1500, 1800)

# from the model
BOX = R[(600, None)]["elevW"]                    # the elevation's box, mm on paper
CAGE_H = R[(600, 1500)]["cageH"]                 # the cage as drawn, mm
CAP_H = R[(600, 1500)]["capH"]                   # the cap's thickness as drawn, mm
assert all(R[(d, 1500)]["capH"] == CAP_H and R[(d, 1500)]["cageH"] == CAGE_H for d in PILES)
V = CAGE / CAGE_H                                # the vertical scale, 1:V
assert abs(CAP_T / V - CAP_H) < 0.01
ROOM = CAGE_H * (1 + (CAP_T - EMBED) / CAGE)     # the 524 mm room beside the cap (RebarXSheet2.CageHeight)
assert abs(ROOM - 524) < 0.01


def cap_width(d, r):
    """The cap's drawn width at 1:r across, mm: 1.5 D each side of the axis (ElevationScene.CapHalfWidth, CapRoom = 110
    page px of D/110) and the break lines' zigzag, 4 page px each side."""
    return (3 * d + 8 * d / 110) / r


for d in PILES:                                  # the rule reproduces the model's today
    assert abs(cap_width(d, ACROSS) - R[(d, 1500)]["capW"]) < 0.01, d
    assert abs(d / ACROSS - R[(d, 1500)]["pileW"]) < 1e-9
LEAST_ROOM = (cap_width(600, ACROSS) - 600 / ACROSS) / 2   # the least room beside the pile drawn today (D600), which holds CAP TOP
TODAY_REFUSED = [d for d in PILES if R[(d, 1500)]["result"] != "ok"]
assert TODAY_REFUSED == [1500, 1800]


def option(key, across_of, cap_h_of=lambda d: CAP_H):
    out = {}
    for d in PILES:
        r = across_of(d)
        cap_h = cap_h_of(d)
        pile = d / r
        cw = cap_width(d, r)
        out[d] = dict(r=r, pile=pile, cap_h=cap_h, cap_w=min(cw, BOX), clipped=cw > BOX, room=(cw - pile) / 2,
                      ratio=pile / cap_h)
    return out


# T: today, with the owner's break-line answer (#1329 -7909260086): a cap wider than the box stops at its edges
T = option("T", lambda d: ACROSS)
# 1: the owner's rule as he wrote it: 1:20 across, unless the pile would then be drawn wider than the cap is thick
O1 = option("1", lambda d: max(ACROSS, d / CAP_H))
# 2: the elevation in true proportion: across at the vertical's scale, for every pile
O2 = option("2", lambda d: V)
# 3: a milder cap: 1:20 across, unless the pile would be drawn wider than 1.5 x the cap's thickness
O3 = option("3", lambda d: max(ACROSS, d / (1.5 * CAP_H)))
# 4: 1:20 across kept, and the cap drawn at 1:20 down too; the shaft takes the rest of the room
O4 = option("4", lambda d: ACROSS, lambda d: CAP_T / ACROSS)

# the asserts that make each option what it says
for d in PILES:
    assert T[d]["pile"] == d / 20
    assert O1[d]["pile"] <= CAP_H + 1e-9 and (O1[d]["r"] == 20 or abs(O1[d]["pile"] - CAP_H) < 1e-9)
    assert abs(O2[d]["r"] - V) < 1e-12
    assert O3[d]["pile"] <= 1.5 * CAP_H + 1e-9
    assert O4[d]["cap_h"] == 75 and O4[d]["pile"] == d / 20
assert O1[600]["r"] == 20 and O3[600]["r"] == 20               # D600 is unchanged by 1 and 3
assert O2[600]["room"] < LEAST_ROOM                            # 2 leaves D600 too little room for CAP TOP
assert T[1500]["clipped"] and T[1800]["clipped"] and O4[1500]["clipped"]
assert not any(o[d]["clipped"] for o in (O1, O2, O3) for d in PILES)

f1 = lambda v: f"{v:.1f}"
esc = html.escape
K = 1.4                                                       # px per mm on paper


def panel(d, o, label):
    """The head of the elevation for one pile under one option: the box's width, the cap's band with its break lines
    (or the box's edge), the pile's shaft below the soffit, 1 mm = 1.4 px."""
    p = o[d]
    shaft = 70.0                                             # mm of shaft shown under the soffit
    above = p["cap_h"] * (CAP_T - EMBED) / CAP_T             # the cap above the cut-off, drawn
    below = p["cap_h"] - above
    h = 12 + p["cap_h"] + shaft + 6
    W, H = (BOX + 20) * K, (h + 50) * K
    x0, cx, y_top = 10 * K, (10 + BOX / 2) * K, 28 * K
    s = [f'<svg viewBox="0 0 {W:.1f} {H:.1f}" width="{W:.0f}" aria-label="{esc(label)} D{d}">']
    s.append(f'<rect x="{x0:.1f}" y="{16 * K:.1f}" width="{BOX * K:.1f}" height="{(h + 2) * K:.1f}" class="box"/>')
    cw = p["cap_w"]
    s.append(f'<rect x="{cx - cw * K / 2:.1f}" y="{y_top:.1f}" width="{cw * K:.1f}" height="{p["cap_h"] * K:.1f}" class="cap"/>')
    for side in (-1, 1):
        x = cx + side * cw * K / 2
        m = y_top + p["cap_h"] * K / 2
        s.append(f'<path d="M{x:.1f} {y_top - 4:.1f}V{m - 5:.1f}l{-side * 4} 3l{side * 8} 4l{-side * 4} 3V{y_top + p["cap_h"] * K + 4:.1f}" class="brk"/>')
    soffit = y_top + p["cap_h"] * K
    cut = y_top + above * K
    s.append(f'<path d="M{cx - p["pile"] * K / 2:.1f} {cut:.1f}V{soffit + shaft * K:.1f}M{cx + p["pile"] * K / 2:.1f} {cut:.1f}V{soffit + shaft * K:.1f}" class="face"/>')
    s.append(f'<rect x="{cx - p["pile"] * K / 2:.1f}" y="{soffit:.1f}" width="{p["pile"] * K:.1f}" height="{shaft * K:.1f}" class="pile"/>')
    s.append(f'<path d="M{x0:.1f} {cut:.1f}h{BOX * K:.1f}" class="cutoff"/>')
    s.append(f'<text x="{x0 + 4:.1f}" y="{11 * K:.1f}" class="t">D{d}</text>')
    y1 = (h + 30) * K
    s.append(f'<text x="{x0 + 4:.1f}" y="{y1:.1f}" class="n">pile {f1(p["pile"])} mm · cap {f1(p["cap_h"])} thick · pile/cap {p["ratio"]:.2f}</text>')
    warn = []
    if p["clipped"]:
        warn.append("cap stops at the box's edges")
    if p["room"] < LEAST_ROOM - 1e-9:
        warn.append(f"room {f1(p['room'])} < {f1(LEAST_ROOM)} for CAP TOP")
    cls = "bad" if warn else "n"
    s.append(f'<text x="{x0 + 4:.1f}" y="{y1 + 16:.1f}" class="{cls}">across 1:{p["r"]:.1f} · cap {f1(p["cap_w"])} wide{(" · " + "; ".join(warn)) if warn else ""}</text>')
    s.append("</svg>")
    return "".join(s)


OPTS = [
    ("1", O1, "Recommended. 1. The pile no wider than the cap is thick",
     "Your rule as you wrote it. The elevation stays 1:20 across; only when that would draw the pile wider than the cap "
     f"is thick ({f1(CAP_H)} mm here) does the across scale shrink, just enough. D600 is unchanged; D1500 and D1800 are "
     f"drawn {f1(CAP_H)} mm wide. <i>Source: your answer of 2026-12-21 on #1329.</i> Cost: from D1500 up, the across scale "
     "differs from pile to pile, and a pile wider than its cap is thick (D1800 under a 1500 cap) is drawn as wide as the cap is thick."),
    ("2", O2, "2. True proportion: across at the vertical's scale",
     f"The elevation is drawn 1:{V:.1f} both ways, so the pile and the cap stand in their real ratio: D1500 is as wide as "
     "a 1500 cap is thick, and D1800 is 1.2 times. Cost: every pile is drawn narrower, D600 only "
     f"{f1(O2[600]['pile'])} mm, and its cap leaves {f1(O2[600]['room'])} mm beside it, less than CAP TOP needs."),
    ("3", O3, "3. A milder limit: the pile up to 1.5 times the cap's thickness",
     f"As 1, with the limit at 1.5 × the cap's drawn thickness ({f1(1.5 * CAP_H)} mm). The pile keeps more of its width "
     "and still stands under the cap. <i>The 1.5 is this session's own figure.</i>"),
    ("4", O4, "4. The cap at 1:20 both ways, the shaft squeezed",
     f"The pile stays 1:20 across, and the cap is drawn at 1:20 down as well: {f1(O4[1500]['cap_h'])} mm thick. The "
     f"shaft takes what is left of the {f1(ROOM)} mm room, so the elevation has two vertical scales (the cap's and "
     "the cage's). D1500 is as wide as its cap is thick; D1800 still 1.2 times, and from D1500 the cap stops at the box's edges."),
]



# ---- #1335 QA2 and QA3: the dimension's gap, tick and extension, read from the platform's code --------------------
import re
REPO = pathlib.Path(sys.argv[3])
code = (REPO / "platform/mbi.platform/Drawing/DimensionLayout.cs").read_text(encoding="utf-8")
lab = (REPO / "platform/mbi.platform/Drawing/Label.cs").read_text(encoding="utf-8")
dip = lambda name, src: float(re.search(rf"const double {name} = ([0-9.]+);", src).group(1))
MM = 25.4 / 96                                                  # one DIP on paper, mm
PLAT = dict(gap=dip("HaloDip", lab) * MM, tick=2 * dip("TickDip", code) * MM * 2 ** 0.5, over=dip("OvershootDip", code) * MM,
            off=dip("GapDip", code) * MM)
REV7 = dict(gap=1.0, tick=2.4, over=1.0, off=1.0)               # rev 7's build.py:685-704 and :722 (the owner's reference page)
assert abs(PLAT["gap"] - 0.529) < 1e-3 and abs(PLAT["tick"] - 2.993) < 1e-3 and abs(PLAT["over"] - 1.5875) < 1e-4


def dim_panel(v, label):
    """A 30 mm horizontal dimension of 3.5 mm text, 6 mm off a measured edge, at 8 times its paper size."""
    k, L, off, th = 8.0, 30.0, 6.0, 3.5
    x0, y_obj = 12 * k, 8 * k
    y = y_obj + off * k
    t = v["tick"] / 2 / 2 ** 0.5 * k
    s = [f'<svg viewBox="0 0 {(L + 24) * k:.0f} {(off + 16) * k:.0f}" width="{(L + 24) * k:.0f}" aria-label="{esc(label)}">']
    s.append(f'<path d="M{x0 - 8 * k:.1f} {y_obj:.1f}h{(L + 16) * k:.1f}" class="obj"/>')
    for x in (x0, x0 + L * k):
        s.append(f'<path d="M{x:.1f} {y_obj + v["off"] * k:.1f}V{y + v["over"] * k:.1f}" class="dl"/>')
        s.append(f'<path d="M{x - t:.1f} {y + t:.1f}L{x + t:.1f} {y - t:.1f}" class="tk"/>')
    s.append(f'<path d="M{x0:.1f} {y:.1f}h{L * k:.1f}" class="dl"/>')
    s.append(f'<text x="{x0 + L * k / 2:.1f}" y="{y + v["gap"] * k + th * 0.8 * k:.1f}" text-anchor="middle" style="font-size:{th * k:.0f}px" class="dt">A = 1,050</text>')
    s.append(f'<text x="6" y="{(off + 15) * k:.0f}" class="t" style="font-size:{1.9 * k:.0f}px">{esc(label)}</text></svg>')
    return "".join(s)


qa = (f'<section id="qa"><h2>Two sizes for every dimension line (#1335, QA2 and QA3)</h2>'
      f'<p>Each drawing is a 30 mm dimension with 3.5 mm text, drawn 8 times its paper size. Text below the line (here, Below).</p>'
      f'<table><tr><th></th><th>Platform today (recommended)</th><th>Rev 7 page</th></tr>'
      f'<tr><td>QA2: line to text</td><td>{PLAT["gap"]:.2f} mm (Label.HaloDip, the CAD writer\'s DimensionLineGap too)</td><td>{REV7["gap"]:.1f} mm</td></tr>'
      f'<tr><td>QA3: tick length, 45°</td><td>{PLAT["tick"]:.2f} mm</td><td>{REV7["tick"]:.1f} mm</td></tr>'
      f'<tr><td>QA3: extension past the line</td><td>{PLAT["over"]:.2f} mm</td><td>{REV7["over"]:.1f} mm</td></tr>'
      f'<tr><td>QA3: extension gap off the object</td><td>{PLAT["off"]:.2f} mm</td><td>{REV7["off"]:.1f} mm</td></tr></table>'
      f'<div class=row>{dim_panel(PLAT, "Platform sizes (recommended)")}{dim_panel(REV7, "Rev 7 sizes")}</div></section>')

css = """body{font:15px/1.6 Segoe UI,system-ui,sans-serif;margin:24px;color:var(--ink);background:var(--bg);max-width:1150px}
:root{--ink:#1d1d1b;--bg:#faf9f5;--mut:#6b6b66;--line:#d6d3c9;--bad:#b4442c;--cap:#e9e4d6;--pile:#d8d2c2;--rec:#2f7d4f;color-scheme:light dark}
@media (prefers-color-scheme:dark){:root{--ink:#ecebe6;--bg:#1f1e1c;--mut:#a3a19a;--line:#45433e;--cap:#3a372f;--pile:#4a463c;--bad:#e08a72;--rec:#6fbf8f}}
.row{display:flex;flex-wrap:wrap;gap:10px}.box{fill:none;stroke:var(--mut);stroke-dasharray:6 4}.cap{fill:var(--cap);stroke:none}
.pile{fill:var(--pile);stroke:var(--ink);stroke-width:.8}.face{stroke:var(--ink);stroke-width:.8;stroke-dasharray:3 3;fill:none}
.brk{fill:none;stroke:var(--ink);stroke-width:.8}.cutoff{stroke:var(--mut);stroke-width:.6;stroke-dasharray:10 3 2 3}
.t{font-size:13px;font-weight:600;fill:var(--ink)}.n{font-size:11.5px;fill:var(--ink)}.bad{font-size:11.5px;fill:var(--bad)}
table{border-collapse:collapse;margin:8px 0}td,th{border:1px solid var(--line);padding:3px 9px;text-align:right}th:first-child,td:first-child{text-align:left}
section{border-top:1px solid var(--line);margin-top:22px}section.rec h2{color:var(--rec)}#layout-check{white-space:pre;color:var(--bad)}
.strip{font-size:13px;color:var(--mut)}.obj{stroke:var(--ink);stroke-width:2}.dl{stroke:var(--ink);stroke-width:2.4;fill:none}.tk{stroke:var(--ink);stroke-width:4}.dt{fill:var(--ink)}"""

body = []
for key, o, title, text in [("T", T, "Today (with the break-line answer)",
                             "The pile at 1:20 across, the cap at the cage's 1:{:.1f} down: the pile is drawn up to 2.2 times as wide as the cap is thick.".format(V))] + OPTS:
    cls = ' class="rec"' if title.startswith("Recommended") else ""
    body.append(f'<section{cls} id="opt-{key}"><h2>{esc(title)}</h2><p>{text}</p><div class=row>'
                + "".join(panel(d, o, title.split(".")[0] if key != "T" else "Today") for d in PILES) + "</div></section>")

head = "".join(f"<th>D{d}</th>" for d in PILES)
trow = lambda name, o: f"<tr><td>{name}</td>" + "".join(f"<td>{f1(o[d]['pile'])} / {f1(o[d]['cap_h'])}</td>" for d in PILES) + "</tr>"
table = (f"<table><tr><th>Pile drawn / cap drawn thick, mm</th>{head}</tr>" + trow("Today", T) + trow("1 (recommended)", O1)
         + trow("2", O2) + trow("3", O3) + trow("4", O4) + "</table>")

page = f"""<!DOCTYPE html><html lang="en"><head><meta charset="utf-8"><title>Sheet 2: the pile against its cap</title>
<meta name="viewport" content="width=device-width,initial-scale=1"><meta name="claude:search" content="Ways to draw a reinforced pile's width against its pile cap's thickness in a vertically compressed elevation, side by side at scale, for D600, D1500 and D1800 under a 1500 mm cap.">
<style>{css}</style></head><body>
<p class=strip>Revisions: this page · <a href="rev-1.html">rev 1 (the first round: B / A / C, and the arc dimension's text)</a></p>
<h1>Sheet 2: how wide the pile is drawn against its cap (#1329)</h1>
<p>You asked for a more logical ratio, with the pile's drawn width no more than the cap's thickness, and then for several
ways to choose from. Each way below is drawn for D600, D1500 and D1800 under a 1500 mm cap on an 18 m cage, the head of the
elevation at its sheet size (1 mm = 1.4 px). Every number is from the RebarX model on main: the elevation's box is
{f1(BOX)} mm wide, and the cage is drawn {f1(CAGE_H)} mm tall, 1:{V:.1f} down, so a 1500 mm cap is {f1(CAP_H)} mm
thick on paper while the pile is 1:20 across. Your break-line answer (a cap wider than the box stops at its edges) stands in every way.</p>
{table}
{''.join(body)}
{qa}
<pre id="layout-check" hidden></pre>
<script>{(HERE / "overlap.js").read_text(encoding="utf-8")}</script></body></html>"""
pathlib.Path(sys.argv[2]).write_text(page, encoding="utf-8")
for name, o in [("T", T), ("1", O1), ("2", O2), ("3", O3), ("4", O4)]:
    print(name, "; ".join(f"D{d}: pile {o[d]['pile']:.2f} cap {o[d]['cap_h']:.2f}x{o[d]['cap_w']:.2f} 1:{o[d]['r']:.2f} room {o[d]['room']:.1f}" for d in PILES))
print("V", round(V, 3), "least room", round(LEAST_ROOM, 2))
