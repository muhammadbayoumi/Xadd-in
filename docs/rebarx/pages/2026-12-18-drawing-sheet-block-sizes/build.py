"""The drawing sheet's block sizes and its continuation sheet, for the owner (RebarX, #660, study #610 step 9).

    python -I build.py [<repo> [index.html]]

Steps 2 to 8 drew the seven parts of step 1's A1 sheet, each inside the block step 1 gave it, and the owner accepted
those blocks «مؤقتا». Measured with the owner's answers, P1's parts leave room in some blocks and overflow one: the
schedule leaves 302 mm under it (#660), the shapes 85 mm, the notes 80 mm, and the pile key, plan and table together,
needs 209 mm in a 140 mm block (#610 issuecomment-7809349185). The owner's answer there: «يمكن الاخراج على عدة صفحات
لا داعى لوضعهم كلهم فى صفحة واوحدة». What is asked here:

    Q1 how big each block is: sized to what it holds, stacked down its column; step 1's fixed blocks kept; or a new
       fixed set, re-set from P1's measures with the key under the schedule;
    Q2 when a part does not fit the room left on its sheet: it moves whole to the next sheet; or it splits at its
       seam (the key's plan stays, its table moves).

Settled by sources, not asked:
    - the title block stays at the foot of the right-hand column, the sheet's bottom right corner, on every sheet, as
      ISO 5457:1999 and ISO 7200:2004 place it; a continuation sheet carries its own drawing number and SHEET n OF m
      (step 8's answers, #610 issuecomment-7832718381);
    - the columns keep step 1's widths (elevation 220, middle 340, right 261 mm): the elevation's 1:50 with its break
      and every part's width were answered against them.

Every part is drawn by its own step's builder, with the owner's recommended answers, from tools/rebarx/pile_model.py:
P1, the model's example-p1-whole-mm (the case the owner answered on: lengths to the whole mm, as before #670). Q2's
case is P1 with more piles: the model's own `grid` lays out 84 piles of the type in memory, the model's file does not
change; only the pile key depends on the count of piles, so the other blocks keep P1's measured heights there and are
drawn as outlines. The step-8 builder is imported, with steps 7 to 1 under it; each earlier step writes its page to a
scratch file only. The option keys are prefixed `s9.`.
"""
import html
import importlib.util
import math
import os
import re
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
ARGS = [a for a in sys.argv[1:] if not a.startswith("--")]
REPO = ARGS[0] if ARGS else os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
OUT = ARGS[1] if len(ARGS) > 1 else os.path.join(HERE, "index.html")
STEP8 = os.path.join(REPO, "docs", "rebarx", "pages", "2026-12-18-drawing-sheet-title-block")

_argv, _stdout = sys.argv, sys.stdout
with tempfile.TemporaryDirectory() as scratch:
    sys.argv = [os.path.join(STEP8, "build.py"), REPO, os.path.join(scratch, "rebarx-610-step8-index.html")]
    sys.stdout = open(os.devnull, "w", encoding="utf-8")          # the earlier steps' reports are not this page's
    _spec = importlib.util.spec_from_file_location("step8", os.path.join(STEP8, "build.py"))
    s8 = importlib.util.module_from_spec(_spec)
    sys.modules["step8"] = s8
    _spec.loader.exec_module(s8)
sys.stdout.close()
sys.argv, sys.stdout = _argv, _stdout
s7, s6, s5, s4, s3, s2, s1 = s8.s7, s8.s6, s8.s5, s8.s4, s8.s3, s8.s2, s8.s1
S, N, f, Out, width = s2.S, s2.N, s2.f, s2.Out, s2.width
TIMES = s2.TIMES
M = s1.m                                                 # tools/rebarx/pile_model.py

# ---- the sheet: step 1's paper, frame and columns -------------------------------------------------------------------

