import math, sys
sys.path.insert(0, sys.argv[1])
import pile_model as m
OUT = sys.argv[2]

def case(longi, **opts):
    return dict(settings=m.settings(40.0, 60.0, 40.0, **opts),
                types=[dict(mark="P1", diameter=1000.0, cover=75.0, cageLength=12000.0, piles=1)],
                longitudinal=[dict(type="P1", **z) for z in longi],
                spiral=[{"type": "P1", "from": 0.0, "to": 12000.0, "bar": 10.0, "pitch": 150.0}],
                ring=[{"type": "P1", "from": 0.0, "to": 12000.0, "bar": 16.0, "spacing": 2500.0}], piles=[])
def run(c):
    out = m.schedule(c)
    return out["types"][0], out["issues"]
size = [{"from": 0.0, "to": 6000.0, "count": 20, "bar": 25.0}, {"from": 6000.0, "to": 12000.0, "count": 20, "bar": 20.0}]
rise = [{"from": 0.0, "to": 6000.0, "count": 10, "bar": 25.0}, {"from": 6000.0, "to": 12000.0, "count": 20, "bar": 25.0}]
A1, iA1 = run(case(size)); A2, iA2 = run(case(size, lap_bar="Smaller"))
B1, iB1 = run(case(rise)); B2, iB2 = run(case(rise, added="AtZoneTop"))
U, iU = run(case([{"from": 0.0, "to": 12000.0, "count": 20, "bar": 25.0}]))
assert not (iA1 or iA2 or iB1 or iB2 or iU), (iA1, iA2, iB1, iB2, iU)
Di = A1["spiralInsideDiameter"]; assert Di == 830.0
def clear(d, n, dd=None): return (Di - d) * math.sin(math.pi / n) - (dd if dd is not None else d)
c25, c20, cpair, c40 = clear(25, 20), clear(20, 20), clear(25, 20, 45), clear(25, 40)
turn = math.hypot(math.pi * (850 - 10), 150)
extra_m = 3 * turn / 1000; extra_kg = extra_m * 10 ** 2 / 162
ring_len = [b for b in U["bars"] if b["role"] == "ring"][0]["length"]
def kg(d, L, n): return d * d / 162 * L / 1000 * n
def up25(L): return int(math.ceil(L / 25.0) * 25)

def bbs(t):
    rows = []
    for b in t["bars"]:
        role = {"longitudinal": "طولي", "spiral": "حلزون", "ring": "كانة"}[b["role"]]
        rows.append(f'<tr><td><bdi>{b["mark"]}</bdi></td><td>{role}</td><td><bdi>T{b["bar"]:.0f}</bdi></td>'
                    f'<td class="n">{b["length"]}</td><td class="n">{b["perPile"]}</td>'
                    f'<td class="n"><bdi>{b["from"]/1000:.2f}–{b["to"]/1000:.2f}</bdi></td></tr>')
    return ('<div class="scroll"><table><thead><tr><th>العلامة</th><th>النوع</th><th>السيخ</th><th>الطول مم</th>'
            '<th>لكل خازوق</th><th>من–إلى م</th></tr></thead><tbody>' + "".join(rows) + '</tbody></table></div>')

