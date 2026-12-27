"""The drawing sheet's bar schedule, part 3, for the owner (RebarX, study #610, step 4).

    python -I build.py [<repo> [index.html]]

Steps 2 and 3 settled the elevation and the sections: text 3.5 mm and titles 5 mm, and each bar mark once as count,
type and size, then mark (`10T25-P1-01`). Those answers hold for the schedule too, and are not asked again. The columns
of the workbook's BBS are the owner's (#310 issuecomment-7651189388, answer 3; BbsSchedule.Columns). This page asks what
is left for part 3 (the 340 x 444 mm block of step 1's sheet, under the sections):

    Q1 the columns on a sheet of one type, Q2 where the schedule stands, Q3 the mass tables, Q4 totals and rounding.

Every option is drawn at paper size by `block(style)` from tools/rebarx/pile_model.py (P1, the model's example-p1),
with one setting of the recommended style changed. The step-3 builder is imported, with steps 2 and 1 under it: its
`S`, `N`, `check`, `Out` and the example's numbers. Each writes its own page to a scratch file, so their checks run and
their pages in the repository are not touched. The option keys are prefixed `s4.`.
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
STEP3 = os.path.join(REPO, "docs", "rebarx", "pages", "2026-12-16-drawing-sheet-sections")

_argv, _stdout = sys.argv, sys.stdout
with tempfile.TemporaryDirectory() as scratch:
    sys.argv = [os.path.join(STEP3, "build.py"), REPO, os.path.join(scratch, "rebarx-610-step3-index.html")]
    sys.stdout = open(os.devnull, "w", encoding="utf-8")          # the earlier steps' reports are not this page's
    _spec = importlib.util.spec_from_file_location("step3", os.path.join(STEP3, "build.py"))
    s3 = importlib.util.module_from_spec(_spec)
    sys.modules["step3"] = s3
    _spec.loader.exec_module(s3)
sys.stdout.close()
sys.argv, sys.stdout = _argv, _stdout
s2, s1 = s3.s2, s3.s1
S, N, f, Out, width, plain = s2.S, s2.N, s2.f, s2.Out, s2.width, s2.plain
EN_DASH, DOT, TIMES = s2.EN_DASH, s2.DOT, s2.TIMES

# ---- the model's schedule for P1 -----------------------------------------------------------------------------------

TYPE = next(t for t in s1.RESULT["types"] if t["type"] == "P1")
BARS = TYPE["bars"]
assert [b["mark"] for b in BARS] == [f"P1-0{i}" for i in range(1, 9)], [b["mark"] for b in BARS]
assert TYPE["piles"] == s1.N_P1_PILES == 24
assert all(b["piles"] == TYPE["piles"] and b["total"] == b["piles"] * b["perPile"] for b in BARS)
assert abs(sum(b["kgTotal"] for b in BARS) - TYPE["kgTotal"]) < 1e-6
assert abs(TYPE["kgPerPile"] * TYPE["piles"] - TYPE["kgTotal"]) < 1e-6
RING = [b for b in BARS if b["role"] == "ring"]
assert len(RING) == 1 and RING[0]["code"] is None      # the ring's shape code waits for #231 (BbsSummary.RingsPending)
RINGS_PENDING = "The shape code of rings is pending."   # BbsSummary.cs, the constant RingsPending

# The call-out on the elevation (step 2, Q5) is the schedule's No. in each, Type and size, and Bar mark, read together.
P101 = next(b for b in BARS if b["mark"] == "P1-01")
assert f'{P101["perPile"]}T{P101["bar"]:g}-{P101["mark"]}' == "10T25-P1-01"
assert s2.BARS["P1-01"]["perPile"] == P101["perPile"] and s2.BARS["P1-01"]["bar"] == P101["bar"]

# ---- the block, and the answers carried over -----------------------------------------------------------------------

_, _, BX, BY, BLOCK_W, BLOCK_H = s1.BLOCKS[2]           # part 3 of step 1's sheet: 340 x 444 mm
assert (BLOCK_W, BLOCK_H) == (340.0, 444.0)
H, HT = s2.REC["h"], s2.REC["ht"]                     # step 2's Q1: 3.5 and 5 mm
EDGE = 3.0                                            # mm inside the block's edge (step 3's)
PAD = 1.5                                             # mm inside a cell, each side (the session's own)
RH = 2.0 * H                                          # a row: twice the text height (the session's own)
HH = 2 * 1.45 * H + 1.5                               # a two-line header row
GAP_T = 8.0                                           # mm between two tables (the session's own)


def rnd(x, d):
    """Half up, as Excel's number format shows a value."""
    return math.floor(x * 10 ** d + 0.5) / 10 ** d


