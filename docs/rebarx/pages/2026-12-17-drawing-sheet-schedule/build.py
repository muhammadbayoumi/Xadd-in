"""The drawing sheet's bar schedule, part 3, for the owner (RebarX, study #610, step 4).

    python -I build.py [<repo> [index.html]]

Steps 2 and 3 settled text 3.5 mm and titles 5 mm, and each bar mark as count, type and size, then mark (`10T25-P1-01`).
Those hold here and are not asked again. The bar mark in the schedule is the code's own (`P1-01`, BbsSchedule.cs), the
very tail of the elevation's call-out, so the tie between the two is settled by the sources and not asked either.
This page asks what is left for part 3 (the 340 x 444 mm block of step 1's sheet, under the sections):

    Q1 the columns, Q2 where the schedule stands in the block, Q3 which mass tables go on the sheet, Q4 totals and rounding.

Every option is the whole block at paper size, drawn by `block(style)` from tools/rebarx/pile_model.py's schedule of
`example-p1`, with one setting of the recommended style changed. The columns are read from BbsSchedule.cs and
BbsMasses.cs, so the page follows the code's names and order. The step-3 builder is imported, with steps 2 and 1 under
it: their `S`, `N`, `check`, `Out` and `width`. Each writes its own page to a scratch file, so their checks run and
their pages in the repository are not touched. This page's keys start with `s4.` or `bbs.`.
"""
import html
import importlib.util
import os
import re
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
ARGS = [a for a in sys.argv[1:] if not a.startswith("--")]
REPO = ARGS[0] if ARGS else os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
OUT = ARGS[1] if len(ARGS) > 1 else os.path.join(HERE, "index.html")
STEP3 = os.path.join(REPO, "docs", "rebarx", "pages", "2026-12-16-drawing-sheet-sections")

_argv = sys.argv
sys.argv = [os.path.join(STEP3, "build.py"), REPO, os.path.join(tempfile.gettempdir(), "rebarx-610-step3-index.html")]
_spec = importlib.util.spec_from_file_location("step3", os.path.join(STEP3, "build.py"))
s3 = importlib.util.module_from_spec(_spec)
sys.modules["step3"] = s3
_spec.loader.exec_module(s3)
sys.argv = _argv
s2, s1, m = s3.s2, s3.s1, s3.m
S, N, f, Out, width, plain = s2.S, s2.N, s2.f, s2.Out, s2.width, s2.plain
TIMES = s2.TIMES

# ---- the block, the step-2 answers, the code's columns --------------------------------------------------------------

_, _, _, _, BLOCK_W, BLOCK_H = s1.BLOCKS[2]           # part 3 of step 1's sheet, under the sections
assert (BLOCK_W, BLOCK_H) == (340.0, 444.0), (BLOCK_W, BLOCK_H)
H, HT = s2.REC["h"], s2.REC["ht"]                     # step 2's Q1: 3.5 and 5 mm
EDGE = 3.0                                            # mm inside the block's edge (steps 2 and 3)
ROW = 2.0 * H                                         # mm: a row is twice the text height (the session's own)
PAD = 2.0                                             # mm: inside a cell, each side (the session's own)
GAP = 8.0                                             # mm: between the schedule and a mass table (the session's own)

UI = os.path.join(REPO, "modules", "rebarx", "mbi.rebarx.ui", "Results")
_cols = lambda s: [(h, fmt or "") for h, _, fmt in re.findall(r'new ResultColumn\("([^"]+)", ResultColumnKind\.(\w+)(?:, "([^"]+)")?\)', s)]  # noqa: E731
BBS_CS = open(os.path.join(UI, "BbsSchedule.cs"), encoding="utf-8").read()
MASS_CS = open(os.path.join(UI, "BbsMasses.cs"), encoding="utf-8").read()
COLS = _cols(BBS_CS)
MCOLS = _cols(MASS_CS)
BY_SIZE, BY_TYPE = MCOLS[:2], MCOLS[2:]
assert [h for h, _ in COLS] == ["Member", "Bar mark", "Type and size", "No. of members", "No. in each", "Total no.", "Length",
                                "Shape code", "A", "B", "C", "Mass"], COLS
