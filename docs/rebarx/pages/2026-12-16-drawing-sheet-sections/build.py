"""The drawing sheet's sections, part 2, for the owner (RebarX, study #610, step 3).

    python -I build.py [<repo> [index.html]]

Step 2 settled the elevation: text 3.5 mm and titles 5 mm, call-outs in a column with leaders, ticks, CUT-OFF and TOE
only, and each bar mark once as count, type and size, then mark (`10T25-P1-01`). Those answers hold for the sections
too, and are not asked again. This page asks what is left for part 2 (the 340 x 130 mm block of step 1's sheet):

    Q1 which cuts, Q2 the scale, Q3 where the call-outs stand, Q4 whether the ring is drawn, Q5 the dimensions.

Every option is the whole sections block at paper size, drawn by `block(style)` from tools/rebarx/pile_model.py, with
one setting of the recommended style changed. The step-2 builder is imported, with the step-1 builder under it: its
`S`, `N`, `check`, `Out` and the example's numbers. Each writes its own page to a scratch file, so their checks run
and their pages in the repository are not touched.
"""
import html
import importlib.util
import math
import os
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
ARGS = [a for a in sys.argv[1:] if not a.startswith("--")]
REPO = ARGS[0] if ARGS else os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
OUT = ARGS[1] if len(ARGS) > 1 else os.path.join(HERE, "index.html")
STEP2 = os.path.join(REPO, "docs", "rebarx", "pages", "2026-12-16-drawing-sheet-elevation-full")

_argv = sys.argv
with tempfile.TemporaryDirectory() as scratch:
    sys.argv = [os.path.join(STEP2, "build.py"), REPO, os.path.join(scratch, "rebarx-610-step2-index.html")]
    _spec = importlib.util.spec_from_file_location("step2", os.path.join(STEP2, "build.py"))
    s2 = importlib.util.module_from_spec(_spec)
    sys.modules["step2"] = s2
    _spec.loader.exec_module(s2)
sys.argv = _argv
s1, m = s2.s1, s2.m
S, N, f, Out, width, plain = s2.S, s2.N, s2.f, s2.Out, s2.width, s2.plain
EN_DASH, DOT, TIMES = s2.EN_DASH, s2.DOT, s2.TIMES
G, BARS = s2.G, s2.BARS

# ---- the block and the step-2 answers -----------------------------------------------------------------------------

_, _, _, _, BLOCK_W, BLOCK_H = s1.BLOCKS[1]           # part 2 of step 1's sheet: 340 x 130 mm
assert (BLOCK_W, BLOCK_H) == (340.0, 130.0)
H, HT = s2.REC["h"], s2.REC["ht"]                     # step 2's Q1: 3.5 and 5 mm
EDGE, GAP = 3.0, 6.0                                  # mm: inside the block's edge, and between two sections (the session's own)
LEAD = 6.0                                            # mm from the circle to its call-out column (the session's own)
SP_BAR = G["zones"]["spiral"][0]["bar"]


def cuts(kind):
    """The cuts: at every change of bars, as the window cuts them (PileSections.Cuts, step 1's sections()); or one per
    longitudinal zone."""
    return s1.sections(G, per_zone=(kind == "zone"))


CUTS_CHANGE, CUTS_ZONE = cuts("change"), cuts("zone")
assert [c["mid"] for c in CUTS_CHANGE] == [1500.0, 6500.0, 14000.0]
assert [c["mid"] for c in CUTS_ZONE] == [5000.0, 14000.0]


def dots(y):
    """Each longitudinal bar at depth y: (angle, mark). One per bar line, the lines of a pattern spread among the others
    so that the marks alternate around the cage; the first at the top and the rest clockwise, as SectionScene draws
    them."""
    here = []
    for parts in G["lines"]:
        for a, b, d in parts:
            if a - m.TOL <= y <= b + m.TOL:
                here.append(s2.PIECE_MARK[(a, b, d)])
                break
    groups = {}
    for mk in here:
        groups.setdefault(mk, []).append(mk)
    order, lists = [], list(groups.values())
    while any(lists):
        for lst in lists:
            if lst:
                order.append(lst.pop())
    n = len(order)
    return [(-90 + 360 * i / n, mk) for i, mk in enumerate(order)]


