"""RebarX: the A1 sheet's right-hand column as agreed with the owner (2026-12-20, #1106 -7891703007).

Each block is its own frame, a gap between blocks, a small grey label at the top left and its content centred.
A block's height follows its content. Party blocks hold several logos, a name in English and Arabic, and an
address. The revision table grows upward with its header at the bottom. The reference table has two columns,
type and document number. The title block has three rows. An optional code block builds the drawing number from
its fields. The notes print the coordinate system (#1206). Each block can be shown or hidden and the blocks are
ordered by drag in Settings, saved per project; this page shows the owner's default order, bottom to top.

The frame is 10 mm in (#1118 -7891320655), with an ISO 5457 grid reference and centring marks. Every pile number
comes from the test vector "example-p1"; party names, logos and numbers are placeholders in brackets.

usage: python -I build.py <repo> <out.html> [column width, mm; 150 by default, 100 to 150 allowed]
"""
import html
import json
import os
import sys

REPO, OUT = sys.argv[1], sys.argv[2]
VEC = json.load(open(os.path.join(REPO, "tests", "RebarX.Core.Tests", "vectors", "pile_schedule.json"), encoding="utf-8"))
CASE = [c for c in VEC["cases"] if c["id"] == "example-p1"][0]["input"]
PREF, TYPE = CASE["preferences"], CASE["types"][0]
PILES = CASE["piles"]
assert TYPE["mark"] == "P1" and len(PILES) == TYPE["piles"] == 24

W, H, M = 841.0, 594.0, 10.0                  # A1 landscape, frame 10 mm (#1118)
RW = float(sys.argv[3]) if len(sys.argv) > 3 else 150.0  # the column: vertical, 150 mm by default (#1106 -7902054322)
XR = W - M - RW
assert abs(XR + RW - (W - M)) < 1e-9
GAP = 2.0                                     # between blocks (the session's own value; adjustable)
LBL = 4.0                                     # the grey label's band at the top of each block

o = []
def e(s): return html.escape(str(s))
def t(x, y, s, size=2.5, anchor="start", bold=False, cls="ink"):
    o.append(f'<text x="{x:.2f}" y="{y:.2f}" font-size="{size}" text-anchor="{anchor}" class="{cls}"'
             f'{" font-weight=\"700\"" if bold else ""}>{e(s)}</text>')
def rect(x, y, w, h, sw=0.25, cls="ln", dash=None):
    o.append(f'<rect x="{x:.2f}" y="{y:.2f}" width="{w:.2f}" height="{h:.2f}" fill="none" class="{cls}" stroke-width="{sw}"'
             f'{f" stroke-dasharray=\"{dash}\"" if dash else ""}/>')
def line(x1, y1, x2, y2, sw=0.25):
    o.append(f'<line x1="{x1:.2f}" y1="{y1:.2f}" x2="{x2:.2f}" y2="{y2:.2f}" class="ln" stroke-width="{sw}"/>')

# ---- paper, frame, ISO 5457 grid reference, centring marks --------------------------------------------------
# ISO 5457: fields 50 mm long, counted from the centring marks; numbers along the long side, letters (no I, O)
# along the short side; A1 has 16 x 12 fields. The outermost field takes what is left over.
rect(0, 0, W, H, 0.18, "edge")
rect(M, M, W - 2 * M, H - 2 * M, 0.7)
def fields(lo, hi, n):
    mid, half = (lo + hi) / 2, n // 2
    cuts = [mid + k * 50 for k in range(-(half - 1), half)]
    return [lo] + cuts + [hi]
XS, YS = fields(M, W - M, 16), fields(M, H - M, 12)
assert len(XS) == 17 and len(YS) == 13 and XS[1] - XS[0] > 50 and YS[1] - YS[0] < 50
LET = "ABCDEFGHJKLM"
for x in XS[1:-1]:
    line(x, 5, x, M); line(x, H - M, x, H - 5)
for i in range(16):
    x = (XS[i] + XS[i + 1]) / 2
    t(x, M - 3, i + 1, 2.5, "middle"); t(x, H - 3.2, i + 1, 2.5, "middle")
