"""RebarX: sheet 2 of P1 in the agreed frame and blocks, with the bar details of #1230 (2026-12-21).

The blocks stand in a vertical column 150 mm wide, the owner's default (#1106 -7902054322), which leaves the drawing
671 mm. Sheet 2 holds what step 11 settled (#660): the elevation with the cap outline, DETAIL 1 through the cap, and
the three sections at 1:10. #1230 adds, by the owner's words of 2026-12-20:
  - the main bars drawn beside the elevation, on its left (owner 2026-12-21), each with its mark, its count and length, and where its lap is and how
    long («يجب تفريد الحديد الرئيسى ويوضح مكان الوصلة وطولها», «symbol للاسياخ بجانب الخازوق»);
  - the spiral and the ring drawn on their own by the sections («تفريدة لل spiral بحيث تكون فوق section»,
    «وايضا تفريدة للring»), at the sections' own scale (2026-12-21: «sections و التفريد يجب ان يكون بنفس scale»).
At 1:10 the three sections and DETAIL 1 take 573 of the 574 mm, so a detail cannot stand over each section at that
scale; the page draws the two ways that fit:
  A  the details beside each section, the sections kept at 1:10 (recommended; CHOSEN by the owner 2026-12-21,
     «A: بجانبها 1:10», #1230 -7902315526);
  B  the details over each section, the sections at 1:20.

Rev 4 (2026-12-21) builds the owner's first round of output notes on the A1 PDF (#1230 -7903746937): notes 1, 2, 4,
5, 6, 7 and 9 and the rule that no line passes over text, checked on load for every word against every line; option
A only, as chosen. What the notes left open (notes 3, 7's unit, 8 and 10, and the toe's bottom cover) is drawn by
choices.py beside this file.

Rev 5 (2026-12-21) builds the owner's answers on that page (#1230 -7904392836): Q1 B, close levels' labels in one
column with the upper line breaking up; Q3 A, plain bar ends; Q4, the toe's own detail at 1:20 (its bottom cover an
example until #1304), drawn in the two places it can stand: A, beside the head's detail in the top row; S3, on
sheet 3. Rev 6 keeps A, the owner's choice (#1230 -7904580659).

Rev 7 (2026-12-21) builds the owner's second round of output notes (#1230 -7905334065, -7905370459, -7905425590,
-7905486710, -7905520498): the spiral drawn as the real helix; levels' markers in one column on their true levels,
filled in a detail, only the text moving; callouts clear of the cut marks, checked for lines over symbols; one label
form for every bar; real dimension lines on the ring and spiral details. It also redraws the elevation's main bars and
lap and renumbers the elevation's and sections' marks from this page's schedule, which step 11's drawings predated.

Every bar number comes from tools/rebarx/pile_model.py's schedule of the vector "example-p1-whole-mm", the case the
sheet's drawings use; the drawings themselves are step 11's (docs/rebarx/pages/2026-12-18-drawing-sheet-arranged).

usage: python -I build.py <repo> <out.html> [<blocks builder>]
"""
import html
import importlib.util
import io
import json
import math
import os
import re
import sys
import tempfile

REPO, OUT = sys.argv[1], sys.argv[2]
PAGES = os.path.join(REPO, "docs", "rebarx", "pages")
BLOCKS = sys.argv[3] if len(sys.argv) > 3 else os.path.join(PAGES, "2026-12-21-a1-sheet-blocks", "build.py")


def load(name, path, argv):
    saved_argv, saved_out = sys.argv, sys.stdout
    sys.argv, sys.stdout = [path] + argv, io.StringIO()
    try:
        spec = importlib.util.spec_from_file_location(name, path)
        m = importlib.util.module_from_spec(spec)
        sys.modules[name] = m
        spec.loader.exec_module(m)
    finally:
        sys.argv, sys.stdout = saved_argv, saved_out
    return m


with tempfile.TemporaryDirectory() as scratch:
    s11 = load("s11", os.path.join(PAGES, "2026-12-18-drawing-sheet-arranged", "build.py"), [REPO, os.path.join(scratch, "rx-s11.html")])
    blk = load("blk", BLOCKS, [REPO, os.path.join(scratch, "rx-blk.html"), "150"])
pm = load("pm", os.path.join(REPO, "tools", "rebarx", "pile_model.py"), [])
s3 = s11.s3
assert blk.RW == 150.0

# ---- the model: the schedule of the case the drawings use ---------------------------------------------------------
VEC = json.load(open(os.path.join(REPO, "tests", "RebarX.Core.Tests", "vectors", "pile_schedule.json"), encoding="utf-8"))
CASE = json.loads(json.dumps([c for c in VEC["cases"] if c["id"] == "example-p1-whole-mm"][0]["input"]))
# The elevation draws the bars going 40Ø up into the cap (step 10's ANCH, 1000 mm of T25); the schedule is run with the
# same projection, set in memory, so the bars drawn beside the pile start in the cap as the elevation's do (owner
# 2026-12-21: «الصيخ المفروض بدامن pile cap لية ممقطوع؟»). The vector itself is not changed.
CASE["preferences"]["projection"] = s11.s10.ANCH
PREF = CASE["preferences"]
SCHED = pm.schedule(CASE)["types"][0]
BARS = SCHED["bars"]
assert [b["length"] for b in BARS if b["role"] != "longitudinal"] == [b["length"] for b in s11.BARS if b["role"] != "longitudinal"]
STOCK, STEP = PREF["stockLength"], 1

# ---- the frame and the blocks, without the drawing-area placeholder ------------------------------------------------
FRAME = [x for x in blk.o if "DRAWING AREA" not in x and "ELEVATION · SECTIONS" not in x and 'stroke-dasharray="3 2"' not in x]
assert len(FRAME) == len(blk.o) - 3
FRAME = [x.replace('class="ln blk"', 'class="ln cblk"') for x in FRAME]
M, XR, W, H = blk.M, blk.XR, blk.W, blk.H
IN_H = H - 2 * M


def nest(svg, x, y, label):
    vb = [float(v) for v in re.search(r'viewBox="([^"]*)"', svg).group(1).split()]
    head = re.match(r"<svg[^>]*>", svg)
    return (f'<g data-part="{label}"><svg x="{x:.2f}" y="{y:.2f}" width="{vb[2]:.2f}" height="{vb[3]:.2f}" '
            f'viewBox="{" ".join(f"{v:g}" for v in vb)}" overflow="visible">' + svg[head.end():] + "</g>"), vb[2], vb[3]


def esc(s): return html.escape(str(s))


class Draw:
    def __init__(self): self.o = []
    def t(self, x, y, s, size=2.5, anchor="start", cls="", bold=False, rot=None):
        tr = f' transform="rotate({rot} {x:.2f} {y:.2f})"' if rot is not None else ""
        self.o.append(f'<text x="{x:.2f}" y="{y:.2f}" font-size="{size}" text-anchor="{anchor}"'
                      f'{f" class=\"{cls}\"" if cls else ""}{" font-weight=\"700\"" if bold else ""}{tr}>{esc(s)}</text>')
    def raw(self, s): self.o.append(s)
    def svg(self, label): return f'<g data-part="{label}">' + "".join(self.o) + "</g>"


T = lambda d: f"T{d:g}"
TH, TT = s11.H, s11.HT                        # the drawings' text: 3.5 and 5 mm (step 2's Q1)
assert (TH, TT) == (3.5, 5.0)


# ---- the main bars beside the elevation ----------------------------------------------------------------------------
def runs():
    """Each longitudinal run of the schedule, as its pieces from the top: a full stock bar, then the next starting a lap
    above the last one's end, as pile_model.pieces counts them."""
    out = {}
    for b in BARS:
        if b["role"] == "longitudinal":
            out.setdefault((b["from"], b["to"], b["bar"]), []).append(b)
    found = []
    for (a, z, d), bars in out.items():
        lap = PREF["lapLongitudinal"] * d
        n, full, last = pm.pieces(z - a, STOCK, lap, STEP)
        full_bar = [b for b in bars if b["length"] == pm.ceil_mm(STOCK, STEP)] if full else []
        last_bar = [b for b in bars if b["length"] == last]
        assert len(last_bar) == 1 and len(full_bar) == (1 if full else 0), (a, z, d)
        lines = last_bar[0]["perPile"]
        pieces, pos = [], a
        for _ in range(full):
            pieces.append((pos, pos + STOCK, full_bar[0]))
            pos = pos + STOCK - lap
        pieces.append((pos, pos + last, last_bar[0]))
        assert abs(pieces[-1][1] - z) <= 1.0, (pieces, z)
        found.append(dict(d=d, lap=lap, lines=lines, pieces=pieces))
    return found


RUNS = runs()
EL_TOP, EL_SU = s11._top, s11._su                 # the elevation's cut-off on paper, and its mm-to-paper scale
# ---- the owner's first round of output notes on the A1 PDF (2026-12-21, #1230 -7903746937) ------------------------
# Step 11's drawings are taken as they are and changed here, so the earlier pages keep what they showed.
LAY, MINUS = s11._lay, s11.MINUS
GAP_MARK = 2.4        # a level's text ends 2.4 mm before its marker's tip, as step 11's SOFFIT is drawn
BASE_UP = 1.2         # and stands 1.2 mm over its level line


def one(pattern, s, repl, count=1):
    """Replace a pattern that must be found exactly `count` times."""
    found = len(re.findall(pattern, s))
    assert found == count, (pattern, found)
    return re.sub(pattern, repl, s)


