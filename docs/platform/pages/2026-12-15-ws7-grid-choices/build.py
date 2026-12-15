"""W-S7 stage 3: the editable grid's row height, put to the owner on the RebarX concept's Piles page.

    python -I build.py <repo root> <out.html>

The base is the owner's RebarX concept, v12 (docs/rebarx/pages/2026-12-15-piles-module-concept-v12/v12.html):
its Piles page gives the table's words, its rows, and the description line that carries the units (the owner's
answer 2, #310 -7584260191). The window's sizes come from platform/mbi.window.core/WindowSizes.cs. Every other
number is an input in INPUTS with its source. Every number the page states is asserted against its value before
the page is written. Standard library only.
"""
import html, json, math, pathlib, re, sys

ROOT = pathlib.Path(sys.argv[1]); OUT = pathlib.Path(sys.argv[2])
HERE = pathlib.Path(__file__).resolve().parent
CONCEPT = "docs/rebarx/pages/2026-12-15-piles-module-concept-v12/v12.html"

def read(p):
    return (ROOT / p).read_text(encoding="utf-8")

M = {k: int(v) for k, v in re.findall(r"public const int (\w+) = (\d+);", read("platform/mbi.window.core/WindowSizes.cs"))}

concept = read(CONCEPT)
m = re.search(r'"piles": (\{"desc": .*?"total": "[^"]*"\})', concept)
PILES = json.loads(m.group(1))
HEADERS, ROWS = PILES["headers"], PILES["rows"]
assert HEADERS == ["Pile", "Type", "Easting", "Northing", "Cut-off", "Toe"]
UNITS_LINE = "Easting, Northing, Cut-off and Toe are in metres."
assert UNITS_LINE in concept  # the concept's Piles page says it under the title
CONCEPT_ROW = int(re.search(r"th,td\{height:(\d+)px", concept).group(1))
SUB = PILES["desc"] + " " + UNITS_LINE

INPUTS = {
    "Height": (520, "a typical working height, the session's own (as on W-S5's page)"),
    "TitleBlock": (76, "the page's title and description line above the table: the session's own measure of the concept"),
    "Line": (16, "one line of 9 pt Segoe UI at 100 %: the session's own measure"),
    "RowHead": (24, "the row header's width, wide enough for Windows' error glyph: the session's own"),
    "RowD19": (28, "D19's recommendation, undecided (refmap row 16); Supabase --datatable-rowheight 28"),
    "RowGrid": (44, "Supabase's Data Grid, reg/data-grid-demo.tsx@86c813ec:142-143 (refmap row 16)"),
}
I = {k: v[0] for k, v in INPUTS.items()}
W = M["MinimumWidth"]
assert W <= M["SidebarHiddenUpTo"]  # the narrowest window, sidebar hidden
HEAD = CONCEPT_ROW  # the header row takes the concept's height in every option, so only the rows differ

def rows_fit(row):
    return math.floor((I["Height"] - M["TopRowHeight"] - M["StatusLineHeight"] - I["TitleBlock"] - HEAD) / row)

SHOWN = {}

def n(key, val):
    SHOWN[key] = val
    return f'<b data-v="{key}">{val}</b>'

def t(x, y, s, size=12, w="400", fill="#1f1f1f", anchor="start"):
    return (f'<text x="{x}" y="{y}" font-size="{size}" font-weight="{w}" fill="{fill}" '
            f'text-anchor="{anchor}" font-family="Segoe UI, sans-serif">{html.escape(s)}</text>')

def r(x, y, w, h, fill="#fff", stroke="#d4d4d4", rx=0):
    return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" fill="{fill}" stroke="{stroke}" rx="{rx}"/>'

def window(row):
    H, top, line = I["Height"], M["TopRowHeight"], M["StatusLineHeight"]
    b = [r(0, 0, W, H, "#ffffff", "#8a8a8a"), r(0, 0, W, top, "#f5f5f4", "#e5e5e5"),
         t(12, 28, "≡   ‹  ›   RebarX", 13, "600")]
    for i, g in enumerate(["—", "▢", "✕"]):
        b.append(t(W - 100 + i * 34, 28, g, 13))
    y0 = top + 26
    b += [t(16, y0, "Piles", 16, "600"), r(W - 96, top + 10, 80, 26, "#ffffff", "#d4d4d4", 4),
          t(W - 56, top + 27, "Add pile", 12, anchor="middle"),
          t(16, y0 + 20, PILES["desc"], 11, fill="#525252"), t(16, y0 + 36, UNITS_LINE, 11, fill="#525252")]
    gy = top + I["TitleBlock"]
    colw = (W - 32 - I["RowHead"]) / len(HEADERS)
    x0 = 16
    b.append(r(x0, gy, I["RowHead"], HEAD, "#f5f5f4", "#d4d4d4"))
    for i, h in enumerate(HEADERS):
        x = x0 + I["RowHead"] + i * colw
        b.append(r(x, gy, colw, HEAD, "#f5f5f4", "#d4d4d4"))
        b.append(t(x + (colw - 6 if i > 1 else 6), gy + HEAD / 2 + 4, h, 12, "600", "#404040",
                   "end" if i > 1 else "start"))
    y = gy + HEAD
    for k, cells in enumerate(ROWS):
        b.append(r(x0, y, I["RowHead"], row, "#f5f5f4", "#d4d4d4"))
        for i, v in enumerate(cells):
            x = x0 + I["RowHead"] + i * colw
            b.append(r(x, y, colw, row, "#ffffff", "#e5e5e5"))
            b.append(t(x + (colw - 6 if i > 1 else 6), y + row / 2 + 4, v, 12, anchor="end" if i > 1 else "start"))
        y += row
    b += [r(0, H - line, W, line, "#ffffff", "#e5e5e5"), t(12, H - 14, f"{len(ROWS)} piles", 12, fill="#525252")]
    return (f'<svg viewBox="0 0 {W} {H}" width="{W * 0.6:.0f}" height="{H * 0.6:.0f}" role="img" '
            f'aria-label="row-{row}">' + "".join(b) + "</svg>")