for yy in YS[1:-1]:
    line(5, yy, M, yy); line(W - M, yy, W - 5, yy)
for j in range(12):
    yy = (YS[j] + YS[j + 1]) / 2 + 0.9
    t(M / 2, yy, LET[j], 2.5, "middle"); t(W - M / 2, yy, LET[j], 2.5, "middle")
for (x1, y1, x2, y2) in [(W / 2, 0, W / 2, M + 5), (W / 2, H, W / 2, H - M - 5), (0, H / 2, M + 5, H / 2), (W, H / 2, W - M - 5, H / 2)]:
    line(x1, y1, x2, y2, 0.7)

# drawing area placeholder
rect(M + 8, M + 8, XR - M - 16, H - 2 * M - 16, 0.25, "fl", "3 2")
t((M + XR) / 2, H / 2 - 4, "DRAWING AREA", 5, "middle", cls="faint")
t((M + XR) / 2, H / 2 + 4, "ELEVATION · SECTIONS · BAR SCHEDULE (SHEET 2, #788)", 2.5, "middle", cls="faint")

# ---- the blocks' content --------------------------------------------------------------------------------------
CX = XR + RW / 2
PARTIES = {   # role label, logos, English name, Arabic name, address
    "contractor": ("CONTRACTOR", 2, "[CONTRACTOR A] – [CONTRACTOR B] JV", "[اسم تحالف المقاول بالعربية]", "[ADDRESS · CITY]"),
    "contractor_designer": ("CONTRACTOR'S DESIGNER", 1, "[DESIGN OFFICE NAME]", "[اسم مكتب التصميم بالعربية]", "[ADDRESS · CITY]"),
    "owner_consultant": ("OWNER'S CONSULTANT", 1, "[CONSULTANT NAME]", "[اسم الاستشاري بالعربية]", "[ADDRESS · CITY]"),
    "owner_designer": ("OWNER'S DESIGNER", 1, "[DESIGN OFFICE NAME]", "[اسم مكتب التصميم بالعربية]", "[ADDRESS · CITY]"),
    "pmo": ("PROJECT MANAGEMENT (PMO)", 1, "[PMO COMPANY NAME]", "[اسم إدارة المشروع بالعربية]", "[ADDRESS · CITY]"),
    "owner": ("OWNER", 2, "[OWNER NAME]", "[اسم المالك بالعربية]", "[ADDRESS · CITY]"),
}
CODE = [("PROJECT", "PRJ"), ("ORIGINATOR", "[ORG]"), ("ZONE", "Z1"), ("DISCIPLINE", "ST"), ("TYPE", "DR"),
        ("PILE TYPE", TYPE["mark"]), ("NUMBER", "0002")]
DRAWING_NO = "-".join(v for _, v in CODE)
REV_COLS = [("REV", 14), ("DATE", 26), ("DESCRIPTION", RW - 14 - 26 - 3 * 20), ("BY", 20), ("CHK", 20), ("APP", 20)]
REV_ROWS, REVS = 5, [["0", "2026-12-20", "FIRST ISSUE FOR APPROVAL", "[AB]", "[CD]", "[EF]"]]
REFS = [("GENERAL ARRANGEMENT", "[GA-000]"), ("GEOTECHNICAL REPORT", "[GI-000]"),
        ("PILING LAYOUT AND SCHEDULE", "[ST-100]"), ("PILE CAP DETAILS", "[ST-110]")]