# ---- elevation: 12 m cage drawn 300 px tall
TOP, K = 34, 0.025
def y(mm): return TOP + mm * K
def elev(uid, label, runs, laps=(), rings=(), cuts=(), levels=(0, 12000), notes=()):
    s = [f'<svg viewBox="0 0 300 380" role="img" aria-label="{label}">',
         f'<defs><pattern id="h{uid}" width="6" height="6" patternUnits="userSpaceOnUse" patternTransform="rotate(45)">'
         f'<line x1="0" y1="0" x2="0" y2="6" class="hat"/></pattern></defs>',
         f'<rect x="105" y="{TOP}" width="90" height="{300 + 22}" class="conc"/>',
         f'<line x1="92" y1="{TOP}" x2="208" y2="{TOP}" class="cut"/>']
    for f, t in laps:
        s.append(f'<rect x="107" y="{y(f):.1f}" width="86" height="{(t - f) * K:.1f}" fill="url(#h{uid})"/>')
    for lv in rings:
        s.append(f'<line x1="112" y1="{y(lv):.1f}" x2="188" y2="{y(lv):.1f}" class="ring"/>')
    for x, f, t, cls, w, tag in runs:
        for xx in (x, 300 - x):
            s.append(f'<line x1="{xx}" y1="{y(f):.1f}" x2="{xx}" y2="{y(t):.1f}" class="{cls}" stroke-width="{w}"/>')
        if tag:
            s.append(f'<text x="214" y="{y((f + t) / 2) + 4:.1f}" class="lb {cls}t">{tag}</text>')
    for lv, name in cuts:
        s.append(f'<line x1="96" y1="{y(lv):.1f}" x2="204" y2="{y(lv):.1f}" class="sec"/>'
                 f'<text x="86" y="{y(lv) + 4:.1f}" class="lb" text-anchor="middle">{name}</text>')
    for lv in levels:
        s.append(f'<line x1="70" y1="{y(lv):.1f}" x2="100" y2="{y(lv):.1f}" class="tick"/>'
                 f'<text x="66" y="{y(lv) + 4:.1f}" class="lb" text-anchor="end">{lv / 1000:.2f}</text>')
    for lv, text in notes:
        s.append(f'<text x="214" y="{y(lv) + 4:.1f}" class="lb note">{text}</text>')
    s.append(f'<text x="150" y="20" class="lb" text-anchor="middle">{label}</text></svg>')
    return "".join(s)

# ---- section: 1000 mm pile drawn 200 px across
CX, CY, S = 130, 140, 0.2
def sect(title, bars, gap, value, note=""):
    s = [f'<svg viewBox="0 0 260 262" role="img" aria-label="{title}: {value}">',
         f'<circle cx="{CX}" cy="{CY}" r="100" class="conc"/>',
         f'<circle cx="{CX}" cy="{CY}" r="{420 * S}" class="sp" stroke-width="2" fill="none"/>']
    pos = []
    for ang, rmm, d, cls in bars:
        a = math.radians(ang)
        cx, cy = CX + rmm / 2 * S * math.cos(a), CY + rmm / 2 * S * math.sin(a)
        pos.append((cx, cy, d * S / 2))
        s.append(f'<circle cx="{cx:.2f}" cy="{cy:.2f}" r="{d * S / 2:.2f}" class="{cls}f"/>')
    (x1, y1, r1), (x2, y2, r2) = pos[gap[0]], pos[gap[1]]
    L = math.hypot(x2 - x1, y2 - y1); ux, uy = (x2 - x1) / L, (y2 - y1) / L
    p1, p2 = (x1 + ux * r1, y1 + uy * r1), (x2 - ux * r2, y2 - uy * r2)
    mx, my = (p1[0] + p2[0]) / 2, (p1[1] + p2[1]) / 2
    s.append(f'<line x1="{p1[0]:.2f}" y1="{p1[1]:.2f}" x2="{p2[0]:.2f}" y2="{p2[1]:.2f}" class="dim"/>'
             f'<line x1="{mx:.2f}" y1="{my - 3:.2f}" x2="{mx:.2f}" y2="30" class="lead"/>'
             f'<text x="{mx:.2f}" y="24" class="lb val" text-anchor="middle">{value}</text>'
             f'<text x="{CX}" y="256" class="lb" text-anchor="middle">{title}</text>')
    if note:
        s.append(f'<text x="{CX}" y="{CY + 4}" class="lb mut" text-anchor="middle">{note}</text>')
    s.append('</svg>')
    return "".join(s)

ring20 = lambda d, rmm, cls, off=0.0: [(-99 + off + k * 18, rmm, d, cls) for k in range(20)]
delta = math.degrees(22.5 / 403.75)
pairs = []
for k in range(20):
    f0 = -99 - delta / 2 + k * 18
    pairs += [(f0, 805, 25, "t25"), (f0 + delta, 810, 20, "t20")]