assert dict(COLS)["C"] == "0.00" and dict(COLS)["Mass"] == "0.0" and dict(COLS)["Length"] == "0"
assert [h for h, _ in BY_SIZE] == ["Type and size", "Mass"]
assert [h for h, _ in BY_TYPE] == ["Member", "No. of members", "Mass per pile", "Mass", "Not calculated"]
assert '"Total written" : "Total"' in MASS_CS

# ---- the model's schedule of P1 -------------------------------------------------------------------------------------

SCH = m.schedule(s1.EXAMPLE)
assert not SCH["issues"], SCH["issues"]
(TYPE,) = SCH["types"]
assert TYPE["type"] == "P1" and [b["mark"] for b in TYPE["bars"]] == [b["mark"] for b in s2.G["bars"]]
ROWS = TYPE["bars"]
assert len(ROWS) == 8

DIGITS = {"0": 0, "0.0": 1, "0.00": 2}


def cell(col, b, k):
    """One cell of the BBS row of bar b, as BbsSchedule.Row writes it, and the column's format."""
    mk = b["mark"]
    if col == "Member":
        return N(TYPE["type"])
    if col == "Bar mark":
        return N(mk)
    if col == "Type and size":
        return f'T{S(f"bbs.{mk}.d", b["bar"])}'
    if col == "No. of members":
        return S(f"bbs.{mk}.piles", b["piles"])
    if col == "No. in each":
        return S(f"bbs.{mk}.each", b["perPile"])
    if col == "Total no.":
        return S(f"bbs.{mk}.total", b["total"])
    if col == "Length":
        return S(f"bbs.{mk}.len", b["length"])
    if col == "Shape code":
        return N(b["code"]) if b["code"] else ""
    if col in ("A", "B", "C"):
        v = b[col]
        return "" if v is None else S(f"bbs.{mk}.{col}", v, DIGITS[dict(COLS)[col]])
    if col == "Mass":
        return mass(f"bbs.{mk}.kg", b["kgTotal"], k)
    raise AssertionError(col)


REC = dict(cols="code", place="top", masses="size", total="sum")


def style(**kw):
    out = dict(REC)
    out.update(kw)
    return out


def mass_digits(st):
    return 0 if st["total"] == "kg" else DIGITS[dict(COLS)["Mass"]]


def mass(key, v, k, st=None):
    st = st or CUR["st"]
    return S(key if mass_digits(st) else f"{key}.kg0", v, mass_digits(st))


CUR = {}
HEAD = {"Member": ["Member"], "Bar mark": ["Bar", "mark"], "Type and size": ["Type and", "size"], "No. of members": ["No. of", "members"],
        "No. in each": ["No. in", "each"], "Total no.": ["Total", "no."], "Length": ["Length"], "Shape code": ["Shape", "code"],
        "A": ["A"], "B": ["B"], "C": ["C"], "Mass": ["Mass"], "Mass per pile": ["Mass per", "pile"], "Not calculated": ["Not", "calculated"]}
for h, _ in COLS + MCOLS:
    assert " ".join(HEAD[h]) == h, h                  # a header is only wrapped, never reworded


