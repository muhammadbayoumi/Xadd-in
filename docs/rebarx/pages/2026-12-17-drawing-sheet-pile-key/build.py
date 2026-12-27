"""The drawing sheet's pile key, part 6, for the owner (RebarX, study #610, step 7).

    python -I build.py [<repo> [index.html]]

Steps 2 to 6 settled the elevation, the sections, the bar schedule, the bar shapes and the notes: text 3.5 mm and
titles 5 mm (#610 issuecomment-7771150293), and the rest on #610. Those answers hold here and are not asked again.
What is left for part 6 (step 1's `BLOCKS[5]`, "Pile box / key plan", 261 x 140 mm in the right-hand column, under
the notes) is asked here:

    Q1 what the block holds: a plan of the type's piles with a short summary, a table of the type's piles, or both;
    Q2 which piles the plan shows: the type's piles only, or every pile of the project with the type's filled in.
    Q3 (a follow-up to the owner's Q1 answer, plan and table together, which overflows the block by 69 mm): where the
       room comes from: the notes block's free room, or block 3 under the bar schedule.

Settled by sources, not asked:
    - the plan's scale is the largest that fits from the series ISO 5455:1979 recommends (1:1, 1:2, 1:5 x 10^n);
    - +Y is north: the piles table's X and Y are Easting and Northing, in m (RebarXTables.cs:86).

Every option is drawn at paper size from tools/rebarx/pile_model.py: P1, the model's example-p1 (24 piles), and for
Q2's option B the project steps 1 to 6 drew from (step 1's `C`: P1, with P2 and P3 added in memory). The step-6
builder is imported, with steps 5 to 1 under it; each earlier step writes its page to a scratch file only. The option
keys are prefixed `s7.`.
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
STEP6 = os.path.join(REPO, "docs", "rebarx", "pages", "2026-12-17-drawing-sheet-notes")

_argv, _stdout = sys.argv, sys.stdout
with tempfile.TemporaryDirectory() as scratch:
    sys.argv = [os.path.join(STEP6, "build.py"), REPO, os.path.join(scratch, "rebarx-610-step6-index.html")]
    sys.stdout = open(os.devnull, "w", encoding="utf-8")          # the earlier steps' reports are not this page's
    _spec = importlib.util.spec_from_file_location("step6", os.path.join(STEP6, "build.py"))
    s6 = importlib.util.module_from_spec(_spec)
    sys.modules["step6"] = s6
    _spec.loader.exec_module(s6)
sys.stdout.close()
sys.argv, sys.stdout = _argv, _stdout
s5, s4, s3, s2, s1 = s6.s5, s6.s4, s6.s3, s6.s2, s6.s1
S, N, f, Out, width = s2.S, s2.N, s2.f, s2.Out, s2.width
DOT, TIMES, MINUS = s2.DOT, s2.TIMES, s1.MINUS

# ---- the model's piles ---------------------------------------------------------------------------------------------

TYPE = "P1"
P1_IN = s6.P1_IN
PILES = [p for p in s1.EXAMPLE["piles"] if p["type"].strip() == TYPE]       # the piles table's rows of the type
SITE = s1.C                                                                  # step 1's project: P1, P2, P3
DIAM = {t["mark"]: t["diameter"] for t in SITE["types"]}
assert len(PILES) == P1_IN["piles"] == 24, len(PILES)
assert all(s1.m.has_coordinates(p) for p in PILES)                       # P-04 holds: every P1 pile has x and y
CUT_OFF = {p["cutOff"] for p in PILES}
TOE = {p["toe"] for p in PILES}
assert (CUT_OFF, TOE) == ({s1.CUT_OFF}, {s1.TOE}) == ({-2.5}, {-20.5}), (CUT_OFF, TOE)   # one length (P-07 silent)
CUT_OFF, TOE = CUT_OFF.pop(), TOE.pop()
assert [t["mark"] for t in SITE["types"]] == ["P1", "P2", "P3"]

# ---- the block -----------------------------------------------------------------------------------------------------

_, _, BX, BY, BLOCK_W, BLOCK_H = s1.BLOCKS[5]           # part 6 of step 1's sheet: 261 x 140 mm
assert s1.BLOCKS[5][1] == "Pile box / key plan" and (BLOCK_W, BLOCK_H) == (261.0, 140.0)
H, HT = s2.REC["h"], s2.REC["ht"]                     # step 2's Q1: 3.5 and 5 mm
EDGE, LINE = s5.EDGE, s5.LINE                         # 3 mm inside the edge; a line of text 1.6 x 3.5 mm
GAP = 4.0                                             # mm between the plan and the side column (the session's own)
TOP = EDGE + HT + 2.5                                 # under the block's title, as steps 5 and 6 start
ISO_5455 = [k * 10 ** n for n in range(0, 5) for k in (1, 2, 5)]      # 1:1 ... 1:50000, ISO 5455:1979's reductions
# The table's columns: name and width in mm (the session's own, each the widest text of its column plus 4 mm).
COLS = [("MARK", 14.0), ("EASTING", 24.0), ("NORTHING", 25.0), ("CUT-OFF", 20.0), ("TOE", 20.0)]
TBL_GAP = 6.0                                          # mm between two columns of the table (the session's own)

REC = dict(holds="plan", piles="type")


def style(**kw):
    out = dict(REC)
    out.update(kw)
    return out


def side_lines(st, k, scale, piles):
    """The side column's lines, beside the plan: the scale, the type's count and levels, where the coordinates are."""
    n_type = sum(1 for p in piles if p["type"].strip() == TYPE)
    lines = [("SCALE " + N("1:") + S(f"{k}.scale", scale), True)]
    if st["piles"] == "site":
        lines.append(("FILLED: " + N(TYPE) + ", " + S(f"{k}.n", n_type) + " PILES", False))
        lines.append(("OPEN: OTHER TYPES", False))
    else:
        lines.append((N(TYPE) + ": " + S(f"{k}.n", n_type) + " PILES", False))
    lines += [("CUT-OFF " + S(f"{k}.cut", CUT_OFF, 2) + " (ALL)", False),
              ("TOE " + S(f"{k}.toe", TOE, 2) + " (ALL)", False),
              ("LEVELS IN m", False)]
    if st["holds"] == "plan":
        lines += [("FOR SETTING OUT SEE", False), ("THE SETTING-OUT DRAWING", False)]
    return lines


def plan(o, st, k, x0, y0, room_w, room_h):
    """The plan of the piles in a room; returns its scale, its drawn size and the side column's left edge."""
    piles = SITE["piles"] if st["piles"] == "site" else PILES
    r = {p["mark"]: DIAM[p["type"].strip()] / 2000.0 for p in piles}           # m
    xs0 = min(p["x"] - r[p["mark"]] for p in piles)
    xs1 = max(p["x"] + r[p["mark"]] for p in piles)
    ys0 = min(p["y"] - r[p["mark"]] for p in piles)
    ys1 = max(p["y"] + r[p["mark"]] for p in piles)
    ext_w, ext_h = (xs1 - xs0) * 1000.0, (ys1 - ys0) * 1000.0                  # mm on the ground
    scale = next(s for s in ISO_5455 if ext_w / s <= room_w and ext_h / s <= room_h)
    pw, ph = ext_w / scale, ext_h / scale
    labelled = 0
    for p in piles:
        cx = x0 + (p["x"] - xs0) * 1000.0 / scale
        cy = y0 + ph - (p["y"] - ys0) * 1000.0 / scale                      # +Y (Northing) is up
        rr = r[p["mark"]] * 1000.0 / scale
        mine = p["type"].strip() == TYPE
        cls = "dot" if mine and st["piles"] == "site" else "pile"
        o.g(f'<circle cx="{f(cx)}" cy="{f(cy)}" r="{f(rr)}" class="{cls}"/>')
        mark = N(p["mark"])
        if mine and width(mark, H) <= 2 * rr - 1.0:                          # a mark is written only inside its pile
            o.t(cx, cy + 0.35 * H, mark, H, "middle")
            labelled += 1
    if st["piles"] == "site":       # each type named once, right of its group's top row
        for t in SITE["types"]:
            ps = [p for p in piles if p["type"].strip() == t["mark"]]
            p = max(ps, key=lambda q: (q["y"], q["x"]))
            cx = x0 + (p["x"] - xs0) * 1000.0 / scale + r[p["mark"]] * 1000.0 / scale
            cy = y0 + ph - (p["y"] - ys0) * 1000.0 / scale
            o.t(cx + 1.5, cy + 0.35 * H, N(t["mark"]), H, "start", bold=t["mark"] == TYPE)
    return scale, pw, ph, labelled, piles