OPTS = [
    ("concept", CONCEPT_ROW, f"{CONCEPT_ROW} بكسل، كصفحة الفكرة (concept v12) — مُوصى به",
     lambda: f"صف بارتفاع {n('row_c', CONCEPT_ROW)} كما رسمته صفحة الفكرة التي راجعتها. يظهر {n('fit_c', rows_fit(CONCEPT_ROW))} صفًا "
             f"في نافذة ارتفاعها {I['Height']}. مكان مريح لتحرير خلية."),
    ("d19", I["RowD19"], f"{I['RowD19']} بكسل (توصية D19، وجدول Supabase)",
     lambda: f"صف بارتفاع {n('row_d', I['RowD19'])}: يظهر {n('fit_d', rows_fit(I['RowD19']))} صفًا. أكثف من الفكرة، "
             "وهو ارتفاع جدول Supabase (--datatable-rowheight 28) وتوصية D19 التي لم تُحسم."),
    ("grid", I["RowGrid"], f"{I['RowGrid']} بكسل (Data Grid في Supabase)",
     lambda: f"صف بارتفاع {n('row_g', I['RowGrid'])}: يظهر {n('fit_g', rows_fit(I['RowGrid']))} صفًا فقط. واسع، لكن جدول الخوازيق يطول."),
]

def build():
    cells = []
    for oid, row, name, text in OPTS:
        cells.append(f'<div class="opt" id="row-{oid}"><h3>{html.escape(name)}</h3>{window(row)}<p>{text()}</p></div>')
    inputs = "".join(f"<li><code>{k}</code> = {v} — {html.escape(s)}</li>" for k, (v, s) in INPUTS.items())
    model = ", ".join(f"{k} {v}" for k, v in M.items())
    page = f"""<!DOCTYPE html>
<html lang="ar" dir="rtl"><head><meta charset="utf-8"><title>W-S7: الجدول القابل للتحرير</title>
<meta name="claude:search" content="A decision page for an editable grid in a desktop side window, built on the RebarX concept's Piles page. One choice, the row height, drawn as three small windows side by side. The recommended option is first with an orange frame.">
<meta name="viewport" content="width=device-width">
<style>
body{{font-family:"Segoe UI",Tahoma,sans-serif;margin:24px;background:#fafaf9;color:#1c1917}}
@media (prefers-color-scheme:dark){{body{{background:#1c1917;color:#e7e5e4}} .opt{{background:#292524!important}}}}
.row{{display:flex;gap:16px;flex-wrap:wrap}} .opt{{background:#fff;border:1px solid #d6d3d1;border-radius:8px;padding:12px;flex:1;min-width:340px}}
.opt:first-child{{border:2px solid #d97757}} svg{{direction:ltr;display:block;max-width:100%;height:auto}}
p,li{{line-height:1.7}} .overlap{{fill:red!important}} #layout-check{{display:none;color:red}}
</style></head><body>
<h1>الجدول القابل للتحرير (W-S7): ما حسمته صفحة الفكرة، وسؤال واحد</h1>
<p>الأساس صفحة الفكرة v12 لـ RebarX، صفحة Piles بكلماتها وصفوفها. كل نافذة بأضيق عرض لها، {n('width', W)} بكسل. الألوان تقريبية حتى تُثبَّت ألوان Oxygen.</p>
<h2>ما حسمته الفكرة وإجاباتك (لا سؤال)</h2>
<ul>
<li><b>رأس العمود:</b> سطر واحد بالكلمات بلا وحدة، والوحدات في سطر الوصف تحت العنوان: «{html.escape(UNITS_LINE)}». هكذا رسمتها الفكرة، وهي إجابتك 2 (#310 -7584260191). رأس DataGridView أصلي، بلا رسم يدوي.</li>
<li><b>علامة الصف الذي فيه خطأ أو تنبيه:</b> دائرة Windows الأصلية للاثنين، ويفرق بينهما لون الصف والكلمات في التلميح: «دائرة Windows للاثنين (أصلي)»، اخترتها اليوم.</li>
<li><b>إضافة صف:</b> زر «Add pile» فوق الجدول كما في الفكرة.</li>
</ul>
<section><h2>السؤال: ارتفاع الصف</h2><div class="row">{"".join(cells)}</div></section>
<details><summary>المصادر والقيم</summary><p>الفكرة: <code>{CONCEPT}</code> (صفوف Piles، وارتفاع الخلية {CONCEPT_ROW}). من النموذج: {html.escape(model)}</p><ul>{inputs}</ul></details>
<div id="layout-check"></div>
<script>{(HERE / "overlap.js").read_text(encoding="utf-8")}</script>
</body></html>"""
    for k, v in SHOWN.items():
        mm = re.search(rf'data-v="{k}">([^<]+)<', page)
        assert mm and mm.group(1) == str(v), k
    OUT.write_text(page, encoding="utf-8", newline="\n")
    print("written", OUT, SHOWN)

build()