def table(o, x0, y0, heads, rows, total, k):
    """A table from (x0, y0): heads, then rows of cells, then a total row (label, column index, value markup). Returns
    its width and height."""
    widths = []
    for i, h in enumerate(heads):
        w = max(width(l, H) for l in HEAD[h])
        for r in rows:
            w = max(w, width(r[i], H))
        if total and total[1] == i:
            w = max(w, width(total[2], H))
        widths.append(w + 2 * PAD)
    if total:                                         # the label spans the columns before the value
        need = width(total[0], H) + 2 * PAD
        have = sum(widths[:total[1]])
        if need > have:
            widths[0] += need - have
    W = sum(widths)
    hh = ROW * (1 + 0.45 * (max(len(HEAD[h]) for h in heads) - 1))
    nrow = len(rows) + (1 if total else 0)
    Ht = hh + nrow * ROW
    o.g(f'<rect x="{f(x0)}" y="{f(y0)}" width="{f(W)}" height="{f(Ht)}" class="tb"/>')
    o.g(f'<rect x="{f(x0)}" y="{f(y0)}" width="{f(W)}" height="{f(hh)}" class="th"/>')
    x = x0
    for i, h in enumerate(heads):
        if i:                                         # the total row's label spans the columns before the value
            bot = y0 + Ht - (ROW if total and i < total[1] else 0.0)
            o.g(f'<path d="M{f(x)} {f(y0)}V{f(bot)}" class="grid" stroke-width="0.25"/>')
        lines = HEAD[h]
        for li, l in enumerate(lines):
            yy = y0 + hh / 2 + (li - (len(lines) - 1) / 2) * 1.2 * H + 0.35 * H
            o.t(x + widths[i] / 2, yy, html.escape(l), H, "middle", bold=True)
        right = h not in ("Member", "Bar mark", "Type and size", "Shape code", "Not calculated")
        for ri, r in enumerate(rows):
            yy = y0 + hh + ri * ROW + ROW / 2 + 0.35 * H
            if r[i]:
                if right:
                    o.t(x + widths[i] - PAD, yy, r[i], H, "end")
                else:
                    o.t(x + PAD, yy, r[i], H, "start")
        x += widths[i]
    for ri in range(nrow):
        yy = y0 + hh + ri * ROW
        o.g(f'<path d="M{f(x0)} {f(yy)}H{f(x0 + W)}" class="grid" stroke-width="{0.5 if ri == 0 else 0.25}"/>')
    if total:
        yy = y0 + hh + len(rows) * ROW
        o.g(f'<path d="M{f(x0)} {f(yy)}H{f(x0 + W)}" class="grid" stroke-width="0.5"/>')
        o.t(x0 + PAD, yy + ROW / 2 + 0.35 * H, html.escape(total[0]), H, "start", bold=True)
        o.t(x0 + sum(widths[:total[1] + 1]) - PAD, yy + ROW / 2 + 0.35 * H, total[2], H, "end", bold=True)
    return W, Ht


def schedule_part(o, x0, y0, st, k):
    cols = [h for h, _ in COLS]
    if st["cols"] == "short":
        cols = [h for h in cols if h not in ("Member", "No. of members")]
    rows = [[cell(h, b, k) for h in cols] for b in ROWS]
    title = f'BAR SCHEDULE {EN} TYPE {N(TYPE["type"])}'
    if st["cols"] == "short":
        title += f' ({S("bbs.piles", TYPE["piles"])} PILES)'
    o.t(x0, y0 + HT, title, HT, "start", bold=True)
    o.t(x0, y0 + HT + 1.6 * H, f'Dimensions in mm; C in turns for shape {N("77")}; mass in kg', H, "start", "mut")
    ty = y0 + HT + 1.6 * H + 2.5
    if st["total"] in ("sum", "kg"):                 # the exact mass, written to the column's places
        tot = TYPE["kgTotal"]
    else:                                             # the sum of the masses as printed
        d = mass_digits(st)
        tot = sum(float(f'{b["kgTotal"]:.{d}f}') for b in ROWS)
    tkey = {"sum": "bbs.total", "printed": f"{k}.printed", "kg": "bbs.total.kg0"}[st["total"]]
    total = ("Total", cols.index("Mass"), S(tkey, tot, mass_digits(st)))
    w, h = table(o, x0, ty, cols, rows, total, k)
    return w, ty + h - y0, tot


def masses_part(o, x0, y0, st, k):
    """The mass tables under the schedule: by size (this type's bars by their size, smallest first, as BbsMasses orders
    them), and in B by type as well."""
    w_all, y = 0.0, y0
    if st["masses"] == "none":
        return 0.0, 0.0
    sizes = {}
    for b in ROWS:
        sizes[b["bar"]] = sizes.get(b["bar"], 0.0) + b["kgTotal"]
    rows = [[f'T{S(f"bbs.size{d:g}.d", d)}', mass(f"bbs.size{d:g}.kg", kg, k, st)] for d, kg in sorted(sizes.items())]
    o.t(x0, y + HT, "MASS BY SIZE", HT, "start", bold=True)
    w, h = table(o, x0, y + HT + 2.5, [hd for hd, _ in BY_SIZE], rows, ("Total", 1, mass("bbs.total", TYPE["kgTotal"], k, st)), k)
    w_all, y = max(w_all, w), y + HT + 2.5 + h
    if st["masses"] == "both":
        y += GAP
        rows = [[N(TYPE["type"]), S("bbs.piles", TYPE["piles"]), mass("bbs.perpile", TYPE["kgPerPile"], k, st),
                 mass("bbs.total", TYPE["kgTotal"], k, st), ""]]
        o.t(x0, y + HT, "MASS BY TYPE", HT, "start", bold=True)
        w, h = table(o, x0, y + HT + 2.5, [hd for hd, _ in BY_TYPE], rows, ("Total", 3, mass("bbs.total", TYPE["kgTotal"], k, st)), k)
        w_all, y = max(w_all, w), y + HT + 2.5 + h
    return w_all, y - y0