def level(name, value_svg, xm, y, ytext=None, cls="lvl"):
    """A level as the owner chose (note 2, «المنسوب افضل طريقة عرض Soffit»; note 3, one display for all): the name
    and value on one line, standing on the level's line, then the ▽ with its tip on the line. Rev 7 (round 2, note
    2): the ▽'s tip always on its true level, only the text moves (ytext); filled (cls "lvlf") in a detail."""
    yt = y - BASE_UP if ytext is None else ytext
    return (f'<text x="{xm - GAP_MARK:.2f}" y="{yt:.2f}" font-size="{TH}" text-anchor="end" data-level="{name}">'
            f'{name} {value_svg}</text><path d="M{xm:.2f} {y:.2f}l-1.6 -2.24h3.2z" class="{cls}"/>')


def level_w(name, value):
    return s11.width(f"{name} {MINUS}{abs(value):.3f}", TH)


def fix_elevation(e):
    y_cap = EL_TOP + (s11.s10.CUT_OFF - s11.s10.CAP_TOP) * 1000 * EL_SU
    y_sof = EL_TOP + (s11.s10.CUT_OFF - s11.s10.SOFFIT) * 1000 * EL_SU
    y_toe = float(re.search(r'<path d="M58.20 ([\d.]+)l-1.6 -2.24h3.2z" class="lvl"/>\s*<text[^>]*>TOE<', e).group(1))
    brk_l = float(re.search(r'<path d="M([\d.]+) [\d.]+v[\d.]+l2.00 2l-4.00 2', e).group(1))
    # note 1: CUT-OFF on one line, outside the cap, left of its break line (no line crosses it)
    cut_v = re.search(r'<text[^>]*><tspan data-key="lvl\.rl\.0">[^<]*</tspan></text>', e).group(0)
    e = one(r'<path d="M58.20 68.44l-1.6 -2.24h3.2z" class="lvl"/>\s*<text[^>]*>CUT-OFF</text>\s*' + re.escape(cut_v), e, "")
    xm_cut = brk_l - 2.0 - 1.6 - 0.5
    cut_start = xm_cut - GAP_MARK - level_w("CUT-OFF", s11.s10.CUT_OFF)
    lab = [level("CUT-OFF", re.search(r"<tspan.*</tspan>", cut_v).group(0), xm_cut, EL_TOP)]
    e = one(r'(<line x1="66.61" y1="68.44" x2=")39.02(" y2="68.44" class="tick")', e, rf"\g<1>{cut_start - 0.5:.2f}\g<2>")
    # TOE the same way, on its own line
    toe_v = re.search(r'<text[^>]*><tspan data-key="lvl\.rl\.18000">[^<]*</tspan></text>', e).group(0)
    e = one(r'<path d="M58.20 [\d.]+l-1.6 -2.24h3.2z" class="lvl"/>\s*<text[^>]*>TOE</text>\s*' + re.escape(toe_v), e, "")
    toe_val = -float(re.search(r">([^<]*)</tspan>", toe_v).group(1).replace(MINUS, ""))
    toe_start = 58.20 - GAP_MARK - level_w("TOE", toe_val)
    lab.append(level("TOE", re.search(r"<tspan.*</tspan>", toe_v).group(0), 58.20, y_toe))
    e = one(rf'(<line x1="66.61" y1="{y_toe:.2f}" x2=")39.02(" y2="{y_toe:.2f}" class="tick")', e, rf"\g<1>{toe_start - 0.5:.2f}\g<2>")
    # CAP TOP: SOFFIT's form, standing on the cap's top line at its left part
    cap_v = re.search(r'<text x="51.40"[^>]*>CAP TOP (<tspan[^>]*>[^<]*</tspan>)</text>', e)
    e = one(r'<path d="M49.00 30.00l-1.6 2.40h3.2z" class="lvl"/>\s*' + re.escape(cap_v.group(0)), e, "")
    xm_cap = brk_l + 2.5 + level_w("CAP TOP", s11.s10.CAP_TOP) + GAP_MARK
    lab.append(level("CAP TOP", cap_v.group(1), xm_cap, y_cap))
    # notes 4 and 5: a dashed box around the pile head, a leader from it to the detail's name
    e = one(r'<text[^>]*>SEE DETAIL <tspan data-name="">1</tspan></text>', e, "")
    sof_w = level_w("SOFFIT", s11.s10.SOFFIT)
    sof_start = 176.16 - sof_w
    bx0, bx1 = LAY["L"] - 6.0, min(LAY["R"] + 6.0, sof_start - 2.0)
    # the box starts 1.5 mm into the cap, so its top edge passes under CAP TOP, which stands on the cap's top line
    by0, by1 = y_cap + 1.5, y_sof + s11.CAP_BELOW * EL_SU + 1.0
    lx, ly = bx1 + 6.0, y_cap - 6.0
    lab.append(f'<rect x="{bx0:.2f}" y="{by0:.2f}" width="{bx1 - bx0:.2f}" height="{by1 - by0:.2f}" fill="none" class="lead" '
               f'stroke-width="0.35" stroke-dasharray="3 1.5" data-detail-box=""/>'
               f'<path d="M{bx1:.2f} {by0:.2f}L{lx:.2f} {ly:.2f}H{lx + 1.5:.2f}" class="lead" stroke-width="0.25"/>'
               f'<text x="{lx + 2.5:.2f}" y="{ly + 1.2:.2f}" font-size="{TH}" font-weight="700">{DETAIL_HEAD}</text>')
    # the section letters stood level with their cut marks, where the spiral's leader runs through the right one: each
    # stands over its mark's outer end instead (the rule that no line passes over text)
    for m in list(re.finditer(r'<path d="M([\d.]+) ([\d.]+)H([\d.]+)M([\d.]+) [\d.]+H([\d.]+)" class="cut" stroke-width="([\d.]+)"/>', e)):
        yc, half = float(m.group(2)), float(m.group(6)) / 2
        # over the mark's outer end, clear of the pile's outline
        for xa, xb, anchor in ((m.group(1), m.group(1), ' text-anchor="end"'), (m.group(5), m.group(5), "")):
            t = [t for t in re.finditer(rf'<text x="[\d.]+" y="([\d.]+)" font-size="3.5"{anchor} font-weight="700">([A-Z])</text>', e)
                 if abs(float(t.group(1)) - yc - 1.23) < 0.05]
            assert len(t) == 1, (yc, anchor)
            t = t[0]
            e = e.replace(t.group(0), f'<text x="{(float(xa) + float(xb)) / 2:.2f}" y="{yc - half - 0.8:.2f}" font-size="3.5" '
                                      f'text-anchor="middle" font-weight="700">{t.group(2)}</text>', 1)
    i = e.rindex("</svg>")
    return e[:i] + "".join(lab) + e[i:], min(cut_start, toe_start)


DETAIL_HEAD = "DETAIL: PILE HEAD"     # note 5: a detail named by what it shows (owner: «detail pile head»)
ELEV_SVG, ELEV_LEFT = fix_elevation(s11.ELEV_SVG)
# its leftmost drawn line, in its own mm, when a level's text is not further left still
ELEV_LEFT = min([ELEV_LEFT] + [float(v) for v in re.findall(r'(?<![\w-])x[12]?="([-\d.]+)"', ELEV_SVG.split('class="blk"/>', 1)[1].split("<text", 1)[0])])


def fix_cap(c):
    """The cap section: its three levels in the one form (notes 2 and 3), and its name by its content (note 5).
    CUT-OFF and SOFFIT are 75 mm apart, 3.75 mm at 1:20, less than a text's height: SOFFIT's label steps to the right
    of CUT-OFF's, on its own line drawn out to it (the recommended way on the choice page, until the owner chooses)."""
    lv = {}
    for key, name in (("top", "CAP TOP"), ("cut", "CUT-OFF"), ("sof", "SOFFIT")):
        m = re.search(rf'<text x="220.00" y="[\d.]+" font-size="3.5">{name} (<tspan data-key="s11\.cap\.lv\.{key}">[^<]*</tspan>)</text>', c)
        assert m, name
        c = c.replace(m.group(0), "")
        lv[key] = (name, m.group(1))
    ys = [float(v) for v in re.findall(r'<path d="M211.00 ([\d.]+)H218.00" class="lvl"/>', c)]
    assert len(ys) == 3 and ys == sorted(ys), ys
    c = re.sub(r'<path d="M211.00 [\d.]+H218.00" class="lvl"/>', "", c)
    assert len(re.findall(r'<path d="M216.00 [\d.]+l-1.6 -2.4h3.2z" class="bard"/>', c)) == 3
    c = re.sub(r'<path d="M216.00 [\d.]+l-1.6 -2.4h3.2z" class="bard"/>', "", c)       # step 10's filled markers
    vals = {"top": s11.s10.CAP_TOP, "cut": s11.s10.CUT_OFF, "sof": s11.s10.SOFFIT}
    out, x0, right = [], 213.0, 0.0
    for (key, y) in zip(("top", "cut", "sof"), ys):
        name, v = lv[key]
        start = x0 if key != "sof" else right_cut + 3.0
        xm = start + level_w(name, vals[key]) + GAP_MARK
        out.append(f'<path d="M211.00 {y:.2f}H{xm:.2f}" class="tick" stroke-width="0.35"/>' + level(name, v, xm, y))
        if key == "cut":
            right_cut = xm + 1.6
        right = max(right, xm + 1.6)
    c = one(r'DETAIL <tspan data-name="">1</tspan> \(PILE HEAD\) ', c, DETAIL_HEAD + " ")
    vb = re.search(r'viewBox="0 0 ([\d.]+) ([\d.]+)"', c)
    c = c.replace(vb.group(0), f'viewBox="0 0 {max(float(vb.group(1)), right + 2):.2f} {vb.group(2)}"', 1)
    i = c.rindex("</svg>")
    return c[:i] + "".join(out) + c[i:]


