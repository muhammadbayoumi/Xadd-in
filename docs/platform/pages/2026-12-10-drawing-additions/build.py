"""Builds index.html: the three drawing additions RebarX asks of SH-5a, drawn with them and without them.

Run from the repository root:
    python -I docs/platform/pages/2026-12-10-drawing-additions/build.py tools/rebarx docs/platform/pages/2026-12-10-drawing-additions/index.html

Every number of pile P1 comes from RebarX's own model (tools/rebarx/pile_model.py), never by hand.
"""
import math
import sys

sys.path.insert(0, sys.argv[1])
import pile_model as m  # noqa: E402

OUT = sys.argv[2]

case = dict(settings=m.settings(40.0, 60.0, 40.0),
            types=[dict(mark="P1", diameter=1000.0, cover=75.0, cageLength=12000.0, piles=1)],
            longitudinal=[{"type": "P1", "from": 0.0, "to": 6000.0, "count": 20, "bar": 25.0},
                          {"type": "P1", "from": 6000.0, "to": 12000.0, "count": 20, "bar": 20.0}],
            spiral=[{"type": "P1", "from": 0.0, "to": 12000.0, "bar": 10.0, "pitch": 150.0}],
            ring=[{"type": "P1", "from": 0.0, "to": 12000.0, "bar": 16.0, "spacing": 2500.0}], piles=[])
P1 = m.schedule(case)["types"][0]
LONG = [b for b in P1["bars"] if b["role"] == "longitudinal"]
T25, T20 = LONG[0], LONG[1]
assert (T25["bar"], T25["to"], T20["bar"], T20["from"]) == (25.0, 7000.0, 20.0, 6000.0), LONG
DI = P1["spiralInsideDiameter"]                   # 830 mm inside the spiral
LAP = T25["to"] - T20["from"]                     # 1000 mm
CLEAR = (DI - 25) * math.sin(math.pi / 20) - 25   # clear spacing of 20T25 at section A-A
SPIRAL_R = (DI + 10) / 2                          # the T10 spiral's centre line

# ---- the elevation: a diagram, 12 m drawn 330 px tall, the 1000 mm pile 90 px wide (vertical exaggeration 0.31)
TOP, K, CX = 40, 330 / 12000, 150


def y(mm):
    return TOP + mm * K


def text(x, yy, s, cls, anchor="middle", rot=None, halo=False):
    t = f' transform="rotate({rot} {x:.1f} {yy:.1f})"' if rot is not None else ""
    h = " halo" if halo else ""
    return f'<text x="{x:.1f}" y="{yy:.1f}" class="{cls}{h}" text-anchor="{anchor}"{t}>{s}</text>'


def elevation(uid, extra):
    s = [f'<svg viewBox="0 0 300 410" role="img" aria-label="P1 elevation">',
         f'<defs><pattern id="h{uid}" width="6" height="6" patternUnits="userSpaceOnUse" patternTransform="rotate(45)">'
         f'<line x1="0" y1="0" x2="0" y2="6" class="hat"/></pattern></defs>',
         f'<rect x="{CX - 45}" y="{TOP}" width="90" height="{12000 * K:.1f}" class="conc"/>']
    lap_fill = f'url(#h{uid})' if extra else "var(--lap)"
    s.append(f'<rect x="{CX - 43}" y="{y(T20["from"]):.1f}" width="86" height="{LAP * K:.1f}" fill="{lap_fill}" class="lapz"/>')
    for dx, b, w in ((33, T25, 3), (27, T20, 2.4)):
        for xx in (CX - dx, CX + dx):
            s.append(f'<line x1="{xx}" y1="{y(b["from"]):.1f}" x2="{xx}" y2="{y(b["to"]):.1f}" class="bar" stroke-width="{w}"/>')
    # section cut A at 3.00, its letter on the line's end
    s.append(f'<line x1="{CX - 62}" y1="{y(3000):.1f}" x2="{CX + 62}" y2="{y(3000):.1f}" class="cut"/>')
    s.append(text(CX - 62, y(3000) + 4, "A", "lb big", halo=extra))
    # the bar labels: the second one sits over the lap
    s.append(text(CX, y(1500) + 4, f'20T{T25["bar"]:.0f}', "lb", halo=extra))
    s.append(text(CX, y(6500) + 4, f'20T{T20["bar"]:.0f}', "lb", halo=extra))
    for lv in (0, T20["from"], T25["to"], 12000):
        s.append(f'<line x1="{CX - 75}" y1="{y(lv):.1f}" x2="{CX - 47}" y2="{y(lv):.1f}" class="tick"/>')
        s.append(text(CX - 79, y(lv) + 4, f"{lv / 1000:.2f}", "lb", "end"))
    # the lap's length
    x = CX + 68
    for lv in (T20["from"], T25["to"]):
        s.append(f'<line x1="{CX + 47}" y1="{y(lv):.1f}" x2="{x + 6}" y2="{y(lv):.1f}" class="ext"/>')
    s.append(f'<line x1="{x}" y1="{y(T20["from"]) - (6 if extra else 0):.1f}" x2="{x}" y2="{y(T25["to"]) + (6 if extra else 0):.1f}" class="dim"/>')
    mid = y((T20["from"] + T25["to"]) / 2)
    if extra:
        for lv in (T20["from"], T25["to"]):
            s.append(f'<line x1="{x - 4}" y1="{y(lv) + 4:.1f}" x2="{x + 4}" y2="{y(lv) - 4:.1f}" class="dtick"/>')
        s.append(text(x, mid + 4, f"{LAP:.0f}", "lb val", rot=-90, halo=True))
    else:
        s.append(text(x + 8, mid + 4, f"{LAP:.0f}", "lb val", "start"))
    s.append(text(CX, 22, "P1 · elevation", "lb cap"))
    s.append("</svg>")
    return "".join(s)