ROUND = {"row": 1, "exact": 1, "kg": 0}               # the mass's places in each rounding option


def masses(mode):
    """Each bar's mass as printed, each size's, and the totals: in "row" and "kg" every total is the sum of the rows as
    printed; in "exact", as BbsMasses.Of sums them today, the sum of the unrounded masses."""
    d = ROUND[mode]
    row = {b["mark"]: rnd(b["kgTotal"], d) for b in BARS}
    sizes = sorted({b["bar"] for b in BARS})
    if mode == "exact":
        size = {s: sum(b["kgTotal"] for b in BARS if b["bar"] == s) for s in sizes}
        total = TYPE["kgTotal"]
    else:
        size = {s: sum(row[b["mark"]] for b in BARS if b["bar"] == s) for s in sizes}
        total = sum(row.values())
    return dict(d=d, row=row, size=size, total=total, sizes=sizes,
                rows_add=sum(row.values()), sizes_add=sum(rnd(v, d) for v in size.values()))


M_ROW, M_EXACT, M_KG = masses("row"), masses("exact"), masses("kg")
assert M_ROW["sizes"] == [12.0, 20.0, 25.0]
# The finding this question rests on: as the code sums them, the printed rows and the printed sizes do not add up to
# the printed total.
assert rnd(M_EXACT["total"], 1) == 41039.6 and rnd(M_EXACT["rows_add"], 1) == 41039.5 and rnd(M_EXACT["sizes_add"], 1) == 41039.7
assert rnd(M_ROW["total"], 1) == rnd(M_ROW["rows_add"], 1) == rnd(M_ROW["sizes_add"], 1) == 41039.5
assert M_KG["total"] == 41039 and rnd(TYPE["kgTotal"], 0) == 41040

# ---- drawing a table -----------------------------------------------------------------------------------------------

def header(name):
    words = name.split(" ")
    if len(words) == 1:
        return [name, ""]
    cut = 2 if len(words) > 2 else 1
    return [" ".join(words[:cut]), " ".join(words[cut:])]


def table(o, x0, y0, cols, rows, total=None):
    """cols: (header, align); rows: lists of cell markup. Draws the table from (x0, y0); returns (width, height)."""
    widths = []
    for i, (name, _) in enumerate(cols):
        cells = [r[i] for r in rows] + ([total[i]] if total else [])
        w = max([width(line, H) * 1.08 for line in header(name)] + [width(c, H) for c in cells if c])
        widths.append(w + 2 * PAD)
    W = sum(widths)
    n = len(rows) + (1 if total else 0)
    Ht = HH + n * RH
    o.g(f'<rect x="{f(x0)}" y="{f(y0)}" width="{f(W)}" height="{f(Ht)}" class="tbl"/>')
    o.g(f'<path d="M{f(x0)} {f(y0 + HH)}H{f(x0 + W)}" class="tln" stroke-width="0.35"/>')
    if total:
        o.g(f'<path d="M{f(x0)} {f(y0 + HH + len(rows) * RH)}H{f(x0 + W)}" class="tln" stroke-width="0.35"/>')
    for r in range(1, len(rows)):
        o.g(f'<path d="M{f(x0)} {f(y0 + HH + r * RH)}H{f(x0 + W)}" class="tfa" stroke-width="0.15"/>')
    x = x0
    for i, (name, align) in enumerate(cols):
        if i:
            o.g(f'<path d="M{f(x)} {f(y0)}V{f(y0 + Ht)}" class="tfa" stroke-width="0.15"/>')
        l1, l2 = header(name)
        cx = x + widths[i] / 2
        o.t(cx, y0 + 0.75 + 1.0 * H, html.escape(l1), H, "middle", bold=True)
        if l2:
            o.t(cx, y0 + 0.75 + 2.45 * H, html.escape(l2), H, "middle", bold=True)
        for j, r in enumerate(rows + ([total] if total else [])):
            c = r[i]
            if not c:
                continue
            yb = y0 + HH + j * RH + RH / 2 + 0.35 * H
            bold = total is not None and j == len(rows)
            if align == "num":
                o.t(x + widths[i] - PAD, yb, c, H, "end", bold=bold)
            else:
                o.t(x + PAD, yb, c, H, "start", bold=bold)
        x += widths[i]
    return W, Ht


