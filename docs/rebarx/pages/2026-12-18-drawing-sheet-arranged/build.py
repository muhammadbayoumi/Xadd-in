"""The drawing's sheets as the owner arranged them, and what that leaves open (RebarX, #660, study #610 step 11).

    python -I build.py [<repo> [index.html]]

Step 10's answers (#660 issuecomment-7834487602):

    Q1 «فى الصفحة الاولى حط الجدول تحت plan واعمل centre للمحتوى فى الصفحة الثانية notes مكانها مضبوط و sections
        تكبر بحيث يبقى 3 تحت بعض واخر حاجة الجدول و شكل الاسياخ يكون ضمن جدول bbs»
    Q2 «اوافق على الموصى وايضا اريد اضافة سكشن يوضح قاعدة الخازوق بالمثل»

This page draws both sheets of P1 that way: sheet 1, the plan with the coordinates table under it, centred; sheet 2,
the elevation, the three sections enlarged to 1:10 (the next scale up from 1:20 in ISO 5455's series) and stacked, the
section through the pile cap at 1:20 (step 10's), the notes in the right column, and the BBS with the shapes in it.
What is asked:

    Q1 where the BBS stands on sheet 2: last in the right column, under the notes; or last under the sections in the
       middle column, going to sheet 3 when it does not fit there;
    Q2 how a bar's shape sits in the BBS: a small sketch in a column of its own on each row; or the shape code on the
       row and one sketch per code in a band at the table's foot.

The elevation is drawn as step 2 drew it; the cap is added to it by the code need (#788), as step 10 drew it. Every
number comes from tools/rebarx/pile_model.py (P1, example-p1-whole-mm, at the pinned commit) through the earlier
builders; the cap's three values are step 10's inputs. The step-10 builder is imported, with steps 9 to 1 under it.
The option keys are prefixed `s11.`.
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
STEP10 = os.path.join(REPO, "docs", "rebarx", "pages", "2026-12-18-drawing-sheet-by-sheet")

_argv, _stdout = sys.argv, sys.stdout
with tempfile.TemporaryDirectory() as scratch:
    sys.argv = [os.path.join(STEP10, "build.py"), REPO, os.path.join(scratch, "rebarx-610-step10-index.html")]
    sys.stdout = open(os.devnull, "w", encoding="utf-8")
    _spec = importlib.util.spec_from_file_location("step10", os.path.join(STEP10, "build.py"))
    s10 = importlib.util.module_from_spec(_spec)
    sys.modules["step10"] = s10
    _spec.loader.exec_module(s10)
sys.stdout.close()
sys.argv, sys.stdout = _argv, _stdout
s9, s8, s7, s6, s5, s4, s3, s2, s1 = s10.s9, s10.s8, s10.s7, s10.s6, s10.s5, s10.s4, s10.s3, s10.s2, s10.s1
S, N, f, Out, width = s2.S, s2.N, s2.f, s2.Out, s2.width
DOT, EN_DASH = s2.DOT, s2.EN_DASH
up, Sheet, title = s9.up, s9.Sheet, s9.title
BORDER, IN_H, TITLE_H, EDGE = s9.BORDER, s9.IN_H, s9.TITLE_H, s9.EDGE
X_ELEV, X_MID, X_RIGHT = s9.X_ELEV, s9.X_MID, s9.X_RIGHT
ELEV_W, MID_W, RIGHT_W = s9.ELEV_W, s9.MID_W, s9.RIGHT_W
IN_W = ELEV_W + MID_W + RIGHT_W
H, HT = s9.H, s9.HT
HS = s10.HS
RIGHT_ROOM = IN_H - TITLE_H
P = s9.P1

# ---- sheet 1: the plan, the coordinates table under it, centred -----------------------------------------------------

TBL_F = s2.ISO_SERIES[s2.ISO_SERIES.index(H) + 1] / H       # the table enlarged so its text is 5 mm, ISO 3098's next size
LEFT_W = X_RIGHT - BORDER                                  # the room left of the title block's column (560 mm)
assert abs(TBL_F * H - 5.0) < 1e-9 and LEFT_W == 560.0


def coords_table(k):
    """The coordinates table on its own, as step 7 draws it (two columns), cut to what it uses; its size on the sheet is
    TBL_F times that."""
    n = len(s7.PILES)
    rows = math.ceil(n / 2)
    bh = s7.TOP + s7.EDGE + s7.LINE + 0.6 + rows * s7.LINE + 0.1         # room for exactly `rows` rows a column
    svg, info = s9.table_part(f"{k}.tb", s7.PILES, bh)
    assert info["cols"] == 2 and info["per"] == rows, info
    col_w = sum(w for _, w in s7.COLS)
    w = 2 * s7.EDGE + 2 * col_w + s7.TBL_GAP
    return svg, w, info["h"]


def coords_plan(k, room_h):
    """The plan alone at the largest ISO 5455 scale that fits the room, cut to what it uses."""
    saved = s7.BLOCK_W
    try:
        s7.BLOCK_W = LEFT_W
        _, probe = s7.block(dict(s7.REC, holds="plan"), f"{k}.pprobe", "probe", bh=room_h)
        w = s7.EDGE + probe["pw"] + s7.GAP + probe["side_w"] + s7.EDGE
        s7.BLOCK_W = w
        svg, info = s7.block(dict(s7.REC, holds="plan"), f"{k}.plan", "Pile key plan", bh=info_h(probe))
    finally:
        s7.BLOCK_W = saved
    assert info["scale"] == probe["scale"]
    return svg, w, info


def info_h(probe):
    return probe["h"]


def sheet_one(k, of):
    """The owner's comments on step 11's page (2026-12-18): «سيب المساحة فوق الجدول دا فاضية», anchored on sheet 1's
    title block, so the column above it stays empty; and «الجدول يفصل عن plan ويغير scale بتاعه ويكون تحت», so the
    table is its own part, enlarged, under the plan. Both are centred in the room left of the title block's column."""
    sh = Sheet(f"{k}.1", 1, of)
    tsvg, tw, th = coords_table(k)
    TW, TH = tw * TBL_F, th * TBL_F
    GAP_V = 10.0                                                 # mm between the plan and the table (the session's own)
    psvg, pw, pinfo = coords_plan(k, IN_H - TH - GAP_V - 20.0)
    ph = pinfo["h"]
    total = ph + GAP_V + TH
    y = BORDER + (IN_H - total) / 2
    xp, xt = BORDER + (LEFT_W - pw) / 2, BORDER + (LEFT_W - TW) / 2
    assert xp >= BORDER and xt >= BORDER and xp + pw <= X_RIGHT and xt + TW <= X_RIGHT and y >= BORDER
    sh.gap("right", X_RIGHT, BORDER, RIGHT_W, NOTES_Y - BORDER)
    notes(sh)
    sh.put("Pile key: plan", xp, y, pw, ph, psvg)
    ty = y + ph + GAP_V
    head = re.match(r'<svg viewBox="[^"]*"', tsvg)
    sh.blocks.append(("Pile key: table", xt, ty, TW, TH))
    sh.o.g(f'<svg x="{f(xt)}" y="{f(ty)}" width="{f(TW)}" height="{f(TH)}" viewBox="0 0 {f(tw)} {f(th)}"' + tsvg[head.end():])
    sh.o.g(f'<rect x="{f(xt)}" y="{f(ty)}" width="{f(TW)}" height="{f(TH)}" class="sblk"/>')
    sh.put("Title block", X_RIGHT, BORDER + RIGHT_ROOM, RIGHT_W, TITLE_H, title(f"{k}.1.ttl", 1, of))
    return sh, dict(scale=pinfo["scale"], w=pw, h=ph, tw=TW, th=TH)