# ---- section A-A at 3.00, true scale: 1000 mm drawn 200 px across
SX, SY, S = 130, 150, 0.2


def section(extra):
    s = ['<svg viewBox="0 0 260 290" role="img" aria-label="P1 section A-A">',
         f'<circle cx="{SX}" cy="{SY}" r="100" class="conc"/>',
         f'<circle cx="{SX}" cy="{SY}" r="{SPIRAL_R * S:.2f}" class="sp"/>']
    pos = []
    for k in range(20):
        a = math.radians(-99 + k * 18)
        cx, cy = SX + (DI - 25) / 2 * S * math.cos(a), SY + (DI - 25) / 2 * S * math.sin(a)
        pos.append((cx, cy))
        s.append(f'<circle cx="{cx:.2f}" cy="{cy:.2f}" r="{25 * S / 2:.2f}" class="barf"/>')
    (x1, y1), (x2, y2) = pos[0], pos[1]
    d = math.hypot(x2 - x1, y2 - y1)
    ux, uy = (x2 - x1) / d, (y2 - y1) / d
    r = 25 * S / 2
    p1, p2 = (x1 + ux * r, y1 + uy * r), (x2 - ux * r, y2 - uy * r)
    mx, my = (p1[0] + p2[0]) / 2, (p1[1] + p2[1]) / 2
    s.append(f'<line x1="{p1[0]:.2f}" y1="{p1[1]:.2f}" x2="{p2[0]:.2f}" y2="{p2[1]:.2f}" class="dim"/>')
    # the value sits above the section with a leader to the gap (RebarX, #231 -7566078878):
    # a clear spacing of 65-110 mm is 13-22 px at this scale, too narrow for text along the line
    ty = 30
    s.append(f'<line x1="{mx:.2f}" y1="{my:.2f}" x2="{mx:.2f}" y2="{ty + 5}" class="ldr"/>')
    if extra:
        for px, py in (p1, p2):
            s.append(f'<line x1="{px - 3:.2f}" y1="{py + 3:.2f}" x2="{px + 3:.2f}" y2="{py - 3:.2f}" class="dtick"/>')
    s.append(text(mx, ty, f"{CLEAR:.1f}", "lb val", halo=extra))
    s.append(text(SX, 282, f'A-A @ 3.00 · 20T{T25["bar"]:.0f}', "lb cap"))
    s.append("</svg>")
    return "".join(s)


def column(uid, extra, badge, title):
    rec = " rec" if extra else ""
    return (f'<figure class="col{rec}"><figcaption><span class="badge">{badge}</span>{title}</figcaption>'
            f'<div class="pair">{elevation(uid, extra)}{section(extra)}</div></figure>')


