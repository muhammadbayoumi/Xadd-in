"""Problem 1 of #1494: where the bars that stop at a zone change end. Two options drawn on the old drawing's pile.

    python build.py bars.txt index.html

The model is RebarX's own schedule for the pile as typed (the harness on main 890bd3cd prints it as bars.txt):
Ø1000, cage 24,900, bars 1,700 above the cut-off, 26T32 to 20,900 then 13T32, lap 1,400, stock 12,000.
The builder cuts the two bar lines the way PileScheduleBuilder.LongitudinalRuns and StockPieces do, asserts that
today's rule gives exactly the tool's marks and lengths, then cuts the other option the same way.
"""
import html, pathlib, re, sys

HERE = pathlib.Path(__file__).resolve().parent
KG_PER_M_32 = 32 * 32 / 162.0            # the tool's mass per metre, d²/162 (6.321 kg/m for T32)
STOCK, LAP, PROJ, CAGE, SPLIT = 12000.0, 1400.0, 1700.0, 24900.0, 20900.0
ALL, KEEP = 26, 13


def tool_bars(path):
    bars = []
    for line in pathlib.Path(path).read_text(encoding="utf-8").splitlines():
        kv = dict(re.findall(r"(\w+)=(\S*)", line))
        if kv.get("Role") == "Longitudinal":
            bars.append((kv["Mark"], float(kv["Length"]), int(kv["PerPile"]), float(kv["KgTotal"])))
    return bars


def pieces(top, bottom):
    """Full stock bars from the run's top, each lapped by the next, the last cut at the run's bottom (StockPieces)."""
    out, start = [], top
    while True:
        if start + STOCK >= bottom - 1e-6:
            out.append((start, bottom))
            return out
        out.append((start, start + STOCK))
        start += STOCK - LAP


def option(run_on):
    keep = pieces(-PROJ, CAGE)
    stop = pieces(-PROJ, min(CAGE, SPLIT + run_on))
    return keep, stop


def lengths(keep, stop):
    out = {}
    for group, n in ((keep, KEEP), (stop, ALL - KEEP)):
        for a, b in group:
            out[round(b - a)] = out.get(round(b - a), 0) + n
    return out


def kg(ls):
    return sum(L / 1000 * n * KG_PER_M_32 for L, n in ls.items())


def svg(keep, stop, run_on, label):
    y0, y1 = 17500.0, 25300.0
    s = 0.055                       # px per mm along the pile
    H = (y1 - y0) * s
    W = 520
    X = lambda x: x
    Y = lambda d: (d - y0) * s + 20
    out = [f'<svg viewBox="0 0 {W} {H + 40:.0f}" aria-label="{label}" role="img">']
    out.append(f'<rect x="60" y="{Y(y0):.1f}" width="120" height="{Y(CAGE) - Y(y0):.1f}" class="concrete"/>')
    out.append(f'<line x1="40" y1="{Y(SPLIT):.1f}" x2="200" y2="{Y(SPLIT):.1f}" class="dim" stroke-dasharray="4 3"/>')
    out.append(f'<text x="205" y="{Y(SPLIT) + 4:.1f}" class="measure">{SPLIT:,.0f}: 26 → 13 bars</text>')
    out.append(f'<text x="205" y="{Y(CAGE) + 4:.1f}">{CAGE:,.0f}: cage end</text>')
    for xs, group, name in ((85, keep, "13 bars that run on"), (150, stop, "13 bars that stop")):
        for i, (a, b) in enumerate(group):
            if b < y0:
                continue
            x = xs + (i % 2) * 8
            out.append(f'<line x1="{x}" y1="{Y(max(a, y0)):.1f}" x2="{x}" y2="{Y(b):.1f}" class="barline"/>')
        out.append(f'<text x="{xs - 20}" y="14" class="small">{name}</text>' if xs == 85 else
                   f'<text x="{xs + 30}" y="14" class="small">{name}</text>')
    # the stopping bars' end, dimensioned from the zone change
    end = stop[-1][1]
    if end > SPLIT + 1:
        out.append(f'<line x1="200" y1="{Y(SPLIT):.1f}" x2="200" y2="{Y(end):.1f}" class="dim"/>')
        out.append(f'<text x="205" y="{(Y(SPLIT) + Y(end)) / 2 + 4:.1f}" class="measure">+{run_on:,.0f} past the change</text>')
        out.append(f'<text x="205" y="{Y(end) + 16:.1f}">stub {end - stop[-1][0]:,.0f} ends at {end:,.0f}</text>')
    else:
        out.append(f'<text x="205" y="{Y(SPLIT) + 34:.1f}">stopping bars end at {end:,.0f}</text>')
    out.append(f'<text x="205" y="{Y(keep[-1][0]) - 4:.1f}">{keep[-1][1] - keep[-1][0]:,.0f} from {keep[-1][0]:,.0f}</text>')
    out.append("</svg>")
    return "".join(out)