# ---- sheet 2's parts ------------------------------------------------------------------------------------------------

SEC_SCALE = 10.0
assert SEC_SCALE in s7.ISO_5455 and s7.ISO_5455.index(SEC_SCALE) == s7.ISO_5455.index(s3.REC["scale"]) - 1


def sections(k):
    """The three cuts of step 3, each drawn by its own `unit` at 1:10, one under another."""
    st = dict(s3.REC, scale=SEC_SCALE)
    o = Out()
    y = 0.0
    widest = 0.0
    for i, c in enumerate(s3.CUTS_CHANGE):
        u = Out()
        w, bottom = s3.unit(u, c, i, s3.EDGE, st, f"{k}.u{i}")
        o.g(f'<g transform="translate(0 {f(y)})">' + "".join(x for x, _ in u.items) + "</g>")
        widest = max(widest, w + 2 * s3.EDGE)
        y += bottom + s3.EDGE + 2.0
    assert widest <= MID_W, widest
    svg = f'<svg viewBox="0 0 {f(widest)} {f(y)}" role="img" aria-label="Sections">' + "".join(x for x, _ in o.items) + "</svg>"
    return svg, y, widest


SEC_SVG, SEC_H, SEC_W = sections("s11.sec")
SEC_HB = up(SEC_H)

