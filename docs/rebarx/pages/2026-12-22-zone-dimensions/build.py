"""RebarX sheet 2, rev 7: the elevation's zone dimensions, two options (owner 2026-12-22).

The owner: «dimensions الى على الخازوق عاوز اكتب سطر تحت dimension رقم بحيث يوضح التسليح فى هذه الزون ... لو الخازوق فيه
2 zone للspiral يبقى فى 2 dim ومكتوب طول zone و التسليح».

Rev 7's elevation has one chain, 3000 / 7000 / 8000, and the overall 18000 outside it, numbers only. Each option here
replaces that chain; nothing else on the sheet changes:
  A  one chain per kind: the spiral's zones (inner), the longitudinal zones (middle), and the overall length outer,
     which is also the rings' one zone. Each dimension: its length over the line, its reinforcement under it.
  B  one chain as today (every zone break of every kind), each span with all its spiral and longitudinal reinforcement
     under the line; the overall outer with the rings, as in A.

Every number comes from rev 7's builder (docs/rebarx/pages/2026-12-21-sheet-2-content/build.py, "r7"), which runs
tools/rebarx/pile_model.py's schedule of "example-p1-whole-mm" with the cap projection: zone lengths from the case's
zones, marks from its bars, counts from its zones. The sheet is rev 7's own sheet("A").

Revision 2 (2026-12-22) draws A only, as the owner chose it, with each line naming the bar's kind and no mark
(«لا اريد اظهار رقم bar mark بينما اريد توضيح ان الزون تخص انهو نوع من الاسياخ مثلا ring h, spiral h, long»); revision 1,
both options, is kept beside the page as rev-1.html, unchanged.

usage: python -I build.py <repo> <out.html>
"""
import importlib.util
import os
import re
import sys
import tempfile

REPO, OUT = sys.argv[1], sys.argv[2]
R7 = os.path.join(REPO, "docs", "rebarx", "pages", "2026-12-21-sheet-2-content", "build.py")
saved = sys.argv
with tempfile.TemporaryDirectory() as scratch:
    sys.argv = [R7, REPO, os.path.join(scratch, "rx-r7.html")]
    spec = importlib.util.spec_from_file_location("r7", R7)
    r7 = importlib.util.module_from_spec(spec)
    sys.modules["r7"] = r7
    spec.loader.exec_module(r7)
    sys.argv = saved

CASE, BARS, RUNS, TH = r7.CASE, r7.BARS, r7.RUNS, r7.TH
CAGE = r7.TYPE["cageLength"]
y = lambda z: r7.EL_TOP + z * r7.EL_SU
num = r7.num
H = lambda d: f"H{d:g}"   # the owner's letter for these lines, 2026-12-22 («ring h, spiral h»); BS 8666:2005 Table 1, #1386
PILE_L = 83.78                     # the pile's left edge in the elevation's mm (r7 LAY["L"] = 83.775)
CUTOFF_MARK = 41.30     # CUT-OFF's marker; TOE's moves under it, so the levels stand in one column (rev 7, note 2)
assert abs(r7.LAY["L"] - 83.775) < 1e-6

# ---- rev 7's chain, taken out ----------------------------------------------------------------------------------------
E0 = r7.ELEV_SVG
e = E0
gone = 0
for pat in (r'<line x1="72\.61" y1="[\d.]+" x2="72\.61" y2="[\d.]+" class="dim" stroke-width="0\.3"/>',
            r'<line x1="66\.61" y1="68\.44" x2="66\.61" y2="554\.00" class="dim" stroke-width="0\.3"/>',
            r'<path d="M(?:71|65)\.41 [\d.]+L(?:73|67)\.81 [\d.]+" class="dim" stroke-width="0\.5"/>',
            r'<text x="(?:71|65)\.81" [^>]*class="dimt"[^>]*><tspan data-key="(?:span\d|cage)">\d+</tspan></text>',
            r'<line x1="82\.78" y1="(?:149\.37|338\.20)" x2="64\.61" y2="[\d.]+" class="tick" stroke-width="0\.25"/>'):
    e, k = re.subn(pat, "", e)
    gone += k
