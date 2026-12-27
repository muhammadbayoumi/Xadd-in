"""Cut lengths rounded up to 25 mm or to 1 mm, for the owner (RebarX, finding #670).

    python -I build.py [<repo> [index.html]]

BS 8666:2000, clause 7.1, asks for each bar's total length on the schedule to be rounded up to a multiple of 25 mm;
RebarX rounds up to a whole mm (pile_model.py, `ceil_mm`). This page draws P1's bar schedule (the model's example-p1)
once per option, in the 12 columns of step 4 (#610), with the mass rounded to 0.1 kg and every total the sum of the
printed rows (#610 issuecomment-7799142632, Q4), and marks each cell whose printed text differs from today's.

Option A is the model run again with `ceil_mm` patched in memory to round up to 25 mm; pile_model.py is not changed.
Every other number follows from the model as it stands: the counts, A, B, and C = L / per-turn. The step-4 builder is
imported, with steps 3, 2 and 1 under it, for `S`, `N`, `check`, `Out` and the example's case; each earlier step writes
its own page to a scratch file. The option keys are prefixed `rd.`.
"""
import copy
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
m = s1.m
S, N, f, Out, width = s2.S, s2.N, s2.f, s2.Out, s2.width
DOT, TIMES, MINUS = s2.DOT, s2.TIMES, chr(0x2212)
H, HT, PAD, RH, HH, EDGE, GAP_T = s4.H, s4.HT, s4.PAD, s4.RH, s4.HH, s4.EDGE, s4.GAP_T
rnd = s4.rnd

# ---- the two options from the model --------------------------------------------------------------------------------

STEP = 25                                              # BS 8666:2000, 7.1: a multiple of 25 mm


def run(step):
    """The model's schedule for the example, its lengths rounded up to `step` mm; step 1 is the model as it stands."""
    keep = m.ceil_mm
    if step != 1:
        m.ceil_mm = lambda x: int(math.ceil((x - m.TOL) / step)) * step
    try:
        r = m.schedule(copy.deepcopy(s1.C))
    finally:
        m.ceil_mm = keep
    return r


R_B, R_A = run(1), run(STEP)
assert m.ceil_mm(1248.3) == 1249                       # the model's own function is back
T_B = next(t for t in R_B["types"] if t["type"] == "P1")
T_A = next(t for t in R_A["types"] if t["type"] == "P1")
BB, BA = T_B["bars"], T_A["bars"]
# Option B is today's schedule, as step 4 drew it.
assert [(b["mark"], b["length"], b["kgTotal"]) for b in BB] == [(b["mark"], b["length"], b["kgTotal"]) for b in s4.BARS]
assert [i["rule"] for i in R_A["issues"]] == [i["rule"] for i in R_B["issues"]]      # no warning comes or goes
# Only the lengths move: the marks, counts, sizes, A and B are the same; C is L over the same per-turn length.
for a, b in zip(BA, BB):
    assert (a["mark"], a["role"], a["code"], a["bar"], a["perPile"], a["total"], a["A"], a["B"]) == \
           (b["mark"], b["role"], b["code"], b["bar"], b["perPile"], b["total"], b["A"], b["B"]), (a, b)
    assert a["length"] % STEP == 0 and 0 <= a["length"] - b["length"] < STEP
    if a["C"] is not None:
        assert abs(a["length"] / a["C"] - b["length"] / b["C"]) < 1e-9
    for k in ("A", "B"):                               # Figure 2's footnote: A to E in multiples of 5 mm; P1 already is
        assert a[k] is None or a[k] % 5 == 0
LEN_CHANGED = [(b["mark"], b["length"], a["length"]) for a, b in zip(BA, BB) if a["length"] != b["length"]]
assert LEN_CHANGED == [("P1-05", 1249, 1250), ("P1-07", 4219, 4225), ("P1-08", 4204, 4225)], LEN_CHANGED