# The section through the pile cap: step 10's detail, the cap drawn one pile diameter each side. The owner (2026-12-18):
# «انقل هذا section كاملا فوق السكاشن الثلاثة»: it stands over the three sections in the middle column, so the pile
# drawn under the cut-off is cut to 300 mm, the stub that lets the cap and the three sections share the column's 574 mm.
CAP_BELOW = 300.0
_saved = (s10.CAP_HALF, s10.BELOW)
s10.CAP_HALF, s10.BELOW = s10.D, CAP_BELOW
CAP_SVG = s10.cap_detail("s11.cap", True, "Section through the pile cap")
s10.CAP_HALF, s10.BELOW = _saved
_vb = [float(v) for v in CAP_SVG.split('viewBox="', 1)[1].split('"', 1)[0].split()]
CAP_W, CAP_H = _vb[2], _vb[3]
assert CAP_W <= RIGHT_W, CAP_W
CAP_HB = up(CAP_H)

# ---- the BBS with the shapes in it ----------------------------------------------------------------------------------

BARS = s4.BARS
SK_W, SK_H = 30.0, 9.0          # a row's sketch, mm, not to scale (the session's own)
HL = s8.HL                      # 2.5 mm: a sketch's letters, the next size down (step 8's)


def mini(o, x, y, b):
    """A small sketch of the bar's shape in a cell at (x, y), SK_W x SK_H, its dimension letters at 2.5 mm."""
    cy = y + SK_H / 2
    if b["role"] == "longitudinal":
        o.g(f'<path d="M{f(x + 2)} {f(cy + 1)}H{f(x + SK_W - 2)}" class="bar" stroke-width="0.5"/>')
        o.t(x + SK_W / 2, cy - 0.6, "A", HL, "middle", "dimt")
    elif b["role"] == "spiral":
        # As step 5 draws shape 77: the near half of each turn solid, the far half dashed; A across it, B a pitch.
        r, x0, turns = SK_H * 0.30, x + 6.0, 4
        p = (SK_W - 8.0) / (turns + 0.5)
        near = "".join(f'M{f(x0 + i * p)} {f(cy - r + 0.8)}L{f(x0 + i * p + p / 2)} {f(cy + r + 0.8)}' for i in range(turns + 1))
        far = "".join(f'M{f(x0 + i * p + p / 2)} {f(cy + r + 0.8)}L{f(x0 + (i + 1) * p)} {f(cy - r + 0.8)}' for i in range(turns))
        o.g(f'<path d="{near}" class="sp" stroke-width="0.4"/><path d="{far}" class="spb" stroke-width="0.3"/>')
        o.t(x + 2.5, cy + 1.7, "A", HL, "middle", "dimt")
        o.t(x0 + p / 2, cy - r - 0.2, "B", HL, "middle", "dimt")
    else:
        rr = SK_H * 0.38
        # The ring's dimensions wait for its shape code (step 4's note), so it carries no letter.
        o.g(f'<circle cx="{f(x + SK_W / 2)}" cy="{f(cy)}" r="{f(rr)}" class="ring" fill="none" stroke-width="0.45"/>')