assert gone == 3 + 1 + 8 + 4 + 2, gone
assert "3000</tspan>" not in e and 'data-key="cage"' not in e
# TOE's level moves left into CUT-OFF's column (its marker under CUT-OFF's), out of the chains' way; its line reaches
# its text, as CUT-OFF's does
def move_toe(e):
    toe = re.search(r'<text x="55\.80" y="552\.80"([^>]*data-level="TOE">.*?</text>)<path d="M58\.20 554\.00(l-1\.6 -2\.24h3\.2z" class="lvl"/>)', e)
    assert toe
    dx = 58.20 - CUTOFF_MARK
    e = e.replace(toe.group(0), f'<text x="{55.80 - dx:.2f}" y="552.80"{toe.group(1)}<path d="M{CUTOFF_MARK:.2f} 554.00{toe.group(2)}', 1)
    e, k = re.subn(r'(<line x1="66\.61" y1="554\.00" x2=")31\.43(")', rf"\g<1>{31.43 - dx:.2f}\g<2>", e)
    assert k == 1 and 31.43 - dx > r7.ELEV_LEFT
    return e


# rev 7's toe_box finds TOE's marker where rev 7 put it, so the move comes after it
_toe_box = r7.toe_box
r7.toe_box = lambda e, label: move_toe(_toe_box(e, label))
BASE = e

# ---- what each zone holds, from the model ------------------------------------------------------------------------------
def marks(ms): return ", ".join(num(m) for m in ms)


def spiral_text(z):
    bs = [b for b in BARS if b["role"] == "spiral" and b["from"] == z["from"] and b["to"] == z["to"]]
    assert bs and all(b["B"] == z["pitch"] and b["bar"] == z["bar"] for b in bs)
    return f"SPIRAL {H(z['bar'])} @{z['pitch']:g}"


def long_text(z):
    mid = (z["from"] + z["to"]) / 2
    ms, n = [], 0
    for r in RUNS:
        for a, b, bar in r["pieces"]:
            if a <= mid <= b:
                ms.append(bar["mark"]); n += r["lines"]
    assert n == z["count"] and all(next(b for b in BARS if b["mark"] == m)["bar"] == z["bar"] for m in ms), (z, ms, n)
    return f"LONGITUDINAL {z['count']} {H(z['bar'])}"


def ring_text(z):
    bs = [b for b in BARS if b["role"] == "ring" and b["from"] == z["from"] and b["to"] == z["to"]]
    assert len(bs) == 1
    assert bs[0]["perPile"] == round(CAGE / z["spacing"]) + 1     # both ends: the count the spacing gives
    return f"RING {H(z['bar'])} @{z['spacing']:g}"


SPIRAL = [(z["from"], z["to"], [spiral_text(z)]) for z in CASE["spiral"]]
LONG = [(z["from"], z["to"], [long_text(z)]) for z in CASE["longitudinal"]]
assert len(CASE["ring"]) == 1 and CASE["ring"][0]["from"] == 0 and CASE["ring"][0]["to"] == CAGE
OVERALL = [(0.0, CAGE, [ring_text(CASE["ring"][0])])]
for chain in (SPIRAL, LONG):
    assert chain[0][0] == 0 and chain[-1][1] == CAGE and all(a[1] == b[0] for a, b in zip(chain, chain[1:]))

BREAKS = sorted({a for a, _, _ in SPIRAL + LONG} | {CAGE})
MERGED = []
for a, b in zip(BREAKS, BREAKS[1:]):
    mid = (a + b) / 2
    lines = [t for z0, z1, ts in SPIRAL for t in ts if z0 <= mid <= z1] + [t for z0, z1, ts in LONG for t in ts if z0 <= mid <= z1]
    MERGED.append((a, b, lines))

# ---- drawing a chain ---------------------------------------------------------------------------------------------------
BOX = 4.67              # a 3.5 mm line's box across (Segoe UI: ascent 3.55, descent 1.12; measured on the page)
ASC = 3.55
OFF = 0.6               # text from its dimension line
LGAP = 0.4              # between two lines of text
CGAP = 0.8              # between one chain's numbers and the next chain's text
CUT_L = 80.78           # the cut marks' left end (A, B, C), which no text may reach