def masses(bars):
    """Step 4's answer (Q4, A): each row to 0.1 kg; each size and the total, the sum of the rows as printed."""
    row = {b["mark"]: rnd(b["kgTotal"], 1) for b in bars}
    sizes = sorted({b["bar"] for b in bars})
    size = {s: sum(row[b["mark"]] for b in bars if b["bar"] == s) for s in sizes}
    return dict(row=row, size=size, sizes=sizes, total=sum(row.values()))


M_B, M_A = masses(BB), masses(BA)
assert rnd(M_B["total"], 1) == 41039.5 == rnd(s4.M_ROW["total"], 1)
DIFF = {s: M_A["size"][s] - M_B["size"][s] for s in M_B["sizes"]}
DIFF_T = M_A["total"] - M_B["total"]
assert abs(sum(DIFF.values()) - DIFF_T) < 1e-9
assert DIFF[25.0] == 0 and DIFF_T > 0
SHARE = 100.0 * DIFF_T / M_B["total"]

# ---- the schedule, one per option ----------------------------------------------------------------------------------

COLS = s4.COLS_CODE


def text(name, b, mm):
    """A cell's printed text, to compare the options cell by cell."""
    v = {"Member": "P1", "Bar mark": b["mark"], "Type and size": f'T{b["bar"]:.0f}', "No. of members": str(b["piles"]),
         "No. in each": str(b["perPile"]), "Total no.": str(b["total"]), "Length": str(b["length"]),
         "Shape code": b["code"] or "", "A": "" if b["A"] is None else f'{b["A"]:.0f}',
         "B": "" if b["B"] is None else f'{b["B"]:.0f}', "C": "" if b["C"] is None else f'{b["C"]:.2f}',
         "Mass": f'{mm["row"][b["mark"]]:.1f}'}
    return v[name]


def cell(name, b, k, mm):
    mk = b["mark"]
    if name == "Member":
        return N("P1")
    if name == "Bar mark":
        return N(mk)
    if name == "Type and size":
        return "T" + S(f"{k}.{mk}.d", b["bar"])
    if name == "No. of members":
        return S(f"{k}.{mk}.piles", b["piles"])
    if name == "No. in each":
        return S(f"{k}.{mk}.each", b["perPile"])
    if name == "Total no.":
        return S(f"{k}.{mk}.total", b["total"])
    if name == "Length":
        return S(f"{k}.{mk}.len", b["length"])
    if name == "Shape code":
        return N(b["code"]) if b["code"] else ""
    if name in ("A", "B"):
        return S(f"{k}.{mk}.{name}", b[name]) if b[name] is not None else ""
    if name == "C":
        return S(f"{k}.{mk}.C", b["C"], 2) if b["C"] is not None else ""
    if name == "Mass":
        return S(f"{k}.{mk}.kg", mm["row"][mk], 1)
    raise KeyError(name)


CHANGED = {(b["mark"], c) for a, b in zip(BA, BB) for c, _ in COLS if text(c, a, M_A) != text(c, b, M_B)}
MARKS_CHANGED = sorted({mk for mk, _ in CHANGED})
assert MARKS_CHANGED == ["P1-05", "P1-07", "P1-08"], MARKS_CHANGED
assert {c for _, c in CHANGED} == {"Length", "Mass"}, CHANGED       # C moves in its third place only


