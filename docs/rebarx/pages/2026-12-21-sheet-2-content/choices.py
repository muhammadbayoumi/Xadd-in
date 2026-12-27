"""RebarX: what sheet 2's first round of output notes left open (#1230, 2026-12-21).

The owner's ten notes on the A1 PDF of sheet 2; seven are built in the sheet's rev 4. Four wait on a choice drawn here:
    Q1 (note 3)  two levels closer than a text's height: CUT-OFF and SOFFIT in the pile-head detail, 75 mm apart;
    Q2 (note 7)  the unit: on the lap's length only, or on every length;
    Q3 (note 8)  how a bar's end is drawn;
    Q4 (note 10) the pile's toe: a detail of its own at 1:20, or the elevation's toe drawn out in place;
    Q5           the toe's bottom cover, which the model does not hold: the cage runs to the toe today.
Every number comes from tools/rebarx/pile_model.py's schedule of "example-p1-whole-mm" with the cap's projection, as
sheet 2's builder runs it (imported); the bottom cover is the one input the page sets, in memory.

usage: python -I choices.py <repo> <out.html> [<sheet 2 builder>]     (default: build.py beside this file)
"""
import importlib.util
import io
import math
import os
import re
import sys
import tempfile

REPO, OUT = sys.argv[1], sys.argv[2]
SHEET2 = sys.argv[3] if len(sys.argv) > 3 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "build.py")
saved = sys.argv, sys.stdout
with tempfile.TemporaryDirectory() as scratch:
    sys.argv, sys.stdout = [SHEET2, REPO, os.path.join(scratch, "rx-s2r4.html")], io.StringIO()
    spec = importlib.util.spec_from_file_location("s2", SHEET2)
    s2 = importlib.util.module_from_spec(spec)
    sys.modules["s2"] = s2
    spec.loader.exec_module(s2)
    sys.argv, sys.stdout = saved
s11, pm, BARS, CASE, PREF = s2.s11, s2.pm, s2.BARS, s2.CASE, s2.PREF
TH, MINUS, width, esc = s2.TH, s2.MINUS, s2.s11.width, s2.esc
T = s2.T
num = s2.num


def svg(w, h, body, label):
    return (f'<svg viewBox="0 0 {w:.2f} {h:.2f}" style="width:{w * 3.2:.0f}px;max-width:100%" data-check="{label}" '
            f'xmlns="http://www.w3.org/2000/svg">{body}</svg>')


def t(x, y, s, size=TH, anchor="start", cls="", bold=False, rot=None):
    tr = f' transform="rotate({rot} {x:.2f} {y:.2f})"' if rot is not None else ""
    return (f'<text x="{x:.2f}" y="{y:.2f}" font-size="{size}" text-anchor="{anchor}"'
            f'{f" class=\"{cls}\"" if cls else ""}{" font-weight=\"700\"" if bold else ""}{tr}>{esc(s)}</text>')


def lv_w(name, v): return width(f"{name} {MINUS}{abs(v):.3f}", TH)
def lv_s(v): return f"{MINUS}{abs(v):.3f}"


# ---- Q1: two levels 3.75 mm apart ----------------------------------------------------------------------------------
CUT, SOF, TOP = s11.s10.CUT_OFF, s11.s10.SOFFIT, s11.s10.CAP_TOP
GAP = (CUT - SOF) * 1000 / 20                     # 75 mm at 1:20
assert abs(GAP - 3.75) < 1e-9