lap = lambda k, d: f"{PREF[k]:g}d = {PREF[k] * d:,.0f} mm (T{d:g})"
lon_d, sp_d, ring_d = CASE["longitudinal"][0]["bar"], CASE["spiral"][0]["bar"], CASE["ring"][0]["bar"]
assert PREF["spiralEndTurns"] == "OneAndAHalf" and PREF["cutLengthRounding"] == "TwentyFiveMm"
NOTES = ["ALL DIMENSIONS ARE IN mm AND LEVELS IN m. DO NOT SCALE.",
         "THIS SCHEDULE COMPLIES WITH BS 8666:2005.",
         "T: STEEL GRADE B500A, B500B OR B500C TO BS 4449.",
         f"COVER TO THE SPIRAL: {TYPE['cover']:g} mm.",
         f"LAPS: LONGITUDINAL {lap('lapLongitudinal', lon_d)}, SPIRAL {lap('lapSpiral', sp_d)},",
         f"   RINGS {lap('lapRing', ring_d)}.",
         f"BARS ARE CUT FROM {PREF['stockLength']:,.0f} mm STOCK LENGTHS; LONGER RUNS ARE LAPPED AS ABOVE.",
         "THE SPIRAL TAKES 1.5 EXTRA TURNS AT ITS TOP AND AT ITS BOTTOM; A CHANGE OF PITCH IS NOT AN END.",
         "RINGS ARE FIXED INSIDE THE LONGITUDINAL BARS.",
         "CUT LENGTHS ARE ROUNDED UP TO A MULTIPLE OF 25 mm.",
         "COORDINATES: [COORDINATE SYSTEM, e.g. UTM ZONE] · LEVELS: [VERTICAL DATUM] (#1206).",
         "PROJECT NOTES:",
         "[ANY LINE THE USER TYPES IN SETTINGS' PROJECT NOTES]"]
NL = 4.4

# heights follow content (mm); the key plan takes what is left
HEIGHTS = {"title": 16 + 10 + 10 + 14, "code": LBL + 12, "project": LBL + 18,
           "revisions": LBL + (REV_ROWS + 1) * 6, "references": LBL + (len(REFS) + 1) * 5.5,
           "notes": LBL + 3 + len(NOTES) * NL}
for k in PARTIES:
    HEIGHTS[k] = LBL + 10 + 3 * 3.6 + 1.5
ORDER = ["title", "code", "contractor", "contractor_designer", "owner_consultant", "owner_designer", "pmo",
         "project", "owner", "revisions", "references", "notes", "keyplan"]     # bottom to top, owner's default
used = sum(HEIGHTS[k] for k in ORDER[:-1]) + GAP * (len(ORDER) - 1)
HEIGHTS["keyplan"] = H - 2 * M - used
assert HEIGHTS["keyplan"] >= 100, HEIGHTS["keyplan"]
BOX, y = {}, H - M
for k in ORDER:
    BOX[k] = (y - HEIGHTS[k], HEIGHTS[k]); y -= HEIGHTS[k] + GAP
assert abs(BOX["keyplan"][0] - M) < 1e-9

def block(k, label):
    y0, h = BOX[k]
    o.append(f'<g data-block="{k}">')
    rect(XR, y0, RW, h, 0.5, "ln blk")
    if label: t(XR + 1.5, y0 + 2.6, label, 1.7, cls="mut")
    return y0, h
def end(): o.append("</g>")

for k, (role, nlogo, en, ar, addr) in PARTIES.items():
    y0, h = block(k, role)
    lw, lg = 34, 5
    lx = CX - (nlogo * lw + (nlogo - 1) * lg) / 2
    for i in range(nlogo):
        rect(lx + i * (lw + lg), y0 + LBL, lw, 9, 0.25, "fl", "1.5 1")
        t(lx + i * (lw + lg) + lw / 2, y0 + LBL + 5.4, "LOGO", 2.2, "middle", cls="faint")
    t(CX, y0 + LBL + 13, en, 2.8, "middle", True)
    t(CX, y0 + LBL + 16.6, ar, 2.6, "middle")
    t(CX, y0 + LBL + 20.2, addr, 1.9, "middle", cls="mut")
    end()

y0, h = block("project", "PROJECT")
t(CX, y0 + LBL + 5.5, "[PROJECT NAME IN ENGLISH]", 4.2, "middle", True)
t(CX, y0 + LBL + 11, "[اسم المشروع بالعربية]", 3.6, "middle")
t(CX, y0 + LBL + 15.8, "PROJECT NO. [PRJ-0000] · [LOCATION]", 2.0, "middle", cls="mut")
end()

# revisions: the header sits at the bottom, revision 0 just above it, later revisions stack upward
y0, h = block("revisions", "REVISIONS")
hy = y0 + h - 6
for r in range(REV_ROWS + 1):
    line(XR, hy - r * 6, XR + RW, hy - r * 6)