for c in CUTS_CHANGE + CUTS_ZONE:
    got = dots(c["mid"])
    assert len(got) == c["l"]["count"], (c["mid"], len(got))
    for mk in {x for _, x in got}:
        assert sum(1 for _, x in got if x == mk) == BARS[mk]["perPile"], mk

RING_MK = s1.RING_MARKS[0]
RING_DC = G["rings"][0][1]                            # the ring's diameter where the core cuts it, mm
BAR_CIRCLE = G["Di"] - 2 * 25.0 / 2                   # the bars' centres: the spiral's inside diameter less a bar
assert RING_DC == 956.0 and BAR_CIRCLE == 1001.0

REC = dict(cuts="change", scale=20.0, place="right", ring=True, dims="cover")


def style(**kw):
    out = dict(REC)
    out.update(kw)
    return out


def labels(c, st):
    """The call-outs of one section: (angle of the target, radius of the target mm, lines, class)."""
    out = []
    seen = []
    for ang, mk in dots(c["mid"]):
        if mk not in seen:
            seen.append(mk)
            b = BARS[mk]
            out.append((ang, (G["Di"] - b["bar"]) / 2, [f'{S(f"bar.{mk}.n", b["perPile"])}T{S(f"bar.{mk}.d", b["bar"])}-{N(mk)}'], ""))
    sp = c["s"]
    i = G["zones"]["spiral"].index(sp)
    out.append((-30, (G["Di"] + sp["bar"]) / 2,
                [f'T{S("sp.d", sp["bar"])} @{S(f"sp{i + 1}.pitch", sp["pitch"])}', N(", ".join(s1.SPIRAL_MARKS[i]))], "sp-t"))
    if st["ring"]:
        r = BARS[RING_MK]
        out.append((40, RING_DC / 2, [f'{S("ring.n", r["perPile"])}T{S("ring.d", r["bar"])}-{N(RING_MK)}',
                                      f'@{S("ring.s", G["zones"]["ring"][0]["spacing"])}'], "ring-t"))
    return out