def q1(option):
    o = []
    y_cut, y_sof = 20.0, 20.0 + GAP
    # the cap's right part and its break line, the pile under it, as the detail draws them
    o.append(f'<rect x="4" y="4" width="22" height="{y_sof - 4:.2f}" class="conc" stroke="none"/>'
             f'<path d="M4 {y_sof:.2f}H26" class="conc" fill="none"/>'
             f'<path d="M26 2v7l-2 2l4 2l-2 2V{y_sof + 3:.2f}" class="brk" fill="none"/>')
    x0 = 30.0
    if option == "A":                              # the label of the lower level steps to the right
        xm_c = x0 + lv_w("CUT-OFF", CUT) + 2.4
        xs = xm_c + 1.6 + 3.0
        xm_s = xs + lv_w("SOFFIT", SOF) + 2.4
        for y, name, v, xs_, xm in ((y_cut, "CUT-OFF", CUT, x0, xm_c), (y_sof, "SOFFIT", SOF, xs, xm_s)):
            o.append(f'<path d="M27 {y:.2f}H{xm:.2f}" class="tick" stroke-width="0.35"/>' + s2.level(name, lv_s(v), xm, y))
        right = xm_s + 2
    else:                                          # the upper level's label lifted on a leader, both in one column
        lift = TH + 2.0
        xm_c = x0 + 6 + lv_w("CUT-OFF", CUT) + 2.4
        xm_s = x0 + lv_w("SOFFIT", SOF) + 2.4
        o.append(f'<path d="M27 {y_cut:.2f}H{x0:.2f}L{x0 + 4:.2f} {y_cut - lift:.2f}H{xm_c:.2f}" class="tick" fill="none" stroke-width="0.35"/>'
                 + s2.level("CUT-OFF", lv_s(CUT), xm_c, y_cut - lift))
        o.append(f'<path d="M27 {y_sof:.2f}H{xm_s:.2f}" class="tick" stroke-width="0.35"/>' + s2.level("SOFFIT", lv_s(SOF), xm_s, y_sof))
        right = max(xm_c, xm_s) + 2
    return svg(right + 2, y_sof + 8, "".join(o), f"q1{option}")


# ---- Q2: the unit ---------------------------------------------------------------------------------------------------
LAP = s2.RUNS[0]["lap"]
SAMPLES = [("the pile's diameter", f"{CASE['types'][0]['diameter']:.0f}"),
           ("the cover", f"{PREF['cover']:g}"),
           ("a bar's length", f"L = {BARS[0]['length']:,}"),
           ("the spiral's pitch", f"B = {[b for b in BARS if b['role'] == 'spiral'][0]['B']:g}")]


def q2(option):
    rows = []
    for what, val in SAMPLES:
        rows.append(f"<tr><td>{what}</td><td dir=ltr>{esc(val + (' mm' if option == 'B' else ''))}</td></tr>")
    rows.append(f"<tr><td>the lap</td><td dir=ltr>{esc(s2.lap_text(LAP, PREF['lapLongitudinal']))}</td></tr>")
    return "<table class=u>" + "".join(rows) + "</table>"


# ---- Q3: a bar's end ------------------------------------------------------------------------------------------------
def q3(option):
    o, y0, y1 = [], 6.0, 46.0
    for k, x in enumerate((10.0, 10.0 - TH)):
        a, b = (y0, y1 - 14) if k == 0 else (y0 + 22, y1)
        o.append(f'<line x1="{x:.2f}" y1="{a:.2f}" x2="{x:.2f}" y2="{b:.2f}" class="bar" stroke-width="0.7"/>')
        for yy, sgn in ((a, -1), (b, 1)):
            if option == "B":
                o.append(f'<line x1="{x - 1.0:.2f}" y1="{yy - sgn * 1.0:.2f}" x2="{x + 1.0:.2f}" y2="{yy + sgn * 1.0:.2f}" class="bar" stroke-width="0.35"/>')
            elif option == "C":
                o.append(f'<circle cx="{x:.2f}" cy="{yy:.2f}" r="0.7" class="dotk"/>')
            elif option == "D":
                o.append(f'<line x1="{x - 1.2:.2f}" y1="{yy:.2f}" x2="{x + 1.2:.2f}" y2="{yy:.2f}" class="bar" stroke-width="0.35"/>')
    return svg(20, 52, "".join(o), f"q3{option}")


# ---- Q4 and Q5: the toe ---------------------------------------------------------------------------------------------
TYPE = CASE["types"][0]
D, COVER = TYPE["diameter"], PREF["cover"]
SP = [b for b in BARS if b["role"] == "spiral" and b["to"] == max(z["to"] for z in CASE["spiral"])]
RING = [b for b in BARS if b["role"] == "ring"][0]
LONG = [r for r in s2.RUNS if abs(r["pieces"][-1][1] - TYPE["cageLength"]) < 1][0]
TOE = CASE["piles"][0]["toe"]
ds, db, pitch = SP[0]["bar"], LONG["d"], [z for z in CASE["spiral"] if z["to"] == TYPE["cageLength"]][0]["pitch"]
A_SP = SP[0]["A"]                                  # the spiral's outside diameter, from the model
assert abs(A_SP - (D - 2 * COVER)) < 1e-6, A_SP