EN = "–"


def block(st, k, label):
    CUR["st"] = st
    o = Out()
    o.g(f'<rect x="0" y="0" width="{BLOCK_W:g}" height="{BLOCK_H:g}" class="blk"/>')
    # Draw once at the top to measure, then place.
    probe = Out()
    w1, h1, tot = schedule_part(probe, EDGE, EDGE, st, k)
    w2, h2 = masses_part(probe, EDGE, EDGE, st, k)
    used_h = h1 + (GAP + h2 if h2 else 0.0)
    y0 = EDGE if st["place"] == "top" else BLOCK_H - EDGE - used_h
    schedule_part(o, EDGE, y0, st, k)
    if h2:
        masses_part(o, EDGE, y0 + h1 + GAP, st, k)
    used_w = EDGE + max(w1, w2) + EDGE
    over_w = max(0.0, used_w - BLOCK_W)
    over_h = max(0.0, used_h + 2 * EDGE - BLOCK_H)
    parts = [svg for svg, _ in o.items]
    extra = ""
    if over_w:
        parts.insert(1, f'<rect x="{BLOCK_W:g}" y="0" width="{over_w:.2f}" height="{BLOCK_H:g}" class="over"/>')
    if over_h:
        parts.insert(1, f'<rect x="0" y="{BLOCK_H:g}" width="{BLOCK_W:g}" height="{over_h:.2f}" class="over"/>')
    vw, vh = BLOCK_W + over_w + 4, BLOCK_H + over_h + 4
    svg = (f'<svg viewBox="-2 -2 {vw:.2f} {vh:.2f}" role="img" aria-label="{html.escape(label)}">' + "".join(parts) + extra + "</svg>")
    free_below = BLOCK_H - EDGE - (y0 + used_h)
    free_above = y0 - EDGE
    return svg, dict(w=used_w, h=used_h, over_w=over_w, over_h=over_h, slack_w=BLOCK_W - used_w, below=free_below,
                     above=free_above, total=tot, sched_w=w1)


QUESTIONS = [
    ("Q1", "أعمدة الجدول", [("A", style(), True), ("B", style(cols="short"), False)]),
    ("Q2", "أين يقف الجدول في الكتلة", [("A", style(), True), ("B", style(place="bottom"), False)]),
    ("Q3", "جداول الكتلة على اللوحة", [("A", style(), True), ("B", style(masses="both"), False), ("C", style(masses="none"), False)]),
    ("Q4", "المجموع والتقريب", [("A", style(), True), ("B", style(total="printed"), False), ("C", style(total="kg"), False)]),
]
LETTER_AR = {"A": "أ", "B": "ب", "C": "ج"}

PRINTED1 = sum(float(f'{b["kgTotal"]:.1f}') for b in ROWS)
PRINTED0 = sum(float(f'{b["kgTotal"]:.0f}') for b in ROWS)
assert abs(PRINTED1 - TYPE["kgTotal"]) > 0.05      # the rows as printed do not add up to the total: why Q4 is asked


def sp(key, v, d=0):
    return S(key, v, d, "span")