PAPER_W, PAPER_H, BORDER = s1.PAPER_W, s1.PAPER_H, s1.BORDER       # A1 landscape, 10 mm frame
IN_H = s1.IN_H
ELEV_W, MID_W, RIGHT_W = s1.ELEV_W, s1.MID_W, s1.RIGHT_W
X_ELEV, X_MID, X_RIGHT = BORDER, BORDER + ELEV_W, BORDER + ELEV_W + MID_W
assert (PAPER_W, PAPER_H, IN_H, ELEV_W, MID_W, RIGHT_W) == (841.0, 594.0, 574.0, 220.0, 340.0, 261.0)
FIXED = {name: (x, y, w, h) for _, name, x, y, w, h in s1.BLOCKS}        # step 1's blocks, by name
GRID = 5.0                       # a sized block is rounded up to a 5 mm grid: the session's own choice, so edges line up
EDGE = s4.EDGE
H, HT = s2.REC["h"], s2.REC["ht"]
TITLE_H = s8.BLOCK_H             # 80 mm: step 8's seven ISO 7200 rows fill it, so it is never sized
TYPE = s7.TYPE
N_TYPE = len(s7.PILES)
BIG_N = 84                       # Q2's case: the type with 84 piles, laid out by the model's own grid in memory
assert N_TYPE == 24


def up(h):
    return GRID * math.ceil(h / GRID - 1e-9)


# ---- the parts, each drawn by its own step with the owner's answers -------------------------------------------------

def parts(k, piles=None):
    """Each part's svg and the height it needs, as its own step draws it. `piles` stands in for the type's piles (Q2's
    case); every other part does not depend on how many piles there are."""
    out = {}
    svg, _lay, over = s2.svg_full(s2.REC, k + ".el", "Elevation")
    assert not over
    out["Elevation"] = (svg, ELEV_W, IN_H, None)
    svg, info = s3.block(s3.REC, k + ".sec", "Sections")
    out["Sections"] = (svg, MID_W, info["h"], None)
    svg, info = s4.block(s4.REC, k + ".sch", "Bar schedule")
    out["Bar schedule"] = (svg, MID_W, info["h"] + 2 * EDGE, info["top"] - EDGE)
    svg, info = s5.block(s5.REC, k + ".shp", "Bar shapes")
    out["Bar shapes"] = (svg, RIGHT_W, info["h"], None)
    svg, info = s6.block(s6.REC, k + ".nts", "Notes")
    out["Notes"] = (svg, RIGHT_W, info["h"], None)
    saved = s7.PILES
    if piles is not None:
        s7.PILES = piles
    try:
        # Step 7 drew the key in its 140 mm block, the plan's room set by it, and shaded what ran over. On this sheet the
        # block is as high as the key, so the drawing is the same and the shading goes.
        svg, info = s7.block(dict(s7.REC, holds="both"), k + ".key", "Pile key")
        svg = re.sub(r'<rect [^>]*class="over"/>', "", svg)
        out["Pile key"] = (svg, RIGHT_W, info["h"], None, info)
        svg, pinfo = s7.block(dict(s7.REC, holds="plan"), k + ".kpl", "Pile key: the plan")
        out["Pile key: plan"] = (svg, RIGHT_W, pinfo["h"], None, pinfo)
    finally:
        s7.PILES = saved
    return out


def title(k, no, of):
    """Step 8's title block (ISO 7200 rows) for sheet `no` of `of`: its SHEET field and drawing number follow the sheet."""
    saved = s8.SHEETS
    s8.SHEETS = of
    try:
        o = Out()
        o.g(f'<rect x="0" y="0" width="{RIGHT_W:g}" height="{TITLE_H:g}" class="blk"/>')
        fits, _ = s8.block_iso(o, s8.REC, k, no)
    finally:
        s8.SHEETS = saved
    assert all(w <= room + 1e-9 for _, w, room in fits), (k, fits)
    return (f'<svg viewBox="-2 -2 {RIGHT_W + 4:.2f} {TITLE_H + 4:.2f}" role="img" aria-label="Title block">'
            + "".join(x for x, _ in o.items) + "</svg>")


def table_part(k, piles, room):
    """The key's piles table alone, as step 7's option B draws it, in a block `room` mm high."""
    saved = s7.PILES
    s7.PILES = piles
    try:
        svg, info = s7.block(dict(s7.REC, holds="table"), k + ".ktb", "Pile key: the table", bh=room)
    finally:
        s7.PILES = saved
    return svg, info


