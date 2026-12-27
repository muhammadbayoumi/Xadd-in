"""The drawing's sheets, part by part, and the pile cap in the elevation (RebarX, #660, study #610 step 10).

    python -I build.py [<repo> [index.html]]

Step 9 asked how big each block of the one A1 sheet is. The owner answered by sheets (#660 issuecomment-7834246682):

    «الصفحة الاولى هيكون فيها coordinates
     اللوحة الثانية هيكون فيها elevation و sections وelevation لازم يبان فيه pilecap
     الصفحة الثالثة هيكون فيها bbs لو ملوش مكان فى الصفحة 2»

What that answer leaves open is asked here:

    Q1 where the bar shapes and the notes go: on sheet 2 with the elevation, the sections and the BBS, the shapes
       moving with the BBS when it goes to sheet 3; or the notes on sheet 1 under the coordinates;
    Q2 what the elevation shows of the pile cap: the cap with the cage's bars projecting into it; or the cap's
       outline and levels only, the bars stopping at the cut-off as the model has them.

Settled by sources, not asked:
    - sheet 1's plan takes the largest scale of ISO 5455's series that fits, as step 7 settled for the key;
    - the title block stands at the bottom right of every sheet (ISO 5457, ISO 7200), with SHEET n OF m and the
      drawing number of step 8;
    - the elevation keeps step 1's 220 mm column; the cap takes its height from the cage's room.

The model holds no pile cap. The cap's thickness, how far the pile's head enters it, and the projection of the bars in
bar diameters are this page's inputs, typed as a user would type them; every other number comes from
tools/rebarx/pile_model.py (P1, example-p1-whole-mm) through the earlier steps' builders. The step-9 builder is
imported, with steps 8 to 1 under it; each writes its page to a scratch file only. The option keys are prefixed `s10.`.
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
STEP9 = os.path.join(REPO, "docs", "rebarx", "pages", "2026-12-18-drawing-sheet-block-sizes")

_argv, _stdout = sys.argv, sys.stdout
with tempfile.TemporaryDirectory() as scratch:
    sys.argv = [os.path.join(STEP9, "build.py"), REPO, os.path.join(scratch, "rebarx-610-step9-index.html")]
    sys.stdout = open(os.devnull, "w", encoding="utf-8")
    _spec = importlib.util.spec_from_file_location("step9", os.path.join(STEP9, "build.py"))
    s9 = importlib.util.module_from_spec(_spec)
    sys.modules["step9"] = s9
    _spec.loader.exec_module(s9)
sys.stdout.close()
sys.argv, sys.stdout = _argv, _stdout
s8, s7, s6, s5, s4, s3, s2, s1 = s9.s8, s9.s7, s9.s6, s9.s5, s9.s4, s9.s3, s9.s2, s9.s1
S, N, f, Out, width = s2.S, s2.N, s2.f, s2.Out, s2.width
M = s1.m
up, Sheet, title = s9.up, s9.Sheet, s9.title
BORDER, IN_H, TITLE_H, EDGE = s9.BORDER, s9.IN_H, s9.TITLE_H, s9.EDGE
X_ELEV, X_MID, X_RIGHT = s9.X_ELEV, s9.X_MID, s9.X_RIGHT
ELEV_W, MID_W, RIGHT_W = s9.ELEV_W, s9.MID_W, s9.RIGHT_W
H, HT = s9.H, s9.HT
MINUS = s1.MINUS
TYPE = s7.TYPE

# ---- the model's values ---------------------------------------------------------------------------------------------

G = s1.P1                                         # P1's geometry, as the model returns it
D = G["D"]
CAGE = G["cage"]
CUT_OFF = s1.CUT_OFF                              # -2.5 m
COVER = s1.EXAMPLE["types"][0]["cover"]
TOP_LONG = min(G["zones"]["longitudinal"], key=lambda z: z["from"])
TOP_SP = min(G["zones"]["spiral"], key=lambda z: z["from"])
N_TOP, D_BAR = TOP_LONG["count"], TOP_LONG["bar"]
D_SP, PITCH = TOP_SP["bar"], TOP_SP["pitch"]
N_PILES = len(s7.PILES)
assert (D, CAGE, CUT_OFF, COVER, N_TOP, D_BAR, D_SP, PITCH, N_PILES) == (1200.0, 18000.0, -2.5, 75.0, 20, 25.0, 12.0, 100.0, 24)

# ---- the inputs: what a user would type for the cap (the model holds none) ------------------------------------------

CAP_T = 1500.0          # the cap's thickness, mm
EMBED = 75.0            # how far the pile's head stands above the cap's soffit, mm
ANCH = 40.0             # the bars' projection into the cap, in bar diameters (the session's own example, as laps are typed)
CAP_COVER = 75.0        # cover to the bars' ends under the cap's top, mm (the session's own example)
PROJ = ANCH * D_BAR                                     # 1000 mm
SOFFIT = CUT_OFF - EMBED / 1000.0                       # -2.575
CAP_TOP = SOFFIT + CAP_T / 1000.0                       # -1.075
ABOVE = CAP_T - EMBED                                   # 1425 mm of cap above the cut-off
assert PROJ <= ABOVE - CAP_COVER, (PROJ, ABOVE)
KG_M = M.kg_per_m(D_BAR)
KG_PILE = N_TOP * PROJ / 1000.0 * KG_M                 # the projection's steel, per pile
KG_TYPE = KG_PILE * N_PILES
# The elevation draws the cage NTS in step 1's 524 mm room; the cap's 1425 mm above the cut-off, drawn at the same
# vertical scale, takes its height from that room.
ROOM = s1.ROOM_A
ROOM_CAP = ROOM / (1.0 + ABOVE / CAGE)
CAP_BAND = ROOM - ROOM_CAP

# ---- the sheets -----------------------------------------------------------------------------------------------------

P = s9.P1                                         # every part of P1, drawn by its own step (step 9 measured them)
HS = {n: up(v[2]) for n, v in P.items() if n != "Elevation"}
RIGHT_ROOM = IN_H - TITLE_H


def coordinates_sheet(k, of, notes):
    """Sheet 1: the plan of the type's piles at the largest scale that fits, the piles table, and the title block.
    `notes`: the notes stand under the table (Q1 B)."""
    sh = Sheet(f"{k}.1", 1, of)
    plan_w = ELEV_W + MID_W
    saved = s7.BLOCK_W
    s7.BLOCK_W = plan_w
    try:
        svg, pinfo = s7.block(dict(s7.REC, holds="plan"), f"{k}.1.plan", "Pile key: plan", bh=IN_H)
    finally:
        s7.BLOCK_W = saved
    sh.put("Pile key: plan", X_ELEV, BORDER, plan_w, IN_H, svg)
    tsvg, tinfo = s9.table_part(f"{k}.1", s7.PILES, RIGHT_ROOM - (HS["Notes"] if notes else 0.0))
    th = up(tinfo["h"])
    sh.put("Pile key: table", X_RIGHT, BORDER, RIGHT_W, th, tsvg)
    y = BORDER + th
    if notes:
        sh.put("Notes", X_RIGHT, y, RIGHT_W, HS["Notes"], P["Notes"][0])
        y += HS["Notes"]
    sh.gap("right", X_RIGHT, y, RIGHT_W, BORDER + RIGHT_ROOM - y)
    sh.put("Title block", X_RIGHT, BORDER + RIGHT_ROOM, RIGHT_W, TITLE_H, title(f"{k}.1.ttl", 1, of))
    return sh, dict(scale=pinfo["scale"], table_h=th, right_free=BORDER + RIGHT_ROOM - y)


def cage_sheet(k, of, notes):
    """Sheet 2: the elevation, the sections and the BBS; the shapes with the BBS; the notes when `notes`."""
    sh = Sheet(f"{k}.2", 2, of)
    sh.put("Elevation", X_ELEV, BORDER, ELEV_W, IN_H, P["Elevation"][0])
    y = BORDER
    for n in ("Sections", "Bar schedule"):
        sh.put(n, X_MID, y, MID_W, HS[n], P[n][0], P[n][3] or 0.0)
        y += HS[n]
    mid_free = BORDER + IN_H - y
    sh.gap("mid", X_MID, y, MID_W, mid_free)
    y = BORDER
    for n in ("Bar shapes",) + (("Notes",) if notes else ()):
        sh.put(n, X_RIGHT, y, RIGHT_W, HS[n], P[n][0])
        y += HS[n]
    right_free = BORDER + RIGHT_ROOM - y
    sh.gap("right", X_RIGHT, y, RIGHT_W, right_free)
    sh.put("Title block", X_RIGHT, BORDER + RIGHT_ROOM, RIGHT_W, TITLE_H, title(f"{k}.2.ttl", 2, of))
    return sh, dict(mid_free=mid_free, right_free=right_free)


def option(k, notes_on_2):
    of = 2                                  # P1's BBS fits sheet 2 (asserted below), so there is no sheet 3
    s1_, i1 = coordinates_sheet(k, of, notes=not notes_on_2)
    s2_, i2 = cage_sheet(k, of, notes=notes_on_2)
    return [s1_, s2_], dict(sheets=of, **{f"c_{a}": b for a, b in i1.items()}, **{f"e_{a}": b for a, b in i2.items()})


assert HS["Sections"] + HS["Bar schedule"] <= IN_H                  # the BBS has room on sheet 2: no sheet 3 for P1
BBS_ROOM = IN_H - HS["Sections"] - HS["Bar schedule"]
Q1 = {"A": option("s10.Q1A", True), "B": option("s10.Q1B", False)}

# ---- the pile cap at the pile's head, 1:20 -------------------------------------------------------------------------

SC = 20.0
BELOW = 2000.0                                    # mm of pile drawn under the cut-off
CAP_HALF = 1.5 * D                                # mm of cap drawn each side of the pile's axis: the cap goes on


def cap_detail(k, project, label):
    o = Out()
    cx, top = 150.0, 18.0
    yv = lambda lv_mm: top + (CAP_TOP * 1000.0 - lv_mm) / SC          # a level, mm, to paper y
    y_cap, y_soffit, y_cut = yv(CAP_TOP * 1000), yv(SOFFIT * 1000), yv(CUT_OFF * 1000)
    y_bot = y_cut + BELOW / SC
    xw = lambda mm: cx + mm / SC
    # the cap, cut off at its sides by break lines: it goes on past the drawing
    o.g(f'<rect x="{f(xw(-CAP_HALF))}" y="{f(y_cap)}" width="{f(2 * CAP_HALF / SC)}" height="{f(y_soffit - y_cap)}" class="conc"/>')
    for side in (-1, 1):
        x = xw(side * CAP_HALF)
        o.g(f'<path d="M{f(x)} {f(y_cap - 3)}v{f((y_soffit - y_cap) / 2 - 2)}l{f(-2 * side)} 2l{f(4 * side)} 2l{f(-2 * side)} 2'
            f'V{f(y_soffit + 3)}" class="brk" fill="none"/>')
    # the pile, from its head (the cut-off, inside the cap) down
    o.g(f'<rect x="{f(xw(-D / 2))}" y="{f(y_cut)}" width="{f(D / SC)}" height="{f(y_bot - y_cut)}" class="conc"/>')
    o.g(f'<path d="M{f(xw(-D / 2) - 4)} {f(y_bot)}h{f(D / SC / 2 - 2)}l2 -3l2 6l2 -3h{f(D / SC / 2 - 2)}" class="brk" fill="none"/>')
    # the cage: the top zone's bars seen in elevation (a bar and the one behind it share a line), and the spiral
    r = D / 2 - COVER - D_SP - D_BAR / 2
    xs = sorted({round(r * math.sin(2 * math.pi * i / N_TOP), 3) for i in range(N_TOP)})
    y_end = yv((CUT_OFF * 1000) + (PROJ if project else 0.0))
    for x in xs:
        o.g(f'<line x1="{f(xw(x))}" y1="{f(y_end)}" x2="{f(xw(x))}" y2="{f(y_bot - 1)}" class="bar" stroke-width="{f(D_BAR / SC)}"/>')
    rs = r + D_BAR / 2 + D_SP / 2
    yy = y_cut + COVER / SC
    while yy < y_bot - 2:
        o.g(f'<line x1="{f(xw(-rs))}" y1="{f(yy)}" x2="{f(xw(rs))}" y2="{f(yy + PITCH / SC / 2)}" class="sp" stroke-width="{f(D_SP / SC)}"/>')
        yy += PITCH / SC
    # the levels, on the right
    lx = xw(CAP_HALF) + 6
    for key, lv, name in (("top", CAP_TOP, "CAP TOP"), ("cut", CUT_OFF, "CUT-OFF"), ("sof", SOFFIT, "SOFFIT")):
        y = yv(lv * 1000)
        o.g(f'<path d="M{f(xw(CAP_HALF) + 1)} {f(y)}H{f(lx + 2)}" class="lvl"/>'
            f'<path d="M{f(lx)} {f(y)}l-1.6 -2.4h3.2z" class="bard"/>')
    for key, lv, name, dy in (("top", CAP_TOP, "CAP TOP", 0.0), ("cut", CUT_OFF, "CUT-OFF", -2.2), ("sof", SOFFIT, "SOFFIT", 4.6)):
        y = yv(lv * 1000) + dy
        o.t(lx + 4, y + 1.2, name + " " + S(f"{k}.lv.{key}", lv, 3), H, "start")
    # the dimensions, on the left
    dx = xw(-CAP_HALF) - 8
    o.g(f'<path d="M{f(dx)} {f(y_cap)}V{f(y_soffit)}M{f(dx - 1.5)} {f(y_cap + 1.5)}l3 -3M{f(dx - 1.5)} {f(y_soffit + 1.5)}l3 -3" class="dim"/>')
    o.t(dx - 2, (y_cap + y_soffit) / 2, S(f"{k}.capt", CAP_T), H, "middle", "dimt", rot=True)
    if project:
        px = xw(-r) - 10
        o.g(f'<path d="M{f(px)} {f(y_end)}V{f(y_cut)}M{f(px - 1.5)} {f(y_end + 1.5)}l3 -3M{f(px - 1.5)} {f(y_cut + 1.5)}l3 -3" class="dim"/>')
        o.t(px - 2, (y_end + y_cut) / 2, S(f"{k}.proj", PROJ), H, "middle", "dimt", rot=True)
    # the names
    o.t(xw(0), y_cap + 6.5, "PILE CAP", H, "middle", bold=True)
    o.t(xw(D / 2) + 3, (y_cut + y_bot) / 2, S(f"{k}.n", N_TOP) + "T" + S(f"{k}.d", D_BAR), H, "start")
    vw, vh = lx + 4 + width("CUT-OFF " + MINUS + "2.500", H) + 4, y_bot + 10
    o.t(2, vh - 3, "DETAIL AT THE PILE HEAD " + N("1:") + S(f"{k}.sc", SC), H, "start", "mut")
    svg = (f'<svg viewBox="0 0 {f(vw)} {f(vh)}" role="img" aria-label="{html.escape(label)}">'
           + "".join(x for x, _ in o.items) + "</svg>")
    return svg


# ---- the page -------------------------------------------------------------------------------------------------------

LETTER_AR = {"A": "أ", "B": "ب"}


def sh_no(n):
    """A sheet's number in the words: the sheets are counted, as step 8's SHEET n OF m."""
    return S(f"s10.sheet.{n}", n, 0, "span")


def sp(key, value, digits=0):
    return S(key, value, digits, "span")


def words(q, L, k, info):
    W = {
        ("Q1", "A"): lambda: (
            f'<b>اللوحة {sh_no(1)}</b>: المسقط بمقياس {N("1:", "span")}{sp(f"{k}.sc", info["c_scale"])} (أكبر مقياس يتسع) وجدول الإحداثيات وجدول العنوان. '
            f'<b>اللوحة {sh_no(2)}</b>: الواجهة، والقطاعات ({sp(f"{k}.sec", HS["Sections"])} مم) وتحتها الـBBS ({sp(f"{k}.sch", HS["Bar schedule"])} مم)، '
            f'وفي العمود الأيمن أشكال الأسياخ ({sp(f"{k}.shp", HS["Bar shapes"])} مم) والملاحظات ({sp(f"{k}.nts", HS["Notes"])} مم). '
            f'الـBBS يدخل اللوحة {sh_no(2)} لـ{N("P1", "span")} ويبقى تحته {sp(f"{k}.mf", info["e_mid_free"])} مم، فلا لوحة ثالثة. '
            f'وإذا انتقل الـBBS إلى اللوحة {sh_no(3)} انتقلت معه الأشكال.',
            'الملاحظات (الغطاء، والوصلات، والصلب) تصف القفص، فتُقرأ مع واجهته وقطاعاته؛ والأشكال تُقرأ مع الجدول الذي يذكر رموزها.',
            'توصية هذه الجلسة',
            None),
        ("Q1", "B"): lambda: (
            f'الملاحظات في <b>اللوحة {sh_no(1)}</b> تحت جدول الإحداثيات، ويبقى فيها {sp(f"{k}.cf", info["c_right_free"])} مم فوق جدول العنوان؛ '
            f'واللوحة {sh_no(2)} تحمل الواجهة والقطاعات والـBBS والأشكال، ويبقى في عمودها الأيمن {sp(f"{k}.rf", info["e_right_free"])} مم.',
            None, None,
            f'ضد: من يقرأ القفص في اللوحة {sh_no(2)} يرجع إلى اللوحة {sh_no(1)} ليعرف الغطاء وطول الوصلة.'),
        ("Q2", "A"): lambda: (
            f'القاعدة بخطها الخارجي ومناسيبها (أعلاها {sp(f"{k}.top", CAP_TOP, 3)}، وقاعها {sp(f"{k}.sof", SOFFIT, 3)})، '
            f'و<b>أسياخ القفص تمتد داخلها</b> {sp(f"{k}.anch", ANCH)}{chr(0x00D8)} = {sp(f"{k}.proj", PROJ)} مم فوق منسوب القطع '
            f'{sp(f"{k}.cut", CUT_OFF, 3)}. يزيد طول كل سيخ علوي {sp(f"{k}.proj2", PROJ)} مم: '
            f'{sp(f"{k}.kgp", KG_PILE, 1)} كجم للخازوق، و{sp(f"{k}.kgt", KG_TYPE, 1)} كجم للنوع ({sp(f"{k}.np", N_PILES)} خازوقًا).',
            'القفص يُثبَّت في القاعدة بامتداد أسياخه، وهذا ما تريه الواجهة حين تظهر القاعدة؛ والامتداد يُكتب في Settings بعدد الأقطار كما تُكتب الوصلات.',
            f'توصية هذه الجلسة؛ {sp(f"{k}.anch2", ANCH)}{chr(0x00D8)} مثال يكتبه المستخدم',
            'ضد: يغيّر أطوال الأسياخ العلوية وكتلتها في الجدول.'),
        ("Q2", "B"): lambda: (
            f'القاعدة بخطها الخارجي ومناسيبها فقط، والأسياخ تنتهي عند منسوب القطع {sp(f"{k}.cut", CUT_OFF, 3)} كما في النموذج اليوم؛ '
            f'ومن أراد امتدادًا كتبه في طول القفص.',
            None, None,
            'ضد: الواجهة لا تُري كيف يُثبَّت القفص في القاعدة.'),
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


TITLE = {("Q1", "A"): "الملاحظات والأشكال في اللوحة " + sh_no(2) + " مع القفص", ("Q1", "B"): "الملاحظات في اللوحة " + sh_no(1) + " مع الإحداثيات",
         ("Q2", "A"): "القاعدة، وأسياخ القفص ممتدة فيها", ("Q2", "B"): "القاعدة ومناسيبها فقط"}
REC = {"Q1": "A", "Q2": "A"}
NAMES = {"Q1": "أين تذهب أشكال الأسياخ والملاحظات", "Q2": "ما تُريه الواجهة من القاعدة (pile cap)"}


def question_html(q):
    cards, lines = [], []
    opts = Q1 if q == "Q1" else {"A": True, "B": False}
    for L, val in opts.items():
        k = f"s10.{q}{L}.w"
        rec = REC[q] == L
        if q == "Q1":
            sheets, info = val
            figs = "".join(f'<div class="fig sheet">{s.svg(f"{q} option {L}, sheet {s.no}")}</div>' for s in sheets)
        else:
            info = {}
            figs = f'<div class="fig detail">{cap_detail(f"s10.{q}{L}", val, f"{q} option {L}")}</div>'
        tag = ' <span class="rec">(موصى به)</span>' if rec else ""
        cards.append(f'<div class="{"recd" if rec else ""}" id="{q}-{L}"><h4>{LETTER_AR[L]}. {TITLE[(q, L)]}{tag}</h4>'
                     f'{words(q, L, k, info)}{figs}</div>')
        lines.append(f"{q}{L}{' (rec)' if rec else ''}: {info}")
    return (f'<section class="band" id="{q}" style="padding-top:0"><div class="wrap"><h2>{N(q, "span")}: {html.escape(NAMES[q])}</h2>'
            f'<div class="opt">{"".join(cards)}</div></div></section>'), lines


INTRO = (f'إجابتك في الخطوة التاسعة (<cite>#660</cite>): اللوحة {sh_no(1)} للإحداثيات، واللوحة {sh_no(2)} للواجهة والقطاعات والواجهة تُري القاعدة، '
         f'واللوحة {sh_no(3)} للـBBS إن لم يكن له مكان في اللوحة {sh_no(2)}. هنا لوحتا {N("P1", "span")} ({sp("s10.n", N_PILES)} خازوقًا) بهذه الإجابة، '
         f'ويبقى سؤالان: أين تذهب أشكال الأسياخ والملاحظات، وما تُريه الواجهة من القاعدة. '
         f'ليست أسئلة: المسقط بأكبر مقياس من سلسلة {N("ISO 5455", "span")} يتسع (كما في الخطوة السابعة)، وجدول العنوان في الركن الأيمن السفلي من كل لوحة '
         f'({N("ISO 5457", "span")}، {N("ISO 7200", "span")}). النموذج لا يعرف القاعدة: سمكها ({sp("s10.capt", CAP_T)} مم) '
         f'ودخول رأس الخازوق فيها ({sp("s10.emb", EMBED)} مم) والامتداد ({sp("s10.anch", ANCH)}{chr(0x00D8)}) أمثلة لما سيكتبه المستخدم. '
         f'في الواجهة، القاعدة بمقياس القفص الرأسي تأخذ {sp("s10.band", CAP_BAND, 1)} مم من أعلاها، فيُرسم القفص في '
         f'{sp("s10.room", ROOM_CAP, 1)} مم بدل {sp("s10.room0", ROOM)}. المساحات المنقّطة فارغة.')

page = open(os.path.join(HERE, "template.html"), encoding="utf-8").read()
blocks, report = [], []
for q in ("Q1", "Q2"):
    b, ls = question_html(q)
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
print(f"cap: above cut-off {ABOVE:g}, projection {PROJ:g}, kg/pile {KG_PILE:.1f}, kg/type {KG_TYPE:.1f}, "
      f"elevation band {CAP_BAND:.1f}, cage room {ROOM_CAP:.1f}, BBS room left on sheet 2 {BBS_ROOM:g}")