def words(q, L, k, st, info):
    fit = (f'<span class="yes">يدخل الكتلة</span>، ويبقى {sp(f"{k}.slackw", info["slack_w"])} مم عرضًا '
           f'و{sp(f"{k}.free", info["below"] + info["above"])} مم ارتفاعًا' if not (info["over_w"] or info["over_h"]) else
           '<span class="no">لا يدخل الكتلة</span>')
    tot1 = sp("bbs.total", TYPE["kgTotal"], 1)
    W = {
        ("Q1", "A"): (f'الأعمدة الاثنا عشر كما في جدول Excel <code>RebarX_BBS</code> وبترتيبه: Member أولًا، ثم Bar mark … Mass؛ '
                      f'عرض الجدول {sp(f"{k}.w", info["sched_w"])} مم.',
                      "اللوحة تطبع صفوف جدول Excel نفسه لهذا النوع، فلا يُبنى جدول ثانٍ؛ وهو الترتيب الذي اخترته.",
                      "<cite>BbsSchedule.cs (Columns)؛ #310 issuecomment-7651189388، الإجابة 3؛ قاعدة «البناء الدائم من أول مرة»</cite>"),
        ("Q1", "B"): (f'عشرة أعمدة: بلا Member ولا No. of members، ويُكتب العدد في العنوان «{sp("bbs.piles", TYPE["piles"])} PILES»؛ '
                      f'عرض الجدول {sp(f"{k}.w", info["sched_w"])} مم.',
                      "ضد: جدول اللوحة يخالف جدول Excel، فيُبنى ويُختبر مرتين؛ والعرض لا يحتاج التوفير.", None),
        ("Q2", "A"): (f'الجدول في أعلى الكتلة تحت القطاعات مباشرة، وجدول الكتلة تحته؛ ويبقى تحتهما {sp(f"{k}.below", info["below"])} مم.',
                      "يُقرأ بعد الواجهة والقطاعات بالترتيب؛ والفراغ في الأسفل يتسع لنوع فيه أسياخ أكثر.",
                      "توصية هذه الجلسة"),
        ("Q2", "B"): (f'الجدول في أسفل الكتلة، على حافة الإطار؛ ويبقى فوقه {sp(f"{k}.above", info["above"])} مم فارغة تحت القطاعات.',
                      "ضد: فراغ كبير بين القطاعات والجدول، ولا يكسب شيئًا.", None),
        ("Q3", "A"): (f'جدول «الكتلة حسب القطر» لهذا النوع تحت الجدول: T{sp("bbs.size12.d", 12)} وT{sp("bbs.size20.d", 20)} وT{sp("bbs.size25.d", 25)}، '
                      f'ومجموعه {tot1} كجم.',
                      "اللوحة لنوع واحد (إجابتك في الخطوة الأولى)، فجدول الكتلة حسب النوع يصير صفًا واحدًا يكرر المجموع؛ والكتلة حسب القطر هي ما يُطلب به الحديد.",
                      f'توصية هذه الجلسة؛ <cite>#610، الأجزاء: لوحة لكل نوع</cite>. الكود يحسب <code>RebarX_MassBySize</code> للمشروع كله، فاللوحة تحتاجه لنوعها: يُفتح issue لجلسة كود RebarX'),
        ("Q3", "B"): (f'الجدولان كما في Excel: حسب القطر، وحسب النوع ({N("P1", "span")}: {sp("bbs.piles", TYPE["piles"])} خازوقًا، '
                      f'{sp("bbs.perpile", TYPE["kgPerPile"], 1)} كجم للخازوق).',
                      "ضد: جدول النوع صف واحد يكرر ما في الجدول الأول وفي العنوان.", None),
        ("Q3", "C"): ("بلا جدول كتلة؛ يبقى سطر المجموع في الجدول وحده.", "ضد: لا يُعرف من اللوحة كم يُطلب من كل قطر.", None),
        ("Q4", "A"): (f'كتلة كل صف بخانة عشرية واحدة، والمجموع {tot1} كجم من الكتلة الدقيقة، كما يكتبه Excel '
                      f'(ويُكتب «Total written» بدل «Total» ما دام هناك Error). جمع الصفوف كما طُبعت {sp("s4.printed1", PRINTED1, 1)}: '
                      f'يختلف بـ {sp("s4.diff1", TYPE["kgTotal"] - PRINTED1, 1)} كجم.',
                      "رقم واحد في Excel وفي اللوحة؛ والفرق أقل من خانة الطباعة.",
                      f'<cite>BbsSchedule.cs: Mass «{N("0.0", "span")}»؛ BbsMasses.cs: المجموع «sum of the column»</cite>'),
        ("Q4", "B"): (f'كتلة كل صف بخانة واحدة، والمجموع جمع الصفوف كما طُبعت: {sp("s4.printed1", PRINTED1, 1)} كجم.',
                      f'ضد: يخالف مجموع Excel ({tot1}) بـ {sp("s4.diff1", TYPE["kgTotal"] - PRINTED1, 1)} كجم، ويحتاج تغيير الكود.', None),
        ("Q4", "C"): (f'كتلة كل صف بالكيلو الصحيح، والمجموع {sp("bbs.total.kg0", TYPE["kgTotal"])} كجم؛ جمع الصفوف كما طُبعت {sp("s4.printed0", PRINTED0)}.',
                      f'ضد: يخالف تنسيق Excel «{N("0.0", "span")}»، ولا يزول الفرق.', None),
    }
    what, why, src = W[(q, L)]
    out = f'<p>{what} {fit}.</p>'
    if src is not None:
        out += f'<p class="pro"><b>السبب:</b> {why}</p><p class="spec">المصدر: {src}</p>'
    else:
        out += f'<p class="con">{why}</p>'
    return out