x = XR
for ci, (nm, w) in enumerate(REV_COLS):
    if ci: line(x, hy - REV_ROWS * 6, x, y0 + h)
    t(x + w / 2, hy + 4.1, nm, 1.9, "middle", True)
    for r, row in enumerate(REVS):
        t(x + w / 2, hy - r * 6 - 1.9, row[ci], 2.1, "middle")
    x += w
end()

# references: two columns, type and document number
y0, h = block("references", "REFERENCE DRAWINGS AND DOCUMENTS")
ty, c1 = y0 + LBL, RW * 0.62
for r in range(len(REFS) + 1):
    line(XR, ty + r * 5.5, XR + RW, ty + r * 5.5)
line(XR + c1, ty, XR + c1, y0 + h)
t(XR + c1 / 2, ty + 3.9, "TYPE", 1.9, "middle", True); t(XR + c1 + (RW - c1) / 2, ty + 3.9, "DOCUMENT NO.", 1.9, "middle", True)
for r, (ty_, no) in enumerate(REFS):
    t(XR + c1 / 2, ty + 5.5 * (r + 1) + 3.9, ty_, 2.1, "middle"); t(XR + c1 + (RW - c1) / 2, ty + 5.5 * (r + 1) + 3.9, no, 2.1, "middle")
end()

# notes: the model's nine from example-p1, the coordinate system, then the user's lines (left-aligned: prose)
y0, h = block("notes", "NOTES")
n = 0
for i, s in enumerate(NOTES):
    num = "" if s.startswith("   ") or s.startswith("PROJECT") or s.startswith("[") else f"{(n := n + 1)}."
    yy = y0 + LBL + 4 + i * NL
    if num: t(XR + 3, yy, num, 2.2)
    t(XR + 9, yy, s.strip(), 2.2, bold=s.startswith("PROJECT"))
end()

# key plan: every pile of example-p1 as a dot, north arrow, NTS
y0, h = block("keyplan", "KEY PLAN (NTS)")
xs, ys = [p["x"] for p in PILES], [p["y"] for p in PILES]
bx0, by0, bw, bh = XR + 25, y0 + 14, RW - 70, h - 30
s = min(bw / max(1e-9, max(xs) - min(xs)), bh / max(1e-9, max(ys) - min(ys)))
ox = bx0 + (bw - s * (max(xs) - min(xs))) / 2; oy = by0 + (bh - s * (max(ys) - min(ys))) / 2
for p in PILES:
    cx, cy = ox + (p["x"] - min(xs)) * s, oy + (max(ys) - p["y"]) * s
    o.append(f'<circle cx="{cx:.2f}" cy="{cy:.2f}" r="1.6" class="dot"/>')
    t(cx, cy - 2.6, p["mark"], 1.8, "middle")
ax, ay = XR + RW - 18, y0 + 22
o.append(f'<path d="M{ax} {ay - 9} L{ax - 3} {ay} L{ax} {ay - 2.5} L{ax + 3} {ay} Z" class="dot"/>')
t(ax, ay + 4.5, "N", 3.5, "middle", True)
t(CX, y0 + h - 5, f"PILE TYPE {TYPE['mark']}: THIS DRAWING ({len(PILES)} PILES)", 2.2, "middle")
end()

# optional code block: the drawing number is built from these fields
y0, h = block("code", "DRAWING NUMBER CODE (OPTIONAL)")
cw = RW / len(CODE)
for i, (lb, v) in enumerate(CODE):
    x = XR + i * cw
    if i: line(x, y0 + LBL, x, y0 + h)
    t(x + cw / 2, y0 + LBL + 3.2, lb, 1.6, "middle", cls="mut")
    t(x + cw / 2, y0 + LBL + 9, v, 2.8, "middle", True)
line(XR, y0 + LBL, XR + RW, y0 + LBL)
end()