CAP_SVG = fix_cap(s11.CAP_SVG)


def marks_by_number(s):
    """Note 6: a bar mark is its number alone (owner: «الbarmark بالرقم ولا يدخل معاه تفاصيل الخازوق»); only the
    text between tags changes, so the data keys keep the model's marks."""
    return re.sub(r">([^<]*)<", lambda m: ">" + re.sub(r"\bP1-(\d\d)(?!\d)", r"\1", m.group(1)) + "<", s)


def num(mark): return mark.split("-")[1]


# ---- rev 5: the owner's answers on the choices page (2026-12-21, #1230 -7904392836) --------------------------------
LIFT_GAP = TH + 2.5      # two labels' baselines at least this far apart (the session's own: a text height and 2.5 mm)
RUN, JOG = 3.0, 3.0      # a lifted level's line: 3 mm level, then up across 3 mm, then on to its label


def levels_column_r5(side, x_edge, items):
    """Q1 (owner: «Text فى عممود واهد الخط يمشى افقى شوية ثم ينكسر للاعلى»): the labels stand in one column; a level
    too close over the one under it keeps its line level for RUN mm, breaks up, and runs on to its label.
    items: (name, value_svg, value, y). side: "right" (the column right of x_edge) or "left". Returns svg, far edge."""
    out, prev, far = [], None, x_edge
    col = x_edge + (RUN + JOG + 1.0) * (1 if side == "right" else -1)
    for name, vs, v, y in sorted(items, key=lambda it: -it[3]):          # from the lowest up
        yl = y if prev is None else min(y, prev - LIFT_GAP)
        prev = yl
        w = level_w(name, v)
        if side == "right":
            xm = col + w + GAP_MARK
            end = xm
            far = max(far, xm + 1.6)
        else:
            xm = col - 1.6
            end = xm - GAP_MARK - w - 0.5
            far = min(far, end)
        sgn = 1 if side == "right" else -1
        if yl < y - 1e-9:
            path = f"M{x_edge:.2f} {y:.2f}H{x_edge + sgn * RUN:.2f}L{x_edge + sgn * (RUN + JOG):.2f} {yl:.2f}H{end:.2f}"
        else:
            path = f"M{x_edge:.2f} {y:.2f}H{end:.2f}"
        out.append(f'<path d="{path}" class="tick" fill="none" stroke-width="0.35"/>' + level(name, vs, xm, yl))
    return "".join(out), far


HANG = BASE_UP + 2.6     # a text hung under its line: its baseline this far under it (2.6 mm, a capital's height at 3.5)


def levels_column(side, x_edge, items, cls="lvlf"):
    """Rev 7 (round 2, note 2, #1230 -7905370459): «مش على خط واحد وايضا المثلث يجب ان يكون فى منسوب الصحيح text بس
    هو الى يتظبط والمثلث يكون filled». Every ▽ stands in one column, its tip on its own level's straight line; the
    texts stand in one column too, ending GAP_MARK before the ▽s. A level closer than LIFT_GAP over the one under it
    keeps its text over its line, and the lower one's text hangs under its own line: only the text moves.
    items: (name, value_svg, value, y). Returns svg, far edge."""
    items = sorted(items, key=lambda it: it[3])                          # from the highest down
    wmax = max(level_w(n, v) for n, _, v, _ in items)
    xm = x_edge + 2.0 + wmax + GAP_MARK if side == "right" else x_edge - 2.0 - 1.6
    out, below = [], set()
    for i in range(1, len(items)):
        if items[i][3] - items[i - 1][3] < LIFT_GAP:
            assert i - 1 not in below, "three close levels: not drawn yet"
            below.add(i)
    for i, (name, vs, v, y) in enumerate(items):
        w = level_w(name, v)
        if side == "right":
            path = f"M{x_edge:.2f} {y:.2f}H{xm + 1.6:.2f}"
        else:
            path = f"M{x_edge:.2f} {y:.2f}H{xm - GAP_MARK - w - 0.5:.2f}"
        yt = y + HANG if i in below else None
        out.append(f'<path d="{path}" class="tick" fill="none" stroke-width="0.35"/>' + level(name, vs, xm, y, yt, cls))
    far = xm + 1.6 if side == "right" else xm - GAP_MARK - wmax - 0.5
    return "".join(out), far


def fix_cap_r5(c):
    """The cap section's three levels in one column (Q1), and the cap section's empty left margin cut away: the
    drawing starts at its dimension, the title moves under it, nothing else moves."""
    lv = {}
    for key, name in (("top", "CAP TOP"), ("cut", "CUT-OFF"), ("sof", "SOFFIT")):
        m = re.search(rf'<text x="220.00" y="[\d.]+" font-size="3.5">{name} (<tspan data-key="s11\.cap\.lv\.{key}">[^<]*</tspan>)</text>', c)
        assert m, name
        c = c.replace(m.group(0), "")
        lv[key] = (name, m.group(1))
    ys = [float(v) for v in re.findall(r'<path d="M211.00 ([\d.]+)H218.00" class="lvl"/>', c)]
    assert len(ys) == 3 and ys == sorted(ys), ys
    c = re.sub(r'<path d="M211.00 [\d.]+H218.00" class="lvl"/>', "", c)
    assert len(re.findall(r'<path d="M216.00 [\d.]+l-1.6 -2.4h3.2z" class="bard"/>', c)) == 3
    c = re.sub(r'<path d="M216.00 [\d.]+l-1.6 -2.4h3.2z" class="bard"/>', "", c)
    vals = {"top": s11.s10.CAP_TOP, "cut": s11.s10.CUT_OFF, "sof": s11.s10.SOFFIT}
    body, right = levels_column("right", 211.0, [(lv[k][0], lv[k][1], vals[k], y) for k, y in zip(("top", "cut", "sof"), ys)])
    # the left margin: the drawing's leftmost line or path start, less the dimension's rotated text (its x is its centre)
    head = re.match(r"<svg[^>]*>", c).group(0)
    xs = [float(v) for v in re.findall(r'(?<![\w-])x[12]?="([-\d.]+)"', c[len(head):]) if float(v) > 10]
    xs += [float(v) for v in re.findall(r' d="M([-\d.]+) ', c)]
    x0 = min(xs) - TH
    c = one(r'<text x="2.00" (y="[\d.]+" font-size="3.5" class="mut">)DETAIL <tspan data-name="">1</tspan> \(PILE HEAD\) ',
            c, rf'<text x="{x0 + 1:.2f}" \g<1>{DETAIL_HEAD} ')
    vb = re.search(r'viewBox="0 0 ([\d.]+) ([\d.]+)"', c)
    c = c.replace(vb.group(0), f'viewBox="{x0:.2f} 0 {right + 2 - x0:.2f} {vb.group(2)}"', 1)
    i = c.rindex("</svg>")
    return c[:i] + body + c[i:]


CAP_SVG = fix_cap_r5(s11.CAP_SVG)

# ---- the pile toe, its own detail at 1:20 (Q4: «تفصيلة + مدخل خاص للغطاء») ----------------------------------------
DETAIL_TOE = "DETAIL: PILE TOE"
TOE_SC, TOE_SHOW = 20.0, 1500.0
BOTTOM_COVER = 100.0    # an example: the owner chose an input of its own (#1304), which the model does not hold yet
TYPE = CASE["types"][0]
D_PILE, COVER = TYPE["diameter"], PREF["cover"]
TOE_LV = CASE["piles"][0]["toe"]
SP_BOT = [b for b in BARS if b["role"] == "spiral" and b["to"] == max(z["to"] for z in CASE["spiral"])]
RING = [b for b in BARS if b["role"] == "ring"][0]
LONG_BOT = [r for r in RUNS if abs(r["pieces"][-1][1] - TYPE["cageLength"]) < 1][0]
PITCH_BOT = [z for z in CASE["spiral"] if z["to"] == TYPE["cageLength"]][0]["pitch"]
A_SP = SP_BOT[0]["A"]
assert abs(A_SP - (D_PILE - 2 * COVER)) < 1e-6, A_SP


RING_SPACING = CASE["ring"][0]["spacing"]


def label(mark, *parts):
    """Round 2, note 4 (#1230 -7905486710): one form for a bar's label, «01 · 10 T25 · L = 12,000»: its mark, then
    its count and bar (and spacing), then its length; a callout may leave the end off, never change the order."""
    return " · ".join([mark] + [p for p in parts if p])


def helix(xl, xr, za, zb, p, yz, w, n=12):
    """Round 2, note 1 (#1230 -7905334065, «يجب الرسمم يكون حقيقى حتى لو فى section»): the spiral as it is, a helix
    seen from the side. Each turn's front half, from the left edge to the right, is the curve x = centre − r·cos θ
    while the bar climbs half a pitch, drawn solid; its back half returns, hidden, dashed. za to zb in mm, yz maps
    mm to paper, w the bar's width on paper."""
    turns = int(round((zb - za) / p))
    assert abs(za + turns * p - zb) < 1e-6, (za, zb, p)
    cx, r = (xl + xr) / 2, (xr - xl) / 2
    halves = [[], []]
    for k in range(turns):
        for half in (0, 1):
            pts = []
            for i in range(n + 1):
                t = half + i / n
                pts.append(f"{cx - r * math.cos(math.pi * t):.2f} {yz(za + p * (k + t / 2)):.2f}")
            halves[half].append("M" + "L".join(pts))
    return (f'<path d="{"".join(halves[0])}" class="sp" fill="none" stroke-width="{w:.2f}"/>'
            f'<path d="{"".join(halves[1])}" class="sp" fill="none" stroke-width="{w * 0.7:.2f}" stroke-dasharray="1.2 0.8"/>')