def chain(x, spans, all_breaks):
    """A vertical chain at x: each span's length over the line (left), its reinforcement lines under it (right, toward
    the pile). The text stands at the middle of the span's longest stretch between any chain's breaks, so no extension
    line runs through it."""
    o = []
    for a, b, lines in spans:
        ya, yb = y(a), y(b)
        o.append(f'<line x1="{x:.2f}" y1="{ya:.2f}" x2="{x:.2f}" y2="{yb:.2f}" class="dim" stroke-width="0.3"/>')
        for yy in (ya, yb):
            o.append(f'<path d="M{x - 1.2:.2f} {yy + 1.2:.2f}L{x + 1.2:.2f} {yy - 1.2:.2f}" class="dim" stroke-width="0.5"/>')
        cuts = sorted({a, b} | {c for c in all_breaks if a < c < b})
        lo, hi = max(zip(cuts, cuts[1:]), key=lambda p: p[1] - p[0])
        yc = y((lo + hi) / 2)
        xn = x - OFF - (BOX - ASC)
        o.append(f'<text x="{xn:.2f}" y="{yc:.2f}" font-size="{TH}" text-anchor="middle" class="dimt" '
                 f'transform="rotate(-90 {xn:.2f} {yc:.2f})" data-len="{b - a:g}">{b - a:.0f}</text>')
        for i, t in enumerate(lines):
            xt = x + OFF + ASC + i * (BOX + LGAP)
            o.append(f'<text x="{xt:.2f}" y="{yc:.2f}" font-size="{TH}" text-anchor="middle" class="dimt" '
                     f'transform="rotate(-90 {xt:.2f} {yc:.2f})" data-rebar="">{r7.esc(t)}</text>')
    return o


def width(spans):            # right of the line
    n = max(len(s[2]) for s in spans)
    return OFF + n * BOX + (n - 1) * LGAP


def option(chains):
    """chains: inner first. Each placed so its right-hand text ends 1.5 mm before the next one in (or the pile)."""
    o, right, placed = [], CUT_L - 1.5, []
    breaks = sorted({a for _, sp in chains for a, _, _ in sp} | {CAGE})
    for name, spans in chains:
        x = right - width(spans)
        o += chain(x, spans, breaks)
        placed.append((x, spans))
        right = x - OFF - BOX - CGAP                      # the numbers' boxes, then a gap
    # extension lines: each break from the pile out to 1.5 mm past the outermost chain that has it
    for c in breaks:
        xo = min(x for x, sp in placed if any(c in (a, b) for a, b, _ in sp))
        o.append(f'<line x1="{PILE_L - 1:.2f}" y1="{y(c):.2f}" x2="{xo - 1.5:.2f}" y2="{y(c):.2f}" class="tick" stroke-width="0.25"/>')
    return o, placed


OPTIONS = {
    "A": option([("spiral", SPIRAL), ("longitudinal", LONG), ("overall", OVERALL)]),
}
SHEETS = {}
for k, (o, placed) in OPTIONS.items():
    xo = min(x for x, _ in placed)
    assert xo - 1.5 > CUTOFF_MARK + 1.6 + 0.3, (k, xo)   # the outer chain's tick and extension clear of the levels' column
    i = BASE.rindex("</svg>")
    r7.ELEV_SVG = BASE[:i] + "".join(o) + BASE[i:]
    s = r7.sheet("A").replace('data-option="A"', f'data-xr="{r7.XR:g}" data-option="{k}"', 1)
    # every number and line shown is one the model gave
    for _, spans in placed:
        for a, b, lines in spans:
            assert f'data-len="{b - a:g}">{b - a:.0f}</text>' in s, (k, a, b)
            for t in lines:
                assert r7.esc(t) + "</text>" in s, (k, t)
    SHEETS[k] = s