singles = [(-94.5 + k * 9, 805 if k % 2 == 0 else 810, 25 if k % 2 == 0 else 20, "t25" if k % 2 == 0 else "t20") for k in range(40)]
secA = sect("A-A @ 3.00 · 20T25", ring20(25, 805, "t25"), (0, 1), f"{c25:.1f}")
secB = sect("B-B @ 6.50 · option 1", pairs, (1, 2), f"{cpair:.1f}", "20 pairs")
secB2 = sect("B-B · option 2 (calculation)", singles, (0, 1), f"{c40:.1f}", "40 bars")
secC = sect("C-C @ 9.00 · 20T20", ring20(20, 810, "t20"), (0, 1), f"{c20:.1f}")

T25, T20, AD = ("t25", 3), ("t20", 2.4), ("t25", 3)
def lg(x, f, t, kind, tag): return (x, f, t, kind[0], kind[1], tag)
sheet = elev("s", "P1 · elevation", [lg(117, 0, 7000, T25, "20T25"), lg(123, 6000, 12000, T20, "20T20")],
             laps=[(6000, 7000)], cuts=[(3000, "A"), (6500, "B"), (9000, "C")], levels=(0, 6000, 7000, 12000))
d1a = elev("a", "larger bar: lap 1000", [lg(117, 0, 7000, T25, "20T25"), lg(123, 6000, 12000, T20, "20T20")],
           laps=[(6000, 7000)], levels=(0, 6000, 7000, 12000))
d1b = elev("b", "smaller bar: lap 800", [lg(117, 0, 6800, T25, "20T25"), lg(123, 6000, 12000, T20, "20T20")],
           laps=[(6000, 6800)], levels=(0, 6000, 6800, 12000))
d3a = elev("c", "added bars from 5.00", [lg(117, 0, 12000, T25, "10T25"), lg(124, 5000, 12000, AD, "+10T25")],
           laps=[(5000, 6000)], levels=(0, 5000, 6000, 12000))
d3b = elev("d", "added bars from 6.00", [lg(117, 0, 12000, T25, "10T25"), lg(124, 6000, 12000, AD, "+10T25")],
           levels=(0, 6000, 12000))
lvA, lvB, lvC = [0, 2500, 5000, 7500, 10000], [i * 2400 for i in range(6)], [0, 2500, 5000, 7500, 10000, 12000]
uni = [lg(117, 0, 12000, T25, "20T25")]
r1 = elev("e", "even, both ends: 6 @ 2.40", uni, rings=lvB, levels=(0, 12000))
r2 = elev("f", "exact from top: 5 @ 2.50", uni, rings=lvA, levels=(0, 10000, 12000), notes=[(11000, "2.00 no ring")])
r3 = elev("g", "exact + bottom ring: 6", uni, rings=lvC, levels=(0, 10000, 12000))

def helix(uid, label, extra):
    s = [f'<svg viewBox="0 0 300 250" role="img" aria-label="{label}">',
         f'<rect x="100" y="34" width="100" height="196" class="conc"/>',
         f'<line x1="86" y1="34" x2="214" y2="34" class="cut"/>',
         f'<line x1="108" y1="34" x2="108" y2="230" class="t25" stroke-width="3"/>',
         f'<line x1="192" y1="34" x2="192" y2="230" class="t25" stroke-width="3"/>']
    yy, steps = 40.0, []
    if extra:
        steps += [7.0] * 3
    steps += [33.0] * 6
    for i, p in enumerate(steps):
        s.append(f'<line x1="104" y1="{yy:.1f}" x2="196" y2="{yy + p / 2:.1f}" class="sp" stroke-width="2"/>'
                 f'<line x1="196" y1="{yy + p / 2:.1f}" x2="104" y2="{yy + p:.1f}" class="sp back" stroke-width="2"/>')
        yy += p
    if extra:
        s.append('<text x="214" y="50" class="lb val">+1½ turns</text>')
    s.append(f'<text x="214" y="{150 if extra else 120}" class="lb mut">pitch 150</text>'
             f'<text x="150" y="20" class="lb" text-anchor="middle">{label}</text></svg>')
    return "".join(s)
h1, h2 = helix("i", "T10 spiral: ACI end turns", True), helix("j", "T10 spiral: as the workbook", False)

def fig(svg, cap, rec=False, badge=""):
    b = f'<span class="badge">{badge}</span>' if badge else ""
    return f'<figure class="opt{" rec" if rec else ""}">{svg}<figcaption>{b}{cap}</figcaption></figure>'