def bbs(k, how):
    """The schedule of step 4 (its columns, with the owner's answers) with the shapes in it: `how` is "row" (a SHAPE
    column, a sketch on each row) or "foot" (one sketch per shape code in a band under the rows)."""
    o = Out()
    cols = list(s4.COLS_CODE)
    mm = s4.MODE[s4.REC["rounding"]]
    rows = [[s4.cell(c, b, k, mm) for c, _ in cols] for b in BARS]
    widths = []
    for i, (name, _) in enumerate(cols):
        w = max([width(line, H) * 1.08 for line in s4.header(name)] + [width(r[i], H) for r in rows if r[i]])
        widths.append(w + 2 * s4.PAD)
    si = [c for c, _ in cols].index("Shape code") + 1
    if how == "row":
        cols.insert(si, ("Shape", "sketch"))
        widths.insert(si, SK_W + 2 * s4.PAD)
        for r in rows:
            r.insert(si, None)
    rh = max(s4.RH, SK_H + 1.0) if how == "row" else s4.RH
    x0, y0 = EDGE, EDGE + HT + 2.5
    o.t(EDGE, EDGE + HT, "BAR SCHEDULE", HT, "start", bold=True)
    W = sum(widths)
    hh = s4.HH
    body = hh + len(rows) * rh
    codes = []
    for b in BARS:
        key = b["code"] or "ring"
        if key not in [c for c, _ in codes]:
            codes.append((key, b))
    foot = (SK_H + 2 * s4.PAD + 1.6 * H + 2.5) if how == "foot" else 0.0
    o.g(f'<rect x="{f(x0)}" y="{f(y0)}" width="{f(W)}" height="{f(body + foot)}" class="tbl"/>')
    o.g(f'<path d="M{f(x0)} {f(y0 + hh)}H{f(x0 + W)}" class="tln" stroke-width="0.35"/>')
    for r in range(1, len(rows) + (1 if foot else 0)):
        o.g(f'<path d="M{f(x0)} {f(y0 + hh + r * rh)}H{f(x0 + W)}" class="{"tln" if r == len(rows) else "tfa"}" stroke-width="{0.35 if r == len(rows) else 0.15}"/>')
    x = x0
    for i, (name, align) in enumerate(cols):
        if i:
            o.g(f'<path d="M{f(x)} {f(y0)}V{f(y0 + body)}" class="tfa" stroke-width="0.15"/>')
        l1, l2 = s4.header(name)
        o.t(x + widths[i] / 2, y0 + 0.75 + H, html.escape(l1), H, "middle", bold=True)
        if l2:
            o.t(x + widths[i] / 2, y0 + 0.75 + 2.45 * H, html.escape(l2), H, "middle", bold=True)
        for j, (r, b) in enumerate(zip(rows, BARS)):
            ry = y0 + hh + j * rh
            if align == "sketch":
                mini(o, x + s4.PAD, ry + (rh - SK_H) / 2, b)
                continue
            c = r[i]
            if not c:
                continue
            yb = ry + rh / 2 + 0.35 * H
            if align == "num":
                o.t(x + widths[i] - s4.PAD, yb, c, H, "end")
            else:
                o.t(x + s4.PAD, yb, c, H, "start")
        x += widths[i]
    if foot:
        fy = y0 + body
        cw = W / len(codes)
        for n, (code, b) in enumerate(codes):
            cx = x0 + n * cw
            if n:
                o.g(f'<path d="M{f(cx)} {f(fy)}V{f(fy + foot)}" class="tfa" stroke-width="0.15"/>')
            o.t(cx + s4.PAD, fy + 1.3 * H, ("SHAPE CODE " + N(code)) if b["code"] else "RING", H, "start", bold=True)
            mini(o, cx + s4.PAD, fy + 1.6 * H + 2.5, b)
    y = y0 + body + foot + 1.6 * H
    o.t(x0, y, f'Lengths, A and B in mm; C of shape {N("77")} in turns; mass in kg. Shapes not to scale.', H, "start", "mut")
    y += s4.GAP_T
    o.t(x0, y + HT, "MASS BY SIZE", HT, "start", bold=True)
    srows = [["T" + S(f"bbs.size.{sz:g}", sz), S(f"{k}.size.{sz:g}", mm["size"][sz], mm["d"])] for sz in mm["sizes"]]
    stot = ["Total", S(f"{k}.total", mm["total"], mm["d"])]
    # The owner (2026-12-18): «عرض هذا الجدول يساوى عرض الجدول bar schedule»: the mass table is as wide as the
    # schedule; its columns share the extra width as padding (step 4's table draws to its content).
    mcols = [("Type and size", "txt"), ("Mass", "num")]
    w0, _ = s4.table(Out(), 0.0, 0.0, mcols, srows, stot)
    saved_pad = s4.PAD
    try:
        s4.PAD = saved_pad + (W - w0) / (2 * len(mcols))
        mw, sh_ = s4.table(o, x0, y + HT + 2.5, mcols, srows, stot)
    finally:
        s4.PAD = saved_pad
    assert abs(mw - W) < 1e-6, (mw, W)
    h = y + HT + 2.5 + sh_ + EDGE
    w = W + 2 * EDGE
    svg = f'<svg viewBox="0 0 {f(w)} {f(h)}" role="img" aria-label="Bar schedule, shapes {how}">' + "".join(x for x, _ in o.items) + "</svg>"
    return svg, w, h, rh


BBS = {how: bbs(f"s11.bbs.{how}", how) for how in ("row", "foot")}
for _how, (_svg, _w, _h, _rh) in BBS.items():
    assert _w <= RIGHT_W, (_how, _w)          # the BBS is narrow enough for either column

# ---- sheet 2 and the BBS's place ------------------------------------------------------------------------------------

NOTES_H = HS["Notes"]
NOTES_Y = BORDER + RIGHT_ROOM - NOTES_H     # the owner's comment (2026-12-18): «notes هتبان فى كل الصفح فى نفس المكان»:
                                            # on every sheet the notes stand on the title block, in the same place


def notes(sh):
    sh.put("Notes", X_RIGHT, NOTES_Y, RIGHT_W, NOTES_H, P["Notes"][0])


SHEET3 = {}