def unit(o, c, i, x0, st, k):
    """One section from x0 at its scale; returns its width."""
    sc = 1 / st["scale"]
    R = G["D"] / 2 * sc
    lab = labels(c, st)
    textw = max(width(l, H) for _, _, ls, _ in lab for l in ls)
    left = 9.0 if st["dims"] != "none" else 2.0
    cx, cy = x0 + left + R, EDGE + 10.0 + R
    if st["place"] == "below":
        cy = EDGE + 10.0 + R
    o.g(f'<circle cx="{f(cx)}" cy="{f(cy)}" r="{f(R)}" class="conc"/>')
    o.g(f'<circle cx="{f(cx)}" cy="{f(cy)}" r="{f((G["Di"] + c["s"]["bar"]) / 2 * sc)}" fill="none" class="sp" stroke-width="0.35"/>')
    if st["ring"]:
        o.g(f'<circle cx="{f(cx)}" cy="{f(cy)}" r="{f(RING_DC / 2 * sc)}" fill="none" class="ring" stroke-width="0.5"/>')
    for ang, mk in dots(c["mid"]):
        a = math.radians(ang)
        rr = (G["Di"] - BARS[mk]["bar"]) / 2 * sc
        o.g(f'<circle cx="{f(cx + rr * math.cos(a))}" cy="{f(cy + rr * math.sin(a))}" r="{f(max(0.45, BARS[mk]["bar"] / 2 * sc))}" class="bard"/>')
    # Dimensions.
    if st["dims"] != "none":
        yd = cy - R - 5.0
        o.g(f'<path d="M{f(cx - R)} {f(yd)}H{f(cx + R)}M{f(cx - R)} {f(yd + 1.5)}V{f(cy - 1)}M{f(cx + R)} {f(yd + 1.5)}V{f(cy - 1)}" class="dim" stroke-width="0.25"/>'
            f'<path d="M{f(cx - R - 1.1)} {f(yd + 1.1)}l2.2 -2.2M{f(cx + R - 1.1)} {f(yd + 1.1)}l2.2 -2.2" class="dim" stroke-width="0.5"/>')
        o.t(cx, yd - 1.0, S("D", G["D"]), H, "middle", "dimt")
    if st["dims"] in ("cover", "all"):
        sp_out = (G["Di"] / 2 + c["s"]["bar"]) * sc
        o.g(f'<path d="M{f(cx - R)} {f(cy)}H{f(cx - sp_out)}M{f(cx - R - 3)} {f(cy)}H{f(cx - R)}" class="dim" stroke-width="0.3"/>')
        o.t(cx - R - 1.0, cy - 1.0, S("cover", G["cover"]), H, "end", "dimt")
    if st["dims"] == "all":
        rb = BAR_CIRCLE / 2 * sc
        o.g(f'<path d="M{f(cx - rb)} {f(cy + R * 0.45)}H{f(cx + rb)}" class="dim" stroke-width="0.25"/>')
        o.t(cx, cy + R * 0.45 - 1.0, f'{N("Ø")}{S("barcircle", BAR_CIRCLE)}', H, "middle", "dimt")
    # Call-outs.
    if st["place"] == "right":
        tx = cx + R + LEAD
        ys = []
        bottom = -1e9
        for ang, rad, ls, cls in sorted(lab, key=lambda t: math.sin(math.radians(t[0]))):
            a = math.radians(ang)
            px, py = cx + rad * sc * math.cos(a), cy + rad * sc * math.sin(a)
            first = max(py + 0.35 * H, bottom + 1.45 * H)
            for li, l in enumerate(ls):
                o.t(tx, first + li * 1.45 * H, l, H, "start", cls)
            bottom = first + (len(ls) - 1) * 1.45 * H + 0.3 * H
            o.g(f'<path d="M{f(px)} {f(py)}L{f(tx - 3)} {f(first - 0.35 * H)}H{f(tx - 0.8)}" class="lead" stroke-width="0.25"/>'
                f'<circle cx="{f(px)}" cy="{f(py)}" r="0.5" class="dotk"/>')
        w = left + 2 * R + LEAD + textw
        ty = max(cy + R + 9.0, bottom + 7.0)
    else:      # below: the call-outs listed under the circle, a short leader from each to its target's side
        y = cy + R + 5.0 + H
        for ang, rad, ls, cls in lab:
            o.t(cx - R, y, "  ".join(ls), H, "start", cls)
            y += 1.45 * H
        w = max(left + 2 * R, max(width("  ".join(ls), H) for _, _, ls, _ in lab)) + 2
        ty = y + 4.0
    o.t(cx, ty, f'SECTION {s1.letter(i)}{EN_DASH}{s1.letter(i)}', HT, "middle", bold=True)
    o.t(cx, ty + 1.5 * H, f'{N("1:")}{S(f"{k}.scale", st["scale"])}', H, "middle", "mut")
    return w, ty + 1.5 * H


