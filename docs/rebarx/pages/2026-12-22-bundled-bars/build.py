"""Problem 2 of #1494: bundled longitudinal bars (13 pairs of T32 in the old drawing). Options drawn on the old pile.

    python build.py bars.txt issues.txt index.html

Inputs are the pile as typed (Ø1000, cover 100, spiral T16, 26T32 to 20,900 then 13T32, lap 1,400, stock 12,000,
projection 1,700, cage 24,900) and problem 1's decision (bars that stop end at the zone's end, #1494 -7954944071).
The builder measures clear spacing the way PileScheduleBuilder does (bars on the spiral's inside circle less a bar,
the chord between neighbours less their widths) and asserts it reproduces the tool's S-01 numbers (issues.txt), and
cuts bars as StockPieces does, asserting it reproduces the tool's marks (bars.txt).
"""
import html, math, pathlib, re, sys

HERE = pathlib.Path(__file__).resolve().parent
D, COVER, SPIRAL, BAR = 1000.0, 100.0, 16.0, 32.0
STOCK, LAP, PROJ, CAGE, SPLIT, MIN_CLEAR = 12000.0, 1400.0, 1700.0, 24900.0, 20900.0, 100.0
KGM = BAR * BAR / 162.0
INNER = D - 2 * COVER - 2 * SPIRAL          # the spiral's inside diameter, 768
CIRCLE = INNER - BAR                        # the bars' centre circle, 736
PHI_N = BAR * math.sqrt(2)                  # EC2 8.9.1(2): a pair's equivalent diameter, 45.3
STAGGER = 1.3 * LAP                         # EC2 8.9.3(3): laps of a bundle's bars staggered by 1.3 l0


def chord(n):
    return CIRCLE * math.sin(math.pi / n)


def pieces(top, bottom, first=STOCK):
    out, start, length = [], top, first
    while True:
        if start + length >= bottom - 1e-6:
            out.append((start, bottom))
            return out
        out.append((start, start + length))
        start += length - LAP
        length = STOCK


def total(lines):
    return sum((b - a) * n for group, n in lines for a, b in group) / 1000 * KGM


def lst(lines):
    c = {}
    for group, n in lines:
        for a, b in group:
            c[round(b - a)] = c.get(round(b - a), 0) + n
    return " + ".join(f"{n}×{L:,}" for L, n in sorted(c.items(), key=lambda p: -p[0]))


def laps(group):
    return [(group[i + 1][0], group[i][1]) for i in range(len(group) - 1)]


def section(n_pos, per, at_lap, title):
    """A quarter-free whole section: n_pos positions, `per` bars side by side at each, plus one lapping bar if at_lap."""
    W, R, s = 300, 130, 130 / (D / 2)
    cx = cy = W / 2
    out = [f'<svg viewBox="0 0 {W} {W + 36}" aria-label="{html.escape(title)}" role="img">',
           f'<circle cx="{cx}" cy="{cy}" r="{R}" class="concrete"/>',
           f'<circle cx="{cx}" cy="{cy}" r="{(INNER / 2 + SPIRAL / 2) * s:.1f}" class="link" fill="none"/>']
    width = per + (1 if at_lap else 0)
    for i in range(n_pos):
        t = 2 * math.pi * i / n_pos - math.pi / 2
        for k in range(width):
            off = (k - (width - 1) / 2) * BAR
            x = cx + (CIRCLE / 2 * math.cos(t) - off * math.sin(t)) * s
            y = cy + (CIRCLE / 2 * math.sin(t) + off * math.cos(t)) * s
            out.append(f'<circle cx="{x:.2f}" cy="{y:.2f}" r="{BAR / 2 * s:.2f}" class="{"lapbar" if k == width - 1 and at_lap else "bar"}"/>')
    out.append(f'<text x="{cx}" y="{W + 22}" text-anchor="middle">{html.escape(title)}</text></svg>')
    return "".join(out)