def sheet_two(k, place, how):
    """place: "right" (the BBS at the top of the right column) or "mid" (the BBS on sheet 3, a line on sheet 2 saying
    so). The middle column holds the cap section over the three sections, centred (the owner's comments of 2026-12-18)."""
    bsvg, bw, bh, _ = BBS[how]
    bhb = up(bh)
    STACK_GAP = 2.0                                            # mm between the cap section and the sections
    stack_h = CAP_H + STACK_GAP + SEC_H
    mid_left = IN_H - stack_h
    assert mid_left >= 0.0, stack_h
    right_left = RIGHT_ROOM - NOTES_H
    fits = place == "right" and bhb <= right_left
    of = 2 if fits else 3
    sh = Sheet(f"{k}.2", 2, of)
    sh.put("Elevation", X_ELEV, BORDER, ELEV_W, IN_H, ELEV_SVG)
    y0 = BORDER + mid_left / 2
    sh.put("Cap section", X_MID + (MID_W - CAP_W) / 2, y0, CAP_W, CAP_H, CAP_SVG)
    sh.put("Sections", X_MID + (MID_W - SEC_W) / 2, y0 + CAP_H + STACK_GAP, SEC_W, SEC_H, SEC_SVG)
    sh.o.g(f'<rect x="{f(X_MID)}" y="{f(BORDER)}" width="{f(MID_W)}" height="{f(IN_H)}" class="sblk"/>')
    y_mid = BORDER + IN_H
    notes(sh)
    y_right = BORDER
    out = [sh]
    if fits:
        sh.put("Bar schedule", X_RIGHT, y_right, RIGHT_W, bhb, bsvg)
        y_right += bhb
    else:
        hs = up(HT + 2 * EDGE + 2)
        sh.see("Bar schedule", X_RIGHT, y_right, RIGHT_W, hs, 3)
        y_right += hs
        # The owner (2026-12-18): «استغل مساحة الصفحة الثالثة كلها باستثناء الجزء 379 فوق جدول اسم اللوحة»: the BBS
        # is enlarged to fill the sheet left of the title block's column, which keeps its free room and the notes.
        s3_ = Sheet(f"{k}.3", 3, of)
        k3 = min(LEFT_W / bw, IN_H / bh)
        W3, H3 = bw * k3, bh * k3
        x3, y3 = BORDER + (LEFT_W - W3) / 2, BORDER + (IN_H - H3) / 2
        head = re.match(r'<svg viewBox="[^"]*"', bsvg)
        s3_.blocks.append(("Bar schedule", x3, y3, W3, H3))
        s3_.o.g(f'<svg x="{f(x3)}" y="{f(y3)}" width="{f(W3)}" height="{f(H3)}" viewBox="0 0 {f(bw)} {f(bh)}"' + bsvg[head.end():])
        s3_.o.g(f'<rect x="{f(x3)}" y="{f(y3)}" width="{f(W3)}" height="{f(H3)}" class="sblk"/>')
        s3_.gap("right", X_RIGHT, BORDER, RIGHT_W, NOTES_Y - BORDER)
        SHEET3[k] = (k3, k3 * H)
        notes(s3_)
        s3_.put("Title block", X_RIGHT, BORDER + RIGHT_ROOM, RIGHT_W, TITLE_H, title(f"{k}.3.ttl", 3, of))
        out.append(s3_)
    mid_free, right_free = BORDER + IN_H - y_mid, NOTES_Y - y_right
    assert right_free >= -1e-9, (k, right_free)
    sh.gap("right", X_RIGHT, y_right, RIGHT_W, right_free)
    sh.put("Title block", X_RIGHT, BORDER + RIGHT_ROOM, RIGHT_W, TITLE_H, title(f"{k}.2.ttl", 2, of))
    return out, dict(sheets=of, fits=fits, bbs_h=bhb, mid_left=mid_left, right_left=right_left,
                     mid_free=mid_free, right_free=right_free)


# The owner's comment on step 11's page (2026-12-18), anchored on sheet 2: «دا الحجم الى شكله طبيعى للخازوق اريد تعديل
# elevation ليناسب هذا الحجم». The elevation's pile is drawn as wide as in the cap section, D at 1:20 across; down, the
# cage keeps step 1's 524 mm (not to scale), so the cage is ROOM / ELEV_PILE_W times its width instead of step 1's 4.
ELEV_PILE_W = s10.D / s10.SC                     # 60 mm
# The owner's comment (2026-12-18): «اظهر هذا الجزء بدون التفاصيل الدقيقة فى elevation وحط عليه مربع خفيف حاوطه بمربع
# وسميه Detail 1». The cap is shown in the elevation as an outline only, in the band step 10 measured for it at the top
# (CAP_BAND), named DETAIL 1, the name the cap section now carries.
_saved = (s2.PILE_W, s2.SW, s2.TOP, s2.ROOM, s2.SU)
s2.PILE_W, s2.SW = ELEV_PILE_W, ELEV_PILE_W / s10.D
s2.TOP, s2.ROOM = s2.TOP + s10.CAP_BAND, s10.ROOM_CAP
s2.SU = s2.ROOM / s2.G["cage"]
_elev, _lay, _over = s2.svg_full(s2.REC, "s11.el", "Elevation")
_su, _top, _sw = s2.SU, s2.TOP, s2.SW
s2.PILE_W, s2.SW, s2.TOP, s2.ROOM, s2.SU = _saved
assert not _over
ELEV_TALL = s10.ROOM_CAP / ELEV_PILE_W
MINUS = s2.MINUS
DETAIL = "DETAIL " + N("1")