kgA = A1["kgPerPile"]; rows8 = []
up_total = 0.0
for b in A1["bars"]:
    L2 = up25(b["length"]); up_total += kg(b["bar"], L2, b["perPile"])
    rows8.append(f'<tr><td><bdi>{b["mark"]}</bdi></td><td><bdi>T{b["bar"]:.0f}</bdi></td><td class="n">{b["length"]}</td>'
                 f'<td class="n">{L2}</td></tr>')
tbl8 = ('<div class="scroll"><table><thead><tr><th>العلامة</th><th>السيخ</th><th>مم صحيح (الآن)</th><th>لأعلى 25 مم</th>'
        '</tr></thead><tbody>' + "".join(rows8) + f'<tr><td colspan="2">وزن الخازوق كجم</td><td class="n">{kgA:.1f}</td>'
        f'<td class="n">{up_total:.1f}</td></tr></tbody></table></div>')

page = open(sys.argv[3], encoding="utf-8").read()
for k, v in dict(SHEET=sheet, SECA=secA, SECB=secB, SECC=secC, BBS=bbs(A1),
                 D1=fig(d1a, f'السيخ الأكبر: <bdi>T25</bdi> حتى <bdi>7.00</bdi> م. وزن الخازوق <bdi>{A1["kgPerPile"]:.1f}</bdi> كجم.', True, "الخيار الموصى به")
                    + fig(d1b, f'السيخ الأصغر: <bdi>T25</bdi> حتى <bdi>6.80</bdi> م. وزن الخازوق <bdi>{A2["kgPerPile"]:.1f}</bdi> كجم.', False, "الخيار الآخر"),
                 D3=fig(d3a, f'تبدأ الأسياخ العشرة المضافة على <bdi>5.00</bdi> م، بطول تراكب فوق قطاعها: <bdi>P1-02 T25 L=7000</bdi>. الوزن <bdi>{B1["kgPerPile"]:.1f}</bdi> كجم.', True, "الخيار الموصى به")
                    + fig(d3b, f'تبدأ عند <bdi>6.00</bdi> م، بداية قطاعها كما كُتبت: <bdi>P1-02 T25 L=6000</bdi>. الوزن <bdi>{B2["kgPerPile"]:.1f}</bdi> كجم.', False, "الخيار الآخر"),
                 B2SEC=fig(secB, f'الخيار 1: الصافي بين زوج وزوج <bdi>{cpair:.1f}</bdi> مم.', True, "موصى به")
                    + fig(secB2, f'الخيار 2: كأن الأربعين سيخاً موزعة بالتساوي، والحساب بالسيخ الأكبر: <bdi>{c40:.1f}</bdi> مم.'),
                 RINGS=fig(r1, f'6 كانات كل <bdi>2.40</bdi> م، واحدة عند كل طرف.', True, "موصى به")
                    + fig(r2, 'كما الآن: 5 كانات كل <bdi>2.50</bdi> م، وآخر <bdi>2.00</bdi> م بلا كانة.')
                    + fig(r3, '5 كل <bdi>2.50</bdi> م، وكانة سادسة عند القاع.'),
                 HELIX=fig(h1, f'لفة ونصف إضافية عند كل طرف: 83 لفة بدل 80، و<bdi>+{extra_m:.1f}</bdi> م من <bdi>T10</bdi> (<bdi>+{extra_kg:.1f}</bdi> كجم) لكل خازوق.', True, "موصى به")
                    + fig(h2, 'كما ملفك: 80 لفة، بلا لفات عند الطرفين.'),
                 TBL8=tbl8, C25=f"{c25:.1f}", C20=f"{c20:.1f}", CPAIR=f"{cpair:.1f}", C40=f"{c40:.1f}",
                 RINGLEN=str(ring_len)).items():
    page = page.replace("{{" + k + "}}", v)
assert "{{" not in page, page[page.index("{{"):page.index("{{") + 40]
open(OUT, "w", encoding="utf-8", newline="\n").write(page)
print("written", len(page), "chars; clears", round(c25, 1), round(c20, 1), round(cpair, 1), round(c40, 1),
      "turn", round(turn, 1), "extra", round(extra_m, 2), round(extra_kg, 2), "ring", ring_len, "kg25", round(up_total, 1))
