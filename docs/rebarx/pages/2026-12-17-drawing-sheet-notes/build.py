"""The drawing sheet's notes, part 5, for the owner (RebarX, study #610, step 6).

    python -I build.py [<repo> [index.html]]

Steps 2 to 5 settled the elevation, the sections, the bar schedule and the bar shapes: text 3.5 mm and titles 5 mm
(#610 issuecomment-7771150293), the schedule's 12 columns (-7799089586) and one sketch per shape code (-7799703376).
Those answers hold here and are not asked again. Two later answers set what the notes say:

    #669 «أ: BS 8666:2005 (مُوصى به)»: the reference is BS 8666:2005, its steel letter H (B500A, B500B or B500C);
    #670 (issuecomment-7800459860): cut lengths round up to a step set in Settings, 25 mm in a new project.

Neither is built yet: the schedule the core prints today still says T and rounds to 1 mm. This block is drawn as
the two answers set it (H, 25 mm), and the page says so. What is left for part 5 (step 1's `BLOCKS[4]`, 261 x 194 mm
in the right-hand column, under the bar shapes) is asked here:

    Q1 what the block holds: the notes the model's inputs give, with room for the user's own lines, or one of the two;
    Q2 how a lap is written: in bar diameters and in mm, in mm only, or in diameters only.

Every option is drawn at paper size by `block(style)` from tools/rebarx/pile_model.py (P1, the model's example-p1),
with one setting of the recommended style changed. The step-5 builder is imported, with steps 4 to 1 under it. Each
earlier step writes its own page to a scratch file, so its checks run and its page in the repository is not touched.
The option keys are prefixed `s6.`.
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
STEP5 = os.path.join(REPO, "docs", "rebarx", "pages", "2026-12-17-drawing-sheet-shapes")

_argv, _stdout = sys.argv, sys.stdout
with tempfile.TemporaryDirectory() as scratch:
    sys.argv = [os.path.join(STEP5, "build.py"), REPO, os.path.join(scratch, "rebarx-610-step5-index.html")]
    sys.stdout = open(os.devnull, "w", encoding="utf-8")          # the earlier steps' reports are not this page's
    _spec = importlib.util.spec_from_file_location("step5", os.path.join(STEP5, "build.py"))
    s5 = importlib.util.module_from_spec(_spec)
    sys.modules["step5"] = s5
    _spec.loader.exec_module(s5)
sys.stdout.close()
sys.argv, sys.stdout = _argv, _stdout
s4, s3, s2, s1 = s5.s4, s5.s3, s5.s2, s5.s1
S, N, f, Out, width = s2.S, s2.N, s2.f, s2.Out, s2.width
DOT, TIMES = s2.DOT, s2.TIMES

# ---- the model's inputs for P1 -------------------------------------------------------------------------------------

PREF, TYPE, SHAPES = s1.PREF, s5.TYPE, s5.SHAPES
P1_IN = next(t for t in s1.EXAMPLE["types"] if t["mark"] == "P1")
COVER = P1_IN["cover"]
STOCK = PREF["stockLength"]
END_TURNS = s2.END_TURNS
# One size per role in P1 (the model's bars, grouped by shape in step 5).
SIZE = {role: {b["bar"] for b in bars} for _, role, bars in SHAPES}
assert SIZE == {"longitudinal": {25.0}, "spiral": {12.0}, "ring": {20.0}}, SIZE
SIZE = {role: v.pop() for role, v in SIZE.items()}
PHI = {"longitudinal": PREF["lapLongitudinal"], "spiral": PREF["lapSpiral"], "ring": PREF["lapRing"]}
LAP = {role: PHI[role] * SIZE[role] for role in PHI}
assert (COVER, STOCK, END_TURNS) == (75.0, 12000.0, 1.5), (COVER, STOCK, END_TURNS)
assert LAP == {"longitudinal": 1500.0, "spiral": 720.0, "ring": 1200.0}, LAP
assert LAP["longitudinal"] == s2.LAP_LEN and LAP["ring"] == s5.RING_LAP     # as the elevation and the shapes drew them

# The answers this block is drawn with (inputs, not the model's: neither is built yet).
LETTER = "H"                  # #669, BS 8666:2005's letter for B500A/B/C; the core prints T today (BbsSchedule.Size)
STEP_MM = 25.0                # #670, the Settings value a new project starts with; the model rounds to 1 mm today
EDITION = "BS 8666:2005"      # #669

# ---- the block -----------------------------------------------------------------------------------------------------

_, _, BX, BY, BLOCK_W, BLOCK_H = s1.BLOCKS[4]           # part 5 of step 1's sheet: 261 x 194 mm
assert s1.BLOCKS[4][1] == "Notes" and (BLOCK_W, BLOCK_H) == (261.0, 194.0)
H, HT = s2.REC["h"], s2.REC["ht"]                     # step 2's Q1: 3.5 and 5 mm
EDGE = s5.EDGE                                        # 3 mm inside the block's edge (step 3's)
LINE = s5.LINE                                        # a line of text: 1.6 x 3.5 mm (step 4's note spacing)
NUM_W = 8.0                                           # mm kept for a note's number (the session's own)
USER_ROWS = 4                                         # ruled lines kept for the user's own notes (the session's own)

REC = dict(holds="both", lap="both")


def style(**kw):
    out = dict(REC)
    out.update(kw)
    return out


def bar(k, role):
    return LETTER + S(f"{k}.{role}.bar", SIZE[role])


def lap_text(st, k, role):
    phi = S(f"{k}.{role}.phi", PHI[role]) + "d"
    mm = S(f"{k}.{role}.lap", LAP[role])
    if st["lap"] == "phi":
        return f"{phi} ({bar(k, role)})"
    if st["lap"] == "mm":
        return f"{mm} ({bar(k, role)})"
    return f"{phi} = {mm} ({bar(k, role)})"


def model_notes(st, k):
    """The notes the model's inputs and the two answers give: each a list of lines, each line's markup."""
    return [
        ["ALL DIMENSIONS ARE IN mm AND LEVELS IN m. DO NOT SCALE."],
        ["THIS SCHEDULE COMPLIES WITH " + N(EDITION) + "."],
        [f"{LETTER}: STEEL GRADE " + N("B500A") + ", " + N("B500B") + " OR " + N("B500C") + " TO " + N("BS 4449") + "."],
        ["COVER TO THE SPIRAL: " + S(f"{k}.cover", COVER) + " mm."],
        ["LAPS: LONGITUDINAL " + lap_text(st, k, "longitudinal") + ", SPIRAL " + lap_text(st, k, "spiral") + ","
         , "RINGS " + lap_text(st, k, "ring") + "."],
        ["BARS ARE CUT FROM " + S(f"{k}.stock", STOCK) + " mm STOCK LENGTHS; LONGER RUNS ARE LAPPED AS ABOVE."],
        ["THE SPIRAL TAKES " + S(f"{k}.endturns", END_TURNS, 1) + " EXTRA TURNS AT ITS TOP AND AT ITS BOTTOM;",
         "A CHANGE OF PITCH IS NOT AN END."],
        ["RINGS ARE FIXED INSIDE THE LONGITUDINAL BARS."],
        ["CUT LENGTHS ARE ROUNDED UP TO A MULTIPLE OF " + S(f"{k}.step", STEP_MM) + " mm."],
    ]


def draw(o, st, k):
    """The block's title, its notes, and the user's lines; returns the bottom of what is drawn and the widest line."""
    y = EDGE + HT
    o.t(EDGE, y, "NOTES", HT, "start", bold=True)
    y += 2.5
    widest = 0.0
    n = 0
    if st["holds"] in ("both", "model"):
        for lines in model_notes(st, k):
            n += 1
            for j, line in enumerate(lines):
                y += LINE
                if j == 0:
                    o.t(EDGE, y, N(n) + ".", H, "start")
                o.t(EDGE + NUM_W, y, line, H, "start")
                widest = max(widest, NUM_W + width(line, H))
    if st["holds"] in ("both", "user"):
        y += LINE + (2.0 if n else 0.0)
        o.t(EDGE, y, "PROJECT NOTES", H, "start", bold=True)
        y += 1.5
        for _ in range(USER_ROWS):
            y += LINE
            o.g(f'<path d="M{f(EDGE + NUM_W)} {f(y)}H{f(BLOCK_W - EDGE)}" class="tbl" stroke-width="0.18" stroke-dasharray="1 1"/>')
        y += LINE
        o.t(EDGE + NUM_W, y, "Typed in RebarX Settings, one line per note; " + N("P1") + " has none.", H, "start", "mut")
    return y + 0.25 * H, n, widest


def block(st, k, label):
    o = Out()
    o.g(f'<rect x="0" y="0" width="{BLOCK_W:g}" height="{BLOCK_H:g}" class="blk"/>')
    bottom, n, widest = draw(o, st, k)
    used_h = bottom + EDGE
    over_h = max(0.0, used_h - BLOCK_H)
    assert EDGE + widest <= BLOCK_W - EDGE, (label, widest)      # every line fits the block's width
    parts = [svg for svg, _ in o.items]
    if over_h:
        parts.insert(1, f'<rect x="0" y="{BLOCK_H:g}" width="{BLOCK_W:g}" height="{over_h:.2f}" class="over"/>')
    vh = max(BLOCK_H, used_h) + 4
    svg = (f'<svg viewBox="-2 -2 {BLOCK_W + 4:.2f} {vh:.2f}" role="img" aria-label="{html.escape(label)}">'
           + "".join(parts) + "</svg>")
    return svg, dict(h=used_h, over_h=over_h, free=BLOCK_H - used_h, n=n, widest=widest)


QUESTIONS = [
    ("Q1", "ماذا تحمل كتلة الملاحظات", [("A", style(), True), ("B", style(holds="model"), False), ("C", style(holds="user"), False)]),
    ("Q2", "كيف يُكتب طول الوصلة", [("A", style(), True), ("B", style(lap="mm"), False), ("C", style(lap="phi"), False)]),
]
LETTER_AR = {"A": "أ", "B": "ب", "C": "ج"}


def sp(key, value, digits=0):
    return S(key, value, digits, "span")


def fit(k, info):
    if info["over_h"]:
        return f'<span class="no">لا يدخل الكتلة: يزيد {sp(f"{k}.overh", math.ceil(info["over_h"]))} مم ارتفاعًا (الأحمر)</span>'
    return (f'<span class="yes">يدخل الكتلة</span>: يشغل {sp(f"{k}.usedh", math.ceil(info["h"]))} '
            f'من {sp("s6.blk.h", BLOCK_H)} مم ارتفاعًا، ويبقى {sp(f"{k}.free", math.floor(info["free"]))} مم فارغة')


def words(q, L, k, st, info):
    n_model = len(model_notes(st, k))
    W = {
        ("Q1", "A"): (f'{sp(f"{k}.nnotes", n_model)} ملاحظات يكتبها RebarX من مدخلات المشروع والنوع: الغطاء {sp(f"{k}.w.cover", COVER)} مم، '
                      f'والوصلات، وطول السيخ التجاري {sp(f"{k}.w.stock", STOCK)} مم، ولفات الحلزون الزائدة {sp(f"{k}.w.turns", END_TURNS, 1)}، '
                      f'وخطوة التقريب {sp(f"{k}.w.step", STEP_MM)} مم، وسطر المطابقة لـ {N(EDITION, "span")}؛ '
                      f'وتحتها «PROJECT NOTES»: {sp(f"{k}.rows", USER_ROWS)} أسطر يكتبها المستخدم في الإعدادات، مثل رتبة الخرسانة التي لا يحملها النموذج.',
                      "كل رقم في الملاحظات هو رقم الحساب نفسه، فإذا تغيّر الغطاء أو الوصلة في الإعدادات تغيّرت الملاحظة معه؛ "
                      "وما لا يعرفه النموذج (الخرسانة، التنفيذ، مرجع اللوحات) يكتبه المهندس ولا يضيع.",
                      f'توصية هذه الجلسة؛ سطر المطابقة يطلبه {N("BS 8666:2000", "span")} البند {N("5.4", "span")} '
                      f'(نسختك؛ دليل {N("2005", "span")} لا يعيد نص البند)، بالإصدار الذي اخترته في {N("#669", "span")}؛ '
                      f'الحرف {N("H", "span")} ورتبته من {N("BS 8666:2005", "span")} ({N("#669", "span")})؛ خطوة {sp(f"{k}.w.step2", STEP_MM)} مم من إجابتك في {N("#670", "span")}'),
        ("Q1", "B"): (f'ملاحظات النموذج الـ{sp(f"{k}.nnotes", n_model)} وحدها، بلا أسطر للمستخدم.',
                      "ضد: رتبة الخرسانة وأي ملاحظة للمشروع لا مكان لها على اللوحة، فتُضاف يدويًا خارج RebarX بعد كل إصدار.", None),
        ("Q1", "C"): (f'أسطر المستخدم وحدها ({sp(f"{k}.rows", USER_ROWS)} أسطر)، ولا يكتب RebarX شيئًا.',
                      f'ضد: الغطاء {sp(f"{k}.c.cover", COVER)} مم والوصلات تُكتب يدويًا مرة ثانية، فإذا غُيّرت في الإعدادات بقيت الملاحظة على القيمة القديمة.', None),
        ("Q2", "A"): (f'بأقطار السيخ وبالمليمتر معًا: {lap_text(st, k + ".w", "longitudinal").replace("tspan", "span")}، وهكذا للحلزون والحلقات.',
                      f'القاعدة (عدد الأقطار) هي ما يُدخل في الإعدادات ويراجعه المهندس، والمليمتر هو ما تقيسه الورشة؛ والكتلة فيها متسع ({sp(f"{k}.free2", math.floor(info["free"]))} مم فارغة).',
                      "توصية هذه الجلسة؛ لا مصدر يحسمها"),
        ("Q2", "B"): (f'بالمليمتر وحده: {lap_text(st, k + ".w", "longitudinal").replace("tspan", "span")}.',
                      "ضد: لا تظهر القاعدة، فلا يعرف المراجع أن الوصلة ستون قطرًا إلا بالقسمة.", None),
        ("Q2", "C"): (f'بأقطار السيخ وحدها: {lap_text(st, k + ".w", "longitudinal").replace("tspan", "span")}.',
                      "ضد: الورشة تضرب بنفسها في قطر كل سيخ، وكل ضرب فرصة خطأ.", None),
    }
    what, why, src = W[(q, L)]
    out = f'<p>{what} {fit(k, info)}.</p>'
    if src is not None:
        out += f'<p class="pro"><b>السبب:</b> {why}</p><p class="spec">المصدر: <cite>{src}</cite></p>'
    else:
        out += f'<p class="con">{why}</p>'
    return out


TITLE = {("Q1", "A"): "ملاحظات النموذج، وأسطر للمستخدم", ("Q1", "B"): "ملاحظات النموذج وحدها", ("Q1", "C"): "أسطر المستخدم وحدها",
         ("Q2", "A"): "بالأقطار وبالمليمتر", ("Q2", "B"): "بالمليمتر وحده", ("Q2", "C"): "بالأقطار وحدها"}


def question_html(q, name, opts):
    cards, lines = [], []
    for L, st, rec in opts:
        k = f"s6.{q}{L}"
        svg, info = block(st, k, f"{q} option {L}")
        tag = ' <span class="rec">(موصى به)</span>' if rec else ""
        cards.append(f'<div class="{"recd" if rec else ""}" id="{q}-{L}"><h4>{LETTER_AR[L]}. {html.escape(TITLE[(q, L)])}{tag}</h4>'
                     f'{words(q, L, k, st, info)}<div class="fig">{svg}</div></div>')
        lines.append(f"{k}{' (rec)' if rec else ''}: {info['n']} model notes, widest line {info['widest']:.1f} mm, "
                     f"used height {info['h']:.1f} of {BLOCK_H:g}, over {info['over_h']:.1f}, free {info['free']:.1f}")
    return (f'<section class="band" id="{q}" style="padding-top:0"><div class="wrap"><h2>{N(q, "span")}: {html.escape(name)}</h2>'
            f'<div class="opt">{"".join(cards)}</div></div></section>'), lines


INTRO = (f'الجزء الخامس من لوحة {N("A1", "span")}: كتلة الملاحظات {sp("s6.blk.w", BLOCK_W)} {TIMES} {sp("s6.blk.h", BLOCK_H)} مم، '
         f'في العمود الأيمن تحت أشكال الأسياخ. ما أجبته يبقى ولا يُسأل ثانية: النص {sp("h", H, 1)} مم والعنوان {sp("ht", HT, 1)} مم '
         f'(<cite>#610 issuecomment-7771150293</cite>). الكتلة مرسومة كما حدّدتها إجابتان لم تُبنيا بعد: المرجع {N(EDITION, "span")} '
         f'وحرف الحديد {N(LETTER, "span")} (<cite>#669</cite>)، والتقريب إلى {sp("s6.step", STEP_MM)} مم (<cite>#670 issuecomment-7800459860</cite>)؛ '
         f'أما الجدول الذي يطبعه RebarX اليوم فما زال بالحرف {N("T", "span")} وبالتقريب إلى المليمتر حتى تُبنيا. '
         f'كل خيار مرسوم بمقاس الورق من النموذج ({N("P1", "span")})، ويتغيّر فيه ما يسأل عنه السؤال فقط؛ والباقي هو الخيار الموصى به في السؤال الآخر.')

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