def _cap_in_elevation(elev):
    """The owner's second comment on this part (2026-12-18): «شكل هذا الجزء يجب ان يظهر فيه بعض التفاصيل المهمة دخول
    الاسياخ فيه الامناسيب وشيل المربع المحاوط». The cap keeps its outline, the bars are drawn going up into it (40Ø
    above the cut-off), its two levels are written on it, and the box is gone; a tag names DETAIL 1."""
    under, over = Out(), Out()
    cx = (_lay["L"] + _lay["R"]) / 2
    yl = lambda lv_m: _top + (s10.CUT_OFF - lv_m) * 1000.0 * _su          # a level, m, to paper y
    y_cap, y_sof, y_cut = yl(s10.CAP_TOP), yl(s10.SOFFIT), yl(s10.CUT_OFF)
    y_end = y_cut - s10.PROJ * _su
    # The owner (2026-12-18): «عرض pile cap مش عاوز العرض الحقيقى حط خط قطع ... شبه سيكشن الى فى اقصى اليمين»: the cap
    # is not drawn to its width; it stops, with break lines like the cap section's, as far out as its levels need.
    lab = max(width(n + " " + MINUS + f"{abs(v):.3f}", H) for n, v in (("CAP TOP", s10.CAP_TOP), ("SOFFIT", s10.SOFFIT)))
    hw = (_lay["R"] - _lay["L"]) / 2 + lab + 8.0
    assert hw < s10.CAP_HALF * _sw, (hw, s10.CAP_HALF * _sw)
    assert y_cap >= 3.0 and abs(y_cut - _top) < 1e-9, (y_cap, y_cut, _top)
    under.g(f'<rect x="{f(cx - hw)}" y="{f(y_cap)}" width="{f(2 * hw)}" height="{f(y_sof - y_cap)}" class="conc" stroke="none"/>'
            f'<path d="M{f(cx - hw)} {f(y_cap)}H{f(cx + hw)}M{f(cx - hw)} {f(y_sof)}H{f(cx + hw)}" class="conc" fill="none"/>')
    for side in (-1, 1):                                       # break lines, drawn as step 10's cap section draws them
        x = cx + side * hw
        over.g(f'<path d="M{f(x)} {f(y_cap - 3)}v{f((y_sof - y_cap) / 2 - 2)}l{f(-2 * side)} 2l{f(4 * side)} 2l{f(-2 * side)} 2'
               f'V{f(y_sof + 3)}" class="brk" fill="none"/>')
    # the bars: every bar line that starts at the cut-off goes on up into the cap
    bars = re.findall(r'<line x1="([-\d.]+)" y1="([-\d.]+)" x2="([-\d.]+)" y2="[-\d.]+" class="bar" stroke-width="([\d.]+)"/>', elev)
    tops = sorted({(x1, w) for x1, y1, x2, w in bars if x1 == x2 and abs(float(y1) - y_cut) < 0.01})
    assert tops, "no bar starts at the cut-off"
    for x, w in tops:
        over.g(f'<line x1="{x}" y1="{f(y_end)}" x2="{x}" y2="{f(y_cut)}" class="bar" stroke-width="{w}"/>')
    # the levels, on the cap's left part, clear of the pile
    xl = cx - hw + 2.0
    room = hw - (_lay["R"] - _lay["L"]) / 2 - 4.0               # the cap's left part, less 2 mm each side
    # CAP TOP on the left part; SOFFIT on the right part, since the soffit is only the embedment (75 mm) under the
    # cut-off and the elevation's CUT-OFF level is written on the left
    xr = cx + hw - 2.0
    for key, lv, name, dy, side in (("top", s10.CAP_TOP, "CAP TOP", H + 1.5, -1), ("sof", s10.SOFFIT, "SOFFIT", -1.2, 1)):
        y = yl(lv)
        txt = name + " " + S(f"s11.el.lv.{key}", lv, 3)
        assert width(name + " " + MINUS + f"{abs(lv):.3f}", H) <= room, (name, room)
        xm = xl + 1.6 if side < 0 else xr - 1.6
        over.g(f'<path d="M{f(xm)} {f(y)}l-1.6 {f(-2.4 if dy < 0 else 2.4)}h3.2z" class="lvl"/>')
        over.t(xl + 4.0 if side < 0 else xr - 4.0, y + dy, txt, H, "start" if side < 0 else "end")
    assert 1.1 * width("SEE DETAIL 1", H) <= room
    over.t(cx + (_lay["R"] - _lay["L"]) / 2 + 2.0 + room / 2, (y_cap + y_sof) / 2 + H / 2, "SEE " + DETAIL, H, "middle", bold=True)
    body = "".join(x for x, _ in over.items)
    i = elev.index('class="blk"/>') + len('class="blk"/>')
    return elev[:i] + "".join(x for x, _ in under.items) + elev[i: elev.rindex("</svg>")] + body + "</svg>"