COLS_CODE = [("Member", "txt"), ("Bar mark", "txt"), ("Type and size", "txt"), ("No. of members", "num"),
             ("No. in each", "num"), ("Total no.", "num"), ("Length", "num"), ("Shape code", "txt"),
             ("A", "num"), ("B", "num"), ("C", "num"), ("Mass", "num")]
CODE_NAMES = ["Member", "Bar mark", "Type and size", "No. of members", "No. in each", "Total no.", "Length",
              "Shape code", "A", "B", "C", "Mass"]       # BbsSchedule.Columns, in its order
assert [c for c, _ in COLS_CODE] == CODE_NAMES
SHORT_DROP = {"Member", "No. of members"}             # the same on every row of a sheet of one type


def cell(name, b, k, mm):
    mk = b["mark"]
    if name == "Member":
        return N("P1")
    if name == "Bar mark":
        return N(mk)
    if name == "Type and size":
        return "T" + S(f"bbs.{mk}.d", b["bar"])
    if name == "No. of members":
        return S(f"bbs.{mk}.piles", b["piles"])
    if name == "No. in each":
        return S(f"bbs.{mk}.each", b["perPile"])
    if name == "Total no.":
        return S(f"bbs.{mk}.total", b["total"])
    if name == "Length":
        return S(f"bbs.{mk}.len", b["length"])
    if name == "Shape code":
        return N(b["code"]) if b["code"] else ""
    if name in ("A", "B"):
        return S(f"bbs.{mk}.{name}", b[name]) if b[name] is not None else ""
    if name == "C":
        return S(f"bbs.{mk}.C", b["C"], 2) if b["C"] is not None else ""
    if name == "Mass":
        return S(f"{k}.{mk}.kg", b["kgTotal"] if mm is M_EXACT else mm["row"][mk], mm["d"])
    raise KeyError(name)


REC = dict(cols="code", place="top", tables="size", rounding="row")
MODE = {"row": M_ROW, "exact": M_EXACT, "kg": M_KG}


def style(**kw):
    out = dict(REC)
    out.update(kw)
    return out


def draw(o, st, k, y_top):
    """The schedule and its mass tables from y_top; returns (used width, bottom)."""
    mm = MODE[st["rounding"]]
    cols = [c for c in COLS_CODE if st["cols"] == "code" or c[0] not in SHORT_DROP]
    x0 = EDGE
    title = "BAR SCHEDULE" if st["cols"] == "code" else "BAR SCHEDULE " + EN_DASH + " "
    if st["cols"] == "code":
        o.t(x0, y_top + HT, title, HT, "start", bold=True)
    else:
        o.t(x0, y_top + HT, title + N("P1") + f' {DOT} ' + S("bbs.piles", TYPE["piles"]) + " PILES", HT, "start", bold=True)
    rows = [[cell(c, b, k, mm) for c, _ in cols] for b in BARS]
    total = None
    if st["tables"] == "none":
        total = ["Total"] + [""] * (len(cols) - 2) + [S(f"{k}.total", mm["total"], mm["d"])]
    w, h = table(o, x0, y_top + HT + 2.5, cols, rows, total)
    used = w
    y = y_top + HT + 2.5 + h + 1.6 * H
    o.t(x0, y, f'Lengths, A and B in mm; C of shape {N("77")} in turns; mass in kg. {RINGS_PENDING}', H, "start", "mut")
    y += GAP_T
    if st["tables"] in ("size", "both"):
        o.t(x0, y + HT, "MASS BY SIZE", HT, "start", bold=True)
        srows = [["T" + S(f"bbs.size.{s:g}", s), S(f"{k}.size.{s:g}", mm["size"][s], mm["d"])] for s in mm["sizes"]]
        stot = ["Total", S(f"{k}.total", mm["total"], mm["d"])]
        sw, sh = table(o, x0, y + HT + 2.5, [("Type and size", "txt"), ("Mass", "num")], srows, stot)
        bottom = y + HT + 2.5 + sh
        if st["tables"] == "both":
            x1 = x0 + sw + 2 * GAP_T
            o.t(x1, y + HT, "MASS BY TYPE", HT, "start", bold=True)
            trows = [[N("P1"), S("bbs.piles", TYPE["piles"]), S("bbs.perpile", rnd(TYPE["kgPerPile"], 1), 1),
                      S(f"{k}.total", mm["total"], mm["d"]), ""]]
            ttot = ["Total", "", "", S(f"{k}.total", mm["total"], mm["d"]), ""]
            tw, th = table(o, x1, y + HT + 2.5, [("Member", "txt"), ("No. of members", "num"), ("Mass per pile", "num"),
                                                 ("Mass", "num"), ("Not calculated", "txt")], trows, ttot)
            used = max(used, x1 - x0 + tw)
            bottom = max(bottom, y + HT + 2.5 + th)
        used = max(used, sw)
    else:
        bottom = y - GAP_T
    return used, bottom