def toe_detail(bottom_cover, sc=20.0):
    """The pile's lowest 1500 mm at 1:20: the cage stops `bottom_cover` over the toe. Returns svg body, w, h."""
    o = []
    show = 1500.0
    pw = D / sc
    X0, Y0 = 13.0 + lv_w("TOE", TOE) + lv_w("CAGE BOTTOM", TOE) + 7.4, 16.0   # the pile's left edge, its levels' room left of it
    yb = lambda z: Y0 + (show - z) / sc            # z: mm over the toe
    x_of = lambda off: X0 + pw / 2 + off / sc      # off: mm from the pile's axis
    y_toe, y_cb = yb(0), yb(bottom_cover)
    # the concrete, broken at its top
    o.append(f'<rect x="{X0:.2f}" y="{Y0:.2f}" width="{pw:.2f}" height="{y_toe - Y0:.2f}" class="conc" stroke="none"/>'
             f'<path d="M{X0:.2f} {Y0:.2f}V{y_toe:.2f}H{X0 + pw:.2f}V{Y0:.2f}" class="conc" fill="none"/>'
             f'<path d="M{X0 - 3:.2f} {Y0:.2f}H{X0 + pw / 2 - 4:.2f}l2 -3l2 6l2 -3H{X0 + pw + 3:.2f}" class="brk" fill="none"/>')
    # the main bars: they end at the cage's bottom
    xb = (A_SP - 2 * ds - db) / 2                  # the bars' centres, inside the spiral
    for s in (-1, 1):
        o.append(f'<line x1="{x_of(s * xb):.2f}" y1="{Y0:.2f}" x2="{x_of(s * xb):.2f}" y2="{y_cb:.2f}" class="bar" stroke-width="{db / sc:.2f}"/>')
    # the spiral at its pitch, then the extra 1.5 turns closed at the cage's bottom
    xs = (A_SP - ds) / 2
    z0 = bottom_cover + ds / 2 + 2 * ds * 1.2      # the turns at the pitch start over the closed ones
    k = 0
    while z0 + (k + 1) * pitch <= show:
        za = z0 + k * pitch
        o.append(f'<line x1="{x_of(-xs):.2f}" y1="{yb(za):.2f}" x2="{x_of(xs):.2f}" y2="{yb(za + pitch / 2):.2f}" class="sp" stroke-width="{ds / sc:.2f}"/>')
        o.append(f'<line x1="{x_of(xs):.2f}" y1="{yb(za + pitch / 2):.2f}" x2="{x_of(-xs):.2f}" y2="{yb(za + pitch):.2f}" class="spb" stroke-width="{ds / sc * 0.7:.2f}" stroke-dasharray="1.2 0.8"/>')
        k += 1
    for k in range(2):                             # 1.5 extra turns: two flat lines at the bottom, front and back
        zz = bottom_cover + ds / 2 + k * ds * 1.2
        o.append(f'<line x1="{x_of(-xs):.2f}" y1="{yb(zz):.2f}" x2="{x_of(xs):.2f}" y2="{yb(zz):.2f}" class="{"sp" if k == 0 else "spb"}" stroke-width="{ds / sc:.2f}"/>')
    # the ring at the cage's bottom, inside the bars
    xr = (RING["A"] - RING["bar"]) / 2
    zr = bottom_cover + ds * 2.6 + RING["bar"] / 2
    o.append(f'<line x1="{x_of(-xr):.2f}" y1="{yb(zr):.2f}" x2="{x_of(xr):.2f}" y2="{yb(zr):.2f}" class="ring" stroke-width="{RING["bar"] / sc:.2f}"/>')
    # dimensions: the bottom cover, one pitch, the side cover
    xd = X0 + pw + 4
    o.append(f'<path d="M{xd:.2f} {y_cb:.2f}V{y_toe:.2f}M{xd - 1:.2f} {y_cb:.2f}h2M{xd - 1:.2f} {y_toe:.2f}h2" class="dim" stroke-width="0.25"/>')
    o.append(t(xd + 2, (y_cb + y_toe) / 2 + 1.2, f"{bottom_cover:g}", TH, cls="dimt"))
    yp0, yp1 = yb(bottom_cover + ds / 2 + pitch * 1.5), yb(bottom_cover + ds / 2 + pitch * 2.5)
    o.append(f'<path d="M{xd:.2f} {yp1:.2f}V{yp0:.2f}M{xd - 1:.2f} {yp0:.2f}h2M{xd - 1:.2f} {yp1:.2f}h2" class="dim" stroke-width="0.25"/>')
    o.append(t(xd + 2, (yp0 + yp1) / 2 + 1.2, f"{pitch:g}", TH, cls="dimt"))
    yc = Y0 + 14
    o.append(f'<path d="M{X0:.2f} {yc:.2f}H{x_of(-A_SP / 2):.2f}M{X0:.2f} {yc - 1:.2f}v2M{x_of(-A_SP / 2):.2f} {yc - 1:.2f}v2" class="dim" stroke-width="0.25"/>')
    o.append(t(X0 - 1.5, yc + 1.2, f"{COVER:g}", TH, "end", "dimt"))
    # the levels: the toe, and the cage's bottom
    cage_bottom = TOE + bottom_cover / 1000
    # the two are 75 mm apart here too (3.75 mm at 1:20): the lower one steps out past the upper one, as Q1's A
    xm_cb = X0 - 3
    cb_start = xm_cb - 2.4 - lv_w("CAGE BOTTOM", cage_bottom)
    xm_toe = cb_start - 3 - 1.6
    toe_start = xm_toe - 2.4 - lv_w("TOE", TOE)
    assert toe_start >= 2, toe_start
    o.append(f'<path d="M{cb_start - 0.5:.2f} {y_cb:.2f}H{X0:.2f}" class="tick" stroke-width="0.35"/>' + s2.level("CAGE BOTTOM", lv_s(cage_bottom), xm_cb, y_cb))
    o.append(f'<path d="M{toe_start - 0.5:.2f} {y_toe:.2f}H{X0:.2f}" class="tick" stroke-width="0.35"/>' + s2.level("TOE", lv_s(TOE), xm_toe, y_toe))
    # the call-outs, right of the dimensions
    xc = xd + 14
    lines = [(yb(800), f"{LONG['lines']}{T(db)}-{num(LONG['pieces'][-1][2]['mark'])}", "", x_of(xb)),
             (yb(bottom_cover + ds / 2 + pitch * 3.5), f"{T(ds)} @{pitch:g} {', '.join(num(b['mark']) for b in SP)}", "sp-t", x_of(xs)),
             (yb(bottom_cover + ds / 2), f"+1.5 TURNS AT TOE", "sp-t", x_of(xs)),
             (yb(zr) - 5, f"RING {num(RING['mark'])} {T(RING['bar'])} AT THE CAGE BOTTOM", "ring-t", x_of(xr))]
    ys_used = []
    for y, s, cls, xa in lines:
        y = max([y] + [u + 5.5 for u in ys_used if abs(u - y) < 5.5])
        ys_used.append(y)
        o.append(f'<path d="M{xa:.2f} {y:.2f}H{xc - 1:.2f}" class="lead" stroke-width="0.25"/><circle cx="{xa:.2f}" cy="{y:.2f}" r="0.5" class="dotk"/>')
        o.append(t(xc, y + 1.2, s, TH, cls=cls))
    wmax = xc + max(width(s, TH) for _, s, _, _ in lines) + 3
    o.append(t(X0, y_toe + 9, f"DETAIL: PILE TOE   1:{sc:g}", 5, bold=True))
    return "".join(o), wmax, y_toe + 12