ELEV_SVG = _cap_in_elevation(_elev)
CAP_SVG = CAP_SVG.replace("DETAIL AT THE PILE HEAD ", DETAIL + " (PILE HEAD) ", 1)


s9.SHORT.update({"Cap section": "DETAIL 1"})

REC_PLACE, REC_HOW = "right", "row"
CASES = {
    "Q1": {"A": ("right", REC_HOW), "B": ("mid", REC_HOW)},
    "Q2": {"A": (REC_PLACE, "row"), "B": (REC_PLACE, "foot")},
}
BUILT = {}
for q, opts in CASES.items():
    for L, (place, how) in opts.items():
        k = f"s11.{q}{L}"
        sheets2, info = sheet_two(k, place, how)
        one, i1 = sheet_one(k, info["sheets"])
        BUILT[(q, L)] = ([one] + sheets2, dict(info, c_scale=i1["scale"], rh=BBS[how][3]))

A1, B1 = BUILT[("Q1", "A")][1], BUILT[("Q1", "B")][1]
assert A1["sheets"] == 2 and B1["sheets"] == 3, (A1, B1)
assert BUILT[("Q2", "A")][1]["fits"] and BUILT[("Q2", "B")][1]["fits"]

# ---- the page -------------------------------------------------------------------------------------------------------

LETTER_AR = {"A": "أ", "B": "ب"}


def sp(key, value, digits=0):
    return S(key, value, digits, "span")


def sh_no(n):
    return S(f"s11.sheet.{n}", n, 0, "span")