def block(st, k, label):
    o = Out()
    o.g(f'<rect x="0" y="0" width="{BLOCK_W:g}" height="{BLOCK_H:g}" class="blk"/>')
    x, bottom = EDGE, 0.0
    cs = CUTS_CHANGE if st["cuts"] == "change" else CUTS_ZONE
    for i, c in enumerate(cs):
        w, b = unit(o, c, i, x, st, k)
        x += w + GAP
        bottom = max(bottom, b)
    used_w, used_h = x - GAP + EDGE, bottom + EDGE
    over_w, over_h = max(0.0, used_w - BLOCK_W), max(0.0, used_h - BLOCK_H)
    parts = [svg for svg, _ in o.items]
    extra = ""
    if over_w:
        parts.insert(1, f'<rect x="{BLOCK_W:g}" y="0" width="{over_w:.2f}" height="{BLOCK_H:g}" class="over"/>')
        extra += f'<text x="{BLOCK_W - 2:g}" y="{BLOCK_H + 9:g}" text-anchor="end" font-size="6" class="warnt">+{S(f"{k}.overw", math.ceil(over_w))} mm</text>'
    if over_h:
        parts.insert(1, f'<rect x="0" y="{BLOCK_H:g}" width="{BLOCK_W:g}" height="{over_h:.2f}" class="over"/>')
        extra += f'<text x="2" y="{BLOCK_H + over_h + 8:g}" font-size="6" class="warnt">+{S(f"{k}.overh", math.ceil(over_h))} mm</text>'
    vw, vh = BLOCK_W + over_w + 4, BLOCK_H + over_h + (12 if extra else 4)
    svg = (f'<svg viewBox="-2 -2 {vw:.2f} {vh:.2f}" role="img" aria-label="{html.escape(label)}">' + "".join(parts) + extra + "</svg>")
    return svg, dict(w=used_w, h=used_h, over_w=over_w, over_h=over_h, slack=BLOCK_W - used_w, n=len(cs))


QUESTIONS = [
    ("Q1", "أين تُقطع القطاعات", [("A", style(), True), ("B", style(cuts="zone"), False)]),
    ("Q2", "مقياس القطاعات", [("A", style(), True), ("B", style(scale=25.0), False), ("C", style(scale=10.0), False)]),
    ("Q3", "أين تقف النصوص", [("A", style(), True), ("B", style(place="below"), False)]),
    ("Q4", "هل تُرسم الحلقة في القطاع", [("A", style(), True), ("B", style(ring=False), False)]),
    ("Q5", "أبعاد القطاع", [("A", style(), True), ("B", style(dims="d"), False), ("C", style(dims="all"), False)]),
]
LETTER_AR = {"A": "أ", "B": "ب", "C": "ج"}


def fit(k, info):
    if info["over_w"] or info["over_h"]:
        bits = []
        if info["over_w"]:
            bits.append(f'يزيد {S(f"{k}.overw", math.ceil(info["over_w"]), 0, "span")} مم عرضًا')
        if info["over_h"]:
            bits.append(f'يزيد {S(f"{k}.overh", math.ceil(info["over_h"]), 0, "span")} مم ارتفاعًا')
        return f'<span class="no">لا يدخل الكتلة: {"، و".join(bits)} (الأحمر)</span>'
    return f'<span class="yes">يدخل الكتلة</span> ويبقى {S(f"{k}.slack", info["slack"], 0, "span")} مم عرضًا'


