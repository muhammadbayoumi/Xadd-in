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

REPO, OUT = sys.argv[1], sys.argv[2]
PAGES = os.path.join(REPO, "docs", "rebarx", "pages")
BLOCKS = sys.argv[3] if len(sys.argv) > 3 else os.path.join(PAGES, "2026-12-21-a1-sheet-blocks", "build.py")
TMP = os.environ.get("TEMP", ".")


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


s11 = load("s11", os.path.join(PAGES, "2026-12-18-drawing-sheet-arranged", "build.py"), [REPO, os.path.join(TMP, "rx-s11.html")])
blk = load("blk", BLOCKS, [REPO, os.path.join(TMP, "rx-blk.html"), "150"])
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


def level(name, value_svg, xm, y):
    """A level as the owner chose (note 2, «المنسوب افضل طريقة عرض Soffit»; note 3, one display for all): the name
    and value on one line, standing on the level's line, then the ▽ with its tip on the line."""
    return (f'<text x="{xm - GAP_MARK:.2f}" y="{y - BASE_UP:.2f}" font-size="{TH}" text-anchor="end" data-level="{name}">'
            f'{name} {value_svg}</text><path d="M{xm:.2f} {y:.2f}l-1.6 -2.24h3.2z" class="lvl"/>')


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
            for yy in (y(a), y(z)):
                g.raw(f'<line x1="{xx - 1.2:.2f}" y1="{yy:.2f}" x2="{xx + 1.2:.2f}" y2="{yy:.2f}" class="bar" stroke-width="0.35"/>')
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
    for k in range(turns):
        y1 = top + k * p
        g.raw(f'<line x1="{x:.2f}" y1="{y1:.2f}" x2="{x + w:.2f}" y2="{y1 + p / 2:.2f}" class="sp" stroke-width="0.5"/>')
        g.raw(f'<line x1="{x + w:.2f}" y1="{y1 + p / 2:.2f}" x2="{x:.2f}" y2="{y1 + p:.2f}" class="spb" stroke-width="0.35"/>')
    bot = top + turns * p
    g.raw(f'<path d="M{x:.2f} {bot + 2.5:.2f}H{x + w:.2f}M{x:.2f} {bot + 1.5:.2f}v2M{x + w:.2f} {bot + 1.5:.2f}v2" class="dim" stroke-width="0.25"/>')
    g.t(x + w / 2, bot + 7, f"A = {A:,.0f}", TH, "middle", "dimt")
    # note 9: B spans two successive turns on the right edge, where its dimension stands («B تقاس من الجهة الى فيها dimention»)
    b0, b1 = top + p / 2, top + 3 * p / 2
    g.raw(f'<path d="M{x + w + 2.5:.2f} {b0:.2f}V{b1:.2f}M{x + w + 1.5:.2f} {b0:.2f}h2M{x + w + 1.5:.2f} {b1:.2f}h2" class="dim" stroke-width="0.25"/>')
    g.t(x + w + 4, (b0 + b1) / 2 + 1.2, f"B = {B:g}", TH, "start", "dimt")
    yy = bot + 13
    for b in bars:
        g.t(x, yy, f"{num(b['mark'])}: {b['perPile']} × {T(d)}, L = {b['length']:,}", TH); yy += 5.2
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
    a0, a1 = -math.pi / 2, -math.pi / 2 + 2 * math.pi * frac
    ri = r - 1.0
    g.raw(f'<path d="M{cx + ri * math.cos(a0):.2f} {cy + ri * math.sin(a0):.2f}A{ri:.2f} {ri:.2f} 0 0 1 '
          f'{cx + ri * math.cos(a1):.2f} {cy + ri * math.sin(a1):.2f}" fill="none" class="ring" stroke-width="0.6"/>')
    am = (a0 + a1) / 2
    g.t(cx + (r + 2) * math.cos(am), cy + (r + 2) * math.sin(am) + 1.2, lap_text(b["B"], PREF["lapRing"]), TH, "start", "dimt")
    g.raw(f'<path d="M{cx - r:.2f} {cy:.2f}H{cx + r:.2f}" class="dim" stroke-width="0.25"/>')
    g.t(cx, cy - 1.2, f"A = {b['A']:,.0f}", TH, "middle", "dimt")
    yy = cy + r + 6.5
    g.t(x, yy, f"{num(b['mark'])}: {b['perPile']} × {T(b['bar'])} @{zone['spacing']:g}, L = {b['length']:,}", TH)
    return yy + 1.5 - y