def words(q, L, k, info):
    W = {
        ("Q1", "A"): lambda: (
            f'الـBBS أعلى العمود الأيمن ({sp(f"{k}.bh", info["bbs_h"])} مم، والمتاح {sp(f"{k}.rl", info["right_left"])})، ثم '
            f'{sp(f"{k}.rf", info["right_free"])} مم فارغة، ثم الملاحظات على جدول العنوان كما في كل لوحة. العمود الأوسط: قطاع القاعدة '
            f'({sp(f"{k}.ch", CAP_H, 1)} مم) فوق القطاعات الثلاثة بمقياس {N("1:", "span")}{sp(f"{k}.sc", SEC_SCALE)} '
            f'({sp(f"{k}.sh", SEC_H, 1)} مم)، في وسطه (تعليقاتك). <b>لوحتان</b> لـ{N("P1", "span")}.',
            f'كل ما يخص القفص في اللوحة {sh_no(2)}، والعمود الأوسط لا يبقى فيه إلا {sp(f"{k}.ml", info["mid_left"])} مم.',
            f'توصية هذه الجلسة؛ {N("1:", "span")}{sp(f"{k}.sc3", SEC_SCALE)} هو المقياس التالي بعد {N("1:", "span")}{sp(f"{k}.sc0", s3.REC["scale"])} في سلسلة {N("ISO 5455", "span")}',
            None),
        ("Q1", "B"): lambda: (
            f'الـBBS في <b>لوحة {sh_no(3)}</b> مكبّرًا يملؤها، وفي اللوحة {sh_no(2)} أعلى العمود الأيمن سطر '
            f'«{N("BAR SCHEDULE: SEE SHEET 3", "span")}». العمود الأوسط كما في أ.',
            None, None,
            f'ضد: ثلاث لوحات لـ{N("P1", "span")}؛ ويبقى في العمود الأيمن من اللوحة {sh_no(2)} '
            f'{sp(f"{k}.rf", info["right_free"])} مم فارغة.'),
        ("Q2", "A"): lambda: (
            f'عمود «{N("Shape", "span")}» بعد رمز الشكل، وفي كل صف رسم صغير للسيخ ({sp(f"{k}.skw", SK_W)} {s2.TIMES} {sp(f"{k}.skh", SK_H)} مم، '
            f'بغير مقياس) عليه حروف أبعاده؛ وقيم A وB وC في أعمدتها كما هي. يصير الصف {sp(f"{k}.rh", info["rh"], 1)} مم '
            f'بدل {sp(f"{k}.rh0", s4.RH, 1)}، والجدول كله {sp(f"{k}.bh", info["bbs_h"])} مم.',
            'من يقرأ الصف يرى شكل السيخ وأبعاده في سطر واحد، وهذا معنى «ضمن جدول bbs».',
            'توصية هذه الجلسة',
            None),
        ("Q2", "B"): lambda: (
            f'الصفوف كما هي ({sp(f"{k}.rh", info["rh"], 1)} مم) برمز الشكل، وفي ذيل الجدول شريط فيه رسم واحد لكل رمز '
            f'({sp(f"{k}.nc", len({b["code"] or "ring" for b in BARS}))} رسوم)؛ الجدول كله {sp(f"{k}.bh", info["bbs_h"])} مم.',
            None, None,
            'ضد: القارئ ينتقل من الصف إلى الذيل ليرى الشكل.'),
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


TITLE = {("Q1", "A"): "الـBBS أعلى العمود الأيمن، مع القطاعات", ("Q1", "B"): "الـBBS في لوحة ثالثة",
         ("Q2", "A"): "رسم صغير في كل صف", ("Q2", "B"): "رمز الشكل في الصف، والرسوم في ذيل الجدول"}
REC = {"Q1": "A", "Q2": "A"}
NAMES = {"Q1": "أين يقف الـBBS في اللوحة الثانية", "Q2": "كيف يكون شكل السيخ ضمن الـBBS"}


def question_html(q):
    cards, lines = [], []
    for L in CASES[q]:
        sheets, info = BUILT[(q, L)]
        k = f"s11.{q}{L}.w"
        rec = REC[q] == L
        if q == "Q1":
            figs = "".join(f'<div class="fig sheet">{s.svg(f"{q} option {L}, sheet {s.no}")}</div>' for s in sheets)
        else:
            figs = f'<div class="fig detail">{BBS[CASES[q][L][1]][0]}</div>'
        tag = ' <span class="rec">(موصى به)</span>' if rec else ""
        cards.append(f'<div class="{"recd" if rec else ""}" id="{q}-{L}"><h4>{LETTER_AR[L]}. {TITLE[(q, L)]}{tag}</h4>'
                     f'{words(q, L, k, info)}{figs}</div>')
        lines.append(f"{q}{L}{' (rec)' if rec else ''}: {info}")
    return (f'<section class="band" id="{q}" style="padding-top:0"><div class="wrap"><h2>{N(q, "span")}: {html.escape(NAMES[q])}</h2>'
            f'<div class="opt">{"".join(cards)}</div></div></section>'), lines


INTRO = (f'لوحات {N("P1", "span")} كما رتّبتها في الخطوة العاشرة (<cite>#660</cite>): في اللوحة {sh_no(1)} المسقط بمقياس '
         f'{N("1:", "span")}{sp("s11.c1", BUILT[("Q1", "A")][1]["c_scale"])} وتحته جدول الإحداثيات منفصلًا ومكبّرًا (نصه {sp("s11.tf", TBL_F * H, 1)} مم)، في وسط ما على يسار جدول العنوان، والعمود فوق جدول العنوان فارغ إلا من الملاحظات، وهي في المكان نفسه في كل لوحة (تعليقاتك على الصفحة)؛ وفي اللوحة {sh_no(2)} '
         f'الواجهة، والقطاعات الثلاثة مكبّرة إلى {N("1:", "span")}{sp("s11.sc", SEC_SCALE)} تحت بعضها، وفوقها قطاع القاعدة '
         f'بمقياس {N("1:", "span")}{sp("s11.cs", s10.SC)} (امتداد الأسياخ {sp("s11.pj", s10.PROJ)} مم كما وافقت، والخازوق تحته {sp("s11.cb", CAP_BELOW)} مم)، والملاحظات في العمود الأيمن. '
         f'الواجهة بعرض الخازوق نفسه في قطاع القاعدة ({sp("s11.pw", ELEV_PILE_W)} مم، أي {N("1:", "span")}{sp("s11.pws", s10.SC)} عرضًا، كما طلبت في تعليقك)، '
         f'وطولها بلا مقياس كما كان ({sp("s11.room", s2.ROOM)} مم)؛ وتُضاف إليها القاعدة كما رسمتها الخطوة العاشرة (<cite>#788</cite>). '
         f'يبقى سؤالان: أين يقف الـBBS، وكيف يكون شكل السيخ ضمنه. المساحات المنقّطة فارغة.')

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
print(f"sections 1:{SEC_SCALE:g} {SEC_H:.1f} x {SEC_W:.1f}; cap section {CAP_W:.1f} x {CAP_H:.1f}; "
      f"bbs row {BBS['row'][1]:.1f} x {BBS['row'][2]:.1f}, foot {BBS['foot'][1]:.1f} x {BBS['foot'][2]:.1f}")