def main(bars_txt, issues_txt, out):
    # 1. the tool's spacing, reproduced
    tool = [dict(re.findall(r"(\w+)=([^;\s]+)", l)) for l in pathlib.Path(issues_txt).read_text().splitlines() if "S-01" in l]
    single = chord(26) - BAR
    single_lap = chord(26) - 2 * BAR
    assert abs(single - float(tool[0]["clear"])) < 0.01 and abs(single_lap - float(tool[1]["clear"])) < 0.01
    # 2. the tool's cutting, reproduced (today's run-on), then problem 1's zone-end rule
    tl = {}
    for l in pathlib.Path(bars_txt).read_text(encoding="utf-8").splitlines():
        kv = dict(re.findall(r"(\w+)=(\S*)", l))
        if kv.get("Role") == "Longitudinal":
            tl[round(float(kv["Length"]))] = tl.get(round(float(kv["Length"])), 0) + int(kv["PerPile"])
    today = [(pieces(-PROJ, CAGE), 13), (pieces(-PROJ, SPLIT + LAP), 13)]
    assert lst(today) == " + ".join(f"{n}×{L:,}" for L, n in sorted(tl.items(), key=lambda p: -p[0])), lst(today)
    keep = pieces(-PROJ, CAGE)
    c_lines = [(keep, 13), (pieces(-PROJ, SPLIT), 13)]
    first_b = keep[0][1] - STAGGER + PROJ          # the pair's second bar: its first lap starts STAGGER above the first one's
    b = pieces(-PROJ, SPLIT, first=first_b)
    a_lines = [(keep, 13), (b, 13)]
    la, lb = laps(keep), laps(b)
    gap = min(abs(x0 - y1) if x0 > y1 else abs(y0 - x1) for x0, x1 in la for y0, y1 in lb)
    assert all(x1 <= y0 or y1 <= x0 for x0, x1 in la for y0, y1 in lb), "laps of one bundle overlap"
    assert abs((la[0][0] - lb[0][0]) - STAGGER) < 1e-6
    pair = chord(13) - 2 * BAR
    pair_lap3 = chord(13) - 3 * BAR
    pair_lap4 = chord(13) - 4 * BAR
    kg_c, kg_a = total(c_lines), total(a_lines)
    old = 4382.72
    ok = lambda v: f'<b class="{"ok" if v >= MIN_CLEAR else "bad"}">{v:,.1f} mm</b>'

    a = (f'<section class="option recommended" id="option-A"><span class="badge">الموصى به</span>'
         f'<h2>A · عمود «أسياخ في الحزمة» (1 أو 2 أو 3)، ووصلات أسياخ الحزمة متخالفة</h2>'
         f'<p class="outcome">13 حزمة × 2T32. المسافة الصافية بين الحزم: {ok(pair)} في الـ zone، و{ok(pair_lap3)} عند الوصلة (3 أسياخ جنب بعض). '
         f'T32: {lst(a_lines)} = <b>{kg_a:,.1f} kg</b></p>'
         f'<div class="pair">{section(13, 2, False, "13×2T32: zone")}{section(13, 2, True, "13×2T32: at a lap")}</div>'
         f'<p class="why">EC2 §8.9.3: حزمة من سيخين قطرها المكافئ φn = {PHI_N:.1f} مم (أكبر من 32)، فوصلات أسياخها لازم تتخالف '
         f'بمسافة لا تقل عن 1.3 l0 = {STAGGER:,.0f} مم، ومن غير أكتر من 4 أسياخ في أي مقطع. ACI 318-19 §25.6.1.7 بيقول نفس الكلام: '
         f'وصلات الأسياخ جوه الحزمة ما تتداخلش. علشان كده السيخ التاني في كل حزمة بيبدأ بقطعة {b[0][1] - b[0][0]:,.0f}، '
         f'ووصلاته عند {", ".join(f"{x:,.0f}–{y:,.0f}" for x, y in lb)}، بعيد عن وصلات الأول '
         f'({", ".join(f"{x:,.0f}–{y:,.0f}" for x, y in la)}) بفاصل {gap:,.0f}. التخالف ده بيزوّد وصلة على كل خط تاني: '
         f'+{kg_a - kg_c:,.1f} kg.</p>'
         f'<p class="why">S-01 هيفضل يحذّر عند الوصلة: {pair_lap3:,.1f} أقل من الـ 100 اللي اتكتبت. الـ 100 هنا رقم المستخدم، '
         f'والبرنامج بيحذّر بس. قيمة EN 1536 مش متأكد منها لسه.</p>'
         '<p>اختيارات المستخدم في Settings: تخالف وصلات الحزمة = 1.3 lap (EC2، الافتراضي) / lap واحد (أقل حاجة يسمح بيها ACI: من غير تداخل). '
         'وفي جدول الـ zones: أسياخ في الحزمة = فاضي أو 1 (منفرد) / 2 / 3. الـ 4 مرفوضة لأن EC2 §8.9.3 بيمنع وصل حزمة من أكتر من 3 أسياخ.</p></section>')
    c = (f'<section class="option" id="option-C"><h2>C · من غير حزم (البرنامج النهارده)</h2>'
         f'<p class="outcome">26T32 منفردة: المسافة الصافية {ok(single)} في الـ zone، و{ok(single_lap)} عند الوصلة. '
         f'T32: {lst(c_lines)} = <b>{kg_c:,.1f} kg</b></p>'
         f'<div class="pair">{section(26, 1, False, "26T32: zone")}{section(26, 1, True, "26T32: at a lap")}</div>'
         '<p class="why">ده مش اللي في اللوحة، وتحذير S-01 بيفضل طالع. علشان يختفي، المستخدم لازم يغيّر التصميم نفسه '
         '(عدد الأسياخ أو قطرها). القرار ده بتاع المصمم، مش بتاع اللوحة التنفيذية.</p></section>')
    refused = (f'<section class="option" id="refused"><h2>مش معروض كاختيار: وصلة الحزمة كلها في مقطع واحد</h2>'
               f'<p class="outcome">4 أسياخ جنب بعض عند الوصلة: {ok(pair_lap4)}. أطوال اللوحة القديمة (كل الأسياخ 12,000 من فوق) معناها كده.</p>'
               f'<p class="why">EC2 §8.9.3 بيسمح بالوصل من غير تخالف بس لحزمة من سيخين قطرها المكافئ أقل من 32 مم، '
               f'وهنا φn = {PHI_N:.1f}. وACI §25.6.1.7 بيمنع تداخل وصلات أسياخ الحزمة. علشان كده البرنامج مش هيعرضه.</p></section>')
    lead = ("المشكلة التانية في #1494: اللوحة القديمة فيها 26T32 على هيئة 13 حزمة من سيخين. البرنامج مفيهوش إدخال للحزم، "
            "فبيوزّع 26 سيخ منفرد. القياس والقطع بنفس قواعد البرنامج، والـ builder بيتأكد إنه بيطلع نفس أرقام S-01 "
            f"وعلامات البرنامج. كل الأوزان بقاعدة المشكلة 1: الأسياخ اللي بتقف بتنتهي عند حد الـ zone. اللوحة القديمة: {old:,.1f} kg.")
    srcs = ('<p><cite>EN 1992-1-1 §8.9.1(2)–(3), §8.9.3 (الوصل، والتخالف 1.3 l0، و4 أسياخ كحد أقصى في المقطع) · '
            'ACI 318-19 §25.6.1 (حزم لحد 4 أسياخ، والحزمة بتتعامل في الغطاء والمسافة كسيخ واحد بقطر مكافئ، ووصلات أسياخ الحزمة ما تتداخلش) · '
            'المسافة الصافية الأقل لاستخدام EN 1536 §7.5.2: نصها ما اتأكدش، والـ 100 هنا رقم دخّله المستخدم · '
            'البرنامج: PileScheduleBuilder (S-01 على الوتر)</cite></p>')
    tpl = (HERE / "page.html").read_text(encoding="utf-8")
    page = (tpl.replace("{{LANG}}", "ar").replace("{{DIR}}", "rtl")
            .replace("{{PAGE_TITLE}}", "RebarX #1494 problem 2: bundled bars")
            .replace("{{TITLE}}", "الأسياخ المزدوجة (الحزم): البرنامج يدخلها إزاي؟")
            .replace("{{LEAD}}", html.escape(lead)).replace("{{WARNINGS}}", "")
            .replace("{{OPTIONS}}", a + c + refused)
            .replace("{{LAYOUT_CHECK}}", (HERE / "overlap.js").read_text(encoding="utf-8"))
            .replace("</style>", ".bar{fill:var(--steel)}.lapbar{fill:#c2410c}.pair{display:flex;gap:8px;flex-wrap:wrap}"
                     ".pair svg{flex:1 1 220px;max-width:300px}b.ok{color:#15803d}b.bad{color:#b91c1c}</style>"))
    page = page.replace('<div class="options">', srcs + '<div class="options">', 1)
    pathlib.Path(out).write_text(page, encoding="utf-8")
    print(f"single {single:.1f}/{single_lap:.1f}  pair {pair:.1f}  lap3 {pair_lap3:.1f}  lap4 {pair_lap4:.1f}")
    print("A", lst(a_lines), round(kg_a, 1), "C", lst(c_lines), round(kg_c, 1), "laps a", la, "b", lb, "gap", gap)


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main(*sys.argv[1:4])
