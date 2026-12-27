"""The drawing sheet's title block, part 7, for the owner (RebarX, study #610, step 8).

    python -I build.py [<repo> [index.html]]

Steps 2 to 7 settled the elevation, the sections, the bar schedule, the bar shapes, the notes and the pile key: text
3.5 mm and titles 5 mm (#610 issuecomment-7771150293), and the rest on #610. Those answers hold here and are not asked
again. What is left for part 7 (step 1's `BLOCKS[6]`, "Title block", 261 x 80 mm at the foot of the right-hand column)
is asked here:

    Q1 what the block holds: the fields ISO 7200 names, RebarX filling what the model knows; step 1's six fields; or
       the firm's own title block, inserted from a file;
    Q2 how each sheet's drawing number is made: a prefix from Settings with the type and the sheet, or one number per
       type typed in the pile types table, the sheets told apart by "SHEET n OF m".

Settled by sources, not asked:
    - the date is written as ISO 8601 (YYYY-MM-DD), as ISO 7200:2004 asks of its date fields;
    - the scale field says AS SHOWN: the sheet has three scales (elevation NTS, sections 1:20, key plan 1:100), and
      ISO 5455:1979 puts the other scales beside their views, which steps 2, 3 and 7 already do.

Every option is drawn at paper size from tools/rebarx/pile_model.py: P1, the model's example-p1 (24 piles). The
sheet count comes from step 7: plan and table together overflow the key block (#610 issuecomment-7809349185: «يمكن
الاخراج على عدة صفحات»), so P1's output is two sheets. The step-7 builder is imported, with steps 6 to 1 under it;
each earlier step writes its page to a scratch file only. The option keys are prefixed `s8.`.

Values a user types in Settings (the firm, the project, the client, the names, the status, the prefix) are this page's
inputs, written as plain words; every number is put through the model's values and checked.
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
STEP7 = os.path.join(REPO, "docs", "rebarx", "pages", "2026-12-17-drawing-sheet-pile-key")

_argv, _stdout = sys.argv, sys.stdout
with tempfile.TemporaryDirectory() as scratch:
    sys.argv = [os.path.join(STEP7, "build.py"), REPO, os.path.join(scratch, "rebarx-610-step7-index.html")]
    sys.stdout = open(os.devnull, "w", encoding="utf-8")          # the earlier steps' reports are not this page's
    _spec = importlib.util.spec_from_file_location("step7", os.path.join(STEP7, "build.py"))
    s7 = importlib.util.module_from_spec(_spec)
    sys.modules["step7"] = s7
    _spec.loader.exec_module(s7)
sys.stdout.close()
sys.argv, sys.stdout = _argv, _stdout
s6, s5, s4, s3, s2, s1 = s7.s6, s7.s5, s7.s4, s7.s3, s7.s2, s7.s1
S, N, f, Out, width = s2.S, s2.N, s2.f, s2.Out, s2.width
DOT, TIMES = s2.DOT, s2.TIMES
PHI = chr(0x00D8)

# ---- the model's values ---------------------------------------------------------------------------------------------

TYPE = s7.TYPE
N_PILES = len(s7.PILES)
D = s7.DIAM[TYPE]
CAGE = s1.P1["cage"]
SEC_SCALE = s3.REC["scale"]                       # step 3: sections 1:20
KEY_SCALE = s7.ALL["Q1"]["A"]["scale"]            # step 7: the key plan at 1:100
KEY_OVER = s7.C_INFO["over_h"]                    # step 7: plan and table overflow the key block
SHEETS = 1 + (1 if KEY_OVER > 0 else 0)           # step 7's Q3: what does not fit continues on a further sheet
assert (N_PILES, D, CAGE, SEC_SCALE, KEY_SCALE, SHEETS) == (24, 1200.0, 18000.0, 20.0, 100, 2), \
    (N_PILES, D, CAGE, SEC_SCALE, KEY_SCALE, SHEETS)

# ---- the block -----------------------------------------------------------------------------------------------------

_, _, BX, BY, BLOCK_W, BLOCK_H = s1.BLOCKS[6]           # part 7 of step 1's sheet: 261 x 80 mm
assert s1.BLOCKS[6][1] == "Title block" and (BLOCK_W, BLOCK_H) == (261.0, 80.0)
H, HT = s2.REC["h"], s2.REC["ht"]                     # step 2's Q1: 3.5 and 5 mm
HL = 2.5                                              # a field's label: the next size down in ISO 3098-0's series
assert HL in s2.ISO_SERIES and s2.ISO_SERIES.index(HL) == s2.ISO_SERIES.index(H) - 1
PAD = 1.5                                             # mm inside a cell (step 4's)
assert PAD == s4.PAD

# The inputs: what a user types in RebarX Settings, written as the example's words. The date is the day the sheet is
# written; this page uses the day it was drawn.
TYPED = dict(owner="COMPANY NAME", project="PROJECT NAME", client="CLIENT NAME", drawn="NAME", checked="NAME",
             approved="NAME", status="FOR CONSTRUCTION", prefix="PRJ-RX", rev="0", desc="FIRST ISSUE",
             number="S-301")
DATE = "2026-12-18"                                   # ISO 8601, as ISO 7200 asks

REC = dict(holds="iso", number="prefix")


def style(**kw):
    out = dict(REC)
    out.update(kw)
    return out


def Z(key, value):
    """A sheet's two-digit serial, put through the model's values like S."""
    s2.V.put(key, value)
    return f'<tspan data-key="{key}">{int(s2.V.get(key)):02d}</tspan>'


def drawing_no(st, k, sheet):
    if st["number"] == "prefix":
        return N(TYPED["prefix"]) + "-" + N(TYPE) + "-" + Z(f"{k}.no{sheet}", sheet)
    return N(TYPED["number"])


def sheet_of(k, sheet):
    return S(f"{k}.sh{sheet}", sheet) + " OF " + S(f"{k}.shn{sheet}", SHEETS)


class Cells:
    """A grid of cells, each with its label at the top and its value at the foot; tracks the widest value per cell."""

    def __init__(self, o):
        self.o, self.fits = o, []

    def cell(self, x, y, w, h, label, value, cls, hv=H, bold=False, centre=False):
        o = self.o
        o.g(f'<rect x="{f(x)}" y="{f(y)}" width="{f(w)}" height="{f(h)}" class="cellb"/>')
        if label:
            o.t(x + PAD, y + PAD + 0.8 * HL, label, HL, "start")
        if value is None:
            return
        base = y + (h + 0.8 * hv + PAD + 0.8 * HL) / 2 if centre else y + h - PAD - 0.25 * hv
        o.t(x + PAD, base, value, hv, "start", cls, bold=bold)
        self.fits.append((label or "", width(value, hv), w - 2 * PAD))


def block_iso(o, st, k, sheet=1):
    """Option A: the fields ISO 7200 names, in seven rows that fill the 80 mm."""
    c = Cells(o)
    W = BLOCK_W
    LW = 90.0                                          # the firm's cell (the session's own)
    q = W / 4                                          # four equal cells a row
    c.cell(0, 0, LW, 22, "LEGAL OWNER", N(TYPED["owner"]), "mut", HT, True, centre=True)
    c.cell(LW, 0, W - LW, 12, "PROJECT", N(TYPED["project"]), "mut")
    c.cell(LW, 12, W - LW, 10, "CLIENT", N(TYPED["client"]), "mut")
    o.g(f'<rect x="0" y="22" width="{W:g}" height="16" class="cellb"/>')
    o.t(PAD, 22 + PAD + 0.8 * HL, "TITLE", HL, "start")
    t1 = "SHOP DRAWING: PILE TYPE " + N(TYPE) + " REINFORCEMENT"
    t2 = (S(f"{k}.n", N_PILES) + " PILES " + PHI + S(f"{k}.d", D) + " " + DOT + " CAGE " + S(f"{k}.cage", CAGE)
          + " " + DOT + " BAR SCHEDULE TO " + N("BS 8666:2005"))
    o.t(PAD, 22 + 9.3, t1, HT, "start", "auto", bold=True)
    o.t(PAD, 22 + 14.6, t2, H, "start", "auto")
    c.fits += [("TITLE 1", width(t1, HT), W - 2 * PAD), ("TITLE 2", width(t2, H), W - 2 * PAD)]
    rw = [20.0, 40.0, 140.0, W - 200.0]               # a revision row: REV, DATE, DESCRIPTION, BY
    x = 0.0
    for (label, value), w in zip([("REV", N(TYPED["rev"])), ("REV. DATE", N(DATE)),
                                  ("REVISION", N(TYPED["desc"])), ("BY", N(TYPED["drawn"]))], rw):
        c.cell(x, 38, w, 10, label, value, "mut")
        x += w
    for i, (label, value, cls) in enumerate([("DRAWN", N(TYPED["drawn"]), "mut"), ("CHECKED", N(TYPED["checked"]), "mut"),
                                             ("APPROVED", N(TYPED["approved"]), "mut"), ("DATE OF ISSUE", N(DATE), "auto")]):
        c.cell(i * q, 48, q, 10, label, value, cls)
    for i, (label, value, cls) in enumerate([("SCALE", "AS SHOWN", "auto"), ("PAPER", N("A1"), "auto"),
                                             ("SHEET", sheet_of(k, sheet), "auto"), ("STATUS", N(TYPED["status"]), "mut")]):
        c.cell(i * q, 58, q, 10, label, value, cls)
    c.cell(0, 68, 3 * q, 12, "DRAWING NO.", drawing_no(st, k, sheet), "auto", HT, True)
    c.cell(3 * q, 68, q, 12, "REV", N(TYPED["rev"]), "mut", HT, True)
    return c.fits, 80.0


def block_six(o, st, k):
    """Option B: step 1's six fields, three a row."""
    c = Cells(o)
    cw, rh = BLOCK_W / 3, BLOCK_H / 2
    fields = [("PROJECT", N(TYPED["project"]), "mut"), ("DRAWING", "PILE TYPE " + N(TYPE), "auto"),
              ("SCALE", "AS SHOWN", "auto"), ("PAPER", N("A1"), "auto"), ("DATE", N(DATE), "auto"),
              ("NO.", drawing_no(st, k, 1), "auto")]
    for i, (label, value, cls) in enumerate(fields):
        c.cell((i % 3) * cw, (i // 3) * rh, cw, rh, label, value, cls, HT, i == 5, centre=True)
    return c.fits, BLOCK_H


def block_own(o, st, k):
    """Option C: the room left for the firm's own block, inserted from a file chosen in Settings."""
    o.g(f'<rect x="4" y="4" width="{BLOCK_W - 8:g}" height="{BLOCK_H - 8:g}" class="own"/>')
    lines = [("THE FIRM'S OWN TITLE BLOCK", HT, True, ""),
             ("INSERTED FROM THE DXF FILE CHOSEN IN REBARX SETTINGS", H, False, "mut"),
             ("REBARX FILLS ITS ATTRIBUTES WHEN NAMED:", H, False, "mut"),
             ("DWG_NO " + DOT + " TITLE " + DOT + " SCALE " + DOT + " SHEET " + DOT + " DATE", H, False, "auto")]
    y = 22.0
    fits = []
    for text, h, b, cls in lines:
        o.t(BLOCK_W / 2, y, text, h, "middle", cls, bold=b)
        fits.append((text[:12], width(text, h), BLOCK_W - 16))
        y += 2.0 * h + 2.0
    return fits, BLOCK_H


def block(st, k, label):
    o = Out()
    o.g(f'<rect x="0" y="0" width="{BLOCK_W:g}" height="{BLOCK_H:g}" class="blk"/>')
    fits, used = {"iso": block_iso, "six": block_six, "own": block_own}[st["holds"]](o, st, k)
    bad = [(n, round(w, 1), round(room, 1)) for n, w, room in fits if w > room + 1e-9]
    assert not bad, (label, bad)
    svg = (f'<svg viewBox="-2 -2 {BLOCK_W + 4:.2f} {BLOCK_H + 4:.2f}" role="img" aria-label="{html.escape(label)}">'
           + "".join(x for x, _ in o.items) + "</svg>")
    return svg, dict(h=used, fields=len(fits), tight=min(room - w for _, w, room in fits))


def number_strip(st, k, label):
    """Q2: the foot of the block on each of P1's sheets, one under the other."""
    o = Out()
    c = Cells(o)
    q = BLOCK_W / 4
    nos = []
    for s in range(1, SHEETS + 1):
        y = (s - 1) * 16.0
        o.t(0, y + 2.6, "SHEET " + S(f"{k}.lbl{s}", s), HL, "start", "mut")
        no = drawing_no(st, k, s)
        nos.append(s2.plain(no))
        c.cell(0, y + 4, 2 * q, 12, "DRAWING NO.", no, "auto", HT, True)
        c.cell(2 * q, y + 4, q, 12, "SHEET", sheet_of(k + f".s{s}", s), "auto")
        c.cell(3 * q, y + 4, q, 12, "REV", N(TYPED["rev"]), "mut", HT, True)
    assert all(w <= room for _, w, room in c.fits), (label, c.fits)
    h = SHEETS * 16.0
    svg = (f'<svg viewBox="-2 -2 {BLOCK_W + 4:.2f} {h + 4:.2f}" role="img" aria-label="{html.escape(label)}">'
           + "".join(x for x, _ in o.items) + "</svg>")
    return svg, dict(nos=nos, unique=len(set(nos)) == len(nos))


QUESTIONS = [
    ("Q1", "ما الخانات التي يحملها جدول العنوان", [("A", style(), True), ("B", style(holds="six"), False),
                                                   ("C", style(holds="own"), False)]),
    ("Q2", "كيف يُكتب رقم كل لوحة", [("A", style(), True), ("B", style(number="typed"), False)]),
]
LETTER_AR = {"A": "أ", "B": "ب", "C": "ج"}


def sp(key, value, digits=0):
    return S(key, value, digits, "span")


def words(q, L, k, st, info):
    W = {
        ("Q1", "A"): lambda: (
            f'خانات {N("ISO 7200", "span")} في سبعة صفوف تملأ الـ{sp(f"{k}.w.h", BLOCK_H)} مم: المالك (الشركة)، والمشروع، والعميل، '
            f'والعنوان من النموذج ({N("P1", "span")}، {sp(f"{k}.w.n", N_PILES)} خازوقًا، {PHI}{sp(f"{k}.w.d", D)}، القفص {sp(f"{k}.w.cage", CAGE)} مم)، '
            f'وسطر آخر مراجعة، ورسم وراجع واعتمد، وتاريخ الإصدار، والمقياس، والورق، ورقم اللوحة {sp(f"{k}.w.s1", 1)} من {sp(f"{k}.w.sn", SHEETS)}، '
            f'والحالة، ورقم الرسم والمراجعة. {sp(f"{k}.w.f", info["fields"])} قيمة؛ ما يعرفه النموذج يكتبه RebarX (بالأزرق)، '
            f'وما لا يعرفه يُكتب مرة في Settings (بالرمادي).',
            f'هذه الخانات التي يسمّيها {N("ISO 7200", "span")} لجدول العنوان، ومنها ما تحتاجه لوحة ورشة: من رسمها ومن اعتمدها، '
            f'ورقم اللوحة من عددها (لوحتان لـ{N("P1", "span")} بإجابتك في الخطوة السابعة)، ورقم المراجعة.',
            f'{N("ISO 7200:2004", "span")} (خانات جدول العنوان)؛ التاريخ بصيغة {N("ISO 8601", "span")}؛ ترتيب الخانات توصية هذه الجلسة',
            'ضد: الكتلة ممتلئة ولا فراغ فيها؛ وسطر المراجعات يحمل آخر مراجعة وحدها.'),
        ("Q1", "B"): lambda: (
            f'الخانات الست التي وضعتها الخطوة الأولى: المشروع، والرسم، والمقياس، والورق، والتاريخ، والرقم، في صفّين من ثلاث.',
            None, None,
            f'ضد: تنقصه خانات يسمّيها {N("ISO 7200", "span")}: المالك، ومن رسم ومن اعتمد، ورقم اللوحة من عددها '
            f'(وإخراج {N("P1", "span")} لوحتان)، والمراجعة.'),
        ("Q1", "C"): lambda: (
            f'جدول العنوان الخاص بالشركة، من ملف {N("DXF", "span")} يُختار في Settings ويوضع في الـ{sp(f"{k}.w.w", BLOCK_W)} {TIMES} '
            f'{sp(f"{k}.w.h", BLOCK_H)} مم؛ ويملأ RebarX من خاناته ما سُمّي بأسماء يعرفها (رقم الرسم، والعنوان، والمقياس، واللوحة، والتاريخ).',
            None, None,
            'ضد: يحتاج قراءة ملف وربط أسماء خاناته، وكثير من جداول الشركات لا يدخل هذه الكتلة (بعضها شريط بطول اللوحة)؛ '
            'وما لم تُسمَّ خانته بالاسم المتفق عليه يبقى فارغًا.'),
        ("Q2", "A"): lambda: (
            f'بادئة تُكتب مرة في Settings ({N(TYPED["prefix"], "span")})، ثم النوع، ثم رقم اللوحة: '
            f'{" و".join(N(n, "span") for n in info["nos"])}. كل لوحة برقم لا يتكرر، ولا يكتب المستخدم شيئًا لكل نوع.',
            'رقم الرسم في جدول العنوان يعرّف الوثيقة؛ فإذا صار للنوع لوحتان أخذت كلٌّ رقمها من غير عمل جديد، '
            'وبادئة حرة تتسع لنظام ترقيم الشركة.',
            f'توصية هذه الجلسة؛ خانة رقم التعريف في {N("ISO 7200", "span")}',
            'ضد: إن كان للمشروع سجلّ أرقام غير هذا الترتيب (بادئة، نوع، لوحة) فلا يطابقه.'),
        ("Q2", "B"): lambda: (
            f'رقم واحد لكل نوع يكتبه المستخدم في جدول أنواع الخوازيق (عمود جديد، مثلًا {N(TYPED["number"], "span")})، '
            f'وتُفرَّق لوحتاه بخانة «اللوحة {sp(f"{k}.w.s1", 1)} من {sp(f"{k}.w.sn", SHEETS)}».',
            None, None,
            'ضد: عمود يُكتب لكل نوع، ورقم الرسم نفسه على لوحتين؛ يناسب مشروعًا أرقامه مقرّرة مسبقًا.'),
    }
    what, why, src, con = W[(q, L)]()
    out = f'<p>{what}</p>'
    if why is not None:
        out += f'<p class="pro"><b>السبب:</b> {why}</p>'
    if con:
        out += f'<p class="con">{con}</p>'
    if src is not None:
        out += f'<p class="spec">المصدر: <cite>{src}</cite></p>'
    return out


TITLE = {("Q1", "A"): "خانات " + N("ISO 7200", "span") + "، وما يعرفه النموذج يكتبه RebarX", ("Q1", "B"): "الخانات الست من الخطوة الأولى",
         ("Q1", "C"): "جدول الشركة من ملف",
         ("Q2", "A"): "بادئة من Settings، ثم النوع، ثم اللوحة", ("Q2", "B"): "رقم لكل نوع يكتبه المستخدم"}


def question_html(q, name, opts):
    cards, lines, infos = [], [], {}
    for L, st, rec in opts:
        k = f"s8.{q}{L}"
        if q == "Q1":
            svg, info = block(st, k, f"{q} option {L}")
        else:
            svg, info = number_strip(st, k, f"{q} option {L}")
        infos[L] = info
        tag = ' <span class="rec">(موصى به)</span>' if rec else ""
        cards.append(f'<div class="{"recd" if rec else ""}" id="{q}-{L}"><h4>{LETTER_AR[L]}. {TITLE[(q, L)]}{tag}</h4>'
                     f'{words(q, L, k, st, info)}<div class="fig">{svg}</div></div>')
        lines.append(f"{k}{' (rec)' if rec else ''}: {info}")
    return (f'<section class="band" id="{q}" style="padding-top:0"><div class="wrap"><h2>{N(q, "span")}: {html.escape(name)}</h2>'
            f'<div class="opt">{"".join(cards)}</div></div></section>'), lines, infos


INTRO = (f'الجزء السابع والأخير من لوحة {N("A1", "span")}: جدول العنوان {sp("s8.blk.w", BLOCK_W)} {TIMES} {sp("s8.blk.h", BLOCK_H)} مم، '
         f'أسفل العمود الأيمن تحت مفتاح الخوازيق. ما أجبته يبقى ولا يُسأل ثانية: النص {sp("s8.h", H, 1)} مم والعنوان {sp("s8.ht", HT, 1)} مم '
         f'(<cite>#610 issuecomment-7771150293</cite>)، وأسماء الخانات بالحجم الأصغر التالي في سلسلة {N("ISO 3098", "span")}: {sp("s8.hl", HL, 1)} مم. '
         f'إخراج {N("P1", "span")} لوحتان: المسقط والجدول معًا يزيدان على كتلة المفتاح {sp("s8.over", math.ceil(KEY_OVER))} مم، '
         f'وما لا يدخل كتلته يكمل في لوحة أخرى (إجابتك في الخطوة السابعة). '
         f'ليسا سؤالين: التاريخ بصيغة {N("ISO 8601", "span")} ({N(DATE, "span")}) كما يطلب {N("ISO 7200", "span")}؛ '
         f'وخانة المقياس «AS SHOWN» لأن في اللوحة ثلاثة مقاييس (الواجهة NTS، والقطاعات {N("1:", "span")}{sp("s8.sec", SEC_SCALE)}، '
         f'والمفتاح {N("1:", "span")}{sp("s8.key", KEY_SCALE)})، و{N("ISO 5455", "span")} يضع كل مقياس آخر بجانب منظره، وهذا ما رسمته الخطوات السابقة. '
         f'القيم بالرمادي أمثلة لما يُكتب في Settings، ولا رقم فيها من النموذج.')

page = open(os.path.join(HERE, "template.html"), encoding="utf-8").read()
blocks, report, ALL = [], [], {}
for q, name, opts in QUESTIONS:
    b, ls, infos = question_html(q, name, opts)
    blocks.append(b)
    report += ls
    ALL[q] = infos
# What the questions rest on, asserted: every option's values fit their cells; A carries more fields than B; the
# prefix numbers every sheet apart, the typed number repeats.
assert ALL["Q1"]["A"]["fields"] > ALL["Q1"]["B"]["fields"]
assert ALL["Q2"]["A"]["unique"] and not ALL["Q2"]["B"]["unique"]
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