# ---- the sections, unit by unit -------------------------------------------------------------------------------------
def units(scale, key):
    st = dict(s3.REC, scale=scale)
    out = []
    for i, c in enumerate(s3.CUTS_CHANGE):
        u = s11.Out()
        w, bottom = s3.unit(u, c, i, s3.EDGE, st, f"{key}.u{i}")
        body = "".join(x for x, _ in u.items)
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
    parts = []
    # the main bars stand left of the pile (owner 2026-12-21: «خلى تفريدالحديد الرئيسىى شمال الخازوق»)
    mb, mb_right = main_bars(M + 16)
    parts.append(mb)
    ex = mb_right + 6 - ELEV_LEFT                 # the elevation's first line 6 mm right of the bars (owner 2026-12-21)
    el, ew, eh = nest(ELEV_SVG, ex - 2, M - 2, "elevation")
    parts.append(el)
    x_mid = ex + s11.ELEV_W + 4
    g = Draw()
    FN = {"spiral": spiral_detail, "ring": ring_detail}
    cap, cw, ch = CAP_SVG, *nest(CAP_SVG, 0, 0, "x")[1:]
    if option == "A":
        sc = s11.SEC_SCALE
        us = units(sc, "s2A")
        rows = assign(us)
        stack = ch + 2 + sum(u["h"] + 2.0 for u in us) - 2.0
        y = M + (IN_H - stack) / 2
        parts.append(nest(cap, x_mid, y, "cap")[0])
        y += ch + 2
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
        right = xd + max(b["A"] for b in BARS if b["role"] != "longitudinal") / sc + 20
    else:
        sc = 20.0
        us = units(sc, "s2B")
        rows = assign(us)
        hs = [[FN[k](Draw(), 0, 0, zone_of(k, z), sc) for k, z in row] for row in rows]
        rowh = [max(h) if h else 0.0 for h in hs]
        stack = ch + 2 + sum(u["h"] + (rh + 2 if rh else 0) + 2 for u, rh in zip(us, rowh)) - 2
        assert stack <= IN_H, stack
        y = M + (IN_H - stack) / 2
        parts.append(nest(cap, x_mid, y, "cap")[0])
        y += ch + 2
        for i, (u, row, rh) in enumerate(zip(us, rows, rowh)):
            xx = x_mid + 9
            for kind, z in row:
                FN[kind](g, xx, y, zone_of(kind, z), sc); xx += 75
            if rh:
                y += rh + 2
            parts.append(f'<g data-part="section {i}"><svg x="{x_mid:.2f}" y="{y:.2f}" width="{u["w"]:.2f}" height="{u["h"]:.2f}" '
                         f'viewBox="0 0 {u["w"]:.2f} {u["h"]:.2f}" overflow="visible">{u["body"]}</svg></g>')
            y += u["h"] + 2
        right = x_mid + cw
    parts.append(g.svg("details"))
    assert right <= XR - 2, (option, right, XR)
    return (f'<svg viewBox="0 0 {W:g} {H:g}" xmlns="http://www.w3.org/2000/svg" data-option="{option}">'
            + "".join(FRAME) + marks_by_number("".join(parts)) + "</svg>")


SHEETS = {"A": sheet("A")}       # the owner chose A (#1230 -7902315526); B is kept in rev 3

TPL = open(os.path.join(PAGES, "2026-12-18-drawing-sheet-arranged", "template.html"), encoding="utf-8").read()
ROOT = re.search(r":root\{color-scheme[^\n]*", TPL).group(0)
CSS = ROOT + "\n" + "\n".join(l for l in TPL.split("\n") if l.startswith("svg .") or l.startswith(".sblk"))
CSS += "\n:root{color-scheme:light} svg .blk{fill:none;stroke:none} svg .cblk{fill:none} svg .faint{fill:#9a9a9a} svg .ink{fill:#111} svg .fl{stroke:#9a9a9a} svg .ln{stroke:#111} svg .edge{stroke:#bbb}"