def words(q, L, k, st, info):
    sc = st["scale"]
    R = G["D"] / sc
    W = {
        ("Q1", "A"): (f'قطاع عند كل تغيّر في الأسياخ: {S(f"{k}.n", info["n"], 0, "span")} قطاعات، عند {", ".join(S(f"cut.{i}", c["mid"], 0, "span") for i, c in enumerate(CUTS_CHANGE))} مم من أعلى القفص؛ '
                      f'A في منطقة الحلزون @{S("sp1.pitch", G["zones"]["spiral"][0]["pitch"], 0, "span")}، وB بعدها @{S("sp2.pitch", G["zones"]["spiral"][1]["pitch"], 0, "span")}، وC حيث تبقى {S("bar.P1-02.n", BARS["P1-02"]["perPile"], 0, "span")} أسياخ.',
                      "كما تقطعها النافذة، فعلامات A وB وC في الواجهة هي نفسها في اللوحة؛ وكل قطاع يُظهر شيئًا لا يظهره غيره.",
                      "<cite>PileSections.Cuts (النافذة)، وsections() في صفحة R2 وقاعدة صفحة المفهوم</cite>"),
        ("Q1", "B"): (f'قطاع لكل منطقة أسياخ طولية: {S(f"{k}.n", info["n"], 0, "span")} قطاعان، عند {", ".join(S(f"zcut.{i}", c["mid"], 0, "span") for i, c in enumerate(CUTS_ZONE))} مم.',
                      "ضد: تغيّر خطوة الحلزون لا يظهر في قطاع؛ وعلامات القطاعات في اللوحة غير علامات النافذة.", None),
        ("Q2", "A"): (f'القطر {S("D", G["D"], 0, "span")} مم يُرسم {S(f"{k}.dd", R, 0, "span")} مم، وسيخ T{S("bar.P1-01.d", 25.0, 0, "span")} نقطة {S(f"{k}.dot", 25.0 / sc, 2, "span")} مم.',
                      "المقياس الذي في قائمة الأجزاء التي قبلتها في الخطوة الأولى؛ والقطاعات الثلاثة تدخل معًا.",
                      "<cite>#610، الأجزاء: «Sections 1:20»؛ concept v20</cite>"),
        ("Q2", "B"): (f'القطر يُرسم {S(f"{k}.dd", R, 0, "span")} مم، والنقطة {S(f"{k}.dot", 25.0 / sc, 2, "span")} مم.', f'ضد: أصغر بلا حاجة، فالكتلة تتسع لـ <bdi class="en">{N("1:", "span")}{S("s3.Q2A.scale", 20.0, 0, "span")}</bdi>.', None),
        ("Q2", "C"): (f'القطر يُرسم {S(f"{k}.dd", R, 0, "span")} مم.', "ضد: لا تدخل القطاعات الثلاثة في الكتلة.", None),
        ("Q3", "A"): ("كل نص يمين قطاعه بخط إشارة إلى سيخه، مرتبةً من أعلى إلى أسفل.",
                      f'كما أجبت في الواجهة (الخطوة الثانية، {N("Q2", "span")}): النصوص في عمود بخطوط إشارة.', "<cite>#610 issuecomment-7771150293</cite>"),
        ("Q3", "B"): ("النصوص قائمة تحت كل قطاع، بلا خطوط إشارة.", "ضد: لا يُعرف أيّ نقطة هي أيّ علامة إلا من مكانها؛ ويطول القطاع.", None),
        ("Q4", "A"): (f'الحلقة دائرة {S("ring.dc", RING_DC, 0, "span")} مم داخل الأسياخ، بنصها '
                      f'<bdi class="en">{S("ring.n", BARS[RING_MK]["perPile"], 0, "span")}T{S("ring.d", 20.0, 0, "span")}-{N(RING_MK, "span")}</bdi>.',
                      "كما ترسمها النافذة في القطاع؛ وهي داخل الأسياخ فلا تظهر في الواجهة إلا خطًّا.", "<cite>SectionScene.cs: «the spiral and the ring as arcs»</cite>"),
        ("Q4", "B"): ("بلا حلقة في القطاع؛ تبقى في الواجهة وحدها.", "ضد: القطاع يخالف النافذة، ولا يُرى أن الحلقة داخل الأسياخ.", None),
        ("Q5", "A"): (f'القطر ({S("D", G["D"], 0, "span")}) فوق كل قطاع، والغطاء ({S("cover", G["cover"], 0, "span")}) على يساره.',
                      "الرقمان اللذان يضبطهما المقاول في القطاع؛ وبقية المقاسات في الجدول.", "توصية هذه الجلسة؛ <cite>تفاصيل الواجهة 1 و10 في الخطوة الأولى</cite>"),
        ("Q5", "B"): ("القطر فقط.", "ضد: الغطاء لا يُقرأ من القطاع.", None),
        ("Q5", "C"): (f'القطر والغطاء ودائرة مراكز الأسياخ {N("Ø", "span")}{S("barcircle", BAR_CIRCLE, 0, "span")}.', "ضد: رقم ثالث يُحسب من القطر والغطاء والحلزون.", None),
    }
    what, why, src = W[(q, L)]
    out = f'<p>{what} {fit(k, info)}.</p>'
    if src is not None:
        out += f'<p class="pro"><b>السبب:</b> {why}</p><p class="spec">المصدر: {src}</p>'
    else:
        out += f'<p class="con">{why}</p>'
    return out


