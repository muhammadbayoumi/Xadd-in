"""The drawing sheet's bar shapes, part 4, for the owner (RebarX, study #610, step 5).

    python -I build.py [<repo> [index.html]]

Steps 2 to 4 settled the elevation, the sections and the bar schedule: text 3.5 mm and titles 5 mm, each bar mark once
as count, type and size, then mark (`10T25-P1-01`), and the schedule's 12 columns, which carry every bar's A, B and C
(#610 issuecomment-7799089586). Those answers hold here and are not asked again. This page asks what is left for
part 4 (the 261 x 160 mm block at the top of step 1's right-hand column):

    Q1 what the block draws: one sketch per shape code, one per bar mark, or the bent shapes only;
    Q2 the ring, whose shape code waits for #231 (BbsSummary.RingsPending): drawn with its own numbers, or not yet.

Every option is drawn at paper size by `block(style)` from tools/rebarx/pile_model.py (P1, the model's example-p1),
with one setting of the recommended style changed. The step-4 builder is imported, with steps 3, 2 and 1 under it:
its `BARS`, `TYPE`, and step 2's `S`, `N`, `check`, `Out`. Each earlier step writes its own page to a scratch file,
so its checks run and its page in the repository is not touched. The option keys are prefixed `s5.`.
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
STEP4 = os.path.join(REPO, "docs", "rebarx", "pages", "2026-12-17-drawing-sheet-schedule")

_argv, _stdout = sys.argv, sys.stdout
with tempfile.TemporaryDirectory() as scratch:
    sys.argv = [os.path.join(STEP4, "build.py"), REPO, os.path.join(scratch, "rebarx-610-step4-index.html")]
    sys.stdout = open(os.devnull, "w", encoding="utf-8")          # the earlier steps' reports are not this page's
    _spec = importlib.util.spec_from_file_location("step4", os.path.join(STEP4, "build.py"))
    s4 = importlib.util.module_from_spec(_spec)
    sys.modules["step4"] = s4
    _spec.loader.exec_module(s4)
sys.stdout.close()
sys.argv, sys.stdout = _argv, _stdout
s3, s2, s1 = s4.s3, s4.s2, s4.s1
S, N, f, Out, width, plain = s2.S, s2.N, s2.f, s2.Out, s2.width, s2.plain
EN_DASH, DOT, TIMES = s2.EN_DASH, s2.DOT, s2.TIMES

# ---- the model's bars for P1, grouped by shape ---------------------------------------------------------------------

TYPE, BARS = s4.TYPE, s4.BARS
SHAPES = []                                            # (code or None, role, [bars]) in the schedule's order
for b in BARS:
    if SHAPES and SHAPES[-1][0] == b["code"] and SHAPES[-1][1] == b["role"]:
        SHAPES[-1][2].append(b)
    else:
        SHAPES.append((b["code"], b["role"], [b]))
assert [(c, r, [b["mark"] for b in bs]) for c, r, bs in SHAPES] == [
    ("00", "longitudinal", ["P1-01", "P1-02", "P1-03"]),
    ("77", "spiral", ["P1-04", "P1-05", "P1-06", "P1-07"]),
    (None, "ring", ["P1-08"])]
assert all(b["A"] == b["length"] for b in SHAPES[0][2])        # shape 00: A is the whole bar
RING = SHAPES[2][2][0]

# The ring's own numbers, read back from the model's rule (pile_model.py, ring_bars): centre-line Di - 2 dl - dr,
# cut length pi x that + one lap of the ring's bar. dl is the largest longitudinal bar where the ring sits.
DI = TYPE["spiralInsideDiameter"]
DL = max(b["bar"] for b in SHAPES[0][2])
RING_DC = DI - 2 * DL - RING["bar"]
RING_LAP = s1.PREF["lapRing"] * RING["bar"]
assert (DI, DL, RING_DC, RING_LAP) == (1026.0, 25.0, 956.0, 1200.0), (DI, DL, RING_DC, RING_LAP)
assert math.ceil(math.pi * RING_DC + RING_LAP - 1e-9) == RING["length"] == 4204
RING_SWEEP = 360.0 * RING_LAP / (math.pi * RING_DC)              # the lap, as an angle on the ring: 144 degrees

# ---- the block, and the answers carried over -----------------------------------------------------------------------

_, _, BX, BY, BLOCK_W, BLOCK_H = s1.BLOCKS[3]           # part 4 of step 1's sheet: 261 x 160 mm
assert (BLOCK_W, BLOCK_H) == (261.0, 160.0)
H, HT = s2.REC["h"], s2.REC["ht"]                     # step 2's Q1: 3.5 and 5 mm
EDGE = 3.0                                            # mm inside the block's edge (step 3's)
GAP = 3.0                                             # mm between two sketches (the session's own)
LINE = 1.6 * H                                        # a line of text (step 4's note spacing)
SKH = 40.0                                            # mm: the sketch's own height, not to scale (the session's own)
TICK = 1.5                                            # half the oblique tick (step 2's Q3, ticks)

REC = dict(what="code", ring="draw")


def style(**kw):
    out = dict(REC)
    out.update(kw)
    return out


def cells(st):
    """The sketches the style draws: (title markup, marks markup, kind, bars, values?)."""
    out = []
    for code, role, bars in SHAPES:
        if role == "ring" and st["ring"] == "none":
            continue
        if st["what"] == "bent" and code == "00":
            continue
        if st["what"] == "mark":
            for b in bars:
                title = N(b["mark"]) + (f" {DOT} CODE " + N(code) if code else f" {DOT} CODE PENDING")
                out.append((title, "", role, [b], True))
        else:
            title = ("SHAPE CODE " + N(code)) if code else "RING " + DOT + " CODE PENDING"
            out.append((title, ", ".join(N(b["mark"]) for b in bars), role, bars, role == "ring"))
    return out


# ---- the sketches, not to scale ------------------------------------------------------------------------------------

def tick(o, x, y):
    o.g(f'<path d="M{f(x - TICK)} {f(y + TICK)}L{f(x + TICK)} {f(y - TICK)}" class="dim" stroke-width="0.35"/>')


def hdim(o, x0, x1, y, text, ext_from=None):
    """A dimension along x at y, oblique ticks, its text above the line."""
    o.g(f'<path d="M{f(x0)} {f(y)}H{f(x1)}" class="dim" stroke-width="0.25"/>')
    if ext_from is not None:
        o.g(f'<path d="M{f(x0)} {f(ext_from)}V{f(y + 1.5)}M{f(x1)} {f(ext_from)}V{f(y + 1.5)}" class="dim" stroke-width="0.18"/>')
    tick(o, x0, y)
    tick(o, x1, y)
    o.t((x0 + x1) / 2, y - 1.0, text, H, "middle", "dimt")


def vdim(o, x, y0, y1, text):
    o.g(f'<path d="M{f(x)} {f(y0)}V{f(y1)}" class="dim" stroke-width="0.25"/>')
    tick(o, x, y0)
    tick(o, x, y1)
    o.t(x - 1.0, (y0 + y1) / 2, text, H, "middle", "dimt", rot=True)


def straight(o, x, y, w, b, k, values):
    ly = y + SKH * 0.45
    x0, x1 = x + 4.0, x + w - 4.0
    o.g(f'<path d="M{f(x0)} {f(ly)}H{f(x1)}" class="bar" stroke-width="0.7"/>')
    text = S(f"{k}.{b['mark']}.A", b["A"]) if values else "A"
    hdim(o, x0, x1, ly + 9.0, text, ext_from=ly + 1.0)


def helix(o, x, y, w, b, k, values):
    """Shape 77 drawn along its axis: four turns, the near half of each turn solid, the far half dashed."""
    r = SKH * 0.28
    cy = y + SKH * 0.52
    x0, x1 = x + 12.0, x + w - 4.0
    turns = 4
    p = (x1 - x0) / (turns + 0.5)
    for i in range(turns):
        a = x0 + i * p
        o.g(f'<path d="M{f(a)} {f(cy - r)}L{f(a + p / 2)} {f(cy + r)}" class="sp" stroke-width="0.6"/>')
        o.g(f'<path d="M{f(a + p / 2)} {f(cy + r)}L{f(a + p)} {f(cy - r)}" class="spb" stroke-width="0.4"/>')
    a = x0 + turns * p
    o.g(f'<path d="M{f(a)} {f(cy - r)}L{f(a + p / 2)} {f(cy + r)}" class="sp" stroke-width="0.6"/>')
    tA = S(f"{k}.{b['mark']}.A", b["A"]) if values else "A"
    tB = S(f"{k}.{b['mark']}.B", b["B"]) if values else "B"
    tC = (S(f"{k}.{b['mark']}.C", b["C"], 2) + " TURNS") if values else "C TURNS"
    vdim(o, x0 - 5.0, cy - r, cy + r, tA)
    hdim(o, x0, x0 + p, cy - r - 4.0, tB)
    o.t((x0 + x1) / 2, cy + r + 1.6 * H, tC, H, "middle", "dimt")


def ring(o, x, y, w, b, k, values):
    """The ring, its lap drawn as a second arc inside it, centred on the top."""
    rr = 13.0
    cx, cy = x + w / 2, y + 2.0 + rr
    o.g(f'<circle cx="{f(cx)}" cy="{f(cy)}" r="{f(rr)}" class="ring" fill="none" stroke-width="0.6"/>')
    ri = rr - 2.0
    a0, a1 = math.radians(-90 - RING_SWEEP / 2), math.radians(-90 + RING_SWEEP / 2)
    p0 = (cx + ri * math.cos(a0), cy + ri * math.sin(a0))
    p1 = (cx + ri * math.cos(a1), cy + ri * math.sin(a1))
    o.g(f'<path d="M{f(p0[0])} {f(p0[1])}A{f(ri)} {f(ri)} 0 0 1 {f(p1[0])} {f(p1[1])}" class="ring" fill="none" stroke-width="0.6"/>')
    dy = cy + rr + 5.0
    hdim(o, cx - rr, cx + rr, dy, S(f"{k}.ring.dc", RING_DC), ext_from=cy)
    o.t(cx, dy + 1.6 * H, "LAP " + S(f"{k}.ring.lap", RING_LAP), H, "middle", "dimt")


DRAW = {"longitudinal": straight, "spiral": helix, "ring": ring}


def grid(st):
    n = len(cells(st))
    cols = n if n <= 3 else 4
    return cols, math.ceil(n / cols)


def draw(o, st, k):
    """The block's title, its sketches in a grid, and the note; returns the bottom of what is drawn."""
    cs = cells(st)
    cols, rows = grid(st)
    o.t(EDGE, EDGE + HT, "BAR SHAPES", HT, "start", bold=True)
    top = EDGE + HT + 2.5
    cw = (BLOCK_W - 2 * EDGE - (cols - 1) * GAP) / cols
    lines = 1 if any(m for _, m, _, _, _ in cs) else 0
    ch = LINE + 1.0 + SKH + lines * LINE + 2.0
    for i, (title, marks, role, bars, values) in enumerate(cs):
        cx, cy = EDGE + (i % cols) * (cw + GAP), top + (i // cols) * (ch + GAP)
        o.g(f'<rect x="{f(cx)}" y="{f(cy)}" width="{f(cw)}" height="{f(ch)}" class="tbl" stroke-width="0.25"/>')
        o.t(cx + 1.5, cy + LINE - 1.0, title, H, "start", bold=True)
        DRAW[role](o, cx + 1.5, cy + LINE + 1.0, cw - 3.0, bars[0], k, values)
        if marks:
            o.t(cx + 1.5, cy + LINE + 1.0 + SKH + LINE - 1.0, marks, H, "start")
    y = top + rows * ch + (rows - 1) * GAP + 1.6 * H
    note = "Not to scale."
    if st["what"] != "mark":
        note += " A, B and C of each mark: see the bar schedule."
    if st["ring"] == "none":
        note += " " + s4.RINGS_PENDING
    o.t(EDGE, y, note, H, "start", "mut")
    return y + 0.25 * H, cw, ch


def block(st, k, label):
    o = Out()
    o.g(f'<rect x="0" y="0" width="{BLOCK_W:g}" height="{BLOCK_H:g}" class="blk"/>')
    bottom, cw, ch = draw(o, st, k)
    used_h = bottom + EDGE
    over_h = max(0.0, used_h - BLOCK_H)
    parts = [svg for svg, _ in o.items]
    if over_h:
        parts.insert(1, f'<rect x="0" y="{BLOCK_H:g}" width="{BLOCK_W:g}" height="{over_h:.2f}" class="over"/>')
    vh = max(BLOCK_H, used_h) + 4
    svg = (f'<svg viewBox="-2 -2 {BLOCK_W + 4:.2f} {vh:.2f}" role="img" aria-label="{html.escape(label)}">'
           + "".join(parts) + "</svg>")
    return svg, dict(h=used_h, over_h=over_h, free=BLOCK_H - used_h, n=len(cells(st)), cw=cw, ch=ch)


# Q1-B's claim: a type with twenty marks, one sketch each in the same grid, runs past the block's foot.
_, _ch20 = 4, block(style(what="mark"), "s5.probe", "probe")[1]["ch"]
assert EDGE + HT + 2.5 + 5 * _ch20 + 4 * GAP + 1.6 * H + 0.25 * H + EDGE > BLOCK_H


QUESTIONS = [
    ("Q1", "ماذا ترسم كتلة أشكال الأسياخ", [("A", style(), True), ("B", style(what="mark"), False), ("C", style(what="bent"), False)]),
    ("Q2", "الحلقة، وكود شكلها لم يُحسم بعد", [("A", style(), True), ("B", style(ring="none"), False)]),
]
LETTER_AR = {"A": "أ", "B": "ب", "C": "ج"}


def sp(key, value, digits=0):
    return S(key, value, digits, "span")


def fit(k, info):
    if info["over_h"]:
        return f'<span class="no">لا يدخل الكتلة: يزيد {sp(f"{k}.overh", math.ceil(info["over_h"]))} مم ارتفاعًا (الأحمر)</span>'
    return (f'<span class="yes">يدخل الكتلة</span>: {sp(f"{k}.n", info["n"])} رسومات، يشغل {sp(f"{k}.usedh", math.ceil(info["h"]))} '
            f'من {sp("s5.blk.h", BLOCK_H)} مم ارتفاعًا، ويبقى {sp(f"{k}.free", math.floor(info["free"]))} مم فارغة')


def marks_span(bars):
    return "، ".join(N(b["mark"], "span") for b in bars)


def words(q, L, k, st, info):
    s00, s77, sr = SHAPES[0][2], SHAPES[1][2], SHAPES[2][2]
    W = {
        ("Q1", "A"): (f'رسم واحد لكل كود شكل، عليه حروف المقاسات A وB وC كما في {N("BS 8666", "span")}، وتحته العلامات التي تستعمله: '
                      f'{N("00", "span")} مستقيم ({marks_span(s00)})، و{N("77", "span")} حلزون ({marks_span(s77)})، والحلقة ({marks_span(sr)}). '
                      f'قيم A وB وC لكل علامة تُقرأ من جدول الأسياخ، وهي فيه أصلًا (أعمدة A وB وC).',
                      "كل رقم يُكتب في مكان واحد، هو الجدول؛ وعدد الرسومات لا يكبر بعدد العلامات: نوع أطول بعشرين علامة يبقى بثلاثة رسومات.",
                      "توصية هذه الجلسة؛ رسم الكود بحروفه وقيمها في الجدول هو طريقة BS 8666 (رقم البند لم يُراجع)؛ أعمدة A وB وC من إجابتك في الخطوة الرابعة (#610 issuecomment-7799089586)"),
        ("Q1", "B"): (f'رسم لكل علامة ({sp("s5.nbars", len(BARS))} رسومات)، عليه قيمها نفسها: {N("P1-01", "span")} طوله {sp("s5.Q1B.P1-01.A", s00[0]["A"])}، '
                      f'و{N("P1-04", "span")} A {sp("s5.Q1B.P1-04.A", s77[0]["A"])} وB {sp("s5.Q1B.P1-04.B", s77[0]["B"])} وC {sp("s5.Q1B.P1-04.C", s77[0]["C"], 2)} لفة.',
                      "ضد: كل قيمة مكتوبة مرتين، في الجدول وفي الرسم؛ والرسومات تكثر بعدد العلامات، فنوع بعشرين علامة لا يدخل الكتلة.", None),
        ("Q1", "C"): (f'الأشكال المثنية وحدها: {N("77", "span")} والحلقة؛ والسيخ المستقيم {N("00", "span")} لا يُرسم، لأن كوده وطوله في الجدول يكفيان.',
                      f'ضد: ثلاث علامات من {sp("s5.nbars", len(BARS))} ({marks_span(s00)}) بلا رسم، فيبحث القارئ عنها في الكتلة ولا يجدها.', None),
        ("Q2", "A"): (f'تُرسم الحلقة بقيمها هي، لأنه لا كود لها بعد يحمل حروفًا: قطر محورها {sp("s5.Q2A.dc", RING_DC)} مم '
                      f'والوصلة {sp("s5.Q2A.lap", RING_LAP)} مم ({sp("s5.lapphi", s1.PREF["lapRing"])} {TIMES} T{sp("s5.ringbar", RING["bar"])})، '
                      f'وطولها {sp("s5.Q2A.len", RING["length"])} مم كما في الجدول. عنوانها «RING {DOT} CODE PENDING».',
                      f"الورشة تحتاج شكل الحلقة الآن، والأرقام من النموذج؛ وحين يُحسم كودها في {N("#231", "span")} يصير عنوانها كودها وتصير قيمها حروفًا كباقي الأشكال.",
                      "توصية هذه الجلسة؛ القطر 956 هو ما رسمته القطاعات في الخطوة الثالثة (#610 issuecomment-7778750994)؛ كود الحلقة قرار الخطة الخامس (#310)، ينتظر #231"),
        ("Q2", "B"): (f'لا تُرسم الحلقة حتى يُحسم كودها، ويُكتب تحت الرسومات سطر الكود «{html.escape(s4.RINGS_PENDING)}».',
                      f'ضد: علامة {N("P1-08", "span")} ({sp("s5.Q2B.total", RING["total"])} حلقة في النوع) بلا رسم، والورشة تسأل عن شكلها.', None),
    }
    what, why, src = W[(q, L)]
    out = f'<p>{what} {fit(k, info)}.</p>'
    if src is not None:
        out += f'<p class="pro"><b>السبب:</b> {why}</p><p class="spec">المصدر: <cite>{src}</cite></p>'
    else:
        out += f'<p class="con">{why}</p>'
    return out


TITLE = {("Q1", "A"): "رسم لكل كود شكل، بالحروف", ("Q1", "B"): "رسم لكل علامة، بالقيم", ("Q1", "C"): "المثنية وحدها",
         ("Q2", "A"): "تُرسم بقيمها، «الكود معلّق»", ("Q2", "B"): "لا تُرسم حتى يُحسم كودها"}


def question_html(q, name, opts):
    cards, lines = [], []
    for L, st, rec in opts:
        k = f"s5.{q}{L}"
        svg, info = block(st, k, f"{q} option {L}")
        tag = ' <span class="rec">(موصى به)</span>' if rec else ""
        cards.append(f'<div class="{"recd" if rec else ""}" id="{q}-{L}"><h4>{LETTER_AR[L]}. {html.escape(TITLE[(q, L)])}{tag}</h4>'
                     f'{words(q, L, k, st, info)}<div class="fig">{svg}</div></div>')
        lines.append(f"{k}{' (rec)' if rec else ''}: {info['n']} sketches, cells {info['cw']:.1f} x {info['ch']:.1f}, "
                     f"used height {info['h']:.1f} of {BLOCK_H:g}, over {info['over_h']:.1f}, free {info['free']:.1f}")
    return (f'<section class="band" id="{q}" style="padding-top:0"><div class="wrap"><h2>{N(q, "span")}: {html.escape(name)}</h2>'
            f'<div class="opt">{"".join(cards)}</div></div></section>'), lines


INTRO = (f'الجزء الرابع من لوحة {N("A1", "span")}: كتلة أشكال الأسياخ {sp("s5.blk.w", BLOCK_W)} {TIMES} {sp("s5.blk.h", BLOCK_H)} مم، أعلى العمود الأيمن. '
         f'ما أجبته يبقى ولا يُسأل ثانية: النص {sp("h", H, 1)} مم والعنوان {sp("ht", HT, 1)} مم، والمقاسات بشرطات مائلة (<cite>#610 issuecomment-7771150293</cite>)، '
         f'وجدول الأسياخ بأعمدته الاثني عشر، ومنها Shape code وA وB وC (<cite>#610 issuecomment-7799089586</cite>). '
         f'الرسومات بلا مقياس، كالواجهة. كل خيار مرسوم بمقاس الورق من النموذج ({N("P1", "span")}، {sp("s5.nbars", len(BARS))} علامات بثلاثة أشكال)، '
         f'ويتغيّر فيه ما يسأل عنه السؤال فقط؛ والباقي هو الخيار الموصى به في السؤال الآخر.')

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