TITLE = {("Q1", "A"): "أعمدة الكود الاثنا عشر", ("Q1", "B"): "عشرة أعمدة", ("Q2", "A"): "أعلى الكتلة", ("Q2", "B"): "أسفل الكتلة",
         ("Q3", "A"): "حسب القطر فقط", ("Q3", "B"): "الجدولان", ("Q3", "C"): "بلا جدول",
         ("Q4", "A"): "خانة واحدة، المجموع الدقيق", ("Q4", "B"): "خانة واحدة، جمع المطبوع", ("Q4", "C"): "كيلو صحيح"}


def question_html(q, name, opts):
    cards, lines = [], []
    for L, st, rec in opts:
        k = f"s4.{q}{L}"
        svg, info = block(st, k, f"{q} option {L}")
        tag = ' <span class="rec">(موصى به)</span>' if rec else ""
        cards.append(f'<div class="{"recd" if rec else ""}" id="{q}-{L}"><h4>{LETTER_AR[L]}. {html.escape(TITLE[(q, L)])}{tag}</h4>'
                     f'{words(q, L, k, st, info)}<div class="fig">{svg}</div></div>')
        lines.append(f"{k}{' (rec)' if rec else ''}: used {info['w']:.0f} x {info['h']:.0f} mm, over {info['over_w']:.0f} / {info['over_h']:.0f}, "
                     f"below {info['below']:.0f}, above {info['above']:.0f}, total {info['total']:.1f}")
    return (f'<section class="band" id="{q}" style="padding-top:0"><div class="wrap"><h2>{N(q, "span")}: {html.escape(name)}</h2>'
            f'<div class="opt">{"".join(cards)}</div></div></section>'), lines


INTRO = (f'الجزء الثالث من لوحة {N("A1", "span")}: كتلة جدول الأسياخ {sp("blk3.w", BLOCK_W)} {TIMES} {sp("blk3.h", BLOCK_H)} مم، تحت القطاعات. '
         f'ما أجبته يبقى ولا يُسأل ثانية: النص {sp("h", H, 1)} مم والعنوان {sp("ht", HT, 1)} مم (<cite>#610 issuecomment-7771150293</cite>). '
         f'وعلامة السيخ في الجدول هي علامة الكود نفسها (<bdi class="en">{N("P1-01", "span")}</bdi>)، وهي آخر نص الواجهة '
         f'<bdi class="en">{sp("bar.P1-01.n", 10)}T{sp("bar.P1-01.d", 25)}-{N("P1-01", "span")}</bdi>، فالربط بينهما محسوم من المصدر ولا يُسأل. '
         f'كل خيار هو الكتلة كاملة بمقاس الورق، من جدول النموذج ({N("P1", "span")}: {sp("bbs.piles", TYPE["piles"])} خازوقًا، {sp("bbs.rows", len(ROWS))} صفوف)، '
         f'ويتغيّر فيه ما يسأل عنه السؤال فقط. ارتفاع الصف {sp("s4.row", ROW, 1)} مم (ضعف النص؛ توصية هذه الجلسة). '
         f'خانات الحلقة {N("P1-08", "span")} في Shape code وA وB وC فارغة كما يكتبها الكود، حتى يُحسم رمز شكلها ({N("#231", "span")}).')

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