SHORT = {"Elevation": "ELEVATION", "Sections": "SECTIONS", "Bar schedule": "BAR SCHEDULE", "Bar shapes": "BAR SHAPES",
         "Notes": "NOTES", "Pile key": "PILE KEY", "Pile key: plan": "PILE KEY: PLAN", "Pile key: table": "PILE KEY: TABLE",
         "Title block": "TITLE BLOCK"}


# ---- laying out a sheet ---------------------------------------------------------------------------------------------

def nest(svg, x, y, w, h, y0=0.0):
    """Places a step's drawing on the sheet: its own block's origin at (x, y), cut to w x h."""
    head = re.match(r'<svg viewBox="[^"]*"', svg)
    assert head, svg[:60]
    return (f'<svg x="{f(x)}" y="{f(y)}" width="{f(w)}" height="{f(h)}" viewBox="0 {f(y0)} {f(w)} {f(h)}"'
            + svg[head.end():])


class Sheet:
    def __init__(self, k, no, of):
        self.k, self.no, self.of = k, no, of
        self.o = Out()
        self.blocks = []                       # (name, x, y, w, h)
        self.free = []                         # (column, x, y, w, h)

    def put(self, name, x, y, w, h, svg=None, y0=0.0, outline=False):
        self.blocks.append((name, x, y, w, h))
        if svg is not None and not outline:
            self.o.g(nest(svg, x, y, w, h, y0))
        else:
            self.o.g(f'<rect x="{f(x)}" y="{f(y)}" width="{f(w)}" height="{f(h)}" class="blk"/>')
            self.o.t(x + w / 2, y + h / 2 - 2, SHORT[name], 7, "middle", "mut", bold=True)
            self.o.t(x + w / 2, y + h / 2 + 8, S(f"{self.k}.{name}.h", h) + " mm", 7, "middle", "mut")
        self.o.g(f'<rect x="{f(x)}" y="{f(y)}" width="{f(w)}" height="{f(h)}" class="sblk"/>')

    def see(self, name, x, y, w, h, sheet):
        """A part that moved: its place keeps one line saying where it went."""
        self.blocks.append(("see " + name, x, y, w, h))
        self.o.g(f'<rect x="{f(x)}" y="{f(y)}" width="{f(w)}" height="{f(h)}" class="sblk"/>')
        self.o.t(x + EDGE, y + EDGE + HT, SHORT[name] + ": SEE SHEET " + S(f"{self.k}.see.{name}", sheet), HT, "start", bold=True)

    def gap(self, col, x, y, w, h):
        if h < 1.0:
            return
        self.free.append((col, x, y, w, h))
        self.o.g(f'<rect x="{f(x)}" y="{f(y)}" width="{f(w)}" height="{f(h)}" class="free"/>')
        if h >= 14:
            self.o.t(x + w / 2, y + h / 2 + 4, "FREE " + S(f"{self.k}.free.{col}", h) + " mm", 10, "middle", "freet", bold=True)

    def svg(self, label):
        frame = (f'<rect x="0" y="0" width="{PAPER_W:g}" height="{PAPER_H:g}" class="paper"/>'
                 f'<rect x="{BORDER:g}" y="{BORDER:g}" width="{PAPER_W - 2 * BORDER:g}" height="{IN_H:g}" class="frame"/>')
        foot = (f'<text x="{PAPER_W:g}" y="{PAPER_H + 22:g}" text-anchor="end" font-size="14" class="mut">SHEET '
                f'{S(f"{self.k}.no", self.no, tag="tspan")} OF {S(f"{self.k}.of", self.of, tag="tspan")}</text>')
        return (f'<svg viewBox="-2 -2 {PAPER_W + 4:g} {PAPER_H + 32:g}" role="img" aria-label="{html.escape(label)}">'
                + frame + "".join(x for x, _ in self.o.items) + foot + "</svg>")


def column(sh, col, x, w, items, bottom):
    """Stacks (name, h, svg, y0) from the top of the frame; returns where the stack ends. Raises if it passes `bottom`."""
    y = BORDER
    for name, h, svg, y0 in items:
        assert y + h <= bottom + 1e-9, (sh.k, name, y + h, bottom)
        sh.put(name, x, y, w, h, svg, y0)
        y += h
    return y