def north(o, x, y):
    """A north arrow, 10 mm tall, its tip at (x, y)."""
    o.g(f'<path d="M{f(x)} {f(y)}l-2.5 10h5z" class="lead" stroke-width="0.35"/>'
        f'<path d="M{f(x)} {f(y)}l-2.5 10h2.5z" class="bard"/>')
    o.t(x, y + 10 + LINE, "N", H, "middle", bold=True)


def table(o, k, x0, y0, rows_max):
    """The type's piles as a table, in as many columns as needed; returns its height and columns used."""
    col_w = sum(w for _, w in COLS)
    per = math.ceil(len(PILES) / math.ceil(len(PILES) / rows_max))
    used = math.ceil(len(PILES) / per)
    for c in range(used):
        cx = x0 + c * (col_w + TBL_GAP)
        y = y0 + LINE
        dx = 0.0
        for name, w in COLS:
            o.t(cx + dx + 1.0, y - 0.3 * H, name, H, "start", bold=True)
            dx += w
        o.g(f'<path d="M{f(cx)} {f(y + 0.6)}h{f(col_w)}" class="tln" stroke-width="0.35"/>')
        for i, p in enumerate(PILES[c * per:(c + 1) * per]):
            y += LINE
            j = c * per + i
            cells = [N(p["mark"]), S(f"{k}.t{j}.x", p["x"], 2), S(f"{k}.t{j}.y", p["y"], 2),
                     S(f"{k}.t{j}.cut", p["cutOff"], 2), S(f"{k}.t{j}.toe", p["toe"], 2)]
            dx = 0.0
            for (name, w), cell in zip(COLS, cells):
                anchor, tx = ("start", cx + dx + 1.0) if name == "MARK" else ("end", cx + dx + w - 1.0)
                o.t(tx, y - 0.3 * H, cell, H, anchor)
                dx += w
    return LINE + per * LINE + 0.6, used, per