# each option's chains, across: from the outer chain's numbers to 1.5 mm before the cut marks
WID = {k: (CUT_L - 1.5) - (min(x for x, _ in pl) - OFF - BOX) for k, (_, pl) in OPTIONS.items()}
ANSWER = "سلسلة لكل نوع مع العلم انى لا اريد اظهار رقم bar mark بينما اريد توضيح ان الزون تخص انهو نوع من الاسياخ مثلا ring h, spiral h, long"
ZOOM = "10 10 200 574"   # the main bars and the elevation, for a closer look


def crop(s, k):
    s = s.replace(f'data-option="{k}"', f'data-crop="{k}"', 1)
    return re.sub(r'viewBox="[^"]*"', f'viewBox="{ZOOM}"', s, count=1)


A_LINES = [t for _, _, ls in SPIRAL + LONG + OVERALL for t in ls]
B_MAX = max(len(ls) for _, _, ls in MERGED)
page = f"""<!DOCTYPE html><html lang="ar" dir="rtl"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>RebarX: أبعاد الـ zones على الخازوق</title><meta name="claude:search" content="The chosen form of the pile elevation's zone dimensions (one chain per reinforcement kind), with its first revision's two options on a RebarX A1 reinforcement sheet: one dimension chain per reinforcement kind, or one merged chain, each dimension with its length and the reinforcement under it. Side-by-side close-ups and the full sheets. A shop drawing comparison page."><style>
body{{margin:0;padding:24px;background:#f4f4f2;color:#1d1d1b;font-family:Segoe UI,system-ui,sans-serif;line-height:1.7}}
h1{{font-size:22px;font-weight:500;margin:0 0 6px}} h2{{font-size:18px;font-weight:600;margin:28px 0 6px}} p,ul{{margin:0 0 10px;max-width:95ch}}
.rec{{color:#2b7a3d;font-weight:600}} .sheet{{background:#fff;box-shadow:0 0 0 1px #ccc;max-width:1500px;margin-bottom:10px}}
.pair{{display:flex;gap:16px;flex-wrap:wrap}} .pair>div{{flex:1 1 420px}} .zoom{{background:#fff;box-shadow:0 0 0 1px #ccc;max-width:520px}}
svg{{direction:ltr;display:block;width:100%;height:auto;font-family:Segoe UI,Arial,sans-serif}} #lc{{font-size:12px;color:#888}}
{r7.CSS}</style></head><body>
<p style="font-size:13px;color:#666">النسخة 2 (المعتمدة). <a href="rev-1.html">النسخة 1: الخياران A و B</a></p>
<h1>اللوحة 2 لنوع P1، rev 7: أبعاد الـ zones على الخازوق، الخيار A كما اخترته</h1>
<p>اختيارك (2026-12-22)، بنصه: «{ANSWER}».</p>
<ul>
<li>سلسلة لكل نوع، وتحت كل رقم نوع الحديد بدل رقم السيخ.</li>
<li>الحلزون (الأقرب للخازوق): {" ، ".join(f'<span dir="ltr">{b - a:.0f} — {ls[0]}</span>' for a, b, ls in SPIRAL)}</li>
<li>الحديد الطولي: {" ، ".join(f'<span dir="ltr">{b - a:.0f} — {ls[0]}</span>' for a, b, ls in LONG)}</li>
<li>الكلي (الأبعد): <span dir="ltr">{CAGE:.0f} — {OVERALL[0][2][0]}</span></li>
<li>الحرف H كما كتبته، وهو حرف الأداة (#1386). باقي rev 7 ما زال يكتب T، ولم أغيّره هنا.</li>
<li>منسوب TOE انتقل تحت CUT-OFF في عمود المناسيب، لكي لا تمر خطوط الأبعاد على كتابته. العرض على يسار الخازوق {WID["A"]:.0f} مم.</li>
</ul>
<div class="zoom">{crop(SHEETS["A"], "A")}</div>
<h2>اللوحة كاملة</h2><div class="sheet">{SHEETS["A"]}</div>
<div id="lc"></div>
<script>{r7.CHECK}</script></body></html>"""
open(OUT, "w", encoding="utf-8").write(page)
print("WID", WID)
print("A", [(b - a, ls) for _, sp in OPTIONS["A"][1] for a, b, ls in sp])