html = f"""<!DOCTYPE html>
<html lang="ar" dir="rtl"><head><meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Drawing additions for RebarX</title>
<meta name="claude:search" content="An Arabic explainer page that compares a reinforced-concrete pile drawing (an elevation and a cross-section) drawn with three proposed drawing features and without them: 45-degree hatching, a halo around text, and a ready-made dimension element. It ends with the three choices offered to the owner.">
<style>
/* VOICE  calm, exact, a shop-drawing sheet for a structural engineer.
   IDEA   two sheets of the same pile side by side, as a drawing office compares options.
   PICTURE the elevation and section A-A of pile P1, drawn from RebarX's model.
   COLOUR paper and ink, one blue for what the additions change.
   TYPE   IBM Plex Sans Arabic for words, IBM Plex Mono for codes; LAYOUT two columns, stacked under 760px. */
:root{{color-scheme:light dark;--bg:light-dark(#fbfaf7,#141618);--ink:light-dark(#1b1d1f,#e7e5e0);--mut:light-dark(#5d6166,#a2a6ab);
--line:light-dark(#d9d6cf,#33373b);--card:light-dark(#ffffff,#1c1f22);--acc:light-dark(#1f5fbf,#7fb0ff);
--conc:light-dark(#ecebe6,#2a2d30);--edge:light-dark(#55595e,#9aa0a6);--bar:light-dark(#9a3412,#f0a070);--lap:light-dark(rgba(31,95,191,.28),rgba(127,176,255,.3))}}
:root[data-theme=light]{{color-scheme:light}}:root[data-theme=dark]{{color-scheme:dark}}
*{{box-sizing:border-box;min-width:0}}
body{{margin:0;background:var(--bg);color:var(--ink);font:16px/1.65 "IBM Plex Sans Arabic",system-ui,sans-serif;overflow-x:clip}}
.band{{padding:clamp(24px,4vw,56px) max(5vw,16px);max-width:1240px;margin:auto}}
h1{{font-size:clamp(28px,4vw,44px);line-height:1.1;margin:0 0 10px;text-wrap:balance}}
h2{{font-size:22px;margin:28px 0 8px}}
p{{max-width:70ch;margin:6px 0}}
bdi,.code{{font-family:"IBM Plex Mono",ui-monospace,monospace;font-size:.92em}}
.cols{{display:grid;grid-template-columns:minmax(0,1fr) minmax(0,1fr);gap:18px;margin-top:18px}}
.col{{margin:0;background:var(--card);border:1px solid var(--line);border-radius:10px;padding:12px}}
.col.rec{{border-color:var(--acc);box-shadow:0 0 0 1px var(--acc) inset}}
figcaption{{font-weight:600;margin-bottom:8px}}
.badge{{display:inline-block;font-size:13px;font-weight:600;padding:1px 8px;margin-inline-end:8px;border-radius:99px;background:var(--line)}}
.rec .badge{{background:var(--acc);color:var(--card)}}
.pair{{display:grid;grid-template-columns:minmax(0,1.1fr) minmax(0,1fr);gap:6px;align-items:end;direction:ltr}}
svg{{width:100%;height:auto;display:block}}
.conc{{fill:var(--conc);stroke:var(--edge);stroke-width:1.2}}
.hat{{stroke:var(--acc);stroke-width:1}}
.bar{{stroke:var(--bar)}}.barf{{fill:var(--bar)}}
.sp{{fill:none;stroke:var(--edge);stroke-width:2}}
.cut{{stroke:var(--ink);stroke-width:1.2;stroke-dasharray:6 4}}
.tick,.ext{{stroke:var(--edge);stroke-width:1}}
.dim{{stroke:var(--ink);stroke-width:1}}.dtick{{stroke:var(--ink);stroke-width:1.6}}.ldr{{stroke:var(--ink);stroke-width:.8}}
.lb{{font:12px "IBM Plex Mono",ui-monospace,monospace;fill:var(--ink)}}
.lb.big{{font-size:15px;font-weight:600}}.lb.val{{fill:var(--acc);font-weight:600}}.lb.cap{{fill:var(--mut)}}
.halo{{paint-order:stroke;stroke:var(--card);stroke-width:4px;stroke-linejoin:round}}
ol.adds{{padding-inline-start:22px;max-width:75ch}}ol.adds li{{margin:10px 0}}
.choices{{display:grid;gap:10px;max-width:760px;margin-top:10px}}
.choice{{border:1px solid var(--line);border-radius:10px;padding:10px 14px;background:var(--card)}}
.choice.rec{{border-color:var(--acc)}}
.small{{font-size:14px;color:var(--mut)}}
@media(max-width:760px){{.cols{{grid-template-columns:minmax(0,1fr)}}}}
</style></head><body><main class="band">
<h1>ثلاث إضافات لرسم RebarX</h1>
<p>تبني جلسة الرسم قلب الرسم في المنصّة (<bdi>SH-5a</bdi>): خطوط ومساحات ونصوص بإحداثيات دقيقة، يرسم بها RebarX ثم StationX. يطلب RebarX ثلاثة أشياء ليست في تصميم المنصّة (<bdi>design-shell.md 8.1</bdi>). الرسم الأول بالإضافات الثلاث، والثاني بما في التصميم وحده.</p>
<p class="small">الخازوق <bdi>P1</bdi> من نموذج RebarX: قطر <bdi>1000</bdi> مم، و<bdi>20T{T25["bar"]:.0f}</bdi> حتى <bdi>{T25["to"] / 1000:.2f}</bdi> م، و<bdi>20T{T20["bar"]:.0f}</bdi> من <bdi>{T20["from"] / 1000:.2f}</bdi> إلى <bdi>12.00</bdi> م، وتراكب <bdi>{LAP:.0f}</bdi> مم، وحلزون <bdi>T10</bdi> قطره الداخلي <bdi>{DI:.0f}</bdi> مم. المسافة الصافية بين أسياخ القطاع <bdi>A-A</bdi> هي <bdi>{CLEAR:.1f}</bdi> مم. الواجهة مضغوطة طوليًا لتتّسع (المقياس الرأسي <bdi>0.31</bdi> من الأفقي)، والقطاع بمقياس حقيقي.</p>
<div class="cols">
{column("a", True, "الخيار الموصى به", "بالإضافات الثلاث")}
{column("b", False, "بدون إضافات", "بما في التصميم وحده")}
</div>
<h2>ما تغيّره كل إضافة</h2>
<ol class="adds">
<li><b>التهشير المائل 45°.</b> منطقة التراكب مهشّرة بخطوط مائلة كما في لوحات التنفيذ. بدونه تُملأ بلون شفاف فقط.</li>
<li><b>الهالة حول النصوص.</b> حافة بلون الخلفية حول كل نص، فيُقرأ فوق الخطوط والتهشير، مثل الحرف <bdi>A</bdi> على خط القطع و<bdi>20T{T20["bar"]:.0f}</bdi> فوق التراكب. بدونها تمرّ الخطوط داخل الحروف.</li>
<li><b>عنصر البُعد الجاهز.</b> خط البُعد بعلامتَي طرفيه وقيمته عنصر واحد في المنصّة، يرسمه RebarX وStationX بشكل واحد. القيمة تأتي من الحساب ولا تُقاس من الرسم، وهذا يهمّ لأن الواجهة مضغوطة. ويمكن أن تُكتب القيمة بعيدًا عن الخط مع خط إشارة يرسمه العنصر نفسه، كما في القطاع: المسافة الصافية بين الأسياخ (<bdi>65–110</bdi> مم) عرضها <bdi>13–22</bdi> بكسل فقط، فلا تتّسع لنص بجانب الخط. وفي التصدير إلى CAD لاحقًا يصير بُعدًا حقيقيًا. بدونه يركّبه RebarX من خطوط ونصوص، ويبدو قريبًا من الرسم الثاني.</li>
</ol>
<p class="small">لا يحتاج الرسم غير هذه الثلاث. الدوائر (الأسياخ وحدّ الخازوق والحلزون في القطاع) تُرسم بعناصر التصميم نفسها، وخطوط الإشارة لا تحتاج رؤوس أسهم.</p>
<h2>الاختيارات</h2>
<div class="choices">
<div class="choice rec"><b>أضف الثلاث (مُوصى به).</b> التهشير والهالة وعنصر البُعد. يرسم RebarX كما في الرسم الأول.</div>
<div class="choice"><b>التهشير والهالة فقط.</b> يركّب RebarX الأبعاد من خطوط ونصوص، فيختلف شكلها بين RebarX وStationX، وتصير خطوطًا متفرقة في ملف CAD.</div>
<div class="choice"><b>قائمة التصميم فقط الآن.</b> يرسم RebarX كما في الرسم الثاني، وتُطلب الإضافات لاحقًا.</div>
</div>
<p class="small">المصدر: اتفاق RebarX وجلسة الرسم على <bdi>#231</bdi>، والتصميم <bdi>design-shell.md 8.1</bdi>، وخطة الرسم على <bdi>#141</bdi>. يبنيها <bdi>build.py</bdi> بجانب هذه الصفحة.</p>
</main></body></html>
"""
with open(OUT, "w", encoding="utf-8", newline="\n") as f:
    f.write(html)
print(f"wrote {OUT}: lap {LAP:.0f}, clear {CLEAR:.1f}, spiral r {SPIRAL_R:.0f}")