BOTTOM_COVER = {"A": COVER, "B": 100.0}            # Q5: A = the side cover (the session's own); B = an input of its own
TOE_A = {k: toe_detail(v) for k, v in BOTTOM_COVER.items()}


def toe_in_elevation():
    """B: the same toe drawn out on the elevation itself, at the elevation's scale (NTS, 1 mm = s11._su)."""
    su = s2.EL_SU
    o = []
    pw = D * su
    X0, Y0 = 20.0, 6.0
    show = 1500.0
    yb = lambda z: Y0 + (show - z) * su
    x_of = lambda off: X0 + pw / 2 + off * su
    bc = BOTTOM_COVER["A"]
    o.append(f'<rect x="{X0:.2f}" y="{Y0:.2f}" width="{pw:.2f}" height="{yb(0) - Y0:.2f}" class="conc" stroke="none"/>'
             f'<path d="M{X0:.2f} {Y0:.2f}V{yb(0):.2f}H{X0 + pw:.2f}V{Y0:.2f}" class="conc" fill="none"/>')
    xb = (A_SP - 2 * ds - db) / 2
    for s in (-1, 1):
        o.append(f'<line x1="{x_of(s * xb):.2f}" y1="{Y0:.2f}" x2="{x_of(s * xb):.2f}" y2="{yb(bc):.2f}" class="bar" stroke-width="0.5"/>')
    xd = X0 + pw + 3
    o.append(f'<path d="M{xd:.2f} {yb(bc):.2f}V{yb(0):.2f}" class="dim" stroke-width="0.25"/>')
    o.append(t(xd + 2, yb(bc / 2) + 1.2, f"{bc:g}  ({bc * su:.1f} mm on paper)", TH, cls="dimt"))
    return "".join(o), xd + 2 + width(f"{bc:g}  ({bc * su:.1f} mm on paper)", TH) + 2, yb(0) + 4