def block(st, k, label, bh=BLOCK_H):
    o = Out()
    o.g(f'<rect x="0" y="0" width="{BLOCK_W:g}" height="{bh:g}" class="blk"/>')
    title = "PILE KEY PLAN" if st["holds"] != "table" else "PILES OF TYPE " + N(TYPE)
    o.t(EDGE, EDGE + HT, title, HT, "start", bold=True)
    info = dict(scale=None, labelled=0, cols=0, per=0, rows_max=0)
    bottom = TOP
    if st["holds"] in ("plan", "both"):
        # The side column is as wide as its widest line; the plan takes the rest of the block.
        probe = side_lines(st, k + ".probe", ISO_5455[-1], SITE["piles"] if st["piles"] == "site" else PILES)
        side_w = max(width(t, H) for t, _ in probe) + 2.0
        room_w = BLOCK_W - 2 * EDGE - GAP - side_w
        room_h = bh - TOP - EDGE
        scale, pw, ph, labelled, piles = plan(o, st, k, EDGE, TOP, room_w, room_h)
        sx = BLOCK_W - EDGE - side_w
        north(o, sx + 4.0, TOP)
        y = TOP + 10 + LINE + 1.0
        for text, bold in side_lines(st, k, scale, piles):
            y += LINE
            o.t(sx, y, text, H, "start", bold=bold)
        bottom = max(TOP + ph, y + 0.25 * H)
        info.update(scale=scale, labelled=labelled, pw=pw, ph=ph, side_w=side_w, room_w=room_w, room_h=room_h,
                    n=len(piles))
        assert sx >= EDGE + pw + GAP - 1e-9, (label, sx, pw)
    if st["holds"] in ("table", "both"):
        y0 = bottom + (2.0 if st["holds"] == "both" else 0.0)
        rows_max = int((bh - EDGE - y0 - LINE - 0.6) // LINE) if st["holds"] == "table" else math.ceil(len(PILES) / 2)   # both: as B lays it out
        h, used, per = table(o, k, EDGE, y0, max(rows_max, 1))
        col_w = sum(w for _, w in COLS)
        assert EDGE + used * col_w + (used - 1) * TBL_GAP <= BLOCK_W - EDGE, (label, used)
        bottom = y0 + h
        info.update(cols=used, per=per, rows_max=rows_max,
                    cap=rows_max * int((BLOCK_W - 2 * EDGE + TBL_GAP) // (col_w + TBL_GAP)))
    used_h = bottom + EDGE
    over_h = max(0.0, used_h - bh)
    parts = [svg for svg, _ in o.items]
    if over_h:
        parts.insert(1, f'<rect x="0" y="{bh:g}" width="{BLOCK_W:g}" height="{over_h:.2f}" class="over"/>')
    vh = max(bh, used_h) + 4
    svg = (f'<svg viewBox="-2 -2 {BLOCK_W + 4:.2f} {vh:.2f}" role="img" aria-label="{html.escape(label)}">'
           + "".join(parts) + "</svg>")
    info.update(h=used_h, over_h=over_h, free=bh - used_h)
    return svg, info


QUESTIONS = [
    ("Q1", "ماذا تحمل كتلة مفتاح الخوازيق", [("A", style(), True), ("B", style(holds="table"), False),
                                            ("C", style(holds="both"), False)]),
    ("Q2", "أيّ الخوازيق يرسمها المسقط", [("A", style(), True), ("B", style(piles="site"), False)]),
]
LETTER_AR = {"A": "أ", "B": "ب", "C": "ج"}


def sp(key, value, digits=0):
    return S(key, value, digits, "span")


def fit(k, info):
    if info["over_h"]:
        return f'<span class="no">لا يدخل الكتلة: يزيد {sp(f"{k}.overh", math.ceil(info["over_h"]))} مم ارتفاعًا (الأحمر)</span>'
    return (f'<span class="yes">يدخل الكتلة</span>: يشغل {sp(f"{k}.usedh", math.ceil(info["h"]))} '
            f'من {sp("s7.blk.h", BLOCK_H)} مم ارتفاعًا')


def scale_words(k, info):
    return f'{N("1:", "span")}{sp(f"{k}.w.scale", info["scale"])}'


def words(q, L, k, st, info):
    n = len(PILES)
    W = {
        ("Q1", "A"): lambda: (f'مسقط لخوازيق النوع {N(TYPE, "span")} الـ{sp(f"{k}.w.n", n)} بمقياس {scale_words(k, info)}، '
                      f'كل خازوق دائرة بقطره ({sp(f"{k}.w.d", DIAM[TYPE])} مم) وعلامته داخلها، وبجانبه سهم الشمال وسطور قليلة: '
                      f'العدد، ومنسوب القطع {sp(f"{k}.w.cut", CUT_OFF, 2)} والقاع {sp(f"{k}.w.toe", TOE, 2)} م، '
                      f'والإحداثيات في لوحة التوقيع.',
                      'المسقط يجيب عمّا يسأله الحدّاد والمهندس في الموقع: أيّ الخوازيق تأخذ هذا القفص؛ والإحداثيات مكانها '
                      'لوحة التوقيع (setting-out)، ونسخها هنا تكرار يتقادم إذا عُدّل جدول الخوازيق.',
                      f'توصية هذه الجلسة؛ المقياس أكبر ما يدخل من سلسلة {N("ISO 5455", "span")}؛ الشمال لأعلى لأن '
                      f'{N("X", "span")} و{N("Y", "span")} في جدول الخوازيق هما Easting وNorthing '
                      f'(<code>RebarXTables.cs:86</code>)'),
        ("Q1", "B"): lambda: (f'جدول بخوازيق النوع الـ{sp(f"{k}.w.n", n)}: العلامة والإحداثيان ومنسوبا القطع والقاع، '
                      f'في {sp(f"{k}.w.cols", info["cols"])} عمود من {sp(f"{k}.w.per", info["per"])} صفًّا، بلا مسقط.',
                      f'ضد: لا يُرى أين الخازوق من جاره؛ والكتلة تسع {sp(f"{k}.w.cap", info.get("cap", 0))} خازوقًا فقط '
                      f'({sp(f"{k}.w.rows", info["rows_max"])} صفًّا في كل عمود)، فالنوع الأكبر من ذلك لا يدخل.', None),
        ("Q1", "C"): lambda: (f'المسقط (أ) والجدول (ب) معًا، الجدول تحت المسقط.',
                      'ضد: لا مكان لهما معًا في الكتلة.', None),
        ("Q2", "A"): lambda: (f'خوازيق النوع {N(TYPE, "span")} وحدها: مقياس {scale_words(k, info)}، '
                      f'وعلامة كل خازوق ({sp(f"{k}.w.lab", info["labelled"])} من {sp(f"{k}.w.n", n)}) مكتوبة داخله.',
                      'اللوحة لنوع واحد (الخطوة الأولى)، فمفتاحها خوازيق هذا النوع بعلاماتها؛ وموقع النوع من الموقع كله '
                      'في لوحة التوقيع.',
                      'توصية هذه الجلسة؛ لا مصدر يحسمها'),
        ("Q2", "B"): lambda: (f'كل خوازيق المشروع ({sp(f"{k}.w.all", info["n"])}: {N("P1", "span")} و{N("P2", "span")} '
                      f'و{N("P3", "span")} كما رسمتها الخطوة الأولى)، النوع {N(TYPE, "span")} ممتلئ والباقي مفرّغ: '
                      f'المقياس يصير {scale_words(k, info)}.',
                      f'ضد: الخازوق {sp(f"{k}.w.dd", DIAM[TYPE] / info["scale"], 1)} مم على الورق، فلا تدخل علامة '
                      f'داخله ({sp(f"{k}.w.lab", info["labelled"])} علامة)؛ يُعرف موقع النوع ولا يُعرف أيّ خازوق هو أيّ.', None),
    }
    what, why, src = W[(q, L)]()
    out = f'<p>{what} {fit(k, info)}.</p>'
    if src is not None:
        out += f'<p class="pro"><b>السبب:</b> {why}</p><p class="spec">المصدر: <cite>{src}</cite></p>'
    else:
        out += f'<p class="con">{why}</p>'
    return out


TITLE = {("Q1", "A"): "مسقط بعلامات الخوازيق، وسطور قليلة", ("Q1", "B"): "جدول الخوازيق وحده",
         ("Q1", "C"): "المسقط والجدول معًا",
         ("Q2", "A"): "خوازيق النوع وحدها", ("Q2", "B"): "كل خوازيق المشروع"}


def question_html(q, name, opts):
    cards, lines, infos = [], [], {}
    for L, st, rec in opts:
        k = f"s7.{q}{L}"
        svg, info = block(st, k, f"{q} option {L}")
        infos[L] = info
        tag = ' <span class="rec">(موصى به)</span>' if rec else ""
        cards.append(f'<div class="{"recd" if rec else ""}" id="{q}-{L}"><h4>{LETTER_AR[L]}. {html.escape(TITLE[(q, L)])}{tag}</h4>'
                     f'{words(q, L, k, st, info)}<div class="fig">{svg}</div></div>')
        lines.append(f"{k}{' (rec)' if rec else ''}: scale 1:{info['scale']}, labelled {info['labelled']}, "
                     f"table {info['cols']}x{info['per']} (max rows {info['rows_max']}, cap {info.get('cap')}), "
                     f"used height {info['h']:.1f} of {BLOCK_H:g}, over {info['over_h']:.1f}, free {info['free']:.1f}")
    return (f'<section class="band" id="{q}" style="padding-top:0"><div class="wrap"><h2>{N(q, "span")}: {html.escape(name)}</h2>'
            f'<div class="opt">{"".join(cards)}</div></div></section>'), lines, infos


INTRO = (f'الجزء السادس من لوحة {N("A1", "span")}: كتلة مفتاح الخوازيق {sp("s7.blk.w", BLOCK_W)} {TIMES} {sp("s7.blk.h", BLOCK_H)} مم، '
         f'في العمود الأيمن تحت الملاحظات. ما أجبته يبقى ولا يُسأل ثانية: النص {sp("s7.h", H, 1)} مم والعنوان {sp("s7.ht", HT, 1)} مم '
         f'(<cite>#610 issuecomment-7771150293</cite>). الخوازيق من جدول الخوازيق في النموذج: {sp("s7.n", len(PILES))} خازوقًا '
         f'للنوع {N(TYPE, "span")} (<code>example-p1</code>)، كلها بإحداثيين ومنسوب قطع {sp("s7.cut", CUT_OFF, 2)} وقاع {sp("s7.toe", TOE, 2)} م. '
         f'مقياس المسقط ليس سؤالًا: هو أكبر مقياس يدخل الكتلة من السلسلة التي توصي بها {N("ISO 5455", "span")} '
         f'({N("1:1", "span")}، {N("1:2", "span")}، {N("1:5", "span")} مضروبة في {N("10", "span")}). '
         f'كل خيار مرسوم بمقاس الورق، ويتغيّر فيه ما يسأل عنه السؤال فقط؛ والباقي هو الخيار الموصى به في السؤال الآخر.')

# ---- the follow-up, after the owner's answers (#610 issuecomment-7809234872) ----------------------------------------
# Q1 «ج: المسقط والجدول معًا»: plan and table together need GROW mm more than the block has. Q3 asks where it comes
# from; each option is drawn at paper size. Q2 «اجعله اختيار ...» made the plan's piles a setting; its value in a new
# project is asked as text, on Q2's drawings.

import re as _re


def inner(svg):
    return _re.sub(r'^<svg[^>]*>|</svg>$', "", svg)


_c_svg, C_INFO = block(style(holds="both"), "s7.f.probe", "probe")
GROW = math.ceil(C_INFO["over_h"])                     # 69 mm
NOTES_FREE = math.floor(s6.BLOCK_H - s6.block(s6.REC, "s7.f.notes0", "probe")[1]["h"])   # 80 mm (#660)
NOTES_H = s6.BLOCK_H - GROW                            # 125 mm
KEY_H = BLOCK_H + GROW                                 # 209 mm
assert (GROW, NOTES_FREE) == (69, 80) and GROW <= NOTES_FREE, (GROW, NOTES_FREE)
_, _, B3X, B3Y, B3_W, B3_H = s1.BLOCKS[2]              # part 3: the bar schedule, 340 x 444 mm


def option_a(k):
    """The right column's blocks 5 and 6: the notes shortened by GROW, the key grown by GROW, both drawn."""
    keep = s6.BLOCK_H
    s6.BLOCK_H = NOTES_H
    try:
        notes_svg, notes = s6.block(s6.REC, k + ".notes", "notes")
    finally:
        s6.BLOCK_H = keep
    key_svg, key = block(style(holds="both"), k + ".key", "key", KEY_H)
    assert notes["over_h"] == 0 and key["over_h"] == 0, (notes, key)
    svg = (f'<svg viewBox="-2 -2 {BLOCK_W + 4:.2f} {NOTES_H + KEY_H + 4:.2f}" role="img" aria-label="Q3 option A">'
           + inner(notes_svg) + f'<g transform="translate(0 {NOTES_H:g})">' + inner(key_svg) + "</g></svg>")
    return svg, dict(notes=notes, key=key, cap=key["per"] * key["cols"])


def option_b(k):
    """Block 3 with its schedule as step 4 drew it, and the piles table in the free room under it; the key keeps 140 mm
    and holds the plan alone (Q1's A)."""
    sch_svg, sch = s4.block(s4.style(), k + ".sch", "schedule", full=True)
    o = Out()
    y0 = sch["top"] + sch["h"] + 6.0
    o.t(EDGE, y0 + HT, "PILES OF TYPE " + N(TYPE), HT, "start", bold=True)
    t0 = y0 + HT + 2.5
    rows_max = int((B3_H - EDGE - t0 - LINE - 0.6) // LINE)
    h, used, per = table(o, k, EDGE, t0, rows_max)
    bottom = t0 + h + EDGE
    assert bottom <= B3_H, (bottom, B3_H)
    col_w = sum(w for _, w in COLS)
    cap = rows_max * int((B3_W - 2 * EDGE + TBL_GAP) // (col_w + TBL_GAP))
    svg = (f'<svg viewBox="-2 -2 {B3_W + 4:.2f} {B3_H + 4:.2f}" role="img" aria-label="Q3 option B">'
           + inner(sch_svg) + "".join(x for x, _ in o.items) + "</svg>")
    return svg, dict(sch=sch, free=B3_H - bottom, cols=used, per=per, rows_max=rows_max, cap=cap)


def follow_html():
    ka, kb = "s7.Q3A", "s7.Q3B"
    a_svg, a = option_a(ka)
    b_svg, b = option_b(kb)
    cards = [
        f'<div class="recd" id="Q3-A"><h4>أ. تكبر كتلة المفتاح {sp(f"{ka}.grow", GROW)} مم من فراغ الملاحظات <span class="rec">(موصى به)</span></h4>'
        f'<p>الملاحظات {sp(f"{ka}.nh0", s6.BLOCK_H)} {RARR} {sp(f"{ka}.nh", NOTES_H)} مم (تشغل {sp(f"{ka}.nu", math.ceil(a["notes"]["h"]))} مم)، '
        f'ومفتاح الخوازيق {sp(f"{ka}.kh0", BLOCK_H)} {RARR} {sp(f"{ka}.kh", KEY_H)} مم: المسقط بمقياس {N("1:", "span")}{sp(f"{ka}.scale", a["key"]["scale"])} '
        f'وتحته الجدول في {sp(f"{ka}.cols", a["key"]["cols"])} عمودين من {sp(f"{ka}.per", a["key"]["per"])} صفًّا. لا يتحرك شيء آخر في اللوحة.</p>'
        f'<p class="pro"><b>السبب:</b> المسقط وجدوله في كتلة واحدة يُقرآن معًا، والملاحظات تتسع لما فيها؛ والفراغ '
        f'{sp(f"{ka}.free", NOTES_FREE)} مم تحت الملاحظات مقيس في <cite>#660</cite>.</p>'
        f'<p class="con">ضد: لا يبقى فراغ: نوع بأكثر من {sp(f"{ka}.cap", a["cap"])} خازوقًا لا يدخل جدوله، ويبقى في الملاحظات '
        f'{sp(f"{ka}.nfree", math.floor(a["notes"]["free"]))} مم فقط.</p>'
        f'<p class="spec">المصدر: <cite>توصية هذه الجلسة؛ القياسات من النموذج ومن <code>#660</code></cite></p>'
        f'<div class="fig">{a_svg}</div></div>',
        f'<div id="Q3-B"><h4>ب. الجدول في الكتلة الثالثة تحت جدول الأسياخ</h4>'
        f'<p>كتلة المفتاح تبقى {sp(f"{kb}.kh", BLOCK_H)} مم وفيها المسقط وحده (الخيار أ في {N("Q1", "span")})، '
        f'والجدول ينزل إلى فراغ الكتلة الثالثة ({sp(f"{kb}.w", B3_W)} {TIMES} {sp(f"{kb}.h", B3_H)} مم) تحت جدول الأسياخ: '
        f'{sp(f"{kb}.cols", b["cols"])} عمود من {sp(f"{kb}.per", b["per"])} صفًّا، ويبقى تحته {sp(f"{kb}.free", math.floor(b["free"]))} مم.</p>'
        f'<p class="con">ضد: الجدول بعيد عن مسقطه، في عمود آخر من اللوحة؛ لكنه يتسع لـ{sp(f"{kb}.cap", b["cap"])} خازوقًا.</p>'
        f'<div class="fig">{b_svg}</div></div>',
    ]
    words = (f'إجابتك في {N("Q1", "span")}: «ج: المسقط والجدول معًا»؛ وهما يحتاجان {sp("s7.f.need", math.ceil(C_INFO["h"]))} مم '
             f'والكتلة {sp("s7.f.blk", BLOCK_H)} مم، فيزيدان {sp("s7.f.grow", GROW)} مم. من أين تأتي؟')
    lines = [f"{ka} (rec): notes {NOTES_H:g} (used {a['notes']['h']:.1f}, free {a['notes']['free']:.1f}), key {KEY_H:g} "
             f"(used {a['key']['h']:.1f}, free {a['key']['free']:.1f}), table cap {a['cap']}",
             f"{kb}: schedule top {b['sch']['top']:.1f} h {b['sch']['h']:.1f}; table {b['cols']}x{b['per']}, "
             f"rows max {b['rows_max']}, cap {b['cap']}, free under {b['free']:.1f}"]
    return (f'<section class="band" id="Q3" style="padding-top:0"><div class="wrap"><h2>{N("Q3", "span")}: من أين تأتي المساحة</h2>'
            f'<p>{words}</p><div class="opt">{"".join(cards)}</div></div></section>'), lines


RARR = chr(0x2192)


page = open(os.path.join(HERE, "template.html"), encoding="utf-8").read()
blocks, report, ALL = [], [], {}
for q, name, opts in QUESTIONS:
    b, ls, infos = question_html(q, name, opts)
    blocks.append(b)
    report += ls
    ALL[q] = infos
# What the questions rest on, asserted: the recommended plan fits at a true scale with every mark written; the table
# alone fits P1 but caps the type; both together do not fit; the whole project's plan drops every mark.
assert ALL["Q1"]["A"]["over_h"] == 0 and ALL["Q1"]["A"]["labelled"] == len(PILES)
assert ALL["Q1"]["B"]["over_h"] == 0 and ALL["Q1"]["C"]["over_h"] > 0
assert ALL["Q2"]["B"]["labelled"] == 0 and ALL["Q2"]["B"]["scale"] > ALL["Q2"]["A"]["scale"]
fb, fl = follow_html()
blocks.append(fb)
report += fl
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