# The layout check, run on load. Besides what rev 3 checked (the details' and main bars' words against other words,
# the sheet's edge and the drawings), it holds the owner's rule of 2026-12-21 for every word of every drawing: no line
# passes over text («حط قاعدة مفيش خط يعدى فوق كلام»). Each stroked shape is walked every 0.2 mm of its length and
# each point tested against each word's box, the box less its leading (18 % of its height top and bottom) and less
# 0.15 mm each side (the session's own margins).
CHECK = r"""
(function(){const out={};for(const svg of document.querySelectorAll('svg[data-option]')){const res=[];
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
const tb=words.map(n=>{const b=box(n);const v=Math.abs(b.h)*0.18;return {n,x0:b.x+0.15,x1:b.x+b.w-0.15,y0:b.y+v,y1:b.y+b.h-v};});
const shapes=drawing.flatMap(g=>[...g.querySelectorAll('line,path,rect,circle,ellipse,polyline,polygon')])
 .filter(s=>!s.classList.contains('blk')&&getComputedStyle(s).stroke!=='none'&&getComputedStyle(s).visibility!=='hidden');
let walked=0;
for(const s of shapes){let L=0;try{L=s.getTotalLength();}catch(e){continue;}if(!(L>0))continue;
 const sb=box(s);const near=tb.filter(t=>t.x0<sb.x+sb.w+0.3&&sb.x-0.3<t.x1&&t.y0<sb.y+sb.h+0.3&&sb.y-0.3<t.y1);if(!near.length)continue;
 const m=inv.multiply(s.getScreenCTM());const k=Math.hypot(m.a,m.b)||1;const step=0.2/k;const p=svg.createSVGPoint();
 for(let d=0;d<=L;d+=step){const q=s.getPointAtLength(d);p.x=q.x;p.y=q.y;const r=p.matrixTransform(m);walked++;
  for(const t of near){if(r.x>t.x0&&r.x<t.x1&&r.y>t.y0&&r.y<t.y1){res.push('line over text: '+t.n.textContent+' | '+(s.getAttribute('class')||s.tagName)+' in '+(s.closest('g[data-part]').dataset.part));t.x1=-1e9;}}}}
out[svg.dataset.option]={texts:words.length,shapes:shapes.length,walked,problems:[...new Set(res)]};}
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
<h1>اللوحة 2 لنوع P1، بعد الجولة الأولى من ملاحظات الإخراج</h1>
<p>هذه اللوحة بالخيار A الذي اخترته: التفريدة بجانب كل section بمقياس 1:10. وفيها ملاحظاتك على الـ PDF (#1230، 2026-12-21):</p>
<p>1. <b>CUT-OFF</b> سطر واحد خارج الـ pile cap، يسار خط القطع، فلا يمرّ عليه خط.<br>
2 و3. <b>كل المناسيب بشكل واحد، شكل SOFFIT:</b> الاسم والقيمة واقفان على خط المنسوب، وبعدهما ▽ رأسه على الخط. هذا في الـ elevation (CAP TOP وCUT-OFF وSOFFIT وTOE) وفي تفصيلة رأس الخازوق.<br>
4. <b>مربع منقّط حول رأس الخازوق</b> في الـ elevation، ومنه خط إشارة إلى اسم التفصيلة.<br>
5. <b>التفصيلة تُسمّى بمحتواها:</b> {DETAIL_HEAD}، في الـ elevation وفي عنوان التفصيلة.<br>
6. <b>رقم السيخ وحده</b>، من غير P1-، في كل اللوحة. العلامات في الـ elevation والـ sections ما زالت القديمة، قبل تقسيم السيخ الذي يسبّبه دخول الأسياخ في الـ cap (#1279)، إلى أن يُعاد بناؤها.<br>
7. <b>نص الوصلة موازٍ لخط البُعد، ومعه الوحدة:</b> {lap_text(RUNS[0]['lap'], PREF['lapLongitudinal'])}.<br>
9. <b>B في تفريدة الحلزون</b> تُقاس بين لفّتين متتاليتين على الحافة اليمنى، حيث يقف البُعد.<br>
والقاعدة العامة: <b>لا يمرّ خط فوق كلام.</b> صار الفحص يمشي على كل خط في اللوحة كل 0.2 مم، ويختبره مع كل كلمة فيها.</p>
<p><span class="wait">ينتظر اختيارك في <a href="choices.html">صفحة الاختيارات</a>:</span> المنسوبان المتقاربان في تفصيلة رأس الخازوق (CUT-OFF وSOFFIT بينهما 3.75 مم)، وهما هنا بالطريقة الموصى بها: SOFFIT يتدرّج يمين CUT-OFF. وأيضاً: هل تُكتب الوحدة على كل الأطوال، وشكل نهاية السيخ، وتفصيلة قاع الخازوق. هذه الثلاثة لم تتغيّر هنا.</p>
<div class="sheet">{SHEETS['A']}</div><div id="lc"></div>
<script>{CHECK}</script></body></html>"""
open(OUT, "w", encoding="utf-8").write(page)
print("ok", [(r["d"], r["lines"], [(a, z, b["mark"]) for a, z, b in r["pieces"]]) for r in RUNS])