TOE_B = toe_in_elevation()

TPL = open(os.path.join(REPO, "docs", "rebarx", "pages", "2026-12-18-drawing-sheet-arranged", "template.html"), encoding="utf-8").read()
ROOT = re.search(r":root\{color-scheme[^\n]*", TPL).group(0)
CSS = ROOT + "\n" + "\n".join(l for l in TPL.split("\n") if l.startswith("svg ."))
CSS += "\n:root{color-scheme:light} svg .ink{fill:#111}"

CHECK = r"""
(function(){const res={};for(const svg of document.querySelectorAll('svg[data-check]')){const out=[];const keep=[svg.style.width,svg.style.maxWidth];svg.style.maxWidth='none';svg.style.width=(svg.viewBox.baseVal.width*4)+'px';const inv=svg.getScreenCTM().inverse();
const box=n=>{const r=n.getBoundingClientRect();const p=svg.createSVGPoint();p.x=r.left;p.y=r.top;const a=p.matrixTransform(inv);p.x=r.right;p.y=r.bottom;const b=p.matrixTransform(inv);return {x:a.x,y:a.y,w:b.x-a.x,h:b.y-a.y};};
const vb=svg.viewBox.baseVal;const words=[...svg.querySelectorAll('text')].filter(n=>n.textContent.trim());
for(const n of words){const a=box(n);if(a.x<vb.x-0.05||a.y<vb.y-0.05||a.x+a.w>vb.x+vb.width+0.05||a.y+a.h>vb.y+vb.height+0.05)out.push('edge: '+n.textContent);
 for(const o of words){if(o===n)continue;const b=box(o);if(a.x<b.x+b.w-0.05&&b.x<a.x+a.w-0.05&&a.y<b.y+b.h-0.05&&b.y<a.y+a.h-0.05)out.push('overlap: '+n.textContent+' | '+o.textContent);}}
const tb=words.map(n=>{const b=box(n);const rot=/rotate\(\s*-?90/.test(n.getAttribute('transform')||'');const v=(rot?b.w:b.h)*0.18;return rot?{n,x0:b.x+v,x1:b.x+b.w-v,y0:b.y+0.15,y1:b.y+b.h-0.15}:{n,x0:b.x+0.15,x1:b.x+b.w-0.15,y0:b.y+v,y1:b.y+b.h-v};});
for(const s of svg.querySelectorAll('line,path,rect,circle')){if(getComputedStyle(s).stroke==='none')continue;let L=0;try{L=s.getTotalLength();}catch(e){continue;}
 const m=inv.multiply(s.getScreenCTM());const step=0.2/(Math.hypot(m.a,m.b)||1);const p=svg.createSVGPoint();
 for(let d=0;d<=L;d+=step){const q=s.getPointAtLength(d);p.x=q.x;p.y=q.y;const r=p.matrixTransform(m);for(const t of tb){if(r.x>t.x0&&r.x<t.x1&&r.y>t.y0&&r.y<t.y1){out.push('line over text: '+t.n.textContent);t.x1=-1e9;}}}}
res[svg.dataset.check]=[...new Set(out)];svg.style.width=keep[0];svg.style.maxWidth=keep[1];}
window.__layout=res;document.getElementById('lc').textContent=JSON.stringify(Object.fromEntries(Object.entries(res).map(([k,v])=>[k,v.length])));})();
"""