def block(st, k, label, full=False):
    o = Out()
    o.g(f'<rect x="0" y="0" width="{BLOCK_W:g}" height="{BLOCK_H:g}" class="blk"/>')
    # Measure first, then place: at the top of the block, or with its foot on the block's foot.
    probe = Out()
    used_w, bottom = draw(probe, st, k, EDGE)
    height = bottom - EDGE
    y_top = EDGE if st["place"] == "top" else BLOCK_H - EDGE - height
    used_w, bottom = draw(o, st, k, y_top)
    used_w += 2 * EDGE
    over_w = max(0.0, used_w - BLOCK_W)
    free_h = BLOCK_H - 2 * EDGE - height
    parts = [svg for svg, _ in o.items]
    extra = ""
    if over_w:
        parts.insert(1, f'<rect x="{BLOCK_W:g}" y="0" width="{over_w:.2f}" height="{BLOCK_H:g}" class="over"/>')
        extra += f'<text x="{BLOCK_W - 2:g}" y="{BLOCK_H + 9:g}" text-anchor="end" font-size="6" class="warnt">+{S(f"{k}.overw", math.ceil(over_w), tag="tspan")} mm</text>'
    if full:
        vy, vh = -2, BLOCK_H + 4 + (12 if extra else 0)
    else:       # the drawn part only, the rest of the block cut away
        vy, vh = (y_top - 2, height + 4) if st["place"] == "top" else (y_top - 2, BLOCK_H - y_top + 4)
    vw = BLOCK_W + over_w + 4
    svg = (f'<svg viewBox="-2 {vy:.2f} {vw:.2f} {vh:.2f}" role="img" aria-label="{html.escape(label)}">' + "".join(parts) + extra + "</svg>")
    return svg, dict(w=used_w, h=height, over_w=over_w, slack=BLOCK_W - used_w, free=free_h, top=y_top)


QUESTIONS = [
    ("Q1", "الأعمدة في لوحة نوع واحد", [("A", style(), True), ("B", style(cols="short"), False)]),
    ("Q2", "أين يقف الجدول في كتلته", [("A", style(), True), ("B", style(place="bottom"), False)]),
    ("Q3", "جداول الأوزان", [("A", style(), True), ("B", style(tables="both"), False), ("C", style(tables="none"), False)]),
    ("Q4", "الإجماليات والتقريب", [("A", style(), True), ("B", style(rounding="exact"), False), ("C", style(rounding="kg"), False)]),
]
LETTER_AR = {"A": "أ", "B": "ب", "C": "ج"}


def sp(key, value, digits=0):
    return S(key, value, digits, "span")


def fit(k, info):
    if info["over_w"]:
        return f'<span class="no">لا يدخل الكتلة: يزيد {sp(f"{k}.overw", math.ceil(info["over_w"]))} مم عرضًا (الأحمر)</span>'
    return (f'<span class="yes">يدخل الكتلة</span>: يشغل {sp(f"{k}.usedw", math.ceil(info["w"]))} من {sp("s4.blk.w", BLOCK_W)} مم عرضًا، '
            f'و{sp(f"{k}.usedh", math.ceil(info["h"]))} من {sp("s4.blk.h", BLOCK_H)} مم ارتفاعًا')