def table(o, x0, y0, cols, rows, total=None, marked=()):
    """Step 4's `table` (its build.py:115-151), with a tint behind each marked cell (row index, column index)."""
    widths = []
    for i, (name, _) in enumerate(cols):
        cells = [r[i] for r in rows] + ([total[i]] if total else [])
        w = max([width(line, H) * 1.08 for line in s4.header(name)] + [width(c, H) for c in cells if c])
        widths.append(w + 2 * PAD)
    W = sum(widths)
    n = len(rows) + (1 if total else 0)
    Ht = HH + n * RH
    o.g(f'<rect x="{f(x0)}" y="{f(y0)}" width="{f(W)}" height="{f(Ht)}" class="tbl"/>')
    for j, i in marked:
        cx = x0 + sum(widths[:i])
        o.g(f'<rect x="{f(cx)}" y="{f(y0 + HH + j * RH)}" width="{f(widths[i])}" height="{f(RH)}" class="chg"/>')
    o.g(f'<path d="M{f(x0)} {f(y0 + HH)}H{f(x0 + W)}" class="tln" stroke-width="0.35"/>')
    if total:
        o.g(f'<path d="M{f(x0)} {f(y0 + HH + len(rows) * RH)}H{f(x0 + W)}" class="tln" stroke-width="0.35"/>')
    for r in range(1, len(rows)):
        o.g(f'<path d="M{f(x0)} {f(y0 + HH + r * RH)}H{f(x0 + W)}" class="tfa" stroke-width="0.15"/>')
    x = x0
    for i, (name, align) in enumerate(cols):
        if i:
            o.g(f'<path d="M{f(x)} {f(y0)}V{f(y0 + Ht)}" class="tfa" stroke-width="0.15"/>')
        l1, l2 = s4.header(name)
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


def drawing(bars, mm, k, mark, label):
    """The schedule and its mass-by-size table, as step 4's recommended style draws them (its `draw`)."""
    o = Out()
    x0 = EDGE
    o.t(x0, EDGE + HT, "BAR SCHEDULE", HT, "start", bold=True)
    rows = [[cell(c, b, k, mm) for c, _ in COLS] for b in bars]
    marked = [(j, i) for j, b in enumerate(bars) for i, (c, _) in enumerate(COLS) if mark and (b["mark"], c) in CHANGED]
    w, h = table(o, x0, EDGE + HT + 2.5, COLS, rows, marked=marked)
    y = EDGE + HT + 2.5 + h + 1.6 * H
    o.t(x0, y, f'Lengths, A and B in mm; C of shape {N("77")} in turns; mass in kg. {s4.RINGS_PENDING}', H, "start", "mut")
    y += GAP_T
    o.t(x0, y + HT, "MASS BY SIZE", HT, "start", bold=True)
    sd = [s for s in mm["sizes"] if mark and DIFF[s]]
    srows = [["T" + S(f"bbs.size.{s:g}", s), S(f"{k}.size.{s:g}", mm["size"][s], 1)] for s in mm["sizes"]]
    smark = [(j, 1) for j, s in enumerate(mm["sizes"]) if s in sd] + ([(len(srows), 1)] if mark else [])
    sw, sh = table(o, x0, y + HT + 2.5, [("Type and size", "txt"), ("Mass", "num")], srows,
                   ["Total", S(f"{k}.total", mm["total"], 1)], marked=smark)
    bottom = y + HT + 2.5 + sh + EDGE
    vw = max(w, sw) + 2 * EDGE
    svg = (f'<svg viewBox="-1 -1 {vw + 2:.2f} {bottom + 2:.2f}" role="img" aria-label="{html.escape(label)}">'
           + "".join(s for s, _ in o.items) + "</svg>")
    return svg, vw


# ---- the page ------------------------------------------------------------------------------------------------------

def sp(key, value, digits=0):
    return S(key, value, digits, "span")


def signed(key, value, digits=1):
    s = sp(key, value, digits)
    return ("+" if value > 0 else "") + s


def diff_table(k):
    """Per size: today, with 25 mm, and the difference, each from the printed rows."""
    head = (f'<tr><th>القطر</th><th>اليوم، {sp("rd.today", 1)} مم (كجم)</th><th>{sp("rd.step", STEP)} مم (كجم)</th>'
            '<th>الفرق (كجم)</th></tr>')
    rows = "".join(
        f'<tr><td><bdi class="en">T{sp(f"bbs.size.{s:g}", s)}</bdi></td><td class="num">{sp(f"rd.B.size.{s:g}", M_B["size"][s], 1)}</td>'
        f'<td class="num">{sp(f"rd.A.size.{s:g}", M_A["size"][s], 1)}</td>'
        f'<td class="num{" c" if DIFF[s] else ""}">{signed(f"{k}.diff.{s:g}", DIFF[s])}</td></tr>' for s in M_B["sizes"])
    rows += (f'<tr><th>الإجمالي</th><td class="num"><b>{sp("rd.B.total", M_B["total"], 1)}</b></td>'
             f'<td class="num"><b>{sp("rd.A.total", M_A["total"], 1)}</b></td><td class="num c"><b>{signed(f"{k}.diff.total", DIFF_T)}</b></td></tr>')
    return f'<table class="t">{head}{rows}</table>'