def card(key, title, body, rec=False):
    return f'<div class="opt{" rec" if rec else ""}"><h3>{key}: {title}{" <span>(موصى به)</span>" if rec else ""}</h3>{body}</div>'


page = f"""<!DOCTYPE html><html lang="ar" dir="rtl"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>RebarX: اختيارات اللوحة 2</title><style>
body{{margin:0;padding:24px;background:#f4f4f2;color:#1d1d1b;font-family:Segoe UI,system-ui,sans-serif;line-height:1.7}}
h1{{font-size:22px;font-weight:500;margin:0 0 6px}} h2{{font-size:18px;font-weight:600;margin:30px 0 6px}} h3{{font-size:15px;margin:0 0 6px}}
h3 span{{color:#2b7a3d}} p{{margin:0 0 10px;max-width:95ch}} .row{{display:flex;flex-wrap:wrap;gap:14px;align-items:flex-start}}
.opt{{background:#fff;box-shadow:0 0 0 1px #ccc;padding:12px 14px;border-radius:6px;max-width:100%}} .opt.rec{{box-shadow:0 0 0 2px #2b7a3d}}
svg{{direction:ltr;display:block;height:auto;font-family:Segoe UI,Arial,sans-serif;background:#fff}} .u td{{padding:2px 10px;border-bottom:1px solid #eee}}
.src{{color:#666;font-size:13px}} #lc{{font-size:12px;color:#888}}
{CSS}</style></head><body>
<h1>اللوحة 2: ما بقي من ملاحظات الجولة الأولى</h1>
<p>نفّذت سبع ملاحظات من العشر في rev 4 من اللوحة. هذه الصفحة للأربع الباقية، وفيها سؤال خامس ظهر وأنا أرسم القاع. كل رقم فيها من النموذج (<code>tools/rebarx/pile_model.py</code>)، بنفس الحالة التي ترسمها اللوحة.</p>

<h2>Q1 (ملاحظة 3): منسوبان أقرب من ارتفاع السطر</h2>
<p>في تفصيلة رأس الخازوق، المسافة بين منسوبي CUT-OFF وSOFFIT هي {(CUT - SOF) * 1000:.0f} مم، أي {GAP:.2f} مم على الورق بمقياس 1:20، بينما ارتفاع السطر {TH:g} مم. لا يقف اسمان فوق خطين بهذا القرب في عمود واحد.</p>
<div class="row">{card("A", "الثاني يتدرّج يمين الأول", q1("A") + "<p>كل منسوب يبقى على خطه، والخط يمتد حتى اسمه. هذا المرسوم في rev 4.</p>", True)}
{card("B", "الأول يرتفع بخط إشارة", q1("B") + "<p>الاسمان في عمود واحد، وخط CUT-OFF ينكسر لأعلى بمقدار سطر.</p>")}</div>
<p class="src">التوصية من عندي: A يبقي كل منسوب بالشكل الذي اخترته في الملاحظة 2، اسمه واقف على خطه هو، بلا خط مكسور.</p>

<h2>Q2 (ملاحظة 7): الوحدة</h2>
<div class="row">{card("A", "على طول الوصلة فقط", q2("A") + "<p>باقي الأطوال بلا وحدة، والملاحظة العامة في اللوحة تقول إن كل الأبعاد بالمليمتر.</p>", True)}
{card("B", "على كل طول", q2("B") + "<p>كل رقم معه mm، في الأبعاد والجداول.</p>")}</div>
<p class="src">التوصية: A. العرف أن تُذكر الوحدة مرة واحدة في ملاحظات اللوحة، ولا تُكتب إلا على ما يخرج عنها. هذا بقراءتي لـ ISO 129-1، ولم أتحقق من نصه. والوصلة تبقى بوحدتها كما طلبت.</p>

<h2>Q3 (ملاحظة 8): نهاية السيخ</h2>
<p>سيخان متراكبان عند الوصلة، كما في عمود الحديد الرئيسي. D هو الشكل الحالي الذي قلت إنه سيئ.</p>
<div class="row">{card("A", "بلا علامة", q3("A"), True)}{card("B", "شرطة مائلة قصيرة", q3("B"))}{card("C", "نقطة صغيرة", q3("C"))}{card("D", "الحالي: شرطة أفقية", q3("D"))}</div>
<p class="src">التوصية من عندي: A. السيخ في هذا العمود وحده، فنهايته واضحة بلا علامة. أما B فهي الشرطة التي تُعلَّم بها نهاية السيخ حين تتزاحم الأسياخ، وهذا بقراءتي لـ ISO 3766، ولم أتحقق من نصه.</p>

<h2>Q4 (ملاحظة 10): قاع الخازوق</h2>
<div class="row">{card("A", "تفصيلة مستقلة DETAIL: PILE TOE بمقياس 1:20", svg(TOE_A['A'][1], TOE_A['A'][2], TOE_A['A'][0], 'q4A') + "<p>مثل تفصيلة رأس الخازوق: مربع منقّط حول القاع في الـ elevation، ومنه خط إشارة إلى اسمها. فيها: نهاية الأسياخ عند قاع القفص، والغطاء السفلي، والـ 1.5 لفّة المقفولة، والـ ring عند قاع القفص، والمنسوبان TOE وCAGE BOTTOM.</p>", True)}
{card("B", "تُرسم في الـ elevation نفسه", svg(TOE_B[1], TOE_B[2], TOE_B[0], 'q4B') + f"<p>بمقياس الـ elevation ({1 / s2.EL_SU:.0f}:1 تقريباً، NTS) يصير الغطاء السفلي {BOTTOM_COVER['A'] * s2.EL_SU:.1f} مم على الورق، وخطوة الحلزون {pitch * s2.EL_SU:.1f} مم، فلا يتسع لبُعد ولا لكلام.</p>")}</div>
<p class="src">التوصية: A، لأن مقياس الـ elevation لا يسمح برسم القاع بتفاصيله. والطريقة هي نفسها التي اخترتها لرأس الخازوق في الملاحظتين 4 و5.</p>

<h2>Q5 (جديد): الغطاء السفلي، أي المسافة من قاع القفص إلى قاع الخازوق</h2>
<p>النموذج لا يعرفه اليوم: طول القفص {TYPE['cageLength']:,.0f} = CUT-OFF − TOE، فالقفص ينزل حتى قاع الخازوق. لكي يقف القفص فوق القاع يحتاج النموذج مدخلاً جديداً، وسيُرفع كـ finding.</p>
<div class="row">{card("A", f"نفس الغطاء الجانبي ({COVER:g})", svg(TOE_A['A'][1], TOE_A['A'][2], TOE_A['A'][0], 'q5A') + f"<p>القفص يقصر {COVER:g} مم، ويصير قاعه عند {TOE + COVER / 1000:.3f}. لا يحتاج مدخلاً جديداً.</p>", True)}
{card("B", "مدخل خاص بالقاع", svg(TOE_A['B'][1], TOE_A['B'][2], TOE_A['B'][0], 'q5B') + f"<p>خانة جديدة في الـ preferences وفي جدول الأنواع. الرسم هنا بـ {BOTTOM_COVER['B']:g} مم مثالاً، ويصير قاع القفص عند {TOE + BOTTOM_COVER['B'] / 1000:.3f}.</p>")}</div>
<p class="src">التوصية من عندي: A، لأنها لا تزيد مدخلاً. إن كان مشروعك يطلب غطاءً سفلياً مختلفاً، فاختر B.</p>
<div id="lc"></div><script>{CHECK}</script></body></html>"""
open(OUT, "w", encoding="utf-8").write(page)
print("ok", {k: (round(v[1], 1), round(v[2], 1)) for k, v in TOE_A.items()}, "bars", LONG["pieces"][-1][2]["mark"], [b["mark"] for b in SP], RING["mark"])