# title block, by ISO 7200's zones as the owner listed them (2026-12-21), top to bottom: the title zone (the element
# and the drawing's title; the project's name has its own block), the approvals, the technical data, and at the
# bottom the identification zone (drawing number, revision, date), where it is seen first when the sheets are leafed
y0, h = block("title", None)
def cell(x, yy, w, hh, label, value, vs=2.6, bold=False):
    rect(x, yy, w, hh, 0.25)
    t(x + 1.5, yy + 2.6, label, 1.7, cls="mut")
    t(x + w / 2, yy + hh - 2.4, value, vs, "middle", bold)
t(XR + 1.5, y0 + 2.6, "DRAWING TITLE", 1.7, cls="mut")
t(CX, y0 + 8.6, f"PILE TYPE {TYPE['mark']}: REINFORCEMENT DETAILS", 3.6, "middle", True)
t(CX, y0 + 13.4, f"{TYPE['piles']} PILES · DIA. {TYPE['diameter']:,.0f} · CAGE {TYPE['cageLength']:,.0f} · ELEVATION, SECTIONS AND BAR SCHEDULE", 2.1, "middle")
q = RW / 4
for i, (lb, v) in enumerate([("DRAWN", "[AB]"), ("REVIEWED", "[CD]"), ("APPROVED", "[EF]")]):
    cell(XR + i * RW / 3, y0 + 16, RW / 3, 10, lb, v)
for i, (lb, v) in enumerate([("SCALE", "AS SHOWN"), ("SHEET SIZE", "A1"), ("UNITS", "mm / m"), ("SHEET", "2 OF 3")]):
    cell(XR + i * q, y0 + 26, q, 10, lb, v)
REV_NOW, DATE_NOW = REVS[-1][0], REVS[-1][1]
cell(XR, y0 + 36, 2 * q, 14, "DRAWING NO.", DRAWING_NO, 4.0, True)
cell(XR + 2 * q, y0 + 36, q / 2, 14, "REV.", REV_NOW, 4.0, True)
cell(XR + 2.5 * q, y0 + 36, 1.5 * q, 14, "DATE", DATE_NOW, 3)
end()
assert DRAWING_NO == "PRJ-[ORG]-Z1-ST-DR-P1-0002"

CHECK = r"""
(function(){const svg=document.querySelector('svg');const res=[];
const inside=(a,b)=>a.x>=b.x-0.05&&a.y>=b.y-0.05&&a.x+a.width<=b.x+b.width+0.05&&a.y+a.height<=b.y+b.height+0.05;
const hit=(a,b)=>a.x<b.x+b.width-0.05&&b.x<a.x+a.width-0.05&&a.y<b.y+b.height-0.05&&b.y<a.y+a.height-0.05;
const all=[...svg.querySelectorAll('text')].map(n=>({n,b:n.getBBox(),g:n.closest('g[data-block]')}));
for(const g of svg.querySelectorAll('g[data-block]')){const r=g.querySelector('rect.blk').getBBox();
 for(const a of all.filter(a=>a.g===g)) if(!inside(a.b,r)) res.push('edge '+g.dataset.block+': '+a.n.textContent);}
const blocks=[...svg.querySelectorAll('rect.blk')].map(r=>r.getBBox());
for(let i=0;i<blocks.length;i++)for(let j=i+1;j<blocks.length;j++) if(hit(blocks[i],blocks[j])) res.push('blocks overlap '+i+','+j);
for(let i=0;i<all.length;i++)for(let j=i+1;j<all.length;j++) if(hit(all[i].b,all[j].b)) res.push('overlap: '+all[i].n.textContent+' | '+all[j].n.textContent);
window.__layout={texts:all.length,problems:res};document.getElementById('lc').textContent=res.length?('layout: '+res.length+' problems'):('layout check: clean ('+all.length+' texts)');})();
"""
svg = f'<svg viewBox="0 0 {W:g} {H:g}" xmlns="http://www.w3.org/2000/svg" role="img" aria-label="A1 sheet example">' + "".join(o) + "</svg>"
LEG = [("كل block", "إطار مستقل، وبين كل block والذي يليه 2 مم. اسمه بالرمادي أعلى اليسار، ومحتواه في المنتصف. ارتفاعه يتبع محتواه، ويمكن تعديله."),
       ("Settings", "مكان الـ blocks: عمود رأسي بطول الجانب الأيمن بعرض 100 إلى 150 مم (الافتراضي 150، المرسوم هنا)، أو جدول أفقي بعرض 180 إلى 200 مم في الركن السفلي الأيمن. وإظهار أو إخفاء كل block، وترتيبها بالسحب، ويُحفظ مع المشروع. هنا ترتيبك الافتراضي من أسفل لأعلى."),
       ("الجهات الست", "جدول جهات: لكل دور شعار أو أكثر (هنا تحالف المقاول والمالك بشعارين)، والاسم بالإنجليزية والعربية، والعنوان."),
       ("Revisions", "يكبر للأعلى: الرأس في الأسفل، والمراجعة 0 فوقه مباشرة، وكل مراجعة جديدة فوق التي قبلها. الأعمدة قابلة للتعديل."),
       ("Reference", "عمودان فقط: النوع ورقم المستند."),
       ("Notes", "ملاحظات RebarX التسع (هنا من مثال P1)، ثم نظام الإحداثيات والمنسوب (#1206)، ثم سطور PROJECT NOTES."),
       ("Drawing number code", "اختياري: حقول يُبنى منها رقم اللوحة. الرقم في جدول العنوان هنا هو الحقول موصولة بشرطة."),
       ("جدول العنوان", "بمناطق ISO 7200 من أعلى لأسفل: العنوان (العنصر واسم اللوحة)؛ رسم وراجع واعتمد؛ المقياس ومقاس الورقة والوحدات ورقم الورقة؛ وفي الأسفل التعريف: رقم اللوحة والمراجعة والتاريخ. اسم المشروع والشعارات في blocks فوقه."),
       ("الإطار", "10 مم من كل جانب، وعليه شبكة ISO 5457: خانات 50 مم تبدأ من علامات المنتصف، 16 رقماً على الطول و12 حرفاً على العرض (بلا I وO). هذا ما أعرفه من المعيار، ويُراجع على نصه.")]