def len_list():
    return "، ".join(f'{N(mk, "span")} من {sp(f"rd.B.{mk}.len", lb)} إلى {sp(f"rd.A.{mk}.len", la)}'
                     for mk, lb, la in LEN_CHANGED)


SVG_A, W_A = drawing(BA, M_A, "rd.A", True, "Option A: P1's bar schedule, lengths rounded up as BS 8666 asks")
SVG_B, W_B = drawing(BB, M_B, "rd.B", False, "Option B: P1's bar schedule as today")

C05 = next(b for b in BA if b["mark"] == "P1-05")
C05B = next(b for b in BB if b["mark"] == "P1-05")
OPT_A = (
    f'<div class="recd" id="A"><h4>أ. لأعلى إلى مضاعف {sp("rd.step", STEP)} مم <span class="rec">(موصى به)</span></h4>'
    f'<p>تتغيّر {sp("rd.A.nchanged", len(MARKS_CHANGED))} علامات من {sp("rd.nbars", len(BB))}، في طولها ووزنها فقط، والطول بالمليمتر: {len_list()}. '
    f'الأعداد والأقطار وA وB لا تتغيّر؛ وC للحلزون هو الطول على طول اللفة من النموذج، فيتغيّر في الخانة الثالثة ويُطبع كما هو '
    f'({N("P1-05", "span")}: {sp("rd.B.P1-05.C3", C05B["C"], 3)} ثم {sp("rd.A.P1-05.C3", C05["C"], 3)}، ويُطبع {sp("rd.A.P1-05.C", C05["C"], 2)}). '
    f'يزيد الوزن {signed("rd.A.diff.total.s", DIFF_T)} كجم، من {sp("rd.B.total", M_B["total"], 1)} إلى {sp("rd.A.total", M_A["total"], 1)} '
    f'({sp("rd.A.share", SHARE, 2)}٪).</p>'
    f'<p class="pro"><b>السبب:</b> هذا ما يطلبه المعيار، وهو ما يُقَص به في الورشة؛ والزيادة أقل من {sp("rd.step", STEP)} مم في كل سيخ. '
    f'يحتاج تغيير <code>ceil_mm</code> في النموذج ومتجهات الاختبار والكود معًا، تُرسل issue لجلسة كود RebarX.</p>'
    f'<p class="spec">المصدر: <cite>{N("BS 8666:2000", "span")}، البند {N("7.1", "span")}: «shall be rounded up to a multiple of {sp("rd.step", STEP)} mm»؛ '
    f'وحواشي الشكل {N("2", "span")}: A إلى E مضاعفات {sp("rd.fig2", 5)} مم (وA وB في {N("P1", "span")} كذلك اليوم).</cite></p>'
    f'{diff_table("rd.A")}<div class="fig">{SVG_A}</div></div>')
OPT_B = (
    f'<div id="B"><h4>ب. كما اليوم: لأعلى إلى {sp("rd.today", 1)} مم</h4>'
    f'<p>لا تتغيّر أي علامة؛ الإجمالي {sp("rd.B.total", M_B["total"], 1)} كجم، جمع الصفوف كما طُبعت.</p>'
    f'<p class="con">ضد: الجدول يخالف البند {N("7.1", "span")}، فتعيد الورشة تقريب {sp("rd.A.nchanged", len(MARKS_CHANGED))} علامات بيدها، '
    f'ويختلف وزن الجدول عن وزن ما يُقَص.</p>'
    f'<div class="fig">{SVG_B}</div></div>')

QUESTION = (f'<section class="band" id="Q" style="padding-top:0"><div class="wrap"><h2>تقريب طول القص</h2>'
            f'<div class="opt">{OPT_A}{OPT_B}</div></div></section>')