def main(bars_txt, out):
    tool = tool_bars(bars_txt)
    t_keep, t_stop = option(LAP)
    today = lengths(t_keep, t_stop)
    from_tool = {}
    for _, L, n, _ in tool:
        from_tool[round(L)] = from_tool.get(round(L), 0) + n
    assert today == from_tool, (today, from_tool)
    assert abs(kg(today) - sum(k for *_, k in tool)) < 0.5
    s_keep, s_stop = option(0.0)
    stop_at = lengths(s_keep, s_stop)
    k_today, k_stop = kg(today), kg(stop_at)
    old_drawing_kg = 4382.72      # the old drawing's own T32 total, as printed on it (its kg/m is 6.313)

    def lst(ls):
        return " + ".join(f"{n}×{L:,}" for L, n in sorted(ls.items(), key=lambda p: -p[0]))

    rec = (f'<section class="option recommended" id="option-A"><span class="badge">الموصى به</span>'
           f'<h2>A · الأسياخ بتقف عند حد الـ zone، زي ما لوحة التصميم بتديه</h2>'
           f'<p class="outcome">T32: {lst(stop_at)} = <b>{k_stop:,.1f} kg</b> (اللوحة القديمة {old_drawing_kg:,.1f} kg بـ 6.313 kg/m)</p>'
           f'<figure>{svg(s_keep, s_stop, 0, "option A")}</figure>'
           '<p class="why">الحد اللي في جدول الـ zones بييجي من لوحة التصميم، وده طول التسليح اللي المصمم طلبه. '
           'المصمم هو اللي بيحسب نقطة الوقف وطول التثبيت بعدها، زي ما ACI 318-19 §9.7.3 بيطلب للأعضاء المعرضة لعزم. '
           'لو اللوحة التنفيذية زوّدت عليه، بتزوّد حديد محدش طلبه. FPS بيقول إن تسليح الخازوق في الأجزاء العلوية '
           'بينزل لتحت منطقة العزم وبعدين بيتقص. ده بيوصف طول المصمم.</p>'
           '<p>المستخدم يقدر يغيّر من Settings: «امتداد الأسياخ بعد حد الـ zone» = لا شيء (الافتراضي) / lap واحد / طول يكتبه بالمم.</p></section>')
    other = (f'<section class="option" id="option-B"><h2>B · الأسياخ بتكمّل lap بعد الحد (البرنامج النهارده)</h2>'
             f'<p class="outcome">T32: {lst(today)} = <b>{k_today:,.1f} kg</b>، يعني +{k_today - k_stop:,.1f} kg</p>'
             f'<figure>{svg(t_keep, t_stop, LAP, "option B")}</figure>'
             '<p class="why">في الأمان: لو الحد في الجدول هو النقطة النظرية اللي التسليح بيبطل يلزم عندها، '
             f'فالأسياخ محتاجة تثبيت بعدها. الـ lap ({LAP:,.0f}) أطول من طول التثبيت المطلوب. '
             'لكن لو الحد هو طول المصمم الفعلي، الامتداد ده بيتحسب مرتين.</p></section>')
    template = (HERE / "page.html").read_text(encoding="utf-8")
    check = (HERE / "overlap.js").read_text(encoding="utf-8")
    lead = ("المشكلة الأولى في #1494: لما عدد الأسياخ بينزل من 26 لـ 13 عند 20,900، الـ 13 اللي بتقف فين آخرها؟ "
            "الأرقام كلها من جدول البرنامج للخازوق Ø1000 اللي دخلناه من اللوحة القديمة. الـ builder بيقطع الأسياخ "
            "بنفس قاعدة البرنامج، وبيتأكد إن اختيار B بيطلع بالظبط علامات البرنامج وأطوالها.")
    srcs = ('<p><cite>ACI 318-19 §9.7.3.3–9.7.3.4 (امتداد بعد النقطة اللي التسليح بيبطل يلزم عندها: الأكبر من d و12db، '
            'وld للأسياخ المستمرة) · EN 1992-1-1 §9.2.1.3 · FPS «Design of piles to Eurocodes» · '
            'البرنامج: PileScheduleBuilder.LongitudinalRuns («each running one lap past its zone»)</cite></p>')
    page = (template.replace("{{LANG}}", "ar").replace("{{DIR}}", "rtl")
            .replace("{{PAGE_TITLE}}", "RebarX #1494 problem 1: bars that stop at a zone change")
            .replace("{{TITLE}}", "الأسياخ اللي بتقف عند تغيير الـ zone: آخرها فين؟")
            .replace("{{LEAD}}", html.escape(lead)).replace("{{WARNINGS}}", "")
            .replace("{{OPTIONS}}", rec + other).replace("{{LAYOUT_CHECK}}", check)
            .replace("</style>", ".barline{stroke:var(--steel);stroke-width:2}svg text.small{font-size:11px}</style>"))
    page = page.replace('<div class="options">', srcs + '<div class="options">', 1)
    pathlib.Path(out).write_text(page, encoding="utf-8")
    print("A", lst(stop_at), round(k_stop, 1))
    print("B", lst(today), round(k_today, 1), "diff", round(k_today - k_stop, 1))


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main(sys.argv[1], sys.argv[2])