def layout_sized(k, P, n_sheets_hint=None, split=False, piles=None):
    """Q1 A: each block as high as what it holds (to the 5 mm grid), stacked down step 1's columns; the title block at
    the foot of the right column. A part that does not fit the room left on its column goes to the next sheet, whole
    (Q2 A) or split at its seam (Q2 B)."""
    hs = {name: up(v[2]) for name, v in P.items() if name != "Elevation"}
    hs["Title block"] = TITLE_H
    right_room = IN_H - TITLE_H
    mid = [("Sections", hs["Sections"]), ("Bar schedule", hs["Bar schedule"])]
    assert sum(h for _, h in mid) <= IN_H
    right = [("Bar shapes", hs["Bar shapes"]), ("Notes", hs["Notes"])]
    above = sum(h for _, h in right)
    key_fits = above + hs["Pile key"] <= right_room
    moved = []
    if key_fits:
        right.append(("Pile key", hs["Pile key"]))
    elif split:
        assert above + hs["Pile key: plan"] <= right_room, "the plan alone does not fit"
        right.append(("Pile key: plan", hs["Pile key: plan"]))
        moved.append("Pile key: table")
    else:
        moved.append("Pile key")
    sheets = 1 + (1 if moved else 0)
    sh = Sheet(f"{k}.1", 1, sheets)
    sh.put("Elevation", X_ELEV, BORDER, ELEV_W, IN_H, P["Elevation"][0])
    end = column(sh, "mid", X_MID, MID_W, [(n, h, P[n][0], P[n][3] or 0.0) for n, h in mid], BORDER + IN_H)
    sh.gap("mid", X_MID, end, MID_W, BORDER + IN_H - end)
    outline = piles is not None
    y = BORDER
    for n, h in right:
        sh.put(n, X_RIGHT, y, RIGHT_W, h, P[n][0], outline=outline and n not in ("Pile key", "Pile key: plan"))
        y += h
    if moved:
        sh.see(moved[0], X_RIGHT, y, RIGHT_W, up(HT + 2 * EDGE + 2), 2)
        y += up(HT + 2 * EDGE + 2)
    sh.gap("right", X_RIGHT, y, RIGHT_W, BORDER + right_room - y)
    sh.put("Title block", X_RIGHT, BORDER + right_room, RIGHT_W, TITLE_H, title(f"{k}.1.ttl", 1, sheets))
    out = [sh]
    info = dict(sheets=sheets, mid_free=BORDER + IN_H - end, right_free=BORDER + right_room - y, hs=hs, moved=moved)
    if moved:
        s2nd = Sheet(f"{k}.2", 2, sheets)
        name = moved[0]
        if name == "Pile key":
            h = hs["Pile key"]
            s2nd.put(name, X_RIGHT, BORDER, RIGHT_W, h, P[name][0])
            info["t_cols"] = P[name][4]["cols"]
        else:
            svg, tinfo = table_part(f"{k}.2", piles, right_room)
            h = min(up(tinfo["h"]), right_room)       # the table was laid out to fit the room; the grid may not pass it
            assert tinfo["h"] <= right_room + 1e-9, (k, tinfo["h"], right_room)
            s2nd.put(name, X_RIGHT, BORDER, RIGHT_W, h, svg)
            info["t_cols"], info["t_per"] = tinfo["cols"], tinfo["per"]
        info["key2_h"] = h
        s2nd.gap("right", X_RIGHT, BORDER + h, RIGHT_W, right_room - h)
        s2nd.gap("left", X_ELEV, BORDER, ELEV_W + MID_W, IN_H)
        s2nd.put("Title block", X_RIGHT, BORDER + right_room, RIGHT_W, TITLE_H, title(f"{k}.2.ttl", 2, sheets))
        info["s2_free"] = (ELEV_W + MID_W) * IN_H + RIGHT_W * (right_room - h)
        out.append(s2nd)
    return out, info