SOURCES = (
    '<section class="band"><div class="wrap"><h2>المصادر</h2>'
    f'<p class="src"><b>{N("BS 8666:2000", "span")}، البند {N("7.1", "span")}:</b> الطول الكلي لكل سيخ في الجدول يُقرَّب لأعلى إلى مضاعف {sp("rd.step", STEP)} مم؛ '
    f'وحواشي الشكل {N("2", "span")} تقول إن A إلى E تُعطى مضاعفات {sp("rd.fig2", 5)} مم. هذا من نسختك لطبعة {N("2000", "span")}.</p>'
    f'<p class="src"><b>دليل CADS لأشكال {N("BS 8666:2005", "span")}:</b> لا ينقل البند {N("7.1", "span")}، فمصدر الـ {sp("rd.step", STEP)} مم في هذه الصفحة هو طبعة {N("2000", "span")} وحدها.</p>'
    f'<p class="src"><b>المرجع في الإعدادات:</b> اخترت {N("BS 8666:2005", "span")} مرجعًا أول (<cite>{N("#669", "span")}</cite>)، فتصير الحلقة شكل {N("75", "span")} ويصير حرف الحديد H. '
    'لم يُبنَ هذا بعد، فالجدول هنا يبقى بحرف T والحلقة بلا كود، كما اليوم.</p>'
    '</div></section>')

H1 = f'RebarX: تقريب طول قص كل سيخ، لأعلى إلى {sp("rd.today", 1)} مم كما اليوم أم إلى {sp("rd.step", STEP)} مم'
LEAD = (f'سؤال واحد من الملاحظة {N("#670", "span")}: هل يُقرَّب طول قص كل سيخ لأعلى إلى مضاعف {sp("rd.step", STEP)} مم كما يطلب '
        f'{N("BS 8666:2000", "span")} في البند {N("7.1", "span")}، أم يبقى التقريب لأعلى إلى {sp("rd.today", 1)} مم كما اليوم؟ '
        'كل رقم في الصفحة من النموذج (<code>tools/rebarx/pile_model.py</code>)، ولا يُكتب يدويًا إلا المدخلات.')

INTRO = (f'جدول الأسياخ لنوع {N("P1", "span")} من النموذج ({sp("rd.piles", T_B["piles"])} خازوقًا، {sp("rd.nbars", len(BB))} علامات)، '
         f'بأعمدته الاثني عشر كما في الخطوة الرابعة (<cite>#610</cite>)، مرة لكل خيار. الوزن لأقرب {sp("rd.d1", 0.1, 1)} كجم، '
         f'وكل إجمالي جمع الصفوف كما طُبعت (<cite>إجابتك على Q4، #610 issuecomment-7799142632</cite>). '
         f'الخيار أ هو النموذج نفسه بعد تقريب الأطوال لأعلى إلى {sp("rd.step", STEP)} مم، وكل رقم فيه يتبع من ذلك.')

page = open(os.path.join(HERE, "template.html"), encoding="utf-8").read()
FILL = {"h1": H1, "lead": LEAD, "intro": INTRO, "sources": SOURCES, "questions": QUESTION,
        "LAYOUT_CHECK": open(os.path.join(s2.STEP1, "overlap.js"), encoding="utf-8").read()}
for key, v in FILL.items():
    page = page.replace("{{" + key + "}}", v)
assert "{{" not in page
found = s2.check(page)
open(OUT, "w", encoding="utf-8", newline="\n").write(page)
print("written", OUT, len(page), "bytes;", len(found), "numbers checked")
print(f"A (rec): {len(MARKS_CHANGED)} marks change {MARKS_CHANGED}; total {M_A['total']:.1f} kg, "
      + ", ".join(f"T{s:g} {DIFF[s]:+.1f}" for s in M_B["sizes"]) + f", total {DIFF_T:+.1f} kg ({SHARE:.2f}%); width {W_A:.0f} mm")
print(f"B: as today, total {M_B['total']:.1f} kg; width {W_B:.0f} mm")