page = f"""<!DOCTYPE html><html lang="ar" dir="rtl"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>RebarX: مثال كامل للوحة A1</title><style>
body{{font-family:Segoe UI,system-ui,sans-serif;margin:0;padding:24px;background:#f4f4f2;color:#1d1d1b;line-height:1.7}}
@media (prefers-color-scheme:dark){{body{{background:#1f1f1e;color:#e8e8e6}} .note{{color:#b8b8b4}}}}
h1{{font-size:22px;font-weight:500;margin:0 0 4px}} .note{{color:#5e5e5a;font-size:14px;margin:0 0 16px}}
.sheet{{background:#fff;box-shadow:0 0 0 1px #ccc;max-width:1400px}} svg{{direction:ltr;display:block;width:100%;height:auto;font-family:Segoe UI,Arial,sans-serif}}
.ink{{fill:#111}} .mut{{fill:#777}} .faint{{fill:#9a9a9a}} .fl{{stroke:#9a9a9a}} .ln{{stroke:#111}} .edge{{stroke:#bbb}} .dot{{fill:#111}}
table{{border-collapse:collapse;margin-top:16px;font-size:14px;max-width:1400px}} td{{border-top:1px solid #8884;padding:6px 10px;vertical-align:top}} td:first-child{{font-weight:500;white-space:nowrap}}
#lc{{font-size:12px;color:#888;margin-top:8px}}
</style></head><body><h1>مثال كامل للوحة A1: الـ blocks بالشكل الذي اتفقنا عليه</h1>
<p class="note">ورقة A1 بمقياسها الحقيقي (841 × 594 مم). أرقام الخوازيق والملاحظات من مثال P1 في اختبارات RebarX. كل اسم أو شعار أو رقم بين أقواس مكان ما تكتبه أنت في Settings.</p>
<div class="sheet">{svg}</div><div id="lc"></div><table>{"".join(f"<tr><td>{a}</td><td>{b}</td></tr>" for a, b in LEG)}</table>
<script>{CHECK}</script></body></html>"""
open(OUT, "w", encoding="utf-8").write(page)
print("ok", ascii(OUT), {k: round(v, 1) for k, v in HEIGHTS.items()})