def words(q, L, k, st, info):
    W = {
        ("Q1", "A"): (f'الأعمدة الاثنا عشر كما في جدول الـ BBS في المصنف وبترتيبه: Member وBar mark وType and size وNo. of members وNo. in each وTotal no. وLength وShape code وA وB وC وMass. '
                      f'عمودا Member ({N("P1", "span")}) وNo. of members ({sp("bbs.piles", TYPE["piles"])}) يتكرران في كل صف.',
                      "الجدول في اللوحة هو جدول المصنف مطبوعًا، فكل رقم في اللوحة يوجد في المصنف بنفس عموده؛ يُبنى مرة واحدة.",
                      "<cite>إجابتك الثالثة على صفحة الـ BBS: «الأعمدة المعتادة والوزن (مُوصى به)» (#310 issuecomment-7651189388)؛ BbsSchedule.Columns</cite>"),
        ("Q1", "B"): (f'عشرة أعمدة: بلا Member ولا No. of members، ويقول العنوان «{N("P1", "span")} {DOT} {sp("bbs.piles", TYPE["piles"])} PILES».',
                      "ضد: جدول اللوحة يخالف جدول المصنف، فيُبنى جدولان؛ ولوحة تجمع أكثر من نوع لاحقًا تحتاج Member من جديد.", None),
        ("Q2", "A"): (f'الجدول في أعلى كتلته، تحت القطاعات مباشرة، ويبقى تحته {sp(f"{k}.free", math.floor(info["free"]))} مم فارغة.',
                      "يُقرأ بعد القطاعات التي تحمل علاماته، من أعلى إلى أسفل.", "توصية هذه الجلسة"),
        ("Q2", "B"): (f'الجدول في أسفل كتلته، على مستوى قاع جدول العنوان، ويبقى فوقه {sp(f"{k}.free", math.floor(info["free"]))} مم فارغة.',
                      "ضد: فراغ كبير بين القطاعات والجدول الذي يشرح علاماتها.", None),
        ("Q3", "A"): (f'جدول الوزن حسب القطر وحده: T{sp("bbs.size.12", 12.0)} وT{sp("bbs.size.20", 20.0)} وT{sp("bbs.size.25", 25.0)}، '
                      f'وإجماليه {sp("s4.Q3A.total", M_ROW["total"], 1)} كجم هو وزن {N("P1", "span")} كله.',
                      "الحديد يُطلب ويُوَرَّد بالقطر؛ وجدول الوزن حسب النوع في لوحة نوع واحد صف واحد يكرر الإجمالي.",
                      "توصية هذه الجلسة؛ الجدول من BbsMasses.BySize كما هو"),
        ("Q3", "B"): (f'الجدولان كما في المصنف؛ جدول النوع صف واحد: {N("P1", "span")}، {sp("bbs.piles", TYPE["piles"])} خازوقًا، '
                      f'{sp("bbs.perpile", rnd(TYPE["kgPerPile"], 1), 1)} كجم للخازوق.',
                      f'ضد: يكرر الإجمالي؛ و{sp("bbs.piles", TYPE["piles"])} {TIMES} {sp("bbs.perpile", rnd(TYPE["kgPerPile"], 1), 1)} = '
                      f'{sp("s4.Q3B.perx", rnd(TYPE["piles"] * rnd(TYPE["kgPerPile"], 1), 1), 1)} لا تساوي {sp("s4.Q3B.total", M_ROW["total"], 1)} المطبوعة.', None),
        ("Q3", "C"): (f'بلا جداول أوزان: صف Total تحت عمود Mass، {sp("s4.Q3C.total", M_ROW["total"], 1)} كجم.',
                      "ضد: لا يُعرف وزن كل قطر إلا بجمعه من الصفوف.", None),
        ("Q4", "A"): (f'الوزن لأقرب {sp("s4.d1", 0.1, 1)} كجم، وكل إجمالي هو جمع الصفوف كما طُبعت: '
                      f'T{sp("bbs.size.12", 12.0)} {sp("s4.Q4A.size.12", M_ROW["size"][12.0], 1)}، T{sp("bbs.size.20", 20.0)} {sp("s4.Q4A.size.20", M_ROW["size"][20.0], 1)}، '
                      f'T{sp("bbs.size.25", 25.0)} {sp("s4.Q4A.size.25", M_ROW["size"][25.0], 1)}، والإجمالي {sp("s4.Q4A.total", M_ROW["total"], 1)} كجم.',
                      "من يراجع اللوحة يجمع العمود فيجد الإجمالي نفسه؛ والجداول الثلاثة متفقة. "
                      "يحتاج تغييرًا صغيرًا في BbsMasses.Of (يجمع الأوزان قبل التقريب اليوم)، يُرسل issue لجلسة كود RebarX إن اخترته.",
                      "توصية هذه الجلسة؛ الفرق مقيس من النموذج في الخيار ب"),
        ("Q4", "B"): (f'كما يجمع الكود اليوم، من الأوزان قبل التقريب: الإجمالي {sp("s4.Q4B.total", M_EXACT["total"], 1)} كجم.',
                      f'ضد: صفوف الجدول المطبوعة تجمع {sp("s4.Q4B.rows", rnd(M_EXACT["rows_add"], 1), 1)}، '
                      f'وجدول الأقطار المطبوع يجمع {sp("s4.Q4B.sizes", rnd(M_EXACT["sizes_add"], 1), 1)}: ثلاثة أرقام لوزن واحد.', None),
        ("Q4", "C"): (f'لأقرب كيلوجرام، والإجمالي جمع الصفوف: {sp("s4.Q4C.total", M_KG["total"])} كجم.',
                      f'ضد: يبعد {sp("s4.Q4C.diff", rnd(TYPE["kgTotal"], 0) - M_KG["total"])} كجم عن الوزن الصحيح مقرّبًا '
                      f'({sp("s4.Q4C.exact", rnd(TYPE["kgTotal"], 0))})، ويخالف تنسيق المصنف ({N("0.0", "span")}).', None),
    }
    what, why, src = W[(q, L)]
    out = f'<p>{what} {fit(k, info)}.</p>'
    if src is not None:
        out += f'<p class="pro"><b>السبب:</b> {why}</p><p class="spec">المصدر: {src}</p>'
    else:
        out += f'<p class="con">{why}</p>'
    return out