def layout_fixed(k, P):
    """Q1 B: step 1's blocks as they are. The key does not fit its 140 mm, so it goes whole to sheet 2."""
    hs = {n: FIXED[n][3] for n in FIXED}
    key_fits = up(P["Pile key"][2]) <= hs["Pile key / key plan"] if "Pile key / key plan" in hs else False
    sheets = 1 + (0 if key_fits else 1)
    sh = Sheet(f"{k}.1", 1, sheets)
    free = {}
    for name, (x, y, w, h) in FIXED.items():
        part = {"Pile box / key plan": "Pile key"}.get(name, name)
        if part == "Pile key" and not key_fits:
            sh.see("Pile key", x, y, w, h, 2)
            continue
        if part == "Title block":
            sh.put(part, x, y, w, h, title(f"{k}.1.ttl", 1, sheets))
            continue
        need = P[part][2] if part != "Elevation" else h
        sh.put(part, x, y, w, min(h, up(need)) if part != "Elevation" else h, P[part][0], P[part][3] or 0.0)
        if part not in ("Elevation", "Title block") and h - up(need) >= 1:
            sh.gap(part, x, y + up(need), w, h - up(need))
            free[part] = h - up(need)
    out = [sh]
    if not key_fits:
        s2nd = Sheet(f"{k}.2", 2, sheets)
        kh = up(P["Pile key"][2])
        s2nd.put("Pile key", X_RIGHT, BORDER, RIGHT_W, kh, P["Pile key"][0])
        s2nd.gap("left", X_ELEV, BORDER, ELEV_W + MID_W, IN_H)
        s2nd.gap("right", X_RIGHT, BORDER + kh, RIGHT_W, IN_H - TITLE_H - kh)
        s2nd.put("Title block", X_RIGHT, BORDER + IN_H - TITLE_H, RIGHT_W, TITLE_H, title(f"{k}.2.ttl", 2, sheets))
        out.append(s2nd)
    return out, dict(sheets=sheets, free=free, key_fixed=FIXED["Pile box / key plan"][3])


# Q1 C: a new fixed set, re-set from P1's measures. The middle column keeps the sections' 130 mm and takes the key under
# the schedule; the right column keeps the shapes' 160 mm and gives the notes what the key left. The session's own set.
C_SET = {"Sections": (X_MID, BORDER, MID_W, 130.0), "Bar schedule": (X_MID, BORDER + 130.0, MID_W, 225.0),
         "Pile key": (X_MID, BORDER + 355.0, MID_W, 219.0),
         "Bar shapes": (X_RIGHT, BORDER, RIGHT_W, 160.0), "Notes": (X_RIGHT, BORDER + 160.0, RIGHT_W, 334.0),
         "Title block": (X_RIGHT, BORDER + 494.0, RIGHT_W, TITLE_H)}
assert C_SET["Pile key"][1] + C_SET["Pile key"][3] == BORDER + IN_H
assert C_SET["Notes"][1] + C_SET["Notes"][3] == C_SET["Title block"][1]


def layout_cset(k, P):
    sh = Sheet(f"{k}.1", 1, 1)
    sh.put("Elevation", X_ELEV, BORDER, ELEV_W, IN_H, P["Elevation"][0])
    free = {}
    for part, (x, y, w, h) in C_SET.items():
        if part == "Title block":
            sh.put(part, x, y, w, h, title(f"{k}.1.ttl", 1, 1))
            continue
        need = up(P[part][2])
        assert need <= h, (part, need, h)
        pw = RIGHT_W if part == "Pile key" else w          # the key is drawn 261 wide; its block is the column's 340
        sh.put(part, x, y, pw if part == "Pile key" else w, need, P[part][0], P[part][3] or 0.0)
        if part == "Pile key":
            sh.o.g(f'<rect x="{f(x)}" y="{f(y)}" width="{f(w)}" height="{f(h)}" class="sblk"/>')
        if h - need >= 1:
            sh.gap(part, x, y + need, w, h - need)
            free[part] = h - need
    return [sh], dict(sheets=1, free=free)


# ---- the cases ------------------------------------------------------------------------------------------------------

P1 = parts("s9.p1")
BIG_PILES = M.grid("P", TYPE, BIG_N)
assert len(BIG_PILES) == BIG_N and BIG_PILES[0]["type"] == TYPE
PB_A = parts("s9.bigA", BIG_PILES)
PB_B = parts("s9.bigB", BIG_PILES)