TITLE = {("Q1", "A"): "عند كل تغيّر (3)", ("Q1", "B"): "لكل منطقة (2)", ("Q2", "A"): None, ("Q2", "B"): None, ("Q2", "C"): None,
         ("Q3", "A"): "يمين القطاع بخطوط إشارة", ("Q3", "B"): "قائمة تحت القطاع", ("Q4", "A"): "تُرسم", ("Q4", "B"): "لا تُرسم",
         ("Q5", "A"): "القطر والغطاء", ("Q5", "B"): "القطر فقط", ("Q5", "C"): "القطر والغطاء ودائرة الأسياخ"}


def title(q, L, k, st):
    t = TITLE[(q, L)]
    if t is None:
        return f'<bdi class="en">{N("1:", "span")}{S(f"{k}.scale", st["scale"], 0, "span")}</bdi>'
    return html.escape(t).replace("(3)", f'({N("3", "span")})').replace("(2)", f'({N("2", "span")})')


def question_html(q, name, opts):
    cards, lines = [], []
    for L, st, rec in opts:
        k = f"s3.{q}{L}"
        svg, info = block(st, k, f"{q} option {L}")
        tag = ' <span class="rec">(موصى به)</span>' if rec else ""
        cards.append(f'<div class="{"recd" if rec else ""}" id="{q}-{L}"><h4>{LETTER_AR[L]}. {title(q, L, k, st)}{tag}</h4>'
                     f'{words(q, L, k, st, info)}<div class="fig">{svg}</div></div>')
        lines.append(f"{k}{' (rec)' if rec else ''}: used {info['w']:.0f} x {info['h']:.0f} mm, over {info['over_w']:.0f} / {info['over_h']:.0f}, slack {info['slack']:.0f}")
    return (f'<section class="band" id="{q}" style="padding-top:0"><div class="wrap"><h2>{N(q, "span")}: {html.escape(name)}</h2>'
            f'<div class="opt">{"".join(cards)}</div></div></section>'), lines


INTRO = (f'الجزء الثاني من لوحة {N("A1", "span")}: كتلة القطاعات {S("blk.w", BLOCK_W, 0, "span")} {TIMES} {S("blk.h", BLOCK_H, 0, "span")} مم، بجانب الواجهة. '
         f'ما أجبته في الواجهة يبقى هنا ولا يُسأل ثانية: النص {S("h", H, 1, "span")} مم والعنوان {S("ht", HT, 1, "span")} مم، '
         f'وكل علامة مرة واحدة بالعدد والقطر ثم العلامة (<cite>#610 issuecomment-7771150293</cite>). '
         f'كل خيار هو الكتلة كاملة بمقاس الورق، من النموذج ({N("P1")}: D {S("D", G["D"], 0, "span")}، غطاء {S("cover", G["cover"], 0, "span")})، '
         f'ويتغيّر فيه ما يسأل عنه السؤال فقط؛ والباقي هو الخيار الموصى به في كل سؤال آخر. الأسياخ نقاط بقطرها، أولها في الأعلى ثم مع عقارب الساعة كما في النافذة.')

page = open(os.path.join(HERE, "template.html"), encoding="utf-8").read()
blocks, report = [], []
for q, name, opts in QUESTIONS:
    b, ls = question_html(q, name, opts)
    blocks.append(b)
    report += ls
FILL = {"intro": INTRO, "questions": "".join(blocks),
        "LAYOUT_CHECK": open(os.path.join(s2.STEP1, "overlap.js"), encoding="utf-8").read()}
for key, v in FILL.items():
    page = page.replace("{{" + key + "}}", v)
assert "{{" not in page
found = s2.check(page)
open(OUT, "w", encoding="utf-8", newline="\n").write(page)
print("written", OUT, len(page), "bytes;", len(found), "numbers checked")
for line in report:
    print(line)