TITLE = {("Q1", "A"): "أعمدة المصنف الاثنا عشر", ("Q1", "B"): "عشرة، بلا Member وNo. of members",
         ("Q2", "A"): "أعلى الكتلة", ("Q2", "B"): "أسفل الكتلة",
         ("Q3", "A"): "الوزن حسب القطر", ("Q3", "B"): "حسب القطر وحسب النوع", ("Q3", "C"): "بلا جداول، صف إجمالي",
         ("Q4", "A"): "جمع الصفوف كما طُبعت", ("Q4", "B"): "كما يجمع الكود اليوم", ("Q4", "C"): "لأقرب كيلوجرام"}


def question_html(q, name, opts):
    cards, lines = [], []
    for L, st, rec in opts:
        k = f"s4.{q}{L}"
        svg, info = block(st, k, f"{q} option {L}", full=(q == "Q2"))
        tag = ' <span class="rec">(موصى به)</span>' if rec else ""
        cards.append(f'<div class="{"recd" if rec else ""}" id="{q}-{L}"><h4>{LETTER_AR[L]}. {html.escape(TITLE[(q, L)])}{tag}</h4>'
                     f'{words(q, L, k, st, info)}<div class="fig{" tall" if q == "Q2" else ""}">{svg}</div></div>')
        lines.append(f"{k}{' (rec)' if rec else ''}: used {info['w']:.0f} x {info['h']:.0f} mm, over {info['over_w']:.0f}, free below/above {info['free']:.0f}")
    return (f'<section class="band" id="{q}" style="padding-top:0"><div class="wrap"><h2>{N(q, "span")}: {html.escape(name)}</h2>'
            f'<div class="opt{" two" if q == "Q2" else ""}">{"".join(cards)}</div></div></section>'), lines


INTRO = (f'الجزء الثالث من لوحة {N("A1", "span")}: كتلة جدول الأسياخ {sp("s4.blk.w", BLOCK_W)} {TIMES} {sp("s4.blk.h", BLOCK_H)} مم، تحت القطاعات. '
         f'ما أجبته يبقى ولا يُسأل ثانية: النص {sp("h", H, 1)} مم والعنوان {sp("ht", HT, 1)} مم (<cite>#610 issuecomment-7771150293</cite>)، '
         f'وكل نص في الواجهة مثل <bdi class="en">{N("10T25-P1-01", "span")}</bdi> يُقرأ من ثلاثة أعمدة في الجدول: No. in each ({sp("bbs.P1-01.each", P101["perPile"])}) '
         f'وType and size (T{sp("bbs.P1-01.d", P101["bar"])}) وBar mark ({N("P1-01", "span")})، فلا عمود جديد للربط. '
         f'كل خيار مرسوم بمقاس الورق من النموذج ({N("P1", "span")}، {sp("bbs.piles", TYPE["piles"])} خازوقًا، {sp("bbs.nbars", len(BARS))} علامات)، '
         f'ويتغيّر فيه ما يسأل عنه السؤال فقط؛ والباقي هو الخيار الموصى به في كل سؤال آخر.')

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