def toe_detail():
    """The pile's lowest 1500 mm at 1:20: the cage stops BOTTOM_COVER over the toe; its main bars end there, the
    spiral closes with its extra 1.5 turns flat, the ring stands at the cage's bottom."""
    o, sc, show = [], TOE_SC, TOE_SHOW
    ds, db = SP_BOT[0]["bar"], LONG_BOT["d"]
    pw = D_PILE / sc
    cb = TOE_LV + BOTTOM_COVER / 1000
    lv_room = max(level_w("TOE", TOE_LV), level_w("CAGE BOTTOM", cb)) + GAP_MARK + 1.6 + 2.0 + 1.0 + 1.0
    X0, Y0 = 2.0 + lv_room, 6.0
    yb = lambda z: Y0 + (show - z) / sc
    x_of = lambda off: X0 + pw / 2 + off / sc
    y_toe, y_cb = yb(0), yb(BOTTOM_COVER)
    o.append(f'<rect x="{X0:.2f}" y="{Y0:.2f}" width="{pw:.2f}" height="{y_toe - Y0:.2f}" class="conc" stroke="none"/>'
             f'<path d="M{X0:.2f} {Y0:.2f}V{y_toe:.2f}H{X0 + pw:.2f}V{Y0:.2f}" class="conc" fill="none"/>'
             f'<path d="M{X0 - 3:.2f} {Y0:.2f}H{X0 + pw / 2 - 4:.2f}l2 -3l2 6l2 -3H{X0 + pw + 3:.2f}" class="brk" fill="none"/>')
    xb = (A_SP - 2 * ds - db) / 2
    for s in (-1, 1):
        o.append(f'<line x1="{x_of(s * xb):.2f}" y1="{Y0:.2f}" x2="{x_of(s * xb):.2f}" y2="{y_cb:.2f}" class="bar" stroke-width="{db / sc:.2f}"/>')
    xs = (A_SP - ds) / 2
    z0 = BOTTOM_COVER + ds / 2 + 2 * ds * 1.2
    turns = int((show - z0) // PITCH_BOT)
    o.append(helix(x_of(-xs), x_of(xs), z0, z0 + turns * PITCH_BOT, PITCH_BOT, yb, ds / sc))
    for j in range(2):
        zz = BOTTOM_COVER + ds / 2 + j * ds * 1.2
        o.append(f'<line x1="{x_of(-xs):.2f}" y1="{yb(zz):.2f}" x2="{x_of(xs):.2f}" y2="{yb(zz):.2f}" class="{"sp" if j == 0 else "spb"}" stroke-width="{ds / sc:.2f}"/>')
    xr = (RING["A"] - RING["bar"]) / 2
    zr = BOTTOM_COVER + ds * 2.6 + RING["bar"] / 2
    o.append(f'<line x1="{x_of(-xr):.2f}" y1="{yb(zr):.2f}" x2="{x_of(xr):.2f}" y2="{yb(zr):.2f}" class="ring" stroke-width="{RING["bar"] / sc:.2f}"/>')
    xd = X0 + pw + 4
    o.append(f'<path d="M{xd:.2f} {y_cb:.2f}V{y_toe:.2f}M{xd - 1:.2f} {y_cb:.2f}h2M{xd - 1:.2f} {y_toe:.2f}h2" class="dim" stroke-width="0.25"/>')
    o.append(f'<text x="{xd + 2:.2f}" y="{(y_cb + y_toe) / 2 + 1.2:.2f}" font-size="{TH}" class="dimt">{BOTTOM_COVER:g}</text>')
    yp0, yp1 = yb(z0 + PITCH_BOT), yb(z0 + 2 * PITCH_BOT)
    o.append(f'<path d="M{xd:.2f} {yp1:.2f}V{yp0:.2f}M{xd - 1:.2f} {yp0:.2f}h2M{xd - 1:.2f} {yp1:.2f}h2" class="dim" stroke-width="0.25"/>')
    o.append(f'<text x="{xd + 2:.2f}" y="{(yp0 + yp1) / 2 + 1.2:.2f}" font-size="{TH}" class="dimt">{PITCH_BOT:g}</text>')
    yc = Y0 + 12
    o.append(f'<path d="M{X0:.2f} {yc:.2f}H{x_of(-A_SP / 2):.2f}M{X0:.2f} {yc - 1:.2f}v2M{x_of(-A_SP / 2):.2f} {yc - 1:.2f}v2" class="dim" stroke-width="0.25"/>')
    o.append(f'<text x="{X0 - 1.5:.2f}" y="{yc + 1.2:.2f}" font-size="{TH}" text-anchor="end" class="dimt">{COVER:g}</text>')
    body, _ = levels_column("left", X0, [("TOE", f"{MINUS}{abs(TOE_LV):.3f}", TOE_LV, y_toe),
                                         ("CAGE BOTTOM", f"{MINUS}{abs(cb):.3f}", cb, y_cb)])
    o.append(body)
    xc = xd + 12
    calls = [(yb(800), label(num(LONG_BOT['pieces'][-1][2]['mark']), f"{LONG_BOT['lines']} {T(db)}"), "", x_of(xb)),
             (yb(z0 + PITCH_BOT * 3.5), label(", ".join(num(b['mark']) for b in SP_BOT), f"{T(ds)} @{PITCH_BOT:g}"), "sp-t", x_of(xs)),
             (yb(zr) - 5.5, label(num(RING['mark']), f"{RING['perPile']} {T(RING['bar'])} @{RING_SPACING:g}"), "ring-t", x_of(xr)),
             (yb(BOTTOM_COVER + ds / 2), "+1.5 TURNS AT TOE", "sp-t", x_of(xs))]
    used = []
    for y, s, cls, xa in calls:
        while any(abs(u - y) < 5.2 for u in used):
            y += 0.5
        used.append(y)
        o.append(f'<path d="M{xa:.2f} {y:.2f}H{xc - 1:.2f}" class="lead" stroke-width="0.25"/><circle cx="{xa:.2f}" cy="{y:.2f}" r="0.5" class="dotk"/>')
        o.append(f'<text x="{xc:.2f}" y="{y + 1.2:.2f}" font-size="{TH}"{f" class={chr(34)}{cls}{chr(34)}" if cls else ""}>{esc(s)}</text>')
    w = xc + max(s11.width(s, TH) for _, s, _, _ in calls) + 2
    h = max(used + [y_toe + HANG]) + 10
    o.append(f'<text x="2.00" y="{h - 2:.2f}" font-size="{TH}" class="mut">{DETAIL_TOE} 1:{TOE_SC:g}</text>')
    return f'<svg viewBox="0 0 {w:.2f} {h:.2f}" role="img" aria-label="Pile toe">' + "".join(o) + "</svg>"


TOE_SVG = toe_detail()


def toe_box(e, label):
    """On the elevation, a dashed box round the toe and a leader to the detail's name, as at the pile head."""
    y_toe = float(re.search(r'<path d="M58.20 ([\d.]+)l-1.6 -2.24h3.2z" class="lvl"/>', e).group(1))
    bx0, bx1 = LAY["L"] - 6.0, LAY["R"] + 6.0
    by0, by1 = y_toe - TOE_SHOW * EL_SU, y_toe + 1.5
    lx, ly = bx1 + 5.0, by1 + 4.0
    add = (f'<rect x="{bx0:.2f}" y="{by0:.2f}" width="{bx1 - bx0:.2f}" height="{by1 - by0:.2f}" fill="none" class="lead" '
           f'stroke-width="0.35" stroke-dasharray="3 1.5" data-detail-box=""/>'
           f'<path d="M{bx1:.2f} {by1:.2f}L{lx:.2f} {ly:.2f}H{lx + 1.5:.2f}" class="lead" fill="none" stroke-width="0.25"/>'
           f'<text x="{lx + 2.5:.2f}" y="{ly + 1.2:.2f}" font-size="{TH}" font-weight="700">{esc(label)}</text>')
    i = e.rindex("</svg>")
    return e[:i] + add + e[i:]


# ---- rev 7: the owner's second round of output notes (2026-12-21, #1230) --------------------------------------------
# Step 11's elevation and sections were drawn from step 11's own schedule, run without the projection into the cap; with
# it (as above) the first run of 0–11,500 no longer fits one stock bar, so the schedule gains a bar, 04, and the marks
# after it move up by one, and the outer run's lap moves 1,000 mm up. The elevation and the sections still showed step
# 11's marks and lap, out of step with the bars drawn beside them. Rev 7 maps each of step 11's marks to this
# schedule's, redraws the elevation's main bars and lap from RUNS, and writes every label in note 4's form.
def _mark_map():
    old, new = s11.BARS, BARS
    m = {}
    for role in ("spiral", "ring"):
        o = [b for b in old if b["role"] == role]
        n = [b for b in new if b["role"] == role]
        assert [b["length"] for b in o] == [b["length"] for b in n], role
        m.update({num(a["mark"]): num(b["mark"]) for a, b in zip(o, n)})
    # the main bars: step 11's 01 and 02 are this run's 01 and 02 (to the toe); its 03, one bar to 11,500, is this
    # schedule's 03, the run's top bar, which is the one the sections A and B cut
    lo = [b for b in old if b["role"] == "longitudinal"]
    assert [num(b["mark"]) for b in lo] == ["01", "02", "03"]
    top = {r["pieces"][-1][1]: r for r in RUNS}
    m.update({"01": num(top[TYPE["cageLength"]]["pieces"][0][2]["mark"]), "02": num(top[TYPE["cageLength"]]["pieces"][1][2]["mark"]),
              "03": num(top[11500.0]["pieces"][0][2]["mark"])})
    return m


MARK = _mark_map()
assert MARK == {"01": "01", "02": "02", "03": "03", "04": "05", "05": "06", "06": "07", "07": "08", "08": "09"}, MARK


def relabel(svg):
    """Note 4's form for step 11's labels, in the elevation and the sections: «01 · 10 T25», «05, 06 · T12 @100»,
    «09 · 10 T20 @2000». A spiral's marks line and a ring's spacing line are no longer needed; a spiral's end-turns
    note («+1.5 TURNS» / «AT TOP») moves up into the freed line, on one line. Returns the svg and the labels changed."""
    svg, n1 = re.subn(r'(<text [^>]*>)(<tspan data-key="bar\.P1-\d\d\.n">\d+</tspan>)T(<tspan data-key="bar\.P1-\d\d\.d">\d+</tspan>)'
                      r'-<tspan data-name="">(?:P1-)?(\d\d)</tspan></text>',
                      lambda m: f'{m.group(1)}<tspan data-name="">{MARK[m.group(4)]}</tspan> · {m.group(2)} T{m.group(3)}</text>', svg)

    def spiral(m):
        marks = ", ".join(MARK[k] for k in m.group(5).replace("P1-", "").split(", "))
        head = f'{m.group(1)}<tspan data-name="">{marks}</tspan> · T{m.group(2)} @{m.group(3)}</text>'
        if m.group(6):
            return head + f'<text x="{m.group(7)}" y="{m.group(4)}" font-size="3.5" class="sp-t">{m.group(8)} {m.group(9)}</text>'
        return head
    svg, n2 = re.subn(r'(<text x="[\d.]+" y="[\d.]+" font-size="3.5" class="sp-t">)T(<tspan data-key="sp\.d">\d+</tspan>) '
                      r'@(<tspan data-key="sp\d\.pitch">\d+</tspan>)</text>\s*<text x="[\d.]+" y="([\d.]+)" font-size="3.5" '
                      r'class="sp-t"><tspan data-name="">((?:P1-)?\d\d, (?:P1-)?\d\d)</tspan></text>'
                      r'(\s*<text x="([\d.]+)" y="[\d.]+" font-size="3.5" class="sp-t">(\+<tspan data-key="endturns">[\d.]+</tspan> TURNS)</text>'
                      r'\s*<text x="[\d.]+" y="[\d.]+" font-size="3.5" class="sp-t">(AT T\w\w)</text>)?', spiral, svg)
    svg, n3 = re.subn(r'(<text [^>]*class="ring-t">)(<tspan data-key="ring\.n">\d+</tspan>)T(<tspan data-key="ring\.d">\d+</tspan>)'
                      r'-<tspan data-name="">(?:P1-)?(\d\d)</tspan></text>\s*<text [^>]*class="ring-t">@(<tspan data-key="ring\.s">\d+</tspan>)</text>',
                      lambda m: f'{m.group(1)}<tspan data-name="">{MARK[m.group(4)]}</tspan> · {m.group(2)} T{m.group(3)} @{m.group(5)}</text>', svg)
    return svg, (n1, n2, n3)


def fix_elevation_r7(e):
    """The elevation: note 4's labels, the main bars and lap from RUNS, the real helix (note 1), and the callouts placed
    clear of the cut marks (note 3: the spiral's leader ran through A's)."""
    y = lambda z: EL_TOP + z * EL_SU
    e, n = relabel(e)
    assert n == (3, 2, 1), n
    # the main bars: the outer run's two bars and the inner run's two, with their lap, from RUNS
    full, short = [r for r in RUNS if r["pieces"][-1][1] == TYPE["cageLength"]][0], [r for r in RUNS if r["pieces"][-1][1] == 11500.0][0]
    (_, f1, _), (f2a, _, _) = full["pieces"]
    (_, s1, _), (s2a, s2b, _) = short["pieces"]
    assert f1 == s1 and f2a == s2a
    e = one(r'<line x1="88\.75" y1="68\.44" x2="88\.75" y2="392\.15"', e, f'<line x1="88.75" y1="68.44" x2="88.75" y2="{y(f1):.2f}"')
    e = one(r'<line x1="138\.80" y1="68\.44" x2="138\.80" y2="392\.15"', e, f'<line x1="138.80" y1="68.44" x2="138.80" y2="{y(f1):.2f}"')
    e = one(r'<line x1="90\.75" y1="351\.68"', e, f'<line x1="90.75" y1="{y(f2a):.2f}"')
    e = one(r'<line x1="136\.80" y1="351\.68"', e, f'<line x1="136.80" y1="{y(f2a):.2f}"')
    e = one(r'<line x1="101\.26" y1="68\.44" x2="101\.26" y2="378\.66"', e, f'<line x1="101.26" y1="68.44" x2="101.26" y2="{y(s1):.2f}"')
    e = one(r'<line x1="126\.29" y1="68\.44" x2="126\.29" y2="378\.66"', e, f'<line x1="126.29" y1="68.44" x2="126.29" y2="{y(s1):.2f}"')
    lap_h = full["lap"] * EL_SU
    e = one(r'<rect x="88\.12" y="351\.68" width="51\.30" height="40\.46" class="lap"/>', e,
            f'<rect x="88.12" y="{y(f2a):.2f}" width="51.30" height="{lap_h:.2f}" class="lap"/>')
    add = [f'<line x1="{x:.2f}" y1="{y(s2a):.2f}" x2="{x:.2f}" y2="{y(s2b):.2f}" class="bar" stroke-width="0.5"/>' for x in (103.26, 124.29)]
    # the spiral: the real helix in place of the straight lines
    e, k = re.subn(r'<line [^>]*class="spb?" stroke-width="0\.12"/>', "", e)
    assert k == 2 * sum(round((z["to"] - z["from"]) / z["pitch"]) for z in CASE["spiral"]), k
    for z in CASE["spiral"]:
        add.append(helix(87.83, 139.73, z["from"], z["to"], z["pitch"], y, 0.12).replace('stroke-dasharray="1.2 0.8"', 'stroke-dasharray="0.8 0.6"'))
    # the callouts on the right: each moved to a height clear of the cut marks and of each other
    cuts = [float(v) for v in re.findall(r'<path d="M[\d.]+ ([\d.]+)H[\d.]+M[\d.]+ [\d.]+H[\d.]+" class="cut"', e)]
    assert len(cuts) == 3
    def move(text_start, z_new, x_dot=None):
        """Move the callout whose first line starts with text_start (and its leader and dot) to the height z_new."""
        nonlocal e
        m = re.search(r'<text x="154\.94" y="([\d.]+)" font-size="3\.5"[^>]*>' + text_start, e)
        assert m, text_start
        y_old = float(m.group(1)) - 1.22
        lead = re.search(rf'<path d="M([\d.]+) [\d.]+L151\.94 ({y_old:.2f}|{y_old + 0.01:.2f}|{y_old - 0.01:.2f})H154\.14" class="lead" stroke-width="0\.25"/>'
                         rf'\s*<circle cx="[\d.]+" cy="[\d.]+" r="0\.6" class="dotk"/>', e)
        assert lead, (text_start, y_old)
        xd = float(lead.group(1)) if x_dot is None else x_dot
        yn = y(z_new)
        assert all(abs(yn - c) > 4.0 for c in cuts), (text_start, yn)
        e = e.replace(lead.group(0), f'<path d="M{xd:.2f} {yn:.2f}L151.94 {yn:.2f}H154.14" class="lead" stroke-width="0.25"/>'
                                     f'<circle cx="{xd:.2f}" cy="{yn:.2f}" r="0.6" class="dotk"/>')
        # every line of the callout moves by the same amount
        dy = yn - y_old
        lines = []
        for t in re.finditer(r'<text x="154\.94" y="([\d.]+)"', e):
            yt = float(t.group(1))
            if yt >= y_old + 1.0 and yt <= y_old + 1.3 + 5.08 * 3:
                lines.append(t)
        first = [t for t in lines if abs(float(t.group(1)) - y_old - 1.22) < 0.05]
        assert len(first) == 1
        group = [first[0]]
        for t in lines:
            if t is not first[0] and any(abs(float(t.group(1)) - float(g.group(1)) - 5.07) < 0.1 for g in group):
                group.append(t)
        spans = [(t.start(), t.end(), float(t.group(1))) for t in group]
        for a, b, yt in sorted(spans, reverse=True):
            e = e[:a] + f'<text x="154.94" y="{yt + dy:.2f}"' + e[b:]
    move(r'<tspan data-name="">05, 06', 750.0, 139.73)
    move(r'<tspan data-name="">03</tspan>', 3500.0)
    move(r'<tspan data-name="">01</tspan>', 5000.0)
    move(r'<tspan data-name="">09</tspan>', 8000.0, 137.68)
    move(r'<tspan data-name="">07, 08', 9000.0, 139.73)
    move(r'LAP <tspan data-key="lap.len">', (f2a + f1) / 2, 139.42)
    # the lap's callout: its unit and its share of Ø, as on the bars beside the pile, and its top from RUNS
    e = one(r'LAP <tspan data-key="lap.len">1500</tspan></text>', e,
            f'LAP <tspan data-key="lap.len">{full["lap"]:.0f}</tspan> mm ({PREF["lapLongitudinal"]:g}Ø)</text>')
    e = one(r'TOP <tspan data-key="lap.top">[^<]*</tspan>', e,
            f'TOP <tspan data-key="lap.top">{MINUS}{abs(s11.s10.CUT_OFF - f2a / 1000):.3f}</tspan>')
    move(r'<tspan data-name="">02</tspan>', 15500.0)
    # 04, the inner run's second bar, has a callout of its own
    y4 = y((s2a + s2b) / 2 + 250)
    assert all(abs(y4 - c) > 4.0 for c in cuts)
    add.append(f'<path d="M124.29 {y4:.2f}L151.94 {y4:.2f}H154.14" class="lead" stroke-width="0.25"/>'
               f'<circle cx="124.29" cy="{y4:.2f}" r="0.6" class="dotk"/>'
               f'<text x="154.94" y="{y4 + 1.22:.2f}" font-size="3.5"><tspan data-name="">{num(short["pieces"][1][2]["mark"])}</tspan> · '
               f'{short["lines"]} T{short["d"]:g}</text>')
    i = e.rindex("</svg>")
    return e[:i] + "".join(add) + e[i:]


ELEV_SVG = fix_elevation_r7(ELEV_SVG)


def fix_cap_r7(c):
    """The head's detail: its spiral as the real helix (note 1), its bars' label in note 4's form."""
    m = re.findall(r'<line x1="([\d.]+)" y1="([\d.]+)" x2="([\d.]+)" y2="([\d.]+)" class="sp" stroke-width="([\d.]+)"/>', c)
    assert len(m) == 2, m
    (xl, y0, xr, y1, w), (_, y2, _, _, _) = [tuple(float(v) for v in t) for t in m]
    p = y2 - y0
    assert abs(p - SP_TOP_PITCH / 20.0) < 0.02 and abs(y1 - y0 - p / 2) < 0.02, (p, y0, y1)     # the head's detail is at 1:20
    c = re.sub(r'<line [^>]*class="sp" stroke-width="[\d.]+"/>', "", c)
    c = c.replace('class="conc"/><path d="M116.00', 'class="conc"/>' + helix(xl, xr, 0.0, 2 * p, p, lambda z: y0 + z, w) + '<path d="M116.00', 1)
    tops = sorted({num(r["pieces"][0][2]["mark"]) for r in RUNS})
    n = sum(r["lines"] for r in RUNS)
    c = one(r'(<text x="183\.00" y="[\d.]+" font-size="3\.5">)(<tspan data-key="s11\.cap\.n">)20(</tspan>)T(<tspan data-key="s11\.cap\.d">25</tspan>)</text>',
            c, rf'\g<1><tspan data-name="">{", ".join(tops)}</tspan> · \g<2>{n}\g<3> T\g<4></text>')
    return c


SP_TOP_PITCH = [z for z in CASE["spiral"] if z["from"] == 0][0]["pitch"]
CAP_SVG = fix_cap_r7(CAP_SVG)


BAR_GAP = TH          # a lapped bar stands one text height off the bar it laps (owner 2026-12-21)
COL_W = 38.0          # from one bar line to the next (the session's own)


def lap_text(length, times):
    return f"LAP {length:.0f} mm ({times:g}Ø)"


def main_bars(x0):
    """Drawn at the elevation's own vertical scale, so each bar stands level with the part of the pile it fills; its
    words on its left (owner 2026-12-21: «وصف الصيخ المفرد انا بفضل يكون شمال السيخ»). Returns its right edge."""
    g = Draw()
    y = lambda z: M + EL_TOP + z * EL_SU
    top = min(y(a) for r in RUNS for a, _, _ in r["pieces"])
    g.t(x0 - 6, top - 11, "MAIN BARS", TT, bold=True)
    g.t(x0 - 6, top - 6, "LENGTHS TO THE ELEVATION'S SCALE", 2.5, cls="mut")
    right = x0
    for i, r in enumerate(RUNS):
        x = x0 + i * COL_W
        for j, (a, z, b) in enumerate(r["pieces"]):
            xx = x - (BAR_GAP if j % 2 else 0.0)            # a lapped bar stands to the left, its words left of it
            g.raw(f'<line x1="{xx:.2f}" y1="{y(a):.2f}" x2="{xx:.2f}" y2="{y(z):.2f}" class="bar" stroke-width="0.7"/>')
            # Q3: a bar's ends are plain, no tick (owner: «A: بلا علامة (موصى به)»)
            mid = (y(a) + y(z)) / 2
            words = f'{num(b["mark"])} · {r["lines"]} {T(r["d"])} · L = {b["length"]:,}'
            half = s11.width(words, TH) / 2
            g.t(xx - 1.2, mid, words, TH, "middle", rot=-90)
            g.raw(f'<circle cx="{xx - 2.6:.2f}" cy="{mid - half - 5.5:.2f}" r="3.6" class="num"/>')
            g.t(xx - 2.6, mid - half - 4.6, num(b["mark"]), 2.5, "middle", "numt")
            if j:
                lo, hi = r["pieces"][j - 1][1], a       # the lap: from this bar's top to the bar above's end
                g.raw(f'<path d="M{x + 1.5:.2f} {y(hi):.2f}H{x + 2.5:.2f}V{y(lo):.2f}H{x + 1.5:.2f}" class="dim" stroke-width="0.3"/>')
                # note 7: the text runs along its dimension line, and carries its unit («aligned مع dimension ويضاف الوحدة»)
                lap_t = lap_text(r["lap"], PREF["lapLongitudinal"])
                assert s11.width(lap_t, TH) + 2 <= y(lo) - y(hi), lap_t
                g.t(x + 6.2, (y(hi) + y(lo)) / 2, lap_t, TH, "middle", "dimt", rot=-90)
                right = max(right, x + 7.2)
            right = max(right, xx + 1.2)
    return g.svg("main bars"), right


# ---- the spiral and the ring on their own --------------------------------------------------------------------------
def tick(x, y, deg):
    """A dimension's end: the sheet's oblique tick, 45° to its line (deg, the line's direction), 2.4 mm long."""
    a = math.radians(deg + 45)
    dx, dy = 1.2 * math.cos(a), 1.2 * math.sin(a)
    return f"M{x - dx:.2f} {y - dy:.2f}L{x + dx:.2f} {y + dy:.2f}"


def dim_h(x0, x1, y, y_from):
    """A horizontal dimension line from x0 to x1 at y, ticked, with extension lines from y_from when given."""
    d = f"M{x0:.2f} {y:.2f}H{x1:.2f}" + tick(x0, y, 0) + tick(x1, y, 0)
    if y_from is not None:
        d += f"M{x0:.2f} {y_from:.2f}V{y + 1.0:.2f}M{x1:.2f} {y_from:.2f}V{y + 1.0:.2f}"
    return f'<path d="{d}" class="dim" fill="none" stroke-width="0.3"/>'


def dim_v(x, y0, y1, x_from):
    """A vertical dimension line at x from y0 to y1, ticked, with extension lines from x_from."""
    d = (f"M{x:.2f} {y0:.2f}V{y1:.2f}" + tick(x, y0, 90) + tick(x, y1, 90)
         + f"M{x_from:.2f} {y0:.2f}H{x + 1.0:.2f}M{x_from:.2f} {y1:.2f}H{x + 1.0:.2f}")
    return f'<path d="{d}" class="dim" fill="none" stroke-width="0.3"/>'


def spiral_detail(g, x, y, zone, scale):
    """The spiral drawn to the sections' scale (owner 2026-12-21: «sections و التفريد يجب ان يكون بنفس scale»): its
    outside diameter A across, three turns of its pitch B down."""
    bars = [b for b in BARS if b["role"] == "spiral" and b["from"] == zone["from"] and b["to"] == zone["to"]]
    assert bars and all(b["B"] == zone["pitch"] and b["bar"] == zone["bar"] for b in bars)
    A, B, d = bars[0]["A"], bars[0]["B"], zone["bar"]
    w, p, turns = A / scale, B / scale, 3
    top = y + 9
    g.t(x, y + 4.5, f"SPIRAL {', '.join(num(b['mark']) for b in bars)}   1:{scale:g}", TT, bold=True)
    g.raw(f'<path d="M{x:.2f} {top - 1:.2f}V{top + turns * p + 1:.2f}M{x + w:.2f} {top - 1:.2f}V{top + turns * p + 1:.2f}" class="faint" stroke-width="0.18" stroke-dasharray="1.5 1"/>')
    g.raw(helix(x, x + w, 0.0, turns * p, p, lambda z: top + z, d / scale))       # round 2, note 1: the real helix
    bot = top + turns * p
    # round 2, note 5: real dimension lines, their text standing on them and aligned with them
    ya = bot + 7.0
    g.raw(dim_h(x, x + w, ya, bot + 1.0))
    g.t(x + w / 2, ya - 1.0, f"A = {A:,.0f}", TH, "middle", "dimt")
    # note 9: B spans two successive turns on the right edge, where its dimension stands («B تقاس من الجهة الى فيها dimention»)
    b0, b1 = top + p / 2, top + 3 * p / 2
    xb = x + w + 2.5
    g.raw(dim_v(xb, b0, b1, x + w + 0.5))
    g.t(xb + 4.4, (b0 + b1) / 2, f"B = {B:g}", TH, "middle", "dimt", rot=-90)
    yy = ya + 9.5
    for b in bars:
        g.t(x, yy, label(num(b['mark']), f"{b['perPile']} {T(d)}", f"L = {b['length']:,}"), TH); yy += 5.2
    ends = []
    if zone["from"] == 0:
        ends.append("TOP")
    if zone["to"] == max(z["to"] for z in CASE["spiral"]):
        ends.append("TOE")
    if PREF["spiralEndTurns"] == "OneAndAHalf" and ends:
        g.t(x, yy, f"+1.5 TURNS AT {' AND '.join(ends)}", TH, cls="sp-t"); yy += 5.2
    return yy - 2 - y


def ring_detail(g, x, y, zone, scale):
    """The ring drawn to the sections' scale: its outside diameter A, and its lap B drawn as the arc it takes."""
    bars = [b for b in BARS if b["role"] == "ring" and b["bar"] == zone["bar"]]
    assert len(bars) == 1
    b = bars[0]
    r = b["A"] / 2 / scale
    cx, cy = x + r, y + 9 + r
    g.t(x, y + 4.5, f"RING {num(b['mark'])}   1:{scale:g}", TT, bold=True)
    g.raw(f'<circle cx="{cx:.2f}" cy="{cy:.2f}" r="{r:.2f}" fill="none" class="ring" stroke-width="0.6"/>')
    frac = b["B"] / (math.pi * (b["A"] - b["bar"]))            # the lap's share of the ring's centre line
    # the lap stands on the ring's right side, centred on its axis (round 2, note 5): its dimension's text, standing
    # inside its arc, then reads from the right, as a vertical dimension's does
    a0, a1 = -math.pi * frac, math.pi * frac
    ri = r - 1.0
    g.raw(f'<path d="M{cx + ri * math.cos(a0):.2f} {cy + ri * math.sin(a0):.2f}A{ri:.2f} {ri:.2f} 0 0 1 '
          f'{cx + ri * math.cos(a1):.2f} {cy + ri * math.sin(a1):.2f}" fill="none" class="ring" stroke-width="0.6"/>')
    # the lap's dimension: an arc 9 mm outside the ring, ticked at the lap's two ends, extension lines out to it
    rd = r + 9.0
    arc = (f'M{cx + rd * math.cos(a0):.2f} {cy + rd * math.sin(a0):.2f}A{rd:.2f} {rd:.2f} 0 0 1 '
           f'{cx + rd * math.cos(a1):.2f} {cy + rd * math.sin(a1):.2f}')
    for a in (a0, a1):
        arc += (f'M{cx + (r + 0.8) * math.cos(a):.2f} {cy + (r + 0.8) * math.sin(a):.2f}'
                f'L{cx + (rd + 1.0) * math.cos(a):.2f} {cy + (rd + 1.0) * math.sin(a):.2f}')
        tx, ty = cx + rd * math.cos(a), cy + rd * math.sin(a)
        arc += tick(tx, ty, math.degrees(a) + 90)
    g.raw(f'<path d="{arc}" class="dim" fill="none" stroke-width="0.3"/>')
    am = (a0 + a1) / 2
    rt = rd - 3.6      # inside the arc by the arc's sag over the text's half length, clear of the ring
    rot = math.degrees(am) - 90
    g.t(cx + rt * math.cos(am), cy + rt * math.sin(am), lap_text(b["B"], PREF["lapRing"]), TH, "middle", "dimt", rot=round(rot, 2))
    g.raw(dim_h(cx - r, cx + r, cy, None))
    g.t(cx, cy - 1.0, f"A = {b['A']:,.0f}", TH, "middle", "dimt")
    yy = cy + r + 6.5
    g.t(x, yy, label(num(b['mark']), f"{b['perPile']} {T(b['bar'])} @{zone['spacing']:g}", f"L = {b['length']:,}"), TH)
    return yy + 1.5 - y


# ---- the sections, unit by unit -------------------------------------------------------------------------------------
def units(scale, key):
    st = dict(s3.REC, scale=scale)
    out = []
    for i, c in enumerate(s3.CUTS_CHANGE):
        u = s11.Out()
        w, bottom = s3.unit(u, c, i, s3.EDGE, st, f"{key}.u{i}")
        body, n = relabel("".join(x for x, _ in u.items))
        assert n[1] == 1 and n[2] == 1 and n[0] >= 1, n
        out.append(dict(c=c, w=w + 2 * s3.EDGE, h=bottom + s3.EDGE, body=body))
    return out


def assign(us):
    """Each spiral zone at the first section it shows in, the ring zone at the first section left without a detail
    (the last one, failing that); one detail a section where the zones allow."""
    items, seen = [], set()
    for i, u in enumerate(us):
        c = u["c"]
        if (c["s"]["from"], c["s"]["to"]) not in seen:
            seen.add((c["s"]["from"], c["s"]["to"])); items.append([i, "spiral", c["s"]])
    rings = []
    for u in us:
        c = u["c"]
        if ("r", c["r"]["from"], c["r"]["to"]) not in seen:
            seen.add(("r", c["r"]["from"], c["r"]["to"])); rings.append(c["r"])
    for z in rings:
        free = [i for i in range(len(us)) if i not in {it[0] for it in items}]
        items.append([free[0] if free else len(us) - 1, "ring", z])
    out = [[] for _ in us]
    for i, kind, z in items:
        out[i].append((kind, z))
    return out


def zone_of(kind, z):
    pool = CASE["spiral"] if kind == "spiral" else CASE["ring"]
    found = [q for q in pool if q["from"] == z["from"] and q["to"] == z["to"]]
    assert len(found) == 1
    return found[0]


def sheet(option):
    """A: the toe's detail beside the head's, in the top row. S3: the toe's detail on sheet 3, named on the elevation."""
    parts = []
    # the main bars stand left of the pile (owner 2026-12-21: «خلى تفريدالحديد الرئيسىى شمال الخازوق»)
    mb, mb_right = main_bars(M + 16)
    parts.append(mb)
    ex = mb_right + 6 - ELEV_LEFT                 # the elevation's first line 6 mm right of the bars (owner 2026-12-21)
    elev = toe_box(ELEV_SVG, DETAIL_TOE if option == "A" else DETAIL_TOE + " (SHEET 3)")
    el, ew, eh = nest(elev, ex - 2, M - 2, "elevation")
    parts.append(el)
    x_mid = ex + s11.ELEV_W + 4
    g = Draw()
    FN = {"spiral": spiral_detail, "ring": ring_detail}
    cw, ch = nest(CAP_SVG, 0, 0, "x")[1:]
    tw, th = nest(TOE_SVG, 0, 0, "x")[1:]
    row_h = max(ch, th) if option == "A" else ch
    sc = s11.SEC_SCALE
    us = units(sc, "s2A")
    rows = assign(us)
    stack = row_h + 2 + sum(u["h"] + 2.0 for u in us) - 2.0
    assert stack <= IN_H + 1e-6, (option, stack, IN_H)
    y = M + (IN_H - stack) / 2
    parts.append(nest(CAP_SVG, x_mid, y + row_h - ch, "cap")[0])
    right = x_mid + cw
    if option == "A":
        xt = x_mid + cw + 6
        parts.append(nest(TOE_SVG, xt, y + row_h - th, "toe")[0])
        right = xt + tw
    y += row_h + 2
    sw = max(u["w"] for u in us)
    xd = x_mid + sw + 6
    for i, (u, row) in enumerate(zip(us, rows)):
        parts.append(f'<g data-part="section {i}"><svg x="{x_mid:.2f}" y="{y:.2f}" width="{u["w"]:.2f}" height="{u["h"]:.2f}" '
                     f'viewBox="0 0 {u["w"]:.2f} {u["h"]:.2f}" overflow="visible">{u["body"]}</svg></g>')
        hs = []
        for kind, z in row:
            probe = Draw(); hs.append(FN[kind](probe, 0, 0, zone_of(kind, z), sc))
        yy = y + max(0.0, (u["h"] - sum(hs) - 6 * (len(hs) - 1)) / 2)
        for (kind, z), hh in zip(row, hs):
            FN[kind](g, xd, yy, zone_of(kind, z), sc); yy += hh + 6
        assert yy - 6 <= y + u["h"] + 1e-6, (i, yy - y, u["h"])
        y += u["h"] + 2.0
    assert y - 2.0 <= M + IN_H + 1e-6
    right = max(right, xd + max(b["A"] for b in BARS if b["role"] != "longitudinal") / sc + 20)
    parts.append(g.svg("details"))
    assert right <= XR - 2, (option, right, XR)
    return (f'<svg viewBox="0 0 {W:g} {H:g}" xmlns="http://www.w3.org/2000/svg" data-option="{option}">'
            + "".join(FRAME) + marks_by_number("".join(parts)) + "</svg>")


SHEETS = {"A": sheet("A")}       # the owner chose A for the toe (#1230 -7904580659); S3 is kept in rev 5

TPL = open(os.path.join(PAGES, "2026-12-18-drawing-sheet-arranged", "template.html"), encoding="utf-8").read()
ROOT = re.search(r":root\{color-scheme[^\n]*", TPL).group(0)
CSS = ROOT + "\n" + "\n".join(l for l in TPL.split("\n") if l.startswith("svg .") or l.startswith(".sblk"))
CSS += "\n:root{color-scheme:light} svg .blk{fill:none;stroke:none} svg .cblk{fill:none} svg .faint{fill:#9a9a9a} svg .ink{fill:#111} svg .fl{stroke:#9a9a9a} svg .ln{stroke:#111} svg .edge{stroke:#bbb} svg .lvlf{fill:var(--ink);stroke:var(--ink);stroke-width:.4}"

# The layout check, run on load. Besides what rev 3 checked (the details' and main bars' words against other words,
# the sheet's edge and the drawings), it holds the owner's rule of 2026-12-21 for every word of every drawing: no line
# passes over text («حط قاعدة مفيش خط يعدى فوق كلام»). Each stroked shape is walked every 0.2 mm of its length and
# each point tested against each word's box, with the sheet drawn at 4 px a mm so that no browser's least font size swells a word, the box less its leading (18 % of its height top and bottom, of its width for a word turned 90°) and less
# 0.15 mm each side (the session's own margins).
CHECK = r"""
(function(){const out={};for(const svg of document.querySelectorAll('svg[data-option]')){const res=[];const keep=[svg.style.width,svg.style.maxWidth];svg.style.maxWidth='none';svg.style.width=(svg.viewBox.baseVal.width*4)+'px';
const inv=svg.getScreenCTM().inverse();const box=n=>{const r=n.getBoundingClientRect();const p=svg.createSVGPoint();
p.x=r.left;p.y=r.top;const a=p.matrixTransform(inv);p.x=r.right;p.y=r.bottom;const b=p.matrixTransform(inv);return {x:a.x,y:a.y,w:b.x-a.x,h:b.y-a.y};};
const hit=(a,b)=>a.x<b.x+b.w-0.05&&b.x<a.x+a.w-0.05&&a.y<b.y+b.h-0.05&&b.y<a.y+a.h-0.05;
const drawing=[...svg.querySelectorAll('g[data-part]')];
const words=drawing.flatMap(g=>[...g.querySelectorAll('text')]).filter(n=>n.textContent.trim());
const mine=[...svg.querySelectorAll('g[data-part="details"] text, g[data-part="main bars"] text')].filter(n=>n.textContent.trim());
const others=[...svg.querySelectorAll('text')].filter(n=>n.textContent.trim());
const area={x:10,y:10,w:+svg.dataset.xr-10,h:574};
for(const n of mine){const a=box(n);if(a.x<area.x||a.y<area.y||a.x+a.w>area.x+area.w||a.y+a.h>area.y+area.h)res.push('edge: '+n.textContent);
 for(const o of others){if(o===n)continue;if(hit(a,box(o)))res.push('overlap: '+n.textContent+' | '+o.textContent);}}
for(const n of words){const a=box(n);for(const o of words){if(o!==n&&hit(a,box(o)))res.push('overlap: '+n.textContent+' | '+o.textContent);}}
const tb=words.map(n=>{const b=box(n);const rot=/rotate\(\s*-?90/.test(n.getAttribute('transform')||'');const v=(rot?b.w:b.h)*0.18;return rot?{n,x0:b.x+v,x1:b.x+b.w-v,y0:b.y+0.15,y1:b.y+b.h-0.15}:{n,x0:b.x+0.15,x1:b.x+b.w-0.15,y0:b.y+v,y1:b.y+b.h-v};});
const shapes=drawing.flatMap(g=>[...g.querySelectorAll('line,path,rect,circle,ellipse,polyline,polygon')])
 .filter(s=>!s.classList.contains('blk')&&getComputedStyle(s).stroke!=='none'&&getComputedStyle(s).visibility!=='hidden');
let walked=0;
for(const s of shapes){let L=0;try{L=s.getTotalLength();}catch(e){continue;}if(!(L>0))continue;
 const sb=box(s);const near=tb.filter(t=>t.x0<sb.x+sb.w+0.3&&sb.x-0.3<t.x1&&t.y0<sb.y+sb.h+0.3&&sb.y-0.3<t.y1);if(!near.length)continue;
 const m=inv.multiply(s.getScreenCTM());const k=Math.hypot(m.a,m.b)||1;const step=0.2/k;const p=svg.createSVGPoint();
 for(let d=0;d<=L;d+=step){const q=s.getPointAtLength(d);p.x=q.x;p.y=q.y;const r=p.matrixTransform(m);walked++;
  for(const t of near){if(r.x>t.x0&&r.x<t.x1&&r.y>t.y0&&r.y<t.y1){res.push('line over text: '+t.n.textContent+' | '+(s.getAttribute('class')||s.tagName)+' in '+(s.closest('g[data-part]').dataset.part));t.x1=-1e9;}}}}
const sym=drawing.flatMap(g=>[...g.querySelectorAll('.cut,.lvl,.lvlf')]).map(s=>({s,b:box(s)}));
for(const s of drawing.flatMap(g=>[...g.querySelectorAll('.lead,.dim')])){let L=0;try{L=s.getTotalLength();}catch(e){continue;}if(!(L>0))continue;
 const sb=box(s);const near=sym.filter(t=>t.b.x<sb.x+sb.w+0.3&&sb.x-0.3<t.b.x+t.b.w&&t.b.y<sb.y+sb.h+0.3&&sb.y-0.3<t.b.y+t.b.h);if(!near.length)continue;
 const m=inv.multiply(s.getScreenCTM());const k=Math.hypot(m.a,m.b)||1;const step=0.2/k;const p=svg.createSVGPoint();
 for(let d=0;d<=L;d+=step){const q=s.getPointAtLength(d);p.x=q.x;p.y=q.y;const r=p.matrixTransform(m);
  for(const t of near){const b=t.b;if(r.x>b.x-0.3&&r.x<b.x+b.w+0.3&&r.y>b.y-0.3&&r.y<b.y+b.h+0.3){res.push('line over symbol: '+(s.getAttribute('class'))+' | '+t.s.getAttribute('class')+' in '+s.closest('g[data-part]').dataset.part);t.b={x:-1e9,y:-1e9,w:0,h:0};}}}}
out[svg.dataset.option]={texts:words.length,shapes:shapes.length,symbols:sym.length,walked,problems:[...new Set(res)]};svg.style.width=keep[0];svg.style.maxWidth=keep[1];}
window.__layout=out;document.getElementById('lc').textContent=JSON.stringify(Object.fromEntries(Object.entries(out).map(([k,v])=>[k,v.problems.length])));})();
"""
for k in SHEETS:
    SHEETS[k] = SHEETS[k].replace('data-option=', f'data-xr="{XR:g}" data-option=', 1)

page = f"""<!DOCTYPE html><html lang="ar" dir="rtl"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>RebarX: محتوى اللوحة 2</title><style>
body{{margin:0;padding:24px;background:#f4f4f2;color:#1d1d1b;font-family:Segoe UI,system-ui,sans-serif;line-height:1.7}}
h1{{font-size:22px;font-weight:500;margin:0 0 6px}} h2{{font-size:18px;font-weight:600;margin:28px 0 6px}} p{{margin:0 0 10px;max-width:95ch}}
.rec{{color:#2b7a3d;font-weight:600}} .wait{{color:#9a6a00;font-weight:600}} .sheet{{background:#fff;box-shadow:0 0 0 1px #ccc;max-width:1500px}}
svg{{direction:ltr;display:block;width:100%;height:auto;font-family:Segoe UI,Arial,sans-serif}} #lc{{font-size:12px;color:#888}}
{CSS}</style></head><body>
<h1>اللوحة 2 لنوع P1، rev 7: الجولة الثانية من ملاحظات الإخراج</h1>
<p>نفّذت هنا ملاحظاتك الخمس من الجولة الثانية (#1230، 2026-12-21):</p>
<p><b>1. الرسم حقيقي:</b> الـ spiral مرسوم كحلزون فعلي في الـ elevation وفي تفصيلتي الرأس والقاع وفي تفريدة الـ spiral. نصف اللفة الأمامي منحنى متصل من حافة القفص إلى الأخرى، والنصف الخلفي متقطع، وسُمك السيخ بالمقياس.<br>
<b>2. المناسيب:</b> كل المثلثات في عمود واحد، وسنّ كل مثلث على منسوبه الصحيح، والخطوط مستقيمة. الذي يتحرك هو الـ text فقط: لو منسوبان متقاربان، يبقى text الأعلى فوق خطه، ويُكتب text الأسفل تحت خطه. المثلث مملوء ▼ في التفاصيل، ومفرّغ ▽ في الـ elevation.<br>
<b>3. التداخل:</b> نقلت إشارة الـ spiral العليا بعيداً عن علامة القطاع A، وكل إشارات الـ elevation صارت بعيدة عن علامات القطع. وأضفت للفحص الآلي قاعدة جديدة: لا يمر خط إشارة أو خط dimension فوق رمز، سواء علامة قطع أو مثلث منسوب.<br>
<b>4. التسمية:</b> صيغة واحدة في كل اللوحة: <span dir="ltr">01 · 10 T25 · L = 12,000</span>. الإشارات تكتب جزءاً منها، بنفس الترتيب.<br>
<b>5. الـ dimensions:</b> في تفريدة الحلقة صار A خط dimension بعلامات عند طرفيه، والوصلة لها dimension على شكل قوس، والـ text فوق خطه وaligned معه. ونفس الشيء لـ A وB في تفريدة الـ spiral.</p>
<div><b>إصلاح لم تطلبه:</b> الـ elevation والقطاعات كانت تأخذ أرقام الأسياخ وموضع الوصلة من جدول الخطوة 11 القديم، الذي لا يحسب دخول الأسياخ في الـ pile cap. لذلك كانت تختلف عن تفريد الحديد الرئيسي بجانبها:
<ul>
<li>وصلة الحديد الخارجي كانت مرسومة على عمق 10,500 إلى 12,000، وصحيحها 9,500 إلى 11,000.</li>
<li>السيخ 04 لم يكن مرسوماً.</li>
<li>أرقام الـ spiral والحلقة كانت متأخرة رقماً.</li>
</ul>
الآن كل الرسومات تأخذ من جدول واحد.</div>
<div class="sheet">{SHEETS['A']}</div>
<div id="lc"></div>
<script>{CHECK}</script></body></html>"""
open(OUT, "w", encoding="utf-8").write(page)
print("ok", [(r["d"], r["lines"], [(a, z, b["mark"]) for a, z, b in r["pieces"]]) for r in RUNS])