Q1 = {"A": layout_sized("s9.Q1A", P1), "B": layout_fixed("s9.Q1B", P1), "C": layout_cset("s9.Q1C", P1)}
Q2 = {"A": layout_sized("s9.Q2A", PB_A, piles=BIG_PILES), "B": layout_sized("s9.Q2B", PB_B, split=True, piles=BIG_PILES)}

# What the questions rest on, asserted.
assert Q1["A"][1]["sheets"] == 1 and Q1["B"][1]["sheets"] == 2 and Q1["C"][1]["sheets"] == 1
assert not Q1["A"][1]["moved"]
assert Q2["A"][1]["sheets"] == Q2["B"][1]["sheets"] == 2
assert Q2["A"][1]["moved"] == ["Pile key"] and Q2["B"][1]["moved"] == ["Pile key: table"]
KEY_P1 = P1["Pile key"][2]
KEY_BIG = PB_A["Pile key"][2]
RIGHT_ROOM_A = IN_H - TITLE_H - Q1["A"][1]["hs"]["Bar shapes"] - Q1["A"][1]["hs"]["Notes"]
assert up(KEY_P1) <= RIGHT_ROOM_A < up(KEY_BIG)


def key_h(n):
    """The key's height, plan and table, for the type with n piles laid out by the model's grid: step 7 draws it."""
    saved = s7.PILES
    s7.PILES = M.grid("P", TYPE, n)
    try:
        return s7.block(dict(s7.REC, holds="both"), f"s9.probe{n}", "probe")[1]["h"]
    finally:
        s7.PILES = saved


KEY_H = {n: key_h(n) for n in range(N_TYPE, BIG_N + 1)}
assert abs(KEY_H[N_TYPE] - KEY_P1) < 1e-9 and abs(KEY_H[BIG_N] - KEY_BIG) < 1e-9
# The most piles the type can have with the key still on sheet 1 under A (every count from 24 up fits until this one).
MAX_ONE = next(n for n in range(N_TYPE, BIG_N + 1) if up(KEY_H[n]) > RIGHT_ROOM_A) - 1


# ---- the page -------------------------------------------------------------------------------------------------------

LETTER_AR = {"A": "أ", "B": "ب", "C": "ج"}


def sp(key, value, digits=0):
    return S(key, value, digits, "span")


def words(q, L, k, info):
    hs = Q1["A"][1]["hs"]
    W = {
        ("Q1", "A"): lambda: (
            f'كل كتلة بارتفاع ما تحمله (مقرّبًا لأعلى إلى {sp(f"{k}.g", GRID)} مم)، مرصوصة من أعلى عمودها بترتيب الخطوة الأولى، '
            f'وجدول العنوان ثابت في أسفل العمود الأيمن. {N("P1", "span")}: القطاعات {sp(f"{k}.sec", hs["Sections"])} والجدول '
            f'{sp(f"{k}.sch", hs["Bar schedule"])} مم في الوسط، والأشكال {sp(f"{k}.shp", hs["Bar shapes"])} والملاحظات '
            f'{sp(f"{k}.nts", hs["Notes"])} والمفتاح {sp(f"{k}.key", hs["Pile key"])} مم في اليمين. '
            f'<b>لوحة واحدة</b>، ويبقى {sp(f"{k}.mf", info["mid_free"])} مم فارغة تحت الجدول و{sp(f"{k}.rf", info["right_free"])} مم فوق جدول العنوان.',
            f'المفتاح بمسقطه وجدوله (إجابتك في الخطوة السابعة) يدخل اللوحة الأولى لأن كل كتلة فوقه أخذت ما تحتاجه فقط؛ '
            f'والفراغ يتجمع أسفل العمود بدل أن يتوزع داخل الكتل. وما لا يدخل يذهب إلى لوحة تالية (إجابتك «يمكن الاخراج على عدة صفحات»)، '
            f'ولـ{N("P1", "span")} لا يلزم ذلك: يتسع العمود الأيمن لمفتاح نوع حتى {sp(f"{k}.max", MAX_ONE)} خازوقًا.',
            f'مكان جدول العنوان: {N("ISO 5457", "span")} و{N("ISO 7200", "span")} (الركن الأيمن السفلي)؛ قياس الكتل بمحتواها وشبكة '
            f'{sp(f"{k}.g2", GRID)} مم توصية هذه الجلسة',
            'ضد: لوحات الأنواع لا تتطابق: كل نوع تختلف ارتفاعات كتله بعدد علاماته وخوازيقه.'),
        ("Q1", "B"): lambda: (
            f'كتل الخطوة الأولى كما هي. المفتاح يحتاج {sp(f"{k}.need", up(KEY_P1))} مم وكتلته {sp(f"{k}.kb", info["key_fixed"])} مم، '
            f'فيذهب كله إلى <b>لوحة ثانية</b>؛ ويبقى في الأولى {sp(f"{k}.fs", info["free"]["Bar schedule"])} مم فارغة تحت الجدول، '
            f'و{sp(f"{k}.fp", info["free"]["Bar shapes"])} تحت الأشكال، و{sp(f"{k}.fn", info["free"]["Notes"])} تحت الملاحظات، '
            f'و{sp(f"{k}.fc", info["free"]["Sections"])} تحت القطاعات.',
            None, None,
            'ضد: لوحتان لـ' + N("P1", "span") + ' بينما الأولى نصفها تقريبًا فارغ؛ واللوحة الثانية لا تحمل إلا المفتاح.'),
        ("Q1", "C"): lambda: (
            f'مجموعة كتل ثابتة جديدة من قياسات {N("P1", "span")}: المفتاح ينتقل إلى العمود الأوسط تحت الجدول '
            f'(القطاعات {sp(f"{k}.c1", C_SET["Sections"][3])}، الجدول {sp(f"{k}.c2", C_SET["Bar schedule"][3])}، المفتاح '
            f'{sp(f"{k}.c3", C_SET["Pile key"][3])} مم)، والملاحظات تأخذ مكانه ({sp(f"{k}.c4", C_SET["Notes"][3])} مم). '
            f'<b>لوحة واحدة</b>، وكل الأنواع على القالب نفسه.',
            None, None,
            f'ضد: القالب مقاس على {N("P1", "span")}: نوع بخوازيق أكثر من {sp(f"{k}.cap", C_KEY_MAX)} أو جدول أطول يخرج من كتلته إلى لوحة ثانية، '
            f'ويبقى {sp(f"{k}.cf", info["free"]["Notes"])} مم فارغة في كتلة الملاحظات.'),
        ("Q2", "A"): lambda: (
            f'نوع بـ{sp(f"{k}.n", BIG_N)} خازوقًا: المفتاح يحتاج {sp(f"{k}.kh", info["hs"]["Pile key"])} مم، والعمود الأيمن يتسع '
            f'{sp(f"{k}.room", RIGHT_ROOM_A)} مم. فينتقل <b>المفتاح كله</b>، المسقط والجدول (وعدد أعمدته {sp(f"{k}.tc", info["t_cols"])})، '
            f'إلى أعلى العمود الأيمن في اللوحة الثانية، ويبقى في مكانه في الأولى سطر «{N("PILE KEY: SEE SHEET 2", "span")}». '
            f'اللوحة الثانية بإطارها وجدول عنوانها، ورقم رسمها ينتهي بـ{N("-02", "span")} (إجابتك في الخطوة الثامنة).',
            f'المسقط والجدول معًا كما أجبت في الخطوة السابعة («ج: المسقط والجدول معًا»): من يقرأ رقم خازوق في الجدول يجده في المسقط بجانبه.',
            'إجابتك في الخطوة السابعة؛ القاعدة توصية هذه الجلسة',
            'ضد: اللوحة الأولى بلا مسقط للمواقع.'),
        ("Q2", "B"): lambda: (
            f'النوع نفسه: <b>يُقسم المفتاح عند حدّه</b>: المسقط ({sp(f"{k}.ph", info["hs"]["Pile key: plan"])} مم) يبقى في الأولى، '
            f'والجدول ينتقل إلى الثانية ({sp(f"{k}.th", info["key2_h"])} مم، عدد أعمدته {sp(f"{k}.tc", info["t_cols"])} '
            f'وفي العمود {sp(f"{k}.tp", info["t_per"])} صفًّا)، وتحته في الأولى سطر «{N("PILE KEY: TABLE: SEE SHEET 2", "span")}».',
            None, None,
            'ضد: المسقط في لوحة وإحداثيات خوازيقه في أخرى، بخلاف إجابتك «المسقط والجدول معًا».'),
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


# Under C the key's block is 219 mm: the most piles whose key still fits it.
C_KEY_MAX = next(n for n in range(N_TYPE, BIG_N + 1) if up(KEY_H[n]) > C_SET["Pile key"][3]) - 1


TITLE = {("Q1", "A"): "كل كتلة بقدر ما تحمله، والفراغ أسفل العمود", ("Q1", "B"): "كتل الخطوة الأولى كما هي",
         ("Q1", "C"): "قالب ثابت جديد من قياسات " + N("P1", "span") + "، والمفتاح تحت الجدول",
         ("Q2", "A"): "الجزء ينتقل كله إلى اللوحة التالية", ("Q2", "B"): "الجزء يُقسم عند حدّه: المسقط يبقى والجدول ينتقل"}
REC = {"Q1": "A", "Q2": "A"}
NAMES = {"Q1": "مقاس كل كتلة", "Q2": "ما لا يدخل لوحته: كيف يكمل في اللوحة التالية"}


def question_html(q, cases):
    cards, lines = [], []
    for L, (sheets, info) in cases.items():
        k = f"s9.{q}{L}.w"
        rec = REC[q] == L
        figs = "".join(f'<div class="fig sheet">{s.svg(f"{q} option {L}, sheet {s.no}")}</div>' for s in sheets)
        tag = ' <span class="rec">(موصى به)</span>' if rec else ""
        cards.append(f'<div class="{"recd" if rec else ""}" id="{q}-{L}"><h4>{LETTER_AR[L]}. {TITLE[(q, L)]}{tag}</h4>'
                     f'{words(q, L, k, info)}{figs}</div>')
        lines.append(f"{q}{L}{' (rec)' if rec else ''}: sheets {info['sheets']}, "
                     + ", ".join(f"{k2}={v:.1f}" if isinstance(v, float) else f"{k2}={v}" for k2, v in info.items()
                                 if k2 not in ("hs",)))
    return (f'<section class="band" id="{q}" style="padding-top:0"><div class="wrap"><h2>{N(q, "span")}: {html.escape(NAMES[q])}</h2>'
            f'<div class="opt">{"".join(cards)}</div></div></section>'), lines


INTRO = (f'رُسمت أجزاء لوحة {N("A1", "span")} السبعة، كلٌّ في الكتلة التي أعطتها له الخطوة الأولى وقبلتها «مؤقتا». '
         f'هنا اللوحة كاملة بأجزائها كما رسمتها الخطوات من الثانية إلى الثامنة بإجاباتك، لنوع {N("P1", "span")} '
         f'({sp("s9.n", N_TYPE)} خازوقًا). يبقى سؤالان: مقاس كل كتلة، وكيف يكمل ما لا يدخل لوحته في لوحة تالية. '
         f'ليسا سؤالين: جدول العنوان في الركن الأيمن السفلي من كل لوحة ({N("ISO 5457", "span")}، {N("ISO 7200", "span")})، '
         f'وعرض الأعمدة يبقى كما في الخطوة الأولى (الواجهة {sp("s9.ew", ELEV_W)}، الوسط {sp("s9.mw", MID_W)}، اليمين {sp("s9.rw", RIGHT_W)} مم) '
         f'لأن الإجابات السابقة رُسمت عليها. المساحات المنقّطة فارغة.')

page = open(os.path.join(HERE, "template.html"), encoding="utf-8").read()
blocks, report = [], []
for q, cases in (("Q1", Q1), ("Q2", Q2)):
    b, ls = question_html(q, cases)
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
print(f"key P1 {KEY_P1:.1f}, key {BIG_N} piles {KEY_BIG:.1f}, right room under A {RIGHT_ROOM_A:.1f}, "
      f"max piles on sheet 1 under A {MAX_ONE}, under C {C_KEY_MAX}")
